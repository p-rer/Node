using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Node.ValueTypes;
using ValueExpression = Node.ValueTypes.Expression;

namespace Node.Nodes.Shader;

/// <summary>
/// Translates the existing scalar expression tree into a Direct2D custom pixel shader.
/// Expressions outside the supported HLSL subset are deliberately rejected so the
/// caller can preserve their canonical CPU evaluation path.
/// </summary>
internal static class ShaderHlslCompiler
{
    private const uint EnableStrictness = 1;
    private const uint OptimizationLevel3 = 1u << 15;
    private const string ShaderTarget = "ps_4_1";
    // Keep the bytecode cache aligned with the process-lifetime dynamic effect type cap.
    private const int MaxCachedShaderVariants = 128;
    private const int MaxUniformConstants = 256;

    private static readonly ConcurrentDictionary<string, Lazy<byte[]>> BytecodeCache =
        new(StringComparer.Ordinal);
    private static readonly Lock BytecodeCacheLock = new();

    private const string Helpers = """
        float QuantizeToByte(float value)
        {
            if (!isfinite(value)) return 0.0f;
            float scaled = saturate(value) * 255.0f;
            float lower = floor(scaled);
            float fraction = scaled - lower;
            if (fraction < 0.5f) return lower;
            if (fraction > 0.5f) return lower + 1.0f;
            return fmod(lower, 2.0f) == 0.0f ? lower : lower + 1.0f;
        }

        float PremultiplyByte(float channel, float alpha)
        {
            return floor((channel * alpha + 127.0f) / 255.0f);
        }

        float SafeDivide(float a, float b)
        {
            return b == 0.0f ? 0.0f : a / b;
        }

        float SafeModulo(float a, float b)
        {
            return b == 0.0f ? 0.0f : fmod(a, b);
        }

        float SafeReciprocal(float a)
        {
            return a == 0.0f ? 0.0f : 1.0f / a;
        }

        float SafeInverseLerp(float a, float b, float value)
        {
            return a == b ? 0.0f : (value - a) / (b - a);
        }

        float SafeRepeat(float value, float length)
        {
            return length <= 0.0f ? 0.0f : value - floor(value / length) * length;
        }

        float SafePingPong(float value, float length)
        {
            if (length <= 0.0f) return 0.0f;
            float period = length * 2.0f;
            float t = value - floor(value / period) * period;
            return length - abs(t - length);
        }

        float SafeWrap(float value, float minimum, float maximum)
        {
            if (maximum <= minimum) return minimum;
            float range = maximum - minimum;
            return value - floor((value - minimum) / range) * range;
        }

        float SafeSmoothStep(float a, float b, float t)
        {
            t = saturate(t);
            t = t * t * (3.0f - 2.0f * t);
            return a + (b - a) * t;
        }

        float SafeCbrt(float value)
        {
            return value < 0.0f ? -pow(-value, 1.0f / 3.0f) : pow(value, 1.0f / 3.0f);
        }

        float SafeLog(float value)
        {
            return value <= 0.0f ? 0.0f : log(value);
        }

        float SafeLog2(float value)
        {
            return value <= 0.0f ? 0.0f : log2(value);
        }

        float SafeLog10(float value)
        {
            return value <= 0.0f ? 0.0f : log(value) * 0.4342944819032518f;
        }

        float SafeRemapAngle(float angle, float signedRange)
        {
            float wrapped = fmod(fmod(angle, 360.0f) + 360.0f, 360.0f);
            return signedRange != 0.0f && wrapped > 180.0f ? wrapped - 360.0f : wrapped;
        }

        float SafeSmoothMinMax(float a, float b, float smoothness, float isMax)
        {
            float k = max(0.0f, smoothness);
            if (k == 0.0f) return isMax != 0.0f ? max(a, b) : min(a, b);
            float h = max(k - abs(a - b), 0.0f) / k;
            return isMax != 0.0f
                ? max(a, b) + h * h * k * 0.25f
                : min(a, b) - h * h * k * 0.25f;
        }
        """;

    internal static bool TryCompile(
        IReadOnlyList<ValueExpression> channels,
        out byte[] bytecode,
        out float[] constants,
        out string? error)
    {
        bytecode = [];
        constants = [];
        error = null;
        if (channels.Count != 4)
        {
            error = "A shader texture requires exactly four channels.";
            return false;
        }

        var expressions = new string[4];
        var constantValues = new List<float>();
        for (var i = 0; i < channels.Count; i++)
        {
            if (!TryWriteExpression(channels[i], out expressions[i], 0, constantValues))
            {
                error = $"The {ChannelName(i)} channel contains an expression that is not supported by the GPU compiler.";
                return false;
            }
        }

        var source = BuildSource(expressions, constantValues.Count);
        if (source.Length > 256 * 1024)
        {
            error = "The generated shader source exceeds the supported size limit.";
            return false;
        }

        try
        {
            if (!BytecodeCache.TryGetValue(source, out var cached))
            {
                lock (BytecodeCacheLock)
                {
                    if (!BytecodeCache.TryGetValue(source, out cached))
                    {
                        if (BytecodeCache.Count >= MaxCachedShaderVariants)
                        {
                            error = "The per-process GPU shader variant limit has been reached.";
                            return false;
                        }

                        cached = BytecodeCache.GetOrAdd(
                            source,
                            static text => new Lazy<byte[]>(
                                () => CompileSource(text),
                                LazyThreadSafetyMode.ExecutionAndPublication));
                    }
                }
            }

            bytecode = cached.Value;
            constants = constantValues.ToArray();
            return true;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not StackOverflowException)
        {
            BytecodeCache.TryRemove(source, out _);
            constants = [];
            error = ex.Message;
            return false;
        }
    }

    private static string BuildSource(IReadOnlyList<string> channels, int constantCount)
    {
        var uniformFields = new StringBuilder();
        for (var i = 0; i < constantCount; i++)
        {
            var registerComponent = i + 2;
            uniformFields.Append("    float _constant")
                .Append(i)
                .Append(" : packoffset(c")
                .Append(registerComponent / 4)
                .Append('.')
                .Append("xyzw"[registerComponent % 4])
                .AppendLine(");");
        }

        return $$"""
            Texture2D InputTexture : register(t0);
            SamplerState InputSampler : register(s0);

            cbuffer constants : register(b0)
            {
                float _width : packoffset(c0.x);
                float _height : packoffset(c0.y);
            {{uniformFields}}};

            {{Helpers}}

            float4 main(
                float4 position : SV_POSITION,
                float4 scenePosition : SCENE_POSITION,
                float4 uv0 : TEXCOORD0) : SV_Target
            {
                float u = _width > 1.0f ? saturate((uv0.x * _width - 0.5f) / (_width - 1.0f)) : 0.0f;
                float v = _height > 1.0f ? saturate((uv0.y * _height - 0.5f) / (_height - 1.0f)) : 0.0f;
                float red = QuantizeToByte({{channels[0]}});
                float green = QuantizeToByte({{channels[1]}});
                float blue = QuantizeToByte({{channels[2]}});
                float alpha = QuantizeToByte({{channels[3]}});
                return float4(
                    PremultiplyByte(red, alpha) / 255.0f,
                    PremultiplyByte(green, alpha) / 255.0f,
                    PremultiplyByte(blue, alpha) / 255.0f,
                    alpha / 255.0f);
            }
            """;
    }

    private static bool TryWriteExpression(
        ValueExpression expression,
        out string result,
        int depth,
        List<float> constants)
    {
        result = "";
        if (depth > 256) return false;

        switch (expression.Kind)
        {
            case ExpressionKind.Constant:
                return TryAddUniform(expression.ConstantValue, constants, out result);
            case ExpressionKind.SymbolicConstant:
                result = expression.SymbolName switch
                {
                    "Pi" => "3.14159265358979323846f",
                    "E" => "2.71828182845904523536f",
                    _ => ""
                };
                return result.Length > 0;
            case ExpressionKind.Variable:
                switch (expression.VariableName)
                {
                    case "x":
                    case "u":
                        result = "u";
                        return true;
                    case "y":
                    case "v":
                        result = "v";
                        return true;
                    default:
                        return expression.HasVariableValue &&
                               TryAddUniform(expression.VariableValue, constants, out result);
                }
            case ExpressionKind.Negate:
                return TryWriteChild(expression.Left!, out var negative, depth, constants) &&
                       Assign($"(-({negative}))", out result);
            case ExpressionKind.Add:
            case ExpressionKind.Subtract:
            case ExpressionKind.Multiply:
            case ExpressionKind.Divide:
            case ExpressionKind.Power:
                if (!TryWriteChild(expression.Left!, out var left, depth, constants) ||
                    !TryWriteChild(expression.Right!, out var right, depth, constants))
                    return false;

                result = expression.Kind switch
                {
                    ExpressionKind.Add => $"(({left}) + ({right}))",
                    ExpressionKind.Subtract => $"(({left}) - ({right}))",
                    ExpressionKind.Multiply => $"(({left}) * ({right}))",
                    ExpressionKind.Divide => $"SafeDivide(({left}), ({right}))",
                    ExpressionKind.Power => WritePower(expression, left, right),
                    _ => ""
                };
                return result.Length > 0;
            case ExpressionKind.Sin:
            case ExpressionKind.Cos:
                if (!TryWriteChild(expression.Left!, out var argument, depth, constants))
                    return false;
                result = $"{(expression.Kind == ExpressionKind.Sin ? "sin" : "cos")}({argument})";
                return true;
            case ExpressionKind.Function:
                if (expression.Arguments is null) return false;
                var arguments = new string[expression.Arguments.Count];
                for (var i = 0; i < arguments.Length; i++)
                    if (!TryWriteChild(expression.Arguments[i], out arguments[i], depth, constants))
                        return false;
                return TryWriteFunction(expression.FunctionName!, arguments, out result);
            default:
                return false;
        }
    }

    private static bool TryWriteChild(
        ValueExpression expression,
        out string result,
        int depth,
        List<float> constants)
    {
        return TryWriteExpression(expression, out result, depth + 1, constants);
    }

    private static bool TryAddUniform(double value, List<float> constants, out string result)
    {
        result = "";
        if (!TryFormatFloat(value, out _))
            return false;

        // HLSL uniforms are float32. Reuse an existing slot for every value that
        // has the same float32 representation, including repeated graph literals.
        var uniformValue = (float)value;
        var bits = BitConverter.SingleToInt32Bits(uniformValue);
        var index = constants.FindIndex(
            existing => BitConverter.SingleToInt32Bits(existing) == bits);
        if (index < 0)
        {
            if (constants.Count >= MaxUniformConstants)
                return false;
            index = constants.Count;
            constants.Add(uniformValue);
        }

        result = $"_constant{index}";
        return true;
    }

    private static bool TryWriteFunction(string name, IReadOnlyList<string> a, out string result)
    {
        result = "";
        string Unary(string function) => a.Count == 1 ? $"{function}({a[0]})" : "";
        switch (name)
        {
            case "Abs": result = Unary("abs"); break;
            case "Sign":
                if (a.Count == 1)
                    result = $"(({a[0]}) > 0.0f ? 1.0f : (({a[0]}) < 0.0f ? -1.0f : 0.0f))";
                break;
            case "Min":
            case "Max":
                if (a.Count >= 1)
                    result = a.Skip(1).Aggregate(a[0],
                        (current, value) => $"{name.ToLowerInvariant()}(({current}), ({value}))");
                break;
            case "Clamp":
                if (a.Count == 3)
                    result = $"clamp(({a[0]}), min(({a[1]}), ({a[2]})), max(({a[1]}), ({a[2]})))";
                break;
            case "Sqrt":
                if (a.Count == 1) result = $"sqrt(max(0.0f, ({a[0]})))";
                break;
            case "Floor": result = Unary("floor"); break;
            case "Ceiling": result = Unary("ceil"); break;
            case "Fraction": result = Unary("frac"); break;
            case "Sin": result = Unary("sin"); break;
            case "Cos": result = Unary("cos"); break;
            case "Tan": result = Unary("tan"); break;
            case "Atan2":
                if (a.Count == 2) result = $"atan2(({a[0]}), ({a[1]}))";
                break;
            case "DegreesToRadians":
                if (a.Count == 1) result = $"(({a[0]}) * 0.01745329251994329577f)";
                break;
            case "RadiansToDegrees":
                if (a.Count == 1) result = $"(({a[0]}) * 57.295779513082320876f)";
                break;
            case "Modulo":
                if (a.Count == 2) result = $"SafeModulo(({a[0]}), ({a[1]}))";
                break;
            case "Reciprocal":
                if (a.Count == 1) result = $"SafeReciprocal({a[0]})";
                break;
            case "OneMinus":
                if (a.Count == 1) result = $"(1.0f - ({a[0]}))";
                break;
            case "Saturate":
                result = Unary("saturate");
                break;
            case "InverseLerp":
                if (a.Count == 3) result = $"SafeInverseLerp(({a[0]}), ({a[1]}), ({a[2]}))";
                break;
            case "SmoothStep":
                if (a.Count == 3) result = $"SafeSmoothStep(({a[0]}), ({a[1]}), ({a[2]}))";
                break;
            case "Step":
                if (a.Count == 2) result = $"step(({a[0]}), ({a[1]}))";
                break;
            case "Repeat":
                if (a.Count == 2) result = $"SafeRepeat(({a[0]}), ({a[1]}))";
                break;
            case "PingPong":
                if (a.Count == 2) result = $"SafePingPong(({a[0]}), ({a[1]}))";
                break;
            case "Wrap":
                if (a.Count == 3) result = $"SafeWrap(({a[0]}), ({a[1]}), ({a[2]}))";
                break;
            case "Exp": result = Unary("exp"); break;
            case "Exp2": result = Unary("exp2"); break;
            case "Log":
                if (a.Count == 1) result = $"SafeLog({a[0]})";
                break;
            case "Log2":
                if (a.Count == 1) result = $"SafeLog2({a[0]})";
                break;
            case "Log10":
                if (a.Count == 1) result = $"SafeLog10({a[0]})";
                break;
            case "Asin":
                if (a.Count == 1) result = $"asin(clamp(({a[0]}), -1.0f, 1.0f))";
                break;
            case "Acos":
                if (a.Count == 1) result = $"acos(clamp(({a[0]}), -1.0f, 1.0f))";
                break;
            case "Atan": result = Unary("atan"); break;
            case "Snap":
                if (a.Count == 2)
                    result = $"(({a[1]}) == 0.0f ? ({a[0]}) : floor(({a[0]}) / ({a[1]})) * ({a[1]}))";
                break;
            case "Truncate": result = Unary("trunc"); break;
            case "Hypot":
                if (a.Count == 2) result = $"sqrt(({a[0]}) * ({a[0]}) + ({a[1]}) * ({a[1]}))";
                break;
            case "Cbrt":
                if (a.Count == 1) result = $"SafeCbrt({a[0]})";
                break;
            case "RemapAngleSigned":
                if (a.Count == 1) result = $"SafeRemapAngle({a[0]}, 1.0f)";
                break;
            case "RemapAngleUnsigned":
                if (a.Count == 1) result = $"SafeRemapAngle({a[0]}, 0.0f)";
                break;
            case "SmoothMin":
                if (a.Count == 3) result = $"SafeSmoothMinMax(({a[0]}), ({a[1]}), ({a[2]}), 0.0f)";
                break;
            case "SmoothMax":
                if (a.Count == 3) result = $"SafeSmoothMinMax(({a[0]}), ({a[1]}), ({a[2]}), 1.0f)";
                break;
            default:
                return false;
        }

        return result.Length > 0;
    }

    private static string WritePower(ValueExpression expression, string value, string exponent)
    {
        if (expression.Right is { IsExactRational: true, ExactRationalValue: { } rational } &&
            !rational.Denominator.IsEven)
        {
            var magnitude = $"pow(abs({value}), ({exponent}))";
            return rational.Numerator.IsEven
                ? magnitude
                : $"(({value}) < 0.0f ? -({magnitude}) : ({magnitude}))";
        }

        return $"pow(({value}), ({exponent}))";
    }

    private static bool TryFormatFloat(double value, out string result)
    {
        result = "";
        if (!double.IsFinite(value) || Math.Abs(value) > float.MaxValue)
            return false;

        var text = value.ToString("R", CultureInfo.InvariantCulture);
        if (!text.Contains('.') && !text.Contains('E') && !text.Contains('e'))
            text += ".0";
        result = text + "f";
        return true;
    }

    private static bool Assign(string value, out string result)
    {
        result = value;
        return true;
    }

    private static string ChannelName(int index) => index switch
    {
        0 => "red",
        1 => "green",
        2 => "blue",
        _ => "alpha"
    };

    private static byte[] CompileSource(string source)
    {
        var sourceBytes = Encoding.UTF8.GetBytes(source);
        var result = D3DCompile(
            sourceBytes,
            (nuint)sourceBytes.Length,
            "Node.ShaderTextureNode",
            IntPtr.Zero,
            IntPtr.Zero,
            "main",
            ShaderTarget,
            EnableStrictness | OptimizationLevel3,
            0,
            out var code,
            out var errors);

        try
        {
            if (result < 0)
                throw new InvalidOperationException(
                    $"D3DCompile failed (0x{result:X8}): {ReadBlob(errors)}");

            if (code == IntPtr.Zero)
                throw new InvalidOperationException("D3DCompile returned no shader bytecode.");

            var blob = (ID3DBlob)Marshal.GetObjectForIUnknown(code);
            try
            {
                var size = blob.GetBufferSize();
                if (size == 0 || size > int.MaxValue)
                    throw new InvalidOperationException("D3DCompile returned an invalid bytecode size.");

                var bytecode = new byte[(int)size];
                Marshal.Copy(blob.GetBufferPointer(), bytecode, 0, bytecode.Length);
                return bytecode;
            }
            finally
            {
                Marshal.ReleaseComObject(blob);
            }
        }
        finally
        {
            if (code != IntPtr.Zero) Marshal.Release(code);
            if (errors != IntPtr.Zero) Marshal.Release(errors);
        }
    }

    private static string ReadBlob(IntPtr pointer)
    {
        if (pointer == IntPtr.Zero) return "No compiler diagnostics were returned.";
        var blob = (ID3DBlob)Marshal.GetObjectForIUnknown(pointer);
        try
        {
            var size = blob.GetBufferSize();
            if (size == 0 || size > int.MaxValue) return "Compiler diagnostics were unavailable.";
            var bytes = new byte[(int)size];
            Marshal.Copy(blob.GetBufferPointer(), bytes, 0, bytes.Length);
            return Encoding.UTF8.GetString(bytes).TrimEnd('\0', '\r', '\n');
        }
        finally
        {
            Marshal.ReleaseComObject(blob);
        }
    }

    [DllImport("d3dcompiler_47.dll", EntryPoint = "D3DCompile",
        ExactSpelling = true, CallingConvention = CallingConvention.StdCall)]
    private static extern int D3DCompile(
        [In] byte[] sourceData,
        nuint sourceDataSize,
        [MarshalAs(UnmanagedType.LPStr)] string sourceName,
        IntPtr defines,
        IntPtr include,
        [MarshalAs(UnmanagedType.LPStr)] string entryPoint,
        [MarshalAs(UnmanagedType.LPStr)] string target,
        uint flags1,
        uint flags2,
        out IntPtr code,
        out IntPtr errorMessages);

    [ComImport]
    [Guid("8BA5FB08-5195-40e2-AC58-0D989C3A0102")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ID3DBlob
    {
        [PreserveSig]
        IntPtr GetBufferPointer();

        [PreserveSig]
        nuint GetBufferSize();
    }
}

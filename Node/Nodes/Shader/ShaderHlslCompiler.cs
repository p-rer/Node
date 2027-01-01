using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Node.ValueTypes;
using ValueExpression = Node.ValueTypes.Expression;

namespace Node.Nodes.Shader;

/// <summary>
///     Translates the existing scalar expression graph into a Direct2D custom pixel shader.
///     Shared expression objects are emitted once as HLSL temporaries. The native HLSL compiler
///     determines instruction and register feasibility; only a generous source-memory guard remains.
/// </summary>
internal static class ShaderHlslCompiler
{
    private const uint EnableStrictness = 1;

    // Full level-3 optimization has pathological compile cost for very large flattened
    // expression graphs. Use the default level-1 optimizer above this threshold.
    private const uint OptimizationLevel1 = 0;
    private const uint OptimizationLevel3 = 1u << 15;
    private const int FullOptimizationNodeThreshold = 4096;

    private const string ShaderTarget = "ps_4_1";

    // These are process-memory cache limits, not shader compilation limits.
    private const int MaxCachedShaderVariants = 128;
    private const int MaxCachedShaderSourceCharacters = 32 * 1024 * 1024;

    // Shader Model 4 constant buffers contain at most 4096 float4 registers.
    // c0 is reserved for Width, Height and padding; c1-c4093 hold packed scalar uniforms.
    // Eight trailing integers are reserved by the Direct2D effect constant-buffer layout.
    private const int MaxUniformConstants = 4093 * 4;
    private const int MaxShaderSourceLength = 16 * 1024 * 1024;
    private const int CacheFormatVersion = 2;
    private const int CacheHeaderLength = 8 + 32 + 32 + 4;
    private const int MaxCachedBytecodeLength = 16 * 1024 * 1024;
    private const long MaxPersistentCacheBytes = 256L * 1024 * 1024;
    private const string CacheMagic = "NODXBC02";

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

    private static int _cachedShaderSourceCharacters;
    private static int _persistentCacheWrites;

    private static readonly ConcurrentDictionary<string, Lazy<byte[]>> BytecodeCache =
        new(StringComparer.Ordinal);

    private static readonly Lock BytecodeCacheLock = new();
    private static readonly Lock PersistentCacheLock = new();
    private static readonly Lazy<string> CompilerVersion = new(GetCompilerVersion);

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

        var sourceGenerationTimer = Stopwatch.StartNew();
        var expressions = new string[4];
        var constantValues = new List<float>();
        var constantIndices = new Dictionary<int, int>();
        var expressionStatements = new StringBuilder();
        var expressionValues = new Dictionary<ValueExpression, string>(ReferenceEqualityComparer.Instance);
        var emittedNodeCount = 0;
        for (var i = 0; i < channels.Count; i++)
        {
            if (!TryWriteExpression(
                    channels[i],
                    out expressions[i],
                    expressionStatements,
                    constantValues,
                    constantIndices,
                    expressionValues,
                    ref emittedNodeCount,
                    out error))
            {
                error ??=
                    $"The {ChannelName(i)} channel contains an expression that is not supported by the GPU compiler.";
                return false;
            }

            if (expressionStatements.Length > MaxShaderSourceLength)
            {
                error =
                    $"The generated shader expression statements exceed the {MaxShaderSourceLength:N0}-character safety limit.";
                return false;
            }
        }

        var source = BuildSource(expressions, expressionStatements.ToString(), constantValues.Count);
        var sourceGenerationMilliseconds = sourceGenerationTimer.ElapsedMilliseconds;
        Debug.WriteLine(
            $"[ShaderHlslCompiler] Generated shader: nodes={emittedNodeCount}; " +
            $"sourceChars={source.Length}; uniforms={constantValues.Count}; " +
            $"sourceGeneration={sourceGenerationMilliseconds} ms.");
        if (source.Length > MaxShaderSourceLength)
        {
            error =
                $"The generated shader source is {source.Length:N0} characters; the safety limit is {MaxShaderSourceLength:N0}.";
            return false;
        }

        var optimizationFlags = emittedNodeCount >= FullOptimizationNodeThreshold
            ? OptimizationLevel1
            : OptimizationLevel3;
        var optimizationName = optimizationFlags == OptimizationLevel3 ? "level3" : "level1";
        Debug.WriteLine(
            $"[ShaderHlslCompiler] Selected {optimizationName} optimization for {emittedNodeCount} expression nodes.");
        var memoryCacheKey = optimizationFlags.ToString("X8", CultureInfo.InvariantCulture) + "\0" + source;
        var bytecodeTimer = Stopwatch.StartNew();
        Lazy<byte[]>? cached = null;
        try
        {
            if (!BytecodeCache.TryGetValue(memoryCacheKey, out cached))
                lock (BytecodeCacheLock)
                {
                    if (!BytecodeCache.TryGetValue(memoryCacheKey, out cached) &&
                        BytecodeCache.Count < MaxCachedShaderVariants &&
                        _cachedShaderSourceCharacters + memoryCacheKey.Length <= MaxCachedShaderSourceCharacters)
                    {
                        cached = BytecodeCache.GetOrAdd(
                            memoryCacheKey,
                            text => new Lazy<byte[]>(
                                () => CompileOrLoadBytecode(source, optimizationFlags),
                                LazyThreadSafetyMode.ExecutionAndPublication));
                        _cachedShaderSourceCharacters += memoryCacheKey.Length;
                    }
                }

            // If the in-memory cache is full, compilation remains available. The
            // persistent cache supplies bytecode across evaluations and application runs.
            bytecode = cached?.Value ?? CompileOrLoadBytecode(source, optimizationFlags);
            constants = constantValues.ToArray();
            Debug.WriteLine(
                $"[ShaderHlslCompiler] DXBC compile/cache: {bytecodeTimer.ElapsedMilliseconds} ms; " +
                $"bytecodeBytes={bytecode.Length}; memoryCache={(cached is null ? "bypass" : "hit-or-fill")}.");
            return true;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not StackOverflowException)
        {
            if (cached is not null)
                lock (BytecodeCacheLock)
                {
                    if (BytecodeCache.TryGetValue(memoryCacheKey, out var existing) &&
                        ReferenceEquals(existing, cached) &&
                        BytecodeCache.TryRemove(memoryCacheKey, out _))
                        _cachedShaderSourceCharacters =
                            Math.Max(0, _cachedShaderSourceCharacters - memoryCacheKey.Length);
                }

            constants = [];
            error = ex.Message;
            return false;
        }
    }

    private static string BuildSource(
        IReadOnlyList<string> channels,
        string expressionStatements,
        int constantCount)
    {
        var uniformFields = new StringBuilder();
        for (var i = 0; i < (constantCount + 3) / 4; i++)
            uniformFields.Append("    float4 _constant")
                .Append(i)
                .Append(" : packoffset(c")
                .Append(i + 1)
                .AppendLine(");");

        return $$"""
                 Texture2D InputTexture : register(t0);
                 SamplerState InputSampler : register(s0);

                 cbuffer constants : register(b0)
                 {
                     float _width : packoffset(c0.x);
                     float _height : packoffset(c0.y);
                     float2 _padding : packoffset(c0.z);
                 {{uniformFields}}};

                 {{Helpers}}

                 float4 main(
                     float4 position : SV_POSITION,
                     float4 scenePosition : SCENE_POSITION,
                     float4 uv0 : TEXCOORD0) : SV_Target
                 {
                     float u = _width > 1.0f ? saturate((uv0.x * _width - 0.5f) / (_width - 1.0f)) : 0.0f;
                     float v = _height > 1.0f ? saturate((uv0.y * _height - 0.5f) / (_height - 1.0f)) : 0.0f;
                 {{expressionStatements}}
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
        StringBuilder statements,
        List<float> constants,
        Dictionary<int, int> constantIndices,
        Dictionary<ValueExpression, string> values,
        ref int emittedNodeCount,
        out string? error)
    {
        result = "";
        error = null;
        var pending = new Stack<(ValueExpression Expression, bool Expanded)>();
        pending.Push((expression, false));

        while (pending.TryPop(out var item))
        {
            var current = item.Expression;
            if (values.ContainsKey(current))
                continue;

            if (!item.Expanded)
            {
                pending.Push((current, true));
                switch (current.Kind)
                {
                    case ExpressionKind.Negate:
                    case ExpressionKind.Sin:
                    case ExpressionKind.Cos:
                        pending.Push((current.Left!, false));
                        break;
                    case ExpressionKind.Add:
                    case ExpressionKind.Subtract:
                    case ExpressionKind.Multiply:
                    case ExpressionKind.Divide:
                    case ExpressionKind.Power:
                        pending.Push((current.Right!, false));
                        pending.Push((current.Left!, false));
                        break;
                    case ExpressionKind.Function:
                        if (current.Arguments is null)
                        {
                            error = "A function expression has no argument list.";
                            return false;
                        }

                        for (var i = current.Arguments.Count - 1; i >= 0; i--)
                            pending.Push((current.Arguments[i], false));
                        break;
                }

                continue;
            }

            emittedNodeCount++;

            string expressionText;
            switch (current.Kind)
            {
                case ExpressionKind.Constant:
                    if (!TryAddUniform(current.ConstantValue, constants, constantIndices, out expressionText))
                    {
                        error =
                            $"The shader expression exceeds the {MaxUniformConstants:N0}-uniform limit or contains a non-finite constant.";
                        return false;
                    }

                    values.Add(current, expressionText);
                    continue;
                case ExpressionKind.SymbolicConstant:
                    expressionText = current.SymbolName switch
                    {
                        "Pi" => "3.14159265358979323846f",
                        "E" => "2.71828182845904523536f",
                        _ => ""
                    };
                    if (expressionText.Length == 0)
                    {
                        error = "The shader expression contains an unknown symbolic constant.";
                        return false;
                    }

                    values.Add(current, expressionText);
                    continue;
                case ExpressionKind.Variable:
                    switch (current.VariableName)
                    {
                        case "x":
                        case "u":
                            expressionText = "u";
                            break;
                        case "y":
                        case "v":
                            expressionText = "v";
                            break;
                        default:
                            if (!current.HasVariableValue ||
                                !TryAddUniform(current.VariableValue, constants, constantIndices, out expressionText))
                            {
                                error = "The shader expression contains an unbound variable.";
                                return false;
                            }

                            break;
                    }

                    values.Add(current, expressionText);
                    continue;
                case ExpressionKind.Negate:
                    expressionText = $"(-({values[current.Left!]}))";
                    break;
                case ExpressionKind.Add:
                    expressionText = $"(({values[current.Left!]}) + ({values[current.Right!]}))";
                    break;
                case ExpressionKind.Subtract:
                    expressionText = $"(({values[current.Left!]}) - ({values[current.Right!]}))";
                    break;
                case ExpressionKind.Multiply:
                    expressionText = $"(({values[current.Left!]}) * ({values[current.Right!]}))";
                    break;
                case ExpressionKind.Divide:
                    expressionText = $"SafeDivide(({values[current.Left!]}), ({values[current.Right!]}))";
                    break;
                case ExpressionKind.Power:
                    expressionText = WritePower(current, values[current.Left!], values[current.Right!]);
                    break;
                case ExpressionKind.Sin:
                    expressionText = $"sin({values[current.Left!]})";
                    break;
                case ExpressionKind.Cos:
                    expressionText = $"cos({values[current.Left!]})";
                    break;
                case ExpressionKind.Function:
                    var arguments = new string[current.Arguments!.Count];
                    for (var i = 0; i < arguments.Length; i++)
                        arguments[i] = values[current.Arguments[i]];
                    if (!TryWriteFunction(current.FunctionName!, arguments, out expressionText))
                    {
                        error = $"The function '{current.FunctionName}' is not supported by the GPU compiler.";
                        return false;
                    }

                    break;
                default:
                    error = $"The expression kind '{current.Kind}' is not supported by the GPU compiler.";
                    return false;
            }

            // Emit each immutable expression object once. The reference-keyed map also
            // preserves shared subexpressions across channels instead of expanding a DAG
            // into a potentially exponential nested HLSL string.
            var temporary = $"_expression{emittedNodeCount - 1}";
            statements.Append("    float ")
                .Append(temporary)
                .Append(" = ")
                .Append(expressionText)
                .AppendLine(";");
            if (statements.Length > MaxShaderSourceLength)
            {
                error =
                    $"The generated shader expression statements exceed the {MaxShaderSourceLength:N0}-character safety limit.";
                return false;
            }

            values.Add(current, temporary);
        }

        return values.TryGetValue(expression, out result);
    }

    private static bool TryAddUniform(
        double value,
        List<float> constants,
        Dictionary<int, int> constantIndices,
        out string result)
    {
        result = "";
        if (!TryFormatFloat(value, out _))
            return false;

        // HLSL uniforms are float32. Reuse each value by its exact float32 bit pattern.
        var uniformValue = (float)value;
        var bits = BitConverter.SingleToInt32Bits(uniformValue);
        if (!constantIndices.TryGetValue(bits, out var index))
        {
            if (constants.Count >= MaxUniformConstants)
                return false;
            index = constants.Count;
            constants.Add(uniformValue);
            constantIndices.Add(bits, index);
        }

        var component = "xyzw"[index % 4];
        result = $"_constant{index / 4}.{component}";
        return true;
    }

    private static bool TryWriteFunction(string name, IReadOnlyList<string> a, out string result)
    {
        result = "";

        string Unary(string function)
        {
            return a.Count == 1 ? $"{function}({a[0]})" : "";
        }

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

    private static string ChannelName(int index)
    {
        return index switch
        {
            0 => "red",
            1 => "green",
            2 => "blue",
            _ => "alpha"
        };
    }

    private static byte[] CompileOrLoadBytecode(string source, uint optimizationFlags)
    {
        string? cachePath = null;
        byte[] cacheKey = [];
        try
        {
            cacheKey = CreatePersistentCacheKey(source, optimizationFlags);
            var cacheDirectory = GetPersistentCacheDirectory();
            if (cacheDirectory is not null)
            {
                cachePath = Path.Combine(cacheDirectory, Convert.ToHexString(cacheKey) + ".dxbc");
                if (TryReadPersistentBytecode(cachePath, cacheKey, out var cachedBytecode))
                {
                    Debug.WriteLine(
                        $"[ShaderHlslCompiler] Persistent DXBC cache hit: {cachedBytecode.Length} bytes.");
                    return cachedBytecode;
                }
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not StackOverflowException)
        {
            Debug.WriteLine($"[ShaderHlslCompiler] Persistent shader cache lookup failed: {ex.Message}");
        }

        var compileTimer = Stopwatch.StartNew();
        var bytecode = CompileSource(source, optimizationFlags);
        Debug.WriteLine(
            $"[ShaderHlslCompiler] D3DCompile completed: {compileTimer.ElapsedMilliseconds} ms; " +
            $"bytecodeBytes={bytecode.Length}; optimization={(optimizationFlags == OptimizationLevel3 ? "level3" : "level1")}; " +
            $"persistentCache=miss.");

        if (cachePath is not null)
            TryWritePersistentBytecode(cachePath, cacheKey, bytecode);

        return bytecode;
    }

    private static byte[] CreatePersistentCacheKey(string source, uint optimizationFlags)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var identity = Encoding.UTF8.GetBytes(
            $"Node.DXBC.Cache:{CacheFormatVersion}\0{ShaderTarget}\0" +
            $"{EnableStrictness:X8}\0{optimizationFlags:X8}\0{CompilerVersion.Value}\0");
        hash.AppendData(identity);
        hash.AppendData(Encoding.UTF8.GetBytes(source));
        return hash.GetHashAndReset();
    }

    private static string? GetPersistentCacheDirectory()
    {
        var localApplicationData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(localApplicationData))
            return null;

        return Path.Combine(
            localApplicationData,
            "YukkuriMovieMaker",
            "Node",
            "ShaderCache",
            $"v{CacheFormatVersion}");
    }

    private static string GetCompilerVersion()
    {
        try
        {
            var compilerPath = Path.Combine(Environment.SystemDirectory, "d3dcompiler_47.dll");
            if (!File.Exists(compilerPath))
                return "d3dcompiler_47-unknown";

            var version = FileVersionInfo.GetVersionInfo(compilerPath);
            return version.FileVersion ?? version.ProductVersion ?? "d3dcompiler_47-unknown";
        }
        catch
        {
            return "d3dcompiler_47-unknown";
        }
    }

    private static bool TryReadPersistentBytecode(string path, byte[] expectedKey, out byte[] bytecode)
    {
        bytecode = [];
        try
        {
            var data = File.ReadAllBytes(path);
            if (data.Length < CacheHeaderLength ||
                data.Length > CacheHeaderLength + MaxCachedBytecodeLength)
                return RejectPersistentCacheEntry(path);

            var content = data.AsSpan();
            if (!content[..8].SequenceEqual(Encoding.ASCII.GetBytes(CacheMagic)) ||
                !content.Slice(8, 32).SequenceEqual(expectedKey))
                return RejectPersistentCacheEntry(path);

            var bytecodeLength = BinaryPrimitives.ReadInt32LittleEndian(content.Slice(72, 4));
            if (bytecodeLength < 4 ||
                bytecodeLength > MaxCachedBytecodeLength ||
                data.Length != CacheHeaderLength + bytecodeLength)
                return RejectPersistentCacheEntry(path);

            var payload = content.Slice(CacheHeaderLength, bytecodeLength);
            if (!payload[..4].SequenceEqual("DXBC"u8) ||
                !SHA256.HashData(payload).AsSpan().SequenceEqual(content.Slice(40, 32)))
                return RejectPersistentCacheEntry(path);

            bytecode = payload.ToArray();
            try
            {
                File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }

            return true;
        }
        catch (FileNotFoundException)
        {
            return false;
        }
        catch (DirectoryNotFoundException)
        {
            return false;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not StackOverflowException)
        {
            Debug.WriteLine($"[ShaderHlslCompiler] Persistent DXBC cache read failed: {ex.Message}");
            return RejectPersistentCacheEntry(path);
        }
    }

    private static bool RejectPersistentCacheEntry(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch
        {
        }

        return false;
    }

    private static void TryWritePersistentBytecode(string path, byte[] cacheKey, byte[] bytecode)
    {
        if (bytecode.Length < 4 ||
            bytecode.Length > MaxCachedBytecodeLength ||
            !bytecode.AsSpan(0, 4).SequenceEqual("DXBC"u8))
            return;

        var temporaryPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            var data = new byte[CacheHeaderLength + bytecode.Length];
            Encoding.ASCII.GetBytes(CacheMagic).CopyTo(data, 0);
            cacheKey.CopyTo(data, 8);
            SHA256.HashData(bytecode).CopyTo(data, 40);
            BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(72, 4), bytecode.Length);
            bytecode.CopyTo(data, CacheHeaderLength);

            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(temporaryPath, data);
            File.Move(temporaryPath, path, true);

            if (Interlocked.Increment(ref _persistentCacheWrites) % 8 == 0)
                PrunePersistentCache(Path.GetDirectoryName(path)!);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not StackOverflowException)
        {
            Debug.WriteLine($"[ShaderHlslCompiler] Persistent DXBC cache write failed: {ex.Message}");
        }
        finally
        {
            try
            {
                if (File.Exists(temporaryPath))
                    File.Delete(temporaryPath);
            }
            catch
            {
            }
        }
    }

    private static void PrunePersistentCache(string directory)
    {
        lock (PersistentCacheLock)
        {
            try
            {
                var files = Directory.EnumerateFiles(directory, "*.dxbc")
                    .Select(path => new FileInfo(path))
                    .Where(file => file.Exists)
                    .OrderBy(file => file.LastWriteTimeUtc)
                    .ToArray();
                var totalBytes = files.Sum(file => file.Length);
                foreach (var file in files)
                {
                    if (totalBytes <= MaxPersistentCacheBytes)
                        break;

                    try
                    {
                        var length = file.Length;
                        file.Delete();
                        totalBytes -= length;
                    }
                    catch (IOException)
                    {
                    }
                    catch (UnauthorizedAccessException)
                    {
                    }
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException and not StackOverflowException)
            {
                Debug.WriteLine($"[ShaderHlslCompiler] Persistent shader cache cleanup failed: {ex.Message}");
            }
        }
    }

    private static byte[] CompileSource(string source, uint optimizationFlags)
    {
        var sourceBytes = Encoding.UTF8.GetBytes(source);
        Debug.WriteLine(
            $"[ShaderHlslCompiler] D3DCompile started: sourceBytes={sourceBytes.Length}; " +
            $"target={ShaderTarget}; optimization={(optimizationFlags == OptimizationLevel3 ? "level3" : "level1")}.");
        var result = D3DCompile(
            sourceBytes,
            (nuint)sourceBytes.Length,
            "Node.ShaderTextureNode",
            IntPtr.Zero,
            IntPtr.Zero,
            "main",
            ShaderTarget,
            EnableStrictness | optimizationFlags,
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
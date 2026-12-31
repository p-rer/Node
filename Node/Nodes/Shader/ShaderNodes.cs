using Node.Editor.Attributes;
using Node.Graph;
using Node.Graph.Attributes;
using Node.Localize;
using Node.ValueTypes;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.DXGI;
using Vortice.Mathematics;
using AlphaMode = Vortice.DCommon.AlphaMode;
using MediaColors = System.Windows.Media.Colors;

namespace Node.Nodes.Shader;

/// <summary>
/// Evaluates existing mathematical expressions over normalized texture coordinates.
/// The math graph remains responsible for constructing scalar expressions; this node
/// only supplies per-pixel variables and converts the four channels to an image.
/// </summary>
[Node(typeof(ShaderCategory), nameof(TextNode.ShaderTextureNode),
    nameof(TextNode.ShaderTextureNodeDescription), typeof(TextNode))]
public sealed class ShaderTextureNode : NodeLogic
{
    private ID2D1Bitmap1? _bitmap;
    private Expression? _cachedRed;
    private Expression? _cachedGreen;
    private Expression? _cachedBlue;
    private Expression? _cachedAlpha;
    private int _cachedWidth;
    private int _cachedHeight;
    private IntPtr _cachedDeviceContext;
    private Func<double, double, double, double, IReadOnlyDictionary<string, double>, double>[]? _compiledChannels;

    [InputPort(nameof(TextNode.ShaderRedChannel), nameof(TextNode.ShaderChannelDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public Expression Red
    {
        get => GetInput<Expression>() ?? Expression.Rational(0);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ShaderGreenChannel), nameof(TextNode.ShaderChannelDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public Expression Green
    {
        get => GetInput<Expression>() ?? Expression.Rational(0);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ShaderBlueChannel), nameof(TextNode.ShaderChannelDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public Expression Blue
    {
        get => GetInput<Expression>() ?? Expression.Rational(0);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ShaderAlphaChannel), nameof(TextNode.ShaderChannelDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public Expression Alpha
    {
        get => GetInput<Expression>() ?? Expression.Rational(1);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ShapeWidthLabel), nameof(TextNode.ShapeWidthDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 512, Digits = 0, Default = 128)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float Width
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ShapeHeightLabel), nameof(TextNode.ShapeHeightDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 512, Digits = 0, Default = 128)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float Height
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutputImagePortLabel), nameof(TextNode.TextureOutputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.CornflowerBlue))]
    public ImageWrapper? Output
    {
        get => GetOutput<ImageWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        if (EvaluationContext is null)
            return Task.FromException(new NullReferenceException(nameof(EvaluationContext)));

        var width = Math.Clamp((int)MathF.Round(float.IsFinite(Width) ? Width : 128), 1, 512);
        var height = Math.Clamp((int)MathF.Round(float.IsFinite(Height) ? Height : 128), 1, 512);
        var channels = new[] { Red, Green, Blue, Alpha };
        var dc = EvaluationContext.Devices.DeviceContext;
        if (_bitmap is not null &&
            _cachedWidth == width && _cachedHeight == height &&
            _cachedDeviceContext == dc.NativePointer &&
            Equals(_cachedRed, channels[0]) &&
            Equals(_cachedGreen, channels[1]) &&
            Equals(_cachedBlue, channels[2]) &&
            Equals(_cachedAlpha, channels[3]))
        {
            Output = new ImageWrapper { Image = _bitmap };
            return Task.CompletedTask;
        }

        var constantChannels = new byte?[channels.Length];
        for (var i = 0; i < channels.Length; i++)
            if (channels[i].Kind is ExpressionKind.Constant or ExpressionKind.SymbolicConstant)
                constantChannels[i] = EvaluateChannel(channels[i], null);

        var compiledChannels = channels
            .Select(ShaderExpressionCompiler.Compile)
            .ToArray();

        // Direct2D expects premultiplied BGRA for this bitmap format.
        // Generate independent rows in parallel, then upload the complete raster once.
        var pixels = new byte[checked(width * height * 4)];
        Parallel.For(0, height, y =>
        {
            var variables = new Dictionary<string, double>(StringComparer.Ordinal)
            {
                ["x"] = 0,
                ["y"] = 0,
                ["u"] = 0,
                ["v"] = height > 1 ? y / (double)(height - 1) : 0d
            };
            variables["y"] = variables["v"];

            var offset = y * width * 4;
            for (var x = 0; x < width; x++)
            {
                var u = width > 1 ? x / (double)(width - 1) : 0d;
                variables["x"] = variables["u"] = u;

                var red = constantChannels[0] ?? EvaluateChannel(compiledChannels[0], u, v, variables);
                var green = constantChannels[1] ?? EvaluateChannel(compiledChannels[1], u, v, variables);
                var blue = constantChannels[2] ?? EvaluateChannel(compiledChannels[2], u, v, variables);
                var alpha = constantChannels[3] ?? EvaluateChannel(compiledChannels[3], u, v, variables);

                pixels[offset++] = Premultiply(blue, alpha);
                pixels[offset++] = Premultiply(green, alpha);
                pixels[offset++] = Premultiply(red, alpha);
                pixels[offset++] = alpha;
            }
        });
        ID2D1Bitmap1? bitmap = null;
        try
        {
            var properties = new BitmapProperties1(
                new PixelFormat(Format.B8G8R8A8_UNorm, AlphaMode.Premultiplied),
                96f,
                96f);
            bitmap = dc.CreateBitmap(new SizeI(width, height), IntPtr.Zero, 0, properties);

            bitmap.CopyFromMemory(pixels, (uint)(width * 4));
        }
        catch
        {
            bitmap?.Dispose();
            throw;
        }

        _bitmap?.Dispose();
        _bitmap = bitmap;
        _cachedRed = channels[0];
        _cachedGreen = channels[1];
        _cachedBlue = channels[2];
        _cachedAlpha = channels[3];
        _cachedWidth = width;
        _cachedHeight = height;
        _cachedDeviceContext = dc.NativePointer;
        _compiledChannels = compiledChannels;
        Output = new ImageWrapper { Image = _bitmap };
        return Task.CompletedTask;
    }

    private static byte EvaluateChannel(Expression expression, IReadOnlyDictionary<string, double>? variables)
    {
        try
        {
            var value = expression.Evaluate(variables);
            return ToByte(value);
        }
        catch (ArithmeticException)
        {
            return 0;
        }
    }

    private static byte EvaluateChannel(
        Func<double, double, double, double, IReadOnlyDictionary<string, double>, double> evaluator,
        double u,
        double v,
        IReadOnlyDictionary<string, double> variables)
    {
        try
        {
            return ToByte(evaluator(u, v, u, v, variables));
        }
        catch (ArithmeticException)
        {
            return 0;
        }
    }

    private static byte ToByte(double value)
    {
        return (byte)Math.Clamp(
            double.IsFinite(value) ? Math.Round(value * 255d) : 0d, 0d, 255d);
    }

    private static byte Premultiply(byte channel, byte alpha)
    {
        return (byte)((channel * alpha + 127) / 255);
    }

    public override void Dispose()
    {
        _bitmap?.Dispose();
        _bitmap = null;
        _cachedRed = _cachedGreen = _cachedBlue = _cachedAlpha = null;
        _cachedDeviceContext = IntPtr.Zero;
        _compiledChannels = null;
        base.Dispose();
    }
}

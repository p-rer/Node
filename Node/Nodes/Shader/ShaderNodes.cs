using System.Numerics;
using System.Windows.Media;
using Node.Editor.Attributes;
using Node.Graph;
using Node.Graph.Attributes;
using Node.Localize;
using Node.ValueTypes;
using Vortice.Direct2D1;
using Vortice.Mathematics;
using MediaColor = System.Windows.Media.Color;
using MediaColors = System.Windows.Media.Colors;

namespace Node.Nodes.Shader;

/// <summary>
/// A deferred, immutable shader expression. Expressions are evaluated only by a
/// terminal node, so ordinary graph evaluation transports descriptions, not pixels.
/// </summary>
public sealed class ShaderValue
{
    private readonly Func<Vector2, Vector4> _evaluate;

    private ShaderValue(Func<Vector2, Vector4> evaluate) => _evaluate = evaluate;

    public Vector4 Evaluate(Vector2 uv)
    {
        var value = _evaluate(uv);
        return new Vector4(
            float.IsFinite(value.X) ? value.X : 0f,
            float.IsFinite(value.Y) ? value.Y : 0f,
            float.IsFinite(value.Z) ? value.Z : 0f,
            float.IsFinite(value.W) ? value.W : 0f);
    }

    public static ShaderValue Uv() => new(uv => new Vector4(uv.X, uv.Y, 0f, 1f));
    public static ShaderValue Scalar(float value) => new(_ => new Vector4(value, value, value, value));
    public static ShaderValue Color(MediaColor color) =>
        new(_ => new Vector4(color.R / 255f, color.G / 255f, color.B / 255f, color.A / 255f));
    public static ShaderValue Add(ShaderValue a, ShaderValue b) => new(uv => a.Evaluate(uv) + b.Evaluate(uv));
    public static ShaderValue Multiply(ShaderValue a, ShaderValue b) => new(uv => a.Evaluate(uv) * b.Evaluate(uv));
    public static ShaderValue Sine(ShaderValue value) => new(uv =>
    {
        var v = value.Evaluate(uv);
        return new Vector4(MathF.Sin(v.X), MathF.Sin(v.Y), MathF.Sin(v.Z), MathF.Sin(v.W));
    });
    public static ShaderValue Mix(ShaderValue a, ShaderValue b, ShaderValue factor) => new(uv =>
    {
        var x = a.Evaluate(uv);
        var y = b.Evaluate(uv);
        var t = Math.Clamp(factor.Evaluate(uv).X, 0f, 1f);
        return Vector4.Lerp(x, y, t);
    });
}

[Node(typeof(ShaderCategory), nameof(TextNode.ShaderCoordinatesNode),
    nameof(TextNode.ShaderCoordinatesNodeDescription), typeof(TextNode))]
public sealed class ShaderCoordinatesNode : NodeLogic
{
    [OutputPort(nameof(TextNode.ShaderValue), nameof(TextNode.ShaderValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.MediumPurple))]
    public ShaderValue Output
    {
        get => GetOutput<ShaderValue>() ?? ShaderValue.Uv();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Output = ShaderValue.Uv();
        return Task.CompletedTask;
    }
}

[Node(typeof(ShaderCategory), nameof(TextNode.ShaderConstantNode),
    nameof(TextNode.ShaderConstantNodeDescription), typeof(TextNode))]
public sealed class ShaderConstantNode : NodeLogic
{
    [InputPort(nameof(TextNode.Value), nameof(TextNode.ValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -1000000, Max = 1000000, Default = 1)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float Value
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.ShaderValue), nameof(TextNode.ShaderValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.MediumPurple))]
    public ShaderValue Output
    {
        get => GetOutput<ShaderValue>() ?? ShaderValue.Scalar(0);
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Output = ShaderValue.Scalar(Value);
        return Task.CompletedTask;
    }
}

[Node(typeof(ShaderCategory), nameof(TextNode.ShaderColorNode),
    nameof(TextNode.ShaderColorNodeDescription), typeof(TextNode))]
public sealed class ShaderColorNode : NodeLogic
{
    [InputPort(nameof(TextNode.ColorValue), nameof(TextNode.ColorValueDescription), typeof(TextNode))]
    [ColorPortControl(DefaultColor = "#FFFFFFFF")]
    [PortColorSetting(nameof(MediaColors.Gold))]
    public MediaColor Color
    {
        get => GetInput<MediaColor>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.ShaderValue), nameof(TextNode.ShaderValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.MediumPurple))]
    public ShaderValue Output
    {
        get => GetOutput<ShaderValue>() ?? ShaderValue.Color(Colors.White);
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Output = ShaderValue.Color(Color);
        return Task.CompletedTask;
    }
}

[Node(typeof(ShaderCategory), nameof(TextNode.ShaderAddNode),
    nameof(TextNode.ShaderAddNodeDescription), typeof(TextNode))]
public sealed class ShaderAddNode : NodeLogic
{
    [InputPort(nameof(TextNode.LeftOperand), nameof(TextNode.LeftOperandDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.MediumPurple))]
    public ShaderValue A
    {
        get => GetInput<ShaderValue>() ?? ShaderValue.Scalar(0);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.RightOperand), nameof(TextNode.RightOperandDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.MediumPurple))]
    public ShaderValue B
    {
        get => GetInput<ShaderValue>() ?? ShaderValue.Scalar(0);
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.ShaderValue), nameof(TextNode.ShaderValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.MediumPurple))]
    public ShaderValue Output
    {
        get => GetOutput<ShaderValue>() ?? ShaderValue.Scalar(0);
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Output = ShaderValue.Add(A, B);
        return Task.CompletedTask;
    }
}

[Node(typeof(ShaderCategory), nameof(TextNode.ShaderMultiplyNode),
    nameof(TextNode.ShaderMultiplyNodeDescription), typeof(TextNode))]
public sealed class ShaderMultiplyNode : NodeLogic
{
    [InputPort(nameof(TextNode.LeftOperand), nameof(TextNode.LeftOperandDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.MediumPurple))]
    public ShaderValue A
    {
        get => GetInput<ShaderValue>() ?? ShaderValue.Scalar(0);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.RightOperand), nameof(TextNode.RightOperandDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.MediumPurple))]
    public ShaderValue B
    {
        get => GetInput<ShaderValue>() ?? ShaderValue.Scalar(0);
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.ShaderValue), nameof(TextNode.ShaderValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.MediumPurple))]
    public ShaderValue Output
    {
        get => GetOutput<ShaderValue>() ?? ShaderValue.Scalar(0);
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Output = ShaderValue.Multiply(A, B);
        return Task.CompletedTask;
    }
}

[Node(typeof(ShaderCategory), nameof(TextNode.ShaderSineNode),
    nameof(TextNode.ShaderSineNodeDescription), typeof(TextNode))]
public sealed class ShaderSineNode : NodeLogic
{
    [InputPort(nameof(TextNode.ShaderValue), nameof(TextNode.ShaderValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.MediumPurple))]
    public ShaderValue Value
    {
        get => GetInput<ShaderValue>() ?? ShaderValue.Scalar(0);
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.ShaderValue), nameof(TextNode.ShaderValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.MediumPurple))]
    public ShaderValue Output
    {
        get => GetOutput<ShaderValue>() ?? ShaderValue.Scalar(0);
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Output = ShaderValue.Sine(Value);
        return Task.CompletedTask;
    }
}

[Node(typeof(ShaderCategory), nameof(TextNode.ShaderMixNode),
    nameof(TextNode.ShaderMixNodeDescription), typeof(TextNode))]
public sealed class ShaderMixNode : NodeLogic
{
    [InputPort(nameof(TextNode.StartValue), nameof(TextNode.StartValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.MediumPurple))]
    public ShaderValue A
    {
        get => GetInput<ShaderValue>() ?? ShaderValue.Scalar(0);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.EndValue), nameof(TextNode.EndValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.MediumPurple))]
    public ShaderValue B
    {
        get => GetInput<ShaderValue>() ?? ShaderValue.Scalar(1);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.InterpolationFactor), nameof(TextNode.InterpolationFactorDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.MediumPurple))]
    public ShaderValue Factor
    {
        get => GetInput<ShaderValue>() ?? ShaderValue.Scalar(0.5f);
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.ShaderValue), nameof(TextNode.ShaderValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.MediumPurple))]
    public ShaderValue Output
    {
        get => GetOutput<ShaderValue>() ?? ShaderValue.Scalar(0);
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Output = ShaderValue.Mix(A, B, Factor);
        return Task.CompletedTask;
    }
}

[Node(typeof(ShaderCategory), nameof(TextNode.ShaderTextureNode),
    nameof(TextNode.ShaderTextureNodeDescription), typeof(TextNode))]
public sealed class ShaderTextureNode : NodeLogic
{
    private ID2D1CommandList? _commandList;

    [InputPort(nameof(TextNode.ShaderValue), nameof(TextNode.ShaderValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.MediumPurple))]
    public ShaderValue Shader
    {
        get => GetInput<ShaderValue>() ?? ShaderValue.Color(Colors.White);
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
        var dc = EvaluationContext.Devices.DeviceContext;
        var commandList = dc.CreateCommandList();
        try
        {
            using var previousTarget = dc.Target;
            var previousTransform = dc.Transform;
            var previousAntialiasMode = dc.AntialiasMode;
            try
            {
                dc.Target = commandList;
                dc.AntialiasMode = AntialiasMode.Aliased;
                dc.Transform = Matrix3x2.Identity;
                dc.BeginDraw();
                try
                {
                    // A bounded CPU interpreter is deliberately used as the first
                    // backend. The expression graph itself is backend-independent.
                    var brushes = new Dictionary<uint, ID2D1SolidColorBrush>();
                    try
                    {
                        for (var y = 0; y < height; y++)
                        for (var x = 0; x < width; x++)
                        {
                            var uv = new Vector2(
                                width > 1 ? x / (float)(width - 1) : 0f,
                                height > 1 ? y / (float)(height - 1) : 0f);
                            var color = Vector4.Clamp(Shader.Evaluate(uv), Vector4.Zero, Vector4.One);
                            var r = (byte)MathF.Round(color.X * 255f);
                            var g = (byte)MathF.Round(color.Y * 255f);
                            var b = (byte)MathF.Round(color.Z * 255f);
                            var a = (byte)MathF.Round(color.W * 255f);
                            var key = (uint)(r | (g << 8) | (b << 16) | (a << 24));
                            if (!brushes.TryGetValue(key, out var brush))
                            {
                                brush = dc.CreateSolidColorBrush(new Color4(
                                    r / 255f, g / 255f, b / 255f, a / 255f));
                                brushes.Add(key, brush);
                            }

                            dc.FillRectangle(new Rect(x, y, 1, 1), brush);
                        }
                    }
                    finally
                    {
                        foreach (var brush in brushes.Values)
                            brush.Dispose();
                    }
                }
                finally
                {
                    dc.EndDraw();
                }
            }
            finally
            {
                dc.Transform = previousTransform;
                dc.AntialiasMode = previousAntialiasMode;
                dc.Target = previousTarget;
            }

            commandList.Close();
        }
        catch
        {
            commandList.Dispose();
            throw;
        }

        _commandList?.Dispose();
        _commandList = commandList;
        Output = new ImageWrapper { Image = _commandList };
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _commandList?.Dispose();
        _commandList = null;
        base.Dispose();
    }
}

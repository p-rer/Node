using System.Windows.Media;
using Node.Editor.Attributes;
using Node.Graph;
using Node.Graph.Attributes;
using Node.Localize;
using Node.ValueTypes;
using Vortice.Direct2D1;
using Vortice.Mathematics;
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
    private ID2D1CommandList? _commandList;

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
        var variables = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["x"] = 0,
            ["y"] = 0,
            ["u"] = 0,
            ["v"] = 0
        };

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
                    var brushes = new Dictionary<uint, ID2D1SolidColorBrush>();
                    try
                    {
                        for (var y = 0; y < height; y++)
                        for (var x = 0; x < width; x++)
                        {
                            var u = width > 1 ? x / (double)(width - 1) : 0d;
                            var v = height > 1 ? y / (double)(height - 1) : 0d;
                            variables["x"] = variables["u"] = u;
                            variables["y"] = variables["v"] = v;

                            Span<byte> rgba = stackalloc byte[4];
                            for (var channel = 0; channel < channels.Length; channel++)
                            {
                                double value;
                                try
                                {
                                    value = channels[channel].Evaluate(variables);
                                }
                                catch (ArithmeticException)
                                {
                                    value = 0;
                                }

                                rgba[channel] = (byte)Math.Clamp(
                                    double.IsFinite(value) ? Math.Round(value * 255d) : 0d, 0d, 255d);
                            }

                            var key = (uint)(rgba[0] | (rgba[1] << 8) | (rgba[2] << 16) | (rgba[3] << 24));
                            if (!brushes.TryGetValue(key, out var brush))
                            {
                                brush = dc.CreateSolidColorBrush(new Color4(
                                    rgba[0] / 255f, rgba[1] / 255f, rgba[2] / 255f, rgba[3] / 255f));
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

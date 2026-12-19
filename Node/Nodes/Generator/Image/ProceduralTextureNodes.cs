using System.ComponentModel.DataAnnotations;
using System.Numerics;
using Node.Editor.Attributes;
using Node.Graph;
using Node.Graph.Attributes;
using Node.Localize;
using Node.ValueTypes;
using Vortice.Direct2D1;
using Vortice.Direct2D1.Effects;
using Vortice.Mathematics;
using MediaColor = System.Windows.Media.Color;
using MediaColors = System.Windows.Media.Colors;

namespace Node.Nodes.Generator.Image;

public enum ProceduralGradientKind
{
    [Display(Name = nameof(TextNode.GradientLinear), ResourceType = typeof(TextNode))]
    Linear,

    [Display(Name = nameof(TextNode.GradientRadial), ResourceType = typeof(TextNode))]
    Radial
}

internal static class ProceduralImageHelper
{
    public static Color4 ToColor4(MediaColor c)
    {
        return new Color4(c.R / 255f, c.G / 255f, c.B / 255f, c.A / 255f);
    }

    public static float ClampFinite(float value, float min, float max, float fallback)
    {
        return float.IsFinite(value) ? Math.Clamp(value, min, max) : fallback;
    }

    public static float MaxFinite(float value, float min, float fallback)
    {
        return float.IsFinite(value) ? MathF.Max(min, value) : fallback;
    }

    public static ID2D1CommandList RenderToCommandList(ID2D1DeviceContext dc, Action<ID2D1DeviceContext> draw)
    {
        var commandList = dc.CreateCommandList();
        try
        {
            using var prevTarget = dc.Target;
            var prevTransform = dc.Transform;
            try
            {
                dc.Target = commandList;
                dc.BeginDraw();
                try
                {
                    dc.Transform = Matrix3x2.Identity;
                    draw(dc);
                }
                finally
                {
                    dc.EndDraw();
                }
            }
            finally
            {
                dc.Transform = prevTransform;
                dc.Target = prevTarget;
            }

            commandList.Close();
            return commandList;
        }
        catch
        {
            commandList.Dispose();
            throw;
        }
    }
}

[Node(typeof(ImageSourceCategory), nameof(TextNode.SolidColorImageNode),
    nameof(TextNode.SolidColorImageNodeDescription), typeof(TextNode))]
public class SolidColorImageNode : NodeLogic
{
    private ID2D1CommandList? _commandList;

    [InputPort(nameof(TextNode.ShapeWidthLabel), nameof(TextNode.ShapeWidthDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 8192, Digits = 0, Default = 512f)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float Width
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ShapeHeightLabel), nameof(TextNode.ShapeHeightDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 8192, Digits = 0, Default = 512f)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float Height
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ColorValue), nameof(TextNode.ColorValueDescription), typeof(TextNode))]
    [ColorPortControl(DefaultColor = "#FFFFFFFF")]
    [PortColorSetting(nameof(MediaColors.Gold))]
    public MediaColor Color
    {
        get => GetInput<MediaColor>();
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

        var dc = EvaluationContext.Devices.DeviceContext;
        var w = ProceduralImageHelper.ClampFinite(Width, 1f, 8192f, 512f);
        var h = ProceduralImageHelper.ClampFinite(Height, 1f, 8192f, 512f);
        using var brush = dc.CreateSolidColorBrush(ProceduralImageHelper.ToColor4(Color));
        var commandList = ProceduralImageHelper.RenderToCommandList(dc, ctx =>
            ctx.FillRectangle(new Rect(-w * 0.5f, -h * 0.5f, w, h), brush));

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

[Node(typeof(ImageSourceCategory), nameof(TextNode.CheckerTextureNode), nameof(TextNode.CheckerTextureNodeDescription),
    typeof(TextNode))]
public class CheckerTextureNode : NodeLogic
{
    private ID2D1CommandList? _commandList;

    [InputPort(nameof(TextNode.ShapeWidthLabel), nameof(TextNode.ShapeWidthDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 8192, Digits = 0, Default = 512f)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float Width
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ShapeHeightLabel), nameof(TextNode.ShapeHeightDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 8192, Digits = 0, Default = 512f)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float Height
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.CellSizeLabel), nameof(TextNode.CellSizeDescription), typeof(TextNode))]
    [NumberPortControl(Min = 4, Max = 2048, Default = 64f)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float CellSize
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ColorALabel), nameof(TextNode.ColorValueDescription), typeof(TextNode))]
    [ColorPortControl(DefaultColor = "#FFFFFFFF")]
    [PortColorSetting(nameof(MediaColors.Gold))]
    public MediaColor ColorA
    {
        get => GetInput<MediaColor>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ColorBLabel), nameof(TextNode.ColorValueDescription), typeof(TextNode))]
    [ColorPortControl(DefaultColor = "#FF202020")]
    [PortColorSetting(nameof(MediaColors.Gold))]
    public MediaColor ColorB
    {
        get => GetInput<MediaColor>();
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

        var dc = EvaluationContext.Devices.DeviceContext;
        var w = ProceduralImageHelper.ClampFinite(Width, 1f, 8192f, 512f);
        var h = ProceduralImageHelper.ClampFinite(Height, 1f, 8192f, 512f);
        var cell = ProceduralImageHelper.MaxFinite(CellSize, 4f, 64f);
        using var brushA = dc.CreateSolidColorBrush(ProceduralImageHelper.ToColor4(ColorA));
        using var brushB = dc.CreateSolidColorBrush(ProceduralImageHelper.ToColor4(ColorB));

        var left = -w * 0.5f;
        var top = -h * 0.5f;
        var cols = Math.Min(256, (int)MathF.Ceiling(w / cell));
        var rows = Math.Min(256, (int)MathF.Ceiling(h / cell));

        var commandList = ProceduralImageHelper.RenderToCommandList(dc, ctx =>
        {
            ctx.PushAxisAlignedClip(new Rect(left, top, w, h), AntialiasMode.Aliased);
            try
            {
                ctx.FillRectangle(new Rect(left, top, w, h), brushB);
                for (var r = 0; r < rows; r++)
                for (var c = 0; c < cols; c++)
                    if (((r + c) & 1) == 0)
                        ctx.FillRectangle(new Rect(left + c * cell, top + r * cell, cell, cell), brushA);
            }
            finally
            {
                ctx.PopAxisAlignedClip();
            }
        });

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

[Node(typeof(ImageSourceCategory), nameof(TextNode.GradientTextureNode),
    nameof(TextNode.GradientTextureNodeDescription), typeof(TextNode))]
public class GradientTextureNode : NodeLogic
{
    private ID2D1CommandList? _commandList;

    [InputPort(nameof(TextNode.ShapeWidthLabel), nameof(TextNode.ShapeWidthDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 8192, Digits = 0, Default = 512f)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float Width
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ShapeHeightLabel), nameof(TextNode.ShapeHeightDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 8192, Digits = 0, Default = 512f)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float Height
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.OperationLabel), nameof(TextNode.GradientKindDescription), typeof(TextNode))]
    [EnumPortControl(Default = 0, IsEditable = false, Items = typeof(ProceduralGradientKind))]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public int Kind
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Angle), nameof(TextNode.AngleDescription), typeof(TextNode))]
    [NumberPortControl(Min = -3600, Max = 3600, Default = 0f, Unit = "°")]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float Angle
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ColorALabel), nameof(TextNode.ColorValueDescription), typeof(TextNode))]
    [ColorPortControl(DefaultColor = "#FF000000")]
    [PortColorSetting(nameof(MediaColors.Gold))]
    public MediaColor ColorA
    {
        get => GetInput<MediaColor>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ColorBLabel), nameof(TextNode.ColorValueDescription), typeof(TextNode))]
    [ColorPortControl(DefaultColor = "#FFFFFFFF")]
    [PortColorSetting(nameof(MediaColors.Gold))]
    public MediaColor ColorB
    {
        get => GetInput<MediaColor>();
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

        var dc = EvaluationContext.Devices.DeviceContext;
        var w = ProceduralImageHelper.ClampFinite(Width, 1f, 8192f, 512f);
        var h = ProceduralImageHelper.ClampFinite(Height, 1f, 8192f, 512f);
        var angle = float.IsFinite(Angle) ? Angle : 0f;

        var stops = new[]
        {
            new GradientStop(0f, ProceduralImageHelper.ToColor4(ColorA)),
            new GradientStop(1f, ProceduralImageHelper.ToColor4(ColorB))
        };
        using var stopCollection = dc.CreateGradientStopCollection(stops);

        ID2D1Brush brush;
        if ((ProceduralGradientKind)Kind == ProceduralGradientKind.Radial)
        {
            brush = dc.CreateRadialGradientBrush(
                new RadialGradientBrushProperties(Vector2.Zero, Vector2.Zero, w * 0.5f, h * 0.5f),
                stopCollection);
        }
        else
        {
            var rad = angle * (MathF.PI / 180f);
            var dx = MathF.Cos(rad) * w * 0.5f;
            var dy = MathF.Sin(rad) * h * 0.5f;
            brush = dc.CreateLinearGradientBrush(
                new LinearGradientBrushProperties(new Vector2(-dx, -dy), new Vector2(dx, dy)),
                stopCollection);
        }

        ID2D1CommandList commandList;
        using (brush)
        {
            commandList = ProceduralImageHelper.RenderToCommandList(dc, ctx =>
                ctx.FillRectangle(new Rect(-w * 0.5f, -h * 0.5f, w, h), brush));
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

[Node(typeof(ImageSourceCategory), nameof(TextNode.StripeTextureNode), nameof(TextNode.StripeTextureNodeDescription),
    typeof(TextNode))]
public class StripeTextureNode : NodeLogic
{
    private ID2D1CommandList? _commandList;

    [InputPort(nameof(TextNode.ShapeWidthLabel), nameof(TextNode.ShapeWidthDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 8192, Digits = 0, Default = 512f)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float Width
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ShapeHeightLabel), nameof(TextNode.ShapeHeightDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 8192, Digits = 0, Default = 512f)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float Height
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.StripeWidthLabel), nameof(TextNode.StripeWidthDescription), typeof(TextNode))]
    [NumberPortControl(Min = 4, Max = 2048, Default = 40f)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float StripeWidth
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Angle), nameof(TextNode.AngleDescription), typeof(TextNode))]
    [NumberPortControl(Min = -3600, Max = 3600, Default = 45f, Unit = "°")]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float Angle
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.PhaseLabel), nameof(TextNode.PhaseDescription), typeof(TextNode))]
    [NumberPortControl(Min = -10000, Max = 10000, Default = 0f)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float Phase
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ColorALabel), nameof(TextNode.ColorValueDescription), typeof(TextNode))]
    [ColorPortControl(DefaultColor = "#FFFFFFFF")]
    [PortColorSetting(nameof(MediaColors.Gold))]
    public MediaColor ColorA
    {
        get => GetInput<MediaColor>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ColorBLabel), nameof(TextNode.ColorValueDescription), typeof(TextNode))]
    [ColorPortControl(DefaultColor = "#FF202020")]
    [PortColorSetting(nameof(MediaColors.Gold))]
    public MediaColor ColorB
    {
        get => GetInput<MediaColor>();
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

        var dc = EvaluationContext.Devices.DeviceContext;
        var w = ProceduralImageHelper.ClampFinite(Width, 1f, 8192f, 512f);
        var h = ProceduralImageHelper.ClampFinite(Height, 1f, 8192f, 512f);
        var sw = ProceduralImageHelper.MaxFinite(StripeWidth, 4f, 40f);
        var angle = float.IsFinite(Angle) ? Angle : 0f;
        var phase = float.IsFinite(Phase) ? Phase : 0f;
        var diag = MathF.Sqrt(w * w + h * h);
        var period = sw * 2f;
        var offset = (phase % period + period) % period;

        using var brushA = dc.CreateSolidColorBrush(ProceduralImageHelper.ToColor4(ColorA));
        using var brushB = dc.CreateSolidColorBrush(ProceduralImageHelper.ToColor4(ColorB));

        var commandList = ProceduralImageHelper.RenderToCommandList(dc, ctx =>
        {
            ctx.PushAxisAlignedClip(new Rect(-w * 0.5f, -h * 0.5f, w, h), AntialiasMode.PerPrimitive);
            try
            {
                ctx.FillRectangle(new Rect(-w * 0.5f, -h * 0.5f, w, h), brushB);
                ctx.Transform = Matrix3x2.CreateRotation(angle * (MathF.PI / 180f));
                var startX = -diag * 0.5f - period + offset;
                var count = Math.Min(512, (int)MathF.Ceiling((diag + period * 2f) / period));
                for (var i = 0; i < count; i++)
                    ctx.FillRectangle(new Rect(startX + i * period, -diag * 0.5f, sw, diag), brushA);
            }
            finally
            {
                ctx.Transform = Matrix3x2.Identity;
                ctx.PopAxisAlignedClip();
            }
        });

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

[Node(typeof(ImageSourceCategory), nameof(TextNode.GridTextureNode), nameof(TextNode.GridTextureNodeDescription),
    typeof(TextNode))]
public class GridTextureNode : NodeLogic
{
    private ID2D1CommandList? _commandList;

    [InputPort(nameof(TextNode.ShapeWidthLabel), nameof(TextNode.ShapeWidthDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 8192, Digits = 0, Default = 512f)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float Width
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ShapeHeightLabel), nameof(TextNode.ShapeHeightDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 8192, Digits = 0, Default = 512f)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float Height
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.CellSizeLabel), nameof(TextNode.CellSizeDescription), typeof(TextNode))]
    [NumberPortControl(Min = 8, Max = 2048, Default = 64f)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float CellSize
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.StrokeWidthLabel), nameof(TextNode.StrokeWidthDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0.5f, Max = 200, Default = 2f)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float LineWidth
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ColorALabel), nameof(TextNode.ColorValueDescription), typeof(TextNode))]
    [ColorPortControl(DefaultColor = "#FFFFFFFF")]
    [PortColorSetting(nameof(MediaColors.Gold))]
    public MediaColor LineColor
    {
        get => GetInput<MediaColor>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ColorBLabel), nameof(TextNode.ColorValueDescription), typeof(TextNode))]
    [ColorPortControl(DefaultColor = "#00000000")]
    [PortColorSetting(nameof(MediaColors.Gold))]
    public MediaColor BackgroundColor
    {
        get => GetInput<MediaColor>();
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

        var dc = EvaluationContext.Devices.DeviceContext;
        var w = ProceduralImageHelper.ClampFinite(Width, 1f, 8192f, 512f);
        var h = ProceduralImageHelper.ClampFinite(Height, 1f, 8192f, 512f);
        var cell = ProceduralImageHelper.MaxFinite(CellSize, 8f, 64f);
        var lw = ProceduralImageHelper.MaxFinite(LineWidth, 0.5f, 2f);
        var left = -w * 0.5f;
        var top = -h * 0.5f;

        using var lineBrush = dc.CreateSolidColorBrush(ProceduralImageHelper.ToColor4(LineColor));
        using var bgBrush = dc.CreateSolidColorBrush(ProceduralImageHelper.ToColor4(BackgroundColor));

        var commandList = ProceduralImageHelper.RenderToCommandList(dc, ctx =>
        {
            ctx.PushAxisAlignedClip(new Rect(left, top, w, h), AntialiasMode.PerPrimitive);
            try
            {
                if (BackgroundColor.A > 0)
                    ctx.FillRectangle(new Rect(left, top, w, h), bgBrush);

                var cols = Math.Min(256, (int)MathF.Ceiling(w / cell));
                var rows = Math.Min(256, (int)MathF.Ceiling(h / cell));
                for (var c = 0; c <= cols; c++)
                {
                    var x = left + c * cell;
                    ctx.DrawLine(new Vector2(x, top), new Vector2(x, top + h), lineBrush, lw);
                }

                for (var r = 0; r <= rows; r++)
                {
                    var y = top + r * cell;
                    ctx.DrawLine(new Vector2(left, y), new Vector2(left + w, y), lineBrush, lw);
                }
            }
            finally
            {
                ctx.PopAxisAlignedClip();
            }
        });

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

[Node(typeof(ImageSourceCategory), nameof(TextNode.NoiseTextureImageNode),
    nameof(TextNode.NoiseTextureImageNodeDescription), typeof(TextNode))]
public class NoiseTextureImageNode : NodeLogic
{
    private Crop? _crop;
    private ID2D1Image? _output;
    private Turbulence? _turbulence;

    [InputPort(nameof(TextNode.ShapeWidthLabel), nameof(TextNode.ShapeWidthDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 8192, Digits = 0, Default = 512f)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float Width
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ShapeHeightLabel), nameof(TextNode.ShapeHeightDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 8192, Digits = 0, Default = 512f)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float Height
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.FrequencyLabel), nameof(TextNode.FrequencyDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0.0005f, Max = 0.5f, Digits = 4, Default = 0.01f)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float Frequency
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.OctavesLabel), nameof(TextNode.OctavesDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 8, Digits = 0, Default = 3)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public int Octaves
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Seed), nameof(TextNode.SeedDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 10000, Digits = 0, Default = 0)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public int Seed
    {
        get => GetInput<int>();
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

        var dc = EvaluationContext.Devices.DeviceContext;
        var w = ProceduralImageHelper.ClampFinite(Width, 1f, 8192f, 512f);
        var h = ProceduralImageHelper.ClampFinite(Height, 1f, 8192f, 512f);
        var freq = ProceduralImageHelper.ClampFinite(Frequency, 0.0005f, 0.5f, 0.01f);

        _turbulence ??= new Turbulence(dc);
        _turbulence.BaseFrequency = new Vector2(freq, freq);
        _turbulence.Size = new Vector2(w, h);
        _turbulence.NumOctaves = Math.Clamp(Octaves, 1, 8);
        _turbulence.Seed = Math.Max(0, Seed);
        _turbulence.Offset = new Vector2(-w * 0.5f, -h * 0.5f);

        _crop ??= new Crop(dc);
        using (var turbOutput = _turbulence.Output)
        {
            _crop.SetInput(0, turbOutput, true);
        }

        _crop.Rectangle = new Vector4(-w * 0.5f, -h * 0.5f, w * 0.5f, h * 0.5f);

        _output?.Dispose();
        _output = _crop.Output;
        Output = new ImageWrapper { Image = _output };
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _output?.Dispose();
        _output = null;
        _crop?.Dispose();
        _crop = null;
        _turbulence?.Dispose();
        _turbulence = null;
        base.Dispose();
    }
}
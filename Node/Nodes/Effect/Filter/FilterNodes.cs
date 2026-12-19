using System.ComponentModel.DataAnnotations;
using System.Numerics;
using Node.Editor.Attributes;
using Node.Graph;
using Node.Graph.Attributes;
using Node.Localize;
using Node.ValueTypes;
using Vortice.Direct2D1;
using Vortice.Direct2D1.Effects;
using MediaColor = System.Windows.Media.Color;
using MediaColors = System.Windows.Media.Colors;

namespace Node.Nodes.Effect.Filter;

public enum MorphologyKind
{
    [Display(Name = nameof(TextNode.MorphologyErode), ResourceType = typeof(TextNode))]
    Erode,

    [Display(Name = nameof(TextNode.MorphologyDilate), ResourceType = typeof(TextNode))]
    Dilate
}

[Node(typeof(FilterCategory), nameof(TextNode.GaussianBlurNode), nameof(TextNode.GaussianBlurNodeDescription),
    typeof(TextNode))]
public class GaussianBlurNode : NodeLogic
{
    private GaussianBlur? _effect;
    private ID2D1Image? _output;

    [InputPort(nameof(TextNode.InputImagePortLabel), nameof(TextNode.FilterInputImageDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.CornflowerBlue))]
    public ImageWrapper? Input
    {
        get => GetInput<ImageWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.BlurRadiusLabel), nameof(TextNode.BlurRadiusDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 250, Default = 5f)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float StandardDeviation
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutputImagePortLabel), nameof(TextNode.FilterOutputImageDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.CornflowerBlue))]
    public ImageWrapper? Output
    {
        get => GetOutput<ImageWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        if (EvaluationContext is null) return Task.FromException(new NullReferenceException(nameof(EvaluationContext)));
        if (Input?.Image is null || Input.Image.NativePointer == nint.Zero)
            return Task.FromException(new NullReferenceException(nameof(Input)));

        _effect ??= new GaussianBlur(EvaluationContext.Devices.DeviceContext);
        _effect.SetInput(0, Input.Image, false);
        _effect.StandardDeviation = Math.Clamp(StandardDeviation, 0f, 250f);

        _output?.Dispose();
        _output = _effect.Output;
        Output = new ImageWrapper { Image = _output };
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _output?.Dispose();
        _output = null;
        _effect?.Dispose();
        _effect = null;
        base.Dispose();
    }
}

[Node(typeof(FilterCategory), nameof(TextNode.DirectionalBlurNode), nameof(TextNode.DirectionalBlurNodeDescription),
    typeof(TextNode))]
public class DirectionalBlurNode : NodeLogic
{
    private DirectionalBlur? _effect;
    private ID2D1Image? _output;

    [InputPort(nameof(TextNode.InputImagePortLabel), nameof(TextNode.FilterInputImageDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.CornflowerBlue))]
    public ImageWrapper? Input
    {
        get => GetInput<ImageWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.BlurRadiusLabel), nameof(TextNode.BlurRadiusDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 250, Default = 8f)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float StandardDeviation
    {
        get => GetInput<float>();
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

    [OutputPort(nameof(TextNode.OutputImagePortLabel), nameof(TextNode.FilterOutputImageDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.CornflowerBlue))]
    public ImageWrapper? Output
    {
        get => GetOutput<ImageWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        if (EvaluationContext is null) return Task.FromException(new NullReferenceException(nameof(EvaluationContext)));
        if (Input?.Image is null || Input.Image.NativePointer == nint.Zero)
            return Task.FromException(new NullReferenceException(nameof(Input)));

        _effect ??= new DirectionalBlur(EvaluationContext.Devices.DeviceContext);
        _effect.SetInput(0, Input.Image, false);
        _effect.StandardDeviation = Math.Clamp(StandardDeviation, 0f, 250f);
        _effect.Angle = Angle;

        _output?.Dispose();
        _output = _effect.Output;
        Output = new ImageWrapper { Image = _output };
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _output?.Dispose();
        _output = null;
        _effect?.Dispose();
        _effect = null;
        base.Dispose();
    }
}

[Node(typeof(FilterCategory), nameof(TextNode.HueRotationNode), nameof(TextNode.HueRotationNodeDescription),
    typeof(TextNode))]
public class HueRotationNode : NodeLogic
{
    private HueRotation? _effect;
    private ID2D1Image? _output;

    [InputPort(nameof(TextNode.InputImagePortLabel), nameof(TextNode.FilterInputImageDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.CornflowerBlue))]
    public ImageWrapper? Input
    {
        get => GetInput<ImageWrapper>();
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

    [OutputPort(nameof(TextNode.OutputImagePortLabel), nameof(TextNode.FilterOutputImageDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.CornflowerBlue))]
    public ImageWrapper? Output
    {
        get => GetOutput<ImageWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        if (EvaluationContext is null) return Task.FromException(new NullReferenceException(nameof(EvaluationContext)));
        if (Input?.Image is null || Input.Image.NativePointer == nint.Zero)
            return Task.FromException(new NullReferenceException(nameof(Input)));

        _effect ??= new HueRotation(EvaluationContext.Devices.DeviceContext);
        _effect.SetInput(0, Input.Image, false);
        _effect.Angle = (Angle % 360f + 360f) % 360f;

        _output?.Dispose();
        _output = _effect.Output;
        Output = new ImageWrapper { Image = _output };
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _output?.Dispose();
        _output = null;
        _effect?.Dispose();
        _effect = null;
        base.Dispose();
    }
}

[Node(typeof(FilterCategory), nameof(TextNode.SaturationImageNode), nameof(TextNode.SaturationImageNodeDescription),
    typeof(TextNode))]
public class SaturationImageNode : NodeLogic
{
    private Saturation? _effect;
    private ID2D1Image? _output;

    [InputPort(nameof(TextNode.InputImagePortLabel), nameof(TextNode.FilterInputImageDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.CornflowerBlue))]
    public ImageWrapper? Input
    {
        get => GetInput<ImageWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Saturation), nameof(TextNode.SaturationScaleDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 3, Default = 1f)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float Value
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutputImagePortLabel), nameof(TextNode.FilterOutputImageDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.CornflowerBlue))]
    public ImageWrapper? Output
    {
        get => GetOutput<ImageWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        if (EvaluationContext is null) return Task.FromException(new NullReferenceException(nameof(EvaluationContext)));
        if (Input?.Image is null || Input.Image.NativePointer == nint.Zero)
            return Task.FromException(new NullReferenceException(nameof(Input)));

        _effect ??= new Saturation(EvaluationContext.Devices.DeviceContext);
        _effect.SetInput(0, Input.Image, false);
        _effect.Value = Math.Clamp(Value, 0f, 3f);

        _output?.Dispose();
        _output = _effect.Output;
        Output = new ImageWrapper { Image = _output };
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _output?.Dispose();
        _output = null;
        _effect?.Dispose();
        _effect = null;
        base.Dispose();
    }
}

[Node(typeof(FilterCategory), nameof(TextNode.ContrastImageNode), nameof(TextNode.ContrastImageNodeDescription),
    typeof(TextNode))]
public class ContrastImageNode : NodeLogic
{
    private Contrast? _effect;
    private ID2D1Image? _output;

    [InputPort(nameof(TextNode.InputImagePortLabel), nameof(TextNode.FilterInputImageDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.CornflowerBlue))]
    public ImageWrapper? Input
    {
        get => GetInput<ImageWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ContrastLabel), nameof(TextNode.ContrastDescription), typeof(TextNode))]
    [NumberPortControl(Min = -1, Max = 1, Default = 0f)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float Value
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutputImagePortLabel), nameof(TextNode.FilterOutputImageDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.CornflowerBlue))]
    public ImageWrapper? Output
    {
        get => GetOutput<ImageWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        if (EvaluationContext is null) return Task.FromException(new NullReferenceException(nameof(EvaluationContext)));
        if (Input?.Image is null || Input.Image.NativePointer == nint.Zero)
            return Task.FromException(new NullReferenceException(nameof(Input)));

        _effect ??= new Contrast(EvaluationContext.Devices.DeviceContext);
        _effect.SetInput(0, Input.Image, false);
        _effect.Value = Math.Clamp(Value, -1f, 1f);

        _output?.Dispose();
        _output = _effect.Output;
        Output = new ImageWrapper { Image = _output };
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _output?.Dispose();
        _output = null;
        _effect?.Dispose();
        _effect = null;
        base.Dispose();
    }
}

[Node(typeof(FilterCategory), nameof(TextNode.ExposureImageNode), nameof(TextNode.ExposureImageNodeDescription),
    typeof(TextNode))]
public class ExposureImageNode : NodeLogic
{
    private Exposure? _effect;
    private ID2D1Image? _output;

    [InputPort(nameof(TextNode.InputImagePortLabel), nameof(TextNode.FilterInputImageDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.CornflowerBlue))]
    public ImageWrapper? Input
    {
        get => GetInput<ImageWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ExposureLabel), nameof(TextNode.ExposureDescription), typeof(TextNode))]
    [NumberPortControl(Min = -2, Max = 2, Default = 0f)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float Value
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutputImagePortLabel), nameof(TextNode.FilterOutputImageDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.CornflowerBlue))]
    public ImageWrapper? Output
    {
        get => GetOutput<ImageWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        if (EvaluationContext is null) return Task.FromException(new NullReferenceException(nameof(EvaluationContext)));
        if (Input?.Image is null || Input.Image.NativePointer == nint.Zero)
            return Task.FromException(new NullReferenceException(nameof(Input)));

        _effect ??= new Exposure(EvaluationContext.Devices.DeviceContext);
        _effect.SetInput(0, Input.Image, false);
        _effect.Value = Math.Clamp(Value, -2f, 2f);

        _output?.Dispose();
        _output = _effect.Output;
        Output = new ImageWrapper { Image = _output };
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _output?.Dispose();
        _output = null;
        _effect?.Dispose();
        _effect = null;
        base.Dispose();
    }
}

[Node(typeof(FilterCategory), nameof(TextNode.TemperatureTintNode), nameof(TextNode.TemperatureTintNodeDescription),
    typeof(TextNode))]
public class TemperatureTintNode : NodeLogic
{
    private TemperatureAndTint? _effect;
    private ID2D1Image? _output;

    [InputPort(nameof(TextNode.InputImagePortLabel), nameof(TextNode.FilterInputImageDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.CornflowerBlue))]
    public ImageWrapper? Input
    {
        get => GetInput<ImageWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.TemperatureLabel), nameof(TextNode.TemperatureShiftDescription), typeof(TextNode))]
    [NumberPortControl(Min = -1, Max = 1, Default = 0f)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float Temperature
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.TintLabel), nameof(TextNode.TintDescription), typeof(TextNode))]
    [NumberPortControl(Min = -1, Max = 1, Default = 0f)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float Tint
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutputImagePortLabel), nameof(TextNode.FilterOutputImageDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.CornflowerBlue))]
    public ImageWrapper? Output
    {
        get => GetOutput<ImageWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        if (EvaluationContext is null) return Task.FromException(new NullReferenceException(nameof(EvaluationContext)));
        if (Input?.Image is null || Input.Image.NativePointer == nint.Zero)
            return Task.FromException(new NullReferenceException(nameof(Input)));

        _effect ??= new TemperatureAndTint(EvaluationContext.Devices.DeviceContext);
        _effect.SetInput(0, Input.Image, false);
        _effect.Temperature = Math.Clamp(Temperature, -1f, 1f);
        _effect.Tint = Math.Clamp(Tint, -1f, 1f);

        _output?.Dispose();
        _output = _effect.Output;
        Output = new ImageWrapper { Image = _output };
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _output?.Dispose();
        _output = null;
        _effect?.Dispose();
        _effect = null;
        base.Dispose();
    }
}

[Node(typeof(FilterCategory), nameof(TextNode.InvertImageNode), nameof(TextNode.InvertImageNodeDescription),
    typeof(TextNode))]
public class InvertImageNode : NodeLogic
{
    private Invert? _effect;
    private ID2D1Image? _output;

    [InputPort(nameof(TextNode.InputImagePortLabel), nameof(TextNode.FilterInputImageDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.CornflowerBlue))]
    public ImageWrapper? Input
    {
        get => GetInput<ImageWrapper>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutputImagePortLabel), nameof(TextNode.FilterOutputImageDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.CornflowerBlue))]
    public ImageWrapper? Output
    {
        get => GetOutput<ImageWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        if (EvaluationContext is null) return Task.FromException(new NullReferenceException(nameof(EvaluationContext)));
        if (Input?.Image is null || Input.Image.NativePointer == nint.Zero)
            return Task.FromException(new NullReferenceException(nameof(Input)));

        _effect ??= new Invert(EvaluationContext.Devices.DeviceContext);
        _effect.SetInput(0, Input.Image, false);

        _output?.Dispose();
        _output = _effect.Output;
        Output = new ImageWrapper { Image = _output };
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _output?.Dispose();
        _output = null;
        _effect?.Dispose();
        _effect = null;
        base.Dispose();
    }
}

[Node(typeof(FilterCategory), nameof(TextNode.GrayscaleImageNode), nameof(TextNode.GrayscaleImageNodeDescription),
    typeof(TextNode))]
public class GrayscaleImageNode : NodeLogic
{
    private Grayscale? _effect;
    private ID2D1Image? _output;

    [InputPort(nameof(TextNode.InputImagePortLabel), nameof(TextNode.FilterInputImageDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.CornflowerBlue))]
    public ImageWrapper? Input
    {
        get => GetInput<ImageWrapper>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutputImagePortLabel), nameof(TextNode.FilterOutputImageDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.CornflowerBlue))]
    public ImageWrapper? Output
    {
        get => GetOutput<ImageWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        if (EvaluationContext is null) return Task.FromException(new NullReferenceException(nameof(EvaluationContext)));
        if (Input?.Image is null || Input.Image.NativePointer == nint.Zero)
            return Task.FromException(new NullReferenceException(nameof(Input)));

        _effect ??= new Grayscale(EvaluationContext.Devices.DeviceContext);
        _effect.SetInput(0, Input.Image, false);

        _output?.Dispose();
        _output = _effect.Output;
        Output = new ImageWrapper { Image = _output };
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _output?.Dispose();
        _output = null;
        _effect?.Dispose();
        _effect = null;
        base.Dispose();
    }
}

[Node(typeof(FilterCategory), nameof(TextNode.SepiaImageNode), nameof(TextNode.SepiaImageNodeDescription),
    typeof(TextNode))]
public class SepiaImageNode : NodeLogic
{
    private Sepia? _effect;
    private ID2D1Image? _output;

    [InputPort(nameof(TextNode.InputImagePortLabel), nameof(TextNode.FilterInputImageDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.CornflowerBlue))]
    public ImageWrapper? Input
    {
        get => GetInput<ImageWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.IntensityLabel), nameof(TextNode.IntensityDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 1, Default = 0.8f)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float Intensity
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutputImagePortLabel), nameof(TextNode.FilterOutputImageDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.CornflowerBlue))]
    public ImageWrapper? Output
    {
        get => GetOutput<ImageWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        if (EvaluationContext is null) return Task.FromException(new NullReferenceException(nameof(EvaluationContext)));
        if (Input?.Image is null || Input.Image.NativePointer == nint.Zero)
            return Task.FromException(new NullReferenceException(nameof(Input)));

        _effect ??= new Sepia(EvaluationContext.Devices.DeviceContext);
        _effect.SetInput(0, Input.Image, false);
        _effect.Intensity = Math.Clamp(Intensity, 0f, 1f);

        _output?.Dispose();
        _output = _effect.Output;
        Output = new ImageWrapper { Image = _output };
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _output?.Dispose();
        _output = null;
        _effect?.Dispose();
        _effect = null;
        base.Dispose();
    }
}

[Node(typeof(FilterCategory), nameof(TextNode.ShadowImageNode), nameof(TextNode.ShadowImageNodeDescription),
    typeof(TextNode))]
public class ShadowImageNode : NodeLogic
{
    private Composite? _composite;
    private AffineTransform2D? _offset;
    private ID2D1Image? _output;
    private Shadow? _shadow;

    [InputPort(nameof(TextNode.InputImagePortLabel), nameof(TextNode.FilterInputImageDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.CornflowerBlue))]
    public ImageWrapper? Input
    {
        get => GetInput<ImageWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.BlurRadiusLabel), nameof(TextNode.BlurRadiusDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 100, Default = 6f)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float BlurRadius
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.MoveAmountX), nameof(TextNode.MoveAmountXDescription), typeof(TextNode))]
    [NumberPortControl(Min = -2000, Max = 2000, Default = 10f)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float OffsetX
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.MoveAmountY), nameof(TextNode.MoveAmountYDescription), typeof(TextNode))]
    [NumberPortControl(Min = -2000, Max = 2000, Default = 10f)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float OffsetY
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ColorValue), nameof(TextNode.ColorValueDescription), typeof(TextNode))]
    [ColorPortControl(DefaultColor = "#B0000000")]
    [PortColorSetting(nameof(MediaColors.Gold))]
    public MediaColor Color
    {
        get => GetInput<MediaColor>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutputImagePortLabel), nameof(TextNode.FilterOutputImageDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.CornflowerBlue))]
    public ImageWrapper? Output
    {
        get => GetOutput<ImageWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        if (EvaluationContext is null) return Task.FromException(new NullReferenceException(nameof(EvaluationContext)));
        if (Input?.Image is null || Input.Image.NativePointer == nint.Zero)
            return Task.FromException(new NullReferenceException(nameof(Input)));

        var dc = EvaluationContext.Devices.DeviceContext;
        _shadow ??= new Shadow(dc);
        _shadow.SetInput(0, Input.Image, false);
        _shadow.BlurStandardDeviation = float.IsFinite(BlurRadius) ? Math.Clamp(BlurRadius, 0f, 100f) : 0f;
        _shadow.Color = new Vector4(Color.R / 255f, Color.G / 255f, Color.B / 255f, Color.A / 255f);

        _offset ??= new AffineTransform2D(dc);
        using (var shadowOutput = _shadow.Output)
        {
            _offset.SetInput(0, shadowOutput, true);
        }

        _offset.TransformMatrix = Matrix3x2.CreateTranslation(
            float.IsFinite(OffsetX) ? OffsetX : 0f,
            float.IsFinite(OffsetY) ? OffsetY : 0f);

        _composite ??= new Composite(dc);
        _composite.Mode = CompositeMode.SourceOver;
        using (var offsetOutput = _offset.Output)
        {
            _composite.SetInput(0, offsetOutput, true);
        }

        _composite.SetInput(1, Input.Image, false);

        _output?.Dispose();
        _output = _composite.Output;
        Output = new ImageWrapper { Image = _output };
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _output?.Dispose();
        _output = null;
        _composite?.Dispose();
        _composite = null;
        _offset?.Dispose();
        _offset = null;
        _shadow?.Dispose();
        _shadow = null;
        base.Dispose();
    }
}

[Node(typeof(FilterCategory), nameof(TextNode.EdgeDetectionNode), nameof(TextNode.EdgeDetectionNodeDescription),
    typeof(TextNode))]
public class EdgeDetectionNode : NodeLogic
{
    private EdgeDetection? _effect;
    private ID2D1Image? _output;

    [InputPort(nameof(TextNode.InputImagePortLabel), nameof(TextNode.FilterInputImageDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.CornflowerBlue))]
    public ImageWrapper? Input
    {
        get => GetInput<ImageWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.IntensityLabel), nameof(TextNode.IntensityDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0.01f, Max = 1f, Default = 0.5f)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float Strength
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.BlurRadiusLabel), nameof(TextNode.BlurRadiusDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 10, Default = 0f)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float BlurRadius
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutputImagePortLabel), nameof(TextNode.FilterOutputImageDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.CornflowerBlue))]
    public ImageWrapper? Output
    {
        get => GetOutput<ImageWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        if (EvaluationContext is null) return Task.FromException(new NullReferenceException(nameof(EvaluationContext)));
        if (Input?.Image is null || Input.Image.NativePointer == nint.Zero)
            return Task.FromException(new NullReferenceException(nameof(Input)));

        _effect ??= new EdgeDetection(EvaluationContext.Devices.DeviceContext);
        _effect.SetInput(0, Input.Image, false);
        _effect.Strength = Math.Clamp(Strength, 0.01f, 1f);
        _effect.BlurRadius = Math.Clamp(BlurRadius, 0f, 10f);

        _output?.Dispose();
        _output = _effect.Output;
        Output = new ImageWrapper { Image = _output };
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _output?.Dispose();
        _output = null;
        _effect?.Dispose();
        _effect = null;
        base.Dispose();
    }
}

[Node(typeof(FilterCategory), nameof(TextNode.EmbossImageNode), nameof(TextNode.EmbossImageNodeDescription),
    typeof(TextNode))]
public class EmbossImageNode : NodeLogic
{
    private Emboss? _effect;
    private ID2D1Image? _output;

    [InputPort(nameof(TextNode.InputImagePortLabel), nameof(TextNode.FilterInputImageDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.CornflowerBlue))]
    public ImageWrapper? Input
    {
        get => GetInput<ImageWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.IntensityLabel), nameof(TextNode.IntensityDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 10, Default = 2f)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float Height
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Angle), nameof(TextNode.AngleDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 360, Default = 45f, Unit = "°")]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float Direction
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutputImagePortLabel), nameof(TextNode.FilterOutputImageDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.CornflowerBlue))]
    public ImageWrapper? Output
    {
        get => GetOutput<ImageWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        if (EvaluationContext is null) return Task.FromException(new NullReferenceException(nameof(EvaluationContext)));
        if (Input?.Image is null || Input.Image.NativePointer == nint.Zero)
            return Task.FromException(new NullReferenceException(nameof(Input)));

        _effect ??= new Emboss(EvaluationContext.Devices.DeviceContext);
        _effect.SetInput(0, Input.Image, false);
        _effect.Height = Math.Clamp(Height, 0f, 10f);
        _effect.Direction = (Direction % 360f + 360f) % 360f;

        _output?.Dispose();
        _output = _effect.Output;
        Output = new ImageWrapper { Image = _output };
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _output?.Dispose();
        _output = null;
        _effect?.Dispose();
        _effect = null;
        base.Dispose();
    }
}

[Node(typeof(FilterCategory), nameof(TextNode.MorphologyImageNode), nameof(TextNode.MorphologyImageNodeDescription),
    typeof(TextNode))]
public class MorphologyImageNode : NodeLogic
{
    private Morphology? _effect;
    private ID2D1Image? _output;

    [InputPort(nameof(TextNode.InputImagePortLabel), nameof(TextNode.FilterInputImageDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.CornflowerBlue))]
    public ImageWrapper? Input
    {
        get => GetInput<ImageWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.OperationLabel), nameof(TextNode.OperationDescription), typeof(TextNode))]
    [EnumPortControl(Default = 1, IsEditable = false, Items = typeof(MorphologyKind))]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public int Mode
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ShapeWidthLabel), nameof(TextNode.MorphologyKernelDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 100, Digits = 0, Default = 5)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public int KernelWidth
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ShapeHeightLabel), nameof(TextNode.MorphologyKernelDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 100, Digits = 0, Default = 5)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public int KernelHeight
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutputImagePortLabel), nameof(TextNode.FilterOutputImageDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.CornflowerBlue))]
    public ImageWrapper? Output
    {
        get => GetOutput<ImageWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        if (EvaluationContext is null) return Task.FromException(new NullReferenceException(nameof(EvaluationContext)));
        if (Input?.Image is null || Input.Image.NativePointer == nint.Zero)
            return Task.FromException(new NullReferenceException(nameof(Input)));

        _effect ??= new Morphology(EvaluationContext.Devices.DeviceContext);
        _effect.SetInput(0, Input.Image, false);
        _effect.Mode = (MorphologyKind)Mode == MorphologyKind.Erode ? MorphologyMode.Erode : MorphologyMode.Dilate;
        _effect.Width = Math.Clamp(KernelWidth, 1, 100);
        _effect.Height = Math.Clamp(KernelHeight, 1, 100);

        _output?.Dispose();
        _output = _effect.Output;
        Output = new ImageWrapper { Image = _output };
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _output?.Dispose();
        _output = null;
        _effect?.Dispose();
        _effect = null;
        base.Dispose();
    }
}

[Node(typeof(FilterCategory), nameof(TextNode.PosterizeImageNode), nameof(TextNode.PosterizeImageNodeDescription),
    typeof(TextNode))]
public class PosterizeImageNode : NodeLogic
{
    private Posterize? _effect;
    private ID2D1Image? _output;

    [InputPort(nameof(TextNode.InputImagePortLabel), nameof(TextNode.FilterInputImageDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.CornflowerBlue))]
    public ImageWrapper? Input
    {
        get => GetInput<ImageWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.StepsLabel), nameof(TextNode.PosterizeLevelsDescription), typeof(TextNode))]
    [NumberPortControl(Min = 2, Max = 16, Digits = 0, Default = 4)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public int Levels
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutputImagePortLabel), nameof(TextNode.FilterOutputImageDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.CornflowerBlue))]
    public ImageWrapper? Output
    {
        get => GetOutput<ImageWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        if (EvaluationContext is null) return Task.FromException(new NullReferenceException(nameof(EvaluationContext)));
        if (Input?.Image is null || Input.Image.NativePointer == nint.Zero)
            return Task.FromException(new NullReferenceException(nameof(Input)));

        var levels = Math.Clamp(Levels, 2, 16);
        _effect ??= new Posterize(EvaluationContext.Devices.DeviceContext);
        _effect.SetInput(0, Input.Image, false);
        _effect.RedValueCount = levels;
        _effect.GreenValueCount = levels;
        _effect.BlueValueCount = levels;

        _output?.Dispose();
        _output = _effect.Output;
        Output = new ImageWrapper { Image = _output };
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _output?.Dispose();
        _output = null;
        _effect?.Dispose();
        _effect = null;
        base.Dispose();
    }
}

[Node(typeof(FilterCategory), nameof(TextNode.VignetteImageNode), nameof(TextNode.VignetteImageNodeDescription),
    typeof(TextNode))]
public class VignetteImageNode : NodeLogic
{
    private Vignette? _effect;
    private ID2D1Image? _output;

    [InputPort(nameof(TextNode.InputImagePortLabel), nameof(TextNode.FilterInputImageDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.CornflowerBlue))]
    public ImageWrapper? Input
    {
        get => GetInput<ImageWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ColorValue), nameof(TextNode.ColorValueDescription), typeof(TextNode))]
    [ColorPortControl(DefaultColor = "#FF000000")]
    [PortColorSetting(nameof(MediaColors.Gold))]
    public MediaColor Color
    {
        get => GetInput<MediaColor>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.TransitionSizeLabel), nameof(TextNode.TransitionSizeDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 1, Default = 0.3f)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float TransitionSize
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.IntensityLabel), nameof(TextNode.IntensityDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 1, Default = 0.5f)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float Strength
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutputImagePortLabel), nameof(TextNode.FilterOutputImageDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.CornflowerBlue))]
    public ImageWrapper? Output
    {
        get => GetOutput<ImageWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        if (EvaluationContext is null) return Task.FromException(new NullReferenceException(nameof(EvaluationContext)));
        if (Input?.Image is null || Input.Image.NativePointer == nint.Zero)
            return Task.FromException(new NullReferenceException(nameof(Input)));

        _effect ??= new Vignette(EvaluationContext.Devices.DeviceContext);
        _effect.SetInput(0, Input.Image, false);
        _effect.Color = new Vector3(Color.R / 255f, Color.G / 255f, Color.B / 255f);
        _effect.TransitionSize = Math.Clamp(TransitionSize, 0f, 1f);
        _effect.Strength = Math.Clamp(Strength, 0f, 1f);

        _output?.Dispose();
        _output = _effect.Output;
        Output = new ImageWrapper { Image = _output };
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _output?.Dispose();
        _output = null;
        _effect?.Dispose();
        _effect = null;
        base.Dispose();
    }
}
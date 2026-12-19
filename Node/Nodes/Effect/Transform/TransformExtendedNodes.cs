using System.Numerics;
using System.Windows.Media;
using Node.Editor.Attributes;
using Node.Graph;
using Node.Graph.Attributes;
using Node.Localize;
using Node.ValueTypes;
using Vortice.Direct2D1;
using Vortice.Direct2D1.Effects;

namespace Node.Nodes.Effect.Transform;

[Node(typeof(TransformCategory), nameof(TextNode.Transform2DNode), nameof(TextNode.Transform2DNodeDescription),
    typeof(TextNode))]
public class Transform2DNode : NodeLogic
{
    private AffineTransform2D? _effect;
    private ID2D1Image? _effectOutput;

    [InputPort(nameof(TextNode.InputImagePortLabel), nameof(TextNode.TransformInputImageDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.CornflowerBlue))]
    public ImageWrapper? Input
    {
        get => GetInput<ImageWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.MoveAmountX), nameof(TextNode.MoveAmountXDescription), typeof(TextNode))]
    [NumberPortControl(Default = 0f, Digits = 2, Unit = "px")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float TranslateX
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.MoveAmountY), nameof(TextNode.MoveAmountYDescription), typeof(TextNode))]
    [NumberPortControl(Default = 0f, Digits = 2, Unit = "px")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float TranslateY
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ScaleRatioX), nameof(TextNode.ScaleRatioXDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100f, Max = 100f, Default = 1f, Digits = 3, Unit = "x")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float ScaleX
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ScaleRatioY), nameof(TextNode.ScaleRatioYDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100f, Max = 100f, Default = 1f, Digits = 3, Unit = "x")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float ScaleY
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Angle), nameof(TextNode.AngleDescription), typeof(TextNode))]
    [NumberPortControl(Default = 0f, Digits = 2, Unit = "°")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Angle
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.SkewXLabel), nameof(TextNode.SkewXDescription), typeof(TextNode))]
    [NumberPortControl(Min = -80f, Max = 80f, Default = 0f, Digits = 2, Unit = "°")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float SkewX
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.SkewYLabel), nameof(TextNode.SkewYDescription), typeof(TextNode))]
    [NumberPortControl(Min = -80f, Max = 80f, Default = 0f, Digits = 2, Unit = "°")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float SkewY
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.OriginXLabel), nameof(TextNode.OriginXDescription), typeof(TextNode))]
    [NumberPortControl(Default = 0f, Digits = 2, Unit = "px")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float OriginX
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.OriginYLabel), nameof(TextNode.OriginYDescription), typeof(TextNode))]
    [NumberPortControl(Default = 0f, Digits = 2, Unit = "px")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float OriginY
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutputImagePortLabel), nameof(TextNode.TransformOutputImageDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.CornflowerBlue))]
    public ImageWrapper? Output
    {
        get => GetOutput<ImageWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        if (EvaluationContext is null)
            return Task.FromException(new NullReferenceException(nameof(EvaluationContext)));
        if (Input?.Image is null || Input.Image.NativePointer == nint.Zero)
            return Task.FromException(new NullReferenceException(nameof(Input)));

        _effect ??= new AffineTransform2D(EvaluationContext.Devices.DeviceContext);
        _effect.SetInput(0, Input.Image, false);

        var skewX = float.IsFinite(SkewX) ? Math.Clamp(SkewX, -89f, 89f) : 0f;
        var skewY = float.IsFinite(SkewY) ? Math.Clamp(SkewY, -89f, 89f) : 0f;
        var m = Matrix3x2.CreateTranslation(-OriginX, -OriginY)
                * Matrix3x2.CreateScale(ScaleX, ScaleY)
                * Matrix3x2.CreateSkew(skewX * (MathF.PI / 180f), skewY * (MathF.PI / 180f))
                * Matrix3x2.CreateRotation(Angle * (MathF.PI / 180f))
                * Matrix3x2.CreateTranslation(OriginX + TranslateX, OriginY + TranslateY);
        _effect.TransformMatrix = m;

        _effectOutput?.Dispose();
        _effectOutput = _effect.Output;
        Output = new ImageWrapper { Image = _effectOutput };
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _effectOutput?.Dispose();
        _effectOutput = null;
        _effect?.Dispose();
        _effect = null;
        base.Dispose();
    }
}

[Node(typeof(TransformCategory), nameof(TextNode.FlipImageNode), nameof(TextNode.FlipImageNodeDescription),
    typeof(TextNode))]
public class FlipImageNode : NodeLogic
{
    private AffineTransform2D? _effect;
    private ID2D1Image? _effectOutput;

    [InputPort(nameof(TextNode.InputImagePortLabel), nameof(TextNode.TransformInputImageDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.CornflowerBlue))]
    public ImageWrapper? Input
    {
        get => GetInput<ImageWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.MirrorXLabel), nameof(TextNode.MirrorXDescription), typeof(TextNode))]
    [BoolPortControl(Default = true)]
    [PortColorSetting(nameof(Colors.Green))]
    public bool FlipX
    {
        get => GetInput<bool>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.MirrorYLabel), nameof(TextNode.MirrorYDescription), typeof(TextNode))]
    [BoolPortControl(Default = false)]
    [PortColorSetting(nameof(Colors.Green))]
    public bool FlipY
    {
        get => GetInput<bool>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutputImagePortLabel), nameof(TextNode.TransformOutputImageDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.CornflowerBlue))]
    public ImageWrapper? Output
    {
        get => GetOutput<ImageWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        if (EvaluationContext is null)
            return Task.FromException(new NullReferenceException(nameof(EvaluationContext)));
        if (Input?.Image is null || Input.Image.NativePointer == nint.Zero)
            return Task.FromException(new NullReferenceException(nameof(Input)));

        _effect ??= new AffineTransform2D(EvaluationContext.Devices.DeviceContext);
        _effect.SetInput(0, Input.Image, false);
        _effect.TransformMatrix = Matrix3x2.CreateScale(FlipX ? -1f : 1f, FlipY ? -1f : 1f);

        _effectOutput?.Dispose();
        _effectOutput = _effect.Output;
        Output = new ImageWrapper { Image = _effectOutput };
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _effectOutput?.Dispose();
        _effectOutput = null;
        _effect?.Dispose();
        _effect = null;
        base.Dispose();
    }
}

[Node(typeof(TransformCategory), nameof(TextNode.CropImageNode), nameof(TextNode.CropImageNodeDescription),
    typeof(TextNode))]
public class CropImageNode : NodeLogic
{
    private Crop? _effect;
    private ID2D1Image? _effectOutput;

    [InputPort(nameof(TextNode.InputImagePortLabel), nameof(TextNode.TransformInputImageDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.CornflowerBlue))]
    public ImageWrapper? Input
    {
        get => GetInput<ImageWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ShapeCenterXLabel), nameof(TextNode.ShapeCenterXDescription), typeof(TextNode))]
    [NumberPortControl(Min = -40000, Max = 40000, Default = 0f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float CenterX
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ShapeCenterYLabel), nameof(TextNode.ShapeCenterYDescription), typeof(TextNode))]
    [NumberPortControl(Min = -40000, Max = 40000, Default = 0f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float CenterY
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ShapeWidthLabel), nameof(TextNode.ShapeWidthDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 16384, Default = 512f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Width
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ShapeHeightLabel), nameof(TextNode.ShapeHeightDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 16384, Default = 512f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Height
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutputImagePortLabel), nameof(TextNode.TransformOutputImageDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.CornflowerBlue))]
    public ImageWrapper? Output
    {
        get => GetOutput<ImageWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        if (EvaluationContext is null)
            return Task.FromException(new NullReferenceException(nameof(EvaluationContext)));
        if (Input?.Image is null || Input.Image.NativePointer == nint.Zero)
            return Task.FromException(new NullReferenceException(nameof(Input)));

        var hw = MathF.Max(1f, Width) * 0.5f;
        var hh = MathF.Max(1f, Height) * 0.5f;
        _effect ??= new Crop(EvaluationContext.Devices.DeviceContext);
        _effect.SetInput(0, Input.Image, false);
        _effect.Rectangle = new Vector4(CenterX - hw, CenterY - hh, CenterX + hw, CenterY + hh);

        _effectOutput?.Dispose();
        _effectOutput = _effect.Output;
        Output = new ImageWrapper { Image = _effectOutput };
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _effectOutput?.Dispose();
        _effectOutput = null;
        _effect?.Dispose();
        _effect = null;
        base.Dispose();
    }
}

[Node(typeof(TransformCategory), nameof(TextNode.TileImageNode), nameof(TextNode.TileImageNodeDescription),
    typeof(TextNode))]
public class TileImageNode : NodeLogic
{
    private Crop? _crop;
    private ID2D1Image? _effectOutput;
    private Tile? _tile;

    [InputPort(nameof(TextNode.InputImagePortLabel), nameof(TextNode.TransformInputImageDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.CornflowerBlue))]
    public ImageWrapper? Input
    {
        get => GetInput<ImageWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.TileWidthLabel), nameof(TextNode.TileSizeDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 8192, Default = 256f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float TileWidth
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.TileHeightLabel), nameof(TextNode.TileSizeDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 8192, Default = 256f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float TileHeight
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ShapeWidthLabel), nameof(TextNode.ShapeWidthDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 8192, Default = 1920f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float OutputWidth
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ShapeHeightLabel), nameof(TextNode.ShapeHeightDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 8192, Default = 1080f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float OutputHeight
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutputImagePortLabel), nameof(TextNode.TransformOutputImageDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.CornflowerBlue))]
    public ImageWrapper? Output
    {
        get => GetOutput<ImageWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        if (EvaluationContext is null)
            return Task.FromException(new NullReferenceException(nameof(EvaluationContext)));
        if (Input?.Image is null || Input.Image.NativePointer == nint.Zero)
            return Task.FromException(new NullReferenceException(nameof(Input)));

        var tw = MathF.Max(1f, TileWidth) * 0.5f;
        var th = MathF.Max(1f, TileHeight) * 0.5f;
        var ow = MathF.Max(1f, OutputWidth) * 0.5f;
        var oh = MathF.Max(1f, OutputHeight) * 0.5f;

        var dc = EvaluationContext.Devices.DeviceContext;
        _tile ??= new Tile(dc);
        _tile.SetInput(0, Input.Image, false);
        _tile.Rectangle = new Vector4(-tw, -th, tw, th);

        _crop ??= new Crop(dc);
        using (var tileOutput = _tile.Output)
        {
            _crop.SetInput(0, tileOutput, true);
        }

        _crop.Rectangle = new Vector4(-ow, -oh, ow, oh);

        _effectOutput?.Dispose();
        _effectOutput = _crop.Output;
        Output = new ImageWrapper { Image = _effectOutput };
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _effectOutput?.Dispose();
        _effectOutput = null;
        _crop?.Dispose();
        _crop = null;
        _tile?.Dispose();
        _tile = null;
        base.Dispose();
    }
}
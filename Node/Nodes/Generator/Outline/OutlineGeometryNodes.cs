using System.ComponentModel.DataAnnotations;
using System.Numerics;
using System.Windows.Media;
using Node.Editor.Attributes;
using Node.Graph;
using Node.Graph.Attributes;
using Node.Localize;
using Node.Nodes.MathCalc;
using Node.ValueTypes;
using SkiaSharp;

namespace Node.Nodes.Generator.Outline;

public enum StrokeCapKind
{
    [Display(Name = nameof(TextNode.StrokeCapButt), ResourceType = typeof(TextNode))]
    Butt,

    [Display(Name = nameof(TextNode.StrokeCapRound), ResourceType = typeof(TextNode))]
    Round,

    [Display(Name = nameof(TextNode.StrokeCapSquare), ResourceType = typeof(TextNode))]
    Square
}

public enum StrokeJoinKind
{
    [Display(Name = nameof(TextNode.StrokeJoinMiter), ResourceType = typeof(TextNode))]
    Miter,

    [Display(Name = nameof(TextNode.StrokeJoinRound), ResourceType = typeof(TextNode))]
    Round,

    [Display(Name = nameof(TextNode.StrokeJoinBevel), ResourceType = typeof(TextNode))]
    Bevel
}

internal static class PathSamplingUtility
{
    public static SKPath ResampleAndDeform(SKPath source, float stepLength, Func<SKPoint, SKPoint, SKPoint> deform)
    {
        var step = MathF.Max(1f, stepLength);
        using var builder = new SKPathBuilder();
        using var measure = new SKPathMeasure(source);
        do
        {
            var len = measure.Length;
            if (len < 1e-4f) continue;
            var count = Math.Clamp((int)MathF.Ceiling(len / step), 2, 4096);
            var closed = measure.IsClosed;
            var started = false;
            for (var i = 0; i <= count; i++)
            {
                var d = len * (i / (float)count);
                if (!measure.GetPositionAndTangent(d, out var pos, out var tan)) continue;
                var p = deform(pos, tan);
                if (!started)
                {
                    builder.MoveTo(p);
                    started = true;
                }
                else
                {
                    builder.LineTo(p);
                }
            }

            if (closed && started) builder.Close();
        } while (measure.NextContour());

        return builder.Detach();
    }

    public static float TotalLength(SKPath source)
    {
        var total = 0f;
        using var measure = new SKPathMeasure(source);
        do
        {
            total += measure.Length;
        } while (measure.NextContour());

        return total;
    }
}

[Node(typeof(OutlineCategory), nameof(TextNode.JoinOutlineNode), nameof(TextNode.JoinOutlineNodeDescription),
    typeof(TextNode))]
public class JoinOutlineNode : NodeLogic
{
    private SKPath? _path;

    [InputPort(nameof(TextNode.PathInput1Label), nameof(TextNode.PathInput1Description), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Input1
    {
        get => GetInput<OutlineWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.PathInput2Label), nameof(TextNode.PathInput2Description), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Input2
    {
        get => GetInput<OutlineWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.PathInput3Label), nameof(TextNode.PathInput1Description), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Input3
    {
        get => GetInput<OutlineWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.PathInput4Label), nameof(TextNode.PathInput1Description), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Input4
    {
        get => GetInput<OutlineWrapper>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.PathCombineOutputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Output
    {
        get => GetOutput<OutlineWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        using var builder = new SKPathBuilder();
        if (Input1?.Path is not null) builder.AddPath(Input1.Path);
        if (Input2?.Path is not null) builder.AddPath(Input2.Path);
        if (Input3?.Path is not null) builder.AddPath(Input3.Path);
        if (Input4?.Path is not null) builder.AddPath(Input4.Path);

        _path?.Dispose();
        _path = builder.Detach();
        Output = new OutlineWrapper { Path = _path };
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _path?.Dispose();
        _path = null;
        base.Dispose();
    }
}

[Node(typeof(OutlineCategory), nameof(TextNode.TrimCurveNode), nameof(TextNode.TrimCurveNodeDescription),
    typeof(TextNode))]
public class TrimCurveNode : NodeLogic
{
    private SKPath? _path;

    [InputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.PathTransformInputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Input
    {
        get => GetInput<OutlineWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.TrimStartLabel), nameof(TextNode.TrimStartDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 1, Default = 0f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Start
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.TrimEndLabel), nameof(TextNode.TrimEndDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 1, Default = 1f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float End
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.PathTransformOutputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Output
    {
        get => GetOutput<OutlineWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        _path?.Dispose();
        _path = null;
        if (Input?.Path is null)
        {
            Output = null;
            return Task.CompletedTask;
        }

        var s = Math.Clamp(Start, 0f, 1f);
        var e = Math.Clamp(End, 0f, 1f);
        if (e < s) (s, e) = (e, s);

        var total = PathSamplingUtility.TotalLength(Input.Path);
        var startDist = total * s;
        var endDist = total * e;

        using var builder = new SKPathBuilder();
        var cursor = 0f;
        using var measure = new SKPathMeasure(Input.Path);
        do
        {
            var len = measure.Length;
            var segStart = MathF.Max(0f, startDist - cursor);
            var segEnd = MathF.Min(len, endDist - cursor);
            if (segEnd > segStart)
                measure.GetSegment(segStart, segEnd, builder, true);
            cursor += len;
        } while (measure.NextContour());

        _path = builder.Detach();
        Output = new OutlineWrapper { Path = _path };
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _path?.Dispose();
        _path = null;
        base.Dispose();
    }
}

[Node(typeof(OutlineCategory), nameof(TextNode.ResampleCurveNode), nameof(TextNode.ResampleCurveNodeDescription),
    typeof(TextNode))]
public class ResampleCurveNode : NodeLogic
{
    private SKPath? _path;

    [InputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.PathTransformInputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Input
    {
        get => GetInput<OutlineWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.CountLabel), nameof(TextNode.ResampleCountDescription), typeof(TextNode))]
    [NumberPortControl(Min = 2, Max = 2048, Digits = 0, Default = 64)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Count
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.PathTransformOutputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Output
    {
        get => GetOutput<OutlineWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        _path?.Dispose();
        _path = null;
        if (Input?.Path is null)
        {
            Output = null;
            return Task.CompletedTask;
        }

        var count = Math.Clamp(Count, 2, 4096);
        using var builder = new SKPathBuilder();
        using var measure = new SKPathMeasure(Input.Path);
        do
        {
            var len = measure.Length;
            if (len < 1e-4f) continue;
            var closed = measure.IsClosed;
            var started = false;
            for (var i = 0; i <= count; i++)
            {
                var d = len * (i / (float)count);
                if (!measure.GetPositionAndTangent(d, out var pos, out _)) continue;
                if (!started)
                {
                    builder.MoveTo(pos);
                    started = true;
                }
                else
                {
                    builder.LineTo(pos);
                }
            }

            if (closed && started) builder.Close();
        } while (measure.NextContour());

        _path = builder.Detach();
        Output = new OutlineWrapper { Path = _path };
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _path?.Dispose();
        _path = null;
        base.Dispose();
    }
}

[Node(typeof(OutlineCategory), nameof(TextNode.SampleCurveNode), nameof(TextNode.SampleCurveNodeDescription),
    typeof(TextNode))]
public class SampleCurveNode : NodeLogic
{
    [InputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.PathTransformInputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Input
    {
        get => GetInput<OutlineWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.InterpolationFactor), nameof(TextNode.SampleCurveFactorDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 1, Default = 0.5f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Factor
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.PositionLabel), nameof(TextNode.SamplePositionDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector2 Position
    {
        get => GetOutput<Vector2>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.TangentLabel), nameof(TextNode.SampleTangentDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector2 Tangent
    {
        get => GetOutput<Vector2>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.Angle), nameof(TextNode.AngleDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float AngleDegrees
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.Length), nameof(TextNode.LengthDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float TotalLength
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        if (Input?.Path is null)
        {
            Position = Vector2.Zero;
            Tangent = Vector2.UnitX;
            AngleDegrees = 0f;
            TotalLength = 0f;
            return Task.CompletedTask;
        }

        var total = PathSamplingUtility.TotalLength(Input.Path);
        TotalLength = total;
        Position = Vector2.Zero;
        Tangent = Vector2.UnitX;
        AngleDegrees = 0f;

        if (!float.IsFinite(total) || total <= 0f)
            return Task.CompletedTask;

        var factor = float.IsFinite(Factor) ? Math.Clamp(Factor, 0f, 1f) : 0f;
        var target = total * factor;
        var cursor = 0f;

        using var measure = new SKPathMeasure(Input.Path);
        var hasLast = false;
        SKPoint lastPos = default;
        SKPoint lastTan = default;
        do
        {
            var len = measure.Length;
            if (target <= cursor + len)
            {
                var d = Math.Clamp(target - cursor, 0f, len);
                if (measure.GetPositionAndTangent(d, out var pos, out var tan))
                {
                    Position = new Vector2(pos.X, pos.Y);
                    Tangent = new Vector2(tan.X, tan.Y);
                    AngleDegrees = MathF.Atan2(tan.Y, tan.X) * (180f / MathF.PI);
                }

                return Task.CompletedTask;
            }

            if (measure.GetPositionAndTangent(len, out var endPos, out var endTan))
            {
                hasLast = true;
                lastPos = endPos;
                lastTan = endTan;
            }

            cursor += len;
        } while (measure.NextContour());

        if (hasLast)
        {
            Position = new Vector2(lastPos.X, lastPos.Y);
            Tangent = new Vector2(lastTan.X, lastTan.Y);
            AngleDegrees = MathF.Atan2(lastTan.Y, lastTan.X) * (180f / MathF.PI);
        }

        return Task.CompletedTask;
    }
}

[Node(typeof(OutlineCategory), nameof(TextNode.OutlineBoundsNode), nameof(TextNode.OutlineBoundsNodeDescription),
    typeof(TextNode))]
public class OutlineBoundsNode : NodeLogic
{
    [InputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.PathTransformInputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Input
    {
        get => GetInput<OutlineWrapper>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.CenterVectorLabel), nameof(TextNode.CenterVectorDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector2 Center
    {
        get => GetOutput<Vector2>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.SizeVectorLabel), nameof(TextNode.SizeVectorDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector2 Size
    {
        get => GetOutput<Vector2>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.ShapeWidthLabel), nameof(TextNode.ShapeWidthDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Width
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.ShapeHeightLabel), nameof(TextNode.ShapeHeightDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Height
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.Length), nameof(TextNode.LengthDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float TotalLength
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        if (Input?.Path is null)
        {
            Center = Vector2.Zero;
            Size = Vector2.Zero;
            Width = 0f;
            Height = 0f;
            TotalLength = 0f;
            return Task.CompletedTask;
        }

        var bounds = Input.Path.TightBounds;
        Center = new Vector2(bounds.MidX, bounds.MidY);
        Width = bounds.Width;
        Height = bounds.Height;
        Size = new Vector2(bounds.Width, bounds.Height);
        TotalLength = PathSamplingUtility.TotalLength(Input.Path);
        return Task.CompletedTask;
    }
}

[Node(typeof(OutlineCategory), nameof(TextNode.PathLinearArrayNode), nameof(TextNode.PathLinearArrayNodeDescription),
    typeof(TextNode))]
public class PathLinearArrayNode : NodeLogic
{
    private SKPath? _path;

    [InputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.PathTransformInputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Input
    {
        get => GetInput<OutlineWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.CountLabel), nameof(TextNode.CountDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 200, Digits = 0, Default = 5)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Count
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.PathMoveXLabel), nameof(TextNode.PathMoveXDescription), typeof(TextNode))]
    [NumberPortControl(Min = -10000, Max = 10000, Default = 60f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float OffsetX
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.PathMoveYLabel), nameof(TextNode.PathMoveYDescription), typeof(TextNode))]
    [NumberPortControl(Min = -10000, Max = 10000, Default = 0f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float OffsetY
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.RotationStepLabel), nameof(TextNode.RotationStepDescription), typeof(TextNode))]
    [NumberPortControl(Min = -360, Max = 360, Default = 0f, Unit = "°")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float RotationStep
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ScaleStepLabel), nameof(TextNode.ScaleStepDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0.1f, Max = 3f, Default = 1f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float ScaleStep
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.PathTransformOutputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Output
    {
        get => GetOutput<OutlineWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        _path?.Dispose();
        _path = null;
        if (Input?.Path is null)
        {
            Output = null;
            return Task.CompletedTask;
        }

        var count = Math.Clamp(Count, 1, 200);
        using var builder = new SKPathBuilder();
        var scale = 1f;
        for (var i = 0; i < count; i++)
        {
            using var copy = new SKPath(Input.Path);
            var m = SKMatrix.CreateScale(scale, scale);
            m = SKMatrix.Concat(SKMatrix.CreateRotationDegrees(RotationStep * i), m);
            m = SKMatrix.Concat(SKMatrix.CreateTranslation(OffsetX * i, OffsetY * i), m);
            copy.Transform(m);
            builder.AddPath(copy);
            scale *= Math.Clamp(ScaleStep, 0.05f, 5f);
        }

        _path = builder.Detach();
        Output = new OutlineWrapper { Path = _path };
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _path?.Dispose();
        _path = null;
        base.Dispose();
    }
}

[Node(typeof(OutlineCategory), nameof(TextNode.PathCircularArrayNode),
    nameof(TextNode.PathCircularArrayNodeDescription), typeof(TextNode))]
public class PathCircularArrayNode : NodeLogic
{
    private SKPath? _path;

    [InputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.PathTransformInputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Input
    {
        get => GetInput<OutlineWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.CountLabel), nameof(TextNode.CountDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 200, Digits = 0, Default = 8)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Count
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.RadiusLabel), nameof(TextNode.RadiusDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 40000, Default = 150f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Radius
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.StartAngleLabel), nameof(TextNode.StartAngleDescription), typeof(TextNode))]
    [NumberPortControl(Min = -3600, Max = 3600, Default = 0f, Unit = "°")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float StartAngle
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.SweepAngleLabel), nameof(TextNode.SweepAngleDescription), typeof(TextNode))]
    [NumberPortControl(Min = -360, Max = 360, Default = 360f, Unit = "°")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float TotalAngle
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.AlignRotationLabel), nameof(TextNode.AlignRotationDescription), typeof(TextNode))]
    [BoolPortControl(Default = true)]
    [PortColorSetting(nameof(Colors.Green))]
    public bool AlignRotation
    {
        get => GetInput<bool>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.PathTransformOutputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Output
    {
        get => GetOutput<OutlineWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        _path?.Dispose();
        _path = null;
        if (Input?.Path is null)
        {
            Output = null;
            return Task.CompletedTask;
        }

        var count = Math.Clamp(Count, 1, 200);
        using var builder = new SKPathBuilder();
        for (var i = 0; i < count; i++)
        {
            var angleDeg = StartAngle + TotalAngle * (i / (float)count);
            var rad = angleDeg * (MathF.PI / 180f);
            var tx = Radius * MathF.Cos(rad);
            var ty = Radius * MathF.Sin(rad);

            using var copy = new SKPath(Input.Path);
            var m = AlignRotation
                ? SKMatrix.Concat(SKMatrix.CreateTranslation(tx, ty), SKMatrix.CreateRotationDegrees(angleDeg))
                : SKMatrix.CreateTranslation(tx, ty);
            copy.Transform(m);
            builder.AddPath(copy);
        }

        _path = builder.Detach();
        Output = new OutlineWrapper { Path = _path };
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _path?.Dispose();
        _path = null;
        base.Dispose();
    }
}

[Node(typeof(OutlineCategory), nameof(TextNode.PathGridArrayNode), nameof(TextNode.PathGridArrayNodeDescription),
    typeof(TextNode))]
public class PathGridArrayNode : NodeLogic
{
    private SKPath? _path;

    [InputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.PathTransformInputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Input
    {
        get => GetInput<OutlineWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ColumnsLabel), nameof(TextNode.ColumnsDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 50, Digits = 0, Default = 3)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Columns
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.RowsLabel), nameof(TextNode.RowsDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 50, Digits = 0, Default = 3)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Rows
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.SpacingXLabel), nameof(TextNode.SpacingDescription), typeof(TextNode))]
    [NumberPortControl(Min = -10000, Max = 10000, Default = 100f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float SpacingX
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.SpacingYLabel), nameof(TextNode.SpacingDescription), typeof(TextNode))]
    [NumberPortControl(Min = -10000, Max = 10000, Default = 100f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float SpacingY
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.PathTransformOutputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Output
    {
        get => GetOutput<OutlineWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        _path?.Dispose();
        _path = null;
        if (Input?.Path is null)
        {
            Output = null;
            return Task.CompletedTask;
        }

        var cols = Math.Clamp(Columns, 1, 50);
        var rows = Math.Clamp(Rows, 1, 50);
        var ox = (cols - 1) * SpacingX * 0.5f;
        var oy = (rows - 1) * SpacingY * 0.5f;
        using var builder = new SKPathBuilder();

        for (var r = 0; r < rows; r++)
        for (var c = 0; c < cols; c++)
        {
            using var copy = new SKPath(Input.Path);
            copy.Transform(SKMatrix.CreateTranslation(c * SpacingX - ox, r * SpacingY - oy));
            builder.AddPath(copy);
        }

        _path = builder.Detach();
        Output = new OutlineWrapper { Path = _path };
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _path?.Dispose();
        _path = null;
        base.Dispose();
    }
}

[Node(typeof(OutlineCategory), nameof(TextNode.PathMirrorNode), nameof(TextNode.PathMirrorNodeDescription),
    typeof(TextNode))]
public class PathMirrorNode : NodeLogic
{
    private SKPath? _path;

    [InputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.PathTransformInputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Input
    {
        get => GetInput<OutlineWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.MirrorXLabel), nameof(TextNode.MirrorXDescription), typeof(TextNode))]
    [BoolPortControl(Default = true)]
    [PortColorSetting(nameof(Colors.Green))]
    public bool MirrorX
    {
        get => GetInput<bool>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.MirrorYLabel), nameof(TextNode.MirrorYDescription), typeof(TextNode))]
    [BoolPortControl(Default = false)]
    [PortColorSetting(nameof(Colors.Green))]
    public bool MirrorY
    {
        get => GetInput<bool>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.KeepOriginalLabel), nameof(TextNode.KeepOriginalDescription), typeof(TextNode))]
    [BoolPortControl(Default = true)]
    [PortColorSetting(nameof(Colors.Green))]
    public bool KeepOriginal
    {
        get => GetInput<bool>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.OriginXLabel), nameof(TextNode.OriginXDescription), typeof(TextNode))]
    [NumberPortControl(Min = -40000, Max = 40000, Default = 0f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float OriginX
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.OriginYLabel), nameof(TextNode.OriginYDescription), typeof(TextNode))]
    [NumberPortControl(Min = -40000, Max = 40000, Default = 0f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float OriginY
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.PathTransformOutputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Output
    {
        get => GetOutput<OutlineWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        _path?.Dispose();
        _path = null;
        if (Input?.Path is null)
        {
            Output = null;
            return Task.CompletedTask;
        }

        using var builder = new SKPathBuilder();
        if (KeepOriginal) builder.AddPath(Input.Path);

        if (MirrorX || MirrorY)
        {
            using var mirrored = new SKPath(Input.Path);
            var sx = MirrorX ? -1f : 1f;
            var sy = MirrorY ? -1f : 1f;
            mirrored.Transform(SKMatrix.CreateScale(sx, sy, OriginX, OriginY));
            builder.AddPath(mirrored);
        }

        _path = builder.Detach();
        Output = new OutlineWrapper { Path = _path };
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _path?.Dispose();
        _path = null;
        base.Dispose();
    }
}

[Node(typeof(OutlineCategory), nameof(TextNode.PathDisplaceNoiseNode),
    nameof(TextNode.PathDisplaceNoiseNodeDescription), typeof(TextNode))]
public class PathDisplaceNoiseNode : NodeLogic
{
    private SKPath? _path;

    [InputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.PathTransformInputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Input
    {
        get => GetInput<OutlineWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.AmplitudeLabel), nameof(TextNode.AmplitudeDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 1000, Default = 15f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Amplitude
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.FrequencyLabel), nameof(TextNode.FrequencyDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0.0001f, Max = 1f, Default = 0.02f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Frequency
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Seed), nameof(TextNode.SeedDescription), typeof(TextNode))]
    [NumberPortControl(Min = int.MinValue, Max = int.MaxValue, Digits = 0)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Seed
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.StepLengthLabel), nameof(TextNode.StepLengthDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 500, Default = 8f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float StepLength
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.PathTransformOutputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Output
    {
        get => GetOutput<OutlineWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        _path?.Dispose();
        _path = null;
        if (Input?.Path is null)
        {
            Output = null;
            return Task.CompletedTask;
        }

        _path = PathSamplingUtility.ResampleAndDeform(Input.Path, StepLength, (pos, _) =>
        {
            var nx = (ProceduralNoiseUtility.Perlin2D(pos.X * Frequency, pos.Y * Frequency, Seed) - 0.5f) * 2f;
            var ny = (ProceduralNoiseUtility.Perlin2D(pos.X * Frequency, pos.Y * Frequency, Seed + 54321) - 0.5f) * 2f;
            return new SKPoint(pos.X + nx * Amplitude, pos.Y + ny * Amplitude);
        });
        Output = new OutlineWrapper { Path = _path };
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _path?.Dispose();
        _path = null;
        base.Dispose();
    }
}

[Node(typeof(OutlineCategory), nameof(TextNode.PathWaveDeformNode), nameof(TextNode.PathWaveDeformNodeDescription),
    typeof(TextNode))]
public class PathWaveDeformNode : NodeLogic
{
    private SKPath? _path;

    [InputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.PathTransformInputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Input
    {
        get => GetInput<OutlineWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.AmplitudeLabel), nameof(TextNode.AmplitudeDescription), typeof(TextNode))]
    [NumberPortControl(Min = -2000, Max = 2000, Default = 20f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Amplitude
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.WavelengthLabel), nameof(TextNode.WaveLengthPxDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 10000, Default = 100f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Wavelength
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.PhaseLabel), nameof(TextNode.PhaseDescription), typeof(TextNode))]
    [NumberPortControl(Min = -1000, Max = 1000, Default = 0f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Phase
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.VerticalLabel), nameof(TextNode.VerticalWaveDescription), typeof(TextNode))]
    [BoolPortControl(Default = false)]
    [PortColorSetting(nameof(Colors.Green))]
    public bool Vertical
    {
        get => GetInput<bool>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.StepLengthLabel), nameof(TextNode.StepLengthDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 500, Default = 6f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float StepLength
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.PathTransformOutputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Output
    {
        get => GetOutput<OutlineWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        _path?.Dispose();
        _path = null;
        if (Input?.Path is null)
        {
            Output = null;
            return Task.CompletedTask;
        }

        var wl = MathF.Max(1f, Wavelength);
        _path = PathSamplingUtility.ResampleAndDeform(Input.Path, StepLength, (pos, _) =>
        {
            if (Vertical)
            {
                var dx = Amplitude * MathF.Sin((pos.Y / wl + Phase) * MathF.Tau);
                return new SKPoint(pos.X + dx, pos.Y);
            }

            var dy = Amplitude * MathF.Sin((pos.X / wl + Phase) * MathF.Tau);
            return new SKPoint(pos.X, pos.Y + dy);
        });
        Output = new OutlineWrapper { Path = _path };
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _path?.Dispose();
        _path = null;
        base.Dispose();
    }
}

[Node(typeof(OutlineCategory), nameof(TextNode.PathTwistDeformNode), nameof(TextNode.PathTwistDeformNodeDescription),
    typeof(TextNode))]
public class PathTwistDeformNode : NodeLogic
{
    private SKPath? _path;

    [InputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.PathTransformInputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Input
    {
        get => GetInput<OutlineWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Angle), nameof(TextNode.AngleDescription), typeof(TextNode))]
    [NumberPortControl(Min = -3600, Max = 3600, Default = 90f, Unit = "°")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Angle
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.RadiusLabel), nameof(TextNode.RadiusDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 40000, Default = 200f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Radius
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.OriginXLabel), nameof(TextNode.OriginXDescription), typeof(TextNode))]
    [NumberPortControl(Min = -40000, Max = 40000, Default = 0f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float CenterX
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.OriginYLabel), nameof(TextNode.OriginYDescription), typeof(TextNode))]
    [NumberPortControl(Min = -40000, Max = 40000, Default = 0f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float CenterY
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.StepLengthLabel), nameof(TextNode.StepLengthDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 500, Default = 6f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float StepLength
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.PathTransformOutputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Output
    {
        get => GetOutput<OutlineWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        _path?.Dispose();
        _path = null;
        if (Input?.Path is null)
        {
            Output = null;
            return Task.CompletedTask;
        }

        var radius = MathF.Max(1f, Radius);
        var maxRad = Angle * (MathF.PI / 180f);
        _path = PathSamplingUtility.ResampleAndDeform(Input.Path, StepLength, (pos, _) =>
        {
            var dx = pos.X - CenterX;
            var dy = pos.Y - CenterY;
            var dist = MathF.Sqrt(dx * dx + dy * dy);
            var factor = Math.Clamp(1f - dist / radius, 0f, 1f);
            var rot = maxRad * factor;
            var cos = MathF.Cos(rot);
            var sin = MathF.Sin(rot);
            return new SKPoint(CenterX + dx * cos - dy * sin, CenterY + dx * sin + dy * cos);
        });
        Output = new OutlineWrapper { Path = _path };
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _path?.Dispose();
        _path = null;
        base.Dispose();
    }
}

[Node(typeof(OutlineCategory), nameof(TextNode.PathDashNode), nameof(TextNode.PathDashNodeDescription),
    typeof(TextNode))]
public class PathDashNode : NodeLogic
{
    private SKPath? _path;

    [InputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.PathTransformInputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Input
    {
        get => GetInput<OutlineWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.DashLengthLabel), nameof(TextNode.DashLengthDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0.5f, Max = 5000, Default = 20f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float DashLength
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.GapLengthLabel), nameof(TextNode.GapLengthDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0.5f, Max = 5000, Default = 12f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float GapLength
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.PhaseLabel), nameof(TextNode.PhaseDescription), typeof(TextNode))]
    [NumberPortControl(Min = -10000, Max = 10000, Default = 0f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Phase
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.PathTransformOutputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Output
    {
        get => GetOutput<OutlineWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        _path?.Dispose();
        _path = null;
        if (Input?.Path is null)
        {
            Output = null;
            return Task.CompletedTask;
        }

        var dash = float.IsFinite(DashLength) ? MathF.Max(0.5f, DashLength) : 20f;
        var gap = float.IsFinite(GapLength) ? MathF.Max(0.5f, GapLength) : 10f;
        var period = dash + gap;
        var phase = float.IsFinite(Phase) ? Phase : 0f;
        var phaseMod = (phase % period + period) % period;

        using var builder = new SKPathBuilder();
        using var measure = new SKPathMeasure(Input.Path);
        const int maxDashesPerContour = 4096;
        do
        {
            var len = measure.Length;
            if (!float.IsFinite(len) || len <= 0f) continue;
            var pos = -phaseMod;
            var dashes = 0;
            while (pos < len && dashes < maxDashesPerContour)
            {
                var s = MathF.Max(0f, pos);
                var e = MathF.Min(len, pos + dash);
                if (e > s) measure.GetSegment(s, e, builder, true);
                pos += period;
                dashes++;
            }
        } while (measure.NextContour());

        _path = builder.Detach();
        Output = new OutlineWrapper { Path = _path };
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _path?.Dispose();
        _path = null;
        base.Dispose();
    }
}

[Node(typeof(OutlineCategory), nameof(TextNode.PathOutlineStrokeNode),
    nameof(TextNode.PathOutlineStrokeNodeDescription), typeof(TextNode))]
public class PathOutlineStrokeNode : NodeLogic
{
    private SKPath? _path;

    [InputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.PathTransformInputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Input
    {
        get => GetInput<OutlineWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.StrokeWidthLabel), nameof(TextNode.StrokeWidthDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0.5f, Max = 2000, Default = 10f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float StrokeWidth
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.StrokeCapLabel), nameof(TextNode.StrokeCapDescription), typeof(TextNode))]
    [EnumPortControl(Default = 1, IsEditable = false, Items = typeof(StrokeCapKind))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Cap
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.StrokeJoinLabel), nameof(TextNode.StrokeJoinDescription), typeof(TextNode))]
    [EnumPortControl(Default = 1, IsEditable = false, Items = typeof(StrokeJoinKind))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Join
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.PathTransformOutputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Output
    {
        get => GetOutput<OutlineWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        _path?.Dispose();
        _path = null;
        if (Input?.Path is null)
        {
            Output = null;
            return Task.CompletedTask;
        }

        using var paint = new SKPaint
        {
            Style = SKPaintStyle.Stroke,
            StrokeWidth = MathF.Max(0.5f, StrokeWidth),
            StrokeCap = (StrokeCapKind)Cap switch
            {
                StrokeCapKind.Butt => SKStrokeCap.Butt,
                StrokeCapKind.Square => SKStrokeCap.Square,
                _ => SKStrokeCap.Round
            },
            StrokeJoin = (StrokeJoinKind)Join switch
            {
                StrokeJoinKind.Miter => SKStrokeJoin.Miter,
                StrokeJoinKind.Bevel => SKStrokeJoin.Bevel,
                _ => SKStrokeJoin.Round
            }
        };

        using var builder = new SKPathBuilder();
        paint.GetFillPath(Input.Path, builder);
        _path = builder.Detach();
        Output = new OutlineWrapper { Path = _path };
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _path?.Dispose();
        _path = null;
        base.Dispose();
    }
}
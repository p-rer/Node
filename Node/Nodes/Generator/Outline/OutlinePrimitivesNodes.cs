using System.Windows.Media;
using Node.Editor.Attributes;
using Node.Graph;
using Node.Graph.Attributes;
using Node.Localize;
using Node.ValueTypes;
using SkiaSharp;

namespace Node.Nodes.Generator.Outline;

[Node(typeof(OutlineCategory), nameof(TextNode.CurveArcNode), nameof(TextNode.CurveArcNodeDescription),
    typeof(TextNode))]
public class CurveArcNode : NodeLogic
{
    private SKPath? _path;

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

    [InputPort(nameof(TextNode.RadiusXLabel), nameof(TextNode.RadiusDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 40000, Default = 100f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float RadiusX
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.RadiusYLabel), nameof(TextNode.RadiusDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 40000, Default = 100f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float RadiusY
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
    [NumberPortControl(Min = -360, Max = 360, Default = 270f, Unit = "°")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float SweepAngle
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ClosePieLabel), nameof(TextNode.ClosePieDescription), typeof(TextNode))]
    [BoolPortControl(Default = false)]
    [PortColorSetting(nameof(Colors.Green))]
    public bool ClosePie
    {
        get => GetInput<bool>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.ShapeOutlineOutputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Output
    {
        get => GetOutput<OutlineWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var rx = MathF.Max(0.01f, RadiusX);
        var ry = MathF.Max(0.01f, RadiusY);
        var sweep = Math.Clamp(SweepAngle, -359.99f, 359.99f);
        var rect = new SKRect(CenterX - rx, CenterY - ry, CenterX + rx, CenterY + ry);
        using var builder = new SKPathBuilder();
        if (ClosePie)
        {
            builder.MoveTo(CenterX, CenterY);
            builder.ArcTo(rect, StartAngle, sweep, false);
            builder.Close();
        }
        else
        {
            builder.ArcTo(rect, StartAngle, sweep, true);
        }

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

[Node(typeof(OutlineCategory), nameof(TextNode.CurveSpiralNode), nameof(TextNode.CurveSpiralNodeDescription),
    typeof(TextNode))]
public class CurveSpiralNode : NodeLogic
{
    private SKPath? _path;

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

    [InputPort(nameof(TextNode.RotationsLabel), nameof(TextNode.RotationsDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0.1f, Max = 50f, Default = 3f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Rotations
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.StartRadiusLabel), nameof(TextNode.RadiusDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 40000, Default = 10f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float StartRadius
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.EndRadiusLabel), nameof(TextNode.RadiusDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 40000, Default = 150f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float EndRadius
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ResolutionLabel), nameof(TextNode.ResolutionDescription), typeof(TextNode))]
    [NumberPortControl(Min = 8, Max = 1024, Digits = 0, Default = 128)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Resolution
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.ShapeOutlineOutputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Output
    {
        get => GetOutput<OutlineWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var steps = Math.Clamp(Resolution, 8, 2048);
        using var builder = new SKPathBuilder();
        for (var i = 0; i <= steps; i++)
        {
            var t = i / (float)steps;
            var angle = t * Rotations * MathF.Tau;
            var r = StartRadius + (EndRadius - StartRadius) * t;
            var x = CenterX + r * MathF.Cos(angle);
            var y = CenterY + r * MathF.Sin(angle);
            if (i == 0) builder.MoveTo(x, y);
            else builder.LineTo(x, y);
        }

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

[Node(typeof(OutlineCategory), nameof(TextNode.CurveQuadraticBezierNode),
    nameof(TextNode.CurveQuadraticBezierNodeDescription), typeof(TextNode))]
public class CurveQuadraticBezierNode : NodeLogic
{
    private SKPath? _path;

    [InputPort(nameof(TextNode.Point0XLabel), nameof(TextNode.XValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -40000, Max = 40000, Default = -150f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float P0X
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Point0YLabel), nameof(TextNode.YValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -40000, Max = 40000, Default = 0f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float P0Y
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Point1XLabel), nameof(TextNode.XValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -40000, Max = 40000, Default = 0f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float P1X
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Point1YLabel), nameof(TextNode.YValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -40000, Max = 40000, Default = -150f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float P1Y
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Point2XLabel), nameof(TextNode.XValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -40000, Max = 40000, Default = 150f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float P2X
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Point2YLabel), nameof(TextNode.YValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -40000, Max = 40000, Default = 0f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float P2Y
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.ShapeOutlineOutputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Output
    {
        get => GetOutput<OutlineWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        using var builder = new SKPathBuilder();
        builder.MoveTo(P0X, P0Y);
        builder.QuadTo(P1X, P1Y, P2X, P2Y);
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

[Node(typeof(OutlineCategory), nameof(TextNode.CurveCubicBezierNode), nameof(TextNode.CurveCubicBezierNodeDescription),
    typeof(TextNode))]
public class CurveCubicBezierNode : NodeLogic
{
    private SKPath? _path;

    [InputPort(nameof(TextNode.Point0XLabel), nameof(TextNode.XValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -40000, Max = 40000, Default = -150f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float P0X
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Point0YLabel), nameof(TextNode.YValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -40000, Max = 40000, Default = 0f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float P0Y
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Point1XLabel), nameof(TextNode.XValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -40000, Max = 40000, Default = -50f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float P1X
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Point1YLabel), nameof(TextNode.YValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -40000, Max = 40000, Default = -150f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float P1Y
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Point2XLabel), nameof(TextNode.XValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -40000, Max = 40000, Default = 50f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float P2X
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Point2YLabel), nameof(TextNode.YValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -40000, Max = 40000, Default = 150f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float P2Y
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Point3XLabel), nameof(TextNode.XValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -40000, Max = 40000, Default = 150f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float P3X
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Point3YLabel), nameof(TextNode.YValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -40000, Max = 40000, Default = 0f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float P3Y
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.ShapeOutlineOutputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Output
    {
        get => GetOutput<OutlineWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        using var builder = new SKPathBuilder();
        builder.MoveTo(P0X, P0Y);
        builder.CubicTo(P1X, P1Y, P2X, P2Y, P3X, P3Y);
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

[Node(typeof(OutlineCategory), nameof(TextNode.CurveWaveNode), nameof(TextNode.CurveWaveNodeDescription),
    typeof(TextNode))]
public class CurveWaveNode : NodeLogic
{
    private SKPath? _path;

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

    [InputPort(nameof(TextNode.Length), nameof(TextNode.LengthDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 40000, Default = 400f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Length
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.AmplitudeLabel), nameof(TextNode.AmplitudeDescription), typeof(TextNode))]
    [NumberPortControl(Min = -10000, Max = 10000, Default = 50f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Amplitude
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.FrequencyLabel), nameof(TextNode.FrequencyDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0.01f, Max = 100, Default = 3f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Frequency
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

    [InputPort(nameof(TextNode.ResolutionLabel), nameof(TextNode.ResolutionDescription), typeof(TextNode))]
    [NumberPortControl(Min = 8, Max = 1024, Digits = 0, Default = 128)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Resolution
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.ShapeOutlineOutputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Output
    {
        get => GetOutput<OutlineWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var steps = Math.Clamp(Resolution, 8, 2048);
        var startX = CenterX - Length * 0.5f;
        using var builder = new SKPathBuilder();
        for (var i = 0; i <= steps; i++)
        {
            var t = i / (float)steps;
            var x = startX + Length * t;
            var y = CenterY + Amplitude * MathF.Sin((t * Frequency + Phase) * MathF.Tau);
            if (i == 0) builder.MoveTo(x, y);
            else builder.LineTo(x, y);
        }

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

[Node(typeof(OutlineCategory), nameof(TextNode.CurveGridNode), nameof(TextNode.CurveGridNodeDescription),
    typeof(TextNode))]
public class CurveGridNode : NodeLogic
{
    private SKPath? _path;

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
    [NumberPortControl(Min = 1, Max = 40000, Default = 400f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Width
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ShapeHeightLabel), nameof(TextNode.ShapeHeightDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 40000, Default = 400f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Height
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ColumnsLabel), nameof(TextNode.ColumnsDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 100, Digits = 0, Default = 4)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Columns
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.RowsLabel), nameof(TextNode.RowsDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 100, Digits = 0, Default = 4)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Rows
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.ShapeOutlineOutputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Output
    {
        get => GetOutput<OutlineWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var cols = Math.Clamp(Columns, 1, 200);
        var rows = Math.Clamp(Rows, 1, 200);
        var left = CenterX - Width * 0.5f;
        var top = CenterY - Height * 0.5f;
        using var builder = new SKPathBuilder();
        for (var c = 0; c <= cols; c++)
        {
            var x = left + Width * (c / (float)cols);
            builder.MoveTo(x, top);
            builder.LineTo(x, top + Height);
        }

        for (var r = 0; r <= rows; r++)
        {
            var y = top + Height * (r / (float)rows);
            builder.MoveTo(left, y);
            builder.LineTo(left + Width, y);
        }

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

[Node(typeof(OutlineCategory), nameof(TextNode.ShapeRingNode), nameof(TextNode.ShapeRingNodeDescription),
    typeof(TextNode))]
public class ShapeRingNode : NodeLogic
{
    private SKPath? _path;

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

    [InputPort(nameof(TextNode.OuterRadiusLabel), nameof(TextNode.RadiusDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 40000, Default = 120f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float OuterRadius
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.InnerRadiusLabel), nameof(TextNode.RadiusDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 40000, Default = 70f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float InnerRadius
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.ShapeOutlineOutputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Output
    {
        get => GetOutput<OutlineWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var outer = MathF.Max(1f, OuterRadius);
        var inner = Math.Clamp(InnerRadius, 0f, outer - 0.1f);
        using var builder = new SKPathBuilder();
        builder.AddCircle(CenterX, CenterY, outer);
        if (inner > 0.01f)
            builder.AddCircle(CenterX, CenterY, inner, SKPathDirection.CounterClockwise);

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

[Node(typeof(OutlineCategory), nameof(TextNode.ShapeGearNode), nameof(TextNode.ShapeGearNodeDescription),
    typeof(TextNode))]
public class ShapeGearNode : NodeLogic
{
    private SKPath? _path;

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

    [InputPort(nameof(TextNode.TeethLabel), nameof(TextNode.TeethDescription), typeof(TextNode))]
    [NumberPortControl(Min = 3, Max = 64, Digits = 0, Default = 12)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Teeth
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.OuterRadiusLabel), nameof(TextNode.RadiusDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 40000, Default = 120f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float OuterRadius
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.InnerRadiusLabel), nameof(TextNode.RadiusDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 40000, Default = 95f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float InnerRadius
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.HoleRadiusLabel), nameof(TextNode.HoleRadiusDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 40000, Default = 35f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float HoleRadius
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.RotationPortLabel), nameof(TextNode.ShapeRotationDescription), typeof(TextNode))]
    [NumberPortControl(Min = -3600, Max = 3600, Default = 0f, Unit = "°")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Rotation
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.ShapeOutlineOutputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Output
    {
        get => GetOutput<OutlineWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var teeth = Math.Clamp(Teeth, 3, 128);
        var outer = MathF.Max(1f, OuterRadius);
        var inner = MathF.Max(0.5f, MathF.Min(InnerRadius, outer));
        var hole = Math.Clamp(HoleRadius, 0f, inner - 0.5f);

        var pts = new SKPoint[teeth * 4];
        var step = MathF.Tau / teeth;
        for (var i = 0; i < teeth; i++)
        {
            var a0 = i * step;
            var a1 = a0 + step * 0.2f;
            var a2 = a0 + step * 0.5f;
            var a3 = a0 + step * 0.7f;
            pts[i * 4 + 0] = new SKPoint(CenterX + inner * MathF.Cos(a0), CenterY + inner * MathF.Sin(a0));
            pts[i * 4 + 1] = new SKPoint(CenterX + outer * MathF.Cos(a1), CenterY + outer * MathF.Sin(a1));
            pts[i * 4 + 2] = new SKPoint(CenterX + outer * MathF.Cos(a2), CenterY + outer * MathF.Sin(a2));
            pts[i * 4 + 3] = new SKPoint(CenterX + inner * MathF.Cos(a3), CenterY + inner * MathF.Sin(a3));
        }

        using var builder = new SKPathBuilder();
        builder.AddPoly(pts);
        if (hole > 0.1f)
            builder.AddCircle(CenterX, CenterY, hole, SKPathDirection.CounterClockwise);

        var path = builder.Detach();
        if (Rotation != 0f)
            path.Transform(SKMatrix.CreateRotationDegrees(Rotation, CenterX, CenterY));

        _path?.Dispose();
        _path = path;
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

[Node(typeof(OutlineCategory), nameof(TextNode.ShapeHeartNode), nameof(TextNode.ShapeHeartNodeDescription),
    typeof(TextNode))]
public class ShapeHeartNode : NodeLogic
{
    private SKPath? _path;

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
    [NumberPortControl(Min = 1, Max = 40000, Default = 200f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Width
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ShapeHeightLabel), nameof(TextNode.ShapeHeightDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 40000, Default = 200f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Height
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.ShapeOutlineOutputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Output
    {
        get => GetOutput<OutlineWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        const int steps = 96;
        var sx = Width / 32f;
        var sy = Height / 30f;
        using var builder = new SKPathBuilder();
        for (var i = 0; i <= steps; i++)
        {
            var t = i / (float)steps * MathF.Tau;
            var sin = MathF.Sin(t);
            var hx = 16f * sin * sin * sin;
            var hy = -(13f * MathF.Cos(t) - 5f * MathF.Cos(2f * t) - 2f * MathF.Cos(3f * t) - MathF.Cos(4f * t));
            var x = CenterX + hx * sx;
            var y = CenterY + hy * sy;
            if (i == 0) builder.MoveTo(x, y);
            else builder.LineTo(x, y);
        }

        builder.Close();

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

[Node(typeof(OutlineCategory), nameof(TextNode.ShapeArrowNode), nameof(TextNode.ShapeArrowNodeDescription),
    typeof(TextNode))]
public class ShapeArrowNode : NodeLogic
{
    private SKPath? _path;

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

    [InputPort(nameof(TextNode.Length), nameof(TextNode.LengthDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 40000, Default = 220f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Length
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ShaftWidthLabel), nameof(TextNode.ShaftWidthDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 40000, Default = 40f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float ShaftWidth
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.HeadLengthLabel), nameof(TextNode.HeadLengthDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 40000, Default = 70f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float HeadLength
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.HeadWidthLabel), nameof(TextNode.HeadWidthDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 40000, Default = 110f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float HeadWidth
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.RotationPortLabel), nameof(TextNode.ShapeRotationDescription), typeof(TextNode))]
    [NumberPortControl(Min = -3600, Max = 3600, Default = 0f, Unit = "°")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Rotation
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.ShapeOutlineOutputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Output
    {
        get => GetOutput<OutlineWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var len = float.IsFinite(Length) ? MathF.Max(1f, Length) : 1f;
        var halfLen = len * 0.5f;
        var headLen = float.IsFinite(HeadLength) ? Math.Clamp(HeadLength, 1f, len) : MathF.Min(1f, len);
        var halfShaft = MathF.Max(0.5f, ShaftWidth) * 0.5f;
        var halfHead = MathF.Max(halfShaft, HeadWidth * 0.5f);
        var neckX = CenterX + halfLen - headLen;

        var pts = new[]
        {
            new SKPoint(CenterX - halfLen, CenterY - halfShaft),
            new SKPoint(neckX, CenterY - halfShaft),
            new SKPoint(neckX, CenterY - halfHead),
            new SKPoint(CenterX + halfLen, CenterY),
            new SKPoint(neckX, CenterY + halfHead),
            new SKPoint(neckX, CenterY + halfShaft),
            new SKPoint(CenterX - halfLen, CenterY + halfShaft)
        };

        using var builder = new SKPathBuilder();
        builder.AddPoly(pts);
        var path = builder.Detach();
        if (Rotation != 0f)
            path.Transform(SKMatrix.CreateRotationDegrees(Rotation, CenterX, CenterY));

        _path?.Dispose();
        _path = path;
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

[Node(typeof(OutlineCategory), nameof(TextNode.ShapeCrossNode), nameof(TextNode.ShapeCrossNodeDescription),
    typeof(TextNode))]
public class ShapeCrossNode : NodeLogic
{
    private SKPath? _path;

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
    [NumberPortControl(Min = 1, Max = 40000, Default = 200f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Width
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ShapeHeightLabel), nameof(TextNode.ShapeHeightDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 40000, Default = 200f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Height
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ThicknessLabel), nameof(TextNode.ThicknessDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 40000, Default = 50f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Thickness
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.RotationPortLabel), nameof(TextNode.ShapeRotationDescription), typeof(TextNode))]
    [NumberPortControl(Min = -3600, Max = 3600, Default = 0f, Unit = "°")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Rotation
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.ShapeOutlineOutputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Output
    {
        get => GetOutput<OutlineWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var hw = MathF.Max(1f, Width) * 0.5f;
        var hh = MathF.Max(1f, Height) * 0.5f;
        var ht = Math.Clamp(Thickness * 0.5f, 0.5f, MathF.Min(hw, hh));

        var pts = new[]
        {
            new SKPoint(CenterX - ht, CenterY - hh),
            new SKPoint(CenterX + ht, CenterY - hh),
            new SKPoint(CenterX + ht, CenterY - ht),
            new SKPoint(CenterX + hw, CenterY - ht),
            new SKPoint(CenterX + hw, CenterY + ht),
            new SKPoint(CenterX + ht, CenterY + ht),
            new SKPoint(CenterX + ht, CenterY + hh),
            new SKPoint(CenterX - ht, CenterY + hh),
            new SKPoint(CenterX - ht, CenterY + ht),
            new SKPoint(CenterX - hw, CenterY + ht),
            new SKPoint(CenterX - hw, CenterY - ht),
            new SKPoint(CenterX - ht, CenterY - ht)
        };

        using var builder = new SKPathBuilder();
        builder.AddPoly(pts);
        var path = builder.Detach();
        if (Rotation != 0f)
            path.Transform(SKMatrix.CreateRotationDegrees(Rotation, CenterX, CenterY));

        _path?.Dispose();
        _path = path;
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

[Node(typeof(OutlineCategory), nameof(TextNode.ShapeCapsuleNode), nameof(TextNode.ShapeCapsuleNodeDescription),
    typeof(TextNode))]
public class ShapeCapsuleNode : NodeLogic
{
    private SKPath? _path;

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
    [NumberPortControl(Min = 1, Max = 40000, Default = 240f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Width
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ShapeHeightLabel), nameof(TextNode.ShapeHeightDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 40000, Default = 80f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Height
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.RotationPortLabel), nameof(TextNode.ShapeRotationDescription), typeof(TextNode))]
    [NumberPortControl(Min = -3600, Max = 3600, Default = 0f, Unit = "°")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Rotation
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.ShapeOutlineOutputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Output
    {
        get => GetOutput<OutlineWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var w = MathF.Max(1f, Width);
        var h = MathF.Max(1f, Height);
        var r = MathF.Min(w, h) * 0.5f;
        var rect = new SKRect(CenterX - w * 0.5f, CenterY - h * 0.5f, CenterX + w * 0.5f, CenterY + h * 0.5f);

        using var builder = new SKPathBuilder();
        builder.AddRoundRect(rect, r, r);
        var path = builder.Detach();
        if (Rotation != 0f)
            path.Transform(SKMatrix.CreateRotationDegrees(Rotation, CenterX, CenterY));

        _path?.Dispose();
        _path = path;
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
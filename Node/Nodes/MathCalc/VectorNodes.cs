using System.ComponentModel.DataAnnotations;
using System.Numerics;
using System.Windows.Media;
using Node.Editor.Attributes;
using Node.Graph;
using Node.Graph.Attributes;
using Node.Localize;

namespace Node.Nodes.MathCalc;

public enum Vector2MathOp
{
    [Display(Name = nameof(TextNode.VecOpAdd), ResourceType = typeof(TextNode))]
    Add,

    [Display(Name = nameof(TextNode.VecOpSubtract), ResourceType = typeof(TextNode))]
    Subtract,

    [Display(Name = nameof(TextNode.VecOpMultiply), ResourceType = typeof(TextNode))]
    Multiply,

    [Display(Name = nameof(TextNode.VecOpDivide), ResourceType = typeof(TextNode))]
    Divide,

    [Display(Name = nameof(TextNode.VecOpScale), ResourceType = typeof(TextNode))]
    Scale,

    [Display(Name = nameof(TextNode.VecOpMin), ResourceType = typeof(TextNode))]
    Min,

    [Display(Name = nameof(TextNode.VecOpMax), ResourceType = typeof(TextNode))]
    Max,

    [Display(Name = nameof(TextNode.VecOpFloor), ResourceType = typeof(TextNode))]
    Floor,

    [Display(Name = nameof(TextNode.VecOpCeil), ResourceType = typeof(TextNode))]
    Ceil,

    [Display(Name = nameof(TextNode.VecOpFraction), ResourceType = typeof(TextNode))]
    Fraction,

    [Display(Name = nameof(TextNode.VecOpModulo), ResourceType = typeof(TextNode))]
    Modulo,

    [Display(Name = nameof(TextNode.VecOpSnap), ResourceType = typeof(TextNode))]
    Snap,

    [Display(Name = nameof(TextNode.VecOpAbs), ResourceType = typeof(TextNode))]
    Abs,

    [Display(Name = nameof(TextNode.VecOpReflect), ResourceType = typeof(TextNode))]
    Reflect,

    [Display(Name = nameof(TextNode.VecOpProject), ResourceType = typeof(TextNode))]
    Project
}

public enum Vector3MathOp
{
    [Display(Name = nameof(TextNode.VecOpAdd), ResourceType = typeof(TextNode))]
    Add,

    [Display(Name = nameof(TextNode.VecOpSubtract), ResourceType = typeof(TextNode))]
    Subtract,

    [Display(Name = nameof(TextNode.VecOpMultiply), ResourceType = typeof(TextNode))]
    Multiply,

    [Display(Name = nameof(TextNode.VecOpDivide), ResourceType = typeof(TextNode))]
    Divide,

    [Display(Name = nameof(TextNode.VecOpScale), ResourceType = typeof(TextNode))]
    Scale,

    [Display(Name = nameof(TextNode.VecOpCross), ResourceType = typeof(TextNode))]
    Cross,

    [Display(Name = nameof(TextNode.VecOpMin), ResourceType = typeof(TextNode))]
    Min,

    [Display(Name = nameof(TextNode.VecOpMax), ResourceType = typeof(TextNode))]
    Max,

    [Display(Name = nameof(TextNode.VecOpAbs), ResourceType = typeof(TextNode))]
    Abs,

    [Display(Name = nameof(TextNode.VecOpReflect), ResourceType = typeof(TextNode))]
    Reflect,

    [Display(Name = nameof(TextNode.VecOpProject), ResourceType = typeof(TextNode))]
    Project
}

[Node(typeof(MathVectorCategory), nameof(TextNode.CombineVector2Node), nameof(TextNode.CombineVector2NodeDescription), typeof(TextNode))]
public class CombineVector2Node : NodeLogic
{
    [InputPort(nameof(TextNode.XValue), nameof(TextNode.XValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float X { get => GetInput<float>(); set => SetInput(value); }

    [InputPort(nameof(TextNode.YValue), nameof(TextNode.YValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Y { get => GetInput<float>(); set => SetInput(value); }

    [OutputPort(nameof(TextNode.VectorPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector2 Vector { get => GetOutput<Vector2>(); set => SetOutput(value); }

    protected override Task Calculate()
    {
        Vector = new Vector2(X, Y);
        return Task.CompletedTask;
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.SeparateVector2Node), nameof(TextNode.SeparateVector2NodeDescription), typeof(TextNode))]
public class SeparateVector2Node : NodeLogic
{
    [InputPort(nameof(TextNode.VectorPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector2 Vector { get => GetInput<Vector2>(); set => SetInput(value); }

    [OutputPort(nameof(TextNode.XValue), nameof(TextNode.XValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float X { get => GetOutput<float>(); set => SetOutput(value); }

    [OutputPort(nameof(TextNode.YValue), nameof(TextNode.YValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Y { get => GetOutput<float>(); set => SetOutput(value); }

    protected override Task Calculate()
    {
        X = Vector.X;
        Y = Vector.Y;
        return Task.CompletedTask;
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.CombineVector3Node), nameof(TextNode.CombineVector3NodeDescription), typeof(TextNode))]
public class CombineVector3Node : NodeLogic
{
    [InputPort(nameof(TextNode.XValue), nameof(TextNode.XValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float X { get => GetInput<float>(); set => SetInput(value); }

    [InputPort(nameof(TextNode.YValue), nameof(TextNode.YValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Y { get => GetInput<float>(); set => SetInput(value); }

    [InputPort(nameof(TextNode.ZValue), nameof(TextNode.ZValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Z { get => GetInput<float>(); set => SetInput(value); }

    [OutputPort(nameof(TextNode.VectorPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector3 Vector { get => GetOutput<Vector3>(); set => SetOutput(value); }

    protected override Task Calculate()
    {
        Vector = new Vector3(X, Y, Z);
        return Task.CompletedTask;
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.SeparateVector3Node), nameof(TextNode.SeparateVector3NodeDescription), typeof(TextNode))]
public class SeparateVector3Node : NodeLogic
{
    [InputPort(nameof(TextNode.VectorPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector3 Vector { get => GetInput<Vector3>(); set => SetInput(value); }

    [OutputPort(nameof(TextNode.XValue), nameof(TextNode.XValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float X { get => GetOutput<float>(); set => SetOutput(value); }

    [OutputPort(nameof(TextNode.YValue), nameof(TextNode.YValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Y { get => GetOutput<float>(); set => SetOutput(value); }

    [OutputPort(nameof(TextNode.ZValue), nameof(TextNode.ZValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Z { get => GetOutput<float>(); set => SetOutput(value); }

    protected override Task Calculate()
    {
        X = Vector.X;
        Y = Vector.Y;
        Z = Vector.Z;
        return Task.CompletedTask;
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.Vector2MathNode), nameof(TextNode.Vector2MathNodeDescription), typeof(TextNode))]
public class Vector2MathNode : NodeLogic
{
    [InputPort(nameof(TextNode.OperationLabel), nameof(TextNode.OperationDescription), typeof(TextNode))]
    [EnumPortControl(Default = 0, IsEditable = false, Items = typeof(Vector2MathOp))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Operation { get => GetInput<int>(); set => SetInput(value); }

    [InputPort(nameof(TextNode.VectorAPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector2 A { get => GetInput<Vector2>(); set => SetInput(value); }

    [InputPort(nameof(TextNode.VectorBPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector2 B { get => GetInput<Vector2>(); set => SetInput(value); }

    [InputPort(nameof(TextNode.ScaleLabel), nameof(TextNode.ScaleDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000, Default = 1f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Scale { get => GetInput<float>(); set => SetInput(value); }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector2 Result { get => GetOutput<Vector2>(); set => SetOutput(value); }

    private static float SafeDiv(float a, float b) => MathF.Abs(b) < 1e-6f ? 0f : a / b;
    private static float SafeMod(float a, float b) => MathF.Abs(b) < 1e-6f ? 0f : a % b;
    private static float SafeSnap(float a, float b) => MathF.Abs(b) < 1e-6f ? a : MathF.Floor(a / b) * b;

    protected override Task Calculate()
    {
        Result = (Vector2MathOp)Operation switch
        {
            Vector2MathOp.Add => A + B,
            Vector2MathOp.Subtract => A - B,
            Vector2MathOp.Multiply => A * B,
            Vector2MathOp.Divide => new Vector2(SafeDiv(A.X, B.X), SafeDiv(A.Y, B.Y)),
            Vector2MathOp.Scale => A * Scale,
            Vector2MathOp.Min => Vector2.Min(A, B),
            Vector2MathOp.Max => Vector2.Max(A, B),
            Vector2MathOp.Floor => new Vector2(MathF.Floor(A.X), MathF.Floor(A.Y)),
            Vector2MathOp.Ceil => new Vector2(MathF.Ceiling(A.X), MathF.Ceiling(A.Y)),
            Vector2MathOp.Fraction => new Vector2(A.X - MathF.Floor(A.X), A.Y - MathF.Floor(A.Y)),
            Vector2MathOp.Modulo => new Vector2(SafeMod(A.X, B.X), SafeMod(A.Y, B.Y)),
            Vector2MathOp.Snap => new Vector2(SafeSnap(A.X, B.X), SafeSnap(A.Y, B.Y)),
            Vector2MathOp.Abs => Vector2.Abs(A),
            Vector2MathOp.Reflect => B.LengthSquared() < 1e-8f ? A : Vector2.Reflect(A, Vector2.Normalize(B)),
            Vector2MathOp.Project => B.LengthSquared() < 1e-8f ? Vector2.Zero : B * (Vector2.Dot(A, B) / B.LengthSquared()),
            _ => A + B
        };
        return Task.CompletedTask;
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.Vector2LengthNode), nameof(TextNode.Vector2LengthNodeDescription), typeof(TextNode))]
public class Vector2LengthNode : NodeLogic
{
    [InputPort(nameof(TextNode.VectorAPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector2 A { get => GetInput<Vector2>(); set => SetInput(value); }

    [InputPort(nameof(TextNode.VectorBPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector2 B { get => GetInput<Vector2>(); set => SetInput(value); }

    [OutputPort(nameof(TextNode.Length), nameof(TextNode.LengthDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Length { get => GetOutput<float>(); set => SetOutput(value); }

    [OutputPort(nameof(TextNode.DistanceLabel), nameof(TextNode.DistanceDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Distance { get => GetOutput<float>(); set => SetOutput(value); }

    [OutputPort(nameof(TextNode.DistanceSqLabel), nameof(TextNode.DistanceSqDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float DistanceSquared { get => GetOutput<float>(); set => SetOutput(value); }

    protected override Task Calculate()
    {
        Length = A.Length();
        Distance = Vector2.Distance(A, B);
        DistanceSquared = Vector2.DistanceSquared(A, B);
        return Task.CompletedTask;
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.Vector2NormalizeNode), nameof(TextNode.Vector2NormalizeNodeDescription), typeof(TextNode))]
public class Vector2NormalizeNode : NodeLogic
{
    [InputPort(nameof(TextNode.VectorPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector2 Vector { get => GetInput<Vector2>(); set => SetInput(value); }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector2 Normalized { get => GetOutput<Vector2>(); set => SetOutput(value); }

    [OutputPort(nameof(TextNode.Length), nameof(TextNode.LengthDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Length { get => GetOutput<float>(); set => SetOutput(value); }

    protected override Task Calculate()
    {
        Length = Vector.Length();
        Normalized = Length > 1e-6f ? Vector / Length : Vector2.Zero;
        return Task.CompletedTask;
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.Vector2DotCrossNode), nameof(TextNode.Vector2DotCrossNodeDescription), typeof(TextNode))]
public class Vector2DotCrossNode : NodeLogic
{
    [InputPort(nameof(TextNode.VectorAPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector2 A { get => GetInput<Vector2>(); set => SetInput(value); }

    [InputPort(nameof(TextNode.VectorBPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector2 B { get => GetInput<Vector2>(); set => SetInput(value); }

    [OutputPort(nameof(TextNode.DotLabel), nameof(TextNode.DotDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Dot { get => GetOutput<float>(); set => SetOutput(value); }

    [OutputPort(nameof(TextNode.CrossLabel), nameof(TextNode.CrossDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Cross { get => GetOutput<float>(); set => SetOutput(value); }

    [OutputPort(nameof(TextNode.Angle), nameof(TextNode.AngleDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float AngleDegrees { get => GetOutput<float>(); set => SetOutput(value); }

    protected override Task Calculate()
    {
        Dot = Vector2.Dot(A, B);
        Cross = A.X * B.Y - A.Y * B.X;
        AngleDegrees = MathF.Atan2(Cross, Dot) * (180f / MathF.PI);
        return Task.CompletedTask;
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.Vector2RotateNode), nameof(TextNode.Vector2RotateNodeDescription), typeof(TextNode))]
public class Vector2RotateNode : NodeLogic
{
    [InputPort(nameof(TextNode.VectorPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector2 Vector { get => GetInput<Vector2>(); set => SetInput(value); }

    [InputPort(nameof(TextNode.CenterVectorLabel), nameof(TextNode.CenterVectorDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector2 Center { get => GetInput<Vector2>(); set => SetInput(value); }

    [InputPort(nameof(TextNode.Angle), nameof(TextNode.AngleDescription), typeof(TextNode))]
    [NumberPortControl(Min = -36000, Max = 36000, Default = 0f, Unit = "°")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Angle { get => GetInput<float>(); set => SetInput(value); }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector2 Result { get => GetOutput<Vector2>(); set => SetOutput(value); }

    protected override Task Calculate()
    {
        var rad = Angle * (MathF.PI / 180f);
        var cos = MathF.Cos(rad);
        var sin = MathF.Sin(rad);
        var d = Vector - Center;
        Result = new Vector2(d.X * cos - d.Y * sin + Center.X, d.X * sin + d.Y * cos + Center.Y);
        return Task.CompletedTask;
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.Vector2LerpNode), nameof(TextNode.Vector2LerpNodeDescription), typeof(TextNode))]
public class Vector2LerpNode : NodeLogic
{
    [InputPort(nameof(TextNode.VectorAPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector2 A { get => GetInput<Vector2>(); set => SetInput(value); }

    [InputPort(nameof(TextNode.VectorBPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector2 B { get => GetInput<Vector2>(); set => SetInput(value); }

    [InputPort(nameof(TextNode.InterpolationFactor), nameof(TextNode.InterpolationFactorDescription), typeof(TextNode))]
    [NumberPortControl(Min = -10, Max = 10, Default = 0.5f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float T { get => GetInput<float>(); set => SetInput(value); }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector2 Result { get => GetOutput<Vector2>(); set => SetOutput(value); }

    protected override Task Calculate()
    {
        Result = Vector2.Lerp(A, B, T);
        return Task.CompletedTask;
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.Vector2PolarNode), nameof(TextNode.Vector2PolarNodeDescription), typeof(TextNode))]
public class Vector2PolarNode : NodeLogic
{
    [InputPort(nameof(TextNode.RadiusLabel), nameof(TextNode.RadiusDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000, Default = 100f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Radius { get => GetInput<float>(); set => SetInput(value); }

    [InputPort(nameof(TextNode.Angle), nameof(TextNode.AngleDescription), typeof(TextNode))]
    [NumberPortControl(Min = -36000, Max = 36000, Default = 0f, Unit = "°")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Angle { get => GetInput<float>(); set => SetInput(value); }

    [OutputPort(nameof(TextNode.VectorPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector2 Vector { get => GetOutput<Vector2>(); set => SetOutput(value); }

    protected override Task Calculate()
    {
        var rad = Angle * (MathF.PI / 180f);
        Vector = new Vector2(Radius * MathF.Cos(rad), Radius * MathF.Sin(rad));
        return Task.CompletedTask;
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.Vector2ToPolarNode), nameof(TextNode.Vector2ToPolarNodeDescription), typeof(TextNode))]
public class Vector2ToPolarNode : NodeLogic
{
    [InputPort(nameof(TextNode.VectorPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector2 Vector { get => GetInput<Vector2>(); set => SetInput(value); }

    [OutputPort(nameof(TextNode.RadiusLabel), nameof(TextNode.RadiusDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Radius { get => GetOutput<float>(); set => SetOutput(value); }

    [OutputPort(nameof(TextNode.Angle), nameof(TextNode.AngleDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Angle { get => GetOutput<float>(); set => SetOutput(value); }

    protected override Task Calculate()
    {
        Radius = Vector.Length();
        Angle = MathF.Atan2(Vector.Y, Vector.X) * (180f / MathF.PI);
        return Task.CompletedTask;
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.Vector2ClampNode), nameof(TextNode.Vector2ClampNodeDescription), typeof(TextNode))]
public class Vector2ClampNode : NodeLogic
{
    [InputPort(nameof(TextNode.VectorPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector2 Vector { get => GetInput<Vector2>(); set => SetInput(value); }

    [InputPort(nameof(TextNode.MinXLabel), nameof(TextNode.MinimumDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000, Default = 0f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float MinX { get => GetInput<float>(); set => SetInput(value); }

    [InputPort(nameof(TextNode.MinYLabel), nameof(TextNode.MinimumDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000, Default = 0f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float MinY { get => GetInput<float>(); set => SetInput(value); }

    [InputPort(nameof(TextNode.MaxXLabel), nameof(TextNode.MaximumDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000, Default = 1f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float MaxX { get => GetInput<float>(); set => SetInput(value); }

    [InputPort(nameof(TextNode.MaxYLabel), nameof(TextNode.MaximumDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000, Default = 1f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float MaxY { get => GetInput<float>(); set => SetInput(value); }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector2 Result { get => GetOutput<Vector2>(); set => SetOutput(value); }

    protected override Task Calculate()
    {
        var min = new Vector2(MathF.Min(MinX, MaxX), MathF.Min(MinY, MaxY));
        var max = new Vector2(MathF.Max(MinX, MaxX), MathF.Max(MinY, MaxY));
        Result = Vector2.Clamp(Vector, min, max);
        return Task.CompletedTask;
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.Vector3MathNode), nameof(TextNode.Vector3MathNodeDescription), typeof(TextNode))]
public class Vector3MathNode : NodeLogic
{
    [InputPort(nameof(TextNode.OperationLabel), nameof(TextNode.OperationDescription), typeof(TextNode))]
    [EnumPortControl(Default = 0, IsEditable = false, Items = typeof(Vector3MathOp))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Operation { get => GetInput<int>(); set => SetInput(value); }

    [InputPort(nameof(TextNode.VectorAPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector3 A { get => GetInput<Vector3>(); set => SetInput(value); }

    [InputPort(nameof(TextNode.VectorBPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector3 B { get => GetInput<Vector3>(); set => SetInput(value); }

    [InputPort(nameof(TextNode.ScaleLabel), nameof(TextNode.ScaleDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000, Default = 1f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Scale { get => GetInput<float>(); set => SetInput(value); }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector3 Result { get => GetOutput<Vector3>(); set => SetOutput(value); }

    private static float SafeDiv(float a, float b) => MathF.Abs(b) < 1e-6f ? 0f : a / b;

    protected override Task Calculate()
    {
        Result = (Vector3MathOp)Operation switch
        {
            Vector3MathOp.Add => A + B,
            Vector3MathOp.Subtract => A - B,
            Vector3MathOp.Multiply => A * B,
            Vector3MathOp.Divide => new Vector3(SafeDiv(A.X, B.X), SafeDiv(A.Y, B.Y), SafeDiv(A.Z, B.Z)),
            Vector3MathOp.Scale => A * Scale,
            Vector3MathOp.Cross => Vector3.Cross(A, B),
            Vector3MathOp.Min => Vector3.Min(A, B),
            Vector3MathOp.Max => Vector3.Max(A, B),
            Vector3MathOp.Abs => Vector3.Abs(A),
            Vector3MathOp.Reflect => B.LengthSquared() < 1e-8f ? A : Vector3.Reflect(A, Vector3.Normalize(B)),
            Vector3MathOp.Project => B.LengthSquared() < 1e-8f ? Vector3.Zero : B * (Vector3.Dot(A, B) / B.LengthSquared()),
            _ => A + B
        };
        return Task.CompletedTask;
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.Vector3DotLengthNode), nameof(TextNode.Vector3DotLengthNodeDescription), typeof(TextNode))]
public class Vector3DotLengthNode : NodeLogic
{
    [InputPort(nameof(TextNode.VectorAPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector3 A { get => GetInput<Vector3>(); set => SetInput(value); }

    [InputPort(nameof(TextNode.VectorBPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector3 B { get => GetInput<Vector3>(); set => SetInput(value); }

    [OutputPort(nameof(TextNode.DotLabel), nameof(TextNode.DotDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Dot { get => GetOutput<float>(); set => SetOutput(value); }

    [OutputPort(nameof(TextNode.Length), nameof(TextNode.LengthDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Length { get => GetOutput<float>(); set => SetOutput(value); }

    [OutputPort(nameof(TextNode.DistanceLabel), nameof(TextNode.DistanceDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Distance { get => GetOutput<float>(); set => SetOutput(value); }

    protected override Task Calculate()
    {
        Dot = Vector3.Dot(A, B);
        Length = A.Length();
        Distance = Vector3.Distance(A, B);
        return Task.CompletedTask;
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.Vector3NormalizeNode), nameof(TextNode.Vector3NormalizeNodeDescription), typeof(TextNode))]
public class Vector3NormalizeNode : NodeLogic
{
    [InputPort(nameof(TextNode.VectorPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector3 Vector { get => GetInput<Vector3>(); set => SetInput(value); }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector3 Normalized { get => GetOutput<Vector3>(); set => SetOutput(value); }

    [OutputPort(nameof(TextNode.Length), nameof(TextNode.LengthDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Length { get => GetOutput<float>(); set => SetOutput(value); }

    protected override Task Calculate()
    {
        Length = Vector.Length();
        Normalized = Length > 1e-6f ? Vector / Length : Vector3.Zero;
        return Task.CompletedTask;
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.Vector3RotateNode), nameof(TextNode.Vector3RotateNodeDescription), typeof(TextNode))]
public class Vector3RotateNode : NodeLogic
{
    [InputPort(nameof(TextNode.VectorPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector3 Vector { get => GetInput<Vector3>(); set => SetInput(value); }

    [InputPort(nameof(TextNode.AxisLabel), nameof(TextNode.AxisDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector3 Axis { get => GetInput<Vector3>(); set => SetInput(value); }

    [InputPort(nameof(TextNode.Angle), nameof(TextNode.AngleDescription), typeof(TextNode))]
    [NumberPortControl(Min = -36000, Max = 36000, Default = 0f, Unit = "°")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Angle { get => GetInput<float>(); set => SetInput(value); }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector3 Result { get => GetOutput<Vector3>(); set => SetOutput(value); }

    protected override Task Calculate()
    {
        var axis = Axis.LengthSquared() < 1e-8f ? Vector3.UnitZ : Vector3.Normalize(Axis);
        var q = Quaternion.CreateFromAxisAngle(axis, Angle * (MathF.PI / 180f));
        Result = Vector3.Transform(Vector, q);
        return Task.CompletedTask;
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.Vector3LerpNode), nameof(TextNode.Vector3LerpNodeDescription), typeof(TextNode))]
public class Vector3LerpNode : NodeLogic
{
    [InputPort(nameof(TextNode.VectorAPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector3 A { get => GetInput<Vector3>(); set => SetInput(value); }

    [InputPort(nameof(TextNode.VectorBPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector3 B { get => GetInput<Vector3>(); set => SetInput(value); }

    [InputPort(nameof(TextNode.InterpolationFactor), nameof(TextNode.InterpolationFactorDescription), typeof(TextNode))]
    [NumberPortControl(Min = -10, Max = 10, Default = 0.5f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float T { get => GetInput<float>(); set => SetInput(value); }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public Vector3 Result { get => GetOutput<Vector3>(); set => SetOutput(value); }

    protected override Task Calculate()
    {
        Result = Vector3.Lerp(A, B, T);
        return Task.CompletedTask;
    }
}

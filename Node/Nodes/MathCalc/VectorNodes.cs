using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Reflection.Emit;
using System.Windows.Media;
using Node.Editor.Attributes;
using Node.Graph;
using Node.Graph.Attributes;
using Node.Graph.Port;
using Node.Localize;
using Node.ValueTypes;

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

[Node(typeof(MathVectorCategory), nameof(TextNode.CombineVector2Node), nameof(TextNode.CombineVector2NodeDescription),
    typeof(TextNode))]
public class CombineVector2Node : NodeLogic
{
    [InputPort(nameof(TextNode.XValue), nameof(TextNode.XValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float X
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.YValue), nameof(TextNode.YValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Y
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.VectorPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue Vector
    {
        get => GetOutput<VectorValue>() ?? VectorValueMath.Zero(2);
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Vector = new VectorValue([X, Y], ["X", "Y"], VectorContext.Generic.WithComponentCount(2));
        return Task.CompletedTask;
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.SeparateVector2Node), nameof(TextNode.SeparateVector2NodeDescription),
    typeof(TextNode))]
public class SeparateVector2Node : NodeLogic
{
    [InputPort(nameof(TextNode.VectorPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue Vector
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(2);
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.XValue), nameof(TextNode.XValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float X
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.YValue), nameof(TextNode.YValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Y
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        X = (float)Vector[0];
        Y = (float)Vector[1];
        return Task.CompletedTask;
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.CombineVector3Node), nameof(TextNode.CombineVector3NodeDescription),
    typeof(TextNode))]
public class CombineVector3Node : NodeLogic
{
    [InputPort(nameof(TextNode.XValue), nameof(TextNode.XValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float X
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.YValue), nameof(TextNode.YValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Y
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ZValue), nameof(TextNode.ZValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Z
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.VectorPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue Vector
    {
        get => GetOutput<VectorValue>() ?? VectorValueMath.Zero(3);
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Vector = new VectorValue([X, Y, Z], ["X", "Y", "Z"], VectorContext.Generic.WithComponentCount(3));
        return Task.CompletedTask;
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.SeparateVector3Node), nameof(TextNode.SeparateVector3NodeDescription),
    typeof(TextNode))]
public class SeparateVector3Node : NodeLogic
{
    [InputPort(nameof(TextNode.VectorPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue Vector
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(3);
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.XValue), nameof(TextNode.XValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float X
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.YValue), nameof(TextNode.YValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Y
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.ZValue), nameof(TextNode.ZValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Z
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        X = (float)Vector[0];
        Y = (float)Vector[1];
        Z = (float)Vector[2];
        return Task.CompletedTask;
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.Vector2MathNode), nameof(TextNode.Vector2MathNodeDescription),
    typeof(TextNode))]
public class Vector2MathNode : NodeLogic
{
    [InputPort(nameof(TextNode.OperationLabel), nameof(TextNode.OperationDescription), typeof(TextNode))]
    [EnumPortControl(Default = 0, IsEditable = false, Items = typeof(Vector2MathOp))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Operation
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.VectorAPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue A
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(2);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.VectorBPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue B
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(2);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ScaleLabel), nameof(TextNode.ScaleDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000, Default = 1f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Scale
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue Result
    {
        get => GetOutput<VectorValue>() ?? VectorValueMath.Zero(2);
        set => SetOutput(value);
    }


    protected override Task Calculate()
    {
        Result = (Vector2MathOp)Operation switch
        {
            Vector2MathOp.Add => VectorValueMath.Add(A, B),
            Vector2MathOp.Subtract => VectorValueMath.Subtract(A, B),
            Vector2MathOp.Multiply => VectorValueMath.Multiply(A, B),
            Vector2MathOp.Divide => VectorValueMath.Divide(A, B),
            Vector2MathOp.Scale => VectorValueMath.Scale(A, Scale),
            Vector2MathOp.Min => VectorValueMath.Min(A, B),
            Vector2MathOp.Max => VectorValueMath.Max(A, B),
            Vector2MathOp.Floor => VectorValueMath.Floor(A),
            Vector2MathOp.Ceil => VectorValueMath.Ceiling(A),
            Vector2MathOp.Fraction => VectorValueMath.Fraction(A),
            Vector2MathOp.Modulo => VectorValueMath.Modulo(A, B),
            Vector2MathOp.Snap => VectorValueMath.Snap(A, B),
            Vector2MathOp.Abs => VectorValueMath.Abs(A),
            Vector2MathOp.Reflect => VectorValueMath.Reflect(A, B),
            Vector2MathOp.Project => VectorValueMath.Project(A, B),
            _ => VectorValueMath.Add(A, B)
        };
        return Task.CompletedTask;
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.Vector2LengthNode), nameof(TextNode.Vector2LengthNodeDescription),
    typeof(TextNode))]
public class Vector2LengthNode : NodeLogic
{
    [InputPort(nameof(TextNode.VectorAPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue A
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(2);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.VectorBPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue B
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(2);
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Length), nameof(TextNode.LengthDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Length
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.DistanceLabel), nameof(TextNode.DistanceDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Distance
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.DistanceSqLabel), nameof(TextNode.DistanceSqDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float DistanceSquared
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Length = (float)VectorValueMath.Length(A);
        Distance = (float)VectorValueMath.Distance(A, B);
        DistanceSquared = (float)VectorValueMath.DistanceSquared(A, B);
        return Task.CompletedTask;
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.Vector2NormalizeNode),
    nameof(TextNode.Vector2NormalizeNodeDescription), typeof(TextNode))]
public class Vector2NormalizeNode : NodeLogic
{
    [InputPort(nameof(TextNode.VectorPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue Vector
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(2);
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue Normalized
    {
        get => GetOutput<VectorValue>() ?? VectorValueMath.Zero(2);
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.Length), nameof(TextNode.LengthDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Length
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Length = (float)VectorValueMath.Length(Vector);
        Normalized = VectorValueMath.Normalize(Vector);
        return Task.CompletedTask;
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.Vector2DotCrossNode), nameof(TextNode.Vector2DotCrossNodeDescription),
    typeof(TextNode))]
public class Vector2DotCrossNode : NodeLogic
{
    [InputPort(nameof(TextNode.VectorAPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue A
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(2);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.VectorBPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue B
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(2);
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.DotLabel), nameof(TextNode.DotDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Dot
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.CrossLabel), nameof(TextNode.CrossDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Cross
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.Angle), nameof(TextNode.AngleDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float AngleDegrees
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var a = VectorValueMath.Resize(A, 2, 0d);
        var b = VectorValueMath.Resize(B, 2, 0d);
        Dot = (float)(a[0] * b[0] + a[1] * b[1]);
        Cross = (float)VectorValueMath.Cross2D(a, b);
        AngleDegrees = (float)(Math.Atan2(Cross, Dot) * (180d / Math.PI));
        return Task.CompletedTask;
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.Vector2RotateNode), nameof(TextNode.Vector2RotateNodeDescription),
    typeof(TextNode))]
public class Vector2RotateNode : NodeLogic
{
    [InputPort(nameof(TextNode.VectorPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue Vector
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(2);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.CenterVectorLabel), nameof(TextNode.CenterVectorDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue Center
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(2);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Angle), nameof(TextNode.AngleDescription), typeof(TextNode))]
    [NumberPortControl(Min = -36000, Max = 36000, Default = 0f, Unit = "°")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Angle
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue Result
    {
        get => GetOutput<VectorValue>() ?? VectorValueMath.Zero(2);
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Result = VectorValueMath.Rotate2D(Vector, Center, Angle);
        return Task.CompletedTask;
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.Vector2LerpNode), nameof(TextNode.Vector2LerpNodeDescription),
    typeof(TextNode))]
public class Vector2LerpNode : NodeLogic
{
    [InputPort(nameof(TextNode.VectorAPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue A
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(2);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.VectorBPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue B
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(2);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.InterpolationFactor), nameof(TextNode.InterpolationFactorDescription), typeof(TextNode))]
    [NumberPortControl(Min = -10, Max = 10, Default = 0.5f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float T
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue Result
    {
        get => GetOutput<VectorValue>() ?? VectorValueMath.Zero(2);
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Result = VectorValueMath.Lerp(A, B, T);
        return Task.CompletedTask;
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.Vector2PolarNode), nameof(TextNode.Vector2PolarNodeDescription),
    typeof(TextNode))]
public class Vector2PolarNode : NodeLogic
{
    [InputPort(nameof(TextNode.RadiusLabel), nameof(TextNode.RadiusDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000, Default = 100f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Radius
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Angle), nameof(TextNode.AngleDescription), typeof(TextNode))]
    [NumberPortControl(Min = -36000, Max = 36000, Default = 0f, Unit = "°")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Angle
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.VectorPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue Vector
    {
        get => GetOutput<VectorValue>() ?? VectorValueMath.Zero(2);
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var rad = Angle * (Math.PI / 180d);
        Vector = new VectorValue([Radius * Math.Cos(rad), Radius * Math.Sin(rad)], ["X", "Y"],
            VectorContext.Generic.WithComponentCount(2));
        return Task.CompletedTask;
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.Vector2ToPolarNode), nameof(TextNode.Vector2ToPolarNodeDescription),
    typeof(TextNode))]
public class Vector2ToPolarNode : NodeLogic
{
    [InputPort(nameof(TextNode.VectorPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue Vector
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(2);
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.RadiusLabel), nameof(TextNode.RadiusDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Radius
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.Angle), nameof(TextNode.AngleDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Angle
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var vector = VectorValueMath.Resize(Vector, Math.Max(2, Vector.Count), 0d);
        Radius = (float)Math.Sqrt(vector[0] * vector[0] + vector[1] * vector[1]);
        Angle = (float)(Math.Atan2(vector[1], vector[0]) * (180d / Math.PI));
        return Task.CompletedTask;
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.Vector2ClampNode), nameof(TextNode.Vector2ClampNodeDescription),
    typeof(TextNode))]
public class Vector2ClampNode : NodeLogic
{
    [InputPort(nameof(TextNode.VectorPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue Vector
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(2);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.MinXLabel), nameof(TextNode.MinimumDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000, Default = 0f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float MinX
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.MinYLabel), nameof(TextNode.MinimumDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000, Default = 0f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float MinY
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.MaxXLabel), nameof(TextNode.MaximumDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000, Default = 1f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float MaxX
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.MaxYLabel), nameof(TextNode.MaximumDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000, Default = 1f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float MaxY
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue Result
    {
        get => GetOutput<VectorValue>() ?? VectorValueMath.Zero(2);
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var minX = Math.Min(MinX, MaxX);
        var minY = Math.Min(MinY, MaxY);
        var maxX = Math.Max(MinX, MaxX);
        var maxY = Math.Max(MinY, MaxY);
        Result = VectorValueMath.Clamp2D(Vector, minX, minY, maxX, maxY);
        return Task.CompletedTask;
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.Vector3MathNode), nameof(TextNode.Vector3MathNodeDescription),
    typeof(TextNode))]
public class Vector3MathNode : NodeLogic
{
    [InputPort(nameof(TextNode.OperationLabel), nameof(TextNode.OperationDescription), typeof(TextNode))]
    [EnumPortControl(Default = 0, IsEditable = false, Items = typeof(Vector3MathOp))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Operation
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.VectorAPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue A
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(3);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.VectorBPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue B
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(3);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ScaleLabel), nameof(TextNode.ScaleDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000, Default = 1f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Scale
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue Result
    {
        get => GetOutput<VectorValue>() ?? VectorValueMath.Zero(3);
        set => SetOutput(value);
    }


    protected override Task Calculate()
    {
        Result = (Vector3MathOp)Operation switch
        {
            Vector3MathOp.Add => VectorValueMath.Add(A, B),
            Vector3MathOp.Subtract => VectorValueMath.Subtract(A, B),
            Vector3MathOp.Multiply => VectorValueMath.Multiply(A, B),
            Vector3MathOp.Divide => VectorValueMath.Divide(A, B),
            Vector3MathOp.Scale => VectorValueMath.Scale(A, Scale),
            Vector3MathOp.Cross => VectorValueMath.Cross(A, B),
            Vector3MathOp.Min => VectorValueMath.Min(A, B),
            Vector3MathOp.Max => VectorValueMath.Max(A, B),
            Vector3MathOp.Abs => VectorValueMath.Abs(A),
            Vector3MathOp.Reflect => VectorValueMath.Reflect(A, B),
            Vector3MathOp.Project => VectorValueMath.Project(A, B),
            _ => VectorValueMath.Add(A, B)
        };
        return Task.CompletedTask;
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.Vector3DotLengthNode),
    nameof(TextNode.Vector3DotLengthNodeDescription), typeof(TextNode))]
public class Vector3DotLengthNode : NodeLogic
{
    [InputPort(nameof(TextNode.VectorAPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue A
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(3);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.VectorBPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue B
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(3);
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.DotLabel), nameof(TextNode.DotDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Dot
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.Length), nameof(TextNode.LengthDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Length
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.DistanceLabel), nameof(TextNode.DistanceDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Distance
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Dot = (float)VectorValueMath.Dot(A, B);
        Length = (float)VectorValueMath.Length(A);
        Distance = (float)VectorValueMath.Distance(A, B);
        return Task.CompletedTask;
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.Vector3NormalizeNode),
    nameof(TextNode.Vector3NormalizeNodeDescription), typeof(TextNode))]
public class Vector3NormalizeNode : NodeLogic
{
    [InputPort(nameof(TextNode.VectorPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue Vector
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(3);
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue Normalized
    {
        get => GetOutput<VectorValue>() ?? VectorValueMath.Zero(3);
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.Length), nameof(TextNode.LengthDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Length
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Length = (float)VectorValueMath.Length(Vector);
        Normalized = VectorValueMath.Normalize(Vector);
        return Task.CompletedTask;
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.Vector3RotateNode), nameof(TextNode.Vector3RotateNodeDescription),
    typeof(TextNode))]
public class Vector3RotateNode : NodeLogic
{
    [InputPort(nameof(TextNode.VectorPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue Vector
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(3);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.AxisLabel), nameof(TextNode.AxisDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue Axis
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(3);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Angle), nameof(TextNode.AngleDescription), typeof(TextNode))]
    [NumberPortControl(Min = -36000, Max = 36000, Default = 0f, Unit = "°")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Angle
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue Result
    {
        get => GetOutput<VectorValue>() ?? VectorValueMath.Zero(3);
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Result = VectorValueMath.Rotate3D(Vector, Axis, Angle);
        return Task.CompletedTask;
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.Vector3LerpNode), nameof(TextNode.Vector3LerpNodeDescription),
    typeof(TextNode))]
public class Vector3LerpNode : NodeLogic
{
    [InputPort(nameof(TextNode.VectorAPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue A
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(3);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.VectorBPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue B
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(3);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.InterpolationFactor), nameof(TextNode.InterpolationFactorDescription), typeof(TextNode))]
    [NumberPortControl(Min = -10, Max = 10, Default = 0.5f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float T
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue Result
    {
        get => GetOutput<VectorValue>() ?? VectorValueMath.Zero(3);
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Result = VectorValueMath.Lerp(A, B, T);
        return Task.CompletedTask;
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.VectorResizeNode), nameof(TextNode.VectorResizeNodeDescription),
    typeof(TextNode))]
public class VectorResizeNode : NodeLogic
{
    [InputPort(nameof(TextNode.VectorPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue Vector
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(3);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.VectorComponentCountLabel), nameof(TextNode.VectorComponentCountDescription),
        typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = VectorComposeNode.MaxComponentCount, Digits = 0, Default = 3)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int ComponentCount
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.VectorFillValueLabel), nameof(TextNode.VectorFillValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000, Default = 0f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float FillValue
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue Result
    {
        get => GetOutput<VectorValue>() ?? VectorValueMath.Zero(3);
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Result = VectorValueMath.Resize(Vector, Math.Clamp(ComponentCount, 1, VectorComposeNode.MaxComponentCount),
            FillValue);
        return Task.CompletedTask;
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.VectorSeparateNode), nameof(TextNode.VectorSeparateNodeDescription),
    typeof(TextNode))]
public class VectorSeparateNode : NodeLogic, IPortDefinitionNode
{
    private PortDefinition[] _componentPorts = CreateDefaultComponents();

    public VectorSeparateNode()
    {
        Initialize(_componentPorts);
    }

    [InputPort(nameof(TextNode.VectorPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue Vector
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(3);
        set => SetInput(value);
    }

    public bool DynamicPortsAreOutputs => true;

    public DynamicPortKind DynamicPortKind => DynamicPortKind.VectorComponents;

    public PortDefinition[] GetPortDefinitions() => _componentPorts;

    public bool IsValidPortSet(PortDefinition[] definitions)
    {
        return definitions.Length is >= 1 and <= VectorComposeNode.MaxComponentCount &&
               definitions.All(definition =>
                   definition.ValueType == typeof(float) &&
                   !string.IsNullOrWhiteSpace(definition.Name) &&
                   ((definition.Name.StartsWith("Component_", StringComparison.Ordinal) &&
                     definition.Name.Length > "Component_".Length) ||
                    (definition.Name.StartsWith("Components.Component_", StringComparison.Ordinal) &&
                     definition.Name.Length > "Components.Component_".Length)) &&
                   !string.IsNullOrWhiteSpace(definition.Label)) &&
               definitions.Select(definition => definition.Name).Distinct(StringComparer.Ordinal).Count() ==
               definitions.Length &&
               definitions.Select(definition => definition.Label).Distinct(StringComparer.Ordinal).Count() ==
               definitions.Length;
    }

    public void Initialize(PortDefinition[] definitions)
    {
        if (!IsValidPortSet(definitions))
            throw new ArgumentException("The vector must contain between one and 64 uniquely named components.",
                nameof(definitions));

        foreach (var definition in _componentPorts)
            Outputs.Remove(definition.Name);

        _componentPorts = definitions.ToArray();
        foreach (var definition in _componentPorts)
            Outputs.Add(definition.Name, new OutputPort(this, typeof(float)));
    }

    public void NotifyPortDefinitionsChanged()
    {
    }

    protected override Task Calculate()
    {
        var vector = Vector;
        for (var i = 0; i < _componentPorts.Length; i++)
            Outputs[_componentPorts[i].Name].SetValue(i < vector.Count ? (float)vector[i] : 0f);
        return Task.CompletedTask;
    }

    private static PortDefinition[] CreateDefaultComponents()
    {
        return
        [
            CreateComponent("Component_X", "X"),
            CreateComponent("Component_Y", "Y"),
            CreateComponent("Component_Z", "Z")
        ];
    }

    private static PortDefinition CreateComponent(string name, string label)
    {
        return new PortDefinition(name, typeof(float), label, "", 0f, true);
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.VectorComposeNode), nameof(TextNode.VectorComposeNodeDescription),
    typeof(TextNode))]
public class VectorComposeNode : NodeLogic, IPortDefinitionNode
{
    public const int MaxComponentCount = 64;

    private PortDefinition[] _componentPorts = CreateDefaultComponents(VectorContextKind.Generic);
    private InputsContainer _components = VectorComponentContainerFactory.Create(
        CreateDefaultComponents(VectorContextKind.Generic));

    public VectorComposeNode()
    {
        UpdateVectorContext(VectorContextKind.Generic);
    }

    [InputPort(nameof(TextNode.VectorContextLabel), nameof(TextNode.VectorContextDescription), typeof(TextNode))]
    [EnumPortControl(Default = 0, IsEditable = false, Items = typeof(VectorContextKind))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int ContextKind
    {
        get
        {
            var value = GetInput<int>();
            return Enum.IsDefined(typeof(VectorContextKind), value)
                ? value
                : (int)VectorContextKind.Generic;
        }
        set
        {
            var kind = Enum.IsDefined(typeof(VectorContextKind), value)
                ? value
                : (int)VectorContextKind.Generic;
            SetInput(kind);
        }
    }

    [InputPort(nameof(TextNode.VectorComponentsTitle), nameof(TextNode.VectorComponentDescription), typeof(TextNode),
        true)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public InputsContainer Components
    {
        get => _components;
        set
        {
            _components = value;
            SetDynamicContainer(value);
        }
    }

    [OutputPort(nameof(TextNode.VectorPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    public VectorValue Vector
    {
        get => GetOutput<VectorValue>() ?? new VectorValue([0d]);
        set => SetOutput(value);
    }

    public bool DynamicPortsAreOutputs => false;

    public DynamicPortKind DynamicPortKind => DynamicPortKind.VectorComponents;

    public PortDefinition[] GetPortDefinitions() => _componentPorts;

    public bool IsValidPortSet(PortDefinition[] definitions)
    {
        return definitions.Length is >= 1 and <= MaxComponentCount &&
               definitions.All(definition =>
                   definition.ValueType == typeof(float) &&
                   !string.IsNullOrWhiteSpace(definition.Name) &&
                   definition.Name.StartsWith(nameof(Components) + ".", StringComparison.Ordinal) &&
                   !string.IsNullOrWhiteSpace(definition.Name[(nameof(Components).Length + 1)..]) &&
                   !definition.Name[(nameof(Components).Length + 1)..].Contains('.') &&
                   !string.IsNullOrWhiteSpace(definition.Label)) &&
               definitions.Select(definition => definition.Name).Distinct(StringComparer.Ordinal).Count() ==
               definitions.Length &&
               definitions.Select(definition => definition.Label).Distinct(StringComparer.Ordinal).Count() ==
               definitions.Length;
    }

    public void Initialize(PortDefinition[] definitions)
    {
        var normalizedDefinitions = definitions
            .Select(definition => definition with { Name = NormalizePortName(definition.Name) })
            .ToArray();
        if (!IsValidPortSet(normalizedDefinitions))
            throw new ArgumentException("The vector must contain between one and 64 uniquely named numeric components.",
                nameof(definitions));

        _componentPorts = normalizedDefinitions;
        _components = VectorComponentContainerFactory.Create(normalizedDefinitions);
        SwapDynamicContainer(nameof(Components), _components);
    }

    internal static string NormalizePortName(string name)
    {
        const string prefix = nameof(Components) + ".";
        return !string.IsNullOrWhiteSpace(name) &&
               !name.StartsWith(prefix, StringComparison.Ordinal) &&
               name.StartsWith("Component_", StringComparison.Ordinal)
            ? prefix + name
            : name;
    }

    public void NotifyPortDefinitionsChanged()
    {
        var kind = GetContextKind();
        if (kind == VectorContextKind.Custom || HasDefaultComponents(kind)) return;

        SetInput((int)VectorContextKind.Custom, nameof(ContextKind));
        UpdateVectorContext(VectorContextKind.Custom);
    }

    protected internal override void OnInputValueChanged(string portName, object? value)
    {
        base.OnInputValueChanged(portName, value);
        if (portName == nameof(ContextKind))
            ApplyContext(GetContextKind(value));
    }

    protected override Task Calculate()
    {
        var components = _componentPorts
            .Select(definition => (double)GetInput<float>(definition.Name))
            .ToArray();
        var names = _componentPorts
            .Select(definition => definition.Label)
            .ToArray();
        var kind = (VectorContextKind)ContextKind;
        Vector = new VectorValue(components, names, CreateContext(kind));
        return Task.CompletedTask;
    }

    private void ApplyContext(VectorContextKind kind)
    {
        UpdateVectorContext(kind);
        if (kind == VectorContextKind.Custom || HasDefaultComponents(kind)) return;

        var definitions = CreateDefaultComponents(kind);
        _componentPorts = definitions;
        _components = VectorComponentContainerFactory.Create(definitions);
        SetDynamicContainer(_components, nameof(Components));
    }

    private VectorContextKind GetContextKind()
    {
        return GetContextKind(GetInput<int>(nameof(ContextKind)));
    }

    private static VectorContextKind GetContextKind(object? value)
    {
        var kind = value is int integer && Enum.IsDefined(typeof(VectorContextKind), integer)
            ? (VectorContextKind)integer
            : VectorContextKind.Generic;
        return kind;
    }

    private bool HasDefaultComponents(VectorContextKind kind)
    {
        if (kind == VectorContextKind.Custom) return false;
        var defaults = CreateDefaultComponents(kind);
        return _componentPorts.Length == defaults.Length &&
               _componentPorts.Zip(defaults).All(pair =>
                   pair.First.Name == pair.Second.Name && pair.First.Label == pair.Second.Label);
    }

    private void UpdateVectorContext(VectorContextKind kind)
    {
        Outputs[nameof(Vector)].SetContext(VectorValuePortAdapter.Encode(CreateContext(kind)));
    }

    private static VectorContext CreateContext(VectorContextKind kind)
    {
        return kind switch
        {
            VectorContextKind.Angle => new VectorContext(VectorContextKind.Angle, "plane-angle", unit: "rad"),
            VectorContextKind.Color => VectorContext.ColorSpace("sRGB", encoding: "sRGB", whitePoint: "D65"),
            VectorContextKind.Position => new VectorContext(VectorContextKind.Position, "position",
                unit: "px", coordinateSystem: "plane"),
            VectorContextKind.Offset => new VectorContext(VectorContextKind.Offset, "offset",
                unit: "px", coordinateSystem: "plane"),
            VectorContextKind.Custom => VectorContext.Custom("custom"),
            _ => VectorContext.Generic
        };
    }

    private static PortDefinition[] CreateDefaultComponents(VectorContextKind kind)
    {
        return kind switch
        {
            VectorContextKind.Angle =>
            [
                CreateComponent(nameof(Components) + ".Component_Angle", "Angle")
            ],
            VectorContextKind.Color =>
            [
                CreateComponent(nameof(Components) + ".Component_R", "R"),
                CreateComponent(nameof(Components) + ".Component_G", "G"),
                CreateComponent(nameof(Components) + ".Component_B", "B")
            ],
            VectorContextKind.Position or VectorContextKind.Offset =>
            [
                CreateComponent(nameof(Components) + ".Component_X", "X"),
                CreateComponent(nameof(Components) + ".Component_Y", "Y")
            ],
            _ =>
            [
                CreateComponent(nameof(Components) + ".Component_X", "X"),
                CreateComponent(nameof(Components) + ".Component_Y", "Y"),
                CreateComponent(nameof(Components) + ".Component_Z", "Z")
            ]
        };
    }

    private static PortDefinition CreateComponent(string name, string label)
    {
        return new PortDefinition(name, typeof(float), label, "", 0f, true);
    }

    private static class VectorComponentContainerFactory
    {
        private static readonly Lock Sync = new();
        private static readonly Dictionary<string, Type> Types = new();
        private static readonly ModuleBuilder Module = AssemblyBuilder
            .DefineDynamicAssembly(new AssemblyName("Node.VectorComponentContainers"), AssemblyBuilderAccess.Run)
            .DefineDynamicModule("Node.VectorComponentContainers");

        public static InputsContainer Create(PortDefinition[] definitions)
        {
            var names = definitions.Select(definition =>
            {
                const string prefix = nameof(Components) + ".";
                if (!definition.Name.StartsWith(prefix, StringComparison.Ordinal))
                    throw new ArgumentException("A vector component name must include its container prefix.",
                        nameof(definitions));
                return definition.Name[prefix.Length..];
            }).ToArray();

            var key = string.Join("\0", names);
            Type type;
            lock (Sync)
            {
                if (!Types.TryGetValue(key, out type!))
                {
                    type = CreateType(names);
                    Types.Add(key, type);
                }
            }

            var container = (InputsContainer)Activator.CreateInstance(type)!;
            foreach (var definition in definitions)
                if (definition.DefaultValue != null)
                    type.GetProperty(definition.Name[(nameof(Components).Length + 1)..])!
                        .SetValue(container, Convert.ToSingle(definition.DefaultValue));
            return container;
        }

        private static Type CreateType(string[] names)
        {
            var builder = Module.DefineType(
                $"VectorComponents_{Types.Count}",
                TypeAttributes.Public | TypeAttributes.Sealed,
                typeof(InputsContainer));

            var inputAttributeConstructor = typeof(InputPortAttribute).GetConstructor(
                [typeof(string), typeof(string), typeof(Type), typeof(bool)])!;
            var setMethod = typeof(InputsContainer)
                .GetMethod(nameof(InputsContainer.Set), BindingFlags.NonPublic | BindingFlags.Instance)!
                .MakeGenericMethod(typeof(float));

            for (var i = 0; i < names.Length; i++)
            {
                var field = builder.DefineField($"_component{i}", typeof(float), FieldAttributes.Private);
                var getter = builder.DefineMethod($"get_Component{i}",
                    MethodAttributes.Public | MethodAttributes.SpecialName | MethodAttributes.HideBySig,
                    typeof(float), Type.EmptyTypes);
                var getterIl = getter.GetILGenerator();
                getterIl.Emit(OpCodes.Ldarg_0);
                getterIl.Emit(OpCodes.Ldfld, field);
                getterIl.Emit(OpCodes.Ret);

                var setter = builder.DefineMethod($"set_Component{i}",
                    MethodAttributes.Public | MethodAttributes.SpecialName | MethodAttributes.HideBySig,
                    typeof(void), [typeof(float)]);
                var setterIl = setter.GetILGenerator();
                setterIl.Emit(OpCodes.Ldarg_0);
                setterIl.Emit(OpCodes.Ldarg_0);
                setterIl.Emit(OpCodes.Ldflda, field);
                setterIl.Emit(OpCodes.Ldarg_1);
                setterIl.Emit(OpCodes.Ldstr, names[i]);
                setterIl.Emit(OpCodes.Call, setMethod);
                setterIl.Emit(OpCodes.Ret);

                var property = builder.DefineProperty(names[i], PropertyAttributes.None, typeof(float), null);
                property.SetGetMethod(getter);
                property.SetSetMethod(setter);
                property.SetCustomAttribute(new CustomAttributeBuilder(
                    inputAttributeConstructor, ["", "", null!, false]));
            }

            var baseConstructor = typeof(InputsContainer).GetConstructor(
                BindingFlags.NonPublic | BindingFlags.Instance, null, Type.EmptyTypes, null)!;
            var constructor = builder.DefineConstructor(
                MethodAttributes.Public | MethodAttributes.HideBySig |
                MethodAttributes.SpecialName | MethodAttributes.RTSpecialName,
                CallingConventions.Standard, Type.EmptyTypes);
            var il = constructor.GetILGenerator();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, baseConstructor);
            il.Emit(OpCodes.Ret);

            return builder.CreateType()!;
        }
    }

}
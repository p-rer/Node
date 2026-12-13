using System.ComponentModel.DataAnnotations;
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
    [VectorPortContext(VectorContextKind.Generic, "generic", ComponentCount = 2)]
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
    [VectorPortContext(VectorContextKind.Generic, "generic", ComponentCount = 2)]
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
    [VectorPortContext(VectorContextKind.Generic, "generic", ComponentCount = 3)]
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
    [VectorPortContext(VectorContextKind.Generic, "generic", ComponentCount = 3)]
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
    [VectorPortContext(VectorContextKind.Generic, "generic", ComponentCount = 2)]
    public VectorValue A
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(2);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.VectorBPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic", ComponentCount = 2)]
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
    [VectorPortContext(VectorContextKind.Generic, "generic", ComponentCount = 2)]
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
    [VectorPortContext(VectorContextKind.Generic, "generic", ComponentCount = 2)]
    public VectorValue A
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(2);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.VectorBPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic", ComponentCount = 2)]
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
    [VectorPortContext(VectorContextKind.Generic, "generic", ComponentCount = 2)]
    public VectorValue Vector
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(2);
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic", ComponentCount = 2)]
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
    [VectorPortContext(VectorContextKind.Generic, "generic", ComponentCount = 2)]
    public VectorValue A
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(2);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.VectorBPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic", ComponentCount = 2)]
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
        Dot = (float)VectorValueMath.Dot(A, B);
        Cross = (float)(A[0] * B[1] - A[1] * B[0]);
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
    [VectorPortContext(VectorContextKind.Generic, "generic", ComponentCount = 2)]
    public VectorValue Vector
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(2);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.CenterVectorLabel), nameof(TextNode.CenterVectorDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic", ComponentCount = 2)]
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
    [VectorPortContext(VectorContextKind.Generic, "generic", ComponentCount = 2)]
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
    [VectorPortContext(VectorContextKind.Generic, "generic", ComponentCount = 2)]
    public VectorValue A
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(2);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.VectorBPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic", ComponentCount = 2)]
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
    [VectorPortContext(VectorContextKind.Generic, "generic", ComponentCount = 2)]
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
    [VectorPortContext(VectorContextKind.Generic, "generic", ComponentCount = 2)]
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
    [VectorPortContext(VectorContextKind.Generic, "generic", ComponentCount = 2)]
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
        Radius = (float)VectorValueMath.Length(Vector);
        Angle = (float)(Math.Atan2(Vector[1], Vector[0]) * (180d / Math.PI));
        return Task.CompletedTask;
    }
}

[Node(typeof(MathVectorCategory), nameof(TextNode.Vector2ClampNode), nameof(TextNode.Vector2ClampNodeDescription),
    typeof(TextNode))]
public class Vector2ClampNode : NodeLogic
{
    [InputPort(nameof(TextNode.VectorPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic", ComponentCount = 2)]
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
    [VectorPortContext(VectorContextKind.Generic, "generic", ComponentCount = 2)]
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
    [VectorPortContext(VectorContextKind.Generic, "generic", ComponentCount = 3)]
    public VectorValue A
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(3);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.VectorBPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic", ComponentCount = 3)]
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
    [VectorPortContext(VectorContextKind.Generic, "generic", ComponentCount = 3)]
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
    [VectorPortContext(VectorContextKind.Generic, "generic", ComponentCount = 3)]
    public VectorValue A
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(3);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.VectorBPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic", ComponentCount = 3)]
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
    [VectorPortContext(VectorContextKind.Generic, "generic", ComponentCount = 3)]
    public VectorValue Vector
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(3);
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic", ComponentCount = 3)]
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
    [VectorPortContext(VectorContextKind.Generic, "generic", ComponentCount = 3)]
    public VectorValue Vector
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(3);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.AxisLabel), nameof(TextNode.AxisDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic", ComponentCount = 3)]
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
    [VectorPortContext(VectorContextKind.Generic, "generic", ComponentCount = 3)]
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
    [VectorPortContext(VectorContextKind.Generic, "generic", ComponentCount = 3)]
    public VectorValue A
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(3);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.VectorBPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic", ComponentCount = 3)]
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
    [VectorPortContext(VectorContextKind.Generic, "generic", ComponentCount = 3)]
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

[Node(typeof(MathVectorCategory), nameof(TextNode.VectorComposeNode), nameof(TextNode.VectorComposeNodeDescription),
    typeof(TextNode))]
public class VectorComposeNode : NodeLogic, IPortDefinitionNode
{
    public const int MaxComponentCount = 64;

    private PortDefinition[] _componentPorts = CreateDefaultComponents(VectorContextKind.Generic);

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
                   definition.Name.StartsWith("Components.", StringComparison.Ordinal) &&
                   !string.IsNullOrWhiteSpace(definition.Name["Components.".Length..]) &&
                   !definition.Name["Components.".Length..].Contains('.') &&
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
            throw new ArgumentException(
                "The vector must contain between one and 64 uniquely named numeric components.",
                nameof(definitions));

        var contextPort = Inputs[nameof(ContextKind)];
        var previousPorts = _componentPorts
            .Where(definition => Inputs.ContainsKey(definition.Name))
            .ToDictionary(definition => definition.Name, definition => Inputs[definition.Name]);

        Inputs.Clear();
        Inputs.Add(nameof(ContextKind), contextPort);

        foreach (var definition in normalizedDefinitions)
        {
            if (!previousPorts.TryGetValue(definition.Name, out var port))
            {
                port = new InputPort(this, typeof(float));
                if (definition.DefaultValue != null)
                    port.SetValue(Convert.ToSingle(definition.DefaultValue));
            }

            Inputs.Add(definition.Name, port);
        }

        _componentPorts = normalizedDefinitions;
        InvalidateForce();
    }

    internal static string NormalizePortName(string name)
    {
        const string prefix = "Components.";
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

        SetInput((int)VectorContextKind.Custom);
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
        Vector = new VectorValue(components, names, CreateContext((VectorContextKind)ContextKind));
        return Task.CompletedTask;
    }

    private void ApplyContext(VectorContextKind kind)
    {
        UpdateVectorContext(kind);
        if (kind == VectorContextKind.Custom || HasDefaultComponents(kind)) return;

        var definitions = CreateDefaultComponents(kind);
        _componentPorts = definitions;

        // NodeGraph.SetInputValue detects the changed definitions and performs the
        // graph-owned replacement, preserving values and connections for retained ports.
        if (OwnerGraph == null)
            Initialize(definitions);
    }

    private static VectorContextKind GetContextKind(object? value)
    {
        return value is int integer && Enum.IsDefined(typeof(VectorContextKind), integer)
            ? (VectorContextKind)integer
            : VectorContextKind.Generic;
    }

    private VectorContextKind GetContextKind()
    {
        return GetContextKind(GetInput<int>());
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
                CreateComponent("Components.Component_Angle", "Angle")
            ],
            VectorContextKind.Color =>
            [
                CreateComponent("Components.Component_R", "R"),
                CreateComponent("Components.Component_G", "G"),
                CreateComponent("Components.Component_B", "B")
            ],
            VectorContextKind.Position or VectorContextKind.Offset =>
            [
                CreateComponent("Components.Component_X", "X"),
                CreateComponent("Components.Component_Y", "Y")
            ],
            _ =>
            [
                CreateComponent("Components.Component_X", "X"),
                CreateComponent("Components.Component_Y", "Y"),
                CreateComponent("Components.Component_Z", "Z")
            ]
        };
    }

    private static PortDefinition CreateComponent(string name, string label)
    {
        return new PortDefinition(name, typeof(float), label, "", 0f, true);
    }
}

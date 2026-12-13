using Node.Editor.Attributes;
using Node.Graph;
using Node.Graph.Attributes;
using Node.Localize;
using Vortice.Mathematics;

namespace Node.Nodes.Value;

public sealed class VectorCategory : INodeCategory
{
    public string Category => "NodeEffectKey_ValueCategoryName/NodeEffectKey_VectorCategoryName";
    public string Color => nameof(Colors.DarkOrange);
}

public abstract class Vector2BinaryNode : NodeLogic
{
    [InputPort(nameof(TextVector.VectorA), nameof(TextVector.VectorADescription), typeof(TextVector))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Vector2 A { get => GetInput<Vector2>(); set => SetInput(value); }

    [InputPort(nameof(TextVector.VectorB), nameof(TextVector.VectorBDescription), typeof(TextVector))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Vector2 B { get => GetInput<Vector2>(); set => SetInput(value); }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Vector2 Result { get => GetOutput<Vector2>(); set => SetOutput(value); }

    protected abstract Vector2 Apply(Vector2 a, Vector2 b);

    protected override Task Calculate()
    {
        Result = Apply(A, B);
        return Task.CompletedTask;
    }
}

public abstract class Vector2ScalarNode : NodeLogic
{
    [InputPort(nameof(TextVector.Vector), nameof(TextVector.VectorDescription), typeof(TextVector))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Vector2 Vector { get => GetInput<Vector2>(); set => SetInput(value); }

    [InputPort(nameof(TextVector.Scalar), nameof(TextVector.ScalarDescription), typeof(TextVector))]
    [NumberPortControl(Min = -1000000, Max = 1000000, Default = 1f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Scalar { get => GetInput<float>(); set => SetInput(value); }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Vector2 Result { get => GetOutput<Vector2>(); set => SetOutput(value); }

    protected abstract Vector2 Apply(Vector2 vector, float scalar);

    protected override Task Calculate()
    {
        Result = Apply(Vector, Scalar);
        return Task.CompletedTask;
    }
}

public abstract class Vector2UnaryNode : NodeLogic
{
    [InputPort(nameof(TextVector.Vector), nameof(TextVector.VectorDescription), typeof(TextVector))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Vector2 Vector { get => GetInput<Vector2>(); set => SetInput(value); }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Vector2 Result { get => GetOutput<Vector2>(); set => SetOutput(value); }

    protected abstract Vector2 Apply(Vector2 vector);

    protected override Task Calculate()
    {
        Result = Apply(Vector);
        return Task.CompletedTask;
    }
}

public abstract class Vector2MeasureNode : NodeLogic
{
    [InputPort(nameof(TextVector.Vector), nameof(TextVector.VectorDescription), typeof(TextVector))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Vector2 Vector { get => GetInput<Vector2>(); set => SetInput(value); }

    [OutputPort(nameof(TextVector.ScalarResult), nameof(TextVector.ScalarResultDescription), typeof(TextVector))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Result { get => GetOutput<float>(); set => SetOutput(value); }

    protected abstract float Apply(Vector2 vector);

    protected override Task Calculate()
    {
        Result = Apply(Vector);
        return Task.CompletedTask;
    }
}

public abstract class Vector2PairMeasureNode : NodeLogic
{
    [InputPort(nameof(TextVector.VectorA), nameof(TextVector.VectorADescription), typeof(TextVector))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Vector2 A { get => GetInput<Vector2>(); set => SetInput(value); }

    [InputPort(nameof(TextVector.VectorB), nameof(TextVector.VectorBDescription), typeof(TextVector))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Vector2 B { get => GetInput<Vector2>(); set => SetInput(value); }

    [OutputPort(nameof(TextVector.ScalarResult), nameof(TextVector.ScalarResultDescription), typeof(TextVector))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Result { get => GetOutput<float>(); set => SetOutput(value); }

    protected abstract float Apply(Vector2 a, Vector2 b);

    protected override Task Calculate()
    {
        Result = Apply(A, B);
        return Task.CompletedTask;
    }
}

public abstract class Vector2LerpBase : NodeLogic
{
    [InputPort(nameof(TextVector.VectorA), nameof(TextVector.VectorADescription), typeof(TextVector))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Vector2 A { get => GetInput<Vector2>(); set => SetInput(value); }

    [InputPort(nameof(TextVector.VectorB), nameof(TextVector.VectorBDescription), typeof(TextVector))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Vector2 B { get => GetInput<Vector2>(); set => SetInput(value); }

    [InputPort(nameof(TextVector.InterpolationFactor), nameof(TextVector.InterpolationFactorDescription), typeof(TextVector))]
    [NumberPortControl(Min = -1000000, Max = 1000000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float T { get => GetInput<float>(); set => SetInput(value); }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Vector2 Result { get => GetOutput<Vector2>(); set => SetOutput(value); }

    protected override Task Calculate()
    {
        Result = new Vector2(A.X + (B.X - A.X) * T, A.Y + (B.Y - A.Y) * T);
        return Task.CompletedTask;
    }
}

[Node(typeof(VectorCategory), nameof(TextVector.Vector2ComposeNode), nameof(TextVector.Vector2ComposeNodeDescription), typeof(TextVector))]
public sealed class Vector2ComposeNode : NodeLogic
{
    [InputPort(nameof(TextNode.XValue), nameof(TextNode.XValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -1000000, Max = 1000000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float X { get => GetInput<float>(); set => SetInput(value); }

    [InputPort(nameof(TextNode.YValue), nameof(TextNode.YValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -1000000, Max = 1000000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Y { get => GetInput<float>(); set => SetInput(value); }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Vector2 Result { get => GetOutput<Vector2>(); set => SetOutput(value); }

    protected override Task Calculate()
    {
        Result = new Vector2(X, Y);
        return Task.CompletedTask;
    }
}

[Node(typeof(VectorCategory), nameof(TextVector.Vector3ComposeNode), nameof(TextVector.Vector3ComposeNodeDescription), typeof(TextVector))]
public sealed class Vector3ComposeNode : NodeLogic
{
    [InputPort(nameof(TextNode.XValue), nameof(TextNode.XValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -1000000, Max = 1000000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float X { get => GetInput<float>(); set => SetInput(value); }

    [InputPort(nameof(TextNode.YValue), nameof(TextNode.YValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -1000000, Max = 1000000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Y { get => GetInput<float>(); set => SetInput(value); }

    [InputPort(nameof(TextVector.ZValue), nameof(TextVector.ZValueDescription), typeof(TextVector))]
    [NumberPortControl(Min = -1000000, Max = 1000000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Z { get => GetInput<float>(); set => SetInput(value); }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Vector3 Result { get => GetOutput<Vector3>(); set => SetOutput(value); }

    protected override Task Calculate()
    {
        Result = new Vector3(X, Y, Z);
        return Task.CompletedTask;
    }
}

[Node(typeof(VectorCategory), nameof(TextVector.Vector2ComponentsNode), nameof(TextVector.Vector2ComponentsNodeDescription), typeof(TextVector))]
public sealed class Vector2ComponentsNode : NodeLogic
{
    [InputPort(nameof(TextVector.Vector), nameof(TextVector.VectorDescription), typeof(TextVector))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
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

[Node(typeof(VectorCategory), nameof(TextVector.Vector3ComponentsNode), nameof(TextVector.Vector3ComponentsNodeDescription), typeof(TextVector))]
public sealed class Vector3ComponentsNode : NodeLogic
{
    [InputPort(nameof(TextVector.Vector), nameof(TextVector.VectorDescription), typeof(TextVector))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Vector3 Vector { get => GetInput<Vector3>(); set => SetInput(value); }

    [OutputPort(nameof(TextNode.XValue), nameof(TextNode.XValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float X { get => GetOutput<float>(); set => SetOutput(value); }

    [OutputPort(nameof(TextNode.YValue), nameof(TextNode.YValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Y { get => GetOutput<float>(); set => SetOutput(value); }

    [OutputPort(nameof(TextVector.ZValue), nameof(TextVector.ZValueDescription), typeof(TextVector))]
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

[Node(typeof(VectorCategory), nameof(TextVector.Vector2ToVector3Node), nameof(TextVector.Vector2ToVector3NodeDescription), typeof(TextVector))]
public sealed class Vector2ToVector3Node : NodeLogic
{
    [InputPort(nameof(TextVector.Vector), nameof(TextVector.VectorDescription), typeof(TextVector))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Vector2 Vector { get => GetInput<Vector2>(); set => SetInput(value); }

    [InputPort(nameof(TextVector.ZValue), nameof(TextVector.ZValueDescription), typeof(TextVector))]
    [NumberPortControl(Min = -1000000, Max = 1000000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Z { get => GetInput<float>(); set => SetInput(value); }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Vector3 Result { get => GetOutput<Vector3>(); set => SetOutput(value); }

    protected override Task Calculate()
    {
        Result = new Vector3(Vector.X, Vector.Y, Z);
        return Task.CompletedTask;
    }
}

[Node(typeof(VectorCategory), nameof(TextVector.Vector3ToVector2Node), nameof(TextVector.Vector3ToVector2NodeDescription), typeof(TextVector))]
public sealed class Vector3ToVector2Node : NodeLogic
{
    [InputPort(nameof(TextVector.Vector), nameof(TextVector.VectorDescription), typeof(TextVector))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Vector3 Vector { get => GetInput<Vector3>(); set => SetInput(value); }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Vector2 Result { get => GetOutput<Vector2>(); set => SetOutput(value); }

    protected override Task Calculate()
    {
        Result = new Vector2(Vector.X, Vector.Y);
        return Task.CompletedTask;
    }
}

[Node(typeof(VectorCategory), nameof(TextVector.Vector2AddNode), nameof(TextVector.Vector2AddNodeDescription), typeof(TextVector))]
public sealed class Vector2AddNode : Vector2BinaryNode
{
    protected override Vector2 Apply(Vector2 a, Vector2 b) => new(a.X + b.X, a.Y + b.Y);
}

[Node(typeof(VectorCategory), nameof(TextVector.Vector2SubtractNode), nameof(TextVector.Vector2SubtractNodeDescription), typeof(TextVector))]
public sealed class Vector2SubtractNode : Vector2BinaryNode
{
    protected override Vector2 Apply(Vector2 a, Vector2 b) => new(a.X - b.X, a.Y - b.Y);
}

[Node(typeof(VectorCategory), nameof(TextVector.Vector2ScaleNode), nameof(TextVector.Vector2ScaleNodeDescription), typeof(TextVector))]
public sealed class Vector2ScaleNode : Vector2ScalarNode
{
    protected override Vector2 Apply(Vector2 vector, float scalar) => new(vector.X * scalar, vector.Y * scalar);
}

[Node(typeof(VectorCategory), nameof(TextVector.Vector2DivideNode), nameof(TextVector.Vector2DivideNodeDescription), typeof(TextVector))]
public sealed class Vector2DivideNode : Vector2ScalarNode
{
    protected override Vector2 Apply(Vector2 vector, float scalar) =>
        MathF.Abs(scalar) < 0.0001f ? default : new Vector2(vector.X / scalar, vector.Y / scalar);
}

[Node(typeof(VectorCategory), nameof(TextVector.Vector2DotNode), nameof(TextVector.Vector2DotNodeDescription), typeof(TextVector))]
public sealed class Vector2DotNode : Vector2PairMeasureNode
{
    protected override float Apply(Vector2 a, Vector2 b) => a.X * b.X + a.Y * b.Y;
}


[Node(typeof(VectorCategory), nameof(TextVector.Vector2CrossNode), nameof(TextVector.Vector2CrossNodeDescription), typeof(TextVector))]
public sealed class Vector2CrossNode : Vector2PairMeasureNode
{
    protected override float Apply(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;
}

[Node(typeof(VectorCategory), nameof(TextVector.Vector2LengthNode), nameof(TextVector.Vector2LengthNodeDescription), typeof(TextVector))]
public sealed class Vector2LengthNode : Vector2MeasureNode
{
    protected override float Apply(Vector2 vector) => MathF.Sqrt(vector.X * vector.X + vector.Y * vector.Y);
}

[Node(typeof(VectorCategory), nameof(TextVector.Vector2NormalizeNode), nameof(TextVector.Vector2NormalizeNodeDescription), typeof(TextVector))]
public sealed class Vector2NormalizeNode : Vector2UnaryNode
{
    protected override Vector2 Apply(Vector2 vector)
    {
        var length = MathF.Sqrt(vector.X * vector.X + vector.Y * vector.Y);
        return length > 0f ? new Vector2(vector.X / length, vector.Y / length) : default;
    }
}

[Node(typeof(VectorCategory), nameof(TextVector.Vector2DistanceNode), nameof(TextVector.Vector2DistanceNodeDescription), typeof(TextVector))]
public sealed class Vector2DistanceNode : Vector2PairMeasureNode
{
    protected override float Apply(Vector2 a, Vector2 b)
    {
        var x = a.X - b.X;
        var y = a.Y - b.Y;
        return MathF.Sqrt(x * x + y * y);
    }
}

[Node(typeof(VectorCategory), nameof(TextVector.Vector2LerpNode), nameof(TextVector.Vector2LerpNodeDescription), typeof(TextVector))]
public sealed class Vector2LerpNode : Vector2LerpBase
{
}

public abstract class Vector3BinaryNode : NodeLogic
{
    [InputPort(nameof(TextVector.VectorA), nameof(TextVector.VectorADescription), typeof(TextVector))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Vector3 A { get => GetInput<Vector3>(); set => SetInput(value); }

    [InputPort(nameof(TextVector.VectorB), nameof(TextVector.VectorBDescription), typeof(TextVector))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Vector3 B { get => GetInput<Vector3>(); set => SetInput(value); }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Vector3 Result { get => GetOutput<Vector3>(); set => SetOutput(value); }

    protected abstract Vector3 Apply(Vector3 a, Vector3 b);

    protected override Task Calculate()
    {
        Result = Apply(A, B);
        return Task.CompletedTask;
    }
}

public abstract class Vector3ScalarNode : NodeLogic
{
    [InputPort(nameof(TextVector.Vector), nameof(TextVector.VectorDescription), typeof(TextVector))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Vector3 Vector { get => GetInput<Vector3>(); set => SetInput(value); }

    [InputPort(nameof(TextVector.Scalar), nameof(TextVector.ScalarDescription), typeof(TextVector))]
    [NumberPortControl(Min = -1000000, Max = 1000000, Default = 1f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Scalar { get => GetInput<float>(); set => SetInput(value); }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Vector3 Result { get => GetOutput<Vector3>(); set => SetOutput(value); }

    protected abstract Vector3 Apply(Vector3 vector, float scalar);

    protected override Task Calculate()
    {
        Result = Apply(Vector, Scalar);
        return Task.CompletedTask;
    }
}

public abstract class Vector3UnaryNode : NodeLogic
{
    [InputPort(nameof(TextVector.Vector), nameof(TextVector.VectorDescription), typeof(TextVector))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Vector3 Vector { get => GetInput<Vector3>(); set => SetInput(value); }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Vector3 Result { get => GetOutput<Vector3>(); set => SetOutput(value); }

    protected abstract Vector3 Apply(Vector3 vector);

    protected override Task Calculate()
    {
        Result = Apply(Vector);
        return Task.CompletedTask;
    }
}

public abstract class Vector3MeasureNode : NodeLogic
{
    [InputPort(nameof(TextVector.Vector), nameof(TextVector.VectorDescription), typeof(TextVector))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Vector3 Vector { get => GetInput<Vector3>(); set => SetInput(value); }

    [OutputPort(nameof(TextVector.ScalarResult), nameof(TextVector.ScalarResultDescription), typeof(TextVector))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Result { get => GetOutput<float>(); set => SetOutput(value); }

    protected abstract float Apply(Vector3 vector);

    protected override Task Calculate()
    {
        Result = Apply(Vector);
        return Task.CompletedTask;
    }
}

public abstract class Vector3PairMeasureNode : NodeLogic
{
    [InputPort(nameof(TextVector.VectorA), nameof(TextVector.VectorADescription), typeof(TextVector))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Vector3 A { get => GetInput<Vector3>(); set => SetInput(value); }

    [InputPort(nameof(TextVector.VectorB), nameof(TextVector.VectorBDescription), typeof(TextVector))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Vector3 B { get => GetInput<Vector3>(); set => SetInput(value); }

    [OutputPort(nameof(TextVector.ScalarResult), nameof(TextVector.ScalarResultDescription), typeof(TextVector))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Result { get => GetOutput<float>(); set => SetOutput(value); }

    protected abstract float Apply(Vector3 a, Vector3 b);

    protected override Task Calculate()
    {
        Result = Apply(A, B);
        return Task.CompletedTask;
    }
}

public abstract class Vector3LerpBase : NodeLogic
{
    [InputPort(nameof(TextVector.VectorA), nameof(TextVector.VectorADescription), typeof(TextVector))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Vector3 A { get => GetInput<Vector3>(); set => SetInput(value); }

    [InputPort(nameof(TextVector.VectorB), nameof(TextVector.VectorBDescription), typeof(TextVector))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Vector3 B { get => GetInput<Vector3>(); set => SetInput(value); }

    [InputPort(nameof(TextVector.InterpolationFactor), nameof(TextVector.InterpolationFactorDescription), typeof(TextVector))]
    [NumberPortControl(Min = -1000000, Max = 1000000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float T { get => GetInput<float>(); set => SetInput(value); }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Vector3 Result { get => GetOutput<Vector3>(); set => SetOutput(value); }

    protected override Task Calculate()
    {
        Result = new Vector3(
            A.X + (B.X - A.X) * T,
            A.Y + (B.Y - A.Y) * T,
            A.Z + (B.Z - A.Z) * T);
        return Task.CompletedTask;
    }
}

[Node(typeof(VectorCategory), nameof(TextVector.Vector3AddNode), nameof(TextVector.Vector3AddNodeDescription), typeof(TextVector))]
public sealed class Vector3AddNode : Vector3BinaryNode
{
    protected override Vector3 Apply(Vector3 a, Vector3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
}

[Node(typeof(VectorCategory), nameof(TextVector.Vector3SubtractNode), nameof(TextVector.Vector3SubtractNodeDescription), typeof(TextVector))]
public sealed class Vector3SubtractNode : Vector3BinaryNode
{
    protected override Vector3 Apply(Vector3 a, Vector3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
}

[Node(typeof(VectorCategory), nameof(TextVector.Vector3ScaleNode), nameof(TextVector.Vector3ScaleNodeDescription), typeof(TextVector))]
public sealed class Vector3ScaleNode : Vector3ScalarNode
{
    protected override Vector3 Apply(Vector3 vector, float scalar) =>
        new(vector.X * scalar, vector.Y * scalar, vector.Z * scalar);
}

[Node(typeof(VectorCategory), nameof(TextVector.Vector3DivideNode), nameof(TextVector.Vector3DivideNodeDescription), typeof(TextVector))]
public sealed class Vector3DivideNode : Vector3ScalarNode
{
    protected override Vector3 Apply(Vector3 vector, float scalar) =>
        MathF.Abs(scalar) < 0.0001f ? default :
            new Vector3(vector.X / scalar, vector.Y / scalar, vector.Z / scalar);
}

[Node(typeof(VectorCategory), nameof(TextVector.Vector3DotNode), nameof(TextVector.Vector3DotNodeDescription), typeof(TextVector))]
public sealed class Vector3DotNode : Vector3PairMeasureNode
{
    protected override float Apply(Vector3 a, Vector3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
}

[Node(typeof(VectorCategory), nameof(TextVector.Vector3CrossNode), nameof(TextVector.Vector3CrossNodeDescription), typeof(TextVector))]
public sealed class Vector3CrossNode : Vector3BinaryNode
{
    protected override Vector3 Apply(Vector3 a, Vector3 b) =>
        new(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
}

[Node(typeof(VectorCategory), nameof(TextVector.Vector3LengthNode), nameof(TextVector.Vector3LengthNodeDescription), typeof(TextVector))]
public sealed class Vector3LengthNode : Vector3MeasureNode
{
    protected override float Apply(Vector3 vector) =>
        MathF.Sqrt(vector.X * vector.X + vector.Y * vector.Y + vector.Z * vector.Z);
}

[Node(typeof(VectorCategory), nameof(TextVector.Vector3NormalizeNode), nameof(TextVector.Vector3NormalizeNodeDescription), typeof(TextVector))]
public sealed class Vector3NormalizeNode : Vector3UnaryNode
{
    protected override Vector3 Apply(Vector3 vector)
    {
        var length = MathF.Sqrt(vector.X * vector.X + vector.Y * vector.Y + vector.Z * vector.Z);
        return length > 0f
            ? new Vector3(vector.X / length, vector.Y / length, vector.Z / length)
            : default;
    }
}

[Node(typeof(VectorCategory), nameof(TextVector.Vector3DistanceNode), nameof(TextVector.Vector3DistanceNodeDescription), typeof(TextVector))]
public sealed class Vector3DistanceNode : Vector3PairMeasureNode
{
    protected override float Apply(Vector3 a, Vector3 b)
    {
        var x = a.X - b.X;
        var y = a.Y - b.Y;
        var z = a.Z - b.Z;
        return MathF.Sqrt(x * x + y * y + z * z);
    }
}

[Node(typeof(VectorCategory), nameof(TextVector.Vector3LerpNode), nameof(TextVector.Vector3LerpNodeDescription), typeof(TextVector))]
public sealed class Vector3LerpNode : Vector3LerpBase
{
}

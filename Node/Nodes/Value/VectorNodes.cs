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

[Node(typeof(VectorCategory), nameof(TextVector.Vector2ToVector3Node), nameof(TextVector.Vector2ToVector3NodeDescription), typeof(TextVector))]
public sealed class Vector2ToVector3Node : NodeLogic
{
    [InputPort(nameof(TextNode.VectorPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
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
    [InputPort(nameof(TextNode.VectorPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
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

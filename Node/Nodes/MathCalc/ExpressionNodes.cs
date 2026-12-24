using Node.Editor.Attributes;
using Node.Graph;
using Node.Graph.Attributes;
using Node.Localize;
using Node.ValueTypes;
using Vortice.Mathematics;

namespace Node.Nodes.MathCalc;

[Node(typeof(MathFunctionsCategory), nameof(TextNode.Value), nameof(TextNode.ValueDescription), typeof(TextNode))]
public sealed class ExpressionVariableNode : NodeLogic
{
    [InputPort(nameof(TextNode.Value), nameof(TextNode.ValueDescription), typeof(TextNode))]
    [TextPortControl(Default = "x")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public string Name
    {
        get => GetInput<string>() ?? "x";
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [NumberPortControl(Min = -40000, Max = 40000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float CurrentValue
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression Result
    {
        get => GetOutput<Expression>()!;
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Result = Expression.Variable(Name, CurrentValue);
        return Task.CompletedTask;
    }
}

[Node(typeof(MathFunctionsCategory), nameof(TextNode.PiExpressionNode),
    nameof(TextNode.PiExpressionNodeDescription), typeof(TextNode))]
public sealed class PiExpressionNode : NodeLogic
{
    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression Result
    {
        get => GetOutput<Expression>()!;
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Result = Expression.Pi();
        return Task.CompletedTask;
    }
}

[Node(typeof(MathFunctionsCategory), nameof(TextNode.EulerExpressionNode),
    nameof(TextNode.EulerExpressionNodeDescription), typeof(TextNode))]
public sealed class EulerExpressionNode : NodeLogic
{
    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression Result
    {
        get => GetOutput<Expression>()!;
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Result = Expression.Euler();
        return Task.CompletedTask;
    }
}

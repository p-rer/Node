using Node.Editor.Attributes;
using Node.Graph;
using Node.Graph.Attributes;
using Node.Localize;
using Node.ValueTypes;
using Vortice.Mathematics;

namespace Node.Nodes.MathCalc;

[Node(typeof(MathFunctionsCategory), nameof(TextNode.DefineVariableNode),
    nameof(TextNode.DefineVariableNodeDescription), typeof(TextNode))]
public sealed class DefineExpressionVariableNode : NodeLogic
{
    private Guid _fallbackIdentifier;

    [InputPort(nameof(TextNode.VariableName), nameof(TextNode.VariableNameDescription), typeof(TextNode))]
    [TextPortControl(Default = "x")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public string Name
    {
        get => GetInput<string>() ?? "x";
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression Result
    {
        get => GetOutput<Expression>()!;
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.VariableContext), nameof(TextNode.VariableContextDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public ExpressionVariableContext Context
    {
        get => GetOutput<ExpressionVariableContext>()!;
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var identifier = Id != Guid.Empty ? Id : GetFallbackIdentifier();
        Context = new ExpressionVariableContext(identifier, Name);
        Result = Expression.Variable(Context.Identifier);
        return Task.CompletedTask;
    }

    private Guid GetFallbackIdentifier()
    {
        if (_fallbackIdentifier == Guid.Empty)
            _fallbackIdentifier = Guid.NewGuid();
        return _fallbackIdentifier;
    }
}

[Node(typeof(MathFunctionsCategory), nameof(TextNode.DifferentiateExpressionNode),
    nameof(TextNode.DifferentiateExpressionNodeDescription), typeof(TextNode))]
public sealed class DifferentiateExpressionNode : NodeLogic
{
    [InputPort(nameof(TextNode.Value), nameof(TextNode.ValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression Value
    {
        get => GetInput<Expression>()!;
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.VariableContext), nameof(TextNode.VariableContextDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public ExpressionVariableContext Context
    {
        get => GetInput<ExpressionVariableContext>()!;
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
        Result = ExpressionCalculus.Differentiate(Value, Context);
        return Task.CompletedTask;
    }
}

[Node(typeof(MathFunctionsCategory), nameof(TextNode.IndefiniteIntegralNode),
    nameof(TextNode.IndefiniteIntegralNodeDescription), typeof(TextNode))]
public sealed class IndefiniteIntegralExpressionNode : NodeLogic
{
    [InputPort(nameof(TextNode.Value), nameof(TextNode.ValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression Value
    {
        get => GetInput<Expression>()!;
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.VariableContext), nameof(TextNode.VariableContextDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public ExpressionVariableContext Context
    {
        get => GetInput<ExpressionVariableContext>()!;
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
        Result = ExpressionCalculus.Integrate(Value, Context);
        return Task.CompletedTask;
    }
}

[Node(typeof(MathFunctionsCategory), nameof(TextNode.AssignExpressionVariableNode),
    nameof(TextNode.AssignExpressionVariableNodeDescription), typeof(TextNode))]
public sealed class AssignExpressionVariableNode : NodeLogic
{
    [InputPort(nameof(TextNode.Value), nameof(TextNode.ValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression Value
    {
        get => GetInput<Expression>()!;
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.VariableContext), nameof(TextNode.VariableContextDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public ExpressionVariableContext Context
    {
        get => GetInput<ExpressionVariableContext>()!;
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.AssignedValue), nameof(TextNode.AssignedValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression AssignedValue
    {
        get => GetInput<Expression>()!;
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
        Result = ExpressionCalculus.Substitute(Value, Context, AssignedValue);
        return Task.CompletedTask;
    }
}
using Node.Editor.Attributes;
using Node.Graph;
using Node.Graph.Attributes;
using Node.Localize;
using Node.Utility;
using Node.ValueTypes;

namespace Node.Nodes.MathCalc;

[Node(typeof(MathFunctionsCategory), nameof(TextNode.PiExpressionNode), nameof(TextNode.PiExpressionNodeDescription), typeof(TextNode))]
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

[Node(typeof(MathFunctionsCategory), nameof(TextNode.EulerExpressionNode), nameof(TextNode.EulerExpressionNodeDescription), typeof(TextNode))]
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

[Node(typeof(MathFunctionsCategory), nameof(TextNode.PiToStringNode), nameof(TextNode.PiToStringNodeDescription), typeof(TextNode))]
public sealed class PiToStringNode : NodeLogic
{
    [InputPort(nameof(TextNode.FractionDigits), nameof(TextNode.FractionDigitsDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = HighPrecisionConstants.MaximumDigits, Digits = 0)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int FractionDigits
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public string Result
    {
        get => GetOutput<string>() ?? "";
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Result = HighPrecisionConstants.FormatPi(FractionDigits);
        return Task.CompletedTask;
    }
}

[Node(typeof(MathFunctionsCategory), nameof(TextNode.EToStringNode), nameof(TextNode.EToStringNodeDescription), typeof(TextNode))]
public sealed class EToStringNode : NodeLogic
{
    [InputPort(nameof(TextNode.FractionDigits), nameof(TextNode.FractionDigitsDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = HighPrecisionConstants.MaximumDigits, Digits = 0)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int FractionDigits
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public string Result
    {
        get => GetOutput<string>() ?? "";
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Result = HighPrecisionConstants.FormatE(FractionDigits);
        return Task.CompletedTask;
    }
}

using System.Windows.Media;
using Node.Editor.Attributes;
using Node.Graph;
using Node.Graph.Attributes;
using Node.Localize;
using Node.ValueTypes;

namespace Node.Nodes.Value;

[Node(typeof(StringCategory), nameof(TextNode.ExpressionToStringNode),
    nameof(TextNode.ExpressionToStringNodeDescription), typeof(TextNode))]
public sealed class ExpressionToStringNode : NodeLogic
{
    [InputPort(nameof(TextNode.Value), nameof(TextNode.ValueDescription), typeof(TextNode))]
    [NumberPortControl]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression Value
    {
        get => GetInput<Expression>()!;
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.FractionDigits), nameof(TextNode.FractionDigitsDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = ExpressionDecimalFormatter.MaximumFractionDigits, Digits = 0)]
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
        Result = ExpressionDecimalFormatter.Format(Value, FractionDigits);
        return Task.CompletedTask;
    }
}

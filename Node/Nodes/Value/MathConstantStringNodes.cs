using Node.Editor.Attributes;
using Node.Graph;
using Node.Graph.Attributes;
using Node.Localize;
using Node.Utility;

namespace Node.Nodes.Value;

[Node(typeof(StringCategory), nameof(TextNode.PiToStringNode), nameof(TextNode.PiToStringNodeDescription), typeof(TextNode))]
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

[Node(typeof(StringCategory), nameof(TextNode.EToStringNode), nameof(TextNode.EToStringNodeDescription), typeof(TextNode))]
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

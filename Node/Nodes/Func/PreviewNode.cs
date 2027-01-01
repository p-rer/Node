using System.Windows.Media;
using Node.Editor.Attributes;
using Node.Editor.ViewModel;
using Node.Graph;
using Node.Graph.Attributes;
using Node.Graph.Port;
using Node.Localize;

namespace Node.Nodes.Func;

/// <summary>
///     任意型の値を表示し、通常の戻り値とは独立した評価ルートを構成する。
/// </summary>
[Node(typeof(FunctionCategory), nameof(TextNode.ViewerPreviewNode),
    nameof(TextNode.ViewerPreviewNodeDescription), typeof(TextNode))]
public sealed class PreviewNode : NodeLogic
{
    public PreviewNode()
    {
        Inputs[nameof(Enabled)].SetValue(true);
    }

    [InputPort(nameof(TextNode.ViewerPreviewValue), nameof(TextNode.ViewerPreviewValueDescription), typeof(TextNode))]
    public object? Value { get; set; }

    [InputPort(nameof(TextNode.ViewerPreviewEnabled), nameof(TextNode.ViewerPreviewEnabledDescription),
        typeof(TextNode))]
    [BoolPortControl(Default = true)]
    [PortColorSetting(nameof(Colors.Green))]
    public bool Enabled { get; set; } = true;

    public string PreviewText { get; private set; } = "";

    internal OutputPreviewData? PreviewImage { get; private set; }

    public bool HasPreview { get; private set; }

    internal async Task EvaluatePreviewAsync(EvaluationContext? context)
    {
        var enabled = await Inputs[nameof(Enabled)].GetValue(context).ConfigureAwait(false) is true;
        if (!enabled)
        {
            PreviewText = "";
            PreviewImage = null;
            HasPreview = false;
            NotifyEvaluationStateChanged();
            return;
        }

        await EvaluateInternal(context).ConfigureAwait(false);
    }

    protected override async Task Calculate()
    {
        var value = await GetInputAsync<object>(nameof(Value)).ConfigureAwait(false);
        PreviewText = PortViewModel.FormatOutputPreview(value);
        PreviewImage = OutputPreviewRenderer.Create(value, EvaluationContext);
        HasPreview = true;
    }
}
using Node.Editor.Attributes;
using Node.Editor.ViewModel;
using Node.Graph;
using Node.Graph.Attributes;
using Node.Graph.Port;
using Node.Localize;
using Node.ValueTypes;

namespace Node.Nodes.Func;

/// <summary>
///     任意型の値を表示し、通常の戻り値とは独立した評価ルートを構成する。
/// </summary>
[Node(typeof(FunctionCategory), nameof(TextNode.ViewerPreviewNode),
    nameof(TextNode.ViewerPreviewNodeDescription), typeof(TextNode))]
public sealed class PreviewNode : NodeLogic
{
    private string _previewText = "";
    private OutputPreviewData? _previewImage;
    private bool _hasPreview;

    public PreviewNode()
    {
        Inputs[nameof(Enabled)].SetValue(true);
    }

    [InputPort(nameof(TextNode.ViewerPreviewValue), nameof(TextNode.ViewerPreviewValueDescription), typeof(TextNode))]
    public object? Value { get; set; }

    [InputPort(nameof(TextNode.ViewerPreviewEnabled), nameof(TextNode.ViewerPreviewEnabledDescription), typeof(TextNode))]
    [BoolPortControl(Default = true)]
    [PortColorSetting(nameof(System.Windows.Media.Colors.Green))]
    public bool Enabled { get; set; } = true;

    public string PreviewText => _previewText;
    internal OutputPreviewData? PreviewImage => _previewImage;
    public bool HasPreview => _hasPreview;

    internal async Task EvaluatePreviewAsync(EvaluationContext? context)
    {
        var enabled = await Inputs[nameof(Enabled)].GetValue(context).ConfigureAwait(false) is true;
        if (!enabled)
        {
            _previewText = "";
            _previewImage = null;
            _hasPreview = false;
            NotifyEvaluationStateChanged();
            return;
        }

        await EvaluateInternal(context).ConfigureAwait(false);
    }

    protected override async Task Calculate()
    {
        var value = await GetInputAsync<object>(nameof(Value)).ConfigureAwait(false);
        _previewText = PortViewModel.FormatOutputPreview(value);
        _previewImage = OutputPreviewRenderer.Create(value, EvaluationContext);
        _hasPreview = true;
    }
}

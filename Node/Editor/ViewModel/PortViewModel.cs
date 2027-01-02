using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Node.Editor.Attributes;
using Node.Editor.Command;
using Node.Graph;
using Node.Graph.Port;
using Node.Localize;
using Node.ValueTypes;
using YukkuriMovieMaker.Commons;
using Expression = Node.ValueTypes.Expression;

namespace Node.Editor.ViewModel;

public sealed class PortViewModel : INotifyPropertyChanged
{
    private readonly NodeGraph _graph;
    internal readonly Guid NodeId;

    private object? _currentValue;
    private IEditorInfo? _editorInfo;
    private ImageSource? _outputPreviewImage;
    private string _outputPreviewText = "";
    private OutputPreviewData? _outputPreviewData;
    private object? _outputPreviewValue;
    private OutputPort? _outputPreviewSource;
    private bool _hasOutputPreviewValue;
    private bool _outputPreviewSourceLoaded = true;
    private bool _outputPreviewTextCreated = true;
    private bool _outputPreviewImageCreated = true;

    public PortViewModel(
        string name,
        string label,
        string description,
        string color,
        Type valueType,
        PortDirection direction,
        PropertyControlBaseAttribute? controlAttribute,
        PropertyEditorAttribute2? editorAttribute,
        object? editorPropertyOwner,
        PropertyInfo? editorPropertyInfo,
        IEditorInfo? editorInfo,
        NodeGraph graph,
        Guid nodeId)
        : this(name, label, description, color, valueType, direction, controlAttribute, editorAttribute,
            editorPropertyOwner, editorPropertyInfo, editorInfo, graph, nodeId, null)
    {
    }

    public PortViewModel(
        string name,
        string label,
        string description,
        string color,
        Type valueType,
        PortDirection direction,
        PropertyControlBaseAttribute? controlAttribute,
        PropertyEditorAttribute2? editorAttribute,
        object? editorPropertyOwner,
        PropertyInfo? editorPropertyInfo,
        IEditorInfo? editorInfo,
        NodeGraph graph,
        Guid nodeId,
        PortContext? portContext)
        : this(name, label, description, color, valueType, direction, controlAttribute, editorAttribute,
            editorPropertyOwner, editorPropertyInfo, editorInfo, graph, nodeId, portContext, null, false)
    {
    }

    internal PortViewModel(
        string name,
        string label,
        string description,
        string color,
        Type valueType,
        PortDirection direction,
        PropertyControlBaseAttribute? controlAttribute,
        PropertyEditorAttribute2? editorAttribute,
        object? editorPropertyOwner,
        PropertyInfo? editorPropertyInfo,
        IEditorInfo? editorInfo,
        NodeGraph graph,
        Guid nodeId,
        PortContext? portContext,
        object? initialValue)
        : this(name, label, description, color, valueType, direction, controlAttribute, editorAttribute,
            editorPropertyOwner, editorPropertyInfo, editorInfo, graph, nodeId, portContext, initialValue, true)
    {
    }

    private PortViewModel(
        string name,
        string label,
        string description,
        string color,
        Type valueType,
        PortDirection direction,
        PropertyControlBaseAttribute? controlAttribute,
        PropertyEditorAttribute2? editorAttribute,
        object? editorPropertyOwner,
        PropertyInfo? editorPropertyInfo,
        IEditorInfo? editorInfo,
        NodeGraph graph,
        Guid nodeId,
        PortContext? portContext,
        object? initialValue,
        bool hasInitialValue)
    {
        Name = name;
        Label = label;
        Description = description;
        Color = color;
        ValueType = valueType;
        Context = portContext;
        Direction = direction;
        ControlAttribute = controlAttribute;
        EditorAttribute = controlAttribute == null ? editorAttribute : null;
        EditorPropertyOwner = EditorAttribute == null ? null : editorPropertyOwner;
        EditorPropertyInfo = EditorAttribute == null ? null : editorPropertyInfo;
        _editorInfo = editorInfo;
        _graph = graph;
        NodeId = nodeId;

        if (direction == PortDirection.Input)
        {
            if (hasInitialValue)
            {
                _currentValue = initialValue;
            }
            else
            {
                lock (graph.GraphLock)
                {
                    if (graph.Nodes.TryGetValue(nodeId, out var node) && node.Inputs.TryGetValue(name, out var port))
                        _currentValue = port.LocalValue;
                }
            }

            if (_currentValue == null && controlAttribute != null)
                _currentValue = controlAttribute.GetDefaultValue();
        }

        BeginEditCommand = new RelayCommand(() => _graph.BeginEdit());
        EndEditCommand = new RelayCommand(() => _graph.EndEdit());
        NotifyPreviewUpdateCommand = new RelayCommand(() => _graph.NotifyPreviewUpdate(NodeId));
    }

    public string Name { get; }
    public string Label { get; }
    public string Description { get; }

    public string OutputPreviewText
    {
        get
        {
            EnsureOutputPreviewLoaded();
            if (!_outputPreviewTextCreated)
            {
                _outputPreviewText = _hasOutputPreviewValue ? FormatOutputPreview(_outputPreviewValue) : "";
                _outputPreviewTextCreated = true;
            }

            return _outputPreviewText;
        }
    }

    public ImageSource? OutputPreviewImage
    {
        get
        {
            EnsureOutputPreviewLoaded();
            if (!_outputPreviewImageCreated)
            {
                if (_outputPreviewData is { } preview)
                {
                    var bitmap = BitmapSource.Create(
                        preview.Width, preview.Height, 96, 96, PixelFormats.Pbgra32, null,
                        preview.Pixels, preview.Stride);
                    bitmap.Freeze();
                    _outputPreviewImage = bitmap;
                }
                else
                {
                    _outputPreviewImage = null;
                }

                _outputPreviewImageCreated = true;
            }

            return _outputPreviewImage;
        }
    }

    public string ToolTipText => string.IsNullOrWhiteSpace(OutputPreviewText)
        ? Description
        : string.IsNullOrWhiteSpace(Description)
            ? OutputPreviewText
            : Description + Environment.NewLine + Environment.NewLine + OutputPreviewText;

    public string Color { get; }
    public Type ValueType { get; }
    public PortContext? Context { get; }
    public PortDirection Direction { get; }

    public object? CurrentValue
    {
        get => _currentValue;
        set
        {
            if (!Equals(_currentValue, value))
            {
                _currentValue = value;
                OnPropertyChanged();

                if (Direction == PortDirection.Input) _graph.SetInputValue(NodeId, Name, value);
            }
        }
    }

    public PropertyControlBaseAttribute? ControlAttribute { get; }

    /// <summary>
    ///     ポートとして固定に実装されているコントロール（NumberPort等）以外を使いたい場合の拡張ポイント。
    ///     プロパティに YMM4 標準の PropertyEditorAttribute2 継承属性（IPropertyEditorControl を実装した
    ///     コントロールを返すもの）が付与されている場合にセットされる。
    ///     ControlAttribute（このNode拡張独自の属性）が付いている場合はそちらを優先し、こちらは null のままになる。
    /// </summary>
    public PropertyEditorAttribute2? EditorAttribute { get; }

    /// <summary>
    ///     EditorAttribute を使う場合の、実際にこのプロパティを所有しているインスタンス
    ///     （ノード本体、またはネストしたコンテナのインスタンス）。
    ///     PropertyEditorAttribute2.SetBindings には合成した仮のラッパーではなく、必ずこの
    ///     「本物のインスタンス」と EditorPropertyInfo を渡す。多くのカスタムエディタ
    ///     （特に別ウィンドウを開いて編集する類のもの）は、渡された ItemProperty.PropertyOwner /
    ///     .Item に対して「編集中フラグを立てる」「他のプロパティも読む」「特定の型にキャストする」
    ///     といった、1つの値の読み書きだけに留まらない操作をすることがあるため、合成ラッパーでは
    ///     壊れてしまう。
    /// </summary>
    internal object? EditorPropertyOwner { get; }

    /// <summary>EditorPropertyOwner 上で、実際にこのポートに対応するプロパティを指す PropertyInfo。</summary>
    internal PropertyInfo? EditorPropertyInfo { get; }

    /// <summary>
    ///     EditorAttribute が示すコントロールが IPropertyEditorControl2 を実装している場合に渡す
    ///     IEditorInfo。OpenNodeEditorButton.SetEditorInfo で受け取った値が、
    ///     NodeEditorViewModel → TabViewModel → GraphViewModel → NodeViewModel を経由してここまで伝播する。
    ///     Node Editor パネルを直接開いた場合など、対応するアイテムが分からない状況では null のままになる。
    /// </summary>
    public IEditorInfo? EditorInfo
    {
        get => _editorInfo;
        internal set
        {
            if (!Equals(_editorInfo, value))
            {
                _editorInfo = value;
                OnPropertyChanged();
            }
        }
    }

    public bool HasControl => (ControlAttribute != null || EditorAttribute != null) && Direction == PortDirection.Input;

    public ICommand BeginEditCommand { get; }
    public ICommand EndEditCommand { get; }

    public ICommand NotifyPreviewUpdateCommand { get; }

    public bool IsConnected
    {
        get;
        set => SetField(ref field, value);
    }

    public Point Position
    {
        get;
        set => SetField(ref field, value);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    internal void SetOutputPreviewSource(OutputPort outputPort)
    {
        if (Direction != PortDirection.Output)
            throw new InvalidOperationException("Only output ports can provide output previews.");

        _outputPreviewSource = outputPort;
        _outputPreviewSourceLoaded = false;
    }

    private void EnsureOutputPreviewLoaded()
    {
        if (_outputPreviewSourceLoaded) return;
        _outputPreviewSourceLoaded = true;

        if (_outputPreviewSource is { } output)
        {
            _hasOutputPreviewValue = output.TryGetCachedValue(out _outputPreviewValue);
            output.TryGetCachedPreview(out _outputPreviewData);
        }

        _outputPreviewTextCreated = false;
        _outputPreviewImageCreated = false;
    }

    internal void UpdateOutputPreview(bool hasValue, object? value, OutputPreviewData? preview)
    {
        if (Direction != PortDirection.Output) return;

        _hasOutputPreviewValue = hasValue;
        _outputPreviewValue = value;
        _outputPreviewData = preview;
        _outputPreviewSourceLoaded = true;
        _outputPreviewText = "";
        _outputPreviewImage = null;
        _outputPreviewTextCreated = false;
        _outputPreviewImageCreated = false;

        OnPropertyChanged(nameof(OutputPreviewText));
        OnPropertyChanged(nameof(OutputPreviewImage));
        OnPropertyChanged(nameof(ToolTipText));
    }

    internal static string FormatOutputPreview(object? value)
    {
        return value switch
        {
            null => TextUi.OutputPreviewNull,
            ImageWrapper => TextUi.OutputPreviewImage,
            MaskWrapper => TextUi.OutputPreviewMask,
            BrushWrapper => TextUi.OutputPreviewBrush,
            OutlineWrapper => TextUi.OutputPreviewOutline,
            Expression expression => FormatExpression(expression),
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture)
                                        ?? value.GetType().Name,
            _ => value.ToString() ?? value.GetType().Name
        };
    }

    private static string FormatExpression(Expression expression)
    {
        return expression.Kind switch
        {
            ExpressionKind.Constant => expression.ExactRationalValue is { } rational && !expression.IsApproximate
                ? rational.ToString()
                : expression.ConstantValue.ToString("R", CultureInfo.InvariantCulture),
            ExpressionKind.SymbolicConstant => expression.SymbolName switch
            {
                "Pi" => "π",
                "E" => "e",
                _ => expression.SymbolName ?? "?"
            },
            ExpressionKind.Variable => expression.HasVariableValue
                ? $"{expression.VariableName ?? "?"} = {expression.VariableValue.ToString("R", CultureInfo.InvariantCulture)}"
                : expression.VariableName ?? "?",
            ExpressionKind.Add => $"({FormatExpression(expression.Left!)} + {FormatExpression(expression.Right!)})",
            ExpressionKind.Subtract =>
                $"({FormatExpression(expression.Left!)} - {FormatExpression(expression.Right!)})",
            ExpressionKind.Multiply =>
                $"({FormatExpression(expression.Left!)} × {FormatExpression(expression.Right!)})",
            ExpressionKind.Divide => $"({FormatExpression(expression.Left!)} ÷ {FormatExpression(expression.Right!)})",
            ExpressionKind.Power => $"({FormatExpression(expression.Left!)} ^ {FormatExpression(expression.Right!)})",
            ExpressionKind.Sin => $"sin({FormatExpression(expression.Left!)})",
            ExpressionKind.Cos => $"cos({FormatExpression(expression.Left!)})",
            ExpressionKind.Negate => $"-({FormatExpression(expression.Left!)})",
            ExpressionKind.Function =>
                $"{expression.FunctionName}({string.Join(", ", expression.Arguments!.Select(FormatExpression))})",
            _ => expression.Kind.ToString()
        };
    }

    public void UpdateValueFromGraph(object? value)
    {
        if (!Equals(_currentValue, value))
        {
            _currentValue = value;
            OnPropertyChanged(nameof(CurrentValue));
        }
    }

    internal void ApplyDefaultToGraph()
    {
        if (Direction != PortDirection.Input) return;

        object? currentValue;
        lock (_graph.GraphLock)
        {
            if (!_graph.Nodes.TryGetValue(NodeId, out var node) ||
                !node.Inputs.TryGetValue(Name, out var port))
                return;
            currentValue = port.LocalValue;
        }

        ApplyDefaultToGraph(currentValue);
    }

    internal void ApplyDefaultToGraph(object? currentGraphValue)
    {
        if (Direction != PortDirection.Input || currentGraphValue != null || ControlAttribute == null)
            return;

        var defaultValue = ControlAttribute.GetDefaultValue();
        if (defaultValue == null) return;
        _graph.SetInputValueWithoutCommit(NodeId, Name, defaultValue);
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }
}

public enum PortDirection
{
    Input,
    Output
}
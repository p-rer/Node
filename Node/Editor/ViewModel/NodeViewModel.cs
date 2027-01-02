using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Node.Editor.Attributes;
using Node.Editor.Command;
using Node.Editor.View;
using Node.Graph;
using Node.Graph.Attributes;
using Node.Graph.Events;
using Node.Graph.Port;
using Node.Localize;
using Node.Nodes.Func;
using Node.Nodes.Generator.Outline;
using Node.Nodes.MathCalc;
using Node.Utility;
using Node.ValueTypes;
using YukkuriMovieMaker.Commons;
using VisualStateChangedEventArgs = Node.Graph.Events.VisualStateChangedEventArgs;

namespace Node.Editor.ViewModel;

public sealed class NodeViewModel : INotifyPropertyChanged, IDisposable
{
    private EventHandler? _evaluationStateChangedHandler;
    private readonly NodeGraph _graph;
    private readonly GraphViewModel _graphViewModel;
    private readonly EventHandler<NeedToReinitializeInputPortsEvent> _needToReinitializeInputPortsHandler;
    internal readonly NodeLogic NodeLogic;
    private bool _isDisposed;

    /// <summary>
    ///     この VM が表示している端子構成の識別子。GraphViewModel が VM を使い回してよいかの判定に使う。
    /// </summary>
    private string _portSignature = "";
    private ICommand? _editArgumentPortsCommand;
    private ObservableCollection<PortViewModel>? _inputPorts;
    private ObservableCollection<PortViewModel>? _outputPorts;
    private ObservableCollection<SubGraphViewModel>? _subGraphs;
    private readonly Dictionary<(PortDirection Direction, string Name), PortEndpointState> _endpointStates = [];
    private bool _viewDataCreated;
    private bool _inputDefaultsApplied;

    private double _x;
    private double _y;
    private double _width;
    private double _height;
    private int _zOrder;
    private bool _lastHasPreview;
    private bool _isViewActive;
    private bool _hasPreviewImage;
    private int _previewPixelWidth;
    private int _previewPixelHeight;

    internal const double EstimatedWidth = 420;
    private const double EstimatedBaseHeight = 88;
    private const double EstimatedPortHeight = 32;
    private const double EstimatedSubGraphHeight = 28;
    private const double EstimatedPreviewHeight = 180;
    private const double MaximumEstimatedPreviewHeight = 2000;

    public NodeViewModel(NodeLogic nodeLogic, NodeGraph graph, GraphViewModel graphViewModel)
    {
        NodeLogic = nodeLogic;
        _lastHasPreview = nodeLogic is PreviewNode initialPreview && initialPreview.HasPreview;
        _graph = graph;
        _graphViewModel = graphViewModel;
        ParentEditor = graphViewModel.ParentEditor;

        Id = nodeLogic.Id;

        var nodeAttribute = NodeTypeMetadataCache.GetNodeAttribute(nodeLogic.GetType());
        // Resolve localized resource properties per instance so a runtime culture change
        // is reflected, while the costly attribute lookup itself remains type-cached.
        DisplayName = nodeAttribute.GetLabel();
        Category = nodeAttribute.GetCategoryName();
        Description = nodeAttribute.GetDescription();
        Color = nodeAttribute.GetCategoryColor();

        _needToReinitializeInputPortsHandler = QueueReinitializeInputPorts;
        nodeLogic.NeedToReinitializeInputPorts += _needToReinitializeInputPortsHandler;

        var visualState = graph.GetVisualState(Id);
        _x = visualState?.X ?? 0;
        _y = visualState?.Y ?? 0;

        IsError = nodeLogic.HasError;

        // Preview-node layout metadata must stay current even while its view is virtualized.
        // Capture the post-default state once, then keep only this lightweight notification path.
        if (NodeLogic is PreviewNode)
        {
            SubscribeEvaluationStateChanged();
            RefreshEvaluationState();
        }
    }

    public ICommand EditArgumentPortsCommand =>
        _editArgumentPortsCommand ??= new RelayCommand(
            () => EditArgumentPortsRequested?.Invoke(this, EventArgs.Empty));

    public NodeEditorViewModel ParentEditor { get; }

    public bool IsSelected
    {
        get;
        internal set => SetField(ref field, value);
    }

    /// <summary>Runtime-only draw order. It is deliberately independent of the graph item collection.</summary>
    public int ZOrder
    {
        get => _zOrder;
        internal set => SetField(ref _zOrder, value);
    }

    public bool IsError
    {
        get;
        private set => SetField(ref field, value);
    }

    public bool IsSlow => NodeLogic.LastEvaluationDuration >= TimeSpan.FromSeconds(1);

    public string PreviewText { get; private set; } = "";
    public ImageSource? PreviewImage { get; private set; }
    public bool HasPreview => NodeLogic is PreviewNode previewNode && previewNode.HasPreview;
    public bool HasPreviewImage => _hasPreviewImage;

    public string ToolTipText
    {
        get
        {
            var details = new List<string> { Description };
            if (NodeLogic.LastError is { } error)
                details.Add(string.Format(TextUi.NodeExecutionErrorFormat, error.GetType().Name, error.Message));
            details.Add(string.Format(TextUi.NodeEvaluationDurationFormat,
                NodeLogic.HasEvaluationDuration
                    ? FormatEvaluationDuration(NodeLogic.LastEvaluationDuration)
                    : TextUi.NodeEvaluationNotMeasured));
            return string.Join(Environment.NewLine + Environment.NewLine,
                details.Where(s => !string.IsNullOrWhiteSpace(s)));
        }
    }

    public string DisplayName { get; }
    public string Category { get; }
    public string Description { get; }
    public string Color { get; }

    public Guid Id { get; }

    public ObservableCollection<PortViewModel> InputPorts
    {
        get
        {
            EnsureViewData();
            return _inputPorts!;
        }
    }

    public ObservableCollection<PortViewModel> OutputPorts
    {
        get
        {
            EnsureViewData();
            return _outputPorts!;
        }
    }

    public ObservableCollection<SubGraphViewModel> SubGraphs
    {
        get
        {
            EnsureViewData();
            return _subGraphs!;
        }
    }

    public bool HasSubGraph => NodeLogic.SubGraphs.Count > 0;
    internal bool IsViewDataCreated => _viewDataCreated;

    internal PortEndpointState? GetEndpointState(PortDirection direction, string name)
    {
        var exists = direction == PortDirection.Input
            ? NodeLogic.Inputs.ContainsKey(name)
            : NodeLogic.Outputs.ContainsKey(name);
        if (!exists)
            return null;

        var key = (direction, name);
        if (_endpointStates.TryGetValue(key, out var state))
            return state;

        state = new PortEndpointState();
        _endpointStates.Add(key, state);
        return state;
    }

    internal PortViewModel? GetPortIfMaterialized(PortDirection direction, string name)
    {
        var ports = direction == PortDirection.Input ? _inputPorts : _outputPorts;
        return ports?.FirstOrDefault(port => port.Name == name);
    }

    internal void UpdateInputValueIfMaterialized(string portName, object? value)
    {
        var port = _inputPorts?.FirstOrDefault(candidate => candidate.Name == portName);
        if (port == null || Equals(port.CurrentValue, value))
            return;

        port.UpdateValueFromGraph(value);
    }

    internal void SynchronizeConnectedEndpoints(
        IReadOnlySet<string> connectedInputNames,
        IReadOnlySet<string> connectedOutputNames)
    {
        foreach (var key in _endpointStates.Keys.ToArray())
        {
            var keep = key.Direction == PortDirection.Input
                ? connectedInputNames.Contains(key.Name)
                : connectedOutputNames.Contains(key.Name);
            if (!keep)
                _endpointStates.Remove(key);
        }

        if (!_viewDataCreated)
            return;

        var layoutChanged = false;
        foreach (var port in _inputPorts!)
        {
            var connected = connectedInputNames.Contains(port.Name);
            layoutChanged |= port.IsConnected != connected;
            port.IsConnected = connected;
            port.BindEndpointState(connected ? GetEndpointState(PortDirection.Input, port.Name) : null);
        }

        foreach (var port in _outputPorts!)
            port.BindEndpointState(
                connectedOutputNames.Contains(port.Name)
                    ? GetEndpointState(PortDirection.Output, port.Name)
                    : null);

        if (layoutChanged)
            InvalidateCachedPortPositions();
    }

    public bool CanEditPorts =>
        NodeLogic is ArgumentsNode { AllowCustomPorts: true } ||
        NodeLogic is IPortDefinitionNode { DynamicPortKind: not DynamicPortKind.Default };

    public bool IsTextPortsOnly =>
        NodeLogic is IPortDefinitionNode { DynamicPortKind: DynamicPortKind.Text };

    public bool IsUnicodeStylePorts =>
        NodeLogic is IPortDefinitionNode { DynamicPortKind: DynamicPortKind.UnicodeRange };

    public bool IsPartOfSpeechPorts =>
        NodeLogic is IPortDefinitionNode { DynamicPortKind: DynamicPortKind.PartOfSpeech };

    public bool IsVectorComponentPorts =>
        NodeLogic is IPortDefinitionNode { DynamicPortKind: DynamicPortKind.VectorComponents };

    public bool CanEditSubGraphPorts => NodeLogic is ISubGraphPortNode;

    public string AddPortButtonLabel =>
        IsVectorComponentPorts ? TextNode.AddVectorComponentPortButton :
        IsTextPortsOnly ? TextUi.AddStringPortButton :
        IsPartOfSpeechPorts ? TextUi.AddPartOfSpeechPortButton :
        IsUnicodeStylePorts ? TextUi.AddUnicodeRangePortButton :
        TextUi.AddArgumentPortButton;

    public bool CanAddArgumentPort =>
        IsUnicodeStylePorts ||
        IsPartOfSpeechPorts ||
        IsTextPortsOnly ||
        (IsVectorComponentPorts &&
         NodeLogic is IPortDefinitionNode vectorNode &&
         vectorNode.GetPortDefinitions().Length < VectorComposeNode.MaxComponentCount) ||
        (NodeLogic is ArgumentsNode { AllowCustomPorts: true } argumentsNode &&
         argumentsNode.GetPortDefinitions().Count(definition => definition.IsCustom) <
         ArgumentPortKinds.MaxCustomPorts);

    public string? AddArgumentPortToolTip =>
        CanEditPorts && !CanAddArgumentPort
            ? string.Format(TextUi.ArgumentPortLimitReached, ArgumentPortKinds.MaxCustomPorts)
            : null;

    public double X
    {
        get => _x;
        set
        {
            if (Math.Abs(_x - value) > 0.0001)
            {
                var delta = new Vector(value - _x, 0);
                _x = value;
                TranslateMaterializedPortPositions(delta);
                OnPropertyChanged();
            }
        }
    }

    public double Y
    {
        get => _y;
        set
        {
            if (Math.Abs(_y - value) > 0.0001)
            {
                var delta = new Vector(0, value - _y);
                _y = value;
                TranslateMaterializedPortPositions(delta);
                OnPropertyChanged();
            }
        }
    }

    public double Width
    {
        get => _width > 0 ? _width : EstimatedWidth;
        internal set => SetField(ref _width, value);
    }

    public double Height
    {
        get => _height > 0 ? _height : EstimatedHeight;
        internal set => SetField(ref _height, value);
    }

    internal double EstimatedHeight
    {
        get
        {
            var previewHeight = HasPreview
                ? Math.Min(MaximumEstimatedPreviewHeight, Math.Max(
                    EstimatedPreviewHeight,
                    64 + Math.Ceiling(PreviewText.Length / 32d) * 16 +
                    (HasPreviewImage ? 160 : 0)))
                : 0;

            // NodeLogic owns the model-side port metadata; counts are available without
            // allocating editor-facing PortViewModels for nodes outside the viewport.
            return EstimatedBaseHeight
                   + NodeLogic.Inputs.Count * EstimatedPortHeight
                   + NodeLogic.Outputs.Count * EstimatedPortHeight
                   + NodeLogic.SubGraphs.Count * EstimatedSubGraphHeight
                   + previewHeight;
        }
    }

    private void TranslateMaterializedPortPositions(Vector delta)
    {
        foreach (var endpoint in _endpointStates.Values)
            endpoint.TranslatePosition(delta);
    }

    private void InvalidateMeasuredSize()
    {
        SetField(ref _width, 0, nameof(Width));
        InvalidateMeasuredHeight();
        InvalidateCachedPortPositions();
    }

    private void InvalidateCachedPortPositions()
    {
        foreach (var endpoint in _endpointStates.Values)
            endpoint.ResetPosition();
    }

    private void InvalidateMeasuredHeight()
    {
        SetField(ref _height, 0, nameof(Height));
    }

    internal void ActivateView()
    {
        if (_isDisposed)
            return;

        EnsureViewData();
        if (_isViewActive)
            return;

        _isViewActive = true;
        SubscribeEvaluationStateChanged();
        RefreshEvaluationState();
    }

    internal void DeactivateView()
    {
        if (!_isViewActive || _isDisposed)
            return;

        _isViewActive = false;
        if (NodeLogic is not PreviewNode)
            UnsubscribeEvaluationStateChanged();

        if (_outputPorts != null)
            foreach (var port in _outputPorts)
                port.UpdateOutputPreview(false, null, null);

        ReleaseViewData();

        if (PreviewImage != null)
        {
            PreviewImage = null;
            OnPropertyChanged(nameof(PreviewImage));
        }
    }

    private void ReleaseViewData()
    {
        if (!_viewDataCreated)
            return;

        if (_outputPorts != null)
            foreach (var port in _outputPorts)
                port.DetachEndpointState();
        if (_inputPorts != null)
            foreach (var port in _inputPorts)
                port.DetachEndpointState();
        if (_subGraphs != null)
            foreach (var subGraph in _subGraphs)
                subGraph.Dispose();

        _inputPorts = null;
        _outputPorts = null;
        _subGraphs = null;
        _viewDataCreated = false;
        OnPropertyChanged(nameof(IsViewDataCreated));
    }

    private void SubscribeEvaluationStateChanged()
    {
        if (_evaluationStateChangedHandler != null)
            return;

        _evaluationStateChangedHandler = CreateEvaluationStateChangedHandler();
        NodeLogic.EvaluationStateChanged += _evaluationStateChangedHandler;
    }

    private void UnsubscribeEvaluationStateChanged()
    {
        if (_evaluationStateChangedHandler == null)
            return;

        NodeLogic.EvaluationStateChanged -= _evaluationStateChangedHandler;
        _evaluationStateChangedHandler = null;
    }

    private EventHandler CreateEvaluationStateChangedHandler()
    {
        return (sender, _) =>
        {
            if (_isDisposed || (!_isViewActive && NodeLogic is not PreviewNode))
                return;

            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher != null && !dispatcher.CheckAccess())
            {
                dispatcher.BeginInvoke(() =>
                {
                    if (!_isDisposed && (_isViewActive || NodeLogic is PreviewNode))
                        RefreshEvaluationState();
                });
                return;
            }

            RefreshEvaluationState();
        };
    }

    private void EnsureViewData()
    {
        if (_viewDataCreated || _isDisposed)
            return;

        lock (_graph.GraphLock)
        {
            if (_viewDataCreated || _isDisposed)
                return;

            var dynamicPortDefinitions = (NodeLogic as IPortDefinitionNode)?.GetPortDefinitions();
            var subGraphPortNode = NodeLogic as ISubGraphPortNode;
            var innerArgumentDefinitions = subGraphPortNode?.InnerArguments?.GetPortDefinitions();
            var innerReturnDefinitions = subGraphPortNode?.InnerReturn?.GetPortDefinitions();
            var argumentDefinitions = NodeLogic is IPortDefinitionNode { DynamicPortsAreOutputs: true }
                ? null
                : (NodeLogic as ArgumentsNode)?.GetPortDefinitions();
            var inputDefinitions = dynamicPortDefinitions ?? innerArgumentDefinitions;
            var outputDefinitions = NodeLogic is IPortDefinitionNode { DynamicPortsAreOutputs: true }
                ? dynamicPortDefinitions
                : argumentDefinitions ?? innerReturnDefinitions;

            _inputPorts = new ObservableCollection<PortViewModel>(
                CreateInputPorts(NodeLogic, _graph, inputDefinitions));
            _outputPorts = new ObservableCollection<PortViewModel>(
                CreateOutputPorts(NodeLogic, _graph, outputDefinitions));
            _subGraphs = new ObservableCollection<SubGraphViewModel>(
                CreateSubGraphs(NodeLogic));

            var connectedInputs = _endpointStates.Keys
                .Where(key => key.Direction == PortDirection.Input)
                .Select(key => key.Name)
                .ToHashSet(StringComparer.Ordinal);
            var connectedOutputs = _endpointStates.Keys
                .Where(key => key.Direction == PortDirection.Output)
                .Select(key => key.Name)
                .ToHashSet(StringComparer.Ordinal);

            foreach (var port in _inputPorts)
            {
                port.IsConnected = connectedInputs.Contains(port.Name);
                port.BindEndpointState(
                    connectedInputs.Contains(port.Name)
                        ? GetEndpointState(PortDirection.Input, port.Name)
                        : null);
            }

            foreach (var port in _outputPorts)
                port.BindEndpointState(
                    connectedOutputs.Contains(port.Name)
                        ? GetEndpointState(PortDirection.Output, port.Name)
                        : null);

            _portSignature = CreatePortSignature(
                NodeLogic, dynamicPortDefinitions, innerArgumentDefinitions, innerReturnDefinitions);
            _viewDataCreated = true;
        }

        OnPropertyChanged(nameof(IsViewDataCreated));
    }

    internal void InitializeInputDefaults()
    {
        lock (_graph.GraphLock)
        {
            if (_inputDefaultsApplied || _isDisposed)
                return;

            ApplyInputDefaultsWithoutViewModels();
            _inputDefaultsApplied = true;
        }
    }

    private void ApplyInputDefaultsWithoutViewModels()
    {
        lock (_graph.GraphLock)
        {
            var dynamicNode = NodeLogic as IPortDefinitionNode;
            var subGraphNode = NodeLogic as ISubGraphPortNode;
            var definitions = dynamicNode?.GetPortDefinitions()
                              ?? subGraphNode?.InnerArguments?.GetPortDefinitions();
            var definitionsByName = new Dictionary<string, PortDefinition>(StringComparer.Ordinal);
            if (definitions != null)
                foreach (var definition in definitions)
                    definitionsByName.TryAdd(definition.Name, definition);

            var nodeType = NodeLogic.GetType();
            foreach (var (name, input) in NodeLogic.Inputs)
            {
                if (input.LocalValue != null)
                    continue;

                NodePropertyMetadata propertyMetadata;
                var separator = name.IndexOf('.');
                if (separator >= 0)
                {
                    var containerProperty = NodeTypeMetadataCache.GetProperty(nodeType, name[..separator]).Property;
                    var containerInstance = containerProperty?.GetValue(NodeLogic);
                    propertyMetadata = containerInstance is null
                        ? NodeTypeMetadataCache.MissingProperty
                        : NodeTypeMetadataCache.GetProperty(containerInstance.GetType(), name[(separator + 1)..]);
                }
                else
                {
                    propertyMetadata = NodeTypeMetadataCache.GetProperty(nodeType, name);
                }

                if (propertyMetadata.LegacyInput != null)
                    continue;

                definitionsByName.TryGetValue(name, out var definition);
                var isTextPort = dynamicNode?.DynamicPortKind == DynamicPortKind.Text && definition != null;
                var isPartOfSpeechPort =
                    dynamicNode?.DynamicPortKind == DynamicPortKind.PartOfSpeech && definition != null;
                var isUnicodeRangePort =
                    dynamicNode?.DynamicPortKind == DynamicPortKind.UnicodeRange && definition != null;
                var isVectorComponentPort =
                    dynamicNode?.DynamicPortKind == DynamicPortKind.VectorComponents && definition != null;

                var controlAttribute = propertyMetadata.Control
                                       ?? (isUnicodeRangePort ? new UnicodeRangeStylePortControlAttribute() : null)
                                       ?? (isPartOfSpeechPort ? new OptionalTextStylePortControlAttribute() : null)
                                       ?? (isTextPort ? new TextPortControlAttribute() : null)
                                       ?? (isVectorComponentPort
                                           ? new NumberPortControlAttribute { Min = -100000, Max = 100000, Default = 0f }
                                           : null)
                                       ?? (subGraphNode != null
                                           ? CreateSubGraphControlAttribute(input.ValueType)
                                           : null);
                if (controlAttribute?.GetDefaultValue() is { } defaultValue)
                    _graph.SetInputValueWithoutCommit(Id, name, defaultValue);
            }
        }
    }

    public void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;

        UnsubscribeEvaluationStateChanged();
        NodeLogic.NeedToReinitializeInputPorts -= _needToReinitializeInputPortsHandler;

        if (_outputPorts != null)
            foreach (var port in _outputPorts)
                port.DetachEndpointState();
        if (_inputPorts != null)
            foreach (var port in _inputPorts)
                port.DetachEndpointState();
        if (_subGraphs != null)
            foreach (var subGraph in _subGraphs)
                subGraph.Dispose();

        var hadViewData = _viewDataCreated;
        _inputPorts = null;
        _outputPorts = null;
        _subGraphs = null;
        _viewDataCreated = false;
        if (hadViewData)
            OnPropertyChanged(nameof(IsViewDataCreated));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void RefreshOutputPreviews()
    {
        lock (_graph.GraphLock)
        {
            if (_isDisposed) return;
            if (_outputPorts == null)
                return;

            foreach (var portViewModel in _outputPorts)
                if (NodeLogic.Outputs.TryGetValue(portViewModel.Name, out var output))
                {
                    var hasValue = output.TryGetCachedValue(out var value);
                    output.TryGetCachedPreview(out var preview);
                    portViewModel.UpdateOutputPreview(hasValue, value, preview);
                }
                else
                {
                    portViewModel.UpdateOutputPreview(false, null, null);
                }
        }
    }

    private static string FormatEvaluationDuration(TimeSpan duration)
    {
        var milliseconds = duration.TotalMilliseconds;
        return milliseconds < 1 ? "<1ms" : $"{milliseconds:F1} ms";
    }

    private void RefreshEvaluationState()
    {
        IsError = NodeLogic.HasError;

        if (_isViewActive)
            RefreshOutputPreviews();

        if (NodeLogic is PreviewNode previewNode)
        {
            var nextPreviewText = previewNode.PreviewText;
            var data = previewNode.PreviewImage;
            var currentHasPreview = previewNode.HasPreview;
            var nextPixelWidth = data?.Width ?? 0;
            var nextPixelHeight = data?.Height ?? 0;
            var previewLayoutChanged =
                PreviewText != nextPreviewText ||
                _lastHasPreview != currentHasPreview ||
                _previewPixelWidth != nextPixelWidth ||
                _previewPixelHeight != nextPixelHeight;

            // Keep virtualization metadata current even when the node has no realized view.
            // Only the WPF BitmapSource allocation is deferred until the view becomes active.
            _lastHasPreview = currentHasPreview;
            _previewPixelWidth = nextPixelWidth;
            _previewPixelHeight = nextPixelHeight;
            PreviewText = nextPreviewText;

            if (_isViewActive)
            {
                var bitmap = data is null
                    ? null
                    : BitmapSource.Create(
                        data.Width, data.Height, 96, 96, PixelFormats.Pbgra32, null, data.Pixels, data.Stride);
                bitmap?.Freeze();
                PreviewImage = bitmap;
                OnPropertyChanged(nameof(PreviewImage));
            }
            else if (PreviewImage != null)
            {
                PreviewImage = null;
                OnPropertyChanged(nameof(PreviewImage));
            }

            var hasPreviewImage = data is not null;
            if (_hasPreviewImage != hasPreviewImage)
            {
                _hasPreviewImage = hasPreviewImage;
                OnPropertyChanged(nameof(HasPreviewImage));
            }

            OnPropertyChanged(nameof(PreviewText));
            OnPropertyChanged(nameof(HasPreview));

            if (previewLayoutChanged)
            {
                InvalidateMeasuredHeight();
                InvalidateCachedPortPositions();
                OnPropertyChanged(nameof(EstimatedHeight));
            }
        }

        OnPropertyChanged(nameof(IsSlow));
        OnPropertyChanged(nameof(ToolTipText));
    }

    /// <summary>
    ///     端子の追加・編集ダイアログに渡す設定。種類ごとの専用の設定がないノードは null（既定の設定を使う）。
    /// </summary>
    internal PortEditOptions? GetPortEditOptions()
    {
        return NodeLogic is IPortDefinitionNode { DynamicPortKind: var kind }
            ? kind switch
            {
                DynamicPortKind.UnicodeRange => PortEditOptions.UnicodeRanges,
                DynamicPortKind.PartOfSpeech => PortEditOptions.PartsOfSpeech,
                DynamicPortKind.VectorComponents when NodeLogic is IPortDefinitionNode
                {
                    DynamicPortsAreOutputs: true
                } => PortEditOptions.VectorComponentOutputs,
                DynamicPortKind.VectorComponents => PortEditOptions.VectorComponents,
                _ => null
            }
            : null;
    }

    /// <summary>
    ///     端子の再構築要求は必ず後続のディスパッチャー処理へ回す。要求は値のバインディング更新
    ///     （レイアウト中のテンプレート適用を含む）から同期的に届くことがあり、その場で InputPorts を
    ///     書き換えると、測定中の StackPanel の子要素が消えて ArgumentOutOfRangeException になる。
    ///     処理が走る時点でこの VM が GraphViewModel に作り直されていた場合は、同じ NodeLogic の現在の VM へ渡す。
    /// </summary>
    private void QueueReinitializeInputPorts(object? sender, NeedToReinitializeInputPortsEvent @event)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null)
        {
            HandleNeedToReinitializeInputPorts(sender, @event);
            return;
        }

        dispatcher.BeginInvoke(new Action(() =>
        {
            var target = _isDisposed
                ? _graphViewModel.Nodes.FirstOrDefault(n => n.Id == Id && ReferenceEquals(n.NodeLogic, NodeLogic))
                : this;
            target?.HandleNeedToReinitializeInputPorts(sender, @event);
        }));
    }

    /// <summary>
    ///     NodeLogic が同一で、表示中の端子構成が現在の NodeLogic と一致している場合のみ true。
    /// </summary>
    internal bool IsBackedBy(NodeLogic node)
    {
        // An unrealized node has no editor port metadata to become stale. Structural
        // change notifications force that node through the full rebind path when needed.
        return ReferenceEquals(NodeLogic, node) &&
               (!_viewDataCreated || _portSignature == CreatePortSignature(node));
    }

    private static string CreatePortSignature(NodeLogic node)
    {
        try
        {
            var subGraphNode = node as ISubGraphPortNode;
            return CreatePortSignature(
                node,
                (node as IPortDefinitionNode)?.GetPortDefinitions(),
                subGraphNode?.InnerArguments?.GetPortDefinitions(),
                subGraphNode?.InnerReturn?.GetPortDefinitions());
        }
        catch (Exception ex) when (!ExceptionPolicy.IsFatal(ex))
        {
            return Guid.NewGuid().ToString();
        }
    }

    private static string CreatePortSignature(
        NodeLogic node,
        PortDefinition[]? dynamicDefinitions,
        PortDefinition[]? innerArgumentDefinitions,
        PortDefinition[]? innerReturnDefinitions)
    {
        try
        {
            var builder = new StringBuilder();
            foreach (var (name, port) in node.Inputs)
                builder.Append(name).Append(':').Append(RuntimeHelpers.GetHashCode(port.ValueType)).Append(':')
                    .Append(port.Context?.Provider).Append(':').Append(port.Context?.Payload).Append(';');
            builder.Append('|');
            foreach (var (name, port) in node.Outputs)
                builder.Append(name).Append(':').Append(RuntimeHelpers.GetHashCode(port.ValueType)).Append(':')
                    .Append(port.Context?.Provider).Append(':').Append(port.Context?.Payload).Append(';');
            builder.Append('|');

            AppendDefinitions(builder, dynamicDefinitions);
            AppendDefinitions(builder, innerArgumentDefinitions);
            AppendDefinitions(builder, innerReturnDefinitions);
            builder.Append('|');

            foreach (var (name, subGraph) in node.SubGraphs)
                builder.Append(name).Append(':').Append(RuntimeHelpers.GetHashCode(subGraph)).Append(';');
            return builder.ToString();
        }
        catch (Exception ex) when (!ExceptionPolicy.IsFatal(ex))
        {
            // 別スレッドが Inputs を書き換えている最中などで読み取れない場合は、再利用せず作り直す側に倒す。
            return Guid.NewGuid().ToString();
        }
    }

    private static void AppendDefinitions(StringBuilder builder, PortDefinition[]? definitions)
    {
        builder.Append('[');
        if (definitions != null)
            foreach (var definition in definitions)
                builder.Append(definition.Name).Append(':')
                    .Append(RuntimeHelpers.GetHashCode(definition.ValueType)).Append(':')
                    .Append(definition.GetDisplayLabel()).Append(':')
                    .Append(definition.IsCustom).Append(':')
                    .Append(definition.Settings).Append(':')
                    .Append(definition.Context?.Provider).Append(':')
                    .Append(definition.Context?.Payload).Append(';');
        builder.Append(']');
    }

    private void HandleNeedToReinitializeInputPorts(object? sender, NeedToReinitializeInputPortsEvent @event)
    {
        lock (_graph.GraphLock)
        {
            if (_isDisposed) return;
            var releaseViewDataAfterUpdate = !_isViewActive;
            var logic = (NodeLogic)sender!;
            InvalidateMeasuredSize();

            var dynamicProperty = NodeTypeMetadataCache.GetProperty(
                logic.GetType(), @event.PropName).InputPort;
            var usesDynamicContainer = dynamicProperty?.IsDynamic == true;
            if (logic is IPortDefinitionNode { DynamicPortKind: not DynamicPortKind.Default } &&
                !usesDynamicContainer)
            {
                // 先に新しい端子を作り切ってから差し替える。途中で例外が出ても InputPorts が空のまま残らない。
                var inputDefinitions = (logic as IPortDefinitionNode)?.GetPortDefinitions()
                                       ?? (logic as ISubGraphPortNode)?.InnerArguments?.GetPortDefinitions();
                var newPorts = CreateInputPorts(logic, _graph, inputDefinitions).ToList();
                InputPorts.Clear();
                foreach (var portVm in newPorts)
                    InputPorts.Add(portVm);
                foreach (var portVm in InputPorts)
                    portVm.ApplyDefaultToGraph();
                _portSignature = CreatePortSignature(logic);
                _graph.OnGraphChanged(new ConnectionChangedEventArgs(null, null, Id, null));
                if (releaseViewDataAfterUpdate)
                    ReleaseViewData();
                return;
            }

            var savedConnections = InputPorts
                .Select(portVm => new
                {
                    portVm.Name,
                    ControlAttributeType = portVm.ControlAttribute?.ControlType,
                    EditorAttributeType = portVm.EditorAttribute?.GetType(),
                    Connections = _graph.Connections
                        .Where(c => c.ToId == Id && c.ToPort == portVm.Name)
                        .Select(c => new { c.FromId, c.FromPort })
                        .ToList(),
                    LocalValue = logic.Inputs.TryGetValue(portVm.Name, out var oldPort)
                        ? oldPort.LocalValue
                        : null
                }).ToList();

            var prefix = @event.PropName + ".";
            var newSubPortNames = @event.NewContainer.GetType()
                .GetProperties()
                .Where(p => Attribute.IsDefined(p, typeof(InputPortAttribute)))
                .Select(p => prefix + p.Name)
                .ToHashSet();

            foreach (var port in savedConnections)
            {
                if (!port.Name.StartsWith(prefix)) continue;
                if (newSubPortNames.Contains(port.Name)) continue;
                foreach (var conn in port.Connections)
                    _graph.DisconnectSilently(conn.FromId, conn.FromPort, Id, port.Name);
            }

            logic.SwapDynamicContainer(@event.PropName, @event.NewContainer);

            var inputDefinitions = (logic as IPortDefinitionNode)?.GetPortDefinitions()
                                   ?? (logic as ISubGraphPortNode)?.InnerArguments?.GetPortDefinitions();
            var rebuiltPorts = CreateInputPorts(logic, _graph, inputDefinitions).ToList();
            InputPorts.Clear();
            foreach (var portVm in rebuiltPorts)
                InputPorts.Add(portVm);

            var newPortsByName = InputPorts.ToDictionary(p => p.Name);
            foreach (var saved in savedConnections)
            {
                if (!newPortsByName.TryGetValue(saved.Name, out var newPortVm)) continue;
                if (newPortVm.ControlAttribute?.ControlType != saved.ControlAttributeType) continue;
                if (newPortVm.EditorAttribute?.GetType() != saved.EditorAttributeType) continue;

                if (saved.Connections.Count > 0)
                {
                    foreach (var conn in saved.Connections)
                        _graph.Connect(conn.FromId, conn.FromPort, Id, saved.Name);
                }
                else if (saved.Name.StartsWith(prefix))
                {
                    var subName = saved.Name[prefix.Length..];
                    var restoreValue = saved.LocalValue
                                       ?? @event.NewContainer.GetType().GetProperty(subName)
                                           ?.GetValue(@event.NewContainer);
                    _graph.SetInputValueWithoutCommit(Id, saved.Name, restoreValue);
                }
            }

            foreach (var portVm in InputPorts)
                portVm.ApplyDefaultToGraph();

            _portSignature = CreatePortSignature(logic);
            _graph.OnGraphChanged(new ConnectionChangedEventArgs(null, null, Id, null));
            if (releaseViewDataAfterUpdate)
                ReleaseViewData();
        }
    }

    internal PortDefinition[] GetArgumentPortDefinitions()
    {
        return NodeLogic switch
        {
            ArgumentsNode argumentsNode => argumentsNode.GetPortDefinitions(),
            IPortDefinitionNode dynamicNode when NodeLogic is not ReturnNode => dynamicNode.GetPortDefinitions(),
            _ => []
        };
    }

    internal PortDefinition[] GetSubGraphPortDefinitions(bool outputs)
    {
        if (NodeLogic is not ISubGraphPortNode node) return [];
        return (outputs ? node.InnerReturn?.GetPortDefinitions() : node.InnerArguments?.GetPortDefinitions()) ?? [];
    }

    internal void ApplySubGraphPorts(bool outputs, PortDefinition[] definitions)
    {
        _graphViewModel.ApplySubGraphPorts(Id, outputs, definitions);
    }

    internal void ApplyArgumentPorts(PortDefinition[] definitions)
    {
        _graphViewModel.ApplyArgumentPorts(Id, definitions);
    }

    public event EventHandler? EditArgumentPortsRequested;

    public void CommitPosition()
    {
        _graph.SetVisualState(Id, _x, _y);
    }

    private IEnumerable<PortViewModel> CreateInputPorts(
        NodeLogic node,
        NodeGraph graph,
        PortDefinition[]? definitions)
    {
        var dynamicNode = node as IPortDefinitionNode;
        var subGraphNode = node as ISubGraphPortNode;
        var definitionsByName = new Dictionary<string, PortDefinition>(StringComparer.Ordinal);
        if (definitions != null)
            foreach (var definition in definitions)
                definitionsByName.TryAdd(definition.Name, definition);

        var nodeType = node.GetType();
        var orderedPorts = node.Inputs.Keys.Select(name =>
        {
            object? editorPropertyOwner = node;
            NodePropertyMetadata propertyMetadata;
            (int, int) order;
            var separator = name.IndexOf('.');
            if (separator >= 0)
            {
                var containerProperty = NodeTypeMetadataCache.GetProperty(nodeType, name[..separator]).Property;
                var containerInstance = containerProperty?.GetValue(node);
                if (containerInstance == null)
                {
                    propertyMetadata = NodeTypeMetadataCache.MissingProperty;
                    order = (containerProperty?.MetadataToken ?? 0, 0);
                }
                else
                {
                    editorPropertyOwner = containerInstance;
                    propertyMetadata = NodeTypeMetadataCache.GetProperty(
                        containerInstance.GetType(), name[(separator + 1)..]);
                    order = (containerProperty?.MetadataToken ?? 0, propertyMetadata.Property?.MetadataToken ?? 0);
                }
            }
            else
            {
                propertyMetadata = NodeTypeMetadataCache.GetProperty(nodeType, name);
                order = (0, 0);
            }

            return (Name: name, Metadata: propertyMetadata, EditorPropertyOwner: editorPropertyOwner, Order: order);
        }).OrderBy(item => item.Order);

        foreach (var item in orderedPorts)
        {
            var name = item.Name;
            var port = node.Inputs[name];
            var metadata = item.Metadata;
            var prop = metadata.Property;
            var editorPropertyOwner = item.EditorPropertyOwner;
            definitionsByName.TryGetValue(name, out var definition);
            var isTextPort = dynamicNode?.DynamicPortKind == DynamicPortKind.Text && definition != null;
            var isPartOfSpeechPort =
                dynamicNode?.DynamicPortKind == DynamicPortKind.PartOfSpeech && definition != null;
            var isUnicodeRangePort =
                dynamicNode?.DynamicPortKind == DynamicPortKind.UnicodeRange && definition != null;
            var isVectorComponentPort =
                dynamicNode?.DynamicPortKind == DynamicPortKind.VectorComponents && definition != null;

            if (metadata.LegacyInput != null)
                continue;

            var portAttr = metadata.InputPort;
            var portColorAttr = metadata.PortColor;
            var controlAttr = metadata.Control
                              ?? (isUnicodeRangePort ? new UnicodeRangeStylePortControlAttribute() : null)
                              ?? (isPartOfSpeechPort ? new OptionalTextStylePortControlAttribute() : null)
                              ?? (isTextPort ? new TextPortControlAttribute() : null)
                              ?? (isVectorComponentPort
                                  ? new NumberPortControlAttribute { Min = -100000, Max = 100000, Default = 0f }
                                  : null)
                              ?? (subGraphNode != null
                                  ? CreateSubGraphControlAttribute(port.ValueType)
                                  : null);
            var editorAttr = controlAttr == null ? metadata.Editor : null;

            yield return new PortViewModel(
                name,
                isVectorComponentPort
                    ? definition!.GetDisplayLabel()
                    : portAttr?.GetLabel() ?? definition?.GetDisplayLabel() ?? name,
                isVectorComponentPort
                    ? TextNode.VectorComponentDescription
                    : portAttr?.GetDescription() ?? (isTextPort ? TextNode.TextDescription :
                        isPartOfSpeechPort ? PartOfSpeechPortSettings.Describe(definition!) :
                        isUnicodeRangePort ? UnicodeRangePortSettings.Describe(definition!) : ""),
                portColorAttr?.Color ?? (isTextPort || isPartOfSpeechPort || isVectorComponentPort
                    ? nameof(Colors.DarkOrange)
                    : subGraphNode != null
                        ? GetSubGraphPortColor(port.ValueType)
                        : nameof(Colors.SlateGray)),
                port.ValueType,
                PortDirection.Input,
                controlAttr,
                editorAttr,
                editorPropertyOwner,
                prop,
                _graphViewModel.EditorInfo,
                graph,
                node.Id,
                port.Context
            );
        }
    }

    private static PropertyControlBaseAttribute? CreateSubGraphControlAttribute(Type type)
    {
        if (type == typeof(float)) return new NumberPortControlAttribute();
        if (type == typeof(int)) return new NumberPortControlAttribute { Digits = 0 };
        if (type == typeof(bool)) return new BoolPortControlAttribute();
        if (type == typeof(Color)) return new ColorPortControlAttribute();
        if (type == typeof(string)) return new TextPortControlAttribute();
        return null;
    }

    private static string GetSubGraphPortColor(Type type)
    {
        if (type == typeof(ImageWrapper)) return nameof(Colors.CornflowerBlue);
        if (type == typeof(MaskWrapper) || type == typeof(OutlineWrapper)) return nameof(Colors.MediumPurple);
        if (type == typeof(BrushWrapper)) return nameof(Colors.LawnGreen);
        if (type == typeof(Color)) return nameof(Colors.Gold);
        if (type == typeof(bool)) return nameof(Colors.Green);
        return nameof(Colors.DarkOrange);
    }

    private IEnumerable<PortViewModel> CreateOutputPorts(
        NodeLogic node,
        NodeGraph graph,
        PortDefinition[]? argumentDefinitions)
    {
        var subGraphNode = node as ISubGraphPortNode;
        var definitionsByName = new Dictionary<string, PortDefinition>(StringComparer.Ordinal);
        if (argumentDefinitions != null)
            foreach (var definition in argumentDefinitions)
                definitionsByName.TryAdd(definition.Name, definition);

        var nodeType = node.GetType();
        foreach (var (name, port) in node.Outputs)
        {
            var metadata = NodeTypeMetadataCache.GetProperty(nodeType, name);
            var portAttr = metadata.OutputPort;
            var portColorAttr = metadata.PortColor;
            definitionsByName.TryGetValue(name, out var definition);
            var isVectorComponentPort =
                node is IPortDefinitionNode
                {
                    DynamicPortKind: DynamicPortKind.VectorComponents,
                    DynamicPortsAreOutputs: true
                } && definition != null;

            yield return new PortViewModel(
                name,
                portAttr?.GetLabel() ?? definition?.GetDisplayLabel() ?? name,
                portAttr?.GetDescription() ?? (isVectorComponentPort ? TextNode.VectorComponentDescription : ""),
                portColorAttr?.Color ?? (isVectorComponentPort
                    ? nameof(Colors.DarkOrange)
                    : subGraphNode != null
                        ? GetSubGraphPortColor(port.ValueType)
                        : nameof(Colors.SlateGray)),
                port.ValueType,
                PortDirection.Output,
                null,
                null,
                null,
                null,
                null,
                graph,
                node.Id,
                port.Context
            );
        }
    }

    private IEnumerable<SubGraphViewModel> CreateSubGraphs(NodeLogic node)
    {
        foreach (var (name, subGraph) in node.SubGraphs)
        {
            var prop = node.GetType().GetProperty(name);
            var portAttr = prop?.GetCustomAttribute<SubGraphAttribute>();

            yield return new SubGraphViewModel(
                name,
                portAttr?.GetLabel() ?? name,
                portAttr?.GetDescription() ?? "",
                subGraph
            )
            {
                OpenSubGraphCommand = new RelayCommand(() =>
                {
                    ParentEditor.OpenGraph(subGraph, name, _graphViewModel.EditorInfo);
                }),
                OnGraphChangedCommand = new RelayCommand<GraphChangedEventArgs>(args =>
                {
                    // サブグラフ内のノードに関するイベントを親グラフへ流すと、親のノード一覧に混入する。
                    if (args is null or NodeAddedEventArgs or NodeRemovedEventArgs or ValueChangedEventArgs
                        or VisualStateChangedEventArgs) return;
                    _graph.OnGraphChanged(args);
                }),
                OnGraphCommitedCommand = new RelayCommand(() => _graph.Commit())
            };
        }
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
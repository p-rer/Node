using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Numerics;
using System.Reflection;
using System.Windows;
using System.Windows.Threading;
using Newtonsoft.Json;
using Node.Editor.ViewModel;
using Node.Graph;
using Node.Graph.Events;
using Node.Graph.Port;
using Node.Graph.Snapshot;
using Node.Localize;
using Node.Nodes.Func;
using Node.ValueTypes;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.Direct2D1.Effects;
using Vortice.DXGI;
using Vortice.Mathematics;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Controls;
using YukkuriMovieMaker.Exo;
using YukkuriMovieMaker.Player.Video;
using YukkuriMovieMaker.Plugin.Effects;
using AlphaMode = Vortice.DCommon.AlphaMode;

namespace Node;

[VideoEffect(nameof(TextUi.Node), [VideoEffectCategories.Filtering], ["Node"], IsAviUtlSupported = false,
    ResourceType = typeof(TextUi))]
public sealed class NodeEffect : VideoEffectBase
{
    internal const int ArgumentSlotCount = 64;

    private readonly Animation[] _argumentSlots = Enumerable.Range(0, ArgumentSlotCount)
        .Select(_ => new Animation(0, double.MinValue, double.MaxValue))
        .ToArray();

    private readonly SharedGraphUpdateState<GraphSnapshot> _sharedUpdates;

    private readonly Dispatcher _uiDispatcher = Application.Current.Dispatcher;

    internal readonly Lock ProcessorInitializationLock = new();

    private Dictionary<string, int> _argumentAnimationSlots = new();

    private string _argumentSignature = "";

    private volatile ArgumentValueCache _argumentValueCache = new("{}", new Dictionary<string, object?>());

    private string _argumentValues = "{}";
    private GraphSnapshot _graph = new();

    private Guid _graphId = Guid.NewGuid();
    private string? _graphName;
    private int? _graphOrder;

    public NodeEffect()
    {
        _sharedUpdates = new(_graphId);
        GraphLibraryViewModel.Current?.Subscribe(_graphId, this);
    }

    internal int LiveGraphRevision { get; private set; }

    public override string Label => TextUi.Node;

    [Display(Name = nameof(TextUi.NodeEditor), GroupName = nameof(TextUi.Node),
        ResourceType = typeof(TextUi))]
    [OpenNodeEditor]
    public Guid GraphId
    {
        get => _graphId;
        set
        {
            var oldId = _graphId;
            if (oldId == value) return;
            _sharedUpdates.Reset(value);
            Set(ref _graphId, value);

            var library = GraphLibraryViewModel.Current;
            library?.Unsubscribe(oldId, this);
            library?.Subscribe(value, this);

            // 旧グラフの名前・順序を新しいグラフへ持ち越さない。
            if (library != null && library.TryGetEntry(value, out var entry))
                ApplyLibraryMetadata(entry.Name, entry.Order);
            else
                ApplyLibraryMetadata(null, null);
        }
    }

    [Display(Name = nameof(TextUi.ArgumentValues), GroupName = nameof(TextUi.Node),
        ResourceType = typeof(TextUi))]
    [ArgumentsEditor]
    public string ArgumentValues
    {
        get => _argumentValues;
        set => Set(ref _argumentValues, value ?? "{}");
    }

    public Dictionary<string, int> ArgumentAnimationSlots
    {
        get => _argumentAnimationSlots;
        set => _argumentAnimationSlots = value ?? new Dictionary<string, int>();
    }

    public Animation ArgumentSlot00 => _argumentSlots[0];
    public Animation ArgumentSlot01 => _argumentSlots[1];
    public Animation ArgumentSlot02 => _argumentSlots[2];
    public Animation ArgumentSlot03 => _argumentSlots[3];
    public Animation ArgumentSlot04 => _argumentSlots[4];
    public Animation ArgumentSlot05 => _argumentSlots[5];
    public Animation ArgumentSlot06 => _argumentSlots[6];
    public Animation ArgumentSlot07 => _argumentSlots[7];
    public Animation ArgumentSlot08 => _argumentSlots[8];
    public Animation ArgumentSlot09 => _argumentSlots[9];
    public Animation ArgumentSlot10 => _argumentSlots[10];
    public Animation ArgumentSlot11 => _argumentSlots[11];
    public Animation ArgumentSlot12 => _argumentSlots[12];
    public Animation ArgumentSlot13 => _argumentSlots[13];
    public Animation ArgumentSlot14 => _argumentSlots[14];
    public Animation ArgumentSlot15 => _argumentSlots[15];
    public Animation ArgumentSlot16 => _argumentSlots[16];
    public Animation ArgumentSlot17 => _argumentSlots[17];
    public Animation ArgumentSlot18 => _argumentSlots[18];
    public Animation ArgumentSlot19 => _argumentSlots[19];
    public Animation ArgumentSlot20 => _argumentSlots[20];
    public Animation ArgumentSlot21 => _argumentSlots[21];
    public Animation ArgumentSlot22 => _argumentSlots[22];
    public Animation ArgumentSlot23 => _argumentSlots[23];
    public Animation ArgumentSlot24 => _argumentSlots[24];
    public Animation ArgumentSlot25 => _argumentSlots[25];
    public Animation ArgumentSlot26 => _argumentSlots[26];
    public Animation ArgumentSlot27 => _argumentSlots[27];
    public Animation ArgumentSlot28 => _argumentSlots[28];
    public Animation ArgumentSlot29 => _argumentSlots[29];
    public Animation ArgumentSlot30 => _argumentSlots[30];
    public Animation ArgumentSlot31 => _argumentSlots[31];
    public Animation ArgumentSlot32 => _argumentSlots[32];
    public Animation ArgumentSlot33 => _argumentSlots[33];
    public Animation ArgumentSlot34 => _argumentSlots[34];
    public Animation ArgumentSlot35 => _argumentSlots[35];
    public Animation ArgumentSlot36 => _argumentSlots[36];
    public Animation ArgumentSlot37 => _argumentSlots[37];
    public Animation ArgumentSlot38 => _argumentSlots[38];
    public Animation ArgumentSlot39 => _argumentSlots[39];
    public Animation ArgumentSlot40 => _argumentSlots[40];
    public Animation ArgumentSlot41 => _argumentSlots[41];
    public Animation ArgumentSlot42 => _argumentSlots[42];
    public Animation ArgumentSlot43 => _argumentSlots[43];
    public Animation ArgumentSlot44 => _argumentSlots[44];
    public Animation ArgumentSlot45 => _argumentSlots[45];
    public Animation ArgumentSlot46 => _argumentSlots[46];
    public Animation ArgumentSlot47 => _argumentSlots[47];
    public Animation ArgumentSlot48 => _argumentSlots[48];
    public Animation ArgumentSlot49 => _argumentSlots[49];
    public Animation ArgumentSlot50 => _argumentSlots[50];
    public Animation ArgumentSlot51 => _argumentSlots[51];
    public Animation ArgumentSlot52 => _argumentSlots[52];
    public Animation ArgumentSlot53 => _argumentSlots[53];
    public Animation ArgumentSlot54 => _argumentSlots[54];
    public Animation ArgumentSlot55 => _argumentSlots[55];
    public Animation ArgumentSlot56 => _argumentSlots[56];
    public Animation ArgumentSlot57 => _argumentSlots[57];
    public Animation ArgumentSlot58 => _argumentSlots[58];
    public Animation ArgumentSlot59 => _argumentSlots[59];
    public Animation ArgumentSlot60 => _argumentSlots[60];
    public Animation ArgumentSlot61 => _argumentSlots[61];
    public Animation ArgumentSlot62 => _argumentSlots[62];
    public Animation ArgumentSlot63 => _argumentSlots[63];

    public GraphSnapshot Graph
    {
        get => _graph;
        set
        {
            _sharedUpdates.Reset(GraphId);
            Set(ref _graph, value);
            NotifyArgumentDefinitionsIfChanged();
            ApplyToInternalGraph(value);
            GraphLibraryViewModel.Current?.PropagateChange(GraphId, this, value);
            AdoptLibraryMetadataIfMissing();
        }
    }

    /// <summary>
    ///     共有グラフライブラリのエントリー名。ライブラリ本体は ToolState に保存されるが、YMM4 は
    ///     ツールの非表示中は直近に破棄した時点の状態しか保存しない。確実にプロジェクトへ残すため、
    ///     参照するエフェクトのプロパティとしても保存し、読み込み時にライブラリへ復元する。
    ///     GraphId より後に復元されることを前提とする（宣言順）。
    /// </summary>
    public string? GraphName
    {
        get => _graphName;
        set
        {
            if (_graphName == value) return;
            SetWithoutUndoRedo(ref _graphName, value);
            GraphLibraryViewModel.Current?.RestoreEntryMetadata(GraphId, value, null);
        }
    }

    /// <summary>共有グラフライブラリ内の並び順。GraphName と同じ理由でエフェクトに保存する。</summary>
    public int? GraphOrder
    {
        get => _graphOrder;
        set
        {
            if (_graphOrder == value) return;
            SetWithoutUndoRedo(ref _graphOrder, value);
            GraphLibraryViewModel.Current?.RestoreEntryMetadata(GraphId, null, value);
        }
    }

    public GraphSnapshot InternalGraphSnapshot
    {
        get => _graph;
        set
        {
            _sharedUpdates.Reset(GraphId);
            Set(ref _graph, value, nameof(Graph));
            NotifyArgumentDefinitionsIfChanged();
            GraphLibraryViewModel.Current?.PropagateChange(GraphId, this, value);
        }
    }

    [JsonIgnore]
    internal NodeGraph? InternalGraph
    {
        get;
        set
        {
            if (field != null)
            {
                UnSubscribeChildUndoRedoable(field.PreviewNotifier);
                field.SynchronizeBeforeEdit = null;
            }

            field = value;
            if (field != null)
            {
                SubscribeChildUndoRedoable(field.PreviewNotifier);
                field.SynchronizeBeforeEdit = SynchronizePendingBeforeEdit;
            }
        }
    }

    public event EventHandler? ArgumentDefinitionsChanged;

    private IEnumerable<PortDefinitionSnapshot> EnumerateCustomArgumentSnapshots()
    {
        return _graph.Nodes
            .SelectMany(node => node.PortDefinitions.Values)
            .Where(definition => definition.IsCustom)
            .DistinctBy(definition => definition.Name);
    }

    internal PortDefinition[] GetCustomArgumentDefinitions()
    {
        return EnumerateCustomArgumentSnapshots()
            .Select(definition => definition.ToDefinition())
            .ToArray();
    }

    private Dictionary<string, object?> GetArgumentValueMap()
    {
        var json = _argumentValues;
        var cache = _argumentValueCache;
        if (ReferenceEquals(cache.Json, json)) return cache.Values;

        Dictionary<string, object?> values;
        try
        {
            values = JsonConvert.DeserializeObject<Dictionary<string, object?>>(json) ?? new();
        }
        catch (JsonException)
        {
            values = new Dictionary<string, object?>();
        }

        _argumentValueCache = new ArgumentValueCache(json, values);
        return values;
    }

    internal object? GetArgumentStorageValue(string name)
    {
        return GetArgumentValueMap().GetValueOrDefault(name);
    }

    internal void SetArgumentStorageValue(string name, object storageValue)
    {
        var values = new Dictionary<string, object?>(GetArgumentValueMap()) { [name] = storageValue };
        ArgumentValues = JsonConvert.SerializeObject(values);
    }

    internal int? EnsureArgumentSlot(string name, IEnumerable<string> liveNames)
    {
        var current = _argumentAnimationSlots;
        if (current.TryGetValue(name, out var existing)) return existing;

        var live = liveNames.ToHashSet();
        var next = current.Where(pair => live.Contains(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value);
        for (var index = 0; index < ArgumentSlotCount; index++)
        {
            if (next.ContainsValue(index)) continue;

            next[name] = index;
            _argumentAnimationSlots = next;
            return index;
        }

        return null;
    }

    internal static System.Reflection.PropertyInfo GetArgumentSlotProperty(int slot)
    {
        return typeof(NodeEffect).GetProperty($"ArgumentSlot{slot:00}")!;
    }

    internal object? ResolveArgumentValue(PortDefinition definition, EffectDescription description)
    {
        if (!ArgumentPortKinds.TryGetKind(definition.ValueType, out var kind)) return null;

        if (kind == ArgumentPortKind.Number)
        {
            if (!_argumentAnimationSlots.TryGetValue(definition.Name, out var slot) ||
                slot < 0 || slot >= ArgumentSlotCount)
                return ArgumentPortKinds.ToPortValue(kind, definition.DefaultValue);

            var value = _argumentSlots[slot].GetValue(
                description.ItemPosition.Frame, description.ItemDuration.Frame, description.FPS);
            return (float)value;
        }

        var stored = GetArgumentValueMap().GetValueOrDefault(definition.Name);
        return ArgumentPortKinds.ToPortValue(kind, stored ?? definition.DefaultValue);
    }

    private void NotifyArgumentDefinitionsIfChanged()
    {
        var signature = string.Join('|',
            EnumerateCustomArgumentSnapshots().Select(d => $"{d.Name}:{d.TypeName}:{d.Label}"));
        if (signature == _argumentSignature) return;

        _argumentSignature = signature;
        if (_uiDispatcher.CheckAccess())
            ArgumentDefinitionsChanged?.Invoke(this, EventArgs.Empty);
        else
            _uiDispatcher.BeginInvoke(() => ArgumentDefinitionsChanged?.Invoke(this, EventArgs.Empty));
    }

    private void ApplyToInternalGraph(GraphSnapshot value)
    {
        if (InternalGraph is null) return;
        var tempGraph = Serializer.Restore(value);
        lock (InternalGraph.GraphLock)
        {
            InternalGraph.UpdateGraph(tempGraph);
            LiveGraphRevision++;
        }

        InvokeGraphUpdated();
    }

    // ライブラリ側の名前・順序をこのエフェクトの保存対象へ反映する。ライブラリへは書き戻さない。
    internal void ApplyLibraryMetadata(string? name, int? order)
    {
        // 名前・順序はライブラリ側の状態の写しなので、Undo履歴には積まない。
        if (_graphName != name) SetWithoutUndoRedo(ref _graphName, name, nameof(GraphName));
        if (_graphOrder != order) SetWithoutUndoRedo(ref _graphOrder, order, nameof(GraphOrder));
    }

    private void AdoptLibraryMetadataIfMissing()
    {
        if (_graphName != null) return;
        if (GraphLibraryViewModel.Current is { } library && library.TryGetEntry(GraphId, out var entry))
            ApplyLibraryMetadata(entry.Name, entry.Order);
    }

    internal SharedGraphUpdateState<GraphSnapshot>.Stamp CaptureGraphStamp() => _sharedUpdates.BeginSave();

    internal bool TryCommitSnapshot(NodeGraph graph, SharedGraphUpdateState<GraphSnapshot>.Stamp stamp,
        GraphSnapshot snapshot)
    {
        if (!_uiDispatcher.CheckAccess())
        {
            _uiDispatcher.BeginInvoke(() => TryCommitSnapshot(graph, stamp, snapshot));
            return false;
        }

        lock (graph.GraphLock)
        {
            if (!ReferenceEquals(InternalGraph, graph) || !_sharedUpdates.IsCurrent(stamp)) return false;
            InternalGraphSnapshot = snapshot;
            return true;
        }
    }

    internal void ApplyExternalGraphUpdate(Guid graphId, GraphSnapshot snapshot)
    {
        if (!_sharedUpdates.Queue(graphId, snapshot)) return;
        _graph = snapshot;
        NotifyArgumentDefinitionsIfChanged();
        // Apply even when playback is stopped or this effect has no processor.
        _uiDispatcher.BeginInvoke(() =>
        {
            if (InternalGraph is not { } graph) return;
            lock (graph.GraphLock) ApplyPendingExternalUpdateLocked();
        });
    }

    private void SynchronizePendingBeforeEdit()
    {
        if (InternalGraph is not { } graph) return;
        lock (graph.GraphLock) ApplyPendingExternalUpdateLocked();
    }

    internal bool ApplyPendingExternalUpdateLocked()
    {
        if (InternalGraph is null) return false;
        var pending = _sharedUpdates.TakePending(GraphId);
        if (pending is null) return false;

        var tempGraph = Serializer.Restore(pending);
        InternalGraph.UpdateGraph(tempGraph);
        LiveGraphRevision++;
        // Never invoke UI handlers synchronously while holding the render lock.
        _uiDispatcher.BeginInvoke(InvokeGraphUpdated);
        return true;
    }

    public void SwitchGraph(Guid newGraphId)
    {
        if (GraphId == newGraphId) return;

        var library = GraphLibraryViewModel.Current;
        var snapshot = library != null && library.TryGetSnapshot(newGraphId, out var s)
            ? s
            : new GraphSnapshot();

        GraphId = newGraphId;
        Graph = snapshot;
    }

    public event EventHandler? GraphUpdated;

    internal void InvokeGraphUpdated()
    {
        if (_uiDispatcher.CheckAccess())
            GraphUpdated?.Invoke(this, EventArgs.Empty);
        else
            _uiDispatcher.BeginInvoke(() => GraphUpdated?.Invoke(this, EventArgs.Empty));
    }

    protected override IEnumerable<IAnimatable> GetAnimatables()
    {
        return _argumentSlots;
    }

    public override IEnumerable<string> CreateExoVideoFilters(int keyFrameIndex,
        ExoOutputDescription exoOutputDescription)
    {
        return [""];
    }

    public override IVideoEffectProcessor CreateVideoEffect(IGraphicsDevicesAndContext devices)
    {
        return new Processor(devices, this);
    }

    private static bool IsFileSelectorProperty(PropertyInfo prop)
    {
        return Attribute.IsDefined(prop, typeof(FileSelectorAttribute)) ||
               prop.GetCustomAttributes(true)
                   .Any(attr => attr is PropertyEditorAttribute2 &&
                                attr.GetType().Name.Contains("FileSelector", StringComparison.Ordinal));
    }

    private static IEnumerable<(InputPort Port, string Path)> EnumerateFilePathPorts(NodeGraph graph)
    {
        foreach (var node in graph.Nodes.Values)
        {
            foreach (var entry in EnumerateFilePathPorts(node))
                yield return entry;

            foreach (var entry in node.SubGraphs.Values.SelectMany(EnumerateFilePathPorts))
                yield return entry;
        }
    }

    private static IEnumerable<(InputPort Port, string Path)> EnumerateFilePathPorts(NodeLogic node)
    {
        foreach (var prop in node.GetType().GetProperties())
        {
            if (IsFileSelectorProperty(prop))
            {
                if (node.Inputs.TryGetValue(prop.Name, out var port) &&
                    port.LocalValue is string { Length: > 0 } path)
                    yield return (port, path);
                continue;
            }

            if (!typeof(InputsContainer).IsAssignableFrom(prop.PropertyType)) continue;
            if (prop.GetValue(node) is not InputsContainer container) continue;

            foreach (var subProp in container.GetType().GetProperties())
            {
                if (!IsFileSelectorProperty(subProp)) continue;
                var key = $"{prop.Name}.{subProp.Name}";
                if (!node.Inputs.TryGetValue(key, out var port)) continue;
                if (port.LocalValue is string { Length: > 0 } path)
                    yield return (port, path);
            }
        }
    }

    public override IEnumerable<string> GetFiles()
    {
        if (InternalGraph is not null)
            return EnumerateFilePathPorts(InternalGraph)
                .Select(p => p.Path)
                .Distinct()
                .ToList();

        try
        {
            var tempGraph = Serializer.Restore(Graph);
            try
            {
                return EnumerateFilePathPorts(tempGraph)
                    .Select(p => p.Path)
                    .Distinct()
                    .ToList();
            }
            finally
            {
                foreach (var node in tempGraph.Nodes.Values)
                    node.Dispose();
            }
        }
        catch (Exception)
        {
            return base.GetFiles();
        }
    }

    public override void ReplaceFile(string from, string to)
    {
        if (InternalGraph is null)
        {
            try
            {
                var tempGraph = Serializer.Restore(Graph);
                try
                {
                    var savedMatches = EnumerateFilePathPorts(tempGraph)
                        .Where(p => p.Path == from)
                        .ToList();

                    if (savedMatches.Count == 0)
                        return;

                    foreach (var match in savedMatches)
                        match.Port.SetValue(to);

                    Graph = Serializer.Create(tempGraph);
                }
                finally
                {
                    foreach (var node in tempGraph.Nodes.Values)
                        node.Dispose();
                }
            }
            catch (Exception)
            {
                base.ReplaceFile(from, to);
            }

            return;
        }

        var matches = EnumerateFilePathPorts(InternalGraph)
            .Where(p => p.Path == from)
            .ToList();

        if (matches.Count == 0)
            return;

        InternalGraph.BeginEdit();
        try
        {
            foreach (var match in matches)
                match.Port.SetValue(to);
        }
        finally
        {
            InternalGraph.EndEdit();
        }
    }

    private sealed record ArgumentValueCache(string Json, Dictionary<string, object?> Values);
}

public sealed class Processor : IVideoEffectProcessor
{
    private readonly IGraphicsDevicesAndContext _devices;
    private readonly NodeEffect _nodeEffect;
    private ID2D1Image? _affineOutput;

    private AffineTransform2D? _affineTransform;
    private ID2D1Bitmap1? _blankBitmap;

    private ID2D1Image? _currentInputImage;

    private bool _hasError;

    private volatile ArgumentsNode _inputNode = null!;
    private bool _isEvaluating;
    private int _liveGraphRevision = -1;
    private volatile Lock _lock;
    private ID2D1Image? _outputImage;
    private volatile ReturnNode _outputNode = null!;

    public Processor(IGraphicsDevicesAndContext devices, NodeEffect effect)
    {
        _devices = devices;
        _nodeEffect = effect;

        var graph = InitializeGraph();
        _lock = graph.GraphLock;

        CreateBlankBitmap();

        _nodeEffect.GraphUpdated += OnGraphUpdated;
    }

    public ID2D1Image Output => _outputImage ?? _blankBitmap!;

    public DrawDescription Update(EffectDescription effectDescription)
    {
        lock (_lock)
        {
            if (_nodeEffect.ApplyPendingExternalUpdateLocked() || _liveGraphRevision != _nodeEffect.LiveGraphRevision)
            {
                _inputNode = _nodeEffect.InternalGraph!.Nodes.Values.OfType<ArgumentsNode>().FirstOrDefault()
                             ?? _inputNode;
                _outputNode = _nodeEffect.InternalGraph.Nodes.Values.OfType<ReturnNode>().FirstOrDefault()
                              ?? _outputNode;
                _liveGraphRevision = _nodeEffect.LiveGraphRevision;
            }

            try
            {
                if (_isEvaluating)
                    return effectDescription.DrawDescription;

                _isEvaluating = true;

                if (_nodeEffect.InternalGraph == null! || _inputNode == null! || _outputNode == null!)
                    return effectDescription.DrawDescription;

                // 評価開始
                var context = new EvaluationContext(_devices, effectDescription);

                var arguments = new Dictionary<string, object?>
                {
                    ["InputImage"] = new ImageWrapper { Image = _currentInputImage },
                    ["FrameIndex"] = effectDescription.ItemPosition.Frame
                };
                foreach (var definition in _inputNode.GetPortDefinitions())
                    if (definition.IsCustom)
                        arguments[definition.Name] = _nodeEffect.ResolveArgumentValue(definition, effectDescription);

                _inputNode.InjectArguments(arguments);

                var outputDict = _outputNode.ExtractReturns(context).GetAwaiter().GetResult();
                var outputImage = (outputDict["OutputImage"] as ImageWrapper)?.Image;

                if (outputImage == null || outputImage.NativePointer == IntPtr.Zero)
                    throw new InvalidOperationException(TextUi.OutputImageIsNull);
                _devices.DeviceContext.GetImageLocalBounds(outputImage);

                _outputImage = outputImage;
                _hasError = false;

                ApplyAffineTransform(outputImage);

                return effectDescription.DrawDescription;
            }
            catch (Exception ex)
            {
                if (!_hasError) Debug.WriteLine($"[Processor] Error: {ex.Message}");

                _hasError = true;

                SetBlankImage();
                ApplyAffineTransform(_blankBitmap!);

                return effectDescription.DrawDescription;
            }
            finally
            {
                _isEvaluating = false;
            }
        }
    }

    public void SetInput(ID2D1Image? input)
    {
        lock (_lock)
        {
            _currentInputImage = input;
        }
    }

    public void ClearInput()
    {
        lock (_lock)
        {
            _currentInputImage = null;
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_nodeEffect.InternalGraph != null!)
            {
                _nodeEffect.InternalGraph.Committed -= OnGraphCommitted;
                _nodeEffect.InternalGraph.GraphChanged -= OnGraphChangedForBroadcast;
            }

            _nodeEffect.GraphUpdated -= OnGraphUpdated;

            if (_nodeEffect.InternalGraph != null)
                foreach (var node in _nodeEffect.InternalGraph.Nodes.Values)
                    node.Dispose();

            ClearInput();

            _affineTransform?.SetInput(0, null, true);
            _affineTransform?.Dispose();
            _affineTransform = null;

            _affineOutput?.Dispose();
            _affineOutput = null;
            _outputImage = null;

            _blankBitmap?.Dispose();
            _blankBitmap = null;
        }
    }

    /// <summary>
    ///     グラフの初期化。
    /// </summary>
    private NodeGraph InitializeGraph()
    {
        lock (_nodeEffect.ProcessorInitializationLock)
        {
            if (_nodeEffect.InternalGraph is { } existingGraph)
            {
                _inputNode = existingGraph.Nodes.Values.OfType<ArgumentsNode>().First();
                _outputNode = existingGraph.Nodes.Values.OfType<ReturnNode>().First();

                existingGraph.Committed -= OnGraphCommitted;
                existingGraph.Committed += OnGraphCommitted;
                existingGraph.GraphChanged -= OnGraphChangedForBroadcast;
                existingGraph.GraphChanged += OnGraphChangedForBroadcast;

                return existingGraph;
            }

            NodeGraph graph;

            if (_nodeEffect.Graph.Nodes.Count > 0)
            {
                graph = Serializer.Restore(_nodeEffect.Graph);
                _nodeEffect.InternalGraph = graph;

                _inputNode = graph.Nodes.Values.OfType<ArgumentsNode>().FirstOrDefault() ??
                             new ArgumentsNode(
                                 new PortDefinition("InputImage", typeof(ImageWrapper)),
                                 new PortDefinition("FrameIndex", typeof(int))
                             )
                             {
                                 Id = Guid.NewGuid()
                             };
                _outputNode = graph.Nodes.Values.OfType<ReturnNode>().FirstOrDefault() ??
                              new ReturnNode(
                                  new PortDefinition("OutputImage", typeof(ImageWrapper))
                              )
                              {
                                  Id = Guid.NewGuid()
                              };
            }
            else
            {
                graph = new NodeGraph();
                _nodeEffect.InternalGraph = graph;

                _inputNode = new ArgumentsNode(
                    new PortDefinition("InputImage", typeof(ImageWrapper)),
                    new PortDefinition("FrameIndex", typeof(int))
                )
                {
                    Id = Guid.NewGuid()
                };

                _outputNode = new ReturnNode(
                    new PortDefinition("OutputImage", typeof(ImageWrapper))
                )
                {
                    Id = Guid.NewGuid()
                };

                graph.AddNode(_inputNode);
                graph.AddNode(_outputNode);

                graph.SetVisualState(_inputNode.Id, 100, 100);
                graph.SetVisualState(_outputNode.Id, 500, 100);

                graph.Connect(_inputNode.Id, "InputImage", _outputNode.Id, "OutputImage");

                _nodeEffect.Graph = Serializer.Create(graph);

                _inputNode = graph.Nodes.Values.OfType<ArgumentsNode>().First();
                _outputNode = graph.Nodes.Values.OfType<ReturnNode>().First();
            }

            graph.Committed -= OnGraphCommitted;
            graph.Committed += OnGraphCommitted;
            graph.GraphChanged -= OnGraphChangedForBroadcast;
            graph.GraphChanged += OnGraphChangedForBroadcast;

            _nodeEffect.InvokeGraphUpdated();

            return graph;
        }
    }

    private void OnGraphUpdated(object? sender, EventArgs e)
    {
        var currentLock = _lock;
        lock (currentLock)
        {
            if (_nodeEffect.InternalGraph == null!) return;

            _nodeEffect.InternalGraph.Committed -= OnGraphCommitted;
            _nodeEffect.InternalGraph.Committed += OnGraphCommitted;
            _nodeEffect.InternalGraph.GraphChanged -= OnGraphChangedForBroadcast;
            _nodeEffect.InternalGraph.GraphChanged += OnGraphChangedForBroadcast;

            _inputNode = _nodeEffect.InternalGraph.Nodes.Values.OfType<ArgumentsNode>().FirstOrDefault()
                         ?? _inputNode;
            _outputNode = _nodeEffect.InternalGraph.Nodes.Values.OfType<ReturnNode>().FirstOrDefault()
                          ?? _outputNode;

            _lock = _nodeEffect.InternalGraph.GraphLock;
        }
    }

    private void OnGraphCommitted(object? sender, CommittedEventArgs e)
    {
        try
        {
            if (_nodeEffect.InternalGraph == null!) return;

            var stamp = _nodeEffect.CaptureGraphStamp();
            GraphSnapshot snapshot;
            lock (_lock)
            {
                _nodeEffect.InternalGraph.InvalidateAll();
                snapshot = Serializer.Create(_nodeEffect.InternalGraph);
            }

            _nodeEffect.TryCommitSnapshot(_nodeEffect.InternalGraph, stamp, snapshot);
        }
        catch (Exception exception)
        {
            Debug.WriteLine(exception.Message);
        }
    }

    private void OnGraphChangedForBroadcast(object? sender, GraphChangedEventArgs e)
    {
        if (e.IsInTransaction) return;
        try
        {
            if (_nodeEffect.InternalGraph == null!) return;

            var stamp = _nodeEffect.CaptureGraphStamp();
            GraphSnapshot snapshot;
            lock (_lock)
            {
                snapshot = Serializer.Create(_nodeEffect.InternalGraph);
            }

            _nodeEffect.TryCommitSnapshot(_nodeEffect.InternalGraph, stamp, snapshot);
        }
        catch (Exception exception)
        {
            Debug.WriteLine(exception.Message);
        }
    }

    private void CreateBlankBitmap()
    {
        var bitmapProperties = new BitmapProperties1(
            new PixelFormat(Format.B8G8R8A8_UNorm, AlphaMode.Premultiplied),
            96,
            96,
            BitmapOptions.Target
        );

        _blankBitmap = _devices.DeviceContext.CreateBitmap(
            new SizeI(1, 1),
            IntPtr.Zero,
            0,
            bitmapProperties
        );
    }

    private void SetBlankImage()
    {
        if (_blankBitmap == null) CreateBlankBitmap();

        var deviceContext = _devices.DeviceContext;
        var previousTarget = deviceContext.Target;
        try
        {
            deviceContext.Target = _blankBitmap;
            deviceContext.BeginDraw();
            try
            {
                deviceContext.Clear(new Color(0, 0, 0, 0));
            }
            finally
            {
                deviceContext.EndDraw();
            }
        }
        finally
        {
            deviceContext.Target = previousTarget;
        }

        _outputImage = _blankBitmap;
    }

    private void ApplyAffineTransform(ID2D1Image input)
    {
        _affineTransform ??= new AffineTransform2D(_devices.DeviceContext)
        {
            BorderMode = BorderMode.Soft,
            TransformMatrix = Matrix3x2.Identity
        };

        _affineTransform.SetInput(0, input, true);

        _affineOutput?.Dispose();
        _affineOutput = _affineTransform.Output;
        _outputImage = _affineOutput;
    }
}
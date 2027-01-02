using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Threading;
using Newtonsoft.Json;
using Node.Coordinator;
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
using Vortice.DXGI;
using Vortice.Mathematics;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Controls;
using YukkuriMovieMaker.Exo;
using YukkuriMovieMaker.Json;
using YukkuriMovieMaker.Player.Video;
using YukkuriMovieMaker.Plugin.Effects;
using AlphaMode = Vortice.DCommon.AlphaMode;

namespace Node;

[VideoEffect(nameof(TextUi.Node), [VideoEffectCategories.Filtering], ["Node"], IsAviUtlSupported = false,
    ResourceType = typeof(TextUi))]
public sealed class NodeEffect : VideoEffectBase
{
    internal const int ArgumentSlotCount = ArgumentPortKinds.MaxCustomPorts;

    private readonly Animation[] _argumentSlots = Enumerable.Range(0, ArgumentSlotCount)
        .Select(_ => new Animation(0, double.MinValue, double.MaxValue))
        .ToArray();

    private readonly ProjectSessionAffinity _sessionAffinity = new();

    // Pending operations are scoped to the shared graph, never to an effect instance.
    private readonly SharedGraphUpdateState<GraphSnapshot> _sharedUpdates;

    private readonly Dispatcher _uiDispatcher = Application.Current.Dispatcher;

    internal readonly Lock ProcessorInitializationLock = new();

    private string _argumentSignature = "";

    private volatile ArgumentValueCache _argumentValueCache = new("{}", new Dictionary<string, object?>());

    private string _argumentValues = "{}";
    private string? _coordinatorContentHash;
    private ProjectSessionId? _coordinatorProjectSession;
    private long _coordinatorRevision = -1;
    private Action<SharedGraphSnapshot>? _coordinatorSnapshotHandler;
    private int _externalUpdateDepth;
    private GraphSnapshot _graph = new();
    // Snapshot known to represent the current live NodeGraph, independent of pending external snapshots.
    private GraphSnapshot? _liveGraphSnapshot;
    private Guid? _liveGraphSnapshotGraphId;
    private Guid _graphId = Guid.NewGuid();
    private string? _graphName;
    private int? _graphOrder;
    private GraphLibraryViewModel? _projectLibrary;
    private WeakReference<object>? _projectMainViewModel;
    private SharedGraphSubscription? _sharedSubscription;

    public NodeEffect()
    {
        _sharedUpdates = new SharedGraphUpdateState<GraphSnapshot>(_graphId);
        LibrarySubscriber = new NodeEffectLibrarySubscriber(this);
    }

    internal bool IsApplyingExternalUpdate => Volatile.Read(ref _externalUpdateDepth) > 0;

    internal IGraphLibrarySubscriber LibrarySubscriber { get; }

    internal int LiveGraphRevision { get; private set; }

    public override string Label => TextUi.Node;

    public Guid GraphId
    {
        get => _graphId;
        set
        {
            if (value == Guid.Empty || _graphId == value) return;

            var oldId = _graphId;
            _sharedUpdates.Reset(value);
            ReleaseCoordinatorSubscription();
            _coordinatorRevision = -1;
            _coordinatorContentHash = null;
            Set(ref _graphId, value);

            var library = GetProjectLibrary();
            library?.Unsubscribe(oldId, this);
            library?.Subscribe(value, this);

            if (library != null && library.TryGetEntry(value, out var entry))
                ApplyLibraryMetadata(entry.Name, entry.Order, _coordinatorProjectSession);
            else
                ApplyLibraryMetadata(null, null, _coordinatorProjectSession);
        }
    }

    public string? GraphName
    {
        get => _graphName;
        set
        {
            if (_graphName == value) return;
            SetWithoutUndoRedo(ref _graphName, value);
            GetProjectLibrary()?.RestoreEntryMetadata(GraphId, value, null);
        }
    }

    public int? GraphOrder
    {
        get => _graphOrder;
        set
        {
            if (_graphOrder == value) return;
            SetWithoutUndoRedo(ref _graphOrder, value);
            GetProjectLibrary()?.RestoreEntryMetadata(GraphId, null, value);
        }
    }

    [Display(Name = nameof(TextUi.NodeEditor), GroupName = nameof(TextUi.Node),
        ResourceType = typeof(TextUi))]
    [OpenNodeEditor]
    public GraphSnapshot Graph
    {
        get => _graph;
        set
        {
            var previousLiveSnapshot = _liveGraphSnapshotGraphId == GraphId
                ? _liveGraphSnapshot ?? _graph
                : null;
            _sharedUpdates.Reset(GraphId);
            Set(ref _graph, value);
            NotifyArgumentDefinitionsIfChanged();

            // Reconcile against Coordinator before applying a YMM-provided snapshot
            // to a live graph. A Pull can replace _graph with a newer snapshot.
            if (_sharedSubscription is { IsDisposed: false } &&
                _sharedSubscription.SharedGraphId == GraphId)
                PublishGraphSnapshot(value);
            else
                EnsureCoordinatorSynchronized();

            if (ReferenceEquals(_graph, value))
            {
                Interlocked.Increment(ref _externalUpdateDepth);
                try
                {
                    ApplyToInternalGraph(value, previousLiveSnapshot);
                }
                finally
                {
                    Interlocked.Decrement(ref _externalUpdateDepth);
                }
            }

            GetProjectLibrary()?.UpdateSnapshot(GraphId, _graph);
        }
    }

    [Display(Name = nameof(TextUi.ArgumentValues), GroupName = nameof(TextUi.Node),
        ResourceType = typeof(TextUi))]
    [ArgumentsEditor]
    public string ArgumentValues
    {
        get => _argumentValues;
        set => Set(ref _argumentValues, value);
    }

    public Dictionary<string, int> ArgumentAnimationSlots { get; set; } = new();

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

    public GraphSnapshot InternalGraphSnapshot
    {
        get => _graph;
        set
        {
            _sharedUpdates.Reset(GraphId);
            Set(ref _graph, value, nameof(Graph));
            NotifyArgumentDefinitionsIfChanged();

            if (_sharedSubscription is { IsDisposed: false } &&
                _sharedSubscription.SharedGraphId == GraphId)
                PublishGraphSnapshot(value);
            else
                EnsureCoordinatorSynchronized();

            GetProjectLibrary()?.UpdateSnapshot(GraphId, _graph);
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

    ~NodeEffect()
    {
        // The coordinator subscription holds only a weak reference to this
        // effect. Release its group even when YMM4 provides no explicit
        // disposal callback for effect model objects. Finalizers must not
        // allow exceptions to escape onto the runtime finalizer thread.
        try
        {
            ReleaseCoordinatorSubscription();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[Node] Coordinator finalizer cleanup failed: {ex}");
        }
    }

    public event EventHandler? ArgumentDefinitionsChanged;

    private IEnumerable<PortDefinitionSnapshot> EnumerateCustomArgumentSnapshots()
    {
        var argumentsTypeName = typeof(ArgumentsNode).FullName;
        return _graph.Nodes
            .Where(node =>
            {
                var typeName = node.TypeName.Split(',', 2)[0].Trim();
                return typeName == argumentsTypeName;
            })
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
            values = JsonConvert.DeserializeObject<Dictionary<string, object?>>(json) ??
                     new Dictionary<string, object?>();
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
        var current = ArgumentAnimationSlots;
        if (current.TryGetValue(name, out var existing)) return existing;

        var live = liveNames.ToHashSet();
        var next = current.Where(pair => live.Contains(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value);
        for (var index = 0; index < ArgumentSlotCount; index++)
        {
            if (next.ContainsValue(index)) continue;

            next[name] = index;
            ArgumentAnimationSlots = next;
            return index;
        }

        return null;
    }

    internal static PropertyInfo GetArgumentSlotProperty(int slot)
    {
        return typeof(NodeEffect).GetProperty($"ArgumentSlot{slot:00}")!;
    }

    internal object? ResolveArgumentValue(PortDefinition definition, EffectDescription description)
    {
        if (!ArgumentPortKinds.TryGetKind(definition.ValueType, out var kind)) return null;

        if (kind == ArgumentPortKind.Number)
        {
            if (!ArgumentAnimationSlots.TryGetValue(definition.Name, out var slot) ||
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

    private void ApplyToInternalGraph(GraphSnapshot value, GraphSnapshot? previousSnapshot)
    {
        if (InternalGraph is not { } graph) return;

        TimeSpan restoreElapsed;
        TimeSpan updateElapsed;
        lock (graph.GraphLock)
        {
            var restoreStarted = Stopwatch.GetTimestamp();
            var baselineSnapshot = _liveGraphSnapshotGraphId == GraphId
                ? _liveGraphSnapshot ?? previousSnapshot
                : null;
            var tempGraph = baselineSnapshot is not null
                ? Serializer.Restore(value, graph, baselineSnapshot)
                : Serializer.Restore(value);
            restoreElapsed = Stopwatch.GetElapsedTime(restoreStarted);

            var updateStarted = Stopwatch.GetTimestamp();
            graph.UpdateGraph(tempGraph);
            updateElapsed = Stopwatch.GetElapsedTime(updateStarted);

            _liveGraphSnapshot = value;
            _liveGraphSnapshotGraphId = GraphId;
            LiveGraphRevision++;
        }

        if (restoreElapsed >= TimeSpan.FromMilliseconds(100) ||
            updateElapsed >= TimeSpan.FromMilliseconds(100))
            Debug.WriteLine(
                $"[NodeEffect] Snapshot apply: restore={restoreElapsed.TotalMilliseconds:F0} ms; " +
                $"graphUpdate={updateElapsed.TotalMilliseconds:F0} ms; nodes={graph.Nodes.Count}; connections={graph.Connections.Count}.");

        InvokeGraphUpdated();
    }

    internal SharedGraphUpdateState<GraphSnapshot>.Stamp CaptureGraphStamp()
    {
        return _sharedUpdates.BeginSave();
    }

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
            _liveGraphSnapshot = snapshot;
            _liveGraphSnapshotGraphId = GraphId;
            return true;
        }
    }


    internal bool IsBoundToProjectSession(ProjectSessionId session, object? mainViewModel = null)
    {
        // A session may initially have been discovered without an owning
        // Window (for example during processor initialization). When the
        // property editor later identifies the owner, require that exact
        // reference to be retained even if the session token itself matches.
        if (mainViewModel != null &&
            (_projectMainViewModel == null ||
             !_projectMainViewModel.TryGetTarget(out var boundMainViewModel) ||
             !ReferenceEquals(boundMainViewModel, mainViewModel)))
            return false;

        return _coordinatorProjectSession == session &&
               !_sessionAffinity.IsInvalidated &&
               _sessionAffinity.TryGetSession(out var boundSession) &&
               boundSession == session;
    }

    internal void SetProjectSession(ProjectSessionId session, object? mainViewModel = null)
    {
        if (!_uiDispatcher.CheckAccess())
        {
            _uiDispatcher.Invoke(() => SetProjectSession(session, mainViewModel));
            return;
        }

        if (mainViewModel != null)
            _projectMainViewModel = new WeakReference<object>(mainViewModel);

        _sessionAffinity.Bind(session);
        BindProjectSession(session);
        EnsureCoordinatorSynchronized();
    }

    private bool TryGetActiveProjectSession(out ProjectSessionId session)
    {
        if (_projectMainViewModel?.TryGetTarget(out var mainViewModel) == true)
            return ProjectSessionResolver.TryGetProjectSessionForViewModel(mainViewModel, out session);

        return ProjectSessionResolver.TryGetProjectSession(null, out session);
    }

    internal void DetachProjectSession(ProjectSessionId session)
    {
        if (!_uiDispatcher.CheckAccess())
        {
            // SessionState can be finalized on the GC thread. Never block that
            // thread waiting for WPF's dispatcher during last-resort cleanup.
            try
            {
                _uiDispatcher.BeginInvoke(new Action(() => DetachProjectSession(session)));
            }
            catch (InvalidOperationException ex)
            {
                Debug.WriteLine($"[Node] Could not schedule project-session cleanup: {ex.Message}");
            }

            return;
        }

        if (_coordinatorProjectSession != session)
            return;

        var library = _projectLibrary;
        _projectLibrary = null;
        library?.Unsubscribe(GraphId, this);
        ReleaseCoordinatorSubscription();
        _coordinatorProjectSession = null;
        _coordinatorRevision = -1;
        _coordinatorContentHash = null;
    }

    private void BindProjectSession(ProjectSessionId session)
    {
        var bindingChanged = _coordinatorProjectSession != session;
        if (bindingChanged)
        {
            _projectLibrary?.Unsubscribe(GraphId, this);
            _projectLibrary = null;
            ReleaseCoordinatorSubscription();
            _coordinatorProjectSession = session;
            _coordinatorRevision = -1;
            _coordinatorContentHash = null;
        }

        // Each project has its own library state; do not retarget another
        // window's active graph library when this effect joins a session.
        var library = GraphLibraryViewModel.ForProjectSession(session);
        _projectLibrary = library;

        // A property editor may not have been loaded when YMM4 restored Graph.
        // Seed the project library at session-bind time, but only when the ID
        // is absent: another participant's current shared snapshot stays
        // authoritative and cannot be replaced by stale serialized effect data.
        library.EnsureEntry(GraphId, _graph, _graphName, _graphOrder);

        // The library entry is authoritative once it exists. Subscribe after
        // the ensure step so this effect receives its current metadata rather
        // than replaying potentially stale per-effect name/order fields.
        // Ensure subscription even when the facade was recreated after a
        // project-session release.
        library.Subscribe(GraphId, this);
    }

    private bool ValidateProjectSession()
    {
        if (!_uiDispatcher.CheckAccess())
            return _uiDispatcher.Invoke(ValidateProjectSession);

        if (_sessionAffinity.IsInvalidated)
            return false;

        // If the owning main window cannot currently be resolved, fail closed.
        // In particular, never fall back to another window's project during a
        // transient view-model transition or an ambiguous multi-window state.
        if (!TryGetActiveProjectSession(out var activeSession))
            return false;

        if (!_sessionAffinity.TryValidate(activeSession))
        {
            _projectLibrary?.Unsubscribe(GraphId, this);
            _projectLibrary = null;
            ReleaseCoordinatorSubscription();
            _coordinatorProjectSession = null;
            Debug.WriteLine($"[Node] Effect {GraphId} was detached after its project session changed.");
            return false;
        }

        return true;
    }

    internal GraphLibraryViewModel? GetProjectLibrary()
    {
        if (!_uiDispatcher.CheckAccess())
            return _uiDispatcher.Invoke(GetProjectLibrary);

        if (!ValidateProjectSession())
            return null;

        if (!_sessionAffinity.TryGetSession(out var session))
            return null;

        if (_coordinatorProjectSession != session)
            BindProjectSession(session);

        return _projectLibrary ??= GraphLibraryViewModel.ForProjectSession(session);
    }

    private void ReleaseCoordinatorSubscription()
    {
        var subscription = Interlocked.Exchange(ref _sharedSubscription, null);
        var handler = Interlocked.Exchange(ref _coordinatorSnapshotHandler, null);
        if (subscription == null) return;
        if (handler != null) subscription.SnapshotReceived -= handler;
        subscription.Dispose();
    }

    /// <summary>
    ///     Fetches revision/hash before using a cached graph. Payload transfer and
    ///     JSON restoration occur only when the coordinator reports a real change.
    /// </summary>
    internal void EnsureCoordinatorSynchronized()
    {
        if (!_uiDispatcher.CheckAccess())
        {
            _uiDispatcher.Invoke(EnsureCoordinatorSynchronized);
            return;
        }

        if (!ValidateProjectSession())
            return;

        if (!_sessionAffinity.TryGetSession(out var session))
        {
            if (!TryGetActiveProjectSession(out var resolved))
                return;
            if (!_sessionAffinity.TryValidate(resolved))
                return;
            session = resolved;
        }

        if (GraphId == Guid.Empty) return;
        BindProjectSession(session);

        var coordinator = CoordinatorHost.Current.SharedGraphs;
        var subscription = _sharedSubscription;
        if (subscription is { IsDisposed: false } &&
            subscription.SharedGraphId == GraphId &&
            _coordinatorProjectSession == session)
        {
            var fetch = coordinator.Fetch(session, GraphId, _coordinatorRevision, _coordinatorContentHash);
            if (fetch.Exists)
            {
                if (fetch.HasChanged)
                {
                    var pulled = coordinator.Pull(session, GraphId, _coordinatorRevision, _coordinatorContentHash);
                    if (pulled != null) OnCoordinatorSnapshotReceived(subscription, pulled);
                }
                else
                {
                    return;
                }
            }
            else
            {
                ReleaseCoordinatorSubscription();
            }
        }

        if (_sharedSubscription is { IsDisposed: false } &&
            _sharedSubscription.SharedGraphId == GraphId &&
            _coordinatorProjectSession == session)
            return;

        var localPayload = SerializeGraph(_graph);
        var localHash = HashPayload(localPayload);
        SharedGraphSubscription? registered = null;

        for (var attempt = 0; attempt < 3 && registered == null; attempt++)
        {
            var fetch = coordinator.Fetch(session, GraphId, -1, null);
            var initial = fetch.Exists
                ? coordinator.Pull(session, GraphId, -1, null)
                : new SharedGraphSnapshot(0, localPayload);

            if (initial == null) continue;
            try
            {
                registered = coordinator.Register(session, GraphId, initial);
            }
            catch (SharedGraphConflictException)
            {
                // Another participant seeded this key between Fetch and Register.
                // Retry against the current immutable snapshot instead of choosing a writer.
            }
        }

        if (registered == null)
        {
            Debug.WriteLine($"[Node] Could not register shared graph {GraphId} in project session {session.Value}.");
            return;
        }

        _sharedSubscription = registered;
        var weakThis = new WeakReference<NodeEffect>(this);
        Action<SharedGraphSnapshot> handler = snapshot =>
        {
            if (weakThis.TryGetTarget(out var target))
                target.OnCoordinatorSnapshotReceived(registered, snapshot);
            else
                registered.Dispose();
        };
        _coordinatorSnapshotHandler = handler;
        registered.SnapshotReceived += handler;

        var current = registered.Snapshot;
        _coordinatorRevision = current.Revision;
        _coordinatorContentHash = current.ContentHash;
        if (!string.Equals(current.ContentHash, localHash, StringComparison.Ordinal))
            ApplyCoordinatorSnapshot(current);

        // Ensure restored effects appear in the graph selector even when the coordinator
        // already contains exactly the same snapshot and no Pull was necessary.
        GetProjectLibrary()?.UpdateSnapshot(GraphId, _graph);
    }

    private static byte[] SerializeGraph(GraphSnapshot snapshot)
    {
        var json = Json.GetJsonText(snapshot);
        return Encoding.UTF8.GetBytes(json);
    }

    private static string HashPayload(ReadOnlySpan<byte> payload)
    {
        return Convert.ToHexString(SHA256.HashData(payload));
    }

    private void PublishGraphSnapshot(GraphSnapshot snapshot)
    {
        if (!_uiDispatcher.CheckAccess())
        {
            _uiDispatcher.Invoke(() => PublishGraphSnapshot(snapshot));
            return;
        }

        if (!ValidateProjectSession())
            return;

        var subscription = _sharedSubscription;
        if (subscription == null || subscription.IsDisposed ||
            subscription.SharedGraphId != GraphId || _coordinatorProjectSession == null)
        {
            EnsureCoordinatorSynchronized();
            return;
        }

        try
        {
            var payload = SerializeGraph(snapshot);
            var hash = HashPayload(payload);
            if (string.Equals(hash, _coordinatorContentHash, StringComparison.Ordinal))
            {
                GetProjectLibrary()?.UpdateSnapshot(GraphId, snapshot);
                return;
            }

            var result = subscription.Publish(payload, _coordinatorRevision);
            if (result is SharedGraphPublishResult.Applied or SharedGraphPublishResult.Unchanged)
            {
                var current = subscription.Snapshot;
                _coordinatorRevision = current.Revision;
                _coordinatorContentHash = current.ContentHash;
                GetProjectLibrary()?.UpdateSnapshot(GraphId, snapshot);
                return;
            }

            if (result == SharedGraphPublishResult.Conflict)
            {
                var session = _coordinatorProjectSession.Value;
                var pulled = CoordinatorHost.Current.SharedGraphs.Pull(
                    session, GraphId, _coordinatorRevision, _coordinatorContentHash);
                if (pulled != null) OnCoordinatorSnapshotReceived(subscription, pulled);
                Debug.WriteLine(
                    $"[Node] Shared graph publish conflict for {GraphId}; the coordinator revision was pulled.");
                return;
            }

            if (result == SharedGraphPublishResult.Disposed)
            {
                ReleaseCoordinatorSubscription();
                EnsureCoordinatorSynchronized();
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[Node] Shared graph publish failed: {ex}");
        }
    }

    private void OnCoordinatorSnapshotReceived(
        SharedGraphSubscription subscription,
        SharedGraphSnapshot snapshot)
    {
        if (!_uiDispatcher.CheckAccess())
        {
            _uiDispatcher.Invoke(() => OnCoordinatorSnapshotReceived(subscription, snapshot));
            return;
        }

        if (!ReferenceEquals(_sharedSubscription, subscription) || subscription.IsDisposed)
            return;

        if (!ValidateProjectSession())
            return;

        if (snapshot.Revision < _coordinatorRevision ||
            (snapshot.Revision == _coordinatorRevision &&
             string.Equals(snapshot.ContentHash, _coordinatorContentHash, StringComparison.Ordinal)))
            return;

        ApplyCoordinatorSnapshot(snapshot, true);
    }

    /// <summary>
    ///     Applies Coordinator data without entering YMM's user-edit/undo pipeline.
    /// </summary>
    private void ApplyCoordinatorSnapshot(SharedGraphSnapshot snapshot, bool recordUndo = false)
    {
        try
        {
            var json = Encoding.UTF8.GetString(snapshot.Payload.Span);
            var graphSnapshot = Json.LoadFromText<GraphSnapshot>(json);
            if (graphSnapshot == null)
                throw new InvalidOperationException("Coordinator payload did not contain a graph snapshot.");

            _sharedUpdates.Reset(GraphId);
            // Initial reconciliation is state hydration; later coordinator notifications
            // represent remote user edits and must participate in YMM's undo history.
            if (recordUndo)
                Set(ref _graph, graphSnapshot, nameof(Graph));
            else
                SetWithoutUndoRedo(ref _graph, graphSnapshot, nameof(Graph));
            NotifyArgumentDefinitionsIfChanged();
            _coordinatorRevision = snapshot.Revision;
            _coordinatorContentHash = snapshot.ContentHash;
            GetProjectLibrary()?.UpdateSnapshot(GraphId, graphSnapshot);

            if (InternalGraph is { } graph)
            {
                _sharedUpdates.Queue(GraphId, graphSnapshot);
                lock (graph.GraphLock)
                {
                    ApplyPendingExternalUpdateLocked();
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[Node] Failed to apply Coordinator graph {GraphId}: {ex}");
        }
    }

    // Adapt graph-library notifications to the effect's existing dispatcher
    // and synchronization path without exposing that implementation publicly.
    internal void ApplyExternalGraphUpdate(Guid graphId, GraphSnapshot snapshot)
    {
        if (graphId != GraphId) return;
        if (!_uiDispatcher.CheckAccess())
        {
            _uiDispatcher.BeginInvoke(() => ApplyExternalGraphUpdate(graphId, snapshot));
            return;
        }

        _sharedUpdates.Reset(GraphId);
        // A peer update is a real shared-graph edit from the project's point of
        // view. Record it through the same YMM effect-property undo pipeline as
        // a local edit, while keeping the live-graph application marked external
        // so it cannot be re-published as a new edit.
        Set(ref _graph, snapshot, nameof(Graph));
        NotifyArgumentDefinitionsIfChanged();
        GetProjectLibrary()?.UpdateSnapshot(GraphId, snapshot);
        if (InternalGraph is { } graph)
        {
            _sharedUpdates.Queue(GraphId, snapshot);
            lock (graph.GraphLock)
            {
                ApplyPendingExternalUpdateLocked();
            }
        }
    }

    private void SynchronizePendingBeforeEdit()
    {
        if (InternalGraph is not { } graph) return;
        lock (graph.GraphLock)
        {
            ApplyPendingExternalUpdateLocked();
        }
    }

    internal bool ApplyPendingExternalUpdateLocked()
    {
        if (InternalGraph is not { } graph) return false;
        var pending = _sharedUpdates.TakePending(GraphId);
        if (pending == null) return false;

        var restoreStarted = Stopwatch.GetTimestamp();
        var tempGraph = _liveGraphSnapshotGraphId == GraphId &&
                         _liveGraphSnapshot is { } previousSnapshot
            ? Serializer.Restore(pending, graph, previousSnapshot)
            : Serializer.Restore(pending);
        var restoreElapsed = Stopwatch.GetElapsedTime(restoreStarted);

        var updateStarted = Stopwatch.GetTimestamp();
        Interlocked.Increment(ref _externalUpdateDepth);
        try
        {
            graph.UpdateGraph(tempGraph);
            _liveGraphSnapshot = pending;
            _liveGraphSnapshotGraphId = GraphId;
        }
        finally
        {
            Interlocked.Decrement(ref _externalUpdateDepth);
        }

        var updateElapsed = Stopwatch.GetElapsedTime(updateStarted);
        if (restoreElapsed >= TimeSpan.FromMilliseconds(100) ||
            updateElapsed >= TimeSpan.FromMilliseconds(100))
            Debug.WriteLine(
                $"[NodeEffect] External snapshot apply: restore={restoreElapsed.TotalMilliseconds:F0} ms; " +
                $"graphUpdate={updateElapsed.TotalMilliseconds:F0} ms; nodes={graph.Nodes.Count}; connections={graph.Connections.Count}.");

        LiveGraphRevision++;
        _uiDispatcher.BeginInvoke(InvokeGraphUpdated);
        return true;
    }

    internal void ApplyLibraryMetadata(
        string? name, int? order, ProjectSessionId? sourceSession = null)
    {
        if (!_uiDispatcher.CheckAccess())
        {
            _uiDispatcher.Invoke(() => ApplyLibraryMetadata(name, order, sourceSession));
            return;
        }

        // Ignore callbacks from a library facade that belongs to a previous
        // project, even if that facade remains alive through an old editor tab.
        if (_sessionAffinity.IsInvalidated || _coordinatorProjectSession != sourceSession)
            return;

        if (_graphName != name)
            SetWithoutUndoRedo(ref _graphName, name, nameof(GraphName));
        if (_graphOrder != order)
            SetWithoutUndoRedo(ref _graphOrder, order, nameof(GraphOrder));
    }

    private void AdoptLibraryMetadataIfMissing()
    {
        if (_graphName != null) return;
        if (GetProjectLibrary() is { } library &&
            library.TryGetEntry(GraphId, out var entry))
            ApplyLibraryMetadata(entry.Name, entry.Order, _coordinatorProjectSession);
    }

    public void SwitchGraph(Guid newGraphId)
    {
        if (GraphId == newGraphId) return;
        var library = GetProjectLibrary();
        var graphSnapshot = library != null && library.TryGetSnapshot(newGraphId, out var saved)
            ? saved
            : new GraphSnapshot();

        GraphId = newGraphId;
        Graph = graphSnapshot;
        AdoptLibraryMetadataIfMissing();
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
        if (!_uiDispatcher.CheckAccess())
            return _uiDispatcher.Invoke(() => GetFiles().ToArray());

        EnsureCoordinatorSynchronized();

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
        if (!_uiDispatcher.CheckAccess())
        {
            _uiDispatcher.Invoke(() => ReplaceFile(from, to));
            return;
        }

        EnsureCoordinatorSynchronized();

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

    private sealed class NodeEffectLibrarySubscriber : IGraphLibrarySubscriber
    {
        private readonly WeakReference<NodeEffect> _owner;

        public NodeEffectLibrarySubscriber(NodeEffect owner)
        {
            _owner = new WeakReference<NodeEffect>(owner);
        }

        public void DetachProjectSession(ProjectSessionId session)
        {
            if (_owner.TryGetTarget(out var owner))
                owner.DetachProjectSession(session);
        }

        public void ApplyExternalGraphUpdate(Guid graphId, GraphSnapshot snapshot)
        {
            if (_owner.TryGetTarget(out var owner))
                owner.ApplyExternalGraphUpdate(graphId, snapshot);
        }

        public void ApplyLibraryMetadata(string? name, int? order, ProjectSessionId? sourceSession = null)
        {
            if (_owner.TryGetTarget(out var owner))
                owner.ApplyLibraryMetadata(name, order, sourceSession);
        }
    }

    private sealed record ArgumentValueCache(string Json, Dictionary<string, object?> Values);
}

public sealed class Processor : IVideoEffectProcessor
{
    private readonly IGraphicsDevicesAndContext _devices;
    private readonly Timer _evaluationWatchdog;
    private readonly NodeEffect _nodeEffect;

    private ID2D1Bitmap1? _blankBitmap;

    private ID2D1Image? _currentInputImage;
    private volatile string _evaluationPhase = "idle";
    private long _evaluationStartedTimestamp;
    private int _evaluationThreadId;
    private int _evaluationWatchdogActive;

    private bool _hasError;

    private volatile ArgumentsNode _inputNode = null!;
    private volatile bool _isEvaluating;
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
        _evaluationWatchdog = new Timer(
            static state => ((Processor)state!).ReportLongEvaluation(),
            this,
            Timeout.Infinite,
            Timeout.Infinite);

        _nodeEffect.GraphUpdated += OnGraphUpdated;
    }

    public ID2D1Image Output => _outputImage ?? _blankBitmap!;

    public DrawDescription Update(EffectDescription effectDescription)
    {
        var lockWaitStarted = Stopwatch.GetTimestamp();

        // Start monitoring before acquiring the graph lock. If another thread keeps
        // the graph locked, the watchdog must still report the lock-wait phase.
        if (!_isEvaluating &&
            Interlocked.CompareExchange(ref _evaluationWatchdogActive, 1, 0) == 0)
        {
            Interlocked.Exchange(ref _evaluationStartedTimestamp, Stopwatch.GetTimestamp());
            Volatile.Write(ref _evaluationThreadId, Environment.CurrentManagedThreadId);
            _evaluationPhase = "waiting for graph lock";
            _evaluationWatchdog.Change(TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(5));
        }

        lock (_lock)
        {
            // Monitor locks are reentrant. Keep this guard outside the try/finally so
            // a nested Update cannot clear the outer invocation's in-progress state.
            if (_isEvaluating)
                return effectDescription.DrawDescription;

            var lockWait = Stopwatch.GetElapsedTime(lockWaitStarted);
            if (lockWait >= TimeSpan.FromMilliseconds(250))
                Debug.WriteLine($"[Processor] Graph lock acquisition took {lockWait.TotalMilliseconds:F0} ms.");

            _isEvaluating = true;
            var started = Stopwatch.GetTimestamp();
            if (Interlocked.CompareExchange(ref _evaluationWatchdogActive, 1, 0) == 0)
            {
                Interlocked.Exchange(ref _evaluationStartedTimestamp, started);
                _evaluationWatchdog.Change(TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(5));
            }

            Volatile.Write(ref _evaluationThreadId, Environment.CurrentManagedThreadId);
            _evaluationPhase = "synchronizing graph";

            try
            {
                if (_nodeEffect.ApplyPendingExternalUpdateLocked() ||
                    _liveGraphRevision != _nodeEffect.LiveGraphRevision)
                {
                    _inputNode = _nodeEffect.InternalGraph!.Nodes.Values.OfType<ArgumentsNode>().FirstOrDefault()
                                 ?? _inputNode;
                    _outputNode = _nodeEffect.InternalGraph.Nodes.Values.OfType<ReturnNode>().FirstOrDefault()
                                  ?? _outputNode;
                    _liveGraphRevision = _nodeEffect.LiveGraphRevision;
                }

                if (_nodeEffect.InternalGraph == null! || _inputNode == null! || _outputNode == null!)
                    return effectDescription.DrawDescription;

                _evaluationPhase = "preparing graph inputs";
                // Video rendering must not materialize editor previews for every
                // intermediate image output; those previews synchronously read GPU
                // results back to CPU memory and are unrelated to the final frame.
                var context = new EvaluationContext(
                    _devices,
                    effectDescription,
                    false);
                var arguments = new Dictionary<string, object?>
                {
                    ["InputImage"] = new ImageWrapper { Image = _currentInputImage },
                    ["FrameIndex"] = effectDescription.ItemPosition.Frame
                };
                foreach (var definition in _inputNode.GetPortDefinitions())
                    if (definition.IsCustom)
                        arguments[definition.Name] = _nodeEffect.ResolveArgumentValue(definition, effectDescription);

                _inputNode.InjectArguments(arguments);

                // The YMM video-effect contract is synchronous. Keep this wait observable:
                // a deadlock or native stall must identify whether graph evaluation, image
                // bounds resolution stopped progressing.
                // Update holds the graph lock while waiting synchronously for this task.
                // ReturnNode must not evaluate editor PreviewNodes here: that async side
                // branch reacquires GraphLock on its continuation thread and deadlocks
                // against this caller even after all output nodes have finished.
                _evaluationPhase = "evaluating return-node graph";
                var outputDict = _outputNode.ExtractReturns(
                        context,
                        false,
                        phase => _evaluationPhase = phase)
                    .GetAwaiter().GetResult();
                _evaluationPhase = "validating output image bounds";
                var outputImage = (outputDict["OutputImage"] as ImageWrapper)?.Image;

                if (outputImage == null || outputImage.NativePointer == IntPtr.Zero)
                    throw new InvalidOperationException(TextUi.OutputImageIsNull);
                var outputBounds = _devices.DeviceContext.GetImageLocalBounds(outputImage);
                Debug.WriteLine(
                    $"[Processor] Publishing graph image directly; imageType={outputImage.GetType().FullName}; " +
                    $"native=0x{outputImage.NativePointer.ToInt64():X}; bounds={outputBounds}.");

                // The graph owns the wrapper stored in its output port. Keep an independent
                // COM reference at the YMM processor boundary: an upstream node may dispose
                // its wrapper when the next frame invalidates and rebuilds the graph output.
                var processorOutput = outputImage.QueryInterface<ID2D1Image>();
                var previousOutput = _outputImage;
                _outputImage = processorOutput;
                previousOutput?.Dispose();
                _hasError = false;
                Debug.WriteLine(
                    $"[Processor] Retained independent output reference; native=0x{processorOutput.NativePointer.ToInt64():X}.");

                return effectDescription.DrawDescription;
            }
            catch (Exception ex)
            {
                if (!_hasError) Debug.WriteLine($"[Processor] Error: {ex.Message}");

                _hasError = true;

                _evaluationPhase = "recovering with blank image";
                SetBlankImage();

                return effectDescription.DrawDescription;
            }
            finally
            {
                var elapsed = Stopwatch.GetElapsedTime(started);
                Interlocked.Exchange(ref _evaluationStartedTimestamp, 0);
                _evaluationWatchdog.Change(
                    Timeout.InfiniteTimeSpan,
                    Timeout.InfiniteTimeSpan);
                _evaluationPhase = "idle";
                Volatile.Write(ref _evaluationWatchdogActive, 0);
                _isEvaluating = false;

                if (elapsed >= TimeSpan.FromMilliseconds(250))
                    Debug.WriteLine(
                        $"[Processor] Video-effect graph update completed in {elapsed.TotalMilliseconds:F0} ms.");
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
            _evaluationWatchdog.Dispose();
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

            _outputImage?.Dispose();
            _outputImage = null;

            _blankBitmap?.Dispose();
            _blankBitmap = null;
        }
    }

    private void ReportLongEvaluation()
    {
        var started = Interlocked.Read(ref _evaluationStartedTimestamp);
        if (started == 0) return;

        var elapsed = Stopwatch.GetElapsedTime(started);
        ThreadPool.GetAvailableThreads(out var availableWorkers, out var availableIo);
        ThreadPool.GetMaxThreads(out var maxWorkers, out var maxIo);
        Debug.WriteLine(
            $"[Processor] Video-effect graph update is still running after {elapsed.TotalSeconds:F1}s; " +
            $"phase={_evaluationPhase}; thread={Volatile.Read(ref _evaluationThreadId)}; graphRevision={_liveGraphRevision}; " +
            $"threadPoolWorkers={availableWorkers}/{maxWorkers}; threadPoolIo={availableIo}/{maxIo}.");
    }

    /// <summary>
    ///     グラフの初期化。
    /// </summary>
    private NodeGraph InitializeGraph()
    {
        _nodeEffect.EnsureCoordinatorSynchronized();
        lock (_nodeEffect.ProcessorInitializationLock)
        {
            if (_nodeEffect.InternalGraph is { } existingGraph)
            {
                if (_nodeEffect._liveGraphSnapshotGraphId != _nodeEffect.GraphId)
                {
                    _nodeEffect._liveGraphSnapshot = _nodeEffect.Graph;
                    _nodeEffect._liveGraphSnapshotGraphId = _nodeEffect.GraphId;
                }
                else
                {
                    _nodeEffect._liveGraphSnapshot ??= _nodeEffect.Graph;
                }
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
                var restoreStarted = Stopwatch.GetTimestamp();
                graph = Serializer.Restore(_nodeEffect.Graph);
                var restoreElapsed = Stopwatch.GetElapsedTime(restoreStarted);
                if (restoreElapsed >= TimeSpan.FromMilliseconds(100))
                    Debug.WriteLine(
                        $"[NodeEffect] Initial graph snapshot restoration took {restoreElapsed.TotalMilliseconds:F0} ms; " +
                        $"nodes={graph.Nodes.Count}; connections={graph.Connections.Count}.");

                _nodeEffect.InternalGraph = graph;
                _nodeEffect._liveGraphSnapshot = _nodeEffect.Graph;
                _nodeEffect._liveGraphSnapshotGraphId = _nodeEffect.GraphId;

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
        if (_nodeEffect.IsApplyingExternalUpdate) return;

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
        if (_nodeEffect.IsApplyingExternalUpdate || e.IsInTransaction || e.IsNonUndoable ||
            _nodeEffect.InternalGraph?.IsFinishingEdit == true)
            return;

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
        catch (Exception ex)
        {
            Debug.WriteLine($"[Processor] Graph change broadcast failed: {ex}");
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

        // Output is a separate COM reference; never alias the processor-owned blank bitmap.
        var blankOutput = _blankBitmap!.QueryInterface<ID2D1Image>();
        var previousOutput = _outputImage;
        _outputImage = blankOutput;
        previousOutput?.Dispose();
    }
}
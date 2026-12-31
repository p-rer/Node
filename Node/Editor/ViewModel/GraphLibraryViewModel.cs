using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using Node.Coordinator;
using Node.Graph;
using Node.Graph.Port;
using Node.Graph.Snapshot;
using Node.Nodes.Func;
using Node.ValueTypes;
using YukkuriMovieMaker.Json;
using YukkuriMovieMaker.Plugin;

namespace Node.Editor.ViewModel;

public sealed class GraphLibraryViewModel : IToolViewModel
{
    // YMM4のツールViewModelは表示中だけ生成されるため、実データはプロジェクトセッションごとの
    // 静的なLibraryStateに保持し、各NodeEffect/タブは該当セッションのFacadeを参照する。
    private static readonly Lock _registryLock = new();
    private static readonly Dictionary<ProjectSessionId, LibraryState> SessionStates = new();
    private static readonly Dictionary<ProjectSessionId, GraphLibraryViewModel> SessionViews = new();
    private static GraphLibraryViewModel? s_current;
    private ProjectSessionId? _projectSession;

    private LibraryState _state;

    public GraphLibraryViewModel()
        : this(new LibraryState(null), null, true)
    {
    }

    private GraphLibraryViewModel(ProjectSessionId session, LibraryState state)
        : this(state, session, false)
    {
    }

    private GraphLibraryViewModel(LibraryState state, ProjectSessionId? session, bool isCurrent)
    {
        _state = state;
        _projectSession = session;
        if (!isCurrent) return;

        Current = this;
        CurrentChanged?.Invoke(this, EventArgs.Empty);
    }

    private Lock _lock => _state.Gate;
    private Dictionary<Guid, NamedGraphSnapshot> _removedEntries => _state.RemovedEntries;
    private Dictionary<Guid, List<WeakReference<IGraphLibrarySubscriber>>> _subscribers => _state.Subscribers;
    private Dictionary<Guid, (string? Name, int? Order)> _pendingMetadata => _state.PendingMetadata;
    private ObservableCollection<NamedGraphSnapshot> SharedEntries => _state.Entries;

    // ツールが一度も表示されていなくてもライブラリを使えるよう、未生成ならここで生成する。
    public static GraphLibraryViewModel? Current
    {
        get
        {
            GraphLibraryViewModel? existing;
            GraphLibraryViewModel? created = null;
            lock (_registryLock)
            {
                existing = s_current;
                if (existing == null)
                {
                    created = new GraphLibraryViewModel(new LibraryState(null), null, false);
                    s_current = created;
                }
            }

            if (existing != null) return existing;
            CurrentChanged?.Invoke(created!, EventArgs.Empty);
            return created;
        }
        private set => s_current = value;
    }

    internal static ProjectSessionId? CurrentProjectSession
    {
        get
        {
            lock (_registryLock)
            {
                return s_current?._projectSession;
            }
        }
    }

    public ObservableCollection<NamedGraphSnapshot> Entries => SharedEntries;

    public string? Title => "ノードグラフライブラリ";

    public event PropertyChangedEventHandler? PropertyChanged;

    public event EventHandler<CreateNewToolViewRequestedEventArgs>? CreateNewToolViewRequested
    {
        add { }
        remove { }
    }

    public ToolState SaveState()
    {
        // NodeSnapshot.InputsValues などが object 型を含むため、プロジェクトの保存と同じ設定
        // （TypeNameHandling.Auto 等）で直列化する。既定設定では型情報が失われる。
        List<NamedGraphSnapshot> snapshot;
        lock (_lock)
        {
            snapshot = Entries.ToList();
        }

        var json = Json.GetJsonText(snapshot);
        return new ToolState { SavedState = json };
    }

    public void LoadState(ToolState stateData)
    {
        if (ProjectSessionResolver.TryGetProjectSession(null, out var projectSession))
            UseProjectSession(projectSession);
        else
            UseUnscopedState();

        if (string.IsNullOrEmpty(stateData.SavedState))
            return;

        var restored = Json.LoadFromText<List<NamedGraphSnapshot>>(stateData.SavedState!);
        if (restored == null)
            return;

        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher != null && !dispatcher.CheckAccess())
        {
            dispatcher.Invoke(() => LoadStateCore(restored));
            return;
        }

        LoadStateCore(restored);
    }

    internal static void ReleaseProjectSession(
        ProjectSessionId session, ProjectSessionId? replacementSession = null)
    {
        LibraryState? state;
        GraphLibraryViewModel? current;
        lock (_registryLock)
        {
            SessionViews.Remove(session);
            SessionStates.Remove(session, out state);
            current = s_current;
        }

        if (state != null)
        {
            IGraphLibrarySubscriber[] participants;
            lock (state.Gate)
            {
                participants = state.Subscribers.Values
                    .SelectMany(subscribers => subscribers)
                    .Select(reference => reference.TryGetTarget(out var effect) ? effect : null)
                    .Where(effect => effect != null)
                    .Cast<IGraphLibrarySubscriber>()
                    .ToArray();
                state.Subscribers.Clear();
            }

            // Do not retain old-session subscriptions through effects that remain
            // alive after the main view model has switched projects.
            foreach (var effect in participants)
                effect.DetachProjectSession(session);
        }

        // Rebind or clear only the global tool view which actually represented
        // the released session. Schedule this from a finalizer/worker thread;
        // synchronous Dispatcher.Invoke here could block the GC finalizer.
        if (current?._projectSession == session)
        {
            void RebindCurrentView()
            {
                if (current._projectSession != session) return;
                if (replacementSession is { } nextSession)
                    current.UseProjectSession(nextSession);
                else
                    current.UseUnscopedState();
            }

            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher != null && !dispatcher.CheckAccess())
                try
                {
                    dispatcher.BeginInvoke(new Action(RebindCurrentView));
                }
                catch (InvalidOperationException)
                {
                }
            else
                RebindCurrentView();
        }
    }

    internal static GraphLibraryViewModel ForProjectSession(ProjectSessionId session)
    {
        lock (_registryLock)
        {
            if (SessionViews.TryGetValue(session, out var existing))
                return existing;

            if (!SessionStates.TryGetValue(session, out var state))
            {
                state = new LibraryState(session);
                SessionStates.Add(session, state);
            }

            var view = new GraphLibraryViewModel(session, state);
            SessionViews.Add(session, view);
            return view;
        }
    }

    private static LibraryState GetOrCreateSessionState(ProjectSessionId session)
    {
        lock (_registryLock)
        {
            if (SessionStates.TryGetValue(session, out var state))
                return state;

            state = new LibraryState(session);
            SessionStates.Add(session, state);
            return state;
        }
    }


    private void UseUnscopedState()
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher != null && !dispatcher.CheckAccess())
        {
            dispatcher.Invoke(UseUnscopedState);
            return;
        }

        // Each LoadState call represents a fresh serialized tool state. When
        // the owner window is not yet resolvable, isolate it in a new temporary
        // state rather than appending another window's data to a previous one.
        _state = new LibraryState(null);
        _projectSession = null;
        OnPropertyChanged(nameof(Entries));
    }

    /// <summary>Binds this tool view model to a project-specific state without disturbing other sessions.</summary>
    public void UseProjectSession(ProjectSessionId session)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher != null && !dispatcher.CheckAccess())
        {
            dispatcher.Invoke(() => UseProjectSession(session));
            return;
        }

        var previousState = _state;
        var nextState = GetOrCreateSessionState(session);
        if (ReferenceEquals(previousState, nextState) && _projectSession == session) return;

        // LoadState may run before the owning main window can be resolved.
        // Preserve entries restored into this temporary unscoped state and
        // transfer only missing IDs once the view supplies its owner window.
        if (_projectSession is null && previousState.Entries.Count > 0)
        {
            NamedGraphSnapshot[] restored;
            lock (previousState.Gate)
            {
                restored = previousState.Entries.OrderBy(entry => entry.Order).ToArray();
                previousState.Entries.Clear();
            }

            lock (nextState.Gate)
            {
                foreach (var entry in restored)
                    if (!nextState.Entries.Any(existing => existing.Id == entry.Id))
                        nextState.Entries.Add(entry);
            }
        }

        _state = nextState;
        _projectSession = session;
        OnPropertyChanged(nameof(Entries));
    }

    /// <summary>Updates only the local library cache; peer transport belongs to Coordinator.</summary>
    public void UpdateSnapshot(Guid id, GraphSnapshot snapshot)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher != null && !dispatcher.CheckAccess())
        {
            dispatcher.Invoke(() => UpdateSnapshot(id, snapshot));
            return;
        }

        lock (_lock)
        {
            if (TryGetEntry(id, out var entry))
            {
                entry.Graph = snapshot;
                return;
            }

            if (!_removedEntries.Remove(id, out var restored))
                restored = new NamedGraphSnapshot { Id = id, Name = $"Graph {Entries.Count + 1}" };

            restored.Graph = snapshot;
            restored.Order = Entries.Count;
            if (_pendingMetadata.Remove(id, out var pending))
            {
                if (!string.IsNullOrEmpty(pending.Name)) restored.Name = pending.Name;
                if (pending.Order is { } pendingOrder) restored.Order = pendingOrder;
            }

            Entries.Add(restored);
            SortEntry(restored);
        }
    }

    public static event EventHandler? CurrentChanged;

    // 回帰検査用。共有状態を空に戻す。
    internal static void ResetSharedState()
    {
        lock (_registryLock)
        {
            SessionViews.Clear();
            SessionStates.Clear();
            s_current = null;
        }
    }

    public bool TryGetEntry(Guid id, out NamedGraphSnapshot entry)
    {
        lock (_lock)
        {
            entry = Entries.FirstOrDefault(e => e.Id == id)!;
            return entry != null!;
        }
    }

    public bool TryGetSnapshot(Guid id, out GraphSnapshot snapshot)
    {
        if (TryGetEntry(id, out var entry))
        {
            snapshot = entry.Graph;
            return true;
        }

        snapshot = new GraphSnapshot();
        return false;
    }

    public void Subscribe(Guid id, NodeEffect effect)
    {
        Subscribe(id, effect.LibrarySubscriber);
    }

    internal void Subscribe(Guid id, IGraphLibrarySubscriber effect)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher != null && !dispatcher.CheckAccess())
        {
            dispatcher.Invoke(() => Subscribe(id, effect));
            return;
        }

        NamedGraphSnapshot? entry;
        lock (_lock)
        {
            if (!_subscribers.TryGetValue(id, out var list))
            {
                list = new List<WeakReference<IGraphLibrarySubscriber>>();
                _subscribers[id] = list;
            }

            list.RemoveAll(wr => !wr.TryGetTarget(out var t) || ReferenceEquals(t, effect));
            list.Add(new WeakReference<IGraphLibrarySubscriber>(effect));
            entry = SharedEntries.FirstOrDefault(candidate => candidate.Id == id);
        }

        if (entry != null)
            effect.ApplyLibraryMetadata(entry.Name, entry.Order, _projectSession);
    }

    public void Unsubscribe(Guid id, NodeEffect effect)
    {
        Unsubscribe(id, effect.LibrarySubscriber);
    }

    internal void Unsubscribe(Guid id, IGraphLibrarySubscriber effect)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher != null && !dispatcher.CheckAccess())
        {
            dispatcher.Invoke(() => Unsubscribe(id, effect));
            return;
        }

        lock (_lock)
        {
            if (_subscribers.TryGetValue(id, out var list))
                list.RemoveAll(wr => !wr.TryGetTarget(out var t) || ReferenceEquals(t, effect));
        }
    }

    public void PropagateChange(Guid id, NodeEffect origin, GraphSnapshot snapshot)
    {
        PropagateChange(id, origin.LibrarySubscriber, snapshot);
    }

    internal void PropagateChange(Guid id, IGraphLibrarySubscriber origin, GraphSnapshot snapshot)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher != null && !dispatcher.CheckAccess())
        {
            dispatcher.Invoke(() => PropagateChange(id, origin, snapshot));
            return;
        }

        List<IGraphLibrarySubscriber>? targets = null;

        lock (_lock)
        {
            if (TryGetEntry(id, out var entry))
            {
                entry.Graph = snapshot;
            }
            else
            {
                if (!_removedEntries.Remove(id, out var restored))
                    restored = new NamedGraphSnapshot { Id = id, Name = $"Graph {Entries.Count + 1}" };
                restored.Graph = snapshot;
                restored.Order = Entries.Count;
                if (_pendingMetadata.Remove(id, out var pending))
                {
                    if (!string.IsNullOrEmpty(pending.Name)) restored.Name = pending.Name;
                    if (pending.Order is { } pendingOrder) restored.Order = pendingOrder;
                }

                Entries.Add(restored);
                SortEntry(restored);
            }

            if (_subscribers.TryGetValue(id, out var list))
            {
                targets = new List<IGraphLibrarySubscriber>();
                list.RemoveAll(wr =>
                {
                    if (!wr.TryGetTarget(out var target)) return true; // GC済みなら間引く
                    if (!ReferenceEquals(target, origin)) targets.Add(target);
                    return false;
                });
            }
        }

        if (targets == null) return;
        foreach (var target in targets)
            target.ApplyExternalGraphUpdate(id, snapshot);
    }

    /// <summary>
    ///     プロジェクトに保存された名前・順序をエントリーへ反映する。
    ///     エントリーが未生成なら保留し、PropagateChange での生成時に適用する。
    /// </summary>
    public void RestoreEntryMetadata(Guid id, string? name, int? order)
    {
        if (string.IsNullOrEmpty(name) && order is null) return;

        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher != null && !dispatcher.CheckAccess())
        {
            dispatcher.Invoke(() => RestoreEntryMetadata(id, name, order));
            return;
        }

        lock (_lock)
        {
            if (!TryGetEntry(id, out var entry))
            {
                _pendingMetadata.TryGetValue(id, out var pending);
                _pendingMetadata[id] = (string.IsNullOrEmpty(name) ? pending.Name : name, order ?? pending.Order);
                return;
            }

            if (!string.IsNullOrEmpty(name)) entry.Name = name;
            if (order is { } value)
            {
                entry.Order = value;
                SortEntry(entry);
            }
        }
    }

    /// <summary>
    ///     Ensures that a graph referenced by a NodeEffect is represented in the
    ///     project library. Existing live entries are authoritative and are never
    ///     overwritten by a possibly stale effect snapshot.
    /// </summary>
    public bool EnsureEntry(Guid id, GraphSnapshot snapshot, string? name = null, int? order = null)
    {
        if (id == Guid.Empty) return false;

        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher != null && !dispatcher.CheckAccess())
            return dispatcher.Invoke(() => EnsureEntry(id, snapshot, name, order));

        lock (_lock)
        {
            if (SharedEntries.Any(entry => entry.Id == id))
                return false;

            // A previously removed entry may still be referenced by an effect.
            // Restore the retained object so its identity and latest shared
            // snapshot survive; do not replace it with the caller's stale copy.
            if (!_removedEntries.Remove(id, out var entry))
                entry = new NamedGraphSnapshot
                {
                    Id = id,
                    Name = string.IsNullOrWhiteSpace(name) ? $"Graph {Entries.Count + 1}" : name,
                    Graph = snapshot,
                    Order = order ?? Entries.Count
                };

            if (!string.IsNullOrWhiteSpace(name))
                entry.Name = name;
            if (order is { } requestedOrder)
                entry.Order = requestedOrder;

            // Metadata can arrive before the first graph snapshot (for example,
            // while YMM4 restores effect properties before the project library).
            // Apply that queued metadata when the referenced graph is first seeded.
            if (_pendingMetadata.Remove(id, out var pending))
            {
                if (!string.IsNullOrEmpty(pending.Name))
                    entry.Name = pending.Name;
                if (pending.Order is { } pendingOrder)
                    entry.Order = pendingOrder;
            }

            SharedEntries.Add(entry);
            SortEntry(entry);
            return true;
        }
    }

    public NamedGraphSnapshot CreateNew(string name)
    {
        lock (_lock)
        {
            var snapshot = Serializer.Create(CreateDefaultGraph());
            var entry = new NamedGraphSnapshot { Name = name, Graph = snapshot, Order = Entries.Count };
            Entries.Add(entry);
            return entry;
        }
    }

    public NamedGraphSnapshot Clone(Guid sourceId, string newName, GraphSnapshot fallbackSnapshot)
    {
        lock (_lock)
        {
            var sourceSnapshot = TryGetEntry(sourceId, out var src)
                ? src.Graph
                : fallbackSnapshot;

            var entry = new NamedGraphSnapshot { Name = newName, Graph = sourceSnapshot, Order = Entries.Count };
            Entries.Add(entry);
            return entry;
        }
    }

    public void Rename(Guid id, string newName)
    {
        if (TryGetEntry(id, out var entry))
            entry.Name = newName;
    }

    public void Delete(Guid id)
    {
        lock (_lock)
        {
            var entry = Entries.FirstOrDefault(e => e.Id == id);
            if (entry == null) return;
            _removedEntries[id] = entry;
            Entries.Remove(entry);
        }
    }

    public void Reorder(IReadOnlyList<Guid> orderedIds)
    {
        for (var i = 0; i < orderedIds.Count; i++)
            if (TryGetEntry(orderedIds[i], out var entry))
                entry.Order = i;
    }

    public void Move(Guid id, int offset)
    {
        lock (_lock)
        {
            var index = -1;
            for (var i = 0; i < Entries.Count; i++)
                if (Entries[i].Id == id)
                {
                    index = i;
                    break;
                }

            if (index < 0) return;

            var newIndex = index + offset;
            if (newIndex < 0 || newIndex >= Entries.Count) return;

            Entries.Move(index, newIndex);
            for (var i = 0; i < Entries.Count; i++)
                Entries[i].Order = i;
        }
    }

    private void SortEntry(NamedGraphSnapshot entry)
    {
        var fromIndex = SharedEntries.IndexOf(entry);
        if (fromIndex < 0) return;

        var toIndex = SharedEntries.Count(e => !ReferenceEquals(e, entry) && e.Order < entry.Order);
        if (toIndex != fromIndex) SharedEntries.Move(fromIndex, toIndex);
    }

    private static void OnEntriesChanged(LibraryState state, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems != null)
            foreach (NamedGraphSnapshot removed in e.OldItems)
                removed.PropertyChanged -= state.EntryPropertyChangedHandler;

        if (e.NewItems != null)
            foreach (NamedGraphSnapshot added in e.NewItems)
                added.PropertyChanged += state.EntryPropertyChangedHandler;
    }

    // 名前・順序の変更を、そのグラフを参照するエフェクトへ伝える。
    // エフェクト側のプロパティ経由でプロジェクトファイルに保存される。
    private static void OnEntryPropertyChanged(
        LibraryState state, object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not NamedGraphSnapshot entry) return;
        if (e.PropertyName is not (nameof(NamedGraphSnapshot.Name) or nameof(NamedGraphSnapshot.Order))) return;

        List<IGraphLibrarySubscriber> targets = [];
        lock (state.Gate)
        {
            if (state.Subscribers.TryGetValue(entry.Id, out var list))
                foreach (var weak in list)
                    if (weak.TryGetTarget(out var target))
                        targets.Add(target);
        }

        foreach (var target in targets)
            target.ApplyLibraryMetadata(entry.Name, entry.Order, state.ProjectSession);
    }

    private static NodeGraph CreateDefaultGraph()
    {
        var graph = new NodeGraph();

        var inputNode = new ArgumentsNode(
            new PortDefinition("InputImage", typeof(ImageWrapper)),
            new PortDefinition("FrameIndex", typeof(int))
        )
        {
            Id = Guid.NewGuid()
        };

        var outputNode = new ReturnNode(
            new PortDefinition("OutputImage", typeof(ImageWrapper))
        )
        {
            Id = Guid.NewGuid()
        };

        graph.AddNode(inputNode);
        graph.AddNode(outputNode);

        graph.SetVisualState(inputNode.Id, 100, 100);
        graph.SetVisualState(outputNode.Id, 500, 100);

        graph.Connect(inputNode.Id, "InputImage", outputNode.Id, "OutputImage");

        return graph;
    }

    private void LoadStateCore(List<NamedGraphSnapshot> restored)
    {
        lock (_lock)
        {
            // 既存のエントリーはエフェクト側（プロジェクトに保存された最新の内容）が正なので上書きしない。
            // ToolState はツールが非表示だった間の変更を含まない古い内容の場合がある。
            foreach (var saved in restored.OrderBy(e => e.Order))
                if (!TryGetEntry(saved.Id, out _))
                {
                    if (_pendingMetadata.Remove(saved.Id, out var pending))
                    {
                        if (!string.IsNullOrEmpty(pending.Name)) saved.Name = pending.Name;
                        if (pending.Order is { } pendingOrder) saved.Order = pendingOrder;
                    }

                    Entries.Add(saved);
                    SortEntry(saved);
                }
        }

        OnPropertyChanged(nameof(Entries));
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    private sealed class LibraryState
    {
        public readonly ObservableCollection<NamedGraphSnapshot> Entries = [];
        public readonly NotifyCollectionChangedEventHandler EntriesChangedHandler;
        public readonly PropertyChangedEventHandler EntryPropertyChangedHandler;
        public readonly Lock Gate = new();
        public readonly Dictionary<Guid, (string? Name, int? Order)> PendingMetadata = new();
        public readonly Dictionary<Guid, NamedGraphSnapshot> RemovedEntries = new();
        public readonly Dictionary<Guid, List<WeakReference<IGraphLibrarySubscriber>>> Subscribers = new();

        public LibraryState(ProjectSessionId? projectSession)
        {
            ProjectSession = projectSession;
            EntryPropertyChangedHandler = (sender, args) =>
                OnEntryPropertyChanged(this, sender, args);
            EntriesChangedHandler = (sender, args) =>
                OnEntriesChanged(this, args);
            Entries.CollectionChanged += EntriesChangedHandler;
        }

        public ProjectSessionId? ProjectSession { get; }
    }
}
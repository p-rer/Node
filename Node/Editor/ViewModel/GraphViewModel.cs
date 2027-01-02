using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Node.Editor.Command;
using Node.Graph;
using Node.Graph.Events;
using Node.Graph.Port;
using Node.Graph.Snapshot;
using Node.Localize;
using Node.Nodes.Func;
using Node.Utility;
using YukkuriMovieMaker.Commons;
using VisualStateChangedEventArgs =
    Node.Graph.Events.VisualStateChangedEventArgs;

namespace Node.Editor.ViewModel;

public sealed class GraphViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly NodeGraph _graph;
    private readonly EventHandler _graphUpdatedHandler;
    private int _syncQueued;
    private int _nextNodeZOrder;
    private double _width;
    private double _height;
    private double _zoom = 1.0;
    private double _panX;
    private double _panY;
    private readonly MatrixTransform _cameraTransform = new();
    private readonly Dictionary<ConnectionViewModel, int> _connectionOrder = [];
    private static readonly IReadOnlySet<string> EmptyPortNameSet =
        new HashSet<string>(StringComparer.Ordinal);

    public GraphViewModel(NodeGraph graph, NodeEditorViewModel nodeEditorViewModel, IEditorInfo? editorInfo = null)
    {
        _graph = graph;
        ParentEditor = nodeEditorViewModel;
        EditorInfo = editorInfo;
        _graphUpdatedHandler = (_, _) => RequestSync();

        _graph.GraphChanged += OnGraphChanged;
        ParentEditor.GraphUpdated += _graphUpdatedHandler;

        SyncFromGraph();

        AddNodeCommand = new RelayCommand<Type>(AddNode);
        DeleteNodeCommand = new RelayCommand<Guid>(DeleteNode);
        ConnectPortsCommand = new RelayCommand<(PortViewModel From, PortViewModel To)>(ConnectPorts);
        DisconnectCommand = new RelayCommand<ConnectionViewModel>(Disconnect);
    }

    internal bool IsDisposed { get; private set; }

    public NodeEditorViewModel ParentEditor { get; }
    public ObservableCollection<NodeViewModel> Nodes { get; } = [];
    public ObservableCollection<ConnectionViewModel> Connections { get; } = [];
    public ObservableCollection<ConnectionViewModel> ProblemConnections { get; } = [];
    public ObservableCollection<ConnectionViewModel> VisibleConnections { get; } = [];
    public ObservableCollection<ConnectionViewModel> VisibleProblemConnections { get; } = [];

    public IEditorInfo? EditorInfo
    {
        get;
        internal set => SetField(ref field, value);
    }

    public PortViewModel? DraggingFromPort
    {
        get;
        set
        {
            if (!SetField(ref field, value)) return;
            HoveringPort = null;
        }
    }

    public Point? TemporaryEndPoint
    {
        get;
        set => SetField(ref field, value);
    }

    public PortViewModel? HoveringPort
    {
        get;
        set
        {
            if (!SetField(ref field, value)) return;
            ConnectionRejectionMessage = CreateConnectionRejectionMessage(DraggingFromPort, value);
        }
    }

    public string? ConnectionRejectionMessage
    {
        get;
        private set => SetField(ref field, value);
    }

    public Point? PendingContextPoint
    {
        get;
        set => SetField(ref field, value);
    }

    public ICommand AddNodeCommand { get; }
    public ICommand DeleteNodeCommand { get; }
    public ICommand ConnectPortsCommand { get; }
    public ICommand DisconnectCommand { get; }

    public ObservableCollection<NodeViewModel> SelectedNodes { get; } = [];

    public double Zoom
    {
        get => _zoom;
        set
        {
            if (SetField(ref _zoom, value))
                UpdateCameraTransform();
        }
    }

    public double PanX
    {
        get => _panX;
        set
        {
            if (SetField(ref _panX, value))
                UpdateCameraTransform();
        }
    }

    public double PanY
    {
        get => _panY;
        set
        {
            if (SetField(ref _panY, value))
                UpdateCameraTransform();
        }
    }

    public MatrixTransform CameraTransform => _cameraTransform;

    internal void SetCamera(double zoom, double panX, double panY)
    {
        var changed = false;
        if (!EqualityComparer<double>.Default.Equals(_zoom, zoom))
        {
            _zoom = zoom;
            OnPropertyChanged(nameof(Zoom));
            changed = true;
        }

        if (!EqualityComparer<double>.Default.Equals(_panX, panX))
        {
            _panX = panX;
            OnPropertyChanged(nameof(PanX));
            changed = true;
        }

        if (!EqualityComparer<double>.Default.Equals(_panY, panY))
        {
            _panY = panY;
            OnPropertyChanged(nameof(PanY));
            changed = true;
        }

        if (changed)
            UpdateCameraTransform();
    }

    internal void PanBy(double deltaX, double deltaY)
    {
        SetCamera(Zoom, PanX + deltaX, PanY + deltaY);
    }

    internal void ZoomAt(Point viewportPoint, double newZoom)
    {
        if (_zoom <= 0)
            return;

        var ratio = newZoom / _zoom;
        SetCamera(
            newZoom,
            viewportPoint.X - (viewportPoint.X - _panX) * ratio,
            viewportPoint.Y - (viewportPoint.Y - _panY) * ratio);
    }

    private void UpdateCameraTransform()
    {
        _cameraTransform.Matrix = new Matrix(_zoom, 0, 0, _zoom, _panX, _panY);
        OnPropertyChanged(nameof(CameraTransform));
    }

    public double Width
    {
        get => _width;
        set => SetField(ref _width, value);
    }

    public double Height
    {
        get => _height;
        set => SetField(ref _height, value);
    }

    /// <summary>
    ///     タブを閉じる際に呼び出す。_graph.GraphChanged と ParentEditor.GraphUpdated への
    ///     購読を解除しないと、閉じた後もこの VM がグラフ変更に反応し続けてしまう。
    /// </summary>
    public void Dispose()
    {
        if (IsDisposed) return;
        IsDisposed = true;

        _graph.GraphChanged -= OnGraphChanged;
        ParentEditor.GraphUpdated -= _graphUpdatedHandler;

        foreach (var node in Nodes)
            node.Dispose();
        Nodes.Clear();

        foreach (var connection in Connections)
            connection.Dispose();
        Connections.Clear();
        ProblemConnections.Clear();
        VisibleConnections.Clear();
        VisibleProblemConnections.Clear();
        _connectionOrder.Clear();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    internal void UpdateVisibleConnections(IEnumerable<ConnectionViewModel> visibleConnections)
    {
        var visible = visibleConnections as HashSet<ConnectionViewModel>
                      ?? visibleConnections.ToHashSet();
        var orderedVisible = visible
            .Where(_connectionOrder.ContainsKey)
            .OrderBy(connection => _connectionOrder[connection])
            .ToArray();
        ReconcileVisibleCollection(VisibleConnections, orderedVisible);
        ReconcileVisibleCollection(
            VisibleProblemConnections,
            orderedVisible.Where(connection => connection.HasProblem).ToArray());
    }

    private static void ReconcileVisibleCollection(
        ObservableCollection<ConnectionViewModel> current,
        IReadOnlyList<ConnectionViewModel> desired)
    {
        var desiredSet = desired.ToHashSet();
        for (var i = current.Count - 1; i >= 0; i--)
            if (!desiredSet.Contains(current[i]))
                current.RemoveAt(i);

        for (var targetIndex = 0; targetIndex < desired.Count; targetIndex++)
        {
            var connection = desired[targetIndex];
            if (targetIndex < current.Count && ReferenceEquals(current[targetIndex], connection))
                continue;

            var existingIndex = current.IndexOf(connection);
            if (existingIndex >= 0)
                current.Move(existingIndex, targetIndex);
            else
                current.Insert(targetIndex, connection);
        }

        while (current.Count > desired.Count)
            current.RemoveAt(current.Count - 1);
    }

    /// <summary>
    ///     グラフの現在状態を Nodes/Connections へ差分反映する。
    ///     通常は GraphChanged/GraphUpdated イベント経由で自動的に呼ばれるが、
    ///     Undo/Redo がプロパティセッタを経由せずグラフを書き換えるような実装だと、
    ///     そのイベントチェーンが発火せず、パネルの表示が古いままになることがある。
    ///     そのための保険として、パネルがアクティブになったタイミングなどで
    ///     外部から明示的に呼び直せるようにしておく。
    /// </summary>
    public void Refresh()
    {
        RequestSync();
    }

    /// <summary>
    ///     SyncFromGraph を後続のディスパッチャー処理へ回し、短時間の複数要求は 1 回にまとめる。
    ///     要求はレイアウトやバインディング更新の最中にも届くため、その場で Nodes/Connections を
    ///     書き換えると、測定中のパネルの子要素が消えて例外になる。
    /// </summary>
    private void RequestSync()
    {
        if (IsDisposed) return;

        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null)
        {
            SyncFromGraph();
            return;
        }

        if (Interlocked.Exchange(ref _syncQueued, 1) != 0) return;

        dispatcher.BeginInvoke(new Action(() =>
        {
            Interlocked.Exchange(ref _syncQueued, 0);
            if (IsDisposed) return;

            try
            {
                SyncFromGraph();
            }
            catch (Exception ex) when (!ExceptionPolicy.IsFatal(ex))
            {
                Debug.WriteLine($"[GraphViewModel] SyncFromGraph failed: {ex}");
            }
        }));
    }

    private void UpdatePortValue(ValueChangedEventArgs e)
    {
        var node = Nodes.FirstOrDefault(n => n.Id == e.NodeId);
        node?.UpdateInputValueIfMaterialized(e.PortName, e.NewValue);
    }

    private void SyncFromGraph()
    {
        var selectedIds = SelectedNodes.Select(node => node.Id).ToHashSet();

        lock (_graph.GraphLock)
        {
            // NodeLogic が同一で端子構成も変わっていない VM は使い回す。作り直すとノードの View が
            // 破棄され、ドラッグ中のマウスキャプチャや選択、編集中のコントロールの状態が失われる。
            var existing = new Dictionary<Guid, NodeViewModel>();
            foreach (var oldVm in Nodes)
                existing[oldVm.Id] = oldVm;

            var resolved = new Dictionary<Guid, NodeViewModel>();
            var order = new List<NodeViewModel>();
            var created = new List<NodeViewModel>();
            foreach (var node in _graph.Nodes.Values)
            {
                NodeViewModel vm;
                var previousZOrder = existing.TryGetValue(node.Id, out var reusable)
                    ? reusable.ZOrder
                    : 0;
                if (reusable != null && reusable.IsBackedBy(node))
                    vm = reusable;
                else
                    try
                    {
                        vm = new NodeViewModel(node, _graph, this);
                        created.Add(vm);
                    }
                    catch (Exception ex) when (!ExceptionPolicy.IsFatal(ex))
                    {
                        Debug.WriteLine($"[GraphViewModel] Failed to build NodeViewModel for {node.Id}: {ex}");
                        continue;
                    }

                vm.ZOrder = previousZOrder > 0 ? previousZOrder : NextNodeZOrder();
                _nextNodeZOrder = Math.Max(_nextNodeZOrder, vm.ZOrder);
                resolved[node.Id] = vm;
                order.Add(vm);
            }

            // Node VM identity and draw order are retained independently of the model collection order.
            var keep = order.ToHashSet();
            var claimed = new HashSet<Guid>();
            for (var i = Nodes.Count - 1; i >= 0; i--)
            {
                var vm = Nodes[i];
                if (resolved.TryGetValue(vm.Id, out var next) && claimed.Add(vm.Id))
                {
                    if (ReferenceEquals(vm, next)) continue;
                    vm.Dispose();
                    Nodes[i] = next;
                }
                else
                {
                    if (!keep.Contains(vm))
                        vm.Dispose();
                    Nodes.RemoveAt(i);
                }
            }

            var present = Nodes.ToHashSet();
            foreach (var vm in order)
                if (!present.Contains(vm))
                    Nodes.Add(vm);

            var newSelection = new List<NodeViewModel>();
            foreach (var vm in Nodes)
            {
                var selected = selectedIds.Contains(vm.Id);
                vm.IsSelected = selected;
                if (selected)
                    newSelection.Add(vm);
            }

            if (!SelectedNodes.SequenceEqual(newSelection))
            {
                SelectedNodes.Clear();
                foreach (var vm in newSelection)
                    SelectedNodes.Add(vm);
            }

            // Keep unchanged connection VMs and their retained DrawingVisuals. A graph sync must
            // not tear down every edge when an unrelated node or value changes.
            // Use queues instead of ToDictionary so malformed duplicate edges cannot abort
            // synchronization before the renderer gets a chance to recover the graph.
            var reusableConnections = Connections
                .GroupBy(connection => (connection.FromNodeId, connection.FromPortName,
                    connection.ToNodeId, connection.ToPortName))
                .ToDictionary(group => group.Key, group => new Queue<ConnectionViewModel>(group));
            var desiredConnections = new List<ConnectionViewModel>();

            foreach (var conn in _graph.Connections)
            {
                if (!resolved.TryGetValue(conn.FromId, out var fromNode) ||
                    !resolved.TryGetValue(conn.ToId, out var toNode))
                    continue;

                var key = (conn.FromId, conn.FromPort, conn.ToId, conn.ToPort);
                if (reusableConnections.TryGetValue(key, out var candidates) && candidates.Count > 0)
                {
                    var existingConnection = candidates.Dequeue();
                    if (existingConnection.IsBoundToNodes(fromNode, toNode))
                    {
                        desiredConnections.Add(existingConnection);
                        continue;
                    }

                    existingConnection.Dispose();
                    Connections.Remove(existingConnection);
                }

                desiredConnections.Add(new ConnectionViewModel(conn, fromNode, toNode));
            }

            foreach (var obsolete in reusableConnections.Values.SelectMany(queue => queue))
            {
                obsolete.Dispose();
                Connections.Remove(obsolete);
            }

            var desiredSet = desiredConnections.ToHashSet();
            for (var i = Connections.Count - 1; i >= 0; i--)
                if (!desiredSet.Contains(Connections[i]))
                {
                    Connections[i].Dispose();
                    Connections.RemoveAt(i);
                }

            var currentSet = Connections.ToHashSet();
            foreach (var connection in desiredConnections)
                if (currentSet.Add(connection))
                    Connections.Add(connection);

            var connectedInputNamesByNode = Connections
                .GroupBy(connection => connection.ToNodeId)
                .ToDictionary(
                    group => group.Key,
                    group => (IReadOnlySet<string>)group.Select(connection => connection.ToPortName)
                        .ToHashSet(StringComparer.Ordinal));
            var connectedOutputNamesByNode = Connections
                .GroupBy(connection => connection.FromNodeId)
                .ToDictionary(
                    group => group.Key,
                    group => (IReadOnlySet<string>)group.Select(connection => connection.FromPortName)
                        .ToHashSet(StringComparer.Ordinal));
            foreach (var node in Nodes)
            {
                var inputNames = connectedInputNamesByNode.TryGetValue(node.Id, out var inputs)
                    ? inputs
                    : EmptyPortNameSet;
                var outputNames = connectedOutputNamesByNode.TryGetValue(node.Id, out var outputs)
                    ? outputs
                    : EmptyPortNameSet;
                node.SynchronizeConnectedEndpoints(inputNames, outputNames);
            }

            // Keep the canonical order in an index so viewport updates sort only their visible subset.
            _connectionOrder.Clear();
            for (var connectionIndex = 0; connectionIndex < Connections.Count; connectionIndex++)
                _connectionOrder[Connections[connectionIndex]] = connectionIndex;

            // A removed/replaced connection must leave the viewport collections immediately;
            // waiting for the next layout pass could retain a visual referencing disposed ports.
            for (var i = VisibleConnections.Count - 1; i >= 0; i--)
                if (!currentSet.Contains(VisibleConnections[i]))
                    VisibleConnections.RemoveAt(i);
            for (var i = VisibleProblemConnections.Count - 1; i >= 0; i--)
                if (!currentSet.Contains(VisibleProblemConnections[i]) ||
                    !VisibleProblemConnections[i].HasProblem)
                    VisibleProblemConnections.RemoveAt(i);

            // The WPF hit-test/tooltip overlay is needed only for incompatible edges.
            var desiredProblems = desiredConnections.Where(connection => connection.HasProblem).ToHashSet();
            for (var i = ProblemConnections.Count - 1; i >= 0; i--)
                if (!desiredProblems.Contains(ProblemConnections[i]))
                    ProblemConnections.RemoveAt(i);
            var currentProblems = ProblemConnections.ToHashSet();
            foreach (var connection in desiredConnections)
                if (connection.HasProblem && currentProblems.Add(connection))
                    ProblemConnections.Add(connection);

            // Preserve the established ordering: initialize defaults after all node and
            // connection model synchronization is complete, without creating PortViewModels.
            foreach (var node in created)
                node.InitializeInputDefaults();

        }
    }

    private void OnGraphChanged(object? sender, GraphChangedEventArgs e)
    {
        switch (e)
        {
            case NodeAddedEventArgs added:
            {
                NodeViewModel vm;
                try
                {
                    vm = new NodeViewModel(added.Node, _graph, this);
                }
                catch (Exception ex) when (!ExceptionPolicy.IsFatal(ex))
                {
                    Debug.WriteLine($"[GraphViewModel] Failed to build NodeViewModel for {added.NodeId}: {ex}");
                    break;
                }

                vm.InitializeInputDefaults();
                vm.ZOrder = NextNodeZOrder();
                Nodes.Add(vm);
                break;
            }

            case NodeRemovedEventArgs removed:
            {
                var node = Nodes.FirstOrDefault(n => n.Id == removed.NodeId);
                if (node != null)
                {
                    node.Dispose();
                    Nodes.Remove(node);
                }

                break;
            }

            case ConnectionChangedEventArgs:
            {
                RequestSync();
                break;
            }

            case ValueChangedEventArgs valueChanged:
            {
                UpdatePortValue(valueChanged);
                break;
            }

            case VisualStateChangedEventArgs visualStateChanged:
            {
                var node = Nodes.FirstOrDefault(nodeViewModel => nodeViewModel.Id == visualStateChanged.NodeId);
                if (node == null) break;
                node.X = visualStateChanged.NewState.X;
                node.Y = visualStateChanged.NewState.Y;
                break;
            }
        }
    }

    private void AddNode(Type? nodeType)
    {
        if (nodeType == null) return;

        lock (_graph.GraphLock)
        {
            _graph.BeginEdit();
            try
            {
                var node = (NodeLogic)Activator.CreateInstance(nodeType)!;
                node.Id = Guid.NewGuid();

                _graph.AddNode(node);

                var pos = PendingContextPoint ?? new Point(100, 100);
                _graph.SetVisualState(node.Id, pos.X, pos.Y);
            }
            finally
            {
                _graph.EndEdit();
            }
        }
    }

    internal void DeleteSelectedNode()
    {
        var nodeIds = SelectedNodes
            .Where(nodeVm =>
                nodeVm.NodeLogic.GetType() != typeof(ArgumentsNode) &&
                nodeVm.NodeLogic.GetType() != typeof(ReturnNode))
            .Select(vm => vm.Id)
            .ToList();

        lock (_graph.GraphLock)
        {
            _graph.BeginEdit();
            try
            {
                foreach (var nodeId in nodeIds)
                    _graph.RemoveNode(nodeId);
            }
            finally
            {
                _graph.EndEdit();
            }
        }
    }

    private void DeleteNode(Guid nodeId)
    {
        lock (_graph.GraphLock)
        {
            _graph.BeginEdit();
            try
            {
                _graph.RemoveNode(nodeId);
            }
            finally
            {
                _graph.EndEdit();
            }
        }
    }

    internal void ApplyArgumentPorts(Guid nodeId, PortDefinition[] definitions)
    {
        lock (_graph.GraphLock)
        {
            _graph.BeginEdit();
            try
            {
                _graph.ReplaceArgumentPorts(nodeId, definitions);
            }
            finally
            {
                _graph.EndEdit();
            }
        }
    }

    internal void ApplySubGraphPorts(Guid nodeId, bool outputs, PortDefinition[] definitions)
    {
        lock (_graph.GraphLock)
        {
            if (!_graph.Nodes.TryGetValue(nodeId, out var logic) || logic is not ISubGraphPortNode node)
                return;

            NodeLogic? childNode = outputs ? node.InnerReturn : node.InnerArguments;
            if (childNode == null)
                return;

            _graph.BeginEdit();
            try
            {
                var affectedConnections = outputs
                    ? _graph.Connections.Where(c => c.FromId == nodeId).ToList()
                    : _graph.Connections.Where(c => c.ToId == nodeId).ToList();

                foreach (var connection in affectedConnections)
                    _graph.DisconnectSilently(connection.FromId, connection.FromPort, connection.ToId,
                        connection.ToPort);

                if (!node.Graph.ReplaceArgumentPorts(childNode.Id, definitions))
                {
                    foreach (var connection in affectedConnections)
                        _graph.Connect(connection.FromId, connection.FromPort, connection.ToId, connection.ToPort);
                    return;
                }

                node.SyncPorts();

                foreach (var connection in affectedConnections)
                {
                    var portName = outputs ? connection.FromPort : connection.ToPort;

                    var portExists = outputs
                        ? logic.Outputs.ContainsKey(portName)
                        : logic.Inputs.ContainsKey(portName);

                    if (portExists)
                        _graph.Connect(connection.FromId, connection.FromPort, connection.ToId, connection.ToPort);
                }

                _graph.OnGraphChanged(new ConnectionChangedEventArgs(null, null, nodeId, null));
            }
            finally
            {
                _graph.EndEdit();
            }
        }
    }

    private void ConnectPorts((PortViewModel A, PortViewModel B) ports)
    {
        var p1 = ports.A;
        var p2 = ports.B;

        if (p1.Direction == p2.Direction)
            return;

        var from = p1.Direction == PortDirection.Output ? p1 : p2;
        var to = p1.Direction == PortDirection.Input ? p1 : p2;

        lock (_graph.GraphLock)
        {
            if (_graph.WouldCreateCycle(from.NodeId, to.NodeId))
                return;

            _graph.BeginEdit();
            try
            {
                _graph.Connect(
                    from.NodeId, from.Name,
                    to.NodeId, to.Name
                );
            }
            finally
            {
                _graph.EndEdit();
            }
        }
    }

    /// <summary>
    ///     ConnectPorts / NodeGraph.Connect が接続を拒否する場合に、その理由の表示文言を返す。
    /// </summary>
    private string? CreateConnectionRejectionMessage(PortViewModel? source, PortViewModel? target)
    {
        if (source is null || target is null || ReferenceEquals(source, target))
            return null;

        if (source.Direction == target.Direction)
            return source.Direction == PortDirection.Output
                ? TextUi.ConnectionRejectedBothOutputs
                : TextUi.ConnectionRejectedBothInputs;

        var from = source.Direction == PortDirection.Output ? source : target;
        var to = source.Direction == PortDirection.Input ? source : target;

        ConnectionRejection rejection;
        lock (_graph.GraphLock)
        {
            rejection = _graph.GetConnectionRejection(from.NodeId, from.Name, to.NodeId, to.Name);
        }

        return rejection switch
        {
            ConnectionRejection.Cycle => TextUi.ConnectionRejectedCycle,
            ConnectionRejection.IncompatibleTypes =>
                ConnectionViewModel.CreateProblemMessage(
                    from.ValueType, to.ValueType, from.Context, to.Context)
                ?? TextUi.ConnectionRejectedUnknown,
            ConnectionRejection.PortNotFound => TextUi.ConnectionRejectedUnknown,
            _ => null
        };
    }

    private void Disconnect(ConnectionViewModel? connection)
    {
        if (connection == null) return;
        lock (_graph.GraphLock)
        {
            _graph.BeginEdit();
            try
            {
                _graph.Disconnect(
                    connection.FromNodeId, connection.FromPortName,
                    connection.ToNodeId, connection.ToPortName
                );
            }
            finally
            {
                _graph.EndEdit();
            }
        }
    }

    public void SelectAll()
    {
        // SelectAll preserves the current draw order instead of promoting every selected node.
        foreach (var node in Nodes)
        {
            if (SelectedNodes.Contains(node)) continue;
            SelectedNodes.Add(node);
            node.IsSelected = true;
        }
    }

    internal void RestoreSelection(IEnumerable<Guid> selectedNodeIds)
    {
        var selectedIds = selectedNodeIds.ToHashSet();
        SelectedNodes.Clear();

        foreach (var node in Nodes)
        {
            node.IsSelected = selectedIds.Contains(node.Id);
            if (node.IsSelected)
                SelectedNodes.Add(node);
        }
    }

    public void ClearSelection()
    {
        foreach (var n in SelectedNodes)
            n.IsSelected = false;

        SelectedNodes.Clear();
    }

    public void ApplyRectSelection(Rect rect, bool additive)
    {
        if (!additive)
            ClearSelection();

        foreach (var node in Nodes.ToList())
        {
            var nodeRect = new Rect(node.X * Zoom + PanX, node.Y * Zoom + PanY, node.Width * Zoom, node.Height * Zoom);

            if (rect.IntersectsWith(nodeRect))
                AddToSelection(node);
        }
    }

    public void ApplyLassoSelection(IReadOnlyList<Point> polygon, bool additive)
    {
        if (polygon.Count < 3) return;

        if (!additive)
            ClearSelection();

        foreach (var node in Nodes.ToList())
        {
            var center = TransformToScreen(new Point(
                node.X + node.Width / 2,
                node.Y + node.Height / 2));

            if (IsPointInPolygon(center))
                AddToSelection(node);
        }

        return;

        bool IsPointInPolygon(Point p)
        {
            var inside = false;

            for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
            {
                var pi = polygon[i];
                var pj = polygon[j];

                var intersect =
                    pi.Y > p.Y != pj.Y > p.Y &&
                    p.X < (pj.X - pi.X) * (p.Y - pi.Y) / (pj.Y - pi.Y) + pi.X;

                if (intersect)
                    inside = !inside;
            }

            return inside;
        }
    }

    public void AddToSelection(NodeViewModel node)
    {
        if (!SelectedNodes.Contains(node))
        {
            SelectedNodes.Add(node);
            node.IsSelected = true;
        }

        node.ZOrder = NextNodeZOrder();
    }

    private int NextNodeZOrder()
    {
        if (_nextNodeZOrder == int.MaxValue)
        {
            var ordered = Nodes.OrderBy(node => node.ZOrder).ToArray();
            for (var i = 0; i < ordered.Length; i++)
                ordered[i].ZOrder = i + 1;
            _nextNodeZOrder = ordered.Length;
        }

        return ++_nextNodeZOrder;
    }

    public void SelectSingle(NodeViewModel node)
    {
        ClearSelection();
        AddToSelection(node);
    }

    public void BeginNodeDrag(NodeViewModel origin)
    {
        if (!SelectedNodes.Contains(origin)) SelectSingle(origin);
    }

    public void UpdateNodeDrag(Vector delta)
    {
        foreach (var nodeVm in SelectedNodes)
        {
            nodeVm.X += delta.X;
            nodeVm.Y += delta.Y;
        }
    }

    public void EndNodeDrag()
    {
        lock (_graph.GraphLock)
        {
            _graph.BeginEdit();
            try
            {
                foreach (var nodeVm in SelectedNodes)
                    nodeVm.CommitPosition();
            }
            finally
            {
                _graph.EndEdit();
            }
        }
    }

    public Point TransformToCanvas(Point screenPoint)
    {
        return new Point(
            (screenPoint.X - PanX) / Zoom,
            (screenPoint.Y - PanY) / Zoom
        );
    }

    public Point TransformToScreen(Point canvasPoint)
    {
        return new Point(
            canvasPoint.X * Zoom + PanX,
            canvasPoint.Y * Zoom + PanY
        );
    }

    internal void Copy(out GraphSnapshot? clipboard)
    {
        if (SelectedNodes.Count == 0)
        {
            clipboard = null;
            return;
        }

        var selectedIds = SelectedNodes.Where(nodeVm =>
                nodeVm.NodeLogic.GetType() != typeof(ArgumentsNode) && nodeVm.NodeLogic.GetType() != typeof(ReturnNode))
            .Select(n => n.Id)
            .ToHashSet();

        if (selectedIds.Count == 0)
        {
            clipboard = null;
            return;
        }

        GraphSnapshot fullSnapshot;
        lock (_graph.GraphLock)
        {
            fullSnapshot = Serializer.Create(_graph);
        }

        var tempGraph = new GraphSnapshot();

        tempGraph.Nodes.AddRange(fullSnapshot.Nodes.Where(n => selectedIds.Contains(n.Id)));
        tempGraph.Connections.AddRange(fullSnapshot.Connections.Where(c =>
            selectedIds.Contains(c.FromId) && selectedIds.Contains(c.ToId)));

        foreach (var typeName in tempGraph.Nodes.Select(n => n.TypeName).Distinct())
        {
            if (fullSnapshot.EffectTypeNames.TryGetValue(typeName, out var effectName))
                tempGraph.EffectTypeNames[typeName] = effectName;
            if (fullSnapshot.BrushTypeNames.TryGetValue(typeName, out var brushName))
                tempGraph.BrushTypeNames[typeName] = brushName;
        }

        clipboard = tempGraph;
        CommandManager.InvalidateRequerySuggested();
    }

    internal void Paste(GraphSnapshot? clipboard)
    {
        if (clipboard == null)
            return;

        var tempGraph = Serializer.Restore(clipboard);

        foreach (var kv in tempGraph.Nodes.ToList())
            if (kv.Value.GetType() == typeof(ArgumentsNode) || kv.Value.GetType() == typeof(ReturnNode))
                tempGraph.RemoveNode(kv.Key);

        var nodes = tempGraph.Nodes.Values.ToList();
        if (nodes.Count == 0)
            return;

        var positions = nodes.Select(n =>
        {
            if (tempGraph.VisualStates.TryGetValue(n.Id, out var vs))
                return new Point(vs.X, vs.Y);

            return new Point(0, 0);
        }).ToList();

        var minX = positions.Min(p => p.X);
        var minY = positions.Min(p => p.Y);

        var anchor = PendingContextPoint ?? new Point(minX + 50, minY + 50);
        var dx = anchor.X - minX;
        var dy = anchor.Y - minY;

        var idMapping = new Dictionary<Guid, Guid>();

        lock (_graph.GraphLock)
        {
            _graph.BeginEdit();
            try
            {
                foreach (var node in nodes)
                {
                    var oldId = node.Id;
                    var newId = Guid.NewGuid();

                    idMapping[oldId] = newId;
                    node.Id = newId;

                    var dynamicValues = node.Inputs
                        .Where(kv => kv.Key.Contains('.') && kv.Value.LocalValue != null)
                        .ToDictionary(kv => kv.Key, kv => kv.Value.LocalValue);

                    _graph.AddNode(node);

                    foreach (var (key, value) in dynamicValues)
                        if (node.Inputs.TryGetValue(key, out var port))
                            port.SetValue(value);

                    if (tempGraph.VisualStates.TryGetValue(oldId, out var oldVisualState))
                        _graph.SetVisualState(newId, oldVisualState.X + dx, oldVisualState.Y + dy);
                }

                foreach (var conn in tempGraph.Connections)
                    if (idMapping.TryGetValue(conn.FromId, out var newFromId) &&
                        idMapping.TryGetValue(conn.ToId, out var newToId))
                        _graph.Connect(newFromId, conn.FromPort, newToId, conn.ToPort);
            }
            finally
            {
                _graph.EndEdit();
            }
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
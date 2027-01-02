using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using Node.Editor.ViewModel;

namespace Node.Editor.View;

/// <summary>
/// Realizes only nodes near the current graph viewport. Existing NodeView and PortView instances
/// remain the interactive surface, so WPF routed input, mouse capture, focus, and embedded editors
/// continue to use their original event path.
/// </summary>
public sealed class GraphNodePanel : VirtualizingPanel
{
    private const double CellSize = 512;
    private const double OverscanPixels = 320;
    private const double ViewportRefreshLeadPixels = 80;
    private const double MaximumIndexedCellsPerNode = 256;
    private const double MaximumQueryCells = 16384;
    private const int MaximumConnectionIndexLevel = 32;

    private readonly Dictionary<NodeViewModel, Rect> _bounds = [];
    private readonly Dictionary<NodeViewModel, int> _indices = [];
    private readonly Dictionary<NodeViewModel, CellKey[]> _nodeCells = [];
    private readonly Dictionary<CellKey, HashSet<NodeViewModel>> _cells = [];
    private readonly Dictionary<ConnectionViewModel, Rect> _connectionBounds = [];
    private readonly Dictionary<ConnectionViewModel, EdgeCellKey[]> _connectionCells = [];
    private readonly Dictionary<EdgeCellKey, HashSet<ConnectionViewModel>> _connectionBuckets = [];
    private readonly Dictionary<NodeViewModel, HashSet<ConnectionViewModel>> _connectionsByNode = [];
    private readonly HashSet<ConnectionViewModel> _unindexedConnections = [];
    private readonly Dictionary<Guid, NodeViewModel> _nodesById = [];
    private readonly HashSet<NodeViewModel> _overflowNodes = [];
    private readonly HashSet<NodeViewModel> _observedNodes = [];
    private readonly Dictionary<INotifyCollectionChanged, NodeViewModel> _collectionOwners =
        new(ReferenceEqualityComparer.Instance);
    private GraphViewModel? _graph;
    private INotifyCollectionChanged? _connectionsCollection;
    private bool _indexDirty = true;
    private bool _connectionIndexDirty = true;
    private bool _visibleConnectionsUpdateQueued;
    private HashSet<ConnectionViewModel>? _pendingVisibleConnections;
    private Rect _realizedViewport = Rect.Empty;
    private bool _cameraChangedSinceLastMeasure;
    private readonly DispatcherTimer _viewportIdleTimer;
    private readonly DispatcherTimer _endpointRealizationTimer;
    private const int EndpointNodesPerFrame = 2;
    private const int MaximumEndpointRealizationFrames = 24;
    private readonly Queue<NodeViewModel> _endpointRealizationQueue = [];
    private readonly HashSet<NodeViewModel> _queuedEndpointNodes = [];
    private readonly HashSet<NodeViewModel> _realizingEndpointNodes = [];
    private readonly HashSet<PortEndpointState> _endpointsWithoutVisuals = [];
    private readonly Dictionary<NodeViewModel, HashSet<PortEndpointState>> _endpointRequestsByNode = [];
    private readonly Dictionary<NodeViewModel, int> _endpointRealizationAttempts = [];
    private int _lastEndpointRealizationBatchSize;
    private int _viewportMeasurePassCount;
    private int _maxConnectionIndexLevel;

    public GraphNodePanel()
    {
        ClipToBounds = false;
        _viewportIdleTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(180)
        };
        _viewportIdleTimer.Tick += (_, _) =>
        {
            _viewportIdleTimer.Stop();
            if (IsLoaded && _cameraChangedSinceLastMeasure)
                InvalidateMeasure();
        };

        _endpointRealizationTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(16)
        };
        _endpointRealizationTimer.Tick += OnEndpointRealizationTick;

        Loaded += (_, _) =>
        {
            AttachGraph(ResolveGraph());
            InvalidateMeasure();
        };
        Unloaded += (_, _) =>
        {
            _viewportIdleTimer.Stop();
            _endpointRealizationTimer.Stop();
            ClearEndpointRealizationRequests();
            AttachGraph(null);
        };
        DataContextChanged += (_, _) =>
        {
            AttachGraph(ResolveGraph());
            InvalidateMeasure();
        };
    }

    /// <summary>The number of currently realized item containers, useful for diagnostics.</summary>
    public int RealizedItemCount => InternalChildren.Count;
    internal int ViewportMeasurePassCount => _viewportMeasurePassCount;
    internal int MaxConnectionIndexLevel => _maxConnectionIndexLevel;
    internal int LastEndpointRealizationBatchSize => _lastEndpointRealizationBatchSize;
    internal int PendingEndpointRealizationCount => _endpointRealizationQueue.Count;

    protected override Size MeasureOverride(Size availableSize)
    {
        _viewportMeasurePassCount++;
        _cameraChangedSinceLastMeasure = false;
        EnsureGraphAttached();
        EnsureIndex();

        var viewport = GetWorldViewport(availableSize);
        _realizedViewport = viewport;
        var desiredNodes = QueryVisibleNodes(viewport);
        var visibleConnections = QueryVisibleConnectionsForViewport(viewport);
        QueueVisibleConnectionUpdate(visibleConnections);
        UpdateEndpointRealizationRequests(desiredNodes, visibleConnections);
        IncludeNodesForVisibleConnections(desiredNodes);
        IncludeActiveNode(desiredNodes);
        Realize(desiredNodes);

        foreach (UIElement child in InternalChildren)
            child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

        var size = GetViewportSize(availableSize);
        return size;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var owner = ItemsControl.GetItemsOwner(this);
        if (owner == null)
            return finalSize;

        foreach (UIElement child in InternalChildren)
        {
            if (owner.ItemContainerGenerator.ItemFromContainer(child) is not NodeViewModel node)
                continue;

            Panel.SetZIndex(child, node.ZOrder);
            var desired = child.DesiredSize;
            child.Arrange(new Rect(node.X, node.Y, desired.Width, desired.Height));
        }

        return finalSize;
    }

    protected override void OnItemsChanged(object sender, ItemsChangedEventArgs args)
    {
        base.OnItemsChanged(sender, args);

        var owner = ItemsControl.GetItemsOwner(this);
        if (owner != null)
        {
            // The generator has already processed this collection change. Remove only containers
            // whose items no longer belong to the collection; keep surviving controls attached so
            // their focus, capture, editor state, and routed-event ancestry are not interrupted.
            for (var i = InternalChildren.Count - 1; i >= 0; i--)
            {
                var item = owner.ItemContainerGenerator.ItemFromContainer(InternalChildren[i]);
                if (item is not NodeViewModel node || !owner.Items.Contains(node))
                    RemoveInternalChildRange(i, 1);
            }
        }

        _indexDirty = true;
        _connectionIndexDirty = true;
        InvalidateMeasure();
    }

    private void EnsureGraphAttached()
    {
        var graph = ResolveGraph();
        if (!ReferenceEquals(graph, _graph))
            AttachGraph(graph);
    }

    private GraphViewModel? ResolveGraph()
    {
        return ItemsControl.GetItemsOwner(this)?.DataContext as GraphViewModel
               ?? DataContext as GraphViewModel;
    }

    private void AttachGraph(GraphViewModel? graph)
    {
        if (ReferenceEquals(_graph, graph))
            return;

        _viewportIdleTimer.Stop();
        _endpointRealizationTimer.Stop();
        ClearEndpointRealizationRequests();
        _cameraChangedSinceLastMeasure = false;

        if (_graph != null)
        {
            _graph.PropertyChanged -= OnGraphPropertyChanged;
            if (_connectionsCollection != null)
                _connectionsCollection.CollectionChanged -= OnConnectionsChanged;
        }

        if (_graph != null)
            _graph.UpdateVisibleConnections([]);
        _pendingVisibleConnections = null;

        ClearIndex();
        _realizedViewport = Rect.Empty;
        _graph = graph;
        _connectionsCollection = graph?.Connections;
        if (graph != null)
        {
            graph.PropertyChanged += OnGraphPropertyChanged;
            if (_connectionsCollection != null)
                _connectionsCollection.CollectionChanged += OnConnectionsChanged;
        }

        _indexDirty = true;
        InvalidateMeasure();
    }

    private void OnGraphPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(GraphViewModel.CameraTransform))
        {
            // RenderTransform moves the existing scene without layout. Keep the current realized
            // region alive while the viewport remains inside its overscan, and only query/rebuild
            // the item set when the camera approaches that region's boundary.
            _cameraChangedSinceLastMeasure = true;
            _viewportIdleTimer.Stop();
            _viewportIdleTimer.Start();
            if (NeedsViewportRefresh())
                InvalidateMeasure();
            return;
        }

        if (e.PropertyName is null or "" or nameof(GraphViewModel.Width) or nameof(GraphViewModel.Height))
        {
            _realizedViewport = Rect.Empty;
            _viewportIdleTimer.Stop();
            InvalidateMeasure();
        }
    }

    private bool NeedsViewportRefresh()
    {
        if (_graph == null || _realizedViewport.IsEmpty)
            return true;

        var size = GetViewportSize(new Size(ActualWidth, ActualHeight));
        var visible = GetVisibleWorldViewport(size);
        var zoom = _graph.Zoom > 0 ? _graph.Zoom : 1;
        var lead = ViewportRefreshLeadPixels / zoom;
        visible.Inflate(lead, lead);
        return !_realizedViewport.Contains(visible);
    }

    private void OnConnectionsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        _connectionIndexDirty = true;
        _endpointsWithoutVisuals.Clear();
        InvalidateMeasure();
    }

    private void EnsureIndex()
    {
        if (!_indexDirty || _graph == null)
            return;

        ClearNodeSubscriptions();
        _bounds.Clear();
        _indices.Clear();
        _nodeCells.Clear();
        _cells.Clear();
        _nodesById.Clear();
        _overflowNodes.Clear();

        var owner = ItemsControl.GetItemsOwner(this);
        if (owner == null)
            return;

        for (var i = 0; i < owner.Items.Count; i++)
        {
            if (owner.Items[i] is not NodeViewModel node)
                continue;

            _observedNodes.Add(node);
            node.PropertyChanged += OnNodePropertyChanged;
            if (node.IsViewDataCreated)
                SubscribeNodeCollections(node);
            _indices[node] = i;
            _nodesById[node.Id] = node;
            AddNodeToIndex(node);
        }

        _indexDirty = false;
        _connectionIndexDirty = true;
    }

    private void ClearIndex()
    {
        ClearNodeSubscriptions();
        _bounds.Clear();
        _indices.Clear();
        _nodeCells.Clear();
        _cells.Clear();
        _nodesById.Clear();
        _overflowNodes.Clear();
        ClearConnectionIndex();
        _indexDirty = true;
    }

    private void ClearNodeSubscriptions()
    {
        foreach (var node in _observedNodes)
        {
            node.PropertyChanged -= OnNodePropertyChanged;
            if (node.IsViewDataCreated)
            {
                node.InputPorts.CollectionChanged -= OnNodePortsChanged;
                node.OutputPorts.CollectionChanged -= OnNodePortsChanged;
                node.SubGraphs.CollectionChanged -= OnNodePortsChanged;
            }
        }

        _observedNodes.Clear();
        _collectionOwners.Clear();
    }

    private void SubscribeNodeCollections(NodeViewModel node)
    {
        SubscribeNodeCollection(node.InputPorts, node);
        SubscribeNodeCollection(node.OutputPorts, node);
        SubscribeNodeCollection(node.SubGraphs, node);
    }

    private void UnsubscribeNodeCollections(NodeViewModel node)
    {
        foreach (var collection in _collectionOwners
                     .Where(pair => ReferenceEquals(pair.Value, node))
                     .Select(pair => pair.Key)
                     .ToArray())
        {
            collection.CollectionChanged -= OnNodePortsChanged;
            _collectionOwners.Remove(collection);
        }
    }

    private void SubscribeNodeCollection(INotifyCollectionChanged collection, NodeViewModel node)
    {
        if (_collectionOwners.ContainsKey(collection))
            return;
        collection.CollectionChanged += OnNodePortsChanged;
        _collectionOwners.Add(collection, node);
    }

    private void OnNodePropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (sender is not NodeViewModel node)
            return;

        if (e.PropertyName == nameof(NodeViewModel.IsViewDataCreated))
        {
            if (node.IsViewDataCreated)
                SubscribeNodeCollections(node);
            else
                UnsubscribeNodeCollections(node);
            UpdateNodeInIndex(node);
            InvalidateMeasure();
            return;
        }

        if (e.PropertyName == nameof(NodeViewModel.ZOrder))
        {
            if (ItemsControl.GetItemsOwner(this)?.ItemContainerGenerator.ContainerFromItem(node) is UIElement container)
                Panel.SetZIndex(container, node.ZOrder);
            InvalidateArrange();
            return;
        }

        if (e.PropertyName != string.Empty && e.PropertyName != null &&
             e.PropertyName != nameof(NodeViewModel.X) &&
             e.PropertyName != nameof(NodeViewModel.Y) &&
             e.PropertyName != nameof(NodeViewModel.Width) &&
             e.PropertyName != nameof(NodeViewModel.Height) &&
             e.PropertyName != nameof(NodeViewModel.EstimatedHeight))
            return;

        _endpointsWithoutVisuals.Clear();
        UpdateNodeInIndex(node);
        InvalidateMeasure();
    }

    private void OnNodePortsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        _endpointsWithoutVisuals.Clear();
        if (sender is INotifyCollectionChanged collection &&
            _collectionOwners.TryGetValue(collection, out var node))
            UpdateNodeInIndex(node);

        InvalidateMeasure();
    }

    private void UpdateNodeInIndex(NodeViewModel node)
    {
        RemoveNodeFromIndex(node);
        if (_indices.ContainsKey(node))
        {
            _nodesById[node.Id] = node;
            AddNodeToIndex(node);
            UpdateConnectionsForNode(node);
        }
    }

    private void AddNodeToIndex(NodeViewModel node)
    {
        var bounds = GetNodeBounds(node);
        _bounds[node] = bounds;

        if (!TryGetCellRange(bounds, out var minX, out var minY, out var maxX, out var maxY))
        {
            _overflowNodes.Add(node);
            return;
        }

        var count = (double)(maxX - minX + 1) * (maxY - minY + 1);
        if (count > MaximumIndexedCellsPerNode)
        {
            _overflowNodes.Add(node);
            return;
        }

        var occupied = new List<CellKey>((int)count);
        for (var y = minY; y <= maxY; y++)
        for (var x = minX; x <= maxX; x++)
        {
            var key = new CellKey(x, y);
            if (!_cells.TryGetValue(key, out var bucket))
                _cells.Add(key, bucket = []);
            bucket.Add(node);
            occupied.Add(key);
        }

        _nodeCells[node] = [.. occupied];
    }

    private void RemoveNodeFromIndex(NodeViewModel node)
    {
        _bounds.Remove(node);
        _overflowNodes.Remove(node);

        if (!_nodeCells.Remove(node, out var occupied))
            return;

        foreach (var key in occupied)
            if (_cells.TryGetValue(key, out var bucket))
            {
                bucket.Remove(node);
                if (bucket.Count == 0)
                    _cells.Remove(key);
            }
    }

    private static Rect GetNodeBounds(NodeViewModel node)
    {
        var width = Math.Max(NodeViewModel.EstimatedWidth, node.Width);
        var height = Math.Max(node.EstimatedHeight, node.Height);
        return new Rect(node.X, node.Y, width, height);
    }

    private HashSet<NodeViewModel> QueryVisibleNodes(Rect viewport)
    {
        var result = new HashSet<NodeViewModel>(
            _overflowNodes.Where(node => _bounds[node].IntersectsWith(viewport)));
        if (!TryGetCellRange(viewport, out var minX, out var minY, out var maxX, out var maxY))
        {
            foreach (var (node, bounds) in _bounds)
                if (bounds.IntersectsWith(viewport))
                    result.Add(node);
            return result;
        }

        var queryCellCount = (double)(maxX - minX + 1) * (maxY - minY + 1);
        if (queryCellCount > MaximumQueryCells)
        {
            foreach (var node in _bounds.Keys)
                if (_bounds[node].IntersectsWith(viewport))
                    result.Add(node);
            return result;
        }

        for (var y = minY; y <= maxY; y++)
        for (var x = minX; x <= maxX; x++)
            if (_cells.TryGetValue(new CellKey(x, y), out var bucket))
                foreach (var node in bucket)
                    if (_bounds[node].IntersectsWith(viewport))
                        result.Add(node);

        result.RemoveWhere(node => !_bounds[node].IntersectsWith(viewport));
        return result;
    }

    private HashSet<ConnectionViewModel> QueryVisibleConnectionsForViewport(Rect viewport)
    {
        EnsureConnectionIndex();
        return QueryVisibleConnections(viewport);
    }

    private void QueueVisibleConnectionUpdate(HashSet<ConnectionViewModel> visibleConnections)
    {
        if (_graph == null)
            return;

        var orderedVisible = _graph.Connections.Where(visibleConnections.Contains).ToArray();
        if (_visibleConnectionsUpdateQueued)
        {
            var pending = _pendingVisibleConnections;
            if (pending != null &&
                _graph.Connections.Where(pending.Contains).SequenceEqual(orderedVisible))
                return;

            _pendingVisibleConnections = visibleConnections;
            return;
        }

        if (_graph.VisibleConnections.SequenceEqual(orderedVisible))
            return;

        _pendingVisibleConnections = visibleConnections;
        _visibleConnectionsUpdateQueued = true;
        Dispatcher.BeginInvoke(DispatcherPriority.DataBind, new Action(() =>
        {
            _visibleConnectionsUpdateQueued = false;
            var graph = _graph;
            var pending = _pendingVisibleConnections;
            _pendingVisibleConnections = null;
            graph?.UpdateVisibleConnections(pending ?? []);
        }));
    }

    private void UpdateEndpointRealizationRequests(
        HashSet<NodeViewModel> viewportNodes,
        IEnumerable<ConnectionViewModel> visibleConnections)
    {
        var requests = new Dictionary<NodeViewModel, HashSet<PortEndpointState>>();

        void AddRequest(Guid nodeId, PortEndpointState? endpoint)
        {
            if (endpoint is null || endpoint.HasPosition || _endpointsWithoutVisuals.Contains(endpoint) ||
                !_nodesById.TryGetValue(nodeId, out var node) ||
                viewportNodes.Contains(node))
                return;

            if (!requests.TryGetValue(node, out var endpoints))
                requests.Add(node, endpoints = []);
            endpoints.Add(endpoint);
        }

        foreach (var connection in visibleConnections)
        {
            AddRequest(connection.FromNodeId, connection.FromEndpoint);
            AddRequest(connection.ToNodeId, connection.ToEndpoint);
        }

        _endpointRequestsByNode.Clear();
        foreach (var (node, endpoints) in requests)
            _endpointRequestsByNode.Add(node, endpoints);

        foreach (var node in _realizingEndpointNodes.ToArray())
        {
            if (_endpointRequestsByNode.ContainsKey(node))
                continue;

            _realizingEndpointNodes.Remove(node);
            _endpointRealizationAttempts.Remove(node);
        }

        foreach (var node in requests.Keys)
            if (!_realizingEndpointNodes.Contains(node) && _queuedEndpointNodes.Add(node))
                _endpointRealizationQueue.Enqueue(node);

        if (_endpointRealizationQueue.Count > 0 || _realizingEndpointNodes.Count > 0)
            _endpointRealizationTimer.Start();
        else
            _endpointRealizationTimer.Stop();
    }

    private void IncludeNodesForVisibleConnections(HashSet<NodeViewModel> desired)
    {
        desired.UnionWith(_realizingEndpointNodes);
    }

    private void OnEndpointRealizationTick(object? sender, EventArgs e)
    {
        if (!IsLoaded || _graph == null)
        {
            _endpointRealizationTimer.Stop();
            return;
        }

        var changed = false;
        var owner = ItemsControl.GetItemsOwner(this);
        foreach (var node in _realizingEndpointNodes.ToArray())
        {
            if (owner?.Items.Contains(node) != true ||
                !_endpointRequestsByNode.TryGetValue(node, out var endpoints) ||
                endpoints.All(endpoint => endpoint.HasPosition))
            {
                _realizingEndpointNodes.Remove(node);
                _endpointRealizationAttempts.Remove(node);
                changed = true;
                continue;
            }

            var attempts = _endpointRealizationAttempts.GetValueOrDefault(node) + 1;
            if (attempts >= MaximumEndpointRealizationFrames)
            {
                // A legacy/nonvisual port may have a graph connection but no PortView.
                // Remember this endpoint until the graph or its node layout changes, otherwise
                // each later measure would enqueue the same unmeasurable port forever.
                foreach (var endpoint in endpoints.Where(candidate => !candidate.HasPosition))
                    _endpointsWithoutVisuals.Add(endpoint);
                _realizingEndpointNodes.Remove(node);
                _endpointRealizationAttempts.Remove(node);
                changed = true;
            }
            else
            {
                _endpointRealizationAttempts[node] = attempts;
            }
        }

        _lastEndpointRealizationBatchSize = 0;
        var processedQueueItems = 0;
        while (_endpointRealizationQueue.Count > 0 &&
               processedQueueItems < EndpointNodesPerFrame)
        {
            processedQueueItems++;
            var node = _endpointRealizationQueue.Dequeue();
            _queuedEndpointNodes.Remove(node);
            if (owner?.Items.Contains(node) != true ||
                !_endpointRequestsByNode.TryGetValue(node, out var endpoints) ||
                endpoints.All(endpoint => endpoint.HasPosition) ||
                !_nodesById.ContainsKey(node.Id))
                continue;

            if (_realizingEndpointNodes.Add(node))
            {
                _endpointRealizationAttempts[node] = 0;
                _lastEndpointRealizationBatchSize++;
                changed = true;
            }
        }

        if (changed)
            InvalidateMeasure();

        if (_endpointRealizationQueue.Count > 0 || _realizingEndpointNodes.Count > 0)
            _endpointRealizationTimer.Start();
        else
            _endpointRealizationTimer.Stop();
    }

    private void ClearEndpointRealizationRequests()
    {
        _endpointRealizationQueue.Clear();
        _queuedEndpointNodes.Clear();
        _realizingEndpointNodes.Clear();
        _endpointRequestsByNode.Clear();
        _endpointRealizationAttempts.Clear();
        _endpointsWithoutVisuals.Clear();
        _lastEndpointRealizationBatchSize = 0;
    }

    private void EnsureConnectionIndex()
    {
        if (!_connectionIndexDirty || _graph == null)
            return;

        ClearConnectionIndex();
        foreach (var connection in _graph.Connections)
        {
            if (!_nodesById.TryGetValue(connection.FromNodeId, out var from) ||
                !_nodesById.TryGetValue(connection.ToNodeId, out var to))
                continue;

            if (!_connectionsByNode.TryGetValue(from, out var fromEdges))
                _connectionsByNode.Add(from, fromEdges = []);
            fromEdges.Add(connection);
            if (!ReferenceEquals(from, to))
            {
                if (!_connectionsByNode.TryGetValue(to, out var toEdges))
                    _connectionsByNode.Add(to, toEdges = []);
                toEdges.Add(connection);
            }

            AddConnectionToIndex(connection, from, to);
        }

        _connectionIndexDirty = false;
    }

    private void UpdateConnectionsForNode(NodeViewModel node)
    {
        if (_connectionIndexDirty || !_connectionsByNode.TryGetValue(node, out var connections))
            return;

        foreach (var connection in connections)
        {
            RemoveConnectionFromIndex(connection);
            if (_nodesById.TryGetValue(connection.FromNodeId, out var from) &&
                _nodesById.TryGetValue(connection.ToNodeId, out var to))
                AddConnectionToIndex(connection, from, to);
        }
    }

    private void AddConnectionToIndex(
        ConnectionViewModel connection,
        NodeViewModel from,
        NodeViewModel to)
    {
        if (!_bounds.TryGetValue(from, out var fromBounds) ||
            !_bounds.TryGetValue(to, out var toBounds))
            return;

        var bounds = GetConnectionBounds(fromBounds, toBounds);
        if (bounds.IsEmpty || !double.IsFinite(bounds.Left) || !double.IsFinite(bounds.Top) ||
            !double.IsFinite(bounds.Right) || !double.IsFinite(bounds.Bottom))
            return;

        _connectionBounds[connection] = bounds;
        for (var level = 0; level <= MaximumConnectionIndexLevel; level++)
        {
            var cellSize = CellSize * (double)(1L << level);
            if (!TryGetCellRange(bounds, cellSize, out var minX, out var minY, out var maxX, out var maxY))
            {
                _unindexedConnections.Add(connection);
                return;
            }

            var cellCount = (double)(maxX - minX + 1) * (maxY - minY + 1);
            if (cellCount > MaximumIndexedCellsPerNode)
                continue;

            var occupied = new List<EdgeCellKey>((int)cellCount);
            for (var y = minY; y <= maxY; y++)
            for (var x = minX; x <= maxX; x++)
            {
                var key = new EdgeCellKey(level, x, y);
                if (!_connectionBuckets.TryGetValue(key, out var bucket))
                    _connectionBuckets.Add(key, bucket = []);
                bucket.Add(connection);
                occupied.Add(key);
            }

            _connectionCells[connection] = [.. occupied];
            _maxConnectionIndexLevel = Math.Max(_maxConnectionIndexLevel, level);
            return;
        }

        _unindexedConnections.Add(connection);
    }

    private void RemoveConnectionFromIndex(ConnectionViewModel connection)
    {
        _connectionBounds.Remove(connection);
        _unindexedConnections.Remove(connection);
        if (!_connectionCells.Remove(connection, out var occupied))
            return;

        foreach (var key in occupied)
            if (_connectionBuckets.TryGetValue(key, out var bucket))
            {
                bucket.Remove(connection);
                if (bucket.Count == 0)
                    _connectionBuckets.Remove(key);
            }
    }

    private HashSet<ConnectionViewModel> QueryVisibleConnections(Rect viewport)
    {
        var result = new HashSet<ConnectionViewModel>(
            _unindexedConnections.Where(connection => _connectionBounds[connection].IntersectsWith(viewport)));
        for (var level = 0; level <= _maxConnectionIndexLevel; level++)
        {
            var cellSize = CellSize * (double)(1L << level);
            if (!TryGetCellRange(viewport, cellSize, out var minX, out var minY, out var maxX, out var maxY))
                return QueryVisibleConnectionsFallback(viewport);

            var queryCellCount = (double)(maxX - minX + 1) * (maxY - minY + 1);
            if (queryCellCount > MaximumQueryCells)
                return QueryVisibleConnectionsFallback(viewport);

            for (var y = minY; y <= maxY; y++)
            for (var x = minX; x <= maxX; x++)
                if (_connectionBuckets.TryGetValue(new EdgeCellKey(level, x, y), out var bucket))
                    foreach (var connection in bucket)
                        if (_connectionBounds[connection].IntersectsWith(viewport))
                            result.Add(connection);
        }

        return result;
    }

    private HashSet<ConnectionViewModel> QueryVisibleConnectionsFallback(Rect viewport)
    {
        var result = new HashSet<ConnectionViewModel>();
        foreach (var (connection, bounds) in _connectionBounds)
            if (bounds.IntersectsWith(viewport))
                result.Add(connection);
        return result;
    }

    private static Rect GetConnectionBounds(Rect fromBounds, Rect toBounds)
    {
        var bounds = Rect.Union(fromBounds, toBounds);
        var horizontalOvershoot = Math.Max(0, (fromBounds.Right - toBounds.Left) * 0.5);
        bounds.Inflate(horizontalOvershoot + 8, 8);
        return bounds;
    }

    private void ClearConnectionIndex()
    {
        _connectionBounds.Clear();
        _connectionCells.Clear();
        _connectionBuckets.Clear();
        _connectionsByNode.Clear();
        _unindexedConnections.Clear();
        _maxConnectionIndexLevel = 0;
        _connectionIndexDirty = true;
    }

    private void IncludeActiveNode(HashSet<NodeViewModel> desired)
    {
        var captured = FindOwningNode(Mouse.Captured as DependencyObject);
        if (captured != null)
            desired.Add(captured);

        var focused = FindOwningNode(Keyboard.FocusedElement as DependencyObject);
        if (focused != null)
            desired.Add(focused);
    }

    private NodeViewModel? FindOwningNode(DependencyObject? element)
    {
        while (element != null)
        {
            object? data = element switch
            {
                FrameworkElement frameworkElement => frameworkElement.DataContext,
                FrameworkContentElement contentElement => contentElement.DataContext,
                _ => null
            };

            if (data is NodeViewModel node && _bounds.ContainsKey(node))
                return node;

            if (data is PortViewModel port && _nodesById.TryGetValue(port.NodeId, out var portNode))
                return portNode;

            if (element is FrameworkElement { DataContext: null, TemplatedParent: ContentPresenter presenter }
                && presenter.Content is NodeViewModel contentNode && _bounds.ContainsKey(contentNode))
                return contentNode;

            var parent = element is Visual or Visual3D
                ? VisualTreeHelper.GetParent(element)
                : null;
            element = parent ?? LogicalTreeHelper.GetParent(element);
        }

        return null;
    }

    private void Realize(HashSet<NodeViewModel> desiredNodes)
    {
        var owner = ItemsControl.GetItemsOwner(this);
        if (owner == null)
            return;

        var generator = ItemContainerGenerator;
        var containers = owner.ItemContainerGenerator;

        // Remove in reverse visual order. Resolve each current generator position from its
        // container because visual child order is intentionally independent of graph draw order.
        for (var i = InternalChildren.Count - 1; i >= 0; i--)
        {
            var child = InternalChildren[i];
            var node = containers.ItemFromContainer(child) as NodeViewModel;
            if (node != null && desiredNodes.Contains(node))
                continue;

            var itemIndex = containers.IndexFromContainer(child);
            if (itemIndex >= 0)
                generator.Remove(generator.GeneratorPositionFromIndex(itemIndex), 1);
            RemoveInternalChildRange(i, 1);
        }

        if (_indices.Count == 0)
            return;

        foreach (var itemIndex in desiredNodes
                     .Where(_indices.ContainsKey)
                     .Select(node => _indices[node])
                     .OrderBy(index => index))
        {
            var child = containers.ContainerFromIndex(itemIndex) as UIElement;
            var newlyRealized = child == null;
            var position = generator.GeneratorPositionFromIndex(itemIndex);

            if (newlyRealized)
            {
                using (generator.StartAt(position, GeneratorDirection.Forward, true))
                {
                    child = generator.GenerateNext(out var generated) as UIElement;
                    newlyRealized = generated;
                }
            }

            if (child == null || InternalChildren.Contains(child))
                continue;

            var childIndex = GetVisualInsertionIndex(containers, itemIndex);
            InsertInternalChild(childIndex, child);
            if (newlyRealized)
                generator.PrepareItemContainer(child);

            if (containers.ItemFromContainer(child) is NodeViewModel node)
                Panel.SetZIndex(child, node.ZOrder);
        }
    }

    private int GetVisualInsertionIndex(ItemContainerGenerator containers, int itemIndex)
    {
        for (var i = 0; i < InternalChildren.Count; i++)
        {
            var existingIndex = containers.IndexFromContainer(InternalChildren[i]);
            if (existingIndex < 0 || existingIndex > itemIndex)
                return i;
        }

        return InternalChildren.Count;
    }

    private Rect GetVisibleWorldViewport(Size size)
    {
        var topLeft = _graph?.TransformToCanvas(new Point(0, 0)) ?? new Point();
        var bottomRight = _graph?.TransformToCanvas(new Point(size.Width, size.Height))
                          ?? new Point(size.Width, size.Height);
        return new Rect(topLeft, bottomRight);
    }

    private Rect GetWorldViewport(Size availableSize)
    {
        var size = GetViewportSize(availableSize);
        var zoom = _graph is { Zoom: > 0 } ? _graph.Zoom : 1;
        var viewport = GetVisibleWorldViewport(size);
        var overscan = OverscanPixels / zoom;
        viewport.Inflate(overscan, overscan);
        return viewport;
    }

    private Size GetViewportSize(Size availableSize)
    {
        var width = _graph?.Width ?? 0;
        var height = _graph?.Height ?? 0;

        if (!double.IsFinite(width) || width <= 0)
            width = double.IsFinite(availableSize.Width) && availableSize.Width > 0
                ? availableSize.Width
                : 1280;
        if (!double.IsFinite(height) || height <= 0)
            height = double.IsFinite(availableSize.Height) && availableSize.Height > 0
                ? availableSize.Height
                : 720;

        return new Size(width, height);
    }

    private static bool TryGetCellRange(
        Rect bounds,
        out long minX,
        out long minY,
        out long maxX,
        out long maxY)
    {
        return TryGetCellRange(bounds, CellSize, out minX, out minY, out maxX, out maxY);
    }

    private static bool TryGetCellRange(
        Rect bounds,
        double cellSize,
        out long minX,
        out long minY,
        out long maxX,
        out long maxY)
    {
        minX = minY = maxX = maxY = 0;
        if (bounds.IsEmpty || !double.IsFinite(cellSize) || cellSize <= 0
            || !double.IsFinite(bounds.Left) || !double.IsFinite(bounds.Top)
            || !double.IsFinite(bounds.Right) || !double.IsFinite(bounds.Bottom)
            || Math.Abs(bounds.Left) > 1e12 || Math.Abs(bounds.Top) > 1e12
            || Math.Abs(bounds.Right) > 1e12 || Math.Abs(bounds.Bottom) > 1e12)
            return false;

        minX = (long)Math.Floor(bounds.Left / cellSize);
        minY = (long)Math.Floor(bounds.Top / cellSize);
        maxX = (long)Math.Floor(bounds.Right / cellSize);
        maxY = (long)Math.Floor(bounds.Bottom / cellSize);
        return true;
    }

    private readonly record struct CellKey(long X, long Y);
    private readonly record struct EdgeCellKey(int Level, long X, long Y);
}

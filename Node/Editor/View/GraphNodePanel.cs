using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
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
    private const double OverscanPixels = 192;
    private const double EstimatedWidth = 512;
    private const double EstimatedBaseHeight = 260;
    private const double PortHeightEstimate = 48;
    private const double SubGraphHeightEstimate = 36;
    private const double PreviewHeightEstimate = 180;
    private const double MaximumIndexedCellsPerNode = 256;
    private const double MaximumQueryCells = 4096;

    private readonly Dictionary<NodeViewModel, Rect> _bounds = [];
    private readonly Dictionary<NodeViewModel, int> _indices = [];
    private readonly Dictionary<NodeViewModel, CellKey[]> _nodeCells = [];
    private readonly Dictionary<CellKey, HashSet<NodeViewModel>> _cells = [];
    private readonly Dictionary<ConnectionViewModel, Rect> _connectionBounds = [];
    private readonly Dictionary<ConnectionViewModel, CellKey[]> _connectionCells = [];
    private readonly Dictionary<CellKey, HashSet<ConnectionViewModel>> _connectionBuckets = [];
    private readonly Dictionary<NodeViewModel, HashSet<ConnectionViewModel>> _connectionsByNode = [];
    private readonly HashSet<ConnectionViewModel> _overflowConnections = [];
    private readonly Dictionary<Guid, NodeViewModel> _nodesById = [];
    private readonly HashSet<NodeViewModel> _overflowNodes = [];
    private readonly HashSet<NodeViewModel> _observedNodes = [];
    private readonly HashSet<NodeViewModel> _detachedGeneratedNodes = [];
    private readonly Dictionary<INotifyCollectionChanged, NodeViewModel> _collectionOwners =
        new(ReferenceEqualityComparer.Instance);
    private GraphViewModel? _graph;
    private INotifyCollectionChanged? _connectionsCollection;
    private bool _indexDirty = true;
    private bool _connectionIndexDirty = true;
    private bool _reattachGeneratedContainers;

    public GraphNodePanel()
    {
        ClipToBounds = false;
        Loaded += (_, _) =>
        {
            AttachGraph(ResolveGraph());
            InvalidateMeasure();
        };
        Unloaded += (_, _) => AttachGraph(null);
        DataContextChanged += (_, _) =>
        {
            AttachGraph(ResolveGraph());
            InvalidateMeasure();
        };
    }

    /// <summary>The number of currently realized item containers, useful for diagnostics.</summary>
    public int RealizedItemCount => InternalChildren.Count;

    protected override Size MeasureOverride(Size availableSize)
    {
        EnsureGraphAttached();
        EnsureIndex();

        var viewport = GetWorldViewport(availableSize);
        var desiredNodes = QueryVisibleNodes(viewport);
        IncludeNodesForVisibleConnections(desiredNodes, viewport);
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
            foreach (UIElement child in InternalChildren)
                if (owner.ItemContainerGenerator.ItemFromContainer(child) is NodeViewModel node)
                    _detachedGeneratedNodes.Add(node);

        if (InternalChildren.Count > 0)
            RemoveInternalChildRange(0, InternalChildren.Count);

        // Selection changes move a node to the end of the item collection to bring it forward.
        // Preserve the spatial index and subscriptions for that reorder; only item indices change.
        if (args.Action == NotifyCollectionChangedAction.Move && owner != null && !_indexDirty)
        {
            _indices.Clear();
            for (var i = 0; i < owner.Items.Count; i++)
                if (owner.Items[i] is NodeViewModel node)
                    _indices[node] = i;
        }
        else
        {
            _indexDirty = true;
        }

        _reattachGeneratedContainers = true;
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

        if (_graph != null)
        {
            _graph.PropertyChanged -= OnGraphPropertyChanged;
            if (_connectionsCollection != null)
                _connectionsCollection.CollectionChanged -= OnConnectionsChanged;
        }

        ClearIndex();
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
        if (e.PropertyName is null or "" or nameof(GraphViewModel.Zoom)
            or nameof(GraphViewModel.PanX) or nameof(GraphViewModel.PanY)
            or nameof(GraphViewModel.Width) or nameof(GraphViewModel.Height))
            InvalidateMeasure();
    }

    private void OnConnectionsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        _connectionIndexDirty = true;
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
            SubscribeNodeCollection(node.InputPorts, node);
            SubscribeNodeCollection(node.OutputPorts, node);
            SubscribeNodeCollection(node.SubGraphs, node);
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
        _detachedGeneratedNodes.Clear();
        ClearConnectionIndex();
        _indexDirty = true;
    }

    private void ClearNodeSubscriptions()
    {
        foreach (var node in _observedNodes)
        {
            node.PropertyChanged -= OnNodePropertyChanged;
            node.InputPorts.CollectionChanged -= OnNodePortsChanged;
            node.OutputPorts.CollectionChanged -= OnNodePortsChanged;
            node.SubGraphs.CollectionChanged -= OnNodePortsChanged;
        }

        _observedNodes.Clear();
        _collectionOwners.Clear();
    }

    private void SubscribeNodeCollection(INotifyCollectionChanged collection, NodeViewModel node)
    {
        collection.CollectionChanged += OnNodePortsChanged;
        _collectionOwners.Add(collection, node);
    }

    private void OnNodePropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (sender is not NodeViewModel node ||
            (e.PropertyName != string.Empty && e.PropertyName != null &&
             e.PropertyName != nameof(NodeViewModel.X) &&
             e.PropertyName != nameof(NodeViewModel.Y) &&
             e.PropertyName != nameof(NodeViewModel.Width) &&
             e.PropertyName != nameof(NodeViewModel.Height) &&
             e.PropertyName != nameof(NodeViewModel.HasPreview) &&
             e.PropertyName != nameof(NodeViewModel.PreviewText) &&
             e.PropertyName != nameof(NodeViewModel.PreviewImage) &&
             e.PropertyName != nameof(NodeViewModel.HasPreviewImage)))
            return;

        UpdateNodeInIndex(node);
        InvalidateMeasure();
    }

    private void OnNodePortsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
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
        var previewHeight = node.HasPreview
            ? Math.Min(2000, Math.Max(
                PreviewHeightEstimate,
                64 + Math.Ceiling(node.PreviewText.Length / 32d) * 16 +
                (node.HasPreviewImage ? 160 : 0)))
            : 0;
        var estimatedHeight = EstimatedBaseHeight
            + node.InputPorts.Count * PortHeightEstimate
            + node.OutputPorts.Count * PortHeightEstimate
            + node.SubGraphs.Count * SubGraphHeightEstimate
            + previewHeight;

        var width = Math.Max(EstimatedWidth, node.Width);
        var height = Math.Max(estimatedHeight, node.Height);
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

    private void IncludeNodesForVisibleConnections(HashSet<NodeViewModel> desired, Rect viewport)
    {
        EnsureConnectionIndex();
        foreach (var connection in QueryVisibleConnections(viewport))
        {
            if (_nodesById.TryGetValue(connection.FromNodeId, out var from))
                desired.Add(from);
            if (_nodesById.TryGetValue(connection.ToNodeId, out var to))
                desired.Add(to);
        }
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
        _connectionBounds[connection] = bounds;
        if (!TryGetCellRange(bounds, out var minX, out var minY, out var maxX, out var maxY))
        {
            _overflowConnections.Add(connection);
            return;
        }

        var cellCount = (double)(maxX - minX + 1) * (maxY - minY + 1);
        if (cellCount > MaximumIndexedCellsPerNode)
        {
            _overflowConnections.Add(connection);
            return;
        }

        var occupied = new List<CellKey>((int)cellCount);
        for (var y = minY; y <= maxY; y++)
        for (var x = minX; x <= maxX; x++)
        {
            var key = new CellKey(x, y);
            if (!_connectionBuckets.TryGetValue(key, out var bucket))
                _connectionBuckets.Add(key, bucket = []);
            bucket.Add(connection);
            occupied.Add(key);
        }

        _connectionCells[connection] = [.. occupied];
    }

    private void RemoveConnectionFromIndex(ConnectionViewModel connection)
    {
        _connectionBounds.Remove(connection);
        _overflowConnections.Remove(connection);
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
            _overflowConnections.Where(connection => _connectionBounds[connection].IntersectsWith(viewport)));
        if (!TryGetCellRange(viewport, out var minX, out var minY, out var maxX, out var maxY))
        {
            foreach (var (connection, bounds) in _connectionBounds)
                if (bounds.IntersectsWith(viewport))
                    result.Add(connection);
            return result;
        }

        var queryCellCount = (double)(maxX - minX + 1) * (maxY - minY + 1);
        if (queryCellCount > MaximumQueryCells)
        {
            foreach (var (connection, bounds) in _connectionBounds)
                if (bounds.IntersectsWith(viewport))
                    result.Add(connection);
            return result;
        }

        for (var y = minY; y <= maxY; y++)
        for (var x = minX; x <= maxX; x++)
            if (_connectionBuckets.TryGetValue(new CellKey(x, y), out var bucket))
                foreach (var connection in bucket)
                    if (_connectionBounds[connection].IntersectsWith(viewport))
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
        _overflowConnections.Clear();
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

        if (_reattachGeneratedContainers)
        {
            RestoreGeneratedContainers(generator, containers);
            _reattachGeneratedContainers = false;
        }

        // Remove in reverse visual order so generator positions remain valid.
        for (var i = InternalChildren.Count - 1; i >= 0; i--)
        {
            var child = InternalChildren[i];
            if (containers.ItemFromContainer(child) is NodeViewModel node && desiredNodes.Contains(node))
                continue;

            generator.Remove(new GeneratorPosition(i, 0), 1);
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
            var childIndex = position.Index + (position.Offset == 0 ? 0 : 1);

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

            InsertInternalChild(Math.Clamp(childIndex, 0, InternalChildren.Count), child);
            if (newlyRealized)
                generator.PrepareItemContainer(child);
        }
    }

    private void RestoreGeneratedContainers(
        System.Windows.Controls.Primitives.IItemContainerGenerator generator,
        ItemContainerGenerator containers)
    {
        foreach (var node in _detachedGeneratedNodes
                     .Where(_indices.ContainsKey)
                     .OrderBy(node => _indices[node]))
        {
            if (!_indices.TryGetValue(node, out var itemIndex) ||
                containers.ContainerFromIndex(itemIndex) is not UIElement child ||
                InternalChildren.Contains(child))
                continue;

            var position = generator.GeneratorPositionFromIndex(itemIndex);
            var childIndex = position.Index + (position.Offset == 0 ? 0 : 1);
            InsertInternalChild(Math.Clamp(childIndex, 0, InternalChildren.Count), child);
        }

        _detachedGeneratedNodes.Clear();
    }

    private Rect GetWorldViewport(Size availableSize)
    {
        var size = GetViewportSize(availableSize);
        var zoom = _graph is { Zoom: > 0 } ? _graph.Zoom : 1;
        var topLeft = _graph?.TransformToCanvas(new Point(0, 0)) ?? new Point();
        var bottomRight = _graph?.TransformToCanvas(new Point(size.Width, size.Height))
                          ?? new Point(size.Width, size.Height);
        var viewport = new Rect(topLeft, bottomRight);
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

    private static bool TryGetCellRange(Rect bounds, out long minX, out long minY, out long maxX, out long maxY)
    {
        minX = minY = maxX = maxY = 0;
        if (bounds.IsEmpty || !double.IsFinite(bounds.Left) || !double.IsFinite(bounds.Top)
            || !double.IsFinite(bounds.Right) || !double.IsFinite(bounds.Bottom)
            || Math.Abs(bounds.Left) > 1e12 || Math.Abs(bounds.Top) > 1e12
            || Math.Abs(bounds.Right) > 1e12 || Math.Abs(bounds.Bottom) > 1e12)
            return false;

        minX = (long)Math.Floor(bounds.Left / CellSize);
        minY = (long)Math.Floor(bounds.Top / CellSize);
        maxX = (long)Math.Floor(bounds.Right / CellSize);
        maxY = (long)Math.Floor(bounds.Bottom / CellSize);
        return true;
    }

    private readonly record struct CellKey(long X, long Y);
}

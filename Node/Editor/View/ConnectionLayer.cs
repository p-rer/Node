using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using Node.Editor.ViewModel;

namespace Node.Editor.View;

/// <summary>
/// Draws viewport-scoped graph edges into one visual below the node controls. This avoids
/// per-edge WPF Path elements while preserving the original connection-behind-nodes z-order.
/// </summary>
public sealed class ConnectionLayer : FrameworkElement
{
    private readonly HashSet<ConnectionViewModel> _observedConnections = [];
    private GraphViewModel? _observedGraph;

    public ConnectionLayer()
    {
        IsHitTestVisible = false;
        DataContextChanged += OnDataContextChanged;
        Loaded += (_, _) => ObserveGraph(DataContext as GraphViewModel);
        Unloaded += (_, _) => ObserveGraph(null);
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsLoaded)
            ObserveGraph(e.NewValue as GraphViewModel);
    }

    private void ObserveGraph(GraphViewModel? graph)
    {
        if (ReferenceEquals(_observedGraph, graph)) return;
        if (_observedGraph is not null)
            _observedGraph.VisibleConnections.CollectionChanged -= OnConnectionsChanged;
        foreach (var connection in _observedConnections)
            connection.PropertyChanged -= OnConnectionPropertyChanged;
        _observedConnections.Clear();

        _observedGraph = graph;
        if (graph is not null)
        {
            graph.VisibleConnections.CollectionChanged += OnConnectionsChanged;
            foreach (var connection in graph.VisibleConnections)
                ObserveConnection(connection);
        }

        InvalidateVisual();
    }

    private void OnConnectionsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Reset)
        {
            foreach (var connection in _observedConnections)
                connection.PropertyChanged -= OnConnectionPropertyChanged;
            _observedConnections.Clear();
        }
        else if (e.OldItems is not null)
        {
            foreach (ConnectionViewModel connection in e.OldItems)
            {
                connection.PropertyChanged -= OnConnectionPropertyChanged;
                _observedConnections.Remove(connection);
            }
        }

        if (e.NewItems is not null)
            foreach (ConnectionViewModel connection in e.NewItems)
                ObserveConnection(connection);

        InvalidateVisual();
    }

    private void ObserveConnection(ConnectionViewModel connection)
    {
        if (!_observedConnections.Add(connection)) return;
        connection.PropertyChanged += OnConnectionPropertyChanged;
    }

    private void OnConnectionPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ConnectionViewModel.Geometry) or nameof(ConnectionViewModel.Brush) or
            nameof(ConnectionViewModel.Pen))
            InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if (DataContext is not GraphViewModel vm || vm.Zoom <= 0 || vm.VisibleConnections.Count == 0)
            return;

        var canvasViewport = GraphViewport.GetVisibleCanvasBounds(
            RenderSize.Width, RenderSize.Height, vm.Zoom, vm.PanX, vm.PanY, 0);
        dc.PushTransform(new MatrixTransform(
            new Matrix(vm.Zoom, 0, 0, vm.Zoom, vm.PanX, vm.PanY)));

        foreach (var connection in vm.VisibleConnections)
        {
            if (connection.FromPort is not { HasPosition: true } from ||
                connection.ToPort is not { HasPosition: true } to)
                continue;

            var bounds = new Rect(from.Position, to.Position);
            bounds.Inflate(24, 24);
            if (!GraphViewport.Intersects(bounds, canvasViewport))
                continue;

            dc.DrawGeometry(null, connection.Pen, connection.Geometry);
        }

        dc.Pop();
    }
}

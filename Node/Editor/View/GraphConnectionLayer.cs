using System.Collections;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Node.Editor.ViewModel;

namespace Node.Editor.View;

/// <summary>
/// A batched retained renderer for permanent graph edges. All visible routes are recorded
/// into one DrawingVisual, while GraphView and the original WPF controls continue to own
/// pointer, keyboard, focus, capture, and routed-event behavior.
/// </summary>
public sealed class GraphConnectionLayer : FrameworkElement
{
    public static readonly DependencyProperty ConnectionsProperty =
        DependencyProperty.Register(
            nameof(Connections),
            typeof(IEnumerable),
            typeof(GraphConnectionLayer),
            new FrameworkPropertyMetadata(null, OnConnectionsChanged));

    private readonly VisualCollection _visuals;
    private readonly DrawingVisual _scene = new();
    private readonly HashSet<ConnectionViewModel> _observedConnections = [];
    private IEnumerable? _items;
    private INotifyCollectionChanged? _collection;
    private bool _redrawQueued;

    public GraphConnectionLayer()
    {
        _visuals = new VisualCollection(this) { _scene };
        IsHitTestVisible = false;
    }

    public IEnumerable? Connections
    {
        get => (IEnumerable?)GetValue(ConnectionsProperty);
        set => SetValue(ConnectionsProperty, value);
    }

    protected override int VisualChildrenCount => 1;

    protected override Visual GetVisualChild(int index)
    {
        if (index != 0)
            throw new ArgumentOutOfRangeException(nameof(index));
        return _scene;
    }

    private static void OnConnectionsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        ((GraphConnectionLayer)d).SetConnections(e.NewValue as IEnumerable);
    }

    private void SetConnections(IEnumerable? connections)
    {
        if (ReferenceEquals(_items, connections))
        {
            QueueRedraw();
            return;
        }

        if (_collection != null)
            _collection.CollectionChanged -= OnCollectionChanged;

        _items = connections;
        _collection = connections as INotifyCollectionChanged;
        if (_collection != null)
            _collection.CollectionChanged += OnCollectionChanged;

        RefreshObservedConnections();
        QueueRedraw();
    }

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        RefreshObservedConnections();
        QueueRedraw();
    }

    private void RefreshObservedConnections()
    {
        var current = _items?.OfType<ConnectionViewModel>().ToHashSet() ?? [];

        foreach (var removed in _observedConnections.Where(connection => !current.Contains(connection)).ToArray())
        {
            removed.PropertyChanged -= OnConnectionPropertyChanged;
            _observedConnections.Remove(removed);
        }

        foreach (var added in current)
        {
            if (!_observedConnections.Add(added))
                continue;
            added.PropertyChanged += OnConnectionPropertyChanged;
        }
    }

    private void OnConnectionPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is null or "" or nameof(ConnectionViewModel.Geometry) or nameof(ConnectionViewModel.Brush))
            QueueRedraw();
    }

    private void QueueRedraw()
    {
        if (_redrawQueued)
            return;

        _redrawQueued = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(FlushRedraw));
    }

    private void FlushRedraw()
    {
        _redrawQueued = false;
        using var drawingContext = _scene.RenderOpen();

        if (_items == null)
            return;

        foreach (var connection in _items.OfType<ConnectionViewModel>())
        {
            var geometry = connection.Geometry;
            if (geometry.IsEmpty)
                continue;

            var pen = new Pen(connection.Brush, 2);
            if (pen.CanFreeze)
                pen.Freeze();

            drawingContext.DrawGeometry(null, pen, geometry);
        }
    }
}

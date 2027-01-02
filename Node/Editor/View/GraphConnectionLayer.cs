using System.Collections;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Node.Editor.ViewModel;

namespace Node.Editor.View;

/// <summary>
/// Retained connection renderer. Each edge owns a lightweight DrawingVisual, allowing
/// endpoint changes to redraw only the affected edge without creating WPF controls.
/// GraphView and its existing overlays remain responsible for all pointer and keyboard input.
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
    private readonly Dictionary<ConnectionViewModel, DrawingVisual> _visualByConnection = [];
    private readonly HashSet<ConnectionViewModel> _pendingRedraws = [];
    private IEnumerable? _items;
    private INotifyCollectionChanged? _collection;
    private bool _redrawQueued;

    public GraphConnectionLayer()
    {
        _visuals = new VisualCollection(this);
        IsHitTestVisible = false;
    }

    public IEnumerable? Connections
    {
        get => (IEnumerable?)GetValue(ConnectionsProperty);
        set => SetValue(ConnectionsProperty, value);
    }

    protected override int VisualChildrenCount => _visuals.Count;

    protected override Visual GetVisualChild(int index) => _visuals[index];

    private static void OnConnectionsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        ((GraphConnectionLayer)d).SetConnections(e.NewValue as IEnumerable);
    }

    private void SetConnections(IEnumerable? connections)
    {
        _items = connections;
        if (_collection != null)
            _collection.CollectionChanged -= OnCollectionChanged;

        foreach (var connection in _visualByConnection.Keys.ToArray())
            RemoveConnection(connection);

        _collection = connections as INotifyCollectionChanged;
        if (_collection != null)
            _collection.CollectionChanged += OnCollectionChanged;

        if (connections != null)
            foreach (var item in connections)
                if (item is ConnectionViewModel connection)
                    AddConnection(connection);
    }

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Move)
        {
            ReorderVisuals();
            return;
        }

        if (e.Action == NotifyCollectionChangedAction.Reset)
        {
            foreach (var connection in _visualByConnection.Keys.ToArray())
                RemoveConnection(connection);

            if (_items != null)
                foreach (var item in _items)
                    if (item is ConnectionViewModel connection)
                        AddConnection(connection);
        }
        else
        {
            if (e.OldItems != null)
                foreach (var item in e.OldItems)
                    if (item is ConnectionViewModel connection)
                        RemoveConnection(connection);

            if (e.NewItems != null)
                foreach (var item in e.NewItems)
                    if (item is ConnectionViewModel connection)
                        AddConnection(connection);
        }

        ReorderVisuals();
    }

    private void ReorderVisuals()
    {
        if (_items == null)
            return;

        var targetIndex = 0;
        foreach (var item in _items)
        {
            if (item is not ConnectionViewModel connection ||
                !_visualByConnection.TryGetValue(connection, out var visual))
                continue;

            var currentIndex = _visuals.IndexOf(visual);
            if (currentIndex != targetIndex)
            {
                _visuals.Remove(visual);
                _visuals.Insert(targetIndex, visual);
            }

            targetIndex++;
        }
    }

    private void AddConnection(ConnectionViewModel connection)
    {
        if (_visualByConnection.ContainsKey(connection))
            return;

        var visual = new DrawingVisual();
        _visualByConnection.Add(connection, visual);
        _visuals.Add(visual);
        connection.PropertyChanged += OnConnectionPropertyChanged;
        DrawConnection(connection, visual);
    }

    private void RemoveConnection(ConnectionViewModel connection)
    {
        if (!_visualByConnection.Remove(connection, out var visual))
            return;

        connection.PropertyChanged -= OnConnectionPropertyChanged;
        _pendingRedraws.Remove(connection);
        _visuals.Remove(visual);
    }

    private void OnConnectionPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (sender is not ConnectionViewModel connection ||
            (e.PropertyName != string.Empty && e.PropertyName != null &&
             e.PropertyName != nameof(ConnectionViewModel.Geometry) &&
             e.PropertyName != nameof(ConnectionViewModel.Brush)))
            return;

        // Geometry and Brush are raised consecutively for a port move. Coalesce both changes
        // into one render-priority update, while still accepting either property independently.
        if (!_visualByConnection.ContainsKey(connection) || !_pendingRedraws.Add(connection))
            return;

        if (_redrawQueued)
            return;

        _redrawQueued = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(FlushPendingRedraws));
    }

    private void FlushPendingRedraws()
    {
        _redrawQueued = false;
        if (_pendingRedraws.Count == 0)
            return;

        var pending = _pendingRedraws.ToArray();
        _pendingRedraws.Clear();
        foreach (var connection in pending)
            if (_visualByConnection.TryGetValue(connection, out var visual))
                DrawConnection(connection, visual);
    }

    private static void DrawConnection(ConnectionViewModel connection, DrawingVisual visual)
    {
        using var drawingContext = visual.RenderOpen();
        var geometry = connection.Geometry;
        var brush = connection.Brush;
        var pen = new Pen(brush, 2);
        if (pen.CanFreeze)
            pen.Freeze();
        drawingContext.DrawGeometry(null, pen, geometry);
    }
}

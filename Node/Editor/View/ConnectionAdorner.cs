using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using Node.Editor.ViewModel;

namespace Node.Editor.View;

public class ConnectionAdorner : Adorner
{
    private const double RejectionPopupMaxTextWidth = 320;
    private const double RejectionPopupPadding = 6;

    /// <summary>マウスカーソルと重ならないようにするための、ポップアップのカーソルからの距離。</summary>
    private const double RejectionPopupCursorOffset = 18;

    private readonly HashSet<ConnectionViewModel> _observedConnections = [];
    private GraphViewModel? _observedGraph;

    public ConnectionAdorner(UIElement adornedElement)
        : base(adornedElement)
    {
        IsHitTestVisible = false;
        DataContextChanged += OnDataContextChanged;
        Loaded += (_, _) => ObserveGraph(DataContext as GraphViewModel);
        Unloaded += (_, _) => ObserveGraph(null);
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        ObserveGraph(e.NewValue as GraphViewModel);
    }

    private void ObserveGraph(GraphViewModel? graph)
    {
        if (ReferenceEquals(_observedGraph, graph)) return;
        if (_observedGraph is not null)
            _observedGraph.Connections.CollectionChanged -= OnConnectionsChanged;
        foreach (var connection in _observedConnections)
            connection.PropertyChanged -= OnConnectionPropertyChanged;
        _observedConnections.Clear();

        _observedGraph = graph;
        if (graph is not null)
        {
            graph.Connections.CollectionChanged += OnConnectionsChanged;
            foreach (var connection in graph.Connections)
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

        if (DataContext is not GraphViewModel vm)
            return;

        if (vm.Connections.Count > 0 && vm.Zoom > 0)
        {
            var canvasViewport = GraphViewport.GetVisibleCanvasBounds(
                RenderSize.Width, RenderSize.Height, vm.Zoom, vm.PanX, vm.PanY);
            dc.PushTransform(new MatrixTransform(
                new Matrix(vm.Zoom, 0, 0, vm.Zoom, vm.PanX, vm.PanY)));

            foreach (var connection in vm.Connections)
            {
                if (connection.FromPort is not { HasPosition: true } from ||
                    connection.ToPort is not { HasPosition: true } to)
                    continue;

                var start = from.Position;
                var end = to.Position;
                var bounds = new Rect(start, end);
                bounds.Inflate(24, 24);
                if (!GraphViewport.Intersects(bounds, canvasViewport))
                    continue;

                dc.DrawGeometry(null, connection.Pen, connection.Geometry);
            }

            dc.Pop();
        }

        if (vm is { DraggingFromPort: not null, TemporaryEndPoint: not null })
        {
            var start = vm.TransformToScreen(vm.DraggingFromPort.Position);
            var end = vm.TemporaryEndPoint.Value;
            var rejectionMessage = vm.ConnectionRejectionMessage;
            var isRejected = rejectionMessage is not null;
            dc.DrawLine(new Pen(isRejected ? Brushes.Red : Brushes.Orange, 2), start, end);

            if (rejectionMessage is not null)
                DrawRejectionPopup(dc, rejectionMessage, end);
        }
    }

    private void DrawRejectionPopup(DrawingContext dc, string message, Point cursor)
    {
        var typeface = new Typeface(
            SystemFonts.MessageFontFamily, SystemFonts.MessageFontStyle,
            SystemFonts.MessageFontWeight, FontStretches.Normal);
        var text = new FormattedText(
            message,
            CultureInfo.CurrentUICulture,
            FlowDirection,
            typeface,
            SystemFonts.MessageFontSize,
            Brushes.White,
            VisualTreeHelper.GetDpi(this).PixelsPerDip)
        {
            MaxTextWidth = RejectionPopupMaxTextWidth
        };
        text.MaxTextWidth = Math.Ceiling(text.Width) + 1;

        var size = new Size(
            text.MaxTextWidth + RejectionPopupPadding * 2,
            text.Height + RejectionPopupPadding * 2);

        var bounds = AdornedElement.RenderSize;
        var x = cursor.X + RejectionPopupCursorOffset;
        var y = cursor.Y + RejectionPopupCursorOffset;
        if (x + size.Width > bounds.Width)
            x = cursor.X - RejectionPopupCursorOffset - size.Width;
        if (y + size.Height > bounds.Height)
            y = cursor.Y - RejectionPopupCursorOffset - size.Height;
        x = Math.Max(0, x);
        y = Math.Max(0, y);

        dc.DrawRoundedRectangle(Brushes.Red, new Pen(Brushes.Transparent, 0), new Rect(new Point(x, y), size), 0, 0);
        dc.DrawText(text, new Point(x + RejectionPopupPadding, y + RejectionPopupPadding));
    }
}

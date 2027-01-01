using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using Node.Editor.ViewModel;

namespace Node.Editor.View;

/// <summary>
/// Draws lightweight node shells for the complete graph immediately, independently
/// from the asynchronously realized interactive NodeView controls.
/// </summary>
public sealed class NodeShellLayer : FrameworkElement
{
    private GraphViewModel? _graph;
    private readonly HashSet<NodeViewModel> _observedNodes = [];

    public NodeShellLayer()
    {
        IsHitTestVisible = false;
        DataContextChanged += OnDataContextChanged;
        Loaded += (_, _) => Observe(DataContext as GraphViewModel);
        Unloaded += (_, _) => Observe(null);
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsLoaded) Observe(e.NewValue as GraphViewModel);
    }

    private void Observe(GraphViewModel? graph)
    {
        if (ReferenceEquals(_graph, graph)) return;
        if (_graph is not null)
        {
            _graph.Nodes.CollectionChanged -= OnNodesChanged;
            _graph.PropertyChanged -= OnGraphPropertyChanged;
            foreach (var node in _observedNodes) node.PropertyChanged -= OnNodePropertyChanged;
            _observedNodes.Clear();
        }
        _graph = graph;
        if (graph is not null)
        {
            graph.Nodes.CollectionChanged += OnNodesChanged;
            graph.PropertyChanged += OnGraphPropertyChanged;
            foreach (var node in graph.Nodes) ObserveNode(node);
        }
        InvalidateVisual();
    }

    private void OnNodesChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Reset)
        {
            foreach (var node in _observedNodes) node.PropertyChanged -= OnNodePropertyChanged;
            _observedNodes.Clear();
            if (_graph is not null)
                foreach (var node in _graph.Nodes) ObserveNode(node);
        }
        else
        {
            if (e.OldItems is not null)
                foreach (NodeViewModel node in e.OldItems) UnobserveNode(node);
            if (e.NewItems is not null)
                foreach (NodeViewModel node in e.NewItems) ObserveNode(node);
        }
        InvalidateVisual();
    }

    private void ObserveNode(NodeViewModel node)\n    {\n        if (_observedNodes.Add(node)) node.PropertyChanged += OnNodePropertyChanged;\n    }\n\n    private void UnobserveNode(NodeViewModel node)\n    {\n        if (_observedNodes.Remove(node)) node.PropertyChanged -= OnNodePropertyChanged;\n    }\n\n    private void OnGraphPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(GraphViewModel.Zoom) or nameof(GraphViewModel.PanX) or
            nameof(GraphViewModel.PanY) or nameof(GraphViewModel.IsLowDetail))
            InvalidateVisual();
    }

    private void OnNodePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(NodeViewModel.X) or nameof(NodeViewModel.Y) or
            nameof(NodeViewModel.Width) or nameof(NodeViewModel.Height) or
            nameof(NodeViewModel.DisplayName) or nameof(NodeViewModel.Color) or
            nameof(NodeViewModel.IsSelected) or nameof(NodeViewModel.IsError))
            InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if (_graph is not { } graph || graph.Zoom <= 0) return;

        var viewport = GraphViewport.GetVisibleCanvasBounds(
            graph.Width, graph.Height, graph.Zoom, graph.PanX, graph.PanY, 0);
        foreach (var node in graph.Nodes)
        {
            var width = Math.Max(node.Width, 260);
            var height = Math.Max(node.Height,
                56 + (node.InputPorts.Count + node.OutputPorts.Count) * 24 + node.SubGraphs.Count * 28);
            var bounds = new Rect(node.X, node.Y, width, height);
            if (!GraphViewport.Intersects(bounds, viewport)) continue;

            var border = node.IsSelected
                ? SystemColors.HighlightBrush
                : node.IsError ? Brushes.Red
                : SystemColors.ActiveBorderBrush;
            dc.DrawRoundedRectangle(SystemColors.WindowBrush, new Pen(border, node.IsSelected || node.IsError ? 2 : 1),
                bounds, 3, 3);
            var dot = new Rect(node.X + 12, node.Y + 15, 10, 10);
            dc.DrawEllipse(new SolidColorBrush((Color)ColorConverter.ConvertFromString(node.Color)),
                new Pen(SystemColors.ActiveBorderBrush, 1), new Point(dot.X + 5, dot.Y + 5), 5, 5);
            var text = new FormattedText(node.DisplayName, System.Globalization.CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight, new Typeface("Segoe UI"), 12,
                SystemColors.ControlTextBrush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(text, new Point(node.X + 28, node.Y + 12));
        }
    }
}

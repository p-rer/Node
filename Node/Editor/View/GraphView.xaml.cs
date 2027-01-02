using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Threading;
using Node.Editor.View.Adorners;
using Node.Editor.ViewModel;

namespace Node.Editor.View;

public partial class GraphView
{
    public static readonly DependencyProperty ModeProperty =
        DependencyProperty.Register(
            nameof(Mode),
            typeof(GraphControlMode),
            typeof(GraphView),
            new PropertyMetadata(GraphControlMode.RectSelection, OnModeChanged));

    private readonly long _createdAt = Stopwatch.GetTimestamp();
    private bool _initialLoadMeasured;

    private ConnectionAdorner? _connectionAdorner;
    private bool _ctrlRightPanning;

    private bool _isPanning;
    private bool _isSelecting;
    private GraphViewModel? _observedGraph;
    private MouseButton? _panButton;
    private Point _panStart;
    private SelectionAdornerBase? _selectionAdorner;
    private Point _selectionStart;
    private bool _suppressNextContextMenu;

    public GraphView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        DataContextChanged += OnDataContextChanged;
        SizeChanged += OnSizeChanged;
        LostMouseCapture += OnLostMouseCapture;
        LostKeyboardFocus += OnLostKeyboardFocus;
    }

    public GraphControlMode Mode
    {
        get => (GraphControlMode)GetValue(ModeProperty);
        set => SetValue(ModeProperty, value);
    }

    private static void OnModeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var control = (GraphView)d;
        control.CancelInteraction();
        var layer = AdornerLayer.GetAdornerLayer(control.RootGrid);
        if (layer is null) return;
        if (control._selectionAdorner != null)
            layer.Remove(control._selectionAdorner);
        control._selectionAdorner = null;

        switch ((GraphControlMode)e.NewValue)
        {
            case GraphControlMode.RectSelection:
                control._selectionAdorner = new RectSelectionAdorner(control.RootGrid);
                layer.Add(control._selectionAdorner);
                break;
            case GraphControlMode.LassoSelection:
                control._selectionAdorner = new LassoSelectionAdorner(control.RootGrid);
                layer.Add(control._selectionAdorner);
                break;
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ObserveGraph(DataContext as GraphViewModel);
        UpdateViewportSize();

        if (!_initialLoadMeasured)
        {
            _initialLoadMeasured = true;
            var loadElapsed = Stopwatch.GetElapsedTime(_createdAt);
            var nodeCount = (DataContext as GraphViewModel)?.Nodes.Count ?? 0;
            if (loadElapsed >= TimeSpan.FromMilliseconds(100))
                Debug.WriteLine(
                    $"[GraphView] Initial control construction-to-Loaded took {loadElapsed.TotalMilliseconds:F0} ms; nodes={nodeCount}.");

            var loadedAt = Stopwatch.GetTimestamp();
            Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() =>
            {
                var idleElapsed = Stopwatch.GetElapsedTime(loadedAt);
                if (idleElapsed >= TimeSpan.FromMilliseconds(100))
                    Debug.WriteLine(
                        $"[GraphView] Dispatcher reached ContextIdle {idleElapsed.TotalMilliseconds:F0} ms after initial Loaded.");
            }));
        }
        var layer = AdornerLayer.GetAdornerLayer(RootGrid);
        if (layer is null) return;

        RemoveAdorners(layer);

        _connectionAdorner = new ConnectionAdorner(RootGrid);
        layer.Add(_connectionAdorner);
        _connectionAdorner.DataContext = DataContext;

        switch (Mode)
        {
            case GraphControlMode.RectSelection:
                _selectionAdorner = new RectSelectionAdorner(RootGrid);
                break;
            case GraphControlMode.LassoSelection:
                _selectionAdorner = new LassoSelectionAdorner(RootGrid);
                break;
        }

        if (_selectionAdorner != null)
            layer.Add(_selectionAdorner);
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        CancelInteraction();
        ObserveGraph(null);

        var layer = AdornerLayer.GetAdornerLayer(RootGrid);
        if (layer != null)
        {
            RemoveAdorners(layer);
        }
        else
        {
            _connectionAdorner = null;
            _selectionAdorner = null;
        }
    }

    private void RemoveAdorners(AdornerLayer layer)
    {
        if (_connectionAdorner != null)
        {
            layer.Remove(_connectionAdorner);
            _connectionAdorner = null;
        }

        if (_selectionAdorner != null)
        {
            layer.Remove(_selectionAdorner);
            _selectionAdorner = null;
        }
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        CancelInteraction();
        ObserveGraph(IsLoaded ? e.NewValue as GraphViewModel : null);
        UpdateViewportSize();
        if (_connectionAdorner != null)
        {
            _connectionAdorner.DataContext = e.NewValue;
            _connectionAdorner.InvalidateVisual();
        }
    }

    private void ObserveGraph(GraphViewModel? graph)
    {
        if (ReferenceEquals(_observedGraph, graph)) return;
        if (_observedGraph != null)
            PropertyChangedEventManager.RemoveHandler(_observedGraph, OnGraphPropertyChanged, "");
        _observedGraph = graph;
        if (graph != null)
            PropertyChangedEventManager.AddHandler(graph, OnGraphPropertyChanged, "");
    }

    private void OnGraphPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // DrawingContext content is retained; clearing the VM alone does not erase it.
        if (e.PropertyName is nameof(GraphViewModel.DraggingFromPort)
            or nameof(GraphViewModel.TemporaryEndPoint) or nameof(GraphViewModel.ConnectionRejectionMessage)
            or nameof(GraphViewModel.Zoom)
            or nameof(GraphViewModel.PanX) or nameof(GraphViewModel.PanY) or null or "")
            _connectionAdorner?.InvalidateVisual();
    }

    private void CancelInteraction()
    {
        _isSelecting = false;
        _isPanning = false;
        _ctrlRightPanning = false;
        _panButton = null;
        _selectionAdorner?.Clear();
        if (Mouse.Captured is PortView port && port.IsDescendantOf(this))
            port.CancelConnection();
        if (_observedGraph != null)
        {
            _observedGraph.DraggingFromPort = null;
            _observedGraph.TemporaryEndPoint = null;
        }

        if (IsMouseCaptured) ReleaseMouseCapture();
    }

    private static bool IsAdditiveSelectionModifier()
    {
        return Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) || Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
    }

    // 再描画などでフォーカスを持つ要素がツリーから消えると、フォーカスがどこにも無い状態になる。
    // ウィンドウがアクティブなままそうなった場合は、キャンバスへフォーカスを戻す。
    private void OnLostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (e.NewFocus != null || !IsLoaded) return;

        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (!IsLoaded || !IsVisible || Window.GetWindow(this) is not { IsActive: true }) return;
            if (Keyboard.FocusedElement == null || ReferenceEquals(Keyboard.FocusedElement, Window.GetWindow(this)))
                Focus();
        });
    }

    // ノードキャンバスをクリックしたらキーボードフォーカスを取り、ツール内のショートカットを有効にする。
    // すでに内側（テキストボックス等）にフォーカスがある場合は奪わない。
    private void OnPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (IsKeyboardFocusWithin) return;
        Focus();
        // AvalonDockはクリックでツールをアクティブ化した後、非同期でフォーカスを移すことがある。
        // それに負けないよう、処理が一巡した後でもう一度フォーカスを取る。
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (!IsKeyboardFocusWithin) Keyboard.Focus(this);
        });
    }

    private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is not GraphViewModel vm) return;

        if (vm.DraggingFromPort != null || _isPanning || _isSelecting) return;

        _isSelecting = Mode != GraphControlMode.Pan;
        _selectionStart = e.GetPosition(this);

        if (!IsAdditiveSelectionModifier())
            vm.ClearSelection();
        if (Mode is GraphControlMode.RectSelection && _selectionAdorner is RectSelectionAdorner rectSelectionAdorner)
        {
            rectSelectionAdorner.Update(_selectionStart, _selectionStart);
        }
        else if (Mode is GraphControlMode.LassoSelection &&
                 _selectionAdorner is LassoSelectionAdorner lassoSelectionAdorner)
        {
            lassoSelectionAdorner.Begin(_selectionStart);
        }
        else if (Mode is GraphControlMode.Pan)
        {
            _isPanning = true;
            _panButton = MouseButton.Left;
            _panStart = e.GetPosition(RootGrid);
        }

        if (!CaptureMouse()) CancelInteraction();
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (DataContext is not GraphViewModel vm) return;

        if (_isPanning)
        {
            var current = e.GetPosition(RootGrid);
            var delta = current - _panStart;

            vm.PanX += delta.X;
            vm.PanY += delta.Y;

            _panStart = current;
            return;
        }

        if (vm.DraggingFromPort != null)
        {
            vm.TemporaryEndPoint = e.GetPosition(this);
            _connectionAdorner?.InvalidateVisual();
            return;
        }

        if (_isSelecting)
        {
            var current = e.GetPosition(this);
            if (Mode is GraphControlMode.RectSelection &&
                _selectionAdorner is RectSelectionAdorner rectSelectionAdorner)
                rectSelectionAdorner.Update(_selectionStart, current);
            else if (Mode is GraphControlMode.LassoSelection &&
                     _selectionAdorner is LassoSelectionAdorner lassoSelectionAdorner)
                lassoSelectionAdorner.AddPoint(current);

            e.Handled = true;
        }
    }

    private void OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is not GraphViewModel vm) return;

        if (_isPanning && _panButton == MouseButton.Left)
        {
            _isPanning = false;
            _panButton = null;
            ReleaseMouseCapture();
        }

        if (vm.DraggingFromPort != null)
        {
            vm.DraggingFromPort = null;
            vm.TemporaryEndPoint = null;
            _connectionAdorner?.InvalidateVisual();
            return;
        }

        if (_isSelecting)
        {
            var add = IsAdditiveSelectionModifier();
            var mode = Mode;
            var selectionAdorner = _selectionAdorner;

            _isSelecting = false;
            ReleaseMouseCapture();

            switch (mode)
            {
                case GraphControlMode.RectSelection when selectionAdorner is RectSelectionAdorner rectSelectionAdorner:
                    vm.ApplyRectSelection(rectSelectionAdorner.CurrentRect, add);
                    break;
                case GraphControlMode.LassoSelection
                    when selectionAdorner is LassoSelectionAdorner lassoSelectionAdorner:
                    vm.ApplyLassoSelection(lassoSelectionAdorner.Points, add);
                    break;
            }

            selectionAdorner?.Clear();
        }
    }

    private void OnLostMouseCapture(object sender, MouseEventArgs e)
    {
        // Child controls also bubble this event. Only cancel our own capture.
        if (!ReferenceEquals(e.OriginalSource, this) || (!_isSelecting && !_isPanning)) return;
        CancelInteraction();
    }

    private void OnMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (DataContext is not GraphViewModel vm) return;

        var mousePos = e.GetPosition(RootGrid);
        var oldZoom = vm.Zoom;

        var zoomFactor = Keyboard.Modifiers.HasFlag(ModifierKeys.Control) ? 1.05 : 1.1;
        var delta = e.Delta > 0 ? zoomFactor : 1.0 / zoomFactor;
        var newZoom = oldZoom * delta;

        if (newZoom < 0.1) newZoom = 0.1;
        if (newZoom > 5.0) newZoom = 5.0;

        vm.Zoom = newZoom;

        vm.PanX = mousePos.X - (mousePos.X - vm.PanX) * (newZoom / oldZoom);
        vm.PanY = mousePos.Y - (mousePos.Y - vm.PanY) * (newZoom / oldZoom);

        e.Handled = true;
    }

    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_isSelecting || _isPanning ||
            DataContext is GraphViewModel { DraggingFromPort: not null }) return;

        switch (e.ChangedButton)
        {
            case MouseButton.Right:
            {
                // A handled Ctrl+right release may never open a context menu.
                // Do not carry its suppression flag into a later right click.
                _suppressNextContextMenu = false;
                if (DataContext is not GraphViewModel vm) return;

                if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
                {
                    _isPanning = true;
                    _ctrlRightPanning = true;
                    _panButton = MouseButton.Right;
                    _panStart = e.GetPosition(RootGrid);
                    if (!CaptureMouse()) CancelInteraction();
                    e.Handled = true;
                    return;
                }

                var screen = e.GetPosition(this);
                var canvas = vm.TransformToCanvas(screen);
                vm.PendingContextPoint = canvas;
                break;
            }
            case MouseButton.Middle:
            {
                _isPanning = true;
                _panButton = MouseButton.Middle;
                _panStart = e.GetPosition(RootGrid);
                if (!CaptureMouse()) CancelInteraction();

                e.Handled = true;
                break;
            }
        }
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Right && _ctrlRightPanning)
        {
            _isPanning = false;
            _ctrlRightPanning = false;
            _panButton = null;
            _suppressNextContextMenu = true;
            ReleaseMouseCapture();
            e.Handled = true;
            return;
        }

        if (e.ChangedButton != MouseButton.Middle) return;

        if (_isPanning && _panButton == MouseButton.Middle)
        {
            _isPanning = false;
            _panButton = null;
            ReleaseMouseCapture();
        }

        e.Handled = true;
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateViewportSize();
    }

    private void UpdateViewportSize()
    {
        if (DataContext is GraphViewModel vm)
        {
            vm.Width = ActualWidth;
            vm.Height = ActualHeight;
        }
    }

    private void OnContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (_suppressNextContextMenu)
        {
            _suppressNextContextMenu = false;
            e.Handled = true;
            return;
        }

        if (DataContext is GraphViewModel vm)
        {
            var pos = Mouse.GetPosition(this);
            vm.PendingContextPoint = vm.TransformToCanvas(pos);
        }
    }
}

public enum GraphControlMode
{
    RectSelection,
    LassoSelection,
    Pan
}
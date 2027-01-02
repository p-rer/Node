using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Node.Editor.ViewModel;
using Node.Graph.Port;

namespace Node.Editor.View;

public partial class NodeView
{
    private static readonly Queue<WeakReference<NodeView>> PendingCacheScaleUpdates = new();
    private static readonly HashSet<NodeView> QueuedCacheScaleUpdates = [];
    private static DispatcherTimer? _cacheScaleScheduler;
    // ノードのドラッグ・クリック用
    private const double DragThreshold = 4.0;
    private NodeViewModel? _argumentPortsVm;
    private GraphViewModel? _dragGraph;
    private bool _isDragging;
    private readonly BitmapCache _bitmapCache = new()
    {
        EnableClearType = true,
        RenderAtScale = 1.0,
        SnapsToDevicePixels = true
    };
    private readonly DispatcherTimer _cacheScaleTimer;
    private GraphViewModel? _cacheGraph;
    private GraphNodePanel? _ownerPanel;

    private bool _isMouseDown;
    private Point _mouseDownPos;

    public NodeView()
    {
        InitializeComponent();
        CacheMode = _bitmapCache;
        _cacheScaleTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(180)
        };
        _cacheScaleTimer.Tick += (_, _) =>
        {
            _cacheScaleTimer.Stop();
            QueueCacheScaleUpdate();
        };

        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        SizeChanged += OnSizeChanged;
        LostMouseCapture += OnLostMouseCapture;
        DataContextChanged += OnDataContextChanged;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _ownerPanel = FindParent<GraphNodePanel>(this);
        ObserveArgumentPorts(DataContext as NodeViewModel);
        (DataContext as NodeViewModel)?.ActivateView();
        ObserveCacheGraph(FindParent<GraphView>(this)?.DataContext as GraphViewModel);
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        FinishDrag();
        _cacheScaleTimer.Stop();
        QueuedCacheScaleUpdates.Remove(this);
        var viewModel = DataContext as NodeViewModel;
        var ownerPanel = _ownerPanel;
        Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
        {
            // A GraphView/tab unload may temporarily unload every child. Release the heavy
            // editor metadata only when this panel remains active and the item was virtualized.
            if (!IsLoaded && ownerPanel?.IsLoaded == true &&
                (DataContext == null || ReferenceEquals(DataContext, viewModel)))
                viewModel?.DeactivateView();
        }));
        ObserveArgumentPorts(null);
        ObserveCacheGraph(null);
    }

    private void ObserveCacheGraph(GraphViewModel? graph)
    {
        if (ReferenceEquals(_cacheGraph, graph))
        {
            UpdateCacheScale();
            return;
        }

        if (_cacheGraph != null)
            _cacheGraph.PropertyChanged -= OnCacheGraphPropertyChanged;

        _cacheGraph = graph;
        if (_cacheGraph != null)
            _cacheGraph.PropertyChanged += OnCacheGraphPropertyChanged;

        _cacheScaleTimer.Stop();
        UpdateCacheScale();
    }

    private void OnCacheGraphPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(GraphViewModel.Zoom) or null or ""))
            return;

        _cacheScaleTimer.Stop();
        _cacheScaleTimer.Start();
    }

    private void QueueCacheScaleUpdate()
    {
        if (_cacheGraph == null || !IsLoaded || !QueuedCacheScaleUpdates.Add(this))
            return;

        PendingCacheScaleUpdates.Enqueue(new WeakReference<NodeView>(this));
        _cacheScaleScheduler ??= CreateCacheScaleScheduler();
        _cacheScaleScheduler.Start();
    }

    private static DispatcherTimer CreateCacheScaleScheduler()
    {
        var timer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(16)
        };
        timer.Tick += (_, _) =>
        {
            while (PendingCacheScaleUpdates.Count > 0)
            {
                var pending = PendingCacheScaleUpdates.Dequeue();
                if (!pending.TryGetTarget(out var view) ||
                    !QueuedCacheScaleUpdates.Remove(view))
                    continue;

                if (view.IsLoaded)
                    view.UpdateCacheScale();
                break;
            }

            if (PendingCacheScaleUpdates.Count == 0)
                _cacheScaleScheduler?.Stop();
        };
        return timer;
    }

    private void UpdateCacheScale()
    {
        if (_cacheGraph == null)
            return;

        var targetScale = Math.Clamp(_cacheGraph.Zoom, 0.5, 5.0);
        if (ActualWidth > 0 && ActualHeight > 0)
        {
            var dimensionLimit = Math.Min(2048.0 / ActualWidth, 2048.0 / ActualHeight);
            if (targetScale > dimensionLimit)
            {
                // Do not leave a visibly undersampled cached bitmap at high zoom. In this
                // range, preserve vector-quality WPF rendering instead of trading fidelity
                // for cache reuse; the cache can be re-enabled after zooming back out.
                CacheMode = null;
                return;
            }
        }

        if (Math.Abs(_bitmapCache.RenderAtScale - targetScale) >= 0.01)
            _bitmapCache.RenderAtScale = targetScale;

        if (!ReferenceEquals(CacheMode, _bitmapCache))
            CacheMode = _bitmapCache;
    }

    private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_isMouseDown) return;
        if (FindParent<GraphView>(this) is not { DataContext: GraphViewModel graphVm } graphView) return;
        _dragGraph = graphVm;
        _isMouseDown = true;
        _isDragging = false;

        _mouseDownPos = graphVm.TransformToCanvas(e.GetPosition(graphView));

        e.Handled = true;
        Focus();
        if (!CaptureMouse()) FinishDrag();
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (!_isMouseDown) return;
        if (DataContext is not NodeViewModel vm) return;
        if (FindParent<GraphView>(this) is not { DataContext: GraphViewModel graphVm } graphView) return;

        var currentPos = graphVm.TransformToCanvas(e.GetPosition(graphView));
        var delta = currentPos - _mouseDownPos;

        if (!_isDragging)
        {
            if (Math.Abs(delta.X) > DragThreshold || Math.Abs(delta.Y) > DragThreshold)
            {
                _isDragging = true;

                graphVm.BeginNodeDrag(vm);
            }
            else
            {
                return;
            }
        }

        graphVm.UpdateNodeDrag(delta);

        _mouseDownPos = currentPos;

        e.Handled = true;
    }

    private void OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isMouseDown) return;

        var wasDragging = _isDragging;
        var vm = DataContext as NodeViewModel;
        var graphVm = _dragGraph;

        _isMouseDown = false;
        _isDragging = false;
        _dragGraph = null;

        ReleaseMouseCapture();

        if (wasDragging)
        {
            graphVm?.EndNodeDrag();
        }
        else if (vm != null && graphVm != null)
        {
            if ((Keyboard.Modifiers & (ModifierKeys.Shift | ModifierKeys.Control)) != 0)
            {
                if (graphVm.SelectedNodes.Contains(vm))
                {
                    graphVm.SelectedNodes.Remove(vm);
                    vm.IsSelected = false;
                }
                else
                {
                    graphVm.AddToSelection(vm);
                }
            }
            else
            {
                graphVm.SelectSingle(vm);
            }
        }

        e.Handled = true;
    }

    private void OnMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) return;
        if (DataContext is not NodeViewModel vm) return;
        if (FindParent<GraphView>(this)?.DataContext is not GraphViewModel graphVm) return;

        if (!graphVm.SelectedNodes.Contains(vm))
            graphVm.SelectSingle(vm);
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        FinishDrag();
        if (IsLoaded)
        {
            (e.OldValue as NodeViewModel)?.DeactivateView();
            (e.NewValue as NodeViewModel)?.ActivateView();
        }
        ObserveArgumentPorts(IsLoaded ? e.NewValue as NodeViewModel : null);
    }

    private void ObserveArgumentPorts(NodeViewModel? vm)
    {
        if (_argumentPortsVm != null)
            _argumentPortsVm.EditArgumentPortsRequested -= OnEditArgumentPortsRequested;
        _argumentPortsVm = vm is { CanEditPorts: true } ? vm : null;
        if (_argumentPortsVm != null)
            _argumentPortsVm.EditArgumentPortsRequested += OnEditArgumentPortsRequested;
    }

    private void OnEditArgumentPortsRequested(object? sender, EventArgs e)
    {
        if (sender is NodeViewModel vm) EditArgumentPorts(vm);
    }

    private void AddArgumentPortButton_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not NodeViewModel { CanEditPorts: true } vm) return;
        if (GetDialogOwner() is not { } owner) return;

        var current = vm.GetArgumentPortDefinitions();
        if (!ArgumentPortEditWindow.TryCreate(owner, current.Select(GetLabel).ToList(), out var definition,
                vm.IsTextPortsOnly, vm.GetPortEditOptions()))
            return;

        vm.ApplyArgumentPorts([.. current, definition]);
    }

    private void EditArgumentPorts(NodeViewModel vm)
    {
        if (GetDialogOwner() is not { } owner) return;

        if (ArgumentPortsWindow.TryEdit(owner, vm.GetArgumentPortDefinitions(), out var result, vm.IsTextPortsOnly,
                vm.GetPortEditOptions()))
            vm.ApplyArgumentPorts(result);
    }

    private void EditInputPortsButton_Click(object sender, RoutedEventArgs e)
    {
        EditSubGraphPorts(false);
    }

    private void EditOutputPortsButton_Click(object sender, RoutedEventArgs e)
    {
        EditSubGraphPorts(true);
    }

    private void EditSubGraphPorts(bool outputs)
    {
        if (DataContext is not NodeViewModel { CanEditSubGraphPorts: true } vm) return;
        if (GetDialogOwner() is not { } owner) return;

        var options = outputs ? PortEditOptions.SubGraphOutput : PortEditOptions.SubGraphInput;
        if (ArgumentPortsWindow.TryEdit(owner, vm.GetSubGraphPortDefinitions(outputs), out var result,
                options: options))
            vm.ApplySubGraphPorts(outputs, result);
    }

    private Window? GetDialogOwner()
    {
        return Window.GetWindow(this) ?? Application.Current?.MainWindow;
    }

    private static string GetLabel(PortDefinition definition)
    {
        return definition.GetDisplayLabel();
    }

    private void OnLostMouseCapture(object sender, MouseEventArgs e)
    {
        if (ReferenceEquals(e.OriginalSource, this)) FinishDrag();
    }

    private void FinishDrag()
    {
        var graph = _dragGraph;
        var wasDragging = _isDragging;
        _isMouseDown = false;
        _isDragging = false;
        _dragGraph = null;
        if (IsMouseCaptured) ReleaseMouseCapture();
        if (wasDragging) graph?.EndNodeDrag();
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (DataContext is NodeViewModel vm)
        {
            vm.Width = ActualWidth;
            vm.Height = ActualHeight;
        }
    }

    private static T? FindParent<T>(DependencyObject? child) where T : DependencyObject
    {
        if (child == null)
            return null;
        var parentObject = VisualTreeHelper.GetParent(child);

        return parentObject switch
        {
            null => null,
            T parent => parent,
            _ => FindParent<T>(parentObject)
        };
    }
}
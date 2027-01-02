using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Node.Editor.View;

// Only graph/domain services are doubled. Views, capture, routing, dispatcher,
// adorners, drawing retention, and control XAML run on the real WPF runtime.
namespace Node.Editor.ViewModel
{
    public sealed class TestCommand(Action<object?> action) : ICommand
    {
        public bool CanExecute(object? p) => true;
        public void Execute(object? p) => action(p);
        public event EventHandler? CanExecuteChanged { add { } remove { } }
    }
    internal sealed class PortEndpointState : INotifyPropertyChanged
    {
        private Point _position;
        private bool _hasPosition;
        private string _color = "SlateGray";
        public Point Position => _position;
        public bool HasPosition => _hasPosition;
        public string Color => _color;
        public event PropertyChangedEventHandler? PropertyChanged;
        public void SetPosition(Point value) { _position = value; _hasPosition = true; PropertyChanged?.Invoke(this, new(nameof(Position))); PropertyChanged?.Invoke(this, new(nameof(HasPosition))); }
        public void ResetPosition() { _hasPosition = false; PropertyChanged?.Invoke(this, new(nameof(HasPosition))); }
        public void TranslatePosition(Vector delta) { if (_hasPosition) { _position += delta; PropertyChanged?.Invoke(this, new(nameof(Position))); } }
        public void SetColor(string value) { _color = value; PropertyChanged?.Invoke(this, new(nameof(Color))); }
    }
    public sealed class PortViewModel
    {
        public Guid NodeId { get; } = Guid.NewGuid();
        public string Name { get; set; } = "port";
        private Point _position;
        private bool _hasPosition;
        public Point Position { get => _position; set { _position = value; _hasPosition = true; } }
        public bool HasPosition => _hasPosition;
        internal void ResetPosition() => _hasPosition = false;
        public Brush Color => Brushes.White;
        internal void TranslatePosition(Vector delta)
        {
            if (!_hasPosition) return;
            _position += delta;
        }
    }
    public sealed class ConnectionViewModel : INotifyPropertyChanged, IDisposable
    {
        public Guid FromNodeId { get; set; }
        public Guid ToNodeId { get; set; }
        public string FromPortName { get; set; } = "";
        public string ToPortName { get; set; } = "";
        public PortViewModel? FromPort { get; set; }
        public PortViewModel? ToPort { get; set; }
        internal PortEndpointState? FromEndpoint { get; set; }
        internal PortEndpointState? ToEndpoint { get; set; }
        public Geometry Geometry => System.Windows.Media.Geometry.Empty;
        public Brush Brush => Brushes.White;
        public Pen DrawingPen => new(Brush, 2);
        public bool HasProblem { get; set; }
        public string? ProblemMessage { get; set; }
        public event PropertyChangedEventHandler? PropertyChanged;
        public void Dispose() { }
    }
    public sealed class NodeViewModel : INotifyPropertyChanged
    {
        private double _x, _y, _width, _height;
        public Guid Id { get; } = Guid.NewGuid();
        public double X { get => _x; set { if (_x == value) return; _x = value; PropertyChanged?.Invoke(this, new(nameof(X))); } }
        public double Y { get => _y; set { if (_y == value) return; _y = value; PropertyChanged?.Invoke(this, new(nameof(Y))); } }
        public const double EstimatedWidth = 420;
        public double Width { get => _width > 0 ? _width : EstimatedWidth; set { if (_width == value) return; _width = value; PropertyChanged?.Invoke(this, new(nameof(Width))); } }
        public double Height { get => _height > 0 ? _height : EstimatedHeight; set { if (_height == value) return; _height = value; PropertyChanged?.Invoke(this, new(nameof(Height))); } }
        public double EstimatedHeight => 88 + _inputPorts.Count * 32 + _outputPorts.Count * 32 + _subGraphs.Count * 28 + (HasPreview ? Math.Min(2000, Math.Max(180, 64 + Math.Ceiling(PreviewText.Length / 32d) * 16 + (HasPreviewImage ? 160 : 0))) : 0);
        private readonly ObservableCollection<object> _inputPorts = [];
        private readonly ObservableCollection<object> _outputPorts = [];
        private readonly ObservableCollection<object> _subGraphs = [];
        public ObservableCollection<object> InputPorts =>
            ThrowOnPortAccess ? throw new InvalidOperationException("Unrealized node port data was accessed.") : _inputPorts;
        public ObservableCollection<object> OutputPorts =>
            ThrowOnPortAccess ? throw new InvalidOperationException("Unrealized node port data was accessed.") : _outputPorts;
        public ObservableCollection<object> SubGraphs =>
            ThrowOnPortAccess ? throw new InvalidOperationException("Unrealized node port data was accessed.") : _subGraphs;
        public bool ThrowOnPortAccess { get; set; }
        public bool IsViewDataCreated => !ThrowOnPortAccess;
        private bool _hasPreview;
        private string _previewText = "";
        private bool _hasPreviewImage;
        private ImageSource? _previewImage;
        public bool HasPreview { get => _hasPreview; set { if (_hasPreview == value) return; _hasPreview = value; PropertyChanged?.Invoke(this, new(nameof(HasPreview))); PropertyChanged?.Invoke(this, new(nameof(EstimatedHeight))); } }
        public string PreviewText { get => _previewText; set { if (_previewText == value) return; _previewText = value; PropertyChanged?.Invoke(this, new(nameof(PreviewText))); PropertyChanged?.Invoke(this, new(nameof(EstimatedHeight))); } }
        public ImageSource? PreviewImage { get => _previewImage; set { if (ReferenceEquals(_previewImage, value)) return; _previewImage = value; PropertyChanged?.Invoke(this, new(nameof(PreviewImage))); } }
        public bool HasPreviewImage { get => _hasPreviewImage; set { if (_hasPreviewImage == value) return; _hasPreviewImage = value; PropertyChanged?.Invoke(this, new(nameof(HasPreviewImage))); PropertyChanged?.Invoke(this, new(nameof(EstimatedHeight))); } }
        public event PropertyChangedEventHandler? PropertyChanged;
        public void ActivateView()
        {
            if (!ThrowOnPortAccess) return;
            ThrowOnPortAccess = false;
            PropertyChanged?.Invoke(this, new(nameof(IsViewDataCreated)));
        }
        public void DeactivateView()
        {
            if (ThrowOnPortAccess) return;
            ThrowOnPortAccess = true;
            PropertyChanged?.Invoke(this, new(nameof(IsViewDataCreated)));
        }
        private int _zOrder;
        public int ZOrder { get => _zOrder; set { if (_zOrder == value) return; _zOrder = value; PropertyChanged?.Invoke(this, new(nameof(ZOrder))); } }
        public bool IsSelected { get; set; }
        public bool CanEditPorts { get; set; }
        public bool IsTextPortsOnly { get; set; }
        internal PortEditOptions? GetPortEditOptions() => null;
        public bool CanEditSubGraphPorts { get; set; }
        public Node.Graph.Port.PortDefinition[] GetSubGraphPortDefinitions(bool outputs) => [];
        public void ApplySubGraphPorts(bool outputs, Node.Graph.Port.PortDefinition[] definitions) { }
        public event EventHandler? EditArgumentPortsRequested;
        public int SubscriberCount => EditArgumentPortsRequested?.GetInvocationList().Length ?? 0;
        public Node.Graph.Port.PortDefinition[] GetArgumentPortDefinitions() => [];
        public void ApplyArgumentPorts(Node.Graph.Port.PortDefinition[] definitions) { }
    }
    public sealed class GraphViewModel : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;
        private void Notify([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new(name));
        private double _zoom = 1;
        private double _panX;
        private double _panY;
        private readonly MatrixTransform _cameraTransform = new();
        public MatrixTransform CameraTransform => _cameraTransform;
        public PortViewModel? DraggingFromPort { get; set { field = value; Notify(); } }
        public PortViewModel? HoveringPort { get; set { field = value; Notify(); } }
        public string? ConnectionRejectionMessage { get; set { field = value; Notify(); } }
        public Point? TemporaryEndPoint { get; set { field = value; Notify(); } }
        public double Zoom { get => _zoom; set => SetCamera(value, _panX, _panY); }
        public double PanX { get => _panX; set => SetCamera(_zoom, value, _panY); }
        public double PanY { get => _panY; set => SetCamera(_zoom, _panX, value); }
        public void SetCamera(double zoom, double panX, double panY)
        {
            var zoomChanged = _zoom != zoom;
            var panXChanged = _panX != panX;
            var panYChanged = _panY != panY;
            if (!zoomChanged && !panXChanged && !panYChanged) return;
            _zoom = zoom;
            _panX = panX;
            _panY = panY;
            if (zoomChanged) Notify(nameof(Zoom));
            if (panXChanged) Notify(nameof(PanX));
            if (panYChanged) Notify(nameof(PanY));
            _cameraTransform.Matrix = new Matrix(zoom, 0, 0, zoom, panX, panY);
            Notify(nameof(CameraTransform));
        }
        public void PanBy(double deltaX, double deltaY) => SetCamera(_zoom, _panX + deltaX, _panY + deltaY);
        public void ZoomAt(Point point, double newZoom)
        {
            if (_zoom <= 0) return;
            var ratio = newZoom / _zoom;
            SetCamera(newZoom, point.X - (point.X - _panX) * ratio, point.Y - (point.Y - _panY) * ratio);
        }
        public double Width { get; set { field = value; Notify(); } }
        public double Height { get; set { field = value; Notify(); } }
        public Point? PendingContextPoint { get; set; }
        public ObservableCollection<ConnectionViewModel> Connections { get; } = [];
        public ObservableCollection<ConnectionViewModel> VisibleConnections { get; } = [];
        public ObservableCollection<ConnectionViewModel> VisibleProblemConnections { get; } = [];
        public ObservableCollection<NodeViewModel> Nodes { get; } = [];
        public ObservableCollection<NodeViewModel> SelectedNodes { get; } = [];
        internal void UpdateVisibleConnections(IEnumerable<ConnectionViewModel> visibleConnections)
        {
            var visible = visibleConnections.ToHashSet();
            var ordered = Connections.Where(visible.Contains).ToArray();
            SyncVisible(VisibleConnections, ordered);
            SyncVisible(VisibleProblemConnections, ordered.Where(connection => connection.HasProblem).ToArray());
        }
        private static void SyncVisible(ObservableCollection<ConnectionViewModel> current, IReadOnlyCollection<ConnectionViewModel> desired)
        {
            var desiredSet = desired.ToHashSet();
            for (var i = current.Count - 1; i >= 0; i--)
                if (!desiredSet.Contains(current[i])) current.RemoveAt(i);
            var existing = current.ToHashSet();
            foreach (var connection in desired)
                if (existing.Add(connection)) current.Add(connection);
        }
        public int ConnectCount, SelectionCount, EndDragCount, LastPolygonCount;
        public object? LastConnection;
        public ICommand ConnectPortsCommand => new TestCommand(p => { ConnectCount++; LastConnection = p; });
        public ICommand DisconnectCommand => new TestCommand(_ => { });
        public void ClearSelection() => SelectedNodes.Clear();
        public void ApplyRectSelection(Rect r, bool add) => SelectionCount++;
        public void ApplyLassoSelection(IReadOnlyList<Point> p, bool add) { SelectionCount++; LastPolygonCount = p.Count; }
        public Point TransformToCanvas(Point p) => new((p.X - PanX) / Zoom, (p.Y - PanY) / Zoom);
        public Point TransformToScreen(Point p) => new(p.X * Zoom + PanX, p.Y * Zoom + PanY);
        public void EndNodeDrag() => EndDragCount++;
        public void BeginNodeDrag(NodeViewModel n) { }
        public void UpdateNodeDrag(Vector d) { }
        public void SelectSingle(NodeViewModel n) { ClearSelection(); AddToSelection(n); }
        public void AddToSelection(NodeViewModel n) => SelectedNodes.Add(n);
    }
}
namespace Node.Graph.Port
{
    public sealed class PortDefinition
    {
        public string Label = "", Name = "";
        public string GetDisplayLabel() => string.IsNullOrEmpty(Label) ? Name : Label;
    }
}
namespace Node.Editor.View
{
    public sealed class PortEditOptions
    {
        public static PortEditOptions SubGraphInput { get; } = new();
        public static PortEditOptions SubGraphOutput { get; } = new();
    }
    public static class ArgumentPortEditWindow
    {
        public static bool TryCreate(Window w, List<string> labels, out Node.Graph.Port.PortDefinition d, bool textOnly = false, PortEditOptions? options = null) { d = new(); return false; }
    }
    public static class ArgumentPortsWindow
    {
        public static bool TryEdit(Window w, Node.Graph.Port.PortDefinition[] d, out Node.Graph.Port.PortDefinition[] r, bool textOnly = false, PortEditOptions? options = null) { r = []; return false; }
    }
}

// The generated localizers implement the host contract; translations and
// ResourceManager accessors are generated from the production CSV files.
namespace YukkuriMovieMaker.Plugin
{
    public interface ILocalizePlugin
    {
        string Name { get; }
        void SetCulture(System.Globalization.CultureInfo cultureInfo);
    }
}

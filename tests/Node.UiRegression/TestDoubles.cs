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
    }
    public sealed class ConnectionViewModel : INotifyPropertyChanged, IDisposable
    {
        public Guid FromNodeId { get; set; }
        public Guid ToNodeId { get; set; }
        public string FromPortName { get; set; } = "";
        public string ToPortName { get; set; } = "";
        public Geometry Geometry => System.Windows.Media.Geometry.Empty;
        public Brush Brush => Brushes.White;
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
        public double EstimatedHeight => 88 + InputPorts.Count * 32 + OutputPorts.Count * 32 + SubGraphs.Count * 28 + (HasPreview ? Math.Min(2000, Math.Max(180, 64 + Math.Ceiling(PreviewText.Length / 32d) * 16 + (HasPreviewImage ? 160 : 0))) : 0);
        public ObservableCollection<object> InputPorts { get; } = [];
        public ObservableCollection<object> OutputPorts { get; } = [];
        public ObservableCollection<object> SubGraphs { get; } = [];
        private bool _hasPreview;
        private string _previewText = "";
        private bool _hasPreviewImage;
        private ImageSource? _previewImage;
        public bool HasPreview { get => _hasPreview; set { if (_hasPreview == value) return; _hasPreview = value; PropertyChanged?.Invoke(this, new(nameof(HasPreview))); PropertyChanged?.Invoke(this, new(nameof(EstimatedHeight))); } }
        public string PreviewText { get => _previewText; set { if (_previewText == value) return; _previewText = value; PropertyChanged?.Invoke(this, new(nameof(PreviewText))); PropertyChanged?.Invoke(this, new(nameof(EstimatedHeight))); } }
        public ImageSource? PreviewImage { get => _previewImage; set { if (ReferenceEquals(_previewImage, value)) return; _previewImage = value; PropertyChanged?.Invoke(this, new(nameof(PreviewImage))); } }
        public bool HasPreviewImage { get => _hasPreviewImage; set { if (_hasPreviewImage == value) return; _hasPreviewImage = value; PropertyChanged?.Invoke(this, new(nameof(HasPreviewImage))); PropertyChanged?.Invoke(this, new(nameof(EstimatedHeight))); } }
        public event PropertyChangedEventHandler? PropertyChanged;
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
        public PortViewModel? DraggingFromPort { get; set { field = value; Notify(); } }
        public PortViewModel? HoveringPort { get; set { field = value; Notify(); } }
        public string? ConnectionRejectionMessage { get; set { field = value; Notify(); } }
        public Point? TemporaryEndPoint { get; set { field = value; Notify(); } }
        public double Zoom { get; set { field = value; Notify(); } } = 1;
        public double PanX { get; set { field = value; Notify(); } }
        public double PanY { get; set { field = value; Notify(); } }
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

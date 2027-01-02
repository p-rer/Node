using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using Node.Graph;
using Node.Graph.Port;
using Node.Localize;

namespace Node.Editor.ViewModel;

public sealed class ConnectionViewModel : INotifyPropertyChanged, IDisposable
{
    private static readonly Dictionary<Type, string> TypeAliases = new()
    {
        [typeof(bool)] = "bool",
        [typeof(byte)] = "byte",
        [typeof(sbyte)] = "sbyte",
        [typeof(short)] = "short",
        [typeof(ushort)] = "ushort",
        [typeof(int)] = "int",
        [typeof(uint)] = "uint",
        [typeof(long)] = "long",
        [typeof(ulong)] = "ulong",
        [typeof(float)] = "float",
        [typeof(double)] = "double",
        [typeof(decimal)] = "decimal",
        [typeof(string)] = "string",
        [typeof(object)] = "object"
    };

    private readonly PropertyChangedEventHandler _portPropertyChangedHandler;
    private Geometry? _cachedGeometry;
    private Brush? _cachedBrush;
    private Pen? _cachedPen;
    private readonly NodeViewModel? _fromNode;
    private readonly NodeViewModel? _toNode;

    public ConnectionViewModel(
        NodeConnection connection,
        Dictionary<Guid, NodeViewModel> nodeViewModels)
        : this(
            connection,
            nodeViewModels.GetValueOrDefault(connection.FromId),
            nodeViewModels.GetValueOrDefault(connection.ToId))
    {
    }

    internal ConnectionViewModel(
        NodeConnection connection,
        NodeViewModel? fromNode,
        NodeViewModel? toNode)
    {
        FromNodeId = connection.FromId;
        FromPortName = connection.FromPort;
        ToNodeId = connection.ToId;
        ToPortName = connection.ToPort;
        _fromNode = fromNode;
        _toNode = toNode;

        if (_fromNode != null && _toNode != null &&
            _fromNode.NodeLogic.Outputs.TryGetValue(FromPortName, out var output) &&
            _toNode.NodeLogic.Inputs.TryGetValue(ToPortName, out var input))
            ProblemMessage = CreateProblemMessage(
                output.ValueType, input.ValueType, output.Context, input.Context);

        _portPropertyChangedHandler = (_, e) =>
        {
            if (e.PropertyName is nameof(PortViewModel.Position) or nameof(PortViewModel.HasPosition))
            {
                _cachedGeometry = null;
                _cachedBrush = null;
                _cachedPen = null;
                OnPropertyChanged(nameof(Geometry));
                OnPropertyChanged(nameof(Brush));
            }
        };

        RefreshEndpoints();
    }

    public bool IsBoundToNodes(NodeViewModel from, NodeViewModel to) =>
        ReferenceEquals(_fromNode, from) && ReferenceEquals(_toNode, to);

    internal void RefreshEndpoints()
    {
        AttachEndpoints(
            _fromNode?.GetPortIfMaterialized(PortDirection.Output, FromPortName),
            _toNode?.GetPortIfMaterialized(PortDirection.Input, ToPortName));
    }

    private void AttachEndpoints(PortViewModel? fromPort, PortViewModel? toPort)
    {
        if (ReferenceEquals(FromPort, fromPort) && ReferenceEquals(ToPort, toPort))
            return;

        if (FromPort != null)
            FromPort.PropertyChanged -= _portPropertyChangedHandler;
        if (ToPort != null)
            ToPort.PropertyChanged -= _portPropertyChangedHandler;

        FromPort = fromPort;
        ToPort = toPort;
        if (ToPort != null)
            ToPort.IsConnected = true;

        if (FromPort != null)
            FromPort.PropertyChanged += _portPropertyChangedHandler;
        if (ToPort != null)
            ToPort.PropertyChanged += _portPropertyChangedHandler;

        _cachedGeometry = null;
        _cachedBrush = null;
        _cachedPen = null;
        OnPropertyChanged(nameof(Geometry));
        OnPropertyChanged(nameof(Brush));
    }

    public Guid FromNodeId { get; }
    public string FromPortName { get; }
    public Guid ToNodeId { get; }
    public string ToPortName { get; }

    public PortViewModel? FromPort { get; private set; }
    public PortViewModel? ToPort { get; private set; }

    public string? ProblemMessage { get; }

    public bool HasProblem => ProblemMessage is not null;

    public Geometry Geometry
    {
        get
        {
            if (_cachedGeometry != null)
                return _cachedGeometry;

            if (FromPort?.HasPosition != true || ToPort?.HasPosition != true)
                return _cachedGeometry = Geometry.Empty;

            var start = FromPort.Position;
            var end = ToPort.Position;
            var dx = Math.Abs(end.X - start.X) * 0.5;
            var c1 = start with { X = start.X + dx };
            var c2 = end with { X = end.X - dx };

            var fig = new PathFigure { StartPoint = start };
            fig.Segments.Add(new BezierSegment(c1, c2, end, true));
            var geometry = new PathGeometry([fig]);
            geometry.Freeze();
            return _cachedGeometry = geometry;
        }
    }

    public Brush Brush
    {
        get
        {
            if (_cachedBrush != null)
                return _cachedBrush;

            if (FromPort is null || ToPort is null)
                return _cachedBrush = new SolidColorBrush(Colors.SlateGray);

            var reverseX = ToPort.Position.X < FromPort.Position.X;
            var reverseY = ToPort.Position.Y < FromPort.Position.Y;
            var brush = new LinearGradientBrush
            {
                StartPoint = reverseX ? reverseY ? new Point(1, 1) : new Point(1, 0)
                    : reverseY ? new Point(0, 1) : new Point(0, 0),
                EndPoint = reverseX ? reverseY ? new Point(0, 1) : new Point(0, 0)
                    : reverseY ? new Point(1, 1) : new Point(1, 0)
            };

            var fromColor = ResolveColor(FromPort.Color);
            var toColor = ResolveColor(ToPort.Color);
            brush.GradientStops.Add(new GradientStop(fromColor, 0.4));
            brush.GradientStops.Add(new GradientStop(toColor, 0.6));
            brush.Freeze();
            return _cachedBrush = brush;
        }
    }

    internal Pen DrawingPen
    {
        get
        {
            if (_cachedPen != null)
                return _cachedPen;

            var pen = new Pen(Brush, 2);
            if (pen.CanFreeze)
                pen.Freeze();
            return _cachedPen = pen;
        }
    }

    /// <summary>
    ///     GraphViewModel がノードの VM を使い回すようになったため、端子の PropertyChanged への購読を
    ///     接続の VM を捨てるたびに解除する。解除しないと、古い接続の VM が端子の位置変更に反応し続ける。
    /// </summary>
    public void Dispose()
    {
        if (FromPort != null)
            FromPort.PropertyChanged -= _portPropertyChangedHandler;
        if (ToPort != null)
            ToPort.PropertyChanged -= _portPropertyChangedHandler;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    internal static string? CreateProblemMessage(
        Type outputType,
        Type inputType,
        PortContext? outputContext = null,
        PortContext? inputContext = null)
    {
        var format = PortTypeCompatibility.Evaluate(outputType, inputType, outputContext, inputContext) switch
        {
            PortCompatibility.Incompatible => TextUi.PortIncompatibleTypes,
            PortCompatibility.ValueMayChange => TextUi.PortValueMayChange,
            PortCompatibility.EnumMismatch => TextUi.PortEnumMismatch,
            _ => null
        };

        return format is null
            ? null
            : string.Format(format, GetTypeDisplayName(outputType), GetTypeDisplayName(inputType));
    }

    private static string GetTypeDisplayName(Type type)
    {
        return TypeAliases.TryGetValue(type, out var alias) ? alias : type.Name;
    }

    private static Color ResolveColor(string colorName)
    {
        try
        {
            if (colorName.StartsWith('#'))
                return (Color)ColorConverter.ConvertFromString(colorName)!;

            if (typeof(Colors).GetProperty(colorName)?.GetValue(null) is Color color)
                return color;
        }
        catch
        {
            // 未知の色名・不正なフォーマットは既定色にフォールバックする。
        }

        return Colors.SlateGray;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }
}
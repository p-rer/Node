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

    private readonly PropertyChangedEventHandler _endpointPropertyChangedHandler;
    private Geometry? _cachedGeometry;
    private Brush? _cachedBrush;
    private Pen? _cachedPen;
    private readonly NodeViewModel? _fromNode;
    private readonly NodeViewModel? _toNode;
    private readonly Type? _fromPortValueType;
    private readonly Type? _toPortValueType;
    private readonly PortContext? _fromPortContext;
    private readonly PortContext? _toPortContext;
    private readonly PortEndpointState? _fromEndpoint;
    private readonly PortEndpointState? _toEndpoint;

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
        _fromEndpoint = fromNode?.GetEndpointState(PortDirection.Output, FromPortName);
        _toEndpoint = toNode?.GetEndpointState(PortDirection.Input, ToPortName);

        if (_fromNode?.NodeLogic.Outputs.TryGetValue(FromPortName, out var output) == true)
        {
            _fromPortValueType = output.ValueType;
            _fromPortContext = output.Context;
        }

        if (_toNode?.NodeLogic.Inputs.TryGetValue(ToPortName, out var input) == true)
        {
            _toPortValueType = input.ValueType;
            _toPortContext = input.Context;
        }

        if (_fromPortValueType != null && _toPortValueType != null)
            ProblemMessage = CreateProblemMessage(
                _fromPortValueType, _toPortValueType, _fromPortContext, _toPortContext);

        if (_toNode?.GetPortIfMaterialized(PortDirection.Input, ToPortName) is { } materializedInput)
            materializedInput.IsConnected = true;

        _endpointPropertyChangedHandler = (_, e) =>
        {
            if (e.PropertyName is null or "" or
                nameof(PortEndpointState.Position) or
                nameof(PortEndpointState.HasPosition) or
                nameof(PortEndpointState.Color))
            {
                _cachedGeometry = null;
                _cachedBrush = null;
                _cachedPen = null;
                OnPropertyChanged(nameof(Geometry));
                OnPropertyChanged(nameof(Brush));
            }
        };

        if (_fromEndpoint != null)
            _fromEndpoint.PropertyChanged += _endpointPropertyChangedHandler;
        if (_toEndpoint != null)
            _toEndpoint.PropertyChanged += _endpointPropertyChangedHandler;
    }

    public bool IsBoundToNodes(NodeViewModel from, NodeViewModel to)
    {
        if (!ReferenceEquals(_fromNode, from) || !ReferenceEquals(_toNode, to))
            return false;

        var hasFrom = from.NodeLogic.Outputs.TryGetValue(FromPortName, out var currentFrom);
        var hasTo = to.NodeLogic.Inputs.TryGetValue(ToPortName, out var currentTo);
        if (hasFrom != (_fromPortValueType != null) || hasTo != (_toPortValueType != null))
            return false;

        return (!hasFrom ||
                currentFrom!.ValueType == _fromPortValueType &&
                Equals(currentFrom.Context, _fromPortContext)) &&
               (!hasTo ||
                currentTo!.ValueType == _toPortValueType &&
                Equals(currentTo.Context, _toPortContext));
    }

    internal PortEndpointState? FromEndpoint => _fromEndpoint;
    internal PortEndpointState? ToEndpoint => _toEndpoint;

    public Guid FromNodeId { get; }
    public string FromPortName { get; }
    public Guid ToNodeId { get; }
    public string ToPortName { get; }

    public PortViewModel? FromPort => _fromNode?.GetPortIfMaterialized(PortDirection.Output, FromPortName);
    public PortViewModel? ToPort => _toNode?.GetPortIfMaterialized(PortDirection.Input, ToPortName);

    public string? ProblemMessage { get; }

    public bool HasProblem => ProblemMessage is not null;

    public Geometry Geometry
    {
        get
        {
            if (_cachedGeometry != null)
                return _cachedGeometry;

            if (_fromEndpoint?.HasPosition != true || _toEndpoint?.HasPosition != true)
                return _cachedGeometry = Geometry.Empty;

            var start = _fromEndpoint.Position;
            var end = _toEndpoint.Position;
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

            if (_fromEndpoint is null || _toEndpoint is null)
                return _cachedBrush = new SolidColorBrush(Colors.SlateGray);

            var reverseX = _toEndpoint.Position.X < _fromEndpoint.Position.X;
            var reverseY = _toEndpoint.Position.Y < _fromEndpoint.Position.Y;
            var brush = new LinearGradientBrush
            {
                StartPoint = reverseX ? reverseY ? new Point(1, 1) : new Point(1, 0)
                    : reverseY ? new Point(0, 1) : new Point(0, 0),
                EndPoint = reverseX ? reverseY ? new Point(0, 1) : new Point(0, 0)
                    : reverseY ? new Point(1, 1) : new Point(1, 0)
            };

            var fromColor = ResolveColor(_fromEndpoint.Color);
            var toColor = ResolveColor(_toEndpoint.Color);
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
    ///     接続の VM を破棄する際に端点状態の PropertyChanged 購読を解除する。
    ///     解除しないと、破棄済み接続が端点座標の更新を監視し続ける。
    /// </summary>
    public void Dispose()
    {
        if (_fromEndpoint != null)
            _fromEndpoint.PropertyChanged -= _endpointPropertyChangedHandler;
        if (_toEndpoint != null)
            _toEndpoint.PropertyChanged -= _endpointPropertyChangedHandler;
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
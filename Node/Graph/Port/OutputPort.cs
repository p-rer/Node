using System.Diagnostics;
using System.Numerics;
using Node.ValueTypes;
using Vortice.Direct2D1;

namespace Node.Graph.Port;

public class OutputPort : Port
{
    private readonly object _cacheLock = new();
    private readonly HashSet<InputPort> _connection = [];
    private OutputPreviewData? _cachedPreview;
    private object? _cachedValue;
    private bool _isCached;

    // A live ID2D1Effect output cannot safely be wired directly into multiple
    // independent downstream effect graphs. Materialize a command-list boundary
    // once per fan-out output and share that boundary instead.
    private ID2D1CommandList? _sharedImageBuffer;
    private nint _sharedImageBufferDeviceContext;
    private nint _sharedImageBufferSource;
    private ImageWrapper? _sharedImageBufferValue;

    public OutputPort(NodeLogic owner, Type valueType)
        : this(owner, valueType, null)
    {
    }

    public OutputPort(NodeLogic owner, Type valueType, PortContext? portContext)
        : base(owner, valueType, portContext)
    {
    }

    internal bool RequiresSharedImageBuffer =>
        ValueType == typeof(ImageWrapper) && _connection.Count > 1;

    internal void SetContext(PortContext? context)
    {
        PortValueAdapterRegistry.ValidatePort(ValueType, context);
        if (Context == context) return;
        Context = context;
        Invalidate();
    }

    public void SetValue(object? value, EvaluationContext? evaluationContext = null, bool createPreview = true)
    {
        var convertedValue = PortValueAdapterRegistry.ConvertLocalValue(value, ValueType, Context);
        var shouldCreatePreview = createPreview && (evaluationContext?.CreateOutputPreviews ?? true);
        OutputPreviewData? preview = null;
        if (shouldCreatePreview && convertedValue is ImageWrapper)
        {
            var previewStarted = Stopwatch.GetTimestamp();
            Debug.WriteLine(
                $"[OutputPort] Creating image preview; node={Owner.GetType().FullName}; id={Owner.Id}; " +
                $"thread={Environment.CurrentManagedThreadId}.");
            preview = OutputPreviewRenderer.Create(convertedValue, evaluationContext);
            var previewElapsed = Stopwatch.GetElapsedTime(previewStarted);
            if (previewElapsed >= TimeSpan.FromMilliseconds(100))
                Debug.WriteLine(
                    $"[OutputPort] Image preview creation completed in {previewElapsed.TotalMilliseconds:F0} ms; " +
                    $"node={Owner.GetType().FullName}; id={Owner.Id}.");
        }
        else if (shouldCreatePreview)
        {
            preview = OutputPreviewRenderer.Create(convertedValue, evaluationContext);
        }

        lock (_cacheLock)
        {
            ReleaseSharedImageBuffer();
            _cachedValue = convertedValue;
            _cachedPreview = preview;
            _isCached = true;
        }
    }

    /// <summary>
    ///     Returns the last evaluated value without triggering graph evaluation.
    /// </summary>
    internal bool TryGetCachedValue(out object? value)
    {
        lock (_cacheLock)
        {
            value = _cachedValue;
            return _isCached;
        }
    }

    internal bool TryGetCachedPreview(out OutputPreviewData? preview)
    {
        lock (_cacheLock)
        {
            preview = _cachedPreview;
            return preview is not null;
        }
    }

    public async Task<object?> GetValue()
    {
        bool isCached;
        lock (_cacheLock)
        {
            isCached = _isCached;
        }

        if (isCached)
        {
            await Owner.SynchronizeEvaluationAsync(null).ConfigureAwait(false);
            lock (_cacheLock)
            {
                isCached = _isCached;
            }
        }

        if (!isCached)
            await Owner.EvaluateInternal().ConfigureAwait(false);

        lock (_cacheLock)
        {
            return _cachedValue;
        }
    }

    public async Task<object?> GetValue(EvaluationContext? context)
    {
        // Serialize cached reads with in-flight evaluation and device changes. A device
        // change may invalidate the cache while the synchronization gate is acquired.
        bool isCached;
        lock (_cacheLock)
        {
            isCached = _isCached;
        }

        if (isCached)
        {
            await Owner.SynchronizeEvaluationAsync(context).ConfigureAwait(false);
            lock (_cacheLock)
            {
                isCached = _isCached;
            }
        }

        if (!isCached)
            await Owner.EvaluateInternal(context).ConfigureAwait(false);

        return GetValueForContext(context);
    }

    private object? GetValueForContext(EvaluationContext? context)
    {
        lock (_cacheLock)
        {
            if (!RequiresSharedImageBuffer || context is null ||
                _cachedValue is not ImageWrapper { Image: { } image } ||
                image.NativePointer == nint.Zero)
                return _cachedValue;

            var deviceContext = context.Devices.DeviceContext;
            var deviceContextPointer = deviceContext.NativePointer;
            if (deviceContextPointer == nint.Zero)
                throw new InvalidOperationException("The evaluation Direct2D device context is unavailable.");

            if (_sharedImageBuffer == null ||
                _sharedImageBufferDeviceContext != deviceContextPointer ||
                _sharedImageBufferSource != image.NativePointer)
            {
                var copyStarted = Stopwatch.GetTimestamp();
                Debug.WriteLine(
                    $"[OutputPort] Creating shared Direct2D image boundary; " +
                    $"node={Owner.GetType().FullName}; id={Owner.Id}; thread={Environment.CurrentManagedThreadId}.");
                CreateSharedImageBuffer(deviceContext, image, deviceContextPointer);
                var copyElapsed = Stopwatch.GetElapsedTime(copyStarted);
                if (copyElapsed >= TimeSpan.FromMilliseconds(100))
                    Debug.WriteLine(
                        $"[OutputPort] Shared Direct2D image boundary completed in {copyElapsed.TotalMilliseconds:F0} ms; " +
                        $"node={Owner.GetType().FullName}; id={Owner.Id}.");
            }

            return _sharedImageBufferValue ?? _cachedValue;
        }
    }

    private void CreateSharedImageBuffer(
        ID2D1DeviceContext deviceContext,
        ID2D1Image source,
        nint deviceContextPointer)
    {
        ReleaseSharedImageBuffer();

        var commandList = deviceContext.CreateCommandList();
        var previousTransform = deviceContext.Transform;
        try
        {
            using var previousTarget = deviceContext.Target;
            try
            {
                deviceContext.Target = commandList;
                deviceContext.Transform = Matrix3x2.Identity;
                deviceContext.BeginDraw();
                try
                {
                    // The command list is the graph boundary: downstream effects
                    // consume this recorded image instead of sharing the live
                    // upstream effect output directly.
                    deviceContext.DrawImage(source, Vector2.Zero);
                }
                finally
                {
                    deviceContext.EndDraw();
                }
            }
            finally
            {
                deviceContext.Transform = previousTransform;
                deviceContext.Target = previousTarget;
            }

            commandList.Close();
            _sharedImageBuffer = commandList;
            _sharedImageBufferValue = new ImageWrapper { Image = commandList };
            _sharedImageBufferDeviceContext = deviceContextPointer;
            _sharedImageBufferSource = source.NativePointer;
        }
        catch
        {
            commandList.Dispose();
            throw;
        }
    }

    private void ReleaseSharedImageBuffer()
    {
        _sharedImageBufferValue = null;
        _sharedImageBufferDeviceContext = nint.Zero;
        _sharedImageBufferSource = nint.Zero;
        _sharedImageBuffer?.Dispose();
        _sharedImageBuffer = null;
    }

    internal void RegisterConnection(InputPort inputPort)
    {
        _connection.Add(inputPort);
    }

    internal void UnregisterConnection(InputPort inputPort)
    {
        _connection.Remove(inputPort);
        if (!RequiresSharedImageBuffer)
            ReleaseSharedImageBuffer();
    }

    /// <summary>
    ///     キャッシュを無効化し、下流ノードにも無効化を伝播する。
    ///     すでに無効化済みであれば伝播を止める。
    /// </summary>
    internal void Invalidate()
    {
        lock (_cacheLock)
        {
            if (!_isCached) return;
            _isCached = false;
            _cachedValue = null;
            _cachedPreview = null;
            ReleaseSharedImageBuffer();
        }

        foreach (var input in _connection) input.Owner.Invalidate();
    }
}
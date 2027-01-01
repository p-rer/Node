using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Threading;
using Node.Graph.Attributes;
using Node.Graph.Events;
using Node.Graph.Port;
using Node.Utility;

namespace Node.Graph;

public abstract class NodeLogic : IDisposable
{
    private static readonly ConcurrentDictionary<NodeLogic, long> ActiveEvaluations = new();
    private static readonly Thread EvaluationWatchdogThread = StartEvaluationWatchdog();

    private static readonly AsyncLocal<EvaluationTimingScope?> CurrentEvaluationTimingScope = new();

    private readonly Dictionary<string, (InputsContainer container, PropertyChangedEventHandler handler)>
        _dynamicHandlers = new();

    // A node's calculation state and device-bound resources are not reentrant.
    private readonly SemaphoreSlim _evaluationSemaphore = new(1, 1);

    private readonly Dictionary<string, object?> _pendingDynamicValues = new();

    internal readonly Lock DynamicContainerLock = new();

    public readonly Dictionary<string, InputPort> Inputs = new();
    public readonly Dictionary<string, OutputPort> Outputs = new();
    public readonly Dictionary<string, NodeGraph> SubGraphs = new();

    private string _evaluationStage = "idle";
    private int _evaluationThreadId;
    private bool _hasEvaluationDeviceContext;

    private bool _isEvaluated;
    private nint _lastEvaluationDeviceContext;

    protected NodeLogic()
    {
        InitializePorts();
    }

    public Guid Id { get; set; }

    /// <summary>
    ///     このノードを現在管理しているグラフ。NodeGraph.AddNode / UpdateGraph が設定し、RemoveNode が解除する。
    ///     評価中コンテキスト（NodeGraph.Contexts）を参照するノードが、所属するグラフをたどるために使う。
    /// </summary>
    public NodeGraph? OwnerGraph { get; internal set; }

    public bool HasError { get; private set; }
    public Exception? LastError { get; private set; }
    public TimeSpan LastEvaluationDuration { get; private set; }
    public bool HasEvaluationDuration { get; private set; }

    protected EvaluationContext? EvaluationContext { get; private set; }

    /// <summary>
    ///     このノードが保持するDirect2Dリソースを解放します。
    ///     サブクラスはオーバーライドしてD2Dフィールドをnullにし、base.Dispose()を呼ぶこと。
    ///     複数回呼ばれても安全（冪等）に実装すること。
    /// </summary>
    public virtual void Dispose()
    {
        InvalidateForce();
        _lastEvaluationDeviceContext = nint.Zero;
        _hasEvaluationDeviceContext = false;
        GC.SuppressFinalize(this);
    }

    private static Thread StartEvaluationWatchdog()
    {
        var thread = new Thread(() =>
        {
            while (true)
            {
                Thread.Sleep(TimeSpan.FromSeconds(5));
                ReportActiveEvaluations(null);
            }
        })
        {
            IsBackground = true,
            Name = "Node graph evaluation watchdog"
        };
        thread.Start();
        return thread;
    }

    private static void ReportActiveEvaluations(object? state)
    {
        GC.KeepAlive(EvaluationWatchdogThread);
        foreach (var entry in ActiveEvaluations)
        {
            var elapsed = Stopwatch.GetElapsedTime(entry.Value);
            if (elapsed < TimeSpan.FromSeconds(5)) continue;

            ThreadPool.GetAvailableThreads(out var availableWorkers, out var availableIo);
            ThreadPool.GetMaxThreads(out var maxWorkers, out var maxIo);
            Debug.WriteLine(
                $"[NodeLogic] Node evaluation is still running after {elapsed.TotalSeconds:F1}s; " +
                $"node={entry.Key.GetType().FullName}; id={entry.Key.Id}; " +
                $"stage={Volatile.Read(ref entry.Key._evaluationStage)}; thread={Volatile.Read(ref entry.Key._evaluationThreadId)}; " +
                $"threadPoolWorkers={availableWorkers}/{maxWorkers}; threadPoolIo={availableIo}/{maxIo}.");
        }
    }

    protected void SetEvaluationStage(string stage)
    {
        Volatile.Write(ref _evaluationStage, stage);
        Volatile.Write(ref _evaluationThreadId, Environment.CurrentManagedThreadId);
    }

    public event EventHandler? EvaluationStateChanged;

    protected void NotifyEvaluationStateChanged()
    {
        EvaluationStateChanged?.Invoke(this, EventArgs.Empty);
    }

    internal void EnsureEvaluationDeviceContext(EvaluationContext? context)
    {
        if (context is null) return;

        var nativeDeviceContext = context.Devices.DeviceContext.NativePointer;
        if (nativeDeviceContext == nint.Zero)
            throw new InvalidOperationException("The evaluation Direct2D device context is unavailable.");

        if (_hasEvaluationDeviceContext && _lastEvaluationDeviceContext != nativeDeviceContext)
            // NodeLogic instances (and their cached Direct2D Effects/Images) live
            // with the graph, while YMM4 may evaluate that graph with another
            // processor/device context. Release all resources created by the old
            // context before this node is evaluated on the new one.
            Dispose();

        _lastEvaluationDeviceContext = nativeDeviceContext;
        _hasEvaluationDeviceContext = true;
    }

    public event EventHandler? ErrorStateChanged;

    private void InitializePorts()
    {
        var props = GetType().GetProperties();

        foreach (var prop in props)
        {
            if (Attribute.IsDefined(prop, typeof(InputPortAttribute)))
            {
                var attr = (InputPortAttribute)prop.GetCustomAttributes(typeof(InputPortAttribute), true).First();

                if (attr.IsDynamic && typeof(InputsContainer).IsAssignableFrom(prop.PropertyType))
                {
                    if (prop.GetValue(this) is InputsContainer container)
                        SubscribeDynamicContainer(prop.Name, container, container.GetType());
                }
                else if (!attr.IsDynamic)
                {
                    var portContext = prop.GetCustomAttributes(true).OfType<IPortContextAttribute>()
                        .FirstOrDefault()?.CreatePortContext();
                    Inputs.Add(prop.Name, new InputPort(this, prop.PropertyType, portContext));
                }
            }

            if (Attribute.IsDefined(prop, typeof(OutputPortAttribute)))
            {
                var portContext = prop.GetCustomAttributes(true).OfType<IPortContextAttribute>()
                    .FirstOrDefault()?.CreatePortContext();
                Outputs.Add(prop.Name, new OutputPort(this, prop.PropertyType, portContext));
            }

            if (Attribute.IsDefined(prop, typeof(SubGraphAttribute)) && prop.GetValue(this) is NodeGraph subGraph)
                SubGraphs.Add(prop.Name, subGraph);
        }
    }

    private void SubscribeDynamicContainer(string propName, InputsContainer container, Type containerType)
    {
        if (_dynamicHandlers.TryGetValue(propName, out var old))
        {
            old.container.PropertyChanged -= old.handler;
            _dynamicHandlers.Remove(propName);
        }

        foreach (var subProp in containerType.GetProperties().OrderBy(p => p.MetadataToken))
        {
            if (!Attribute.IsDefined(subProp, typeof(InputPortAttribute))) continue;
            var key = $"{propName}.{subProp.Name}";
            if (!Inputs.ContainsKey(key))
            {
                var portContext = subProp.GetCustomAttributes(true).OfType<IPortContextAttribute>()
                    .FirstOrDefault()?.CreatePortContext();
                Inputs[key] = new InputPort(this, subProp.PropertyType, portContext);
            }
        }

        PropertyChangedEventHandler handler = (sender, args) =>
        {
            if (args.PropertyName == null) return;
            var key = $"{propName}.{args.PropertyName}";
            if (!Inputs.TryGetValue(key, out var port)) return;
            var subProp = containerType.GetProperty(args.PropertyName);
            if (subProp == null) return;

            var value = subProp.GetValue(sender);
            if (OwnerGraph is { } graph)
                // A real graph-owned dynamic container is an editor-facing input
                // surface. Route its write through NodeGraph so it shares the same
                // history, graph notification, and dynamic-port refresh path as
                // ordinary PortViewModel edits. Detached shadow/restoration nodes
                // still update their local port directly.
                graph.SetInputValue(Id, key, value);
            else
                port.SetValue(value);
        };

        container.PropertyChanged += handler;
        _dynamicHandlers[propName] = (container, handler);
    }

    public void UpdateSubGraphs()
    {
        var props = GetType().GetProperties();

        foreach (var prop in props)
            if (Attribute.IsDefined(prop, typeof(SubGraphAttribute)) &&
                prop.PropertyType == typeof(NodeGraph))
            {
                if (prop.GetValue(this) is NodeGraph subGraph)
                    SubGraphs[prop.Name] = subGraph;
                else
                    SubGraphs.Remove(prop.Name);
            }
    }

    /// <summary>
    ///     復元後など、VMなしで動的ポートの Inputs を現在のコンテナ状態に同期する。
    /// </summary>
    internal void SyncDynamicInputs()
    {
        foreach (var prop in GetType().GetProperties())
        {
            if (!Attribute.IsDefined(prop, typeof(InputPortAttribute))) continue;
            var attr = (InputPortAttribute)prop.GetCustomAttributes(typeof(InputPortAttribute), true).First();
            if (!attr.IsDynamic || !typeof(InputsContainer).IsAssignableFrom(prop.PropertyType)) continue;
            if (prop.GetValue(this) is not InputsContainer container) continue;
            SwapDynamicContainer(prop.Name, container);
        }
    }

    public async Task EvaluateInternal(EvaluationContext? context = null)
    {
        await _evaluationSemaphore.WaitAsync().ConfigureAwait(false);
        try
        {
            await EvaluateExclusiveAsync(context).ConfigureAwait(false);
        }
        finally
        {
            _evaluationSemaphore.Release();
        }
    }

    /// <summary>
    ///     Serializes device-context checks with node evaluation, including reads of already-cached outputs.
    /// </summary>
    internal async Task SynchronizeEvaluationAsync(EvaluationContext? context)
    {
        await _evaluationSemaphore.WaitAsync().ConfigureAwait(false);
        try
        {
            EnsureEvaluationDeviceContext(context);
        }
        finally
        {
            _evaluationSemaphore.Release();
        }
    }

    private async Task EvaluateExclusiveAsync(EvaluationContext? context)
    {
        var started = Stopwatch.GetTimestamp();
        ActiveEvaluations[this] = started;
        SetEvaluationStage("waiting for node evaluation setup");
        try
        {
            await EvaluateExclusiveCoreAsync(context).ConfigureAwait(false);
        }
        finally
        {
            ActiveEvaluations.TryRemove(this, out _);
            SetEvaluationStage("idle");
        }
    }

    private async Task EvaluateExclusiveCoreAsync(EvaluationContext? context)
    {
        SetEvaluationStage("checking device context");
        EnsureEvaluationDeviceContext(context);
        if (_isEvaluated) return;

        // 上流ノードの評価中は、このノードの計測を一時停止する。
        // AsyncLocal により非同期継続へ評価スコープを引き継ぎ、並列に評価される
        // 複数の上流ノードについても、すべての評価が完了するまで親側を停止状態に保つ。
        var parentTimingScope = CurrentEvaluationTimingScope.Value;
        var pausesParent = parentTimingScope?.BelongsTo(OwnerGraph) == true;
        if (pausesParent)
            parentTimingScope!.PauseForChild();
        var timingScope = new EvaluationTimingScope(OwnerGraph);
        CurrentEvaluationTimingScope.Value = timingScope;

        EvaluationContext = context;
        var success = false;
        try
        {
            // NodeLogic.Calculate is graph computation, not UI work. Do not let it
            // capture a WPF Dispatcher: synchronous legacy input getters may wait for
            // an upstream async node whose continuation would otherwise need that
            // blocked Dispatcher. Preserve any non-WPF host synchronization context.
            SetEvaluationStage("starting Calculate");
            Task calculation;
            var previousSynchronizationContext = SynchronizationContext.Current;
            var suppressDispatcherContext = previousSynchronizationContext is DispatcherSynchronizationContext;
            try
            {
                if (suppressDispatcherContext)
                    SynchronizationContext.SetSynchronizationContext(null);
                calculation = Calculate();
            }
            finally
            {
                if (suppressDispatcherContext)
                    SynchronizationContext.SetSynchronizationContext(previousSynchronizationContext);
            }

            await calculation.ConfigureAwait(false);
            SetEvaluationStage("finalizing Calculate");
            success = true;
            SetError(null);
        }
        catch (NullReferenceException ex)
        {
            // context が null の場合の NullReferenceException は、
            // フル評価コンテキストなしでの評価（プレビュー等）における想定内の未準備状態として、
            // 元の実装通り握りつぶす。エラー表示の対象にもしない。
            if (context != null)
            {
                SetError(ex);
                throw;
            }
        }
        catch (Exception ex)
        {
            SetError(ex);
            throw;
        }
        finally
        {
            LastEvaluationDuration = timingScope.Stop();
            HasEvaluationDuration = true;
            if (LastEvaluationDuration >= TimeSpan.FromMilliseconds(250))
                Debug.WriteLine(
                    $"[NodeLogic] Node calculation completed in {LastEvaluationDuration.TotalMilliseconds:F0} ms; " +
                    $"node={GetType().FullName}; id={Id}; thread={Environment.CurrentManagedThreadId}.");
            EvaluationContext = null;
            if (success) _isEvaluated = true;

            CurrentEvaluationTimingScope.Value = parentTimingScope;
            if (pausesParent)
                parentTimingScope!.ResumeAfterChild();
            EvaluationStateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void SetError(Exception? ex)
    {
        var hadError = HasError;
        HasError = ex != null;
        LastError = ex;
        if (hadError != HasError)
            ErrorStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Invalidate()
    {
        if (!_isEvaluated) return;
        _isEvaluated = false;
        foreach (var output in Outputs.Values) output.Invalidate();
        EvaluationStateChanged?.Invoke(this, EventArgs.Empty);
    }

    protected void InvalidateForce()
    {
        _isEvaluated = false;
        foreach (var output in Outputs.Values) output.Invalidate();
        EvaluationStateChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    ///     評価済みかどうかによらず、このノードの出力キャッシュと下流のキャッシュを無効化する。
    ///     評価中コンテキストのスコープ内で、同じグラフの上流ノードを要素ごとに再評価するために使う。
    /// </summary>
    internal void ForceInvalidate()
    {
        InvalidateForce();
    }

    protected async Task<T?> GetInputAsync<T>([CallerMemberName] string name = null!)
    {
        SetEvaluationStage("waiting for input");
        object? value;
        try
        {
            value = await Inputs[name].GetValue(EvaluationContext).ConfigureAwait(false);
        }
        finally
        {
            SetEvaluationStage("calculating");
        }

        if (value is null) return default;
        if (value is T typed) return typed;
        try
        {
            if (typeof(T).IsEnum)
                return (T)Enum.ToObject(typeof(T), Convert.ToInt64(value));
            return (T?)Convert.ChangeType(value, typeof(T));
        }
        catch
        {
            return default;
        }
    }

    protected T? GetInput<T>([CallerMemberName] string name = null!)
    {
        SetEvaluationStage("synchronously waiting for input");
        object? value;
        try
        {
            value = Inputs[name].GetValue(EvaluationContext).GetAwaiter().GetResult();
        }
        finally
        {
            SetEvaluationStage("calculating");
        }

        if (value is null) return default;
        if (value is T typed) return typed;
        try
        {
            if (typeof(T).IsEnum)
                return (T)Enum.ToObject(typeof(T), Convert.ToInt64(value));
            return (T?)Convert.ChangeType(value, typeof(T));
        }
        catch
        {
            return default;
        }
    }

    protected void SetInput<T>(T value, [CallerMemberName] string name = null!)
    {
        Inputs[name].SetValue(value);
    }

    protected internal void SetDynamicContainer(InputsContainer newContainer, [CallerMemberName] string name = null!)
    {
        if (Application.Current.Dispatcher.CheckAccess())
            NeedToReinitializeInputPorts?.Invoke(this, new NeedToReinitializeInputPortsEvent(name, newContainer));
        else
            Application.Current.Dispatcher.BeginInvoke(() =>
                NeedToReinitializeInputPorts?.Invoke(this, new NeedToReinitializeInputPortsEvent(name, newContainer)));
    }

    internal void SwapDynamicContainer(string name, InputsContainer newContainer)
    {
        lock (DynamicContainerLock)
        {
            var prefix = name + ".";
            foreach (var key in Inputs.Keys.Where(k => k.StartsWith(prefix)).ToList())
                Inputs.Remove(key);
            SubscribeDynamicContainer(name, newContainer, newContainer.GetType());
            ApplyPendingDynamicValues(prefix);
        }
    }

    internal void QueuePendingDynamicValue(string key, object? rawValue)
    {
        _pendingDynamicValues[key] = rawValue;
    }

    private void ApplyPendingDynamicValues(string prefix)
    {
        foreach (var key in _pendingDynamicValues.Keys.Where(k => k.StartsWith(prefix)).ToList())
        {
            if (!Inputs.TryGetValue(key, out var port))
                continue;

            try
            {
                var converted = PropertyValueTypeConverter.ConvertRestoredValue(port.ValueType,
                    _pendingDynamicValues[key]);
                port.SetValue(converted);
            }
            catch
            {
                // ignore
            }
            finally
            {
                _pendingDynamicValues.Remove(key);
            }
        }
    }

    public event EventHandler<NeedToReinitializeInputPortsEvent>? NeedToReinitializeInputPorts;

    protected void RequestInputPortReinitialization(string propName, InputsContainer newContainer)
    {
        NeedToReinitializeInputPorts?.Invoke(this,
            new NeedToReinitializeInputPortsEvent(propName, newContainer));
    }


    protected void SetOutput(object? value, [CallerMemberName] string name = null!)
    {
        SetEvaluationStage("publishing output");
        Outputs[name].SetValue(value, EvaluationContext);
    }

    /// <summary>
    ///     Sets an output without synchronously materializing its optional UI preview.
    ///     Use for deferred GPU images whose preview readback would force execution.
    /// </summary>
    protected void SetOutputWithoutPreview(object? value, [CallerMemberName] string name = null!)
    {
        SetEvaluationStage("publishing output without preview");
        Outputs[name].SetValue(value, EvaluationContext, false);
    }

    protected async Task<T?> GetOutputAsync<T>([CallerMemberName] string name = null!)
    {
        SetEvaluationStage("waiting for output");
        object? value;
        try
        {
            value = await Outputs[name].GetValue().ConfigureAwait(false);
        }
        finally
        {
            SetEvaluationStage("calculating");
        }

        if (value is null) return default;
        if (value is T typed) return typed;
        try
        {
            return (T?)Convert.ChangeType(value, typeof(T));
        }
        catch
        {
            return default;
        }
    }

    protected T? GetOutput<T>([CallerMemberName] string name = null!)
    {
        SetEvaluationStage("synchronously waiting for output");
        object? value;
        try
        {
            value = Outputs[name].GetValue().GetAwaiter().GetResult();
        }
        finally
        {
            SetEvaluationStage("calculating");
        }

        if (value is null) return default;
        if (value is T typed) return typed;
        try
        {
            return (T?)Convert.ChangeType(value, typeof(T));
        }
        catch
        {
            return default;
        }
    }

    protected internal virtual void OnInputValueChanged(string portName, object? value)
    {
    }

    protected abstract Task Calculate();

    /// <summary>
    ///     子ノードの評価区間を除外し、現在のノード自身が処理している時間だけを計測する。
    ///     複数の子ノードが並列評価される場合は、すべての子ノードが終了するまで計測を停止する。
    /// </summary>
    private sealed class EvaluationTimingScope(NodeGraph? ownerGraph)
    {
        private readonly NodeGraph? _ownerGraph = ownerGraph;
        private readonly object _sync = new();
        private int _activeChildren;
        private long _elapsedTimestampTicks;
        private bool _isRunning = true;
        private bool _isStopped;
        private long _segmentStartTimestamp = Stopwatch.GetTimestamp();

        public bool BelongsTo(NodeGraph? ownerGraph)
        {
            return ownerGraph is not null && ReferenceEquals(_ownerGraph, ownerGraph);
        }

        public void PauseForChild()
        {
            lock (_sync)
            {
                if (_isStopped) return;
                if (_activeChildren++ == 0 && _isRunning)
                {
                    _elapsedTimestampTicks += Stopwatch.GetTimestamp() - _segmentStartTimestamp;
                    _isRunning = false;
                }
            }
        }

        public void ResumeAfterChild()
        {
            lock (_sync)
            {
                if (_isStopped || _activeChildren == 0) return;
                _activeChildren--;
                if (_activeChildren == 0)
                {
                    _segmentStartTimestamp = Stopwatch.GetTimestamp();
                    _isRunning = true;
                }
            }
        }

        public TimeSpan Stop()
        {
            lock (_sync)
            {
                if (!_isStopped)
                {
                    if (_isRunning)
                        _elapsedTimestampTicks += Stopwatch.GetTimestamp() - _segmentStartTimestamp;
                    _isRunning = false;
                    _isStopped = true;
                }

                return Stopwatch.GetElapsedTime(0, _elapsedTimestampTicks);
            }
        }
    }
}
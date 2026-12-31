namespace Node.Graph.Port;

/// <summary>
///     Handles compatibility and value conversion for a family of port value types.
///     Implementations own all type-specific interpretation of their contexts.
/// </summary>
public interface IPortValueAdapter
{
    void ValidatePort(Type valueType, PortContext context);

    PortCompatibility Evaluate(Type sourceType, Type targetType, PortContext? sourceContext,
        PortContext? targetContext);

    object? ConvertConnectedValue(object? value, Type sourceType, PortContext? sourceContext,
        Type targetType, PortContext? targetContext);

    object? ConvertLocalValue(object? value, Type targetType, PortContext? targetContext);
}

/// <summary>
///     Associates a value type with the adapter responsible for its specialized port semantics.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
public sealed class PortValueAdapterAttribute(Type adapterType) : Attribute
{
    public Type AdapterType { get; } = adapterType;
}

/// <summary>
///     Resolves specialized port behavior from value-type declarations.
///     The graph layer never names or branches on individual value types.
/// </summary>
public static class PortValueAdapterRegistry
{
    private static readonly Dictionary<Type, IPortValueAdapter> Adapters = new();
    private static readonly Dictionary<Type, IPortValueAdapter> ValueAdapters = new();
    private static readonly Dictionary<Type, Type?> AdapterTypes = new();
    private static readonly Dictionary<string, IPortValueAdapter> ContextAdapters = new(StringComparer.Ordinal);

    public static void RegisterValueType(Type valueType, IPortValueAdapter adapter)
    {
        ArgumentNullException.ThrowIfNull(valueType);
        ArgumentNullException.ThrowIfNull(adapter);
        lock (ValueAdapters)
        {
            ValueAdapters[valueType] = adapter;
        }
    }

    public static void RegisterContextProvider(string provider, IPortValueAdapter adapter)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);
        ArgumentNullException.ThrowIfNull(adapter);
        lock (ContextAdapters)
        {
            ContextAdapters[provider] = adapter;
        }
    }

    private static IPortValueAdapter? Resolve(
        Type sourceType, Type targetType, PortContext? sourceContext = null, PortContext? targetContext = null)
    {
        if (sourceContext is not null)
            lock (ContextAdapters)
            {
                if (ContextAdapters.TryGetValue(sourceContext.Provider, out var sourceAdapter))
                    return sourceAdapter;
            }

        if (targetContext is not null)
            lock (ContextAdapters)
            {
                if (ContextAdapters.TryGetValue(targetContext.Provider, out var targetAdapter))
                    return targetAdapter;
            }

        IPortValueAdapter? sourceValueAdapter;
        IPortValueAdapter? targetValueAdapter;
        lock (ValueAdapters)
        {
            ValueAdapters.TryGetValue(sourceType, out sourceValueAdapter);
            ValueAdapters.TryGetValue(targetType, out targetValueAdapter);
        }

        var sourceAdapterType = sourceValueAdapter?.GetType() ?? GetAdapterType(sourceType);
        var targetAdapterType = targetValueAdapter?.GetType() ?? GetAdapterType(targetType);
        if (sourceAdapterType is not null && targetAdapterType is not null &&
            sourceAdapterType != targetAdapterType)
            throw new InvalidOperationException("Port types require different value adapters.");

        if (sourceValueAdapter is not null) return sourceValueAdapter;
        if (targetValueAdapter is not null) return targetValueAdapter;

        var adapterType = sourceAdapterType ?? targetAdapterType;
        if (adapterType is null) return null;

        lock (Adapters)
        {
            if (Adapters.TryGetValue(adapterType, out var cached))
                return cached;

            if (!typeof(IPortValueAdapter).IsAssignableFrom(adapterType))
                throw new InvalidOperationException($"{adapterType} must implement {nameof(IPortValueAdapter)}.");

            var adapter = (IPortValueAdapter?)Activator.CreateInstance(adapterType)
                          ?? throw new InvalidOperationException($"Could not create port adapter {adapterType}.");
            Adapters.Add(adapterType, adapter);
            return adapter;
        }
    }

    private static Type? GetAdapterType(Type valueType)
    {
        lock (AdapterTypes)
        {
            if (AdapterTypes.TryGetValue(valueType, out var cached))
                return cached;

            var attribute = valueType.GetCustomAttributes(typeof(PortValueAdapterAttribute), false)
                .OfType<PortValueAdapterAttribute>().FirstOrDefault();
            var adapterType = attribute?.AdapterType;
            AdapterTypes.Add(valueType, adapterType);
            return adapterType;
        }
    }

    public static void ValidatePort(Type valueType, PortContext? context)
    {
        if (context is null) return;
        var adapter = Resolve(valueType, valueType, null, context);
        if (adapter is null)
            throw new InvalidOperationException(
                $"No value adapter is registered for port context provider '{context.Provider}'.");
        adapter.ValidatePort(valueType, context);
    }

    public static PortCompatibility? Evaluate(
        Type sourceType, Type targetType, PortContext? sourceContext, PortContext? targetContext)
    {
        // An object input is a raw-value sink. It deliberately bypasses specialized
        // adapters because no conversion or context-specific interpretation is requested.
        if (targetType == typeof(object) && targetContext is null)
            return PortCompatibility.Compatible;

        if (sourceContext is not null && targetContext is not null &&
            !string.Equals(sourceContext.Provider, targetContext.Provider, StringComparison.Ordinal))
            return PortCompatibility.Incompatible;

        var adapter = Resolve(sourceType, targetType, sourceContext, targetContext);
        if (adapter is null)
            return sourceContext is null && targetContext is null
                ? null
                : PortCompatibility.Incompatible;
        return adapter.Evaluate(sourceType, targetType, sourceContext, targetContext);
    }

    public static object? ConvertConnectedValue(
        object? value, Type sourceType, PortContext? sourceContext, Type targetType, PortContext? targetContext)
    {
        if (targetType == typeof(object) && targetContext is null)
            return value;

        if (sourceContext is not null && targetContext is not null &&
            !string.Equals(sourceContext.Provider, targetContext.Provider, StringComparison.Ordinal))
            throw new InvalidOperationException("Port contexts from different providers cannot be converted.");

        var adapter = Resolve(sourceType, targetType, sourceContext, targetContext);
        if (adapter is null)
        {
            if (sourceContext is not null || targetContext is not null)
                throw new InvalidOperationException("A port context was supplied without a registered value adapter.");
            return value;
        }

        return adapter.ConvertConnectedValue(value, sourceType, sourceContext, targetType, targetContext);
    }

    public static object? ConvertLocalValue(object? value, Type targetType, PortContext? targetContext)
    {
        if (value is null) return null;
        var adapter = Resolve(value.GetType(), targetType, null, targetContext);
        if (adapter is null)
        {
            if (targetContext is not null)
                throw new InvalidOperationException("A port context was supplied without a registered value adapter.");
            return value;
        }

        return adapter.ConvertLocalValue(value, targetType, targetContext);
    }
}
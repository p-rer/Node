namespace Node.Graph.Port;

/// <summary>
/// Handles compatibility and value conversion for a family of port value types.
/// Implementations own all type-specific interpretation of their contexts.
/// </summary>
public interface IPortValueAdapter
{
    void ValidatePort(Type valueType, PortContext context);
    PortCompatibility Evaluate(Type sourceType, Type targetType, PortContext? sourceContext, PortContext? targetContext);
    object? ConvertConnectedValue(object? value, Type sourceType, PortContext? sourceContext,
        Type targetType, PortContext? targetContext);
    object? ConvertLocalValue(object? value, Type targetType, PortContext? targetContext);
}

/// <summary>
/// Associates a value type with the adapter responsible for its specialized port semantics.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
public sealed class PortValueAdapterAttribute(Type adapterType) : Attribute
{
    public Type AdapterType { get; } = adapterType;
}

/// <summary>
/// Resolves specialized port behavior from value-type declarations.
/// The graph layer never names or branches on individual value types.
/// </summary>
public static class PortValueAdapterRegistry
{
    private static readonly Dictionary<Type, IPortValueAdapter> Adapters = new();
    private static readonly Dictionary<string, IPortValueAdapter> ContextAdapters = new(StringComparer.Ordinal);

    public static void RegisterContextProvider(string provider, IPortValueAdapter adapter)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);
        ArgumentNullException.ThrowIfNull(adapter);
        lock (ContextAdapters)
            ContextAdapters[provider] = adapter;
    }

    private static IPortValueAdapter? Resolve(
        Type sourceType, Type targetType, PortContext? sourceContext = null, PortContext? targetContext = null)
    {
        foreach (var context in new[] { sourceContext, targetContext })
        {
            if (context is null) continue;
            lock (ContextAdapters)
                if (ContextAdapters.TryGetValue(context.Provider, out var contextAdapter))
                    return contextAdapter;
        }

        foreach (var type in new[] { sourceType, targetType })
        {
            var attribute = type.GetCustomAttributes(typeof(PortValueAdapterAttribute), false)
                .OfType<PortValueAdapterAttribute>().FirstOrDefault();
            if (attribute is null) continue;

            lock (Adapters)
            {
                if (Adapters.TryGetValue(attribute.AdapterType, out var cached))
                    return cached;

                if (!typeof(IPortValueAdapter).IsAssignableFrom(attribute.AdapterType))
                    throw new InvalidOperationException($"{attribute.AdapterType} must implement {nameof(IPortValueAdapter)}.");

                var adapter = (IPortValueAdapter?)Activator.CreateInstance(attribute.AdapterType)
                    ?? throw new InvalidOperationException($"Could not create port adapter {attribute.AdapterType}.");
                Adapters.Add(attribute.AdapterType, adapter);
                return adapter;
            }
        }

        return null;
    }

    public static void ValidatePort(Type valueType, PortContext? context)
    {
        if (context is null) return;
        var adapter = Resolve(valueType, valueType, null, context);
        if (adapter is null)
            throw new InvalidOperationException($"No value adapter is registered for port context provider '{context.Provider}'.");
        adapter.ValidatePort(valueType, context);
    }

    public static PortCompatibility? Evaluate(
        Type sourceType, Type targetType, PortContext? sourceContext, PortContext? targetContext)
    {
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

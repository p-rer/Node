using System.Numerics;
using System.Runtime.CompilerServices;
using Newtonsoft.Json;
using Node.Graph.Port;

namespace Node.ValueTypes;

/// <summary>
///     Port adapter for VectorValue and the legacy System.Numerics vector types.
/// </summary>
public sealed class VectorValuePortAdapter : IPortValueAdapter
{
    private const string Provider = "vector";
    private static readonly VectorValuePortAdapter Shared = new();
    private static readonly ConditionalWeakTable<PortContext, VectorContext> ContextCache = new();

    static VectorValuePortAdapter()
    {
        PortValueAdapterRegistry.RegisterValueType(typeof(Vector2), Shared);
        PortValueAdapterRegistry.RegisterValueType(typeof(Vector3), Shared);
        PortValueAdapterRegistry.RegisterContextProvider(Provider, Shared);
    }

    public void ValidatePort(Type valueType, PortContext context)
    {
        var vectorContext = Decode(context)
                            ?? throw new InvalidOperationException("A vector port context is required.");

        if (!VectorValueConversion.IsVectorType(valueType))
            throw new ArgumentException("A vector context can only be assigned to a vector port.", nameof(valueType));

        var fixedCount = valueType == typeof(Vector2) ? 2 :
            valueType == typeof(Vector3) ? 3 : (int?)null;
        if (fixedCount.HasValue && vectorContext.ComponentCount.HasValue &&
            vectorContext.ComponentCount != fixedCount)
            throw new ArgumentException("The vector context component count does not match the port type.",
                nameof(context));
    }

    public PortCompatibility Evaluate(
        Type sourceType, Type targetType, PortContext? sourceContext, PortContext? targetContext)
    {
        return VectorValueConversion.Evaluate(sourceType, targetType,
            Decode(sourceContext), Decode(targetContext));
    }

    public object? ConvertConnectedValue(
        object? value, Type sourceType, PortContext? sourceContext, Type targetType, PortContext? targetContext)
    {
        return VectorValueConversion.ConvertConnectedValue(value, sourceType,
            Decode(sourceContext), targetType, Decode(targetContext));
    }

    public object? ConvertLocalValue(object? value, Type targetType, PortContext? targetContext)
    {
        return VectorValueConversion.ConvertLocalValue(value, targetType, Decode(targetContext));
    }

    public static PortContext Encode(VectorContext context)
    {
        return new PortContext(Provider, JsonConvert.SerializeObject(context));
    }

    private static VectorContext? Decode(PortContext? context)
    {
        if (context is null) return null;
        if (!string.Equals(context.Provider, Provider, StringComparison.Ordinal))
            throw new InvalidOperationException($"Unsupported port context provider: {context.Provider}.");
        return ContextCache.GetValue(context, static value =>
            JsonConvert.DeserializeObject<VectorContext>(value.Payload)
            ?? throw new InvalidOperationException("The vector port context payload is invalid."));
    }
}
using System.Runtime.CompilerServices;
using Newtonsoft.Json;
using Node.Graph.Port;

namespace Node.ValueTypes;

/// <summary>
/// Port adapter for VectorValue and the legacy System.Numerics vector types.
/// </summary>
public sealed class VectorValuePortAdapter : IPortValueAdapter
{
    private const string Provider = "vector";

    [ModuleInitializer]
    internal static void RegisterContextProvider()
    {
        PortValueAdapterRegistry.RegisterContextProvider(Provider, new VectorValuePortAdapter());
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
        return JsonConvert.DeserializeObject<VectorContext>(context.Payload)
            ?? throw new InvalidOperationException("The vector port context payload is invalid.");
    }
}

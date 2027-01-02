using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Node.Editor.ViewModel;

/// <summary>
///     Reuses immutable reflection lookup results across instances of the same node type.
///     Attribute instances and node-specific property owners are deliberately not cached.
/// </summary>
internal static class NodePropertyCache
{
    private sealed record PropertyLookup(PropertyInfo? Property);

    private static readonly ConditionalWeakTable<Type, ConcurrentDictionary<string, PropertyLookup>> Cache = new();

    public static PropertyInfo? GetProperty(Type ownerType, string propertyName)
    {
        var properties = Cache.GetValue(
            ownerType,
            static _ => new ConcurrentDictionary<string, PropertyLookup>(StringComparer.Ordinal));

        return properties.GetOrAdd(
            propertyName,
            name => new PropertyLookup(ownerType.GetProperty(name))).Property;
    }
}

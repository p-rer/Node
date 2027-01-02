using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using Node.Graph.Attributes;

namespace Node.Editor.ViewModel;

/// <summary>
///     Reuses reflection lookup results across instances of the same node type.
///     Only the immutable NodeAttribute is cached; property attributes and node-specific owners remain per instance.
/// </summary>
internal static class NodePropertyCache
{
    private sealed record PropertyLookup(PropertyInfo? Property);
    private sealed record NodeAttributeLookup(NodeAttribute? Attribute);

    private static readonly ConditionalWeakTable<Type, ConcurrentDictionary<string, PropertyLookup>> Cache = new();
    private static readonly ConditionalWeakTable<Type, NodeAttributeLookup> NodeAttributes = new();

    public static PropertyInfo? GetProperty(Type ownerType, string propertyName)
    {
        var properties = Cache.GetValue(
            ownerType,
            static _ => new ConcurrentDictionary<string, PropertyLookup>(StringComparer.Ordinal));

        return properties.GetOrAdd(
            propertyName,
            name => new PropertyLookup(ownerType.GetProperty(name))).Property;
    }

    public static NodeAttribute? GetNodeAttribute(Type nodeType)
    {
        return NodeAttributes.GetValue(
            nodeType,
            static type => new NodeAttributeLookup(type.GetCustomAttribute<NodeAttribute>())).Attribute;
    }
}

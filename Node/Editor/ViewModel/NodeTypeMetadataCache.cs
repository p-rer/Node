using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using Node.Editor.Attributes;
using Node.Graph.Attributes;
using YukkuriMovieMaker.Commons;

namespace Node.Editor.ViewModel;

internal sealed record NodePropertyMetadata(
    PropertyInfo? Property,
    LegacyInputPortAttribute? LegacyInput,
    InputPortAttribute? InputPort,
    OutputPortAttribute? OutputPort,
    PortColorSettingAttribute? PortColor,
    PropertyControlBaseAttribute? Control,
    PropertyEditorAttribute2? Editor);

/// <summary>
/// Caches immutable type/property reflection metadata shared by every instance of the same node type.
/// Instance-specific dynamic port definitions, values, and editor view models are intentionally excluded.
/// ConditionalWeakTable allows dynamically loaded node assemblies to be collected when unloaded.
/// </summary>
internal static class NodeTypeMetadataCache
{
    public static NodePropertyMetadata MissingProperty { get; } =
        new(null, null, null, null, null, null, null);

    private static readonly ConditionalWeakTable<Type, NodeAttribute> NodeAttributes = new();
    private static readonly ConditionalWeakTable<Type, ConcurrentDictionary<string, NodePropertyMetadata>>
        Properties = new();

    public static NodeAttribute GetNodeAttribute(Type nodeType)
    {
        return NodeAttributes.GetValue(
            nodeType,
            static type => type.GetCustomAttribute<NodeAttribute>()
                           ?? throw new InvalidOperationException(
                               $"Node type '{type.FullName}' does not declare NodeAttribute."));
    }

    public static NodePropertyMetadata GetProperty(Type ownerType, string propertyName)
    {
        var cache = Properties.GetValue(
            ownerType,
            static _ => new ConcurrentDictionary<string, NodePropertyMetadata>(StringComparer.Ordinal));
        return cache.GetOrAdd(propertyName, name => CreatePropertyMetadata(ownerType, name));
    }

    private static NodePropertyMetadata CreatePropertyMetadata(Type ownerType, string propertyName)
    {
        var property = ownerType.GetProperty(propertyName);
        if (property is null)
            return new NodePropertyMetadata(null, null, null, null, null, null, null);

        return new NodePropertyMetadata(
            property,
            property.GetCustomAttribute<LegacyInputPortAttribute>(),
            property.GetCustomAttribute<InputPortAttribute>(),
            property.GetCustomAttribute<OutputPortAttribute>(),
            property.GetCustomAttribute<PortColorSettingAttribute>(),
            property.GetCustomAttribute<PropertyControlBaseAttribute>(),
            ResolveEditorAttribute(property));
    }

    private static PropertyEditorAttribute2? ResolveEditorAttribute(PropertyInfo property)
    {
        var portDefsField = property.DeclaringType?.GetField(
            "_portDefs", BindingFlags.NonPublic | BindingFlags.Static);
        if (portDefsField?.GetValue(null) is Nodes.Effect.DynamicLoaded.PortDefinition[] portDefinitions)
        {
            var match = portDefinitions.FirstOrDefault(definition => definition.PropName == property.Name);
            if (match?.EditorAttributeInstance != null)
                return match.EditorAttributeInstance;
        }

        return property.GetCustomAttribute<PropertyEditorAttribute2>();
    }
}

using Node.Graph.Port;

namespace Node.Graph.Attributes;

/// <summary>
///     Creates opaque port metadata without requiring NodeLogic to know its concrete representation.
/// </summary>
public interface IPortContextAttribute
{
    PortContext CreatePortContext();
}
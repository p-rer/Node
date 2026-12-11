namespace Node.Graph.Port;

/// <summary>
/// Opaque, serializable metadata supplied by a port value adapter.
/// The graph infrastructure stores and forwards it without interpreting its payload.
/// </summary>
public sealed record PortContext(string Provider, string Payload);

namespace Node.Graph.Port;

/// <summary>
///     Opaque, serializable metadata supplied by a port value adapter.
///     The graph infrastructure stores and forwards it without interpreting its payload.
/// </summary>
public sealed record PortContext
{
    public PortContext(string provider, string payload)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);
        ArgumentNullException.ThrowIfNull(payload);
        Provider = provider;
        Payload = payload;
    }

    public string Provider { get; init; }
    public string Payload { get; init; }
}
namespace Node.Coordinator;

/// <summary>
///     Raised when two snapshots claim the same revision but contain different data.
///     Choosing a winner in this situation would silently discard a graph edit.
/// </summary>
public sealed class SharedGraphConflictException : InvalidOperationException
{
    public SharedGraphConflictException(Guid sharedGraphId, long revision)
        : base($"Shared graph {sharedGraphId} has conflicting payloads at revision {revision}.")
    {
        SharedGraphId = sharedGraphId;
        Revision = revision;
    }

    public Guid SharedGraphId { get; }

    public long Revision { get; }
}
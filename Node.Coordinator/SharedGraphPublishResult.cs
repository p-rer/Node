namespace Node.Coordinator;

/// <summary>
///     Result of attempting to publish a graph payload against an observed revision.
/// </summary>
public enum SharedGraphPublishResult
{
    Applied,
    Unchanged,
    Conflict,
    Disposed
}
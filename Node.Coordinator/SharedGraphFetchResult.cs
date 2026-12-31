namespace Node.Coordinator;

/// <summary>
///     Metadata returned by a lightweight fetch. It deliberately contains no
///     payload, so callers can check a cached graph without copying or decoding it.
/// </summary>
public readonly record struct SharedGraphFetchResult(
    bool Exists,
    long Revision,
    string? ContentHash,
    bool HasChanged)
{
    public static SharedGraphFetchResult Missing => new(false, -1, null, false);
}
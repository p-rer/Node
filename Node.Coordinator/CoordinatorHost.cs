namespace Node.Coordinator;

/// <summary>
/// Process-wide lifetime boundary for coordinator services.
/// Shared-graph registration and synchronization are intentionally added in a
/// later stage; this bootstrap currently has no dependency on Node or project APIs.
/// </summary>
public sealed class CoordinatorHost
{
    private static readonly Lazy<CoordinatorHost> InstanceHolder =
        new(() => new CoordinatorHost(), LazyThreadSafetyMode.ExecutionAndPublication);

    private CoordinatorHost()
    {
    }

    /// <summary>
    /// Gets the single coordinator host for the current YMM4 process.
    /// </summary>
    public static CoordinatorHost Current => InstanceHolder.Value;
}

namespace Node.Coordinator;

/// <summary>
///     Process-wide lifetime boundary for coordinator services.
///     The coordinator is independent of Node's editor and effect assemblies.
/// </summary>
public sealed class CoordinatorHost
{
    private static readonly Lazy<CoordinatorHost> InstanceHolder =
        new(() => new CoordinatorHost(), LazyThreadSafetyMode.ExecutionAndPublication);

    private CoordinatorHost()
    {
        SharedGraphs = new SharedGraphCoordinator();
    }

    public static CoordinatorHost Current => InstanceHolder.Value;

    public SharedGraphCoordinator SharedGraphs { get; }
}
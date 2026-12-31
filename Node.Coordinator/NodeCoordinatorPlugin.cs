using YukkuriMovieMaker.Plugin;

namespace Node.Coordinator;

/// <summary>
///     YMM4 loads this marker plugin independently from the Node effect plugin.
///     Keeping this entry point in its own assembly allows the coordinator to remain
///     alive even when no Node editor window is open.
/// </summary>
public sealed class NodeCoordinatorPlugin : IPlugin
{
    public NodeCoordinatorPlugin()
    {
        // Establish the process-wide coordinator lifetime. No Node effect or
        // editor dependency is introduced at this stage.
        _ = CoordinatorHost.Current;
    }

    public string Name => "Node Coordinator";

    public PluginDetailsAttribute? Details => null;
}
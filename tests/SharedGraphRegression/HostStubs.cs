// Only external host boundaries are substituted here. Production graph
// library, project-session coordination, and tab lifecycle code are linked
// directly by SharedGraphRegression.csproj.
using Node.Graph.Snapshot;

namespace System.Windows
{
    public sealed class Window { }
    public sealed class Application
    {
        public static Application? Current { get; set; } = new();
        public Dispatcher Dispatcher { get; } = new();
    }

    public sealed class Dispatcher
    {
        public bool CheckAccess() => true;
        public void Invoke(Action action) => action();
        public T Invoke<T>(Func<T> action) => action();
        public void BeginInvoke(Action action) => action();
    }
}

namespace YukkuriMovieMaker.Commons
{
    public interface IEditorInfo { }
}

namespace YukkuriMovieMaker.Json
{
    public static class Json
    {
        private static readonly Newtonsoft.Json.JsonSerializerSettings Settings = new()
        {
            TypeNameHandling = Newtonsoft.Json.TypeNameHandling.Auto
        };

        public static string GetJsonText(object value) =>
            Newtonsoft.Json.JsonConvert.SerializeObject(value, Settings);

        public static T? LoadFromText<T>(string json) =>
            Newtonsoft.Json.JsonConvert.DeserializeObject<T>(json, Settings);
    }
}

namespace YukkuriMovieMaker.Plugin
{
    public interface IToolViewModel { }

    public sealed class ToolState
    {
        public string? SavedState { get; set; }
    }

    public sealed class CreateNewToolViewRequestedEventArgs : EventArgs { }
}

namespace Node
{
    // GraphLibraryViewModel's subscriber boundary. The real NodeEffect is
    // deliberately not linked because it depends on the YMM4 video pipeline.
    public sealed class NodeEffect
    {
        public string? GraphName { get; private set; }
        public int? GraphOrder { get; private set; }
        public Node.Coordinator.ProjectSessionId? ActiveSession { get; set; }
        public List<(Guid Id, GraphSnapshot Snapshot)> Received { get; } = [];
        public int DetachCount { get; private set; }

        public void DetachProjectSession(Node.Coordinator.ProjectSessionId session)
        {
            if (ActiveSession != session) return;
            ActiveSession = null;
            DetachCount++;
        }

        public void ApplyExternalGraphUpdate(Guid id, GraphSnapshot snapshot) =>
            Received.Add((id, snapshot));

        public void ApplyLibraryMetadata(
            string? name,
            int? order,
            Node.Coordinator.ProjectSessionId? sourceSession = null)
        {
            if (ActiveSession != sourceSession) return;
            GraphName = name;
            GraphOrder = order;
        }
    }

    internal static class ProjectSessionResolver
    {
        public static bool TryGetProjectSession(
            System.Windows.Window? ownerWindow,
            out Node.Coordinator.ProjectSessionId session)
        {
            session = default;
            return false;
        }
    }
}

namespace Node.Graph
{
    public abstract class NodeLogic { }

    public sealed class NodeGraph
    {
        public void AddNode(object node) { }
        public void SetVisualState(Guid id, double x, double y) { }
        public void Connect(Guid from, string output, Guid to, string input) { }
    }
}

namespace Node.Graph.Port
{
    public sealed record PortDefinition(string Name, Type ValueType);
}

namespace Node.Graph.Snapshot
{
    public sealed class GraphSnapshot
    {
        public string Marker { get; set; } = "";
    }

    public static class Serializer
    {
        public static GraphSnapshot Create(Node.Graph.NodeGraph graph) => new();
    }
}

namespace Node.Nodes.Func
{
    public sealed class ArgumentsNode(params Node.Graph.Port.PortDefinition[] definitions) : Node.Graph.NodeLogic
    {
        public Guid Id { get; init; } = Guid.NewGuid();
        public int PortCount => definitions.Length;
    }

    public sealed class ReturnNode(params Node.Graph.Port.PortDefinition[] definitions) : Node.Graph.NodeLogic
    {
        public Guid Id { get; init; } = Guid.NewGuid();
        public int PortCount => definitions.Length;
    }
}

namespace Node.ValueTypes
{
    public sealed class ImageWrapper { }
}

namespace Node.Editor.ViewModel
{
    // The tab collection only needs the editor owner to construct its
    // GraphViewModel. The full WPF NodeEditorViewModel is not part of this test.
    public sealed class NodeEditorViewModel { }

    // A focused substitute for the rendering-heavy graph view. Tab lifecycle
    // tests observe creation, refresh and disposal; graph rendering is outside
    // this suite's scope.
    public sealed class GraphViewModel(
        Node.Graph.NodeGraph graph,
        NodeEditorViewModel editor,
        YukkuriMovieMaker.Commons.IEditorInfo? info) : IDisposable
    {
        public YukkuriMovieMaker.Commons.IEditorInfo? EditorInfo { get; set; } = info;
        public Node.Graph.NodeGraph Graph => graph;
        public NodeEditorViewModel Editor => editor;
        public bool Disposed { get; private set; }
        public int RefreshCount { get; private set; }

        public void Refresh() => RefreshCount++;
        public void Dispose() => Disposed = true;
    }
}

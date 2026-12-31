using Node.Coordinator;
using Node.Graph.Snapshot;

namespace Node.Editor.ViewModel;

/// <summary>
///     Receives project-scoped graph-library notifications. The interface keeps
///     graph-library coordination independent from the YMM4 video-effect runtime.
/// </summary>
internal interface IGraphLibrarySubscriber
{
    void DetachProjectSession(ProjectSessionId session);
    void ApplyExternalGraphUpdate(Guid graphId, GraphSnapshot snapshot);
    void ApplyLibraryMetadata(string? name, int? order, ProjectSessionId? sourceSession = null);
}
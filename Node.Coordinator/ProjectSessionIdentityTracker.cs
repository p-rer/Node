namespace Node.Coordinator;

/// <summary>
/// Assigns a stable runtime session to one main-view-model lifetime.
/// Timeline identity is authoritative when present. The project path is only
/// a fallback while the timeline object is unavailable.
/// </summary>
public sealed class ProjectSessionIdentityTracker
{
    private readonly object _gate = new();
    private object? _timeline;
    private string? _projectPath;
    private ProjectSessionId _session;
    private bool _initialized;

    public ProjectSessionId? Session
    {
        get
        {
            lock (_gate)
                return _initialized ? _session : null;
        }
    }

    public bool TryResolve(object? timeline, string? projectPath, out ProjectSessionId session)
    {
        if (timeline is null && string.IsNullOrWhiteSpace(projectPath))
        {
            session = default;
            return false;
        }

        lock (_gate)
        {
            var pathChanged = !string.Equals(
                projectPath, _projectPath, StringComparison.OrdinalIgnoreCase);
            var changed = !_initialized;

            if (timeline is not null)
            {
                if (_timeline is not null)
                    changed |= !ReferenceEquals(timeline, _timeline);
                else if (_initialized)
                    changed |= pathChanged;

                _timeline = timeline;
            }
            else if (_timeline is not null)
            {
                // A temporarily missing timeline reference does not itself
                // create a new session. Preserve its last known identity.
                if (pathChanged)
                {
                    changed = true;
                    _timeline = null;
                }
            }
            else
            {
                changed |= pathChanged;
            }

            if (changed)
                _session = ProjectSessionId.Create();

            _projectPath = projectPath;
            _initialized = true;
            session = _session;
            return true;
        }
    }
}

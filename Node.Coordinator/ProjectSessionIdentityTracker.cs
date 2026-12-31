namespace Node.Coordinator;

/// <summary>
/// Assigns a stable runtime session to one main-view-model lifetime.
/// A resolved timeline object is authoritative. A project path is used only
/// until a timeline identity becomes available; an owner-scoped identity keeps
/// the session stable while both runtime values are temporarily unavailable.
/// </summary>
public sealed class ProjectSessionIdentityTracker
{
    private readonly object _gate = new();
    private object? _ownerIdentity;
    private object? _timeline;
    private string? _projectPath;
    private ProjectSessionId _session;
    private bool _initialized;
    private bool _hasTimelineIdentity;
    private bool _hasPathIdentity;

    public ProjectSessionId? Session
    {
        get
        {
            lock (_gate)
                return _initialized ? _session : null;
        }
    }

    /// <summary>
    /// Resolves an identity when at least one concrete runtime identity is
    /// available. This overload is useful for isolated identity tests and
    /// callers that do not have an owning main-view-model lifetime.
    /// </summary>
    public bool TryResolve(object? timeline, string? projectPath, out ProjectSessionId session)
    {
        lock (_gate)
        {
            if (timeline is null && string.IsNullOrWhiteSpace(projectPath) && !_initialized)
            {
                session = default;
                return false;
            }

            // Once an identity has been established, a completely empty
            // observation is a transient gap, not a request to discard it.
            return TryResolveCore(timeline, projectPath, allowOwnerFallback: false, out session);
        }
    }

    /// <summary>
    /// Resolves an identity within a known main-view-model lifetime. If YMM4
    /// temporarily exposes neither a timeline object nor a project path, the
    /// existing session is retained. When a timeline first becomes available,
    /// it upgrades the fallback identity without spuriously replacing the
    /// current session.
    /// </summary>
    public bool TryResolve(
        object? timeline,
        string? projectPath,
        object ownerIdentity,
        out ProjectSessionId session)
    {
        ArgumentNullException.ThrowIfNull(ownerIdentity);

        lock (_gate)
        {
            if (_ownerIdentity != null && !ReferenceEquals(_ownerIdentity, ownerIdentity))
            {
                session = default;
                return false;
            }

            _ownerIdentity ??= ownerIdentity;
            return TryResolveCore(timeline, projectPath, allowOwnerFallback: true, out session);
        }
    }

    private bool TryResolveCore(
        object? timeline,
        string? projectPath,
        bool allowOwnerFallback,
        out ProjectSessionId session)
    {
        var hasPath = !string.IsNullOrWhiteSpace(projectPath);

        if (!_initialized)
        {
            if (timeline is null && !hasPath && !allowOwnerFallback)
            {
                session = default;
                return false;
            }

            _timeline = timeline;
            _hasTimelineIdentity = timeline is not null;
            _projectPath = hasPath ? projectPath : null;
            _hasPathIdentity = !_hasTimelineIdentity && hasPath;
            _session = ProjectSessionId.Create();
            _initialized = true;
            session = _session;
            return true;
        }

        var changed = false;

        if (timeline is not null)
        {
            if (_hasTimelineIdentity)
            {
                changed = !ReferenceEquals(timeline, _timeline);
            }
            else if (_hasPathIdentity && hasPath)
            {
                // A path-based fallback is promoted to a timeline identity.
                // A simultaneous path change is evidence of replacement;
                // merely discovering the timeline is not.
                changed = !string.Equals(
                    projectPath, _projectPath, StringComparison.OrdinalIgnoreCase);
            }

            _timeline = timeline;
            _hasTimelineIdentity = true;
            _hasPathIdentity = false;
        }
        else if (!_hasTimelineIdentity)
        {
            if (_hasPathIdentity && hasPath)
            {
                changed = !string.Equals(
                    projectPath, _projectPath, StringComparison.OrdinalIgnoreCase);
            }
            else if (!_hasPathIdentity && hasPath)
            {
                // First project-path observation upgrades the owner fallback.
                _hasPathIdentity = true;
            }
        }
        // Once a timeline identity has been observed, a missing timeline is
        // treated as a temporary gap. Keep the last reference and do not
        // mistake Save As path changes during that gap for project replacement.

        if (hasPath)
            _projectPath = projectPath;

        if (changed)
            _session = ProjectSessionId.Create();

        session = _session;
        return true;
    }
}

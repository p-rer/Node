namespace Node.Coordinator;

/// <summary>
///     Pins a participant to the first project session it joins. An implicit
///     context change invalidates the participant; only an explicit rebind may
///     attach it to another project. This prevents stale effects from publishing
///     into a newly opened project.
/// </summary>
public sealed class ProjectSessionAffinity
{
    private readonly object _gate = new();
    private bool _invalidated;
    private ProjectSessionId? _session;

    public ProjectSessionId? Session
    {
        get
        {
            lock (_gate)
            {
                return _session;
            }
        }
    }

    public bool IsInvalidated
    {
        get
        {
            lock (_gate)
            {
                return _invalidated;
            }
        }
    }

    public void Bind(ProjectSessionId session)
    {
        if (session.Value == Guid.Empty)
            throw new ArgumentException("A project session identifier cannot be empty.", nameof(session));

        lock (_gate)
        {
            _session = session;
            _invalidated = false;
        }
    }

    /// <summary>
    ///     Binds an unbound participant or verifies that its existing binding
    ///     still matches the active project. A mismatch permanently invalidates
    ///     this binding until Bind is called explicitly.
    /// </summary>
    public bool TryValidate(ProjectSessionId activeSession)
    {
        if (activeSession.Value == Guid.Empty)
            throw new ArgumentException("A project session identifier cannot be empty.", nameof(activeSession));

        lock (_gate)
        {
            if (_invalidated)
                return false;

            if (_session is null)
            {
                _session = activeSession;
            }
            else if (_session.Value != activeSession)
            {
                _invalidated = true;
                return false;
            }

            return true;
        }
    }

    public bool TryGetSession(out ProjectSessionId session)
    {
        lock (_gate)
        {
            if (_invalidated || _session is not { } bound)
            {
                session = default;
                return false;
            }

            session = bound;
            return true;
        }
    }
}
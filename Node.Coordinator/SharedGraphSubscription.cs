using System.Diagnostics;

namespace Node.Coordinator;

/// <summary>
///     Lifetime handle for one in-memory participant in a shared graph group.
///     Multiple subscriptions may have the same shared graph ID; no persistent
///     per-instance identifier is assigned.
/// </summary>
public sealed class SharedGraphSubscription : IDisposable
{
    private readonly SharedGraphCoordinator _coordinator;
    private readonly object _gate = new();
    private bool _disposed;
    private SharedGraphSnapshot _snapshot;

    internal SharedGraphSubscription(SharedGraphCoordinator coordinator, ProjectSessionId projectSession,
        Guid sharedGraphId, SharedGraphSnapshot snapshot)
    {
        _coordinator = coordinator;
        ProjectSession = projectSession;
        SharedGraphId = sharedGraphId;
        _snapshot = snapshot;
    }

    public ProjectSessionId ProjectSession { get; }
    public Guid SharedGraphId { get; }

    public SharedGraphSnapshot Snapshot
    {
        get
        {
            lock (_gate)
            {
                return _snapshot;
            }
        }
    }

    public bool IsDisposed
    {
        get
        {
            lock (_gate)
            {
                return _disposed;
            }
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
                return;

            _disposed = true;
            SnapshotReceived = null;
        }

        _coordinator.Unregister(this);
    }

    /// <summary>Raised when another participant publishes or reconciliation supplies a newer snapshot.</summary>
    public event Action<SharedGraphSnapshot>? SnapshotReceived;

    public SharedGraphPublishResult Publish(ReadOnlySpan<byte> payload, long expectedRevision)
    {
        lock (_gate)
        {
            if (_disposed)
                return SharedGraphPublishResult.Disposed;
        }

        return _coordinator.Publish(this, payload, expectedRevision);
    }

    internal void Advance(SharedGraphSnapshot snapshot)
    {
        lock (_gate)
        {
            if (!_disposed && snapshot.Revision >= _snapshot.Revision)
                _snapshot = snapshot;
        }
    }

    internal void Deliver(SharedGraphSnapshot snapshot)
    {
        Action<SharedGraphSnapshot>? handlers;

        lock (_gate)
        {
            if (_disposed || snapshot.Revision < _snapshot.Revision)
                return;

            if (snapshot.Revision == _snapshot.Revision && !_snapshot.HasSameContent(snapshot))
                return;

            _snapshot = snapshot;
            handlers = SnapshotReceived;
        }

        if (handlers is null)
            return;

        foreach (Action<SharedGraphSnapshot> handler in handlers.GetInvocationList())
            try
            {
                handler(snapshot);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException and not StackOverflowException)
            {
                Debug.WriteLine($"[Node Coordinator] Snapshot subscriber failed: {ex}");
            }
    }
}
namespace Node.Coordinator;

/// <summary>
///     Coordinates immutable graph snapshots for participants with the same
///     (project session, shared graph ID) pair. No effect-instance ID is stored.
/// </summary>
public sealed class SharedGraphCoordinator
{
    private readonly object _gate = new();
    private readonly Dictionary<GroupKey, Group> _groups = new();


    /// <summary>
    ///     Reads only the current revision metadata. This is the inexpensive fetch
    ///     path used before consuming a cached Node graph.
    /// </summary>
    public SharedGraphFetchResult Fetch(
        ProjectSessionId projectSession,
        Guid sharedGraphId,
        long knownRevision,
        string? knownContentHash)
    {
        ValidateKey(projectSession, sharedGraphId);

        lock (_gate)
        {
            if (!_groups.TryGetValue(new GroupKey(projectSession, sharedGraphId), out var group))
                return SharedGraphFetchResult.Missing;

            var snapshot = group.Snapshot;
            var changed = snapshot.Revision != knownRevision ||
                          !string.Equals(snapshot.ContentHash, knownContentHash, StringComparison.Ordinal);
            return new SharedGraphFetchResult(true, snapshot.Revision, snapshot.ContentHash, changed);
        }
    }

    /// <summary>
    ///     Returns the immutable current snapshot only when its revision or hash
    ///     differs from the caller's cache. No payload copy is made.
    /// </summary>
    public SharedGraphSnapshot? Pull(
        ProjectSessionId projectSession,
        Guid sharedGraphId,
        long knownRevision,
        string? knownContentHash)
    {
        ValidateKey(projectSession, sharedGraphId);

        lock (_gate)
        {
            if (!_groups.TryGetValue(new GroupKey(projectSession, sharedGraphId), out var group))
                return null;

            var snapshot = group.Snapshot;
            var changed = snapshot.Revision != knownRevision ||
                          !string.Equals(snapshot.ContentHash, knownContentHash, StringComparison.Ordinal);
            return changed ? snapshot : null;
        }
    }

    private static void ValidateKey(ProjectSessionId projectSession, Guid sharedGraphId)
    {
        if (projectSession.Value == Guid.Empty)
            throw new ArgumentException("A project session identifier cannot be empty.", nameof(projectSession));
        if (sharedGraphId == Guid.Empty)
            throw new ArgumentException("A shared graph identifier cannot be empty.", nameof(sharedGraphId));
    }

    public SharedGraphSubscription Register(ProjectSessionId projectSession, Guid sharedGraphId,
        SharedGraphSnapshot initialSnapshot)
    {
        ArgumentNullException.ThrowIfNull(initialSnapshot);
        if (projectSession.Value == Guid.Empty)
            throw new ArgumentException("A project session identifier cannot be empty.", nameof(projectSession));
        if (sharedGraphId == Guid.Empty)
            throw new ArgumentException("A shared graph identifier cannot be empty.", nameof(sharedGraphId));

        var subscription = new SharedGraphSubscription(this, projectSession, sharedGraphId, initialSnapshot);
        SharedGraphSnapshot? snapshotToDeliver = null;
        List<SharedGraphSubscription>? recipients = null;

        lock (_gate)
        {
            var key = new GroupKey(projectSession, sharedGraphId);
            if (!_groups.TryGetValue(key, out var group))
            {
                group = new Group(initialSnapshot);
                _groups.Add(key, group);
            }
            else if (initialSnapshot.Revision > group.Snapshot.Revision)
            {
                group.Snapshot = initialSnapshot;
                recipients = group.Subscriptions.ToList();
                snapshotToDeliver = initialSnapshot;
            }
            else if (initialSnapshot.Revision == group.Snapshot.Revision)
            {
                if (!initialSnapshot.HasSameContent(group.Snapshot))
                    throw new SharedGraphConflictException(sharedGraphId, initialSnapshot.Revision);
            }
            else
            {
                snapshotToDeliver = group.Snapshot;
            }

            group.Subscriptions.Add(subscription);
        }

        if (snapshotToDeliver is not null)
        {
            if (recipients is null)
                subscription.Deliver(snapshotToDeliver);
            else
                DeliverTo(recipients, snapshotToDeliver, subscription);
        }

        return subscription;
    }

    internal SharedGraphPublishResult Publish(SharedGraphSubscription source, ReadOnlySpan<byte> payload,
        long expectedRevision)
    {
        List<SharedGraphSubscription> recipients;
        SharedGraphSnapshot next;

        lock (_gate)
        {
            if (source.IsDisposed)
                return SharedGraphPublishResult.Disposed;

            var key = new GroupKey(source.ProjectSession, source.SharedGraphId);
            if (!_groups.TryGetValue(key, out var group) || !group.Subscriptions.Contains(source))
                return SharedGraphPublishResult.Disposed;

            if (group.Snapshot.Revision != expectedRevision)
                return SharedGraphPublishResult.Conflict;

            var candidate = new SharedGraphSnapshot(expectedRevision, payload);
            if (candidate.HasSameContent(group.Snapshot))
                return SharedGraphPublishResult.Unchanged;

            next = new SharedGraphSnapshot(checked(expectedRevision + 1), payload);
            group.Snapshot = next;
            recipients = group.Subscriptions.ToList();
        }

        DeliverTo(recipients, next, source);
        source.Advance(next);
        return SharedGraphPublishResult.Applied;
    }

    internal void Unregister(SharedGraphSubscription subscription)
    {
        lock (_gate)
        {
            var key = new GroupKey(subscription.ProjectSession, subscription.SharedGraphId);
            if (!_groups.TryGetValue(key, out var group))
                return;

            group.Subscriptions.Remove(subscription);
            if (group.Subscriptions.Count == 0)
                _groups.Remove(key);
        }
    }

    private static void DeliverTo(IEnumerable<SharedGraphSubscription> subscriptions, SharedGraphSnapshot snapshot,
        SharedGraphSubscription? except)
    {
        foreach (var subscription in subscriptions)
            if (!ReferenceEquals(subscription, except))
                subscription.Deliver(snapshot);
    }

    private readonly record struct GroupKey(ProjectSessionId ProjectSession, Guid SharedGraphId);

    private sealed class Group(SharedGraphSnapshot snapshot)
    {
        public SharedGraphSnapshot Snapshot { get; set; } = snapshot;
        public HashSet<SharedGraphSubscription> Subscriptions { get; } = [];
    }
}
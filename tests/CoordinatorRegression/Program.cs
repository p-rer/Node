using Node.Coordinator;

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static byte[] Bytes(string value) => System.Text.Encoding.UTF8.GetBytes(value);

var coordinator = new SharedGraphCoordinator();
var projectA = ProjectSessionId.Create();
var projectB = ProjectSessionId.Create();
var graphId = Guid.NewGuid();

using var first = coordinator.Register(projectA, graphId, new SharedGraphSnapshot(0, Bytes("initial")));
using var second = coordinator.Register(projectA, graphId, new SharedGraphSnapshot(0, Bytes("initial")));
using var isolated = coordinator.Register(projectB, graphId, new SharedGraphSnapshot(0, Bytes("other project")));

var seededFetch = coordinator.Fetch(projectA, graphId, -1, null);
Assert(seededFetch.Exists && seededFetch.HasChanged && seededFetch.Revision == 0, "Fetch should expose the seeded revision.");
var seededPull = coordinator.Pull(projectA, graphId, -1, null);
Assert(seededPull is not null && System.Text.Encoding.UTF8.GetString(seededPull.Payload.Span) == "initial", "Pull should return the current payload when the cache is stale.");
Assert(coordinator.Pull(projectA, graphId, seededFetch.Revision, seededFetch.ContentHash) is null, "Pull should not return an unchanged payload.");
var missingFetch = coordinator.Fetch(projectA, Guid.NewGuid(), -1, null);
Assert(!missingFetch.Exists, "Fetch should report an unknown shared graph as missing.");

var received = 0;
var originReceived = 0;
first.SnapshotReceived += _ => originReceived++;
second.SnapshotReceived += snapshot =>
{
    if (snapshot.Revision == 1)
        Assert(System.Text.Encoding.UTF8.GetString(snapshot.Payload.Span) == "edited", "Subscriber received the wrong first payload.");
    else if (snapshot.Revision == 2)
        Assert(System.Text.Encoding.UTF8.GetString(snapshot.Payload.Span) == "later", "Subscriber received the wrong reconciled payload.");
    else
        throw new InvalidOperationException("Subscriber received an unexpected revision.");
    received++;
};

Assert(first.Publish(Bytes("edited"), 0) == SharedGraphPublishResult.Applied, "First publish should apply.");

var changedFetch = coordinator.Fetch(projectA, graphId, seededFetch.Revision, seededFetch.ContentHash);
Assert(changedFetch.Exists && changedFetch.HasChanged && changedFetch.Revision == 1, "Fetch should detect a newer revision.");
var changedPull = coordinator.Pull(projectA, graphId, seededFetch.Revision, seededFetch.ContentHash);
Assert(changedPull is not null && System.Text.Encoding.UTF8.GetString(changedPull.Payload.Span) == "edited", "Pull should return the changed payload.");
Assert(!coordinator.Fetch(projectA, graphId, 1, changedPull!.ContentHash).HasChanged, "A matching revision and hash should be a fetch no-op.");
Assert(second.Snapshot.Revision == 1, "Same-project participant was not synchronized.");
Assert(received == 1, "Subscriber should receive exactly one update.");
Assert(originReceived == 0, "Publishing participant must not receive its own update event.");
Assert(isolated.Snapshot.Revision == 0, "Different project session was incorrectly synchronized.");
Assert(first.Publish(Bytes("stale"), 0) == SharedGraphPublishResult.Conflict, "Stale publish should conflict.");
Assert(first.Publish(Bytes("edited"), 1) == SharedGraphPublishResult.Unchanged, "Identical payload should be a no-op.");

using (var staleRegistration = coordinator.Register(projectA, graphId, new SharedGraphSnapshot(0, Bytes("old"))))
    Assert(staleRegistration.Snapshot.Revision == 1, "Older registration was not reconciled to the current snapshot.");

var conflictThrown = false;
try
{
    using var conflicting = coordinator.Register(projectA, graphId, new SharedGraphSnapshot(1, Bytes("different")));
}
catch (SharedGraphConflictException)
{
    conflictThrown = true;
}
Assert(conflictThrown, "Equal-revision divergent snapshots must be rejected.");

var later = coordinator.Register(projectA, graphId, new SharedGraphSnapshot(2, Bytes("later")));
Assert(first.Snapshot.Revision == 2 && second.Snapshot.Revision == 2, "Higher-revision registration did not reconcile existing participants.");
later.Dispose();
Assert(received == 2, "Higher-revision registration should notify existing participants.");
first.Dispose();
second.Dispose();
Assert(first.Publish(Bytes("after dispose"), 2) == SharedGraphPublishResult.Disposed, "Disposed subscription must reject publishing.");

var concurrentCoordinator = new SharedGraphCoordinator();
var concurrentProject = ProjectSessionId.Create();
var concurrentGraph = Guid.NewGuid();
const int publisherCount = 8;
var publishers = Enumerable.Range(0, publisherCount)
    .Select(_ => concurrentCoordinator.Register(
        concurrentProject, concurrentGraph, new SharedGraphSnapshot(0, Bytes("seed"))))
    .ToArray();
using (var barrier = new Barrier(publisherCount))
{
    var results = new System.Collections.Concurrent.ConcurrentBag<SharedGraphPublishResult>();
    var tasks = publishers.Select((publisher, index) => Task.Factory.StartNew(() =>
    {
        barrier.SignalAndWait();
        results.Add(publisher.Publish(Bytes($"writer-{index}"), 0));
    }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)).ToArray();
    await Task.WhenAll(tasks);

    Assert(results.Count(result => result == SharedGraphPublishResult.Applied) == 1,
        "Exactly one concurrent publish may advance a shared revision.");
    Assert(results.Count(result => result == SharedGraphPublishResult.Conflict) == publisherCount - 1,
        "All concurrent publishers with the stale expected revision must conflict.");
    Assert(publishers.All(publisher => publisher.Snapshot.Revision == 1),
        "Every concurrent participant must converge to the winning revision.");
    Assert(publishers.Select(publisher => publisher.Snapshot.ContentHash).Distinct().Count() == 1,
        "Concurrent participants must converge to identical content.");
}
foreach (var publisher in publishers) publisher.Dispose();

Console.WriteLine("Coordinator regression checks passed.");

# Node Coordinator

A standalone YMM4 plugin assembly that owns process-wide coordination services for Node.

## Stage 1 — independent plugin lifetime

- Implements YMM4's `IPlugin` entry point.
- Creates one process-wide `CoordinatorHost`.
- Does not add an effect, tool window, settings page, or editor UI.
- Does not reference the Node plugin project.

## Stage 2 — shared graph coordination

The coordinator now provides an in-memory synchronization service. It deliberately does not know the Node graph model or its serializer.

### Identity and scope

- The persisted/shared identity is the shared graph GUID.
- No per-effect `InstanceId` is generated, stored, or required.
- Groups are isolated by `ProjectSessionId + SharedGraphId`.
- `ProjectSessionId` is a runtime scope token for one opened project session, not an effect identity and not part of an individual effect's serialized data.
- The future Node/YMM4 integration must supply the same session token to all graph participants in one project and a different token to a different open project session.

### Snapshot transport

`SharedGraphSnapshot` contains an immutable byte payload, monotonically increasing revision, and SHA-256 content hash. The coordinator treats payload bytes as opaque. Node remains responsible for serializing and restoring its graph format.

### Registration and reconciliation

`SharedGraphCoordinator.Register` registers a lifetime subscription under a project scope and shared graph GUID:

- First participant seeds the in-memory group.
- A participant with a higher revision advances the group and updates existing participants.
- A participant with a lower revision receives the current group snapshot.
- Equal revisions with different content throw `SharedGraphConflictException`; the coordinator does not silently choose a winner.

### Publishing

A participant publishes with its observed revision. A successful content change increments the revision once and delivers the immutable snapshot to all other subscriptions in the same group. A stale expected revision returns `Conflict`; the caller must reconcile before retrying. Identical content returns `Unchanged`.

Callbacks run outside the coordinator's group lock. The integration layer must marshal snapshot application to the correct YMM4/UI thread. Subscriber exceptions are isolated and written to the debug output.

### Lifetime

The returned `SharedGraphSubscription` is an in-memory lifetime handle, not a persistent instance identifier. Dispose it when the participant is no longer active. Empty groups are removed.

## Explicitly out of scope

- No project-file watcher or direct project-file mutation.
- No project discovery or YMM4 lifecycle interception.
- No Node effect/editor integration.
- No graph editor changes.
- No file persistence or cross-process synchronization.
- No automatic conflict winner for equal-revision divergent snapshots.

These responsibilities belong to the third stage or require verified YMM4 lifecycle APIs. In particular, the host integration must provide correct project-session scoping before this service is connected to Node.

## Build and regression checks

The project targets the same Windows .NET 10 framework as the current Node plugin. Set `YMM4DirPath` in `Directory.Build.props`, then build `Node.Coordinator.csproj`.

Run the coordinator regression harness from the repository root with:

```powershell
dotnet run --project tests/CoordinatorRegression/CoordinatorRegression.csproj -c Release
```

The post-build target copies the coordinator assembly into `user/plugin/Node.Coordinator/`. YMM4-provided assemblies are not copied.

No CI workflow is retained or added.

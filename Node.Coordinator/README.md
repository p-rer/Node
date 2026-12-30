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

## Stage 3 — Node integration

The Node plugin now connects its persisted shared-graph identity to this coordinator:

- `GraphId` remains the shared graph identifier. No effect-instance identifier is generated or persisted.
- Node serializes `GraphSnapshot` with YMM4's JSON settings and publishes opaque payload bytes.
- Before restoring or evaluating a graph, Node performs metadata-only `Fetch`. It calls `Pull` only when revision or SHA-256 hash differs.
- Repeated Fetch calls on unchanged metadata do not copy graph payload bytes or deserialize the graph. Each Node participant retains its current immutable snapshot and revision/hash.
- Both Node editor commits and YMM property writes use the same Publish path.
- Coordinator notifications are applied on the Node UI dispatcher. Node updates the persisted graph through a no-undo setter and updates the live graph directly, without the normal YMM edit wrapper or a Publish echo.
- The former graph selector, create/rename/clone actions, and graph-library management tool are active again. The graph editor itself has not been redesigned.

### Project-session identity

YMM4 does not currently expose a documented project-session token to third-party plugins. Node resolves the main view model and uses its active timeline object identity, obtained through guarded reflection, as the primary runtime discriminator. The project path is a fallback only when the timeline object is unavailable. If neither can be obtained, Coordinator synchronization is disabled rather than using a process-wide scope.

This resolver depends on YMM4 implementation details and may need adjustment after internal changes. The session token is runtime-only and is never serialized into effects. It is not an effect-instance ID. The in-memory graph library is cleared when this session changes.

### Conflict and project-switch behavior

Coordinator rejects stale revisions. When a local publish conflicts, Node pulls and applies the currently published snapshot instead of overwriting it. Concurrent graph edits are not merged. A project-session change disposes the prior subscription and prevents publishing into the old project's scope.

### Assembly loading

Node references the same `Node.Coordinator` project used by the standalone plugin entry point. Both plugin output folders must contain the same build of `Node.Coordinator.dll`; mismatched copies may cause assembly identity/load-order problems. Building the full solution keeps this dependency on one project output.

## Build and regression checks

The project targets the same Windows .NET 10 framework as the current Node plugin. Set `YMM4DirPath` in `Directory.Build.props`, then build `Node.Coordinator.csproj`.

Run the coordinator regression harness from the repository root with:

```powershell
dotnet run --project tests/CoordinatorRegression/CoordinatorRegression.csproj -c Release
```

The post-build target copies the coordinator assembly into `user/plugin/Node.Coordinator/`. YMM4-provided assemblies are not copied.

No CI workflow is retained or added.

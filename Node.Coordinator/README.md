# Node Coordinator

A standalone YMM4 plugin assembly that owns process-wide coordination services for Node.

## Stage 1 — independent plugin lifetime

- Implements YMM4's `IPlugin` entry point.
- Creates one process-wide `CoordinatorHost`.
- Does not add an effect, tool window, settings page, or editor UI.
- Does not reference the Node plugin project.

## Stage 2 — shared graph coordination

The coordinator now provides an in-memory synchronization service. It deliberately does not know the Node graph model or
its serializer.

### Identity and scope

- The persisted/shared identity is the shared graph GUID.
- No per-effect `InstanceId` is generated, stored, or required.
- Groups are isolated by `ProjectSessionId + SharedGraphId`.
- `ProjectSessionId` is a runtime scope token for one opened project session, not an effect identity and not part of an
  individual effect's serialized data.
- The future Node/YMM4 integration must supply the same session token to all graph participants in one project and a
  different token to a different open project session.

### Snapshot transport

`SharedGraphSnapshot` contains an immutable byte payload, monotonically increasing revision, and SHA-256 content hash.
The coordinator treats payload bytes as opaque. Node remains responsible for serializing and restoring its graph format.

### Registration and reconciliation

`SharedGraphCoordinator.Register` registers a lifetime subscription under a project scope and shared graph GUID:

- First participant seeds the in-memory group.
- A participant with a higher revision advances the group and updates existing participants.
- A participant with a lower revision receives the current group snapshot.
- Equal revisions with different content throw `SharedGraphConflictException`; the coordinator does not silently choose
  a winner.

### Publishing

A participant publishes with its observed revision. A successful content change increments the revision once and
delivers the immutable snapshot to all other subscriptions in the same group. A stale expected revision returns
`Conflict`; the caller must reconcile before retrying. Identical content returns `Unchanged`.

Callbacks run outside the coordinator's group lock. The integration layer must marshal snapshot application to the
correct YMM4/UI thread. Subscriber exceptions are isolated and written to the debug output.

### Lifetime

The returned `SharedGraphSubscription` is an in-memory lifetime handle, not a persistent instance identifier. Dispose it
when the participant is no longer active. Empty groups are removed.

## Stage 3 — Node integration

The Node plugin now connects its persisted shared-graph identity to this coordinator:

- `GraphId` remains the shared graph identifier. No effect-instance identifier is generated or persisted.
- Node serializes `GraphSnapshot` with YMM4's JSON settings and publishes opaque payload bytes.
- Before restoring, evaluating, enumerating graph file dependencies, or replacing graph file paths, Node performs
  metadata-only `Fetch`. It calls `Pull` only when revision or SHA-256 hash differs.
- Repeated Fetch calls on unchanged metadata do not copy graph payload bytes or deserialize the graph. Each Node
  participant retains its current immutable snapshot and revision/hash.
- Both Node editor commits and YMM property writes use the same Publish path.
- Coordinator notifications are applied on the Node UI dispatcher. Node updates the persisted graph through a no-undo
  setter and updates the live graph directly, without the normal YMM edit wrapper or a Publish echo.
- The former graph selector, create/rename/clone actions, and graph-library management tool are active again. The graph
  editor itself has not been redesigned. When an effect joins a project session, its `GraphId` is ensured in that
  project's library. A missing entry is created from the effect's current snapshot and saved name/order metadata; an
  existing entry is retained rather than overwritten by a stale effect snapshot. Pending metadata received before the
  entry exists is applied when the entry is created.

### Project-session identity

YMM4 does not currently expose a documented project-session token to third-party plugins. Node resolves the main view
model and uses its active timeline object identity as the primary runtime discriminator. The project path is a fallback
only until a timeline identity has been observed. If the timeline reference temporarily disappears after that, the last
known reference is retained even when the path also becomes unavailable or changes during Save As; a different timeline
object creates a new session. If no timeline has ever been observed, a stable project path can identify the session and
a changed path creates a new one. If neither value is available, the resolver creates an owner-scoped fallback session
keyed by the exact main-view-model object. The first later timeline observation upgrades that fallback without
spuriously changing the session.

Each Node effect is pinned to the project session associated with its owning YMM4 main-window view model. The effect
keeps a weak reference to that view model and resolves its timeline identity directly, avoiding accidental validation
against another window's active project. If the owning window's timeline is replaced, the affinity is invalidated and
its Coordinator subscription is released. It cannot silently migrate its old graph into a different project. The token
is runtime-only and is never serialized into effects; it is not an effect-instance ID. Main-view-model discovery accepts
both the `IMainViewModel` interface and the host members already used by the node-editor launch path (
`AnchorableAreaViewModels` and `LayoutService`).

The property editor may receive its `ItemProperties` before it is attached to the visual tree, when `Window.GetWindow`
cannot yet identify the owner. It retries project binding from its `Loaded` event, when `ItemProperties` is assigned,
while refreshing the selector, and immediately before graph-library actions. Thus a temporarily unavailable owner
context does not permanently disable the controls. Timeline and project-path reflection use guarded alternate member
names.

A finalizer provides a last-resort subscription cleanup path for effect objects that are garbage-collected without an
explicit model disposal callback. It only releases the thread-safe Coordinator subscription and does not access WPF
state. The resolver also releases an old session's in-memory library registry entry when the owning main view model
advances to a new session or is collected.

The graph library maintains a separate in-memory state for each `ProjectSessionId`. When a main view model advances to a
new session, the resolver removes the old registry entry and actively detaches every live effect registered in that
session: library subscriptions are removed, Coordinator subscriptions are disposed, and revision/hash caches are reset.
This prevents still-live effects from retaining an obsolete session's participant registrations. Effects and editor tabs
resolve a facade for their owning main-window view model, so equal graph IDs in different YMM4 windows do not share
entries, metadata, or subscribers. The global GraphLibrary tool view binds to the owning window when its view is loaded.
If YMM4 restores its `ToolState` before the owning window can be resolved, entries are held in a temporary unscoped
state and transferred into the resolved project session when the view loads; each new unresolved `LoadState` starts from
a fresh temporary state. The per-effect management window receives the effect's scoped facade explicitly. Metadata
notifications carry their source session, and stale notifications from an old tab are ignored after an effect joins
another session. When no owner window is available and multiple main windows exist, the resolver fails closed instead of
guessing which project owns an effect. A failed lookup pauses synchronization until the correct owner context is
available; it does not silently reuse another window's identity.

This resolver depends on YMM4 implementation details and may need adjustment after internal changes. Real YMM4 behavior
must be confirmed against the installed application version.

### Conflict and project-switch behavior

Coordinator rejects stale revisions. When a local publish conflicts, Node pulls and applies the currently published
snapshot instead of overwriting it. Concurrent graph edits are not merged. A project-session change disposes the prior
subscription and prevents publishing into the old project's scope.

### Assembly loading

Node references the same `Node.Coordinator` project used by the standalone plugin entry point. The standalone entry
point and Node dependency are deployed as copies of the same build. A current third-party analysis of YMM4's
`PluginAssemblyLoader` reports that it calls `Assembly.LoadFrom` into the default `AssemblyLoadContext`, and that an
assembly with an already-loaded identity is reused rather than loaded again (
see [YMM4-Telemetry's loader analysis](https://git.routersys.com/routersys/YMM4-Telemetry)). This indicates that the two
identical `Node.Coordinator.dll` copies should resolve to one loaded assembly and therefore one `CoordinatorHost` static
instance. This behavior is not stated in YMM4's official public plugin documentation, so the runtime identity still
needs a simple smoke test. Both deployed copies must be from the same build; the loader's first-match behavior makes
stale duplicate DLLs unsafe.

## Build and regression checks

The project targets the same Windows .NET 10 framework as the current Node plugin. Set `YMM4DirPath` in
`Directory.Build.props`, then build `Node.Coordinator.csproj`.

Run the coordinator regression harness from the repository root with:

```powershell
dotnet run --project tests/CoordinatorRegression/CoordinatorRegression.csproj -c Release
```

The post-build target copies the coordinator assembly into `user/plugin/Node.Coordinator/`. YMM4-provided assemblies are
not copied.

No CI workflow is retained or added.

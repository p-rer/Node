# Node Coordinator

This project is the standalone YMM4 plugin entry point for the future shared-graph coordinator.

## Stage 1 scope

- Registers a minimal `IPlugin` implementation so YMM4 loads the coordinator independently.
- Creates one process-wide `CoordinatorHost` lifetime boundary.
- Does not add a tool, effect, settings page, or editor window.
- Does not reference the Node plugin project.
- Does not inspect project files, enumerate timeline items, or synchronize graph data.

The Node effect plugin and its existing YMM4 integration remain unchanged in this stage.

## Build

The project targets the same Windows .NET 10 framework used by the current YMM4 plugin samples. Set `YMM4DirPath` in the repository's `Directory.Build.props`, then build `Node.Coordinator.csproj`.

The build target copies only `Node.Coordinator.dll` into `user/plugin/Node.Coordinator/`. YMM4-provided assemblies are not copied.

## Planned stages

1. Load this coordinator plugin independently of the Node effect/editor.
2. Add project-scoped shared-graph identity, registration, snapshots, revisions, and synchronization.
3. Connect Node effect instances to the coordinator.

No CI workflow is defined by this project.

# RedDotFramework

A data-driven red dot (notification badge) system for Unity, designed for medium and large projects.

The core is pure C# and has no UnityEngine dependency. It can be tested and benchmarked outside Unity. The Unity layer only handles lifecycle, configuration assets and UI binding.

## Features

- Stable int IDs and a configuration table instead of string keys
- DAG hierarchy with multiple parents
- Aggregation policies: `Sum`, `Any`, `Max`
- Dirty marking and batched flush
- Incremental parent counters for `Sum` and `Any`
- Frame budget for large batches
- Directed subscriptions per node
- Server-authoritative nodes, snapshot and delta sync
- Seen/new state with pluggable persistence
- Separation of hierarchy red dots and dynamic content red dots
- Editor debug window, config validation and demo scene
- EditMode tests, standalone test harness and benchmark
- CI workflow for the pure C# core

## Requirements

- Unity 2022.3.30f1c1
- `com.unity.ugui`
- `com.unity.textmeshpro`
- `com.unity.test-framework`

The core assembly has no engine references. The Unity assembly depends on uGUI and TextMeshPro.

## Quick Start

1. Open this folder as a Unity project.
2. Open `Assets/RedDot/Demo/RedDotDemo.unity`.
3. Enter Play Mode.

The demo creates a runtime UI with:

- Mail / Weapon / Skill / Root red dots
- Add, clear and seen actions
- A 1000-leaf stress tree
- A `Stress 10000 updates` button
- Live flush time, processed node count and notification count

## Project Structure

```
Assets/RedDot/
  Runtime/Core/        pure C# core, asmdef: RedDotFramework.Runtime
  Unity/               host, config asset, binders, asmdef: RedDotFramework.Unity
  Editor/              debug window, validator, scene creator, asmdef: RedDotFramework.Editor
  Demo/                demo bootstrap and scene, asmdef: RedDotFramework.Demo
  Tests/EditMode/      NUnit tests, asmdef: RedDotFramework.Tests
Tools/RedDotHarness/   standalone .NET test and benchmark runner
.github/workflows/     core CI
```

## Core Model

A node definition contains:

| Field | Description |
|---|---|
| `id` | Stable int ID |
| `name` | Debug name |
| `parents` | Parent IDs, multiple parents allowed |
| `aggregation` | `Sum`, `Any` or `Max` |
| `authority` | `Local` or `Server` |
| `priority` | Display priority, reserved |

The graph is validated for duplicate IDs, missing parents and cycles. A topological order is built once at initialization. Children always refresh before parents.

### Aggregation

- `Sum`: own count + child counts
- `Any`: `1` if self or any child has a red dot
- `Max`: max of self and direct children

`Sum` and `Any` maintain incremental parent counters, so a child change updates its parents without recomputing the whole subtree. `Max` walks direct children during flush.

### Flush Pipeline

```
business data change
  -> MarkDirty / SetCount
    -> pending
      -> Flush
        -> move pending to batch
          -> expand affected ancestors
            -> sort by topological order
              -> recompute aggregates
                -> update parent counters
                  -> notify only changed nodes
```

Changes are collapsed within one frame. `maxNodesPerFrame` can split very large batches across frames.

## Core Usage

```csharp
using RedDotFramework;

RedDotConfig config = new RedDotConfig()
    .Add(new RedDotNodeDefinition(1).WithAggregation(RedDotAggregation.Any))
    .Add(new RedDotNodeDefinition(2).WithParents(1))
    .Add(new RedDotNodeDefinition(3).WithParents(1));

RedDotSystem system = new RedDotSystem();
system.Initialize(config, new InMemoryRedDotSeenStore());

system.RegisterEvaluator(2, () => 5);
system.MarkDirty(2);
system.Flush();

int count = system.GetCount(1);
bool has = system.Has(1);
```

Business code only marks data dirty:

```csharp
system.MarkDirty(2);
```

Evaluation and aggregation happen in `Flush`.

## Unity Usage

```csharp
RedDotUnityHost host = RedDotUnityHost.Create();
host.Initialize(configAsset, 2048);
```

`RedDotUnityHost` flushes in `LateUpdate`. The default frame budget is 2048 nodes.

Add `RedDotBinder` to a prefab:

- `nodeId`: red dot ID
- `target`: object shown or hidden
- `countText`: optional TMP count label

Runtime binding:

```csharp
binder.Bind(5, dotObject, countText);
```

### Dynamic Content

List items should not create persistent global nodes. Use `RedDotContentGroup` and `RedDotContentBinder`:

```csharp
RedDotContentGroup group = new RedDotContentGroup();

binder.Bind(group, () =>
{
    return new RedDotValue(canGrow ? 1 : 0, false);
});

group.MarkDirty();
```

The group notifies list items to recompute their local content dots. The hierarchy only stores group-level counts.

## Editor Tools

```
Tools -> Red Dot -> Debug Window
Tools -> Red Dot -> Create Demo Scene
Tools -> Red Dot -> Validate Config Assets
Tools -> Red Dot -> Create Config Asset
```

The debug window shows:

- Red dot tree and search
- Current count and new state
- Aggregation and authority
- Force add/subtract/clear
- Mark seen
- Flush and reset system
- Node, pending and subscriber counts
- Last flush time, processed nodes and notifications

## Tests

Standalone core tests and benchmark:

```powershell
dotnet run --project Tools/RedDotHarness/RedDotHarness.csproj -c Release
```

Output includes:

```
PASS SumAggregation
PASS AnyAggregation
PASS MaxAggregation
PASS MultiParent
PASS EvaluatorBatching
PASS Notification
PASS SeenState
PASS ServerAuthority
PASS FrameBudget
PASS ContentGroup
ALL PASSED
```

Unity EditMode tests:

```
Window -> General -> Test Runner -> EditMode
```

## Verification

- Unity 2022.3.30f1c1 batch import: all five assemblies compiled with no `error CS`
- Unity EditMode tests: 11 passed, 0 failed
- Standalone core harness: 15 passed
- GitHub Actions workflow runs the harness on every push

## Benchmark

Environment: 10101 nodes, 100 groups × 100 leaves, 100000 updates, Release run.

| Metric | Result |
|---|---|
| SetCount loop | ~16-26 ms |
| Flush | ~12-16 ms |
| Total | ~28-41 ms |
| Allocation | ~2.6 MB |

Batching comparison for 5000 updates:

| Scenario | Time |
|---|---|
| Flush after every update | ~10-11 ms |
| Flush once at the end | ~4-6 ms |
| Improvement | ~2x |

Results vary by machine. Run the harness on the target device for real numbers.

## Design Decisions

- **Int IDs instead of string paths**: type safety, lower lookup cost, config validation
- **DAG instead of a plain tree**: one node can contribute to multiple entries
- **Batched flush instead of immediate refresh**: avoids event storms during login and bulk claims
- **Incremental counters instead of full subtree recomputation**: `Sum` and `Any` parent updates are cheap
- **Directed subscriptions instead of a global event**: no string filtering and no N×M event matching
- **Hierarchy and content red dots separated**: dynamic entities do not grow the persistent node dictionary
- **Server-authoritative nodes ignore children**: the server owns the final value and sends snapshot or delta
- **Seen state persisted separately**: read state is local by default and can be replaced with a server store

## Limitations

- Not thread-safe; designed for the Unity main thread
- `Max` aggregation walks direct children during flush
- A frame-budgeted flush may update a parent one frame after its children
- `priority` is reserved for future multi-source display conflict rules
- The default seen store uses `PlayerPrefs`; cross-device state should use a server store

## Possible Extensions

- Generate the config from Excel or CSV
- Priority-based merge when multiple sources feed one entry
- Server protocol integration for snapshot and delta
- Binder pooling for very long lists
- Runtime red dot tree snapshot export for production diagnostics

## License

MIT. See `LICENSE`.

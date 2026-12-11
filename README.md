# RedDotFramework

A data-driven red dot (notification badge) system for Unity, designed for medium and large projects.

The core is pure C# and has no UnityEngine dependency. It can be tested and benchmarked outside Unity. The Unity layer only handles lifecycle, configuration assets and UI binding.

The system is **server-independent by default**. It performs no network I/O. Server-authoritative nodes, snapshot/delta sync and remote seen stores are optional integrations; local `PlayerPrefs`, file and in-memory stores are fully supported.

## Features

- Stable int IDs and a configuration table instead of string keys
- DAG hierarchy with multiple parents
- Aggregation policies: `Sum`, `Any`, `Max`
- Dirty marking and batched flush
- Incremental parent counters for `Sum` and `Any`
- Frame budget for large batches
- Directed subscriptions per node
- Reentrant-flush protection: nested `Flush` calls are deferred, never silently lose notifications
- Evaluator exception isolation: one failing evaluator does not drop the rest of the batch
- Server-authoritative nodes, snapshot and delta sync with changed-only snapshot apply
- Seen/new state with pluggable persistence, batch seen writes and a write-through PlayerPrefs cache
- Explicit initial-new policy: initial data can preserve seen state or mark new
- Separation of hierarchy red dots and dynamic content red dots
- Content-group notification coalescing and listener exception isolation
- Per-entity seen tracking with watermark, exact-set fallback and export/import
- Local `PlayerPrefs` and file-backed entity stores; no server required
- Configurable missing-seen policy for new devices ("show as new" or "hide existing")
- Aggregate helper that drives a hierarchy node and per-item content binders together
- Editor build validation and generated ID constants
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
2. Open `Assets/Demo/RedDotDemo.unity`.
3. Enter Play Mode.

The demo creates a runtime UI with:

- Mail / Weapon / Skill / Root red dots
- Add, clear and seen actions
- A 1000-leaf stress tree
- A `Stress 10000 updates` button
- Live flush time, processed node count and notification count

## Project Structure

```
Assets/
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

`Sum` is path-based. In a DAG, a node reachable through multiple paths is counted once per path, so a convergence point can double count. The validator emits a warning when a multi-parent node has a `Sum` ancestor. Use `Any` at the convergence point or restructure the graph if unique counting is required.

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

`Flush` is not reentrant. If a subscriber calls `Flush` while a flush is running, the inner call returns `0` and leaves its changes pending for the next flush. The outer dispatch buffers are never overwritten, so notifications are not silently lost.

### Initialization and New State

Data applied before the first `Flush` is treated as the initial baseline. It establishes counts and preserves the seen flags loaded from the seen store, but does not create new flags. This avoids re-marking already-seen items as new on every login.

Pass `markInitialCountsAsNew: true` to `Initialize` when initial counts should be treated as new. After the first `Flush`, count increases mark nodes as new as usual. Entries already queued for evaluation keep their initial status across frame-budget splits, so results do not depend on node ordering or `maxNodes`.

Apply login-time snapshots and evaluator registration before the first `Flush` if they should be treated as baseline. Data that arrives after the first `Flush` follows normal increase-based new semantics.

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

If the first evaluation should create new flags:

```csharp
system.Initialize(config, seenStore, markInitialCountsAsNew: true);
```

### Seen State

`SetSeen` accepts `includeChildren: true` to mark a subtree as seen. Node visits are deduplicated, so DAGs are traversed once per node. If the seen store implements `IRedDotSeenBatchStore`, the whole subtree is persisted in one call.

## Unity Usage

```csharp
RedDotUnityHost host = RedDotUnityHost.Create();
host.Initialize(configAsset, 2048);
```

`RedDotUnityHost` flushes in `LateUpdate`. The default frame budget is 2048 nodes. The `Mark Initial Counts As New` inspector field maps to the `markInitialCountsAsNew` initialization option.

Add `RedDotBinder` to a prefab:

- `nodeId`: red dot ID
- `target`: object shown or hidden
- `countText`: optional TMP count label

`RedDotContentBinder` re-subscribes when it is enabled again, so pooled or disabled list items do not lose updates. It also unbinds on destroy.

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

The group notifies list items to recompute their local content dots. The hierarchy only stores group-level counts. Reentrant `MarkDirty` calls are coalesced, and a listener exception does not prevent the other listeners from running.

## Backpack / Per-Entity Red Dots

Use `RedDotEntitySeenTracker` and `RedDotEntityBadgeGroup` when individual entities need red dots and an aggregate button must follow them. A typical backpack setup has a global `Backpack` node in the hierarchy and one local content badge per item row.

```csharp
// Local persistence; no network access.
IRedDotEntitySeenStore entityStore = new PlayerPrefsRedDotEntitySeenStore("rrt.entity.");
// Or, for larger state: new FileRedDotEntitySeenStore();

RedDotEntitySeenTracker tracker = new RedDotEntitySeenTracker(
    "backpack",
    entityStore,
    RedDotMissingSeenPolicy.HideNew);

RedDotEntityBadgeGroup backpack = new RedDotEntityBadgeGroup(
    RedDotUnityHost.System,
    RedDotIds.Backpack,
    tracker);

long[] itemUids = GetBackpackItemUids();
backpack.Initialize(itemUids);      // applies the missing policy once, updates Backpack
RedDotUnityHost.System.Flush();
```

Call `Initialize` once after loading the full list. Later list changes use `Refresh`; calling `Refresh` before `Initialize` throws so a partial list cannot accidentally establish the wrong baseline. The `Backpack` node count becomes the number of new items, so `Has` and parent aggregation follow automatically.

Each item row binds through the group's content group:

```csharp
long uid = item.Uid;
contentBinder.Bind(backpack.ContentGroup, () =>
{
    bool isNew = backpack.IsNew(uid);
    return new RedDotValue(isNew ? 1 : 0, isNew);
});
```

When a new item is acquired:

```csharp
backpack.Refresh(GetBackpackItemUids()); // new UID is new; Backpack count follows
RedDotUnityHost.System.Flush();
```

When the player opens one item or the whole backpack:

```csharp
backpack.MarkSeen(uid, itemUids);
// or mark the whole current list seen:
backpack.MarkAllSeen(itemUids);
RedDotUnityHost.System.Flush();
```

`MarkAllSeen` advances the watermark and compacts the persisted state. `MarkSeen` keeps an exact exception so individual reads work even when other items are still new.

### Server-Free and Cross-Device Behavior

The tracker and its default stores are local. No server is required, and the framework performs no network I/O. For cross-login on one device, the `PlayerPrefs` or file store is sufficient.

If the game already has a local save file, keep the entity state in that file instead of adding another store:

```csharp
// save
save.BackpackSeen = backpack.Tracker.ExportState().Serialize();

// load
backpack.Tracker.ImportState(RedDotEntitySeenState.Deserialize(save.BackpackSeen));
backpack.Initialize(GetBackpackItemUids());
```

If you have optional shared storage (platform cloud save, a backed-up file, or your own server), you can sync the serialized state:

```csharp
string payload = backpack.Tracker.ExportState().Serialize();
// store payload in optional shared storage; on another device:
RedDotEntitySeenState remote = RedDotEntitySeenState.Deserialize(payload);
backpack.Tracker.ImportState(remote);
backpack.Refresh(GetBackpackItemUids());
```

`IRedDotEntitySeenStore` can be implemented by `PlayerPrefs`, a file, a platform cloud-save API, or a server. The red dot system only depends on the interface.

The missing-seen policy applies only when a bucket has no initialized state, for example on a brand-new device with no synced state:

- `ShowNew`: all current items are treated as new.
- `HideNew`: all current items are treated as seen; only entities beyond the baseline watermark are new.

If synced state already exists, the policy is ignored and the synced state wins. If there is no state at all, the policy cannot distinguish old items from items acquired while the device had no state: `ShowNew` marks the whole current list new, while `HideNew` marks the whole current list seen. For precise per-item newness on a new device, sync a watermark or seen set from shared storage before calling `Initialize`, or provide per-item new flags.

Without any shared storage, each device keeps its own local state and exact cross-device memory is impossible. That is a data availability constraint, not a server dependency in the framework.

Entity ids must be positive and stable per item instance, not the item definition id. If a stack of the same item definition can contain multiple instances, give each instance a unique id (for example a server item uid) or use the aggregate backpack count instead of per-item dots. The watermark mode assumes monotonically increasing ids per bucket; if ids are not monotonic, construct the tracker with `useWatermark: false` to use exact seen/unseen sets instead.

## Editor Tools

```
Tools -> Red Dot -> Debug Window
Tools -> Red Dot -> Create Demo Scene
Tools -> Red Dot -> Validate Config Assets
Tools -> Red Dot -> Create Config Asset
Tools -> Red Dot -> Generate ID Constants
```

`RedDotBuildValidator` also validates every `RedDotConfigAsset` during player build preprocess and fails the build on errors. Warnings are logged but do not block the build.

`Generate ID Constants` writes `Assets/Generated/RedDotIds.g.cs` from the selected config asset (or the first config asset if none is selected). Use it instead of magic ints:

```csharp
using RedDotFramework.Generated;

system.SetCount(RedDotIds.Mail, 1);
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
PASS SetSeenDagVisitsOnce
PASS ReentrantFlushDeferred
PASS DiagnosticsDirtyCount
PASS InitialNewPolicyDefault
PASS InitialNewPolicyOptIn
PASS InitialNewPolicyBudget
PASS ServerInitialNewPolicy
PASS MultiParentSumWarning
PASS ServerSnapshotDiffsUnchanged
PASS ServerDeltaSkipsUnchanged
PASS EvaluatorExceptionIsolated
PASS ContentGroupCoalescesReentrant
PASS ContentGroupExceptionIsolated
PASS ContentGroupDetectsLoop
PASS EntitySeenHideNewPolicy
PASS EntitySeenShowNewPolicy
PASS EntitySeenExactMode
PASS EntitySeenWatermarkCompaction
PASS EntitySeenExportImport
PASS EntitySeenSerialize
PASS EntityBadgeAggregate
PASS EntityBadgeHideNewPolicy
PASS EntityBadgeRequiresInitialize
ALL PASSED
```

Unity EditMode tests:

```
Window -> General -> Test Runner -> EditMode
```

## Verification

- Unity 2022.3.30f1c1 scripts: all five assemblies compile with no `error CS`
- Unity EditMode test suite: 26 cases (run in the Unity Test Runner)
- Standalone core harness: 40 passed
- GitHub Actions workflow runs the harness on every push

## Benchmark

Environment: 10101 nodes, 100 groups × 100 leaves, 100000 updates, Release run.

| Metric | Result |
|---|---|
| SetCount loop | ~20-33 ms |
| Flush | ~13-24 ms |
| Total | ~33-57 ms |
| Allocation | ~2.6-2.7 MB |

Batching comparison for 5000 updates:

| Scenario | Time |
|---|---|
| Flush after every update | ~11-14 ms |
| Flush once at the end | ~7-10 ms |
| Improvement | ~1.4-1.9x |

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
- **Initial data preserves seen state by default**: login-time counts do not re-mark already-seen items as new unless explicitly configured
- **Seen traversal is deduplicated and batched**: DAG subtrees are visited once per node, and batch stores persist them in one call
- **Reentrant flush is deferred**: nested flush calls cannot corrupt the shared dispatch buffers
- **Evaluator errors are isolated**: a failing evaluator is reported after the rest of the batch has been processed and notified
- **Server snapshots apply only changes**: unchanged server nodes are not marked dirty
- **Content-group notifications coalesce**: reentrant `MarkDirty` calls run additional passes instead of recursing, and one bad listener does not stop the others
- **PlayerPrefs seen writes are cached**: redundant reads and writes are skipped
- **Per-entity seen state uses a watermark**: bulk "open backpack" operations compact to one watermark instead of storing every id
- **Cross-device sync is explicit**: the tracker state can be exported/imported or stored by a server-backed entity store
- **Build validation is mandatory**: invalid config assets fail player builds; ID constants are generated from the config

## Limitations

- Not thread-safe; designed for the Unity main thread
- `Max` aggregation walks direct children during flush
- `Sum` is path-based; multi-parent convergence can double count. The validator warns when a multi-parent node has a `Sum` ancestor.
- A frame-budgeted flush may update a parent one frame after its children
- Reentrant `Flush` calls are ignored and processed on the next flush
- Content-group notification rejects a listener feedback loop after 8 coalesced passes
- `ApplyServerSnapshot` diffs values, but still scans the server-node list
- `PlayerPrefsRedDotSeenStore.ClearCache` must be called after clearing PlayerPrefs externally
- Entity seen watermark mode assumes positive, monotonically increasing entity ids; use `useWatermark: false` otherwise
- Entity state is serialized as CSV; exact seen sets can grow if `MarkSeen` is used for many individual entities without compaction
- The framework is server-independent; exact cross-device state requires optional shared storage (platform cloud save, file backup, or a server)
- No network transport is included; server and cloud stores are optional implementations of `IRedDotEntitySeenStore`
- Use one tracker per bucket per process; it caches state in memory and `ImportState` replaces it
- Recreate the tracker and badge group when switching accounts or clearing user data
- `priority` is reserved for future multi-source display conflict rules
- The default seen store uses `PlayerPrefs`; cross-device state should use a server store

## Possible Extensions

- Generate the config from Excel or CSV
- Priority-based merge when multiple sources feed one entry
- Server protocol integration for snapshot and delta
- Per-entity seen state for list items
- Multi-context managers for multiple players, servers or modules
- Binder pooling for very long lists
- Runtime red dot tree snapshot export for production diagnostics

## License

MIT. See `LICENSE`.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using RedDotFramework;

internal static class Program
{
    private static int failures;

    private static int Main()
    {
        Run("SumAggregation", SumAggregation);
        Run("AnyAggregation", AnyAggregation);
        Run("MaxAggregation", MaxAggregation);
        Run("MultiParent", MultiParent);
        Run("EvaluatorBatching", EvaluatorBatching);
        Run("Notification", Notification);
        Run("NoNotificationWithoutChange", NoNotificationWithoutChange);
        Run("SeenState", SeenState);
        Run("SeenPersistence", SeenPersistence);
        Run("ServerAuthority", ServerAuthority);
        Run("FrameBudget", FrameBudget);
        Run("ValidationDuplicate", ValidationDuplicate);
        Run("ValidationMissingParent", ValidationMissingParent);
        Run("ValidationCycle", ValidationCycle);
        Run("ContentGroup", ContentGroup);
        Run("SetSeenDagVisitsOnce", SetSeenDagVisitsOnce);
        Run("SetSeenFallbackStore", SetSeenFallbackStore);
        Run("ReentrantFlushDeferred", ReentrantFlushDeferred);
        Run("DiagnosticsDirtyCount", DiagnosticsDirtyCount);
        Run("InitialNewPolicyDefault", InitialNewPolicyDefault);
        Run("InitialNewPolicyOptIn", InitialNewPolicyOptIn);
        Run("InitialNewPolicyBudget", InitialNewPolicyBudget);
        Run("ServerInitialNewPolicy", ServerInitialNewPolicy);
        Run("MultiParentSumWarning", MultiParentSumWarning);
        Run("MultiParentAnyNoWarning", MultiParentAnyNoWarning);
        Run("ServerSnapshotDiffsUnchanged", ServerSnapshotDiffsUnchanged);
        Run("ServerDeltaSkipsUnchanged", ServerDeltaSkipsUnchanged);
        Run("EvaluatorExceptionIsolated", EvaluatorExceptionIsolated);
        Run("ContentGroupCoalescesReentrant", ContentGroupCoalescesReentrant);
        Run("ContentGroupExceptionIsolated", ContentGroupExceptionIsolated);
        Run("ContentGroupDetectsLoop", ContentGroupDetectsLoop);
        Run("EntitySeenHideNewPolicy", EntitySeenHideNewPolicy);
        Run("EntitySeenShowNewPolicy", EntitySeenShowNewPolicy);
        Run("EntitySeenExactMode", EntitySeenExactMode);
        Run("EntitySeenWatermarkCompaction", EntitySeenWatermarkCompaction);
        Run("EntitySeenExportImport", EntitySeenExportImport);
        Run("EntitySeenSerialize", EntitySeenSerialize);
        Run("EntityBadgeAggregate", EntityBadgeAggregate);
        Run("EntityBadgeHideNewPolicy", EntityBadgeHideNewPolicy);
        Run("EntityBadgeRequiresInitialize", EntityBadgeRequiresInitialize);

        Benchmark();

        Console.WriteLine(failures == 0 ? "ALL PASSED" : $"{failures} FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void Run(string name, Action test)
    {
        try
        {
            test();
            Console.WriteLine($"PASS {name}");
        }
        catch (Exception exception)
        {
            failures++;
            Console.WriteLine($"FAIL {name}: {exception.Message}");
        }
    }

    private static void SumAggregation()
    {
        RedDotSystem system = CreateSystem(new RedDotConfig()
            .Add(new RedDotNodeDefinition(1).WithAggregation(RedDotAggregation.Sum))
            .Add(new RedDotNodeDefinition(2).WithParents(1))
            .Add(new RedDotNodeDefinition(3).WithParents(1)));

        system.SetCount(2, 3);
        system.SetCount(3, 4);
        system.Flush();

        AssertEqual(7, system.GetCount(1), "sum parent");
        AssertEqual(3, system.GetCount(2), "sum child 2");
        AssertEqual(4, system.GetCount(3), "sum child 3");
    }

    private static void AnyAggregation()
    {
        RedDotSystem system = CreateSystem(new RedDotConfig()
            .Add(new RedDotNodeDefinition(1).WithAggregation(RedDotAggregation.Any))
            .Add(new RedDotNodeDefinition(2).WithParents(1)));

        system.SetCount(2, 9);
        system.Flush();

        AssertEqual(1, system.GetCount(1), "any parent");
        AssertTrue(system.Has(1), "any has");
    }

    private static void MaxAggregation()
    {
        RedDotSystem system = CreateSystem(new RedDotConfig()
            .Add(new RedDotNodeDefinition(1).WithAggregation(RedDotAggregation.Max))
            .Add(new RedDotNodeDefinition(2).WithParents(1))
            .Add(new RedDotNodeDefinition(3).WithParents(1)));

        system.SetCount(2, 2);
        system.SetCount(3, 7);
        system.Flush();
        AssertEqual(7, system.GetCount(1), "max initial");

        system.SetCount(2, 10);
        system.Flush();
        AssertEqual(10, system.GetCount(1), "max increased");

        system.SetCount(3, 1);
        system.Flush();
        AssertEqual(10, system.GetCount(1), "max after decrease");
    }

    private static void MultiParent()
    {
        RedDotSystem system = CreateSystem(new RedDotConfig()
            .Add(new RedDotNodeDefinition(1))
            .Add(new RedDotNodeDefinition(2))
            .Add(new RedDotNodeDefinition(3).WithParents(1, 2))
            .Add(new RedDotNodeDefinition(4).WithParents(1)));

        system.SetCount(3, 2);
        system.Flush();
        AssertEqual(2, system.GetCount(1), "multi parent 1");
        AssertEqual(2, system.GetCount(2), "multi parent 2");

        system.SetCount(4, 3);
        system.Flush();
        AssertEqual(5, system.GetCount(1), "multi parent 1 after sibling");
        AssertEqual(2, system.GetCount(2), "multi parent 2 after sibling");
    }

    private static void EvaluatorBatching()
    {
        RedDotSystem system = CreateSystem(new RedDotConfig()
            .Add(new RedDotNodeDefinition(1))
            .Add(new RedDotNodeDefinition(2).WithParents(1)));

        int calls = 0;
        system.RegisterEvaluator(2, () =>
        {
            calls++;
            return 5;
        });

        system.MarkDirty(2);
        system.MarkDirty(2);
        system.MarkDirty(2);
        system.Flush();

        AssertEqual(1, calls, "evaluator call count");
        AssertEqual(5, system.GetCount(1), "evaluator parent");
    }

    private static void Notification()
    {
        RedDotSystem system = CreateSystem(new RedDotConfig()
            .Add(new RedDotNodeDefinition(1))
            .Add(new RedDotNodeDefinition(2).WithParents(1)));

        int parentCalls = 0;
        int childCalls = 0;
        RedDotValue parentValue = RedDotValue.Empty;
        system.Subscribe(1, value =>
        {
            parentCalls++;
            parentValue = value;
        });
        system.Subscribe(2, _ => childCalls++);

        system.SetCount(2, 3);
        system.Flush();

        AssertEqual(1, parentCalls, "parent notify count");
        AssertEqual(1, childCalls, "child notify count");
        AssertEqual(3, parentValue.Count, "parent notify value");
    }

    private static void NoNotificationWithoutChange()
    {
        RedDotSystem system = CreateSystem(new RedDotConfig()
            .Add(new RedDotNodeDefinition(1))
            .Add(new RedDotNodeDefinition(2).WithParents(1)));

        system.SetCount(2, 3);
        system.Flush();

        int calls = 0;
        system.Subscribe(1, _ => calls++);
        system.SetCount(2, 3);
        system.Flush();

        AssertEqual(0, calls, "unchanged notify count");
    }

    private static void SeenState()
    {
        RedDotSystem system = CreateSystem(new RedDotConfig()
            .Add(new RedDotNodeDefinition(1))
            .Add(new RedDotNodeDefinition(2).WithParents(1)));

        system.Flush();
        system.SetCount(2, 1);
        system.Flush();
        AssertTrue(system.GetValue(2).IsNew, "new after count");
        AssertTrue(system.GetValue(1).IsNew, "parent new after child");

        system.SetSeen(2, true);
        system.Flush();
        AssertFalse(system.GetValue(2).IsNew, "not new after seen");
        AssertFalse(system.GetValue(1).IsNew, "parent not new after seen");

        system.SetCount(2, 2);
        system.Flush();
        AssertTrue(system.GetValue(2).IsNew, "new after increase");
    }

    private static void SeenPersistence()
    {
        InMemoryRedDotSeenStore store = new InMemoryRedDotSeenStore();
        RedDotConfig config = new RedDotConfig()
            .Add(new RedDotNodeDefinition(1))
            .Add(new RedDotNodeDefinition(2).WithParents(1));

        RedDotSystem first = new RedDotSystem();
        first.Initialize(config, store);
        first.Flush();
        first.SetCount(2, 1);
        first.Flush();
        first.SetSeen(2, true);
        first.Flush();

        RedDotSystem second = new RedDotSystem();
        second.Initialize(config, store);
        AssertFalse(second.GetValue(2).IsNew, "new persisted after reload");
    }

    private static void ServerAuthority()
    {
        RedDotSystem system = CreateSystem(new RedDotConfig()
            .Add(new RedDotNodeDefinition(1))
            .Add(new RedDotNodeDefinition(2).WithParents(1).WithAuthority(RedDotAuthority.Server)));

        AssertFalse(system.SetCount(2, 5), "local write rejected");
        AssertTrue(system.ApplyServerDelta(2, 5), "server delta applied");
        system.Flush();
        AssertEqual(5, system.GetCount(1), "server parent count");

        Dictionary<RedDotId, int> snapshot = new Dictionary<RedDotId, int>
        {
            { new RedDotId(2), 2 },
        };
        system.ApplyServerSnapshot(snapshot);
        system.Flush();
        AssertEqual(2, system.GetCount(1), "server snapshot count");
    }

    private static void FrameBudget()
    {
        RedDotConfig config = new RedDotConfig();
        config.Add(new RedDotNodeDefinition(1));
        for (int i = 0; i < 10; i++)
        {
            config.Add(new RedDotNodeDefinition(100 + i).WithParents(1));
            config.Add(new RedDotNodeDefinition(1000 + i).WithParents(100 + i));
        }

        RedDotSystem system = CreateSystem(config);
        for (int i = 0; i < 10; i++)
        {
            system.SetCount(1000 + i, i + 1);
        }

        system.Flush(4);
        AssertTrue(system.GetCount(1) < 55, "budget partial update");
        for (int i = 0; i < 10; i++)
        {
            system.Flush(4);
        }

        AssertEqual(55, system.GetCount(1), "budget final count");
    }

    private static void ValidationDuplicate()
    {
        RedDotConfig config = new RedDotConfig()
            .Add(new RedDotNodeDefinition(1))
            .Add(new RedDotNodeDefinition(1));

        RedDotValidationResult result = RedDotConfigValidator.Validate(config);
        AssertFalse(result.IsValid, "duplicate invalid");
    }

    private static void ValidationMissingParent()
    {
        RedDotConfig config = new RedDotConfig()
            .Add(new RedDotNodeDefinition(1))
            .Add(new RedDotNodeDefinition(2).WithParents(99));

        RedDotValidationResult result = RedDotConfigValidator.Validate(config);
        AssertFalse(result.IsValid, "missing parent invalid");
    }

    private static void ValidationCycle()
    {
        RedDotConfig config = new RedDotConfig()
            .Add(new RedDotNodeDefinition(1).WithParents(2))
            .Add(new RedDotNodeDefinition(2).WithParents(1));

        RedDotValidationResult result = RedDotConfigValidator.Validate(config);
        AssertFalse(result.IsValid, "cycle invalid");
    }

    private static void ContentGroup()
    {
        RedDotContentGroup group = new RedDotContentGroup();
        int calls = 0;
        group.Subscribe(() => calls++);
        group.MarkDirty();
        group.MarkDirty();
        AssertEqual(2, calls, "content group calls");
        AssertEqual(2, group.Version, "content group version");
    }

    private static void SetSeenDagVisitsOnce()
    {
        RedDotConfig config = new RedDotConfig()
            .Add(new RedDotNodeDefinition(1))
            .Add(new RedDotNodeDefinition(2).WithParents(1))
            .Add(new RedDotNodeDefinition(3).WithParents(1))
            .Add(new RedDotNodeDefinition(4).WithParents(2, 3));

        CountingSeenStore store = new CountingSeenStore();
        RedDotSystem system = CreateSystem(config, store);
        store.BatchCalls = 0;
        store.BatchIds = 0;
        store.SetCalls = 0;

        AssertTrue(system.SetSeen(1, true), "set seen diamond");
        AssertEqual(1, store.BatchCalls, "diamond batch calls");
        AssertEqual(4, store.BatchIds, "diamond visited nodes");
        AssertEqual(0, store.SetCalls, "diamond single writes");

        RedDotConfig chain = new RedDotConfig();
        chain.Add(new RedDotNodeDefinition(1));
        for (int i = 2; i <= 30; i++)
        {
            chain.Add(new RedDotNodeDefinition(i).WithParents(i - 1, i >= 3 ? i - 2 : 1));
        }

        CountingSeenStore chainStore = new CountingSeenStore();
        RedDotSystem chainSystem = CreateSystem(chain, chainStore);
        chainStore.BatchCalls = 0;
        chainStore.BatchIds = 0;
        chainStore.SetCalls = 0;

        AssertTrue(chainSystem.SetSeen(1, true), "set seen chain");
        AssertEqual(1, chainStore.BatchCalls, "chain batch calls");
        AssertEqual(30, chainStore.BatchIds, "chain visited nodes");
    }

    private static void SetSeenFallbackStore()
    {
        RedDotConfig config = new RedDotConfig()
            .Add(new RedDotNodeDefinition(1))
            .Add(new RedDotNodeDefinition(2).WithParents(1))
            .Add(new RedDotNodeDefinition(3).WithParents(1))
            .Add(new RedDotNodeDefinition(4).WithParents(2, 3));

        SingleOnlySeenStore store = new SingleOnlySeenStore();
        RedDotSystem system = CreateSystem(config, store);
        store.SetCalls = 0;

        AssertTrue(system.SetSeen(1, true), "set seen fallback");
        AssertEqual(4, store.SetCalls, "fallback single writes");
    }

    private static void ReentrantFlushDeferred()
    {
        RedDotSystem system = CreateSystem(new RedDotConfig()
            .Add(new RedDotNodeDefinition(2))
            .Add(new RedDotNodeDefinition(3))
            .Add(new RedDotNodeDefinition(4)));

        int innerResult = -1;
        int secondCalls = 0;
        int thirdCalls = 0;
        int fourthCalls = 0;

        system.Subscribe(2, _ =>
        {
            system.SetCount(4, 9);
            innerResult = system.Flush();
        });
        system.Subscribe(2, _ => secondCalls++);
        system.Subscribe(3, _ => thirdCalls++);
        system.Subscribe(4, _ => fourthCalls++);

        system.SetCount(2, 1);
        system.SetCount(3, 1);
        system.Flush();

        AssertEqual(0, innerResult, "reentrant flush result");
        AssertEqual(1, secondCalls, "second subscriber survives");
        AssertEqual(1, thirdCalls, "sibling subscriber survives");
        AssertEqual(0, fourthCalls, "inner change deferred");
        AssertEqual(0, system.GetCount(4), "inner value deferred");
        AssertEqual(1, system.Diagnostics.DirtyCount, "deferred pending count");

        system.Flush();
        AssertEqual(1, fourthCalls, "inner change flushed later");
        AssertEqual(9, system.GetCount(4), "inner value flushed later");
    }

    private static void DiagnosticsDirtyCount()
    {
        RedDotSystem system = CreateSystem(new RedDotConfig()
            .Add(new RedDotNodeDefinition(1))
            .Add(new RedDotNodeDefinition(2).WithParents(1)));

        AssertEqual(0, system.Diagnostics.DirtyCount, "initial dirty count");
        system.SetCount(2, 1);
        AssertEqual(1, system.Diagnostics.DirtyCount, "dirty count after set");
        system.Flush();
        AssertEqual(0, system.Diagnostics.DirtyCount, "dirty count after flush");

        system.SetCount(2, 2);
        system.SetCount(2, 3);
        AssertEqual(1, system.Diagnostics.DirtyCount, "dirty count collapses");
    }

    private static void InitialNewPolicyDefault()
    {
        RedDotSystem system = CreateSystem(new RedDotConfig()
            .Add(new RedDotNodeDefinition(1))
            .Add(new RedDotNodeDefinition(2).WithParents(1)));

        system.RegisterEvaluator(2, () => 1);
        system.Flush();

        AssertEqual(1, system.GetCount(2), "default initial count");
        AssertFalse(system.GetValue(2).IsNew, "default initial child not new");
        AssertFalse(system.GetValue(1).IsNew, "default initial parent not new");

        system.SetCount(2, 2);
        system.Flush();
        AssertTrue(system.GetValue(2).IsNew, "default later increase new");
    }

    private static void InitialNewPolicyOptIn()
    {
        RedDotSystem system = CreateSystem(new RedDotConfig()
            .Add(new RedDotNodeDefinition(1))
            .Add(new RedDotNodeDefinition(2).WithParents(1)), null, true);

        system.RegisterEvaluator(2, () => 1);
        system.Flush();

        AssertEqual(1, system.GetCount(2), "opt-in initial count");
        AssertTrue(system.GetValue(2).IsNew, "opt-in initial child new");
        AssertTrue(system.GetValue(1).IsNew, "opt-in initial parent new");
    }

    private static void InitialNewPolicyBudget()
    {
        RedDotConfig config = new RedDotConfig();
        config.Add(new RedDotNodeDefinition(1));
        for (int i = 0; i < 4; i++)
        {
            config.Add(new RedDotNodeDefinition(10 + i).WithParents(1));
        }

        RedDotSystem defaultSystem = CreateSystem(config);
        for (int i = 0; i < 4; i++)
        {
            int id = 10 + i;
            defaultSystem.RegisterEvaluator(id, () => 1);
        }

        defaultSystem.Flush(2);
        defaultSystem.Flush(2);
        defaultSystem.Flush(2);
        for (int i = 0; i < 4; i++)
        {
            AssertFalse(defaultSystem.GetValue(10 + i).IsNew, "budget default child not new " + i);
        }

        AssertFalse(defaultSystem.GetValue(1).IsNew, "budget default parent not new");

        RedDotSystem optInSystem = CreateSystem(config, null, true);
        for (int i = 0; i < 4; i++)
        {
            int id = 10 + i;
            optInSystem.RegisterEvaluator(id, () => 1);
        }

        optInSystem.Flush(2);
        optInSystem.Flush(2);
        optInSystem.Flush(2);
        for (int i = 0; i < 4; i++)
        {
            AssertTrue(optInSystem.GetValue(10 + i).IsNew, "budget opt-in child new " + i);
        }

        AssertTrue(optInSystem.GetValue(1).IsNew, "budget opt-in parent new");
    }

    private static void ServerInitialNewPolicy()
    {
        RedDotConfig config = new RedDotConfig()
            .Add(new RedDotNodeDefinition(1))
            .Add(new RedDotNodeDefinition(2).WithParents(1).WithAuthority(RedDotAuthority.Server));

        RedDotSystem system = CreateSystem(config);
        system.ApplyServerDelta(2, 5);
        system.Flush();

        AssertEqual(5, system.GetCount(1), "server initial count");
        AssertFalse(system.GetValue(2).IsNew, "server initial not new by default");

        system.ApplyServerDelta(2, 6);
        system.Flush();
        AssertTrue(system.GetValue(2).IsNew, "server later increase new");
    }

    private static void MultiParentSumWarning()
    {
        RedDotConfig config = new RedDotConfig()
            .Add(new RedDotNodeDefinition(1).WithAggregation(RedDotAggregation.Sum))
            .Add(new RedDotNodeDefinition(2).WithParents(1).WithAggregation(RedDotAggregation.Any))
            .Add(new RedDotNodeDefinition(3).WithParents(1).WithAggregation(RedDotAggregation.Any))
            .Add(new RedDotNodeDefinition(4).WithParents(2, 3));

        RedDotValidationResult result = RedDotConfigValidator.Validate(config);
        AssertTrue(result.IsValid, "multi parent sum valid");
        AssertTrue(result.HasWarnings, "multi parent sum warning");
    }

    private static void MultiParentAnyNoWarning()
    {
        RedDotConfig config = new RedDotConfig()
            .Add(new RedDotNodeDefinition(1).WithAggregation(RedDotAggregation.Any))
            .Add(new RedDotNodeDefinition(2).WithParents(1).WithAggregation(RedDotAggregation.Any))
            .Add(new RedDotNodeDefinition(3).WithParents(1).WithAggregation(RedDotAggregation.Any))
            .Add(new RedDotNodeDefinition(4).WithParents(2, 3));

        RedDotValidationResult result = RedDotConfigValidator.Validate(config);
        AssertTrue(result.IsValid, "multi parent any valid");
        AssertFalse(result.HasWarnings, "multi parent any warning");
    }

    private static void ServerSnapshotDiffsUnchanged()
    {
        RedDotConfig config = new RedDotConfig()
            .Add(new RedDotNodeDefinition(1).WithAuthority(RedDotAuthority.Server))
            .Add(new RedDotNodeDefinition(2).WithAuthority(RedDotAuthority.Server))
            .Add(new RedDotNodeDefinition(3));

        RedDotSystem system = CreateSystem(config);
        Dictionary<RedDotId, int> snapshot = new Dictionary<RedDotId, int>
        {
            { new RedDotId(1), 5 },
            { new RedDotId(2), 2 },
        };

        AssertEqual(2, system.ApplyServerSnapshot(snapshot), "first snapshot applied");
        system.Flush();

        AssertEqual(0, system.ApplyServerSnapshot(snapshot), "identical snapshot applied");
        AssertEqual(0, system.Diagnostics.DirtyCount, "identical snapshot dirty");
        AssertEqual(0, system.Flush(), "identical snapshot processed");

        snapshot[new RedDotId(1)] = 6;
        AssertEqual(1, system.ApplyServerSnapshot(snapshot), "changed snapshot applied");
        AssertEqual(1, system.Diagnostics.DirtyCount, "changed snapshot dirty");
        system.Flush();
        AssertEqual(6, system.GetCount(1), "changed snapshot value");
    }

    private static void ServerDeltaSkipsUnchanged()
    {
        RedDotSystem system = CreateSystem(new RedDotConfig()
            .Add(new RedDotNodeDefinition(1))
            .Add(new RedDotNodeDefinition(2).WithParents(1).WithAuthority(RedDotAuthority.Server)));

        AssertTrue(system.ApplyServerDelta(2, 5), "initial delta accepted");
        system.Flush();
        AssertEqual(0, system.Diagnostics.DirtyCount, "delta flushed dirty");

        AssertTrue(system.ApplyServerDelta(2, 5), "unchanged delta accepted");
        AssertEqual(0, system.Diagnostics.DirtyCount, "unchanged delta dirty");
        AssertEqual(0, system.Flush(), "unchanged delta processed");

        AssertTrue(system.ApplyServerDelta(2, 6), "changed delta accepted");
        AssertEqual(1, system.Diagnostics.DirtyCount, "changed delta dirty");
    }

    private static void EvaluatorExceptionIsolated()
    {
        RedDotSystem system = CreateSystem(new RedDotConfig()
            .Add(new RedDotNodeDefinition(1))
            .Add(new RedDotNodeDefinition(2).WithParents(1))
            .Add(new RedDotNodeDefinition(3).WithParents(1)));

        system.RegisterEvaluator(2, () => { throw new InvalidOperationException("boom"); });
        system.RegisterEvaluator(3, () => 4);
        system.MarkDirty(2);
        system.MarkDirty(3);

        AssertThrows<InvalidOperationException>(() => system.Flush(), "evaluator exception");
        AssertEqual(4, system.GetCount(3), "good evaluator applied");
        AssertEqual(4, system.GetCount(1), "parent updated after evaluator error");
    }

    private static void ContentGroupCoalescesReentrant()
    {
        RedDotContentGroup group = new RedDotContentGroup();
        int calls = 0;
        group.Subscribe(() =>
        {
            calls++;
            if (calls == 1)
            {
                group.MarkDirty();
            }
        });

        group.MarkDirty();
        AssertEqual(2, calls, "coalesced reentrant calls");
        AssertEqual(2, group.Version, "coalesced reentrant version");
    }

    private static void ContentGroupExceptionIsolated()
    {
        RedDotContentGroup group = new RedDotContentGroup();
        int secondCalls = 0;
        group.Subscribe(() => { throw new InvalidOperationException("listener"); });
        group.Subscribe(() => secondCalls++);

        AssertThrows<InvalidOperationException>(() => group.MarkDirty(), "content listener exception");
        AssertEqual(1, secondCalls, "second listener still called");
    }

    private static void ContentGroupDetectsLoop()
    {
        RedDotContentGroup group = new RedDotContentGroup();
        int calls = 0;
        group.Subscribe(() =>
        {
            calls++;
            group.MarkDirty();
        });

        AssertThrows<RedDotException>(() => group.MarkDirty(), "content loop detected");
        AssertTrue(calls > 1, "content loop passes");
    }

    private static void EntitySeenHideNewPolicy()
    {
        InMemoryRedDotEntitySeenStore store = new InMemoryRedDotEntitySeenStore();
        RedDotEntitySeenTracker tracker = new RedDotEntitySeenTracker("backpack", store, RedDotMissingSeenPolicy.HideNew);
        long[] items = { 101, 102, 103 };

        tracker.InitializeBaseline(items);
        AssertFalse(tracker.IsNew(101), "hide baseline 101");
        AssertFalse(tracker.IsNew(102), "hide baseline 102");
        AssertFalse(tracker.IsNew(103), "hide baseline 103");
        AssertTrue(tracker.IsNew(104), "hide new item");

        tracker.MarkSeen(104);
        AssertFalse(tracker.IsNew(104), "hide marked item");

        RedDotEntitySeenTracker reloaded = new RedDotEntitySeenTracker("backpack", store, RedDotMissingSeenPolicy.HideNew);
        AssertFalse(reloaded.IsNew(101), "hide reload 101");
        AssertFalse(reloaded.IsNew(104), "hide reload 104");
        AssertTrue(reloaded.IsNew(105), "hide reload new");
    }

    private static void EntitySeenShowNewPolicy()
    {
        InMemoryRedDotEntitySeenStore store = new InMemoryRedDotEntitySeenStore();
        RedDotEntitySeenTracker tracker = new RedDotEntitySeenTracker("backpack", store, RedDotMissingSeenPolicy.ShowNew);
        long[] items = { 101, 102 };

        tracker.InitializeBaseline(items);
        AssertTrue(tracker.IsNew(101), "show baseline 101");
        AssertTrue(tracker.IsNew(102), "show baseline 102");

        tracker.MarkSeen(101);
        AssertFalse(tracker.IsNew(101), "show marked 101");
        AssertTrue(tracker.IsNew(102), "show unmarked 102");

        RedDotEntitySeenTracker reloaded = new RedDotEntitySeenTracker("backpack", store, RedDotMissingSeenPolicy.ShowNew);
        AssertFalse(reloaded.IsNew(101), "show reload 101");
        AssertTrue(reloaded.IsNew(102), "show reload 102");
        AssertTrue(reloaded.IsNew(103), "show reload new");
    }

    private static void EntitySeenExactMode()
    {
        InMemoryRedDotEntitySeenStore store = new InMemoryRedDotEntitySeenStore();
        RedDotEntitySeenTracker tracker = new RedDotEntitySeenTracker(
            "backpack", store, RedDotMissingSeenPolicy.HideNew, useWatermark: false);
        long[] items = { 500, 100, 300 };

        tracker.InitializeBaseline(items);
        AssertFalse(tracker.IsNew(100), "exact hide 100");
        AssertFalse(tracker.IsNew(300), "exact hide 300");
        AssertFalse(tracker.IsNew(500), "exact hide 500");
        AssertTrue(tracker.IsNew(200), "exact hide new 200");

        tracker.MarkSeen(200);
        AssertFalse(tracker.IsNew(200), "exact marked 200");

        InMemoryRedDotEntitySeenStore showStore = new InMemoryRedDotEntitySeenStore();
        RedDotEntitySeenTracker showTracker = new RedDotEntitySeenTracker(
            "backpack", showStore, RedDotMissingSeenPolicy.ShowNew, useWatermark: false);
        long[] showItems = { 500, 100 };
        showTracker.InitializeBaseline(showItems);
        AssertTrue(showTracker.IsNew(100), "exact show 100");
        AssertTrue(showTracker.IsNew(500), "exact show 500");

        showTracker.MarkSeen(100);
        AssertFalse(showTracker.IsNew(100), "exact show marked 100");
        AssertTrue(showTracker.IsNew(200), "exact show new 200");

        showTracker.MarkAllSeen(showItems);
        AssertFalse(showTracker.IsNew(500), "exact show all seen 500");
        AssertTrue(showTracker.IsNew(200), "exact show all seen new 200");
    }

    private static void EntitySeenWatermarkCompaction()
    {
        InMemoryRedDotEntitySeenStore store = new InMemoryRedDotEntitySeenStore();
        RedDotEntitySeenTracker tracker = new RedDotEntitySeenTracker("backpack", store, RedDotMissingSeenPolicy.ShowNew);
        long[] items = { 101, 102, 103, 104, 105 };

        tracker.InitializeBaseline(items);
        tracker.MarkAllSeen(items);

        RedDotEntitySeenState state = tracker.ExportState();
        AssertEqual(105, (int)state.Watermark, "compaction watermark");
        AssertEqual(0, state.Seen.Count, "compaction seen count");
        AssertEqual(0, state.Unseen.Count, "compaction unseen count");
        AssertFalse(tracker.IsNew(105), "compaction 105 seen");
        AssertTrue(tracker.IsNew(106), "compaction 106 new");

        tracker.MarkUnseen(103);
        AssertTrue(tracker.IsNew(103), "compaction unseen override");
        AssertTrue(tracker.ExportState().Unseen.Contains(103), "compaction unseen persisted");

        tracker.MarkSeen(103);
        AssertFalse(tracker.IsNew(103), "compaction seen override");
    }

    private static void EntitySeenExportImport()
    {
        InMemoryRedDotEntitySeenStore firstStore = new InMemoryRedDotEntitySeenStore();
        RedDotEntitySeenTracker first = new RedDotEntitySeenTracker("backpack", firstStore, RedDotMissingSeenPolicy.ShowNew);
        long[] items = { 101, 102 };
        first.InitializeBaseline(items);
        first.MarkSeen(101);

        string payload = first.ExportState().Serialize();
        RedDotEntitySeenState restored = RedDotEntitySeenState.Deserialize(payload);
        AssertTrue(restored != null, "export import deserialize");

        InMemoryRedDotEntitySeenStore secondStore = new InMemoryRedDotEntitySeenStore();
        RedDotEntitySeenTracker second = new RedDotEntitySeenTracker("backpack", secondStore, RedDotMissingSeenPolicy.HideNew);
        second.ImportState(restored);
        AssertFalse(second.IsNew(101), "import seen 101");
        AssertTrue(second.IsNew(102), "import new 102");
        AssertTrue(second.IsNew(103), "import new 103");
    }

    private static void EntitySeenSerialize()
    {
        RedDotEntitySeenState state = new RedDotEntitySeenState
        {
            Initialized = true,
            Watermark = 100,
        };
        state.Seen.Add(110);
        state.Unseen.Add(90);

        RedDotEntitySeenState copy = RedDotEntitySeenState.Deserialize(state.Serialize());
        AssertTrue(copy != null, "serialize copy");
        AssertTrue(copy.Initialized, "serialize initialized");
        AssertEqual(100, (int)copy.Watermark, "serialize watermark");
        AssertTrue(copy.Seen.Contains(110), "serialize seen");
        AssertTrue(copy.Unseen.Contains(90), "serialize unseen");
        AssertTrue(RedDotEntitySeenState.Deserialize(string.Empty) == null, "serialize empty");
        AssertTrue(RedDotEntitySeenState.Deserialize("bad") == null, "serialize bad");
    }

    private static void EntityBadgeAggregate()
    {
        RedDotConfig config = new RedDotConfig()
            .Add(new RedDotNodeDefinition(1).WithAggregation(RedDotAggregation.Sum))
            .Add(new RedDotNodeDefinition(2).WithParents(1));
        RedDotSystem system = CreateSystem(config);

        InMemoryRedDotEntitySeenStore store = new InMemoryRedDotEntitySeenStore();
        RedDotEntitySeenTracker tracker = new RedDotEntitySeenTracker("backpack", store, RedDotMissingSeenPolicy.ShowNew);
        RedDotEntityBadgeGroup badge = new RedDotEntityBadgeGroup(system, 2, tracker);
        int groupCalls = 0;
        badge.ContentGroup.Subscribe(() => groupCalls++);

        long[] items = { 101, 102 };
        badge.Initialize(items);
        system.Flush();
        AssertEqual(2, system.GetCount(2), "badge initial count");
        AssertEqual(2, system.GetCount(1), "badge initial root");
        AssertEqual(1, groupCalls, "badge initial content refresh");

        badge.MarkSeen(101, items);
        system.Flush();
        AssertEqual(1, system.GetCount(2), "badge after seen count");
        AssertEqual(1, system.GetCount(1), "badge after seen root");
        AssertEqual(2, groupCalls, "badge after seen content refresh");

        badge.MarkAllSeen(items);
        system.Flush();
        AssertEqual(0, system.GetCount(2), "badge all seen count");
        AssertEqual(0, system.GetCount(1), "badge all seen root");

        long[] moreItems = { 101, 102, 103 };
        badge.Refresh(moreItems);
        system.Flush();
        AssertTrue(badge.IsNew(103), "badge new item state");
        AssertEqual(1, system.GetCount(2), "badge new item count");
        AssertEqual(1, system.GetCount(1), "badge new item root");
        AssertEqual(4, groupCalls, "badge refresh content calls");
    }

    private static void EntityBadgeHideNewPolicy()
    {
        RedDotConfig config = new RedDotConfig()
            .Add(new RedDotNodeDefinition(1))
            .Add(new RedDotNodeDefinition(2).WithParents(1));
        RedDotSystem system = CreateSystem(config);

        InMemoryRedDotEntitySeenStore store = new InMemoryRedDotEntitySeenStore();
        RedDotEntitySeenTracker tracker = new RedDotEntitySeenTracker("backpack", store, RedDotMissingSeenPolicy.HideNew);
        RedDotEntityBadgeGroup badge = new RedDotEntityBadgeGroup(system, 2, tracker);

        long[] items = { 101, 102 };
        badge.Initialize(items);
        system.Flush();
        AssertEqual(0, system.GetCount(2), "hidden baseline count");
        AssertEqual(0, system.GetCount(1), "hidden baseline root");

        long[] moreItems = { 101, 102, 103 };
        badge.Refresh(moreItems);
        system.Flush();
        AssertTrue(badge.IsNew(103), "hidden new item state");
        AssertEqual(1, system.GetCount(2), "hidden new item count");
        AssertEqual(1, system.GetCount(1), "hidden new item root");
    }

    private static void EntityBadgeRequiresInitialize()
    {
        RedDotConfig config = new RedDotConfig()
            .Add(new RedDotNodeDefinition(1))
            .Add(new RedDotNodeDefinition(2).WithParents(1));
        RedDotSystem system = CreateSystem(config);

        InMemoryRedDotEntitySeenStore store = new InMemoryRedDotEntitySeenStore();
        RedDotEntitySeenTracker tracker = new RedDotEntitySeenTracker("backpack", store, RedDotMissingSeenPolicy.ShowNew);
        RedDotEntityBadgeGroup badge = new RedDotEntityBadgeGroup(system, 2, tracker);

        AssertThrows<RedDotException>(() => badge.Refresh(new long[] { 101 }), "badge requires initialize");
    }

    private static void AssertThrows<T>(Action action, string name) where T : Exception
    {
        try
        {
            action();
        }
        catch (T)
        {
            return;
        }
        catch (Exception exception)
        {
            throw new Exception($"{name}: expected {typeof(T).Name}, got {exception.GetType().Name}");
        }

        throw new Exception($"{name}: expected {typeof(T).Name}, no exception");
    }

    private sealed class CountingSeenStore : IRedDotSeenBatchStore
    {
        public int GetCalls;
        public int SetCalls;
        public int BatchCalls;
        public int BatchIds;

        public bool GetNew(RedDotId id)
        {
            GetCalls++;
            return false;
        }

        public void SetNew(RedDotId id, bool isNew)
        {
            SetCalls++;
        }

        public void SetNewBatch(IReadOnlyList<RedDotId> ids, bool isNew)
        {
            BatchCalls++;
            BatchIds += ids.Count;
        }
    }

    private sealed class SingleOnlySeenStore : IRedDotSeenStore
    {
        public int SetCalls;

        public bool GetNew(RedDotId id)
        {
            return false;
        }

        public void SetNew(RedDotId id, bool isNew)
        {
            SetCalls++;
        }
    }

    private static RedDotSystem CreateSystem(RedDotConfig config, IRedDotSeenStore store = null, bool markInitialCountsAsNew = false)
    {
        RedDotSystem system = new RedDotSystem();
        RedDotValidationResult result = system.Initialize(config, store, markInitialCountsAsNew);
        if (!result.IsValid)
        {
            throw new Exception(result.ToString());
        }

        return system;
    }

    private static void AssertEqual(int expected, int actual, string name)
    {
        if (expected != actual)
        {
            throw new Exception($"{name}: expected {expected}, actual {actual}");
        }
    }

    private static void AssertTrue(bool value, string name)
    {
        if (!value)
        {
            throw new Exception($"{name}: expected true");
        }
    }

    private static void AssertFalse(bool value, string name)
    {
        if (value)
        {
            throw new Exception($"{name}: expected false");
        }
    }

    private static void Benchmark()
    {
        const int groups = 100;
        const int leavesPerGroup = 100;
        RedDotConfig config = new RedDotConfig();
        config.Add(new RedDotNodeDefinition(1).WithAggregation(RedDotAggregation.Sum));
        for (int group = 0; group < groups; group++)
        {
            int groupId = 1000 + group;
            config.Add(new RedDotNodeDefinition(groupId).WithParents(1).WithAggregation(RedDotAggregation.Sum));
            for (int leaf = 0; leaf < leavesPerGroup; leaf++)
            {
                int leafId = 100000 + group * leavesPerGroup + leaf;
                config.Add(new RedDotNodeDefinition(leafId).WithParents(groupId));
            }
        }

        RedDotSystem system = CreateSystem(config);
        Random random = new Random(12345);
        int[] leafIds = new int[groups * leavesPerGroup];
        int index = 0;
        for (int group = 0; group < groups; group++)
        {
            for (int leaf = 0; leaf < leavesPerGroup; leaf++)
            {
                leafIds[index++] = 100000 + group * leavesPerGroup + leaf;
            }
        }

        for (int i = 0; i < 1000; i++)
        {
            system.SetCount(leafIds[random.Next(leafIds.Length)], random.Next(0, 4));
        }

        system.Flush();

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        long beforeAlloc = GC.GetAllocatedBytesForCurrentThread();
        Stopwatch total = Stopwatch.StartNew();
        const int updates = 100000;
        for (int i = 0; i < updates; i++)
        {
            system.SetCount(leafIds[random.Next(leafIds.Length)], random.Next(0, 4));
        }

        long afterSet = total.ElapsedTicks;
        int processed = system.Flush();
        total.Stop();
        long afterAlloc = GC.GetAllocatedBytesForCurrentThread();

        Console.WriteLine();
        Console.WriteLine("BENCHMARK");
        Console.WriteLine($"nodes={system.Diagnostics.NodeCount}, updates={updates}, processed={processed}");
        Console.WriteLine($"set_ms={TicksToMs(afterSet):F2}, flush_ms={TicksToMs(total.ElapsedTicks - afterSet):F2}, total_ms={TicksToMs(total.ElapsedTicks):F2}");
        Console.WriteLine($"allocated_kb={(afterAlloc - beforeAlloc) / 1024.0:F1}");
        Console.WriteLine($"root_count={system.GetCount(1)}");

        BenchmarkBatching(config, leafIds);
    }

    private static void BenchmarkBatching(RedDotConfig config, int[] leafIds)
    {
        const int updates = 5000;
        Random random = new Random(999);
        int[] updateLeaves = new int[updates];
        int[] updateValues = new int[updates];
        for (int i = 0; i < updates; i++)
        {
            updateLeaves[i] = leafIds[random.Next(leafIds.Length)];
            updateValues[i] = random.Next(0, 4);
        }

        RedDotSystem immediate = CreateSystem(config);
        Stopwatch immediateWatch = Stopwatch.StartNew();
        for (int i = 0; i < updates; i++)
        {
            immediate.SetCount(updateLeaves[i], updateValues[i]);
            immediate.Flush();
        }

        immediateWatch.Stop();

        RedDotSystem batched = CreateSystem(config);
        Stopwatch batchedWatch = Stopwatch.StartNew();
        for (int i = 0; i < updates; i++)
        {
            batched.SetCount(updateLeaves[i], updateValues[i]);
        }

        batched.Flush();
        batchedWatch.Stop();

        Console.WriteLine($"immediate_ms={immediateWatch.Elapsed.TotalMilliseconds:F2}, batched_ms={batchedWatch.Elapsed.TotalMilliseconds:F2}, ratio={immediateWatch.Elapsed.TotalMilliseconds / batchedWatch.Elapsed.TotalMilliseconds:F2}x");
    }

    private static double TicksToMs(long ticks)
    {
        return ticks * 1000.0 / Stopwatch.Frequency;
    }
}

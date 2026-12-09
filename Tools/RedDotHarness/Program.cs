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

    private static RedDotSystem CreateSystem(RedDotConfig config)
    {
        RedDotSystem system = new RedDotSystem();
        RedDotValidationResult result = system.Initialize(config);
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

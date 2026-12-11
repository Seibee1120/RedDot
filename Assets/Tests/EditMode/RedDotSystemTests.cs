using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using RedDotFramework.Unity;
using UnityEngine;

namespace RedDotFramework.Tests
{
    public sealed class RedDotSystemTests
    {
        [Test]
        public void SumAggregation()
        {
            RedDotSystem system = CreateSystem(new RedDotConfig()
                .Add(new RedDotNodeDefinition(1).WithAggregation(RedDotAggregation.Sum))
                .Add(new RedDotNodeDefinition(2).WithParents(1))
                .Add(new RedDotNodeDefinition(3).WithParents(1)));

            system.SetCount(2, 3);
            system.SetCount(3, 4);
            system.Flush();

            Assert.AreEqual(7, system.GetCount(1));
        }

        [Test]
        public void AnyAggregation()
        {
            RedDotSystem system = CreateSystem(new RedDotConfig()
                .Add(new RedDotNodeDefinition(1).WithAggregation(RedDotAggregation.Any))
                .Add(new RedDotNodeDefinition(2).WithParents(1)));

            system.SetCount(2, 9);
            system.Flush();

            Assert.AreEqual(1, system.GetCount(1));
            Assert.IsTrue(system.Has(1));
        }

        [Test]
        public void MaxAggregation()
        {
            RedDotSystem system = CreateSystem(new RedDotConfig()
                .Add(new RedDotNodeDefinition(1).WithAggregation(RedDotAggregation.Max))
                .Add(new RedDotNodeDefinition(2).WithParents(1))
                .Add(new RedDotNodeDefinition(3).WithParents(1)));

            system.SetCount(2, 2);
            system.SetCount(3, 7);
            system.Flush();
            Assert.AreEqual(7, system.GetCount(1));

            system.SetCount(2, 10);
            system.Flush();
            Assert.AreEqual(10, system.GetCount(1));
        }

        [Test]
        public void MultiParentAggregation()
        {
            RedDotSystem system = CreateSystem(new RedDotConfig()
                .Add(new RedDotNodeDefinition(1))
                .Add(new RedDotNodeDefinition(2))
                .Add(new RedDotNodeDefinition(3).WithParents(1, 2)));

            system.SetCount(3, 2);
            system.Flush();

            Assert.AreEqual(2, system.GetCount(1));
            Assert.AreEqual(2, system.GetCount(2));
        }

        [Test]
        public void EvaluatorRunsOncePerFlush()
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

            Assert.AreEqual(1, calls);
            Assert.AreEqual(5, system.GetCount(1));
        }

        [Test]
        public void NotificationsAreDirected()
        {
            RedDotSystem system = CreateSystem(new RedDotConfig()
                .Add(new RedDotNodeDefinition(1))
                .Add(new RedDotNodeDefinition(2).WithParents(1)));

            int parentCalls = 0;
            int childCalls = 0;
            system.Subscribe(1, _ => parentCalls++);
            system.Subscribe(2, _ => childCalls++);

            system.SetCount(2, 3);
            system.Flush();

            Assert.AreEqual(1, parentCalls);
            Assert.AreEqual(1, childCalls);
        }

        [Test]
        public void SeenStatePropagates()
        {
            RedDotSystem system = CreateSystem(new RedDotConfig()
                .Add(new RedDotNodeDefinition(1))
                .Add(new RedDotNodeDefinition(2).WithParents(1)));

            system.Flush();
            system.SetCount(2, 1);
            system.Flush();
            Assert.IsTrue(system.GetValue(2).IsNew);
            Assert.IsTrue(system.GetValue(1).IsNew);

            system.SetSeen(2, true);
            system.Flush();
            Assert.IsFalse(system.GetValue(2).IsNew);
            Assert.IsFalse(system.GetValue(1).IsNew);

            system.SetCount(2, 2);
            system.Flush();
            Assert.IsTrue(system.GetValue(2).IsNew);
        }

        [Test]
        public void ServerAuthorityRejectsLocalWrites()
        {
            RedDotSystem system = CreateSystem(new RedDotConfig()
                .Add(new RedDotNodeDefinition(1))
                .Add(new RedDotNodeDefinition(2).WithParents(1).WithAuthority(RedDotAuthority.Server)));

            Assert.IsFalse(system.SetCount(2, 5));
            Assert.IsTrue(system.ApplyServerDelta(2, 5));
            system.Flush();
            Assert.AreEqual(5, system.GetCount(1));

            system.ApplyServerSnapshot(new Dictionary<RedDotId, int> { { new RedDotId(2), 2 } });
            system.Flush();
            Assert.AreEqual(2, system.GetCount(1));
        }

        [Test]
        public void FrameBudgetProcessesInBatches()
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
            Assert.Less(system.GetCount(1), 55);

            for (int i = 0; i < 10; i++)
            {
                system.Flush(4);
            }

            Assert.AreEqual(55, system.GetCount(1));
        }

        [Test]
        public void ConfigValidationDetectsCycle()
        {
            RedDotConfig config = new RedDotConfig()
                .Add(new RedDotNodeDefinition(1).WithParents(2))
                .Add(new RedDotNodeDefinition(2).WithParents(1));

            RedDotValidationResult result = RedDotConfigValidator.Validate(config);
            Assert.IsFalse(result.IsValid);
        }

        [Test]
        public void ContentGroupNotifiesOnDirty()
        {
            RedDotContentGroup group = new RedDotContentGroup();
            int calls = 0;
            group.Subscribe(() => calls++);

            group.MarkDirty();
            group.MarkDirty();

            Assert.AreEqual(2, calls);
            Assert.AreEqual(2, group.Version);
        }

        [Test]
        public void SetSeenOnDagVisitsEachNodeOnce()
        {
            RedDotConfig config = new RedDotConfig()
                .Add(new RedDotNodeDefinition(1))
                .Add(new RedDotNodeDefinition(2).WithParents(1))
                .Add(new RedDotNodeDefinition(3).WithParents(1))
                .Add(new RedDotNodeDefinition(4).WithParents(2, 3));

            CountingSeenStore store = new CountingSeenStore();
            RedDotSystem system = CreateSystem(config, store);
            store.BatchIds = 0;
            store.BatchCalls = 0;
            store.SetCalls = 0;

            Assert.IsTrue(system.SetSeen(1, true));
            Assert.AreEqual(1, store.BatchCalls);
            Assert.AreEqual(4, store.BatchIds);
            Assert.AreEqual(0, store.SetCalls);
        }

        [Test]
        public void ReentrantFlushIsDeferred()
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

            Assert.AreEqual(0, innerResult);
            Assert.AreEqual(1, secondCalls);
            Assert.AreEqual(1, thirdCalls);
            Assert.AreEqual(0, fourthCalls);
            Assert.AreEqual(0, system.GetCount(4));
            Assert.AreEqual(1, system.Diagnostics.DirtyCount);

            system.Flush();
            Assert.AreEqual(1, fourthCalls);
            Assert.AreEqual(9, system.GetCount(4));
        }

        [Test]
        public void DirtyCountTracksPending()
        {
            RedDotSystem system = CreateSystem(new RedDotConfig()
                .Add(new RedDotNodeDefinition(1))
                .Add(new RedDotNodeDefinition(2).WithParents(1)));

            Assert.AreEqual(0, system.Diagnostics.DirtyCount);
            system.SetCount(2, 1);
            Assert.AreEqual(1, system.Diagnostics.DirtyCount);
            system.Flush();
            Assert.AreEqual(0, system.Diagnostics.DirtyCount);

            system.SetCount(2, 2);
            system.SetCount(2, 3);
            Assert.AreEqual(1, system.Diagnostics.DirtyCount);
        }

        [Test]
        public void InitialEvaluatorNotNewByDefault()
        {
            RedDotSystem system = CreateSystem(new RedDotConfig()
                .Add(new RedDotNodeDefinition(1))
                .Add(new RedDotNodeDefinition(2).WithParents(1)));

            system.RegisterEvaluator(2, () => 1);
            system.Flush();

            Assert.AreEqual(1, system.GetCount(2));
            Assert.IsFalse(system.GetValue(2).IsNew);
            Assert.IsFalse(system.GetValue(1).IsNew);

            system.SetCount(2, 2);
            system.Flush();
            Assert.IsTrue(system.GetValue(2).IsNew);
        }

        [Test]
        public void InitialEvaluatorNewWhenConfigured()
        {
            RedDotSystem system = CreateSystem(new RedDotConfig()
                .Add(new RedDotNodeDefinition(1))
                .Add(new RedDotNodeDefinition(2).WithParents(1)), null, true);

            system.RegisterEvaluator(2, () => 1);
            system.Flush();

            Assert.AreEqual(1, system.GetCount(2));
            Assert.IsTrue(system.GetValue(2).IsNew);
            Assert.IsTrue(system.GetValue(1).IsNew);
        }

        [Test]
        public void MultiParentSumEmitsWarning()
        {
            RedDotConfig config = new RedDotConfig()
                .Add(new RedDotNodeDefinition(1).WithAggregation(RedDotAggregation.Sum))
                .Add(new RedDotNodeDefinition(2).WithParents(1).WithAggregation(RedDotAggregation.Any))
                .Add(new RedDotNodeDefinition(3).WithParents(1).WithAggregation(RedDotAggregation.Any))
                .Add(new RedDotNodeDefinition(4).WithParents(2, 3));

            RedDotValidationResult result = RedDotConfigValidator.Validate(config);
            Assert.IsTrue(result.IsValid);
            Assert.IsTrue(result.HasWarnings);
        }

        [Test]
        public void ServerSnapshotSkipsUnchanged()
        {
            RedDotConfig config = new RedDotConfig()
                .Add(new RedDotNodeDefinition(1).WithAuthority(RedDotAuthority.Server))
                .Add(new RedDotNodeDefinition(2).WithAuthority(RedDotAuthority.Server));

            RedDotSystem system = CreateSystem(config);
            Dictionary<RedDotId, int> snapshot = new Dictionary<RedDotId, int>
            {
                { new RedDotId(1), 5 },
                { new RedDotId(2), 2 },
            };

            Assert.AreEqual(2, system.ApplyServerSnapshot(snapshot));
            system.Flush();

            Assert.AreEqual(0, system.ApplyServerSnapshot(snapshot));
            Assert.AreEqual(0, system.Diagnostics.DirtyCount);

            snapshot[new RedDotId(1)] = 6;
            Assert.AreEqual(1, system.ApplyServerSnapshot(snapshot));
            Assert.AreEqual(1, system.Diagnostics.DirtyCount);
        }

        [Test]
        public void EvaluatorExceptionDoesNotAbortBatch()
        {
            RedDotSystem system = CreateSystem(new RedDotConfig()
                .Add(new RedDotNodeDefinition(1))
                .Add(new RedDotNodeDefinition(2).WithParents(1))
                .Add(new RedDotNodeDefinition(3).WithParents(1)));

            system.RegisterEvaluator(2, () => { throw new InvalidOperationException("boom"); });
            system.RegisterEvaluator(3, () => 4);

            Assert.Throws<InvalidOperationException>(() => system.Flush());
            Assert.AreEqual(4, system.GetCount(3));
            Assert.AreEqual(4, system.GetCount(1));
        }

        [Test]
        public void ContentGroupCoalescesReentrantMarkDirty()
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
            Assert.AreEqual(2, calls);
            Assert.AreEqual(2, group.Version);
        }

        [Test]
        public void ContentGroupIsolatesListenerException()
        {
            RedDotContentGroup group = new RedDotContentGroup();
            int secondCalls = 0;
            group.Subscribe(() => { throw new InvalidOperationException("listener"); });
            group.Subscribe(() => secondCalls++);

            Assert.Throws<InvalidOperationException>(() => group.MarkDirty());
            Assert.AreEqual(1, secondCalls);
        }

        [Test]
        public void PlayerPrefsSeenStoreCachesValues()
        {
            string prefix = "reddot.test." + Guid.NewGuid().ToString("N") + ".";
            PlayerPrefsRedDotSeenStore store = new PlayerPrefsRedDotSeenStore(prefix);
            try
            {
                store.SetNew(1, true);
                Assert.IsTrue(store.GetNew(1));

                store.SetNewBatch(new[] { new RedDotId(1), new RedDotId(2) }, false);
                Assert.IsFalse(store.GetNew(1));
                Assert.IsFalse(store.GetNew(2));

                store.ClearCache();
                Assert.IsFalse(store.GetNew(1));
                Assert.IsFalse(store.GetNew(2));
            }
            finally
            {
                PlayerPrefs.DeleteKey(prefix + 1);
                PlayerPrefs.DeleteKey(prefix + 2);
                PlayerPrefs.Save();
            }
        }

        [Test]
        public void PlayerPrefsEntitySeenStoreRoundtrip()
        {
            string prefix = "reddot.entity.test." + Guid.NewGuid().ToString("N") + ".";
            const string bucket = "backpack";
            PlayerPrefsRedDotEntitySeenStore store = new PlayerPrefsRedDotEntitySeenStore(prefix);
            try
            {
                RedDotEntitySeenState state = new RedDotEntitySeenState
                {
                    Initialized = true,
                    Watermark = 100,
                };
                state.Seen.Add(110);
                state.Unseen.Add(90);
                store.Save(bucket, state);

                RedDotEntitySeenState loaded = store.Load(bucket);
                Assert.IsNotNull(loaded);
                Assert.IsTrue(loaded.Initialized);
                Assert.AreEqual(100L, loaded.Watermark);
                Assert.IsTrue(loaded.Seen.Contains(110));
                Assert.IsTrue(loaded.Unseen.Contains(90));

                store.Save(bucket, null);
                Assert.IsNull(store.Load(bucket));
            }
            finally
            {
                store.Clear(bucket);
                PlayerPrefs.Save();
            }
        }

        [Test]
        public void EntityBadgeWithPlayerPrefsStore()
        {
            string prefix = "reddot.entity.badge." + Guid.NewGuid().ToString("N") + ".";
            const string bucket = "backpack";
            PlayerPrefsRedDotEntitySeenStore store = new PlayerPrefsRedDotEntitySeenStore(prefix);
            try
            {
                RedDotSystem system = CreateSystem(new RedDotConfig()
                    .Add(new RedDotNodeDefinition(1))
                    .Add(new RedDotNodeDefinition(2).WithParents(1)));

                RedDotEntitySeenTracker tracker = new RedDotEntitySeenTracker(bucket, store, RedDotMissingSeenPolicy.HideNew);
                RedDotEntityBadgeGroup badge = new RedDotEntityBadgeGroup(system, 2, tracker);

                long[] items = { 101, 102 };
                badge.Initialize(items);
                system.Flush();
                Assert.AreEqual(0, system.GetCount(2));

                long[] moreItems = { 101, 102, 103 };
                badge.Refresh(moreItems);
                system.Flush();
                Assert.AreEqual(1, system.GetCount(2));
                Assert.AreEqual(1, system.GetCount(1));

                RedDotEntitySeenTracker reloaded = new RedDotEntitySeenTracker(bucket, store, RedDotMissingSeenPolicy.HideNew);
                RedDotEntityBadgeGroup reloadedBadge = new RedDotEntityBadgeGroup(system, 2, reloaded);
                reloadedBadge.Initialize(moreItems);
                system.Flush();
                Assert.IsTrue(reloadedBadge.IsNew(103));
                Assert.AreEqual(1, system.GetCount(2));
            }
            finally
            {
                store.Clear(bucket);
                PlayerPrefs.Save();
            }
        }

        [Test]
        public void FileEntitySeenStoreRoundtrip()
        {
            string directory = Path.Combine(
                Application.temporaryCachePath,
                "RedDotTests",
                Guid.NewGuid().ToString("N"));
            FileRedDotEntitySeenStore store = new FileRedDotEntitySeenStore(directory, "test.");
            const string bucket = "backpack";
            try
            {
                RedDotEntitySeenState state = new RedDotEntitySeenState
                {
                    Initialized = true,
                    Watermark = 100,
                };
                state.Seen.Add(110);
                state.Unseen.Add(90);
                store.Save(bucket, state);

                RedDotEntitySeenState loaded = store.Load(bucket);
                Assert.IsNotNull(loaded);
                Assert.IsTrue(loaded.Initialized);
                Assert.AreEqual(100L, loaded.Watermark);
                Assert.IsTrue(loaded.Seen.Contains(110));
                Assert.IsTrue(loaded.Unseen.Contains(90));

                store.Clear(bucket);
                Assert.IsNull(store.Load(bucket));
            }
            finally
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }

        [Test]
        public void ContentBinderResubscribesOnEnable()
        {
            GameObject binderObject = new GameObject("Binder");
            GameObject targetObject = new GameObject("Target");
            try
            {
                RedDotContentGroup group = new RedDotContentGroup();
                RedDotContentBinder binder = binderObject.AddComponent<RedDotContentBinder>();
                bool hasValue = true;
                binder.Bind(group, () => new RedDotValue(hasValue ? 1 : 0, false), targetObject);
                Assert.IsTrue(targetObject.activeSelf);

                binderObject.SetActive(false);
                binderObject.SetActive(true);

                hasValue = false;
                group.MarkDirty();
                Assert.IsFalse(targetObject.activeSelf);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(binderObject);
                UnityEngine.Object.DestroyImmediate(targetObject);
            }
        }

        private static RedDotSystem CreateSystem(RedDotConfig config, IRedDotSeenStore store = null, bool markInitialCountsAsNew = false)
        {
            RedDotSystem system = new RedDotSystem();
            RedDotValidationResult result = system.Initialize(config, store, markInitialCountsAsNew);
            Assert.IsTrue(result.IsValid, result.ToString());
            return system;
        }

        private sealed class CountingSeenStore : IRedDotSeenBatchStore
        {
            public int SetCalls;
            public int BatchCalls;
            public int BatchIds;

            public bool GetNew(RedDotId id)
            {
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
    }
}

using System.Collections.Generic;
using NUnit.Framework;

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

        private static RedDotSystem CreateSystem(RedDotConfig config)
        {
            RedDotSystem system = new RedDotSystem();
            RedDotValidationResult result = system.Initialize(config);
            Assert.IsTrue(result.IsValid, result.ToString());
            return system;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace RedDotFramework
{
    public sealed class RedDotSystem : IDisposable
    {
        private struct DirtyEntry
        {
            public bool Evaluate;
        }

        private readonly Dictionary<RedDotId, DirtyEntry> pending = new Dictionary<RedDotId, DirtyEntry>();
        private readonly Dictionary<RedDotId, DirtyEntry> batch = new Dictionary<RedDotId, DirtyEntry>();
        private readonly Dictionary<RedDotId, List<Action<RedDotValue>>> subscribers = new Dictionary<RedDotId, List<Action<RedDotValue>>>();
        private readonly Dictionary<RedDotId, RedDotValue> values = new Dictionary<RedDotId, RedDotValue>();
        private readonly HashSet<RedDotId> affected = new HashSet<RedDotId>();
        private readonly List<RedDotNode> batchNodes = new List<RedDotNode>();
        private readonly List<RedDotId> changed = new List<RedDotId>();
        private readonly List<RedDotId> dirtyRoots = new List<RedDotId>();
        private readonly Stack<RedDotId> stack = new Stack<RedDotId>();
        private readonly List<Action<RedDotValue>> notificationBuffer = new List<Action<RedDotValue>>();
        private readonly RedDotDiagnostics diagnostics = new RedDotDiagnostics();
        private readonly Stopwatch stopwatch = new Stopwatch();
        private static readonly Comparison<RedDotNode> TopologicalComparison = CompareTopological;

        private RedDotGraph graph;
        private RedDotConfig config;
        private IRedDotSeenStore seenStore;
        private bool initialized;
        private bool suppressNew;

        public RedDotDiagnostics Diagnostics => diagnostics;

        public bool IsInitialized => initialized;

        public IReadOnlyList<RedDotNodeDefinition> Definitions => config?.Nodes ?? Array.Empty<RedDotNodeDefinition>();

        public RedDotValidationResult Initialize(RedDotConfig config, IRedDotSeenStore seenStore = null)
        {
            DisposeState();

            RedDotValidationResult validation;
            RedDotGraph builtGraph = RedDotGraph.Build(config, out validation);
            if (builtGraph == null)
            {
                return validation;
            }

            this.config = config;
            this.graph = builtGraph;
            this.seenStore = seenStore ?? new InMemoryRedDotSeenStore();
            suppressNew = true;

            for (int i = 0; i < builtGraph.TopologicalOrder.Count; i++)
            {
                RedDotNode node = builtGraph.TopologicalOrder[i];
                node.OwnNew = this.seenStore.GetNew(node.Id);
                node.AggregateCount = ComputeAggregate(node);
                node.IsNew = node.OwnNew || (node.Authority == RedDotAuthority.Local && node.ChildNewCount > 0);
                values[node.Id] = new RedDotValue(node.AggregateCount, node.IsNew);

                for (int j = 0; j < node.Parents.Count; j++)
                {
                    RedDotNode parent = builtGraph.Nodes[node.Parents[j]];
                    parent.ChildSum += node.AggregateCount;
                    if (node.AggregateCount > 0)
                    {
                        parent.ChildHasCount++;
                    }

                    if (node.IsNew)
                    {
                        parent.ChildNewCount++;
                    }
                }
            }

            initialized = true;
            diagnostics.NodeCount = builtGraph.Nodes.Count;
            diagnostics.DirtyCount = 0;
            return validation;
        }

        public bool Contains(RedDotId id)
        {
            return initialized && graph.Nodes.ContainsKey(id);
        }

        public RedDotValue GetValue(RedDotId id)
        {
            return values.TryGetValue(id, out RedDotValue value) ? value : RedDotValue.Empty;
        }

        public bool Has(RedDotId id)
        {
            return GetValue(id).Has;
        }

        public int GetCount(RedDotId id)
        {
            return GetValue(id).Count;
        }

        public bool RegisterEvaluator(RedDotId id, Func<int> evaluator)
        {
            if (!initialized || !graph.Nodes.TryGetValue(id, out RedDotNode node))
            {
                return false;
            }

            node.Evaluator = evaluator;
            if (evaluator != null && node.Authority == RedDotAuthority.Local)
            {
                MarkPending(id, true);
            }

            return true;
        }

        public bool MarkDirty(RedDotId id)
        {
            if (!initialized || !graph.Nodes.TryGetValue(id, out RedDotNode node))
            {
                return false;
            }

            if (node.Authority == RedDotAuthority.Server)
            {
                return false;
            }

            MarkPending(id, true);
            return true;
        }

        public bool SetCount(RedDotId id, int count, bool force = false)
        {
            if (!initialized || !graph.Nodes.TryGetValue(id, out RedDotNode node))
            {
                return false;
            }

            if (!force && node.Authority == RedDotAuthority.Server)
            {
                return false;
            }

            SetBaseCount(node, count, true);
            MarkPendingSet(id);
            return true;
        }

        public bool SetFlag(RedDotId id, bool isOn, bool force = false)
        {
            return SetCount(id, isOn ? 1 : 0, force);
        }

        public bool SetSeen(RedDotId id, bool includeChildren = false)
        {
            if (!initialized || !graph.Nodes.TryGetValue(id, out RedDotNode root))
            {
                return false;
            }

            stack.Clear();
            stack.Push(root.Id);
            while (stack.Count > 0)
            {
                RedDotId currentId = stack.Pop();
                RedDotNode current = graph.Nodes[currentId];
                current.OwnNew = false;
                seenStore.SetNew(current.Id, false);
                MarkPending(current.Id, false);

                if (!includeChildren)
                {
                    continue;
                }

                for (int i = 0; i < current.Children.Count; i++)
                {
                    stack.Push(current.Children[i]);
                }
            }

            return true;
        }

        public int ApplyServerSnapshot(IReadOnlyDictionary<RedDotId, int> snapshot, bool clearMissing = true)
        {
            if (!initialized)
            {
                return 0;
            }

            int applied = 0;
            for (int i = 0; i < graph.TopologicalOrder.Count; i++)
            {
                RedDotNode node = graph.TopologicalOrder[i];
                if (node.Authority != RedDotAuthority.Server)
                {
                    continue;
                }

                int count = 0;
                bool hasValue = snapshot != null && snapshot.TryGetValue(node.Id, out count);
                if (!hasValue && !clearMissing)
                {
                    continue;
                }

                SetBaseCount(node, hasValue ? count : 0, !suppressNew);
                MarkPendingSet(node.Id);
                applied++;
            }

            return applied;
        }

        public bool ApplyServerDelta(RedDotId id, int count)
        {
            if (!initialized || !graph.Nodes.TryGetValue(id, out RedDotNode node))
            {
                return false;
            }

            if (node.Authority != RedDotAuthority.Server)
            {
                return false;
            }

            SetBaseCount(node, count, !suppressNew);
            MarkPendingSet(id);
            return true;
        }

        public IDisposable Subscribe(RedDotId id, Action<RedDotValue> onChanged)
        {
            if (!initialized || !graph.Nodes.ContainsKey(id))
            {
                throw new RedDotException($"Red dot node {id} is not registered.");
            }

            if (onChanged == null)
            {
                throw new ArgumentNullException(nameof(onChanged));
            }

            if (!subscribers.TryGetValue(id, out List<Action<RedDotValue>> list))
            {
                list = new List<Action<RedDotValue>>();
                subscribers.Add(id, list);
            }

            list.Add(onChanged);
            diagnostics.SubscriberCount++;
            return new RedDotSubscription(() => RemoveSubscriber(id, onChanged));
        }

        public int Flush(int maxNodes = int.MaxValue)
        {
            if (!initialized)
            {
                return 0;
            }

            if (maxNodes <= 0)
            {
                maxNodes = int.MaxValue;
            }

            MovePendingToBatch();
            if (batch.Count == 0)
            {
                suppressNew = false;
                diagnostics.DirtyCount = 0;
                return 0;
            }

            stopwatch.Restart();
            BuildAffectedNodes();
            changed.Clear();

            int processed = 0;
            for (int i = 0; i < batchNodes.Count; i++)
            {
                if (processed >= maxNodes)
                {
                    break;
                }

                RedDotNode node = batchNodes[i];
                if (!batch.TryGetValue(node.Id, out DirtyEntry entry))
                {
                    continue;
                }

                batch.Remove(node.Id);
                if (entry.Evaluate && node.Authority == RedDotAuthority.Local && node.Evaluator != null)
                {
                    SetBaseCount(node, node.Evaluator(), !suppressNew);
                }

                int oldCount = node.AggregateCount;
                bool oldNew = node.IsNew;
                node.AggregateCount = ComputeAggregate(node);
                node.IsNew = node.OwnNew || (node.Authority == RedDotAuthority.Local && node.ChildNewCount > 0);

                if (node.AggregateCount != oldCount)
                {
                    for (int j = 0; j < node.Parents.Count; j++)
                    {
                        RedDotNode parent = graph.Nodes[node.Parents[j]];
                        parent.ChildSum += node.AggregateCount - oldCount;
                        if (oldCount > 0)
                        {
                            parent.ChildHasCount--;
                        }

                        if (node.AggregateCount > 0)
                        {
                            parent.ChildHasCount++;
                        }
                    }
                }

                if (node.IsNew != oldNew)
                {
                    for (int j = 0; j < node.Parents.Count; j++)
                    {
                        RedDotNode parent = graph.Nodes[node.Parents[j]];
                        parent.ChildNewCount += node.IsNew ? 1 : -1;
                    }
                }

                if (node.AggregateCount != oldCount || node.IsNew != oldNew)
                {
                    values[node.Id] = new RedDotValue(node.AggregateCount, node.IsNew);
                    changed.Add(node.Id);
                }

                processed++;
            }

            RequeueUnprocessed();
            try
            {
                NotifyChanged();
            }
            finally
            {
                if (pending.Count == 0)
                {
                    suppressNew = false;
                }

                stopwatch.Stop();
                diagnostics.LastProcessedNodes = processed;
                diagnostics.LastNotificationCount = changed.Count;
                diagnostics.LastFlushMilliseconds = stopwatch.Elapsed.TotalMilliseconds;
                diagnostics.DirtyCount = pending.Count;
                diagnostics.FlushCount++;
                diagnostics.TotalProcessedNodes += processed;
                diagnostics.TotalNotifications += changed.Count;
            }

            return processed;
        }

        public void Dispose()
        {
            DisposeState();
            diagnostics.Reset();
        }

        private void DisposeState()
        {
            pending.Clear();
            batch.Clear();
            subscribers.Clear();
            values.Clear();
            affected.Clear();
            batchNodes.Clear();
            changed.Clear();
            dirtyRoots.Clear();
            stack.Clear();
            notificationBuffer.Clear();
            graph = null;
            config = null;
            seenStore = null;
            initialized = false;
            suppressNew = false;
            diagnostics.NodeCount = 0;
            diagnostics.DirtyCount = 0;
            diagnostics.SubscriberCount = 0;
        }

        private void MovePendingToBatch()
        {
            batch.Clear();
            if (pending.Count == 0)
            {
                return;
            }

            dirtyRoots.Clear();
            foreach (KeyValuePair<RedDotId, DirtyEntry> pair in pending)
            {
                if (!graph.Nodes.ContainsKey(pair.Key))
                {
                    continue;
                }

                batch.Add(pair.Key, pair.Value);
                dirtyRoots.Add(pair.Key);
            }

            pending.Clear();
        }

        private void BuildAffectedNodes()
        {
            affected.Clear();
            batchNodes.Clear();
            stack.Clear();

            for (int i = 0; i < dirtyRoots.Count; i++)
            {
                AddAncestors(dirtyRoots[i]);
            }

            foreach (RedDotId id in affected)
            {
                if (graph.Nodes.TryGetValue(id, out RedDotNode node))
                {
                    batchNodes.Add(node);
                }
            }

            batchNodes.Sort(TopologicalComparison);
        }

        private static int CompareTopological(RedDotNode left, RedDotNode right)
        {
            return left.TopologicalIndex.CompareTo(right.TopologicalIndex);
        }

        private void AddAncestors(RedDotId root)
        {
            stack.Push(root);
            while (stack.Count > 0)
            {
                RedDotId current = stack.Pop();
                if (!affected.Add(current))
                {
                    continue;
                }

                if (!graph.Nodes.TryGetValue(current, out RedDotNode node))
                {
                    continue;
                }

                if (!batch.ContainsKey(current))
                {
                    batch.Add(current, default);
                }

                for (int i = 0; i < node.Parents.Count; i++)
                {
                    stack.Push(node.Parents[i]);
                }
            }
        }

        private void RequeueUnprocessed()
        {
            foreach (KeyValuePair<RedDotId, DirtyEntry> pair in batch)
            {
                MarkPending(pair.Key, pair.Value.Evaluate);
            }

            batch.Clear();
        }

        private void NotifyChanged()
        {
            Exception error = null;
            for (int i = 0; i < changed.Count; i++)
            {
                RedDotId id = changed[i];
                if (!subscribers.TryGetValue(id, out List<Action<RedDotValue>> list) || list.Count == 0)
                {
                    continue;
                }

                RedDotValue value = values[id];
                notificationBuffer.Clear();
                notificationBuffer.AddRange(list);
                for (int j = 0; j < notificationBuffer.Count; j++)
                {
                    try
                    {
                        notificationBuffer[j]?.Invoke(value);
                    }
                    catch (Exception exception)
                    {
                        error ??= exception;
                    }
                }

                notificationBuffer.Clear();
            }

            if (error != null)
            {
                throw error;
            }
        }

        private void RemoveSubscriber(RedDotId id, Action<RedDotValue> onChanged)
        {
            if (!subscribers.TryGetValue(id, out List<Action<RedDotValue>> list))
            {
                return;
            }

            if (list.Remove(onChanged))
            {
                diagnostics.SubscriberCount--;
            }

            if (list.Count == 0)
            {
                subscribers.Remove(id);
            }
        }

        private void MarkPending(RedDotId id, bool evaluate)
        {
            if (pending.TryGetValue(id, out DirtyEntry entry))
            {
                entry.Evaluate |= evaluate;
                pending[id] = entry;
                return;
            }

            pending.Add(id, new DirtyEntry { Evaluate = evaluate });
        }

        private void MarkPendingSet(RedDotId id)
        {
            if (pending.TryGetValue(id, out DirtyEntry entry))
            {
                entry.Evaluate = false;
                pending[id] = entry;
                return;
            }

            pending.Add(id, default);
        }

        private void SetBaseCount(RedDotNode node, int count, bool allowNew)
        {
            if (count < 0)
            {
                count = 0;
            }

            if (allowNew && count > node.BaseCount && count > 0 && !node.OwnNew)
            {
                node.OwnNew = true;
                seenStore?.SetNew(node.Id, true);
            }

            if (count == 0 && node.OwnNew)
            {
                node.OwnNew = false;
                seenStore?.SetNew(node.Id, false);
            }

            node.BaseCount = count;
        }

        private int ComputeAggregate(RedDotNode node)
        {
            if (node.Authority == RedDotAuthority.Server)
            {
                return node.BaseCount;
            }

            switch (node.Aggregation)
            {
                case RedDotAggregation.Any:
                    return node.BaseCount > 0 || node.ChildHasCount > 0 ? 1 : 0;
                case RedDotAggregation.Max:
                    int max = node.BaseCount;
                    for (int i = 0; i < node.Children.Count; i++)
                    {
                        int childCount = graph.Nodes[node.Children[i]].AggregateCount;
                        if (childCount > max)
                        {
                            max = childCount;
                        }
                    }

                    return max;
                default:
                    return node.BaseCount + node.ChildSum;
            }
        }
    }

    public sealed class RedDotException : Exception
    {
        public RedDotException(string message) : base(message)
        {
        }
    }
}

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
            public bool Initial;
        }

        private readonly Dictionary<RedDotId, DirtyEntry> _pending = new();
        private readonly Dictionary<RedDotId, DirtyEntry> _batch = new();
        private readonly Dictionary<RedDotId, List<Action<RedDotValue>>> _subscribers = new();
        private readonly Dictionary<RedDotId, RedDotValue> _values = new();
        private readonly HashSet<RedDotId> _affected = new();
        private readonly HashSet<RedDotId> _seenVisited = new();
        private readonly List<RedDotNode> _batchNodes = new();
        private readonly List<RedDotNode> _serverNodes = new();
        private readonly List<RedDotId> _changed = new();
        private readonly List<RedDotId> _dirtyRoots = new();
        private readonly List<RedDotId> _seenBatch = new();
        private readonly Stack<RedDotId> _stack = new();
        private readonly List<Action<RedDotValue>> _notificationBuffer = new();
        private readonly RedDotDiagnostics _diagnostics = new();
        private readonly Stopwatch _stopwatch = new();
        private static readonly Comparison<RedDotNode> TopologicalComparison = CompareTopological;

        private RedDotGraph _graph;
        private RedDotConfig _config;
        private IRedDotSeenStore _seenStore;
        private bool _initialized;
        private bool _flushing;
        private bool _initializing;
        private bool _markInitialCountsAsNew; // 决定初始化数据是否被视为 New

        public RedDotDiagnostics Diagnostics => _diagnostics;

        public bool IsInitialized => _initialized;

        public IReadOnlyList<RedDotNodeDefinition> Definitions => _config?.Nodes ?? Array.Empty<RedDotNodeDefinition>();

        private bool AllowNewNow => !_initializing || _markInitialCountsAsNew;

        /// <summary>
        /// 初始化系统
        /// 在首次 Flush 之前应用的数据会被视为初始基线，除非 markInitialCountsAsNew 为 true，否则不会创建新的标记。
        /// </summary>
        public RedDotValidationResult Initialize(RedDotConfig config, IRedDotSeenStore seenStore = null, bool markInitialCountsAsNew = false)
        {
            DisposeState();

            var builtGraph = RedDotGraph.Build(config, out var validation);
            if (builtGraph == null)
            {
                return validation;
            }

            _config = config;
            _graph = builtGraph;
            _seenStore = seenStore ?? new InMemoryRedDotSeenStore();
            _markInitialCountsAsNew = markInitialCountsAsNew;
            _initializing = true;

            foreach (var node in builtGraph.TopologicalOrder)
            {
                node.OwnNew = _seenStore.GetNew(node.Id);
                node.AggregateCount = ComputeAggregate(node);
                node.IsNew = node.OwnNew || (node.Authority == RedDotAuthority.Local && node.ChildNewCount > 0);
                _values[node.Id] = new RedDotValue(node.AggregateCount, node.IsNew);

                if (node.Authority == RedDotAuthority.Server)
                {
                    _serverNodes.Add(node);
                }

                foreach (var t in node.Parents)
                {
                    var parent = builtGraph.Nodes[t];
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

            _initialized = true;
            _diagnostics.NodeCount = builtGraph.Nodes.Count;
            _diagnostics.DirtyCount = 0;
            return validation;
        }

        public bool Contains(RedDotId id)
        {
            return _initialized && _graph.Nodes.ContainsKey(id);
        }

        public RedDotValue GetValue(RedDotId id)
        {
            return _values.TryGetValue(id, out var value) ? value : RedDotValue.Empty;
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
            if (!_initialized || !_graph.Nodes.TryGetValue(id, out var node))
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
            if (!_initialized || !_graph.Nodes.TryGetValue(id, out var node))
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
            if (!_initialized || !_graph.Nodes.TryGetValue(id, out var node))
            {
                return false;
            }

            if (!force && node.Authority == RedDotAuthority.Server)
            {
                return false;
            }

            SetBaseCount(node, count, AllowNewNow);
            MarkPendingSet(id);
            return true;
        }

        public bool SetFlag(RedDotId id, bool isOn, bool force = false)
        {
            return SetCount(id, isOn ? 1 : 0, force);
        }

        public bool SetSeen(RedDotId id, bool includeChildren = false)
        {
            if (!_initialized || !_graph.Nodes.TryGetValue(id, out var root))
            {
                return false;
            }

            _stack.Clear();
            _seenVisited.Clear();
            _seenBatch.Clear();
            _stack.Push(root.Id);
            while (_stack.Count > 0)
            {
                var currentId = _stack.Pop();
                if (!_seenVisited.Add(currentId))
                {
                    continue;
                }

                var current = _graph.Nodes[currentId];
                current.OwnNew = false;
                _seenBatch.Add(current.Id);
                MarkPending(current.Id, false);

                if (!includeChildren)
                {
                    continue;
                }

                foreach (var t in current.Children)
                {
                    _stack.Push(t);
                }
            }

            if (_seenStore is IRedDotSeenBatchStore batchStore)
            {
                batchStore.SetNewBatch(_seenBatch, false);
            }
            else
            {
                foreach (var t in _seenBatch)
                {
                    _seenStore.SetNew(t, false);
                }
            }

            return true;
        }

        /// <summary>
        /// 应用服务器快照，并返回值发生变化的服务器节点数量。未变化的节点不会被标记为脏。
        /// 将 clearMissing 设为 false，可让快照中不存在的节点保持原样。
        /// </summary>
        public int ApplyServerSnapshot(IReadOnlyDictionary<RedDotId, int> snapshot, bool clearMissing = true)
        {
            if (!_initialized)
            {
                return 0;
            }

            var applied = 0;
            foreach (var node in _serverNodes)
            {
                var count = 0;
                var hasValue = snapshot != null && snapshot.TryGetValue(node.Id, out count);
                if (!hasValue && !clearMissing)
                {
                    continue;
                }

                var next = hasValue ? count : 0;
                if (next < 0)
                {
                    next = 0;
                }

                var valueChanged = next != node.BaseCount;
                var newStateChanged = next == 0 && node.OwnNew;
                if (!valueChanged && !newStateChanged)
                {
                    continue;
                }

                SetBaseCount(node, next, AllowNewNow);
                MarkPendingSet(node.Id);
                applied++;
            }

            return applied;
        }

        public bool ApplyServerDelta(RedDotId id, int count)
        {
            if (!_initialized || !_graph.Nodes.TryGetValue(id, out RedDotNode node))
            {
                return false;
            }

            if (node.Authority != RedDotAuthority.Server)
            {
                return false;
            }

            var next = count < 0 ? 0 : count;
            if (next == node.BaseCount && !(next == 0 && node.OwnNew))
            {
                return true;
            }

            SetBaseCount(node, next, AllowNewNow);
            MarkPendingSet(id);
            return true;
        }

        public IDisposable Subscribe(RedDotId id, Action<RedDotValue> onChanged)
        {
            if (!_initialized || !_graph.Nodes.ContainsKey(id))
            {
                throw new RedDotException($"没有注册 id 为 {id} 的红点节点！");
            }

            if (onChanged == null)
            {
                throw new ArgumentNullException(nameof(onChanged));
            }

            if (!_subscribers.TryGetValue(id, out var list))
            {
                list = new List<Action<RedDotValue>>();
                _subscribers.Add(id, list);
            }

            list.Add(onChanged);
            _diagnostics.SubscriberCount++;
            return new RedDotSubscription(() => RemoveSubscriber(id, onChanged));
        }

        public int Flush(int maxNodes = int.MaxValue)
        {
            if (!_initialized)
            {
                return 0;
            }

            // 回调可能会重入调用 Flush。
            // 外层 flush 持有共享的调度器缓冲区，因此内层调用会被推迟到下一帧。
            if (_flushing)
            {
                return 0;
            }

            _flushing = true;
            try
            {
                return FlushInternal(maxNodes);
            }
            finally
            {
                _flushing = false;
            }
        }

        private int FlushInternal(int maxNodes)
        {
            if (maxNodes <= 0)
            {
                maxNodes = int.MaxValue;
            }

            MovePendingToBatch();

            // 第一次 flush 会结束初始基线阶段。
            // 已经排队的条目会保留其 Initial 标记，因此预算拆分不会改变它们是否被允许创建新标记。
            _initializing = false;

            if (_batch.Count == 0)
            {
                _diagnostics.DirtyCount = 0;
                return 0;
            }

            _stopwatch.Restart();
            BuildAffectedNodes();
            _changed.Clear();

            Exception evaluatorError = null;
            var processed = 0;
            foreach (var redDotNode in _batchNodes)
            {
                if (processed >= maxNodes)
                {
                    break;
                }

                if (!_batch.Remove(redDotNode.Id, out var entry))
                {
                    continue;
                }

                if (entry.Evaluate && redDotNode.Authority == RedDotAuthority.Local && redDotNode.Evaluator != null)
                {
                    try
                    {
                        SetBaseCount(redDotNode, redDotNode.Evaluator(), !entry.Initial || _markInitialCountsAsNew);
                    }
                    catch (Exception exception)
                    {
                        evaluatorError ??= exception;
                    }
                }

                var oldCount = redDotNode.AggregateCount;
                var oldNew = redDotNode.IsNew;
                redDotNode.AggregateCount = ComputeAggregate(redDotNode);
                redDotNode.IsNew = redDotNode.OwnNew || (redDotNode.Authority == RedDotAuthority.Local && redDotNode.ChildNewCount > 0);

                if (redDotNode.AggregateCount != oldCount)
                {
                    foreach (var redDotId in redDotNode.Parents)
                    {
                        var parent = _graph.Nodes[redDotId];
                        parent.ChildSum += redDotNode.AggregateCount - oldCount;
                        if (oldCount > 0)
                        {
                            parent.ChildHasCount--;
                        }

                        if (redDotNode.AggregateCount > 0)
                        {
                            parent.ChildHasCount++;
                        }
                    }
                }

                if (redDotNode.IsNew != oldNew)
                {
                    foreach (var redDotId in redDotNode.Parents)
                    {
                        var parent = _graph.Nodes[redDotId];
                        parent.ChildNewCount += redDotNode.IsNew ? 1 : -1;
                    }
                }

                if (redDotNode.AggregateCount != oldCount || redDotNode.IsNew != oldNew)
                {
                    _values[redDotNode.Id] = new RedDotValue(redDotNode.AggregateCount, redDotNode.IsNew);
                    _changed.Add(redDotNode.Id);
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
                _stopwatch.Stop();
                _diagnostics.LastProcessedNodes = processed;
                _diagnostics.LastNotificationCount = _changed.Count;
                _diagnostics.LastFlushMilliseconds = _stopwatch.Elapsed.TotalMilliseconds;
                _diagnostics.DirtyCount = _pending.Count;
                _diagnostics.FlushCount++;
                _diagnostics.TotalProcessedNodes += processed;
                _diagnostics.TotalNotifications += _changed.Count;
            }

            return evaluatorError != null ? throw evaluatorError : processed;
        }

        public void Dispose()
        {
            DisposeState();
            _diagnostics.Reset();
        }

        private void DisposeState()
        {
            _pending.Clear();
            _batch.Clear();
            _subscribers.Clear();
            _values.Clear();
            _affected.Clear();
            _seenVisited.Clear();
            _batchNodes.Clear();
            _serverNodes.Clear();
            _changed.Clear();
            _dirtyRoots.Clear();
            _seenBatch.Clear();
            _stack.Clear();
            _notificationBuffer.Clear();
            _graph = null;
            _config = null;
            _seenStore = null;
            _initialized = false;
            _flushing = false;
            _initializing = false;
            _markInitialCountsAsNew = false;
            _diagnostics.NodeCount = 0;
            _diagnostics.DirtyCount = 0;
            _diagnostics.SubscriberCount = 0;
        }

        private void MovePendingToBatch()
        {
            _batch.Clear();
            if (_pending.Count == 0)
            {
                _diagnostics.DirtyCount = 0;
                return;
            }

            _dirtyRoots.Clear();
            foreach (var (redDotId, dirtyEntry) in _pending)
            {
                if (!_graph.Nodes.ContainsKey(redDotId))
                {
                    continue;
                }

                _batch.Add(redDotId, dirtyEntry);
                _dirtyRoots.Add(redDotId);
            }

            _pending.Clear();
            _diagnostics.DirtyCount = 0;
        }

        private void BuildAffectedNodes()
        {
            _affected.Clear();
            _batchNodes.Clear();
            _stack.Clear();

            foreach (var redDotId in _dirtyRoots)
            {
                AddAncestors(redDotId);
            }

            foreach (var id in _affected)
            {
                if (_graph.Nodes.TryGetValue(id, out var node))
                {
                    _batchNodes.Add(node);
                }
            }

            _batchNodes.Sort(TopologicalComparison);
        }

        private static int CompareTopological(RedDotNode left, RedDotNode right)
        {
            return left.TopologicalIndex.CompareTo(right.TopologicalIndex);
        }

        private void AddAncestors(RedDotId root)
        {
            _stack.Push(root);
            while (_stack.Count > 0)
            {
                var current = _stack.Pop();
                if (!_affected.Add(current))
                {
                    continue;
                }

                if (!_graph.Nodes.TryGetValue(current, out var node))
                {
                    continue;
                }

                _batch.TryAdd(current, default);

                foreach (var redDotId in node.Parents)
                {
                    _stack.Push(redDotId);
                }
            }
        }

        private void RequeueUnprocessed()
        {
            foreach (var pair in _batch)
            {
                MarkPending(pair.Key, pair.Value.Evaluate, pair.Value.Initial);
            }

            _batch.Clear();
        }

        private void NotifyChanged()
        {
            Exception error = null;
            foreach (var id in _changed)
            {
                if (!_subscribers.TryGetValue(id, out var list) || list.Count == 0)
                {
                    continue;
                }

                var value = _values[id];
                _notificationBuffer.Clear();
                _notificationBuffer.AddRange(list);
                foreach (var t in _notificationBuffer)
                {
                    try
                    {
                        t?.Invoke(value);
                    }
                    catch (Exception exception)
                    {
                        error ??= exception;
                    }
                }

                _notificationBuffer.Clear();
            }

            if (error != null)
            {
                throw error;
            }
        }

        private void RemoveSubscriber(RedDotId id, Action<RedDotValue> onChanged)
        {
            if (!_subscribers.TryGetValue(id, out var list))
            {
                return;
            }

            if (list.Remove(onChanged))
            {
                _diagnostics.SubscriberCount--;
            }

            if (list.Count == 0)
            {
                _subscribers.Remove(id);
            }
        }

        private void MarkPending(RedDotId id, bool evaluate)
        {
            MarkPending(id, evaluate, _initializing);
        }

        private void MarkPending(RedDotId id, bool evaluate, bool initial)
        {
            if (_pending.TryGetValue(id, out var entry))
            {
                entry.Evaluate |= evaluate;
                if (!initial)
                {
                    entry.Initial = false;
                }

                _pending[id] = entry;
                _diagnostics.DirtyCount = _pending.Count;
                return;
            }

            _pending.Add(id, new DirtyEntry { Evaluate = evaluate, Initial = initial });
            _diagnostics.DirtyCount = _pending.Count;
        }

        private void MarkPendingSet(RedDotId id)
        {
            var initial = _initializing;
            if (_pending.TryGetValue(id, out var entry))
            {
                entry.Evaluate = false;
                if (!initial)
                {
                    entry.Initial = false;
                }

                _pending[id] = entry;
                _diagnostics.DirtyCount = _pending.Count;
                return;
            }

            _pending.Add(id, new DirtyEntry { Evaluate = false, Initial = initial });
            _diagnostics.DirtyCount = _pending.Count;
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
                _seenStore?.SetNew(node.Id, true);
            }

            if (count == 0 && node.OwnNew)
            {
                node.OwnNew = false;
                _seenStore?.SetNew(node.Id, false);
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
                    var max = node.BaseCount;
                    foreach (var t in node.Children)
                    {
                        var childCount = _graph.Nodes[t].AggregateCount;
                        if (childCount > max)
                        {
                            max = childCount;
                        }
                    }

                    return max;
                case RedDotAggregation.Sum:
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

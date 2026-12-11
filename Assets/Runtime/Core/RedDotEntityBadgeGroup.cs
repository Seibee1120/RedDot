using System;
using System.Collections.Generic;

namespace RedDotFramework
{
    /// <summary>
    /// 将一个逐实体的已查看追踪器连接到一个层级节点和一个本地内容组。
    /// 层级节点代表聚合红点（例如背包按钮）；
    /// 内容组负责刷新逐项徽章。
    /// </summary>
    public sealed class RedDotEntityBadgeGroup
    {
        private readonly RedDotSystem _system;
        private readonly RedDotId _aggregateNodeId;
        private readonly RedDotEntitySeenTracker _tracker;
        private readonly RedDotContentGroup _contentGroup;

        public RedDotEntityBadgeGroup(
            RedDotSystem system,
            RedDotId aggregateNodeId,
            RedDotEntitySeenTracker tracker,
            RedDotContentGroup contentGroup = null)
        {
            _system = system ?? throw new ArgumentNullException(nameof(system));
            _aggregateNodeId = aggregateNodeId;
            _tracker = tracker ?? throw new ArgumentNullException(nameof(tracker));
            _contentGroup = contentGroup ?? new RedDotContentGroup();

            if (!system.Contains(aggregateNodeId))
            {
                throw new RedDotException($"红点节点 {aggregateNodeId} 尚未注册！");
            }
        }

        public RedDotId AggregateNodeId => _aggregateNodeId;

        public RedDotEntitySeenTracker Tracker => _tracker;

        public RedDotContentGroup ContentGroup => _contentGroup;

        public bool IsNew(long entityId)
        {
            return _tracker.IsNew(entityId);
        }

        public int CountNew(IReadOnlyList<long> currentEntityIds)
        {
            return _tracker.CountNew(currentEntityIds);
        }

        /// <summary>
        /// 应用首次出现策略（如有需要），更新聚合节点，并刷新条目绑定器。在登录时加载实体列表后调用一次。
        /// </summary>
        public void Initialize(IReadOnlyList<long> currentEntityIds)
        {
            _tracker.InitializeBaseline(currentEntityIds);
            Refresh(currentEntityIds);
        }

        /// <summary>
        /// 在列表变化后重新计算聚合计数并刷新条目绑定器。
        /// 必须先使用完整实体列表调用一次 Initialize。
        /// </summary>
        public void Refresh(IReadOnlyList<long> currentEntityIds)
        {
            if (!_tracker.Initialized)
            {
                throw new RedDotException("在调用 Refresh 之前，请先使用完整实体列表调用 Initialize！");
            }

            var count = _tracker.CountNew(currentEntityIds);
            _system.SetCount(_aggregateNodeId, count);
            _contentGroup.MarkDirty();
        }

        public void MarkSeen(long entityId, IReadOnlyList<long> currentEntityIds)
        {
            _tracker.MarkSeen(entityId);
            Refresh(currentEntityIds);
        }

        public void MarkSeenBatch(IReadOnlyList<long> seenEntityIds, IReadOnlyList<long> currentEntityIds)
        {
            _tracker.MarkSeenBatch(seenEntityIds);
            Refresh(currentEntityIds);
        }

        public void MarkAllSeen(IReadOnlyList<long> currentEntityIds)
        {
            _tracker.MarkAllSeen(currentEntityIds);
            Refresh(currentEntityIds);
        }

        public void MarkUnseen(long entityId, IReadOnlyList<long> currentEntityIds)
        {
            _tracker.MarkUnseen(entityId);
            Refresh(currentEntityIds);
        }
    }
}

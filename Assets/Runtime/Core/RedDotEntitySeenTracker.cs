using System;
using System.Collections.Generic;

namespace RedDotFramework
{
    /// <summary>
    /// 跟踪一个桶中实体的已查看/新状态，例如背包物品 UID。
    /// 实体 ID 必须为正数。
    /// 启用 useWatermark 时，它们应在每个桶内单调递增；禁用后则使用精确的已查看集合。
    /// </summary>
    public sealed class RedDotEntitySeenTracker
    {
        private readonly IRedDotEntitySeenStore _store;
        private readonly string _bucket;
        private readonly bool _useWatermark;
        private RedDotEntitySeenState _state;

        public RedDotEntitySeenTracker(
            string bucket,
            IRedDotEntitySeenStore store,
            RedDotMissingSeenPolicy missingSeenPolicy = RedDotMissingSeenPolicy.ShowNew,
            bool useWatermark = true)
        {
            if (string.IsNullOrEmpty(bucket))
            {
                throw new ArgumentException("桶名称不能为空！", nameof(bucket));
            }

            _bucket = bucket;
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _useWatermark = useWatermark;
            MissingSeenPolicy = missingSeenPolicy;
            _state = store.Load(bucket) ?? new RedDotEntitySeenState();
        }

        public string Bucket => _bucket;

        public RedDotMissingSeenPolicy MissingSeenPolicy { get; }

        public bool Initialized => _state.Initialized;

        public long Watermark => _state.Watermark;

        public int SeenCount => _state.Seen.Count;

        public int UnseenCount => _state.Unseen.Count;

        public bool IsNew(long entityId)
        {
            ValidateEntityId(entityId);
            if (_state.Unseen.Contains(entityId))
            {
                return true;
            }

            if (_state.Seen.Contains(entityId))
            {
                return false;
            }

            if (!_state.Initialized)
            {
                return MissingSeenPolicy == RedDotMissingSeenPolicy.ShowNew;
            }

            if (_useWatermark && entityId <= _state.Watermark)
            {
                return false;
            }

            return true;
        }

        public bool IsSeen(long entityId)
        {
            return !IsNew(entityId);
        }

        /// <summary>
        /// 建立首次出现基线。如果基线已存在，则此操作为空操作。
        /// MissingSeenPolicy 仅在此处应用。
        /// </summary>
        public void InitializeBaseline(IReadOnlyList<long> currentEntityIds)
        {
            if (currentEntityIds == null)
            {
                throw new ArgumentNullException(nameof(currentEntityIds));
            }

            if (_state.Initialized)
            {
                return;
            }

            foreach (var t in currentEntityIds)
            {
                ValidateEntityId(t);
            }

            _state.Initialized = true;
            if (MissingSeenPolicy == RedDotMissingSeenPolicy.HideNew)
            {
                if (_useWatermark)
                {
                    long max = 0;
                    foreach (var id in currentEntityIds)
                    {
                        if (id > max)
                        {
                            max = id;
                        }
                    }

                    if (max > _state.Watermark)
                    {
                        _state.Watermark = max;
                    }

                    _state.Seen.RemoveWhere(id => id <= _state.Watermark);
                    _state.Unseen.RemoveWhere(id => id <= _state.Watermark);
                }
                else
                {
                    foreach (var id in currentEntityIds)
                    {
                        _state.Unseen.Remove(id);
                        _state.Seen.Add(id);
                    }
                }
            }
            else if (_useWatermark)
            {
                _state.Watermark = 0;
            }
            else
            {
                foreach (var id in currentEntityIds)
                {
                    _state.Seen.Remove(id);
                    _state.Unseen.Add(id);
                }
            }

            SaveState();
        }

        public void MarkSeen(long entityId)
        {
            ValidateEntityId(entityId);
            _state.Unseen.Remove(entityId);
            _state.Seen.Add(entityId);
            SaveState();
        }

        public void MarkSeenBatch(IReadOnlyList<long> entityIds)
        {
            if (entityIds == null)
            {
                throw new ArgumentNullException(nameof(entityIds));
            }

            if (entityIds.Count == 0)
            {
                return;
            }

            foreach (var id in entityIds)
            {
                ValidateEntityId(id);
                _state.Unseen.Remove(id);
                _state.Seen.Add(id);
            }

            SaveState();
        }

        public void MarkAllSeen(IReadOnlyList<long> currentEntityIds)
        {
            if (currentEntityIds == null)
            {
                throw new ArgumentNullException(nameof(currentEntityIds));
            }

            if (currentEntityIds.Count == 0)
            {
                return;
            }

            if (_useWatermark)
            {
                long max = 0;
                foreach (var id in currentEntityIds)
                {
                    ValidateEntityId(id);
                    if (id > max)
                    {
                        max = id;
                    }
                }

                MarkSeenThrough(max);
                return;
            }

            MarkSeenBatch(currentEntityIds);
        }

        /// <summary>
        /// 将所有直到并包括水位线在内的实体标记为已查看。
        /// 启用 useWatermark 时，这会压缩持久化状态。
        /// </summary>
        public void MarkSeenThrough(long watermark)
        {
            if (!_useWatermark)
            {
                throw new InvalidOperationException("使用 MarkSeenThrough 前必须启用 useWatermark。");
            }

            if (watermark <= 0)
            {
                return;
            }

            if (watermark > _state.Watermark)
            {
                _state.Watermark = watermark;
            }

            _state.Seen.RemoveWhere(id => id <= _state.Watermark);
            _state.Unseen.RemoveWhere(id => id <= _state.Watermark);
            SaveState();
        }

        public void MarkUnseen(long entityId)
        {
            ValidateEntityId(entityId);
            _state.Seen.Remove(entityId);
            _state.Unseen.Add(entityId);
            SaveState();
        }

        public int CountNew(IReadOnlyList<long> currentEntityIds)
        {
            if (currentEntityIds == null)
            {
                throw new ArgumentNullException(nameof(currentEntityIds));
            }

            var count = 0;
            foreach (var t in currentEntityIds)
            {
                if (IsNew(t))
                {
                    count++;
                }
            }

            return count;
        }

        public List<long> GetNewIds(IReadOnlyList<long> currentEntityIds)
        {
            if (currentEntityIds == null)
            {
                throw new ArgumentNullException(nameof(currentEntityIds));
            }

            var result = new List<long>();
            foreach (var id in currentEntityIds)
            {
                if (IsNew(id))
                {
                    result.Add(id);
                }
            }

            return result;
        }

        public RedDotEntitySeenState ExportState()
        {
            return _state.Clone();
        }

        public void ImportState(RedDotEntitySeenState imported)
        {
            _state = imported != null ? imported.Clone() : new RedDotEntitySeenState();
            SaveState();
        }

        public void Reset()
        {
            _state = new RedDotEntitySeenState();
            _store.Save(_bucket, null);
        }

        private void SaveState()
        {
            if (_useWatermark && _state.Watermark > 0)
            {
                _state.Seen.RemoveWhere(id => id <= _state.Watermark);
            }

            _store.Save(_bucket, _state);
        }

        private static void ValidateEntityId(long entityId)
        {
            if (entityId <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(entityId), "实体 ID 必须为正数！");
            }
        }
    }
}

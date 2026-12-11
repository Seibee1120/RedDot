using System.Collections.Generic;
using UnityEngine;

namespace RedDotFramework.Unity
{
    public sealed class PlayerPrefsRedDotSeenStore : IRedDotSeenBatchStore
    {
        private readonly string _prefix;
        private readonly Dictionary<RedDotId, bool> _cache = new();

        public PlayerPrefsRedDotSeenStore(string prefix)
        {
            _prefix = prefix ?? string.Empty;
        }

        public bool GetNew(RedDotId id)
        {
            if (_cache.TryGetValue(id, out var isNew))
            {
                return isNew;
            }

            isNew = PlayerPrefs.GetInt(GetKey(id), 0) != 0;
            _cache[id] = isNew;
            return isNew;
        }

        public void SetNew(RedDotId id, bool isNew)
        {
            if (_cache.TryGetValue(id, out var current) && current == isNew)
            {
                return;
            }

            _cache[id] = isNew;
            PlayerPrefs.SetInt(GetKey(id), isNew ? 1 : 0);
        }

        public void SetNewBatch(IReadOnlyList<RedDotId> ids, bool isNew)
        {
            if (ids == null)
            {
                return;
            }

            var value = isNew ? 1 : 0;
            foreach (var id in ids)
            {
                if (_cache.TryGetValue(id, out var current) && current == isNew)
                {
                    continue;
                }

                _cache[id] = isNew;
                PlayerPrefs.SetInt(GetKey(id), value);
            }
        }

        /// <summary>
        /// 丢弃内部缓存
        /// 在外部清除 PlayerPrefs 之后调用此方法
        /// </summary>
        public void ClearCache()
        {
            _cache.Clear();
        }

        private string GetKey(RedDotId id)
        {
            return _prefix + id.Value;
        }
    }
}

using System.Collections.Generic;

namespace RedDotFramework
{
    public sealed class InMemoryRedDotSeenStore : IRedDotSeenBatchStore
    {
        private readonly Dictionary<RedDotId, bool> _newStates = new();

        public bool GetNew(RedDotId id)
        {
            return _newStates.TryGetValue(id, out var isNew) && isNew;
        }

        public void SetNew(RedDotId id, bool isNew)
        {
            _newStates[id] = isNew;
        }

        public void SetNewBatch(IReadOnlyList<RedDotId> ids, bool isNew)
        {
            if (ids == null)
            {
                return;
            }

            foreach (var t in ids)
            {
                _newStates[t] = isNew;
            }
        }
    }
}

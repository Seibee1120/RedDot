using System.Collections.Generic;

namespace RedDotFramework
{
    public sealed class InMemoryRedDotSeenStore : IRedDotSeenStore
    {
        private readonly Dictionary<RedDotId, bool> newStates = new Dictionary<RedDotId, bool>();

        public bool GetNew(RedDotId id)
        {
            return newStates.TryGetValue(id, out bool isNew) && isNew;
        }

        public void SetNew(RedDotId id, bool isNew)
        {
            newStates[id] = isNew;
        }
    }
}

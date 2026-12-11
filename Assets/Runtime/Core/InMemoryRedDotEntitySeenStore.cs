using System.Collections.Generic;

namespace RedDotFramework
{
    public sealed class InMemoryRedDotEntitySeenStore : IRedDotEntitySeenStore
    {
        private readonly Dictionary<string, RedDotEntitySeenState> _states = new();

        public RedDotEntitySeenState Load(string bucket)
        {
            return _states.TryGetValue(bucket, out var state) ? state.Clone() : null;
        }

        public void Save(string bucket, RedDotEntitySeenState state)
        {
            if (state == null)
            {
                _states.Remove(bucket);
                return;
            }

            _states[bucket] = state.Clone();
        }
    }
}

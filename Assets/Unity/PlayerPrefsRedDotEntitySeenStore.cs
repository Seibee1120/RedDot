using UnityEngine;

namespace RedDotFramework.Unity
{
    public sealed class PlayerPrefsRedDotEntitySeenStore : IRedDotEntitySeenStore
    {
        private readonly string _prefix;

        public PlayerPrefsRedDotEntitySeenStore(string prefix)
        {
            _prefix = prefix ?? string.Empty;
        }

        public RedDotEntitySeenState Load(string bucket)
        {
            var value = PlayerPrefs.GetString(GetKey(bucket), string.Empty);
            return string.IsNullOrEmpty(value) ? null : RedDotEntitySeenState.Deserialize(value);
        }

        public void Save(string bucket, RedDotEntitySeenState state)
        {
            if (state == null)
            {
                PlayerPrefs.DeleteKey(GetKey(bucket));
                return;
            }

            PlayerPrefs.SetString(GetKey(bucket), state.Serialize());
        }

        public void Clear(string bucket)
        {
            PlayerPrefs.DeleteKey(GetKey(bucket));
        }

        private string GetKey(string bucket)
        {
            return _prefix + bucket;
        }
    }
}

using UnityEngine;

namespace RedDotFramework.Unity
{
    public sealed class PlayerPrefsRedDotSeenStore : IRedDotSeenStore
    {
        private readonly string prefix;

        public PlayerPrefsRedDotSeenStore(string prefix)
        {
            this.prefix = prefix ?? string.Empty;
        }

        public bool GetNew(RedDotId id)
        {
            return PlayerPrefs.GetInt(GetKey(id), 0) != 0;
        }

        public void SetNew(RedDotId id, bool isNew)
        {
            PlayerPrefs.SetInt(GetKey(id), isNew ? 1 : 0);
        }

        private string GetKey(RedDotId id)
        {
            return prefix + id.Value;
        }
    }
}

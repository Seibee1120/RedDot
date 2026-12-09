using System;
using UnityEngine;

namespace RedDotFramework.Unity
{
    public sealed class RedDotUnityHost : MonoBehaviour
    {
        public static RedDotUnityHost Instance { get; private set; }

        public static RedDotSystem System { get; private set; }

        public static event Action<RedDotSystem> SystemChanged;

        [SerializeField] private RedDotConfigAsset configAsset;
        [SerializeField] private int maxNodesPerFlush = 2048;
        [SerializeField] private bool dontDestroyOnLoad = true;

        private Func<RedDotConfig> configFactory;
        private IRedDotSeenStore seenStore;
        private RedDotValidationResult validation;

        public RedDotConfigAsset ConfigAsset => configAsset;

        public IRedDotSeenStore SeenStore => seenStore;

        public RedDotValidationResult Validation => validation;

        public static RedDotUnityHost Create()
        {
            if (Instance != null)
            {
                return Instance;
            }

            GameObject gameObject = new GameObject("RedDotHost");
            return gameObject.AddComponent<RedDotUnityHost>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            if (dontDestroyOnLoad)
            {
                DontDestroyOnLoad(gameObject);
            }

            if (configAsset != null)
            {
                Initialize(configAsset, maxNodesPerFlush);
            }
        }

        public void Initialize(RedDotConfigAsset asset, int maxNodes = 2048)
        {
            Initialize(() => asset != null ? asset.BuildConfig() : new RedDotConfig(), new PlayerPrefsRedDotSeenStore("rrt.reddot."), maxNodes);
            configAsset = asset;
        }

        public void Initialize(Func<RedDotConfig> factory, IRedDotSeenStore store, int maxNodes = 2048)
        {
            configAsset = null;
            configFactory = factory;
            seenStore = store ?? new InMemoryRedDotSeenStore();
            maxNodesPerFlush = maxNodes;
            Rebuild();
        }

        public static void ResetStatics()
        {
            System?.Dispose();
            System = null;
            SystemChanged = null;
            Instance = null;
        }

        public void ResetSystem()
        {
            if (configFactory == null)
            {
                return;
            }

            Rebuild();
        }

        private void Rebuild()
        {
            System?.Dispose();
            System = new RedDotSystem();
            RedDotConfig config = configFactory != null ? configFactory() : new RedDotConfig();
            validation = System.Initialize(config, seenStore);
            if (!validation.IsValid)
            {
                Debug.LogError($"Red dot config is invalid: {validation}");
            }

            SystemChanged?.Invoke(System);
        }

        private void LateUpdate()
        {
            System?.Flush(maxNodesPerFlush);
        }

        private void OnApplicationPause(bool pause)
        {
            if (pause)
            {
                PlayerPrefs.Save();
            }
        }

        private void OnApplicationQuit()
        {
            PlayerPrefs.Save();
        }

        private void OnDestroy()
        {
            if (Instance != this)
            {
                return;
            }

            System?.Dispose();
            System = null;
            SystemChanged = null;
            Instance = null;
        }
    }
}

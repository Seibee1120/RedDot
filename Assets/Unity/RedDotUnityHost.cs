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
        [SerializeField] private bool markInitialCountsAsNew;

        private Func<RedDotConfig> _configFactory;
        private IRedDotSeenStore _seenStore;
        private RedDotValidationResult _validation;

        public RedDotConfigAsset ConfigAsset => configAsset;

        public IRedDotSeenStore SeenStore => _seenStore;

        public RedDotValidationResult Validation => _validation;

        public static RedDotUnityHost Create()
        {
            if (Instance != null)
            {
                return Instance;
            }

            var gameObject = new GameObject("RedDotHost");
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
                Initialize(configAsset, maxNodesPerFlush, markInitialCountsAsNew);
            }
        }

        public void Initialize(RedDotConfigAsset asset, int maxNodes = 2048, bool markInitialCountsAsNew = false)
        {
            this.markInitialCountsAsNew = markInitialCountsAsNew;
            Initialize(() => asset != null ? asset.BuildConfig() : new RedDotConfig(), new PlayerPrefsRedDotSeenStore("rrt.reddot."), maxNodes, markInitialCountsAsNew);
            configAsset = asset;
        }

        public void Initialize(Func<RedDotConfig> factory, IRedDotSeenStore store, int maxNodes = 2048, bool markInitialCountsAsNew = false)
        {
            configAsset = null;
            _configFactory = factory;
            _seenStore = store ?? new InMemoryRedDotSeenStore();
            maxNodesPerFlush = maxNodes;
            this.markInitialCountsAsNew = markInitialCountsAsNew;
            Rebuild();
        }

        public static void ResetStatics()
        {
            var host = Instance;
            if (host != null)
            {
                host.enabled = false;
                if (Application.isPlaying)
                {
                    Destroy(host.gameObject);
                }
                else
                {
                    DestroyImmediate(host.gameObject);
                }
            }

            System?.Dispose();
            System = null;
            SystemChanged = null;
            Instance = null;
        }

        public void ResetSystem()
        {
            if (_configFactory == null)
            {
                return;
            }

            Rebuild();
        }

        private void Rebuild()
        {
            System?.Dispose();
            System = new RedDotSystem();
            var config = _configFactory != null ? _configFactory() : new RedDotConfig();
            _validation = System.Initialize(config, _seenStore, markInitialCountsAsNew);
            if (!_validation.IsValid)
            {
                Debug.LogError($"Red dot config is invalid: {_validation}");
            }
            else if (_validation.HasWarnings)
            {
                Debug.LogWarning($"Red dot config has warnings: {_validation}");
            }

            SystemChanged?.Invoke(System);
        }

        private void LateUpdate()
        {
            if (Instance != this)
            {
                return;
            }

            System?.Flush(maxNodesPerFlush);
        }

        private void OnApplicationPause(bool pause)
        {
            if (Instance == this && pause)
            {
                PlayerPrefs.Save();
            }
        }

        private void OnApplicationQuit()
        {
            if (Instance == this)
            {
                PlayerPrefs.Save();
            }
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

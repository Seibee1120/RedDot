using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RedDotFramework.Unity
{
    public sealed class RedDotBinder : MonoBehaviour
    {
        [SerializeField] private int nodeId;
        [SerializeField] private GameObject target;
        [SerializeField] private TMP_Text countText;

        private IDisposable _subscription;
        private Graphic _selfGraphic;

        private void OnEnable()
        {
            RedDotUnityHost.SystemChanged += OnSystemChanged;
            Subscribe();
        }

        private void Start()
        {
            Subscribe();
        }

        private void OnDisable()
        {
            RedDotUnityHost.SystemChanged -= OnSystemChanged;
            Unsubscribe();
        }

        public void Bind(int id)
        {
            nodeId = id;
            Unsubscribe();
            Subscribe();
        }

        public void Bind(int id, GameObject dotTarget, TMP_Text numberText = null)
        {
            nodeId = id;
            if (dotTarget != null)
            {
                target = dotTarget;
            }

            if (numberText != null)
            {
                countText = numberText;
            }

            Unsubscribe();
            Subscribe();
        }

        private void OnSystemChanged(RedDotSystem system)
        {
            Unsubscribe();
            Subscribe();
        }

        private void Subscribe()
        {
            if (nodeId == 0 || _subscription != null)
            {
                return;
            }

            var system = RedDotUnityHost.System;
            if (system == null)
            {
                return;
            }

            var id = new RedDotId(nodeId);
            if (!system.Contains(id))
            {
                Debug.LogError($"{name}: red dot node {nodeId} is not registered.");
                return;
            }

            _subscription = system.Subscribe(id, Apply);
            Apply(system.GetValue(id));
        }

        private void Unsubscribe()
        {
            _subscription?.Dispose();
            _subscription = null;
        }

        private void Apply(RedDotValue value)
        {
            if (target != null)
            {
                if (target == gameObject)
                {
                    if (_selfGraphic == null)
                    {
                        _selfGraphic = GetComponent<Graphic>();
                    }

                    if (_selfGraphic != null)
                    {
                        _selfGraphic.enabled = value.Has;
                    }
                }
                else
                {
                    target.SetActive(value.Has);
                }
            }

            if (countText != null)
            {
                countText.gameObject.SetActive(value.Has);
                countText.text = value.Count > 99 ? "99+" : value.Count.ToString();
            }
        }
    }
}

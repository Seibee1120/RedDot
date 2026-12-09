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

        private IDisposable subscription;
        private Graphic selfGraphic;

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
            if (nodeId == 0 || subscription != null)
            {
                return;
            }

            RedDotSystem system = RedDotUnityHost.System;
            if (system == null)
            {
                return;
            }

            RedDotId id = new RedDotId(nodeId);
            if (!system.Contains(id))
            {
                Debug.LogError($"{name}: red dot node {nodeId} is not registered.");
                return;
            }

            subscription = system.Subscribe(id, Apply);
            Apply(system.GetValue(id));
        }

        private void Unsubscribe()
        {
            subscription?.Dispose();
            subscription = null;
        }

        private void Apply(RedDotValue value)
        {
            if (target != null)
            {
                if (target == gameObject)
                {
                    if (selfGraphic == null)
                    {
                        selfGraphic = GetComponent<Graphic>();
                    }

                    if (selfGraphic != null)
                    {
                        selfGraphic.enabled = value.Has;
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

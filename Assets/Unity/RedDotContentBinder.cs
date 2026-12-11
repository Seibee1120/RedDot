using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RedDotFramework.Unity
{
    public sealed class RedDotContentBinder : MonoBehaviour
    {
        [SerializeField] private GameObject target;
        [SerializeField] private TMP_Text countText;

        private RedDotContentGroup _group;
        private Func<RedDotValue> _provider;
        private IDisposable _subscription;
        private Graphic _selfGraphic;

        private void OnEnable()
        {
            if (_group == null)
            {
                return;
            }

            Subscribe();
            Refresh();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        public void Bind(RedDotContentGroup contentGroup, Func<RedDotValue> valueProvider)
        {
            Unsubscribe();
            _group = contentGroup;
            _provider = valueProvider;
            Subscribe();
            Refresh();
        }

        public void Bind(RedDotContentGroup contentGroup, Func<RedDotValue> valueProvider, GameObject dotTarget, TMP_Text numberText = null)
        {
            if (dotTarget != null)
            {
                target = dotTarget;
            }

            if (numberText != null)
            {
                countText = numberText;
            }

            Bind(contentGroup, valueProvider);
        }

        public void Refresh()
        {
            Apply(_provider?.Invoke() ?? RedDotValue.Empty);
        }

        private void Subscribe()
        {
            if (_group == null || _subscription != null || !isActiveAndEnabled)
            {
                return;
            }

            _subscription = _group.Subscribe(Refresh);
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

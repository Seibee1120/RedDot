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

        private RedDotContentGroup group;
        private Func<RedDotValue> provider;
        private IDisposable subscription;
        private Graphic selfGraphic;

        private void OnDisable()
        {
            Unsubscribe();
        }

        public void Bind(RedDotContentGroup contentGroup, Func<RedDotValue> valueProvider)
        {
            Unsubscribe();
            group = contentGroup;
            provider = valueProvider;
            if (group != null)
            {
                subscription = group.Subscribe(Refresh);
            }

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
            Apply(provider != null ? provider() : RedDotValue.Empty);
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

using System;
using System.Collections.Generic;

namespace RedDotFramework
{
    public sealed class RedDotContentGroup
    {
        private readonly List<Action> listeners = new List<Action>();
        private readonly List<Action> buffer = new List<Action>();

        public int Version { get; private set; }

        public IDisposable Subscribe(Action listener)
        {
            if (listener == null)
            {
                throw new ArgumentNullException(nameof(listener));
            }

            listeners.Add(listener);
            return new RedDotSubscription(() => listeners.Remove(listener));
        }

        public void MarkDirty()
        {
            Version++;
            buffer.Clear();
            buffer.AddRange(listeners);
            for (int i = 0; i < buffer.Count; i++)
            {
                buffer[i]?.Invoke();
            }

            buffer.Clear();
        }
    }
}

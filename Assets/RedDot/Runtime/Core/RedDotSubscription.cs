using System;

namespace RedDotFramework
{
    public sealed class RedDotSubscription : IDisposable
    {
        private Action dispose;

        internal RedDotSubscription(Action dispose)
        {
            this.dispose = dispose;
        }

        public void Dispose()
        {
            Action current = dispose;
            dispose = null;
            current?.Invoke();
        }
    }
}

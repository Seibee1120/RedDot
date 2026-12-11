using System;

namespace RedDotFramework
{
    public sealed class RedDotSubscription : IDisposable
    {
        private Action _dispose;

        internal RedDotSubscription(Action dispose)
        {
            _dispose = dispose;
        }

        public void Dispose()
        {
            var current = _dispose;
            _dispose = null;
            current?.Invoke();
        }
    }
}

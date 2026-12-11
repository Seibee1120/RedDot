using System;
using System.Collections.Generic;

namespace RedDotFramework
{
    public sealed class RedDotContentGroup
    {
        private const int MaxCoalescedPasses = 8;

        private readonly List<Action> _listeners = new();
        private readonly List<Action> _buffer = new();
        private bool _notifying;
        private bool _dirtyDuringNotify;

        public int Version { get; private set; }

        public IDisposable Subscribe(Action listener)
        {
            if (listener == null)
            {
                throw new ArgumentNullException(nameof(listener));
            }

            _listeners.Add(listener);
            return new RedDotSubscription(() => _listeners.Remove(listener));
        }

        public void MarkDirty()
        {
            Version++;
            if (_notifying)
            {
                _dirtyDuringNotify = true;
                return;
            }

            _notifying = true;
            try
            {
                var passes = 0;
                do
                {
                    _dirtyDuringNotify = false;
                    _buffer.Clear();
                    _buffer.AddRange(_listeners);

                    Exception error = null;
                    foreach (var t in _buffer)
                    {
                        try
                        {
                            t?.Invoke();
                        }
                        catch (Exception exception)
                        {
                            error ??= exception;
                        }
                    }

                    _buffer.Clear();
                    passes++;
                    if (error != null)
                    {
                        throw error;
                    }
                }
                while (_dirtyDuringNotify && passes < MaxCoalescedPasses);

                if (_dirtyDuringNotify)
                {
                    _dirtyDuringNotify = false;
                    throw new RedDotException("RedDotContentGroup 的通知未能收敛，请检查那些在每次通知时都调用 MarkDirty 的监听器。");
                }
            }
            finally
            {
                _notifying = false;
                _buffer.Clear();
            }
        }
    }
}

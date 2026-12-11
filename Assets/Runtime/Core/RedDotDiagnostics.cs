namespace RedDotFramework
{
    public sealed class RedDotDiagnostics
    {
        public int NodeCount { get; internal set; }

        public int DirtyCount { get; internal set; }

        public int SubscriberCount { get; internal set; }

        public int LastProcessedNodes { get; internal set; }

        public int LastNotificationCount { get; internal set; }

        public double LastFlushMilliseconds { get; internal set; }

        public long FlushCount { get; internal set; }

        public long TotalProcessedNodes { get; internal set; }

        public long TotalNotifications { get; internal set; }

        internal void Reset()
        {
            NodeCount = 0;
            DirtyCount = 0;
            SubscriberCount = 0;
            LastProcessedNodes = 0;
            LastNotificationCount = 0;
            LastFlushMilliseconds = 0;
            FlushCount = 0;
            TotalProcessedNodes = 0;
            TotalNotifications = 0;
        }
    }
}

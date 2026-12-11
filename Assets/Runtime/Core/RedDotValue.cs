namespace RedDotFramework
{
    public readonly struct RedDotValue
    {
        public static readonly RedDotValue Empty = new RedDotValue(0, false);

        public int Count { get; }

        public bool Has => Count > 0;

        public bool IsNew { get; }

        public RedDotValue(int count, bool isNew)
        {
            Count = count < 0 ? 0 : count;
            IsNew = isNew;
        }

        public override string ToString()
        {
            return $"Count={Count}, IsNew={IsNew}";
        }
    }
}

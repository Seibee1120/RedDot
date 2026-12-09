namespace RedDotFramework
{
    public interface IRedDotSeenStore
    {
        bool GetNew(RedDotId id);

        void SetNew(RedDotId id, bool isNew);
    }
}

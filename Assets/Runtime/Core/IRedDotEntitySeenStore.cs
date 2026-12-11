namespace RedDotFramework
{
    /// <summary>
    /// 为命名桶（例如 "backpack"）持久化每个实体的已查看状态。
    /// 实现应在加载和保存时克隆状态，以免调用方意外修改已持久化的数据。
    /// </summary>
    public interface IRedDotEntitySeenStore
    {
        /// <summary>当该桶没有已持久化的状态时，返回 null。</summary>
        RedDotEntitySeenState Load(string bucket);

        /// <summary>持久化该状态。传入 null 会删除该桶。</summary>
        void Save(string bucket, RedDotEntitySeenState state);
    }
}

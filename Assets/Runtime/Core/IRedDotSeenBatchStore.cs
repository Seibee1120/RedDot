using System.Collections.Generic;

namespace RedDotFramework
{
    /// <summary>
    /// 针对“已查看”状态存储的可选扩展，可在一次调用中持久化多个节点状态。
    /// 使用此方法时，实现应避免逐键（per-key）执行 I/O。
    /// </summary>
    public interface IRedDotSeenBatchStore : IRedDotSeenStore
    {
        void SetNewBatch(IReadOnlyList<RedDotId> ids, bool isNew);
    }
}

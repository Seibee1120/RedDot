namespace RedDotFramework
{
    /// <summary>
    /// 当某个实体桶尚无已持久化的“已查看”基线时采用的策略，例如在新设备上、服务器状态尚不可用时。
    /// </summary>
    public enum RedDotMissingSeenPolicy
    {
        /// <summary>在实体被标记为已查看之前，将所有当前实体视为新实体。</summary>
        ShowNew = 0,

        /// <summary>将所有当前实体视为已查看，并且只显示在基线之后获取的实体。</summary>
        HideNew = 1,
    }
}

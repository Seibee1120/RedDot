namespace RedDotFramework
{
    // 父红点的聚合策略枚举
    public enum RedDotAggregation
    {
        Sum = 0, // 父红点数值 = 所有子红点数值之和
        Any = 1, // 任意一个子红点亮，父红点就亮
        Max = 2, // 父红点数值 = 所有子红点数值中的最大值
    }
}

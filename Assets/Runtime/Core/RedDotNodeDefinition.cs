using System;

namespace RedDotFramework
{
    /// <summary>
    /// 红点配置数据结构
    /// </summary>
    [Serializable]
    public sealed class RedDotNodeDefinition
    {
        public int id;
        public string name;
        public int[] parents;
        public RedDotAggregation aggregation;
        public RedDotAuthority authority;
        public int priority;

        public RedDotNodeDefinition(int id)
        {
            this.id = id;
            name = string.Empty;
            parents = Array.Empty<int>();
            aggregation = RedDotAggregation.Sum;
            authority = RedDotAuthority.Local;
        }

        public RedDotNodeDefinition WithName(string name)
        {
            this.name = name;
            return this;
        }

        public RedDotNodeDefinition WithParents(params int[] parents)
        {
            this.parents = parents ?? Array.Empty<int>();
            return this;
        }

        public RedDotNodeDefinition WithAggregation(RedDotAggregation aggregation)
        {
            this.aggregation = aggregation;
            return this;
        }

        public RedDotNodeDefinition WithAuthority(RedDotAuthority authority)
        {
            this.authority = authority;
            return this;
        }

        public RedDotNodeDefinition WithPriority(int priority)
        {
            this.priority = priority;
            return this;
        }
    }
}

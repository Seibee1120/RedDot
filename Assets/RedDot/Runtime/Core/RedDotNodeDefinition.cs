using System;

namespace RedDotFramework
{
    [Serializable]
    public sealed class RedDotNodeDefinition
    {
        public int Id;
        public string Name;
        public int[] Parents;
        public RedDotAggregation Aggregation;
        public RedDotAuthority Authority;
        public int Priority;

        public RedDotNodeDefinition(int id)
        {
            Id = id;
            Name = string.Empty;
            Parents = Array.Empty<int>();
            Aggregation = RedDotAggregation.Sum;
            Authority = RedDotAuthority.Local;
        }

        public RedDotNodeDefinition WithName(string name)
        {
            Name = name;
            return this;
        }

        public RedDotNodeDefinition WithParents(params int[] parents)
        {
            Parents = parents ?? Array.Empty<int>();
            return this;
        }

        public RedDotNodeDefinition WithAggregation(RedDotAggregation aggregation)
        {
            Aggregation = aggregation;
            return this;
        }

        public RedDotNodeDefinition WithAuthority(RedDotAuthority authority)
        {
            Authority = authority;
            return this;
        }

        public RedDotNodeDefinition WithPriority(int priority)
        {
            Priority = priority;
            return this;
        }
    }
}

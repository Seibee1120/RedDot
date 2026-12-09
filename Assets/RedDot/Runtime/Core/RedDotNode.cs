using System;
using System.Collections.Generic;

namespace RedDotFramework
{
    internal sealed class RedDotNode
    {
        public RedDotId Id;
        public string Name;
        public RedDotAggregation Aggregation;
        public RedDotAuthority Authority;
        public int Priority;
        public List<RedDotId> Parents;
        public List<RedDotId> Children;
        public int BaseCount;
        public int AggregateCount;
        public bool OwnNew;
        public bool IsNew;
        public int ChildSum;
        public int ChildHasCount;
        public int ChildNewCount;
        public int RemainingChildren;
        public int TopologicalIndex;
        public Func<int> Evaluator;

        public RedDotNode(RedDotId id)
        {
            Id = id;
            Name = string.Empty;
            Parents = new List<RedDotId>();
            Children = new List<RedDotId>();
        }
    }
}

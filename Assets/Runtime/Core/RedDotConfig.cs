using System;
using System.Collections.Generic;

namespace RedDotFramework
{
    public sealed class RedDotConfig
    {
        private readonly List<RedDotNodeDefinition> _nodes;

        public RedDotConfig()
        {
            _nodes = new List<RedDotNodeDefinition>();
        }

        public RedDotConfig(IEnumerable<RedDotNodeDefinition> definitions)
        {
            _nodes = new List<RedDotNodeDefinition>(definitions ?? Array.Empty<RedDotNodeDefinition>());
        }

        public IReadOnlyList<RedDotNodeDefinition> Nodes => _nodes;

        public RedDotConfig Add(RedDotNodeDefinition definition)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }

            _nodes.Add(definition);
            return this;
        }

        public RedDotConfig Add(int id, params int[] parents)
        {
            return Add(new RedDotNodeDefinition(id).WithParents(parents));
        }
    }
}

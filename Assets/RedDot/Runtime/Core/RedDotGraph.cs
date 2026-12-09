using System;
using System.Collections.Generic;

namespace RedDotFramework
{
    internal sealed class RedDotGraph
    {
        public readonly Dictionary<RedDotId, RedDotNode> Nodes;
        public readonly List<RedDotNode> TopologicalOrder;

        private RedDotGraph(Dictionary<RedDotId, RedDotNode> nodes, List<RedDotNode> topologicalOrder)
        {
            Nodes = nodes;
            TopologicalOrder = topologicalOrder;
        }

        public static RedDotGraph Build(RedDotConfig config, out RedDotValidationResult validation)
        {
            validation = RedDotConfigValidator.Validate(config);
            if (!validation.IsValid)
            {
                return null;
            }

            List<RedDotNodeDefinition> definitions = new List<RedDotNodeDefinition>(config.Nodes);
            definitions.Sort((left, right) => left.Id.CompareTo(right.Id));

            Dictionary<RedDotId, RedDotNode> nodes = new Dictionary<RedDotId, RedDotNode>();
            for (int i = 0; i < definitions.Count; i++)
            {
                RedDotNodeDefinition definition = definitions[i];
                RedDotNode node = new RedDotNode(new RedDotId(definition.Id))
                {
                    Name = definition.Name ?? string.Empty,
                    Aggregation = definition.Aggregation,
                    Authority = definition.Authority,
                    Priority = definition.Priority,
                };
                nodes.Add(node.Id, node);
            }

            for (int i = 0; i < definitions.Count; i++)
            {
                RedDotNodeDefinition definition = definitions[i];
                RedDotNode node = nodes[new RedDotId(definition.Id)];
                int[] parents = definition.Parents ?? Array.Empty<int>();
                for (int j = 0; j < parents.Length; j++)
                {
                    RedDotId parentId = new RedDotId(parents[j]);
                    RedDotNode parent = nodes[parentId];
                    if (!node.Parents.Contains(parentId))
                    {
                        node.Parents.Add(parentId);
                    }

                    if (!parent.Children.Contains(node.Id))
                    {
                        parent.Children.Add(node.Id);
                    }
                }
            }

            List<RedDotNode> sortedNodes = new List<RedDotNode>(nodes.Values);
            sortedNodes.Sort((left, right) => left.Id.CompareTo(right.Id));

            SortedSet<int> ready = new SortedSet<int>();
            for (int i = 0; i < sortedNodes.Count; i++)
            {
                RedDotNode node = sortedNodes[i];
                node.Parents.Sort();
                node.Children.Sort();
                node.RemainingChildren = node.Children.Count;
                if (node.RemainingChildren == 0)
                {
                    ready.Add(node.Id.Value);
                }
            }

            List<RedDotNode> order = new List<RedDotNode>(sortedNodes.Count);
            while (ready.Count > 0)
            {
                int id = ready.Min;
                ready.Remove(id);
                RedDotNode node = nodes[new RedDotId(id)];
                node.TopologicalIndex = order.Count;
                order.Add(node);

                for (int i = 0; i < node.Parents.Count; i++)
                {
                    RedDotNode parent = nodes[node.Parents[i]];
                    parent.RemainingChildren--;
                    if (parent.RemainingChildren == 0)
                    {
                        ready.Add(parent.Id.Value);
                    }
                }
            }

            if (order.Count != sortedNodes.Count)
            {
                validation.Add("Cycle detected while building red dot hierarchy.");
                return null;
            }

            return new RedDotGraph(nodes, order);
        }
    }
}

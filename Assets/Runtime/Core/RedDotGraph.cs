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
            // 验证 config 数据是否有 error
            validation = RedDotConfigValidator.Validate(config);
            if (!validation.IsValid)
            {
                return null;
            }

            // 接受 config 中的红点配置
            var definitions = new List<RedDotNodeDefinition>(config.Nodes);
            definitions.Sort((left, right) => left.id.CompareTo(right.id));

            // RedDotNodeDefinition 转 RedDotNode
            var nodes = new Dictionary<RedDotId, RedDotNode>();
            foreach (var definition in definitions)
            {
                var node = new RedDotNode(new RedDotId(definition.id))
                {
                    Name = definition.name ?? string.Empty,
                    Aggregation = definition.aggregation,
                    Authority = definition.authority,
                    Priority = definition.priority,
                };
                nodes.Add(node.Id, node);
            }

            // 从 RedDotNodeDefinition 的 int[] 转化为 RedDotNode 的 List<RedDotId>, 并拓展 Children 数据
            foreach (var definition in definitions)
            {
                var node = nodes[new RedDotId(definition.id)];
                var parents = definition.parents ?? Array.Empty<int>();
                foreach (var t in parents)
                {
                    var parentId = new RedDotId(t);
                    var parent = nodes[parentId];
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

            var sortedNodes = new List<RedDotNode>(nodes.Values);
            sortedNodes.Sort((left, right) => left.Id.CompareTo(right.Id));

            var ready = new SortedSet<int>();
            foreach (var node in sortedNodes)
            {
                node.Parents.Sort();
                node.Children.Sort();
                node.RemainingChildren = node.Children.Count;
                if (node.RemainingChildren == 0)
                {
                    ready.Add(node.Id.Value);
                }
            }

            var order = new List<RedDotNode>(sortedNodes.Count);
            while (ready.Count > 0)
            {
                var id = ready.Min;
                ready.Remove(id);
                var node = nodes[new RedDotId(id)];
                node.TopologicalIndex = order.Count;
                order.Add(node);

                foreach (var t in node.Parents)
                {
                    var parent = nodes[t];
                    parent.RemainingChildren--;
                    if (parent.RemainingChildren == 0)
                    {
                        ready.Add(parent.Id.Value);
                    }
                }
            }

            // 环检测
            if (order.Count != sortedNodes.Count)
            {
                validation.Add("构建红点层级时检测到环！");
                return null;
            }

            return new RedDotGraph(nodes, order);
        }
    }
}

using System;
using System.Collections.Generic;

namespace RedDotFramework
{
    public static class RedDotConfigValidator
    {
        public static RedDotValidationResult Validate(RedDotConfig config)
        {
            var result = new RedDotValidationResult();
            if (config == null)
            {
                result.Add("配置为空。");
                return result;
            }

            var definitions = new Dictionary<int, RedDotNodeDefinition>();
            foreach (var definition in config.Nodes)
            {
                if (definition == null)
                {
                    result.Add("配置中包含空的节点定义。");
                    continue;
                }

                if (definition.id <= 0)
                {
                    result.Add($"节点 id {definition.id} 必须大于 0。");
                    continue;
                }

                if (definitions.ContainsKey(definition.id))
                {
                    result.Add($"节点 id {definition.id} 重复。");
                    continue;
                }

                definitions.Add(definition.id, definition);
            }

            foreach (var definition in definitions.Values)
            {
                var parents = definition.parents ?? Array.Empty<int>();
                foreach (var parentId in parents)
                {
                    if (parentId == definition.id)
                    {
                        result.Add($"节点 {definition.id} 不能作为自己的父节点。");
                        continue;
                    }

                    if (!definitions.ContainsKey(parentId))
                    {
                        result.Add($"节点 {definition.id} 引用了不存在的父节点 {parentId}。");
                    }
                }
            }

            var remainingChildren = new Dictionary<int, int>();
            foreach (var definition in definitions.Values)
            {
                remainingChildren[definition.id] = 0;
            }

            foreach (var definition in definitions.Values)
            {
                var parents = definition.parents ?? Array.Empty<int>();
                foreach (var t in parents)
                {
                    if (definitions.ContainsKey(t))
                    {
                        remainingChildren[t]++;
                    }
                }
            }

            var queue = new Queue<int>();
            foreach (var pair in remainingChildren)
            {
                if (pair.Value == 0)
                {
                    queue.Enqueue(pair.Key);
                }
            }

            var visited = 0;
            while (queue.Count > 0)
            {
                var id = queue.Dequeue();
                visited++;
                var definition = definitions[id];
                var parents = definition.parents ?? Array.Empty<int>();
                foreach (var t in parents)
                {
                    if (!definitions.ContainsKey(t))
                    {
                        continue;
                    }

                    remainingChildren[t]--;
                    if (remainingChildren[t] == 0)
                    {
                        queue.Enqueue(t);
                    }
                }
            }

            if (visited != definitions.Count)
            {
                result.Add("红点层级结构中检测到循环引用。");
            }

            if (result.IsValid)
            {
                AddMultiParentSumWarnings(definitions, result);
            }

            return result;
        }

        private static void AddMultiParentSumWarnings(Dictionary<int, RedDotNodeDefinition> definitions, RedDotValidationResult result)
        {
            var visited = new HashSet<int>();
            var stack = new Stack<int>();
            foreach (var definition in definitions.Values)
            {
                var parents = definition.parents;
                if (parents == null || parents.Length < 2)
                {
                    continue;
                }

                var distinctParents = new HashSet<int>();
                foreach (var t in parents)
                {
                    if (t != definition.id && definitions.ContainsKey(t))
                    {
                        distinctParents.Add(t);
                    }
                }

                if (distinctParents.Count < 2)
                {
                    continue;
                }

                visited.Clear();
                stack.Clear();
                foreach (var parentId in distinctParents)
                {
                    stack.Push(parentId);
                }

                var hasSumAncestor = false;
                while (stack.Count > 0)
                {
                    var currentId = stack.Pop();
                    if (!visited.Add(currentId))
                    {
                        continue;
                    }

                    if (!definitions.TryGetValue(currentId, out RedDotNodeDefinition current))
                    {
                        continue;
                    }

                    if (current.aggregation == RedDotAggregation.Sum)
                    {
                        hasSumAncestor = true;
                        break;
                    }

                    var currentParents = current.parents;
                    if (currentParents == null)
                    {
                        continue;
                    }

                    foreach (var t in currentParents)
                    {
                        stack.Push(t);
                    }
                }

                if (hasSumAncestor)
                {
                    result.AddWarning($"节点 {definition.id} 有 {distinctParents.Count} 个父节点；在 Sum 类型的祖先节点中，它可能会按每条路径各计数一次。请确认汇聚语义，如需唯一计数，请在汇聚点使用 Any。");
                }
            }
        }
    }
}

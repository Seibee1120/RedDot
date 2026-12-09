using System;
using System.Collections.Generic;

namespace RedDotFramework
{
    public static class RedDotConfigValidator
    {
        public static RedDotValidationResult Validate(RedDotConfig config)
        {
            RedDotValidationResult result = new RedDotValidationResult();
            if (config == null)
            {
                result.Add("Config is null.");
                return result;
            }

            Dictionary<int, RedDotNodeDefinition> definitions = new Dictionary<int, RedDotNodeDefinition>();
            foreach (RedDotNodeDefinition definition in config.Nodes)
            {
                if (definition == null)
                {
                    result.Add("Config contains a null node definition.");
                    continue;
                }

                if (definition.Id <= 0)
                {
                    result.Add($"Node id {definition.Id} must be greater than zero.");
                    continue;
                }

                if (definitions.ContainsKey(definition.Id))
                {
                    result.Add($"Duplicate node id {definition.Id}.");
                    continue;
                }

                definitions.Add(definition.Id, definition);
            }

            foreach (RedDotNodeDefinition definition in definitions.Values)
            {
                int[] parents = definition.Parents ?? Array.Empty<int>();
                for (int i = 0; i < parents.Length; i++)
                {
                    int parentId = parents[i];
                    if (parentId == definition.Id)
                    {
                        result.Add($"Node {definition.Id} cannot be its own parent.");
                        continue;
                    }

                    if (!definitions.ContainsKey(parentId))
                    {
                        result.Add($"Node {definition.Id} references missing parent {parentId}.");
                    }
                }
            }

            Dictionary<int, int> remainingChildren = new Dictionary<int, int>();
            foreach (RedDotNodeDefinition definition in definitions.Values)
            {
                remainingChildren[definition.Id] = 0;
            }

            foreach (RedDotNodeDefinition definition in definitions.Values)
            {
                int[] parents = definition.Parents ?? Array.Empty<int>();
                for (int i = 0; i < parents.Length; i++)
                {
                    if (definitions.ContainsKey(parents[i]))
                    {
                        remainingChildren[parents[i]]++;
                    }
                }
            }

            Queue<int> queue = new Queue<int>();
            foreach (KeyValuePair<int, int> pair in remainingChildren)
            {
                if (pair.Value == 0)
                {
                    queue.Enqueue(pair.Key);
                }
            }

            int visited = 0;
            while (queue.Count > 0)
            {
                int id = queue.Dequeue();
                visited++;
                RedDotNodeDefinition definition = definitions[id];
                int[] parents = definition.Parents ?? Array.Empty<int>();
                for (int i = 0; i < parents.Length; i++)
                {
                    if (!definitions.ContainsKey(parents[i]))
                    {
                        continue;
                    }

                    remainingChildren[parents[i]]--;
                    if (remainingChildren[parents[i]] == 0)
                    {
                        queue.Enqueue(parents[i]);
                    }
                }
            }

            if (visited != definitions.Count)
            {
                result.Add("Cycle detected in red dot hierarchy.");
            }

            return result;
        }
    }
}

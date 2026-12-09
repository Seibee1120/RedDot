using System;
using UnityEngine;

namespace RedDotFramework.Unity
{
    [CreateAssetMenu(menuName = "Tools/Red Dot Config", fileName = "RedDotConfig")]
    public sealed class RedDotConfigAsset : ScriptableObject
    {
        [SerializeField] private RedDotNodeAsset[] nodes = Array.Empty<RedDotNodeAsset>();

        public RedDotNodeAsset[] Nodes => nodes;

        public void SetNodes(RedDotNodeAsset[] value)
        {
            nodes = value ?? Array.Empty<RedDotNodeAsset>();
        }

        public RedDotConfig BuildConfig()
        {
            RedDotConfig config = new RedDotConfig();
            if (nodes == null)
            {
                return config;
            }

            for (int i = 0; i < nodes.Length; i++)
            {
                RedDotNodeAsset node = nodes[i];
                if (node == null)
                {
                    continue;
                }

                config.Add(node.ToDefinition());
            }

            return config;
        }
    }

    [Serializable]
    public sealed class RedDotNodeAsset
    {
        public int id;
        public string name;
        public int[] parents;
        public RedDotAggregation aggregation;
        public RedDotAuthority authority;
        public int priority;

        public RedDotNodeDefinition ToDefinition()
        {
            return new RedDotNodeDefinition(id)
                .WithName(name)
                .WithParents(parents)
                .WithAggregation(aggregation)
                .WithAuthority(authority)
                .WithPriority(priority);
        }
    }
}

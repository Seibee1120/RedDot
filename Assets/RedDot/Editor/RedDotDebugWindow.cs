using System.Collections.Generic;
using RedDotFramework.Unity;
using UnityEditor;
using UnityEngine;

namespace RedDotFramework.Editor
{
    public sealed class RedDotDebugWindow : EditorWindow
    {
        private readonly Dictionary<int, RedDotNodeDefinition> definitions = new Dictionary<int, RedDotNodeDefinition>();
        private readonly Dictionary<int, List<RedDotNodeDefinition>> children = new Dictionary<int, List<RedDotNodeDefinition>>();
        private readonly HashSet<int> drawn = new HashSet<int>();

        private string search = string.Empty;
        private Vector2 scroll;

        [MenuItem("Tools/Red Dot/Debug Window")]
        private static void Open()
        {
            GetWindow<RedDotDebugWindow>("Red Dot").Show();
        }

        private void OnInspectorUpdate()
        {
            if (Application.isPlaying && RedDotUnityHost.System != null)
            {
                Repaint();
            }
        }

        private void OnGUI()
        {
            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox("Enter Play Mode to inspect runtime red dots.", MessageType.Info);
                return;
            }

            RedDotSystem system = RedDotUnityHost.System;
            if (system == null)
            {
                EditorGUILayout.HelpBox("Red dot system is not initialized.", MessageType.Warning);
                return;
            }

            DrawToolbar(system);
            EditorGUILayout.Space();
            DrawDiagnostics(system);
            EditorGUILayout.Space();
            search = EditorGUILayout.TextField("Search", search);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            BuildIndex(system);
            if (string.IsNullOrEmpty(search))
            {
                DrawTree(system);
            }
            else
            {
                DrawSearchResults(system);
            }

            EditorGUILayout.EndScrollView();
        }

        private void DrawToolbar(RedDotSystem system)
        {
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Flush"))
            {
                system.Flush();
            }

            if (GUILayout.Button("Reset System"))
            {
                RedDotUnityHost.Instance?.ResetSystem();
            }

            if (GUILayout.Button("Clear All"))
            {
                IReadOnlyList<RedDotNodeDefinition> list = system.Definitions;
                for (int i = 0; i < list.Count; i++)
                {
                    system.SetCount(list[i].Id, 0, true);
                }
            }

            EditorGUILayout.EndHorizontal();
        }

        private void DrawDiagnostics(RedDotSystem system)
        {
            RedDotDiagnostics diagnostics = system.Diagnostics;
            EditorGUILayout.LabelField("Nodes", diagnostics.NodeCount.ToString());
            EditorGUILayout.LabelField("Pending", diagnostics.DirtyCount.ToString());
            EditorGUILayout.LabelField("Subscribers", diagnostics.SubscriberCount.ToString());
            EditorGUILayout.LabelField("Last Flush", $"{diagnostics.LastFlushMilliseconds:F3} ms");
            EditorGUILayout.LabelField("Last Processed", diagnostics.LastProcessedNodes.ToString());
            EditorGUILayout.LabelField("Last Notifications", diagnostics.LastNotificationCount.ToString());
            EditorGUILayout.LabelField("Total Flushes", diagnostics.FlushCount.ToString());
        }

        private void BuildIndex(RedDotSystem system)
        {
            definitions.Clear();
            children.Clear();
            drawn.Clear();

            IReadOnlyList<RedDotNodeDefinition> list = system.Definitions;
            for (int i = 0; i < list.Count; i++)
            {
                RedDotNodeDefinition definition = list[i];
                definitions[definition.Id] = definition;
                children[definition.Id] = new List<RedDotNodeDefinition>();
            }

            for (int i = 0; i < list.Count; i++)
            {
                RedDotNodeDefinition definition = list[i];
                int[] parents = definition.Parents;
                if (parents == null)
                {
                    continue;
                }

                for (int j = 0; j < parents.Length; j++)
                {
                    if (children.TryGetValue(parents[j], out List<RedDotNodeDefinition> childList))
                    {
                        childList.Add(definition);
                    }
                }
            }

            foreach (KeyValuePair<int, List<RedDotNodeDefinition>> pair in children)
            {
                pair.Value.Sort((left, right) => left.Id.CompareTo(right.Id));
            }
        }

        private void DrawTree(RedDotSystem system)
        {
            IReadOnlyList<RedDotNodeDefinition> list = system.Definitions;
            for (int i = 0; i < list.Count; i++)
            {
                RedDotNodeDefinition definition = list[i];
                if (definition.Parents == null || definition.Parents.Length == 0)
                {
                    DrawNode(system, definition, 0);
                }
            }

            for (int i = 0; i < list.Count; i++)
            {
                RedDotNodeDefinition definition = list[i];
                if (!drawn.Contains(definition.Id))
                {
                    DrawNode(system, definition, 0);
                }
            }
        }

        private void DrawNode(RedDotSystem system, RedDotNodeDefinition definition, int depth)
        {
            if (!drawn.Add(definition.Id))
            {
                return;
            }

            DrawRow(system, definition, depth);
            if (!children.TryGetValue(definition.Id, out List<RedDotNodeDefinition> list))
            {
                return;
            }

            for (int i = 0; i < list.Count; i++)
            {
                DrawNode(system, list[i], depth + 1);
            }
        }

        private void DrawSearchResults(RedDotSystem system)
        {
            foreach (KeyValuePair<int, RedDotNodeDefinition> pair in definitions)
            {
                RedDotNodeDefinition definition = pair.Value;
                if (Matches(definition))
                {
                    DrawRow(system, definition, 0);
                }
            }
        }

        private bool Matches(RedDotNodeDefinition definition)
        {
            string name = definition.Name ?? string.Empty;
            return name.IndexOf(search, System.StringComparison.OrdinalIgnoreCase) >= 0
                || definition.Id.ToString().IndexOf(search, System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void DrawRow(RedDotSystem system, RedDotNodeDefinition definition, int depth)
        {
            RedDotValue value = system.GetValue(definition.Id);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(depth * 16);
            string name = string.IsNullOrEmpty(definition.Name) ? definition.Id.ToString() : definition.Name;
            string label = $"{name} ({definition.Id}) {definition.Aggregation} {definition.Authority}";
            if (value.IsNew)
            {
                label += " NEW";
            }

            EditorGUILayout.LabelField(label, GUILayout.MinWidth(260));
            EditorGUILayout.LabelField(value.Count.ToString(), GUILayout.Width(48));
            if (GUILayout.Button("+", GUILayout.Width(24)))
            {
                system.SetCount(definition.Id, value.Count + 1, true);
            }

            if (GUILayout.Button("-", GUILayout.Width(24)))
            {
                system.SetCount(definition.Id, value.Count - 1, true);
            }

            if (GUILayout.Button("0", GUILayout.Width(24)))
            {
                system.SetCount(definition.Id, 0, true);
            }

            if (GUILayout.Button("Seen", GUILayout.Width(48)))
            {
                system.SetSeen(definition.Id, true);
            }

            EditorGUILayout.EndHorizontal();
        }
    }
}

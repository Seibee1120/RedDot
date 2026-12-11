using RedDotFramework.Unity;
using UnityEditor;
using UnityEngine;

namespace RedDotFramework.Editor
{
    [CustomEditor(typeof(RedDotConfigAsset))]
    public sealed class RedDotConfigAssetEditor : UnityEditor.Editor
    {
        private SerializedProperty _nodes;

        private void OnEnable()
        {
            _nodes = serializedObject.FindProperty("nodes");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.PropertyField(_nodes, true);
            serializedObject.ApplyModifiedProperties();

            EditorGUILayout.Space();
            if (GUILayout.Button("Validate"))
            {
                Validate();
            }

            if (GUILayout.Button("Add Sample Nodes"))
            {
                AddSampleNodes();
            }
        }

        private void Validate()
        {
            RedDotConfigAsset asset = (RedDotConfigAsset)target;
            RedDotValidationResult result = RedDotConfigValidator.Validate(asset.BuildConfig());
            if (!result.IsValid)
            {
                Debug.LogError($"{asset.name}: invalid\n{result}", asset);
            }
            else if (result.HasWarnings)
            {
                Debug.LogWarning($"{asset.name}: valid with warnings\n{result}", asset);
            }
            else
            {
                Debug.Log($"{asset.name}: valid", asset);
            }
        }

        private void AddSampleNodes()
        {
            RedDotConfigAsset asset = (RedDotConfigAsset)target;
            asset.SetNodes(new[]
            {
                new RedDotNodeAsset { id = 1, name = "Root", aggregation = RedDotAggregation.Any },
                new RedDotNodeAsset { id = 2, name = "Mail", parents = new[] { 1 } },
                new RedDotNodeAsset { id = 3, name = "Weapon", parents = new[] { 1 } },
                new RedDotNodeAsset { id = 4, name = "Skill", parents = new[] { 1 } },
            });
            EditorUtility.SetDirty(asset);
            serializedObject.Update();
        }
    }
}

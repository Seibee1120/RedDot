using RedDotFramework.Unity;
using UnityEditor;
using UnityEngine;

namespace RedDotFramework.Editor
{
    [CustomEditor(typeof(RedDotConfigAsset))]
    public sealed class RedDotConfigAssetEditor : UnityEditor.Editor
    {
        private SerializedProperty nodes;

        private void OnEnable()
        {
            nodes = serializedObject.FindProperty("nodes");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.PropertyField(nodes, true);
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
            if (result.IsValid)
            {
                Debug.Log($"{asset.name}: valid", asset);
            }
            else
            {
                Debug.LogError($"{asset.name}: invalid\n{result}", asset);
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

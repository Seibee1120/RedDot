using RedDotFramework.Unity;
using UnityEditor;
using UnityEngine;

namespace RedDotFramework.Editor
{
    public static class RedDotValidatorMenu
    {
        [MenuItem("Tools/Red Dot/Validate Config Assets")]
        private static void ValidateAll()
        {
            string[] guids = AssetDatabase.FindAssets("t:RedDotConfigAsset");
            int valid = 0;
            int invalid = 0;
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                RedDotConfigAsset asset = AssetDatabase.LoadAssetAtPath<RedDotConfigAsset>(path);
                if (asset == null)
                {
                    continue;
                }

                RedDotValidationResult result = RedDotConfigValidator.Validate(asset.BuildConfig());
                if (!result.IsValid)
                {
                    invalid++;
                    Debug.LogError($"[RedDot] {path} invalid\n{result}", asset);
                }
                else if (result.HasWarnings)
                {
                    valid++;
                    Debug.LogWarning($"[RedDot] {path} valid with warnings\n{result}", asset);
                }
                else
                {
                    valid++;
                    Debug.Log($"[RedDot] {path} valid", asset);
                }
            }

            Debug.Log($"[RedDot] validated {valid + invalid} config assets, {invalid} invalid.");
        }

        [MenuItem("Tools/Red Dot/Create Config Asset")]
        private static void CreateConfigAsset()
        {
            RedDotConfigAsset asset = ScriptableObject.CreateInstance<RedDotConfigAsset>();
            ProjectWindowUtil.CreateAsset(asset, "RedDotConfig.asset");
        }
    }
}

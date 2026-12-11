using System.Collections.Generic;
using RedDotFramework.Unity;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace RedDotFramework.Editor
{
    /// <summary>
    /// Fails player builds when a red dot config asset contains validation errors.
    /// Warnings are logged but do not block the build.
    /// </summary>
    public sealed class RedDotBuildValidator : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            string[] guids = AssetDatabase.FindAssets("t:RedDotConfigAsset");
            List<string> errors = new List<string>();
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
                    errors.Add($"{path}:\n{result}");
                }
                else if (result.HasWarnings)
                {
                    Debug.LogWarning($"[RedDot] {path} has validation warnings:\n{result}", asset);
                }
            }

            if (errors.Count > 0)
            {
                throw new BuildFailedException("Red dot config validation failed:\n" + string.Join("\n\n", errors));
            }
        }
    }
}

using RedDotFramework.Demo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RedDotFramework.Editor
{
    public static class RedDotDemoSceneCreator
    {
        [MenuItem("Tools/Red Dot/Create Demo Scene")]
        private static void CreateDemoScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            if (!AssetDatabase.IsValidFolder("Assets/RedDot/Demo"))
            {
                AssetDatabase.CreateFolder("Assets/RedDot", "Demo");
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject cameraObject = new GameObject("Main Camera", typeof(Camera));
            Camera camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.03f, 0.04f, 0.06f, 1f);
            cameraObject.tag = "MainCamera";

            GameObject demo = new GameObject("RedDotDemo");
            demo.AddComponent<RedDotDemoBootstrap>();
            EditorSceneManager.SaveScene(scene, "Assets/RedDot/Demo/RedDotDemo.unity");
            AssetDatabase.Refresh();
        }
    }
}

using System.IO;
using LaoWu.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LaoWu.EditorTools
{
    /// <summary>One-shot project configuration + scene generation, callable from Unity batchmode.</summary>
    public static class ProjectSetup
    {
        public const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
        public const string GameScenePath = "Assets/Scenes/Game.unity";

        /// <summary>Batchmode entry point: -executeMethod LaoWu.EditorTools.ProjectSetup.InitAll</summary>
        public static void InitAll()
        {
            ApplySettings();
            EnsureScenes();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[LaoWu] ProjectSetup.InitAll complete");
        }

        public static void ApplySettings()
        {
            PlayerSettings.companyName = "LaoWuStudio";
            PlayerSettings.productName = "LaoWu";
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.colorSpace = ColorSpace.Gamma;
            PlayerSettings.runInBackground = true;

            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.defaultIsNativeResolution = false;
            PlayerSettings.usePlayerLog = true;

            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Standalone, "com.laowustudio.laowu");
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);

            // Android defaults (module installed in M3; settings are harmless before that).
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.laowustudio.laowu");
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.Android.forceInternetPermission = true;
            PlayerSettings.Android.bundleVersionCode = 1;
            PlayerSettings.Android.forceSDCardPermission = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;

            EditorSettings.serializationMode = SerializationMode.ForceText;
            EditorSettings.defaultBehaviorMode = EditorBehaviorMode.Mode2D;
        }

        public static void EnsureScenes()
        {
            Directory.CreateDirectory("Assets/Scenes");

            // Scenes are generated purely from code; always regenerate so script references stay fresh.
            {
                Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var root = new GameObject("MenuRoot");
                root.AddComponent<MenuRoot>();
                EditorSceneManager.SaveScene(scene, MainMenuScenePath);
            }

            {
                Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var root = new GameObject("GameRoot");
                root.AddComponent<GameRoot>();
                EditorSceneManager.SaveScene(scene, GameScenePath);
            }

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(MainMenuScenePath, true),
                new EditorBuildSettingsScene(GameScenePath, true)
            };
        }
    }
}

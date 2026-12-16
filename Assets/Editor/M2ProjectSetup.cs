using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace M0.EditorTools
{
    /// <summary>
    /// Generates the M2 boot scene with code instead of shipping hand written scene YAML.
    /// Runs once on first import (only when no unsaved scene would be lost) and is also exposed
    /// from the M2 menu for manual re-runs.
    /// </summary>
    [InitializeOnLoad]
    public static class M2ProjectSetup
    {
        const string SceneFolder = "Assets/Scenes";
        const string ScenePath = "Assets/Scenes/M2_Boot.unity";
        const string SettingsPath = "ProjectSettings/ProjectSettings.asset";

        static M2ProjectSetup()
        {
            EditorApplication.delayCall += AutoSetup;
        }

        static void AutoSetup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += AutoSetup;
                return;
            }

            EnsureScene(false);
            EnsureBuildSettings();
            EnsureInputBackend();
        }

        [MenuItem("M2/Setup Project (scene + build settings)")]
        public static void SetupMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            EnsureScene(true);
            EnsureBuildSettings();
            EnsureInputBackend();
            EditorUtility.DisplayDialog(
                "M2 Setup",
                "Boot scene is ready: " + ScenePath + "\nPress Play to run the vertical slice.",
                "OK");
        }

        [MenuItem("M2/Open Boot Scene")]
        public static void OpenBootScene()
        {
            EnsureScene(true);
        }

        static void EnsureScene(bool openAfter)
        {
            if (!File.Exists(ScenePath))
            {
                Scene active = SceneManager.GetActiveScene();
                bool canReplace = string.IsNullOrEmpty(active.path) && active.rootCount == 0;
                if (!openAfter && !canReplace)
                {
                    Debug.Log("[M2] Boot scene is missing. Use the M2 menu > Setup Project to generate it.");
                    return;
                }

                if (!Directory.Exists(SceneFolder))
                {
                    Directory.CreateDirectory(SceneFolder);
                }

                Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                GameObject root = new GameObject("M2_Game");
                root.AddComponent<M0.Game.GameRoot>();
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.Refresh();
                Debug.Log("[M2] Created boot scene at " + ScenePath);
            }

            if (openAfter)
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
        }

        static void EnsureBuildSettings()
        {
            if (!File.Exists(ScenePath))
            {
                return;
            }

            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            for (int i = 0; i < scenes.Count; i++)
            {
                if (scenes[i].path == ScenePath)
                {
                    return;
                }
            }

            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        /// <summary>Safety net in case the checked in project settings lost the new input backend flag.</summary>
        static void EnsureInputBackend()
        {
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(SettingsPath);
            if (assets == null || assets.Length == 0)
            {
                return;
            }

            SerializedObject settings = new SerializedObject(assets[0]);
            SerializedProperty handler = settings.FindProperty("activeInputHandler");
            if (handler == null)
            {
                return;
            }

            if (handler.intValue == 0)
            {
                handler.intValue = 2;
                settings.ApplyModifiedProperties();
                Debug.LogWarning("[M2] Enabled the new Input System backend. Restart the editor if input does not respond.");
            }
        }
    }
}

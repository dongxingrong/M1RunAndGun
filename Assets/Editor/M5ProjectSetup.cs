using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace M0.EditorTools
{
    /// <summary>
    /// Generates the M5 boot scene with code instead of shipping hand written scene YAML.
    /// Runs once on first import (only when no unsaved scene would be lost) and is also exposed
    /// from the M5 menu for manual re-runs.
    /// </summary>
    [InitializeOnLoad]
    public static class M5ProjectSetup
    {
        const string SceneFolder = "Assets/Scenes";
        const string ScenePath = "Assets/Scenes/M5_Boot.unity";
        const string SettingsPath = "ProjectSettings/ProjectSettings.asset";

        static M5ProjectSetup()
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

        [MenuItem("M5/Setup Project (scene + build settings)")]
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
                "M5 Setup",
                "Boot scene is ready: " + ScenePath + "\nPress Play to run the vertical slice.",
                "OK");
        }

        [MenuItem("M5/Open Boot Scene")]
        public static void OpenBootScene()
        {
            EnsureScene(true);
        }

        /// <summary>
        /// Build entry point (M10): creates the boot scene when it is missing, saves whatever the
        /// user had open first, then makes sure the scene is in the build list.
        /// </summary>
        public static bool EnsureBootScene()
        {
            if (!File.Exists(ScenePath))
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    return false;
                }

                EnsureScene(true);
            }

            EnsureBuildSettings();
            return File.Exists(ScenePath);
        }

        static void EnsureScene(bool openAfter)
        {
            if (!File.Exists(ScenePath))
            {
                Scene active = SceneManager.GetActiveScene();
                bool canReplace = string.IsNullOrEmpty(active.path) && active.rootCount == 0;
                if (!openAfter && !canReplace)
                {
                    Debug.Log("[M5] Boot scene is missing. Use the M5 menu > Setup Project to generate it.");
                    return;
                }

                if (!Directory.Exists(SceneFolder))
                {
                    Directory.CreateDirectory(SceneFolder);
                }

                Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                GameObject root = new GameObject("M5_Game");
                root.AddComponent<M0.Game.GameRoot>();
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.Refresh();
                Debug.Log("[M5] Created boot scene at " + ScenePath);
            }

            if (openAfter)
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
        }

        /// <summary>
        /// Boot scene first and enabled (M12). The old version returned as soon as the path was
        /// anywhere in the list, so a project that had it at index 2, disabled, or twice kept a
        /// wrong scene order. The rebuilt list always starts with the boot scene and drops
        /// duplicates, which is exactly what M10 > Validate Build Settings checks.
        /// </summary>
        static void EnsureBuildSettings()
        {
            if (!File.Exists(ScenePath))
            {
                return;
            }

            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>();
            scenes.Add(new EditorBuildSettingsScene(ScenePath, true));

            EditorBuildSettingsScene[] current = EditorBuildSettings.scenes;
            for (int i = 0; i < current.Length; i++)
            {
                if (current[i].path == ScenePath)
                {
                    continue;
                }

                bool duplicate = false;
                for (int k = 0; k < scenes.Count; k++)
                {
                    if (scenes[k].path == current[i].path)
                    {
                        duplicate = true;
                        break;
                    }
                }

                if (!duplicate)
                {
                    scenes.Add(current[i]);
                }
            }

            if (current.Length == scenes.Count)
            {
                bool same = true;
                for (int i = 0; i < scenes.Count; i++)
                {
                    if (current[i].path != scenes[i].path || current[i].enabled != scenes[i].enabled)
                    {
                        same = false;
                        break;
                    }
                }

                if (same)
                {
                    return;
                }
            }

            EditorBuildSettings.scenes = scenes.ToArray();
            Debug.Log("[M5] Build settings rebuilt: " + scenes.Count + " scene(s), boot scene first.");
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
                Debug.LogWarning("[M5] Enabled the new Input System backend. Restart the editor if input does not respond.");
            }
        }
    }
}

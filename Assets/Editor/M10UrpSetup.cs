using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace M0.EditorTools
{
    /// <summary>
    /// M10 URP bootstrap. Unity ships the Universal RP package (14.0.11 in Packages/manifest.json)
    /// but the project never created a pipeline asset, so the first editor session tries to build
    /// a 2D asset plus a Renderer2DData, wire them together and assign them to Graphics and every
    /// Quality level. Everything goes through reflection and SerializedObject, because the 2D
    /// renderer type has moved between URP versions; if the package is missing the script only
    /// logs the manual steps and leaves the project on the built-in pipeline.
    /// </summary>
    [InitializeOnLoad]
    public static class M10UrpSetup
    {
        const string SettingsFolder = "Assets/Settings";
        const string Folder = "Assets/Settings/URP2D";
        const string RendererPath = Folder + "/URP_2D_Renderer.asset";
        const string AssetPath = Folder + "/URP_2D_Asset.asset";
        const string SessionKey = "M10.Urp.AutoCheck";

        const string AssetTypeName = "UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset";
        const string RendererTypeName = "UnityEngine.Rendering.Universal.Renderer2DData";

        static M10UrpSetup()
        {
            EditorApplication.delayCall += AutoSetup;
        }

        static int attempts;

        static void AutoSetup()
        {
            if (SessionState.GetBool(SessionKey, false))
            {
                return;
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += AutoSetup;
                return;
            }

            RenderPipelineAsset active = GraphicsSettings.defaultRenderPipeline;
            if (active != null)
            {
                SessionState.SetBool(SessionKey, true);
                Debug.Log("[M10] Render pipeline already assigned: " + active.name
                          + " (" + active.GetType().Name + "). URP bootstrap skipped.");
                return;
            }

            if (FindType(AssetTypeName) == null || FindType(RendererTypeName) == null)
            {
                // The package may still be importing on a fresh clone; give it a few editor ticks.
                attempts++;
                if (attempts < 4)
                {
                    EditorApplication.delayCall += AutoSetup;
                    return;
                }

                SessionState.SetBool(SessionKey, true);
                TrySetup(false);
                return;
            }

            SessionState.SetBool(SessionKey, true);
            TrySetup(false);
        }

        [MenuItem("M10/Rendering/Setup URP 2D Pipeline")]
        public static void SetupMenu()
        {
            TrySetup(true);
        }

        [MenuItem("M10/Rendering/Report Rendering Pipeline")]
        public static void Report()
        {
            RenderPipelineAsset asset = GraphicsSettings.defaultRenderPipeline;
            string graphics = asset == null
                ? "Built-in (no SRP asset assigned)"
                : asset.name + "  [" + asset.GetType().Name + "]";
            Debug.Log("[M10] Graphics pipeline: " + graphics
                      + "   Quality pipeline: "
                      + (QualitySettings.renderPipeline == null
                          ? "same as Graphics"
                          : QualitySettings.renderPipeline.name));
            Debug.Log("[M10] URP 2D asset expected at " + AssetPath
                      + "   renderer at " + RendererPath);
        }

        static bool TrySetup(bool verbose)
        {
            Type assetType = FindType(AssetTypeName);
            Type rendererType = FindType(RendererTypeName);
            if (assetType == null || rendererType == null)
            {
                string missing = assetType == null ? AssetTypeName : RendererTypeName;
                Debug.LogWarning("[M10] " + missing + " not found. The Universal RP package is not "
                                 + "imported (offline install?) or the type moved. The project keeps "
                                 + "running on the built-in pipeline.\n"
                                 + "Manual step: Window > Package Manager > Universal RP 14.0.11, then "
                                 + "M10 > Rendering > Setup URP 2D Pipeline. If the type still cannot be "
                                 + "created, use Assets > Create > Rendering > URP Asset (with 2D Renderer) "
                                 + "and assign it in Project Settings > Graphics and in every Quality level.");
                if (verbose)
                {
                    EditorUtility.DisplayDialog("M10 URP",
                        "Universal RP 2D types were not found.\n\nInstall / reimport the Universal RP "
                        + "package, then run M10 > Rendering > Setup URP 2D Pipeline again.\n\n"
                        + "The game still runs on the built-in pipeline meanwhile.", "OK");
                }

                return false;
            }

            EnsureFolder();

            ScriptableObject renderer = AssetDatabase.LoadAssetAtPath<ScriptableObject>(RendererPath);
            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance(rendererType);
                renderer.name = "URP_2D_Renderer";
                AssetDatabase.CreateAsset(renderer, RendererPath);
            }

            ScriptableObject pipeline = AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetPath);
            if (pipeline == null)
            {
                pipeline = ScriptableObject.CreateInstance(assetType);
                pipeline.name = "URP_2D_Asset";
                AssetDatabase.CreateAsset(pipeline, AssetPath);
            }

            SerializedObject serialized = new SerializedObject(pipeline);
            SerializedProperty list = serialized.FindProperty("m_RendererDataList");
            if (list != null)
            {
                list.arraySize = 1;
                list.GetArrayElementAtIndex(0).objectReferenceValue = renderer;
                SerializedProperty index = serialized.FindProperty("m_DefaultRendererIndex");
                if (index != null)
                {
                    index.intValue = 0;
                }

                SerializedProperty resources = serialized.FindProperty("m_EditorResourcesAsset");
                if (resources != null && resources.objectReferenceValue == null)
                {
                    ScriptableObject editorResources = FindEditorResources();
                    if (editorResources != null)
                    {
                        resources.objectReferenceValue = editorResources;
                    }
                }

                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            else
            {
                Debug.LogWarning("[M10] URP asset has no m_RendererDataList; assign the renderer by hand "
                                 + "in the asset inspector.");
            }

            AssetDatabase.SaveAssets();

            RenderPipelineAsset pipelineAsset = pipeline as RenderPipelineAsset;
            if (pipelineAsset == null)
            {
                Debug.LogWarning("[M10] " + AssetPath + " is not a RenderPipelineAsset. Assign it manually.");
                return false;
            }

            GraphicsSettings.defaultRenderPipeline = pipelineAsset;
            int previousQuality = QualitySettings.GetQualityLevel();
            string[] qualityNames = QualitySettings.names;
            for (int i = 0; i < qualityNames.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = pipelineAsset;
            }

            QualitySettings.SetQualityLevel(previousQuality, false);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[M10] URP 2D pipeline ready: " + AssetPath + " + " + RendererPath
                      + " assigned to Graphics and " + qualityNames.Length + " quality level(s).");
            if (verbose)
            {
                EditorUtility.DisplayDialog("M10 URP",
                    "URP 2D asset and renderer created and assigned:\n" + AssetPath + "\n" + RendererPath
                    + "\n\nThe sprites keep using the URP unlit path; gameplay and collisions are untouched.",
                    "OK");
            }

            return true;
        }

        [MenuItem("M10/Rendering/Revert To Built-in Pipeline")]
        public static void RevertToBuiltin()
        {
            GraphicsSettings.defaultRenderPipeline = null;
            int previousQuality = QualitySettings.GetQualityLevel();
            string[] qualityNames = QualitySettings.names;
            for (int i = 0; i < qualityNames.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = null;
            }

            QualitySettings.SetQualityLevel(previousQuality, false);
            AssetDatabase.SaveAssets();
            Debug.Log("[M10] Back to the built-in pipeline. URP assets were kept on disk.");
        }

        static void EnsureFolder()
        {
            if (!AssetDatabase.IsValidFolder(SettingsFolder))
            {
                AssetDatabase.CreateFolder("Assets", "Settings");
            }

            if (!AssetDatabase.IsValidFolder(Folder))
            {
                AssetDatabase.CreateFolder(SettingsFolder, "URP2D");
            }
        }

        static ScriptableObject FindEditorResources()
        {
            string[] guids = AssetDatabase.FindAssets("UniversalRenderPipelineEditorResources");
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                ScriptableObject asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
                if (asset != null && asset.GetType().Name == "UniversalRenderPipelineEditorResources")
                {
                    return asset;
                }
            }

            return null;
        }

        static Type FindType(string fullName)
        {
            Type direct = Type.GetType(fullName);
            if (direct != null)
            {
                return direct;
            }

            System.Reflection.Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Type found = assemblies[i].GetType(fullName, false);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}

using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace M0.EditorTools
{
    /// <summary>
    /// M10 Windows delivery. The build menu fixes the Player Settings the project needs (windowed
    /// 1280 x 720, linear colour, background running), makes sure the boot scene exists and is the
    /// first enabled scene, then builds a 64-bit player to Builds/Windows. The validation menu is
    /// the headless-friendly checklist: it only writes to the Console and never blocks on dialogs.
    /// </summary>
    public static class M10BuildWindows
    {
        const string BootScene = "Assets/Scenes/M5_Boot.unity";
        const string OutputDir = "Builds/Windows";
        const string OutputExe = "M12RunAndGun.exe";

        [MenuItem("M10/Build Windows x64")]
        public static void BuildWindows()
        {
            if (!M5ProjectSetup.EnsureBootScene())
            {
                Debug.LogError("[M10] Boot scene is missing and could not be created. "
                               + "Run M5 > Setup Project first.");
                return;
            }

            ApplyPlayerSettings();
            string[] scenes = EnabledScenes();
            if (scenes.Length == 0)
            {
                Debug.LogError("[M10] Build settings contain no enabled scene.");
                return;
            }

            if (!Directory.Exists(OutputDir))
            {
                Directory.CreateDirectory(OutputDir);
            }

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = OutputDir + "/" + OutputExe,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            Debug.Log("[M10] Building Windows x64 -> " + options.locationPathName
                      + "   scenes: " + string.Join(", ", scenes));
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log("[M10] Build succeeded. size " + (summary.totalSize / (1024f * 1024f)).ToString("0.0")
                          + " MB   time " + summary.totalTime
                          + "   output " + options.locationPathName);
            }
            else
            {
                Debug.LogError("[M10] Build " + summary.result + "   errors "
                               + summary.totalErrors + "   output " + options.locationPathName);
            }
        }

        [MenuItem("M10/Validate Build Settings")]
        public static void Validate()
        {
            StringBuilder log = new StringBuilder();
            int problems = 0;
            log.AppendLine("[M10] Build settings check");

            bool sceneOnDisk = File.Exists(BootScene);
            log.AppendLine("  boot scene on disk : " + (sceneOnDisk ? "yes" : "NO") + "   " + BootScene);
            if (!sceneOnDisk)
            {
                problems++;
            }

            string[] scenes = EnabledScenes();
            log.AppendLine("  scenes in build    : " + scenes.Length);
            for (int i = 0; i < scenes.Length; i++)
            {
                log.AppendLine("    " + i + "  " + scenes[i]);
            }

            if (scenes.Length == 0 || scenes[0] != BootScene)
            {
                problems++;
                log.AppendLine("  PROBLEM: the boot scene must be the first enabled scene.");
            }

            log.AppendLine("  product            : " + PlayerSettings.companyName + " / "
                           + PlayerSettings.productName + "  v" + PlayerSettings.bundleVersion);
            log.AppendLine("  default window     : " + PlayerSettings.defaultScreenWidth + " x "
                           + PlayerSettings.defaultScreenHeight + "   " + PlayerSettings.fullScreenMode);
            log.AppendLine("  colour space       : " + PlayerSettings.colorSpace);

            if (PlayerSettings.defaultScreenWidth != 1280 || PlayerSettings.defaultScreenHeight != 720)
            {
                problems++;
                log.AppendLine("  PROBLEM: the default window should be 1280 x 720.");
            }

            if (!PlayerSettings.runInBackground)
            {
                problems++;
                log.AppendLine("  PROBLEM: runInBackground is off, the window stops when it loses focus.");
            }

            if (PlayerSettings.colorSpace != ColorSpace.Linear)
            {
                problems++;
                log.AppendLine("  PROBLEM: URP 2D expects the linear colour space.");
            }

            int handler = ActiveInputHandler();
            log.AppendLine("  active input       : " + InputHandlerName(handler));
            if (handler == 0)
            {
                problems++;
                log.AppendLine("  PROBLEM: the new Input System backend is disabled.");
            }

            RenderPipelineAsset pipeline = GraphicsSettings.defaultRenderPipeline;
            log.AppendLine("  render pipeline    : "
                           + (pipeline == null
                               ? "built-in (run M10 > Rendering > Setup URP 2D Pipeline if URP is wanted)"
                               : pipeline.name + "  [" + pipeline.GetType().Name + "]"));

            log.AppendLine(problems == 0
                ? "  result             : OK"
                : "  result             : " + problems + " problem(s)");
            if (problems == 0)
            {
                Debug.Log(log.ToString());
            }
            else
            {
                Debug.LogWarning(log.ToString());
            }
        }

        static void ApplyPlayerSettings()
        {
            PlayerSettings.companyName = "cj";
            PlayerSettings.productName = "M12 Run And Gun";
            PlayerSettings.bundleVersion = "1.2.0";
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.visibleInBackground = true;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            AssetDatabase.SaveAssets();
        }

        static string[] EnabledScenes()
        {
            EditorBuildSettingsScene[] all = EditorBuildSettings.scenes;
            int count = 0;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].enabled)
                {
                    count++;
                }
            }

            string[] scenes = new string[count];
            int index = 0;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].enabled)
                {
                    scenes[index] = all[i].path;
                    index++;
                }
            }

            return scenes;
        }

        static int ActiveInputHandler()
        {
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets == null || assets.Length == 0)
            {
                return -1;
            }

            SerializedObject settings = new SerializedObject(assets[0]);
            SerializedProperty handler = settings.FindProperty("activeInputHandler");
            return handler == null ? -1 : handler.intValue;
        }

        static string InputHandlerName(int handler)
        {
            switch (handler)
            {
                case 0:
                    return "legacy (0)";
                case 1:
                    return "new Input System (1)";
                case 2:
                    return "both (2)";
                default:
                    return "unknown (" + handler + ")";
            }
        }
    }
}

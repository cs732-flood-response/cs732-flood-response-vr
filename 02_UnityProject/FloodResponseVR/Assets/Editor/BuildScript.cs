using System.IO;
using UnityEditor;
using UnityEngine;

namespace FloodResponse.EditorTools
{
    /// <summary>
    /// Builds the Android APK for Quest and the Windows desktop test player (menu or command line:
    /// -executeMethod FloodResponse.EditorTools.BuildScript.BuildQuest). Both build the market-street scene made by
    /// "2. Build Demo Scene" (FloodResponse_City.unity).
    /// </summary>
    public static class BuildScript
    {
        public const string ScenePath = "Assets/Scenes/FloodResponse_City.unity";
        const string Missing = "Scene not found: " + ScenePath + "\nRun 'Flood Response > 2. Build Demo Scene' first.";

        static bool SceneReady()
        {
            if (File.Exists(ScenePath)) return true;
            Debug.LogError("[Flood Response] " + Missing);
            if (!Application.isBatchMode) EditorUtility.DisplayDialog("Flood Response", Missing, "OK");
            return false;
        }

        [MenuItem("Flood Response/3. Build Android APK (Quest)", priority = 3)]
        public static void BuildQuest()
        {
            if (!SceneReady()) return;
            Directory.CreateDirectory("Builds");
            string output = Path.Combine("Builds", "FloodResponseVR.apk");
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = output,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log("[Flood Response] Build result: " + report.summary.result + " -> " + output +
                      " (" + (report.summary.totalSize / (1024f * 1024f)).ToString("0.0") + " MB), scene " + ScenePath);
        }

        [MenuItem("Flood Response/4. Build Windows Desktop Test Player", priority = 4)]
        public static void BuildWindowsDesktop()
        {
            if (!SceneReady()) return;
            Directory.CreateDirectory("Builds/Desktop");
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = "Builds/Desktop/FloodResponse_Desktop.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log("[Flood Response] Desktop build: " + report.summary.result + ", scene " + ScenePath);
        }
    }
}

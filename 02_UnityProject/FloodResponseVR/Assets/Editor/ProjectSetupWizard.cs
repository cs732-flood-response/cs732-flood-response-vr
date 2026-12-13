using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FloodResponse.EditorTools
{
    /// <summary>
    /// One-click project configuration for Meta Quest 2/3 (Android, ARM64, IL2CPP, linear colour, Vulkan).
    /// XR Plug-in Management loaders still have to be ticked once in Project Settings (documented in README).
    /// </summary>
    public static class ProjectSetupWizard
    {
        public const string CompanyName = "KAU CS732 Team";
        public const string ProductName = "Flood Response VR";
        public const string PackageName = "com.kau.floodresponse";

        [MenuItem("Flood Response/1. Configure Project Settings (Quest)", priority = 1)]
        public static void Configure()
        {
            PlayerSettings.companyName = CompanyName;
            PlayerSettings.productName = ProductName;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            // The SANAD backend runs on a LAN PC over plain HTTP (no certificate), so allow it.
            PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;

            // Android / Quest
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, PackageName);
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.Android.forceSDCardPermission = false;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.SetMobileMTRendering(BuildTargetGroup.Android, true);
            PlayerSettings.Android.blitType = AndroidBlitType.Never;

            // Quality for mobile VR: 4x MSAA, no shadows beyond medium, vsync off (compositor handles it)
            QualitySettings.antiAliasing = 4;
            QualitySettings.vSyncCount = 0;
            QualitySettings.shadowDistance = 15f;

            AssetDatabase.SaveAssets();
            Debug.Log("[Flood Response] Player settings configured for Quest. Now open Project Settings > XR Plug-in Management, " +
                      "Android tab: tick OpenXR, then OpenXR > Interaction Profiles: add 'Oculus Touch Controller Profile' and enable 'Meta Quest Support'.");
            EditorUtility.DisplayDialog("Flood Response",
                "Player settings configured for Meta Quest.\n\nRemaining manual step (once):\nProject Settings > XR Plug-in Management > Android tab > tick OpenXR.\n" +
                "Then OpenXR > add 'Oculus Touch Controller Profile' and enable the 'Meta Quest Support' feature.\n\n" +
                "Also import: Package Manager > XR Interaction Toolkit > Samples > Starter Assets.", "OK");
        }

        [MenuItem("Flood Response/Open README", priority = 100)]
        public static void OpenReadme()
        {
            string path = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../../../README.md"));
            if (System.IO.File.Exists(path)) Application.OpenURL("file:///" + path.Replace('\\', '/'));
            else Debug.LogWarning("README not found at " + path);
        }
    }
}

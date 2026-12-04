using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

// Unity Build Automation (cloud build) setup, so the game can be built without opening Unity yourself.
// In the build target's settings, set "Pre-Export Method Name" to:  CloudBuild.PreExport
// It does everything the README asks you to click in the editor: makes the scene and materials, turns on OpenXR
// for Android with Meta Quest support and the Touch controllers, and sets the Android player settings Quest needs.
public static class CloudBuild
{
    public static void PreExport()
    {
        Debug.Log("[Lizar] Cloud build setup starting");
        Android();
        RenderPipeline();
        XR();
        LizarSetup.Setup();                 // scene, materials, build scene list (the dialog is skipped in batch mode)
        AssetDatabase.SaveAssets();
        Debug.Log("[Lizar] Cloud build setup done");
    }

    static void Android()
    {
        PlayerSettings.companyName = "Lizar";
        PlayerSettings.productName = "Lizar";
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.lizar.vr");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)32;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.Android.forceInternetPermission = true;
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.Vulkan, UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });
    }

    // a URP asset (the Universal 3D template normally provides one)
    static void RenderPipeline()
    {
        if (UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline != null) return;
        Directory.CreateDirectory("Assets/Lizar/Settings");
        var rd = ScriptableObject.CreateInstance<UnityEngine.Rendering.Universal.UniversalRendererData>();
        AssetDatabase.CreateAsset(rd, "Assets/Lizar/Settings/Lizar_Renderer.asset");
        var urp = UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset.Create(rd);
        AssetDatabase.CreateAsset(urp, "Assets/Lizar/Settings/Lizar_URP.asset");
        UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline = urp;
        int cur = QualitySettings.GetQualityLevel();
        for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = urp; }
        QualitySettings.SetQualityLevel(cur, false);
        AssetDatabase.SaveAssets();
        Debug.Log("[Lizar] Created a URP asset");
    }

    // XR Plug-in Management: OpenXR loader on Android, Meta Quest feature and Touch controller profile on
    static void XR()
    {
        try
        {
            Directory.CreateDirectory("Assets/XR");
            var perTargetType = Type("UnityEditor.XR.Management.XRGeneralSettingsPerBuildTarget");
            var generalType = Type("UnityEngine.XR.Management.XRGeneralSettings");
            if (perTargetType == null || generalType == null) { Debug.LogWarning("[Lizar] XR Plug-in Management isn't installed"); return; }
            string key = (string)generalType.GetField("k_SettingsKey").GetValue(null);
            EditorBuildSettings.TryGetConfigObject(key, out UnityEngine.Object perTarget);
            if (perTarget == null)
            {
                perTarget = ScriptableObject.CreateInstance(perTargetType);
                AssetDatabase.CreateAsset(perTarget, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(key, perTarget, true);
            }
            var group = BuildTargetGroup.Android;
            if (!(bool)perTargetType.GetMethod("HasSettingsForBuildTarget").Invoke(perTarget, new object[] { group }))
                perTargetType.GetMethod("CreateDefaultSettingsForBuildTarget").Invoke(perTarget, new object[] { group });
            if (!(bool)perTargetType.GetMethod("HasManagerSettingsForBuildTarget").Invoke(perTarget, new object[] { group }))
                perTargetType.GetMethod("CreateDefaultManagerSettingsForBuildTarget").Invoke(perTarget, new object[] { group });
            var settings = perTargetType.GetMethod("SettingsForBuildTarget").Invoke(perTarget, new object[] { group });
            generalType.GetProperty("InitManagerOnStart").SetValue(settings, true);
            var manager = generalType.GetProperty("AssignedSettings").GetValue(settings);
            var store = Type("UnityEditor.XR.Management.Metadata.XRPackageMetadataStore");
            var assign = store.GetMethods().First(m => m.Name == "AssignLoader" && m.GetParameters().Length == 3);
            bool ok = (bool)assign.Invoke(null, new object[] { manager, "UnityEngine.XR.OpenXR.OpenXRLoader", group });
            Debug.Log("[Lizar] OpenXR loader for Android: " + ok);
            EditorUtility.SetDirty(perTarget); EditorUtility.SetDirty((UnityEngine.Object)settings); EditorUtility.SetDirty((UnityEngine.Object)manager);
            AssetDatabase.SaveAssets();

            // OpenXR features: Meta Quest support and the Oculus Touch controller profile
            var oxr = Type("UnityEngine.XR.OpenXR.OpenXRSettings");
            var s = oxr?.GetMethod("GetSettingsForBuildTargetGroup")?.Invoke(null, new object[] { group }) as UnityEngine.Object;
            if (s == null) { Debug.LogWarning("[Lizar] OpenXR settings not found"); return; }
            var feats = (Array)oxr.GetMethod("GetFeatures", Type.EmptyTypes).Invoke(s, null);
            foreach (var f in feats)
            {
                var n = f.GetType().Name;
                if (n == "MetaQuestFeature" || n == "OculusTouchControllerProfile")
                {
                    f.GetType().GetProperty("enabled").SetValue(f, true);
                    EditorUtility.SetDirty((UnityEngine.Object)f);
                    Debug.Log("[Lizar] Enabled OpenXR feature " + n);
                }
            }
            EditorUtility.SetDirty(s);
            AssetDatabase.SaveAssets();
        }
        catch (Exception e) { Debug.LogError("[Lizar] XR setup failed: " + e); }
    }

    static Type Type(string fullName) =>
        AppDomain.CurrentDomain.GetAssemblies().Select(a => { try { return a.GetType(fullName, false); } catch { return null; } }).FirstOrDefault(t => t != null);
}

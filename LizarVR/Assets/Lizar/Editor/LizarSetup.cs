using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;

// Menu: Lizar > Set Up Scene makes the materials, a scene with the Bootstrap object, and puts it first in the build.
// Menu: Lizar > Install Multiplayer and Voice adds Netcode for GameObjects, Multiplayer Services (Relay) and Vivox.
// Whenever scripts reload, this also switches the game's multiplayer and voice code on once those packages are present.
[InitializeOnLoad]
public static class LizarSetup
{
    const string Dir = "Assets/Lizar";
    const string ScenePath = Dir + "/Lizar.unity";

    static LizarSetup() { EditorApplication.delayCall += UpdateDefines; }

    [MenuItem("Lizar/Set Up Scene")]
    public static void Setup()
    {
        Directory.CreateDirectory(Dir + "/Materials");
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null) lit = Shader.Find("Standard");
        var baseMat = MakeMat(Dir + "/Materials/GG_Base.mat", lit);
        baseMat.enableInstancing = true;
        var fxMat = MakeMat(Dir + "/Materials/GG_FX.mat", Shader.Find("Sprites/Default"));
        // unlit, for the octopus's echo outlines in Don't Splash (keeps the URP Unlit shader in the build)
        var echoShader = Shader.Find("Universal Render Pipeline/Unlit"); if (echoShader == null) echoShader = Shader.Find("Unlit/Color");
        var echoMat = MakeMat(Dir + "/Materials/GG_Echo.mat", echoShader);
        AssetDatabase.SaveAssets();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = new GameObject("Lizar");
        var b = go.AddComponent<Lizar.Bootstrap>();
        b.baseMaterial = baseMat;
        b.fxMaterial = fxMat;
        b.echoMaterial = echoMat;
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        PlayerSettings.Android.forceInternetPermission = true;   // online play on Quest
        AssetDatabase.Refresh();
        EditorUtility.DisplayDialog("Lizar",
            "Scene ready: " + ScenePath + "\n\nPress Play to test with mouse and keyboard (or Quest Link), " +
            "or build to your Quest from File > Build Profiles.\n\nFor online play and voice chat, run Lizar > Install Multiplayer and Voice.", "OK");
    }

    [MenuItem("Lizar/Install Multiplayer and Voice")]
    public static void Install()
    {
        UnityEditor.PackageManager.Client.AddAndRemove(new[] { "com.unity.netcode.gameobjects", "com.unity.services.multiplayer", "com.unity.services.vivox" }, null);
        EditorUtility.DisplayDialog("Lizar",
            "Installing Netcode for GameObjects, Multiplayer Services and Vivox. This takes a minute.\n\n" +
            "Then link the project to Unity Cloud (Edit > Project Settings > Services) and turn on Relay and Vivox in the Unity Cloud dashboard. " +
            "The README has the exact steps.", "OK");
    }

    static bool Has(string fullName) => AppDomain.CurrentDomain.GetAssemblies().Any(a => { try { return a.GetType(fullName, false) != null; } catch { return false; } });

    static void UpdateDefines()
    {
        bool net = Has("Unity.Netcode.NetworkManager") && Has("Unity.Services.Relay.RelayService");
        bool voice = Has("Unity.Services.Vivox.VivoxService");
        foreach (var t in new[] { NamedBuildTarget.Android, NamedBuildTarget.Standalone })
        {
            var list = PlayerSettings.GetScriptingDefineSymbols(t).Split(';').Where(s => s.Length > 0 && s != "LIZAR_NET" && s != "LIZAR_VOICE").ToList();
            if (net) list.Add("LIZAR_NET");
            if (voice) list.Add("LIZAR_VOICE");
            var joined = string.Join(";", list);
            if (joined != PlayerSettings.GetScriptingDefineSymbols(t)) PlayerSettings.SetScriptingDefineSymbols(t, joined);
        }
    }

    static Material MakeMat(string path, Shader shader)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
        else m.shader = shader;
        EditorUtility.SetDirty(m);
        return m;
    }
}

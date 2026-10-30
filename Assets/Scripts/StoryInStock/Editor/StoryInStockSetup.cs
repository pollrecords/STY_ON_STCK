#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace StoryInStock.EditorTools
{
    /// <summary>
    /// Story in Stock menu: builds the playable scene in one click and checks the story script for broken labels.
    /// </summary>
    public static class StoryInStockSetup
    {
        const string BgPath = "Assets/backgrounds/storePOV.png";
        const string ChenPath = "Assets/characters/ERHU_filled.png";
        const string ScriptPath = "Assets/Resources/Story/chapter1.txt";
        const string ScenePath = "Assets/Scenes/StoryInStock.unity";

        [MenuItem("Story in Stock/Build Prototype Scene")]
        public static void Build()
        {
            foreach (var f in new[] { "Resources/Cinematics", "Resources/Audio", "Resources/Characters", "Resources/VO", "Scenes" })
                Directory.CreateDirectory(Path.Combine(Application.dataPath, f));
            AssetDatabase.Refresh();

            ConfigureTexture(BgPath);
            ConfigureTexture(ChenPath);
            StageTools.SetUp();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.11f, 0.09f, 0.13f);
            camGo.AddComponent<AudioListener>();

            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            var module = esGo.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();

            var gameGo = new GameObject("StoryInStock");
            var game = gameGo.AddComponent<StoryGame>();
            game.storeBackground = AssetDatabase.LoadAssetAtPath<Texture2D>(BgPath);
            game.uncleChen = AssetDatabase.LoadAssetAtPath<Texture2D>(ChenPath);
            if (game.storeBackground == null) Debug.LogWarning("[StoryInStock] Could not find " + BgPath);
            if (game.uncleChen == null) Debug.LogWarning("[StoryInStock] Could not find " + ChenPath);

            EditorSceneManager.SaveScene(scene, ScenePath);

            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            list.RemoveAll(delegate (EditorBuildSettingsScene s) { return s.path == ScenePath; });
            list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
            CinematicTools.AddScenesToBuild();

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.defaultScreenWidth = 540;
            PlayerSettings.defaultScreenHeight = 960;
            PlayerSettings.resizableWindow = true;
            ApplyPhotoSettings();

            AssetDatabase.SaveAssets();
            Selection.activeGameObject = gameGo;
            Debug.Log("[StoryInStock] Scene built: " + ScenePath + ". Set the Game view to a 9:16 portrait ratio (or use the Simulator), then press Play.");
            Check();
        }

        static void ConfigureTexture(string path)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) { Debug.LogWarning("[StoryInStock] Missing texture " + path); return; }
            imp.textureType = TextureImporterType.Default;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.npotScale = TextureImporterNPOTScale.None;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.maxTextureSize = 4096;
            foreach (var p in new[] { "Standalone", "Android", "iPhone", "WebGL" })
            {
                var s = imp.GetPlatformTextureSettings(p);
                if (s.overridden) { s.maxTextureSize = 4096; imp.SetPlatformTextureSettings(s); }
            }
            imp.SaveAndReimport();
        }

        // ---------------------------------------------------------------- photo mission
        const string GalleryDefine = "STORY_NATIVE_GALLERY";

        [MenuItem("Story in Stock/Photo/Apply Camera Permission Text")]
        public static void ApplyPhotoSettings()
        {
            // iOS refuses to open the camera without this sentence. Android adds the CAMERA permission by itself
            // because the game uses WebCamTexture.
            PlayerSettings.iOS.cameraUsageDescription =
                "Story in Stock uses your camera for one story moment. You take a photo and the game draws it in its own style. The photo stays on your phone.";
            Debug.Log("[StoryInStock] Camera permission text set for iOS.");
        }

        [MenuItem("Story in Stock/Photo/1. Install Gallery Package (optional)")]
        public static void InstallGallery()
        {
            UnityEditor.PackageManager.Client.Add("https://github.com/yasirkula/UnityNativeGallery.git");
            Debug.Log("[StoryInStock] Installing NativeGallery (needs git on this computer). When the package finishes importing, run 'Photo / 2. Turn On Gallery Picker'.");
        }

        [MenuItem("Story in Stock/Photo/2. Turn On Gallery Picker")]
        public static void GalleryOn()
        {
            string manifest = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), "Packages/manifest.json")).ToLower();
            if (!manifest.Contains("nativegallery"))
            {
                Debug.LogError("[StoryInStock] The gallery package is not installed yet. Run 'Photo / 1. Install Gallery Package' first.");
                return;
            }
            SetDefine(true);
            Debug.Log("[StoryInStock] Gallery picker is on. The photo screen now shows 'Choose from gallery' and 'Save to phone'.");
        }

        [MenuItem("Story in Stock/Photo/Turn Off Gallery Picker")]
        public static void GalleryOff()
        {
            SetDefine(false);
            Debug.Log("[StoryInStock] Gallery picker is off.");
        }

        static void SetDefine(bool on)
        {
            foreach (var t in new[] { NamedBuildTarget.Standalone, NamedBuildTarget.Android, NamedBuildTarget.iOS })
            {
                var list = new List<string>(PlayerSettings.GetScriptingDefineSymbols(t).Split(new[] { ';' }, System.StringSplitOptions.RemoveEmptyEntries));
                list.Remove(GalleryDefine);
                if (on) list.Add(GalleryDefine);
                PlayerSettings.SetScriptingDefineSymbols(t, string.Join(";", list));
            }
        }

        [MenuItem("Story in Stock/Photo/Reset Unlocks And Saved Photos")]
        public static void ResetPhotos()
        {
            PhotoStore.ResetAll();
            Debug.Log("[StoryInStock] Cleared saved photos and unlocked story parts.");
        }

        [MenuItem("Story in Stock/Check Story Script")]
        public static void Check()
        {
            var t = AssetDatabase.LoadAssetAtPath<TextAsset>(ScriptPath);
            if (t == null) { Debug.LogError("[StoryInStock] Missing " + ScriptPath); return; }
            var s = ScriptParser.Parse(t.text);
            int bad = 0;
            System.Action<string, string> need = delegate (string label, string where)
            {
                if (!s.labels.ContainsKey(label)) { Debug.LogError("[StoryInStock] Missing label '" + label + "' used by " + where); bad++; }
            };
            foreach (var b in s.beats)
            {
                if (b.kind == BK.Goto) need(b.key, "@goto");
                bool jumps = b.kind == BK.Select || b.kind == BK.Choice || b.kind == BK.If || b.kind == BK.Photo;
                if (jumps && b.labels != null)
                    foreach (var l in b.labels)
                        if (!string.IsNullOrEmpty(l)) need(l, "@" + b.kind.ToString().ToLower());
            }
            int stageProblems = StageTools.CheckScript(s);
            bad += stageProblems;
            need("effort", "the end screen");
            need("chapter1", "Skip Intro");
            need("call", "Skip To Call");
            Debug.Log("[StoryInStock] Script read: " + s.beats.Count + " steps, " + s.labels.Count + " labels, " + bad + " problems.");
        }
    }
}
#endif

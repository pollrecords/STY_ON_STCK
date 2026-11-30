using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace StoryInStock.EditorTools
{
    /// <summary>
    /// Testing on a real phone. Two ways (see Assets/HOW TO TEST ON YOUR PHONE.txt):
    ///  1. Unity Remote 5 (USB): press Play in Unity and the game shows on the phone, with touch and motion.
    ///  2. The phone's web browser (Wi-Fi): build once, then open the address on the phone.
    /// </summary>
    public static class PhoneTools
    {
        public const string WebFolder = "Builds/WebGL";

        [MenuItem("Story in Stock/Phone/Use Unity Remote (Android, USB)")]
        public static void UseRemoteAndroid() { SetRemote("Any Android Device"); }

        [MenuItem("Story in Stock/Phone/Use Unity Remote (iPhone, USB)")]
        public static void UseRemoteIos() { SetRemote("Any iOS Device"); }

        static void SetRemote(string device)
        {
            EditorSettings.unityRemoteDevice = device;
            EditorSettings.unityRemoteCompression = "JPEG";
            EditorSettings.unityRemoteResolution = "Normal";
            EditorSettings.unityRemoteJoystickSource = "Remote";
            Debug.Log("[StoryInStock] Unity Remote set to '" + device + "'. Plug the phone in with USB, open the Unity Remote 5 app, then press Play. " +
                      "Guide: Assets/HOW TO TEST ON YOUR PHONE.txt");
            PhoneView.Set();
        }

        [MenuItem("Story in Stock/Phone/Build for the phone's web browser (Wi-Fi)")]
        public static void BuildWeb()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
            {
                EditorUtility.DisplayDialog("Web build", "The Web (WebGL) module is not installed. Add it in Unity Hub > Installs > your Unity version > Add modules.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildWebNow();
        }

        /// <summary>Builds the game for a web browser into Builds/WebGL (no questions asked).</summary>
        public static bool BuildWebNow()
        {
            // plain files, so the little server in Tools/serve_phone.py can serve them without special settings
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            PlayerSettings.WebGL.decompressionFallback = false;
            PlayerSettings.WebGL.dataCaching = true;
            var scenes = new System.Collections.Generic.List<string>();
            foreach (var s in EditorBuildSettings.scenes) if (s.enabled) scenes.Add(s.path);
            Directory.CreateDirectory(WebFolder);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = WebFolder,
                target = BuildTarget.WebGL,
                options = BuildOptions.None,
            });
            bool ok = report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded;
            if (ok) Debug.Log("[StoryInStock] Web build ready in " + Path.GetFullPath(WebFolder) + ". Now run Tools/serve_phone.py (double-click it) and open the address it shows on your phone.");
            else Debug.LogError("[StoryInStock] Web build failed: " + report.summary.result + " (" + report.summary.totalErrors + " errors). See the Console.");
            return ok;
        }
    }
}

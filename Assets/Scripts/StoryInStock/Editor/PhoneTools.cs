using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;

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
            SaveTouchSettings();
            Debug.Log("[StoryInStock] Unity Remote set to '" + device + "'. Plug the phone in with USB, open the Unity Remote 5 app, then press Play. " +
                      "Guide: Assets/HOW TO TEST ON YOUR PHONE.txt");
            PhoneView.Set();
        }

        /// <summary>
        /// Touches from the phone count even when the Game view does not have keyboard focus (otherwise Unity drops them),
        /// saved in the project's Input System settings (Assets/Settings/InputSystem.inputsettings.asset).
        /// </summary>
        [MenuItem("Story in Stock/Phone/Fix touch input from the phone")]
        public static void SaveTouchSettings()
        {
            var s = InputSystem.settings;
            string path = AssetDatabase.GetAssetPath(s);
            if (string.IsNullOrEmpty(path))
            {
                path = "Assets/Settings/InputSystem.inputsettings.asset";
                var existing = AssetDatabase.LoadAssetAtPath<InputSettings>(path);
                if (existing != null) s = existing;
                else { s = ScriptableObject.CreateInstance<InputSettings>(); AssetDatabase.CreateAsset(s, path); }
                InputSystem.settings = s;
                EditorBuildSettings.AddConfigObject("com.unity.input.settings", s, true);
            }
            s.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            s.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            EditorUtility.SetDirty(s);
            AssetDatabase.SaveAssets();
            Debug.Log("[StoryInStock] Touch from the phone now always reaches the game (" + path + ").");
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

        public const string AndroidFile = "Builds/Android/StoryInStock.apk";

        /// <summary>
        /// Builds the real Android game and installs it on the phone plugged in by USB (USB debugging on), then starts it.
        /// Unlike Unity Remote this has the music and sounds on the phone, and real vibration.
        /// </summary>
        [MenuItem("Story in Stock/Phone/Install on Android phone (USB, with sound and rumble)")]
        public static void InstallAndroid()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
            {
                EditorUtility.DisplayDialog("Android build", "The Android module is not installed. Add it in Unity Hub > Installs > your Unity version > Add modules (Android Build Support, with SDK, NDK and OpenJDK).", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildAndroidNow(true);
        }

        public static bool BuildAndroidNow(bool installAndRun)
        {
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)Mathf.Max((int)PlayerSettings.Android.minSdkVersion, 26);
            if (PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android).StartsWith("com.DefaultCompany"))
                PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, "com.storyinstock.game");
            EditorUserBuildSettings.buildAppBundle = false;
            var scenes = new System.Collections.Generic.List<string>();
            foreach (var s in EditorBuildSettings.scenes) if (s.enabled) scenes.Add(s.path);
            Directory.CreateDirectory(Path.GetDirectoryName(AndroidFile));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = AndroidFile,
                target = BuildTarget.Android,
                options = installAndRun ? BuildOptions.AutoRunPlayer : BuildOptions.None,
            });
            bool ok = report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded;
            if (ok) Debug.Log("[StoryInStock] Android game built: " + Path.GetFullPath(AndroidFile) + (installAndRun ? " - installed and started on the phone." : ""));
            else Debug.LogError("[StoryInStock] Android build failed: " + report.summary.result + " (" + report.summary.totalErrors + " errors). See the Console. Is the phone plugged in with USB debugging on?");
            return ok;
        }

        /// <summary>For the command line: Unity -batchmode -buildTarget Android -executeMethod StoryInStock.EditorTools.PhoneTools.BuildAndroidCommandLine</summary>
        public static void BuildAndroidCommandLine() { EditorApplication.Exit(BuildAndroidNow(false) ? 0 : 1); }

        public const string IosFolder = "Builds/iOS/StoriesInStock-Xcode";

        /// <summary>
        /// Makes the Xcode project for iPhone. Windows can make this folder, but only a Mac with Xcode can turn it into the
        /// app: open Unity-iPhone.xcodeproj there, choose your Apple ID under Signing, plug the iPhone in and press Run.
        /// </summary>
        [MenuItem("Story in Stock/Phone/Build for iPhone (Xcode project, needs a Mac)")]
        public static void BuildIos()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.iOS, BuildTarget.iOS))
            {
                EditorUtility.DisplayDialog("iPhone build", "The iOS module is not installed. Add it in Unity Hub > Installs > your Unity version > Add modules.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildIosNow();
        }

        public static bool BuildIosNow()
        {
            var ios = UnityEditor.Build.NamedBuildTarget.iOS;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.iOS.locationUsageDescription = "Stories in Stock uses your location to draw the streets around you when you walk with Snow the cat.";
            if (PlayerSettings.GetApplicationIdentifier(ios).ToLowerInvariant().Contains("template"))
                PlayerSettings.SetApplicationIdentifier(ios, "com.storiesinstock.game");
            var scenes = new System.Collections.Generic.List<string>();
            foreach (var s in EditorBuildSettings.scenes) if (s.enabled) scenes.Add(s.path);
            Directory.CreateDirectory(IosFolder);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = IosFolder,
                target = BuildTarget.iOS,
                options = BuildOptions.None,
            });
            bool ok = report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded;
            if (ok) Debug.Log("[StoryInStock] Xcode project ready: " + Path.GetFullPath(IosFolder));
            else Debug.LogError("[StoryInStock] iPhone build failed: " + report.summary.result + " (" + report.summary.totalErrors + " errors). See the Console.");
            return ok;
        }

        /// <summary>For the command line: Unity -batchmode -buildTarget iOS -executeMethod StoryInStock.EditorTools.PhoneTools.BuildIosCommandLine</summary>
        public static void BuildIosCommandLine() { EditorApplication.Exit(BuildIosNow() ? 0 : 1); }

#if UNITY_IOS
        /// <summary>The name under the icon, and why the game saves a picture (without this text the iPhone closes the game).</summary>
        [UnityEditor.Callbacks.PostProcessBuild(100)]
        public static void FinishIos(BuildTarget target, string folder)
        {
            if (target != BuildTarget.iOS) return;
            string file = Path.Combine(folder, "Info.plist");
            var plist = new UnityEditor.iOS.Xcode.PlistDocument();
            plist.ReadFromFile(file);
            plist.root.SetString("CFBundleDisplayName", "Stories in Stock");
            plist.root.SetString("NSPhotoLibraryAddUsageDescription", "Stories in Stock saves your story card to your Photos.");
            plist.root.SetBoolean("ITSAppUsesNonExemptEncryption", false);
            plist.WriteToFile(file);
        }
#endif
    }
}

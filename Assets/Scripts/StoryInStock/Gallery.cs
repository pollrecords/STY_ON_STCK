using System;
using UnityEngine;

namespace StoryInStock
{
    /// <summary>
    /// The keepsake card: saves a picture to the phone's photo gallery (Pictures/Story in Stock) and shares it to LINE.
    /// Android 10 and newer need no permission for this. If LINE is not installed, the phone's own share list opens.
    /// In the editor the picture is written to the project's Keepsakes folder instead.
    /// </summary>
    public static class Gallery
    {
        public const string LinePackage = "jp.naver.line.android";
        public const string Album = "Story in Stock";

        /// <summary>Where the last picture went (a file path in the editor, the gallery on a phone).</summary>
        public static string LastSaved = "";

#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject lastUri;
#elif UNITY_IOS && !UNITY_EDITOR
        // Assets/Plugins/iOS/StoryPhotos.mm
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void StorySaveToPhotos(string path);
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void StorySharePicture(string path, string text);
#endif

        /// <summary>True once a picture has been saved, so it can be shared.</summary>
        public static bool HasSaved
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return lastUri != null;
#else
                return LastSaved.Length > 0;
#endif
            }
        }

        /// <summary>Saves a PNG. The message says what happened, in words for the player.</summary>
        public static bool Save(byte[] png, string fileName, out string message)
        {
            if (png == null || png.Length == 0) { message = "Nothing to save yet."; return false; }
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                int sdk;
                using (var ver = new AndroidJavaClass("android.os.Build$VERSION")) sdk = ver.GetStatic<int>("SDK_INT");
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var resolver = activity.Call<AndroidJavaObject>("getContentResolver"))
                using (var values = new AndroidJavaObject("android.content.ContentValues"))
                using (var media = new AndroidJavaClass("android.provider.MediaStore$Images$Media"))
                using (var collection = media.GetStatic<AndroidJavaObject>("EXTERNAL_CONTENT_URI"))
                {
                    values.Call("put", "_display_name", fileName);
                    values.Call("put", "mime_type", "image/png");
                    if (sdk >= 29) values.Call("put", "relative_path", "Pictures/" + Album);
                    var uri = resolver.Call<AndroidJavaObject>("insert", collection, values);
                    if (uri == null) { message = "The phone did not let the game save the picture."; return false; }
                    var bytes = new sbyte[png.Length];
                    Buffer.BlockCopy(png, 0, bytes, 0, png.Length);
                    using (var os = resolver.Call<AndroidJavaObject>("openOutputStream", uri))
                    {
                        os.Call("write", bytes);
                        os.Call("flush");
                        os.Call("close");
                    }
                    if (lastUri != null) lastUri.Dispose();
                    lastUri = uri;
                }
                LastSaved = "Pictures/" + Album + "/" + fileName;
                message = "Saved to your Photos (" + Album + ").";
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[StoryInStock] Save to gallery: " + e);
                message = "Could not save the picture.";
                return false;
            }
#elif UNITY_IOS && !UNITY_EDITOR
            try
            {
                string path = System.IO.Path.Combine(Application.temporaryCachePath, fileName);
                System.IO.File.WriteAllBytes(path, png);
                StorySaveToPhotos(path);   // the iPhone asks for permission the first time
                LastSaved = path;
                message = "Saving to your Photos.";
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[StoryInStock] Save to Photos: " + e);
                message = "Could not save the picture.";
                return false;
            }
#else
            try
            {
                string dir = System.IO.Path.Combine(System.IO.Directory.GetParent(Application.dataPath).FullName, "Keepsakes");
                System.IO.Directory.CreateDirectory(dir);
                string path = System.IO.Path.Combine(dir, fileName);
                System.IO.File.WriteAllBytes(path, png);
                LastSaved = path;
                message = "Saved to Keepsakes/" + fileName;
                Debug.Log("[StoryInStock] Keepsake saved: " + path);
                return true;
            }
            catch (Exception e)
            {
                message = "Could not save: " + e.Message;
                return false;
            }
#endif
        }

        /// <summary>Opens LINE with the last saved picture (or the share list when LINE is not installed).</summary>
        public static bool ShareToLine(string text, out string message)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (lastUri == null) { message = "Save the picture first."; return false; }
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    if (Start(activity, Send(text, LinePackage))) { message = ""; return true; }
                    // no LINE on this phone: let the visitor pick another app
                    using (var send = Send(text, null))
                    using (var intents = new AndroidJavaClass("android.content.Intent"))
                    using (var chooser = intents.CallStatic<AndroidJavaObject>("createChooser", send, "Share your story card"))
                        activity.Call("startActivity", chooser);
                    message = "LINE is not on this phone. Pick another app.";
                    return true;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[StoryInStock] Share: " + e);
                message = "Could not open LINE.";
                return false;
            }
#elif UNITY_IOS && !UNITY_EDITOR
            if (LastSaved.Length == 0) { message = "Save the picture first."; return false; }
            StorySharePicture(LastSaved, text ?? "");
            message = "";
            return true;
#else
            message = "Sharing to LINE works on the phone. (Editor: saved in the Keepsakes folder.)";
            return LastSaved.Length > 0;
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject Send(string text, string package)
        {
            var it = new AndroidJavaObject("android.content.Intent", "android.intent.action.SEND");
            it.Call<AndroidJavaObject>("setType", "image/png").Dispose();
            it.Call<AndroidJavaObject>("putExtra", "android.intent.extra.STREAM", lastUri).Dispose();
            if (!string.IsNullOrEmpty(text)) it.Call<AndroidJavaObject>("putExtra", "android.intent.extra.TEXT", text).Dispose();
            it.Call<AndroidJavaObject>("addFlags", 1).Dispose();   // FLAG_GRANT_READ_URI_PERMISSION: LINE may read the picture
            if (package != null) it.Call<AndroidJavaObject>("setPackage", package).Dispose();
            return it;
        }

        static bool Start(AndroidJavaObject activity, AndroidJavaObject intent)
        {
            try { activity.Call("startActivity", intent); return true; }
            catch (AndroidJavaException) { return false; }   // ActivityNotFoundException: the app is not installed
            finally { intent.Dispose(); }
        }
#endif

        /// <summary>Forget the last picture (a new visitor).</summary>
        public static void Forget()
        {
            LastSaved = "";
#if UNITY_ANDROID && !UNITY_EDITOR
            if (lastUri != null) { lastUri.Dispose(); lastUri = null; }
#endif
        }
    }
}

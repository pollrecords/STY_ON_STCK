using System;
using System.Reflection;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace StoryInStock.EditorTools
{
    /// <summary>
    /// Makes phone touches (and motion) from Unity Remote 5 reach the game.
    ///
    /// The Input System listens to Unity Remote through an editor class, UnityEditor.Remote.GenericRemote. In Unity 6.6
    /// that class moved to its own assembly (UnityEditor.GenericRemoteModule), but the Input System package still looks
    /// for it in the old place, finds nothing and silently never hears the phone: the picture streams to the phone,
    /// but touches are dropped. This connects the Input System's own Unity Remote handler to the class in its new place.
    /// It does nothing if the Input System already found it (a later package version fixes this).
    /// </summary>
    [InitializeOnLoad]
    static class RemoteTouchFix
    {
        static RemoteTouchFix() { EditorApplication.delayCall += Hook; }

        static void Hook()
        {
            try
            {
                const BindingFlags S = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
                var support = typeof(InputSystem).Assembly.GetType("UnityEngine.InputSystem.UnityRemoteSupport");
                var remote = Type.GetType("UnityEditor.Remote.GenericRemote, UnityEditor.GenericRemoteModule");
                if (support == null || remote == null) return;
                // the Input System found the old place by itself: nothing to fix
                if (typeof(EditorApplication).Assembly.GetType("UnityEditor.Remote.GenericRemote") != null) return;

                var process = support.GetMethod("ProcessMessageFromUnityRemote", S);
                var registered = support.GetField("s_RegisteredNativeHandler", S);
                if (process == null) return;
                var handler = (Func<IntPtr, bool>)Delegate.CreateDelegate(typeof(Func<IntPtr, bool>), process);

                var remove = remote.GetMethod("RemoveMessageHandler");
                var add = remote.GetMethod("AddMessageHandler");
                if (registered != null && registered.GetValue(null) is Func<IntPtr, bool> old) remove?.Invoke(null, new object[] { old });
                add.Invoke(null, new object[] { handler });
                registered?.SetValue(null, handler);

                // the phone says "hello" once, when it connects; if that was before we were listening, replay it so the
                // phone's touchscreen and motion sensor are added (otherwise touches stay ignored until a reconnect)
                var connected = support.GetProperty("isConnected", S);
                if (EditorApplication.isRemoteConnected && connected != null && !(bool)connected.GetValue(null))
                {
                    IntPtr hello = Marshal.AllocHGlobal(32);
                    try
                    {
                        for (int i = 0; i < 32; i++) Marshal.WriteByte(hello, i, 0);
                        Marshal.WriteByte(hello, 0, 1);      // MessageType.Hello
                        Marshal.WriteInt32(hello, 1, 24);    // length
                        handler(hello);
                    }
                    finally { Marshal.FreeHGlobal(hello); }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[StoryInStock] Could not connect Unity Remote touch input: " + e.Message);
            }
        }
    }
}

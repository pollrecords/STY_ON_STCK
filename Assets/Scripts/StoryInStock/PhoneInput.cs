using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace StoryInStock
{
    /// <summary>
    /// Makes phone input reach the game. In the editor, Unity's Input System normally only accepts touch and mouse
    /// while the Game view has keyboard focus, so touches from a phone running Unity Remote 5 (USB) were dropped.
    /// Here every device's input goes to the game while playing, and the game keeps running when the window is
    /// in the background (you are looking at the phone, not the laptop).
    /// </summary>
    public static class PhoneInput
    {
        public static void Prepare()
        {
            Application.runInBackground = true;
#if ENABLE_INPUT_SYSTEM && UNITY_EDITOR
            var s = InputSystem.settings;
            if (s != null)
            {
                s.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                s.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            }
#endif
        }
    }
}

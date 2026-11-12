using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace StoryInStock.EditorTools
{
    /// <summary>
    /// The Game view renders the game at the size of its panel. A small panel means a tiny picture, so text and art
    /// look pixelated (on a phone it is sharp). This sets the Game view to a real phone screen, 1080 x 1920, so it
    /// renders at full size and is only scaled down for display.
    /// </summary>
    public static class PhoneView
    {
        const string Label = "Story in Stock phone";

        [MenuItem("Story in Stock/Game View: Phone 1080 x 1920 (sharp)")]
        public static void Set()
        {
            try
            {
                var asm = typeof(Editor).Assembly;
                var sizesType = asm.GetType("UnityEditor.GameViewSizes");
                var single = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
                object sizes = single.GetProperty("instance").GetValue(null);
                object groupType = sizesType.GetProperty("currentGroupType").GetValue(sizes);
                object group = sizesType.GetMethod("GetGroup").Invoke(sizes, new[] { groupType });
                var groupT = group.GetType();
                var texts = (string[])groupT.GetMethod("GetDisplayTexts").Invoke(group, null);
                int index = Array.FindIndex(texts, t => t.StartsWith(Label));
                if (index < 0)
                {
                    var sizeType = asm.GetType("UnityEditor.GameViewSize");
                    var kindType = asm.GetType("UnityEditor.GameViewSizeType");
                    object fixedRes = Enum.Parse(kindType, "FixedResolution");
                    object size = Activator.CreateInstance(sizeType, fixedRes, 1080, 1920, Label);
                    groupT.GetMethod("AddCustomSize").Invoke(group, new[] { size });
                    index = (int)groupT.GetMethod("GetTotalCount").Invoke(group, null) - 1;
                }
                var gvType = asm.GetType("UnityEditor.GameView");
                var gv = EditorWindow.GetWindow(gvType);
                const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                var sel = gvType.GetProperty("selectedSizeIndex", F);
                if (sel != null) sel.SetValue(gv, index);
                else gvType.GetMethod("SizeSelectionCallback", F).Invoke(gv, new object[] { index, null });
                var low = gvType.GetProperty("lowResolutionForAspectRatios", F);
                if (low != null) low.SetValue(gv, false);
                gv.Repaint();
                Debug.Log("[StoryInStock] Game view set to 1080 x 1920. Make the Game view bigger (or Shift+Space) to see it larger.");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[StoryInStock] Could not set the Game view size automatically (" + e.Message + "). " +
                                 "In the Game view's size menu add a Fixed Resolution 1080 x 1920 and pick it.");
            }
        }
    }
}

#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace StoryInStock.EditorTools
{
    /// <summary>
    /// "Director" window: pick the background, up to three characters, the light and the camera from dropdowns.
    /// While the game is playing the shot appears live; the finished @shot line can be copied into the story text.
    /// </summary>
    public class StageDirectorWindow : EditorWindow
    {
        int bg, light, cam;
        readonly int[] who = new int[3];
        readonly int[] slot = { 1, 2, 3 };
        readonly string[] pose = { "", "", "" };
        float camSecs = 5f;
        Vector2 scroll;

        [MenuItem("Story in Stock/Stage/Open Director Window")]
        public static void Open()
        {
            var w = GetWindow<StageDirectorWindow>("Stage Director");
            w.minSize = new Vector2(380, 520);
        }

        static string[] WithFirst(string first, List<string> rest)
        {
            var l = new List<string> { first };
            l.AddRange(rest);
            return l.ToArray();
        }

        void OnGUI()
        {
            var lib = AssetDatabase.LoadAssetAtPath<StageLibrary>(StageTools.LibPath);
            if (lib == null)
            {
                EditorGUILayout.HelpBox("The stage is not set up yet.", MessageType.Info);
                if (GUILayout.Button("Set Up Stage (one click)", GUILayout.Height(36))) StageTools.SetUp();
                return;
            }

            scroll = EditorGUILayout.BeginScrollView(scroll);
            string[] bgs = WithFirst("(keep current)", lib.Names("bg"));
            string[] chars = WithFirst("(nobody)", lib.Names("char"));
            // include the people of the story even if their art is not there yet
            foreach (var c in new[] { "cathy", "friend", "austin", "jieying" })
                if (System.Array.IndexOf(chars, c) < 0) { var l = new List<string>(chars); l.Add(c); chars = l.ToArray(); }

            EditorGUILayout.LabelField("1. Where", EditorStyles.boldLabel);
            bg = EditorGUILayout.Popup("Background", Mathf.Clamp(bg, 0, bgs.Length - 1), bgs);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("2. Who is in the shot", EditorStyles.boldLabel);
            for (int i = 0; i < 3; i++)
            {
                EditorGUILayout.BeginHorizontal();
                who[i] = EditorGUILayout.Popup(who[i] = Mathf.Clamp(who[i], 0, chars.Length - 1), chars, GUILayout.MinWidth(120));
                slot[i] = EditorGUILayout.Popup(slot[i], StageView.SlotNames, GUILayout.Width(90));
                pose[i] = EditorGUILayout.TextField(pose[i], GUILayout.Width(80));
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.LabelField("(the small box is the pose, for example: sad - only if the art has one)", EditorStyles.miniLabel);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("3. Light", EditorStyles.boldLabel);
            light = EditorGUILayout.Popup("Light", Mathf.Clamp(light, 0, StageView.LightNames.Length - 1), StageView.LightNames);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("4. Camera", EditorStyles.boldLabel);
            cam = EditorGUILayout.Popup("Camera move", Mathf.Clamp(cam, 0, StageView.CamNames.Length - 1), StageView.CamNames);
            camSecs = EditorGUILayout.Slider("Seconds", camSecs, 0.5f, 20f);

            string line = Line(bgs, chars);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Your line for the story text", EditorStyles.boldLabel);
            EditorGUILayout.SelectableLabel(line, EditorStyles.textField, GUILayout.Height(22));
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Copy line", GUILayout.Height(30))) { EditorGUIUtility.systemCopyBuffer = line; ShowNotification(new GUIContent("Copied. Paste it into chapter1.txt")); }
            GUI.enabled = Application.isPlaying && StageView.Current != null;
            if (GUILayout.Button("Show it in the game now", GUILayout.Height(30))) Preview(line);
            GUI.enabled = true;
            EditorGUILayout.EndHorizontal();
            if (!Application.isPlaying)
                EditorGUILayout.HelpBox("Press Play to see the shot live. Tip: press Esc in the game to pause the story while you direct.", MessageType.None);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Quick try (while playing)", EditorStyles.boldLabel);
            Quick("Light", StageView.LightNames, "light");
            Quick("Camera", StageView.CamNames, "cam");
            Quick("Effect", StageView.FxNames, "fx");
            EditorGUILayout.EndScrollView();
        }

        string Line(string[] bgs, string[] chars)
        {
            string b = bg > 0 && bg < bgs.Length ? bgs[bg] : "-";
            var cast = new List<string>();
            for (int i = 0; i < 3; i++)
                if (who[i] > 0 && who[i] < chars.Length)
                {
                    string t = chars[who[i]] + ":" + StageView.SlotNames[slot[i]];
                    if (!string.IsNullOrEmpty(pose[i])) t += ":" + pose[i].Trim();
                    cast.Add(t);
                }
            string c = cast.Count > 0 ? string.Join(" ", cast.ToArray()) : "none";
            string cm = StageView.CamNames[cam];
            if (cm == "pushin" || cm == "pullout" || cm.StartsWith("pan") || cm == "close" || cm == "medium" || cm == "wide")
                cm += " " + camSecs.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
            return "@shot " + b + " | " + c + " | " + StageView.LightNames[light] + " | " + cm;
        }

        void Preview(string line)
        {
            if (StoryGame.Instance != null) StoryGame.Instance.ShowTalkForPreview();
            StageView.Current.Run("shot", line.Substring(6));
        }

        void Quick(string label, string[] names, string cmd)
        {
            EditorGUILayout.LabelField(label, EditorStyles.miniBoldLabel);
            GUI.enabled = Application.isPlaying && StageView.Current != null;
            int perRow = 4, n = 0;
            EditorGUILayout.BeginHorizontal();
            foreach (var nm in names)
            {
                if (n == perRow) { EditorGUILayout.EndHorizontal(); EditorGUILayout.BeginHorizontal(); n = 0; }
                if (GUILayout.Button(nm))
                {
                    if (StoryGame.Instance != null) StoryGame.Instance.ShowTalkForPreview();
                    StageView.Current.Run(cmd, nm);
                }
                n++;
            }
            EditorGUILayout.EndHorizontal();
            GUI.enabled = true;
        }
    }
}
#endif

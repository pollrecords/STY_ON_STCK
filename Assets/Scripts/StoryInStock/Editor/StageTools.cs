#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace StoryInStock.EditorTools
{
    /// <summary>
    /// Story in Stock / Stage menu: one-click setup, automatic art list, and a script check for stage commands.
    /// Drop pictures into Assets/Stage/Backgrounds or Assets/Stage/Characters and the list updates by itself.
    /// </summary>
    public static class StageTools
    {
        public const string Root = "Assets/Stage";
        public const string LibPath = "Assets/Resources/StageLibrary.asset";
        static bool queued;

        [MenuItem("Story in Stock/Stage/1. Set Up Stage (one click)")]
        public static void SetUp()
        {
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "Resources"));
            foreach (var f in new[] { "Stage", "Stage/Backgrounds", "Stage/Characters" })
                Directory.CreateDirectory(Path.Combine(Application.dataPath, f));
            foreach (var c in new[] { "cathy", "friend", "austin", "jieying" })
                Directory.CreateDirectory(Path.Combine(Application.dataPath, "Stage/Characters/" + c));
            AssetDatabase.Refresh();

            // use the art we already have as the first background and character
            // the painted store (Story in Stock > Store > Build Store From Art) makes a layered Backgrounds/store folder; the old sketch is only a stand-in
            if (!AssetDatabase.IsValidFolder(Root + "/Backgrounds/store"))
                CopyIfMissing("Assets/backgrounds/storePOV.png", Root + "/Backgrounds/store.png");
            if (!Directory.Exists(Root + "/Characters/chen") || Directory.GetFiles(Root + "/Characters/chen", "*.png").Length == 0) // Chen has a folder of poses
                CopyIfMissing("Assets/characters/ERHU_filled.png", Root + "/Characters/chen.png");

            string guide = Path.Combine(Application.dataPath, "Stage/HOW TO DIRECT.txt");
            if (!File.Exists(guide)) File.WriteAllText(guide, GuideStub);
            AssetDatabase.Refresh();
            Rebuild();
            Debug.Log("[StoryInStock] Stage ready. Read Assets/Stage/HOW TO DIRECT.txt, then open Story in Stock / Stage / Open Director Window.");
        }

        const string GuideStub =
            "STAGE QUICK GUIDE\n\n" +
            "1. Put pictures in Assets/Stage/Backgrounds and Assets/Stage/Characters.\n" +
            "   One picture = one file (store.png).  Layered = a folder (store/00_far.png, store/10_counter.png).\n" +
            "   The number at the start of a layer name is its depth: 00 is far away, 99 is closest.\n" +
            "   A pose or expression is a layer with @ in its name: 20_face@happy.png, 20_face@sad.png.\n" +
            "2. The art list updates by itself (or: Story in Stock / Stage / Refresh Art List).\n" +
            "3. Direct inside Assets/Resources/Story/chapter1.txt with lines such as:\n" +
            "     @shot store | chen:right cathy:left | rainy | pushin 5\n" +
            "     @light night      @cam close chen      @fx rain      @bars on\n" +
            "4. Or use Story in Stock / Stage / Open Director Window to build the line with dropdowns.\n";

        static void CopyIfMissing(string from, string to)
        {
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(to) != null) return;
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(from) == null) { Debug.LogWarning("[StoryInStock] Could not find " + from + " to use as a starting picture."); return; }
            if (!AssetDatabase.CopyAsset(from, to)) Debug.LogWarning("[StoryInStock] Could not copy " + from);
        }

        [MenuItem("Story in Stock/Stage/2. Refresh Art List")]
        public static void Rebuild()
        {
            queued = false;
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "Resources"));
            var lib = AssetDatabase.LoadAssetAtPath<StageLibrary>(LibPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<StageLibrary>();
                AssetDatabase.CreateAsset(lib, LibPath);
            }
            lib.entries.Clear();
            Scan(lib, "Backgrounds", "bg");
            Scan(lib, "Characters", "char");
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            Debug.Log("[StoryInStock] Art list updated. Backgrounds: " + string.Join(", ", lib.Names("bg").ToArray()) +
                      "  |  Characters: " + string.Join(", ", lib.Names("char").ToArray()));
        }

        static void Scan(StageLibrary lib, string sub, string kind)
        {
            string dir = Root + "/" + sub;
            if (!Directory.Exists(dir)) return;
            var unionCrop = new Dictionary<string, Rect>();
            var sizes = new Dictionary<string, Vector2Int>();
            var made = new List<StageLibrary.Entry>();

            foreach (var file in Directory.GetFiles(dir, "*.*", SearchOption.AllDirectories))
            {
                string ext = Path.GetExtension(file).ToLowerInvariant();
                if (ext != ".png" && ext != ".jpg" && ext != ".jpeg") continue;
                string path = file.Replace('\\', '/');
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (tex == null) continue;

                string rel = path.Substring(dir.Length + 1);
                int slash = rel.IndexOf('/');
                string group, layer = Path.GetFileNameWithoutExtension(rel);
                if (slash > 0) group = StageLibrary.Norm(rel.Substring(0, slash));
                else group = StageLibrary.Norm(layer);

                var e = new StageLibrary.Entry { kind = kind, group = group, layer = layer, texture = tex, order = LeadingNumber(layer) };
                made.Add(e);

                Vector2Int sz;
                if (sizes.TryGetValue(group, out sz))
                {
                    if (sz.x != tex.width || sz.y != tex.height)
                        Debug.LogWarning("[StoryInStock] Layers of '" + group + "' have different sizes (" + layer + "). Export every layer on the same canvas size so they line up.");
                }
                else sizes[group] = new Vector2Int(tex.width, tex.height);

                if (kind == "char")
                {
                    Rect r = AlphaBounds(path);
                    e.headX = foundHeadX; // across the whole picture, made relative to the crop below
                    Rect u;
                    if (unionCrop.TryGetValue(group, out u)) r = Union(u, r);
                    unionCrop[group] = r;
                }
            }

            foreach (var e in made)
            {
                if (kind == "char" && unionCrop.ContainsKey(e.group))
                {
                    e.crop = unionCrop[e.group];
                    e.headX = Mathf.Clamp01((e.headX - e.crop.x) / Mathf.Max(0.01f, e.crop.width));
                }
                lib.entries.Add(e);
            }
        }

        static int LeadingNumber(string s)
        {
            int i = 0;
            while (i < s.Length && char.IsDigit(s[i])) i++;
            int v;
            return i > 0 && int.TryParse(s.Substring(0, i), out v) ? v : 0;
        }

        static Rect Union(Rect a, Rect b)
        {
            float x0 = Mathf.Min(a.xMin, b.xMin), y0 = Mathf.Min(a.yMin, b.yMin);
            float x1 = Mathf.Max(a.xMax, b.xMax), y1 = Mathf.Max(a.yMax, b.yMax);
            return new Rect(x0, y0, x1 - x0, y1 - y0);
        }

        /// <summary>The box around everything actually drawn (so empty space around a character is ignored).</summary>
        /// <summary>
        /// The biggest stretch of drawn columns (or rows), allowing small gaps, so a lone speck far from the drawing
        /// does not stretch the crop. Thin parts (a fishing rod) still count.
        /// </summary>
        static void MainSpan(int[] counts, int n, out int lo, out int hi)
        {
            int gap = Mathf.Max(8, n / 60);
            lo = -1; hi = -1; int bestSum = 0;
            int s0 = -1, last = -1, sum = 0;
            for (int i = 0; i <= n; i++)
            {
                bool on = i < n && counts[i] >= 2;
                if (on)
                {
                    if (s0 < 0 || i - last > gap)
                    {
                        if (s0 >= 0 && sum > bestSum) { bestSum = sum; lo = s0; hi = last; }
                        s0 = i; sum = 0;
                    }
                    last = i; sum += counts[i];
                }
            }
            if (s0 >= 0 && sum > bestSum) { lo = s0; hi = last; }
        }

        static float foundHeadX = 0.5f;

        static Rect AlphaBounds(string assetPath)
        {
            foundHeadX = 0.5f;
            var full = new Rect(0, 0, 1, 1);
            try
            {
                var bytes = File.ReadAllBytes(Path.Combine(Directory.GetCurrentDirectory(), assetPath));
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!t.LoadImage(bytes)) { Object.DestroyImmediate(t); return full; }
                int w = t.width, h = t.height;
                var px = t.GetPixels32();
                // count clearly drawn pixels per column and row; faint specks and stray marks near the edges are ignored,
                // so the crop hugs the character (a wide canvas with the figure in one part is framed on the figure)
                var cols = new int[w]; var rows = new int[h];
                for (int y = 0; y < h; y += 2)
                    for (int x = 0; x < w; x += 2)
                        if (px[y * w + x].a > 60) { cols[x]++; rows[y]++; }
                int minX, maxX, minY, maxY;
                MainSpan(cols, w, out minX, out maxX);
                MainSpan(rows, h, out minY, out maxY);
                // the head: the middle of what is drawn in the top eighth of the figure
                var xs = new List<int>();
                for (int y = maxY; maxX >= 0 && y > maxY - (maxY - minY) / 8; y -= 4)
                    for (int x = minX; x <= maxX; x += 4) if (px[y * w + x].a > 60) xs.Add(x);
                if (xs.Count > 0) { xs.Sort(); foundHeadX = xs[xs.Count / 2] / (float)w; }
                Object.DestroyImmediate(t);
                if (maxX < 0) return full;
                float pad = 0.015f;
                float x0 = Mathf.Max(0f, minX / (float)w - pad), x1 = Mathf.Min(1f, (maxX + 1) / (float)w + pad);
                float y0 = Mathf.Max(0f, minY / (float)h - pad), y1 = Mathf.Min(1f, (maxY + 1) / (float)h + pad);
                return new Rect(x0, y0, x1 - x0, y1 - y0);
            }
            catch { return full; }
        }

        public static void QueueRebuild()
        {
            if (queued) return;
            queued = true;
            EditorApplication.delayCall += Rebuild;
        }

        [MenuItem("Story in Stock/Stage/Open Guide")]
        public static void OpenGuide()
        {
            var g = AssetDatabase.LoadAssetAtPath<Object>(Root + "/HOW TO DIRECT.txt");
            if (g != null) { Selection.activeObject = g; EditorGUIUtility.PingObject(g); }
            else Debug.Log("[StoryInStock] Run Story in Stock / Stage / 1. Set Up Stage first.");
        }

        // ------------------------------------------------------------------ script check
        public static int CheckScript(StoryScript s)
        {
            var lib = AssetDatabase.LoadAssetAtPath<StageLibrary>(LibPath);
            int problems = 0;
            foreach (var b in s.beats)
            {
                if (b.kind != BK.Stage) continue;
                string args = b.text ?? "";
                var toks = args.Split(new[] { ' ', ',' }, System.StringSplitOptions.RemoveEmptyEntries);
                switch (b.key)
                {
                    case "bg": if (toks.Length > 0) NeedArt(lib, "bg", toks[0], ref problems); break;
                    case "enter": if (toks.Length > 0) NeedArt(lib, "char", toks[0], ref problems); break;
                    case "cast": CheckCast(lib, args, ref problems); break;
                    case "light": CheckName(toks, StageView.LightNames, "light", true, ref problems); break;
                    case "cam": CheckName(toks, StageView.CamNames, "camera move", false, ref problems); break;
                    case "fx": CheckName(toks, StageView.FxNames, "effect", false, ref problems); break;
                    case "shot":
                    {
                        var f = args.Split('|');
                        if (f.Length > 0 && f[0].Trim().Length > 1) { var t = f[0].Trim().Split(' '); NeedArt(lib, "bg", t[0], ref problems); }
                        if (f.Length > 1) CheckCast(lib, f[1], ref problems);
                        if (f.Length > 2 && f[2].Trim().Length > 1) CheckName(f[2].Trim().Split(' '), StageView.LightNames, "light", true, ref problems);
                        if (f.Length > 3 && f[3].Trim().Length > 1) CheckName(f[3].Trim().Split(' '), StageView.CamNames, "camera move", false, ref problems);
                        break;
                    }
                }
            }
            return problems;
        }

        static void CheckCast(StageLibrary lib, string args, ref int problems)
        {
            foreach (var t in args.Split(new[] { ' ', ',' }, System.StringSplitOptions.RemoveEmptyEntries))
            {
                string k = t.Split(':')[0];
                if (StageLibrary.Norm(k) == "none" || k == "-") continue;
                NeedArt(lib, "char", k, ref problems);
            }
        }

        static void NeedArt(StageLibrary lib, string kind, string name, ref int problems)
        {
            if (name == "-" || name.Length == 0) return;
            if (lib == null || !lib.Has(kind, name))
            {
                Debug.LogWarning("[StoryInStock] No " + (kind == "bg" ? "background" : "character") + " art for '" + name + "' yet. A placeholder card will show. Add it to Assets/Stage/" + (kind == "bg" ? "Backgrounds" : "Characters") + ".");
                problems++;
            }
        }

        static void CheckName(string[] toks, string[] names, string what, bool allowHex, ref int problems)
        {
            if (toks.Length == 0) return;
            string n = toks[0].ToLowerInvariant();
            if (allowHex && n.StartsWith("#")) return;
            if (System.Array.IndexOf(names, n) < 0)
            {
                Debug.LogError("[StoryInStock] Unknown " + what + " '" + n + "'. Use one of: " + string.Join(", ", names));
                problems++;
            }
        }
    }

    /// <summary>Keeps the art list and the picture import settings right whenever files change in Assets/Stage.</summary>
    public class StageImporter : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(StageTools.Root + "/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.maxTextureSize = 4096;
            ti.isReadable = false;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
        }

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            foreach (var list in new[] { imported, deleted, moved, movedFrom })
                foreach (var p in list)
                    if (p.StartsWith(StageTools.Root + "/") && !p.EndsWith(".txt") && !p.EndsWith(".meta"))
                    {
                        StageTools.QueueRebuild();
                        return;
                    }
        }
    }
}
#endif

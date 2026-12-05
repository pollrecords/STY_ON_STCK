using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace StoryInStock
{
    /// <summary>
    /// The cinematic stage that lives in the picture area of the talk screen.
    /// Layered backgrounds (with depth), characters (with layers, poses, talking), light, camera moves,
    /// rain / dust, letterbox bars. Everything is driven by "@" lines in the story text (see STAGE GUIDE)
    /// or live from the Stage Director window. Nothing here uses coroutines, so it never breaks when a
    /// screen is switched off and on again.
    /// </summary>
    public class StageView : MonoBehaviour
    {
        public const float W = 1080f, H = 1920f; // the whole portrait screen, like a short-form video
        const float Over = 1.1f; // backgrounds are drawn a bit bigger than the frame so camera moves never show an edge
        public static StageView Current;

        public static readonly string[] LightNames = { "day", "rainy", "dusk", "night", "warm", "cold", "sad", "memory", "tense", "dark", "spot", "off", "flash" };
        public static readonly string[] CamNames = { "wide", "medium", "close", "knees", "torso", "chest", "face", "eyes", "hands", "pushin", "pullout", "panleft", "panright", "panup", "pandown", "shake", "handheld", "auto", "reset" };
        public static readonly string[] SlotNames = { "farleft", "left", "center", "right", "farright" };
        public static readonly string[] FxNames = { "off", "rain", "dust" };

        // ------------------------------------------------------------------ state
        class Actor
        {
            public string key, pose = "";
            public RectTransform rt;
            public CanvasGroup cg;
            public List<RawImage> imgs = new List<RawImage>();
            public List<string> bases = new List<string>();
            public List<string> variants = new List<string>();
            public float x, tx, a, ta = 1f, dim = 1f, tdim = 1f, mouthT;
            public bool leaving, talking, mouthOpen, flip;
            public float headX = 0.5f;
            public string shown = "";                       // the pose on screen (a new one melts in)
            public float pop;                               // a small "alive" bounce when the pose changes
            public List<float> fade = new List<float>();    // each picture: 1 = shown, going to 0 = melting away
        }

        class BgSet
        {
            public RectTransform rt;
            public CanvasGroup cg;
            public List<RectTransform> layers = new List<RectTransform>();
            public List<float> depth = new List<float>();
            public float fadeT, fadeDur;
        }

        class Particle { public RectTransform rt; public float x, y, speed, drift, phase; }

        StageLibrary lib;
        RectTransform root, world, bgRoot, castRoot, fxRoot;
        Image accent, vigImg, lightImg, flashImg, barTop, barBot;
        Image cover, lidTop, lidBot; string coverKind = ""; float coverK; int coverDir, coverHold; // transitions (@trans)
        Color accentColor = new Color(0.949f, 0.568f, 0.494f);
        float tintAmt = 0.62f;

        readonly List<BgSet> bgSets = new List<BgSet>();
        string bgName = "", defaultBg = "store";
        readonly List<Actor> actors = new List<Actor>();
        string lastSpeaker;
        float time;

        // camera
        float zoom = 1f, fx, fy;
        bool ctOn; float ctT, ctDur = 1f, ctZ0, ctX0, ctY0, ctZ1, ctX1, ctY1;
        float shakeAmp, shakeDecay = 1f, hand;
        bool camLocked, autoCam = true;

        // light
        Color lc = new Color(1, 1, 1, 0); float vigA = 0.10f;
        bool ltOn; float ltT, ltDur = 1f, v0, v1; Color lc0, lc1;
        float flashA, flashRate = 2f;

        // bars
        float barH, barTarget;

        // particles
        readonly List<Particle> parts = new List<Particle>();
        string fxMode = "off";

        static Sprite vigSprite;

        // ------------------------------------------------------------------ build
        public static StageView Build(RectTransform art, StageLibrary library, Color accentCol)
        {
            var rt = UIKit.Node("Stage", art);
            UIKit.Place(rt, 0, 0, W, H);
            var v = rt.gameObject.AddComponent<StageView>();
            v.Init(rt, library, accentCol);
            return v;
        }

        void Init(RectTransform rt, StageLibrary library, Color accentCol)
        {
            lib = library; root = rt; Current = this;
            accentColor = accentCol; tintAmt = lib.accentTint;
            defaultBg = lib.DefaultBackground();

            world = UIKit.Node("World", root);
            world.anchorMin = world.anchorMax = world.pivot = new Vector2(0.5f, 0.5f);
            world.sizeDelta = new Vector2(W, H);
            world.anchoredPosition = Vector2.zero;

            bgRoot = UIKit.Node("Backgrounds", world); UIKit.Stretch(bgRoot);
            accent = UIKit.Box("Tint", world, Color.clear, false); UIKit.Stretch(accent.rectTransform); accent.raycastTarget = false;
            castRoot = UIKit.Node("Cast", world); UIKit.Stretch(castRoot);

            fxRoot = UIKit.Node("Fx", root); UIKit.Stretch(fxRoot);

            vigImg = UIKit.Box("Vignette", root, new Color(0, 0, 0, 0), false);
            UIKit.Stretch(vigImg.rectTransform); vigImg.sprite = Vignette(); vigImg.raycastTarget = false;
            lightImg = UIKit.Box("Light", root, new Color(1, 1, 1, 0), false);
            UIKit.Stretch(lightImg.rectTransform); lightImg.raycastTarget = false;
            flashImg = UIKit.Box("Flash", root, new Color(1, 1, 1, 0), false);
            UIKit.Stretch(flashImg.rectTransform); flashImg.raycastTarget = false;
            cover = UIKit.Box("Transition", root, Color.clear, false); UIKit.Stretch(cover.rectTransform); cover.raycastTarget = false;
            lidTop = Lid("LidTop", 1f); lidBot = Lid("LidBottom", 0f);

            barTop = UIKit.Box("BarTop", root, Color.black, false); barTop.raycastTarget = false;
            var bt = barTop.rectTransform; bt.anchorMin = new Vector2(0, 1); bt.anchorMax = new Vector2(1, 1); bt.pivot = new Vector2(0.5f, 1f);
            bt.anchoredPosition = Vector2.zero; bt.sizeDelta = new Vector2(0, 0);
            barBot = UIKit.Box("BarBottom", root, Color.black, false); barBot.raycastTarget = false;
            var bb = barBot.rectTransform; bb.anchorMin = new Vector2(0, 0); bb.anchorMax = new Vector2(1, 0); bb.pivot = new Vector2(0.5f, 0f);
            bb.anchoredPosition = Vector2.zero; bb.sizeDelta = new Vector2(0, 0);

            SetAccent(accentColor);
            SetBg(defaultBg, 0f);
        }

        void OnDestroy() { if (Current == this) Current = null; }

        static Sprite Vignette()
        {
            if (vigSprite != null) return vigSprite;
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    byte a = (byte)(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.25f, d)) * 255f);
                    px[y * n + x] = new Color32(255, 255, 255, a);
                }
            tex.SetPixels32(px); tex.Apply();
            vigSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return vigSprite;
        }

        // ------------------------------------------------------------------ public api used by the game
        public static string ActorFor(string speakerCode)
        {
            switch (speakerCode)
            {
                case "C": return "chen";
                case "K": case "L": return "cathy";
                case "N": return "snow";
                case "B": return "friend";
                case "A": return "austin";
                case "J": return "jieying";
                default: return null;
            }
        }

        public void SetAccent(Color c)
        {
            accentColor = c;
            accent.color = new Color(c.r, c.g, c.b, tintAmt);
        }

        public void SetCastVisible(bool v) { castRoot.gameObject.SetActive(v); }

        /// <summary>Old style "@char chen": one character in the middle (or nobody).</summary>
        public void CastOnly(string key)
        {
            key = StageLibrary.Norm(key);
            if (key == "" || key == "none") CastCmd("none");
            else CastCmd(key + ":center");
        }

        /// <summary>Called for every spoken line: the speaker talks, the others dim, the camera drifts toward the speaker.</summary>
        public void Speak(string code, float seconds)
        {
            lastSpeaker = ActorFor(code);
            Actor sp = lastSpeaker != null ? Find(lastSpeaker) : null;
            foreach (var a in actors)
            {
                bool me = sp != null && a == sp;
                a.talking = me;
                a.tdim = (sp != null && !me && !a.leaving) ? 0.72f : 1f;
                RefreshLayers(a);
            }
            if (autoCam && !camLocked)
            {
                if (sp != null) CamTo(1.14f, Mathf.Clamp(sp.tx / (W * 0.5f), -1f, 1f), 0.3f, Mathf.Max(1.6f, seconds));
                else CamTo(1.02f, 0f, 0f, 1.6f);
            }
        }

        public void EndSpeak()
        {
            foreach (var a in actors) { a.talking = false; a.tdim = 1f; RefreshLayers(a); }
        }

        Image Lid(string name, float edge)
        {
            var i = UIKit.Box(name, root, new Color(0.05f, 0.04f, 0.06f, 1f), false); i.raycastTarget = false;
            var r = i.rectTransform; r.anchorMin = new Vector2(0f, edge); r.anchorMax = new Vector2(1f, edge); r.pivot = new Vector2(0.5f, edge); r.sizeDelta = Vector2.zero;
            return i;
        }

        /// <summary>
        /// A transition: covers the picture, and uncovers it by itself after the commands that follow have changed the shot.
        /// dip = through black, white = a soft bright wash (a memory, a warm thought), wipe = a sheet of paper sweeps across
        /// (time passes), blink = eyes closing and opening.
        /// </summary>
        public System.Collections.IEnumerator Cover(string kind)
        {
            coverKind = kind.Length > 0 ? kind : "dip"; coverK = 0f; coverDir = 1;
            while (coverDir == 1) yield return null;
        }

        void UpdateCover(float dt)
        {
            if (coverDir == 0) return;
            float speed = (coverKind == "wipe" ? 2.6f : coverKind == "white" ? 2f : 3.2f) * StoryGame.PlaySpeed;
            if (coverDir == 1 && (coverK += dt * speed) >= 1f) { coverK = 1f; coverDir = -1; coverHold = 4; }
            else if (coverDir == -1 && coverHold > 0) coverHold--;                       // the new shot settles while covered
            else if (coverDir == -1 && (coverK -= dt * speed * 0.8f) <= 0f) { coverK = 0f; coverDir = 0; }
            float k = Mathf.SmoothStep(0f, 1f, coverK);
            bool lids = coverKind == "blink", wipe = coverKind == "wipe";
            cover.color = lids ? Color.clear : wipe ? new Color(0.94f, 0.9f, 0.83f, coverK > 0f ? 1f : 0f)
                : coverKind == "white" ? new Color(1f, 0.97f, 0.9f, k) : new Color(0.03f, 0.02f, 0.04f, k);
            // the sheet comes in from the left and leaves to the right
            cover.rectTransform.anchorMin = new Vector2(wipe && coverDir == -1 ? 1f - k : 0f, 0f);
            cover.rectTransform.anchorMax = new Vector2(wipe && coverDir == 1 ? k : 1f, 1f);
            lidTop.rectTransform.sizeDelta = lidBot.rectTransform.sizeDelta = new Vector2(0f, lids ? k * H * 0.505f : 0f);
        }

        public void ResetAll()
        {
            coverDir = 0; coverK = 0f; cover.color = Color.clear; lidTop.rectTransform.sizeDelta = lidBot.rectTransform.sizeDelta = Vector2.zero;
            for (int i = actors.Count - 1; i >= 0; i--) Destroy(actors[i].rt.gameObject);
            actors.Clear();
            SetBg(defaultBg, 0f);
            lc = new Color(1, 1, 1, 0); vigA = 0.10f; ltOn = false; flashA = 0f;
            SetFx("off");
            barH = barTarget = 0f;
            zoom = 1f; fx = 0f; fy = 0f; ctOn = false; shakeAmp = 0f; hand = 0f;
            camLocked = false; autoCam = true;
            tintAmt = lib.accentTint; SetAccent(accentColor);
            lastSpeaker = null;
        }

        // ------------------------------------------------------------------ commands
        static readonly char[] Sp = { ' ' };
        static string[] Tok(string s) { return s.Split(Sp, StringSplitOptions.RemoveEmptyEntries); }
        static bool P(string s, ref float v)
        {
            float f;
            if (float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out f)) { v = f; return true; }
            return false;
        }
        static bool Use(string s) { s = s.Trim(); return s.Length > 0 && s != "-"; }

        public void Run(string cmd, string args)
        {
            if (args == null) args = "";
            args = args.Trim();
            var t = Tok(args);
            switch (cmd)
            {
                case "shot": ShotCmd(args); break;
                case "bg":
                {
                    if (t.Length == 0) break;
                    float s = 0.6f; if (t.Length > 1) P(t[1], ref s);
                    SetBg(t[0], s);
                    break;
                }
                case "cast": CastCmd(args); break;
                case "enter": if (t.Length > 0) Enter(t); break;
                case "exit":
                {
                    if (t.Length == 0) break;
                    if (t[0].ToLowerInvariant() == "all") CastCmd("none");
                    else { var a = Find(StageLibrary.Norm(t[0])); if (a != null) Leave(a); }
                    break;
                }
                case "pose":
                {
                    if (t.Length < 2) break;
                    var a = Find(StageLibrary.Norm(t[0]));
                    if (a != null) { a.pose = t[1].ToLowerInvariant(); RefreshLayers(a); }
                    break;
                }
                case "light": LightCmd(args); break;
                case "cam": CamCmd(args); break;
                case "fx": SetFx(args.ToLowerInvariant()); break;
                case "bars":
                {
                    string a0 = t.Length > 0 ? t[0].ToLowerInvariant() : "on";
                    float h = 90f;
                    if (a0 == "off") barTarget = 0f;
                    else if (a0 == "on") barTarget = h;
                    else { P(a0, ref h); barTarget = h; }
                    break;
                }
                case "tint":
                {
                    string a0 = t.Length > 0 ? t[0].ToLowerInvariant() : "on";
                    if (a0 == "off") tintAmt = 0f;
                    else if (a0 == "on") tintAmt = lib.accentTint;
                    else { float v = tintAmt; P(a0, ref v); tintAmt = Mathf.Clamp01(v); }
                    SetAccent(accentColor);
                    break;
                }
                case "auto":
                {
                    string a0 = t.Length > 0 ? t[0].ToLowerInvariant() : "on";
                    autoCam = a0 != "off"; camLocked = false;
                    break;
                }
                default: Debug.LogWarning("[StoryInStock] Unknown stage command: @" + cmd); break;
            }
        }

        void ShotCmd(string args)
        {
            // @shot background | cast | light | camera      ("-" or empty keeps what is on screen)
            var f = args.Split('|');
            if (f.Length > 0 && Use(f[0]))
            {
                var t = Tok(f[0]); float s = 0.6f; if (t.Length > 1) P(t[1], ref s);
                SetBg(t[0], s);
            }
            if (f.Length > 1 && Use(f[1])) CastCmd(f[1].Trim());
            if (f.Length > 2 && Use(f[2])) LightCmd(f[2].Trim());
            if (f.Length > 3 && Use(f[3])) CamCmd(f[3].Trim());
        }

        // ------------------------------------------------------------------ background
        void SetBg(string name, float secs)
        {
            string n = StageLibrary.Norm(name);
            if (n == bgName && bgSets.Count > 0) return;
            bgName = n;
            var set = MakeBg(n);
            if (secs > 0.01f && bgSets.Count > 0) { set.cg.alpha = 0f; set.fadeT = 0f; set.fadeDur = secs; }
            else
            {
                foreach (var o in bgSets) Destroy(o.rt.gameObject);
                bgSets.Clear();
            }
            bgSets.Add(set);
        }

        BgSet MakeBg(string name)
        {
            var set = new BgSet();
            var rt = UIKit.Node("Bg_" + name, bgRoot); UIKit.Stretch(rt);
            set.rt = rt; set.cg = rt.gameObject.AddComponent<CanvasGroup>();
            var list = lib.Group("bg", name);
            if (list.Count == 0)
            {
                var card = UIKit.Box("Missing", rt, new Color(0.91f, 0.88f, 0.85f, 1f), false); UIKit.Stretch(card.rectTransform);
                var tx = UIKit.Label(rt, "T", "BACKGROUND: " + name.ToUpper() + "\n<size=30>add a picture named " + name + ".png to Assets/Stage/Backgrounds</size>", 46, UIKit.Smoke);
                UIKit.Stretch(tx.rectTransform);
                return set;
            }
            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];
                var node = UIKit.Node(e.layer, rt);
                node.anchorMin = node.anchorMax = node.pivot = new Vector2(0.5f, 0.5f);
                node.sizeDelta = new Vector2(W * Over, H * Over);
                node.anchoredPosition = Vector2.zero;
                var ri = node.gameObject.AddComponent<RawImage>();
                ri.texture = e.texture; ri.uvRect = Cover(e.texture, e.crop); ri.raycastTarget = false;
                set.layers.Add(node);
                set.depth.Add(list.Count > 1 ? i / (float)(list.Count - 1) : 0f);
            }
            return set;
        }

        static Rect Cover(Texture2D tex, Rect crop)
        {
            float target = W / H;
            float ra = (tex.width * crop.width) / (tex.height * crop.height);
            if (ra > target)
            {
                float nw = crop.width * target / ra;
                return new Rect(crop.x + (crop.width - nw) * 0.5f, crop.y, nw, crop.height);
            }
            float nh = crop.height * ra / target;
            return new Rect(crop.x, crop.y + (crop.height - nh) * 0.5f, crop.width, nh);
        }

        // ------------------------------------------------------------------ cast
        static float SlotX(string s)
        {
            s = (s ?? "").ToLowerInvariant();
            switch (s)
            {
                case "farleft": return -400f;
                case "left": return -285f;
                case "right": return 285f;
                case "farright": return 400f;
                case "":
                case "center": return 0f;
            }
            float f = 0f; P(s, ref f);
            return f;
        }

        Actor Find(string key)
        {
            foreach (var a in actors) if (!a.leaving && a.key == key) return a;
            return null;
        }

        void CastCmd(string args)
        {
            var toks = args.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);
            var parsed = new List<string[]>();
            foreach (var t in toks)
            {
                if (StageLibrary.Norm(t) == "none") continue;
                parsed.Add(t.Split(':'));
            }
            foreach (var a in actors)
            {
                if (a.leaving) continue;
                bool keep = false;
                foreach (var p in parsed) if (StageLibrary.Norm(p[0]) == a.key) keep = true;
                if (!keep) Leave(a);
            }
            foreach (var p in parsed) Enter(p);
        }

        void Leave(Actor a)
        {
            a.leaving = true; a.ta = 0f; a.talking = false;
            a.tx = a.x + (a.x < -1f ? -90f : (a.x > 1f ? 90f : 0f));
        }

        // p = { key, slot, extras... } extras: a number = size, "flip" = mirror, anything else = pose name
        void Enter(string[] p)
        {
            string key = StageLibrary.Norm(p[0]);
            if (key == "" || key == "none") return;
            string slot = p.Length > 1 && p[1].Length > 0 ? p[1] : "center";
            float scale = 1f; bool flip = false; string pose = null;
            for (int i = 2; i < p.Length; i++)
            {
                string e = p[i].ToLowerInvariant(); float f = 1f;
                if (e == "flip") flip = true;
                else if (P(e, ref f)) scale = f;
                else pose = e;
            }
            float x = SlotX(slot);
            Actor a = Find(key);
            if (a != null)
            {
                a.tx = x; a.ta = 1f; if (pose != null) a.pose = pose;
                if (flip) a.flip = true;
                RefreshLayers(a);
                return;
            }
            a = MakeActor(key, scale);
            a.flip = flip; if (pose != null) a.pose = pose;
            a.tx = x; a.x = x + (x < -1f ? -90f : (x > 1f ? 90f : 0f)); a.a = 0f; a.ta = 1f;
            actors.Add(a);
            RefreshLayers(a);
        }

        Actor MakeActor(string key, float scale)
        {
            var a = new Actor { key = key };
            var list = lib.Group("char", key);
            var rt = UIKit.Node("Actor_" + key, castRoot);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            a.rt = rt; a.cg = rt.gameObject.AddComponent<CanvasGroup>(); a.cg.alpha = 0f;
            float h = lib.actorHeight * scale, w = h * 0.38f;
            if (list.Count > 0)
            {
                var e0 = list[0]; var c = e0.crop;
                w = h * ((e0.texture.width * c.width) / (e0.texture.height * c.height));
            }
            rt.sizeDelta = new Vector2(w, h);
            foreach (var e in list) if (e == list[0] || e.layer.EndsWith("@default")) a.headX = e.headX;
            if (list.Count == 0)
            {
                var card = UIKit.Box("Placeholder", rt, new Color(1, 1, 1, 0.88f)); UIKit.Stretch(card.rectTransform); card.raycastTarget = false;
                var tx = UIKit.Label(rt, "T", key.ToUpper() + "\n<size=30>add Assets/Stage/Characters/" + key + ".png</size>", 50, UIKit.Coal);
                UIKit.Stretch(tx.rectTransform);
            }
            foreach (var e in list)
            {
                var node = UIKit.Node(e.layer, rt); UIKit.Stretch(node);
                var ri = node.gameObject.AddComponent<RawImage>();
                ri.texture = e.texture; ri.uvRect = e.crop; ri.raycastTarget = false;
                a.imgs.Add(ri); a.fade.Add(1f);
                ri.canvasRenderer.cullTransparentMesh = true;
                string b, v; ParseLayer(e.layer, out b, out v);
                a.bases.Add(b); a.variants.Add(v);
            }
            return a;
        }

        /// <summary>"10_face@sad" -> base "face", variant "sad".</summary>
        public static void ParseLayer(string layer, out string baseName, out string variant)
        {
            int i = 0;
            while (i < layer.Length && char.IsDigit(layer[i])) i++;
            while (i < layer.Length && (layer[i] == '_' || layer[i] == '-' || layer[i] == ' ')) i++;
            string n = layer.Substring(i).ToLowerInvariant();
            int at = n.IndexOf('@');
            if (at < 0) { baseName = n; variant = ""; }
            else { baseName = n.Substring(0, at); variant = n.Substring(at + 1); }
        }

        bool HasVariant(Actor a, string b, string v)
        {
            for (int i = 0; i < a.bases.Count; i++) if (a.bases[i] == b && a.variants[i] == v) return true;
            return false;
        }

        string Choose(Actor a, string b)
        {
            string want = a.pose;
            if (b == "mouth" && a.talking && HasVariant(a, b, "open") && HasVariant(a, b, "closed"))
                want = a.mouthOpen ? "open" : "closed";
            // a pose with a second picture "pose_open" moves its mouth while talking (call / call_open)
            if (a.talking && a.mouthOpen && HasVariant(a, b, want + "_open")) return want + "_open";
            if (want.Length > 0 && HasVariant(a, b, want)) return want;
            if (HasVariant(a, b, "default")) return "default";
            for (int i = 0; i < a.bases.Count; i++) if (a.bases[i] == b && a.variants[i].Length > 0) return a.variants[i];
            return "";
        }

        void RefreshLayers(Actor a)
        {
            // characters drawn as whole pictures (one per pose): the old pose melts into the new one
            bool whole = a.imgs.Count > 1 && a.bases.TrueForAll(x => x == a.bases[0]);
            bool newPose = whole && a.shown != a.pose;
            if (newPose && a.a > 0.5f) a.pop = 1f;
            for (int i = 0; i < a.imgs.Count; i++)
            {
                bool on = a.variants[i].Length == 0 || a.variants[i] == Choose(a, a.bases[i]);
                if (on) { a.fade[i] = 1f; a.imgs[i].enabled = true; }
                else if (newPose && a.imgs[i].enabled && a.a > 0.5f) { a.fade[i] = 0.999f; a.imgs[i].transform.SetAsLastSibling(); }
                else if (a.fade[i] >= 1f || a.fade[i] <= 0f) { a.imgs[i].enabled = false; a.fade[i] = 0f; }
            }
            a.shown = a.pose;
        }

        /// <summary>The picture of a character as they look right now (for the choice screen).</summary>
        public bool Picture(string key, out Texture tex, out Rect uv)
        {
            tex = null; uv = new Rect(0, 0, 1, 1);
            var a = Find(key);
            if (a != null)
                for (int i = 0; i < a.imgs.Count; i++)
                    if (a.imgs[i].enabled && a.fade[i] >= 1f) { tex = a.imgs[i].texture; uv = a.imgs[i].uvRect; return true; }
            return false;
        }

        // ------------------------------------------------------------------ light
        static float[] LightData(string n)
        {
            switch (n)
            {
                case "day":
                case "off": return new[] { 1f, 1f, 1f, 0f, 0.10f };
                case "rainy": return new[] { 0.22f, 0.30f, 0.45f, 0.38f, 0.38f };
                case "dusk": return new[] { 1f, 0.55f, 0.30f, 0.28f, 0.30f };
                case "night": return new[] { 0.06f, 0.09f, 0.22f, 0.62f, 0.50f };
                case "warm": return new[] { 1f, 0.76f, 0.48f, 0.22f, 0.20f };
                case "cold": return new[] { 0.55f, 0.75f, 1f, 0.22f, 0.20f };
                case "sad": return new[] { 0.35f, 0.42f, 0.58f, 0.34f, 0.35f };
                case "memory": return new[] { 0.85f, 0.65f, 0.35f, 0.32f, 0.40f };
                case "tense": return new[] { 0.45f, 0.06f, 0.06f, 0.30f, 0.55f };
                case "dark": return new[] { 0f, 0f, 0f, 0.55f, 0.45f };
                case "spot": return new[] { 0f, 0f, 0f, 0.35f, 0.75f };
                default: return null;
            }
        }

        void LightCmd(string args)
        {
            // @light rainy [seconds]      @light #335577 0.4 [seconds]      @light flash [seconds]
            var t = Tok(args);
            if (t.Length == 0) return;
            string n = t[0].ToLowerInvariant();
            float secs = 1.2f;
            if (n == "flash")
            {
                float s = 0.35f; if (t.Length > 1) P(t[1], ref s);
                flashA = 0.9f; flashRate = 0.9f / Mathf.Max(0.05f, s);
                return;
            }
            float[] d;
            if (n.StartsWith("#"))
            {
                Color c;
                if (!ColorUtility.TryParseHtmlString(n, out c)) { Debug.LogWarning("[StoryInStock] Bad light colour: " + n); return; }
                float al = 0.35f;
                if (t.Length > 1) P(t[1], ref al);
                if (t.Length > 2) P(t[2], ref secs);
                d = new[] { c.r, c.g, c.b, al, 0.30f };
            }
            else
            {
                d = LightData(n);
                if (d == null) { Debug.LogWarning("[StoryInStock] Unknown light: " + n + ". Try: " + string.Join(", ", LightNames)); return; }
                if (t.Length > 1) P(t[1], ref secs);
            }
            LightTo(new Color(d[0], d[1], d[2], d[3]), d[4], secs);
        }

        void LightTo(Color c, float vig, float secs)
        {
            if (secs <= 0.01f) { lc = c; vigA = vig; ltOn = false; return; }
            lc0 = lc; lc1 = c; v0 = vigA; v1 = vig; ltT = 0f; ltDur = secs; ltOn = true;
        }

        // ------------------------------------------------------------------ camera
        float FocusX(string key)
        {
            Actor a = key.Length > 0 ? Find(StageLibrary.Norm(key)) : null;
            if (a == null && lastSpeaker != null) a = Find(lastSpeaker);
            if (a == null) foreach (var x in actors) if (!x.leaving) { a = x; break; }
            return a == null ? 0f : Mathf.Clamp(a.tx / (W * 0.5f), -1f, 1f);
        }

        void CamTo(float z, float x, float y, float secs)
        {
            if (secs <= 0.01f) { zoom = z; fx = x; fy = y; ctOn = false; return; }
            ctZ0 = zoom; ctX0 = fx; ctY0 = fy; ctZ1 = z; ctX1 = x; ctY1 = y;
            ctT = 0f; ctDur = secs; ctOn = true;
        }

        /// <summary>
        /// Frames a person by their body and stays there. No seconds = a cut. 'part' = which part of the body (0 = top of the
        /// head, 1 = feet) sits at 'at' (0 = top of the screen, 1 = bottom), so faces stay clear of the buttons and subtitles.
        /// </summary>
        void Frame(string key, float z, float part, float at, float secs)
        {
            Actor a = key.Length > 0 ? Find(StageLibrary.Norm(key)) : null;
            if (a == null && lastSpeaker != null) a = Find(lastSpeaker);
            if (a == null) foreach (var x in actors) if (!x.leaving) { a = x; break; }
            if (a == null) { CamTo(1f, 0f, 0f, 0f); return; }
            float px = a.tx + (a.headX - 0.5f) * a.rt.sizeDelta.x * (a.flip ? -1f : 1f);
            float py = lib.footY + a.rt.sizeDelta.y * (1f - part) - H * 0.5f;
            float room = Mathf.Max(0.01f, z - 1f) * 0.5f;
            float nx = Mathf.Clamp(px * z / (room * W), -1f, 1f), ny = Mathf.Clamp((py * z - H * (0.5f - at)) / (room * H), -1f, 1f);
            CamTo(z, nx, ny, Mathf.Max(0f, secs));
            if (secs <= 0.01f) SnapActors();
        }

        /// <summary>On a cut everyone is already in place: no sliding in, no half-melted pose.</summary>
        void SnapActors()
        {
            foreach (var a in actors)
            {
                a.x = a.tx; a.a = a.ta; a.pop = 0f; a.dim = a.tdim;
                for (int i = 0; i < a.imgs.Count; i++) if (a.fade[i] < 1f) { a.fade[i] = 0f; a.imgs[i].enabled = false; }
            }
        }

        void CamCmd(string args)
        {
            // @cam close [actor] [seconds]
            var t = Tok(args);
            if (t.Length == 0) return;
            string preset = t[0].ToLowerInvariant();
            float secs = -1f; string focus = ""; bool off = false;
            for (int i = 1; i < t.Length; i++)
            {
                float f = 0f;
                string w = t[i].ToLowerInvariant();
                if (P(w, ref f)) secs = f;
                else if (w == "off") off = true;
                else if (w != "wait") focus = w;
            }
            float fxv = FocusX(focus);
            switch (preset)
            {
                case "auto": camLocked = false; autoCam = !off; return;
                case "handheld": hand = off ? 0f : 5f; return;
                case "shake":
                    shakeAmp = 26f; shakeDecay = 26f / Mathf.Max(0.1f, secs < 0 ? 0.6f : secs);
                    return;
            }
            camLocked = true;
            switch (preset)
            {
                case "wide":
                case "reset": CamTo(1f, 0f, 0f, secs < 0 ? 1.2f : secs); if (secs == 0f) SnapActors(); break;
                // held framings (a cut unless you give seconds): see Frame
                case "knees": Frame(focus, 1.45f, 0f, 0.14f, secs); break;
                case "torso": Frame(focus, 1.95f, 0f, 0.13f, secs); break;
                case "chest": Frame(focus, 2.5f, 0f, 0.14f, secs); break;
                case "face": Frame(focus, 3.1f, 0.065f, 0.31f, secs); break;
                case "eyes": Frame(focus, 4f, 0.065f, 0.36f, secs); break;
                case "hands": Frame(focus, 2.7f, 0.36f, 0.42f, secs); break;
                case "medium": CamTo(1.15f, fxv, 0.2f, secs < 0 ? 1.2f : secs); break;
                case "close": CamTo(1.4f, fxv, 0.55f, secs < 0 ? 1.2f : secs); break;
                case "pushin": CamTo(Mathf.Min(zoom + 0.2f, 1.6f), focus.Length > 0 ? fxv : fx, Mathf.Max(fy, 0.25f), secs < 0 ? 6f : secs); break;
                case "pullout": CamTo(Mathf.Max(1f, zoom - 0.2f), fx * 0.5f, fy * 0.5f, secs < 0 ? 6f : secs); break;
                case "panleft": CamTo(Mathf.Max(zoom, 1.2f), -1f, fy, secs < 0 ? 6f : secs); break;
                case "panright": CamTo(Mathf.Max(zoom, 1.2f), 1f, fy, secs < 0 ? 6f : secs); break;
                case "panup": CamTo(Mathf.Max(zoom, 1.2f), fx, 1f, secs < 0 ? 6f : secs); break;
                case "pandown": CamTo(Mathf.Max(zoom, 1.2f), fx, -1f, secs < 0 ? 6f : secs); break;
                default:
                    Debug.LogWarning("[StoryInStock] Unknown camera move: " + preset + ". Try: " + string.Join(", ", CamNames));
                    break;
            }
        }

        static float Noise(float x, float y) { return (Mathf.PerlinNoise(x, y) - 0.5f) * 2f; }

        void ApplyCamera(float dt)
        {
            float maxX = (zoom - 1f) * W * 0.5f, maxY = (zoom - 1f) * H * 0.5f;
            var p = new Vector2(-fx * maxX, -fy * maxY);
            float rot = 0f;
            if (shakeAmp > 0.01f)
            {
                p += new Vector2(Noise(time * 35f, 1f), Noise(time * 35f, 7f)) * shakeAmp;
                shakeAmp = Mathf.MoveTowards(shakeAmp, 0f, shakeDecay * dt);
            }
            if (hand > 0.01f)
            {
                p += new Vector2(Noise(time * 0.7f, 3f), Noise(time * 0.6f, 9f)) * hand;
                rot = Noise(time * 0.5f, 5f) * hand * 0.05f;
            }
            world.anchoredPosition = p;
            world.localScale = new Vector3(zoom, zoom, 1f);
            world.localRotation = Quaternion.Euler(0f, 0f, rot);
            foreach (var s in bgSets)
                for (int i = 0; i < s.layers.Count; i++)
                    s.layers[i].anchoredPosition = new Vector2(-fx * s.depth[i] * 40f, -fy * s.depth[i] * 20f);
        }

        // ------------------------------------------------------------------ fx
        void SetFx(string mode)
        {
            mode = (mode ?? "off").Trim();
            if (mode == fxMode) return;
            foreach (var p in parts) Destroy(p.rt.gameObject);
            parts.Clear();
            fxMode = mode;
            if (mode != "rain" && mode != "dust") { fxMode = "off"; return; }
            int n = mode == "rain" ? 46 : 26;
            for (int i = 0; i < n; i++)
            {
                bool rain = mode == "rain";
                var im = UIKit.Box("p", fxRoot, rain ? new Color(1f, 1f, 1f, 0.30f) : new Color(1f, 0.96f, 0.85f, 0.45f), false);
                im.raycastTarget = false;
                var rt = im.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0.5f, 0.5f);
                var pa = new Particle
                {
                    rt = rt, x = UnityEngine.Random.Range(0f, W), y = UnityEngine.Random.Range(0f, H),
                    phase = UnityEngine.Random.Range(0f, 6.28f)
                };
                if (rain)
                {
                    pa.speed = UnityEngine.Random.Range(1500f, 2200f); pa.drift = pa.speed * 0.176f;
                    rt.sizeDelta = new Vector2(3f, UnityEngine.Random.Range(70f, 120f));
                    rt.localRotation = Quaternion.Euler(0, 0, 10f);
                }
                else
                {
                    pa.speed = -UnityEngine.Random.Range(14f, 40f); pa.drift = 0f;
                    float s = UnityEngine.Random.Range(5f, 11f);
                    rt.sizeDelta = new Vector2(s, s);
                }
                parts.Add(pa);
            }
        }

        void UpdateFx(float dt)
        {
            if (fxMode == "off") return;
            bool rain = fxMode == "rain";
            foreach (var p in parts)
            {
                p.y += p.speed * dt;
                p.x += rain ? p.drift * dt : Mathf.Sin(time * 0.8f + p.phase) * 18f * dt;
                if (rain)
                {
                    if (p.y > H + 130f) { p.y = -130f; p.x = UnityEngine.Random.Range(-100f, W); }
                    if (p.x > W + 100f) p.x -= W + 200f;
                }
                else
                {
                    if (p.y < -20f) { p.y = H + 20f; p.x = UnityEngine.Random.Range(0f, W); }
                }
                p.rt.anchoredPosition = new Vector2(p.x, -p.y);
            }
        }

        // ------------------------------------------------------------------ per frame
        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            time += dt;

            if (ctOn)
            {
                ctT += dt / ctDur;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(ctT));
                zoom = Mathf.Lerp(ctZ0, ctZ1, k); fx = Mathf.Lerp(ctX0, ctX1, k); fy = Mathf.Lerp(ctY0, ctY1, k);
                if (ctT >= 1f) ctOn = false;
            }
            ApplyCamera(dt);
            UpdateCover(dt);

            if (ltOn)
            {
                ltT += dt / ltDur;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(ltT));
                lc = Color.Lerp(lc0, lc1, k); vigA = Mathf.Lerp(v0, v1, k);
                if (ltT >= 1f) ltOn = false;
            }
            lightImg.color = lc;
            vigImg.color = new Color(0f, 0f, 0f, vigA);
            if (flashA > 0f) flashA = Mathf.Max(0f, flashA - dt * flashRate);
            flashImg.color = new Color(1f, 1f, 1f, flashA);

            barH = Mathf.MoveTowards(barH, barTarget, dt * 260f);
            barTop.rectTransform.sizeDelta = new Vector2(0f, barH);
            barBot.rectTransform.sizeDelta = new Vector2(0f, barH);

            for (int i = bgSets.Count - 1; i >= 0; i--)
            {
                var s = bgSets[i];
                if (s.fadeDur <= 0f) continue;
                s.fadeT += dt;
                s.cg.alpha = Mathf.Clamp01(s.fadeT / s.fadeDur);
                if (s.fadeT >= s.fadeDur)
                {
                    s.fadeDur = 0f; s.cg.alpha = 1f;
                    for (int j = i - 1; j >= 0; j--) { Destroy(bgSets[j].rt.gameObject); bgSets.RemoveAt(j); }
                    break;
                }
            }

            for (int i = actors.Count - 1; i >= 0; i--)
            {
                var a = actors[i];
                a.x = Mathf.Lerp(a.x, a.tx, 1f - Mathf.Exp(-7f * dt));
                a.a = Mathf.MoveTowards(a.a, a.ta, dt * 2.2f);
                a.dim = Mathf.Lerp(a.dim, a.tdim, 1f - Mathf.Exp(-8f * dt));
                if (a.leaving && a.a <= 0.001f) { Destroy(a.rt.gameObject); actors.RemoveAt(i); continue; }
                if (a.talking)
                {
                    a.mouthT += dt;
                    if (a.mouthT > 0.14f) { a.mouthT = 0f; a.mouthOpen = !a.mouthOpen; RefreshLayers(a); }
                }
                // alive on stage: breathing, a slow sway from the feet, weight shifting, and a small lean in while talking
                float bob = a.talking ? Mathf.Abs(Mathf.Sin(time * 9f)) * 7f : 0f;
                float breathe = 1f + Mathf.Sin(time * 1.7f + i) * 0.008f;
                float sway = Mathf.Sin(time * 0.7f + i * 1.9f) * 0.9f + Mathf.Sin(time * 1.8f + i) * 0.25f;
                float shift = Mathf.Sin(time * 0.45f + i * 2.3f) * 6f;
                float calm = 1f / (zoom * zoom); // close up, the same sway would swing the face around: hold still like an actor
                bob *= calm; sway *= calm; shift *= calm;
                float lean = a.talking ? 1f + 0.012f * calm : 1f;
                a.rt.anchoredPosition = new Vector2(a.x + shift, lib.footY + bob - (1f - a.a) * 30f);
                a.rt.localEulerAngles = new Vector3(0f, 0f, sway + (a.talking ? Mathf.Sin(time * 3.1f) * 0.6f * calm : 0f));
                a.pop = Mathf.MoveTowards(a.pop, 0f, dt * 2.5f);
                lean += Mathf.Sin(a.pop * Mathf.PI) * 0.018f;
                a.rt.localScale = new Vector3((a.flip ? -1f : 1f) * lean, breathe * lean, 1f);
                a.cg.alpha = a.a;
                var col = new Color(a.dim, a.dim, a.dim, 1f);
                for (int k = 0; k < a.imgs.Count; k++)
                {
                    if (a.fade[k] < 1f && a.fade[k] > 0f)
                    {
                        a.fade[k] = Mathf.Max(0f, a.fade[k] - dt * 3.5f);
                        if (a.fade[k] <= 0f) a.imgs[k].enabled = false;
                    }
                    col.a = a.fade[k]; a.imgs[k].color = col;
                }
            }

            UpdateFx(dt);
        }
    }
}

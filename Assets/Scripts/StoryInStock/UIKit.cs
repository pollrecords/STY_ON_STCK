using UnityEngine;
using UnityEngine.UI;

namespace StoryInStock
{
    /// <summary>
    /// Every Text made by UIKit follows the "A+" text-size button (remove this component to keep one fixed).
    /// A text grows to the size A+ asks for, but never past its own box: if it would not fit, it shrinks just enough
    /// to fit (it never spills over other things). Lines in the scrolling story log simply grow, their rows get taller.
    /// </summary>
    public class ScaledText : MonoBehaviour
    {
        public Text text;
        public int baseSize;
        int baseMin, baseMax; bool baseBest, inLayout, recorded;

        // best-fit sizes are set by the caller after the label is made, so they are read here, one frame later
        void Start() { Apply(); }

        public void Apply()
        {
            if (text == null) return;
            if (!recorded)
            {
                baseBest = text.resizeTextForBestFit; baseMin = text.resizeTextMinSize; baseMax = text.resizeTextMaxSize;
                inLayout = GetComponentInParent<LayoutGroup>() != null;
                recorded = true;
            }
            float k = UIKit.TextScale;
            int size = Mathf.RoundToInt((baseBest ? baseMax : baseSize) * k);
            text.fontSize = size;
            if (inLayout) return;
            int floor = baseBest ? baseMin : Mathf.Max(18, Mathf.RoundToInt(baseSize * 0.6f));
            text.resizeTextForBestFit = true;
            text.resizeTextMaxSize = size;
            text.resizeTextMinSize = Mathf.Min(size, floor);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
        }
    }

    /// <summary>Small helpers that build uGUI by code, laid out on a 1080 x 1920 portrait stage.</summary>
    public static class UIKit
    {
        public static Font BodyFont;
        public static float TextScale = 1f;

        public static Color Hex(string h)
        {
            Color c;
            if (!ColorUtility.TryParseHtmlString("#" + h, out c)) c = Color.magenta;
            return c;
        }

        // Palette taken from the supplied UI frames
        public static readonly Color Salmon = Hex("F2917E");
        public static readonly Color Sky = Hex("7EB0F5");
        public static readonly Color Sun = Hex("FCCC84");
        public static readonly Color Paper = Hex("EFE8E0");
        public static readonly Color Plum = Hex("8B6BDB");
        public static readonly Color Leaf = Hex("2FB232");
        public static readonly Color Coal = Hex("363636");
        public static readonly Color Smoke = Hex("9A8896");
        public static readonly Color Alarm = Hex("E5533D");
        public static readonly Color Ink = Hex("101010");
        public static readonly Color Cream = Hex("FFF6E8");
        public static readonly Color Orange = Hex("F28A5B");
        public static readonly Color Blue = Hex("5C9AF0");
        /// <summary>See-through white for buttons that sit over the picture (A+, VO, speed, pause, arrows).</summary>
        public static readonly Color Glass = new Color(1f, 1f, 1f, 0.6f);
        /// <summary>The top buttons (A+, sound, speed, pause): only a faint glass behind the icon, so the picture stays clear.</summary>
        public static readonly Color HudGlass = new Color(1f, 1f, 1f, 0.16f);
        public static readonly Color GlassSmoke = new Color(0.6f, 0.53f, 0.59f, 0.6f);

        // ---------- generated sprites ----------
        static Sprite round, circle, tri, grad;

        public static Sprite Round()
        {
            if (round != null) return round;
            const int n = 64; const float r = 26f;
            var tex = NewTex(n, n);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = Mathf.Max(Mathf.Abs(x + 0.5f - n / 2f) - (n / 2f - r), 0f);
                    float dy = Mathf.Max(Mathf.Abs(y + 0.5f - n / 2f) - (n / 2f - r), 0f);
                    float a = Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px); tex.Apply();
            round = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
            return round;
        }

        public static Sprite Circle()
        {
            if (circle != null) return circle;
            const int n = 128;
            var tex = NewTex(n, n);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(n / 2f, n / 2f));
                    float a = Mathf.Clamp01(n / 2f - d + 0.5f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px); tex.Apply();
            circle = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(.5f, .5f), 100f);
            return circle;
        }

        /// <summary>Triangle pointing right.</summary>
        public static Sprite Tri()
        {
            if (tri != null) return tri;
            const int n = 64;
            var tex = NewTex(n, n);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float lim = n * (1f - Mathf.Abs(y + .5f - n / 2f) / (n / 2f));
                    byte a = (x + .5f) <= lim ? (byte)255 : (byte)0;
                    px[y * n + x] = new Color32(255, 255, 255, a);
                }
            tex.SetPixels32(px); tex.Apply();
            tri = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(.5f, .5f), 100f);
            return tri;
        }

        /// <summary>White that goes from clear (top) to solid (bottom).</summary>
        public static Sprite Grad()
        {
            if (grad != null) return grad;
            var tex = NewTex(1, 64);
            var px = new Color32[64];
            for (int y = 0; y < 64; y++) px[y] = new Color32(255, 255, 255, (byte)(y / 63f * 255f));
            tex.SetPixels32(px); tex.Apply();
            grad = Sprite.Create(tex, new Rect(0, 0, 1, 64), new Vector2(.5f, .5f), 100f);
            return grad;
        }

        static Texture2D NewTex(int w, int h)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
        }

        // ---------- layout ----------
        public static RectTransform Node(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            return rt;
        }

        /// <summary>Absolute placement from the stage's top-left corner, in 1080 x 1920 units.</summary>
        public static RectTransform Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        public static Image Box(string name, Transform parent, Color c, bool rounded = true)
        {
            var rt = Node(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = c;
            if (rounded) { img.sprite = Round(); img.type = Image.Type.Sliced; }
            return img;
        }

        public static Image Dot(string name, Transform parent, Color c)
        {
            var rt = Node(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = Circle(); img.color = c;
            return img;
        }

        static Font ResolveFont()
        {
            if (BodyFont != null) return BodyFont;
            Font f = null;
            try { f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
            if (f == null) f = Font.CreateDynamicFontFromOSFont("Arial", 16);
            BodyFont = f;
            return f;
        }

        public static Text Label(Transform parent, string name, string s, int size, Color col,
            FontStyle style = FontStyle.Bold, TextAnchor anchor = TextAnchor.MiddleCenter, bool scalable = false)
        {
            var rt = Node(name, parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = ResolveFont();
            t.text = s; t.fontSize = size; t.color = col; t.fontStyle = style; t.alignment = anchor;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            // every text grows with the A+ button ('scalable' is kept for older calls; all text scales now)
            var sc = rt.gameObject.AddComponent<ScaledText>();
            sc.text = t; sc.baseSize = size;
            t.fontSize = Mathf.RoundToInt(size * TextScale);
            return t;
        }

        public static Button Btn(Transform parent, string name, string label, Color bg, Color fg, int size)
        {
            var img = Box(name, parent, bg);
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var cb = b.colors;
            cb.highlightedColor = Color.white;
            cb.selectedColor = Color.white;
            cb.pressedColor = new Color(0.78f, 0.78f, 0.78f, 1f);
            b.colors = cb;
            if (!string.IsNullOrEmpty(label))
            {
                var t = Label(img.transform, "Label", label, size, fg);
                Stretch(t.rectTransform);
            }
            return b;
        }

        public static Text LabelOf(Button b) { return b.transform.Find("Label").GetComponent<Text>(); }

        public static void ApplyScale(Transform root)
        {
            foreach (var s in root.GetComponentsInChildren<ScaledText>(true)) s.Apply();
        }
    }
}

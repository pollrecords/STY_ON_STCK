using UnityEngine;

namespace StoryInStock
{
    /// <summary>
    /// Turns a photo into the look of the game's art: thin brown pencil lines, light hatching in the
    /// shadows, white paper that fades softly at the edges. Everything runs on the phone, no internet needed.
    /// </summary>
    public static class SketchStyle
    {
        public static Color32 Ink = new Color32(0x6B, 0x4C, 0x47, 255); // the brown of the supplied line art
        public static Color32 Paper = new Color32(255, 255, 255, 255);

        /// <summary>Reads any texture (even a non-readable one, or a live camera) at a reduced size.</summary>
        public static Color32[] Read(Texture src, int maxSide, out int w, out int h)
        {
            float k = Mathf.Min(1f, maxSide / (float)Mathf.Max(src.width, src.height));
            w = Mathf.Max(2, Mathf.RoundToInt(src.width * k));
            h = Mathf.Max(2, Mathf.RoundToInt(src.height * k));
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            var prev = RenderTexture.active;
            Graphics.Blit(src, rt);
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply(false);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            var px = tex.GetPixels32();
            Object.Destroy(tex);
            return px;
        }

        /// <summary>Flips vertically if asked, then rotates clockwise by 0, 90, 180 or 270 degrees (what a phone camera reports).</summary>
        public static Color32[] Orient(Color32[] src, ref int w, ref int h, int angle, bool vmirror)
        {
            Color32[] a = src;
            if (vmirror)
            {
                a = new Color32[src.Length];
                for (int y = 0; y < h; y++) System.Array.Copy(src, y * w, a, (h - 1 - y) * w, w);
            }
            angle = ((angle % 360) + 360) % 360;
            if (angle == 0) return a;
            var d = new Color32[a.Length];
            int ow = w, oh = h;
            for (int y = 0; y < oh; y++)
                for (int x = 0; x < ow; x++)
                {
                    Color32 c = a[y * ow + x];
                    if (angle == 90) d[(ow - 1 - x) * oh + y] = c;
                    else if (angle == 180) d[(oh - 1 - y) * ow + (ow - 1 - x)] = c;
                    else d[x * oh + (oh - 1 - y)] = c;
                }
            if (angle != 180) { w = oh; h = ow; }
            return d;
        }

        public static Texture2D Render(Color32[] px, int w, int h, float lineGain = 1f, float hatchAmount = 1f, float wash = 0.10f)
        {
            int n = w * h;
            var luma = new float[n];
            float r = 0, g = 0, b = 0;
            for (int i = 0; i < n; i++)
            {
                Color32 c = px[i];
                luma[i] = (0.299f * c.r + 0.587f * c.g + 0.114f * c.b) / 255f;
                r += c.r; g += c.g; b += c.b;
            }
            Color tint = new Color(r / n / 255f, g / n / 255f, b / n / 255f);

            var small = Blur(luma, w, h, 1, 2);
            var large = Blur(luma, w, h, Mathf.Max(3, Mathf.Max(w, h) / 120), 2);

            float per = Mathf.Max(6f, Mathf.Max(w, h) / 75f);
            float thick = per * 0.2f;
            var paper = Color.Lerp(Color.white, tint, wash);
            Color ink = Ink;
            var outPx = new Color32[n];

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    float line = 0f;
                    if (x > 0 && y > 0 && x < w - 1 && y < h - 1)
                    {
                        float gx = (small[i - w + 1] + 2f * small[i + 1] + small[i + w + 1]) - (small[i - w - 1] + 2f * small[i - 1] + small[i + w - 1]);
                        float gy = (small[i + w - 1] + 2f * small[i + w] + small[i + w + 1]) - (small[i - w - 1] + 2f * small[i - w] + small[i - w + 1]);
                        float mag = Mathf.Sqrt(gx * gx + gy * gy) * lineGain;
                        line = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.18f, 0.7f, mag));
                    }
                    float dog = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.10f, 0.40f, (large[i] - small[i]) * 8f)) * 0.85f;

                    float shade = 1f - small[i];
                    float wob = Mathf.PerlinNoise(x * 0.05f, y * 0.05f) * 5f;
                    float hatch = 0f;
                    if (shade > 0.52f && Mathf.Repeat(x + y + wob, per) < thick) hatch = 0.55f * hatchAmount;
                    if (shade > 0.72f && Mathf.Repeat(x - y + wob + 4000f, per) < thick) hatch = 0.6f * hatchAmount;

                    float inkA = Mathf.Clamp01(Mathf.Max(Mathf.Max(line, dog), hatch));

                    float u = (x + 0.5f) / w * 2f - 1f, v = (y + 0.5f) / h * 2f - 1f;
                    float k = Mathf.Pow(Mathf.Pow(Mathf.Abs(u), 4f) + Mathf.Pow(Mathf.Abs(v), 4f), 0.25f);
                    float pa = 1f - Mathf.SmoothStep(0.86f, 1f, k);

                    Color col = Color.Lerp(paper, ink, inkA);
                    outPx[i] = new Color32((byte)(col.r * 255f), (byte)(col.g * 255f), (byte)(col.b * 255f), (byte)(pa * 255f));
                }
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels32(outPx);
            tex.Apply(false);
            return tex;
        }

        // ---------- box blur (run twice, it looks like a gaussian) ----------
        static float[] Blur(float[] src, int w, int h, int r, int passes)
        {
            var a = (float[])src.Clone();
            var b = new float[src.Length];
            for (int p = 0; p < passes; p++) { BoxH(a, b, w, h, r); BoxV(b, a, w, h, r); }
            return a;
        }

        static void BoxH(float[] s, float[] d, int w, int h, int r)
        {
            float inv = 1f / (2 * r + 1);
            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                float acc = 0f;
                for (int x = -r; x <= r; x++) acc += s[row + Mathf.Clamp(x, 0, w - 1)];
                for (int x = 0; x < w; x++)
                {
                    d[row + x] = acc * inv;
                    acc += s[row + Mathf.Min(w - 1, x + r + 1)] - s[row + Mathf.Max(0, x - r)];
                }
            }
        }

        static void BoxV(float[] s, float[] d, int w, int h, int r)
        {
            float inv = 1f / (2 * r + 1);
            for (int x = 0; x < w; x++)
            {
                float acc = 0f;
                for (int y = -r; y <= r; y++) acc += s[Mathf.Clamp(y, 0, h - 1) * w + x];
                for (int y = 0; y < h; y++)
                {
                    d[y * w + x] = acc * inv;
                    acc += s[Mathf.Min(h - 1, y + r + 1) * w + x] - s[Mathf.Max(0, y - r) * w + x];
                }
            }
        }
    }
}

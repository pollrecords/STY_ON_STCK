using System.Collections.Generic;
using UnityEngine;

namespace StoryInStock
{
    /// <summary>
    /// Faster voices that keep their pitch. Unity's AudioSource.pitch speeds a clip up by raising its pitch
    /// (chipmunk voices), so for 1.5x and 2x we make a shorter copy of the clip with WSOLA (overlap-add of short,
    /// well-matched pieces) and play that at normal pitch. Copies are kept, so each clip is stretched once per speed.
    /// The clip must be imported as "Decompress On Load" for its samples to be readable.
    /// </summary>
    public static class TimeStretch
    {
        static readonly Dictionary<AudioClip, Dictionary<int, AudioClip>> cache = new Dictionary<AudioClip, Dictionary<int, AudioClip>>();

        /// <summary>The clip played <paramref name="speed"/> times faster at the same pitch; the clip itself at 1x;
        /// null when the clip's samples can't be read.</summary>
        public static AudioClip Get(AudioClip src, float speed)
        {
            if (src == null || Mathf.Abs(speed - 1f) < 0.01f) return src;
            int key = Mathf.RoundToInt(speed * 100f);
            Dictionary<int, AudioClip> bySpeed;
            if (!cache.TryGetValue(src, out bySpeed)) cache[src] = bySpeed = new Dictionary<int, AudioClip>();
            AudioClip done;
            if (bySpeed.TryGetValue(key, out done) && done != null) return done;
            if (src.loadState != AudioDataLoadState.Loaded) src.LoadAudioData();
            int ch = Mathf.Max(1, src.channels), len = src.samples, f = src.frequency;
            var data = new float[len * ch];
            if (len < 64 || !src.GetData(data, 0)) return null;
            var outData = Stretch(data, ch, f, speed, out int frames);
            if (frames <= 0) return null;
            var clip = AudioClip.Create(src.name + "@" + speed.ToString("0.##") + "x", frames, ch, f, false);
            clip.SetData(outData, 0);
            bySpeed[key] = clip;
            return clip;
        }

        static float[] Stretch(float[] data, int ch, int freq, float speed, out int frames)
        {
            int len = data.Length / ch;
            // the shape of the sound, for matching pieces (mono)
            float[] mono = data;
            if (ch > 1)
            {
                mono = new float[len];
                for (int i = 0; i < len; i++) { float s = 0f; for (int c = 0; c < ch; c++) s += data[i * ch + c]; mono[i] = s / ch; }
            }
            int n = Mathf.Max(64, Mathf.RoundToInt(freq * 0.032f)) & ~1;   // a piece: about 32 ms
            int hop = n / 2;                                                // pieces overlap by half
            int search = Mathf.Max(8, Mathf.RoundToInt(freq * 0.010f));     // look up to 10 ms either way for the best match
            var win = new float[n];
            for (int i = 0; i < n; i++) win[i] = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * i / n);   // these add up to 1 at half overlap

            int outLen = Mathf.CeilToInt(len / speed) + n;
            var outData = new float[outLen * ch];
            int prev = 0, written = 0;
            for (int k = 0; ; k++)
            {
                int o = k * hop;
                if (o + n > outLen) break;
                int nominal = Mathf.RoundToInt(k * hop * speed);
                if (nominal + n > len) break;
                int best = nominal;
                int nat = prev + hop;   // where the last piece would carry on by itself
                if (k > 0 && nat + n <= len)
                {
                    int lo = Mathf.Max(0, nominal - search), hi = Mathf.Min(len - n, nominal + search);
                    float bestC = float.NegativeInfinity;
                    // coarse first (every 2nd offset, every 4th sample), then the two neighbours: the same match for a quarter
                    // of the work, so a line starts without a stutter on a phone
                    for (int s = lo; s <= hi; s += 2)
                    {
                        float c = 0f;
                        for (int i = 0; i < n; i += 4) c += mono[s + i] * mono[nat + i];
                        if (c > bestC) { bestC = c; best = s; }
                    }
                    int coarse = best;
                    for (int s = Mathf.Max(lo, coarse - 1); s <= Mathf.Min(hi, coarse + 1); s += 2)
                    {
                        float c = 0f;
                        for (int i = 0; i < n; i += 4) c += mono[s + i] * mono[nat + i];
                        if (c > bestC) { bestC = c; best = s; }
                    }
                }
                for (int i = 0; i < n; i++)
                {
                    float w = win[i];
                    int a = (best + i) * ch, b = (o + i) * ch;
                    for (int c = 0; c < ch; c++) outData[b + c] += data[a + c] * w;
                }
                // the very first piece starts at full volume (nothing overlaps its first half)
                if (k == 0) for (int i = 0; i < hop; i++) for (int c = 0; c < ch; c++) outData[i * ch + c] = data[i * ch + c];
                prev = best;
                written = o + n;
            }
            // the tail after the last piece fades out with its window; that's the clip's quiet end
            frames = written;
            if (frames < outLen) System.Array.Resize(ref outData, frames * ch);
            return outData;
        }
    }
}

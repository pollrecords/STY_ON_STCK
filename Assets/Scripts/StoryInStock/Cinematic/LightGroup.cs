using System.Collections.Generic;
using UnityEngine;

namespace StoryInStock
{
    /// <summary>
    /// A bank of lights that only touches the layers you pick (background, characters, foreground).
    /// Every light placed under this object joins the group. Dimmer and Tint work on all of them at once,
    /// which is what the Timeline animates for fades, flashes and mood changes.
    /// Adjust a single light as usual in its own Light component: the group keeps your value as its base.
    /// </summary>
    [ExecuteAlways]
    public class LightGroup : MonoBehaviour
    {
        [Tooltip("Which layers these lights shine on.")]
        public StageLayerMask lights = StageLayerMask.All;
        [Tooltip("0 = off, 1 = as set on each light, 2 = double.")]
        [Range(0f, 3f)] public float dimmer = 1f;
        [Tooltip("Multiplies every light's colour.")]
        public Color tint = Color.white;
        [Tooltip("Random flicker (neon, fire, a dying bulb). 0 = steady.")]
        [Range(0f, 1f)] public float flicker;
        [Tooltip("Slow, gentle rise and fall of the light (clouds passing the sun, a warm bulb). 0 = steady. Only while playing.")]
        [Range(0f, 0.5f)] public float breathe;
        [Tooltip("How slowly it breathes: seconds for one rise and fall, about.")]
        [Range(1f, 30f)] public float breatheSeconds = 8f;
        [Tooltip("Optional: the group follows this object (for a key light that stays on a walking character).")]
        public Transform follow;
        public Vector3 followOffset;

        [System.Serializable]
        public class Entry
        {
            public Light light;
            public float intensity = 1f;
            public Color color = Color.white;
            [HideInInspector] public float lastI = -1f;
            [HideInInspector] public Color lastC;
        }

        [SerializeField] List<Entry> entries = new List<Entry>();

        void OnEnable() { Apply(); }
        void OnValidate() { Apply(); }
        void LateUpdate() { Apply(); }

        void Sync()
        {
            entries.RemoveAll(delegate (Entry e) { return e.light == null || !e.light.transform.IsChildOf(transform); });
            foreach (var l in GetComponentsInChildren<Light>(true))
            {
                if (entries.Exists(delegate (Entry e) { return e.light == l; })) continue;
                entries.Add(new Entry { light = l, intensity = l.intensity, color = l.color, lastI = l.intensity, lastC = l.color });
            }
        }

        public void Apply()
        {
            Sync();
            if (follow != null) transform.position = follow.position + followOffset;
            float f = flicker > 0f ? 1f - flicker * Mathf.PerlinNoise(Time.realtimeSinceStartup * 9f, transform.GetSiblingIndex() * 3.7f) : 1f;
            if (breathe > 0f && Application.isPlaying)
                f *= 1f + breathe * (Mathf.PerlinNoise(Time.time / breatheSeconds, transform.GetSiblingIndex() * 5.3f) * 2f - 1f);
            uint mask = StageLayers.LightMask(lights);
            foreach (var e in entries)
            {
                // someone changed the light directly: take that as the new base value
                if (e.lastI >= 0f && Mathf.Abs(e.light.intensity - e.lastI) > 0.0005f)
                    e.intensity = dimmer * f > 0.0001f ? e.light.intensity / (dimmer * f) : e.light.intensity;
                if (e.lastI >= 0f && e.light.color != e.lastC) e.color = e.light.color;

                e.light.intensity = e.intensity * dimmer * f;
                e.light.color = e.color * tint;
                e.light.renderingLayerMask = (int)mask;
                e.lastI = e.light.intensity;
                e.lastC = e.light.color;
            }
        }
    }
}

using UnityEngine;

namespace StoryInStock
{
    /// <summary>
    /// A sun shaft that slowly brightens, fades and sways while playing (light through moving leaves and clouds).
    /// Put it on a shaft card. 'strength' = how much it fades; 'sway' = metres it drifts sideways.
    /// </summary>
    public class ShaftDrift : MonoBehaviour
    {
        [Range(0f, 1f)] public float strength = 0.6f;
        [Range(0f, 0.3f)] public float sway = 0.06f;
        [Range(2f, 30f)] public float seconds = 9f;

        Renderer r; MaterialPropertyBlock mpb; Color baseCol; Vector3 start; float seed;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        void OnEnable()
        {
            r = GetComponent<Renderer>(); mpb = new MaterialPropertyBlock();
            baseCol = r != null && r.sharedMaterial != null && r.sharedMaterial.HasProperty(BaseColor) ? r.sharedMaterial.GetColor(BaseColor) : Color.white;
            start = transform.localPosition; seed = Random.value * 50f;
        }

        void OnDisable() { transform.localPosition = start; if (r != null) r.SetPropertyBlock(null); }

        void Update()
        {
            float n = Mathf.PerlinNoise(seed, Time.time / seconds);
            var c = baseCol; c.a *= Mathf.Lerp(1f - strength, 1f + strength * 0.4f, n);
            if (r != null) { r.GetPropertyBlock(mpb); mpb.SetColor(BaseColor, c); r.SetPropertyBlock(mpb); }
            transform.localPosition = start + transform.right * (sway * (Mathf.PerlinNoise(Time.time / seconds, seed) * 2f - 1f));
        }
    }
}

using UnityEngine;

namespace StoryInStock
{
    /// <summary>
    /// Makes a light (or any object) move a little while playing, so the room feels alive: a hanging lamp that swings
    /// gently, a sun that drifts as if clouds and leaves move outside. Brightness is set on the LightGroup (Breathe).
    /// </summary>
    public class AliveLight : MonoBehaviour
    {
        [Tooltip("Swing like a hanging lamp, degrees each side. 0 = no swing.")]
        [Range(0f, 10f)] public float swingDegrees;
        [Tooltip("Seconds for one swing back and forth.")]
        [Range(1f, 20f)] public float swingSeconds = 5f;
        [Tooltip("Slow wandering of the direction (degrees), like leaves moving in front of the sun.")]
        [Range(0f, 10f)] public float driftDegrees;
        [Tooltip("Seconds for the wandering to change, about.")]
        [Range(1f, 40f)] public float driftSeconds = 12f;

        Quaternion start; float seed;

        void OnEnable() { start = transform.localRotation; seed = Random.value * 100f; }
        void OnDisable() { transform.localRotation = start; }

        void Update()
        {
            float t = Time.time;
            float swing = swingDegrees * Mathf.Sin((t / swingSeconds + seed) * Mathf.PI * 2f);
            float dx = driftDegrees * (Mathf.PerlinNoise(seed, t / driftSeconds) * 2f - 1f);
            float dy = driftDegrees * (Mathf.PerlinNoise(t / driftSeconds, seed) * 2f - 1f);
            transform.localRotation = start * Quaternion.Euler(dx + swing, dy, 0f); // tilts the beam, so its light and shadows sway
        }
    }
}

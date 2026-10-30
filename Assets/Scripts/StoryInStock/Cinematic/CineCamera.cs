using UnityEngine;

namespace StoryInStock
{
    /// <summary>
    /// Sits on the camera inside the CAMERA RIG. The rig is what the Timeline moves (dolly, truck, push in);
    /// this adds the hand-held feel and impact shakes on top, so those never fight the big moves.
    /// Both values can be animated in the Timeline.
    /// </summary>
    [ExecuteAlways]
    public class CineCamera : MonoBehaviour
    {
        [Tooltip("Gentle hand-held wobble. 0 = locked off tripod.")]
        [Range(0f, 1f)] public float handheld = 0.15f;
        [Tooltip("Impact shake (thunder, a door slam). Key it up for a moment, then back to 0.")]
        [Range(0f, 1f)] public float shake;
        [Tooltip("Optional: keep this object in the middle of the frame.")]
        public Transform lookAt;

        void LateUpdate()
        {
            float t = Time.time;
            Vector3 p = Vector3.zero, r = Vector3.zero;
            // wobble only while playing, so the camera sits still while you frame shots in the editor
            if (!Application.isPlaying) { Rest(); return; }
            if (handheld > 0f)
            {
                p += new Vector3(Noise(t * 0.35f, 1f), Noise(t * 0.3f, 2f), 0f) * 0.04f * handheld;
                r += new Vector3(Noise(t * 0.25f, 3f), Noise(t * 0.28f, 4f), Noise(t * 0.2f, 5f) * 0.5f) * 1.2f * handheld;
            }
            if (shake > 0f)
            {
                p += new Vector3(Noise(t * 18f, 6f), Noise(t * 18f, 7f), 0f) * 0.12f * shake;
                r += new Vector3(0f, 0f, Noise(t * 15f, 8f) * 2.5f * shake);
            }
            transform.localPosition = p;
            if (lookAt != null) transform.rotation = Quaternion.LookRotation(lookAt.position - transform.position) * Quaternion.Euler(r);
            else transform.localRotation = Quaternion.Euler(r);
        }

        void Rest()
        {
            transform.localPosition = Vector3.zero;
            if (lookAt != null) transform.rotation = Quaternion.LookRotation(lookAt.position - transform.position);
            else transform.localRotation = Quaternion.identity;
        }

        static float Noise(float t, float seed) { return Mathf.PerlinNoise(t, seed * 13.7f) * 2f - 1f; }
    }
}

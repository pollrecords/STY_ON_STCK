using System.Collections.Generic;
using UnityEngine;

namespace StoryInStock
{
    /// <summary>
    /// A customer in the store. They pop in from the right, walk to where you placed them (their spot),
    /// wait there with a speech bubble and idle subtitles, and after a while (or after their story) walk off to the left.
    /// Tapping the bubble plays "Story Label" from chapter1.txt (the cinematic, the choice, the mini game,
    /// the end of the story), then comes back to the store.
    /// </summary>
    [RequireComponent(typeof(LayerArt))]
    public class HubCharacter : MonoBehaviour
    {
        public enum State { Away, Arriving, Waiting, Leaving }

        [System.Serializable]
        public class Line
        {
            [TextArea(1, 3)] public string text = "";
            [Tooltip("Optional voice clip. The subtitle is timed to it.")]
            public AudioClip clip;
            [Tooltip("Seconds on screen when there is no clip.")]
            public float seconds = 3f;
        }

        public string displayName = "Customer";
        [Tooltip("The @label in chapter1.txt that starts this person's story. Empty = just a passer-by.")]
        public string storyLabel = "";
        [Tooltip("Text in the speech bubble.")]
        public string bubbleText = "...";
        [Tooltip("Can the player start this story again after finishing it?")]
        public bool repeatable;
        [Tooltip("Where the bubble and subtitles sit, measured up from the feet (metres).")]
        public float headHeight = 1.9f;
        [Tooltip("Gentle breathing so the store feels alive. 0 = still.")]
        [Range(0f, 0.05f)] public float breathe = 0.012f;
        public List<Line> idleLines = new List<Line>();

        [Header("Coming and going")]
        [Tooltip("Seconds they wait at their spot before wandering off to the left (they come back later). 0 = wait until picked.")]
        public float patience = 30f;
        [Tooltip("How far to the right they pop in, and how far to the left they walk off (metres).")]
        public float enterFrom = 2.2f;
        public float exitTo = 3.5f;
        [Tooltip("Walking speed in metres per second.")]
        public float walkSpeed = 1.4f;

        [HideInInspector] public bool done;
        public State state { get; private set; }

        Transform quad, label;
        Vector3 baseScale, spot, from, to;
        float t, dur, waited, pop = 1f;
        bool ready;

        public bool CanTalk { get { return !string.IsNullOrEmpty(storyLabel) && (!done || repeatable); } }
        public bool Waiting { get { return state == State.Waiting; } }
        public Vector3 HeadPoint { get { return transform.position + transform.up * headHeight; } }

        /// <summary>Remember the spot and start off-stage. Called by the store when the game runs.</summary>
        public void Init()
        {
            if (ready) return;
            ready = true;
            quad = transform.Find("Quad");
            label = transform.Find("Label");
            if (quad != null) baseScale = quad.localScale;
            spot = transform.position;
            state = State.Away;
            Show(false);
        }

        public void Arrive()
        {
            Init();
            from = spot + transform.right * enterFrom; to = spot;
            Begin(State.Arriving);
        }

        public void Leave()
        {
            if (state == State.Away || state == State.Leaving) return;
            from = transform.position; to = spot - transform.right * exitTo;
            Begin(State.Leaving);
        }

        void Begin(State s)
        {
            state = s; t = 0f; waited = 0f;
            dur = Mathf.Max(0.3f, Vector3.Distance(from, to) / Mathf.Max(0.1f, walkSpeed));
            transform.position = from;
            Show(true);
        }

        /// <summary>Moves the customer along. dt is real time, so the store keeps its own pace.</summary>
        public void Tick(float dt)
        {
            if (!ready) return;
            float bob = 0f;
            switch (state)
            {
                case State.Arriving:
                case State.Leaving:
                {
                    t += dt;
                    float k = Mathf.Clamp01(t / dur);
                    float e = state == State.Arriving ? 1f - (1f - k) * (1f - k) : k * k * (3f - 2f * k);
                    transform.position = Vector3.Lerp(from, to, e);
                    bob = Mathf.Abs(Mathf.Sin(t * 9f)) * 0.05f * (state == State.Arriving ? 1f - k : 1f);
                    // pop in at the start of arriving, pop out at the end of leaving
                    pop = state == State.Arriving ? Pop(Mathf.Clamp01(t / 0.35f)) : 1f - Mathf.Clamp01((k - 0.8f) / 0.2f);
                    if (k >= 1f)
                    {
                        if (state == State.Arriving) { state = State.Waiting; waited = 0f; }
                        else { state = State.Away; transform.position = spot; Show(false); }
                    }
                    break;
                }
                case State.Waiting:
                    waited += dt;
                    pop = 1f;
                    if (patience > 0f && waited > patience) Leave();
                    break;
            }
            if (quad == null) return;
            float b = state == State.Waiting ? Mathf.Sin(Time.unscaledTime * 1.6f + spot.x * 3f) * breathe : 0f;
            quad.localScale = new Vector3(baseScale.x * (1f - b * 0.3f) * pop, baseScale.y * (1f + b) * pop, baseScale.z);
            quad.localPosition = new Vector3(0f, quad.localScale.y * 0.5f + bob, 0f);
        }

        static float Pop(float k)
        {
            // quick grow with a small overshoot
            return k <= 0f ? 0f : 1f + Mathf.Sin(k * Mathf.PI) * 0.12f * (1f - k) - (1f - k) * (1f - k);
        }

        void Show(bool on)
        {
            if (quad != null) quad.gameObject.SetActive(on);
            if (label == null) return;
            var a = GetComponent<LayerArt>();
            label.gameObject.SetActive(on && a.art == null && a.label.Length > 0);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.7f, 0.4f);
            Gizmos.DrawWireSphere(HeadPoint, 0.12f);
            Gizmos.color = new Color(0.5f, 0.8f, 0.5f);
            Gizmos.DrawLine(transform.position + transform.right * enterFrom, transform.position - transform.right * exitTo);
        }
    }
}

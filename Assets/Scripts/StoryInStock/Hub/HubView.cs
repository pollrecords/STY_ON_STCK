using UnityEngine;

namespace StoryInStock
{
    /// <summary>
    /// Put on a store view (STORE > VIEWS) to give that view its own zoom and framing. The camera blends between
    /// views, so the far counter view and the close wall views can each fit the screen.
    /// </summary>
    public class HubView : MonoBehaviour
    {
        [Tooltip("Zoom of this view (vertical field of view in degrees). Smaller = closer.")]
        [Range(20f, 100f)] public float fieldOfView = 60f;
        [Tooltip("Moves the picture up or down without tilting the camera (keeps walls upright). Negative = see lower.")]
        [Range(-0.5f, 0.5f)] public float lensShiftY;
        [Tooltip("Short name shown on the arrow that leads here (big, for easy reading). Empty = from the object name.")]
        public string label = "";

        public string Label
        {
            get
            {
                if (!string.IsNullOrEmpty(label)) return label;
                string n = name;
                int dash = n.IndexOf(" - ");
                if (dash >= 0) n = n.Substring(dash + 3);
                int paren = n.IndexOf(" (");
                return paren > 0 ? n.Substring(0, paren) : n;
            }
        }
    }
}

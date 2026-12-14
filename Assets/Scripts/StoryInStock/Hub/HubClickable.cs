using UnityEngine;

namespace StoryInStock
{
    /// <summary>
    /// Makes a picture in the store clickable. The left and right part of the picture can do different things
    /// (the FRONT DESK: left = give candy, right = open the book). Put both actions the same for one big button.
    /// </summary>
    [RequireComponent(typeof(LayerArt))]
    public class HubClickable : MonoBehaviour
    {
        public enum Action { None, Candy, Book, Shelves, Story, Keepsake }

        public Action leftAction = Action.Candy;
        public Action rightAction = Action.Book;
        [Tooltip("Where the picture is split, 0 = left edge, 1 = right edge.")]
        [Range(0f, 1f)] public float split = 0.5f;
        [Tooltip("For Story: the @label in chapter1.txt to play.")]
        public string storyLabel = "";
        [Tooltip("A small word shown over this thing on screen so players know they can tap it (\"Candy\", \"Notebook\"). Empty = no label.")]
        public string hint = "";
        [Tooltip("Where the hint sits, measured up from the middle of the picture (metres).")]
        public float hintHeight = 0.25f;

        void Reset() { EnsureCollider(); }
        void Awake() { EnsureCollider(); }

        public void EnsureCollider()
        {
            var q = transform.Find("Quad");
            if (q != null && q.GetComponent<Collider>() == null) q.gameObject.AddComponent<BoxCollider>();
        }

        /// <summary>The action under a point the player touched on this picture.</summary>
        public Action ActionAt(Vector3 worldPoint)
        {
            var q = transform.Find("Quad");
            if (q == null) return leftAction;
            float u = q.InverseTransformPoint(worldPoint).x + 0.5f; // 0 at the left edge, 1 at the right
            if (q.localScale.x < 0f) u = 1f - u;
            return u < split ? leftAction : rightAction;
        }
    }
}

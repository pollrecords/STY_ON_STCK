using UnityEngine;

namespace StoryInStock
{
    /// <summary>
    /// The store's back wall and left wall made from ONE picture, meeting in a corner.
    /// Copy: the whole picture on both walls.  Split: one continuous panorama folded at "Split At"
    /// (left part on the side wall, right part on the front wall), so the perspective stays right
    /// when the camera turns from the counter to the shelves.
    /// Move the CORNER object to move both walls together.
    /// </summary>
    [ExecuteAlways]
    public class StoreBackdrop : MonoBehaviour
    {
        public enum Mode { Copy, Split }

        [Tooltip("The one store picture. Leave empty for placeholder walls.")]
        public Texture2D art;
        public Mode mode = Mode.Copy;
        [Tooltip("Split mode: where in the picture (0 = left edge, 1 = right edge) the corner is.")]
        [Range(0.05f, 0.95f)] public float splitAt = 0.35f;
        [Tooltip("Wall height in metres. Widths follow the picture's shape.")]
        public float height = 6f;
        [Tooltip("Placeholder width / height while Art is empty.")]
        public float placeholderAspect = 1.78f;

        public Transform corner;
        public LayerArt frontWall;
        public LayerArt sideWall;

        void OnEnable() { Apply(); }
        void OnValidate() { Apply(); }

        public void Apply()
        {
            if (corner == null || frontWall == null || sideWall == null) return;
            float aspect = art != null ? art.width / (float)art.height : placeholderAspect;
            Rect side = new Rect(0, 0, 1, 1), front = new Rect(0, 0, 1, 1);
            if (mode == Mode.Split)
            {
                side = new Rect(0, 0, splitAt, 1);
                front = new Rect(splitAt, 0, 1 - splitAt, 1);
            }
            Setup(frontWall, front, aspect);
            Setup(sideWall, side, aspect);

            float wf = height * aspect * front.width, ws = height * aspect * side.width;
            // front wall: faces the counter camera, its left edge on the corner
            frontWall.transform.position = corner.position + corner.right * (wf * 0.5f);
            frontWall.transform.rotation = corner.rotation;
            // side wall: turned to face into the room, its right edge on the corner
            sideWall.transform.position = corner.position - corner.forward * (ws * 0.5f);
            sideWall.transform.rotation = corner.rotation * Quaternion.Euler(0f, -90f, 0f);
        }

        void Setup(LayerArt a, Rect crop, float aspect)
        {
            a.art = art;
            a.crop = crop;
            a.height = height;
            a.placeholderAspect = aspect * crop.width;
            a.pivot = LayerArt.Pivot.Bottom;
            a.Apply();
        }
    }
}

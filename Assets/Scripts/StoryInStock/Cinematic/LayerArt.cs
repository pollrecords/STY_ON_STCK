using UnityEngine;

namespace StoryInStock
{
    /// <summary>
    /// One flat picture in a cinematic (a building, a poster, a person, a lamp post...).
    /// Until art is dropped into "Art" it shows a coloured card with its name, so the shot can be planned first.
    /// Drop a PNG into "Art" and the card becomes the picture, sized to the picture's shape.
    /// </summary>
    [ExecuteAlways]
    public class LayerArt : MonoBehaviour
    {
        public enum Pivot { Bottom, Center }

        [Tooltip("Drag the picture here. Leave empty for the placeholder card.")]
        public Texture2D art;
        [Tooltip("Height in metres. Width follows the picture's shape.")]
        public float height = 2f;
        [Tooltip("Width / height of the placeholder card (used only while Art is empty).")]
        public float placeholderAspect = 1f;
        [Tooltip("Bottom: the object's position is the feet / base. Center: the middle.")]
        public Pivot pivot = Pivot.Bottom;
        [Tooltip("Part of the picture to show (0..1). Use it to cut away empty canvas around a drawing.")]
        public Rect crop = new Rect(0, 0, 1, 1);
        [Tooltip("Placeholder colour, or a tint over the art.")]
        public Color color = Color.white;
        [Tooltip("Soft edges blend smoothly but can sort wrongly when pictures overlap. Hard edges always sort right.")]
        public bool softEdges;
        public bool flipX;
        [Tooltip("Throws a soft watercolor shadow on the pictures behind it (people, props).")]
        public bool castShadows;

        [Header("Placeholder card")]
        public string label = "";

        [SerializeField, HideInInspector] Material hardMat, softMat;
        MeshRenderer quad;
        TextMesh text;
        MaterialPropertyBlock mpb;

        static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        static readonly int BaseMapST = Shader.PropertyToID("_BaseMap_ST");
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        public void SetMaterials(Material hard, Material soft) { hardMat = hard; softMat = soft; Apply(); }

        void OnEnable() { Apply(); }
        void OnValidate() { Apply(); }

        public StageLayer Layer
        {
            get { var root = GetComponentInParent<StageLayerRoot>(true); return root != null ? root.layer : StageLayer.Background; }
        }

        public void Apply()
        {
            if (this == null) return;
            if (quad == null)
            {
                var t = transform.Find("Quad");
                if (t != null) quad = t.GetComponent<MeshRenderer>();
            }
            if (text == null)
            {
                var t = transform.Find("Label");
                if (t != null) text = t.GetComponent<TextMesh>();
            }
            if (quad == null) return;

            float aspect = art != null ? art.width * crop.width / Mathf.Max(1f, art.height * crop.height) : placeholderAspect;
            float w = height * aspect;
            quad.transform.localScale = new Vector3(flipX ? -w : w, height, 1f);
            quad.transform.localPosition = new Vector3(0f, pivot == Pivot.Bottom ? height * 0.5f : 0f, 0f);
            quad.renderingLayerMask = StageLayers.RendererMask(Layer);
            quad.shadowCastingMode = castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            quad.receiveShadows = true;
            var m = softEdges ? softMat : hardMat;
            if (m != null && quad.sharedMaterial != m) quad.sharedMaterial = m;

            if (mpb == null) mpb = new MaterialPropertyBlock();
            quad.GetPropertyBlock(mpb);
            mpb.SetTexture(BaseMap, art != null ? (Texture)art : Texture2D.whiteTexture);
            mpb.SetVector(BaseMapST, new Vector4(crop.width, crop.height, crop.x, crop.y));
            mpb.SetColor(BaseColor, color);
            quad.SetPropertyBlock(mpb);

            if (text != null)
            {
                text.gameObject.SetActive(art == null && label.Length > 0);
                var tr = text.GetComponent<MeshRenderer>();
                tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                tr.receiveShadows = false;
                text.text = label;
                text.transform.localPosition = new Vector3(0f, quad.transform.localPosition.y, -0.01f);
                float s = Mathf.Clamp(Mathf.Min(w * 0.045f, height * 0.06f), 0.01f, 0.12f);
                text.transform.localScale = Vector3.one * s;
            }
        }
    }
}

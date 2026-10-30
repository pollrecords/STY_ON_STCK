using UnityEngine;

namespace StoryInStock
{
    /// <summary>Marks a root object ("BACKGROUND", "CHARACTERS", "FOREGROUND"). Every LayerArt below it belongs to that layer.</summary>
    [ExecuteAlways]
    public class StageLayerRoot : MonoBehaviour
    {
        public StageLayer layer;
        [Tooltip("Hide the whole layer while you work on the others.")]
        public bool visible = true;

        void OnValidate()
        {
            foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = visible;
            foreach (var a in GetComponentsInChildren<LayerArt>(true)) a.Apply();
        }
    }
}

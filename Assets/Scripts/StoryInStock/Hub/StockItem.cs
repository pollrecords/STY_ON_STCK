using UnityEngine;

namespace StoryInStock
{
    /// <summary>
    /// A product on a store shelf that only shows once the player has stocked it in the restock game
    /// (key = snack0, snack1, jar0, jar1, box0 or box1). Tick 'Always Show' to keep it on the shelf.
    /// </summary>
    public class StockItem : MonoBehaviour
    {
        public string key = "snack0";
        public bool alwaysShow;

        Renderer[] renderers; bool shown = true;

        void OnEnable() { renderers = GetComponentsInChildren<Renderer>(true); Refresh(true); }
        void Update() { Refresh(false); }

        void Refresh(bool force)
        {
            bool on = alwaysShow || !Application.isPlaying || RestockGame.IsStocked(key);
            if (on == shown && !force) return;
            shown = on;
            foreach (var r in renderers) if (r != null) r.enabled = on;
        }
    }
}

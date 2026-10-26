using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace StoryInStock
{
    /// <summary>Lets an item in the crate be dragged (or tapped) onto a shelf slot.</summary>
    public class DragItem : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        public System.Action<DragItem> onClick;
        public System.Action<DragItem, PointerEventData> onBegin, onDrag, onEnd;
        public int index;

        public void OnBeginDrag(PointerEventData e) { if (onBegin != null) onBegin(this, e); }
        public void OnDrag(PointerEventData e) { if (onDrag != null) onDrag(this, e); }
        public void OnEndDrag(PointerEventData e) { if (onEnd != null) onEnd(this, e); }
        public void OnPointerClick(PointerEventData e) { if (onClick != null) onClick(this); }
    }

    /// <summary>The shelf-sorting mechanic: drag each snack to the shelf with the matching label.</summary>
    public class RestockGame
    {
        class Slot { public string cat; public Image bg; public Image fill; public RectTransform rt; public bool filled; }
        class Item { public string cat; public RectTransform rt; public Image bg; public bool placed; public DragItem drag; }

        public readonly GameObject root;
        readonly StoryGame host;
        readonly Texture2D candyArt, teaArt, noodleArt;
        readonly List<Slot> slots = new List<Slot>();
        readonly List<Item> items = new List<Item>();
        Text countText, tipText;
        GameObject intro, done, ghost;
        Item selected;
        bool started, ack;
        int placed;

        static readonly string[] Cats = { "candy", "tea", "noodle" };
        static readonly string[] Names = { "CANDY", "TEA", "NOODLES" };
        static readonly string[] Cols = { "F2896B", "2FB25A", "8B6BDB" };

        public int Placed { get { return placed; } }
        public bool Complete { get { return placed >= 6; } }

        public RestockGame(StoryGame host, Transform parent, Texture2D candy, Texture2D tea, Texture2D noodle)
        {
            this.host = host; candyArt = candy; teaArt = tea; noodleArt = noodle;

            var rt = UIKit.Node("Restock", parent);
            UIKit.Stretch(rt);
            root = rt.gameObject;
            var bg = root.AddComponent<Image>(); bg.color = UIKit.Sun;

            var title = UIKit.Label(rt, "Title", "RESTOCK", 110, UIKit.Ink);
            UIKit.Place(title.rectTransform, 0, 160, 1080, 130);

            var tag = UIKit.Box("Count", rt, UIKit.Coal);
            UIKit.Place(tag.rectTransform, 330, 306, 420, 76);
            countText = UIKit.Label(tag.transform, "T", "", 40, Color.white);
            UIKit.Stretch(countText.rectTransform);

            tipText = UIKit.Label(rt, "Tip", "", 36, UIKit.Ink, FontStyle.Bold, TextAnchor.MiddleCenter, true);
            UIKit.Place(tipText.rectTransform, 70, 394, 940, 90);

            var frame = UIKit.Box("ShelfFrame", rt, UIKit.Coal);
            UIKit.Place(frame.rectTransform, 54, 490, 972, 780);
            var inner = UIKit.Box("Shelf", rt, UIKit.Cream);
            UIKit.Place(inner.rectTransform, 70, 506, 940, 748);

            for (int r = 0; r < 3; r++)
            {
                float y = 512 + r * 248;
                var lbl = UIKit.Box("Label" + r, rt, UIKit.Hex(Cols[r]));
                UIKit.Place(lbl.rectTransform, 96, y + 80, 230, 72);
                var lt = UIKit.Label(lbl.transform, "T", Names[r], 34, Color.white);
                UIKit.Stretch(lt.rectTransform);
                if (r < 2)
                {
                    var line = UIKit.Box("Line" + r, rt, UIKit.Coal, false);
                    UIKit.Place(line.rectTransform, 70, y + 232, 940, 12);
                }
                for (int k = 0; k < 2; k++) MakeSlot(rt, Cats[r], 400 + k * 290, y + 16);
            }

            var trayBg = UIKit.Box("Crate", rt, UIKit.Hex("E9B26B"));
            UIKit.Place(trayBg.rectTransform, 54, 1296, 972, 376);

            var order = new List<string>();
            foreach (var c in Cats) { order.Add(c); order.Add(c); }
            for (int i = order.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                var tmp = order[i]; order[i] = order[j]; order[j] = tmp;
            }
            for (int i = 0; i < order.Count; i++) MakeItem(rt, order[i], i);

            intro = MakeCard(rt, "YOUR STORE", "You are the store owner. Fill the shelves before the next customer walks in.", "START", delegate { started = true; });
            done = MakeCard(rt, "SHELVES FULL!", "The door bell rings. Someone is waiting at the counter.", "GREET THE CUSTOMER", delegate { ack = true; });
            intro.SetActive(false); done.SetActive(false);
            Refresh();
        }

        // ---------- build ----------
        RectTransform Visual(Transform parent, string cat, float alpha, out Image img)
        {
            int ci = System.Array.IndexOf(Cats, cat);
            Texture2D art = ci == 0 ? candyArt : ci == 1 ? teaArt : noodleArt;
            img = UIKit.Box("Art", parent, UIKit.Hex(Cols[ci]));
            var c = img.color; c.a = alpha; img.color = c;
            UIKit.Stretch(img.rectTransform);
            img.raycastTarget = false;
            if (art != null)
            {
                img.color = new Color(1, 1, 1, 0); // hide the tile, show the art
                var rt = UIKit.Node("Tex", img.transform);
                UIKit.Stretch(rt);
                var raw = rt.gameObject.AddComponent<RawImage>();
                raw.texture = art; raw.raycastTarget = false; raw.color = new Color(1, 1, 1, alpha);
                var fit = rt.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                fit.aspectRatio = (float)art.width / art.height;
            }
            else
            {
                var t = UIKit.Label(img.transform, "T", Names[ci], 30, new Color(1, 1, 1, Mathf.Max(alpha, 0.5f)));
                UIKit.Stretch(t.rectTransform);
            }
            return img.rectTransform;
        }

        void MakeSlot(Transform parent, string cat, float x, float y)
        {
            var bg = UIKit.Box("Slot", parent, UIKit.Hex("E6DCC6"));
            UIKit.Place(bg.rectTransform, x, y, 200, 200);
            Image fill;
            var v = Visual(bg.transform, cat, 0.18f, out fill);
            UIKit.Stretch(v);
            var s = new Slot { cat = cat, bg = bg, fill = fill, rt = bg.rectTransform };
            slots.Add(s);
            var b = bg.gameObject.AddComponent<Button>();
            b.targetGraphic = bg; b.transition = Selectable.Transition.None;
            b.onClick.AddListener(delegate { OnSlot(s); });
        }

        void MakeItem(Transform parent, string cat, int i)
        {
            int col = i % 3, row = i / 3;
            var bg = UIKit.Box("Item" + i, parent, UIKit.Hex("FFE7BD"));
            UIKit.Place(bg.rectTransform, 78 + col * 316, 1320 + row * 174, 292, 150);
            Image fill;
            var v = Visual(bg.transform, cat, 1f, out fill);
            v.offsetMin = new Vector2(14, 10); v.offsetMax = new Vector2(-14, -10);
            var it = new Item { cat = cat, rt = bg.rectTransform, bg = bg };
            var d = bg.gameObject.AddComponent<DragItem>();
            d.index = i; it.drag = d;
            d.onClick = delegate { Select(it == selected ? null : it); };
            d.onBegin = delegate (DragItem di, PointerEventData e) { BeginDrag(it, e); };
            d.onDrag = delegate (DragItem di, PointerEventData e) { if (ghost != null) ghost.transform.position = e.position; };
            d.onEnd = delegate (DragItem di, PointerEventData e) { EndDrag(it, e); };
            items.Add(it);
        }

        GameObject MakeCard(Transform parent, string title, string body, string button, UnityEngine.Events.UnityAction act)
        {
            var veil = UIKit.Box("Veil", parent, new Color(0.16f, 0.11f, 0.08f, 0.6f), false);
            UIKit.Stretch(veil.rectTransform);
            var card = UIKit.Box("Card", veil.transform, Color.white);
            UIKit.Place(card.rectTransform, 90, 560, 900, 640);
            var t = UIKit.Label(card.transform, "Title", title, 80, UIKit.Ink);
            UIKit.Place(t.rectTransform, 30, 50, 840, 110);
            var p = UIKit.Label(card.transform, "Body", body, 42, UIKit.Ink, FontStyle.Normal, TextAnchor.MiddleCenter, true);
            UIKit.Place(p.rectTransform, 50, 190, 800, 240);
            var b = UIKit.Btn(card.transform, "Go", button, UIKit.Plum, Color.white, 46);
            UIKit.Place(b.GetComponent<RectTransform>(), 60, 460, 780, 130);
            b.onClick.AddListener(act);
            return veil.gameObject;
        }

        // ---------- interaction ----------
        void Select(Item it)
        {
            if (it != null && it.placed) return;
            selected = it;
            foreach (var i in items) i.bg.color = (i == selected) ? Color.white : UIKit.Hex("FFE7BD");
            tipText.text = it == null ? "Tap an item in the crate, then tap its shelf. You can also drag it." : "Now tap the shelf where it belongs.";
        }

        void BeginDrag(Item it, PointerEventData e)
        {
            if (it.placed) return;
            Select(it);
            ghost = Object.Instantiate(it.rt.gameObject, host.StageRT);
            var gd = ghost.GetComponent<DragItem>(); if (gd != null) Object.Destroy(gd);
            var cg = ghost.AddComponent<CanvasGroup>(); cg.blocksRaycasts = false; cg.alpha = 0.92f;
            ghost.transform.position = e.position;
            var gr = ghost.GetComponent<RectTransform>();
            gr.anchorMin = gr.anchorMax = new Vector2(0.5f, 0.5f); gr.pivot = new Vector2(0.5f, 0.5f);
            gr.sizeDelta = new Vector2(240, 150);
            ghost.transform.position = e.position;
        }

        void EndDrag(Item it, PointerEventData e)
        {
            if (ghost != null) { Object.Destroy(ghost); ghost = null; }
            foreach (var s in slots)
                if (RectTransformUtility.RectangleContainsScreenPoint(s.rt, e.position, null)) { Place(it, s); return; }
            Select(null);
        }

        void OnSlot(Slot s)
        {
            if (selected == null) { tipText.text = "Pick an item from the crate first."; return; }
            Place(selected, s);
        }

        void Place(Item it, Slot s)
        {
            if (it.placed) return;
            if (s.filled) { tipText.text = "That spot is taken."; return; }
            if (it.cat != s.cat)
            {
                tipText.text = "That one belongs on the " + Names[System.Array.IndexOf(Cats, it.cat)] + " shelf.";
                host.Tone(200, 0, 0.2f, 0.06f);
                host.StartCoroutine(host.Shake(s.rt));
                return;
            }
            s.filled = true; it.placed = true; placed++;
            var c = s.fill.color; c.a = 1f; s.fill.color = c;
            foreach (var raw in s.fill.GetComponentsInChildren<RawImage>()) raw.color = Color.white;
            foreach (var t in s.fill.GetComponentsInChildren<Text>()) t.color = Color.white;
            it.rt.gameObject.SetActive(false);
            selected = null;
            host.Tone(660, 990, 0.16f, 0.06f);
            tipText.text = placed >= 6 ? "Every shelf is full." : new[] { "Nice!", "Just right.", "Well done.", "That fits." }[placed % 4];
            Refresh();
        }

        void Refresh()
        {
            countText.text = placed + " / 6 STOCKED";
        }

        // ---------- flow ----------
        public IEnumerator Run(string mode)
        {
            if (Complete) yield break;
            tipText.text = mode == "tutorial"
                ? "Your friend shows you: drag each snack to the shelf with its label."
                : "Tap an item in the crate, then tap its shelf. You can also drag it.";
            started = false; ack = false;
            intro.SetActive(true);
            while (!started) yield return null;
            intro.SetActive(false);
            while (!Complete) yield return null;
            yield return host.Wait(0.6f);
            host.Tone(880, 1320, 0.5f, 0.08f);
            done.SetActive(true);
            while (!ack) yield return null;
            done.SetActive(false);
        }
    }
}

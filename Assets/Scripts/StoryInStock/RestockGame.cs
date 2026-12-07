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

    /// <summary>
    /// The restock game, played on the store's own left-wall shelves: take each product out of the crate and put it
    /// on the shelf with its name (snacks, jars, boxes). Whatever is stocked here also shows on the shelves in the store.
    /// The art comes from the StageLibrary (filled by Story in Stock > Store > Build Store From Art).
    /// </summary>
    public class RestockGame
    {
        class Slot { public int cat; public string key; public RawImage art; public RectTransform rt; public bool filled; }
        class Item { public int cat; public RectTransform rt; public Image bg; public bool placed; public DragItem drag; public Texture2D tex; }

        /// <summary>Products that are on the store's shelves (keys snack0, snack1, jar0, jar1, box0, box1).</summary>
        public static readonly HashSet<string> Stocked = new HashSet<string>();
        public static bool IsStocked(string key) { return Stocked.Contains(key); }
        // Play mode here starts without a domain reload, so empty the shelves on every start.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStock() { Stocked.Clear(); }

        public readonly GameObject root;
        readonly StoryGame host;
        readonly Texture2D[] products;
        readonly List<Slot> slots = new List<Slot>();
        readonly List<Item> items = new List<Item>();
        Text countText, tipText;
        GameObject intro, done, ghost;
        Item selected;
        bool started, ack;
        int placed;

        // the left wall: snacks, jars, boxes. The cabinet behind the player (the intro): snacks, cakes, sweets.
        readonly string[] Names = { "SNACKS", "JARS", "BOXES" };
        readonly string[] Keys = { "snack", "jar", "box" };
        readonly bool cabinet;
        static readonly string[] Cols = { "C8643F", "3F8F86", "8A6A4A" };
        static readonly Color ItemBg = new Color(1f, 0.96f, 0.88f, 0.96f);
        const float RowTop = 470f, RowH = 330f;

        public int Placed { get { return placed; } }
        public bool Complete { get { return placed >= 6; } }

        public RestockGame(StoryGame host, Transform parent, StageLibrary lib, bool cabinet = false)
        {
            this.host = host;
            this.cabinet = cabinet;
            var prod = lib == null ? null : cabinet ? lib.cabinetProducts : lib.restockProducts;
            products = prod != null && prod.Length >= 6 ? prod : new Texture2D[6];
            var wallTex = lib == null ? null : cabinet ? lib.cabinetWall : lib.restockWall;
            if (cabinet) { Names = new[] { "SNACKS", "CAKES", "SWEETS" }; Keys = new[] { "cab_snack", "cab_cake", "cab_sweet" }; }

            var rt = UIKit.Node(cabinet ? "RestockCabinet" : "Restock", parent);
            UIKit.Stretch(rt);
            root = rt.gameObject;
            var bg = root.AddComponent<Image>(); bg.color = UIKit.Hex("E9DCC8");

            // the painted left wall of the store, softened so the shelves and products read clearly
            if (wallTex != null)
            {
                var wall = UIKit.Node("Wall", rt); UIKit.Stretch(wall);
                var raw = wall.gameObject.AddComponent<RawImage>(); raw.texture = wallTex; raw.raycastTarget = false;
                var fit = wall.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fit.aspectRatio = wallTex.width / (float)wallTex.height;
                var veil = UIKit.Box("Soften", rt, new Color(1f, 0.97f, 0.9f, 0.35f), false);
                UIKit.Stretch(veil.rectTransform); veil.raycastTarget = false;
            }

            // big, plain heading and instructions, BELOW the A+ / voice / speed / pause buttons so nothing covers it
            var head = UIKit.Box("Heading", rt, new Color(1f, 0.98f, 0.93f, 0.95f));
            UIKit.Place(head.rectTransform, 40, 222, 1000, 236); head.raycastTarget = false;
            var title = UIKit.Label(head.transform, "Title", cabinet ? "STOCK THE CABINET" : "RESTOCK THE SHELVES", 64, UIKit.Ink);
            UIKit.Place(title.rectTransform, 20, 8, 960, 76);
            title.resizeTextForBestFit = true; title.resizeTextMinSize = 36; title.resizeTextMaxSize = 64; title.verticalOverflow = VerticalWrapMode.Truncate;
            countText = UIKit.Label(head.transform, "Count", "", 44, UIKit.Hex("8A4B2E"));
            UIKit.Place(countText.rectTransform, 20, 82, 960, 52);
            tipText = UIKit.Label(head.transform, "Tip", "", 38, UIKit.Ink, FontStyle.Normal, TextAnchor.MiddleCenter, true);
            UIKit.Place(tipText.rectTransform, 20, 134, 960, 94);
            tipText.resizeTextForBestFit = true; tipText.resizeTextMinSize = 28; tipText.resizeTextMaxSize = 38; tipText.verticalOverflow = VerticalWrapMode.Truncate;
            tipText.text = "Tap a product in the crate, then tap its shelf. Or drag it there.";

            // three shelves, top to bottom, each with its name and two places for products
            var shelves = lib == null ? null : cabinet ? lib.cabinetShelves : lib.restockShelves;
            for (int r = 0; r < 3; r++)
            {
                float y = RowTop + r * RowH;
                float boardY = y + 236;
                if (shelves != null && r < shelves.Length && shelves[r] != null)
                {
                    var b = UIKit.Node("Shelf" + r, rt); UIKit.Place(b, 30, boardY - 20, 1020, 110);
                    var raw = b.gameObject.AddComponent<RawImage>(); raw.texture = shelves[r]; raw.raycastTarget = false;
                }
                else
                {
                    var plank = UIKit.Box("Shelf" + r, rt, UIKit.Hex("A9744B"));
                    UIKit.Place(plank.rectTransform, 30, boardY, 1020, 44); plank.raycastTarget = false;
                }
                var lbl = UIKit.Box("Label" + r, rt, UIKit.Hex(Cols[r]));
                UIKit.Place(lbl.rectTransform, 40, y + 90, 230, 90); lbl.raycastTarget = false;
                var lt = UIKit.Label(lbl.transform, "T", Names[r], 40, Color.white); UIKit.Stretch(lt.rectTransform);
                lt.resizeTextForBestFit = true; lt.resizeTextMinSize = 26; lt.resizeTextMaxSize = 40;
                for (int k = 0; k < 2; k++) MakeSlot(rt, r, k, 320 + k * 350, y + 16);
            }

            // the crate the new stock came in
            var crate = UIKit.Box("Crate", rt, UIKit.Hex("B98552"));
            UIKit.Place(crate.rectTransform, 30, 1470, 1020, 420); crate.raycastTarget = false;
            var ct = UIKit.Label(crate.transform, "T", "NEW STOCK", 34, new Color(1f, 0.95f, 0.85f));
            UIKit.Place(ct.rectTransform, 0, 8, 1020, 44);

            var order = new List<int>();
            for (int i = 0; i < 6; i++) order.Add(i);
            for (int i = order.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                int tmp = order[i]; order[i] = order[j]; order[j] = tmp;
            }
            for (int i = 0; i < order.Count; i++) MakeItem(rt, order[i], i);

            if (cabinet)
            {
                intro = MakeCard(rt, "THE CABINET", "Now the cabinet behind you. Snacks, cakes and sweets: each on the shelf with its name.", "START", delegate { started = true; });
                done = MakeCard(rt, "ALL STOCKED!", "Every shelf in the store is full. It looks like a real shop now.", "DONE", delegate { ack = true; });
            }
            else
            {
                intro = MakeCard(rt, "YOUR SHELVES", "New stock has arrived. Put each product on the shelf with its name.", "START", delegate { started = true; });
                done = MakeCard(rt, "SHELVES FULL!", "The shelves look lovely. Someone is waiting at the counter.", "GREET THE CUSTOMER", delegate { ack = true; });
            }
            intro.SetActive(false); done.SetActive(false);
            Refresh();
        }

        // ---------- build ----------
        RawImage Picture(Transform parent, Texture2D tex, float alpha)
        {
            var n = UIKit.Node("Art", parent); UIKit.Stretch(n);
            var raw = n.gameObject.AddComponent<RawImage>();
            raw.texture = tex; raw.raycastTarget = false; raw.color = new Color(1f, 1f, 1f, alpha);
            if (tex != null)
            {
                var fit = n.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                fit.aspectRatio = tex.width / (float)tex.height;
            }
            else raw.color = new Color(0.6f, 0.45f, 0.35f, alpha);
            return raw;
        }

        void MakeSlot(Transform parent, int cat, int k, float x, float y)
        {
            var bg = UIKit.Box("Slot " + Keys[cat] + k, parent, new Color(1f, 0.98f, 0.92f, 0.38f));
            UIKit.Place(bg.rectTransform, x, y, 300, 230);
            // a faint picture of what goes here
            var art = Picture(bg.transform, products[cat * 2 + k], 0.22f);
            var s = new Slot { cat = cat, key = Keys[cat] + k, art = art, rt = bg.rectTransform };
            if (Stocked.Contains(s.key)) { s.filled = true; art.color = Color.white; placed++; }
            slots.Add(s);
            var b = bg.gameObject.AddComponent<Button>();
            b.targetGraphic = bg; b.transition = Selectable.Transition.None;
            b.onClick.AddListener(delegate { OnSlot(s); });
        }

        void MakeItem(Transform parent, int product, int i)
        {
            int cat = product / 2;
            int col = i % 3, row = i / 3;
            var bg = UIKit.Box("Item" + i, parent, ItemBg);
            UIKit.Place(bg.rectTransform, 60 + col * 330, 1530 + row * 176, 300, 160);
            var art = Picture(bg.transform, products[product], 1f);
            art.rectTransform.offsetMin = new Vector2(20, 12); art.rectTransform.offsetMax = new Vector2(-20, -12);
            var it = new Item { cat = cat, rt = bg.rectTransform, bg = bg, tex = products[product] };
            if (Stocked.Contains(Keys[cat] + (product % 2))) { it.placed = true; bg.gameObject.SetActive(false); } // already on the shelf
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
            var card = UIKit.Box("Card", veil.transform, UIKit.Cream);
            UIKit.Place(card.rectTransform, 90, 560, 900, 680);
            var t = UIKit.Label(card.transform, "Title", title, 76, UIKit.Ink);
            UIKit.Place(t.rectTransform, 30, 50, 840, 110);
            var p = UIKit.Label(card.transform, "Body", body, 46, UIKit.Ink, FontStyle.Normal, TextAnchor.MiddleCenter, true);
            UIKit.Place(p.rectTransform, 50, 180, 800, 280);
            p.resizeTextForBestFit = true; p.resizeTextMinSize = 32; p.resizeTextMaxSize = 46; p.verticalOverflow = VerticalWrapMode.Truncate;
            var b = UIKit.Btn(card.transform, "Go", button, UIKit.Plum, Color.white, 48);
            UIKit.Place(b.GetComponent<RectTransform>(), 60, 500, 780, 140);
            b.onClick.AddListener(act);
            return veil.gameObject;
        }

        // ---------- interaction ----------
        void Select(Item it)
        {
            if (it != null && it.placed) return;
            selected = it;
            foreach (var i in items) i.bg.color = (i == selected) ? UIKit.Sun : ItemBg;
            tipText.text = it == null ? "Tap a product in the crate, then tap its shelf. Or drag it there."
                                      : "Now tap the " + Names[it.cat] + " shelf.";
        }

        void BeginDrag(Item it, PointerEventData e)
        {
            if (it.placed) return;
            Select(it);
            ghost = Object.Instantiate(it.rt.gameObject, host.StageRT);
            var gd = ghost.GetComponent<DragItem>(); if (gd != null) Object.Destroy(gd);
            var cg = ghost.AddComponent<CanvasGroup>(); cg.blocksRaycasts = false; cg.alpha = 0.92f;
            var gr = ghost.GetComponent<RectTransform>();
            gr.anchorMin = gr.anchorMax = new Vector2(0.5f, 0.5f); gr.pivot = new Vector2(0.5f, 0.5f);
            gr.sizeDelta = new Vector2(280, 170);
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
            if (selected == null) { tipText.text = "First tap a product in the crate below."; return; }
            Place(selected, s);
        }

        void Place(Item it, Slot s)
        {
            if (it.placed) return;
            if (s.filled) { tipText.text = "That place is full. Try the one next to it."; return; }
            if (it.cat != s.cat)
            {
                tipText.text = "That one goes on the " + Names[it.cat] + " shelf.";
                host.Tone(200, 0, 0.2f, 0.06f); Motion.Buzz(110);   // not that shelf
                host.StartCoroutine(host.Shake(s.rt));
                return;
            }
            s.filled = true; it.placed = true; placed++;
            s.art.texture = it.tex; s.art.color = Color.white;
            var fit = s.art.GetComponent<AspectRatioFitter>();
            if (fit != null && it.tex != null) fit.aspectRatio = it.tex.width / (float)it.tex.height;
            Stocked.Add(s.key);
            it.rt.gameObject.SetActive(false);
            selected = null;
            foreach (var i in items) i.bg.color = ItemBg;
            host.Tone(660, 990, 0.16f, 0.06f); Motion.Buzz(40);    // it sits on the shelf
            tipText.text = placed >= 6 ? "Every shelf is full." : new[] { "Nice!", "Just right.", "Well done.", "That fits." }[placed % 4];
            Refresh();
        }

        void Refresh()
        {
            countText.text = placed + " of 6 on the shelves";
        }

        // Test hook (editor tests): press START, put every product on its shelf, press DONE.
        public void TestStockAll()
        {
            started = true;
            foreach (var it in items)
                foreach (var s in slots)
                    if (!it.placed && !s.filled && it.cat == s.cat) { Place(it, s); break; }
        }
        public void TestAck() { ack = true; }

        /// <summary>After a story the customers have bought everything: the shelves are empty and the crate is full again.</summary>
        public void Empty()
        {
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                s.filled = false; Stocked.Remove(s.key);
                var tex = products[s.cat * 2 + i % 2];
                s.art.texture = tex; s.art.color = tex != null ? new Color(1f, 1f, 1f, 0.22f) : new Color(0.6f, 0.45f, 0.35f, 0.22f);
                var fit = s.art.GetComponent<AspectRatioFitter>();
                if (fit != null && tex != null) fit.aspectRatio = tex.width / (float)tex.height;
            }
            foreach (var it in items) { it.placed = false; it.rt.gameObject.SetActive(true); it.bg.color = ItemBg; }
            placed = 0; selected = null;
            Refresh();
        }

        static void Card(GameObject card, string title, string body, string button)
        {
            var tx = card.GetComponentsInChildren<Text>(true);
            if (tx.Length < 3) return;
            tx[0].text = title; tx[1].text = body; tx[2].text = button;
        }

        // ---------- flow ----------
        // mode: tutorial (the intro, your friend shows you) | free (during a story) | cabinet (the intro's cabinet)
        //       after (back to the store after a story: everything sold, fill it again)
        public IEnumerator Run(string mode)
        {
            if (Complete) yield break;
            tipText.text = mode == "tutorial"
                ? "Your friend shows you: put each product on the shelf with its name."
                : "Tap a product in the crate, then tap its shelf. Or drag it there.";
            started = false; ack = false;
            if (mode == "after")
            {
                Card(intro, "RESTOCK TIME", cabinet ? "The customers bought everything in the cabinet behind the counter. Fill it again before the next visitor."
                                                    : "The customers bought everything on your shelves. Fill them again before the next visitor.", "START");
                Card(done, "ALL STOCKED!", "The store is ready again. Let's see who comes in next.", "BACK TO THE STORE");
            }
            else if (cabinet)
            {
                Card(intro, "THE CABINET", "Now the cabinet behind you. Snacks, cakes and sweets: each on the shelf with its name.", "START");
                Card(done, "ALL STOCKED!", "Every shelf in the store is full. It looks like a real shop now.", "DONE");
            }
            else
            {
                // the intro (tutorial) goes on to the cabinet; later the customers are waiting
                Card(intro, "YOUR SHELVES", "New stock has arrived. Put each product on the shelf with its name.", "START");
                Card(done, "SHELVES FULL!", mode == "tutorial" ? "The shelves look lovely. Now the cabinet behind you." : "The shelves look lovely. Someone is waiting at the counter.",
                     mode == "tutorial" ? "NEXT" : "GREET THE CUSTOMER");
            }
            intro.SetActive(true);
            while (!started) yield return null;
            intro.SetActive(false);
            while (!Complete) yield return null;
            yield return host.Wait(0.6f);
            host.Tone(880, 1320, 0.5f, 0.08f); Motion.Buzz(350);
            done.SetActive(true);
            while (!ack) yield return null;
            done.SetActive(false);
        }
    }
}

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace StoryInStock
{
    /// <summary>
    /// Helping someone who cannot read the labels: their shopping list on the left, the shelves full of products.
    /// Tap each thing on the list; it is ticked off and goes to the counter. A wrong product says what it is instead.
    ///  @find Mr. Lin's list | Butter cookies, Dried mango, Nougat, Pineapple cake
    /// A product shows its picture from Resources/ShelfItems (by name, e.g. "crackers.png") or a drawn label.
    /// </summary>
    public class FindGame
    {
        public readonly GameObject root;
        readonly StoryGame host;
        readonly Text titleTx, listTx, listTx2, hintTx;
        readonly RectTransform shelf;
        readonly GameObject doneCard;
        readonly List<GameObject> made = new List<GameObject>();
        string tapped; bool ok;

        // extra products on the shelves, so there is something to look for (all of them have a picture)
        static readonly string[] Others = { "Butter cookies", "Dried mango", "Pineapple cake", "Nougat", "Sun cakes",
            "Bow lollipop", "Fish lollipop", "Lime lollipop", "Blue star lollipop", "Gold star lollipop", "Swirl lollipop", "Mint drops", "Strawberry drops" };
        // products whose picture has another file name
        static readonly Dictionary<string, string> Art = new Dictionary<string, string> {
            { "sun cakes", "ShelfItems/sun_cake" }, { "bow lollipop", "ShelfItems/lolly_bow" }, { "fish lollipop", "ShelfItems/lolly_fish" }, { "lime lollipop", "ShelfItems/lolly_green" },
            { "blue star lollipop", "ShelfItems/lolly_star_blue" }, { "gold star lollipop", "ShelfItems/lolly_star_gold" }, { "swirl lollipop", "ShelfItems/lolly_swirl" },
            { "mint drops", "Candy/Mint Drops" }, { "strawberry drops", "Candy/Strawberry Drops" } };
        static Texture2D ArtOf(string name) { string p; return Resources.Load<Texture2D>(Art.TryGetValue(Key(name), out p) ? p : "ShelfItems/" + Key(name).Replace(' ', '_')); }
        static readonly Color[] Tints = { UIKit.Hex("E7C9A0"), UIKit.Hex("BFD8E8"), UIKit.Hex("D9E7C3"), UIKit.Hex("EFC3C3"), UIKit.Hex("E3D3EE"), UIKit.Hex("F3E2A9") };

        public FindGame(StoryGame host, Transform parent)
        {
            this.host = host;
            var rt = UIKit.Node("Find", parent); UIKit.Stretch(rt);
            root = rt.gameObject;
            root.AddComponent<Image>().color = UIKit.Hex("EDE3D3");
            var paper = UIKit.Node("Paper", rt); UIKit.Stretch(paper);
            var pp = paper.gameObject.AddComponent<RawImage>(); pp.texture = Resources.Load<Texture2D>("Phone/phone_bg"); pp.raycastTarget = false;
            pp.enabled = pp.texture != null; pp.color = new Color(1f, 1f, 1f, 0.7f);

            // the old, folded shopping list
            var note = UIKit.Box("List", rt, UIKit.Hex("FFF3C4")); UIKit.Place(note.rectTransform, 50, 230, 980, 380); note.raycastTarget = false;
            note.rectTransform.localEulerAngles = new Vector3(0, 0, -0.8f);
            titleTx = UIKit.Label(note.transform, "Title", "", 46, UIKit.Smoke, FontStyle.Bold, TextAnchor.UpperLeft);
            UIKit.Place(titleTx.rectTransform, 40, 24, 900, 60);
            listTx = UIKit.Label(note.transform, "Items", "", 52, UIKit.Ink, FontStyle.Bold, TextAnchor.UpperLeft, true);
            UIKit.Place(listTx.rectTransform, 40, 90, 440, 280);
            listTx.supportRichText = true;
            listTx.resizeTextForBestFit = true; listTx.resizeTextMinSize = 30; listTx.resizeTextMaxSize = 52;
            listTx2 = UIKit.Label(note.transform, "Items2", "", 52, UIKit.Ink, FontStyle.Bold, TextAnchor.UpperLeft, true);
            UIKit.Place(listTx2.rectTransform, 500, 90, 440, 280);
            listTx2.supportRichText = true;
            listTx2.resizeTextForBestFit = true; listTx2.resizeTextMinSize = 30; listTx2.resizeTextMaxSize = 52;

            hintTx = UIKit.Label(rt, "Hint", "", 42, UIKit.Ink, FontStyle.Bold, TextAnchor.MiddleCenter, true);
            UIKit.Place(hintTx.rectTransform, 40, 625, 1000, 110);

            // the shelves
            var wood = UIKit.Box("Shelves", rt, UIKit.Hex("A9805A")); UIKit.Place(wood.rectTransform, 30, 750, 1020, 1130); wood.raycastTarget = false;
            shelf = UIKit.Node("Items", wood.transform); UIKit.Stretch(shelf);

            var dc = UIKit.Box("Done", rt, new Color(0f, 0f, 0f, 0.5f), false); UIKit.Stretch(dc.rectTransform);
            var card = UIKit.Box("Card", dc.transform, UIKit.Cream); UIKit.Place(card.rectTransform, 110, 700, 860, 480);
            var ct = UIKit.Label(card.transform, "T", "That's everything\non the list!", 64, UIKit.Ink, FontStyle.Bold, TextAnchor.MiddleCenter, true);
            UIKit.Place(ct.rectTransform, 30, 30, 800, 250);
            var b = UIKit.Btn(card.transform, "Ok", "TO THE COUNTER", UIKit.Leaf, Color.white, 52);
            UIKit.Place(b.GetComponent<RectTransform>(), 130, 310, 600, 130);
            b.onClick.AddListener(delegate { ok = true; });
            doneCard = dc.gameObject; doneCard.SetActive(false);
            root.SetActive(false);
        }

        /// <summary>For testing: taps the next thing on the list.</summary>
        public string TestNext = "";
        public void TestTap(string name) { tapped = name; }
        public void TestOk() { ok = true; }

        static string Key(string s) { return s.Trim().ToLowerInvariant(); }

        public IEnumerator Run(string title, string[] list)
        {
            root.SetActive(true); doneCard.SetActive(false); ok = false; tapped = null;
            foreach (var g in made) Object.Destroy(g);
            made.Clear();
            titleTx.text = string.IsNullOrEmpty(title) ? "THE LIST" : title.ToUpperInvariant();
            var want = new List<string>(list);
            var found = new HashSet<string>();
            // the products: everything on the list and some others, shuffled, 3 x 4 on the shelves
            var all = new List<string>(list);
            var rest = new List<string>(Others);
            while (all.Count < 12 && rest.Count > 0) { int i = Random.Range(0, rest.Count); if (!all.Exists(a => Key(a) == Key(rest[i]))) all.Add(rest[i]); rest.RemoveAt(i); }
            for (int i = all.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); var tmp = all[i]; all[i] = all[j]; all[j] = tmp; }
            var tiles = new Dictionary<string, RectTransform>();
            for (int i = 0; i < all.Count; i++)
            {
                string name = all[i];
                float x = 24f + (i % 3) * 330f, y = 24f + (i / 3) * 276f;
                var plank = UIKit.Box("Plank", shelf, UIKit.Hex("7A5638"), false); plank.raycastTarget = false;
                UIKit.Place(plank.rectTransform, 0, y + 236f, 1020, 22); made.Add(plank.gameObject);
                var b = UIKit.Btn(shelf, name, "", Tints[i % Tints.Length], UIKit.Ink, 10);
                var br = b.GetComponent<RectTransform>(); UIKit.Place(br, x, y, 310, 230);
                var pic = ArtOf(name);
                if (pic != null)
                {
                    var pn = UIKit.Node("Pic", br); UIKit.Stretch(pn); pn.offsetMin = new Vector2(16, 64); pn.offsetMax = new Vector2(-16, -8);
                    var ri = pn.gameObject.AddComponent<RawImage>(); ri.texture = pic; ri.raycastTarget = false;
                    var f = pn.gameObject.AddComponent<AspectRatioFitter>(); f.aspectMode = AspectRatioFitter.AspectMode.FitInParent; f.aspectRatio = pic.width / (float)pic.height;
                }
                // the label: tiny and faded, like the real ones he can't read
                // with a picture the name sits in its own strip under it, so bigger text (A+) never covers the picture
                var lab = UIKit.Label(br, "Name", name, pic != null ? 34 : 44, UIKit.Ink, FontStyle.Bold, TextAnchor.MiddleCenter, true);
                UIKit.Stretch(lab.rectTransform);
                if (pic != null)
                {
                    var strip = UIKit.Box("Strip", br, new Color(1f, 1f, 1f, 0.55f)); strip.raycastTarget = false;
                    var sr = strip.rectTransform; sr.anchorMin = new Vector2(0f, 0f); sr.anchorMax = new Vector2(1f, 0f); sr.pivot = new Vector2(0.5f, 0f);
                    sr.offsetMin = new Vector2(8, 6); sr.offsetMax = new Vector2(-8, 62);
                    strip.transform.SetSiblingIndex(lab.transform.GetSiblingIndex());
                    lab.rectTransform.anchorMin = new Vector2(0f, 0f); lab.rectTransform.anchorMax = new Vector2(1f, 0f);
                    lab.rectTransform.offsetMin = new Vector2(12, 6); lab.rectTransform.offsetMax = new Vector2(-12, 62);
                    lab.resizeTextForBestFit = true; lab.resizeTextMinSize = 20; lab.resizeTextMaxSize = 34;
                }
                else { lab.rectTransform.offsetMin = new Vector2(10, 8); lab.rectTransform.offsetMax = new Vector2(-10, -8); lab.resizeTextForBestFit = true; lab.resizeTextMinSize = 26; lab.resizeTextMaxSize = 44; }
                b.onClick.AddListener(delegate { if (!host.Paused) tapped = name; });
                tiles[Key(name)] = br; made.Add(b.gameObject);
            }

            hintTx.text = "Find everything on the list. Tap it on the shelves.";
            while (found.Count < want.Count)
            {
                TestNext = want.Find(w => !found.Contains(Key(w)));
                listTx.text = ListText(want, found, 0); listTx2.text = ListText(want, found, 1);
                tapped = null;
                while (tapped == null) yield return null;
                string k = Key(tapped);
                if (want.Exists(w => Key(w) == k) && !found.Contains(k))
                {
                    found.Add(k);
                    host.Tone(660f, 990f, 0.12f, 0.05f); Motion.Buzz(60);
                    hintTx.text = "Yes, " + tapped.ToLowerInvariant() + "!";
                    RectTransform tile;
                    if (tiles.TryGetValue(k, out tile)) host.StartCoroutine(Take(tile));
                }
                else if (found.Contains(k)) hintTx.text = "You already have that one.";
                else
                {
                    host.Tone(220f, 0f, 0.15f, 0.05f); Motion.Buzz(80);
                    hintTx.text = "That's " + (tapped.EndsWith("lollipop") ? "a " : "") + tapped.ToLowerInvariant() + ". Not on the list.";
                    RectTransform tile; if (tiles.TryGetValue(k, out tile)) host.StartCoroutine(host.Shake(tile));
                }
            }
            TestNext = "";
            listTx.text = ListText(want, found, 0); listTx2.text = ListText(want, found, 1);
            yield return host.Wait(0.8f);
            doneCard.SetActive(true); doneCard.transform.SetAsLastSibling();
            float shownAt = Time.unscaledTime;
            while (!ok && Time.unscaledTime - shownAt < 30f) yield return null;
            root.SetActive(false);
        }

        /// <summary>One column of the list (0 = left, 1 = right): the items take turns.</summary>
        static string ListText(List<string> want, HashSet<string> found, int column)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = column; i < want.Count; i += 2)
            {
                bool f = found.Contains(Key(want[i]));
                if (sb.Length > 0) sb.Append("\n");
                sb.Append(f ? "<color=#2FB232>" + want[i] + " - got it</color>" : want[i]);
            }
            return sb.ToString();
        }

        IEnumerator Take(RectTransform tile)
        {
            var start = tile.localScale;
            for (float t = 0f; t < 0.35f; t += Time.unscaledDeltaTime)
            {
                float k = t / 0.35f;
                tile.localScale = start * (1f + Mathf.Sin(k * Mathf.PI) * 0.12f);
                yield return null;
            }
            var cg = tile.gameObject.AddComponent<CanvasGroup>(); cg.alpha = 0.35f; cg.interactable = false;
            tile.localScale = start;
        }
    }
}

using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace StoryInStock
{
    /// <summary>
    /// The fishing game (Austin's boat). Swing the phone forward to cast the line (or tap CAST), wait for the
    /// rumble, then pull the phone back (or tap PULL) before the fish gets away.
    /// Easy: one fish, plenty of time to pull. Medium: two fish, less time.
    /// </summary>
    public class FishGame
    {
        public readonly GameObject root;
        readonly StoryGame host;
        readonly Text info, count, actionTx;
        readonly Button action;
        readonly Image actionBg;
        readonly RectTransform bobber, line, catchCard, sea;
        bool pressed;

        public FishGame(StoryGame host, Transform parent)
        {
            this.host = host;
            var rt = UIKit.Node("Fishing", parent); UIKit.Stretch(rt);
            root = rt.gameObject;
            root.AddComponent<Image>().color = UIKit.Hex("DCE8EC"); // sky

            // the sea, the far shore and the boat's edge
            var shore = UIKit.Box("Shore", rt, UIKit.Hex("9DB5A0"), false); UIKit.Place(shore.rectTransform, 0, 690, 1080, 40);
            var seaImg = UIKit.Box("Sea", rt, UIKit.Hex("5E93A8"), false); UIKit.Place(seaImg.rectTransform, 0, 730, 1080, 900);
            sea = seaImg.rectTransform;
            for (int i = 0; i < 6; i++)
            {
                var wave = UIKit.Box("Wave" + i, rt, new Color(1f, 1f, 1f, 0.18f));
                UIKit.Place(wave.rectTransform, 60 + (i % 3) * 330, 800 + i * 120, 220, 10); wave.raycastTarget = false;
            }
            var boat = UIKit.Box("Boat", rt, UIKit.Hex("8A5A3C"), false); UIKit.Place(boat.rectTransform, 0, 1560, 1080, 360);
            var boatName = UIKit.Label(boat.transform, "Name", "THE QUEENSTOWN", 40, new Color(1f, 0.93f, 0.8f));
            UIKit.Place(boatName.rectTransform, 0, 20, 1080, 56);

            // the line and the float
            line = UIKit.Box("Line", rt, new Color(0.15f, 0.12f, 0.1f, 0.8f), false).rectTransform;
            line.anchorMin = line.anchorMax = new Vector2(0f, 1f); line.pivot = new Vector2(0.5f, 0f);
            var bob = UIKit.Dot("Float", rt, UIKit.Alarm);
            bobber = bob.rectTransform; bobber.anchorMin = bobber.anchorMax = new Vector2(0f, 1f); bobber.pivot = new Vector2(0.5f, 0.5f);
            bobber.sizeDelta = new Vector2(56, 56);
            var top = UIKit.Dot("Top", bob.transform, Color.white); top.rectTransform.sizeDelta = new Vector2(30, 30);
            top.rectTransform.anchoredPosition = new Vector2(0, 12);

            // heading and the one instruction, large and plain
            var head = UIKit.Box("Heading", rt, new Color(1f, 0.98f, 0.93f, 0.95f));
            UIKit.Place(head.rectTransform, 40, 200, 1000, 320); head.raycastTarget = false; // below the A+ / VO / speed buttons
            var title = UIKit.Label(head.transform, "Title", "FISHING", 64, UIKit.Ink);
            UIKit.Place(title.rectTransform, 20, 10, 960, 80);
            count = UIKit.Label(head.transform, "Count", "", 40, UIKit.Hex("2F5F73"));
            UIKit.Place(count.rectTransform, 20, 88, 960, 50);
            info = UIKit.Label(head.transform, "Info", "", 40, UIKit.Ink, FontStyle.Normal, TextAnchor.MiddleCenter, true);
            UIKit.Place(info.rectTransform, 24, 140, 952, 170);
            info.resizeTextForBestFit = true; info.resizeTextMinSize = 28; info.resizeTextMaxSize = 40; info.verticalOverflow = VerticalWrapMode.Truncate;

            action = UIKit.Btn(rt, "Action", "CAST", UIKit.Sun, UIKit.Ink, 72);
            UIKit.Place(action.GetComponent<RectTransform>(), 190, 1660, 700, 200);
            actionBg = action.GetComponent<Image>();
            actionTx = UIKit.LabelOf(action);
            action.onClick.AddListener(delegate { if (!host.Paused) pressed = true; });

            // the catch
            var card = UIKit.Box("Catch", rt, UIKit.Cream);
            UIKit.Place(card.rectTransform, 140, 560, 800, 620);
            catchCard = card.rectTransform;
            var ct = UIKit.Label(card.transform, "T", "YOU CAUGHT A FISH!", 56, UIKit.Ink);
            UIKit.Place(ct.rectTransform, 20, 40, 760, 90);
            var fish = DrawFish(card.transform, 520, 240, UIKit.Hex("6FA3B8"));
            fish.anchoredPosition = new Vector2(0, -60);
            catchCard.gameObject.SetActive(false);
            root.SetActive(false);
        }

        /// <summary>A simple painted-looking fish made of shapes (until fish art is added).</summary>
        public static RectTransform DrawFish(Transform parent, float w, float h, Color col)
        {
            var f = UIKit.Node("Fish", parent);
            f.anchorMin = f.anchorMax = f.pivot = new Vector2(0.5f, 0.5f); f.sizeDelta = new Vector2(w, h);
            var tail = UIKit.Node("Tail", f); tail.anchorMin = tail.anchorMax = tail.pivot = new Vector2(0.5f, 0.5f);
            tail.sizeDelta = new Vector2(h * 0.9f, h * 0.9f); tail.anchoredPosition = new Vector2(w * 0.38f, 0); tail.localEulerAngles = new Vector3(0, 0, 90);
            var ti = tail.gameObject.AddComponent<Image>(); ti.sprite = UIKit.Tri(); ti.color = col * 0.85f; ti.raycastTarget = false;
            var body = UIKit.Dot("Body", f, col); body.raycastTarget = false;
            body.rectTransform.sizeDelta = new Vector2(w * 0.78f, h); body.rectTransform.anchoredPosition = new Vector2(-w * 0.08f, 0);
            var belly = UIKit.Dot("Belly", body.transform, new Color(1f, 1f, 1f, 0.35f)); belly.raycastTarget = false;
            belly.rectTransform.sizeDelta = new Vector2(w * 0.6f, h * 0.4f); belly.rectTransform.anchoredPosition = new Vector2(0, -h * 0.2f);
            var eye = UIKit.Dot("Eye", body.transform, UIKit.Ink); eye.raycastTarget = false;
            eye.rectTransform.sizeDelta = new Vector2(h * 0.14f, h * 0.14f); eye.rectTransform.anchoredPosition = new Vector2(-w * 0.26f, h * 0.12f);
            return f;
        }

        void SetAction(string word, bool live, Color col)
        {
            actionTx.text = word; action.interactable = live;
            actionBg.color = live ? col : new Color(1f, 1f, 1f, 0.55f);
            action.transform.localScale = Vector3.one;
        }

        void Float(Vector2 pos)
        {
            bobber.anchoredPosition = new Vector2(pos.x, -pos.y);
            var rod = new Vector2(540f, 1560f); // where the line leaves the boat
            var d = pos - rod;
            line.anchoredPosition = new Vector2(rod.x, -rod.y);
            line.sizeDelta = new Vector2(5f, d.magnitude);
            line.localEulerAngles = new Vector3(0, 0, Mathf.Atan2(-d.x, -d.y) * Mathf.Rad2Deg);
        }

        /// <summary>Waits until CAST/PULL is tapped or the phone is swung (or the time runs out). True if it happened.</summary>
        IEnumerator WaitAct(float seconds, float strength, System.Action<bool> done, System.Action<float> each = null)
        {
            pressed = false; float t = 0f;
            Motion.Jolt(99f); // reset
            while (t < seconds)
            {
                if (!host.Paused)
                {
                    t += Time.unscaledDeltaTime;
                    if (each != null) each(t);
                    if (pressed || Motion.Jolt(strength)) { done(true); yield break; }
                }
                yield return null;
            }
            done(false);
        }

        public IEnumerator Run(string mode)
        {
            bool medium = mode == "medium" || mode == "hard";
            int need = medium ? 2 : 1, caught = 0;
            float pullTime = medium ? 1.8f : 3.5f, castStrength = medium ? 1.3f : 0.9f;
            Motion.Begin();
            root.SetActive(true); catchCard.gameObject.SetActive(false);
            var rest = new Vector2(540f, 1500f);
            while (caught < need)
            {
                count.text = "Fish caught: " + caught + " of " + need;
                // 1. cast
                Float(rest);
                info.text = Motion.Available ? "Swing your phone forward, like throwing a line.\nOr tap CAST." : "Tap CAST to throw your line.";
                SetAction("CAST", true, UIKit.Sun);
                bool ok = false;
                while (!ok) yield return WaitAct(9999f, castStrength, r => ok = r);
                host.Tone(520f, 300f, 0.25f, 0.05f);
                var spot = new Vector2(Random.Range(300f, 780f), Random.Range(900f, 1150f));
                for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime * 1.6f)
                {
                    var p = Vector2.Lerp(rest, spot, t); p.y -= Mathf.Sin(t * Mathf.PI) * 500f;
                    Float(p); yield return null;
                }
                Float(spot);
                // 2. wait for a bite
                info.text = "Hold still and wait...\nYou will feel the phone rumble.";
                SetAction("WAIT...", false, UIKit.Sun);
                float wait = Random.Range(2.5f, 5.5f);
                for (float t = 0f; t < wait; t += host.Paused ? 0f : Time.unscaledDeltaTime)
                {
                    Float(spot + new Vector2(0, Mathf.Sin(t * 2.2f) * 8f)); yield return null;
                }
                // 3. the bite: pull in time
                Motion.Buzz(); host.Tone(180f, 140f, 0.35f, 0.08f);
                host.StartCoroutine(host.Shake(sea));
                info.text = "It's hooked! Pull your phone back towards you.\nOr tap PULL!";
                SetAction("PULL!", true, UIKit.Leaf);
                bool pulled = false;
                yield return WaitAct(pullTime, castStrength, r => pulled = r, t =>
                {
                    Float(spot + new Vector2(Mathf.Sin(t * 30f) * 6f, 26f + Mathf.Sin(t * 9f) * 10f));
                    action.transform.localScale = Vector3.one * (1f + Mathf.Sin(t * 10f) * 0.05f);
                });
                if (!pulled)
                {
                    info.text = "It got away! Don't worry, try again.";
                    host.Tone(300f, 200f, 0.3f, 0.05f);
                    SetAction("...", false, UIKit.Sun);
                    yield return host.Wait(1.8f);
                    continue;
                }
                // 4. the catch
                for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime * 2f) { Float(Vector2.Lerp(spot, rest, t)); yield return null; }
                caught++;
                Motion.Buzz(); host.Tone(660f, 990f, 0.3f, 0.07f);
                count.text = "Fish caught: " + caught + " of " + need;
                catchCard.gameObject.SetActive(true);
                SetAction("...", false, UIKit.Sun);
                yield return host.Wait(2.2f);
                catchCard.gameObject.SetActive(false);
            }
            root.SetActive(false);
        }
    }
}

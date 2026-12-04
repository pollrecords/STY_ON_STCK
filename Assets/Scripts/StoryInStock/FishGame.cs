using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace StoryInStock
{
    /// <summary>
    /// The fishing game (Austin's boat), played with the arm:
    ///  1. CAST: hold the phone and stretch the arm out long and slowly (the throw meter fills), or throw quickly.
    ///     Either way casts. Tapping CAST also works.
    ///  2. WAIT: nibbles (small ticks), then the fish bites: a strong rumble.
    ///  3. PULL: pull the arm back towards you (or tap PULL) before it gets away.
    ///  4. The fish lands: another strong rumble.
    /// Easy: one fish, a short stretch, plenty of time to pull. Medium: two fish, a longer stretch, less time.
    /// </summary>
    public class FishGame
    {
        // how far the arm must travel to cast and to pull (metres, estimated by the phone), and how hard a quick throw is
        public static float StretchEasy = 0.45f, StretchMedium = 0.7f, PullStretch = 0.25f, QuickThrow = 13f;

        public readonly GameObject root;
        readonly StoryGame host;
        readonly Text info, count, actionTx, meterTx;
        readonly Button action;
        readonly Image actionBg, meterFill;
        readonly GameObject meter;
        readonly RectTransform bobber, line, catchCard, sea, rod;
        readonly ArmMotion arm = new ArmMotion();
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

            // the rod (tilts back while you stretch, flicks forward on the cast)
            rod = UIKit.Box("Rod", rt, UIKit.Hex("3B2A20"), false).rectTransform;
            rod.anchorMin = rod.anchorMax = new Vector2(0f, 1f); rod.pivot = new Vector2(0.5f, 0f);
            rod.anchoredPosition = new Vector2(540f, -1600f); rod.sizeDelta = new Vector2(14f, 420f);

            // the line and the float
            line = UIKit.Box("Line", rt, new Color(0.15f, 0.12f, 0.1f, 0.8f), false).rectTransform;
            line.anchorMin = line.anchorMax = new Vector2(0f, 1f); line.pivot = new Vector2(0.5f, 0f);
            var bob = UIKit.Dot("Float", rt, UIKit.Alarm);
            bobber = bob.rectTransform; bobber.anchorMin = bobber.anchorMax = new Vector2(0f, 1f); bobber.pivot = new Vector2(0.5f, 0.5f);
            bobber.sizeDelta = new Vector2(56, 56);
            var top = UIKit.Dot("Top", bob.transform, Color.white); top.rectTransform.sizeDelta = new Vector2(30, 30);
            top.rectTransform.anchoredPosition = new Vector2(0, 12);

            // heading and the one instruction, large and plain (below the A+ / VO / speed buttons)
            var head = UIKit.Box("Heading", rt, new Color(1f, 0.98f, 0.93f, 0.95f));
            UIKit.Place(head.rectTransform, 40, 200, 1000, 320); head.raycastTarget = false;
            var title = UIKit.Label(head.transform, "Title", "FISHING", 64, UIKit.Ink);
            UIKit.Place(title.rectTransform, 20, 10, 960, 80);
            count = UIKit.Label(head.transform, "Count", "", 40, UIKit.Hex("2F5F73"));
            UIKit.Place(count.rectTransform, 20, 88, 960, 50);
            info = UIKit.Label(head.transform, "Info", "", 40, UIKit.Ink, FontStyle.Normal, TextAnchor.MiddleCenter, true);
            UIKit.Place(info.rectTransform, 24, 140, 952, 170);

            // the throw meter: fills as the arm stretches out
            var m = UIKit.Box("Meter", rt, new Color(1f, 0.98f, 0.93f, 0.9f));
            UIKit.Place(m.rectTransform, 140, 560, 800, 110); m.raycastTarget = false;
            meter = m.gameObject;
            var track = UIKit.Box("Track", m.transform, UIKit.Hex("D9CBB8"));
            UIKit.Place(track.rectTransform, 24, 58, 752, 34); track.raycastTarget = false;
            meterFill = UIKit.Box("Fill", track.transform, UIKit.Leaf);
            UIKit.Stretch(meterFill.rectTransform); meterFill.raycastTarget = false;
            meterFill.type = Image.Type.Filled; meterFill.fillMethod = Image.FillMethod.Horizontal; meterFill.fillAmount = 0f;
            meterTx = UIKit.Label(m.transform, "T", "THROW", 34, UIKit.Ink);
            UIKit.Place(meterTx.rectTransform, 0, 6, 800, 48);
            meter.SetActive(false);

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
            var tip = new Vector2(540f, 1600f) + (Vector2)(Quaternion.Euler(0, 0, -rod.localEulerAngles.z) * new Vector2(0f, -420f));
            var d = pos - tip;
            line.anchoredPosition = new Vector2(tip.x, -tip.y);
            line.sizeDelta = new Vector2(5f, d.magnitude);
            line.localEulerAngles = new Vector3(0, 0, Mathf.Atan2(-d.x, -d.y) * Mathf.Rad2Deg);
        }

        void Rod(float lean) { rod.localEulerAngles = new Vector3(0, 0, lean); }

        IEnumerator Message(string text, float seconds)
        {
            info.text = text;
            yield return host.Wait(seconds);
        }

        public IEnumerator Run(string mode)
        {
            bool medium = mode == "medium" || mode == "hard";
            int need = medium ? 2 : 1, caught = 0;
            float stretch = medium ? StretchMedium : StretchEasy;
            float pullTime = medium ? 2.2f : 4f;
            Motion.Begin();
            root.SetActive(true); catchCard.gameObject.SetActive(false);
            var rest = new Vector2(540f, 1180f);
            Rod(0f);
            while (caught < need)
            {
                count.text = "Fish caught: " + caught + " of " + need;
                Float(rest);

                // 1. CAST: stretch the arm out long and slowly (or throw quickly)
                bool motion = Motion.Available;
                info.text = motion
                    ? "Hold the phone and stretch your arm out, long and slow, like throwing a line.\nA quick throw works too."
                    : "Tap CAST to throw your line.";
                SetAction("CAST", true, UIKit.Sun);
                meter.SetActive(motion); meterFill.fillAmount = 0f; meterTx.text = "STRETCH OUT";
                arm.Reset(); pressed = false;
                float power = 0.6f, still = 0f;
                while (true)
                {
                    if (!host.Paused)
                    {
                        float dt = Time.unscaledDeltaTime;
                        arm.Tick(dt);
                        float fill = Mathf.Clamp01(arm.Travel / stretch);
                        meterFill.fillAmount = Mathf.Lerp(meterFill.fillAmount, fill, dt * 10f);
                        Rod(-fill * 35f);
                        // a stretch that stops half way slowly runs out, so start again calmly
                        still = arm.Speed < 0.05f ? still + dt : 0f;
                        if (still > 1.2f && fill < 1f) arm.Reset();
                        if (fill > 0.15f && fill < 1f) meterTx.text = "KEEP GOING...";
                        if (pressed) { power = 0.6f; break; }
                        if (fill >= 1f) { power = 1f; break; }
                        if (arm.Peak >= QuickThrow) { power = 0.9f; break; }
                    }
                    yield return null;
                }
                meterFill.fillAmount = 1f; meterTx.text = "THROW!";
                host.Tone(520f, 300f, 0.25f, 0.05f);
                Motion.Buzz(false);
                var spot = new Vector2(Random.Range(320f, 760f), Mathf.Lerp(1100f, 860f, power));
                for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime * 1.5f)
                {
                    Rod(Mathf.Lerp(-35f, 20f, Mathf.Min(1f, t * 3f)));
                    var p = Vector2.Lerp(rest, spot, t); p.y -= Mathf.Sin(t * Mathf.PI) * 450f;
                    Float(p); yield return null;
                }
                Rod(10f); Float(spot);
                meter.SetActive(false);

                // 2. WAIT: a few nibbles, then the bite
                info.text = "Hold still and wait...\nYou will feel the phone rumble.";
                SetAction("WAIT...", false, UIKit.Sun);
                float wait = Random.Range(3f, 6f);
                int nibbles = Random.Range(1, 3);
                for (float t = 0f; t < wait; t += host.Paused ? 0f : Time.unscaledDeltaTime)
                {
                    float bob = Mathf.Sin(t * 2.2f) * 8f;
                    // a nibble: a tiny dip and tick before the real bite
                    if (nibbles > 0 && t > wait * (0.35f + 0.25f * (2 - nibbles)))
                    {
                        nibbles--; Motion.Buzz(false); host.Tone(300f, 280f, 0.05f, 0.03f);
                        for (float n = 0f; n < 0.25f; n += Time.unscaledDeltaTime) { Float(spot + new Vector2(0, 14f)); yield return null; }
                    }
                    Float(spot + new Vector2(0, bob)); yield return null;
                }

                // 3. THE BITE: strong rumble, pull the arm back in time
                Motion.Buzz(true); host.Tone(180f, 140f, 0.35f, 0.08f);
                host.StartCoroutine(host.Shake(sea));
                info.text = motion ? "It's hooked! Pull your arm back towards you.\nOr tap PULL!" : "It's hooked! Tap PULL!";
                SetAction("PULL!", true, UIKit.Leaf);
                arm.Reset(); pressed = false;
                bool pulled = false;
                for (float t = 0f; t < pullTime; t += host.Paused ? 0f : Time.unscaledDeltaTime)
                {
                    if (!host.Paused)
                    {
                        arm.Tick(Time.unscaledDeltaTime);
                        if (pressed || arm.Travel >= PullStretch || arm.Peak >= QuickThrow * 0.8f) { pulled = true; break; }
                    }
                    Float(spot + new Vector2(Mathf.Sin(t * 30f) * 6f, 26f + Mathf.Sin(t * 9f) * 10f));
                    Rod(10f + Mathf.Sin(t * 25f) * 4f);
                    action.transform.localScale = Vector3.one * (1f + Mathf.Sin(t * 10f) * 0.05f);
                    yield return null;
                }
                if (!pulled)
                {
                    SetAction("...", false, UIKit.Sun);
                    host.Tone(300f, 200f, 0.3f, 0.05f);
                    yield return Message("It got away! Don't worry, try again.", 2f);
                    continue;
                }

                // 4. THE CATCH
                for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime * 1.6f)
                {
                    Rod(Mathf.Lerp(10f, -30f, t)); Float(Vector2.Lerp(spot, rest, t)); yield return null;
                }
                caught++;
                Motion.Buzz(true); host.Tone(660f, 990f, 0.3f, 0.07f);
                count.text = "Fish caught: " + caught + " of " + need;
                catchCard.gameObject.SetActive(true);
                SetAction("...", false, UIKit.Sun);
                yield return host.Wait(2.4f);
                catchCard.gameObject.SetActive(false);
                Rod(0f);
            }
            root.SetActive(false);
        }
    }
}

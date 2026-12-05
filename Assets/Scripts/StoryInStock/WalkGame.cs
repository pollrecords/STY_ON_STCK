using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace StoryInStock
{
    /// <summary>
    /// Taking Snow home (@walk easy|hard), from the MAP design:
    ///  - Hold the phone and WALK ON THE SPOT: every step brings you closer (the big number counts down).
    ///  - At a corner the arrow turns: TURN YOUR BODY that way until the arrow points straight up again.
    ///  - Snow (top left) meows along the way. The MAP drawer at the bottom slides up to show the route.
    ///  EASY = the longer way with 2 corners. HARD = the shorter way with 4 corners and some stairs (lift your knees).
    ///  No motion sensors (or the player prefers): tap STEP and TURN instead.
    /// Exercise: walking rhythm, turning the body, and following directions.
    /// </summary>
    public class WalkGame
    {
        // how strong a step must be (m/s2 up and down), on stairs, and the shortest time between two steps
        public static float StepStrength = 1.1f, StairStrength = 2.2f, StepGap = 0.3f;
        /// <summary>Metres of the walk for each step, and how far the body must turn at a corner (degrees).</summary>
        public static float MetresPerStep = 10f, TurnNeeded = 60f;

        public readonly GameObject root;
        readonly StoryGame host;
        readonly Text distTx, fromTx, meowTx, hintTx, resultTx;
        readonly RectTransform arrow, drawer, mapArea, marker, meowBox, snowPic;
        readonly GameObject results, stepBtn, turnBtn;
        readonly List<GameObject> routeBits = new List<GameObject>();
        readonly Image pin;
        bool mapOpen, stepTap, turnTap, resultsOk;
        float drawerY = ClosedY;
        const float ClosedY = 1745f, OpenY = 860f, MapTop = 170f;
        static readonly Color Sand = UIKit.Hex("C6B7A2"), Road = UIKit.Hex("C1C7CF"), Block = UIKit.Hex("F6F7F9"), Park = UIKit.Hex("9FE6B4");

        // the town on the map: roads every 200 (x) and at these heights (y), in a 1000 x 1000 square
        static readonly float[] RoadX = { 200f, 400f, 600f, 800f }, RoadY = { 150f, 400f, 650f, 880f };
        static readonly Vector2[] EasyWay = { new Vector2(200, 880), new Vector2(200, 400), new Vector2(800, 400), new Vector2(800, 150) };
        static readonly Vector2[] HardWay = { new Vector2(200, 880), new Vector2(200, 650), new Vector2(400, 650), new Vector2(400, 400), new Vector2(600, 400), new Vector2(600, 150) };

        public WalkGame(StoryGame host, Transform parent)
        {
            this.host = host;
            var rt = UIKit.Node("Walk", parent); UIKit.Stretch(rt);
            root = rt.gameObject;
            root.AddComponent<Image>().color = Sand;

            // Snow and her MEOW
            var frame = UIKit.Box("Snow", rt, Color.white, false); UIKit.Place(frame.rectTransform, 64, 230, 205, 205); frame.raycastTarget = false;
            var pic = UIKit.Node("Pic", frame.transform); UIKit.Stretch(pic); pic.offsetMin = new Vector2(8, 8); pic.offsetMax = new Vector2(-8, -8);
            var pi = pic.gameObject.AddComponent<RawImage>(); pi.texture = Resources.Load<Texture2D>("Walk/snow"); pi.raycastTarget = false;
            if (pi.texture != null) { var f = pic.gameObject.AddComponent<AspectRatioFitter>(); f.aspectMode = AspectRatioFitter.AspectMode.FitInParent; f.aspectRatio = pi.texture.width / (float)pi.texture.height; }
            snowPic = frame.rectTransform;
            var mb = UIKit.Box("Meow", rt, UIKit.Hex("DDD4C6")); UIKit.Place(mb.rectTransform, 314, 256, 372, 156); mb.raycastTarget = false;
            meowBox = mb.rectTransform;
            meowTx = UIKit.Label(mb.transform, "T", "MEOW!", 76, UIKit.Ink, FontStyle.Normal); UIKit.Stretch(meowTx.rectTransform);

            // the one instruction, plain and large
            hintTx = UIKit.Label(rt, "Hint", "", 46, UIKit.Ink, FontStyle.Bold, TextAnchor.MiddleLeft, true);
            UIKit.Place(hintTx.rectTransform, 56, 450, 610, 240);

            // the big arrow (points the way: straight up = keep walking)
            arrow = UIKit.Node("Arrow", rt);
            arrow.anchorMin = arrow.anchorMax = new Vector2(0f, 1f); arrow.pivot = new Vector2(0.5f, 0.5f);
            arrow.anchoredPosition = new Vector2(540f, -1060f); arrow.sizeDelta = new Vector2(470f, 470f);
            var ai = arrow.gameObject.AddComponent<RawImage>(); ai.texture = Resources.Load<Texture2D>("UI/icon_compass"); ai.raycastTarget = false;
            var dot = UIKit.Dot("Dot", arrow, UIKit.Hex("F6F7F9")); dot.rectTransform.sizeDelta = new Vector2(120, 120); dot.raycastTarget = false;

            // the distance, as in the design: "500 M.  From the Park"
            distTx = UIKit.Label(rt, "Dist", "", 230, Color.white, FontStyle.Bold, TextAnchor.LowerLeft);
            UIKit.Place(distTx.rectTransform, 56, 1330, 1000, 290);
            fromTx = UIKit.Label(rt, "From", "", 90, UIKit.Ink, FontStyle.Bold, TextAnchor.UpperLeft);
            UIKit.Place(fromTx.rectTransform, 62, 1610, 1000, 120);

            // STEP / TURN for those who tap instead of moving
            var sb = UIKit.Btn(rt, "Step", "STEP", UIKit.Hex("F6F7F9"), UIKit.Ink, 56);
            UIKit.Place(sb.GetComponent<RectTransform>(), 690, 470, 340, 150);
            sb.onClick.AddListener(delegate { if (!host.Paused) stepTap = true; });
            stepBtn = sb.gameObject;
            var tb = UIKit.Btn(rt, "Turn", "TURN", UIKit.Sun, UIKit.Ink, 56);
            UIKit.Place(tb.GetComponent<RectTransform>(), 690, 470, 340, 150);
            tb.onClick.AddListener(delegate { if (!host.Paused) turnTap = true; });
            turnBtn = tb.gameObject;

            // the MAP drawer
            var dr = UIKit.Box("MapDrawer", rt, Road, false);
            drawer = dr.rectTransform; UIKit.Place(drawer, 0, ClosedY, 1080, 1920f - OpenY);
            var head = UIKit.Btn(drawer, "Head", "", new Color(1f, 1f, 1f, 0f), UIKit.Ink, 10);
            UIKit.Place(head.GetComponent<RectTransform>(), 0, 0, 1080, MapTop);
            head.onClick.AddListener(delegate { mapOpen = !mapOpen; });
            head.gameObject.AddComponent<DrawerDrag>().game = this;
            var handle = UIKit.Box("Handle", drawer, UIKit.Hex("F6F7F9")); UIKit.Place(handle.rectTransform, 472, 28, 136, 32); handle.raycastTarget = false;
            var mt = UIKit.Label(drawer, "MapTitle", "MAP", 110, UIKit.Hex("5E6266"), FontStyle.Normal); UIKit.Place(mt.rectTransform, 0, 52, 1080, 120);
            mapArea = UIKit.Node("Map", drawer); UIKit.Place(mapArea, 28, MapTop + 10, 1024, 1920f - OpenY - MapTop - 30);
            BuildTown();
            pin = UIKit.Dot("Pin", mapArea, UIKit.Hex("DD0A0A")); pin.raycastTarget = false;
            var stick = UIKit.Box("Stick", pin.transform, Color.black, false); stick.raycastTarget = false;
            stick.rectTransform.anchorMin = stick.rectTransform.anchorMax = new Vector2(0.5f, 0f); stick.rectTransform.pivot = new Vector2(0.5f, 1f);
            stick.rectTransform.sizeDelta = new Vector2(7, 60); stick.rectTransform.anchoredPosition = new Vector2(0, 6);
            stick.transform.SetAsFirstSibling();
            marker = UIKit.Node("You", mapArea); marker.anchorMin = marker.anchorMax = new Vector2(0f, 1f); marker.pivot = new Vector2(0.5f, 0.5f); marker.sizeDelta = new Vector2(96, 96);
            var mi = marker.gameObject.AddComponent<RawImage>(); mi.texture = Resources.Load<Texture2D>("UI/icon_compass"); mi.raycastTarget = false;

            // results
            var res = UIKit.Box("Results", rt, new Color(0f, 0f, 0f, 0.55f), false); UIKit.Stretch(res.rectTransform);
            results = res.gameObject;
            var card = UIKit.Box("Card", res.transform, UIKit.Cream); UIKit.Place(card.rectTransform, 90, 520, 900, 760);
            var rtt = UIKit.Label(card.transform, "Title", "WE MADE IT!", 78, UIKit.Ink); UIKit.Place(rtt.rectTransform, 0, 40, 900, 110);
            resultTx = UIKit.Label(card.transform, "Body", "", 46, UIKit.Ink, FontStyle.Normal, TextAnchor.UpperCenter, true);
            UIKit.Place(resultTx.rectTransform, 50, 170, 800, 400);
            var ok = UIKit.Btn(card.transform, "Ok", "DONE", UIKit.Leaf, Color.white, 60);
            UIKit.Place(ok.GetComponent<RectTransform>(), 200, 600, 500, 130);
            ok.onClick.AddListener(delegate { resultsOk = true; });
            results.SetActive(false);
            root.SetActive(false);
        }

        // ---------- the map ----------
        Vector2 M(Vector2 p) { var s = mapArea.sizeDelta; return new Vector2(p.x / 1000f * s.x, -p.y / 1000f * s.y); }

        RectTransform Bar(string name, Transform parent, Vector2 a, Vector2 b, float width, Color col)
        {
            var img = UIKit.Box(name, parent, col, false); img.raycastTarget = false;
            var r = img.rectTransform; r.anchorMin = r.anchorMax = new Vector2(0f, 1f); r.pivot = new Vector2(0.5f, 0.5f);
            Vector2 pa = M(a), pb = M(b), d = pb - pa;
            r.anchoredPosition = (pa + pb) * 0.5f; r.sizeDelta = new Vector2(d.magnitude + width, width);
            r.localEulerAngles = new Vector3(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            return r;
        }

        void BuildTown()
        {
            var bg = UIKit.Box("Town", mapArea, Road, false); UIKit.Stretch(bg.rectTransform); bg.raycastTarget = false;
            // white blocks between the roads, the park in green
            float[] xs = { 0f, 200f, 400f, 600f, 800f, 1000f }, ys = { 0f, 150f, 400f, 650f, 880f, 1000f };
            for (int i = 0; i < xs.Length - 1; i++)
                for (int j = 0; j < ys.Length - 1; j++)
                {
                    float x0 = xs[i] + (i == 0 ? 0f : 20f), x1 = xs[i + 1] - (i == xs.Length - 2 ? 0f : 20f);
                    float y0 = ys[j] + (j == 0 ? 0f : 20f), y1 = ys[j + 1] - (j == ys.Length - 2 ? 0f : 20f);
                    bool park = i == 3 && j == 1;
                    var blk = UIKit.Box("Block", mapArea, park ? Park : Block, false); blk.raycastTarget = false;
                    var a = M(new Vector2(x0, y0)); var b = M(new Vector2(x1, y1));
                    UIKit.Place(blk.rectTransform, a.x, -a.y, b.x - a.x, a.y - b.y);
                }
        }

        void DrawRoute(Vector2[] way)
        {
            foreach (var g in routeBits) Object.Destroy(g);
            routeBits.Clear();
            for (int i = 0; i < way.Length - 1; i++) routeBits.Add(Bar("Route", mapArea, way[i], way[i + 1], 14f, UIKit.Hex("3B342C")).gameObject);
            var end = M(way[way.Length - 1]);
            pin.rectTransform.anchorMin = pin.rectTransform.anchorMax = new Vector2(0f, 1f); pin.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            pin.rectTransform.sizeDelta = new Vector2(64, 64); pin.rectTransform.anchoredPosition = end + new Vector2(0, 60);
            pin.transform.SetAsLastSibling(); marker.SetAsLastSibling();
        }

        static float Length(Vector2[] way) { float l = 0f; for (int i = 0; i < way.Length - 1; i++) l += Vector2.Distance(way[i], way[i + 1]); return l; }

        /// <summary>Where along the way, and which leg, after 'd' map units.</summary>
        static Vector2 Along(Vector2[] way, float d, out int leg)
        {
            for (leg = 0; leg < way.Length - 1; leg++)
            {
                float l = Vector2.Distance(way[leg], way[leg + 1]);
                if (d <= l) return Vector2.Lerp(way[leg], way[leg + 1], d / Mathf.Max(1f, l));
                d -= l;
            }
            leg = way.Length - 2; return way[way.Length - 1];
        }

        /// <summary>+1 = the next corner turns left, -1 = right (the map's y goes down).</summary>
        static int TurnAt(Vector2[] way, int corner)
        {
            Vector2 a = way[corner] - way[corner - 1], b = way[corner + 1] - way[corner];
            float cross = a.x * (-b.y) - (-a.y) * b.x; // in "y up" space
            return cross > 0f ? 1 : -1;
        }

        /// <summary>For testing in the editor: one tap on STEP (or TURN at a corner). True once the results show.</summary>
        public bool TestTap() { if (turnBtn.activeSelf) turnTap = true; else stepTap = true; return results.activeSelf; }
        public void TestMap(bool open) { mapOpen = open; }

        public void Drag(float dy) { drawerY = Mathf.Clamp(drawerY + dy, OpenY, ClosedY); }
        public void DragEnd() { mapOpen = drawerY < (OpenY + ClosedY) * 0.5f; }

        // ---------- sounds ----------
        AudioClip meow;
        AudioClip Meow()
        {
            if (meow != null) return meow;
            const int rate = 44100; int n = (int)(rate * 0.6f);
            var data = new float[n]; float ph = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float f = t < 0.35f ? Mathf.Lerp(620f, 980f, t / 0.35f) : Mathf.Lerp(980f, 560f, (t - 0.35f) / 0.65f);
                f *= 1f + 0.012f * Mathf.Sin(i / (float)rate * 2f * Mathf.PI * 7f);
                ph += 2f * Mathf.PI * f / rate;
                float env = Mathf.Min(1f, t / 0.08f) * Mathf.Clamp01((1f - t) / 0.3f);
                float open = 0.5f + 0.5f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, t * 1.4f)); // "mee-ow": the mouth opens
                data[i] = (Mathf.Sin(ph) * 0.6f + Mathf.Sin(ph * 2f) * 0.3f * open + Mathf.Sin(ph * 3f) * 0.15f * open) * env * 0.8f;
            }
            meow = AudioClip.Create("meow", n, 1, rate, false); meow.SetData(data, 0);
            return meow;
        }

        IEnumerator SayMeow(string word = "MEOW!")
        {
            meowTx.text = word;
            host.PlaySound(Meow(), 0.5f);
            for (float t = 0f; t < 0.5f; t += Time.unscaledDeltaTime)
            {
                float s = 1f + Mathf.Sin(t / 0.5f * Mathf.PI) * 0.12f;
                meowBox.localScale = new Vector3(s, s, 1f); snowPic.localEulerAngles = new Vector3(0, 0, Mathf.Sin(t * 30f) * 4f);
                yield return null;
            }
            meowBox.localScale = Vector3.one; snowPic.localEulerAngles = Vector3.zero;
        }

        // ---------- the walk ----------
        public IEnumerator Run(string mode)
        {
            bool hard = mode == "hard" || mode == "medium";
            var way = hard ? HardWay : EasyWay;
            float metres = hard ? 300f : 400f;
            float units = Length(way), perMetre = units / metres;
            int stairsLeg = hard ? 2 : -1;      // the hard way has stairs on its third street
            Motion.Begin();
            root.SetActive(true); results.SetActive(false); resultsOk = false;
            mapOpen = false; drawerY = ClosedY;
            DrawRoute(way);
            for (float w = 0f; w < 0.8f && !Motion.Available; w += Time.unscaledDeltaTime) yield return null;
            bool motion = Motion.Available;
            stepBtn.SetActive(true); turnBtn.SetActive(false);
            hintTx.text = motion ? "Hold the phone and walk on the spot.\nSnow will follow you." : "Tap STEP to walk.";
            host.Guide("walk_start");
            host.StartCoroutine(SayMeow());

            float done = 0f, shown = metres, t = 0f, yaw = 0f, lastStep = -9f, meowAt = 6f;
            int steps = 0, turns = 0, corner = 1, leg = 0;
            bool turning = false, armed = true, said34 = false, saidStairs = false;
            float aUp = 0f, pulse = 0f, arrowZ = 90f, turnDir = 0f;
            Vector2 lastPos = way[0];
            while (true)
            {
                if (host.Paused) { yield return null; continue; }
                float dt = Time.unscaledDeltaTime; t += dt;
                var pos = Along(way, done * perMetre, out leg);
                bool onStairs = leg == stairsLeg;

                if (!turning)
                {
                    // a step: the hand goes up and down once (walking on the spot), or STEP is tapped
                    bool step = false;
                    if (motion)
                    {
                        var up = -Motion.Down;
                        aUp = Mathf.Lerp(aUp, Vector3.Dot(Motion.LinearAcceleration, up), 1f - Mathf.Exp(-dt / 0.04f));
                        float need = onStairs ? StairStrength : StepStrength;
                        if (armed && aUp > need && t - lastStep > StepGap) { step = true; armed = false; }
                        if (aUp < need * 0.25f) armed = true;
                    }
                    if (stepTap) { step = true; stepTap = false; }
                    if (step)
                    {
                        steps++; lastStep = t; pulse = 1f;
                        done = Mathf.Min(metres, done + MetresPerStep);
                        host.Tone(onStairs ? 330f : 260f, 0f, 0.06f, 0.035f); // a footstep
                        Motion.Buzz(15);
                    }
                    // the next corner: stop there and turn
                    if (corner < way.Length - 1)
                    {
                        float toCorner = 0f; for (int i = 0; i < corner; i++) toCorner += Vector2.Distance(way[i], way[i + 1]);
                        if (done * perMetre >= toCorner - 0.5f)
                        {
                            done = toCorner / perMetre;
                            turning = true; yaw = 0f; turnDir = TurnAt(way, corner);
                            hintTx.text = (turnDir > 0 ? "Turn LEFT" : "Turn RIGHT") + "\n<size=40>Turn your body until the arrow points up.</size>";
                            host.Guide(turnDir > 0 ? "turn_left" : "turn_right");
                            Motion.Buzz(120); host.Tone(660f, 880f, 0.15f, 0.05f);
                            stepBtn.SetActive(false); turnBtn.SetActive(true);
                        }
                    }
                    if (!turning)
                    {
                        if (onStairs && !saidStairs) { saidStairs = true; host.Guide("stairs"); }
                        hintTx.text = onStairs ? "Stairs! Lift your knees high." : motion ? "Keep walking on the spot." : "Tap STEP to walk.";
                    }
                }
                else
                {
                    // turning the body: the gyroscope says how far (either way counts, phones differ in sign)
                    if (Motion.HasGyro) yaw += Vector3.Dot(Motion.AngularVelocity, -Motion.Down) * Mathf.Rad2Deg * dt;
                    bool doneTurn = Mathf.Abs(yaw) >= TurnNeeded || turnTap;
                    turnTap = false;
                    if (doneTurn)
                    {
                        turning = false; turns++; corner++;
                        stepBtn.SetActive(true); turnBtn.SetActive(false);
                        host.Guide("turned"); host.Tone(880f, 1320f, 0.15f, 0.05f);
                        host.StartCoroutine(SayMeow());
                    }
                }

                // the arrow: up = walk on; at a corner it points the way and straightens as you turn
                float want = turning ? 90f + turnDir * Mathf.Clamp(90f - Mathf.Abs(yaw) * 1.2f, 0f, 90f) : 90f;
                arrowZ = Mathf.LerpAngle(arrowZ, want, 1f - Mathf.Exp(-dt * 10f));
                pulse = Mathf.MoveTowards(pulse, 0f, dt * 4f);
                arrow.localEulerAngles = new Vector3(0, 0, arrowZ);
                arrow.localScale = Vector3.one * (1f + pulse * 0.06f);

                // the distance and the map
                shown = Mathf.MoveTowards(shown, metres - done, dt * 120f);
                distTx.text = Mathf.CeilToInt(shown) + "<size=110> M.</size>";
                fromTx.text = "From <color=#7FD39A>Snow's home</color>";
                var mp = M(pos);
                marker.anchoredPosition = mp;
                var dir = pos - lastPos; if (dir.sqrMagnitude > 0.01f) marker.localEulerAngles = new Vector3(0, 0, Mathf.Atan2(-dir.y, dir.x) * Mathf.Rad2Deg);
                lastPos = pos;
                drawerY = Mathf.MoveTowards(drawerY, mapOpen ? OpenY : ClosedY, dt * 2600f);
                UIKit.Place(drawer, 0, drawerY, 1080, 1920f - OpenY);

                if (!said34 && done >= metres * 0.75f) { said34 = true; host.Guide("almost"); }
                if (t > meowAt) { meowAt = t + Random.Range(7f, 11f); host.StartCoroutine(SayMeow(Random.value < 0.5f ? "MEOW!" : "MEOW?")); }
                if (done >= metres && !turning) break;
                yield return null;
            }

            // arrived
            distTx.text = "0<size=110> M.</size>";
            Motion.Buzz(500); host.Tone(523f, 784f, 0.3f, 0.06f);
            host.StartCoroutine(SayMeow("MEOW!!"));
            host.Guide("arrived");
            string key = hard ? "walk_best_hard" : "walk_best_easy";
            float best = PlayerPrefs.GetFloat(key, 0f);
            resultTx.text = "Snow is home.\n\nSteps: <b>" + steps + "</b>\nCorners turned: <b>" + turns + "</b>\nTime: <b>" + Mathf.RoundToInt(t) + " s</b>" +
                            (best > 0f ? (t < best ? "\nYour quickest walk!" : "\nQuickest: " + Mathf.RoundToInt(best) + " s") : "");
            if (best <= 0f || t < best) { PlayerPrefs.SetFloat(key, t); PlayerPrefs.Save(); }
            yield return host.Wait(1.2f);
            results.SetActive(true); results.transform.SetAsLastSibling();
            float shownAt = Time.unscaledTime;
            while (!resultsOk && Time.unscaledTime - shownAt < 30f) yield return null;
            results.SetActive(false); root.SetActive(false);
        }
    }

    /// <summary>Dragging the MAP header up or down.</summary>
    public class DrawerDrag : MonoBehaviour, IDragHandler, IEndDragHandler
    {
        public WalkGame game;
        public void OnDrag(PointerEventData e)
        {
            var canvas = GetComponentInParent<Canvas>();
            float k = canvas != null ? 1f / canvas.scaleFactor : 1f;
            game.Drag(-e.delta.y * k);
        }
        public void OnEndDrag(PointerEventData e) { game.DragEnd(); }
    }
}

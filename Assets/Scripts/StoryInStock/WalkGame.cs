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
        // how strong a step must be (extra g on the bounce: 0.1 = a gentle step on the spot), on stairs, and the
        // shortest time between two steps (s). Felt by the SIZE of the shake, so it works however the phone is held.
        public static float StepStrength = 0.09f, StairStrength = 0.16f, StepGap = 0.28f;
        /// <summary>Tilting the phone sideways this far (degrees) and holding it there for TiltHold seconds also turns.</summary>
        public static float TiltTurn = 35f, TiltHold = 0.8f;
        /// <summary>Metres of the walk for each step, and how far the body must turn at a corner (degrees).</summary>
        public static float MetresPerStep = 10f, TurnNeeded = 55f;

        public readonly GameObject root;
        readonly StoryGame host;
        readonly Text distTx, fromTx, meowTx, hintTx, resultTx, bigTx;
        readonly RectTransform arrow, drawer, mapArea, marker, meowBox, snowPic;
        readonly GameObject results, stepBtn, turnBtn;
        readonly RectTransform meterFill; readonly Image meterImg;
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

            // the step meter: fills with each bounce of the hand, flashes green when a step counts
            var mbg = UIKit.Box("StepMeter", rt, new Color(1f, 1f, 1f, 0.35f)); UIKit.Place(mbg.rectTransform, 690, 640, 340, 26); mbg.raycastTarget = false;
            meterImg = UIKit.Box("Fill", mbg.transform, UIKit.Hex("5E6266")); meterImg.raycastTarget = false;
            meterFill = meterImg.rectTransform; meterFill.anchorMin = new Vector2(0f, 0f); meterFill.anchorMax = new Vector2(0f, 1f);
            meterFill.pivot = new Vector2(0f, 0.5f); meterFill.anchoredPosition = Vector2.zero; meterFill.sizeDelta = new Vector2(0f, 0f);

            // the big arrow (points the way: straight up = keep walking)
            arrow = UIKit.Node("Arrow", rt);
            arrow.anchorMin = arrow.anchorMax = new Vector2(0f, 1f); arrow.pivot = new Vector2(0.5f, 0.5f);
            arrow.anchoredPosition = new Vector2(540f, -1060f); arrow.sizeDelta = new Vector2(470f, 470f);
            var ai = arrow.gameObject.AddComponent<RawImage>(); ai.texture = Resources.Load<Texture2D>("UI/icon_compass"); ai.raycastTarget = false;
            var dot = UIKit.Dot("Dot", arrow, UIKit.Hex("F6F7F9")); dot.rectTransform.sizeDelta = new Vector2(120, 120); dot.raycastTarget = false;

            // at a corner: the way to turn, in big letters above the arrow
            bigTx = UIKit.Label(rt, "TurnWord", "", 120, UIKit.Ink, FontStyle.Bold);
            UIKit.Place(bigTx.rectTransform, 20, 700, 1040, 150);
            var bo = bigTx.gameObject.AddComponent<Outline>(); bo.effectColor = new Color(1f, 1f, 1f, 0.7f); bo.effectDistance = new Vector2(3, -3);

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

        /// <summary>Turning the wrong way by this many degrees says "the other way".</summary>
        public static float WrongWay = 30f;
        float turnYaw;
#if UNITY_ANDROID && !UNITY_EDITOR
        // the installed game on Android: the sensors' directions are fixed by Android (gyroscope counter-clockwise =
        // positive, the fused gravity sensor gives down exactly, even while walking), so nothing has to be guessed
        const bool KnownFrame = true;
#else
        const bool KnownFrame = false;
#endif
        // Unity Remote / other devices: the sign of the gyroscope and of "down" may differ, so both are learned (and kept)
        static float gyroSign = 1f, gyroTrust, uprightAvg = -1f;
        static bool signLoaded, signSure;
        float rateSmooth;

        /// <summary>
        /// Down in phone space, and (Unity Remote only) the gyroscope's sign. The sign is found by comparing how the
        /// gyroscope says the phone turns with how gravity actually moves across the phone, only from clear, quick
        /// turns, and it is remembered, so one noisy moment cannot flip left and right.
        /// </summary>
        Vector3 Calibrate(float dt, ref Vector3 lastDown, ref bool has)
        {
            var d = Motion.Down;
            if (KnownFrame) { gyroSign = 1f; signSure = true; return d; }
            if (!signLoaded)
            {
                signLoaded = true;
                gyroSign = PlayerPrefs.GetFloat("walk_gyro_sign", 1f) < 0f ? -1f : 1f;
                signSure = PlayerPrefs.GetInt("walk_gyro_sure", 0) == 1;     // learned on an earlier walk
                gyroTrust = gyroSign * (signSure ? 0.2f : 0f);
            }
            uprightAvg = Mathf.Lerp(uprightAvg, d.y + d.z, 1f - Mathf.Exp(-dt / 3f));
            if (uprightAvg > 0.25f) d = -d;   // this device reports "up": turn it round
            if (Motion.HasGyro && dt > 0f)
            {
                var w = Motion.AngularVelocity; float wm = w.magnitude;
                // learn only from a clean TILT of the wrist: quick enough, not a turn around the up-down line (that does
                // not move gravity across the phone), and not during the bounce of a step (that disturbs "down")
                float along = Mathf.Abs(Vector3.Dot(w, d.normalized)) / Mathf.Max(wm, 0.0001f);
                float shake = Mathf.Abs(Motion.GForce - 1f);
                if (has && wm > 0.5f && along < 0.6f && shake < 0.12f)
                {
                    var predicted = -Vector3.Cross(w, lastDown) * dt;     // how a fixed down moves when the phone turns by w
                    var actual = d - lastDown;
                    gyroTrust = Mathf.Clamp(gyroTrust + Vector3.Dot(predicted, actual) * 100f, -0.4f, 0.4f);
                    if (Mathf.Abs(gyroTrust) > 0.15f)
                    {
                        float s = gyroTrust > 0f ? 1f : -1f;
                        if (s != gyroSign || !signSure) Remember(s);
                    }
                }
                lastDown = d; has = true;
            }
            return d;
        }

        static void Remember(float sign)
        {
            gyroSign = sign; signSure = true;
            PlayerPrefs.SetFloat("walk_gyro_sign", sign); PlayerPrefs.SetInt("walk_gyro_sure", 1); PlayerPrefs.Save();
        }

        /// <summary>The words at a corner: what to do, and how far along the turn is (0..1).</summary>
        static string TurnHint(float dir, float done)
        {
            string side = dir > 0 ? "LEFT" : "RIGHT", arrowCh = dir > 0 ? "← " : "", arrowR = dir > 0 ? "" : " →";
            if (done < 0.08f) return arrowCh + "Turn " + side + arrowR + "\n<size=40>Turn your whole body to the " + side.ToLower() + ", as at a street corner. Or tap TURN.</size>";
            if (done < 0.75f) return arrowCh + "Keep turning " + side + arrowR + "\n<size=40>Good! A little more... (" + Mathf.RoundToInt(done * 100f) + "%)</size>";
            return arrowCh + "Almost there!" + arrowR + "\n<size=40>Just a little more to the " + side.ToLower() + ".</size>";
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
            for (float w = 0f; w < 1.2f && !Motion.Available; w += Time.unscaledDeltaTime) yield return null;
            bool motion = Motion.Available;
            float base1 = 1f, bounce = 0f, tiltT = 0f, wrongT = 0f; bool hasLastDown = false; Vector3 lastDown = Vector3.down;
            stepBtn.SetActive(true); turnBtn.SetActive(false);
            hintTx.text = motion ? "Hold the phone and walk on the spot.\nSnow will follow you." : "Tap STEP to walk.";
            host.Guide("walk_start");
            host.StartCoroutine(SayMeow());

            float done = 0f, shown = metres, t = 0f, yaw = 0f, lastStep = -9f, meowAt = 6f;
            int steps = 0, turns = 0, corner = 1, leg = 0;
            bool turning = false, armed = true, said34 = false, saidStairs = false;
            float aUp = 0f, pulse = 0f, arrowZ = 90f, turnDir = 0f; int ticks = 0;
            Vector2 lastPos = way[0];
            while (true)
            {
                if (host.Paused) { yield return null; continue; }
                float dt = Time.unscaledDeltaTime; t += dt;
                var pos = Along(way, done * perMetre, out leg);
                var dn = Calibrate(dt, ref lastDown, ref hasLastDown);
                bool onStairs = leg == stairsLeg;

                if (!turning)
                {
                    // a step: the hand goes up and down once (walking on the spot), or STEP is tapped
                    bool step = false;
                    if (!motion && Motion.Available) motion = true;   // the sensors woke up late
                    if (motion)
                    {
                        // a pedometer: how much the shake rises above the phone's resting weight (1 g), whichever way it is held
                        float gf = Motion.GForce;
                        if (gf > 0.2f)
                        {
                            base1 = Mathf.Lerp(base1, gf, 1f - Mathf.Exp(-dt / 1.5f));
                            bounce = Mathf.Lerp(bounce, gf - base1, 1f - Mathf.Exp(-dt / 0.035f));
                        }
                        float need = onStairs ? StairStrength : StepStrength;
                        if (armed && bounce > need && t - lastStep > StepGap) { step = true; armed = false; }
                        if (bounce < need * 0.2f) armed = true;
                        aUp = Mathf.Max(aUp - dt * 2.5f, Mathf.Clamp01(bounce / need));
                    }
                    if (stepTap) { step = true; stepTap = false; }
                    if (step)
                    {
                        steps++; lastStep = t; pulse = 1f; aUp = 1f;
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
                            turning = true; yaw = 0f; turnYaw = 0f; tiltT = 0f; wrongT = 0f; turnDir = TurnAt(way, corner); ticks = 0;
                            hintTx.text = TurnHint(turnDir, 0f);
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
                    // turning the body: the gyroscope, measured around the room's up-down line (the phone's own fused
                    // gravity sensor), so it is the same however the phone is held. + = LEFT, - = right.
                    // Tiny wobbles of the hand are ignored, so standing still never adds up to a turn.
                    if (Motion.HasGyro)
                    {
                        float rate = gyroSign * Vector3.Dot(Motion.AngularVelocity, -dn) * Mathf.Rad2Deg;   // degrees a second
                        rateSmooth = Mathf.Lerp(rateSmooth, rate, 1f - Mathf.Exp(-dt / 0.08f));             // steady, not jittery
                        if (Mathf.Abs(rateSmooth) > 5f) turnYaw += rateSmooth * dt;
                    }
                    // tilting the phone towards the turn (its top edge to that side) and holding it a moment also turns;
                    // a tilt the other way is simply not counted (hands tilt by themselves while walking)
                    float rollLeft = -Mathf.Asin(Mathf.Clamp(dn.x, -1f, 1f)) * Mathf.Rad2Deg;   // + = tipped to the left
                    bool tiltOk = motion && rollLeft * turnDir >= TiltTurn;
                    tiltT = tiltOk ? tiltT + dt : Mathf.Max(0f, tiltT - dt * 2f);
                    // not sure yet which way this phone's gyroscope counts (Unity Remote, first walk): a turn either way
                    // counts, and that turn teaches the direction for every corner after it
                    float toward = signSure ? turnYaw * turnDir : Mathf.Abs(turnYaw);   // degrees turned the RIGHT way
                    yaw = Mathf.Max(0f, Mathf.Max(toward, tiltT / TiltHold * TurnNeeded));
                    if (Mathf.Repeat(t, 0.5f) < dt)   // for testing on a phone: adb logcat -s Unity | findstr WALK
                        Debug.Log("[WALK] want " + (turnDir > 0 ? "LEFT" : "RIGHT") + " turned " + Mathf.RoundToInt(turnYaw) + " (+=left) tilt " + Mathf.RoundToInt(rollLeft) + " sign " + gyroSign + (signSure ? " sure" : " learning") + " down " + dn.ToString("F2"));
                    // progress you can hear: a rising note every quarter of the turn
                    int q = Mathf.Clamp(Mathf.FloorToInt(yaw / TurnNeeded * 4f), 0, 4);
                    if (q > ticks) { ticks = q; if (q < 4) { host.Tone(440f + q * 110f, 0f, 0.08f, 0.04f); Motion.Buzz(20); } }
                    // the wrong way: say so clearly (at most every 2 s), and that turn is forgotten
                    bool wrong = signSure && toward < -WrongWay;
                    wrongT -= dt;
                    if (wrong && wrongT <= 0f)
                    {
                        wrongT = 2f;
                        host.Tone(330f, 220f, 0.18f, 0.05f); Motion.Buzz(80); host.Nudge("otherway");
                        hintTx.text = "<color=#B5472B>That way is " + (turnDir > 0 ? "RIGHT" : "LEFT") + ".</color>\n<size=40>Turn the other way: to your " + (turnDir > 0 ? "LEFT" : "RIGHT") + ".</size>";
                        turnYaw = 0f; ticks = 0;   // start again from here
                    }
                    else if (wrongT <= 0f)
                        hintTx.text = TurnHint(turnDir, yaw / TurnNeeded);
                    bool byTap = turnTap && yaw < TurnNeeded, doneTurn = yaw >= TurnNeeded || turnTap;
                    turnTap = false;
                    if (doneTurn)
                    {
                        if (!signSure && !byTap && Mathf.Abs(turnYaw) >= TurnNeeded * 0.8f)
                            Remember(gyroSign * Mathf.Sign(turnYaw) * turnDir);   // the player turned the way they were asked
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
                meterFill.sizeDelta = new Vector2(340f * (turning ? Mathf.Clamp01(Mathf.Abs(yaw) / TurnNeeded) : aUp), 0f);
                meterImg.color = turning ? UIKit.Sun : pulse > 0.5f ? UIKit.Leaf : UIKit.Hex("5E6266");
                bigTx.text = turning ? (turnDir > 0 ? "← TURN LEFT" : "TURN RIGHT →") : "";
                bigTx.color = turning && wrongT > 0f ? UIKit.Hex("B5472B") : UIKit.Ink;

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

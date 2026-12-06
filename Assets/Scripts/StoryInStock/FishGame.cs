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
        public static float StretchEasy = 0.35f, StretchMedium = 0.55f, PullStretch = 0.25f, QuickThrow = 13f;

        public readonly GameObject root;
        readonly StoryGame host;
        readonly Text info, count, actionTx, meterTx, catchTx;
        readonly Button action;
        readonly Image actionBg, meterFill;
        readonly GameObject meter;
        readonly RectTransform bobber, line, catchCard, sea, rod, shadow;
        readonly Transform waterLayer;
        readonly ArmMotion arm = new ArmMotion();
        bool pressed;
        readonly RawImage fishPic; readonly AspectRatioFitter fishFit;
        // where the rod stands (its foot, in the 1080 x 1920 screen) and how long it is to the tip
        static readonly Vector2 RodBase = new Vector2(546f, 1919f);
        const float RodLength = 729f, RodPivotX = 0.47f;

        /// <summary>A new fish for the catch card (Resources/Fish/fish1..3), a different one each time.</summary>
        int lastFish = -1;
        void PickFish()
        {
            int n = 0; while (Resources.Load<Texture2D>("Fish/fish" + (n + 1)) != null) n++;
            if (n == 0) { fishPic.enabled = false; return; }
            int k = Random.Range(0, n); if (n > 1 && k == lastFish) k = (k + 1) % n; lastFish = k;
            var tex = Resources.Load<Texture2D>("Fish/fish" + (k + 1));
            fishPic.texture = tex; fishPic.enabled = true; fishFit.aspectRatio = tex.width / (float)tex.height;
        }

        public FishGame(StoryGame host, Transform parent)
        {
            this.host = host;
            var rt = UIKit.Node("Fishing", parent); UIKit.Stretch(rt);
            root = rt.gameObject;
            root.AddComponent<Image>().color = UIKit.Hex("8FB7CF");

            // the painted view from Austin's boat: mountains, the sea and the boat's edge (Resources/Fish/sea)
            var bg = UIKit.Node("Sea", rt); UIKit.Stretch(bg);
            var bgi = bg.gameObject.AddComponent<RawImage>(); bgi.texture = Resources.Load<Texture2D>("Fish/sea"); bgi.raycastTarget = false;
            sea = bg;

            // the fish under the water: a dark shape that circles the float and comes closer before it bites
            waterLayer = rt;
            var sh = UIKit.Dot("FishShadow", rt, new Color(0.08f, 0.14f, 0.2f, 0f)); sh.raycastTarget = false;
            shadow = sh.rectTransform; shadow.anchorMin = shadow.anchorMax = new Vector2(0f, 1f); shadow.pivot = new Vector2(0.5f, 0.5f);
            shadow.sizeDelta = new Vector2(170f, 56f);

            // the rod on its stand at the front of the boat (tilts back while you stretch, flicks forward on the cast)
            rod = UIKit.Node("Rod", rt);
            rod.anchorMin = rod.anchorMax = new Vector2(0f, 1f); rod.pivot = new Vector2(RodPivotX, 0f);
            rod.anchoredPosition = new Vector2(RodBase.x, -RodBase.y); rod.sizeDelta = new Vector2(512f, 737f);
            var ri = rod.gameObject.AddComponent<RawImage>(); ri.texture = Resources.Load<Texture2D>("Fish/rod"); ri.raycastTarget = false;

            // the line and the float
            line = UIKit.Box("Line", rt, new Color(0.15f, 0.12f, 0.1f, 0.8f), false).rectTransform;
            line.anchorMin = line.anchorMax = new Vector2(0f, 1f); line.pivot = new Vector2(0.5f, 0f);
            bobber = UIKit.Node("Float", rt); bobber.anchorMin = bobber.anchorMax = new Vector2(0f, 1f); bobber.pivot = new Vector2(0.5f, 0.5f);
            bobber.sizeDelta = new Vector2(64, 64);
            var bi = bobber.gameObject.AddComponent<RawImage>(); bi.texture = Resources.Load<Texture2D>("Fish/bait"); bi.raycastTarget = false;

            // heading and the one instruction, large and plain (below the A+ / VO / speed buttons)
            var head = UIKit.Box("Heading", rt, new Color(1f, 0.98f, 0.93f, 0.82f));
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
            UIKit.Place(action.GetComponent<RectTransform>(), 30, 1590, 340, 190);   // beside the rod, on the boat's edge
            actionBg = action.GetComponent<Image>();
            actionTx = UIKit.LabelOf(action);
            action.onClick.AddListener(delegate { if (!host.Paused) pressed = true; });

            // the catch
            var card = UIKit.Box("Catch", rt, UIKit.Cream);
            UIKit.Place(card.rectTransform, 140, 560, 800, 620);
            catchCard = card.rectTransform;
            var ct = UIKit.Label(card.transform, "T", "YOU CAUGHT A FISH!", 56, UIKit.Ink);
            UIKit.Place(ct.rectTransform, 20, 30, 760, 300); ct.alignment = TextAnchor.UpperCenter; catchTx = ct;
            var fn = UIKit.Node("Fish", card.transform); UIKit.Place(fn, 90, 300, 620, 280);
            var fp = UIKit.Node("Picture", fn); UIKit.Stretch(fp);
            fishPic = fp.gameObject.AddComponent<RawImage>(); fishPic.raycastTarget = false;
            fishFit = fp.gameObject.AddComponent<AspectRatioFitter>(); fishFit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            catchCard.gameObject.SetActive(false);
            Water(false);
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
            var tip = RodBase + (Vector2)(Quaternion.Euler(0, 0, -rod.localEulerAngles.z) * new Vector2(0f, -RodLength));
            var d = pos - tip;
            line.anchoredPosition = new Vector2(tip.x, -tip.y);
            line.sizeDelta = new Vector2(5f, d.magnitude);
            line.localEulerAngles = new Vector3(0, 0, Mathf.Atan2(-d.x, -d.y) * Mathf.Rad2Deg);
        }

        // the rod stands on a fixed stand, so it only sways a little (40% of the lean)
        void Rod(float lean) { rod.localEulerAngles = new Vector3(0, 0, lean * 0.4f); }

        // the fish's shadow, at a point of the water (screen y down), seen a little flattened; alpha 0 hides it
        void Shadow(Vector2 pos, float alpha, float angle)
        {
            shadow.anchoredPosition = new Vector2(pos.x, -pos.y);
            shadow.localEulerAngles = new Vector3(0, 0, angle);
            shadow.GetComponent<Image>().color = new Color(0.08f, 0.14f, 0.2f, alpha);
        }

        /// <summary>A ring of water spreading from a point and fading (a nibble, a bite, a tug).</summary>
        IEnumerator Ripple(Vector2 pos, float size)
        {
            var d = UIKit.Dot("Ripple", waterLayer, Color.white); d.raycastTarget = false;
            var r = d.rectTransform; r.anchorMin = r.anchorMax = new Vector2(0f, 1f); r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = new Vector2(pos.x, -pos.y - 10f);
            r.SetSiblingIndex(shadow.GetSiblingIndex() + 1);
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime * 1.4f)
            {
                float k = 1f - (1f - t) * (1f - t);
                r.sizeDelta = new Vector2(Mathf.Lerp(30f, size, k), Mathf.Lerp(10f, size * 0.3f, k));
                d.color = new Color(1f, 1f, 1f, 0.55f * (1f - t));
                yield return null;
            }
            Object.Destroy(d.gameObject);
        }

        static readonly string[] AustinCheers = {
            "Austin: Beauty! What a catch.", "Austin: Look at the size of that one!", "Austin: You're a natural, mate.",
            "Austin: Ha! My dad would be proud of that one.", "Austin: That's dinner sorted!" };

        IEnumerator Message(string text, float seconds)
        {
            info.text = text;
            yield return host.Wait(seconds);
        }

        /// <summary>Waits until the phone is held still for a moment, so the last move does not count as the next one.</summary>
        IEnumerator Settle(string text)
        {
            float calm = 0f, t = 0f;
            bool told = false;
            while (calm < 0.5f && t < 4f)
            {
                if (!host.Paused)
                {
                    float dt = Time.unscaledDeltaTime; t += dt;
                    bool moving = Motion.LinearAcceleration.magnitude > 0.9f || Motion.AngularVelocity.magnitude > 1.2f;
                    calm = moving ? 0f : calm + dt;
                    if (moving && !told && t > 0.6f) { told = true; info.text = text; }
                }
                yield return null;
            }
            arm.Reset();
        }

        /// <summary>The pull: the hand moves back, opposite the cast (any axis), or the rod is lifted (the phone tips back).</summary>
        bool Pulled(Vector3 castDir, Vector3 downAtBite)
        {
            float back = castDir.sqrMagnitude > 0.01f ? arm.Along(-castDir) : arm.Offset.magnitude;
            float backSpeed = castDir.sqrMagnitude > 0.01f ? Vector3.Dot(arm.Velocity, -castDir.normalized) : arm.Speed;
            float tilt = Vector3.Angle(Motion.Down, downAtBite);
            return back >= PullStretch || backSpeed >= PullSpeed || tilt >= PullTilt;
        }

        /// <summary>How quickly the player answered each bite (seconds), for the results.</summary>
        public static float PullSpeed = 0.9f, PullTilt = 30f;
        /// <summary>Extra tugs to reel the fish in after it is hooked (each one: pull back again, or tap PULL).</summary>
        public static int ReelTugsEasy = 2, ReelTugsMedium = 3;
        /// <summary>Degrees the phone swings forward (like a rod tipping out) for a full cast.</summary>
        public static float SwingEasy = 35f, SwingMedium = 50f;
        readonly System.Collections.Generic.List<float> reactions = new System.Collections.Generic.List<float>();

        // sounds: the pond all through the game, and a fish swimming/splashing on the bite and the catch
        // (Resources/Audio/Fishing/pond and fish_swim; volumes here)
        public static float PondVolume = 0.55f, SwimVolume = 0.9f;
        AudioSource pond; AudioClip swim;

        void Water(bool on)
        {
            if (pond == null)
            {
                pond = root.AddComponent<AudioSource>(); pond.loop = true; pond.playOnAwake = false;
                pond.clip = Resources.Load<AudioClip>("Audio/Fishing/pond");
                swim = Resources.Load<AudioClip>("Audio/Fishing/fish_swim");
            }
            if (pond.clip == null) return;
            if (on) { pond.volume = PondVolume; if (!pond.isPlaying) pond.Play(); }
            else pond.Stop();
        }

        public IEnumerator Run(string mode)
        {
            bool medium = mode == "medium" || mode == "hard";
            int need = medium ? 2 : 1, caught = 0, early = 0, missed = 0;
            float stretch = medium ? StretchMedium : StretchEasy;
            float pullTime = medium ? 2.2f : 4f;
            Motion.Begin();
            reactions.Clear();
            // the sensors may need a moment to send their first values after they are switched on
            for (float w = 0f; w < 0.8f && !Motion.Available; w += Time.unscaledDeltaTime) yield return null;
            root.SetActive(true); catchCard.gameObject.SetActive(false);
            Water(true);
            var rest = RodBase - new Vector2(0f, RodLength);   // the bait hangs at the rod's tip
            Rod(0f);
            while (caught < need)
            {
                count.text = "Fish caught: " + caught + " of " + need;
                Float(rest);
                bool motion = Motion.Available;
                SetAction("...", false, UIKit.Sun);
                if (motion) yield return Settle("Hold the phone still for a moment...");

                // 1. CAST: stretch the arm out long and slowly (or throw quickly)
                info.text = motion
                    ? "Hold the phone and stretch your arm out, long and slow, like throwing a line.\nA quick throw works too."
                    : "Tap CAST to throw your line.";
                SetAction("CAST", true, UIKit.Sun);
                meter.SetActive(motion); meterFill.fillAmount = 0f; meterTx.text = "STRETCH OUT";
                arm.Reset(); pressed = false;
                float power = 0.6f, still = 0f, swing = 0f;
                Vector3 castDown = Motion.Down;   // how the phone pointed before the cast: the swing of the rod is measured from here
                Vector3 castDir = Vector3.zero, peakVel = Vector3.zero;
                float reach = 0f;
                while (true)
                {
                    if (!host.Paused)
                    {
                        float dt = Time.unscaledDeltaTime;
                        arm.Tick(dt);
                        if (arm.Speed > peakVel.magnitude) peakVel = arm.Velocity;
                        // how far the hand went out (straight-line distance, in any direction), not how much it wobbled
                        reach = Mathf.Max(reach, arm.Offset.magnitude);   // the furthest the hand got
                        // three ways to feel a cast, the best one counts: how far the hand got, how far it travelled,
                        // and how far the phone swung (the rod tipping forward), which phones measure reliably
                        swing = Mathf.Max(swing, Vector3.Angle(castDown, Motion.Down));
                        float fill = Mathf.Clamp01(Mathf.Max(reach / stretch, arm.Travel / (stretch * 1.8f), swing / (medium ? SwingMedium : SwingEasy)));
                        meterFill.fillAmount = Mathf.Lerp(meterFill.fillAmount, fill, dt * 10f);
                        Rod(-fill * 35f);
                        // a stretch that stops half way slowly runs out, so start again calmly
                        still = arm.Speed < 0.05f ? still + dt : 0f;
                        if (still > 2.5f && fill < 0.35f) { arm.Reset(); peakVel = Vector3.zero; reach = 0f; swing = 0f; castDown = Motion.Down; }
                        if (fill > 0.15f && fill < 1f) meterTx.text = "KEEP GOING...";
                        if (pressed) { power = 0.6f; break; }
                        if (fill >= 1f) { power = 1f; castDir = arm.Offset; break; }
                        if (arm.Peak >= QuickThrow) { power = 0.9f; castDir = arm.Offset.sqrMagnitude > 0.0004f ? arm.Offset : peakVel; break; }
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

                // 2. WAIT: keep the line still. Nibbles first (small ticks): pulling on a nibble scares the fish away.
                if (motion) yield return Settle("Now hold still... the fish are shy.");
                bool hooked = false;
                while (!hooked)
                {
                    info.text = "Hold still and watch the float.\nA fish is coming... small ticks are only nibbles. Pull on the BIG rumble.";
                    SetAction("WAIT...", false, UIKit.Sun);
                    float wait = Random.Range(3f, 6.5f);
                    int nibbles = Random.Range(1, 3);
                    bool scared = false;
                    Vector3 down0 = Motion.Down;
                    arm.Reset();
                    for (float t = 0f; t < wait && !scared; t += host.Paused ? 0f : Time.unscaledDeltaTime)
                    {
                        if (!host.Paused) arm.Tick(Time.unscaledDeltaTime);
                        down0 = Vector3.Slerp(down0, Motion.Down, Time.unscaledDeltaTime * 1.5f); // a slow droop of the arm is not a pull
                        float bob = Mathf.Sin(t * 2.2f) * 8f;
                        // the fish circles closer and closer
                        float circle = Mathf.Lerp(240f, 50f, t / wait), ang = t * 1.1f;
                        var fishAt = spot + new Vector2(Mathf.Cos(ang) * circle, 40f + Mathf.Sin(ang) * circle * 0.3f);
                        Shadow(fishAt, Mathf.Clamp01(t / 1.2f) * 0.4f, Mathf.Atan2(Mathf.Cos(ang) * 0.3f, -Mathf.Sin(ang)) * Mathf.Rad2Deg);
                        if (nibbles > 0 && t > wait * (0.35f + 0.25f * (2 - nibbles)))
                        {
                            nibbles--; Motion.Buzz(60); host.Tone(300f, 280f, 0.05f, 0.03f);
                            host.StartCoroutine(Ripple(spot, 120f));
                            for (float n = 0f; n < 0.25f; n += Time.unscaledDeltaTime) { Float(spot + new Vector2(0, 14f)); yield return null; }
                        }
                        // pulled too soon (a false start)
                        if (motion && t > 0.6f && Pulled(castDir, down0)) scared = true;
                        Float(spot + new Vector2(0, bob)); yield return null;
                    }
                    if (!scared) { hooked = true; break; }
                    early++;
                    host.Tone(420f, 0f, 0.12f, 0.04f); host.Nudge("early");
                    yield return Message("Too soon! That was only a nibble.\nWait for the BIG rumble. Hold still...", 2.2f);
                    yield return Settle("Hold still...");
                }

                // 3. THE BITE: a strong rumble. Pull back (opposite the throw) or lift the rod, as quickly as you can.
                Vector3 downAtBite = Motion.Down;
                arm.Reset();
                Motion.Buzz(true); host.Tone(180f, 140f, 0.35f, 0.08f); host.PlaySound(swim, SwimVolume);
                host.StartCoroutine(host.Shake(sea));
                host.StartCoroutine(Ripple(spot, 300f));
                Shadow(spot + new Vector2(0f, 30f), 0.55f, 0f);
                host.Guide("pull");
                info.text = "<i>Austin: Yes mate! It's hooked, pull back and the fish will come at ya!</i>\n" + (motion ? "Pull your arm back towards you, or tap PULL!" : "Tap PULL!");
                SetAction("PULL!", true, UIKit.Leaf);
                pressed = false;
                bool pulled = false; float reaction = 0f;
                for (float t = 0f; t < pullTime; t += host.Paused ? 0f : Time.unscaledDeltaTime)
                {
                    if (!host.Paused)
                    {
                        arm.Tick(Time.unscaledDeltaTime);
                        if (pressed || (Motion.Available && Pulled(castDir, downAtBite))) { pulled = true; reaction = t; break; }
                    }
                    if (Mathf.Repeat(t, 0.7f) < Mathf.Repeat(t - Time.unscaledDeltaTime, 0.7f)) Motion.Buzz(250);   // keeps tugging
                    Float(spot + new Vector2(Mathf.Sin(t * 30f) * 6f, 26f + Mathf.Sin(t * 9f) * 10f));
                    Shadow(spot + new Vector2(Mathf.Sin(t * 6f) * 30f, 40f), 0.55f, Mathf.Sin(t * 6f) * 25f);
                    Rod(10f + Mathf.Sin(t * 25f) * 4f);
                    action.transform.localScale = Vector3.one * (1f + Mathf.Sin(t * 10f) * 0.05f);
                    yield return null;
                }
                if (!pulled)
                {
                    missed++; Shadow(spot, 0f, 0f);
                    SetAction("...", false, UIKit.Sun);
                    host.Tone(300f, 200f, 0.3f, 0.05f);
                    yield return Message("It got away! Don't worry, try again.", 2f);
                    continue;
                }
                reactions.Add(reaction);

                // 4. REEL IN: a few more tugs bring the fish to the boat. Between tugs it fights (a rumble you feel).
                //    Nothing can be lost here: being slow only lets the fish swim back a little.
                int tugs = medium ? ReelTugsMedium : ReelTugsEasy;
                float stepUp = 1f / (tugs + 1), got = stepUp, since = 0f, cool = 0.7f, fight = 0f, tt = 0f;
                meter.SetActive(true); meterTx.text = "REEL IT IN"; meterFill.fillAmount = got;
                info.text = "<i>Austin: Good on ya! Now bring it in, nice and steady.</i>\n" + (motion ? "Each time it tugs, pull your arm back again." : "Tap PULL each time it tugs.");
                SetAction("PULL!", true, UIKit.Leaf);
                host.Nudge("reel");
                Vector3 refDown = Motion.Down; arm.Reset(); pressed = false;
                var cur = spot;
                while (got < 0.999f)
                {
                    if (host.Paused) { yield return null; continue; }
                    float dt = Time.unscaledDeltaTime; since += dt; cool -= dt; fight += dt; tt += dt;
                    arm.Tick(dt);
                    refDown = Vector3.Slerp(refDown, Motion.Down, dt * 1.5f);   // a slow return of the arm is not a tug
                    bool tug = pressed || (motion && cool <= 0f && Pulled(castDir, refDown));
                    pressed = false;
                    if (tug)
                    {
                        got = Mathf.Min(1f, got + stepUp); since = 0f; cool = 0.7f; fight = 0f;
                        arm.Reset(); refDown = Motion.Down;
                        Motion.Buzz(70); host.Tone(480f + got * 420f, 0f, 0.1f, 0.05f);
                        host.StartCoroutine(Ripple(cur, 200f));
                        if (got < 0.999f) info.text = got > 0.6f ? "<i>Austin: Almost there! One more!</i>" : "<i>Austin: That's it! Again!</i>";
                    }
                    else if (cool <= 0f && fight > 1f)
                    {
                        fight = 0f; Motion.Buzz(200); host.Tone(170f, 130f, 0.12f, 0.04f);   // the fish fights back
                        action.transform.localScale = Vector3.one * 1.08f;
                    }
                    if (since > 4.5f)
                    {
                        since = 2f; got = Mathf.Max(stepUp, got - stepUp * 0.5f);
                        info.text = "<i>Austin: It's swimming off - give it another tug!</i>";
                    }
                    action.transform.localScale = Vector3.Lerp(action.transform.localScale, Vector3.one, dt * 6f);
                    meterFill.fillAmount = Mathf.Lerp(meterFill.fillAmount, got, dt * 8f);
                    var target = Vector2.Lerp(spot, rest + new Vector2(0f, 120f), got * 0.85f);
                    cur = Vector2.Lerp(cur, target, dt * 4f);
                    Float(cur + new Vector2(Mathf.Sin(tt * 20f) * 5f, 20f + Mathf.Sin(tt * 7f) * 8f));
                    Shadow(cur + new Vector2(Mathf.Sin(tt * 5f) * 25f, 40f), 0.55f, Mathf.Sin(tt * 5f) * 25f);
                    Rod(10f - got * 30f + Mathf.Sin(tt * 25f) * 3f);
                    yield return null;
                }
                meter.SetActive(false);

                // 5. THE CATCH
                host.StartCoroutine(Ripple(cur, 360f)); host.PlaySound(swim, SwimVolume);
                for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime * 1.6f)
                {
                    Rod(Mathf.Lerp(-20f, -30f, t)); Float(Vector2.Lerp(cur, rest, t));
                    Shadow(cur, 0.55f * (1f - t), 0f); yield return null;
                }
                Shadow(rest, 0f, 0f);
                caught++;
                info.text = "Got it! Well done.";
                Motion.Buzz(450); host.Tone(660f, 990f, 0.3f, 0.07f);
                count.text = "Fish caught: " + caught + " of " + need;
                int cm = Random.Range(medium ? 30 : 24, medium ? 52 : 40);
                catchTx.text = "YOU CAUGHT A FISH!\n<size=44>About <b>" + cm + " cm</b></size>\n<size=36><i>" + AustinCheers[Random.Range(0, AustinCheers.Length)] + "</i>\nFirst pull: " + reaction.ToString("0.00") + " s - " + Rating(reaction) + "</size>";
                PickFish(); catchCard.gameObject.SetActive(true);
                SetAction("...", false, UIKit.Sun);
                yield return host.Wait(2.6f);
                catchCard.gameObject.SetActive(false);
                Rod(0f);
            }

            // results: how quick the reflexes were
            float avg = 0f, best = 99f;
            foreach (var r in reactions) { avg += r; best = Mathf.Min(best, r); }
            avg /= Mathf.Max(1, reactions.Count);
            float ever = PlayerPrefs.GetFloat("fish_best", 0f), lastAvg = PlayerPrefs.GetFloat("fish_last", 0f);
            catchTx.text = "WELL FISHED!\n<size=40>Reaction: <b>" + avg.ToString("0.00") + " s</b> (" + Rating(avg) + ")" +
                           (lastAvg > 0f ? "\nLast time: " + lastAvg.ToString("0.00") + " s" : "") +
                           (ever <= 0f || best < ever ? "\nYour quickest ever!" : "\nQuickest ever: " + ever.ToString("0.00") + " s") +
                           "\nPulled too soon: " + early + "   Got away: " + missed + "</size>";
            if (ever <= 0f || best < ever) PlayerPrefs.SetFloat("fish_best", best);
            PlayerPrefs.SetFloat("fish_last", avg); PlayerPrefs.Save();
            catchCard.gameObject.SetActive(true);
            yield return host.Wait(4.5f);
            catchCard.gameObject.SetActive(false);
            Water(false);
            root.SetActive(false);
        }

        static string Rating(float s)
        {
            return s < 0.6f ? "lightning quick!" : s < 1f ? "quick!" : s < 1.6f ? "good" : "steady";
        }
    }
}

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace StoryInStock
{
    /// <summary>
    /// Looking for Snow on a REAL map: the player's own streets (OpenStreetMap, around where the phone is), the stops of
    /// the search placed a short walk away, and the player's steps (and GPS, when they really walk) bring them closer.
    ///  @map easy | Uncle Chen | Keep searching       starts a search with these stops and walks to the first one
    ///  @map next                                      walks on to the next stop of the same search
    ///  A stop can carry a note shown on arrival:  Park=Snow stopped to play in the park for a while.
    /// No GPS or no internet: the same walk on a drawn map, counted by steps. Kind words keep the player going.
    /// </summary>
    public class MapGame
    {
        // how far each part of the walk is (metres) and how long a step is
        public static float EasyLeg = 40f, MediumLeg = 50f, HardLeg = 60f, StepMetres = 0.75f;
        // the pedometer (same as the walk home): extra g on the bounce of a step, the shortest time between steps
        public static float StepStrength = 0.09f, StepGap = 0.28f;
        /// <summary>Where the editor pretends to be (no GPS there), so the real map can be tried out. 0,0 = the drawn map.</summary>
        public static double TestLat = 25.0330, TestLon = 121.5654;
        public static string TileUrl = "https://tile.openstreetmap.org/{0}/{1}/{2}.png";
        const int Z = 18;               // map zoom: streets and buildings
        const float TilePx = 420f;      // a 256-pixel map tile, drawn this big
        const float ViewW = 1020f, ViewH = 1000f, ViewY = 470f;

        public readonly GameObject root;
        readonly StoryGame host;
        readonly RectTransform view, world, tilesRt, routeRt, marker, gpsDot, cheerRt, arrivalRt;
        readonly Text stopTx, nameTx, distTx, stepsTx, hintTx, cheerTx, arrivalTitle, arrivalBody, creditTx;
        readonly RectTransform meterFill; readonly Image meterImg;
        readonly Dictionary<long, RawImage> tiles = new Dictionary<long, RawImage>();
        readonly HashSet<long> asked = new HashSet<long>();
        readonly List<GameObject> pins = new List<GameObject>();
        bool stepTap, arrivalOk, finishNow;

        // the search: real-world origin, the stops (metres east, north of the start), which stop is next
        bool realMap, hasRoute;
        double lat0, lon0, px0, py0, mpp = 1.0;    // origin in world pixels at zoom Z, metres per world pixel
        readonly List<Vector2> stops = new List<Vector2>();
        readonly List<string> stopNames = new List<string>(), stopNotes = new List<string>();
        int next;                       // the stop walked to now
        Vector2 here;                   // where the marker is (metres)
        int totalSteps;
        float totalTime;

        static readonly string[] Cheers =
        {
            "You can do this!", "Every step counts.", "No need to rush. Take your time.",
            "Look up for a moment: what do you see on your street?", "You're doing great.",
            "Take a break if you need one. Snow will wait.", "Keep going, nice and steady.",
            "Is there a tree, a shop or a bench near you? Snow likes places like that.",
        };
        static readonly string[] AlmostCheers = { "You're almost there!", "Just a few more steps!", "Nearly there. Well done." };

        public MapGame(StoryGame host, Transform parent)
        {
            this.host = host;
            var rt = UIKit.Node("Map", parent); UIKit.Stretch(rt);
            root = rt.gameObject;
            root.AddComponent<Image>().color = UIKit.Hex("EDE3D3");
            var paper = UIKit.Node("Paper", rt); UIKit.Stretch(paper);
            var pp = paper.gameObject.AddComponent<RawImage>(); pp.texture = Resources.Load<Texture2D>("Phone/phone_bg"); pp.raycastTarget = false;
            pp.enabled = pp.texture != null; pp.color = new Color(1f, 1f, 1f, 0.7f);

            // where to: the stop and how far
            var head = UIKit.Box("Head", rt, new Color(1f, 0.98f, 0.93f, 0.95f)); UIKit.Place(head.rectTransform, 30, 220, 1020, 230); head.raycastTarget = false;
            stopTx = UIKit.Label(head.transform, "Stop", "", 36, UIKit.Smoke, FontStyle.Bold, TextAnchor.UpperLeft);
            UIKit.Place(stopTx.rectTransform, 36, 22, 640, 50);
            nameTx = UIKit.Label(head.transform, "Name", "", 64, UIKit.Ink, FontStyle.Bold, TextAnchor.UpperLeft, true);
            UIKit.Place(nameTx.rectTransform, 36, 76, 620, 140);
            nameTx.resizeTextForBestFit = true; nameTx.resizeTextMinSize = 36; nameTx.resizeTextMaxSize = 64;
            distTx = UIKit.Label(head.transform, "Dist", "", 96, UIKit.Hex("B5472B"), FontStyle.Bold, TextAnchor.MiddleRight);
            UIKit.Place(distTx.rectTransform, 640, 30, 350, 120);
            var togo = UIKit.Label(head.transform, "ToGo", "to go", 34, UIKit.Smoke, FontStyle.Bold, TextAnchor.UpperRight);
            UIKit.Place(togo.rectTransform, 640, 150, 350, 50);

            // the map
            var frame = UIKit.Box("Frame", rt, UIKit.Hex("3B342C")); UIKit.Place(frame.rectTransform, 30 - 6, ViewY - 6, ViewW + 12, ViewH + 12); frame.raycastTarget = false;
            view = UIKit.Node("View", rt); UIKit.Place(view, 30, ViewY, ViewW, ViewH);
            view.gameObject.AddComponent<RectMask2D>();
            var vbg = view.gameObject.AddComponent<Image>(); vbg.color = UIKit.Hex("E9E2D6"); vbg.raycastTarget = false;
            world = UIKit.Node("World", view); world.anchorMin = world.anchorMax = world.pivot = new Vector2(0.5f, 0.5f); world.sizeDelta = Vector2.zero;
            tilesRt = UIKit.Node("Tiles", world); tilesRt.anchorMin = tilesRt.anchorMax = tilesRt.pivot = new Vector2(0.5f, 0.5f);
            routeRt = UIKit.Node("Route", world); routeRt.anchorMin = routeRt.anchorMax = routeRt.pivot = new Vector2(0.5f, 0.5f);
            gpsDot = UIKit.Dot("GPS", world, UIKit.Blue).rectTransform; gpsDot.sizeDelta = new Vector2(34, 34); gpsDot.gameObject.SetActive(false);
            marker = UIKit.Node("You", world); marker.anchorMin = marker.anchorMax = marker.pivot = new Vector2(0.5f, 0.5f); marker.sizeDelta = new Vector2(110, 110);
            var ring = UIKit.Dot("Ring", marker, new Color(UIKit.Plum.r, UIKit.Plum.g, UIKit.Plum.b, 0.3f)); UIKit.Stretch(ring.rectTransform); ring.raycastTarget = false;
            var core = UIKit.Dot("Core", marker, UIKit.Plum); core.rectTransform.anchorMin = core.rectTransform.anchorMax = core.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            core.rectTransform.sizeDelta = new Vector2(54, 54); core.raycastTarget = false;
            var cr = core.gameObject.AddComponent<Outline>(); cr.effectColor = Color.white; cr.effectDistance = new Vector2(4, -4);
            creditTx = UIKit.Label(view, "Credit", "© OpenStreetMap contributors", 22, UIKit.Ink, FontStyle.Normal, TextAnchor.LowerRight);
            UIKit.Place(creditTx.rectTransform, ViewW - 420, ViewH - 36, 410, 32);
            var cbg = creditTx.gameObject.AddComponent<Outline>(); cbg.effectColor = new Color(1f, 1f, 1f, 0.8f);

            // the kind words, over the bottom of the map
            var cheer = UIKit.Box("Cheer", rt, new Color(1f, 0.97f, 0.86f, 0.96f)); cheerRt = cheer.rectTransform;
            UIKit.Place(cheerRt, 70, ViewY + ViewH - 190, 940, 150); cheer.raycastTarget = false;
            cheerTx = UIKit.Label(cheer.transform, "T", "", 44, UIKit.Ink, FontStyle.Bold, TextAnchor.MiddleCenter, true);
            UIKit.Stretch(cheerTx.rectTransform); cheerTx.rectTransform.offsetMin = new Vector2(24, 8); cheerTx.rectTransform.offsetMax = new Vector2(-24, -8);
            cheerRt.gameObject.SetActive(false);

            // steps, the step meter and STEP for those who tap
            stepsTx = UIKit.Label(rt, "Steps", "", 52, UIKit.Ink, FontStyle.Bold, TextAnchor.MiddleLeft);
            UIKit.Place(stepsTx.rectTransform, 50, 1500, 600, 80);
            hintTx = UIKit.Label(rt, "Hint", "", 40, UIKit.Ink, FontStyle.Normal, TextAnchor.UpperLeft, true);
            UIKit.Place(hintTx.rectTransform, 50, 1590, 600, 260);
            var mbg = UIKit.Box("Meter", rt, new Color(0f, 0f, 0f, 0.12f)); UIKit.Place(mbg.rectTransform, 690, 1500, 340, 26); mbg.raycastTarget = false;
            meterImg = UIKit.Box("Fill", mbg.transform, UIKit.Hex("5E6266")); meterImg.raycastTarget = false;
            meterFill = meterImg.rectTransform; meterFill.anchorMin = new Vector2(0f, 0f); meterFill.anchorMax = new Vector2(0f, 1f);
            meterFill.pivot = new Vector2(0f, 0.5f); meterFill.anchoredPosition = Vector2.zero; meterFill.sizeDelta = Vector2.zero;
            var sb = UIKit.Btn(rt, "Step", "STEP", UIKit.Hex("F6F7F9"), UIKit.Ink, 60);
            UIKit.Place(sb.GetComponent<RectTransform>(), 690, 1560, 340, 190);
            sb.onClick.AddListener(delegate { if (!host.Paused) stepTap = true; });

            // arriving at a stop
            var ar = UIKit.Box("Arrival", rt, new Color(0f, 0f, 0f, 0.55f), false); UIKit.Stretch(ar.rectTransform);
            arrivalRt = ar.rectTransform;
            var card = UIKit.Box("Card", ar.transform, UIKit.Cream); UIKit.Place(card.rectTransform, 80, 560, 920, 760);
            arrivalTitle = UIKit.Label(card.transform, "Title", "", 70, UIKit.Ink, FontStyle.Bold, TextAnchor.MiddleCenter, true);
            UIKit.Place(arrivalTitle.rectTransform, 40, 40, 840, 200);
            arrivalBody = UIKit.Label(card.transform, "Body", "", 44, UIKit.Ink, FontStyle.Normal, TextAnchor.UpperCenter, true);
            UIKit.Place(arrivalBody.rectTransform, 60, 260, 800, 300);
            var ok = UIKit.Btn(card.transform, "Ok", "CONTINUE", UIKit.Leaf, Color.white, 60);
            UIKit.Place(ok.GetComponent<RectTransform>(), 190, 590, 540, 130);
            ok.onClick.AddListener(delegate { arrivalOk = true; });
            arrivalRt.gameObject.SetActive(false);
            root.SetActive(false);
        }

        // ---------- testing in the editor ----------
        public void TestStep() { stepTap = true; }
        public void TestFinish() { finishNow = true; arrivalOk = true; }
        public bool RealMap { get { return realMap; } }
        public int TileCount { get { return tiles.Count; } }

        // ---------- the map ----------
        static double WorldX(double lon) { return (lon + 180.0) / 360.0 * 256.0 * (1 << Z); }
        static double WorldY(double lat)
        {
            double r = lat * Mathf.Deg2Rad;
            return (1.0 - System.Math.Log(System.Math.Tan(r) + 1.0 / System.Math.Cos(r)) / System.Math.PI) / 2.0 * 256.0 * (1 << Z);
        }

        /// <summary>Metres (east, north of the start) on the map, in canvas units.</summary>
        Vector2 C(Vector2 m) { return new Vector2((float)(m.x / mpp) * TilePx / 256f, (float)(m.y / mpp) * TilePx / 256f); }

        Vector2 MetresFromStart(double lat, double lon)
        {
            double e = (lon - lon0) * 111320.0 * System.Math.Cos(lat0 * Mathf.Deg2Rad);
            double n = (lat - lat0) * 110574.0;
            return new Vector2((float)e, (float)n);
        }

        void ClearMap()
        {
            foreach (var t in tiles.Values) if (t != null) { if (t.texture != null) Object.Destroy(t.texture); Object.Destroy(t.gameObject); }
            tiles.Clear(); asked.Clear();
            for (int i = tilesRt.childCount - 1; i >= 0; i--) Object.Destroy(tilesRt.GetChild(i).gameObject);
        }

        /// <summary>Asks for the map tiles around the marker that are not there yet.</summary>
        void NeedTiles()
        {
            if (!realMap) return;
            var c = C(here);
            double cx = px0 + c.x * 256f / TilePx, cy = py0 - c.y * 256f / TilePx;
            int tx = (int)(cx / 256.0), ty = (int)(cy / 256.0);
            int rx = Mathf.CeilToInt(ViewW * 0.5f / TilePx) + 1, ry = Mathf.CeilToInt(ViewH * 0.5f / TilePx) + 1;
            for (int x = tx - rx; x <= tx + rx; x++)
                for (int y = ty - ry; y <= ty + ry; y++)
                {
                    long key = ((long)x << 32) | (uint)y;
                    if (asked.Contains(key)) continue;
                    asked.Add(key);
                    host.StartCoroutine(Fetch(x, y, key));
                }
        }

        IEnumerator Fetch(int x, int y, long key)
        {
            string url = string.Format(TileUrl, Z, x, y);
            using (var r = UnityWebRequestTexture.GetTexture(url))
            {
                r.SetRequestHeader("User-Agent", "StoryInStock/1.0 (museum game)");
                r.timeout = 12;
                yield return r.SendWebRequest();
                if (r.result != UnityWebRequest.Result.Success || root == null) yield break;
                var tex = DownloadHandlerTexture.GetContent(r);
                if (tex == null) yield break;
                tex.wrapMode = TextureWrapMode.Clamp;
                var n = UIKit.Node("Tile", tilesRt); n.anchorMin = n.anchorMax = new Vector2(0.5f, 0.5f); n.pivot = new Vector2(0f, 1f);
                n.sizeDelta = new Vector2(TilePx + 1f, TilePx + 1f);
                n.anchoredPosition = new Vector2((float)((x * 256.0 - px0) / 256.0 * TilePx), -(float)((y * 256.0 - py0) / 256.0 * TilePx));
                var ri = n.gameObject.AddComponent<RawImage>(); ri.texture = tex; ri.raycastTarget = false;
                ri.color = new Color(1f, 0.97f, 0.9f, 1f);   // a little warmer, like the rest of the game
                tiles[key] = ri;
            }
        }

        /// <summary>No real map: soft streets drawn every 60 m, with a park and a pond, so it still looks like a town.</summary>
        void DrawTown()
        {
            float span = 700f, gap = 60f;
            for (float v = -span; v <= span; v += gap)
            {
                Bar(tilesRt, new Vector2(v, -span), new Vector2(v, span), 26f, UIKit.Hex("F7F3EC"));
                Bar(tilesRt, new Vector2(-span, v), new Vector2(span, v), 26f, UIKit.Hex("F7F3EC"));
            }
            var park = UIKit.Box("Park", tilesRt, UIKit.Hex("B9DDB0")); park.raycastTarget = false;
            var a = C(new Vector2(20f, 70f)); park.rectTransform.anchorMin = park.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            park.rectTransform.pivot = new Vector2(0f, 0f); park.rectTransform.anchoredPosition = a; park.rectTransform.sizeDelta = C(new Vector2(95f, 95f));
            var pond = UIKit.Dot("Pond", tilesRt, UIKit.Hex("9CC8E8")); pond.raycastTarget = false;
            pond.rectTransform.anchoredPosition = C(new Vector2(-90f, 100f)); pond.rectTransform.sizeDelta = C(new Vector2(70f, 50f));
        }

        RectTransform Bar(Transform parent, Vector2 ma, Vector2 mb, float width, Color col)
        {
            var img = UIKit.Box("Bar", parent, col, false); img.raycastTarget = false;
            var r = img.rectTransform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            Vector2 pa = C(ma), pb = C(mb), d = pb - pa;
            r.anchoredPosition = (pa + pb) * 0.5f; r.sizeDelta = new Vector2(d.magnitude + width, width);
            r.localEulerAngles = new Vector3(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            return r;
        }

        void DrawRoute()
        {
            for (int i = routeRt.childCount - 1; i >= 0; i--) Object.Destroy(routeRt.GetChild(i).gameObject);
            foreach (var p in pins) Object.Destroy(p);
            pins.Clear();
            Vector2 prev = Vector2.zero;
            for (int i = 0; i < stops.Count; i++)
            {
                bool walked = i < next;
                Bar(routeRt, prev, stops[i], 16f, walked ? UIKit.Hex("3B342C") : new Color(0.23f, 0.2f, 0.17f, 0.45f));
                prev = stops[i];
            }
            // the start (the shop) and a numbered pin at every stop
            // the stops are close together: only the one you're heading to gets its name, and it sits on top
            Pin(Vector2.zero, "S", UIKit.Hex("5E6266"), "", false);
            for (int i = 0; i < stops.Count; i++) Pin(stops[i], (i + 1).ToString(), i < next ? UIKit.Leaf : i == next ? UIKit.Hex("DD0A0A") : UIKit.Smoke, i == next ? stopNames[i] : "", i == next);
            if (next < stops.Count) pins[pins.Count - stops.Count + next].transform.SetAsLastSibling();
            gpsDot.SetAsLastSibling(); marker.SetAsLastSibling();
        }

        void Pin(Vector2 m, string label, Color col, string name, bool big)
        {
            var n = UIKit.Node("Pin " + label, world); n.anchorMin = n.anchorMax = n.pivot = new Vector2(0.5f, 0.5f);
            n.anchoredPosition = C(m); n.sizeDelta = Vector2.zero;
            float s = big ? 92f : 70f;
            var d = UIKit.Dot("Dot", n, col); d.raycastTarget = false; d.rectTransform.sizeDelta = new Vector2(s, s); d.rectTransform.anchoredPosition = new Vector2(0, s * 0.6f);
            var o = d.gameObject.AddComponent<Outline>(); o.effectColor = Color.white; o.effectDistance = new Vector2(4, -4);
            var t = UIKit.Label(d.transform, "N", label, big ? 50 : 38, Color.white, FontStyle.Bold); UIKit.Stretch(t.rectTransform);
            if (string.IsNullOrEmpty(name)) { pins.Add(n.gameObject); return; }
            var chip = UIKit.Box("Name", n, new Color(1f, 0.98f, 0.93f, 0.92f)); chip.raycastTarget = false;
            var cr = chip.rectTransform; cr.anchorMin = cr.anchorMax = new Vector2(0.5f, 0.5f); cr.pivot = new Vector2(0.5f, 1f);
            cr.sizeDelta = new Vector2(Mathf.Max(150f, name.Length * 20f + 40f), 52f); cr.anchoredPosition = new Vector2(0f, -8f);
            var ct = UIKit.Label(chip.transform, "T", name, 32, UIKit.Ink, FontStyle.Bold); UIKit.Stretch(ct.rectTransform);
            pins.Add(n.gameObject);
        }

        // ---------- the search ----------
        IEnumerator StartLocation()
        {
            realMap = false;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.FineLocation))
            {
                UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.FineLocation);
                for (float w = 0f; w < 12f && !UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.FineLocation); w += Time.unscaledDeltaTime) yield return null;
            }
#endif
#if UNITY_EDITOR
            if (TestLat != 0.0 || TestLon != 0.0) { lat0 = TestLat; lon0 = TestLon; realMap = true; }
            yield break;
#else
            if (!Input.location.isEnabledByUser) yield break;
            if (Input.location.status != LocationServiceStatus.Running) Input.location.Start(5f, 2f);
            for (float w = 0f; w < 10f && Input.location.status == LocationServiceStatus.Initializing; w += Time.unscaledDeltaTime) yield return null;
            if (Input.location.status != LocationServiceStatus.Running) yield break;
            var d = Input.location.lastData;
            lat0 = d.latitude; lon0 = d.longitude; realMap = true;
#endif
        }

        bool Gps(out Vector2 m)
        {
            m = Vector2.zero;
#if UNITY_EDITOR
            return false;
#else
            if (!realMap || Input.location.status != LocationServiceStatus.Running) return false;
            var d = Input.location.lastData;
            m = MetresFromStart(d.latitude, d.longitude);
            return true;
#endif
        }

        void NewRoute(string mode, string[] list)
        {
            stops.Clear(); stopNames.Clear(); stopNotes.Clear();
            float leg = mode == "hard" ? HardLeg : mode == "medium" ? MediumLeg : EasyLeg;
            // the stops zig-zag away from the start, each a short walk from the one before
            float[] turns = { 55f, 140f, 20f, 115f, 40f };
            Vector2 p = Vector2.zero;
            for (int i = 0; i < list.Length; i++)
            {
                string s = list[i]; string note = "";
                int eq = s.IndexOf('='); if (eq >= 0) { note = s.Substring(eq + 1).Trim(); s = s.Substring(0, eq).Trim(); }
                float a = turns[i % turns.Length] * Mathf.Deg2Rad;
                p += new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * leg;
                stops.Add(p); stopNames.Add(s); stopNotes.Add(note);
            }
            next = 0; here = Vector2.zero; totalSteps = 0; totalTime = 0f;
            hasRoute = true;
        }

        public IEnumerator Run(string mode, string[] list)
        {
            root.SetActive(true); arrivalRt.gameObject.SetActive(false); cheerRt.gameObject.SetActive(false);
            arrivalOk = false; finishNow = false; stepTap = false;
            bool fresh = mode != "next" || !hasRoute || next >= stops.Count;
            if (fresh)
            {
                NewRoute(mode == "next" ? "easy" : mode, list != null && list.Length > 0 ? list : new[] { "Keep searching" });
                ClearMap();
                hintTx.text = "Finding where you are...";
                yield return StartLocation();
                if (realMap) { px0 = WorldX(lon0); py0 = WorldY(lat0); mpp = 156543.03392 * System.Math.Cos(lat0 * Mathf.Deg2Rad) / (1 << Z); }
                else mpp = 0.6;   // the drawn town
                if (!realMap) DrawTown();
                creditTx.gameObject.SetActive(realMap);
            }
            DrawRoute();
            Motion.Begin();
            for (float w = 0f; w < 1f && !Motion.Available; w += Time.unscaledDeltaTime) yield return null;

            Vector2 from = next == 0 ? Vector2.zero : stops[next - 1], to = stops[next];
            float legLen = Vector2.Distance(from, to), prog = 0f, shownDist = legLen, t = 0f, lastStep = -9f, cheerAt = 6f, cheerLeft = 0f;
            float base1 = 1f, bounce = 0f, aUp = 0f, pulse = 0f; bool armed = true, almost = false;
            int legSteps = 0;
            stopTx.text = "STOP " + (next + 1) + " OF " + stops.Count;
            nameTx.text = stopNames[next];
            hintTx.text = Motion.Available ? "Walk with the phone in your hand, or walk on the spot. Snow could be anywhere!" : "Tap STEP to walk.";
            Cheer(next == 0 ? "Let's go! No need to rush." : "On to the next place. You can do this!");
            cheerLeft = 4f;

            while (true)
            {
                if (host.Paused) { yield return null; continue; }
                float dt = Time.unscaledDeltaTime; t += dt; totalTime += dt;
                bool step = false;
                if (Motion.Available)
                {
                    float gf = Motion.GForce;
                    if (gf > 0.2f)
                    {
                        base1 = Mathf.Lerp(base1, gf, 1f - Mathf.Exp(-dt / 1.5f));
                        bounce = Mathf.Lerp(bounce, gf - base1, 1f - Mathf.Exp(-dt / 0.035f));
                    }
                    if (armed && bounce > StepStrength && t - lastStep > StepGap) { step = true; armed = false; }
                    if (bounce < StepStrength * 0.2f) armed = true;
                    aUp = Mathf.Max(aUp - dt * 2.5f, Mathf.Clamp01(bounce / StepStrength));
                }
                if (stepTap) { step = true; stepTap = false; }
                if (step)
                {
                    legSteps++; totalSteps++; lastStep = t; pulse = 1f; aUp = 1f;
                    host.Tone(260f, 0f, 0.06f, 0.035f); Motion.Buzz(15);
                }
                // the steps, or the real distance walked towards the stop (GPS), whichever is further
                float bySteps = legSteps * StepMetres / Mathf.Max(1f, legLen);
                Vector2 g; float byGps = 0f;
                if (Gps(out g))
                {
                    gpsDot.gameObject.SetActive(true); gpsDot.anchoredPosition = C(g);
                    byGps = Mathf.Clamp01(1f - Vector2.Distance(g, to) / Mathf.Max(1f, legLen));
                }
                prog = Mathf.Max(prog, Mathf.Clamp01(Mathf.Max(bySteps, byGps)));
                if (finishNow) prog = 1f;
                here = Vector2.Lerp(from, to, prog);

                // the map follows you
                marker.anchoredPosition = C(here);
                world.anchoredPosition = Vector2.Lerp(world.anchoredPosition, -C(here), 1f - Mathf.Exp(-dt * 4f));
                var dir = to - from; marker.localEulerAngles = new Vector3(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
                pulse = Mathf.MoveTowards(pulse, 0f, dt * 4f);
                marker.localScale = Vector3.one * (1f + pulse * 0.15f + Mathf.Sin(t * 3f) * 0.03f);
                NeedTiles();

                shownDist = Mathf.MoveTowards(shownDist, legLen * (1f - prog), dt * 40f);
                distTx.text = Mathf.CeilToInt(shownDist) + " m";
                stepsTx.text = "Steps: " + totalSteps;
                meterFill.sizeDelta = new Vector2(340f * aUp, 0f);
                meterImg.color = pulse > 0.5f ? UIKit.Leaf : UIKit.Hex("5E6266");

                // kind words now and then, and when the stop is close
                cheerLeft -= dt;
                if (cheerLeft <= 0f) cheerRt.gameObject.SetActive(false);
                if (!almost && prog >= 0.75f) { almost = true; Cheer(AlmostCheers[Random.Range(0, AlmostCheers.Length)]); cheerLeft = 4f; cheerAt = t + 12f; }
                else if (t > cheerAt) { Cheer(Cheers[Random.Range(0, Cheers.Length)]); cheerLeft = 4.5f; cheerAt = t + Random.Range(11f, 16f); }
                if (cheerRt.gameObject.activeSelf) { float k = Mathf.Clamp01(cheerLeft * 3f); cheerRt.localScale = new Vector3(1f, Mathf.Lerp(0.6f, 1f, k), 1f); }

                if (prog >= 1f) break;
                yield return null;
            }

            // there
            next++;
            DrawRoute();
            distTx.text = "0 m";
            Motion.Buzz(400); host.Tone(523f, 784f, 0.3f, 0.06f);
            cheerRt.gameObject.SetActive(false);
            yield return host.Wait(0.6f);
            string note = stopNotes[next - 1];
            arrivalTitle.text = stopNames[next - 1];
            arrivalBody.text = (note.Length > 0 ? note + "\n\n" : "") +
                               "<size=36>Steps so far: <b>" + totalSteps + "</b>   Time: <b>" + Mathf.RoundToInt(totalTime / 60f * 10f) / 10f + " min</b></size>";
            arrivalRt.gameObject.SetActive(true); arrivalRt.SetAsLastSibling();
            float shownAt = Time.unscaledTime;
            while (!arrivalOk && Time.unscaledTime - shownAt < 40f) yield return null;
            arrivalRt.gameObject.SetActive(false);
            if (next >= stops.Count)
            {
                hasRoute = false;
#if !UNITY_EDITOR
                Input.location.Stop();
#endif
            }
            root.SetActive(false);
        }

        void Cheer(string s)
        {
            cheerTx.text = s;
            cheerRt.gameObject.SetActive(true); cheerRt.SetAsLastSibling();
            host.Tone(880f, 1175f, 0.12f, 0.03f);
        }
    }
}

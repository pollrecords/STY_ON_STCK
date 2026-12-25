using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace StoryInStock
{
    /// <summary>
    /// Miss Cathy and Snow's walks on a REAL map: the player's own streets (OpenStreetMap, around where the phone is).
    /// Every stop stands at the matching real place (StoryPlaces: a real park, its pond and playground, the river, the
    /// east side of town; Miss Cathy's house is always the same spot), and the way there follows the real streets, with turns.
    ///  @map easy | Uncle Chen | East side of town    starts a walk with these stops and goes to the first one
    ///  @map next                                      walks on to the next stop of the same walk
    ///  A stop can carry a note shown on arrival:  Park=Snow stopped to play in the park for a while.
    /// Each part of the walk takes a fixed number of steps (a step on the spot covers more ground than a real one); when the
    /// player really walks there, GPS counts too. No GPS or no internet: a drawn town with the same places.
    /// </summary>
    public class MapGame
    {
        // how many steps each part of a walk takes. Home with Snow: the long road is easy (gentle steps), the shortcut is
        // shorter but goes uphill through the park (HardStep = how much stronger a step must be)
        public static int EasySteps = 50, MediumSteps = 60, HardSteps = 75, LongRoadSteps = 90, ShortcutSteps = 38;
        public static float HardStep = 1.5f;
        // the pedometer (same as the walk home): extra g on the bounce of a step, the shortest time between steps
        public static float StepStrength = 0.09f, StepGap = 0.28f;
        public static string TileUrl = "https://tile.openstreetmap.org/{0}/{1}/{2}.png";
        int Z = 18;                     // map zoom: streets and buildings (a longer way shows more of the town)
        const float TilePx = 420f;      // a 256-pixel map tile, drawn this big
        const float ViewW = 1020f, ViewH = 1000f, ViewY = 470f;

        public readonly GameObject root;
        readonly StoryGame host;
        readonly RectTransform view, world, tilesRt, routeRt, marker, cheerRt, arrivalRt;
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
        StoryPlaces places;             // where the story happens around here
        Vector2 start; bool goingHome; string walkMode = "easy";
        readonly List<Vector2> way = new List<Vector2>(); readonly List<float> along = new List<float>();   // the way to the next stop, and the metres up to each point
        class Turn { public float at; public string words; }
        readonly List<Turn> turns = new List<Turn>();
        readonly RectTransform snowPic, spot;   // spot: how far the steps have brought you along the way
        // the player's real place, live
        bool live; Vector2 liveAt, liveShown; float liveErr = 20f, offWay, doneBefore; double liveStamp;
        readonly RectTransform errRing; readonly Text whereTx;
        readonly List<RectTransform> walked = new List<RectTransform>();
        /// <summary>Tests without a phone: a made-up walk in metres from the shop.</summary>
        public static Vector2? TestGps;
        Vector2 here;                   // where the marker is (metres)
        int totalSteps;
        float totalTime;

        static readonly string[] Cheers =
        {
            "You can do this!", "Every step counts.", "No need to rush. Take your time.", "You're doing great.",
            "Keep going, nice and steady.", "Take a break if you need one.",
        };
        // looking for Snow (chapter 2) and walking home with her (chapter 1)
        static readonly string[] SearchCheers = { "Is there a tree, a shop or a bench near you? Snow likes places like that.", "Listen... was that a meow?", "Look up for a moment: what do you see on your street?" };
        static readonly string[] HomeCheers = { "Snow is right beside you.", "Snow looks up at you. Meow!", "Her tail is up. Snow likes this walk." };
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
            spot = UIKit.Dot("Spot", world, UIKit.Hex("4B6BD6")).rectTransform; spot.sizeDelta = new Vector2(40, 40); spot.gameObject.SetActive(false);
            var so = spot.gameObject.AddComponent<Outline>(); so.effectColor = Color.white; so.effectDistance = new Vector2(4, -4);
            var er = UIKit.Dot("Accuracy", world, new Color(UIKit.Plum.r, UIKit.Plum.g, UIKit.Plum.b, 0.13f)); er.raycastTarget = false; errRing = er.rectTransform; errRing.gameObject.SetActive(false);
            marker = UIKit.Node("You", world); marker.anchorMin = marker.anchorMax = marker.pivot = new Vector2(0.5f, 0.5f); marker.sizeDelta = new Vector2(110, 110);
            var ring = UIKit.Dot("Ring", marker, new Color(UIKit.Plum.r, UIKit.Plum.g, UIKit.Plum.b, 0.3f)); UIKit.Stretch(ring.rectTransform); ring.raycastTarget = false;
            var core = UIKit.Dot("Core", marker, UIKit.Plum); core.rectTransform.anchorMin = core.rectTransform.anchorMax = core.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            core.rectTransform.sizeDelta = new Vector2(54, 54); core.raycastTarget = false;
            var cr = core.gameObject.AddComponent<Outline>(); cr.effectColor = Color.white; cr.effectDistance = new Vector2(4, -4);
            var sp = UIKit.Node("Snow", world); sp.anchorMin = sp.anchorMax = sp.pivot = new Vector2(0.5f, 0.5f); sp.sizeDelta = new Vector2(120, 120); snowPic = sp;
            var si = sp.gameObject.AddComponent<RawImage>(); si.texture = Resources.Load<Texture2D>("Walk/snow"); si.raycastTarget = false;
            if (si.texture != null && si.texture.width > 0) sp.sizeDelta = new Vector2(120f, 120f * si.texture.height / si.texture.width);
            // where you really are, live: over the top of the map
            var wb = UIKit.Box("Where", view, new Color(0.36f, 0.25f, 0.55f, 0.92f)); UIKit.Place(wb.rectTransform, 20, 18, 620, 64); wb.raycastTarget = false;
            whereTx = UIKit.Label(wb.transform, "T", "", 34, Color.white, FontStyle.Bold, TextAnchor.MiddleLeft); UIKit.Stretch(whereTx.rectTransform); whereTx.rectTransform.offsetMin = new Vector2(24, 4); whereTx.rectTransform.offsetMax = new Vector2(-16, -4);
            whereTx.resizeTextForBestFit = true; whereTx.resizeTextMinSize = 24; whereTx.resizeTextMaxSize = 34; wb.gameObject.SetActive(false);
            creditTx = UIKit.Label(view, "Credit", "© OpenStreetMap contributors, OpenMapTiles", 22, UIKit.Ink, FontStyle.Normal, TextAnchor.LowerRight);
            UIKit.Place(creditTx.rectTransform, ViewW - 560, ViewH - 36, 550, 32);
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
        public string TestPlaces { get { return places == null ? "none" : places.Tell(); } }
        public string TestWay { get { var s = new System.Text.StringBuilder(); s.Append(stopNames.Count > next ? stopNames[next] : "-").Append(" ").Append(along.Count > 0 ? along[along.Count - 1].ToString("0") : "0").Append(" m, zoom " + Z + ": "); foreach (var t in turns) s.Append(t.words + " (" + t.at.ToString("0") + "); "); return s.ToString(); } }
        public static bool TestOffline;

        // ---------- the map ----------
        double WorldX(double lon) { return (lon + 180.0) / 360.0 * 256.0 * (1 << Z); }
        double WorldY(double lat)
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

        /// <summary>No real map: the story's own town, drawn (the same places: park, pond, playground, river).</summary>
        void DrawTown()
        {
            foreach (var l in places.parks) Patch(tilesRt, l.ring, UIKit.Hex("B9DDB0"));
            foreach (var l in places.streams) for (int i = 1; i < l.pts.Count; i++) Bar(tilesRt, l.pts[i - 1], l.pts[i], 90f, UIKit.Hex("9CC8E8"));
            foreach (var l in places.roads) Bar(tilesRt, l.pts[0], l.pts[l.pts.Count - 1], 26f, UIKit.Hex("F7F3EC"));
            foreach (var l in places.ponds) Patch(tilesRt, l.ring, UIKit.Hex("9CC8E8"));
            foreach (var r in new[] { 0f, 90f }) { var s = Bar(tilesRt, places.playground - new Vector2(7f, 0f), places.playground + new Vector2(7f, 0f), 12f, UIKit.Hex("E9A45B")); s.localEulerAngles = new Vector3(0f, 0f, r); }
        }

        /// <summary>A place the story has but this neighbourhood doesn't (a pond, a river): painted on the real map.</summary>
        void PaintMissing()
        {
            foreach (var p in places.painted)
            {
                if (p.Key == "Park") Patch(tilesRt, places.park.ring, new Color(0.72f, 0.87f, 0.69f, 0.85f));
                else if (p.Key == "Pond") Patch(tilesRt, Round(p.Value, 13f, 9f), new Color(0.6f, 0.78f, 0.91f, 0.95f));
                else if (p.Key == "Playground") Patch(tilesRt, Round(p.Value, 9f, 9f), new Color(0.95f, 0.75f, 0.45f, 0.9f));
                else { var l = places.streams[places.streams.Count - 1]; for (int i = 1; i < l.pts.Count; i++) Bar(tilesRt, l.pts[i - 1], l.pts[i], 70f, new Color(0.6f, 0.78f, 0.91f, 1f)); }
            }
        }

        static List<Vector2> Round(Vector2 c, float w, float h) { var l = new List<Vector2>(); for (int i = 0; i < 18; i++) { float g = i / 18f * Mathf.PI * 2f; l.Add(c + new Vector2(Mathf.Cos(g) * w, Mathf.Sin(g) * h)); } return l; }

        /// <summary>A filled shape on the map.</summary>
        void Patch(Transform parent, List<Vector2> ring, Color col)
        {
            var n = UIKit.Node("Patch", parent); n.anchorMin = n.anchorMax = n.pivot = new Vector2(0.5f, 0.5f); n.sizeDelta = Vector2.zero;
            var s = n.gameObject.AddComponent<MapShape>(); s.raycastTarget = false; s.color = col; s.ring = new List<Vector2>(); foreach (var p in ring) s.ring.Add(C(p)); s.SetVerticesDirty();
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
            pins.Clear(); walked.Clear();
            // the way to the next stop, along the streets
            for (int i = 1; i < way.Count; i++) Bar(routeRt, way[i - 1], way[i], 20f, Color.white);
            for (int i = 1; i < way.Count; i++) Bar(routeRt, way[i - 1], way[i], 12f, UIKit.Hex("4B6BD6"));
            for (int i = 1; i < way.Count; i++) { var w = Bar(routeRt, way[i - 1], way[i], 12f, UIKit.Leaf); w.gameObject.SetActive(false); walked.Add(w); }   // turns green as you go
            // the start (the shop) and a numbered pin at every stop
            // the stops are close together: only the one you're heading to gets its name, and it sits on top
            Pin(Vector2.zero, "S", UIKit.Hex("5E6266"), "Your shop", false);
            for (int i = 0; i < stops.Count; i++) Pin(stops[i], (i + 1).ToString(), i < next ? UIKit.Leaf : i == next ? UIKit.Hex("DD0A0A") : UIKit.Smoke, i == next ? stopNames[i] : "", i == next);
            if (next < stops.Count) pins[pins.Count - stops.Count + next].transform.SetAsLastSibling();
            spot.SetAsLastSibling(); snowPic.SetAsLastSibling(); errRing.SetAsLastSibling(); marker.SetAsLastSibling();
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
            // only the phone's own GPS says where we are (in the editor: the phone's, through Unity Remote). No GPS = the drawn town
#if UNITY_EDITOR
            for (float w = 0f; w < 2f && !Input.location.isEnabledByUser; w += Time.unscaledDeltaTime) yield return null;   // Unity Remote needs a moment
#endif
#if !UNITY_IOS || UNITY_EDITOR
            if (!Input.location.isEnabledByUser) yield break;   // (an iPhone only asks for permission once the location is started)
#endif
            if (Input.location.status != LocationServiceStatus.Running) Input.location.Start(1f, 0.5f);   // as exact and as often as the phone can
            for (float w = 0f; w < 25f && Input.location.status != LocationServiceStatus.Running && Input.location.status != LocationServiceStatus.Failed; w += Time.unscaledDeltaTime) yield return null;
            if (Input.location.status != LocationServiceStatus.Running) yield break;
            for (float w = 0f; w < 5f && Input.location.lastData.latitude == 0f && Input.location.lastData.longitude == 0f; w += Time.unscaledDeltaTime) yield return null;
            var d = Input.location.lastData; if (d.latitude == 0f && d.longitude == 0f) yield break;
            lat0 = d.latitude; lon0 = d.longitude; realMap = true;
        }

        /// <summary>How far the player really is from the way.</summary>
        float DistanceToWay(Vector2 g)
        {
            float best = float.MaxValue;
            for (int i = 1; i < way.Count; i++) { var d = way[i] - way[i - 1]; best = Mathf.Min(best, (way[i - 1] + d * Mathf.Clamp01(Vector2.Dot(g - way[i - 1], d) / Mathf.Max(0.01f, d.sqrMagnitude)) - g).magnitude); }
            return best;
        }
        int reroutes; public int Reroutes { get { return reroutes; } } public bool Live { get { return live; } } public string LocationState { get { return Input.location.status + " allowed " + Input.location.isEnabledByUser + " accuracy " + liveErr.ToString("0") + " m"; } }

        float MetresFrom(double lat, double lon) { return MetresFromStart(lat, lon).magnitude; }

        bool Gps(out Vector2 m)
        {
            m = Vector2.zero;
            if (TestGps.HasValue) { m = TestGps.Value; liveErr = 8f; return true; }
            if (!realMap || Input.location.status != LocationServiceStatus.Running) return false;
            var d = Input.location.lastData;
            m = MetresFromStart(d.latitude, d.longitude); liveErr = Mathf.Clamp(d.horizontalAccuracy, 4f, 120f); liveStamp = d.timestamp;
            return true;
        }

        /// <summary>The street, the park or the place the player is at right now.</summary>
        string Where()
        {
            string s = places.Place(liveAt); if (s.Length == 0) s = places.Street(liveAt, 35f);
            return s.Length > 0 ? "You are here: " + s : "You are here, live";
        }

        void NewRoute(string mode, string[] list)
        {
            stops.Clear(); stopNames.Clear(); stopNotes.Clear();
            for (int i = 0; i < list.Length; i++)
            {
                string s = list[i]; string note = "";
                int eq = s.IndexOf('='); if (eq >= 0) { note = s.Substring(eq + 1).Trim(); s = s.Substring(0, eq).Trim(); }
                stops.Add(Vector2.zero); stopNames.Add(s); stopNotes.Add(note);
            }
            walkMode = mode; goingHome = string.Join(" ", stopNames.ToArray()).ToLowerInvariant().Contains("house");
            next = 0; here = start = Vector2.zero; totalSteps = 0; totalTime = 0f; hasRoute = true;
        }

        /// <summary>Every stop at its real place; a stop the story doesn't know stands a few streets further on.</summary>
        void PlaceStops()
        {
            // in the park: the story has already walked there, the search starts at the gate
            string first = stopNames[0].ToLowerInvariant(); bool atPark = first.Contains("grass") || first.Contains("pond");
            start = atPark ? places.gate : Vector2.zero;
            for (int i = 0; i < stops.Count; i++)
            {
                Vector2 at; var was = i == 0 ? start : stops[i - 1];
                if (!places.Find(stopNames[i], i > 0 ? stopNames[i - 1] : "", out at)) at = was + new Vector2(90f, 60f);
                stops[i] = at;
            }
        }

        /// <summary>The way from the last stop to the next one, its corners, and the words for them.</summary>
        void MakeWay()
        {
            var from = live ? liveAt : next == 0 ? start : stops[next - 1];   // with GPS the way starts where you really are
            way.Clear(); along.Clear(); turns.Clear();
            way.AddRange(places.Way(from, stops[next], goingHome && walkMode == "easy"));
            if (way.Count < 2) way.Add(way[0] + new Vector2(1f, 0f));
            along.Add(0f); for (int i = 1; i < way.Count; i++) along.Add(along[i - 1] + Vector2.Distance(way[i - 1], way[i]));
            // a corner: where the way 14 m further on points somewhere else than 14 m back
            float total = along[along.Count - 1];
            for (int i = 1; i < way.Count - 1; i++)
            {
                if (along[i] < 12f || along[i] > total - 12f) continue;
                Vector2 a = way[i] - At(along[i] - 14f), b = At(along[i] + 14f) - way[i]; float g = Vector2.SignedAngle(a, b);
                if (Mathf.Abs(g) < 42f || (turns.Count > 0 && along[i] - turns[turns.Count - 1].at < 18f)) continue;
                string street = places.Street(At(along[i] + 18f));
                turns.Add(new Turn { at = along[i], words = (g > 0f ? "Turn left" : "Turn right") + (street.Length > 0 ? " onto " + street : "") });
            }
        }

        /// <summary>The spot this many metres along the way.</summary>
        Vector2 At(float m)
        {
            for (int i = 1; i < way.Count; i++) if (m <= along[i]) return Vector2.Lerp(way[i - 1], way[i], Mathf.InverseLerp(along[i - 1], along[i], m));
            return way[way.Count - 1];
        }

        /// <summary>How far along the way the player really is (GPS), 0 when they are not on it.</summary>
        float Along(Vector2 g)
        {
            float best = 30f * 30f, at = 0f;
            for (int i = 1; i < way.Count; i++)
            {
                var d = way[i] - way[i - 1]; float t = Mathf.Clamp01(Vector2.Dot(g - way[i - 1], d) / Mathf.Max(0.01f, d.sqrMagnitude)); float k = (way[i - 1] + d * t - g).sqrMagnitude;
                if (k < best) { best = k; at = along[i - 1] + d.magnitude * t; }
            }
            return at;
        }

        int StepsFor() { return goingHome ? (walkMode == "easy" ? LongRoadSteps : ShortcutSteps) : walkMode == "hard" ? HardSteps : walkMode == "medium" ? MediumSteps : EasySteps; }

        /// <summary>A walk goes on after the story was left: the same stops, the ones before already done.</summary>
        public void Resume(string mode, string[] list, int done) { if (hasRoute && next == done && next < stops.Count) return; hasRoute = false; resumeMode = mode; resumeList = list; resumeAt = done; }
        string resumeMode; string[] resumeList; int resumeAt;

        public IEnumerator Run(string mode, string[] list)
        {
            root.SetActive(true); arrivalRt.gameObject.SetActive(false); cheerRt.gameObject.SetActive(false);
            arrivalOk = false; finishNow = false; stepTap = false;
            bool fresh = mode != "next" || !hasRoute || next >= stops.Count;
            if (fresh)
            {
                bool goOn = mode == "next" && resumeList != null;
                NewRoute(goOn ? resumeMode : mode == "next" ? "easy" : mode, goOn ? resumeList : list != null && list.Length > 0 ? list : new[] { "Keep searching" });
                if (goOn) next = Mathf.Min(resumeAt, stops.Count - 1);
                ClearMap(); way.Clear(); DrawRoute(); foreach (var p in pins) p.SetActive(false);
                marker.gameObject.SetActive(false); snowPic.gameObject.SetActive(false); errRing.gameObject.SetActive(false); spot.gameObject.SetActive(false); whereTx.transform.parent.gameObject.SetActive(false);
                stopTx.text = ""; nameTx.text = "Opening the map..."; distTx.text = ""; stepsTx.text = "";
                hintTx.text = "Finding where you are. This can take a moment indoors.";
                yield return StartLocation();
                if (realMap && TestOffline) realMap = false;
                if (realMap && (places == null || !places.Real || MetresFrom(places.Lat0, places.Lon0) > 150f))
                {
                    bool ok = false; var p = new StoryPlaces(); yield return p.Load(lat0, lon0, b => ok = b);
                    realMap = ok; if (ok) places = p;
                }
                else if (realMap) { lat0 = places.Lat0; lon0 = places.Lon0; }   // the same neighbourhood: every place stays where it was
                if (!realMap) places = StoryPlaces.StoryTown();
                PlaceStops();
                float reach = 0f; for (int i = 0; i < stops.Count; i++) reach = Mathf.Max(reach, Vector2.Distance(i == 0 ? start : stops[i - 1], stops[i]));
                Z = reach > 750f ? 16 : reach > 300f ? 17 : 18;
                if (realMap) { px0 = WorldX(lon0); py0 = WorldY(lat0); mpp = 156543.03392 * System.Math.Cos(lat0 * Mathf.Deg2Rad) / (1 << Z); }
                else mpp = reach > 300f ? 1.0 : 0.7;   // the drawn town
                if (!realMap) DrawTown(); else PaintMissing();
                creditTx.gameObject.SetActive(realMap); marker.gameObject.SetActive(true);
                here = next == 0 ? start : stops[next - 1]; world.anchoredPosition = -C(here);
            }
            resumeList = null;
            live = Gps(out liveAt); offWay = doneBefore = 0f; liveShown = liveAt; if (live) { here = liveAt; world.anchoredPosition = -C(here); }
            errRing.gameObject.SetActive(live); spot.gameObject.SetActive(live); whereTx.transform.parent.gameObject.SetActive(live); float whereAt = 0f;
            MakeWay(); DrawRoute();
            Motion.Begin();
            for (float w = 0f; w < 1f && !Motion.Available; w += Time.unscaledDeltaTime) yield return null;

            bool uphill = goingHome && walkMode == "hard"; float strength = StepStrength * (uphill ? HardStep : 1f);
            float legLen = Mathf.Max(1f, along[along.Count - 1]), need = StepsFor(), turnShown = -1f, rest = 1f, shownProg = 0f, prog = 0f, shownDist = legLen, t = 0f, lastStep = -9f, cheerAt = 6f, cheerLeft = 0f;
            float base1 = 1f, bounce = 0f, aUp = 0f, pulse = 0f; bool armed = true, almost = false;
            int legSteps = 0;
            stopTx.text = "STOP " + (next + 1) + " OF " + stops.Count;
            nameTx.text = stopNames[next];
            string how = !Motion.Available ? "Tap STEP to walk." : uphill ? "The shortcut goes uphill: lift your knees!" : "Walk with the phone in your hand, or walk on the spot.";
            snowPic.gameObject.SetActive(goingHome); snowPic.anchoredPosition = C(here);
            Cheer(goingHome ? (next > 0 ? "Come on, Snow. Not far now!" : uphill ? "Through the park! Snow comes with you." : "The long, quiet road. Snow comes with you.") : next == 0 ? "Let's go and find Snow! No need to rush." : "On to the next place. You can do this!");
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
                    if (armed && bounce > strength && t - lastStep > StepGap) { step = true; armed = false; }
                    if (bounce < strength * 0.2f) armed = true;
                    aUp = Mathf.Max(aUp - dt * 2.5f, Mathf.Clamp01(bounce / strength));
                }
                if (stepTap) { step = true; stepTap = false; }
                if (step)
                {
                    legSteps++; totalSteps++; lastStep = t; pulse = 1f; aUp = 1f;
                    host.Tone(260f, 0f, 0.06f, 0.035f); Motion.Buzz(15);
                }
                // the steps, or the real distance walked towards the stop (GPS), whichever is further
                float bySteps = legSteps / need;
                Vector2 g; float byGps = 0f;
                if (Gps(out g))
                {
                    if (!live)
                    {   // the signal came back: go on from the real place
                        live = true; liveShown = g; errRing.gameObject.SetActive(true); spot.gameObject.SetActive(true); whereTx.transform.parent.gameObject.SetActive(true);
                    }
                    liveAt = g; float along1 = Along(g);
                    if (Vector2.Distance(g, stops[next]) < Mathf.Max(15f, Mathf.Min(liveErr, 25f)) && legLen > 30f) byGps = 1f;   // really there
                    else if (legLen > 1f) byGps = along1 / legLen;
                    // really walking another way: a new way from here, like a navigation app
                    float off = DistanceToWay(g); offWay = off > Mathf.Max(40f, liveErr * 1.5f) ? offWay + dt : 0f;
                    if (offWay > 4f)
                    {
                        offWay = 0f; doneBefore = prog; MakeWay(); DrawRoute(); legLen = Mathf.Max(1f, along[along.Count - 1]); turnShown = -1f; byGps = 0f; reroutes++;
                        rest = 1f - doneBefore; Cheer("A new way from here. No problem!"); cheerLeft = 3.5f;
                    }
                    if (t > whereAt) { whereAt = t + 1.5f; whereTx.text = Where(); }
                }
                else if (live) { live = false; errRing.gameObject.SetActive(false); spot.gameObject.SetActive(false); whereTx.transform.parent.gameObject.SetActive(false); }
                prog = Mathf.Max(prog, Mathf.Clamp01(Mathf.Max(bySteps, byGps >= 1f ? 1f : doneBefore + rest * byGps)));
                if (finishNow) prog = 1f;
                shownProg = Mathf.MoveTowards(shownProg, prog, dt * Mathf.Max(0.04f, (prog - shownProg) * 5f));
                float m = Mathf.InverseLerp(1f - rest, 1f, shownProg) * legLen; var walkAt = At(m);
                // you: with GPS your real place, live; without it, as far as your steps have brought you
                liveShown = Vector2.Lerp(liveShown, liveAt, 1f - Mathf.Exp(-dt * 3f)); here = live ? liveShown : walkAt;

                // the map follows you
                marker.anchoredPosition = C(here);
                if (live) { errRing.anchoredPosition = C(here); float e = Mathf.Max(120f, C(new Vector2(liveErr * 2f, 0f)).x); errRing.sizeDelta = Vector2.Lerp(errRing.sizeDelta, new Vector2(e, e), dt * 3f); spot.anchoredPosition = C(walkAt); }
                for (int i = 0; i < walked.Count; i++)
                {   // the part done turns green
                    float a = along[i], b = along[i + 1]; bool on = m > a + 0.2f; if (walked[i].gameObject.activeSelf != on) walked[i].gameObject.SetActive(on); if (!on) continue;
                    var p1 = C(way[i]); var p2 = C(Vector2.Lerp(way[i], way[i + 1], Mathf.InverseLerp(a, b, m))); walked[i].anchoredPosition = (p1 + p2) * 0.5f; walked[i].sizeDelta = new Vector2((p2 - p1).magnitude + 12f, walked[i].sizeDelta.y);
                }
                world.anchoredPosition = Vector2.Lerp(world.anchoredPosition, -C(here), 1f - Mathf.Exp(-dt * 4f));
                var dir = At(m + 6f) - At(m - 4f); marker.localEulerAngles = new Vector3(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
                pulse = Mathf.MoveTowards(pulse, 0f, dt * 4f);
                marker.localScale = Vector3.one * (1f + pulse * 0.15f + Mathf.Sin(t * 3f) * 0.03f);
                if (goingHome)
                {   // Snow trots beside you
                    var side = new Vector2(dir.y, -dir.x).normalized; float hop = prog > shownProg + 0.002f ? Mathf.Abs(Mathf.Sin(t * 7f)) * 10f : 0f;
                    snowPic.anchoredPosition = Vector2.Lerp(snowPic.anchoredPosition, C(walkAt) + (side - dir.normalized * 0.4f) * 95f + new Vector2(0f, hop), 1f - Mathf.Exp(-dt * 6f));
                }
                NeedTiles();

                // the next corner, like a navigation app
                Turn turn = null; foreach (var c in turns) if (c.at > m - 4f) { turn = c; break; }
                float until = turn != null ? Mathf.Max(0f, turn.at - m) : 0f; bool soon = turn != null && until <= Mathf.Max(30f, legLen * 0.12f);
                hintTx.text = "<b>" + (soon ? turn.words : "Straight ahead") + ".</b>\n<size=34>" + how + "</size>";
                if (soon && turn.at != turnShown) { turnShown = turn.at; Motion.Buzz(60); host.Tone(740f, 988f, 0.14f, 0.035f); }

                shownDist = legLen - m;
                distTx.text = Mathf.CeilToInt(shownDist) + " m";
                stepsTx.text = "Steps: " + totalSteps + "  <size=34>(" + Mathf.Max(0, Mathf.CeilToInt((1f - prog) * need)) + " to go)</size>";
                meterFill.sizeDelta = new Vector2(340f * aUp, 0f);
                meterImg.color = pulse > 0.5f ? UIKit.Leaf : UIKit.Hex("5E6266");

                // kind words now and then, and when the stop is close
                cheerLeft -= dt;
                if (cheerLeft <= 0f) cheerRt.gameObject.SetActive(false);
                if (!almost && prog >= 0.75f) { almost = true; Cheer(AlmostCheers[Random.Range(0, AlmostCheers.Length)]); cheerLeft = 4f; cheerAt = t + 12f; }
                else if (t > cheerAt) { var set = Random.value < 0.5f ? Cheers : goingHome ? HomeCheers : SearchCheers; Cheer(set[Random.Range(0, set.Length)]); cheerLeft = 4.5f; cheerAt = t + Random.Range(11f, 16f); }
                if (cheerRt.gameObject.activeSelf) { float k = Mathf.Clamp01(cheerLeft * 3f); cheerRt.localScale = new Vector3(1f, Mathf.Lerp(0.6f, 1f, k), 1f); }

                if (prog >= 1f && (shownProg > 0.995f || finishNow)) break;
                yield return null;
            }

            // there
            next++; finishNow = false; if (!live) here = stops[next - 1]; way.Clear(); along.Clear(); turns.Clear();
            DrawRoute();
            distTx.text = "0 m";
            Motion.Buzz(400); host.Tone(523f, 784f, 0.3f, 0.06f);
            cheerRt.gameObject.SetActive(false);
            yield return host.Wait(0.6f);
            string note = stopNotes[next - 1];
            arrivalTitle.text = stopNames[next - 1];
            if (realMap && stopNames[next - 1] == "Park" && places.parkName.Length > 0 && !places.painted.ContainsKey("Park")) arrivalTitle.text += "\n<size=40>" + places.parkName + "</size>";
            arrivalBody.text = (note.Length > 0 ? note + "\n\n" : "") +
                               "<size=36>Steps so far: <b>" + totalSteps + "</b>   Time: <b>" + Mathf.RoundToInt(totalTime / 60f * 10f) / 10f + " min</b></size>";
            arrivalRt.gameObject.SetActive(true); arrivalRt.SetAsLastSibling();
            float shownAt = Time.unscaledTime;
            while (!arrivalOk && Time.unscaledTime - shownAt < 40f) yield return null;
            arrivalRt.gameObject.SetActive(false);
            if (next >= stops.Count)
            {
                hasRoute = false;
                Input.location.Stop();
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

    /// <summary>A filled shape on the map: ear cutting, so a winding park is filled right.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class MapShape : MaskableGraphic
    {
        public List<Vector2> ring;
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); if (ring == null || ring.Count < 3) return;
            foreach (var p in ring) vh.AddVert(new Vector3(p.x, p.y), color, Vector4.zero);
            float s = 0f; for (int i = 0; i < ring.Count; i++) { var a = ring[i]; var b = ring[(i + 1) % ring.Count]; s += a.x * b.y - b.x * a.y; }
            var left = new List<int>(); for (int i = 0; i < ring.Count; i++) left.Add(s > 0f ? i : ring.Count - 1 - i);
            for (int guard = 0; left.Count > 2 && guard < 5000; guard++)
            {
                bool cut = false;
                for (int i = 0; i < left.Count && !cut; i++)
                {
                    int ia = left[(i + left.Count - 1) % left.Count], ib = left[i], ic = left[(i + 1) % left.Count]; Vector2 a = ring[ia], b = ring[ib], c = ring[ic];
                    if (Cross(b - a, c - b) <= 0f) continue; bool clear = true;
                    foreach (int k in left) { if (k == ia || k == ib || k == ic) continue; var p = ring[k]; if (Cross(b - a, p - a) >= 0f && Cross(c - b, p - b) >= 0f && Cross(a - c, p - c) >= 0f) { clear = false; break; } }
                    if (!clear) continue; vh.AddTriangle(ia, ib, ic); left.RemoveAt(i); cut = true;
                }
                if (!cut) break;
            }
        }
        static float Cross(Vector2 a, Vector2 b) { return a.x * b.y - a.y * b.x; }
    }
}

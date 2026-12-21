using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace StoryInStock
{
    /// <summary>
    /// The places of Miss Cathy and Snow's story, found on the REAL map around the player (used by MapGame):
    ///  - Park, Tall grass, Pond, Playground: a real park nearby, its pond and its playground
    ///  - Riverside: the nearest river, canal or stream;  Keep searching: further along the water
    ///  - Miss Cathy's house: always the same spot, behind the park. The shortcut goes through the park, the long road around it
    ///  - Uncle Chen: a street corner close to the shop;  East side of town: really in the east
    /// The way there follows real streets. The data are OpenStreetMap's, as vector tiles (OpenFreeMap, no key): only the
    /// map square is asked for, never the exact position. Squares are kept on the phone, so it works offline the next time.
    /// No internet: StoryTown() is a drawn town with the same places.
    /// All positions are metres (x = east, y = north) from where the search starts (the shop).
    /// </summary>
    public class StoryPlaces
    {
        public static string TileInfoUrl = "https://tiles.openfreemap.org/planet";
        const int VZ = 14; const float Radius = 1050f;

        public bool Real { get; private set; }
        public double Lat0 { get; private set; } public double Lon0 { get; private set; }
        public class Area { public List<Vector2> ring; public float size; public Vector2 mid; }
        public class Line { public List<Vector2> pts; public string name; public float cost; }
        public readonly List<Area> parks = new List<Area>(), ponds = new List<Area>(), rivers2 = new List<Area>();
        public readonly List<Line> roads = new List<Line>(), streams = new List<Line>(), names = new List<Line>();
        readonly List<Vector2> playgrounds = new List<Vector2>();
        readonly List<KeyValuePair<Vector2, string>> parkNames = new List<KeyValuePair<Vector2, string>>();

        // the street net
        readonly List<Vector2> nodes = new List<Vector2>();
        readonly List<List<KeyValuePair<int, float>>> links = new List<List<KeyValuePair<int, float>>>();
        int[] part; int mainPart;

        // the story's places
        public Area park; public string parkName = "";
        public Vector2 gate, inPark, grass, pond, playground, river, river2, house, chen, east;
        /// <summary>Places the real world does not have here (no pond in the park...): MapGame paints them on the map.</summary>
        public readonly Dictionary<string, Vector2> painted = new Dictionary<string, Vector2>();

        // ======================================================== loading
        static string template;

        /// <summary>Reads the real surroundings. done(false) = no internet and nothing kept: use StoryTown.</summary>
        public IEnumerator Load(double lat, double lon, Action<bool> done)
        {
            Lat0 = lat; Lon0 = lon;
            int n = 1 << VZ; double wx = (lon + 180.0) / 360.0 * n;
            double r = lat * Math.PI / 180.0, wy = (1.0 - Math.Log(Math.Tan(r) + 1.0 / Math.Cos(r)) / Math.PI) / 2.0 * n;
            double metres = 40075016.686 * Math.Cos(r) / n;   // one square, in metres
            double reach = Radius / metres;
            string dir = Path.Combine(Application.persistentDataPath, "map"); Directory.CreateDirectory(dir);
            bool any = false;
            for (int x = (int)Math.Floor(wx - reach); x <= (int)Math.Floor(wx + reach); x++)
                for (int y = (int)Math.Floor(wy - reach); y <= (int)Math.Floor(wy + reach); y++)
                {
                    string file = Path.Combine(dir, VZ + "_" + x + "_" + y + ".pbf"); byte[] data = null;
                    if (File.Exists(file)) data = File.ReadAllBytes(file);
                    else
                    {
                        if (template == null)
                            using (var q = UnityWebRequest.Get(TileInfoUrl))
                            {
                                q.SetRequestHeader("User-Agent", "StoryInStock/1.0 (museum game)"); q.timeout = 8; yield return q.SendWebRequest();
                                if (q.result != UnityWebRequest.Result.Success) { done(false); yield break; }
                                string s = q.downloadHandler.text; int a = s.IndexOf("\"tiles\":[\""), b = a < 0 ? -1 : s.IndexOf('"', a + 10);
                                if (b < 0) { done(false); yield break; }
                                template = s.Substring(a + 10, b - a - 10);
                            }
                        using (var q = UnityWebRequest.Get(template.Replace("{z}", VZ.ToString()).Replace("{x}", x.ToString()).Replace("{y}", y.ToString())))
                        {
                            q.SetRequestHeader("User-Agent", "StoryInStock/1.0 (museum game)"); q.timeout = 12; yield return q.SendWebRequest();
                            if (q.result != UnityWebRequest.Result.Success) { done(false); yield break; }
                            data = q.downloadHandler.data;
                        }
                        if (data != null && data.Length > 2 && data[0] == 0x1f && data[1] == 0x8b)
                            using (var gz = new System.IO.Compression.GZipStream(new MemoryStream(data), System.IO.Compression.CompressionMode.Decompress)) { var o = new MemoryStream(); gz.CopyTo(o); data = o.ToArray(); }
                        if (data == null) { done(false); yield break; }
                        try { File.WriteAllBytes(file, data); } catch (IOException) { }
                    }
                    try { ReadTile(data, x, y, wx, wy, metres); any = true; }
                    catch (Exception e) { Debug.LogWarning("[StoryInStock] Map square could not be read: " + e.Message); try { File.Delete(file); } catch (IOException) { } }
                    yield return null;
                }
            if (!any || roads.Count < 10) { done(false); yield break; }
            yield return null;
            try { BuildNet(); if (nodes.Count >= 20) { Choose(); Real = true; } }
            catch (Exception e) { Real = false; Debug.LogWarning("[StoryInStock] This neighbourhood could not be used, the drawn town is shown: " + e.Message); }
            done(Real);
        }

        // ---------- the vector tile format (protobuf) ----------
        struct Pb
        {
            public byte[] b; public int i, end;
            public ulong Var() { ulong r = 0; int s = 0; while (true) { byte c = b[i++]; r |= (ulong)(c & 127) << s; if (c < 128) return r; s += 7; } }
            /// <summary>The next field: its number; v = a number, or part = a piece of data.</summary>
            public bool Next(out int field, out ulong v, out Pb part)
            {
                v = 0; part = default(Pb); field = 0; if (i >= end) return false;
                ulong k = Var(); field = (int)(k >> 3);
                switch ((int)(k & 7))
                {
                    case 0: v = Var(); break;
                    case 1: i += 8; break;
                    case 5: i += 4; break;
                    case 2: int n = (int)Var(); part = new Pb { b = b, i = i, end = i + n }; i += n; break;
                    default: throw new Exception("field type");
                }
                return true;
            }
            public string Text() { return Encoding.UTF8.GetString(b, i, end - i); }
        }

        void ReadTile(byte[] data, int tx, int ty, double wx, double wy, double metres)
        {
            var all = new Pb { b = data, i = 0, end = data.Length }; int f; ulong v; Pb p;
            while (all.Next(out f, out v, out p))
            {
                if (f != 3) continue;
                string layer = ""; var q = p; int g; ulong w; Pb s;
                var keys = new List<string>(); var vals = new List<string>(); var feats = new List<Pb>(); double extent = 4096;
                while (q.Next(out g, out w, out s))
                {
                    if (g == 1) { layer = s.Text(); if (layer != "transportation" && layer != "transportation_name" && layer != "landcover" && layer != "landuse" && layer != "water" && layer != "waterway" && layer != "poi") break; }
                    else if (g == 2) feats.Add(s);
                    else if (g == 3) keys.Add(s.Text());
                    else if (g == 4) { int h; ulong x; Pb y; string t = ""; while (s.Next(out h, out x, out y)) t = h == 1 ? y.Text() : x.ToString(); vals.Add(t); }
                    else if (g == 5) extent = w;
                }
                foreach (var feat in feats) Feature(layer, feat, keys, vals, pt => new Vector2((float)((tx + pt.x / extent - wx) * metres), (float)((wy - ty - pt.y / extent) * metres)));
            }
        }

        void Feature(string layer, Pb f, List<string> keys, List<string> vals, Func<Vector2, Vector2> at)
        {
            var tag = new Dictionary<string, string>(); int type = 0, n; ulong v; Pb p, geo = default(Pb);
            while (f.Next(out n, out v, out p))
            {
                if (n == 2) while (p.i < p.end) { int k = (int)p.Var(), x = (int)p.Var(); tag[keys[k]] = vals[x]; }
                else if (n == 3) type = (int)v;
                else if (n == 4) geo = p;
            }
            string cls, sub; tag.TryGetValue("class", out cls); tag.TryGetValue("subclass", out sub); cls = cls ?? ""; sub = sub ?? "";
            string name = ""; foreach (var k in new[] { "name:en", "name_en", "name:latin", "name" }) if (name.Length == 0 && tag.TryGetValue(k, out name) == false) name = "";
            if (layer == "transportation" && (cls.Contains("construction") || cls == "motorway" || cls == "rail" || cls == "transit" || cls == "busway" || cls == "ferry" || cls == "raceway" || cls == "aerialway")) return;
            if (layer == "landcover" && sub != "park") return;
            if (layer == "landuse" && cls != "playground") return;
            if (layer == "poi" && cls != "park" && cls != "playground" && sub != "playground") return;
            if (layer == "water" && (cls == "swimming_pool" || cls == "ocean")) return;
            if (layer == "waterway" && (cls == "ditch" || cls == "drain")) return;
            if (layer == "transportation_name" && name.Length == 0) return;

            var lines = new List<List<Vector2>>(); List<Vector2> cur = null; int cx = 0, cy = 0;
            while (geo.i < geo.end)
            {
                int cmd = (int)geo.Var(), count = cmd >> 3; cmd &= 7;
                if (cmd == 7) continue;
                for (int i = 0; i < count; i++)
                {
                    int dx = (int)geo.Var(), dy = (int)geo.Var(); cx += (dx >> 1) ^ -(dx & 1); cy += (dy >> 1) ^ -(dy & 1);
                    if (cmd == 1) { cur = new List<Vector2>(); lines.Add(cur); }
                    cur.Add(at(new Vector2(cx, cy)));
                }
            }
            foreach (var l in lines)
            {
                bool near = false; foreach (var m in l) if (m.sqrMagnitude < Radius * Radius) { near = true; break; }
                if (!near) continue;
                if (layer == "poi") { if (cls == "park") { if (name.Length > 0) parkNames.Add(new KeyValuePair<Vector2, string>(l[0], name)); } else playgrounds.Add(l[0]); continue; }
                if (type == 3)
                {
                    if (layer == "transportation") continue;   // squares and plazas: the lines are enough
                    var a = MakeArea(l); if (a.size < (layer == "water" ? 60f : layer == "landcover" ? 900f : 20f)) continue;
                    if (layer == "landcover") parks.Add(a);
                    else if (layer == "landuse") playgrounds.Add(a.mid);
                    else if (cls == "river" || cls == "canal" || cls == "stream") rivers2.Add(a);
                    else ponds.Add(a);
                }
                else if (type == 2)
                {
                    var line = new Line { pts = l, name = name, cost = cls == "service" || cls == "trunk" ? 1.5f : cls == "path" || cls == "track" ? 1.15f : 1f };
                    if (layer == "transportation") roads.Add(line); else if (layer == "waterway") streams.Add(line); else if (layer == "transportation_name") names.Add(line);
                }
            }
        }

        static Area MakeArea(List<Vector2> ring)
        {
            float s = 0f; Vector2 c = Vector2.zero, o = ring[0];
            for (int i = 0; i < ring.Count; i++) { Vector2 a = ring[i] - o, b = ring[(i + 1) % ring.Count] - o; float k = a.x * b.y - b.x * a.y; s += k; c += (a + b) * k; }
            var r = new Area { ring = ring, size = s * -0.5f };   // outer rings run clockwise with north up; holes come out negative and are left out
            if (r.size < 0f) r.size = 0f;
            r.mid = Mathf.Abs(s) < 1e-3f ? o : o + c / (3f * s);
            return r;
        }

        // ======================================================== the drawn town (no internet)
        public static StoryPlaces StoryTown()
        {
            var t = new StoryPlaces();
            for (int i = -5; i <= 7; i++)
            {
                var a = new List<Vector2>(); var b = new List<Vector2>();
                for (int k = -5; k <= 7; k++)
                {
                    a.Add(new Vector2(i * 60f, k * 60f)); b.Add(new Vector2(k * 60f, i * 60f));
                }
                if (i != 2) { t.roads.Add(new Line { pts = a, name = "", cost = 1f }); t.roads.Add(new Line { pts = b, name = "", cost = 1f }); }
                else
                {   // these two streets stop at the park
                    t.roads.Add(new Line { pts = a.GetRange(0, 7), name = "", cost = 1f }); t.roads.Add(new Line { pts = a.GetRange(8, 5), name = "", cost = 1f });
                    t.roads.Add(new Line { pts = b.GetRange(0, 7), name = "", cost = 1f }); t.roads.Add(new Line { pts = b.GetRange(8, 5), name = "", cost = 1f });
                }
            }
            t.parks.Add(MakeArea(new List<Vector2> { new Vector2(70, 70), new Vector2(70, 170), new Vector2(170, 170), new Vector2(170, 70) }));
            var pondRing = new List<Vector2>(); for (int i = 0; i < 14; i++) { float g = -i / 14f * Mathf.PI * 2f; pondRing.Add(new Vector2(143f + Mathf.Cos(g) * 19f, 143f + Mathf.Sin(g) * 14f)); }
            t.ponds.Add(MakeArea(pondRing)); t.playgrounds.Add(new Vector2(145f, 90f));
            var riv = new List<Vector2>(); for (int i = -12; i <= 16; i++) riv.Add(new Vector2(i * 30f, 452f + Mathf.Sin(i * 0.55f) * 14f));
            t.streams.Add(new Line { pts = riv, name = "River", cost = 1f });
            t.BuildNet(); t.Choose(); return t;
        }

        // ======================================================== the street net
        void BuildNet()
        {
            var segs = new List<KeyValuePair<Vector2, Vector2>>(); var cost = new List<float>();
            foreach (var l in roads) for (int i = 1; i < l.pts.Count; i++)
                    if ((l.pts[i] - l.pts[i - 1]).sqrMagnitude > 0.04f && Mathf.Min(l.pts[i].sqrMagnitude, l.pts[i - 1].sqrMagnitude) < Radius * Radius) { segs.Add(new KeyValuePair<Vector2, Vector2>(l.pts[i - 1], l.pts[i])); cost.Add(l.cost); }
            // streets cross each other also where the tile has no shared point: cut them there
            const float cell = 45f; var grid = new Dictionary<long, List<int>>(); var cuts = new List<float>[segs.Count];
            Func<int, int, long> key = (x, y) => ((long)x << 32) ^ (uint)y;
            for (int s = 0; s < segs.Count; s++)
            {
                cuts[s] = new List<float> { 0f, 1f }; Vector2 a = segs[s].Key, b = segs[s].Value;
                for (int x = Mathf.FloorToInt(Mathf.Min(a.x, b.x) / cell); x <= Mathf.FloorToInt(Mathf.Max(a.x, b.x) / cell); x++)
                    for (int y = Mathf.FloorToInt(Mathf.Min(a.y, b.y) / cell); y <= Mathf.FloorToInt(Mathf.Max(a.y, b.y) / cell); y++)
                    { List<int> li; if (!grid.TryGetValue(key(x, y), out li)) grid[key(x, y)] = li = new List<int>(); li.Add(s); }
            }
            foreach (var li in grid.Values)
                for (int i = 0; i < li.Count; i++) for (int j = i + 1; j < li.Count; j++)
                    {
                        Vector2 a = segs[li[i]].Key, d = segs[li[i]].Value - a, c = segs[li[j]].Key, e = segs[li[j]].Value - c; float k = d.x * e.y - d.y * e.x;
                        if (Mathf.Abs(k) < 1e-4f) continue; var ac = c - a;
                        float t = (ac.x * e.y - ac.y * e.x) / k, u = (ac.x * d.y - ac.y * d.x) / k, ta = 2.5f / d.magnitude, ua = 2.5f / e.magnitude;   // a street that ends just short of another still joins it
                        if (t < -ta || t > 1f + ta || u < -ua || u > 1f + ua) continue;
                        cuts[li[i]].Add(Mathf.Clamp01(t)); cuts[li[j]].Add(Mathf.Clamp01(u));
                    }
            var byPlace = new Dictionary<long, int>();
            Func<Vector2, int> node = p =>
            {
                int x = Mathf.RoundToInt(p.x / 3f), y = Mathf.RoundToInt(p.y / 3f); int id;
                for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) if (byPlace.TryGetValue(key(x + dx, y + dy), out id) && (nodes[id] - p).sqrMagnitude < 9f) return id;
                id = nodes.Count; nodes.Add(p); links.Add(new List<KeyValuePair<int, float>>()); byPlace[key(x, y)] = id; return id;
            };
            for (int s = 0; s < segs.Count; s++)
            {
                cuts[s].Sort(); int prev = -1;
                foreach (float t in cuts[s])
                {
                    int id = node(Vector2.Lerp(segs[s].Key, segs[s].Value, t));
                    if (prev >= 0 && prev != id) { float len = Vector2.Distance(nodes[prev], nodes[id]) * cost[s]; links[prev].Add(new KeyValuePair<int, float>(id, len)); links[id].Add(new KeyValuePair<int, float>(prev, len)); }
                    prev = id;
                }
            }
            // the streets that hang together (not a footbridge on its own)
            part = new int[nodes.Count]; var size = new List<int> { 0 }; var todo = new Stack<int>();
            for (int i = 0; i < nodes.Count; i++)
            {
                if (part[i] != 0) continue; int id = size.Count; size.Add(0); todo.Push(i); part[i] = id;
                while (todo.Count > 0) { int a = todo.Pop(); size[id]++; foreach (var l in links[a]) if (part[l.Key] == 0) { part[l.Key] = id; todo.Push(l.Key); } }
            }
            for (int i = 1; i < size.Count; i++) if (size[i] > size[mainPart]) mainPart = i;
        }

        int Near(Vector2 p, Func<int, bool> ok = null)
        {
            int best = -1; float d = float.MaxValue;
            for (int i = 0; i < nodes.Count; i++) { if (part[i] != mainPart) continue; float k = (nodes[i] - p).sqrMagnitude; if (k < d && (ok == null || ok(i))) { d = k; best = i; } }
            return best;
        }

        /// <summary>Street distances from a point to everywhere. avoid = keep out of the park.</summary>
        float[] Spread(int from, bool avoid, out int[] prev)
        {
            var d = new float[nodes.Count]; prev = new int[nodes.Count]; for (int i = 0; i < d.Length; i++) { d[i] = float.MaxValue; prev[i] = -1; }
            var open = new SortedSet<KeyValuePair<float, int>>(Comparer<KeyValuePair<float, int>>.Create((a, b) => { int c = a.Key.CompareTo(b.Key); return c != 0 ? c : a.Value.CompareTo(b.Value); }));
            d[from] = 0f; open.Add(new KeyValuePair<float, int>(0f, from));
            while (open.Count > 0)
            {
                var top = open.Min; open.Remove(top); int a = top.Value;
                foreach (var l in links[a])
                {
                    float len = l.Value; if (avoid && park != null && Inside(park.ring, (nodes[a] + nodes[l.Key]) * 0.5f)) len *= 8f;
                    float k = top.Key + len; if (k >= d[l.Key]) continue;
                    if (d[l.Key] < float.MaxValue) open.Remove(new KeyValuePair<float, int>(d[l.Key], l.Key));
                    d[l.Key] = k; prev[l.Key] = a; open.Add(new KeyValuePair<float, int>(k, l.Key));
                }
            }
            return d;
        }

        List<Vector2> Chain(int[] prev, int to) { var l = new List<Vector2>(); for (int i = to; i >= 0; i = prev[i]) l.Add(nodes[i]); l.Reverse(); return l; }

        // ======================================================== choosing the places
        static bool Inside(List<Vector2> r, Vector2 p)
        {
            bool c = false; for (int i = 0, j = r.Count - 1; i < r.Count; j = i++) if ((r[i].y > p.y) != (r[j].y > p.y) && p.x < (r[j].x - r[i].x) * (p.y - r[i].y) / (r[j].y - r[i].y) + r[i].x) c = !c;
            return c;
        }
        static Vector2 OnLine(Vector2 p, Vector2 a, Vector2 b) { var d = b - a; float k = d.sqrMagnitude; return k < 1e-6f ? a : a + d * Mathf.Clamp01(Vector2.Dot(p - a, d) / k); }
        static Vector2 OnEdge(List<Vector2> r, Vector2 p, bool closed)
        {
            Vector2 best = r[0]; float d = float.MaxValue;
            for (int i = closed ? 0 : 1; i < r.Count; i++) { var q = OnLine(p, r[(i + r.Count - 1) % r.Count], r[i]); float k = (q - p).sqrMagnitude; if (k < d) { d = k; best = q; } }
            return best;
        }

        void Choose()
        {
            // ----- the park: near, with room to look around; best with a pond and a playground
            float best = float.MaxValue; Vector2 pondAt = Vector2.zero, playAt = Vector2.zero; bool hasPond = false, hasPlay = false;
            foreach (var a in parks)
            {
                float far = a.mid.magnitude; if (far < 70f || far > 850f || a.size < 2500f) continue;
                bool pd = false, pl = false; Vector2 pa = Vector2.zero, la = Vector2.zero;
                foreach (var w in ponds) if (Inside(a.ring, w.mid) || (OnEdge(a.ring, w.mid, true) - w.mid).magnitude < 12f) { pd = true; pa = w.mid; }
                foreach (var w in playgrounds) if (Inside(a.ring, w) || (OnEdge(a.ring, w, true) - w).magnitude < 25f) { pl = true; la = w; }
                float score = far - Mathf.Min(150f, Mathf.Sqrt(a.size)) - (pd ? 260f : 0f) - (pl ? 200f : 0f);
                if (score < best) { best = score; park = a; hasPond = pd; hasPlay = pl; pondAt = pa; playAt = la; }
            }
            if (park == null)
            {   // no park around here: the story's park, painted in
                var c = new Vector2(120f, 120f); park = new Area { ring = new List<Vector2> { c + new Vector2(-50, -50), c + new Vector2(-50, 50), c + new Vector2(50, 50), c + new Vector2(50, -50) }, size = 10000f, mid = c };
                painted["Park"] = c;
            }
            float nameAt = 160f; foreach (var n in parkNames) { float k = Inside(park.ring, n.Key) ? (n.Key - park.mid).magnitude * 0.1f : (n.Key - park.mid).magnitude; if (k < nameAt) { nameAt = k; parkName = n.Value; } }
            // spots in the park, apart from each other
            var spots = new List<Vector2>(); Vector2 lo = park.ring[0], hi = lo; foreach (var p in park.ring) { lo = Vector2.Min(lo, p); hi = Vector2.Max(hi, p); }
            for (int i = 0; i < 22; i++) for (int j = 0; j < 22; j++)
                {
                    var p = new Vector2(Mathf.Lerp(lo.x, hi.x, (i + 0.5f) / 22f), Mathf.Lerp(lo.y, hi.y, (j + 0.5f) / 22f)); if (!Inside(park.ring, p) || (OnEdge(park.ring, p, true) - p).magnitude < 4f) continue;
                    bool wet = false; foreach (var w in ponds) if (Inside(w.ring, p)) wet = true; if (!wet) spots.Add(p);
                }
            if (spots.Count == 0) spots.Add(park.mid);
            Func<Vector2[], Vector2> apart = others => { Vector2 b = spots[0]; float bd = -1f; foreach (var s in spots) { float m = float.MaxValue; foreach (var o in others) m = Mathf.Min(m, (s - o).sqrMagnitude); if (m > bd) { bd = m; b = s; } } return b; };
            int door = Near(OnEdge(park.ring, Vector2.zero, true)); gate = nodes[door];
            inPark = spots[0]; foreach (var s in spots) if ((s - park.mid).sqrMagnitude < (inPark - park.mid).sqrMagnitude) inPark = s;
            if (!hasPond) { pondAt = apart(hasPlay ? new[] { gate, playAt } : new[] { gate }); painted["Pond"] = pondAt; pond = pondAt + (inPark - pondAt).normalized * 12f; }
            else { Area w0 = null; foreach (var w in ponds) if (w.mid == pondAt) w0 = w; pond = OnEdge(w0.ring, gate, true); }
            if (!hasPlay) { playAt = apart(new[] { gate, pondAt }); painted["Playground"] = playAt; }
            playground = playAt; grass = apart(new[] { gate, pondAt, playAt });

            // ----- the river: the nearest water to walk along
            List<Vector2> water = null; bool ring = false; float wd = float.MaxValue;
            foreach (var l in streams) { float len = 0f; for (int i = 1; i < l.pts.Count; i++) len += (l.pts[i] - l.pts[i - 1]).magnitude; float k = OnEdge(l.pts, inPark, false).magnitude; if (len > 60f && k < wd) { wd = k; water = l.pts; ring = false; } }
            foreach (var a in rivers2) { float k = OnEdge(a.ring, inPark, true).magnitude; if (k < wd) { wd = k; water = a.ring; ring = true; } }
            if (water == null || wd > 1000f)
            {   // no river within a walk: the biggest lake or pond outside the park will do, else the story's river is painted in
                Area big = null; foreach (var w in ponds) if (w.size > 1500f && w.mid.magnitude < 900f && !Inside(park.ring, w.mid) && (big == null || w.size > big.size)) big = w;
                if (big != null) { water = big.ring; ring = true; }
                else
                {
                    var dir = park.mid.normalized; var side = new Vector2(-dir.y, dir.x); var c = park.mid + dir * (Mathf.Sqrt(park.size) * 0.6f + 140f); water = new List<Vector2>(); ring = false;
                    for (int i = -6; i <= 6; i++) water.Add(c + side * i * 35f + dir * Mathf.Sin(i * 0.8f) * 14f);
                    painted["Riverside"] = c; streams.Add(new Line { pts = water, name = "River", cost = 1f });
                }
            }
            Vector2 bank = OnEdge(water, inPark, ring); river = nodes[Near(bank)]; if ((river - bank).magnitude > 45f) river = bank + (park.mid - bank).normalized * 8f;
            // keep searching: further along the same water
            Vector2 on = bank; float bd2 = float.MaxValue;
            for (int i = 0; i < water.Count; i++) for (int k = 0; k < 4; k++)
                {
                    if (!ring && i == 0) continue; var p = Vector2.Lerp(water[(i + water.Count - 1) % water.Count], water[i], k / 4f); float e = Mathf.Abs((p - bank).magnitude - 170f) + (p.magnitude > 1000f ? 500f : 0f); if (e < bd2) { bd2 = e; on = p; }
                }
            river2 = nodes[Near(on)]; if ((river2 - on).magnitude > 45f) river2 = on + (park.mid - on).normalized * 8f;

            // ----- Miss Cathy's house: behind the park, seen from the shop
            var away = park.mid.normalized; float past = 0f; foreach (var p in park.ring) past = Mathf.Max(past, Vector2.Dot(p - park.mid, away));
            int home = Near(park.mid + away * (past + 60f), i => !Inside(park.ring, nodes[i]) && links[i].Count > 1); house = nodes[home < 0 ? door : home];

            // ----- Uncle Chen plays on a corner close to the shop; the east side is in the east
            int shop = Near(Vector2.zero); int[] pv; var ds = Spread(shop, false, out pv); int c1 = -1, c2 = -1; float s1 = float.MaxValue, s2 = float.MaxValue;
            for (int i = 0; i < nodes.Count; i++)
            {
                if (part[i] != mainPart || links[i].Count < 3) continue; var p = nodes[i];
                float k = Mathf.Abs(ds[i] - 150f) + (p.x > 0f ? p.x * 0.5f : 0f); if (k < s1) { s1 = k; c1 = i; }
                float off = Mathf.Abs(p.y) * 0.9f + Mathf.Abs(p.x - 330f) + (p.x < 120f ? 1000f : 0f); if (off < s2) { s2 = off; c2 = i; }
            }
            chen = nodes[c1 < 0 ? shop : c1]; east = nodes[c2 < 0 ? shop : c2];
        }

        // ======================================================== for the map game
        /// <summary>Where this stop of the story is. False = not a place of the story.</summary>
        public bool Find(string stop, string before, out Vector2 at)
        {
            string s = stop.ToLowerInvariant(); at = Vector2.zero;
            if (s.Contains("house")) at = house;
            else if (s.Contains("grass")) at = grass;
            else if (s.Contains("pond")) at = pond;
            else if (s.Contains("playground")) at = playground;
            else if (s.Contains("park")) at = inPark;
            else if (s.Contains("river") && !s.Contains("along")) at = river;
            else if (s.Contains("chen")) at = chen;
            else if (s.Contains("east")) at = east;
            else if ((before ?? "").ToLowerInvariant().Contains("river")) at = river2;
            else return false;
            return true;
        }

        /// <summary>Where the streets are reached from a spot: in the park you may walk straight over the grass to any of its edges.</summary>
        int Door(Vector2 p, float[] d)
        {
            if (!Inside(park.ring, p)) return Near(p);
            int best = -1; float bd = float.MaxValue;
            for (int i = 0; i < nodes.Count; i++)
            {
                if (part[i] != mainPart || d[i] == float.MaxValue || (!Inside(park.ring, nodes[i]) && (OnEdge(park.ring, nodes[i], true) - nodes[i]).magnitude > 25f)) continue;
                float k = d[i] + (nodes[i] - p).magnitude * 1.05f; if (k < bd) { bd = k; best = i; }
            }
            return best < 0 ? Near(p) : best;
        }

        static int Corners(List<Vector2> l)
        {
            int n = 0; float since = 99f;
            for (int i = 1; i < l.Count - 1; i++) { since += (l[i] - l[i - 1]).magnitude; if (Vector2.Angle(l[i] - l[i - 1], l[i + 1] - l[i]) > 42f && since > 18f) { n++; since = 0f; } }
            return n;
        }

        /// <summary>The way along the streets. longWay = the long, quiet road around the park, with a turn or two.</summary>
        public List<Vector2> Way(Vector2 a, Vector2 b, bool longWay)
        {
            var way = new List<Vector2> { a };
            if (Inside(park.ring, a) && Inside(park.ring, b)) { way.Add(b); return way; }
            int[] pa, pb; int na = Near(a), nb;
            if (Inside(park.ring, a)) na = Door(a, Spread(Near(b), false, out pb));
            var da = Spread(na, longWay, out pa); nb = Door(b, da); List<Vector2> mid = Chain(pa, nb);
            if (longWay)
            {   // clearly longer than the shortcut through the park: over another street, without walking back
                float cut = Length(Way(a, inPark, false)) + Length(Way(inPark, b, false)); var db = Spread(nb, true, out pb);
                if (da[nb] < cut * 1.2f || Corners(mid) < 2)
                {
                    var tries = new List<KeyValuePair<float, int>>(); var d = (b - a).normalized;
                    for (int i = 0; i < nodes.Count; i++)
                    {
                        if (part[i] != mainPart || da[i] == float.MaxValue || db[i] == float.MaxValue) continue;
                        float len = da[i] + db[i]; if (len < cut * 1.2f || len > cut * 2.4f) continue;
                        float t = Vector2.Dot(nodes[i] - a, d) / Mathf.Max(1f, (b - a).magnitude); tries.Add(new KeyValuePair<float, int>(len + Mathf.Abs(t - 0.5f) * cut, i));
                    }
                    tries.Sort((x, y) => x.Key.CompareTo(y.Key)); bool found = false;
                    for (int k = 0; k < tries.Count && k < 120 && !found; k++)
                    {
                        var l = Chain(pa, tries[k].Value); var back = Chain(pb, tries[k].Value); back.Reverse(); bool twice = false;
                        for (int i = 1; i < back.Count; i++) { if (l.Contains(back[i])) { twice = true; break; } l.Add(back[i]); }
                        if (twice) continue; int c = Corners(l); if (k == 0 || (c >= 2 && c <= 6)) { mid = l; found = c >= 2 && c <= 6; }
                    }
                }
            }
            foreach (var p in mid) if ((p - way[way.Count - 1]).sqrMagnitude > 1f) way.Add(p);
            if ((b - way[way.Count - 1]).sqrMagnitude > 1f) way.Add(b);
            return way;
        }
        static float Length(List<Vector2> l) { float s = 0f; for (int i = 1; i < l.Count; i++) s += (l[i] - l[i - 1]).magnitude; return s; }

        /// <summary>The park the player stands in ("" = none).</summary>
        public string Place(Vector2 p) { return Inside(park.ring, p) ? (parkName.Length > 0 ? parkName : "the park") : ""; }

        /// <summary>The name of the street here ("" = unknown).</summary>
        public string Street(Vector2 p, float reach = 14f)
        {
            string s = ""; float d = reach; foreach (var l in names) { float k = (OnEdge(l.pts, p, false) - p).magnitude; if (k < d) { d = k; s = l.name; } }
            return s;
        }

        public string Tell() { return "real " + Real + " nodes " + nodes.Count + " parks " + parks.Count + " ponds " + ponds.Count + " play " + playgrounds.Count + " water " + (streams.Count + rivers2.Count) + " | park '" + parkName + "' " + park.mid + " size " + park.size.ToString("0") + " gate " + gate + " grass " + grass + " pond " + pond + " play " + playground + " river " + river + " on " + river2 + " house " + house + " chen " + chen + " east " + east + " painted " + string.Join(",", painted.Keys); }
    }
}

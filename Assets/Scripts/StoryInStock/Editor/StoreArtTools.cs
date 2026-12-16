#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;

namespace StoryInStock.EditorTools
{
    /// <summary>
    /// Story in Stock / Store / Build Store From Art.
    /// The painted store comes as one long strip (8192 x 1380) that wraps around the room:
    /// left wall | counter view (POV) | right wall | back wall. Every layer is drawn on that same strip.
    /// This tool cuts each layer down to what is drawn (sharp and light), puts it on its wall of a 4-wall room,
    /// pulls the desk and everything on it forward so customers stand between the desk and the back of the store,
    /// and builds the store screen (Hub_store), the two friend cinematics, the customers and the story backgrounds.
    /// The original art lives in ArtSource/Store (folders as the artist delivered them).
    /// </summary>
    public static class StoreArtTools
    {
        public const string Source = "ArtSource/Store";
        public const string Out = "Assets/Store/Art";

        // where the walls are on the strip (pixels). Found from the wall backgrounds.
        const int Top = 35, Bottom = 1340;   // first and last row of a wall
        const float WallHeight = 3f;          // metres
        // the eye the art was painted from: the floor tiles of the counter view vanish about 2 m up the wall
        const float EyeHeight = 2f;
        static readonly Vector3 Eye = new Vector3(0f, EyeHeight, 0f);
        const float FrontPlane = 2.8f;        // painted eye to the store front (the pillars), metres: room for air and light
        const float BackWall = -1.5f;         // where the back wall stands (behind the counter camera)
        const float WallView = 1.8f;          // camera distance to a side or back wall in its view
        const float StepBack = 0.5f;          // the counter camera stands this far behind the painted eye (desk reads as a checkout)
        const float DeskDrop = 0.3f;          // the eye sits higher over the desk than in the painting (POV raised):
                                              // the desk is lowered this much, so the room, ceiling and customers sit at eye level
        const float SideView = 1.2f;          // how far the candy-side and jars-side views slide along the counter
        const float CounterSee = 3.6f;        // how much height of the store front the counter view shows (a little air above and below)
        const float WallSee = 3.3f;           // the same for the wall views
        // the room is as deep as the side-wall art is long (about 2.8 m), so these three must leave space for the
        // furniture standing off the back wall (behind the counter camera) and for the desk (behind the back-wall camera)

        class Wall
        {
            public string name, folder; public int x0, x1;
            public Vector3 origin, right, normal, eye; public Quaternion rot; public float width;
        }

        enum Kind { Wall, Outside, Desk }

        /// <summary>
        /// One layer of the art. 'push' = metres in front of its wall (toward the camera); negative = behind it
        /// (the street seen through the counter opening). Every layer is scaled for its distance, so from the painted eye
        /// the room looks exactly like the painting, but light and shadow can fall in the gaps between layers.
        /// </summary>
        class Piece
        {
            public string wall, file, name; public float push; public Kind kind; public HubClickable.Action act;
            public Piece(string wall, string file, string name, float push, Kind kind = Kind.Wall, HubClickable.Action act = HubClickable.Action.None)
            { this.wall = wall; this.file = file; this.name = name; this.push = push; this.kind = kind; this.act = act; }
            public bool desk { get { return kind == Kind.Desk; } }
        }

        static readonly Wall[] Walls =
        {
            new Wall { name = "Left", folder = "store left side", x0 = 198, x1 = 1401 },
            new Wall { name = "Counter", folder = "POV side", x0 = 1401, x1 = 3395 },
            new Wall { name = "Right", folder = "Store right side", x0 = 3395, x1 = 4595 },
            new Wall { name = "Back", folder = "Inside central side", x0 = 4595, x1 = 6606 },
        };

        // back to front on each wall, with how far each layer stands off its wall (metres)
        static readonly Piece[] Pieces =
        {
            // the counter view: the street far out, the store front (pillars, awning), then the checkout desk
            new Piece("Counter", "background (2).png", "Outside", -8f, Kind.Outside),
            new Piece("Counter", "background (1).png", "Street Floor", -4.5f, Kind.Outside),
            new Piece("Counter", "RAILING.png", "Railing", -2.6f, Kind.Outside),
            new Piece("Counter", "Merch-13.png", "Beam", -2.5f, Kind.Outside),
            new Piece("Counter", "ROOF.png", "Awning", -0.05f),
            new Piece("Counter", "WALLS.png", "Walls", 0f),
            new Piece("Counter", "Desk.png", "Desk", 1.3f, Kind.Desk),
            new Piece("Counter", "Merch-20.png", "Candy Box", 1.3f, Kind.Desk, HubClickable.Action.Candy),
            new Piece("Counter", "candy CLICKABLE (5).png", "Candy Sign", 1.3f, Kind.Desk, HubClickable.Action.Candy),
            new Piece("Counter", "candy CLICKABLE (4).png", "Bread Tray", 1.3f, Kind.Desk, HubClickable.Action.Candy),
            new Piece("Counter", "Merch-21.png", "Tray Inside", 1.3f, Kind.Desk),
            new Piece("Counter", "Merch-22.png", "Bread", 1.3f, Kind.Desk, HubClickable.Action.Candy),
            new Piece("Counter", "notebook CLICKABLE.png", "Notebook", 1.3f, Kind.Desk, HubClickable.Action.Book),
            new Piece("Counter", "candy CLICKABLE (3).png", "Jar Teal", 1.3f, Kind.Desk, HubClickable.Action.Candy),
            new Piece("Counter", "candy CLICKABLE (2).png", "Jar Blue", 1.3f, Kind.Desk, HubClickable.Action.Candy),
            new Piece("Counter", "candy CLICKABLE (1).png", "Jar Pink", 1.3f, Kind.Desk, HubClickable.Action.Candy),
            new Piece("Counter", "notebook CLICKABLE (2).png", "Pencil", 1.3f, Kind.Desk, HubClickable.Action.Book),

            // left wall: floating shelves and boxes stand off the wall, the lamp hangs further out
            new Piece("Left", "background.png", "Wall", 0f),
            new Piece("Left", "floating shelf (1).png", "Floor Board", 0.02f),
            new Piece("Left", "floating shelf (2).png", "Shelf Low", 0.25f, Kind.Wall, HubClickable.Action.Shelves),
            new Piece("Left", "floating shelf (3).png", "Shelf High", 0.25f, Kind.Wall, HubClickable.Action.Shelves),
            new Piece("Left", "Merch-6.png", "Box", 0.3f, Kind.Wall, HubClickable.Action.Shelves),
            new Piece("Left", "Merch-7.png", "Glass Box", 0.36f, Kind.Wall, HubClickable.Action.Shelves),
            new Piece("Left", "Merch-5.png", "Hanging Lamp", 0.45f),

            // right wall: the cabinet is a piece of furniture in front of the wall
            new Piece("Right", "BACKGROUND.png", "Wall", 0f),
            new Piece("Right", "SHELF BEHIND (1).png", "Cabinet", 0.3f),
            new Piece("Right", "SHELF BEHIND (2).png", "Cabinet Shelf 1", 0.32f),
            new Piece("Right", "SHELF BEHIND (4).png", "Cabinet Shelf 2", 0.32f),
            new Piece("Right", "SHELF BEHIND (3).png", "Cabinet Shelf 3", 0.32f),
            new Piece("Right", "Merch-3.png", "Clock", 0.36f),
            new Piece("Right", "Merch-4.png", "Photo Frame", 0.34f),
            new Piece("Right", "Merch-5.png", "Horse", 0.33f),

            // back wall: doorway on the wall, the shelf unit stands off it, the plant stands in the room
            new Piece("Back", "background (2).png", "Wall", 0f),
            new Piece("Back", "background (1).png", "Doorway", 0.01f),
            new Piece("Back", "shelf (2).png", "Shelf Frame", 0.28f, Kind.Wall, HubClickable.Action.Shelves),
            new Piece("Back", "shelf (3).png", "Shelf Board 1", 0.3f),
            new Piece("Back", "shelf (4).png", "Shelf Board 2", 0.3f),
            new Piece("Back", "shelf (5).png", "Shelf Board 3", 0.3f),
            new Piece("Back", "shelf (1).png", "Shelf Board 4", 0.3f),
            new Piece("Back", "Merch-16.png", "Towels", 0.32f),
            new Piece("Back", "Merch-23.png", "Snack 1", 0.36f),
            new Piece("Back", "Merch-22.png", "Snack 2", 0.36f),
            new Piece("Back", "Merch-21.png", "Snack 3", 0.36f),
            new Piece("Back", "Merch-20.png", "Snack 4", 0.36f),
            new Piece("Back", "Merch-19.png", "Snack 5", 0.36f),
            new Piece("Back", "Merch-18.png", "Snack 6", 0.36f),
            new Piece("Back", "Merch-17.png", "Snack 7", 0.36f),
            new Piece("Back", "Merch-24.png", "Vase", 0.5f),
            new Piece("Back", "Merch-25.png", "Plant", 0.52f),
        };

        // the customers: art file, key used by the story (Assets/Stage/Characters/key.png), name, story label, spot
        static readonly string[][] Customers =
        {
            new[] { "Lady cat.PNG", "cathy", "Miss Cathy", "cat_part" },
            new[] { "Erhu grandpa.PNG", "chen", "Uncle Chen", "chen" },
            new[] { "Fisherman.PNG", "austin", "Austin", "austin_part" },
            new[] { "Soldier.PNG", "soldier", "Mr. Lin", "lin" },
        };

        // ================================================================ menu
        [MenuItem("Story in Stock/Store/Build Store From Art")]
        public static void BuildMenu() { BuildAll(true); }

        /// <summary>Cut the art, then build the store, the friend cinematics and the story backgrounds.</summary>
        public static void BuildAll(bool ask)
        {
            if (!Directory.Exists(Source))
            {
                Debug.LogError("[StoryInStock] Put the store art in " + Path.GetFullPath(Source) + " (the folders 'POV side', 'store left side', 'Store right side', 'Inside central side' and the character PNGs).");
                return;
            }
            if (ask && !EditorUtility.DisplayDialog("Build store from art",
                "This cuts the art from " + Source + " into " + Out + " and rebuilds Hub_store, Cine_friend and Cine_friend_leaving. Changes you made by hand in those scenes are lost.", "Build", "Cancel"))
                return;
            if (ask && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            CinematicTools.NameRenderingLayers();
            var rects = CutArt();
            BuildStore(rects, ask);
            BuildFriendCinematic("friend", rects, false);
            BuildFriendCinematic("friend_leaving", rects, true);
            CinematicTools.AddScenesToBuild();
            StageTools.Rebuild();
            RestockArt();
            Debug.Log("[StoryInStock] Store built from art. Open it: Story in Stock > Store > Open Store. Lighting guide: Assets/Shaders/HOW TO EDIT THE LIGHTING.txt");
        }

        /// <summary>Gives the restock game the store's own left wall, shelves and products.</summary>
        [MenuItem("Story in Stock/Store/Refresh Restock Art")]
        public static void RestockArt()
        {
            var lib = AssetDatabase.LoadAssetAtPath<StageLibrary>(StageTools.LibPath);
            if (lib == null) return;
            System.Func<string, Texture2D> T = f => AssetDatabase.LoadAssetAtPath<Texture2D>(Out + "/" + f + ".png");
            lib.restockWall = T("Left/Wall");
            lib.restockShelves = new[] { T("Left/Shelf High"), T("Left/Shelf Low"), T("Left/Floor Board") };
            lib.restockProducts = new[] { T("Back/Snack 1"), T("Back/Snack 4"), T("Counter/Jar Pink"), T("Counter/Jar Teal"), T("Left/Box"), T("Left/Glass Box") };
            // the cabinet behind the player (right wall), stocked in the intro
            System.Func<string, Texture2D> R = f => AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/ShelfItems/" + f + ".png");
            lib.cabinetWall = T("Right/Wall");
            lib.cabinetShelves = new[] { T("Right/Cabinet Shelf 1"), T("Right/Cabinet Shelf 2"), T("Right/Cabinet Shelf 3") };
            lib.cabinetProducts = new[] { T("Back/Snack 2"), T("Back/Snack 5"), R("pineapple_cake"), R("sun_cake"), R("nougat"), R("butter_cookies") };
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
        }

        // ================================================================ cutting the art
        static string ArtPath(Piece p) { return Out + "/" + p.wall + "/" + p.name + ".png"; }

        /// <summary>Crops every layer to its drawn area. Returns each crop's rectangle on the strip (top-left origin).</summary>
        static Dictionary<string, RectInt> CutArt()
        {
            var rects = new Dictionary<string, RectInt>();
            try
            {
                int n = 0;
                foreach (var p in Pieces)
                {
                    EditorUtility.DisplayProgressBar("Store art", p.wall + " / " + p.name, n++ / (float)(Pieces.Length + Customers.Length + 8));
                    var w = WallOf(p.wall);
                    var r = Crop(Path.Combine(Source, w.folder, p.file), ArtPath(p), w.x0 - 4, w.x1 + 4, 4);
                    rects[ArtPath(p)] = r;
                }
                foreach (var c in Customers)
                {
                    EditorUtility.DisplayProgressBar("Store art", c[2], n++ / (float)(Pieces.Length + Customers.Length + 8));
                    string dst = Out + "/Characters/" + c[1] + ".png";
                    rects[dst] = Crop(Path.Combine(Source, c[0]), dst, 0, int.MaxValue, 12);
                    Directory.CreateDirectory("Assets/Stage/Characters");
                    string stage = "Assets/Stage/Characters/" + c[1] + ".png";
                    // a character with a folder of poses (Characters/chen/...) does not need the single picture
                    string poses = "Assets/Stage/Characters/" + c[1];
                    if (Directory.Exists(poses) && Directory.GetFiles(poses, "*.png").Length > 0) continue;
                    if (!File.Exists(stage) || File.GetLastWriteTimeUtc(dst) > File.GetLastWriteTimeUtc(stage)) File.Copy(dst, stage, true);
                }
                // story backgrounds: the counter view without the desk, every layer on the same canvas so they line up
                EditorUtility.DisplayProgressBar("Store art", "story background", 0.95f);
                StoryBackground();
            }
            finally { EditorUtility.ClearProgressBar(); }
            AssetDatabase.Refresh();
            return rects;
        }

        static Wall WallOf(string name) { foreach (var w in Walls) if (w.name == name) return w; return null; }

        static RectInt Crop(string src, string dst, int clipX0, int clipX1, int pad)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.LoadImage(File.ReadAllBytes(src));
            int w = tex.width, h = tex.height;
            var px = tex.GetPixels32();
            clipX0 = Mathf.Clamp(clipX0, 0, w); clipX1 = Mathf.Clamp(clipX1, 0, w);
            int minX = w, minY = h, maxX = -1, maxY = -1;
            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                for (int x = clipX0; x < clipX1; x++)
                    if (px[row + x].a > 16) { if (x < minX) minX = x; if (x > maxX) maxX = x; if (y < minY) minY = y; if (y > maxY) maxY = y; }
            }
            if (maxX < 0) { minX = clipX0; maxX = clipX0 + 1; minY = 0; maxY = 1; }
            minX = Mathf.Max(clipX0, minX - pad); maxX = Mathf.Min(clipX1 - 1, maxX + pad);
            minY = Mathf.Max(0, minY - pad); maxY = Mathf.Min(h - 1, maxY + pad);
            int cw = maxX - minX + 1, ch = maxY - minY + 1;
            var outPx = new Color32[cw * ch];
            for (int y = 0; y < ch; y++) System.Array.Copy(px, (minY + y) * w + minX, outPx, y * cw, cw);
            // only write when the art changed: Unity keeps open the files it has loaded, and rewriting them fails
            if (!File.Exists(dst) || File.GetLastWriteTimeUtc(src) > File.GetLastWriteTimeUtc(dst))
            {
                var o = new Texture2D(cw, ch, TextureFormat.RGBA32, false);
                o.SetPixels32(outPx);
                Directory.CreateDirectory(Path.GetDirectoryName(dst));
                File.WriteAllBytes(dst, o.EncodeToPNG());
                Object.DestroyImmediate(o);
            }
            Object.DestroyImmediate(tex);
            // Unity textures count rows from the bottom; the layout below counts from the top
            return new RectInt(minX, h - 1 - maxY, cw, ch);
        }

        static void StoryBackground()
        {
            string dir = StageTools.Root + "/Backgrounds/store";
            Directory.CreateDirectory(dir);
            AssetDatabase.DeleteAsset(dir + "/45_shelves.png"); // the wall shelves belong to the left wall, not the counter view
            if (File.Exists(StageTools.Root + "/Backgrounds/store.png")) AssetDatabase.DeleteAsset(StageTools.Root + "/Backgrounds/store.png");
            var w = WallOf("Counter");
            string[][] layers =
            {
                new[] { "background (2).png", "00_outside" }, new[] { "background (1).png", "10_floor" },
                new[] { "RAILING.png", "20_railing" }, new[] { "Merch-13.png", "25_beam" },
                new[] { "ROOF.png", "30_awning" }, new[] { "WALLS.png", "40_walls" },
            };
            foreach (var l in layers)
            {
                string src = Path.Combine(Source, w.folder, l[0]), dst = dir + "/" + l[1] + ".png";
                if (File.Exists(dst) && File.GetLastWriteTimeUtc(src) <= File.GetLastWriteTimeUtc(dst)) continue; // up to date
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                tex.LoadImage(File.ReadAllBytes(src));
                int cw = w.x1 - w.x0, ch = tex.height;
                var o = new Texture2D(cw, ch, TextureFormat.RGBA32, false);
                o.SetPixels32(tex.GetPixels32().Length > 0 ? Slice(tex, w.x0, cw) : new Color32[cw * ch]);
                File.WriteAllBytes(dst, o.EncodeToPNG());
                Object.DestroyImmediate(o); Object.DestroyImmediate(tex);
            }
        }

        static Color32[] Slice(Texture2D tex, int x0, int cw)
        {
            var px = tex.GetPixels32(); int w = tex.width, h = tex.height;
            var o = new Color32[cw * h];
            for (int y = 0; y < h; y++) System.Array.Copy(px, y * w + x0, o, y * cw, cw);
            return o;
        }

        // ================================================================ the room
        class Room
        {
            public StageLayerRoot bg, chars, fg, outside;
            public LightGroup sun, daylight, counterLamp, shelfLamps, deskLight;
            public Vector3 counterCam;
            public float fov, lensShift, wallFov, wallShift, panX;
        }

        /// <summary>
        /// The store as a real space: a box of four walls (front = the store front with the pillars), the street beyond it,
        /// the checkout desk in front of the customers and furniture standing off the walls, every layer at its own depth.
        /// Each wall is laid out from its own painted eye, so from that view it matches the painting exactly.
        /// </summary>
        static Room BuildRoom(Transform root, Material[] mats, Dictionary<string, RectInt> rects)
        {
            float s = WallHeight / (Bottom - Top);                // metres per pixel up the wall
            float wide = (WallOf("Counter").x1 - WallOf("Counter").x0) * s;
            float narrow = (WallOf("Left").x1 - WallOf("Left").x0) * s;
            float hf = wide * 0.5f;
            // the side-wall art covers the back of the room; plain wall carries on to the store front
            float front = FrontPlane, back = BackWall, midZ = back + narrow * 0.5f, artEnd = back + narrow;
            var room = new Room();
            room.counterCam = Eye + Vector3.back * StepBack;
            float counterDist = FrontPlane + StepBack;
            room.fov = 2f * Mathf.Atan(CounterSee * 0.5f / counterDist) * Mathf.Rad2Deg;
            room.lensShift = (1.7f - EyeHeight) / CounterSee;
            room.wallFov = 2f * Mathf.Atan(WallSee * 0.5f / WallView) * Mathf.Rad2Deg;
            room.wallShift = (1.55f - EyeHeight) / WallSee;
            float halfView = counterDist * Mathf.Tan(room.fov * 0.5f * Mathf.Deg2Rad) * 9f / 16f;
            room.panX = Mathf.Max(0f, hf - halfView - 0.05f);

            // wall frames (origin = bottom-left corner seen from inside) and the eye each wall is painted from
            Set(WallOf("Counter"), new Vector3(-hf, 0, front), Vector3.right, Quaternion.identity, wide);
            Set(WallOf("Right"), new Vector3(hf, 0, artEnd), Vector3.back, Quaternion.Euler(0, 90, 0), narrow);
            Set(WallOf("Back"), new Vector3(hf, 0, back), Vector3.left, Quaternion.Euler(0, 180, 0), wide);
            Set(WallOf("Left"), new Vector3(-hf, 0, back), Vector3.forward, Quaternion.Euler(0, -90, 0), narrow);
            WallOf("Counter").eye = Eye;
            WallOf("Left").eye = new Vector3(-hf + WallView, EyeHeight, midZ);
            WallOf("Right").eye = new Vector3(hf - WallView, EyeHeight, midZ);
            WallOf("Back").eye = new Vector3(0f, EyeHeight, back + WallView);

            room.outside = CinematicTools.LayerRoot(root, "OUTSIDE (the street, beyond the store front)", StageLayer.Outside);
            room.bg = CinematicTools.LayerRoot(root, "BACKGROUND", StageLayer.Background);
            room.chars = CinematicTools.LayerRoot(root, "CHARACTERS", StageLayer.Characters);
            room.fg = CinematicTools.LayerRoot(root, "FOREGROUND", StageLayer.Foreground);

            // floor and ceiling (plain paint), so a turn between walls never shows an empty gap
            float depth = front - back + 0.2f, roomMid = (front + back) * 0.5f;
            var floor = CinematicTools.Art(room.bg.transform, "Floor", mats, new Vector3(0f, 0.002f, roomMid), depth, (wide + 0.2f) / depth, new Color(0.6f, 0.47f, 0.37f), "", LayerArt.Pivot.Center);
            floor.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var ceiling = CinematicTools.Art(room.bg.transform, "Ceiling", mats, new Vector3(0f, WallHeight - 0.002f, roomMid), depth, (wide + 0.2f) / depth, new Color(0.95f, 0.92f, 0.86f), "", LayerArt.Pivot.Center);
            ceiling.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            // the ceiling is plain warm paper with no shading, so the top of the screen stays light and airy
            var flat = FlatMaterial();
            ceiling.SetMaterials(flat, flat);
            var paper = new Color(0.9f, 0.86f, 0.8f);
            float extLen = front - artEnd, extMid = (front + artEnd) * 0.5f;
            var extL = CinematicTools.Art(room.bg.transform, "Plain Wall (left, toward the store front)", mats, new Vector3(-hf, 0f, extMid), WallHeight, extLen / WallHeight, paper, "");
            extL.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
            var extR = CinematicTools.Art(room.bg.transform, "Plain Wall (right, toward the store front)", mats, new Vector3(hf, 0f, extMid), WallHeight, extLen / WallHeight, paper, "");
            extR.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

            var groups = new Dictionary<string, Transform>();
            var order = new Dictionary<string, int>();
            LayerArt desk = null;
            float deskK = 1f;
            foreach (var p in Pieces)
            {
                var w = WallOf(p.wall);
                string gkey = p.kind == Kind.Desk ? "desk" : p.kind == Kind.Outside ? "outside" : p.wall;
                if (!groups.ContainsKey(gkey))
                {
                    string gname = p.kind == Kind.Desk ? "COUNTER DESK (in front of customers)" : p.kind == Kind.Outside ? "THE STREET (seen through the counter)" : "WALL - " + p.wall + " (" + w.folder + ")";
                    var parent = p.kind == Kind.Desk ? room.fg : p.kind == Kind.Outside ? room.outside : room.bg;
                    var g = new GameObject(gname);
                    g.transform.SetParent(parent.transform, false);
                    groups[gkey] = g.transform; order[gkey] = 0;
                }
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtPath(p));
                var r = rects[ArtPath(p)];
                float sx = w.width / (w.x1 - w.x0);
                float cx = r.x + r.width * 0.5f, cy = r.y + r.height * 0.5f;
                Vector3 onWall = w.origin + w.right * ((cx - w.x0) * sx) + Vector3.up * ((Bottom - cy) * s);
                // pull the layer off its wall (or push it out past it), scaled so the painted eye still sees it in place
                float dist = Vector3.Dot(w.origin - w.eye, -w.normal);
                float k = (dist - p.push - 0.003f * order[gkey]++) / dist;
                Vector3 pos = w.eye + (onWall - w.eye) * k;
                var a = CinematicTools.Art(groups[gkey], p.name, mats, pos, r.height * s * k, 1f, Color.white, "", LayerArt.Pivot.Center);
                a.transform.rotation = w.rot;
                a.art = tex;
                a.castShadows = p.push > 0.1f && p.kind != Kind.Desk; // furniture throws shadows on its wall
                a.Apply();
                if (p.act != HubClickable.Action.None)
                {
                    var c = a.gameObject.AddComponent<HubClickable>();
                    c.leftAction = c.rightAction = p.act;
                    c.EnsureCollider();
                    // one plain label per kind of thing to tap, so older players see what they can do
                    if (p.name == "Candy Sign") { c.hint = "Candy"; c.hintHeight = -0.3f; }   // below the item, so it never covers a face
                    else if (p.name == "Notebook") { c.hint = "Notebook"; c.hintHeight = -0.3f; }
                    else if (p.name == "Shelf High" || p.name == "Shelf Frame") { c.hint = "Restock"; c.hintHeight = 0.1f; }
                }
                if (p.name == "Desk") { desk = a; deskK = k; }
                if (p.wall == "Left" && (p.name == "Shelf High" || p.name == "Shelf Low" || p.name == "Floor Board"))
                    ShelfStock(groups[gkey], mats, w, pos, r.height * s * k, r.width * s * k, p.name);
                if (p.name == "Box") a.gameObject.AddComponent<StockItem>().key = "box0";
                if (p.name == "Glass Box") a.gameObject.AddComponent<StockItem>().key = "box1";
            }

            // the front of the counter down to the floor: from further back you see below the painted desk
            if (desk != null)
            {
                var dr = rects[Out + "/Counter/Desk.png"];
                float bottom = desk.transform.position.y - desk.height * 0.5f;
                var baseCard = CinematicTools.Art(groups["desk"], "Counter Front (to the floor)", mats,
                    new Vector3(desk.transform.position.x, 0f, desk.transform.position.z + 0.002f), bottom + 0.06f,
                    dr.width * s * deskK * 0.97f / (bottom + 0.06f), new Color(0.83f, 0.75f, 0.7f), "");
                baseCard.transform.SetSiblingIndex(0);
            }

            // light between the layers: soft sun shafts through the opening and dust floating in them
            var fx = new GameObject("LIGHT SHAFTS AND DUST (between the store front and the customers)");
            fx.transform.SetParent(root, false);
            var shaftMat = ShaftMaterial();
            float[] sxs = { -1.2f, -0.1f, 1.0f };
            for (int i = 0; i < sxs.Length; i++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = "Sun Shaft " + (i + 1);
                Object.DestroyImmediate(q.GetComponent<Collider>());
                q.transform.SetParent(fx.transform, false);
                q.transform.position = new Vector3(sxs[i], 1.75f, front - 0.08f - 0.03f * i);
                q.transform.rotation = Quaternion.Euler(0f, 0f, -24f);
                q.transform.localScale = new Vector3(0.5f + 0.15f * i, 3.4f, 1f);
                var mr = q.GetComponent<MeshRenderer>();
                mr.sharedMaterial = shaftMat; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
                var drift = q.AddComponent<ShaftDrift>(); drift.seconds = 7f + i * 2.5f; // beams brighten, fade and sway
            }
            Dust(fx.transform, new Vector3(0f, 1.7f, front - 0.15f), new Vector3(wide * 0.8f, 2.2f, 0.3f), mats[2]);

            // lights: daylight for the street, a sun that throws the soft shadows, lamps between the layers
            var lights = new GameObject("LIGHTS");
            lights.transform.SetParent(root, false);
            room.daylight = CinematicTools.Group(lights.transform, "OUT - Daylight (the street only)", StageLayerMask.Outside);
            CinematicTools.MakeLight(room.daylight.transform, "Daylight", LightType.Directional, new Color(1f, 0.95f, 0.86f), 0.75f, Vector3.zero,
                Quaternion.LookRotation(new Vector3(-0.2f, -0.5f, 0.85f)));
            room.sun = CinematicTools.Group(lights.transform, "ALL - Sun (soft shadows)", StageLayerMask.All);
            var sun = CinematicTools.MakeLight(room.sun.transform, "Sun", LightType.Directional, new Color(1f, 0.93f, 0.82f), 0.95f, Vector3.zero,
                Quaternion.LookRotation(new Vector3(0.5f, -0.4f, 0.77f)));
            sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.7f; sun.shadowBias = 0.03f; sun.shadowNormalBias = 0.2f;
            RenderSettings.sun = sun;

            room.counterLamp = CinematicTools.Group(lights.transform, "CHAR - Counter Lamp (between desk and customers)", StageLayerMask.Characters | StageLayerMask.Background | StageLayerMask.Outside);
            var cl = CinematicTools.MakeSpot(room.counterLamp.transform, "Counter Lamp", new Color(1f, 0.82f, 0.6f), 3.2f,
                new Vector3(0.3f, 2.9f, 1.75f), new Vector3(0f, 1.5f, front + 0.3f), 5f, 95f);
            cl.shadows = LightShadows.Soft; cl.shadowStrength = 0.8f;

            room.shelfLamps = CinematicTools.Group(lights.transform, "BG - Shelf Lamps (light between shelves and walls)", StageLayerMask.Background);
            var le = WallOf("Left"); var be = WallOf("Back"); var re = WallOf("Right");
            var l1 = CinematicTools.MakeSpot(room.shelfLamps.transform, "Hanging Lamp (left wall)", new Color(1f, 0.8f, 0.56f), 4f,
                new Vector3(-hf + 0.75f, 2.7f, midZ + 0.7f), new Vector3(-hf, 1.2f, midZ), 4f, 100f);
            var l2 = CinematicTools.MakeSpot(room.shelfLamps.transform, "Back Lamp (shelf and plant)", new Color(1f, 0.82f, 0.62f), 4.6f,
                new Vector3(-0.6f, 2.8f, back + 0.8f), new Vector3(-0.9f, 1.0f, back), 4f, 100f);
            var l3 = CinematicTools.MakeSpot(room.shelfLamps.transform, "Right Lamp (cabinet)", new Color(1f, 0.84f, 0.66f), 3f,
                new Vector3(hf - 0.75f, 2.8f, midZ - 0.4f), new Vector3(hf, 1.0f, midZ), 4f, 100f);
            foreach (var l in new[] { l1, l2, l3 }) { l.shadows = LightShadows.Soft; l.shadowStrength = 0.75f; }

            room.deskLight = CinematicTools.Group(lights.transform, "FG - Desk Light", StageLayerMask.Foreground);
            CinematicTools.MakeLight(room.deskLight.transform, "Desk Light", LightType.Point, new Color(1f, 0.86f, 0.66f), 0.8f, new Vector3(0f, 2.4f, 1.0f), Quaternion.identity, 2.2f);
            // the light lives: clouds and leaves pass the sun, the hanging lamp sways, warm bulbs breathe
            room.sun.breathe = 0.14f; room.sun.breatheSeconds = 9f;
            room.daylight.breathe = 0.12f; room.daylight.breatheSeconds = 11f;
            room.counterLamp.breathe = 0.05f; room.counterLamp.breatheSeconds = 5f;
            room.shelfLamps.breathe = 0.06f; room.shelfLamps.breatheSeconds = 6f;
            var sunLife = sun.gameObject.AddComponent<AliveLight>(); sunLife.driftDegrees = 3f; sunLife.driftSeconds = 14f;
            var lampLife = l1.gameObject.AddComponent<AliveLight>(); lampLife.swingDegrees = 3f; lampLife.swingSeconds = 5.5f;
            var counterLife = cl.gameObject.AddComponent<AliveLight>(); counterLife.driftDegrees = 1.2f; counterLife.driftSeconds = 7f;
            foreach (var g in root.GetComponentsInChildren<LightGroup>(true)) g.Apply();

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.68f, 0.66f, 0.68f);
            // air: things far out in the street fade softly into a warm paper haze
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.94f, 0.91f, 0.86f);
            RenderSettings.fogStartDistance = 4f;
            RenderSettings.fogEndDistance = 20f;
            room.fg.transform.position += Vector3.down * DeskDrop;
            return room;
        }

        /// <summary>
        /// Products standing on a painted shelf (Shelf High = snacks, Shelf Low = jars), just in front of the shelf so
        /// they sit on its painted top. They appear once the player restocks them (StockItem).
        /// </summary>
        static void ShelfStock(Transform parent, Material[] mats, Wall w, Vector3 shelf, float shelfHeight, float shelfWidth, string name)
        {
            string[] files = name == "Shelf High" ? new[] { "Back/Snack 1", "Back/Snack 4" } : name == "Shelf Low" ? new[] { "Counter/Jar Pink", "Counter/Jar Teal" } : null;
            if (files == null) return;
            string key = name == "Shelf High" ? "snack" : "jar";
            for (int i = 0; i < files.Length; i++)
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Out + "/" + files[i] + ".png");
                if (tex == null) continue;
                float h = key == "snack" ? 0.34f : 0.3f;
                // on the middle of the painted top, a little in front of the shelf card
                var at = shelf + Vector3.up * (shelfHeight * 0.02f) + w.normal * 0.04f + w.right * (shelfWidth * (i == 0 ? -0.2f : 0.18f));
                var prod = CinematicTools.Art(parent, "STOCK - " + key + i + " (shows when restocked)", mats, at, h, tex.width / (float)tex.height, Color.white, "");
                prod.transform.rotation = w.rot;
                prod.art = tex; prod.castShadows = true; prod.Apply();
                prod.gameObject.AddComponent<StockItem>().key = key + i;
            }
        }

        /// <summary>Plain colour, no light or shade (for the ceiling).</summary>
        static Material FlatMaterial()
        {
            string path = CinematicTools.Root + "/Shared/Layer_Flat.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, path); }
            m.SetFloat("_Cull", 0);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>A soft, warm, see-through beam of light (additive card, brightest at the top, fading at the sides).</summary>
        static Material ShaftMaterial()
        {
            string texPath = Out + "/Fx/LightShaft.png", matPath = CinematicTools.Root + "/Shared/LightShaft.mat";
            if (!File.Exists(texPath))
            {
                Directory.CreateDirectory(Out + "/Fx");
                var t = new Texture2D(64, 256, TextureFormat.RGBA32, false);
                for (int y = 0; y < 256; y++)
                    for (int x = 0; x < 64; x++)
                    {
                        float u = Mathf.Abs(x / 63f - 0.5f) * 2f, v = y / 255f;
                        float a = Mathf.SmoothStep(1f, 0f, u) * Mathf.SmoothStep(0f, 1f, v) * (0.75f + 0.25f * Mathf.PerlinNoise(x * 0.08f, y * 0.02f));
                        t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                File.WriteAllBytes(texPath, t.EncodeToPNG());
                Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(texPath);
            }
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(m, matPath); }
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 2); // additive
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            m.SetColor("_BaseColor", new Color(1f, 0.86f, 0.62f, 0.16f));
            m.SetFloat("_Cull", 0);
            BaseShaderGUI.SetupMaterialBlendMode(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void Dust(Transform parent, Vector3 pos, Vector3 size, Material mat)
        {
            var go = new GameObject("Dust in the light");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.prewarm = true; main.duration = 8f;
            main.startLifetime = 9f; main.startSpeed = 0.03f; main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.02f);
            main.startColor = new Color(1f, 0.9f, 0.7f, 0.7f);
            main.maxParticles = 300;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 22f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = size;
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.04f; noise.frequency = 0.3f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = mat;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
        }

        static void Set(Wall w, Vector3 origin, Vector3 right, Quaternion rot, float width)
        {
            w.origin = origin; w.right = right; w.rot = rot; w.width = width;
            w.normal = rot * Vector3.back; // pictures face into the room
        }

        static Camera MakeCamera(Transform root, Room room, out Transform rig)
        {
            rig = new GameObject("CAMERA RIG").transform;
            rig.SetParent(root, false);
            rig.position = room.counterCam;
            var camGo = new GameObject("Camera");
            camGo.transform.SetParent(rig, false);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.93f, 0.89f, 0.83f);
            // a physical camera with lens shift: the eye is high (as painted) but walls stay upright, nothing tilts
            cam.usePhysicalProperties = true;
            cam.sensorSize = new Vector2(36f, 64f);
            cam.gateFit = Camera.GateFitMode.Vertical;
            cam.fieldOfView = room.fov;
            cam.lensShift = new Vector2(0f, room.lensShift);
            cam.nearClipPlane = 0.03f; cam.farClipPlane = 30f;
            camGo.AddComponent<AudioListener>();
            var cd = cam.GetUniversalAdditionalCameraData();
            cd.renderPostProcessing = true; cd.renderShadows = true;
            cd.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            return cam;
        }

        // ================================================================ the store screen
        static void BuildStore(Dictionary<string, RectInt> rects, bool ask)
        {
            var mats = CinematicTools.SharedMaterials();
            var before = EditorSceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, ask ? NewSceneMode.Single : NewSceneMode.Additive);
            EditorSceneManager.SetActiveScene(scene);

            var rootGo = new GameObject("STORE");
            var hub = rootGo.AddComponent<StoreHub>();
            var room = BuildRoom(rootGo.transform, mats, rects);
            Transform rig;
            hub.cam = MakeCamera(rootGo.transform, room, out rig);
            hub.loop = true; hub.snapToViews = false; hub.smoothTime = 0.5f; hub.dragSpeed = 1.3f;

            // views, turning left from the counter: counter, counter (candy side), left wall, back wall (two), right wall, counter (jars side)
            var views = new GameObject("VIEWS (move these to reframe; the camera goes round them in order)");
            views.transform.SetParent(rootGo.transform, false);
            var cc = room.counterCam;
            float cx = Mathf.Min(room.panX, SideView), bx = 0.8f;
            hub.views.Add(View(views.transform, "VIEW 0 - Counter", cc, 0, room.fov, room.lensShift, "Counter"));
            hub.views.Add(View(views.transform, "VIEW 1 - Counter (candy side)", cc + Vector3.left * cx, 0, room.fov, room.lensShift, "Candy"));
            // the shelves are seen a little from the side, so the boards, products and shadows show their depth
            hub.views.Add(View(views.transform, "VIEW 2 - Left wall (restock shelves)", WallOf("Left").eye + Vector3.forward * 0.55f, -106, room.wallFov, room.wallShift, "Shelves"));
            hub.views.Add(View(views.transform, "VIEW 3 - Back wall (plant and shelf)", WallOf("Back").eye + Vector3.left * bx, 180, room.wallFov, room.wallShift, "Back shelf"));
            hub.views.Add(View(views.transform, "VIEW 4 - Back wall (doorway)", WallOf("Back").eye + Vector3.right * bx, 180, room.wallFov, room.wallShift, "Doorway"));
            hub.views.Add(View(views.transform, "VIEW 5 - Right wall (cabinet)", WallOf("Right").eye, 90, room.wallFov, room.wallShift, "Cabinet"));
            hub.views.Add(View(views.transform, "VIEW 6 - Counter (jars side)", cc + Vector3.right * cx, 0, room.fov, room.lensShift, "Jars"));
            rig.position = hub.views[0].position; rig.rotation = hub.views[0].rotation;

            // customers stand between the desk and the counter opening
            // behind the desk (0.85 from the painted eye) and in front of the store front (1.3), within the desk's width
            // where the counter is low: Cathy by the bread tray, Uncle Chen behind the notebook (centre),
            // Austin right of the jars (his picture is wide, his head sits left in it), the soldier partly behind the jars
            float[] spotX = { -1.05f, -0.15f, 1.3f, 0.6f };
            float[] spotZ = { 2.1f, 2.0f, 2.15f, 2.2f };
            // heads reach about the painted eye height, so they show above the jars and the CANDY sign on the counter
            float[] tall = { 2.2f, 2.18f, 2.25f, 2.22f };     // tall enough that faces clear the jars, sign and notebook
            string[][] lines =
            {
                new[] { "Do you have cat food?", "Where would the cat food be...", "I keep thinking about that cat outside." },
                new[] { "Oh! Finally, some good discounts on my snacks...", "These buttons are so small...", "Young man, do you have a moment?" },
                new[] { "G'day! Paper plates, paper plates...", "Lovely little shop, this." },
                new[] { "Hm... these labels are so small.", "Water, food, medicine...", "Young man, could you help an old soldier?" },
            };
            for (int i = 0; i < Customers.Length; i++)
            {
                var c = Customers[i];
                float z = spotZ[i];
                float top = tall[i];
                var a = CinematicTools.Art(room.chars.transform, c[2], mats, new Vector3(spotX[i], 0f, z), top, 0.5f, Color.white, "");
                a.art = AssetDatabase.LoadAssetAtPath<Texture2D>(Out + "/Characters/" + c[1] + ".png");
                a.castShadows = true;
                a.Apply();
                var hc = a.gameObject.AddComponent<HubCharacter>();
                hc.displayName = c[2]; hc.storyLabel = c[3]; hc.headHeight = top * 0.97f;
                hc.headOffset = (HeadCentre(Out + "/Characters/" + c[1] + ".png") - 0.5f) * top * a.art.width / a.art.height;
                hc.enterFrom = 2.4f; hc.exitTo = 3.2f; hc.patience = 30f;
                foreach (var l in lines[i]) hc.idleLines.Add(new HubCharacter.Line { text = l, seconds = 2.8f + l.Length * 0.03f });
            }
            hub.characters.Clear();
            hub.characters.AddRange(rootGo.GetComponentsInChildren<HubCharacter>(true));

            // standing spots where the counter is low, so faces are not hidden by the CANDY sign or the jars
            var spotsGo = new GameObject("SPOTS (where customers stand; move these)");
            spotsGo.transform.SetParent(rootGo.transform, false);
            hub.spots.Add(Spot(spotsGo.transform, "SPOT 1 - centre of the counter", new Vector3(-0.15f, 0f, 2.0f)));
            hub.spots.Add(Spot(spotsGo.transform, "SPOT 2 - right, by the jars", new Vector3(0.95f, 0f, 2.15f)));
            hub.spots.Add(Spot(spotsGo.transform, "SPOT 3 - left, by the CANDY sign", new Vector3(-1.05f, 0f, 2.1f)));
            // customers also come up at the ends of the counter (seen from the candy side and the jars side)
            hub.spots.Add(Spot(spotsGo.transform, "SPOT 4 - far left end of the counter", new Vector3(-1.8f, 0f, 2.2f)));
            hub.spots.Add(Spot(spotsGo.transform, "SPOT 5 - far right end of the counter", new Vector3(1.75f, 0f, 2.2f)));
            hub.maxCustomers = 3;

            var volGo = new GameObject("POST FX (soft, warm)");
            volGo.transform.SetParent(rootGo.transform, false);
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = HubTools.PostFx(HubTools.Root + "/Store_PostFX.asset");

            Directory.CreateDirectory(HubTools.Root);
            EditorSceneManager.SaveScene(scene, HubTools.Root + "/" + StoreHub.ScenePrefix + "store.unity");
            if (!ask)
            {
                if (before.IsValid()) EditorSceneManager.SetActiveScene(before);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        /// <summary>Where the head is across the picture (0 = left edge, 1 = right edge), from the top eighth of the drawing.</summary>
        static float HeadCentre(string png)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(File.ReadAllBytes(png));
            var px = t.GetPixels32(); int w = t.width, h = t.height;
            // the median, so a thin fishing rod or walking stick poking up does not pull it sideways
            var xs = new List<int>();
            for (int y = h - 1; y >= h * 0.88f; y--)
                for (int x = 0; x < w; x += 2)
                    if (px[y * w + x].a > 64) xs.Add(x);
            Object.DestroyImmediate(t);
            if (xs.Count == 0) return 0.5f;
            xs.Sort();
            return xs[xs.Count / 2] / (float)w;
        }

        static Transform Spot(Transform parent, string name, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.position = pos;
            return t;
        }

        static Transform View(Transform parent, string name, Vector3 pos, float yaw, float fov, float shift, string label)
        {
            var v = new GameObject(name);
            v.transform.SetParent(parent, false);
            v.transform.position = pos;
            v.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            var hv = v.AddComponent<HubView>();
            hv.fieldOfView = fov; hv.lensShiftY = shift; hv.label = label;
            return v.transform;
        }

        // ================================================================ the friend cinematics (same set, real art)
        /// <summary>
        /// Cine_friend: moving day, the camera turns from the restock shelves to the counter as the best friend carries in the last box.
        /// Cine_friend_leaving: the friend waves goodbye and walks off, the light turns to evening.
        /// </summary>
        static void BuildFriendCinematic(string key, Dictionary<string, RectInt> rects, bool leaving)
        {
            var mats = CinematicTools.SharedMaterials();
            string dir = CinematicTools.Root + "/Friend";
            Directory.CreateDirectory(dir);
            var before = EditorSceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            EditorSceneManager.SetActiveScene(scene);

            var rootGo = new GameObject(leaving ? "FRIEND LEAVING CINEMATIC" : "FRIEND CINEMATIC");
            var director = rootGo.AddComponent<CinematicDirector>();
            var pd = rootGo.AddComponent<PlayableDirector>();
            director.timeline = pd;
            var room = BuildRoom(rootGo.transform, mats, rects);
            Transform rig;
            var cam = MakeCamera(rootGo.transform, room, out rig);
            director.cam = cam;
            var cine = cam.gameObject.AddComponent<CineCamera>();
            cine.handheld = 0.12f;
            var rigAnim = rig.gameObject.AddComponent<Animator>();

            // the best friend (no art yet: a card you can drop the picture on)
            float z = 2.05f;
            float top = 2.2f;
            const float stop = -0.15f;
            var friend = CinematicTools.Art(room.chars.transform, "Best Friend", mats, new Vector3(leaving ? stop : 2.9f, 0f, z), top, 0.42f, new Color(0.62f, 0.74f, 0.66f), "BEST FRIEND");
            friend.castShadows = true; friend.Apply();
            var friendAnim = friend.gameObject.AddComponent<Animator>();
            if (!leaving)
            {
                var box = CinematicTools.Art(friend.transform, "Last Box", mats, new Vector3(0f, top * 0.62f, -0.06f), 0.55f, 1.25f, new Color(0.78f, 0.6f, 0.42f), "LAST BOX");
                box.castShadows = true; box.Apply();
            }

            var vol = new GameObject("POST FX (soft, warm)").AddComponent<Volume>();
            vol.transform.SetParent(rootGo.transform, false);
            vol.isGlobal = true;
            vol.sharedProfile = HubTools.PostFx(dir + "/" + key + "_PostFX.asset");

            float len = leaving ? 9f : 12f;
            var tl = CinematicTools.FreshTimeline(dir + "/" + key + "_Timeline.playable", len);
            pd.playableAsset = tl; pd.playOnAwake = false; pd.extrapolationMode = DirectorWrapMode.Hold;
            var caps = tl.CreateTrack<CaptionTrack>(null, "Captions");
            pd.SetGenericBinding(caps, director);

            var camTrack = CinematicTools.AnimTrack(tl, pd, "Camera Moves", rigAnim);
            var cc = camTrack.infiniteClip;
            var walk = CinematicTools.AnimTrack(tl, pd, "Friend", friendAnim);
            var wc = walk.infiniteClip;
            var lightsAnim = rootGo.transform.Find("LIGHTS").gameObject.AddComponent<Animator>();
            var lightTrack = CinematicTools.AnimTrack(tl, pd, "Light Cues", lightsAnim);
            var lc = lightTrack.infiniteClip;
            string sunPath = room.sun.name, lampPath = room.counterLamp.name;

            if (!leaving)
            {
                CinematicTools.Caption(caps, 0.4, 3.6, "Moving day.");
                CinematicTools.Caption(caps, 7.6, 11.6, "One last box...");
                // look at the shelves full of boxes, then turn to the counter as the friend comes in
                var le = WallOf("Left").eye; var ce = room.counterCam;
                CinematicTools.Pos(cc, "", new[] { 0f, 1.5f, 4.5f, len }, new[] { le.x, le.x, ce.x, ce.x },
                    new[] { 0f, len }, new[] { Eye.y, Eye.y }, new[] { 0f, 1.5f, 4.5f, len }, new[] { le.z, le.z, ce.z, ce.z + 0.3f });
                Turn(cc, new[] { 0f, 1.5f, 4.5f, len }, new[] { -90f, -90f, 0f, 0f });
                CinematicTools.Curve(cc, "Camera", typeof(Camera), "field of view", new[] { 0f, 1.5f, 4.5f, len }, new[] { room.wallFov, room.wallFov, room.fov, room.fov - 8f });
                var bt = new List<float>(); var bv = new List<float>();
                for (float t = 4f; t < 8f; t += 0.34f) { bt.Add(t); bv.Add(bt.Count % 2 == 0 ? 0.04f : 0f); }
                bt.Add(8.4f); bv.Add(0f);
                CinematicTools.Pos(wc, "", new[] { 0f, 4f, 8f, len }, new[] { 2.9f, 2.9f, stop, stop }, bt.ToArray(), bv.ToArray(), new[] { 0f, len }, new[] { z, z });
                CinematicTools.Curve(lc, lampPath, typeof(LightGroup), "dimmer", new[] { 0f, 5f, len }, new[] { 0.55f, 1f, 1f });
            }
            else
            {
                CinematicTools.Caption(caps, 0.4, 8.6, "Your best friend leaves, waving goodbye.\nYou stay where you are, watching from afar.");
                CinematicTools.Pos(cc, "", new[] { 0f, len }, new[] { 0f, 0f }, new[] { 0f, len }, new[] { Eye.y, Eye.y }, new[] { 0f, len }, new[] { room.counterCam.z, room.counterCam.z + 0.25f });
                Turn(cc, new[] { 0f, len }, new[] { 0f, 0f });
                CinematicTools.Curve(cc, "Camera", typeof(Camera), "field of view", new[] { 0f, len }, new[] { room.fov - 6f, room.fov - 12f });
                // a wave (the card rocks), then the walk off to the right
                var rt = new List<float>(); var rv = new List<float>();
                for (float t = 0.3f; t < 3.2f; t += 0.35f) { rt.Add(t); rv.Add(rt.Count % 2 == 0 ? -6f : 6f); }
                rt.Add(3.5f); rv.Add(0f);
                CinematicTools.Curve(wc, "", typeof(Transform), "localEulerAnglesRaw.z", rt.ToArray(), rv.ToArray());
                CinematicTools.Curve(wc, "", typeof(Transform), "localEulerAnglesRaw.x", new[] { 0f, len }, new[] { 0f, 0f });
                CinematicTools.Curve(wc, "", typeof(Transform), "localEulerAnglesRaw.y", new[] { 0f, len }, new[] { 0f, 0f });
                var bt = new List<float>(); var bv = new List<float>();
                for (float t = 3.5f; t < 8f; t += 0.34f) { bt.Add(t); bv.Add(bt.Count % 2 == 0 ? 0.04f : 0f); }
                bt.Add(8.3f); bv.Add(0f);
                CinematicTools.Pos(wc, "", new[] { 0f, 3.5f, 8f, len }, new[] { stop, stop, 2.9f, 2.9f }, bt.ToArray(), bv.ToArray(), new[] { 0f, len }, new[] { z, z });
                CinematicTools.Curve(lc, sunPath, typeof(LightGroup), "dimmer", new[] { 0f, 3f, len }, new[] { 1f, 1f, 0.7f });
                CinematicTools.Curve(lc, lampPath, typeof(LightGroup), "dimmer", new[] { 0f, len }, new[] { 1f, 0.8f });
            }

            pd.time = 0; pd.Evaluate();
            foreach (var g in rootGo.GetComponentsInChildren<LightGroup>(true)) g.Apply();
            EditorUtility.SetDirty(tl);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, dir + "/" + CinematicDirector.ScenePrefix + key + ".unity");
            if (before.IsValid()) EditorSceneManager.SetActiveScene(before);
            EditorSceneManager.CloseScene(scene, true);
        }

        /// <summary>Turning the camera rig left / right (all three rotation curves, so Unity treats it as one rotation).</summary>
        static void Turn(AnimationClip clip, float[] times, float[] yaw)
        {
            var zero = new float[times.Length];
            CinematicTools.Curve(clip, "", typeof(Transform), "localEulerAnglesRaw.x", times, zero);
            CinematicTools.Curve(clip, "", typeof(Transform), "localEulerAnglesRaw.y", times, yaw);
            CinematicTools.Curve(clip, "", typeof(Transform), "localEulerAnglesRaw.z", times, zero);
        }

        // ================================================================ batch build + check pictures (for automation)
        /// <summary>Unity -batchmode -executeMethod StoryInStock.EditorTools.StoreArtTools.Batch: builds everything and renders check pictures to Temp/StoreCheck.</summary>
        public static void Batch()
        {
            try
            {
                CinematicTools.SharedMaterials();
                AssetDatabase.SaveAssets();
                BuildAll(false);
                UseNewChenArt();
                RenderChecks("Temp/StoreCheck");
            }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); return; }
            EditorApplication.Exit(0);
        }

        /// <summary>The choice and ending screens show Uncle Chen too: point them at the painted picture.</summary>
        static void UseNewChenArt()
        {
            var s = EditorSceneManager.OpenScene("Assets/Scenes/StoryInStock.unity", OpenSceneMode.Single);
            var g = Object.FindAnyObjectByType<StoryGame>();
            var chen = AssetDatabase.LoadAssetAtPath<Texture2D>(Out + "/Characters/chen.png");
            if (g != null && chen != null)
            {
                g.uncleChen = chen; g.uncleChenCrop = new Rect(0, 0, 1, 1);
                EditorUtility.SetDirty(g);
                EditorSceneManager.SaveScene(s);
            }
        }

        public static void RenderChecks(string outDir)
        {
            Directory.CreateDirectory(outDir);
            var s = EditorSceneManager.OpenScene(HubTools.Root + "/" + StoreHub.ScenePrefix + "store.unity", OpenSceneMode.Single);
            var hub = Object.FindAnyObjectByType<StoreHub>();
            var rig = hub.cam.transform.parent;
            foreach (var g in Object.FindObjectsByType<LightGroup>()) g.Apply();
            var shots = new List<Texture2D>();
            for (int i = 0; i < hub.views.Count; i++)
            {
                rig.position = hub.views[i].position; rig.rotation = hub.views[i].rotation;
                shots.Add(Shot(hub.cam, 360, 640));
            }
            // halfway between the counter and the left wall: the corner
            rig.position = Vector3.Lerp(hub.views[1].position, hub.views[2].position, 0.5f);
            rig.rotation = Quaternion.Slerp(hub.views[1].rotation, hub.views[2].rotation, 0.5f);
            shots.Add(Shot(hub.cam, 360, 640));
            Save(shots, outDir + "/store_views.png");

            foreach (var key in new[] { "friend", "friend_leaving" })
            {
                EditorSceneManager.OpenScene(CinematicTools.Root + "/Friend/" + CinematicDirector.ScenePrefix + key + ".unity", OpenSceneMode.Single);
                var d = Object.FindAnyObjectByType<CinematicDirector>();
                var list = new List<Texture2D>();
                foreach (float t in new[] { 0.5f, 3f, 5.5f, 8.5f })
                {
                    d.timeline.time = Mathf.Min(t, (float)d.timeline.duration - 0.1f); d.timeline.Evaluate();
                    foreach (var g in Object.FindObjectsByType<LightGroup>()) g.Apply();
                    list.Add(Shot(d.cam, 360, 640));
                }
                Save(list, outDir + "/cine_" + key + ".png");
            }
        }

        static Texture2D Shot(Camera cam, int w, int h)
        {
            var rt = new RenderTexture(w, h, 24);
            cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply();
            RenderTexture.active = null; cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            return t;
        }

        static void Save(List<Texture2D> shots, string path)
        {
            int w = shots[0].width, h = shots[0].height;
            var sheet = new Texture2D(w * shots.Count, h, TextureFormat.RGB24, false);
            for (int i = 0; i < shots.Count; i++) sheet.SetPixels(i * w, 0, w, h, shots[i].GetPixels());
            sheet.Apply();
            File.WriteAllBytes(path, sheet.EncodeToPNG());
        }
    }

    /// <summary>Import settings for the cut store art: full resolution, smooth when small, no wrapping at the edges.</summary>
    public class StoreArtImporter : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(StoreArtTools.Out + "/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.maxTextureSize = assetPath.Contains("/Characters/") ? 2048 : 4096;   // a customer is never bigger than 2048 on a phone screen, and the store opens faster
            ti.textureCompression = TextureImporterCompression.Compressed;
        }
    }
}
#endif

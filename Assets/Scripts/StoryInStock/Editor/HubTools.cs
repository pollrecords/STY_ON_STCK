#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace StoryInStock.EditorTools
{
    /// <summary>
    /// Story in Stock / Store menu: builds the store screen (Hub_store) out of placeholder cards:
    /// one store picture folded into a corner (front wall + left wall), customers in the middle, the FRONT DESK
    /// in front (left = candy, right = book), the restock shelves on the left wall, light groups per layer and
    /// the player's camera with a COUNTER view and a SHELVES view. Guide: Assets/Hub/HOW TO EDIT THE STORE.txt
    /// </summary>
    public static class HubTools
    {
        public const string Root = "Assets/Hub";
        const string StoreScene = Root + "/" + StoreHub.ScenePrefix + "store.unity";

        [MenuItem("Story in Stock/Store/Open Store")]
        public static void OpenStore()
        {
            if (!File.Exists(StoreScene)) { if (EditorUtility.DisplayDialog("Store", "The store has not been built yet. Build it now?", "Build", "Cancel")) BuildStore(true); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(StoreScene);
            Select();
        }

        [MenuItem("Story in Stock/Store/Build Store (placeholders)")]
        public static void BuildStoreMenu() { BuildStore(true); }

        /// <summary>ask = false skips the confirmation dialogs (for automation); unsaved scene changes are then discarded.</summary>
        public static void BuildStore(bool ask)
        {
            if (ask && File.Exists(StoreScene) &&
                !EditorUtility.DisplayDialog("Rebuild the store?", "This replaces Hub_store with the starting placeholders. Your own changes to it are lost.", "Rebuild", "Cancel"))
                return;
            if (ask && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Directory.CreateDirectory(Root);
            AssetDatabase.Refresh();
            var mats = CinematicTools.SharedMaterials();

            // automation builds next to whatever is open (and leaves it untouched); the menu opens the store by itself
            var before = EditorSceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, ask ? NewSceneMode.Single : NewSceneMode.Additive);
            EditorSceneManager.SetActiveScene(scene); // the lighting below belongs to the store scene
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.5f, 0.47f, 0.5f);
            RenderSettings.fog = false;

            var rootGo = new GameObject("STORE");
            var hub = rootGo.AddComponent<StoreHub>();

            // ---------------------------------------------------------------- the player's camera
            var rig = new GameObject("CAMERA RIG");
            rig.transform.SetParent(rootGo.transform, false);
            var camGo = new GameObject("Camera");
            camGo.transform.SetParent(rig.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.93f, 0.89f, 0.83f);
            cam.fieldOfView = 60f;
            cam.nearClipPlane = 0.05f; cam.farClipPlane = 80f;
            camGo.AddComponent<AudioListener>();
            var cd = cam.GetUniversalAdditionalCameraData();
            cd.renderPostProcessing = true;
            cd.renderShadows = true;
            cd.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            hub.cam = cam;

            var views = new GameObject("VIEWS (move these to reframe)");
            views.transform.SetParent(rootGo.transform, false);
            hub.views.Add(View(views.transform, "VIEW 0 - Counter", new Vector3(0f, 1.5f, -3f), new Vector3(6f, 0f, 0f)));
            hub.views.Add(View(views.transform, "VIEW 1 - Shelves (left)", new Vector3(-1f, 1.5f, 0.3f), new Vector3(6f, -90f, 0f)));

            // ---------------------------------------------------------------- layers
            var bg = CinematicTools.LayerRoot(rootGo.transform, "BACKGROUND", StageLayer.Background);
            var chars = CinematicTools.LayerRoot(rootGo.transform, "CHARACTERS", StageLayer.Characters);
            var fg = CinematicTools.LayerRoot(rootGo.transform, "FOREGROUND", StageLayer.Foreground);

            // one store picture, folded into the corner
            var backdropGo = new GameObject("STORE PICTURE (one image, two walls)");
            backdropGo.transform.SetParent(bg.transform, false);
            var backdrop = backdropGo.AddComponent<StoreBackdrop>();
            var corner = new GameObject("CORNER (move to move both walls)");
            corner.transform.SetParent(backdropGo.transform, false);
            corner.transform.position = new Vector3(-4f, 0f, 4.5f);
            var wallCol = new Color(0.93f, 0.88f, 0.8f);
            backdrop.corner = corner.transform;
            backdrop.frontWall = CinematicTools.Art(backdropGo.transform, "Front Wall", mats, Vector3.zero, 6f, 1.78f, wallCol, "STORE PICTURE (front)");
            backdrop.sideWall = CinematicTools.Art(backdropGo.transform, "Side Wall (left)", mats, Vector3.zero, 6f, 1.78f, wallCol, "STORE PICTURE (copy, left wall)");
            backdrop.Apply();

            var floor = CinematicTools.Art(bg.transform, "Floor", mats, new Vector3(1f, 0f, -0.5f), 12f, 1.2f, new Color(0.74f, 0.67f, 0.6f), "", LayerArt.Pivot.Center);
            floor.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            var shelves = CinematicTools.Art(bg.transform, "Shelves (tap to restock)", mats, new Vector3(-3.95f, 0.15f, 0.3f), 2.4f, 0.85f, new Color(0.72f, 0.56f, 0.42f), "SHELVES\n(tap to restock)");
            shelves.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
            var sc = shelves.gameObject.AddComponent<HubClickable>();
            sc.leftAction = sc.rightAction = HubClickable.Action.Shelves;
            sc.EnsureCollider();

            // customers in the middle
            Customer(chars.transform, mats, "Miss Cathy", "cat_part", new Vector3(-0.95f, 0f, 1.6f), new Color(0.86f, 0.62f, 0.66f),
                "Do you have cat food?", "Where would the cat food be...", "I keep thinking about that cat outside.");
            Customer(chars.transform, mats, "Uncle Chen", "chen", new Vector3(0.35f, 0f, 1.2f), new Color(0.72f, 0.66f, 0.46f),
                "Oh! Finally, some good discounts on my snacks...", "These buttons are so small...", "Young man, do you have a moment?");
            Customer(chars.transform, mats, "Austin", "austin_part", new Vector3(1.2f, 0f, 2.3f), new Color(0.52f, 0.63f, 0.8f),
                "G'day! Paper plates, paper plates...", "Lovely little shop, this.");

            // the front desk: one picture, left half gives candy, right half opens the book
            var desk = CinematicTools.Art(fg.transform, "FRONT DESK", mats, new Vector3(0f, 0.3f, -2f), 0.8f, 2f, new Color(0.62f, 0.46f, 0.33f), "< CANDY   |   BOOK >");
            var dc = desk.gameObject.AddComponent<HubClickable>();
            dc.leftAction = HubClickable.Action.Candy; dc.rightAction = HubClickable.Action.Book; dc.split = 0.5f;
            dc.EnsureCollider();

            // ---------------------------------------------------------------- lights: one light world for every wall
            var lights = new GameObject("LIGHTS");
            lights.transform.SetParent(rootGo.transform, false);

            var sunG = CinematicTools.Group(lights.transform, "ALL - Sun (through the door)", StageLayerMask.All);
            var sun = CinematicTools.MakeLight(sunG.transform, "Sun", LightType.Directional, new Color(1f, 0.88f, 0.72f), 1.15f, Vector3.zero,
                Quaternion.LookRotation(new Vector3(-0.35f, -0.3f, 0.88f)));
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.6f;
            sun.shadowBias = 0.05f; sun.shadowNormalBias = 0.3f;
            RenderSettings.sun = sun;

            var lamps = CinematicTools.Group(lights.transform, "BG - Shop Lamps", StageLayerMask.Background);
            CinematicTools.MakeLight(lamps.transform, "Corner Lamp (lights both walls)", LightType.Point, new Color(1f, 0.76f, 0.5f), 1.6f, new Vector3(-3.3f, 3.4f, 3.8f), Quaternion.identity, 5f);
            CinematicTools.MakeLight(lamps.transform, "Back Lamp", LightType.Point, new Color(1f, 0.8f, 0.58f), 1.4f, new Vector3(2.5f, 3.5f, 4f), Quaternion.identity, 4.5f);

            var fill = CinematicTools.Group(lights.transform, "CHAR - Soft Fill", StageLayerMask.Characters);
            CinematicTools.MakeLight(fill.transform, "Fill", LightType.Point, new Color(0.82f, 0.8f, 1f), 1.2f, new Vector3(0.5f, 2.4f, -0.6f), Quaternion.identity, 5f);

            var deskLamp = CinematicTools.Group(lights.transform, "FG - Desk Lamp", StageLayerMask.Foreground);
            CinematicTools.MakeLight(deskLamp.transform, "Desk Lamp", LightType.Point, new Color(1f, 0.82f, 0.6f), 1f, new Vector3(0.4f, 1.6f, -2.4f), Quaternion.identity, 2f);

            foreach (var g in rootGo.GetComponentsInChildren<LightGroup>(true)) g.Apply();

            var volGo = new GameObject("POST FX (soft, warm)");
            volGo.transform.SetParent(rootGo.transform, false);
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = PostFx(Root + "/Store_PostFX.asset");

            hub.characters.Clear();
            hub.characters.AddRange(rootGo.GetComponentsInChildren<HubCharacter>(true));
            cam.transform.parent.position = hub.views[0].position;
            cam.transform.parent.rotation = hub.views[0].rotation;

            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, StoreScene);
            CinematicTools.AddScenesToBuild();
            WriteGuide();
            if (!ask)
            {
                if (before.IsValid()) EditorSceneManager.SetActiveScene(before);
                EditorSceneManager.CloseScene(scene, true);
            }
            else Select();
            Debug.Log("[StoryInStock] Store built: " + StoreScene + ". Press Play to try the camera, or play the game: @hub store shows it.");
        }

        static Transform View(Transform parent, string name, Vector3 pos, Vector3 euler)
        {
            var v = new GameObject(name);
            v.transform.SetParent(parent, false);
            v.transform.position = pos;
            v.transform.rotation = Quaternion.Euler(euler);
            return v.transform;
        }

        static HubCharacter Customer(Transform parent, Material[] mats, string name, string label, Vector3 pos, Color col, params string[] lines)
        {
            var a = CinematicTools.Art(parent, name, mats, pos, 1.65f, 0.42f, col, name.ToUpper());
            a.castShadows = true;
            a.Apply();
            var c = a.gameObject.AddComponent<HubCharacter>();
            c.displayName = name; c.storyLabel = label; c.headHeight = 1.85f;
            foreach (var l in lines) c.idleLines.Add(new HubCharacter.Line { text = l, seconds = 2.8f + l.Length * 0.03f });
            return c;
        }

        public static VolumeProfile PostFx(string path)
        {
            AssetDatabase.DeleteAsset(path);
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, path);
            var vig = p.Add<Vignette>(true); vig.intensity.value = 0.24f; vig.smoothness.value = 0.5f;
            vig.color.value = new Color(0.3f, 0.2f, 0.3f);
            var bloom = p.Add<Bloom>(true); bloom.intensity.value = 0.35f; bloom.threshold.value = 1.05f;
            var grain = p.Add<FilmGrain>(true); grain.intensity.value = 0.16f;
            var col = p.Add<ColorAdjustments>(true);
            col.saturation.value = -6f; col.contrast.value = 4f; col.postExposure.value = 0f;
            col.colorFilter.value = new Color(1f, 0.97f, 0.92f); col.hueShift.overrideState = false;
            foreach (var c in p.components) { c.name = c.GetType().Name; AssetDatabase.AddObjectToAsset(c, p); }
            EditorUtility.SetDirty(p);
            return p;
        }

        static void Select()
        {
            var h = Object.FindAnyObjectByType<StoreHub>();
            if (h != null) { Selection.activeGameObject = h.gameObject; EditorGUIUtility.PingObject(h.gameObject); }
        }

        static void WriteGuide()
        {
            string path = Root + "/HOW TO EDIT THE STORE.txt";
            if (File.Exists(path)) return;
            File.WriteAllText(path, Guide);
            AssetDatabase.ImportAsset(path);
        }

        const string Guide =
@"=====================================================================
 STORY IN STOCK  -  HOW TO EDIT THE STORE (the main screen)
=====================================================================
The store is its own scene: Assets/Hub/Hub_store.unity. The story shows it
with one line in chapter1.txt:     @hub store
The player looks around (drag, or the < > arrows), taps the FRONT DESK
(left = candy, right = note book), restocks at the SHELVES on the left wall
and taps a customer's bubble. That customer's story then plays from its
@label (cinematic -> choice -> mini game -> the end of the story) and the
next  @hub store  line brings the player back here.

 Open:  Story in Stock > Store > Open Store.  Press Play to try the camera.


---------------------------------------------------------------------
 1. THE STORE PICTURE  (one image, two walls)
---------------------------------------------------------------------
 Select  STORE PICTURE (one image, two walls)  and drag the picture into 'Art'.
   Copy  = the same picture on the front wall and on the left wall.
   Split = one long picture folded at the corner ('Split At' = where the
           corner is in the picture), so it reads as one continuous room.
 'Height' = wall height in metres. Move the CORNER object to move both walls.


---------------------------------------------------------------------
 2. THE LAYERS
---------------------------------------------------------------------
 BACKGROUND   the two walls, the floor, the SHELVES (tap to restock)
 CHARACTERS   the customers
 FOREGROUND   the FRONT DESK
 Every card is a LayerArt: drag the PNG into 'Art'. 'Cast Shadows' gives a
 soft watercolor shadow on the wall behind (on for the customers).

 FRONT DESK: 'Split' moves the line between CANDY (left) and BOOK (right).
 SHELVES / FRONT DESK actions: None, Candy, Book, Shelves, or Story (plays
 'Story Label').


---------------------------------------------------------------------
 3. THE CUSTOMERS
---------------------------------------------------------------------
 Select a customer (HubCharacter):
   Display Name   the name over the bubble
   Story Label    the @label in chapter1.txt their story starts at
   Bubble Text    what the bubble says
   Repeatable     can their story be played again
   Head Height    where the bubble / subtitles sit (orange gizmo)
   Idle Lines     what they say while waiting: text + optional voice clip.
                  With a clip the subtitle is timed to the audio.
 New customer: duplicate one (Ctrl+D), move it, change its fields.


---------------------------------------------------------------------
 4. THE CAMERA
---------------------------------------------------------------------
 VIEWS (move these to reframe): VIEW 0 - Counter, VIEW 1 - Shelves (left).
 Select a view and move / turn it; the camera glides between them.
 More views: duplicate a view and add it to STORE > Views (to the left = later).
 STORE > Smooth Time = how soft the move is.


---------------------------------------------------------------------
 5. THE LIGHT  (watercolor)
---------------------------------------------------------------------
 All pictures use the 'Story in Stock/Watercolor' material
 (Assets/Cinematics/Shared/Layer_HardEdges.mat). Its settings:
   Shadow Pigment     the colour of shade (violet), never black
   Wash Softness      how soft the edge between light and shade is
   Edge Bleed         how ragged / painted that edge is
   Pooled Paint Edge  darker line where a wash ends
   Granulation        speckle inside the shade
   Paper Grain        paper texture over everything
 Light groups (LIGHTS): each one lights only the layers ticked in it.
   ALL - Sun            soft sun through the door, casts the soft shadows
   BG - Shop Lamps      warm lamps; the Corner Lamp lights BOTH walls
   CHAR - Soft Fill     keeps faces readable
   FG - Desk Lamp       the desk
 Because light and paper grain are worked out in the room (not per picture),
 the shading carries straight across the corner where the walls meet.

 Rebuild from scratch (loses your edits):
   Story in Stock > Store > Build Store (placeholders)
";
    }
}
#endif

#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Timeline;

namespace StoryInStock.EditorTools
{
    /// <summary>
    /// Story in Stock / Cinematic menu: builds the 2.5D intro cinematic out of placeholder cards, three depth layers,
    /// light groups per layer and a Timeline that moves the camera, the lights and the captions.
    /// Read Assets/Cinematics/HOW TO EDIT CINEMATICS.txt for the editing side.
    /// </summary>
    public static class CinematicTools
    {
        public const string Root = "Assets/Cinematics";
        const string Shared = Root + "/Shared";
        const string IntroDir = Root + "/Intro";
        const string IntroScene = IntroDir + "/Cine_intro.unity";

        [MenuItem("Story in Stock/Cinematic/Open Intro Cinematic")]
        public static void OpenIntro()
        {
            if (!File.Exists(IntroScene)) { if (EditorUtility.DisplayDialog("Intro cinematic", "It has not been built yet. Build it now?", "Build", "Cancel")) BuildIntro(true); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(IntroScene);
            SelectDirector();
        }

        /// <summary>Cinematics (Assets/Cinematics/**/Cine_*.unity) and stores (Assets/Hub/**/Hub_*.unity) must be in the build list to load.</summary>
        [MenuItem("Story in Stock/Cinematic/Add Cinematic Scenes To Build")]
        public static void AddScenesToBuild()
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            int added = 0;
            foreach (var pair in new[] { new[] { Root, CinematicDirector.ScenePrefix }, new[] { HubTools.Root, StoreHub.ScenePrefix } })
            {
                if (!Directory.Exists(pair[0])) continue;
                foreach (var f in Directory.GetFiles(pair[0], pair[1] + "*.unity", SearchOption.AllDirectories))
                {
                    string path = f.Replace('\\', '/');
                    if (list.Exists(delegate (EditorBuildSettingsScene s) { return s.path == path; })) continue;
                    list.Add(new EditorBuildSettingsScene(path, true));
                    added++;
                }
            }
            EditorBuildSettings.scenes = list.ToArray();
            if (added > 0) Debug.Log("[StoryInStock] Added " + added + " cinematic / store scene(s) to the build list.");
        }

        // ================================================================ build the intro
        [MenuItem("Story in Stock/Cinematic/Build Intro Cinematic (placeholders)")]
        public static void BuildIntroMenu() { BuildIntro(true); }

        /// <summary>ask = false skips the confirmation dialogs (for automation); unsaved scene changes are then discarded.</summary>
        public static void BuildIntro(bool ask)
        {
            if (ask && File.Exists(IntroScene) &&
                !EditorUtility.DisplayDialog("Rebuild intro cinematic?", "This replaces Cine_intro and its Timeline with the starting placeholders. Your own changes to them are lost.", "Rebuild", "Cancel"))
                return;
            if (ask && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            foreach (var d in new[] { Root, Shared, IntroDir }) Directory.CreateDirectory(d);
            AssetDatabase.Refresh();
            NameRenderingLayers();
            var mats = SharedMaterials();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var fogCol = new Color(0.09f, 0.1f, 0.16f);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.2f, 0.22f, 0.3f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = fogCol;
            RenderSettings.fogStartDistance = 10f;
            RenderSettings.fogEndDistance = 55f;

            // ---------------------------------------------------------------- director + camera
            var rootGo = new GameObject("INTRO CINEMATIC");
            var director = rootGo.AddComponent<CinematicDirector>();
            var pd = rootGo.AddComponent<PlayableDirector>();
            director.timeline = pd;

            var rig = new GameObject("CAMERA RIG");
            rig.transform.SetParent(rootGo.transform, false);
            rig.transform.position = new Vector3(-6.5f, 1.45f, -5f);
            var rigAnim = rig.AddComponent<Animator>();
            var camGo = new GameObject("Camera");
            camGo.transform.SetParent(rig.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = fogCol;
            cam.fieldOfView = 38f;
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 120f;
            camGo.AddComponent<AudioListener>();
            var cine = camGo.AddComponent<CineCamera>();
            var camData = cam.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            director.cam = cam;

            // ---------------------------------------------------------------- the three layers
            var bg = LayerRoot(rootGo.transform, "BACKGROUND", StageLayer.Background);
            var chars = LayerRoot(rootGo.transform, "CHARACTERS", StageLayer.Characters);
            var fg = LayerRoot(rootGo.transform, "FOREGROUND", StageLayer.Foreground);

            var sky = Art(bg, "Sky", mats, new Vector3(0, -4, 45), 34f, 3.2f, new Color(0.25f, 0.28f, 0.4f), "SKY / CLOUDS");
            var ground = Art(bg, "Street", mats, new Vector3(0, 0, 12), 40f, 1.6f, new Color(0.32f, 0.33f, 0.38f), "", LayerArt.Pivot.Center);
            ground.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            Art(bg, "Building A", mats, new Vector3(-9, 0, 24), 11f, 0.8f, new Color(0.42f, 0.4f, 0.5f), "BUILDING A");
            Art(bg, "Building B", mats, new Vector3(-1, 0, 26), 14f, 0.7f, new Color(0.36f, 0.36f, 0.46f), "BUILDING B");
            Art(bg, "Building C", mats, new Vector3(8, 0, 23), 9f, 1.1f, new Color(0.45f, 0.42f, 0.5f), "BUILDING C");
            Art(bg, "Shop Fronts", mats, new Vector3(0, 0, 12), 4.5f, 6f, new Color(0.55f, 0.5f, 0.55f), "SHOP FRONTS");
            var board = Art(bg, "Poster Board", mats, new Vector3(0, 0.35f, 6f), 2.3f, 5.4f, new Color(0.55f, 0.45f, 0.38f), "");
            float[] px = { -4.6f, -2.5f, -0.4f, 1.7f };
            Color[] pc = { new Color(0.85f, 0.7f, 0.6f), new Color(0.7f, 0.78f, 0.85f), new Color(0.85f, 0.82f, 0.6f), new Color(0.75f, 0.68f, 0.8f) };
            for (int i = 0; i < px.Length; i++)
                Art(board.transform, "Poster " + (i + 1), mats, new Vector3(px[i], 0.45f, -0.03f), 1.3f, 0.72f, pc[i], "POSTER " + (i + 1)).transform.localRotation = Quaternion.Euler(0, 0, (i % 2 == 0 ? 2f : -3f));
            var help = Art(board.transform, "HELP WANTED Poster", mats, new Vector3(4.4f, 0.4f, -0.04f), 1.5f, 0.72f, new Color(1f, 0.95f, 0.85f), "HELP WANTED");

            var player = Art(chars, "Player", mats, new Vector3(-6f, 0f, 3f), 1.72f, 0.38f, new Color(0.28f, 0.26f, 0.32f), "PLAYER");
            var playerAnim = player.gameObject.AddComponent<Animator>();

            Art(fg, "Lamp Post", mats, new Vector3(-1.8f, 0f, 0.7f), 4.6f, 0.1f, new Color(0.16f, 0.16f, 0.2f), "LAMP");
            Art(fg, "Railing", mats, new Vector3(3.2f, 0f, 0.9f), 0.9f, 3.2f, new Color(0.2f, 0.2f, 0.25f), "RAILING");
            Art(fg, "Bush", mats, new Vector3(-6.8f, 0f, 0.3f), 1.3f, 1.6f, new Color(0.18f, 0.24f, 0.22f), "BUSH");
            var rain = Rain(rig.transform, mats[2]);

            // ---------------------------------------------------------------- light groups, one per job
            var lights = new GameObject("LIGHTS");
            lights.transform.SetParent(rootGo.transform, false);
            var lightsAnim = lights.AddComponent<Animator>();

            var night = Group(lights.transform, "BG - Night Ambience", StageLayerMask.Background);
            var moon = MakeLight(night.transform, "Moon", LightType.Directional, new Color(0.55f, 0.65f, 1f), 0.7f, Vector3.zero, Quaternion.Euler(35f, -25f, 0f));
            MakeLight(night.transform, "Street Glow", LightType.Point, new Color(0.45f, 0.55f, 0.95f), 3f, new Vector3(0f, 5f, 4f), Quaternion.identity, 14f);
            RenderSettings.sun = moon;

            var posterSpot = Group(lights.transform, "BG - Poster Spot", StageLayerMask.Background);
            Vector3 helpPos = help.transform.position + new Vector3(0f, 0.75f, 0f);
            MakeSpot(posterSpot.transform, "Poster Key", new Color(1f, 0.8f, 0.55f), 9f, helpPos + new Vector3(0.2f, 2.2f, -1.6f), helpPos, 7f, 50f);
            posterSpot.flicker = 0.12f;

            var charKey = Group(lights.transform, "CHAR - Key & Rim", StageLayerMask.Characters);
            charKey.follow = player.transform;
            charKey.transform.position = player.transform.position;
            Vector3 chest = player.transform.position + new Vector3(0f, 1.2f, 0f);
            MakeSpot(charKey.transform, "Key", new Color(0.85f, 0.88f, 1f), 6f, chest + new Vector3(-1.3f, 1.2f, -2f), chest, 7f, 55f);
            MakeLight(charKey.transform, "Rim", LightType.Point, new Color(0.5f, 0.7f, 1f), 3f, new Vector3(0.6f, 2f, 0.9f), Quaternion.identity, 3f);

            var fgFill = Group(lights.transform, "FG - Silhouette", StageLayerMask.Foreground);
            MakeLight(fgFill.transform, "Low Fill", LightType.Directional, new Color(0.4f, 0.48f, 0.75f), 0.35f, Vector3.zero, Quaternion.Euler(20f, 0f, 0f));

            var lightning = Group(lights.transform, "ALL - Lightning", StageLayerMask.All);
            MakeLight(lightning.transform, "Flash", LightType.Directional, new Color(0.9f, 0.93f, 1f), 2.6f, Vector3.zero, Quaternion.Euler(55f, 25f, 0f));
            lightning.dimmer = 0f;

            // ---------------------------------------------------------------- look
            var volGo = new GameObject("POST FX (vignette, grain, bloom)");
            volGo.transform.SetParent(rootGo.transform, false);
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = PostFx(IntroDir + "/Intro_PostFX.asset");

            // ---------------------------------------------------------------- the timeline
            var tl = FreshTimeline(IntroDir + "/Intro_Timeline.playable", 15f);
            pd.playableAsset = tl;
            pd.playOnAwake = false;
            pd.extrapolationMode = DirectorWrapMode.Hold;

            var caps = tl.CreateTrack<CaptionTrack>(null, "Captions");
            pd.SetGenericBinding(caps, director);
            Caption(caps, 0.6, 5.6, "It is a rainy, gloomy day. You walk past a board of posters... and suddenly stop at the end of it.");
            Caption(caps, 6.6, 11.4, "HELP WANTED.\n\"Before you successfully remember yourself, you can try to help others remember themselves.\"\nThis is your chance for a fresh start.");
            Caption(caps, 11.9, 14.6, "Could it be time?");

            var camTrack = AnimTrack(tl, pd, "Camera Moves", rigAnim);
            var cc = camTrack.infiniteClip;
            Pos(cc, "", new[] { 0f, 6.5f, 8.5f, 15f }, new[] { -6.5f, 3.3f, 4.4f, 4.4f },
                        new[] { 0f, 6.5f, 11f, 15f }, new[] { 1.45f, 1.5f, 1.62f, 1.64f },
                        new[] { 0f, 6.5f, 8.5f, 11.5f, 15f }, new[] { -5f, -4.6f, -2.4f, 0.4f, 1.4f });
            Curve(cc, "Camera", typeof(Camera), "field of view", new[] { 0f, 8f, 15f }, new[] { 38f, 35f, 27f });
            Curve(cc, "Camera", typeof(CineCamera), "handheld", new[] { 0f, 8f, 11f }, new[] { 0.3f, 0.2f, 0.1f });
            Curve(cc, "Camera", typeof(CineCamera), "shake", new[] { 0f, 12.35f, 12.45f, 13.2f }, new[] { 0f, 0f, 0.7f, 0f });

            var walkTrack = AnimTrack(tl, pd, "Player Walk", playerAnim);
            var wc = walkTrack.infiniteClip;
            var bobT = new List<float>(); var bobV = new List<float>();
            for (float t = 0f; t < 6.9f; t += 0.36f) { bobT.Add(t); bobV.Add(bobT.Count % 2 == 0 ? 0.045f : 0f); }
            bobT.Add(7.3f); bobV.Add(0f);
            Pos(wc, "", new[] { 0f, 6.9f, 15f }, new[] { -6f, 3.6f, 3.6f }, bobT.ToArray(), bobV.ToArray(), new[] { 0f, 15f }, new[] { 3f, 3f });

            var lightTrack = AnimTrack(tl, pd, "Light Cues", lightsAnim);
            var lc = lightTrack.infiniteClip;
            Curve(lc, "BG - Poster Spot", typeof(LightGroup), "dimmer", new[] { 0f, 6.2f, 8.8f, 15f }, new[] { 0.05f, 0.05f, 1f, 1.25f });
            Curve(lc, "BG - Night Ambience", typeof(LightGroup), "dimmer", new[] { 0f, 9f, 15f }, new[] { 1f, 1f, 0.75f });
            Curve(lc, "ALL - Lightning", typeof(LightGroup), "dimmer", new[] { 0f, 12.3f, 12.36f, 12.5f, 12.58f, 13.1f }, new[] { 0f, 0f, 1f, 0.15f, 0.9f, 0f }, false);

            var rainTrack = tl.CreateTrack<ControlTrack>(null, "Rain");
            var rainClip = rainTrack.CreateClip<ControlPlayableAsset>();
            rainClip.start = 0; rainClip.duration = 15; rainClip.displayName = "Rain";
            var rainAsset = (ControlPlayableAsset)rainClip.asset;
            rainAsset.sourceGameObject.exposedName = System.Guid.NewGuid().ToString("N");
            pd.SetReferenceValue(rainAsset.sourceGameObject.exposedName, rain.gameObject);

            pd.time = 0; pd.Evaluate();
            foreach (var g in rootGo.GetComponentsInChildren<LightGroup>(true)) g.Apply();

            EditorUtility.SetDirty(tl);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, IntroScene);
            AddScenesToBuild();
            WriteGuide();
            SelectDirector();
            Debug.Log("[StoryInStock] Intro cinematic built: " + IntroScene + ". Open Window > Sequencing > Timeline to edit it, or press Play to watch it.");
        }

        // ================================================================ pieces (also used by the director inspector)
        public static Material[] SharedMaterials()
        {
            Directory.CreateDirectory(Shared);
            // pictures use the watercolor light (Assets/Shaders/Watercolor.shader): soft washes, violet shadows, paper grain
            var hard = Mat(Shared + "/Layer_HardEdges.mat", Watercolor, delegate (Material m)
            {
                WatercolorLook(m); m.SetFloat("_Cutoff", 0.35f);
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
                m.SetFloat("_ZWrite", 1);
                m.renderQueue = (int)RenderQueue.AlphaTest;
            });
            var soft = Mat(Shared + "/Layer_SoftEdges.mat", Watercolor, delegate (Material m)
            {
                WatercolorLook(m); m.SetFloat("_Cutoff", 0.01f);
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0);
                m.renderQueue = (int)RenderQueue.Transparent;
            });
            var rain = Mat(Shared + "/Rain.mat", "Universal Render Pipeline/Particles/Unlit", delegate (Material m)
            {
                m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 2);
                m.SetColor("_BaseColor", new Color(0.75f, 0.82f, 1f, 0.45f));
            });
            // depth-tested labels for the placeholder cards (the built-in text material draws on top of everything)
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var label = Mat(Shared + "/PlaceholderLabel.mat", "Universal Render Pipeline/Unlit", delegate (Material m)
            {
                m.SetFloat("_Surface", 0); m.SetFloat("_AlphaClip", 1); m.SetFloat("_Cutoff", 0.5f);
                m.SetTexture("_BaseMap", font.material.mainTexture);
                m.SetColor("_BaseColor", new Color(0.1f, 0.1f, 0.14f));
            });
            return new[] { hard, soft, rain, label };
        }

        public const string Watercolor = "Story in Stock/Watercolor";

        /// <summary>The house watercolor look (also resets materials made with older, plainer settings).</summary>
        public static void WatercolorLook(Material m)
        {
            // tuned for the painted art and for easy viewing: the picture keeps its own colours, the light adds calm,
            // soft washes and a gentle violet shade; the paint effects are kept quiet so the screen does not look busy
            m.SetColor("_ShadowTint", new Color(0.62f, 0.53f, 0.58f)); // warm rose-brown shade (cozy, not cold violet)
            m.SetFloat("_ShadowStrength", 0.7f);
            m.SetColor("_LightWarmth", new Color(1f, 0.95f, 0.86f));
            m.SetFloat("_WashSoftness", 0.18f);
            m.SetFloat("_WashThreshold", 0.5f);
            m.SetFloat("_Glazes", 0.5f);
            m.SetFloat("_Bleed", 0.45f);
            m.SetFloat("_BleedScale", 1.4f);
            m.SetFloat("_ShadowRag", 0.12f);
            m.SetFloat("_LampWash", 0.6f);
            m.SetFloat("_EdgeDarken", 0.45f);
            m.SetFloat("_PigmentVariation", 0.06f);
            m.SetFloat("_Blooms", 0.05f);
            m.SetFloat("_WetEdge", 0.12f);
            m.SetFloat("_PaperShow", 0.1f);
            m.SetFloat("_Granulation", 0.3f);
            m.SetFloat("_PaperGrain", 0.14f);
            m.SetFloat("_PaperScale", 22f);
            m.SetColor("_PaperColor", new Color(0.98f, 0.95f, 0.89f));
        }

        static Material Mat(string path, string shader, System.Action<Material> setup)
        {
            var sh = Shader.Find(shader);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            else if (sh != null && m.shader != sh) m.shader = sh; // older projects: switch the existing material over
            setup(m);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0); // both sides, so a flipped picture still shows
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0f);
            if (m.HasProperty("_SpecularHighlights")) m.SetFloat("_SpecularHighlights", 0f);
            if (m.HasProperty("_EnvironmentReflections")) m.SetFloat("_EnvironmentReflections", 0f);
            if (shader != Watercolor) BaseShaderGUI.SetupMaterialBlendMode(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        public static StageLayerRoot LayerRoot(Transform parent, string name, StageLayer layer)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var r = go.AddComponent<StageLayerRoot>();
            r.layer = layer;
            return r;
        }

        static LayerArt Art(Component parent, string name, Material[] mats, Vector3 pos, float height, float aspect, Color col, string label, LayerArt.Pivot pivot = LayerArt.Pivot.Bottom)
        {
            return Art(parent.transform, name, mats, pos, height, aspect, col, label, pivot);
        }

        public static LayerArt Art(Transform parent, string name, Material[] mats, Vector3 pos, float height, float aspect, Color col, string label, LayerArt.Pivot pivot = LayerArt.Pivot.Bottom)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "Quad";
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(go.transform, false);
            var r = q.GetComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;

            var lt = new GameObject("Label");
            lt.transform.SetParent(go.transform, false);
            var tm = lt.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.font = font;
            lt.GetComponent<MeshRenderer>().sharedMaterial = mats.Length > 3 ? mats[3] : font.material;
            tm.fontSize = 64; tm.characterSize = 0.5f;
            tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center;
            tm.color = new Color(0.1f, 0.1f, 0.14f);

            var a = go.AddComponent<LayerArt>();
            a.height = height; a.placeholderAspect = aspect; a.color = col; a.label = label; a.pivot = pivot;
            a.SetMaterials(mats[0], mats[1]);
            return a;
        }

        public static LightGroup Group(Transform parent, string name, StageLayerMask mask)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var g = go.AddComponent<LightGroup>();
            g.lights = mask;
            return g;
        }

        public static Light MakeLight(Transform parent, string name, LightType type, Color col, float intensity, Vector3 localPos, Quaternion rot, float range = 10f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.rotation = rot;
            var l = go.AddComponent<Light>();
            l.type = type; l.color = col; l.intensity = intensity; l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        public static Light MakeSpot(Transform parent, string name, Color col, float intensity, Vector3 worldPos, Vector3 target, float range, float angle)
        {
            var l = MakeLight(parent, name, LightType.Spot, col, intensity, Vector3.zero, Quaternion.identity, range);
            l.transform.position = worldPos;
            l.transform.rotation = Quaternion.LookRotation(target - worldPos);
            l.spotAngle = angle; l.innerSpotAngle = angle * 0.55f;
            return l;
        }

        static ParticleSystem Rain(Transform parent, Material mat)
        {
            var go = new GameObject("Rain (follows camera)");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 4.5f, 3.5f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 5f; main.loop = true; main.prewarm = true;
            main.startLifetime = 0.8f; main.startSpeed = 13f; main.startSize = 0.02f;
            main.startColor = new Color(0.8f, 0.85f, 1f, 0.55f);
            main.maxParticles = 2000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 700f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3(10f, 6f, 0.1f);
            sh.rotation = new Vector3(90f, 0f, 0f);
            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.renderMode = ParticleSystemRenderMode.Stretch;
            pr.lengthScale = 5f; pr.velocityScale = 0.02f;
            pr.sharedMaterial = mat;
            pr.renderingLayerMask = StageLayers.RendererMask(StageLayer.Foreground);
            ps.Play();
            return ps;
        }

        public static VolumeProfile PostFx(string path)
        {
            AssetDatabase.DeleteAsset(path);
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, path);
            var vig = p.Add<Vignette>(true); vig.intensity.value = 0.38f; vig.smoothness.value = 0.45f;
            var bloom = p.Add<Bloom>(true); bloom.intensity.value = 0.7f; bloom.threshold.value = 0.95f;
            var grain = p.Add<FilmGrain>(true); grain.intensity.value = 0.3f;
            var col = p.Add<ColorAdjustments>(true); col.saturation.value = -18f; col.postExposure.value = 0.1f;
            col.colorFilter.overrideState = false; col.hueShift.overrideState = false; col.contrast.value = 8f;
            foreach (var c in p.components) { c.name = c.GetType().Name; AssetDatabase.AddObjectToAsset(c, p); }
            EditorUtility.SetDirty(p);
            return p;
        }

        public static TimelineAsset FreshTimeline(string path, float seconds)
        {
            AssetDatabase.DeleteAsset(path);
            var tl = ScriptableObject.CreateInstance<TimelineAsset>();
            AssetDatabase.CreateAsset(tl, path);
            tl.durationMode = TimelineAsset.DurationMode.FixedLength;
            tl.fixedDuration = seconds;
            return tl;
        }

        public static void Caption(CaptionTrack track, double start, double end, string text)
        {
            var c = track.CreateClip<CaptionClip>();
            c.start = start; c.duration = end - start;
            c.easeInDuration = 0.5; c.easeOutDuration = 0.5;
            ((CaptionClip)c.asset).text = text;
            c.displayName = text.Length > 24 ? text.Substring(0, 24) + "..." : text;
        }

        public static AnimationTrack AnimTrack(TimelineAsset tl, PlayableDirector pd, string name, Animator target)
        {
            var t = tl.CreateTrack<AnimationTrack>(null, name);
            t.trackOffset = TrackOffset.ApplyTransformOffsets; // keys are real scene positions
            t.CreateInfiniteClip(name);
            pd.SetGenericBinding(t, target);
            return t;
        }

        public static void Pos(AnimationClip clip, string path, float[] tx, float[] vx, float[] ty, float[] vy, float[] tz, float[] vz)
        {
            Curve(clip, path, typeof(Transform), "m_LocalPosition.x", tx, vx);
            Curve(clip, path, typeof(Transform), "m_LocalPosition.y", ty, vy);
            Curve(clip, path, typeof(Transform), "m_LocalPosition.z", tz, vz);
        }

        public static void Curve(AnimationClip clip, string path, System.Type type, string prop, float[] times, float[] values, bool smooth = true)
        {
            var c = new AnimationCurve();
            for (int i = 0; i < times.Length; i++) c.AddKey(times[i], values[i]);
            for (int i = 0; i < c.length; i++)
            {
                var mode = smooth ? AnimationUtility.TangentMode.ClampedAuto : AnimationUtility.TangentMode.Linear;
                AnimationUtility.SetKeyLeftTangentMode(c, i, mode);
                AnimationUtility.SetKeyRightTangentMode(c, i, mode);
            }
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, type, prop), c);
        }

        public static void NameRenderingLayers()
        {
            var tm = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (tm == null || tm.Length == 0) return;
            var so = new SerializedObject(tm[0]);
            var layers = so.FindProperty("m_RenderingLayers");
            if (layers == null || !layers.isArray) return;
            string[] names = { "Background", "Characters", "Foreground", "Outside" };
            for (int i = 0; i < names.Length; i++)
            {
                if (layers.arraySize <= i + 1) layers.arraySize = i + 2;
                layers.GetArrayElementAtIndex(i + 1).stringValue = names[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SelectDirector()
        {
            var d = Object.FindAnyObjectByType<CinematicDirector>();
            if (d == null) return;
            Selection.activeGameObject = d.gameObject;
            EditorGUIUtility.PingObject(d.gameObject);
        }

        static void WriteGuide()
        {
            string path = Root + "/HOW TO EDIT CINEMATICS.txt";
            if (File.Exists(path)) return;
            File.WriteAllText(path, Guide);
            AssetDatabase.ImportAsset(path);
        }

        const string Guide =
@"=====================================================================
 STORY IN STOCK  -  HOW TO EDIT A CINEMATIC (2.5D)
=====================================================================
A cinematic is its own little scene (Assets/Cinematics/Intro/Cine_intro.unity)
made of flat pictures standing at different depths. Because the camera is a
real 3D camera, things far away move slowly and things close move fast when it
moves (parallax). The story plays it with one line in chapter1.txt:

    @cinematic intro          (plays the scene called Cine_intro)

Tap / Space skips it, Esc pauses it.


---------------------------------------------------------------------
 1. OPEN IT
---------------------------------------------------------------------
 Menu:  Story in Stock > Cinematic > Open Intro Cinematic
 Menu:  Window > Sequencing > Timeline   (keep this window open)
 Click INTRO CINEMATIC in the Hierarchy. The Timeline shows its tracks.
 Press Play to watch it by itself (Game view at 9:16 portrait).


---------------------------------------------------------------------
 2. THE LAYERS  (Hierarchy)
---------------------------------------------------------------------
 BACKGROUND    sky, buildings, street, poster board        far away
 CHARACTERS    the people                                   middle
 FOREGROUND    lamp post, railing, bush, things in front    close
 Each layer has a 'visible' tick box so you can hide it while you work.

 Every coloured card is a LayerArt. To put real art on it:
   - select the card, drag your PNG into 'Art'.
   - 'Height' is its size in metres (width follows the picture's shape).
   - 'Crop' cuts away empty canvas (e.g. x 0.05 w 0.37 for ERHU.png).
   - 'Soft Edges' for smooth anti-aliased edges (hard edges sort safer).
 To add a new card: select INTRO CINEMATIC and use the 'Add picture' buttons.
 Move cards with the Move tool. Bigger Z = further away.


---------------------------------------------------------------------
 3. THE LIGHTS  (LIGHTS in the Hierarchy)
---------------------------------------------------------------------
 Each group only lights the layer(s) ticked in its 'Lights' field:
   BG - Night Ambience    moon + street glow on the background only
   BG - Poster Spot       warm spot on the HELP WANTED poster
   CHAR - Key & Rim       follows the player; lights only characters
   FG - Silhouette        keeps the foreground dark
   ALL - Lightning        white flash on everything (dimmer 0 = off)
 'Dimmer' fades the whole group, 'Tint' recolours it, 'Flicker' makes it buzz.
 Change a single light as usual in its Light component.
 New light: drop it inside a group and it joins that group's layers.


---------------------------------------------------------------------
 4. THE TIMELINE  (what moves, and when)
---------------------------------------------------------------------
 Captions       one clip per caption. Drag to move, stretch to lengthen,
                type the words in the Inspector. Ease In/Out = soft fade.
 Camera Moves   the camera rig path, the zoom (field of view), hand-held
                wobble and the thunder shake.
 Player Walk    the player's walk and step bob.
 Light Cues     group dimmers: poster spot fade-up, lightning flash.
 Rain           keeps the rain running while you scrub the Timeline.

 To change a move:
   1. click the red record button on the track,
   2. move the playhead to a time,
   3. move/change the object in the Scene (or the value in the Inspector),
   4. click record again to stop.   A key is added at that time.
 To see or drag keys: right-click the track > Edit in Animation Window,
 or click the small curve icon on the track.
 Total length: click the Timeline asset > Duration.

 Rebuild from scratch (loses your edits):
   Story in Stock > Cinematic > Build Intro Cinematic (placeholders)
";
    }

    /// <summary>Buttons on the cinematic root for the everyday jobs.</summary>
    [CustomEditor(typeof(CinematicDirector))]
    public class CinematicDirectorEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var d = (CinematicDirector)target;
            EditorGUILayout.Space();
            EditorGUILayout.HelpBox("Edit the moves in Window > Sequencing > Timeline. Press Play to watch this cinematic by itself. Guide: Assets/Cinematics/HOW TO EDIT CINEMATICS.txt", MessageType.Info);

            if (GUILayout.Button("Open Timeline window", GUILayout.Height(26)))
                EditorApplication.ExecuteMenuItem("Window/Sequencing/Timeline");

            EditorGUILayout.LabelField("Add picture (placeholder card)", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            foreach (StageLayer l in System.Enum.GetValues(typeof(StageLayer)))
                if (GUILayout.Button(l.ToString())) AddPicture(d, l);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.LabelField("Add light group", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            foreach (StageLayerMask m in new[] { StageLayerMask.Background, StageLayerMask.Characters, StageLayerMask.Foreground, StageLayerMask.All })
                if (GUILayout.Button(m.ToString())) AddLightGroup(d, m);
            EditorGUILayout.EndHorizontal();
        }

        static void AddPicture(CinematicDirector d, StageLayer layer)
        {
            StageLayerRoot root = null;
            foreach (var r in d.GetComponentsInChildren<StageLayerRoot>(true)) if (r.layer == layer) root = r;
            if (root == null) return;
            float z = layer == StageLayer.Background ? 10f : layer == StageLayer.Characters ? 3f : 0.8f;
            Vector3 pos = d.cam != null ? new Vector3(d.cam.transform.position.x, 0f, z) : new Vector3(0, 0, z);
            var a = CinematicTools.Art(root.transform, "New " + layer + " Picture", CinematicTools.SharedMaterials(), root.transform.InverseTransformPoint(pos), 1.8f, 0.6f, new Color(0.8f, 0.8f, 0.85f), "NEW");
            Undo.RegisterCreatedObjectUndo(a.gameObject, "Add picture");
            Selection.activeGameObject = a.gameObject;
        }

        static void AddLightGroup(CinematicDirector d, StageLayerMask mask)
        {
            var lights = d.transform.Find("LIGHTS");
            var g = CinematicTools.Group(lights != null ? lights : d.transform, "New " + mask + " Lights", mask);
            Vector3 pos = d.cam != null ? d.cam.transform.position + d.cam.transform.forward * 4f + Vector3.up * 2f : Vector3.up * 3f;
            var l = CinematicTools.MakeLight(g.transform, "Light", LightType.Point, Color.white, 3f, Vector3.zero, Quaternion.identity, 8f);
            l.transform.position = pos;
            Undo.RegisterCreatedObjectUndo(g.gameObject, "Add light group");
            Selection.activeGameObject = l.gameObject;
        }
    }
}
#endif

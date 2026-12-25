using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

namespace StoryInStock
{
    /// <summary>Lets the dialogue text area report a tap (used to speed the story up).</summary>
    public class TapCatcher : MonoBehaviour, IPointerClickHandler
    {
        public System.Action onTap;
        /// <summary>Optional: where the tap was, 0..1 across and up the catcher.</summary>
        public System.Action<Vector2> onTapAt;
        /// <summary>Where the last tap was on the screen (pixels).</summary>
        public static Vector2 LastScreen;
        public void OnPointerClick(PointerEventData e)
        {
            LastScreen = e.position;
            if (onTapAt != null)
            {
                var rt = (RectTransform)transform; Vector2 local;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out local);
                onTapAt(Rect.PointToNormalized(rt.rect, local));
            }
            else if (onTap != null) onTap();
        }
    }

    /// <summary>Tap and horizontal drag on the store picture.</summary>
    public class HubInput : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        public System.Action<Vector2> onTap;
        public System.Action<float> onDrag, onRelease;
        float lastDx;

        Vector2 Norm(Vector2 screen)
        {
            var rt = (RectTransform)transform;
            Vector2 local;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screen, null, out local);
            return Rect.PointToNormalized(rt.rect, local);
        }

        public void OnBeginDrag(PointerEventData e) { lastDx = 0f; }
        public void OnDrag(PointerEventData e)
        {
            lastDx = Norm(e.position).x - Norm(e.position - e.delta).x;
            if (onDrag != null) onDrag(lastDx);
        }
        public void OnEndDrag(PointerEventData e) { if (onRelease != null) onRelease(lastDx * 12f); }
        public void OnPointerClick(PointerEventData e) { if (!e.dragging && onTap != null) onTap(Norm(e.position)); }
    }

    /// <summary>
    /// Runs the whole prototype: builds the UI, plays the story script, and hands over to the
    /// restock and phone-call mini games. Put this on one empty GameObject (the setup menu does it for you).
    /// </summary>
    public partial class StoryGame : MonoBehaviour
    {
        [Header("Art (the setup menu fills these in)")]
        public Texture2D storeBackground;
        public Texture2D uncleChen;
        public Rect uncleChenCrop = new Rect(0.05f, 0f, 0.37f, 1f);
        [Header("Optional shelf art. Leave empty to use coloured tiles.")]
        public Texture2D candyArt;
        public Texture2D teaArt;
        public Texture2D noodleArt;
        [Header("Text and sound")]
        public Font font;
        public TextAsset scriptOverride;
        public bool voiceOver = true;

        public enum Scr { Stock, Talk, Select, Dial, End, Cine, Photo, Hub, Fish, Chop, Phone, Walk, Card, Map, Find }
        enum Corner { Pause, Play, Back }

        // public surface used by the mini games
        public bool Paused { get; private set; }
        public RectTransform StageRT { get { return stage; } }

        StoryScript script;
        Canvas canvas;
        RectTransform stage;
        readonly Dictionary<Scr, GameObject> screens = new Dictionary<Scr, GameObject>();
        Scr current;
        bool skip, ended;
        int jump = -1;
        int endPick;

        // talk
        RectTransform artRect, sheetRect, logContent;
        Image artColor, artTint, sbTrack, sbHandle, badgeImg, placeholder;
        RawImage artBg, artChar;
        StageView stageView; StageLibrary stageLib; bool stageWarned;
        public static StoryGame Instance;
        Text placeholderText, headText, badgeText, hintText, lastLine;
        ScrollRect logScroll;
        bool sheetUp;
        // short-form video subtitles over the full-screen picture
        Text subText, subName, titleCard, tapHint;
        Image subChip;
        RectTransform subButtons;
        Coroutine subCo, titleCo;
        bool subRevealing, subRevealAll;
        string accentName = "salmon";
        // select
        Text selTitle, selTag;
        readonly Text[] selLabel = new Text[3];
        readonly Text[] selBadge = new Text[3];
        readonly Image[] selBadgeImg = new Image[3];
        readonly Image[] selInner = new Image[3], selNum = new Image[3];
        static readonly Color ChoiceCard = new Color(1f, 0.973f, 0.925f, 1f);   // FFF8EC
        static readonly Color MoreCard = new Color(1f, 0.82f, 0.36f, 1f);       // the gold card: more of the story
        readonly Image[] selMore = new Image[3];
        int picked;
        // end
        Text endTx, endTag, endAgain, endRestart;
        // cine
        RawImage cineImg; AspectRatioFitter cineFit; Text cineCap, cinePlace;
        VideoPlayer vp;
        // the store (hub)
        StoreHub hub; RenderTexture hubRT; RawImage hubImg; RectTransform hubOver;
        Button hubLeft, hubRight;
        Text hubLeftTx, hubRightTx;
        class HubHint { public HubClickable thing; public RectTransform root; }
        readonly List<HubHint> hubHints = new List<HubHint>();
        class HubTag { public HubCharacter who; public RectTransform root; public Button bubble; public Text bubbleTx, nameTx, sub; public GameObject subBox; }
        readonly List<HubTag> hubTags = new List<HubTag>();
        string hubPick;
        int hubReturn = -1, beatIndex, talker = -1, talkNext;
        float talkT, talkLen;
        string talkText = "";
        // overlays
        Image fade; Text toast; Image toastBg;
        GameObject pauseRoot, notesRoot, hud, cornerGo;
        // the design's bars and buttons (UI.pdf): black bars, cream buttons with icons (Resources/UI)
        RawImage pauseShot, voIcon; RenderTexture pauseBlur;
        Image selBg; RawImage selWall; Text selFound; readonly RawImage[] selSlot = new RawImage[3]; readonly Image[] selSeen = new Image[3]; readonly RectTransform[] selCard = new RectTransform[3];
        static readonly Color Cream = new Color(0.91f, 0.9f, 0.88f, 1f), Brown = new Color(0.37f, 0.22f, 0.16f, 1f), SelectBg = new Color(0.79f, 0.73f, 0.64f, 1f);
        Image cornerImg; GameObject cPause, cPlay, cBack;
        Button voBtn; Text aTxt; int textLvl;
        RawImage selPic; AspectRatioFitter selFit;
        string storyFocus = "chen";   // who the current story is about (for the choice screen)
        int lastChoiceAt = -1;        // the last choice, for "TRY THE OTHER CHOICE"
        /// <summary>How fast the story plays by itself, like a video: 1, 1.5 or 2 (the "1x" button).</summary>
        public static float PlaySpeed = 1f;
        Font dialogueFont;   // Times New Roman: subtitles, the conversation log and the story phrases in the store

        /// <summary>Puts a text in the dialogue font (Times New Roman), if it's there.</summary>
        void Dialogue(Text t) { if (t != null && dialogueFont != null) t.font = dialogueFont; }
        AudioClip voiceSrc, voiceNow;   // the line being spoken: its own clip, and the (sped up) copy playing
        float voiceSpeed = 1f;

        /// <summary>A spoken line at the chosen speed: faster, but at its own pitch (TimeStretch).</summary>
        void PlayVoiceLine(AudioClip clip)
        {
            var fast = TimeStretch.Get(clip, PlaySpeed);
            voiceSrc = clip; voiceSpeed = fast != null && fast != clip ? PlaySpeed : 1f;
            voiceNow = fast != null ? fast : clip;
            voice.pitch = 1f; voice.clip = voiceNow; voice.Play();
        }

        /// <summary>The speed button pressed mid-line: carry on from the same word in the new speed's copy.</summary>
        void RespeedVoice()
        {
            if (voice == null) return;
            voice.pitch = 1f;
            if (voiceSrc == null || !voice.isPlaying || voice.clip != voiceNow) return;
            float at = voice.time * voiceSpeed;   // seconds into the original line
            var fast = TimeStretch.Get(voiceSrc, PlaySpeed);
            voiceSpeed = fast != null && fast != voiceSrc ? PlaySpeed : 1f;
            voiceNow = fast != null ? fast : voiceSrc;
            voice.clip = voiceNow;
            voice.Play();
            voice.time = Mathf.Clamp(at / voiceSpeed, 0f, Mathf.Max(0f, voiceNow.length - 0.02f));
        }
        Text speedTxt;
        Corner cornerMode = Corner.Pause;
        int restockIndex;
        // audio
        AudioSource sfx, voice, guide;
        MusicBox tunes;
        [Header("Home page music (the store screen). Files in Assets/Resources/Audio")]
        public string homeMusic = "erhu";
        [Range(0f, 1f)] public float homeMusicVolume = 0.4f;
        public string homeAmbience = "ambience";
        [Range(0f, 1f)] public float homeAmbienceVolume = 0.5f;
        RawImage propImg; AspectRatioFitter propFit; float propT;
        // sub games + notes
        RestockGame restock, restockCabinet;
        DialGame dial;
        FishGame fishGame; ChopGame chopGame; PhoneGame phoneGame; WalkGame walkGame;
        readonly Dictionary<string, int> recallTries = new Dictionary<string, int>();
        /// <summary>Which of each customer's stories plays next (chen, chen2, chen3...).</summary>
        static readonly Dictionary<string, int> chapterStep = new Dictionary<string, int>();
        GameObject candyCard; RawImage candyPic; Text candyName; Coroutine candyCo;
        PhotoGame photo;
        GameObject photoBox;
        RawImage photoImg;
        AspectRatioFitter photoFit;
        readonly Dictionary<string, Texture2D> photos = new Dictionary<string, Texture2D>();
        class Task { public string t; public bool d; }
        readonly List<Task> tasks = new List<Task>();
        int selTask = -1; bool bookOpen;
        RectTransform leaf; Text taskCount;

        // ======================================================== setup
        void Awake()
        {
            Instance = this;
            PhoneInput.Prepare();
            // the buttons and screens keep the game's own font; what people SAY is in Times New Roman (Resources/Fonts/times)
            if (font != null) UIKit.BodyFont = font;
            dialogueFont = Resources.Load<Font>("Fonts/times");
            var kw = Resources.Load<TextAsset>("Story/keywords");
            if (kw != null) Caption.SetKeywords(kw.text.Replace("\r", "").Split('\n'));
            var src = scriptOverride != null ? scriptOverride : Resources.Load<TextAsset>("Story/chapter1");
            if (src == null) { Debug.LogError("[StoryInStock] Missing Assets/Resources/Story/chapter1.txt"); enabled = false; return; }
            script = ScriptParser.Parse(src.text);

            sfx = gameObject.AddComponent<AudioSource>();
            voice = gameObject.AddComponent<AudioSource>();
            guide = gameObject.AddComponent<AudioSource>();
            tunes = gameObject.AddComponent<MusicBox>(); tunes.voices = new[] { voice, guide };
            Motion.OnBuzz = Rumble;   // every rumble is also heard and seen (Unity Remote and some phones cannot vibrate)

            tasks.Add(new Task { t = "Restock the shelves" });
            tasks.Add(new Task { t = "Help the customer at the counter" });

            BuildStage();
            BuildLoading();
        }

        void OnDestroy()
        {
            if (photo != null) photo.Abort();
            if (Motion.OnBuzz == (System.Action<long>)Rumble) Motion.OnBuzz = null;
        }

        // ---------- the rumble you can hear and see ----------
        float rumbleT, rumbleAmp;

        /// <summary>A low buzzing sound and a small shake of the whole screen, as long as the vibration.</summary>
        public void Rumble(long ms)
        {
            if (sfx == null) return;
            float dur = Mathf.Clamp(ms / 1000f, 0.04f, 0.7f);
            bool big = ms >= 150;
            rumbleT = Mathf.Max(rumbleT, dur); rumbleAmp = Mathf.Max(rumbleAmp, big ? 14f : 5f);
#if UNITY_ANDROID && !UNITY_EDITOR
            return; // on the phone the motor really buzzes: no buzzing sound on top, only the small shake
#endif
            const int rate = 44100;
            int n = Mathf.CeilToInt(rate * dur);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Min(1f, i / (rate * 0.006f)) * Mathf.Clamp01((n - i) / (rate * 0.03f));
                float w = 2f * Mathf.PI * t;
                // a phone-motor buzz: a low hum with its overtones (so small speakers can play it), pulsing
                float v = Mathf.Sin(w * 110f) * 0.5f + Mathf.Sin(w * 220f) * 0.3f + Mathf.Sin(w * 330f) * 0.2f;
                v *= 0.75f + 0.25f * Mathf.Sin(w * 28f);
                data[i] = v * env;
            }
            var clip = AudioClip.Create("rumble", n, 1, rate, false);
            clip.SetData(data, 0);
            sfx.PlayOneShot(clip, big ? 0.55f : 0.35f);
            Destroy(clip, dur + 1f);
        }

        void Start()
        {
            if (enabled) StartCoroutine(Boot());
        }

        /// <summary>The first seconds: Snow and the loading circle are on screen while the pictures load in the background.</summary>
        IEnumerator Boot()
        {
            ShowLoading(true);
            yield return null;
            var lib = Resources.LoadAsync<StageLibrary>("StageLibrary");
            while (!lib.isDone) yield return null;
            stageLib = lib.asset as StageLibrary;
            yield return null;
            BuildCanvas();
            loadingRoot.transform.SetAsLastSibling();
            yield return null;
            ShowLoading(false);
            int first = 0;
            if (exhibition && script.labels.TryGetValue("exhibit", out first)) ExhibitStart();
            else first = 0;
            StartCoroutine(RunStory(first));
            yield return new WaitForSecondsRealtime(0.6f);      // the title is up: open the store behind it, so START goes straight in
            PreloadHub("store");
        }

        // ---------- loading ----------
        GameObject loadingRoot; RectTransform loadCat; Text loadText; bool loadingOn;


        // the store's scene, loaded once (in the background while the title is up) and kept
        AsyncOperation hubLoad; string hubLoadName = "";
        void PreloadHub(string key)
        {
            string sceneName = StoreHub.ScenePrefix + key;
            if (hub != null || hubLoad != null || !Application.CanStreamedLevelBeLoaded(sceneName)) return;
            Application.backgroundLoadingPriority = ThreadPriority.Low;   // the title screen stays smooth
            hubLoad = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
            hubLoadName = sceneName;
        }

        void BuildStage()
        {
            var cgo = new GameObject("StoryCanvas");
            cgo.transform.SetParent(transform, false);
            canvas = cgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var cs = cgo.AddComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1080, 1920);
            cs.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            cgo.AddComponent<GraphicRaycaster>();

            var back = UIKit.Box("Backdrop", cgo.transform, new Color(0.11f, 0.09f, 0.13f), false);
            UIKit.Stretch(back.rectTransform);

            stage = UIKit.Node("Stage", cgo.transform);
            stage.anchorMin = stage.anchorMax = stage.pivot = new Vector2(0.5f, 0.5f);
            stage.sizeDelta = new Vector2(1080, 1920);
            stage.gameObject.AddComponent<RectMask2D>();
        }

        void BuildCanvas()
        {
            BuildTalk(); BuildSelect(); BuildEnd(); BuildCine(); BuildHub();
            dial = new DialGame(this, stage); screens[Scr.Dial] = dial.root;
            photo = new PhotoGame(this, stage); screens[Scr.Photo] = photo.root;
            restock = new RestockGame(this, stage, stageLib);
            restockCabinet = new RestockGame(this, stage, stageLib, true);   // the cabinet behind you (@restock cabinet)
            restockCabinet.root.SetActive(false);
            fishGame = new FishGame(this, stage); screens[Scr.Fish] = fishGame.root;
            walkGame = new WalkGame(this, stage); screens[Scr.Walk] = walkGame.root;
            mapGame = new MapGame(this, stage); screens[Scr.Map] = mapGame.root;
            findGame = new FindGame(this, stage); screens[Scr.Find] = findGame.root;
            chopGame = new ChopGame(this, stage); screens[Scr.Chop] = chopGame.root;
            phoneGame = new PhoneGame(this, stage); screens[Scr.Phone] = phoneGame.root;
            screens[Scr.Stock] = restock.root;
            restockIndex = restock.root.transform.GetSiblingIndex();

            BuildExhibit();   // the exhibition's title screen, cards, gestures and the keepsake (StoryGame.Exhibit.cs)

            var fi = UIKit.Box("Fade", stage, Color.black, false);
            UIKit.Stretch(fi.rectTransform); fi.raycastTarget = false;
            fade = fi; var fc = fade.color; fc.a = 0; fade.color = fc;

            BuildPause(); BuildNotes(); BuildHud();
            BuildToast();
            foreach (var kv in screens) kv.Value.SetActive(false);
            pauseRoot.SetActive(false); notesRoot.SetActive(false);
            SetCorner(Corner.Pause);
            RefreshVoice();
        }

        // ---------- talk screen ----------
        void BuildTalk()
        {
            var root = UIKit.Box("Talk", stage, Color.white, false);
            UIKit.Stretch(root.rectTransform);
            screens[Scr.Talk] = root.gameObject;

            var art = UIKit.Node("Art", root.transform);
            artRect = UIKit.Place(art, 0, 0, 1080, 1920);
            art.gameObject.AddComponent<RectMask2D>();
            artColor = UIKit.Box("Color", art, UIKit.Salmon, false); UIKit.Stretch(artColor.rectTransform);

            var bgn = UIKit.Node("Store", art); UIKit.Place(bgn, 0, 0, 1080, 1077);
            artBg = bgn.gameObject.AddComponent<RawImage>(); artBg.raycastTarget = false;
            artBg.texture = storeBackground; artBg.uvRect = new Rect(0.342f, 0f, 0.316f, 1f);
            artBg.enabled = storeBackground != null;
            artTint = UIKit.Box("Tint", art, new Color(UIKit.Salmon.r, UIKit.Salmon.g, UIKit.Salmon.b, 0.62f), false);
            UIKit.Stretch(artTint.rectTransform); artTint.raycastTarget = false;

            var chn = UIKit.Node("Char", art); UIKit.Place(chn, 180, 420, 720, 1380);
            artChar = chn.gameObject.AddComponent<RawImage>(); artChar.raycastTarget = false;
            if (stageLib != null && stageLib.entries.Count > 0)
            {
                // the cinematic stage replaces the single background + single character picture
                stageView = StageView.Build(art, stageLib, UIKit.Salmon);
                artBg.gameObject.SetActive(false); artTint.gameObject.SetActive(false); chn.gameObject.SetActive(false);
            }
            // a close-up card for @prop (the phone, the glasses...)
            var pc = UIKit.Box("Prop", art, Color.clear);   // no card behind it: just the object, floating close to the camera
            UIKit.Place(pc.rectTransform, 270, 560, 540, 540);   // big and in the middle: a real close-up
            pc.raycastTarget = false;
            var pin0 = UIKit.Node("Inside", pc.transform); UIKit.Stretch(pin0); pin0.offsetMin = new Vector2(40, 40); pin0.offsetMax = new Vector2(-40, -40);
            var pp = UIKit.Node("Picture", pin0); UIKit.Stretch(pp);
            propImg = pp.gameObject.AddComponent<RawImage>(); propImg.raycastTarget = false;
            propFit = pp.gameObject.AddComponent<AspectRatioFitter>(); propFit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            pc.gameObject.SetActive(false);
            var pbn = UIKit.Node("PhotoBox", art); UIKit.Place(pbn, 100, 380, 880, 900);
            photoBox = pbn.gameObject;
            var pin = UIKit.Node("Photo", pbn); UIKit.Stretch(pin);
            photoImg = pin.gameObject.AddComponent<RawImage>(); photoImg.raycastTarget = false;
            photoFit = pin.gameObject.AddComponent<AspectRatioFitter>();
            photoFit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            photoBox.SetActive(false);
            placeholder = UIKit.Box("Placeholder", art, new Color(1, 1, 1, 0.85f));
            UIKit.Place(placeholder.rectTransform, 300, 560, 480, 760); placeholder.raycastTarget = false;
            placeholderText = UIKit.Label(placeholder.transform, "T", "", 54, UIKit.Coal); UIKit.Stretch(placeholderText.rectTransform);

            var sh = UIKit.Box("Sheet", root.transform, Color.white, false);
            sheetRect = UIKit.Place(sh.rectTransform, 0, 1077, 1080, 843);

            var grab = UIKit.Btn(sh.transform, "Grab", "", new Color(1, 1, 1, 0.001f), Color.white, 10);
            UIKit.Place(grab.GetComponent<RectTransform>(), 340, 0, 400, 64);
            var gh = UIKit.Box("Handle", grab.transform, Hex("C8C8C8"));
            UIKit.Place(gh.rectTransform, 134, 20, 132, 24); gh.raycastTarget = false;
            grab.onClick.AddListener(delegate { StartCoroutine(SheetTo(!sheetUp)); });

            headText = UIKit.Label(sh.transform, "Head", "", 62, UIKit.Ink, FontStyle.Bold, TextAnchor.UpperLeft);
            UIKit.Place(headText.rectTransform, 73, 60, 600, 170);
            var bd = UIKit.Box("Badge", root.transform, UIKit.Leaf);
            UIKit.Place(bd.rectTransform, 29, 230, 300, 86); badgeImg = bd;
            badgeText = UIKit.Label(bd.transform, "T", "IN LINE", 54, Color.white); UIKit.Stretch(badgeText.rectTransform);
            bd.gameObject.SetActive(false);

            var sr = UIKit.Node("LogScroll", sh.transform); UIKit.Place(sr, 73, 232, 880, 580);
            var vpn = UIKit.Node("Viewport", sr); UIKit.Stretch(vpn);
            var vimg = vpn.gameObject.AddComponent<Image>(); vimg.color = new Color(1, 1, 1, 0.001f);
            vpn.gameObject.AddComponent<RectMask2D>();
            var tc = vpn.gameObject.AddComponent<TapCatcher>(); tc.onTap = delegate { skip = true; };

            logContent = UIKit.Node("Content", vpn);
            logContent.anchorMin = new Vector2(0, 1); logContent.anchorMax = new Vector2(1, 1); logContent.pivot = new Vector2(0.5f, 1);
            logContent.anchoredPosition = Vector2.zero; logContent.sizeDelta = Vector2.zero;
            var vl = logContent.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 26; vl.padding = new RectOffset(0, 40, 6, 130);
            vl.childControlWidth = true; vl.childControlHeight = true;
            vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
            var fit = logContent.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            logScroll = sr.gameObject.AddComponent<ScrollRect>();
            logScroll.viewport = vpn; logScroll.content = logContent;
            logScroll.horizontal = false; logScroll.vertical = true;
            logScroll.movementType = ScrollRect.MovementType.Clamped;
            logScroll.scrollSensitivity = 40;

            var gradN = UIKit.Node("Fade", sh.transform); UIKit.Place(gradN, 60, 700, 910, 120);
            var gi = gradN.gameObject.AddComponent<Image>(); gi.sprite = UIKit.Grad(); gi.raycastTarget = false;

            var sbn = UIKit.Node("Scrollbar", sh.transform); UIKit.Place(sbn, 1022, 90, 26, 700);
            sbTrack = sbn.gameObject.AddComponent<Image>(); sbTrack.sprite = UIKit.Round(); sbTrack.type = Image.Type.Sliced;
            var sb = sbn.gameObject.AddComponent<Scrollbar>();
            var hn = UIKit.Node("Handle", sbn);
            hn.anchorMin = Vector2.zero; hn.anchorMax = Vector2.one; hn.offsetMin = Vector2.zero; hn.offsetMax = Vector2.zero;
            sbHandle = hn.gameObject.AddComponent<Image>(); sbHandle.sprite = UIKit.Round(); sbHandle.type = Image.Type.Sliced;
            sb.handleRect = hn; sb.targetGraphic = sbHandle; sb.direction = Scrollbar.Direction.BottomToTop;
            logScroll.verticalScrollbar = sb;
            logScroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;

            hintText = UIKit.Label(sh.transform, "Hint", "Tap the text to go faster", 28, Hex("8A8A8A"), FontStyle.Bold);
            UIKit.Place(hintText.rectTransform, 0, 792, 1080, 40);
            SetAccent("salmon");
            artChar.enabled = false; placeholder.gameObject.SetActive(false);

            // the old text sheet stays (it keeps the line history) but is hidden: the story now plays full screen
            sh.gameObject.SetActive(false);
            BuildSubtitles(root.transform);
            bd.transform.SetAsLastSibling();
        }

        /// <summary>Short-form video look: tap anywhere, big centred subtitles with the speaker's name, a title card.</summary>
        void BuildSubtitles(Transform root)
        {
            var tap = UIKit.Node("Tap", root); UIKit.Stretch(tap);
            tap.gameObject.AddComponent<Image>().color = new Color(1, 1, 1, 0.001f);
            // the right edge of the screen (like a video app) switches 1x / 2x; anywhere else: the next line
            tap.gameObject.AddComponent<TapCatcher>().onTapAt = delegate (Vector2 p)
            {
                if (buttonWaiting && stageView != null && stageView.HitActor(TapCatcher.LastScreen)) { actorTapped = true; return; }
                if (!attractOn && current == Scr.Talk && p.x > 0.84f && p.y > 0.12f && p.y < 0.86f) { ToggleSpeed(true); return; }
                if (!attractOn && current == Scr.Talk && PetSnow(TapCatcher.LastScreen)) return;
                if (subRevealing) subRevealAll = true; else skip = true;
            };

            // a soft dark wash at the bottom so white words stay readable on any picture
            var shade = UIKit.Node("SubtitleShade", root);
            shade.anchorMin = new Vector2(0, 0); shade.anchorMax = new Vector2(1, 0); shade.pivot = new Vector2(0.5f, 0.5f);
            shade.sizeDelta = new Vector2(0, 820); shade.anchoredPosition = new Vector2(0, 410);
            shade.localEulerAngles = new Vector3(0, 0, 180);
            var si = shade.gameObject.AddComponent<Image>(); si.sprite = UIKit.Grad(); si.color = new Color(0.06f, 0.04f, 0.08f, 0.78f); si.raycastTarget = false;

            subChip = UIKit.Box("Speaker", root, UIKit.Plum);
            var cr = subChip.rectTransform; cr.anchorMin = cr.anchorMax = new Vector2(0.5f, 0f); cr.pivot = new Vector2(0.5f, 0f);
            cr.anchoredPosition = new Vector2(0, 430); cr.sizeDelta = new Vector2(380, 74); subChip.raycastTarget = false;
            subName = UIKit.Label(subChip.transform, "T", "", 40, Color.white); UIKit.Stretch(subName.rectTransform);

            subText = UIKit.Label(root, "Subtitle", "", 58, Color.white, FontStyle.Bold, TextAnchor.UpperCenter, true);
            var tr = subText.rectTransform; tr.anchorMin = new Vector2(0, 0); tr.anchorMax = new Vector2(1, 0); tr.pivot = new Vector2(0.5f, 1f);
            tr.anchoredPosition = new Vector2(0, 410); tr.sizeDelta = new Vector2(-120, 300);
            subText.lineSpacing = 1.05f;
            Dialogue(subText);
            var o = subText.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0.05f, 0.03f, 0.07f, 0.85f); o.effectDistance = new Vector2(3, -3);
            var sd = subText.gameObject.AddComponent<Shadow>(); sd.effectColor = new Color(0, 0, 0, 0.5f); sd.effectDistance = new Vector2(0, -6);

            tapHint = UIKit.Label(root, "TapHint", "tap to continue", 28, new Color(1, 1, 1, 0.55f), FontStyle.Bold);
            UIKit.Place(tapHint.rectTransform, 0, 1840, 1080, 50);

            titleCard = UIKit.Label(root, "Title", "", 64, Color.white, FontStyle.Bold);
            UIKit.Place(titleCard.rectTransform, 60, 1130, 960, 200); // over the chest, never over a face
            var to = titleCard.gameObject.AddComponent<Outline>(); to.effectColor = new Color(0.05f, 0.03f, 0.07f, 0.8f); to.effectDistance = new Vector2(3, -3);
            titleCard.color = new Color(1, 1, 1, 0);

            subButtons = UIKit.Node("Buttons", root); UIKit.Place(subButtons, 140, 1180, 800, 140);
            ClearSubtitle();
        }

        static string SoundArgs(string s, float def, out float volume)
        {
            var t = s.Trim().Split(' ');
            if (t.Length < 2 || !float.TryParse(t[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out volume)) volume = def;
            return t[0];
        }

        /// <summary>A close-up of an object from the scene (Resources/Props), floating beside the character. "off" puts it away.</summary>
        void ShowProp(string key)
        {
            var tex = key == "off" || key == "" ? null : Resources.Load<Texture2D>("Props/" + key);
            if (tex != null) { propImg.texture = tex; propFit.aspectRatio = tex.width / (float)tex.height; propT = 0f; }
            propImg.transform.parent.parent.gameObject.SetActive(tex != null);
        }

        /// <summary>Says a spoken instruction (Resources/Audio/Guide). Returns its length; 0 when the VO button is off.</summary>
        public float Guide(string key)
        {
            var clip = voiceOver ? Resources.Load<AudioClip>("Audio/Guide/" + key) : null;
            if (clip == null) return 0f;
            guide.Stop(); guide.clip = clip; guide.volume = 0.8f; guide.Play();
            return clip.length;
        }
        public void StopGuide() { guide.Stop(); }

        // nudges: short remarks during a game ("Faster!", "Lift up"). Softer than the instructions, never over another
        // clip, the same remark at most every NudgeSame seconds, any remark at most every NudgeGap seconds.
        public static float NudgeGap = 6f, NudgeSame = 20f, NudgeVolume = 0.45f;
        readonly Dictionary<string, float> nudgedAt = new Dictionary<string, float>();
        float lastNudge = -99f;
        public void Nudge(string key)
        {
            if (!voiceOver || guide.isPlaying) return;
            float now = Time.unscaledTime;
            if (now - lastNudge < NudgeGap) return;
            float at; if (nudgedAt.TryGetValue(key, out at) && now - at < NudgeSame) return;
            var clip = Resources.Load<AudioClip>("Audio/Guide/" + key);
            if (clip == null) return;
            lastNudge = now; nudgedAt[key] = now;
            guide.clip = clip; guide.volume = NudgeVolume; guide.Play();
            StartCoroutine(GuideVolumeBack(clip.length));
        }
        IEnumerator GuideVolumeBack(float after)
        {
            yield return new WaitForSecondsRealtime(after + 0.05f);
            if (!guide.isPlaying) guide.volume = 1f;
        }

        void ClearSubtitle()
        {
            if (subCo != null) StopCoroutine(subCo);
            subRevealing = false;
            subText.text = ""; subChip.gameObject.SetActive(false); tapHint.gameObject.SetActive(false);
        }

        /// <summary>Show one line: who = speaker code (null for a stage direction). The words type out over part of the line's time.</summary>
        void SetSubtitle(string who, string text, float seconds)
        {
            if (subCo != null) StopCoroutine(subCo);
            bool narrator = who == "T";   // the narrator has no name tag: just big words, like the AI story videos
            bool spoken = !string.IsNullOrEmpty(who) && !narrator;
            subChip.gameObject.SetActive(spoken);
            if (spoken)
            {
                subName.text = Speakers.Name(who).ToUpper();
                subChip.color = Speakers.Col(who);
                subChip.rectTransform.sizeDelta = new Vector2(Mathf.Max(220, subName.preferredWidth + 70), 74);
            }
            subText.fontStyle = spoken || narrator ? FontStyle.Bold : FontStyle.Italic;
            subText.color = spoken || narrator ? Color.white : new Color(1f, 0.94f, 0.85f);
            tapHint.gameObject.SetActive(false);
            subCo = StartCoroutine(TypeSubtitle(Caption.AutoStar(text), Mathf.Max(0.25f, seconds * 0.8f)));   // keywords light up
        }

        IEnumerator TypeSubtitle(string text, float over)
        {
            subRevealing = true; subRevealAll = false;
            float t = 0f;
            while (t < over && !subRevealAll)
            {
                if (!Paused && !holdShaky) t += Time.unscaledDeltaTime * PlaySpeed;
                subText.text = Caption.Styled(text, Mathf.Clamp01(t / over), Highlight);
                yield return null;
            }
            subText.text = Caption.Styled(text, 1f, Highlight);
            subRevealing = false;
        }

        /// <summary>The colour of the *highlighted* words in the captions.</summary>
        const string Highlight = "FFD84A";

        IEnumerator TitleCard(string text)
        {
            titleCard.text = text;
            for (float t = 0f; t < 3f; t += Time.unscaledDeltaTime)
            {
                float a = t < 0.5f ? t / 0.5f : t > 2.3f ? 1f - (t - 2.3f) / 0.7f : 1f;
                titleCard.color = new Color(1, 1, 1, a);
                yield return null;
            }
            titleCard.color = new Color(1, 1, 1, 0);
        }

        static Color Hex(string h) { return UIKit.Hex(h); }

        void SetAccent(string name)
        {
            accentName = name;
            Color c = name == "blue" ? UIKit.Sky : UIKit.Salmon;
            artColor.color = c;
            if (stageView != null) stageView.SetAccent(c);
            artTint.color = new Color(c.r, c.g, c.b, 0.62f);
            sbHandle.color = name == "blue" ? Hex("6AA0F0") : Hex("F08A74");
            sbTrack.color = name == "blue" ? Hex("B7D2FA") : Hex("F9C9BD");
        }

        IEnumerator SheetTo(bool up)
        {
            sheetUp = up;
            float from = artRect.sizeDelta.y, to = up ? 185f : 1077f, t = 0f;
            while (t < 1f)
            {
                t += Time.unscaledDeltaTime / 0.35f;
                float h = Mathf.Lerp(from, to, Mathf.SmoothStep(0, 1, Mathf.Clamp01(t)));
                artRect.sizeDelta = new Vector2(1080, h);
                UIKit.Place(sheetRect, 0, h, 1080, 1920 - h);
                yield return null;
            }
            yield return ScrollEnd();
        }

        // ---------- select / choice screen ----------
        void BuildSelect()
        {
            selBg = UIKit.Box("Select", stage, SelectBg, false);
            var root = selBg;
            UIKit.Stretch(root.rectTransform);
            screens[Scr.Select] = root.gameObject;
            selWall = Picture(root.transform, "UI/wood_wall", -20, -20, 1120, 1960); selWall.uvRect = new Rect(0.02f, 0.02f, 0.96f, 0.96f);
            var hb = UIKit.Box("Hint", root.transform, new Color(1f, 0.98f, 0.94f, 0.75f)); UIKit.Place(hb.rectTransform, 70, 205, 940, 136); hb.raycastTarget = false;
            selTitle = UIKit.Label(hb.transform, "T", "", 44, UIKit.Ink, FontStyle.Normal, TextAnchor.MiddleCenter, true);
            UIKit.Stretch(selTitle.rectTransform); selTitle.rectTransform.offsetMin = new Vector2(20, 6); selTitle.rectTransform.offsetMax = new Vector2(-20, -6);
            selTag = UIKit.Label(root.transform, "Tag", "", 10, Color.clear); selTag.gameObject.SetActive(false);

            // the person the choice is about, just as they look in the scene
            var ch = UIKit.Node("Who", root.transform); UIKit.Place(ch, 90, 335, 900, 1300);   // they stand behind the cabinet, like at the counter
            var picNode = UIKit.Node("Picture", ch); UIKit.Stretch(picNode);
            var raw = picNode.gameObject.AddComponent<RawImage>(); raw.raycastTarget = false;
            selFit = picNode.gameObject.AddComponent<AspectRatioFitter>(); selFit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            selPic = raw;
            raw.texture = uncleChen; raw.uvRect = uncleChenCrop; raw.enabled = uncleChen != null;

            // the cabinet of the store's right wall, with a shelf board under each answer
            Picture(root.transform, "UI/wood_cabinet", -70, 760, 1220, 1190);
            var plate = UIKit.Box("Found", root.transform, UIKit.Hex("FFF1D6")); UIKit.Place(plate.rectTransform, 270, 846, 540, 68); plate.raycastTarget = false;
            var pe = plate.gameObject.AddComponent<Outline>(); pe.effectColor = UIKit.Hex("5E3A28"); pe.effectDistance = new Vector2(4, -4);
            selFound = UIKit.Label(plate.transform, "T", "", 38, UIKit.Hex("5E3A28"), FontStyle.Bold); UIKit.Stretch(selFound.rectTransform);
            for (int k = 0; k < 3; k++)
            {
                int idx = k;
                selSlot[k] = Picture(root.transform, "UI/wood_shelf", 10, 1200, 1060, 150);
                // a cream card, a number, dark text. The answer that tells more of the story is bigger and gold ("*" in the script)
                var b = UIKit.Btn(root.transform, "Choice" + k, " ", ChoiceCard, UIKit.Ink, 50);
                var ol = UIKit.Box("Outline", b.transform, UIKit.Hex("3B342C"));
                UIKit.Stretch(ol.rectTransform); ol.raycastTarget = false;
                var inner = UIKit.Box("Inner", b.transform, ChoiceCard); inner.raycastTarget = false;
                inner.rectTransform.anchorMin = Vector2.zero; inner.rectTransform.anchorMax = Vector2.one;
                inner.rectTransform.offsetMin = new Vector2(4, 4); inner.rectTransform.offsetMax = new Vector2(-4, -4);
                ol.transform.SetAsFirstSibling(); inner.transform.SetSiblingIndex(1);
                selInner[k] = inner;
                var num = UIKit.Box("Number", b.transform, UIKit.Hex("3B342C")); num.raycastTarget = false;
                num.rectTransform.anchorMin = num.rectTransform.anchorMax = new Vector2(0f, 0.5f); num.rectTransform.pivot = new Vector2(0f, 0.5f);
                num.rectTransform.anchoredPosition = new Vector2(28f, 0f); num.rectTransform.sizeDelta = new Vector2(84f, 84f);
                var nt = UIKit.Label(num.transform, "T", (k + 1).ToString(), 46, ChoiceCard, FontStyle.Bold); UIKit.Stretch(nt.rectTransform);
                selNum[k] = num;
                var lt = UIKit.LabelOf(b);
                lt.alignment = TextAnchor.MiddleLeft; lt.color = UIKit.Ink; lt.fontStyle = FontStyle.Bold;
                lt.rectTransform.offsetMin = new Vector2(136, 10); lt.rectTransform.offsetMax = new Vector2(-30, -10);
                lt.resizeTextForBestFit = true; lt.resizeTextMinSize = 32; lt.resizeTextMaxSize = 50;
                lt.transform.SetAsLastSibling();
                selLabel[k] = lt;
                // EASY / HARD on @select: a small tag in the corner, the same quiet colour for both
                var bdg = UIKit.Box("Badge", b.transform, UIKit.Hex("E9E1D3")); bdg.raycastTarget = false;
                var bt = UIKit.Label(bdg.transform, "T", k == 1 ? "HARD" : "EASY", 30, UIKit.Hex("6E6259"), FontStyle.Bold); UIKit.Stretch(bt.rectTransform);
                selBadge[k] = bt; selBadgeImg[k] = bdg;
                // the ribbon of the gold card
                var rib = UIKit.Box("More", b.transform, UIKit.Hex("8C3B1E")); rib.raycastTarget = false;
                UIKit.Place(rib.rectTransform, 136f, 16f, 340f, 52f);
                var ribT = UIKit.Label(rib.transform, "T", "MORE OF THE STORY", 28, Color.white, FontStyle.Bold); UIKit.Stretch(ribT.rectTransform);
                selMore[k] = rib; rib.gameObject.SetActive(false);
                // a path already found / one still to find
                var sn = UIKit.Box("Seen", b.transform, UIKit.Leaf); sn.raycastTarget = false;
                var snT = UIKit.Label(sn.transform, "T", "", 28, Color.white, FontStyle.Bold); UIKit.Stretch(snT.rectTransform); selSeen[k] = sn;
                b.onClick.AddListener(delegate { PickCard(idx); });
                selCard[k] = b.GetComponent<RectTransform>();
                b.gameObject.AddComponent<CanvasGroup>();
            }
        }

        // ---------- end screen ----------
        void BuildEnd()
        {
            var root = UIKit.Box("End", stage, UIKit.Sun, false);
            UIKit.Stretch(root.rectTransform);
            screens[Scr.End] = root.gameObject;
            var t = UIKit.Label(root.transform, "Title", "CHAPTER 1\nCOMPLETE", 92, UIKit.Ink);
            UIKit.Place(t.rectTransform, 0, 250, 1080, 240);
            var tag = UIKit.Box("Tag", root.transform, UIKit.Plum);
            UIKit.Place(tag.rectTransform, 300, 510, 480, 84);
            endTag = UIKit.Label(tag.transform, "T", "ENDING 1", 46, Color.white); UIKit.Stretch(endTag.rectTransform);
            // the person whose story just ended (set in DoEnd)
            var ch = UIKit.Node("Who", root.transform); UIKit.Place(ch, 190, 620, 700, 770);
            var pn = UIKit.Node("Picture", ch); UIKit.Stretch(pn);
            var raw = pn.gameObject.AddComponent<RawImage>(); raw.raycastTarget = false;
            endFit = pn.gameObject.AddComponent<AspectRatioFitter>(); endFit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            endPic = raw;
            raw.texture = uncleChen; raw.uvRect = uncleChenCrop; raw.enabled = uncleChen != null;
            endTx = UIKit.Label(root.transform, "Text", "", 42, UIKit.Ink, FontStyle.Bold, TextAnchor.MiddleCenter, true);
            UIKit.Place(endTx.rectTransform, 80, 1400, 920, 180);
            var a = UIKit.Btn(root.transform, "Again", "TRY THE OTHER CHOICE", UIKit.Plum, Color.white, 46);
            UIKit.Place(a.GetComponent<RectTransform>(), 80, 1610, 920, 120);
            endAgain = UIKit.LabelOf(a);
            a.onClick.AddListener(delegate { endPick = 1; });
            var r = UIKit.Btn(root.transform, "Restart", "START OVER", Color.white, UIKit.Ink, 46);
            UIKit.Place(r.GetComponent<RectTransform>(), 80, 1748, 920, 110);
            endRestart = UIKit.LabelOf(r);
            r.onClick.AddListener(delegate { endPick = 2; });
        }

        // ---------- cinematic screen ----------
        void BuildCine()
        {
            var root = UIKit.Box("Cine", stage, Color.black, false);
            UIKit.Stretch(root.rectTransform);
            screens[Scr.Cine] = root.gameObject;
            var tc = root.gameObject.AddComponent<TapCatcher>(); tc.onTap = delegate { skip = true; };
            var rn = UIKit.Node("Image", root.transform); UIKit.Stretch(rn);
            cineImg = rn.gameObject.AddComponent<RawImage>(); cineImg.raycastTarget = false;
            cineFit = rn.gameObject.AddComponent<AspectRatioFitter>();
            cineFit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            cinePlace = UIKit.Label(root.transform, "Placeholder", "", 44, new Color(1, 1, 1, 0.7f));
            UIKit.Place(cinePlace.rectTransform, 80, 700, 920, 400);
            cineCap = UIKit.Label(root.transform, "Caption", "", 48, Color.white, FontStyle.Italic, TextAnchor.MiddleCenter, true);
            UIKit.Place(cineCap.rectTransform, 80, 1500, 920, 260);
            var vgo = new GameObject("VideoPlayer");
            vgo.transform.SetParent(transform, false);
            vp = vgo.AddComponent<VideoPlayer>();
            vp.playOnAwake = false;
        }

        // ---------- the store (hub) screen ----------
        void BuildHub()
        {
            var root = UIKit.Box("Store", stage, Color.black, false);
            UIKit.Stretch(root.rectTransform);
            screens[Scr.Hub] = root.gameObject;
            var vn = UIKit.Node("View", root.transform); UIKit.Stretch(vn);
            hubImg = vn.gameObject.AddComponent<RawImage>();
            var input = vn.gameObject.AddComponent<HubInput>();
            input.onTap = OnHubTap;
            input.onDrag = delegate (float dx) { if (hub != null && !Paused) hub.Drag(dx); };
            input.onRelease = delegate (float flick) { if (hub != null) hub.Release(flick); };
            hubOver = UIKit.Node("Overhead", root.transform); UIKit.Stretch(hubOver);

            hubLeft = HubArrow(root.transform, "ToLeft", "<", 20, out hubLeftTx);
            hubLeft.onClick.AddListener(delegate { if (hub != null) hub.GoTo(hub.CurrentView + 1); });
            hubRight = HubArrow(root.transform, "ToRight", ">", 1080 - 20 - 180, out hubRightTx);
            hubRight.onClick.AddListener(delegate { if (hub != null) hub.GoTo(hub.CurrentView - 1); });

            // one plain sentence that says what to do (large, high contrast, for older players)
            var help = UIKit.Box("Help", root.transform, new Color(1f, 0.97f, 0.9f, 0.7f));
            UIKit.Place(help.rectTransform, 60, 222, 960, 130); help.raycastTarget = false;
            var how = UIKit.Btn(root.transform, "How", "HOW TO PLAY", UIKit.Hex("FFD84A"), UIKit.Ink, 44); UIKit.Place(how.GetComponent<RectTransform>(), 60, 1735, 465, 130);
            how.onClick.AddListener(delegate { helpPressed = true; });
            var pho = UIKit.Btn(root.transform, "Photos", "MY PHOTOS", Color.white, UIKit.Ink, 44); UIKit.Place(pho.GetComponent<RectTransform>(), 555, 1735, 465, 130);
            pho.onClick.AddListener(delegate { albumPressed = true; });
            var ht = UIKit.Label(help.transform, "T", "Tap a <b>customer</b> to hear their story.\nSlide left or right to look around.", 38, UIKit.Ink, FontStyle.Normal, TextAnchor.MiddleCenter, true);
            UIKit.Stretch(ht.rectTransform);
        }

        Button HubArrow(Transform parent, string name, string glyph, float x, out Text caption)
        {
            // a dark triangle, as in the design; the tap area is bigger than the triangle
            var b = UIKit.Btn(parent, name, "", new Color(0f, 0f, 0f, 0f), UIKit.Ink, 10);
            UIKit.Place(b.GetComponent<RectTransform>(), x < 540 ? 0 : 1080 - 170, 740, 170, 440);
            var tri = UIKit.Node("Arrow", b.transform); tri.anchorMin = tri.anchorMax = tri.pivot = new Vector2(0.5f, 0.5f);
            tri.sizeDelta = new Vector2(82f, 300f); tri.localScale = new Vector3(glyph == "<" ? -1f : 1f, 1f, 1f); // the triangle points right
            // the hand-drawn arrow (Resources/UI/arrow_left, arrow_right), else a dark triangle
            var drawn = Resources.Load<Texture2D>(glyph == "<" ? "UI/arrow_left" : "UI/arrow_right");
            if (drawn != null)
            {
                tri.localScale = Vector3.one; tri.sizeDelta = new Vector2(120f, 120f * drawn.height / drawn.width); tri.anchoredPosition = new Vector2(0f, 40f);
                var di = tri.gameObject.AddComponent<RawImage>(); di.texture = drawn; di.raycastTarget = false; Glow(di);
                // under it: where it goes, in the drawn word when there is one ("Shelves", "Counter"), else in letters
                var wn = UIKit.Node("Word", b.transform); wn.anchorMin = wn.anchorMax = wn.pivot = new Vector2(0.5f, 0.5f);
                wn.sizeDelta = new Vector2(160f, 60f); wn.anchoredPosition = new Vector2(0f, -50f);
                var wi = wn.gameObject.AddComponent<RawImage>(); wi.raycastTarget = false; Glow(wi);
                wi.enabled = false;
            }
            else { var ti = tri.gameObject.AddComponent<Image>(); ti.sprite = UIKit.Tri(); ti.color = UIKit.Hex("3B342C"); ti.raycastTarget = false; }
            caption = UIKit.Label(b.transform, "Caption", "", 34, UIKit.Ink, FontStyle.Bold); caption.gameObject.SetActive(false);
            UIKit.Place(caption.rectTransform, 0, 270, 170, 60); Glow(caption);
            return b;
        }

        /// <summary>Under a store arrow: the drawn word for the view it goes to (Shelves, Counter), or its name in letters.</summary>
        static void HubArrowWord(Button arrow, Text caption, string view)
        {
            var w = arrow.transform.Find("Word");
            if (w == null) { caption.text = view; return; }
            var wi = w.GetComponent<RawImage>();
            // only two words are hand-drawn: every view of the counter (candy side, jars side) says "Counter", every wall of
            // stock (left wall, back shelf, cabinet) says "Shelves"; the doorway has just the arrow. No typed captions:
            // they didn't match the drawn letters.
            string v = view.ToLowerInvariant();
            string key = v.Contains("counter") || v.Contains("candy") || v.Contains("jar") ? "word_counter"
                       : v.Contains("shel") || v.Contains("cabinet") || v.Contains("back") ? "word_shelves" : "";
            var t = key.Length > 0 ? Resources.Load<Texture2D>("UI/" + key) : null;
            if (t != null && wi.texture != t) { wi.texture = t; var rt = wi.rectTransform; rt.sizeDelta = new Vector2(160f, 160f * t.height / t.width); }
            wi.enabled = t != null;
            caption.text = view;
            caption.gameObject.SetActive(false);
        }

        /// <summary>Small labels over the things you can tap in the store ("Candy", "Notebook", "Restock").</summary>
        void BuildHubHints()
        {
            foreach (var h in hubHints) if (h.root != null) Destroy(h.root.gameObject);
            hubHints.Clear();
            foreach (var c in hub.GetComponentsInChildren<HubClickable>(true))
            {
                if (string.IsNullOrEmpty(c.hint)) continue;
                var n = UIKit.Node("Hint " + c.hint, hubOver);
                n.anchorMin = n.anchorMax = new Vector2(0f, 1f); n.pivot = new Vector2(0.5f, 0f); n.sizeDelta = new Vector2(10, 10);
                var chip = UIKit.Box("Chip", n, new Color(1f, 0.98f, 0.93f, 0.72f)); chip.raycastTarget = false;
                At(chip.rectTransform, 0, 0, 220, 76);
                var t = UIKit.Label(chip.transform, "T", c.hint, 36, UIKit.Ink); UIKit.Stretch(t.rectTransform);
                t.resizeTextForBestFit = true; t.resizeTextMinSize = 24; t.resizeTextMaxSize = 36;
                hubHints.Add(new HubHint { thing = c, root = n });
            }
        }

        /// <summary>Placement relative to a head tag: x from its centre, y up from its base.</summary>
        static RectTransform At(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        void BuildHubTags()
        {
            foreach (var t in hubTags) if (t.root != null) Destroy(t.root.gameObject);
            hubTags.Clear();
            foreach (var who in hub.characters)
            {
                var tag = new HubTag { who = who };
                var n = UIKit.Node("Tag " + who.displayName, hubOver);
                n.anchorMin = n.anchorMax = new Vector2(0f, 1f); n.pivot = new Vector2(0.5f, 0f); n.sizeDelta = new Vector2(10, 10);
                tag.root = n;

                // subtitles: the idle line this person is saying, above the bubble
                var sb = UIKit.Box("Subtitle", n, new Color(1f, 0.98f, 0.93f, 0.96f));
                if (exhibition) At(sb.rectTransform, 0, 220, 340, 210); // the story's short phrase, narrow so three fit side by side
                else At(sb.rectTransform, 0, 230, 760, 160);
                sb.raycastTarget = false;
                tag.subBox = sb.gameObject;
                tag.sub = UIKit.Label(sb.transform, "T", "", 44, UIKit.Ink, FontStyle.Normal, TextAnchor.MiddleCenter, true);
                tag.sub.rectTransform.anchorMin = Vector2.zero; tag.sub.rectTransform.anchorMax = Vector2.one;
                tag.sub.rectTransform.offsetMin = new Vector2(22, 10); tag.sub.rectTransform.offsetMax = new Vector2(-22, -10);
                Dialogue(tag.sub);
                tag.sub.resizeTextForBestFit = true; tag.sub.resizeTextMinSize = exhibition ? 24 : 30; tag.sub.resizeTextMaxSize = exhibition ? 38 : 44;
                tag.subBox.SetActive(false);

                // the "..." speech bubble you tap to start this person's story (UI/bubble)
                var bn = UIKit.Node("Bubble", n); At(bn, 60, 10, 210, 189);
                var bimg = bn.gameObject.AddComponent<RawImage>(); bimg.texture = Resources.Load<Texture2D>("UI/bubble");
                var b = bn.gameObject.AddComponent<Button>(); b.targetGraphic = bimg; b.transition = Selectable.Transition.None;
                var hidden = UIKit.Label(bn, "Label", "", 10, Color.clear); hidden.gameObject.SetActive(false);
                tag.bubble = b; tag.bubbleTx = hidden;
                var w = who;
                b.onClick.AddListener(delegate { PickCharacter(w); });
                var nameChip = UIKit.Box("NameChip", n, new Color(0.22f, 0.17f, 0.22f, 0.88f)); nameChip.raycastTarget = false;
                At(nameChip.rectTransform, 0, 150, 300, 64);
                tag.nameTx = UIKit.Label(nameChip.transform, "Name", who.displayName, 36, Color.white, FontStyle.Bold);
                UIKit.Stretch(tag.nameTx.rectTransform);
                hubTags.Add(tag);
            }
        }

        /// <summary>The word in a customer's bubble: plain "TALK" unless the scene gives them their own word.</summary>
        static string BubbleWord(HubCharacter who)
        {
            return string.IsNullOrEmpty(who.bubbleText) || who.bubbleText == "..." ? "TALK" : who.bubbleText;
        }

        /// <summary>A customer's stories, in order: "chen", then "chen2", "chen3"... (or a list: "chen, chen2").</summary>
        List<string> Chapters(HubCharacter who)
        {
            var chapters = new List<string>();
            foreach (var l in who.storyLabel.Split(',')) if (l.Trim().Length > 0) chapters.Add(l.Trim());
            if (chapters.Count == 1)
                for (int n = 2; script.labels.ContainsKey(chapters[0] + n); n++) chapters.Add(chapters[0] + n);
            return chapters;
        }

        // episodes: where each customer's story goes on after a cliffhanger (@tbc), by their name
        readonly Dictionary<string, string> resumeAt = new Dictionary<string, string>();
        string currentCustomer = "";
        string pickedWho = "", pickedResume = ""; int pickedStep;

        /// <summary>The label this customer plays when tapped now: where their last episode stopped, else their next chapter.</summary>
        string NextLabel(HubCharacter who, out int step, out bool resumed)
        {
            var chapters = Chapters(who);
            chapterStep.TryGetValue(who.displayName, out step);
            string r;
            resumed = resumeAt.TryGetValue(who.displayName, out r) && script.labels.ContainsKey(r);
            if (resumed) return r;
            return chapters.Count > 0 ? chapters[Mathf.Min(step, chapters.Count - 1)] : "";
        }

        void PickCharacter(HubCharacter who)
        {
            if (Paused || hubPick != null || !who.CanTalk || !who.Waiting) return;
            int step; bool resumed;
            string label = NextLabel(who, out step, out resumed);
            if (!script.labels.ContainsKey(label)) { Toast("No @label " + label + " in the script for " + who.displayName + "."); return; }
            int count = Chapters(who).Count;
            pickedWho = who.displayName; pickedStep = step; pickedResume = resumed ? label : "";   // for EXIT in the middle of it
            if (resumed)
            {
                resumeAt.Remove(who.displayName);          // the next episode of the chapter already started
            }
            else
                chapterStep[who.displayName] = count > 0 ? (step + 1) % count : 0;   // after the last chapter: back to the first
            who.done = false;                              // they always come back to the store, to play again
            currentCustomer = who.displayName;
            lastChoiceAt = -1;
            hub.picked = who;
            hubPick = label;
        }

        static readonly string[] HappyLines =
        {
            "Oh, a candy! That made me happier.",
            "For me? How sweet. That made me happier!",
            "Thank you, dear. That made my day a little happier.",
        };

        /// <summary>The candy basket: a random candy (Assets/Resources/Candy) for a waiting customer, who is happier for it.</summary>
        void GiveCandy()
        {
            var all = Resources.LoadAll<Texture2D>("Candy");
            Tone(1046f, 1568f, 0.35f, 0.07f); Motion.Buzz(60);
            if (candyCard == null)
            {
                var veil = UIKit.Node("Candy", stage); UIKit.Stretch(veil);
                candyCard = veil.gameObject;
                var card = UIKit.Box("Card", veil, new Color(1f, 0.98f, 0.93f, 0.96f));
                UIKit.Place(card.rectTransform, 240, 560, 600, 560); card.raycastTarget = false;
                var pic = UIKit.Node("Pic", card.transform); UIKit.Place(pic, 100, 40, 400, 360);
                candyPic = pic.gameObject.AddComponent<RawImage>(); candyPic.raycastTarget = false;
                var fit = pic.gameObject.AddComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                candyName = UIKit.Label(card.transform, "Name", "", 44, UIKit.Ink, FontStyle.Bold, TextAnchor.MiddleCenter, true);
                UIKit.Place(candyName.rectTransform, 20, 420, 560, 120);
            }
            var tex = all.Length > 0 ? all[Random.Range(0, all.Length)] : null;
            candyPic.texture = tex; candyPic.enabled = tex != null;
            if (tex != null) candyPic.GetComponent<AspectRatioFitter>().aspectRatio = tex.width / (float)tex.height;
            // the nearest waiting customer on screen takes it
            int who = -1;
            for (int i = 0; i < hubTags.Count; i++)
                if (hubTags[i].who != null && hubTags[i].who.Waiting && hubTags[i].root.gameObject.activeSelf) { who = i; break; }
            string name = tex != null ? tex.name.Replace('_', ' ') : "a candy";
            candyName.text = who >= 0 ? "You give " + hubTags[who].who.displayName + "\n" + name + "!" : "You take " + name + ".";
            if (who >= 0)
            {
                talker = who; talkT = 0f; talkLen = 3.4f;
                talkText = HappyLines[Random.Range(0, HappyLines.Length)];
            }
            else if (current != Scr.Hub && !string.IsNullOrEmpty(storyFocus))
            {
                string who2 = Speakers.Name(storyFocus == "chen" ? "C" : storyFocus == "austin" ? "A" : storyFocus == "cathy" ? "L" : storyFocus == "snow" ? "N" : "");
                candyName.text = "You give " + who2 + "\n" + name + "!";
                Toast(who2 + ": " + HappyLines[Random.Range(0, HappyLines.Length)], 3f);
            }
            else Toast("No one is waiting. The candy makes YOU a little happier.");
            if (candyCo != null) StopCoroutine(candyCo);
            candyCo = StartCoroutine(CandyPop());
        }

        IEnumerator CandyPop()
        {
            candyCard.SetActive(true); candyCard.transform.SetAsLastSibling();
            for (float t = 0f; t < 2.4f; t += Time.unscaledDeltaTime)
            {
                float s = t < 0.25f ? Mathf.SmoothStep(0.6f, 1f, t / 0.25f) : 1f;
                candyCard.transform.localScale = Vector3.one * s;
                yield return null;
            }
            candyCard.SetActive(false);
        }

        /// <summary>The waiting customer whose body is under this point of the store picture (0..1), or null.</summary>
        HubCharacter PersonAt(Vector2 uv)
        {
            HubCharacter best = null; float bestD = 1f;
            foreach (var c in hub.characters)
            {
                if (c == null || !c.Waiting || !c.CanTalk) continue;
                Vector3 head = hub.cam.WorldToViewportPoint(c.HeadPoint + Vector3.up * 0.06f), feet = hub.cam.WorldToViewportPoint(c.HeadPoint - Vector3.up * c.headHeight);
                Vector3 side = hub.cam.WorldToViewportPoint(c.HeadPoint + c.transform.right * 0.42f);
                if (head.z <= 0f || uv.y > head.y || uv.y < feet.y) continue;
                float d = Mathf.Abs(uv.x - head.x) / Mathf.Max(0.01f, Mathf.Abs(side.x - head.x));
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }

        void OnHubTap(Vector2 uv)
        {
            if (hub == null || Paused || hubPick != null) return;
            Vector3 at; var first = hub.Pick(uv, out at);
            var person = PersonAt(uv);
            if (person != null) { Motion.Buzz(40); PickCharacter(person); return; }
            if (hub.Moving) return;
            Vector3 hit;
            var c = hub.Pick(uv, out hit);
            if (c == null) return;
            if (exhibition && c.ActionAt(hit) != HubClickable.Action.Story && c.ActionAt(hit) != HubClickable.Action.Keepsake) return; // the exhibit: the customers' stories and the keepsakes
            switch (c.ActionAt(hit))
            {
                case HubClickable.Action.Candy: GiveCandy(); break;
                case HubClickable.Action.Book: OpenNotes(); break;
                case HubClickable.Action.Shelves: OpenShelves(); break;
                case HubClickable.Action.Keepsake: TapKeepsake(c.storyLabel); break;
                case HubClickable.Action.Story:
                    if (script.labels.ContainsKey(c.storyLabel)) hubPick = c.storyLabel;
                    else Toast("No @label " + c.storyLabel + " in the script.");
                    break;
            }
        }

        /// <summary>"@hub": show the store and wait until the player taps a customer's bubble; then play that story.</summary>
        bool storeOpened;
        IEnumerator DoHub(string key)
        {
            hubReturn = beatIndex;
            string sceneName = StoreHub.ScenePrefix + key;
            if (fade.color.a < 0.99f) yield return Fade(1f, 0.4f);
            bool opening = !storeOpened; storeOpened = true;   // between the opening and the store: Snow sleeps, and wakes when it is open
            if (opening) { ShowLoading(true); yield return null; }
            if (hub == null || hub.gameObject.scene.name != sceneName)
            {
                if (!Application.CanStreamedLevelBeLoaded(sceneName))
                {
                    Toast("Store scene " + sceneName + " is missing: Story in Stock > Store > Build Store (placeholders)", 4f);
                    yield return Fade(0f, 0.4f);
                    yield break;
                }
                if (hubLoad == null || hubLoadName != sceneName) { hubLoad = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive); hubLoadName = sceneName; }
                Application.backgroundLoadingPriority = ThreadPriority.High;   // someone is waiting now
                if (!hubLoad.isDone && !opening) ShowLoading(true);
                while (!hubLoad.isDone) yield return null;
                hubLoad = null;
                if (!opening) ShowLoading(false);
                hub = StoreHub.Find(SceneManager.GetSceneByName(sceneName));
                if (hub == null) { Debug.LogError("[StoryInStock] " + sceneName + " has no StoreHub."); yield return Fade(0f, 0.4f); yield break; }
                if (hubRT == null) hubRT = new RenderTexture(hub.width, hub.height, 24);
                BuildHubTags();
                BuildHubHints();
                BuildKeepsakeShelf();
                BuildHubSnow();
            }
            RefreshKeepsakes();
            SceneManager.SetActiveScene(hub.gameObject.scene); // the store's own ambient light
            hub.Show(hubRT);
            if (exhibition) hub.StoriesOnly();
            var homeSong = Resources.Load<AudioClip>("Audio/" + homeMusic); if (homeSong != null) tunes.Play(homeSong, homeMusicVolume, true); // Uncle Chen, playing outside
            var homeAir = Resources.Load<AudioClip>("Audio/" + homeAmbience); if (homeAir != null) tunes.Ambience(homeAir, homeAmbienceVolume);
            hubImg.texture = hubRT;
            Show(Scr.Hub);
            hubPick = null; talker = -1; talkT = 0f; albumPressed = helpPressed = false; snowNaps = 0; SnowPose(false);
            UpdateHub();
            if (opening)
            {
                yield return new WaitForSecondsRealtime(1.2f); ShowLoading(false);
                var black = fade.color; black.a = 0f; fade.color = black;   // the cat screen itself opens onto the store
                while (loadingOn) { UpdateHub(); yield return null; }
            }
            else yield return Fade(0f, 0.4f);
            if (lessonOpensByItself && exhibition && !lessonSeen && introPlayed && !testing) { yield return DoLesson(); hubImg.texture = hubRT; Show(Scr.Hub); }
            if (newKeepsake.Length > 0) StartCoroutine(ShowNewKeepsake());
            while (hubPick == null)
            {
                if (albumPressed || helpPressed)
                {
                    bool lesson = helpPressed; albumPressed = helpPressed = false;
                    yield return lesson ? DoLesson() : DoAlbum();
                    hubImg.texture = hubRT; Show(Scr.Hub);
                    continue;
                }
                if (keepOpen.Length > 0)
                {
                    // a keepsake on the cabinet was tapped: its card, then back to the store
                    string w = keepOpen; keepOpen = "";
                    yield return OpenKeepsake(w);
                    hubImg.texture = hubRT; Show(Scr.Hub);
                    continue;
                }
                if (!Paused) UpdateHub();
                yield return null;
            }
            foreach (var t in hubTags) t.subBox.SetActive(false);
            voice.Stop(); tunes.StopMusic(); tunes.StopAmbience();
            yield return Fade(1f, 0.4f);
            hub.Hide();
            SceneManager.SetActiveScene(gameObject.scene);
            Goto(hubPick);
        }

        void UpdateHub()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null)
            {
                if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) hub.GoTo(hub.CurrentView + 1);
                if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) hub.GoTo(hub.CurrentView - 1);
            }
            UpdateHubSnow();
            hubLeft.gameObject.SetActive(hub.CanGoLeft);
            hubRight.gameObject.SetActive(hub.CanGoRight);
            HubArrowWord(hubLeft, hubLeftTx, hub.ViewName(1));
            HubArrowWord(hubRight, hubRightTx, hub.ViewName(-1));
            float pulse = 1f + Mathf.Sin(Time.unscaledTime * 3f) * 0.04f;
            foreach (var h in hubHints)
            {
                if (exhibition) { h.root.gameObject.SetActive(false); continue; }
                var q = h.thing.transform.Find("Quad");
                Vector3 vp = hub.cam.WorldToViewportPoint((q != null ? q.position : h.thing.transform.position) + Vector3.up * h.thing.hintHeight);
                bool on = vp.z > 0f && vp.x > 0.05f && vp.x < 0.95f && vp.y > 0.08f && vp.y < 0.85f && !hub.Moving;
                h.root.gameObject.SetActive(on);
                if (on) h.root.anchoredPosition = new Vector2(Mathf.Clamp(vp.x * 1080f, 130f, 950f), -(1f - vp.y) * 1920f);
            }

            // bubbles and subtitles follow each person's head on screen
            for (int i = 0; i < hubTags.Count; i++)
            {
                var t = hubTags[i];
                bool there = t.who != null && t.who.Waiting; // only someone standing at their spot has a bubble
                Vector3 vp = there ? hub.cam.WorldToViewportPoint(t.who.HeadPoint) : Vector3.back;
                bool on = vp.z > 0f && vp.x > -0.2f && vp.x < 1.2f;
                t.root.gameObject.SetActive(on);
                if (!on) continue;
                float x = vp.x * 1080f;
                // keep the bubble below the top buttons even when the person's head is near the top of the screen
                t.root.anchoredPosition = new Vector2(x, Mathf.Min(-(1f - vp.y) * 1920f, -600f));
                // keep the subtitle box on screen even when the person stands near the edge
                if (exhibition)
                {
                    // no phrase box over their head: just the episode they'd play next, on their name tag
                    t.subBox.SetActive(false);
                    int ep = t.who.CanTalk ? HubEpisode(t.who) : 0;
                    string label = ep > 0 ? t.who.displayName + "  ·  EP " + ep : t.who.displayName;
                    if (t.nameTx.text != label)
                    {
                        t.nameTx.text = label;
                        var chip = (RectTransform)t.nameTx.transform.parent;
                        chip.sizeDelta = new Vector2(Mathf.Max(300f, t.nameTx.preferredWidth + 60f), chip.sizeDelta.y);
                    }
                }
                else ((RectTransform)t.subBox.transform).anchoredPosition = new Vector2(Mathf.Clamp(x, 400f, 680f) - x, 230f);
                bool can = t.who.CanTalk;
                t.bubble.interactable = can;
                t.bubble.targetGraphic.color = can ? Color.white : new Color(1f, 1f, 1f, 0.35f);
                t.bubbleTx.text = can ? BubbleWord(t.who) : "OK";
                t.bubble.transform.localScale = can ? Vector3.one * pulse : Vector3.one;
            }

            if (exhibition) return;   // the exhibit shows each story's phrase instead of idle chatter
            // idle chatter: one person speaks at a time, the words appear in step with the line's audio   // the exhibit shows each story's phrase instead
            talkT += Time.unscaledDeltaTime;
            if (talker >= 0 && talker < hubTags.Count)
            {
                var t = hubTags[talker];
                float p = Mathf.Clamp01(talkT / Mathf.Max(0.2f, talkLen * 0.7f));
                t.sub.text = talkText.Substring(0, Mathf.CeilToInt(talkText.Length * p));
                t.subBox.SetActive(t.root.gameObject.activeSelf);
                if (talkT >= talkLen) { t.subBox.SetActive(false); talker = -1; talkT = 0f; }
            }
            else if (talkT > 1.2f && hubTags.Count > 0)
            {
                for (int k = 0; k < hubTags.Count; k++)
                {
                    int idx = (talkNext + k) % hubTags.Count;
                    var who = hubTags[idx].who;
                    if (who == null || who.idleLines.Count == 0 || !hubTags[idx].root.gameObject.activeSelf) continue;
                    var line = who.idleLines[Random.Range(0, who.idleLines.Count)];
                    talker = idx; talkNext = idx + 1; talkT = 0f;
                    talkText = line.text ?? "";
                    talkLen = line.clip != null ? line.clip.length + 0.4f : Mathf.Max(1f, line.seconds);
                    if (line.clip != null && voiceOver) { voice.clip = line.clip; voice.Play(); }
                    break;
                }
            }
        }

        // ---------- pause menu ----------
        void BuildPause()
        {
            var root = UIKit.Box("Pause", stage, new Color(0f, 0f, 0f, 0.01f), false);
            UIKit.Stretch(root.rectTransform);
            pauseRoot = root.gameObject;
            var sn = UIKit.Node("Blur", root.transform); UIKit.Stretch(sn);
            pauseShot = sn.gameObject.AddComponent<RawImage>(); pauseShot.raycastTarget = false;
            var veil = UIKit.Box("Veil", root.transform, new Color(0.79f, 0.73f, 0.64f, 0.35f), false); UIKit.Stretch(veil.rectTransform); veil.raycastTarget = false;
            var t = UIKit.Label(root.transform, "Title", "PAUSE", 130, UIKit.Hex("EDE6DC"));
            UIKit.Place(t.rectTransform, 0, 310, 1080, 160);
            var sh = t.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0.3f, 0.2f, 0.15f, 0.35f); sh.effectDistance = new Vector2(4, -4);
            var panel = UIKit.Box("Panel", root.transform, Brown, false); UIKit.Place(panel.rectTransform, 124, 505, 832, 1057); panel.raycastTarget = false;
            PauseButton(root.transform, "PLAY", "icon_play", Color.white, 554, Resume);
            PauseButton(root.transform, "CANDY", "icon_candy", UIKit.Hex("B8744C"), 805, delegate { Resume(); GiveCandy(); });
            PauseButton(root.transform, "EXIT", "icon_exit", UIKit.Hex("DCA07A"), 1056, ExitGame);
            PauseButton(root.transform, "SKIP", "icon_play", UIKit.Hex("E9B64A"), 805, PauseMiddle);   // the exhibition: SKIP CHAPTER (in a story) / MY PHOTOS (in the store)
            root.transform.Find("SKIP").gameObject.SetActive(false);
            PauseButton(root.transform, "QUIT", "icon_exit", UIKit.Hex("E23A4C"), 1307, QuitGame);
            QuitWord(false);
        }

        float quitAsked = -99f;
        void QuitWord(bool sure)
        {
            var q = pauseRoot.transform.Find("QUIT/Label"); if (q != null) q.GetComponent<Text>().text = sure ? "TAP AGAIN\nTO CLOSE" : "EXIT\nGAME";
            if (!sure) quitAsked = -99f;
        }

        /// <summary>EXIT GAME: closes the game. Asks once ("tap again"), so a slip of the finger doesn't end somebody's story.</summary>
        void QuitGame()
        {
            if (Time.unscaledTime - quitAsked > 5f) { quitAsked = Time.unscaledTime; QuitWord(true); Motion.Buzz(40); return; }
            voice.Stop(); tunes.StopMusic(); tunes.StopAmbience();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void PauseButton(Transform parent, string word, string icon, Color col, float y, UnityEngine.Events.UnityAction act)
        {
            var b = UIKit.Btn(parent, word, "", col, UIKit.Ink, 10);
            UIKit.Place(b.GetComponent<RectTransform>(), 168, y, 745, 209);
            b.GetComponent<Image>().sprite = null;
            var ic = Icon(b.transform, icon, 0); UIKit.Place((RectTransform)ic.transform.parent, 70, 40, 150, 130);
            var l = UIKit.Label(b.transform, "Label", word, 104, Color.black, FontStyle.Bold);
            UIKit.Place(l.rectTransform, 230, 0, 500, 209);
            l.resizeTextForBestFit = true; l.resizeTextMinSize = 40; l.resizeTextMaxSize = 104;
            b.onClick.AddListener(act);
        }

        /// <summary>EXIT: back to the store from a story; from the store, close the game.</summary>
        void ExitGame()
        {
            Resume();
            if (exhibition && script.labels.ContainsKey("exhibit")) { ExitExhibit(); return; }
            if (current != Scr.Hub && script.labels.ContainsKey("store")) { JumpTo("store"); return; }
#if UNITY_EDITOR
            Toast("EXIT closes the game on a phone.");
#else
            Application.Quit();
#endif
        }

        /// <summary>The game as it is now, softly blurred, behind the pause menu.</summary>
        IEnumerator PauseSnapshot()
        {
            yield return new WaitForEndOfFrame();
            var shot = ScreenCapture.CaptureScreenshotAsTexture();
            int w = Mathf.Max(8, shot.width / 10), h = Mathf.Max(8, shot.height / 10);
            var a = RenderTexture.GetTemporary(w * 2, h * 2); var b = RenderTexture.GetTemporary(w, h);
            if (pauseBlur == null || pauseBlur.width != w * 2) { if (pauseBlur != null) pauseBlur.Release(); pauseBlur = new RenderTexture(w * 2, h * 2, 0); }
            Graphics.Blit(shot, a); Graphics.Blit(a, b); Graphics.Blit(b, pauseBlur); // down, further down, back up: a soft blur
            RenderTexture.ReleaseTemporary(a); RenderTexture.ReleaseTemporary(b);
            Destroy(shot);
            // only the part of the screen that is the game (the phone may be wider than the picture)
            var c = new Vector3[4]; stage.GetWorldCorners(c);
            pauseShot.texture = pauseBlur;
            pauseShot.uvRect = new Rect(c[0].x / Screen.width, c[0].y / Screen.height, (c[2].x - c[0].x) / Screen.width, (c[2].y - c[0].y) / Screen.height);
            QuitWord(false); pauseRoot.SetActive(true); pauseRoot.transform.SetAsLastSibling();
            toastBg.transform.SetAsLastSibling();
        }

        Button MakeTile(Transform parent, float x, string label)
        {
            var b = UIKit.Btn(parent, "Tile" + label, "", Color.white, Color.white, 10);
            UIKit.Place(b.GetComponent<RectTransform>(), x, 892, 303, 303);
            var l = UIKit.Label(parent, "Cap" + label, label, 38, Color.white);
            UIKit.Place(l.rectTransform, x, 1210, 303, 56);
            return b;
        }

        // ---------- hud ----------
        void BuildHud()
        {
            var h = UIKit.Node("Hud", stage); UIKit.Stretch(h); hud = h.gameObject;
            var a = UIKit.Btn(h, "TextSize", "A+", UIKit.HudGlass, UIKit.Ink, 62);
            UIKit.Place(a.GetComponent<RectTransform>(), 29, 51, 140, 140);
            aTxt = UIKit.LabelOf(a);
            Destroy(aTxt.GetComponent<ScaledText>()); // the button itself keeps its size
            aTxt.resizeTextForBestFit = true; aTxt.resizeTextMinSize = 30; aTxt.resizeTextMaxSize = 62; // "A+++" fits on one line
            // the hand-drawn letters (Resources/UI/hud_a, hud_plus): "A" and one "+" for each text size
            aArt = UIKit.Node("Art", a.transform); UIKit.Stretch(aArt); aArt.offsetMin = new Vector2(14, 34); aArt.offsetMax = new Vector2(-14, -34);
            aTxt.enabled = Resources.Load<Texture2D>("UI/hud_a") == null;
            TextArt();
            a.onClick.AddListener(delegate
            {
                textLvl = (textLvl + 1) % 3;
                UIKit.TextScale = textLvl == 0 ? 1f : textLvl == 1 ? 1.25f : 1.5f;
                aTxt.text = textLvl == 0 ? "A+" : textLvl == 1 ? "A++" : "A+++";
                TextArt();
                UIKit.ApplyScale(stage.root); // every text on screen: story, store, mini games, menus
                StartCoroutine(ScrollEnd());
            });
            voBtn = UIKit.Btn(h, "Voice", "", UIKit.HudGlass, UIKit.Ink, 10);
            UIKit.Place(voBtn.GetComponent<RectTransform>(), 179, 51, 140, 140);
            voIcon = Icon(voBtn.transform, HudArt("hud_vo", "icon_sound_on"), 30);
            voBtn.onClick.AddListener(delegate { voiceOver = !voiceOver; if (!voiceOver) { voice.Stop(); guide.Stop(); } RefreshVoice(); Toast(voiceOver ? "Voice on" : "Voice off", 1.2f); });
            var sp = UIKit.Btn(h, "Speed", "", UIKit.HudGlass, UIKit.Ink, 10);
            UIKit.Place(sp.GetComponent<RectTransform>(), 329, 51, 140, 140);
            bool speedDrawn = Resources.Load<Texture2D>("UI/hud_1x") != null;
            if (speedDrawn) speedArt = Icon(sp.transform, "hud_1x", 30);   // the hand-drawn "1x" / "2x"
            else Icon(sp.transform, "icon_speed", 34).rectTransform.parent.GetComponent<RectTransform>().offsetMax = new Vector2(-34, -22);
            speedTxt = UIKit.Label(sp.transform, "Badge", "1x", 34, UIKit.Ink, FontStyle.Bold, TextAnchor.LowerCenter);
            UIKit.Place(speedTxt.rectTransform, 0, 88, 140, 48);
            Destroy(speedTxt.GetComponent<ScaledText>());
            speedTxt.enabled = !speedDrawn;
            sp.onClick.AddListener(delegate { ToggleSpeed(false); });

            var cb = UIKit.Btn(stage, "Corner", "", UIKit.HudGlass, Color.white, 10);
            UIKit.Place(cb.GetComponent<RectTransform>(), 879, 51, 159, 159);
            cornerGo = cb.gameObject; cornerImg = cb.GetComponent<Image>();
            cPause = Icon(cb.transform, HudArt("hud_pause", "icon_pause"), 40).transform.parent.gameObject;
            cPlay = Icon(cb.transform, "icon_play", 40).transform.parent.gameObject;
            cBack = Icon(cb.transform, "icon_exit", 38).transform.parent.gameObject;
            cb.onClick.AddListener(OnCorner);
            // with almost no background behind them, the black icons get a soft light edge so they still read on dark scenes
            foreach (var root in new Transform[] { h, cb.transform })
            {
                foreach (var g in root.GetComponentsInChildren<RawImage>(true)) Glow(g);
                foreach (var g in root.GetComponentsInChildren<Text>(true)) Glow(g);
            }
        }

        static void Glow(Graphic g)
        {
            if (g.GetComponent<Outline>() != null) return;
            var o = g.gameObject.AddComponent<Outline>(); o.effectColor = new Color(1f, 1f, 1f, 0.45f); o.effectDistance = new Vector2(2.5f, -2.5f);
        }

        /// <summary>An icon from Resources/UI, kept in proportion inside its parent.</summary>
        RawImage Icon(Transform parent, string name, float pad)
        {
            var n = UIKit.Node("Icon", parent); UIKit.Stretch(n); n.offsetMin = new Vector2(pad, pad); n.offsetMax = new Vector2(-pad, -pad);
            var inner = UIKit.Node("Picture", n); UIKit.Stretch(inner);
            var ri = inner.gameObject.AddComponent<RawImage>(); ri.raycastTarget = false;
            var tex = Resources.Load<Texture2D>("UI/" + name);
            ri.texture = tex;
            if (tex != null) { var fit = inner.gameObject.AddComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent; fit.aspectRatio = tex.width / (float)tex.height; }
            n.name = "Icon"; inner.name = "Picture";
            return ri;
        }

        GameObject IconParent(Transform p)
        {
            var n = UIKit.Node("Icon", p); UIKit.Stretch(n);
            return n.gameObject;
        }

        void RefreshVoice()
        {
            if (Resources.Load<Texture2D>("UI/hud_vo") != null) voIcon.color = new Color(1f, 1f, 1f, voiceOver ? 1f : 0.28f);   // faded = voices off
            else voIcon.texture = Resources.Load<Texture2D>(voiceOver ? "UI/icon_sound_on" : "UI/icon_sound_off");
        }

        RectTransform aArt; RawImage speedArt;

        /// <summary>The new hand-drawn HUD picture if it is there (Resources/UI), else the old icon.</summary>
        static string HudArt(string drawn, string old) { return Resources.Load<Texture2D>("UI/" + drawn) != null ? drawn : old; }

        /// <summary>"A" and a "+" for each step of the text size, in the hand-drawn letters.</summary>
        void TextArt()
        {
            if (aArt == null) return;
            var ta = Resources.Load<Texture2D>("UI/hud_a"); var tp = Resources.Load<Texture2D>("UI/hud_plus");
            if (ta == null || tp == null) return;
            for (int i = aArt.childCount - 1; i >= 0; i--) Destroy(aArt.GetChild(i).gameObject);
            int plus = textLvl + 1;
            float h = 72f, aw = h * ta.width / ta.height, pw = h * 0.62f * tp.width / tp.height, gap = 2f;
            float total = aw + plus * (pw + gap), s = Mathf.Min(1f, 112f / total), x = -total * s * 0.5f;
            System.Action<Texture2D, float, float> put = delegate (Texture2D t, float w, float hh)
            {
                var n = UIKit.Node("L", aArt); n.anchorMin = n.anchorMax = new Vector2(0.5f, 0.5f); n.pivot = new Vector2(0f, 0.5f);
                n.sizeDelta = new Vector2(w * s, hh * s); n.anchoredPosition = new Vector2(x, 0f);
                var ri = n.gameObject.AddComponent<RawImage>(); ri.texture = t; ri.raycastTarget = false; Glow(ri);
                x += (w + gap) * s;
            };
            put(ta, aw, h);
            for (int i = 0; i < plus; i++) put(tp, pw, h * 0.62f);
        }

        /// <summary>1x, 1.5x, 2x, and back (the speed button, or a tap on the right edge of the screen).</summary>
        void ToggleSpeed(bool fromEdge)
        {
            PlaySpeed = PlaySpeed < 1.2f ? 1.5f : PlaySpeed < 1.8f ? 2f : 1f;
            speedTxt.text = PlaySpeed.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "x";
            SpeedArt();
            RespeedVoice();
            if (vp != null) vp.playbackSpeed = PlaySpeed;
            Motion.Buzz(30);
            if (fromEdge) StartCoroutine(EdgeFlash());
        }

        GameObject edgeFlash;
        /// <summary>A big "2x" / "1x" by the right edge for a moment, so the tap is seen.</summary>
        IEnumerator EdgeFlash()
        {
            if (edgeFlash != null) Destroy(edgeFlash);
            var box = UIKit.Box("EdgeSpeed", stage, new Color(0f, 0f, 0f, 0.45f)); box.raycastTarget = false;
            UIKit.Place(box.rectTransform, 820, 860, 230, 200);
            edgeFlash = box.gameObject;
            var t = UIKit.Label(box.transform, "T", speedTxt.text + (PlaySpeed > 1f ? " \u00BB" : ""), 64, Color.white, FontStyle.Bold);
            UIKit.Stretch(t.rectTransform); t.resizeTextForBestFit = true; t.resizeTextMinSize = 30; t.resizeTextMaxSize = 64;
            var cg = box.gameObject.AddComponent<CanvasGroup>(); cg.blocksRaycasts = false;
            for (float a = 0f; a < 1.1f && box != null; a += Time.unscaledDeltaTime) { cg.alpha = a < 0.7f ? 1f : 1f - (a - 0.7f) / 0.4f; yield return null; }
            if (box != null) Destroy(box.gameObject);
        }

        void SpeedArt()
        {
            if (speedArt == null) return;
            var t = Resources.Load<Texture2D>(PlaySpeed > 1.8f ? "UI/hud_2x" : PlaySpeed > 1.2f ? "UI/hud_15x" : "UI/hud_1x");
            if (t == null) return;
            speedArt.texture = t;
            var fit = speedArt.GetComponent<AspectRatioFitter>(); if (fit != null) fit.aspectRatio = t.width / (float)t.height;
        }

        void SetCorner(Corner m)
        {
            cornerMode = m;
            cPause.SetActive(m == Corner.Pause); cPlay.SetActive(m == Corner.Play); cBack.SetActive(m == Corner.Back);
            cornerImg.color = UIKit.HudGlass;
        }

        void BuildToast()
        {
            toastBg = UIKit.Box("Toast", stage, new Color(0, 0, 0, 0.8f));
            UIKit.Place(toastBg.rectTransform, 60, 1640, 960, 80); toastBg.raycastTarget = false;
            toast = UIKit.Label(toastBg.transform, "T", "", 30, Color.white); UIKit.Stretch(toast.rectTransform);
            toastBg.gameObject.SetActive(false);
        }

        // ---------- notebook (opened from the pause menu) ----------
        void BuildNotes()
        {
            var root = UIKit.Box("Notes", stage, UIKit.Paper, false);
            UIKit.Stretch(root.rectTransform);
            notesRoot = root.gameObject;
            var t = UIKit.Label(root.transform, "Title", "NOTE BOOK", 92, UIKit.Ink);
            UIKit.Place(t.rectTransform, 0, 250, 1080, 120);
            var tag = UIKit.Box("Tag", root.transform, UIKit.Coal);
            UIKit.Place(tag.rectTransform, 380, 396, 320, 80);
            taskCount = UIKit.Label(tag.transform, "T", "", 46, Color.white); UIKit.Stretch(taskCount.rectTransform);

            var cover = UIKit.Btn(root.transform, "Cover", "", Hex("FBBF68"), Color.white, 10);
            UIKit.Place(cover.GetComponent<RectTransform>(), 273, 566, 576, 860);
            var spine = UIKit.Box("Spine", cover.transform, Hex("E8A500"), false);
            UIKit.Place(spine.rectTransform, 0, 0, 57, 860); spine.raycastTarget = false;
            cover.onClick.AddListener(delegate { bookOpen = !bookOpen; RefreshNotes(); });
            leaf = UIKit.Node("Leaf", cover.transform);
            UIKit.Place(leaf, 76, 24, 480, 812);
            var li = leaf.gameObject.AddComponent<Image>(); li.sprite = UIKit.Round(); li.type = Image.Type.Sliced; li.color = UIKit.Cream;

            string[] names = { "DONE", "DEL", "+" };
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                var b = UIKit.Btn(root.transform, "Round" + i, names[i], UIKit.Coal, Color.white, i == 2 ? 96 : 40);
                var img = b.GetComponent<Image>(); img.sprite = UIKit.Circle(); img.type = Image.Type.Simple;
                UIKit.Place(b.GetComponent<RectTransform>(), 176 + i * 288, 1589, 195, 195);
                b.onClick.AddListener(delegate { NotesAction(k); });
            }
        }

        void NotesAction(int k)
        {
            bookOpen = true;
            if (k == 0)
            {
                if (selTask < 0) selTask = tasks.FindIndex(delegate (Task x) { return !x.d; });
                if (selTask >= 0) tasks[selTask].d = !tasks[selTask].d;
            }
            else if (k == 1)
            {
                if (selTask >= 0 && selTask < tasks.Count) { tasks.RemoveAt(selTask); selTask = -1; }
            }
            else tasks.Add(new Task { t = "New task " + (tasks.Count + 1) });
            RefreshNotes();
        }

        void RefreshNotes()
        {
            int open = tasks.FindAll(delegate (Task x) { return !x.d; }).Count;
            taskCount.text = "<color=#FBBF68>" + open + "</color> " + (open == 1 ? "TASK" : "TASKS");
            for (int i = leaf.childCount - 1; i >= 0; i--) Destroy(leaf.GetChild(i).gameObject);
            leaf.gameObject.SetActive(bookOpen);
            if (!bookOpen) return;
            if (tasks.Count == 0)
            {
                var e = UIKit.Label(leaf, "Empty", "No tasks. Press + to add one.", 34, Hex("8A7358"));
                UIKit.Place(e.rectTransform, 20, 30, 440, 100);
            }
            for (int i = 0; i < tasks.Count; i++)
            {
                int k = i;
                var row = UIKit.Btn(leaf, "Task" + i, " ", k == selTask ? Color.white : new Color(1, 1, 1, 0.001f), UIKit.Ink, 34);
                UIKit.Place(row.GetComponent<RectTransform>(), 10, 14 + i * 110, 460, 98);
                var t = UIKit.LabelOf(row);
                t.alignment = TextAnchor.MiddleLeft; t.fontSize = 34;
                t.rectTransform.offsetMin = new Vector2(16, 4); t.rectTransform.offsetMax = new Vector2(-10, -4);
                t.text = (tasks[i].d ? "[x] " : "[  ] ") + tasks[i].t;
                t.color = tasks[i].d ? Hex("8A8A8A") : UIKit.Ink;
                row.onClick.AddListener(delegate { selTask = selTask == k ? -1 : k; RefreshNotes(); });
            }
        }

        // ======================================================== pause / aux
        void LateUpdate()
        {
            if (stage == null) return;
            if (rumbleT > 0f)
            {
                rumbleT -= Time.unscaledDeltaTime;
                float a = rumbleT > 0f ? rumbleAmp : 0f;
                stage.anchoredPosition = new Vector2(Mathf.Sin(Time.unscaledTime * 75f) * a, Mathf.Sin(Time.unscaledTime * 61f) * a * 0.4f);
            }
            else if (stage.anchoredPosition != Vector2.zero) stage.anchoredPosition = Vector2.zero;
        }

        void Update()
        {
            if (propImg != null && propImg.isActiveAndEnabled)
            {
                propT += Time.unscaledDeltaTime;
                var card = propImg.transform.parent.parent;
                card.localScale = Vector3.one * Mathf.SmoothStep(0.6f, 1f, propT / 0.3f);
                card.localEulerAngles = new Vector3(0f, 0f, Mathf.Sin(propT * 1.6f) * 2.5f);
            }
            UpdateLoading();
            if (pauseRoot == null || cornerGo == null) return;   // still loading
            ExhibitUpdate();
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame) OnCorner();
            if (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame) skip = true;
        }

        void OnCorner()
        {
            if (cornerMode == Corner.Pause) Pause();
            else if (cornerMode == Corner.Play) Resume();
            else CloseAux();
        }

        void Raise()
        {
            hud.transform.SetAsLastSibling();
            toastBg.transform.SetAsLastSibling();
            cornerGo.transform.SetAsLastSibling();
        }

        void Pause()
        {
            if (Paused) return;
            Paused = true; voice.Pause();
            PauseLabels();
            SetCorner(Corner.Play); cornerGo.SetActive(false);
            StartCoroutine(PauseSnapshot());
        }

        void Resume()
        {
            if (!Paused) return;
            Paused = false; voice.UnPause();
            pauseRoot.SetActive(false); cornerGo.SetActive(true); SetCorner(Corner.Pause);
        }

        void OpenNotes()
        {
            RefreshNotes();
            notesRoot.SetActive(true); hud.SetActive(false); SetCorner(Corner.Back);
        }

        void OpenShelves()
        {
            if (current == Scr.Stock && restock.root.activeSelf && !restock.Complete) { Resume(); return; }
            restock.root.SetActive(true);
            restock.root.transform.SetAsLastSibling(); hud.SetActive(false); Raise(); SetCorner(Corner.Back);
        }

        void CloseAux()
        {
            if (notesRoot.activeSelf) notesRoot.SetActive(false);
            if (current != Scr.Stock) { restock.root.SetActive(false); restock.root.transform.SetSiblingIndex(restockIndex); }
            else restock.root.transform.SetSiblingIndex(restockIndex);
            hud.SetActive(true); SetCorner(Paused ? Corner.Play : Corner.Pause);
        }

        void JumpTo(string label)
        {
            int idx;
            if (!script.labels.TryGetValue(label, out idx)) { Toast("No label '" + label + "' in the script."); return; }
            StopAllCoroutines(); shaking.Clear();
            if (photo != null) photo.Abort();
            voice.Stop(); guide.Stop(); tunes.StopMusic(); tunes.StopAmbience(); tunes.Hush = 1f; ShowProp("off"); capReset();
            if (subButtons != null) for (int i = subButtons.childCount - 1; i >= 0; i--) Destroy(subButtons.GetChild(i).gameObject);   // a story button left waiting
            ExhibitAbort();
            Paused = false; pauseRoot.SetActive(false); cornerGo.SetActive(true); SetCorner(Corner.Pause);
            var fc = fade.color; fc.a = 0; fade.color = fc;
            if (vp != null) vp.Stop();
            CloseCinematics();
            if (hub != null) hub.Hide();
            FocusFor(label);
            skip = false; ended = false; buttonWaiting = false; ShowLoading(false, true);
            if (stageView != null) stageView.ResetAll();
            StartCoroutine(RunStory(idx));
        }

        void capReset() { }

        /// <summary>Unloads a cinematic scene left open when the story jumps away in the middle of it.</summary>
        void CloseCinematics()
        {
            cineCap.color = Color.white;
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var s = SceneManager.GetSceneAt(i);
                if (!s.name.StartsWith(CinematicDirector.ScenePrefix)) continue;
                var d = CinematicDirector.Find(s);
                if (d != null) d.Stop();
                SceneManager.UnloadSceneAsync(s);
            }
            SceneManager.SetActiveScene(gameObject.scene);
        }

        /// <summary>Jump the story to a @label (for editor tools and testing, e.g. "store").</summary>
        public void Jump(string label) { JumpTo(label); }
        /// <summary>For testing in the editor: the same as a tap (next line), and presses an action button if one is waiting.</summary>
        public void TestPause() { if (Paused) Resume(); else Pause(); }
        public void TestSpeed() { ToggleSpeed(true); }
        public void TestSkip() { skip = true; testPress = true; }
        public RestockGame TestRestock(bool cabinet) { return cabinet ? restockCabinet : restock; }
        /// <summary>For testing in the editor: the screen on show, the walk game, and the end screen's buttons (1 = try again, 2 = back to the store).</summary>
        public Scr TestScreen { get { return current; } }
        public GameObject TestScreenRoot { get { GameObject g; return screens.TryGetValue(current, out g) ? g : null; } }
        public DialGame TestDial { get { return dial; } }
        public PhoneGame TestPhone { get { return phoneGame; } }
        public WalkGame TestWalkGame { get { return walkGame; } }
        public void TestEnd(int pick) { endPick = pick; }
        public void TestFromStore() { hubReturn = beatIndex; }
        /// <summary>For testing in the editor: where the story is, what that beat is, and pick a choice card.</summary>
        public int TestBeat { get { return beatIndex; } }
        public string TestBeatInfo(int i) { if (script == null || i < 0 || i >= script.beats.Count) return ""; var b = script.beats[i]; return b.kind + " " + b.key + " " + b.text; }
        public void TestPick(int i) { if (picked < 0) PickCard(i); }
        public void TestJump(string label) { JumpTo(label); }
        public void TestLoading(bool on) { ShowLoading(on); }
        bool testPress, buttonWaiting, actorTapped, testing;
        /// <summary>For testing in the editor: no lesson when the store opens.</summary>
        public bool Testing { set { testing = value; } }
        public void TestHub(string what) { if (what == "snow") earned["cathy"] = new[] { "Snow", "", "" }; else if (what == "album") albumPressed = true; else if (what == "lesson") helpPressed = true; }
        public string TestWays(string who) { var sb = new System.Text.StringBuilder(); foreach (var w in Ways(who)) sb.Append(w.chapter + " > " + w.text + (seenWays.Contains(w.label) ? " [found]" : "") + "\n"); return sb.ToString(); }
        /// <summary>For testing in the editor: shows the fishing game and starts it.</summary>
        public ChopGame TestChopGame { get { return chopGame; } }
        public FishGame TestFishGame { get { return fishGame; } }
        public void TestRecall(string number, int tries) { StopAllCoroutines(); Show(Scr.Phone); StartCoroutine(phoneGame.Recall(number, tries)); }
        public void TestFish(string mode) { StopAllCoroutines(); Show(Scr.Fish); StartCoroutine(fishGame.Run(mode)); }
        /// <summary>For testing in the editor: shows the chopping game and starts it.</summary>
        public void TestChop(float seconds) { StopAllCoroutines(); Show(Scr.Chop); StartCoroutine(chopGame.Run(seconds)); }
        /// <summary>For testing in the editor: shows the walk game and starts it.</summary>
        public MapGame mapGame; public FindGame findGame;
        public MapGame TestMap(string mode, string[] stops) { StopAllCoroutines(); Show(Scr.Map); StartCoroutine(mapGame.Run(mode, stops)); return mapGame; }
        public WalkGame TestWalk(string mode) { StopAllCoroutines(); Show(Scr.Walk); StartCoroutine(walkGame.Run(mode)); return walkGame; }

        /// <summary>Used by the Stage Director window: make sure the picture area is on screen.</summary>
        public void ShowTalkForPreview() { if (current != Scr.Talk) Show(Scr.Talk); }

        // ======================================================== helpers for mini games
        /// <summary>Plays a sound made by a mini game.</summary>
        public void PlaySound(AudioClip clip, float volume) { if (sfx != null && clip != null) sfx.PlayOneShot(clip, volume); }

        public IEnumerator Wait(float s)
        {
            while (s > 0f) { if (!Paused) s -= Time.unscaledDeltaTime; yield return null; }
        }

        IEnumerator WaitAdvance(float auto)
        {
            skip = false;
            float t = 0f;
            while (!skip && t < auto)
            {
                if (!Paused && !holdShaky) t += Time.unscaledDeltaTime * PlaySpeed;   // held too shakily (@hold): the line waits
                yield return null;
            }
            skip = false;
        }

        public IEnumerator Shake(RectTransform rt)
        {
            if (!shaking.Add(rt)) yield break;   // already shaking: starting again would leave it out of place
            Vector2 p = rt.anchoredPosition; float t = 0f;
            while (t < 0.3f)
            {
                t += Time.unscaledDeltaTime;
                rt.anchoredPosition = p + new Vector2(Mathf.Sin(t * 70f) * 12f, 0f);
                yield return null;
            }
            rt.anchoredPosition = p; shaking.Remove(rt);
        }
        readonly HashSet<RectTransform> shaking = new HashSet<RectTransform>();

        public void Tone(float f1, float f2, float dur, float vol)
        {
            if (sfx == null) return;
            const int rate = 44100;
            int n = Mathf.CeilToInt(rate * dur);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Min(1f, i / (rate * 0.01f)) * Mathf.Clamp01((n - i) / (rate * 0.04f));
                float v = Mathf.Sin(2f * Mathf.PI * f1 * t);
                if (f2 > 0f) v = (v + Mathf.Sin(2f * Mathf.PI * f2 * t)) * 0.5f;
                data[i] = v * env;
            }
            var clip = AudioClip.Create("tone", n, 1, rate, false);
            clip.SetData(data, 0);
            sfx.PlayOneShot(clip, Mathf.Clamp01(vol * 8f));
            Destroy(clip, dur + 1f);
        }

        public static float DtmfLow(string k)
        {
            switch (k) { case "1": case "2": case "3": return 697; case "4": case "5": case "6": return 770; case "7": case "8": case "9": return 852; default: return 941; }
        }
        public static float DtmfHigh(string k)
        {
            switch (k) { case "1": case "4": case "7": return 1209; case "2": case "5": case "8": case "0": return 1336; default: return 1477; }
        }

        Coroutine toastCo;
        public void Toast(string s, float seconds = 2.2f)
        {
            if (toastCo != null) StopCoroutine(toastCo);
            toastCo = StartCoroutine(ToastRoutine(s, seconds));
        }

        IEnumerator ToastRoutine(string s, float seconds)
        {
            toast.text = s; toastBg.gameObject.SetActive(true); Raise();
            yield return Wait(seconds);
            toastBg.gameObject.SetActive(false);
        }

        public void Show(Scr s)
        {
            current = s;
            foreach (var kv in screens) kv.Value.SetActive(kv.Key == s);
            if (s == Scr.Stock || s == Scr.Dial) { /* mini games bring their own layout */ }
            Raise();
        }

        IEnumerator Fade(float to, float sec)
        {
            float from = fade.color.a, t = 0f;
            while (t < 1f)
            {
                if (!Paused) t += Time.unscaledDeltaTime / Mathf.Max(0.01f, sec);
                var c = fade.color; c.a = Mathf.Lerp(from, to, Mathf.Clamp01(t)); fade.color = c;
                yield return null;
            }
        }

        IEnumerator ScrollEnd()
        {
            yield return null;
            Canvas.ForceUpdateCanvases();
            logScroll.verticalNormalizedPosition = 0f;
        }

        // ======================================================== story runner
        IEnumerator RunStory(int start)
        {
            yield return null;
            int i = start;
            while (i < script.beats.Count && !ended)
            {
                jump = -1;
                beatIndex = i;
                yield return Exec(script.beats[i]);
                i = jump >= 0 ? jump : i + 1;
            }
        }

        void Goto(string label)
        {
            int idx;
            if (script.labels.TryGetValue(label, out idx)) { jump = idx; FocusFor(label); }
            else { Debug.LogError("[StoryInStock] Missing label: " + label); ended = true; }
        }

        void SetChar(string key)
        {
            artChar.enabled = false; placeholder.gameObject.SetActive(false); photoBox.SetActive(false);
            if (stageView != null) { stageView.SetCastVisible(true); stageView.CastOnly(key); return; }
            if (key == "none" || key == "") return;
            if (key == "chen" && uncleChen != null)
            {
                artChar.texture = uncleChen; artChar.uvRect = uncleChenCrop; artChar.enabled = true; return;
            }
            var tex = Resources.Load<Texture2D>("Characters/" + key);
            if (tex != null)
            {
                artChar.texture = tex; artChar.uvRect = new Rect(0, 0, 1, 1); artChar.enabled = true; return;
            }
            placeholder.gameObject.SetActive(true);
            placeholderText.text = key.ToUpper() + "\n<size=28>add Characters/" + key + "</size>";
        }

        void AddLine(Beat b)
        {
            string rich = "<b><color=#" + ColorUtility.ToHtmlStringRGB(Speakers.Col(b.who)) + ">" + Speakers.Name(b.who) + ":</color></b> " + Caption.Plain(b.text);
            NewLogText(rich, FontStyle.Bold, TextAnchor.UpperLeft);
        }

        void NewLogText(string rich, FontStyle style, TextAnchor anchor)
        {
            if (lastLine != null && lastLine.fontStyle == FontStyle.Bold) lastLine.fontStyle = FontStyle.Normal;
            var t = UIKit.Label(logContent, "Line", rich, 44, Hex("2A2A2A"), style, anchor, true);
            Dialogue(t);
            lastLine = t;
            StartCoroutine(ScrollEnd());
        }

        IEnumerator Exec(Beat b)
        {
            switch (b.kind)
            {
                case BK.Scene:
                {
                    ShowProp("off");
                    // "goes to black to change image": fade out, swap, fade in (only when coming from another screen)
                    bool swap = current != Scr.Talk;
                    if (swap && fade.color.a < 0.99f) yield return Fade(1f, 0.4f);
                    Show(Scr.Talk);
                    SetAccent(b.key == "blue" ? "blue" : "salmon");
                    for (int i = logContent.childCount - 1; i >= 0; i--) Destroy(logContent.GetChild(i).gameObject);
                    lastLine = null;
                    string[] parts = b.text.Split('|');
                    headText.text = parts.Length > 1 ? parts[0].Trim() + "\n" + parts[1].Trim() : "Chapter 1\n" + b.text;
                    ClearSubtitle();
                    if (titleCo != null) StopCoroutine(titleCo);
                    titleCo = StartCoroutine(TitleCard(parts.Length > 1 ? parts[0].Trim() + "\n<size=84>" + parts[1].Trim() + "</size>" : b.text));
                    if (sheetUp) { sheetUp = false; artRect.sizeDelta = new Vector2(1080, 1077); UIKit.Place(sheetRect, 0, 1077, 1080, 843); }
                    badgeImg.gameObject.SetActive(false);
                    hintText.gameObject.SetActive(true);
                    photoBox.SetActive(false);
                    if (stageView != null) stageView.SetCastVisible(true);
                    if (fade.color.a > 0.01f) yield return Fade(0f, 0.4f);
                    break;
                }
                case BK.Char: SetChar(b.key); break;
                case BK.Badge:
                    if (b.text == "none" || b.text == "") badgeImg.gameObject.SetActive(false);
                    else
                    {
                        badgeImg.gameObject.SetActive(true); badgeText.text = b.text;
                        badgeImg.color = b.text == "RECORDING" ? UIKit.Alarm : UIKit.Leaf;
                    }
                    break;
                case BK.Line:
                {
                    if (current != Scr.Talk) Show(Scr.Talk);
                    AddLine(b);
                    // the narrator's clips are named after their words (VO/narrator), the others by @voice or by number
                    string folder = Caption.VoiceFolder(b.who);
                    string vo = b.voice.Length > 0 ? "VO/" + b.voice
                              : b.who == "N" ? SnowSound(b.text)
                              : b.who == "T" ? "VO/narrator/" + Caption.VoKey(Caption.Plain(b.text))
                              : folder != null ? "VO/" + folder + "/" + Caption.VoiceKey(Caption.Plain(b.text))   // the player, Uncle Chen, Austin (make_vo.py)
                              : "VO/" + b.id.ToString("000");
                    var clip = voiceOver ? Resources.Load<AudioClip>(vo) : null;
                    float auto = 1.7f + b.text.Length * 0.05f;
                    // auto is in 1x time: the wait runs at PlaySpeed. If a clip couldn't be sped up it plays at its own pace,
                    // so the wait stretches to match and the line is never cut off at 2x
                    if (clip != null) { PlayVoiceLine(clip); auto = clip.length * PlaySpeed / Mathf.Max(1f, voiceSpeed) + 0.5f; }
                    if (stageView != null) stageView.Speak(b.who, auto);
                    SetSubtitle(b.who, b.text, auto);
                    yield return WaitAdvance(auto);
                    if (stageView != null) stageView.EndSpeak();
                    voice.Stop();
                    break;
                }
                case BK.Dir:
                    if (current != Scr.Talk) Show(Scr.Talk);
                    NewLogText("<i>" + Caption.Plain(b.text) + "</i>", FontStyle.Italic, TextAnchor.UpperCenter);
                {
                    var said = voiceOver ? Resources.Load<AudioClip>("VO/narrator/" + Caption.VoKey(Caption.Plain(b.text))) : null;
                    float auto = 0.8f + b.text.Length * 0.036f;
                    if (said != null) { PlayVoiceLine(said); auto = said.length * PlaySpeed / Mathf.Max(1f, voiceSpeed) + 0.35f; }
                    SetSubtitle(null, b.text, auto);
                    yield return WaitAdvance(auto);
                    voice.Stop();
                    break;
                }
                case BK.Button:
                {
                    // under the subtitle, so it never covers who is on stage (e.g. the cat on the counter)
                    var btn = UIKit.Btn(subButtons, "Action", b.text, UIKit.Plum, Color.white, 46);
                    UIKit.Place(btn.GetComponent<RectTransform>(), 100, 500, 600, 120);
                    bool pressed = false;
                    btn.onClick.AddListener(delegate { pressed = true; });
                    testPress = false; actorTapped = false; buttonWaiting = true;   // tapping the cat (or the person) itself works too
                    float beckon = 0f;
                    for (float bt = 0f; !pressed && !testPress && !actorTapped; bt += Time.unscaledDeltaTime)
                    {
                        btn.transform.localScale = Vector3.one * (1f + Mathf.Sin(bt * 4f) * 0.03f);
                        if (bt >= beckon) { beckon += 1.6f; if (stageView != null) stageView.Beckon(); }
                        yield return null;
                    }
                    buttonWaiting = false;
                    Motion.Buzz(40);
                    Destroy(btn.gameObject);
                    break;
                }
                case BK.FadeOut: yield return Fade(1f, b.num); break;
                case BK.FadeIn: yield return Fade(0f, b.num); break;
                case BK.Wait: yield return Wait(b.num / PlaySpeed); break;
                case BK.Cine:
                {
                    if (fade.color.a < 0.99f) yield return Fade(1f, 0.4f);
                    Show(Scr.Cine);
                    var tex = Resources.Load<Texture2D>("Cinematics/" + b.key);
                    cineImg.texture = tex;
                    cineImg.color = tex != null ? Color.white : new Color(0.13f, 0.1f, 0.17f, 1f);
                    cineFit.aspectRatio = tex != null ? tex.width / (float)tex.height : 0.5625f;
                    cinePlace.text = tex != null ? "" : "CINEMATIC: " + b.key + "\n<size=30>Add an image named \"" + b.key + "\" to Assets/Resources/Cinematics</size>";
                    cineCap.text = b.text;
                    yield return Fade(0f, 0.4f);
                    yield return WaitAdvance(b.num);
                    break;
                }
                case BK.Video:
                    yield return PlayVideo(b.key);
                    break;
                case BK.Cinematic:
                    yield return PlayCinematic(b.key);
                    break;
                case BK.Hub:
                    yield return DoHub(b.key);
                    break;
                case BK.Music:
                {
                    float vol; string song = SoundArgs(b.key, 0.4f, out vol); // "erhu 0.3"
                    if (song == "stop") { tunes.StopMusic(); break; }
                    var clip = Resources.Load<AudioClip>("Audio/" + song);
                    if (clip == null) { Toast("Music: " + song + " (add Resources/Audio/" + song + ")"); break; }
                    tunes.Play(clip, vol);
                    break;
                }
                case BK.Ambience:
                {
                    float vol; string air = SoundArgs(b.key, 0.4f, out vol);
                    if (air == "stop") { tunes.StopAmbience(); break; }
                    var clip = Resources.Load<AudioClip>("Audio/" + air);
                    if (clip != null) tunes.Ambience(clip, vol); else Toast("Ambience: " + air + " (add Resources/Audio/" + air + ")");
                    break;
                }
                case BK.Prop: ShowProp(b.key); break;
                case BK.Trans:
                    ClearSubtitle();
                    if (stageView != null && current == Scr.Talk) yield return stageView.Cover(b.key);
                    break;
                case BK.Sfx:
                {
                    var clip = Resources.Load<AudioClip>("Audio/" + b.key);
                    if (clip != null) sfx.PlayOneShot(clip);
                    else Tone(b.key == "bell" ? 880f : 520f, b.key == "bell" ? 1320f : 0f, 0.5f, 0.07f);
                    break;
                }
                case BK.Select:
                    yield return DoChoice("SELECT EFFORT", "GAME", b.options != null && b.options.Length >= 2 ? b.options : new[] { "Attempt", "Try\nYour Best" }, true, b.labels);
                    break;
                case BK.Choice:
                    yield return DoChoice(b.text, "CHOICE", b.options, false, b.labels, b.key);
                    break;
                case BK.Goto: Goto(b.key); break;
                case BK.Fish:
                    Show(Scr.Fish);
                    tunes.Hush = 0.9f;                      // the music leads, the water is under it, so the bite can be heard
                    yield return fishGame.Run(b.key);
                    tunes.Hush = 1f;
                    break;
                case BK.Chop:
                    Show(Scr.Chop);
                    tunes.Hush = 0.25f;                     // quiet, so the knock (the beat) is clear
                    yield return chopGame.Run(b.num);
                    tunes.Hush = 1f;
                    break;
                case BK.PhoneNote: phoneGame.SetNote(b.text); break;
                case BK.Ivr:
                    Show(Scr.Phone);
                    yield return phoneGame.Menu(b.text, b.options);
                    break;
                case BK.Walk:
                    Show(Scr.Walk);
                    tunes.Hush = 0.6f;                      // softer, so the meows and footsteps are heard
                    yield return walkGame.Run(b.key);
                    tunes.Hush = 1f;
                    break;
                case BK.Map:
                    Show(Scr.Map);
                    tunes.Hush = 0.6f;
                    if (b.key == "next")
                    {   // left and came back in the middle of a walk: which walk was it, and how far?
                        int done = 1, at = script.beats.IndexOf(b) - 1;
                        for (; at >= 0; at--) if (script.beats[at].kind == BK.Map) { if (script.beats[at].key != "next") break; done++; }
                        if (at >= 0) mapGame.Resume(script.beats[at].key, script.beats[at].options, done);
                    }
                    yield return mapGame.Run(b.key, b.options);
                    tunes.Hush = 1f;
                    break;
                case BK.Find:
                    Show(Scr.Find);
                    yield return findGame.Run(b.text, b.options);
                    break;
                case BK.Memorize:
                    Show(Scr.Phone);
                    yield return phoneGame.Memorize(b.key, b.num);
                    break;
                case BK.Recall:
                {
                    int tries; recallTries.TryGetValue(b.key, out tries);
                    Show(Scr.Phone);
                    yield return phoneGame.Recall(b.key, tries);
                    if (phoneGame.Correct)
                    {
                        recallTries[b.key] = 0; phoneGame.SetNote("");
                        if (b.labels.Length > 0 && b.labels[0].Length > 0) Goto(b.labels[0]);
                    }
                    else
                    {
                        recallTries[b.key] = tries + 1;
                        if (b.options.Length > 0) Goto(b.options[Mathf.Min(tries, b.options.Length - 1)]);
                    }
                    break;
                }
                case BK.Stage:
                    if (stageView != null) stageView.Run(b.key, b.text);
                    else if (!stageWarned) { stageWarned = true; Toast("Stage not set up yet: run Story in Stock > Stage > 1. Set Up Stage.", 3.5f); }
                    break;
                case BK.Photo:
                {
                    Show(Scr.Photo);
                    yield return photo.Run(b.text);
                    if (photo.Skipped)
                    {
                        if (b.labels != null && b.labels.Length > 0 && !string.IsNullOrEmpty(b.labels[0])) Goto(b.labels[0]);
                    }
                    else
                    {
                        photos[b.key] = photo.Result;
                        PhotoStore.Save(b.key, photo.Result);
                    }
                    break;
                }
                case BK.ShowPhoto:
                {
                    Texture2D pt;
                    if (!photos.TryGetValue(b.key, out pt) || pt == null)
                    {
                        pt = PhotoStore.Load(b.key);
                        if (pt != null) photos[b.key] = pt;
                    }
                    if (current != Scr.Talk) Show(Scr.Talk);
                    artChar.enabled = false; placeholder.gameObject.SetActive(false);
                    if (stageView != null) stageView.SetCastVisible(false);
                    if (pt == null) { Toast("No photo saved for '" + b.key + "' yet."); break; }
                    photoImg.texture = pt;
                    photoFit.aspectRatio = pt.width / (float)pt.height;
                    photoBox.SetActive(true);
                    break;
                }
                case BK.Unlock:
                    PhotoStore.Unlock(b.key);
                    Tone(784f, 1175f, 0.45f, 0.08f); Motion.Buzz(300);
                    Toast("NEW STORY UNLOCKED: " + b.text, 3.4f);
                    break;
                case BK.If:
                    if (PhotoStore.IsUnlocked(b.key) && b.labels.Length > 0 && b.labels[0].Length > 0) Goto(b.labels[0]);
                    break;
                case BK.Dial:
                    Show(Scr.Dial);
                    yield return dial.Run(b.dial);
                    break;
                case BK.Restock:
                    yield return PlayRestock(b.key == "cabinet" ? restockCabinet : restock, b.key);
                    break;
                case BK.Task:
                    if (b.key == "done") { int n; if (int.TryParse(b.text, out n) && n >= 0 && n < tasks.Count) tasks[n].d = true; }
                    else if (b.key == "add") tasks.Add(new Task { t = b.text });
                    break;
                case BK.End:
                    yield return DoEnd(b);
                    break;
                default:
                    yield return ExecExhibit(b);   // the exhibition's commands (StoryGame.Exhibit.cs)
                    break;
            }
        }

        [Tooltip("On = every answer can be picked from the start (exhibition visitors play once). Off = some answers, like calling Jieying in Chapter 3, must be unlocked first.")]
        public bool allAnswersOpen = true;
        int lockedCard = -1;
        /// <summary>A card was tapped. A locked one only shakes: it says itself how to unlock it.</summary>
        void PickCard(int i)
        {
            if (picked >= 0) return;
            if (i == lockedCard) { StartCoroutine(Shake(selLabel[i].rectTransform)); Motion.Buzz(90); Tone(220f, 180f, 0.2f, 0.05f); return; }
            picked = i;
        }

        /// <summary>need: "answer needs earlier_answer : how to unlock it" (an answer that opens only after another one was played).</summary>
        IEnumerator DoChoice(string title, string tag, string[] opts, bool effort, string[] labels, string need = "")
        {
            lockedCard = -1; int opened = -1; string how = "";
            if (!string.IsNullOrEmpty(need) && !(exhibition && allAnswersOpen))
            {
                int c = need.IndexOf(':'); var rule = need.Substring(0, c < 0 ? need.Length : c).Trim().Split(' '); how = c < 0 ? "" : need.Substring(c + 1).Trim();
                int at = System.Array.IndexOf(labels, rule[0]);
                if (seenWays.Contains(rule[rule.Length - 1])) opened = at; else lockedCard = at;
            }
            selTag.text = tag;
            string helping = storyFocus == "chen" ? " to help Uncle Chen call his daughter" : storyFocus == "cathy" || storyFocus == "snow" ? " to help Snow" : storyFocus == "lin" ? " to help Mr. Lin" : "";
            selTitle.text = effort ? "Select your <b>EFFORT</b>" + helping : "<b>" + (string.IsNullOrEmpty(title) ? "What do you do?" : title) + "</b>";
            if (exhibition) selTitle.text += "\n<size=34>Everyone: raise your hand for your choice!</size>";
            // "*Text (HARD)": * = this way tells more of the story (the gold card), (HARD) = a small tag
            int more = -1; var words = new string[opts.Length]; var tags = new string[opts.Length];
            for (int k = 0; k < opts.Length; k++)
            {
                string o = opts[k]; tags[k] = effort ? (k == 1 ? "HARD" : "EASY") : "";
                if (o.StartsWith("*")) { more = k; o = o.Substring(1).Trim(); }
                foreach (var lvl in new[] { "EASY", "MEDIUM", "HARD" })
                    if (o.EndsWith("(" + lvl + ")")) { tags[k] = lvl; o = o.Substring(0, o.Length - lvl.Length - 2).Trim(); }
                words[k] = o;
                if (k == lockedCard) { if (more == k) more = -1; tags[k] = "LOCKED"; words[k] = o + "\n<size=34><b>" + how + "</b></size>"; }
                else if (k == opened && !seenWays.Contains(labels[k])) tags[k] = "UNLOCKED";
            }
            lastChoiceAt = beatIndex;
            ShowChoiceFace();
            selBg.color = SelectBg; selWall.color = Color.white;
            int n = Mathf.Min(3, opts.Length);
            // the cards stand on the shelf boards, all the same size (the gold one is bigger)
            float gap = n > 2 ? 78f : 112f, slotPad = 18f;
            float big = n > 2 ? 224f : 270f, small = n > 2 ? 160f : 196f;
            float all = (n - 1) * gap;
            for (int k = 0; k < n; k++) all += k == more || k == lockedCard ? big : small;
            float y = 1000f + (820f - all) * 0.5f;
            int found = 0; for (int k = 0; k < n; k++) if (seenWays.Contains(labels[k])) found++;
            selFound.text = found == 0 ? "Choose your path" : found < n ? found + " of " + n + " paths found" : "All " + n + " paths found!";
            var home = new Vector2[3];
            for (int k = 0; k < 3; k++)
            {
                bool has = k < n;
                selSlot[k].gameObject.SetActive(has); selCard[k].gameObject.SetActive(has);
                if (!has) continue;
                float ch = k == more || k == lockedCard ? big : small;
                selSlot[k].rectTransform.anchoredPosition = new Vector2(540f, -(y + ch + slotPad + 22f));   // the board the card stands on
                float w = 920f, x = 80f;
                UIKit.Place(selCard[k], x, y, w, ch);
                selCard[k].pivot = new Vector2(0.5f, 0.5f); selCard[k].anchoredPosition += new Vector2(w * 0.5f, -ch * 0.5f);
                home[k] = selCard[k].anchoredPosition;
                selCard[k].localScale = Vector3.one; selCard[k].GetComponent<CanvasGroup>().alpha = 1f;
                y += ch + gap;
                bool gold = k == more;
                selInner[k].color = gold ? MoreCard : k == lockedCard ? UIKit.Hex("CFC6BA") : ChoiceCard; selLabel[k].color = k == lockedCard ? UIKit.Hex("5E554D") : UIKit.Ink; selNum[k].color = UIKit.Hex("3B342C"); selNum[k].GetComponentInChildren<Text>().color = ChoiceCard;
                selLabel[k].text = words[k];
                selLabel[k].resizeTextMaxSize = gold ? 58 : 48; selLabel[k].fontStyle = gold ? FontStyle.Bold : FontStyle.Normal;
                bool tagged = tags[k].Length > 0;
                selBadgeImg[k].gameObject.SetActive(tagged);
                selBadge[k].text = tags[k];
                { float tw = tags[k] == "UNLOCKED" ? 210f : 158f; UIKit.Place(selBadgeImg[k].rectTransform, w - 20f - tw, 16f, tw, 50f); }
                selMore[k].gameObject.SetActive(gold);
                bool seen = seenWays.Contains(labels[k]), fresh = !seen && found > 0;
                selSeen[k].gameObject.SetActive(seen || fresh); selSeen[k].color = seen ? UIKit.Leaf : UIKit.Hex("C8321F");
                selSeen[k].GetComponentInChildren<Text>().text = seen ? "✓ SEEN" : "NEW PATH";
                UIKit.Place(selSeen[k].rectTransform, w - 198f, tagged ? 74f : 16f, 180f, 46f);
                selLabel[k].rectTransform.offsetMin = new Vector2(136f, gold ? 14f : 10f);
                selLabel[k].rectTransform.offsetMax = new Vector2((tagged || seen || fresh) && (!gold || seen || fresh) ? -196f : -30f, gold ? -74f : -10f);
                selCard[k].anchoredPosition = home[k] + Vector2.down * 1100f;
            }
            picked = -1;
            Show(Scr.Select);
            // the stock slides up from the bottom, one after the other
            for (float t = 0f; t < 1.2f && picked < 0; t += Time.unscaledDeltaTime)
            {
                for (int k = 0; k < n; k++)
                {
                    float e = Mathf.Clamp01((t - k * 0.14f) / 0.55f); e = 1f - (1f - e) * (1f - e) * (1f - e);
                    selCard[k].anchoredPosition = home[k] + Vector2.down * (1100f * (1f - e));
                }
                yield return null;
            }
            for (int k = 0; k < n; k++) selCard[k].anchoredPosition = home[k];
            for (float t = 0f; picked < 0; t += Time.unscaledDeltaTime)
            {
                if (more >= 0 && more < n)   // the gold card breathes and glows, so the eye goes there first
                {
                    float p = 0.5f + 0.5f * Mathf.Sin(t * 3.2f);
                    selCard[more].localScale = Vector3.one * (1f + 0.025f * p);
                    selInner[more].color = Color.Lerp(MoreCard, UIKit.Hex("FFE48A"), p);
                }
                yield return null;
            }
            // the chosen one pops out of the shelf; the screen takes its colour (and the phone answers the tap)
            Motion.Buzz(60);
            Tone(660f, 990f, 0.15f, 0.05f);
            // the same warm tint whatever was picked; the picked card turns dark with light text
            Color tint = UIKit.Hex("E3C9A0"), dark = UIKit.Hex("3B342C");
            selInner[picked].color = dark; selLabel[picked].color = ChoiceCard; selNum[picked].color = UIKit.Hex("FFD84A"); selNum[picked].GetComponentInChildren<Text>().color = dark;
            var mid = new Vector2(540f, selCard[picked].anchoredPosition.y);
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.45f)
            {
                float e = Mathf.SmoothStep(0f, 1f, t);
                selBg.color = Color.Lerp(SelectBg, tint, e); selWall.color = Color.Lerp(Color.white, tint, e);
                selCard[picked].localScale = Vector3.one * (1f + 0.08f * e);
                selCard[picked].anchoredPosition = Vector2.Lerp(home[picked], mid, e);
                for (int k = 0; k < n; k++) if (k != picked) selCard[k].GetComponent<CanvasGroup>().alpha = 1f - 0.7f * e;
                yield return null;
            }
            yield return Wait(0.35f);
            nowWays.Add(labels[Mathf.Min(picked, labels.Length - 1)]);   // found once this episode is played to its end
            Goto(labels[Mathf.Min(picked, labels.Length - 1)]);
        }

        /// <summary>Whose story this is, set by where the story starts (not by who spoke last: Miss Cathy has one line in
        /// Uncle Chen's story, and she must not show up on his choice or end screen).</summary>
        void FocusFor(string label)
        {
            if (label.StartsWith("chen") || label == "chapter1" || label == "call") storyFocus = "chen";
            else if (label.StartsWith("cat_")) storyFocus = "snow";
            else if (label.StartsWith("austin_part")) storyFocus = "austin";
            else if (label.StartsWith("lin")) storyFocus = "lin";
        }

        static string FocusOf(string who)
        {
            switch (who) { case "C": return "chen"; case "A": return "austin"; case "K": case "L": return "cathy"; case "N": return "snow"; case "G": return "lin"; default: return null; }
        }

        void ShowChoiceFace()
        {
            Texture tex = null; Rect uv = new Rect(0, 0, 1, 1);
            if (stageView != null && stageView.Picture(storyFocus, out tex, out uv)) { } // just as they look in the scene
            else if (storyFocus == "chen" && uncleChen != null) { tex = uncleChen; uv = uncleChenCrop; }
            else if (stageLib != null)
                foreach (var e in stageLib.Group("char", storyFocus)) if (e.texture != null) { tex = e.texture; uv = e.crop; break; }
            selPic.texture = tex; selPic.uvRect = uv; selPic.enabled = tex != null;
            if (tex != null) selFit.aspectRatio = tex.width * uv.width / Mathf.Max(1f, tex.height * uv.height);
            // a person stands behind the cabinet; the cat sits on top of it
            bool cat = tex != null && selFit.aspectRatio > 0.62f;
            if (cat) UIKit.Place((RectTransform)selPic.transform.parent, 240, 385, 600, 420); else UIKit.Place((RectTransform)selPic.transform.parent, 90, 335, 900, 1300);
        }

        RawImage endPic; AspectRatioFitter endFit;

        /// <summary>The end screen shows the person of this story (their "default" picture), not always Uncle Chen.</summary>
        void ShowEndFace()
        {
            Texture tex = null; Rect uv = new Rect(0, 0, 1, 1);
            string who = string.IsNullOrEmpty(storyFocus) ? "chen" : storyFocus == "snow" ? "cathy" : storyFocus;
            if (stageLib != null)
            {
                foreach (var e in stageLib.Group("char", who))
                    if (e.texture != null && (tex == null || e.layer.EndsWith("@default"))) { tex = e.texture; uv = e.crop; }
            }
            if (tex == null && who == "chen" && uncleChen != null) { tex = uncleChen; uv = uncleChenCrop; }
            if (tex == null && stageView != null) stageView.Picture(who, out tex, out uv);
            endPic.texture = tex; endPic.uvRect = uv; endPic.enabled = tex != null;
            if (tex != null) endFit.aspectRatio = tex.width * uv.width / Mathf.Max(1f, tex.height * uv.height);
        }

        IEnumerator DoEnd(Beat b)
        {
            if (exhibition) { yield return DoEndExhibit(b); yield break; }
            ShowEndFace();
            ShelfDecor.ChaptersDone++;   // the store gets new stock on its shelves
            endTag.text = "ENDING " + b.num;
            endTx.text = b.text;
            endAgain.text = "TRY THE OTHER CHOICE";
            endRestart.text = hubReturn >= 0 ? "BACK TO THE STORE" : "START OVER";
            endPick = 0;
            Show(Scr.End);
            while (endPick == 0) yield return null;
            if (endPick == 1 && lastChoiceAt >= 0) { jump = lastChoiceAt; ended = false; } // back to this story's last choice
            else if (endPick == 1)
            {
                Goto("effort");
                if (jump < 0) SceneManager.LoadScene(gameObject.scene.name);
                ended = false;
            }
            else if (hubReturn >= 0)
            {
                yield return RestockAfterStory();
                jump = hubReturn; ended = false;
            }
            else SceneManager.LoadScene(gameObject.scene.name);
        }

        int restocksAfter;

        /// <summary>A character's story is over: the customers bought everything, so before the store opens again
        /// the player fills the shelves (and the next time the cabinet behind the counter, taking turns).</summary>
        IEnumerator RestockAfterStory()
        {
            var g = restocksAfter % 2 == 0 ? restock : restockCabinet;
            restocksAfter++;
            g.Empty();
            yield return PlayRestock(g, "after");
        }

        IEnumerator PlayRestock(RestockGame g, string mode)
        {
            Show(Scr.Stock);
            // the cabinet is the same game with its own wall, boards and products, shown in the shelves' place
            var other = g == restock ? restockCabinet : restock;
            other.root.SetActive(false);
            g.root.transform.SetSiblingIndex(other.root.transform.GetSiblingIndex());
            g.root.SetActive(true);
            yield return g.Run(mode);
            if (g == restockCabinet) { g.root.SetActive(false); restock.root.SetActive(true); }
        }

        /// <summary>Loads the 2.5D cinematic scene Cine_key next to the story, shows its camera on the cinematic screen and waits for its Timeline (tap skips).</summary>
        IEnumerator PlayCinematic(string key)
        {
            if (fade.color.a < 0.99f) yield return Fade(1f, 0.4f);
            Show(Scr.Cine);
            cineCap.text = "";
            string sceneName = CinematicDirector.ScenePrefix + key;
            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                cineImg.texture = null; cineImg.color = new Color(0.13f, 0.1f, 0.17f, 1f); cineFit.aspectRatio = 0.5625f;
                cinePlace.text = "CINEMATIC SCENE: " + sceneName + "\n<size=30>Run Story in Stock > Cinematic > Add Cinematic Scenes To Build</size>";
                yield return Fade(0f, 0.4f);
                yield return WaitAdvance(3f);
                yield break;
            }
            cinePlace.text = "";
            var before = SceneManager.GetActiveScene();
            var load = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
            while (!load.isDone) yield return null;
            var scene = SceneManager.GetSceneByName(sceneName);
            SceneManager.SetActiveScene(scene); // use the cinematic's own ambient light while it plays
            var director = CinematicDirector.Find(scene);
            RenderTexture rt = null;
            if (director != null)
            {
                rt = new RenderTexture(director.width, director.height, 24) { antiAliasing = 4 }; // smooth edges
                director.PlayInto(rt);
                cineImg.texture = rt; cineImg.color = Color.white; cineFit.aspectRatio = director.width / (float)director.height;
                yield return Fade(0f, 0.4f);
                skip = false;
                while (!director.Done && !skip)
                {
                    director.SetPaused(Paused);
                    director.SetSpeed(PlaySpeed);
                    cineCap.text = director.caption;
                    cineCap.color = new Color(1f, 1f, 1f, director.captionAlpha);
                    yield return null;
                }
                skip = false;
                yield return Fade(1f, 0.5f);
                director.Stop();
            }
            else Debug.LogError("[StoryInStock] " + sceneName + " has no CinematicDirector.");
            cineCap.text = ""; cineCap.color = Color.white; cineImg.texture = null;
            if (before.IsValid()) SceneManager.SetActiveScene(before);
            var unload = SceneManager.UnloadSceneAsync(scene);
            while (unload != null && !unload.isDone) yield return null;
            if (rt != null) { rt.Release(); Destroy(rt); }
        }

        IEnumerator PlayVideo(string key)
        {
            if (fade.color.a < 0.99f) yield return Fade(1f, 0.4f);
            Show(Scr.Cine);
            var clip = Resources.Load<VideoClip>("Cinematics/" + key);
            cineCap.text = "";
            yield return Fade(0f, 0.4f);
            if (clip == null)
            {
                cineImg.texture = null; cineImg.color = new Color(0.13f, 0.1f, 0.17f, 1f); cineFit.aspectRatio = 0.5625f;
                cinePlace.text = "VIDEO: " + key + "\n<size=30>Add a clip named \"" + key + "\" to Assets/Resources/Cinematics</size>";
                yield return WaitAdvance(3f);
                yield break;
            }
            cinePlace.text = "";
            var rt = new RenderTexture((int)clip.width, (int)clip.height, 0);
            vp.source = VideoSource.VideoClip; vp.clip = clip;
            vp.renderMode = VideoRenderMode.RenderTexture; vp.targetTexture = rt;
            vp.Prepare();
            while (!vp.isPrepared) yield return null;
            cineImg.texture = rt; cineImg.color = Color.white; cineFit.aspectRatio = (float)clip.width / clip.height;
            vp.playbackSpeed = PlaySpeed;
            vp.Play();
            skip = false;
            float elapsed = 0f, len = (float)clip.length;
            while (elapsed < len + 0.2f && !skip)
            {
                if (Paused) { if (vp.isPlaying) vp.Pause(); }
                else { if (!vp.isPlaying) vp.Play(); elapsed += Time.unscaledDeltaTime; }
                yield return null;
            }
            skip = false;
            vp.Stop(); rt.Release(); Destroy(rt);
        }
    }
}

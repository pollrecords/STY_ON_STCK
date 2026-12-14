using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace StoryInStock
{
    /// <summary>Calls back when held down for a few seconds (the staff's hidden delete on the memory wall).</summary>
    public class LongPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public float seconds = 3f;
        public System.Action onLong;
        float downAt = -1f;
        public void OnPointerDown(PointerEventData e) { downAt = Time.unscaledTime; }
        public void OnPointerUp(PointerEventData e) { downAt = -1f; }
        public void OnPointerExit(PointerEventData e) { downAt = -1f; }
        void Update()
        {
            if (downAt < 0f || Time.unscaledTime - downAt < seconds) return;
            downAt = -1f;
            if (onLong != null) onLong();
        }
    }

    /// <summary>
    /// The exhibition version: one phone, one visitor (or a small group) at a time, no servers.
    /// Title screen (tap to start) -> reach up for the HELP WANTED notice -> pick a customer -> their story, told like the
    /// AI story videos (a narrator, a headline, highlighted words, stings) with phone gestures (give, take, hold steady,
    /// reach up; each with a big button instead) -> the keepsake card (save to Photos, share to LINE) -> the visitor's own
    /// question (record an answer for the memory wall) -> back to the title screen. Nothing else is kept between visitors.
    /// Idle for a minute: back to the title screen. Staff: tap the top middle of the screen 5 times (or F12) to reset.
    /// </summary>
    public partial class StoryGame
    {
        [Header("Exhibition")]
        [Tooltip("Start at the exhibition's title screen (@label exhibit) instead of the full game (@label intro).")]
        public bool exhibition = true;
        /// <summary>Seconds without a touch, a movement or the story moving on before the game goes back to the title screen.</summary>
        public static float IdleSeconds = 60f;
        /// <summary>Gestures: how strong a movement must be (m/s2) and how fast it fills the bar.</summary>
        public static float PushFloor = 1.2f, PushGain = 1.1f, LiftFloor = 0.7f, LiftGain = 1.6f;
        /// <summary>Holding steady: more movement (m/s2) or turning (rad/s) than this is "too shaky".</summary>
        public static float HoldShake = 2.0f, HoldTurn = 1.3f;
        /// <summary>The longest voice answer, in seconds.</summary>
        public static int MaxRecord = 30;

        // ---------- one visitor ----------
        string headline = "", question = "", nextChapter = "", visitorWho = "chen";
        int episodeNum;
        string[] keepsake = { "", "", "" };
        bool attractOn, startPressed, wallPressed;
        float lastInput; int lastBeatSeen = -1;
        int staffTaps; float staffTapAt;
        byte[] keepPng;

        // ---------- screens ----------
        RectTransform cardBody; Image cardBg;
        GameObject attractRoot; Text attractTap, attractWallTx;
        GameObject headlineRoot; Image headlineBox; Text headlineText; CanvasGroup headlineGroup;
        float headlineT;
        /// <summary>Seconds the headline stays at the top of a chapter (then it fades: close-ups need the room).</summary>
        public static float HeadlineSeconds = 14f;
        GameObject holdRoot; Text holdText; Image holdFill;
        bool holdOn, holdShaky, holdPausedVoice; float holdProg, holdTotal = 1f, shakyFor;
        GameObject gestRoot; Text gestText; Image gestFill; RectTransform gestPhone; Button gestBtn; Text gestBtnTx;
        bool gestPressed;

        static readonly Color Night = new Color(0.17f, 0.13f, 0.2f, 1f);
        static readonly Color Warm = new Color(0.96f, 0.91f, 0.85f, 1f);
        static readonly Color LineGreen = new Color(0.024f, 0.78f, 0.333f, 1f);

        // ======================================================== building
        void BuildExhibit()
        {
            // a full screen for the cards (pick a customer, pass the phone, keepsake, question, memory wall)
            cardBg = UIKit.Box("Card", stage, Warm, false);
            UIKit.Stretch(cardBg.rectTransform);
            screens[Scr.Card] = cardBg.gameObject;
            cardBody = UIKit.Node("Body", cardBg.transform); UIKit.Stretch(cardBody);

            var talk = screens[Scr.Talk].transform;

            // the headline at the top, like the title on an AI story video
            headlineBox = UIKit.Box("Headline", talk, new Color(0.06f, 0.04f, 0.08f, 0.72f));
            headlineBox.raycastTarget = false;
            headlineRoot = headlineBox.gameObject;
            headlineGroup = headlineRoot.AddComponent<CanvasGroup>(); headlineGroup.blocksRaycasts = false;
            headlineText = UIKit.Label(headlineBox.transform, "T", "", 46, Color.white, FontStyle.Bold, TextAnchor.MiddleCenter, true);
            UIKit.Stretch(headlineText.rectTransform);
            headlineText.rectTransform.offsetMin = new Vector2(26, 10); headlineText.rectTransform.offsetMax = new Vector2(-26, -10);
            headlineRoot.SetActive(false);

            // the recording bar (@hold): fills while the phone is held steady
            var hb = UIKit.Box("Hold", talk, new Color(0.06f, 0.04f, 0.08f, 0.72f)); hb.raycastTarget = false;
            holdRoot = hb.gameObject;
            holdText = UIKit.Label(hb.transform, "T", "", 34, Color.white, FontStyle.Bold, TextAnchor.MiddleLeft, true);
            UIKit.Place(holdText.rectTransform, 22, 4, 660, 52);
            var track = UIKit.Box("Track", hb.transform, new Color(1f, 1f, 1f, 0.2f)); UIKit.Place(track.rectTransform, 22, 58, 656, 18); track.raycastTarget = false;
            holdFill = UIKit.Box("Fill", track.transform, UIKit.Alarm, false); UIKit.Stretch(holdFill.rectTransform); holdFill.raycastTarget = false;
            SetBar(holdFill, 0f);
            holdRoot.SetActive(false);

            // the title screen over the poster board
            var ar = UIKit.Node("Attract", talk); UIKit.Stretch(ar); attractRoot = ar.gameObject;
            var veil = UIKit.Box("Veil", ar, new Color(0.05f, 0.03f, 0.08f, 0.45f), false); UIKit.Stretch(veil.rectTransform);
            var start = veil.gameObject.AddComponent<Button>(); start.targetGraphic = veil;
            start.onClick.AddListener(delegate { startPressed = true; });
            var title = UIKit.Label(ar, "Title", "STORY\nIN STOCK", 150, Color.white, FontStyle.Bold);
            UIKit.Place(title.rectTransform, 0, 430, 1080, 380);
            Outline(title, 5f);
            var sub = UIKit.Label(ar, "Sub", "Little stories from a corner store", 48, UIKit.Cream, FontStyle.Bold);
            UIKit.Place(sub.rectTransform, 40, 830, 1000, 80); Outline(sub, 3f);
            attractTap = UIKit.Label(ar, "Tap", "TAP ANYWHERE TO START", 66, UIKit.Hex("FFD84A"), FontStyle.Bold);
            UIKit.Place(attractTap.rectTransform, 0, 1380, 1080, 100); Outline(attractTap, 4f);
            var wall = UIKit.Btn(ar, "Wall", "MEMORY WALL", new Color(1f, 1f, 1f, 0.85f), UIKit.Ink, 44);
            UIKit.Place(wall.GetComponent<RectTransform>(), 300, 1680, 480, 130);
            attractWallTx = UIKit.LabelOf(wall);
            wall.onClick.AddListener(delegate { wallPressed = true; });
            attractRoot.SetActive(false);

            // the gesture card: what to do, a little phone showing the movement, a bar, and the big button instead
            var gr = UIKit.Node("Gesture", stage); UIKit.Stretch(gr); gestRoot = gr.gameObject;
            var gv = UIKit.Box("Veil", gr, new Color(0f, 0f, 0f, 0.3f), false); UIKit.Stretch(gv.rectTransform);
            var panel = UIKit.Box("Panel", gr, new Color(Night.r, Night.g, Night.b, 0.93f));
            UIKit.Place(panel.rectTransform, 50, 930, 980, 900);
            gestText = UIKit.Label(panel.transform, "T", "", 54, Color.white, FontStyle.Bold, TextAnchor.MiddleCenter, true);
            UIKit.Place(gestText.rectTransform, 40, 24, 900, 220);
            var ph = UIKit.Node("PhoneArea", panel.transform); UIKit.Place(ph, 340, 250, 300, 330);
            var phone = UIKit.Box("Phone", ph, UIKit.Hex("E9E2F5"));
            gestPhone = phone.rectTransform;
            gestPhone.anchorMin = gestPhone.anchorMax = gestPhone.pivot = new Vector2(0.5f, 0.5f);
            gestPhone.sizeDelta = new Vector2(130, 230); gestPhone.anchoredPosition = Vector2.zero; phone.raycastTarget = false;
            var scr = UIKit.Box("Screen", phone.transform, UIKit.Plum); UIKit.Stretch(scr.rectTransform);
            scr.rectTransform.offsetMin = new Vector2(12, 26); scr.rectTransform.offsetMax = new Vector2(-12, -26); scr.raycastTarget = false;
            var bar = UIKit.Box("Bar", panel.transform, new Color(1f, 1f, 1f, 0.18f)); UIKit.Place(bar.rectTransform, 90, 600, 800, 28); bar.raycastTarget = false;
            gestFill = UIKit.Box("Fill", bar.transform, UIKit.Hex("FFD84A"), false); UIKit.Stretch(gestFill.rectTransform); gestFill.raycastTarget = false;
            SetBar(gestFill, 0f);
            gestBtn = UIKit.Btn(panel.transform, "Instead", "DONE", UIKit.Leaf, Color.white, 54);
            UIKit.Place(gestBtn.GetComponent<RectTransform>(), 90, 670, 800, 190);
            gestBtnTx = UIKit.LabelOf(gestBtn);
            gestBtn.onClick.AddListener(delegate { gestPressed = true; });
            gestRoot.SetActive(false);
        }

        /// <summary>A bar filled from the left: 0..1 of its track.</summary>
        static void SetBar(Image fill, float part)
        {
            var r = fill.rectTransform;
            r.anchorMin = Vector2.zero; r.anchorMax = new Vector2(Mathf.Clamp01(part), 1f);
            r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
        }

        static void Outline(Text t, float d)
        {
            var o = t.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0.05f, 0.03f, 0.07f, 0.85f); o.effectDistance = new Vector2(d, -d);
        }

        /// <summary>The headline, the IN LINE / RECORDING badge and the recording bar, one under the other at the top.</summary>
        void LayoutTop()
        {
            float y = 230f;
            bool on = headline.Length > 0 && headlineT < HeadlineSeconds + 1f;
            headlineRoot.SetActive(on);
            if (on)
            {
                headlineText.text = Caption.Styled(headline, 1f, Highlight);
                UIKit.Place(headlineBox.rectTransform, 40, 215, 1000, 120);
                float h = Mathf.Clamp(headlineText.preferredHeight + 30f, 90f, 260f);
                UIKit.Place(headlineBox.rectTransform, 40, 215, 1000, h);
                y = 215f + h + 16f;
            }
            UIKit.Place(badgeImg.rectTransform, 29, y, 300, 86);
            UIKit.Place((RectTransform)holdRoot.transform, 345, y - 4, 700, 92);
        }

        // ======================================================== running
        /// <summary>The game starts at the title screen: wake the motion sensors and ask for the microphone now (staff set up).</summary>
        void ExhibitStart()
        {
            Motion.Begin();
            lastInput = Time.unscaledTime;
            // the pause menu has no candy in the exhibition: PLAY and EXIT only
            var candy = pauseRoot.transform.Find("CANDY");
            if (candy != null)
            {
                candy.gameObject.SetActive(false);
                var exit = pauseRoot.transform.Find("EXIT");
                if (exit != null) UIKit.Place((RectTransform)exit, 168, 855, 745, 209);
            }
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))
                UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone);
#endif
        }

        IEnumerator ExecExhibit(Beat b)
        {
            switch (b.kind)
            {
                case BK.Reset: ResetVisitor(); break;
                case BK.Attract: yield return DoAttract(); break;
                case BK.Pick: yield return DoPick(b); break;
                case BK.Gesture: yield return DoGesture(b); break;
                case BK.Hold: DoHold(b); break;
                case BK.Headline: headline = b.text == "off" ? "" : b.text; headlineT = 0f; LayoutTop(); break;
                case BK.Keepsake: keepsake = b.options; break;
                case BK.Question: question = b.text; break;
                case BK.Pass: yield return DoPass(b); break;
                case BK.Sting: Sting(b.key); break;
                case BK.Next: nextChapter = b.key; break;
                case BK.Episode: episodeNum = Mathf.RoundToInt(b.num); break;
                case BK.Tbc: yield return DoTbc(b); break;
                case BK.IfExhibit: if (exhibition) Goto(b.key); break;
            }
        }

        /// <summary>A new visitor: nothing from the last one is kept (except the memory wall, which they agreed to).</summary>
        void ResetVisitor()
        {
            ExhibitAbort();
            voice.Stop(); guide.Stop(); tunes.StopMusic(); tunes.StopAmbience(); tunes.Hush = 1f;
            chapterStep.Clear(); recallTries.Clear(); resumeAt.Clear(); currentCustomer = ""; episodeNum = 0;
            if (hub != null) foreach (var c in hub.characters) c.done = false;
            lastChoiceAt = -1; hubReturn = -1; endPick = 0;
            headline = ""; question = ""; nextChapter = ""; visitorWho = "chen"; storyFocus = "chen";
            keepsake = new[] { "", "", "" };
            earned.Clear(); keepOpen = ""; newKeepsake = ""; endingNote = ""; RefreshKeepsakes();
            keepPng = null; Gallery.Forget();
            Paused = false; pauseRoot.SetActive(false); cornerGo.SetActive(true); SetCorner(Corner.Pause);
            PlaySpeed = 1f; speedTxt.text = "1x"; voice.pitch = 1f; SpeedArt();
            if (textLvl != 0) { textLvl = 0; UIKit.TextScale = 1f; aTxt.text = "A+"; TextArt(); UIKit.ApplyScale(stage.root); }
            voiceOver = true; RefreshVoice();
            ShowProp("off"); badgeImg.gameObject.SetActive(false);
            if (stageView != null) stageView.ResetAll();
            LayoutTop();
            lastInput = Time.unscaledTime;
        }

        /// <summary>Puts away the exhibition's overlays (the story jumped somewhere else).</summary>
        void ExhibitAbort()
        {
            attractOn = false;
            if (attractRoot != null) attractRoot.SetActive(false);
            if (gestRoot != null) gestRoot.SetActive(false);
            holdOn = false; holdShaky = false; holdPausedVoice = false;
            if (holdRoot != null) holdRoot.SetActive(false);
            if (hud != null) hud.SetActive(true);
            if (Microphone.IsRecording(null)) Microphone.End(null);
        }

        // ---------- idle and staff reset ----------
        void ExhibitUpdate()
        {
            if (!exhibition || script == null || stage == null) return;
            float now = Time.unscaledTime, dt = Time.unscaledDeltaTime;
            var pointer = UnityEngine.InputSystem.Pointer.current;
            if (pointer != null && pointer.press.wasPressedThisFrame) { lastInput = now; StaffTap(pointer.position.ReadValue()); }
            if (beatIndex != lastBeatSeen) { lastBeatSeen = beatIndex; lastInput = now; }
            if (Motion.Available && Motion.LinearAcceleration.magnitude > 1.5f) lastInput = now;
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.anyKey.wasPressedThisFrame) lastInput = now;
            if (kb != null && kb.f12Key.wasPressedThisFrame) { StaffReset(); return; }
            if (!attractOn && now - lastInput > IdleSeconds && script.labels.ContainsKey("exhibit"))
            {
                lastInput = now;
                Debug.Log("[StoryInStock] No one for " + IdleSeconds + " s: back to the title screen.");
                JumpTo("exhibit");
                return;
            }

            // the headline: on top for the hook, then it fades away and the badge moves back up
            if (headline.Length > 0 && headlineRoot.activeSelf)
            {
                if (current == Scr.Talk && !Paused) headlineT += dt;
                headlineGroup.alpha = Mathf.Clamp01(HeadlineSeconds + 1f - headlineT);
                if (headlineT >= HeadlineSeconds + 1f) LayoutTop();
            }

            // holding steady (@hold): the lines wait while the phone shakes
            if (holdOn)
            {
                bool calm = !Motion.Available || (Motion.LinearAcceleration.magnitude < HoldShake && Motion.AngularVelocity.magnitude < HoldTurn);
                shakyFor = calm ? shakyFor - dt : 0.6f;
                holdShaky = shakyFor > 0f;
                if (!holdShaky && !Paused) holdProg += dt * PlaySpeed;
                SetBar(holdFill, Mathf.Min(0.97f, holdProg / Mathf.Max(1f, holdTotal)));
                holdFill.color = holdShaky ? UIKit.Orange : UIKit.Alarm;
                holdText.text = holdShaky ? "TOO SHAKY! Hold the phone still..." : "<color=#FF6B57>●</color> RECORDING   hold the phone steady";
                if (holdShaky && voice.isPlaying) { voice.Pause(); holdPausedVoice = true; }
                else if (!holdShaky && holdPausedVoice && !Paused) { voice.UnPause(); holdPausedVoice = false; }
            }
        }

        void StaffTap(Vector2 screen)
        {
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(stage, screen, null, out local)) return;
            float x = local.x + 540f, y = 960f - local.y;
            if (y > 140f || x < 380f || x > 700f) return;
            float now = Time.unscaledTime;
            if (now - staffTapAt > 3f) { staffTaps = 0; staffTapAt = now; }
            if (++staffTaps >= 5) { staffTaps = 0; StaffReset(); }
        }

        void StaffReset()
        {
            if (!script.labels.ContainsKey("exhibit")) return;
            Debug.Log("[StoryInStock] Staff reset.");
            JumpTo("exhibit");
            Toast("Reset for the next visitor", 1.6f);
        }

        // ---------- title screen ----------
        IEnumerator DoAttract()
        {
            if (current != Scr.Talk) Show(Scr.Talk);
            ClearSubtitle();
            attractOn = true; startPressed = false; wallPressed = false;
            hud.SetActive(false); cornerGo.SetActive(false);
            attractRoot.SetActive(true); attractRoot.transform.SetAsLastSibling();
            if (fade.color.a > 0.01f) yield return Fade(0f, 0.5f);
            while (!startPressed && !testPress)
            {
                int n = MemoryFiles().Length;
                attractWallTx.text = n > 0 ? "MEMORY WALL (" + n + ")" : "MEMORY WALL";
                attractTap.color = new Color(1f, 0.85f, 0.29f, 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 2.2f)));
                if (wallPressed)
                {
                    wallPressed = false;
                    attractRoot.SetActive(false);
                    yield return DoWall();
                    Show(Scr.Talk); ClearSubtitle();
                    attractRoot.SetActive(true);
                }
                yield return null;
            }
            testPress = false;
            attractRoot.SetActive(false);
            attractOn = false;
            hud.SetActive(true); cornerGo.SetActive(true); SetCorner(Corner.Pause);
            Motion.Begin();
            Motion.Buzz(60); Tone(660f, 990f, 0.2f, 0.05f);
            lastInput = Time.unscaledTime;
        }

        // ---------- pick a customer ----------
        /// <summary>The short phrase shown over each customer in the store, by their story's first label.</summary>
        readonly Dictionary<string, string> pickTitles = new Dictionary<string, string>();

        /// <summary>The episode number this customer would play next (0 when the script gives none).</summary>
        int HubEpisode(HubCharacter who)
        {
            if (who == null || string.IsNullOrEmpty(who.storyLabel)) return 0;
            int step; bool resumed; int at;
            if (!script.labels.TryGetValue(NextLabel(who, out step, out resumed), out at)) return 0;
            for (int k = at; k < script.beats.Count && k < at + 80; k++)
            {
                var b = script.beats[k];
                if (b.kind == BK.Episode) return Mathf.RoundToInt(b.num);
                if (b.kind == BK.Tbc || b.kind == BK.End || b.kind == BK.Choice || b.kind == BK.Pick) break;
            }
            return 0;
        }

        /// <summary>"@tbc label | teaser": the episode ends on a cliffhanger. Back to the store; tapping the same customer
        /// again carries on at label.</summary>
        IEnumerator DoTbc(Beat b)
        {
            ClearSubtitle();
            if (currentCustomer.Length > 0) resumeAt[currentCustomer] = b.key;
            if (hub != null) foreach (var c in hub.characters) if (c.displayName == currentCustomer) c.done = false;   // they come back for the rest
            voice.Stop();
            Sting("twist");
            var body = CardScreen(UIKit.Hex("2B2233"));
            if (episodeNum > 0) CardText(body, "END OF EPISODE " + episodeNum, 44, new Color(1f, 1f, 1f, 0.7f), 0, 380, 1080, 80, FontStyle.Bold);
            var big = CardText(body, "TO BE CONTINUED...", 96, Color.white, 40, 480, 1000, 260, FontStyle.Bold);
            Outline(big, 3f);
            if (b.text.Length > 0)
            {
                var teaser = CardText(body, b.text, 54, Color.white, 90, 800, 900, 280, FontStyle.Italic);
                teaser.text = Caption.Styled(b.text, 1f, Highlight); Dialogue(teaser);
            }
            CardText(body, "Tap " + (currentCustomer.Length > 0 ? currentCustomer : "them") + " in the store again to find out.", 40, new Color(1f, 1f, 1f, 0.75f), 90, 1120, 900, 140, FontStyle.Normal);
            bool go = false;
            CardButton(body, "BACK TO THE STORE", Color.white, UIKit.Ink, 140, 1460, 800, 200, delegate { go = true; });
            if (fade.color.a > 0.01f) yield return Fade(0f, 0.4f);
            testPress = false;
            Motion.Buzz(120);
            while (!go && !testPress) yield return null;
            testPress = false;
            yield return Fade(1f, 0.4f);
            Goto(StoreLabel());
        }

        /// <summary>Where "back to the store" goes: the exhibition's store (no title screen), else the game's @hub.</summary>
        string StoreLabel()
        {
            return exhibition && script.labels.ContainsKey("exhibit_store") ? "exhibit_store" : "store";
        }

        /// <summary>Does anyone in the store still have a story (or the rest of one) to tell?</summary>
        bool StoriesLeft()
        {
            if (hub == null) return false;
            foreach (var c in hub.characters) if (c.CanTalk) return true;
            return false;
        }

        IEnumerator DoPick(Beat b)
        {
            testPress = false;
            if (Application.CanStreamedLevelBeLoaded(StoreHub.ScenePrefix + "store"))
            {
                // the store front: tap the customer whose phrase you want to hear
                pickTitles.Clear();
                int m = Mathf.Min(b.labels.Length, b.options.Length);
                for (int k = 0; k < m; k++) pickTitles[b.labels[k]] = b.options[k];
                yield return DoHub("store");
                string first = hub != null && hub.picked != null ? hub.picked.storyLabel.Split(',')[0].Trim() : "";
                var whoList = b.key.Split(',');
                for (int k = 0; k < Mathf.Min(whoList.Length, b.labels.Length); k++)
                    if (b.labels[k] == first) visitorWho = whoList[k];
                yield break;
            }
            var who = b.key.Split(',');
            int n = Mathf.Min(who.Length, Mathf.Min(b.labels.Length, b.options.Length));
            var body = CardScreen(Warm);
            CardText(body, "WHO COMES IN TODAY?", 74, UIKit.Ink, 0, 240, 1080, 110, FontStyle.Bold);
            CardText(body, "Tap a story", 42, UIKit.Hex("6E6259"), 0, 350, 1080, 64, FontStyle.Normal);
            int chosen = -1;
            float top = 440f, h = Mathf.Min(440f, (1880f - top) / Mathf.Max(1, n) - 30f);
            for (int k = 0; k < n; k++)
            {
                int idx = k;
                var card = UIKit.Btn(body, "Story" + k, "", Color.white, UIKit.Ink, 10);
                UIKit.Place(card.GetComponent<RectTransform>(), 60, top + k * (h + 30f), 960, h);
                card.onClick.AddListener(delegate { chosen = idx; });
                var col = StoryColor(who[k]);
                var stripe = UIKit.Box("Stripe", card.transform, col); UIKit.Place(stripe.rectTransform, 0, 0, 24, h); stripe.raycastTarget = false;
                var frame = UIKit.Node("Frame", card.transform); UIKit.Place(frame, 40, 16, 330, h - 32);
                var pn = UIKit.Node("Picture", frame); UIKit.Stretch(pn);   // the fitter fits inside its parent: the frame
                var raw = pn.gameObject.AddComponent<RawImage>(); raw.raycastTarget = false;
                var fit = pn.gameObject.AddComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                Texture tex; Rect uv;
                if (FacePicture(who[k], out tex, out uv)) { raw.texture = tex; raw.uvRect = uv; fit.aspectRatio = tex.width * uv.width / Mathf.Max(1f, tex.height * uv.height); }
                else raw.enabled = false;
                var t = UIKit.Label(card.transform, "Title", "“" + b.options[k] + "”", 48, UIKit.Ink, FontStyle.Bold, TextAnchor.MiddleLeft, true);
                UIKit.Place(t.rectTransform, 390, 20, 540, h - 130);
                t.resizeTextForBestFit = true; t.resizeTextMinSize = 32; t.resizeTextMaxSize = 48;
                var play = UIKit.Box("Play", card.transform, col); UIKit.Place(play.rectTransform, 390, h - 104, 280, 84); play.raycastTarget = false;
                var pt = UIKit.Label(play.transform, "T", "WATCH", 40, Color.white); UIKit.Stretch(pt.rectTransform);
            }
            if (fade.color.a > 0.01f) yield return Fade(0f, 0.4f);
            while (chosen < 0 && !testPress) yield return null;
            if (chosen < 0) chosen = 0;   // testing: the first story
            testPress = false;
            Motion.Buzz(60); Tone(660f, 990f, 0.15f, 0.05f);
            visitorWho = who[chosen];
            Goto(b.labels[chosen]);
        }

        static Color StoryColor(string who)
        {
            switch (who)
            {
                case "austin": return Speakers.Col("A");
                case "lin": return Speakers.Col("G");
                case "cathy": case "snow": return Speakers.Col("K");
                default: return Speakers.Col("C");
            }
        }

        /// <summary>A person's picture as they look in their story (the "default" pose).</summary>
        bool FacePicture(string who, out Texture tex, out Rect uv)
        {
            tex = null; uv = new Rect(0, 0, 1, 1);
            if (stageLib != null)
                foreach (var e in stageLib.Group("char", who))
                    if (e.texture != null && (tex == null || e.layer.EndsWith("@default"))) { tex = e.texture; uv = e.crop; }
            if (tex == null && who == "chen" && uncleChen != null) { tex = uncleChen; uv = uncleChenCrop; }
            if (tex == null && stageView != null) stageView.Picture(who, out tex, out uv);
            return tex != null;
        }

        // ---------- gestures ----------
        IEnumerator DoGesture(Beat b)
        {
            string kind = b.key;
            ClearSubtitle();
            gestText.text = Caption.Styled(b.text, 1f, Highlight);
            gestBtnTx.text = b.options != null && b.options.Length > 0 && b.options[0].Length > 0 ? b.options[0] : "DONE";
            SetBar(gestFill, 0f);
            gestPressed = false; testPress = false;
            gestRoot.SetActive(true); gestRoot.transform.SetAsLastSibling(); Raise();
            Motion.Begin();
            float prog = 0f, t = 0f;
            bool moved = false;
            while (!gestPressed && !testPress)
            {
                float dt = Time.unscaledDeltaTime;
                if (!Paused)
                {
                    t += dt;
                    if (t > 0.35f && Motion.Available)   // the first moment after waking the sensors is noisy
                    {
                        var a = Motion.LinearAcceleration; var down = Motion.Down;
                        float along = Vector3.Dot(a, down);
                        float push = kind == "reach" ? Mathf.Max(0f, -along) : (a - down * along).magnitude;
                        float floor = kind == "reach" ? LiftFloor : PushFloor, gain = kind == "reach" ? LiftGain : PushGain;
                        prog += Mathf.Max(0f, push - floor) * dt * gain;
                        prog = Mathf.Max(0f, prog - dt * 0.12f);   // a little movement fades away again
                    }
                    SetBar(gestFill, Mathf.Clamp01(prog));
                    if (prog >= 1f) { moved = true; break; }
                }
                AnimatePhone(kind, t);
                yield return null;
            }
            testPress = false;
            SetBar(gestFill, 1f);
            gestText.text = moved ? "Well done!" : gestText.text;
            Motion.Buzz(moved ? 200 : 60); Tone(660f, 990f, 0.25f, 0.06f);
            if (moved) yield return Wait(0.6f);
            gestRoot.SetActive(false);
            gestPhone.anchoredPosition = Vector2.zero; gestPhone.localScale = Vector3.one;
        }

        /// <summary>The little phone on the card shows the movement: pushed away (give), brought back (take), lifted (reach).</summary>
        void AnimatePhone(string kind, float t)
        {
            float k = (t % 1.6f) / 1.6f;
            float e = Mathf.Sin(Mathf.Clamp01(k / 0.75f) * Mathf.PI);   // out and back, then a short rest
            if (kind == "reach") { gestPhone.anchoredPosition = new Vector2(0f, e * 90f - 30f); gestPhone.localScale = Vector3.one; }
            else if (kind == "take") { gestPhone.anchoredPosition = Vector2.zero; gestPhone.localScale = Vector3.one * (0.7f + 0.3f * e); }
            else if (kind == "circle") { float w = t * 3.2f; gestPhone.anchoredPosition = new Vector2(Mathf.Cos(w), Mathf.Sin(w)) * 70f; gestPhone.localScale = Vector3.one; }   // round and round (any sideways movement counts)
            else { gestPhone.anchoredPosition = Vector2.zero; gestPhone.localScale = Vector3.one * (1f - 0.35f * e); }
        }

        // ---------- holding steady ----------
        void DoHold(Beat b)
        {
            if (b.key == "off")
            {
                holdOn = false; holdShaky = false;
                if (holdPausedVoice && !Paused) voice.UnPause();
                holdPausedVoice = false;
                SetBar(holdFill, 1f); holdFill.color = UIKit.Leaf;
                holdText.text = "Message recorded!";
                StartCoroutine(HideHoldSoon());
                return;
            }
            Motion.Begin();
            holdOn = true; holdShaky = false; shakyFor = 0f; holdProg = 0f; holdPausedVoice = false;
            holdTotal = HoldLength(beatIndex + 1);
            SetBar(holdFill, 0f);
            LayoutTop();
            holdRoot.SetActive(true);
            if (b.text.Length > 0) Toast(Caption.Plain(b.text), 3f);
        }

        IEnumerator HideHoldSoon()
        {
            yield return Wait(1.6f);
            if (!holdOn) holdRoot.SetActive(false);
        }

        /// <summary>About how long the lines up to "@hold off" take (to fill the bar).</summary>
        float HoldLength(int from)
        {
            float sum = 0f;
            for (int i = from; i < script.beats.Count; i++)
            {
                var b = script.beats[i];
                if (b.kind == BK.Hold && b.key == "off") break;
                if (b.kind == BK.Line) sum += 1.7f + b.text.Length * 0.05f;
                else if (b.kind == BK.Dir) sum += 0.8f + b.text.Length * 0.036f;
            }
            return Mathf.Max(3f, sum);
        }

        // ---------- music stings ----------
        /// <summary>A short musical hit: hook (a deep boom and a shimmer), twist (three falling low notes), moral (a soft bell chord).</summary>
        void Sting(string kind)
        {
            const int rate = 44100;
            float dur = kind == "moral" ? 2.6f : kind == "twist" ? 2f : 1.8f;
            int n = Mathf.CeilToInt(rate * dur);
            var data = new float[n];
            const float TAU = Mathf.PI * 2f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate, v = 0f;
                float attack = Mathf.Min(1f, i / (rate * 0.008f));
                if (kind == "twist")
                {
                    float[] at = { 0f, 0.32f, 0.64f }; float[] f = { 110f, 103.83f, 98f };
                    for (int k = 0; k < 3; k++)
                    {
                        float u = t - at[k]; if (u < 0f) continue;
                        float env = Mathf.Min(1f, u / 0.01f) * Mathf.Exp(-u * (k == 2 ? 1.6f : 4f));
                        v += (Mathf.Sin(TAU * f[k] * u) + 0.5f * Mathf.Sin(TAU * f[k] * 2f * u) + 0.25f * Mathf.Sin(TAU * f[k] * 3f * u)) * env * 0.42f;
                    }
                }
                else if (kind == "moral")
                {
                    float[] f = { 523.25f, 659.25f, 783.99f, 1046.5f };
                    for (int k = 0; k < f.Length; k++)
                    {
                        float u = t - k * 0.09f; if (u < 0f) continue;
                        v += Mathf.Sin(TAU * f[k] * u) * Mathf.Min(1f, u / 0.01f) * Mathf.Exp(-u * 1.4f) * 0.18f;
                    }
                }
                else
                {
                    float boom = Mathf.Sin(TAU * (50f + 30f * Mathf.Exp(-t * 8f)) * t) * Mathf.Exp(-t * 2.6f) * 0.85f;
                    float shimmer = Mathf.Sin(TAU * (900f + 500f * t) * t) * Mathf.Exp(-t * 2.2f) * 0.09f * Mathf.Min(1f, t / 0.25f);
                    v = boom + shimmer;
                }
                data[i] = Mathf.Clamp(v * attack * Mathf.Clamp01((n - i) / (rate * 0.05f)), -1f, 1f);
            }
            var clip = AudioClip.Create("sting_" + kind, n, 1, rate, false);
            clip.SetData(data, 0);
            sfx.PlayOneShot(clip, 0.8f);
            Destroy(clip, dur + 1f);
        }

        // ---------- pass the phone ----------
        IEnumerator DoPass(Beat b)
        {
            ClearSubtitle();
            var body = CardScreen(UIKit.Plum);
            CardText(body, "PASS THE PHONE", 64, new Color(1f, 1f, 1f, 0.85f), 0, 300, 1080, 100, FontStyle.Bold);
            var big = CardText(body, b.key, 92, Color.white, 60, 470, 960, 360, FontStyle.Bold);
            Outline(big, 3f);
            CardText(body, b.text, 48, Color.white, 90, 880, 900, 300, FontStyle.Normal).text = Caption.Styled(b.text, 1f, Highlight);   // yellow reads better on purple
            bool ready = false;
            CardButton(body, "READY", Color.white, UIKit.Ink, 140, 1460, 800, 200, delegate { ready = true; });
            testPress = false;
            Motion.Buzz(120);
            while (!ready && !testPress) yield return null;
            testPress = false;
            Motion.Buzz(40);
            Show(Scr.Talk);
        }

        // ---------- the end of a story ----------
        IEnumerator DoEndExhibit(Beat b)
        {
            // straight back to the store (no end screen: visitors took it for the end of the game). The chapter's
            // keepsake goes on the cabinet to the right, where it can be opened, saved and shared.
            ShelfDecor.ChaptersDone++;
            LayoutTop();
            ClearSubtitle(); voice.Stop();
            earned[visitorWho] = (string[])keepsake.Clone();
            newKeepsake = visitorWho;
            endingNote = "ENDING " + b.num + (b.text.Length > 0 ? ": " + b.text : "");
            nextChapter = "";
            yield return Fade(1f, 0.5f);
            Goto(StoreLabel()); ended = false;
        }

        // ---------- the keepsake card ----------
        // ---------- the keepsakes on the cabinet (the store's right wall) ----------
        /// <summary>The keepsakes this visitor has earned: who -> title | moral | to do.</summary>
        readonly Dictionary<string, string[]> earned = new Dictionary<string, string[]>();
        static readonly string[] KeepsakeWho = { "chen", "austin", "cathy", "lin" };
        readonly List<LayerArt> keepSlots = new List<LayerArt>();
        string keepOpen = "", newKeepsake = "", endingNote = "";

        /// <summary>One keepsake per customer on the cabinet's shelves (Resources/Keepsakes/who, or a gift box until then).</summary>
        void BuildKeepsakeShelf()
        {
            keepSlots.Clear();
            if (hub == null) return;
            Transform like = null, s1 = null, s2 = null;
            foreach (var t in hub.GetComponentsInChildren<Transform>(true))
            {
                if (t.GetComponent<LayerArt>() == null) continue;
                if (t.name == "Clock") like = t;
                else if (t.name == "Cabinet Shelf 1") s1 = t;
                else if (t.name == "Cabinet Shelf 2") s2 = t;
            }
            if (like == null || s1 == null || s2 == null) { Debug.LogWarning("[StoryInStock] No cabinet in the store for the keepsakes."); return; }
            var box = Resources.Load<Texture2D>("Keepsakes/placeholder");
            for (int i = 0; i < KeepsakeWho.Length; i++)
            {
                string who = KeepsakeWho[i];
                var shelf = i < 2 ? s1 : s2;
                var go = Instantiate(like.gameObject, like.parent);
                go.name = "KEEPSAKE - " + who;
                foreach (var c in go.GetComponents<HubClickable>()) DestroyImmediate(c);
                var art = go.GetComponent<LayerArt>();
                var own = Resources.Load<Texture2D>("Keepsakes/" + who);
                art.art = own != null ? own : box; art.crop = new Rect(0, 0, 1, 1); art.label = "";
                art.pivot = LayerArt.Pivot.Bottom; art.height = KeepsakeHeight;
                go.transform.position = new Vector3(shelf.position.x - 0.05f, shelf.position.y + KeepsakeLift, shelf.position.z + (i % 2 == 0 ? -KeepsakeSpread : KeepsakeSpread));
                var hc = go.AddComponent<HubClickable>();
                hc.leftAction = hc.rightAction = HubClickable.Action.Keepsake; hc.storyLabel = who; hc.hint = "";
                hc.EnsureCollider();
                art.Apply();
                keepSlots.Add(art);
            }
        }
        const float KeepsakeHeight = 0.3f, KeepsakeLift = 0.02f, KeepsakeSpread = 0.24f;

        /// <summary>Earned keepsakes in the customer's colour; the ones still to come are a pale grey box.</summary>
        void RefreshKeepsakes()
        {
            for (int i = 0; i < keepSlots.Count && i < KeepsakeWho.Length; i++)
            {
                var art = keepSlots[i]; if (art == null) continue;
                bool has = earned.ContainsKey(KeepsakeWho[i]);
                bool own = art.art != null && art.art.name != "placeholder";
                art.color = has ? (own ? Color.white : Color.Lerp(Color.white, StoryColor(KeepsakeWho[i]), 0.9f)) : new Color(0.42f, 0.4f, 0.39f, 1f);
                art.Apply();
            }
        }

        void TapKeepsake(string who)
        {
            if (earned.ContainsKey(who)) { keepOpen = who; Motion.Buzz(40); return; }
            string name = who == "chen" ? "Uncle Chen" : who == "austin" ? "Austin" : who == "cathy" ? "Miss Cathy" : who == "lin" ? "Mr. Lin" : who;
            Toast("Finish " + name + "'s story to get this keepsake.", 2.4f);
        }

        /// <summary>Just back from a chapter: the camera turns to the cabinet, the new keepsake hops, then back to the counter.</summary>
        IEnumerator ShowNewKeepsake()
        {
            string who = newKeepsake; newKeepsake = "";
            if (endingNote.Length > 0) { Toast(endingNote + "\nYour keepsake is on the shelf.", 4f); endingNote = ""; }
            int view = -1;
            for (int i = 0; i < hub.views.Count; i++) if (hub.views[i].name.ToLowerInvariant().Contains("cabinet")) view = i;
            int slot = System.Array.IndexOf(KeepsakeWho, who);
            if (view < 0 || slot < 0 || slot >= keepSlots.Count || keepSlots[slot] == null) yield break;
            yield return Wait(0.4f);
            hub.GoTo(view);
            yield return Wait(0.9f);
            var tr = keepSlots[slot].transform; var p = tr.position;
            Tone(880f, 1320f, 0.3f, 0.06f);
            for (float t = 0f; t < 0.7f; t += Time.unscaledDeltaTime)
            {
                tr.position = p + Vector3.up * Mathf.Sin(t / 0.7f * Mathf.PI) * 0.12f;
                yield return null;
            }
            tr.position = p;
            yield return Wait(1.6f);
            if (hub != null && hub.CurrentView == view && hubPick == null) hub.GoTo(0);
        }

        /// <summary>A keepsake tapped on the cabinet: its card (save / share), then back.</summary>
        IEnumerator OpenKeepsake(string who)
        {
            string[] k; if (!earned.TryGetValue(who, out k)) yield break;
            var oldK = keepsake; string oldWho = visitorWho;
            keepsake = k; visitorWho = who;
            yield return DoKeepsake("BACK TO THE STORE");
            keepsake = oldK; visitorWho = oldWho;
        }

        IEnumerator DoKeepsake(string doneLabel = "NEXT")
        {
            string title = keepsake[0].Length > 0 ? keepsake[0] : Caption.Plain(headline);
            string moral = keepsake.Length > 1 ? keepsake[1] : "";
            string todo = keepsake.Length > 2 ? keepsake[2] : "";
            var col = StoryColor(visitorWho);
            var body = CardScreen(Warm);
            keepPng = null; Gallery.Forget();

            var card = UIKit.Box("Keepsake", body, Color.white); card.raycastTarget = false;
            var cr = UIKit.Place(card.rectTransform, 90, 230, 900, 1240);
            var band = UIKit.Box("Band", card.transform, col); UIKit.Place(band.rectTransform, 22, 22, 856, 100); band.raycastTarget = false;
            var bt = UIKit.Label(band.transform, "T", "STORY IN STOCK   ·   " + System.DateTime.Now.ToString("d MMM yyyy", System.Globalization.CultureInfo.InvariantCulture), 36, Color.white);
            UIKit.Stretch(bt.rectTransform);
            var frame = UIKit.Node("Frame", card.transform); UIKit.Place(frame, 200, 140, 500, 520);
            // the keepsake object: Resources/Keepsakes/<who> when the art exists, a placeholder box until then
            var art = Resources.Load<Texture2D>("Keepsakes/" + visitorWho);
            if (art != null)
            {
                var pn = UIKit.Node("Picture", frame); UIKit.Stretch(pn);
                var raw = pn.gameObject.AddComponent<RawImage>(); raw.raycastTarget = false; raw.texture = art;
                var fit = pn.gameObject.AddComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                fit.aspectRatio = art.width / Mathf.Max(1f, art.height);
            }
            else
            {
                var ph = UIKit.Box("Placeholder", frame, UIKit.Hex("EFE7DA")); UIKit.Stretch(ph.rectTransform); ph.raycastTarget = false;
                var edge = ph.gameObject.AddComponent<Outline>(); edge.effectColor = UIKit.Hex("C9BBA6"); edge.effectDistance = new Vector2(4, -4);
                var pl = UIKit.Label(ph.transform, "T", "KEEPSAKE\n<size=30>picture coming soon</size>", 44, UIKit.Hex("9C8C78"), FontStyle.Bold, TextAnchor.MiddleCenter, true);
                UIKit.Stretch(pl.rectTransform); pl.supportRichText = true;
            }
            var tt = UIKit.Label(card.transform, "Title", title, 52, UIKit.Ink, FontStyle.Bold, TextAnchor.MiddleCenter, true);
            UIKit.Place(tt.rectTransform, 50, 680, 800, 150);
            tt.resizeTextForBestFit = true; tt.resizeTextMinSize = 34; tt.resizeTextMaxSize = 52;
            var mt = UIKit.Label(card.transform, "Moral", Caption.Styled(moral, 1f, "C0562B"), 46, UIKit.Hex("3A3230"), FontStyle.Italic, TextAnchor.MiddleCenter, true);
            UIKit.Place(mt.rectTransform, 60, 840, 780, 210);
            mt.resizeTextForBestFit = true; mt.resizeTextMinSize = 32; mt.resizeTextMaxSize = 46;
            if (todo.Length > 0)
            {
                var pill = UIKit.Box("Todo", card.transform, col); UIKit.Place(pill.rectTransform, 100, 1080, 700, 110); pill.raycastTarget = false;
                var pt = UIKit.Label(pill.transform, "T", todo, 38, Color.white, FontStyle.Bold, TextAnchor.MiddleCenter, true); UIKit.Stretch(pt.rectTransform);
                pt.rectTransform.offsetMin = new Vector2(20, 6); pt.rectTransform.offsetMax = new Vector2(-20, -6);
                pt.resizeTextForBestFit = true; pt.resizeTextMinSize = 26; pt.resizeTextMaxSize = 38;
            }

            int act = 0;
            CardButton(body, "SAVE PHOTO", UIKit.Plum, Color.white, 90, 1500, 440, 160, delegate { act = 1; });
            CardButton(body, "SHARE TO LINE", LineGreen, Color.white, 550, 1500, 440, 160, delegate { act = 2; });
            CardButton(body, doneLabel, Color.white, UIKit.Ink, 90, 1690, 900, 150, delegate { act = 3; });
            Sting("moral");
            testPress = false;
            while (act != 3 && !testPress)
            {
                if (act == 1 || act == 2)
                {
                    bool share = act == 2; act = 0;
                    if (keepPng == null) yield return CaptureCard(cr);
                    string msg;
                    if (!Gallery.HasSaved) { Gallery.Save(keepPng, "story_in_stock_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png", out msg); if (!share) Toast(msg, 2.6f); }
                    else if (!share) Toast("Already saved to your Photos.", 2f);
                    if (share && Gallery.HasSaved)
                    {
                        Gallery.ShareToLine(title + "\n" + Caption.Plain(moral) + (todo.Length > 0 ? "\n" + todo : ""), out msg);
                        if (msg.Length > 0) Toast(msg, 3f);
                    }
                    Motion.Buzz(60);
                }
                yield return null;
            }
            testPress = false;
        }

        /// <summary>A picture of the card, exactly as it is on screen.</summary>
        IEnumerator CaptureCard(RectTransform card)
        {
            yield return new WaitForEndOfFrame();
            var shot = ScreenCapture.CaptureScreenshotAsTexture();
            var c = new Vector3[4]; card.GetWorldCorners(c);
            int x0 = Mathf.Clamp(Mathf.RoundToInt(c[0].x), 0, shot.width - 1), y0 = Mathf.Clamp(Mathf.RoundToInt(c[0].y), 0, shot.height - 1);
            int x1 = Mathf.Clamp(Mathf.RoundToInt(c[2].x), x0 + 1, shot.width), y1 = Mathf.Clamp(Mathf.RoundToInt(c[2].y), y0 + 1, shot.height);
            var tex = new Texture2D(x1 - x0, y1 - y0, TextureFormat.RGB24, false);
            tex.SetPixels(shot.GetPixels(x0, y0, x1 - x0, y1 - y0));
            tex.Apply();
            keepPng = tex.EncodeToPNG();
            Destroy(tex); Destroy(shot);
        }

        /// <summary>For testing in the editor: the last keepsake picture, and where it was saved.</summary>
        public byte[] TestKeepsakePng { get { return keepPng; } }

        // ---------- the visitor's turn: a question, answered out loud ----------
        IEnumerator DoQuestion()
        {
            string q = question.Length > 0 ? question : "Who would you tell this story to?";
            var body = CardScreen(Warm);
            CardText(body, "YOUR TURN", 74, UIKit.Ink, 0, 240, 1080, 110, FontStyle.Bold);
            CardText(body, q, 60, UIKit.Ink, 70, 370, 940, 380, FontStyle.Bold);
            CardText(body, "Tell the people next to you, or record your answer for our Memory Wall.\nYour voice stays on this phone.", 36, UIKit.Hex("6E6259"), 90, 760, 900, 190, FontStyle.Normal);

            bool micOk = Microphone.devices != null && Microphone.devices.Length > 0;
#if UNITY_ANDROID && !UNITY_EDITOR
            micOk &= UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone);
#endif
            int act = 0;   // 1 record/stop, 2 listen, 3 delete, 4 post, 5 next
            var rec = UIKit.Btn(body, "Record", "RECORD", UIKit.Alarm, Color.white, 54);
            var recImg = rec.GetComponent<Image>(); recImg.sprite = UIKit.Circle(); recImg.type = Image.Type.Simple;
            UIKit.Place(rec.GetComponent<RectTransform>(), 365, 980, 350, 350);
            rec.onClick.AddListener(delegate { act = 1; });
            var recTx = UIKit.LabelOf(rec);
            var timeTx = CardText(body, "", 44, UIKit.Ink, 0, 1340, 1080, 70, FontStyle.Bold);
            var listen = CardButton(body, "LISTEN", UIKit.Blue, Color.white, 60, 1430, 300, 150, delegate { act = 2; });
            var del = CardButton(body, "DELETE", UIKit.Coal, Color.white, 390, 1430, 300, 150, delegate { act = 3; });
            var post = CardButton(body, "PUT ON THE WALL", UIKit.Leaf, Color.white, 720, 1430, 300, 150, delegate { act = 4; });
            var next = CardButton(body, "SKIP", Color.white, UIKit.Ink, 90, 1700, 900, 150, delegate { act = 5; });
            var nextTx = UIKit.LabelOf(next);
            if (!micOk) { rec.gameObject.SetActive(false); timeTx.text = "Tell the people next to you!"; }

            int state = 0;   // 0 nothing yet, 1 recording, 2 recorded, 3 on the wall
            AudioClip mic = null, take = null; float recT = 0f;
            testPress = false;
            while (act != 5 && !testPress)
            {
                listen.gameObject.SetActive(state == 2); del.gameObject.SetActive(state == 2); post.gameObject.SetActive(state == 2);
                nextTx.text = state == 3 ? "DONE" : "SKIP";
                if (act == 1)
                {
                    act = 0;
                    if (state == 1) { take = StopRecording(mic); mic = null; state = take != null ? 2 : 0; tunes.Hush = 1f; }
                    else if (state != 3)
                    {
                        voice.Stop();
                        mic = Microphone.Start(null, false, MaxRecord, 16000);
                        if (mic != null) { state = 1; recT = 0f; tunes.Hush = 0.1f; take = null; }
                        else Toast("The microphone is not working.", 2f);
                    }
                }
                else if (act == 2) { act = 0; if (take != null) { voice.Stop(); voice.pitch = 1f; voice.clip = take; voice.Play(); } }
                else if (act == 3) { act = 0; voice.Stop(); take = null; state = 0; timeTx.text = ""; }
                else if (act == 4)
                {
                    act = 0; voice.Stop();
                    if (take != null && SaveMemory(take, q)) { state = 3; timeTx.text = "Thank you! Your memory is on the wall."; Sting("moral"); rec.gameObject.SetActive(false); }
                    else Toast("Could not save it.", 2f);
                }
                if (state == 1)
                {
                    recT += Time.unscaledDeltaTime;
                    int left = Mathf.Max(0, MaxRecord - Mathf.FloorToInt(recT));
                    timeTx.text = "Recording...  0:" + Mathf.FloorToInt(recT).ToString("00") + "   (" + left + " s left)";
                    rec.transform.localScale = Vector3.one * (1f + 0.05f * Mathf.Sin(Time.unscaledTime * 6f));
                    recTx.text = "STOP";
                    if (recT >= MaxRecord - 0.2f) act = 1;
                    lastInput = Time.unscaledTime;   // talking is not "idle"
                }
                else
                {
                    rec.transform.localScale = Vector3.one;
                    recTx.text = state == 2 ? "AGAIN" : "RECORD";
                    if (state == 2) timeTx.text = "Recorded " + (take != null ? Mathf.RoundToInt(take.length) : 0) + " s";
                }
                yield return null;
            }
            testPress = false;
            if (Microphone.IsRecording(null)) Microphone.End(null);
            tunes.Hush = 1f; voice.Stop();
        }

        static AudioClip StopRecording(AudioClip mic)
        {
            if (mic == null) return null;
            int pos = Microphone.GetPosition(null);
            Microphone.End(null);
            if (pos <= mic.frequency / 2) return null;   // less than half a second
            var data = new float[pos * mic.channels];
            mic.GetData(data, 0);
            var clip = AudioClip.Create("memory", pos, mic.channels, mic.frequency, false);
            clip.SetData(data, 0);
            return clip;
        }

        // ---------- the memory wall (files on this phone only) ----------
        static string MemoryDir { get { return Path.Combine(Application.persistentDataPath, "memories"); } }

        static string[] MemoryFiles()
        {
            if (!Directory.Exists(MemoryDir)) return new string[0];
            var f = Directory.GetFiles(MemoryDir, "*.wav");
            System.Array.Sort(f); System.Array.Reverse(f);   // newest first (the names start with the date)
            return f;
        }

        bool SaveMemory(AudioClip clip, string q)
        {
            try
            {
                Directory.CreateDirectory(MemoryDir);
                string name = "mem_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss");
                File.WriteAllBytes(Path.Combine(MemoryDir, name + ".wav"), Wav(clip));
                File.WriteAllText(Path.Combine(MemoryDir, name + ".txt"), visitorWho + "\n" + q + "\n" + System.DateTime.Now.ToString("HH:mm"));
                return true;
            }
            catch (System.Exception e) { Debug.LogWarning("[StoryInStock] Memory: " + e.Message); return false; }
        }

        static byte[] Wav(AudioClip clip)
        {
            var data = new float[clip.samples * clip.channels];
            clip.GetData(data, 0);
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                int bytes = data.Length * 2;
                w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes);
                w.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
                w.Write(System.Text.Encoding.ASCII.GetBytes("fmt ")); w.Write(16); w.Write((short)1); w.Write((short)clip.channels);
                w.Write(clip.frequency); w.Write(clip.frequency * clip.channels * 2); w.Write((short)(clip.channels * 2)); w.Write((short)16);
                w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(bytes);
                foreach (var v in data) w.Write((short)Mathf.RoundToInt(Mathf.Clamp(v, -1f, 1f) * 32767f));
                w.Flush();
                return ms.ToArray();
            }
        }

        static AudioClip LoadWav(string path)
        {
            try
            {
                var b = File.ReadAllBytes(path);
                int ch = System.BitConverter.ToInt16(b, 22), rate = System.BitConverter.ToInt32(b, 24);
                int p = 12, dataAt = -1, len = 0;
                while (p + 8 <= b.Length)
                {
                    string id = System.Text.Encoding.ASCII.GetString(b, p, 4); int size = System.BitConverter.ToInt32(b, p + 4);
                    if (id == "data") { dataAt = p + 8; len = Mathf.Min(size, b.Length - dataAt); break; }
                    p += 8 + size;
                }
                if (dataAt < 0 || ch < 1) return null;
                int n = len / 2;
                var data = new float[n];
                for (int i = 0; i < n; i++) data[i] = System.BitConverter.ToInt16(b, dataAt + i * 2) / 32768f;
                var clip = AudioClip.Create(Path.GetFileNameWithoutExtension(path), n / ch, ch, rate, false);
                clip.SetData(data, 0);
                return clip;
            }
            catch { return null; }
        }

        IEnumerator DoWall()
        {
            bool back = false, rebuild = true;
            testPress = false;
            while (!back && !testPress)
            {
                if (rebuild)
                {
                    rebuild = false;
                    var body = CardScreen(Night);
                    CardText(body, "MEMORY WALL", 80, Color.white, 0, 240, 1080, 110, FontStyle.Bold);
                    CardText(body, "Voices from visitors. Tap one to listen.", 40, new Color(1f, 1f, 1f, 0.75f), 0, 350, 1080, 64, FontStyle.Normal);
                    var files = MemoryFiles();
                    if (files.Length == 0) CardText(body, "No memories yet.\nBe the first!", 56, Color.white, 0, 800, 1080, 200, FontStyle.Bold);
                    for (int i = 0; i < Mathf.Min(8, files.Length); i++)
                    {
                        string wav = files[i];
                        string who = "", q = "", at = "";
                        string meta = Path.ChangeExtension(wav, ".txt");
                        if (File.Exists(meta)) { var l = File.ReadAllLines(meta); who = l.Length > 0 ? l[0] : ""; q = l.Length > 1 ? l[1] : ""; at = l.Length > 2 ? l[2] : ""; }
                        var b = CardButton(body, "", StoryColor(who), Color.white, 60 + (i % 2) * 490, 450 + (i / 2) * 300, 470, 270, delegate
                        {
                            var clip = LoadWav(wav);
                            if (clip != null) { voice.Stop(); voice.pitch = 1f; voice.clip = clip; voice.Play(); }
                        });
                        var t = UIKit.Label(b.transform, "T", "<size=46>►  " + at + "</size>\n" + q, 30, Color.white, FontStyle.Bold, TextAnchor.MiddleCenter, true);
                        UIKit.Stretch(t.rectTransform); t.rectTransform.offsetMin = new Vector2(20, 12); t.rectTransform.offsetMax = new Vector2(-20, -12);
                        t.resizeTextForBestFit = true; t.resizeTextMinSize = 22; t.resizeTextMaxSize = 46;
                        // staff: hold a card for 3 seconds to remove it
                        var lp = b.gameObject.AddComponent<LongPress>();
                        lp.onLong = delegate
                        {
                            voice.Stop();
                            try { File.Delete(wav); if (File.Exists(meta)) File.Delete(meta); } catch { }
                            Toast("Memory removed.", 1.6f); rebuild = true;
                        };
                    }
                    CardButton(body, "BACK", Color.white, UIKit.Ink, 290, 1720, 500, 140, delegate { back = true; });
                }
                yield return null;
            }
            testPress = false;
            voice.Stop();
        }

        // ---------- card helpers ----------
        RectTransform CardScreen(Color bg)
        {
            for (int i = cardBody.childCount - 1; i >= 0; i--) Destroy(cardBody.GetChild(i).gameObject);
            cardBg.color = bg;
            Show(Scr.Card);
            return cardBody;
        }

        static Text CardText(Transform parent, string text, int size, Color col, float x, float y, float w, float h, FontStyle style)
        {
            var t = UIKit.Label(parent, "Text", Caption.Styled(text, 1f, "C0562B"), size, col, style, TextAnchor.MiddleCenter, true);
            UIKit.Place(t.rectTransform, x, y, w, h);
            return t;
        }

        static Button CardButton(Transform parent, string label, Color bg, Color fg, float x, float y, float w, float h, UnityEngine.Events.UnityAction act)
        {
            var b = UIKit.Btn(parent, label.Length > 0 ? label : "Button", label, bg, fg, 50);
            UIKit.Place(b.GetComponent<RectTransform>(), x, y, w, h);
            b.onClick.AddListener(act);
            b.onClick.AddListener(delegate { Motion.Buzz(30); });
            return b;
        }
    }
}

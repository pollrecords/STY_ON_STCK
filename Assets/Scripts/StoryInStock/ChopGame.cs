using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace StoryInStock
{
    /// <summary>
    /// Cutting up the catch. Made to be played WITHOUT looking at the screen (the phone is the knife):
    ///  - a voice explains it, and the player tries it once before the clock starts;
    ///  - swing the hand down = a cut, lift it back up = ready for the next. Shaking does nothing (see SliceMotion);
    ///  - each moment has its own sound and rumble: thud + tick = cut, rising note = hand is up, long rumble = fish ready;
    ///  - a player who stops is told what to do next ("Lift up", "Chop down");
    ///  - one giant word on the screen says the same thing, for a quick look.
    /// No motion sensor, or TAP INSTEAD pressed: tapping anywhere on the screen cuts.
    /// The voice clips are in Resources/Audio/Guide. Best score and evenness are saved.
    /// </summary>
    public class ChopGame
    {
        const int CutsPerFish = 8;
        const float FishW = 760f, FishH = 330f;
        /// <summary>Shortest time between two cuts, in seconds.</summary>
        public static float MinGap = 0.5f;
        /// <summary>After this long without a move, the voice says what to do.</summary>
        public static float RemindAfter = 8f;

        public readonly GameObject root;
        readonly StoryGame host;
        readonly Text cueTx, timeTx, scoreTx, hintTx, resultTx, popTx;
        float popT;
        readonly Image cueBg;
        readonly RectTransform board, knife;
        readonly GameObject results, tapBtn;
        readonly SliceMotion slice = new SliceMotion();
        readonly List<float> lines = new List<float>();
        RectTransform fish;
        bool tapMode, tapped, again, finish, stroke;
        int cuts, strokeEvent;
        float lastCut = -9f, lastGap, knifeDrop, resultsAt;

        static readonly Color[] FishCols = { UIKit.Hex("6FA3B8"), UIKit.Hex("C98B6B"), UIKit.Hex("8FA67A"), UIKit.Hex("B58FB0") };
        static readonly Color DownCol = UIKit.Hex("C8552F"), UpCol = UIKit.Hex("2F6FA8"), CalmCol = UIKit.Hex("4A4038");

        public ChopGame(StoryGame host, Transform parent)
        {
            this.host = host;
            var rt = UIKit.Node("Chop", parent); UIKit.Stretch(rt);
            root = rt.gameObject;
            root.AddComponent<Image>().color = UIKit.Hex("EFE3D0");
            root.AddComponent<BoardTap>().onTap = delegate { if (tapMode && !host.Paused) tapped = true; }; // the whole screen is the button

            // one giant word: what the hand does next
            cueBg = UIKit.Box("Cue", rt, CalmCol); UIKit.Place(cueBg.rectTransform, 40, 220, 1000, 420); cueBg.raycastTarget = false;
            cueTx = UIKit.Label(cueBg.transform, "T", "", 150, Color.white); UIKit.Stretch(cueTx.rectTransform);
            cueTx.rectTransform.offsetMin = new Vector2(20, 10); cueTx.rectTransform.offsetMax = new Vector2(-20, -10);

            var b = UIKit.Box("Board", rt, UIKit.Hex("C9A27A")); UIKit.Place(b.rectTransform, 60, 680, 960, 660);
            b.raycastTarget = false; board = b.rectTransform;
            knife = UIKit.Node("Knife", board);
            knife.anchorMin = knife.anchorMax = new Vector2(0.5f, 0.5f); knife.pivot = new Vector2(0.5f, 0f); knife.sizeDelta = new Vector2(64, 240);
            var blade = UIKit.Box("Blade", knife, UIKit.Hex("E3E8EC")); blade.raycastTarget = false; UIKit.Stretch(blade.rectTransform);
            blade.rectTransform.offsetMin = new Vector2(16, 0); blade.rectTransform.offsetMax = new Vector2(-16, -90);
            var handle = UIKit.Box("Handle", knife, UIKit.Hex("5A3A28")); handle.raycastTarget = false;
            var hr = handle.rectTransform; hr.anchorMin = new Vector2(0f, 1f); hr.anchorMax = Vector2.one; hr.pivot = new Vector2(0.5f, 1f); hr.sizeDelta = new Vector2(0, 100);

            popTx = UIKit.Label(board, "Pop", "", 72, UIKit.Leaf); popTx.rectTransform.anchorMin = popTx.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            popTx.rectTransform.anchoredPosition = new Vector2(0f, -70f); popTx.rectTransform.sizeDelta = new Vector2(900f, 110f);
            var po = popTx.gameObject.AddComponent<Outline>(); po.effectColor = new Color(1f, 1f, 1f, 0.8f); po.effectDistance = new Vector2(3, -3);
            var tb = UIKit.Box("Time", rt, UIKit.Coal); UIKit.Place(tb.rectTransform, 60, 1380, 460, 170); tb.raycastTarget = false;
            timeTx = UIKit.Label(tb.transform, "T", "", 84, Color.white); UIKit.Stretch(timeTx.rectTransform);
            var sb = UIKit.Box("Score", rt, UIKit.Leaf); UIKit.Place(sb.rectTransform, 560, 1380, 460, 170); sb.raycastTarget = false;
            scoreTx = UIKit.Label(sb.transform, "T", "", 84, Color.white); UIKit.Stretch(scoreTx.rectTransform);
            hintTx = UIKit.Label(rt, "Hint", "", 48, UIKit.Ink, FontStyle.Normal, TextAnchor.MiddleCenter, true);
            UIKit.Place(hintTx.rectTransform, 60, 1580, 960, 160);

            // at the top, away from the fingers that hold the phone like a knife
            var t = UIKit.Btn(rt, "TapInstead", "TAP INSTEAD", UIKit.HudGlass, UIKit.Ink, 40);
            UIKit.Place(t.GetComponent<RectTransform>(), 489, 51, 370, 140);
            t.onClick.AddListener(delegate { tapMode = true; host.Guide("tap"); });
            tapBtn = t.gameObject;

            var veil = UIKit.Box("Results", rt, new Color(0.16f, 0.11f, 0.08f, 0.6f), false); UIKit.Stretch(veil.rectTransform);
            results = veil.gameObject;
            var card = UIKit.Box("Card", veil.transform, UIKit.Cream); UIKit.Place(card.rectTransform, 90, 420, 900, 960);
            var title = UIKit.Label(card.transform, "Title", "WELL DONE!", 72, UIKit.Ink); UIKit.Place(title.rectTransform, 20, 40, 860, 100);
            resultTx = UIKit.Label(card.transform, "Body", "", 50, UIKit.Ink, FontStyle.Normal, TextAnchor.MiddleCenter, true);
            UIKit.Place(resultTx.rectTransform, 40, 160, 820, 440);
            var ag = UIKit.Btn(card.transform, "Again", "TRY AGAIN", UIKit.Plum, Color.white, 48); UIKit.Place(ag.GetComponent<RectTransform>(), 60, 640, 780, 130);
            var dn = UIKit.Btn(card.transform, "Done", "DONE", UIKit.Leaf, Color.white, 48); UIKit.Place(dn.GetComponent<RectTransform>(), 60, 790, 780, 130);
            // the hand may still be gripping the screen when the time runs out: ignore touches for a moment
            ag.onClick.AddListener(delegate { if (Time.unscaledTime > resultsAt + 1.5f) again = true; });
            dn.onClick.AddListener(delegate { if (Time.unscaledTime > resultsAt + 1.5f) finish = true; });
            results.SetActive(false); root.SetActive(false);
        }

        void Pop(string word, Color col) { popTx.text = word; popTx.color = col; popT = 0.8f; }

        // ---------- what the player sees, hears and feels ----------
        void Cue(string word, Color col) { cueTx.text = word; cueBg.color = col; }
        void CueDown() { if (tapMode) Cue("TAP TO CUT", DownCol); else Cue("CHOP\nDOWN", DownCol); }
        void CueUp() { Cue("LIFT\nUP", UpCol); }

        void NewFish(int n)
        {
            if (fish != null) Object.Destroy(fish.gameObject);
            // the painted fish (Resources/Fish/fish1..3), one after another; a drawn fish if they are missing
            var pic = Resources.Load<Texture2D>("Fish/fish" + (n % 3 + 1));
            if (pic != null)
            {
                fish = UIKit.Node("Fish", board);
                fish.anchorMin = fish.anchorMax = fish.pivot = new Vector2(0.5f, 0.5f);
                float w = FishW, h = FishW * pic.height / pic.width;
                if (h > FishH * 1.25f) { h = FishH * 1.25f; w = h * pic.width / pic.height; }
                fish.sizeDelta = new Vector2(w, h);
                var ri = fish.gameObject.AddComponent<RawImage>(); ri.texture = pic; ri.raycastTarget = false;
            }
            else fish = FishGame.DrawFish(board, FishW, FishH, FishCols[n % FishCols.Length]);
            fish.anchoredPosition = new Vector2(0, -90); fish.SetSiblingIndex(0);
            lines.Clear(); cuts = 0;
            for (int i = 0; i < CutsPerFish; i++) lines.Add(-FishW * 0.36f + i * FishW * 0.66f / (CutsPerFish - 1));
        }

        /// <summary>The knife moves along the fish by itself: the player only has to chop.</summary>
        void MoveKnife(float dt)
        {
            knifeDrop = Mathf.MoveTowards(knifeDrop, !tapMode && slice.IsDown ? 0.8f : 0f, dt * 5f);
            float x = lines[Mathf.Min(cuts, lines.Count - 1)];
            float nx = Mathf.Lerp(knife.anchoredPosition.x, x, 1f - Mathf.Exp(-dt * 9f));
            knife.anchoredPosition = new Vector2(nx, 80f - knifeDrop * 190f);
        }

        void DrawCut(bool even)
        {
            var m = UIKit.Box("Cut", fish, UIKit.Hex("F4E9DC"), false); m.raycastTarget = false;
            var r = m.rectTransform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(14, FishH * 1.05f); r.anchoredPosition = new Vector2(lines[Mathf.Min(cuts, lines.Count - 1)], 0);
            r.localEulerAngles = new Vector3(0, 0, even ? 0f : Random.Range(7f, 12f) * (Random.value < 0.5f ? -1f : 1f));
            cuts++;
        }

        /// <summary>
        /// Reads the hand (or a tap) once a frame. Returns 1 = cut, 2 = hand lifted, 0 = nothing, and gives the sound and
        /// rumble for it. 'stroke' tells whether the cut was even.
        /// </summary>
        int Feel()
        {
            float now = Time.unscaledTime;
            int e = 0;
            if (tapMode) { if (tapped) e = 1; tapped = false; }
            else e = slice.Tick();
            if (e == 1 && now - lastCut < MinGap) e = 0;
            if (e == 1)
            {
                float gap = now - lastCut; lastCut = now;
                stroke = tapMode ? lastGap <= 0f || gap > 3f || Mathf.Abs(gap - lastGap) < lastGap * 0.4f : slice.Straight; // tapping: a steady rhythm
                lastGap = gap > 3f ? 0f : gap;
                knifeDrop = 1f;
                host.Tone(150f, 95f, 0.12f, 0.1f);                         // the knife on the board
                if (stroke) host.Tone(880f, 0f, 0.07f, 0.03f);             // an even cut rings
                Motion.Buzz(70);
            }
            else if (e == 2)
            {
                host.Tone(520f, 780f, 0.07f, 0.035f);                      // the hand is up: ready
                Motion.Buzz(25);
            }
            return e;
        }

        IEnumerator Say(string key, float atLeast)
        {
            yield return host.Wait(Mathf.Max(atLeast, host.Guide(key) + 0.15f));
        }

        /// <summary>Waits for a cut (1) or a lift (2); says the reminder half way. strokeEvent = 0 if it did not come.</summary>
        IEnumerator WaitFor(int what, float seconds, string remind)
        {
            strokeEvent = 0; bool said = false;
            for (float t = 0f; t < seconds && !tapMode; t += host.Paused ? 0f : Time.unscaledDeltaTime)
            {
                if (!host.Paused)
                {
                    int e = Feel();
                    MoveKnife(Time.unscaledDeltaTime);
                    if (e == what) { strokeEvent = e; if (e == 1) DrawCut(true); yield break; }
                    if (!said && t > seconds * 0.5f) { said = true; host.Guide(remind); }
                }
                yield return null;
            }
        }

        /// <summary>A short start: one line on screen and one short voice line, then straight into the game.</summary>
        IEnumerator Teach()
        {
            tapMode |= !Motion.Available;
            CueDown();
            hintTx.text = tapMode ? "Tap the screen to cut, at your own pace." : "Chop down, then lift back up. Go at your own pace.";
            yield return Say(tapMode ? "tappace" : "pace", 1.5f);
        }
        // ---------- the game ----------
        /// <summary>
        /// The rhythm follows the PLAYER: there is no fixed beat to keep up with. After a few chops a soft knock marks the
        /// player's own pace (to help keep it steady), and a chop close to that pace counts as STEADY. Being slower or
        /// quicker is never wrong. Steady = within this share of the player's own average gap (0.3 = 30%).
        /// </summary>
        public static float SteadyWithin = 0.3f;
        /// <summary>Slowest pace the soft knock follows (seconds between chops); slower chops simply get no knock.</summary>
        public static float SlowestBeat = 3f;

        void Knock()
        {
            host.Tone(980f, 0f, 0.05f, 0.03f);   // a soft wooden knock: "about now", never a test
            beatPulse = 1f;
        }

        float beatPulse;

        // ======================================================== Austin shows how to cut
        /// <summary>False = Austin shows it before the first cut (every new visitor).</summary>
        public bool Taught;
        public bool TestNext;
        static readonly string[] TeachSay = {
            "Now for the fish! I'm no good at this, mate, but I watched my dad do it a hundred times. It's three easy steps.",
            "One: chop down. Hold your phone like a knife, and swing it down. Not hard, just down.",
            "Two: lift it up again. When you hear the little note, you're ready for the next cut.",
            "Three: keep going. Down, and up. Nice and steady, at your own pace, until the fish is ready.",
            "That's all there is to it! Your turn, mate. And if you'd rather tap, press the button at the top." };
        static readonly string[] TeachTitle = { "CUTTING THE FISH", "1. CHOP DOWN", "2. LIFT UP", "3. KEEP GOING", "YOUR TURN!" };
        static readonly string[] TeachPose = { "@tell", "@explain", "@idea", "@point", "@smile" };

        IEnumerator Lesson()
        {
            foreach (var g in new[] { timeTx.transform.parent.gameObject, scoreTx.transform.parent.gameObject, hintTx.gameObject, cueBg.gameObject }) g.SetActive(false);
            var rt = UIKit.Node("Lesson", root.transform); UIKit.Stretch(rt);
            var head = UIKit.Box("Head", rt, new Color(1f, 0.98f, 0.93f, 0.96f)); UIKit.Place(head.rectTransform, 40, 210, 1000, 430); head.raycastTarget = false;
            var ti = UIKit.Label(head.transform, "Title", "", 76, UIKit.Ink); UIKit.Place(ti.rectTransform, 20, 16, 960, 92);
            var co = UIKit.Label(head.transform, "Count", "", 40, UIKit.Hex("2F5F73")); UIKit.Place(co.rectTransform, 20, 108, 960, 50);
            var tx = UIKit.Label(head.transform, "Info", "", 46, UIKit.Ink, FontStyle.Normal, TextAnchor.MiddleCenter, true); UIKit.Place(tx.rectTransform, 40, 160, 920, 250);
            tx.resizeTextForBestFit = true; tx.resizeTextMinSize = 32; tx.resizeTextMaxSize = 46;
            var an = UIKit.Node("Austin", rt); var ai = an.gameObject.AddComponent<RawImage>(); ai.raycastTarget = false;
            // the phone in the hand: the knife makes the same move
            var ph = UIKit.Box("Phone", rt, UIKit.Hex("F4EEFF")); ph.raycastTarget = false; var pr = ph.rectTransform;
            pr.anchorMin = pr.anchorMax = new Vector2(0f, 1f); pr.pivot = new Vector2(0.5f, 0.1f); pr.sizeDelta = new Vector2(115f, 200f);
            var ol = ph.gameObject.AddComponent<Outline>(); ol.effectColor = UIKit.Hex("3A2A33"); ol.effectDistance = new Vector2(6f, -6f);
            var sc = UIKit.Box("Screen", ph.transform, UIKit.Plum); UIKit.Stretch(sc.rectTransform); sc.rectTransform.offsetMin = new Vector2(12, 24); sc.rectTransform.offsetMax = new Vector2(-12, -24); sc.raycastTarget = false;
            var doBox = UIKit.Box("Do", rt, DownCol); UIKit.Place(doBox.rectTransform, 40, 1362, 460, 92); doBox.raycastTarget = false;
            var doTx = UIKit.Label(doBox.transform, "T", "", 54, Color.white); UIKit.Stretch(doTx.rectTransform);
            int at = 0, shown = -1; bool quit = false;
            var next = UIKit.Btn(rt, "Next", "NEXT", UIKit.Leaf, Color.white, 62); var nr = next.GetComponent<RectTransform>(); UIKit.Place(nr, 40, 1730, 600, 160);
            nr.pivot = new Vector2(0.5f, 0.5f); nr.anchoredPosition += new Vector2(300f, -80f);
            next.onClick.AddListener(delegate { if (!host.Paused) at++; });
            var skip = UIKit.Btn(rt, "Skip", "SKIP", Color.white, UIKit.Ink, 46); UIKit.Place(skip.GetComponent<RectTransform>(), 680, 1755, 360, 120);
            skip.onClick.AddListener(delegate { if (!host.Paused) quit = true; });
            float t = 0f; bool wasDown = false; TestNext = false;
            while (at < TeachSay.Length && !quit)
            {
                if (shown != at)
                {
                    shown = at; t = 0f; wasDown = false; NewFish(0);
                    ti.text = TeachTitle[at]; co.text = at == 0 || at == TeachSay.Length - 1 ? "" : "Step " + at + " of 3"; tx.text = TeachSay[at];
                    Texture tex; Rect uv;
                    if (host.PersonPicture("austin", TeachPose[at], out tex, out uv)) { float h = 1060f, w = h * tex.width * uv.width / Mathf.Max(1f, tex.height * uv.height); ai.texture = tex; ai.uvRect = uv; UIKit.Place(an, 800f - w * 0.5f, 1170f, w, h); }
                    bool moves = at >= 1 && at <= 3; ph.gameObject.SetActive(moves); doBox.gameObject.SetActive(moves);
                    UIKit.LabelOf(next).text = at == TeachSay.Length - 1 ? "LET'S CUT!" : "NEXT"; skip.gameObject.SetActive(at < TeachSay.Length - 1);
                    host.SayAustin(TeachSay[at]);
                }
                if (host.Paused) { yield return null; continue; }
                float dt = Time.unscaledDeltaTime; t += dt;
                // down, up, down, up: slowly in steps 1 and 2 (the one move that counts is the quick, coloured one), steady in step 3
                float len = at == 3 ? 1.5f : 2.8f, c = Mathf.Repeat(t, len) / len;
                float drop = at == 0 || at == 4 ? 0f : c < 0.3f ? 0f : c < 0.42f ? Mathf.SmoothStep(0f, 1f, (c - 0.3f) / 0.12f) : c < 0.66f ? 1f : c < 0.82f ? 1f - Mathf.SmoothStep(0f, 1f, (c - 0.66f) / 0.16f) : 0f;
                bool down = drop > 0.9f || (wasDown && drop > 0.1f);
                if (down && !wasDown) { host.Tone(150f, 95f, 0.12f, 0.08f); Motion.Buzz(70); if (cuts >= CutsPerFish) NewFish(cuts / CutsPerFish); DrawCut(true); }
                if (!down && wasDown) { host.Tone(520f, 780f, 0.07f, at == 2 ? 0.06f : 0.03f); Motion.Buzz(25); }
                wasDown = down;
                bool showUp = at == 2 || (at == 3 && down); doTx.text = showUp ? "LIFT UP" : "CHOP DOWN"; doBox.color = showUp ? UpCol : DownCol;
                float x = lines[Mathf.Min(down ? Mathf.Max(0, cuts - 1) : cuts, lines.Count - 1)];
                knife.anchoredPosition = new Vector2(Mathf.Lerp(knife.anchoredPosition.x, x, 1f - Mathf.Exp(-dt * 9f)), 80f - drop * 170f);
                pr.anchoredPosition = new Vector2(190f, -(1655f - 25f * (1f - drop))); pr.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(8f, -72f, drop));   // the wrist swings like a knife
                nr.localScale = Vector3.one * (host.Talking ? 1f : 1f + 0.035f * Mathf.Sin(t * 5f));
                if (TestNext) { TestNext = false; at++; }
                yield return null;
            }
            host.HushAustin(); Object.Destroy(rt.gameObject); knifeDrop = 0f;
            foreach (var g in new[] { timeTx.transform.parent.gameObject, scoreTx.transform.parent.gameObject, hintTx.gameObject, cueBg.gameObject }) g.SetActive(true);
        }

        public IEnumerator Run(float seconds)
        {
            Motion.Begin();
            root.SetActive(true);
            tapMode = false; tapped = false;
            bool learn = true;
            int best = PlayerPrefs.GetInt("knife_best", 0), last = PlayerPrefs.GetInt("knife_last", -1);
            float lastSteady = PlayerPrefs.GetFloat("knife_rhythm", -1f);
            while (true)
            {
                results.SetActive(false);
                timeTx.text = Mathf.CeilToInt(seconds) + " s"; scoreTx.text = "0 fish";
                NewFish(0);
                bool showed = false;
                if (learn && !Taught) { Taught = showed = true; yield return Lesson(); tapMode |= !Motion.Available; }
                if (learn && !showed) yield return Teach(); else { CueDown(); yield return host.Wait(0.6f); }
                learn = false;
                NewFish(0);
                slice.Reset(true); tapped = false; lastCut = Time.unscaledTime; lastGap = 0f; CueDown();
                int done = 0, all = 0, even = 0, rough = 0, steady = 0, judged = 0, streak = 0, bestStreak = 0;
                float t = 0f, quiet = 0f, pace = 0f, prevCut = -1f, knockAt = -1f, gapSum = 0f; int gaps = 0;
                bool ten = false;
                while (t < seconds)
                {
                    if (!host.Paused)
                    {
                        float dt = Time.unscaledDeltaTime; t += dt; quiet += dt;
                        tapBtn.SetActive(!tapMode);
                        // the soft knock at the player's own pace, once, after each chop
                        if (knockAt > 0f && t >= knockAt) { knockAt = -1f; Knock(); }
                        beatPulse = Mathf.MoveTowards(beatPulse, 0f, dt * 4f);
                        cueBg.transform.localScale = Vector3.one * (1f + beatPulse * 0.04f);
                        hintTx.text = (tapMode ? "Tap to cut, at your own pace." : "Chop down, lift up - at your own pace.") +
                                      (pace > 0f ? "\n<size=40>Your pace: " + (60f / pace).ToString("0") + " chops a minute" + (streak >= 3 ? "  -  steady x" + streak : "") + "</size>" : "");
                        int e = Feel();
                        if (e == 1)
                        {
                            quiet = 0f; all++;
                            if (prevCut >= 0f)
                            {
                                float gap = t - prevCut;
                                if (gap < SlowestBeat)
                                {
                                    gapSum += gap; gaps++;
                                    if (pace > 0f)
                                    {
                                        judged++;
                                        if (Mathf.Abs(gap - pace) <= pace * SteadyWithin)
                                        {
                                            steady++; streak++; bestStreak = Mathf.Max(bestStreak, streak);
                                            if (streak >= 3) { Pop(streak % 5 == 0 ? "LOVELY RHYTHM!" : "STEADY", UIKit.Leaf); host.Tone(1320f, 0f, 0.05f, 0.025f); }
                                        }
                                        else streak = 0;                         // no "wrong": the pace simply follows the player
                                    }
                                    // the pace follows the player (quickly at first, then smoothly)
                                    pace = pace <= 0f ? gap : Mathf.Lerp(pace, gap, gaps < 4 ? 0.5f : 0.25f);
                                }
                                else { streak = 0; }                             // a rest: fine, the pace waits
                            }
                            prevCut = t;
                            knockAt = pace > 0f && gaps >= 2 ? t + pace : -1f;
                            if (stroke) { even++; rough = 0; } else if (++rough == 3) { rough = 0; host.Nudge("rough"); }
                            DrawCut(stroke);
                            if (tapMode) CueDown(); else CueUp();
                            if (cuts >= CutsPerFish)
                            {
                                done++; scoreTx.text = done + " fish";
                                Motion.Buzz(500);
                                host.Tone(523f, 659f, 0.16f, 0.06f); host.Tone(784f, 1046f, 0.45f, 0.06f);
                                host.Nudge("fish" + Mathf.Min(done, 15));
                                Pop("FISH READY!", UIKit.Leaf);
                                NewFish(done);
                            }
                        }
                        else if (e == 2) { quiet = 0f; CueDown(); }
                        if (quiet > RemindAfter)
                        {
                            quiet = 0f; knockAt = -1f;
                            if (tapMode) host.Nudge("tap");
                            else if (slice.IsDown) host.Nudge("lift");
                            else { host.Nudge("chop"); slice.Reset(); CueDown(); }
                        }
                        if (!ten && seconds - t <= 10f && seconds > 20f) { ten = true; host.Nudge("ten"); }
                        MoveKnife(dt);
                        if (popT > 0f) { popT -= dt; if (popT <= 0f) popTx.text = ""; }
                        timeTx.text = Mathf.CeilToInt(Mathf.Max(0f, seconds - t)) + " s";
                    }
                    yield return null;
                }
                cueBg.transform.localScale = Vector3.one;
                Motion.Buzz(800); Cue("WELL\nDONE!", UIKit.Leaf);
                yield return Say("over", 1.2f);
                yield return Say("total" + Mathf.Min(done, 15), 0.5f);
                float acc = judged > 0 ? steady * 100f / judged : 0f;
                float avgPace = gaps > 0 ? 60f / (gapSum / gaps) : 0f;
                resultTx.text = "You prepared <b>" + done + "</b> fish." + (done > best ? "  A new best!" : "") +
                                "\n\nSteady chops: <b>" + Mathf.RoundToInt(acc) + "%</b>" + (lastSteady >= 0f ? "  (last time " + Mathf.RoundToInt(lastSteady) + "%)" : "") +
                                "\nLongest steady run: <b>" + bestStreak + "</b>" +
                                (avgPace > 0f ? "\nYour pace: " + Mathf.RoundToInt(avgPace) + " chops a minute" : "") +
                                "\nEven cuts: " + (all > 0 ? Mathf.RoundToInt(even * 100f / all) : 0) + "%";
                best = Mathf.Max(best, done); last = done; lastSteady = acc;
                PlayerPrefs.SetInt("knife_best", best); PlayerPrefs.SetInt("knife_last", last);
                PlayerPrefs.SetFloat("knife_rhythm", acc); PlayerPrefs.Save();
                again = false; finish = false; resultsAt = Time.unscaledTime;
                results.SetActive(true); results.transform.SetAsLastSibling();
                while (!again && !finish) yield return null;
                host.StopGuide();
                if (finish) break;
            }
            results.SetActive(false); root.SetActive(false);
        }
    }

    /// <summary>Reports a touch the moment the finger lands.</summary>
    public class BoardTap : MonoBehaviour, IPointerDownHandler
    {
        public System.Action<Vector2> onTap;
        public void OnPointerDown(PointerEventData e) { if (onTap != null) onTap(e.position); }
    }
}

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
        public static float RemindAfter = 5f;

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
            var t = UIKit.Btn(rt, "TapInstead", "TAP INSTEAD", UIKit.Glass, UIKit.Ink, 40);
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
            fish = FishGame.DrawFish(board, FishW, FishH, FishCols[n % FishCols.Length]);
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

        /// <summary>Learn it by doing it: lift, chop, lift, chop. No clock yet, nothing to read.</summary>
        IEnumerator Teach()
        {
            hintTx.text = "You don't need to look.\nJust listen and feel.";
            Cue("LISTEN", CalmCol);
            yield return Say("ready", 3f);
            tapMode |= !Motion.Available;
            if (!tapMode)
            {
                CueUp(); yield return Say("hold", 3f);
                slice.Reset(); CueDown(); host.Guide("first");
                yield return WaitFor(1, 12f, "chop");
                if (strokeEvent == 1)
                {
                    CueUp(); host.Guide("back"); yield return WaitFor(2, 8f, "lift");
                    CueDown(); host.Guide("second"); yield return WaitFor(1, 8f, "chop");
                }
                else tapMode = true; // the swing is not felt (or not possible): tapping works for everyone
            }
            if (tapMode) { CueDown(); yield return Say("tap", 3f); yield return Say("tapgo", 0.6f); }
            else yield return Say("go", 2f);
        }

        // ---------- the game ----------
        /// <summary>Seconds between knocks at the start, fastest and slowest. Three good chops in a row: faster.</summary>
        public static float StartBeat = 1.6f, FastestBeat = 0.75f, SlowestBeat = 1.9f;

        void Knock(bool strong)
        {
            host.Tone(strong ? 1180f : 980f, strong ? 1770f : 0f, 0.05f, strong ? 0.06f : 0.045f); // a wooden knock
            Motion.Buzz(strong ? 30 : 18);
            beatPulse = 1f;
        }

        float beatPulse;

        public IEnumerator Run(float seconds)
        {
            Motion.Begin();
            root.SetActive(true);
            tapMode = false; tapped = false;
            bool learn = true;
            int best = PlayerPrefs.GetInt("knife_best", 0), last = PlayerPrefs.GetInt("knife_last", -1);
            float bestBeat = PlayerPrefs.GetFloat("knife_fastest", 0f), lastAcc = PlayerPrefs.GetFloat("knife_rhythm", -1f);
            while (true)
            {
                results.SetActive(false);
                timeTx.text = Mathf.CeilToInt(seconds) + " s"; scoreTx.text = "0 fish";
                NewFish(0);
                if (learn) yield return Teach(); else { CueDown(); yield return Say("tapgo", 0.8f); }
                if (learn) yield return Say("beat", 2.5f); // "chop when you hear the knock"
                learn = false;
                NewFish(0);
                slice.Reset(true); tapped = false; lastCut = Time.unscaledTime; lastGap = 0f; CueDown();
                int done = 0, all = 0, even = 0, rough = 0, onBeat = 0, streak = 0, missedBeats = 0;
                float t = 0f, quiet = 0f, beat = StartBeat, nextBeat = 0.8f, lastBeat = -9f, fastest = StartBeat, errSum = 0f;
                bool ten = false, cutThisBeat = false;
                while (t < seconds)
                {
                    if (!host.Paused)
                    {
                        float dt = Time.unscaledDeltaTime; t += dt; quiet += dt;
                        tapBtn.SetActive(!tapMode);
                        // the knock: the pace to chop to
                        if (t >= nextBeat)
                        {
                            if (!cutThisBeat && lastBeat > 0f && ++missedBeats >= 2)
                            {
                                missedBeats = 0; streak = 0;
                                if (beat < SlowestBeat) host.Guide("slower");
                                beat = Mathf.Min(SlowestBeat, beat * 1.1f);               // too fast: slow down
                            }
                            lastBeat = nextBeat; nextBeat += beat; cutThisBeat = false;
                            Knock(true);
                        }
                        beatPulse = Mathf.MoveTowards(beatPulse, 0f, dt * 4f);
                        cueBg.transform.localScale = Vector3.one * (1f + beatPulse * 0.05f);
                        hintTx.text = (tapMode ? "Tap the screen on each knock." : "Chop on each knock, then lift up.") +
                                      "\n<size=40>Pace: " + (60f / beat).ToString("0") + " chops a minute</size>";
                        int e = Feel();
                        if (e == 1)
                        {
                            quiet = 0f; all++;
                            // on the beat? (the nearest knock, before or after)
                            float err = Mathf.Min(Mathf.Abs(t - lastBeat), Mathf.Abs(nextBeat - t));
                            bool perfect = err <= 0.14f, good = err <= 0.3f;
                            if (good && !cutThisBeat)
                            {
                                onBeat++; errSum += err; streak++; missedBeats = 0;
                                if (Mathf.Abs(nextBeat - t) < Mathf.Abs(t - lastBeat)) { lastBeat = nextBeat; nextBeat += beat; } // early for the next knock
                                cutThisBeat = true;
                                Pop(perfect ? "PERFECT!" : "GOOD", perfect ? UIKit.Leaf : UIKit.Hex("C98B2E"));
                                if (perfect) host.Tone(1320f, 0f, 0.06f, 0.03f);
                                if (streak % 3 == 0) { beat = Mathf.Max(FastestBeat, beat * 0.9f); fastest = Mathf.Min(fastest, beat); host.Guide("faster"); }
                            }
                            else { streak = 0; Pop("OFF THE BEAT", UIKit.Hex("9A8896")); }
                            if (stroke) { even++; rough = 0; } else if (++rough == 3) { rough = 0; host.Guide("rough"); }
                            DrawCut(stroke);
                            if (tapMode) CueDown(); else CueUp();
                            if (cuts >= CutsPerFish)
                            {
                                done++; scoreTx.text = done + " fish";
                                Motion.Buzz(500);
                                host.Tone(523f, 659f, 0.16f, 0.06f); host.Tone(784f, 1046f, 0.45f, 0.06f);
                                host.Guide("fish" + Mathf.Min(done, 15));
                                NewFish(done);
                            }
                        }
                        else if (e == 2) { quiet = 0f; CueDown(); }
                        if (quiet > RemindAfter)
                        {
                            quiet = 0f;
                            if (tapMode) host.Guide("tap");
                            else if (slice.IsDown) host.Guide("lift");
                            else { host.Guide("chop"); slice.Reset(); CueDown(); }
                        }
                        if (!ten && seconds - t <= 10f && seconds > 20f) { ten = true; host.Guide("ten"); }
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
                float acc = all > 0 ? onBeat * 100f / all : 0f;
                int ms = onBeat > 0 ? Mathf.RoundToInt(errSum / onBeat * 1000f) : 0;
                float bestPace = 60f / fastest;
                resultTx.text = "You prepared <b>" + done + "</b> fish." + (done > best ? "  A new best!" : "") +
                                "\n\nOn the beat: <b>" + Mathf.RoundToInt(acc) + "%</b>" + (lastAcc >= 0f ? "  (last time " + Mathf.RoundToInt(lastAcc) + "%)" : "") +
                                "\nTiming: " + ms + " ms from the knock" +
                                "\nFastest pace: <b>" + Mathf.RoundToInt(bestPace) + "</b> chops a minute" + (bestBeat > 0f && fastest < bestBeat ? "  (faster than ever!)" : "") +
                                "\nEven cuts: " + (all > 0 ? Mathf.RoundToInt(even * 100f / all) : 0) + "%";
                best = Mathf.Max(best, done); last = done; lastAcc = acc;
                if (bestBeat <= 0f || fastest < bestBeat) bestBeat = fastest;
                PlayerPrefs.SetInt("knife_best", best); PlayerPrefs.SetInt("knife_last", last);
                PlayerPrefs.SetFloat("knife_fastest", bestBeat); PlayerPrefs.SetFloat("knife_rhythm", acc); PlayerPrefs.Save();
                again = false; finish = false; resultsAt = Time.unscaledTime;
                results.SetActive(true); results.transform.SetAsLastSibling();
                host.Guide("look");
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

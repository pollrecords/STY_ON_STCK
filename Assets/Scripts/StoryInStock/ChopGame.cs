using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace StoryInStock
{
    /// <summary>
    /// Cutting up the catch, for a high score. Tap CHOP (or tap the fish, or chop the air with the phone in your hand).
    /// Each fish takes 6 even cuts; a finished fish buzzes the phone and the next one slides in.
    /// The best score and the fastest chopping speed are saved and compared with last time.
    /// </summary>
    public class ChopGame
    {
        const int CutsPerFish = 6;
        public readonly GameObject root;
        readonly StoryGame host;
        readonly Text timeTx, scoreTx, bestTx, info;
        readonly RectTransform board;
        readonly GameObject results;
        readonly Text resultTx;
        RectTransform fish;
        readonly List<GameObject> cuts = new List<GameObject>();
        bool chop, again, finish;

        static readonly Color[] FishCols = { UIKit.Hex("6FA3B8"), UIKit.Hex("C98B6B"), UIKit.Hex("8FA67A"), UIKit.Hex("B58FB0") };

        public ChopGame(StoryGame host, Transform parent)
        {
            this.host = host;
            var rt = UIKit.Node("Chop", parent); UIKit.Stretch(rt);
            root = rt.gameObject;
            root.AddComponent<Image>().color = UIKit.Hex("EFE3D0");

            var head = UIKit.Box("Heading", rt, new Color(1f, 0.98f, 0.93f, 0.95f));
            UIKit.Place(head.rectTransform, 40, 200, 1000, 250); head.raycastTarget = false; // below the A+ / VO / speed buttons
            var title = UIKit.Label(head.transform, "Title", "PREPARE THE FISH", 60, UIKit.Ink);
            UIKit.Place(title.rectTransform, 20, 8, 960, 76);
            title.resizeTextForBestFit = true; title.resizeTextMinSize = 36; title.resizeTextMaxSize = 60; title.verticalOverflow = VerticalWrapMode.Truncate;
            info = UIKit.Label(head.transform, "Info", "", 38, UIKit.Ink, FontStyle.Normal, TextAnchor.MiddleCenter, true);
            UIKit.Place(info.rectTransform, 24, 84, 952, 100);
            info.resizeTextForBestFit = true; info.resizeTextMinSize = 26; info.resizeTextMaxSize = 38; info.verticalOverflow = VerticalWrapMode.Truncate;
            bestTx = UIKit.Label(head.transform, "Best", "", 34, UIKit.Hex("8A4B2E"));
            UIKit.Place(bestTx.rectTransform, 20, 186, 960, 56);

            var timeBox = UIKit.Box("Time", rt, UIKit.Coal);
            UIKit.Place(timeBox.rectTransform, 60, 480, 440, 120);
            timeTx = UIKit.Label(timeBox.transform, "T", "", 56, Color.white); UIKit.Stretch(timeTx.rectTransform);
            var scoreBox = UIKit.Box("Score", rt, UIKit.Leaf);
            UIKit.Place(scoreBox.rectTransform, 580, 480, 440, 120);
            scoreTx = UIKit.Label(scoreBox.transform, "T", "", 56, Color.white); UIKit.Stretch(scoreTx.rectTransform);

            // the cutting board: tap it to cut too
            var b = UIKit.Box("Board", rt, UIKit.Hex("C9A27A"));
            UIKit.Place(b.rectTransform, 60, 630, 960, 760);
            board = b.rectTransform;
            var tap = b.gameObject.AddComponent<Button>(); tap.transition = Selectable.Transition.None; tap.targetGraphic = b;
            tap.onClick.AddListener(delegate { if (!host.Paused) chop = true; });

            var c = UIKit.Btn(rt, "Chop", "CHOP!", UIKit.Sun, UIKit.Ink, 80);
            UIKit.Place(c.GetComponent<RectTransform>(), 190, 1440, 700, 220);
            c.onClick.AddListener(delegate { if (!host.Paused) chop = true; });

            // results
            var veil = UIKit.Box("Results", rt, new Color(0.16f, 0.11f, 0.08f, 0.6f), false); UIKit.Stretch(veil.rectTransform);
            results = veil.gameObject;
            var card = UIKit.Box("Card", veil.transform, UIKit.Cream); UIKit.Place(card.rectTransform, 90, 420, 900, 960);
            var rtitle = UIKit.Label(card.transform, "Title", "WELL DONE!", 72, UIKit.Ink); UIKit.Place(rtitle.rectTransform, 20, 40, 860, 100);
            resultTx = UIKit.Label(card.transform, "Body", "", 44, UIKit.Ink, FontStyle.Normal, TextAnchor.MiddleCenter, true);
            UIKit.Place(resultTx.rectTransform, 40, 160, 820, 440);
            var tryBtn = UIKit.Btn(card.transform, "Again", "TRY AGAIN", UIKit.Plum, Color.white, 48);
            UIKit.Place(tryBtn.GetComponent<RectTransform>(), 60, 640, 780, 130);
            tryBtn.onClick.AddListener(delegate { again = true; });
            var done = UIKit.Btn(card.transform, "Done", "DONE", UIKit.Leaf, Color.white, 48);
            UIKit.Place(done.GetComponent<RectTransform>(), 60, 790, 780, 130);
            done.onClick.AddListener(delegate { finish = true; });
            results.SetActive(false);
            root.SetActive(false);
        }

        void NewFish(int n)
        {
            if (fish != null) Object.Destroy(fish.gameObject);
            foreach (var g in cuts) Object.Destroy(g);
            cuts.Clear();
            fish = FishGame.DrawFish(board, 760, 330, FishCols[n % FishCols.Length]);
            fish.anchorMin = fish.anchorMax = new Vector2(0.5f, 0.5f);
            fish.anchoredPosition = Vector2.zero;
            // faint marks where the even cuts go
            for (int i = 1; i <= CutsPerFish; i++)
            {
                var m = UIKit.Box("Guide", fish, new Color(1f, 1f, 1f, 0.35f), false); m.raycastTarget = false;
                var r = m.rectTransform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
                r.sizeDelta = new Vector2(6, 260); r.anchoredPosition = new Vector2(-330 + i * 620f / (CutsPerFish + 1), 0);
                cuts.Add(m.gameObject);
            }
        }

        void Cut(int i)
        {
            var m = UIKit.Box("Cut", fish, UIKit.Hex("F4E9DC"), false); m.raycastTarget = false;
            var r = m.rectTransform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(14, 300); r.anchoredPosition = new Vector2(-330 + (i + 1) * 620f / (CutsPerFish + 1), 0);
            r.localEulerAngles = new Vector3(0, 0, Random.Range(-6f, 6f));
            cuts.Add(m.gameObject);
        }

        public IEnumerator Run(float seconds)
        {
            Motion.Begin();
            root.SetActive(true);
            int best = PlayerPrefs.GetInt("chop_best", 0), last = PlayerPrefs.GetInt("chop_last", -1);
            float bestSpeed = PlayerPrefs.GetFloat("chop_speed", 0f);
            while (true)
            {
                results.SetActive(false);
                bestTx.text = best > 0 ? "Your best: " + best + " fish" : "";
                info.text = Motion.Available ? "Tap CHOP, tap the fish, or chop the air with your phone!" : "Tap CHOP or tap the fish as fast as you can!";
                int done = 0, made = 0; float t = 0f, lastCut = -1f, gapSum = 0f; int gaps = 0;
                NewFish(0);
                chop = false; Motion.Jolt(99f);
                while (t < seconds)
                {
                    if (!host.Paused)
                    {
                        t += Time.unscaledDeltaTime;
                        if (chop || Motion.Jolt(1.2f))
                        {
                            chop = false;
                            Cut(made++);
                            host.Tone(320f + made * 40f, 200f, 0.06f, 0.05f);
                            if (lastCut >= 0f) { gapSum += t - lastCut; gaps++; }
                            lastCut = t;
                            if (made >= CutsPerFish)
                            {
                                done++; made = 0;
                                Motion.Buzz(); host.Tone(660f, 990f, 0.15f, 0.06f);
                                NewFish(done);
                            }
                        }
                    }
                    timeTx.text = Mathf.CeilToInt(Mathf.Max(0f, seconds - t)) + " s";
                    scoreTx.text = done + " fish";
                    yield return null;
                }
                float speed = gaps > 0 ? gapSum / gaps : 0f;
                string text = "You prepared <b>" + done + "</b> fish.\n";
                text += done > best ? "A new best score!\n" : "Your best: " + best + " fish\n";
                if (last >= 0) text += "Last time: " + last + " fish\n";
                if (speed > 0f)
                {
                    text += "\nOne cut every " + speed.ToString("0.00") + " seconds";
                    if (bestSpeed > 0f) text += speed < bestSpeed ? "\n(faster than ever!)" : "\n(fastest: " + bestSpeed.ToString("0.00") + " s)";
                }
                best = Mathf.Max(best, done); last = done;
                if (speed > 0f && (bestSpeed <= 0f || speed < bestSpeed)) bestSpeed = speed;
                PlayerPrefs.SetInt("chop_best", best); PlayerPrefs.SetInt("chop_last", last); PlayerPrefs.SetFloat("chop_speed", bestSpeed);
                PlayerPrefs.Save();
                resultTx.text = text;
                results.SetActive(true);
                again = false; finish = false;
                while (!again && !finish) yield return null;
                if (finish) break;
            }
            results.SetActive(false);
            root.SetActive(false);
        }
    }
}

using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace StoryInStock
{
    /// <summary>
    /// Phone calls with more than one step.
    ///  - Menu (@ivr): an automated voice reads a menu, the player taps the right option (Uncle Chen's note says
    ///    which one) or types an extension on the keypad.
    ///  - Recall (@recall): the player dials a number from memory. Each wrong try reaches someone else (the story
    ///    plays that call), and a few more digits come back to mind.
    /// </summary>
    public class PhoneGame
    {
        public readonly GameObject root;
        readonly StoryGame host;
        readonly Text voice, typedTx, hintTx, noteTx, titleTx;
        readonly GameObject note, keypad, optionsBox, callBtn;
        readonly RectTransform optionsRt;
        readonly List<GameObject> optionBtns = new List<GameObject>();
        string typed = "";
        int picked = -1;
        bool call;

        public PhoneGame(StoryGame host, Transform parent)
        {
            this.host = host;
            var rt = UIKit.Node("Phone", parent); UIKit.Stretch(rt);
            root = rt.gameObject;
            root.AddComponent<Image>().color = UIKit.Sun;

            titleTx = UIKit.Label(rt, "Title", "PHONE CALL", 72, UIKit.Ink);
            UIKit.Place(titleTx.rectTransform, 0, 60, 860, 100);
            titleTx.gameObject.SetActive(false); // the screen text says what to do; the top is kept for the A+ / VO / speed buttons

            // the note (Uncle Chen's piece of paper)
            var n = UIKit.Box("Note", rt, UIKit.Hex("FFF3B8"));
            UIKit.Place(n.rectTransform, 60, 180, 960, 150); n.raycastTarget = false;
            n.rectTransform.localEulerAngles = new Vector3(0, 0, -1.2f);
            noteTx = UIKit.Label(n.transform, "T", "", 40, UIKit.Ink, FontStyle.Bold, TextAnchor.MiddleCenter, true);
            UIKit.Stretch(noteTx.rectTransform); noteTx.rectTransform.offsetMin = new Vector2(24, 10); noteTx.rectTransform.offsetMax = new Vector2(-24, -10);
            noteTx.resizeTextForBestFit = true; noteTx.resizeTextMinSize = 26; noteTx.resizeTextMaxSize = 40; noteTx.verticalOverflow = VerticalWrapMode.Truncate;
            note = n.gameObject; note.SetActive(false);

            var body = UIKit.Box("Body", rt, UIKit.Coal);
            UIKit.Place(body.rectTransform, 40, 360, 1000, 1520);
            var lcd = UIKit.Box("Screen", body.transform, UIKit.Cream);
            UIKit.Place(lcd.rectTransform, 20, 20, 960, 400);
            voice = UIKit.Label(lcd.transform, "Voice", "", 42, UIKit.Ink, FontStyle.Normal, TextAnchor.MiddleCenter, true);
            UIKit.Place(voice.rectTransform, 30, 16, 900, 230);
            voice.resizeTextForBestFit = true; voice.resizeTextMinSize = 28; voice.resizeTextMaxSize = 42; voice.verticalOverflow = VerticalWrapMode.Truncate;
            typedTx = UIKit.Label(lcd.transform, "Typed", "", 84, UIKit.Ink);
            UIKit.Place(typedTx.rectTransform, 0, 250, 960, 100);
            hintTx = UIKit.Label(lcd.transform, "Hint", "", 32, UIKit.Hex("8A7358"));
            UIKit.Place(hintTx.rectTransform, 0, 346, 960, 48);

            // menu options (big buttons)
            optionsRt = UIKit.Node("Options", body.transform); UIKit.Place(optionsRt, 20, 450, 960, 1040);
            optionsBox = optionsRt.gameObject;

            // keypad
            var kp = UIKit.Node("Keypad", body.transform); UIKit.Place(kp, 20, 440, 960, 1060);
            keypad = kp.gameObject;
            string[] keys = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "DEL", "0", "CALL" };
            for (int i = 0; i < keys.Length; i++)
            {
                string k = keys[i];
                Color bg = k == "CALL" ? UIKit.Leaf : k == "DEL" ? UIKit.Smoke : Color.white;
                var b = UIKit.Btn(kp, "Key " + k, k, bg, k == "CALL" || k == "DEL" ? Color.white : UIKit.Ink, k.Length > 1 ? 48 : 80);
                UIKit.Place(b.GetComponent<RectTransform>(), (i % 3) * 325, (i / 3) * 260, 300, 236);
                b.onClick.AddListener(delegate { Key(k); });
                if (k == "CALL") callBtn = b.gameObject;
            }
            root.SetActive(false);
        }

        void Key(string k)
        {
            if (host.Paused) return;
            if (k == "DEL") { if (typed.Length > 0) typed = typed.Substring(0, typed.Length - 1); }
            else if (k == "CALL") { call = true; return; }
            else if (typed.Length < 12) typed += k;
            host.Tone(700f + k.GetHashCode() % 7 * 60f, 0f, 0.05f, 0.04f);
            typedTx.text = Spaced(typed);
        }

        static string Spaced(string d)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < d.Length; i++) { if (i > 0 && (i == 4 || i == 7)) sb.Append(' '); sb.Append(d[i]); }
            return sb.ToString();
        }

        /// <summary>Show (or hide, with an empty text) the note next to the phone.</summary>
        public void SetNote(string text)
        {
            noteTx.text = text;
            note.SetActive(!string.IsNullOrEmpty(text));
        }

        void ClearOptions()
        {
            foreach (var g in optionBtns) Object.Destroy(g);
            optionBtns.Clear();
        }

        /// <summary>One step of an automated phone menu.</summary>
        public IEnumerator Menu(string prompt, string[] options)
        {
            root.SetActive(true);
            titleTx.text = "PHONE CALL";
            voice.text = "<i>Automated voice:</i>\n“" + prompt + "”";
            typedTx.text = ""; hintTx.text = "";
            ClearOptions();
            // "#2048" = type a number on the keypad
            if (options.Length == 1 && options[0].StartsWith("#"))
            {
                string want = options[0].Substring(1).Trim();
                optionsBox.SetActive(false); keypad.SetActive(true);
                hintTx.text = "Type the number, then press CALL";
                typed = ""; call = false;
                while (true)
                {
                    while (!call) yield return null;
                    call = false;
                    if (typed == want) break;
                    host.Tone(200f, 0f, 0.2f, 0.06f);
                    hintTx.text = "That number is not right. Look at the note.";
                    typed = ""; typedTx.text = "";
                }
                host.Tone(660f, 990f, 0.15f, 0.06f);
                yield return host.Wait(0.6f);
                yield break;
            }
            // tap the right option ("3 Transport*" - the star marks the right one)
            keypad.SetActive(false); optionsBox.SetActive(true);
            int right = 0;
            float h = Mathf.Min(220f, (1040f - 20f * (options.Length - 1)) / Mathf.Max(1, options.Length));
            for (int i = 0; i < options.Length; i++)
            {
                string o = options[i];
                if (o.EndsWith("*")) { right = i; o = o.Substring(0, o.Length - 1).Trim(); }
                int idx = i;
                var b = UIKit.Btn(optionsRt, "Option " + i, o, Color.white, UIKit.Ink, 48);
                UIKit.Place(b.GetComponent<RectTransform>(), 0, i * (h + 20f), 960, h);
                var lab = UIKit.LabelOf(b); lab.alignment = TextAnchor.MiddleLeft;
                lab.rectTransform.offsetMin = new Vector2(40, 0);
                b.onClick.AddListener(delegate { if (!host.Paused) picked = idx; });
                optionBtns.Add(b.gameObject);
            }
            hintTx.text = "Tap the option that matches the note";
            while (true)
            {
                picked = -1;
                while (picked < 0) yield return null;
                if (picked == right) break;
                host.Tone(200f, 0f, 0.2f, 0.06f);
                host.StartCoroutine(host.Shake((RectTransform)optionBtns[picked].transform));
                hintTx.text = "Not that one. Look at the note again.";
            }
            optionBtns[right].GetComponent<Image>().color = UIKit.Leaf;
            host.Tone(660f, 990f, 0.15f, 0.06f);
            yield return host.Wait(0.7f);
            ClearOptions();
        }

        /// <summary>
        /// Dial a number from memory. 'tries' = earlier wrong tries (more digits come back each time).
        /// Sets Correct when the right number was dialled.
        /// </summary>
        public bool Correct { get; private set; }

        public IEnumerator Recall(string number, int tries)
        {
            root.SetActive(true);
            titleTx.text = "FROM MEMORY";
            ClearOptions(); optionsBox.SetActive(false); keypad.SetActive(true);
            // remembered digits: a few at first, more after each wrong number
            int show = Mathf.Clamp(2 + tries * 3, 2, number.Length);
            var memory = new StringBuilder();
            for (int i = 0; i < number.Length; i++) memory.Append(i < show || i == number.Length - 1 && tries >= 2 ? number[i] : '_');
            voice.text = "What was the driver's number again?\n<size=60><b>" + Spaced(memory.ToString()) + "</b></size>";
            hintTx.text = "Type the whole number, then press CALL";
            typed = ""; typedTx.text = ""; call = false;
            while (!call || typed.Length < 3) { if (call) call = false; yield return null; }
            Correct = typed == number;
            // ringing
            for (int i = 0; i < 2; i++) { host.Tone(440f, 480f, 0.4f, 0.05f); voice.text = "Ring..."; yield return host.Wait(0.8f); }
            root.SetActive(false);
        }

        public void Close() { root.SetActive(false); SetNote(""); }
    }
}

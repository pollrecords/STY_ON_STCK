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
        readonly Text voice, typedTx, hintTx, noteTx, titleTx, targetTx;
        readonly GameObject note, keypad, optionsBox, callBtn, phoneGo;
        readonly bool drawn;   // the painted phone (Resources/Phone/phone_body and its keys)
        readonly RectTransform optionsRt;
        readonly List<GameObject> optionBtns = new List<GameObject>();
        string typed = "";
        /// <summary>For testing in the editor: the number to type and the right option (-1 = none).</summary>
        public string TestWant = ""; public int TestRight = -1;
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

            var bodyTex = Resources.Load<Texture2D>("Phone/phone_body");
            drawn = bodyTex != null;
            if (drawn)
            {
                // what the voice says / what to do, on a card above the phone; the numbers on the phone's own green screen
                var card = UIKit.Box("Screen", rt, new Color(1f, 0.98f, 0.93f, 0.94f));
                UIKit.Place(card.rectTransform, 40, 345, 1000, 360);
                voice = UIKit.Label(card.transform, "Voice", "", 44, UIKit.Ink, FontStyle.Normal, TextAnchor.MiddleCenter, true);
                UIKit.Place(voice.rectTransform, 30, 14, 940, 270);
                voice.resizeTextForBestFit = true; voice.resizeTextMinSize = 28; voice.resizeTextMaxSize = 44; voice.verticalOverflow = VerticalWrapMode.Truncate;
                hintTx = UIKit.Label(card.transform, "Hint", "", 46, UIKit.Plum, FontStyle.Bold);
                UIKit.Place(hintTx.rectTransform, 0, 272, 1000, 72);
                float pw = 600f, ph = pw * bodyTex.height / bodyTex.width;
                var phone = UIKit.Node("Phone", rt); UIKit.Place(phone, 540 - pw / 2, 1920 - ph - 30, pw, ph);
                var pi = phone.gameObject.AddComponent<RawImage>(); pi.texture = bodyTex; pi.raycastTarget = false;
                phoneGo = phone.gameObject;
                targetTx = UIKit.Label(phone, "Target", "", 52, UIKit.Ink, FontStyle.Bold);
                UIKit.Place(targetTx.rectTransform, 0.185f * pw, 0.282f * ph, 0.62f * pw, 0.062f * ph);
                typedTx = UIKit.Label(phone, "Typed", "", 52, UIKit.Hex("7A1F1F"), FontStyle.Bold);
                UIKit.Place(typedTx.rectTransform, 0.185f * pw, 0.4f * ph, 0.62f * pw, 0.062f * ph);
                foreach (var t in new[] { targetTx, typedTx })
                {
                    Object.Destroy(t.GetComponent<ScaledText>());
                    t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = 52; t.supportRichText = true;
                }
                var kp = UIKit.Node("Keypad", phone); UIKit.Stretch(kp);
                keypad = kp.gameObject;
                foreach (var k in new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", "DEL", "0", "CALL" })
                {
                    string key = k; Image glow;
                    var b = DialGame.DrawnKey(host, phone, key, out glow, kp);
                    b.onClick.AddListener(delegate { Key(key); });
                    glows[key] = glow;
                    if (key == "CALL") callBtn = b.gameObject;
                }
                // menu options (big buttons), in place of the phone
                optionsRt = UIKit.Node("Options", rt); UIKit.Place(optionsRt, 60, 740, 960, 1100);
                optionsBox = optionsRt.gameObject;
            }
            else
            {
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
                phoneGo = body.gameObject;
            }
            root.SetActive(false);
        }

        readonly Dictionary<string, Image> glows = new Dictionary<string, Image>();
        string guide = "";      // the number being typed with help (empty = free typing)
        int slipsHere; float quiet; bool helpNow; readonly List<int> slipped = new List<int>();
        /// <summary>For testing in the editor: what is typed, and whether the next key glows.</summary>
        public string TestTyped { get { return typed; } } public bool TestGlow { get { return helpNow; } }

        void Glow(string key)
        {
            float p = (Mathf.Sin(Time.unscaledTime * 6f) + 1f) * 0.5f;
            foreach (var kv in glows) kv.Value.color = kv.Key != key ? new Color(1f, 1f, 1f, 0f) : key == "CALL" ? new Color(0.45f, 0.94f, 0.46f, 0.45f + 0.4f * p) : new Color(1f, 0.86f, 0.2f, 0.45f + 0.4f * p);
            foreach (var kv in glows) DialGame.Beat(kv.Value, kv.Key == key, key == "CALL" ? new Color(0.35f, 0.95f, 0.4f) : new Color(1f, 0.85f, 0.15f));
        }

        /// <summary>
        /// Typing a number with help: only right digits stay. After one slip "try again", after two (or a few quiet seconds)
        /// the next key glows and its digit shows on the phone. Nobody gets stuck. 'start' = digits shown from the beginning.
        /// </summary>
        IEnumerator TypeWithHelp(string number, string shown)
        {
            typed = ""; typedTx.text = ""; call = false; guide = number; slipsHere = 0; quiet = 0f; helpNow = false; slipped.Clear();
            hintTx.text = "Type the next digit";
            int at = -1, helped = 0;
            while (true)
            {
                if (at != typed.Length) { at = typed.Length; helpNow = helped >= 3 && at < number.Length; if (!helpNow) hintTx.text = at == 0 ? "Type the first digit" : at < number.Length ? "Good! Next digit" : "Now press the green CALL key"; }
                bool done = typed.Length >= number.Length;
                if (!host.Paused) quiet += Time.unscaledDeltaTime;
                if (!done && !helpNow && (slipsHere >= 2 || quiet > 5f)) { helpNow = true; helped++; if (!slipped.Contains(at)) slipped.Add(at); host.Tone(660f, 880f, 0.18f, 0.04f); }
                if (helpNow && !done) hintTx.text = "<size=64><b>Press  " + number[typed.Length] + "</b></size>";
                Glow(done ? "CALL" : helpNow ? number[typed.Length].ToString() : "");
                var sb = new StringBuilder();   // on the green screen: what you know so far, and the digit to press
                for (int i = 0; i < number.Length; i++) sb.Append(i < typed.Length || i < shown.Length && shown[i] != '_' || helpNow && i == typed.Length ? number[i] : '_');
                Target(Spaced(sb.ToString()));
                if (call) { call = false; if (done) break; hintTx.text = "Type the whole number first"; }
                yield return null;
            }
            guide = ""; Glow("");
        }

        void Key(string k)
        {
            if (host.Paused) return;
            quiet = 0f;
            if (guide.Length > 0 && k != "CALL" && k != "DEL")
            {
                if (typed.Length >= guide.Length) return;
                if (k[0] != guide[typed.Length])
                {
                    slipsHere++; if (!slipped.Contains(typed.Length)) slipped.Add(typed.Length);
                    host.Tone(220f, 0f, 0.15f, 0.05f); Motion.Buzz(90);
                    hintTx.text = "Not that one. Try again.";
                    Image gi; if (glows.TryGetValue(k, out gi)) host.StartCoroutine(host.Shake((RectTransform)gi.rectTransform.parent));
                    return;
                }
                slipsHere = 0; helpNow = false;
            }
            if (k == "DEL") { if (typed.Length > 0) typed = typed.Substring(0, typed.Length - 1); }
            else if (k == "CALL") { call = true; return; }
            else if (typed.Length < 12) typed += k;
            host.Tone(700f + k.GetHashCode() % 7 * 60f, 0f, 0.05f, 0.04f); Motion.Buzz(25);
            typedTx.text = Spaced(typed);
        }

        static string Spaced(string d)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < d.Length; i++) { if (i > 0 && (i == 4 || i == 7)) sb.Append('\u00A0'); sb.Append(d[i]); }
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
            typedTx.text = ""; hintTx.text = ""; Target("");
            phoneGo.SetActive(true);
            ClearOptions();
            // "#2048" = type a number on the keypad
            if (options.Length == 1 && options[0].StartsWith("#"))
            {
                string want = options[0].Substring(1).Trim(); TestWant = want; TestRight = -1;
                optionsBox.SetActive(false); keypad.SetActive(true);
                hintTx.text = "Type the number, then press CALL";
                typed = ""; call = false;
                while (true)
                {
                    while (!call) yield return null;
                    call = false;
                    if (typed == want) break;
                    host.Tone(200f, 0f, 0.2f, 0.06f); Motion.Buzz(90);
                    hintTx.text = "That number is not right. Look at the note.";
                    typed = ""; typedTx.text = "";
                }
                host.Tone(660f, 990f, 0.15f, 0.06f); Motion.Buzz(200);
                yield return host.Wait(0.6f);
                yield break;
            }
            // tap the right option ("3 Transport*" - the star marks the right one)
            keypad.SetActive(false); optionsBox.SetActive(true);
            if (drawn) phoneGo.SetActive(false);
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
            hintTx.text = "Tap the option that matches the note"; TestRight = right;
            while (true)
            {
                picked = -1;
                while (picked < 0) yield return null;
                if (picked == right) break;
                host.Tone(200f, 0f, 0.2f, 0.06f); Motion.Buzz(90);
                host.StartCoroutine(host.Shake((RectTransform)optionBtns[picked].transform));
                hintTx.text = "Not that one. Look at the note again.";
            }
            optionBtns[right].GetComponent<Image>().color = UIKit.Leaf;
            host.Tone(660f, 990f, 0.15f, 0.06f); Motion.Buzz(200);
            yield return host.Wait(0.7f);
            ClearOptions();
            phoneGo.SetActive(true);
        }

        /// <summary>
        /// Dial a number from memory. 'tries' = earlier wrong tries (more digits come back each time).
        /// Sets Correct when the right number was dialled.
        /// </summary>
        public bool Correct { get; private set; }

        /// <summary>The digits the player already got right for each number (they stay remembered).</summary>
        static readonly Dictionary<string, bool[]> known = new Dictionary<string, bool[]>();

        /// <summary>Right digits in green, wrong ones in red, missing ones as a red line.</summary>
        static string Marked(string want, string got, out int right)
        {
            right = 0;
            var sb = new StringBuilder();
            for (int i = 0; i < want.Length; i++)
            {
                if (i > 0 && (i == 4 || i == 7)) sb.Append('\u00A0');
                bool ok = i < got.Length && got[i] == want[i];
                if (ok) right++;
                char c = i < got.Length ? got[i] : '_';
                sb.Append(ok ? "<color=#3E8E4E>" : "<color=#C8323C>").Append(c).Append("</color>");
            }
            return sb.ToString();
        }

        void Remember(string number, string typed)
        {
            bool[] k;
            if (!known.TryGetValue(number, out k)) known[number] = k = new bool[number.Length];
            for (int i = 0; i < number.Length && i < typed.Length; i++) if (typed[i] == number[i]) k[i] = true;
        }

        IEnumerator TypeNumber()
        {
            typed = ""; typedTx.text = ""; call = false;
            while (!call || typed.Length < 3) { if (call) call = false; yield return null; }
        }

        /// <summary>
        /// A memory moment (@memorize): the number is shown for a few seconds, then hidden; the player types it back.
        /// Each digit is marked right or wrong, and the score is kept (best and last).
        /// </summary>
        public IEnumerator Memorize(string number, float seconds)
        {
            root.SetActive(true);
            ClearOptions(); optionsBox.SetActive(false); keypad.SetActive(false); TestWant = number; TestRight = -1;
            voice.text = "Remember this number:";
            phoneGo.SetActive(true);
            if (drawn) { Target(Spaced(number)); typedTx.text = ""; } else typedTx.text = Spaced(number);
            hintTx.text = "";
            host.Guide("memorize");
            for (float t = seconds; t > 0f; t -= host.Paused ? 0f : Time.unscaledDeltaTime)
            {
                hintTx.text = "It hides in " + Mathf.CeilToInt(t) + "...";
                yield return null;
            }
            typedTx.text = ""; Target("");
            voice.text = "Now type it from memory.";
            hintTx.text = "Type the whole number, then press CALL";
            keypad.SetActive(true);
            host.Guide("typeback");
            voice.text = "Now type it from memory.\n<size=36>Forgot a digit? Wait a moment, and its key will glow.</size>";
            yield return TypeWithHelp(number, "");
            int right = number.Length - slipped.Count;   // remembered without help
            voice.text = "You did it!\n<size=64><b><color=#3E8E4E>" + Spaced(number) + "</color></b></size>";
            int best = PlayerPrefs.GetInt("memory_best", 0);
            typedTx.text = "<size=48><b>" + right + " of " + number.Length + "!</b></size>";
            hintTx.text = right > best ? "A new best!" : "Your best: " + best + " of " + number.Length;
            PlayerPrefs.SetInt("memory_best", Mathf.Max(best, right)); PlayerPrefs.SetInt("memory_last", right); PlayerPrefs.Save();
            host.Tone(right == number.Length ? 660f : 440f, right == number.Length ? 990f : 0f, 0.2f, 0.05f); Motion.Buzz(right == number.Length ? 250 : 60);
            Remember(number, typed); Target("");
            yield return host.Wait(3.5f);
            root.SetActive(false);
        }

        public IEnumerator Recall(string number, int tries)
        {
            root.SetActive(true);
            titleTx.text = "FROM MEMORY"; TestWant = number; TestRight = -1;
            ClearOptions(); optionsBox.SetActive(false); keypad.SetActive(true);
            // remembered digits: a few at first, more after each wrong number, plus every digit already got right
            int show = Mathf.Clamp(2 + tries * 3, 2, number.Length);
            bool[] k; known.TryGetValue(number, out k);
            var memory = new StringBuilder();
            for (int i = 0; i < number.Length; i++)
                memory.Append(tries > 0 && (i < show || k != null && k[i]) || tries == 0 && i < 2 || i == number.Length - 1 && tries >= 2 ? number[i] : '_');
            voice.text = "What was the driver's number again?\n<size=60><b>" + Spaced(memory.ToString()) + "</b></size>";
            phoneGo.SetActive(true); Target(Spaced(memory.ToString()));
            hintTx.text = "Type the whole number, then press CALL";
            // the first try is free (a wrong number reaches somebody else); after that the keys help
            bool help = tries > 0;
            if (!help)
            {
                typed = ""; typedTx.text = ""; call = false; quiet = 0f;
                while (!(call && typed.Length >= 3) && !help) { if (call && typed.Length < 3) call = false; if (!host.Paused) quiet += Time.unscaledDeltaTime; help = quiet > 7f; yield return null; }
            }
            if (help)
            {
                voice.text = "What was the driver's number again?\n<size=36>Not sure? Wait a moment, and the key will glow.</size>";
                yield return TypeWithHelp(number, memory.ToString());
            }
            Correct = typed == number;
            int right;
            voice.text = "<size=64><b>" + Marked(number, typed, out right) + "</b></size>";
            typedTx.text = "<size=48><b>" + (Correct ? "All right!" : right + " of " + number.Length + " digits right") + "</b></size>";
            hintTx.text = "";
            Remember(number, typed);
            yield return host.Wait(1.6f);
            // ringing
            for (int i = 0; i < 2; i++) { host.Tone(440f, 480f, 0.4f, 0.05f); Motion.Buzz(120); voice.text = "Ring..."; yield return host.Wait(0.8f); }
            root.SetActive(false);
        }

        public void Close() { root.SetActive(false); SetNote(""); }

        /// <summary>The number under DIAL THIS NUMBER on the painted phone's screen.</summary>
        void Target(string t) { if (targetTx != null) targetTx.text = t; }
    }
}

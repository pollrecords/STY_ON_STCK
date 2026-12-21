using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace StoryInStock
{
    /// <summary>
    /// The phone-call mechanic.
    /// Easy: the next key glows, wrong keys are refused.
    /// Hard: no glow, the number hides after a few seconds (a SHOW NUMBER button comes up when nothing was typed for a while) and the player can type wrong digits.
    /// </summary>
    public class DialGame
    {
        public readonly GameObject root;
        readonly StoryGame host;

        Text badgeText, tryText, capText, targetText, typedText, msgText;
        Image badgeImg, fuseFill;
        GameObject fuseBar, peekBtn, calling;
        Text callStatus, callResult, avatar; string whoName = "Jieying";
        Image callResultImg;
        RectTransform ring1, ring2;
        readonly Dictionary<string, Image> keyImgs = new Dictionary<string, Image>();
        Image goImg;

        bool hard, locked, callRequested, masked;
        bool read;                 // Uncle Chen reads the number out loud, a group at a time (only that group is shown)
        int shownFrom, shownTo;    // the digits he has just read
        bool memory; float clock;  // Chapter 3: one short look at the number, then from memory, against the clock
        const float MemoryClock = 45f, MemoryPeek = 3.5f;
        float PeekTime { get { return memory ? MemoryPeek : PeekSeconds; } }
        string number = "", typed = "";
        int[] groups = { 3, 4 };
        float fuseLeft, fuseMax = 1f;
        int capToken;
        bool msgBad;

        public DialGame(StoryGame host, Transform parent)
        {
            this.host = host;
            var rt = UIKit.Node("Dial", parent);
            UIKit.Stretch(rt);
            root = rt.gameObject;
            root.AddComponent<Image>().color = UIKit.Sun;
            var paper = UIKit.Node("Paper", rt); UIKit.Stretch(paper);                 // the painted paper behind the phone
            var pp = paper.gameObject.AddComponent<RawImage>(); pp.texture = Resources.Load<Texture2D>("Phone/phone_bg"); pp.raycastTarget = false;
            pp.enabled = pp.texture != null;

            var title = UIKit.Label(rt, "Title", "MAKE THE CALL", 74, UIKit.Ink);
            UIKit.Place(title.rectTransform, 0, 186, 1080, 90);

            var badge = UIKit.Box("Badge", rt, UIKit.Blue); badgeImg = badge;
            UIKit.Place(badge.rectTransform, 300, 284, 230, 62);
            badgeText = UIKit.Label(badge.transform, "T", "EASY", 36, Color.white); UIKit.Stretch(badgeText.rectTransform);
            var tryTag = UIKit.Box("Try", rt, UIKit.Coal);
            UIKit.Place(tryTag.rectTransform, 550, 284, 230, 62);
            tryText = UIKit.Label(tryTag.transform, "T", "TRY 1", 36, Color.white); UIKit.Stretch(tryText.rectTransform);

            var cap = UIKit.Box("Caption", rt, new Color(1f, 1f, 1f, 0.85f));
            UIKit.Place(cap.rectTransform, 310, 364, 730, 136);   // beside the antenna
            capText = UIKit.Label(cap.transform, "T", "Type the number on the screen, then press CALL.", 38, UIKit.Ink, FontStyle.Bold, TextAnchor.MiddleLeft, true);
            UIKit.Place(capText.rectTransform, 24, 6, 682, 124); capText.resizeTextForBestFit = true; capText.resizeTextMinSize = 28; capText.resizeTextMaxSize = 38;

            // the painted phone (Resources/Phone/phone): its own screen and keys, with invisible buttons on the keys
            // the new phone: the body without keys (Resources/Phone/phone_body) and every key its own picture (key_1 ...)
            var bodyTex = Resources.Load<Texture2D>("Phone/phone_body");
            drawnKeys = bodyTex != null;
            var phoneTex = drawnKeys ? bodyTex : Resources.Load<Texture2D>("Phone/phone");
            float aspect = phoneTex != null ? phoneTex.height / (float)phoneTex.width : 1600f / 758f;
            phone = UIKit.Node("Phone", rt); UIKit.Place(phone, 540 - PhoneW * Bigger / 2, 1908 - PhoneW * aspect * Bigger, PhoneW, PhoneW * aspect); phone.localScale = Vector3.one * Bigger;
            var pi = phone.gameObject.AddComponent<RawImage>(); pi.texture = phoneTex; pi.raycastTarget = false;

            // on the green screen: the number to dial under DIAL THIS NUMBER, the typed one under YOUR NUMBER
            targetText = UIKit.Label(phone, "Target", "", 62, UIKit.Ink);
            OnPhone(targetText.rectTransform, 0.12f, 0.26f, 0.76f, 0.075f);
            fuseBar = UIKit.Box("Fuse", phone, new Color(0f, 0f, 0f, 0.15f)).gameObject;
            OnPhone(fuseBar.GetComponent<RectTransform>(), 0.2f, 0.338f, 0.6f, 0.01f);
            fuseFill = UIKit.Box("Fill", fuseBar.transform, UIKit.Plum);
            UIKit.Stretch(fuseFill.rectTransform);
            fuseFill.type = Image.Type.Filled; fuseFill.fillMethod = Image.FillMethod.Horizontal; fuseFill.fillAmount = 1f;
            typedText = UIKit.Label(phone, "Typed", "", 62, UIKit.Hex("7A1F1F"));
            OnPhone(typedText.rectTransform, 0.12f, 0.385f, 0.76f, 0.075f);
            msgText = UIKit.Label(phone, "Msg", "", 26, UIKit.Ink, FontStyle.Bold, TextAnchor.MiddleCenter, true);
            OnPhone(msgText.rectTransform, 0.14f, 0.462f, 0.72f, 0.036f);
            if (drawnKeys)
                foreach (var t in new[] { targetText, typedText })   // between the painted words, inside the green screen: a long number shrinks to fit on its one line
                {
                    var r = t.rectTransform; OnPhone(r, 0.185f, r == targetText.rectTransform ? 0.282f : 0.4f, 0.62f, 0.062f);
                    Object.Destroy(t.GetComponent<ScaledText>());
                    t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate; t.resizeTextForBestFit = true; t.resizeTextMinSize = 24; t.resizeTextMaxSize = 60;
                }
            if (drawnKeys) OnPhone(msgText.rectTransform, 0.2f, 0.466f, 0.6f, 0.034f);

            // only after a few quiet seconds: a big yellow button over the phone, away from the keys
            var peek = UIKit.Btn(rt, "Peek", "SHOW ME THE NUMBER", UIKit.Hex("FFD84A"), UIKit.Ink, 52);
            UIKit.Place(peek.GetComponent<RectTransform>(), 310, 362, 730, 140);
            var edge = peek.gameObject.AddComponent<Outline>(); edge.effectColor = UIKit.Hex("3A2A33"); edge.effectDistance = new Vector2(6, -6);
            peek.onClick.AddListener(delegate { if (!locked && !host.Paused) { quiet = 0f; if (++slips >= HelpAfter) Help(); else StartFuse(PeekTime); } });
            peekBtn = peek.gameObject; peekBtn.SetActive(false);

            // the keys, where they are painted (fractions of the phone picture): a soft glow shows the next one
            AddKey("1", 0.18f, 0.665f); AddKey("2", 0.5f, 0.672f); AddKey("3", 0.8f, 0.665f);
            AddKey("4", 0.18f, 0.755f); AddKey("5", 0.5f, 0.762f); AddKey("6", 0.8f, 0.755f);
            AddKey("7", 0.18f, 0.845f); AddKey("8", 0.5f, 0.852f); AddKey("9", 0.8f, 0.845f);
            AddKey("0", 0.5f, 0.935f);
            AddKey("CALL", 0.19f, 0.56f); AddKey("DEL", 0.79f, 0.56f);
            goImg = keyImgs["CALL"];
            if (!drawnKeys) { var callTag = UIKit.Label(phone, "CallTag", "CALL", 30, Color.white); OnPhone(callTag.rectTransform, 0.05f, 0.605f, 0.28f, 0.03f); }

            // calling overlay (covers the phone)
            var ov = UIKit.Box("Calling", phone, new Color(0.14f, 0.14f, 0.14f, 0.97f));
            OnPhone(ov.rectTransform, 0.06f, 0.07f, 0.88f, 0.9f);
            calling = ov.gameObject;
            ring1 = MakeRing(ov.transform); ring2 = MakeRing(ov.transform);
            var av = UIKit.Dot("Avatar", ov.transform, UIKit.Plum);
            UIKit.Place(av.rectTransform, 160, 300, 240, 240);
            avatar = UIKit.Label(av.transform, "J", "J", 120, Color.white); UIKit.Stretch(avatar.rectTransform);
            callStatus = UIKit.Label(ov.transform, "Status", "Calling Jieying...", 52, Color.white, FontStyle.Bold, TextAnchor.MiddleCenter, true);
            UIKit.Place(callStatus.rectTransform, 20, 600, 520, 140);
            callResultImg = UIKit.Box("Result", ov.transform, UIKit.Alarm);
            UIKit.Place(callResultImg.rectTransform, 60, 780, 440, 96);
            callResult = UIKit.Label(callResultImg.transform, "T", "NO ANSWER", 44, Color.white); UIKit.Stretch(callResult.rectTransform);
            if (drawnKeys)
            {
                // the painted phone is drawn at a slight tilt: a card a little bigger than it, so it reads as the call screen on top
                float before = ov.rectTransform.sizeDelta.x;
                OnPhone(ov.rectTransform, -0.03f, 0.03f, 1.06f, 0.97f);
                float dx = (ov.rectTransform.sizeDelta.x - before) / 2f, dy = (ov.rectTransform.sizeDelta.y - 0.9f * phone.sizeDelta.y) / 2f;
                foreach (RectTransform c in ov.transform) c.anchoredPosition += new Vector2(dx, -dy);
            }
            calling.SetActive(false);
        }

        /// <summary>How much larger the phone is drawn (easier to see, bigger keys).</summary>
        const float Bigger = 1.28f;
        const float PhoneW = 620f;
        /// <summary>Seconds without a key before the SHOW ME THE NUMBER button comes up, and how long the number then stays.</summary>
        public static float PeekAfter = 6f, PeekSeconds = 6f;
        float quiet; int slips;
        /// <summary>Wrong digits (or yellow-button presses) before the phone shows every key to press.</summary>
        public static int HelpAfter = 2;

        /// <summary>The clearest help: the number stays, the digits that are right stay, and the next key glows until the call is made.</summary>
        void Help()
        {
            int right = 0; while (right < typed.Length && typed[right] == number[right]) right++;
            typed = typed.Substring(0, right);
            hard = false; masked = false; read = false; quiet = 0f; peekBtn.SetActive(false);
            if (memory) { memory = false; tryText.text = "NO RUSH"; tryText.color = Color.white; }
            badgeText.text = "HELP"; badgeImg.color = UIKit.Leaf; badgeText.color = Color.white;
            capToken++; capText.text = "<b>Follow the glowing key.</b> Press it, then look for the next one.";
            host.Tone(660f, 880f, 0.2f, 0.05f); Motion.Buzz(60);
            SetMsg("", false);
        }

        RectTransform phone;
        bool drawnKeys;

        /// <summary>Where each drawn key sits on the new phone body: x, y, width, height (fractions, from the top left).</summary>
        public static readonly Dictionary<string, float[]> KeyLayout = new Dictionary<string, float[]>
        {
            { "1", new[] { 0.0526f, 0.6141f, 0.2693f, 0.0864f } }, { "2", new[] { 0.3604f, 0.6218f, 0.2745f, 0.0935f } }, { "3", new[] { 0.6724f, 0.6239f, 0.276f, 0.0858f } },
            { "4", new[] { 0.0464f, 0.7068f, 0.2724f, 0.0864f } }, { "5", new[] { 0.3542f, 0.7223f, 0.2714f, 0.0803f } }, { "6", new[] { 0.6615f, 0.7149f, 0.2714f, 0.0853f } },
            { "7", new[] { 0.0833f, 0.7999f, 0.2547f, 0.0842f } }, { "8", new[] { 0.374f, 0.8114f, 0.2568f, 0.0768f } }, { "9", new[] { 0.6573f, 0.7978f, 0.2833f, 0.0913f } },
            { "0", new[] { 0.3812f, 0.8959f, 0.2557f, 0.0823f } }, { "CALL", new[] { 0.0589f, 0.4955f, 0.2724f, 0.12f } }, { "DEL", new[] { 0.6359f, 0.5064f, 0.3031f, 0.1189f } },
        };

        /// <summary>A drawn key on a phone picture (fractions of its size), with an invisible button over it that also shows the glow.
        /// Pressing it pushes the key down a little. Used by the dial and the phone menus.</summary>
        public static Button DrawnKey(MonoBehaviour host, RectTransform phone, string k, out Image glow, Transform parent = null)
        {
            var f = KeyLayout[k]; var size = phone.sizeDelta;   // phone: placed with a fixed size (not stretched)
            var art = UIKit.Node("Key" + k, parent != null ? parent : phone);
            UIKit.Place(art, f[0] * size.x, f[1] * size.y, f[2] * size.x, f[3] * size.y);
            art.pivot = new Vector2(0.5f, 0.5f); art.anchoredPosition += new Vector2(art.sizeDelta.x * 0.5f, -art.sizeDelta.y * 0.5f);   // pressed in from its middle
            var ai = art.gameObject.AddComponent<RawImage>(); ai.texture = Resources.Load<Texture2D>("Phone/key_" + k.ToLowerInvariant()); ai.raycastTarget = false;
            var b = UIKit.Btn(art, "Press", "", Color.white, Color.white, 10);
            var br = b.GetComponent<RectTransform>(); UIKit.Stretch(br); br.offsetMin = new Vector2(-6, -6); br.offsetMax = new Vector2(6, 6);
            glow = b.GetComponent<Image>(); glow.color = new Color(1f, 1f, 1f, 0f);
            var kt = ai.texture as Texture2D;   // the glow has the shape of the key itself
            if (kt != null) { glow.sprite = Sprite.Create(kt, new Rect(0, 0, kt.width, kt.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect); glow.type = Image.Type.Simple; br.offsetMin = br.offsetMax = Vector2.zero; }
            else glow.sprite = UIKit.Round();
            b.onClick.AddListener(delegate { host.StartCoroutine(Press(art)); });
            return b;
        }

        /// <summary>Help nobody can miss: the key to press beats like a heart and has a bright ring around it.</summary>
        public static void Beat(Image glow, bool on, Color c)
        {
            var key = glow.rectTransform.parent as RectTransform; if (key == null || key.parent == null) return;
            var old = key.parent.Find("Ring_" + key.name);
            if (!on) { if (old != null && old.gameObject.activeSelf) { old.gameObject.SetActive(false); key.localScale = Vector3.one; } return; }
            Image ring;
            if (old == null) { ring = UIKit.Box("Ring_" + key.name, key.parent, c); ring.raycastTarget = false; old = ring.transform; }
            else ring = old.GetComponent<Image>();
            old.gameObject.SetActive(true); old.SetAsFirstSibling();
            float p = (Mathf.Sin(Time.unscaledTime * 6f) + 1f) * 0.5f;
            var r = ring.rectTransform; r.anchorMin = key.anchorMin; r.anchorMax = key.anchorMax; r.pivot = key.pivot; r.anchoredPosition = key.anchoredPosition;
            r.sizeDelta = key.sizeDelta + Vector2.one * (24f + 22f * p); ring.color = new Color(c.r, c.g, c.b, 1f);
            key.localScale = Vector3.one * (1f + 0.08f * p);
        }

        static IEnumerator Press(RectTransform r)
        {
            for (float t = 0f; t < 0.16f; t += Time.unscaledDeltaTime)
            {
                float k = 1f - Mathf.Sin(t / 0.16f * Mathf.PI) * 0.1f;
                r.localScale = new Vector3(k, k, 1f); yield return null;
            }
            r.localScale = Vector3.one;
        }

        /// <summary>Places r on the phone picture, in fractions of its width and height (from the top left).</summary>
        void OnPhone(RectTransform r, float x, float y, float w, float h)
        {
            var size = phone.sizeDelta;
            UIKit.Place(r, x * size.x, y * size.y, w * size.x, h * size.y);
        }

        /// <summary>An invisible button over a painted key (centre in fractions of the picture), glowing when it is the one to press.</summary>
        void AddKey(string k, float cx, float cy)
        {
            if (drawnKeys && KeyLayout.ContainsKey(k))
            {
                Image glow; var db = DrawnKey(host, phone, k, out glow);
                keyImgs[k] = glow;
                db.onClick.AddListener(delegate { OnKey(k); });
                return;
            }
            var b = UIKit.Btn(phone, "Key" + k, "", Color.white, Color.white, 10);
            var img = b.GetComponent<Image>(); img.sprite = UIKit.Round(); img.color = Clear;
            float w = k == "CALL" || k == "DEL" ? 0.3f : 0.27f, h = 0.075f;
            OnPhone(b.GetComponent<RectTransform>(), cx - w / 2f, cy - h / 2f, w, h);
            keyImgs[k] = img;
            b.onClick.AddListener(delegate { OnKey(k); });
        }
        static readonly Color Clear = new Color(1f, 1f, 1f, 0f);

        RectTransform MakeRing(Transform parent)
        {
            var d = UIKit.Dot("Ring", parent, new Color(UIKit.Plum.r, UIKit.Plum.g, UIKit.Plum.b, 0.5f));
            UIKit.Place(d.rectTransform, 160, 300, 240, 240);
            d.rectTransform.pivot = new Vector2(0.5f, 0.5f); d.rectTransform.anchoredPosition += new Vector2(120f, -120f);   // grows from the middle of the avatar
            d.raycastTarget = false;
            return d.rectTransform;
        }

        // ---------- display ----------
        string Format(System.Func<int, string> ch)
        {
            var sb = new StringBuilder();
            int idx = 0;
            for (int g = 0; g < groups.Length; g++)
            {
                if (g > 0) sb.Append("\u00A0\u00A0");   // never broken over two lines
                for (int q = 0; q < groups[g]; q++, idx++) sb.Append(ch(idx));
            }
            return sb.ToString();
        }

        void Refresh()
        {
            targetText.text = Format(delegate (int i)
            {
                if (masked) return read && i >= shownFrom && i < shownTo ? number[i].ToString() : "•";
                bool ok = !hard && i < typed.Length;
                return ok ? "<color=#2FB232>" + number[i] + "</color>" : number[i].ToString();
            });
            typedText.text = Format(delegate (int i)
            {
                return i < typed.Length ? typed[i].ToString() : "<color=#3E5F38>_</color>";
            });
            msgText.text = msgBad ? "<color=#B3261E>" + msg + "</color>" : msg;
            fuseBar.SetActive(hard && !masked);
        }

        string msg = "";
        void SetMsg(string s, bool bad) { msg = s; msgBad = bad; Refresh(); }

        void StartFuse(float sec)
        {
            fuseLeft = fuseMax = sec; masked = false; Refresh();
        }

        // ---------- input ----------
        void OnKey(string k)
        {
            if (locked || host.Paused) return;
            quiet = 0f;
            if (memory && !masked) { SetMsg("Look first. Type when it hides.", true); return; }   // from memory: no copying
            if (k == "DEL") { if (typed.Length > 0) typed = typed.Substring(0, typed.Length - 1); SetMsg("", false); return; }
            if (k == "CALL") { Call(); return; }

            host.Tone(StoryGame.DtmfLow(k), StoryGame.DtmfHigh(k), 0.11f, 0.05f); Motion.Buzz(25);   // a key you can feel
            if (typed.Length >= number.Length) return;
            if (!hard && k[0] != number[typed.Length])
            {
                SetMsg("Not that one. Press the glowing number.", true);
                host.StartCoroutine(host.Shake(drawnKeys ? (RectTransform)keyImgs[k].rectTransform.parent : keyImgs[k].rectTransform));
                return;
            }
            typed += k;
            if (hard && typed[typed.Length - 1] != number[typed.Length - 1])
            {   // told at once, not only after the whole call
                typed = typed.Substring(0, typed.Length - 1);
                if (memory) typed = typed.Substring(0, GroupStart(GroupAt(typed.Length)));   // that part of the number again
                if (++slips >= HelpAfter) { Help(); return; }
                if (read) { SetMsg("Not that one. Listen again.", true); } else { StartFuse(PeekTime); SetMsg("Not that one. Look again.", true); }
                host.StartCoroutine(host.Shake(drawnKeys ? (RectTransform)keyImgs[k].rectTransform.parent : keyImgs[k].rectTransform)); Motion.Buzz(90);
                return;
            }
            SetMsg("", false);
        }

        void Call()
        {
            if (typed.Length < number.Length) { SetMsg("Type the whole number first.", true); return; }
            if (typed != number)
            {   // nobody gets stuck: the digits that are right stay, and the number shows again
                int right = 0; while (right < typed.Length && typed[right] == number[right]) right++;
                typed = typed.Substring(0, right);
                if (++slips >= HelpAfter) { Help(); return; }
                if (hard) StartFuse(PeekSeconds);
                SetMsg("Almost! Try these again.", true);
                capText.text = "<b>Almost!</b> " + (right > 0 ? "The first " + right + " are right. Type the rest again." : "Look at the number and type it again.");
                host.Tone(392f, 330f, 0.25f, 0.05f); Motion.Buzz(60);
                return;
            }
            callRequested = true;
        }

        // ---------- per-frame ----------
        void Tick()
        {
            // glow on the key to press (easy) or on CALL when the number is complete
            float p = (Mathf.Sin(Time.unscaledTime * 6f) + 1f) * 0.5f;
            Color glow = new Color(1f, 0.92f, 0.35f, 0.35f + 0.35f * p);   // a warm glow over the painted key
            foreach (var kv in keyImgs)
            {
                if (kv.Key == "DEL" || kv.Key == "CALL") continue;
                bool hint = !hard && !locked && typed.Length < number.Length && kv.Key[0] == number[typed.Length];
                kv.Value.color = hint ? glow : Clear; if (drawnKeys) Beat(kv.Value, hint, kv.Key == "CALL" ? new Color(0.35f, 0.95f, 0.4f) : new Color(1f, 0.85f, 0.15f));
            }
            goImg.color = (!locked && typed.Length == number.Length) ? new Color(0.55f, 0.94f, 0.56f, 0.4f + 0.4f * p) : Clear;
            if (drawnKeys) Beat(goImg, !locked && typed.Length == number.Length, new Color(0.35f, 0.95f, 0.4f));

            if (hard && !masked && !host.Paused)
            {
                fuseLeft -= Time.unscaledDeltaTime;
                if (fuseLeft <= 0f) { masked = true; fuseLeft = 0f; }
            }
            // stuck? (the number is hidden and no key was pressed for a while)
            if (!host.Paused) quiet = hard && masked && typed.Length < number.Length ? quiet + Time.unscaledDeltaTime : 0f;
            bool help = quiet > PeekAfter;
            if (memory && !locked && masked && !host.Paused && typed.Length < number.Length)
            {   // the clock only runs while the number is hidden; when it is over, nobody fails: the keys glow
                clock -= Time.unscaledDeltaTime;
                tryText.text = Mathf.Max(0, Mathf.CeilToInt(clock)) + " s";
                tryText.color = clock < 12f ? Color.Lerp(UIKit.Hex("FF8A7A"), Color.white, p) : Color.white;
                if (clock <= 0f) { Help(); return; }
            }
            if (peekBtn.activeSelf != help) { peekBtn.SetActive(help); if (help) { host.Tone(660f, 880f, 0.18f, 0.04f); Motion.Buzz(40); } }
            if (help) peekBtn.transform.localScale = Vector3.one * (1f + 0.02f * Mathf.Sin(Time.unscaledTime * 4f));
            fuseFill.fillAmount = fuseMax > 0 ? Mathf.Clamp01(fuseLeft / fuseMax) : 0f;
            Refresh();
        }

        // ---------- captions ----------
        IEnumerator PlayCaps(List<Beat> list, int token)
        {
            foreach (var b in list)
            {
                if (token != capToken) yield break;
                if (b.kind == BK.Line)
                    capText.text = "<color=#" + ColorUtility.ToHtmlStringRGB(Speakers.Col(b.who)) + ">" + Speakers.Name(b.who) + ":</color> " + Caption.Plain(b.text);
                else
                    capText.text = "<i>" + Caption.Plain(b.text) + "</i>";
                yield return host.Wait(1.5f + b.text.Length * 0.045f);
            }
        }

        // ---------- Uncle Chen reads the number ----------
        /// <summary>Seconds between two digits, and before he reads the same group again when nothing is typed.</summary>
        public static float DigitGap = 0.9f, ReadAgain = 9f;

        IEnumerator CapsThenRead(List<Beat> caps, int token)
        {
            if (caps.Count > 0) yield return PlayCaps(caps, token);
            if (token != capToken) yield break;
            capText.text = "Listen: Uncle Chen reads the number. Type it, then press CALL.";
            yield return host.Wait(2.2f);
            int last = -1; float again = 0f;
            while (token == capToken && !locked)
            {
                int g = GroupAt(typed.Length);
                if (g < groups.Length && (g != last || again <= 0f))
                {
                    yield return ReadGroup(g, token);
                    last = g; again = ReadAgain;
                }
                if (!host.Paused) again -= Time.unscaledDeltaTime;
                yield return null;
            }
        }

        int GroupStart(int g) { int s = 0; for (int i = 0; i < g && i < groups.Length; i++) s += groups[i]; return s; }

        int GroupAt(int idx)
        {
            int s = 0;
            for (int g = 0; g < groups.Length; g++) { if (idx < s + groups[g]) return g; s += groups[g]; }
            return groups.Length;
        }

        IEnumerator ReadGroup(int g, int token)
        {
            int start = GroupStart(g), end = Mathf.Min(number.Length, start + groups[g]);
            shownFrom = start; shownTo = start;
            var said = new StringBuilder();
            string who = "<color=#" + ColorUtility.ToHtmlStringRGB(Speakers.Col("C")) + ">" + Speakers.Name("C") + ":</color> ";
            for (int i = start; i < end; i++)
            {
                if (token != capToken || locked) yield break;
                shownTo = i + 1;
                said.Append(number[i]).Append(i < end - 1 ? "... " : ".");
                capText.text = who + said;
                var clip = host.voiceOver ? Resources.Load<AudioClip>("VO/digits/" + number[i]) : null;
                if (clip != null) host.PlaySound(clip, 1f);
                Refresh();
                yield return host.Wait(DigitGap);
            }
        }

        // ---------- the whole call scene ----------
        /// <summary>For testing in the editor: the number being dialled.</summary>
        public string TestTyped { get { return typed; } }
        public string TestNumber { get { return number; } }

        public IEnumerator Run(DialSpec spec)
        {
            slips = 0; hard = spec.hard; number = spec.number; groups = spec.groups; read = spec.read; memory = spec.memory; clock = MemoryClock; tryText.color = Color.white;
            badgeText.text = memory ? "MEMORY" : read ? "LISTEN" : hard ? "HARD" : "EASY";
            badgeImg.color = hard ? UIKit.Orange : UIKit.Blue;
            badgeText.color = hard ? UIKit.Ink : Color.white;
            calling.SetActive(false); quiet = 0f; peekBtn.SetActive(false);
            whoName = number == "55688" ? "the taxi line" : number == "110" ? "the police" : number == "0227180000" ? "the car service" : number == "0912668520" ? "the driver" : "Jieying";
            avatar.text = whoName == "Jieying" ? "J" : whoName.Substring(4, 1).ToUpperInvariant();

            for (int r = 0; r < spec.rounds.Count; r++)
            {
                var round = spec.rounds[r];
                typed = ""; locked = false; callRequested = false; masked = false;
                tryText.text = memory ? Mathf.CeilToInt(clock) + " s" : "TRY " + (r + 1);
                msg = ""; msgBad = false;
                shownFrom = shownTo = 0;
                if (read) { masked = true; fuseLeft = 0f; fuseMax = 1f; }
                else if (hard) StartFuse(round.hide); else { fuseLeft = fuseMax = 1f; }

                var caps = new List<Beat>();
                if (r == 0) caps.AddRange(spec.pre);
                caps.AddRange(round.before);
                int token = ++capToken;
                if (read) host.StartCoroutine(CapsThenRead(caps, token));
                else if (caps.Count > 0) host.StartCoroutine(PlayCaps(caps, token));
                Refresh();

                while (!callRequested) { Tick(); yield return null; }

                locked = true; quiet = 0f; peekBtn.SetActive(false);
                yield return Calling(round.result);

                bool last = r >= spec.rounds.Count - 1;
                if (round.result == "answered" || last) break;
                token = ++capToken;
                yield return PlayCaps(round.after, token);
            }
            capToken++;
        }

        IEnumerator Calling(string result)
        {
            calling.SetActive(true);
            callResultImg.gameObject.SetActive(false);
            callStatus.text = "Calling " + whoName + "...";
            float t = 0f; int beeps = 0;
            while (t < 3.3f)
            {
                if (!host.Paused)
                {
                    t += Time.unscaledDeltaTime;
                    if (t > beeps * 1.1f && beeps < 3) { host.Tone(440, 480, 0.42f, 0.05f); Motion.Buzz(120); beeps++; }   // it rings
                    Pulse(ring1, t); Pulse(ring2, t + 0.8f);
                }
                yield return null;
            }
            ring1.localScale = ring2.localScale = Vector3.one;
            callResultImg.gameObject.SetActive(true);
            if (result == "answered")
            {
                callResultImg.color = UIKit.Leaf; callResult.text = "CONNECTED"; callStatus.text = whoName == "Jieying" ? "She answered" : "They answered";
                host.Tone(880, 1320, 0.5f, 0.07f); Motion.Buzz(300);
            }
            else
            {
                callResultImg.color = UIKit.Alarm; callResult.text = result == "declined" ? "CALL DECLINED" : "NO ANSWER"; callStatus.text = "Call ended";
                host.Tone(300, 0, 0.5f, 0.06f); Motion.Buzz(90);
            }
            yield return host.Wait(2.1f);
            calling.SetActive(false);
        }

        static void Pulse(RectTransform r, float t)
        {
            float k = (t % 1.6f) / 1.6f;
            r.localScale = Vector3.one * (1f + k * 1.1f);
            var img = r.GetComponent<Image>();
            var c = img.color; c.a = 0.5f * (1f - k); img.color = c;
        }
    }
}

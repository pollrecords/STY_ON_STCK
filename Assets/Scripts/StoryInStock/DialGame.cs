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
    /// Hard: no glow, the number hides after a few seconds (a Show number button brings it back) and the player can type wrong digits.
    /// </summary>
    public class DialGame
    {
        public readonly GameObject root;
        readonly StoryGame host;

        Text badgeText, tryText, capText, targetText, typedText, msgText;
        Image badgeImg, fuseFill;
        GameObject fuseBar, peekBtn, calling;
        Text callStatus, callResult;
        Image callResultImg;
        RectTransform ring1, ring2;
        readonly Dictionary<string, Image> keyImgs = new Dictionary<string, Image>();
        Image goImg;

        bool hard, locked, callRequested, masked;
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

            var title = UIKit.Label(rt, "Title", "MAKE THE CALL", 84, UIKit.Ink);
            UIKit.Place(title.rectTransform, 0, 190, 1080, 110);

            var badge = UIKit.Box("Badge", rt, UIKit.Blue); badgeImg = badge;
            UIKit.Place(badge.rectTransform, 300, 315, 230, 66);
            badgeText = UIKit.Label(badge.transform, "T", "EASY", 36, Color.white); UIKit.Stretch(badgeText.rectTransform);
            var tryTag = UIKit.Box("Try", rt, UIKit.Coal);
            UIKit.Place(tryTag.rectTransform, 550, 315, 230, 66);
            tryText = UIKit.Label(tryTag.transform, "T", "TRY 1", 36, Color.white); UIKit.Stretch(tryText.rectTransform);

            var cap = UIKit.Box("Caption", rt, Color.white);
            UIKit.Place(cap.rectTransform, 50, 405, 980, 190);
            capText = UIKit.Label(cap.transform, "T", "Type the number on the screen, then press the green button.", 40, UIKit.Ink, FontStyle.Bold, TextAnchor.MiddleLeft, true);
            UIKit.Place(capText.rectTransform, 30, 10, 920, 170);

            var body = UIKit.Box("Body", rt, UIKit.Coal);
            UIKit.Place(body.rectTransform, 40, 620, 1000, 1240);

            var lcd = UIKit.Box("Lcd", body.transform, UIKit.Cream);
            UIKit.Place(lcd.rectTransform, 20, 20, 960, 400);
            var l1 = UIKit.Label(lcd.transform, "L1", "DIAL THIS NUMBER", 28, UIKit.Hex("8A7358"));
            UIKit.Place(l1.rectTransform, 0, 12, 960, 36);
            targetText = UIKit.Label(lcd.transform, "Target", "", 96, UIKit.Ink);
            UIKit.Place(targetText.rectTransform, 0, 46, 960, 110);

            fuseBar = UIKit.Box("Fuse", lcd.transform, UIKit.Hex("E8DCC8")).gameObject;
            UIKit.Place(fuseBar.GetComponent<RectTransform>(), 60, 164, 840, 14);
            fuseFill = UIKit.Box("Fill", fuseBar.transform, UIKit.Plum);
            UIKit.Stretch(fuseFill.rectTransform);
            fuseFill.type = Image.Type.Filled; fuseFill.fillMethod = Image.FillMethod.Horizontal; fuseFill.fillAmount = 1f;

            var peek = UIKit.Btn(lcd.transform, "Peek", "SHOW NUMBER", UIKit.Plum, Color.white, 30);
            UIKit.Place(peek.GetComponent<RectTransform>(), 330, 186, 300, 56);
            peek.onClick.AddListener(delegate { if (!locked && !host.Paused) StartFuse(4f); });
            peekBtn = peek.gameObject;

            var l2 = UIKit.Label(lcd.transform, "L2", "YOUR NUMBER", 28, UIKit.Hex("8A7358"));
            UIKit.Place(l2.rectTransform, 0, 244, 960, 36);
            typedText = UIKit.Label(lcd.transform, "Typed", "", 96, UIKit.Plum);
            UIKit.Place(typedText.rectTransform, 0, 276, 960, 110);

            msgText = UIKit.Label(body.transform, "Msg", "", 34, UIKit.Cream);
            UIKit.Place(msgText.rectTransform, 20, 428, 960, 70);

            // keypad 3 x 4
            string[] ks = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "DEL", "0", "CALL" };
            for (int i = 0; i < 12; i++)
            {
                string k = ks[i];
                int c = i % 3, r = i / 3;
                Color bg = k == "DEL" ? UIKit.Smoke : k == "CALL" ? UIKit.Leaf : Color.white;
                Color fg = (k == "DEL" || k == "CALL") ? Color.white : UIKit.Ink;
                var b = UIKit.Btn(body.transform, "Key" + k, k, bg, fg, (k == "DEL" || k == "CALL") ? 44 : 78);
                UIKit.Place(b.GetComponent<RectTransform>(), 20 + c * 324, 510 + r * 180, 312, 168);
                keyImgs[k] = b.GetComponent<Image>();
                string kk = k;
                b.onClick.AddListener(delegate { OnKey(kk); });
            }
            goImg = keyImgs["CALL"];

            // calling overlay (covers the whole phone body)
            var ov = UIKit.Box("Calling", body.transform, new Color(0.14f, 0.14f, 0.14f, 0.97f));
            UIKit.Stretch(ov.rectTransform);
            calling = ov.gameObject;
            ring1 = MakeRing(ov.transform); ring2 = MakeRing(ov.transform);
            var av = UIKit.Dot("Avatar", ov.transform, UIKit.Plum);
            UIKit.Place(av.rectTransform, 380, 320, 240, 240);
            var j = UIKit.Label(av.transform, "J", "J", 120, Color.white); UIKit.Stretch(j.rectTransform);
            callStatus = UIKit.Label(ov.transform, "Status", "Calling Jieying...", 60, Color.white);
            UIKit.Place(callStatus.rectTransform, 40, 640, 920, 100);
            callResultImg = UIKit.Box("Result", ov.transform, UIKit.Alarm);
            UIKit.Place(callResultImg.rectTransform, 260, 780, 480, 96);
            callResult = UIKit.Label(callResultImg.transform, "T", "NO ANSWER", 48, Color.white); UIKit.Stretch(callResult.rectTransform);
            calling.SetActive(false);
        }

        RectTransform MakeRing(Transform parent)
        {
            var d = UIKit.Dot("Ring", parent, new Color(UIKit.Plum.r, UIKit.Plum.g, UIKit.Plum.b, 0.5f));
            UIKit.Place(d.rectTransform, 380, 320, 240, 240);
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
                if (g > 0) sb.Append("   ");
                for (int q = 0; q < groups[g]; q++, idx++) sb.Append(ch(idx));
            }
            return sb.ToString();
        }

        void Refresh()
        {
            targetText.text = Format(delegate (int i)
            {
                if (masked) return "•";
                bool ok = !hard && i < typed.Length;
                return ok ? "<color=#2FB232>" + number[i] + "</color>" : number[i].ToString();
            });
            typedText.text = Format(delegate (int i)
            {
                return i < typed.Length ? typed[i].ToString() : "<color=#D8CBB8>_</color>";
            });
            msgText.text = msgBad ? "<color=#FF8A78>" + msg + "</color>" : msg;
            fuseBar.SetActive(hard); peekBtn.SetActive(hard);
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
            if (k == "DEL") { if (typed.Length > 0) typed = typed.Substring(0, typed.Length - 1); SetMsg("", false); return; }
            if (k == "CALL") { Call(); return; }

            host.Tone(StoryGame.DtmfLow(k), StoryGame.DtmfHigh(k), 0.11f, 0.05f);
            if (typed.Length >= number.Length) return;
            if (!hard && k[0] != number[typed.Length])
            {
                SetMsg("Not that one. Press the glowing number.", true);
                host.StartCoroutine(host.Shake(keyImgs[k].rectTransform));
                return;
            }
            typed += k;
            SetMsg("", false);
        }

        void Call()
        {
            if (typed.Length < number.Length) { SetMsg("Type the whole number first.", true); return; }
            if (typed != number) { SetMsg("That is not the number. Delete the wrong digits and try again.", true); return; }
            callRequested = true;
        }

        // ---------- per-frame ----------
        void Tick()
        {
            // glow on the key to press (easy) or on CALL when the number is complete
            float p = (Mathf.Sin(Time.unscaledTime * 6f) + 1f) * 0.5f;
            Color glow = Color.Lerp(Color.white, UIKit.Hex("C9B6FF"), p);
            foreach (var kv in keyImgs)
            {
                if (kv.Key == "DEL" || kv.Key == "CALL") continue;
                bool hint = !hard && !locked && typed.Length < number.Length && kv.Key[0] == number[typed.Length];
                kv.Value.color = hint ? glow : Color.white;
            }
            goImg.color = (!hard && !locked && typed.Length == number.Length) ? Color.Lerp(UIKit.Leaf, UIKit.Hex("8CF08E"), p) : UIKit.Leaf;

            if (hard && !masked && !host.Paused)
            {
                fuseLeft -= Time.unscaledDeltaTime;
                if (fuseLeft <= 0f) { masked = true; fuseLeft = 0f; }
            }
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
                    capText.text = "<color=#" + ColorUtility.ToHtmlStringRGB(Speakers.Col(b.who)) + ">" + Speakers.Name(b.who) + ":</color> " + b.text;
                else
                    capText.text = "<i>" + b.text + "</i>";
                yield return host.Wait(1.5f + b.text.Length * 0.045f);
            }
        }

        // ---------- the whole call scene ----------
        public IEnumerator Run(DialSpec spec)
        {
            hard = spec.hard; number = spec.number; groups = spec.groups;
            badgeText.text = hard ? "HARD" : "EASY";
            badgeImg.color = hard ? UIKit.Orange : UIKit.Blue;
            badgeText.color = hard ? UIKit.Ink : Color.white;
            calling.SetActive(false);

            for (int r = 0; r < spec.rounds.Count; r++)
            {
                var round = spec.rounds[r];
                typed = ""; locked = false; callRequested = false; masked = false;
                tryText.text = "TRY " + (r + 1);
                msg = ""; msgBad = false;
                if (hard) StartFuse(round.hide); else { fuseLeft = fuseMax = 1f; }

                var caps = new List<Beat>();
                if (r == 0) caps.AddRange(spec.pre);
                caps.AddRange(round.before);
                int token = ++capToken;
                if (caps.Count > 0) host.StartCoroutine(PlayCaps(caps, token));
                Refresh();

                while (!callRequested) { Tick(); yield return null; }

                locked = true;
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
            callStatus.text = "Calling Jieying...";
            float t = 0f; int beeps = 0;
            while (t < 3.3f)
            {
                if (!host.Paused)
                {
                    t += Time.unscaledDeltaTime;
                    if (t > beeps * 1.1f && beeps < 3) { host.Tone(440, 480, 0.42f, 0.05f); beeps++; }
                    Pulse(ring1, t); Pulse(ring2, t + 0.8f);
                }
                yield return null;
            }
            ring1.localScale = ring2.localScale = Vector3.one;
            callResultImg.gameObject.SetActive(true);
            if (result == "answered")
            {
                callResultImg.color = UIKit.Leaf; callResult.text = "CONNECTED"; callStatus.text = "She answered";
                host.Tone(880, 1320, 0.5f, 0.07f);
            }
            else
            {
                callResultImg.color = UIKit.Alarm; callResult.text = result == "declined" ? "CALL DECLINED" : "NO ANSWER"; callStatus.text = "Call ended";
                host.Tone(300, 0, 0.5f, 0.06f);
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

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace StoryInStock
{
    /// <summary>
    /// What a visitor collects and who helps them: the paths found in each story, the photo album (polaroids),
    /// the "till next episode" card, Austin's little lesson, and Snow the cat (in the store and on stage).
    /// </summary>
    public partial class StoryGame
    {
        // ======================================================== the paths of each story
        /// <summary>One answer of one choice: the paths a visitor can find.</summary>
        class Way { public string chapter = "", text = "", label = ""; }

        readonly Dictionary<string, List<Way>> waysOf = new Dictionary<string, List<Way>>();
        /// <summary>The answers whose episode was played to its end (seenWays), and the ones picked in this episode (nowWays).</summary>
        readonly List<string> seenWays = new List<string>(), nowWays = new List<string>();

        static string NameOf(string who)
        {
            return who == "chen" ? "Uncle Chen" : who == "austin" ? "Austin" : who == "cathy" || who == "snow" ? "Miss Cathy" : who == "lin" ? "Mr. Lin" : who;
        }

        HubCharacter CharOf(string who)
        {
            if (hub == null) return null;
            foreach (var c in hub.characters) if (c != null && c.displayName == NameOf(who)) return c;
            return null;
        }

        /// <summary>Every answer in this person's story, in order, read from the script itself.</summary>
        List<Way> Ways(string who)
        {
            List<Way> list;
            if (waysOf.TryGetValue(who, out list)) return list;
            list = new List<Way>();
            var c = CharOf(who);
            if (c == null) return list;
            foreach (var chapter in Chapters(c))
            {
                var todo = new List<string> { chapter }; var been = new List<string>();
                while (todo.Count > 0)
                {
                    string at = todo[0]; todo.RemoveAt(0);
                    int i;
                    if (been.Contains(at) || !script.labels.TryGetValue(at, out i)) continue;
                    been.Add(at);
                    for (; i < script.beats.Count; i++)
                    {
                        var b = script.beats[i];
                        if (b.kind == BK.End || b.kind == BK.Hub) break;
                        if (b.kind == BK.Goto || b.kind == BK.Tbc) { todo.Add(b.key); break; }
                        if (b.kind != BK.Choice) continue;
                        for (int k = 0; k < b.labels.Length; k++)
                        {
                            bool known = false; foreach (var w in list) if (w.label == b.labels[k]) known = true;
                            if (!known) list.Add(new Way { chapter = chapter, text = b.options[k], label = b.labels[k] });
                            todo.Add(b.labels[k]);
                        }
                        break;
                    }
                }
            }
            waysOf[who] = list;
            return list;
        }

        int WaysFound(string who) { int n = 0; foreach (var w in Ways(who)) if (seenWays.Contains(w.label)) n++; return n; }
        bool StoryComplete(string who) { int n = Ways(who).Count; return n > 0 && WaysFound(who) >= n; }

        /// <summary>The episode was played to its end: the answers picked in it are now "found".</summary>
        void KeepWays()
        {
            foreach (var w in nowWays) if (!seenWays.Contains(w)) seenWays.Add(w);
            nowWays.Clear();
        }

        // ======================================================== small pieces
        static RawImage Picture(Transform parent, string resource, float x, float y, float w, float h)
        {
            var n = UIKit.Node("Picture", parent); UIKit.Place(n, x, y, w, h);
            n.pivot = new Vector2(0.5f, 0.5f); n.anchoredPosition += new Vector2(w * 0.5f, -h * 0.5f);   // turns and grows from its middle
            var ri = n.gameObject.AddComponent<RawImage>(); ri.raycastTarget = false; ri.texture = Resources.Load<Texture2D>(resource); ri.enabled = ri.texture != null;
            return ri;
        }

        /// <summary>A polaroid of this person (or one that still has to develop), with its soft shadow.</summary>
        RawImage Polaroid(Transform parent, string who, bool developed, float x, float y, float w, float tilt)
        {
            float h = w * 840f / 720f;
            var ri = Picture(parent, developed ? "Keepsakes/" + PhotoOf(who) : "Keepsakes/undeveloped", x, y, w, h);
            ri.rectTransform.localEulerAngles = new Vector3(0f, 0f, tilt);
            var s = ri.gameObject.AddComponent<Shadow>(); s.effectColor = new Color(0.16f, 0.08f, 0.1f, 0.35f); s.effectDistance = new Vector2(10f, -14f);
            return ri;
        }

        /// <summary>The photo of this person: the one of the chapter last finished (the 4th part of @keepsake), else their portrait.</summary>
        string PhotoOf(string who)
        {
            string[] k; if (earned.TryGetValue(who, out k) && k.Length > 3 && k[3].Length > 0 && Resources.Load<Texture2D>("Keepsakes/" + k[3]) != null) return k[3];
            return who;
        }

        /// <summary>The store's painted paper wall behind a card screen.</summary>
        static void PaperWall(RectTransform body, Color tint)
        {
            var w = Picture(body, "UI/wood_wall", -20, -20, 1120, 1960); w.uvRect = new Rect(0.02f, 0.02f, 0.96f, 0.96f); w.color = tint; w.name = "Wall";
        }

        /// <summary>A small row of dots: gold = found, pale = still to find.</summary>
        static void PathDots(Transform parent, int found, int all, float cx, float y, Color empty)
        {
            float step = all > 12 ? 26f : 34f, d = step * 0.7f, x = cx - (all - 1) * step * 0.5f;
            for (int i = 0; i < all; i++)
            {
                var rim = UIKit.Dot("Dot", parent, UIKit.Hex("5E3A28")); UIKit.Place(rim.rectTransform, x + i * step - d * 0.5f, y, d, d); rim.raycastTarget = false;
                var dot = UIKit.Dot("In", rim.transform, i < found ? UIKit.Hex("FFC93C") : empty); UIKit.Stretch(dot.rectTransform); dot.raycastTarget = false;
                dot.rectTransform.offsetMin = new Vector2(3, 3); dot.rectTransform.offsetMax = new Vector2(-3, -3);
            }
        }

        // ======================================================== the photo album (in place of the memory wall)
        bool albumPressed, helpPressed;

        IEnumerator DoAlbum()
        {
            testPress = false;
            bool back = false; string open = "";
            while (!back && !testPress)
            {
                var body = CardScreen(Warm);
                PaperWall(body, Color.white);
                CardText(body, "MY PHOTOS", 86, UIKit.Ink, 0, 210, 1080, 110, FontStyle.Bold);
                CardText(body, "Finish a story to get its photo.", 42, UIKit.Hex("5B4A40"), 0, 318, 1080, 64, FontStyle.Normal);
                for (int i = 0; i < KeepsakeWho.Length; i++)
                {
                    string who = KeepsakeWho[i];
                    bool has = earned.ContainsKey(who);
                    float x = i % 2 == 0 ? 80f : 560f, y = 410f + (i / 2) * 640f;
                    var pic = Polaroid(body, who, has, x, y, 440f, i % 3 == 0 ? -2.5f : 2f);
                    if (StoryComplete(who)) Ribbon(pic.transform, "ALL PATHS FOUND", 40, 400, 360, UIKit.Hex("C98A12"));
                    if (!has) { var q = UIKit.Label(pic.transform, "Who", NameOf(who) + "\n<size=34>not yet</size>", 46, UIKit.Cream, FontStyle.Bold, TextAnchor.MiddleCenter, true); UIKit.Place(q.rectTransform, 40, 130, 360, 160); q.supportRichText = true; }
                    int all = Ways(who).Count, found = WaysFound(who);
                    if (all > 0)
                    {
                        CardText(body, found + " of " + all + " paths found", 34, UIKit.Ink, x, y + 520f, 440, 46, FontStyle.Bold);
                        PathDots(body, found, all, x + 220f, y + 568f, UIKit.Hex("E6D9C6"));
                    }
                    var b = UIKit.Btn(body, "Photo " + who, "", new Color(1f, 1f, 1f, 0.004f), Color.clear, 10); UIKit.Place(b.GetComponent<RectTransform>(), x, y, 440, 600);
                    b.onClick.AddListener(delegate { open = who; Motion.Buzz(40); });
                }
                CardButton(body, "BACK", UIKit.Leaf, Color.white, 140, 1730, 800, 140, delegate { back = true; });
                open = "";
                while (!back && open.Length == 0 && !testPress) yield return null;
                if (open.Length > 0)
                {
                    if (earned.ContainsKey(open)) yield return OpenKeepsake(open, "BACK TO MY PHOTOS");
                    else { Toast("Tap " + NameOf(open) + " in the store and finish the story to get this photo.", 3f); yield return null; }
                }
            }
            testPress = false;
        }

        static Image Ribbon(Transform parent, string text, float x, float y, float w, Color col)
        {
            var r = UIKit.Box("Ribbon", parent, col); UIKit.Place(r.rectTransform, x, y, w, 54); r.raycastTarget = false;
            r.rectTransform.localEulerAngles = new Vector3(0f, 0f, -4f);
            var t = UIKit.Label(r.transform, "T", text, 32, Color.white, FontStyle.Bold); UIKit.Stretch(t.rectTransform);
            return r;
        }

        // ======================================================== the end of an episode: "till next episode!"
        /// <summary>"@tbc label | teaser": the episode stops at the best moment. Watch on at once, or go back to the store;
        /// tapping the same customer there carries on at label.</summary>
        IEnumerator DoTbc(Beat b)
        {
            ClearSubtitle(); voice.Stop();
            KeepWays();
            if (currentCustomer.Length > 0) resumeAt[currentCustomer] = b.key;
            if (hub != null) foreach (var c in hub.characters) if (c.displayName == currentCustomer) c.done = false;   // they come back for the rest
            bool go = false;
            yield return EpisodeCard(false, b.text, "", "KEEP WATCHING", delegate (bool on) { go = on; });
            if (go)
            {
                if (currentCustomer.Length > 0) { resumeAt.Remove(currentCustomer); pickedResume = b.key; }
                Goto(b.key);
            }
            else Goto(StoreLabel());
        }

        /// <summary>The end of a chapter: the photo develops, what happens next time, and on to the next chapter or the store.</summary>
        IEnumerator DoEndExhibit(Beat b)
        {
            ShelfDecor.ChaptersDone++;
            LayoutTop(); ClearSubtitle(); voice.Stop();
            KeepWays();
            bool first = !earned.ContainsKey(visitorWho);
            earned[visitorWho] = (string[])keepsake.Clone();
            if (first) newKeepsake = visitorWho;
            nextChapter = "";
            // the chapter that comes next for this customer (after the last one the story starts again)
            var who = CharOf(visitorWho); int step = 0; string next = "", tease = "";
            if (who != null)
            {
                var ch = Chapters(who); chapterStep.TryGetValue(who.displayName, out step);
                if (step > 0 && step < ch.Count && script.labels.ContainsKey(ch[step])) { next = ch[step]; tease = HeadlineAt(next); }
            }
            if (next.Length == 0)
            {
                int all = Ways(visitorWho).Count, found = WaysFound(visitorWho);
                tease = all == 0 ? "See you in the store!" : found < all ? "This story has *" + all + " paths*. You found " + found + ". What if you choose *differently*?" : "You found *every path* in this story!";
            }
            bool go = false;
            yield return EpisodeCard(true, tease, b.text, next.Length > 0 ? "NEXT CHAPTER" : "PLAY AGAIN", delegate (bool on) { go = on; });
            if (go && who != null)
            {
                var ch = Chapters(who);
                pickedWho = currentCustomer = who.displayName; pickedStep = next.Length > 0 ? step : 0; pickedResume = "";
                resumeAt.Remove(who.displayName); chapterStep[who.displayName] = (pickedStep + 1) % Mathf.Max(1, ch.Count); lastChoiceAt = -1;
                headline = ""; LayoutTop();
                Goto(ch[pickedStep]);
            }
            else Goto(StoreLabel());
            ended = false;
        }

        string HeadlineAt(string label)
        {
            int i; if (!script.labels.TryGetValue(label, out i)) return "";
            for (int k = i; k < script.beats.Count && k < i + 40; k++) if (script.beats[k].kind == BK.Headline && script.beats[k].text != "off") return script.beats[k].text;
            return "";
        }

        IEnumerator EpisodeCard(bool chapterEnd, string tease, string note, string onWord, System.Action<bool> answer)
        {
            var col = StoryColor(visitorWho);
            var body = CardScreen(Color.Lerp(col, UIKit.Hex("FFB84D"), 0.45f));
            // sunny rays turning slowly behind the photo
            var rays = UIKit.Node("Rays", body); UIKit.Place(rays, 540, 760, 0, 0);
            for (int i = 0; i < 12; i++)
            {
                var r = UIKit.Node("Ray", rays); r.pivot = new Vector2(0.5f, 0f); r.sizeDelta = new Vector2(230f, 1700f); r.anchoredPosition = Vector2.zero; r.localEulerAngles = new Vector3(0f, 0f, i * 30f);
                var im = r.gameObject.AddComponent<Image>(); im.sprite = UIKit.Grad(); im.raycastTarget = false; im.color = new Color(1f, 0.97f, 0.85f, 0.34f);
            }
            var confetti = new List<RectTransform>();
            Color[] bits = { UIKit.Hex("FFD84A"), UIKit.Hex("FFF6E8"), UIKit.Hex("E5533D"), UIKit.Hex("5C9AF0"), UIKit.Hex("2FB232") };
            for (int i = 0; i < 26; i++)
            {
                var c = UIKit.Box("Bit", body, bits[i % bits.Length], false); c.raycastTarget = false;
                UIKit.Place(c.rectTransform, (i * 173) % 1060, -60f - (i * 97) % 1900, 18 + i % 3 * 7, 30); confetti.Add(c.rectTransform);
            }

            if (episodeNum > 0)
            {
                var pill = UIKit.Box("Episode", body, UIKit.Hex("5E2B1E")); UIKit.Place(pill.rectTransform, 290, 205, 500, 76); pill.raycastTarget = false;
                var pt = UIKit.Label(pill.transform, "T", chapterEnd ? "CHAPTER COMPLETE" : "EPISODE " + episodeNum, 42, Color.white, FontStyle.Bold); UIKit.Stretch(pt.rectTransform);
            }
            // the photo: still developing while the story goes on, finished at the end of the chapter
            var blank = Polaroid(body, visitorWho, false, 330, 552, 420, -4f);
            RawImage done = null;
            if (chapterEnd) { done = Polaroid(body, visitorWho, true, 330, 552, 420, -4f); done.color = new Color(1f, 1f, 1f, 0f); }
            else { var q = UIKit.Label(blank.transform, "Q", "?", 230, UIKit.Hex("FFD84A"), FontStyle.Bold); UIKit.Place(q.rectTransform, 20, 50, 380, 320); }
            var big = CardText(body, "TILL NEXT\nEPISODE!", 120, Color.white, 20, 288, 1040, 270, FontStyle.Bold);
            if (chapterEnd && onWord == "PLAY AGAIN") big.text = "WHAT A\nSTORY!";
            Outline(big, 6f);
            var br = big.rectTransform; br.pivot = new Vector2(0.5f, 0.5f); br.anchoredPosition += new Vector2(520f, -135f);

            var box = UIKit.Box("Next", body, UIKit.Hex("FFF6E8")); UIKit.Place(box.rectTransform, 60, 1085, 960, note.Length > 0 ? 400 : 330); box.raycastTarget = false;
            var tag = UIKit.Box("Tag", box.transform, UIKit.Hex("C8321F")); UIKit.Place(tag.rectTransform, 40, -34, 400, 70); tag.raycastTarget = false; tag.rectTransform.localEulerAngles = new Vector3(0, 0, 2f);
            var tt = UIKit.Label(tag.transform, "T", onWord == "PLAY AGAIN" ? "WHAT IF..." : "NEXT TIME", 44, Color.white, FontStyle.Bold); UIKit.Stretch(tt.rectTransform);
            float ty = 48f;
            if (note.Length > 0)
            {
                var nt = UIKit.Label(box.transform, "Note", note, 36, UIKit.Hex("5B4A40"), FontStyle.Normal, TextAnchor.MiddleCenter, true); UIKit.Place(nt.rectTransform, 40, 46, 880, 140);
                nt.resizeTextForBestFit = true; nt.resizeTextMinSize = 28; nt.resizeTextMaxSize = 36; ty = 190f;
            }
            var te = UIKit.Label(box.transform, "Teaser", Caption.Styled(tease, 1f, "C8321F"), 56, UIKit.Ink, FontStyle.Bold, TextAnchor.MiddleCenter, true);
            UIKit.Place(te.rectTransform, 40, ty, 880, note.Length > 0 ? 190 : 250); te.resizeTextForBestFit = true; te.resizeTextMinSize = 36; te.resizeTextMaxSize = 60;

            int act = 0;
            var on = CardButton(body, onWord, UIKit.Leaf, Color.white, 90, 1525, 900, 170, delegate { act = 1; }); UIKit.LabelOf(on).fontSize = 64;
            CardButton(body, "BACK TO THE STORE", Color.white, UIKit.Ink, 90, 1720, 900, 130, delegate { act = 2; });
            var bits2 = blank.rectTransform; Vector2 home = bits2.anchoredPosition;
            if (fade.color.a > 0.01f) StartCoroutine(Fade(0f, 0.25f));
            Sting("next"); Motion.Buzz(120);
            testPress = false;
            for (float t = 0f; act == 0 && !testPress; t += Time.unscaledDeltaTime)
            {
                rays.localEulerAngles = new Vector3(0f, 0f, t * 9f);
                foreach (var c in confetti)
                {
                    var p = c.anchoredPosition; p.y -= Time.unscaledDeltaTime * (190f + c.sizeDelta.x * 6f); if (p.y < -1960f) p.y = 40f;
                    c.anchoredPosition = p; c.localEulerAngles = new Vector3(0f, 0f, t * 140f + p.x);
                }
                float pop = Mathf.Clamp01(t / 0.45f); pop = 1f + 2.7f * Mathf.Pow(pop - 1f, 3f) + 1.7f * Mathf.Pow(pop - 1f, 2f);   // in with a bounce
                br.localScale = Vector3.one * pop * (1f + 0.02f * Mathf.Sin(t * 3f)); br.localEulerAngles = new Vector3(0f, 0f, 2.5f);
                float drop = 1f - Mathf.Pow(1f - Mathf.Clamp01((t - 0.15f) / 0.5f), 3f);
                var at = home + Vector2.up * (1f - drop) * 900f; var turn = new Vector3(0f, 0f, -4f + Mathf.Sin(t * 1.6f) * 1.5f + (1f - drop) * 40f);
                bits2.anchoredPosition = at; bits2.localEulerAngles = turn;
                if (done != null) { done.rectTransform.anchoredPosition = at; done.rectTransform.localEulerAngles = turn; done.color = new Color(1f, 1f, 1f, Mathf.Clamp01((t - 1f) / 1.6f)); }
                on.transform.localScale = Vector3.one * (1f + 0.025f * Mathf.Sin(t * 4f));
                yield return null;
            }
            testPress = false;
            answer(act == 1);
            yield return Fade(1f, 0.35f);
            if (act == 1) StartCoroutine(Fade(0f, 0.5f));
        }

        // ======================================================== Austin explains the game
        [Tooltip("On = Austin explains the game the first time the store opens. Off = only the HOW TO PLAY buttons open it.")]
        public bool lessonOpensByItself = false;
        bool lessonSeen;
        static readonly string[] Lesson =
        {
            "G'day! I'm Austin. New here? No worries, mate. I'll show you how it works.",
            "See someone in the store you'd like to meet? Just tap them, and their story begins.",
            "Then sit back, watch, and listen. Want to go faster? Tap the screen.",
            "Sometimes, you get to decide. Tap the answer you like. The gold one shows you more of the story!",
            "Sometimes, you use the phone like it's your own hand. Push it forward to give. Pull it back to take. Or just press the big button. Easy!",
            "Need a break? Tap the two little bars at the top. Want bigger words? Tap the letter A.",
            "That's it, mate! Go on, say hello to someone. They've been waiting for you!",
        };
        static readonly string[] LessonTitle = { "WELCOME!", "TAP A PERSON", "WATCH AND LISTEN", "CHOOSE", "MOVE THE PHONE", "PAUSE AND BIG WORDS", "HAVE FUN!" };
        static readonly string[] LessonPose = { "@wave", "@point", "@smile", "@idea", "@tell", "@explain", "@wave" };

        IEnumerator DoLesson()
        {
            lessonSeen = true;
            testPress = false;
            int at = 0, shown = -1; bool quit = false;
            RectTransform finger = null, phone = null; Text said = null; float since = 0f; string words = "";
            while (at < Lesson.Length && !quit)
            {
                if (shown != at)
                {
                    shown = at; since = 0f; finger = phone = null;
                    var body = CardScreen(Warm); PaperWall(body, Color.white);
                    CardText(body, "HOW TO PLAY   " + (at + 1) + " / " + Lesson.Length, 38, UIKit.Hex("5B4A40"), 0, 212, 1080, 50, FontStyle.Bold);
                    CardText(body, LessonTitle[at], 78, UIKit.Ink, 0, 258, 1080, 96, FontStyle.Bold);
                    var show = UIKit.Box("Show", body, UIKit.Hex("3A2A33")); UIKit.Place(show.rectTransform, 70, 362, 940, 560); show.raycastTarget = false;
                    LessonPicture(at, show.transform, out finger, out phone);
                    // Austin himself, at the bottom left
                    Texture tex = null; Rect uv = new Rect(0, 0, 1, 1);
                    if (stageLib != null) foreach (var e in stageLib.Group("char", "austin")) if (e.texture != null && (tex == null || e.layer.EndsWith(LessonPose[at]))) { tex = e.texture; uv = e.crop; }
                    if (tex != null)
                    {
                        var an = UIKit.Node("Austin", body); float ah = 1180f, aw = ah * tex.width * uv.width / Mathf.Max(1f, tex.height * uv.height);
                        UIKit.Place(an, 285f - aw * 0.5f, 1215, aw, ah); var ri = an.gameObject.AddComponent<RawImage>(); ri.texture = tex; ri.uvRect = uv; ri.raycastTarget = false;
                    }
                    var bub = UIKit.Box("Bubble", body, Color.white); UIKit.Place(bub.rectTransform, 50, 940, 980, 290); bub.raycastTarget = false;
                    said = UIKit.Label(bub.transform, "T", "", 50, UIKit.Ink, FontStyle.Bold, TextAnchor.MiddleCenter, true); UIKit.Stretch(said.rectTransform);
                    said.rectTransform.offsetMin = new Vector2(30, 12); said.rectTransform.offsetMax = new Vector2(-30, -12); said.resizeTextForBestFit = true; said.resizeTextMinSize = 34; said.resizeTextMaxSize = 54;
                    words = Lesson[at]; said.text = words;
                    CardButton(body, at == Lesson.Length - 1 ? "LET'S GO!" : "NEXT", UIKit.Leaf, Color.white, 560, 1290, 460, 220, delegate { at++; });
                    if (at > 0) CardButton(body, "BACK", Color.white, UIKit.Ink, 560, 1540, 460, 130, delegate { at--; });
                    if (at < Lesson.Length - 1) CardButton(body, "SKIP", UIKit.Hex("E9DFD0"), UIKit.Ink, 560, 1700, 460, 130, delegate { quit = true; });
                    if (fade.color.a > 0.01f) StartCoroutine(Fade(0f, 0.3f));
                    voice.Stop();
                    var clip = voiceOver ? Resources.Load<AudioClip>("VO/austin/" + Caption.VoiceKey(Caption.Plain(words))) : null;
                    if (clip != null) PlayVoiceLine(clip);
                }
                since += Time.unscaledDeltaTime;
                if (voice.isPlaying) lastInput = Time.unscaledTime;   // he is still talking: nobody has left
                if (finger != null) { float k = Mathf.Repeat(since, 1.3f) / 1.3f; finger.localScale = Vector3.one * (0.6f + 0.9f * k); finger.GetComponent<Image>().color = new Color(1f, 0.85f, 0.29f, 0.85f * (1f - k)); }
                if (phone != null) { float k = Mathf.Sin(since * 2.2f); phone.localScale = Vector3.one * (1f + 0.22f * k); phone.anchoredPosition = new Vector2(phone.anchoredPosition.x, 20f + 60f * k); }
                if (testPress) { testPress = false; at++; }
                yield return null;
            }
            voice.Stop(); testPress = false;
        }

        void LessonPicture(int step, Transform box, out RectTransform finger, out RectTransform phone)
        {
            finger = phone = null;
            if (step == 0 || step == 6) { if (step == 0) Picture(box, "UI/logo_white", 130, 80, 680, 400).gameObject.AddComponent<AspectFix>(); else for (int i = 0; i < 4; i++) Polaroid(box, KeepsakeWho[i], true, 30 + i * 215, 130 + i % 2 * 40, 235, i % 2 == 0 ? -5f : 4f); }
            else if (step == 1 || step == 2)
            {
                // the store itself (or the people's photos while it still opens)
                if (hubRT != null && hub != null && step == 1)
                {
                    var n = UIKit.Node("Store", box); UIKit.Place(n, 12, 12, 916, 536); var ri = n.gameObject.AddComponent<RawImage>(); ri.texture = hubRT; ri.raycastTarget = false;
                    float part = 536f / 916f * hubRT.width / hubRT.height; ri.uvRect = new Rect(0f, 0.4f, 1f, part);
                }
                else Polaroid(box, step == 1 ? "chen" : "cathy", true, 270, 26, 400, 0f);
                finger = Finger(box, 470, 300);
            }
            else if (step == 3)
            {
                LessonCard(box, "Help him", true, 70); LessonCard(box, "Say nothing", false, 330);
                finger = Finger(box, 780, 190);
            }
            else if (step == 4)
            {
                var ph = UIKit.Box("Phone", box, UIKit.Hex("E9E2F5")); phone = ph.rectTransform; ph.raycastTarget = false;
                phone.anchorMin = phone.anchorMax = phone.pivot = new Vector2(0.5f, 0.5f); phone.sizeDelta = new Vector2(170, 300); phone.anchoredPosition = new Vector2(-230f, 0f);
                var sc = UIKit.Box("Screen", ph.transform, UIKit.Plum); UIKit.Stretch(sc.rectTransform); sc.rectTransform.offsetMin = new Vector2(14, 30); sc.rectTransform.offsetMax = new Vector2(-14, -30); sc.raycastTarget = false;
                var or = UIKit.Label(box, "Or", "or", 46, UIKit.Cream, FontStyle.Bold); UIKit.Place(or.rectTransform, 410, 250, 90, 60);
                var bt = UIKit.Box("Button", box, UIKit.Leaf); UIKit.Place(bt.rectTransform, 520, 210, 360, 140); bt.raycastTarget = false;
                var l = UIKit.Label(bt.transform, "T", "GIVE IT", 56, Color.white, FontStyle.Bold); UIKit.Stretch(l.rectTransform);
                finger = Finger(box, 700, 280);
            }
            else
            {
                string[] ic = { "hud_pause", "hud_a" }, cap = { "PAUSE", "BIG WORDS" };
                for (int i = 0; i < 2; i++)
                {
                    var c = UIKit.Box("Key", box, UIKit.Cream); UIKit.Place(c.rectTransform, 130 + i * 400, 100, 280, 260); c.raycastTarget = false;
                    var im = Icon(c.transform, ic[i], 50f); im.color = UIKit.Hex("3A2A33");
                    if (im.texture == null) { im.enabled = false; var l = UIKit.Label(c.transform, "T", i == 0 ? "II" : "A+", 120, UIKit.Ink, FontStyle.Bold); UIKit.Stretch(l.rectTransform); }
                    var t = UIKit.Label(box, "Cap", cap[i], 46, UIKit.Cream, FontStyle.Bold); UIKit.Place(t.rectTransform, 90 + i * 400, 390, 360, 70);
                }
            }
        }

        static void LessonCard(Transform box, string text, bool gold, float y)
        {
            var c = UIKit.Box("Card", box, gold ? MoreCard : ChoiceCard); UIKit.Place(c.rectTransform, gold ? 70 : 130, y, gold ? 800 : 680, gold ? 220 : 160); c.raycastTarget = false;
            var l = UIKit.Label(c.transform, "T", text, gold ? 68 : 54, UIKit.Ink, FontStyle.Bold); UIKit.Stretch(l.rectTransform);
        }

        static RectTransform Finger(Transform box, float x, float y)
        {
            var d = UIKit.Dot("Tap", box, UIKit.Hex("FFD84A")); d.raycastTarget = false; UIKit.Place(d.rectTransform, x - 70, y - 70, 140, 140);
            d.rectTransform.pivot = new Vector2(0.5f, 0.5f); d.rectTransform.anchoredPosition += new Vector2(70f, -70f);
            return d.rectTransform;
        }

        /// <summary>Austin says this line (if it was recorded). Returns how long it takes.</summary>
        public float SayAustin(string words)
        {
            var clip = voiceOver ? Resources.Load<AudioClip>("VO/austin/" + Caption.VoiceKey(Caption.Plain(words))) : null;
            voice.Stop(); guide.Stop();
            if (clip == null) return 0f;
            PlayVoiceLine(clip); return clip.length / Mathf.Max(0.1f, voice.pitch);
        }
        public void HushAustin() { voice.Stop(); }
        public bool Talking { get { if (voice.isPlaying) lastInput = Time.unscaledTime; return voice.isPlaying; } }

        /// <summary>A person's picture in this pose ("@explain").</summary>
        public bool PersonPicture(string who, string pose, out Texture tex, out Rect uv)
        {
            tex = null; uv = new Rect(0, 0, 1, 1);
            if (stageLib != null) foreach (var e in stageLib.Group("char", who)) if (e.texture != null && (tex == null || e.layer.EndsWith(pose))) { tex = e.texture; uv = e.crop; }
            return tex != null;
        }

        // ======================================================== Snow
        /// <summary>Snow's voice: which of his sounds goes with the words ("Meow?", "Meow...", "Purrr...").</summary>
        public static string SnowSound(string text)
        {
            string t = text.ToLowerInvariant();
            if (t.Contains("purr")) return "VO/snow/purr";
            return t.EndsWith("?") ? "VO/snow/meow_ask" : t.EndsWith("...") ? "VO/snow/meow_long" : t.EndsWith("!") ? "VO/snow/meow" : "VO/snow/meow_soft";
        }

        void SnowSay(string text, float vol = 1f)
        {
            var clip = Resources.Load<AudioClip>(SnowSound(text));
            if (clip != null) sfx.PlayOneShot(clip, vol);
        }

        int lastPet = -1;
        /// <summary>Snow is on stage and was touched: he answers (the next tap goes on with the story).</summary>
        bool PetSnow(Vector2 screen)
        {
            if (stageView == null || lastPet == beatIndex || !stageView.HitActor(screen, "snow")) return false;
            lastPet = beatIndex;
            if (!voice.isPlaying) SnowSay(Random.value < 0.5f ? "Meow?" : "Meow.");
            stageView.Beckon(); Motion.Buzz(50);
            return true;
        }

        LayerArt snowArt; Vector3 snowHome; bool snowAwake; float snowT;
        static readonly Vector3 SnowSpot = new Vector3(-0.17f, 1.02f, 1.36f);
        const float SnowHeight = 0.26f;

        /// <summary>Snow is lost until Miss Cathy's story is finished; after that he naps on the counter (only to look at: he is picked up in his own story).</summary>
        void BuildHubSnow()
        {
            snowArt = null;
            if (hub == null || Resources.Load<Texture2D>("UI/loading_cat_sleep") == null) return;
            Transform like = null;
            foreach (var t in hub.GetComponentsInChildren<Transform>(true)) if (t.name == "Notebook" && t.GetComponent<LayerArt>() != null) like = t;
            if (like == null) return;
            var go = Instantiate(like.gameObject, like.parent); go.name = "SNOW (naps on the counter)";
            foreach (var c in go.GetComponents<HubClickable>()) DestroyImmediate(c);
            snowArt = go.GetComponent<LayerArt>();
            snowArt.crop = new Rect(0, 0, 1, 1); snowArt.label = ""; snowArt.color = Color.white; snowArt.pivot = LayerArt.Pivot.Bottom; snowArt.height = SnowHeight; snowArt.flipX = false;
            go.transform.position = snowHome = SnowSpot;
            SnowPose(false);
        }

        void SnowPose(bool awake)
        {
            snowAwake = awake; snowT = 0f;
            if (snowArt == null) return;
            snowArt.art = Resources.Load<Texture2D>(awake ? "UI/loading_cat" : "UI/loading_cat_sleep"); snowArt.Apply();
        }

        void UpdateHubSnow()
        {
            if (snowArt == null) return;
            bool home = earned.ContainsKey("cathy");
            if (snowArt.gameObject.activeSelf != home) snowArt.gameObject.SetActive(home);
            if (!home) return;
            snowT += Time.unscaledDeltaTime;
            var tr = snowArt.transform;
            float hop = snowAwake && snowT < 0.45f ? Mathf.Sin(snowT / 0.45f * Mathf.PI) * 0.07f : 0f;
            tr.position = snowHome + Vector3.up * hop;
            tr.localScale = new Vector3(1f, 1f + Mathf.Sin(Time.unscaledTime * (snowAwake ? 3f : 1.7f)) * (snowAwake ? 0.012f : 0.022f), 1f);   // breathing
            if (!snowAwake && snowT > (snowNaps == 0 ? 1.1f : 25f)) { snowNaps++; SnowPose(true); SnowSay(snowNaps == 1 ? "Meow!" : "Meow?", 0.7f); }
            else if (snowAwake && snowT > 12f) SnowPose(false);
        }
        int snowNaps;

        /// <summary>The story jumped away: nothing of this file stays on screen.</summary>
        void AlbumAbort()
        {
            albumPressed = helpPressed = false; nowWays.Clear();
        }

        // ======================================================== the loading screen: Snow sleeps, and wakes when the store is ready
        CanvasGroup loadGroup; RawImage loadPic; readonly Text[] loadZ = new Text[3];
        Texture2D catSleep, catUp; float loadAt, wakeAt = -1f;

        void BuildLoading()
        {
            var bg = UIKit.Box("Loading", stage, new Color(0.17f, 0.13f, 0.2f, 1f), false); UIKit.Stretch(bg.rectTransform);
            loadingRoot = bg.gameObject; loadGroup = loadingRoot.AddComponent<CanvasGroup>();
            catSleep = Resources.Load<Texture2D>("UI/loading_cat_sleep"); catUp = Resources.Load<Texture2D>("UI/loading_cat");
            // a warm lamp over the counter he sleeps on
            for (int i = 0; i < 9; i++)
            {
                float d = 1150f - i * 105f; var glow = UIKit.Dot("Lamp", bg.transform, new Color(1f, 0.74f, 0.4f, 0.035f)); glow.raycastTarget = false; UIKit.Place(glow.rectTransform, 540f - d * 0.5f, 900f - d * 0.5f, d, d);
            }
            Picture(bg.transform, "UI/wood_shelf", 110, 1080, 860, 128);
            var n = UIKit.Node("Snow", bg.transform); n.anchorMin = n.anchorMax = new Vector2(0.5f, 0.5f); n.pivot = new Vector2(0.5f, 0f);
            n.sizeDelta = new Vector2(530f, 336f); n.anchoredPosition = new Vector2(0f, -168f); loadCat = n;
            loadPic = n.gameObject.AddComponent<RawImage>(); loadPic.texture = catSleep; loadPic.raycastTarget = false; loadPic.enabled = catSleep != null;
            for (int i = 0; i < 3; i++) { loadZ[i] = UIKit.Label(bg.transform, "Z", "z", 70 + i * 24, UIKit.Cream, FontStyle.Bold); UIKit.Place(loadZ[i].rectTransform, 300, 740, 120, 120); }
            loadText = UIKit.Label(bg.transform, "T", "", 46, UIKit.Cream, FontStyle.Bold);
            UIKit.Place(loadText.rectTransform, 40, 1260, 1000, 80);
            loadingRoot.SetActive(false);
        }

        /// <summary>On: he sleeps. Off: he wakes up (a hop and a meow), then the screen opens. now: gone at once.</summary>
        void ShowLoading(bool on, bool now = false)
        {
            if (loadingRoot == null) return;
            if (on)
            {
                loadingOn = true; wakeAt = -1f; loadAt = Time.unscaledTime;
                loadGroup.alpha = 1f; loadingRoot.SetActive(true); loadingRoot.transform.SetAsLastSibling();
                if (loadPic != null) loadPic.texture = catSleep;
                loadText.text = "Opening the store."; loadCat.localScale = Vector3.one; loadCat.anchoredPosition = new Vector2(0f, -168f);
            }
            else if (!loadingOn || now) { loadingOn = false; loadingRoot.SetActive(false); }
            else if (wakeAt < 0f) wakeAt = Mathf.Max(Time.unscaledTime, loadAt + 1.4f);   // everyone gets to see him sleep for a moment
        }

        bool loadMeow;
        void UpdateLoading()
        {
            if (!loadingOn || loadingRoot == null) return;
            float now = Time.unscaledTime, t = now - loadAt;
            bool up = wakeAt >= 0f && now >= wakeAt; float w = up ? now - wakeAt : 0f;
            if (!up)
            {
                loadMeow = false;
                loadCat.localScale = new Vector3(1f + Mathf.Sin(t * 1.9f) * 0.008f, 1f + Mathf.Sin(t * 1.9f) * 0.035f, 1f);   // slow, sleepy breathing
                loadCat.anchoredPosition = new Vector2(0f, -168f);
                loadText.text = "Opening the store" + "...".Substring(0, 1 + (int)(t * 2f) % 3);
            }
            else
            {
                if (!loadMeow) { loadMeow = true; if (loadPic != null) loadPic.texture = catUp; SnowSay("Meow!"); Motion.Buzz(40); loadText.text = "Snow is up. We're open!"; }
                float hop = w < 0.4f ? Mathf.Sin(w / 0.4f * Mathf.PI) : 0f, land = w > 0.4f && w < 0.65f ? Mathf.Sin((w - 0.4f) / 0.25f * Mathf.PI) : 0f;
                loadCat.anchoredPosition = new Vector2(0f, -168f + hop * 90f);
                loadCat.localScale = new Vector3(1f + land * 0.07f - hop * 0.04f, 1f - land * 0.1f + hop * 0.08f, 1f);
                loadGroup.alpha = 1f - Mathf.Clamp01((w - 0.95f) / 0.35f);
                if (w > 1.3f) { loadingOn = false; loadingRoot.SetActive(false); }
            }
            for (int i = 0; i < 3; i++)
            {
                float k = Mathf.Repeat(t * 0.45f + i / 3f, 1f);
                loadZ[i].color = new Color(1f, 0.965f, 0.91f, up ? 0f : Mathf.Sin(k * Mathf.PI) * 0.9f);
                loadZ[i].rectTransform.anchoredPosition = new Vector2(330f - k * 110f + Mathf.Sin(k * 6f) * 18f, -800f + k * 260f);
                loadZ[i].rectTransform.localEulerAngles = new Vector3(0f, 0f, 12f * Mathf.Sin(k * 5f));
            }
        }
    }

    /// <summary>Keeps a picture's own shape inside the box it was placed in.</summary>
    public class AspectFix : MonoBehaviour
    {
        void Start()
        {
            var ri = GetComponent<RawImage>(); var r = (RectTransform)transform; if (ri == null || ri.texture == null) return;
            float a = ri.texture.width / (float)ri.texture.height, w = r.sizeDelta.x, h = r.sizeDelta.y;
            r.sizeDelta = w / h > a ? new Vector2(h * a, h) : new Vector2(w, w / a);
        }
    }
}

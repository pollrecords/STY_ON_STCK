using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace StoryInStock
{
    public enum BK
    {
        Scene, Char, Badge, Line, Dir, Button, FadeOut, FadeIn, Wait, Cine, Video,
        Music, Sfx, Select, Choice, Goto, Dial, Restock, End, Task,
        Photo, ShowPhoto, Unlock, If, Stage, Cinematic, Hub,
        Fish, Chop, Ivr, PhoneNote, Recall, Ambience, Prop, Trans, Memorize, Walk,
        // the exhibition version: narrator stings, phone gestures, the keepsake card and the visitor's turn
        Gesture, Hold, Headline, Keepsake, Question, Pass, Pick, Attract, Reset, Sting, Next, IfExhibit,
        // episodes: a cliffhanger sends you back to the store; the customer picks up there next time
        Episode, Tbc,
        // the real-world map walk (MapGame.cs) and finding things on the shelves (FindGame.cs)
        Map, Find
    }

    /// <summary>One step of the story. The story is a flat list of these, played top to bottom.</summary>
    public class Beat
    {
        public BK kind;
        public string who = "";
        public string text = "";
        public string key = "";
        public float num;
        public string[] options;
        public string[] labels;
        public DialSpec dial;
        public int id; // running number of spoken lines, used to find voice-over clips (Resources/VO/001.wav)
        public string voice = ""; // "@voice name" before a line: plays Resources/VO/name with it (wins over the number)
    }

    public class DialRound
    {
        public string result = "noanswer"; // noanswer | declined | answered
        public float hide = 7f;            // seconds the number stays visible on hard
        public List<Beat> before = new List<Beat>();
        public List<Beat> after = new List<Beat>();
    }

    public class DialSpec
    {
        public bool hard;
        public bool read;                  // "@dial read": the number is hidden and Uncle Chen reads it out loud, group by group
        public bool memory;                // "@dial memory": a short look, then the whole number from memory, against the clock
        public string number = "5550142";
        public int[] groups = { 3, 4 };
        public List<Beat> pre = new List<Beat>();
        public List<DialRound> rounds = new List<DialRound>();
    }

    public class StoryScript
    {
        public List<Beat> beats = new List<Beat>();
        public Dictionary<string, int> labels = new Dictionary<string, int>();
    }

    public static class Speakers
    {
        public static string Name(string code)
        {
            switch (code)
            {
                case "T": return "Narrator";
                case "C": return "Uncle Chen";
                case "P": return "Player";
                case "J": return "Jieying";
                case "B": return "Best Friend";
                case "K": return "Miss Cathy";
                case "L": return "Cat Lady";
                case "N": return "Snow";
                case "A": return "Austin";
                case "D": return "Driver";
                case "U": return "Bully";
                case "O": return "Officer";
                case "S": return "Boss";
                case "V": return "Automated Voice";
                case "W": return "Woman";
                case "R": return "Restaurant Worker";
                case "M": return "Man";
                case "X": return "Unknown Woman";
                case "G": return "Mr. Lin";
                case "E": return "Wife";
                default: return code;
            }
        }

        public static Color Col(string code)
        {
            switch (code)
            {
                case "T": return UIKit.Hex("2B2233");
                case "C": return UIKit.Hex("F2896B");
                case "P": return UIKit.Hex("9B6FD6");
                case "J": return UIKit.Hex("4B4BE8");
                case "B": return UIKit.Hex("2E9E7E");
                case "K": case "L": return UIKit.Hex("D9588F");
                case "N": return UIKit.Hex("C98B2E");
                case "A": return UIKit.Hex("D99A1F");
                case "D": return UIKit.Hex("3E4A5C");
                case "U": return UIKit.Hex("8C2F2F");
                case "O": return UIKit.Hex("2F4F8C");
                case "S": return UIKit.Hex("4A4A4A");
                case "V": return UIKit.Hex("6B7B8C");
                case "X": return UIKit.Hex("C77DA8");
                case "G": return UIKit.Hex("5E7A3A");
                case "E": return UIKit.Hex("C0607A");
                default: return UIKit.Hex("6E6259");
            }
        }
    }

    /// <summary>Story text with *stars* around the words to highlight (the AI-story captions).</summary>
    public static class Caption
    {
        /// <summary>The words without the stars (for the history log and the small captions).</summary>
        public static string Plain(string s) { return string.IsNullOrEmpty(s) ? "" : s.Replace("*", ""); }

        /// <summary>
        /// Rich text for a caption: *starred* words in the highlight colour, and only the first 'part' (0..1) visible,
        /// word by word (the rest is kept invisible so the text does not jump while it types out).
        /// </summary>
        public static string Styled(string raw, float part, string hi)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            string plain = Plain(raw);
            int n = Mathf.CeilToInt(plain.Length * Mathf.Clamp01(part));
            if (n < plain.Length) { int sp = plain.IndexOf(' ', n); n = sp < 0 ? plain.Length : sp; }
            var sb = new System.Text.StringBuilder();
            bool high = false; int seen = 0;
            var seg = new System.Text.StringBuilder();
            System.Action<bool, bool> flush = delegate (bool h, bool visible)
            {
                if (seg.Length == 0) return;
                if (!visible) sb.Append("<color=#00000000>").Append(seg).Append("</color>");
                else if (h) sb.Append("<color=#").Append(hi).Append(">").Append(seg).Append("</color>");
                else sb.Append(seg);
                seg.Length = 0;
            };
            bool vis = true;
            foreach (char c in raw)
            {
                if (c == '*') { flush(high, vis); high = !high; continue; }
                bool v = seen < n;
                if (v != vis) { flush(high, vis); vis = v; }
                seg.Append(c); seen++;
            }
            flush(high, vis);
            return sb.ToString();
        }

        /// <summary>The narrator's recorded line for this text: Resources/VO/narrator/(key).</summary>
        public static string VoKey(string text)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char ch in text.ToLowerInvariant())
            {
                if ((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9')) sb.Append(ch);
                else if (sb.Length > 0 && sb[sb.Length - 1] != '_') sb.Append('_');
            }
            string k = sb.ToString();
            if (k.Length > 60) k = k.Substring(0, 60);
            return k.Trim('_');
        }

        static System.Text.RegularExpressions.Regex keyRx;

        /// <summary>Words to highlight by themselves (Resources/Story/keywords.txt), longest first.</summary>
        public static void SetKeywords(IEnumerable<string> words)
        {
            var list = new List<string>();
            foreach (var w in words) { string t = w.Trim(); if (t.Length > 0 && !t.StartsWith("//")) list.Add(t); }
            list.Sort((a, b) => b.Length.CompareTo(a.Length));
            if (list.Count == 0) { keyRx = null; return; }
            var parts = new List<string>();
            foreach (var w in list) parts.Add(System.Text.RegularExpressions.Regex.Escape(w).Replace("'", "['’]"));
            keyRx = new System.Text.RegularExpressions.Regex(@"(?<![\w*])(" + string.Join("|", parts.ToArray()) + @")(?![\w*])",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);
        }

        /// <summary>Stars the story's keywords in a line that has none of its own (at most 3), so they light up.</summary>
        public static string AutoStar(string text)
        {
            if (keyRx == null || string.IsNullOrEmpty(text) || text.IndexOf('*') >= 0) return text;
            int n = 0;
            return keyRx.Replace(text, m => ++n <= 3 ? "*" + m.Value + "*" : m.Value);
        }

        /// <summary>The clip name for a character's line (VO/player, VO/chen, VO/austin): the first words, then a hash of
        /// the whole line, so two long lines that start the same never share a clip. Same as make_vo.py's voice_key.</summary>
        public static string VoiceKey(string text)
        {
            string full = VoKeyFull(text);
            uint h = 2166136261;
            foreach (char ch in full) { h ^= ch; h *= 16777619; }
            string head = full.Length > 40 ? full.Substring(0, 40).Trim('_') : full;
            return head + "_" + h.ToString("x8");
        }

        static string VoKeyFull(string text)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char ch in text.ToLowerInvariant())
            {
                if ((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9')) sb.Append(ch);
                else if (sb.Length > 0 && sb[sb.Length - 1] != '_') sb.Append('_');
            }
            return sb.ToString().Trim('_');
        }

        /// <summary>The voice folder of a speaker who has generated lines, or null.</summary>
        public static string VoiceFolder(string who)
        {
            switch (who)
            {
                case "P": return "player"; case "C": return "chen"; case "A": return "austin";
                case "J": return "jieying";
                case "K": case "L": return "cathy";   // Miss Cathy, the cat lady (K at the shop, L at her door)
                case "B": return "friend"; case "D": return "driver";
                case "G": return "lin"; case "E": return "wife";
                case "X": return "woman";   // the young woman in the player's memory
                case "U": return "bully"; case "S": return "boss"; case "O": return "police";
                case "W": return "wrong"; case "R": return "restaurant"; case "M": return "wrong2";
                default: return null;
            }
        }
    }

    /// <summary>
    /// Reads the story text format (see Resources/Story/chapter1.txt).
    /// "C: hello" is a spoken line, "(He smiles.)" is a direction, "@command ..." is an action.
    /// </summary>
    public static class ScriptParser
    {
        static float F(string s, float def)
        {
            float v;
            return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : def;
        }

        public static StoryScript Parse(string src)
        {
            var s = new StoryScript();
            DialSpec dial = null;
            DialRound round = null;
            List<Beat> sink = null;
            int voId = 0;
            string nextVoice = "";

            foreach (var raw in src.Replace("\r", "").Split('\n'))
            {
                string line = raw.Trim().Replace('\'', '’');
                if (line.Length == 0 || line.StartsWith("//") || line == ".") continue;

                if (line.StartsWith("@voice ")) { nextVoice = line.Substring(7).Trim(); continue; }
                if (line[0] != '@')
                {
                    Beat b;
                    if (line.Length > 2 && line[1] == ':' && char.IsLetter(line[0]))
                    {
                        bool narrator = line[0] == 'T';   // the narrator's lines have their own clips (VO/narrator), not a number
                        if (!narrator) voId++;
                        b = new Beat { kind = BK.Line, who = line.Substring(0, 1), text = line.Substring(2).Trim(), id = narrator ? 0 : voId, voice = nextVoice };
                        nextVoice = "";
                    }
                    else
                    {
                        string t = line;
                        if (t[0] != '(' && t[0] != '[') t = "(" + t + ")";
                        b = new Beat { kind = BK.Dir, text = t };
                    }
                    (sink ?? s.beats).Add(b);
                    continue;
                }

                int sp = line.IndexOf(' ');
                string cmd = sp < 0 ? line.Substring(1) : line.Substring(1, sp - 1);
                string rest = sp < 0 ? "" : line.Substring(sp + 1).Trim();

                switch (cmd)
                {
                    case "label": s.labels[rest] = s.beats.Count; break;
                    case "goto": s.beats.Add(new Beat { kind = BK.Goto, key = rest }); break;
                    case "scene":
                    {
                        int i = rest.IndexOf(' ');
                        s.beats.Add(new Beat { kind = BK.Scene, key = i < 0 ? rest : rest.Substring(0, i), text = i < 0 ? "" : rest.Substring(i + 1).Trim() });
                        break;
                    }
                    case "char": s.beats.Add(new Beat { kind = BK.Char, key = rest }); break;
                    case "badge": s.beats.Add(new Beat { kind = BK.Badge, text = rest }); break;
                    case "button": s.beats.Add(new Beat { kind = BK.Button, text = rest }); break;
                    case "fadeout": s.beats.Add(new Beat { kind = BK.FadeOut, num = F(rest, 0.6f) }); break;
                    case "fadein": s.beats.Add(new Beat { kind = BK.FadeIn, num = F(rest, 0.6f) }); break;
                    case "wait": s.beats.Add(new Beat { kind = BK.Wait, num = F(rest, 1f) }); break;
                    case "cine":
                    {
                        // @cine key | caption text | seconds
                        var p = rest.Split('|');
                        s.beats.Add(new Beat
                        {
                            kind = BK.Cine,
                            key = p[0].Trim(),
                            text = p.Length > 1 ? p[1].Trim() : "",
                            num = p.Length > 2 ? F(p[2].Trim(), 4f) : 4f
                        });
                        break;
                    }
                    case "video": s.beats.Add(new Beat { kind = BK.Video, key = rest }); break;
                    case "hub": s.beats.Add(new Beat { kind = BK.Hub, key = rest.Length > 0 ? rest : "store" }); break; // the store: wait for the player to pick a customer
                    case "cinematic": s.beats.Add(new Beat { kind = BK.Cinematic, key = rest }); break; // plays the scene Cine_<key>
                    case "music": s.beats.Add(new Beat { kind = BK.Music, key = rest }); break;
                    case "trans": s.beats.Add(new Beat { kind = BK.Trans, key = rest }); break;       // @trans dip|white|wipe|blink, then change the shot
                    case "ambience": s.beats.Add(new Beat { kind = BK.Ambience, key = rest }); break; // @ambience name 0.4 | stop
                    case "prop": s.beats.Add(new Beat { kind = BK.Prop, key = rest }); break;         // @prop phone | off (a close-up of an object, Resources/Props)
                    case "sfx": s.beats.Add(new Beat { kind = BK.Sfx, key = rest }); break;
                    case "select":
                    {
                        var p = rest.Split('|'); // easy label | hard label [| easy card words | hard card words]  (\n = new line)
                        s.beats.Add(new Beat { kind = BK.Select, labels = new[] { p[0].Trim(), p.Length > 1 ? p[1].Trim() : p[0].Trim() },
                                               options = p.Length > 3 ? new[] { p[2].Trim().Replace("\n", "\n"), p[3].Trim().Replace("\n", "\n") } : null });
                        break;
                    }
                    case "choice":
                    {
                        // @choice SAY NOTHING=label_a | HELP OUT=label_b
                        var p = rest.Split('|');
                        var opts = new List<string>();
                        var labs = new List<string>();
                        string ask = "", need = "";
                        foreach (var part in p)
                        {
                            if (part.TrimStart().StartsWith("?")) { ask = part.Trim().Substring(1).Trim(); continue; }   // "? the question"
                            if (part.TrimStart().StartsWith("!")) { need = part.Trim().Substring(1).Trim(); continue; }  // "! answer needs earlier_answer : how to unlock it"
                            int e = part.LastIndexOf('=');
                            opts.Add(part.Substring(0, e).Trim());
                            labs.Add(part.Substring(e + 1).Trim());
                        }
                        s.beats.Add(new Beat { kind = BK.Choice, text = ask, key = need, options = opts.ToArray(), labels = labs.ToArray() });
                        break;
                    }
                    case "shot":
                    case "bg":
                    case "cast":
                    case "enter":
                    case "exit":
                    case "pose":
                    case "light":
                    case "cam":
                    case "fx":
                    case "bars":
                    case "tint":
                    case "auto":
                    case "hands":
                        // stage directions: handled by StageView (cmd name in key, the rest of the line in text)
                        s.beats.Add(new Beat { kind = BK.Stage, key = cmd, text = rest });
                        break;
                    case "restock": s.beats.Add(new Beat { kind = BK.Restock, key = rest }); break;
                    // @fish easy|medium        the fishing game (swing the phone to cast, pull back when it rumbles)
                    // @walk easy|hard        taking Snow home: walk on the spot, turn at the corners (WalkGame.cs)
                    // @map easy|medium|hard | Stop one | Stop two ...   the walk on a real map (GPS and steps, MapGame.cs);
                    //      each stop can add "=a note shown when you get there"; @map continues the same walk at its next stop
                    case "map":
                    {
                        var p = rest.Split('|');
                        var stops = new List<string>();
                        for (int i = 1; i < p.Length; i++) if (p[i].Trim().Length > 0) stops.Add(p[i].Trim());
                        s.beats.Add(new Beat { kind = BK.Map, key = p[0].Trim().Length > 0 ? p[0].Trim().ToLowerInvariant() : "easy", options = stops.ToArray() });
                        break;
                    }
                    // @find Title | item, item, item     find each thing on the list on the shelves (FindGame.cs)
                    case "find":
                    {
                        var p = rest.Split('|');
                        var items = new List<string>();
                        if (p.Length > 1) foreach (var it in p[1].Split(',')) if (it.Trim().Length > 0) items.Add(it.Trim());
                        s.beats.Add(new Beat { kind = BK.Find, text = p[0].Trim(), options = items.ToArray() });
                        break;
                    }
                    case "walk": s.beats.Add(new Beat { kind = BK.Walk, key = rest.Length > 0 ? rest : "easy" }); break;
                    case "fish": s.beats.Add(new Beat { kind = BK.Fish, key = rest.Length > 0 ? rest : "easy" }); break;
                    // @chop 60                 the fish-cutting game, seconds (high score is saved)
                    case "chop": s.beats.Add(new Beat { kind = BK.Chop, num = F(rest, 60f) }); break;
                    // @phonenote text          a note shown next to the phone (the paper Uncle Chen gives you)
                    case "phonenote": s.beats.Add(new Beat { kind = BK.PhoneNote, text = rest }); break;
                    // @ivr Voice prompt | 1 Sales | 2 Transport* | ...    a phone menu, * marks the right answer
                    // @ivr Voice prompt | #2048                           type a number on the keypad
                    case "ivr":
                    {
                        var p = rest.Split('|');
                        var opts = new List<string>();
                        for (int i = 1; i < p.Length; i++) if (p[i].Trim().Length > 0) opts.Add(p[i].Trim());
                        s.beats.Add(new Beat { kind = BK.Ivr, text = p[0].Trim(), options = opts.ToArray() });
                        break;
                    }
                    // @recall 0912668520 | right_label | wrong1, wrong2, wrong3   dial a number from memory
                    case "recall":
                    {
                        var p = rest.Split('|');
                        var wrong = p.Length > 2 ? p[2].Split(',') : new string[0];
                        for (int i = 0; i < wrong.Length; i++) wrong[i] = wrong[i].Trim();
                        s.beats.Add(new Beat { kind = BK.Recall, key = p[0].Trim().Replace(" ", ""), labels = new[] { p.Length > 1 ? p[1].Trim() : "" }, options = wrong });
                        break;
                    }
                    // @memorize 0912668520 | 6   show a number for a few seconds, then type it back from memory
                    case "memorize":
                    {
                        var p = rest.Split('|');
                        float secs; if (p.Length < 2 || !float.TryParse(p[1].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out secs)) secs = 6f;
                        s.beats.Add(new Beat { kind = BK.Memorize, key = p[0].Trim().Replace(" ", ""), num = secs });
                        break;
                    }
                    case "end":
                    {
                        int i = rest.IndexOf(' ');
                        s.beats.Add(new Beat { kind = BK.End, num = F(i < 0 ? rest : rest.Substring(0, i), 1), text = i < 0 ? "" : rest.Substring(i + 1).Trim() });
                        break;
                    }
                    case "task":
                    {
                        // @task add Some text   |   @task done 0
                        int i = rest.IndexOf(' ');
                        s.beats.Add(new Beat { kind = BK.Task, key = i < 0 ? rest : rest.Substring(0, i), text = i < 0 ? "" : rest.Substring(i + 1).Trim() });
                        break;
                    }
                    case "photo":
                    {
                        // @photo key | prompt shown to the player | label to jump to if they skip
                        var p = rest.Split('|');
                        s.beats.Add(new Beat
                        {
                            kind = BK.Photo,
                            key = p[0].Trim(),
                            text = p.Length > 1 ? p[1].Trim() : "Take a photo.",
                            labels = new[] { p.Length > 2 ? p[2].Trim() : "" }
                        });
                        break;
                    }
                    case "showphoto": s.beats.Add(new Beat { kind = BK.ShowPhoto, key = rest }); break;
                    case "unlock":
                    {
                        // @unlock key NAME OF THE NEW STORY PART
                        int i = rest.IndexOf(' ');
                        s.beats.Add(new Beat { kind = BK.Unlock, key = i < 0 ? rest : rest.Substring(0, i), text = i < 0 ? "" : rest.Substring(i + 1).Trim() });
                        break;
                    }
                    case "if":
                    {
                        // @if key label   (jumps to the label when that story part is already unlocked)
                        var p = rest.Split(' ');
                        s.beats.Add(new Beat { kind = BK.If, key = p[0], labels = new[] { p.Length > 1 ? p[1] : "" } });
                        break;
                    }
                    case "dial":
                    {
                        // @dial hard 4155550187 3,3,4
                        var p = rest.Split(' ');
                        dial = new DialSpec { hard = p[0] == "hard" || p[0] == "read" || p[0] == "memory", read = p[0] == "read", memory = p[0] == "memory", number = p[1] };
                        var g = p[2].Split(',');
                        dial.groups = new int[g.Length];
                        for (int i = 0; i < g.Length; i++) dial.groups[i] = int.Parse(g[i]);
                        sink = dial.pre;
                        break;
                    }
                    case "pre": if (dial != null) sink = dial.pre; break;
                    case "round":
                    {
                        var p = rest.Split(' ');
                        round = new DialRound { result = p[0], hide = p.Length > 1 ? F(p[1], 7f) : 7f };
                        dial.rounds.Add(round);
                        sink = round.before;
                        break;
                    }
                    case "after": if (round != null) sink = round.after; break;
                    case "enddial":
                        s.beats.Add(new Beat { kind = BK.Dial, dial = dial });
                        dial = null; round = null; sink = null;
                        break;
                    // ---------- the exhibition version ----------
                    // @gesture give|take|reach | what to do | button words     a phone movement (with a big button instead)
                    case "gesture":
                    {
                        var p = rest.Split('|');
                        s.beats.Add(new Beat { kind = BK.Gesture, key = p[0].Trim(), text = p.Length > 1 ? p[1].Trim() : "",
                                               options = new[] { p.Length > 2 ? p[2].Trim() : "DONE" } });
                        break;
                    }
                    // @hold on | words   ...   @hold off      the lines only go on while the phone is held steady
                    case "hold":
                    {
                        var p = rest.Split('|');
                        s.beats.Add(new Beat { kind = BK.Hold, key = p[0].Trim(), text = p.Length > 1 ? p[1].Trim() : "" });
                        break;
                    }
                    case "headline": s.beats.Add(new Beat { kind = BK.Headline, text = rest }); break;     // @headline The *title* at the top | off
                    // @keepsake Title | Moral | What to do today | picture (optional, Resources/Keepsakes)      the card the visitor keeps at the end
                    case "keepsake":
                    {
                        var p = rest.Split('|');
                        s.beats.Add(new Beat { kind = BK.Keepsake, options = new[] { p[0].Trim(), p.Length > 1 ? p[1].Trim() : "", p.Length > 2 ? p[2].Trim() : "", p.Length > 3 ? p[3].Trim() : "" } });
                        break;
                    }
                    case "question": s.beats.Add(new Beat { kind = BK.Question, text = rest }); break;     // the visitor's own question at the end
                    // @pass Big words | smaller words     "pass the phone to a friend" card
                    case "pass":
                    {
                        var p = rest.Split('|');
                        s.beats.Add(new Beat { kind = BK.Pass, key = p[0].Trim(), text = p.Length > 1 ? p[1].Trim() : "" });
                        break;
                    }
                    // @pick who=label=Title | who=label=Title ...     choose today's customer
                    case "pick":
                    {
                        var p = rest.Split('|');
                        var who = new List<string>(); var labs = new List<string>(); var titles = new List<string>();
                        foreach (var part in p)
                        {
                            var q = part.Split(new[] { '=' }, 3);
                            if (q.Length < 3) continue;
                            who.Add(q[0].Trim()); labs.Add(q[1].Trim()); titles.Add(q[2].Trim());
                        }
                        s.beats.Add(new Beat { kind = BK.Pick, key = string.Join(",", who.ToArray()), labels = labs.ToArray(), options = titles.ToArray() });
                        break;
                    }
                    case "attract": s.beats.Add(new Beat { kind = BK.Attract }); break;                    // the title screen: wait for "tap to start"
                    case "reset": s.beats.Add(new Beat { kind = BK.Reset }); break;                        // a new visitor: forget the last one
                    case "sting": s.beats.Add(new Beat { kind = BK.Sting, key = rest }); break;            // @sting hook|twist|moral
                    case "next": s.beats.Add(new Beat { kind = BK.Next, key = rest }); break;              // @next chen2: the end screen offers the next chapter
                    case "episode": s.beats.Add(new Beat { kind = BK.Episode, num = F(rest, 1f) }); break;  // @episode 2: the number shown in the store and on screen
                    // @tbc label | teaser      "to be continued": back to the store; this customer's story goes on at label next time
                    case "tbc":
                    {
                        var p = rest.Split('|');
                        s.beats.Add(new Beat { kind = BK.Tbc, key = p[0].Trim(), text = p.Length > 1 ? p[1].Trim() : "" });
                        break;
                    }
                    case "ifexhibit": s.beats.Add(new Beat { kind = BK.IfExhibit, key = rest }); break;    // @ifexhibit label: jump there in the exhibition version
                    default:
                        Debug.LogWarning("[StoryInStock] Unknown command: @" + cmd);
                        break;
                }
            }
            return s;
        }
    }
}

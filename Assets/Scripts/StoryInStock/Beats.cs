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
        Fish, Chop, Ivr, PhoneNote, Recall, Ambience, Prop, Trans, Memorize, Walk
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
                default: return code;
            }
        }

        public static Color Col(string code)
        {
            switch (code)
            {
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
                default: return UIKit.Hex("6E6259");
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

            foreach (var raw in src.Replace("\r", "").Split('\n'))
            {
                string line = raw.Trim().Replace('\'', '’');
                if (line.Length == 0 || line.StartsWith("//") || line == ".") continue;

                if (line[0] != '@')
                {
                    Beat b;
                    if (line.Length > 2 && line[1] == ':' && char.IsLetter(line[0]))
                    {
                        voId++;
                        b = new Beat { kind = BK.Line, who = line.Substring(0, 1), text = line.Substring(2).Trim(), id = voId };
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
                        foreach (var part in p)
                        {
                            int e = part.LastIndexOf('=');
                            opts.Add(part.Substring(0, e).Trim());
                            labs.Add(part.Substring(e + 1).Trim());
                        }
                        s.beats.Add(new Beat { kind = BK.Choice, options = opts.ToArray(), labels = labs.ToArray() });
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
                        dial = new DialSpec { hard = p[0] == "hard", number = p[1] };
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
                    default:
                        Debug.LogWarning("[StoryInStock] Unknown command: @" + cmd);
                        break;
                }
            }
            return s;
        }
    }
}

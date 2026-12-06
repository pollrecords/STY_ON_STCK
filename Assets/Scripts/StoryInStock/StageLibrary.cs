using System;
using System.Collections.Generic;
using UnityEngine;

namespace StoryInStock
{
    /// <summary>
    /// The list of art the stage can use. It is filled in automatically from the Assets/Stage folders
    /// (menu: Story in Stock / Stage / Refresh Art List), so nobody needs to edit the list by hand.
    /// The few numbers below can be changed in the Inspector (click Assets/Resources/StageLibrary).
    /// </summary>
    public class StageLibrary : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            public string kind;      // "bg" or "char"
            public string group;     // the name used in the story script, e.g. "store" or "chen"
            public string layer;     // file name of this layer, e.g. "10_face@sad"
            public int order;        // leading number of the file name: 00 is far away, 99 is close
            public Texture2D texture;
            public float headX = 0.5f; // where the head is across the cropped picture (close shots centre on it)
            public Rect crop = new Rect(0, 0, 1, 1); // the part of the image that actually has drawing in it
        }

        [Header("Look (you can change these)")]
        [Tooltip("How tall characters are on screen, in stage units (the picture area is the whole 1080 x 1920 screen).")]
        public float actorHeight = 1300f;
        [Tooltip("Where the characters' feet are. 0 = bottom edge of the picture. Negative = feet are cut off below the frame.")]
        public float footY = 380f;
        [Tooltip("Strength of the coloured wash over the background (the pink / blue of the UI). 0 = none, 1 = solid.")]
        [Range(0f, 1f)] public float accentTint = 0.2f;

        [Header("Restock game art (filled by Story in Stock > Store > Build Store From Art)")]
        [Tooltip("The painted left wall, behind the shelves in the restock game.")]
        public Texture2D restockWall;
        [Tooltip("The three shelf boards, top to bottom.")]
        public Texture2D[] restockShelves = new Texture2D[0];
        [Tooltip("Two products per shelf, top to bottom: snack, snack, jar, jar, box, box.")]
        public Texture2D[] restockProducts = new Texture2D[0];

        [Tooltip("The cabinet behind the player (the store's right wall), stocked in the intro: its wall, three boards and six products (snack, snack, cake, cake, sweet, sweet).")]
        public Texture2D cabinetWall;
        public Texture2D[] cabinetShelves = new Texture2D[0];
        public Texture2D[] cabinetProducts = new Texture2D[0];

        [Header("Filled in automatically - do not edit")]
        public List<Entry> entries = new List<Entry>();

        public static string Norm(string s)
        {
            if (s == null) return "";
            return s.Trim().ToLowerInvariant().Replace(' ', '_');
        }

        public List<Entry> Group(string kind, string name)
        {
            string n = Norm(name);
            var list = new List<Entry>();
            foreach (var e in entries)
                if (e.group == n && e.kind == kind && e.texture != null) list.Add(e);
            list.Sort(delegate (Entry a, Entry b)
            {
                int c = a.order.CompareTo(b.order);
                return c != 0 ? c : string.CompareOrdinal(a.layer, b.layer);
            });
            return list;
        }

        public bool Has(string kind, string name)
        {
            string n = Norm(name);
            foreach (var e in entries) if (e.group == n && e.kind == kind && e.texture != null) return true;
            return false;
        }

        public List<string> Names(string kind)
        {
            var r = new List<string>();
            foreach (var e in entries) if (e.kind == kind && !r.Contains(e.group)) r.Add(e.group);
            r.Sort();
            return r;
        }

        public string DefaultBackground()
        {
            var n = Names("bg");
            if (n.Contains("store")) return "store";
            return n.Count > 0 ? n[0] : "store";
        }
    }
}

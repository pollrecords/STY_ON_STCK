using System.Collections.Generic;
using UnityEngine;

namespace StoryInStock
{
    /// <summary>
    /// After every finished chapter the store's shelves get new stock: candy and snacks from Resources/ShelfItems are put
    /// in random places on the back shelves and the left wall shelves. More chapters = fuller shelves (ItemsPerChapter
    /// each, up to every free spot). The layout changes each time a chapter is finished and stays the same in between.
    /// Add a picture to Resources/ShelfItems and it can show up too.
    /// </summary>
    public class ShelfDecor : MonoBehaviour
    {
        /// <summary>The number of chapters the player has finished (any ending counts).</summary>
        public static int ChaptersDone
        {
            get { return PlayerPrefs.GetInt(Key, 0); }
            set { PlayerPrefs.SetInt(Key, value); PlayerPrefs.Save(); }
        }
        const string Key = "shelf_chapters";
        public static int ItemsPerChapter = 3;
        /// <summary>Height of an item on the shelf, in metres.</summary>
        public static float ItemHeight = 0.27f, MaxWidth = 0.36f;

        struct Spot { public Transform like; public Vector3 pos; }
        readonly List<GameObject> made = new List<GameObject>();
        int shownFor = -1;

        void Update()
        {
            int n = ChaptersDone;
            if (n != shownFor) { shownFor = n; Rebuild(n); }
        }

        void Rebuild(int chapters)
        {
            foreach (var g in made) if (g != null) Destroy(g);
            made.Clear();
            if (chapters <= 0) return;
            var pics = Resources.LoadAll<Texture2D>("ShelfItems");
            if (pics.Length == 0) return;

            var spots = Spots();
            if (spots.Count == 0) return;
            var rng = new System.Random(chapters * 7919 + 17);
            // shuffle the spots and the pictures, then fill
            for (int i = spots.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); var t = spots[i]; spots[i] = spots[j]; spots[j] = t; }
            int count = Mathf.Min(spots.Count, chapters * ItemsPerChapter);
            var order = new List<Texture2D>(pics);
            for (int i = 0; i < count; i++)
            {
                if (i % order.Count == 0) for (int k = order.Count - 1; k > 0; k--) { int j = rng.Next(k + 1); var t = order[k]; order[k] = order[j]; order[j] = t; }
                var pic = order[i % order.Count];
                var s = spots[i];
                var go = Instantiate(s.like.gameObject, s.like.parent);
                go.name = "SHELF ITEM - " + pic.name;
                foreach (var si in go.GetComponentsInChildren<StockItem>(true)) DestroyImmediate(si);   // always shown
                foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
                var art = go.GetComponent<LayerArt>();
                if (art == null) { Destroy(go); continue; }
                float h = ItemHeight * (0.9f + 0.2f * (float)rng.NextDouble());
                float aspect = pic.width / (float)pic.height;
                if (h * aspect > MaxWidth) h = MaxWidth / aspect;
                art.art = pic; art.height = h; art.crop = new Rect(0, 0, 1, 1); art.pivot = LayerArt.Pivot.Bottom; art.color = Color.white; art.label = "";
                go.transform.position = s.pos;
                art.Apply();
                go.SetActive(true);
                made.Add(go);
            }
        }

        /// <summary>Free places on the shelves: on the back shelving between the snacks already there, and on the left wall.</summary>
        List<Spot> Spots()
        {
            var list = new List<Spot>();
            Transform back = Find("Snack 1"), left = Find("STOCK - jar0 (shows when restocked)");
            if (back != null)
            {
                // the shelves of the back unit (heights where the existing snacks stand), between them
                float z = back.position.z + 0.012f;
                float[] ys = { 1.83f, 1.51f, 1.20f, 0.93f };
                float[] xs = { -0.55f, -0.28f, 0f, 0.28f, 0.55f };
                foreach (var y in ys) foreach (var x in xs) list.Add(new Spot { like = back, pos = new Vector3(x, y, z) });
            }
            if (left != null)
            {
                float x = left.position.x + 0.012f;
                float[] ys = { 1.55f, 2.21f };
                float[] zs = { -0.95f, -0.12f, 0.7f };
                foreach (var y in ys) foreach (var z in zs) list.Add(new Spot { like = left, pos = new Vector3(x, y, z) });
            }
            return list;
        }

        Transform Find(string name)
        {
            foreach (var t in transform.root.GetComponentsInChildren<Transform>(true)) if (t.name == name && t.GetComponent<LayerArt>() != null) return t;
            return null;
        }
    }
}

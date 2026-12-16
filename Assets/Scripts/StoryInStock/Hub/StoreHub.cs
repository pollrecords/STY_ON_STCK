using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace StoryInStock
{
    /// <summary>
    /// Root of the store scene (Hub_store): the player's own view of the shop.
    /// The camera glides between the views listed in "Views" (the COUNTER, then the SHELVES to the left);
    /// move those view objects in the scene to reframe a view. In the game, "@hub" in chapter1.txt shows
    /// this scene and waits for the player to tap a customer's bubble. Opened on its own, press Play to try
    /// the camera: drag left / right, or A / D.
    /// </summary>
    public class StoreHub : MonoBehaviour
    {
        public const string ScenePrefix = "Hub_";

        public Camera cam;
        [Tooltip("Camera positions, from the counter (first) to the left. Move these objects to reframe a view.")]
        public List<Transform> views = new List<Transform>();
        [Tooltip("Seconds the camera takes to settle on a view.")]
        public float smoothTime = 0.45f;
        [Tooltip("How far one screen-width drag moves the camera, in views.")]
        public float dragSpeed = 1.6f;
        [Tooltip("After the last view, carry on to the first one (all the way round the room).")]
        public bool loop;
        [Tooltip("On: letting go after a drag settles on the nearest view. Off: the camera stays where you leave it (free look).")]
        public bool snapToViews = true;
        [Tooltip("Picture size inside the game (portrait phone).")]
        public int width = 1080;
        public int height = 1920;

        [Header("Customers coming and going")]
        [Tooltip("At most this many customers in the store at once.")]
        public int maxCustomers = 2;
        [Tooltip("Seconds before the first customer walks in.")]
        public float firstArrival = 0.8f;
        [Tooltip("Seconds between customers walking in.")]
        public float arriveEvery = 6f;

        [Tooltip("Where customers stand (their head lines up with the spot). Customers take the first free spot. Empty = each stands where it was placed.")]
        public List<Transform> spots = new List<Transform>();

        [HideInInspector] public List<HubCharacter> characters = new List<HubCharacter>();
        /// <summary>Set by the story when the player taps someone; they walk off when the store shows again.</summary>
        [HideInInspector] public HubCharacter picked;

        float nextArrival;
        int nextCustomer;

        float pos, target, vel;
        bool dragging, driven;
        Vector2 lastPointer;

        public int ViewCount { get { return Mathf.Max(1, views.Count); } }
        public int CurrentView { get { return Wrap(Mathf.RoundToInt(target)); } }
        public bool CanGoLeft { get { return loop || CurrentView < ViewCount - 1; } }
        public bool CanGoRight { get { return loop || CurrentView > 0; } }

        /// <summary>Short name of the view one step to the left (+1) or right (-1), for the arrow captions.</summary>
        public string ViewName(int step)
        {
            if (views.Count == 0) return "";
            var v = views[Wrap(CurrentView + step)];
            var hv = v.GetComponent<HubView>();
            if (hv != null) return hv.Label;
            string n = v.name; int dash = n.IndexOf(" - ");
            return dash >= 0 ? n.Substring(dash + 3) : n;
        }

        int Wrap(int i) { return loop ? ((i % ViewCount) + ViewCount) % ViewCount : Mathf.Clamp(i, 0, ViewCount - 1); }
        float Limit(float p) { return loop ? p : Mathf.Clamp(p, 0f, ViewCount - 1); }
        public bool Moving { get { return dragging || Mathf.Abs(pos - target) > 0.02f; } }

        public static StoreHub Find(Scene s)
        {
            foreach (var go in s.GetRootGameObjects())
            {
                var h = go.GetComponentInChildren<StoreHub>(true);
                if (h != null) return h;
            }
            return null;
        }

        void Awake()
        {
            characters.Clear();
            characters.AddRange(GetComponentsInChildren<HubCharacter>(true));
            driven = StoryGame.Instance != null;
            if (driven)
            {
                cam.enabled = false;
                var l = cam.GetComponent<AudioListener>();
                if (l != null) l.enabled = false;
            }
            Place(0f);
            if (GetComponent<ShelfDecor>() == null) gameObject.AddComponent<ShelfDecor>();   // new stock after each chapter
            foreach (var c in characters) c.Init();
            nextArrival = firstArrival;
        }

        /// <summary>Called by the story: render the store into this texture. Whoever was just served walks off.</summary>
        public void Show(RenderTexture rt)
        {
            cam.targetTexture = rt; cam.enabled = true;
            // the exhibition: whoever was just served stays at their spot, so the next visitor can play it again at once
            if (picked != null) { if (!storiesOnly) { picked.Leave(); nextArrival = Mathf.Max(nextArrival, 1.5f); } picked = null; }
        }

        public void Hide() { cam.enabled = false; }

        [HideInInspector] public bool storiesOnly;

        /// <summary>The exhibition: only customers with a story come in, quickly, and they wait until they are picked.</summary>
        public void StoriesOnly()
        {
            storiesOnly = true;
            int withStory = 0;
            foreach (var c in characters) if (!string.IsNullOrEmpty(c.storyLabel)) withStory++;
            maxCustomers = Mathf.Max(maxCustomers, withStory);   // everyone with a story is there: nobody waits for someone else to finish
            arriveEvery = Mathf.Min(arriveEvery, 0.5f);
            nextArrival = Mathf.Min(nextArrival, 0.5f);
            foreach (var c in characters)
            {
                if (string.IsNullOrEmpty(c.storyLabel)) c.Leave();
                else c.patience = 0f;
            }
        }

        /// <summary>Glide to a view. With Loop on, it goes the short way round (CurrentView + 1 = one view to the left).</summary>
        public void GoTo(int view)
        {
            int cur = Mathf.RoundToInt(target);
            target = Limit(cur + (view - Wrap(cur)));
        }

        public void Drag(float screenFraction)
        {
            dragging = true;
            pos = Limit(pos + screenFraction * dragSpeed);
            target = pos; vel = 0f;
        }

        /// <summary>Let go after a drag: settle on the nearest view (a quick flick goes on to the next one).</summary>
        public void Release(float flick)
        {
            dragging = false;
            if (snapToViews) target = Limit(Mathf.Round(pos + Mathf.Clamp(flick, -0.49f, 0.49f)));
            else target = Limit(pos + Mathf.Clamp(flick, -0.6f, 0.6f) * 0.5f); // a little glide in the flick's direction
        }

        /// <summary>What is under a point of the picture (0..1 viewport coordinates)? Null when nothing clickable.</summary>
        public HubClickable Pick(Vector2 viewport, out Vector3 hit)
        {
            hit = Vector3.zero;
            var ray = cam.ViewportPointToRay(new Vector3(viewport.x, viewport.y, 0f));
            RaycastHit h;
            if (!gameObject.scene.GetPhysicsScene().Raycast(ray.origin, ray.direction, out h, 200f)) return null;
            hit = h.point;
            return h.collider.GetComponentInParent<HubClickable>();
        }

        void Update()
        {
            // the store's clock stops while a story plays on top of it
            if (driven && !cam.enabled) return;
            float dt = Time.unscaledDeltaTime;
            int present = 0;
            foreach (var c in characters) { c.Tick(dt); if (c.state != HubCharacter.State.Away) present++; }
            nextArrival -= dt;
            if (nextArrival > 0f || present >= maxCustomers || characters.Count == 0) return;
            for (int k = 0; k < characters.Count; k++)
            {
                var c = characters[(nextCustomer + k) % characters.Count];
                if (c.state != HubCharacter.State.Away) continue;
                if (!c.CanTalk && !string.IsNullOrEmpty(c.storyLabel)) continue; // their story is finished
                if (storiesOnly && string.IsNullOrEmpty(c.storyLabel)) continue;
                if (spots.Count > 0)
                {
                    var free = FreeSpot();
                    if (free == null) break;
                    c.Arrive(free);
                }
                else c.Arrive();
                nextCustomer = (nextCustomer + k + 1) % characters.Count;
                break;
            }
            nextArrival = arriveEvery;
        }

        /// <summary>A free standing spot, picked at random so customers also turn up at the ends of the counter.</summary>
        Transform FreeSpot()
        {
            var free = new List<Transform>();
            foreach (var sp in spots)
            {
                if (sp == null) continue;
                bool taken = false;
                foreach (var c in characters) if (c.UsedSpot == sp) { taken = true; break; }
                if (taken) continue;
                if (storiesOnly) return sp;   // the exhibition fills the middle of the counter first
                free.Add(sp);
            }
            return free.Count > 0 ? free[Random.Range(0, free.Count)] : null;
        }

        void LateUpdate()
        {
            if (!dragging) pos = Mathf.SmoothDamp(pos, target, ref vel, smoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
            Place(pos);
            if (!driven) StandaloneInput();
        }

        void Place(float p)
        {
            if (views.Count == 0 || cam == null) return;
            int fa = Mathf.FloorToInt(p);
            int a = Wrap(fa), b = Wrap(fa + 1);
            float t = Mathf.Clamp01(p - fa); // straight blend: dragging moves at an even speed
            var rig = cam.transform.parent != null ? cam.transform.parent : cam.transform;
            rig.position = Vector3.Lerp(views[a].position, views[b].position, t);
            rig.rotation = Quaternion.Slerp(views[a].rotation, views[b].rotation, t);
            // each view may have its own zoom and framing
            var va = views[a].GetComponent<HubView>(); var vb = views[b].GetComponent<HubView>();
            if (va != null && vb != null)
            {
                cam.fieldOfView = Mathf.Lerp(va.fieldOfView, vb.fieldOfView, t);
                cam.lensShift = new Vector2(0f, Mathf.Lerp(va.lensShiftY, vb.lensShiftY, t));
            }
        }

        // ---------------------------------------------------------------- trying the scene by itself
        void StandaloneInput()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) GoTo(CurrentView + 1);
                if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) GoTo(CurrentView - 1);
            }
            var p = Pointer.current;
            if (p == null) return;
            Vector2 now = p.position.ReadValue();
            if (p.press.wasPressedThisFrame) lastPointer = now;
            else if (p.press.isPressed)
            {
                float dx = (now.x - lastPointer.x) / Screen.width;
                if (dragging || Mathf.Abs(dx) > 0.01f) { Drag(dx); lastPointer = now; }
            }
            if (p.press.wasReleasedThisFrame)
            {
                if (dragging) Release(0f);
                else
                {
                    Vector3 hit;
                    var c = Pick(new Vector2(now.x / Screen.width, now.y / Screen.height), out hit);
                    if (c != null) Debug.Log("[StoryInStock] Tapped " + c.name + ": " + c.ActionAt(hit));
                }
            }
        }

        void OnGUI()
        {
            if (driven) return;
            foreach (var c in characters)
            {
                if (c == null || !c.Waiting) continue;
                var v = cam.WorldToScreenPoint(c.HeadPoint);
                if (v.z < 0f) continue;
                GUI.Box(new Rect(v.x - 70, Screen.height - v.y - 20, 140, 40), c.displayName + "  " + c.bubbleText);
            }
            GUI.Label(new Rect(10, 10, 600, 30), "Drag left / right or press A / D to move the camera.");
        }
    }
}

using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;

namespace StoryInStock
{
    /// <summary>
    /// The root of a cinematic scene (Cine_intro, Cine_...). It owns the Timeline and the camera.
    /// Inside the game, "@cinematic intro" in the story script loads Cine_intro, and this renders it into the
    /// story's cinematic screen. Opened on its own, press Play and it runs full screen so you can watch it.
    /// </summary>
    public class CinematicDirector : MonoBehaviour
    {
        public const string ScenePrefix = "Cine_";

        public PlayableDirector timeline;
        public Camera cam;
        [Tooltip("Picture size when it plays inside the game (portrait phone by default).")]
        public int width = 1080;
        public int height = 1920;

        // set by the Caption track in the Timeline
        [HideInInspector] public string caption = "";
        [HideInInspector] public float captionAlpha;

        bool driven, started, paused;
        GUIStyle capStyle;

        public bool Done { get { return started && timeline.time >= timeline.duration - 0.01; } }

        public static CinematicDirector Find(Scene s)
        {
            foreach (var go in s.GetRootGameObjects())
            {
                var d = go.GetComponentInChildren<CinematicDirector>(true);
                if (d != null) return d;
            }
            return null;
        }

        void Awake()
        {
            timeline.playOnAwake = false;
            timeline.extrapolationMode = DirectorWrapMode.Hold;
            driven = StoryGame.Instance != null;
            if (driven)
            {
                cam.enabled = false; // waits for PlayInto
                var listener = cam.GetComponent<AudioListener>();
                if (listener != null) listener.enabled = false;
            }
        }

        void Start()
        {
            if (!driven) Play();
        }

        /// <summary>Called by the story: render into this texture and start from the beginning.</summary>
        public void PlayInto(RenderTexture rt)
        {
            cam.targetTexture = rt;
            cam.enabled = true;
            Play();
        }

        void Play()
        {
            timeline.time = 0;
            timeline.Play();
            started = true;
        }

        /// <summary>Plays the cinematic faster or slower (1 = normal, 1.5, 2), like a video player.</summary>
        public void SetSpeed(float s)
        {
            if (timeline == null || !timeline.playableGraph.IsValid() || timeline.playableGraph.GetRootPlayableCount() == 0) return;
            var root = timeline.playableGraph.GetRootPlayable(0);
            if (!paused && System.Math.Abs(root.GetSpeed() - s) > 0.001) root.SetSpeed(s);
        }

        public void SetPaused(bool p)
        {
            if (p == paused || !started) return;
            paused = p;
            if (p) timeline.Pause(); else timeline.Resume();
        }

        public void Stop()
        {
            timeline.Stop();
            cam.enabled = false;
            cam.targetTexture = null;
        }

        void OnGUI()
        {
            // only when watching the cinematic scene by itself; in the game the story shows the caption
            if (driven || string.IsNullOrEmpty(caption) || captionAlpha <= 0.01f) return;
            if (capStyle == null)
            {
                capStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true, fontStyle = FontStyle.Italic };
            }
            capStyle.fontSize = Mathf.RoundToInt(Screen.height * 0.025f);
            GUI.color = new Color(1, 1, 1, captionAlpha);
            GUI.Label(new Rect(Screen.width * 0.08f, Screen.height * 0.76f, Screen.width * 0.84f, Screen.height * 0.16f), caption, capStyle);
            GUI.color = Color.white;
        }
    }
}

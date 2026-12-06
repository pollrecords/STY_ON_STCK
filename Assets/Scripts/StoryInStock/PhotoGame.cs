using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace StoryInStock
{
    /// <summary>Remembers unlocked story parts and the photos the player kept (on the phone only).</summary>
    public static class PhotoStore
    {
        static string Dir { get { return Path.Combine(Application.persistentDataPath, "photos"); } }

        public static bool IsUnlocked(string key) { return PlayerPrefs.GetInt("unlock_" + key, 0) == 1; }
        public static void Unlock(string key) { PlayerPrefs.SetInt("unlock_" + key, 1); PlayerPrefs.Save(); }

        public static void Save(string key, Texture2D tex)
        {
            try
            {
                Directory.CreateDirectory(Dir);
                File.WriteAllBytes(Path.Combine(Dir, key + ".png"), tex.EncodeToPNG());
            }
            catch (System.Exception e) { Debug.LogWarning("[StoryInStock] Could not save photo: " + e.Message); }
        }

        public static Texture2D Load(string key)
        {
            try
            {
                string p = Path.Combine(Dir, key + ".png");
                if (!File.Exists(p)) return null;
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                t.LoadImage(File.ReadAllBytes(p));
                t.wrapMode = TextureWrapMode.Clamp;
                return t;
            }
            catch (System.Exception e) { Debug.LogWarning("[StoryInStock] Could not load photo: " + e.Message); return null; }
        }

        public static void ResetAll()
        {
            try { if (Directory.Exists(Dir)) Directory.Delete(Dir, true); } catch { }
            string[] keys = { "cat_flyer" };
            foreach (var k in keys) PlayerPrefs.DeleteKey("unlock_" + k);
            PlayerPrefs.Save();
        }
    }

    /// <summary>Asks the player for permission to use the camera, on every platform.</summary>
    public static class CameraPermission
    {
        public static IEnumerator Request(System.Action<bool> done)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Camera))
            {
                done(true);
                yield break;
            }
            int state = 0; // 0 waiting, 1 granted, 2 denied
            var cb = new UnityEngine.Android.PermissionCallbacks();
            cb.PermissionGranted += delegate (string p) { state = 1; };
            cb.PermissionDenied += delegate (string p) { state = 2; };
            cb.PermissionDeniedAndDontAskAgain += delegate (string p) { state = 2; };
            UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Camera, cb);
            float t = 0f;
            while (state == 0 && t < 60f) { t += Time.unscaledDeltaTime; yield return null; }
            done(state == 1);
#else
            if (!Application.HasUserAuthorization(UserAuthorization.WebCam))
                yield return Application.RequestUserAuthorization(UserAuthorization.WebCam);
            done(Application.HasUserAuthorization(UserAuthorization.WebCam));
#endif
        }
    }

    /// <summary>
    /// The photo mission: ask permission, take a photo (or pick one from the gallery),
    /// draw it in the game's style, and hand the result back to the story.
    /// </summary>
    public class PhotoGame
    {
        enum Pick { None, Camera, Gallery, Sample, Skip, Shutter, Flip, Back, Keep, Retake, Save }

#if STORY_NATIVE_GALLERY
        const bool HasGallery = true;
#else
        const bool HasGallery = false;
#endif

        public readonly GameObject root;
        public Texture2D Result { get; private set; }
        public bool Skipped { get; private set; }

        readonly StoryGame host;
        readonly Texture2D sample;
        Texture2D testTex;
        Text promptText, deniedText, busyText;
        GameObject pIntro, pDenied, pCam, pBusy, pResult;
        GameObject[] panels;
        RawImage camRaw, resultRaw;
        AspectRatioFitter resultFit;
        RectTransform camRT, cover;
        WebCamTexture cam;
        bool front;
        Pick pick;
        Color32[] px;
        int pw, ph;
        string problem;

        public PhotoGame(StoryGame host, Transform parent)
        {
            this.host = host;
            sample = Resources.Load<Texture2D>("Photos/sample_cat");

            var rt = UIKit.Node("Photo", parent);
            UIKit.Stretch(rt);
            root = rt.gameObject;
            root.AddComponent<Image>().color = UIKit.Sun;

            var title = UIKit.Label(rt, "Title", "SNAP A PHOTO", 88, UIKit.Ink);
            UIKit.Place(title.rectTransform, 0, 200, 1080, 120);
            var tag = UIKit.Box("Prompt", rt, UIKit.Plum);
            UIKit.Place(tag.rectTransform, 90, 335, 900, 100);
            promptText = UIKit.Label(tag.transform, "T", "", 40, Color.white, FontStyle.Bold, TextAnchor.MiddleCenter, true);
            UIKit.Place(promptText.rectTransform, 20, 5, 860, 90);

            // ----- intro: explains why we ask, then asks -----
            pIntro = Panel(rt, "Intro");
            var card = UIKit.Box("Card", pIntro.transform, Color.white);
            UIKit.Place(card.rectTransform, 60, 470, 960, 1010);
            var body = UIKit.Label(card.transform, "Body",
                "This part of the story uses your camera.\n\nYour phone will ask for permission first. The photo stays on your phone and is only used to draw a picture for the story.",
                40, UIKit.Ink, FontStyle.Bold, TextAnchor.MiddleCenter, true);
            UIKit.Place(body.rectTransform, 50, 40, 860, 340);
            MakeBtn(card.transform, "OPEN CAMERA", UIKit.Plum, Color.white, 52, 60, 400, 840, 140, Pick.Camera);
            if (HasGallery) MakeBtn(card.transform, "CHOOSE FROM GALLERY", UIKit.Paper, UIKit.Ink, 44, 60, 570, 840, 130, Pick.Gallery);
            if (sample != null || Application.isEditor) MakeBtn(card.transform, "USE A SAMPLE IMAGE", UIKit.Paper, UIKit.Ink, 40, 60, 730, 840, 110, Pick.Sample);
            MakeBtn(card.transform, "SKIP FOR NOW", new Color(1, 1, 1, 0.001f), UIKit.Smoke, 38, 280, 890, 400, 80, Pick.Skip);

            // ----- denied / no camera -----
            pDenied = Panel(rt, "Denied");
            var dcard = UIKit.Box("Card", pDenied.transform, Color.white);
            UIKit.Place(dcard.rectTransform, 60, 470, 960, 1010);
            deniedText = UIKit.Label(dcard.transform, "Body", "", 40, UIKit.Ink, FontStyle.Bold, TextAnchor.MiddleCenter, true);
            UIKit.Place(deniedText.rectTransform, 50, 40, 860, 360);
            MakeBtn(dcard.transform, "TRY AGAIN", UIKit.Plum, Color.white, 52, 60, 430, 840, 140, Pick.Camera);
            if (HasGallery) MakeBtn(dcard.transform, "CHOOSE FROM GALLERY", UIKit.Paper, UIKit.Ink, 44, 60, 600, 840, 130, Pick.Gallery);
            if (sample != null || Application.isEditor) MakeBtn(dcard.transform, "USE A SAMPLE IMAGE", UIKit.Paper, UIKit.Ink, 40, 60, 760, 840, 110, Pick.Sample);
            MakeBtn(dcard.transform, "SKIP FOR NOW", new Color(1, 1, 1, 0.001f), UIKit.Smoke, 38, 280, 900, 400, 80, Pick.Skip);

            // ----- live camera -----
            pCam = Panel(rt, "Cam");
            var view = UIKit.Box("View", pCam.transform, UIKit.Coal);
            UIKit.Place(view.rectTransform, 40, 460, 1000, 1130);
            view.gameObject.AddComponent<RectMask2D>();
            var cn = UIKit.Node("Camera", view.transform);
            camRT = cn;
            camRaw = cn.gameObject.AddComponent<RawImage>();
            camRaw.raycastTarget = false;
            var shutter = UIKit.Btn(pCam.transform, "Shutter", "", Color.white, Color.white, 10);
            var shImg = shutter.GetComponent<Image>(); shImg.sprite = UIKit.Circle(); shImg.type = Image.Type.Simple;
            UIKit.Place(shutter.GetComponent<RectTransform>(), 440, 1640, 200, 200);
            var ring = UIKit.Dot("Ring", shutter.transform, UIKit.Coal); UIKit.Place(ring.rectTransform, 12, 12, 176, 176); ring.raycastTarget = false;
            var core = UIKit.Dot("Core", shutter.transform, Color.white); UIKit.Place(core.rectTransform, 24, 24, 152, 152); core.raycastTarget = false;
            shutter.onClick.AddListener(delegate { pick = Pick.Shutter; });
            MakeBtn(pCam.transform, "FLIP", Color.white, UIKit.Ink, 40, 90, 1685, 230, 120, Pick.Flip);
            MakeBtn(pCam.transform, "BACK", Color.white, UIKit.Ink, 40, 760, 1685, 230, 120, Pick.Back);

            // ----- drawing -----
            pBusy = Panel(rt, "Busy");
            busyText = UIKit.Label(pBusy.transform, "T", "DRAWING", 96, UIKit.Ink);
            UIKit.Place(busyText.rectTransform, 0, 760, 1080, 140);
            var sub = UIKit.Label(pBusy.transform, "Sub", "Turning your photo into a sketch", 40, UIKit.Ink, FontStyle.Bold, TextAnchor.MiddleCenter, true);
            UIKit.Place(sub.rectTransform, 80, 920, 920, 100);

            // ----- result -----
            pResult = Panel(rt, "Result");
            var frame = UIKit.Node("Frame", pResult.transform);
            UIKit.Place(frame, 90, 450, 900, 960);
            var rn = UIKit.Node("Img", frame);
            UIKit.Stretch(rn);
            resultRaw = rn.gameObject.AddComponent<RawImage>();
            resultRaw.raycastTarget = false;
            resultFit = rn.gameObject.AddComponent<AspectRatioFitter>();
            resultFit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            var cv = UIKit.Box("Cover", frame, UIKit.Sun, false);
            cover = cv.rectTransform; cv.raycastTarget = false;
            cover.anchorMin = new Vector2(0, 0); cover.anchorMax = new Vector2(1, 0); cover.pivot = new Vector2(0.5f, 0);
            cover.anchoredPosition = Vector2.zero; cover.sizeDelta = new Vector2(0, 960);
            var cap = UIKit.Label(pResult.transform, "Caption", "YOUR PHOTO, DRAWN IN THE GAME'S STYLE", 34, UIKit.Ink);
            UIKit.Place(cap.rectTransform, 40, 1430, 1000, 60);
            MakeBtn(pResult.transform, "KEEP IT", UIKit.Plum, Color.white, 54, 80, 1530, 920, 140, Pick.Keep);
            if (HasGallery)
            {
                MakeBtn(pResult.transform, "RETAKE", Color.white, UIKit.Ink, 44, 80, 1700, 440, 120, Pick.Retake);
                MakeBtn(pResult.transform, "SAVE TO PHONE", Color.white, UIKit.Ink, 40, 560, 1700, 440, 120, Pick.Save);
            }
            else MakeBtn(pResult.transform, "RETAKE", Color.white, UIKit.Ink, 44, 80, 1700, 920, 120, Pick.Retake);

            panels = new[] { pIntro, pDenied, pCam, pBusy, pResult };
            SetPanel(pIntro);
        }

        // ---------- ui helpers ----------
        GameObject Panel(Transform parent, string name)
        {
            var n = UIKit.Node(name, parent);
            UIKit.Stretch(n);
            return n.gameObject;
        }

        void SetPanel(GameObject p)
        {
            foreach (var g in panels) g.SetActive(g == p);
        }

        Button MakeBtn(Transform parent, string label, Color bg, Color fg, int size, float x, float y, float w, float h, Pick p)
        {
            var b = UIKit.Btn(parent, "Btn" + label, label, bg, fg, size);
            UIKit.Place(b.GetComponent<RectTransform>(), x, y, w, h);
            b.onClick.AddListener(delegate { pick = p; });
            return b;
        }

        // ---------- the mission ----------
        public IEnumerator Run(string prompt)
        {
            Skipped = false;
            Result = null;
            promptText.text = prompt;
            SetPanel(pIntro);

            while (true)
            {
                pick = Pick.None;
                while (pick == Pick.None) yield return null;
                var chosen = pick;
                if (chosen == Pick.Skip) { Skipped = true; break; }

                px = null; problem = null;
                if (chosen == Pick.Sample) LoadSample();
                else if (chosen == Pick.Gallery) yield return GalleryPick();
                else if (chosen == Pick.Camera)
                {
                    bool ok = false;
                    yield return CameraPermission.Request(delegate (bool r) { ok = r; });
                    if (!ok)
                        problem = "The camera is turned off for this game.\n\nYou can allow it in your phone's Settings, then press Try Again. Or choose another way to continue.";
                    else
                        yield return CameraLoop();
                }

                if (px == null)
                {
                    if (problem != null) { deniedText.text = problem; SetPanel(pDenied); }
                    else SetPanel(pIntro);
                    continue;
                }

                SetPanel(pBusy);
                yield return Busy();
                if (Result != null) Object.Destroy(Result);
                Result = SketchStyle.Render(px, pw, ph);
                resultRaw.texture = Result;
                resultFit.aspectRatio = pw / (float)ph;
                SetPanel(pResult);
                yield return Reveal();

                bool keep = false;
                while (true)
                {
                    pick = Pick.None;
                    while (pick == Pick.None) yield return null;
                    if (pick == Pick.Save) { SaveToPhone(); continue; }
                    keep = pick == Pick.Keep;
                    break;
                }
                if (keep) break;
                SetPanel(pIntro);
            }
            StopCam();
        }

        public void Abort() { StopCam(); }

        IEnumerator Busy()
        {
            float t = 0f;
            while (t < 1.0f)
            {
                if (!host.Paused) t += Time.unscaledDeltaTime;
                busyText.text = "DRAWING" + new string('.', 1 + (int)(t * 4f) % 3);
                yield return null;
            }
        }

        IEnumerator Reveal()
        {
            float t = 0f;
            cover.sizeDelta = new Vector2(0, 960);
            while (t < 1f)
            {
                if (!host.Paused) t += Time.unscaledDeltaTime / 1.6f;
                cover.sizeDelta = new Vector2(0, 960f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t))));
                yield return null;
            }
            host.Tone(880, 1320, 0.35f, 0.06f); Motion.Buzz(200);
        }

        // ---------- live camera ----------
        IEnumerator CameraLoop()
        {
            var devices = WebCamTexture.devices;
            if (devices.Length == 0)
            {
                problem = "No camera was found on this device.\n\nYou can choose another way to continue.";
                yield break;
            }
            front = false;
            SetPanel(pCam);
            yield return StartCam();
            if (cam == null) { problem = "The camera could not start.\n\nPress Try Again, or choose another way to continue."; yield break; }

            pick = Pick.None;
            while (true)
            {
                FitPreview();
                if (pick == Pick.Back) { StopCam(); yield break; }
                if (pick == Pick.Flip)
                {
                    pick = Pick.None;
                    front = !front;
                    StopCam();
                    yield return StartCam();
                    if (cam == null) { problem = "The camera could not start."; yield break; }
                }
                else if (pick == Pick.Shutter)
                {
                    px = SketchStyle.Read(cam, 960, out pw, out ph);
                    px = SketchStyle.Orient(px, ref pw, ref ph, cam.videoRotationAngle, cam.videoVerticallyMirrored);
                    host.Tone(1500, 0, 0.06f, 0.07f); Motion.Buzz(60);   // the shutter
                    StopCam();
                    yield break;
                }
                else pick = Pick.None;
                yield return null;
            }
        }

        IEnumerator StartCam()
        {
            var devices = WebCamTexture.devices;
            string name = devices[0].name;
            foreach (var d in devices) if (d.isFrontFacing == front) { name = d.name; break; }
            cam = new WebCamTexture(name, 1280, 720, 30);
            camRaw.texture = cam;
            cam.Play();
            float t = 0f;
            while (cam.width < 100 && t < 6f) { t += Time.unscaledDeltaTime; yield return null; }
            if (cam.width < 100) StopCam();
        }

        void StopCam()
        {
            if (cam == null) return;
            cam.Stop();
            Object.Destroy(cam);
            cam = null;
            camRaw.texture = null;
        }

        void FitPreview()
        {
            if (cam == null || cam.width < 100) return;
            int ang = cam.videoRotationAngle;
            bool swap = ang == 90 || ang == 270;
            float cw = cam.width, chh = cam.height;
            float vw = swap ? chh : cw, vh = swap ? cw : chh;
            float s = Mathf.Max(1000f / vw, 1130f / vh);
            camRT.anchorMin = camRT.anchorMax = camRT.pivot = new Vector2(0.5f, 0.5f);
            camRT.sizeDelta = new Vector2(cw * s, chh * s);
            camRT.anchoredPosition = Vector2.zero;
            camRT.localEulerAngles = new Vector3(0, 0, -ang);
            camRaw.uvRect = cam.videoVerticallyMirrored ? new Rect(0, 1, 1, -1) : new Rect(0, 0, 1, 1);
            camRT.localScale = front ? (swap ? new Vector3(1, -1, 1) : new Vector3(-1, 1, 1)) : Vector3.one;
        }

        // ---------- other sources ----------
        void LoadSample()
        {
            Texture src = sample;
            if (src == null)
            {
                if (testTex == null) testTex = MakeTestImage();
                src = testTex;
            }
            px = SketchStyle.Read(src, 640, out pw, out ph);
        }

        IEnumerator GalleryPick()
        {
#if STORY_NATIVE_GALLERY
            bool done = false;
            string path = null;
            NativeGallery.GetImageFromGallery(delegate (string p) { path = p; done = true; }, "Choose a photo");
            float t = 0f;
            while (!done && t < 300f) { t += Time.unscaledDeltaTime; yield return null; }
            if (string.IsNullOrEmpty(path)) yield break;
            var tex = NativeGallery.LoadImageAtPath(path, 1024, false);
            if (tex == null) { problem = "That photo could not be opened. Please pick another one."; yield break; }
            px = SketchStyle.Read(tex, 640, out pw, out ph);
            Object.Destroy(tex);
#else
            yield break;
#endif
        }

        void SaveToPhone()
        {
#if STORY_NATIVE_GALLERY
            if (Result == null) return;
            NativeGallery.SaveImageToGallery(Result.EncodeToPNG(), "Story in Stock", "sketch_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png");
            host.Toast("Saved to your gallery");
#endif
        }

        // a small drawn cat so the whole flow can be tried without a camera
        static Texture2D MakeTestImage()
        {
            const int n = 384;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var c32 = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float fx = x / (float)n, fy = y / (float)n;
                    Color c = Color.Lerp(new Color(0.93f, 0.90f, 0.84f), new Color(0.80f, 0.74f, 0.66f), 1f - fy);
                    bool head = Ell(fx, fy, 0.5f, 0.46f, 0.28f, 0.24f);
                    bool body = Ell(fx, fy, 0.5f, 0.14f, 0.30f, 0.20f);
                    bool ears = InTri(fx, fy, 0.24f, 0.55f, 0.30f, 0.80f, 0.42f, 0.66f) || InTri(fx, fy, 0.76f, 0.55f, 0.70f, 0.80f, 0.58f, 0.66f);
                    if (head || body || ears) c = new Color(0.62f, 0.45f, 0.30f);
                    if ((head || body) && Mathf.Repeat(fx * 16f, 1f) < 0.14f && fy > 0.42f) c = new Color(0.40f, 0.27f, 0.18f);
                    if (Ell(fx, fy, 0.40f, 0.50f, 0.035f, 0.045f) || Ell(fx, fy, 0.60f, 0.50f, 0.035f, 0.045f)) c = new Color(0.08f, 0.06f, 0.05f);
                    if (Ell(fx, fy, 0.5f, 0.42f, 0.03f, 0.02f)) c = new Color(0.85f, 0.45f, 0.5f);
                    c32[y * n + x] = c;
                }
            t.SetPixels32(c32);
            t.Apply(false);
            return t;
        }

        static bool Ell(float x, float y, float cx, float cy, float rx, float ry)
        {
            float dx = (x - cx) / rx, dy = (y - cy) / ry;
            return dx * dx + dy * dy <= 1f;
        }

        static float Sgn(float px, float py, float ax, float ay, float bx, float by) { return (px - bx) * (ay - by) - (ax - bx) * (py - by); }

        static bool InTri(float px, float py, float ax, float ay, float bx, float by, float cx, float cy)
        {
            float d1 = Sgn(px, py, ax, ay, bx, by), d2 = Sgn(px, py, bx, by, cx, cy), d3 = Sgn(px, py, cx, cy, ax, ay);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }
    }
}

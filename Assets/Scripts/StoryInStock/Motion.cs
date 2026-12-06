using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace StoryInStock
{
    /// <summary>
    /// Phone movement for the mini games, and the phone's buzz.
    ///  - Gravity / Tilt: which way the phone leans (for aiming the knife).
    ///  - LinearAcceleration: movement with gravity taken out, in metres per second squared (for the arm stretch).
    ///  - AngularVelocity: how fast the phone turns (gyroscope, for the chopping wrist).
    ///  - Buzz(soft / strong): a short tick or a long rumble.
    /// Works on a phone, and in the editor through Unity Remote 5 (see Assets/HOW TO TEST ON YOUR PHONE.txt).
    /// Every game also has big buttons, so it can always be played without moving the phone.
    /// </summary>
    public static class Motion
    {
        const float G = 9.81f;
        static Vector3 gravity, last;
        static bool hasGravity, hasLast;
        static int frame = -1;
        static float energy, unit = 1f;
        static Vector3 linear, quick0, quick, sensor;
        static float sensorAt = -10f;

        /// <summary>Turns the phone's motion sensors on (call when a game starts).</summary>
        public static void Begin()
        {
#if ENABLE_INPUT_SYSTEM
            if (Accelerometer.current != null && !Accelerometer.current.enabled) InputSystem.EnableDevice(Accelerometer.current);
            if (UnityEngine.InputSystem.Gyroscope.current != null && !UnityEngine.InputSystem.Gyroscope.current.enabled) InputSystem.EnableDevice(UnityEngine.InputSystem.Gyroscope.current);
            if (GravitySensor.current != null && !GravitySensor.current.enabled) InputSystem.EnableDevice(GravitySensor.current);
            if (AttitudeSensor.current != null && !AttitudeSensor.current.enabled) InputSystem.EnableDevice(AttitudeSensor.current);
#endif
            hasGravity = false; hasLast = false; energy = 0f; linear = Vector3.zero;
        }

        /// <summary>True when the device has a motion sensor that is sending values (a phone, or Unity Remote).</summary>
        public static bool Available
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return Accelerometer.current != null && Accelerometer.current.enabled && RawAccel.sqrMagnitude > 0.0001f;
#else
                return false;
#endif
            }
        }

        /// <summary>True when the phone has a gyroscope sending values.</summary>
        public static bool HasGyro
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return UnityEngine.InputSystem.Gyroscope.current != null && UnityEngine.InputSystem.Gyroscope.current.enabled;
#else
                return false;
#endif
            }
        }

        static Vector3 RawAccel
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return Accelerometer.current != null ? Accelerometer.current.acceleration.ReadValue() : Vector3.zero;
#else
                return Vector3.zero;
#endif
            }
        }

        /// <summary>The phone's acceleration as read (gravity included).</summary>
        public static Vector3 Acceleration { get { return RawAccel; } }

        /// <summary>How fast the phone is turning (radians per second, around its x / y / z axes).</summary>
        public static Vector3 AngularVelocity
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return UnityEngine.InputSystem.Gyroscope.current != null && UnityEngine.InputSystem.Gyroscope.current.enabled ? UnityEngine.InputSystem.Gyroscope.current.angularVelocity.ReadValue() : Vector3.zero;
#else
                return Vector3.zero;
#endif
            }
        }

        // updates the gravity estimate and the movement once per frame (any of the getters may call it)
        static void Update()
        {
            if (frame == Time.frameCount) return;
            frame = Time.frameCount;
#if ENABLE_INPUT_SYSTEM
            // the phone's own gravity sensor, if it is really sending (a live sensor is never perfectly still)
            if (GravitySensor.current != null && GravitySensor.current.enabled)
            {
                var gs = GravitySensor.current.gravity.ReadValue();
                if (gs.sqrMagnitude > 0.01f && gs != sensor) { sensor = gs; sensorAt = Time.unscaledTime; }
            }
#endif
            var a = RawAccel;
            if (a.sqrMagnitude < 0.0001f) { linear = Vector3.zero; return; }
            if (!hasGravity) { gravity = a; quick0 = quick = a; hasGravity = true; }
            // smoothed twice: fast shaking cancels itself out, a real swing of the hand stays
            float q = 1f - Mathf.Exp(-Time.unscaledDeltaTime / 0.09f);
            quick0 = Vector3.Lerp(quick0, a, q); quick = Vector3.Lerp(quick, quick0, q);
            // gravity changes slowly; quick changes are the hand moving
            float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime / 0.5f);
            gravity = Vector3.Lerp(gravity, a, k);
            // some phones report g (gravity = 1), others m/s2 (gravity = 9.8)
            unit = gravity.magnitude > 3f ? 1f : G;
            // the phone's own gravity sensor knows down exactly, so even a slow, long movement of the arm is kept
            // (the smoothed estimate alone slowly takes in a slow movement, as if it were the phone tilting)
            var g = gravity;
            if (Time.unscaledTime - sensorAt < 0.5f && sensor.sqrMagnitude > 0.0001f)
            {
                var dir = sensor.normalized;
                if (Vector3.Dot(dir, gravity) < 0f) dir = -dir;   // some phones report it the other way round
                g = dir * gravity.magnitude;
            }
            linear = (a - g) * unit;
        }

        /// <summary>Which way is down, as a unit vector in phone space (x = right, y = up the screen, z = out of the screen).</summary>
        public static Vector3 Gravity { get { Update(); return hasGravity ? gravity.normalized : Vector3.down; } }

        /// <summary>Which way is down right now (follows a quick turn of the hand, ignores shaking).</summary>
        public static Vector3 Down
        {
            get
            {
                Update();
                if (Time.unscaledTime - sensorAt < 0.5f) return sensor.normalized;
                return hasGravity && quick.sqrMagnitude > 0.0001f ? quick.normalized : Vector3.down;
            }
        }

        /// <summary>The phone's movement with gravity removed, in metres per second squared.</summary>
        public static Vector3 LinearAcceleration { get { Update(); return linear; } }

        /// <summary>
        /// Call once a frame. Returns true on a quick swing / chop of the phone stronger than 'strength'
        /// (about 0.8 = a gentle flick, 1.4 = a firm swing).
        /// </summary>
        public static bool Jolt(float strength)
        {
            if (!Available) return false;
            var a = RawAccel / (RawAccel.magnitude > 3f ? G : 1f);
            if (!hasLast) { last = a; hasLast = true; return false; }
            energy = Mathf.Max(0f, energy - Time.unscaledDeltaTime * 6f) + (a - last).magnitude;
            last = a;
            if (energy < strength) return false;
            energy = 0f;
            return true;
        }

        /// <summary>
        /// The phone's movement in the ROOM (x = sideways, y = up, z = forward), in m/s2: the phone's own turning is taken
        /// out with its orientation sensor, so tilting the phone while moving it does not look like moving it the other way.
        /// Without that sensor, the phone's own axes are used.
        /// </summary>
        public static Vector3 WorldAcceleration
        {
            get
            {
                var a = LinearAcceleration;
#if ENABLE_INPUT_SYSTEM
                if (AttitudeSensor.current != null && AttitudeSensor.current.enabled)
                {
                    var q = AttitudeSensor.current.attitude.ReadValue();
                    if (Mathf.Abs(q.x) + Mathf.Abs(q.y) + Mathf.Abs(q.z) > 0.0001f) return q * a;
                }
#endif
                return a;
            }
        }

        /// <summary>The phone's orientation in the room, if it has an orientation sensor sending values (else false).</summary>
        public static bool Attitude(out Quaternion q)
        {
            q = Quaternion.identity;
#if ENABLE_INPUT_SYSTEM
            if (AttitudeSensor.current != null && AttitudeSensor.current.enabled)
            {
                q = AttitudeSensor.current.attitude.ReadValue();
                return Mathf.Abs(q.x) + Mathf.Abs(q.y) + Mathf.Abs(q.z) > 0.0001f;
            }
#endif
            return false;
        }

        /// <summary>The size of the phone's acceleration in g (1 = still, more or less when the hand bounces), gravity included.</summary>
        public static float GForce { get { var a = RawAccel; float m = a.magnitude; return m > 3f ? m / G : m; } }

        /// <summary>Called on every buzz (milliseconds): the game also plays a rumble sound, so it is felt with Unity Remote too.</summary>
        public static System.Action<long> OnBuzz;

        /// <summary>A short tick (strong = false) or a long rumble (strong = true). The editor and Unity Remote cannot buzz.</summary>
        public static void Buzz(bool strong = true) { Buzz(strong ? 450 : 40); }

        /// <summary>Buzz for this many milliseconds (Android); iPhone only knows one buzz.</summary>
        public static void Buzz(long ms)
        {
            if (OnBuzz != null) OnBuzz(ms);
#if UNITY_EDITOR
            BuzzOverUsb(ms);
#endif
#if UNITY_ANDROID && !UNITY_EDITOR
            // very short buzzes cannot be felt on most phones: at least 35 ms, at full strength
            long len = System.Math.Max(35L, ms);
            try
            {
                var vib = Vibrator();
                if (vib == null) { Handheld.Vibrate(); return; }
                if (sdk >= 26)
                {
                    // the modern way: a one-shot effect at full strength, marked as a game / alarm-like buzz so
                    // phones with "touch vibration" turned off still rumble
                    using (var fx = new AndroidJavaClass("android.os.VibrationEffect"))
                    using (var effect = fx.CallStatic<AndroidJavaObject>("createOneShot", len, 255))
                    {
                        try
                        {
                            using (var ab = new AndroidJavaObject("android.media.AudioAttributes$Builder"))
                            {
                                ab.Call<AndroidJavaObject>("setUsage", 14).Dispose();           // USAGE_GAME
                                using (var attrs = ab.Call<AndroidJavaObject>("build"))
                                    vib.Call("vibrate", effect, attrs);
                            }
                        }
                        catch { vib.Call("vibrate", effect); }                                   // the plain way
                    }
                }
                else vib.Call("vibrate", len);
            }
            catch (System.Exception e) { Debug.LogWarning("[StoryInStock] Vibration: " + e.Message); vibrator = null; Handheld.Vibrate(); }
#elif UNITY_IOS && !UNITY_EDITOR
            if (ms >= 150) Handheld.Vibrate();
#endif
        }

#if UNITY_EDITOR
        /// <summary>Unity Remote cannot buzz, so while it is connected the editor asks the phone itself over USB (adb).</summary>
        public static bool BuzzOverCable = true;
        static System.Diagnostics.Process usbBuzz;
        static float usbBuzzAt = -9f;
        static void BuzzOverUsb(long ms)
        {
            if (!BuzzOverCable || !UnityEditor.EditorApplication.isRemoteConnected) return;
            // one at a time: a tick while a long rumble is still starting is skipped
            if (usbBuzz != null && !usbBuzz.HasExited && Time.unscaledTime - usbBuzzAt < 1f) return;
            string adb = UnityEditor.EditorApplication.applicationContentsPath + "/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe";
            if (!System.IO.File.Exists(adb)) { BuzzOverCable = false; return; }
            long len = System.Math.Max(35L, ms);
            try
            {
                var si = new System.Diagnostics.ProcessStartInfo(adb,
                    "shell \"cmd vibrator_manager synced -f oneshot -a " + len + " 255 || cmd vibrator vibrate -f " + len + "\"")
                { CreateNoWindow = true, UseShellExecute = false };
                usbBuzz = System.Diagnostics.Process.Start(si); usbBuzzAt = Time.unscaledTime;
            }
            catch (System.Exception e) { BuzzOverCable = false; Debug.LogWarning("[StoryInStock] USB buzz: " + e.Message); }
        }
#endif

#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject vibrator;
        static int sdk;
        // the phone's vibration motor (Android 12+ keeps it in the VibratorManager)
        static AndroidJavaObject Vibrator()
        {
            if (vibrator != null) return vibrator;
            using (var ver = new AndroidJavaClass("android.os.Build$VERSION")) sdk = ver.GetStatic<int>("SDK_INT");
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            {
                if (sdk >= 31)
                {
                    using (var mgr = activity.Call<AndroidJavaObject>("getSystemService", "vibrator_manager"))
                        if (mgr != null) vibrator = mgr.Call<AndroidJavaObject>("getDefaultVibrator");
                }
                if (vibrator == null) vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
            }
            return vibrator;
        }
#endif
    }

    /// <summary>
    /// Feels a knife stroke by how far the hand really turns, however the phone is held: a cut is a full swing down,
    /// and the hand has to come back up before the next one. Small shakes never reach the angle, so they do nothing.
    /// </summary>
    public class SliceMotion
    {
        // degrees: how far down the hand swings for a cut, how far back up it comes, how much the direction may vary
        public static float ChopAngle = 35f, LiftAngle = 22f, StraightWithin = 30f;

        /// <summary>A stroke may take this long (seconds), so slow arms can cut too.</summary>
        public static float SlowestStroke = 2f;

        // where the hand pointed lately: a cut is a big turn away from any of these, so no fixed start position is needed
        readonly System.Collections.Generic.List<Vector3> path = new System.Collections.Generic.List<Vector3>();
        readonly System.Collections.Generic.List<float> times = new System.Collections.Generic.List<float>();
        Vector3 axis, start; bool hasAxis; float deepest;
        float vDown, vSide;  // the hand's speed straight down and sideways (m/s), for a chop without turning the wrist
        /// <summary>How fast the hand must drop straight down for a cut (m/s), and come back up for the next one.</summary>
        public static float DropSpeed = 0.7f, RiseSpeed = 0.35f;
        /// <summary>True after a cut, until the hand is lifted again.</summary>
        public bool IsDown { get; private set; }
        /// <summary>Was the last cut in the same direction as the ones before (an even cut)?</summary>
        public bool Straight { get; private set; }

        /// <summary>Start fresh. keepGrip = the phone is still held the same way (after the lesson).</summary>
        public void Reset(bool keepGrip = false) { path.Clear(); times.Clear(); IsDown = false; hasAxis &= keepGrip; vDown = vSide = 0f; }

        /// <summary>Call once a frame: 1 = a cut just happened, 2 = the hand was just lifted, 0 = nothing.</summary>
        public int Tick()
        {
            var g = Motion.Down;
            float now = Time.unscaledTime, dt = Time.unscaledDeltaTime;
            // all three axes: the movement split into "down along gravity" and "sideways"
            var a = Motion.LinearAcceleration;
            float aDown = Vector3.Dot(a, g);
            float settle = Mathf.Exp(-dt * 3f);
            vDown = vDown * settle + aDown * dt;
            vSide = vSide * settle + (a - g * aDown).magnitude * dt;
            if (IsDown)
            {
                if (vDown < -RiseSpeed) { IsDown = false; path.Clear(); times.Clear(); return 2; } // lifted straight up
                float angle = Vector3.Angle(start, g);
                if (angle > deepest) { deepest = angle; return 0; }
                if (deepest - angle < LiftAngle) return 0;
                IsDown = false; path.Clear(); times.Clear();
                return 2;
            }
            while (times.Count > 0 && now - times[0] > SlowestStroke) { times.RemoveAt(0); path.RemoveAt(0); }
            int far = -1; float most = ChopAngle;
            for (int i = 0; i < path.Count; i++)
            {
                float angle = Vector3.Angle(path[i], g);
                if (angle < most) continue;
                if (hasAxis && Vector3.Dot(Vector3.Cross(path[i], g), axis) < 0f) continue; // that was the way up
                most = angle; far = i;
            }
            if (far < 0 && vDown > DropSpeed)
            {
                // a straight drop of the hand (no wrist turn): a cut too; even when it went mostly straight down
                start = g; IsDown = true; deepest = 0f; Straight = vSide < vDown * 0.6f;
                return 1;
            }
            if (far < 0)
            {
                if (times.Count == 0 || now - times[times.Count - 1] > 0.03f) { path.Add(g); times.Add(now); }
                return 0;
            }
            start = path[far];
            var dir = Vector3.Cross(start, g).normalized;
            Straight = !hasAxis || Vector3.Angle(axis, dir) <= StraightWithin;
            axis = hasAxis ? Vector3.Slerp(axis, dir, 0.3f).normalized : dir;
            hasAxis = true; IsDown = true; deepest = most;
            return 1;
        }
    }

    /// <summary>
    /// Follows the hand in three dimensions (x, y and z, in the room): where it is compared to the start (Offset),
    /// how far it has travelled (Travel) and how hard it moved (Peak). Phones cannot measure distance exactly, so the
    /// estimate settles back by itself when the hand stops; the games ask for generous distances.
    /// </summary>
    public class ArmMotion
    {
        Vector3 velocity, offset;
        /// <summary>Metres the hand has moved since Reset (along its path).</summary>
        public float Travel { get; private set; }
        /// <summary>Where the hand is now compared to Reset, in metres (x, y, z in the room).</summary>
        public Vector3 Offset { get { return offset; } }
        /// <summary>The strongest push since Reset, in metres per second squared (a quick throw is about 12+).</summary>
        public float Peak { get; private set; }
        public Vector3 Velocity { get { return velocity; } }
        public float Speed { get { return velocity.magnitude; } }

        public void Reset() { velocity = Vector3.zero; offset = Vector3.zero; Travel = 0f; Peak = 0f; }

        public void Tick(float dt)
        {
            var a = Motion.WorldAcceleration;
            if (a.magnitude < 0.35f) a = Vector3.zero;          // ignore the hand's small shakes
            velocity += a * dt;
            velocity *= Mathf.Exp(-dt * 0.6f);                  // let it settle when the arm stops (no slow drift)
            offset += velocity * dt;
            offset *= Mathf.Exp(-dt * 0.25f);
            Travel += velocity.magnitude * dt;
            Peak = Mathf.Max(Peak, a.magnitude);
        }

        /// <summary>How far the hand has moved along a direction since Reset (negative = the other way).</summary>
        public float Along(Vector3 dir) { return dir.sqrMagnitude > 0f ? Vector3.Dot(offset, dir.normalized) : 0f; }
    }
}

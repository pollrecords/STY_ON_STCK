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
            linear = (a - gravity) * unit;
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

        /// <summary>A short tick (strong = false) or a long rumble (strong = true). The editor and Unity Remote cannot buzz.</summary>
        public static void Buzz(bool strong = true) { Buzz(strong ? 450 : 40); }

        /// <summary>Buzz for this many milliseconds (Android); iPhone only knows one buzz.</summary>
        public static void Buzz(long ms)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var vib = activity.Call<AndroidJavaObject>("getSystemService", "vibrator"))
                    vib.Call("vibrate", ms);
            }
            catch { Handheld.Vibrate(); }
#elif UNITY_IOS && !UNITY_EDITOR
            if (ms >= 150) Handheld.Vibrate();
#endif
        }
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
        /// <summary>True after a cut, until the hand is lifted again.</summary>
        public bool IsDown { get; private set; }
        /// <summary>Was the last cut in the same direction as the ones before (an even cut)?</summary>
        public bool Straight { get; private set; }

        /// <summary>Start fresh. keepGrip = the phone is still held the same way (after the lesson).</summary>
        public void Reset(bool keepGrip = false) { path.Clear(); times.Clear(); IsDown = false; hasAxis &= keepGrip; }

        /// <summary>Call once a frame: 1 = a cut just happened, 2 = the hand was just lifted, 0 = nothing.</summary>
        public int Tick()
        {
            var g = Motion.Down;
            float now = Time.unscaledTime;
            if (IsDown)
            {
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
    /// Follows how far the phone (the player's hand) travels, from the accelerometer: for "stretch your arm out slowly".
    /// It is an estimate (phones cannot measure distance exactly), so the targets in the games are kept generous.
    /// </summary>
    public class ArmMotion
    {
        Vector3 velocity;
        /// <summary>Metres the hand has moved since Reset (about).</summary>
        public float Travel { get; private set; }
        /// <summary>The strongest push since Reset, in metres per second squared (a quick throw is about 12+).</summary>
        public float Peak { get; private set; }
        public float Speed { get { return velocity.magnitude; } }

        public void Reset() { velocity = Vector3.zero; Travel = 0f; Peak = 0f; }

        public void Tick(float dt)
        {
            var a = Motion.LinearAcceleration;
            if (a.magnitude < 0.35f) a = Vector3.zero;          // ignore the hand's small shakes
            velocity += a * dt;
            velocity *= Mathf.Exp(-dt * 1.1f);                  // let it settle when the arm stops (no slow drift)
            Travel += velocity.magnitude * dt;
            Peak = Mathf.Max(Peak, a.magnitude);
        }
    }
}

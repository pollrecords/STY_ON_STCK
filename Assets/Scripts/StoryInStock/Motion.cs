using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace StoryInStock
{
    /// <summary>
    /// Phone movement for the mini games: a quick swing or chop of the phone ("jolt") and the phone's buzz.
    /// Works on a phone, and in the editor through Unity Remote 5 (see Assets/HOW TO TEST ON YOUR PHONE.txt).
    /// Every game also has big buttons, so it can always be played without moving the phone.
    /// </summary>
    public static class Motion
    {
        static Vector3 last;
        static bool hasLast;
        static float energy;

        /// <summary>Turns the phone's motion sensor on (call when a game starts).</summary>
        public static void Begin()
        {
#if ENABLE_INPUT_SYSTEM
            if (Accelerometer.current != null && !Accelerometer.current.enabled) InputSystem.EnableDevice(Accelerometer.current);
#endif
            hasLast = false; energy = 0f;
        }

        /// <summary>True when the device has a motion sensor we can read (a phone, or Unity Remote).</summary>
        public static bool Available
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return Accelerometer.current != null && Accelerometer.current.enabled;
#else
                return false;
#endif
            }
        }

        /// <summary>The phone's acceleration in g (1 = gravity).</summary>
        public static Vector3 Acceleration
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return Available ? Accelerometer.current.acceleration.ReadValue() : Vector3.zero;
#else
                return Vector3.zero;
#endif
            }
        }

        /// <summary>
        /// Call once a frame. Returns true on a quick swing / chop of the phone stronger than 'strength'
        /// (about 0.8 = a gentle flick, 1.4 = a firm swing).
        /// </summary>
        public static bool Jolt(float strength)
        {
            if (!Available) return false;
            var a = Acceleration;
            if (!hasLast) { last = a; hasLast = true; return false; }
            energy = Mathf.Max(0f, energy - Time.unscaledDeltaTime * 6f) + (a - last).magnitude;
            last = a;
            if (energy < strength) return false;
            energy = 0f;
            return true;
        }

        /// <summary>A short buzz (on a phone; the editor and Unity Remote cannot buzz).</summary>
        public static void Buzz()
        {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            Handheld.Vibrate();
#endif
        }
    }
}

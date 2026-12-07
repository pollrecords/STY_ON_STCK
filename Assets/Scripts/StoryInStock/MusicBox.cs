using UnityEngine;

namespace StoryInStock
{
    /// <summary>
    /// Background music and ambience. Songs melt into each other, and get quieter while someone is speaking.
    /// The story uses it with @music and @ambience; the store (home page) plays its own (StoryGame: Home music).
    /// </summary>
    public class MusicBox : MonoBehaviour
    {
        /// <summary>When one of these is playing, the music steps back.</summary>
        public AudioSource[] voices = new AudioSource[0];

        AudioSource song, old, air;
        float songVol, airVol, duck = 1f, songLevel, airLevel;

        void Awake()
        {
            song = Make(); old = Make(); air = Make();
        }

        AudioSource Make()
        {
            var go = new GameObject("Sound"); go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
#if !UNITY_WEBGL
            var f = go.AddComponent<AudioLowPassFilter>(); f.cutoffFrequency = 22000f; f.enabled = false; // (web browsers have no sound filters)
#endif
            s.loop = true; s.playOnAwake = false; s.volume = 0f;
            return s;
        }

        bool outside; float muffle;

        /// <summary>fromOutside = heard through the wall (soft, no sharp highs). The same song opens up when it comes inside.</summary>
        public void Play(AudioClip clip, float volume, bool fromOutside = false)
        {
            outside = fromOutside;
            songVol = volume;
            if (song.clip == clip && song.isPlaying) return; // same song: only the volume changes
            var t = old; old = song; song = t;
            songLevel = 0f;
            if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData(); // phones: make sure the music is ready
            song.clip = clip; song.volume = 0f; song.Play();
        }

        public void Ambience(AudioClip clip, float volume)
        {
            airVol = volume;
            if (air.clip == clip && air.isPlaying) return;
            if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
            airLevel = 0f; air.clip = clip; air.volume = 0f; air.Play();
        }

        /// <summary>Turns the music down while a game needs the player to hear its sounds (1 = normal).</summary>
        public float Hush = 1f;
        float hush = 1f;

        /// <summary>All music and ambience, under the voices (1 = as the script asks).</summary>
        public static float Background = 0.7f;
        /// <summary>How far the music and the ambience dip while someone speaks, so every word is clear.</summary>
        public static float SongUnderVoice = 0.22f, AirUnderVoice = 0.35f;
        float airDuck = 1f;

        public void StopMusic() { songVol = 0f; }
        public void StopAmbience() { airVol = 0f; }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            bool talking = false;
            foreach (var v in voices) if (v != null && v.isPlaying) talking = true;
            // down quickly when a line starts, back up gently after it
            duck = Mathf.MoveTowards(duck, talking ? SongUnderVoice : 1f, dt * (talking ? 3f : 1.2f));
            airDuck = Mathf.MoveTowards(airDuck, talking ? AirUnderVoice : 1f, dt * (talking ? 3f : 1.2f));
            songLevel = Mathf.MoveTowards(songLevel, songVol, dt * 0.35f);
            airLevel = Mathf.MoveTowards(airLevel, airVol, dt * 0.35f);
            muffle = Mathf.MoveTowards(muffle, outside ? 1f : 0f, dt * 0.5f);
            var lp = song.GetComponent<AudioLowPassFilter>();
            if (lp != null) { lp.enabled = muffle > 0.01f; lp.cutoffFrequency = Mathf.Lerp(22000f, 1800f, Mathf.Sqrt(muffle)); }
            float through = lp != null ? 1f : Mathf.Lerp(1f, 0.6f, muffle);  // no filter: "outside" is just softer
            hush = Mathf.MoveTowards(hush, Hush, dt * 1.5f);
            song.volume = songLevel * duck * hush * through * Background;
            air.volume = airLevel * Mathf.Lerp(0.5f, 1f, hush) * airDuck * Background;
            old.volume = Mathf.MoveTowards(old.volume, 0f, dt * 0.35f);
            if (old.isPlaying && old.volume <= 0f) old.Stop();
            if (song.isPlaying && songVol <= 0f && songLevel <= 0f) song.Stop();
            else if (!song.isPlaying && song.clip != null && songVol > 0f && song.clip.loadState == AudioDataLoadState.Loaded) song.Play();
            if (!air.isPlaying && air.clip != null && airVol > 0f && air.clip.loadState == AudioDataLoadState.Loaded) air.Play();
            if (air.isPlaying && airVol <= 0f && airLevel <= 0f) air.Stop();
        }
    }
}

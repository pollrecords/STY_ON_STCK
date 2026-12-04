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
            var f = go.AddComponent<AudioLowPassFilter>(); f.cutoffFrequency = 22000f; f.enabled = false;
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
            song.clip = clip; song.volume = 0f; song.Play();
        }

        public void Ambience(AudioClip clip, float volume)
        {
            airVol = volume;
            if (air.clip == clip && air.isPlaying) return;
            airLevel = 0f; air.clip = clip; air.volume = 0f; air.Play();
        }

        public void StopMusic() { songVol = 0f; }
        public void StopAmbience() { airVol = 0f; }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            bool talking = false;
            foreach (var v in voices) if (v != null && v.isPlaying) talking = true;
            duck = Mathf.MoveTowards(duck, talking ? 0.45f : 1f, dt * 2f);
            songLevel = Mathf.MoveTowards(songLevel, songVol, dt * 0.35f);
            airLevel = Mathf.MoveTowards(airLevel, airVol, dt * 0.35f);
            muffle = Mathf.MoveTowards(muffle, outside ? 1f : 0f, dt * 0.5f);
            var lp = song.GetComponent<AudioLowPassFilter>();
            lp.enabled = muffle > 0.01f; lp.cutoffFrequency = Mathf.Lerp(22000f, 1800f, Mathf.Sqrt(muffle));
            song.volume = songLevel * duck;
            air.volume = airLevel;
            old.volume = Mathf.MoveTowards(old.volume, 0f, dt * 0.35f);
            if (old.isPlaying && old.volume <= 0f) old.Stop();
            if (song.isPlaying && songVol <= 0f && songLevel <= 0f) song.Stop();
            if (air.isPlaying && airVol <= 0f && airLevel <= 0f) air.Stop();
        }
    }
}

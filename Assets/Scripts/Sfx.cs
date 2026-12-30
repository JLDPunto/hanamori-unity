using System.Collections.Generic;
using UnityEngine;

namespace Hanamori
{
    /// Sound effects and music.
    public sealed class Sfx : MonoBehaviour
    {
        static Sfx _me;
        readonly Dictionary<string, AudioClip> _bank = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, float> _last = new Dictionary<string, float>();
        readonly AudioSource[] _pool = new AudioSource[14];
        int _next;
        AudioSource _explore, _battle;
        string _mood = "";
        public static string CurrentMood { get { return _me != null ? _me._mood : ""; } }

        public static void Setup(GameObject host)
        {
            _me = host.AddComponent<Sfx>();
            for (int i = 0; i < _me._pool.Length; i++) _me._pool[i] = _me.Source();
            _me._explore = _me.Source();
            _me._battle = _me.Source();
            _me._explore.loop = _me._battle.loop = true;
            _me._explore.volume = _me._battle.volume = 0f;
        }

        AudioSource Source()
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            return s;
        }

        AudioClip Clip(string n)
        {
            if (_bank.TryGetValue(n, out var c)) return c;
            c = Resources.Load<AudioClip>("audio/" + n);
            if (c == null) Debug.LogWarning("Missing sound " + n);
            _bank[n] = c;
            return c;
        }

        public static void Play(string n, float pitch = 1f, float quieter = 0f)
        {
            if (_me == null || G.Volume <= 0.01f) return;
            float now = Time.unscaledTime;
            if (_me._last.TryGetValue(n, out float t) && now - t < 0.035f) return;
            _me._last[n] = now;
            var c = _me.Clip(n);
            if (c == null) return;
            var s = _me._pool[_me._next];
            _me._next = (_me._next + 1) % _me._pool.Length;
            s.clip = c;
            s.pitch = pitch;
            s.volume = G.Volume * Mathf.Pow(10f, -quieter / 20f);
            s.Play();
        }

        /// quieter with distance from the camera
        public static void PlayAt(string n, Vector3 pos, float pitch = 1f)
        {
            if (Game.Me == null) return;
            float d = Vector3.Distance(Game.Me.Cam.transform.position, pos);
            if (d < 32f) Play(n, pitch, d * 0.55f);
        }

        /// "explore", "battle" or "" for silence
        public static void Mood(string m)
        {
            if (_me == null) return;
            _me._mood = m;
        }

        void Update()
        {
            string m = G.Music ? _mood : "";
            Fade(_explore, "music_explore", m == "explore", 9f);
            Fade(_battle, "music_battle", m == "battle", 10f);
        }

        void Fade(AudioSource s, string clip, bool on, float quieter)
        {
            float goal = on ? G.Volume * Mathf.Pow(10f, -quieter / 20f) : 0f;
            if (on && !s.isPlaying)
            {
                if (s.clip == null) s.clip = Clip(clip);
                if (s.clip == null) return;
                s.Play();
            }
            s.volume = Mathf.MoveTowards(s.volume, goal, Time.unscaledDeltaTime * 0.3f);
            if (!on && s.volume <= 0f && s.isPlaying) s.Pause();
        }
    }
}

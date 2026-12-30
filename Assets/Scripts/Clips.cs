using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hanamori
{
    /// One recorded movement: a turn for every bone and the place of the hips, 30 times a second.
    public sealed class Clip
    {
        public string Name;
        public float Length, First, Rate;
        public bool Loops;
        public Quaternion[][] Turns; // by bone, null when the bone does not move
        public Vector3[] Hips;

        public void Sample(float t, int bone, ref Quaternion q)
        {
            var k = Turns[bone];
            if (k == null) return;
            if (k.Length == 1) { q = k[0]; return; }
            float f = Mathf.Clamp((t - First) * Rate, 0f, k.Length - 1);
            int i = Math.Min((int)f, k.Length - 2);
            q = Quaternion.Slerp(k[i], k[i + 1], f - i);
        }

        public Vector3 HipsAt(float t)
        {
            if (Hips.Length == 1) return Hips[0];
            float f = Mathf.Clamp((t - First) * Rate, 0f, Hips.Length - 1);
            int i = Math.Min((int)f, Hips.Length - 2);
            return Vector3.LerpUnclamped(Hips[i], Hips[i + 1], f - i);
        }
    }

    /// All movements, shared by every character.
    public static class Clips
    {
        static readonly HashSet<string> Looping = new HashSet<string> { "idle", "walk", "run", "sprint", "jump_loop", "sword_idle", "spell_idle", "talk", "dance", "swim", "swim_idle", "sit", "fold_arms", "ninja_loop", "zombie_walk" };
        public static string[] Bones;
        static Dictionary<string, Clip> _all;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() { _all = null; Bones = null; }

        public static Clip Get(string name)
        {
            if (_all == null) Load(Resources.Load<TextAsset>("anims/anims").bytes);
            if (_all.TryGetValue(name, out var c)) return c;
            Debug.LogError("No movement called " + name);
            return _all["idle"];
        }

        public static IEnumerable<string> Names { get { Get("idle"); return _all.Keys; } }

        static void Load(byte[] file)
        {
            var g = new Glb(file);
            var nodes = g.Doc["nodes"];
            var bones = new List<string>();
            var slot = new Dictionary<int, int>();
            var anims = g.Doc["animations"];
            _all = new Dictionary<string, Clip>();
            for (int a = 0; a < anims.Count; a++)
                for (int c = 0; c < anims[a]["channels"].Count; c++)
                {
                    int n = anims[a]["channels"][c]["target"]["node"].Int();
                    if (slot.ContainsKey(n)) continue;
                    slot[n] = bones.Count;
                    bones.Add(nodes[n]["name"].Text());
                }
            Bones = bones.ToArray();
            for (int a = 0; a < anims.Count; a++)
            {
                var an = anims[a];
                var clip = new Clip { Name = an["name"].Text(), Turns = new Quaternion[Bones.Length][], Hips = new[] { Vector3.up }, Rate = 30f };
                clip.Loops = Looping.Contains(clip.Name);
                int longest = 0;
                for (int c = 0; c < an["channels"].Count; c++)
                {
                    var ch = an["channels"][c];
                    var sm = an["samplers"][ch["sampler"].Int()];
                    var time = g.Floats(sm["input"].Int(), out _);
                    if (time.Length > longest)
                    {
                        longest = time.Length;
                        clip.First = time[0];
                        if (time.Length > 1) clip.Rate = (time.Length - 1) / (time[time.Length - 1] - time[0]);
                    }
                    clip.Length = Mathf.Max(clip.Length, time[time.Length - 1]);
                    string path = ch["target"]["path"].Text();
                    if (path == "rotation") clip.Turns[slot[ch["target"]["node"].Int()]] = g.Turns(sm["output"].Int());
                    else if (path == "translation") clip.Hips = g.Vectors(sm["output"].Int());
                }
                _all[clip.Name] = clip;
            }
        }
    }

    /// Plays movements on a skeleton and blends from one to the next.
    public sealed class Mover
    {
        struct Part { public Clip Clip; public float T, Speed, Weight, Rate; }

        readonly Transform[] _bones;
        readonly Transform _hips;
        readonly float _size;
        readonly List<Part> _parts = new List<Part>();

        public Mover(Dictionary<string, Transform> bones, float hips)
        {
            Clips.Get("idle");
            _size = hips;
            _bones = new Transform[Clips.Bones.Length];
            for (int i = 0; i < _bones.Length; i++) bones.TryGetValue(Clips.Bones[i], out _bones[i]);
            bones.TryGetValue("Hips", out _hips);
        }

        public bool Playing
        {
            get
            {
                if (_parts.Count == 0) return false;
                var p = _parts[_parts.Count - 1];
                return p.Clip.Loops || p.T < p.Clip.Length;
            }
        }

        public void SetSpeed(float s)
        {
            if (_parts.Count == 0) return;
            var p = _parts[_parts.Count - 1];
            p.Speed = s;
            _parts[_parts.Count - 1] = p;
        }

        /// jumps to a time in the newest movement
        public void Skip(float t)
        {
            if (_parts.Count == 0) return;
            var p = _parts[_parts.Count - 1];
            p.T = t;
            _parts[_parts.Count - 1] = p;
        }

        public void Play(string name, float blend, float speed)
        {
            if (blend <= 0f) _parts.Clear();
            while (_parts.Count > 3) _parts.RemoveAt(0);
            _parts.Add(new Part { Clip = Clips.Get(name), Speed = speed, Weight = _parts.Count == 0 ? 1f : 0f, Rate = blend > 0f ? 1f / blend : 0f });
        }

        public void Tick(float dt)
        {
            if (_parts.Count == 0) return;
            for (int i = 0; i < _parts.Count; i++)
            {
                var p = _parts[i];
                p.T += dt * p.Speed;
                if (p.Clip.Loops && p.Clip.Length > 0f) p.T %= p.Clip.Length;
                else p.T = Mathf.Min(p.T, p.Clip.Length);
                p.Weight = Mathf.Min(1f, p.Weight + dt * p.Rate);
                _parts[i] = p;
            }
            for (int i = _parts.Count - 1; i > 0; i--)
                if (_parts[i].Weight >= 1f) { _parts.RemoveRange(0, i); break; }
            Vector3 hips = _parts[0].Clip.HipsAt(_parts[0].T);
            for (int i = 1; i < _parts.Count; i++) hips = Vector3.LerpUnclamped(hips, _parts[i].Clip.HipsAt(_parts[i].T), _parts[i].Weight);
            if (_hips != null) _hips.localPosition = hips * _size;
            for (int b = 0; b < _bones.Length; b++)
            {
                if (_bones[b] == null) continue;
                Quaternion q = Quaternion.identity;
                _parts[0].Clip.Sample(_parts[0].T, b, ref q);
                for (int i = 1; i < _parts.Count; i++)
                {
                    Quaternion r = Quaternion.identity;
                    _parts[i].Clip.Sample(_parts[i].T, b, ref r);
                    q = Quaternion.Slerp(q, r, _parts[i].Weight);
                }
                _bones[b].localRotation = q;
            }
        }
    }
}

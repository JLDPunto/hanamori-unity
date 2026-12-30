using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hanamori
{
    /// Small animations: calls a step with a number from 0 to 1, then an end.
    public static class Tween
    {
        sealed class Job { public UnityEngine.Object Owner; public bool Owned; public float T, Wait, Length; public Action<float> Step; public Action End; }
        static readonly List<Job> Jobs = new List<Job>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Clear() { Jobs.Clear(); }

        /// stops by itself when the owner is destroyed; give no owner for things that always finish
        public static void Run(UnityEngine.Object owner, float length, Action<float> step, Action end = null, float wait = 0f)
        {
            Jobs.Add(new Job { Owner = owner, Owned = owner != null, Length = Mathf.Max(0.0001f, length), Step = step, End = end, Wait = wait });
        }

        public static void Tick(float dt)
        {
            int n = Jobs.Count; // jobs added while ticking start with the next frame
            for (int i = 0; i < n && i < Jobs.Count; i++)
            {
                var j = Jobs[i];
                if (j == null) continue;
                if (j.Owned && j.Owner == null) { Jobs[i] = null; continue; }
                if (j.Wait > 0f) { j.Wait -= dt; continue; }
                j.T += dt;
                float u = Mathf.Min(1f, j.T / j.Length);
                j.Step?.Invoke(u);
                if (u < 1f || i >= Jobs.Count || Jobs[i] != j) continue;
                Jobs[i] = null;
                j.End?.Invoke();
            }
            Jobs.RemoveAll(j => j == null);
        }

        public static float Out(float u) { return 1f - (1f - u) * (1f - u); }
        public static float OutCubic(float u) { u = 1f - u; return 1f - u * u * u; }
        /// goes a little too far and comes back
        public static float OutBack(float u) { u -= 1f; return 1f + 2.70158f * u * u * u + 1.70158f * u * u; }
    }
}

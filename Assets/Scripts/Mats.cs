using System.Collections.Generic;
using UnityEngine;

namespace Hanamori
{
    /// Shaders, materials and pictures, loaded once.
    public static class Mats
    {
        public static readonly Vector3 SunDirection = new Vector3(0.45f, 0.72f, -0.53f).normalized;
        static readonly Dictionary<string, Shader> Shaders = new Dictionary<string, Shader>();
        static readonly Dictionary<string, Texture2D> Pictures = new Dictionary<string, Texture2D>();
        static Material _prop;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() { Shaders.Clear(); Pictures.Clear(); _prop = null; }

        public static void Setup()
        {
            Shader.SetGlobalVector("_SunDir", SunDirection);
            Shader.SetGlobalVector("_SunColor", new Vector4(1f, 0.985f, 0.95f, 1f));
            Shader.SetGlobalVector("_ShadeColor", new Vector4(0.86f, 0.82f, 0.95f, 1f));
            Shader.SetGlobalVector("_HeroPos", new Vector4(0, 0, 0, 1));
            Shader.SetGlobalTexture("_NoiseTex", Tex("noise"));
        }

        public static Material Make(string shader)
        {
            if (!Shaders.TryGetValue(shader, out var s) || s == null)
            {
                s = Resources.Load<Shader>("Shaders/" + shader);
                if (s == null) { Debug.LogError("Missing shader " + shader); s = Shader.Find("Universal Render Pipeline/Unlit"); }
                Shaders[shader] = s;
            }
            return new Material(s) { name = shader, enableInstancing = true };
        }

        /// a picture from Resources, by its path without the ending, e.g. "icons/blade"; plain names are in "tex"
        public static Texture2D Tex(string name)
        {
            if (Pictures.TryGetValue(name, out var t) && t != null) return t;
            t = Resources.Load<Texture2D>(name.Contains("/") ? name : "tex/" + name);
            if (t == null) { Debug.LogError("Missing picture " + name); t = Texture2D.whiteTexture; }
            Pictures[name] = t;
            return t;
        }

        /// the shared look of buildings, weapons, armour and rocks
        public static Material Prop { get { if (_prop == null) _prop = Make("Prop"); return _prop; } }

        public static Material Sky()
        {
            var m = Make("Sky");
            m.SetTexture("_MainTex", Tex("sky"));
            return m;
        }

        public static Material Leaves(string tex, string lit, string mid, string dark)
        {
            var m = Make("Leaves");
            m.SetTexture("_MainTex", Tex(tex));
            m.SetColor("_Lit", U.Hex(lit));
            m.SetColor("_Mid", U.Hex(mid));
            m.SetColor("_Dark", U.Hex(dark));
            return m;
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace Hanamori
{
    /// Short-lived effects: sword arcs, sparks, rings, pillars, lightning.
    public sealed class Fx : MonoBehaviour
    {
        public const int Glow = 0, Star = 1, Ring = 2;

        /// a glowing picture that always faces the camera
        public sealed class Bit
        {
            public int Tex;
            public Vector3 From, To;
            public float Size0, Size1, Alpha0, Alpha1, T, Length, Wait;
            public Color Color;
            public int Ease; // 0 straight, 1 out, 2 out more
            public bool Stays, Gone;
            public Transform Parent;
        }

        public static Fx Me;
        readonly List<Bit> _bits = new List<Bit>();
        readonly Mesh[] _meshes = new Mesh[3];
        readonly List<Vector3>[] _v = new List<Vector3>[3];
        readonly List<Color32>[] _c = new List<Color32>[3];
        readonly List<Vector2>[] _uv = new List<Vector2>[3];
        readonly List<int>[] _i = new List<int>[3];
        readonly Dictionary<Material, Stack<MeshRenderer>> _pool = new Dictionary<Material, Stack<MeshRenderer>>();
        MaterialPropertyBlock _block;
        Mesh _slash, _quad, _pillar;
        Material _slashMat, _ringMat, _pillarMat, _lineMat;
        static readonly int ColorId = Shader.PropertyToID("_Color"), TimeId = Shader.PropertyToID("_T"), FillId = Shader.PropertyToID("_Fill"), AlphaId = Shader.PropertyToID("_Alpha");

        public static void Setup(Transform parent)
        {
            var g = new GameObject("Effects");
            g.transform.SetParent(parent, false);
            Me = g.AddComponent<Fx>();
            Me.Build();
        }

        void Build()
        {
            _block = new MaterialPropertyBlock();
            string[] tex = { "glow", "spark", "ring" };
            for (int i = 0; i < 3; i++)
            {
                _v[i] = new List<Vector3>(); _c[i] = new List<Color32>(); _uv[i] = new List<Vector2>(); _i[i] = new List<int>();
                _meshes[i] = new Mesh { name = "Glow " + tex[i] };
                _meshes[i].MarkDynamic();
                var m = Mats.Make("FxAdd");
                m.SetTexture("_MainTex", Mats.Tex(tex[i]));
                Renderer("Glow " + tex[i], _meshes[i], m, transform);
            }
            _slash = SlashMesh();
            _quad = FlatQuad();
            _pillar = PillarMesh();
            _slashMat = Mats.Make("FxSlash");
            _ringMat = Mats.Make("FxRing");
            _pillarMat = Mats.Make("FxPillar");
            _lineMat = Mats.Make("FxAdd");
        }

        public static MeshRenderer Renderer(string name, Mesh mesh, Material mat, Transform parent)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return r;
        }

        static Mesh SlashMesh()
        {
            const int n = 22;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var ix = new List<int>();
            for (int i = 0; i <= n; i++)
            {
                float u = (float)i / n, a = Mathf.Lerp(-1.25f, 1.25f, u);
                var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                v.Add(d * 0.45f); uv.Add(new Vector2(u, 0));
                v.Add(d); uv.Add(new Vector2(u, 1));
            }
            for (int i = 0; i < n; i++) Strip(ix, i * 2);
            return Make("Slash", v, uv, ix);
        }

        static void Strip(List<int> ix, int a) { ix.Add(a); ix.Add(a + 1); ix.Add(a + 2); ix.Add(a + 1); ix.Add(a + 3); ix.Add(a + 2); }

        static Mesh Make(string name, List<Vector3> v, List<Vector2> uv, List<int> ix)
        {
            var white = new List<Color32>();
            for (int i = 0; i < v.Count; i++) white.Add(new Color32(255, 255, 255, 255));
            var m = new Mesh { name = name };
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.SetColors(white);
            m.SetTriangles(ix, 0);
            m.RecalculateBounds();
            return m;
        }

        /// one metre wide, lying on the ground
        public static Mesh FlatQuad()
        {
            return Make("Flat",
                new List<Vector3> { new Vector3(-0.5f, 0, -0.5f), new Vector3(-0.5f, 0, 0.5f), new Vector3(0.5f, 0, -0.5f), new Vector3(0.5f, 0, 0.5f) },
                new List<Vector2> { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 0), new Vector2(1, 1) },
                new List<int> { 0, 1, 2, 1, 3, 2 });
        }

        /// an open tube, one metre high, a little wider at the top
        static Mesh PillarMesh()
        {
            const int n = 20;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var ix = new List<int>();
            for (int i = 0; i <= n; i++)
            {
                float a = U.Tau * i / n;
                var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                v.Add(d); uv.Add(new Vector2((float)i / n, 0));
                v.Add(d * 1.15f + Vector3.up); uv.Add(new Vector2((float)i / n, 1));
            }
            for (int i = 0; i < n; i++) Strip(ix, i * 2);
            return Make("Pillar", v, uv, ix);
        }

        // -------------------------------------------------------------- glowing pictures
        public Bit Add(int tex, Vector3 p, float size, Color c)
        {
            var b = new Bit { Tex = tex, From = p, To = p, Size0 = size, Size1 = size, Alpha0 = c.a, Alpha1 = c.a, Color = c, Length = 1f };
            _bits.Add(b);
            return b;
        }

        /// one that stays until Gone is set
        public Bit Keep(int tex, Vector3 p, float size, Color c, Transform parent = null)
        {
            var b = Add(tex, p, size, c);
            b.Stays = true;
            b.Parent = parent;
            return b;
        }

        public void Trail(Vector3 p, float size, Color c, float length)
        {
            var b = Add(Glow, p, size, c);
            b.Size1 = 0.04f;
            b.Length = length;
        }

        /// hit spark: a flash plus a few flying stars
        public void Pop(Vector3 p, Color col, float size = 1f)
        {
            var s = Add(Star, p, 0.4f * size, U.Light(col, 0.4f));
            s.Size1 = 1.7f * size; s.Alpha1 = 0f; s.Length = 0.2f; s.Ease = 1;
            for (int i = 0; i < 5; i++)
            {
                var d = new Vector3(Bell(), Random.Range(0.2f, 1.4f), Bell()).normalized * (Random.Range(0.7f, 1.5f) * size);
                var q = Add(Star, p, Random.Range(0.18f, 0.34f) * size, col);
                q.To = p + d; q.Size1 = 0.03f; q.Length = 0.34f; q.Ease = 2;
            }
        }

        public void Burst(Vector3 p, Color col, float size)
        {
            var s = Add(Glow, p, 0.5f, col);
            s.Size1 = size * 2.4f; s.Alpha1 = 0f; s.Length = 0.32f; s.Ease = 2;
            var r = Add(Ring, p, 0.4f, U.Light(col, 0.3f));
            r.Size1 = size * 2.6f; r.Alpha1 = 0f; r.Length = 0.3f; r.Ease = 1;
            for (int i = 0; i < 6; i++) PopStar(p + new Vector3(Bell(), Random.value, Bell()) * (size * 0.5f), col);
        }

        public void PopStar(Vector3 p, Color col, float rise = 0.7f)
        {
            var q = Add(Star, p, Random.Range(0.2f, 0.42f), col);
            q.To = p + Vector3.up * rise; q.Size1 = 0.02f; q.Length = 0.7f;
        }

        /// a random number around 0, mostly within -1 and 1
        public static float Bell()
        {
            float a = Mathf.Max(1e-6f, Random.value);
            return Mathf.Sqrt(-2f * Mathf.Log(a)) * Mathf.Cos(U.Tau * Random.value);
        }
        public static float Bell(float size) { return Bell() * size; }

        void LateUpdate()
        {
            if (Game.Me == null || Game.Me.Cam == null) return;
            Redraw(Time.deltaTime, Game.Me.Cam.transform);
        }

        void Redraw(float dt, Transform cam)
        {
            for (int i = 0; i < 3; i++) { _v[i].Clear(); _c[i].Clear(); _uv[i].Clear(); _i[i].Clear(); }
            Vector3 right = cam.right * 0.5f, up = cam.up * 0.5f;
            int keep = 0;
            for (int n = 0; n < _bits.Count; n++)
            {
                var b = _bits[n];
                if (b.Gone) continue;
                float u = 0f;
                if (!b.Stays)
                {
                    b.T += dt;
                    u = b.T / b.Length;
                    if (u >= 1f) continue;
                    if (b.Ease == 1) u = Tween.Out(u); else if (b.Ease == 2) u = Tween.OutCubic(u);
                }
                _bits[keep++] = b;
                var p = Vector3.LerpUnclamped(b.From, b.To, u);
                if (b.Parent != null) p += b.Parent.position;
                float s = Mathf.LerpUnclamped(b.Size0, b.Size1, u);
                var col = b.Color;
                col.a = Mathf.Clamp01(Mathf.LerpUnclamped(b.Alpha0, b.Alpha1, u));
                Color32 c = col;
                var v = _v[b.Tex];
                int f = v.Count;
                v.Add(p - right * s - up * s); v.Add(p - right * s + up * s); v.Add(p + right * s - up * s); v.Add(p + right * s + up * s);
                for (int k = 0; k < 4; k++) _c[b.Tex].Add(c);
                var uv = _uv[b.Tex];
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(1, 1));
                Strip(_i[b.Tex], f);
            }
            _bits.RemoveRange(keep, _bits.Count - keep);
            for (int i = 0; i < 3; i++)
            {
                var m = _meshes[i];
                m.Clear();
                if (_v[i].Count == 0) continue;
                if (_v[i].Count > 65000) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(_v[i]);
                m.SetColors(_c[i]);
                m.SetUVs(0, _uv[i]);
                m.SetTriangles(_i[i], 0);
                m.RecalculateBounds();
            }
        }

        // -------------------------------------------------------------- shapes
        MeshRenderer Take(Mesh mesh, Material mat, Transform parent)
        {
            if (!_pool.TryGetValue(mat, out var free)) _pool[mat] = free = new Stack<MeshRenderer>();
            MeshRenderer r = null;
            while (r == null && free.Count > 0) r = free.Pop();
            if (r == null) r = Renderer(mat.name, mesh, mat, transform);
            r.transform.SetParent(parent != null ? parent : transform, false);
            r.gameObject.SetActive(true);
            return r;
        }

        void Return(MeshRenderer r, Material mat)
        {
            if (r == null) return;
            r.gameObject.SetActive(false);
            r.transform.SetParent(transform, false);
            _pool[mat].Push(r);
        }

        void Set(MeshRenderer r, Color c, int id, float v, int id2 = 0, float v2 = 0f)
        {
            _block.Clear();
            _block.SetColor(ColorId, c);
            _block.SetFloat(id, v);
            if (id2 != 0) _block.SetFloat(id2, v2);
            r.SetPropertyBlock(_block);
        }

        /// the arc of a swing; angles in radians
        public void Slash(Vector3 p, float yaw, float tilt, float radius, Color col, bool flip = false, float length = 0.26f)
        {
            var r = Take(_slash, _slashMat, null);
            var t = r.transform;
            t.localPosition = p;
            t.localRotation = Quaternion.AngleAxis(yaw * Mathf.Rad2Deg, Vector3.up) * Quaternion.AngleAxis(-tilt * Mathf.Rad2Deg, Vector3.forward);
            t.localScale = new Vector3(flip ? -radius : radius, radius, radius);
            Set(r, col, TimeId, 0.05f);
            Tween.Run(r, length, u => Set(r, col, TimeId, Mathf.Lerp(0.05f, 1f, u)), () => Return(r, _slashMat));
        }

        /// a circle on the ground. As a warning it fills up until the attack lands.
        public void Circle(Vector3 p, float radius, Color col, float length, bool warning = false)
        {
            var r = Take(_quad, _ringMat, null);
            var t = r.transform;
            t.localPosition = p + Vector3.up * 0.09f;
            t.localRotation = Quaternion.identity;
            t.localScale = Vector3.one * (warning ? radius * 2f : 0.4f);
            Set(r, col, FillId, warning ? 0f : 1f, AlphaId, 1f);
            Tween.Run(r, length, u =>
            {
                if (warning) { Set(r, col, FillId, u, AlphaId, 1f); return; }
                t.localScale = Vector3.one * Mathf.Lerp(0.4f, radius * 2f, Tween.OutCubic(u));
                Set(r, col, FillId, 1f, AlphaId, 1f - u);
            }, () => Return(r, _ringMat));
        }

        /// a column of light; it follows the parent if there is one
        public void Pillar(Vector3 p, Color col, float radius, float height, float length, Transform parent = null)
        {
            var r = Take(_pillar, _pillarMat, parent);
            var t = r.transform;
            t.localPosition = p;
            t.localRotation = Quaternion.identity;
            t.localScale = new Vector3(radius, height, radius);
            Set(r, col, AlphaId, 1f);
            Tween.Run(r, length, u =>
            {
                Set(r, col, AlphaId, 1f - u * u);
                float w = radius * Mathf.Lerp(1f, 1.4f, u);
                t.localScale = new Vector3(w, height, w);
            }, () => Return(r, _pillarMat));
        }

        /// jagged lightning
        public void Lightning(Vector3 a, Vector3 b, Color col)
        {
            const int n = 9;
            var eye = Game.Me.Cam.transform.position;
            var side = Vector3.Cross(b - a, eye - a).normalized;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var ix = new List<int>();
            for (int i = 0; i <= n; i++)
            {
                float u = (float)i / n, w = 0.09f * (1f - Mathf.Abs(u - 0.5f));
                var p = Vector3.Lerp(a, b, u) + new Vector3(Bell(), Bell(), Bell()) * (0.22f * Mathf.Sin(u * Mathf.PI));
                v.Add(p - side * w); v.Add(p + side * w);
                uv.Add(Vector2.zero); uv.Add(Vector2.zero);
            }
            for (int i = 0; i < n; i++) Strip(ix, i * 2);
            var mesh = Make("Lightning", v, uv, ix);
            var r = Renderer("Lightning", mesh, _lineMat, transform);
            _block.Clear();
            Tween.Run(r, 0.25f, u =>
            {
                _block.Clear();
                _block.SetColor(ColorId, U.Alpha(col, 1f - u));
                r.SetPropertyBlock(_block);
            }, () => { Destroy(r.gameObject); Destroy(mesh); });
        }
    }
}

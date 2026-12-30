using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hanamori
{
    /// Tiny mesh kit: builds coloured low-poly shapes into one mesh, so a whole prop is a single draw call.
    /// Colour alpha is used as glow (1 = normal, 0 = fully glowing).
    public sealed class Mk
    {
        public readonly List<Vector3> V = new List<Vector3>();
        public readonly List<Vector3> N = new List<Vector3>();
        public readonly List<Color32> C = new List<Color32>();
        public readonly List<int> I = new List<int>();
        public Xf Base = Xf.One;

        static readonly Color None = new Color(-1, 0, 0);

        int Add(in Xf m, Vector3 p, Vector3 n, Color c)
        {
            V.Add(Base.Point(m.Point(p)));
            N.Add(Base.Normal(m.Normal(n)));
            C.Add(new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), Mathf.Clamp01(c.a)));
            return V.Count - 1;
        }

        static Vector3 Unit(Vector3 v) { float l = v.magnitude; return l > 1e-12f ? v / l : Vector3.zero; }
        static Vector2 Unit(Vector2 v) { float l = v.magnitude; return l > 1e-12f ? v / l : Vector2.zero; }

        void Face(int a, int b, int c) { I.Add(a); I.Add(b); I.Add(c); }

        public void Quad(in Xf m, Vector3 a, Vector3 b, Vector3 d, Vector3 e, Color col) { Quad(m, a, b, d, e, col, col); }
        public void Quad(in Xf m, Vector3 a, Vector3 b, Vector3 d, Vector3 e, Color col, Color col2)
        {
            Vector3 n = Unit(Vector3.Cross(d - a, b - a));
            int i = Add(m, a, n, col);
            Add(m, b, n, col); Add(m, d, n, col2); Add(m, e, n, col2);
            Face(i, i + 1, i + 2); Face(i, i + 2, i + 3);
        }

        public void Tri(in Xf m, Vector3 a, Vector3 b, Vector3 d, Color col)
        {
            Vector3 n = Unit(Vector3.Cross(d - a, b - a));
            int i = Add(m, a, n, col);
            Add(m, b, n, col); Add(m, d, n, col);
            Face(i, i + 1, i + 2);
        }

        static readonly int[] Sides = { 0, 3, 2, 1, 5, 6, 7, 4, 4, 7, 3, 0, 1, 2, 6, 5, 4, 0, 1, 5 };

        public void Box(in Xf m, Vector3 s, Color col) { Box(m, s, col, col); }
        public void Box(in Xf m, Vector3 s, Color col, Color top, float k = 1f)
        {
            Vector3 h = s * 0.5f;
            var p = new[] {
                new Vector3(-h.x, -h.y, h.z), new Vector3(h.x, -h.y, h.z), new Vector3(h.x * k, h.y, h.z * k), new Vector3(-h.x * k, h.y, h.z * k),
                new Vector3(-h.x, -h.y, -h.z), new Vector3(h.x, -h.y, -h.z), new Vector3(h.x * k, h.y, -h.z * k), new Vector3(-h.x * k, h.y, -h.z * k) };
            for (int f = 0; f < 20; f += 4) Quad(m, p[Sides[f]], p[Sides[f + 1]], p[Sides[f + 2]], p[Sides[f + 3]], col);
            Quad(m, p[3], p[7], p[6], p[2], top);
        }

        /// profile points are (radius, height) from bottom to top, all in one colour
        public void Lathe(in Xf m, Vector2[] prof, int seg, Color col, float arc = U.Tau, float start = 0f)
        {
            var c = new Color[prof.Length];
            for (int i = 0; i < c.Length; i++) c[i] = col;
            LatheBlend(m, prof, seg, c, arc, start);
        }

        /// one colour per profile point, blending from one to the next
        public void LatheBlend(in Xf m, Vector2[] prof, int seg, Color[] cols, float arc = U.Tau, float start = 0f)
        {
            int first = V.Count, np = prof.Length;
            for (int i = 0; i < np; i++)
            {
                Vector2 d = Unit(prof[Math.Min(np - 1, i + 1)] - prof[Math.Max(0, i - 1)]);
                Ring(m, prof[i], d, seg, cols[i], arc, start);
            }
            for (int i = 0; i < np - 1; i++) Strip(first + i * (seg + 1), seg);
        }

        /// one hard band of colour per profile section
        public void LatheBands(in Xf m, Vector2[] prof, int seg, Color[] cols, float arc = U.Tau, float start = 0f)
        {
            for (int i = 0; i < prof.Length - 1; i++)
            {
                Vector2 p0 = prof[Math.Max(0, i - 1)], p1 = prof[i], p2 = prof[i + 1], p3 = prof[Math.Min(prof.Length - 1, i + 2)];
                Vector2 flat = Unit(p2 - p1);
                int first = V.Count;
                Ring(m, p1, Unit(Unit(p2 - p0) + flat * 1.5f), seg, cols[i], arc, start);
                Ring(m, p2, Unit(Unit(p3 - p1) + flat * 1.5f), seg, cols[i], arc, start);
                Strip(first, seg);
            }
        }

        void Ring(in Xf m, Vector2 p, Vector2 d, int seg, Color col, float arc, float start)
        {
            for (int s = 0; s <= seg; s++)
            {
                float a = start + arc * s / seg;
                var o = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                Add(m, o * p.x + Vector3.up * p.y, o * d.y + Vector3.up * -d.x, col);
            }
        }

        void Strip(int first, int seg)
        {
            for (int s = 0; s < seg; s++)
            {
                int a = first + s, b = a + seg + 1;
                Face(a, b, a + 1); Face(a + 1, b, b + 1);
            }
        }

        public void Cyl(in Xf m, float r0, float r1, float h, int seg, Color col) { Cyl(m, r0, r1, h, seg, col, col, true); }
        public void Cyl(in Xf m, float r0, float r1, float h, int seg, Color col, Color col2, bool cap = true)
        {
            LatheBlend(m, new[] { new Vector2(r0, 0), new Vector2(r1, h) }, seg, new[] { col, col2 });
            if (!cap) return;
            Lathe(m, new[] { new Vector2(r1, h), new Vector2(0, h) }, seg, col2);
            Lathe(m, new[] { new Vector2(0, 0), new Vector2(r0, 0) }, seg, col);
        }

        public void Ball(in Xf m, float r, int seg, int rings, Color col) { Ball(m, r, seg, rings, col, col); }
        public void Ball(in Xf m, float r, int seg, int rings, Color col, Color col2, float from = -1f)
        {
            var prof = new Vector2[rings + 1];
            var cols = new Color[rings + 1];
            for (int i = 0; i <= rings; i++)
            {
                float a = Mathf.Lerp(from * Mathf.PI / 2f, Mathf.PI / 2f, (float)i / rings);
                prof[i] = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
                cols[i] = U.Mix(col, col2, (float)i / rings);
            }
            LatheBlend(m, prof, seg, cols);
        }

        public void Gem(in Xf m, float r, float h, Color col, int seg = 6)
        {
            for (int s = 0; s < seg; s++)
            {
                float a = U.Tau * s / seg, b = U.Tau * (s + 1) / seg;
                var pa = new Vector3(Mathf.Sin(a) * r, 0, Mathf.Cos(a) * r);
                var pb = new Vector3(Mathf.Sin(b) * r, 0, Mathf.Cos(b) * r);
                Tri(m, pa, new Vector3(0, h, 0), pb, U.Light(col, 0.25f * (s % 2)));
                Tri(m, pb, new Vector3(0, -h, 0), pa, U.Dark(col, 0.12f * (s % 2)));
            }
        }

        /// points are (left x, right x, height); a flat diamond section pointing up
        public void Blade(in Xf m, Vector3[] pts, float thick, Color edge, Color core)
        {
            for (int side = 1; side >= -1; side -= 2)
                for (int i = 0; i < pts.Length - 1; i++)
                {
                    Vector3 a = pts[i], b = pts[i + 1];
                    float ma = (a.x + a.y) * 0.5f, mb = (b.x + b.y) * 0.5f;
                    float ta = thick * side * Mathf.Clamp01(Mathf.Abs(a.y - a.x) * 12f), tb = thick * side * Mathf.Clamp01(Mathf.Abs(b.y - b.x) * 12f);
                    Side(m, side, new Vector3(a.x, a.z, 0), new Vector3(b.x, b.z, 0), new Vector3(mb, b.z, tb), new Vector3(ma, a.z, ta), edge);
                    Side(m, side, new Vector3(ma, a.z, ta), new Vector3(mb, b.z, tb), new Vector3(b.y, b.z, 0), new Vector3(a.y, a.z, 0), core);
                }
        }

        void Side(in Xf m, int side, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col)
        {
            if (side > 0) Quad(m, a, b, c, d, col); else Quad(m, d, c, b, a, col);
        }

        /// the finished mesh, mirrored into Unity's space
        public Mesh Done(string name)
        {
            var v = new Vector3[V.Count];
            var n = new Vector3[V.Count];
            for (int i = 0; i < v.Length; i++)
            {
                v[i] = new Vector3(V[i].x, V[i].y, -V[i].z);
                n[i] = new Vector3(N[i].x, N[i].y, -N[i].z);
            }
            var me = new Mesh { name = name };
            if (v.Length > 65000) me.indexFormat = IndexFormat.UInt32;
            me.SetVertices(v);
            me.SetNormals(n);
            me.SetColors(C);
            me.SetTriangles(I, 0);
            me.RecalculateBounds();
            return me;
        }
    }
}

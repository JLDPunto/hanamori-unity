using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hanamori
{
    /// A transform in the space the valley was designed in: right-handed, +X east, +Z south.
    /// Shapes are built with this and mirrored once, when they become Unity meshes.
    public struct Xf
    {
        public Vector3 X, Y, Z, O;

        public Xf(Vector3 x, Vector3 y, Vector3 z, Vector3 o) { X = x; Y = y; Z = z; O = o; }

        public static readonly Xf One = new Xf(new Vector3(1, 0, 0), new Vector3(0, 1, 0), new Vector3(0, 0, 1), new Vector3(0, 0, 0));

        public Vector3 Dir(Vector3 v) { return X * v.x + Y * v.y + Z * v.z; }
        public Vector3 Point(Vector3 v) { return Dir(v) + O; }

        /// normals under uneven scale: inverse transpose
        public Vector3 Normal(Vector3 n)
        {
            Vector3 a = Vector3.Cross(Y, Z), b = Vector3.Cross(Z, X), c = Vector3.Cross(X, Y);
            float det = Vector3.Dot(X, a);
            float s = det < 0f ? -1f : 1f;
            Vector3 r = (a * n.x + b * n.y + c * n.z) * s;
            float l = r.magnitude;
            return l > 1e-12f ? r / l : n;
        }

        public static Xf operator *(Xf a, Xf b) { return new Xf(a.Dir(b.X), a.Dir(b.Y), a.Dir(b.Z), a.Point(b.O)); }

        /// turn order Y, X, Z, in radians
        public static Xf Euler(Vector3 r)
        {
            float cx = Mathf.Cos(r.x), sx = Mathf.Sin(r.x), cy = Mathf.Cos(r.y), sy = Mathf.Sin(r.y), cz = Mathf.Cos(r.z), sz = Mathf.Sin(r.z);
            var y = new Xf(new Vector3(cy, 0, -sy), new Vector3(0, 1, 0), new Vector3(sy, 0, cy), Vector3.zero);
            var x = new Xf(new Vector3(1, 0, 0), new Vector3(0, cx, sx), new Vector3(0, -sx, cx), Vector3.zero);
            var z = new Xf(new Vector3(cz, sz, 0), new Vector3(-sz, cz, 0), new Vector3(0, 0, 1), Vector3.zero);
            return y * x * z;
        }

        public static Xf At(Vector3 p) { var m = One; m.O = p; return m; }
        public static Xf At(float x, float y, float z) { return At(new Vector3(x, y, z)); }

        /// position, turn in degrees, size
        public static Xf T(Vector3 p, Vector3 deg) { return T(p, deg, Vector3.one); }
        public static Xf T(Vector3 p, Vector3 deg, Vector3 s)
        {
            var m = Euler(deg * ((float)Math.PI / 180f));
            m.X *= s.x; m.Y *= s.y; m.Z *= s.z;
            m.O = p;
            return m;
        }

        /// turned around the vertical axis and scaled (in world axes), as plants are placed
        public static Xf Yaw(float a, Vector3 s, Vector3 p)
        {
            float c = Mathf.Cos(a), n = Mathf.Sin(a);
            return new Xf(new Vector3(c * s.x, 0, -n * s.z), new Vector3(0, s.y, 0), new Vector3(n * s.x, 0, c * s.z), p);
        }

        /// the same transform for a mirrored Unity mesh
        public Matrix4x4 ToUnity()
        {
            var m = new Matrix4x4();
            m.m00 = X.x; m.m01 = Y.x; m.m02 = -Z.x; m.m03 = O.x;
            m.m10 = X.y; m.m11 = Y.y; m.m12 = -Z.y; m.m13 = O.y;
            m.m20 = -X.z; m.m21 = -Y.z; m.m22 = Z.z; m.m23 = -O.z;
            m.m33 = 1f;
            return m;
        }
    }

    public static class U
    {
        public const float Tau = 6.28318530718f;

        public static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        /// from the plan of the valley (east, south) to a place in Unity
        public static Vector3 Plan(float x, float y, float s) { return new Vector3(x, y, -s); }
        public static Vector2 ToPlan(Vector3 p) { return new Vector2(p.x, -p.z); }

        public static Color Hex(string h)
        {
            int v = Convert.ToInt32(h, 16);
            return new Color(((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f, 1f);
        }

        public static Color Light(Color c, float k) { return new Color(c.r + (1f - c.r) * k, c.g + (1f - c.g) * k, c.b + (1f - c.b) * k, c.a); }
        public static Color Dark(Color c, float k) { return new Color(c.r * (1f - k), c.g * (1f - k), c.b * (1f - k), c.a); }
        public static Color Mix(Color a, Color b, float t) { return new Color(a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t, a.a + (b.a - a.a) * t); }
        /// colours carry their glow in alpha: 1 is normal, 0 is fully glowing
        public static Color Glow(Color c, float amount = 1f) { c.a = 1f - amount; return c; }
        public static Color Alpha(Color c, float a) { c.a = a; return c; }

        public static Vector2 Turn(Vector2 v, float a)
        {
            float c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        public static Vector2 Polar(float a) { return new Vector2(Mathf.Cos(a), Mathf.Sin(a)); }

        /// how far to move towards a goal this frame, independent of the frame rate
        public static float Ease(float dt, float speed) { return 1f - Mathf.Exp(-dt * speed); }

        public static float Wrap(float a)
        {
            a = (a + Mathf.PI) % Tau;
            if (a < 0f) a += Tau;
            return a - Mathf.PI;
        }

        public static float LerpAngle(float a, float b, float t) { return a + Wrap(b - a) * t; }

        /// a smooth line through points, cut into pieces of about 2 metres
        public static List<Vector2> Curve(params Vector2[] p)
        {
            var res = new List<Vector2> { p[0] };
            for (int i = 0; i < p.Length - 1; i++)
            {
                Vector2 a = p[i], d = p[i + 1];
                Vector2 b = a + Tangent(p, i), c = d - Tangent(p, i + 1);
                var mid = new SortedDictionary<float, Vector2>();
                Split(mid, 0f, 1f, a, b, c, d, 0);
                res.AddRange(mid.Values);
                res.Add(d);
            }
            return res;
        }

        static Vector2 Tangent(Vector2[] p, int i) { return (p[Math.Min(p.Length - 1, i + 1)] - p[Math.Max(0, i - 1)]) / 6f; }

        static Vector2 Bezier(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float t)
        {
            float o = 1f - t, o2 = o * o, t2 = t * t;
            return a * (o2 * o) + b * (o2 * t * 3f) + c * (o * t2 * 3f) + d * (t2 * t);
        }

        static void Split(SortedDictionary<float, Vector2> r, float s, float e, Vector2 a, Vector2 b, Vector2 c, Vector2 d, int depth)
        {
            if ((Bezier(a, b, c, d, s) - Bezier(a, b, c, d, e)).magnitude <= 2f || depth >= 10) return;
            float m = (s + e) * 0.5f;
            r[m] = Bezier(a, b, c, d, m);
            Split(r, s, m, a, b, c, d, depth + 1);
            Split(r, m, e, a, b, c, d, depth + 1);
        }
    }
}

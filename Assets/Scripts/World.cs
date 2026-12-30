using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hanamori
{
    /// The valley: heights, ground colours and simple collision.
    /// Places are given as on a map: x to the east, s to the south. Unity's z axis points north, so z = -s.
    public sealed partial class World
    {
        public const float Half = 128f, Step = 2f, WaterY = -1.6f;
        public const int Size = 129;
        public static readonly Vector2 Village = new Vector2(0, 46), Lake = new Vector2(-62, -8), Grove = new Vector2(62, -14),
            Ruins = new Vector2(4, -86), Hill = new Vector2(84, 66), Bamboo = new Vector2(-74, 66);

        public struct Block { public float X, S, R, Top; }
        public struct Deck { public Vector2 At, Half; public float Angle, Y0, Y1; }
        public struct ChestSpot { public string Id; public Vector2 At; public float Y; }

        public readonly float[] Heights = new float[Size * Size];
        public readonly Color[] Splat = new Color[Size * Size];
        public readonly Dictionary<Vector2Int, List<Block>> Blocks = new Dictionary<Vector2Int, List<Block>>();
        public readonly List<Deck> Decks = new List<Deck>();
        public readonly List<ChestSpot> Chests = new List<ChestSpot>();
        public Rng Random = new Rng(20);
        readonly FastNoiseLite _noise = new FastNoiseLite(4);
        readonly List<List<Vector2>> _paths = new List<List<Vector2>>();

        public World()
        {
            _noise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2S);
            _noise.SetFrequency(0.011f);
            _noise.SetFractalType(FastNoiseLite.FractalType.FBm);
            _noise.SetFractalOctaves(4);
            _noise.SetFractalLacunarity(2f);
            _noise.SetFractalGain(0.5f);
            _paths.Add(U.Curve(P(0, 62), P(0, 40), P(-3, 18), P(4, -10), P(-2, -36), P(4, -60), P(4, -84)));
            _paths.Add(U.Curve(P(0, 14), P(24, 8), P(44, -6), P(62, -14)));
            _paths.Add(U.Curve(P(-2, 6), P(-20, 8), P(-34, 4), P(-40, 2)));
            _paths.Add(U.Curve(P(8, 46), P(34, 52), P(60, 60), P(82, 66)));
            _paths.Add(U.Curve(P(-8, 46), P(-34, 54), P(-56, 62), P(-72, 66)));
            MakeHeights();
        }

        static Vector2 P(float x, float s) { return new Vector2(x, s); }

        public float Noise(Vector2 p) { return _noise.GetNoise(p.x, p.y); }

        // -------------------------------------------------------------- height
        public float PathDistance(Vector2 p)
        {
            float d = 1e18f;
            foreach (var c in _paths)
                for (int i = 0; i < c.Count - 1; i++)
                {
                    Vector2 a = c[i], ab = c[i + 1] - a;
                    float l = Vector2.Dot(ab, ab);
                    float t = l < 1e-10f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / l);
                    d = Mathf.Min(d, (a + ab * t - p).sqrMagnitude);
                }
            return Mathf.Sqrt(d);
        }

        static float Bump(Vector2 p, Vector2 at, float wide) { return Mathf.Exp(-(p - at).sqrMagnitude / wide); }

        float Raw(Vector2 p)
        {
            float h = Noise(p) * 7f + 0.6f;
            h += 9f * Bump(p, Hill, 700f);
            h += 4f * Bump(p, P(40, -60), 500f);
            h += 5f * Bump(p, P(-40, -70), 600f);
            float lk = (p - Lake).magnitude + Noise(p * 2.5f) * 7f;
            h = Mathf.Lerp(h, -6f, 1f - U.Smooth(15f, 34f, lk));
            h = Mathf.Lerp(h, Mathf.Max(h, -0.4f), U.Smooth(30f, 36f, lk));
            h = Mathf.Lerp(1f, h, U.Smooth(17f, 30f, (p - Village).magnitude));
            h = Mathf.Lerp(2f, h, U.Smooth(11f, 24f, (p - Grove).magnitude));
            h = Mathf.Lerp(3.4f, h, U.Smooth(17f, 30f, (p - Ruins).magnitude));
            h = Mathf.Lerp(10f, h, U.Smooth(5f, 12f, (p - Hill).magnitude));
            // the ring of mountains
            float e = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y));
            float rr = p.magnitude * 0.35f + e * 0.65f + Noise(p * 1.7f + P(90, 0)) * 9f;
            h += Mathf.Pow(U.Smooth(94f, 130f, rr), 1.35f) * (40f + Noise(p * 3f) * 34f);
            return h;
        }

        void MakeHeights()
        {
            var pd = new float[Size * Size];
            for (int j = 0; j < Size; j++)
                for (int i = 0; i < Size; i++)
                {
                    var p = new Vector2(i * Step - Half, j * Step - Half);
                    pd[j * Size + i] = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)) < 104f ? PathDistance(p) : 99f;
                    Heights[j * Size + i] = Raw(p);
                }
            // soften the ground under paths
            for (int pass = 0; pass < 2; pass++)
            {
                var src = (float[])Heights.Clone();
                for (int j = 1; j < Size - 1; j++)
                    for (int i = 1; i < Size - 1; i++)
                    {
                        int k = j * Size + i;
                        if (pd[k] >= 7f) continue;
                        float m = (src[k - 1] + src[k + 1] + src[k - Size] + src[k + Size] + src[k]) / 5f;
                        Heights[k] = Mathf.Lerp(m, src[k], U.Smooth(2f, 7f, pd[k]));
                    }
            }
            for (int j = 0; j < Size; j++)
                for (int i = 0; i < Size; i++)
                {
                    int k = j * Size + i;
                    var p = new Vector2(i * Step - Half, j * Step - Half);
                    float slope = NormalAt(p.x, p.y).y;
                    float path = 1f - U.Smooth(1f, 3.4f, pd[k]);
                    path = Mathf.Max(path, 0.75f * (1f - U.Smooth(7f, 13f, (p - Village).magnitude)));
                    path = Mathf.Max(path, 0.62f * (1f - U.Smooth(8f, 14f, (p - Ruins).magnitude)));
                    path = Mathf.Max(path, 0.6f * (1f - U.Smooth(4f, 9f, (p - Grove).magnitude)));
                    float rock = 1f - U.Smooth(0.70f, 0.86f, slope);
                    float sand = 1f - U.Smooth(WaterY + 0.2f, WaterY + 1.1f, Heights[k]);
                    Splat[k] = new Color(path * (1f - rock), rock, sand, Mathf.Clamp01(0.5f + Noise(p * 0.6f + P(500, 0)) * 0.9f));
                }
        }

        float H(int i, int j) { return Heights[Mathf.Clamp(j, 0, Size - 1) * Size + Mathf.Clamp(i, 0, Size - 1)]; }

        /// terrain only; matches the triangles that are drawn
        public float Ground(float x, float s)
        {
            float u = Mathf.Clamp((x + Half) / Step, 0f, Size - 1.001f), w = Mathf.Clamp((s + Half) / Step, 0f, Size - 1.001f);
            int i = (int)u, j = (int)w;
            u -= i; w -= j;
            float a = Heights[j * Size + i], b = Heights[j * Size + i + 1], c = Heights[(j + 1) * Size + i], d = Heights[(j + 1) * Size + i + 1];
            return u + w <= 1f ? a + (b - a) * u + (c - a) * w : d + (c - d) * (1f - u) + (b - d) * (1f - w);
        }

        public float Ground(Vector3 p) { return Ground(p.x, -p.z); }

        /// terrain, or a deck or bridge that can be stepped onto from height y
        public float Floor(float x, float s, float y = 1e9f)
        {
            float g = Ground(x, s);
            foreach (var dk in Decks)
            {
                Vector2 l = U.Turn(P(x, s) - dk.At, -dk.Angle);
                if (Mathf.Abs(l.x) > dk.Half.x || Mathf.Abs(l.y) > dk.Half.y) continue;
                float top = Mathf.Lerp(dk.Y0, dk.Y1, (l.y / dk.Half.y + 1f) * 0.5f);
                if (top > g && top < y + 0.55f) g = top;
            }
            return g;
        }

        public float Floor(Vector3 p) { return Floor(p.x, -p.z, p.y); }

        /// in map directions: x east, y up, z south
        public Vector3 NormalAt(float x, float s)
        {
            return new Vector3(Ground(x - 1f, s) - Ground(x + 1f, s), 2f, Ground(x, s - 1f) - Ground(x, s + 1f)).normalized;
        }

        public Color SplatAt(float x, float s)
        {
            int i = Mathf.Clamp(Round((x + Half) / Step), 0, Size - 1), j = Mathf.Clamp(Round((s + Half) / Step), 0, Size - 1);
            return Splat[j * Size + i];
        }

        static int Round(float v) { return (int)Math.Floor(v + 0.5f); }

        // -------------------------------------------------------------- collision
        public void AddBlock(float x, float s, float r, float top = 99f)
        {
            var c = new Block { X = x, S = s, R = r, Top = top };
            for (int cx = Cell(x - r - 1f); cx <= Cell(x + r + 1f); cx++)
                for (int cs = Cell(s - r - 1f); cs <= Cell(s + r + 1f); cs++)
                {
                    var k = new Vector2Int(cx, cs);
                    if (!Blocks.TryGetValue(k, out var l)) Blocks[k] = l = new List<Block>();
                    l.Add(c);
                }
        }

        static int Cell(float v) { return (int)Math.Floor(v / 8f); }

        /// a wall made of overlapping circles
        public void AddWall(Vector2 center, Vector2 half, float angle)
        {
            float r = Mathf.Min(Mathf.Min(half.x, half.y), 0.9f);
            int nx = Math.Max(1, (int)Math.Ceiling((half.x - r) * 2f / r)), ns = Math.Max(1, (int)Math.Ceiling((half.y - r) * 2f / r));
            for (int i = 0; i <= nx; i++)
                for (int j = 0; j <= ns; j++)
                {
                    if (i > 0 && i < nx && j > 0 && j < ns) continue;
                    Vector2 p = center + U.Turn(P(Mathf.Lerp(-half.x + r, half.x - r, (float)i / nx), Mathf.Lerp(-half.y + r, half.y - r, (float)j / ns)), angle);
                    AddBlock(p.x, p.y, r);
                }
        }

        /// moves over the ground, pushing out of props, steep slopes, deep water and the edge of the map
        public Vector3 Slide(Vector3 from, Vector3 to, float radius)
        {
            float x = to.x, s = -to.z, fx = from.x, fs = -from.z;
            for (int it = 0; it < 2; it++)
            {
                if (!Blocks.TryGetValue(new Vector2Int(Cell(x), Cell(s)), out var near)) continue;
                foreach (var c in near)
                {
                    if (to.y > c.Top) continue;
                    float dx = x - c.X, ds = s - c.S, rr = c.R + radius, d2 = dx * dx + ds * ds;
                    if (d2 >= rr * rr || d2 <= 0.00001f) continue;
                    float d = Mathf.Sqrt(d2);
                    x = c.X + dx / d * rr;
                    s = c.S + ds / d * rr;
                }
            }
            float g = Floor(x, s, to.y), gf = Floor(fx, fs, from.y);
            float run = P(x - fx, s - fs).magnitude;
            if (g > gf && run > 0.0001f && (g - gf) / run > 1.25f && to.y < g + 0.3f)
            {
                // too steep: try to slide along the slope
                Vector3 n = NormalAt(x, s);
                Vector2 away = P(n.x, n.z).normalized, mv = P(x - fx, s - fs);
                mv -= away * Mathf.Min(0f, Vector2.Dot(mv, away));
                float qx = fx + mv.x, qs = fs + mv.y;
                if (Floor(qx, qs, from.y) - gf < Mathf.Max(0.02f, mv.magnitude * 1.3f)) return new Vector3(qx, to.y, -qs);
                return new Vector3(fx, to.y, -fs);
            }
            if (g < WaterY - 1.1f && g < gf) return new Vector3(fx, to.y, -fs);
            return new Vector3(x, to.y, -s);
        }
    }
}

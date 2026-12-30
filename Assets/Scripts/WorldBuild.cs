using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hanamori
{
    /// The valley: everything you can see.
    public sealed partial class World
    {
        static Color C(string h) { return U.Hex(h); }
        static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }
        static readonly Vector3 Up = new Vector3(0, 1, 0);

        public Transform Root;
        public Light Sun;
        public readonly List<Scatter> Plants = new List<Scatter>();
        public Color32[] MapPixels;
        public const int MapSize = 256;

        public void Build(Transform root)
        {
            Root = root;
            MakeLight();
            MakeTerrain();
            MakeWater();
            MakeVillage();
            MakeRuins();
            MakeCamps();
            MakePlants();
            MakeMap();
        }

        /// draws the plants that are close enough; call once a frame
        public void Draw(Vector3 eye, bool high)
        {
            foreach (var p in Plants) p.Draw(eye, high);
        }

        // -------------------------------------------------------------- light and sky
        void MakeLight()
        {
            var d = Mats.SunDirection;
            Sun = new GameObject("Sun").AddComponent<Light>();
            Sun.transform.SetParent(Root, false);
            Sun.type = LightType.Directional;
            Sun.transform.rotation = Quaternion.LookRotation(-d, Vector3.up);
            Sun.color = Color.white;
            Sun.intensity = 1f;
            Sun.shadows = LightShadows.Hard;
            Sun.shadowStrength = 0.85f;
            Sun.shadowBias = 0.6f;
            Sun.shadowNormalBias = 0.6f;
            RenderSettings.skybox = Mats.Sky();
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.black;
            RenderSettings.fog = false;
            RenderSettings.sun = Sun;
        }

        GameObject Show(Mesh mesh, Material mat, string name, bool shadow, bool receive = true)
        {
            var g = new GameObject(name);
            g.transform.SetParent(Root, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.receiveShadows = receive;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return g;
        }

        // -------------------------------------------------------------- terrain and water
        void MakeTerrain()
        {
            // the ground colours are also a picture, so that the grass can match them
            var px = new Color[Size * Size];
            for (int j = 0; j < Size; j++) Array.Copy(Splat, j * Size, px, (Size - 1 - j) * Size, Size);
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false, true) { name = "Splat", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            tex.SetPixels(px);
            tex.Apply(false, true);
            Shader.SetGlobalTexture("_SplatTex", tex);

            var m = Mats.Make("Ground");
            const int n = 32;
            for (int cj = 0; cj < 4; cj++)
                for (int ci = 0; ci < 4; ci++)
                {
                    var vs = new Vector3[(n + 1) * (n + 1)];
                    var ns = new Vector3[vs.Length];
                    var cs = new Color32[vs.Length];
                    var ix = new int[n * n * 6];
                    int k = 0;
                    for (int j = 0; j <= n; j++)
                        for (int i = 0; i <= n; i++, k++)
                        {
                            int gi = ci * n + i, gj = cj * n + j;
                            vs[k] = V(gi * Step - Half, Heights[gj * Size + gi], -(gj * Step - Half));
                            ns[k] = V(H(gi - 1, gj) - H(gi + 1, gj), 2f * Step, -(H(gi, gj - 1) - H(gi, gj + 1))).normalized;
                            cs[k] = Splat[gj * Size + gi];
                        }
                    k = 0;
                    for (int j = 0; j < n; j++)
                        for (int i = 0; i < n; i++)
                        {
                            int a = j * (n + 1) + i;
                            ix[k++] = a; ix[k++] = a + 1; ix[k++] = a + n + 1;
                            ix[k++] = a + 1; ix[k++] = a + n + 2; ix[k++] = a + n + 1;
                        }
                    var me = new Mesh { name = "Ground" };
                    me.vertices = vs; me.normals = ns; me.colors32 = cs; me.triangles = ix;
                    me.RecalculateBounds();
                    Show(me, m, "Ground " + ci + " " + cj, false);
                }
        }

        void MakeWater()
        {
            const int n = 48;
            const float s = 92f;
            var vs = new Vector3[(n + 1) * (n + 1)];
            var cs = new Color[vs.Length];
            var ix = new int[n * n * 6];
            int k = 0;
            for (int j = 0; j <= n; j++)
                for (int i = 0; i <= n; i++, k++)
                {
                    float x = Lake.x - s / 2 + s * i / n, z = Lake.y - s / 2 + s * j / n;
                    vs[k] = V(x, WaterY, -z);
                    cs[k] = new Color(Mathf.Clamp01((WaterY - Ground(x, z)) / 4f), 0, 0, 1);
                }
            k = 0;
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    int a = j * (n + 1) + i;
                    ix[k++] = a; ix[k++] = a + 1; ix[k++] = a + n + 1;
                    ix[k++] = a + 1; ix[k++] = a + n + 2; ix[k++] = a + n + 1;
                }
            var me = new Mesh { name = "Water" };
            me.vertices = vs; me.colors = cs; me.triangles = ix;
            me.RecalculateNormals();
            me.RecalculateBounds();
            var m = Mats.Make("Water");
            m.SetTexture("_SkyTex", Mats.Tex("sky"));
            Show(me, m, "Water", false, false);
        }

        // -------------------------------------------------------------- buildings
        /// places a finished shape; p uses map directions (x east, z south), yaw turns it as on the plan
        public GameObject Put(Mk k, Vector3 p, float yaw = 0f, bool shadow = true, float scale = 1f, string name = "Prop")
        {
            var g = Show(k.Done(name), Mats.Prop, name, shadow);
            g.transform.localPosition = V(p.x, p.y, -p.z);
            g.transform.localRotation = Quaternion.Euler(0, -yaw * Mathf.Rad2Deg, 0);
            g.transform.localScale = Vector3.one * scale;
            return g;
        }

        public Vector3 At(Vector2 p, float dy = 0f) { return V(p.x, Ground(p.x, p.y) + dy, p.y); }

        static Vector3 RoofPoint(float u, float v, int side, float y, float w, float d, float h)
        {
            float cx = Mathf.Lerp(w * 0.5f, w * 0.36f, v);
            float lift = Mathf.Pow(Mathf.Abs(u), 3f) * 0.28f * (1f - v);
            return V(u * cx, y + h * Mathf.Pow(v, 1.45f) + lift, side * Mathf.Lerp(d * 0.5f, 0f, v));
        }

        /// curved roof with raised corners
        static void Roof(Mk k, float y, float w, float d, float h, Color col, Color trim)
        {
            const int seg = 8;
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < seg; i++)
                    for (int j = 0; j < 5; j++)
                    {
                        float u0 = i * 2f / seg - 1f, u1 = (i + 1) * 2f / seg - 1f, v0 = j / 5f, v1 = (j + 1) / 5f;
                        Color c = j == 0 ? trim : i % 2 == 0 ? col : U.Dark(col, 0.07f);
                        float a = side > 0 ? u0 : u1, b = side > 0 ? u1 : u0;
                        k.Quad(Xf.One, RoofPoint(a, v0, side, y, w, d, h), RoofPoint(a, v1, side, y, w, d, h), RoofPoint(b, v1, side, y, w, d, h), RoofPoint(b, v0, side, y, w, d, h), c);
                    }
            k.Box(Xf.At(0, y + h + 0.05f, 0), V(w * 0.76f, 0.2f, 0.28f), trim);
            for (int s = -1; s <= 1; s += 2)
            {
                k.Tri(Xf.One, V(s * w * 0.40f, y + 0.12f, d * 0.36f), V(s * w * 0.36f, y + h, 0), V(s * w * 0.40f, y + 0.12f, -d * 0.36f), C("f3ead8"));
                k.Box(Xf.T(V(s * w * 0.40f, y + h + 0.22f, 0), V(0, 0, -s * 24)), V(0.22f, 0.4f, 0.2f), trim);
            }
        }

        void House(Vector2 p, float yaw, float w, float d, string roof, string wall = "f6ecd9")
        {
            var k = new Mk();
            Color wood = C("7c5240"), rc = C(roof);
            float g = 1e9f;
            foreach (var c in new[] { P(-w, -d), P(w, -d), P(-w, d), P(w, d) })
            {
                Vector2 q = p + U.Turn(c * 0.5f, -yaw);
                g = Mathf.Min(g, Ground(q.x, q.y));
            }
            k.Box(Xf.At(0, 0.1f, 0), V(w + 0.7f, 0.7f, d + 0.7f), C("a9a6ad"), C("c3bfc2"));
            k.Box(Xf.At(0, 1.75f, 0), V(w, 2.7f, d), C(wall));
            for (float x = -0.5f; x < 1f; x += 1f)
                for (float z = -0.5f; z < 1f; z += 1f)
                    k.Box(Xf.At(x * w, 1.75f, z * d), V(0.24f, 2.74f, 0.24f), wood);
            for (float z = -0.5f; z < 1f; z += 1f)
            {
                k.Box(Xf.At(0, 2.95f, z * d), V(w, 0.2f, 0.16f), wood);
                k.Box(Xf.At(0, 0.62f, z * d), V(w, 0.2f, 0.16f), wood);
            }
            for (float x = -0.5f; x < 1f; x += 1f)
            {
                k.Box(Xf.At(x * w, 2.95f, 0), V(0.16f, 0.2f, d), wood);
                k.Box(Xf.At(x * w, 1.5f, 0), V(0.12f, 0.14f, d), wood);
            }
            // sliding doors at the front
            float f = d * 0.5f;
            k.Box(Xf.At(0, 1.5f, f + 0.03f), V(1.9f, 2.1f, 0.08f), wood);
            for (int s = -1; s <= 1; s += 2)
            {
                k.Box(Xf.At(s * 0.46f, 1.52f, f + 0.08f), V(0.82f, 1.9f, 0.03f), U.Glow(C("fff3cf"), 0.35f));
                for (int b = 0; b < 3; b++) k.Box(Xf.At(s * 0.46f, 1f + b * 0.5f, f + 0.1f), V(0.82f, 0.045f, 0.02f), wood);
                k.Box(Xf.At(s * 0.46f, 1.52f, f + 0.1f), V(0.045f, 1.9f, 0.02f), wood);
                if (w <= 4.6f) continue;
                k.Box(Xf.At(s * w * 0.35f, 1.9f, f + 0.03f), V(0.95f, 0.85f, 0.08f), wood);
                k.Box(Xf.At(s * w * 0.35f, 1.9f, f + 0.06f), V(0.8f, 0.7f, 0.05f), U.Glow(C("ffeebc"), 0.35f));
                k.Box(Xf.At(s * w * 0.35f, 1.9f, f + 0.09f), V(0.8f, 0.05f, 0.03f), wood);
                k.Box(Xf.At(s * w * 0.35f, 1.9f, f + 0.09f), V(0.05f, 0.7f, 0.03f), wood);
            }
            Roof(k, 3f, w + 2f, d + 2.2f, 1.9f, rc, U.Dark(rc, 0.35f));
            Put(k, V(p.x, g, p.y), yaw, true, 1f, "House");
            AddWall(p, P(w * 0.5f + 0.35f, d * 0.5f + 0.35f), -yaw);
        }

        void Torii(Vector2 p, float yaw, float s)
        {
            var k = new Mk();
            Color red = C("e2493b"), dk = C("3a2f3c");
            for (int x = -1; x <= 1; x += 2)
            {
                k.Cyl(Xf.T(V(x * 2.2f, -0.4f, 0), V(0, 0, x * 2f)), 0.24f, 0.2f, 4.7f, 12, red);
                k.Cyl(Xf.At(x * 2.2f, -0.4f, 0), 0.32f, 0.3f, 0.8f, 12, dk);
            }
            k.Box(Xf.At(0, 3.45f, 0), V(5.2f, 0.28f, 0.22f), red);
            k.Box(Xf.At(0, 3.85f, 0), V(0.45f, 0.6f, 0.14f), dk);
            for (int i = 0; i < 10; i++)
            {
                float u0 = i / 5f - 1f, u1 = (i + 1) / 5f - 1f;
                float y0 = 4.3f + Mathf.Pow(Mathf.Abs(u0), 2.5f) * 0.45f, y1 = 4.3f + Mathf.Pow(Mathf.Abs(u1), 2.5f) * 0.45f;
                Vector3 a = V((u0 + u1) * 1.65f, (y0 + y1) * 0.5f, 0);
                float r = Mathf.Atan2(y1 - y0, (u1 - u0) * 3.3f) * Mathf.Rad2Deg;
                k.Box(Xf.T(a, V(0, 0, r)), V(0.70f, 0.26f, 0.34f), red);
                k.Box(Xf.T(a + V(0, 0.2f, 0), V(0, 0, r)), V(0.74f, 0.18f, 0.5f), dk);
            }
            Put(k, At(p), yaw, true, s, "Torii");
            for (int x = -1; x <= 1; x += 2)
            {
                Vector2 q = p + U.Turn(P(x * 2.2f * s, 0), -yaw);
                AddBlock(q.x, q.y, 0.35f * s);
            }
        }

        static Mk Lantern()
        {
            var k = new Mk();
            Color st = C("b9b6bd");
            k.Cyl(Xf.One, 0.34f, 0.28f, 0.2f, 6, U.Dark(st, 0.1f));
            k.Cyl(Xf.At(0, 0.2f, 0), 0.13f, 0.11f, 0.75f, 8, st);
            k.Cyl(Xf.At(0, 0.95f, 0), 0.16f, 0.28f, 0.14f, 6, st);
            k.Cyl(Xf.At(0, 1.09f, 0), 0.19f, 0.19f, 0.3f, 6, U.Glow(C("ffd98a"), 0.8f));
            for (int i = 0; i < 6; i++) k.Box(Xf.T(V(0, 1.24f, 0), V(0, i * 60 + 30, 0)) * Xf.At(0, 0, 0.19f), V(0.06f, 0.32f, 0.05f), st);
            k.Lathe(Xf.At(0, 1.38f, 0), new[] { P(0.42f, 0.06f), P(0.38f, 0), P(0.28f, 0.12f), P(0.1f, 0.26f), P(0.05f, 0.4f), P(0, 0.46f) }, 6, U.Light(st, 0.08f));
            return k;
        }

        void MakeVillage()
        {
            const float q = Mathf.PI / 2f;
            House(P(-13, 38), q - 0.25f, 6f, 4.6f, "5f86a8");
            House(P(13, 37), -q + 0.3f, 6.4f, 4.8f, "c0614f");
            House(P(-14.5f, 53), q + 0.2f, 5.4f, 4.4f, "6b8f6a");
            House(P(15, 54), -q - 0.15f, 5.6f, 4.4f, "5f86a8");
            House(P(0, 65), Mathf.PI, 7.4f, 5.4f, "4f7f8c", "fbe9e2"); // the shrine
            Torii(P(0, 58), 0f, 1f);
            Torii(P(-1.5f, 27), 0.05f, 1.25f);
            Torii(P(4, -66), 0f, 1.3f);
            var lm = Lantern().Done("Lantern");
            foreach (var p in new[] { P(-3.4f, 54), P(3.4f, 54), P(-3.6f, 47), P(3.6f, 47), P(-5.2f, 30), P(3, 30), P(0.6f, -58), P(7.6f, -58), P(-3.6f, 61), P(3.6f, 61) })
            {
                var g = Show(lm, Mats.Prop, "Lantern", true);
                Vector3 a = At(p);
                g.transform.localPosition = V(a.x, a.y, -a.z);
                AddBlock(p.x, p.y, 0.35f);
            }
            // the merchant's stall
            var k = new Mk();
            Color wood = C("9a6a49");
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    k.Cyl(Xf.At(x * 1.4f, 0, z * 0.7f), 0.06f, 0.06f, 2.5f + (z < 0 ? 0.3f : 0f), 6, wood);
            k.Box(Xf.At(0, 0.5f, 0.45f), V(3f, 1f, 0.7f), wood, C("c79a6b"));
            for (int i = 0; i < 8; i++)
            {
                Color c = i % 2 == 1 ? C("f7f1e6") : C("ef7f94");
                k.Box(Xf.T(V(-1.4f + i * 0.4f, 2.62f, 0.1f), V(11, 0, 0)), V(0.4f, 0.05f, 2.1f), c);
                k.Box(Xf.At(-1.4f + i * 0.4f, 2.3f, 1.14f), V(0.4f, 0.26f, 0.03f), c);
            }
            var fruit = new[] { C("ff6b5e"), C("ffc24d"), C("7bcf6d") };
            for (int i = 0; i < 5; i++) k.Ball(Xf.At(-1.1f + i * 0.24f, 1.09f, 0.5f), 0.1f, 8, 5, fruit[i % 3]);
            k.Cyl(Xf.At(0.5f, 1f, 0.5f), 0.08f, 0.05f, 0.22f, 8, C("ff5f7f"));
            k.Cyl(Xf.At(0.75f, 1f, 0.5f), 0.08f, 0.05f, 0.22f, 8, C("5fa8ff"));
            k.Cyl(Xf.At(1f, 1f, 0.5f), 0.08f, 0.05f, 0.22f, 8, C("7be08a"));
            Put(k, At(P(8.2f, 47)), -q + 0.3f, true, 1f, "Stall");
            AddWall(P(8.2f, 47), P(1.7f, 0.9f), q - 0.3f);
            // the well
            k = new Mk();
            k.Lathe(Xf.One, new[] { P(0.95f, -0.2f), P(0.95f, 0.75f), P(0.72f, 0.75f), P(0.72f, 0.2f) }, 12, C("b4b1ba"));
            k.Cyl(Xf.At(0, 0.3f, 0), 0.72f, 0.72f, 0.05f, 12, C("4aa5d8"));
            for (int x = -1; x <= 1; x += 2) k.Box(Xf.At(x * 0.85f, 1.3f, 0), V(0.12f, 2f, 0.12f), wood);
            k.Box(Xf.T(V(0, 2.4f, 0.32f), V(32, 0, 0)), V(2.4f, 0.07f, 0.9f), C("5f86a8"));
            k.Box(Xf.T(V(0, 2.4f, -0.32f), V(-32, 0, 0)), V(2.4f, 0.07f, 0.9f), C("5f86a8"));
            Put(k, At(P(-5.5f, 43)), 0f, true, 1f, "Well");
            AddBlock(-5.5f, 43, 1f);
            // the pier on the lake
            k = new Mk();
            for (int i = 0; i < 14; i++) k.Box(Xf.At(0, 0, i * 0.85f), V(2.4f, 0.12f, 0.78f), i % 2 == 1 ? C("b58a62") : C("a97d57"));
            for (int i = 0; i < 4; i++)
                for (int x = -1; x <= 1; x += 2)
                    k.Cyl(Xf.At(x * 1.15f, -4f, i * 3.7f), 0.12f, 0.12f, 4.5f, 7, C("86604a"));
            Put(k, V(-37, WaterY + 1f, 3), -q, true, 1f, "Pier");
            Decks.Add(new Deck { At = P(-37 - 5.6f, 3), Half = P(6f, 1.25f), Y0 = WaterY + 1.06f, Y1 = WaterY + 1.06f });
        }

        void MakeRuins()
        {
            Color st = C("b7b4c6");
            var k = new Mk();
            k.Cyl(Xf.At(0, -0.6f, 0), 15.2f, 14.8f, 0.72f, 40, U.Dark(st, 0.08f), st);
            foreach (var r in new[] { P(14.4f, 13.6f), P(9.4f, 9f), P(4.2f, 3.8f) })
                k.Lathe(Xf.At(0, 0.125f, 0), new[] { P(r.x, 0), P(r.y, 0.001f) }, 40, C("8f86b8"));
            k.Lathe(Xf.At(0, 0.13f, 0), new[] { P(3f, 0), P(2.75f, 0.001f) }, 40, U.Glow(C("b48cff"), 0.7f));
            Put(k, V(Ruins.x, 3.4f, Ruins.y), 0f, false, 1f, "Arena");
            Decks.Add(new Deck { At = Ruins, Half = P(10.6f, 10.6f), Y0 = 3.52f, Y1 = 3.52f });
            Decks.Add(new Deck { At = Ruins, Half = P(14.4f, 5.5f), Y0 = 3.52f, Y1 = 3.52f });
            Decks.Add(new Deck { At = Ruins, Half = P(5.5f, 14.4f), Y0 = 3.52f, Y1 = 3.52f });
            var tall = new[] { 5.4f, 3f, 5f, 1.8f, 5.6f, 4.4f, 2.4f, 5.2f, 3.4f, 5f };
            for (int i = 0; i < 10; i++)
            {
                float a = U.Tau * i / 10f + 0.31f, h = tall[i];
                Vector2 p = Ruins + U.Polar(a) * 13.2f;
                if (Mathf.Abs(p.x - Ruins.x) < 3.2f && p.y > Ruins.y) continue;
                k = new Mk();
                k.Box(Xf.At(0, 0.2f, 0), V(1.5f, 0.5f, 1.5f), U.Dark(st, 0.1f), st);
                k.Lathe(Xf.At(0, 0.45f, 0), new[] { P(0.55f, 0), P(0.5f, 0.2f), P(0.46f, h - 0.6f), P(0.46f, h - 0.3f), P(0, h - 0.2f + Random.F() * 0.3f) }, 10, st);
                if (h > 4.9f)
                {
                    k.Box(Xf.At(0, h + 0.25f, 0), V(1.4f, 0.45f, 1.4f), U.Light(st, 0.05f));
                    k.Gem(Xf.At(0, h + 1f, 0), 0.22f, 0.45f, U.Glow(C("c79bff"), 0.75f), 5);
                }
                Put(k, V(p.x, 3.4f, p.y), a, true, 1f, "Column");
                AddBlock(p.x, p.y, 0.8f);
            }
            // the cracked mirror
            k = new Mk();
            k.Box(Xf.At(0, 0.35f, 0), V(4.4f, 0.9f, 1.4f), U.Dark(st, 0.12f), st);
            var flat = Xf.T(V(0, 3f, 0), V(90, 0, 0));
            k.Lathe(flat, new[] { P(2.35f, -0.2f), P(2.5f, 0), P(2.35f, 0.2f), P(2f, 0.2f), P(1.95f, 0), P(2f, -0.2f), P(2.35f, -0.2f) }, 28, C("d8a94c"));
            k.LatheBands(flat, new[] { P(2f, 0), P(1.2f, 0.02f), P(0, 0.03f) }, 28, new[] { U.Glow(C("6f4bd6"), 0.9f), U.Glow(C("a07bff"), 0.9f), Color.white });
            Color crack = U.Glow(C("f2eaff"));
            for (int i = 0; i < 6; i++)
                k.Blade(Xf.T(V(0.2f, 3.1f, 0.05f), V(0, 0, i * 63 + 10)), new[] { V(-0.04f, 0.04f, 0), V(-0.03f, 0.02f, 0.8f), V(0.05f, 0.05f, 1.5f + (i % 3) * 0.2f) }, 0.02f, crack, crack);
            Put(k, V(Ruins.x, 3.5f, Ruins.y - 12.2f), 0f, true, 1f, "Mirror");
            AddWall(Ruins + P(0, -12.2f), P(2.3f, 0.8f), 0f);
        }

        void Tent(Vector2 p, float yaw, string colour)
        {
            var k = new Mk();
            Color col = C(colour);
            for (int s = -1; s <= 1; s += 2)
                k.Quad(Xf.One, V(s * 1.5f, 0, 1.7f), V(0, 2.3f, 1.5f), V(0, 2.3f, -1.5f), V(s * 1.5f, 0, -1.7f), s > 0 ? col : U.Dark(col, 0.1f));
            k.Tri(Xf.One, V(-1.5f, 0, -1.65f), V(0, 2.28f, -1.48f), V(1.5f, 0, -1.65f), U.Dark(col, 0.2f));
            k.Cyl(Xf.At(0, 0, 1.6f), 0.05f, 0.05f, 2.6f, 6, C("7c5240"));
            Put(k, At(p), yaw, true, 1f, "Tent");
            AddBlock(p.x, p.y, 1.4f);
        }

        void MakeCamps()
        {
            Tent(Grove + P(6, -5), -0.7f, "7f5fa8");
            Tent(Grove + P(-6, -6), 0.6f, "a8506a");
            Tent(Grove + P(8, 4), -1.9f, "5a6fae");
            var k = new Mk();
            for (int i = 0; i < 7; i++)
            {
                float a = U.Tau * i / 7f;
                k.Ball(Xf.At(Mathf.Cos(a) * 0.6f, 0.06f, Mathf.Sin(a) * 0.6f), 0.17f, 6, 4, C("9b98a5"));
            }
            for (int i = 0; i < 3; i++) k.Cyl(Xf.T(V(0, 0.12f, 0), V(80, i * 60, 0)) * Xf.At(0, -0.45f, 0), 0.07f, 0.07f, 0.9f, 6, C("6b4535"));
            k.Gem(Xf.At(0, 0.35f, 0), 0.22f, 0.5f, U.Glow(C("ff9d3c")), 5);
            k.Gem(Xf.At(0.08f, 0.3f, 0.05f), 0.13f, 0.35f, U.Glow(C("ffe27a")), 5);
            Put(k, At(Grove), 0f, true, 1f, "Campfire");
            AddBlock(Grove.x, Grove.y, 0.7f);
            House(Hill + P(0, 3), Mathf.PI, 3.6f, 3.2f, "c0614f"); // the lookout
            Chest(Hill + P(-3, -1), "hill");
            Chest(Grove + P(-7, 4), "grove");
            Chest(P(-48, 3), "pier");
            Chest(Bamboo + P(2, 0), "bamboo");
            Chest(Ruins + P(6, -9), "ruins");
            Chest(P(36, -62), "ridge");
            Chest(P(-40, -70), "west");
        }

        void Chest(Vector2 p, string id) { Chests.Add(new ChestSpot { Id = id, At = p, Y = Floor(p.x, p.y) }); }

        // -------------------------------------------------------------- plants
        bool FreeSpot(Vector2 p, float r, float gap)
        {
            if ((p - Village).magnitude < 21f || (p - Ruins).magnitude < 18f || (p - Hill).magnitude < 6.5f || (p - Grove).magnitude < 11f) return false;
            if (Ground(p.x, p.y) < WaterY + 0.7f || NormalAt(p.x, p.y).y < 0.80f) return false;
            foreach (var c in Chests)
                if ((c.At - p).magnitude < 3f) return false;
            return PathDistance(p) > gap + r;
        }

        static void Limb(Mk k, Vector3 a, Vector3 b, float r0, float r1, Color col)
        {
            Vector3 y = (b - a).normalized;
            Vector3 x = Vector3.Cross(y, Mathf.Abs(y.z) < 0.9f ? V(0, 0, -1) : V(1, 0, 0)).normalized;
            k.Cyl(new Xf(x, y, Vector3.Cross(x, y), a), r0, r1, (a - b).magnitude, 7, col, col, false);
        }

        static void TreeMesh(int kind, ulong seed, out Mesh trunk, out Mesh leaves)
        {
            var r = new Rng(seed);
            var k = new Mk();
            Color bark = kind == 0 ? C("6d4a46") : C("7b5a43");
            float h = r.Range(2.6f, 3.4f);
            float bx = r.Range(-0.5f, 0.5f), bz = r.Range(-0.5f, 0.5f);
            Vector3 bend = V(bx, 0, bz);
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = bend * Mathf.Pow(i / 4f, 2f) + Up * (h * i / 4f), b = bend * Mathf.Pow((i + 1) / 4f, 2f) + Up * (h * (i + 1) / 4f);
                Limb(k, a, b, Mathf.Lerp(0.34f, 0.17f, i / 4f) * (i == 0 ? 1.35f : 1f), Mathf.Lerp(0.34f, 0.17f, (i + 1) / 4f), bark);
            }
            Vector3 top = bend + Up * h;
            var blobs = new List<Vector4>();
            for (int i = 0; i < 6; i++)
            {
                float a = U.Tau * i / 6f + r.Range(-0.3f, 0.3f);
                Vector3 away = V(Mathf.Cos(a), 0, Mathf.Sin(a)) * r.Range(1.3f, 2.1f);
                Vector3 c = top + away + Up * r.Range(-0.2f, 1.1f);
                Limb(k, top - Up * r.Range(0.1f, 1f), c, 0.11f, 0.05f, bark);
                blobs.Add(new Vector4(c.x, c.y, c.z, r.Range(1.05f, 1.45f)));
            }
            Vector3 t1 = top + Up * 1.7f, t2 = top + Up * 0.6f;
            blobs.Add(new Vector4(t1.x, t1.y, t1.z, 1.55f));
            blobs.Add(new Vector4(t2.x, t2.y, t2.z, 1.5f));
            var vs = new List<Vector3>(); var ns = new List<Vector3>(); var us = new List<Vector2>(); var u2 = new List<Vector2>(); var cs = new List<Color>(); var ix = new List<int>();
            Vector3 mid = top + Up * 0.7f;
            foreach (var b in blobs)
                for (int q = 0; q < 15; q++)
                {
                    float d0 = r.N(), d1 = r.N() * 0.8f + 0.15f, d2 = r.N();
                    Vector3 d = V(d0, d1, d2).normalized;
                    Vector3 c = V(b.x, b.y, b.z) + d * (b.w * 0.72f);
                    Vector3 w = c - mid;
                    Vector3 nn = Vector3.Lerp(V(w.x, w.y * 1.2f, w.z).normalized, d, 0.45f).normalized;
                    float s = r.Range(0.7f, 0.98f), turn = r.F();
                    int first = vs.Count;
                    for (int e = 0; e < 4; e++)
                    {
                        float ex = e == 0 || e == 3 ? -1f : 1f, ey = e < 2 ? -1f : 1f;
                        vs.Add(V(c.x, c.y, -c.z));
                        ns.Add(V(nn.x, nn.y, -nn.z));
                        us.Add(P(ex * 0.5f + 0.5f, ey * 0.5f + 0.5f));
                        u2.Add(P(ex * s, ey * s));
                        cs.Add(new Color(Mathf.Clamp01((c.y - h + 0.6f) / 3.6f), turn, 0, 1));
                    }
                    ix.Add(first); ix.Add(first + 1); ix.Add(first + 2); ix.Add(first); ix.Add(first + 2); ix.Add(first + 3);
                }
            leaves = new Mesh { name = "Leaves" };
            leaves.SetVertices(vs); leaves.SetNormals(ns); leaves.SetUVs(0, us); leaves.SetUVs(1, u2); leaves.SetColors(cs); leaves.SetTriangles(ix, 0);
            leaves.bounds = new Bounds(V(0, 4, 0), V(9, 8, 9));
            trunk = k.Done("Trunk");
        }

        void AddScatter(Mesh mesh, Material mat, List<Matrix4x4> at, bool shadow, float range, bool grass)
        {
            if (at.Count > 0) Plants.Add(new Scatter(mesh, mat, at, shadow, range, grass));
        }

        static void Sort(Dictionary<Vector2Int, List<Matrix4x4>> d, Vector2 p, Matrix4x4 m)
        {
            var c = new Vector2Int((int)Math.Floor(p.x / 64f), (int)Math.Floor(p.y / 64f));
            if (!d.TryGetValue(c, out var l)) d[c] = l = new List<Matrix4x4>();
            l.Add(m);
        }

        void MakePlants()
        {
            var sakura = Mats.Leaves("blossom", "ffe3ec", "ffb3cc", "d584b4");
            var green = Mats.Leaves("leaf", "c9ec7a", "7cc65a", "3f8f58");
            var spots = new[] { new List<Vector2>(), new List<Vector2>() };
            var taken = new List<Vector2>();
            void Try(int kind, Vector2 p, float gap)
            {
                if (!FreeSpot(p, 1f, 2.4f)) return;
                foreach (var q in taken)
                    if ((q - p).magnitude < gap) return;
                taken.Add(p);
                spots[kind].Add(p);
            }
            for (int i = 0; i < 90; i++) { float a = Random.F() * U.Tau; Try(0, Grove + U.Polar(a) * Random.Range(12.5f, 34f), 5.2f); }
            for (int i = 0; i < 60; i++) { float a = Random.F() * U.Tau; Try(0, Village + U.Polar(a) * Random.Range(21.5f, 32f), 6.5f); }
            for (int i = 0; i < 330; i++)
            {
                int kind = Random.F() < 0.8f ? 1 : 0;
                float x = Random.Range(-104, 104), s = Random.Range(-104, 104);
                Try(kind, P(x, s), 7f);
            }
            spots[0].AddRange(new[] { P(-6.5f, 34), P(7.5f, 32.5f), P(-7.5f, 60), P(7.5f, 60), P(-20, 45), P(20, 46) });
            for (int kind = 0; kind < 2; kind++)
                for (int v = 0; v < 3; v++)
                {
                    TreeMesh(kind, (ulong)(40 + kind * 10 + v), out var trunk, out var leaves);
                    var near = new Dictionary<Vector2Int, List<Matrix4x4>>();
                    for (int i = v; i < spots[kind].Count; i += 3)
                    {
                        Vector2 p = spots[kind][i];
                        float s = Random.Range(0.95f, 1.35f), a = Random.F() * U.Tau, sy = s * Random.Range(0.95f, 1.15f);
                        Sort(near, p, Xf.Yaw(a, V(s, sy, s), At(p, -0.1f)).ToUnity());
                        AddBlock(p.x, p.y, 0.38f * s);
                    }
                    foreach (var l in near.Values)
                    {
                        AddScatter(trunk, Mats.Prop, l, true, 0f, false);
                        AddScatter(leaves, kind == 0 ? sakura : green, l, true, 0f, false);
                    }
                }
            // bamboo
            var k = new Mk();
            for (int i = 0; i < 6; i++)
            {
                k.Cyl(Xf.At(0, i * 1.1f, 0), 0.075f, 0.07f, 1.08f, 7, C("8fc25a"), C("a9d56c"), false);
                k.Cyl(Xf.At(0, i * 1.1f + 1.06f, 0), 0.085f, 0.085f, 0.05f, 7, C("6fa048"), C("6fa048"), false);
            }
            for (int i = 0; i < 11; i++)
                k.Blade(Xf.T(V(0, 3.6f + i * 0.27f, 0), V(0, i * 137.5f, 0)) * Xf.T(Vector3.zero, V(100, 0, 0)), new[] { V(-0.02f, 0.02f, 0), V(-0.16f, 0.16f, 0.5f), V(0, 0, 1.3f) }, 0.02f, C("7fc05a"), C("a6dc74"));
            var bx = new Dictionary<Vector2Int, List<Matrix4x4>>();
            for (int i = 0; i < 260; i++)
            {
                float nx = Random.N(), ns = Random.N();
                Vector2 p = Bamboo + P(nx, ns) * 11f;
                if (PathDistance(p) < 1.9f || (p - Bamboo).magnitude < 3f || NormalAt(p.x, p.y).y < 0.75f) continue;
                float ex = Random.N() * 0.05f, ey = Random.F() * U.Tau, ez = Random.N() * 0.05f, s = Random.Range(0.85f, 1.25f);
                var m = Xf.Euler(V(ex, ey, ez));
                m.X *= s; m.Y *= s; m.Z *= s; m.O = At(p);
                Sort(bx, p, m.ToUnity());
                AddBlock(p.x, p.y, 0.12f);
            }
            var cane = k.Done("Bamboo");
            foreach (var l in bx.Values) AddScatter(cane, Mats.Prop, l, true, 0f, false);
            // rocks
            for (int v = 0; v < 2; v++)
            {
                k = new Mk();
                var rr = new Rng((ulong)(v + 3));
                var lumps = new List<Vector4>();
                for (int i = 0; i < 3; i++)
                {
                    float cx = rr.N() * 0.5f, cy = 0.15f + rr.F() * 0.2f, cz = rr.N() * 0.5f, big = rr.Range(0.45f, 0.8f);
                    lumps.Add(new Vector4(cx, cy, cz, big));
                    float tx = rr.F() * 40f, ty = rr.F() * 360f;
                    k.Ball(Xf.T(V(cx, cy, cz), V(tx, ty, 0), V(1.1f, 0.75f, 0.9f)), big, 6, 4, C("8d90a3"), C("c4c5cf"));
                }
                var xs = new Dictionary<Vector2Int, List<Matrix4x4>>();
                for (int i = 0; i < 130; i++)
                {
                    float x = Random.Range(-108, 108), z = Random.Range(-108, 108);
                    Vector2 p = P(x, z);
                    if ((p - Village).magnitude < 20f || (p - Ruins).magnitude < 16f || (p - Grove).magnitude < 9f || PathDistance(p) < 3.4f || Ground(x, z) < WaterY - 1f) continue;
                    float s = Random.Range(0.5f, 1.7f), a = Random.F() * U.Tau;
                    var m = Xf.Yaw(a, V(s, s, s), At(p, -0.08f));
                    Sort(xs, p, m.ToUnity());
                    if (s <= 0.6f) continue;
                    foreach (var l in lumps)
                    {
                        Vector3 q = m.Point(V(l.x, l.y, l.z));
                        AddBlock(q.x, q.z, l.w * s * 0.94f);
                    }
                }
                var rock = k.Done("Rock");
                foreach (var l in xs.Values) AddScatter(rock, Mats.Prop, l, true, 0f, false);
            }
            MakeGrass();
        }

        static Mesh Tuft()
        {
            var r = new Rng(9);
            var vs = new List<Vector3>(); var us = new List<Vector2>(); var ns = new List<Vector3>(); var ix = new List<int>();
            for (int b = 0; b < 5; b++)
            {
                float a = U.Tau * b / 5f + r.F();
                Vector3 o = V(Mathf.Cos(a), 0, Mathf.Sin(a)) * r.Range(0.04f, 0.24f);
                Vector3 side = V(-Mathf.Sin(a + 0.6f), 0, Mathf.Cos(a + 0.6f)) * 0.032f;
                Vector3 lean = V(Mathf.Cos(a), 0, Mathf.Sin(a)) * r.Range(0.05f, 0.2f);
                float h = r.Range(0.26f, 0.46f);
                Vector3 mid = o + lean * 0.35f + Up * (h * 0.6f);
                int n = vs.Count;
                foreach (var p in new[] { o - side, o + side, mid - side * 0.8f, mid + side * 0.8f, o + lean + Up * h }) { vs.Add(V(p.x, p.y, -p.z)); ns.Add(Up); }
                us.Add(P(0, 0)); us.Add(P(0, 0)); us.Add(P(0, 0.6f)); us.Add(P(0, 0.6f)); us.Add(P(0, 1));
                foreach (int q in new[] { 0, 1, 2, 1, 3, 2, 2, 3, 4 }) ix.Add(n + q);
            }
            var me = new Mesh { name = "Grass" };
            me.SetVertices(vs); me.SetNormals(ns); me.SetUVs(0, us); me.SetTriangles(ix, 0);
            me.RecalculateBounds();
            return me;
        }

        static Mesh Flower()
        {
            var k = new Mk();
            k.Cyl(Xf.One, 0.008f, 0.006f, 0.26f, 4, C("5fa24a"), C("5fa24a"), false);
            Color w = U.Glow(Color.white, 0.2f);
            for (int i = 0; i < 5; i++)
            {
                var m = Xf.T(V(0, 0.26f, 0), V(0, i * 72, 0)) * Xf.T(Vector3.zero, V(68, 0, 0));
                k.Tri(m, V(-0.045f, 0.05f, 0), Vector3.zero, V(0.045f, 0.05f, 0), w);
                k.Tri(m, V(-0.045f, 0.05f, 0), V(0.045f, 0.05f, 0), V(0, 0.1f, 0), w);
            }
            k.Ball(Xf.At(0, 0.27f, 0), 0.022f, 6, 3, C("ffd257"));
            return k.Done("Flower");
        }

        void MakeGrass()
        {
            var gm = Mats.Make("Grass");
            Mesh tuft = Tuft(), flower = Flower();
            var fm = new Material[4];
            var tints = new[] { "ffffff", "ffd0e2", "cfe0ff", "fff0a8" };
            for (int i = 0; i < 4; i++) { fm[i] = Mats.Make("Prop"); fm[i].SetColor("_Tint", C(tints[i])); }
            const float cs = 16f;
            for (int cj = -7; cj < 7; cj++)
                for (int ci = -7; ci < 7; ci++)
                {
                    var xs = new List<Matrix4x4>();
                    var fl = new List<Matrix4x4>();
                    for (int i = 0; i < 620; i++)
                    {
                        float x = (ci + Random.F()) * cs, z = (cj + Random.F()) * cs;
                        Color s = SplatAt(x, z);
                        if (s.r > 0.30f || s.g > 0.35f || s.b > 0.3f) continue;
                        if (s.a + Random.F() * 0.5f < 0.5f && Random.F() < 0.55f) continue;
                        bool blocked = false;
                        foreach (var dk in Decks) blocked |= Mathf.Abs(x - dk.At.x) < dk.Half.x + 0.4f && Mathf.Abs(z - dk.At.y) < dk.Half.y + 0.4f;
                        if (blocked) continue;
                        float sc = Random.Range(0.7f, 1.25f), a = Random.F() * U.Tau, sy = sc * Random.Range(0.8f, 1.2f);
                        xs.Add(Xf.Yaw(a, V(sc, sy, sc), At(P(x, z), -0.02f)).ToUnity());
                        if (s.a > 0.52f && Random.F() < 0.02f)
                            for (int q = 0; q < 3; q++)
                            {
                                float fx = x + Random.N() * 0.5f, fz = z + Random.N() * 0.5f, fa = Random.F() * U.Tau, fs = Random.Range(0.9f, 1.5f);
                                fl.Add(Xf.Yaw(fa, V(fs, fs, fs), At(P(fx, fz))).ToUnity());
                            }
                    }
                    AddScatter(tuft, gm, xs, false, 38f, true);
                    AddScatter(flower, fm[Math.Abs(ci * 3 + cj) % 4], fl, false, 38f, true);
                }
        }

        // -------------------------------------------------------------- map picture
        void MakeMap()
        {
            const int n = MapSize;
            var px = new Color[n * n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    float x = i - Half + 0.5f, z = j - Half + 0.5f, h = Ground(x, z);
                    Color sp = SplatAt(x, z);
                    Color c = U.Mix(C("8fd06a"), C("5fae5c"), 1f - sp.a);
                    c = U.Mix(c, C("eadfae"), U.Smooth(0.35f, 0.6f, sp.b));
                    c = U.Mix(c, C("ead3a3"), U.Smooth(0.3f, 0.6f, sp.r));
                    c = U.Mix(c, C("a3a6b8"), U.Smooth(0.35f, 0.6f, sp.g));
                    float sh = Mathf.Clamp((Ground(x - 1.5f, z - 1.5f) - h) * -0.14f, -0.22f, 0.2f);
                    c = sh > 0 ? U.Light(c, sh) : U.Dark(c, -sh);
                    if (h < WaterY) c = U.Mix(C("5bb8e8"), C("3a86d0"), Mathf.Clamp01((WaterY - h) / 4f));
                    px[j * n + i] = c;
                }
            var houses = new[] { V(-13, 38, 3), V(13, 37, 3), V(-14.5f, 53, 3), V(15, 54, 3), V(0, 65, 4), V(Hill.x, Hill.y + 3, 2) };
            for (int y = 0; y < 2; y++)
                foreach (var q in houses)
                {
                    int half = (int)q.z, x0 = (int)(q.x + Half) - half + y, y0 = (int)(q.y + Half) - half + y, side = half * 2 - y * 2;
                    for (int b = y0; b < y0 + side; b++)
                        for (int a = x0; a < x0 + side; a++) px[b * n + a] = y == 0 ? C("6b5560") : C("d9705e");
                }
            for (int t = 0; t < 200; t++)
                foreach (float r in new[] { 14f, 13f, 9f })
                {
                    float a = U.Tau * t / 200f;
                    px[(int)(Ruins.y + Mathf.Sin(a) * r + Half) * n + (int)(Ruins.x + Mathf.Cos(a) * r + Half)] = C("8f86b8");
                }
            MapPixels = new Color32[n * n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++) MapPixels[(n - 1 - j) * n + i] = px[j * n + i];
        }
    }

    /// Many copies of one plant in one part of the valley, drawn together.
    public sealed class Scatter
    {
        const int Batch = 500;
        readonly Mesh _mesh;
        readonly Material _mat;
        readonly Matrix4x4[][] _at;
        readonly Bounds[] _bounds;
        readonly bool _shadow, _grass;
        readonly float _range;
        public readonly int Count;

        public Scatter(Mesh mesh, Material mat, List<Matrix4x4> at, bool shadow, float range, bool grass)
        {
            _mesh = mesh; _mat = mat; _shadow = shadow; _range = range; _grass = grass;
            Count = at.Count;
            int n = (at.Count + Batch - 1) / Batch;
            _at = new Matrix4x4[n][];
            _bounds = new Bounds[n];
            float size = mesh.bounds.size.magnitude * 1.5f;
            for (int b = 0; b < n; b++)
            {
                _at[b] = at.GetRange(b * Batch, Math.Min(Batch, at.Count - b * Batch)).ToArray();
                Vector3 lo = Vector3.one * 1e9f, hi = Vector3.one * -1e9f;
                foreach (var m in _at[b])
                {
                    var p = new Vector3(m.m03, m.m13, m.m23);
                    lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p);
                }
                var bo = new Bounds();
                bo.SetMinMax(lo - Vector3.one * size, hi + Vector3.one * size);
                _bounds[b] = bo;
            }
        }

        public void Draw(Vector3 eye, bool high)
        {
            float range = high ? _range : _range * 0.7f;
            for (int b = 0; b < _at.Length; b++)
            {
                if (_range > 0f && _bounds[b].SqrDistance(eye) > range * range) continue;
                var rp = new RenderParams(_mat)
                {
                    worldBounds = _bounds[b],
                    shadowCastingMode = _shadow ? ShadowCastingMode.On : ShadowCastingMode.Off,
                    receiveShadows = true,
                    lightProbeUsage = LightProbeUsage.Off
                };
                int n = _grass && !high ? (_at[b].Length + 1) / 2 : _at[b].Length;
                Graphics.RenderMeshInstanced(rp, _mesh, 0, _at[b], n);
            }
        }
    }
}

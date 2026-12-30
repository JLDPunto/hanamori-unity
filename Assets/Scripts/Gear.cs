using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hanamori
{
    /// Builds the 3D models for weapons and armour and fits armour to any VRoid body.
    public static class Gear
    {
        static readonly Dictionary<string, Mesh> Weapons = new Dictionary<string, Mesh>();
        static Material _metal, _cape;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() { Weapons.Clear(); _metal = null; _cape = null; }

        public static Material Metal
        {
            get
            {
                if (_metal == null) { _metal = Mats.Make("Prop"); _metal.SetFloat("_Sheen", 0.55f); }
                return _metal;
            }
        }
        static Material CapeMat { get { if (_cape == null) _cape = Mats.Make("Cape"); return _cape; } }

        static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }
        static Vector2 P(float r, float y) { return new Vector2(r, y); }
        static Color C(string h) { return U.Hex(h); }
        static Xf T(float x, float y, float z) { return Xf.At(x, y, z); }
        static Xf T(float x, float y, float z, float ax, float ay, float az) { return Xf.T(V(x, y, z), V(ax, ay, az)); }

        // -------------------------------------------------------------- weapons
        /// every weapon points up with its grip at the origin
        public static Mesh Weapon(string model)
        {
            if (Weapons.TryGetValue(model, out var me) && me != null) return me;
            var k = new Mk();
            Color gold = C("e9b949"), dark = C("2c2a3f");
            switch (model)
            {
                case "blade": // traveller's straight sword
                    k.Cyl(T(0, -0.09f, 0), 0.014f, 0.014f, 0.18f, 8, C("7b4a34"));
                    k.Ball(T(0, -0.105f, 0), 0.024f, 8, 5, C("b8bccb"));
                    k.Box(T(0, 0.1f, 0), V(0.19f, 0.028f, 0.04f), C("b8bccb"));
                    k.Gem(T(0, 0.1f, 0.02f), 0.018f, 0.02f, C("6fd3ff"), 4);
                    k.Blade(T(0, 0.11f, 0), new[] { V(-0.03f, 0.03f, 0), V(-0.028f, 0.028f, 0.55f), V(-0.022f, 0.022f, 0.68f), V(0, 0, 0.78f) }, 0.008f, C("eef4ff"), C("b9c9e6"));
                    break;
                case "katana": // moonlit katana
                    for (int i = 0; i < 7; i++) k.Cyl(T(0, -0.13f + i * 0.035f, 0), 0.014f, 0.014f, 0.033f, 8, C(i % 2 == 1 ? "3b2d6b" : "e8e4f4"));
                    k.Cyl(T(0, 0.115f, 0), 0.045f, 0.045f, 0.012f, 12, gold);
                    var p = new Vector3[9];
                    for (int i = 0; i < 9; i++)
                    {
                        float y = i / 8f, bend = y * y * 0.075f, tip = 0.017f * Mathf.Pow(y, 6f);
                        p[i] = V(-0.017f + bend, 0.017f - tip + bend - tip, y * 0.86f);
                    }
                    k.Blade(T(0, 0.127f, 0), p, 0.006f, C("cfe0ff"), C("8fa6ff"));
                    break;
                case "greatsword": // dragon greatsword
                    k.Cyl(T(0, -0.2f, 0), 0.018f, 0.018f, 0.34f, 8, dark);
                    k.Gem(T(0, -0.23f, 0), 0.032f, 0.045f, C("ff6a4d"), 6);
                    k.Box(T(0, 0.15f, 0), V(0.2f, 0.05f, 0.06f), gold);
                    k.Box(T(-0.15f, 0.185f, 0, 0, 0, -30), V(0.14f, 0.04f, 0.045f), gold);
                    k.Box(T(0.15f, 0.185f, 0, 0, 0, 30), V(0.14f, 0.04f, 0.045f), gold);
                    k.Gem(T(0, 0.16f, 0.03f), 0.03f, 0.035f, U.Glow(C("ff7a4d"), 0.8f), 6);
                    k.Blade(T(0, 0.17f, 0), new[] { V(-0.055f, 0.055f, 0), V(-0.075f, 0.075f, 0.12f), V(-0.06f, 0.06f, 0.2f), V(-0.07f, 0.07f, 0.8f), V(-0.085f, 0.085f, 0.92f), V(0, 0, 1.15f) }, 0.018f, C("5a5672"), C("3c3854"));
                    k.Blade(T(0, 0.2f, 0), new[] { V(-0.016f, 0.016f, 0), V(-0.018f, 0.018f, 0.75f), V(0, 0, 0.9f) }, 0.021f, U.Glow(C("ff8a5c"), 0.9f), U.Glow(C("ff5a3c"), 0.9f));
                    break;
                case "frost": // frost wand
                    k.Cyl(T(0, -0.12f, 0), 0.013f, 0.012f, 0.48f, 7, C("dfe9fb"), C("a9c6f5"));
                    for (int i = 0; i < 5; i++) k.Gem(T(0, 0.42f, 0, 0, i * 72, 38) * T(0, 0.075f, 0), 0.018f, 0.085f, U.Glow(C("8fe4ff"), 0.6f), 4);
                    k.Gem(T(0, 0.46f, 0), 0.035f, 0.12f, U.Glow(C("c9f6ff"), 0.7f), 6);
                    break;
                case "ember": // ember staff
                    k.Cyl(T(0, -0.55f, 0), 0.014f, 0.019f, 1.25f, 8, C("4a2c33"), C("7a3a36"));
                    for (int i = 0; i < 3; i++)
                    {
                        float a = i * 120f;
                        k.Box(T(0, 0.78f, 0, 0, a, 0) * T(0.075f, 0, 0, 0, 0, -18), V(0.022f, 0.2f, 0.022f), gold, gold, 0.4f);
                        k.Box(T(0, 0.69f, 0, 0, a, 0) * T(0.035f, 0, 0, 0, 0, -62), V(0.02f, 0.09f, 0.02f), gold);
                    }
                    k.Ball(T(0, 0.8f, 0), 0.055f, 10, 7, U.Glow(C("ff5b36"), 0.95f), U.Glow(C("ffd36b"), 0.95f));
                    k.Lathe(T(0, 0.1f, 0), new[] { P(0.018f, 0), P(0.024f, 0.03f), P(0.018f, 0.06f) }, 8, gold);
                    break;
                case "storm": // star staff
                    k.Cyl(T(0, -0.55f, 0), 0.014f, 0.017f, 1.2f, 8, C("37406b"), C("6b78c9"));
                    k.Lathe(T(0, 0.8f, 0, 90, 0, 0), new[] { P(0.115f, -0.01f), P(0.13f, 0), P(0.115f, 0.01f), P(0.1f, 0), P(0.115f, -0.01f) }, 18, gold, U.Tau * 0.8f, 0.63f + Mathf.PI);
                    for (int i = 0; i < 5; i++) k.Blade(T(0, 0.8f, 0, 0, 0, i * 72f), new[] { V(-0.025f, 0.025f, 0.02f), V(0, 0, 0.085f) }, 0.014f, U.Glow(C("fff2a8"), 0.9f), U.Glow(C("ffe26b"), 0.9f));
                    k.Ball(T(0, 0.8f, 0), 0.03f, 8, 6, U.Glow(C("fffbe0"), 1f));
                    break;
                default: // willow wand
                    k.Cyl(T(0, -0.1f, 0), 0.013f, 0.009f, 0.42f, 7, C("8a5a3c"), C("a8744e"));
                    k.Lathe(T(0, -0.03f, 0), new[] { P(0.018f, 0), P(0.021f, 0.02f), P(0.018f, 0.04f) }, 8, gold);
                    k.Lathe(T(0, 0.29f, 0), new[] { P(0.008f, 0), P(0.03f, 0.03f), P(0.034f, 0.05f) }, 8, gold);
                    k.Gem(T(0, 0.37f, 0), 0.03f, 0.05f, U.Glow(C("ff9ecf"), 0.7f), 6);
                    break;
            }
            return Weapons[model] = k.Done("Weapon " + model);
        }

        // -------------------------------------------------------------- body measuring
        public sealed class Fit
        {
            public float Arm, ArmR, ArmY, ArmZ, Leg, LegR, LegR2, LegZ, Shoulder, ShoulderR, HeadTop, HeadR, HeadFront;
            public Vector3 ChestLo, ChestHi;
        }

        sealed class Part { public readonly List<Vector3> P = new List<Vector3>(); public Vector3 Lo = Vector3.one * 1e9f, Hi = Vector3.one * -1e9f; }

        /// works out how thick the limbs, chest and head are, so armour fits every character
        public static Fit Measure(Vroid vr)
        {
            var parts = new Dictionary<string, Part>();
            foreach (var n in new[] { "LeftLowerArm", "LeftLowerLeg", "LeftUpperArm", "Chest", "UpperChest", "Head" }) parts[n] = new Part();
            var head = vr.Bone("Head");
            foreach (var skin in vr.Skins)
            {
                var me = skin.sharedMesh;
                var vs = me.vertices;
                var ws = me.boneWeights;
                var binds = me.bindposes;
                var bones = skin.bones;
                var names = new string[bones.Length];
                var move = new Vector3[bones.Length];
                for (int i = 0; i < bones.Length; i++)
                {
                    if (bones[i] == null) continue;
                    // hair and ears count as part of the head
                    if (bones[i].IsChildOf(head)) { names[i] = "Head"; move[i] = vr.RestPos(bones[i].name) - vr.RestPos("Head"); }
                    else names[i] = bones[i].name;
                }
                for (int i = 0; i < vs.Length && i < ws.Length; i += 2)
                {
                    var w = ws[i];
                    if (w.weight0 < 0.4f || w.boneIndex0 >= names.Length || names[w.boneIndex0] == null || !parts.TryGetValue(names[w.boneIndex0], out var part)) continue;
                    var q = binds[w.boneIndex0].MultiplyPoint3x4(vs[i]);
                    var p = V(q.x, q.y, -q.z) + move[w.boneIndex0];
                    part.Lo = Vector3.Min(part.Lo, p);
                    part.Hi = Vector3.Max(part.Hi, p);
                    part.P.Add(p);
                }
            }
            var f = new Fit();
            f.Arm = Mathf.Abs(vr.RestPos("LeftHand").x - vr.RestPos("LeftLowerArm").x);
            f.Leg = Mathf.Abs(vr.RestPos("LeftFoot").y - vr.RestPos("LeftLowerLeg").y);
            f.Shoulder = Mathf.Abs(vr.RestPos("LeftLowerArm").x - vr.RestPos("LeftUpperArm").x);
            var a = Slice(parts["LeftLowerArm"], true, 0.45f, 0.95f, f.Arm);
            var l1 = Slice(parts["LeftLowerLeg"], false, 0.12f, 0.5f, f.Leg);
            var l2 = Slice(parts["LeftLowerLeg"], false, 0.65f, 0.95f, f.Leg);
            f.ArmR = Mathf.Min(a.x, f.Arm * 0.3f); f.ArmY = a.y; f.ArmZ = a.z;
            f.LegR = Mathf.Min(l1.x, f.Leg * 0.2f); f.LegR2 = Mathf.Min(l2.x, f.Leg * 0.17f); f.LegZ = (l1.z + l2.z) * 0.5f;
            f.ShoulderR = Mathf.Min(Slice(parts["LeftUpperArm"], true, 0.05f, 0.6f, f.Shoulder).x, f.Shoulder * 0.36f);
            Part c = parts["Chest"], u = parts["UpperChest"];
            var up = vr.RestPos("Chest") - vr.RestPos("UpperChest");
            f.ChestLo = Vector3.Min(u.Lo, c.Lo + up);
            f.ChestHi = Vector3.Max(u.Hi, c.Hi + up);
            if (f.ChestHi.x < f.ChestLo.x) { f.ChestLo = V(-0.14f, -0.12f, -0.1f); f.ChestHi = V(0.14f, 0.16f, 0.1f); }
            // head: radius of the skull with hair at brow height
            var brow = new List<float>();
            foreach (var p in parts["Head"].P) if (Mathf.Abs(p.x) < 0.09f) f.HeadTop = Mathf.Max(f.HeadTop, p.y);
            foreach (var p in parts["Head"].P)
                if (p.y > f.HeadTop * 0.62f && p.y < f.HeadTop * 0.78f)
                {
                    brow.Add(P(p.x, p.z).magnitude);
                    f.HeadFront = Mathf.Min(f.HeadFront, p.z);
                }
            brow.Sort();
            f.HeadR = brow.Count > 4 ? brow[(int)(brow.Count * 0.9f)] : 0.11f;
            if (f.HeadTop <= 0f) f.HeadTop = 0.24f;
            return f;
        }

        /// radius of a piece of a limb, and its centre in the two directions across it
        static Vector3 Slice(Part part, bool arm, float from, float to, float length)
        {
            var ps = new List<Vector2>();
            var mid = Vector2.zero;
            foreach (var p in part.P)
            {
                float u = Mathf.Abs(arm ? p.x : p.y) / length;
                if (u <= from || u >= to) continue;
                ps.Add(P(arm ? p.y : p.x, p.z));
                mid += ps[ps.Count - 1];
            }
            if (ps.Count < 5) return V(0.05f, 0, 0);
            mid /= ps.Count;
            var rs = new List<float>();
            foreach (var p in ps) rs.Add((p - mid).magnitude);
            rs.Sort();
            return V(rs[(int)(rs.Count * 0.9f)], mid.x, mid.y);
        }

        // -------------------------------------------------------------- armour
        struct Palette { public Color A, B, Trim, Gem, Cloth; public bool Cape; public int Style; }

        static Palette Colors(string model)
        {
            switch (model)
            {
                case "traveler": return new Palette { A = C("a86b43"), B = C("7a4a30"), Trim = C("e8d3a6"), Gem = C("7ed0a4"), Cape = false, Style = 0, Cloth = C("5c8f6b") };
                case "knight": return new Palette { A = C("dfe6f5"), B = C("9fb0d0"), Trim = C("e9b949"), Gem = C("58b7ff"), Cape = true, Style = 1, Cloth = C("3f6fd1") };
                case "mystic": return new Palette { A = C("4b3a86"), B = C("33275f"), Trim = C("f2c86b"), Gem = C("ff8fd0"), Cape = true, Style = 2, Cloth = C("5b46a8") };
                default: return new Palette { A = C("4a3242"), B = C("2e2030"), Trim = C("ff9d4d"), Gem = C("ff5a3c"), Cape = true, Style = 3, Cloth = C("b3263a") };
            }
        }

        /// slot: head, body, hands, feet. An empty model takes the piece off.
        public static void Dress(Vroid vr, string slot, string model)
        {
            vr.TakeOff(slot);
            if (model == "") return;
            if (vr.Fit == null) vr.Fit = Measure(vr);
            var f = vr.Fit;
            var p = Colors(model);
            switch (slot)
            {
                case "hands":
                    for (int s = -1; s <= 1; s += 2) Put(vr, (s < 0 ? "Left" : "Right") + "LowerArm", slot, Bracer(f, p, s), Metal);
                    break;
                case "feet":
                    var g = Greave(f, p);
                    Put(vr, "LeftLowerLeg", slot, g, Metal);
                    Put(vr, "RightLowerLeg", slot, g, Metal);
                    break;
                case "body":
                    for (int s = -1; s <= 1; s += 2) Put(vr, (s < 0 ? "Left" : "Right") + "UpperArm", slot, Pauldron(f, p, s), Metal);
                    Put(vr, "UpperChest", slot, Chest(f, p), Metal);
                    if (p.Cape) Put(vr, "UpperChest", slot, Cape(f, p, vr), CapeMat);
                    break;
                case "head":
                    Put(vr, "Head", slot, Hat(f, p), Metal);
                    break;
            }
        }

        static void Put(Vroid vr, string bone, string slot, Mesh mesh, Material mat)
        {
            var r = Fx.Renderer("Gear " + slot, mesh, mat, vr.Bone(bone));
            if (mat != _cape) r.shadowCastingMode = ShadowCastingMode.On;
            vr.PutOn(slot, r.gameObject);
        }

        static Mesh Bracer(Fit f, Palette p, float sx)
        {
            var k = new Mk();
            float l = f.Arm, r = f.ArmR * 1.12f + 0.006f;
            var m = T(0, f.ArmY, f.ArmZ, 0, 0, -90 * sx);
            k.LatheBands(m, new[] { P(r * 1.12f, l * 0.36f), P(r * 1.2f, l * 0.42f), P(r * 1.02f, l * 0.5f), P(r * 0.94f, l * 0.86f), P(r * 1.06f, l * 0.92f) }, 12, new[] { p.Trim, p.Trim, p.A, p.B, p.Trim });
            k.Gem(m * T(0, l * 0.62f, 0) * T(-r * 1.02f * sx, 0, 0), r * 0.35f, r * 0.5f, U.Glow(p.Gem, 0.5f), 4);
            if (p.Style == 3)
                for (int i = 0; i < 3; i++) k.Blade(m * T(-r * sx, l * (0.5f + i * 0.13f), 0, 0, 0, 55 * sx), new[] { V(-0.012f, 0.012f, 0), V(0, 0, 0.055f) }, 0.01f, p.Trim, p.A);
            return k.Done("Bracer");
        }

        static Mesh Greave(Fit f, Palette p)
        {
            var k = new Mk();
            float l = f.Leg, r = f.LegR * 1.08f + 0.006f, r2 = f.LegR2 * 1.08f + 0.006f;
            k.Base = T(0, 0, f.LegZ);
            k.LatheBands(Xf.One, new[] { P(r2 * 1.12f, -l * 0.97f), P(r2 * 1.02f, -l * 0.9f), P(r2, -l * 0.7f), P(r, -l * 0.34f), P(r * 1.12f, -l * 0.12f), P(r * 1.16f, -l * 0.08f) }, 12, new[] { p.Trim, p.B, p.A, p.A, p.B, p.Trim });
            k.Ball(Xf.T(V(0, -l * 0.02f, -r * 0.62f), V(-90, 0, 0), V(1, 0.7f, 1.15f)), r * 0.72f, 8, 4, p.Trim, p.A, 0f);
            k.Gem(T(0, -l * 0.02f, -r * 1.12f), r * 0.2f, r * 0.3f, U.Glow(p.Gem, 0.5f), 4);
            return k.Done("Greave");
        }

        static Mesh Pauldron(Fit f, Palette p, float sx)
        {
            var k = new Mk();
            float u = f.Shoulder, r = f.ShoulderR * 1.08f + 0.01f;
            for (int i = 0; i < (p.Style != 0 ? 3 : 2); i++)
            {
                float q = r * (1.28f - i * 0.12f);
                var m = Xf.T(V(sx * u * (0.08f + i * 0.17f), r * 0.18f, 0), V(0, 0, -sx * (12 + i * 22)), V(1f, 0.86f, 1.12f));
                var c = i % 2 == 0 ? p.A : p.B;
                k.LatheBands(m, new[] { P(q * 1.05f, -q * 0.12f), P(q * 1.05f, 0), P(q * 0.92f, q * 0.38f), P(q * 0.68f, q * 0.72f), P(q * 0.36f, q * 0.93f), P(0, q) }, 14, new[] { p.Trim, c, c, c, c, c });
            }
            if (p.Style == 3)
                for (int i = 0; i < 2; i++) k.Blade(T(sx * u * (0.1f + 0.2f * i), r * 1.05f, 0, 0, 0, -sx * 35), new[] { V(-0.022f, 0.022f, 0), V(-0.012f, 0.014f, 0.06f), V(0.02f * sx, 0.02f * sx, 0.12f) }, 0.02f, p.Trim, p.B);
            else k.Gem(T(sx * u * 0.12f, r * 1.22f, 0), r * 0.24f, r * 0.3f, U.Glow(p.Gem, 0.5f), 6);
            return k.Done("Pauldron");
        }

        /// a belt, a breast emblem and straps that follow the chest, so nothing cuts through clothes
        static Mesh Chest(Fit f, Palette p)
        {
            var k = new Mk();
            Vector3 lo = f.ChestLo, hi = f.ChestHi;
            float w = Mathf.Min(hi.x, 0.17f), zf = lo.z - 0.012f, zb = hi.z + 0.012f, y1 = Mathf.Min(hi.y, 0.16f), y0 = Mathf.Max(lo.y, -0.12f);
            float cz = (zf + zb) * 0.5f, dz = (zb - zf) * 0.5f;
            const float h = 0.055f;
            k.LatheBands(Xf.T(V(0, y0 - 0.02f, cz), Vector3.zero, V(w, 1, dz)), new[] { P(1f, 0), P(1.03f, h * 0.15f), P(1f, h * 0.3f), P(1f, h * 0.8f), P(1.03f, h) }, 20, new[] { p.Trim, p.Trim, p.B, p.B, p.Trim });
            var e = T(0, Mathf.Lerp(y0, y1, 0.42f), zf - 0.004f, -6, 180, 0);
            k.Blade(e * T(0, -0.07f, 0), new[] { V(0, 0, 0), V(-0.045f, 0.045f, 0.06f), V(-0.055f, 0.055f, 0.1f), V(-0.02f, 0.02f, 0.13f) }, 0.022f, p.A, p.B);
            k.Gem(e * T(0, 0.015f, 0.02f), 0.02f, 0.028f, U.Glow(p.Gem, 0.6f), 6);
            for (int s = -1; s <= 1; s += 2) k.Box(T(s * w * 0.42f, Mathf.Lerp(y0, y1, 0.62f), zf + 0.012f, -8, s * 14, s * 52), V(w * 0.95f, 0.022f, 0.012f), p.Trim);
            return k.Done("Chest");
        }

        static Mesh Cape(Fit f, Palette p, Vroid vr)
        {
            const int nx = 8, ny = 10;
            float w = Mathf.Min(f.ChestHi.x, 0.15f) * 1.05f, z = f.ChestHi.z + 0.02f;
            float y = vr.RestPos("LeftUpperArm").y - vr.RestPos("UpperChest").y - 0.01f, l = vr.RestPos("UpperChest").y * 0.82f;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var c = new List<Color32>(); var uv = new List<Vector2>(); var ix = new List<int>();
            for (int j = 0; j <= ny; j++)
                for (int i = 0; i <= nx; i++)
                {
                    float u = (float)i / nx * 2f - 1f, t = (float)j / ny, ww = w * (1f + t * 1.1f);
                    c.Add(j >= ny || Mathf.Abs(u) > 0.99f ? p.Trim : U.Dark(p.Cloth, 0.25f * (1f - t)));
                    uv.Add(P(u, t));
                    n.Add(V(u * 0.4f, 0, -1).normalized);
                    v.Add(V(u * ww, y - t * l, -(z + 0.02f * (1f - u * u) + t * 0.09f)));
                }
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    int a = j * (nx + 1) + i;
                    ix.Add(a); ix.Add(a + 1); ix.Add(a + nx + 1); ix.Add(a + 1); ix.Add(a + nx + 2); ix.Add(a + nx + 1);
                }
            var me = new Mesh { name = "Cape" };
            me.SetVertices(v); me.SetNormals(n); me.SetColors(c); me.SetUVs(0, uv); me.SetTriangles(ix, 0);
            me.RecalculateBounds();
            var b = me.bounds; b.Expand(1f); me.bounds = b;
            return me;
        }

        static Mesh Hat(Fit f, Palette p)
        {
            var k = new Mk();
            float top = f.HeadTop, r = f.HeadR + 0.008f;
            if (p.Style == 2) // witch hat
            {
                var h = T(0, top * 0.86f, 0.02f, 9, 0, 0);
                var bent = h * T(0, 0.24f, 0, 28, 0, 14);
                k.LatheBands(h, new[] { P(r * 1.95f, -0.02f), P(r * 1.5f, 0), P(r * 1.02f, 0.015f), P(r, 0.06f), P(r * 0.8f, 0.13f), P(r * 0.45f, 0.24f) }, 20, new[] { p.Trim, p.A, p.A, p.Trim, p.A, p.A });
                k.Lathe(bent, new[] { P(r * 0.45f, -0.005f), P(r * 0.25f, 0.09f), P(0, 0.2f) }, 12, p.A);
                k.Lathe(h, new[] { P(r * 1.02f, 0.018f), P(r * 1.06f, 0.03f), P(r * 1.03f, 0.055f) }, 20, p.Trim);
                k.Gem(h * T(0, 0.045f, -r * 1.06f), 0.026f, 0.034f, U.Glow(p.Gem, 0.6f), 6);
                k.Gem(bent * T(0, 0.215f, 0), 0.02f, 0.03f, U.Glow(p.Trim, 0.6f), 5);
                return k.Done("Hat");
            }
            var m = T(0, top * 0.70f, 0, -10, 0, 0);
            k.LatheBands(m, new[] { P(r, -0.012f), P(r * 1.05f, 0), P(r * 1.02f, 0.016f) }, 24, new[] { p.Trim, p.A, p.Trim });
            k.Gem(m * T(0, 0.012f, -r * 1.05f), 0.02f, 0.03f, U.Glow(p.Gem, 0.6f), 6);
            if (p.Style == 0) // feathers
                for (int i = 0; i < 2; i++) k.Blade(m * T(-r * 1.02f, 0.01f, 0.02f + i * 0.03f, 35 + i * 18, 0, 22), new[] { V(-0.006f, 0.006f, 0), V(-0.02f, 0.02f, 0.07f), V(0, 0, 0.17f) }, 0.004f, p.Gem, p.Trim);
            else if (p.Style == 1) // wings
                for (int s = -1; s <= 1; s += 2)
                    for (int i = 0; i < 3; i++) k.Blade(m * T(s * r * 1.03f, 0, 0, 20 + i * 24, 0, -s * 12), new[] { V(-0.012f, 0.012f, 0), V(-0.02f, 0.02f, 0.05f), V(0, 0, 0.17f - i * 0.03f) }, 0.006f, p.A, p.B);
            else // dragon horns
                for (int s = -1; s <= 1; s += 2)
                {
                    var h = m * T(s * r * 0.86f, 0.01f, -r * 0.3f, 12, 0, -s * 38);
                    k.LatheBlend(h, new[] { P(0.026f, 0), P(0.021f, 0.05f) }, 8, new[] { p.B, p.A });
                    k.LatheBands(h * T(0, 0.05f, 0, 14, 0, s * 34), new[] { P(0.021f, 0), P(0.014f, 0.06f), P(0, 0.13f) }, 8, new[] { p.A, p.Trim, U.Glow(p.Gem, 0.6f) });
                }
            return k.Done("Circlet");
        }
    }
}

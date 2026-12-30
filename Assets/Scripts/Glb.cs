using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Hanamori
{
    /// Reads .glb and .vrm files while the game runs. Everything it returns is already mirrored into Unity's space.
    public sealed class Glb
    {
        public readonly Json Doc;
        readonly byte[] _file;
        readonly int _bin, _binSize;

        public sealed class BadFile : Exception { public BadFile(string m) : base(m) { } }

        public Glb(byte[] file)
        {
            _file = file;
            if (file == null || file.Length < 20 || U32(0) != 0x46546C67) throw new BadFile("not a glb file");
            long n = U32(12);
            if (20 + n > file.Length) throw new BadFile("cut off");
            Doc = Json.Parse(Encoding.UTF8.GetString(file, 20, (int)n));
            if (!Doc.IsObject) throw new BadFile("no contents");
            int at = (int)(20 + n);
            if (at + 8 <= file.Length)
            {
                _bin = at + 8;
                _binSize = (int)Math.Min(U32(at), (uint)(file.Length - _bin));
            }
        }

        uint U32(int i) { return (uint)(_file[i] | _file[i + 1] << 8 | _file[i + 2] << 16 | _file[i + 3] << 24); }

        /// the raw bytes of one buffer view, or null
        public byte[] View(int index)
        {
            var v = Doc["bufferViews"][index];
            int at = v["byteOffset"].Int(), n = v["byteLength"].Int();
            if (!v.Exists || at < 0 || n < 0 || (long)at + n > _binSize) return null;
            var r = new byte[n];
            Buffer.BlockCopy(_file, _bin + at, r, 0, n);
            return r;
        }

        static int Size(int type) { return type == 5120 || type == 5121 ? 1 : type == 5122 || type == 5123 ? 2 : 4; }
        static int Parts(string t) { return t == "SCALAR" ? 1 : t == "VEC2" ? 2 : t == "VEC3" ? 3 : t == "VEC4" || t == "MAT2" ? 4 : t == "MAT3" ? 9 : 16; }

        /// all numbers of an accessor in a row
        public float[] Floats(int accessor, out int parts)
        {
            var a = Doc["accessors"][accessor];
            if (!a.Exists) throw new BadFile("missing accessor");
            parts = Parts(a["type"].Text());
            int count = a["count"].Int();
            if (count < 0 || (long)count * parts > 40000000) throw new BadFile("bad size");
            var r = new float[count * parts];
            if (a["bufferView"].Exists) ReadInto(r, 0, count, parts, a["bufferView"].Int(), a["byteOffset"].Int(), a["componentType"].Int(), a["normalized"].Yes());
            var sp = a["sparse"];
            if (sp.Exists)
            {
                int n = sp["count"].Int();
                var ix = new float[n];
                var val = new float[n * parts];
                ReadInto(ix, 0, n, 1, sp["indices"]["bufferView"].Int(), sp["indices"]["byteOffset"].Int(), sp["indices"]["componentType"].Int(), false);
                ReadInto(val, 0, n, parts, sp["values"]["bufferView"].Int(), sp["values"]["byteOffset"].Int(), a["componentType"].Int(), a["normalized"].Yes());
                for (int i = 0; i < n; i++)
                {
                    int k = (int)ix[i];
                    if (k < 0 || k >= count) throw new BadFile("bad index");
                    Array.Copy(val, i * parts, r, k * parts, parts);
                }
            }
            return r;
        }

        void ReadInto(float[] r, int first, int count, int parts, int view, int offset, int type, bool unit)
        {
            var v = Doc["bufferViews"][view];
            int size = Size(type), stride = v["byteStride"].Int();
            if (stride <= 0) stride = size * parts;
            long start = (long)v["byteOffset"].Int() + offset;
            if (!v.Exists || start < 0 || offset < 0 || count > 0 && start + (long)(count - 1) * stride + size * parts > _binSize) throw new BadFile("data out of range");
            int o = _bin + (int)start;
            for (int i = 0; i < count; i++, o += stride)
                for (int p = 0; p < parts; p++)
                {
                    int q = o + p * size;
                    float f;
                    switch (type)
                    {
                        case 5126: f = BitConverter.ToSingle(_file, q); break;
                        case 5125: f = U32(q); break;
                        case 5123: f = _file[q] | _file[q + 1] << 8; if (unit) f /= 65535f; break;
                        case 5121: f = _file[q]; if (unit) f /= 255f; break;
                        case 5122: f = (short)(_file[q] | _file[q + 1] << 8); if (unit) f = Math.Max(f / 32767f, -1f); break;
                        default: f = (sbyte)_file[q]; if (unit) f = Math.Max(f / 127f, -1f); break;
                    }
                    r[first + i * parts + p] = f;
                }
        }

        public int[] Ints(int accessor)
        {
            var a = Doc["accessors"][accessor];
            var v = Doc["bufferViews"][a["bufferView"].Int(-1)];
            int type = a["componentType"].Int(), size = Size(type), count = a["count"].Int();
            long start = (long)v["byteOffset"].Int() + a["byteOffset"].Int();
            if (!v.Exists || start < 0 || count < 0 || start + (long)count * size > _binSize) throw new BadFile("indices out of range");
            var r = new int[count];
            int o = _bin + (int)start;
            for (int i = 0; i < count; i++, o += size)
                r[i] = type == 5125 ? (int)U32(o) : type == 5123 ? _file[o] | _file[o + 1] << 8 : _file[o];
            return r;
        }

        // -------------------------------------------------------------- into Unity's space
        public static Vector3 Flip(Vector3 v) { return new Vector3(v.x, v.y, -v.z); }
        public static Quaternion Flip(Quaternion q) { return new Quaternion(-q.x, -q.y, q.z, q.w); }

        public Vector3[] Vectors(int accessor)
        {
            var f = Floats(accessor, out int n);
            if (n != 3) throw new BadFile("expected directions");
            var r = new Vector3[f.Length / 3];
            for (int i = 0; i < r.Length; i++) r[i] = new Vector3(f[i * 3], f[i * 3 + 1], -f[i * 3 + 2]);
            return r;
        }

        public Quaternion[] Turns(int accessor)
        {
            var f = Floats(accessor, out int n);
            if (n != 4) throw new BadFile("expected turns");
            var r = new Quaternion[f.Length / 4];
            for (int i = 0; i < r.Length; i++) r[i] = new Quaternion(-f[i * 4], -f[i * 4 + 1], f[i * 4 + 2], f[i * 4 + 3]);
            return r;
        }

        public Vector2[] Uvs(int accessor)
        {
            var f = Floats(accessor, out int n);
            var r = new Vector2[f.Length / n];
            for (int i = 0; i < r.Length; i++) r[i] = new Vector2(f[i * n], 1f - f[i * n + 1]);
            return r;
        }

        public Color[] Colors(int accessor)
        {
            var f = Floats(accessor, out int n);
            var r = new Color[f.Length / n];
            for (int i = 0; i < r.Length; i++) r[i] = new Color(f[i * n], f[i * n + 1], f[i * n + 2], n > 3 ? f[i * n + 3] : 1f);
            return r;
        }

        /// "inverse bind" matrices of a skin
        public Matrix4x4[] Matrices(int accessor)
        {
            var f = Floats(accessor, out int n);
            if (n != 16) throw new BadFile("expected matrices");
            var r = new Matrix4x4[f.Length / 16];
            for (int i = 0; i < r.Length; i++)
            {
                int o = i * 16;
                var m = new Matrix4x4();
                m.m00 = f[o]; m.m10 = f[o + 1]; m.m20 = -f[o + 2]; m.m30 = 0f;
                m.m01 = f[o + 4]; m.m11 = f[o + 5]; m.m21 = -f[o + 6]; m.m31 = 0f;
                m.m02 = -f[o + 8]; m.m12 = -f[o + 9]; m.m22 = f[o + 10]; m.m32 = 0f;
                m.m03 = f[o + 12]; m.m13 = f[o + 13]; m.m23 = -f[o + 14]; m.m33 = 1f;
                r[i] = m;
            }
            return r;
        }

        public BoneWeight[] Weights(int joints, int weights)
        {
            var j = Floats(joints, out int a);
            var w = Floats(weights, out int b);
            if (a != 4 || b != 4 || j.Length != w.Length) throw new BadFile("bad weights");
            var r = new BoneWeight[j.Length / 4];
            for (int i = 0; i < r.Length; i++)
            {
                int o = i * 4;
                float s = w[o] + w[o + 1] + w[o + 2] + w[o + 3];
                s = s > 0.00001f ? 1f / s : 0f;
                r[i] = new BoneWeight {
                    boneIndex0 = (int)j[o], boneIndex1 = (int)j[o + 1], boneIndex2 = (int)j[o + 2], boneIndex3 = (int)j[o + 3],
                    weight0 = s > 0f ? w[o] * s : 1f, weight1 = w[o + 1] * s, weight2 = w[o + 2] * s, weight3 = w[o + 3] * s };
            }
            return r;
        }

        /// the place of a node inside its parent
        public void Local(int node, out Vector3 p, out Quaternion q, out Vector3 s)
        {
            var n = Doc["nodes"][node];
            var t = n["translation"]; var r = n["rotation"]; var k = n["scale"];
            p = t.Count == 3 ? new Vector3(t[0].F(), t[1].F(), -t[2].F()) : Vector3.zero;
            q = r.Count == 4 ? new Quaternion(-r[0].F(), -r[1].F(), r[2].F(), r[3].F()) : Quaternion.identity;
            s = k.Count == 3 ? new Vector3(k[0].F(), k[1].F(), k[2].F()) : Vector3.one;
        }

        /// One Unity mesh from the listed parts of a glTF mesh. Each part becomes a submesh.
        /// shapeName can rename face shapes, or drop them by answering null.
        public Mesh BuildMesh(int mesh, IList<int> parts, Func<string, string> shapeName = null)
        {
            var prims = Doc["meshes"][mesh]["primitives"];
            var pos = new List<Vector3>(); var nor = new List<Vector3>(); var uv = new List<Vector2>(); var uv1 = new List<Vector2>();
            var col = new List<Color>(); var bw = new List<BoneWeight>(); var subs = new List<int[]>(); var starts = new List<int>();
            bool shapes = true;
            int targets = prims[parts[0]]["targets"].Count;
            foreach (int pi in parts)
            {
                var pr = prims[pi]; var at = pr["attributes"];
                var p = Vectors(at["POSITION"].Int(-1));
                int first = pos.Count;
                starts.Add(first);
                pos.AddRange(p);
                Fill(nor, at.Has("NORMAL") ? Vectors(at["NORMAL"].Int()) : null, p.Length, Vector3.up);
                Fill(uv, at.Has("TEXCOORD_0") ? Uvs(at["TEXCOORD_0"].Int()) : null, p.Length, Vector2.zero);
                if (at.Has("TEXCOORD_1")) { var k = Uvs(at["TEXCOORD_1"].Int()); Fill(uv1, k, p.Length, Vector2.zero); }
                else Fill(uv1, null, p.Length, Vector2.zero);
                Fill(col, at.Has("COLOR_0") ? Colors(at["COLOR_0"].Int()) : null, p.Length, Color.white);
                if (at.Has("JOINTS_0") && at.Has("WEIGHTS_0")) Fill(bw, Weights(at["JOINTS_0"].Int(), at["WEIGHTS_0"].Int()), p.Length, default);
                else Fill(bw, null, p.Length, new BoneWeight { weight0 = 1f });
                int[] ix;
                if (pr.Has("indices")) ix = Ints(pr["indices"].Int());
                else { ix = new int[p.Length]; for (int i = 0; i < ix.Length; i++) ix[i] = i; }
                var tri = new int[ix.Length / 3 * 3];
                for (int i = 0; i < tri.Length; i += 3)
                {
                    if ((uint)ix[i] >= p.Length || (uint)ix[i + 1] >= p.Length || (uint)ix[i + 2] >= p.Length) throw new BadFile("bad triangle");
                    tri[i] = first + ix[i]; tri[i + 1] = first + ix[i + 2]; tri[i + 2] = first + ix[i + 1];
                }
                subs.Add(tri);
                shapes &= pr["targets"].Count == targets;
            }
            var me = new Mesh { name = Doc["meshes"][mesh]["name"].Text("mesh") };
            if (pos.Count > 65000) me.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            me.SetVertices(pos); me.SetNormals(nor); me.SetUVs(0, uv); me.SetUVs(1, uv1); me.SetColors(col);
            me.boneWeights = bw.ToArray();
            me.subMeshCount = subs.Count;
            for (int i = 0; i < subs.Count; i++) me.SetTriangles(subs[i], i);
            if (shapes)
                for (int t = 0; t < targets; t++)
                {
                    string shape = ShapeName(mesh, parts[0], t);
                    if (shapeName != null && (shape = shapeName(shape)) == null) continue;
                    var dp = new Vector3[pos.Count]; var dn = new Vector3[pos.Count];
                    for (int i = 0; i < parts.Count; i++)
                    {
                        var tg = prims[parts[i]]["targets"][t];
                        if (tg.Has("POSITION")) Copy(Vectors(tg["POSITION"].Int()), dp, starts[i]);
                        if (tg.Has("NORMAL")) Copy(Vectors(tg["NORMAL"].Int()), dn, starts[i]);
                    }
                    me.AddBlendShapeFrame(shape, 100f, dp, dn, null);
                }
            me.RecalculateBounds();
            return me;
        }

        static void Copy(Vector3[] from, Vector3[] to, int at)
        {
            if (at + from.Length > to.Length) throw new BadFile("bad shape");
            Array.Copy(from, 0, to, at, from.Length);
        }

        string ShapeName(int mesh, int part, int t)
        {
            var m = Doc["meshes"][mesh];
            string n = m["extras"]["targetNames"][t].Text();
            if (n == "") n = m["primitives"][part]["extras"]["targetNames"][t].Text();
            return n == "" ? "shape" + t : n + (Seen(m, part, t, n) ? "_" + t : "");
        }

        static bool Seen(Json m, int part, int t, string n)
        {
            for (int i = 0; i < t; i++)
                if (m["extras"]["targetNames"][i].Text() == n || m["primitives"][part]["extras"]["targetNames"][i].Text() == n) return true;
            return false;
        }

        static void Fill<T>(List<T> to, T[] from, int count, T other)
        {
            if (from != null && from.Length == count) { to.AddRange(from); return; }
            for (int i = 0; i < count; i++) to.Add(other);
        }
    }
}

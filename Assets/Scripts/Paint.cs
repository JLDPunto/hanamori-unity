using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hanamori
{
    /// Draws everything on the screen: shapes, pictures and letters, all from one picture (Resources/ui/atlas).
    /// Places are in units, counted from the top left of the safe part of the screen.
    public sealed class Paint
    {
        public enum Side { Left, Middle, Right }
        struct Glyph { public Rect Uv; public float Advance, X, Y, W, H; }
        sealed class Letters { public float Space; public readonly Dictionary<char, Glyph> Glyphs = new Dictionary<char, Glyph>(); }
        sealed class Layer { public GameObject Host; public CanvasRenderer Renderer; public Mesh Mesh; public Texture Tex; public readonly List<Vector3> V = new List<Vector3>(); public readonly List<Color32> C = new List<Color32>(); public readonly List<Vector4> Uv = new List<Vector4>(); public readonly List<int> I = new List<int>(); }

        public const string Plain = "ui", Bold = "bold", Serif = "title";
        /// how far above the baseline a line starts, and how high it is, for letters of size 1
        public const float Ascent = 1.16f, LineHeight = 1.448f;

        readonly Dictionary<string, Letters> _fonts = new Dictionary<string, Letters>();
        readonly Dictionary<string, Rect> _pics = new Dictionary<string, Rect>();
        readonly List<Layer> _layers = new List<Layer>();
        readonly Texture _atlas;
        readonly Transform _root;
        readonly Material _mat;
        readonly float _em, _spread;
        int _used;
        Layer _now;
        float _k = 1f;
        Vector2 _origin, _half;
        bool _clip;
        float _clipTop, _clipBottom;

        public Paint(GameObject host)
        {
            var canvas = host.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            canvas.pixelPerfect = false;
            _root = host.transform;
            _mat = Mats.Make("Screen");
            _atlas = Mats.Tex("ui/atlas");
            var info = Json.Parse(Resources.Load<TextAsset>("ui/atlas_info").text);
            _em = info["em"].F(48);
            _spread = info["spread"].F(8);
            float w = _atlas.width, h = _atlas.height;
            foreach (var n in info["pics"].Keys) _pics[n] = Box(info["pics"][n], w, h);
            foreach (var n in info["fonts"].Keys)
            {
                var f = info["fonts"][n];
                var l = new Letters { Space = f["space"].F() };
                foreach (var c in f["glyphs"].Keys)
                {
                    var g = f["glyphs"][c];
                    l.Glyphs[c[0]] = new Glyph { Uv = Box(g, w, h), W = g[2].F() / _em, H = g[3].F() / _em, Advance = g[4].F(), X = g[5].F(), Y = g[6].F() };
                }
                _fonts[n] = l;
            }
        }

        static Rect Box(Json b, float w, float h) { return new Rect(b[0].F() / w, 1f - (b[1].F() + b[3].F()) / h, b[2].F() / w, b[3].F() / h); }

        public void Begin(float unit, Vector2 origin)
        {
            _k = unit;
            _origin = origin;
            _half = new Vector2(Screen.width, Screen.height) * 0.5f;
            _used = 0;
            _now = null;
            _clip = false;
        }

        public void End()
        {
            for (int i = 0; i < _layers.Count; i++)
            {
                var l = _layers[i];
                if (i >= _used || l.I.Count == 0) { l.Renderer.Clear(); continue; }
                l.Mesh.Clear();
                if (l.V.Count > 65000) l.Mesh.indexFormat = IndexFormat.UInt32;
                l.Mesh.SetVertices(l.V);
                l.Mesh.SetColors(l.C);
                l.Mesh.SetUVs(0, l.Uv);
                l.Mesh.SetTriangles(l.I, 0);
                l.Mesh.RecalculateBounds();
                l.Renderer.materialCount = 1;
                l.Renderer.SetMaterial(_mat, 0);
                l.Renderer.SetTexture(l.Tex);
                l.Renderer.SetMesh(l.Mesh);
            }
        }

        void Use(Texture t)
        {
            if (_now != null && _now.Tex == t) return;
            if (_used == _layers.Count)
            {
                var g = new GameObject("Layer " + _used, typeof(RectTransform));
                g.transform.SetParent(_root, false);
                var l = new Layer { Host = g, Renderer = g.AddComponent<CanvasRenderer>(), Mesh = new Mesh { name = "Screen" } };
                l.Mesh.MarkDynamic();
                l.Renderer.cullTransparentMesh = false;
                _layers.Add(l);
            }
            _now = _layers[_used++];
            _now.Tex = t;
            _now.V.Clear(); _now.C.Clear(); _now.Uv.Clear(); _now.I.Clear();
        }

        // -------------------------------------------------------------- corners
        struct Corner { public Vector2 P; public Vector4 Uv; public Color C; }

        static Corner Between(in Corner a, in Corner b, float t)
        {
            return new Corner { P = Vector2.LerpUnclamped(a.P, b.P, t), Uv = Vector4.LerpUnclamped(a.Uv, b.Uv, t), C = Color.LerpUnclamped(a.C, b.C, t) };
        }

        int Put(in Corner c)
        {
            float x = (_origin.x + c.P.x * _k) - _half.x, y = _half.y - (_origin.y + c.P.y * _k);
            _now.V.Add(new Vector3(x, y, 0));
            _now.C.Add(c.C);
            _now.Uv.Add(c.Uv);
            return _now.V.Count - 1;
        }

        static readonly Corner[] A = new Corner[8], B = new Corner[8];

        void Tri(in Corner a, in Corner b, in Corner c)
        {
            if (!_clip)
            {
                int f = Put(a); Put(b); Put(c);
                _now.I.Add(f); _now.I.Add(f + 1); _now.I.Add(f + 2);
                return;
            }
            float lo = Mathf.Min(a.P.y, Mathf.Min(b.P.y, c.P.y)), hi = Mathf.Max(a.P.y, Mathf.Max(b.P.y, c.P.y));
            if (hi <= _clipTop || lo >= _clipBottom) return;
            A[0] = a; A[1] = b; A[2] = c;
            int n = 3;
            if (lo < _clipTop || hi > _clipBottom)
            {
                n = Cut(A, n, B, _clipTop, 1f);
                n = Cut(B, n, A, _clipBottom, -1f);
                if (n < 3) return;
            }
            int first = Put(A[0]);
            for (int i = 1; i < n; i++) Put(A[i]);
            for (int i = 1; i < n - 1; i++) { _now.I.Add(first); _now.I.Add(first + i); _now.I.Add(first + i + 1); }
        }

        /// keeps the part of a shape below (side 1) or above (side -1) a line
        static int Cut(Corner[] from, int n, Corner[] to, float y, float side)
        {
            int m = 0;
            for (int i = 0; i < n; i++)
            {
                var a = from[i];
                var b = from[(i + 1) % n];
                float da = (a.P.y - y) * side, db = (b.P.y - y) * side;
                if (da >= 0f) to[m++] = a;
                if (da >= 0f != db >= 0f && m < to.Length) to[m++] = Between(a, b, da / (da - db));
            }
            return m;
        }

        /// only draws between two heights until ClipOff
        public void ClipTo(float top, float bottom) { _clip = true; _clipTop = top; _clipBottom = bottom; }
        public void ClipOff() { _clip = false; }

        static Corner Flat(Vector2 p, Color c) { return new Corner { P = p, C = c }; }

        // -------------------------------------------------------------- shapes
        /// the width of a soft edge
        float Soft { get { return 1f / _k; } }

        /// a filled shape with corners in order, bulging outwards, with a soft edge
        void Fill(List<Vector2> p, Color c)
        {
            Use(_now != null ? _now.Tex : _atlas);
            int n = p.Count;
            if (n < 3) return;
            var clear = U.Alpha(c, 0f);
            float h = Soft * 0.5f;
            _in.Clear(); _out.Clear();
            for (int i = 0; i < n; i++)
            {
                Vector2 d1 = (p[i] - p[(i + n - 1) % n]).normalized, d2 = (p[(i + 1) % n] - p[i]).normalized;
                var o = new Vector2(d1.y + d2.y, -d1.x - d2.x);
                float l = o.sqrMagnitude;
                o = l > 0.0001f ? o * (Mathf.Min(2f, 2f / l) * h) : Vector2.zero;
                _in.Add(p[i] - o);
                _out.Add(p[i] + o);
            }
            for (int i = 1; i < n - 1; i++) Tri(Flat(_in[0], c), Flat(_in[i], c), Flat(_in[i + 1], c));
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Tri(Flat(_in[i], c), Flat(_out[i], clear), Flat(_out[j], clear));
                Tri(Flat(_in[i], c), Flat(_out[j], clear), Flat(_in[j], c));
            }
        }
        readonly List<Vector2> _in = new List<Vector2>(), _out = new List<Vector2>(), _path = new List<Vector2>();

        /// corners must go clockwise on the screen
        public void Shape(Color c, params Vector2[] p) { _path.Clear(); _path.AddRange(p); Fill(_path, c); }

        public void Box(Rect r, Color c) { Shape(c, new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax)); }

        void RoundPath(Rect r, float rad)
        {
            _path.Clear();
            rad = Mathf.Clamp(rad, 0.01f, Mathf.Min(r.width, r.height) * 0.5f);
            int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(rad * _k) * 1.3f), 2, 12);
            for (int q = 0; q < 4; q++)
            {
                var m = new Vector2(q == 1 || q == 2 ? r.xMax - rad : r.xMin + rad, q >= 2 ? r.yMax - rad : r.yMin + rad);
                for (int i = 0; i <= n; i++)
                {
                    float a = Mathf.PI + (q + (float)i / n) * Mathf.PI * 0.5f;
                    _path.Add(m + U.Polar(a) * rad);
                }
            }
        }

        public void Round(Rect r, Color c, float rad = 8f)
        {
            if (r.width <= 0f || r.height <= 0f || c.a <= 0f) return;
            RoundPath(r, rad);
            Fill(_path, c);
        }

        /// with a border inside the edge
        public void Round(Rect r, Color c, float rad, Color border, float w)
        {
            Round(r, border, rad);
            Round(Grow(r, -w), c, rad - w);
        }

        public static Rect Grow(Rect r, float by) { return new Rect(r.x - by, r.y - by, r.width + by * 2f, r.height + by * 2f); }

        public void Circle(Vector2 c, float r, Color col) { Round(new Rect(c.x - r, c.y - r, r * 2f, r * 2f), col, r); }

        /// part of a ring; angles in radians, clockwise from the right
        public void Arc(Vector2 c, float r, float from, float to, Color col, float w)
        {
            if (to - from <= 0.001f) return;
            Use(_now != null ? _now.Tex : _atlas);
            int n = Mathf.Max(2, Mathf.CeilToInt((to - from) / U.Tau * Mathf.Clamp(r * _k * 0.6f, 20f, 72f)));
            float h = w * 0.5f, s = Soft * 0.5f;
            var clear = U.Alpha(col, 0f);
            for (int i = 0; i < n; i++)
            {
                Vector2 a = U.Polar(Mathf.Lerp(from, to, (float)i / n)), b = U.Polar(Mathf.Lerp(from, to, (float)(i + 1) / n));
                Band(c, a, b, r - h - s, r - h + s, clear, col);
                Band(c, a, b, r - h + s, r + h - s, col, col);
                Band(c, a, b, r + h - s, r + h + s, col, clear);
            }
        }

        void Band(Vector2 c, Vector2 a, Vector2 b, float r0, float r1, Color c0, Color c1)
        {
            Tri(Flat(c + a * r0, c0), Flat(c + a * r1, c1), Flat(c + b * r1, c1));
            Tri(Flat(c + a * r0, c0), Flat(c + b * r1, c1), Flat(c + b * r0, c0));
        }

        public void Line(Vector2 a, Vector2 b, Color c, float w)
        {
            var d = (b - a).normalized;
            var n = new Vector2(d.y, -d.x) * (w * 0.5f);
            Shape(c, a + n, b + n, b - n, a - n);
        }

        /// a sheet that fades from one colour to another, left to right
        public void Fade(Rect r, Color left, Color right)
        {
            Use(_now != null ? _now.Tex : _atlas);
            Vector2 a = new Vector2(r.xMin, r.yMin), b = new Vector2(r.xMax, r.yMin), c = new Vector2(r.xMax, r.yMax), d = new Vector2(r.xMin, r.yMax);
            Tri(Flat(a, left), Flat(b, right), Flat(c, right));
            Tri(Flat(a, left), Flat(c, right), Flat(d, left));
        }

        // -------------------------------------------------------------- pictures
        static Corner Pic(Vector2 p, float u, float v, float mode, Color c, float extra = 0f) { return new Corner { P = p, Uv = new Vector4(u, v, mode, extra), C = c }; }

        public void Icon(string n, Vector2 middle, float size) { Icon(n, middle, size, Color.white); }
        public void Icon(string n, Vector2 middle, float size, Color c, float turn = 0f)
        {
            if (!_pics.TryGetValue(n, out var uv)) return;
            Use(_atlas);
            float h = size * 0.5f;
            Vector2 x = U.Turn(new Vector2(h, 0), turn), y = U.Turn(new Vector2(0, h), turn);
            Corner a = Pic(middle - x - y, uv.xMin, uv.yMax, 1, c), b = Pic(middle + x - y, uv.xMax, uv.yMax, 1, c), d = Pic(middle + x + y, uv.xMax, uv.yMin, 1, c), e = Pic(middle - x + y, uv.xMin, uv.yMin, 1, c);
            Tri(a, b, d);
            Tri(a, d, e);
        }

        /// part of another picture; uv counts from its bottom left
        public void Picture(Texture t, Rect r, Rect uv)
        {
            Use(t);
            Corner a = Pic(new Vector2(r.xMin, r.yMin), uv.xMin, uv.yMax, 1, Color.white), b = Pic(new Vector2(r.xMax, r.yMin), uv.xMax, uv.yMax, 1, Color.white);
            Corner c = Pic(new Vector2(r.xMax, r.yMax), uv.xMax, uv.yMin, 1, Color.white), d = Pic(new Vector2(r.xMin, r.yMax), uv.xMin, uv.yMin, 1, Color.white);
            Tri(a, b, c);
            Tri(a, c, d);
            Use(_atlas);
        }

        /// a round cut-out of another picture
        public void RoundPicture(Texture t, Vector2 c, float r, Vector2 uv, float uvr)
        {
            Use(t);
            const int n = 40;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = U.Polar(U.Tau * i / n), b = U.Polar(U.Tau * (i + 1) / n);
                Tri(Pic(c, uv.x, uv.y, 1, Color.white), Pic(c + a * r, uv.x + a.x * uvr, uv.y - a.y * uvr, 1, Color.white), Pic(c + b * r, uv.x + b.x * uvr, uv.y - b.y * uvr, 1, Color.white));
            }
            Use(_atlas);
        }

        // -------------------------------------------------------------- letters
        public float Width(string s, float size, string font)
        {
            var f = _fonts[font];
            float w = 0f;
            foreach (char c in s) w += f.Glyphs.TryGetValue(c, out var g) ? g.Advance : f.Space;
            return w * size;
        }

        /// p is the start of the baseline; w is the room to centre or align in
        public void Text(Vector2 p, string s, float size, Color c, string font = Plain, Side side = Side.Left, float w = 0f)
        {
            Letter(p, s, size, c, font, side, w, 0f);
        }

        /// letters with a dark line around them, so they can be read over anything
        public void Outlined(Vector2 p, string s, float size, Color c, string font, Side side, float w, float line, Color lineColor)
        {
            Letter(p, s, size, U.Alpha(lineColor, lineColor.a * c.a), font, side, w, line);
            Letter(p, s, size, c, font, side, w, 0f);
        }

        void Letter(Vector2 p, string s, float size, Color c, string font, Side side, float w, float line)
        {
            if (string.IsNullOrEmpty(s) || c.a <= 0f) return;
            Use(_atlas);
            var f = _fonts[font];
            if (side != Side.Left) p.x += (w - Width(s, size, font)) * (side == Side.Middle ? 0.5f : 1f);
            // the shader wants the extra width in pixels of the letter picture
            float extra = line <= 0f ? 0f : Mathf.Min(line * 0.25f * _em / size, _spread - 1f);
            foreach (char ch in s)
            {
                if (!f.Glyphs.TryGetValue(ch, out var g)) { p.x += f.Space * size; continue; }
                float x0 = p.x + g.X * size, y0 = p.y + g.Y * size, x1 = x0 + g.W * size, y1 = y0 + g.H * size;
                Corner a = Pic(new Vector2(x0, y0), g.Uv.xMin, g.Uv.yMax, 2, c, extra), b = Pic(new Vector2(x1, y0), g.Uv.xMax, g.Uv.yMax, 2, c, extra);
                Corner d = Pic(new Vector2(x1, y1), g.Uv.xMax, g.Uv.yMin, 2, c, extra), e = Pic(new Vector2(x0, y1), g.Uv.xMin, g.Uv.yMin, 2, c, extra);
                Tri(a, b, d);
                Tri(a, d, e);
                p.x += g.Advance * size;
            }
        }

        /// breaks a text into lines that fit
        public List<string> Wrap(string s, float size, string font, float w)
        {
            string key = font + size.ToString("0.#") + "|" + w.ToString("0") + "|" + s;
            if (_wrapped.TryGetValue(key, out var done)) return done;
            var lines = new List<string>();
            foreach (var para in s.Split('\n'))
            {
                string line = "";
                foreach (var word in para.Split(' '))
                {
                    string longer = line == "" ? word : line + " " + word;
                    if (line != "" && Width(longer, size, font) > w) { lines.Add(line); line = word; }
                    else line = longer;
                }
                lines.Add(line);
            }
            if (_wrapped.Count > 300) _wrapped.Clear();
            return _wrapped[key] = lines;
        }
        readonly Dictionary<string, List<string>> _wrapped = new Dictionary<string, List<string>>();

        public float TextHeight(string s, float size, string font, float w) { return Wrap(s, size, font, w).Count * size * LineHeight; }

        /// several lines from the top of a box; returns their height. Shows only the first letters if asked to.
        public float Paragraph(Vector2 top, string s, float size, Color c, string font, float w, Side side = Side.Left, int letters = int.MaxValue)
        {
            var lines = Wrap(s, size, font, w);
            float y = top.y + size * Ascent;
            foreach (var l in lines)
            {
                if (letters <= 0) break;
                string part = l.Length <= letters ? l : l.Substring(0, letters);
                Text(new Vector2(top.x, y), part, size, c, font, side, w);
                letters -= l.Length + 1;
                y += size * LineHeight;
            }
            return lines.Count * size * LineHeight;
        }
    }
}

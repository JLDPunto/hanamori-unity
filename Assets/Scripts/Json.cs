using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Hanamori
{
    /// A small JSON reader and writer for model files and saved games.
    /// Reading a missing key gives an empty value, so files with parts missing are safe to look through.
    public sealed class Json
    {
        public static readonly Json None = new Json(null);
        readonly object _v;

        Json(object v) { _v = v; }

        public bool Exists { get { return _v != null; } }
        public bool IsObject { get { return _v is Dictionary<string, Json>; } }
        public bool IsArray { get { return _v is List<Json>; } }
        public bool IsText { get { return _v is string; } }
        public int Count { get { return _v is List<Json> l ? l.Count : _v is Dictionary<string, Json> d ? d.Count : 0; } }
        public Json this[string k] { get { return _v is Dictionary<string, Json> d && d.TryGetValue(k, out var r) ? r : None; } }
        public Json this[int i] { get { return _v is List<Json> l && i >= 0 && i < l.Count ? l[i] : None; } }
        public bool Has(string k) { return _v is Dictionary<string, Json> d && d.ContainsKey(k); }
        public IEnumerable<string> Keys { get { return _v is Dictionary<string, Json> d ? d.Keys : (IEnumerable<string>)new string[0]; } }
        public double Num(double other = 0) { return _v is double d ? d : other; }
        public float F(float other = 0) { return _v is double d ? (float)d : other; }
        public int Int(int other = 0) { return _v is double d ? (int)d : other; }
        public bool Yes(bool other = false) { return _v is bool b ? b : other; }
        public string Text(string other = "") { return _v as string ?? other; }

        // -------------------------------------------------------------- reading
        /// returns None when the text is not valid JSON
        public static Json Parse(string s)
        {
            if (string.IsNullOrEmpty(s)) return None;
            try
            {
                int i = 0;
                var r = Read(s, ref i, 0);
                Space(s, ref i);
                return i == s.Length ? r : None;
            }
            catch (FormatException) { return None; }
        }

        static void Space(string s, ref int i) { while (i < s.Length && (s[i] == ' ' || s[i] == '\n' || s[i] == '\r' || s[i] == '\t' || s[i] == '\0')) i++; }

        static char At(string s, int i) { if (i >= s.Length) throw new FormatException(); return s[i]; }

        static Json Read(string s, ref int i, int depth)
        {
            if (depth > 200) throw new FormatException();
            Space(s, ref i);
            char c = At(s, i);
            if (c == '{')
            {
                var d = new Dictionary<string, Json>();
                i++;
                Space(s, ref i);
                if (At(s, i) == '}') { i++; return new Json(d); }
                while (true)
                {
                    Space(s, ref i);
                    string k = ReadText(s, ref i);
                    Space(s, ref i);
                    if (At(s, i++) != ':') throw new FormatException();
                    d[k] = Read(s, ref i, depth + 1);
                    Space(s, ref i);
                    c = At(s, i++);
                    if (c == '}') return new Json(d);
                    if (c != ',') throw new FormatException();
                }
            }
            if (c == '[')
            {
                var l = new List<Json>();
                i++;
                Space(s, ref i);
                if (At(s, i) == ']') { i++; return new Json(l); }
                while (true)
                {
                    l.Add(Read(s, ref i, depth + 1));
                    Space(s, ref i);
                    c = At(s, i++);
                    if (c == ']') return new Json(l);
                    if (c != ',') throw new FormatException();
                }
            }
            if (c == '"') return new Json(ReadText(s, ref i));
            if (Word(s, ref i, "true")) return new Json(true);
            if (Word(s, ref i, "false")) return new Json(false);
            if (Word(s, ref i, "null")) return None;
            int from = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            if (!double.TryParse(s.Substring(from, i - from), NumberStyles.Float, CultureInfo.InvariantCulture, out double v)) throw new FormatException();
            return new Json(v);
        }

        static bool Word(string s, ref int i, string w)
        {
            if (string.CompareOrdinal(s, i, w, 0, w.Length) != 0) return false;
            i += w.Length;
            return true;
        }

        static string ReadText(string s, ref int i)
        {
            if (At(s, i++) != '"') throw new FormatException();
            var b = new StringBuilder();
            while (true)
            {
                char c = At(s, i++);
                if (c == '"') return b.ToString();
                if (c != '\\') { b.Append(c); continue; }
                c = At(s, i++);
                switch (c)
                {
                    case 'n': b.Append('\n'); break;
                    case 't': b.Append('\t'); break;
                    case 'r': b.Append('\r'); break;
                    case 'b': b.Append('\b'); break;
                    case 'f': b.Append('\f'); break;
                    case 'u':
                        if (i + 4 > s.Length || !int.TryParse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int u)) throw new FormatException();
                        b.Append((char)u);
                        i += 4;
                        break;
                    default: b.Append(c); break;
                }
            }
        }

        // -------------------------------------------------------------- writing
        /// writes text, numbers, true/false, lists and dictionaries with text keys
        public static string Write(object v)
        {
            var b = new StringBuilder();
            Put(b, v);
            return b.ToString();
        }

        static void Put(StringBuilder b, object v)
        {
            switch (v)
            {
                case null: b.Append("null"); break;
                case string s: PutText(b, s); break;
                case bool y: b.Append(y ? "true" : "false"); break;
                case System.Collections.IDictionary d:
                    b.Append('{');
                    bool first = true;
                    foreach (System.Collections.DictionaryEntry e in d)
                    {
                        if (!first) b.Append(',');
                        first = false;
                        PutText(b, (string)e.Key);
                        b.Append(':');
                        Put(b, e.Value);
                    }
                    b.Append('}');
                    break;
                case System.Collections.IEnumerable l:
                    b.Append('[');
                    bool one = true;
                    foreach (object e in l)
                    {
                        if (!one) b.Append(',');
                        one = false;
                        Put(b, e);
                    }
                    b.Append(']');
                    break;
                default: b.Append(Convert.ToDouble(v, CultureInfo.InvariantCulture).ToString("R", CultureInfo.InvariantCulture)); break;
            }
        }

        static void PutText(StringBuilder b, string s)
        {
            b.Append('"');
            foreach (char c in s)
            {
                if (c == '"' || c == '\\') b.Append('\\').Append(c);
                else if (c < ' ') b.Append("\\u").Append(((int)c).ToString("x4"));
                else b.Append(c);
            }
            b.Append('"');
        }
    }
}

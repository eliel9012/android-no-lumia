// APK interpreter for Windows 10 Mobile. © Eliel 2026
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Droid
{
    /// <summary>A resource value: Type 3 string (Text), 1 reference, 5 dimension, 0x10.. integers, 0x12 boolean, 0x1c.. colours.</summary>
    public struct ResValue
    {
        public int Type, Data;
        public string Text;
        public bool IsColor { get { return Type >= 0x1c && Type <= 0x1f; } }
    }

    /// <summary>A style: its parent and its items by attribute id.</summary>
    public sealed class StyleBag { public int Parent; public List<KeyValuePair<int, ResValue>> Items = new List<KeyValuePair<int, ResValue>>(); }

    public sealed class XmlNode
    {
        public string Name;
        public readonly Dictionary<string, ResValue> Attr = new Dictionary<string, ResValue>();
        public readonly List<XmlNode> Kids = new List<XmlNode>();

        public string Text(string name)
        {
            ResValue v;
            return Attr.TryGetValue(name, out v) ? v.Text ?? "" : "";
        }

        public bool Has(string name) { return Attr.ContainsKey(name); }

        public XmlNode First(string name)
        {
            foreach (XmlNode k in Kids) if (k.Name == name) return k;
            return null;
        }
    }

    /// <summary>The framework's attribute ids that layouts and styles use.</summary>
    static class AttrNames
    {
        static readonly Dictionary<int, string> All = new Dictionary<int, string> {
            { 0x010100d0, "id" }, { 0x01010003, "name" }, { 0x01010001, "label" }, { 0x01010002, "icon" }, { 0x0101020c, "minSdkVersion" }, { 0x0101021c, "versionName" }, { 0x01010270, "targetSdkVersion" },
            { 0x01010095, "textSize" }, { 0x01010097, "textStyle" }, { 0x01010098, "textColor" }, { 0x0101009a, "textColorHint" }, { 0x010100af, "gravity" },
            { 0x010100b3, "layout_gravity" }, { 0x010100c4, "orientation" }, { 0x010100d4, "background" }, { 0x010100d5, "padding" }, { 0x010100d6, "paddingLeft" },
            { 0x010100d7, "paddingTop" }, { 0x010100d8, "paddingRight" }, { 0x010100d9, "paddingBottom" }, { 0x010100dc, "visibility" }, { 0x010100e5, "clickable" },
            { 0x0101000e, "enabled" }, { 0x01010119, "src" }, { 0x0101011d, "scaleType" }, { 0x0101013f, "minWidth" }, { 0x01010140, "minHeight" }, { 0x0101014f, "text" },
            { 0x01010150, "hint" }, { 0x01010153, "maxLines" }, { 0x01010154, "lines" }, { 0x0101015d, "singleLine" }, { 0x010100f4, "layout_width" }, { 0x010100f5, "layout_height" },
            { 0x010100f6, "layout_margin" }, { 0x010100f7, "layout_marginLeft" }, { 0x010100f8, "layout_marginTop" }, { 0x010100f9, "layout_marginRight" },
            { 0x010100fa, "layout_marginBottom" }, { 0x01010181, "layout_weight" }, { 0x01010034, "textAppearance" }, { 0x01010220, "inputType" }, { 0x0101031f, "alpha" } };

        public static string Of(int id) { string s; return All.TryGetValue(id, out s) ? s : null; }
    }

    static class Chunks
    {
        public static string[] Pool(byte[] d, int at)
        {
            var b = new Bytes(d, at + 8);
            int n = b.I4(); b.I4();
            bool utf8 = (b.I4() & 256) != 0;
            int start = at + b.I4(); b.I4();
            var all = new string[n];
            for (int i = 0; i < n; i++)
            {
                var s = new Bytes(d, start + new Bytes(d, at + 28 + 4 * i).I4());
                if (utf8)
                {
                    if ((s.U1() & 128) != 0) s.U1();
                    int len = s.U1();
                    if ((len & 128) != 0) len = (len & 127) << 8 | s.U1();
                    all[i] = Encoding.UTF8.GetString(d, s.At, len);
                }
                else
                {
                    int len = s.U2();
                    if ((len & 0x8000) != 0) len = (len & 0x7fff) << 16 | s.U2();
                    all[i] = Encoding.Unicode.GetString(d, s.At, 2 * len);
                }
            }
            return all;
        }
    }

    /// <summary>Android's binary XML; attribute names come without their namespace.</summary>
    public static class BinaryXml
    {
        public static XmlNode Read(byte[] d)
        {
            string[] pool = null;
            var open = new Stack<XmlNode>();
            XmlNode root = null;
            int[] ids = null;
            for (int at = new Bytes(d, 2).U2(); at + 8 <= d.Length;)
            {
                var b = new Bytes(d, at);
                int type = b.U2(), head = b.U2(), size = b.I4();
                if (size < 8) break;
                if (type == 1) pool = Chunks.Pool(d, at);
                else if (type == 0x180) { b.At = at + 8; ids = new int[(size - 8) / 4]; for (int i = 0; i < ids.Length; i++) ids[i] = b.I4(); }
                else if (type == 0x102)
                {
                    b.At = at + head + 4;
                    var node = new XmlNode { Name = pool[b.I4()] };
                    int first = b.U2(), each = b.U2(), n = b.U2();
                    for (int i = 0; i < n; i++)
                    {
                        b.At = at + head + first + i * each + 4;
                        int ni = b.I4();
                        string name = pool[ni];
                        if (name.Length == 0 && ids != null && ni < ids.Length) name = AttrNames.Of(ids[ni]) ?? "";
                        int raw = b.I4();
                        b.U2(); b.U1();
                        var v = new ResValue { Type = b.U1(), Data = b.I4() };
                        if (v.Type == 3) v.Text = pool[v.Data]; else if (raw >= 0) v.Text = pool[raw];
                        node.Attr[name] = v;
                    }
                    if (open.Count > 0) open.Peek().Kids.Add(node); else root = node;
                    open.Push(node);
                }
                else if (type == 0x103) open.Pop();
                at += size;
            }
            if (root == null) throw new FormatException("XML vazio");
            return root;
        }
    }

    /// <summary>resources.arsc: values by id, taking the phone's language, then the default.</summary>
    public sealed class ResourceTable
    {
        readonly Dictionary<int, ResValue> values = new Dictionary<int, ResValue>();
        readonly Dictionary<int, int> scores = new Dictionary<int, int>();
        readonly Dictionary<int, ResValue[]> arrays = new Dictionary<int, ResValue[]>();
        readonly Dictionary<string, int> names = new Dictionary<string, int>();
        readonly string language;
        readonly Dictionary<int, int> densities = new Dictionary<int, int>();
        readonly Dictionary<int, StyleBag> styles = new Dictionary<int, StyleBag>();
        int found;

        public ResourceTable(byte[] d, string twoLetters)
        {
            language = twoLetters;
            if (d == null) return;
            string[] pool = null;
            for (int at = new Bytes(d, 2).U2(); at + 8 <= d.Length;)
            {
                var b = new Bytes(d, at);
                int type = b.U2(); b.U2();
                int size = b.I4();
                if (size < 8) break;
                if (type == 1) pool = Chunks.Pool(d, at);
                else if (type == 0x200) Package(d, at, size, pool);
                at += size;
            }
        }

        void Package(byte[] d, int start, int length, string[] pool)
        {
            var b = new Bytes(d, start + 2);
            int head = b.U2(); b.I4();
            int package = b.I4();
            b.At += 256;
            string[] types = Chunks.Pool(d, start + b.I4()); b.I4();
            string[] keys = Chunks.Pool(d, start + b.I4());
            for (int at = start + head; at < start + length;)
            {
                b.At = at;
                int type = b.U2(), h = b.U2(), size = b.I4();
                if (size < 8) break;
                if (type == 0x201) Entries(d, at, h, package, types, keys, pool);
                at += size;
            }
        }

        void Entries(byte[] d, int at, int head, int package, string[] types, string[] keys, string[] pool)
        {
            var b = new Bytes(d, at + 8);
            int type = b.U1(), flags = b.U1(); b.U2();
            int count = b.I4(), start = at + b.I4();
            int score = Score(new Bytes(d, b.At));
            if (score < 0) return;
            for (int i = 0; i < count; i++)
            {
                int entry = i, off;
                if ((flags & 1) != 0) { b.At = at + head + 4 * i; entry = b.U2(); off = 4 * b.U2(); }          // sparse
                else if ((flags & 2) != 0) { b.At = at + head + 2 * i; off = b.U2(); if (off == 0xffff) continue; off *= 4; }
                else { b.At = at + head + 4 * i; off = b.I4(); if (off == -1) continue; }
                int id = package << 24 | type << 16 | entry, best;
                b.At = start + off;
                int size = b.U2(), f = b.U2(), key = b.I4();
                if ((f & 8) != 0) key = size;                       // compact entry: key, flags | type, data
                names[types[type - 1] + "/" + keys[key]] = id;
                if (scores.TryGetValue(id, out best) && best >= score) continue;
                scores[id] = score; densities[id] = found;
                if ((f & 8) != 0) { b.At -= 4; values[id] = Make(f >> 8, b.I4(), pool); continue; }
                if ((f & 1) == 0) { values[id] = Value(b, pool); continue; }
                var style = new StyleBag { Parent = b.I4() };
                var list = new ResValue[b.I4()];
                for (int k = 0; k < list.Length; k++) { int name = b.I4(); list[k] = Value(b, pool); style.Items.Add(new KeyValuePair<int, ResValue>(name, list[k])); }
                arrays[id] = list; styles[id] = style;
            }
        }

        static ResValue Make(int type, int data, string[] pool) { return new ResValue { Type = type, Data = data, Text = type == 3 ? pool[data] : null }; }

        static ResValue Value(Bytes b, string[] pool)
        {
            b.U2(); b.U1();
            int type = b.U1();
            return Make(type, b.I4(), pool);
        }

        /// <summary>-1: not for this phone. The phone's language wins, then a density near 320, then the plain default.</summary>
        int Score(Bytes b)
        {
            int size = b.I4(); b.I4();
            int c1 = b.U1(), c2 = b.U1(); b.U2();
            int orientation = b.U1(); b.U1();
            int density = b.U2(); b.I4(); b.I4();
            int sdk = b.U2(); b.U2();
            int wanted = size >= 32 ? b.I4() & 0xff : 0, small = size >= 32 ? b.D[b.At - 2] | b.D[b.At - 1] << 8 : 0;
            int wide = size >= 36 ? b.U2() : 0;
            int layoutDirection = wanted >> 6, night = size >= 32 ? (b.D[b.At - (size >= 36 ? 5 : 3)] >> 4) & 3 : 0;
            if (night == 2 || layoutDirection == 2) return -1;
            if (c1 != 0 && (c1 != language[0] || c2 != language[1])) return -1;
            if (orientation == 2 || (wanted & 15) > 2 || small > 360 || wide > 360) return -1;
            found = density == 0 || density >= 0xfffe ? 160 : density;
            if (sdk > 19) return c1 != 0 ? 1 : 0;       // newer only: better than nothing
            return (c1 != 0 ? 10000 : 0) + (density == 0 ? 1000 : density >= 0xfffe ? 1 : 2000 - Math.Abs(density - 320)) + sdk + 2;
        }

        public int Id(string typeSlashName)
        {
            int id;
            return names.TryGetValue(typeSlashName, out id) ? id : 0;
        }

        /// <summary>Follows references; an unknown id gives Type 0.</summary>
        public ResValue Get(int id)
        {
            var v = new ResValue();
            for (int hops = 0; hops < 10; hops++)
            {
                if (!values.TryGetValue(id, out v)) return new ResValue();
                if (v.Type != 1) return v;
                id = v.Data;
            }
            return v;
        }

        public StyleBag StyleOf(int id) { StyleBag s; return styles.TryGetValue(id, out s) ? s : null; }

        public int Density(int id)
        {
            for (int hops = 0; hops < 10; hops++)
            {
                ResValue v;
                if (!values.TryGetValue(id, out v) || v.Type != 1) break;
                id = v.Data;
            }
            int d;
            return densities.TryGetValue(id, out d) ? d : 160;
        }

        /// <summary>"attr/name" for an id of the app.</summary>
        public string NameOf(int id)
        {
            foreach (var p in names) if (p.Value == id) return p.Key;
            return null;
        }

        /// <summary>A plural bag: the item whose key is wanted.</summary>
        public string Plural(int id, int wanted)
        {
            StyleBag s;
            if (!styles.TryGetValue(id, out s)) return null;
            foreach (var p in s.Items) if (p.Key == wanted) return Text(Resolve(p.Value));
            return null;
        }

        public ResValue Resolve(ResValue v) { return v.Type == 1 ? Get(v.Data) : v; }

        public string[] Texts(int id)
        {
            ResValue[] list;
            if (!arrays.TryGetValue(id, out list)) return new string[0];
            return list.Select(v => Text(Resolve(v))).ToArray();
        }

        public int[] Numbers(int id)
        {
            ResValue[] list;
            if (!arrays.TryGetValue(id, out list)) return new int[0];
            return list.Select(v => Resolve(v).Data).ToArray();
        }

        public static string Text(ResValue v)
        {
            if (v.Type == 3) return v.Text;
            if (v.Type == 0x12) return v.Data != 0 ? "true" : "false";
            if (v.Type == 4) return BitConverter.ToSingle(BitConverter.GetBytes(v.Data), 0).ToString(CultureInfo.InvariantCulture);
            return v.Type == 0 ? "" : v.Data.ToString(CultureInfo.InvariantCulture);
        }

        static readonly double[] Radix = { 1.0 / 256, 1.0 / 32768, 1.0 / 8388608, 1.0 / 2147483648.0 };
        static readonly double[] Units = { 1, 1, 1, 160.0 / 72, 160, 160 / 25.4 };        // density 1: px, dp and sp are the same

        /// <summary>A dimension in our pixels, which are Android's dp.</summary>
        public static double Dimension(ResValue v)
        {
            if (v.Type != 5) return v.Type >= 0x10 && v.Type <= 0x1f ? v.Data : 0;
            int unit = v.Data & 15;
            return (v.Data & unchecked((int)0xffffff00)) * Radix[v.Data >> 4 & 3] * (unit < Units.Length ? Units[unit] : 1);
        }
    }
}

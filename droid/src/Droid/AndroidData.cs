// Android apps for Windows 10 Mobile. © Eliel 2026
// java.io over the app's private files and assets, and org.json.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Droid
{
    /// <summary>Any stream, reader or writer: bytes read from Data, or written to Out and handed to Commit.</summary>
    public sealed class ByteStream
    {
        public byte[] Data; public int At;
        public string Text; public int Line;            // readers: the whole text
        public MemoryStream Out; public Action<byte[]> Commit;
        public byte[] Rest() { var r = new byte[Data.Length - At]; Array.Copy(Data, At, r, 0, r.Length); At = Data.Length; return r; }
        public void Write(byte[] b) { Out.Write(b, 0, b.Length); }
        public void Flush() { if (Commit != null && Out != null) Commit(Out.ToArray()); }
    }

    public sealed class FileName { public string Path; }

    /// <summary>A JSONObject (Map, with its keys in order) or a JSONArray (List).</summary>
    public sealed class Json
    {
        public List<string> Keys; public Dictionary<string, object> Map;
        public List<object> List;
        public static Json NewObject() { return new Json { Keys = new List<string>(), Map = new Dictionary<string, object>() }; }
        public static Json NewArray() { return new Json { List = new List<object>() }; }
        public void Set(string key, object v) { if (!Map.ContainsKey(key)) Keys.Add(key); Map[key] = v; }
        public bool Remove(string key) { Keys.Remove(key); return Map.Remove(key); }
    }

    public sealed partial class Java
    {
        // ---- files ----

        ByteStream OpenWrite(string name, bool append)
        {
            var s = new ByteStream { Out = new MemoryStream(), Commit = data => { App.Host.Save(name, data); Index(name, true); } };
            byte[] old = append ? App.Host.Load(name) : null;
            if (old != null) s.Write(old);
            s.Flush();
            return s;
        }

        /// <summary>The host cannot list files, so the names under files/ are kept in one.</summary>
        void Index(string name, bool there)
        {
            if (!name.StartsWith("files/")) return;
            byte[] data = App.Host.Load("files.index");
            var all = new List<string>(data == null ? new string[0] : Encoding.UTF8.GetString(data, 0, data.Length).Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries));
            string n = name.Substring(6);
            if (all.Contains(n) == there) return;
            if (there) all.Add(n); else all.Remove(n);
            App.Host.Save("files.index", Encoding.UTF8.GetBytes(string.Join("\n", all)));
        }

        bool Delete(string name)
        {
            if (App.Host.Load(name) == null) return false;
            App.Host.Save(name, null);
            Index(name, false);
            return true;
        }

        object CreateStream(Obj o, string cls, MethodRef f, Args a)
        {
            var inner = a.Count > 0 ? a.Peer<ByteStream>(0) : null;
            var file = a.Count > 0 ? a.Peer<FileName>(0) : null;
            string path = file != null ? file.Path : a.Count > 0 && a.O[0] is string ? a.S(0) : null;
            string kind = cls.Substring(8);
            if (inner != null) { o.Peer = inner; return null; }          // a wrapper shares the stream under it
            switch (kind)
            {
                case "FileInputStream": case "FileReader":
                {
                    byte[] data = App.Host.Load(path);
                    if (data == null) throw vm.Error("java/io/FileNotFoundException", path);
                    o.Peer = new ByteStream { Data = data };
                    return null;
                }
                case "FileOutputStream": case "FileWriter": o.Peer = OpenWrite(path, a.Count > 1 && a.Z(1)); return null;
                case "PrintWriter": if (path != null) { o.Peer = OpenWrite(path, false); return null; } break;
                case "ByteArrayOutputStream": case "StringWriter": o.Peer = new ByteStream { Out = new MemoryStream() }; return null;
                case "ByteArrayInputStream": { var arr = (Arr)a.O[0]; o.Peer = new ByteStream { Data = arr.P.Skip(a.Count > 2 ? a.I(1) : 0).Take(a.Count > 2 ? a.I(2) : arr.Length).Select(p => (byte)p).ToArray() }; return null; }
                case "StringReader": o.Peer = new ByteStream { Data = Encoding.UTF8.GetBytes(a.S(0)) }; return null;
                case "IOException": o.Peer = new Thrown { Message = a.Count > 0 ? a.O[0] as string : null }; return null;
                case "FileNotFoundException": case "UnsupportedEncodingException": case "EOFException": o.Peer = new Thrown { Message = a.Count > 0 ? a.O[0] as string : null }; return null;
            }
            return Lack(f);
        }

        object OfStream(ByteStream s, MethodRef f, Args a)
        {
            switch (f.Name)
            {
                case "read":
                {
                    if (s.Data == null) return NotHere;
                    if (a.Count == 0) return s.At < s.Data.Length ? s.Data[s.At++] : -1;
                    var to = (Arr)a.O[0];
                    int at = a.Count > 2 ? a.I(1) : 0, max = a.Count > 2 ? a.I(2) : to.Length;
                    if (s.At >= s.Data.Length) return -1;
                    if (to.Type == "[C")
                    {
                        if (s.Text == null) s.Text = Encoding.UTF8.GetString(s.Data, s.At, s.Data.Length - s.At);
                        int chars = Math.Min(max, s.Text.Length - s.Line);
                        if (chars <= 0) { s.At = s.Data.Length; return -1; }
                        for (int i = 0; i < chars; i++) to.P[at + i] = s.Text[s.Line++];
                        if (s.Line >= s.Text.Length) s.At = s.Data.Length;
                        return chars;
                    }
                    int n = Math.Min(max, s.Data.Length - s.At);
                    for (int i = 0; i < n; i++) to.P[at + i] = (sbyte)s.Data[s.At++];
                    return n;
                }
                case "readLine":
                {
                    if (s.Text == null) { s.Text = Encoding.UTF8.GetString(s.Data, s.At, s.Data.Length - s.At); s.Line = 0; }
                    if (s.Line >= s.Text.Length) return null;
                    int end = s.Text.IndexOf('\n', s.Line);
                    if (end < 0) end = s.Text.Length;
                    string line = s.Text.Substring(s.Line, end - s.Line).TrimEnd('\r');
                    s.Line = end + 1;
                    return line;
                }
                case "available": return s.Data == null ? 0 : s.Data.Length - s.At;
                case "ready": return s.Data != null && s.At < s.Data.Length;
                case "skip": { long n = Math.Min(a.L(0), s.Data.Length - s.At); s.At += (int)n; return n; }
                case "write": case "append":
                {
                    if (f.Shorty[1] == 'I') s.Write(new[] { (byte)a.I(0) });
                    else if (f.Shorty[1] == 'C') s.Write(Encoding.UTF8.GetBytes(((char)a.I(0)).ToString()));
                    else
                    {
                        var arr = a.O[0] as Arr;
                        if (arr != null && arr.Type == "[B") s.Write(arr.P.Skip(a.Count > 2 ? a.I(1) : 0).Take(a.Count > 2 ? a.I(2) : arr.Length).Select(p => (byte)p).ToArray());
                        else s.Write(Encoding.UTF8.GetBytes(arr != null ? new string(arr.P.Select(p => (char)p).ToArray()) : Str(a.O[0])));
                    }
                    return f.Shorty[0] == 'V' ? null : NotHere;
                }
                case "print": case "println": s.Write(Encoding.UTF8.GetBytes((a.Count == 0 ? "" : Arg(f, a, 0)) + (f.Name == "println" ? "\n" : ""))); return null;
                case "newLine": s.Write(Encoding.UTF8.GetBytes("\n")); return null;
                case "flush": case "close": s.Flush(); return null;
                case "toByteArray": { var raw = s.Out.ToArray(); var arr = new Arr("[B", raw.Length); for (int i = 0; i < raw.Length; i++) arr.P[i] = (sbyte)raw[i]; return arr; }
                case "toString": if (s.Out == null) return NotHere; { var raw = s.Out.ToArray(); return Encoding.UTF8.GetString(raw, 0, raw.Length); }
                case "size": return (int)s.Out.Length;
            }
            return NotHere;
        }

        object OfFile(FileName file, MethodRef f, Args a)
        {
            switch (f.Name)
            {
                case "getPath": case "getAbsolutePath": case "toString": return file.Path;
                case "getName": return file.Path.Substring(file.Path.LastIndexOf('/') + 1);
                case "exists": case "isFile": return App.Host.Load(file.Path) != null;
                case "length": { var d = App.Host.Load(file.Path); return d == null ? 0L : (long)d.Length; }
                case "delete": return Delete(file.Path);
                case "mkdir": case "mkdirs": return true;
                case "isDirectory": return !file.Path.Contains(".");
                case "createNewFile": if (App.Host.Load(file.Path) != null) return false; OpenWrite(file.Path, false); return true;
            }
            return NotHere;
        }

        // ---- org.json ----

        Obj jsonNull;
        public Obj JsonNull() { return jsonNull ?? (jsonNull = New("org/json/JSONObject$Null", new Marker("null"))); }

        Exception JsonError(string message) { return vm.Error("org/json/JSONException", message); }

        object CreateJson(Obj o, string cls, MethodRef f, Args a)
        {
            bool array = cls.EndsWith("JSONArray");
            Json made = array ? Json.NewArray() : Json.NewObject();
            if (a.Count == 1 && a.O[0] is string)
            {
                int at = 0;
                var parsed = Parse(a.S(0), ref at, 0) as Obj;
                var json = parsed == null ? null : parsed.Peer as Json;
                if (json == null || (json.List != null) != array) throw JsonError("texto não é um " + cls.Substring(9));
                made = json;
            }
            else if (a.Count == 1 && a.O[0] != null)
            {
                if (array) made.List.AddRange(Items(a.O[0]));
                else { var map = a.Peer<JMap>(0); if (map != null) foreach (object k in map.Keys()) made.Set(Str(k), map.Get(k)); }
            }
            o.Peer = made;
            return null;
        }

        Obj Wrapped(Json j) { return New(j.List != null ? "org/json/JSONArray" : "org/json/JSONObject", j); }

        static void Skip(string s, ref int at)
        {
            while (at < s.Length && char.IsWhiteSpace(s[at])) at++;
        }

        object Parse(string s, ref int at, int depth)
        {
            Skip(s, ref at);
            if (at >= s.Length || depth > 100) throw JsonError("fim inesperado");
            char c = s[at];
            if (c == '{' || c == '[')
            {
                var j = c == '{' ? Json.NewObject() : Json.NewArray();
                char close = c == '{' ? '}' : ']';
                at++;
                while (true)
                {
                    Skip(s, ref at);
                    if (at >= s.Length) throw JsonError("falta " + close);
                    if (s[at] == close) { at++; return Wrapped(j); }
                    if (j.List != null) j.List.Add(Parse(s, ref at, depth + 1));
                    else
                    {
                        string key = Str(Parse(s, ref at, depth + 1));
                        Skip(s, ref at);
                        if (at >= s.Length || s[at] != ':' && s[at] != '=') throw JsonError("falta ':'");
                        at++;
                        j.Set(key, Parse(s, ref at, depth + 1));
                    }
                    Skip(s, ref at);
                    if (at < s.Length && (s[at] == ',' || s[at] == ';')) at++;
                    else if (at >= s.Length || s[at] != close) throw JsonError("falta ',' na posição " + at);
                }
            }
            if (c == '"' || c == '\'')
            {
                var b = new StringBuilder();
                for (at++; at < s.Length && s[at] != c; at++)
                {
                    if (s[at] != '\\') { b.Append(s[at]); continue; }
                    char e = s[++at];
                    if (e == 'u') { b.Append((char)int.Parse(s.Substring(at + 1, 4), NumberStyles.HexNumber)); at += 4; }
                    else b.Append(e == 'n' ? '\n' : e == 't' ? '\t' : e == 'r' ? '\r' : e == 'b' ? '\b' : e == 'f' ? '\f' : e);
                }
                if (at >= s.Length) throw JsonError("texto sem fim");
                at++;
                return b.ToString();
            }
            int start = at;
            while (at < s.Length && ",:]}=; \t\r\n".IndexOf(s[at]) < 0) at++;
            string word = s.Substring(start, at - start);
            if (word == "true") return Box.True;
            if (word == "false") return Box.False;
            if (word == "null") return JsonNull();
            long n; double d;
            if (long.TryParse(word, NumberStyles.AllowLeadingSign, Us, out n)) return n >= int.MinValue && n <= int.MaxValue ? Box.Of('I', n) : Box.Of('J', n);
            if (double.TryParse(word, NumberStyles.Float, Us, out d)) return Box.Of('D', Bits.D(d));
            if (word.Length == 0) throw JsonError("valor esperado na posição " + at);
            return word;
        }

        static void Quote(StringBuilder b, string s)
        {
            b.Append('"');
            foreach (char c in s)
            {
                if (c == '"' || c == '\\' || c == '/') b.Append('\\').Append(c);
                else if (c == '\n') b.Append("\\n");
                else if (c == '\r') b.Append("\\r");
                else if (c == '\t') b.Append("\\t");
                else if (c < ' ') b.Append("\\u").Append(((int)c).ToString("x4"));
                else b.Append(c);
            }
            b.Append('"');
        }

        void WriteValue(StringBuilder b, object v, int indent, int level)
        {
            var o = v as Obj;
            var j = o == null ? null : o.Peer as Json;
            var box = v as Box;
            if (v == null || v == jsonNull) b.Append("null");
            else if (j != null)
            {
                int n = j.List != null ? j.List.Count : j.Keys.Count;
                b.Append(j.List != null ? '[' : '{');
                for (int i = 0; i < n; i++)
                {
                    if (i > 0) b.Append(',');
                    if (indent > 0) b.Append('\n').Append(' ', indent * (level + 1));
                    if (j.List == null) { Quote(b, j.Keys[i]); b.Append(indent > 0 ? ": " : ":"); }
                    WriteValue(b, j.List != null ? j.List[i] : j.Map[j.Keys[i]], indent, level + 1);
                }
                if (indent > 0 && n > 0) b.Append('\n').Append(' ', indent * level);
                b.Append(j.List != null ? ']' : '}');
            }
            else if (box != null && box.K == 'Z') b.Append(box.V != 0 ? "true" : "false");
            else if (box != null && box.K != 'C')
            {
                if (box.K != 'D' && box.K != 'F') b.Append(box.V.ToString(Us));
                else if (box.Number == Math.Floor(box.Number) && Math.Abs(box.Number) < 1e15) b.Append(((long)box.Number).ToString(Us));
                else b.Append(Num(box.Number, box.K == 'F'));
            }
            else Quote(b, Str(v));
        }

        string WriteJson(Obj o, int indent, int level)
        {
            var b = new StringBuilder();
            WriteValue(b, o, indent, level);
            return b.ToString();
        }

        object OfJson(Obj o, Json j, MethodRef f, Args a)
        {
            bool array = j.List != null;
            string name = f.Name;
            if (name == "toString") return WriteJson(o, a.Count > 0 ? a.I(0) : 0, 0);
            if (name == "length") return array ? j.List.Count : j.Keys.Count;
            if (name.StartsWith("get") || name.StartsWith("opt"))
            {
                bool must = name[0] == 'g';
                object v = null;
                if (array) { int i = a.I(0); if (i >= 0 && i < j.List.Count) v = j.List[i]; }
                else if (a.Count > 0 && a.O[0] != null) j.Map.TryGetValue(a.S(0), out v);
                if (name == "opt") return v;
                var box = v as Box;
                var text = v as string;
                var inner = v is Obj ? ((Obj)v).Peer as Json : null;
                double d = 0;
                bool isNumber = box != null && box.K != 'Z' || text != null && double.TryParse(text, NumberStyles.Float, Us, out d);
                if (box != null && box.K != 'Z') d = box.Number;
                object fallback = null;
                switch (name.Substring(3))
                {
                    case "String": if (v != null) return Str(v == jsonNull ? "null" : v); fallback = a.Count > 1 ? a.O[1] : ""; break;
                    case "Int": if (isNumber) return (int)Bits.ToInt(d); fallback = a.Count > 1 ? a.I(1) : 0; break;
                    case "Long": if (isNumber) return box != null && box.K == 'J' ? box.V : Bits.ToLong(d); fallback = a.Count > 1 ? a.L(1) : 0L; break;
                    case "Double": if (isNumber) return d; fallback = a.Count > 1 ? a.D(1) : double.NaN; break;
                    case "Boolean":
                        if (box != null && box.K == 'Z') return box.V != 0;
                        if (text != null && (text.ToLowerInvariant() == "true" || text.ToLowerInvariant() == "false")) return text.ToLowerInvariant() == "true";
                        fallback = a.Count > 1 && a.Z(1); break;
                    case "JSONObject": if (inner != null && inner.List == null) return v; break;
                    case "JSONArray": if (inner != null && inner.List != null) return v; break;
                    default: return NotHere;
                }
                if (must) throw JsonError("sem valor para " + (array ? a.I(0).ToString() : a.S(0)));
                return fallback;
            }
            switch (name)
            {
                case "has": return j.Map.ContainsKey(a.S(0));
                case "isNull":
                {
                    object v = null;
                    if (array) { if (a.I(0) >= 0 && a.I(0) < j.List.Count) v = j.List[a.I(0)]; }
                    else j.Map.TryGetValue(a.S(0), out v);
                    return v == null || v == jsonNull;
                }
                case "put": case "accumulate": case "putOpt":
                {
                    object v = Extra(f, a, a.Count - 1);
                    var box = v as Box;
                    if (box != null && box.K == 'F') v = Box.Of('D', Bits.D((double)Bits.F(box.V)));
                    if (array)
                    {
                        if (a.Count == 1) j.List.Add(v);
                        else { while (j.List.Count <= a.I(0)) j.List.Add(JsonNull()); j.List[a.I(0)] = v; }
                    }
                    else if (v == null) j.Remove(a.S(0));
                    else j.Set(a.S(0), v);
                    return o;
                }
                case "remove":
                {
                    if (array) { object old = j.List[a.I(0)]; j.List.RemoveAt(a.I(0)); return old; }
                    object was;
                    j.Map.TryGetValue(a.S(0), out was);
                    j.Remove(a.S(0));
                    return was;
                }
                case "keys": return Iterate(j.Keys.Cast<object>().ToList(), k => j.Remove((string)k));
                case "names": if (j.Keys.Count == 0) return null; { var names = Json.NewArray(); names.List.AddRange(j.Keys); return Wrapped(names); }
                case "join": return string.Join(a.S(0), j.List.Select(v => { var b = new StringBuilder(); WriteValue(b, v, 0, 0); return b.ToString(); }));
            }
            return NotHere;
        }
    }
}

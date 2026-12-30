// APK interpreter for Windows 10 Mobile. © Eliel 2026
using System;
using System.Collections.Generic;
using System.Text;

namespace Droid
{
    /// <summary>A little-endian byte reader over one array.</summary>
    public sealed class Bytes
    {
        public readonly byte[] D;
        public int At;
        public Bytes(byte[] d, int at = 0) { D = d; At = at; }
        public int U1() { return D[At++]; }
        public int U2() { int v = D[At] | D[At + 1] << 8; At += 2; return v; }
        public int I4() { int v = D[At] | D[At + 1] << 8 | D[At + 2] << 16 | D[At + 3] << 24; At += 4; return v; }
        public int Uleb()
        {
            int v = 0, shift = 0, b;
            do { b = D[At++]; v |= (b & 127) << shift; shift += 7; } while ((b & 128) != 0 && shift < 35);
            return v;
        }
        public int Sleb()
        {
            int v = 0, shift = 0, b;
            do { b = D[At++]; v |= (b & 127) << shift; shift += 7; } while ((b & 128) != 0 && shift < 35);
            return shift < 32 && (b & 64) != 0 ? v | -1 << shift : v;
        }
    }

    public sealed class Try { public int Start, End, CatchAll = -1; public string[] Types; public int[] At; }

    public sealed class RegFrame { public long[] R; public object[] O; }

    public sealed class Method
    {
        public string Class, Name, Shorty, Sig;     // Sig: name(params)return, the key for overriding
        public int Access, Registers, Ins;
        public ushort[] Code;                       // null: abstract or native
        public Try[] Tries;
        public MethodRef[] Refs;
        public readonly Stack<RegFrame> Free = new Stack<RegFrame>();    // register arrays kept for the next call
        public Dex Dex;
        public Cls Owner;
        public bool Static { get { return (Access & 8) != 0; } }
    }

    public sealed class MethodRef { public string Class, Name, Sig, Shorty; public Method Direct; public Cls Owner; }
    public sealed class FieldRef { public string Class, Name, Type, Key; public Cls Owner; public int Slot = -1; }

    public sealed class ClassDef
    {
        public string Name, Super;
        public int Access;
        public string[] Interfaces;
        public List<FieldRef> Statics = new List<FieldRef>(), Fields = new List<FieldRef>();
        public List<Method> Methods = new List<Method>();
        public List<object> StaticValues = new List<object>();
    }

    /// <summary>One classes.dex: its tables, and its classes ready to run. Class names are like "java/lang/String", arrays "[I".</summary>
    public sealed class Dex
    {
        public readonly string[] Strings, Types;
        public readonly MethodRef[] Methods;
        public readonly FieldRef[] Fields;
        public readonly List<ClassDef> Classes = new List<ClassDef>();
        readonly byte[] d;

        // one copy of each string, as Java's literals are (String.Intern is not in the phone's .NET)
        static readonly Dictionary<string, string> interned = new Dictionary<string, string>();
        static string Intern(string s)
        {
            lock (interned)
            {
                string found;
                if (!interned.TryGetValue(s, out found)) interned[s] = found = s;
                return found;
            }
        }

        public Dex(byte[] data)
        {
            d = data;
            if (d.Length < 112 || d[0] != 'd' || d[1] != 'e' || d[2] != 'x') throw new FormatException("não é um arquivo DEX");
            var h = new Bytes(d, 56);
            int strings = h.I4(), stringsAt = h.I4(), types = h.I4(), typesAt = h.I4(), protos = h.I4(), protosAt = h.I4();
            int fields = h.I4(), fieldsAt = h.I4(), methods = h.I4(), methodsAt = h.I4(), classes = h.I4(), classesAt = h.I4();
            Strings = new string[strings];
            for (int i = 0; i < strings; i++) Strings[i] = Intern(Mutf8(new Bytes(d, stringsAt + 4 * i).I4()));
            Types = new string[types];
            for (int i = 0; i < types; i++) Types[i] = Plain(Strings[new Bytes(d, typesAt + 4 * i).I4()]);
            var sigs = new string[protos];
            var shorties = new string[protos];
            for (int i = 0; i < protos; i++)
            {
                var b = new Bytes(d, protosAt + 12 * i);
                shorties[i] = Strings[b.I4()];
                string back = Types[b.I4()];
                sigs[i] = "(" + string.Join(",", TypeList(b.I4())) + ")" + back;
            }
            Fields = new FieldRef[fields];
            for (int i = 0; i < fields; i++)
            {
                var b = new Bytes(d, fieldsAt + 8 * i);
                Fields[i] = new FieldRef { Class = Types[b.U2()], Type = Types[b.U2()], Name = Strings[b.I4()] };
                Fields[i].Key = Fields[i].Name + ":" + Fields[i].Type;
            }
            Methods = new MethodRef[methods];
            for (int i = 0; i < methods; i++)
            {
                var b = new Bytes(d, methodsAt + 8 * i);
                string cls = Types[b.U2()];
                int proto = b.U2();
                string name = Strings[b.I4()];
                Methods[i] = new MethodRef { Class = cls, Name = name, Sig = Intern(name + sigs[proto]), Shorty = shorties[proto] };
            }
            for (int i = 0; i < classes; i++) Classes.Add(ReadClass(classesAt + 32 * i));
        }

        static string Plain(string t) { return t.Length > 1 && t[0] == 'L' ? Intern(t.Substring(1, t.Length - 2)) : t; }

        string Mutf8(int at)
        {
            var b = new Bytes(d, at);
            int n = b.Uleb();
            var s = new StringBuilder(n);
            for (int i = 0; i < n; i++)
            {
                int c = b.U1();
                if (c >= 0xE0) { int c2 = b.U1(), c3 = b.U1(); c = (c & 15) << 12 | (c2 & 63) << 6 | c3 & 63; }
                else if (c >= 0xC0) c = (c & 31) << 6 | b.U1() & 63;
                s.Append((char)c);
            }
            return s.ToString();
        }

        string[] TypeList(int at)
        {
            if (at == 0) return new string[0];
            var b = new Bytes(d, at);
            var list = new string[b.I4()];
            for (int i = 0; i < list.Length; i++) list[i] = Types[b.U2()];
            return list;
        }

        ClassDef ReadClass(int at)
        {
            var b = new Bytes(d, at);
            var c = new ClassDef { Name = Types[b.I4()], Access = b.I4() };
            int super = b.I4();
            c.Super = super == -1 ? null : Types[super];
            c.Interfaces = TypeList(b.I4());
            b.I4(); b.I4();
            int data = b.I4(), values = b.I4();
            if (data != 0)
            {
                b = new Bytes(d, data);
                int statics = b.Uleb(), instance = b.Uleb(), direct = b.Uleb(), virt = b.Uleb();
                ReadFields(b, statics, c.Statics);
                ReadFields(b, instance, c.Fields);
                ReadMethods(b, direct, c);
                ReadMethods(b, virt, c);
            }
            if (values != 0)
            {
                b = new Bytes(d, values);
                for (int n = b.Uleb(); n > 0; n--) c.StaticValues.Add(Value(b));
            }
            return c;
        }

        void ReadFields(Bytes b, int n, List<FieldRef> to)
        {
            for (int id = 0; n > 0; n--) { id += b.Uleb(); b.Uleb(); to.Add(Fields[id]); }
        }

        void ReadMethods(Bytes b, int n, ClassDef c)
        {
            for (int id = 0; n > 0; n--)
            {
                id += b.Uleb();
                MethodRef r = Methods[id];
                var m = new Method { Class = c.Name, Name = r.Name, Sig = r.Sig, Shorty = r.Shorty, Access = b.Uleb(), Dex = this, Refs = Methods };
                int code = b.Uleb();
                if (code != 0) ReadCode(m, code);
                c.Methods.Add(m);
            }
        }

        void ReadCode(Method m, int at)
        {
            var b = new Bytes(d, at);
            m.Registers = b.U2(); m.Ins = b.U2(); b.U2();
            int tries = b.U2(); b.I4();
            m.Code = new ushort[b.I4()];
            for (int i = 0; i < m.Code.Length; i++) m.Code[i] = (ushort)b.U2();
            m.Tries = new Try[tries];
            if (tries == 0) return;
            if ((m.Code.Length & 1) != 0) b.U2();
            int list = b.At + 8 * tries;
            for (int i = 0; i < tries; i++)
            {
                int start = b.I4(), count = b.U2(), off = b.U2();
                var h = new Bytes(d, list + off);
                int n = h.Sleb(), abs = Math.Abs(n);
                var t = new Try { Start = start, End = start + count, Types = new string[abs], At = new int[abs] };
                for (int k = 0; k < abs; k++) { t.Types[k] = Types[h.Uleb()]; t.At[k] = h.Uleb(); }
                if (n <= 0) t.CatchAll = h.Uleb();
                m.Tries[i] = t;
            }
        }

        /// <summary>An encoded constant: a long (numbers and bits), a string, or null.</summary>
        object Value(Bytes b)
        {
            int head = b.U1(), type = head & 31, arg = head >> 5;
            if (type == 0x1e) return null;
            if (type == 0x1f) return (long)arg;
            if (type == 0x1c) { for (int n = b.Uleb(); n > 0; n--) Value(b); return null; }
            if (type == 0x1d) { b.Uleb(); for (int n = b.Uleb(); n > 0; n--) { b.Uleb(); Value(b); } return null; }
            long v = 0;
            for (int i = 0; i <= arg; i++) v |= (long)b.U1() << 8 * i;
            int bits = 8 * (arg + 1);
            if (type == 0x10) return (long)(int)(v << 32 - bits);           // float: filled from the right
            if (type == 0x11) return v << 64 - bits;                        // double
            if (type == 0x17) return Strings[(int)v];
            if (type == 0x00 || type == 0x02 || type == 0x04 || type == 0x06) return v << 64 - bits >> 64 - bits;
            return type == 0x03 ? (object)v : null;                         // char; types and methods are not used here
        }
    }
}

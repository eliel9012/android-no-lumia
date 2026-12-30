// Android apps for Windows 10 Mobile. © Eliel 2026
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Droid
{
    /// <summary>A class: from the app (Def set) or one of Android's and Java's, which only has a name and a parent.</summary>
    public sealed class Cls
    {
        public string Name;
        public Cls Super;
        public ClassDef Def;
        public readonly Dictionary<string, Method> Methods = new Dictionary<string, Method>();
        public readonly Dictionary<string, Method> Found = new Dictionary<string, Method>();      // lookup cache; null: not in the app
        public readonly Dictionary<string, int> Slots = new Dictionary<string, int>();            // own instance fields
        public readonly Dictionary<string, int> StaticSlots = new Dictionary<string, int>();
        public int FieldCount;
        public long[] SP; public object[] SO;
        public bool Ready;
        public override string ToString() { return Name; }
    }

    /// <summary>An object. Peer is what stands behind one of Android's or Java's classes: a List, a View...</summary>
    public sealed class Obj
    {
        public readonly Cls C;
        public object Peer;
        public readonly long[] P; public readonly object[] O;
        public Obj(Cls c, object peer = null)
        {
            C = c; Peer = peer;
            if (c.FieldCount > 0) { P = new long[c.FieldCount]; O = new object[c.FieldCount]; }
        }
    }

    public sealed class NegativeSize : Exception { public NegativeSize(int n) : base(n.ToString()) { } }

    public sealed class Arr
    {
        public readonly string Type;            // like "[I" or "[Ljava/lang/String;" without the L and ;
        public readonly long[] P; public readonly object[] O;
        public readonly int Length;
        public Arr(string type, int n)
        {
            if (n < 0) throw new NegativeSize(n);
            Type = type; Length = n;
            if (type.Length == 2 && type[1] != '[') P = new long[n]; else O = new object[n];
        }
    }

    /// <summary>Integer, Long, Double... K is the type's letter; floats and doubles hold their bits.</summary>
    public sealed class Box
    {
        public readonly char K; public readonly long V;
        public Box(char k, long v) { K = k; V = v; }
        static readonly Box[] small = new Box[256];
        public static readonly Box True = new Box('Z', 1), False = new Box('Z', 0);
        public static Box Of(char k, long v)
        {
            if (k == 'Z') return v != 0 ? True : False;
            if (k != 'I' || v < -128 || v > 127) return new Box(k, v);
            return small[v + 128] ?? (small[v + 128] = new Box(k, v));
        }
        public static Box From(object v)
        {
            if (v is int) return Of('I', (int)v);
            if (v is bool) return (bool)v ? True : False;
            if (v is long) return Of('J', (long)v);
            if (v is char) return Of('C', (char)v);
            if (v is float) return Of('F', Bits.F((float)v));
            return Of('D', Bits.D((double)v));
        }
        public double Number { get { return K == 'D' ? Bits.D(V) : K == 'F' ? Bits.F(V) : V; } }
        public override bool Equals(object o) { var b = o as Box; return b != null && b.K == K && b.V == V; }
        public override int GetHashCode() { return K == 'Z' ? (V != 0 ? 1231 : 1237) : (int)(V ^ (long)((ulong)V >> 32) * (K == 'J' || K == 'D' ? 1 : 0)); }
    }

    public static class Bits
    {
        [StructLayout(LayoutKind.Explicit)]
        struct Both { [FieldOffset(0)] public int I; [FieldOffset(0)] public float F; }
        public static float F(long v) { var b = new Both(); b.I = (int)v; return b.F; }
        public static long F(float v) { var b = new Both(); b.F = v; return b.I; }
        public static double D(long v) { return BitConverter.Int64BitsToDouble(v); }
        public static long D(double v) { return BitConverter.DoubleToInt64Bits(v); }
        // Java clamps where C# leaves the result undefined
        public static long ToInt(double v) { return double.IsNaN(v) ? 0 : v >= int.MaxValue ? int.MaxValue : v <= int.MinValue ? int.MinValue : (int)v; }
        public static long ToLong(double v) { return double.IsNaN(v) ? 0 : v >= long.MaxValue ? long.MaxValue : v <= long.MinValue ? long.MinValue : (long)v; }
    }

    /// <summary>A Java exception on its way up.</summary>
    public sealed class JavaThrow : Exception
    {
        public readonly Obj Ex;
        public JavaThrow(Obj ex, string message) : base(message) { Ex = ex; }
    }

    /// <summary>The app ran for too long without returning; no Java handler may catch it.</summary>
    public sealed class Stopped : Exception { public Stopped() : base("o app demorou demais e foi interrompido") { } }

    /// <summary>The arguments of a call to one of Android's methods, without "this".</summary>
    public sealed class Args
    {
        public long[] P; public object[] O; public Java J;
        public int Count { get { return P.Length; } }
        public int I(int i) { return (int)P[i]; }
        public long L(int i) { return P[i]; }
        public bool Z(int i) { return P[i] != 0; }
        public float F(int i) { return Bits.F(P[i]); }
        public double D(int i) { return Bits.D(P[i]); }
        public string S(int i) { return O[i] == null ? null : J.Str(O[i]); }
        public Obj Ob(int i) { return O[i] as Obj; }
        public T Peer<T>(int i) where T : class { var o = O[i] as Obj; return o == null ? null : o.Peer as T; }
    }

    /// <summary>The Dalvik interpreter. A register is a pair: a number in r[] and an object in o[]; null is both empty.</summary>
    public sealed class Vm
    {
        const int MaxDepth = 220;               // the phone's UI thread has a small stack
        public int LimitMs = 10000;
        public readonly Dictionary<string, Cls> Classes = new Dictionary<string, Cls>();
        readonly Dictionary<string, ClassDef> defs = new Dictionary<string, ClassDef>();
        public readonly Java J;
        public long RP; public object RO;       // the last call's result
        int depth, fuel;
        readonly int[] idx = new int[5];        // the registers of the call being made; copied before anything else runs
        #if DROID_COUNT
        public long Steps;
#endif
        readonly Stopwatch clock = new Stopwatch();

        public Vm(IEnumerable<Dex> dexes)
        {
            foreach (Dex d in dexes) foreach (ClassDef c in d.Classes) if (!Java.Replaced(c.Name) && !defs.ContainsKey(c.Name)) defs[c.Name] = c;
            J = new Java(this);
        }

        public bool InApp(string name) { return defs.ContainsKey(name); }

        public Cls Class(string name)
        {
            Cls c;
            if (Classes.TryGetValue(name, out c)) return c;
            c = new Cls { Name = name };
            ClassDef def;
            if (defs.TryGetValue(name, out def))
            {
                c.Def = def;
                c.Super = Class(def.Super ?? "java/lang/Object");
                c.FieldCount = c.Super.FieldCount;
                foreach (FieldRef f in def.Fields) c.Slots[f.Key] = c.FieldCount++;
                foreach (FieldRef f in def.Statics) c.StaticSlots[f.Key] = c.StaticSlots.Count;
                c.SP = new long[def.Statics.Count]; c.SO = new object[def.Statics.Count];
                foreach (Method m in def.Methods) { m.Owner = c; c.Methods[m.Sig] = m; }
            }
            else
            {
                string parent = Java.ParentOf(name);
                c.Super = parent == null ? null : Class(parent);
                c.Ready = true;
            }
            return Classes[name] = c;
        }

        public void Init(Cls c)
        {
            if (c.Ready) return;
            c.Ready = true;
            if (c.Super != null) Init(c.Super);
            for (int i = 0; i < c.Def.StaticValues.Count && i < c.SP.Length; i++)
            {
                object v = c.Def.StaticValues[i];
                if (v is long) c.SP[i] = (long)v; else c.SO[i] = v;
            }
            Method m;
            if (c.Methods.TryGetValue("<clinit>()V", out m)) Exec(m, new long[m.Registers], new object[m.Registers]);
        }

        /// <summary>The app's method for a signature, looking up the parents and then the interfaces' defaults.</summary>
        public Method Find(Cls c, string sig)
        {
            Method m;
            if (c.Found.TryGetValue(sig, out m)) return m;
            for (Cls k = c; k != null && m == null; k = k.Super) k.Methods.TryGetValue(sig, out m);
            if (m == null || m.Code == null) m = Default(c, sig) ?? m;
            return c.Found[sig] = m;
        }

        Method Default(Cls c, string sig)
        {
            for (Cls k = c; k != null; k = k.Super)
                if (k.Def != null)
                    foreach (string name in k.Def.Interfaces)
                    {
                        Cls i = Class(name);
                        Method m;
                        if (i.Methods.TryGetValue(sig, out m) && m.Code != null) return m;
                        if (i.Def != null && (m = Default(i, sig)) != null) return m;
                    }
            return null;
        }

        public bool Is(Cls c, string name)
        {
            if (name == "java/lang/Object") return true;
            for (Cls k = c; k != null; k = k.Super)
            {
                if (k.Name == name) return true;
                if (k.Def != null) { foreach (string i in k.Def.Interfaces) if (Is(Class(i), name)) return true; }
                else if (Java.Implements(k.Name, name)) return true;
            }
            return false;
        }

        public bool InstanceOf(object v, string name)
        {
            if (v == null) return false;
            var a = v as Arr;
            if (a != null) return name == "java/lang/Object" || name == a.Type || name[0] == '[' && a.O != null && name.Length > 2 && a.Type.Length > 2;
            return Is(J.ClassOf(v), name);
        }

        // ---- calls from Android's side into the app ----

        /// <summary>Starts a call from outside: gives it a fresh time limit.</summary>
        public void Enter(Action work)
        {
            bool outer = depth == 0;
            if (outer) { fuel = 20000; clock.Restart(); }
            work();
        }

        /// <summary>Calls a method on an object if the app has it. Arguments: int, long, bool, float, double or objects.</summary>
        public bool Call(object self, string sig, params object[] args)
        {
            var obj = self as Obj;
            Method m = obj == null ? null : Find(obj.C, sig);
            if (m == null || m.Code == null) return false;
            Run(m, self, args);
            return true;
        }

        public void Run(Method m, object self, params object[] args)
        {
            if (m.Static) Init(m.Owner);
            var r = new long[m.Registers]; var o = new object[m.Registers];
            int at = m.Registers - m.Ins;
            if (!m.Static) o[at++] = self;
            for (int i = 0; i < args.Length; i++)
            {
                Put(args[i], m.Shorty[i + 1], out r[at], out o[at]);
                at += m.Shorty[i + 1] == 'J' || m.Shorty[i + 1] == 'D' ? 2 : 1;
            }
            Enter(() => Exec(m, r, o));
        }

        /// <summary>Turns a C# value into a register of the type the letter says.</summary>
        static void Put(object v, char type, out long p, out object o)
        {
            p = 0; o = null;
            if (type == 'L') { o = v is int || v is bool || v is long || v is char || v is float || v is double ? Box.From(v) : v; return; }
            if (v == null) return;
            if (v is int) p = (int)v; else if (v is bool) p = (bool)v ? 1 : 0; else if (v is long) p = (long)v;
            else if (v is char) p = (char)v; else if (v is float) p = Bits.F((float)v); else if (v is double) p = Bits.D((double)v);
            if (type == 'F' && v is double) p = Bits.F((float)(double)v);
            if (type == 'F' && v is int) p = Bits.F((float)(int)v);
            if (type == 'D' && v is int) p = Bits.D((double)(int)v);
            if (type == 'D' && v is float) p = Bits.D((double)(float)v);
        }

        public Exception Error(string cls, string message = null)
        {
            var ex = new Obj(Class(cls), new Thrown { Message = message });
            return new JavaThrow(ex, cls.Substring(cls.LastIndexOf('/') + 1) + (message == null ? "" : ": " + message));
        }

        JavaThrow Translate(Exception e)
        {
            var j = e as JavaThrow;
            if (j != null) return j;
            string name = e is NegativeSize ? "NegativeArraySizeException" : e is NullReferenceException ? "NullPointerException" : e is IndexOutOfRangeException ? "ArrayIndexOutOfBoundsException"
                : e is InvalidCastException ? "ClassCastException" : e is DivideByZeroException ? "ArithmeticException"
                : e is ArgumentOutOfRangeException ? "IndexOutOfBoundsException" : e is OutOfMemoryException ? "OutOfMemoryError"
                : e is FormatException || e is OverflowException ? "NumberFormatException" : "RuntimeException";
            return (JavaThrow)Error("java/lang/" + name, name == "ArithmeticException" ? "divide by zero" : name == "NullPointerException" ? null : e.Message);
        }

        int Handler(Method m, int pc, Obj ex)
        {
            foreach (Try t in m.Tries)
            {
                if (pc < t.Start || pc >= t.End) continue;
                for (int i = 0; i < t.Types.Length; i++) if (Is(ex.C, t.Types[i])) return t.At[i];
                if (t.CatchAll >= 0) return t.CatchAll;
            }
            return -1;
        }

        void Tick()
        {
            fuel = 20000;
            if (clock.ElapsedMilliseconds > LimitMs) throw new Stopped();
        }

        static Arr A(object o) { return (Arr)o; }

        static int Div(int a, int b) { return b == -1 ? unchecked(-a) : a / b; }        // C# throws on MinValue / -1
        static int Rem(int a, int b) { return b == -1 ? 0 : a % b; }
        static long Div(long a, long b) { return b == -1 ? unchecked(-a) : a / b; }
        static long Rem(long a, long b) { return b == -1 ? 0 : a % b; }

        static int Slot(FieldRef f, Vm vm, bool isStatic)
        {
            if (f.Slot != -1) return f.Slot;
            for (Cls c = vm.Class(f.Class); c != null; c = c.Super)
            {
                int s;
                if ((isStatic ? c.StaticSlots : c.Slots).TryGetValue(f.Key, out s)) { f.Owner = c; return f.Slot = s; }
                if (isStatic && c.Def != null)
                    foreach (string i in c.Def.Interfaces)
                        if (vm.Class(i).StaticSlots.TryGetValue(f.Key, out s)) { f.Owner = vm.Class(i); return f.Slot = s; }
            }
            return f.Slot = -2;                 // one of Android's fields
        }

        void Get(FieldRef f, object self, out long p, out object o)
        {
            int s = Slot(f, this, self == null);
            if (s >= 0) { var x = (Obj)self; p = x.P[s]; o = x.O[s]; return; }
            Put(J.Field(f, self), Letter(f.Type), out p, out o);
        }

        static char Letter(string type) { return type.Length == 1 ? type[0] : 'L'; }

        // ---- the interpreter ----

        void Exec(Method m, long[] r, object[] o)
        {
            if (m.Code == null) throw Error("java/lang/AbstractMethodError", m.Class + "." + m.Name);
            if (++depth > MaxDepth) { depth--; throw Error("java/lang/StackOverflowError"); }
            int pc = 0;
            Obj caught = null;
            try
            {
                while (true)
                {
                    try { Loop(m, r, o, ref pc, caught); return; }
                    catch (Exception e) when (!(e is Stopped))
                    {
                        JavaThrow j = Translate(e);
                        int to = m.Tries.Length == 0 ? -1 : Handler(m, pc, j.Ex);
                        if (to < 0) { if (e == j) throw; throw j; }
                        caught = j.Ex; pc = to;
                    }
                }
            }
            finally { depth--; }
        }

        void Loop(Method m, long[] r, object[] o, ref int at, Obj caught)
        {
            ushort[] c = m.Code;
            Dex dex = m.Dex;
            int pc = at;
            while (true)
            {
                at = pc;
#if DROID_COUNT
                Steps++;
#endif
                int w = c[pc], op = w & 255, a = w >> 8, x = a & 15, y = a >> 4;
                switch (op)
                {
                    case 0x00: pc++; break;
                    case 0x01: case 0x04: case 0x07: r[x] = r[y]; o[x] = o[y]; pc++; break;
                    case 0x02: case 0x05: case 0x08: r[a] = r[c[pc + 1]]; o[a] = o[c[pc + 1]]; pc += 2; break;
                    case 0x03: case 0x06: case 0x09: r[c[pc + 1]] = r[c[pc + 2]]; o[c[pc + 1]] = o[c[pc + 2]]; pc += 3; break;
                    case 0x0a: case 0x0b: r[a] = RP; o[a] = null; pc++; break;
                    case 0x0c: r[a] = 0; o[a] = RO; RO = null; pc++; break;
                    case 0x0d: r[a] = 0; o[a] = caught; pc++; break;
                    case 0x0e: RP = 0; RO = null; return;
                    case 0x0f: case 0x10: RP = r[a]; RO = null; return;
                    case 0x11: RP = 0; RO = o[a]; return;

                    case 0x12: r[x] = (sbyte)(y << 4) >> 4; o[x] = null; pc++; break;
                    case 0x13: case 0x16: r[a] = (short)c[pc + 1]; o[a] = null; pc += 2; break;
                    case 0x14: case 0x17: r[a] = Int(c, pc + 1); o[a] = null; pc += 3; break;
                    case 0x15: r[a] = c[pc + 1] << 16; o[a] = null; pc += 2; break;
                    case 0x18: r[a] = (long)(uint)Int(c, pc + 1) | (long)Int(c, pc + 3) << 32; o[a] = null; pc += 5; break;
                    case 0x19: r[a] = (long)c[pc + 1] << 48; o[a] = null; pc += 2; break;
                    case 0x1a: r[a] = 0; o[a] = dex.Strings[c[pc + 1]]; pc += 2; break;
                    case 0x1b: r[a] = 0; o[a] = dex.Strings[Int(c, pc + 1)]; pc += 3; break;
                    case 0x1c: r[a] = 0; o[a] = Class(dex.Types[c[pc + 1]]); pc += 2; break;
                    case 0x1d: case 0x1e: if (o[a] == null) throw new NullReferenceException(); pc++; break;      // one thread: a monitor is free
                    case 0x1f:
                        if (o[a] != null && !InstanceOf(o[a], dex.Types[c[pc + 1]])) throw new InvalidCastException(J.ClassOf(o[a]) + " não é " + dex.Types[c[pc + 1]]);
                        pc += 2; break;
                    case 0x20: r[x] = InstanceOf(o[y], dex.Types[c[pc + 1]]) ? 1 : 0; o[x] = null; pc += 2; break;
                    case 0x21: r[x] = A(o[y]).Length; o[x] = null; pc++; break;
                    case 0x22: { Cls k = Class(dex.Types[c[pc + 1]]); Init(k); r[a] = 0; o[a] = new Obj(k); pc += 2; break; }
                    case 0x23: { int n = (int)r[y]; r[x] = 0; o[x] = new Arr(dex.Types[c[pc + 1]], n); pc += 2; break; }
                    case 0x24: case 0x25:
                    {
                        var made = new Arr(dex.Types[c[pc + 1]], op == 0x24 ? y : a);
                        for (int i = 0; i < made.Length; i++)
                        {
                            int from = op == 0x25 ? c[pc + 2] + i : i == 4 ? x : c[pc + 2] >> 4 * i & 15;
                            if (made.P != null) made.P[i] = r[from]; else made.O[i] = o[from];
                        }
                        RO = made; RP = 0; pc += 3; break;
                    }
                    case 0x26: Fill(A(o[a]), c, pc + Int(c, pc + 1)); pc += 3; break;
                    case 0x27: { var ex = (Obj)o[a]; if (ex == null) throw new NullReferenceException(); throw new JavaThrow(ex, J.Describe(ex)); }
                    case 0x28: pc += (sbyte)a; if ((sbyte)a < 0 && --fuel < 0) Tick(); break;
                    case 0x29: pc += (short)c[pc + 1]; if ((short)c[at + 1] < 0 && --fuel < 0) Tick(); break;
                    case 0x2a: pc += Int(c, pc + 1); if (pc <= at && --fuel < 0) Tick(); break;
                    case 0x2b: case 0x2c: pc += Switch(c, pc + Int(c, pc + 1), (int)r[a]); break;

                    case 0x2d: { float p = Bits.F(r[c[pc + 1] & 255]), q = Bits.F(r[c[pc + 1] >> 8]); r[a] = p > q ? 1 : p == q ? 0 : -1; o[a] = null; pc += 2; break; }
                    case 0x2e: { float p = Bits.F(r[c[pc + 1] & 255]), q = Bits.F(r[c[pc + 1] >> 8]); r[a] = p < q ? -1 : p == q ? 0 : 1; o[a] = null; pc += 2; break; }
                    case 0x2f: { double p = Bits.D(r[c[pc + 1] & 255]), q = Bits.D(r[c[pc + 1] >> 8]); r[a] = p > q ? 1 : p == q ? 0 : -1; o[a] = null; pc += 2; break; }
                    case 0x30: { double p = Bits.D(r[c[pc + 1] & 255]), q = Bits.D(r[c[pc + 1] >> 8]); r[a] = p < q ? -1 : p == q ? 0 : 1; o[a] = null; pc += 2; break; }
                    case 0x31: { long p = r[c[pc + 1] & 255], q = r[c[pc + 1] >> 8]; r[a] = p < q ? -1 : p == q ? 0 : 1; o[a] = null; pc += 2; break; }

                    case 0x32: case 0x33: case 0x34: case 0x35: case 0x36: case 0x37:
                    {
                        bool yes;
                        switch (op)
                        {
                            case 0x32: yes = r[x] == r[y] && ReferenceEquals(o[x], o[y]); break;
                            case 0x33: yes = r[x] != r[y] || !ReferenceEquals(o[x], o[y]); break;
                            case 0x34: yes = r[x] < r[y]; break;
                            case 0x35: yes = r[x] >= r[y]; break;
                            case 0x36: yes = r[x] > r[y]; break;
                            default: yes = r[x] <= r[y]; break;
                        }
                        pc += yes ? (short)c[pc + 1] : 2;
                        if (pc <= at && --fuel < 0) Tick();
                        break;
                    }
                    case 0x38: case 0x39: case 0x3a: case 0x3b: case 0x3c: case 0x3d:
                    {
                        bool yes;
                        switch (op)
                        {
                            case 0x38: yes = r[a] == 0 && o[a] == null; break;
                            case 0x39: yes = r[a] != 0 || o[a] != null; break;
                            case 0x3a: yes = r[a] < 0; break;
                            case 0x3b: yes = r[a] >= 0; break;
                            case 0x3c: yes = r[a] > 0; break;
                            default: yes = r[a] <= 0; break;
                        }
                        pc += yes ? (short)c[pc + 1] : 2;
                        if (pc <= at && --fuel < 0) Tick();
                        break;
                    }

                    case 0x44: case 0x45: case 0x47: case 0x48: case 0x49: case 0x4a:
                        r[a] = A(o[c[pc + 1] & 255]).P[(int)r[c[pc + 1] >> 8]]; o[a] = null; pc += 2; break;
                    case 0x46: { object v = A(o[c[pc + 1] & 255]).O[(int)r[c[pc + 1] >> 8]]; r[a] = 0; o[a] = v; pc += 2; break; }
                    case 0x4b: case 0x4c: case 0x4e: case 0x4f: case 0x50: case 0x51:
                        A(o[c[pc + 1] & 255]).P[(int)r[c[pc + 1] >> 8]] = r[a]; pc += 2; break;
                    case 0x4d: A(o[c[pc + 1] & 255]).O[(int)r[c[pc + 1] >> 8]] = o[a]; pc += 2; break;

                    case 0x52: case 0x53: case 0x54: case 0x55: case 0x56: case 0x57: case 0x58:
                    {
                        FieldRef f = dex.Fields[c[pc + 1]];
                        var self = (Obj)o[y];
                        if (self == null) throw new NullReferenceException();
                        int s = f.Slot >= 0 ? f.Slot : Slot(f, this, false);
                        if (s >= 0) { r[x] = self.P[s]; o[x] = self.O[s]; }
                        else { long p; object v; Put(J.Field(f, self), Letter(f.Type), out p, out v); r[x] = p; o[x] = v; }
                        pc += 2; break;
                    }
                    case 0x59: case 0x5a: case 0x5b: case 0x5c: case 0x5d: case 0x5e: case 0x5f:
                    {
                        FieldRef f = dex.Fields[c[pc + 1]];
                        var self = (Obj)o[y];
                        if (self == null) throw new NullReferenceException();
                        int s = f.Slot >= 0 ? f.Slot : Slot(f, this, false);
                        if (s >= 0) { self.P[s] = r[x]; self.O[s] = o[x]; } else J.SetField(f, self, r[x], o[x]);
                        pc += 2; break;
                    }
                    case 0x60: case 0x61: case 0x62: case 0x63: case 0x64: case 0x65: case 0x66:
                    {
                        FieldRef f = dex.Fields[c[pc + 1]];
                        int s = Slot(f, this, true);
                        if (s >= 0) { if (!f.Owner.Ready) Init(f.Owner); r[a] = f.Owner.SP[s]; o[a] = f.Owner.SO[s]; }
                        else { long p; object v; Put(J.Field(f, null), Letter(f.Type), out p, out v); r[a] = p; o[a] = v; }
                        pc += 2; break;
                    }
                    case 0x67: case 0x68: case 0x69: case 0x6a: case 0x6b: case 0x6c: case 0x6d:
                    {
                        FieldRef f = dex.Fields[c[pc + 1]];
                        int s = Slot(f, this, true);
                        if (s >= 0) { if (!f.Owner.Ready) Init(f.Owner); f.Owner.SP[s] = r[a]; f.Owner.SO[s] = o[a]; }
                        pc += 2; break;
                    }

                    case 0x6e: case 0x6f: case 0x70: case 0x71: case 0x72:
                    {
                        int regs = c[pc + 2];
                        idx[0] = regs & 15; idx[1] = regs >> 4 & 15; idx[2] = regs >> 8 & 15; idx[3] = regs >> 12; idx[4] = x;
                        Invoke(op - 0x6e, m, dex.Methods[c[pc + 1]], r, o, idx, 0, y);
                        pc += 3; break;
                    }
                    case 0x74: case 0x75: case 0x76: case 0x77: case 0x78:
                        Invoke(op - 0x74, m, dex.Methods[c[pc + 1]], r, o, null, c[pc + 2], a);
                        pc += 3; break;

                    case 0x7b: r[x] = -(int)r[y]; o[x] = null; pc++; break;
                    case 0x7c: r[x] = ~(int)r[y]; o[x] = null; pc++; break;
                    case 0x7d: r[x] = -r[y]; o[x] = null; pc++; break;
                    case 0x7e: r[x] = ~r[y]; o[x] = null; pc++; break;
                    case 0x7f: r[x] = Bits.F(-Bits.F(r[y])); o[x] = null; pc++; break;
                    case 0x80: r[x] = Bits.D(-Bits.D(r[y])); o[x] = null; pc++; break;
                    case 0x81: r[x] = r[y]; o[x] = null; pc++; break;
                    case 0x82: r[x] = Bits.F((float)(int)r[y]); o[x] = null; pc++; break;
                    case 0x83: r[x] = Bits.D((double)(int)r[y]); o[x] = null; pc++; break;
                    case 0x84: r[x] = (int)r[y]; o[x] = null; pc++; break;
                    case 0x85: r[x] = Bits.F((float)r[y]); o[x] = null; pc++; break;
                    case 0x86: r[x] = Bits.D((double)r[y]); o[x] = null; pc++; break;
                    case 0x87: r[x] = Bits.ToInt(Bits.F(r[y])); o[x] = null; pc++; break;
                    case 0x88: r[x] = Bits.ToLong(Bits.F(r[y])); o[x] = null; pc++; break;
                    case 0x89: r[x] = Bits.D((double)Bits.F(r[y])); o[x] = null; pc++; break;
                    case 0x8a: r[x] = Bits.ToInt(Bits.D(r[y])); o[x] = null; pc++; break;
                    case 0x8b: r[x] = Bits.ToLong(Bits.D(r[y])); o[x] = null; pc++; break;
                    case 0x8c: r[x] = Bits.F((float)Bits.D(r[y])); o[x] = null; pc++; break;
                    case 0x8d: r[x] = (sbyte)r[y]; o[x] = null; pc++; break;
                    case 0x8e: r[x] = (char)r[y]; o[x] = null; pc++; break;
                    case 0x8f: r[x] = (short)r[y]; o[x] = null; pc++; break;

                    default:
                        if (op >= 0x90 && op <= 0xaf) { r[a] = Math2(op - 0x90, r[c[pc + 1] & 255], r[c[pc + 1] >> 8]); o[a] = null; pc += 2; break; }
                        if (op >= 0xb0 && op <= 0xcf) { r[x] = Math2(op - 0xb0, r[x], r[y]); o[x] = null; pc++; break; }
                        if (op >= 0xd0 && op <= 0xd7) { r[x] = Lit(op - 0xd0, (int)r[y], (short)c[pc + 1]); o[x] = null; pc += 2; break; }
                        if (op >= 0xd8 && op <= 0xe2) { r[a] = Lit(op - 0xd8, (int)r[c[pc + 1] & 255], (sbyte)(c[pc + 1] >> 8)); o[a] = null; pc += 2; break; }
                        throw Error("java/lang/VerifyError", "instrução 0x" + op.ToString("x2"));
                }
            }
        }

        static int Int(ushort[] c, int at) { return c[at] | c[at + 1] << 16; }

        static long Math2(int op, long p, long q)
        {
            int a = (int)p, b = (int)q;
            switch (op)
            {
                case 0: return a + b;
                case 1: return a - b;
                case 2: return a * b;
                case 3: return Div(a, b);
                case 4: return Rem(a, b);
                case 5: return a & b;
                case 6: return a | b;
                case 7: return a ^ b;
                case 8: return a << b;
                case 9: return a >> b;
                case 10: return (int)((uint)a >> b);
                case 11: return p + q;
                case 12: return p - q;
                case 13: return p * q;
                case 14: return Div(p, q);
                case 15: return Rem(p, q);
                case 16: return p & q;
                case 17: return p | q;
                case 18: return p ^ q;
                case 19: return p << b;
                case 20: return p >> b;
                case 21: return (long)((ulong)p >> b);
                case 22: return Bits.F(Bits.F(p) + Bits.F(q));
                case 23: return Bits.F(Bits.F(p) - Bits.F(q));
                case 24: return Bits.F(Bits.F(p) * Bits.F(q));
                case 25: return Bits.F(Bits.F(p) / Bits.F(q));
                case 26: return Bits.F(Bits.F(p) % Bits.F(q));
                case 27: return Bits.D(Bits.D(p) + Bits.D(q));
                case 28: return Bits.D(Bits.D(p) - Bits.D(q));
                case 29: return Bits.D(Bits.D(p) * Bits.D(q));
                case 30: return Bits.D(Bits.D(p) / Bits.D(q));
                default: return Bits.D(Bits.D(p) % Bits.D(q));
            }
        }

        static int Lit(int op, int a, int b)
        {
            switch (op)
            {
                case 0: return a + b;
                case 1: return b - a;
                case 2: return a * b;
                case 3: return Div(a, b);
                case 4: return Rem(a, b);
                case 5: return a & b;
                case 6: return a | b;
                case 7: return a ^ b;
                case 8: return a << b;
                case 9: return a >> b;
                default: return (int)((uint)a >> b);
            }
        }

        static int Switch(ushort[] c, int at, int v)
        {
            int n = c[at + 1];
            if (c[at] == 0x100)
            {
                long i = (long)v - Int(c, at + 2);
                return i >= 0 && i < n ? Int(c, at + 4 + 2 * (int)i) : 3;
            }
            for (int lo = 0, hi = n - 1; lo <= hi;)
            {
                int mid = (lo + hi) / 2, key = Int(c, at + 2 + 2 * mid);
                if (key == v) return Int(c, at + 2 + 2 * n + 2 * mid);
                if (key < v) lo = mid + 1; else hi = mid - 1;
            }
            return 3;
        }

        static void Fill(Arr to, ushort[] c, int at)
        {
            int width = c[at + 1], n = Int(c, at + 2);
            char kind = to.Type[1];
            for (int i = 0; i < n; i++)
            {
                int p = at + 4 + i * width / 2;
                to.P[i] = width == 1 ? (sbyte)(c[at + 4 + i / 2] >> 8 * (i & 1)) : width == 2 ? (kind == 'C' ? c[p] : (long)(short)c[p])
                    : width == 4 ? Int(c, p) : (long)(uint)Int(c, p) | (long)Int(c, p + 2) << 32;
            }
        }

        /// <summary>kind: 0 virtual, 1 super, 2 direct, 3 static, 4 interface. Registers come from idx, or from "from" on.</summary>
        void Invoke(int kind, Method caller, MethodRef f, long[] r, object[] o, int[] picked, int from, int n)
        {
            if (--fuel < 0) Tick();
            object self = null;
            Method m;
            if (kind == 3 || kind == 2)
            {
                if (f.Owner == null) { f.Owner = Class(f.Class); f.Direct = Find(f.Owner, f.Sig); }
                m = f.Direct;
                if (kind == 3) { if (m != null && !m.Owner.Ready) Init(m.Owner); }
            }
            else if (kind == 1) m = Find(caller.Owner.Def.Super == f.Class || !InApp(f.Class) ? caller.Owner.Super : Class(f.Class), f.Sig);
            else
            {
                var obj = o[picked != null ? picked[0] : from] as Obj;
                m = obj == null ? null : Find(obj.C, f.Sig);
            }
            if (kind != 3)
            {
                self = o[picked != null ? picked[0] : from];
                if (self == null) throw new NullReferenceException();
            }
            if (m != null && m.Code != null)
            {
                RegFrame frame = m.Free.Count > 0 ? m.Free.Pop() : new RegFrame { R = new long[m.Registers], O = new object[m.Registers] };
                long[] nr = frame.R; object[] no = frame.O;
                for (int i = 0, to = m.Registers - m.Ins; i < n; i++, to++)
                {
                    int s = picked != null ? picked[i] : from + i;
                    nr[to] = r[s]; no[to] = o[s];
                }
                Exec(m, nr, no);
                Array.Clear(nr, 0, nr.Length); Array.Clear(no, 0, no.Length);
                m.Free.Push(frame);
                return;
            }
            string shorty = f.Shorty;
            var args = new Args { P = new long[shorty.Length - 1], O = new object[shorty.Length - 1], J = J };
            for (int i = 1, k = kind == 3 ? 0 : 1; i < shorty.Length; i++)
            {
                int s = picked != null ? picked[k] : from + k;
                args.P[i - 1] = r[s]; args.O[i - 1] = o[s];
                k += shorty[i] == 'J' || shorty[i] == 'D' ? 2 : 1;
            }
            object made = J.Call(f, self, args);
            var fresh = self as Obj;
            if (fresh != null && f.Name == "<init>" && fresh.Peer is string)        // new String(...): strings here are plain C# strings
                for (int i = 0; i < o.Length; i++) if (o[i] == self) o[i] = fresh.Peer;
            Put(made, shorty[0], out RP, out RO);
        }
    }
}

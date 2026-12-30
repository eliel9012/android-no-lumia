// Android apps for Windows 10 Mobile. © Eliel 2026
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Droid
{
    public sealed class Thrown { public string Message; public object Cause; }

    /// <summary>Lists of java.util; Fixed ones refuse changes of size.</summary>
    public sealed class JList { public List<object> L = new List<object>(); }

    /// <summary>A map; Sorted ones enumerate by key. Null is a valid key.</summary>
    public sealed class JMap
    {
        public static readonly object Null = new object();
        public readonly Dictionary<object, object> D;
        public readonly bool Sorted;
        readonly Java j;
        public JMap(Java java, bool sorted = false) { j = java; Sorted = sorted; D = new Dictionary<object, object>(java); }
        public object Get(object k) { object v; return D.TryGetValue(k ?? Null, out v) ? v : null; }
        public object Put(object k, object v) { object old = Get(k); D[k ?? Null] = v; return old; }
        public List<object> Keys()
        {
            var keys = D.Keys.Select(k => k == Null ? null : k).ToList();
            if (Sorted) keys.Sort((a, b) => j.Compare(a, b));
            return keys;
        }
    }

    public sealed class CalendarData { public DateTime T; }
    public sealed class JSet { public JMap M; }
    public sealed class Entry { public JMap M; public object K; }
    public sealed class Iter { public List<object> L; public int At; public Action<object> Remove; }

    /// <summary>java.lang, java.util and friends: the methods small apps call.</summary>
    public sealed partial class Java : IEqualityComparer<object>
    {
        static readonly CultureInfo Us = CultureInfo.InvariantCulture;
        readonly Vm vm;
        public readonly SortedDictionary<string, int> Missing = new SortedDictionary<string, int>();       // what the app asked for and we lack
        public readonly List<string> Log = new List<string>();
        public Java(Vm vm) { this.vm = vm; }

        static readonly Dictionary<string, string> Parents = MakeParents(
            "java/lang/Throwable:java/lang/Exception,java/lang/Error;" +
            "java/lang/Error:java/lang/StackOverflowError,java/lang/OutOfMemoryError,java/lang/AbstractMethodError,java/lang/VerifyError,java/lang/AssertionError;" +
            "java/lang/Exception:java/lang/RuntimeException,java/io/IOException,java/lang/InterruptedException,java/lang/ClassNotFoundException,java/lang/CloneNotSupportedException,java/text/ParseException,org/json/JSONException;" +
            "java/lang/RuntimeException:java/lang/NullPointerException,java/lang/IndexOutOfBoundsException,java/lang/ClassCastException,java/lang/ArithmeticException,java/lang/IllegalArgumentException,java/lang/IllegalStateException,java/lang/UnsupportedOperationException,java/lang/NegativeArraySizeException,java/util/NoSuchElementException,java/util/ConcurrentModificationException,android/content/ActivityNotFoundException;" +
            "java/lang/IndexOutOfBoundsException:java/lang/ArrayIndexOutOfBoundsException,java/lang/StringIndexOutOfBoundsException;" +
            "java/lang/IllegalArgumentException:java/lang/NumberFormatException;java/io/IOException:java/io/FileNotFoundException;" +
            "java/lang/Number:java/lang/Integer,java/lang/Long,java/lang/Float,java/lang/Double,java/lang/Short,java/lang/Byte,java/util/concurrent/atomic/AtomicInteger;" +
            "java/util/HashMap:java/util/LinkedHashMap;java/util/HashSet:java/util/LinkedHashSet;" +
            "android/content/Context:android/content/ContextWrapper;android/content/ContextWrapper:android/view/ContextThemeWrapper,android/app/Application,android/app/Service;" +
            "android/view/ContextThemeWrapper:android/app/Activity;android/app/Activity:android/app/ListActivity;" +
            "android/view/View:android/view/ViewGroup,android/widget/TextView,android/widget/ImageView,android/widget/ProgressBar,android/widget/Space;" +
            "android/widget/TextView:android/widget/Button,android/widget/EditText,android/widget/CheckedTextView,android/widget/Chronometer;" +
            "android/widget/Button:android/widget/CompoundButton;android/widget/EditText:android/widget/AutoCompleteTextView;" +
            "android/widget/CompoundButton:android/widget/CheckBox,android/widget/RadioButton,android/widget/ToggleButton,android/widget/Switch;" +
            "android/widget/ImageView:android/widget/ImageButton;android/widget/ProgressBar:android/widget/AbsSeekBar;android/widget/AbsSeekBar:android/widget/SeekBar,android/widget/RatingBar;" +
            "android/view/ViewGroup:android/widget/LinearLayout,android/widget/FrameLayout,android/widget/RelativeLayout,android/widget/GridLayout,android/widget/AdapterView;" +
            "android/widget/LinearLayout:android/widget/TableLayout,android/widget/TableRow,android/widget/RadioGroup;android/widget/FrameLayout:android/widget/ScrollView,android/widget/HorizontalScrollView;" +
            "android/widget/AdapterView:android/widget/AbsListView,android/widget/AbsSpinner;android/widget/AbsListView:android/widget/ListView,android/widget/GridView;android/widget/AbsSpinner:android/widget/Spinner;" +
            "android/widget/BaseAdapter:android/widget/ArrayAdapter,android/widget/SimpleAdapter;" +
            "android/view/ViewGroup$LayoutParams:android/view/ViewGroup$MarginLayoutParams;android/view/ViewGroup$MarginLayoutParams:android/widget/LinearLayout$LayoutParams,android/widget/FrameLayout$LayoutParams,android/widget/RelativeLayout$LayoutParams;" +
            "android/app/Dialog:android/app/AlertDialog");

        static Dictionary<string, string> MakeParents(string table)
        {
            var all = new Dictionary<string, string>();
            foreach (string line in table.Split(';'))
            {
                string[] p = line.Split(':');
                foreach (string kid in p[1].Split(',')) all[kid] = p[0];
            }
            return all;
        }

        public static string ParentOf(string name)
        {
            string p;
            return name == "java/lang/Object" ? null : Parents.TryGetValue(name, out p) ? p : Shim(name) ?? "java/lang/Object";
        }

        public static bool Implements(string cls, string iface)
        {
            switch (iface)
            {
                case "java/lang/CharSequence": return cls == "java/lang/String" || cls == "java/lang/StringBuilder" || cls == "java/lang/StringBuffer";
                case "java/lang/Comparable": return cls == "java/lang/String" || ParentOf(cls) == "java/lang/Number" || cls == "java/lang/Character";
                case "java/util/List": return cls == "java/util/ArrayList" || cls == "java/util/LinkedList" || cls == "java/util/Vector";
                case "java/util/Set": return cls.EndsWith("Set");
                case "java/util/Map": return cls.EndsWith("Map");
                case "java/util/Collection": case "java/lang/Iterable": return Implements(cls, "java/util/List") || cls.EndsWith("Set");
                case "android/content/DialogInterface": return cls.StartsWith("android/app/") && cls.EndsWith("Dialog");
                default: return false;
            }
        }

        public Cls ClassOf(object v)
        {
            var o = v as Obj;
            if (o != null) return o.C;
            if (v is string) return vm.Class("java/lang/String");
            var b = v as Box;
            if (b != null) return vm.Class("java/lang/" + BoxName(b.K));
            if (v is Cls) return vm.Class("java/lang/Class");
            var a = v as Arr;
            return vm.Class(a != null ? a.Type : "java/lang/Object");
        }

        static string BoxName(char k)
        {
            switch (k)
            {
                case 'I': return "Integer"; case 'J': return "Long"; case 'S': return "Short"; case 'B': return "Byte";
                case 'C': return "Character"; case 'Z': return "Boolean"; case 'F': return "Float"; default: return "Double";
            }
        }

        // ---- equality, order and text ----

        bool IEqualityComparer<object>.Equals(object a, object b) { return Same(a, b); }
        int IEqualityComparer<object>.GetHashCode(object o) { return Hash(o); }

        public bool Same(object a, object b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a == null || b == null) return false;
            if (a is string) return a.Equals(b as string);
            if (a is Box) return a.Equals(b);
            var x = a as Obj; var y = b as Obj;
            if (x == null) return false;
            if (vm.Call(x, "equals(java/lang/Object)Z", b)) return vm.RP != 0;
            if (y == null) return false;
            var l = x.Peer as JList; var k = y.Peer as JList;
            if (l != null && k != null) return l.L.Count == k.L.Count && !l.L.Where((v, i) => !Same(v, k.L[i])).Any();
            return x.Peer != null && ReferenceEquals(x.Peer, y.Peer);
        }

        public static int HashText(string s)
        {
            int h = 0;
            foreach (char c in s) h = unchecked(31 * h + c);
            return h;
        }

        public int Hash(object o)
        {
            var s = o as string;
            if (s != null) return HashText(s);
            var x = o as Obj;
            if (x != null)
            {
                if (vm.Call(x, "hashCode()I")) return (int)vm.RP;
                var l = x.Peer as JList;
                if (l != null) { int h = 1; foreach (object v in l.L) h = unchecked(31 * h + Hash(v)); return h; }
                return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(x.Peer ?? x);
            }
            return o == null ? 0 : o.GetHashCode();
        }

        public int Compare(object a, object b)
        {
            if (a == null || b == null) throw new NullReferenceException();
            if (a is string) return string.CompareOrdinal((string)a, (string)b);
            var p = a as Box; var q = b as Box;
            if (p != null) return p.K == 'D' || p.K == 'F' ? p.Number.CompareTo(q.Number) : p.V.CompareTo(q.V);
            if (vm.Call(a, "compareTo(java/lang/Object)I", b)) return (int)vm.RP;
            throw new InvalidCastException(ClassOf(a) + " não tem ordem");
        }

        Comparison<object> Order(object comparator)
        {
            if (comparator == null) return Compare;
            return (a, b) => { vm.Call(comparator, "compare(java/lang/Object,java/lang/Object)I", a, b); return (int)vm.RP; };
        }

        /// <summary>A stable sort, as Java promises.</summary>
        void Sort(List<object> l, object comparator)
        {
            Comparison<object> order = Order(comparator);
            var sorted = l.Select((v, i) => new KeyValuePair<int, object>(i, v)).ToList();
            sorted.Sort((a, b) => { int c = order(a.Value, b.Value); return c != 0 ? c : a.Key.CompareTo(b.Key); });
            for (int i = 0; i < l.Count; i++) l[i] = sorted[i].Value;
        }

        /// <summary>A double or float as Java prints it: always with a decimal point.</summary>
        public static string Num(double v, bool isFloat)
        {
            if (double.IsNaN(v)) return "NaN";
            if (double.IsInfinity(v)) return v > 0 ? "Infinity" : "-Infinity";
            double abs = Math.Abs(v);
            if (abs != 0 && (abs < 1e-3 || abs >= 1e7))
            {
                string e = isFloat ? ((float)v).ToString("0.0########E0", Us) : v.ToString("0.0################E0", Us);
                return e;
            }
            string s = isFloat ? ((float)v).ToString("R", Us) : v.ToString("R", Us);
            return s.IndexOf('.') < 0 ? s + ".0" : s;
        }

        public string Str(object v)
        {
            if (v == null) return "null";
            var s = v as string;
            if (s != null) return s;
            var b = v as Box;
            if (b != null)
            {
                if (b.K == 'C') return ((char)b.V).ToString();
                if (b.K == 'Z') return b.V != 0 ? "true" : "false";
                return b.K == 'D' || b.K == 'F' ? Num(b.Number, b.K == 'F') : b.V.ToString(Us);
            }
            var c = v as Cls;
            if (c != null) return "class " + c.Name.Replace('/', '.');
            var o = v as Obj;
            if (o == null) return ClassOf(v).Name + "@" + (System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(v) & 0xffffff).ToString("x");
            if (vm.Call(o, "toString()java/lang/String")) return vm.RO as string;
            return PeerText(o);
        }

        string PeerText(Obj o)
        {
            if (o.Peer is StringBuilder || o.Peer is DateTime) return o.Peer is DateTime ? ((DateTime)o.Peer).ToString("ddd MMM dd HH:mm:ss yyyy", Us) : o.Peer.ToString();
            var l = o.Peer as JList;
            if (l != null) return "[" + string.Join(", ", l.L.Select(Str)) + "]";
            var set = o.Peer as JSet;
            if (set != null) return "[" + string.Join(", ", set.M.Keys().Select(Str)) + "]";
            var m = o.Peer as JMap;
            if (m != null) return "{" + string.Join(", ", m.Keys().Select(k => Str(k) + "=" + Str(m.Get(k)))) + "}";
            var e = o.Peer as Entry;
            if (e != null) return Str(e.K) + "=" + Str(e.M.Get(e.K));
            if (o.Peer is Thrown) return Describe(o);
            if (o.Peer is int[]) return ((int[])o.Peer)[0].ToString(Us);
            if (o.Peer is KeyValuePair<string, int>) return ((KeyValuePair<string, int>)o.Peer).Key;
            string mine = PeerString(o);
            if (mine != null) return mine;
            return o.C.Name.Replace('/', '.') + "@" + (Hash(o) & 0xffffff).ToString("x");
        }

        public string Describe(Obj ex)
        {
            var t = ex.Peer as Thrown;
            string name = ex.C.Name.Replace('/', '.');
            if (vm.Call(ex, "getMessage()java/lang/String")) return name + ": " + vm.RO;
            return t == null || t.Message == null ? name : name + ": " + t.Message;
        }

        public Obj New(string cls, object peer) { return new Obj(vm.Class(cls), peer); }
        public Obj ListOf(IEnumerable<object> items) { return New("java/util/ArrayList", new JList { L = items.ToList() }); }
        public Arr Strings(IList<string> s)
        {
            var a = new Arr("[Ljava/lang/String;", s.Count);
            for (int i = 0; i < s.Count; i++) a.O[i] = s[i];
            return a;
        }

        /// <summary>Everything a collection, array or map view holds.</summary>
        public List<object> Items(object v)
        {
            var a = v as Arr;
            if (a != null) return a.O != null ? a.O.ToList() : a.P.Select(p => (object)Box.Of(a.Type[1], p)).ToList();
            var o = v as Obj;
            if (o == null) throw new NullReferenceException();
            var l = o.Peer as JList;
            if (l != null) return l.L;
            var s = o.Peer as JSet;
            if (s != null) return s.M.Keys();
            var all = new List<object>();
            if (!vm.Call(o, "iterator()java/util/Iterator")) return all;
            object it = vm.RO;
            var native = it as Obj;
            if (native != null && native.Peer is Iter) return ((Iter)native.Peer).L;
            while (vm.Call(it, "hasNext()Z") && vm.RP != 0) { vm.Call(it, "next()java/lang/Object"); all.Add(vm.RO); }
            return all;
        }

        // ---- fields of Java's and Android's classes ----

        public object Field(FieldRef f, object self)
        {
            switch (f.Class + "." + f.Name)
            {
                case "java/lang/System.out": case "java/lang/System.err": return New("java/io/PrintStream", "log");
                case "java/lang/Boolean.TRUE": return Box.True;
                case "java/lang/Boolean.FALSE": return Box.False;
                case "java/util/Locale.US": case "java/util/Locale.ENGLISH": case "java/util/Locale.UK": case "java/util/Locale.ROOT": return New("java/util/Locale", Us);
                case "java/util/Collections.EMPTY_LIST": return ListOf(new object[0]);
                case "java/lang/Double.NaN": return double.NaN;
                case "java/lang/Integer.TYPE": return vm.Class("I");
                case "java/lang/Long.TYPE": return vm.Class("J");
                case "java/lang/Float.TYPE": return vm.Class("F");
                case "java/lang/Double.TYPE": return vm.Class("D");
                case "java/lang/Boolean.TYPE": return vm.Class("Z");
                case "java/lang/Byte.TYPE": return vm.Class("B");
                case "java/lang/Character.TYPE": return vm.Class("C");
                case "java/lang/Short.TYPE": return vm.Class("S");
            }
            return AndroidField(f, self);
        }

        // ---- calls ----

        /// <summary>Notes what is missing and answers null or 0, so the app goes on as far as it can.</summary>
        object Lack(MethodRef f)
        {
            string name = f.Class.Replace('/', '.') + "." + f.Sig;
            int n;
            Missing.TryGetValue(name, out n);
            Missing[name] = n + 1;
            return null;
        }

        static readonly object NotHere = new object();

        public object Call(MethodRef f, object self, Args a)
        {
            object r = NotHere;
            if (self == null) r = Static(f, a);
            else if (self is string) r = Text((string)self, f, a);
            else if (self is Box) r = Boxed((Box)self, f, a);
            else if (self is Cls) r = OfClass((Cls)self, f);
            else if (self is Obj)
            {
                var o = (Obj)self;
                r = f.Name == "<init>" ? Construct(o, f, a) : OfPeer(o, f, a);
                if (r == NotHere) r = Android(o, f, a);
            }
            else if (self is Arr && f.Name == "clone")
            {
                var from = (Arr)self; var copy = new Arr(from.Type, from.Length);
                if (from.P != null) from.P.CopyTo(copy.P, 0); else from.O.CopyTo(copy.O, 0);
                r = copy;
            }
            if (r == NotHere && self != null) r = AnyObject(self, f, a);
            else if (r == NotHere) r = AndroidStatic(f, a);
            return r == NotHere ? Lack(f) : r;
        }

        object AnyObject(object self, MethodRef f, Args a)
        {
            switch (f.Sig)
            {
                case "equals(java/lang/Object)Z": var o = self as Obj; return o == null || o.Peer != null && !(o.Peer is Thrown) ? SamePeer(self, a.O[0]) : ReferenceEquals(self, a.O[0]);
                case "hashCode()I":
                {
                    var h = self as Obj;
                    if (h == null) return Hash(self);
                    var list = h.Peer as JList;
                    if (list != null) { int sum = 1; foreach (object v in list.L) sum = unchecked(31 * sum + Hash(v)); return sum; }
                    return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(h.Peer == null || h.Peer is Thrown ? self : h.Peer);
                }
                case "toString()java/lang/String": return self is Obj ? PeerText((Obj)self) : Str(self);
                case "getClass()java/lang/Class": return ClassOf(self);
            }
            return f.Name == "finalize" || f.Name == "notify" || f.Name == "notifyAll" ? null : NotHere;
        }

        bool SamePeer(object a, object b)
        {
            var x = a as Obj; var y = b as Obj;
            if (x == null || y == null) return Same(a, b);
            var l = x.Peer as JList; var k = y.Peer as JList;
            if (l != null && k != null) return l.L.Count == k.L.Count && !l.L.Where((v, i) => !Same(v, k.L[i])).Any();
            return ReferenceEquals(a, b) || ReferenceEquals(x.Peer, y.Peer);
        }

        object OfClass(Cls c, MethodRef f)
        {
            switch (f.Name)
            {
                case "getName": return c.Name.Replace('/', '.');
                case "getSimpleName": return c.Name.Substring(Math.Max(c.Name.LastIndexOf('/'), c.Name.LastIndexOf('$')) + 1);
                case "desiredAssertionStatus": return false;
                case "getEnumConstants": return Values(c);
                case "newInstance":
                    vm.Init(c);
                    var made = new Obj(c); vm.Call(made, "<init>()V");
                    return made;
            }
            return NotHere;
        }

        object Values(Cls c)
        {
            foreach (Method m in c.Def == null ? new List<Method>() : c.Def.Methods)
                if (m.Static && m.Name == "values" && m.Ins == 0) { vm.Run(m, null); return vm.RO; }
            return null;
        }

        object Text(string s, MethodRef f, Args a)
        {
            switch (f.Name)
            {
                case "length": return s.Length;
                case "charAt": if (a.I(0) < 0 || a.I(0) >= s.Length) throw vm.Error("java/lang/StringIndexOutOfBoundsException", "índice " + a.I(0)); return s[a.I(0)];
                case "isEmpty": return s.Length == 0;
                case "toString": case "intern": return s;
                case "equals": return s.Equals(a.O[0] as string);
                case "contentEquals": return s == a.S(0);
                case "equalsIgnoreCase": return a.O[0] != null && string.Equals(s, a.S(0), StringComparison.OrdinalIgnoreCase);
                case "hashCode": return HashText(s);
                case "compareTo": return Order(s, a.S(0));
                case "compareToIgnoreCase": return Order(s.ToLowerInvariant(), a.S(0).ToLowerInvariant());
                case "substring": case "subSequence":
                    int from = a.I(0), to = a.Count > 1 ? a.I(1) : s.Length;
                    if (from < 0 || to > s.Length || from > to) throw vm.Error("java/lang/StringIndexOutOfBoundsException", from + ".." + to + " de " + s.Length);
                    return s.Substring(from, to - from);
                case "indexOf": { string what = Needle(f, a); int at = a.Count > 1 ? Math.Max(0, a.I(1)) : 0; return at > s.Length ? -1 : s.IndexOf(what, at, StringComparison.Ordinal); }
                case "lastIndexOf": return s.LastIndexOf(Needle(f, a), StringComparison.Ordinal);
                case "contains": return s.Contains(a.S(0));
                case "startsWith": return a.Count > 1 ? string.CompareOrdinal(s, a.I(1), a.S(0), 0, a.S(0).Length) == 0 : s.StartsWith(a.S(0), StringComparison.Ordinal);
                case "endsWith": return s.EndsWith(a.S(0), StringComparison.Ordinal);
                case "trim": return s.Trim(" \t\n\r\f\v\0".ToCharArray());
                case "toUpperCase": return s.ToUpperInvariant();
                case "toLowerCase": return s.ToLowerInvariant();
                case "concat": return s + a.S(0);
                case "replace": return f.Shorty[1] == 'C' ? s.Replace((char)a.I(0), (char)a.I(1)) : a.S(0) == "" ? s : s.Replace(a.S(0), a.S(1));
                case "replaceAll": return System.Text.RegularExpressions.Regex.Replace(s, a.S(0), a.S(1));
                case "replaceFirst": return new System.Text.RegularExpressions.Regex(a.S(0)).Replace(s, a.S(1), 1);
                case "matches": return System.Text.RegularExpressions.Regex.IsMatch(s, "^(?:" + a.S(0) + ")$");
                case "split":
                    var parts = System.Text.RegularExpressions.Regex.Split(s, a.S(0)).ToList();
                    if (a.Count > 1 && a.I(1) > 0) parts = new System.Text.RegularExpressions.Regex(a.S(0)).Split(s, a.I(1)).ToList();
                    else while (parts.Count > 1 && parts[parts.Count - 1] == "") parts.RemoveAt(parts.Count - 1);
                    if (parts.Count > 1 && parts[0] == "" && a.S(0) == "") parts.RemoveAt(0);
                    return Strings(parts);
                case "toCharArray": { var c = new Arr("[C", s.Length); for (int i = 0; i < s.Length; i++) c.P[i] = s[i]; return c; }
                case "getBytes": { byte[] raw = Encoding.UTF8.GetBytes(s); var b = new Arr("[B", raw.Length); for (int i = 0; i < raw.Length; i++) b.P[i] = (sbyte)raw[i]; return b; }
            }
            return NotHere;
        }

        /// <summary>The difference Java returns: of the first unlike letters, or of the lengths.</summary>
        static int Order(string a, string b)
        {
            for (int i = 0; i < a.Length && i < b.Length; i++) if (a[i] != b[i]) return a[i] - b[i];
            return a.Length - b.Length;
        }

        static string Needle(MethodRef f, Args a) { return f.Shorty[1] == 'I' ? ((char)a.I(0)).ToString() : a.S(0); }

        object Boxed(Box b, MethodRef f, Args a)
        {
            switch (f.Name)
            {
                case "intValue": return b.K == 'D' || b.K == 'F' ? (int)Bits.ToInt(b.Number) : (int)b.V;
                case "longValue": return b.K == 'D' || b.K == 'F' ? Bits.ToLong(b.Number) : b.V;
                case "doubleValue": return b.Number;
                case "floatValue": return (float)b.Number;
                case "shortValue": return (int)(short)b.V;
                case "byteValue": return (int)(sbyte)b.V;
                case "charValue": return (char)b.V;
                case "booleanValue": return b.V != 0;
                case "compareTo": return Compare(b, a.O[0]);
                case "equals": return b.Equals(a.O[0]);
                case "hashCode": return b.GetHashCode();
                case "toString": return Str(b);
                case "isNaN": return double.IsNaN(b.Number);
            }
            return NotHere;
        }

        /// <summary>An argument as text, by the type the method declares.</summary>
        string Arg(MethodRef f, Args a, int i)
        {
            switch (f.Shorty[i + 1])
            {
                case 'L':
                    var chars = a.O[i] as Arr;
                    return chars != null && chars.Type == "[C" ? new string(chars.P.Select(p => (char)p).ToArray()) : Str(a.O[i]);
                case 'C': return ((char)a.I(i)).ToString();
                case 'Z': return a.Z(i) ? "true" : "false";
                case 'F': return Num(a.F(i), true);
                case 'D': return Num(a.D(i), false);
                default: return a.L(i).ToString(Us);
            }
        }

        object Construct(Obj o, MethodRef f, Args a)
        {
            switch (f.Class)
            {
                case "java/lang/Object": return null;
                case "java/lang/String": o.Peer = a.Count == 0 ? "" : FromBytes(a.O[0]) ?? Arg(f, a, 0); return null;
                case "java/lang/StringBuilder": case "java/lang/StringBuffer": o.Peer = new StringBuilder(a.Count == 1 && f.Shorty[1] == 'L' ? a.S(0) : ""); return null;
                case "java/util/ArrayList": case "java/util/LinkedList": case "java/util/Vector": case "java/util/Stack": case "java/util/ArrayDeque":
                    o.Peer = new JList { L = a.Count == 1 && a.O[0] != null ? new List<object>(Items(a.O[0])) : new List<object>() }; return null;
                case "java/util/HashMap": case "java/util/LinkedHashMap": case "java/util/TreeMap": case "java/util/Hashtable": case "java/util/concurrent/ConcurrentHashMap":
                {
                    var m = new JMap(this, f.Class.EndsWith("TreeMap")); o.Peer = m;
                    var from = a.Count == 1 ? a.Peer<JMap>(0) : null;
                    if (from != null) foreach (object k in from.Keys()) m.Put(k, from.Get(k));
                    return null;
                }
                case "java/util/HashSet": case "java/util/LinkedHashSet": case "java/util/TreeSet":
                {
                    var m = new JMap(this, f.Class.EndsWith("TreeSet")); o.Peer = new JSet { M = m };
                    if (a.Count == 1 && a.O[0] != null) foreach (object v in Items(a.O[0])) m.Put(v, Box.True);
                    return null;
                }
                case "java/util/Random": o.Peer = a.Count == 1 ? new JRandom(a.L(0)) : new JRandom(DateTime.Now.Ticks); return null;
                case "java/util/GregorianCalendar": o.Peer = new CalendarData { T = a.Count >= 3 ? new DateTime(a.I(0), a.I(1) + 1, a.I(2), a.Count > 4 ? a.I(3) : 0, a.Count > 4 ? a.I(4) : 0, a.Count > 5 ? a.I(5) : 0) : DateTime.Now }; return null;
                case "java/util/Date": o.Peer = a.Count == 0 ? DateTime.Now : Time(a.L(0)); return null;
                case "java/text/SimpleDateFormat": o.Peer = "date:" + (a.Count > 0 ? a.S(0) : "dd/MM/yy HH:mm"); return null;
                case "java/text/DecimalFormat": o.Peer = "number:" + (a.Count > 0 ? a.S(0) : "#,##0.###"); return null;
                case "java/util/concurrent/atomic/AtomicInteger": o.Peer = new[] { a.Count > 0 ? a.I(0) : 0 }; return null;
                case "java/lang/Enum": o.Peer = new KeyValuePair<string, int>(a.S(0), a.I(1)); return null;
                case "java/lang/Thread": o.Peer = new Worker { Task = a.Count > 0 ? a.O.FirstOrDefault(v => v is Obj) : null }; return null;
                case "java/lang/Integer": case "java/lang/Long": case "java/lang/Double": return Lack(f);
            }
            if (vm.Is(vm.Class(f.Class), "java/lang/Throwable"))
            {
                var t = new Thrown(); o.Peer = t;
                for (int i = 0; i < a.Count; i++)
                    if (a.O[i] is string) t.Message = (string)a.O[i];
                    else if (a.O[i] is Obj) { t.Cause = a.O[i]; if (t.Message == null) t.Message = Describe((Obj)a.O[i]); }
                return null;
            }
            return NotHere;
        }

        static string FromBytes(object v)
        {
            var b = v as Arr;
            return b == null || b.Type != "[B" ? null : Encoding.UTF8.GetString(b.P.Select(p => (byte)p).ToArray(), 0, b.Length);
        }

        static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        public static DateTime Time(long ms) { return Epoch.AddMilliseconds(ms).ToLocalTime(); }
        public static long Millis(DateTime t) { return (long)(t.ToUniversalTime() - Epoch).TotalMilliseconds; }

        object OfPeer(Obj o, MethodRef f, Args a)
        {
            object p = o.Peer;
            if (p is StringBuilder) return Builder(o, (StringBuilder)p, f, a);
            if (p is JList) return OfList((JList)p, f, a);
            if (p is JMap) return OfMap((JMap)p, f, a);
            if (p is JSet) return OfSet((JSet)p, f, a);
            if (p is Iter) return OfIter((Iter)p, f);
            if (p is Entry)
            {
                var e = (Entry)p;
                return f.Name == "getKey" ? e.K : f.Name == "getValue" ? e.M.Get(e.K) : f.Name == "setValue" ? e.M.Put(e.K, a.O[0]) : NotHere;
            }
            if (p is Thrown)
            {
                var t = (Thrown)p;
                switch (f.Name)
                {
                    case "getMessage": case "getLocalizedMessage": return t.Message;
                    case "getCause": return t.Cause;
                    case "initCause": t.Cause = a.O[0]; return o;
                    case "printStackTrace": Log.Add(Describe(o)); return null;
                    case "getStackTrace": return new Arr("[Ljava/lang/StackTraceElement;", 0);
                    case "addSuppressed": return null;
                }
                return NotHere;
            }
            if (p is KeyValuePair<string, int>)
            {
                var e = (KeyValuePair<string, int>)p;
                switch (f.Name)
                {
                    case "name": case "toString": return e.Key;
                    case "ordinal": return e.Value;
                    case "compareTo": return e.Value - ((KeyValuePair<string, int>)((Obj)a.O[0]).Peer).Value;
                    case "equals": return ReferenceEquals(o, a.O[0]);
                    case "getDeclaringClass": return o.C;
                }
                return NotHere;
            }
            if (p is System.Globalization.CultureInfo && (f.Name == "getLanguage" || f.Name == "toString")) return App == null ? ((System.Globalization.CultureInfo)p).TwoLetterISOLanguageName : App.Host.Language;
            if (p is JRandom) return ((JRandom)p).Call(f, a);
            if (p is CalendarData) return OfCalendar((CalendarData)p, f, a);
            if (p is DateTime) return f.Name == "getTime" ? Millis((DateTime)p) : f.Name == "before" ? (DateTime)p < (DateTime)a.Ob(0).Peer : f.Name == "after" ? (DateTime)p > (DateTime)a.Ob(0).Peer : NotHere;
            if (p is int[]) return Atomic((int[])p, f, a);
            if (p is Worker) return OfWorker(o, (Worker)p, f, a);
            var s = p as string;
            if (s != null)
            {
                if (s == "log" && (f.Name == "println" || f.Name == "print")) { Log.Add(a.Count == 0 ? "" : Arg(f, a, 0)); return null; }
                if (s == "log" && f.Name == "printf") { Log.Add(Format(a.S(0), Items(a.O[1]))); return null; }
                if (s.StartsWith("date:") && f.Name == "format") { object d = a.Ob(0).Peer; return (d is DateTime ? (DateTime)d : Time(((Box)a.O[0]).V)).ToString(s.Substring(5).Replace("EEEE", "dddd").Replace("EEE", "ddd").Replace("a", "tt"), CultureInfo.CurrentCulture); }
                if (s.StartsWith("number:") && f.Name == "format") return (f.Shorty[1] == 'D' ? a.D(0) : f.Shorty[1] == 'L' ? ((Box)a.O[0]).Number : a.L(0)).ToString(s.Substring(7), CultureInfo.CurrentCulture);
            }
            return NotHere;
        }

        object OfCalendar(CalendarData c, MethodRef f, Args a)
        {
            DateTime t = c.T;
            switch (f.Name)
            {
                case "get":
                    switch (a.I(0))
                    {
                        case 1: return t.Year;
                        case 2: return t.Month - 1;
                        case 3: return CultureInfo.CurrentCulture.Calendar.GetWeekOfYear(t, CalendarWeekRule.FirstDay, DayOfWeek.Sunday);
                        case 5: return t.Day;
                        case 6: return t.DayOfYear;
                        case 7: return (int)t.DayOfWeek + 1;
                        case 9: return t.Hour / 12;
                        case 10: return t.Hour % 12;
                        case 11: return t.Hour;
                        case 12: return t.Minute;
                        case 13: return t.Second;
                        case 14: return t.Millisecond;
                    }
                    return 0;
                case "set":
                    if (a.Count >= 3) c.T = new DateTime(a.I(0), 1, 1, a.Count > 4 ? a.I(3) : t.Hour, a.Count > 4 ? a.I(4) : t.Minute, a.Count > 5 ? a.I(5) : t.Second).AddMonths(a.I(1)).AddDays(a.I(2) - 1);
                    else
                    {
                        int v = a.I(1), field = a.I(0);
                        c.T = field == 1 ? t.AddYears(v - t.Year) : field == 2 ? t.AddMonths(v - (t.Month - 1)) : field == 5 ? t.AddDays(v - t.Day) : field == 11 ? t.AddHours(v - t.Hour)
                            : field == 12 ? t.AddMinutes(v - t.Minute) : field == 13 ? t.AddSeconds(v - t.Second) : field == 14 ? t.AddMilliseconds(v - t.Millisecond) : t;
                    }
                    return null;
                case "add":
                {
                    int field = a.I(0), v = a.I(1);
                    c.T = field == 1 ? t.AddYears(v) : field == 2 ? t.AddMonths(v) : field == 3 ? t.AddDays(7 * v) : field == 5 || field == 6 || field == 7 ? t.AddDays(v)
                        : field == 10 || field == 11 ? t.AddHours(v) : field == 12 ? t.AddMinutes(v) : field == 13 ? t.AddSeconds(v) : t.AddMilliseconds(v);
                    return null;
                }
                case "getTimeInMillis": return Millis(t);
                case "setTimeInMillis": c.T = Time(a.L(0)); return null;
                case "getTime": return New("java/util/Date", t);
                case "setTime": c.T = (DateTime)a.Ob(0).Peer; return null;
            }
            return NotHere;
        }

        static object Atomic(int[] v, MethodRef f, Args a)
        {
            switch (f.Name)
            {
                case "get": case "intValue": return v[0];
                case "set": v[0] = a.I(0); return null;
                case "incrementAndGet": return ++v[0];
                case "decrementAndGet": return --v[0];
                case "getAndIncrement": return v[0]++;
                case "getAndDecrement": return v[0]--;
                case "addAndGet": return v[0] += a.I(0);
            }
            return NotHere;
        }

        object Builder(Obj o, StringBuilder b, MethodRef f, Args a)
        {
            switch (f.Name)
            {
                case "append":
                    if (a.Count == 3) b.Append(a.S(0), a.I(1), a.I(2) - a.I(1)); else b.Append(Arg(f, a, 0));
                    return o;
                case "toString": return b.ToString();
                case "length": return b.Length;
                case "charAt": return b[a.I(0)];
                case "insert": b.Insert(a.I(0), Arg(f, a, 1)); return o;
                case "deleteCharAt": b.Remove(a.I(0), 1); return o;
                case "delete": { int to = Math.Min(a.I(1), b.Length); b.Remove(a.I(0), to - a.I(0)); return o; }
                case "reverse": { char[] c = b.ToString().ToCharArray(); Array.Reverse(c); b.Clear().Append(c); return o; }
                case "setLength": b.Length = a.I(0); return null;
                case "setCharAt": b[a.I(0)] = (char)a.I(1); return null;
                case "replace": { int to = Math.Min(a.I(1), b.Length); b.Remove(a.I(0), to - a.I(0)).Insert(a.I(0), a.S(2)); return o; }
                case "ensureCapacity": case "trimToSize": return null;
            }
            return Text(b.ToString(), f, a);
        }

        object Iterate(List<object> l, Action<object> remove) { return New("java/util/Iterator", new Iter { L = l, Remove = remove }); }

        object OfList(JList j, MethodRef f, Args a)
        {
            List<object> l = j.L;
            switch (f.Name)
            {
                case "size": return l.Count;
                case "isEmpty": case "empty": return l.Count == 0;
                case "get": case "elementAt": return l[a.I(0)];
                case "add": if (a.Count == 2) { l.Insert(a.I(0), a.O[1]); return null; } l.Add(a.O[0]); return true;
                case "addLast": case "addElement": case "offer": case "offerLast": l.Add(a.O[0]); return true;
                case "addFirst": case "offerFirst": l.Insert(0, a.O[0]); return true;
                case "push": if (f.Class.EndsWith("Stack")) l.Add(a.O[0]); else l.Insert(0, a.O[0]); return f.Shorty[0] == 'V' ? null : a.O[0];
                case "set": { object old = l[a.I(0)]; l[a.I(0)] = a.O[1]; return old; }
                case "remove":
                    if (a.Count == 0) return Take(l, 0, true);
                    if (f.Shorty[1] == 'I') return Take(l, a.I(0), true);
                    { int at = l.FindIndex(v => Same(v, a.O[0])); if (at >= 0) l.RemoveAt(at); return at >= 0; }
                case "removeFirst": return Take(l, 0, true);
                case "removeLast": return Take(l, l.Count - 1, true);
                case "pop": return Take(l, f.Class.EndsWith("Stack") ? l.Count - 1 : 0, true);
                case "poll": case "pollFirst": return Take(l, 0, false);
                case "pollLast": return Take(l, l.Count - 1, false);
                case "peek": case "peekFirst": case "element": { int at = f.Class.EndsWith("Stack") ? l.Count - 1 : 0; return l.Count == 0 ? null : l[at]; }
                case "peekLast": return l.Count == 0 ? null : l[l.Count - 1];
                case "getFirst": case "firstElement": return l[0];
                case "getLast": case "lastElement": return l[l.Count - 1];
                case "clear": case "removeAllElements": l.Clear(); return null;
                case "contains": return l.Any(v => Same(v, a.O[0]));
                case "indexOf": return l.FindIndex(v => Same(v, a.O[0]));
                case "lastIndexOf": return l.FindLastIndex(v => Same(v, a.O[0]));
                case "addAll": { var more = new List<object>(Items(a.O[a.Count - 1])); l.InsertRange(a.Count == 2 ? a.I(0) : l.Count, more); return more.Count > 0; }
                case "removeAll": { var gone = Items(a.O[0]); return l.RemoveAll(v => gone.Any(g => Same(g, v))) > 0; }
                case "retainAll": { var keep = Items(a.O[0]); return l.RemoveAll(v => !keep.Any(g => Same(g, v))) > 0; }
                case "containsAll": return Items(a.O[0]).All(v => l.Any(w => Same(v, w)));
                case "iterator": case "listIterator": return Iterate(l, null);
                case "toArray": { var to = a.Count > 0 ? new Arr(((Arr)a.O[0]).Type, l.Count) : new Arr("[Ljava/lang/Object;", l.Count); l.CopyTo(to.O); return to; }
                case "subList": return ListOf(l.GetRange(a.I(0), a.I(1) - a.I(0)));
                case "sort": Sort(l, a.O[0]); return null;
                case "forEach": foreach (object v in l.ToList()) vm.Call(a.O[0], "accept(java/lang/Object)V", v); return null;
                case "ensureCapacity": case "trimToSize": return null;
            }
            return NotHere;
        }

        object Take(List<object> l, int at, bool must)
        {
            if (l.Count == 0 && !must) return null;
            if (l.Count == 0) throw vm.Error("java/util/NoSuchElementException");
            object v = l[at];
            l.RemoveAt(at);
            return v;
        }

        object OfIter(Iter it, MethodRef f)
        {
            switch (f.Name)
            {
                case "hasNext": case "hasMoreElements": return it.At < it.L.Count;
                case "next": case "nextElement": if (it.At >= it.L.Count) throw vm.Error("java/util/NoSuchElementException"); return it.L[it.At++];
                case "remove":
                    if (it.Remove != null) it.Remove(it.L[--it.At]); 
                    if (it.Remove == null) it.At--;
                    it.L.RemoveAt(it.At); return null;
            }
            return NotHere;
        }

        object OfMap(JMap m, MethodRef f, Args a)
        {
            switch (f.Name)
            {
                case "size": return m.D.Count;
                case "isEmpty": return m.D.Count == 0;
                case "get": return m.Get(a.O[0]);
                case "getOrDefault": return m.D.ContainsKey(a.O[0] ?? JMap.Null) ? m.Get(a.O[0]) : a.O[1];
                case "put": return m.Put(a.O[0], a.O[1]);
                case "putIfAbsent": return m.Get(a.O[0]) ?? m.Put(a.O[0], a.O[1]);
                case "putAll": { var from = a.Peer<JMap>(0); foreach (object k in from.Keys()) m.Put(k, from.Get(k)); return null; }
                case "containsKey": return m.D.ContainsKey(a.O[0] ?? JMap.Null);
                case "containsValue": return m.D.Values.Any(v => Same(v, a.O[0]));
                case "remove": { object old = m.Get(a.O[0]); m.D.Remove(a.O[0] ?? JMap.Null); return old; }
                case "clear": m.D.Clear(); return null;
                case "keySet": return New("java/util/HashSet", new JSet { M = m });
                case "values": return ListOf(m.Keys().Select(m.Get));
                case "entrySet": return ListOf(m.Keys().Select(k => (object)New("java/util/Map$Entry", new Entry { M = m, K = k })));
                case "firstKey": return m.Keys().First();
                case "lastKey": return m.Keys().Last();
            }
            return NotHere;
        }

        object OfSet(JSet s, MethodRef f, Args a)
        {
            JMap m = s.M;
            switch (f.Name)
            {
                case "size": return m.D.Count;
                case "isEmpty": return m.D.Count == 0;
                case "add": { bool fresh = !m.D.ContainsKey(a.O[0] ?? JMap.Null); if (fresh) m.Put(a.O[0], Box.True); return fresh; }
                case "addAll": { int n = m.D.Count; foreach (object v in Items(a.O[0])) if (!m.D.ContainsKey(v ?? JMap.Null)) m.Put(v, Box.True); return m.D.Count > n; }
                case "contains": return m.D.ContainsKey(a.O[0] ?? JMap.Null);
                case "remove": return m.D.Remove(a.O[0] ?? JMap.Null);
                case "clear": m.D.Clear(); return null;
                case "iterator": return Iterate(m.Keys(), k => m.D.Remove(k ?? JMap.Null));
                case "first": return m.Keys().First();
                case "last": return m.Keys().Last();
                case "toArray": return OfList(new JList { L = m.Keys() }, f, a);
                case "containsAll": return Items(a.O[0]).All(v => m.D.ContainsKey(v ?? JMap.Null));
            }
            return NotHere;
        }

        // ---- static methods ----

        object Static(MethodRef f, Args a)
        {
            switch (f.Class)
            {
                case "java/lang/Math": case "java/lang/StrictMath": return Maths(f, a);
                case "java/lang/Integer": case "java/lang/Long": case "java/lang/Short": case "java/lang/Byte": case "java/lang/Boolean":
                case "java/lang/Character": case "java/lang/Float": case "java/lang/Double": return Numbers(f, a);
                case "java/lang/String":
                    if (f.Name == "valueOf" || f.Name == "copyValueOf") return Arg(f, a, 0);
                    if (f.Name == "format") return a.Count == 3 ? Format(a.S(1), Items(a.O[2]), a.Peer<CultureInfo>(0) ?? Us) : Format(a.S(0), Items(a.O[1]));
                    if (f.Name == "join") return string.Join(a.S(0), Items(a.O[1]).Select(Str));
                    break;
                case "java/lang/System":
                    switch (f.Name)
                    {
                        case "currentTimeMillis": return Millis(DateTime.UtcNow);
                        case "nanoTime": return System.Diagnostics.Stopwatch.GetTimestamp() * (1000000000L / System.Diagnostics.Stopwatch.Frequency);
                        case "arraycopy": Copy((Arr)a.O[0], a.I(1), (Arr)a.O[2], a.I(3), a.I(4)); return null;
                        case "identityHashCode": return a.O[0] == null ? 0 : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(a.O[0]);
                        case "gc": return null;
                        case "getProperty": return a.S(0) == "line.separator" ? "\n" : null;
                    }
                    break;
                case "java/lang/Enum":
                    if (f.Name == "valueOf")
                    {
                        foreach (object v in Items(Values((Cls)a.O[0]))) if (((KeyValuePair<string, int>)((Obj)v).Peer).Key == a.S(1)) return v;
                        throw vm.Error("java/lang/IllegalArgumentException", "sem " + a.S(1));
                    }
                    break;
                case "java/util/Objects":
                    switch (f.Name)
                    {
                        case "equals": return Same(a.O[0], a.O[1]);
                        case "hash": { int h = 1; foreach (object v in Items(a.O[0])) h = unchecked(31 * h + Hash(v)); return h; }
                        case "hashCode": return Hash(a.O[0]);
                        case "requireNonNull": if (a.O[0] == null) throw new NullReferenceException(); return a.O[0];
                        case "toString": return a.O[0] == null && a.Count > 1 ? a.S(1) : Str(a.O[0]);
                    }
                    break;
                case "java/util/Arrays": return Arrays(f, a);
                case "java/lang/reflect/Array":
                    if (f.Name == "newInstance") return NewArray(((Cls)a.O[0]).Name, f.Shorty[2] == 'I' ? new long[] { a.I(1) } : ((Arr)a.O[1]).P, 0);
                    if (f.Name == "getLength") return ((Arr)a.O[0]).Length;
                    break;
                case "java/util/Collections":
                    switch (f.Name)
                    {
                        case "sort": Sort(Items(a.O[0]), a.Count > 1 ? a.O[1] : null); return null;
                        case "reverse": Items(a.O[0]).Reverse(); return null;
                        case "shuffle":
                        {
                            var l = Items(a.O[0]); var random = (a.Count > 1 ? a.Peer<JRandom>(1) : null) ?? new JRandom(DateTime.Now.Ticks);
                            for (int i = l.Count; i > 1; i--) { int k = random.Next(i); object t = l[i - 1]; l[i - 1] = l[k]; l[k] = t; }
                            return null;
                        }
                        case "max": case "min":
                        {
                            Comparison<object> order = Order(a.Count > 1 ? a.O[1] : null);
                            return Items(a.O[0]).Aggregate((x, y) => order(x, y) >= 0 == (f.Name == "max") ? x : y);
                        }
                        case "emptyList": return ListOf(new object[0]);
                        case "singletonList": return ListOf(new[] { a.O[0] });
                        case "swap": { var l = Items(a.O[0]); object t = l[a.I(1)]; l[a.I(1)] = l[a.I(2)]; l[a.I(2)] = t; return null; }
                        case "addAll": { var c = a.Ob(0); bool any = false; foreach (object v in Items(a.O[1])) { var l = c.Peer as JList; if (l != null) l.L.Add(v); else ((JSet)c.Peer).M.Put(v, Box.True); any = true; } return any; }
                        case "reverseOrder": return New("java/util/Collections$ReverseComparator", null);
                    }
                    return f.Name.StartsWith("unmodifiable") || f.Name.StartsWith("synchronized") ? a.O[0] : NotHere;
                case "java/util/Calendar": case "java/util/GregorianCalendar":
                    if (f.Name == "getInstance") return New("java/util/GregorianCalendar", new CalendarData { T = DateTime.Now });
                    break;
                case "java/util/Locale": if (f.Name == "getDefault") return New("java/util/Locale", CultureInfo.CurrentCulture); break;
                case "java/lang/Thread":
                    if (f.Name == "sleep") return null;         // everything runs on one thread: sleeping would only freeze the screen
                    if (f.Name == "currentThread") return New("java/lang/Thread", new Worker());
                    break;
                case "java/text/NumberFormat": case "java/text/DateFormat": return New("java/text/DecimalFormat", f.Name == "getCurrencyInstance" ? "number:C" : f.Name == "getPercentInstance" ? "number:P0" : f.Class.EndsWith("DateFormat") ? "date:dd/MM/yyyy" : "number:#,##0.###");
            }
            return NotHere;
        }

        /// <summary>new int[3][4]: the class is the element's, the sizes go from the outside in.</summary>
        static Arr NewArray(string element, long[] sizes, int at)
        {
            string type = element.Length == 1 || element[0] == '[' ? element : "L" + element + ";";
            type = new string('[', sizes.Length - at) + type;
            var arr = new Arr(type, (int)sizes[at]);
            if (at + 1 < sizes.Length) for (int i = 0; i < arr.Length; i++) arr.O[i] = NewArray(element, sizes, at + 1);
            return arr;
        }

        static void Copy(Arr from, int at, Arr to, int dest, int n)
        {
            if (at < 0 || dest < 0 || n < 0 || at + n > from.Length || dest + n > to.Length) throw new IndexOutOfRangeException("arraycopy");
            if (from.P != null) Array.Copy(from.P, at, to.P, dest, n); else Array.Copy(from.O, at, to.O, dest, n);
        }

        object Arrays(MethodRef f, Args a)
        {
            var x = a.O[0] as Arr;
            switch (f.Name)
            {
                case "asList": return ListOf(Items(x));
                case "fill":
                {
                    int from = a.Count == 4 ? a.I(1) : 0, to = a.Count == 4 ? a.I(2) : x.Length, v = a.Count - 1;
                    for (int i = from; i < to; i++) if (x.P != null) x.P[i] = a.P[v]; else x.O[i] = a.O[v];
                    return null;
                }
                case "toString": return x == null ? "null" : "[" + string.Join(", ", Items(x).Select(Str)) + "]";
                case "sort":
                    if (x.P != null)
                    {
                        if (x.Type == "[D") { var d = x.P.Select(Bits.D).ToArray(); Array.Sort(d); for (int i = 0; i < d.Length; i++) x.P[i] = Bits.D(d[i]); }
                        else if (x.Type == "[F") { var d = x.P.Select(Bits.F).ToArray(); Array.Sort(d); for (int i = 0; i < d.Length; i++) x.P[i] = Bits.F(d[i]); }
                        else if (a.Count == 3) Array.Sort(x.P, a.I(1), a.I(2) - a.I(1)); else Array.Sort(x.P);
                    }
                    else { var l = x.O.ToList(); Sort(l, a.Count == 2 ? a.O[1] : null); l.CopyTo(x.O); }
                    return null;
                case "copyOf": { var to = new Arr(x.Type, a.I(1)); Copy(x, 0, to, 0, Math.Min(x.Length, a.I(1))); return to; }
                case "copyOfRange": { var to = new Arr(x.Type, a.I(2) - a.I(1)); Copy(x, a.I(1), to, 0, Math.Min(x.Length, a.I(2)) - a.I(1)); return to; }
                case "equals": { var y = a.O[1] as Arr; return x == y || x != null && y != null && x.Length == y.Length && (x.P != null ? x.P.SequenceEqual(y.P) : x.O.SequenceEqual(y.O, this)); }
                case "hashCode": { int h = 1; if (x == null) return 0; foreach (object v in Items(x)) h = unchecked(31 * h + Hash(v)); return h; }
            }
            return NotHere;
        }

        object Maths(MethodRef f, Args a)
        {
            char t = f.Shorty.Length > 1 ? f.Shorty[1] : 'V';
            switch (f.Name)
            {
                case "abs": return t == 'I' ? (object)(a.I(0) < 0 ? unchecked(-a.I(0)) : a.I(0)) : t == 'J' ? Math.Abs(a.L(0)) : t == 'F' ? (object)Math.Abs(a.F(0)) : Math.Abs(a.D(0));
                case "max": return t == 'I' ? (object)Math.Max(a.I(0), a.I(1)) : t == 'J' ? Math.Max(a.L(0), a.L(1)) : t == 'F' ? (object)Math.Max(a.F(0), a.F(1)) : Math.Max(a.D(0), a.D(1));
                case "min": return t == 'I' ? (object)Math.Min(a.I(0), a.I(1)) : t == 'J' ? Math.Min(a.L(0), a.L(1)) : t == 'F' ? (object)Math.Min(a.F(0), a.F(1)) : Math.Min(a.D(0), a.D(1));
                case "round": return t == 'F' ? (object)(int)Bits.ToInt(Math.Floor(a.F(0) + 0.5)) : Bits.ToLong(Math.Floor(a.D(0) + 0.5));
                case "floorMod": return t == 'I' ? (object)((a.I(0) % a.I(1) + a.I(1)) % a.I(1)) : (a.L(0) % a.L(1) + a.L(1)) % a.L(1);
                case "random": return new JRandom(System.Diagnostics.Stopwatch.GetTimestamp()).NextDouble();
                case "sqrt": return Math.Sqrt(a.D(0)); case "cbrt": return Math.Sign(a.D(0)) * Math.Pow(Math.Abs(a.D(0)), 1.0 / 3);
                case "pow": return Math.Pow(a.D(0), a.D(1)); case "exp": return Math.Exp(a.D(0));
                case "log": return Math.Log(a.D(0)); case "log10": return Math.Log10(a.D(0));
                case "sin": return Math.Sin(a.D(0)); case "cos": return Math.Cos(a.D(0)); case "tan": return Math.Tan(a.D(0));
                case "asin": return Math.Asin(a.D(0)); case "acos": return Math.Acos(a.D(0)); case "atan": return Math.Atan(a.D(0)); case "atan2": return Math.Atan2(a.D(0), a.D(1));
                case "sinh": return Math.Sinh(a.D(0)); case "cosh": return Math.Cosh(a.D(0)); case "tanh": return Math.Tanh(a.D(0));
                case "floor": return Math.Floor(a.D(0)); case "ceil": return Math.Ceiling(a.D(0)); case "rint": return Math.Round(a.D(0));
                case "hypot": return Math.Sqrt(a.D(0) * a.D(0) + a.D(1) * a.D(1)); case "signum": return t == 'F' ? (object)(float)Math.Sign(a.F(0)) : (double)Math.Sign(a.D(0));
                case "toRadians": return a.D(0) / 180 * Math.PI; case "toDegrees": return a.D(0) * 180 / Math.PI;
            }
            return NotHere;
        }

        object Numbers(MethodRef f, Args a)
        {
            string cls = f.Class.Substring(10);
            char k = cls == "Integer" ? 'I' : cls == "Long" ? 'J' : cls == "Short" ? 'S' : cls == "Byte" ? 'B' : cls == "Boolean" ? 'Z' : cls == "Character" ? 'C' : cls == "Float" ? 'F' : 'D';
            string s = a.Count > 0 ? a.O[0] as string : null;
            if (f.Name == "valueOf" || f.Name.StartsWith("parse"))
            {
                long v;
                if (f.Shorty[1] != 'L') v = a.P[0];
                else if (k == 'Z') v = s != null && s.ToLowerInvariant() == "true" ? 1 : 0;
                else if (k == 'F' || k == 'D') { double d = ParseDouble(s); v = k == 'F' ? Bits.F((float)d) : Bits.D(d); }
                else v = ParseLong(s, a.Count > 1 ? a.I(1) : 10, k);
                if (f.Name == "valueOf") return Box.Of(k, v);
                return k == 'F' ? Bits.F(v) : k == 'D' ? Bits.D(v) : k == 'Z' ? v != 0 : k == 'J' ? v : (object)(int)v;
            }
            char c = a.Count > 0 ? (char)a.P[0] : '\0';
            switch (f.Name)
            {
                case "toString": return a.Count == 2 ? Radix(a.L(0), a.I(1)) : Arg(f, a, 0);
                case "toHexString": return k == 'I' ? a.I(0).ToString("x") : a.L(0).ToString("x");
                case "toBinaryString": return k == 'I' ? Convert.ToString(a.I(0), 2) : Convert.ToString(a.L(0), 2);
                case "toOctalString": return Convert.ToString(a.I(0), 8);
                case "compare": return k == 'D' ? a.D(0).CompareTo(a.D(1)) : k == 'F' ? a.F(0).CompareTo(a.F(1)) : a.L(0).CompareTo(a.L(1));
                case "hashCode": return Box.Of(k, a.P[0]).GetHashCode();
                case "signum": return Math.Sign(a.L(0));
                case "bitCount": { int n = 0; for (ulong v = k == 'I' ? (uint)a.I(0) : (ulong)a.L(0); v != 0; v &= v - 1) n++; return n; }
                case "max": return k == 'I' ? (object)Math.Max(a.I(0), a.I(1)) : k == 'J' ? Math.Max(a.L(0), a.L(1)) : NotHere;
                case "min": return k == 'I' ? (object)Math.Min(a.I(0), a.I(1)) : k == 'J' ? Math.Min(a.L(0), a.L(1)) : NotHere;
                case "sum": return k == 'I' ? (object)unchecked(a.I(0) + a.I(1)) : k == 'J' ? a.L(0) + a.L(1) : NotHere;
                case "isNaN": return double.IsNaN(k == 'F' ? a.F(0) : a.D(0));
                case "isInfinite": return double.IsInfinity(k == 'F' ? a.F(0) : a.D(0));
                case "floatToIntBits": return a.I(0);
                case "doubleToLongBits": return a.L(0);
                case "isDigit": return char.IsDigit(c);
                case "isLetter": case "isAlphabetic": return char.IsLetter(c);
                case "isLetterOrDigit": return char.IsLetterOrDigit(c);
                case "isWhitespace": case "isSpaceChar": return char.IsWhiteSpace(c);
                case "isUpperCase": return char.IsUpper(c);
                case "isLowerCase": return char.IsLower(c);
                case "toUpperCase": return f.Shorty[0] == 'I' ? (object)(int)char.ToUpperInvariant(c) : char.ToUpperInvariant(c);
                case "toLowerCase": return f.Shorty[0] == 'I' ? (object)(int)char.ToLowerInvariant(c) : char.ToLowerInvariant(c);
                case "getNumericValue": return char.IsDigit(c) ? c - '0' : char.IsLetter(c) && c < 128 ? char.ToLowerInvariant(c) - 'a' + 10 : -1;
                case "digit": { int d = char.IsDigit(c) ? c - '0' : char.IsLetter(c) && c < 128 ? char.ToLowerInvariant(c) - 'a' + 10 : -1; return d < a.I(1) ? d : -1; }
            }
            return NotHere;
        }

        static string Radix(long v, int radix)
        {
            if (v == 0) return "0";
            var s = new StringBuilder();
            for (ulong u = v < 0 ? (ulong)-v : (ulong)v; u > 0; u /= (ulong)radix) s.Insert(0, "0123456789abcdefghijklmnopqrstuvwxyz"[(int)(u % (ulong)radix)]);
            return v < 0 ? "-" + s : s.ToString();
        }

        Exception BadNumber(string s) { return vm.Error("java/lang/NumberFormatException", s == null ? "null" : "For input string: \"" + s + "\""); }

        double ParseDouble(string s)
        {
            double v;
            if (s == null) throw new NullReferenceException();
            if (!double.TryParse(s.Trim(), NumberStyles.Float, Us, out v)) throw BadNumber(s);
            return v;
        }

        long ParseLong(string s, int radix, char k)
        {
            if (string.IsNullOrEmpty(s)) throw BadNumber(s);
            int at = s[0] == '-' || s[0] == '+' ? 1 : 0;
            if (at == s.Length) throw BadNumber(s);
            decimal v = 0;
            for (; at < s.Length; at++)
            {
                int d = s[at] >= '0' && s[at] <= '9' ? s[at] - '0' : char.IsLetter(s[at]) && s[at] < 128 ? char.ToLowerInvariant(s[at]) - 'a' + 10 : 99;
                if (d >= radix || v > long.MaxValue) throw BadNumber(s);
                v = v * radix + d;
            }
            if (s[0] == '-') v = -v;
            decimal lo = k == 'I' ? int.MinValue : k == 'S' ? short.MinValue : k == 'B' ? sbyte.MinValue : long.MinValue;
            if (v < lo || v > -lo - 1) throw BadNumber(s);
            return (long)v;
        }

        /// <summary>String.format, for the conversions apps use: d s f x X c b e n % with width, precision and flags.</summary>
        public string Format(string pattern, IList<object> args, CultureInfo culture = null)
        {
            culture = culture ?? CultureInfo.CurrentCulture;
            var s = new StringBuilder();
            int next = 0;
            for (int i = 0; i < pattern.Length; i++)
            {
                if (pattern[i] != '%') { s.Append(pattern[i]); continue; }
                int start = ++i;
                while (i < pattern.Length && char.IsDigit(pattern[i])) i++;
                int index = -1;
                if (i < pattern.Length && pattern[i] == '$') { index = int.Parse(pattern.Substring(start, i - start)) - 1; start = ++i; } else i = start;
                while (i < pattern.Length && "-+ 0,#(".IndexOf(pattern[i]) >= 0) i++;
                string flags = pattern.Substring(start, i - start);
                int width = 0, precision = -1;
                while (i < pattern.Length && char.IsDigit(pattern[i])) width = width * 10 + pattern[i++] - '0';
                if (i < pattern.Length && pattern[i] == '.') { precision = 0; i++; while (i < pattern.Length && char.IsDigit(pattern[i])) precision = precision * 10 + pattern[i++] - '0'; }
                if (i >= pattern.Length) throw vm.Error("java/lang/IllegalArgumentException", "formato incompleto: " + pattern);
                char kind = pattern[i];
                if (kind == 'n') { s.Append('\n'); continue; }
                string text;
                if (kind == '%') text = "%";
                else
                {
                    int at = index >= 0 ? index : next++;
                    if (at >= args.Count) throw vm.Error("java/lang/IllegalArgumentException", "falta argumento para " + pattern);
                    object v = args[at];
                    var b = v as Box;
                    switch (char.ToLowerInvariant(kind))
                    {
                        case 'd': text = b == null ? "null" : b.V.ToString(flags.Contains(",") ? "N0" : "D", culture); break;
                        case 'f': text = b == null ? "null" : b.Number.ToString((flags.Contains(",") ? "N" : "F") + (precision < 0 ? 6 : precision), culture); break;
                        case 'e': text = b == null ? "null" : b.Number.ToString("0." + new string('0', precision < 0 ? 6 : precision) + "e+00", culture); break;
                        case 'x': text = b == null ? "null" : b.K == 'J' ? b.V.ToString("x") : ((int)b.V).ToString("x"); break;
                        case 'c': text = b == null ? "null" : ((char)b.V).ToString(); break;
                        case 'b': text = b == null ? (v != null ? "true" : "false") : Str(b); break;
                        case 's': text = Str(v); if (precision >= 0 && text.Length > precision) text = text.Substring(0, precision); break;
                        default: throw vm.Error("java/lang/IllegalArgumentException", "formato %" + kind);
                    }
                    if (flags.Contains("+") && b != null && b.Number >= 0 && "df".IndexOf(kind) >= 0) text = "+" + text;
                    if (char.IsUpper(kind)) text = text.ToUpperInvariant();
                }
                if (text.Length < width)
                {
                    if (flags.Contains("-")) text = text.PadRight(width);
                    else if (flags.Contains("0")) { bool sign = text.StartsWith("-") || text.StartsWith("+"); text = (sign ? text.Substring(0, 1) : "") + text.Substring(sign ? 1 : 0).PadLeft(width - (sign ? 1 : 0), '0'); }
                    else text = text.PadLeft(width);
                }
                s.Append(text);
            }
            return s.ToString();
        }
    }

    /// <summary>java.util.Random: the same numbers as Java for the same seed.</summary>
    public sealed class JRandom
    {
        long seed;
        double spare; bool hasSpare;
        public JRandom(long s) { seed = (s ^ 0x5DEECE66DL) & (1L << 48) - 1; }
        int Bits(int n) { seed = unchecked(seed * 0x5DEECE66DL + 0xBL) & (1L << 48) - 1; return (int)(seed >> 48 - n); }
        public int Next(int bound)
        {
            if (bound <= 0) throw new ArgumentOutOfRangeException("bound");
            int r = Bits(31), m = bound - 1;
            if ((bound & m) == 0) return (int)(bound * (long)r >> 31);
            for (int u = r; unchecked(u - (r = u % bound) + m) < 0; u = Bits(31)) { }
            return r;
        }
        public double NextDouble() { return (((long)Bits(26) << 27) + Bits(27)) * (1.0 / (1L << 53)); }
        public object Call(MethodRef f, Args a)
        {
            switch (f.Name)
            {
                case "nextInt": return a.Count == 0 ? Bits(32) : a.Count == 1 ? Next(a.I(0)) : a.I(0) + Next(a.I(1) - a.I(0));
                case "nextBoolean": return Bits(1) != 0;
                case "nextDouble": return NextDouble();
                case "nextFloat": return Bits(24) / (float)(1 << 24);
                case "nextLong": return unchecked(((long)Bits(32) << 32) + Bits(32));
                case "nextGaussian":
                    if (hasSpare) { hasSpare = false; return spare; }
                    double x, y, s;
                    do { x = 2 * NextDouble() - 1; y = 2 * NextDouble() - 1; s = x * x + y * y; } while (s >= 1 || s == 0);
                    double k = Math.Sqrt(-2 * Math.Log(s) / s);
                    spare = y * k; hasSpare = true;
                    return x * k;
                case "setSeed": seed = (a.L(0) ^ 0x5DEECE66DL) & (1L << 48) - 1; return null;
            }
            return null;
        }
    }
}

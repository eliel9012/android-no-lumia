// Android apps for Windows 10 Mobile. © Eliel 2026
// Android's classes as small apps use them; behaviour follows the framework's documentation.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Droid
{
    /// <summary>Peers of the classes that are only constants or singletons.</summary>
    public sealed class Marker { public readonly string Name; public Marker(string name) { Name = name; } }
    /// <summary>A framework object that is just public fields: DisplayMetrics, ApplicationInfo...</summary>
    public sealed class Bag { public readonly Dictionary<string, object> F = new Dictionary<string, object>(); }

    public sealed partial class Java
    {
        public AppRun App;                  // null when only the engine runs

        readonly Dictionary<string, Obj> constants = new Dictionary<string, Obj>();

        // ---- the class tree ----

        static readonly string[] Libraries = { "androidx/appcompat/", "androidx/activity/", "androidx/fragment/", "android/support/v7/", "android/support/v4/app/", "androidx/core/app/ComponentActivity" };

        /// <summary>Android's own libraries inside the APK: we answer for them instead of interpreting them.</summary>
        public static bool Replaced(string name)
        {
            foreach (string p in Libraries) if (name.StartsWith(p, StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>The framework class a library class stands for, or null.</summary>
        static string Shim(string name)
        {
            if (!name.StartsWith("androidx/", StringComparison.Ordinal) && !name.StartsWith("android/support/", StringComparison.Ordinal) && !name.StartsWith("com/google/android/material/", StringComparison.Ordinal)) return null;
            string last = name.Substring(name.LastIndexOf('/') + 1);
            if (last == "AppCompatActivity" || last == "ActionBarActivity" || last == "FragmentActivity" || last == "ComponentActivity") return "android/app/Activity";
            if (last == "AlertDialog") return "android/app/AlertDialog";
            if (last == "AlertDialog$Builder") return "android/app/AlertDialog$Builder";
            if (last.StartsWith("AppCompat", StringComparison.Ordinal)) last = last.Substring(9);
            if (last == "SwitchCompat" || last == "SwitchMaterial") last = "Switch";
            if (last == "MaterialButton") last = "Button";
            if (last == "TextInputEditText") last = "EditText";
            if (last == "FloatingActionButton") last = "ImageButton";
            if (last == "Toolbar" || last == "LinearLayoutCompat" || last == "TextInputLayout") last = "LinearLayout";
            if (last == "CardView" || last == "CoordinatorLayout" || last == "NestedScrollView") last = last == "NestedScrollView" ? "ScrollView" : "FrameLayout";
            if (last == "ConstraintLayout") last = "RelativeLayout";
            if (ViewKinds.Contains(last)) return "android/widget/" + last;
            return null;
        }

        static readonly HashSet<string> ViewKinds = new HashSet<string> {
            "TextView", "Button", "EditText", "ImageView", "ImageButton", "CheckBox", "RadioButton", "ToggleButton", "Switch", "ProgressBar", "SeekBar", "RatingBar",
            "LinearLayout", "FrameLayout", "RelativeLayout", "GridLayout", "TableLayout", "TableRow", "RadioGroup", "ScrollView", "HorizontalScrollView",
            "ListView", "GridView", "Spinner", "Space", "AutoCompleteTextView", "CheckedTextView", "Chronometer" };

        /// <summary>"TextView" to "android/widget/TextView".</summary>
        public static string ViewClass(string kind)
        {
            if (kind == "View" || kind == "ViewGroup" || kind == "SurfaceView") return "android/view/" + kind;
            if (kind == "WebView") return "android/webkit/WebView";
            return "android/widget/" + kind;
        }

        /// <summary>The closest widget a class descends from.</summary>
        public string KindOf(Cls c)
        {
            for (; c != null; c = c.Super)
            {
                if (c.Def != null) continue;
                string last = c.Name.Substring(c.Name.LastIndexOf('/') + 1);
                if (ViewKinds.Contains(last) || last == "View" || last == "ViewGroup" || last == "SurfaceView" || last == "WebView") return last;
                string shim = Shim(c.Name);
                if (shim != null) return shim.Substring(shim.LastIndexOf('/') + 1);
            }
            return "View";
        }

        public Obj Constant(string cls, string name, object peer)
        {
            Obj o;
            string key = cls + "." + name;
            if (!constants.TryGetValue(key, out o)) constants[key] = o = New(cls, peer);
            return o;
        }

        // ---- fields ----

        static readonly Dictionary<string, string> Enums = new Dictionary<string, string> {
            { "android/graphics/Paint$Style", "FILL,STROKE,FILL_AND_STROKE" }, { "android/graphics/Paint$Align", "LEFT,CENTER,RIGHT" },
            { "android/graphics/Paint$Cap", "BUTT,ROUND,SQUARE" }, { "android/graphics/Paint$Join", "MITER,ROUND,BEVEL" },
            { "android/widget/ImageView$ScaleType", "MATRIX,FIT_XY,FIT_START,FIT_CENTER,FIT_END,CENTER,CENTER_CROP,CENTER_INSIDE" },
            { "android/graphics/Bitmap$Config", "ALPHA_8,RGB_565,ARGB_4444,ARGB_8888" }, { "android/graphics/Path$Direction", "CW,CCW" },
            { "java/util/concurrent/TimeUnit", "NANOSECONDS,MICROSECONDS,MILLISECONDS,SECONDS,MINUTES,HOURS,DAYS" } };

        object AndroidField(FieldRef f, object self)
        {
            if (self != null) return InstanceField(f, self as Obj);
            string cls = f.Class, name = f.Name;
            switch (cls)
            {
                case "android/os/Build$VERSION":
                    if (name == "SDK_INT") return 19;
                    if (name == "RELEASE") return "4.4";
                    if (name == "SDK") return "19";
                    break;
                case "android/os/Build":
                    if (name == "MODEL") return "Lumia 640";
                    if (name == "MANUFACTURER" || name == "BRAND") return "Microsoft";
                    return "lumia";
                case "android/graphics/Typeface":
                    return Constant(cls, name, new FontFace { Bold = name.EndsWith("BOLD") });
                case "org/json/JSONObject": if (name == "NULL") return JsonNull(); break;
                case "java/nio/charset/StandardCharsets": return name.Replace('_', '-');
                case "android/net/Uri": if (name == "EMPTY") return New("android/net/Uri", new Link { Text = "" }); break;
                case "android/os/AsyncTask": return Constant("java/util/concurrent/Executor", "shared", new Executor());
                case "java/util/Locale": return New("java/util/Locale", System.Globalization.CultureInfo.InvariantCulture);
            }
            if (f.Type == cls)
            {
                string all;
                int at = Enums.TryGetValue(cls, out all) ? Array.IndexOf(all.Split(','), name) : 0;
                return Constant(cls, name, new KeyValuePair<string, int>(name, at));
            }
            LackField(f);
            return null;
        }

        object LackField(FieldRef f)
        {
            string name = f.Class.Replace('/', '.') + "." + f.Name;
            int n;
            Missing.TryGetValue(name, out n);
            Missing[name] = n + 1;
            return null;
        }

        object InstanceField(FieldRef f, Obj o)
        {
            object p = o == null ? null : o.Peer, v;
            var bag = p as Bag;
            if (bag != null && bag.F.TryGetValue(f.Name, out v)) return v;
            var lp = p as LayoutHolder;
            if (lp != null)
                switch (f.Name)
                {
                    case "width": return (int)lp.V.Width;
                    case "height": return (int)lp.V.Height;
                    case "weight": return (float)lp.V.Weight;
                    case "gravity": return lp.V.LayoutGravity;
                    case "leftMargin": return (int)lp.V.Margin[0];
                    case "topMargin": return (int)lp.V.Margin[1];
                    case "rightMargin": return (int)lp.V.Margin[2];
                    case "bottomMargin": return (int)lp.V.Margin[3];
                }
            var rc = p as Box4;
            if (rc != null)
                switch (f.Name)
                {
                    case "left": case "x": return f.Type == "I" ? (object)(int)rc.L : (float)rc.L;
                    case "top": case "y": return f.Type == "I" ? (object)(int)rc.T : (float)rc.T;
                    case "right": return f.Type == "I" ? (object)(int)rc.R : (float)rc.R;
                    case "bottom": return f.Type == "I" ? (object)(int)rc.B : (float)rc.B;
                }
            var m = p as Msg;
            if (m != null)
                switch (f.Name)
                {
                    case "what": return m.What;
                    case "arg1": return m.Arg1;
                    case "arg2": return m.Arg2;
                    case "obj": return m.Value;
                }
            return LackField(f);
        }

        public void SetField(FieldRef f, object self, long p, object o)
        {
            var obj = self as Obj;
            object peer = obj == null ? null : obj.Peer;
            double number = f.Type == "F" ? Bits.F(p) : f.Type == "D" ? Bits.D(p) : p;
            var bag = peer as Bag;
            if (bag != null) { bag.F[f.Name] = f.Type == "F" ? (float)number : f.Type == "I" ? (object)(int)p : o; return; }
            var lp = peer as LayoutHolder;
            if (lp != null)
            {
                switch (f.Name)
                {
                    case "width": lp.V.Width = number; break;
                    case "height": lp.V.Height = number; break;
                    case "weight": lp.V.Weight = number; break;
                    case "gravity": lp.V.LayoutGravity = (int)p; break;
                    case "leftMargin": lp.V.Margin[0] = number; break;
                    case "topMargin": lp.V.Margin[1] = number; break;
                    case "rightMargin": lp.V.Margin[2] = number; break;
                    case "bottomMargin": lp.V.Margin[3] = number; break;
                }
                lp.V.Touch("layout");
                return;
            }
            var rc = peer as Box4;
            if (rc != null)
            {
                if (f.Name == "left" || f.Name == "x") rc.L = number;
                else if (f.Name == "top" || f.Name == "y") rc.T = number;
                else if (f.Name == "right") rc.R = number;
                else if (f.Name == "bottom") rc.B = number;
                return;
            }
            var m = peer as Msg;
            if (m != null)
            {
                if (f.Name == "what") m.What = (int)p; else if (f.Name == "arg1") m.Arg1 = (int)p; else if (f.Name == "arg2") m.Arg2 = (int)p; else if (f.Name == "obj") m.Value = o;
                return;
            }
            LackField(f);
        }

        // ---- dispatch ----

        object Android(Obj o, MethodRef f, Args a)
        {
            if (f.Name == "<init>") return Create(o, f, a);
            object p = o.Peer;
            object r = NotHere;
            if (p is ViewPeer) r = OfView((ViewPeer)p, f, a);
            else if (p is StackEntry) r = OfActivity((StackEntry)p, f, a);
            else if (p is Adapter) r = OfAdapter((Adapter)p, f, a);
            else if (p is Link) r = OfLink((Link)p, f, a);
            else if (p is IntentData) r = OfIntent(o, (IntentData)p, f, a);
            else if (p is Extras) r = OfExtras((Extras)p, f, a);
            else if (p is Prefs) r = OfPrefs((Prefs)p, f, a);
            else if (p is PrefsEditor) r = OfEditor(o, (PrefsEditor)p, f, a);
            else if (p is LayoutHolder) r = OfLayout((LayoutHolder)p, f, a);
            else if (p is DialogBuilder) r = OfBuilder(o, (DialogBuilder)p, f, a);
            else if (p is DialogState) r = OfDialog(o, (DialogState)p, f, a);
            else if (p is ToastData) r = OfToast((ToastData)p, f, a);
            else if (p is HandlerData) r = OfHandler(o, (HandlerData)p, f, a);
            else if (p is Msg) r = OfMessage(o, (Msg)p, f, a);
            else if (p is Executor) r = OfExecutor((Executor)p, f, a);
            else if (p is Clockwork) r = OfClockwork(o, (Clockwork)p, f, a);
            else if (p is MenuList) r = OfMenu((MenuList)p, f, a);
            else if (p is MenuEntry) r = OfMenuItem(o, (MenuEntry)p, f, a);
            else if (p is EditableText) r = OfEditable(o, (EditableText)p, f, a);
            else if (p is ByteStream) r = OfStream((ByteStream)p, f, a);
            else if (p is FileName) r = OfFile((FileName)p, f, a);
            else if (p is Json) r = OfJson(o, (Json)p, f, a);
            else if (p is PaintData) r = OfPaint((PaintData)p, f, a);
            else if (p is Drawing) r = OfCanvas((Drawing)p, f, a);
            else if (p is Box4) r = OfRect((Box4)p, f, a);
            else if (p is Outline) r = OfPath((Outline)p, f, a);
            else if (p is Picture) r = OfBitmap((Picture)p, f, a);
            else if (p is Affine) r = OfMatrix((Affine)p, f, a);
            else if (p is TouchEvent) r = OfTouch((TouchEvent)p, f, a);
            else if (p is Picked) r = OfDrawable((Picked)p, f, a);
            else if (p is Marker) r = OfMarker((Marker)p, f, a);
            if (r == NotHere && (p is StackEntry || p is Marker && ((Marker)p).Name == "context")) r = OfContext(o, f, a);
            if (r == NotHere) r = Common(o, f, a);
            return r;
        }

        object OfLink(Link u, MethodRef f, Args a)
        {
            string s = u.Text;
            int colon = s.IndexOf(':');
            switch (f.Name)
            {
                case "toString": return s;
                case "getScheme": return colon < 0 ? null : s.Substring(0, colon);
                case "getSchemeSpecificPart": return s.Substring(colon + 1);
                case "getPath": case "getHost": case "getQuery": case "getLastPathSegment":
                {
                    Uri uri;
                    if (!Uri.TryCreate(s, UriKind.Absolute, out uri)) return null;
                    if (f.Name == "getHost") return uri.Host;
                    if (f.Name == "getQuery") return uri.Query.Length == 0 ? null : uri.Query.Substring(1);
                    string path = Uri.UnescapeDataString(uri.AbsolutePath);
                    return f.Name == "getPath" ? path : path.Substring(path.TrimEnd('/').LastIndexOf('/') + 1).TrimEnd('/');
                }
            }
            return NotHere;
        }

        /// <summary>Methods whose answer does not depend on the object.</summary>
        object Common(Obj o, MethodRef f, Args a)
        {
            // the app's subclasses of TimerTask and friends calling their parent
            if (f.Name == "cancel" && vm.Is(o.C, "java/util/TimerTask")) { o.Peer = "cancelled"; return true; }
            return NotHere;
        }

        object AndroidStatic(MethodRef f, Args a)
        {
            if (vm.InApp(f.Class))
            {
                // a static of the framework called through the app's subclass
                Cls c = vm.Class(f.Class);
                while (c != null && c.Def != null) c = c.Super;
                if (c == null) return NotHere;
                var up = new MethodRef { Class = c.Name, Name = f.Name, Sig = f.Sig, Shorty = f.Shorty };
                object r = Static(up, a);
                return r == NotHere ? AndroidStatic(up, a) : r;
            }
            string cls = f.Class;
            if (Shim(cls) != null) cls = Shim(cls);
            switch (cls)
            {
                case "android/util/Log":
                    if (f.Name == "isLoggable") return false;
                    if (f.Name == "getStackTraceString") return a.O[0] == null ? "" : Describe(a.Ob(0));
                    Log.Add(f.Name + "/" + Str(a.O[a.Count > 2 && f.Name == "println" ? 1 : 0]) + ": " + (a.Count > 1 ? Str(a.O[a.Count > 2 && f.Name == "println" ? 2 : 1]) : ""));
                    return 0;
                case "android/graphics/Color": return Colors(f, a);
                case "android/text/TextUtils":
                    switch (f.Name)
                    {
                        case "isEmpty": return a.O[0] == null || Str(a.O[0]).Length == 0;
                        case "join": return string.Join(Str(a.O[0]), Items(a.O[1]).Select(Str));
                        case "equals": return a.O[0] == null ? a.O[1] == null : a.O[1] != null && Str(a.O[0]) == Str(a.O[1]);
                        case "isDigitsOnly": return Str(a.O[0]).All(char.IsDigit);
                        case "htmlEncode": return Str(a.O[0]).Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
                    }
                    break;
                case "android/text/Html": if (f.Name == "fromHtml") return PlainText(a.S(0)); break;
                case "android/net/Uri":
                    if (f.Name == "parse") return New("android/net/Uri", new Link { Text = a.S(0) });
                    if (f.Name == "encode") return Uri.EscapeDataString(a.S(0));
                    if (f.Name == "decode") return Uri.UnescapeDataString(a.S(0));
                    if (f.Name == "fromFile") return New("android/net/Uri", new Link { Text = "file:" + Str(a.O[0]) });
                    break;
                case "java/net/URLEncoder": return Uri.EscapeDataString(a.S(0)).Replace("%20", "+");
                case "java/net/URLDecoder": return Uri.UnescapeDataString(a.S(0).Replace('+', ' '));
                case "android/app/ProgressDialog": if (f.Name == "show") return ShowProgress(f, a); break;
                case "android/widget/Toast": if (f.Name == "makeText") return New("android/widget/Toast", new ToastData { Text = a.O[1] == null || f.Shorty[2] == 'L' ? Str(a.O[1]) : App.TextOf(a.I(1)) }); break;
                case "android/view/LayoutInflater": if (f.Name == "from") return Constant("android/view/LayoutInflater", "it", new Marker("inflater")); break;
                case "android/view/View": if (f.Name == "inflate") return App.Inflate(a.I(1), a.Ob(2), a.O[2] != null).Self; if (f.Name == "generateViewId") return App.NewId(); break;
                case "android/os/Looper": return Constant("android/os/Looper", "main", new Marker("looper"));
                case "android/os/SystemClock":
                    if (f.Name == "sleep") return null;
                    return Uptime();
                case "android/os/Message": return New("android/os/Message", new Msg { Target = a.Count > 0 ? a.Ob(0) : null });
                case "android/os/Process": if (f.Name == "killProcess") { App.Quit(); return null; } return 1;
                case "android/graphics/BitmapFactory": return Decode(f, a);
                case "android/graphics/Bitmap": return MakeBitmap(f, a);
                case "android/graphics/Typeface":
                {
                    var face = a.Count > 1 && f.Shorty[2] == 'I' ? a.I(1) : 0;
                    var from = a.Count > 0 && f.Shorty[1] == 'L' ? a.Peer<FontFace>(0) : null;
                    return New("android/graphics/Typeface", new FontFace { Bold = (face & 1) != 0 || from != null && from.Bold, Italic = (face & 2) != 0 || from != null && from.Italic });
                }
                case "android/view/animation/AnimationUtils": return New("android/view/animation/Animation", new Marker("animation"));
                case "android/preference/PreferenceManager": if (f.Name == "getDefaultSharedPreferences") return App.Preferences(App.Package + "_preferences"); break;
                case "java/util/concurrent/Executors": return New("java/util/concurrent/ExecutorService", new Executor());
                case "java/lang/Runtime": return Constant("java/lang/Runtime", "it", new Marker("runtime"));
                case "android/content/Intent": if (f.Name == "createChooser") return a.O[0]; break;
                case "android/util/TypedValue":
                    if (f.Name == "applyDimension") return (float)(a.F(1) * (a.I(0) == 3 ? 160.0 / 72 : a.I(0) == 4 ? 160 : a.I(0) == 5 ? 160 / 25.4 : 1));
                    break;
            }
            return NotHere;
        }

        static long Uptime() { return System.Diagnostics.Stopwatch.GetTimestamp() * 1000 / System.Diagnostics.Stopwatch.Frequency; }

        static uint Argb(int a, int r, int g, int b) { return (uint)((a & 255) << 24 | (r & 255) << 16 | (g & 255) << 8 | b & 255); }

        static readonly Dictionary<string, uint> ColorNames = new Dictionary<string, uint> {
            { "black", 0xff000000 }, { "darkgray", 0xff444444 }, { "gray", 0xff888888 }, { "grey", 0xff888888 }, { "lightgray", 0xffcccccc }, { "white", 0xffffffff },
            { "red", 0xffff0000 }, { "green", 0xff00ff00 }, { "blue", 0xff0000ff }, { "yellow", 0xffffff00 }, { "cyan", 0xff00ffff }, { "magenta", 0xffff00ff } };

        object Colors(MethodRef f, Args a)
        {
            switch (f.Name)
            {
                case "rgb": return (int)Argb(255, a.I(0), a.I(1), a.I(2));
                case "argb": return (int)Argb(a.I(0), a.I(1), a.I(2), a.I(3));
                case "alpha": return a.I(0) >> 24 & 255;
                case "red": return a.I(0) >> 16 & 255;
                case "green": return a.I(0) >> 8 & 255;
                case "blue": return a.I(0) & 255;
                case "parseColor":
                {
                    string s = a.S(0);
                    uint v;
                    if (s.StartsWith("#") && (s.Length == 7 || s.Length == 9) && uint.TryParse(s.Substring(1), System.Globalization.NumberStyles.HexNumber, Us, out v))
                        return (int)(s.Length == 7 ? v | 0xff000000 : v);
                    if (ColorNames.TryGetValue(s.ToLowerInvariant(), out v)) return (int)v;
                    throw vm.Error("java/lang/IllegalArgumentException", "Unknown color");
                }
                case "HSVToColor":
                {
                    var hsv = (Arr)a.O[a.Count - 1];
                    double h = Bits.F(hsv.P[0]) / 60, s = Bits.F(hsv.P[1]), v = Bits.F(hsv.P[2]);
                    Func<double, int> channel = n => { double k = (n + h) % 6; return (int)Math.Round(255 * (v - v * s * Math.Max(0, Math.Min(Math.Min(k, 4 - k), 1)))); };
                    return (int)Argb(a.Count > 1 ? a.I(0) : 255, channel(5), channel(3), channel(1));
                }
            }
            return NotHere;
        }

        public static string PlainText(string html)
        {
            if (html == null) return "";
            var s = System.Text.RegularExpressions.Regex.Replace(html, "\\s+", " ");
            s = System.Text.RegularExpressions.Regex.Replace(s, "<br\\s*/?>|</p>|</div>|</h\\d>|</li>", "\n", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            s = System.Text.RegularExpressions.Regex.Replace(s, "<[^>]*>", "");
            s = s.Replace("&nbsp;", " ").Replace("&lt;", "<").Replace("&gt;", ">").Replace("&quot;", "\"").Replace("&apos;", "'").Replace("&amp;", "&");
            return s.TrimEnd('\n');
        }

        string PeerString(Obj o)
        {
            var e = o.Peer as EditableText;
            if (e != null) return e.Text;
            var u = o.Peer as Link;
            if (u != null) return u.Text;
            var j = o.Peer as Json;
            if (j != null) return WriteJson(o, -1, 0);
            var f = o.Peer as FileName;
            if (f != null) return f.Path;
            return null;
        }
    }

    public sealed class Link { public string Text; }
    public sealed class FontFace { public bool Bold, Italic; }
}

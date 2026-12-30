// Android apps for Windows 10 Mobile. © Eliel 2026
// Context, Activity, Intent, Bundle, SharedPreferences, files and Resources.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Droid
{
    public sealed class IntentData
    {
        public string Action, Target, Data, Type;
        public int Flags;
        public Extras Extras = new Extras();
    }

    public sealed class Extras { public readonly Dictionary<string, object> D = new Dictionary<string, object>(); }

    public sealed class Prefs
    {
        public readonly Dictionary<string, object> D = new Dictionary<string, object>();
        public List<Obj> Listeners = new List<Obj>();
        public IHost Host; public string File;

        static string Escape(string s) { return s.Replace("\\", "\\\\").Replace("\t", "\\t").Replace("\n", "\\n").Replace("\r", "\\r").Replace("\u001f", "\\u"); }
        static string Unescape(string s)
        {
            var b = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] != '\\' || i + 1 == s.Length) { b.Append(s[i]); continue; }
                char c = s[++i];
                b.Append(c == 't' ? '\t' : c == 'n' ? '\n' : c == 'r' ? '\r' : c == 'u' ? '\u001f' : c);
            }
            return b.ToString();
        }

        public static Prefs Load(Java j, IHost host, string file)
        {
            var p = new Prefs { Host = host, File = file };
            byte[] data = host.Load(file);
            if (data == null) return p;
            foreach (string line in Encoding.UTF8.GetString(data, 0, data.Length).Split('\n'))
            {
                var part = line.Split('\t');
                if (part.Length != 3 || part[0].Length != 1) continue;
                string key = Unescape(part[1]), text = part[2];
                char k = part[0][0];
                long n;
                if (k == 's') p.D[key] = Unescape(text);
                else if (k == 'S')
                {
                    var set = new JMap(j);
                    if (text.Length > 0) foreach (string item in text.Split('\u001f')) set.Put(Unescape(item), Box.True);
                    p.D[key] = j.New("java/util/HashSet", new JSet { M = set });
                }
                else if (long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) p.D[key] = Box.Of(k, n);
            }
            return p;
        }

        public void Save()
        {
            var s = new StringBuilder();
            foreach (var e in D)
            {
                var box = e.Value as Box;
                var set = e.Value is Obj ? ((Obj)e.Value).Peer as JSet : null;
                if (box != null) s.Append(box.K).Append('\t').Append(Escape(e.Key)).Append('\t').Append(box.V.ToString(CultureInfo.InvariantCulture));
                else if (set != null) s.Append("S\t").Append(Escape(e.Key)).Append('\t').Append(string.Join("\u001f", set.M.Keys().Select(v => Escape(v as string ?? ""))));
                else if (e.Value is string) s.Append("s\t").Append(Escape(e.Key)).Append('\t').Append(Escape((string)e.Value));
                else continue;
                s.Append('\n');
            }
            Host.Save(File, Encoding.UTF8.GetBytes(s.ToString()));
        }
    }

    public sealed class PrefsEditor
    {
        public Prefs P;
        public readonly Dictionary<string, object> Put = new Dictionary<string, object>();   // null: remove
        public bool Clear;
    }

    public sealed partial class AppRun
    {
        static readonly Dictionary<int, string[]> SystemStrings = new Dictionary<int, string[]> {
            { 0x0104000a, new[] { "OK", "OK" } }, { 0x01040000, new[] { "Cancelar", "Cancel" } },
            { 0x01040013, new[] { "Sim", "Yes" } }, { 0x01040009, new[] { "Não", "No" } } };

        static readonly Dictionary<int, uint> SystemColors = new Dictionary<int, uint> {
            { 0x0106000c, 0xff000000 }, { 0x0106000b, 0xffffffff }, { 0x0106000d, 0x00000000 }, { 0x01060000, 0xffaaaaaa }, { 0x0106000e, 0xff000000 }, { 0x0106000f, 0xfff3f3f3 },
            { 0x01060012, 0xff33b5e5 }, { 0x01060013, 0xff0099cc }, { 0x01060014, 0xff99cc00 }, { 0x01060015, 0xff669900 }, { 0x01060016, 0xffff4444 }, { 0x01060017, 0xffcc0000 },
            { 0x01060018, 0xffffbb33 }, { 0x01060019, 0xffff8800 }, { 0x0106001b, 0xff00ddff } };

        /// <summary>A value with its references followed, the framework's included.</summary>
        internal ResValue Value(ResValue v, out int id)
        {
            id = 0;
            if (v.Type != 1) return v;
            id = v.Data;
            if (id >> 24 != 1) return Res.Get(id);
            uint color;
            string[] text;
            if (SystemColors.TryGetValue(id, out color)) return new ResValue { Type = 0x1c, Data = unchecked((int)color) };
            if (SystemStrings.TryGetValue(id, out text)) return new ResValue { Type = 3, Text = text[Host.Language == "pt" ? 0 : 1] };
            return new ResValue();
        }

        internal ResValue Get(int id)
        {
            int ignored;
            return Value(new ResValue { Type = 1, Data = id }, out ignored);
        }

        internal string TextOf(int id)
        {
            var v = Get(id);
            if (v.Type == 0) throw Vm.Error("java/lang/RuntimeException", "recurso de texto 0x" + id.ToString("x8") + " não existe");
            return ResourceTable.Text(v);
        }

        internal uint? ColorOf(ResValue v)
        {
            int id;
            v = Value(v, out id);
            if (v.IsColor || v.Type == 0x10 || v.Type == 0x11) return unchecked((uint)v.Data);
            if (v.Type == 3 && v.Text.EndsWith(".xml")) { var d = FromXml(v.Text); return d == null ? (uint?)null : d.Color; }
            return null;
        }

        /// <summary>A colour or a picture: what a background or an ImageView can show.</summary>
        internal Picked Drawable(int id) { return Drawable(new ResValue { Type = 1, Data = id }); }

        internal Picked Drawable(ResValue v)
        {
            int id;
            var r = Value(v, out id);
            if (r.IsColor) return new Picked { Color = unchecked((uint)r.Data) };
            if (r.Type != 3) return null;
            if (r.Text.EndsWith(".xml")) return FromXml(r.Text);
            byte[] data = File(r.Text);
            return data == null ? null : new Picked { Image = data, Density = id == 0 ? 160 : Res.Density(id) };
        }

        /// <summary>Shapes and selectors become their plain colour or their normal state's picture.</summary>
        Picked FromXml(string path)
        {
            byte[] raw = File(path);
            return raw == null ? null : FromXml(BinaryXml.Read(raw), 0);
        }

        Picked FromXml(XmlNode n, int depth)
        {
            if (depth > 4) return null;
            ResValue v;
            if (n.Name == "shape")
            {
                var solid = n.First("solid");
                if (solid != null && solid.Attr.TryGetValue("color", out v)) return new Picked { Color = ColorOf(v) };
                var gradient = n.First("gradient");
                if (gradient != null && gradient.Attr.TryGetValue("startColor", out v)) return new Picked { Color = ColorOf(v) };
                return null;
            }
            if (n.Attr.TryGetValue("drawable", out v) || n.Attr.TryGetValue("src", out v) || n.Attr.TryGetValue("color", out v)) return Drawable(v);
            // the last item of a selector or list is the plain one
            for (int i = n.Kids.Count - 1; i >= 0; i--)
            {
                var found = FromXml(n.Kids[i], depth + 1);
                if (found != null) return found;
            }
            return null;
        }

        internal void Paint(View v, Picked d)
        {
            v.Background = d == null ? null : d.Color;
            v.BackgroundImage = d == null ? null : d.Image;
            v.Touch("style");
        }

        internal void Picture(ViewPeer p, Picked d)
        {
            View v = p.V;
            v.Image = d == null ? null : d.Image;
            if (d != null && d.Image == null && d.Color != null) v.Background = d.Color;
            if (d != null) p.ImageDensity = d.Density;
            SizeByImage(p);
            v.Touch("image");
        }

        /// <summary>A wrap_content picture takes its size in dp from its pixels and folder density.</summary>
        internal void SizeByImage(ViewPeer p)
        {
            View v = p.V;
            int w, h;
            if (v.Image == null || !(p.SizedByImage || v.Width == -2 && v.Height == -2) || !Java.ImageSize(v.Image, out w, out h)) return;
            p.SizedByImage = true;
            v.Width = w * 160.0 / p.ImageDensity + v.Padding[0] + v.Padding[2];
            v.Height = h * 160.0 / p.ImageDensity + v.Padding[1] + v.Padding[3];
        }
    }

    /// <summary>A drawable: a colour or a bitmap file.</summary>
    public sealed class Picked { public uint? Color; public byte[] Image; public int Density = 160; }

    public sealed partial class Java
    {
        static object Widen(object v) { return v; }

        object OfContext(Obj o, MethodRef f, Args a)
        {
            switch (f.Name)
            {
                // the parent's side of an Application or Service
                case "onCreate": case "onTerminate": case "onLowMemory": case "onTrimMemory": case "onConfigurationChanged": case "attachBaseContext": return null;
                case "getApplicationContext": case "getApplication": return App.Application;
                case "getBaseContext": return o;
                case "getResources": return App.Resources;
                case "getAssets": return Constant("android/content/res/AssetManager", "it", new Marker("assets"));
                case "getTheme": return Constant("android/content/res/Resources$Theme", "it", new Marker("theme"));
                case "setTheme": return null;
                case "getPackageName": return App.Package;
                case "getPackageCodePath": case "getPackageResourcePath": return "base.apk";
                case "getPackageManager": return Constant("android/content/pm/PackageManager", "it", new Marker("packages"));
                case "getApplicationInfo":
                {
                    var bag = new Bag();
                    bag.F["packageName"] = App.Package; bag.F["flags"] = 0; bag.F["dataDir"] = "data"; bag.F["targetSdkVersion"] = 19;
                    return New("android/content/pm/ApplicationInfo", bag);
                }
                case "getClassLoader": return Constant("java/lang/ClassLoader", "it", new Marker("loader"));
                case "getString": return a.Count == 1 ? App.TextOf(a.I(0)) : Format(App.TextOf(a.I(0)), Items(a.O[1]));
                case "getText": return App.TextOf(a.I(0));
                case "getColor": return unchecked((int)(App.ColorOf(new ResValue { Type = 1, Data = a.I(0) }) ?? 0));
                case "getDrawable": return Wrap(App.Drawable(a.I(0)));
                case "getSharedPreferences": return App.Preferences(a.S(0));
                case "getLayoutInflater": return Constant("android/view/LayoutInflater", "it", new Marker("inflater"));
                case "getSystemService":
                {
                    string s = a.O[0] as string ?? "";
                    if (s == "layout_inflater") return Constant("android/view/LayoutInflater", "it", new Marker("inflater"));
                    if (s == "vibrator") return Constant("android/os/Vibrator", "it", new Marker("vibrator"));
                    if (s == "input_method") return Constant("android/view/inputmethod/InputMethodManager", "it", new Marker("keyboard"));
                    if (s == "clipboard") return Constant("android/content/ClipboardManager", "it", new Marker("clipboard"));
                    if (s == "window") return Constant("android/view/WindowManager", "it", new Marker("windows"));
                    if (s == "connectivity") return Constant("android/net/ConnectivityManager", "it", new Marker("network"));
                    return null;
                }
                case "openFileInput":
                {
                    byte[] data = App.Host.Load("files/" + a.S(0));
                    if (data == null) throw vm.Error("java/io/FileNotFoundException", a.S(0));
                    return New("java/io/FileInputStream", new ByteStream { Data = data });
                }
                case "openFileOutput": return New("java/io/FileOutputStream", OpenWrite("files/" + a.S(0), (a.I(1) & 0x8000) != 0));
                case "deleteFile": return Delete("files/" + a.S(0));
                case "getFilesDir": return New("java/io/File", new FileName { Path = "files" });
                case "getCacheDir": case "getExternalCacheDir": return New("java/io/File", new FileName { Path = "cache" });
                case "getExternalFilesDir": return New("java/io/File", new FileName { Path = "files" });
                case "getDir": return New("java/io/File", new FileName { Path = "files/" + a.S(0) });
                case "fileList":
                {
                    byte[] index = App.Host.Load("files.index");
                    return Strings(index == null ? new string[0] : Encoding.UTF8.GetString(index, 0, index.Length).Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries));
                }
                case "startActivity": App.StartActivity(a.Ob(0), -1, o.Peer as StackEntry); return null;
                case "obtainStyledAttributes": return New("android/content/res/TypedArray", new Marker("typed"));
                case "registerReceiver": case "unregisterReceiver": case "sendBroadcast": case "startService": case "stopService": return null;
                case "bindService": return false;
                case "checkSelfPermission": case "checkCallingOrSelfPermission": return -1;
            }
            return NotHere;
        }

        object OfActivity(StackEntry s, MethodRef f, Args a)
        {
            Activity act = s.A;
            switch (f.Name)
            {
                case "setContentView":
                {
                    View root;
                    if (f.Shorty[1] == 'I') root = App.Inflate(a.I(0), null, false, s).V;
                    else
                    {
                        root = a.Peer<ViewPeer>(0).V;
                        if (a.Count == 2) { var lp = a.Peer<LayoutHolder>(1).V; root.Width = lp.Width; root.Height = lp.Height; }
                        else { root.Width = -1; root.Height = -1; }
                    }
                    act.Content = root;
                    App.Backdrop(root);
                    if (s.Window != null) ((ViewPeer)s.Window.Peer).V.Kids.Clear();
                    App.Changed(s);
                    return null;
                }
                case "addContentView": if (act.Content != null) AddView(act.Content, a.Peer<ViewPeer>(0).V); return null;
                case "findViewById":
                {
                    var found = FindView(act.Content, a.I(0));
                    if (found == null && a.I(0) == 0x01020002 && act.Content != null) found = act.Content;
                    return found == null ? null : found.Java;
                }
                case "getIntent": return act.Intent;
                case "setIntent": act.Intent = a.Ob(0); return null;
                case "finish": case "finishAffinity": case "supportFinishAfterTransition": if (f.Name == "finishAffinity") App.Quit(); else App.Finish(s); return null;
                case "finishActivity": return null;
                case "isFinishing": return act.Finished;
                case "isDestroyed": return s.Destroyed;
                case "setTitle": act.Title = f.Shorty[1] == 'I' ? App.TextOf(a.I(0)) : Str(a.O[0]); App.Changed(s); return null;
                case "getTitle": return act.Title;
                case "setResult": act.Result = a.I(0); if (a.Count > 1) act.ResultData = a.Ob(1); return null;
                case "startActivityForResult": App.StartActivity(a.Ob(0), a.I(1), s); return null;
                case "getPreferences": return App.Preferences(s.Self.C.Name.Substring(s.Self.C.Name.LastIndexOf('/') + 1));
                case "runOnUiThread": RunTask(a.Ob(0)); return null;
                case "getWindow":
                {
                    if (s.Window == null) { var decor = NewView("FrameLayout"); s.Window = New("android/view/Window", decor); }
                    return New("android/view/Window", new Marker("window"));
                }
                case "getWindowManager": return Constant("android/view/WindowManager", "it", new Marker("windows"));
                case "getCurrentFocus": return null;
                case "getMenuInflater": return New("android/view/MenuInflater", new Marker("menus"));
                case "invalidateOptionsMenu": case "supportInvalidateOptionsMenu": if (s.MenuMade) { App.MakeMenu(s); App.Changed(s); } return null;
                case "openOptionsMenu": case "closeOptionsMenu": return null;
                case "getActionBar": case "getSupportActionBar": return s.ActionBar ?? (s.ActionBar = New("android/app/ActionBar", new Marker("actionbar")));
                case "onBackPressed": App.Finish(s); return null;
                case "getLocalClassName": return s.Self.C.Name.Replace('/', '.');
                case "setListAdapter": if (act.Content == null) App.ListContent(s); SetAdapter(Peer(FindView(act.Content, 0x0102000a)), a.Ob(0)); return null;
                case "getListView": if (act.Content == null) App.ListContent(s); return FindView(act.Content, 0x0102000a).Java;
                case "getListAdapter": { var list = FindView(act.Content, 0x0102000a); return list == null || Peer(list).Adapter == null ? null : Peer(list).Adapter.Self; }
                case "setRequestedOrientation": case "requestWindowFeature": case "setVolumeControlStream": case "overridePendingTransition": case "setProgressBarIndeterminateVisibility":
                case "registerForContextMenu": case "setDefaultKeyMode": case "takeKeyEvents": case "setSupportActionBar": case "supportRequestWindowFeature": case "setFinishOnTouchOutside":
                    return f.Shorty[0] == 'Z' ? (object)true : null;
                case "getRequestedOrientation": return 1;
                case "moveTaskToBack": return true;
                case "recreate": return null;
                // the parent's side of the life cycle
                case "onCreate": case "onStart": case "onResume": case "onPause": case "onStop": case "onDestroy": case "onRestart": case "onPostCreate": case "onPostResume":
                case "onSaveInstanceState": case "onRestoreInstanceState": case "onActivityResult": case "onConfigurationChanged": case "onWindowFocusChanged": case "onNewIntent":
                case "onContentChanged": case "onUserLeaveHint": case "onLowMemory": case "attachBaseContext": case "onAttachedToWindow": case "onDetachedFromWindow":
                    return null;
                case "onCreateOptionsMenu": case "onPrepareOptionsMenu": return true;
                case "onOptionsItemSelected": case "onKeyDown": case "onKeyUp": case "onTouchEvent": case "onContextItemSelected": case "onMenuItemSelected": return false;
            }
            return NotHere;
        }

        object OfIntent(Obj o, IntentData i, MethodRef f, Args a)
        {
            switch (f.Name)
            {
                case "putExtra": case "putStringArrayListExtra": case "putIntegerArrayListExtra": i.Extras.D[a.S(0)] = Extra(f, a, 1); return o;
                case "putExtras": { var more = a.Peer<Extras>(0) ?? a.Peer<IntentData>(0).Extras; foreach (var e in more.D) i.Extras.D[e.Key] = e.Value; return o; }
                case "getExtras": return i.Extras.D.Count == 0 ? null : New("android/os/Bundle", i.Extras);
                case "hasExtra": return i.Extras.D.ContainsKey(a.S(0));
                case "removeExtra": i.Extras.D.Remove(a.S(0)); return null;
                case "getAction": return i.Action;
                case "setAction": i.Action = a.S(0); return o;
                case "setData": i.Data = a.Peer<Link>(0).Text; return o;
                case "setDataAndType": i.Data = a.Peer<Link>(0).Text; i.Type = a.S(1); return o;
                case "setType": i.Type = a.S(0); return o;
                case "getType": return i.Type;
                case "getData": return i.Data == null ? null : New("android/net/Uri", new Link { Text = i.Data });
                case "getDataString": return i.Data;
                case "addFlags": i.Flags |= a.I(0); return o;
                case "setFlags": i.Flags = a.I(0); return o;
                case "getFlags": return i.Flags;
                case "addCategory": case "setPackage": return o;
                case "setClass": i.Target = ((Cls)a.O[1]).Name; return o;
                case "setClassName": case "setComponent": if (a.Count == 2) i.Target = a.S(1).Replace('.', '/'); return o;
                case "resolveActivity": return null;
            }
            return OfExtras(i.Extras, f, a);
        }

        object Extra(MethodRef f, Args a, int i)
        {
            char k = f.Shorty[i + 1];
            if (k == 'L') return a.O[i];
            return Box.Of(k, a.P[i]);
        }

        object OfExtras(Extras x, MethodRef f, Args a)
        {
            string name = f.Name;
            if (name.StartsWith("put") && a.Count == 2) { x.D[a.S(0)] = Extra(f, a, 1); return null; }
            if (name.StartsWith("get") && a.Count >= 1)
            {
                object v;
                bool has = x.D.TryGetValue(a.S(0) ?? "", out v);
                if (name.EndsWith("Extra")) name = name.Substring(0, name.Length - 5);
                char k = f.Shorty[0];
                if (k == 'L') return has ? v : a.Count > 1 ? a.O[1] : null;
                var box = v as Box;
                if (box != null) return k == 'F' ? (object)Bits.F(box.V) : k == 'D' ? Bits.D(box.V) : k == 'Z' ? box.V != 0 : k == 'J' ? box.V : (object)(int)box.V;
                return a.Count > 1 ? (k == 'F' ? (object)a.F(1) : k == 'D' ? a.D(1) : k == 'Z' ? a.Z(1) : k == 'J' ? a.L(1) : (object)a.I(1)) : 0;
            }
            switch (name)
            {
                case "containsKey": return x.D.ContainsKey(a.S(0));
                case "remove": x.D.Remove(a.S(0)); return null;
                case "clear": x.D.Clear(); return null;
                case "size": return x.D.Count;
                case "isEmpty": return x.D.Count == 0;
                case "putAll": foreach (var e in a.Peer<Extras>(0).D) x.D[e.Key] = e.Value; return null;
            }
            return NotHere;
        }

        object OfPrefs(Prefs p, MethodRef f, Args a)
        {
            object v = null;
            if (a.Count > 0 && a.O[0] is string) p.D.TryGetValue((string)a.O[0], out v);
            var box = v as Box;
            switch (f.Name)
            {
                case "getInt": return box != null ? (int)box.V : a.I(1);
                case "getLong": return box != null ? box.V : a.L(1);
                case "getBoolean": return box != null ? box.V != 0 : a.Z(1);
                case "getFloat": return box != null ? Bits.F(box.V) : a.F(1);
                case "getString": return v as string ?? a.O[1];
                case "getStringSet": return v ?? a.O[1];
                case "contains": return p.D.ContainsKey(a.S(0));
                case "getAll": { var m = new JMap(this); foreach (var e in p.D) m.Put(e.Key, e.Value); return New("java/util/HashMap", m); }
                case "edit": return New("android/content/SharedPreferences$Editor", new PrefsEditor { P = p });
                case "registerOnSharedPreferenceChangeListener": p.Listeners.Add(a.Ob(0)); return null;
                case "unregisterOnSharedPreferenceChangeListener": p.Listeners.Remove(a.Ob(0)); return null;
            }
            return NotHere;
        }

        object OfEditor(Obj o, PrefsEditor e, MethodRef f, Args a)
        {
            switch (f.Name)
            {
                case "putInt": case "putLong": case "putBoolean": case "putFloat": case "putString": case "putStringSet": e.Put[a.S(0)] = Extra(f, a, 1); return o;
                case "remove": e.Put[a.S(0)] = null; return o;
                case "clear": e.Clear = true; return o;
                case "apply": case "commit":
                    if (e.Clear) e.P.D.Clear();
                    foreach (var p in e.Put) if (p.Value == null) e.P.D.Remove(p.Key); else e.P.D[p.Key] = p.Value;
                    var keys = e.Put.Keys.ToList();
                    e.Put.Clear(); e.Clear = false;
                    e.P.Save();
                    foreach (Obj l in e.P.Listeners.ToArray())
                        foreach (string key in keys) vm.Call(l, "onSharedPreferenceChanged(android/content/SharedPreferences,java/lang/String)V", null, key);
                    return f.Name == "commit" ? (object)true : null;
            }
            return NotHere;
        }

        // ---- resources ----

        object OfResources(MethodRef f, Args a)
        {
            switch (f.Name)
            {
                case "getString": return a.Count == 1 ? App.TextOf(a.I(0)) : Format(App.TextOf(a.I(0)), Items(a.O[1]));
                case "getText": return App.TextOf(a.I(0));
                case "getStringArray": case "getTextArray": return Strings(App.TextArray(a.I(0)));
                case "getIntArray": { var n = App.NumberArray(a.I(0)); var arr = new Arr("[I", n.Length); for (int i = 0; i < n.Length; i++) arr.P[i] = n[i]; return arr; }
                case "getInteger": return App.Get(a.I(0)).Data;
                case "getBoolean": return App.Get(a.I(0)).Data != 0;
                case "getColor": return unchecked((int)(App.ColorOf(new ResValue { Type = 1, Data = a.I(0) }) ?? 0));
                case "getDimension": return (float)ResourceTable.Dimension(App.Get(a.I(0)));
                case "getDimensionPixelSize": case "getDimensionPixelOffset": return (int)Math.Round(ResourceTable.Dimension(App.Get(a.I(0))));
                case "getQuantityString":
                {
                    string s = App.Plural(a.I(0), a.I(1));
                    return a.Count > 2 ? Format(s, Items(a.O[2])) : s;
                }
                case "getDrawable": return Wrap(App.Drawable(a.I(0)));
                case "getIdentifier":
                {
                    string name = a.S(0), type = a.S(1);
                    if (name.IndexOf(':') >= 0) name = name.Substring(name.IndexOf(':') + 1);
                    if (name.IndexOf('/') < 0) name = type + "/" + name;
                    return App.ResourceId(name);
                }
                case "openRawResource":
                {
                    var v = App.Get(a.I(0));
                    byte[] data = v.Text == null ? null : App.File(v.Text);
                    if (data == null) throw vm.Error("java/lang/RuntimeException", "recurso não encontrado");
                    return New("java/io/InputStream", new ByteStream { Data = data });
                }
                case "getDisplayMetrics":
                {
                    var b = new Bag();
                    b.F["widthPixels"] = (int)App.Host.Width; b.F["heightPixels"] = (int)App.Host.Height;
                    b.F["density"] = 1f; b.F["scaledDensity"] = 1f; b.F["densityDpi"] = 160; b.F["xdpi"] = 160f; b.F["ydpi"] = 160f;
                    return New("android/util/DisplayMetrics", b);
                }
                case "getConfiguration":
                {
                    var b = new Bag();
                    b.F["orientation"] = App.Host.Width > App.Host.Height ? 2 : 1;
                    b.F["locale"] = New("java/util/Locale", CultureInfo.CurrentCulture);
                    b.F["screenWidthDp"] = (int)App.Host.Width; b.F["screenHeightDp"] = (int)App.Host.Height;
                    b.F["screenLayout"] = 2; b.F["uiMode"] = 0x11; b.F["fontScale"] = 1f;
                    return New("android/content/res/Configuration", b);
                }
            }
            return NotHere;
        }

        // ---- objects with one of a kind ----

        object OfMarker(Marker m, MethodRef f, Args a)
        {
            switch (m.Name)
            {
                case "resources": return OfResources(f, a);
                case "assets":
                    if (f.Name == "open")
                    {
                        byte[] data = App.File("assets/" + a.S(0));
                        if (data == null) throw vm.Error("java/io/FileNotFoundException", a.S(0));
                        return New("java/io/InputStream", new ByteStream { Data = data });
                    }
                    if (f.Name == "list") return Strings(App.Assets(a.S(0)));
                    break;
                case "inflater":
                    if (f.Name == "inflate" && f.Shorty[1] == 'I') return App.Inflate(a.I(0), a.Ob(1), a.Count > 2 ? a.Z(2) : a.O[1] != null).Self;
                    if (f.Name == "from" || f.Name == "cloneInContext") return New("android/view/LayoutInflater", m);
                    break;
                case "vibrator": if (f.Name == "hasVibrator") return false; return null;
                case "keyboard": case "theme": case "actionbar": case "window": case "animation":
                    if (m.Name == "window" && f.Name == "getDecorView") return App.TopScreen == null || App.TopScreen.A.Content == null ? null : App.TopScreen.A.Content.Java;
                    if (m.Name == "actionbar" && (f.Name == "setTitle" || f.Name == "setSubtitle"))
                    {
                        if (f.Name == "setTitle" && App.TopScreen != null) { App.TopScreen.A.Title = f.Shorty[1] == 'I' ? App.TextOf(a.I(0)) : Str(a.O[0]); App.Changed(App.TopScreen); }
                        return null;
                    }
                    if (m.Name == "theme" && f.Name != "resolveAttribute") return null;
                    return f.Shorty[0] == 'Z' ? (object)false : f.Shorty[0] == 'V' ? null : NotHere;
                case "menus": if (f.Name == "inflate") { App.InflateMenu(a.I(0), (MenuList)a.Ob(1).Peer); return null; } break;
                case "typed": if (f.Name == "recycle") return null; if (f.Shorty[0] == 'L') return null; if (a.Count > 1) return a.P[1]; return 0;
                case "runtime":
                    if (f.Name == "availableProcessors") return 4;
                    if (f.Name == "totalMemory" || f.Name == "freeMemory" || f.Name == "maxMemory") return 64L << 20;
                    if (f.Name == "gc") return null;
                    break;
                case "packages":
                    if (f.Name == "getPackageInfo")
                    {
                        var b = new Bag();
                        b.F["versionName"] = App.Version; b.F["versionCode"] = 1; b.F["packageName"] = App.Package;
                        return New("android/content/pm/PackageInfo", b);
                    }
                    if (f.Name == "hasSystemFeature") return false;
                    break;
                case "network": if (f.Name == "getActiveNetworkInfo") return null; break;
                case "looper": if (f.Name == "getThread") return Constant("java/lang/Thread", "ui", new Worker()); if (f.Name == "quit") return null; break;
                case "windows": if (f.Name == "getDefaultDisplay") return New("android/view/Display", new Marker("display")); break;
                case "display":
                    if (f.Name == "getWidth") return (int)App.Host.Width;
                    if (f.Name == "getHeight") return (int)App.Host.Height;
                    if (f.Name == "getRotation") return 0;
                    if (f.Name == "getSize") { var p = a.Peer<Box4>(0); p.L = App.Host.Width; p.T = App.Host.Height; return null; }
                    if (f.Name == "getMetrics" || f.Name == "getRealMetrics")
                    {
                        var into = a.Peer<Bag>(0);
                        var made = (Bag)((Obj)OfResources(new MethodRef { Name = "getDisplayMetrics" }, a)).Peer;
                        foreach (var e in made.F) into.F[e.Key] = e.Value;
                        return null;
                    }
                    break;
            }
            return NotHere;
        }
    }
}

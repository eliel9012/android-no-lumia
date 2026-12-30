// Android apps for Windows 10 Mobile. © Eliel 2026
// One running app: its APK, resources and stack of activities.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace Droid
{
    public sealed class AppInfo
    {
        public string Package = "", Label = "", Version = "";
        public byte[] Icon;
        public int MinSdk = 1;
        public List<string> NativeLibs = new List<string>();
        public bool Kotlin, AndroidX;
    }

    /// <summary>What AndroidManifest.xml and the resources say.</summary>
    sealed class Manifest
    {
        public readonly AppInfo Info = new AppInfo();
        public readonly ResourceTable Res;
        public string Application, Launcher;
        public int IconId, Theme, TargetSdk;
        public readonly Dictionary<string, int> Themes = new Dictionary<string, int>();
        public readonly Dictionary<string, string> Labels = new Dictionary<string, string>();      // activity class: its title
        public readonly Dictionary<string, string> Aliases = new Dictionary<string, string>();

        public Manifest(ZipArchive zip, string language)
        {
            byte[] raw = Read(zip, "AndroidManifest.xml");
            if (raw == null) throw new FormatException("não é um APK: falta o AndroidManifest.xml");
            XmlNode root = BinaryXml.Read(raw);
            Res = new ResourceTable(Read(zip, "resources.arsc"), string.IsNullOrEmpty(language) ? "en" : language);
            Info.Package = root.Text("package");
            Info.Version = Str(root, "versionName");
            var sdk = root.First("uses-sdk");
            ResValue v;
            if (sdk != null && sdk.Attr.TryGetValue("minSdkVersion", out v) && v.Type >= 0x10) Info.MinSdk = v.Data;
            if (sdk != null && sdk.Attr.TryGetValue("targetSdkVersion", out v) && v.Type >= 0x10) TargetSdk = v.Data;
            var app = root.First("application");
            if (app == null) return;
            Info.Label = Str(app, "label");
            if (app.Attr.TryGetValue("theme", out v)) Theme = v.Data;
            if (app.Has("name")) Application = Name(app.Text("name"));
            if (app.Attr.TryGetValue("icon", out v) && v.Type == 1) IconId = v.Data;
            foreach (XmlNode a in app.Kids)
            {
                if (a.Name != "activity" && a.Name != "activity-alias") continue;
                string name = Name(a.Text("name"));
                if (a.Name == "activity-alias") { Aliases[name] = Name(a.Text("targetActivity")); name = Aliases[name]; }
                string label = Str(a, "label");
                if (label != "") Labels[name] = label;
                if (a.Attr.TryGetValue("theme", out v)) Themes[name] = v.Data;
                bool launcher = a.Kids.Any(f => f.Name == "intent-filter"
                    && f.Kids.Any(k => k.Name == "action" && k.Text("name") == "android.intent.action.MAIN")
                    && f.Kids.Any(k => k.Name == "category" && k.Text("name") == "android.intent.category.LAUNCHER"));
                if (launcher && Launcher == null) Launcher = name;
            }
            if (Info.Label == "" && Launcher != null) Labels.TryGetValue(Launcher, out Info.Label);
            if (string.IsNullOrEmpty(Info.Label)) Info.Label = Info.Package;
            Info.Icon = IconBytes(zip);
        }

        public string Name(string n)
        {
            if (n.StartsWith(".")) n = Info.Package + n;
            else if (n.IndexOf('.') < 0) n = Info.Package + "." + n;
            return n.Replace('.', '/');
        }

        string Str(XmlNode n, string attr)
        {
            ResValue v;
            if (!n.Attr.TryGetValue(attr, out v)) return "";
            return v.Type == 1 ? ResourceTable.Text(Res.Get(v.Data)) : v.Text ?? ResourceTable.Text(v);
        }

        byte[] IconBytes(ZipArchive zip)
        {
            string path = IconId == 0 ? null : Res.Get(IconId).Text;
            if (path == null) return null;
            if (!path.EndsWith(".xml")) return Read(zip, path);
            // an adaptive icon: its front picture, when that is a bitmap
            byte[] xml = Read(zip, path);
            if (xml == null) return null;
            var fore = BinaryXml.Read(xml).First("foreground");
            ResValue v;
            if (fore == null || !fore.Attr.TryGetValue("drawable", out v)) return null;
            string inner = Res.Resolve(v).Text;
            return inner == null || inner.EndsWith(".xml") ? null : Read(zip, inner);
        }

        public static byte[] Read(ZipArchive zip, string path)
        {
            var e = zip.GetEntry(path);
            if (e == null) return null;
            using (var s = e.Open())
            using (var m = new MemoryStream())
            {
                s.CopyTo(m);
                return m.ToArray();
            }
        }
    }

    /// <summary>An activity and where it is in its life.</summary>
    public sealed class StackEntry
    {
        public Activity A; public Obj Self;
        public bool Resumed, Stopped, Destroyed, MenuMade, Light;
        public StackEntry Caller;
        public Obj Window, ActionBar;
    }

    public sealed partial class AppRun
    {
        public string Package { get { return manifest.Info.Package; } }
        public string Label { get { return manifest.Info.Label; } }
        public string Version { get { return manifest.Info.Version; } }
        public byte[] Icon { get { return manifest.Info.Icon; } }
        public Vm Vm { get; private set; }
        public Activity Top { get { return stack.Count == 0 ? null : stack[stack.Count - 1].A; } }

        internal readonly IHost Host;
        readonly ZipArchive zip;
        readonly Manifest manifest;
        ResourceTable Res { get { return manifest.Res; } }
        Java J { get { return Vm.J; } }

        readonly List<StackEntry> stack = new List<StackEntry>();
        readonly Queue<Action> pending = new Queue<Action>();
        readonly Dictionary<string, Obj> preferences = new Dictionary<string, Obj>();
        int busy, lastId = 0x00ff0000;
        internal bool Light;
        bool show, exited;
        internal Obj Context, Resources, Application;

        internal StackEntry TopScreen { get { return stack.Count == 0 ? null : stack[stack.Count - 1]; } }
        internal int NewId() { return ++lastId; }

        public AppRun(byte[] apk, IHost host) : this(new ZipArchive(new MemoryStream(apk), ZipArchiveMode.Read), host) { }

        public AppRun(ZipArchive apk, IHost host)
        {
            Host = host; zip = apk;
            manifest = new Manifest(apk, host.Language);
            var dexes = new List<Dex>();
            for (int i = 1; ; i++)
            {
                byte[] data = File(i == 1 ? "classes.dex" : "classes" + i + ".dex");
                if (data == null) break;
                dexes.Add(new Dex(data));
            }
            Vm = new Vm(dexes);
            J.App = this;
            Resources = J.New("android/content/res/Resources", new Marker("resources"));
        }

        public byte[] File(string path) { return Manifest.Read(zip, path); }

        public static AppInfo Inspect(byte[] apk)
        {
            using (var z = new ZipArchive(new MemoryStream(apk), ZipArchiveMode.Read))
            {
                var info = new Manifest(z, "en").Info;
                foreach (var e in z.Entries)
                {
                    if (e.FullName.StartsWith("lib/") && e.FullName.EndsWith(".so")) info.NativeLibs.Add(e.FullName);
                    if (e.FullName.StartsWith("kotlin/") || e.FullName.EndsWith(".kotlin_module")) info.Kotlin = true;
                    if (e.FullName.StartsWith("META-INF/androidx.")) info.AndroidX = true;
                    if (e.FullName.StartsWith("classes") && e.FullName.EndsWith(".dex"))
                    {
                        var dex = new Dex(Manifest.Read(z, e.FullName));
                        foreach (string t in dex.Types)
                        {
                            if (t.StartsWith("kotlin/")) info.Kotlin = true;
                            if (t.StartsWith("androidx/")) info.AndroidX = true;
                        }
                    }
                }
                return info;
            }
        }

        // ---- events and the stack ----

        /// <summary>Everything that comes from outside passes here; what it started happens when it returns.</summary>
        internal void Event(Action work)
        {
            busy++;
            bool done = false;
            try { work(); done = true; }
            catch (Exception e) when (busy == 1 && !(e is JavaThrow) && !(e is Stopped))
            {
                throw Vm.Error("java/lang/RuntimeException", e.GetType().Name + ": " + e.Message);
            }
            finally
            {
                busy--;
                if (busy == 0)
                {
                    if (!done) pending.Clear();
                    else Drain();
                }
            }
        }

        void Drain()
        {
            busy++;
            try { for (int i = 0; pending.Count > 0 && i < 100; i++) pending.Dequeue()(); }
            finally { busy--; }
            if (stack.Count == 0) { if (!exited) { exited = true; Host.Exit(); } }
            else if (show) { show = false; Host.Show(Top); }
        }

        internal void Changed(StackEntry s) { if (s == TopScreen) show = true; }

        public void Start()
        {
            Event(() =>
            {
                Light = IsLight(manifest.Theme);
                string cls = manifest.Application;
                var c = cls != null && Vm.InApp(cls) ? Vm.Class(cls) : Vm.Class("android/app/Application");
                Vm.Init(c.Def != null ? c : Vm.Class("java/lang/Object"));
                Application = new Obj(c, new Marker("context"));
                Context = Application;
                if (c.Def != null) { Vm.Call(Application, "<init>()V"); Vm.Call(Application, "attachBaseContext(android/content/Context)V", Application); Vm.Call(Application, "onCreate()V"); }
                if (manifest.Launcher == null) throw new FormatException("o APK não tem uma tela inicial");
                var intent = J.New("android/content/Intent", new IntentData { Action = "android.intent.action.MAIN", Target = manifest.Launcher });
                Push(intent, -1, null);
            });
        }

        internal void StartActivity(Obj intent, int request, StackEntry caller)
        {
            var data = (IntentData)intent.Peer;
            string target = data.Target, real;
            if (target != null && manifest.Aliases.TryGetValue(target, out real)) target = data.Target = real;
            if (target != null && Vm.InApp(target)) pending.Enqueue(() => Push(intent, request, caller));
            else if (data.Data != null && (data.Action == "android.intent.action.VIEW" || data.Action == "android.intent.action.DIAL" || data.Action == "android.intent.action.SENDTO")) Host.OpenUrl(data.Data);
            else throw Vm.Error("android/content/ActivityNotFoundException", data.Action ?? target);
        }

        void Push(Obj intent, int request, StackEntry caller)
        {
            var data = (IntentData)intent.Peer;
            var c = Vm.Class(data.Target);
            var s = new StackEntry { A = new Activity { Intent = intent, Request = request }, Caller = caller };
            s.Self = new Obj(c, s);
            s.A.Java = s.Self;
            int theme;
            if (!manifest.Themes.TryGetValue(data.Target, out theme)) theme = manifest.Theme;
            s.Light = IsLight(theme);
            string title;
            s.A.Title = manifest.Labels.TryGetValue(data.Target, out title) ? title : Label;
            var before = TopScreen;
            if (before != null) Pause(before);
            stack.Add(s);
            Light = s.Light;
            show = true;
            Vm.Init(c);
            Vm.Call(s.Self, "<init>()V");
            Vm.Call(s.Self, "onCreate(android/os/Bundle)V", new object[] { null });
            if (!s.A.Finished)
            {
                if (s.A.Content == null && Vm.Is(c, "android/app/ListActivity")) ListContent(s);
                Vm.Call(s.Self, "onContentChanged()V");
                Vm.Call(s.Self, "onStart()V");
                Vm.Call(s.Self, "onPostCreate(android/os/Bundle)V", new object[] { null });
                Resume(s);
                MakeMenu(s);
            }
            if (before != null && !s.A.Finished) Stop(before);
        }

        void Pause(StackEntry s)
        {
            if (!s.Resumed) return;
            s.Resumed = false;
            Vm.Call(s.Self, "onPause()V");
        }

        void Resume(StackEntry s)
        {
            if (s.Resumed || s.A.Finished) return;
            if (s.Stopped) { s.Stopped = false; Vm.Call(s.Self, "onRestart()V"); Vm.Call(s.Self, "onStart()V"); }
            s.Resumed = true;
            Vm.Call(s.Self, "onResume()V");
            Vm.Call(s.Self, "onPostResume()V");
            Vm.Call(s.Self, "onWindowFocusChanged(Z)V", true);
        }

        void Stop(StackEntry s)
        {
            if (s.Stopped) return;
            s.Stopped = true;
            Vm.Call(s.Self, "onStop()V");
        }

        internal void Finish(StackEntry s)
        {
            if (s.A.Finished) return;
            s.A.Finished = true;
            pending.Enqueue(() => Remove(s));
        }

        void Remove(StackEntry s)
        {
            int at = stack.IndexOf(s);
            if (at < 0) return;
            bool top = at == stack.Count - 1;
            Pause(s);
            stack.RemoveAt(at);
            var under = top ? TopScreen : null;
            if (TopScreen != null) Light = TopScreen.Light;
            if (under != null)
            {
                show = true;
                if (s.A.Request >= 0 && s.Caller == under)
                    Vm.Call(under.Self, "onActivityResult(I,I,android/content/Intent)V", s.A.Request, s.A.Result, s.A.ResultData);
                Resume(under);
            }
            Stop(s);
            s.Destroyed = true;
            Vm.Call(s.Self, "onDestroy()V");
        }

        internal void Quit() { for (int i = stack.Count - 1; i >= 0; i--) Finish(stack[i]); }

        public bool Back()
        {
            var s = TopScreen;
            if (s == null) return false;
            Event(() => { if (!Vm.Call(s.Self, "onBackPressed()V")) Finish(s); });
            return stack.Count > 0;
        }

        public void Pause()
        {
            var s = TopScreen;
            if (s != null) Event(() => { Pause(s); Stop(s); });
        }

        public void Resume()
        {
            var s = TopScreen;
            if (s != null) Event(() => Resume(s));
        }

        // ---- theme ----

        /// <summary>The host draws dark; a light theme gets white screens and black text.</summary>
        bool IsLight(int theme)
        {
            if (theme == 0) return manifest.TargetSdk >= 24;
            for (int hops = 0; hops < 12 && theme != 0; hops++)
            {
                if (theme >> 24 == 1)
                    return theme >= 0x0103000c && theme <= 0x0103000f || theme == 0x0103006e || theme == 0x010300f0 || theme == 0x010300f1
                        || theme >= 0x0103012b && theme <= 0x0103012e || theme >= 0x01030237 && theme <= 0x0103023c;
                string name = Res.NameOf(theme);
                if (name != null && (name.Contains("Light") || name.Contains("DayNight"))) return true;
                var style = Res.StyleOf(theme);
                theme = style == null ? 0 : style.Parent;
            }
            return false;
        }

        internal void Backdrop(View root)
        {
            if (Light && root != null && root.Background == null) root.Background = 0xffffffff;
        }

        // ---- menu ----

        internal void MakeMenu(StackEntry s)
        {
            s.A.Menu.Clear();
            s.MenuMade = true;
            var menu = J.New("android/view/Menu", new MenuList { A = s.A });
            if (Vm.Call(s.Self, "onCreateOptionsMenu(android/view/Menu)Z", menu)) Vm.Call(s.Self, "onPrepareOptionsMenu(android/view/Menu)Z", menu);
        }

        public void MenuItem(int id)
        {
            var s = TopScreen;
            if (s == null) return;
            Event(() =>
            {
                var entry = s.A.Menu.FirstOrDefault(m => m.Id == id) ?? new MenuEntry { Id = id };
                var item = J.New("android/view/MenuItem", entry);
                if (!Vm.Call(s.Self, "onOptionsItemSelected(android/view/MenuItem)Z", item))
                    Vm.Call(s.Self, "onMenuItemSelected(I,android/view/MenuItem)Z", 0, item);
            });
        }

        // ---- preferences and files ----

        internal Obj Preferences(string name)
        {
            Obj o;
            if (!preferences.TryGetValue(name, out o))
                preferences[name] = o = J.New("android/content/SharedPreferences", Prefs.Load(J, Host, "prefs/" + name + ".txt"));
            return o;
        }
    }
}

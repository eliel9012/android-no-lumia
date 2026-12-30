// Android apps for Windows 10 Mobile. © Eliel 2026
// Constructors, adapters, dialogs, toasts and menus.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Droid
{
    public sealed class Adapter
    {
        public Obj Self;
        public JList Items = new JList();           // shared with the app's list, as in Android
        public int Resource, TextId, DropDown;
        public List<object> Maps; public string[] From; public int[] To;       // SimpleAdapter
        public List<View> Views = new List<View>();
        public bool NotifyOnChange = true;
    }

    public sealed class DialogBuilder
    {
        public DialogModel M = new DialogModel();
        public Obj Yes, No, Neutral, Items, Cancel, Dismiss, Multi;
        public Adapter Adapter; public int Checked = -1;
    }

    public sealed class DialogState { public DialogModel Shown; public DialogBuilder B; public bool Showing, Progress; public ViewPeer Content; public Obj OnDismiss, OnCancel; }
    public sealed class ToastData { public string Text; public View View; }
    public sealed class MenuList { public Activity A; public List<MenuEntry> Own; public List<MenuEntry> Entries { get { return Own ?? A.Menu; } } }

    public sealed partial class Java
    {
        // ---- constructors of the framework ----

        object Create(Obj o, MethodRef f, Args a)
        {
            string cls = Shim(f.Class) ?? f.Class;
            int n = a.Count;
            if (cls.StartsWith("android/widget/") && cls.EndsWith("Adapter")) return CreateAdapter(o, cls, f, a);
            if (cls.EndsWith("$LayoutParams")) return CreateLayout(o, f, a);
            if (cls.StartsWith("android/widget/") || cls.StartsWith("android/view/View") && !cls.Contains("$") || cls == "android/view/SurfaceView" || cls == "android/webkit/WebView")
            {
                string kind = cls.Substring(cls.LastIndexOf('/') + 1);
                if (ViewKinds.Contains(kind) || kind == "View" || kind == "ViewGroup" || kind == "SurfaceView" || kind == "WebView")
                {
                    // a subclass of the app: it takes the kind of its closest widget
                    var p = o.Peer as ViewPeer ?? NewView(kind, o);
                    var attrs = n >= 2 && a.Ob(1) != null ? a.Ob(1).Peer as XmlNode : null;
                    if (attrs != null) App.Attributes(p, attrs);
                    if (vm.InApp(o.C.Name))
                    {
                        if (Overrides(o.C, "onDraw(android/graphics/Canvas)V")) p.V.Draw = (w, h) => Draw(p, w, h);
                        if (Overrides(o.C, "onTouchEvent(android/view/MotionEvent)Z")) TakeTouches(p);
                    }
                    return null;
                }
            }
            switch (cls)
            {
                case "java/lang/Object": return null;
                case "android/app/Activity": case "android/app/ListActivity": case "android/app/Application": case "android/app/Service": case "android/content/BroadcastReceiver": return null;
                case "android/content/ContextWrapper": case "android/view/ContextThemeWrapper": return null;
                case "android/content/Intent":
                {
                    var i = new IntentData(); o.Peer = i;
                    if (n == 2 && a.O[1] is Cls) i.Target = ((Cls)a.O[1]).Name;
                    else if (n >= 1 && a.O[0] is string) { i.Action = a.S(0); if (n > 1) { var u = a.Peer<Link>(1); if (u != null) i.Data = u.Text; } }
                    else if (n == 1) { var from = a.Peer<IntentData>(0); if (from != null) { i.Action = from.Action; i.Target = from.Target; i.Data = from.Data; foreach (var e in from.Extras.D) i.Extras.D[e.Key] = e.Value; } }
                    else if (n == 4) { i.Action = a.S(0); i.Data = a.Peer<Link>(1).Text; i.Target = ((Cls)a.O[3]).Name; }
                    return null;
                }
                case "android/content/ComponentName": o.Peer = new IntentData { Target = n == 2 && a.O[1] is Cls ? ((Cls)a.O[1]).Name : null }; return null;
                case "android/os/Bundle": { var x = new Extras(); o.Peer = x; var from = n == 1 ? a.Peer<Extras>(0) : null; if (from != null) foreach (var e in from.D) x.D[e.Key] = e.Value; return null; }
                case "android/app/AlertDialog$Builder": o.Peer = new DialogBuilder(); return null;
                case "android/app/Dialog": case "android/app/AlertDialog": case "android/app/ProgressDialog":
                    o.Peer = new DialogState { B = new DialogBuilder(), Progress = cls.EndsWith("ProgressDialog") }; return null;
                case "android/widget/Toast": o.Peer = new ToastData(); return null;
                case "android/os/Handler":
                    o.Peer = new HandlerData { Callback = n > 0 && a.Ob(n - 1) != null && !(a.Ob(n - 1).Peer is Marker) ? a.Ob(n - 1) : null }; return null;
                case "android/os/Message": o.Peer = new Msg(); return null;
                case "android/os/AsyncTask": o.Peer = new Clockwork(); return null;
                case "android/os/CountDownTimer": o.Peer = new Clockwork { Total = a.L(0), Interval = a.L(1) }; return null;
                case "java/util/Timer": o.Peer = new Clockwork(); return null;
                case "java/util/TimerTask": return null;
                case "android/os/HandlerThread": o.Peer = new Worker(); return null;
                case "android/graphics/Paint": case "android/text/TextPaint": return CreatePaint(o, f, a);
                case "android/graphics/Canvas": o.Peer = new Drawing(); return null;
                case "android/graphics/Rect": case "android/graphics/RectF": case "android/graphics/Point": case "android/graphics/PointF": return CreateRect(o, f, a);
                case "android/graphics/Path": { var from = n == 1 ? a.Peer<Outline>(0) : null; o.Peer = from == null ? new Outline() : from.Copy(); return null; }
                case "android/graphics/Matrix": { var from = n == 1 ? a.Peer<Affine>(0) : null; o.Peer = from == null ? new Affine() : from.Copy(); return null; }
                case "android/graphics/drawable/ColorDrawable": o.Peer = new Picked { Color = n > 0 ? unchecked((uint)a.I(0)) : 0 }; return null;
                case "android/graphics/drawable/GradientDrawable": o.Peer = new Picked(); return null;
                case "android/graphics/drawable/BitmapDrawable": { var b = a.Peer<Picture>(n - 1); o.Peer = b == null ? new Picked() : new Picked { Image = b.Data }; return null; }
                case "java/io/File":
                {
                    string parent = n == 2 ? (a.Peer<FileName>(0) != null ? a.Peer<FileName>(0).Path : a.O[0] as string) : null;
                    o.Peer = new FileName { Path = n == 2 ? (parent ?? "").TrimEnd('/') + "/" + a.S(1) : a.S(0) };
                    return null;
                }
                case "org/json/JSONObject": case "org/json/JSONArray": return CreateJson(o, cls, f, a);
                case "org/json/JSONException": o.Peer = new Thrown { Message = n > 0 ? a.S(0) : null }; return null;
            }
            if (cls.StartsWith("java/io/")) return CreateStream(o, cls, f, a);
            if (cls.StartsWith("android/") && !vm.Is(vm.Class(cls), "java/lang/Throwable")) return Lack(f);
            if (vm.Is(vm.Class(cls), "java/lang/Throwable")) { o.Peer = new Thrown { Message = n > 0 ? a.O[0] as string : null }; return null; }
            return NotHere;
        }

        bool Overrides(Cls c, string sig)
        {
            var m = vm.Find(c, sig);
            return m != null && m.Code != null;
        }

        // ---- adapters ----

        object CreateAdapter(Obj o, string cls, MethodRef f, Args a)
        {
            var ad = new Adapter { Self = o };
            o.Peer = ad;
            if (cls.EndsWith("ArrayAdapter"))
            {
                ad.Resource = a.I(1);
                int items = -1;
                if (a.Count == 3) { if (f.Shorty[3] == 'I') ad.TextId = a.I(2); else items = 2; }
                if (a.Count == 4) { ad.TextId = a.I(2); items = 3; }
                if (items >= 0)
                {
                    var list = a.Peer<JList>(items);
                    if (list != null) ad.Items = list; else if (a.O[items] != null) ad.Items = new JList { L = Items(a.O[items]).ToList() };
                }
            }
            else if (cls.EndsWith("SimpleAdapter"))
            {
                ad.Items = a.Peer<JList>(1) ?? new JList(); ad.Resource = a.I(2);
                ad.From = ((Arr)a.O[3]).O.Select(Str).ToArray();
                ad.To = ((Arr)a.O[4]).P.Select(p => (int)p).ToArray();
                ad.Maps = ad.Items.L;
            }
            return null;
        }

        int CountOf(Adapter ad) { return vm.Call(ad.Self, "getCount()I") ? (int)vm.RP : ad.Items.L.Count; }

        object ItemOf(Adapter ad, int i)
        {
            if (vm.Call(ad.Self, "getItem(I)java/lang/Object")) return vm.RO;
            return i >= 0 && i < ad.Items.L.Count ? ad.Items.L[i] : null;
        }

        /// <summary>A row: the app's getView when it has one, or the layout with the item's text.</summary>
        View RowOf(Adapter ad, ViewPeer list, int i)
        {
            if (vm.Call(ad.Self, "getView(I,android/view/View,android/view/ViewGroup)android/view/View", i, null, list.Self))
            {
                var made = vm.RO as Obj;
                var p = made == null ? null : made.Peer as ViewPeer;
                return p == null ? NewView("View").V : p.V;
            }
            return DefaultRow(ad, i, list, null).V;
        }

        ViewPeer DefaultRow(Adapter ad, int i, ViewPeer list, ViewPeer reuse)
        {
            var row = reuse ?? (ad.Resource == 0 ? NewView("TextView") : App.Inflate(ad.Resource, list == null ? null : list.Self, false));
            if (ad.Maps != null)
            {
                var map = ((Obj)ad.Maps[i]).Peer as JMap;
                for (int k = 0; k < ad.To.Length && map != null; k++)
                {
                    var view = FindView(row.V, ad.To[k]);
                    if (view == null) continue;
                    object value = map.Get(ad.From[k]);
                    var box = value as Box;
                    if (box != null && box.K == 'Z' && (view.Kind == "CheckBox" || view.Kind == "Switch")) view.Checked = box.V != 0;
                    else if (box != null && view.Kind.StartsWith("Image")) App.Picture(Peer(view), App.Drawable((int)box.V));
                    else view.Text = value == null ? "" : Str(value);
                }
                return row;
            }
            View text = FindView(row.V, ad.TextId != 0 ? ad.TextId : 0x01020014) ?? row.V;
            object item = ItemOf(ad, i);
            SetText(Peer(text), item == null ? "" : Str(item));
            return row;
        }

        public void SetEntries(ViewPeer p, string[] entries)
        {
            var self = New("android/widget/ArrayAdapter", null);
            var ad = new Adapter { Self = self, Resource = p.V.Kind == "Spinner" ? 0x01090008 : 0x01090003 };
            ad.Items.L.AddRange(entries);
            self.Peer = ad;
            SetAdapter(p, self);
        }

        void SetAdapter(ViewPeer p, Obj adapter)
        {
            View v = p.V;
            if (p.Adapter != null) p.Adapter.Views.Remove(v);
            var ad = adapter == null ? null : adapter.Peer as Adapter;
            p.Adapter = ad; v.Adapter = adapter;
            if (ad == null) { v.Count = null; v.Row = null; v.Selected = -1; v.Touch("rows"); return; }
            ad.Views.Add(v);
            v.Count = () => { int n = 0; App.Event(() => vm.Enter(() => n = CountOf(ad))); return n; };
            v.Row = i => { View row = null; App.Event(() => vm.Enter(() => row = RowOf(ad, p, i))); return row; };
            if (v.Kind == "Spinner")
            {
                v.Selected = CountOf(ad) > 0 ? 0 : -1;
                v.ItemSelected = i => App.Event(() =>
                {
                    if (i == v.Selected) return;
                    v.Selected = i;
                    Selected(p);
                });
                if (p.OnSelected != null) SelectSoon(p);
            }
            else
            {
                v.ItemClick = i => App.Event(() => Clicked(p, i));
                v.ItemLongClick = i =>
                {
                    bool used = false;
                    if (p.OnItemLong != null) App.Event(() => used = vm.Call(p.OnItemLong, "onItemLongClick(android/widget/AdapterView,android/view/View,I,J)Z", p.Self, RowOf(ad, p, i).Java, i, ItemId(ad, i)) && vm.RP != 0);
                    return used;
                };
            }
            v.Touch("rows");
        }

        long ItemId(Adapter ad, int i) { return vm.Call(ad.Self, "getItemId(I)J", i) ? vm.RP : i; }

        void Clicked(ViewPeer p, int i)
        {
            Adapter ad = p.Adapter;
            if (ad == null || i < 0 || i >= CountOf(ad)) return;
            var screen = App.TopScreen;
            bool isList = screen != null && p.V.Id == 0x0102000a;
            if (p.OnItem == null && !isList) return;
            var row = RowOf(ad, p, i).Java;
            if (p.OnItem != null) vm.Call(p.OnItem, "onItemClick(android/widget/AdapterView,android/view/View,I,J)V", p.Self, row, i, ItemId(ad, i));
            else vm.Call(screen.Self, "onListItemClick(android/widget/ListView,android/view/View,I,J)V", p.Self, row, i, ItemId(ad, i));
        }

        void Selected(ViewPeer p)
        {
            View v = p.V;
            if (p.OnSelected == null || p.Adapter == null) return;
            if (v.Selected < 0) { vm.Call(p.OnSelected, "onNothingSelected(android/widget/AdapterView)V", p.Self); return; }
            vm.Call(p.OnSelected, "onItemSelected(android/widget/AdapterView,android/view/View,I,J)V", p.Self, RowOf(p.Adapter, p, v.Selected).Java, v.Selected, ItemId(p.Adapter, v.Selected));
        }

        /// <summary>Android reports the first selection after the screen is laid out.</summary>
        void SelectSoon(ViewPeer p) { if (p.V.Kind == "Spinner") Post(() => Selected(p), 0); }

        void Select(ViewPeer p, int i)
        {
            if (p.Adapter == null || i < 0 || i >= CountOf(p.Adapter)) return;
            bool changed = p.V.Selected != i;
            p.V.Selected = i;
            p.V.Touch("selected");
            if (changed && p.V.Kind == "Spinner") SelectSoon(p);
        }

        void Notify(Adapter ad)
        {
            foreach (View v in ad.Views.ToArray())
            {
                if (v.Kind == "Spinner")
                {
                    int n = CountOf(ad);
                    v.Selected = n == 0 ? -1 : Math.Max(0, Math.Min(v.Selected, n - 1));
                }
                v.Touch("rows");
            }
        }

        object OfAdapter(Adapter ad, MethodRef f, Args a)
        {
            List<object> l = ad.Items.L;
            switch (f.Name)
            {
                case "getCount": return l.Count;
                case "getItem": return a.I(0) >= 0 && a.I(0) < l.Count ? l[a.I(0)] : null;
                case "getItemId": return (long)a.I(0);
                case "getPosition": return l.FindIndex(v => Same(v, a.O[0]));
                case "getContext": return App.Context;
                case "isEmpty": return CountOf(ad) == 0;
                case "hasStableIds": return false;
                case "getItemViewType": return 0;
                case "getViewTypeCount": return 1;
                case "areAllItemsEnabled": case "isEnabled": return true;
                case "getView": case "getDropDownView":
                {
                    var parent = a.Ob(2);
                    return DefaultRow(ad, a.I(0), parent == null ? null : parent.Peer as ViewPeer, a.Ob(1) == null ? null : a.Ob(1).Peer as ViewPeer).Self;
                }
                case "setDropDownViewResource": ad.DropDown = a.I(0); return null;
                case "add": l.Add(a.O[0]); break;
                case "insert": l.Insert(a.I(1), a.O[0]); break;
                case "addAll": l.AddRange(Items(a.O[0])); break;
                case "remove": { int at = l.FindIndex(v => Same(v, a.O[0])); if (at >= 0) l.RemoveAt(at); break; }
                case "clear": l.Clear(); break;
                case "sort": Sort(l, a.O[0]); break;
                case "setNotifyOnChange": ad.NotifyOnChange = a.Z(0); return null;
                case "notifyDataSetChanged": case "notifyDataSetInvalidated": Notify(ad); return null;
                case "registerDataSetObserver": case "unregisterDataSetObserver": return null;
                default: return NotHere;
            }
            if (ad.NotifyOnChange) Notify(ad);
            return null;
        }

        // ---- dialogs ----

        string DialogText(MethodRef f, Args a, int i) { return f.Shorty[i + 1] == 'I' ? App.TextOf(a.I(i)) : a.O[i] == null ? "" : Str(a.O[i]); }

        object OfBuilder(Obj o, DialogBuilder b, MethodRef f, Args a)
        {
            DialogModel m = b.M;
            switch (f.Name)
            {
                case "setTitle": m.Title = DialogText(f, a, 0); return o;
                case "setMessage": m.Message = DialogText(f, a, 0); return o;
                case "setPositiveButton": m.Yes = DialogText(f, a, 0); b.Yes = a.Ob(1); return o;
                case "setNegativeButton": m.No = DialogText(f, a, 0); b.No = a.Ob(1); return o;
                case "setNeutralButton": m.Neutral = DialogText(f, a, 0); b.Neutral = a.Ob(1); return o;
                case "setItems": case "setSingleChoiceItems": case "setMultiChoiceItems":
                {
                    string[] items = f.Shorty[1] == 'I' ? App.TextArray(a.I(0)) : (a.O[0] as Arr) != null ? ((Arr)a.O[0]).O.Select(Str).ToArray() : null;
                    if (items == null) return NotHere;
                    m.Items = items.ToList();
                    if (f.Name == "setItems") b.Items = a.Ob(1);
                    else if (f.Name == "setSingleChoiceItems") { b.Checked = a.I(1); b.Items = a.Ob(2); }
                    else b.Multi = a.Ob(2);
                    return o;
                }
                case "setAdapter": b.Adapter = a.Peer<Adapter>(0); b.Items = a.Ob(1); m.Items = Enumerable.Range(0, CountOf(b.Adapter)).Select(i => Str(ItemOf(b.Adapter, i))).ToList(); return o;
                case "setView": m.Content = f.Shorty[1] == 'I' ? App.Inflate(a.I(0), null, false).V : a.Peer<ViewPeer>(0).V; App.Backdrop(m.Content); return o;
                case "setCancelable": m.Cancelable = a.Z(0); return o;
                case "setOnCancelListener": b.Cancel = a.Ob(0); return o;
                case "setOnDismissListener": b.Dismiss = a.Ob(0); return o;
                case "setIcon": case "setIconAttribute": case "setInverseBackgroundForced": case "setOnKeyListener": case "setCustomTitle": return o;
                case "getContext": return App.Context;
                case "create": case "show":
                {
                    var d = New("android/app/AlertDialog", new DialogState { B = b });
                    if (f.Name == "show") Open(d, (DialogState)d.Peer);
                    return d;
                }
            }
            return NotHere;
        }

        void Open(Obj d, DialogState s)
        {
            if (s.Showing) return;
            var b = s.B;
            s.Showing = true;
            vm.Call(d, "onCreate(android/os/Bundle)V", new object[] { null });
            vm.Call(d, "onStart()V");
            var m = b.M;
            var shown = new DialogModel { Title = m.Title, Message = m.Message, Yes = m.Yes, No = m.No, Neutral = m.Neutral, Items = m.Items, Content = s.Content != null ? s.Content.V : m.Content, Cancelable = m.Cancelable };
            shown.Chosen = i => App.Event(() =>
            {
                s.Showing = false;
                Obj listener = i == -1 ? b.Yes : i == -2 ? b.No : i == -3 ? b.Neutral : b.Items;
                if (i >= 0 && b.Multi != null) vm.Call(b.Multi, "onClick(android/content/DialogInterface,I,Z)V", d, i, true);
                if (listener != null) vm.Call(listener, "onClick(android/content/DialogInterface,I)V", d, i);
                Dismissed(d, s);
            });
            shown.Cancelled = () => App.Event(() =>
            {
                s.Showing = false;
                Obj cancel = s.OnCancel ?? b.Cancel;
                if (cancel != null) vm.Call(cancel, "onCancel(android/content/DialogInterface)V", d);
                Dismissed(d, s);
            });
            App.Host.Dialog(shown);
            s.Shown = shown;
        }

        void Dismissed(Obj d, DialogState s)
        {
            Obj listener = s.OnDismiss ?? s.B.Dismiss;
            if (listener != null) vm.Call(listener, "onDismiss(android/content/DialogInterface)V", d);
        }

        void Dismiss(Obj d, DialogState s)
        {
            if (!s.Showing) return;
            s.Showing = false;
            if (s.Shown != null && s.Shown.Close != null) s.Shown.Close();
            Dismissed(d, s);
        }

        object OfDialog(Obj o, DialogState s, MethodRef f, Args a)
        {
            DialogModel m = s.B.M;
            switch (f.Name)
            {
                case "show": Open(o, s); return null;
                case "dismiss": case "hide": case "cancel": Dismiss(o, s); return null;
                case "isShowing": return s.Showing;
                case "setTitle": m.Title = DialogText(f, a, 0); return null;
                case "setMessage": m.Message = DialogText(f, a, 0); return null;
                case "setCancelable": m.Cancelable = a.Z(0); return null;
                case "setContentView": s.Content = f.Shorty[1] == 'I' ? App.Inflate(a.I(0), null, false) : (ViewPeer)a.Ob(0).Peer; App.Backdrop(s.Content.V); return null;
                case "findViewById": { var v = FindView(s.Content != null ? s.Content.V : m.Content, a.I(0)); return v == null ? null : v.Java; }
                case "setButton":
                {
                    int which = a.I(0);
                    if (which == -1) { m.Yes = DialogText(f, a, 1); s.B.Yes = a.Ob(2); }
                    else if (which == -2) { m.No = DialogText(f, a, 1); s.B.No = a.Ob(2); }
                    else { m.Neutral = DialogText(f, a, 1); s.B.Neutral = a.Ob(2); }
                    return null;
                }
                case "setOnDismissListener": s.OnDismiss = a.Ob(0); return null;
                case "setOnCancelListener": s.OnCancel = a.Ob(0); return null;
                case "setCanceledOnTouchOutside": case "setOnShowListener": case "setOwnerActivity": case "setIndeterminate": case "setProgressStyle": case "setProgress": case "setMax": case "requestWindowFeature":
                    return f.Shorty[0] == 'Z' ? (object)true : null;
                case "getContext": return App.Context;
                case "getWindow": return New("android/view/Window", new Marker("window"));
                case "onCreate": case "onStart": case "onStop": return null;
            }
            return NotHere;
        }

        // ProgressDialog.show(context, title, message...)
        object ShowProgress(MethodRef f, Args a)
        {
            var b = new DialogBuilder();
            b.M.Title = a.O[1] == null ? "" : Str(a.O[1]);
            b.M.Message = a.O[2] == null ? "" : Str(a.O[2]);
            b.M.Cancelable = a.Count > 4 && a.Z(4);
            var d = New("android/app/ProgressDialog", new DialogState { B = b, Progress = true });
            Open(d, (DialogState)d.Peer);
            return d;
        }

        // ---- toasts and menus ----

        object OfToast(ToastData t, MethodRef f, Args a)
        {
            switch (f.Name)
            {
                case "show":
                    if (t.View != null) t.Text = string.Join(" ", Walk(t.View).Where(v => v.Text.Length > 0).Select(v => v.Text));
                    App.Host.Toast(t.Text ?? ""); return null;
                case "setText": t.Text = f.Shorty[1] == 'I' ? App.TextOf(a.I(0)) : Str(a.O[0]); return null;
                case "setView": t.View = a.Peer<ViewPeer>(0).V; return null;
                case "setGravity": case "setDuration": case "cancel": case "setMargin": return null;
            }
            return NotHere;
        }

        object OfMenu(MenuList menu, MethodRef f, Args a)
        {
            switch (f.Name)
            {
                case "add": case "addSubMenu":
                {
                    var e = new MenuEntry();
                    if (a.Count == 1) e.Title = DialogText(f, a, 0);
                    else { e.Id = a.I(1); e.Title = DialogText(f, a, 3); }
                    menu.Entries.Add(e);
                    return f.Name == "add" ? New("android/view/MenuItem", e) : New("android/view/SubMenu", new MenuList { A = menu.A, Own = new List<MenuEntry>() });
                }
                case "findItem": { var e = menu.Entries.FirstOrDefault(m => m.Id == a.I(0)); return e == null ? null : New("android/view/MenuItem", e); }
                case "getItem": return New("android/view/MenuItem", menu.Entries[a.I(0)]);
                case "size": return menu.Entries.Count;
                case "clear": menu.Entries.Clear(); return null;
                case "removeItem": menu.Entries.RemoveAll(m => m.Id == a.I(0)); return null;
                case "setGroupVisible": case "setGroupEnabled": case "close": return null;
            }
            return NotHere;
        }

        object OfMenuItem(Obj o, MenuEntry e, MethodRef f, Args a)
        {
            switch (f.Name)
            {
                case "getItemId": return e.Id;
                case "getTitle": return e.Title;
                case "setTitle": e.Title = DialogText(f, a, 0); return o;
                case "setEnabled": e.Enabled = a.Z(0); return o;
                case "isEnabled": return e.Enabled;
                case "getGroupId": case "getOrder": return 0;
                case "setIcon": case "setShowAsAction": case "setShowAsActionFlags": case "setVisible": case "setCheckable": case "setChecked": case "setIntent": case "setShortcut":
                    return f.Shorty[0] == 'V' ? null : o;
                case "isChecked": return false;
            }
            return NotHere;
        }
    }
}

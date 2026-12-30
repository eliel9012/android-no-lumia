// Android apps for Windows 10 Mobile. © Eliel 2026
// Layout and menu XML, styles and the other resources that need the APK.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Droid
{
    public sealed partial class AppRun
    {
        /// <summary>A style's items by attribute name, its parents' first.</summary>
        void StyleInto(int id, Dictionary<string, ResValue> attr, int depth)
        {
            if (id >> 24 == 1)
            {
                // the framework's text appearances: only the size matters
                if (id == 0x01030042 || id == 0x01010040) Size(attr, 22);
                else if (id == 0x01030044 || id == 0x01010041) Size(attr, 18);
                else if (id == 0x01030046 || id == 0x01010042) Size(attr, 14);
                return;
            }
            var s = Res.StyleOf(id);
            if (s == null || depth > 8) return;
            if (s.Parent != 0) StyleInto(s.Parent, attr, depth + 1);
            foreach (var item in s.Items)
            {
                string name;
                name = AttrNames.Of(item.Key);
                if (name == null)
                {
                    name = item.Key >> 24 == 1 ? null : Res.NameOf(item.Key);
                    if (name == null || !name.StartsWith("attr/")) continue;
                    name = name.Substring(5);
                }
                if (name == "textAppearance") StyleInto(item.Value.Data, attr, depth + 1);
                else attr[name] = item.Value;
            }
        }

        static void Size(Dictionary<string, ResValue> attr, int size) { attr["textSize"] = new ResValue { Type = 0x10, Data = size }; }

        internal ViewPeer Inflate(int id, Obj parent, bool attach, StackEntry screen = null)
        {
            View into = parent == null ? null : ((ViewPeer)parent.Peer).V;
            var made = Builtin(id);
            if (made == null)
            {
                var v = Res.Get(id);
                byte[] raw = v.Text == null ? null : File(v.Text);
                if (raw == null) throw Vm.Error("java/lang/RuntimeException", "layout 0x" + id.ToString("x8") + " não existe");
                XmlNode root = BinaryXml.Read(raw);
                if (root.Name == "merge")
                {
                    if (into == null && screen == null) throw Vm.Error("java/lang/RuntimeException", "<merge> sem um pai");
                    var box = into == null ? J.NewView("FrameLayout") : null;
                    foreach (XmlNode k in root.Kids) Node(k, box == null ? into : box.V, 0);
                    return box ?? (ViewPeer)parent.Peer;
                }
                made = Node(root, into, 0, attach);
            }
            else if (into != null)
            {
                Java.DefaultSize(into, made.V);
                if (attach) J.AddView(into, made.V);
            }
            return attach && into != null ? (ViewPeer)parent.Peer : made;
        }

        /// <summary>android.R.layout.simple_list_item_1 and friends.</summary>
        ViewPeer Builtin(int id)
        {
            if (id >> 24 != 1) return null;
            if (id == 0x01090004)
            {
                var two = J.NewView("LinearLayout");
                two.V.Vertical = true; two.V.Width = -1; two.V.Padding = new double[] { 12, 6, 12, 6 };
                foreach (int text in new[] { 0x01020014, 0x01020015 })
                {
                    var line = J.NewView("TextView");
                    line.V.Id = text; line.V.Width = -1; line.V.TextSize = text == 0x01020014 ? 18 : 14;
                    J.AddView(two.V, line.V);
                }
                return two;
            }
            var one = J.NewView(id == 0x01090005 || id == 0x01090010 ? "CheckBox" : id == 0x0109000f ? "RadioButton" : "TextView");
            one.V.Id = 0x01020014; one.V.Width = -1; one.V.TextSize = id == 0x01090003 ? 18 : 16;
            one.V.Padding = new double[] { 12, 10, 12, 10 };
            return one;
        }

        ViewPeer Node(XmlNode n, View parent, int depth, bool attach = true)
        {
            if (depth > 40) throw Vm.Error("java/lang/StackOverflowError", "layout recursivo");
            string tag = n.Name;
            if (tag == "requestFocus" || tag == "fragment" || tag == "tag") return null;
            if (tag == "include")
            {
                ResValue layout;
                if (!n.Attr.TryGetValue("layout", out layout) || parent == null) return null;
                var v = Res.Get(layout.Data);
                byte[] raw = v.Text == null ? null : File(v.Text);
                if (raw == null) return null;
                XmlNode root = BinaryXml.Read(raw);
                if (root.Name == "merge") { foreach (XmlNode k in root.Kids) Node(k, parent, depth + 1); return null; }
                // the include's own id and size win
                foreach (var a in n.Attr) if (a.Key != "layout") root.Attr[a.Key] = a.Value;
                return Node(root, parent, depth + 1, attach);
            }
            if (tag == "view") tag = n.Text("class");
            var made = Make(tag, n);
            if (parent != null) Java.DefaultSize(parent, made.V);
            Attributes(made, n);
            if (parent != null && attach) J.AddView(parent, made.V);
            // a layout inflated without being attached still sizes itself by the parent it is meant for
            foreach (XmlNode k in n.Kids) Node(k, made.V, depth + 1);
            Vm.Call(made.Self, "onFinishInflate()V");
            return made;
        }

        ViewPeer Make(string tag, XmlNode n)
        {
            string cls = tag.IndexOf('.') >= 0 ? tag.Replace('.', '/') : Java.ViewClass(tag);
            if (Vm.InApp(cls))
            {
                var c = Vm.Class(cls);
                Vm.Init(c);
                var self = new Obj(c);
                var attrs = J.New("android/util/AttributeSet", n);
                if (!Vm.Call(self, "<init>(android/content/Context,android/util/AttributeSet)V", Context, attrs)
                    && !Vm.Call(self, "<init>(android/content/Context,android/util/AttributeSet,I)V", Context, attrs, 0))
                    Vm.Call(self, "<init>(android/content/Context)V", Context);
                return self.Peer as ViewPeer ?? J.NewView(J.KindOf(c), self);
            }
            string kind = J.KindOf(Vm.Class(cls));
            if (kind == "View" && cls != "android/view/View")
                J.Missing["view " + cls.Replace('/', '.')] = 1;
            return J.NewView(kind);
        }

        /// <summary>The element's attributes over its style's.</summary>
        internal void Attributes(ViewPeer p, XmlNode n)
        {
            var attr = new Dictionary<string, ResValue>();
            ResValue v;
            if (n.Attr.TryGetValue("textAppearance", out v)) StyleInto(v.Data, attr, 0);
            if (n.Attr.TryGetValue("style", out v))
            {
                if (v.Data == 0x01010078 || n.Name.EndsWith("ProgressBar") && v.Data == 0x01030074) p.V.Indeterminate = false;
                if (v.Type == 1) StyleInto(v.Data, attr, 0);
            }
            foreach (var a in n.Attr) attr[a.Key] = a.Value;
            foreach (var a in attr) Attribute(p, a.Key, a.Value);
            SizeByImage(p);
        }

        void Attribute(ViewPeer p, string name, ResValue raw)
        {
            if (raw.Type == 2) return;                  // a theme attribute: the host's theme decides
            View v = p.V;
            if (name == "id") { v.Id = raw.Data; return; }
            if (name == "style" || name == "textAppearance" || name == "layout") return;
            int id;
            ResValue r = Value(raw, out id);
            double d = ResourceTable.Dimension(r);
            string s = raw.Type == 3 ? raw.Text : ResourceTable.Text(r);
            switch (name)
            {
                case "layout_width": v.Width = d; break;
                case "layout_height": v.Height = d; break;
                case "layout_weight": v.Weight = r.Type == 4 ? Bits.F(r.Data) : r.Data; break;
                case "layout_margin": v.Margin = new[] { d, d, d, d }; break;
                case "layout_marginLeft": case "layout_marginStart": v.Margin[0] = d; break;
                case "layout_marginTop": v.Margin[1] = d; break;
                case "layout_marginRight": case "layout_marginEnd": v.Margin[2] = d; break;
                case "layout_marginBottom": v.Margin[3] = d; break;
                case "layout_marginHorizontal": v.Margin[0] = v.Margin[2] = d; break;
                case "layout_marginVertical": v.Margin[1] = v.Margin[3] = d; break;
                case "padding": v.Padding = new[] { d, d, d, d }; break;
                case "paddingLeft": case "paddingStart": v.Padding[0] = d; break;
                case "paddingTop": v.Padding[1] = d; break;
                case "paddingRight": case "paddingEnd": v.Padding[2] = d; break;
                case "paddingBottom": v.Padding[3] = d; break;
                case "paddingHorizontal": v.Padding[0] = v.Padding[2] = d; break;
                case "paddingVertical": v.Padding[1] = v.Padding[3] = d; break;
                case "layout_gravity": v.LayoutGravity = r.Data; break;
                case "gravity": v.Gravity = r.Data; break;
                case "orientation": v.Vertical = r.Data == 1; break;
                case "visibility": v.Visibility = r.Data == 1 ? 4 : r.Data == 2 ? 8 : 0; break;
                case "text": v.Text = s; break;
                case "textOff": if (v.Kind == "ToggleButton" && !v.Checked) v.Text = s; break;
                case "hint": v.Hint = s; break;
                case "textSize": v.TextSize = d; break;
                case "textColor": v.TextColor = ColorOf(raw); break;
                case "textStyle": v.Bold = (r.Data & 1) != 0; v.Italic = (r.Data & 2) != 0; break;
                case "background": J.Look(p, Drawable(raw)); break;
                case "src": case "srcCompat": { var d0 = Drawable(raw); v.Image = d0 == null ? null : d0.Image; if (d0 != null) { p.ImageDensity = d0.Density; if (d0.Image == null && d0.Color != null) v.Background = d0.Color; } break; }
                case "enabled": v.Enabled = r.Data != 0; break;
                case "clickable": v.Clickable = r.Data != 0; break;
                case "checked": v.Checked = r.Data != 0; break;
                case "max": v.Max = r.Data; break;
                case "numStars": v.Max = r.Data; break;
                case "progress": v.Progress = r.Data; break;
                case "rating": v.Progress = (int)Math.Round(r.Type == 4 ? Bits.F(r.Data) : r.Data); break;
                case "indeterminate": v.Indeterminate = r.Data != 0; break;
                case "singleLine": v.SingleLine = r.Data != 0; break;
                case "maxLines": case "lines": v.MaxLines = r.Data; break;
                case "inputType": v.InputType = r.Data; break;
                case "password": if (r.Data != 0) v.InputType = 0x81; break;
                case "scaleType": v.ScaleType = Java.ScaleName(r.Data); break;
                case "alpha": v.Alpha = r.Type == 4 ? Bits.F(r.Data) : r.Data; break;
                case "minWidth": v.MinWidth = d; break;
                case "minHeight": v.MinHeight = d; break;
                case "numColumns": case "columnCount": if (r.Data > 0) v.Columns = r.Data; break;
                case "tag": p.Tag = s; break;
                case "onClick": p.ClickName = s; J.MakeClickable(p); break;
                case "entries": J.SetEntries(p, TextArray(id != 0 ? id : raw.Data)); break;
                default:
                    if (name.StartsWith("layout_align") || name.StartsWith("layout_center") || name == "layout_below" || name == "layout_above" || name == "layout_toLeftOf"
                        || name == "layout_toRightOf" || name == "layout_toStartOf" || name == "layout_toEndOf")
                    {
                        if (raw.Type == 0x12 && raw.Data == 0) break;
                        if (v.Rules == null) v.Rules = new Dictionary<string, int>();
                        v.Rules[name.Replace("StartOf", "LeftOf").Replace("EndOf", "RightOf").Replace("Start", "Left").Replace("End", "Right")] = raw.Type == 1 ? raw.Data : -1;
                    }
                    break;
            }
        }

        internal string[] TextArray(int id)
        {
            var list = Res.Texts(id);
            return list;
        }

        internal int[] NumberArray(int id) { return Res.Numbers(id); }
        internal int ResourceId(string typeSlashName) { return Res.Id(typeSlashName); }

        internal string Plural(int id, int n)
        {
            // zero, one, two... are the framework attributes 0x01000004 on
            string s = n == 1 ? Res.Plural(id, 0x01000006) : n == 0 && Host.Language != "pt" && Host.Language != "en" ? Res.Plural(id, 0x01000005) : null;
            return s ?? Res.Plural(id, 0x01000004) ?? "";
        }

        internal string[] Assets(string dir)
        {
            string prefix = "assets/" + (dir.Length == 0 ? "" : dir.TrimEnd('/') + "/");
            return zip.Entries.Where(e => e.FullName.StartsWith(prefix)).Select(e => e.FullName.Substring(prefix.Length).Split('/')[0]).Distinct().ToArray();
        }

        /// <summary>A ListActivity without its own layout is one list.</summary>
        internal void ListContent(StackEntry s)
        {
            var list = J.NewView("ListView");
            list.V.Id = 0x0102000a; list.V.Width = -1; list.V.Height = -1;
            s.A.Content = list.V;
            Backdrop(list.V);
            Changed(s);
        }

        internal void InflateMenu(int id, MenuList menu)
        {
            var v = Res.Get(id);
            byte[] raw = v.Text == null ? null : File(v.Text);
            if (raw != null) MenuNode(BinaryXml.Read(raw), menu);
        }

        void MenuNode(XmlNode n, MenuList menu)
        {
            if (n.Name == "item" && n.First("menu") == null)
            {
                var entry = new MenuEntry();
                ResValue v;
                int ignored;
                if (n.Attr.TryGetValue("id", out v)) entry.Id = v.Data;
                if (n.Attr.TryGetValue("title", out v)) entry.Title = v.Type == 3 ? v.Text : ResourceTable.Text(Value(v, out ignored));
                if (n.Attr.TryGetValue("enabled", out v)) entry.Enabled = v.Data != 0;
                if (!n.Attr.TryGetValue("visible", out v) || v.Data != 0) menu.A.Menu.Add(entry);
            }
            foreach (XmlNode k in n.Kids) MenuNode(k, menu);
        }
    }

    public sealed partial class Java
    {
        public Obj Wrap(Picked d) { return d == null ? null : New("android/graphics/drawable/Drawable", d); }

        public void MakeClickable(ViewPeer p) { Clickable(p); }

        public void Look(ViewPeer p, Picked d) { if (d != null) App.Paint(p.V, d); }

        object OfDrawable(Picked d, MethodRef f, Args a)
        {
            switch (f.Name)
            {
                case "getIntrinsicWidth": case "getIntrinsicHeight":
                {
                    int w, h;
                    if (d.Image == null || !ImageSize(d.Image, out w, out h)) return -1;
                    return (f.Name == "getIntrinsicWidth" ? w : h) * 160 / d.Density;
                }
                case "getColor": return unchecked((int)(d.Color ?? 0));
                case "setBounds": case "setAlpha": case "setColorFilter": case "setCallback": case "draw": case "setFilterBitmap": return null;
                case "mutate": return New("android/graphics/drawable/Drawable", new Picked { Color = d.Color, Image = d.Image, Density = d.Density });
                case "getBitmap": return d.Image == null ? null : NewBitmap(d.Image, d.Density);
            }
            return NotHere;
        }
    }
}

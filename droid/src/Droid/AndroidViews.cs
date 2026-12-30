// Android apps for Windows 10 Mobile. © Eliel 2026
// Widgets: the Java object in front of each host View.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Droid
{
    /// <summary>What stands behind a view's Java object.</summary>
    public sealed class ViewPeer
    {
        public View V; public Obj Self;
        public object Tag; public Dictionary<int, object> Tags;
        public Obj OnClick, OnLongClick, OnTouch, OnChecked, OnGroup, OnSeek, OnItem, OnItemLong, OnSelected, OnEditor, OnFocus;
        public string ClickName;                    // android:onClick
        public List<Obj> Watchers;
        public Adapter Adapter;
        public Obj Editable;
        public double Width, Height;                // as last drawn
        public bool Drawn, TakesTouch, SizedByImage;
        public int ImageDensity = 160;
    }

    public sealed class LayoutHolder { public View V; }
    public sealed class EditableText { public ViewPeer P; public string Text { get { return P.V.Text; } } }

    public sealed partial class Java
    {
        static readonly string[] RuleNames = {
            "layout_toLeftOf", "layout_toRightOf", "layout_above", "layout_below", "layout_alignBaseline", "layout_alignLeft", "layout_alignTop", "layout_alignRight",
            "layout_alignBottom", "layout_alignParentLeft", "layout_alignParentTop", "layout_alignParentRight", "layout_alignParentBottom", "layout_centerInParent",
            "layout_centerHorizontal", "layout_centerVertical", "layout_toLeftOf", "layout_toRightOf", "layout_alignLeft", "layout_alignRight", "layout_alignParentLeft", "layout_alignParentRight" };

        public ViewPeer Peer(View v) { return (ViewPeer)v.Java.Peer; }

        /// <summary>A new view of a kind, with its Java object (self when the app's class is being built).</summary>
        public ViewPeer NewView(string kind, Obj self = null)
        {
            var v = new View { Kind = kind };
            if (self == null) self = new Obj(vm.Class(ViewClass(kind)));
            var p = new ViewPeer { V = v, Self = self };
            v.Java = self; self.Peer = p;
            switch (kind)
            {
                case "Button": case "ToggleButton": v.Clickable = true; v.Gravity = 17; if (kind == "ToggleButton") v.Text = "OFF"; break;
                case "ImageButton": v.Clickable = true; break;
                case "LinearLayout": case "TableRow": break;
                case "RadioGroup": case "ScrollView": case "TableLayout": v.Vertical = true; break;
                case "SeekBar": case "RatingBar": v.Indeterminate = false; if (kind == "RatingBar") v.Max = 5; break;
                case "EditText": case "AutoCompleteTextView": v.Clickable = true; break;
            }
            if (App != null) { if (App.Light) v.TextColor = 0xff000000; Hook(p); }
            return p;
        }

        /// <summary>What the host reports goes to the app's listeners.</summary>
        void Hook(ViewPeer p)
        {
            View v = p.V;
            switch (v.Kind)
            {
                case "EditText": case "AutoCompleteTextView": v.Typed = s => App.Event(() => SetText(p, s, false)); break;
                case "CheckBox": case "RadioButton": case "ToggleButton": case "Switch": case "CheckedTextView":
                    v.CheckedByUser = on => App.Event(() => { SetChecked(p, on); PerformClick(p); }); break;
                case "SeekBar": case "RatingBar":
                    v.Slid = n => App.Event(() =>
                    {
                        if (v.Progress == n) return;
                        v.Progress = n;
                        if (p.OnSeek != null) vm.Call(p.OnSeek, "onProgressChanged(android/widget/SeekBar,I,Z)V", p.Self, n, true);
                        if (p.OnSeek != null) vm.Call(p.OnSeek, "onRatingChanged(android/widget/RatingBar,F,Z)V", p.Self, (float)n, true);
                    });
                    break;
            }
        }

        void Clickable(ViewPeer p)
        {
            p.V.Clickable = true;
            if (p.V.CheckedByUser == null) p.V.Click = () => App.Event(() => PerformClick(p));
        }

        bool PerformClick(ViewPeer p)
        {
            if (!p.V.Enabled) return false;
            if (p.OnClick != null) { vm.Call(p.OnClick, "onClick(android/view/View)V", p.Self); return true; }
            if (p.ClickName != null)
            {
                var top = App.TopScreen;
                if (top == null) return false;
                if (!vm.Call(top.Self, p.ClickName + "(android/view/View)V", p.Self)) Lack(new MethodRef { Class = top.Self.C.Name, Sig = p.ClickName + "(android/view/View)V" });
                return true;
            }
            return false;
        }

        public void SetText(ViewPeer p, string text, bool touch = true)
        {
            View v = p.V;
            string before = v.Text;
            if (text == null) text = "";
            if (before == text) return;
            if (p.Watchers != null)
                foreach (Obj w in p.Watchers.ToArray()) vm.Call(w, "beforeTextChanged(java/lang/CharSequence,I,I,I)V", before, 0, before.Length, text.Length);
            v.Text = text;
            if (touch) v.Touch("text");
            if (p.Watchers != null)
                foreach (Obj w in p.Watchers.ToArray())
                {
                    vm.Call(w, "onTextChanged(java/lang/CharSequence,I,I,I)V", text, 0, before.Length, text.Length);
                    vm.Call(w, "afterTextChanged(android/text/Editable)V", Editable(p));
                }
        }

        Obj Editable(ViewPeer p) { return p.Editable ?? (p.Editable = New("android/text/Editable", new EditableText { P = p })); }

        public void SetChecked(ViewPeer p, bool on)
        {
            View v = p.V;
            bool changed = v.Checked != on;
            v.Checked = on;
            if (v.Kind == "ToggleButton") { v.Text = on ? "ON" : "OFF"; v.Touch("text"); }
            v.Touch("checked");
            if (!changed) return;
            if (p.OnChecked != null) vm.Call(p.OnChecked, "onCheckedChanged(android/widget/CompoundButton,Z)V", p.Self, on);
            var group = v.Parent;
            if (!on || v.Kind != "RadioButton" || group == null || group.Kind != "RadioGroup") return;
            foreach (View other in group.Kids.ToArray())
                if (other != v && other.Checked) SetChecked(Peer(other), false);
            var g = Peer(group);
            if (g.OnGroup != null) vm.Call(g.OnGroup, "onCheckedChanged(android/widget/RadioGroup,I)V", g.Self, v.Id);
        }

        public static View FindView(View v, int id)
        {
            if (v == null) return null;
            if (v.Id == id) return v;
            foreach (View k in v.Kids) { var found = FindView(k, id); if (found != null) return found; }
            return null;
        }

        /// <summary>Android's default LayoutParams for a child of this parent.</summary>
        public static void DefaultSize(View parent, View child)
        {
            child.Width = -2; child.Height = -2;
            if (parent.Kind == "LinearLayout" && parent.Vertical || parent.Kind == "ScrollView" || parent.Kind == "RadioGroup" && parent.Vertical) child.Width = -1;
            if (parent.Kind == "TableLayout") child.Width = -1;
            if (parent.Kind == "FrameLayout") { child.Width = -1; child.Height = -1; }
        }

        static void Apply(View from, View to)
        {
            to.Width = from.Width; to.Height = from.Height; to.Weight = from.Weight; to.LayoutGravity = from.LayoutGravity;
            Array.Copy(from.Margin, to.Margin, 4);
            to.Rules = from.Rules;
        }

        public void AddView(View parent, View child, int at = -1, View layout = null)
        {
            if (child.Parent != null) throw vm.Error("java/lang/IllegalStateException", "The specified child already has a parent");
            if (layout != null && layout != child) Apply(layout, child);
            child.Parent = parent;
            if (at < 0 || at > parent.Kids.Count) parent.Kids.Add(child); else parent.Kids.Insert(at, child);
            parent.Touch("kids");
        }

        static void RemoveFromParent(View child)
        {
            var parent = child.Parent;
            if (parent == null) return;
            parent.Kids.Remove(child);
            child.Parent = null;
            parent.Touch("kids");
        }

        static double Dp(MethodRef f, Args a, int i) { return f.Shorty[i + 1] == 'F' ? a.F(i) : a.I(i); }

        uint? ColorArg(int c) { return unchecked((uint)c); }

        object OfView(ViewPeer p, MethodRef f, Args a)
        {
            View v = p.V;
            switch (f.Name)
            {
                case "getId": return v.Id;
                case "setId": v.Id = a.I(0); return null;
                case "findViewById": { var found = FindView(v, a.I(0)); return found == null ? null : found.Java; }
                case "findViewWithTag": return Walk(v).Where(k => Same(Peer(k).Tag, a.O[0])).Select(k => (object)k.Java).FirstOrDefault();
                case "getContext": return App.Context;
                case "getResources": return App.Resources;
                case "setTag": if (a.Count == 2) { (p.Tags ?? (p.Tags = new Dictionary<int, object>()))[a.I(0)] = a.O[1]; } else p.Tag = a.O[0]; return null;
                case "getTag": { object t = null; if (a.Count == 0) return p.Tag; if (p.Tags != null) p.Tags.TryGetValue(a.I(0), out t); return t; }

                // ---- text ----
                case "setText":
                    SetText(p, f.Shorty[1] == 'I' ? App.TextOf(a.I(0)) : f.Sig.StartsWith("setText([C") ? new string(((Arr)a.O[0]).P.Skip(a.I(1)).Take(a.I(2)).Select(c => (char)c).ToArray()) : a.O[0] == null ? "" : Str(a.O[0]));
                    return null;
                case "getText": return f.Sig.EndsWith(")android/text/Editable") ? Editable(p) : (object)v.Text;
                case "getEditableText": return Editable(p);
                case "append": SetText(p, v.Text + Arg(f, a, 0)); return null;
                case "length": return v.Text.Length;
                case "setHint": v.Hint = f.Shorty[1] == 'I' ? App.TextOf(a.I(0)) : Str(a.O[0]); v.Touch("text"); return null;
                case "getHint": return v.Hint;
                case "setError": if (a.Count > 0 && a.O[0] != null) App.Host.Toast(Str(a.O[0])); return null;
                case "addTextChangedListener": (p.Watchers ?? (p.Watchers = new List<Obj>())).Add(a.Ob(0)); return null;
                case "removeTextChangedListener": if (p.Watchers != null) p.Watchers.Remove(a.Ob(0)); return null;
                case "setTextSize": v.TextSize = a.F(a.Count - 1) * (a.Count == 2 && a.I(0) == 3 ? 160.0 / 72 : 1); v.Touch("style"); return null;
                case "getTextSize": return (float)v.TextSize;
                case "setTextColor":
                    if (f.Shorty[1] == 'I') v.TextColor = ColorArg(a.I(0));
                    else { var list = a.Peer<Picked>(0); if (list != null) v.TextColor = list.Color; }
                    v.Touch("style"); return null;
                case "getCurrentTextColor": return unchecked((int)(v.TextColor ?? 0xff000000));
                case "setTypeface":
                {
                    var face = a.Peer<FontFace>(0);
                    int style = a.Count > 1 ? a.I(1) : -1;
                    v.Bold = style >= 0 ? (style & 1) != 0 : face != null && face.Bold;
                    v.Italic = style >= 0 ? (style & 2) != 0 : face != null && face.Italic;
                    v.Touch("style"); return null;
                }
                case "setGravity": v.Gravity = a.I(0); v.Touch("layout"); return null;
                case "getGravity": return v.Gravity;
                case "setSingleLine": v.SingleLine = a.Count == 0 || a.Z(0); v.Touch("style"); return null;
                case "setMaxLines": case "setLines": v.MaxLines = a.I(0); v.Touch("style"); return null;
                case "getLineCount": return v.Text.Split('\n').Length;
                case "setInputType": v.InputType = a.I(0); v.Touch("style"); return null;
                case "getInputType": return v.InputType;
                case "setSelection":
                    if (p.Adapter == null && (v.Kind == "EditText" || v.Kind == "AutoCompleteTextView")) return null;
                    Select(p, a.I(0)); return null;

                // ---- looks ----
                case "setBackgroundColor": v.Background = ColorArg(a.I(0)); v.BackgroundImage = null; v.Touch("style"); return null;
                case "setBackgroundResource": App.Paint(v, App.Drawable(a.I(0))); return null;
                case "setBackground": case "setBackgroundDrawable": App.Paint(v, a.Peer<Picked>(0)); return null;
                case "setImageResource": App.Picture(p, App.Drawable(a.I(0))); return null;
                case "setImageDrawable": App.Picture(p, a.Peer<Picked>(0)); return null;
                case "setImageBitmap": { var bmp = a.Peer<Picture>(0); App.Picture(p, bmp == null ? null : new Picked { Image = bmp.Data, Density = bmp.Density }); return null; }
                case "setImageURI": return null;
                case "setScaleType": { var k = (KeyValuePair<string, int>)a.Ob(0).Peer; v.ScaleType = ScaleName(k.Value); v.Touch("image"); return null; }
                case "setAlpha": v.Alpha = f.Shorty[1] == 'F' ? a.F(0) : a.I(0) / 255.0; v.Touch("style"); return null;
                case "getAlpha": return (float)v.Alpha;
                case "setVisibility": if (v.Visibility != a.I(0)) { v.Visibility = a.I(0); v.Touch("visibility"); } return null;
                case "getVisibility": return v.Visibility;
                case "isShown": for (View k = v; k != null; k = k.Parent) if (k.Visibility != 0) return false; return true;
                case "setEnabled": v.Enabled = a.Z(0); v.Touch("enabled"); return null;
                case "isEnabled": return v.Enabled;
                case "setPadding": case "setPaddingRelative": for (int i = 0; i < 4; i++) v.Padding[i] = a.I(i); v.Touch("layout"); return null;
                case "getPaddingLeft": return (int)v.Padding[0];
                case "getPaddingTop": return (int)v.Padding[1];
                case "getPaddingRight": return (int)v.Padding[2];
                case "getPaddingBottom": return (int)v.Padding[3];
                case "setMinimumWidth": case "setMinWidth": v.MinWidth = a.I(0); v.Touch("layout"); return null;
                case "setMinimumHeight": case "setMinHeight": v.MinHeight = a.I(0); v.Touch("layout"); return null;
                case "setWidth": if (v.Kind == "PopupWindow") return null; v.Width = a.I(0); v.Touch("layout"); return null;
                case "setHeight": v.Height = a.I(0); v.Touch("layout"); return null;
                case "getWidth": case "getMeasuredWidth": return (int)SizeOf(p, true);
                case "getHeight": case "getMeasuredHeight": return (int)SizeOf(p, false);
                case "setMeasuredDimension": p.Width = a.I(0); p.Height = a.I(1); return null;
                case "getLeft": case "getTop": case "getScrollX": case "getScrollY": return 0;
                case "getX": case "getY": return 0f;

                // ---- state ----
                case "isChecked": return v.Checked;
                case "setChecked": SetChecked(p, a.Z(0)); return null;
                case "toggle": SetChecked(p, !v.Checked); return null;
                case "setTextOn": case "setTextOff": return null;
                case "check": { var kid = FindView(v, a.I(0)); if (kid != null) SetChecked(Peer(kid), true); return null; }
                case "clearCheck": foreach (View k in v.Kids) if (k.Checked) SetChecked(Peer(k), false); return null;
                case "getCheckedRadioButtonId": return v.Kids.Where(k => k.Checked).Select(k => k.Id).DefaultIfEmpty(-1).First();
                case "setProgress": v.Progress = Math.Max(0, Math.Min(v.Max, a.I(0))); v.Touch("progress"); return null;
                case "getProgress": return v.Progress;
                case "incrementProgressBy": v.Progress = Math.Min(v.Max, v.Progress + a.I(0)); v.Touch("progress"); return null;
                case "setMax": v.Max = a.I(0); v.Touch("progress"); return null;
                case "getMax": return v.Max;
                case "setNumStars": v.Max = a.I(0); v.Touch("progress"); return null;
                case "setRating": v.Progress = (int)Math.Round(a.F(0)); v.Touch("progress"); return null;
                case "getRating": return (float)v.Progress;
                case "setIndeterminate": v.Indeterminate = a.Z(0); v.Touch("progress"); return null;

                // ---- listeners ----
                case "setOnClickListener": p.OnClick = a.Ob(0); if (p.OnClick != null) { Clickable(p); v.Touch("enabled"); } return null;
                case "setClickable": v.Clickable = a.Z(0); if (v.Clickable) Clickable(p); return null;
                case "isClickable": return v.Clickable;
                case "setOnLongClickListener":
                    p.OnLongClick = a.Ob(0);
                    v.LongClick = () => { bool used = false; App.Event(() => used = vm.Call(p.OnLongClick, "onLongClick(android/view/View)Z", p.Self) && vm.RP != 0); return used; };
                    return null;
                case "setOnTouchListener": p.OnTouch = a.Ob(0); TakeTouches(p); return null;
                case "setOnCheckedChangeListener": if (v.Kind == "RadioGroup") p.OnGroup = a.Ob(0); else p.OnChecked = a.Ob(0); return null;
                case "setOnSeekBarChangeListener": case "setOnRatingBarChangeListener": p.OnSeek = a.Ob(0); return null;
                case "setOnItemClickListener": p.OnItem = a.Ob(0); return null;
                case "setOnItemLongClickListener": p.OnItemLong = a.Ob(0); return null;
                case "setOnItemSelectedListener": p.OnSelected = a.Ob(0); if (p.Adapter != null) SelectSoon(p); return null;
                case "setOnEditorActionListener": p.OnEditor = a.Ob(0); return null;
                case "setOnKeyListener": case "setOnFocusChangeListener": case "setOnScrollListener": case "setOnCreateContextMenuListener": return null;
                case "performClick": return PerformClick(p);
                case "callOnClick": return PerformClick(p);

                // ---- tree ----
                case "addView":
                {
                    View child = a.Peer<ViewPeer>(0).V;
                    View layout = null; int at = -1;
                    if (a.Count == 2) { if (f.Shorty[2] == 'I') at = a.I(1); else layout = a.Peer<LayoutHolder>(1).V; }
                    if (a.Count == 3)
                    {
                        if (f.Shorty[2] == 'I' && f.Shorty[3] == 'I') { DefaultSize(v, child); child.Width = a.I(1); child.Height = a.I(2); }
                        else { at = a.I(1); layout = a.Peer<LayoutHolder>(2).V; }
                    }
                    if (a.Count < 2 || a.Count == 2 && at >= 0) { if (child.Width == -2 && child.Height == -2) DefaultSize(v, child); }
                    AddView(v, child, at, layout);
                    return null;
                }
                case "removeView": { var child = a.Peer<ViewPeer>(0); if (child != null && child.V.Parent == v) RemoveFromParent(child.V); return null; }
                case "removeViewAt": RemoveFromParent(v.Kids[a.I(0)]); return null;
                case "removeAllViews": foreach (View k in v.Kids) k.Parent = null; v.Kids.Clear(); v.Touch("kids"); return null;
                case "getChildCount": return v.Kids.Count;
                case "getChildAt": return a.I(0) >= 0 && a.I(0) < v.Kids.Count ? v.Kids[a.I(0)].Java : null;
                case "indexOfChild": return v.Kids.IndexOf(a.Peer<ViewPeer>(0).V);
                case "getParent": return v.Parent == null ? null : v.Parent.Java;
                case "getRootView": { View k = v; while (k.Parent != null) k = k.Parent; return k.Java; }
                case "setOrientation": v.Vertical = a.I(0) == 1; v.Touch("layout"); return null;
                case "getOrientation": return v.Vertical ? 1 : 0;
                case "setWeightSum": case "setStretchAllColumns": case "setColumnStretchable": case "setRowCount": return null;
                case "setColumnCount": case "setNumColumns": v.Columns = Math.Max(1, a.I(0)); v.Touch("layout"); return null;
                case "getLayoutParams": return New("android/view/ViewGroup$LayoutParams", new LayoutHolder { V = v });
                case "setLayoutParams": { var holder = a.Peer<LayoutHolder>(0); if (holder != null && holder.V != v) Apply(holder.V, v); v.Touch("layout"); return null; }

                // ---- adapters ----
                case "setAdapter": SetAdapter(p, a.Ob(0)); return null;
                case "getAdapter": return p.Adapter == null ? null : p.Adapter.Self;
                case "getSelectedItemPosition": return v.Selected;
                case "getSelectedItem": return p.Adapter == null || v.Selected < 0 ? null : ItemOf(p.Adapter, v.Selected);
                case "getCheckedItemPosition": return v.Selected;
                case "getItemAtPosition": return p.Adapter == null ? null : ItemOf(p.Adapter, a.I(0));
                case "getCount": return v.Count == null ? 0 : v.Count();
                case "getFirstVisiblePosition": return 0;
                case "setChoiceMode": case "setItemChecked": case "setDivider": case "setDividerHeight": case "setSelector": case "setEmptyView": case "setFastScrollEnabled": case "setTextFilterEnabled":
                case "setStackFromBottom": case "setTranscriptMode": case "setPrompt": case "setDropDownViewResource": return null;
                case "invalidateViews": v.Touch("rows"); return null;

                // ---- drawing, scrolling, time ----
                case "invalidate": case "postInvalidate": v.Touch("draw"); return null;
                case "postInvalidateDelayed": Post(() => v.Touch("draw"), a.L(0)); return null;
                case "requestLayout": case "forceLayout": v.Touch("layout"); return null;
                case "requestFocus": v.Touch("focus"); return true;
                case "clearFocus": case "setFocusable": case "setFocusableInTouchMode": case "setKeepScreenOn": case "setSoundEffectsEnabled": case "setHapticFeedbackEnabled":
                case "setContentDescription": case "setWillNotDraw": case "setLayerType": case "setSystemUiVisibility": case "setMovementMethod": case "setLinksClickable":
                case "setAllCaps": case "setEllipsize": case "setImeOptions": case "setRawInputType": case "setFilters": case "setSelectAllOnFocus": case "setAutoLinkMask":
                case "setLineSpacing": case "setShadowLayer": case "setCompoundDrawablesWithIntrinsicBounds": case "setCompoundDrawables": case "setCompoundDrawablePadding":
                case "setAnimation": case "startAnimation": case "clearAnimation": case "setElevation": case "setRotation": case "setScaleX": case "setScaleY": case "setTranslationX": case "setTranslationY":
                    return f.Shorty[0] == 'Z' ? (object)false : null;
                case "scrollTo": case "smoothScrollTo": case "fullScroll": case "smoothScrollToPosition": case "scrollBy": case "smoothScrollBy":
                    v.Touch("scroll"); return f.Shorty[0] == 'Z' ? (object)true : null;
                case "post": Post(() => RunTask(a.Ob(0)), 0); return true;
                case "postDelayed": Post(() => RunTask(a.Ob(0)), a.L(1)); return true;
                case "removeCallbacks": Forget(a.Ob(0)); return true;
                case "getHandler": return New("android/os/Handler", new HandlerData());

                // ---- the parent's side of the app's overrides ----
                case "onDraw": case "draw": case "onMeasure": case "onLayout": case "onSizeChanged": case "onAttachedToWindow": case "onDetachedFromWindow": case "onFinishInflate": case "onWindowFocusChanged":
                    return null;
                case "onTouchEvent": case "onKeyDown": case "onKeyUp": case "dispatchTouchEvent": return false;
            }
            return NotHere;
        }

        static IEnumerable<View> Walk(View v)
        {
            yield return v;
            foreach (View k in v.Kids) foreach (View d in Walk(k)) yield return d;
        }

        public static string ScaleName(int i)
        {
            string[] names = { "matrix", "fitXY", "fitStart", "fitCenter", "fitEnd", "center", "centerCrop", "centerInside" };
            return i >= 0 && i < names.Length ? names[i] : "fitCenter";
        }

        /// <summary>The host does not report sizes: the last one drawn, the set one, or the screen's.</summary>
        double SizeOf(ViewPeer p, bool width)
        {
            double drawn = width ? p.Width : p.Height;
            if (drawn > 0) return drawn;
            for (View v = p.V; v != null; v = v.Parent)
            {
                double set = width ? v.Width : v.Height;
                if (set >= 0) return set;
                if (set == -2) return 0;
            }
            return width ? App.Host.Width : App.Host.Height;
        }

        object OfEditable(Obj o, EditableText e, MethodRef f, Args a)
        {
            switch (f.Name)
            {
                case "toString": return e.Text;
                case "clear": SetText(e.P, ""); return null;
                case "clearSpans": case "setSpan": case "removeSpan": return null;
                case "append": SetText(e.P, e.Text + Arg(f, a, 0)); return o;
                case "replace": SetText(e.P, e.Text.Substring(0, a.I(0)) + Str(a.O[2]) + e.Text.Substring(a.I(1))); return o;
                case "insert": SetText(e.P, e.Text.Insert(a.I(0), Str(a.O[1]))); return o;
                case "delete": SetText(e.P, e.Text.Remove(a.I(0), a.I(1) - a.I(0))); return o;
            }
            return Text(e.Text, f, a);
        }

        object OfLayout(LayoutHolder h, MethodRef f, Args a)
        {
            View v = h.V;
            switch (f.Name)
            {
                case "setMargins": for (int i = 0; i < 4; i++) v.Margin[i] = a.I(i); break;
                case "addRule":
                {
                    int verb = a.I(0);
                    if (v.Rules == null) v.Rules = new Dictionary<string, int>();
                    if (verb >= 0 && verb < RuleNames.Length) v.Rules[RuleNames[verb]] = a.Count > 1 ? a.I(1) : -1;
                    break;
                }
                case "setMarginStart": v.Margin[0] = a.I(0); break;
                case "setMarginEnd": v.Margin[2] = a.I(0); break;
                default: return NotHere;
            }
            v.Touch("layout");
            return null;
        }

        object CreateLayout(Obj o, MethodRef f, Args a)
        {
            var v = new View();
            if (f.Shorty.Length >= 3 && f.Shorty[1] == 'I') { v.Width = a.I(0); v.Height = a.I(1); if (a.Count > 2) { if (f.Shorty[3] == 'F') v.Weight = a.F(2); else v.LayoutGravity = a.I(2); } }
            else if (a.Count == 1) { var from = a.Peer<LayoutHolder>(0); if (from != null) Apply(from.V, v); }
            o.Peer = new LayoutHolder { V = v };
            return null;
        }
    }
}

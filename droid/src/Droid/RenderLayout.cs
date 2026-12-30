// Android's layout rules as one XAML panel: LinearLayout, FrameLayout, RelativeLayout, TableLayout and GridLayout.
using System;
using System.Collections.Generic;
using Windows.Foundation;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Droid
{
    sealed class BoxPanel : Panel
    {
        /// <summary>The group drawn here; null for a holder of one root (screen, dialog, list row).</summary>
        public View V;
        public readonly List<Node> Items = new List<Node>();     // in the same order as Children
        public bool FillWidth;                                   // a list row takes the list's width whatever it asks
        double[] columns;                                        // set by a table on its rows

        double[] natW = new double[0], natH = new double[0];     // what each child wants, margins apart

        string Kind { get { return V == null ? "FrameLayout" : V.Kind; } }

        public void Clear()
        {
            foreach (var n in Items) n.Dispose();
            Items.Clear();
            Children.Clear();
        }

        static bool Inf(double v) { return double.IsInfinity(v) || double.IsNaN(v); }
        static bool Gone(View v) { return v.Visibility == 8; }
        static double Ml(View v) { return v.Margin[0]; }
        static double Mt(View v) { return v.Margin[1]; }
        static double Mw(View v) { return v.Margin[0] + v.Margin[2]; }
        static double Mh(View v) { return v.Margin[1] + v.Margin[3]; }
        double LpW(View v) { return FillWidth ? -1 : v.Width; }

        // Measures child i inside what is left (margins included); an exact width or height wins over the request.
        void Child(int i, double availW, double availH, double? forceW, double? forceH)
        {
            var v = Items[i].V;
            double w = forceW ?? LpW(v), h = forceH ?? v.Height;
            var cw = w >= 0 ? w : Inf(availW) ? double.PositiveInfinity : Math.Max(0, availW - Mw(v));
            var ch = h >= 0 ? h : Inf(availH) ? double.PositiveInfinity : Math.Max(0, availH - Mh(v));
            bool list = v.Kind == "ListView" || v.Kind == "GridView";
            // an unbounded list would build every row
            if (list && Inf(ch)) ch = Math.Max(200, Window.Current.Bounds.Height - 100);
            var e = Items[i].Root;
            e.Measure(new Size(cw, ch));
            var d = e.DesiredSize;
            // a view that draws takes the room it is given when it only says wrap_content
            bool fill = v.Draw != null && v.Kids.Count == 0;
            natW[i] = w >= 0 ? w : (w == -1 || (fill && v.MinWidth <= 0)) && !Inf(cw) ? cw : Math.Max(d.Width, v.MinWidth);
            natH[i] = h >= 0 ? h : (h == -1 || (fill && v.MinHeight <= 0)) && !Inf(ch) ? ch : Math.Max(d.Height, v.MinHeight);
        }

        protected override Size MeasureOverride(Size avail)
        {
            int n = Items.Count;
            if (natW.Length != n) { natW = new double[n]; natH = new double[n]; }
            var rects = new Rect[n];
            switch (Kind)
            {
                case "LinearLayout":
                case "RadioGroup":
                    return MeasureLine(avail, V.Vertical);
                case "TableRow":
                    return MeasureLine(avail, false);
                case "TableLayout":
                    Columns(avail);
                    return MeasureLine(avail, true);
                case "GridLayout":
                    for (int i = 0; i < n; i++) Child(i, double.PositiveInfinity, double.PositiveInfinity, null, null);
                    return Grid(avail.Width, double.NaN, rects);
                case "RelativeLayout":
                    for (int i = 0; i < n; i++) Child(i, avail.Width, avail.Height, null, null);
                    return Relative(avail.Width, avail.Height, rects, true);
                default:
                    double mw = 0, mh = 0;
                    for (int i = 0; i < n; i++)
                    {
                        Child(i, avail.Width, avail.Height, null, null);
                        var v = Items[i].V;
                        if (Gone(v)) continue;
                        mw = Math.Max(mw, natW[i] + Mw(v));
                        mh = Math.Max(mh, natH[i] + Mh(v));
                    }
                    return new Size(mw, mh);
            }
        }

        protected override Size ArrangeOverride(Size size)
        {
            int n = Items.Count;
            if (natW.Length != n) return size;      // a measure is on its way
            var rects = new Rect[n];
            switch (Kind)
            {
                case "LinearLayout":
                case "RadioGroup": Line(size, V.Vertical, rects); break;
                case "TableRow": Line(size, false, rects); break;
                case "TableLayout": Line(size, true, rects); break;
                case "GridLayout": Grid(size.Width, size.Height, rects); break;
                case "RelativeLayout": Relative(size.Width, size.Height, rects, false); break;
                default: Frame(size, rects); break;
            }
            for (int i = 0; i < n; i++) Items[i].Root.Arrange(rects[i]);
            return size;
        }

        static Rect Make(double x, double y, double w, double h) { return new Rect(x, y, Math.Max(0, w), Math.Max(0, h)); }

        // ---- gravity: horizontal 1 center, 3 left, 5 right, 7 fill; vertical 16 center, 48 top, 80 bottom

        static double Across(int gravity, bool horizontal, double room, double size)
        {
            if (horizontal)
            {
                int g = gravity & 7;
                return g == 1 ? (room - size) / 2 : g == 5 ? room - size : 0;
            }
            int k = gravity & 112;
            return k == 16 ? (room - size) / 2 : k == 80 ? room - size : 0;
        }

        void Frame(Size size, Rect[] rects)
        {
            for (int i = 0; i < Items.Count; i++)
            {
                var v = Items[i].V;
                double w = LpW(v) == -1 ? size.Width - Mw(v) : natW[i];
                double h = v.Height == -1 ? size.Height - Mh(v) : natH[i];
                if (v.Draw != null && v.Kids.Count == 0)
                {
                    if (v.Width == -2 && v.MinWidth <= 0) w = size.Width - Mw(v);
                    if (v.Height == -2 && v.MinHeight <= 0) h = size.Height - Mh(v);
                }
                rects[i] = Make(Ml(v) + Across(v.LayoutGravity, true, size.Width - Mw(v), w),
                                Mt(v) + Across(v.LayoutGravity, false, size.Height - Mh(v), h), w, h);
            }
        }

        // ---- LinearLayout

        Size MeasureLine(Size avail, bool vertical)
        {
            double main = vertical ? avail.Height : avail.Width, used = 0, sum = 0, cross = 0;
            bool table = Kind == "TableLayout", cells = columns != null && !vertical;
            for (int i = 0; i < Items.Count; i++)
            {
                var v = Items[i].V;
                if (cells && i < columns.Length)
                {
                    var cw = Math.Max(0, columns[i] - Mw(v));
                    Child(i, columns[i], avail.Height, cw, null);
                }
                else if (v.Weight > 0 && !Inf(main) && !Gone(v)) { sum += v.Weight; continue; }
                else
                {
                    var left = Inf(main) ? main : Math.Max(0, main - used);
                    Child(i, vertical ? avail.Width : left, vertical ? left : avail.Height,
                          table ? (double?)-1 : null, null);
                }
                if (!Gone(v)) used += vertical ? natH[i] + Mh(v) : natW[i] + Mw(v);
            }
            if (sum > 0)
            {
                // the weighted ones: their base first, then each its share of what remains
                var basis = new double[Items.Count];
                for (int i = 0; i < Items.Count; i++)
                {
                    var v = Items[i].V;
                    if (v.Weight <= 0 || Gone(v) || (cells && i < columns.Length)) continue;
                    double lp = vertical ? v.Height : v.Width;
                    if (lp >= 0) basis[i] = lp;
                    else if (lp == -2)
                    {
                        Child(i, avail.Width, avail.Height, null, null);
                        basis[i] = vertical ? natH[i] : natW[i];
                    }
                    used += basis[i] + (vertical ? Mh(v) : Mw(v));
                }
                double extra = main - used;
                for (int i = 0; i < Items.Count; i++)
                {
                    var v = Items[i].V;
                    if (v.Weight <= 0 || Gone(v) || (cells && i < columns.Length)) continue;
                    var share = Math.Max(0, basis[i] + extra * v.Weight / sum);
                    Child(i, vertical ? avail.Width : share + Mw(v), vertical ? share + Mh(v) : avail.Height,
                          vertical ? (table ? (double?)-1 : null) : share, vertical ? (double?)share : null);
                    // remember the base: Line shares out again with the final size
                    if (vertical) natH[i] = basis[i]; else natW[i] = basis[i];
                }
            }
            double total = 0;
            for (int i = 0; i < Items.Count; i++)
            {
                var v = Items[i].V;
                if (Gone(v)) continue;
                var along = vertical ? natH[i] + Mh(v) : natW[i] + Mw(v);
                if (v.Weight > 0 && !Inf(main)) along = Math.Max(along, vertical ? Items[i].Root.DesiredSize.Height + Mh(v) : Items[i].Root.DesiredSize.Width + Mw(v));
                total += along;
                cross = Math.Max(cross, vertical ? Math.Max(natW[i] + Mw(v), 0) : natH[i] + Mh(v));
            }
            // shared space is taken when there is some
            if (sum > 0) total = Math.Max(total, main);
            return vertical ? new Size(cross, total) : new Size(total, cross);
        }

        void Line(Size size, bool vertical, Rect[] rects)
        {
            double main = vertical ? size.Height : size.Width, cross = vertical ? size.Width : size.Height;
            double used = 0, sum = 0;
            bool cells = columns != null && !vertical;
            var along = new double[Items.Count];
            for (int i = 0; i < Items.Count; i++)
            {
                var v = Items[i].V;
                if (Gone(v)) continue;
                along[i] = vertical ? natH[i] : natW[i];
                if (cells && i < columns.Length) along[i] = Math.Max(0, columns[i] - Mw(v));
                else if (v.Weight > 0) sum += v.Weight;
                used += along[i] + (vertical ? Mh(v) : Mw(v));
            }
            if (sum > 0)
            {
                double extra = main - used;
                for (int i = 0; i < Items.Count; i++)
                {
                    var v = Items[i].V;
                    if (Gone(v) || v.Weight <= 0 || (cells && i < columns.Length)) continue;
                    var share = Math.Max(0, along[i] + extra * v.Weight / sum);
                    used += share - along[i];
                    along[i] = share;
                }
            }
            int gravity = V.Gravity;
            double at = Math.Max(0, Across(gravity, !vertical, main, used));
            for (int i = 0; i < Items.Count; i++)
            {
                var v = Items[i].V;
                if (Gone(v)) { rects[i] = new Rect(); continue; }
                int g = v.LayoutGravity != 0 ? v.LayoutGravity : gravity;
                double room = cross - (vertical ? Mw(v) : Mh(v));
                double lp = vertical ? LpW(v) : v.Height;
                if (vertical && Kind == "TableLayout") lp = -1;
                double side = lp == -1 ? room : vertical ? natW[i] : natH[i];
                double off = Across(g, vertical, room, side);
                rects[i] = vertical ? Make(Ml(v) + off, at + Mt(v), side, along[i]) : Make(at + Ml(v), Mt(v) + off, along[i], side);
                at += along[i] + (vertical ? Mh(v) : Mw(v));
            }
        }

        // ---- tables and grids: columns as wide as their widest cell

        static void Spread(double[] widths, double[] weights, double room)
        {
            if (Inf(room)) return;
            double total = 0, sum = 0;
            for (int i = 0; i < widths.Length; i++) { total += widths[i]; sum += weights[i]; }
            if (total < room && sum > 0)
                for (int i = 0; i < widths.Length; i++) widths[i] += (room - total) * weights[i] / sum;
            else if (total > room && total > 0)
                for (int i = 0; i < widths.Length; i++) widths[i] *= room / total;
        }

        void Columns(Size avail)
        {
            var rows = new List<BoxPanel>();
            int count = 0;
            foreach (var item in Items)
                if (item.V.Kind == "TableRow" && item.Panel != null) { rows.Add(item.Panel); count = Math.Max(count, item.Panel.Items.Count); }
            var widths = new double[count];
            var weights = new double[count];
            foreach (var row in rows)
            {
                if (row.natW.Length != row.Items.Count) { row.natW = new double[row.Items.Count]; row.natH = new double[row.Items.Count]; }
                for (int i = 0; i < row.Items.Count; i++)
                {
                    var v = row.Items[i].V;
                    if (Gone(v)) continue;
                    row.Child(i, double.PositiveInfinity, double.PositiveInfinity, v.Width == -1 ? -2 : v.Width, null);
                    widths[i] = Math.Max(widths[i], (v.Weight > 0 && v.Width == 0 ? row.Items[i].Root.DesiredSize.Width : row.natW[i]) + Mw(v));
                    weights[i] = Math.Max(weights[i], v.Weight);
                }
            }
            Spread(widths, weights, avail.Width);
            foreach (var row in rows) { row.columns = widths; row.InvalidateMeasure(); }
        }

        Size Grid(double width, double height, Rect[] rects)
        {
            int n = Items.Count, shown = 0;
            foreach (var item in Items) if (!Gone(item.V)) shown++;
            if (shown == 0) return new Size();
            int cols = V.Columns > 1 ? V.Columns : V.Vertical ? 1 : shown;
            int rows = (shown + cols - 1) / cols;
            double[] cw = new double[cols], rh = new double[rows], wx = new double[cols], wy = new double[rows];
            for (int i = 0, k = 0; i < n; i++)
            {
                var v = Items[i].V;
                if (Gone(v)) continue;
                int c = k % cols, r = k / cols; k++;
                cw[c] = Math.Max(cw[c], natW[i] + Mw(v));
                rh[r] = Math.Max(rh[r], natH[i] + Mh(v));
                wx[c] = Math.Max(wx[c], v.Weight);
                wy[r] = Math.Max(wy[r], v.Weight);
            }
            Spread(cw, wx, width);
            if (!double.IsNaN(height)) Spread(rh, wy, height);
            double x = 0, y = 0;
            for (int i = 0, k = 0; i < n; i++)
            {
                var v = Items[i].V;
                if (Gone(v)) continue;
                int c = k % cols, r = k / cols; k++;
                if (c == 0) x = 0;
                double w = v.Weight > 0 || v.Width == -1 ? cw[c] - Mw(v) : Math.Min(natW[i], cw[c] - Mw(v));
                double h = v.Weight > 0 || v.Height == -1 ? rh[r] - Mh(v) : natH[i];
                rects[i] = Make(x + Ml(v), y + Mt(v), w, h);
                x += cw[c];
                if (c == cols - 1 || k == shown) y += rh[r];
            }
            double tw = 0;
            foreach (var w in cw) tw += w;
            return new Size(tw, y);
        }

        // ---- RelativeLayout: each side comes from a rule, the missing ones from the size

        static int Rule(View v, string name)
        {
            int id;
            return v.Rules != null && v.Rules.TryGetValue("layout_" + name, out id) ? id : 0;
        }

        static bool Has(View v, string name) { return v.Rules != null && v.Rules.ContainsKey("layout_" + name); }

        int Target(View v, string name)
        {
            var id = Rule(v, name);
            if (id == 0 || id == -1) return -1;
            for (int i = 0; i < Items.Count; i++) if (Items[i].V.Id == id && Items[i].V != v) return i;
            return -1;
        }

        int Anchor(View v, string a, string b)
        {
            var t = Target(v, a);
            return t >= 0 ? t : Target(v, b);
        }

        static readonly string[] RuleNames =
            { "toLeftOf", "toStartOf", "toRightOf", "toEndOf", "above", "below", "alignLeft", "alignStart",
              "alignRight", "alignEnd", "alignTop", "alignBottom", "alignBaseline" };

        Size Relative(double width, double height, Rect[] rects, bool measuring)
        {
            int n = Items.Count;
            var state = new int[n];
            var order = new List<int>(n);
            Action<int> visit = null;
            visit = i =>
            {
                if (state[i] != 0) return;      // done, or a circle
                state[i] = 1;
                foreach (var name in RuleNames) { var t = Target(Items[i].V, name); if (t >= 0) visit(t); }
                state[i] = 2;
                order.Add(i);
            };
            for (int i = 0; i < n; i++) visit(i);

            double needW = 0, needH = 0;
            foreach (var i in order)
            {
                var v = Items[i].V;
                double? l = null, r = null, t = null, b = null;
                int k;
                if ((k = Anchor(v, "toRightOf", "toEndOf")) >= 0) l = rects[k].Right + Items[k].V.Margin[2] + Ml(v);
                if ((k = Anchor(v, "toLeftOf", "toStartOf")) >= 0) r = rects[k].Left - Items[k].V.Margin[0] - v.Margin[2];
                if ((k = Anchor(v, "alignLeft", "alignStart")) >= 0) l = rects[k].Left + Ml(v);
                if ((k = Anchor(v, "alignRight", "alignEnd")) >= 0) r = rects[k].Right - v.Margin[2];
                if ((k = Target(v, "below")) >= 0) t = rects[k].Bottom + Items[k].V.Margin[3] + Mt(v);
                if ((k = Target(v, "above")) >= 0) b = rects[k].Top - Items[k].V.Margin[1] - v.Margin[3];
                if ((k = Target(v, "alignTop")) >= 0 || (k = Target(v, "alignBaseline")) >= 0) t = rects[k].Top + Mt(v);
                if ((k = Target(v, "alignBottom")) >= 0) b = rects[k].Bottom - v.Margin[3];
                bool fromLeft = l != null || !(Has(v, "alignParentRight") || Has(v, "alignParentEnd") || r != null);
                bool fromTop = t != null || !(Has(v, "alignParentBottom") || b != null);
                if (l == null && (Has(v, "alignParentLeft") || Has(v, "alignParentStart"))) l = Ml(v);
                if (r == null && (Has(v, "alignParentRight") || Has(v, "alignParentEnd")) && !Inf(width)) r = width - v.Margin[2];
                if (t == null && Has(v, "alignParentTop")) t = Mt(v);
                if (b == null && Has(v, "alignParentBottom") && !Inf(height)) b = height - v.Margin[3];

                double w = l != null && r != null ? r.Value - l.Value : LpW(v) == -1 && !Inf(width) ? width - Mw(v) : natW[i];
                double h = t != null && b != null ? b.Value - t.Value : v.Height == -1 && !Inf(height) ? height - Mh(v) : natH[i];
                bool cx = Has(v, "centerInParent") || Has(v, "centerHorizontal"), cy = Has(v, "centerInParent") || Has(v, "centerVertical");
                double x = l ?? (r != null ? r.Value - w : cx && !Inf(width) ? (width - w) / 2 : Ml(v));
                double y = t ?? (b != null ? b.Value - h : cy && !Inf(height) ? (height - h) / 2 : Mt(v));
                rects[i] = Make(x, y, w, h);
                if (Gone(v)) continue;
                needW = Math.Max(needW, fromLeft && !cx ? x + w + v.Margin[2] : w + Mw(v));
                needH = Math.Max(needH, fromTop && !cy ? y + h + v.Margin[3] : h + Mh(v));
            }
            return new Size(Math.Max(0, needW), Math.Max(0, needH));
        }
    }
}

// Android apps for Windows 10 Mobile. © Eliel 2026
// Canvas as a list of DrawOps, with Paint, Path, Matrix, Rect, Bitmap and touches.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Droid
{
    public sealed class Box4 { public double L, T, R, B; }          // Rect, RectF; Point and PointF use L, T

    public sealed class PaintData
    {
        public uint Color = 0xff000000; public int Style, Align;    // Style 0 fill, 1 stroke, 2 both
        public double Stroke, TextSize = 12; public FontFace Face;
        public PaintData Copy() { return (PaintData)MemberwiseClone(); }
    }

    /// <summary>x' = A x + C y + E, y' = B x + D y + F.</summary>
    public sealed class Affine
    {
        public double A = 1, B, C, D = 1, E, F;
        public Affine Copy() { return (Affine)MemberwiseClone(); }
        public void Set(Affine m) { A = m.A; B = m.B; C = m.C; D = m.D; E = m.E; F = m.F; }
        /// <summary>this = this after m: m is applied to the points first.</summary>
        public void Pre(Affine m)
        {
            double a = A * m.A + C * m.B, b = B * m.A + D * m.B, c = A * m.C + C * m.D, d = B * m.C + D * m.D, e = A * m.E + C * m.F + E, f = B * m.E + D * m.F + F;
            A = a; B = b; C = c; D = d; E = e; F = f;
        }
        public void Post(Affine m) { var t = m.Copy(); t.Pre(this); Set(t); }
        public static Affine Translate(double x, double y) { return new Affine { E = x, F = y }; }
        public static Affine Scale(double x, double y, double px = 0, double py = 0) { return new Affine { A = x, D = y, E = px - x * px, F = py - y * py }; }
        public static Affine Rotate(double degrees, double px = 0, double py = 0)
        {
            double r = degrees * Math.PI / 180, cos = Math.Cos(r), sin = Math.Sin(r);
            return new Affine { A = cos, B = sin, C = -sin, D = cos, E = px - cos * px + sin * py, F = py - sin * px - cos * py };
        }
        public double X(double x, double y) { return A * x + C * y + E; }
        public double Y(double x, double y) { return B * x + D * y + F; }
        public double Angle { get { return Math.Atan2(B, A) * 180 / Math.PI; } }
        public double ScaleX { get { return Math.Sqrt(A * A + B * B); } }
        public double ScaleY { get { return Math.Sqrt(C * C + D * D); } }
        public bool Upright { get { return Math.Abs(B) < 1e-6 && Math.Abs(C) < 1e-6; } }
    }

    public sealed class Outline
    {
        public List<double> Points = new List<double>();    // pairs; NaN, NaN starts a new figure
        public double X, Y, StartX, StartY;
        public Outline Copy() { return new Outline { Points = new List<double>(Points), X = X, Y = Y, StartX = StartX, StartY = StartY }; }
        public void Move(double x, double y)
        {
            if (Points.Count > 0) { Points.Add(double.NaN); Points.Add(double.NaN); }
            Points.Add(x); Points.Add(y); X = StartX = x; Y = StartY = y;
        }
        public void Line(double x, double y)
        {
            if (Points.Count == 0) Move(X, Y);
            Points.Add(x); Points.Add(y); X = x; Y = y;
        }
        public void Cubic(double x1, double y1, double x2, double y2, double x3, double y3)
        {
            double x0 = X, y0 = Y;
            for (int i = 1; i <= 12; i++)
            {
                double t = i / 12.0, u = 1 - t;
                Line(u * u * u * x0 + 3 * u * u * t * x1 + 3 * u * t * t * x2 + t * t * t * x3, u * u * u * y0 + 3 * u * u * t * y1 + 3 * u * t * t * y2 + t * t * t * y3);
            }
        }
        public void Arc(double cx, double cy, double rx, double ry, double start, double sweep, bool join)
        {
            int n = Math.Max(2, (int)(Math.Abs(sweep) / 8) + 1);
            for (int i = 0; i <= n; i++)
            {
                double a = (start + sweep * i / n) * Math.PI / 180, x = cx + rx * Math.Cos(a), y = cy + ry * Math.Sin(a);
                if (i == 0 && !join) Move(x, y); else Line(x, y);
            }
        }
        public void Rectangle(double l, double t, double r, double b) { Move(l, t); Line(r, t); Line(r, b); Line(l, b); Line(l, t); }
    }

    /// <summary>A Bitmap: the encoded file, and the part of it that counts.</summary>
    public sealed class Picture { public byte[] Data; public int W, H, Density = 160; public double[] Source; }

    /// <summary>A Canvas during onDraw.</summary>
    public sealed class Drawing
    {
        public List<DrawOp> Ops = new List<DrawOp>();
        public double Width, Height;
        public Affine M = new Affine();
        public List<Affine> Saved = new List<Affine>();
    }

    public sealed class TouchEvent { public int Action; public double X, Y; public long Down, Time; }

    public sealed partial class Java
    {
        List<DrawOp> Draw(ViewPeer p, double w, double h)
        {
            var surface = new Drawing { Width = w, Height = h };
            App.Event(() => vm.Enter(() =>
            {
                if (!p.Drawn || p.Width != w || p.Height != h)
                {
                    int oldW = (int)p.Width, oldH = (int)p.Height;
                    p.Width = w; p.Height = h; p.Drawn = true;
                    vm.Call(p.Self, "onSizeChanged(I,I,I,I)V", (int)w, (int)h, oldW, oldH);
                }
                vm.Call(p.Self, "onDraw(android/graphics/Canvas)V", New("android/graphics/Canvas", surface));
            }));
            return surface.Ops;
        }

        void TakeTouches(ViewPeer p)
        {
            if (p.TakesTouch) return;
            p.TakesTouch = true;
            long down = 0;
            p.V.Pointer = (action, x, y) =>
            {
                bool used = false;
                App.Event(() => vm.Enter(() =>
                {
                    if (action == 0) down = Uptime();
                    var e = New("android/view/MotionEvent", new TouchEvent { Action = action, X = x, Y = y, Down = down, Time = Uptime() });
                    if (p.OnTouch != null && vm.Call(p.OnTouch, "onTouch(android/view/View,android/view/MotionEvent)Z", p.Self, e) && vm.RP != 0) used = true;
                    else if (vm.Call(p.Self, "onTouchEvent(android/view/MotionEvent)Z", e)) used = vm.RP != 0;
                }));
                return used;
            };
        }

        object OfTouch(TouchEvent t, MethodRef f, Args a)
        {
            switch (f.Name)
            {
                case "getAction": case "getActionMasked": return t.Action;
                case "getActionIndex": return 0;
                case "getPointerCount": return 1;
                case "getPointerId": return 0;
                case "findPointerIndex": return 0;
                case "getX": case "getRawX": return (float)t.X;
                case "getY": case "getRawY": return (float)t.Y;
                case "getDownTime": return t.Down;
                case "getEventTime": return t.Time;
                case "getPressure": return 1f;
                case "recycle": return null;
            }
            return NotHere;
        }

        // ---- shapes ----

        object CreateRect(Obj o, MethodRef f, Args a)
        {
            var r = new Box4(); o.Peer = r;
            if (a.Count == 1) { var from = a.Peer<Box4>(0); if (from != null) { r.L = from.L; r.T = from.T; r.R = from.R; r.B = from.B; } }
            else if (a.Count >= 2) { r.L = Dp(f, a, 0); r.T = Dp(f, a, 1); if (a.Count == 4) { r.R = Dp(f, a, 2); r.B = Dp(f, a, 3); } }
            return null;
        }

        object OfRect(Box4 r, MethodRef f, Args a)
        {
            bool whole = f.Class == "android/graphics/Rect" || f.Class == "android/graphics/Point";
            Func<double, object> n = v => f.Shorty[0] == 'I' || whole && f.Shorty[0] != 'F' ? (object)(int)v : (float)v;
            switch (f.Name)
            {
                case "width": return n(r.R - r.L);
                case "height": return n(r.B - r.T);
                case "centerX": return n((r.L + r.R) / 2);
                case "centerY": return n((r.T + r.B) / 2);
                case "exactCenterX": return (float)((r.L + r.R) / 2);
                case "exactCenterY": return (float)((r.T + r.B) / 2);
                case "set":
                    if (a.Count == 1) { var s = a.Peer<Box4>(0); r.L = s.L; r.T = s.T; r.R = s.R; r.B = s.B; }
                    else { r.L = Dp(f, a, 0); r.T = Dp(f, a, 1); if (a.Count == 4) { r.R = Dp(f, a, 2); r.B = Dp(f, a, 3); } }
                    return null;
                case "offset": { double x = Dp(f, a, 0), y = Dp(f, a, 1); r.L += x; r.R += x; r.T += y; r.B += y; return null; }
                case "offsetTo": { double x = Dp(f, a, 0), y = Dp(f, a, 1); r.R += x - r.L; r.L = x; r.B += y - r.T; r.T = y; return null; }
                case "inset": { double x = Dp(f, a, 0), y = Dp(f, a, 1); r.L += x; r.R -= x; r.T += y; r.B -= y; return null; }
                case "isEmpty": return r.L >= r.R || r.T >= r.B;
                case "contains":
                    if (a.Count == 2) { double x = Dp(f, a, 0), y = Dp(f, a, 1); return x >= r.L && x < r.R && y >= r.T && y < r.B; }
                    { var s = a.Count == 1 ? a.Peer<Box4>(0) : null; double l = s != null ? s.L : Dp(f, a, 0), t = s != null ? s.T : Dp(f, a, 1), rr = s != null ? s.R : Dp(f, a, 2), b = s != null ? s.B : Dp(f, a, 3); return r.L <= l && r.T <= t && r.R >= rr && r.B >= b; }
                case "intersects": case "intersect":
                {
                    var s = a.Count == 1 ? a.Peer<Box4>(0) : null;
                    double l = s != null ? s.L : Dp(f, a, 0), t = s != null ? s.T : Dp(f, a, 1), rr = s != null ? s.R : Dp(f, a, 2), b = s != null ? s.B : Dp(f, a, 3);
                    bool hit = l < r.R && r.L < rr && t < r.B && r.T < b;
                    if (hit && f.Name == "intersect") { r.L = Math.Max(r.L, l); r.T = Math.Max(r.T, t); r.R = Math.Min(r.R, rr); r.B = Math.Min(r.B, b); }
                    return hit;
                }
                case "union":
                {
                    var s = a.Count == 1 ? a.Peer<Box4>(0) : null;
                    double l = s != null ? s.L : Dp(f, a, 0), t = s != null ? s.T : Dp(f, a, 1), rr = s != null ? s.R : a.Count > 2 ? Dp(f, a, 2) : l, b = s != null ? s.B : a.Count > 3 ? Dp(f, a, 3) : t;
                    r.L = Math.Min(r.L, l); r.T = Math.Min(r.T, t); r.R = Math.Max(r.R, rr); r.B = Math.Max(r.B, b);
                    return null;
                }
            }
            return NotHere;
        }

        object OfPath(Outline p, MethodRef f, Args a)
        {
            switch (f.Name)
            {
                case "moveTo": p.Move(a.F(0), a.F(1)); return null;
                case "lineTo": p.Line(a.F(0), a.F(1)); return null;
                case "rMoveTo": p.Move(p.X + a.F(0), p.Y + a.F(1)); return null;
                case "rLineTo": p.Line(p.X + a.F(0), p.Y + a.F(1)); return null;
                case "quadTo": case "rQuadTo":
                {
                    double ox = f.Name[0] == 'r' ? p.X : 0, oy = f.Name[0] == 'r' ? p.Y : 0, cx = ox + a.F(0), cy = oy + a.F(1), x = ox + a.F(2), y = oy + a.F(3);
                    p.Cubic(p.X + 2.0 / 3 * (cx - p.X), p.Y + 2.0 / 3 * (cy - p.Y), x + 2.0 / 3 * (cx - x), y + 2.0 / 3 * (cy - y), x, y);
                    return null;
                }
                case "cubicTo": p.Cubic(a.F(0), a.F(1), a.F(2), a.F(3), a.F(4), a.F(5)); return null;
                case "close": if (p.Points.Count > 0) p.Line(p.StartX, p.StartY); return null;
                case "reset": case "rewind": p.Points.Clear(); p.X = p.Y = 0; return null;
                case "isEmpty": return p.Points.Count == 0;
                case "addRect":
                    if (a.Count == 2) { var r = a.Peer<Box4>(0); p.Rectangle(r.L, r.T, r.R, r.B); }
                    else p.Rectangle(a.F(0), a.F(1), a.F(2), a.F(3));
                    return null;
                case "addRoundRect": { var r = a.Peer<Box4>(0); if (r != null) p.Rectangle(r.L, r.T, r.R, r.B); else p.Rectangle(a.F(0), a.F(1), a.F(2), a.F(3)); return null; }
                case "addCircle": p.Arc(a.F(0), a.F(1), a.F(2), a.F(2), 0, 360, false); return null;
                case "addOval": case "addArc": case "arcTo":
                {
                    var r = a.Peer<Box4>(0);
                    double l = r != null ? r.L : a.F(0), t = r != null ? r.T : a.F(1), rr = r != null ? r.R : a.F(2), b = r != null ? r.B : a.F(3);
                    int i = r != null ? 1 : 4;
                    bool oval = f.Name == "addOval";
                    p.Arc((l + rr) / 2, (t + b) / 2, (rr - l) / 2, (b - t) / 2, oval ? 0 : a.F(i), oval ? 360 : a.F(i + 1), f.Name == "arcTo" && p.Points.Count > 0 && !(a.Count > i + 2 && a.Z(i + 2)));
                    return null;
                }
                case "setFillType": return null;
            }
            return NotHere;
        }

        object OfMatrix(Affine m, MethodRef f, Args a)
        {
            string name = f.Name;
            if (name == "reset") { m.Set(new Affine()); return null; }
            if (name == "set") { var s = a.Peer<Affine>(0); m.Set(s ?? new Affine()); return null; }
            string how = name.StartsWith("pre") ? "pre" : name.StartsWith("post") ? "post" : name.StartsWith("set") ? "set" : null;
            if (how != null)
            {
                Affine n = null;
                string what = name.Substring(how.Length);
                if (what == "Translate") n = Affine.Translate(a.F(0), a.F(1));
                else if (what == "Scale") n = a.Count == 4 ? Affine.Scale(a.F(0), a.F(1), a.F(2), a.F(3)) : Affine.Scale(a.F(0), a.F(1));
                else if (what == "Rotate") n = a.Count == 3 ? Affine.Rotate(a.F(0), a.F(1), a.F(2)) : Affine.Rotate(a.F(0));
                else if (what == "Concat") n = a.Peer<Affine>(0);
                if (n == null) return NotHere;
                if (how == "set") m.Set(n); else if (how == "pre") m.Pre(n); else m.Post(n);
                return f.Shorty[0] == 'Z' ? (object)true : null;
            }
            return NotHere;
        }

        // ---- paint ----

        object CreatePaint(Obj o, MethodRef f, Args a)
        {
            var from = a.Count == 1 && f.Shorty[1] == 'L' ? a.Peer<PaintData>(0) : null;
            o.Peer = from != null ? from.Copy() : new PaintData();
            return null;
        }

        static double TextWidth(PaintData p, string s)
        {
            // no font metrics on this side: average widths of a sans-serif
            double w = 0;
            foreach (char c in s) w += "iIl.,:;'|!".IndexOf(c) >= 0 ? 0.28 : "mwMW@%".IndexOf(c) >= 0 ? 0.85 : c == ' ' ? 0.28 : char.IsUpper(c) ? 0.66 : 0.54;
            return w * p.TextSize * (p.Face != null && p.Face.Bold ? 1.05 : 1);
        }

        object OfPaint(PaintData p, MethodRef f, Args a)
        {
            switch (f.Name)
            {
                case "setColor": p.Color = unchecked((uint)a.I(0)); return null;
                case "getColor": return unchecked((int)p.Color);
                case "setAlpha": p.Color = p.Color & 0x00ffffff | (uint)(a.I(0) & 255) << 24; return null;
                case "getAlpha": return (int)(p.Color >> 24);
                case "setARGB": p.Color = Argb(a.I(0), a.I(1), a.I(2), a.I(3)); return null;
                case "setStyle": p.Style = ((KeyValuePair<string, int>)a.Ob(0).Peer).Value; return null;
                case "setStrokeWidth": p.Stroke = a.F(0); return null;
                case "getStrokeWidth": return (float)p.Stroke;
                case "setTextSize": p.TextSize = a.F(0); return null;
                case "getTextSize": return (float)p.TextSize;
                case "setTextAlign": p.Align = ((KeyValuePair<string, int>)a.Ob(0).Peer).Value; return null;
                case "setTypeface": p.Face = a.Peer<FontFace>(0); return a.O[0];
                case "setFakeBoldText": p.Face = new FontFace { Bold = a.Z(0) }; return null;
                case "measureText":
                {
                    string s = f.Shorty[1] == 'L' && a.O[0] is Arr ? new string(((Arr)a.O[0]).P.Select(c => (char)c).ToArray()) : Str(a.O[0]);
                    if (a.Count == 3) s = a.O[0] is Arr ? s.Substring(a.I(1), a.I(2)) : s.Substring(a.I(1), a.I(2) - a.I(1));
                    return (float)TextWidth(p, s);
                }
                case "getTextBounds":
                {
                    string s = Str(a.O[0]).Substring(a.I(1), a.I(2) - a.I(1));
                    var r = a.Peer<Box4>(3);
                    r.L = 0; r.T = -Math.Round(p.TextSize * 0.75); r.R = Math.Round(TextWidth(p, s)); r.B = s.IndexOfAny("gjpqy".ToCharArray()) >= 0 ? Math.Round(p.TextSize * 0.2) : 0;
                    return null;
                }
                case "ascent": return (float)(-p.TextSize * 0.93);
                case "descent": return (float)(p.TextSize * 0.24);
                case "getFontSpacing": return (float)(p.TextSize * 1.17);
                case "getFontMetrics": case "getFontMetricsInt":
                {
                    var b = new Bag();
                    bool whole = f.Name == "getFontMetricsInt";
                    foreach (var m in new[] { new KeyValuePair<string, double>("top", -1.06), new KeyValuePair<string, double>("ascent", -0.93), new KeyValuePair<string, double>("descent", 0.24), new KeyValuePair<string, double>("bottom", 0.27), new KeyValuePair<string, double>("leading", 0) })
                        b.F[m.Key] = whole ? (object)(int)Math.Round(m.Value * p.TextSize) : (float)(m.Value * p.TextSize);
                    return New(whole ? "android/graphics/Paint$FontMetricsInt" : "android/graphics/Paint$FontMetrics", b);
                }
                case "reset": p.Color = 0xff000000; p.Style = 0; p.Stroke = 0; p.TextSize = 12; p.Align = 0; return null;
                case "set": { var s = a.Peer<PaintData>(0); p.Color = s.Color; p.Style = s.Style; p.Stroke = s.Stroke; p.TextSize = s.TextSize; p.Align = s.Align; p.Face = s.Face; return null; }
                case "setAntiAlias": case "setFilterBitmap": case "setDither": case "setStrokeCap": case "setStrokeJoin": case "setFlags": case "setSubpixelText": case "setLinearText":
                case "setShader": case "setShadowLayer": case "clearShadowLayer": case "setXfermode": case "setColorFilter": case "setPathEffect": case "setMaskFilter": case "setStrikeThruText": case "setUnderlineText":
                    return f.Shorty[0] == 'L' ? a.O[0] : null;
            }
            return NotHere;
        }

        // ---- canvas ----

        static DrawOp Op(string kind, PaintData p, Affine m)
        {
            return new DrawOp { Kind = kind, Color = p.Color, Stroke = p.Style == 0 ? 0 : Math.Max(1, p.Stroke * m.ScaleX) };
        }

        void AddPath(Drawing c, List<double> points, PaintData p, bool line = false)
        {
            var op = Op("path", p, c.M);
            if (line) op.Stroke = Math.Max(1, p.Stroke * c.M.ScaleX);
            op.Points = new double[points.Count];
            for (int i = 0; i + 1 < points.Count; i += 2)
            {
                double x = points[i], y = points[i + 1];
                op.Points[i] = double.IsNaN(x) ? x : c.M.X(x, y);
                op.Points[i + 1] = double.IsNaN(x) ? y : c.M.Y(x, y);
            }
            c.Ops.Add(op);
        }

        /// <summary>A box that keeps its shape: centred on the transformed centre, then turned about it.</summary>
        static void Place(DrawOp op, Affine m, double l, double t, double r, double b)
        {
            double cx = m.X((l + r) / 2, (t + b) / 2), cy = m.Y((l + r) / 2, (t + b) / 2);
            op.W = Math.Abs(r - l) * m.ScaleX; op.H = Math.Abs(b - t) * m.ScaleY;
            op.X = cx - op.W / 2; op.Y = cy - op.H / 2;
            // a mirrored matrix is not a turn
            op.Angle = m.Upright ? 0 : m.Angle;
        }

        void Shape(Drawing c, string kind, double l, double t, double r, double b, double radius, PaintData p)
        {
            var op = Op(kind, p, c.M);
            Place(op, c.M, l, t, r, b);
            op.Radius = radius * c.M.ScaleX;
            c.Ops.Add(op);
        }

        void Line(Drawing c, double x1, double y1, double x2, double y2, PaintData p)
        {
            var op = Op("line", p, c.M);
            op.Stroke = Math.Max(1, p.Stroke * c.M.ScaleX);
            op.X = c.M.X(x1, y1); op.Y = c.M.Y(x1, y1); op.W = c.M.X(x2, y2); op.H = c.M.Y(x2, y2);
            c.Ops.Add(op);
        }

        void Image(Drawing c, Picture bmp, double[] source, double l, double t, double r, double b, PaintData p, Affine m)
        {
            var op = new DrawOp { Kind = "image", Image = bmp.Data, ImageKey = bmp.Data, Color = p == null ? 0xffffffff : p.Color | 0x00ffffff, Source = source };
            Place(op, m, l, t, r, b);
            c.Ops.Add(op);
        }

        void Text(Drawing c, string text, double x, double y, PaintData p)
        {
            var op = Op("text", p, c.M);
            op.Stroke = 0; op.Text = text; op.Align = p.Align; op.Size = p.TextSize * c.M.ScaleY;
            op.X = c.M.X(x, y); op.Y = c.M.Y(x, y); op.Angle = c.M.Upright ? 0 : c.M.Angle;
            c.Ops.Add(op);
        }

        object OfCanvas(Drawing c, MethodRef f, Args a)
        {
            PaintData paint = a.Count > 0 && a.Ob(a.Count - 1) != null ? a.Ob(a.Count - 1).Peer as PaintData : null;
            switch (f.Name)
            {
                case "getWidth": return (int)c.Width;
                case "getHeight": return (int)c.Height;
                case "getDensity": return 160;
                case "isHardwareAccelerated": return false;
                case "drawColor": case "drawRGB": case "drawARGB":
                {
                    uint color = f.Name == "drawColor" ? unchecked((uint)a.I(0)) : f.Name == "drawRGB" ? Argb(255, a.I(0), a.I(1), a.I(2)) : Argb(a.I(0), a.I(1), a.I(2), a.I(3));
                    c.Ops.Add(new DrawOp { Kind = "clear", Color = color, W = c.Width, H = c.Height });
                    return null;
                }
                case "drawPaint": c.Ops.Add(new DrawOp { Kind = "clear", Color = paint.Color, W = c.Width, H = c.Height }); return null;
                case "drawRect": case "drawOval": case "drawRoundRect":
                {
                    var r = a.Peer<Box4>(0);
                    double l = r != null ? r.L : a.F(0), t = r != null ? r.T : a.F(1), rr = r != null ? r.R : a.F(2), b = r != null ? r.B : a.F(3);
                    double radius = f.Name == "drawRoundRect" ? a.F(r != null ? 1 : 4) : 0;
                    if (f.Name == "drawRect" && !c.M.Upright)
                    {
                        var path = new Outline(); path.Rectangle(l, t, rr, b);
                        AddPath(c, path.Points, paint);
                    }
                    else Shape(c, f.Name == "drawRect" ? "rect" : f.Name == "drawOval" ? "oval" : "round", l, t, rr, b, radius, paint);
                    return null;
                }
                case "drawCircle": { double x = a.F(0), y = a.F(1), r = a.F(2); Shape(c, "oval", x - r, y - r, x + r, y + r, 0, paint); return null; }
                case "drawArc":
                {
                    var r = a.Peer<Box4>(0);
                    int i = r != null ? 1 : 4;
                    double l = r != null ? r.L : a.F(0), t = r != null ? r.T : a.F(1), rr = r != null ? r.R : a.F(2), b = r != null ? r.B : a.F(3);
                    var path = new Outline();
                    if (a.Z(i + 2)) path.Move((l + rr) / 2, (t + b) / 2);
                    path.Arc((l + rr) / 2, (t + b) / 2, (rr - l) / 2, (b - t) / 2, a.F(i), a.F(i + 1), a.Z(i + 2));
                    if (a.Z(i + 2)) path.Line((l + rr) / 2, (t + b) / 2);
                    AddPath(c, path.Points, paint);
                    return null;
                }
                case "drawLine": Line(c, a.F(0), a.F(1), a.F(2), a.F(3), paint); return null;
                case "drawLines":
                {
                    var pts = (Arr)a.O[0];
                    int from = a.Count == 4 ? a.I(1) : 0, count = a.Count == 4 ? a.I(2) : pts.Length;
                    for (int i = from; i + 3 < from + count; i += 4) Line(c, Bits.F(pts.P[i]), Bits.F(pts.P[i + 1]), Bits.F(pts.P[i + 2]), Bits.F(pts.P[i + 3]), paint);
                    return null;
                }
                case "drawPoint": { double x = a.F(0), y = a.F(1), h = Math.Max(1, paint.Stroke) / 2; var fill = paint.Copy(); fill.Style = 0; Shape(c, "rect", x - h, y - h, x + h, y + h, 0, fill); return null; }
                case "drawPath": AddPath(c, a.Peer<Outline>(0).Points, paint); return null;
                case "drawText":
                {
                    var chars = a.O[0] as Arr;
                    string s = chars != null ? new string(chars.P.Select(ch => (char)ch).ToArray()) : Str(a.O[0]);
                    if (a.Count == 6) s = chars != null ? s.Substring(a.I(1), a.I(2)) : s.Substring(a.I(1), a.I(2) - a.I(1));
                    int at = a.Count == 6 ? 3 : 1;
                    Text(c, s, a.F(at), a.F(at + 1), paint);
                    return null;
                }
                case "drawBitmap":
                {
                    var bmp = a.Peer<Picture>(0);
                    if (bmp == null) return NotHere;
                    var m = a.Count > 1 && a.Ob(1) != null ? a.Ob(1).Peer as Affine : null;
                    if (m != null) { var all = c.M.Copy(); all.Pre(m); Image(c, bmp, bmp.Source, 0, 0, bmp.W, bmp.H, paint, all); return null; }
                    if (f.Shorty[2] == 'F') { double x = a.F(1), y = a.F(2); Image(c, bmp, bmp.Source, x, y, x + bmp.W, y + bmp.H, paint, c.M); return null; }
                    var src = a.Peer<Box4>(1); var dst = a.Peer<Box4>(2);
                    if (dst == null) return NotHere;
                    double[] part = bmp.Source;
                    int pw, ph;
                    // the source rectangle is in the bitmap's size; the file may be larger
                    if (src != null && ImageSize(bmp.Data, out pw, out ph))
                    {
                        double[] whole = bmp.Source ?? new double[] { 0, 0, pw, ph };
                        double sx = whole[2] / bmp.W, sy = whole[3] / bmp.H;
                        part = new[] { whole[0] + src.L * sx, whole[1] + src.T * sy, (src.R - src.L) * sx, (src.B - src.T) * sy };
                    }
                    Image(c, bmp, part, dst.L, dst.T, dst.R, dst.B, paint, c.M);
                    return null;
                }
                case "save": c.Saved.Add(c.M.Copy()); return c.Saved.Count;
                case "saveLayer": case "saveLayerAlpha": c.Saved.Add(c.M.Copy()); return c.Saved.Count;
                case "restore": if (c.Saved.Count > 0) { c.M = c.Saved[c.Saved.Count - 1]; c.Saved.RemoveAt(c.Saved.Count - 1); } return null;
                case "restoreToCount": { int n = Math.Max(1, a.I(0)); if (c.Saved.Count >= n) { c.M = c.Saved[n - 1]; c.Saved.RemoveRange(n - 1, c.Saved.Count - n + 1); } return null; }
                case "getSaveCount": return c.Saved.Count + 1;
                case "translate": c.M.Pre(Affine.Translate(a.F(0), a.F(1))); return null;
                case "scale": c.M.Pre(a.Count == 4 ? Affine.Scale(a.F(0), a.F(1), a.F(2), a.F(3)) : Affine.Scale(a.F(0), a.F(1))); return null;
                case "rotate": c.M.Pre(a.Count == 3 ? Affine.Rotate(a.F(0), a.F(1), a.F(2)) : Affine.Rotate(a.F(0))); return null;
                case "concat": c.M.Pre(a.Peer<Affine>(0)); return null;
                case "setMatrix": c.M = a.Peer<Affine>(0) == null ? new Affine() : a.Peer<Affine>(0).Copy(); return null;
                case "clipRect": case "clipPath": return f.Shorty[0] == 'Z' ? (object)true : null;
                case "setBitmap": return null;
            }
            return NotHere;
        }

        // ---- bitmaps ----

        /// <summary>Width and height from a PNG, JPEG or GIF header.</summary>
        public static bool ImageSize(byte[] d, out int w, out int h)
        {
            w = h = 0;
            if (d == null || d.Length < 24) return false;
            if (d[0] == 0x89 && d[1] == 'P') { w = d[16] << 24 | d[17] << 16 | d[18] << 8 | d[19]; h = d[20] << 24 | d[21] << 16 | d[22] << 8 | d[23]; return true; }
            if (d[0] == 'G' && d[1] == 'I') { w = d[6] | d[7] << 8; h = d[8] | d[9] << 8; return true; }
            if (d[0] != 0xff || d[1] != 0xd8) return false;
            for (int i = 2; i + 9 < d.Length && d[i] == 0xff;)
            {
                int marker = d[i + 1];
                if (marker >= 0xc0 && marker <= 0xcf && marker != 0xc4 && marker != 0xc8 && marker != 0xcc) { h = d[i + 5] << 8 | d[i + 6]; w = d[i + 7] << 8 | d[i + 8]; return true; }
                i += 2 + (d[i + 2] << 8 | d[i + 3]);
            }
            return false;
        }

        Obj NewBitmap(byte[] data, int density)
        {
            int w, h;
            if (!ImageSize(data, out w, out h)) return null;
            return New("android/graphics/Bitmap", new Picture { Data = data, W = Math.Max(1, w * 160 / density), H = Math.Max(1, h * 160 / density), Density = density });
        }

        object Decode(MethodRef f, Args a)
        {
            switch (f.Name)
            {
                case "decodeResource":
                {
                    var d = App.Drawable(a.I(1));
                    return d == null || d.Image == null ? null : NewBitmap(d.Image, d.Density);
                }
                case "decodeStream": { var s = a.Peer<ByteStream>(0); return s == null ? null : NewBitmap(s.Rest(), 160); }
                case "decodeByteArray": return NewBitmap(((Arr)a.O[0]).P.Skip(a.I(1)).Take(a.I(2)).Select(b => (byte)b).ToArray(), 160);
                case "decodeFile": { var data = App.Host.Load(a.S(0)); return data == null ? null : NewBitmap(data, 160); }
            }
            return NotHere;
        }

        object MakeBitmap(MethodRef f, Args a)
        {
            var from = a.Count > 0 ? a.Peer<Picture>(0) : null;
            if (from == null) return NotHere;           // a blank bitmap to draw into cannot be shown
            if (f.Name == "createScaledBitmap")
                return New("android/graphics/Bitmap", new Picture { Data = from.Data, W = a.I(1), H = a.I(2), Density = from.Density, Source = from.Source });
            if (f.Name == "createBitmap" && a.Count >= 5)
            {
                int pw, ph;
                if (!ImageSize(from.Data, out pw, out ph)) return null;
                double[] whole = from.Source ?? new double[] { 0, 0, pw, ph };
                double sx = whole[2] / from.W, sy = whole[3] / from.H;
                return New("android/graphics/Bitmap", new Picture { Data = from.Data, W = a.I(3), H = a.I(4), Density = from.Density, Source = new[] { whole[0] + a.I(1) * sx, whole[1] + a.I(2) * sy, a.I(3) * sx, a.I(4) * sy } });
            }
            return NotHere;
        }

        object OfBitmap(Picture p, MethodRef f, Args a)
        {
            switch (f.Name)
            {
                case "getWidth": case "getScaledWidth": return p.W;
                case "getHeight": case "getScaledHeight": return p.H;
                case "getRowBytes": return p.W * 4;
                case "getByteCount": return p.W * p.H * 4;
                case "recycle": case "setDensity": case "prepareToDraw": return null;
                case "isRecycled": case "isMutable": return false;
            }
            return NotHere;
        }
    }
}

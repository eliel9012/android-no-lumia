// Views that draw: DrawOps as XAML shapes on a Canvas. Win2D or a WriteableBitmap can take this file's place.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Storage.Streams;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;
using Windows.UI.Xaml.Shapes;

namespace Droid
{
    static class Pictures
    {
        /// <summary>null when there is nothing, or the phone cannot read the format.</summary>
        public static async Task<BitmapImage> Decode(byte[] data)
        {
            if (data == null || data.Length == 0) return null;
            try
            {
                var picture = new BitmapImage();
                using (var stream = new InMemoryRandomAccessStream())
                {
                    await stream.WriteAsync(data.AsBuffer());
                    stream.Seek(0);
                    await picture.SetSourceAsync(stream);
                }
                return picture;
            }
            catch (Exception) { return null; }
        }
    }

    sealed class DrawSurface : IDisposable
    {
        const int MaxOps = 3000;
        public readonly Canvas Element = new Canvas();
        readonly View v;
        readonly Action<Action> run;
        readonly Dictionary<object, BitmapImage> pictures = new Dictionary<object, BitmapImage>();   // null: loading or unreadable
        bool waiting, disposed;
        int at;     // the next child to reuse

        public DrawSurface(View view, Action<Action> guard)
        {
            v = view; run = guard;
            Element.SizeChanged += Sized;
        }

        public void Dispose()
        {
            disposed = true;
            Element.SizeChanged -= Sized;
            if (waiting) CompositionTarget.Rendering -= Frame;
            waiting = false;
            Element.Children.Clear();
            pictures.Clear();
        }

        void Sized(object sender, SizeChangedEventArgs e)
        {
            Element.Clip = new RectangleGeometry { Rect = new Rect(0, 0, e.NewSize.Width, e.NewSize.Height) };
            Invalidate();
        }

        /// <summary>Asks for a new picture at the next frame; any number of calls before it count once.</summary>
        public void Invalidate()
        {
            if (waiting || disposed) return;
            waiting = true;
            CompositionTarget.Rendering += Frame;
        }

        void Frame(object sender, object e)
        {
            CompositionTarget.Rendering -= Frame;
            waiting = false;        // an onDraw that invalidates gets the frame after this one
            double w = Element.ActualWidth, h = Element.ActualHeight;
            if (disposed || v.Draw == null || w <= 0 || h <= 0) return;
            run(() =>
            {
                var ops = v.Draw(w, h);
                if (disposed) return;
                at = 0;
                Element.Background = null;
                if (ops != null)
                    for (int i = 0, n = Math.Min(ops.Count, MaxOps); i < n; i++) Add(ops[i], w, h);
                while (Element.Children.Count > at) Element.Children.RemoveAt(Element.Children.Count - 1);
            });
        }

        UIElement Old() { return at < Element.Children.Count ? Element.Children[at] : null; }

        void Put(FrameworkElement e, double x, double y, double angle, double cx, double cy)
        {
            if (at >= Element.Children.Count) Element.Children.Add(e);
            else if (Element.Children[at] != e) Element.Children[at] = e;
            at++;
            Canvas.SetLeft(e, x);
            Canvas.SetTop(e, y);
            e.RenderTransform = angle == 0 ? null : new RotateTransform { Angle = angle, CenterX = cx - x, CenterY = cy - y };
        }

        static void Paint(Shape s, DrawOp op)
        {
            var brush = Renderer.Brush(op.Color);
            s.Fill = op.Stroke > 0 ? null : brush;
            s.Stroke = op.Stroke > 0 ? brush : null;
            s.StrokeThickness = Math.Max(0, op.Stroke);
        }

        // Android centres a stroke on the edge; XAML keeps it inside.
        void Boxed(Shape s, DrawOp op)
        {
            Paint(s, op);
            double half = Math.Max(0, op.Stroke) / 2;
            s.Width = Math.Max(0, op.W + half * 2);
            s.Height = Math.Max(0, op.H + half * 2);
            Put(s, op.X - half, op.Y - half, op.Angle, op.X + op.W / 2, op.Y + op.H / 2);
        }

        void Add(DrawOp op, double width, double height)
        {
            switch (op.Kind)
            {
                case "clear":
                    at = 0;
                    Element.Background = Renderer.Brush(op.Color);
                    break;
                case "rect":
                case "round":
                    var r = Old() as Rectangle ?? new Rectangle();
                    r.RadiusX = r.RadiusY = op.Kind == "round" ? op.Radius : 0;
                    Boxed(r, op);
                    break;
                case "oval":
                    Boxed(Old() as Ellipse ?? new Ellipse(), op);
                    break;
                case "line":
                    var line = Old() as Line ?? new Line();
                    line.X1 = op.X; line.Y1 = op.Y; line.X2 = op.W; line.Y2 = op.H;
                    line.Stroke = Renderer.Brush(op.Color);
                    line.StrokeThickness = Math.Max(1, op.Stroke);
                    Put(line, 0, 0, op.Angle, (op.X + op.W) / 2, (op.Y + op.H) / 2);
                    break;
                case "path":
                    var path = Old() as Path ?? new Path();
                    path.Data = Geometry(op);
                    Paint(path, op);
                    Put(path, 0, 0, op.Angle, op.X, op.Y);
                    break;
                case "text":
                    var text = Old() as TextBlock ?? new TextBlock();
                    text.Text = op.Text ?? "";
                    text.FontSize = Math.Max(1, op.Size);
                    text.Foreground = Renderer.Brush(op.Color);
                    text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    double x = op.X - (op.Align == 1 ? text.DesiredSize.Width / 2 : op.Align == 2 ? text.DesiredSize.Width : 0);
                    Put(text, x, op.Y - text.BaselineOffset, op.Angle, op.X, op.Y);
                    break;
                case "image":
                    Picture(op);
                    break;
            }
        }

        static PathGeometry Geometry(DrawOp op)
        {
            var geometry = new PathGeometry { FillRule = FillRule.Nonzero };
            var p = op.Points;
            PathFigure figure = null;
            for (int i = 0; p != null && i + 1 < p.Length; i += 2)
            {
                if (double.IsNaN(p[i]) || double.IsNaN(p[i + 1])) { figure = null; continue; }
                var point = new Point(p[i], p[i + 1]);
                if (figure == null)
                {
                    figure = new PathFigure { StartPoint = point, IsFilled = true };
                    geometry.Figures.Add(figure);
                }
                else figure.Segments.Add(new LineSegment { Point = point });
            }
            return geometry;
        }

        // A canvas the size of the destination, clipped, with the picture scaled and moved behind it.
        void Picture(DrawOp op)
        {
            var key = op.ImageKey ?? op.Image;
            if (key == null) return;
            BitmapImage picture;
            if (!pictures.TryGetValue(key, out picture))
            {
                if (op.Image == null) return;
                if (pictures.Count > 100) pictures.Clear();
                pictures[key] = null;
                Load(key, op.Image);
            }
            var box = Old() as Canvas ?? new Canvas();
            var image = box.Children.Count > 0 ? (Image)box.Children[0] : null;
            if (image == null) { image = new Image { Stretch = Stretch.Fill }; box.Children.Add(image); }
            image.Source = picture;
            var s = op.Source;
            if (picture == null) { image.Width = image.Height = 0; box.Clip = null; }
            else if (s != null && s.Length >= 4 && s[2] > 0 && s[3] > 0)
            {
                double sx = op.W / s[2], sy = op.H / s[3];
                image.Width = Math.Max(0, picture.PixelWidth * sx);
                image.Height = Math.Max(0, picture.PixelHeight * sy);
                Canvas.SetLeft(image, -s[0] * sx);
                Canvas.SetTop(image, -s[1] * sy);
                box.Clip = new RectangleGeometry { Rect = new Rect(0, 0, Math.Max(0, op.W), Math.Max(0, op.H)) };
            }
            else
            {
                image.Width = Math.Max(0, op.W);
                image.Height = Math.Max(0, op.H);
                Canvas.SetLeft(image, 0);
                Canvas.SetTop(image, 0);
                box.Clip = null;
            }
            Put(box, op.X, op.Y, op.Angle, op.X + op.W / 2, op.Y + op.H / 2);
        }

        async void Load(object key, byte[] data)
        {
            var picture = await Pictures.Decode(data);
            if (disposed || picture == null) return;
            pictures[key] = picture;
            Invalidate();
        }
    }
}

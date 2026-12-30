// A Droid.View tree as XAML. Each view is a Border (size, background, padding, pointer) with its control or panel inside;
// the contents are re-applied from the view whenever it is touched.
using System;
using System.Collections.Generic;
using Windows.UI;
using Windows.UI.Input;
using Windows.UI.Text;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;

namespace Droid
{
    sealed class Renderer
    {
        /// <summary>Every call into the app goes through here: the page catches what it throws.</summary>
        public readonly Action<Action> Run;
        public Renderer(Action<Action> run) { Run = run; }

        /// <summary>A panel holding one root view; Clear() it to unsubscribe the whole tree.</summary>
        public BoxPanel Holder(View root, bool fillWidth)
        {
            var holder = new BoxPanel { FillWidth = fillWidth };
            if (root != null)
            {
                var node = new Node(this, root, holder, null);
                holder.Items.Add(node);
                holder.Children.Add(node.Root);
            }
            return holder;
        }

        public static SolidColorBrush Brush(uint argb)
        {
            return new SolidColorBrush(Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb));
        }
    }

    sealed class Node : IDisposable
    {
        public readonly View V;
        public readonly Border Root = new Border();
        public BoxPanel Panel;                      // groups only
        readonly Renderer r;
        readonly BoxPanel parent;
        readonly string group;                      // the RadioGroup a RadioButton answers to
        Action apply;                               // view -> XAML
        Action drop;                                // undoes what the content holds
        Control control;
        DrawSurface surface;
        ListHost list;
        string built;
        byte[] backImage;
        bool disposed, captured, held;

        public Node(Renderer renderer, View view, BoxPanel parentPanel, string radioGroup)
        {
            r = renderer; V = view; parent = parentPanel;
            group = radioGroup ?? "r" + Guid.NewGuid().ToString("N");
            Hook();
            Build();
            V.Changed += OnChanged;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            V.Changed -= OnChanged;
            Tear();
        }

        void Tear()
        {
            if (drop != null) drop();
            drop = null; apply = null; control = null;
            if (Panel != null) { Panel.Clear(); Panel = null; }
            if (surface != null) { surface.Dispose(); surface = null; }
            if (list != null) { list.Dispose(); list = null; }
            Root.Child = null;
        }

        // What needs a different XAML control, not just different properties.
        string Shape()
        {
            var s = V.Kind + (V.Draw != null ? "+draw" + (V.Kids.Count > 0 ? "+kids" : "") : "");
            if (V.Kind == "EditText" || V.Kind == "AutoCompleteTextView") s += Password ? "+password" : "";
            if (V.Kind == "ProgressBar") s += V.Indeterminate ? "+ring" : "";
            return s;
        }

        bool Password
        {
            get
            {
                int type = V.InputType & 0xf, variation = V.InputType & 0xff0;
                return type == 1 && (variation == 0x80 || variation == 0xe0) || type == 2 && variation == 0x10;
            }
        }

        void OnChanged(View view, string what)
        {
            if (disposed) return;
            r.Run(() =>
            {
                if (Shape() != built) { Tear(); Build(); Relayout(); return; }
                switch (what)
                {
                    case "draw": if (surface != null) surface.Invalidate(); return;
                    case "rows": if (list != null) list.Refresh(); return;
                    case "selected": if (list != null) list.Select(); return;
                    case "focus": if (control != null) control.Focus(FocusState.Programmatic); return;
                    case "kids": if (Panel != null) Sync(); Relayout(); return;
                }
                Apply();
                if (what == "layout" || what == "visibility" || what == "style" || what == "text" || what == "image") Relayout();
            });
        }

        void Relayout()
        {
            Root.InvalidateMeasure();
            if (Panel != null) Panel.InvalidateMeasure();
            if (parent == null) return;
            parent.InvalidateMeasure();
            // a table's columns depend on the cells of its rows
            var above = parent.Parent as FrameworkElement;
            var table = above == null ? null : above.Parent as BoxPanel;
            if (table != null) table.InvalidateMeasure();
        }

        // Brings the panel in line with V.Kids, keeping the elements of the views that stay.
        void Sync()
        {
            var old = new List<Node>(Panel.Items);
            Panel.Items.Clear();
            Panel.Children.Clear();
            var name = V.Kind == "RadioGroup" ? "g" + Guid.NewGuid().ToString("N") : null;
            if (name != null && old.Count > 0) name = old[0].group;
            foreach (var kid in V.Kids)
            {
                Node node = null;
                for (int i = 0; i < old.Count; i++)
                    if (old[i].V == kid) { node = old[i]; old.RemoveAt(i); break; }
                if (node == null) node = new Node(r, kid, Panel, name);
                Panel.Items.Add(node);
                Panel.Children.Add(node.Root);
            }
            foreach (var gone in old) gone.Dispose();
        }

        void Build()
        {
            built = Shape();
            Content();
            Apply();
        }

        // ---- the common part

        void Apply()
        {
            Root.Visibility = V.Visibility == 8 ? Visibility.Collapsed : Visibility.Visible;
            Root.Opacity = V.Visibility == 4 ? 0 : V.Alpha;
            Root.IsHitTestVisible = V.Visibility == 0;
            Root.MinWidth = V.MinWidth;
            Root.MinHeight = V.MinHeight;
            var owns = control != null && !(control is Slider) && !(control is ToggleSwitch) && !(control is ProgressBar);
            Root.Padding = owns ? new Thickness() : new Thickness(V.Padding[0], V.Padding[1], V.Padding[2], V.Padding[3]);
            if (control != null)
            {
                control.IsEnabled = V.Enabled;
                if (owns && (V.Padding[0] + V.Padding[1] + V.Padding[2] + V.Padding[3]) > 0)
                    control.Padding = new Thickness(V.Padding[0], V.Padding[1], V.Padding[2], V.Padding[3]);
                if (V.TextColor != null) control.Foreground = Renderer.Brush(V.TextColor.Value);
                control.FontSize = Math.Max(1, V.TextSize);
                control.FontWeight = V.Bold ? FontWeights.Bold : FontWeights.Normal;
                control.FontStyle = V.Italic ? FontStyle.Italic : FontStyle.Normal;
            }
            Back();
            if (apply != null) apply();
            // empty room takes touches only when someone listens, so overlays stay transparent to them
            if (Root.Background == null && (V.Click != null || V.LongClick != null || V.Pointer != null || V.Clickable))
                Root.Background = new SolidColorBrush(Colors.Transparent);
            if (V.Pointer != null) Root.ManipulationMode = ManipulationModes.None;
        }

        void Back()
        {
            Brush brush = V.Background == null ? null : Renderer.Brush(V.Background.Value);
            if (V.BackgroundImage != backImage)
            {
                backImage = V.BackgroundImage;
                if (backImage != null) PaintBack(backImage);
            }
            else if (backImage != null) return;     // already painted
            if (backImage != null) return;
            if (control is Button || control is TextBox || control is PasswordBox)
            {
                if (brush != null) control.Background = brush;
                Root.Background = null;
            }
            else Root.Background = brush;
        }

        async void PaintBack(byte[] data)
        {
            var picture = await Pictures.Decode(data);
            if (disposed || picture == null || data != backImage) return;
            var brush = new ImageBrush { ImageSource = picture, Stretch = Stretch.Fill };
            if (control != null) control.Background = brush; else Root.Background = brush;
        }

        // ---- clicks and touches

        void Hook()
        {
            Root.Loaded += (s, e) => { if (!disposed) r.Run(Apply); };      // listeners are usually set after setContentView
            Root.Tapped += (s, e) =>
            {
                if (V.Click == null && !V.Clickable) return;
                e.Handled = true;
                Click();
            };
            Root.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((s, e) => held = false), true);
            Root.Holding += (s, e) =>
            {
                if (e.HoldingState == HoldingState.Started && LongClick()) { e.Handled = true; held = true; }
            };
            Root.RightTapped += (s, e) =>
            {
                if (e.PointerDeviceType == Windows.Devices.Input.PointerDeviceType.Mouse && LongClick()) e.Handled = true;
            };
            Root.PointerPressed += (s, e) =>
            {
                if (V.Pointer == null || !V.Enabled) return;
                if (!Point(0, e)) return;
                captured = true;
                Root.CapturePointer(e.Pointer);
                e.Handled = true;
            };
            Root.PointerMoved += (s, e) => { if (captured && V.Pointer != null) { Point(2, e); e.Handled = true; } };
            PointerEventHandler up = (s, e) =>
            {
                if (!captured) return;
                captured = false;
                if (V.Pointer != null) Point(1, e);
                e.Handled = true;
            };
            Root.PointerReleased += up;
            Root.PointerCanceled += up;
            Root.PointerCaptureLost += up;
        }

        bool Point(int action, PointerRoutedEventArgs e)
        {
            var p = e.GetCurrentPoint(Root).Position;
            bool more = false;
            r.Run(() => more = V.Pointer(action, p.X, p.Y));
            return more;
        }

        void Click()
        {
            if (held) { held = false; return; }      // the release after a long press
            if (V.Enabled && V.Click != null) r.Run(V.Click);
        }

        bool LongClick()
        {
            if (!V.Enabled || V.LongClick == null) return false;
            bool used = false;
            r.Run(() => used = V.LongClick());
            return used;
        }

        // ---- contents by kind

        void Content()
        {
            if (V.Draw != null)
            {
                surface = new DrawSurface(V, r.Run);
                if (V.Kids.Count == 0) { Root.Child = surface.Element; return; }
                var grid = new Grid();
                grid.Children.Add(surface.Element);
                Group();
                grid.Children.Add(Panel);
                Root.Child = grid;
                return;
            }
            switch (V.Kind)
            {
                case "TextView":
                case "Chronometer": Label(); break;
                case "Button": Push(); break;
                case "ImageButton": PushImage(); break;
                case "EditText":
                case "AutoCompleteTextView": if (Password) Secret(); else Edit(); break;
                case "CheckBox":
                case "CheckedTextView": Toggle(new CheckBox()); break;
                case "RadioButton": Toggle(new RadioButton { GroupName = group }); break;
                case "ToggleButton": Toggle(new ToggleButton()); break;
                case "Switch": Switch(); break;
                case "ImageView": Picture(); break;
                case "ProgressBar": Progress(); break;
                case "SeekBar": Seek(); break;
                case "RatingBar": Stars(); break;
                case "ListView":
                case "GridView":
                case "Spinner":
                    list = new ListHost(V, r);
                    control = list.Control;
                    Root.Child = list.Control;
                    break;
                case "Space":
                case "View":
                    break;
                case "ScrollView": Scroll(true); break;
                case "HorizontalScrollView": Scroll(false); break;
                default:
                    Group();
                    Root.Child = Panel;
                    break;
            }
        }

        void Group()
        {
            Panel = new BoxPanel { V = V };
            Sync();
        }

        void Scroll(bool vertical)
        {
            Group();
            var scroll = new ScrollViewer
            {
                Content = Panel,
                VerticalScrollMode = vertical ? ScrollMode.Auto : ScrollMode.Disabled,
                VerticalScrollBarVisibility = vertical ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled,
                HorizontalScrollMode = vertical ? ScrollMode.Disabled : ScrollMode.Auto,
                HorizontalScrollBarVisibility = vertical ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Hidden
            };
            Root.Child = scroll;
            drop = () => scroll.Content = null;
        }

        TextBlock Words()
        {
            return new TextBlock { TextWrapping = TextWrapping.Wrap };
        }

        void SetText(TextBlock t)
        {
            t.Text = V.Text ?? "";
            t.TextWrapping = V.SingleLine ? TextWrapping.NoWrap : TextWrapping.Wrap;
            t.MaxLines = V.SingleLine ? 1 : Math.Max(0, V.MaxLines);
            t.TextTrimming = V.SingleLine || V.MaxLines > 0 ? TextTrimming.CharacterEllipsis : TextTrimming.None;
        }

        void Label()
        {
            var t = Words();
            Root.Child = t;
            apply = () =>
            {
                SetText(t);
                t.FontSize = Math.Max(1, V.TextSize);
                t.FontWeight = V.Bold ? FontWeights.Bold : FontWeights.Normal;
                t.FontStyle = V.Italic ? FontStyle.Italic : FontStyle.Normal;
                if (V.TextColor != null) t.Foreground = Renderer.Brush(V.TextColor.Value);
                int h = V.Gravity & 7, v = V.Gravity & 112;
                t.TextAlignment = h == 1 ? TextAlignment.Center : h == 5 ? TextAlignment.Right : TextAlignment.Left;
                t.VerticalAlignment = v == 16 ? VerticalAlignment.Center : v == 80 ? VerticalAlignment.Bottom : VerticalAlignment.Top;
            };
        }

        void Take(Control c)
        {
            control = c;
            c.MinWidth = 0;
            c.HorizontalAlignment = HorizontalAlignment.Stretch;
            c.VerticalAlignment = VerticalAlignment.Stretch;
            Root.Child = c;
        }

        void Push()
        {
            var b = new Button { Padding = new Thickness(8, 4, 8, 4), HorizontalContentAlignment = HorizontalAlignment.Center };
            var t = Words();
            t.TextAlignment = TextAlignment.Center;
            b.Content = t;
            b.Click += (s, e) => Click();
            Take(b);
            apply = () =>
            {
                SetText(t);
                b.MinHeight = V.Height >= 0 || V.Weight > 0 ? 0 : 40;
            };
        }

        void PushImage()
        {
            var b = new Button { Padding = new Thickness(6), HorizontalContentAlignment = HorizontalAlignment.Center };
            var image = new Image { Stretch = Stretch.Uniform };
            b.Content = image;
            b.Click += (s, e) => Click();
            Take(b);
            byte[] shown = null;
            apply = () =>
            {
                if (V.Image == shown) return;
                shown = V.Image;
                Load(image, shown);
            };
        }

        async void Load(Image image, byte[] data)
        {
            var picture = await Pictures.Decode(data);
            if (disposed || data != V.Image) return;
            image.Source = picture;
            if (picture != null && V.Width == -2) image.MaxWidth = picture.PixelWidth;
            if (picture != null && V.Height == -2) image.MaxHeight = picture.PixelHeight;
            Relayout();
        }

        void Picture()
        {
            var image = new Image();
            Root.Child = image;
            byte[] shown = null;
            SizeChangedEventHandler clip = (s, e) => Root.Clip = new RectangleGeometry { Rect = new Windows.Foundation.Rect(0, 0, e.NewSize.Width, e.NewSize.Height) };
            Root.SizeChanged += clip;
            drop = () => { Root.SizeChanged -= clip; Root.Clip = null; };
            apply = () =>
            {
                var type = (V.ScaleType ?? "").Replace("_", "").ToLowerInvariant();
                image.Stretch = type == "centercrop" ? Stretch.UniformToFill : type == "fitxy" ? Stretch.Fill
                    : type == "center" || type == "matrix" ? Stretch.None : Stretch.Uniform;
                image.HorizontalAlignment = type == "fitstart" || type == "matrix" ? HorizontalAlignment.Left
                    : type == "fitend" ? HorizontalAlignment.Right : HorizontalAlignment.Center;
                image.VerticalAlignment = type == "fitstart" || type == "matrix" ? VerticalAlignment.Top
                    : type == "fitend" ? VerticalAlignment.Bottom : VerticalAlignment.Center;
                if (V.Image == shown) return;
                shown = V.Image;
                Load(image, shown);
            };
        }

        // ---- input

        static string Lines(string text) { return (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n'); }

        InputScope Scope()
        {
            int type = V.InputType & 0xf, variation = V.InputType & 0xff0;
            var name = InputScopeNameValue.Default;
            if (type == 2 || type == 4) name = InputScopeNameValue.Number;
            else if (type == 3) name = InputScopeNameValue.TelephoneNumber;
            else if (type == 1 && (variation == 0x20 || variation == 0xd0)) name = InputScopeNameValue.EmailSmtpAddress;
            else if (type == 1 && variation == 0x10) name = InputScopeNameValue.Url;
            var scope = new InputScope();
            scope.Names.Add(new InputScopeName(name));
            return scope;
        }

        // The box reports only what differs from the view, so setting it from the view does not echo back.
        // The Android side compares with the old value before telling the app, so the field is its to set.
        void Typed(string text)
        {
            if (disposed || text == Lines(V.Text)) return;
            if (V.Typed != null) r.Run(() => V.Typed(text));
            else V.Text = text;
        }

        void Edit()
        {
            var box = new TextBox { MinHeight = 32 };
            box.TextChanged += (s, e) => Typed(Lines(box.Text));
            box.Tapped += (s, e) => { Click(); e.Handled = true; };
            Take(box);
            int type = -1;
            apply = () =>
            {
                bool many = !V.SingleLine && (V.InputType == 0 || (V.InputType & 0x20000) != 0);
                box.AcceptsReturn = many;
                box.TextWrapping = many ? TextWrapping.Wrap : TextWrapping.NoWrap;
                if (type != V.InputType) { type = V.InputType; box.InputScope = Scope(); }
                box.PlaceholderText = V.Hint ?? "";
                int h = V.Gravity & 7;
                box.TextAlignment = h == 1 ? TextAlignment.Center : h == 5 ? TextAlignment.Right : TextAlignment.Left;
                if (Lines(box.Text) != Lines(V.Text))
                {
                    box.Text = V.Text ?? "";
                    box.SelectionStart = box.Text.Length;
                }
            };
        }

        void Secret()
        {
            var box = new PasswordBox { MinHeight = 32 };
            var scope = new InputScope();
            scope.Names.Add(new InputScopeName((V.InputType & 0xf) == 2 ? InputScopeNameValue.NumericPin : InputScopeNameValue.Password));
            box.InputScope = scope;
            box.PasswordChanged += (s, e) => Typed(box.Password);
            Take(box);
            apply = () =>
            {
                box.PlaceholderText = V.Hint ?? "";
                if (box.Password != (V.Text ?? "")) box.Password = V.Text ?? "";
            };
        }

        void Toggle(ToggleButton b)
        {
            var t = Words();
            b.Content = t;
            b.MinHeight = 32;
            // Click comes from the user only, never from setting IsChecked
            b.Click += (s, e) =>
            {
                var on = b.IsChecked == true;
                // a listening app gets its click from CheckedByUser
                if (V.CheckedByUser != null) { if (on != V.Checked) r.Run(() => V.CheckedByUser(on)); }
                else { V.Checked = on; Click(); }
            };
            Take(b);
            apply = () =>
            {
                SetText(t);
                if (b.IsChecked != V.Checked) b.IsChecked = V.Checked;
            };
        }

        void Switch()
        {
            var s = new ToggleSwitch { OnContent = "", OffContent = "" };
            s.Toggled += (o, e) =>
            {
                if (disposed || s.IsOn == V.Checked) return;
                var on = s.IsOn;
                if (V.CheckedByUser != null) r.Run(() => V.CheckedByUser(on));
                else { V.Checked = on; Click(); }
            };
            Take(s);
            apply = () =>
            {
                s.Header = string.IsNullOrEmpty(V.Text) ? null : V.Text;
                if (s.IsOn != V.Checked) s.IsOn = V.Checked;
            };
        }

        void Progress()
        {
            if (V.Indeterminate)
            {
                var ring = new ProgressRing { IsActive = true, Width = 48, Height = 48 };
                Root.Child = ring;
                apply = () =>
                {
                    ring.Width = V.Width >= 0 ? V.Width : 48;
                    ring.Height = V.Height >= 0 ? V.Height : 48;
                };
                drop = () => ring.IsActive = false;
                return;
            }
            var bar = new ProgressBar { MinWidth = 100 };
            Take(bar);
            bar.MinWidth = 100;
            bar.VerticalAlignment = VerticalAlignment.Center;
            apply = () =>
            {
                bar.Maximum = Math.Max(1, V.Max);
                bar.Value = V.Progress;
            };
        }

        void Seek()
        {
            var bar = new Slider { StepFrequency = 1, IsThumbToolTipEnabled = false };
            bool setting = false;       // clamping the view's value is not a slide
            bar.ValueChanged += (s, e) =>
            {
                int value = (int)Math.Round(bar.Value);
                if (disposed || setting || value == V.Progress) return;
                V.Progress = value;
                if (V.Slid != null) r.Run(() => V.Slid(value));
            };
            Take(bar);
            apply = () =>
            {
                setting = true;
                bar.Maximum = Math.Max(1, V.Max);
                bar.Value = V.Progress;
                setting = false;
            };
        }

        void Stars()
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            Root.Child = row;
            apply = () =>
            {
                int max = Math.Max(1, V.Max), stars = Math.Min(5, max), filled = (V.Progress * stars + max / 2) / max;
                while (row.Children.Count < stars)
                {
                    int i = row.Children.Count;
                    var star = new TextBlock { FontSize = 30, Padding = new Thickness(3, 0, 3, 0) };
                    star.Tapped += (s, e) =>
                    {
                        if (disposed || !V.Enabled) return;
                        int m = Math.Max(1, V.Max), value = (i + 1) * m / Math.Min(5, m);
                        V.Progress = value;
                        e.Handled = true;
                        apply();
                        if (V.Slid != null) r.Run(() => V.Slid(value));
                    };
                    row.Children.Add(star);
                }
                while (row.Children.Count > stars) row.Children.RemoveAt(row.Children.Count - 1);
                for (int i = 0; i < stars; i++) ((TextBlock)row.Children[i]).Text = i < filled ? "★" : "☆";
            };
        }
    }
}

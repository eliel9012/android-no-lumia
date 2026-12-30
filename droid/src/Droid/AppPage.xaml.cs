// Runs one app: the page is the phone the Android side talks to.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace Droid
{
    public sealed partial class AppPage : Page, IHost
    {
        InstalledApp app;
        AppRun run;
        Renderer renderer;
        ZipArchive zip;
        BoxPanel screen;                // the holder of the top activity's content
        View shown;
        Activity top;
        DispatcherTimer toastTimer;
        readonly List<OpenDialog> dialogs = new List<OpenDialog>();
        readonly HashSet<Action> pending = new HashSet<Action>();     // cancels of posted work
        bool started, failed, leaving, gone, showingError;

        sealed class OpenDialog
        {
            public DialogModel Model;
            public UIElement Element;
            public BoxPanel Content;
        }

        public AppPage()
        {
            InitializeComponent();
            renderer = new Renderer(Guard);
            Loaded += Start;
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            try { app = Store.Open((string)e.Parameter); }
            catch (Exception) { app = null; }
            TitleText.Text = app == null ? "Droid" : app.Label;
            Window.Current.VisibilityChanged += Visible;
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            Window.Current.VisibilityChanged -= Visible;
            if (run != null && !failed) Guard(() => run.Pause());
            gone = true;
            Stop();
            if (zip != null) zip.Dispose();
            zip = null;
        }

        void Start(object sender, RoutedEventArgs e)
        {
            if (started || gone) return;
            started = true;
            if (app == null) { ShowError("o app não está instalado", ""); return; }
            Guard(() =>
            {
                var apk = app.Apk();
                zip = new ZipArchive(new MemoryStream(apk, false), ZipArchiveMode.Read);
                run = new AppRun(apk, this);
                Menus();
                run.Start();
            });
        }

        void Visible(object sender, VisibilityChangedEventArgs e)
        {
            if (run == null || failed) return;
            Guard(() => { if (e.Visible) run.Resume(); else run.Pause(); });
        }

        // ---- errors

        /// <summary>Calls into the app; whatever it throws ends on the error panel.</summary>
        void Guard(Action work)
        {
            if (gone || failed) return;
            try { work(); }
            catch (Exception ex) { Fail(ex, null); }
        }

        public void Fail(Exception ex, string fallback)
        {
            if (failed || gone) return;
            failed = true;
            var message = ex == null || string.IsNullOrEmpty(ex.Message) ? fallback ?? "erro desconhecido" : ex.Message;
            if (ex != null && !(ex is JavaThrow) && !(ex is Stopped)) message = ex.GetType().Name + ": " + message;
            Stop();
            ShowError("o app parou", message);
        }

        // Ends timers, listeners and dialogs; nothing calls into the app after this except Pause on the way out.
        void Stop()
        {
            foreach (var cancel in new List<Action>(pending)) cancel();
            pending.Clear();
            try
            {
                if (screen != null) screen.Clear();
                foreach (var d in dialogs) if (d.Content != null) d.Content.Clear();
            }
            catch (Exception) { }       // tearing down must not fail twice
            dialogs.Clear();
            Dialogs.Children.Clear();
            Body.Children.Clear();
            screen = null; shown = null;
            if (toastTimer != null) toastTimer.Stop();
            ToastBox.Visibility = Visibility.Collapsed;
        }

        string Missing()
        {
            var b = new StringBuilder();
            if (run == null || run.Vm == null || run.Vm.J == null) return "";
            if (run.Vm.J.Missing.Count > 0)
            {
                b.Append("\n\nFalta no Droid:\n");
                foreach (var pair in run.Vm.J.Missing) b.Append(pair.Key).Append(pair.Value > 1 ? " (" + pair.Value + "x)" : "").Append('\n');
            }
            var log = run.Vm.J.Log;
            if (log.Count > 0)
            {
                b.Append("\nRegistro:\n");
                for (int i = Math.Max(0, log.Count - 40); i < log.Count; i++) b.Append(log[i]).Append('\n');
            }
            return b.ToString();
        }

        void ShowError(string title, string message)
        {
            showingError = true;
            ErrorTitle.Text = title;
            ErrorText.Text = message + Missing();
            CopyButton.Content = "copiar";
            ErrorPanel.Visibility = Visibility.Visible;
            Bar.Visibility = Visibility.Collapsed;
        }

        void Copy_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var data = new DataPackage();
                data.SetText((app == null ? "" : app.Package + " " + app.Version + "\n") + ErrorTitle.Text + "\n" + ErrorText.Text);
                Clipboard.SetContent(data);
                CopyButton.Content = "copiado";
            }
            catch (Exception) { CopyButton.Content = "não deu"; }
        }

        void Close_Click(object sender, RoutedEventArgs e) { CloseError(); }

        void CloseError()
        {
            if (failed || run == null) { Leave(); return; }
            showingError = false;
            ErrorPanel.Visibility = Visibility.Collapsed;
            Bar.Visibility = Visibility.Visible;
        }

        // ---- navigation

        public void HandleBack()
        {
            if (showingError) { CloseError(); return; }
            if (dialogs.Count > 0)
            {
                var d = dialogs[dialogs.Count - 1];
                if (d.Model.Cancelable) Cancel(d);
                return;
            }
            if (run == null || failed) { Leave(); return; }
            bool used = false;
            Guard(() => used = run.Back());
            if (!used && !failed) Leave();
        }

        // Later, so that it is never a navigation inside a navigation or a call from the app.
        async void Leave()
        {
            if (leaving || gone) return;
            leaving = true;
            await Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
            {
                if (gone) return;
                if (Frame.CanGoBack) Frame.GoBack(); else Frame.Navigate(typeof(MainPage));
            });
        }

        void Menus()
        {
            Bar.SecondaryCommands.Clear();
            if (top != null)
                foreach (var entry in top.Menu)
                {
                    var id = entry.Id;
                    var item = new AppBarButton { Label = entry.Title ?? "", IsEnabled = entry.Enabled };
                    item.Click += (s, e) => Guard(() => run.MenuItem(id));
                    Bar.SecondaryCommands.Add(item);
                }
            var report = new AppBarButton { Label = "o que falta" };
            report.Click += (s, e) => ShowError("o que falta", Missing().Length == 0 ? "Nada registrado até agora." : "");
            Bar.SecondaryCommands.Add(report);
            var quit = new AppBarButton { Label = "sair do app" };
            quit.Click += (s, e) => Leave();
            Bar.SecondaryCommands.Add(quit);
        }

        // ---- IHost

        public void Show(Activity activity)
        {
            if (gone || failed || activity == null) return;
            top = activity;
            TitleText.Text = string.IsNullOrEmpty(activity.Title) ? app.Label : activity.Title;
            Menus();
            if (activity.Content == shown) return;
            if (screen != null) screen.Clear();
            Body.Children.Clear();
            screen = null;
            shown = activity.Content;
            if (shown == null) return;
            screen = renderer.Holder(shown, false);
            Body.Children.Add(screen);
        }

        public void Exit() { Leave(); }

        public void Toast(string text)
        {
            if (gone || failed) return;
            ToastText.Text = text ?? "";
            ToastBox.Visibility = Visibility.Visible;
            if (toastTimer == null)
            {
                toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
                toastTimer.Tick += (s, e) => { toastTimer.Stop(); ToastBox.Visibility = Visibility.Collapsed; };
            }
            toastTimer.Stop();
            toastTimer.Start();
        }

        public Action Post(Action work, long delayMs)
        {
            bool done = false;
            DispatcherTimer timer = null;
            Action cancel = null;
            cancel = () =>
            {
                done = true;
                pending.Remove(cancel);
                if (timer != null) timer.Stop();
            };
            if (gone || failed) return cancel;
            pending.Add(cancel);
            Action fire = () =>
            {
                if (done) return;
                cancel();
                Guard(work);
            };
            if (delayMs <= 0)
            {
                // low priority: an app that keeps posting must not starve touch and drawing
                var ignored = Dispatcher.RunAsync(CoreDispatcherPriority.Low, () => fire());
            }
            else
            {
                timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(Math.Min(delayMs, int.MaxValue)) };
                timer.Tick += (s, e) => fire();
                timer.Start();
            }
            return cancel;
        }

        public async void OpenUrl(string url)
        {
            Uri uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri)
                || (uri.Scheme != "http" && uri.Scheme != "https" && uri.Scheme != "mailto" && uri.Scheme != "tel"))
            {
                Toast("o Droid não abre este link");
                return;
            }
            try { await Launcher.LaunchUriAsync(uri); }
            catch (Exception) { Toast("não deu para abrir o link"); }
        }

        public byte[] ApkFile(string path)
        {
            if (zip == null || path == null) return null;
            var entry = zip.GetEntry(path.TrimStart('/'));
            if (entry == null) return null;
            using (var input = entry.Open())
            using (var output = new MemoryStream())
            {
                input.CopyTo(output);
                return output.ToArray();
            }
        }

        public byte[] Load(string name) { return Store.LoadData(app, name); }

        public void Save(string name, byte[] data) { Store.SaveData(app, name, data); }

        // the room for content; "width" and "height" of the page hide nothing of ours
        double IHost.Width { get { return Body.ActualWidth > 0 ? Body.ActualWidth : Window.Current.Bounds.Width; } }

        double IHost.Height { get { return Body.ActualHeight > 0 ? Body.ActualHeight : Window.Current.Bounds.Height - 80; } }

        string IHost.Language
        {
            get
            {
                var all = Windows.System.UserProfile.GlobalizationPreferences.Languages;
                var tag = all.Count > 0 ? all[0] : "en";
                return tag.Length >= 2 ? tag.Substring(0, 2).ToLowerInvariant() : "en";
            }
        }

        // ---- dialogs: our own overlay, since ContentDialog has two buttons and one instance on this build

        public void Dialog(DialogModel model)
        {
            if (gone || failed || model == null) return;
            var open = new OpenDialog { Model = model };
            var stack = new Grid { Margin = new Thickness(16) };
            var shade = new Grid { Background = Renderer.Brush(0xB0000000) };
            var box = new Border
            {
                Background = (Windows.UI.Xaml.Media.Brush)Application.Current.Resources["ApplicationPageBackgroundThemeBrush"],
                BorderBrush = (Windows.UI.Xaml.Media.Brush)Application.Current.Resources["SystemControlHighlightAccentBrush"],
                BorderThickness = new Thickness(2),
                VerticalAlignment = VerticalAlignment.Center,
                Child = stack
            };
            var body = new StackPanel();
            if (!string.IsNullOrEmpty(model.Title))
                body.Children.Add(new TextBlock { Text = model.Title, FontSize = 22, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });
            if (!string.IsNullOrEmpty(model.Message))
                body.Children.Add(new TextBlock { Text = model.Message, TextWrapping = TextWrapping.Wrap });
            if (model.Items != null)
            {
                var list = new ListView { SelectionMode = ListViewSelectionMode.None, IsItemClickEnabled = true, MaxHeight = 320 };
                for (int i = 0; i < model.Items.Count; i++)
                    list.Items.Add(new TextBlock { Text = model.Items[i] ?? "", Tag = i, TextWrapping = TextWrapping.Wrap });
                list.ItemClick += (s, e) => Choose(open, (int)((TextBlock)e.ClickedItem).Tag);
                body.Children.Add(list);
            }
            if (model.Content != null)
            {
                open.Content = renderer.Holder(model.Content, false);
                body.Children.Add(open.Content);
            }
            var buttons = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right };
            buttons.Orientation = Orientation.Horizontal;
            Choice(buttons, open, model.Neutral, -3);
            Choice(buttons, open, model.No, -2);
            Choice(buttons, open, model.Yes, -1);
            stack.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            stack.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var scroll = new ScrollViewer { Content = body, MaxHeight = Math.Max(160, Window.Current.Bounds.Height - 180) };
            stack.Children.Add(scroll);
            Grid.SetRow(buttons, 1);
            buttons.Margin = new Thickness(0, 12, 0, 0);
            stack.Children.Add(buttons);
            shade.Children.Add(box);
            box.Margin = new Thickness(12);
            box.Tapped += (s, e) => e.Handled = true;
            shade.Tapped += (s, e) => { if (model.Cancelable) Cancel(open); };
            open.Element = shade;
            model.Close = () => Remove(open);
            dialogs.Add(open);
            Dialogs.Children.Add(shade);
        }

        void Choice(Panel buttons, OpenDialog open, string text, int which)
        {
            if (text == null) return;
            var button = new Button { Content = text, MinWidth = 80, MaxWidth = 140, Margin = new Thickness(6, 0, 0, 0) };
            button.Click += (s, e) => Choose(open, which);
            buttons.Children.Add(button);
        }

        bool Remove(OpenDialog open)
        {
            if (!dialogs.Remove(open)) return false;
            if (open.Content != null) open.Content.Clear();
            Dialogs.Children.Remove(open.Element);
            return true;
        }

        void Choose(OpenDialog open, int which)
        {
            if (!Remove(open)) return;      // chosen once
            if (open.Model.Chosen != null) Guard(() => open.Model.Chosen(which));
        }

        void Cancel(OpenDialog open)
        {
            if (!Remove(open)) return;
            if (open.Model.Cancelled != null) Guard(open.Model.Cancelled);
        }
    }
}

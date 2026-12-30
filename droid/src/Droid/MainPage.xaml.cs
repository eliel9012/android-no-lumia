// The central: the wall of installed apps, install, information, removal.
using System;
using System.Threading.Tasks;
using Windows.ApplicationModel;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Navigation;

namespace Droid
{
    public sealed partial class MainPage : Page
    {
        bool busy;      // one dialog or install at a time

        public MainPage()
        {
            InitializeComponent();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            Refresh();
            OfferPending();
        }

        public async void OfferPending()
        {
            var file = App.PendingApk;
            if (file == null || busy) return;
            App.PendingApk = null;
            await InstallFile(file);
        }

        void Refresh()
        {
            Wall.Children.Clear();
            try
            {
                var apps = Store.List();
                Empty.Visibility = apps.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                foreach (var app in apps) Wall.Children.Add(Tile(app));
                Wall.Children.Add(AddTile());
            }
            catch (Exception ex) { Say("Não deu para ler os apps: " + ex.Message); }
        }

        void Say(string text)
        {
            Status.Text = text ?? "";
            Status.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
        }

        static Border Square(UIElement icon, string name, Brush back)
        {
            var grid = new Grid();
            grid.Children.Add(icon);
            grid.Children.Add(new TextBlock
            {
                Text = name, FontSize = 12, Foreground = new SolidColorBrush(Colors.White),
                TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(8, 0, 6, 6)
            });
            return new Border { Margin = new Thickness(4), Background = back, Child = grid };
        }

        static Brush Accent { get { return (Brush)Application.Current.Resources["SystemControlHighlightAccentBrush"]; } }

        Border Tile(InstalledApp app)
        {
            var icon = new Grid { Width = 48, Height = 48, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 14) };
            icon.Children.Add(new TextBlock
            {
                Text = app.Label.Substring(0, 1).ToUpper(), FontSize = 34, FontWeight = Windows.UI.Text.FontWeights.Light,
                Foreground = new SolidColorBrush(Colors.White), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            });
            ShowIcon(icon, app);
            var tile = Square(icon, app.Label, Accent);
            var menu = new MenuFlyout();
            Add(menu, "abrir", () => Launch(app));
            Add(menu, "informações", () => Information(app));
            Add(menu, "remover", () => Remove(app));
            tile.Tapped += (s, e) => Launch(app);
            tile.Holding += (s, e) =>
            {
                if (e.HoldingState == Windows.UI.Input.HoldingState.Started) { e.Handled = true; menu.ShowAt(tile); }
            };
            tile.RightTapped += (s, e) =>
            {
                if (e.PointerDeviceType == Windows.Devices.Input.PointerDeviceType.Mouse) { e.Handled = true; menu.ShowAt(tile); }
            };
            return tile;
        }

        static async void ShowIcon(Grid icon, InstalledApp app)
        {
            byte[] data = null;
            try { data = app.Icon(); } catch (Exception) { }
            var picture = await Pictures.Decode(data);
            if (picture == null) return;        // no icon, or a format the phone cannot read: the letter stays
            icon.Children.Clear();
            icon.Children.Add(new Image { Source = picture, Stretch = Stretch.Uniform });
        }

        Border AddTile()
        {
            var plus = new SymbolIcon(Symbol.Add) { Margin = new Thickness(0, 0, 0, 14) };
            var tile = Square(plus, "instalar APK", new SolidColorBrush(Color.FromArgb(255, 43, 43, 43)));
            tile.Tapped += (s, e) => Pick();
            return tile;
        }

        static void Add(MenuFlyout menu, string text, Action click)
        {
            var item = new MenuFlyoutItem { Text = text };
            item.Click += (s, e) => click();
            menu.Items.Add(item);
        }

        void Launch(InstalledApp app)
        {
            if (!busy) Frame.Navigate(typeof(AppPage), app.Package);
        }

        async Task<bool> Ask(string title, string text, string yes, string no)
        {
            var dialog = new ContentDialog
            {
                Title = title,
                Content = new ScrollViewer { Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap } },
                PrimaryButtonText = yes
            };
            if (no != null) dialog.SecondaryButtonText = no;
            return await dialog.ShowAsync() == ContentDialogResult.Primary;
        }

        async void Information(InstalledApp app)
        {
            if (busy) return;
            busy = true;
            try
            {
                await Ask(app.Label, "pacote: " + app.Package + "\nversão: " + app.Version
                    + "\ntamanho com dados: " + Store.Human(app.Size()), "fechar", null);
            }
            catch (Exception ex) { Say(ex.Message); }
            finally { busy = false; }
        }

        async void Remove(InstalledApp app)
        {
            if (busy) return;
            busy = true;
            try
            {
                if (await Ask("remover " + app.Label + "?", "O app e os dados dele serão apagados do Droid.", "remover", "cancelar"))
                {
                    Store.Remove(app.Package);
                    Say(null);
                    Refresh();
                }
            }
            catch (Exception ex) { Say("Não deu para remover: " + ex.Message); }
            finally { busy = false; }
        }

        void Install_Click(object sender, RoutedEventArgs e) { Pick(); }

        async void Pick()
        {
            if (busy) return;
            try
            {
                var picker = new FileOpenPicker { SuggestedStartLocation = PickerLocationId.Downloads };
                picker.FileTypeFilter.Add(".apk");
                var file = await picker.PickSingleFileAsync();
                if (file != null) await InstallFile(file);
            }
            catch (Exception ex) { Say("Não deu para abrir o seletor de arquivos: " + ex.Message); }
        }

        async void Demo_Click(object sender, RoutedEventArgs e)
        {
            if (busy) return;
            try
            {
                var assets = await Package.Current.InstalledLocation.GetFolderAsync("Assets");
                await InstallFile(await assets.GetFileAsync("demo.apk"));
            }
            catch (Exception ex) { Say("Demonstração indisponível: " + ex.Message); }
        }

        async Task InstallFile(StorageFile file)
        {
            busy = true;
            try
            {
                Say("lendo " + file.Name + "...");
                var apk = await Store.ReadAsync(file);
                var info = await Task.Run(() => AppRun.Inspect(apk));
                Say(null);
                var label = string.IsNullOrEmpty(info.Label) ? info.Package : info.Label;
                var text = "versão " + info.Version + "\ntamanho " + Store.Human(apk.Length) + "\npacote " + info.Package;
                if (info.NativeLibs != null && info.NativeLibs.Count > 0)
                    text += "\n\nATENÇÃO: traz código nativo: ainda não roda.";
                if (info.AndroidX || info.Kotlin)
                    text += "\n\nUsa " + (info.AndroidX && info.Kotlin ? "AndroidX e Kotlin" : info.AndroidX ? "AndroidX" : "Kotlin")
                        + ": é provável que falte muita coisa e não abra.";
                if (info.MinSdk > 19) text += "\n\nFeito para um Android mais novo (API " + info.MinSdk + "). Pode não funcionar.";
                text += "\n\nO Droid ainda está no começo: só apps simples funcionam.";
                if (await Ask("instalar " + label + "?", text, "instalar", "cancelar"))
                {
                    Store.Install(apk, info.Package, label, info.Version, info.Icon);
                    Say(label + " instalado.");
                    Refresh();
                }
            }
            catch (Exception ex) { Say("Não deu para instalar " + file.Name + ": " + ex.Message); }
            finally { busy = false; }
        }

        async void About_Click(object sender, RoutedEventArgs e)
        {
            if (busy) return;
            busy = true;
            try { await Ask("sobre", "Droid 0.1 · © Eliel 2026\nRoda apps Android simples no Windows 10 Mobile. Licença GPL 3.", "fechar", null); }
            catch (Exception ex) { Say(ex.Message); }
            finally { busy = false; }
        }
    }
}

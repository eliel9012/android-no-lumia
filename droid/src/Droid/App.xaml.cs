using Windows.ApplicationModel.Activation;
using Windows.Storage;
using Windows.UI.Core;
using Windows.UI.Xaml;
using XamlFrame = Windows.UI.Xaml.Controls.Frame;     // Droid has a Frame of its own

namespace Droid
{
    sealed partial class App : Application
    {
        /// <summary>An APK opened from the file manager, waiting for the central to offer it.</summary>
        public static StorageFile PendingApk;

        public App()
        {
            InitializeComponent();
            // Nothing an Android app does may take us down.
            UnhandledException += (s, e) =>
            {
                e.Handled = true;
                var frame = Window.Current == null ? null : Window.Current.Content as XamlFrame;
                var page = frame == null ? null : frame.Content as AppPage;
                if (page != null) page.Fail(e.Exception, e.Message);
            };
        }

        static XamlFrame Root()
        {
            var frame = Window.Current.Content as XamlFrame;
            if (frame != null) return frame;
            frame = new XamlFrame();
            frame.Navigated += (s, a) => SystemNavigationManager.GetForCurrentView().AppViewBackButtonVisibility =
                frame.CanGoBack ? AppViewBackButtonVisibility.Visible : AppViewBackButtonVisibility.Collapsed;
            SystemNavigationManager.GetForCurrentView().BackRequested += (s, a) =>
            {
                var page = frame.Content as AppPage;
                if (page != null) { a.Handled = true; page.HandleBack(); }
                else if (frame.CanGoBack) { a.Handled = true; frame.GoBack(); }
            };
            Window.Current.Content = frame;
            return frame;
        }

        protected override void OnLaunched(LaunchActivatedEventArgs e)
        {
            var frame = Root();
            if (e.PrelaunchActivated) return;
            if (frame.Content == null) frame.Navigate(typeof(MainPage));
            Window.Current.Activate();
        }

        protected override void OnFileActivated(FileActivatedEventArgs e)
        {
            PendingApk = e.Files.Count > 0 ? e.Files[0] as StorageFile : null;
            var frame = Root();
            var main = frame.Content as MainPage;
            if (main != null) main.OfferPending();
            else
            {
                frame.Navigate(typeof(MainPage));
                frame.BackStack.Clear();
                SystemNavigationManager.GetForCurrentView().AppViewBackButtonVisibility = AppViewBackButtonVisibility.Collapsed;
            }
            Window.Current.Activate();
        }
    }
}

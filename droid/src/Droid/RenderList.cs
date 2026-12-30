// ListView, GridView and Spinner: rows are built only for the containers on screen.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Markup;

namespace Droid
{
    sealed class ListHost : IDisposable
    {
        public readonly Control Control;
        readonly View v;
        readonly Renderer r;
        readonly ListViewBase list;
        readonly ComboBox combo;
        readonly ObservableCollection<object> items = new ObservableCollection<object>();      // the positions
        readonly HashSet<Grid> built = new HashSet<Grid>();
        bool filling, longPressed;

        public ListHost(View view, Renderer renderer)
        {
            v = view; r = renderer;
            if (v.Kind == "Spinner")
            {
                combo = new ComboBox { MinWidth = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
                combo.SelectionChanged += Picked;
                Control = combo;
                Refresh();
                return;
            }
            list = v.Kind == "GridView" ? (ListViewBase)new GridView() : new ListView();
            list.SelectionMode = ListViewSelectionMode.None;
            list.IsItemClickEnabled = true;
            list.ItemTemplate = (DataTemplate)XamlReader.Load(
                "<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'><Grid Background='Transparent'/></DataTemplate>");
            var style = new Windows.UI.Xaml.Style(v.Kind == "GridView" ? typeof(GridViewItem) : typeof(ListViewItem));
            style.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness()));
            style.Setters.Add(new Setter(Windows.UI.Xaml.Controls.Control.PaddingProperty, new Thickness()));
            style.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 0.0));
            style.Setters.Add(new Setter(FrameworkElement.MinWidthProperty, 0.0));
            style.Setters.Add(new Setter(Windows.UI.Xaml.Controls.Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));
            list.ItemContainerStyle = style;
            list.ContainerContentChanging += Containers;
            list.ItemClick += Clicked;
            if (v.Kind == "GridView") list.SizeChanged += Columns;
            Control = list;
            list.ItemsSource = items;
            Refresh();
        }

        public void Dispose()
        {
            if (combo != null) { combo.SelectionChanged -= Picked; return; }
            list.ContainerContentChanging -= Containers;
            list.ItemClick -= Clicked;
            list.SizeChanged -= Columns;
            foreach (var holder in built) Empty(holder);
            built.Clear();
        }

        int Count()
        {
            int n = 0;
            if (v.Count != null) r.Run(() => n = v.Count());
            return Math.Max(0, n);
        }

        View Row(int i)
        {
            View row = null;
            if (v.Row != null) r.Run(() => row = v.Row(i));
            return row;
        }

        public void Refresh()
        {
            int n = Count();
            if (combo != null) { Fill(n); return; }
            while (items.Count > n) items.RemoveAt(items.Count - 1);
            var stale = new List<Grid>(built);
            while (items.Count < n) items.Add(items.Count);
            // the rows already on screen may say something else now
            foreach (var holder in stale)
                if (holder.Tag is int && (int)holder.Tag < n) Bind(holder, (int)holder.Tag);
        }

        public void Select()
        {
            if (combo != null) { if (v.Selected < combo.Items.Count) combo.SelectedIndex = v.Selected; }
            else if (v.Selected >= 0 && v.Selected < items.Count) list.ScrollIntoView(items[v.Selected]);
        }

        static void Empty(Grid holder)
        {
            foreach (var child in holder.Children)
            {
                var panel = child as BoxPanel;
                if (panel != null) panel.Clear();
            }
            holder.Children.Clear();
        }

        void Bind(Grid holder, int i)
        {
            Empty(holder);
            holder.Tag = i;
            var row = Row(i);
            if (row != null) holder.Children.Add(r.Holder(row, v.Kind == "ListView"));
        }

        void Containers(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            var holder = args.ItemContainer.ContentTemplateRoot as Grid;
            if (holder == null) return;
            args.Handled = true;
            if (args.InRecycleQueue) { Empty(holder); holder.Tag = null; return; }
            if (built.Add(holder))
            {
                holder.Holding += (s, e) =>
                {
                    if (e.HoldingState == Windows.UI.Input.HoldingState.Started && Long(holder)) { e.Handled = true; longPressed = true; }
                };
                holder.RightTapped += (s, e) =>
                {
                    if (e.PointerDeviceType == Windows.Devices.Input.PointerDeviceType.Mouse && Long(holder)) e.Handled = true;
                };
                holder.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((s, e) => longPressed = false), true);
            }
            Bind(holder, args.ItemIndex);
        }

        bool Long(Grid holder)
        {
            if (v.ItemLongClick == null || !(holder.Tag is int)) return false;
            bool used = false;
            r.Run(() => used = v.ItemLongClick((int)holder.Tag));
            return used;
        }

        void Clicked(object sender, ItemClickEventArgs e)
        {
            if (longPressed) { longPressed = false; return; }
            if (v.ItemClick != null && e.ClickedItem is int) r.Run(() => v.ItemClick((int)e.ClickedItem));
        }

        void Columns(object sender, SizeChangedEventArgs e)
        {
            var wrap = list.ItemsPanelRoot as ItemsWrapGrid;
            if (wrap == null || v.Columns < 1 || e.NewSize.Width <= 0) return;
            wrap.MaximumRowsOrColumns = v.Columns;
            wrap.ItemWidth = Math.Floor(e.NewSize.Width / v.Columns);
        }

        // A spinner shows the first text of each row.
        void Fill(int n)
        {
            filling = true;
            var texts = new List<string>(n);
            for (int i = 0; i < n; i++) texts.Add(Text(Row(i)) ?? "");
            combo.ItemsSource = texts;
            combo.SelectedIndex = n == 0 ? -1 : Math.Max(0, Math.Min(n - 1, v.Selected));
            if (v.Selected < 0) v.Selected = combo.SelectedIndex;       // Android's spinners start on the first row
            filling = false;
        }

        static string Text(View view)
        {
            if (view == null) return null;
            if (!string.IsNullOrEmpty(view.Text)) return view.Text;
            foreach (var kid in view.Kids) { var t = Text(kid); if (t != null) return t; }
            return null;
        }

        void Picked(object sender, SelectionChangedEventArgs e)
        {
            int i = combo.SelectedIndex;
            if (filling || i < 0 || i == v.Selected) return;
            int before = v.Selected;
            if (v.ItemSelected != null) r.Run(() => v.ItemSelected(i));
            if (v.Selected == before) v.Selected = i;      // unless the app chose again meanwhile
        }
    }
}

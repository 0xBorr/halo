using System; using System.Collections.Generic; using System.Windows; using System.Windows.Controls;
namespace Halo
{
    // Right-click on the top bar, or on Halo's own icon in the dock: everything about the bar and the dock, right there.
    static class BarPanel
    {
        const double W = 600;
        public static void Toggle(Bar b, int anchorX, int above)   // above: the upper edge of the dock, 0 = hang below the bar
        {
            if (b == null || !Flyout.Toggle("barset")) return; SetPaint.Fresh(); Flyout f = null; Config k = Config.Now; Action save = delegate { if (!App.Preview) Config.Save(); }; var board = new ArrangeBoard(save) { Margin = new Thickness(0, 0, 0, 8) };
            var reset = SetTap.Button("Back to normal", board.Reset, 0); reset.Margin = new Thickness(0, 0, 8, 0); var all = SetTap.Button("All settings", delegate { f.Shut(); SettingsHub.Open("look", "Top bar"); }, 0); var keys = Ui.Row(reset, all); keys.HorizontalAlignment = HorizontalAlignment.Right; var top = new Grid { Margin = new Thickness(4, 0, 0, 10) }; top.Children.Add(Ui.T("Top bar and dock", 16, null, true)); top.Children.Add(keys);
            var rows = new StackPanel(); Action<UIElement> add = e => { if (rows.Children.Count > 0) rows.Children.Add(new Border { Height = 1, Background = SetPaint.Hair, Margin = new Thickness(16, 0, 16, 0) }); rows.Children.Add(e); };
            add(Slide("\uE90E", "Bar height", 26, 56, 1, k.BarHeight, v => (int)v + " px", v => { k.BarHeight = (int)v; if (!App.Preview) Bar.Resize(); }, save));
            add(Slide("\uE740", "Dock size", 28, 72, 1, k.DockIcon, v => (int)v + " px", v => { k.DockIcon = (int)v; Again(); }, save));
            add(Slide("\uE8A3", "Dock zoom", 1, 2, 0.05, k.DockZoom, v => Math.Round(v * 100) + "%", v => { k.DockZoom = Math.Round(v, 2); Again(); }, save));
            add(new SetLine("\uE7B3", "Hide the dock by itself", null, new SetToggle(() => k.DockAutoHide, v => { k.DockAutoHide = v; Again(); save(); })) { MinHeight = 42 });
            var body = Ui.Col(top, board, new Border { Child = rows, Background = SetPaint.Card, BorderBrush = SetPaint.Rim, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10) });
            f = new Flyout(b.M, "barset", body, W); int y = b.Under; if (above > 0) { body.Measure(new Size(W - 26, 2000)); y = Math.Max(b.Under, above - b.Px(body.DesiredSize.Height + 26 + 12)); } f.Drop(anchorX, y, true);
        }
        static SetLine Slide(string glyph, string name, double lo, double hi, double step, double v, Func<double, string> show, Action<double> set, Action done) { SetRail r; return new SetLine(glyph, name, null, SetPage.Rail(lo, hi, step, v, show, set, done, out r)) { MinHeight = 42 }; }
        static void Again() { if (!App.Preview && App.Tiler != null) App.Tiler.Soon(); }
        // The bar has been hidden: say how it comes back.
        public static void Gone() { if (App.Preview) return; Toast.Offer(new List<Note> { new Note { App = "Halo", Title = "The top bar is hidden", Text = "Right-click the desktop, then View and Top bar, brings it back. Win + I opens the settings.", At = DateTime.Now, Fresh = true } }); }
    }
}

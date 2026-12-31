using System; using System.Windows; using System.Windows.Controls; using System.Windows.Input; using System.Windows.Media; using System.Windows.Media.Animation;
namespace Halo
{
    // A key of the control panel: a round sign that fills with your colour when it is on, its name, and how it is now. A click switches, a right-click opens its settings.
    class RingKey : Border
    {
        readonly Border disc; readonly TextBlock sign, sub, name; readonly Func<bool> on; readonly SolidColorBrush fill = new SolidColorBrush(Color.FromArgb(34, 255, 255, 255)); public Func<string> Words;   // Words: what stands below, when that is more than On or Off
        // go: a click. more: a right-click, which always leads to the settings of this thing. small: the sign above the name
        public RingKey(string glyph, string title, string hint, Func<bool> state, Action go, Action more, bool small = false)
        {
            on = state; sign = Ui.I(glyph, small ? 15 : 15); sign.HorizontalAlignment = HorizontalAlignment.Center; sign.VerticalAlignment = VerticalAlignment.Center; double w = small ? 32 : 34; if (small) w = 28; disc = new Border { Width = w, Height = w, CornerRadius = new CornerRadius(w / 2), Background = fill, Child = sign, VerticalAlignment = VerticalAlignment.Center };
            name = Ui.T(title, small ? 11 : 13, null, !small); sub = Ui.T(hint ?? " ", 11.5, Ui.Dim, false); sub.TextTrimming = TextTrimming.CharacterEllipsis; FrameworkElement body;
            if (small) { disc.HorizontalAlignment = HorizontalAlignment.Center; name.HorizontalAlignment = HorizontalAlignment.Center; body = Ui.Col(disc, name.At(0, 3, 0, 0)); }
            else { var words = Ui.Col(name, sub.At(0, 1, 0, 0)); words.VerticalAlignment = VerticalAlignment.Center; var d = new DockPanel(); DockPanel.SetDock(disc, System.Windows.Controls.Dock.Left); d.Children.Add(disc); d.Children.Add(words.At(10, 0, 0, 0)); body = d; }
            var tap = new SetTap(body, delegate { go(); Draw(true); }, 1, 20) { Padding = small ? new Thickness(1, 4, 1, 4) : new Thickness(8, 6, 6, 6), CornerRadius = new CornerRadius(12) }; System.Windows.Automation.AutomationProperties.SetName(tap, title); tap.ToolTip = SetPaint.Tip(title + ". Click: on or off. Right-click: settings"); tap.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; if (more != null) more(); }; Child = tap; Draw(false); if (hint != null) Say(hint);
        }
        public void Say(string s) { sub.Text = string.IsNullOrEmpty(s) ? " " : s; }
        public void Draw(bool glide)
        {
            bool x = on != null && on(); Color a = Ui.Accent, to = x ? a : Color.FromArgb(34, 255, 255, 255); if (glide && Config.Now.AnimationMs > 0 && !App.Preview) fill.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(to, Ui.Ms(180))); else { fill.BeginAnimation(SolidColorBrush.ColorProperty, null); fill.Color = to; }
            sign.Foreground = x ? (Brush)SetPaint.Ink : Ui.White; if (Words != null) Say(Words()); else if (on != null) Say(x ? "On" : "Off");
        }
    }
    // A slim slider: its sign and its name, a thin line and the number. All in one row, or as a tile of half the width with the line below.
    class Lane2 : Grid
    {
        public readonly SetRail Rail; readonly Border sign; readonly TextBlock word, n;
        public Lane2(string title, string glyph, Brush ink, double at, Action<double> set)
        {
            n = Ui.T(Math.Round(at) + "%", 12.5, Ui.B(200, 255, 255, 255), false); n.TextAlignment = TextAlignment.Right; n.VerticalAlignment = VerticalAlignment.Center; var g = Ui.I(glyph, 13); g.VerticalAlignment = VerticalAlignment.Center; sign = new Border { Background = Ui.B(34, 255, 255, 255), Child = g, VerticalAlignment = VerticalAlignment.Center }; word = Ui.T(title, 12.5, null, true); word.VerticalAlignment = VerticalAlignment.Center; word.Margin = new Thickness(8, 0, 0, 0);
            Rail = new SetRail(0, 100, 1, at, set, null) { Cap = glyph, Fat = 10, Ink = ink, Height = 26, Label = v => n.Text = Math.Round(v) + "%" }; System.Windows.Automation.AutomationProperties.SetName(Rail, title); foreach (double w in new[] { 0.0, 0, 1, 0 }) ColumnDefinitions.Add(new ColumnDefinition { Width = w > 0 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto }); RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); foreach (UIElement e in new UIElement[] { sign, word, Rail, n }) Children.Add(e); SetColumn(word, 1); SetColumn(n, 3); ToolTip = SetPaint.Tip(title); Shape(false);
        }
        public void Shape(bool half) { double d = half ? 22 : 26; sign.Width = sign.Height = d; sign.CornerRadius = new CornerRadius(d / 2); word.Width = half ? double.NaN : 70; n.Width = half ? 38 : 42; SetRow(Rail, half ? 1 : 0); SetColumn(Rail, half ? 0 : 2); SetColumnSpan(Rail, half ? 4 : 1); Rail.Margin = half ? new Thickness(3, 0, 3, 0) : new Thickness(6, 0, 0, 0); Margin = half ? new Thickness(4, 0, 4, 0) : new Thickness(4, 3, 4, 3); }
    }
    static class QuickTiles
    {
        // A plate of the panel. All of them have the same soft corners.
        public static Border Plate(FrameworkElement e, double pad = 6) { return new Border { Child = e, Background = SetHalo.Glass, BorderBrush = SetHalo.Rim, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(18), Padding = new Thickness(pad) }; }
        // A thick slider with its sign inside, under its name.
        public static FrameworkElement Lane(string title, string glyph, double at, Action<double> set, out SetRail rail)
        {
            rail = new SetRail(0, 100, 1, at, set, null) { Cap = glyph, Height = 32 }; System.Windows.Automation.AutomationProperties.SetName(rail, title); return Plate(Ui.Col(Ui.T(title, 12.5, null, true).At(4, 0, 0, 7), rail), 12);
        }
        public static Lane2 Slim(string title, string glyph, Brush ink, double at, Action<double> set, out SetRail rail) { var l = new Lane2(title, glyph, ink, at, set); rail = l.Rail; return l; }
        public static Grid Two(FrameworkElement a, FrameworkElement b) { var g = new Grid { Margin = new Thickness(0, 0, 0, 10) }; g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) }); g.ColumnDefinitions.Add(new ColumnDefinition()); Grid.SetColumn(b, 2); g.Children.Add(a); g.Children.Add(b); return g; }
    }
}

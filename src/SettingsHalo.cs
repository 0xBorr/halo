using System; using System.Collections.Generic; using System.Linq; using System.Windows; using System.Windows.Controls; using System.Windows.Media; using System.Windows.Media.Animation; using System.Windows.Threading;
namespace Halo
{
    // What makes the settings Halo's: the ring around the sign of a page, light behind it in your own colour, and glass cards with a lit edge.
    static class SetHalo
    {
        static LinearGradientBrush Line(byte a, byte b, byte c) { var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) }; g.GradientStops.Add(new GradientStop(Color.FromArgb(a, 255, 255, 255), 0)); g.GradientStops.Add(new GradientStop(Color.FromArgb(b, 255, 255, 255), 0.45)); g.GradientStops.Add(new GradientStop(Color.FromArgb(c, 255, 255, 255), 1)); g.Freeze(); return g; }
        public static readonly Brush Glass = Line(30, 17, 13), Rim = Line(78, 26, 40);
        // The place where you are, lit from the left in the accent colour. Follows a new accent because it uses its brush.
        public static Brush Lit() { Color a = Ui.Accent; var g = new LinearGradientBrush { StartPoint = new Point(0, 0.5), EndPoint = new Point(1, 0.5) }; g.GradientStops.Add(new GradientStop(Color.FromArgb(92, a.R, a.G, a.B), 0)); g.GradientStops.Add(new GradientStop(Color.FromArgb(26, a.R, a.G, a.B), 1)); return g; }
        // The sign of a row: a dark drop of glass with a lit rim, tinted by your colour.
        static readonly Brush drop = Line(34, 12, 20);
        public static FrameworkElement Sign(string glyph) { var g = new Grid { Width = 32, Height = 32, VerticalAlignment = VerticalAlignment.Center }; g.Children.Add(new System.Windows.Shapes.Ellipse { Fill = drop, Stroke = Rim, StrokeThickness = 1 }); var i = SetPaint.Icon(glyph, 14.5, SetPaint.Accent); i.HorizontalAlignment = HorizontalAlignment.Center; i.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(i); return g; }
        // A heading: the spark of the ring, the words, and a line that fades away.
        public static FrameworkElement Heading(string s)
        {
            var d = new DockPanel { Margin = new Thickness(3, 20, 0, 9) }; var dot = new Grid { Width = 14, Height = 14, VerticalAlignment = VerticalAlignment.Center }; dot.Children.Add(new System.Windows.Shapes.Ellipse { Width = 12, Height = 12, Fill = SetPaint.Accent, Opacity = 0.28 }); dot.Children.Add(new System.Windows.Shapes.Ellipse { Width = 6, Height = 6, Fill = SetPaint.Accent }); DockPanel.SetDock(dot, System.Windows.Controls.Dock.Left); d.Children.Add(dot);
            var t = Ui.T(s, 14, null, true).At(8, 0, 12, 1); DockPanel.SetDock(t, System.Windows.Controls.Dock.Left); d.Children.Add(t); var fade = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) }; fade.GradientStops.Add(new GradientStop(Color.FromArgb(60, 255, 255, 255), 0)); fade.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 1)); d.Children.Add(new Border { Height = 1, Background = fade, VerticalAlignment = VerticalAlignment.Center }); return d;
        }
        // The top of the start page: Halo's ring, a greeting, and what is good to know right now.
        public static FrameworkElement Hero()
        {
            int h = DateTime.Now.Hour; string who = App.Preview ? "Sam" : Welcome.Name(), hi = (h < 6 ? "Good night" : h < 12 ? "Good morning" : h < 18 ? "Good afternoon" : "Good evening") + (string.IsNullOrEmpty(who) ? "" : ", " + who); var logo = new Logo(96); var t = Ui.T(hi, 26, null, true); t.FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI");
            Release.News n = Release.Known; string say = n != null && n.Number > Release.Number ? "Version " + n.Number + " of Halo is ready, under Updates" : "Halo " + Release.Number + (App.Preview || !Lite.On ? "" : ", light version"); var words = Ui.Col(t, Ui.T(say, 13.5, SetPaint.Quiet, false).At(0, 4, 0, 0)); words.VerticalAlignment = VerticalAlignment.Center;
            var row = new DockPanel(); DockPanel.SetDock(logo, System.Windows.Controls.Dock.Left); row.Children.Add(logo); row.Children.Add(words.At(16, 0, 0, 0)); Color a = Ui.Accent; var back = new RadialGradientBrush { Center = new Point(0.1, 0.5), GradientOrigin = new Point(0.1, 0.5), RadiusX = 0.7, RadiusY = 1.6 }; back.GradientStops.Add(new GradientStop(Color.FromArgb(70, a.R, a.G, a.B), 0)); back.GradientStops.Add(new GradientStop(Color.FromArgb(10, a.R, a.G, a.B), 1));
            return new Border { Child = row, Padding = new Thickness(18, 14, 18, 14), CornerRadius = new CornerRadius(20), Background = back, BorderBrush = Rim, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 0, 14) };
        }
        public static DockPanel Head(string glyph, UIElement words)
        {
            var d = new DockPanel(); if (!string.IsNullOrEmpty(glyph)) { var g = new Grid { Width = 54, Height = 54, Margin = new Thickness(0, 0, 15, 0), VerticalAlignment = VerticalAlignment.Center }; g.Children.Add(new SetRing()); var i = SetPaint.Icon(glyph, 20, Ui.White); i.HorizontalAlignment = HorizontalAlignment.Center; i.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(i); DockPanel.SetDock(g, System.Windows.Controls.Dock.Left); d.Children.Add(g); }
            var f = words as FrameworkElement; if (f != null) f.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(words); return d;
        }
    }
    // Halo's ring with its spark, small, around the sign of the page.
    class SetRing : FrameworkElement
    {
        public SetRing() { IsHitTestVisible = false; }
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, h = ActualHeight, r = Math.Min(w, h) / 2 - 3; if (r < 6) return; var c = new Point(w / 2, h / 2); Color a = Ui.Accent;
            var o = new RadialGradientBrush(); o.GradientStops.Add(new GradientStop(Color.FromArgb(70, a.R, a.G, a.B), 0)); o.GradientStops.Add(new GradientStop(Color.FromArgb(18, a.R, a.G, a.B), 1)); d.DrawEllipse(o, null, c, r, r);
            var g = new LinearGradientBrush { StartPoint = new Point(0.1, 0), EndPoint = new Point(0.9, 1) }; g.GradientStops.Add(new GradientStop(Color.FromArgb(240, 255, 255, 255), 0)); g.GradientStops.Add(new GradientStop(Color.FromArgb(220, a.R, a.G, a.B), 0.5)); g.GradientStops.Add(new GradientStop(Color.FromArgb(70, a.R, a.G, a.B), 1)); d.DrawEllipse(null, new Pen(g, 1.8), c, r, r);
            double k = -52 * Math.PI / 180; var p = new Point(c.X + r * Math.Cos(k), c.Y + r * Math.Sin(k)); d.DrawEllipse(Ui.B(70, 255, 255, 255), null, p, 4.6, 4.6); d.DrawEllipse(Brushes.White, null, p, 2.3, 2.3);
        }
    }
    // Soft light in the upper corner of the page. Drawn once, it does not move and costs nothing.
    class SetAura : FrameworkElement
    {
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, h = ActualHeight; if (w < 20) return; Color a = Ui.Accent; var b = new RadialGradientBrush { Center = new Point(0.12, 0), GradientOrigin = new Point(0.12, 0), RadiusX = 0.75, RadiusY = Math.Min(1, 420 / Math.Max(1, h)) };
            b.GradientStops.Add(new GradientStop(Color.FromArgb(46, a.R, a.G, a.B), 0)); b.GradientStops.Add(new GradientStop(Color.FromArgb(14, a.R, a.G, a.B), 0.5)); b.GradientStops.Add(new GradientStop(Color.FromArgb(0, a.R, a.G, a.B), 1)); d.DrawRoundedRectangle(b, null, new Rect(0, 0, w, h), 17, 17);
        }
    }
    // Examples of what you can look for, one after the other. Stops with the page.
    static class SetHints
    {
        internal static readonly string[] Words = { "Wi-Fi", "dock size", "dark mode", "night light", "add a printer", "lock screen", "volume", "battery", "fonts", "corners", "keyboard sounds", "startup apps", "mouse pointer", "storage", "updates", "style" };
        public static TextBlock Line(SetPage p, double size)
        {
            int n = App.Preview ? 0 : Environment.TickCount / 1000 % Words.Length; Func<string> say = () => "Search \u201C" + Words[n] + "\u201D"; var t = Ui.T(say(), size, Ui.B(205, 255, 255, 255), false); if (App.Preview) return t;
            var beat = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(3) }; beat.Tick += delegate
            {
                if (p.Dead) { beat.Stop(); return; } if (!t.IsVisible) return; n = (n + 1) % Words.Length; if (Config.Now.AnimationMs == 0) { t.Text = say(); return; }
                var gone = new DoubleAnimation(0, TimeSpan.FromMilliseconds(180)); gone.Completed += delegate { t.Text = say(); t.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(240))); }; t.BeginAnimation(UIElement.OpacityProperty, gone);
            }; beat.Start(); p.OnLeave(beat.Stop); return t;
        }
    }
}

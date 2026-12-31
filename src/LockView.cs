using System; using System.Collections.Generic; using System.Globalization; using System.Linq; using System.Windows; using System.Windows.Controls; using System.Windows.Input; using System.Windows.Media; using System.Windows.Media.Animation; using System.Windows.Media.Imaging; using System.Windows.Shapes; using Edge = System.Windows.Controls.Dock;
namespace Halo
{
    // One monitor of the living lock screen: the scene with the ring, the clock in it, the weather on the left, the music on the right, and how to go on below.
    class LockView
    {
        const double Cx = 960, Cy = 505, R = 430, CardWide = 380; public readonly Grid Root = new Grid { ClipToBounds = true }; readonly Image art = new Image(), plate = new Image(); readonly Path circle; readonly RotateTransform orbit = new RotateTransform(0, Cx, Cy); readonly ScaleTransform breathe = new ScaleTransform(1.02, 1.02, Cx, Cy); readonly TranslateTransform drift = new TranslateTransform(); readonly bool main, wide, sketch; readonly List<Ellipse> dots = new List<Ellipse>(); readonly Canvas orbiter = new Canvas();
        readonly TextBlock clock, date, hello, wx, status, hint, place, big, word; readonly Glyph sky, sky2; readonly FrameworkElement wxRow; readonly Border weather, song, charge; readonly StackPanel hours; readonly Image cover; readonly Border coverBox; readonly TextBlock title, artist, playing; readonly Border bar, done; readonly TextBlock chargeText; readonly Rectangle chargeFill; string shown = "", skies = ""; readonly HashSet<UIElement> held = new HashSet<UIElement>(); bool moving;
        public Track Fake; public int Power = -1;   // for pictures: a song and a battery that are not there

        static TextBlock Line(string s, double size, byte a, double top, FontWeight weight) { var t = new TextBlock { Text = s, FontSize = size, FontFamily = Ui.Font, FontWeight = weight, Foreground = Ui.B(a, 255, 255, 255), Width = 1920, TextAlignment = TextAlignment.Center }; Sharp(t); Canvas.SetTop(t, top); return t; }
        static void Sharp(UIElement t) { TextOptions.SetTextFormattingMode(t, TextFormattingMode.Ideal); TextOptions.SetTextRenderingMode(t, TextRenderingMode.Grayscale); }
        static Border Glass(UIElement c, double pad) { return new Border { Child = c, Padding = new Thickness(pad), CornerRadius = new CornerRadius(22), Background = Ui.B(96, 14, 16, 30), BorderBrush = Ui.B(40, 255, 255, 255), BorderThickness = new Thickness(1) }; }
        static Brush Night() { var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) }; foreach (var x in new[] { new { C = Color.FromRgb(10, 13, 30), At = 0.0 }, new { C = Color.FromRgb(34, 38, 74), At = 0.55 }, new { C = Color.FromRgb(92, 74, 110), At = 0.8 }, new { C = Color.FromRgb(14, 16, 32), At = 1.0 } }) g.GradientStops.Add(new GradientStop(x.C, x.At)); g.Freeze(); return g; }

        // picture and ground may be null: then the scene is only colour until Wear brings the small one.
        public LockView(BitmapSource picture, BitmapSource ground, double w, double h, bool primary)
        {
            main = primary; sketch = picture == null || ground == null; Root.Width = w; Root.Height = h; Root.Background = Night(); Root.FlowDirection = FlowDirection.LeftToRight;
            var stage = new Canvas { Width = 1920, Height = 1080 }; double k = Math.Max(w / 1920, h / 1080); var fit = new TransformGroup(); fit.Children.Add(new ScaleTransform(k, k)); fit.Children.Add(new TranslateTransform((w - 1920 * k) / 2, (h - 1080 * k) / 2)); stage.RenderTransform = fit; var hold = new Canvas(); hold.Children.Add(stage); Root.Children.Add(hold); double see = Math.Min(1920, w / k), left = 960 - see / 2, low = Math.Min(1080, 540 + h / 2 / k);
            var world = new Canvas { Width = 1920, Height = 1080, RenderTransform = breathe }; stage.Children.Add(world); plate.Source = ground; art.Source = picture; foreach (Image i in new[] { plate, art }) { i.Width = 1920; i.Height = 1080; i.Stretch = Stretch.Fill; RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.Linear); world.Children.Add(i); }
            circle = new Path { Data = new EllipseGeometry(new Point(Cx, Cy), R, R), StrokeThickness = 2.6, Stroke = Ring(), Visibility = sketch ? Visibility.Visible : Visibility.Collapsed }; circle.Data.Freeze(); world.Children.Add(circle);
            if (LockShow.Has("stars")) { var stars = new Canvas(); world.Children.Add(stars); var r = new Random(7); for (int i = 0; i < 30; i++) { double z = 1.2 + r.NextDouble() * 2.2; var d = new Ellipse { Width = z, Height = z, Fill = Ui.B(255, 226, 234, 255), Opacity = 0.15 + r.NextDouble() * 0.4 }; Canvas.SetLeft(d, r.NextDouble() * 1920); Canvas.SetTop(d, r.NextDouble() * 700); stars.Children.Add(d); dots.Add(d); } }
            if (LockShow.Has("light")) { orbiter.RenderTransform = orbit; world.Children.Add(orbiter); Comet(orbiter); } if (!main) return;

            double scale = Math.Min(1, see / 960); var words = new Canvas { Width = 1920, Height = 1080 }; var move = new TransformGroup(); move.Children.Add(new ScaleTransform(scale, scale, Cx, Cy)); move.Children.Add(drift); words.RenderTransform = move; stage.Children.Add(words);
            hello = Line("", 25, 215, 244, FontWeights.Normal); clock = Line("", 150, 255, 284, FontWeights.SemiBold); date = Line("", 27, 235, 476, FontWeights.SemiBold); foreach (UIElement e in new UIElement[] { hello, clock, date }) words.Children.Add(e); if (LockShow.Has("greeting")) hello.Text = HaloGlow.Stage.Hello(DateTime.Now.Hour) + ", " + Welcome.Name();
            double room = 960 - R - left - 64 - 40; wide = room >= 280; double card = Math.Min(CardWide, room);

            // the weather: beside the ring when there is room, else one line under the date
            sky = new Glyph("cloud", 32); wx = Ui.T("", 22, null, false); wx.Margin = new Thickness(12, 0, 0, 2); var pair = Ui.Row(sky, wx); pair.HorizontalAlignment = HorizontalAlignment.Center; var row = new Grid { Width = 1920, Opacity = 0 }; row.Children.Add(pair); Canvas.SetTop(row, 538); words.Children.Add(row); wxRow = row;
            place = Ui.T("", 14.5, Ui.B(175, 255, 255, 255), false); big = Ui.T("", 54, null, false); big.FontWeight = FontWeights.Light; word = Ui.T("", 17, Ui.B(225, 255, 255, 255), false); sky2 = new Glyph("cloud", 50); hours = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 18, 0, 0) };
            var temp = new DockPanel(); DockPanel.SetDock(sky2, Edge.Right); temp.Children.Add(sky2); temp.Children.Add(big); weather = Glass(Ui.Col(place, temp.At(0, 4, 0, 0), word.At(0, 2, 0, 0), hours), 24); weather.Width = card; weather.Opacity = 0; var side = new Grid { Width = card, Height = 600 }; weather.VerticalAlignment = VerticalAlignment.Center; side.Children.Add(weather); Canvas.SetLeft(side, left + 64); Canvas.SetTop(side, Cy - 300); if (wide) words.Children.Add(side);

            // the music, with buttons that never take the keyboard
            cover = new Image { Width = 84, Height = 84, Stretch = Stretch.UniformToFill, Clip = new RectangleGeometry(new Rect(0, 0, 84, 84), 13, 13) }; coverBox = new Border { Width = 84, Height = 84, CornerRadius = new CornerRadius(13), Background = Ui.B(40, 255, 255, 255), Child = cover, Margin = new Thickness(0, 0, 16, 0) }; title = Ui.T("", 18.5, null, true); artist = Ui.T("", 15, Ui.B(195, 255, 255, 255), false);
            double text = (wide ? card : 380) - 44 - 100; title.Width = artist.Width = Math.Max(90, text); var names = Ui.Col(title, artist.At(0, 4, 0, 0)); names.VerticalAlignment = VerticalAlignment.Center; done = new Border { Height = 3, CornerRadius = new CornerRadius(1.5), Background = Ui.B(225, 255, 255, 255), HorizontalAlignment = HorizontalAlignment.Left, Width = 0 }; bar = new Border { Height = 3, CornerRadius = new CornerRadius(1.5), Background = Ui.B(48, 255, 255, 255), Child = done, Margin = new Thickness(0, 18, 0, 0) };
            playing = Ui.I("\uE769", 19); var keys = Ui.Row(Key(Ui.I("\uE892", 17), "prev"), Key(playing, "play"), Key(Ui.I("\uE893", 17), "next")); keys.HorizontalAlignment = HorizontalAlignment.Center; keys.Margin = new Thickness(0, 10, 0, 0); song = Glass(Ui.Col(Ui.Row(coverBox, names), bar, keys), 22); song.Width = wide ? card : 380; song.Opacity = 0; song.IsHitTestVisible = false; held.Add(song);
            var side2 = new Grid { Width = song.Width, Height = 600 }; song.VerticalAlignment = wide ? VerticalAlignment.Center : VerticalAlignment.Top; side2.Children.Add(song); Canvas.SetLeft(side2, wide ? left + see - 64 - card : Cx - 190); Canvas.SetTop(side2, wide ? Cy - 300 : 598); words.Children.Add(side2);

            // the battery, and how to go on
            chargeFill = new Rectangle { RadiusX = 2, RadiusY = 2, Height = 9, Width = 1, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(2.5, 0, 0, 0) }; var cell = new Grid { Width = 29, Height = 14 }; cell.Children.Add(new Border { CornerRadius = new CornerRadius(4.5), BorderBrush = Ui.B(150, 255, 255, 255), BorderThickness = new Thickness(1.3) }); cell.Children.Add(chargeFill); chargeText = Ui.T("", 15.5, Ui.B(220, 255, 255, 255), false); charge = new Border { Child = Ui.Row(cell, new Border { Width = 2.5, Height = 5, CornerRadius = new CornerRadius(1), Background = Ui.B(150, 255, 255, 255), Margin = new Thickness(1.5, 0, 0, 0) }, chargeText.At(9, 0, 0, 1)), Visibility = Visibility.Collapsed, HorizontalAlignment = HorizontalAlignment.Right };
            double top = Math.Max(0, 540 - h / 2 / k); var corner = new Grid { Width = 300 }; corner.Children.Add(charge); Canvas.SetLeft(corner, left + see - 300 - 48); Canvas.SetTop(corner, top + 40); stage.Children.Add(corner);
            bool inside = low < 1040; hint = Line("Your PC is locked  \u00B7  Press any key or click to sign in", 23, 255, inside ? low - 100 : 988, FontWeights.SemiBold); stage.Children.Add(hint); status = Line("", 13.5, 140, low - 36, FontWeights.Normal); stage.Children.Add(status);
        }
        static Brush Ring() { var g = new LinearGradientBrush { StartPoint = new Point(0.1, 0), EndPoint = new Point(0.9, 1) }; g.GradientStops.Add(new GradientStop(Colors.White, 0)); g.GradientStops.Add(new GradientStop(Color.FromRgb(168, 196, 255), 0.45)); g.GradientStops.Add(new GradientStop(Color.FromRgb(255, 178, 140), 1)); g.Freeze(); return g; }
        // The light that runs around the ring, with its tail.
        static void Comet(Canvas ring)
        {
            const int bits = 20; for (int i = 0; i < bits; i++) { double a0 = -90 - i * 3.1, a1 = a0 - 3.4, s = 1 - i / (double)bits; var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(On(a0), false, false); c.ArcTo(On(a1), new Size(R, R), 0, false, SweepDirection.Counterclockwise, true, false); } g.Freeze(); ring.Children.Add(new Path { Data = g, Stroke = Ui.B((byte)(230 * s * s), 236, 242, 255), StrokeThickness = 1.5 + 2.5 * s }); }
            var glow = new RadialGradientBrush(); double[] q = { 255, 0.0, 210, 0.06, 90, 0.16, 26, 0.4, 0, 1.0 }; for (int i = 0; i < q.Length; i += 2) glow.GradientStops.Add(new GradientStop(Color.FromArgb((byte)q[i], 236, 242, 255), q[i + 1])); glow.Freeze(); var spark = new Ellipse { Width = 110, Height = 110, Fill = glow }; Canvas.SetLeft(spark, On(-90).X - 55); Canvas.SetTop(spark, On(-90).Y - 55); ring.Children.Add(spark);
        }
        static Point On(double deg) { double a = deg * Math.PI / 180; return new Point(Cx + R * Math.Cos(a), Cy + R * Math.Sin(a)); }
        Border Key(TextBlock icon, string what)
        {
            var bg = new SolidColorBrush(Color.FromArgb(1, 255, 255, 255)); var b = new Border { Child = icon, Width = 52, Height = 46, CornerRadius = new CornerRadius(23), Background = bg, Margin = new Thickness(5, 0, 5, 0), Focusable = false }; b.MouseEnter += delegate { bg.Color = Color.FromArgb(44, 255, 255, 255); }; b.MouseLeave += delegate { bg.Color = Color.FromArgb(1, 255, 255, 255); };
            b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Media.Do(what); }; return b;
        }
        // Is this a piece that has a use of its own? Everywhere else a click means: go on.
        public bool Holds(DependencyObject o) { while (o != null) { var u = o as UIElement; if (u != null && held.Contains(u)) return u.IsHitTestVisible; o = o is Visual ? VisualTreeHelper.GetParent(o) : LogicalTreeHelper.GetParent(o); } return false; }

        public void Wear(BitmapSource small) { plate.Source = small; if (App.Preview || Config.Now.AnimationMs == 0) return; plate.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, Ui.Ms(900))); }
        static DoubleAnimation Sway(double a, double b, double sec, double wait) { return new DoubleAnimation(a, b, new Duration(TimeSpan.FromSeconds(sec))) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, BeginTime = TimeSpan.FromSeconds(wait), EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } }; }
        public void Begin() { Root.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, Ui.Ms(700)) { EasingFunction = new CubicEase() }); Move(true); }
        // Everything that keeps moving. Off costs nothing: the picture stands still, only the clock changes. A PC that draws with its processor never starts it.
        public void Move(bool on)
        {
            if (on && (moving || Config.Now.AnimationMs == 0 || RenderCapability.Tier >> 16 < 1)) return; moving = on; Action<Animatable, DependencyProperty, AnimationTimeline> run = (o, p, a) => o.BeginAnimation(p, on ? a : null); Action<UIElement, AnimationTimeline> fade = (e, a) => e.BeginAnimation(UIElement.OpacityProperty, on ? a : null);
            bool strong = RenderCapability.Tier >> 16 >= 2; if (!sketch) fade(art, Slow(Sway(1, 0.66, 7, 0), 15)); if (strong) foreach (DependencyProperty p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) run(breathe, p, Slow(Sway(1.02, 1.045, 28, 0), 24));
            run(orbit, RotateTransform.AngleProperty, new DoubleAnimation(0, 360, new Duration(TimeSpan.FromSeconds(30))) { RepeatBehavior = RepeatBehavior.Forever }); run(drift, TranslateTransform.YProperty, Slow(Sway(-6, 6, 40, 0), 10)); var r = new Random(3); foreach (Ellipse d in dots) fade(d, Slow(Sway(d.Opacity, 0.05, 2.5 + r.NextDouble() * 4, r.NextDouble() * 3), 12)); if (hint != null) fade(hint, Slow(Sway(0.8, 0.42, 2.6, 2), 15));
        }
        static AnimationTimeline Slow(DoubleAnimation a, int pace) { Timeline.SetDesiredFrameRate(a, pace); return a; }
        static void Fade(UIElement e, double to) { e.IsHitTestVisible = to > 0; if (App.Preview || Config.Now.AnimationMs == 0) { e.Opacity = to; return; } e.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(to, Ui.Ms(600)) { EasingFunction = new CubicEase() }); }
        static string Deg(double t) { return Math.Round(t).ToString("0", CultureInfo.InvariantCulture).Replace("-0", "0").Replace("-", "\u2212") + "\u00B0"; }

        public void Tick(int n)
        {
            if (!main) return; DateTime t = DateTime.Now; string s = t.ToString(LockShow.Has("seconds") ? "T" : "t", CultureInfo.CurrentCulture); if (clock.Text != s) { clock.Text = s; clock.FontSize = s.Length > 8 ? 104 : s.Length > 5 ? 128 : 150; Canvas.SetTop(clock, s.Length > 8 ? 318 : s.Length > 5 ? 301 : 284); } s = t.ToString("dddd, d MMMM", CultureInfo.InvariantCulture); if (date.Text != s) date.Text = s;
            if (n % 4 != 0 && n > 0) { Song(); return; } Sky(); Song(); Charge();
            if (LockShow.Has("status")) { int p; string ram = Stats.Ram(out p); int q = Stats.Cpu(); status.Text = (n == 0 ? "" : "Processor " + q + "%     ") + "Memory " + ram + "     " + Os.Full; }
        }
        void Sky()
        {
            bool now = LockShow.Has("weather"), next = LockShow.Has("hours"); if (Weather.Text == "" || !now && !next) return; SkyData d = App.Preview ? Forecast.Sky : Forecast.SkyHere; bool card = wide && d != null && !double.IsNaN(d.Temp); string key = Weather.Text + card + (d == null ? "" : d.Taken.Ticks + "." + d.Local.Hour); if (key == skies) return; skies = key;
            if (now) { wx.Text = Weather.Text; sky.Kind = Glyph.Sky(); } Fade(wxRow, now && !card ? 1 : 0); if (!wide) return; if (!card) { Fade(weather, 0); return; }
            place.Text = Config.Now.City; big.Text = Deg(d.Temp); word.Text = Forecast.Words(d.Code); sky2.Kind = Forecast.Icon(d.Code, d.Day); hours.Children.Clear(); hours.Visibility = next ? Visibility.Visible : Visibility.Collapsed; if (next) { double w = (weather.Width - 50) / 5; foreach (SkyHour h in Forecast.Next(d).Skip(1).Take(5)) hours.Children.Add(Hour(h, w)); } Fade(weather, 1);
        }
        static FrameworkElement Hour(SkyHour h, double w) { TextBlock a = Ui.T(h.T.ToString(CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern.Contains("H") ? "HH:mm" : "h tt", CultureInfo.InvariantCulture), 13, Ui.B(165, 255, 255, 255), false), b = Ui.T(Deg(h.Temp), 16.5, null, false); a.HorizontalAlignment = b.HorizontalAlignment = HorizontalAlignment.Center; var c = Ui.Col(a, new Glyph(Forecast.Icon(h.Code, h.Day), 25).At(0, 9, 0, 8), b); c.Width = w; return c; }
        void Song()
        {
            Track m = Fake ?? (LockShow.Has("music") ? Media.Now : null); string key = m == null ? "" : m.Title + "|" + m.Artist + "|" + m.Playing + (m.Art != null); if (key != shown)
            {
                bool was = shown != ""; shown = key; if (key == "" || !m.Playing && !was) { if (was) Fade(song, 0); if (!was) shown = ""; return; }   // a paused song only stays when it was playing here
                title.Text = m.Title; artist.Text = m.Artist; cover.Source = m.Art ?? m.Small; coverBox.Visibility = cover.Source == null ? Visibility.Collapsed : Visibility.Visible; playing.Text = m.Playing ? "\uE769" : "\uE768"; Fade(song, 1);
            }
            if (shown == "" || m == null) return; bar.Visibility = m.Duration > 0 ? Visibility.Visible : Visibility.Collapsed; if (m.Duration > 0) { double w = Math.Round((song.Width - 46) * Ui.Clamp(m.Position / m.Duration, 0, 1)); if (done.Width != w) done.Width = w; }
        }
        void Charge()
        {
            int p; bool on = false; if (Power >= 0) p = Power; else if (!LockShow.Has("battery") || !HaloGlow.Stage.Power(out p, out on)) { charge.Visibility = Visibility.Collapsed; return; } charge.Visibility = Visibility.Visible; string s = p + "%" + (on ? "  charging" : ""); if (chargeText.Text == s) return; chargeText.Text = s; chargeFill.Width = Math.Max(2, 24 * p / 100.0); chargeFill.Fill = on ? Ui.B(255, 143, 227, 169) : p <= 15 ? Ui.B(255, 255, 138, 128) : Ui.B(230, 255, 255, 255);
        }

        internal static Track Song_() { return new Track { Title = "Slow light", Artist = "The Example Band", Playing = true, Duration = 240, Base = 90, Stamp = System.Diagnostics.Stopwatch.GetTimestamp() }; }
        internal static SkyData Sample() { var d = new SkyData { Taken = Forecast.Utc, Temp = 12, Code = 2, Day = true, Offset = 0 }; DateTime n = d.Local; int[] c = { 2, 3, 61, 63, 2, 0, 0 }; for (int i = 0; i < 7; i++) d.Hours.Add(new SkyHour { T = n.Date.AddHours(n.Hour + i), Temp = 12 - i, Code = c[i], Day = i < 3 }); return d; }
    }
}

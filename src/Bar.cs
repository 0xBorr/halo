using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Halo
{
    // The small line icons of the bar and its panels: one family on a 16 grid, one stroke, round ends.
    // A shape has a bright and a faint part, so a level (volume, wifi) changes without the icon changing its size.
    public class Glyph : FrameworkElement
    {
        string kind; readonly double size;
        public Glyph(string k, double s) { kind = k; size = s; Width = Height = s; HorizontalAlignment = HorizontalAlignment.Center; VerticalAlignment = VerticalAlignment.Center; IsHitTestVisible = false; }
        public string Kind { get { return kind; } set { if (kind == value) return; kind = value; InvalidateVisual(); } }
        protected override void OnRender(DrawingContext d)
        {
            Geometry[] g = Shape(kind); if (g == null) return; d.PushTransform(new ScaleTransform(size / 16, size / 16));
            if (g[1] != null) d.DrawGeometry(null, faint, g[1]); if (g[0] != null) d.DrawGeometry(null, line, g[0]); if (g[2] != null) d.DrawGeometry(Ui.White, null, g[2]); d.Pop();
        }

        static readonly Pen line = Make(235), faint = Make(80);
        static Pen Make(byte a) { var p = new Pen(Ui.B(a, 255, 255, 255), 1.25) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; p.Freeze(); return p; }
        static readonly Dictionary<string, Geometry[]> made = new Dictionary<string, Geometry[]>();
        const string Speaker = "M2.9,6 H4.6 L7.9,3.3 V12.7 L4.6,10 H2.9 A0.9,0.9 0 0 1 2,9.1 V6.9 A0.9,0.9 0 0 1 2.9,6 Z ", Near = "M10.3,6.1 A2.7,2.7 0 0 1 10.3,9.9 ", Far = "M12.2,4.2 A5.4,5.4 0 0 1 12.2,11.8 ",
            Arcs = "M5.7,9.7 A3.25,3.25 0 0 1 10.3,9.7 M3.6,7.3 A6.2,6.2 0 0 1 12.4,7.3 M1.5,4.9 A9.2,9.2 0 0 1 14.5,4.9 ", Cloud = "M4.6,11.6 A2.6,2.6 0 0 1 4.5,6.4 A3.6,3.6 0 0 1 11.3,5.9 A2.9,2.9 0 0 1 11.6,11.6 Z ", Up = "M4.6,9.4 A2.6,2.6 0 0 1 4.5,4.2 A3.6,3.6 0 0 1 11.3,3.7 A2.9,2.9 0 0 1 11.6,9.4 Z ";
        const string Dot = "M8,11.1 A1.05,1.05 0 1 1 7.99,11.1 Z", Globe = "M8,2.2 A5.8,5.8 0 1 1 7.99,2.2 Z M8,2.2 A2.7,5.8 0 1 1 7.99,2.2 Z M2.2,8 H13.8 ";
        // bright lines | faint lines | filled
        static string Path(string k)
        {
            switch (k)
            {
                case "vol2": return Speaker + Near + Far + "||";
                case "vol1": return Speaker + Near + "|" + Far + "|";
                case "vol0": return Speaker + "|" + Near + Far + "|";
                case "mute": return Speaker + "M10.6,6.1 L14.2,9.9 M14.2,6.1 L10.6,9.9||";
                case "wifi": return Arcs + "||" + Dot;
                case "wifi2": return Arcs.Substring(0, Arcs.LastIndexOf('M')) + "|" + Arcs.Substring(Arcs.LastIndexOf('M')) + "|" + Dot;   // the signal of a network in a list
                case "wifi1": return Arcs.Substring(0, Arcs.IndexOf('M', 1)) + "|" + Arcs.Substring(Arcs.IndexOf('M', 1)) + "|" + Dot;
                case "wired": return Globe + "||";
                case "offline": return "M10.7,10.7 L14,14 M14,10.7 L10.7,14|" + Globe + "|";
                case "layout": return "M4.4,2.5 H11.6 A2,2 0 0 1 13.6,4.5 V11.5 A2,2 0 0 1 11.6,13.5 H4.4 A2,2 0 0 1 2.4,11.5 V4.5 A2,2 0 0 1 4.4,2.5 Z M8.4,2.5 V13.5 M8.4,8 H13.6||";
                case "tray": return "M3.6,2.4 H5.8 A1.2,1.2 0 0 1 7,3.6 V5.8 A1.2,1.2 0 0 1 5.8,7 H3.6 A1.2,1.2 0 0 1 2.4,5.8 V3.6 A1.2,1.2 0 0 1 3.6,2.4 Z M10.2,2.4 H12.4 A1.2,1.2 0 0 1 13.6,3.6 V5.8 A1.2,1.2 0 0 1 12.4,7 H10.2 A1.2,1.2 0 0 1 9,5.8 V3.6 A1.2,1.2 0 0 1 10.2,2.4 Z M3.6,9 H5.8 A1.2,1.2 0 0 1 7,10.2 V12.4 A1.2,1.2 0 0 1 5.8,13.6 H3.6 A1.2,1.2 0 0 1 2.4,12.4 V10.2 A1.2,1.2 0 0 1 3.6,9 Z M11.3,8.9 A2.4,2.4 0 1 1 11.29,8.9 Z||";   // three apps and Halo's ring
                case "gear": return Gear() + "||";
                case "sun": return "M8,5.1 A2.9,2.9 0 1 1 7.99,5.1 Z M8,1.8 V2.5 M8,13.5 V14.2 M1.8,8 H2.5 M13.5,8 H14.2 M3.6,3.6 L4.1,4.1 M11.9,11.9 L12.4,12.4 M3.6,12.4 L4.1,11.9 M11.9,4.1 L12.4,3.6||";
                case "moon": return "M13.2,9.6 A5.6,5.6 0 1 1 6.4,2.8 A4.6,4.6 0 0 0 13.2,9.6 Z||";
                case "partly": return "M5.2,13 A2.4,2.4 0 0 1 5.1,8.2 A3.3,3.3 0 0 1 11.3,7.8 A2.65,2.65 0 0 1 11.6,13 Z M3,6.7 A3,3 0 0 1 8.4,4.2 M5.5,1.4 V1.9 M1.4,2.9 L1.9,3.2 M9.3,2.4 L9,2.8||";
                case "cloud": return Cloud + "||";
                case "rain": return Up + "M5.4,11.8 L4.9,13.4 M8.3,11.8 L7.8,13.4 M11.2,11.8 L10.7,13.4||";
                case "snow": return Up + "||M5.2,11.7 A0.8,0.8 0 1 1 5.19,11.7 Z M8.1,12.7 A0.8,0.8 0 1 1 8.09,12.7 Z M11,11.7 A0.8,0.8 0 1 1 10.99,11.7 Z";
                case "storm": return Up + "M8.9,8.2 L7,11.4 H9.2 L7.6,14||";
                case "fog": return "M4.6,8.6 A2.6,2.6 0 0 1 4.5,4.2 A3.6,3.6 0 0 1 11.3,3.7 A2.6,2.6 0 0 1 11.9,8.6 M3,11 H13 M5,13.4 H11||";
            }
            return null;
        }
        static string F(double v) { return v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture); }
        static string Gear()
        {
            var s = new StringBuilder(); double[] at = { -13.5, -9, 9, 13.5 }, far = { 4.75, 6.3, 6.3, 4.75 };
            for (int i = 0; i < 8; i++) for (int j = 0; j < 4; j++) { double a = (i * 45 + at[j]) * Math.PI / 180, r = far[j]; s.Append(i + j == 0 ? "M" : "L").Append(F(8 + r * Math.Sin(a))).Append(',').Append(F(8 - r * Math.Cos(a))).Append(' '); }
            return s + "Z M8,5.9 A2.1,2.1 0 1 1 7.99,5.9 Z";
        }
        static Geometry[] Shape(string k)
        {
            Geometry[] g; if (made.TryGetValue(k, out g)) return g; string p = Path(k);
            if (p != null) g = p.Split('|').Select(x => { if (x.Trim() == "") return null; var y = Geometry.Parse(x); y.Freeze(); return y; }).ToArray(); made[k] = g; return g;
        }

        public static string Sound(double percent, bool muted) { return muted ? "mute" : percent < 0.5 ? "vol0" : percent < 50 ? "vol1" : "vol2"; }
        // The picture that goes with Weather.Text ("12° Cloudy").
        public static string Sky() { return Sky(Weather.Text); }
        public static string Sky(string text)
        {
            string s = text.ToLowerInvariant();
            return s.Contains("thunder") ? "storm" : s.Contains("snow") ? "snow" : s.Contains("rain") || s.Contains("drizzle") || s.Contains("shower") ? "rain" : s.Contains("fog") ? "fog" : s.Contains("clear") ? (Daylight() ? "sun" : "moon") : s.Contains("partly") && Daylight() ? "partly" : "cloud";
        }
        static bool Daylight()   // is the sun up in the weather city?
        {
            DateTime u = DateTime.UtcNow; double r = Math.PI / 180, tilt = -23.44 * r * Math.Cos(2 * Math.PI * (u.DayOfYear + 10) / 365.25), hour = (u.TimeOfDay.TotalHours - 12 + Config.Now.Lon / 15) * 15 * r, lat = Config.Now.Lat * r;
            return Math.Sin(lat) * Math.Sin(tilt) + Math.Cos(lat) * Math.Cos(tilt) * Math.Cos(hour) > -0.014;
        }
    }

    // The workspaces: small dots, larger when something is open there, and a pill on the current one. The pill's front runs ahead of its tail, and the dots make room.
    class Spaces : FrameworkElement
    {
        const double Pill = 20, Pad = 9; readonly bool figures = Feel.Numbers; readonly double Dot = Feel.Numbers ? 20 : 6, Pitch = Feel.Numbers ? 24 : 15; Geometry[] signs; readonly int n; readonly DrawingVisual ink = new DrawingVisual(); readonly Spring[] move, used, hot; readonly bool[] full; Spring l, r; int cur = -1, over = -1; double lw = 30, rw = 30; bool run; TimeSpan last; readonly Brush pill;
        static readonly Brush[] shade = Enumerable.Range(0, 32).Select(i => Ui.B((byte)(i * 255 / 31), 255, 255, 255)).ToArray();
        public event Action<int> Pick;
        public Spaces(int count)
        {
            n = count; move = new Spring[n]; used = new Spring[n]; hot = new Spring[n]; full = new bool[n]; pill = Ui.AccentB; pill.Freeze(); Width = Pad * 2 + (n - 1) * Pitch + Pill; AddVisualChild(ink);
            MouseMove += delegate(object s, MouseEventArgs e) { Over(At(e.GetPosition(this).X)); }; MouseLeave += delegate { Over(-1); };
            MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; int i = At(e.GetPosition(this).X); if (i >= 0 && Pick != null) Pick(i + 1); };
        }
        protected override int VisualChildrenCount { get { return 1; } }
        protected override Visual GetVisualChild(int i) { return ink; }
        protected override void OnRender(DrawingContext d) { d.DrawRectangle(Ui.Clear, null, new Rect(0, 0, ActualWidth, ActualHeight)); Paint(); }   // the whole height is clickable
        double Rest(int i) { return Pad + i * Pitch + (i > cur ? Pill - Dot : 0) + (i == cur ? Pill : Dot) / 2; }
        int At(double x) { int b = -1; double best = 1e9; for (int i = 0; i < n; i++) { double d = Math.Abs(x - Rest(i)); if (d < best) { best = d; b = i; } } return b; }
        void Over(int i) { if (over == i) return; over = i; Go(); }
        public void Show(int current, Func<int, bool> open)
        {
            bool diff = false; for (int i = 0; i < n; i++) { bool o = open(i + 1); if (o != full[i]) { full[i] = o; diff = true; } } int c = current - 1; if (c == cur && !diff) return;
            bool first = cur < 0; if (c != cur) { lw = c > cur ? 17 : 32; rw = c > cur ? 32 : 17; cur = c; }
            if (first || Config.Now.AnimationMs == 0 || App.Preview) { l.X = Pad + cur * Pitch; r.X = l.X + Pill; for (int i = 0; i < n; i++) { move[i].X = i > cur ? 1 : 0; used[i].X = full[i] ? 1 : 0; } Paint(); } else Go();
        }
        void Go()
        {
            if (run || App.Preview) return; if (Config.Now.AnimationMs == 0) { for (int i = 0; i < n; i++) hot[i].X = i == over && i != cur ? 1 : 0; Paint(); return; } run = true; last = TimeSpan.MinValue; Pulse.Tick += Frame;
        }
        public void Stop() { if (!run) return; run = false; Pulse.Tick -= Frame; }
        void Frame(object s, EventArgs e)
        {
            TimeSpan t = TimeSpan.FromSeconds(Pulse.Seconds); if (t == last) return; double dt = last == TimeSpan.MinValue ? 0.006 : Ui.Clamp((t - last).TotalSeconds, 0.0005, 0.05); last = t; bool on = false;
            on |= l.Go(Pad + cur * Pitch, lw, 1, dt, 0.05); on |= r.Go(Pad + cur * Pitch + Pill, rw, 1, dt, 0.05);
            for (int i = 0; i < n; i++) { on |= move[i].Go(i > cur ? 1 : 0, 24, 1, dt, 0.005); on |= used[i].Go(full[i] ? 1 : 0, 22, 1, dt, 0.01); on |= hot[i].Go(i == over && i != cur ? 1 : 0, 30, 1, dt, 0.01); }
            Paint(); if (!on) Stop();
        }
        // Numbers instead of dots: the one you are on has a tile in the accent colour that glides along.
        void Figures(double y)
        {
            if (signs == null) signs = Enumerable.Range(1, n).Select(i => { var f = new FormattedText(i.ToString(), System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(Feel.BarFont, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 12.5, Brushes.White); Geometry g = f.BuildGeometry(new Point()); Rect b = g.Bounds; g = g.Clone(); g.Transform = new TranslateTransform(-b.X - b.Width / 2, -b.Y - b.Height / 2); g.Freeze(); return g; }).ToArray();
            using (DrawingContext d = ink.RenderOpen())
            {
                for (int i = 0; i < n; i++) if (hot[i].X > 0.02) d.DrawRoundedRectangle(shade[(int)(4 * hot[i].X)], null, new Rect(Pad + i * Pitch, y - 10, Pill, 20), 5, 5); d.DrawRoundedRectangle(pill, null, new Rect(l.X, y - 10, Math.Max(4, r.X - l.X), 20), 5, 5);
                for (int i = 0; i < n; i++) { double x = Pad + i * Pitch + Pill / 2; bool on = x > l.X && x < r.X; d.PushTransform(new TranslateTransform(x, y)); d.DrawGeometry(on ? SetPaint.Ink : shade[(int)(Ui.Clamp(0.42 + 0.5 * used[i].X + 0.2 * hot[i].X, 0, 1) * 31)], null, signs[i]); d.Pop(); }
            }
        }
        void Paint()
        {
            if (cur < 0) return; double y = Math.Round(ActualHeight / 2 * 2) / 2; if (figures) { Figures(y); return; }
            using (DrawingContext d = ink.RenderOpen())
            {
                for (int i = 0; i < n; i++)
                {
                    double x = Pad + i * Pitch + Dot / 2 + move[i].X * (Pill - Dot), q = 2 + used[i].X + 0.8 * hot[i].X, a = 0.34 + 0.5 * used[i].X + 0.16 * hot[i].X; if (x + q < r.X && x - q > l.X) continue;
                    d.DrawEllipse(shade[(int)(Ui.Clamp(a, 0, 1) * 31 + 0.5)], null, new Point(x, y), q, q);
                }
                d.DrawRoundedRectangle(pill, null, new Rect(l.X, y - Dot / 2, Math.Max(Dot, r.X - l.X), Dot), Dot / 2, Dot / 2);
            }
        }
    }

    // The active app: icon and name. A new one comes up while the old one fades.
    class ActiveApp : Grid
    {
        class Face { public Image Pic; public TextBlock Name; public StackPanel Row; public TranslateTransform At = new TranslateTransform(); }
        readonly Face[] face = new Face[2]; int now; string shown; readonly double scale;
        public ActiveApp(double most, double s)
        {
            scale = s; IsHitTestVisible = false; VerticalAlignment = VerticalAlignment.Center;
            for (int i = 0; i < 2; i++) { var f = face[i] = new Face { Pic = new Image { Width = 17, Height = 17, Margin = new Thickness(0, 0, 8, 0) }, Name = Ui.T("", 13, null, true).At(0, 0, 0, 2) }; RenderOptions.SetBitmapScalingMode(f.Pic, BitmapScalingMode.HighQuality); f.Name.MaxWidth = most; f.Row = Ui.Row(f.Pic, f.Name); f.Row.HorizontalAlignment = HorizontalAlignment.Left; f.Row.RenderTransform = f.At; f.Row.Opacity = 0; Children.Add(f.Row); }
        }
        public void Set(Win w)
        {
            string name = w == null ? "Desktop" : Bar.Name(w), k = w == null ? "" : w.Key + "|" + name; if (k == shown) return; bool first = shown == null; shown = k; Face old = face[now], f = face[now = 1 - now];
            f.Name.Text = name; f.Name.Foreground = w == null ? Ui.Dim : Ui.White; f.Pic.Source = null; f.Pic.Visibility = w == null ? Visibility.Collapsed : Visibility.Visible;
            if (w != null)
            {
                int px = (int)Math.Ceiling(17 * scale * 2); if (App.Preview) f.Pic.Source = Icons.Pixels(w.Aumid, w.Path, "", name, px);
                else { ImageSource s = Icons.Later(w.Aumid, w.Path, "", name, px, p => { if (shown != k) return; f.Pic.Source = p; Ui.Fade(f.Pic, 0, 1, 0, 160); }); if (s != null) f.Pic.Source = s; }
            }
            old.Row.Opacity = 0; f.Row.Opacity = 1; if (first || Config.Now.AnimationMs == 0 || App.Preview) return;
            Ui.Fade(old.Row, 1, 0, 0, 130); Ui.Fade(f.Row, 0, 1, 50, 200); f.At.BeginAnimation(TranslateTransform.XProperty, Ui.From(-7, 0, 50, 280));
        }
    }

    // The strip at the top. Without a window gap it lies flush against the screen edges and the windows; with a gap it floats.
    public class Bar : GlassWindow
    {
        readonly ActiveApp app; readonly TextBlock vol, weather; readonly Glyph volIcon, net, sky; readonly Spaces spaces; readonly Border weatherBox, frame; readonly Island island; readonly Bell bell; bool appbar, flush; uint msg; readonly bool full;
        public Bar(Mon m) : base(m)
        {
            full = m.Full.W >= 1500; FontFamily = Feel.BarFont; Tiler t = App.Tiler; flush = Config.Now.Gap == 0; Radius = flush ? 0 : 8;
            var mark = new Logo(20); var turn = new RotateTransform(); mark.RenderTransform = turn; mark.RenderTransformOrigin = new Point(0.5, 0.5);
            var home = Cell(mark, delegate { Panels.Home(this); }, null); home.MouseEnter += delegate { Turn(turn, 90); }; home.MouseLeave += delegate { Turn(turn, 0); };
            spaces = new Spaces(Rooms.Count) { ToolTip = "Workspaces: Win+1 to 9" }; spaces.Pick += n => t.Go(M, n, true);
            spaces.MouseWheel += delegate(object s, MouseWheelEventArgs e) { int c = t.Current(M) - Math.Sign(e.Delta); if (c >= 1 && c <= Rooms.Count) t.Go(M, c, true); };
            app = new ActiveApp(full ? 260 : 150, m.Scale) { Margin = new Thickness(9, 0, 0, 0) };
            leftSide = Side(HorizontalAlignment.Left, home);

            island = new Island(this);

            Func<FrameworkElement, int> mid = e => (int)e.PointToScreen(new Point(e.ActualWidth / 2, 0)).X;
            sky = new Glyph("cloud", 16); weather = Ui.T("", 12.5, null, false); weatherBox = Cell(Ui.Row(sky, weather.At(6, 0, 0, 0)), delegate { Forecast.Toggle(this, mid(weatherBox)); }, "Weather");
            Border grid = null; grid = Cell(new Glyph("layout", 16), delegate { LayoutPanel.Toggle(this, mid(grid)); }, "Window layout");
            Border tray = null; tray = Cell(new Glyph("tray", 16), delegate { TrayPanel.Toggle(this, mid(tray)); }, "Background apps");
            volIcon = new Glyph("vol2", 16); vol = Ui.T("", 12.5, null, false); vol.Width = 32; Border volBox = null; volBox = Cell(Ui.Row(volIcon, vol.At(6, 0, 0, 0)), delegate { AudioPanel.Toggle(this, mid(volBox)); }, "Sound and microphone (scroll: volume, right-click: mute)");
            volBox.MouseWheel += delegate(object s, MouseWheelEventArgs e)
            {
                int d = e.Delta > 0 ? 2 : -2; AudioLevel l = Audio.Level(false); if (l.Has) Audio.SetVolume(false, Math.Round(l.Percent) + d); else { int v = Volume.Get(); Volume.Set((v < 0 ? 0 : v) + d); } Tick();
            };
            volBox.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; AudioLevel l = Audio.Level(false); if (l.Has) Audio.SetMute(false, !l.Muted); else Volume.Mute(); Tick(); };
            net = new Glyph("wired", 16); Border netBox = null; netBox = Cell(net, delegate { NetPanel.Toggle(this, mid(netBox)); }, "Network");
            Border gear = null; gear = Cell(NewTag.Dot(new Glyph("gear", 16)), delegate { QuickSettings.Toggle(this, mid(gear)); }, "Settings (right-click: all settings)"); gear.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; SettingsHub.Open(""); };
            bell = new Bell(this);
            rightSide = Side(HorizontalAlignment.Right); grid.At(8, 0, 0, 0); volBox.At(8, 0, 0, 0); chosen = new Dictionary<string, FrameworkElement> { { "spaces", spaces }, { "title", app }, { "weather", weatherBox }, { "layout", grid }, { "tray", tray }, { "sound", volBox }, { "network", netBox }, { "gear", gear }, { "bell", bell } }; cells = new BarCells(this, Cell); foreach (var x in cells.All) { x.Value.Margin = new Thickness(8, 0, 0, 0); chosen[x.Key] = x.Value; } Pieces(); Lay();

            var g = new Grid(); g.Background = Ui.Clear; g.Children.Add(leftSide); g.Children.Add(rightSide); g.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e) { if (!e.Handled) { e.Handled = true; Show(e); } }; g.Children.Add(island);
            frame = new Border { Child = g, BorderBrush = Ui.Line }; Content = frame; Shape();
            t.Changed += Refresh; t.FocusChanged += Refresh; Media.Changed += Song; Weather.Changed += Wx; Audio.LevelChanged += Tick; Linked += Link; Sized += Again; Wx();
        }
        void Show(MouseButtonEventArgs e) { BarPanel.Toggle(this, (int)PointToScreen(e.GetPosition(this)).X, 0); }
        static event Action Sized; public static void Resize() { if (Sized != null) Sized(); } void Again() { if (H != IntPtr.Zero) Dock(); }   // the height was changed: the bar and its strip of the screen follow
        readonly BarCells cells; readonly Dictionary<string, FrameworkElement> chosen; void Pieces() { foreach (var x in chosen) x.Value.Visibility = BarBits.On(x.Key) && BarCells.Fits(x.Key) && (x.Key != "weather" || full && Parts.On("sky")) ? Visibility.Visible : Visibility.Collapsed; }
        readonly StackPanel leftSide, rightSide; string laid;
        // The order comes from the settings. What changes place glides to it.
        void Lay()
        {
            PlaceSet p = Config.Now.Places.Clean(); string now = string.Join(",", p.Left) + "|" + string.Join(",", p.Right); if (now == laid) return; bool first = laid == null; laid = now; var was = new Dictionary<FrameworkElement, double>(); if (!first && IsLoaded) foreach (var x in chosen.Values) if (x.IsVisible) was[x] = x.TranslatePoint(new Point(), this).X;
            while (leftSide.Children.Count > 1) leftSide.Children.RemoveAt(1); rightSide.Children.Clear(); foreach (string id in p.Left) leftSide.Children.Add(chosen[id]); foreach (string id in p.Right) rightSide.Children.Add(chosen[id]);
            if (was.Count == 0 || Config.Now.AnimationMs == 0 || App.Preview) return; UpdateLayout(); foreach (var x in was) { double d = x.Value - x.Key.TranslatePoint(new Point(), this).X; if (Math.Abs(d) < 1) continue; var t = new TranslateTransform(); x.Key.RenderTransform = t; t.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(d, 0, Ui.Ms(420)) { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.3 } }); }
        }
        public void Choose() { Pieces(); Lay(); island.Choose(); cells.Tick(true); }   // something was switched on or off in the settings
        static StackPanel Side(HorizontalAlignment at, params UIElement[] e) { var p = Ui.Row(e); p.HorizontalAlignment = at; p.VerticalAlignment = VerticalAlignment.Stretch; return p; }
        static void Turn(RotateTransform t, double to) { if (Config.Now.AnimationMs == 0) return; t.BeginAnimation(RotateTransform.AngleProperty, Ui.Ease(to, 420)); }
        // A bar button: clickable over the full height, so throwing the mouse against the screen edge works; the highlight is smaller.
        static Border Cell(UIElement c, Action click, string tip)
        {
            var bg = new SolidColorBrush(Color.FromArgb(0, 255, 255, 255)); var chip = new Border { Child = c, Background = bg, CornerRadius = new CornerRadius(7), Height = 26, Padding = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            var b = new Border { Child = chip, Background = Ui.Clear, ToolTip = tip }; Action<byte, int> to = (a, ms) => bg.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(Color.FromArgb(a, 255, 255, 255), Ui.Ms(ms)));
            b.MouseEnter += delegate { to(34, 110); }; b.MouseLeave += delegate { to(0, 190); }; b.MouseLeftButtonDown += delegate { to(58, 60); }; b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { to(34, 160); e.Handled = true; click(); }; return b;
        }
        void Shape() { frame.Padding = new Thickness(flush ? 6 : 5, 0, flush ? 6 : 5, 0); frame.BorderThickness = flush ? under ? new Thickness(0, 1, 0, 0) : new Thickness(0, 0, 0, 1) : new Thickness(1); frame.CornerRadius = flush ? new CornerRadius(0) : Themes.Rim; }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e); msg = N.RegisterWindowMessage("HaloBar"); HwndSource.FromHwnd(H).AddHook(Hook); Dock(); Refresh(); Tick(); Song();
        }
        IntPtr Hook(IntPtr h, int m, IntPtr w, IntPtr l, ref bool done) { if (m == (int)msg && w.ToInt32() == 1) Dispatcher.BeginInvoke(new Action(Dock)); return IntPtr.Zero; }
        internal Island Pill { get { return island; } }
        public static bool Low { get { return Config.Now.Shell.BarLow; } }   // at the bottom of the screen
        bool under = Low; N.APPBARDATA Data() { return new N.APPBARDATA { cb = Marshal.SizeOf(typeof(N.APPBARDATA)), hWnd = H, msg = msg, edge = under ? 3u : 1u }; }
        public void Reset() { appbar = false; Dock(); }
        void Dock()   // asks Windows to keep this strip free, so maximised windows stop below the bar
        {
            int off = flush ? 0 : Px(6), side = flush ? 0 : Px(8), low = flush ? Px(Config.Now.BarHeight) : Px(Config.Now.BarHeight + 6);
            if (!Parts.On("bar")) { if (appbar) Undock(); Place(new RECT(M.Full.L + side, M.Full.T + off, M.Full.R - side, M.Full.T + low)); App.Tiler.Soon(); return; }
            if (under)
            {
                var u = Data(); if (!appbar) { appbar = true; N.SHAppBarMessage(0, ref u); } u.rc = new RECT(M.Full.L, M.Full.B - low, M.Full.R, M.Full.B); N.SHAppBarMessage(2, ref u); u.rc.T = u.rc.B - low; N.SHAppBarMessage(3, ref u); Place(new RECT(M.Full.L + side, u.rc.B - low, M.Full.R - side, u.rc.B - off)); App.Tiler.Soon(); return;
            }
            var d = Data(); if (!appbar) { appbar = true; N.SHAppBarMessage(0, ref d); }
            d.rc = new RECT(M.Full.L, M.Full.T, M.Full.R, M.Full.T + low); N.SHAppBarMessage(2, ref d);
            d.rc.B = d.rc.T + low; N.SHAppBarMessage(3, ref d);
            Place(new RECT(M.Full.L + side, d.rc.T + off, M.Full.R - side, d.rc.T + low)); App.Tiler.Soon();
        }
        public void Undock() { var d = Data(); N.SHAppBarMessage(1, ref d); appbar = false; }
        // Pixels a panel may use, and where a menu starts: a menu near the bottom opens upwards by itself.
        public int Room { get { return under && Parts.On("bar") ? M.Full.B - Px(Config.Now.BarHeight + (flush ? 7 : 12)) - M.Full.T - Px(8) : M.Full.B - Under; } }
        public static int MenuY(Mon m) { int d = (int)Math.Round((Parts.On("bar") ? Config.Now.BarHeight + 12 : 8) * m.Scale); return Low && Parts.On("bar") ? m.Full.B - d : m.Full.T + d; }
        public static int PanelY(Mon m) { return Low && Parts.On("bar") ? m.Full.T + (int)Math.Round(8 * m.Scale) : MenuY(m); }
        internal int Middle { get { Point? p = island.Centre(); return p == null ? (M.Full.L + M.Full.R) / 2 : (int)p.Value.X; } }   // the middle of the clock, wherever it stands
        public int Under { get { return M.Full.T + Px(Parts.On("bar") && !under ? Config.Now.BarHeight + (flush ? 7 : 12) : 8); } }   // panels of a bar at the bottom go up from it: Flyout.Drop

        void Refresh()
        {
            Tiler t = App.Tiler; spaces.Show(t.Current(M), n => t.Wins.Exists(w => w.Mon == M.Handle && w.Space == n));
            Win a = t.Find(t.Active); if (a != null && a.Mon == M.Handle) app.Set(a); else if (a != null || !t.Wins.Exists(w => w.Mon == M.Handle && !w.Parked && !w.Min)) app.Set(null);
        }
        static readonly Dictionary<string, string> names = new Dictionary<string, string>();
        public static new string Name(Win w)
        {
            string desk = DeskWindow.NameOf(w.H) ?? Tools.NameOf(w.H); if (desk != null) return desk; StreamTo film = FilmWeb.Find(w.Aumid); if (film != null) return film.Name; if (Tiler.Own.Contains(w.H)) return w.Exe == "explorer" ? "Files" : w.Exe == "taskmgr" ? "Task Manager" : "Settings";
            string n; if (names.TryGetValue(w.Key, out n)) return n; n = "";
            if (w.Aumid != "") { var i = Apps.All.Find(x => string.Equals(x.Id, w.Aumid, StringComparison.OrdinalIgnoreCase)); if (i != null) n = i.Name; }
            if (n == "" && w.Exe == "explorer") n = "File Explorer";
            if (n == "" && w.Path != "") try { n = System.Diagnostics.FileVersionInfo.GetVersionInfo(w.Path).FileDescription ?? ""; } catch { }
            if (n.Trim() == "") n = w.Exe != "" ? w.Exe : w.Title; if (Apps.All.Count > 0) names[w.Key] = n; return n;
        }
        int beat; bool had = Battery.Here;
        public void Fill() { cells.Tick(true); Refresh(); app.Set(App.Tiler.Wins.Find(w => w.Mon == M.Handle)); Tick(); net.Kind = Look(); Song(); }   // for the preview pictures
        public void Tick()
        {
            if (flush != (Config.Now.Gap == 0)) { flush = !flush; Radius = flush ? 0 : 8; Shape(); if (H != IntPtr.Zero) { N.Attr(H, 33, flush ? 1 : Themes.Corner); Dock(); } }   // the gap was set to or from zero
            if (under || Feel.Clock == "end") { double gone = Math.Round(-(island.Width - island.Pill) / 2), room = Math.Round(island.Pill + 10); if (island.Margin.Right != gone || rightSide.Margin.Right != room) { island.HorizontalAlignment = HorizontalAlignment.Right; island.Margin = new Thickness(0, 0, gone, 0); rightSide.Margin = new Thickness(0, 0, room, 0); } }   // the clock stands at the right
            island.Tick(); if (unchecked((uint)(Environment.TickCount - beat)) > 900) { beat = Environment.TickCount; if (Battery.Here != had) { had = !had; Pieces(); } cells.Tick(false); } AudioLevel l = Audio.Level(false); int v; if (l.Has) v = l.Muted ? -(int)Math.Round(l.Percent) - 1 : (int)Math.Round(l.Percent); else if (!Audio.Loaded) v = Volume.Get(); else v = -1;
            bool mute = v < 0; int p = mute ? -v - 1 : v; string s = p + "%"; if (vol.Text != s) vol.Text = s; Brush b = mute ? Ui.Dim : Ui.White; if (vol.Foreground != b) vol.Foreground = b; volIcon.Kind = Glyph.Sound(p, mute);
        }

        // Asking Windows for the network adapters takes a while: done in the background, once for all bars.
        static string link = "wired"; static bool asking; static DateTime asked; static event Action Linked; void Link() { net.Kind = link; }
        public void Net()
        {
            Link(); if (!Parts.On("network") || asking || (DateTime.Now - asked).TotalSeconds < 2) return; asking = true; asked = DateTime.Now;
            Task.Run(new Func<string>(Look)).ContinueWith(x => Dispatcher.BeginInvoke(new Action(delegate { asking = false; link = x.Result; if (Linked != null) Linked(); NetInfo.Say(); })));
        }
        static string Look()
        {
            try { NetSnap s = NetInfo.Read(); return s.Main == null ? "offline" : s.Main.Wifi ? "wifi" : "wired"; } catch { return "wired"; }   // also keeps the network panel's data warm
        }
        void Wx()
        {
            if (Weather.Text != "") { weather.Text = Weather.Text.Split(' ')[0]; weatherBox.ToolTip = Weather.Text + "\n" + Weather.Detail; sky.Kind = Glyph.Sky(); } else weather.Text = Config.Now.City == "" ? "Set city" : "\u2026";
        }
        void Song() { island.Song(); } internal Point? ClockAt() { return island.ClockAt(); }
        protected override void OnClosed(EventArgs e) { App.Tiler.Changed -= Refresh; App.Tiler.FocusChanged -= Refresh; Media.Changed -= Song; Weather.Changed -= Wx; Audio.LevelChanged -= Tick; Linked -= Link; Sized -= Again; spaces.Stop(); island.Stop(); bell.Stop(); base.OnClosed(e); }
    }
}

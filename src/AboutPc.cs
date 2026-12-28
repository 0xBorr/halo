using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Edge = System.Windows.Controls.Dock;

namespace Halo
{
    public static class AboutPc
    {
        static AboutWindow open;
        public static void Open()
        {
            try { if (Flyout.Open != null) Flyout.Open.Shut(); if (App.Preview) return; if (open != null) { open.Front(); return; } var w = new AboutWindow(); open = w; w.Closed += delegate { if (open == w) open = null; }; w.Begin(); }
            catch (Exception e) { Log.Write("about this PC: " + e); open = null; SettingsHub.Open("system"); }
        }
    }

    // The mark, large: the ring draws itself once, light runs around it, then everything rests.
    class AboutRing : FrameworkElement
    {
        double at = 1, start; bool on; public AboutRing() { Width = Height = 210; }
        public void Begin() { if (SetMo.Off || on) return; at = 0; start = Pulse.Seconds; on = true; Pulse.Tick += Step; }
        public void Stop() { if (on) { on = false; Pulse.Tick -= Step; } }
        void Step(object s, EventArgs e) { at = Ui.Clamp((Pulse.Seconds - start) / (1.5 * SetMo.Pace), 0, 1); if (at >= 1) Stop(); InvalidateVisual(); }
        static Pen Line(Brush b, double w) { var p = new Pen(b, w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; p.Freeze(); return p; }
        protected override void OnRender(DrawingContext d)
        {
            var c = new Point(105, 105); const double r = 66; double k = 1 - Math.Pow(1 - at, 3.2), f = -52 * Math.PI / 180, from = f - k * 2 * Math.PI, glow = Ui.Clamp(at * 1.6 - 0.5, 0, 1);
            var o = new RadialGradientBrush(); o.GradientStops.Add(new GradientStop(Color.FromArgb(0, 150, 180, 255), 0.36)); o.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(92 * glow), 170, 192, 255), 0.62)); o.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(30 * glow), 255, 190, 160), 0.78)); o.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 178, 140), 1)); d.DrawEllipse(o, null, c, 105, 105);
            d.DrawEllipse(null, Line(Ui.B((byte)(20 * glow), 255, 255, 255), 1), c, 86, 86); d.DrawEllipse(null, Line(Ui.B((byte)(12 * glow), 255, 255, 255), 1), c, 100, 100);
            var g = new LinearGradientBrush { StartPoint = new Point(0.1, 0), EndPoint = new Point(0.9, 1) }; g.GradientStops.Add(new GradientStop(Colors.White, 0)); g.GradientStops.Add(new GradientStop(Color.FromRgb(168, 196, 255), 0.45)); g.GradientStops.Add(new GradientStop(Color.FromRgb(255, 178, 140), 1)); var pen = Line(g, 11);
            if (k > 0.998) d.DrawEllipse(null, pen, c, r, r); else if (k > 0.002) { var x = new StreamGeometry(); using (var q = x.Open()) { q.BeginFigure(new Point(105 + r * Math.Cos(f), 105 + r * Math.Sin(f)), false, false); q.ArcTo(new Point(105 + r * Math.Cos(from), 105 + r * Math.Sin(from)), new Size(r, r), 0, k > 0.5, SweepDirection.Counterclockwise, true, false); } x.Freeze(); d.DrawGeometry(null, pen, x); }
            var p = new Point(105 + r * Math.Cos(from), 105 + r * Math.Sin(from)); d.DrawEllipse(Ui.B(50, 255, 255, 255), null, p, 19, 19); d.DrawEllipse(Ui.B(90, 255, 255, 255), null, p, 12.5, 12.5); d.DrawEllipse(Brushes.White, null, p, 7.5, 7.5);
        }
    }

    class AboutView : Grid
    {
        public Action OnClose; public const double W = 780, H = 500; readonly AboutRing ring = new AboutRing(); readonly StackPanel facts = new StackPanel(); readonly List<ScaleTransform> bars = new List<ScaleTransform>(); readonly List<double> parts = new List<double>(); readonly FrameworkElement title;
        public AboutView()
        {
            SetPaint.Fresh(); Width = W; Height = H; Background = Ui.Clear; ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(292) }); ColumnDefinitions.Add(new ColumnDefinition());
            var name = Ui.T(Os.Name, 25, null, true); name.FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI"); var version = Ui.T("Version " + Os.Version, 13.5, Ui.B(205, 255, 255, 255), false).At(0, 4, 0, 0); built = SetPaint.Wrap(" ", 12, Ui.Dim, false).At(18, 14, 18, 0); built.TextAlignment = TextAlignment.Center; foreach (var t in new[] { name, version }) t.HorizontalAlignment = HorizontalAlignment.Center;
            title = Ui.Col(name, version, built); title.Margin = new Thickness(0, 4, 0, 0); var left = Ui.Col(ring, title); left.VerticalAlignment = VerticalAlignment.Center; Children.Add(new Border { Child = left, Background = new LinearGradientBrush(Color.FromArgb(30, 138, 160, 255), Color.FromArgb(8, 255, 178, 140), 60) });
            var close = SetTap.Glyph("\uE8BB", "Close", () => { if (OnClose != null) OnClose(); }, 9); close.Width = 36; close.HorizontalAlignment = HorizontalAlignment.Right; close.VerticalAlignment = VerticalAlignment.Top; close.Margin = new Thickness(0, 8, 8, 0); close.Focusable = false;
            var foot = new System.Windows.Controls.WrapPanel { VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 24, 22) }; Action<string, string, int> key = (text, page, kind) => { var b = SetTap.Button(text, delegate { if (page == "tasks") TaskHub.Open("performance"); else SettingsHub.Open(page, page == "system" && text == "Storage" ? "Storage" : null); }, kind); b.Margin = new Thickness(8, 0, 0, 0); foot.Children.Add(b); }; key("Displays", "display", 0); key("Storage", "system", 0); key("Task Manager", "tasks", 0); key("More details", "system", 1);
            var right = new Grid(); right.Children.Add(facts.At(30, 40, 28, 70)); right.Children.Add(foot); SetColumn(right, 1); Children.Add(right); SetColumn(close, 1); Children.Add(close);
        }
        readonly TextBlock built;
        static FrameworkElement Fact(string glyph, string name, string value) { var i = new Border { Width = 34, Child = SetPaint.Icon(glyph, 16, Ui.B(205, 255, 255, 255)), VerticalAlignment = VerticalAlignment.Center }; var d = new DockPanel { MinHeight = 45 }; DockPanel.SetDock(i, Edge.Left); d.Children.Add(i); var v = Ui.T(value, 13.5, null, false).At(0, 1, 0, 0); v.ToolTip = SetPaint.Tip(value); var c = Ui.Col(Ui.T(name, 11.5, Ui.Dim, false), v).At(8, 0, 0, 0); c.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(c); return d; }
        FrameworkElement Bar(double part, bool warn) { var s = new ScaleTransform(part, 1); bars.Add(s); parts.Add(part); Color a = Ui.Accent; var g = new Grid { Height = 5, ClipToBounds = true, Margin = new Thickness(42, 1, 0, 7) }; g.Children.Add(new Border { Background = SetPaint.Well, CornerRadius = new CornerRadius(2.5) }); g.Children.Add(new Border { Background = warn ? SetPaint.Danger : new LinearGradientBrush(a, Color.FromRgb(255, 178, 140), 0), CornerRadius = new CornerRadius(2.5), RenderTransform = s }); return g; }
        static string Gb(long b) { double g = b / 1073741824.0; return g >= 1000 ? (g / 1024).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " TB" : Math.Round(g) + " GB"; }
        public void Fill(SetPc p, List<SetScreen> screens, double ram)
        {
            built.Text = "Built on " + p.Windows; facts.Children.Clear(); bars.Clear(); parts.Clear(); Action<FrameworkElement> add = e => { if (e != null) facts.Children.Add(e); }; if (p.Cpu != "") add(Fact("\uE950", "Processor", p.Cpu)); if (p.Gpu != "") add(Fact("\uE7FC", "Graphics", p.Gpu)); add(Fact("\uE964", "Memory", p.Ram)); add(Bar(ram, ram > 0.92));
            foreach (SetDrive d in p.Drives.Take(2)) { double part = d.Total <= 0 ? 0 : 1 - (double)d.Free / d.Total; add(Fact("\uEDA2", d.Label == "" ? "Storage " + d.Letter : d.Label + " (" + d.Letter + ")", Gb(d.Free) + " free of " + Gb(d.Total))); add(Bar(part, part > 0.92)); }
            if (screens.Count > 0) add(Fact("\uE7F4", screens.Count == 1 ? "Display" : "Displays", string.Join("   ", screens.OrderByDescending(s => s.Primary).Take(3).Select(s => s.Now.W + " \u00D7 " + s.Now.H + ", " + s.Now.Hz + " Hz")))); add(Fact("\uE823", "On for", p.Up));
            if (SetMo.Off) return; for (int i = 0; i < facts.Children.Count; i++) SetMo.Enter((FrameworkElement)facts.Children[i], 14, 60 + i * 34); for (int i = 0; i < bars.Count; i++) bars[i].BeginAnimation(ScaleTransform.ScaleXProperty, Ui.From(0, parts[i], 500, 1100));
        }
        public void Begin() { ring.Begin(); SetMo.Enter(title, 16, 420); }
        public void Stop() { ring.Stop(); }
    }

    // A small window of its own: no title bar, drag it anywhere, Escape closes it.
    class AboutWindow : Window
    {
        readonly AboutView view = new AboutView(); IntPtr h; bool closing, away; double t0;
        public AboutWindow()
        {
            Title = "About this PC"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; Background = Brushes.Transparent; WindowStartupLocation = WindowStartupLocation.Manual; FontFamily = Ui.Font; Foreground = Ui.White; UseLayoutRounding = true; Content = view; TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display); view.OnClose = Leave;
            MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { if (e.ButtonState == MouseButtonState.Pressed) try { DragMove(); } catch (InvalidOperationException) { } }; PreviewKeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape) { e.Handled = true; Leave(); } }; Closed += delegate { away = true; Pulse.Tick -= Fade; view.Stop(); Tiler.Own.Remove(h); };
        }
        protected override void OnSourceInitialized(EventArgs e) { base.OnSourceInitialized(e); h = new WindowInteropHelper(this).Handle; HwndSource.FromHwnd(h).CompositionTarget.BackgroundColor = Colors.Transparent; N.Attr(h, 20, 1); N.Attr(h, 33, Themes.Corner); N.Glass(h, 0xD01C1614); }
        public void Begin()
        {
            Mon m = App.Tiler.MouseMon(); int w = (int)(AboutView.W * m.Scale), hh = (int)(AboutView.H * m.Scale), x = m.Work.L + (m.Work.W - w) / 2, y = m.Work.T + (m.Work.H - hh) / 2; Left = x / m.Scale; Top = y / m.Scale; Width = AboutView.W; Height = AboutView.H; new WindowInteropHelper(this).EnsureHandle(); N.SetWindowPos(h, IntPtr.Zero, x, y, w, hh, N.NOZORDER | N.NOACTIVATE); Show(); N.Focus(h); Activate(); view.Begin();
            Task.Run(() => { try { SetPc p = SetData.Pc(); var s = SetData.Screens(); var k = new N.MEMSTAT { Len = (uint)Marshal.SizeOf(typeof(N.MEMSTAT)) }; N.GlobalMemoryStatusEx(ref k); Dispatcher.BeginInvoke(new Action(delegate { if (!away) view.Fill(p, s, k.Load / 100.0); })); } catch (Exception e) { Log.Write("about this PC: " + e.Message); } });
        }
        public void Front() { N.Focus(h); Activate(); }
        void Leave() { if (closing) return; closing = true; if (SetMo.Off) { Close(); return; } N.Alpha(h, 255); t0 = Pulse.Seconds; Pulse.Tick += Fade; }
        void Fade(object s, EventArgs e) { double k = (Pulse.Seconds - t0) / 0.13; if (k >= 1) { Pulse.Tick -= Fade; Close(); return; } N.Alpha(h, (byte)(255 * (1 - k))); }
    }
}

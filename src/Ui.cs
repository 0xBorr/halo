using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace Halo
{
    public static class Ui
    {
        public static FontFamily Font { get { return Faces.Now; } }   // chosen in Settings; the one of Windows otherwise
        public static readonly FontFamily Icons = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        public static Color Accent { get { try { return (Color)ColorConverter.ConvertFromString(Config.Now.Accent); } catch { return Color.FromRgb(0x8A, 0xB4, 0xFF); } } }
        public static Brush B(byte a, byte r, byte g, byte b) { var x = new SolidColorBrush(Themes.Part(a, r, g, b)); x.Freeze(); return x; }
        public static readonly Brush White = B(240, 255, 255, 255), Dim = B(150, 255, 255, 255), Faint = B(26, 255, 255, 255), Hover = B(38, 255, 255, 255), Line = B(44, 255, 255, 255), Clear = B(1, 0, 0, 0);
        public static Brush AccentB { get { return new SolidColorBrush(Accent); } }
        public const uint Tint = 0x9A1C1614;   // aabbggrr: dark, slightly blue

        public static TextBlock T(string s, double size, Brush b, bool bold)
        { return new HaloText { Text = s, FontSize = size, Foreground = b ?? White, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }; }
        public static TextBlock I(string s, double size) { var t = T(s, size, White, false); t.FontFamily = Icons; t.HorizontalAlignment = HorizontalAlignment.Center; return t; }
        public static StackPanel Row(params UIElement[] e) { var p = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; foreach (var x in e) p.Children.Add(x); return p; }
        public static StackPanel Col(params UIElement[] e) { var p = new StackPanel(); foreach (var x in e) p.Children.Add(x); return p; }
        public static T At<T>(this T e, double l, double t, double r, double b) where T : FrameworkElement { e.Margin = new Thickness(l, t, r, b); return e; }

        public static Border Button(UIElement c, Action click, string tip)
        {
            var bg = new SolidColorBrush(Color.FromArgb(1, 255, 255, 255));
            var b = new Border { Child = c, Background = bg, CornerRadius = new CornerRadius(7), Padding = new Thickness(8, 3, 8, 3), ToolTip = tip };
            b.MouseEnter += delegate { bg.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(Color.FromArgb(38, 255, 255, 255), Ms(110))); };
            b.MouseLeave += delegate { bg.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(Color.FromArgb(1, 255, 255, 255), Ms(190))); };
            if (click != null) b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; click(); };
            return b;
        }
        public static Duration Ms(int n) { return new Duration(TimeSpan.FromMilliseconds(n)); }
        public static DoubleAnimation Ease(double to, int ms) { return new DoubleAnimation(to, Ms(ms * 4 / 5)) { EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut } }; }
        // Starts at once from the first value, also while waiting for its turn, so nothing flashes.
        public static AnimationTimeline From(double a, double b, int wait, int ms)
        {
            wait = wait * 2 / 5; ms = ms * 3 / 4; var k = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop }; k.KeyFrames.Add(new DiscreteDoubleKeyFrame(a, KeyTime.FromTimeSpan(TimeSpan.Zero))); k.KeyFrames.Add(new DiscreteDoubleKeyFrame(a, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(wait))));
            k.KeyFrames.Add(new SplineDoubleKeyFrame(b, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(wait + ms)), new KeySpline(0.16, 1, 0.3, 1))); return k;
        }
        // For things that move: like a real spring, a hair past its goal and back.
        public static AnimationTimeline Spring(double a, double b, int wait, int ms)
        {
            var k = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop }; k.KeyFrames.Add(new DiscreteDoubleKeyFrame(a, KeyTime.FromTimeSpan(TimeSpan.Zero))); if (wait > 0) k.KeyFrames.Add(new DiscreteDoubleKeyFrame(a, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(wait))));
            k.KeyFrames.Add(new EasingDoubleKeyFrame(b, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(wait + ms)), SpringEase.One)); return k;
        }
        public static void Fade(UIElement e, double a, double b, int wait, int ms) { e.BeginAnimation(UIElement.OpacityProperty, From(a, b, wait, ms)); }
        public static double Clamp(double v, double a, double b) { return v < a ? a : v > b ? b : v; }
        public static Border Card(UIElement c) { return new Border { Child = c, Background = Faint, CornerRadius = new CornerRadius(11), Padding = new Thickness(12), Margin = new Thickness(0, 0, 0, 8) }; }
    }

    public class SpringEase : EasingFunctionBase
    {
        public static readonly SpringEase One = Make(); static SpringEase Make() { var s = new SpringEase { EasingMode = EasingMode.EaseIn }; s.Freeze(); return s; }
        protected override Freezable CreateInstanceCore() { return new SpringEase(); }
        public static double At(double t) { if (t <= 0) return 0; if (t >= 1) return 1; const double a = 7.6, b = 6.7; return 1 - Math.Exp(-a * t) * (Math.Cos(b * t) + a / b * Math.Sin(b * t)); }
        protected override double EaseInCore(double t) { return At(t); }
    }

    // Halo's mark: a thin glowing ring, brightest at the top left, with a small bright spark on it.
    public class Logo : FrameworkElement
    {
        readonly double size; public double Turn;   // degrees; set and call InvalidateVisual to spin it
        public Logo(double s) { size = s; Width = Height = s; SnapsToDevicePixels = false; }
        protected override void OnRender(DrawingContext d)
        {
            double r = size * 0.36, t = Math.Max(1.4, size * 0.085); var c = new Point(size / 2, size / 2); d.PushTransform(new RotateTransform(Turn, c.X, c.Y));
            var g = new LinearGradientBrush { StartPoint = new Point(0.1, 0), EndPoint = new Point(0.9, 1) }; g.GradientStops.Add(new GradientStop(Color.FromRgb(255, 255, 255), 0)); g.GradientStops.Add(new GradientStop(Color.FromRgb(168, 196, 255), 0.45)); g.GradientStops.Add(new GradientStop(Color.FromRgb(255, 178, 140), 1));
            if (size >= 28) { var o = new RadialGradientBrush { GradientOrigin = new Point(0.5, 0.5) }; o.GradientStops.Add(new GradientStop(Color.FromArgb(0, 196, 206, 255), 0.42)); o.GradientStops.Add(new GradientStop(Color.FromArgb(74, 196, 206, 255), 0.72)); o.GradientStops.Add(new GradientStop(Color.FromArgb(22, 220, 190, 200), 0.85)); o.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 178, 140), 1)); d.DrawEllipse(o, null, c, size / 2, size / 2); }
            d.DrawEllipse(null, new Pen(g, t), c, r, r); double a = -52 * Math.PI / 180; var p = new Point(c.X + r * Math.Cos(a), c.Y + r * Math.Sin(a)); if (size >= 28) d.DrawEllipse(Ui.B(60, 255, 255, 255), null, p, t * 1.9, t * 1.9); d.DrawEllipse(Brushes.White, null, p, t * 0.95, t * 0.95); d.Pop();
        }
    }

    // Borderless blurred window placed in real pixels on a given monitor.
    public class GlassWindow : Window
    {
        public IntPtr H; public Mon M; protected bool NoActivate = true, ClickThrough, Blur = true; public int Radius = 8; protected uint Shade = Ui.Tint; public IntPtr Above = new IntPtr(-1); RECT last;
        public GlassWindow(Mon m)
        {
            Tips.Begin(); M = m; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; AllowsTransparency = PerPixel; Background = PerPixel ? Ui.Clear : Brushes.Transparent; ShowInTaskbar = false; ShowActivated = false; Topmost = true;
            FontFamily = Ui.Font; Foreground = Ui.White; Left = -9000; Top = -9000; Width = 10; Height = 10; UseLayoutRounding = true; Title = "Halo";
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display); ToolTipService.SetInitialShowDelay(this, 600);
        }
        // True only for windows with see-through parts that must let clicks pass (the dock's icons). All others are drawn by the graphics card, which is far cheaper.
        protected virtual bool PerPixel { get { return false; } }
        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e); H = new WindowInteropHelper(this).Handle; Curtain.Hide(H); N.ToolStyle(H, NoActivate, ClickThrough); HwndSource.FromHwnd(H).AddHook(Small);
            Curve(); if (!PerPixel) { HwndSource.FromHwnd(H).CompositionTarget.BackgroundColor = Colors.Transparent; N.Alpha(H, Math.Max(Faint, alpha)); } if (Blur && PerPixel) N.Glass(H, Shade); else Pane();
        }
        List<Border> rims; void Curve() { N.Attr(H, 33, Radius == 0 || Radius > 8 ? 1 : Themes.Corner); if (PerPixel || Radius != 8) return; if (rims == null || rims.Count == 0) Themes.Rims(Content as DependencyObject, rims = new List<Border>(), 0); foreach (Border b in rims) b.CornerRadius = Themes.Rim; }
        internal void Retheme() { if (H == IntPtr.Zero) return; Curve(); if (!PerPixel) Pane(); }
        public void Place(RECT r)
        {
            if (H == IntPtr.Zero) new WindowInteropHelper(this).EnsureHandle();
            if (r.Same(last) && N.Rect(H).Same(r)) return;
            last = r; N.SetWindowPos(H, Above, r.L, r.T, r.W, r.H, N.NOACTIVATE);
            if (Radius > 8) { int d = (int)(Radius * 2 * M.Scale); IntPtr g = N.CreateRoundRectRgn(0, 0, r.W + 1, r.H + 1, d, d); if (N.SetWindowRgn(H, g, true) == 0) N.DeleteObject(g); }
        }
        // The same window a little further on: only the place. Not its size, and not its turn among the other windows, which would cost something for every picture.
        protected void Slide(int l, int t)
        {
            if (H == IntPtr.Zero || Radius > 8) { Place(new RECT(l, t, l + last.W, t + last.H)); return; } if (last.L == l && last.T == t) return; last = new RECT(l, t, l + last.W, t + last.H); N.SetWindowPos(H, IntPtr.Zero, l, t, 0, 0, N.NOACTIVATE | N.NOSIZE | N.NOZORDER | 0x600);
        }
        // "Show desktop" and other tools can minimise or hide any window: the bar and dock come straight back.
        // Another program can minimise these windows behind our back, sometimes twice in a row; a parked one would then stay behind as a tiny title bar.
        internal static bool Hold = true; bool waking; IntPtr Small(IntPtr h, int m, IntPtr w, IntPtr l, ref bool done)
        {
            if (m == 0x7C && Hold && !PerPixel && w.ToInt64() == -20) { int now = System.Runtime.InteropServices.Marshal.ReadInt32(l, 4); System.Runtime.InteropServices.Marshal.WriteInt32(l, 4, now | 0x80000); done = true; return IntPtr.Zero; }   // WPF takes the see-through property away from every window that it draws itself. Without it nothing can fade: panels and pop-ups then come and go with a jump
            if (m != 5 || w != new IntPtr(1) || waking) return IntPtr.Zero; waking = true; var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            t.Tick += delegate { t.Stop(); waking = false; Keep(); }; t.Start(); return IntPtr.Zero;
        }
        protected override void OnStateChanged(EventArgs e) { base.OnStateChanged(e); if (WindowState != WindowState.Normal) Dispatcher.BeginInvoke(new Action(Keep)); }
        public virtual void Keep()
        {
            if (H == IntPtr.Zero || Visibility != Visibility.Visible) return;
            if (!N.IsIconic(H) && N.IsWindowVisible(H)) return;
            RECT r = last; last = new RECT(); N.ShowWindowAsync(H, 4); WindowState = WindowState.Normal; N.ShowWindowAsync(H, 8);
            Dispatcher.BeginInvoke(new Action(delegate { Place(r); }), System.Windows.Threading.DispatcherPriority.Background);
        }
        // The least that a window has to be there for Windows to keep what is drawn in it. At 0 the first picture is lost, and it comes in empty.
        internal const byte Faint = 1;
        // Whole-window fade, blur included.
        byte alpha = 255; long fadeAt; double fadeFrom, fadeTo; int fadeMs; Action fadeDone; bool fading;
        public byte Alpha { get { return alpha; } set { if (alpha == value) return; alpha = value; if (H != IntPtr.Zero && !PerPixel) { N.Alpha(H, Math.Max(Faint, value)); Pane(); } } }
        // Windows never fades the blur itself, so the colour of the glass follows: clear at first, then its full shade.
        // Each new shade makes Windows build the glass again, so it goes in five steps.
        protected virtual bool AtOnce { get { return false; } }   // true: the glass gets its full shade in one step, which is lighter
        uint pane; void Pane() { if (!Blur) return; uint shade = Themes.Shade(Shade), full = shade >> 24, q = alpha == 0 ? 0u : AtOnce ? 5u : (uint)Math.Min(5, 1 + alpha / 52), a = 6 + (full - 6) * q / 5, c = a << 24 | shade & 0xFFFFFF; if (c == pane) return; pane = c; N.GlassRaw(H, c); }
        public void Fade(double from, double to, int ms, Action done)
        {
            fadeFrom = from; fadeTo = to; fadeMs = Config.Now.AnimationMs == 0 ? 0 : ms; fadeDone = done; fadeAt = System.Diagnostics.Stopwatch.GetTimestamp(); Alpha = (byte)(255 * from);
            if (fadeMs <= 0) { FadeEnd(); return; } if (!fading) { fading = true; Pulse.Tick += FadeStep; }
        }
        void FadeStep(object s, EventArgs e)
        {
            double t = (System.Diagnostics.Stopwatch.GetTimestamp() - fadeAt) * 1000.0 / System.Diagnostics.Stopwatch.Frequency / fadeMs; if (t >= 1) { FadeEnd(); return; }
            t = 1 - Math.Pow(1 - t, 3); Alpha = (byte)Math.Round(255 * (fadeFrom + (fadeTo - fadeFrom) * t));
        }
        void FadeEnd() { if (fading) { fading = false; Pulse.Tick -= FadeStep; } Alpha = (byte)(255 * fadeTo); Action d = fadeDone; fadeDone = null; if (d != null) d(); }
        protected override void OnClosed(EventArgs e) { if (fading) { fading = false; Pulse.Tick -= FadeStep; } base.OnClosed(e); }
        public int Px(double d) { return (int)Math.Round(d * M.Scale); }
    }

    // A glass panel that glides in from the bar (or upwards, near the bottom of the screen) and fades away when you click elsewhere.
    // The window has its final size from the start: only its place, its opacity and the rows inside it move, so the blur never has to be rebuilt.
    public class Flyout : GlassWindow
    {
        public static Flyout Open; public static string LastTag = ""; public static DateTime LastClose; public string Kind; bool closing, up, moving, live; long last;
        protected readonly Border Root; readonly Grid host; readonly Border rim; public Func<bool> Stay;   // Stay: true = a menu that belongs to this panel has the focus, so it stays open
        int x, y, w, h; double slide, slideSpeed;
        public Flyout(Mon m, string kind, FrameworkElement body, double width) : base(m)
        {
            NoActivate = false; ShowActivated = true; Shade = 0xCC1C1614; Kind = kind; Width = width; body.Width = width - 26;
            Root = new Border { Child = body, Padding = new Thickness(13), Width = width, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top };
            rim = new Border { BorderBrush = Ui.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), IsHitTestVisible = false };
            host = new Grid { ClipToBounds = true, Background = Ui.Clear }; host.Children.Add(Root); host.Children.Add(rim); Content = host; Deactivated += delegate { if (live && (Stay == null || !Stay())) Shut(); };
            PreviewKeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape && !e.Handled) { e.Handled = true; Shut(); } };
        }
        public static double Opened; static long Asked;   // how long the last panel took from the click to its first picture
        public static bool Toggle(string kind) { Asked = System.Diagnostics.Stopwatch.GetTimestamp(); bool was = Open != null && Open.Kind == kind || LastTag == kind && (DateTime.Now - LastClose).TotalMilliseconds < 260; if (Open != null) Open.Shut(); return !was; }
        // Shows the panel fully transparent and far away, so that it is already drawn when it is needed.
        public void Warm() { ShowActivated = false; Alpha = 0; Fit(); Place(new RECT(-30000, -30000, -30000 + w, -30000 + h)); Show(); Place(new RECT(-30000, -30000, -30000 + w, -30000 + h)); }
        protected virtual double Rise { get { return 18; } } protected virtual bool Free { get { return false; } } protected virtual int Gone { get { return 85; } } protected virtual void Leaving() { }   // Start stands on the dock: it does not slide, may reach the edge, and folds back
        void Fit() { Root.Measure(new Size(Width, 2000)); w = Px(Width); h = Px(Root.DesiredSize.Height); }
        public new void Drop(int anchorX, int top, bool centre)
        {
            Fit(); int g = Px(8); bool low = Bar.Low && !Free && Parts.On("bar") && top == M.Full.T + g; if (low) top = Math.Max(top, M.Full.B - Px(Config.Now.BarHeight + (Config.Now.Gap == 0 ? 0 : 6)) - g - h); x = centre ? anchorX - w / 2 : anchorX;
            x = Math.Max(M.Full.L + g, Math.Min(M.Full.R - g - w, x)); y = !Free && top + h > M.Full.B - g ? Math.Max(M.Full.T + g, M.Full.B - g - h) : top;
            if (App.Preview) { host.Children.Remove(Root); App.Shoot(Root, Width, Root.DesiredSize.Height, Kind); return; } KeySound.Ui("open");
            up = low || y > M.Full.T + M.Full.H / 4 && y + h > M.Full.B - M.Full.H / 5; bool still = Config.Now.AnimationMs == 0, warm = IsVisible;
            slide = still ? 0 : Px(Rise); slideSpeed = 0; Alpha = (byte)(still ? 255 : 0); Open = this; Put(); if (!warm) Show(); Put(); if (!still) Reveal();
            N.Focus(H); Activate(); live = true; if (still) return;
            EventHandler first = null; int frames = 0;   // start moving once the content has really been drawn
            EventHandler beat = null; beat = delegate { if (++frames < (warm ? 1 : 2)) return; Pulse.Tick -= beat; if (closing) return; Opened = Asked == 0 ? 0 : (System.Diagnostics.Stopwatch.GetTimestamp() - Asked) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; Asked = 0; if (Opened > 70) Log.Write("panel " + Kind + " took " + Opened.ToString("0") + " ms"); Fade(0, 1, Pace(90), null); Run(); };
            first = delegate { CompositionTarget.Rendering -= first; Pulse.Tick += beat; }; CompositionTarget.Rendering += first;
        }
        static int Pace(int ms) { return (int)(ms * Ui.Clamp(Config.Now.AnimationMs / 190.0, 0.4, 2)); }
        void Put() { int d = (int)Math.Round(slide) * (up ? 1 : -1); Place(new RECT(x, y + d, x + w, y + d + h)); }
        void Run() { if (moving) return; moving = true; last = System.Diagnostics.Stopwatch.GetTimestamp(); Pulse.Tick += Frame; }
        void Halt() { if (!moving) return; moving = false; Pulse.Tick -= Frame; }
        void Frame(object sender, EventArgs e)
        {
            long n = System.Diagnostics.Stopwatch.GetTimestamp(); double t = Math.Min(0.05, (n - last) / (double)System.Diagnostics.Stopwatch.Frequency); if (t < 0.002) return; last = n;
            double pace = Ui.Clamp(190.0 / Math.Max(60, Config.Now.AnimationMs), 0.5, 2.5), goal = closing ? Px(Rise * 0.55) : 0, k = 640 * pace * pace, c = 2 * (closing ? 1 : 0.8) * Math.Sqrt(k);
            for (double left = t; left > 0; left -= 0.002) { double q = Math.Min(left, 0.002); slideSpeed += (-k * (slide - goal) - c * slideSpeed) * q; slide += slideSpeed * q; }
            if (Math.Abs(slide - goal) < 0.4 && Math.Abs(slideSpeed) < 12) { slide = goal; Put(); Halt(); return; } Put();
        }
        // The panel unfolds: its rows start closer together and spring apart. They are visible from the first moment, so nothing seems to load.
        void Reveal()
        {
            var p = Root.Child as Panel; if (p == null) return; int i = 0;
            foreach (UIElement e in p.Children)
            {
                if (i > 9) break; var f = e as FrameworkElement; if (f == null || f.Opacity != 1 || f.RenderTransform != Transform.Identity && !(f.RenderTransform is TranslateTransform)) continue;
                var m = f.RenderTransform as TranslateTransform; if (m == null || m.IsFrozen) f.RenderTransform = m = new TranslateTransform(); double far = 6 + 7 * i++;
                m.BeginAnimation(TranslateTransform.YProperty, Ui.Spring(up ? far : -far, 0, 0, Pace(360)));
            }
        }
        public void Refit()   // content changed
        {
            if (Open != this) return; Root.Measure(new Size(Width, 2000)); int n = Px(Root.DesiredSize.Height); if (n == h) return;
            if (up) y = Math.Max(M.Full.T + Px(8), y + h - n); h = n; Put();
        }
        public void Shut()
        {
            if (closing) return; closing = true; KeySound.Ui("close"); if (Open == this) Open = null; LastTag = Kind; LastClose = DateTime.Now;
            if (Config.Now.AnimationMs == 0 || App.Leaving || H == IntPtr.Zero) { Close(); return; }
            IsHitTestVisible = false; Leaving(); Run(); Fade(Alpha / 255.0, 0, Pace(Gone), Close);
        }
        protected override void OnClosed(EventArgs e) { closing = true; Halt(); base.OnClosed(e); }
    }
}

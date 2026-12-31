using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Edge = System.Windows.Controls.Dock;

namespace Halo
{
    // The settings: one window for Halo and for Windows. page: "" = the start page, or the name of a page (SetView.Pages); SettingsTable.cs knows what is where.
    public static class SettingsHub
    {
        static SettingsWindow open;
        internal static bool Boots(string page, string row) { string p = (page ?? "").Trim().ToLowerInvariant(); return row == "Startup apps" || p == "startup" || p == "startupapps" || p == "ms-settings:startupapps"; }
        public static void Open(string page) { Open(page, null); }
        internal static bool IsOpen { get { return open != null; } }
        internal static void Restart() { if (open == null) return; string at = open.View.Current; open.Close(); Open(at, null); }   // another language: everything is written again
        public static void Open(string page, string row)   // row: the setting to scroll to and light up
        {
            try
            {
                if (Boots(page, row)) { TaskHub.Open("startup"); return; }   // one place for startup apps: the task manager
                if (Flyout.Open != null) Flyout.Open.Shut(); if (App.Preview) return;
                if (open != null) { open.View.Go(page, row); open.Front(); return; }
                var w = new SettingsWindow(); open = w; w.Closed += delegate { if (open == w) open = null; };
                w.View.Go(page, row); w.Begin();
            }
            catch (Exception e) { Log.Write("settings window: " + e); Apps.Windows("ms-settings:"); }
        }
    }

    // An ordinary app window (resizable, in Alt+Tab, tiled like any other) without the Windows title bar: the glass runs to the edges.
    class SettingsWindow : Window
    {
        [DllImport("user32.dll")] static extern IntPtr DefWindowProc(IntPtr h, int m, IntPtr w, IntPtr l);
        public readonly SetView View = new SetView(); IntPtr h;
        public SettingsWindow()
        {
            Title = "Settings"; WindowStyle = WindowStyle.SingleBorderWindow; ResizeMode = ResizeMode.CanResize; AllowsTransparency = false; Background = Brushes.Transparent; ShowInTaskbar = true; WindowStartupLocation = WindowStartupLocation.Manual;
            FontFamily = Ui.Font; Foreground = Ui.White; UseLayoutRounding = true; MinWidth = 380; MinHeight = 280; Content = View; TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display); ToolTipService.SetInitialShowDelay(this, 500); Icon = Mark(64);
            View.OnMinimise = () => WindowState = WindowState.Minimized; View.OnMaximise = () => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; View.OnClose = Close;
            StateChanged += delegate { View.Zoomed(WindowState == WindowState.Maximized); }; Activated += delegate { View.Woke(); }; Closed += delegate { View.Leave(); Tiler.Own.Remove(h); };
            PreviewTextInput += delegate(object s, TextCompositionEventArgs e) { View.Letters(e); };
            PreviewKeyDown += delegate(object s, KeyEventArgs e) { if (View.Key(e.Key == Key.System ? e.SystemKey : e.Key, Keyboard.Modifiers)) e.Handled = true; };
            PreviewMouseDown += delegate(object s, MouseButtonEventArgs e) { if (e.ChangedButton != MouseButton.XButton1 && e.ChangedButton != MouseButton.XButton2) return; e.Handled = true; View.Step(e.ChangedButton == MouseButton.XButton1 ? -1 : 1); };
        }
        internal static BitmapSource Mark(int px)
        {
            var l = new Logo(px); l.Measure(new Size(px, px)); l.Arrange(new Rect(0, 0, px, px)); var b = new RenderTargetBitmap(px, px, 96, 96, PixelFormats.Pbgra32); b.Render(l); Hush.Here(); b.Freeze(); return b;
        }
        public void Begin()
        {
            Mon m = App.Tiler.MouseMon(); RECT a = m.Work; int w = Math.Min((int)(1080 * m.Scale), a.W - 40), hh = Math.Min((int)(860 * m.Scale), a.H - 40), x = a.L + (a.W - w) / 2, y = a.T + (a.H - hh) / 2; WinKeep.Place("settings", this, ref x, ref y, ref w, ref hh);
            Left = x / m.Scale; Top = y / m.Scale; Width = w / m.Scale; Height = hh / m.Scale; new WindowInteropHelper(this).EnsureHandle(); N.SetWindowPos(h, IntPtr.Zero, x, y, w, hh, N.NOZORDER | N.NOACTIVATE | N.FRAMECHANGED);
            Show(); N.Focus(h); Activate();
        }
        public void Front() { if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; N.Focus(h); Activate(); }
        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e); h = new WindowInteropHelper(this).Handle; var src = HwndSource.FromHwnd(h); src.CompositionTarget.BackgroundColor = Colors.Transparent; src.AddHook(Proc);
            Tiler.Own.Add(h); N.SetLong(h, -20, new IntPtr(N.GetLong(h, -20).ToInt64() | 0x40000)); N.Attr(h, 20, 1); N.Attr(h, 33, Themes.Corner); N.Glass(h, 0xF01C1614); N.SetWindowPos(h, IntPtr.Zero, 0, 0, 0, 0, N.NOSIZE | N.NOMOVE | N.NOZORDER | N.NOACTIVATE | N.FRAMECHANGED);
        }
        IntPtr Proc(IntPtr w, int m, IntPtr wp, IntPtr lp, ref bool done)
        {
            try
            {
                if (m == 0x83 && wp != IntPtr.Zero)   // no frame: the whole window is ours. Maximised windows hang over the edge of the screen; keep inside the work area.
                {
                    if (N.IsZoomed(w))
                    {
                        var r = (RECT)Marshal.PtrToStructure(lp, typeof(RECT)); var i = new N.MONITORINFOEX { cb = Marshal.SizeOf(typeof(N.MONITORINFOEX)) };
                        if (N.GetMonitorInfo(N.MonitorFromPoint(new POINT { X = (r.L + r.R) / 2, Y = (r.T + r.B) / 2 }, 2), ref i)) Marshal.StructureToPtr(i.Work, lp, false);
                    }
                    done = true; return IntPtr.Zero;
                }
                if (m == 0x86) { done = true; return DefWindowProc(w, m, wp, new IntPtr(-1)); }   // never let Windows paint its own title bar
                if (m == 0x84)
                {
                    long l = lp.ToInt64(); int x = (short)(l & 0xFFFF), y = (short)(l >> 16 & 0xFFFF); RECT r = N.Rect(w);
                    if (!N.IsZoomed(w))
                    {
                        int b = 6; bool le = x < r.L + b, ri = x >= r.R - b, up = y < r.T + b, lo = y >= r.B - b;
                        int hit = up ? (le ? 13 : ri ? 14 : 12) : lo ? (le ? 16 : ri ? 17 : 15) : le ? 10 : ri ? 11 : 0; if (hit != 0) { done = true; return new IntPtr(hit); }
                    }
                    if (View.Caption(View.PointFromScreen(new Point(x, y)))) { done = true; return new IntPtr(2); }
                }
                if (m == 0x7E) Dispatcher.BeginInvoke(new Action(View.ScreensChanged), DispatcherPriority.Background);
            }
            catch (Exception e) { Log.Write("settings message: " + e.Message); }
            return IntPtr.Zero;
        }
    }

    // ================================================================ motion and small controls
    static class SetMo
    {
        public static bool Force;   // tests only: animate although nothing is on screen
        public static bool Off { get { return Config.Now.AnimationMs == 0 || App.Preview && !Force; } }
        static readonly IEasingFunction soft = new QuarticEase { EasingMode = EasingMode.EaseOut }, bounce = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.42 };
        public static double Pace { get { return Ui.Clamp(Config.Now.AnimationMs / 190.0, 0.6, 1.6); } }
        public static void To(DependencyObject o, DependencyProperty p, double v, int ms, bool spring)
        {
            var a = (IAnimatable)o; if (Off || ms == 0) { a.BeginAnimation(p, null); o.SetValue(p, v); return; }
            a.BeginAnimation(p, new DoubleAnimation(v, new Duration(TimeSpan.FromMilliseconds(ms * Pace))) { EasingFunction = spring ? bounce : soft });
        }
        public static void Tint(SolidColorBrush b, Color c, int ms) { if (Off) { b.BeginAnimation(SolidColorBrush.ColorProperty, null); b.Color = c; } else b.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(c, Ui.Ms(ms))); }
        // Fades and slides something in; the values fall back to rest when it is done.
        public static void Enter(FrameworkElement e, double dy, int wait)
        {
            if (Off) return; int ms = (int)(190 * Pace); var t = new TranslateTransform(); e.RenderTransform = t; Ui.Fade(e, 0, 1, wait / 2, ms); t.BeginAnimation(TranslateTransform.YProperty, Ui.Spring(dy, 0, wait / 3, (int)(ms * 1.7)));
        }
    }

    static class SetPaint
    {
        public static SolidColorBrush Accent = new SolidColorBrush(), Ink = new SolidColorBrush();   // Ink = readable on the accent; both glide when the accent changes
        public static readonly Brush Card = Ui.B(20, 255, 255, 255), Rim = Ui.B(30, 255, 255, 255), Hair = Ui.B(20, 255, 255, 255), Quiet = Ui.B(180, 255, 255, 255), Well = Ui.B(26, 255, 255, 255), Soft = Ui.B(112, 255, 255, 255), Danger = Ui.B(255, 255, 138, 128), Good = Ui.B(255, 143, 227, 169); public static Brush Panel { get { return Ui.B(252, 37, 39, 48); } }
        public static void Fresh() { Accent = new SolidColorBrush(Ui.Accent); Ink = new SolidColorBrush(On(Ui.Accent)); }
        public static Color On(Color c) { return Themes.Ink(c); }
        public static void Glide() { SetMo.Tint(Accent, Ui.Accent, 260); SetMo.Tint(Ink, On(Ui.Accent), 260); }
        public static ToolTip Tip(string s) { return new ToolTip { Content = Ui.T(s, 12, null, false), Background = Panel, BorderBrush = Ui.Line, Foreground = Ui.White, Padding = new Thickness(8, 4, 8, 5), HasDropShadow = false }; }
        public static TextBlock Icon(string g, double size, Brush b) { var t = Ui.I(g, size); if (b != null) t.Foreground = b; return t; }
        public static TextBlock Wrap(string s, double size, Brush b, bool bold) { var t = Ui.T(s, size, b, bold); t.TextWrapping = TextWrapping.Wrap; t.TextTrimming = TextTrimming.None; return t; }
    }

    // Anything you can press: soft hover, a light push, Enter and Space, and a ring when you arrive by keyboard.
    class SetTap : Border
    {
        readonly SolidColorBrush bg; readonly Color rest, over; readonly ScaleTransform push = new ScaleTransform(1, 1); public Action Go; bool down; public bool Pushes = true;
        public SetTap(UIElement c, Action go, byte idle, byte hover)
        {
            Child = c; Go = go; rest = Color.FromArgb(Math.Max((byte)1, idle), 255, 255, 255); over = Color.FromArgb(hover, 255, 255, 255); bg = new SolidColorBrush(rest); Background = bg; CornerRadius = new CornerRadius(7);
            BorderThickness = new Thickness(1); BorderBrush = Brushes.Transparent; Focusable = true; FocusVisualStyle = null; RenderTransformOrigin = new Point(0.5, 0.5); RenderTransform = push;
        }
        void Press(bool on) { down = on; if (Pushes) { SetMo.To(push, ScaleTransform.ScaleXProperty, on ? 0.965 : 1, on ? 90 : 260, !on); SetMo.To(push, ScaleTransform.ScaleYProperty, on ? 0.965 : 1, on ? 90 : 260, !on); } }
        protected override void OnMouseEnter(MouseEventArgs e) { SetMo.Tint(bg, over, 100); }
        protected override void OnMouseLeave(MouseEventArgs e) { SetMo.Tint(bg, rest, 180); if (down) Press(false); }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { e.Handled = true; Press(true); Focus(); }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { e.Handled = true; if (!down) return; Press(false); if (Go != null) Go(); }
        protected override void OnKeyDown(KeyEventArgs e) { if ((e.Key == Key.Enter || e.Key == Key.Space) && e.OriginalSource == this && Go != null) { e.Handled = true; Go(); } else base.OnKeyDown(e); }
        protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e) { base.OnGotKeyboardFocus(e); if (e.NewFocus == this && InputManager.Current.MostRecentInputDevice is KeyboardDevice) BorderBrush = Ui.B(170, 255, 255, 255); }
        protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e) { base.OnLostKeyboardFocus(e); BorderBrush = Brushes.Transparent; }
        public static SetTap Button(string text, Action go, int kind)   // 0 quiet, 1 main, 2 careful
        {
            var t = Ui.T(text, 12.5, kind == 1 ? SetPaint.Ink : kind == 2 ? SetPaint.Danger : null, kind == 1); t.HorizontalAlignment = HorizontalAlignment.Center;
            var b = new SetTap(kind == 1 ? (UIElement)new Border { Background = SetPaint.Accent, CornerRadius = new CornerRadius(6), Child = t, Padding = new Thickness(13, 5, 13, 6) } : t, go, 24, 42) { VerticalAlignment = VerticalAlignment.Center, Padding = kind == 1 ? new Thickness(0) : new Thickness(12, 4, 12, 5) }; return b;
        }
        public static SetTap Glyph(string g, string tip, Action go, double size) { return new SetTap(Ui.I(g, size), go, 1, 32) { Width = 32, Height = 30, ToolTip = SetPaint.Tip(tip) }; }
    }

    // A switch, drawn in one piece. The row it stands in does the clicking.
    class SetToggle : FrameworkElement
    {
        public static readonly DependencyProperty AtProperty = DependencyProperty.Register("At", typeof(double), typeof(SetToggle), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
        static readonly DependencyProperty RingProperty = DependencyProperty.Register("Ring", typeof(bool), typeof(SetToggle), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));
        static readonly Pen edge = Frozen(Ui.B(70, 255, 255, 255), 1), ring = Frozen(Ui.B(190, 255, 255, 255), 1.5), hollow = Frozen(Ui.B(170, 255, 255, 255), 2); static readonly Brush off = Ui.B(16, 255, 255, 255);
        static Pen Frozen(Brush b, double w) { var p = new Pen(b, w); p.Freeze(); return p; }
        readonly Func<bool> get; readonly Action<bool> set; readonly bool live;
        public SetToggle(Func<bool> g, Action<bool> s) { get = g; set = s; live = s != null; Width = 48; Height = 26; Focusable = live; FocusVisualStyle = null; Opacity = live ? 1 : 0.45; SetValue(AtProperty, g() ? 1.0 : 0.0); VerticalAlignment = VerticalAlignment.Center; }
        public void Flip() { if (!live) return; try { set(!get()); } catch (Exception e) { Log.Write("setting: " + e.Message); } if (!App.Preview) KeySound.Ui(get() ? "on" : "off"); Show(); }
        public void Show() { SetMo.To(this, AtProperty, get() ? 1 : 0, 300, true); }
        // Most rows listen for the whole row. A switch that stands beside something else has to hear the click itself. When the row took the press, this never comes, so it is never switched twice.
        bool press; protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { press = live; base.OnMouseLeftButtonDown(e); } protected override void OnMouseLeave(MouseEventArgs e) { press = false; base.OnMouseLeave(e); }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (!press) { base.OnMouseLeftButtonUp(e); return; } press = false; e.Handled = true; Flip(); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.Key == Key.Space || e.Key == Key.Enter) { e.Handled = true; Flip(); } }
        protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e) { SetValue(RingProperty, InputManager.Current.MostRecentInputDevice is KeyboardDevice); }
        protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e) { SetValue(RingProperty, false); }
        protected override void OnRender(DrawingContext d)
        {
            double a = (double)GetValue(AtProperty), k = Ui.Clamp(a, 0, 1); var r = new Rect(1, 1, 46, 24); d.DrawRoundedRectangle(off, edge, new Rect(1.5, 1.5, 45, 23), 11.5, 11.5);
            if (k > 0) { d.PushOpacity(k); d.DrawRoundedRectangle(SetPaint.Accent, null, r, 12, 12); d.Pop(); }
            double stretch = 2.2 * Math.Sin(Math.PI * k), x = Ui.Clamp(13 + 22 * a, 11.5, 36.5); if (k < 1) { d.PushOpacity(1 - k); d.DrawEllipse(null, hollow, new Point(x, 13), 6.2 + stretch, 6.2); d.Pop(); }   // off: an empty ring
            if (k > 0) { d.PushOpacity(k); d.DrawRoundedRectangle(SetPaint.Ink, null, new Rect(x - 9 - stretch, 4, 18 + 2 * stretch, 18), 9, 9); var tick = new Pen(SetPaint.Accent, 2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; d.DrawLine(tick, new Point(x - 3.8, 13.2), new Point(x - 1.2, 15.8)); d.DrawLine(tick, new Point(x - 1.2, 15.8), new Point(x + 4, 10.2)); d.Pop(); }   // on: full, with a tick
            if ((bool)GetValue(RingProperty)) d.DrawRoundedRectangle(null, ring, new Rect(-1.5, -1.5, 51, 29), 14.5, 14.5);
        }
    }

    // A slider in one drawing. It follows the pointer on the screen, not in the window, because some settings move this very window.
    class SetRail : FrameworkElement
    {
        static readonly DependencyProperty AtProperty = DependencyProperty.Register("At", typeof(double), typeof(SetRail), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender)), KnobProperty = DependencyProperty.Register("Knob", typeof(double), typeof(SetRail), new FrameworkPropertyMetadata(7.0, FrameworkPropertyMetadataOptions.AffectsRender));
        static readonly Brush well = Ui.B(38, 255, 255, 255), halo = Ui.B(34, 255, 255, 255), knob = Ui.B(255, 255, 255, 255); static readonly Pen gap = Gap();
        static Pen Gap() { var p = new Pen(Ui.B(255, 34, 36, 45), 2.5); p.Freeze(); return p; }
        readonly double min, max, step; readonly Action<double> live; public Action OnDone; double value, from; int startX; bool drag, ring;
        public Action<double> Label; public string Cap; public double Fat = 32; public Brush Ink; TextBlock sign;   // Cap: a thick one, with this sign inside
        public SetRail(double lo, double hi, double by, double v, Action<double> set, Action end) { min = lo; max = hi; step = by; value = v; live = set; OnDone = end; Height = 26; Focusable = true; FocusVisualStyle = null; SetValue(AtProperty, Part(v)); }
        double Part(double v) { return Ui.Clamp((v - min) / (max - min), 0, 1); }
        double Snap(double v) { return Ui.Clamp(min + Math.Round((v - min) / step) * step, min, max); }
        double Room { get { return Math.Max(1, ActualWidth - 16); } }
        public void Show(double v, bool glide) { if (drag) return; value = v; Paint(glide); }
        void Paint(bool glide) { SetMo.To(this, AtProperty, Part(value), glide ? 240 : 0, false); if (Label != null) Label(value); }
        void Put(double v, bool glide) { v = Snap(v); if (Math.Abs(v - value) < 1e-9) return; value = v; Paint(glide); try { live(v); } catch (Exception e) { Log.Write("setting: " + e.Message); } }
        void End() { if (OnDone != null) try { OnDone(); } catch (Exception e) { Log.Write("setting: " + e.Message); } }
        protected override Size MeasureOverride(Size a) { return Cap != null ? new Size(double.IsInfinity(a.Width) ? 200 : a.Width, Height = Math.Max(26, Fat)) : new Size(double.IsInfinity(a.Width) ? 200 : Math.Min(200, a.Width), 26); }
        protected override void OnMouseEnter(MouseEventArgs e) { SetMo.To(this, KnobProperty, 8, 160, true); }
        protected override void OnMouseLeave(MouseEventArgs e) { if (!drag) SetMo.To(this, KnobProperty, 7, 200, false); }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            e.Handled = true; Focus(); CaptureMouse(); drag = true; Put(min + (max - min) * Ui.Clamp((e.GetPosition(this).X - 8) / Room, 0, 1), true); POINT p; N.GetCursorPos(out p); startX = p.X; from = value; SetMo.To(this, KnobProperty, 9.5, 180, true);
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!drag) return; POINT p; N.GetCursorPos(out p); if (p.X == startX && value == from) return; double k = 1; var s = PresentationSource.FromVisual(this); if (s != null && s.CompositionTarget != null) k = s.CompositionTarget.TransformToDevice.M11; Put(from + (p.X - startX) / k / Room * (max - min), false);
        }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (drag) { e.Handled = true; ReleaseMouseCapture(); } }
        protected override void OnLostMouseCapture(MouseEventArgs e) { if (!drag) return; drag = false; SetMo.To(this, KnobProperty, IsMouseOver ? 8 : 7, 260, true); End(); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            double n = e.Key == Key.Right || e.Key == Key.Up ? 1 : e.Key == Key.Left || e.Key == Key.Down ? -1 : 0; if (n != 0) { e.Handled = true; Put(value + n * step, true); End(); }
        }
        protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e) { ring = InputManager.Current.MostRecentInputDevice is KeyboardDevice; InvalidateVisual(); }
        protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e) { ring = false; InvalidateVisual(); }
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth; if (w < 24) return; if (Cap != null) { Thick(d, w); return; } double x = 8 + (w - 16) * (double)GetValue(AtProperty), k = (double)GetValue(KnobProperty); d.DrawRectangle(Ui.Clear, null, new Rect(0, 0, w, 26));
            d.DrawRoundedRectangle(well, null, new Rect(2, 11, w - 4, 4), 2, 2); d.DrawRoundedRectangle(SetPaint.Accent, null, new Rect(2, 11, Math.Max(4, x - 2), 4), 2, 2);
            if (ring) d.DrawEllipse(halo, null, new Point(x, 13), 13, 13); d.DrawEllipse(knob, gap, new Point(x, 13), k, k);
        }
        void Thick(DrawingContext d, double w)
        {
            double h = Fat, to = h + (w - h) * (double)GetValue(AtProperty); d.DrawRectangle(Ui.Clear, null, new Rect(0, 0, w, Math.Max(26, h))); d.PushTransform(new TranslateTransform(0, (Math.Max(26, h) - h) / 2)); var all = new RectangleGeometry(new Rect(0, 0, w, h), h / 2, h / 2); d.PushClip(all); d.DrawRectangle(well, null, new Rect(0, 0, w, h)); d.DrawRoundedRectangle(Ink ?? knob, null, new Rect(-h, 0, to + h, h), h / 2, h / 2); d.Pop(); d.DrawRoundedRectangle(null, new Pen(ring ? SetPaint.Accent : Ui.B(30, 255, 255, 255), ring ? 2 : 1), new Rect(0.5, 0.5, w - 1, h - 1), h / 2, h / 2);
            if (h < 24) { d.Pop(); return; } if (sign == null) sign = Ui.I(Cap, 14); var t = new FormattedText(Cap, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(sign.FontFamily, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), 14, Ui.B(215, 28, 30, 38)); d.DrawText(t, new Point((h - t.Width) / 2 + 1, (h - t.Height) / 2)); d.Pop();
        }
    }

    // Two to five choices side by side; the highlight glides to the chosen one.
    class SetPick : Border
    {
        readonly UniformGrid grid = new UniformGrid { Rows = 1 }; readonly Border mark; readonly TranslateTransform at = new TranslateTransform(); readonly List<TextBlock> texts = new List<TextBlock>(); readonly Action<int> pick; int now;
        public SetPick(string[] names, int chosen, Action<int> go, double side = 13)
        {
            now = chosen; pick = go; Background = SetPaint.Well; CornerRadius = new CornerRadius(8); Padding = new Thickness(3); VerticalAlignment = VerticalAlignment.Center; Focusable = true; FocusVisualStyle = null; BorderThickness = new Thickness(1); BorderBrush = Brushes.Transparent;
            mark = new Border { Background = SetPaint.Accent, CornerRadius = new CornerRadius(6), HorizontalAlignment = HorizontalAlignment.Left, RenderTransform = at, Visibility = chosen < 0 ? Visibility.Collapsed : Visibility.Visible };
            for (int i = 0; i < names.Length; i++)
            {
                int n = i; var t = Ui.T(names[i], 12.5, i == chosen ? SetPaint.Ink : Ui.White, false); t.HorizontalAlignment = HorizontalAlignment.Center; texts.Add(t);
                var b = new Border { Child = t, Background = Ui.Clear, Padding = new Thickness(side, 4, side, 5) }; b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Choose(n); }; grid.Children.Add(b);
            }
            var g = new Grid(); g.Children.Add(mark); g.Children.Add(grid); Child = g; g.SizeChanged += delegate { Place(false); };
        }
        void Place(bool glide) { double w = grid.ActualWidth / Math.Max(1, texts.Count); if (w <= 0) return; mark.Width = w; SetMo.To(at, TranslateTransform.XProperty, w * Math.Max(0, now), glide ? 280 : 0, glide); }
        void Choose(int n) { if (n < 0 || n >= texts.Count || n == now) return; Show(n); try { pick(n); } catch (Exception e) { Log.Write("setting: " + e.Message); } }
        public void Show(int n) { if (n == now) return; bool was = now >= 0; now = n; mark.Visibility = n < 0 ? Visibility.Collapsed : Visibility.Visible; for (int i = 0; i < texts.Count; i++) texts[i].Foreground = i == n ? SetPaint.Ink : Ui.White; Place(was); }
        protected override void OnKeyDown(KeyEventArgs e) { int d = e.Key == Key.Right ? 1 : e.Key == Key.Left ? -1 : 0; if (d != 0) { e.Handled = true; Choose(now + d); } }
        protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e) { if (InputManager.Current.MostRecentInputDevice is KeyboardDevice) BorderBrush = Ui.B(170, 255, 255, 255); }
        protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e) { BorderBrush = Brushes.Transparent; }
    }

    // A longer list of choices that unfolds below its button.
    class SetDrop : SetTap
    {
        readonly TextBlock label; readonly string[] names; readonly Action<int> pick; int now; Popup pop; DateTime shut;
        public SetDrop(string[] list, int chosen, Action<int> go) : base(null, null, 24, 42)
        {
            names = list; now = chosen; pick = go; label = Ui.T(chosen >= 0 ? list[chosen] : "Choose", 12.5, null, false); label.MaxWidth = 210; Pushes = false; Padding = new Thickness(12, 4, 10, 5); VerticalAlignment = VerticalAlignment.Center;
            var g = new DockPanel(); var c = SetPaint.Icon("\uE70D", 9, Ui.Dim).At(12, 1, 0, 0); DockPanel.SetDock(c, Edge.Right); g.Children.Add(c); g.Children.Add(label); Child = g; Go = Open;
        }
        public FrameworkElement List(double width)
        {
            var s = new StackPanel(); SetTap here = null;
            for (int i = 0; i < names.Length; i++)
            {
                int n = i; var row = new DockPanel(); var tick = SetPaint.Icon("\uE73E", 11, i == now ? (Brush)SetPaint.Accent : Brushes.Transparent).At(10, 0, 0, 0); DockPanel.SetDock(tick, Edge.Right); row.Children.Add(tick); row.Children.Add(Ui.T(names[i], 12.5, null, false));
                var b = new SetTap(row, delegate { if (pop != null) pop.IsOpen = false; if (n == now) return; now = n; label.Text = names[n]; try { pick(n); } catch (Exception e) { Log.Write("setting: " + e.Message); } }, 1, 30) { Padding = new Thickness(9, 5, 9, 6), Pushes = false }; s.Children.Add(b); if (i == now) here = b;
            }
            var v = new SetScroll(s) { MaxHeight = 300 }; v.Loaded += delegate { if (here == null) return; v.Reveal(here, false); here.Focus(); };
            var card = new Border { Child = v, Width = width, Background = SetPaint.Panel, BorderBrush = Ui.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(5) }; System.Windows.Documents.TextElement.SetForeground(card, Ui.White); System.Windows.Documents.TextElement.SetFontFamily(card, Ui.Font);
            card.KeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == Key.Escape && pop != null) { e.Handled = true; pop.IsOpen = false; Focus(); } else if (e.Key == Key.Down || e.Key == Key.Up) { e.Handled = true; var f = Keyboard.FocusedElement as UIElement; if (f != null) f.MoveFocus(new TraversalRequest(e.Key == Key.Down ? FocusNavigationDirection.Next : FocusNavigationDirection.Previous)); } }; return card;
        }
        void Open()
        {
            if ((DateTime.Now - shut).TotalMilliseconds < 220) return; double w = Math.Max(ActualWidth, 170); var c = List(w); var t = new TranslateTransform(0, -6); c.RenderTransform = t; c.Margin = new Thickness(0, 4, 0, 8);
            pop = new Popup { PlacementTarget = this, Placement = PlacementMode.Bottom, HorizontalOffset = ActualWidth - w, StaysOpen = false, AllowsTransparency = true, Child = c }; pop.Closed += delegate { shut = DateTime.Now; pop = null; };
            pop.IsOpen = true; if (!SetMo.Off) { Ui.Fade(c, 0, 1, 0, 130); t.BeginAnimation(TranslateTransform.YProperty, Ui.From(-6, 0, 0, 240)); } else t.Y = 0;
        }
    }

    class SetField : Border
    {
        public readonly TextBox Box; public bool Bare; readonly TextBlock ghost; readonly SolidColorBrush rim = new SolidColorBrush(Color.FromArgb(1, 255, 255, 255)); string last;
        public SetField(string text, string hint, string icon, Action<string> commit, bool onLeave)
        {
            last = text ?? ""; Box = new TextBox { Text = last, FontSize = 13, Foreground = Ui.White, CaretBrush = Ui.White, SelectionBrush = Ui.B(255, 120, 150, 210), Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(0, 5, 0, 6), FontFamily = Ui.Font, ContextMenu = null, FocusVisualStyle = null, VerticalContentAlignment = VerticalAlignment.Center };
            ghost = Ui.T(hint, 13, SetPaint.Soft, false).At(2, 0, 0, 1); ghost.IsHitTestVisible = false; ghost.Visibility = last == "" ? Visibility.Visible : Visibility.Collapsed;
            var g = new DockPanel(); if (icon != null) { var i = SetPaint.Icon(icon, 12, Ui.Dim).At(0, 0, 8, 0); DockPanel.SetDock(i, Edge.Left); g.Children.Add(i); } var both = new Grid(); both.Children.Add(ghost); both.Children.Add(Box); g.Children.Add(both);
            Child = g; Background = SetPaint.Well; CornerRadius = new CornerRadius(7); Padding = new Thickness(9, 0, 9, 0); BorderThickness = new Thickness(1); BorderBrush = rim; VerticalAlignment = VerticalAlignment.Center; Cursor = Cursors.IBeam;
            Box.TextChanged += delegate { ghost.Visibility = Box.Text == "" ? Visibility.Visible : Visibility.Collapsed; };
            Box.GotKeyboardFocus += delegate { if (!Bare) SetMo.Tint(rim, Color.FromArgb(120, 255, 255, 255), 120); };   // Bare: something around it is the frame
            Action send = delegate { string s = Box.Text.Trim(); if (s == last || commit == null) return; last = s; commit(s); };
            Box.LostKeyboardFocus += delegate { SetMo.Tint(rim, Color.FromArgb(1, 255, 255, 255), 180); if (onLeave) send(); }; Box.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter && commit != null) { e.Handled = true; send(); } };
            MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Box.Focus(); };
        }
        public void Clear() { Box.Text = ""; last = ""; } public void Hint(string s) { ghost.Text = s; }
    }

    // Glides to where the wheel points; a slim bar shows only when there is more.
    class SetScroll : Grid
    {
        static readonly DependencyProperty Pos = DependencyProperty.Register("Pos", typeof(double), typeof(SetScroll), new PropertyMetadata(0.0, delegate(DependencyObject o, DependencyPropertyChangedEventArgs e) { ((SetScroll)o).view.ScrollToVerticalOffset((double)e.NewValue); }));
        readonly ScrollViewer view; readonly Border thumb, grip; readonly TranslateTransform at = new TranslateTransform(); double target, y0, o0; int run; bool gliding;
        public SetScroll(UIElement c)
        {
            view = new ScrollViewer { Content = c, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
            thumb = new Border { Width = 4, CornerRadius = new CornerRadius(2), Background = Ui.B(255, 255, 255, 255), Opacity = 0.22, HorizontalAlignment = HorizontalAlignment.Right }; grip = new Border { Child = thumb, Width = 12, Padding = new Thickness(0, 0, 3, 0), Background = Ui.Clear, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, RenderTransform = at, Visibility = Visibility.Collapsed };
            Children.Add(view); Children.Add(grip);
            view.ScrollChanged += delegate { double h = view.ViewportHeight; bool more = view.ScrollableHeight > 0.5; if (!gliding) target = view.VerticalOffset; if (Moved != null) Moved(view.VerticalOffset); grip.Visibility = more ? Visibility.Visible : Visibility.Collapsed; if (!more) return; grip.Height = Math.Max(30, h * h / view.ExtentHeight); at.Y = (h - grip.Height) * view.VerticalOffset / view.ScrollableHeight; };
            view.PreviewMouseWheel += delegate(object s, MouseWheelEventArgs e) { if (view.ScrollableHeight < 0.5) return; e.Handled = true; Go(target - e.Delta * 0.95, true); };
            grip.MouseEnter += delegate { SetMo.To(thumb, OpacityProperty, 0.5, 120, false); }; grip.MouseLeave += delegate { if (!grip.IsMouseCaptured) SetMo.To(thumb, OpacityProperty, 0.22, 260, false); };
            grip.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; grip.CaptureMouse(); y0 = e.GetPosition(this).Y; o0 = view.VerticalOffset; };
            grip.MouseMove += delegate(object s, MouseEventArgs e) { if (grip.IsMouseCaptured) Go(o0 + (e.GetPosition(this).Y - y0) * view.ScrollableHeight / Math.Max(1, view.ViewportHeight - grip.Height), false); };
            grip.MouseLeftButtonUp += delegate { grip.ReleaseMouseCapture(); SetMo.To(thumb, OpacityProperty, grip.IsMouseOver ? 0.5 : 0.22, 260, false); };
        }
        public void Go(double y, bool smooth)
        {
            target = Ui.Clamp(y, 0, view.ScrollableHeight); int n = ++run; BeginAnimation(Pos, null); SetValue(Pos, view.VerticalOffset); gliding = false;
            if (!smooth || SetMo.Off) { SetValue(Pos, target); view.ScrollToVerticalOffset(target); return; }
            gliding = true; var a = Ui.Ease(target, 260); a.Completed += delegate { if (n == run) gliding = false; }; BeginAnimation(Pos, a);
        }
        public double Offset { get { return view.VerticalOffset; } }
        public Action<double> Moved; public void Into(double y, double h) { if (y < target) Go(y, true); else if (y + h > target + view.ViewportHeight) Go(y + h - view.ViewportHeight, true); }   // just far enough
        public void Reveal(FrameworkElement e, bool smooth)
        {
            try { view.UpdateLayout(); double y = e.TransformToAncestor((Visual)view.Content).Transform(new Point()).Y; Go(y - Math.Max(0, (view.ViewportHeight - e.ActualHeight) / 2), smooth); } catch (InvalidOperationException) { }
        }
    }

    // One setting: icon, title, explanation, control. When it gets narrow the control moves below the text.
    class SetLine : Panel
    {
        FrameworkElement control; readonly FrameworkElement icon; readonly StackPanel text = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; public readonly TextBlock Title, Sub; public string Key; bool low, stretch; readonly SolidColorBrush bg = new SolidColorBrush(Color.FromArgb(1, 255, 255, 255)); public Action Tap;
        const double Side = 16; double Lead { get { return icon == null ? 0 : 46; } }
        public SetLine(object glyph, string title, string sub, FrameworkElement ctl)
        {
            Key = title; icon = glyph as FrameworkElement ?? (glyph == null ? null : SetHalo.Sign((string)glyph)); control = ctl; Background = bg; MinHeight = 56; ClipToBounds = true;
            FocusVisualStyle = null; Title = Ui.T(title, 14, null, false); Sub = SetPaint.Wrap(sub ?? "", 12.5, SetPaint.Quiet, false).At(0, 2, 0, 0); if (string.IsNullOrEmpty(sub)) Sub.Visibility = Visibility.Collapsed; text.Children.Add(Title); text.Children.Add(Sub);
            if (icon != null) Children.Add(icon); Children.Add(text); if (ctl != null) Children.Add(ctl); stretch = ctl is SetRail || ctl is SetField || ctl != null && Equals(ctl.Tag, "wide");
            var t = ctl as SetToggle; if (t != null) Tap = t.Flip;
        }
        public void Beside2(FrameworkElement e) { control = e; Children.Add(e); InvalidateMeasure(); }   // for a line that was made without one
        public void Beside(FrameworkElement e) { Children.Remove(control); e.Margin = new Thickness(6, 0, -8, 0); control = Ui.Row(control, e); Children.Add(control); InvalidateMeasure(); }   // one more thing at the right end
        public void Say(string s) { Sub.Text = s ?? ""; Sub.Visibility = string.IsNullOrEmpty(s) ? Visibility.Collapsed : Visibility.Visible; }
        protected override Size MeasureOverride(Size a)
        {
            double w = double.IsInfinity(a.Width) ? 600 : a.Width, inner = Math.Max(10, w - 2 * Side - Lead); if (icon != null) icon.Measure(new Size(40, 60)); double cw = 0; low = false;
            if (control != null) { control.Measure(new Size(inner, double.PositiveInfinity)); cw = control.DesiredSize.Width; Title.Measure(new Size(400, 40)); low = cw > 0 && inner - cw - 18 < Math.Min(Title.DesiredSize.Width + 4, 190) || cw > 120 && inner - cw - 18 < 150; }
            text.Measure(new Size(low || cw == 0 ? inner : inner - cw - 18, double.PositiveInfinity)); double h = text.DesiredSize.Height; if (low) h += 8 + control.DesiredSize.Height; else if (control != null) h = Math.Max(h, control.DesiredSize.Height); return new Size(w, Math.Max(MinHeight, h + 20));
        }
        protected override Size ArrangeOverride(Size s)
        {
            double x = Side + Lead, inner = Math.Max(10, s.Width - 2 * Side - Lead), th = text.DesiredSize.Height; if (!low) { if (icon != null) icon.Arrange(new Rect(Side, 0, Math.Max(24, icon.DesiredSize.Width), s.Height)); double cw = control == null ? 0 : control.DesiredSize.Width; text.Arrange(new Rect(x, (s.Height - th) / 2, Math.Max(10, inner - (cw > 0 ? cw + 18 : 0)), th)); if (control != null) control.Arrange(new Rect(s.Width - Side - cw, 0, cw, s.Height)); return s; }
            double ch = control.DesiredSize.Height, top = (s.Height - th - 8 - ch) / 2; if (icon != null) { double ih = Math.Max(th, icon.DesiredSize.Height); icon.Arrange(new Rect(Side, top - (ih - th) / 2, Math.Max(24, icon.DesiredSize.Width), ih)); } text.Arrange(new Rect(x, top, inner, th)); control.Arrange(new Rect(x, top + th + 8, stretch ? inner : Math.Min(inner, control.DesiredSize.Width), ch)); return s;
        }
        bool down; protected override void OnMouseEnter(MouseEventArgs e) { if (Tap != null) SetMo.Tint(bg, Color.FromArgb(13, 255, 255, 255), 100); }
        protected override void OnMouseLeave(MouseEventArgs e) { down = false; if (Tap != null) SetMo.Tint(bg, Color.FromArgb(1, 255, 255, 255), 180); }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { down = true; }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (!down || Tap == null) return; down = false; e.Handled = true; Tap(); }
        protected override void OnKeyDown(KeyEventArgs e) { if (Tap != null && e.OriginalSource == this && (e.Key == System.Windows.Input.Key.Enter || e.Key == System.Windows.Input.Key.Space)) { e.Handled = true; Tap(); } else base.OnKeyDown(e); }
        protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e) { base.OnGotKeyboardFocus(e); if (e.NewFocus == this && InputManager.Current.MostRecentInputDevice is KeyboardDevice) SetMo.Tint(bg, Color.FromArgb(34, 255, 255, 255), 100); }
        protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e) { base.OnLostKeyboardFocus(e); if (Focusable) SetMo.Tint(bg, Color.FromArgb(1, 255, 255, 255), 160); }
        public void Flash() { if (SetMo.Off) return; var a = new ColorAnimationUsingKeyFrames { Duration = Ui.Ms(1300), FillBehavior = FillBehavior.Stop }; a.KeyFrames.Add(new LinearColorKeyFrame(Color.FromArgb(46, 255, 255, 255), KeyTime.FromPercent(0.14))); a.KeyFrames.Add(new LinearColorKeyFrame(Color.FromArgb(46, 255, 255, 255), KeyTime.FromPercent(0.45))); a.KeyFrames.Add(new LinearColorKeyFrame(Color.FromArgb(1, 255, 255, 255), KeyTime.FromPercent(1))); bg.BeginAnimation(SolidColorBrush.ColorProperty, a); }
    }
}

namespace Halo
{
    // ================================================================ Windows: everything read or changed goes through here, so tests can put a fake in its place
    class SetMode { public int W, H, Hz, Turn = -1; public string Size { get { return W + " \u00D7 " + H; } } public bool Same(SetMode o) { return o != null && W == o.W && H == o.H && Hz == o.Hz; } }
    partial class SetScreen { public string Dev = "", Name = ""; public RECT Full; public bool Primary; public SetMode Now = new SetMode(); public List<SetMode> Modes = new List<SetMode>(); }
    partial interface ISetSystem   // the rest is in SettingsMore.cs
    {
        object Get(string key, string name);
        void Put(string key, string name, object v, RegistryValueKind kind);   // HKCU only
        void ThemeChanged();
        int Mode(string dev, SetMode m, uint flags);                            // null = back to the saved mode; 0 = done
        int Place(List<SetSpot> l, string main);                                // where the monitors stand; 0 = done
        Guid Plan(); void SetPlan(Guid g); uint PowerGet(Guid group, Guid what); void PowerPut(Guid group, Guid what, uint seconds);
        void Run(string file, string args);
    }

    partial class SetSystem : ISetSystem
    {
        public static ISetSystem Now = new SetSystem();
        static void Guard() { if (App.Preview) throw new InvalidOperationException("a preview never changes a setting"); }
        public object Get(string key, string name) { using (var k = Open(key)) return k == null ? null : k.GetValue(name); }
        public static RegistryKey Open(string key) { return (key.StartsWith("HKLM\\") ? Registry.LocalMachine : Registry.CurrentUser).OpenSubKey(key.Substring(5)); }
        public void Put(string key, string name, object v, RegistryValueKind kind) { Guard(); if (!key.StartsWith("HKCU\\")) throw new UnauthorizedAccessException(key); using (var k = Registry.CurrentUser.CreateSubKey(key.Substring(5))) k.SetValue(name, v, kind); }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, string l, uint f, uint ms, out IntPtr r);
        public void ThemeChanged() { Guard(); Task.Run(() => { IntPtr r; SendMessageTimeout(new IntPtr(0xFFFF), 0x1A, IntPtr.Zero, "ImmersiveColorSet", 2, 400, out r); }); }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device; public ushort Spec, Driver, Size, Extra; public uint Fields; public int X, Y; public uint Orientation, FixedOutput; public short Color, Duplex, YRes, TT, Collate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Form; public ushort LogPixels; public uint Bits, W, H, Flags, Hz, Icm, Intent, Media, Dither, R1, R2, PanW, PanH;
        }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettingsEx(string dev, int n, ref DEVMODE m, uint f);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsEx(string dev, ref DEVMODE m, IntPtr h, uint f, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsEx(string dev, IntPtr none, IntPtr h, uint f, IntPtr l);
        static DEVMODE Blank() { return new DEVMODE { Size = (ushort)Marshal.SizeOf(typeof(DEVMODE)), Device = "", Form = "" }; }
        internal static int ModeSize { get { return Marshal.SizeOf(typeof(DEVMODE)); } }
        public int Mode(string dev, SetMode m, uint flags)
        {
            Guard(); if (m == null) return ChangeDisplaySettingsEx(dev, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero);
            var d = Blank(); if (!EnumDisplaySettingsEx(dev, -1, ref d, 0)) return -1; d.W = (uint)m.W; d.H = (uint)m.H; d.Hz = (uint)m.Hz; if (m.Turn >= 0) d.Orientation = (uint)m.Turn; d.Fields = 0x80000 | 0x100000 | 0x400000 | 0x80;   // width, height, rate and the present orientation
            return ChangeDisplaySettingsEx(dev, ref d, IntPtr.Zero, flags, IntPtr.Zero);
        }
        public int Place(List<SetSpot> l, string main)
        {
            Guard(); int bad = 0; foreach (SetSpot s in l.OrderBy(x => x.Dev == main ? 0 : 1)) { var d = Blank(); if (!EnumDisplaySettingsEx(s.Dev, -1, ref d, 0)) return -1; d.X = s.X; d.Y = s.Y; d.Fields = 0x20; int r = ChangeDisplaySettingsEx(s.Dev, ref d, IntPtr.Zero, 0x10000001 | (s.Dev == main ? 0x10u : 0), IntPtr.Zero); if (r != 0) bad = r; }   // only the position; all at once at the end
            int end = ChangeDisplaySettingsEx(null, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero); Log.Write("monitors placed: " + string.Join(" ", l.Select(s => s.X + "," + s.Y)) + " result " + bad + "/" + end); return bad != 0 ? bad : end;
        }
        public static List<SetScreen> Screens()
        {
            var names = Names(); var l = new List<SetScreen>();
            foreach (Mon m in N.Monitors())
            {
                var s = new SetScreen { Dev = m.Name, Full = m.Full, Primary = m.Primary }; string n; if (names.TryGetValue(m.Name, out n)) s.Name = n; var d = Blank(); if (EnumDisplaySettingsEx(m.Name, -1, ref d, 0)) s.Now = new SetMode { W = (int)d.W, H = (int)d.H, Hz = (int)d.Hz };
                for (int i = 0; i < 4000; i++) { d = Blank(); if (!EnumDisplaySettingsEx(m.Name, i, ref d, 0)) break; var x = new SetMode { W = (int)d.W, H = (int)d.H, Hz = (int)d.Hz }; if (d.Bits == 32 && x.Hz > 1 && (d.Flags & 2) == 0 && !s.Modes.Exists(x.Same)) s.Modes.Add(x); }
                if (!s.Modes.Exists(s.Now.Same)) s.Modes.Add(s.Now); More(s); l.Add(s);
            }
            return l;
        }
        // The names on the monitors themselves, through the display configuration API.
        [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint f, out int paths, out int modes);
        [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint f, ref int np, [In, Out] byte[] p, ref int nm, [In, Out] byte[] m, IntPtr top);
        [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo([In, Out] byte[] packet);
        static byte[] Ask(int type, int size, byte[] from, int adapter) { var b = new byte[size]; BitConverter.GetBytes(type).CopyTo(b, 0); BitConverter.GetBytes(size).CopyTo(b, 4); Buffer.BlockCopy(from, adapter, b, 8, 12); return DisplayConfigGetDeviceInfo(b) == 0 ? b : null; }
        static string Str(byte[] b, int at, int bytes) { string s = Encoding.Unicode.GetString(b, at, bytes); int z = s.IndexOf('\0'); return (z < 0 ? s : s.Substring(0, z)).Trim(); }
        static Dictionary<string, string> Names()
        {
            var o = new Dictionary<string, string>(); int np, nm; if (GetDisplayConfigBufferSizes(2, out np, out nm) != 0) return o; var p = new byte[np * 72]; var m = new byte[nm * 64]; if (QueryDisplayConfig(2, ref np, p, ref nm, m, IntPtr.Zero) != 0) return o;
            for (int i = 0; i < np; i++) { byte[] src = Ask(1, 84, p, i * 72), dst = Ask(2, 420, p, i * 72 + 20); if (src != null && dst != null) o[Str(src, 20, 64)] = Str(dst, 36, 128); } return o;
        }

        [DllImport("powrprof.dll")] static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr g);
        [DllImport("powrprof.dll")] static extern uint PowerSetActiveScheme(IntPtr root, ref Guid g);
        [DllImport("powrprof.dll")] static extern uint PowerReadACValueIndex(IntPtr root, ref Guid s, ref Guid sub, ref Guid what, out uint v);
        [DllImport("powrprof.dll")] static extern uint PowerWriteACValueIndex(IntPtr root, ref Guid s, ref Guid sub, ref Guid what, uint v);
        [DllImport("powrprof.dll")] static extern uint PowerEnumerate(IntPtr root, IntPtr s, IntPtr sub, uint access, uint i, ref Guid g, ref uint n);
        [DllImport("powrprof.dll", CharSet = CharSet.Unicode)] static extern uint PowerReadFriendlyName(IntPtr root, ref Guid s, IntPtr sub, IntPtr what, StringBuilder b, ref uint n);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);
        public Guid Plan() { IntPtr p; if (PowerGetActiveScheme(IntPtr.Zero, out p) != 0) return Guid.Empty; var g = (Guid)Marshal.PtrToStructure(p, typeof(Guid)); LocalFree(p); return g; }
        public void SetPlan(Guid g) { Guard(); Check(PowerSetActiveScheme(IntPtr.Zero, ref g)); }
        public uint PowerGet(Guid sub, Guid what) { Guid s = Plan(); uint v; Check(PowerReadACValueIndex(IntPtr.Zero, ref s, ref sub, ref what, out v)); return v; }
        public void PowerPut(Guid sub, Guid what, uint v) { Guard(); Guid s = Plan(); Check(PowerWriteACValueIndex(IntPtr.Zero, ref s, ref sub, ref what, v)); Check(PowerSetActiveScheme(IntPtr.Zero, ref s)); }   // activating it again makes the new value count
        static void Check(uint e) { if (e != 0) throw new System.ComponentModel.Win32Exception((int)e); }
        public static List<KeyValuePair<Guid, string>> Plans()
        {
            var l = new List<KeyValuePair<Guid, string>>(); for (uint i = 0; i < 40; i++) { Guid g = Guid.Empty; uint n = 16; if (PowerEnumerate(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 16, i, ref g, ref n) != 0) break; var b = new StringBuilder(512); n = 1024; string s = PowerReadFriendlyName(IntPtr.Zero, ref g, IntPtr.Zero, IntPtr.Zero, b, ref n) == 0 ? b.ToString() : g.ToString(); l.Add(new KeyValuePair<Guid, string>(g, s)); } return l;
        }
        public void Run(string file, string args) { Guard(); System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(file, args ?? "") { UseShellExecute = true }); }
    }

    // A new display mode is only tried out: it is not saved until you say so, and goes back by itself. After a crash or restart Windows uses the old one.
    class SetTrial
    {
        readonly ISetSystem sys; public string Dev; public SetMode Mode; public bool Open; public DateTime Until; public const int Seconds = 15; List<SetSpot> old; string oldMain; Action undo; public SetTrial(ISetSystem s) { sys = s; }
        public bool Try(string dev, SetMode m, DateTime now)
        {
            if (Open) Back(); if (sys.Mode(dev, m, 2) != 0) return false;   // 2 = only test it
            Dev = dev; Mode = m; if (sys.Mode(dev, m, 0) != 0) { sys.Mode(dev, null, 0); return false; } Open = true; Until = now.AddSeconds(Seconds); return true;
        }
        public bool TryAny(Func<bool> go, Action back, DateTime now) { if (Open) Back(); if (!go()) return false; undo = back; Open = true; Until = now.AddSeconds(Seconds); return true; }   // scale, direction, HDR
        public bool TryPlaces(List<SetSpot> was, string wasMain, List<SetSpot> want, string main, DateTime now) { if (Open) Back(); if (sys.Place(want, main) != 0) { sys.Place(was, wasMain); return false; } old = was; oldMain = wasMain; Open = true; Until = now.AddSeconds(Seconds); return true; }
        public int Left(DateTime now) { return Math.Max(0, (int)Math.Ceiling((Until - now).TotalSeconds)); }
        public bool Tick(DateTime now) { if (!Open || now < Until) return false; Back(); return true; }   // true = time was up and it went back
        public bool Keep() { if (!Open) return false; Open = false; if (undo != null) { undo = null; return true; } if (old != null) { old = null; return true; } if (sys.Mode(Dev, Mode, 1) == 0) return true; sys.Mode(Dev, null, 0); return false; }   // 1 = save it
        public void Back() { if (!Open) return; Open = false; if (undo != null) { Action u = undo; undo = null; u(); return; } if (old != null) { var l = old; old = null; sys.Place(l, oldMain); return; } sys.Mode(Dev, null, 0); }
    }

    class SetBoot
    {
        const string Base = "Software\\Microsoft\\Windows\\CurrentVersion\\"; public string Value = "", Name = "", File = "", State = ""; public bool On, Mine, Store;   // Mine: this user's own entry, the only kind that can be changed without administrator rights
        // Byte 0 odd = off. Task Manager writes 02 or 03 (06 or 07 for entries of its own kind) and, when switching off, the moment in the last eight bytes.
        public static bool IsOn(object v) { var b = v as byte[]; return b == null || b.Length == 0 || (b[0] & 1) == 0; }
        public static byte[] Bytes(object old, bool on, DateTime when)
        {
            var o = old as byte[]; bool six = o != null && o.Length > 0 && (o[0] & 4) != 0; var b = new byte[12]; b[0] = (byte)((six ? 6 : 2) | (on ? 0 : 1)); if (!on) BitConverter.GetBytes(when.ToFileTimeUtc()).CopyTo(b, 4); return b;
        }
        public void Set(bool on) { if (!Mine) throw new UnauthorizedAccessException(Value); ISetSystem s = SetSystem.Now; if (Store) { s.Put(State, "State", on ? 2 : 1, RegistryValueKind.DWord); On = on; return; } s.Put(State, Value, Bytes(s.Get(State, Value), on, DateTime.UtcNow), RegistryValueKind.Binary); On = on; }
        public static List<SetBoot> Read()
        {
            var l = new List<SetBoot>(); string ok = Base + "Explorer\\StartupApproved\\";
            FromKey(l, "HKCU\\" + Base + "Run", "HKCU\\" + ok + "Run", true); FromKey(l, "HKLM\\" + Base + "Run", "HKLM\\" + ok + "Run", false); FromKey(l, "HKLM\\Software\\WOW6432Node\\Microsoft\\Windows\\CurrentVersion\\Run", "HKLM\\" + ok + "Run32", false);
            FromFolder(l, Environment.SpecialFolder.Startup, "HKCU\\" + ok + "StartupFolder", true); FromFolder(l, Environment.SpecialFolder.CommonStartup, "HKLM\\" + ok + "StartupFolder", false); try { l.AddRange(SetStore.Boots()); } catch (Exception e) { Log.Write("store startup: " + e.Message); }
            return l.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        static void FromKey(List<SetBoot> l, string run, string state, bool mine)
        {
            using (var k = SetSystem.Open(run)) if (k != null) foreach (string n in k.GetValueNames())
                    { string cmd = Environment.ExpandEnvironmentVariables(k.GetValue(n) as string ?? ""), f, a; if (n == "" || cmd == "" || mine && n == "Halo") continue; SetApp.Split(cmd, System.IO.File.Exists, out f, out a); l.Add(new SetBoot { Value = n, File = f, Name = Nice(f, n), State = state, Mine = mine, On = IsOn(SetSystem.Now.Get(state, n)) }); }
        }
        static void FromFolder(List<SetBoot> l, Environment.SpecialFolder d, string state, bool mine)
        {
            string p = Environment.GetFolderPath(d); if (p == "" || !Directory.Exists(p)) return;
            foreach (string f in Directory.GetFiles(p)) { string n = Path.GetFileName(f); if (n.ToLowerInvariant() != "desktop.ini") l.Add(new SetBoot { Value = n, File = f, Name = Path.GetFileNameWithoutExtension(n), State = state, Mine = mine, On = IsOn(SetSystem.Now.Get(state, n)) }); }
        }
        static string Nice(string f, string n)   // "com.squirrel.Discord.Discord" reads better as "Discord", so prefer what the program calls itself
        {
            try { if (System.IO.File.Exists(f)) { string d = (System.Diagnostics.FileVersionInfo.GetVersionInfo(f).FileDescription ?? "").Trim(), x = Path.GetFileNameWithoutExtension(f).ToLowerInvariant(); if (d.Length > 1 && d.Length < 48 && x != "rundll32" && x != "cmd" && x != "powershell" && x != "update") return d; } } catch { }
            return n;
        }
    }

    class SetApp
    {
        public string Name = "", Maker = "", Version = "", Command = "", Icon = "", Key = ""; public long Kb; public bool Msi;
        // Cuts a command line into program and arguments, also when the path has spaces but no quotes.
        public static void Split(string cmd, Func<string, bool> exists, out string file, out string args)
        {
            cmd = (cmd ?? "").Trim(); args = ""; file = cmd; if (cmd == "") return;
            if (cmd[0] == '"') { int q = cmd.IndexOf('"', 1); if (q > 0) { file = cmd.Substring(1, q - 1); args = cmd.Substring(q + 1).Trim(); } else file = cmd.Substring(1); return; }
            for (int i = cmd.IndexOf(".exe", StringComparison.OrdinalIgnoreCase); i >= 0; i = cmd.IndexOf(".exe", i + 4, StringComparison.OrdinalIgnoreCase)) { int e = i + 4; if (e < cmd.Length && cmd[e] != ' ') continue; string f = cmd.Substring(0, e); if (f.IndexOf('\\') < 0 || exists(f)) { file = f; args = cmd.Substring(e).Trim(); return; } }
            if (exists(cmd)) return; int s = cmd.IndexOf(' '); if (s > 0) { file = cmd.Substring(0, s); args = cmd.Substring(s + 1).Trim(); }
        }
        // For Windows Installer packages the registered command often opens "change"; /X asks to remove.
        public void Uninstall(out string file, out string args) { if (Msi && Key.StartsWith("{")) { file = "msiexec.exe"; args = "/X" + Key; } else Split(Environment.ExpandEnvironmentVariables(Command), File.Exists, out file, out args); }
        public static List<SetApp> Read()
        {
            var l = new List<SetApp>(); const string u = "\\Microsoft\\Windows\\CurrentVersion\\Uninstall";
            foreach (string root in new[] { "HKLM\\Software" + u, "HKLM\\Software\\WOW6432Node" + u, "HKCU\\Software" + u })
                using (var k = SetSystem.Open(root)) if (k != null) foreach (string n in k.GetSubKeyNames())
                            using (var a = k.OpenSubKey(n))
                            {
                                if (a == null) continue; string name = (a.GetValue("DisplayName") as string ?? "").Trim(), cmd = a.GetValue("UninstallString") as string ?? ""; if (name == "" || cmd == "" || Num(a, "SystemComponent") == 1 || Num(a, "NoRemove") == 1 || a.GetValue("ParentKeyName") != null) continue;
                                string rel = a.GetValue("ReleaseType") as string ?? ""; if (rel.Contains("Update") || rel == "Hotfix" || l.Exists(x => x.Name == name && x.Version == (a.GetValue("DisplayVersion") as string ?? ""))) continue;
                                l.Add(new SetApp { Name = name, Maker = (a.GetValue("Publisher") as string ?? "").Trim(), Version = a.GetValue("DisplayVersion") as string ?? "", Command = cmd, Key = n, Msi = Num(a, "WindowsInstaller") == 1, Kb = Num(a, "EstimatedSize"), Icon = IconFile(a.GetValue("DisplayIcon") as string) });
                            }
            return l.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        static long Num(RegistryKey k, string n) { object v = k.GetValue(n); return v is int ? (uint)(int)v : 0; }
        static string IconFile(string s) { s = Environment.ExpandEnvironmentVariables(s ?? "").Trim().Trim('"'); int c = s.LastIndexOf(','); if (c > 2) s = s.Substring(0, c).Trim().Trim('"'); return s; }
        public static string Size(double kb) { return kb <= 0 ? "" : kb < 1024 ? Math.Round(kb) + " KB" : kb < 1048576 ? Math.Round(kb / 1024) + " MB" : (kb / 1048576).ToString("0.0", CultureInfo.InvariantCulture) + " GB"; }
    }

    class SetNet
    {
        public string Name = "", Device = "", Network = "", Ip = "", Ip6 = "", Gateway = "", Dns = "", Mac = "", Speed = ""; public bool Up, Wifi, Main, Public;
        [ComImport, Guid("DCB00002-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)] interface INet { [PreserveSig] int GetName([MarshalAs(UnmanagedType.BStr)] out string s); void a(); void b(); void c(); void d(); void e(); void f(); void g(); void h(); void i(); void j(); [PreserveSig] int GetCategory(out int c); }   // only the two that read are ever called
        [ComImport, Guid("DCB00005-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)] interface ILink { [PreserveSig] int GetNetwork(out INet n); void a(); void b(); void c(); void d(); [PreserveSig] int GetAdapterId(out Guid g); }
        // Adapter id -> the name of its network, and whether that is a public one.
        internal static Dictionary<string, KeyValuePair<string, bool>> Names()
        {
            var names = new Dictionary<string, KeyValuePair<string, bool>>(StringComparer.OrdinalIgnoreCase);
            try   // Windows' own name for the network. This list needs no location permission, unlike asking the Wi-Fi card.
            {
                dynamic m = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("DCB00C01-570F-4A9B-8D69-199FDBA5723B")));
                foreach (object link in m.GetNetworkConnections()) { var c = (ILink)link; INet n; Guid id; string name; int kind; if (c.GetNetwork(out n) != 0 || c.GetAdapterId(out id) != 0 || n.GetName(out name) != 0) continue; if (n.GetCategory(out kind) != 0) kind = 1; names[id.ToString("B")] = new KeyValuePair<string, bool>(name ?? "", kind == 0); }
            }
            catch (Exception e) { Log.Write("network names: " + e.Message); }
            return names;
        }
        public static List<SetNet> Read()
        {
            var l = new List<SetNet>(); var names = Names();
            foreach (NetworkInterface i in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (i.NetworkInterfaceType == NetworkInterfaceType.Loopback || i.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue; IPInterfaceProperties p; try { p = i.GetIPProperties(); } catch (NetworkInformationException) { continue; }
                bool wifi = i.NetworkInterfaceType == NetworkInterfaceType.Wireless80211; var s = new SetNet { Name = i.Name, Device = i.Description, Up = i.OperationalStatus == OperationalStatus.Up, Wifi = wifi, Mac = string.Join(":", i.GetPhysicalAddress().GetAddressBytes().Select(b => b.ToString("X2"))) }; if (!s.Up && s.Name.Contains("*")) continue;   // hidden helper adapters
                if (s.Up)
                {
                    foreach (var a in p.UnicastAddresses) if (a.Address.AddressFamily == AddressFamily.InterNetwork && s.Ip == "") s.Ip = a.Address.ToString(); else if (a.Address.AddressFamily == AddressFamily.InterNetworkV6 && s.Ip6 == "" && !a.Address.IsIPv6LinkLocal) s.Ip6 = a.Address.ToString();
                    s.Gateway = p.GatewayAddresses.Select(g => g.Address).Where(g => g.AddressFamily == AddressFamily.InterNetwork && g.ToString() != "0.0.0.0").Select(g => g.ToString()).FirstOrDefault() ?? ""; s.Dns = string.Join(", ", p.DnsAddresses.Where(d => d.AddressFamily == AddressFamily.InterNetwork).Take(2).Select(d => d.ToString()));
                    if (i.Speed > 0 && i.Speed < 1000000000000L) s.Speed = i.Speed >= 1000000000 ? (i.Speed / 1e9).ToString("0.#", CultureInfo.InvariantCulture) + " Gbps" : i.Speed / 1000000 + " Mbps"; KeyValuePair<string, bool> n; if (names.TryGetValue(i.Id, out n)) { s.Network = n.Key; s.Public = n.Value; }
                }
                l.Add(s);
            }
            var o = l.OrderByDescending(x => x.Up && x.Gateway != "").ThenByDescending(x => x.Up).ThenBy(x => x.Name).ToList(); if (o.Count > 0 && o[0].Up && o[0].Gateway != "") o[0].Main = true; return o;
        }
    }

    class SetBlue
    {
        public string Name = ""; public bool On; public BlueSeen Seen;
        [StructLayout(LayoutKind.Sequential)] struct TIME { public ushort a, b, c, d, e, f, g, h; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct INFO { public int Size; public ulong Address; public uint Class; public int Connected, Remembered, Authenticated; public TIME Seen, Used; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 248)] public string Name; }
        [StructLayout(LayoutKind.Sequential)] struct SEARCH { public int Size, Authenticated, Remembered, Unknown, Connected, Inquiry; public byte Timeout; public IntPtr Radio; }
        [DllImport("bthprops.cpl", CharSet = CharSet.Unicode)] static extern IntPtr BluetoothFindFirstDevice(ref SEARCH s, ref INFO i);
        [DllImport("bthprops.cpl", CharSet = CharSet.Unicode)] static extern bool BluetoothFindNextDevice(IntPtr f, ref INFO i);
        [DllImport("bthprops.cpl")] static extern bool BluetoothFindDeviceClose(IntPtr f);
        [DllImport("bthprops.cpl")] static extern IntPtr BluetoothFindFirstRadio(ref int size, out IntPtr radio);
        [DllImport("bthprops.cpl")] static extern bool BluetoothFindRadioClose(IntPtr f);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        // Windows' newer list also has the small devices, and can remove them. Should it not answer, the older one stands in.
        public static List<SetBlue> Look() { try { if (Blue.State(Windows.Devices.Radios.RadioKind.Bluetooth) != 1) return null; return Blue.Known().Select(x => new SetBlue { Name = x.Name, On = x.On, Seen = x }).ToList(); } catch (Exception e) { Log.Write("bluetooth list: " + e.Message); return Read(); } }
        public static List<SetBlue> Read()   // null = no Bluetooth here, or it is off. Asks Windows only for what it remembers; the radio is not used.
        {
            int n = 4; IntPtr r, f = BluetoothFindFirstRadio(ref n, out r); if (f == IntPtr.Zero) return null; BluetoothFindRadioClose(f); CloseHandle(r);
            var l = new List<SetBlue>(); var s = new SEARCH { Size = Marshal.SizeOf(typeof(SEARCH)), Authenticated = 1, Remembered = 1, Connected = 1 }; var i = new INFO { Size = Marshal.SizeOf(typeof(INFO)), Name = "" }; f = BluetoothFindFirstDevice(ref s, ref i); if (f == IntPtr.Zero) return l;
            do { if (!string.IsNullOrEmpty(i.Name)) l.Add(new SetBlue { Name = i.Name, On = i.Connected != 0 }); i.Size = Marshal.SizeOf(typeof(INFO)); } while (l.Count < 40 && BluetoothFindNextDevice(f, ref i)); BluetoothFindDeviceClose(f); return l.OrderByDescending(x => x.On).ThenBy(x => x.Name).ToList();
        }
    }

    class SetPc
    {
        public string Name = "", Cpu = "", Gpu = "", Ram = "", Windows = "", Up = ""; public List<SetDrive> Drives = new List<SetDrive>();
        [DllImport("kernel32.dll")] static extern ulong GetTickCount64();
        public static string Ago(TimeSpan t) { return t.TotalDays >= 1 ? (int)t.TotalDays + (t.TotalDays >= 2 ? " days " : " day ") + t.Hours + " h" : t.TotalHours >= 1 ? (int)t.TotalHours + " h " + t.Minutes + " min" : (int)t.TotalMinutes + " min"; }
        public static string Edition(string product, string show, int build, int rev) { if (build >= 22000) product = product.Replace("Windows 10", "Windows 11"); return (product + " " + show).Trim() + " (" + build + (rev > 0 ? "." + rev : "") + ")"; }
        public static SetPc Read()
        {
            var o = new SetPc { Name = Environment.MachineName, Up = Ago(TimeSpan.FromMilliseconds(GetTickCount64())) }; const string v = "HKLM\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion"; ISetSystem s = SetSystem.Now; int build; int.TryParse(s.Get(v, "CurrentBuild") as string, out build); object rev = s.Get(v, "UBR");
            o.Windows = Edition(s.Get(v, "ProductName") as string ?? "Windows", s.Get(v, "DisplayVersion") as string ?? "", build, rev is int ? (int)rev : 0); o.Cpu = System.Text.RegularExpressions.Regex.Replace((s.Get("HKLM\\HARDWARE\\DESCRIPTION\\System\\CentralProcessor\\0", "ProcessorNameString") as string ?? "").Replace("(R)", "").Replace("(TM)", ""), "\\s+", " ").Trim();
            var m = new N.MEMSTAT { Len = (uint)Marshal.SizeOf(typeof(N.MEMSTAT)) }; if (N.GlobalMemoryStatusEx(ref m)) o.Ram = Math.Round(m.Total / 1073741824.0) + " GB, " + Math.Round((m.Total - m.Avail) / 1073741824.0) + " GB in use"; const string g = "HKLM\\SYSTEM\\CurrentControlSet\\Control\\Class\\{4d36e968-e325-11ce-bfc1-08002be10318}\\"; var cards = new List<string>();
            for (int i = 0; i < 8; i++) { string n = s.Get(g + i.ToString("0000"), "DriverDesc") as string; object mem = s.Get(g + i.ToString("0000"), "HardwareInformation.qwMemorySize"); if (n == null || !(mem is long)) continue; n = n.Trim() + " (" + Math.Round((long)mem / 1073741824.0) + " GB)"; if (!cards.Contains(n)) cards.Add(n); } o.Gpu = string.Join(", ", cards);
            foreach (DriveInfo d in DriveInfo.GetDrives()) try { if (d.DriveType == DriveType.Fixed && d.IsReady) o.Drives.Add(new SetDrive { Letter = d.Name.TrimEnd('\\'), Label = d.VolumeLabel, Total = d.TotalSize, Free = d.TotalFreeSpace }); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            return o;
        }
    }
    class SetDrive { public string Letter = "", Label = ""; public long Total, Free; }

    // Where the pages get what they show; pictures use made-up names.
    static class SetData
    {
        public static Func<List<SetScreen>> Screens = SetSystem.Screens; public static Func<List<SetNet>> Nets = SetNet.Read; public static Func<List<SetBlue>> Blues = SetBlue.Look; public static Func<List<SetApp>> Apps = SetApp.Read; public static Func<List<SetBoot>> Boots = SetBoot.Read; public static Func<SetPc> Pc = SetPc.Read;
        public static Func<List<KeyValuePair<Guid, string>>> Plans = SetSystem.Plans; public static Func<List<string>> Running = () => App.Tiler == null ? new List<string>() : App.Tiler.Wins.Select(w => w.Exe).Where(x => x != "" && x != "halo").Distinct().Take(12).ToList();
    }
}

namespace Halo
{
    // ================================================================ the window's contents
    class SetDef
    {
        public readonly string Id, Name, Sub, Glyph; public readonly string[] Words; public SetDef(string id, string name, string sub, string glyph, string words) { Id = id; Name = name; Sub = sub; Glyph = glyph; Words = words.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries); }
        public void Build(SetPage p) { foreach (SetSub x in SetTable.Of(Id)) x.Build(p); }   // everything on this page and behind its rows at once; only for tests
    }
    class SetFind { public string Page, Row, Hint, Glyph, Label, About = ""; public StartTerm Term; public string Uri; public SetFind(string page, string row, string words) { Page = page; Row = row; Term = new StartTerm(row, words.Split(',')); } }

    partial class SetView : Grid
    {
        public const double Bar = 46, Wide = 236, Rail = 56, Tall = 36, Gap = 13; public static bool Sync;   // Sync: load on this thread (pictures and tests)
        public Action OnMinimise, OnMaximise, OnClose; public string Current = ""; public string Part { get; private set; }
        readonly Border nav, search, body, highlight; readonly Grid hold = new Grid(); readonly StackPanel list = new StackPanel(); readonly TranslateTransform at = new TranslateTransform(); readonly SetField field; readonly Grid topSearch = new Grid(), navSearch = new Grid(); readonly TextBlock max; readonly TextBlock brand; readonly SetTap back, forth; readonly SetTrail trail = new SetTrail();
        readonly List<SetTap> items = new List<SetTap>(); readonly List<TextBlock> labels = new List<TextBlock>(), signs = new List<TextBlock>(); internal string Sign { get; private set; } bool narrow, asking, wiping; SetPage page; SetScroll scroll; Grid ask; Action askNo; readonly DispatcherTimer save; List<Action> hits = new List<Action>(); List<SetTap> hitRows = new List<SetTap>(); int pick; public bool Stale; public readonly SetTrial Trial = new SetTrial(SetSystem.Now); DispatcherTimer clock;
        // The list at the left. What stands on a page is in SettingsTable.cs.
        public static readonly SetDef[] Pages = {
            new SetDef("home", "Home", "What do you want to change?", "\uE80F", "start"),
            new SetDef("network", "Network", "Your connection, Wi-Fi and sharing", "\uE774", "wifi,wi-fi,ethernet,internet"), new SetDef("bluetooth", "Bluetooth", "Headphones, controllers and other devices", "\uE702", "devices,koppelen,pair"), new SetDef("input", "Mouse and keyboard", "How they feel, and what the keys do", "\uE765", "muis,toetsenbord"), new SetDef("printers", "Printers and USB", "Printers, scanners, sticks and cards", "\uE749", "printer,scanner,usb,afdrukken"),
            new SetDef("display", "Display", "Monitors, resolution, size, HDR and night light", "\uE7F4", "scherm,beeldscherm,monitor"), new SetDef("sound", "Sound", "Speakers, microphone, music and sound effects", "\uE767", "audio,geluid"), new SetDef("notify", "Notifications", "Which apps may tell you something", "\uEA8F", "meldingen"),
            new SetDef("look", "Personalise", "Everything about how your desktop looks", "\uE771", "personalize,personalization,customise,customize,aanpassen,uiterlijk"), new SetDef("tiling", "Windows and workspaces", "Where your apps open, snapping and tiling", "\uE7C4", "multitasking,vensters"),
            new SetDef("apps", "Apps", "What is on this PC, and what may go", "\uE71D", "programs,programmas"), new SetDef("gaming", "Gaming", "Game Mode, recording and keys in games", "\uE7FC", "games,spellen"), new SetDef("power", "Power and speed", "Sleep, power mode and the power button", "\uE945", "energie,performance"),
            new SetDef("privacy", "Privacy and security", "What apps may use, and how this PC is protected", "\uE72E", "security,beveiliging"), new SetDef("time", "Time and language", "Clock, dates and keyboard layouts", "\uE823", "taal,tijd"), new SetDef("access", "Accessibility", "Easier to see, hear and use", "\uE776", "toegankelijkheid,ease of access"), new SetDef("account", "Account", "Who you are on this PC", "\uE77B", "gebruiker,user"),
            new SetDef("update", "Updates", "New versions of Halo and Windows, in one place", "\uE895", "bijwerken"), new SetDef("system", "This PC", "What is inside, and how full it is", "\uE977", "about,info"), new SetDef("setup", "Install and setup", "Get apps, switch parts of Halo on or off, uninstall", "\uE896", "installeren"), new SetDef("guide", "Guide", "Where everything is, and all shortcuts", "\uE897", "gids,help,uitleg") };
        static readonly HashSet<string> breaks = new HashSet<string> { "network", "display", "look", "apps", "privacy", "update" };   // a thin line above these
        public static string Named(string s)   // also accepts "personalise", "startup" and names of Windows pages; "" when nobody knows it
        {
            s = (s ?? "").Trim().ToLowerInvariant(); if (s.StartsWith("ms-settings:")) s = s.Substring(12); if (s == "" || Find(s) != null) return s;
            string[] also = { "look", "personal,personalise,personalize,personalization,colors,theme,halo,themes,thema", "apps", "startup,startupapps,appsfeatures", "power", "powersleep,sleep,battery,tuning,performance,optimise,optimize,prestaties", "system", "about,storage,storagesense,pc", "network", "wifi,wi-fi,ethernet,internet,network-status,network-wifi,network-ethernet", "tiling", "windows and tiling,layout,gap,workspaces", "sound", "audio,volume,sounds,keyboard sounds,keysounds,toetsgeluiden", "bluetooth", "devices", "input", "mouse,keyboard,muis,toetsenbord", "printers", "printer,usb", "access", "accessibility,ease of access,toegankelijkheid", "time", "language,clock", "setup", "install,installeren,installatie,installer,bloatware,features,parts,uninstall,remove halo,halo verwijderen,deinstalleren", "guide", "gids,help,uitleg,handleiding,manual", "home", "start" };
            for (int i = 0; i < also.Length; i += 2) if (also[i + 1].Split(',').Contains(s)) return also[i]; string to, row; return SetRoute.To("ms-settings:" + s, null, out to, out row) ? to : "";
        }
        public static SetDef Find(string id) { return Pages.FirstOrDefault(p => p.Id == id); }

        public SetView()
        {
            SetPaint.Fresh(); ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); ColumnDefinitions.Add(new ColumnDefinition()); RowDefinitions.Add(new RowDefinition { Height = new GridLength(Bar) }); RowDefinitions.Add(new RowDefinition()); Background = Ui.Clear; ClipToBounds = true;
            save = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) }; save.Tick += delegate { save.Stop(); Write(); };
            // title bar
            brand = Ui.T("Settings", 13.5, null, true).At(9, 0, 0, 1); keys = new WinKeys(() => { if (OnMinimise != null) OnMinimise(); }, () => { if (OnMaximise != null) OnMaximise(); }, () => { if (OnClose != null) OnClose(); }, Bar); var name = Ui.Row(new Logo(28), brand); name.IsHitTestVisible = false; var front = Ui.Row(keys.Left, name).At(18, 0, 0, 0); SetColumnSpan(front, 2); Children.Add(front);
            back = SetTap.Glyph("\uE72B", "Back (Alt + Left)", () => Step(-1), 12); forth = SetTap.Glyph("\uE72A", "Forward (Alt + Right)", () => Step(1), 12); foreach (var x in new[] { back, forth }) { x.Focusable = false; x.Width = 34; } System.Windows.Automation.AutomationProperties.SetName(back, "Back"); System.Windows.Automation.AutomationProperties.SetName(forth, "Forward");
            var buttons = keys.Right; var steps = Ui.Row(back, forth).At(10, 0, 8, 0); topRow = new DockPanel(); var top = topRow; Loaded += delegate { Feel.Changed -= Room; Feel.Changed += Room; Room(); }; Unloaded += delegate { Feel.Changed -= Room; }; DockPanel.SetDock(buttons, Edge.Right); top.Children.Add(buttons); DockPanel.SetDock(steps, Edge.Left); top.Children.Add(steps); top.Children.Add(topSearch); SetColumn(top, 1); Children.Add(top);
            // navigation
            field = new SetField("", "Search settings", "\uE721", null, false); field.Box.TextChanged += delegate { if (!wiping) Search(field.Box.Text); }; field.Box.PreviewKeyDown += Steer; search = new Border { Child = field };
            highlight = new Border { Height = Tall, CornerRadius = new CornerRadius(18), Background = SetHalo.Lit(), BorderBrush = SetHalo.Rim, BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Top, RenderTransform = at };
            foreach (SetDef d in Pages)
            {
                if (breaks.Contains(d.Id)) list.Children.Add(new Border { Height = 1, Background = Ui.B(28, 255, 255, 255), Margin = new Thickness(8, 6, 8, 6) });
                string id = d.Id; var l = Ui.T(d.Name, 14, null, false); labels.Add(l); var row = new DockPanel(); var sign = SetPaint.Icon(d.Glyph, 16, null); signs.Add(sign); var box = new Border { Width = 38, Child = sign }; DockPanel.SetDock(box, Edge.Left); row.Children.Add(box); if (id == "update") { var tag = NewTag.Make(); DockPanel.SetDock(tag, Edge.Right); row.Children.Add(tag); NewTag.Look(); } row.Children.Add(l);
                var t = new SetTap(row, () => { Wipe(); Go(id, null); }, 1, 20) { Height = Tall, CornerRadius = new CornerRadius(18), Pushes = false }; System.Windows.Automation.AutomationProperties.SetName(t, d.Name); items.Add(t); list.Children.Add(t);
            }
            var stack = new Grid(); stack.Children.Add(highlight); stack.Children.Add(list); var side = new DockPanel(); DockPanel.SetDock(navSearch, Edge.Top); side.Children.Add(navSearch); side.Children.Add(new SetScroll(stack)); nav = new Border { Child = side, Padding = new Thickness(10, 4, 10, 8) }; SetRow(nav, 1); Children.Add(nav);
            var room = new Grid(); room.Children.Add(new SetAura { IsHitTestVisible = false }); room.Children.Add(hold); body = new Border { Background = Ui.B(10, 255, 255, 255), CornerRadius = new CornerRadius(18, 0, 0, 0), BorderBrush = SetHalo.Rim, BorderThickness = new Thickness(1, 1, 0, 0), Child = room }; SetRow(body, 1); SetColumn(body, 1); Children.Add(body);
            SizeChanged += delegate { Fit(ActualWidth < 760, false); }; Fit(false, true); Arrows();
        }
        readonly WinKeys keys; readonly DockPanel topRow; void Room() { topRow.Margin = new Thickness(narrow && WinKeys.AtLeft ? 66 : 0, 0, 0, 0); }   // buttons at the left need their place in a narrow window
        void Fit(bool slim, bool force)
        {
            if (slim == narrow && !force) { Pad(); return; } narrow = slim; nav.Width = slim ? Rail : Wide; nav.Padding = slim ? new Thickness(8, 4, 8, 8) : new Thickness(10, 4, 10, 8); foreach (var l in labels) l.Visibility = slim ? Visibility.Collapsed : Visibility.Visible; brand.Visibility = slim ? Visibility.Collapsed : Visibility.Visible; Room(); if (Current != "") Mark(false);
            for (int i = 0; i < items.Count; i++) items[i].ToolTip = slim ? SetPaint.Tip(Pages[i].Name) : null; navSearch.Children.Clear(); topSearch.Children.Clear(); (slim ? topSearch : navSearch).Children.Add(search); search.Margin = slim ? new Thickness(0, 0, 4, 0) : new Thickness(0, 0, 0, 10); search.VerticalAlignment = VerticalAlignment.Center; Pad();
        }
        void Pad() { if (page != null) page.Margin = narrow ? new Thickness(14, 16, 14, 24) : new Thickness(32, 22, 32, 36); }
        public bool Caption(Point p)   // may the window be dragged here?
        {
            if (p.Y >= Bar || p.Y < 0 || ask != null) return false; for (var x = InputHitTest(p) as DependencyObject; x != null && x != this; x = VisualTreeHelper.GetParent(x)) if (x is SetTap || x is SetField) return false; return true;
        }
        internal SetPage Shown { get { return page; } }
        public void Zoomed(bool on) { keys.Zoomed(on); }
        public bool Key(Key k, ModifierKeys m)
        {
            if (AskSheet.Now != null) return false;   // the password sheet has the keyboard
            if (ask != null) { if (k == System.Windows.Input.Key.Escape) { Answer(false); return true; } return false; }
            if (m == ModifierKeys.Alt && (k == System.Windows.Input.Key.Left || k == System.Windows.Input.Key.Right)) { Step(k == System.Windows.Input.Key.Left ? -1 : 1); return true; }
            if (k == System.Windows.Input.Key.BrowserBack || k == System.Windows.Input.Key.BrowserForward) { Step(k == System.Windows.Input.Key.BrowserBack ? -1 : 1); return true; }
            if (k == System.Windows.Input.Key.F && m == ModifierKeys.Control) { field.Box.Focus(); field.Box.SelectAll(); return true; }
            if (k == System.Windows.Input.Key.Escape && field.Box.Text != "") { field.Clear(); return true; }
            return false;
        }

        // ---- pages
        public void Go(string id, string row)
        {
            if (page != null && page.Results) Wipe(); SetStop s = SetTable.Find(id, row); if (!s.Known) Look(s); if (page != null && !page.Results && s.Same(trail.Now)) { if (s.Row != null) page.Jump(scroll, s.Row); else scroll.Go(0, true); return; }
            Keep(); int from = Array.IndexOf(Pages, Find(Current)), to = Array.IndexOf(Pages, Find(s.Page)); trail.Visit(s); Put(s, from < 0 ? 0 : from == to ? s.Part != null ? 14 : -14 : to < from ? -14 : 14, s.Row, 0);
        }
        // A row that nobody wrote down in SettingsTable.cs: look for it behind the rows of its page.
        void Look(SetStop s)
        {
            foreach (SetSub x in SetTable.Of(s.Page)) { if (x.Name == "") continue; var p = new SetPage(this, s.Page); try { x.Build(p); if (p.Lines.Exists(l => l.Key == s.Row)) s.Part = x.Name; } catch (Exception e) { Log.Write("settings, looking for a row: " + e.Message); } finally { p.Gone(); } if (s.Part != null) return; }
        }
        // Back (-1) and forward (1). From the results of a search, back leads to the page you were on.
        public void Step(int d)
        {
            if (page == null || ask != null) return; if (page.Results) { if (d < 0) field.Clear(); return; } Keep(); SetStop s = trail.Move(d); if (s != null) Put(s, d < 0 ? -14 : 14, null, s.Y);
        }
        void Keep() { if (page != null && !page.Results && scroll != null && trail.Now != null) trail.Now.Y = scroll.Offset; }   // where the page was scrolled to
        void Arrows() { foreach (var x in new[] { back, forth }) { bool on = x == back ? trail.CanBack || page != null && page.Results : trail.CanForward; x.Opacity = on ? 1 : 0.3; x.IsHitTestVisible = on; } }
        void Put(SetStop s, double dy, string row, double y)
        {
            bool glide = Current != ""; Current = s.Page; Part = s.Part; Mark(glide); Show(Make(s), dy, row, y);
        }
        SetPage Make(SetStop s)
        {
            SetDef d = Find(s.Page); SetSub one = SetTable.Part(s.Page, s.Part); Sign = one != null ? one.Glyph : d.Glyph; var p = new SetPage(this, d.Id); if (one != null) { string id = d.Id; p.Head(one.Name, one.Sub, d.Name, () => Go(id, null)); Fill(p, one); p.Tidy(one.Name); if (d.Id != "look" || Array.IndexOf(LookTabs.Pages, one.Name) < 0) p.Fold(one.Name); return p; }
            p.Head(d.Name, d.Sub); var behind = new List<UIElement>(); Action flush = delegate { if (behind.Count == 0) return; if (p.Children.Count > 1) p.Section("More"); p.Card(behind.ToArray()); behind.Clear(); };
            foreach (SetSub x in SetTable.Of(d.Id)) if (x.Name == "") { flush(); Fill(p, x); } else if (!LookTabs.Tucked(x)) { SetSub to = x; behind.Add(new SetLine(x.Glyph, x.Name, x.Sub, SetPaint.Icon("\uE76C", 11, Ui.B(170, 255, 255, 255))) { Focusable = true, Tap = () => Go(to.Page, to.Name) }); }
            flush(); p.Tidy(d.Name); p.Fold(d.Name); return p;
        }
        static void Fill(SetPage p, SetSub x) { try { x.Build(p); } catch (Exception e) { Log.Write("settings page " + x.Page + "/" + x.Name + ": " + e); if (App.Preview) throw; p.Card(new SetLine("\uE7BA", "This part could not be read", "Your settings are as they were. Open the page again to try once more.", null)); } }
        void Mark(bool glide)
        {
            int n = Array.IndexOf(Pages, Find(Current)); double y = n * Tall; for (int i = 0; i <= n; i++) if (breaks.Contains(Pages[i].Id)) y += Gap; SetMo.To(at, TranslateTransform.YProperty, y, glide ? 260 : 0, false); for (int i = 0; i < labels.Count; i++) { labels[i].Foreground = i == n ? Ui.White : Ui.B(205, 255, 255, 255); signs[i].Foreground = i == n ? (Brush)SetPaint.Accent : Ui.B(205, 255, 255, 255); }
        }
        void Show(SetPage p, double dy, string row, double y)
        {
            if (page != null) page.Gone(); page = p; p.MaxWidth = 760; Pad(); hold.Children.Clear(); scroll = new SetScroll(p); hold.Children.Add(scroll); p.Scroll = scroll; Arrows(); if (dy != 0) { int k = 0; foreach (FrameworkElement e in p.Children.OfType<FrameworkElement>().Where(x => x.Visibility == Visibility.Visible).Take(7)) SetMo.Enter(e, dy, 10 * k++); }
            SetScroll mine = scroll; if (row != null && Sync) { p.Jump(mine, row); return; } if (row != null || y > 0) Dispatcher.BeginInvoke(new Action(delegate { if (page != p) return; if (row != null) p.Jump(mine, row); else mine.Go(y, false); }), DispatcherPriority.Loaded);
        }
        public void Again() { if (page == null || page.Results || trail.Now == null) return; Keep(); Show(Make(trail.Now), 0, null, trail.Now.Y); }   // the same page with fresh values
        public void ScreensChanged() { if (Current == "display" && page != null && !page.Results) Again(); }
        public void Woke() { if (Stale) { Stale = false; if (Current == "apps") Again(); } }
        public void Leave() { if (page != null) page.Gone(); page = null; if (clock != null) clock.Stop(); Trial.Back(); if (save.IsEnabled) { save.Stop(); Write(); } }

        // ---- saving Halo's own settings
        public void Save() { save.Stop(); save.Start(); }
        static void Write() { if (!App.Preview) Config.Save(); }

        // ---- search. What is found and in which order: SettingsIndex.cs and SettingsFind.cs.
        public void Ask(string word)
        {
            Action go = delegate { if (word != null) field.Box.Text = word; Window w = Window.GetWindow(this); if (w != null && !w.IsActive) w.Activate(); field.Box.Focus(); Keyboard.Focus(field.Box); field.Box.CaretIndex = field.Box.Text.Length; };
            if (Sync || App.Preview) { go(); return; } Dispatcher.BeginInvoke(DispatcherPriority.Input, go);   // the row that was clicked takes the keyboard for itself first
        }
        // Letters typed while nothing else wants them are a search.
        protected override void OnPreviewTextInput(TextCompositionEventArgs e) { base.OnPreviewTextInput(e); Letters(e); }
        internal void Letters(TextCompositionEventArgs e)   // also called by the window: with no field chosen the cursor is on the window itself, and then nothing passes here
        {
            if (e.Handled || ask != null || AskSheet.Now != null || string.IsNullOrEmpty(e.Text) || char.IsControl(e.Text[0]) || e.Text == " " && field.Box.Text == "" || Keyboard.FocusedElement is TextBoxBase || Keyboard.FocusedElement is PasswordBox) return;
            e.Handled = true; field.Box.Text += e.Text; field.Box.Focus(); field.Box.CaretIndex = field.Box.Text.Length;
        }
        void Wipe() { wiping = true; field.Clear(); wiping = false; }
        // One answer of the search: what it looks like, and where it leads.
        internal SetTap Answer(SetFind x, out Action go)
        {
            Action to = delegate { if (x.Uri != null) { Launch("ms-settings:" + x.Uri); return; } Wipe(); if (SettingsHub.Boots(x.Page, x.Row)) { TaskHub.Open("startup"); if (trail.Now != null) Put(trail.Now, 0, null, trail.Now.Y); return; } Go(x.Page, x.Hint == "Page" ? null : x.Row); }; go = to;
            var r = new DockPanel(); var i = SetHalo.Sign(x.Glyph == "" ? "\uE713" : x.Glyph); DockPanel.SetDock(i, Edge.Left); r.Children.Add(i); if (x.Uri != null) { var o = SetPaint.Icon("\uE8A7", 11, SetPaint.Soft); DockPanel.SetDock(o, Edge.Right); r.Children.Add(o); } var h = Ui.T(x.Hint, 12, Ui.Dim, false).At(12, 0, 10, 0); DockPanel.SetDock(h, Edge.Right); r.Children.Add(h); var name = Ui.T(x.Label ?? x.Row, 14, null, false); var words = x.About == "" ? Ui.Col(name) : Ui.Col(name, Ui.T(x.About, 12.5, SetPaint.Quiet, false).At(0, 2, 0, 0)); words.VerticalAlignment = VerticalAlignment.Center; r.Children.Add(words.At(12, 0, 0, 0));
            var t = new SetTap(r, to, 14, 30) { Padding = new Thickness(12, 8, 12, 9), Margin = new Thickness(0, 0, 0, 6), CornerRadius = new CornerRadius(14), Pushes = false }; System.Windows.Automation.AutomationProperties.SetName(t, x.Label ?? x.Row); return t;
        }
        void Search(string s)
        {
            if (s.Trim() == "") { if (page != null && page.Results) { if (trail.Now == null) Go("home", null); else Put(trail.Now, 0, null, trail.Now.Y); } return; }
            var found = Hits(s); Keep(); var p = new SetPage(this, "") { Results = true }; p.Head(found.Count == 0 ? "Nothing found" : "Results", found.Count == 0 ? null : "The closest match first. Enter opens it"); hits = new List<Action>(); hitRows = new List<SetTap>(); pick = 0; var rows = new StackPanel();
            foreach (SetFind f in found) { Action go; SetTap t = Answer(f, out go); hits.Add(go); hitRows.Add(t); rows.Children.Add(t); }
            if (found.Count == 0) p.Children.Add(Ui.T("Nothing called \u201C" + s.Trim() + "\u201D. Try another word, in English or Dutch.", 13, Ui.Dim, false)); else p.Children.Add(rows); bool first = page == null || !page.Results; Show(p, first ? 8 : 0, null, 0); Point(0);
        }
        void Point(int n) { if (hitRows.Count == 0) return; pick = (n + hitRows.Count) % hitRows.Count; for (int i = 0; i < hitRows.Count; i++) hitRows[i].BorderBrush = i == pick ? (Brush)SetPaint.Accent : Brushes.Transparent; if (page != null && page.Results) scroll.Reveal(hitRows[pick], true); }
        void Steer(object s, KeyEventArgs e)
        {
            if (page == null || !page.Results) return; if (e.Key == System.Windows.Input.Key.Down) { e.Handled = true; Point(pick + 1); } else if (e.Key == System.Windows.Input.Key.Up) { e.Handled = true; Point(pick - 1); } else if (e.Key == System.Windows.Input.Key.Enter && pick < hits.Count) { e.Handled = true; hits[pick](); }
        }
        public void Type(string s) { field.Box.Text = s; }
        // Settings that Halo leaves to Windows: always Windows' own page, never back to here.
        internal static Action<string> ToWindows = Halo.Apps.Windows, ToHalo = t => Halo.Apps.Open(t, null);
        public static void Launch(string target) { if (App.Preview && ToWindows == Halo.Apps.Windows) return; if (target.EndsWith("taskmgr.exe")) ToHalo(target); else ToWindows(target); }

        // ---- a question over the page. Escape and a click beside it mean no.
        public Border Ask(string title, FrameworkElement more, string yes, string no, bool careful, Action go, Action stop)
        {
            if (ask != null) Answer(false); askNo = stop; yesNow = go; var t = SetPaint.Wrap(title, 15, null, true); more.Margin = new Thickness(0, 8, 0, 18); var a = SetTap.Button(no, () => Answer(false), 0); var b = SetTap.Button(yes, () => { askNo = go; Answer(true); }, careful ? 2 : 1); b.Margin = new Thickness(8, 0, 0, 0); var row = Ui.Row(a, b); row.HorizontalAlignment = HorizontalAlignment.Right;
            var sc = new ScaleTransform(0.96, 0.96); var card = new Border { Child = Ui.Col(t, more, row), MaxWidth = 400, MinWidth = 300, Margin = new Thickness(20), Background = SetPaint.Panel, BorderBrush = Ui.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(20, 18, 20, 16), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, RenderTransform = sc, RenderTransformOrigin = new Point(0.5, 0.5) };
            card.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; }; ask = new Grid { Background = Ui.B(130, 12, 13, 18) }; ask.MouseLeftButtonUp += delegate { Answer(false); }; ask.Children.Add(card); SetRowSpan(ask, 2); SetColumnSpan(ask, 2); SetZIndex(ask, 9); Children.Add(ask);
            KeyboardNavigation.SetTabNavigation(ask, KeyboardNavigationMode.Cycle); if (!SetMo.Off) Ui.Fade(ask, 0, 1, 0, 140); SetMo.To(sc, ScaleTransform.ScaleXProperty, 1, 260, true); SetMo.To(sc, ScaleTransform.ScaleYProperty, 1, 260, true); a.Focus(); return card;
        }
        public void Yes() { Action go = yesNow; if (ask == null || go == null) return; askNo = go; Answer(true); } Action yesNow;
        public void Answer(bool yes) { if (ask == null || asking) return; asking = true; Grid g = ask; ask = null; Action a = askNo; askNo = null; g.IsHitTestVisible = false; if (SetMo.Off) Children.Remove(g); else { var f = Ui.Ease(0, 110); f.Completed += delegate { Children.Remove(g); }; g.BeginAnimation(OpacityProperty, f); } asking = false; if (a != null) try { a(); } catch (Exception e) { Log.Write("setting: " + e.Message); } }

        // ---- a display mode on trial
        public void TryMode(SetScreen s, SetMode m)
        {
            string dev = s.Dev; Task.Run(() => { bool ok = false; try { ok = Trial.Try(dev, m, DateTime.Now); } catch (Exception e) { Log.Write("display mode: " + e.Message); } Dispatcher.BeginInvoke(new Action(delegate { if (page == null) { Trial.Back(); return; } if (ok) Confirm(m); else { Ask("This monitor did not accept that mode", SetPaint.Wrap("Nothing was changed.", 12.5, Ui.Dim, false), "OK", "Close", false, null, null); Again(); } })); });
        }
        public void TryPlaces(SetMap m)
        {
            Log.Write("monitors: trying a new arrangement"); var was = m.Was; var want = m.Want; string a = m.WasMain, b = m.MainDev; Task.Run(() => { bool ok = false; try { ok = Trial.TryPlaces(was, a, want, b, DateTime.Now); } catch (Exception e) { Log.Write("display position: " + e.Message); } Dispatcher.BeginInvoke(new Action(delegate { if (page == null) { Trial.Back(); return; } if (ok) Confirm("Keep this arrangement?", "Move the mouse across and see if it feels right."); else { Ask("Windows did not accept that arrangement", SetPaint.Wrap("Nothing was changed.", 12.5, Ui.Dim, false), "OK", "Close", false, null, null); Again(); } })); });
        }
        public Border Confirm(SetMode m) { return Confirm("Keep this display mode?", m.Size + " at " + m.Hz + " Hz."); }
        public Border Confirm(string title, string what)
        {
            var text = SetPaint.Wrap("", 12.5, Ui.Dim, false); Action say = delegate { text.Text = what + " Goes back in " + Trial.Left(DateTime.Now) + " s."; }; say(); if (clock != null) clock.Stop(); var c = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) }; clock = c;
            Action over = delegate { c.Stop(); Again(); }; c.Tick += delegate { bool back = false; try { back = Trial.Tick(DateTime.Now); } catch (Exception e) { Log.Write("display mode: " + e.Message); back = true; } if (back) { Log.Write("display: went back after " + SetTrial.Seconds + " s"); askNo = null; Answer(false); over(); } else say(); }; if (!App.Preview) c.Start();
            return Ask(title, text, "Keep", "Go back", false, delegate { Log.Write("display: kept"); Trial.Keep(); over(); }, delegate { Log.Write("display: went back on request"); Trial.Back(); over(); });
        }
    }

    class SetPage : StackPanel
    {
        readonly Dictionary<UIElement, string> heads = new Dictionary<UIElement, string>();
        public readonly SetView View; public readonly string Id; public string Title = ""; StackPanel tail; readonly List<SetPart> parts = new List<SetPart>(); public bool Results, Dead; public string Wanted, Aim; public int AimAt; public SetScroll Scroll; public readonly List<SetLine> Lines = new List<SetLine>(); readonly List<Action> leave = new List<Action>();
        public SetPage(SetView v, string id) { View = v; Id = id; HorizontalAlignment = HorizontalAlignment.Stretch; }
        public void OnLeave(Action a) { leave.Add(a); }
        public void Gone() { if (Dead) return; Dead = true; foreach (Action a in leave) try { a(); } catch (Exception e) { Log.Write("settings: " + e.Message); } }
        public void Head(string title, string sub) { Head(title, sub, null, null); }
        public void Head(string title, string sub, string over, Action up)   // over: the page this one belongs to
        {
            var t = Ui.T(title, 27, null, true); t.FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI"); var c = new StackPanel(); if (over != null) c.Children.Add(new SetTap(Ui.Row(SetPaint.Icon("\uE76B", 9, SetPaint.Accent), Ui.T(over, 12.5, SetPaint.Accent, true).At(6, 0, 0, 0)), up, 1, 24) { Padding = new Thickness(6, 3, 9, 4), Margin = new Thickness(-7, -6, 0, 3), HorizontalAlignment = HorizontalAlignment.Left });
            c.Children.Add(t); if (!string.IsNullOrEmpty(sub)) c.Children.Add(SetPaint.Wrap(sub, 13.5, SetPaint.Quiet, false).At(0, 2, 0, 0)); Children.Add(SetHalo.Head(Results ? "\uE721" : View.Sign, c).At(0, 0, 0, 18));
        }
        public void Section(string s) { var h = SetHalo.Heading(s); heads[h] = s; (tail ?? this).Children.Add(h); }
        // The heading right under the title says nothing new when it is the same word, or the only one.
        public void Tidy(string title) { if (Children.Count < 2) return; string s; UIElement first = Children[1]; if (heads.TryGetValue(first, out s) && (s.Trim() == title || heads.Count == 1)) { Children.RemoveAt(1); heads.Remove(first); } else if (s != null) ((FrameworkElement)first).Margin = new Thickness(3, 2, 0, 9); }
        // Three headings or more: each becomes a drop-down, so that a page is never longer than you want it to be.
        public void Fold(string title)
        {
            Title = title; if (Results || Id == "home" || Children.Count < 4 || Children.OfType<UIElement>().Count(x => heads.ContainsKey(x)) < 3) return; var all = Children.Cast<UIElement>().ToList(); Children.Clear(); SetPart now = null; int before = 0;
            foreach (UIElement e in all) { string s; if (heads.TryGetValue(e, out s)) { heads.Remove(e); now = new SetPart(this, s.Trim(), before < 2 && parts.Count == 0); parts.Add(now); Children.Add(now.Head); Children.Add(now.Body); } else if (now == null) { before++; Children.Add(e); } else now.Body.Children.Add(e); } tail = now.Body; foreach (SetPart x in parts) x.Words();
        }
        // Drops the sections with these names, with everything below them. For pages that somebody else builds as a whole.
        public void Without(params string[] names) { Only(s => !names.Contains(s)); }
        public void Only(Func<string, bool> wanted)
        {
            bool on = wanted(""); foreach (UIElement e in Children.Cast<UIElement>().ToList()) { string s; if (heads.TryGetValue(e, out s)) on = wanted(s); if (on) continue; Forget(e); heads.Remove(e); Children.Remove(e); }
        }
        public Border Card(params UIElement[] rows) { var c = Shell(new StackPanel()); Fill(c, rows); (tail ?? this).Children.Add(c); return c; }
        static Border Shell(StackPanel s) { return new Border { Child = s, Background = SetHalo.Glass, BorderBrush = SetHalo.Rim, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(16), Margin = new Thickness(0, 0, 0, 12) }; }
        // A card that somebody wants to put in a place of its own.
        public void Out(Border card) { var at = card.Parent as Panel; if (at != null) at.Children.Remove(card); }
        public void Fill(Border card, IEnumerable<UIElement> rows) { var s = (StackPanel)card.Child; s.Children.Clear(); foreach (UIElement e in rows) Add(s, e); }
        public void Add(StackPanel s, UIElement e) { if (e == null) return; var f = e as FrameworkElement; if (s.Children.Count > 0 && !(f != null && Equals(f.Tag, "joined"))) s.Children.Add(new Border { Height = 1, Background = SetPaint.Hair, Margin = new Thickness(16, 0, 16, 0) }); s.Children.Add(e); var fold = e as SetFold; if (fold != null) { Note(fold.Head); foreach (SetLine x in fold.Inside) Note(x); } Note(e as SetLine); }
        void Note(SetLine l) { if (l == null) return; Lines.Add(l); if (l.Key == Wanted && Scroll != null) { string w = Wanted; Wanted = null; Dispatcher.BeginInvoke(new Action(delegate { if (!Dead) Jump(Scroll, w); }), DispatcherPriority.Loaded); } }
        // Other rows in a part that unfolds.
        public void Refill(SetFold f, IEnumerable<UIElement> rows) { foreach (SetLine x in f.Inside.ToList()) Lines.Remove(x); f.Fill(rows); foreach (SetLine x in f.Inside) Note(x); }
        // Rows inside this element no longer count: they are about to be replaced.
        public void Forget(DependencyObject what) { Lines.RemoveAll(l => { for (DependencyObject x = l; x != null && x != this; x = LogicalTreeHelper.GetParent(x)) if (x == what) return true; return false; }); }
        // Rows that somebody else builds as a part of a larger page: takes just these, by name, and leaves the rest.
        public UIElement[] Take(Action<SetPage> from, params string[] keys)
        {
            var p = new SetPage(View, Id); OnLeave(p.Gone); from(p); var l = new List<UIElement>(); foreach (string k in keys) { SetLine x = p.Lines.Find(y => y.Key == k); var box = x == null ? null : x.Parent as Panel; if (box == null) continue; box.Children.Remove(x); l.Add(x); } return l.ToArray();
        }
        // A page of Windows. When Halo has that page itself (and this is not it), the line leads there instead.
        public SetLine Link(string title, string sub, string uri, string glyph) { string u = uri.Contains(".") || uri.Contains(":") ? uri : "ms-settings:" + uri, to, row; if (uri != "" && SetRoute.To(u, null, out to, out row) && to != Id && Id != "windows") return new SetLine(glyph, title, sub, SetPaint.Icon("\uE76C", 11, SetPaint.Soft)) { MinHeight = 44, Tap = () => View.Go(to, row) }; return new SetLine(glyph, title, sub, SetPaint.Icon("\uE8A7", 11, SetPaint.Soft)) { MinHeight = 44, Tap = () => SetView.Launch(u) }; }
        public SetLine Switch(string glyph, string title, string sub, Func<bool> get, Action<bool> set) { return new SetLine(glyph, title, sub, new SetToggle(get, set)); }
        public SetLine Slide(string glyph, string title, string sub, double lo, double hi, double step, double v, Func<double, string> show, Action<double> set, Action done) { SetRail r; return new SetLine(glyph, title, sub, Rail(lo, hi, step, v, show, set, done, out r)); }
        public static DockPanel Rail(double lo, double hi, double step, double v, Func<double, string> show, Action<double> set, Action done, out SetRail rail)
        { var t = Ui.T(show(v), 12.5, Ui.B(200, 255, 255, 255), false); t.Width = 46; t.TextAlignment = TextAlignment.Right; var d = new DockPanel { Tag = "wide", VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(t, Edge.Right); var r = new SetRail(lo, hi, step, v, set, done) { Label = x => t.Text = show(x) }; rail = r; d.Children.Add(t); d.Children.Add(r); return d; }
        public void Jump(SetScroll s, string row)
        {
            SetLine l = Lines.Find(x => x.Key == row); Scroll = s; if (l == null) { Wanted = row; return; } for (DependencyObject x = l; x != null && x != this; x = LogicalTreeHelper.GetParent(x)) { var f = x as SetFold; if (f != null && f.Head != l) { f.Open(true); UpdateLayout(); } SetPart part = SetPart.Of(x); if (part != null) { part.Open(true, false); UpdateLayout(); } } Aim = row; AimAt = Environment.TickCount; s.Reveal(l, true); l.Flash();
        }
        void Steady() { if (Aim == null || Scroll == null || Dead) return; SetLine l = Lines.Find(x => x.Key == Aim); if (l == null || unchecked(Environment.TickCount - AimAt) > 1500) { Aim = null; return; } Dispatcher.BeginInvoke(new Action(delegate { if (!Dead) Scroll.Reveal(l, false); }), DispatcherPriority.Loaded); }   // cards above it filled up meanwhile
        // Reads slow things on another thread; until then the card shows quiet grey bars.
        public void Load<T>(Func<T> read, Action<T> show)
        {
            if (SetView.Sync) { show(read()); return; }
            Task.Run(() =>
            {
                T v = default(T); bool ok = false; try { v = read(); ok = true; } catch (Exception e) { Log.Write("settings, " + Id + ": " + e.Message); }
                Dispatcher.BeginInvoke(new Action(delegate { if (Dead) return; if (ok) try { show(v); foreach (SetPart x in parts) x.Words(); Steady(); } catch (Exception e) { Log.Write("settings, " + Id + ": " + e); } else Children.Add(Ui.T("Windows did not answer. Open this page again to try once more.", 12.5, Ui.Dim, false)); }), DispatcherPriority.Normal);
            });
        }
        public void Wait(Border card, int rows) { var l = new List<UIElement>(); for (int i = 0; i < rows; i++) l.Add(new Border { Height = 50, Padding = new Thickness(16, 0, 16, 0), Child = new Border { Height = 9, Width = 120 + i * 47 % 90, CornerRadius = new CornerRadius(4.5), Background = SetPaint.Card, HorizontalAlignment = HorizontalAlignment.Left } }); Fill(card, l); }
    }

    // ================================================================ the pages
    static partial class SetPages
    {
        static Config K { get { return Config.Now; } }
        static readonly string[] speeds = { "Off", "Calm", "Normal", "Fast" }; static readonly int[] speedMs = { 0, 280, 190, 120 };
        static void Redraw() { if (!App.Preview) App.Rebuild(); }
        static void Retile() { if (!App.Preview && App.Tiler != null) App.Tiler.Soon(); }
        internal static int Speed(int ms) { return ms == 0 ? 0 : ms > 235 ? 1 : ms >= 155 ? 2 : 3; }

        static void NoteCards(SetPage p)
        {
            Action save = p.View.Save; int now = Math.Max(0, Array.IndexOf(NoteSound.Names, K.NoteSound)); p.Section("Notification sounds");
            p.Card(OwnNote(p), new SetLine("\uE8D6", "Notification sound", "Soft and short. Apps with a sound of their own, such as Discord, keep it", new SetDrop(NoteSound.Names, now, i => { K.NoteSound = NoteSound.Names[i]; save(); NoteSound.Apply(true); })),
                p.Slide("\uE767", "Loudness of notifications", "On top of the Windows volume", 0, 100, 5, K.NoteLoud, v => (int)v + "%", v => { K.NoteLoud = (int)v; save(); }, () => NoteSound.Apply(true)),
                new SetLine("\uE768", "Hear the notification", null, SetTap.Button("Play", () => NoteSound.Apply(true), 1)));
        }
        internal static void MusicPage(SetPage p)
        {
            Song(p); Action save = p.View.Save; p.Section("In Halo"); var music = new SetLine("\uE8D6", "Music apps", "Only these count as music, so a video never takes over the bar", null); p.Card(new UIElement[] { p.Switch("\uE93C", "Announce new songs", "A small card when the next song starts", () => K.SongPopup, v => { K.SongPopup = v; save(); }), p.Switch("\uE7FC", "Also over games and full screen", "Clicks go straight through to the game", () => K.SongInGames, v => { K.SongInGames = v; save(); }) }.Concat(Switches(p, "card,dj")).Concat(new UIElement[] { music, Chips(() => K.MusicApps, l => { K.MusicApps = l; save(); }, "Add a program", null) }).ToArray());
            Lyrics.Rows(p);
        }
        internal static void Effects(SetPage p) { NoteCards(p); p.Section("When you type"); Sounds(p); }
        // A list of program names. Long lists start folded; what is open right now is offered with a plus.
        static FrameworkElement Chips(Func<List<string>> get, Action<List<string>> set, string hint, Func<List<string>> offer)
        {
            var wrap = new WrapPanel(); bool all = false; Action draw = null; string added = null; Action<string> add = s => { s = s.Trim().ToLowerInvariant(); if (s.EndsWith(".exe")) s = s.Substring(0, s.Length - 4); if (s == "" || get().Exists(x => string.Equals(x, s, StringComparison.OrdinalIgnoreCase))) return; added = s; set(new List<string>(get()) { s }); draw(); };
            SetField box = null; box = new SetField("", hint, "\uE710", s => { add(s); box.Clear(); }, false) { Width = 176, Height = 28 };
            draw = delegate
            {
                bool typing = box.Box.IsKeyboardFocused; wrap.Children.Clear(); var l = get(); int most = all || l.Count <= 14 ? l.Count : 12;
                foreach (string s in l.AsEnumerable().Reverse().Take(most))
                {
                    string x = s; var cross = new SetTap(SetPaint.Icon("\uE711", 8, Ui.Dim), delegate { var n = new List<string>(get()); n.Remove(x); set(n); draw(); }, 1, 40) { Width = 20, Height = 20, CornerRadius = new CornerRadius(10), Margin = new Thickness(3, 0, 0, 0), ToolTip = SetPaint.Tip("Remove") };
                    var c = new Border { Child = Ui.Row(Ui.T(s, 12, null, false), cross), Background = SetPaint.Well, CornerRadius = new CornerRadius(14), Padding = new Thickness(11, 0, 4, 0), Height = 28, Margin = new Thickness(0, 0, 6, 6) }; wrap.Children.Add(c); if (s == added) { added = null; SetMo.Enter(c, 6, 0); }
                }
                if (l.Count > 14) wrap.Children.Add(new SetTap(Ui.T(all ? "Show fewer" : "Show all " + l.Count, 12, null, false), delegate { all = !all; draw(); }, 1, 30) { Height = 28, CornerRadius = new CornerRadius(14), Padding = new Thickness(10, 0, 10, 0), Margin = new Thickness(0, 0, 6, 6) });
                var old = box.Parent as Panel; if (old != null) old.Children.Remove(box); box.Margin = new Thickness(0, 0, 6, 6); wrap.Children.Add(box); if (typing) box.Box.Focus();
                if (offer != null) foreach (string s in offer().Where(o => !l.Exists(y => string.Equals(y, o, StringComparison.OrdinalIgnoreCase))).Take(5)) { string x = s; wrap.Children.Add(new SetTap(Ui.Row(SetPaint.Icon("\uE710", 9, Ui.Dim), Ui.T(s, 12, Ui.Dim, false).At(6, 0, 0, 0)), () => add(x), 1, 30) { Height = 28, CornerRadius = new CornerRadius(14), Padding = new Thickness(9, 0, 11, 0), Margin = new Thickness(0, 0, 6, 6), BorderBrush = Ui.Faint, ToolTip = SetPaint.Tip("Open now: click to add") }); }
            }; draw(); return new Border { Child = wrap, Padding = new Thickness(52, 2, 10, 8), Tag = "joined" };
        }

        internal static void Tiling(SetPage p)
        { p.Section("Snapping");
            Action save = p.View.Save; p.Card(p.Switch("\uE7C4", "Places for windows", "Drag a window to the top or a side of the screen to give it a place", () => K.Snap, v => { K.Snap = v; save(); }),
                p.Switch("\uE7C2", "Light while dragging", "A glow follows the window you move", () => K.DragTrail, v => { K.DragTrail = v; save(); }),
                p.Slide("\uE799", "Window gap", "Space around windows that have a place; 0 is none", 0, 30, 1, K.Gap, v => (int)v == 0 ? "None" : (int)v + " px", v => { K.Gap = (int)v; Retile(); save(); }, null));
            p.Section("Workspaces"); SetLine many = null; Action dim = delegate { bool on = Parts.On("spaces"); many.Opacity = on ? 1 : 0.4; many.IsHitTestVisible = on; };
            var spaces = p.Switch("\uE8A9", "Workspaces", "The dots at the left of the top bar. Off gives you one desktop, and Win + 1 to 9 back to Windows", () => Parts.On("spaces"), v => { Parts.Set("spaces", v); dim(); });
            SetRail rail; int want = Parts.On("spaces") ? Math.Max(2, K.Workspaces) : K.Parts.Spaces > 1 ? K.Parts.Spaces : 5; many = new SetLine("\uE710", "Number of workspaces", "Per monitor. Win + a number goes there, with Shift it takes the window along", SetPage.Rail(2, 9, 1, want, v => ((int)v).ToString(), v => want = (int)v, () => Spaces(want, save), out rail)); p.Card(spaces, many); dim();
            p.Section("Automatic tiling"); p.Card(p.Switch("\uF0E2", "Tile windows", "Windows share the screen by themselves. Off puts them back where they were. Win + Shift + T.", () => K.Tiling, v => { if (App.Preview || App.Tiler == null) K.Tiling = v; else App.Tiler.SetTiling(v); save(); }));
            string[] kinds = { "dwindle", "master", "columns", "monocle" }, names = { "Side by side", "Main + stack", "Columns", "One at a time" }; var cards = new List<Border>(); var grid = new SetTiles { Least = 118, Gap = 10, Even = true }; var pick = Array.IndexOf(kinds, K.Layout);
            Action<int> mark = n => { for (int i = 0; i < 4; i++) { cards[i].BorderBrush = i == n ? (Brush)SetPaint.Accent : Ui.Faint; } };
            for (int i = 0; i < 4; i++) { int n = i; var t = Ui.T(names[i], 12.5, null, false).At(0, 9, 0, 0); t.HorizontalAlignment = HorizontalAlignment.Center; var b = new Border { Child = Ui.Col(new SetPicture(kinds[i]), t), BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(9), Padding = new Thickness(10, 12, 10, 9), Background = Ui.Clear }; cards.Add(b); grid.Children.Add(new SetTap(b, delegate { K.Layout = kinds[n]; mark(n); save(); if (!App.Preview && App.Tiler != null) foreach (Mon m in App.Tiler.Mons.ToList()) App.Tiler.SetLayout(m, kinds[n]); }, 1, 16) { CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(0) }); }
            mark(Math.Max(0, pick)); var line = new SetLine("\uF0E2", "Layout", "For every monitor and workspace. Win + J changes only the one you are on.", null); p.Card(line, new Border { Child = grid, Padding = new Thickness(16, 4, 16, 16), Tag = "joined" });
            p.Card(new SetLine("\uE733", "Never tile", "These keep their own size and place, like games and launchers. Counts for windows opened from now on.", null), Chips(() => K.NeverTile, l => { K.NeverTile = l; save(); }, "Add a program", SetData.Running));
        }
        // Windows on a workspace that goes away first move to the last one that stays; otherwise they would wait off screen for ever.
        internal static void Spaces(int n, Action save)
        {
            if (n == K.Workspaces) return; Tiler t = App.Tiler; if (!App.Preview && t != null && n < K.Workspaces) { foreach (Mon m in t.Mons.ToList()) if (t.Current(m) > n) t.Go(m, n, false); foreach (Win w in t.Wins.ToList()) if (w.Space > n) t.Send(w, n); foreach (string m in t.Space.Keys.ToList()) if (t.Space[m] > n) t.Space[m] = n; }
            K.Workspaces = n; if (save != null) save(); if (App.Tiler != null) Redraw();
        }
        internal static T Find<T>(DependencyObject o) where T : class { var x = o as T; if (x != null) return x; for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) { x = Find<T>(VisualTreeHelper.GetChild(o, i)); if (x != null) return x; } return null; }

        public static void Display(SetPage p)
        {
            var map = p.Card(); map.Child = new Border { Height = 372 }; var card = p.Card(); p.Wait(card, 2);
            NightCard(p);
            p.Load(SetData.Screens, all =>
            {
                if (all.Count == 0) return; var m = new SetMap(all); var tell = Ui.T("", 13, null, false); var hint = Ui.T(all.Count > 1 ? "Drag a monitor to where it stands on your desk. The mouse crosses where the edge is lit. Arrow keys move it 1 px." : "", 12, Ui.Dim, false).At(0, 2, 12, 0); hint.TextWrapping = TextWrapping.Wrap; hint.TextTrimming = TextTrimming.None; var use = SetTap.Button("Apply", () => p.View.TryPlaces(m), 1); var undo = SetTap.Button("Undo", m.Reset, 0); undo.Margin = new Thickness(0, 0, 8, 0); var chief = SetTap.Button("Make main", () => m.MakeMain(m.Sel), 0); chief.Margin = new Thickness(0, 0, 8, 0);
                Action look = delegate { tell.Text = m.Tell; bool d = m.Dirty; foreach (var x in new[] { use, undo }) { x.Opacity = d ? 1 : 0.35; x.IsHitTestVisible = d; } bool c = m.Sel != m.Main; chief.Opacity = c ? 1 : 0.35; chief.IsHitTestVisible = c; }; m.Changed = look; var keys = Ui.Row(chief, undo, use); DockPanel.SetDock(keys, Edge.Right); var foot = new DockPanel { Margin = new Thickness(0, 12, 0, 0) }; foot.Children.Add(keys); foot.Children.Add(Ui.Col(tell, hint)); if (all.Count < 2) foot.Visibility = Visibility.Collapsed; var stack = new DockPanel(); DockPanel.SetDock(foot, Edge.Bottom); stack.Children.Add(foot); stack.Children.Add(m);
                map.Child = new Border { Child = stack, Height = all.Count > 1 ? 372 : 230, Padding = new Thickness(16) }; Action<int> show = n => { m.Mark(n); look(); p.Fill(card, Modes(p, all[n], n)); }; m.Pick = show; int first = p.View.Trial.Dev == null ? 0 : Math.Max(0, all.FindIndex(x => x.Dev == p.View.Trial.Dev)); show(first);
            });
        }
        static List<UIElement> Modes(SetPage p, SetScreen s, int n)
        {
            p.Lines.RemoveAll(l => l.Key == "Resolution" || l.Key == "Refresh rate" || l.Key == "Scale" || l.Key == "Orientation" || l.Key == "HDR"); var sizes = s.Modes.GroupBy(m => m.Size).Select(g => g.First()).OrderByDescending(m => (long)m.W * m.H).ToList(); var rates = s.Modes.Where(m => m.W == s.Now.W && m.H == s.Now.H).OrderByDescending(m => m.Hz).ToList(); string native = sizes.Count > 0 ? sizes[0].Size : "";
            var a = new SetDrop(sizes.Select(m => m.Size).ToArray(), sizes.FindIndex(m => m.Size == s.Now.Size), i => { var z = sizes[i]; var best = s.Modes.Where(m => m.W == z.W && m.H == z.H).OrderBy(m => Math.Abs(m.Hz - s.Now.Hz)).ThenByDescending(m => m.Hz).First(); p.View.TryMode(s, best); });
            var b = new SetDrop(rates.Select(m => m.Hz + " Hz").ToArray(), rates.FindIndex(m => m.Same(s.Now)), i => p.View.TryMode(s, rates[i])); int top = rates.Count > 0 ? rates[0].Hz : 0; string name = s.Name == "" ? "Monitor " + (n + 1) : s.Name;
            return new List<UIElement> { new SetLine("\uE740", "Resolution", name + (native != "" ? ", largest is " + native : ""), a), new SetLine("\uE72C", "Refresh rate", top > s.Now.Hz ? "This monitor can go up to " + top + " Hz" : "The highest this monitor offers at this resolution", b), Size(p, s), Turned(p, s), Hdr(p, s), new SetLine("\uE946", "Trying a mode is safe", "It goes back after 15 seconds unless you choose to keep it", null) };
        }

        public static void Sound(SetPage p)
        {
            var outs = Side(p, false); var ins = Side(p, true);
            Action list = delegate { outs(true); ins(true); }, level = delegate { outs(false); ins(false); }; Audio.Changed += list; Audio.LevelChanged += level; p.OnLeave(delegate { Audio.Changed -= list; Audio.LevelChanged -= level; }); if (!App.Preview) Audio.Refresh(); list();
        }
        static Action<bool> Side(SetPage p, bool input)
        {
            string title = input ? "Input" : "Output"; p.Section(title); var card = p.Card(); SetRail rail; var bar = SetPage.Rail(0, 100, 1, Audio.Level(input).Percent, v => Math.Round(v) + "%", v => Audio.SetVolume(input, v), null, out rail); var icon = new SetTap(Ui.I(input ? "\uE720" : "\uE767", 15), () => Audio.SetMute(input, !Audio.Level(input).Muted), 1, 32) { Width = 30, Height = 30, Margin = new Thickness(-4, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            var lvl = new SetLine(icon, input ? "Microphone level" : "Volume", null, bar); var rows = new List<SetLine>(); string seen = null; bool unfolded = false;
            return devices =>
            {
                AudioLevel l = Audio.Level(input); rail.Show(l.Percent, true); bar.Opacity = l.Has ? l.Muted ? 0.45 : 1 : 0.35; bar.IsHitTestVisible = l.Has; ((TextBlock)icon.Child).Text = l.Muted ? input ? "\uF781" : "\uE74F" : input ? "\uE720" : l.Percent < 34 ? "\uE993" : l.Percent < 67 ? "\uE994" : "\uE767"; icon.ToolTip = SetPaint.Tip(l.Muted ? "Sound on" : "Mute"); lvl.Say(!l.Has ? "Not available" : l.Muted ? "Muted" : null); if (!devices) return;
                var d = input ? Audio.Inputs : Audio.Outputs; string sig = string.Join("|", d.Select(x => x.Id + x.Name + x.Detail + x.Current + x.Calls)) + Audio.Loaded; if (sig == seen) return; seen = sig; p.Lines.RemoveAll(x => rows.Contains(x) || x == lvl); rows.Clear(); var o = new List<UIElement> { lvl };
                var fold = new List<UIElement>(); foreach (AudioDevice x in AudioUse.Order(d, K.Heard)) { AudioDevice dev = x; var tick = SetPaint.Icon("\uE73E", 12, x.Current ? (Brush)SetPaint.Accent : Brushes.Transparent); var line = new SetLine(x.Glyph, x.Name, x.Detail != "" ? x.Detail : x.Calls && !x.Current ? "Used for calls" : null, tick) { MinHeight = 44, Tap = () => { if (!dev.Current) { AudioUse.Chosen(dev.Id); Audio.SetDefault(dev.Id); } } }; if (!x.Current) line.Title.Foreground = Ui.B(190, 255, 255, 255); rows.Add(line); if (rows.Count <= AudioUse.Open) o.Add(line); else fold.Add(line); } if (fold.Count == 1) { o.AddRange(fold); fold.Clear(); }
                if (rows.Count > 0) rows[0].Key = title; else { var none = new SetLine(input ? "\uE720" : "\uE7F5", Audio.Loaded ? input ? "No microphone connected" : "No speakers connected" : "Looking for devices\u2026", null, null) { Key = title }; rows.Add(none); o.Add(none); } if (fold.Count > 0) { var more = new SetFold("\uE8B7", "Other devices", fold.Count + " that you use less", fold.ToArray()); more.Head.Key = input ? "Other microphones" : "Other speakers"; more.Head.Tap += delegate { unfolded = more.Opened; }; if (unfolded) more.Open(true); o.Add(more); } p.Fill(card, o);
            };
        }

        public static void Sounds(SetPage p)
        {
            K.Sounds.Fix(); SoundSet s = K.Sounds; Action save = delegate { p.View.Save(); KeySound.Apply(); }; int now = Array.IndexOf(KeySound.Packs, s.Pack), own = KeySound.Packs.Length - 1; SetLine mine = null;
            Action<string> use = path => { if (path == null) return; s.File = path; s.Pack = "own"; KeySound.Reread(); save(); KeySound.Try(); p.View.Again(); };
            p.Card(p.Switch("\uE765", "Sound when you type", "Halo hears that a key is pressed, not what you write. Nothing is kept.", () => s.On, v => { s.On = v; save(); }),
                new SetLine("\uE8D6", "Kind of sound", "Pick the keyboard you like to hear", new SetDrop(KeySound.Names, now, i => { s.Pack = KeySound.Packs[i]; save(); if (i != own || s.File != "") KeySound.Try(); else mine.Flash(); })),
                p.Slide("\uE767", "Loudness", "On top of the Windows volume", 0, 100, 1, s.Volume, v => (int)v + "%", v => { s.Volume = (int)v; save(); }, KeySound.Try),
                new SetLine("\uE768", "Hear it", "A few words at your settings, also while it is off", SetTap.Button("Try it", KeySound.Try, 1)));
            var file = SetTap.Button("Choose file", () => use(SoundDialog.Pick(p, false)), 0); var folder = SetTap.Button("Choose folder", () => use(SoundDialog.Pick(p, true)), 0); folder.Margin = new Thickness(8, 0, 0, 0); const string help = "A WAV file, a folder with down.wav, up.wav, space.wav and enter.wav, or a Mechvibes pack";
            mine = new SetLine("\uE8B7", "Your own sounds", s.File == "" ? help : "Looking\u2026", Ui.Row(file, folder)); p.Card(mine); if (s.File != "") { string path = s.File; p.Load(() => { string said; SoundFiles.Load(path, out said); return said; }, said => mine.Say(said)); }
            p.Section("When"); p.Card(p.Switch("\uE74A", "When a key comes up", "A softer second sound, like a real keyboard", () => s.Up, v => { s.Up = v; save(); }), p.Switch("\uE7FC", "Also in games", "Off means silent while a full-screen game is in front", () => s.Games, v => { s.Games = v; save(); }));
            p.Section("More sounds"); p.Card(p.Switch("\uE962", "Mouse clicks", "A soft click for the mouse buttons, not in games", () => s.Mouse, v => { s.Mouse = v; save(); }), p.Switch("\uE7F5", "Halo sounds", "Soft sounds that go with what happens: panels, switches, windows, start and shutdown", () => s.Ui, v => { s.Ui = v; save(); }));
        }

        static UIElement Value(string title, string value, string glyph)
        {
            if (string.IsNullOrEmpty(value)) return null; var t = Ui.T(value, 12.5, Ui.B(205, 255, 255, 255), false); t.MaxWidth = 430; if (App.Preview) return new SetLine(glyph, title, null, t) { MinHeight = 44 }; SetLine l = null; string v = value; l = new SetLine(glyph, title, null, t) { MinHeight = 44, ToolTip = SetPaint.Tip("Click to copy") };
            l.Tap = delegate { try { Clipboard.SetText(v); t.Text = "Copied"; } catch (COMException) { t.Text = "Clipboard is busy"; } var c = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) }; c.Tick += delegate { c.Stop(); t.Text = v; }; c.Start(); }; return l;
        }
        // A value that stays hidden behind dots until the gate is open. The value itself is never put in the window before that, nor in a tooltip.
        internal static SetLine Secret(PrivacyGate g, string title, string value, string glyph)
        {
            if (string.IsNullOrEmpty(value)) return null; var t = Ui.T("", 12.5, Ui.B(205, 255, 255, 255), false); t.MaxWidth = 430; var l = new SetLine(glyph, title, null, t) { MinHeight = 44 }; string note = null; bool was = false;
            Action draw = delegate
            {
                bool on = g.Shown; if (!on) note = null; string s = !on ? Privacy.Dots : note ?? value; if (t.Text != s) t.Text = s; t.Foreground = on ? Ui.B(205, 255, 255, 255) : SetPaint.Soft; if (on == was) return; was = on; if (!SetMo.Off) Ui.Fade(t, 0, 1, 0, 180); l.ToolTip = on ? SetPaint.Tip("Click to copy") : null; if (l.Tap == null && !App.Preview) l.Tap = delegate
                {
                    if (!g.Shown) return; try { Clipboard.SetText(value); note = "Copied"; } catch (COMException) { note = "Clipboard is busy"; } t.Text = note; var c = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) }; c.Tick += delegate { c.Stop(); note = null; t.Text = g.Shown ? value : Privacy.Dots; }; c.Start();
                };
            }; g.Watch(draw); return l;
        }
        internal static SetTap Eye(PrivacyGate g)
        {
            var i = Ui.I("\uE7B3", 15); var b = new SetTap(i, g.Toggle, 1, 32) { Width = 34, Height = 30, VerticalAlignment = VerticalAlignment.Center }; string tip = null;
            g.Watch(delegate { i.Text = g.Shown ? "\uED1A" : "\uE7B3"; b.Opacity = g.Asking ? 0.45 : 1; string s = g.Shown ? "Hide" : g.Asking ? "Waiting for you" : "Show. Halo asks for your password or PIN first."; if (s == tip) return; tip = s; b.ToolTip = SetPaint.Tip(s); global::System.Windows.Automation.AutomationProperties.SetName(b, s); }); return b;
        }
        // One private value in a list of ordinary ones: the eye stands beside it.
        static UIElement Hidden(PrivacyGate g, string title, string value, string glyph) { SetLine l = Secret(g, title, value, glyph); if (l != null) l.Beside(Eye(g)); return l; }
        static SetLine Guard(PrivacyGate g, string title)
        {
            var l = new SetLine("\uE72E", title, "", Eye(g)); g.Watch(() => l.Say(g.Shown ? "Hidden again in " + g.Left + " s" : g.Asking ? "Waiting for you\u2026" : g.Refused ? "Still hidden" : "Hidden. Press the eye and type your password or PIN.")); return l;
        }
        public static void Bluetooth(SetPage p) { BluePage(p); }

        const string Theme = "HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize";
        internal static bool Flag(string n) { object v = SetSystem.Now.Get(Theme, n); return !(v is int) || (int)v != 0; }   // missing means on, which is light mode
        internal static void SetFlag(string n, bool on) { SetSystem.Now.Put(Theme, n, on ? 1 : 0, RegistryValueKind.DWord); SetSystem.Now.ThemeChanged(); }
        public static void Look(SetPage p)
        {
            string[] two = { "Light", "Dark" }; p.Card(new SetLine("\uE977", "Windows mode", "Start, taskbar and system panels", new SetPick(two, Flag("SystemUsesLightTheme") ? 0 : 1, n => SetFlag("SystemUsesLightTheme", n == 0))), new SetLine("\uE71D", "App mode", "Apps that follow Windows change at once", new SetPick(two, Flag("AppsUseLightTheme") ? 0 : 1, n => SetFlag("AppsUseLightTheme", n == 0))),
                p.Switch("\uE727", "Transparency effects", "Halo\u2019s glass needs this too; without it panels turn solid", () => Flag("EnableTransparency"), v => SetFlag("EnableTransparency", v)));
            TintCard(p);
        }
        // Startup apps have one place: the task manager.
        internal static void Boot(SetPage p) { p.Card(new SetLine("\uE7B5", "Startup apps", "What starts by itself with the PC. Opens the Task Manager", SetPaint.Icon("\uE8A7", 11, SetPaint.Soft)) { Tap = () => { if (!App.Preview) TaskHub.Open("startup"); } }); }
        // Icons are fetched one by one on their own thread and appear when they are ready.
        static readonly System.Collections.Concurrent.BlockingCollection<Action> jobs = new System.Collections.Concurrent.BlockingCollection<Action>(); static Thread worker;
        static FrameworkElement Pic(SetPage p, string file)
        {
            var pic = new Image { Width = 22, Height = 22 }; RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality); var ghost = SetPaint.Icon("\uECAA", 15, Ui.B(120, 255, 255, 255)); var g = new Grid { Width = 24, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left }; g.Children.Add(ghost); g.Children.Add(pic); if (string.IsNullOrEmpty(file) || App.Preview) return g;
            if (worker == null) { worker = new Thread(delegate() { foreach (Action a in jobs.GetConsumingEnumerable()) try { a(); } catch (Exception e) { Log.Write("settings icon: " + e.Message); } }) { IsBackground = true, Name = "Halo settings icons", Priority = ThreadPriority.BelowNormal }; worker.SetApartmentState(ApartmentState.STA); worker.Start(); }
            jobs.Add(delegate { if (p.Dead || !file.StartsWith("shell:") && !File.Exists(file)) return; BitmapSource b = N.Icon(file, 32); if (b != null) p.Dispatcher.BeginInvoke(new Action(delegate { if (p.Dead) return; pic.Source = b; ghost.Visibility = Visibility.Collapsed; if (!SetMo.Off) Ui.Fade(pic, 0, 1, 0, 160); }), DispatcherPriority.Background); }); return g;
        }

        internal static readonly Guid Video = new Guid("7516b95f-f776-4464-8c53-06167f40cc99"), VideoOff = new Guid("3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e"), Sleep = new Guid("238c9fa8-0aad-41ed-83f4-97be242c8f20"), SleepAfter = new Guid("29f6c1db-86da-48c5-9fdb-f2b67b1f44da");
        internal static string Time(uint s) { return s == 0 ? "Never" : s < 60 ? s + " seconds" : s == 60 ? "1 minute" : s % 3600 != 0 ? s / 60 + " minutes" : s == 3600 ? "1 hour" : s / 3600 + " hours"; }
        internal static List<uint> Times(uint now) { var l = new List<uint> { 60, 180, 300, 600, 900, 1200, 1800, 2700, 3600, 7200, 10800, 18000 }; if (now != 0 && !l.Contains(now)) { l.Add(now); l.Sort(); } l.Add(0); return l; }
        static SetDrop After(uint now, Guid sub, Guid what) { var l = Times(now); return new SetDrop(l.Select(Time).ToArray(), l.IndexOf(now), i => SetSystem.Now.PowerPut(sub, what, l[i])); }
        public static void Power(SetPage p)
        {
            ISetSystem s = SetSystem.Now; PaceCard(p); var plans = SetData.Plans(); Guid now = s.Plan(); var l = new List<UIElement>(); if (plans.Count > 0) l.Add(new SetLine("\uEC4A", "Power plan", "Each plan has its own times for the screen and sleep", new SetDrop(plans.Select(x => x.Value).ToArray(), plans.FindIndex(x => x.Key == now), i => { int own = HaloPlans.Of(plans[i].Key); if (own >= 0 && !App.Preview) { PaceMode.Choose(PaceMode.Id(own)); return; } SetSystem.Now.SetPlan(plans[i].Key); p.Dispatcher.BeginInvoke(new Action(delegate { if (!p.Dead) p.View.Again(); }), DispatcherPriority.Background); })));
            l.AddRange(Switches(p, "light")); Action tune = () => { if (!App.Preview || SetView.Sync) OpenTuning(); }; l.Add(new SetLine("\uE9D9", "Optimise", "Tweaks that make this PC faster, each with its risk and a way back. In the Task Manager", SetTap.Button("Open", tune, 0)) { Tap = tune }); p.Card(l.ToArray());
            uint a = s.PowerGet(Video, VideoOff), b = s.PowerGet(Sleep, SleepAfter); p.Section("Screen and sleep"); p.Card(new SetLine("\uE7F4", "Turn off the screen", "After this long without input", After(a, Video, VideoOff)), new SetLine("\uE708", "Put the PC to sleep", "Running apps stay as they are", After(b, Sleep, SleepAfter)));
            PowerMore(p);
        }

        public static void System(SetPage p)
        {
            var gate = new PrivacyGate(() => Privacy.Window(p)); p.OnLeave(gate.Close); p.Card(Badge(p)); var card = p.Card(); p.Wait(card, 5); p.Section("Storage"); var disks = p.Card(); p.Wait(disks, 2); DriveCard(p); p.Section("Change"); p.Card(NameLine(p));
            p.Load(SetData.Pc, x =>
            {
                p.Fill(card, new[] { Hidden(gate, "Name", x.Name, "\uE977"), Value("Processor", x.Cpu, "\uE950"), Value("Graphics card", x.Gpu, "\uE7FC"), Value("Memory", x.Ram, "\uE964"), Value("System", Os.Full, "\uE946"), Value("Built on", x.Windows, "\uE8A9"), Value("Running for", x.Up, "\uE823") }.Where(e => e != null)); var l = new List<UIElement>();
                foreach (SetDrive d in x.Drives) l.Add(new SetDisk(d)); Space(p, l); p.Fill(disks, l);
            });
        }

        static readonly string[] groups = { "System", "nightlight,display-advancedgraphics,quiethours,multitasking,remotedesktop,optionalfeatures,recovery,troubleshoot,activation,developers", "Network", "network-vpn,network-proxy,network-mobilehotspot,network-airplanemode", "Devices and look", "devices-touchpad,themes,lockscreen,easeofaccess", "Account", "signinoptions,otherusers" };
        internal static List<string> Grouped() { var l = new List<string>(); for (int i = 1; i < groups.Length; i += 2) l.AddRange(groups[i].Split(',')); return l; }
        public static void Windows(SetPage p)
        {
            for (int i = 0; i < groups.Length; i += 2)
            {
                p.Section(groups[i]); var t = new SetTiles { Least = 196, Gap = 6 };
                foreach (string u in groups[i + 1].Split(',')) { StartPage g = StartPage.All.FirstOrDefault(x => x.Uri == u); if (g == null) continue; string uri = "ms-settings:" + u; var r = new DockPanel(); var ic = new Border { Width = 28, Child = SetPaint.Icon(g.Glyph, 14, Ui.B(205, 255, 255, 255)) }; DockPanel.SetDock(ic, Edge.Left); r.Children.Add(ic); r.Children.Add(Ui.T(g.Name, 12.5, null, false).At(6, 0, 0, 0)); t.Children.Add(new SetTap(r, () => SetView.Launch(uri), 15, 34) { Height = 40, Padding = new Thickness(8, 0, 8, 0), CornerRadius = new CornerRadius(9) }); }
                p.Children.Add(t.At(0, 0, 0, 4));
            }
            p.Children.Add(new Border { Height = 12 }); p.Card(p.Link("Open Windows settings", "The home page, in case something is missing here", "", "\uE713"));
        }
    }

    // Equal cells, as many next to each other as fit.
    class SetTiles : Panel
    {
        public double Least = 160, Gap = 8; public bool Even;   // Even: rather two rows of two than three and one

        int Cols(double w) { return Math.Max(1, Math.Min(Math.Max(1, InternalChildren.Count), (int)((w + Gap) / (Least + Gap)))); } int Cols(double w, int n) { int c = Cols(w); return Even && c > 2 && c < n && n % c == 1 ? c - 1 : c; }
        protected override Size MeasureOverride(Size a) { double w = double.IsInfinity(a.Width) ? 600 : a.Width, h = 0, all = 0; int c = Cols(w, InternalChildren.Count); double cw = (w - Gap * (c - 1)) / c; for (int i = 0; i < InternalChildren.Count; i++) { InternalChildren[i].Measure(new Size(cw, double.PositiveInfinity)); h = Math.Max(h, InternalChildren[i].DesiredSize.Height); if (i % c == c - 1 || i == InternalChildren.Count - 1) { all += h + (all > 0 ? Gap : 0); h = 0; } } return new Size(w, all); }
        protected override Size ArrangeOverride(Size s) { int c = Cols(s.Width, InternalChildren.Count); double cw = (s.Width - Gap * (c - 1)) / c, y = 0; for (int i = 0; i < InternalChildren.Count; i += c) { double h = 0; for (int k = i; k < Math.Min(i + c, InternalChildren.Count); k++) h = Math.Max(h, InternalChildren[k].DesiredSize.Height); for (int k = i; k < Math.Min(i + c, InternalChildren.Count); k++) InternalChildren[k].Arrange(new Rect((k - i) * (cw + Gap), y, cw, h)); y += h + Gap; } return s; }
    }

    // A little drawing of a tiling layout.
    class SetPicture : FrameworkElement
    {
        readonly string kind; public SetPicture(string k) { kind = k; Height = 58; Width = 96; HorizontalAlignment = HorizontalAlignment.Center; }
        static readonly Brush strong = Ui.B(170, 255, 255, 255), weak = Ui.B(70, 255, 255, 255);
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, h = ActualHeight; Action<double, double, double, double, bool> r = (x, y, a, b, s) => d.DrawRoundedRectangle(s ? strong : weak, null, new Rect(x * w + 1.5, y * h + 1.5, a * w - 3, b * h - 3), 4, 4);
            if (kind == "dwindle") { r(0, 0, 0.5, 1, true); r(0.5, 0, 0.5, 0.5, false); r(0.5, 0.5, 0.25, 0.5, false); r(0.75, 0.5, 0.25, 0.5, false); } else if (kind == "master") { r(0, 0, 0.6, 1, true); for (int i = 0; i < 3; i++) r(0.6, i / 3.0, 0.4, 1 / 3.0, false); } else if (kind == "columns") for (int i = 0; i < 3; i++) r(i / 3.0, 0, 1 / 3.0, 1, i == 0); else r(0, 0, 1, 1, true);
        }
    }

    class SetSpot { public string Dev; public int X, Y; }

    // Where a monitor may stand: against another one, never over it, with a little pull towards tidy positions.
    static class SetPlace
    {
        static bool Over(RECT a, RECT b) { return a.L < b.R && a.R > b.L && a.T < b.B && a.B > b.T; }
        static int Pull(int v, int magnet, params int[] to) { foreach (int t in to) if (Math.Abs(v - t) <= magnet) return t; return v; }
        public static RECT Fit(RECT r, List<RECT> others, int magnet)
        {
            RECT best = r; double least = double.MaxValue; int w = r.W, h = r.H;
            foreach (RECT a in others)
            {
                int sy = Math.Min(h, a.H) / 10, sx = Math.Min(w, a.W) / 10, y = Pull(Math.Max(a.T - h + sy, Math.Min(a.B - sy, r.T)), magnet, a.T, a.B - h, a.T + (a.H - h) / 2), x = Pull(Math.Max(a.L - w + sx, Math.Min(a.R - sx, r.L)), magnet, a.L, a.R - w, a.L + (a.W - w) / 2);
                foreach (var p in new[] { new RECT(a.L - w, y, a.L, y + h), new RECT(a.R, y, a.R + w, y + h), new RECT(x, a.T - h, x + w, a.T), new RECT(x, a.B, x + w, a.B + h) }) { if (others.Exists(o => Over(o, p))) continue; double dx = p.L - r.L, dy = p.T - r.T, d = dx * dx + dy * dy; if (d < least) { least = d; best = p; } }
            }
            return best;
        }
        // The edges where the mouse goes from one monitor to the other: x1, y1, x2, y2.
        public static List<RECT> Seams(IList<RECT> l) { var o = new List<RECT>(); for (int i = 0; i < l.Count; i++) for (int j = 0; j < l.Count; j++) { if (i == j) continue; RECT a = l[i], b = l[j]; if (a.R == b.L) { int t = Math.Max(a.T, b.T), e = Math.Min(a.B, b.B); if (e > t) o.Add(new RECT(a.R, t, a.R, e)); } if (a.B == b.T) { int t = Math.Max(a.L, b.L), e = Math.Min(a.R, b.R); if (e > t) o.Add(new RECT(t, a.B, e, a.B)); } } return o; }
        // Windows counts from the top left corner of the main monitor.
        public static List<SetSpot> Spots(List<SetScreen> all, IList<RECT> l, int main) { return all.Select((s, i) => new SetSpot { Dev = s.Dev, X = l[i].L - l[main].L, Y = l[i].T - l[main].T }).ToList(); }
        public static string Tell(string a, RECT r, string b, RECT m)
        {
            if (r.R == m.L || r.L == m.R) { int d = r.T - m.T; return a + (d == 0 ? " starts level with " + b : " starts " + Math.Abs(d) + " px " + (d < 0 ? "above " : "below ") + "the top of " + b); }
            int e = r.L - m.L; return a + (e == 0 ? " lines up with the left side of " + b : " starts " + Math.Abs(e) + " px " + (e < 0 ? "left" : "right") + " of the left side of " + b);
        }
    }

    // The monitors as they stand on your desk. Drag them, or use the arrow keys for single pixels.
    class SetMap : Panel
    {
        class Seam : FrameworkElement { public Action<DrawingContext> Paint; protected override void OnRender(DrawingContext d) { Paint(d); } }
        readonly List<SetScreen> all; readonly List<Border> plates = new List<Border>(); readonly List<TextBlock> notes = new List<TextBlock>(); readonly Seam seam = new Seam { IsHitTestVisible = false }; public Action<int> Pick; public Action Changed = delegate { }; RECT u; public readonly List<RECT> At; public int Main; readonly int main0; int drag = -1, sel; Point from; RECT start; bool moved;
        public SetMap(List<SetScreen> l)
        {
            all = l; At = l.Select(s => s.Full).ToList(); Main = main0 = Math.Max(0, l.FindIndex(s => s.Primary)); View(); ClipToBounds = true; Background = Ui.Clear;
            for (int i = 0; i < l.Count; i++)
            {
                int n = i; SetScreen s = l[i]; var name = Ui.T(Called(i), 13, null, true); var size = Ui.T(s.Now.Size, 12, Ui.B(190, 255, 255, 255), false).At(0, 3, 0, 0); var hz = Ui.T("", 12, Ui.Dim, false).At(0, 1, 0, 0); notes.Add(hz); var c = Ui.Col(name, size, hz); c.VerticalAlignment = VerticalAlignment.Center; foreach (TextBlock t in c.Children) t.HorizontalAlignment = HorizontalAlignment.Center;
                var b = new Border { Child = c, CornerRadius = new CornerRadius(8), Background = SetPaint.Well, BorderThickness = new Thickness(1.5), Padding = new Thickness(6), Focusable = true, FocusVisualStyle = null, Cursor = l.Count > 1 ? Cursors.SizeAll : Cursors.Arrow, RenderTransform = new TranslateTransform() }; plates.Add(b); Children.Add(b);
                b.MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; b.Focus(); Choose(n); if (all.Count < 2) return; drag = n; moved = false; from = e.GetPosition(this); start = At[n]; Panel.SetZIndex(b, 2); b.CaptureMouse(); };
                b.MouseMove += delegate(object o, MouseEventArgs e) { if (drag != n) return; Point p = e.GetPosition(this); if (!moved && (p - from).Length < 4) return; moved = true; double k = K(RenderSize); var r = new RECT(start.L + (int)((p.X - from.X) / k), start.T + (int)((p.Y - from.Y) / k), 0, 0); r.R = r.L + start.W; r.B = r.T + start.H; Move(n, r, (int)(9 / k)); };
                b.MouseLeftButtonUp += delegate { if (drag != n) return; drag = -1; b.ReleaseMouseCapture(); Panel.SetZIndex(b, 0); if (moved) Settle(); }; b.LostMouseCapture += delegate { if (drag == n) { drag = -1; Settle(); } };
                b.KeyDown += delegate(object o, KeyEventArgs e) { int d = (Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? 10 : 1, x = e.Key == Key.Left ? -d : e.Key == Key.Right ? d : 0, y = e.Key == Key.Up ? -d : e.Key == Key.Down ? d : 0; if (x == 0 && y == 0 || all.Count < 2) return; e.Handled = true; RECT r = At[n]; Move(n, new RECT(r.L + x, r.T + y, r.R + x, r.B + y), 0); };
            }
            seam.Paint = Draw; Children.Add(seam); Panel.SetZIndex(seam, 3); Label();
        }
        string Called(int i) { return all[i].Name == "" ? "Monitor " + (i + 1) : all[i].Name; }
        void Label() { for (int i = 0; i < notes.Count; i++) notes[i].Text = all[i].Now.Hz + " Hz" + (i == Main ? ", main" : ""); }
        void View() { int l = At.Min(s => s.L), t = At.Min(s => s.T), r = At.Max(s => s.R), b = At.Max(s => s.B), m = all.Count > 1 ? Math.Max(r - l, b - t) / 12 : 0; u = new RECT(l - m, t - m, r + m, b + m); }
        void Choose(int n) { sel = n; if (Pick != null) Pick(n); }
        public int Sel { get { return sel; } }
        internal void Move(int n, RECT r, int magnet) { RECT f = SetPlace.Fit(r, At.Where((x, i) => i != n).ToList(), magnet); if (f.Same(At[n])) return; At[n] = f; InvalidateMeasure(); InvalidateArrange(); seam.InvalidateVisual(); Changed(); }
        void Settle() { Glide(View); }
        void Glide(Action a)   // the view fits itself around the new arrangement; the plates glide along
        {
            var was = plates.Select((p, i) => Cell(i, RenderSize)).ToList(); a(); InvalidateMeasure(); InvalidateArrange(); seam.InvalidateVisual(); if (SetMo.Off) return;
            for (int i = 0; i < plates.Count; i++) { Rect c = Cell(i, RenderSize); var t = (TranslateTransform)plates[i].RenderTransform; t.BeginAnimation(TranslateTransform.XProperty, Ui.Spring(was[i].X - c.X, 0, 0, 340)); t.BeginAnimation(TranslateTransform.YProperty, Ui.Spring(was[i].Y - c.Y, 0, 0, 340)); }
            Ui.Fade(seam, 0, 1, 260, 260);
        }
        public void Reset() { Glide(delegate { for (int i = 0; i < all.Count; i++) At[i] = all[i].Full; Main = main0; View(); }); Label(); Changed(); }
        public void MakeMain(int n) { Main = n; Label(); Changed(); }
        public bool Dirty { get { if (Main != main0) return true; for (int i = 0; i < all.Count; i++) if (!At[i].Same(all[i].Full)) return true; return false; } }
        public List<SetSpot> Want { get { return SetPlace.Spots(all, At, Main); } } public List<SetSpot> Was { get { return SetPlace.Spots(all, all.Select(s => s.Full).ToList(), main0); } } public string MainDev { get { return all[Main].Dev; } } public string WasMain { get { return all[main0].Dev; } }
        public string Tell { get { if (all.Count < 2) return ""; int o = sel == Main ? Enumerable.Range(0, all.Count).First(i => i != Main) : sel; return SetPlace.Tell(Called(o), At[o], Called(Main), At[Main]); } }
        void Draw(DrawingContext d)
        {
            if (all.Count < 2) return; double k = K(RenderSize), ox = (ActualWidth - u.W * k) / 2, oy = (ActualHeight - u.H * k) / 2; Color c = Ui.Accent; var wide = new Pen(Ui.B(60, c.R, c.G, c.B), 9) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; var line = new Pen(Ui.B(255, c.R, c.G, c.B), 3) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            foreach (RECT s in SetPlace.Seams(At)) { var a = new Point(ox + (s.L - u.L) * k, oy + (s.T - u.T) * k); var b = new Point(ox + (s.R - u.L) * k, oy + (s.B - u.T) * k); if (s.L == s.R) { a.Y += 5; b.Y -= 5; if (b.Y < a.Y) b.Y = a.Y; } else { a.X += 5; b.X -= 5; if (b.X < a.X) b.X = a.X; } d.DrawLine(wide, a, b); d.DrawLine(line, a, b); }
        }
        public void Mark(int n) { sel = n; for (int i = 0; i < plates.Count; i++) plates[i].BorderBrush = i == n && plates.Count > 1 ? (Brush)SetPaint.Accent : Ui.Line; }
        double K(Size s) { return Math.Max(0.0001, Math.Min(s.Width / Math.Max(1, u.W), s.Height / Math.Max(1, u.H))); }
        Rect Cell(int i, Size s) { double k = K(s), ox = (s.Width - u.W * k) / 2, oy = (s.Height - u.H * k) / 2; RECT r = At[i]; return new Rect(ox + (r.L - u.L) * k + 3, oy + (r.T - u.T) * k + 3, Math.Max(20, r.W * k - 6), Math.Max(20, r.H * k - 6)); }
        protected override Size MeasureOverride(Size a) { var s = new Size(double.IsInfinity(a.Width) ? 600 : a.Width, double.IsInfinity(a.Height) ? 200 : a.Height); for (int i = 0; i < plates.Count; i++) plates[i].Measure(Cell(i, s).Size); seam.Measure(s); return s; }
        protected override Size ArrangeOverride(Size s) { for (int i = 0; i < plates.Count; i++) plates[i].Arrange(Cell(i, s)); seam.Arrange(new Rect(s)); seam.InvalidateVisual(); return s; }
    }

    class SetDisk : Border
    {
        class Fill : FrameworkElement { public double Part; public bool Low; protected override void OnRender(DrawingContext d) { d.DrawRoundedRectangle(SetPaint.Well, null, new Rect(0, 0, ActualWidth, 6), 3, 3); d.DrawRoundedRectangle(Low ? SetPaint.Danger : SetPaint.Accent, null, new Rect(0, 0, Math.Max(6, ActualWidth * Part), 6), 3, 3); } }
        static string Gb(long b) { double g = b / 1073741824.0; return g >= 1024 ? (g / 1024).ToString("0.0", CultureInfo.InvariantCulture) + " TB" : Math.Round(g) + " GB"; }
        public SetDisk(SetDrive d)
        {
            double part = d.Total > 0 ? 1 - (double)d.Free / d.Total : 0; var head = new DockPanel { Margin = new Thickness(0, 0, 0, 8) }; var free = Ui.T(Gb(d.Free) + " free of " + Gb(d.Total), 12, Ui.Dim, false); DockPanel.SetDock(free, Edge.Right); head.Children.Add(free); head.Children.Add(Ui.T((d.Label == "" ? "Drive" : d.Label) + " (" + d.Letter + ")", 13, null, false));
            Padding = new Thickness(16, 12, 16, 15); Child = Ui.Col(head, new Fill { Part = Ui.Clamp(part, 0, 1), Low = part > 0.92, Height = 6 });
        }
    }
}

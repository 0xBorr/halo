using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Halo
{
    public class MenuEntry
    {
        public string Icon, Text, Hint; public ImageSource Pic; public Action Go; public bool Off, Danger, Checked, Line; public List<MenuEntry> Sub;   // Line = separator, Sub = submenu
        public MenuEntry() { } public MenuEntry(string icon, string text, string hint, Action go) { Icon = icon; Text = text; Hint = hint; Go = go; }
        public static MenuEntry Rule { get { return new MenuEntry { Line = true }; } }
        internal bool Live { get { return !Line && !Off; } }
    }

    // One list of rows: the menu itself or a submenu. The window gets its full size once, while it is hidden; after that only its contents move.
    // It never takes the focus, so the window it was opened from stays active and open.
    class MenuPane : GlassWindow
    {
        public const double RowH = 30, RuleH = 9, Pad = 5;
        static readonly Typeface face = new Typeface(Ui.Font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), glyphs = new Typeface(Ui.Icons, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        static readonly Brush red = Ui.B(255, 255, 142, 134), off = Ui.B(82, 255, 255, 255), offRed = Ui.B(96, 255, 142, 134), soft = Ui.B(215, 255, 255, 255), hint = Ui.B(128, 255, 255, 255), rule = Ui.B(34, 255, 255, 255), hot = Ui.B(34, 255, 255, 255), hotRed = Ui.B(46, 255, 104, 96); static Brush solid { get { return Ui.B(208, 22, 24, 31); } } static Brush more { get { return Ui.B(255, 30, 32, 40); } }
        static readonly Brush mark = Mark(), edge = Edge();
        static Brush Mark() { var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) }; g.GradientStops.Add(new GradientStop(Color.FromRgb(255, 255, 255), 0)); g.GradientStops.Add(new GradientStop(Color.FromRgb(168, 196, 255), 0.45)); g.GradientStops.Add(new GradientStop(Color.FromRgb(255, 178, 140), 1)); g.Freeze(); return g; }
        static Brush Edge() { var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) }; g.GradientStops.Add(new GradientStop(Color.FromArgb(82, 255, 255, 255), 0)); g.GradientStops.Add(new GradientStop(Color.FromArgb(44, 255, 255, 255), 0.4)); g.GradientStops.Add(new GradientStop(Color.FromArgb(36, 255, 255, 255), 1)); g.Freeze(); return g; }

        static FormattedText Txt(string s, Typeface f, double size, Brush b, double max)
        {
            var t = new FormattedText(s, System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, f, size, b, null, TextFormattingMode.Display, 1);
            t.MaxLineCount = 1; t.Trimming = TextTrimming.CharacterEllipsis; if (max > 0) t.MaxTextWidth = max; return t;
        }
        // A row is one drawing, not a tree of controls: cheap to make and perfectly aligned.
        class Row : FrameworkElement
        {
            public readonly MenuEntry E; readonly bool icons; public readonly TranslateTransform Move = new TranslateTransform();
            public Row(MenuEntry e, bool iconColumn, double w) { E = e; icons = iconColumn; Width = w; Height = e.Line ? RuleH : RowH; RenderTransform = Move; IsHitTestVisible = false; }
            static void Glyph(DrawingContext d, string s, double size, Brush b, double cx) { var t = Txt(s, glyphs, size, b, 0); d.DrawText(t, new Point(Math.Round(cx - t.Width / 2), Math.Round((RowH - t.Height) / 2))); }
            protected override void OnRender(DrawingContext d)
            {
                if (E.Line) { d.DrawRectangle(rule, null, new Rect(9, 4, Width - 18, 1)); return; }
                Brush b = E.Off ? (E.Danger ? offRed : off) : E.Danger ? red : Ui.White, ib = E.Off || E.Danger ? b : soft; bool icon = !string.IsNullOrEmpty(E.Icon);
                if (E.Pic != null) { if (E.Off) d.PushOpacity(0.4); d.DrawImage(E.Pic, new Rect(11, (RowH - 16) / 2, 16, 16)); if (E.Off) d.Pop(); } else if (icon) Glyph(d, E.Icon, 14, ib, 19); else if (E.Checked) Glyph(d, "\uE73E", 12, b, 19);
                double x = icons ? 38 : 13, right = Width - 13;
                if (E.Sub != null) { Glyph(d, "\uE76C", 9, E.Off ? off : hint, Width - 14); right = Width - 27; }
                else if (icon && E.Checked) { Glyph(d, "\uE73E", 12, b, Width - 17); right = Width - 31; }
                if (!string.IsNullOrEmpty(E.Hint)) { var h = Txt(E.Hint, face, 11.5, E.Off ? off : hint, 170); right -= Math.Ceiling(h.Width); d.DrawText(h, new Point(right, Math.Round((RowH - h.Height) / 2))); right -= 16; }
                var t = Txt(E.Text ?? "", face, 13, b, Math.Max(20, right - x)); d.DrawText(t, new Point(x, Math.Round((RowH - t.Height) / 2) - 1));
            }
        }
        class Glow : FrameworkElement   // the highlight that glides from row to row
        {
            public bool Danger; public readonly TranslateTransform Move = new TranslateTransform(); public Glow(double w) { Width = w; Height = RowH; RenderTransform = Move; IsHitTestVisible = false; Opacity = 0; }
            protected override void OnRender(DrawingContext d) { d.DrawRoundedRectangle(Danger ? hotRed : hot, null, new Rect(0, 1, Width, RowH - 2), 6, 6); d.DrawRoundedRectangle(Danger ? red : mark, null, new Rect(1, 9, 2.5, RowH - 18), 1.25, 1.25); }
        }

        public int Level, SubRow = -1, Sel = -1; public List<MenuEntry> Items; public RECT At; public bool Busy; public int PxW, PxH;   // PxW/H = size in real pixels
        readonly Grid root = new Grid { Background = Ui.Clear, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top }; readonly Border tint = new Border { Background = App.Preview ? solid : null, CornerRadius = new CornerRadius(8) };
        readonly Canvas list = new Canvas(); readonly Grid frame = new Grid { ClipToBounds = true }; readonly TranslateTransform scroll = new TranslateTransform(), side = new TranslateTransform(); readonly Border above, below;
        readonly List<Row> rows = new List<Row>(); readonly List<double> tops = new List<double>(); Glow glow; double full, view; int turn; readonly DispatcherTimer end; Action done;

        public MenuPane() : base(new Mon { Scale = 1 })
        {
            Shade = 0xCC1C1614; list.RenderTransform = scroll; frame.RenderTransform = side; frame.Children.Add(list); above = Arrow("\uE70E", VerticalAlignment.Top, new CornerRadius(7, 7, 0, 0)); below = Arrow("\uE70D", VerticalAlignment.Bottom, new CornerRadius(0, 0, 7, 7));
            root.Children.Add(tint); root.Children.Add(frame); root.Children.Add(above); root.Children.Add(below); root.Children.Add(new Border { BorderBrush = edge, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), IsHitTestVisible = false }); Content = root;
            end = new DispatcherTimer(DispatcherPriority.Normal); end.Tick += delegate { Gone(); };
        }
        static Border Arrow(string g, VerticalAlignment v, CornerRadius r) { return new Border { Child = Ui.I(g, 9), Height = 20, Background = more, CornerRadius = r, VerticalAlignment = v, IsHitTestVisible = false, Visibility = Visibility.Collapsed }; }
        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e); HwndSource.FromHwnd(H).AddHook(delegate(IntPtr w, int m, IntPtr wp, IntPtr lp, ref bool d)
            {
                if (m == 0x21) { d = true; return new IntPtr(3); }                                                     // clicked: do not become the active window
                if (m == 0x7E && Busy) Dispatcher.BeginInvoke(new Action(HaloMenu.Close)); return IntPtr.Zero;         // the screens changed
            });
        }
        public override void Keep() { }

        // Fills the pane and works out its size. maxH = the most it may take, in units.
        public void Load(List<MenuEntry> items, Mon m, double maxH)
        {
            M = m; Items = items; Sel = SubRow = -1; list.Children.Clear(); rows.Clear(); tops.Clear(); double text = 0, tail = 0; bool icons = items.Any(e => !e.Line && (!string.IsNullOrEmpty(e.Icon) || e.Pic != null || e.Checked));
            foreach (MenuEntry e in items)
            {
                if (e.Line) continue; double t = e.Sub != null ? 14 : !string.IsNullOrEmpty(e.Icon) && e.Checked ? 18 : 0; if (!string.IsNullOrEmpty(e.Hint)) t += Txt(e.Hint, face, 11.5, hint, 170).Width + 28;
                text = Math.Max(text, Txt(e.Text ?? "", face, 13, Ui.White, 0).Width); tail = Math.Max(tail, t);
            }
            double w = Math.Ceiling(Ui.Clamp((icons ? 38 : 13) + text + 2 + tail + 14, 168, 350)); glow = new Glow(w); Canvas.SetLeft(glow, Pad); list.Children.Add(glow); double y = Pad;
            foreach (MenuEntry e in items) { var r = new Row(e, icons, w); Canvas.SetLeft(r, Pad); Canvas.SetTop(r, y); list.Children.Add(r); rows.Add(r); tops.Add(y); y += r.Height; }
            full = y + Pad; view = Math.Min(full, Math.Floor(maxH)); root.Width = w + Pad * 2; root.Height = view; PxW = Px(root.Width); PxH = Px(view); scroll.Y = 0; Arrows();
        }

        // ---- where things are
        public int RowAt(POINT p)
        {
            if (!At.Has(p.X, p.Y)) return -1; double y = (p.Y - At.T) / M.Scale - scroll.Y; for (int i = 0; i < rows.Count; i++) if (y >= tops[i] && y < tops[i] + rows[i].Height) return i; return -1;
        }
        public int RowTop(int i) { return At.T + Px(tops[i] + scroll.Y); }
        void Arrows() { above.Visibility = scroll.Y < -0.5 ? Visibility.Visible : Visibility.Collapsed; below.Visibility = full + scroll.Y > view + 0.5 ? Visibility.Visible : Visibility.Collapsed; }
        public void Scroll(double by) { if (full <= view) return; scroll.Y = Math.Round(Ui.Clamp(scroll.Y + by, view - full, 0)); Arrows(); }

        public void Select(int i)
        {
            if (i >= 0 && !rows[i].E.Live) i = -1; if (i == Sel) return; int old = Sel; Sel = i; bool still = Config.Now.AnimationMs == 0 || App.Preview;
            if (i < 0) { if (still) glow.Opacity = 0; else glow.BeginAnimation(OpacityProperty, Ui.Ease(0, 140)); return; }
            if (glow.Danger != rows[i].E.Danger) { glow.Danger = !glow.Danger; glow.InvalidateVisual(); }
            if (full > view) { double t = tops[i] + scroll.Y; if (t < 22) Scroll(22 - t); else if (t + RowH > view - 22) Scroll(view - 22 - t - RowH); }
            if (still) { glow.Move.Y = tops[i]; glow.Opacity = 1; return; }
            if (old < 0 && glow.Opacity < 0.15) { glow.Move.BeginAnimation(TranslateTransform.YProperty, null); glow.Move.Y = tops[i]; } else glow.Move.BeginAnimation(TranslateTransform.YProperty, Ui.Ease(tops[i], 150));
            glow.BeginAnimation(OpacityProperty, Ui.Ease(1, 90));
        }
        public int Next(int from, int dir) { for (int n = 0, i = from; n < rows.Count; n++) { i = (i + dir + rows.Count) % rows.Count; if (rows[i].E.Live) return i; } return -1; }
        public int Letter(char c) { for (int n = 1; n <= rows.Count; n++) { int i = (Math.Max(-1, Sel) + n) % rows.Count; string t = rows[i].E.Text; if (rows[i].E.Live && !string.IsNullOrEmpty(t) && char.ToUpperInvariant(t[0]) == c) return i; } return -1; }

        // ---- showing and leaving
        public void Open(RECT r, int dx, int dy)   // dx, dy: the side it comes from
        {
            At = r; Busy = true; done = null; end.Stop(); IsHitTestVisible = true; Alpha = 0; bool still = Config.Now.AnimationMs == 0;
            if (!still)
            {
                side.BeginAnimation(TranslateTransform.XProperty, Ui.Spring(dx, 0, 0, 240)); int n = 0;
                for (int k = 0; k < rows.Count; k++) { Row e = rows[dy > 0 ? rows.Count - 1 - k : k]; double far = dy * (0.6 + 0.35 * Math.Min(8, n++)); e.Move.BeginAnimation(TranslateTransform.YProperty, Ui.Spring(far, 0, 0, 280)); }
            }
            new WindowInteropHelper(this).EnsureHandle(); Put(r); if (Visibility != Visibility.Visible) Show(); if (!N.Rect(H).Same(r)) Put(r);   // a screen with another scale can make Windows resize it
            int mine = ++turn, frames = 0; EventHandler drawn = null; drawn = delegate { if (mine != turn) { CompositionTarget.Rendering -= drawn; return; } if (++frames < 2) return; CompositionTarget.Rendering -= drawn; Fade(0.4, 1, 60, null); }; CompositionTarget.Rendering += drawn;   // appear only when the new rows have been drawn
        }
        void Put(RECT r) { N.SetWindowPos(H, new IntPtr(-1), r.L, r.T, r.W, r.H, N.NOACTIVATE); }
        // Fades out, hides the window, then calls back. chosen = the row that was picked; it goes last.
        public void Retire(int ms, int chosen, Action after)
        {
            turn++; done = after; IsHitTestVisible = false; if (Config.Now.AnimationMs == 0 || H == IntPtr.Zero) { Vanish(); return; }
            if (chosen >= 0) for (int i = 0; i < rows.Count; i++) if (i != chosen) rows[i].BeginAnimation(OpacityProperty, Ui.Ease(0, ms * 6 / 10));
            Fade(Alpha / 255.0, 0, ms, null); end.Interval = TimeSpan.FromMilliseconds(ms + 12); end.Start();
        }
        // Out of sight at once. The window itself is hidden a moment later, when it has drawn itself empty: it is also fully transparent from here on.
        public void Vanish()
        {
            if (!Busy) return; turn++; Fade(0, 0, 0, null); if (H != IntPtr.Zero) N.SetWindowPos(H, IntPtr.Zero, -20000, -20000, 0, 0, N.NOSIZE | N.NOACTIVATE | N.NOZORDER);
            Action a = done; done = null; end.Stop(); end.Interval = TimeSpan.FromMilliseconds(50); end.Start(); if (a != null) a();
        }
        void Gone()
        {
            end.Stop(); turn++; Fade(0, 0, 0, null); Visibility = Visibility.Hidden; list.Children.Clear(); rows.Clear(); Items = null; Busy = false; Action a = done; done = null; if (a != null) a();
        }
        public void Prepare() { new WindowInteropHelper(this).EnsureHandle(); Alpha = 0; Busy = true; N.SetWindowPos(H, IntPtr.Zero, -20000, -20000, 220, 300, N.NOACTIVATE | N.NOZORDER); Show(); end.Interval = TimeSpan.FromMilliseconds(80); end.Start(); }

        internal FrameworkElement Take() { Content = null; return root; }   // previews

        // ---- mouse
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); HaloMenu.Moved(this); }
        protected override void OnMouseLeave(MouseEventArgs e) { base.OnMouseLeave(e); HaloMenu.Left(this); }
        protected override void OnMouseDown(MouseButtonEventArgs e) { base.OnMouseDown(e); HaloMenu.Down(this, e.ChangedButton); }
        protected override void OnMouseUp(MouseButtonEventArgs e) { base.OnMouseUp(e); HaloMenu.Up(this, e.ChangedButton); }
    }

    public static class HaloMenu
    {
        const int Edge = 6, Lap = 3;
        static readonly List<MenuPane> pool = new List<MenuPane>(), stack = new List<MenuPane>(); static bool open, armed; static int session; static Mon mon; static POINT last, trail; static Action pending; static DispatcherTimer hover, poll; static uint seenInput;
        public static bool IsOpen { get { return open; } }
        internal static double FirstFrame, Built;   // milliseconds from the call to the window being placed and to the first frame

        // ---- opening
        public static void Show(int x, int y, List<MenuEntry> items)   // screen pixels; opens at the pointer and stays on that monitor
        {
            Dispatcher d = Application.Current == null ? null : Application.Current.Dispatcher; if (d == null) return; if (!d.CheckAccess()) { d.BeginInvoke(new Action(delegate { Show(x, y, items); })); return; }
            if (App.Leaving) return;
            try
            {
                List<MenuEntry> l = Clean(items); if (open) Shut(null, -1, 60); Flush(); if (l.Count == 0) return;
                if (App.Preview) { MenuPreview.Scene("menu", new RECT(0, 0, 1920, 1080), x, y, l); return; }
                mon = Find(x, y); Start(mon.Full, x, y, l); session++; open = true; armed = false; N.GetCursorPos(out last); trail = last; MenuEars.Start(session); Zones();
                if (poll == null) { poll = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(300) }; poll.Tick += delegate { Check(); }; } seenInput = 0; poll.Start();
            }
            catch (Exception e) { Log.Write("menu: " + e); Panic(); }
        }
        internal static void Start(RECT area, int x, int y, List<MenuEntry> l)
        {
            var sw = Stopwatch.StartNew(); MenuPane p = Free(); p.Level = 0; p.Load(l, mon, (area.H - Edge * 2) / mon.Scale); bool left, up; RECT r = Fit(area, x, y, p.PxW, p.PxH, out left, out up);
            EventHandler first = null; first = delegate { CompositionTarget.Rendering -= first; FirstFrame = sw.Elapsed.TotalMilliseconds; }; CompositionTarget.Rendering += first;
            stack.Add(p); p.Open(r, left ? 5 : -5, up ? 9 : -9); Built = sw.Elapsed.TotalMilliseconds;
        }
        public static void Close() { Shut(null, -1, 90); }
        // Called once, a few seconds after the start: makes the two windows, so that the first menu is as quick as the rest.
        public static void Warm()
        {
            try { while (pool.Count < 2) { var p = new MenuPane(); pool.Add(p); p.Load(new List<MenuEntry> { new MenuEntry("\uE8B7", "Halo", "Halo", null) { Checked = true } }, N.Monitors()[0], 400); p.Prepare(); } MenuEars.Ready(); Beginnings.Go(); } catch (Exception e) { Log.Write("menu: " + e.Message); }
        }
        internal static List<MenuEntry> Clean(List<MenuEntry> l)   // no separators at the ends or in pairs
        {
            var o = new List<MenuEntry>(); if (l != null) foreach (MenuEntry e in l) if (e != null && !(e.Line && (o.Count == 0 || o[o.Count - 1].Line))) o.Add(e); while (o.Count > 0 && o[o.Count - 1].Line) o.RemoveAt(o.Count - 1); return o;
        }
        static Mon Find(int x, int y) { IntPtr h = N.MonitorFromPoint(new POINT { X = x, Y = y }, 2); Mon m = App.Tiler == null ? null : App.Tiler.Mons.Find(o => o.Handle == h); if (m == null) { var l = N.Monitors(); m = l.Find(o => o.Handle == h) ?? l[0]; } return m; }
        static MenuPane Free() { MenuPane p = pool.Find(o => !o.Busy); if (p == null) pool.Add(p = new MenuPane()); return p; }

        // Pure placement, so it can be tested. Down and to the right of the pointer; the other way when there is no room; always completely on the screen.
        internal static RECT Fit(RECT s, int x, int y, int w, int h, out bool left, out bool up)
        {
            left = x + w > s.R - Edge && x - s.L > s.R - x; up = y + h > s.B - Edge && y - s.T > s.B - y;
            int l = Clip(left ? x - w : x, s.L + Edge, s.R - Edge - w), t = Clip(up ? y - h : y, s.T + Edge, s.B - Edge - h); return new RECT(l, t, l + w, t + h);
        }
        internal static RECT FitSub(RECT s, RECT parent, int rowTop, int w, int h, int pad, bool wasLeft, out bool left)
        {
            bool canRight = parent.R - Lap + w <= s.R - Edge, canLeft = parent.L + Lap - w >= s.L + Edge; left = canLeft && (wasLeft || !canRight); if (!canLeft && !canRight) left = parent.L - s.L > s.R - parent.R;
            int l = Clip(left ? parent.L + Lap - w : parent.R - Lap, s.L + Edge, s.R - Edge - w), t = Clip(rowTop - pad, s.T + Edge, s.B - Edge - h); return new RECT(l, t, l + w, t + h);
        }
        static int Clip(int v, int a, int b) { return v > b ? Math.Max(a, b) : v < a ? a : v; }

        static void OpenSub(MenuPane p, int i, bool enter)
        {
            MenuEntry e = p.Items[i]; if (!e.Live || e.Sub == null) return; hover_Stop();
            if (stack.Count > p.Level + 1 && p.SubRow == i) { if (enter) { MenuPane o = stack[p.Level + 1]; if (o.Sel < 0) o.Select(o.Next(-1, 1)); } return; }
            CloseFrom(p.Level + 1); List<MenuEntry> l = Clean(e.Sub); if (l.Count == 0) return; MenuPane s = Free(); s.Level = p.Level + 1; s.Load(l, mon, (mon.Full.H - Edge * 2) / mon.Scale);
            bool left; RECT r = FitSub(mon.Full, p.At, p.RowTop(i), s.PxW, s.PxH, p.Px(MenuPane.Pad), p.Level > 0 && p.At.L < stack[p.Level - 1].At.L, out left); p.Select(i); p.SubRow = i; stack.Add(s); s.Open(r, left ? 8 : -8, -3); if (enter) s.Select(s.Next(-1, 1)); Zones();
        }
        static void CloseFrom(int level) { if (stack.Count <= level) return; while (stack.Count > level) { MenuPane p = stack[stack.Count - 1]; stack.RemoveAt(stack.Count - 1); p.Retire(60, -1, null); } if (level > 0) stack[level - 1].SubRow = -1; Zones(); }
        static void Zones() { MenuEars.Zones = stack.Select(p => p.At).ToArray(); }

        // ---- closing. The action runs when the window is gone.
        static void Shut(Action go, int chosen, int ms)
        {
            if (!open) return; open = false; session++; MenuEars.Stop(); hover_Stop(); if (poll != null) poll.Stop(); var l = stack.ToList(); stack.Clear(); pending = go;
            for (int i = l.Count - 1; i >= 0; i--) l[i].Retire(ms, i == l.Count - 1 ? chosen : -1, i == 0 ? new Action(Flush) : null);
        }
        static void Flush() { Action a = pending; pending = null; if (a != null) try { a(); } catch (Exception e) { Log.Write("menu action: " + e); } }
        static void Panic() { open = false; session++; pending = null; stack.Clear(); MenuEars.Stop(); if (poll != null) poll.Stop(); foreach (MenuPane p in pool) try { p.Vanish(); } catch { } }
        static void Choose(MenuPane p, int i, bool key) { if (i < 0 || !p.Items[i].Live) return; MenuEntry e = p.Items[i]; if (e.Sub != null) { OpenSub(p, i, key); return; } p.Select(i); Shut(e.Go, i, 110); }

        // Input that the ears cannot hear: a click in a program that runs as administrator. The pointer stands still outside the menu, yet something was pressed.
        static void Check()
        {
            try
            {
                if (!open) { poll.Stop(); return; } POINT p; N.GetCursorPos(out p); var i = new MenuEars.INPUT { cb = 8 }; MenuEars.GetLastInputInfo(ref i); bool same = p.X == check.X && p.Y == check.Y; check = p;
                if (seenInput != 0 && i.time != seenInput && same && unchecked((int)(i.time - (uint)MenuEars.Heard)) > 50 && !stack.Exists(o => o.At.Has(p.X, p.Y))) { Close(); return; } seenInput = i.time;
                if (!N.IsWindowVisible(stack[0].H)) Close();
            }
            catch (Exception e) { Log.Write("menu: " + e.Message); Panic(); }
        }
        static POINT check;

        // ---- mouse
        static void hover_Stop() { if (hover != null) hover.Stop(); }
        static void Later(int ms) { if (hover == null) { hover = new DispatcherTimer(DispatcherPriority.Input); hover.Tick += delegate { hover.Stop(); Settle(); }; } hover.Stop(); hover.Interval = TimeSpan.FromMilliseconds(ms); hover.Start(); }
        internal static void Moved(MenuPane p)
        {
            try
            {
                if (!open || !stack.Contains(p)) return; POINT c; N.GetCursorPos(out c); if (c.X == last.X && c.Y == last.Y) return; last = c; int i = p.RowAt(c);   // no real movement: leave the choice of the keyboard alone
                POINT from = trail; if (Math.Abs(c.X - trail.X) + Math.Abs(c.Y - trail.Y) > 3) trail = c;
                for (int k = 0; k < p.Level; k++) stack[k].Select(stack[k].SubRow);
                bool sub = stack.Count > p.Level + 1; if (sub && i == p.SubRow) { hover_Stop(); p.Select(i); return; }
                if (sub && Toward(from, c, stack[p.Level + 1].At, p.Px(8))) { Later(260); return; }   // on its way to the submenu, across other rows: wait and see
                bool was = i == p.Sel; p.Select(i); if (!was || hover == null || !hover.IsEnabled) if (sub || i >= 0 && p.Items[i].Live && p.Items[i].Sub != null) Later(sub ? 160 : 120);
            }
            catch (Exception e) { Log.Write("menu: " + e.Message); Panic(); }
        }
        // Is c inside the triangle between where the pointer was and the near edge of the submenu?
        internal static bool Toward(POINT a, POINT c, RECT r, int slack)
        {
            bool right = r.L + r.R > 2 * a.X; double x = right ? r.L : r.R, d = x - a.X; if (c.X == a.X && c.Y == a.Y) return true; if (right ? c.X <= a.X || d <= 0 : c.X >= a.X || d >= 0) return false;
            double f = (c.X - a.X) / d, top = a.Y + (r.T - slack - a.Y) * f, bottom = a.Y + (r.B + slack - a.Y) * f; return f <= 1.01 && c.Y >= top - 1 && c.Y <= bottom + 1;
        }
        static void Settle()   // the pointer has rested: follow it
        {
            try
            {
                if (!open) return; POINT c; N.GetCursorPos(out c); MenuPane p = stack.LastOrDefault(o => o.At.Has(c.X, c.Y)); if (p == null) return; int i = p.RowAt(c); if (stack.Count > p.Level + 1 && i == p.SubRow) return;
                CloseFrom(p.Level + 1); p.Select(i); if (i >= 0 && p.Items[i].Live && p.Items[i].Sub != null) OpenSub(p, i, false);
            }
            catch (Exception e) { Log.Write("menu: " + e.Message); Panic(); }
        }
        internal static void Left(MenuPane p) { if (!open || !stack.Contains(p)) return; POINT c; N.GetCursorPos(out c); if (p.At.Has(c.X, c.Y)) return; if (p.Level == stack.Count - 1) { hover_Stop(); p.Select(-1); } else if (stack[p.Level + 1].At.Has(c.X, c.Y)) p.Select(p.SubRow); }
        internal static void Down(MenuPane p, MouseButton b) { if (!open || b != MouseButton.Left && b != MouseButton.Right || !stack.Contains(p)) return; armed = true; POINT c; N.GetCursorPos(out c); int i = p.RowAt(c); if (i >= 0 && p.Items[i].Live && p.Items[i].Sub != null) OpenSub(p, i, false); }
        internal static void Up(MenuPane p, MouseButton b)   // only after a press inside the menu: the release of the click that opened it does not count
        { if (!open || !armed || b != MouseButton.Left && b != MouseButton.Right || !stack.Contains(p)) return; armed = false; POINT c; N.GetCursorPos(out c); int i = p.RowAt(c); if (i >= 0 && p.Items[i].Sub == null) Choose(p, i, false); }

        // ---- from the ears, on the UI thread
        internal static void Heard(int id, int what, int n) { if (id != session || !open) return; try { if (what == 0) Close(); else if (what == 1) Key(n); else { POINT c; N.GetCursorPos(out c); MenuPane p = stack.LastOrDefault(o => o.At.Has(c.X, c.Y)); if (p != null) { CloseFrom(p.Level + 1); p.Scroll(n / 120.0 * 60); p.Select(p.RowAt(c)); } } } catch (Exception e) { Log.Write("menu: " + e.Message); Panic(); } }
        static void Key(int vk)
        {
            hover_Stop(); MenuPane p = stack[stack.Count - 1]; if (p.Sel < 0 && stack.Count > 1) p = stack[stack.Count - 2]; int to = -1;
            if (vk == 0x1B) { if (stack.Count > 1) { CloseFrom(stack.Count - 1); } else Close(); return; }
            if (vk == 0x25) { if (stack.Count > 1) CloseFrom(stack.Count - 1); return; }
            if (vk == 0x27) { if (p.Sel >= 0 && p.Items[p.Sel].Sub != null) OpenSub(p, p.Sel, true); return; }
            if (vk == 0x0D || vk == 0x20) { Choose(p, p.Sel, true); return; }
            if (vk == 0x28) to = p.Next(p.Sel, 1); else if (vk == 0x26) to = p.Next(p.Sel < 0 ? 0 : p.Sel, -1); else if (vk == 0x24 || vk == 0x21) to = p.Next(-1, 1); else if (vk == 0x23 || vk == 0x22) to = p.Next(0, -1); else if (vk >= 0x30 && vk <= 0x5A) to = p.Letter((char)vk);
            if (to >= 0 && to != p.Sel) { CloseFrom(p.Level + 1); p.Select(to); }
        }
        internal static void Drive(int vk) { Key(vk); }                                                              // tests
        internal static List<MenuPane> Stack { get { return stack; } } internal static void Stage(Mon m) { mon = m; open = true; }

        // ---- the desktop's own menu
        public static void Desktop(int x, int y) { if (Flyout.Open != null) Flyout.Open.Shut(); Show(x, y, DesktopItems(Find(x, y), x, y)); }
        internal static List<MenuEntry> DesktopItems(Mon m, int x, int y)
        {
            bool icons = DesktopClicks.IconsShown; Track song = Media.Now; string here = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            var l = new List<MenuEntry> {
                new MenuEntry("\uE710", "New", null, null) { Sub = new List<MenuEntry> { new MenuEntry("\uE8F4", "Folder", null, () => DeskWork.New(true)), new MenuEntry("\uE8A5", "Text document", null, () => DeskWork.New(false)) } },
                new MenuEntry("\uE77F", "Paste", null, DeskWork.Paste) { Off = !DeskWork.HasFiles },
                MenuEntry.Rule,
                new MenuEntry("\uE890", "View", null, null) { Sub = new List<MenuEntry> {
                    new MenuEntry(null, "Desktop icons", null, delegate { DesktopClicks.ToggleIcons(); DeskIcons.Stale(); }) { Checked = icons }, Shown("bar", "Top bar"), Shown("dock", "Dock"), MenuEntry.Rule,
                    new MenuEntry(null, "Large icons", null, () => DeskIcons.Size(96)) { Off = !icons }, new MenuEntry(null, "Medium icons", null, () => DeskIcons.Size(48)) { Off = !icons }, new MenuEntry(null, "Small icons", null, () => DeskIcons.Size(32)) { Off = !icons } } } };
            if (icons) { l.Add(new MenuEntry("\uE8CB", "Sort by", null, null) { Sub = new List<MenuEntry> { new MenuEntry(null, "Name", null, () => DeskIcons.Sort(10, false)), new MenuEntry(null, "Date modified", null, () => DeskIcons.Sort(14, true)), new MenuEntry(null, "Type", null, () => DeskIcons.Sort(4, false)), new MenuEntry(null, "Size", null, () => DeskIcons.Sort(12, true)) } }); l.Add(new MenuEntry("\uE72C", "Refresh", null, DeskIcons.Refresh)); }
            l.Add(MenuEntry.Rule);
            if (song != null) { l.Add(new MenuEntry(song.Playing ? "\uE769" : "\uE768", song.Playing ? "Pause" : "Play", Brief(song.Title), () => Media.Do("play"))); l.Add(new MenuEntry("\uE893", "Next song", null, () => Media.Do("next"))); l.Add(MenuEntry.Rule); }
            l.Add(new MenuEntry("\uE8B7", "Files", "Win+E", () => Files.Open(null))); l.Add(new MenuEntry("\uE756", "Terminal here", null, () => FileRun.Terminal(here, s => Log.Write("terminal: " + s)))); l.Add(MenuEntry.Rule);
            l.Add(new MenuEntry("\uE7F4", "Display settings", null, () => SettingsHub.Open("display"))); l.Add(new MenuEntry("\uE771", "Personalise", null, () => SettingsHub.Open("personal"))); l.Add(new MenuEntry("\uE713", "Settings", null, () => SettingsHub.Open("")));
            return l;
        }
        static MenuEntry Shown(string part, string name) { bool on = Parts.On(part); return new MenuEntry(null, name, null, () => Parts.Set(part, !on)) { Checked = on, Off = on && !Parts.May(part) }; }   // also the way back when the bar is hidden
        static string Brief(string s) { s = s ?? ""; return s.Length > 20 ? s.Substring(0, 19).TrimEnd() + "\u2026" : s; }
    }

    // Listens to the mouse and keyboard, only while a menu is open: the menu does not have the focus and must still know about a click elsewhere, Escape and the arrows.
    // This has a thread of its own so that a busy Halo never delays the mouse. Clicks outside always pass through; keys meant for the menu do not reach the program behind it.
    static class MenuEars
    {
        [StructLayout(LayoutKind.Sequential)] public struct INPUT { public int cb; public uint time; }
        [DllImport("user32.dll")] public static extern bool GetLastInputInfo(ref INPUT i);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr h);
        static readonly N.HookProc kp = Key, mp = Mouse; static readonly N.WinEventProc ep = Event; static Dispatcher own, ui; static IntPtr kh, mh, fh, dh, front; static volatile bool on; static volatile int id; static readonly bool[] eaten = new bool[256]; static int held; static DispatcherTimer linger;
        public static volatile RECT[] Zones = new RECT[0]; public static volatile int Heard;

        public static void Ready()
        {
            if (own != null) return; ui = Dispatcher.CurrentDispatcher; var ready = new ManualResetEvent(false);
            var th = new Thread(delegate() { own = Dispatcher.CurrentDispatcher; linger = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) }; linger.Tick += delegate { linger.Stop(); if (!on) FreeKeys(); }; ready.Set(); Dispatcher.Run(); }) { IsBackground = true, Name = "menu", Priority = ThreadPriority.Highest };
            th.SetApartmentState(ApartmentState.STA); th.Start(); ready.WaitOne();
        }
        public static void Start(int session) { Ready(); id = session; Heard = Environment.TickCount; front = N.GetForegroundWindow(); on = true; own.BeginInvoke(DispatcherPriority.Send, new Action(Hook)); }
        public static void Stop() { if (own == null || !on) return; on = false; own.BeginInvoke(DispatcherPriority.Send, new Action(Unhook)); }
        static void Hook()
        {
            try
            {
                if (!on) return; linger.Stop(); if (kh == IntPtr.Zero) kh = N.SetWindowsHookEx(13, kp, IntPtr.Zero, 0); if (mh == IntPtr.Zero) mh = N.SetWindowsHookEx(14, mp, IntPtr.Zero, 0);
                if (fh == IntPtr.Zero) fh = N.SetWinEventHook(3, 3, IntPtr.Zero, ep, 0, 0, 0); if (dh == IntPtr.Zero) dh = N.SetWinEventHook(0x20, 0x20, IntPtr.Zero, ep, 0, 0, 0);   // another window became active; the PC was locked
                if (kh == IntPtr.Zero || mh == IntPtr.Zero) Log.Write("menu: Windows refused to pass on the keyboard or mouse");
            }
            catch (Exception e) { Log.Write("menu: " + e.Message); }
        }
        static void Unhook()
        {
            if (on) return; if (mh != IntPtr.Zero) N.UnhookWindowsHookEx(mh); if (fh != IntPtr.Zero) UnhookWinEvent(fh); if (dh != IntPtr.Zero) UnhookWinEvent(dh); mh = fh = dh = IntPtr.Zero;
            if (held <= 0) FreeKeys(); else linger.Start();   // Enter is still down: wait for its release, or it would repeat in the program behind the menu
        }
        static void FreeKeys() { if (kh != IntPtr.Zero) N.UnhookWindowsHookEx(kh); kh = IntPtr.Zero; Array.Clear(eaten, 0, 256); held = 0; }
        static void Tell(int what, int n) { int s = id; ui.BeginInvoke(DispatcherPriority.Send, new Action(delegate { HaloMenu.Heard(s, what, n); })); }
        static bool Down(int k) { return (N.GetAsyncKeyState(k) & 0x8000) != 0; }

        // What to do with a key press: 0 = leave it alone, 1 = leave it alone and close, 2 = it is for the menu.
        internal static int Judge(int vk, bool combo)
        {
            if (vk == 0x10 || vk == 0xA0 || vk == 0xA1 || vk == 0x11 || vk == 0xA2 || vk == 0xA3) return 0; if (vk == 0x12 || vk == 0xA4 || vk == 0xA5 || vk == 0x5B || vk == 0x5C) return 1;
            if (vk == 0x2C || vk == 0x14 || vk == 0x90 || vk == 0x91 || vk >= 0xA6 && vk <= 0xB7 || vk >= 0xE5) return 0;   // print screen, the lock keys, volume and media keys
            return combo ? 1 : 2;
        }
        static IntPtr Key(int code, IntPtr w, IntPtr l)
        {
            try
            {
                if (code == 0 && Marshal.ReadIntPtr(l, 16) != unchecked((IntPtr)(long)N.Mine.ToUInt64()))
                {
                    int vk = Marshal.ReadInt32(l) & 0xFF, msg = w.ToInt32(); Heard = Marshal.ReadInt32(l, 12);
                    if (msg == 0x100 || msg == 0x104)
                    {
                        if (eaten[vk]) { if (on && vk != 0x0D && vk != 0x20 && vk != 0x1B) Tell(1, vk); return new IntPtr(1); }
                        if (on) { int j = Judge(vk, Down(0x11) || Down(0x12) || Down(0x5B) || Down(0x5C)); if (j == 1) Tell(0, 0); else if (j == 2 && !Down(vk)) { eaten[vk] = true; held++; Tell(1, vk); return new IntPtr(1); } }   // a key that was down before the menu came belongs to the program
                    }
                    else if (eaten[vk]) { eaten[vk] = false; held--; if (!on && held <= 0) own.BeginInvoke(new Action(delegate { if (!on) { linger.Stop(); FreeKeys(); } })); return new IntPtr(1); }
                }
            }
            catch { }
            return N.CallNextHookEx(IntPtr.Zero, code, w, l);
        }
        static IntPtr Mouse(int code, IntPtr w, IntPtr l)
        {
            if (code == 0) try
                {
                    int m = w.ToInt32(); Heard = Marshal.ReadInt32(l, 16);
                    if (m != 0x200 && on && (m == 0x201 || m == 0x204 || m == 0x207 || m == 0x20B || m == 0x20A || m == 0x20E))
                    {
                        int x = Marshal.ReadInt32(l), y = Marshal.ReadInt32(l, 4); bool inside = false; RECT[] z = Zones; for (int i = 0; i < z.Length; i++) if (z[i].Has(x, y)) inside = true;
                        if (!inside) Tell(0, 0); else if (m == 0x20A) { Tell(2, Marshal.ReadInt32(l, 8) >> 16); return new IntPtr(1); } else if (m == 0x20E) return new IntPtr(1);
                    }
                }
                catch { }
            return N.CallNextHookEx(IntPtr.Zero, code, w, l);
        }
        static void Event(IntPtr k, uint ev, IntPtr h, int obj, int child, uint thread, uint time)
        {
            try
            {
                if (!on) return; if (ev == 3) { if (h == front) return; bool gone = !N.IsWindow(front) || !N.IsWindowVisible(front); if (gone) { front = h; return; } }   // the panel that the menu came from folded away: not the user's doing
                Tell(0, 0);
            }
            catch { }
        }
    }

    // Decides whether a right-click belongs to the bare desktop. Take is called from Halo's mouse hook, so it only looks at a few window handles; the menu itself is opened later by the UI thread.
    // Rule: Halo's menu appears on the desktop, between the icons and on files and folders. Only for special icons (This PC, Network) the click is given back to Windows. With Shift held: always Windows.
    public static class DesktopClicks
    {
        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr h);
        internal class World { public Func<POINT, IntPtr> At; public Func<IntPtr, string> Class; public Func<IntPtr, IntPtr> Root, Parent, List; public Func<IntPtr, bool> Visible, Shell; public Func<IntPtr> View; public Func<bool> Shift, Fullscreen; public Action<POINT> Go; }
        static readonly World real = new World
        {
            At = p => N.WindowFromPoint(p), Class = h => N.Class(h), Root = h => N.GetAncestor(h, 2), Parent = h => GetParent(h), List = v => N.FindWindowEx(v, IntPtr.Zero, "SysListView32", null), Visible = h => N.IsWindowVisible(h),
            Shell = r => { IntPtr s = GetShellWindow(); return s != IntPtr.Zero && (r == s || N.Pid(r) == N.Pid(s)); }, View = FindView, Shift = () => (N.GetAsyncKeyState(0x10) & 0x8000) != 0, Fullscreen = FullscreenApp,
            // Where the icons are is known beforehand (DeskIcons), so a click on the empty desktop never has to wait for Explorer.
            Go = p => { Application a = Application.Current; if (a == null) return; Action own = () => HaloMenu.Desktop(p.X, p.Y); if (!Icons(real, p) || DeskIcons.At(p) == false) a.Dispatcher.BeginInvoke(DispatcherPriority.Send, own); else DeskIcons.Menu(p, own, Again); }
        };
        static bool held; public static volatile bool On = true;   // On = false: always the Windows menu

        [DllImport("user32.dll")] static extern void mouse_event(uint f, int x, int y, uint d, IntPtr e);
        static int pass; static long until;
        static void Again() { pass = 2; until = Environment.TickCount + 700; mouse_event(0x18, 0, 0, 0, IntPtr.Zero); }   // the click Halo held back, once more for Windows
        public static IntPtr List { get { IntPtr v = FindView(); return v == IntPtr.Zero ? v : N.FindWindowEx(v, IntPtr.Zero, "SysListView32", null); } }
        internal static bool Icons(World w, POINT p) { IntPtr h = w.At(p); if (h == IntPtr.Zero || w.Class(h) != "SysListView32" || w.Class(w.Parent(h)) != "SHELLDLL_DefView") return false; IntPtr r = w.Root(h); return Back(w.Class(r)) && w.Shell(r); }
        public static bool Take(int msg, POINT p) { if (pass > 0 && (msg == 0x204 || msg == 0x205)) { pass--; if (Environment.TickCount < until) return false; pass = 0; } return Take(real, msg, p); }
        // What a press of the left button lands on: 1 the bare desktop, 2 the empty space between the icons, 3 not sure: the desktop has to be asked, 0 something else or an icon.
        public static bool OnIcons;   // the last press was on the desktop with its icons
        public static int Ground(POINT p) { try { OnIcons = false; if (Bare(real, p)) return real.Fullscreen() ? 0 : 1; OnIcons = Icons(real, p); return !OnIcons || real.Fullscreen() ? 0 : DeskIcons.Sort(p); } catch { return 0; } }
        public static void Reset() { held = false; }   // the hook was removed
        public static void Warm() { try { var p = new POINT { X = -30000, Y = -30000 }; Take(0x204, p); Take(0x205, p); IntPtr v = FindView(); if (v != IntPtr.Zero) { N.Class(v); real.Shell(real.Root(v)); real.Visible(real.List(v)); } real.Fullscreen(); real.Shift(); held = false; } catch { } }
        // Both the press and the release are swallowed, or neither.
        internal static bool Take(World w, int msg, POINT p)
        {
            if (msg == 0x204) { held = false; try { held = On && Parts.On("menu") && (Bare(w, p) || Icons(w, p)) && !w.Shift() && !w.Fullscreen(); } catch { } return held; }
            if (msg == 0x205) { if (!held) return false; held = false; try { if (Bare(w, p) || Icons(w, p)) w.Go(p); } catch { } return true; }   // released somewhere else: no menu, as in Windows
            return false;
        }
        internal static bool Bare(World w, POINT p)
        {
            IntPtr h = w.At(p); if (h == IntPtr.Zero) return false; string c = w.Class(h); bool view = c == "SHELLDLL_DefView", back = Back(c), wall = c.StartsWith("WPEDesktop", StringComparison.Ordinal) || c.StartsWith("WPEClone", StringComparison.Ordinal);
            if (!view && !back && !wall) return false;                                   // a program, a widget, or the list of icons
            IntPtr r = w.Root(h); if (r != h && !Back(w.Class(r)) || !w.Shell(r)) return false;   // the same view class is used inside File Explorer and in Open/Save windows
            if (wall && !Back(w.Class(w.Parent(h)))) return false;                       // Wallpaper Engine: only the wallpaper itself
            IntPtr v = view ? h : w.View(); if (v == IntPtr.Zero) return false; IntPtr l = w.List(v); return l != IntPtr.Zero && !w.Visible(l);
        }
        static bool Back(string c) { return c == "Progman" || c == "WorkerW"; }
        static bool FullscreenApp()
        {
            IntPtr f = N.GetForegroundWindow(); if (f == IntPtr.Zero) return false; if (Back(N.Class(f)) || (N.GetLong(f, -16).ToInt64() & 0x00C00000) == 0x00C00000) return false;
            var i = new N.MONITORINFOEX { cb = Marshal.SizeOf(typeof(N.MONITORINFOEX)) }; if (!N.GetMonitorInfo(N.MonitorFromWindow(f, 2), ref i)) return false; POINT q; N.GetCursorPos(out q); if (q.X < i.Mon.L || q.X >= i.Mon.R || q.Y < i.Mon.T || q.Y >= i.Mon.B) return false; RECT r = N.Rect(f); return r.L <= i.Mon.L && r.T <= i.Mon.T && r.R >= i.Mon.R && r.B >= i.Mon.B;
        }
        static IntPtr FindView()
        {
            IntPtr v = N.FindWindowEx(GetShellWindow(), IntPtr.Zero, "SHELLDLL_DefView", null); if (v != IntPtr.Zero) return v;
            for (IntPtr h = N.FindWindowEx(IntPtr.Zero, IntPtr.Zero, "WorkerW", null); h != IntPtr.Zero; h = N.FindWindowEx(IntPtr.Zero, h, "WorkerW", null)) if ((v = N.FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null)) != IntPtr.Zero) return v; return IntPtr.Zero;
        }
        public static bool IconsShown { get { IntPtr v = FindView(); return v != IntPtr.Zero && N.IsWindowVisible(N.FindWindowEx(v, IntPtr.Zero, "SysListView32", null)); } }
        public static void ToggleIcons() { IntPtr v = FindView(); if (v != IntPtr.Zero) N.PostMessage(v, 0x111, new IntPtr(0x7402), IntPtr.Zero); }   // what "Show desktop icons" itself sends; Explorer remembers it
    }

    // New and Paste on the desktop.
    static class DeskWork
    {
        [DllImport("user32.dll")] static extern bool IsClipboardFormatAvailable(uint f);
        [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CreateDirectory(string p, IntPtr sec);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)] static extern void SHCreateItemFromParsingName(string n, IntPtr bc, [MarshalAs(UnmanagedType.LPStruct)] Guid g, [MarshalAs(UnmanagedType.Interface)] out IItem o);
        [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IItem { }
        [ComImport, Guid("947aab5f-0a5c-4c13-b4d6-4bf7836fc9f8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFileOperation
        {
            uint Advise(IntPtr sink); void Unadvise(uint c); void SetOperationFlags(uint f); void SetProgressMessage([MarshalAs(UnmanagedType.LPWStr)] string s); void SetProgressDialog(IntPtr d); void SetProperties(IntPtr p); void SetOwnerWindow(IntPtr h); void ApplyPropertiesToItem(IItem i); void ApplyPropertiesToItems(IntPtr i);
            void RenameItem(IItem i, [MarshalAs(UnmanagedType.LPWStr)] string n, IntPtr s); void RenameItems(IntPtr i, [MarshalAs(UnmanagedType.LPWStr)] string n); void MoveItem(IItem i, IItem to, [MarshalAs(UnmanagedType.LPWStr)] string n, IntPtr s); void MoveItems(IntPtr i, IItem to);
            void CopyItem(IItem i, IItem to, [MarshalAs(UnmanagedType.LPWStr)] string n, IntPtr s); void CopyItems(IntPtr i, IItem to); void DeleteItem(IItem i, IntPtr s); void DeleteItems(IntPtr i); void NewItem(IItem to, uint attr, [MarshalAs(UnmanagedType.LPWStr)] string n, [MarshalAs(UnmanagedType.LPWStr)] string t, IntPtr s);
            [PreserveSig] int PerformOperations(); [return: MarshalAs(UnmanagedType.Bool)] bool GetAnyOperationsAborted();
        }
        static string Folder { get { return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); } }
        public static bool HasFiles { get { return IsClipboardFormatAvailable(15); } }
        static void Run(Action a) { var t = new Thread(delegate() { try { a(); } catch (Exception e) { Log.Write("desktop: " + e.Message); } }) { IsBackground = true, Name = "desktop" }; t.SetApartmentState(ApartmentState.STA); t.Start(); }
        static void Reveal() { if (DesktopClicks.IconsShown || Application.Current == null) return; Application.Current.Dispatcher.BeginInvoke(new Action(delegate { Files.Open(Folder); })); }   // with hidden icons the result would be invisible

        public static void New(bool folder) { Run(delegate { if (Create(Folder, folder) != null) Reveal(); }); }
        // Tries names until Windows accepts one. It is Windows that refuses a name that exists, so nothing can be overwritten.
        internal static string Create(string dir, bool folder)
        {
            for (int n = 1; n < 1000; n++)
            {
                string p = Path.Combine(dir, (folder ? "New folder" : "New text document") + (n == 1 ? "" : " (" + n + ")") + (folder ? "" : ".txt"));
                if (folder) { if (CreateDirectory(p, IntPtr.Zero)) return p; int e = Marshal.GetLastWin32Error(); if (e != 183 && e != 80) throw new System.ComponentModel.Win32Exception(e); }
                else try { using (new FileStream(p, FileMode.CreateNew)) return p; } catch (IOException) { if (!File.Exists(p) && !Directory.Exists(p)) throw; }
            }
            return null;
        }
        public static void Paste()
        {
            Run(delegate
            {
                uint seq = GetClipboardSequenceNumber(); IDataObject d = Clipboard.GetDataObject(); var l = d == null ? null : d.GetData(DataFormats.FileDrop) as string[]; if (l == null || l.Length == 0) return;
                var ms = d.GetData("Preferred DropEffect") as MemoryStream; int effect = ms == null || ms.Length < 1 ? 1 : ms.ReadByte(); bool move = (effect & 2) != 0 && (effect & 1) == 0;
                bool ok = Transfer(l, Folder, move, 0x40 | 0x200 | 0x20000000); if (ok && move && GetClipboardSequenceNumber() == seq) Clipboard.Clear(); Reveal();   // cut files can be pasted once
            });
        }
        // The shell's own engine: its progress window, its questions about files with the same name, and its undo.
        internal static bool Transfer(string[] files, string to, bool move, uint flags)
        {
            string home = to.TrimEnd('\\'); if (files.All(f => string.Equals(Path.GetDirectoryName(f), home, StringComparison.OrdinalIgnoreCase))) { if (move) return true; flags |= 8; }   // copied beside itself: "name - Copy"
            var op = (IFileOperation)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("3ad05575-8857-4850-9277-11b85bdb8e09")));
            try
            {
                Guid g = typeof(IItem).GUID; IItem dest; SHCreateItemFromParsingName(to, IntPtr.Zero, g, out dest); op.SetOperationFlags(flags); int n = 0;
                foreach (string f in files) { IItem i; try { SHCreateItemFromParsingName(f, IntPtr.Zero, g, out i); } catch (Exception e) { Log.Write("paste: " + e.Message); continue; } if (move) op.MoveItem(i, dest, null, IntPtr.Zero); else op.CopyItem(i, dest, null, IntPtr.Zero); n++; }
                return n > 0 && op.PerformOperations() == 0 && !op.GetAnyOperationsAborted();
            }
            finally { Marshal.FinalReleaseComObject(op); }
        }
    }

    // Pictures and tests. Nothing here runs in normal use.
    static class MenuPreview
    {
        static MenuEntry E(string i, string t, string h) { return new MenuEntry(i, t, h, null); }
        static List<MenuEntry> States()
        {
            return new List<MenuEntry> { E("\uE8E5", "Open", "Enter"), new MenuEntry("\uE7AC", "Open with", null, null) { Sub = new List<MenuEntry> { E(null, "Photos", null), E(null, "Paint", null) } }, MenuEntry.Rule, E("\uE8C6", "Cut", "Ctrl+X"), E("\uE8C8", "Copy", "Ctrl+C"), new MenuEntry("\uE77F", "Paste", "Ctrl+V", null) { Off = true }, MenuEntry.Rule,
                new MenuEntry("\uE8FD", "Sort by name", null, null) { Checked = true }, new MenuEntry(null, "Group in stacks", null, null) { Checked = true }, E("\uE8AC", "Rename", "F2"), new MenuEntry("\uE74D", "Delete", "Del", null) { Danger = true }, new MenuEntry("\uE738", "Empty the bin", null, null) { Danger = true, Off = true } };
        }
        class Set { public RECT Screen; public Canvas C; public Mon M; }
        static Set Begin(int w, int h) { var r = new RECT(0, 0, w, h); return new Set { Screen = r, C = new Canvas { Width = w, Height = h, ClipToBounds = true }, M = new Mon { Full = r, Scale = 1 } }; }
        static MenuPane Pane(Set s, List<MenuEntry> l, int x, int y, int sel) { var p = new MenuPane { M = s.M }; p.Load(HaloMenu.Clean(l), s.M, s.Screen.H - 12); bool a, b; p.At = HaloMenu.Fit(s.Screen, x, y, p.PxW, p.PxH, out a, out b); Add(s, p, sel); Dot(s, x, y); return p; }
        static MenuPane Sub(Set s, MenuPane q, int row, int sel) { var p = new MenuPane { M = s.M }; p.Load(HaloMenu.Clean(q.Items[row].Sub), s.M, s.Screen.H - 12); bool a; p.At = HaloMenu.FitSub(s.Screen, q.At, q.RowTop(row), p.PxW, p.PxH, 5, false, out a); Add(s, p, sel); return p; }
        static void Add(Set s, MenuPane p, int sel) { if (sel >= 0) p.Select(sel); FrameworkElement e = p.Take(); Canvas.SetLeft(e, p.At.L); Canvas.SetTop(e, p.At.T); s.C.Children.Add(e); }
        static void Dot(Set s, int x, int y) { var d = new System.Windows.Shapes.Ellipse { Width = 7, Height = 7, Fill = Brushes.Yellow }; Canvas.SetLeft(d, x - 3.5); Canvas.SetTop(d, y - 3.5); s.C.Children.Add(d); }
        static void Done(Set s, string name) { App.Shoot(s.C, s.Screen.W, s.Screen.H, name); }
        internal static void Scene(string name, RECT scr, int x, int y, List<MenuEntry> l) { Set s = Begin(scr.W, scr.H); Pane(s, l, x, y, -1); Done(s, name); }

        static List<MenuEntry> Desk() { Track was = Media.Now; if (was == null) { var t = typeof(Media).GetField("Now"); t.SetValue(null, new Track { Title = "A song with a rather long name", Playing = true }); } var l = HaloMenu.Clean(HaloMenu.DesktopItems(App.Tiler.Mons[0], 0, 0)); Media.Now = was; return l; }
        static int Row(List<MenuEntry> l, string t) { return l.FindIndex(e => e.Text == t); }
        public static void Desktop() { var l = Desk(); Set s = Begin(620, 480); Pane(s, l, 24, 24, 0); Done(s, "menu_desktop"); }
        public static void Subs() { var l = Desk(); Set s = Begin(620, 480); int i = Row(l, "New"); var p = Pane(s, l, 24, 24, i); Sub(s, p, i, 1); Done(s, "menu_sub"); }
        public static void Rows() { Set s = Begin(720, 440); var l = States(); Pane(s, l, 20, 20, 3); Pane(s, l, 280, 20, 10); Pane(s, new List<MenuEntry> { E(null, "No icons here", null), E(null, "A very long name of a window that does not fit in this menu at all, so it ends in dots", "Ctrl+Shift+K") }, 340, 380, 0); Done(s, "menu_states"); }
        public static void Edges()
        {
            Set s = Begin(1180, 760); var l = States(); Pane(s, l, 4, 4, -1); var p = Pane(s, l, 1170, 4, 1); Sub(s, p, 1, 0); Pane(s, l, 4, 750, -1); p = Pane(s, l, 1176, 756, 1); Sub(s, p, 1, 0);
            var many = new List<MenuEntry>(); for (int i = 1; i < 40; i++) many.Add(E("\uE737", "Window " + i, null)); Pane(s, many, 500, 300, 20); Done(s, "menu_edges");
        }

        // Opens the real window far outside every screen, so nothing is seen, and measures it. No hooks.
        public static void Motion()
        {
            var m = N.Monitors()[0]; var area = new RECT(-20000, -20000, -18080, -18920); var o = new StringBuilder(); var strip = new StackPanel { Orientation = Orientation.Horizontal }; Dispatcher d = Dispatcher.CurrentDispatcher; var l = Desk();
            HaloMenu.Stage(new Mon { Scale = m.Scale, Full = area }); Action<int> run = ms => { var u = Stopwatch.StartNew(); while (u.ElapsedMilliseconds < ms) { d.Invoke(new Action(delegate { }), DispatcherPriority.ApplicationIdle); Thread.Sleep(1); } };
            var warm = Stopwatch.StartNew(); HaloMenu.Warm(); o.AppendLine("warm-up " + warm.Elapsed.TotalMilliseconds.ToString("0.0") + " ms"); run(400);
            for (int i = 0; i < 6; i++)
            {
                HaloMenu.FirstFrame = 0; HaloMenu.Start(area, -19500, -19800, l); run(300); o.AppendLine("open " + (i + 1) + ": placed " + HaloMenu.Built.ToString("0.0") + " ms, first frame " + HaloMenu.FirstFrame.ToString("0.0") + " ms");
                MenuPane p = HaloMenu.Stack[0]; HaloMenu.Stack.Clear(); p.Retire(60, -1, null); run(200); if (p.Visibility == Visibility.Visible || p.Busy) o.AppendLine("  NOT HIDDEN");
            }
            foreach (int at in new[] { 20, 50, 90, 150, 260 })
            {
                HaloMenu.Start(area, -19500, -19800, l); MenuPane p = HaloMenu.Stack[0]; run(at); var e = (FrameworkElement)p.Content; var b = new System.Windows.Media.Imaging.RenderTargetBitmap((int)e.ActualWidth, (int)e.ActualHeight, 96, 96, PixelFormats.Pbgra32); b.Render(e);
                strip.Children.Add(new Image { Source = b, Stretch = Stretch.None, Margin = new Thickness(6), VerticalAlignment = VerticalAlignment.Top }); HaloMenu.Stack.Clear(); p.Retire(20, -1, null); run(150);
            }
            strip.Children.Add(Ui.T(o.ToString(), 12, null, false).At(10, 10, 0, 0)); App.Shoot(strip, 1700, 470, "menu_motion");
        }

        public static void Tests()
        {
            var o = new List<string>(); int bad = 0; Action<string, bool> ok = (n, v) => { if (!v) bad++; o.Add((v ? "ok    " : "FAIL  ") + n); };
            // --- the desktop decision, with made-up windows: handle -> class, parent, visible, belongs to Explorer
            var cls = new Dictionary<int, string>(); var par = new Dictionary<int, int>(); var vis = new HashSet<int>(); var shell = new HashSet<int>(); int under = 0, went = 0; bool shift = false, game = false;
            Action<int, string, int, bool, bool> add = (h, c, p, v, s) => { cls[h] = c; par[h] = p; if (v) vis.Add(h); else vis.Remove(h); if (s) shell.Add(h); };
            Func<int, int> root = h => { while (par[h] != 0) h = par[h]; return h; };
            var w = new DesktopClicks.World { At = p => new IntPtr(under), Class = h => cls.ContainsKey(h.ToInt32()) ? cls[h.ToInt32()] : "", Root = h => new IntPtr(root(h.ToInt32())), Parent = h => new IntPtr(par[h.ToInt32()]), Visible = h => vis.Contains(h.ToInt32()), Shell = h => shell.Contains(h.ToInt32()), Shift = () => shift, Fullscreen = () => game, Go = p => went++ };
            w.View = () => { foreach (var k in cls) if (k.Value == "SHELLDLL_DefView" && shell.Contains(k.Key) && (cls[root(k.Key)] == "Progman" || cls[root(k.Key)] == "WorkerW")) return new IntPtr(k.Key); return IntPtr.Zero; };
            w.List = v => { foreach (var k in cls) if (k.Value == "SysListView32" && par[k.Key] == v.ToInt32()) return new IntPtr(k.Key); return IntPtr.Zero; };
            add(1, "Progman", 0, true, true); add(2, "SHELLDLL_DefView", 1, true, true); add(3, "SysListView32", 2, false, true); add(4, "WorkerW", 1, true, true); add(5, "WPEDesktopDX11Window", 4, true, false); add(6, "WPECloneView", 4, true, false);   // as on this PC
            add(10, "CabinetWClass", 0, true, true); add(11, "SHELLDLL_DefView", 10, true, true); add(12, "WorkerW", 10, true, true); add(20, "#32770", 0, true, false); add(21, "SHELLDLL_DefView", 20, true, false); add(30, "Chrome_WidgetWin_1", 0, true, false); add(40, "WorkerW", 0, true, false); add(50, "SomeWidget", 4, true, false); add(51, "WPEDesktopDX11Window", 30, true, false); add(52, "WPEConfigWindow", 0, true, false);
            Func<int, int, string> click = (a, b) => { went = 0; under = a; bool x = DesktopClicks.Take(w, 0x204, new POINT()); under = b; bool y = DesktopClicks.Take(w, 0x205, new POINT()); return (x ? "S" : "-") + (y ? "S" : "-") + went; };
            ok("bare desktop: both swallowed, menu", click(2, 2) == "SS1"); ok("behind the view (WorkerW)", click(4, 4) == "SS1"); ok("Progman itself", click(1, 1) == "SS1"); ok("the wallpaper itself", click(5, 5) == "SS1" && click(6, 6) == "SS1");
            ok("released over a program: swallowed, no menu", click(2, 30) == "SS0"); ok("pressed on a program, released on the desktop", click(30, 2) == "--0"); ok("folder window in File Explorer", click(11, 11) == "--0" && click(12, 12) == "--0"); ok("Open/Save window", click(21, 21) == "--0"); ok("WorkerW of another program", click(40, 40) == "--0"); ok("widget on the desktop", click(50, 50) == "--0"); ok("other Wallpaper Engine windows", click(51, 51) == "--0" && click(52, 52) == "--0"); ok("nothing under the pointer", click(0, 0) == "--0");
            shift = true; ok("Shift: Windows menu", click(2, 2) == "--0"); shift = false; game = true; ok("fullscreen", click(2, 2) == "--0"); game = false; vis.Add(3); ok("icons in view: Halo menu too", click(3, 3) == "SS1" && click(2, 2) == "--0" && click(5, 5) == "--0"); vis.Remove(3);
            DesktopClicks.On = false; ok("switched off", click(2, 2) == "--0"); DesktopClicks.On = true; under = 2; DesktopClicks.Take(w, 0x204, new POINT()); DesktopClicks.Reset(); ok("hook removed in between: release passes", !DesktopClicks.Take(w, 0x205, new POINT())); ok("other messages", !DesktopClicks.Take(w, 0x200, new POINT()) && !DesktopClicks.Take(w, 0x201, new POINT()));
            cls.Remove(3); ok("Explorer still starting (no list)", click(2, 2) == "--0"); w.At = p => { throw new Exception(); }; ok("an error never swallows", !DesktopClicks.Take(w, 0x204, new POINT()));
            DesktopClicks.Warm(); var far = new POINT { X = -30000, Y = -30000 }; var t = Stopwatch.StartNew(); for (int i = 0; i < 1000; i++) DesktopClicks.Take(0x204, far); double none = t.Elapsed.TotalMilliseconds; DesktopClicks.Reset(); POINT here; N.GetCursorPos(out here); t.Restart(); for (int i = 0; i < 1000; i++) { DesktopClicks.Take(0x204, here); DesktopClicks.Reset(); } o.Add("      real windows: " + none.ToString("0.0") + " us with nothing there, " + t.Elapsed.TotalMilliseconds.ToString("0.0") + " us at the pointer; icons shown: " + DesktopClicks.IconsShown);
            // --- places
            bool l, u; bool all = true; var rnd = new Random(4); foreach (RECT s in new[] { new RECT(0, 0, 1920, 1080), new RECT(-1080, 0, 0, 1920) }) for (int i = 0; i < 20000; i++)
                { int mw = rnd.Next(170, 360), mh = rnd.Next(40, s.H - 12); RECT r = HaloMenu.Fit(s, rnd.Next(s.L, s.R), rnd.Next(s.T, s.B), mw, mh, out l, out u), q = HaloMenu.FitSub(s, r, rnd.Next(r.T, r.B), rnd.Next(170, 360), rnd.Next(40, s.H - 12), 5, l, out l); foreach (RECT z in new[] { r, q }) all &= z.L >= s.L + 6 && z.T >= s.T + 6 && z.R <= s.R - 6 && z.B <= s.B - 6; }
            ok("40000 random places on both screens stay on the screen", all); RECT f = HaloMenu.Fit(new RECT(-1080, 0, 0, 1920), -500, 300, 250, 400, out l, out u); ok("opens exactly at the pointer (negative x)", f.L == -500 && f.T == 300 && !l && !u);
            var sub = new RECT(300, 100, 500, 400); ok("diagonal to the submenu counts", HaloMenu.Toward(new POINT { X = 200, Y = 110 }, new POINT { X = 220, Y = 135 }, sub, 8)); ok("straight down does not", !HaloMenu.Toward(new POINT { X = 200, Y = 110 }, new POINT { X = 201, Y = 140 }, sub, 8)); ok("away does not", !HaloMenu.Toward(new POINT { X = 200, Y = 110 }, new POINT { X = 190, Y = 112 }, sub, 8)); ok("diagonal to a submenu on the left", HaloMenu.Toward(new POINT { X = 600, Y = 110 }, new POINT { X = 580, Y = 125 }, sub, 8));
            // --- keyboard, on a menu far outside the screen
            Mon m = new Mon { Scale = 1, Full = new RECT(-20000, -20000, -18080, -18920) }; HaloMenu.Stage(m); int ran = 0; bool hiddenFirst = false; var st = States(); MenuPane first = null; st[9].Go = delegate { ran++; hiddenFirst = first.Visibility != Visibility.Visible || N.Rect(first.H).L < -19990; };
            HaloMenu.Start(m.Full, -19500, -19800, HaloMenu.Clean(st)); first = HaloMenu.Stack[0]; Func<int> sel = () => HaloMenu.Stack[HaloMenu.Stack.Count - 1].Sel; Action<int> key = HaloMenu.Drive;
            key(0x28); ok("Down: first row", sel() == 0); key(0x26); ok("Up wraps, skips the disabled last row", sel() == 10); key(0x24); key(0x28); ok("Home, Down", sel() == 1); key(0x27); ok("Right opens the submenu and enters it", HaloMenu.Stack.Count == 2 && sel() == 0); key(0x23); ok("End", sel() == 1); key(0x25); ok("Left goes back", HaloMenu.Stack.Count == 1 && sel() == 1); key(0x0D); ok("Enter on a submenu row", HaloMenu.Stack.Count == 2); key(0x1B); ok("Escape closes the submenu only", HaloMenu.Stack.Count == 1 && HaloMenu.IsOpen);
            key('C'); int c1 = sel(); key('C'); ok("letters step through Cut and Copy", c1 == 3 && sel() == 4); key('P'); ok("a disabled row is not found by its letter", sel() == 4); key('R'); key(0x0D); ok("Enter closes; the action waits", !HaloMenu.IsOpen && ran == 0);
            var until = DateTime.Now.AddMilliseconds(600); while (DateTime.Now < until) { Dispatcher.CurrentDispatcher.Invoke(new Action(delegate { }), DispatcherPriority.ApplicationIdle); Thread.Sleep(2); }
            ok("the action ran once, after the menu was gone", ran == 1 && hiddenFirst); ok("no window left visible", !Application.Current.Windows.OfType<MenuPane>().Any(x => x.IsVisible)); ok("keys: arrows eaten, Alt closes, volume and Shift pass, Ctrl+C passes and closes", MenuEars.Judge(0x28, false) == 2 && MenuEars.Judge(0xA4, false) == 1 && MenuEars.Judge(0xAF, false) == 0 && MenuEars.Judge(0xA0, false) == 0 && MenuEars.Judge('C', true) == 1);
            // --- files, in a folder of our own
            string dir = Path.Combine(Path.GetTempPath(), "halo-menu-test-" + Process.GetCurrentProcess().Id), a1 = Path.Combine(dir, "a"), b1 = Path.Combine(dir, "b"); Directory.CreateDirectory(a1); Directory.CreateDirectory(b1);
            try
            {
                File.WriteAllText(Path.Combine(a1, "New text document.txt"), "keep"); string n1 = DeskWork.Create(a1, false), n2 = DeskWork.Create(a1, true), n3 = DeskWork.Create(a1, true); ok("new names never overwrite", Path.GetFileName(n1) == "New text document (2).txt" && File.ReadAllText(Path.Combine(a1, "New text document.txt")) == "keep" && Path.GetFileName(n2) == "New folder" && Path.GetFileName(n3) == "New folder (2)");
                string x = Path.Combine(a1, "New text document.txt"); const uint quiet = 0x4 | 0x400 | 0x10; ok("copy", DeskWork.Transfer(new[] { x, n2 }, b1, false, quiet) && File.Exists(x) && File.Exists(Path.Combine(b1, "New text document.txt")) && Directory.Exists(Path.Combine(b1, "New folder")));
                ok("copy beside itself", DeskWork.Transfer(new[] { x }, a1, false, quiet) && Directory.GetFiles(a1).Length == 3); ok("move", DeskWork.Transfer(new[] { n1 }, b1, true, quiet) && !File.Exists(n1) && File.Exists(Path.Combine(b1, Path.GetFileName(n1))));
            }
            catch (Exception e) { ok("files: " + e.Message, false); }
            finally { try { Directory.Delete(dir, true); } catch { } }
            o.Insert(0, bad == 0 ? "ALL PASSED" : bad + " FAILED"); App.Shoot(Ui.T(string.Join("\n", o), 12, null, false).At(14, 10, 0, 0), 720, 16.2 * o.Count + 40, "menu_test");
        }
    }
}

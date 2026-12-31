using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Halo
{
    // A spring solved exactly, so it moves the same at 60 and 165 frames a second and can change its goal at any moment. z = 1 stops without overshoot, less than 1 bounces a little.
    public struct Spring
    {
        public double X, V;
        public Spring(double x) { X = x; V = 0; }
        public bool Go(double goal, double w, double z, double dt, double close)   // true while still moving
        {
            double d = X - goal; if (Math.Abs(d) < close && Math.Abs(V) < close * w) { X = goal; V = 0; return false; }
            if (z >= 1) { double c = V + w * d, e = Math.Exp(-w * dt); X = goal + (d + c * dt) * e; V = (c - w * (d + c * dt)) * e; }
            else { double q = w * Math.Sqrt(1 - z * z), e = Math.Exp(-z * w * dt), b = (V + z * w * d) / q, cs = Math.Cos(q * dt), sn = Math.Sin(q * dt); X = goal + e * (d * cs + b * sn); V = e * (q * (b * cs - d * sn) - z * w * (d * cs + b * sn)); }
            return true;
        }
    }
    public class DockItem
    {
        public string Key, Name, Id, Path; public Pin Pin; public List<Win> Wins = new List<Win>(); public bool Sep, Launcher;
        internal Image Pic; internal readonly MatrixTransform Move = new MatrixTransform(); internal int Px; internal bool Gone;
        internal Spring Grow, Off, Press = new Spring(1), Lift, On, Act, Num;   // presence, sideways slide, press, lifted by a drag, running mark, active mark, extra windows
        internal double C, X, W, Top, Hop = -1, Wave = -9; internal int HopWins;           // resting centre, centre on screen, width, top; time in the launch bounce
    }

    // Two windows: a blurred plate, and above it the icons, which may grow past the plate's edge.
    // Nothing in here uses WPF layout while moving: icons are bitmaps with a matrix, everything else is drawn in one element.
    public class Dock : GlassWindow
    {
        protected override bool PerPixel { get { return true; } }
        class Plate : GlassWindow { public Plate(Mon m) : base(m) { Radius = 8; ClickThrough = true; } }
        class Skin : FrameworkElement
        {
            public readonly DrawingVisual Back = new DrawingVisual(), Marks = new DrawingVisual(); public Skin() { AddVisualChild(Back); AddVisualChild(Marks); }
            protected override int VisualChildrenCount { get { return 2; } }
            protected override Visual GetVisualChild(int i) { return i == 0 ? Back : Marks; }
        }
        [DllImport("user32.dll")] static extern IntPtr BeginDeferWindowPos(int n);
        [DllImport("user32.dll")] static extern IntPtr DeferWindowPos(IntPtr d, IntPtr h, IntPtr after, int x, int y, int w, int hh, uint f);
        [DllImport("user32.dll")] static extern bool EndDeferWindowPos(IntPtr d);

        static readonly List<Dock> live = new List<Dock>(); static bool peek;
        // While true the dock is shown even over windows (the Start menu is open). Set it on the UI thread.
        public static bool Peek
        {
            get { return peek; }
            set { if (peek == value) return; peek = value; if (value && !Taskbar.Wanted) foreach (Dock d in live.ToList()) d.Reveal(true); }   // hiding is left to Watch, which knows whether a window is in the way
        }

        const double Side = 11, Head = 9, Base = 13, Gap = 5, SepW = 9, Reach = 2.5; double Foot { get { return bare ? 0 : 8; } } static double Full { get { return Config.Now.DockIcon; } } double fit = 1, S0 = 0; double S { get { return Full * fit; } } static double Zoom { get { return Config.Now.DockZoom; } }
        double PlateH { get { return Head + S + Base; } } double WinH { get { return Math.Ceiling(Foot + Base + S * Zoom + 46 + (turned ? 230 : 0)); } }
        // Everything below is worked out as if the dock lies at the bottom: along it, and turned from the edge. At the left edge the picture is turned a quarter, and only the icons and names stay upright.
        readonly bool turned = Config.Now.Shell.DockForm == "left", bare = Config.Now.Shell.DockForm == "bar"; double Len = 10; static bool Left { get { return Config.Now.Shell.DockForm == "left"; } } internal bool Upright { get { return turned; } }
        void Resize() { double w = turned ? WinH : Len, h = turned ? Len : WinH; if (Width != w) Width = w; if (Height != h) Height = h; if (turned && (turn == null || turn.Matrix.OffsetX != WinH)) skin.RenderTransform = turn = new MatrixTransform(0, 1, -1, 0, WinH, 0); }
        MatrixTransform turn;
        Point From(MouseEventArgs e) { Point p = e.GetPosition(canvas); return turned ? new Point(p.Y, WinH - p.X) : p; }
        readonly Plate plate; readonly Canvas canvas = new Canvas(); readonly Skin skin = new Skin(); readonly TextBlock tip = Ui.T("", 12.5, null, true), more = Ui.T("", 12, Ui.Dim, false); readonly Border bubble; readonly TranslateTransform bubbleAt = new TranslateTransform();
        List<DockItem> items = new List<DockItem>(); DockItem over, named, pressed, dragged; double mouse = -1, grab, downX, dragX, size, rest, wide;
        DateTime until = DateTime.MinValue; Spring hov, mx, slide = new Spring(1), tipOn, tipX; bool shown = true, running, hidden, late, placed; TimeSpan last; DateTime left = DateTime.MinValue; Color accent = Ui.Accent; RECT drawn; double lastHit = -1;

        public Dock(Mon m) : base(m)
        {
            Blur = false; Radius = 0; plate = new Plate(m); Background = Brushes.Transparent;
            more.Margin = new Thickness(7, 0, 0, 0); tip.MaxWidth = 280;
            bubble = new Border { Child = Ui.Row(tip, more), Background = Ui.B(238, 30, 32, 40), BorderBrush = Ui.B(50, 255, 255, 255), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(11, 4, 11, 5), Opacity = 0, IsHitTestVisible = false, RenderTransform = bubbleAt };
            canvas.Children.Add(skin); canvas.Children.Add(bubble); Panel.SetZIndex(bubble, 9); Content = canvas;
            App.Tiler.Changed += Rebuild; App.Tiler.FocusChanged += Dots; if (!App.Preview) live.Add(this);
        }
        // The middle of the dock: at the left, in the middle or at the right of the screen, with room for the search that stands behind it.
        public static int Mid(Mon m)
        {
            if (Left) { Dock e = live.Find(x => x.M.Handle == m.Handle); int bar = Parts.On("bar") ? (int)(Config.Now.BarHeight * m.Scale) : 0, t = m.Full.T + (Config.Now.Shell.BarLow ? 0 : bar), b = m.Full.B - (Config.Now.Shell.BarLow ? bar : 0), mid = (t + b) / 2, room = e == null ? 0 : Math.Max(0, (int)((b - t) / 2 - (e.wide / 2 + Side + 8) * m.Scale)); return mid + Config.Now.Places.Dock * room; }
            int c = (m.Full.L + m.Full.R) / 2, n = Config.Now.Shell.DockForm == "bar" ? 0 : Config.Now.Places.Dock; if (n == 0) return c; Dock d = live.Find(x => x.M.Handle == m.Handle); double half = Math.Max(d == null ? 0 : d.wide / 2 + Side, 363) + 14; int far = Math.Max(0, m.Full.W / 2 - (int)Math.Round(half * m.Scale)); return c + n * far;
        }
        public static int SearchAt(Mon m) { if (Left) return (m.Full.L + m.Full.R) / 2; Dock d = live.Find(x => x.M.Handle == m.Handle); return Mid(m) + (d == null ? 0 : d.Px(d.Aside)); }   // where the search stands
        Spring put; bool putOn; int Here { get { if (App.Preview || Config.Now.AnimationMs == 0 || !putOn) return Mid(M); return (int)Math.Round(put.X); } }
        internal static void Settle() { foreach (Dock d in live) d.Run(); }
        // How much of the bottom of the screen the dock covers, so a menu in Start can stay clear of it.
        public static double Covers(Mon m) { Dock d = m == null ? null : live.Find(x => x.M.Handle == m.Handle); return d == null || d.turned ? 0 : d.PlateH + d.Foot + 10; }
        // Start stands right behind the dock, so names and icons stay readable while it is open.
        public static IntPtr Behind(Mon m) { Dock d = live.Find(x => x.M.Handle == m.Handle); return d == null || d.plate.H == IntPtr.Zero ? new IntPtr(-1) : d.plate.H; }
        // The wave that runs through the icons from the middle outwards when you press the Windows key.
        public static void Pop() { if (!Config.Now.Moves.Bubble || Config.Now.AnimationMs == 0) return; foreach (Dock d in live) d.Ripple(); }
        internal void Ripple() { double k = Math.Max(1, items.Count(d => !d.Gone) / 14.0); DockItem l = items.Find(d => d.Launcher); foreach (DockItem d in items) d.Wave = -Math.Abs(d.C - (l == null ? Len / 2 : l.C)) / (S + Gap) * 0.034 / k; Run(); }
        // A window went back into its icon: it swallows.
        public static void Gulp(IntPtr h) { if (!Config.Now.Moves.Bubble) return; foreach (Dock d in live) foreach (DockItem i in d.items) if (i.Wins.Exists(w => w.H == h)) { i.Wave = 0; d.Run(); } }
        // Where this window's icon is, in pixels of the screen.
        public static bool IconOf(Win w, out RECT r, out ImageSource face)
        {
            r = new RECT(); face = null; string k = w.Key.ToLowerInvariant(); foreach (Dock d in live.OrderBy(x => x.M.Handle == w.Mon ? 0 : 1))
            {
                DockItem i = d.items.Find(x => !x.Gone && x.Wins.Exists(o => o.H == w.H)) ?? d.items.Find(x => !x.Gone && !x.Sep && (x.Key == k || x.Key == w.Exe && w.Exe != "")); if (i == null) continue; r = d.Spot(d.Centre(i)); if (i.Pic != null) face = i.Pic.Source; return true;
            }
            return false;
        }
        // For the guide: is the pointer at a dock that is out, and which docks are to be seen now?
        internal static bool Under() { POINT p; N.GetCursorPos(out p); return live.Exists(d => d.shown && (d.turned ? p.X <= d.Zone.R + d.Px(12) && p.X >= d.M.Full.L && p.Y >= d.Zone.T && p.Y <= d.Zone.B : p.X >= d.Zone.L - 60 && p.X < d.Zone.R + 60 && p.Y >= d.Zone.T - d.Px(12) && p.Y <= d.M.Full.B)); }
        internal static List<RECT> Seen() { return live.Where(d => d.shown && d.H != IntPtr.Zero).Select(d => { RECT z = d.Zone; return new RECT(z.L, z.T - d.Px(26), z.R, z.B); }).ToList(); }
        // A window comes out of the dock or goes back into it: the dock is there for as long as that takes.
        public static void Hold(IntPtr mon, double ms) { foreach (Dock d in live) if (d.M.Handle == mon) { d.until = DateTime.Now.AddMilliseconds(ms); if (!Taskbar.Wanted) d.Reveal(true); } }
        // An app that is not pinned leaves the dock only after its last window has arrived in it.
        static readonly Dictionary<string, DateTime> stay = new Dictionary<string, DateTime>();
        public static void Stay(string key, double ms) { stay[key.ToLowerInvariant()] = DateTime.Now.AddMilliseconds(ms); }
        public static void Swallow(string key) { key = key.ToLowerInvariant(); stay.Remove(key); foreach (Dock d in live) { if (Config.Now.Moves.Bubble) foreach (DockItem i in d.items) if (i.Key == key) i.Wave = 0; d.Rebuild(); } }
        // The place where an app without an icon yet will get one: at the right end.
        public static bool EndOf(IntPtr mon, out RECT r) { r = new RECT(); Dock d = live.Find(x => x.M.Handle == mon); if (d == null) return false; RECT z = d.Zone; int half = d.Px(d.S * 0.46); r = d.Spot(d.bare ? d.Here + d.Px(d.Aside) + d.Px(d.wide / 2) - half : (d.turned ? z.B : z.R) - d.Px(Side) - half); return true; }
        RECT Spot(int along) { int half = Px(S * 0.46), deep = Px(Foot + Base + S / 2); return turned ? new RECT(M.Full.L + deep - half, along - half, M.Full.L + deep + half, along + half) : new RECT(along - half, M.Full.B - deep - half, along + half, M.Full.B - deep + half); }
        // For Start, which grows out of the dock: how high the plate is, and how wide it is on this screen.
        public static double High { get { Dock d = live.Find(x => x.M.Primary); return d == null ? Head + Full + Base : d.turned ? 14 : d.PlateH; } } public static double Across(Mon m) { Dock d = live.Find(x => x.M.Handle == m.Handle); return d == null || d.turned ? 420 : d.wide + Side * 2; }
        public override void Keep() { base.Keep(); if (!bare) plate.Keep(); }
        public void Begin() { Show(); plate.Above = H; if (!bare) plate.Show(); Rebuild(); }

        // Draws the dock to a picture. at = distance of the pointer from the middle; NaN = nobody is pointing.
        public void Shoot(double at) { Shoot(at, "dock"); }
        internal void ShootWave(double[] at) { Rebuild(); for (int i = 0; i < 200; i++) Step(0.006); Ripple(); double t = 0; Content = null; foreach (double a in at) { while (t < a) { Step(0.004); t += 0.004; } App.Shoot(canvas, Width, Height, "dock-wave-" + (int)(a * 1000)); } OnClosed(EventArgs.Empty); }
        public void Shoot(double at, string file)
        {
            Rebuild(); mouse = double.IsNaN(at) ? -1 : Len / 2 + at; if (mouse >= 0) over = At(mouse); for (int i = 0; i < 400; i++) Step(0.006);
            Content = null; App.Shoot(canvas, Width, Height, file); OnClosed(EventArgs.Empty);
        }

        // ---- contents
        void Rebuild()
        {
            if (dragged != null) { late = true; return; }   // not while the user is moving an icon
            var l = new List<DockItem> { new DockItem { Key = "*halo", Name = "Apps", Launcher = true } };
            foreach (Pin p in Config.Now.Pins) l.Add(new DockItem { Key = p.Match.ToLowerInvariant(), Name = p.Name, Pin = p, Id = p.Target.StartsWith("shell:AppsFolder\\", StringComparison.OrdinalIgnoreCase) ? p.Target.Substring(17) : null, Path = p.Target });
            bool sep = false;
            foreach (Win w in App.Tiler.Wins)
            {
                string k = w.Key.ToLowerInvariant(); DockItem d = l.Find(x => x.Key == k || x.Key == w.Exe && w.Exe != "");
                if (d == null) { if (!sep) { sep = true; l.Add(new DockItem { Key = "*sep", Sep = true }); } d = new DockItem { Key = k, Name = Bar.Name(w), Id = w.Aumid, Path = w.Path }; l.Add(d); }
                d.Wins.Add(w); Shots.Owner(w.H, d.Key);
            }
            foreach (DockItem o in items) { DateTime t; if (!o.Gone && !o.Sep && o.Pin == null && !o.Launcher && stay.TryGetValue(o.Key, out t) && t > DateTime.Now && !l.Exists(x => x.Key == o.Key)) { if (!sep) { sep = true; l.Add(new DockItem { Key = "*sep", Sep = true }); } l.Add(new DockItem { Key = o.Key, Name = o.Name, Id = o.Id, Path = o.Path }); } }
            if (size != S) { foreach (DockItem o in items) if (o.Pic != null) canvas.Children.Remove(o.Pic); items.Clear(); size = S; }
            bool first = items.Count == 0; var old = items; var free = old.ToList(); var now = new List<DockItem>();
            foreach (DockItem n in l)   // keep the items that stay, so that they can slide to their new place
            {
                DockItem o = free.Find(x => x.Key == n.Key); if (o == null) { n.Grow.X = first ? 1 : 0; now.Add(n); }
                else { free.Remove(o); o.Name = n.Name; o.Pin = n.Pin; o.Id = n.Id; o.Path = n.Path; o.Wins = n.Wins; o.Gone = false; now.Add(o); }
            }
            foreach (DockItem g in free) { g.Gone = true; g.Pin = null; g.Wins = new List<Win>(); int i = old.IndexOf(g), at = i == 0 ? -1 : now.IndexOf(old[i - 1]); now.Insert(at + 1, g); if (g == pressed) Release(); if (g == over) over = null; }
            items = now; foreach (DockItem d in items) if (!d.Gone) Picture(d);
            Arrange(true); accent = Ui.Accent; Dots(); if (first) Step(0); else Run();
        }
        void Picture(DockItem d)
        {
            if (d.Sep) return; int px = (int)Math.Ceiling(S * Math.Max(1.25, Zoom) * M.Scale); if (d.Pic != null && d.Px == px) return; d.Px = px;
            if (d.Pic == null) { d.Pic = new Image { Width = S, Height = S, Stretch = Stretch.Fill, RenderTransform = d.Move, IsHitTestVisible = true }; canvas.Children.Add(d.Pic); }
            string path = d.Path, exe = d.Launcher ? "*halo" : d.Pin != null && d.Pin.Match.IndexOfAny(new[] { '!', '\\', '/' }) < 0 && string.IsNullOrEmpty(d.Id) ? d.Pin.Match : "";
            if (d.Launcher) { d.Pic.Source = LauncherTile(px); return; }
            if (App.Preview) { d.Pic.Source = IconLook.Of(Icons.Pixels(d.Id, path, exe, d.Name, px)); return; }
            Image pic = d.Pic; ImageSource b = Icons.Later(d.Id, path, exe, d.Name, px, p => { bool fade = pic.Source == null; pic.Source = IconLook.Of(p); if (fade) pic.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0, 1, Ui.Ms(180)) { FillBehavior = System.Windows.Media.Animation.FillBehavior.Stop }); });
            if (b != null) pic.Source = IconLook.Of(b);
        }
        // Halo's own ring on a dark tile, in the same shape and with the same light as the app icons.
        static BitmapSource LauncherTile(int px)
        {
            var shape = Squircle(50, 50, 46); var body = new LinearGradientBrush(Color.FromRgb(74, 80, 104), Color.FromRgb(26, 28, 40), 90); var rim = new LinearGradientBrush(Color.FromArgb(120, 255, 255, 255), Color.FromArgb(22, 255, 255, 255), 90); var v = new DrawingVisual();
            using (DrawingContext c = v.RenderOpen())
            {
                c.PushTransform(new ScaleTransform(px / 100.0, px / 100.0)); c.PushTransform(new TranslateTransform(0, 1.3)); foreach (double w in new[] { 5.4, 3.6, 1.8 }) c.DrawGeometry(null, new Pen(Ui.B(20, 0, 0, 0), w), shape); c.Pop();
                c.DrawGeometry(body, null, shape); c.PushClip(shape); c.DrawGeometry(null, new Pen(rim, 2.4), shape); c.Pop(); c.Pop();
            }
            double size = px * 0.74; var mark = new Logo(size); mark.Measure(new Size(size, size)); mark.Arrange(new Rect((px - size) / 2, (px - size) / 2, size, size));
            var b = new RenderTargetBitmap(px, px, 96, 96, PixelFormats.Pbgra32); b.Render(v); b.Render(mark); Hush.Here(); b.Freeze(); return b;
        }
        static Geometry Squircle(double cx, double cy, double half)   // the same outline as in Icons.cs
        {
            double r = half * 2 * 0.2237; var g = new StreamGeometry(); double[] k = { 1.52866, 0, 1.08849, 0, 0.86841, 0, 0.63149, 0.07491, 0.37282, 0.16906, 0.16906, 0.37282, 0.07491, 0.63149, 0, 0.86841, 0, 1.08849, 0, 1.52866 };
            using (StreamGeometryContext c = g.Open()) for (int q = 0; q < 4; q++)
                {
                    var p = new Point[10]; for (int i = 0; i < 10; i++) { double x = half - k[i * 2] * r, y = -half + k[i * 2 + 1] * r; for (int n = 0; n < q; n++) { double z = x; x = -y; y = z; } p[i] = new Point(cx + x, cy + y); }
                    if (q == 0) c.BeginFigure(p[0], true, true); else c.LineTo(p[0], true, true); for (int i = 1; i < 10; i += 3) c.BezierTo(p[i], p[i + 1], p[i + 2], true, true);
                }
            g.Freeze(); return g;
        }
        double Wide(DockItem d) { return d.Sep ? SepW : S; }
        // On a narrow or upright screen the icons get smaller until all of them fit, never below what you can still hit.
        internal static double Fitting(double room, double icon, int icons, int lines) { double left = room - 2 * Side - 24 - (icons + lines - 1) * Gap - lines * SepW; return icons < 1 ? 1 : Math.Max(Math.Min(1, 20 / icon), Math.Min(1, left / (icons * icon))); }
        void Fit() { if (App.Preview) return; double f = Fitting((turned ? M.Full.H - (Parts.On("bar") ? Px(Config.Now.BarHeight) : 0) : bare ? Math.Max(M.Full.W / 3, M.Full.W - Px(720)) : M.Full.W) / M.Scale, Full, items.Count(d => !d.Sep && !d.Gone), items.Count(d => d.Sep && !d.Gone)); if (Math.Abs(f - fit) < 0.004 && S0 == Full) return; fit = f; S0 = Full; foreach (DockItem d in items) if (d.Pic != null) d.Pic.Width = d.Pic.Height = S; }
        // Resting places. slideOver: an item that jumps to another place starts from where it was and slides.
        void Arrange(bool slideOver)
        {
            Fit(); double all = 0, full = 0; foreach (DockItem d in items) { all += (Wide(d) + Gap) * Ui.Clamp(d.Grow.X, 0, 1.2); if (!d.Gone) full += Wide(d) + Gap; } rest = all - Gap; wide = full - Gap;
            double step = 4 * (S + Gap), w = bare ? M.Full.W / M.Scale : Math.Ceiling((Math.Max(rest, wide) + Side * 2) / step) * step + 2 * Math.Ceiling(S * Reach * (Zoom - 1) / 2 + 60), shift = 0;   // roomy, so that the window rarely has to change size
            if (Math.Abs(w - Len) > 0.5) { shift = double.IsNaN(Len) ? 0 : (w - Len) / 2; Len = w; if (mouse >= 0) { mouse += shift; mx.X += shift; } tipX.X += shift; dragX += shift; downX += shift; } Resize();
            double x = Len / 2 - rest / 2 + Aside; foreach (DockItem d in items) { double g = Ui.Clamp(d.Grow.X, 0, 1.2), cell = (Wide(d) + Gap) * g, c = x + (cell - Gap * g) / 2; if (slideOver && d.C != 0 && d != dragged) { double jump = d.C + shift - c; if (Math.Abs(jump) > 1) d.Off.X += jump; } d.C = c; x += cell; }
        }
        double Aside { get { return bare && Config.Now.Places.Dock != 0 ? Config.Now.Places.Dock * Math.Max(0, Len / 2 - rest / 2 - (Config.Now.Places.Dock < 0 ? 52 : 330)) : 0; } }   // in the bar: at the left after Halo's ring, or before the clock
        void Dots() { if (accent != Ui.Accent && Config.Now.DockMore.Icons == "tint") Look(); accent = Ui.Accent; Run(); }
        void Look() { foreach (DockItem d in items) if (!d.Gone && !d.Sep) { d.Px = 0; Picture(d); } } internal static void Relook() { foreach (Dock d in live) { d.Look(); d.Run(); } }
        protected override void OnMouseWheel(MouseWheelEventArgs e) { base.OnMouseWheel(e); if (pressed == null && DockWheel.Turn(At(From(e).X), e.Delta, Run)) e.Handled = true; }

        // ---- mouse. The icon under the pointer follows from its place, not from WPF, so nothing flickers while icons grow.
        // Every place on the dock belongs to the nearest icon, also its edges and the line in between: no spot where you are on it and not on it.
        DockItem At(double x) { DockItem o = null; double best = S + Side + 12; foreach (DockItem d in items) { if (d.Sep || d.Gone) continue; double a = Math.Abs(x - d.C); if (a < best) { best = a; o = d; } } return o; }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e); mouse = From(e).X;
            if (pressed != null && dragged == null && pressed.Pin != null && Math.Abs(mouse - downX) > 6) { dragged = pressed; grab = downX - dragged.C; Panel.SetZIndex(dragged.Pic, 5); }
            if (dragged != null) Drag(); else over = At(mouse); DockPeek.Point(this, pressed == null && dragged == null ? over : null); Run();
        }
        protected override void OnMouseEnter(MouseEventArgs e) { base.OnMouseEnter(e); Fold.Fresh(); }
        protected override void OnMouseLeave(MouseEventArgs e) { base.OnMouseLeave(e); if (pressed == null) Away(); }
        void Away() { if (mouse < 0 && over == null) return; mouse = -1; over = null; DockPeek.Point(this, null); Run(); }
        internal int Centre(DockItem d) { return Here + (int)Math.Round((d.C - Len / 2) * M.Scale); } internal int PeekX { get { return M.Full.L + Px(Foot + Base + S * Zoom + 14); } } internal int PeekY { get { return M.Full.B - Px(Foot + Base + S * Zoom + 12); } }   // where window previews stand
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { base.OnMouseLeftButtonDown(e); mouse = downX = From(e).X; pressed = over = At(mouse); DockPeek.Stow(); if (pressed != null) CaptureMouse(); Run(); }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e); DockItem d = pressed; bool moved = dragged != null; Point p = From(e); bool still = d != null && !moved && (At(p.X) == d || Math.Abs(p.X - downX) < S * 0.6) && p.Y > -10 && p.Y < WinH + 10;   // the icons grow and shift under a pointer that stands still: what you pressed is what you meant
            Release(); if (still) try { Click(d); } catch (Exception x) { Log.Write("dock click: " + x.Message); }
        }
        protected override void OnMouseRightButtonUp(MouseButtonEventArgs e) { base.OnMouseRightButtonUp(e); DockItem d = At(From(e).X); if (d != null && pressed == null) { over = null; DockPeek.Stow(); Panels.DockMenu(this, d); Run(); } }
        protected override void OnMouseUp(MouseButtonEventArgs e) { base.OnMouseUp(e); if (e.ChangedButton != MouseButton.Middle || pressed != null) return; DockItem d = At(From(e).X); if (d != null) Launch(d); }
        protected override void OnLostMouseCapture(MouseEventArgs e) { base.OnLostMouseCapture(e); Release(); }
        void Release()   // ends a press or a drag, however it ended
        {
            DockItem d = dragged; bool any = pressed != null; pressed = dragged = null; if (any && IsMouseCaptured) ReleaseMouseCapture(); if (!any && d == null) return;
            if (d != null)
            {
                Panel.SetZIndex(d.Pic, 0); d.Off = new Spring(dragX - d.C); var pins = items.Where(x => x.Pin != null).Select(x => x.Pin).ToList();
                if (!pins.SequenceEqual(Config.Now.Pins) && pins.Count == Config.Now.Pins.Count) { Config.Now.Pins = pins; Config.Save(); }
                if (late) { late = false; Dispatcher.BeginInvoke(new Action(Rebuild)); }
            }
            Run();
        }
        void Drag()
        {
            double lo = double.MaxValue, hi = 0; foreach (DockItem d in items) if (d.Pin != null) { lo = Math.Min(lo, d.C); hi = Math.Max(hi, d.C); }
            dragX = Ui.Clamp(mouse - grab, lo - S * 0.3, hi + S * 0.3);
            for (int guard = 0; guard < 40; guard++)
            {
                int i = items.IndexOf(dragged); DockItem r = i + 1 < items.Count ? items[i + 1] : null, l = i > 0 ? items[i - 1] : null;
                if (r != null && r.Pin != null && dragX > r.C - S * 0.35) { items[i] = r; items[i + 1] = dragged; } else if (l != null && l.Pin != null && dragX < l.C + S * 0.35) { items[i] = l; items[i - 1] = dragged; } else break;
                Arrange(true);
            }
        }
        void Bounce(DockItem d) { d.Hop = 0; d.HopWins = d.Wins.Count; Run(); }
        public void Launch(DockItem d)
        {
            if (d.Launcher) { StartMenu.Toggle(M); return; }   // <- the Start menu goes here
            Bounce(d); DockSure.Started(d); if (d.Pin != null) Apps.Open(d.Pin.Target, null); else if (!string.IsNullOrEmpty(d.Id)) Apps.Open("shell:AppsFolder\\" + d.Id, null); else Apps.Open(d.Path, null);
        }
        void Click(DockItem d)
        {
            if (d.Launcher || !d.Wins.Exists(Closer.Here)) { Launch(d); return; } Closer.Keep(d.Wins); Tiler t = App.Tiler; int i = d.Wins.FindIndex(w => w.H == t.Active && !w.Min && (DockSure.InFront(w.H) || DockSure.Ours(N.GetForegroundWindow())));
            if (i < 0) { Go(d.Wins.Find(w => !w.Min && Closer.Here(w)) ?? d.Wins.Find(Closer.Here)); return; }
            if (d.Wins.Count > 1) Go(d.Wins[(i + 1) % d.Wins.Count]); else { DockSure.Stop(); if (!Fold.Minimise(d.Wins[0])) N.ShowWindowAsync(d.Wins[0].H, 6); }
        }
        public static void Go(Win w) { if (w.Parked) App.Tiler.Go(App.Tiler.MonOf(w), w.Space, false); if (!Fold.Restore(w)) N.Focus(w.H); DockSure.Front(w); }

        // ---- motion: runs only while something is moving
        void Run() { if (running || App.Preview) return; running = true; last = TimeSpan.MinValue; Pulse.Tick += Frame; }
        void Frame(object s, EventArgs e)
        {
            try
            {
                TimeSpan t = TimeSpan.FromSeconds(Pulse.Seconds); if (t == last) return; double dt = last == TimeSpan.MinValue ? 0.006 : Ui.Clamp((t - last).TotalSeconds, 0.0005, 0.05); last = t;
                if (Step(dt)) return;
            }
            catch (Exception x) { Log.Write("dock: " + x.Message); }
            running = false; Pulse.Tick -= Frame;
        }
        // The swell under the pointer is a cosine bell; adding it turned from the pointer outwards gives every place on the plate a new one,
        // while the spot below the pointer itself never moves. Icons therefore keep even gaps and stay under the mouse.
        double Warp(double x, double m, double k) { double r = S * Reach, u = Ui.Clamp(x - m, -r, r); return x + k * (u + r / Math.PI * Math.Sin(Math.PI * u / r)) / 2; }
        // True while the right-click menu of one of the icons is open; the dock stays in view for it.
        bool menu; internal bool Menu { get { if (menu && !HaloMenu.IsOpen) menu = false; return menu; } set { menu = value; } }
        internal bool Step(double dt)
        {
            bool moving = false, point = mouse >= 0 && shown && dragged == null; if (!putOn) { putOn = true; put = new Spring(Mid(M)); } moving |= put.Go(Mid(M), 13, 0.82, dt, 0.6); IntPtr active = App.Tiler.Active;
            if (hov.X < 0.02 && point) mx = new Spring(mouse); else if (point) moving |= mx.Go(mouse, 75, 1, dt, 0.05); moving |= hov.Go(point ? 1 : 0, 19, 1, dt, 0.0015);
            bool gone = false, grew = false;
            foreach (DockItem d in items)
            {
                bool g = d.Grow.Go(d.Gone ? 0 : 1, d.Gone ? 24 : 21, d.Gone ? 1 : 0.8, dt, 0.004); grew |= g; moving |= g; if (d.Gone && d.Grow.X < 0.02) gone = true;
                moving |= d.Off.Go(0, 24, 0.86, dt, 0.15); moving |= d.Press.Go(d == pressed && dragged == null && over == d ? 0.86 : 1, 42, 0.62, dt, 0.002); moving |= d.Lift.Go(d == dragged ? 1 : 0, 28, 0.8, dt, 0.004);
                int n = d.Wins.Count; bool on = false; for (int i = 0; i < n; i++) if (d.Wins[i].H == active) on = true; moving |= d.On.Go(n > 0 ? 1 : 0, 24, 1, dt, 0.01); moving |= d.Act.Go(on ? 1 : 0, 26, 0.85, dt, 0.01); if (n > 0) moving |= d.Num.Go(Math.Min(n, 3) - 1, 26, 1, dt, 0.01);
                if (d.Wave > -9) { moving = true; d.Wave += dt; if (d.Wave >= 0.75) d.Wave = -9; }
                if (d.Hop >= 0) { moving = true; const double p = 0.44; int before = (int)(d.Hop / p); d.Hop += dt; int beat = (int)(d.Hop / p); if (beat > before && (beat >= 6 || beat >= 2 && d.Wins.Count > d.HopWins || beat >= 2 && d.HopWins > 0)) d.Hop = -1; }
            }
            if (gone) { foreach (DockItem d in items) if (d.Gone && d.Grow.X < 0.02 && d.Pic != null) canvas.Children.Remove(d.Pic); items.RemoveAll(d => d.Gone && d.Grow.X < 0.02); }
            if (gone || grew) { Arrange(false); if (mouse >= 0 && dragged == null) over = At(mouse); }

            double k = (Zoom - 1) * hov.X, floor = WinH - Foot - Base; double lx = Len / 2 - rest / 2 + Aside, L = Warp(lx, mx.X, k) - Side, R = Warp(lx + rest, mx.X, k) + Side;
            foreach (DockItem d in items)
            {
                double c = d == dragged ? dragX : d.C + d.Off.X, b = Wide(d), a = Warp(c - b / 2, mx.X, k), z = Warp(c + b / 2, mx.X, k), g = Ui.Clamp(d.Grow.X, 0, 1.2); d.X = (a + z) / 2; if (d.Pic == null) continue;
                double w = (z - a) * g * d.Press.X * (1 + 0.14 * d.Lift.X), up = 7 * d.Lift.X; if (d.Hop >= 0) { double u = d.Hop / 0.44 % 1; up += S * 0.4 * 4 * u * (1 - u); } if (d.Wave > 0) { double lift, more = FoldMath.Wave(d.Wave, out lift); w *= 1 + more; up += S * lift + (z - a) * Math.Max(0, more) / 2; }
                double cy = floor - (z - a) / 2 - up, s = w / S, cx = turned ? WinH - cy : d.X, px = cx - w / 2, py = (turned ? d.X : cy) - w / 2; if (!moving && Math.Abs(s - 1) < 0.001) { px = Snap(px); py = Snap(py); }
                d.W = w; d.Top = cy - w / 2; var m = new Matrix(s, 0, 0, s, px, py); if (d.Move.Matrix != m) d.Move.Matrix = m; double o = Ui.Clamp(g, 0, 1); if (d.Pic.Opacity != o && (o == 1 || Math.Abs(d.Pic.Opacity - o) > 0.01)) d.Pic.Opacity = o;
            }
            moving |= Label(dt, !moving); moving |= slide.Go(shown ? 0 : 1, shown ? 27 : 25, shown ? 0.78 : 1, dt, 0.002);
            Fit(L, R, k); Marks(floor); return moving;
        }
        double Snap(double v) { return Math.Floor(v * M.Scale + 0.5) / M.Scale; }
        bool Label(double dt, bool settled)
        {
            DockItem t = shown && pressed == null && hov.X > 0.25 && !(over != null && DockPeek.Shows(over)) ? over : null; bool moving = tipOn.Go(t != null ? 1 : 0, t != null ? 26 : 32, 1, dt, 0.01);
            if (t != null) { if (tipOn.X < 0.05 || named == null) tipX = new Spring(t.X); named = t; string s = DockWheel.Say(t) ?? (t.Wins.Count > 1 ? t.Wins.Count + " windows" : ""); if (tip.Text != t.Name || more.Text != s) { tip.Text = t.Name; more.Text = s; more.Visibility = s == "" ? Visibility.Collapsed : Visibility.Visible; bubble.Measure(new Size(420, 60)); } }
            if (named == null) return moving; if (tipOn.X <= 0) { named = null; bubble.Opacity = 0; return moving; }
            moving |= tipX.Go(named.X, 34, 1, dt, 0.2); double w = bubble.DesiredSize.Width, h = bubble.DesiredSize.Height; if (turned) { bubbleAt.X = Snap(Foot + Base + named.W + 12 - (1 - tipOn.X) * 5); bubbleAt.Y = Snap(Ui.Clamp(tipX.X - h / 2, 2, Math.Max(2, Len - h - 2))); bubble.Opacity = Ui.Clamp(tipOn.X, 0, 1); return moving; } bubbleAt.X = Snap(Ui.Clamp(tipX.X - w / 2, 2, Math.Max(2, Len - w - 2))); bubbleAt.Y = Snap(Math.Max(0, WinH - Foot - Base - (named.W) - h - 5 + (1 - tipOn.X) * 5)); bubble.Opacity = Ui.Clamp(tipOn.X, 0, 1); return moving;
        }

        // ---- drawing
        static readonly Dictionary<uint, Brush> paint = new Dictionary<uint, Brush>();
        static Brush P(double a, byte r, byte g, byte b) { byte q = (byte)(Ui.Clamp(a, 0, 1) * 31 + 0.5); uint k = (uint)(q << 24 | r << 16 | g << 8 | b); Brush x; if (!paint.TryGetValue(k, out x)) { if (paint.Count > 200) paint.Clear(); paint[k] = x = Ui.B((byte)(q * 255 / 31), r, g, b); } return x; }
        static Pen Edge() { var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) }; g.GradientStops.Add(new GradientStop(Color.FromArgb(105, 255, 255, 255), 0)); g.GradientStops.Add(new GradientStop(Color.FromArgb(48, 255, 255, 255), 0.35)); g.GradientStops.Add(new GradientStop(Color.FromArgb(38, 255, 255, 255), 1)); var p = new Pen(g, 1); p.Freeze(); return p; }
        static readonly Pen edge = Edge(), dark1 = Dark(46), dark2 = Dark(20); static Pen Dark(byte a) { var p = new Pen(Ui.B(a, 0, 0, 0), 1); p.Freeze(); return p; }
        static readonly Brush sheen = Sheen(), fake = Ui.B(170, 22, 24, 32), line = SepLine();
        static Brush Sheen() { var g = new LinearGradientBrush(Color.FromArgb(22, 255, 255, 255), Color.FromArgb(3, 255, 255, 255), 90); g.Freeze(); return g; }
        static Brush SepLine() { var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) }; g.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 0)); g.GradientStops.Add(new GradientStop(Color.FromArgb(100, 255, 255, 255), 0.25)); g.GradientStops.Add(new GradientStop(Color.FromArgb(100, 255, 255, 255), 0.75)); g.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 1)); g.Freeze(); return g; }
        void Back(RECT r, double grown)   // r: the plate inside this window, in real pixels, so the edge sits exactly on it
        {
            double hit = grown > 0.05 ? Math.Ceiling(S * grown) : 0; if (r.Same(drawn) && hit == lastHit) return; drawn = r; lastHit = hit; double q = M.Scale, u = 1 / q; var b = new Rect(r.L / q, r.T / q, r.W / q, r.H / q);
            using (DrawingContext c = skin.Back.RenderOpen())
            {
                c.DrawRectangle(Ui.Clear, null, new Rect(b.X - 8, b.Y - hit, b.Width + 16, Math.Max(1, WinH - b.Y + hit)));   // down to the edge of the screen, and between grown icons: all of it is the dock
                if (bare) return; Rect o = b; o.Inflate(1.5, 1.5); c.DrawRoundedRectangle(null, dark2, o, 9.5, 9.5); o = b; o.Inflate(0.5, 0.5); c.DrawRoundedRectangle(null, dark1, o, 8.5, 8.5);
                if (App.Preview) c.DrawRoundedRectangle(fake, null, b, 8, 8); o = b; o.Inflate(-0.5 * u, -0.5 * u); if (Config.Now.Theme.Skin == "" || App.Preview) c.DrawRoundedRectangle(sheen, edge, o, 7.5, 7.5);
            }
        }
        readonly string look = Feel.Mark; void Marks(double floor)
        {
            using (DrawingContext c = skin.Marks.RenderOpen()) foreach (DockItem d in items)
                {
                    double g = Ui.Clamp(d.Grow.X, 0, 1); if (d.Sep) { c.PushOpacity(g); c.DrawRectangle(line, null, new Rect(Snap(d.X), floor - S * 0.86, 1 / M.Scale, S * 0.72)); c.Pop(); continue; }
                    double on = d.On.X * g; if (on < 0.02) continue; if (look != "halo") { Feel.Draw(c, look, hov.X == 0 && d.Off.X == 0 ? Snap(d.X) : d.X, floor, S, Math.Min(1, on), d.Act.X, d.Num.X, accent, P); continue; } double act = Ui.Clamp(d.Act.X, 0, 1.2), wd = 4 + 11 * act, all = wd, y = floor + 4.5, h = 4; int n = 0; for (int i = 0; i < 2; i++) { double e = Ui.Clamp(d.Num.X - i, 0, 1); if (e > 0.02) { all += 7 * e; n++; } }
                    double t = Ui.Clamp(act, 0, 1); byte cr = (byte)(255 + (accent.R - 255) * t), cg = (byte)(255 + (accent.G - 255) * t), cb = (byte)(255 + (accent.B - 255) * t); double x = d.X - all / 2; if (hov.X == 0 && d.Off.X == 0) x = Snap(x);
                    c.DrawRoundedRectangle(P((0.62 + 0.36 * t) * on, cr, cg, cb), null, new Rect(x, y, wd, h), 2, 2); x += wd; for (int i = 0; i < n; i++) { double e = Ui.Clamp(d.Num.X - i, 0, 1); c.DrawEllipse(P(0.62 * on * e, 255, 255, 255), null, new Point(x + 7 * e - 2, y + 2), 2 * e, 2 * e); x += 7 * e; }
                }
        }

        // ---- windows
        // Out of sight, but still drawn. A truly hidden window loses its picture, and then the glass would come back a moment before the icons do.
        void Cloak(bool on) { N.Attr(H, 13, on ? 1 : 0); N.Attr(plate.H, 13, on ? 1 : 0); }
        void Fit(double L, double R, double grown)
        {
            int W = Px(Len), H0 = Px(WinH), pt = H0 - Px(Foot) - Px(PlateH), pl = Px(L), pr = Px(R); if (hov.X == 0 && ((pr - pl) & 1) != (W & 1)) pr++; var inside = new RECT(pl, pt, pr, pt + Px(PlateH));
            bool hide = slide.X >= 0.999 && !shown; if (!hide) Back(inside, grown); if (App.Preview || H == IntPtr.Zero) return;
            if (hide) { if (!hidden) { hidden = true; Cloak(true); } return; }
            int drop = Math.Max(-Px(4), (int)Math.Round(slide.X * Px(PlateH + Foot + 6))), x = Here - W / 2, y = M.Full.B - H0 + drop;
            RECT self = new RECT(x, y, x + W, y + H0), back = new RECT(x + pl, y + pt, x + pr, y + inside.B); if (turned) { int l = M.Full.L - drop, t = Here - W / 2; self = new RECT(l, t, l + H0, t + W); back = new RECT(l + H0 - inside.B, t + pl, l + H0 - pt, t + pr); } RECT was = N.Rect(H);
            if (hidden || !placed)
            {
                placed = true; Place(self); plate.Place(back); if (hidden) { hidden = false; Cloak(false); }
                N.SetWindowPos(H, new IntPtr(-1), 0, 0, 0, 0, N.NOSIZE | N.NOMOVE | N.NOACTIVATE); N.SetWindowPos(plate.H, H, 0, 0, 0, 0, N.NOSIZE | N.NOMOVE | N.NOACTIVATE);   // both on top, the plate right below the icons
            }
            else if ((slide.X != 0 || was.L != self.L || was.T != self.T) && was.W == self.W && was.H == self.H)   // sliding: move both in one go, so the plate never lags behind its icons
            {
                if (was.Same(self) && N.Rect(plate.H).Same(back)) return; IntPtr d = BeginDeferWindowPos(2); const uint f = N.NOACTIVATE | N.NOZORDER;
                if (d != IntPtr.Zero) d = DeferWindowPos(d, H, IntPtr.Zero, self.L, self.T, self.W, self.H, f | N.NOSIZE); if (d != IntPtr.Zero) d = DeferWindowPos(d, plate.H, IntPtr.Zero, back.L, back.T, back.W, back.H, f);
                if (d == IntPtr.Zero || !EndDeferWindowPos(d)) { Place(self); plate.Place(back); }
            }
            else { Place(self); plate.Place(back); }   // Place does nothing when the place is the same
        }
        public RECT Zone { get { int cx = Mid(M), w = Px(wide + Side * 2) / 2; if (turned) return new RECT(M.Full.L, cx - w, M.Full.L + Px(PlateH + Foot), cx + w); if (bare) cx += Px(Aside); return new RECT(cx - w, M.Full.B - Px(PlateH + Foot), cx + w, M.Full.B); } }
        void Reveal(bool want)
        {
            if (want == shown) return; shown = want; if (!shown) { mouse = -1; over = null; } Run();
        }
        public void Watch(POINT p, bool fullscreen)   // decides whether the dock is in view
        {
            if (mouse >= 0 && pressed == null && H != IntPtr.Zero && !N.Rect(H).Has(p.X, p.Y)) Away();   // in case Windows never told us that the pointer left
            Strip(!Config.Now.DockAutoHide && !bare && !Taskbar.Wanted); bool want = (Peek || !fullscreen) && !Taskbar.Wanted;
            if (want && Config.Now.DockAutoHide && !Peek && dragged == null)
            {
                RECT z = Zone; bool edgeHit = p.Y >= M.Full.B - 2 && p.Y <= M.Full.B && p.X >= z.L - 60 && p.X < z.R + 60, inside = shown && p.Y >= z.T - Px(mouse >= 0 ? S * (Zoom - 1) + 10 : 10) && p.X >= z.L - Px(28) && p.X < z.R + Px(28) && p.Y <= M.Full.B; if (turned) { edgeHit = p.X >= M.Full.L && p.X <= M.Full.L + 2 && p.Y >= z.T - 60 && p.Y < z.B + 60; inside = shown && p.X >= M.Full.L && p.X <= z.R + Px(mouse >= 0 ? S * (Zoom - 1) + 10 : 10) && p.Y >= z.T - Px(28) && p.Y < z.B + Px(28); }
                if (edgeHit || inside || pressed != null || Menu || DockPeek.Open(this) || DateTime.Now < until) left = DateTime.Now;
                want = (DateTime.Now - left).TotalMilliseconds < 450;
            }
            Reveal(want);
        }
        // A dock that is always there keeps its strip of the screen free, so that a maximised window stops beside it.
        int strip; uint note; void Strip(bool want)
        {
            if (App.Preview || H == IntPtr.Zero) return; int w = want ? Px(PlateH + Foot + 4) : 0; if (w == strip) return; if (note == 0) note = N.RegisterWindowMessage("HaloDock");
            var d = new N.APPBARDATA { cb = Marshal.SizeOf(typeof(N.APPBARDATA)), hWnd = H, msg = note, edge = turned ? 0u : 3u }; if (w == 0) { strip = 0; N.SHAppBarMessage(1, ref d); App.Tiler.Soon(); return; }
            if (strip == 0) N.SHAppBarMessage(0, ref d); strip = w; d.rc = turned ? new RECT(M.Full.L, M.Full.T, M.Full.L + w, M.Full.B) : new RECT(M.Full.L, M.Full.B - w, M.Full.R, M.Full.B); N.SHAppBarMessage(2, ref d); if (turned) d.rc.R = d.rc.L + w; else d.rc.T = d.rc.B - w; N.SHAppBarMessage(3, ref d); App.Tiler.Soon();
        }
        protected override void OnClosing(System.ComponentModel.CancelEventArgs e) { Strip(false); base.OnClosing(e); }
        static bool Hits(RECT a, RECT b) { return a.L < b.R - 8 && a.R > b.L + 8 && a.T < b.B - 8 && a.B > b.T + 8; }
        protected override void OnClosed(EventArgs e) { live.Remove(this); App.Tiler.Changed -= Rebuild; App.Tiler.FocusChanged -= Dots; Pulse.Tick -= Frame; running = true; if (!App.Preview) plate.Close(); base.OnClosed(e); }
    }
}

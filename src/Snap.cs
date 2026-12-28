using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

// Free windows: they stay where you put them. While you drag one, light trails behind it; at the edges of the screen, or on the board
// that comes down at the top, it gets a place. Places are parts of the screen (0 to 1), so they work on every monitor.
namespace Halo
{
    public static class SnapMath
    {
        public static readonly Rect Whole = new Rect(0, 0, 1, 1); const double T = 1 / 3.0;
        static readonly Rect[][] wide = {
            new[] { new Rect(0, 0, 0.5, 1), new Rect(0.5, 0, 0.5, 1) }, new[] { new Rect(0, 0, 2 * T, 1), new Rect(2 * T, 0, T, 1) }, new[] { new Rect(0, 0, T, 1), new Rect(T, 0, T, 1), new Rect(2 * T, 0, T, 1) },
            new[] { new Rect(0, 0, 0.5, 1), new Rect(0.5, 0, 0.5, 0.5), new Rect(0.5, 0.5, 0.5, 0.5) }, new[] { new Rect(0, 0, 0.5, 0.5), new Rect(0.5, 0, 0.5, 0.5), new Rect(0, 0.5, 0.5, 0.5), new Rect(0.5, 0.5, 0.5, 0.5) }, new[] { new Rect(0, 0, 0.25, 1), new Rect(0.25, 0, 0.5, 1), new Rect(0.75, 0, 0.25, 1) } };
        public static Rect[][] Layouts(bool portrait) { return portrait ? wide.Select(l => l.Select(r => new Rect(r.Y, r.X, r.Height, r.Width)).ToArray()).ToArray() : wide; }
        // Neighbours share their dividing line exactly, whatever the screen measures.
        public static RECT Cell(RECT a, Rect f, int gap)
        {
            Func<double, double, int, int> at = (v, len, o) => o + (int)Math.Round(v * len); int l = at(f.X, a.W, a.L), r = at(f.X + f.Width, a.W, a.L), t = at(f.Y, a.H, a.T), b = at(f.Y + f.Height, a.H, a.T), h = gap / 2, g = gap - h;
            return new RECT(l + (l > a.L ? h : 0), t + (t > a.T ? h : 0), r - (r < a.R ? g : 0), b - (b < a.B ? g : 0));
        }
        // What the edge under the pointer offers. The zone you are in holds on a little, so it never flickers.
        public static Rect? Edge(RECT full, POINT p, double scale, Rect? was)
        {
            int e = (int)(6 * scale), hold = (int)(26 * scale); bool wl = was.HasValue && was.Value.X == 0 && was.Value.Width == 0.5, wr = was.HasValue && was.Value.X == 0.5; bool left = p.X <= full.L + (wl ? hold : e), right = p.X >= full.R - 1 - (wr ? hold : e);
            if (left || right) { double x = left ? 0 : 0.5, y = (p.Y - full.T) / (double)Math.Max(1, full.H), c = was.HasValue && was.Value.Height == 0.5 ? 0.25 : 0.2; return y < c ? new Rect(x, 0, 0.5, 0.5) : y > 1 - c ? new Rect(x, 0.5, 0.5, 0.5) : new Rect(x, 0, 0.5, 1); }
            return p.Y <= full.T + (was == Whole ? hold / 2 : e / 2) ? Whole : (Rect?)null;
        }
        // One window of a layout was resized from "was" to "now". Every window that lies along a moved edge gets the same new edge, on both sides of the line,
        // and also those further along that line which touch one of them. Never smaller than the least size.
        public static List<RECT> Follow(RECT was, RECT now, IList<RECT> all, int near, int leastW, int leastH)
        {
            var o = all.ToList(); for (int side = 0; side < 4; side++)
            {
                bool x = side % 2 == 0; Func<RECT, int, int> e = (r, s) => s == 0 ? r.L : s == 1 ? r.T : s == 2 ? r.R : r.B; int line = e(was, side), to = e(now, side); if (Math.Abs(to - line) < 1) continue; int lo = x ? was.T : was.L, hi = x ? was.B : was.R; var hit = new int[all.Count]; bool more = true;
                while (more) { more = false; for (int i = 0; i < all.Count; i++) { if (hit[i] != 0) continue; RECT r = all[i]; int a = x ? r.T : r.L, b = x ? r.B : r.R; if (Math.Min(b, hi) - Math.Max(a, lo) < 8) continue; int first = x ? r.L : r.T, second = x ? r.R : r.B; hit[i] = Math.Abs(first - line) <= near ? 1 : Math.Abs(second - line) <= near ? 2 : 0; if (hit[i] == 0) continue; lo = Math.Min(lo, a); hi = Math.Max(hi, b); more = true; } }
                for (int i = 0; i < all.Count; i++) { if (hit[i] == 0) continue; RECT r = o[i]; int d = to - line; if (x) { if (hit[i] == 1) r.L = Math.Min(all[i].L + d, r.R - leastW); else r.R = Math.Max(all[i].R + d, r.L + leastW); } else { if (hit[i] == 1) r.T = Math.Min(all[i].T + d, r.B - leastH); else r.B = Math.Max(all[i].B + d, r.T + leastH); } o[i] = r; }
            }
            return o;
        }
        // How far a dropped window still has to move to close up to the screen's edges or to another window. 0 = it stays.
        public static void Stick(RECT f, IList<RECT> others, RECT area, int near, out int dx, out int dy)
        {
            int bx = near + 1, by = near + 1, mx = 0, my = 0; Action<int> h = d => { if (Math.Abs(d) < bx) { bx = Math.Abs(d); mx = d; } }, v = d => { if (Math.Abs(d) < by) { by = Math.Abs(d); my = d; } }; h(area.L - f.L); h(area.R - f.R); v(area.T - f.T); v(area.B - f.B);
            foreach (RECT o in others)
            {
                bool besideY = f.T < o.B + near && f.B > o.T - near, besideX = f.L < o.R + near && f.R > o.L - near; if (besideY) { h(o.R - f.L); h(o.L - f.R); } if (besideX) { v(o.B - f.T); v(o.T - f.B); }
                if (besideY && (Math.Abs(o.R - f.L) <= near || Math.Abs(o.L - f.R) <= near)) { v(o.T - f.T); v(o.B - f.B); } if (besideX && (Math.Abs(o.B - f.T) <= near || Math.Abs(o.T - f.B) <= near)) { h(o.L - f.L); h(o.R - f.R); }   // side by side: also line up
            }
            dx = mx; dy = my;
        }
        // Win + arrow keys. 0 left, 1 up, 2 right, 3 down. "free" puts it back, "min" minimises.
        public static string Next(Rect? z, bool max, int d, out Rect to)
        {
            to = Whole; bool half = z.HasValue && !max && z.Value.Width == 0.5 && (z.Value.X == 0 || z.Value.X == 0.5), tall = half && z.Value.Height == 1, up = half && z.Value.Height == 0.5 && z.Value.Y == 0; double x = half ? z.Value.X : 0;
            if (d == 0 || d == 2) { double w = d == 0 ? 0 : 0.5; if (half && x == w) return tall ? "" : Same(w, out to); to = half ? new Rect(w, z.Value.Y, 0.5, z.Value.Height) : new Rect(w, 0, 0.5, 1); return "zone"; }
            if (d == 1) { if (max) return ""; if (!half || up) return "max"; to = tall ? new Rect(x, 0, 0.5, 0.5) : new Rect(x, 0, 0.5, 1); return "zone"; }
            if (max) return "free"; if (!half) return z.HasValue ? "free" : "min"; if (!tall && !up) return "min"; to = tall ? new Rect(x, 0.5, 0.5, 0.5) : new Rect(x, 0, 0.5, 1); return "zone";
        }
        static string Same(double x, out Rect to) { to = new Rect(x, 0, 0.5, 1); return "zone"; }
    }

    // Windows shows its own snap preview and bar while dragging. They step aside while Halo runs; your setting itself is never changed.
    static class WindowsSnap
    {
        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")] static extern bool Set(uint a, uint w, IntPtr v, uint f);
        static bool off; static bool Saved(string n) { using (var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop")) return k == null || Convert.ToString(k.GetValue(n, "1")) != "0"; }
        // Only the docking at the edges: the rest stays on, or a maximised window could not be dragged loose.
        public static void Off() { if (App.Preview || off) return; off = true; Set(0x83, Saved("WindowArrangementActive") ? 1u : 0, IntPtr.Zero, 0); if (!Set(0x91, 0, IntPtr.Zero, 0)) Log.Write("Windows' own snapping could not be paused"); }
        public static void Back() { off = false; Set(0x83, Saved("WindowArrangementActive") ? 1u : 0, IntPtr.Zero, 0); Set(0x91, Saved("DockMoving") ? 1u : 0, IntPtr.Zero, 0); }   // also called by the guard after a crash
    }

    // The light behind a dragged window: two panes that follow on springs, so they stretch out when you move fast and slip under it when you stop.
    // Windows draws them; moving them costs next to nothing. Runs on the mover thread, inside its lock.
    static class DragTrail
    {
        class Ghost { public IntPtr H; public readonly TileSpring X = new TileSpring(), Y = new TileSpring(), W = new TileSpring(), T = new TileSpring(); public double Speed, Top; public byte Alpha; public RECT Last; }
        static readonly Ghost[] ghosts = { new Ghost { Speed = 30, Top = 36 }, new Ghost { Speed = 17, Top = 22 } }; static IntPtr on; static bool live; static double rest, left;
        public static void Create() { foreach (Ghost g in ghosts) if (g.H == IntPtr.Zero) g.H = DropPreview.Make(false); foreach (Ghost g in ghosts) DropPreview.Paint(g.H, 255, 1); }
        public static void Start(IntPtr h) { if (ghosts[0].H == IntPtr.Zero) return; RECT r = N.Frame(h); on = h; live = true; rest = left = 0; foreach (Ghost g in ghosts) { g.X.Jump(r.L); g.Y.Jump(r.T); g.W.Jump(r.W); g.T.Jump(r.H); } }
        public static void End() { live = false; left = 0; }
        public static byte Shine(double far, double top) { double v = (far - 5) / 90; return (byte)(top * (v < 0 ? 0 : v > 1 ? 1 : v * (2 - v))); }
        public static bool Step(double dt)
        {
            if (on == IntPtr.Zero) return false; if (!live) left += dt; if (!N.IsWindow(on) || left > 1.2) { Clear(); return false; } RECT r = N.Frame(on); bool any = false;
            foreach (Ghost g in ghosts)
            {
                g.X.Goal = r.L; g.Y.Goal = r.T; g.W.Goal = r.W; g.T.Goal = r.H; g.X.Step(dt, g.Speed); g.Y.Step(dt, g.Speed); g.W.Step(dt, g.Speed * 1.4); g.T.Step(dt, g.Speed * 1.4); double dx = g.X.Pos - r.L, dy = g.Y.Pos - r.T, far = Math.Sqrt(dx * dx + dy * dy); byte a = Shine(far, g.Top); if (far > 0.6) any = true;
                var q = new RECT((int)Math.Round(g.X.Pos), (int)Math.Round(g.Y.Pos), 0, 0); q.R = q.L + Math.Max(1, (int)Math.Round(g.W.Pos)); q.B = q.T + Math.Max(1, (int)Math.Round(g.T.Pos)); if (a > 0 && (!q.Same(g.Last) || g.Alpha == 0)) N.SetWindowPos(g.H, g.Alpha == 0 ? on : IntPtr.Zero, q.L, q.T, q.W, q.H, N.NOACTIVATE | N.ASYNC | (g.Alpha == 0 ? 0x40u : N.NOZORDER)); if (a != g.Alpha) DropPreview.Layer(g.H, a); g.Last = q; g.Alpha = a;
            }
            rest = any ? 0 : rest + dt; if (!live && rest > 0.05) { Clear(); return false; } return true;
        }
        static void Clear() { on = IntPtr.Zero; live = false; foreach (Ghost g in ghosts) { if (g.Alpha != 0) DropPreview.Layer(g.H, 0); g.Alpha = 0; N.SetWindowPos(g.H, IntPtr.Zero, 0, 0, 0, 0, N.NOSIZE | N.NOMOVE | N.NOZORDER | N.NOACTIVATE | N.ASYNC | 0x80); } }
    }

    // A row of little screens. The light glides from place to place, the screen you are on rises, and they arrive one after another.
    class SnapBoard : FrameworkElement
    {
        class Bouncy { public Spring S; public double Goal; public double Pos { get { return S.X; } } public double Vel { get { return S.V; } } public void Jump(double p) { S = new Spring(p); Goal = p; } public void Step(double dt, double w) { S.Go(Goal, w * 0.78, 0.62, dt, 0.001); } }   // goes a little past its goal and back
        class Tile { public Rect Box; public Rect[] Zones; public readonly Bouncy Lift = new Bouncy(), In = new Bouncy(); }
        readonly List<Tile> tiles = new List<Tile>(); readonly Bouncy l = new Bouncy(), t = new Bouncy(), r = new Bouncy(), b = new Bouncy(); readonly TileSpring a = new TileSpring(); int tile = -1, zone = -1; double age; bool running; long last; public Action<Rect> Pick; public const double Pad = 14, Gap = 12;
        static readonly Brush screen = Ui.B(30, 255, 255, 255), part = Ui.B(52, 255, 255, 255), near = Ui.B(78, 255, 255, 255); static readonly Pen rim = Line(Ui.B(36, 255, 255, 255)); static Pen Line(Brush x) { var p = new Pen(x, 1); p.Freeze(); return p; }
        public SnapBoard(bool portrait, int perRow)
        {
            double w = portrait ? 58 : 108, h = portrait ? 96 : 66, x = Pad, y = Pad; int n = 0; foreach (Rect[] z in SnapMath.Layouts(portrait)) { if (n > 0 && n % perRow == 0) { x = Pad; y += h + Gap; } tiles.Add(new Tile { Box = new Rect(x, y, w, h), Zones = z }); x += w + Gap; n++; }
            Width = tiles.Max(k => k.Box.Right) + Pad; Height = tiles.Max(k => k.Box.Bottom) + Pad; foreach (Tile k in tiles) { k.In.Jump(1); } Unloaded += delegate { Stop(); };
        }
        public Rect? Zone { get { return tile < 0 ? (Rect?)null : tiles[tile].Zones[zone]; } }
        static Rect In(Rect box, Rect f) { double m = 4, g = 1.5; var i = new Rect(box.X + m, box.Y + m, box.Width - 2 * m, box.Height - 2 * m); return new Rect(i.X + f.X * i.Width + g, i.Y + f.Y * i.Height + g, Math.Max(1, f.Width * i.Width - 2 * g), Math.Max(1, f.Height * i.Height - 2 * g)); }
        public void Enter() { age = 0; tile = zone = -1; a.Jump(0); foreach (Tile k in tiles) { k.In.Jump(0); k.Lift.Jump(0); } if (Config.Now.AnimationMs == 0) foreach (Tile k in tiles) k.In.Jump(1); Run(); }
        // Between two places the nearest counts, so there are no dead spots inside a screen.
        public Rect? Hover(Point p)
        {
            int ti = -1, zi = -1; double best = 1e9; for (int i = 0; i < tiles.Count; i++) { Rect x = tiles[i].Box; x.Inflate(Gap / 2, Gap / 2); if (!x.Contains(p)) continue; for (int j = 0; j < tiles[i].Zones.Length; j++) { Rect q = In(tiles[i].Box, tiles[i].Zones[j]); double dx = Math.Max(0, Math.Max(q.Left - p.X, p.X - q.Right)), dy = Math.Max(0, Math.Max(q.Top - p.Y, p.Y - q.Bottom)), d = dx * dx + dy * dy; if (d < best) { best = d; ti = i; zi = j; } } }
            if (ti == tile && zi == zone) return Zone; tile = ti; zone = zi; if (ti >= 0) { Rect q = In(tiles[ti].Box, tiles[ti].Zones[zi]); if (a.Pos < 0.05) { l.Jump(q.Left + q.Width * 0.2); r.Jump(q.Right - q.Width * 0.2); t.Jump(q.Top + q.Height * 0.2); b.Jump(q.Bottom - q.Height * 0.2); } l.Goal = q.Left; t.Goal = q.Top; r.Goal = q.Right; b.Goal = q.Bottom; }
            a.Goal = ti >= 0 ? 1 : 0; for (int i = 0; i < tiles.Count; i++) tiles[i].Lift.Goal = i == ti ? 1 : 0; Run(); return Zone;
        }
        void Run() { if (App.Preview) { Settle(); return; } if (running) return; running = true; last = Stopwatch.GetTimestamp(); Pulse.Tick += Frame; }
        void Stop() { if (!running) return; running = false; Pulse.Tick -= Frame; }
        void Settle() { for (int i = 0; i < 120; i++) Step(0.016); InvalidateVisual(); }
        void Frame(object s, EventArgs e) { long n = Stopwatch.GetTimestamp(); double dt = Math.Min(0.034, (n - last) / (double)Stopwatch.Frequency); if (dt < 0.0075) return; last = n; bool more = Step(dt); InvalidateVisual(); if (!more) Stop(); }
        internal bool Step(double dt)
        {
            age += dt; double k = Config.Now.AnimationMs == 0 ? 400 : 190.0 / Math.Max(60, Config.Now.AnimationMs); bool more = false; for (int i = 0; i < tiles.Count; i++) { Tile x = tiles[i]; if (age > i * 0.022) x.In.Goal = 1; x.In.Step(dt, 26 * k); x.Lift.Step(dt, 30 * k); more |= x.In.Goal != 1 || !Near(x.In) || !Near(x.Lift); }
            foreach (Bouncy s in new[] { l, t, r, b }) { s.Step(dt, 38 * k); more |= Math.Abs(s.Pos - s.Goal) > 0.05 || Math.Abs(s.Vel) > 1; } a.Step(dt, 34 * k); return more | !Near(a);
        }
        static bool Near(Bouncy s) { return Math.Abs(s.Pos - s.Goal) < 0.008 && Math.Abs(s.Vel) < 0.12; }
        static bool Near(TileSpring s) { return Math.Abs(s.Pos - s.Goal) < 0.003 && Math.Abs(s.Vel) < 0.05; }
        protected override void OnRender(DrawingContext d)
        {
            d.DrawRectangle(Ui.Clear, null, new Rect(0, 0, ActualWidth, ActualHeight)); Color c = Ui.Accent; for (int i = 0; i < tiles.Count; i++)
            {
                Tile x = tiles[i]; double v = Ui.Clamp(x.In.Pos, 0, 1); if (v <= 0.001) continue; double z = (0.7 + 0.3 * Math.Max(0, x.In.Pos)) * (1 + 0.09 * x.Lift.Pos), up = Ui.Clamp(x.Lift.Pos, 0, 1); var m = new Point(x.Box.X + x.Box.Width / 2, x.Box.Y + x.Box.Height / 2); bool fades = v < 0.995; if (fades) d.PushOpacity(v); d.PushTransform(new TranslateTransform(0, -16 * (1 - x.In.Pos))); d.PushTransform(new ScaleTransform(z, z, m.X, m.Y)); if (up > 0.02) for (int g = 0; g < 4; g++) { Rect q = x.Box; q.Inflate(1.5 + g * 2, 1.5 + g * 2); d.DrawRoundedRectangle(null, Glow(g, up, c), q, 11 + g * 2, 11 + g * 2); } d.DrawRoundedRectangle(screen, up > 0.02 ? Ring(up) : rim, x.Box, 10, 10);
                foreach (Rect f in x.Zones) d.DrawRoundedRectangle(i == tile ? near : part, null, In(x.Box, f), 4, 4); if (i == tile && a.Pos > 0.01) Light(d, c); d.Pop(); d.Pop(); if (fades) d.Pop();
            }
            if (tile < 0 && a.Pos > 0.01) Light(d, c);
        }
        void Light(DrawingContext d, Color c)
        {
            double o = Ui.Clamp(a.Pos, 0, 1); var q = new Rect(new Point(Math.Min(l.Pos, r.Pos), Math.Min(t.Pos, b.Pos)), new Point(Math.Max(l.Pos, r.Pos), Math.Max(t.Pos, b.Pos))); for (int i = 4; i > 0; i--) { var g = q; g.Inflate(i * 1.8, i * 1.8); d.DrawRoundedRectangle(Ui.B((byte)(26 * o), c.R, c.G, c.B), null, g, 5 + i * 1.6, 5 + i * 1.6); }
            var f = new LinearGradientBrush(Color.FromArgb((byte)(255 * o), 255, 255, 255), Color.FromArgb((byte)(215 * o), c.R, c.G, c.B), 60); d.DrawRoundedRectangle(f, null, q, 5, 5); if (q.Width > 14 && q.Height > 12) { d.DrawRectangle(Ui.B((byte)(70 * o), 10, 14, 26), null, new Rect(q.X + 4, q.Y + 6.4, q.Width - 8, 0.8)); d.DrawEllipse(Ui.B((byte)(120 * o), 10, 14, 26), null, new Point(q.X + 5, q.Y + 3.8), 1.1, 1.1); }   // a little window
        }
        // Pens are kept: sixteen steps of brightness are enough, and making new ones for every picture costs time while you drag.
        static readonly Pen[] rings = new Pen[17], glows = new Pen[68]; static Color glowOf;
        static Pen Glow(int g, double up, Color c) { if (c != glowOf) { glowOf = c; Array.Clear(glows, 0, glows.Length); } int n = (int)Math.Round(up * 16), i = g * 17 + n; return glows[i] ?? (glows[i] = Thick(Ui.B((byte)((40 - g * 9) * n / 16.0), c.R, c.G, c.B), 2.4)); } static Pen Thick(Brush b, double w) { var p = new Pen(b, w); p.Freeze(); return p; }
        static Pen Ring(double up) { int n = (int)Math.Round(up * 16); return rings[n] ?? (rings[n] = MakeRing(n / 16.0)); }
        static Pen MakeRing(double o)   // Halo's ring: white, blue, peach
        {
            var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) }; g.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(235 * o), 255, 255, 255), 0)); g.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(130 * o), 168, 196, 255), 0.5)); g.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(220 * o), 255, 178, 140), 1)); g.Freeze(); return Thick(g, 1.4);
        }
        protected override void OnMouseMove(MouseEventArgs e) { if (Pick != null) Hover(e.GetPosition(this)); } protected override void OnMouseLeave(MouseEventArgs e) { if (Pick != null) Hover(new Point(-99, -99)); }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (Pick == null) return; Rect? z = Hover(e.GetPosition(this)); if (z.HasValue) { e.Handled = true; Pick(z.Value); } }
    }

    // The board that comes down from the bar while you drag a window towards the top.
    class SnapDrop : GlassWindow
    {
        readonly SnapBoard board; readonly TileSpring y = new TileSpring(); RECT at; bool moving, gone, up; long last;
        public SnapDrop(Mon m) : base(m) { ClickThrough = true; Blur = false;   // no frosted glass here: with a see-through window moving under it, Windows would blur it again for every picture
             board = new SnapBoard(m.Full.W < m.Full.H, 6); uint tone = Themes.Shade(0xFF1C1614); var g = new System.Windows.Controls.Grid { Background = Ui.B(242, (byte)(tone & 255), (byte)(tone >> 8 & 255), (byte)(tone >> 16 & 255)) }; g.Children.Add(board); g.Children.Add(new System.Windows.Controls.Border { BorderBrush = Ui.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), IsHitTestVisible = false }); Content = g; }
        public RECT Box { get { return at; } }
        public void Open(RECT work) { int w = Px(board.Width), h = Px(board.Height), x = (work.L + work.R - w) / 2, t = work.T + Px(10); at = new RECT(x, t, x + w, t + h); if (up && !gone) return; bool again = up; gone = false; up = true; if (!again) { Alpha = 0; y.Jump(-Px(26)); } y.Goal = 0; Put(); if (!again) { board.Enter(); if (!IsVisible) Show(); Put(); } Fade(Alpha / 255.0, 1, 130, null); Run(); }
        public Rect? Hover(POINT p) { return gone ? null : board.Hover(new Point((p.X - at.L) / M.Scale, (p.Y - at.T) / M.Scale)); }
        public void Warm() { Alpha = 0; int w = Px(board.Width), h = Px(board.Height); Away(w, h); Show(); Away(w, h); } void Away(int w, int h) { Place(new RECT(-30000, -30000, -30000 + w, -30000 + h)); }
        public void Shut() { if (gone || !up) return; gone = true; y.Goal = -Px(18); Run(); Fade(Alpha / 255.0, 0, 120, delegate { if (gone) { Halt(); up = false; Away(at.W, at.H); } }); }
        void Put() { int d = (int)Math.Round(y.Pos); Place(new RECT(at.L, at.T + d, at.R, at.B + d)); }
        void Run() { if (moving) return; moving = true; last = Stopwatch.GetTimestamp(); Pulse.Tick += Frame; } void Halt() { if (!moving) return; moving = false; Pulse.Tick -= Frame; }
        void Frame(object s, EventArgs e) { long n = Stopwatch.GetTimestamp(); y.Step(Math.Min(0.034, (n - last) / (double)Stopwatch.Frequency), 34); last = n; if (y.Near(34)) { y.Jump(y.Goal); Put(); Halt(); return; } Put(); }
        public override void Keep() { } protected override void OnClosed(EventArgs e) { Halt(); base.OnClosed(e); }
    }

    // One drag of a free window: which place would it get right now?
    class SnapDrag
    {
        static readonly Dictionary<string, SnapDrop> boards = new Dictionary<string, SnapDrop>(); SnapDrop open; IntPtr mon; bool full; public Rect? Zone; public Mon M; System.Windows.Threading.DispatcherTimer aim; RECT goal;
        public static void Warm(IEnumerable<Mon> all) { try { foreach (Mon m in all) if (!boards.ContainsKey(m.Name)) { var b = new SnapDrop(m); boards[m.Name] = b; b.Warm(); } } catch (Exception e) { Log.Write("drag board: " + e.Message); } }
        public static void Forget() { foreach (SnapDrop b in boards.Values) b.Close(); boards.Clear(); }
        public void Move(POINT p, Mon m, RECT work, Func<Mon, bool> busy, Func<Rect, RECT> cell)
        {
            if (mon != m.Handle) { mon = m.Handle; full = busy(m); if (open != null) { open.Shut(); open = null; } } Rect? z = null; if (!full)
            {
                double k = m.Scale; int mid = (work.L + work.R) / 2; if (open == null && p.Y < work.T + 44 * k && Math.Abs(p.X - mid) < Math.Max(work.W * 0.3, 260 * k)) { if (!boards.TryGetValue(m.Name, out open) || open.M.Scale != m.Scale || open.M.Full.W != m.Full.W) { if (open != null) open.Close(); boards[m.Name] = open = new SnapDrop(m); } open.Open(work); }
                else if (open != null && (p.Y > open.Box.B + 80 * k || p.X < open.Box.L - 160 * k || p.X > open.Box.R + 160 * k)) { open.Shut(); open = null; } if (open != null) z = open.Hover(p); if (z == null) z = SnapMath.Edge(m.Full, p, k, M == m ? Zone : null);
            }
            if (z == Zone && M == m) return; Zone = z; M = m; if (aim != null) aim.Stop(); if (!z.HasValue) { Mover.NoPreview(); return; } RECT to = cell(z.Value); if (open == null || Config.Now.AnimationMs == 0) { Mover.Preview(to); return; }
            // On the board the large example comes when you rest on a place, not for every place that you only pass: each new size is much work for Windows. Letting go takes the place at once.
            if (aim == null) { aim = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(85) }; aim.Tick += delegate { aim.Stop(); Mover.Preview(goal); }; } goal = to; aim.Start();
        }
        public void End() { if (aim != null) aim.Stop(); if (open != null) { open.Shut(); open = null; } }
    }

    static class SnapTest
    {
        class Dial : FrameworkElement { public static readonly DependencyProperty VProperty = DependencyProperty.Register("V", typeof(double), typeof(Dial), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender)); public int Drawn; protected override void OnRender(DrawingContext d) { Drawn++; d.DrawRectangle(Brushes.Gray, null, new Rect(0, 0, 2 + (double)GetValue(VProperty) % 3, 4)); } }
        // How many pictures a second does a plain animation get, and one that asks for the screen's own rate? A tiny click-through window, two seconds.
        public static void Rate(string file)
        {
            var o = new StringBuilder(); foreach (int want in new[] { 0, 165, 240 }) foreach (bool hook in new[] { false, true })
            {
                var x = new Dial(); var w = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false, Topmost = true, Left = 4, Top = 40, Width = 6, Height = 6, Content = x }; w.SourceInitialized += delegate { N.ToolStyle(new System.Windows.Interop.WindowInteropHelper(w).Handle, true, true); }; w.Show(); int hooks = 0; EventHandler h = delegate { hooks++; }; if (hook) CompositionTarget.Rendering += h;
                var a = new System.Windows.Media.Animation.DoubleAnimation(0, 900, TimeSpan.FromSeconds(3)); if (want > 0) System.Windows.Media.Animation.Timeline.SetDesiredFrameRate(a, want); x.BeginAnimation(Dial.VProperty, a); Action<int> pump = ms => { var f = new System.Windows.Threading.DispatcherFrame(); var t = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Send) { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += delegate { t.Stop(); f.Continue = false; }; t.Start(); System.Windows.Threading.Dispatcher.PushFrame(f); }; pump(300); int n = x.Drawn, c = hooks; var k = Stopwatch.StartNew(); pump(1000); double s = k.Elapsed.TotalSeconds; o.AppendLine("asked " + want + (hook ? " with" : " without") + " frame loop: drawn " + Math.Round((x.Drawn - n) / s) + "/s, loop " + Math.Round((hooks - c) / s) + "/s"); if (hook) CompositionTarget.Rendering -= h; w.Close();
            }
            File.WriteAllText(file, o.ToString());
        }
        public static void Pictures()
        {
            foreach (bool tall in new[] { false, true }) { var b = new SnapBoard(tall, 6); b.Enter(); b.Hover(tall ? new Point(150, 40) : new Point(290, 40)); App.Shoot(new System.Windows.Controls.Border { Background = Ui.B(215, 22, 24, 30), CornerRadius = new CornerRadius(8), BorderBrush = Ui.Line, BorderThickness = new Thickness(1), Width = b.Width, Height = b.Height, Child = b }, b.Width + 40, b.Height + 40, tall ? "snap-tall" : "snap"); }
        }
        public static void Check(string file)
        {
            var o = new StringBuilder(); int bad = 0; Action<string, bool> ok = (n, r) => { if (!r) bad++; o.AppendLine((r ? "ok    " : "FAIL  ") + n); }; var a = new RECT(0, 32, 1920, 1080);
            foreach (bool tall in new[] { false, true }) foreach (var area in new[] { a, new RECT(-1080, 32, 0, 1920), new RECT(7, 13, 1373, 777) }) foreach (int gap in new[] { 0, 9 }) foreach (Rect[] l in SnapMath.Layouts(tall)) { long sum = 0; bool lap = false; var cs = l.Select(f => SnapMath.Cell(area, f, gap)).ToList(); foreach (RECT c in cs) { sum += (long)c.W * c.H; foreach (RECT d in cs) if (!c.Same(d) && c.L < d.R && c.R > d.L && c.T < d.B && c.B > d.T) lap = true; } if (lap || gap == 0 && sum != (long)area.W * area.H) { ok("layout covers the screen", false); } } ok("layouts cover every screen without holes or overlap", bad == 0);
            var f0 = new RECT(0, 0, 1920, 1080); Func<int, int, Rect?, Rect?> e = (x, y, was) => SnapMath.Edge(f0, new POINT { X = x, Y = y }, 1, was); ok("middle is free", e(900, 500, null) == null); ok("left half", e(2, 500, null) == new Rect(0, 0, 0.5, 1)); ok("right half", e(1919, 500, null) == new Rect(0.5, 0, 0.5, 1)); ok("corner", e(1, 40, null) == new Rect(0, 0, 0.5, 0.5) && e(1919, 1070, null) == new Rect(0.5, 0.5, 0.5, 0.5)); ok("top is whole", e(700, 1, null) == SnapMath.Whole); ok("holds on", e(20, 500, new Rect(0, 0, 0.5, 1)) == new Rect(0, 0, 0.5, 1) && e(20, 500, null) == null);
            Rect to; Func<Rect?, bool, int, string> k = (z, max, d) => { string s = SnapMath.Next(z, max, d, out to); return s == "zone" ? to.X + "," + to.Y + "," + to.Height : s; }; var L = new Rect(0, 0, 0.5, 1); var Q = new Rect(0, 0, 0.5, 0.5); var B = new Rect(0, 0.5, 0.5, 0.5); System.Threading.Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
            ok("arrows", k(null, false, 0) == "0,0,1" && k(L, false, 2) == "0.5,0,1" && k(L, false, 0) == "" && k(null, false, 1) == "max" && k(null, true, 3) == "free" && k(null, false, 3) == "min" && k(L, false, 1) == "0,0,0.5" && k(Q, false, 1) == "max" && k(L, false, 3) == "0,0.5,0.5" && k(B, false, 3) == "min" && k(B, false, 1) == "0,0,1" && k(Q, false, 2) == "0.5,0,0.5");
            foreach (bool tall in new[] { false, true }) { var b = new SnapBoard(tall, 6); var seen = new HashSet<string>(); for (double y = 0; y < b.Height; y += 3) for (double x = 0; x < b.Width; x += 3) { Rect? z = b.Hover(new Point(x, y)); if (z.HasValue) seen.Add(z.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)); } ok("every place can be reached: " + seen.Count, seen.Count == SnapMath.Layouts(tall).SelectMany(q => q).Select(q => q.ToString(System.Globalization.CultureInfo.InvariantCulture)).Distinct().Count()); }
            var g4 = new[] { new RECT(960, 0, 1920, 540), new RECT(0, 540, 960, 1080), new RECT(960, 540, 1920, 1080) }; var one = new RECT(0, 0, 960, 540); var f1 = SnapMath.Follow(one, new RECT(0, 0, 1100, 540), g4, 4, 200, 140); ok("the neighbour follows, the other row stays", f1[0].Same(new RECT(1100, 0, 1920, 540)) && f1[1].Same(g4[1]) && f1[2].Same(g4[2]));
            f1 = SnapMath.Follow(one, new RECT(0, 0, 960, 700), g4, 4, 200, 140); ok("the one below follows", f1[1].Same(new RECT(0, 700, 960, 1080)) && f1[0].Same(g4[0])); var g3 = new[] { new RECT(0, 0, 960, 1080), new RECT(960, 540, 1920, 1080) }; f1 = SnapMath.Follow(new RECT(960, 0, 1920, 540), new RECT(800, 0, 1920, 540), g3, 4, 200, 140); ok("the whole dividing line moves", f1[0].Same(new RECT(0, 0, 800, 1080)) && f1[1].Same(new RECT(800, 540, 1920, 1080)));
            f1 = SnapMath.Follow(new RECT(0, 0, 960, 1080), new RECT(0, 0, 1900, 1080), new[] { new RECT(960, 0, 1920, 1080) }, 4, 220, 140); ok("a neighbour keeps its least width", f1[0].W == 220 && f1[0].R == 1920); f1 = SnapMath.Follow(new RECT(0, 0, 960, 1080), new RECT(0, 0, 1000, 1080), new[] { new RECT(1300, 0, 1920, 1080) }, 4, 220, 140); ok("a window that does not touch stays", f1[0].L == 1300);
            int sx, sy; SnapMath.Stick(new RECT(10, 45, 610, 445), new RECT[0], a, 14, out sx, out sy); ok("sticks to the corner of the screen", sx == -10 && sy == -13); SnapMath.Stick(new RECT(612, 210, 1000, 600), new[] { new RECT(100, 200, 600, 700) }, a, 14, out sx, out sy); ok("sticks to a neighbour and lines up", sx == -12 && sy == -10); SnapMath.Stick(new RECT(640, 300, 1000, 600), new[] { new RECT(100, 200, 600, 700) }, a, 14, out sx, out sy); ok("too far away: stays", sx == 0 && sy == 0); SnapMath.Stick(new RECT(605, 900, 1000, 1000), new[] { new RECT(100, 200, 600, 700) }, a, 14, out sx, out sy); ok("not beside it: stays", sx == 0 && sy == 0);
            ok("trail is dark at rest and bright when far", DragTrail.Shine(0, 150) == 0 && DragTrail.Shine(40, 150) > 40 && DragTrail.Shine(500, 150) == 150); o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); File.WriteAllText(file, o.ToString());
        }
    }
}

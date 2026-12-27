using System; using System.Collections.Generic; using System.Diagnostics; using System.Linq; using System.Runtime.InteropServices; using System.Windows; using System.Windows.Controls; using System.Windows.Input; using System.Windows.Media; using System.Windows.Threading;
namespace Halo
{
    // Rest on an app in the dock: live pictures of its windows, next to each other. Click one to go there, or close it with its cross.
    class DockPeek : GlassWindow
    {
        [DllImport("dwmapi.dll")] static extern int DwmQueryThumbnailSourceSize(IntPtr id, out POINT s);
        class Card { public Spring In = new Spring(0); public double Wait, X; public readonly MatrixTransform Move = new MatrixTransform(); public Win W; public Border Box; public TextBlock Name; public FrameworkElement Shut; public IntPtr Thumb; public RECT Src, Pic, Seen; public byte Op; public double Hot, HotTo; public bool Min, Veil; public Border Hole; }
        // Start may be open below the previews; any other panel sends them away.
        internal static bool Hidden(bool menu, bool panel, bool start) { return menu || panel && !start; } static bool Hidden() { return Hidden(HaloMenu.IsOpen, Flyout.Open != null, StartMenu.IsOpen); }
        const double Edge = 10, Head = 26, Between = 8; static DockPeek it; static DockItem wish, now; static Dock dock; static DispatcherTimer soon, watch; static DateTime left;
        readonly Canvas root = new Canvas(); readonly Border rim = new Border { BorderBrush = Ui.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), IsHitTestVisible = false }; readonly List<Card> cards = new List<Card>(); double cw, ph, wide, high; int px, py, pw, phx; readonly TileSpring at = new TileSpring(), rise = new TileSpring(), show = new TileSpring(); bool moving, leaving; long last;
        DockPeek(Mon m) : base(m) { Shade = 0xD21C1614; root.Children.Add(rim); Content = root; }
        public static bool Open(Dock d) { return it != null && !it.leaving && dock == d; }
        public static bool Shows(DockItem i) { return it != null && !it.leaving && now == i; }

        // The dock tells which app the pointer is on (null = none).
        public static void Point(Dock d, DockItem i)
        {
            if (App.Preview) return; if (i != null && (i.Launcher || i.Sep || i.Gone || i.Wins.Count == 0 && !Config.Now.KeySet.PeekUnopened || !Config.Now.Moves.Peek || Hidden())) i = null; if (i == wish && dock == d) return; wish = i; if (soon == null) { soon = new DispatcherTimer(DispatcherPriority.Input); soon.Tick += delegate { soon.Stop(); try { Turn(); } catch (Exception e) { Log.Write("dock preview: " + e); Stow(); } }; }
            if (i == null) return; if (dock != d) { Stow(); dock = d; } soon.Stop(); soon.Interval = TimeSpan.FromMilliseconds(Open(d) ? StartMenu.IsOpen ? 230 : 70 : Config.Now.Moves.PeekDelay); soon.Start();
        }
        public static void Stow() { if (soon != null) soon.Stop(); wish = null; if (it != null) it.Leave(); }
        static void Turn()
        {
            if (wish == null || dock == null || Hidden() || wish.Gone || Of(wish).Count == 0 && !Config.Now.KeySet.PeekUnopened) return; if (it != null && (it.leaving || it.M != dock.M)) { it.Kill(); }
            bool fresh = it == null; if (fresh) it = new DockPeek(dock.M); now = wish; it.Load(now, fresh); left = DateTime.Now;
            if (watch == null) { watch = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(60) }; watch.Tick += delegate { try { Watch(); } catch (Exception e) { Log.Write("dock preview: " + e.Message); Stow(); } }; } watch.Start();
        }
        static void Watch()
        {
            if (it == null || it.leaving) { watch.Stop(); return; } POINT p; N.GetCursorPos(out p); int k = it.Px(14); bool on = p.X >= it.px - k && p.X < it.px + it.pw + k && p.Y >= it.py - k && p.Y <= it.py + it.phx + k;
            if (!on && dock.Upright && p.X < it.px) on = p.X >= dock.M.Full.L && Math.Abs(p.Y - dock.Centre(now)) < it.Px(46);
            if (!on && !dock.Upright && p.Y > it.py + it.phx) { int x = dock.Centre(now); on = Math.Abs(p.X - x) < it.Px(46); }   // on the icon, or on the way up from it
            bool aside = it.card.W > 0 && !dock.Upright; if (!on && aside) { int c = dock.Centre(now); on = p.Y >= it.py && p.X >= Math.Min(c - k, it.px) && p.X <= Math.Max(c + k, it.px + it.pw) && p.Y >= dock.PeekY - it.Px(90); }   // along the dock to a preview beside the search card
            if (!StartMenu.Card.Same(it.card)) { if (!StartMenu.IsOpen) { Stow(); return; } it.Load(now, false); return; }
            if (on) left = DateTime.Now; if (Hidden() || (DateTime.Now - left).TotalMilliseconds > (aside ? 600 : 240)) { Stow(); return; }
            var l = Of(now); if (l.Count == 0) { if (it.closed && !now.Gone) { it.Say(); return; } Stow(); return; } if (!l.Select(w => w.H).SequenceEqual(it.cards.Select(c => c.W == null ? IntPtr.Zero : c.W.H))) { it.Load(now, false); return; } it.Fresh();
        }
        static List<Win> Of(DockItem i) { return i.Wins.Where(w => N.IsWindow(w.H)).Take(8).ToList(); }

        void Load(DockItem d, bool fresh)
        {
            var wins = Of(d); closed = wins.Count == 0; if (closed && !Config.Now.KeySet.PeekUnopened) { Leave(); return; } if (closed) Empty(d, Room(M.Full, card = StartMenu.Card, M.Scale)); else Build(wins.Select(w => w.Title).ToList(), wins.Select(w => w.Min).ToList(), Room(M.Full, card = StartMenu.Card, M.Scale)); for (int i = 0; i < wins.Count; i++) { cards[i].W = wins[i]; if (wins[i].Min) Stand(cards[i], Shots.Get(wins[i].H)); else cards[i].Hole.Child = Face(d, ph * 0.34); }   // the icon waits until the window itself has something to show
            pw = Px(wide); phx = Px(high); POINT spot = Spot(M.Full, card, dock.Centre(d), dock.PeekY, pw, phx, Px(8)); if (dock.Upright) spot = new POINT { X = dock.PeekX, Y = Math.Max(M.Full.T + Px(8), Math.Min(M.Full.B - Px(8) - phx, dock.Centre(d) - phx / 2)) }; int x = spot.X; px = x; py = spot.Y; at.Goal = x; if (fresh) { at.Jump(x); rise.Jump(Px(12)); show.Jump(0); } rise.Goal = 0; show.Goal = 1; if (Config.Now.AnimationMs == 0) { at.Jump(x); rise.Jump(0); show.Jump(1); }
            ox = Ui.Clamp((dock.Centre(d) - px) / M.Scale, 0, wide); oy = high + 26; if (dock.Upright) { ox = -26; oy = Ui.Clamp((dock.Centre(d) - py) / M.Scale, 0, high); } Fan(); if (fresh) { Alpha = 0; Put(); Show(); } Put(); foreach (Card c in cards) Hook(c); Draw(); Go();
        }
        // An app that is not open: how it last looked, or its icon, and a click starts it.
        bool closed; TextBlock state; DockItem of;
        static Image Face(DockItem d, double size) { return new Image { Source = d == null || d.Pic == null ? null : d.Pic.Source, Width = size, Height = size, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; }
        void Empty(DockItem d, double room) { of = d; Build(new List<string> { d.Name }, new List<bool> { false }, room); Vacant(cards[0], d.Key == null ? null : Shots.Look(d.Key), Face(d, 46)); Say(); }
        void Vacant(Card c, ImageSource look, Image face)
        {
            c.Shut.Visibility = Visibility.Collapsed; c.Name.Margin = new Thickness(6, 0, 6, 0); state = Ui.T("", 12, null, false); state.HorizontalAlignment = HorizontalAlignment.Center; var col = Ui.Col(face, state.At(0, 9, 0, 0)); col.VerticalAlignment = VerticalAlignment.Center;
            if (look == null) { c.Hole.Child = col; return; } var g = new Grid(); g.Children.Add(new Border { CornerRadius = new CornerRadius(6), Background = new ImageBrush(look) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Top }, Opacity = 0.42 }); g.Children.Add(col); c.Hole.Child = g;
        }
        void Say() { if (state == null) return; bool busy = of != null && of.Hop >= 0; string s = busy ? "Opening\u2026" : "Not open \u00B7 click to start"; if (state.Text != s) state.Text = s; }
        // Beside the search card while that is open, on the side of the icon; above it on a narrow screen. Otherwise right above the icon.
        RECT card; const double Side = 300; static bool Meets(RECT f, RECT c) { return c.W > 0 && c.L < f.R && c.R > f.L && c.T < f.B && c.B > f.T; }
        static bool Beside(RECT f, RECT c, double scale) { return Math.Min(c.L - f.L, f.R - c.R) >= Side * scale; }
        internal static double Room(RECT f, RECT c, double scale) { return Meets(f, c) && Beside(f, c, scale) ? Math.Min(c.L - f.L, f.R - c.R) / scale + 24 : f.W / scale; }   // Build keeps 40 free itself: 8 on both sides are enough here
        internal static POINT Spot(RECT f, RECT c, int icon, int bottom, int w, int h, int gap)
        {
            int x = icon - w / 2, y = bottom - h; if (Meets(f, c)) { bool left = icon < (c.L + c.R) / 2; if ((left ? c.L - f.L : f.R - c.R) >= w + 2 * gap) x = left ? c.L - gap - w : c.R + gap; else y = Math.Max(f.T + gap, c.T - gap - h); }
            return new POINT { X = Math.Max(f.L + gap, Math.Min(f.R - gap - w, x)), Y = y };
        }
        double ox, oy;   // the icon, seen from this window
        void Fan() { bool still = Config.Now.AnimationMs == 0; int near = 0; double best = 1e9; for (int i = 0; i < cards.Count; i++) { double d = Math.Abs(cards[i].X + cw / 2 - ox); if (d < best) { best = d; near = i; } } for (int i = 0; i < cards.Count; i++) { cards[i].In = new Spring(still ? 1 : 0); cards[i].Wait = still ? 0 : Math.Abs(i - near) * 0.035; Shape(cards[i]); } }
        // Where a card is on its way out of the icon: v = 0 in it, 1 in its place.
        void Shape(Card c)
        {
            double v = c.In.X, cx = c.X + cw / 2, cy = Edge + (Head + ph) / 2, s, x = cx, y = cy; string how = Config.Now.Moves.PeekStyle; if (how == "fade") s = 0.96 + 0.04 * v; else if (how == "rise") { s = 0.86 + 0.14 * v; y += 34 * (1 - v); } else { s = 0.22 + 0.78 * v; double arc = Math.Sin(Math.PI * Ui.Clamp(v, 0, 1)) * 16; x = ox + (cx - ox) * v; y = oy + (cy - oy) * v - arc; }
            s = Math.Max(0.05, s); c.Move.Matrix = new Matrix(s, 0, 0, s, x - s * (cw + 8) / 2, y - s * (Head + ph + 8) / 2); c.Box.Opacity = Ui.Clamp(v * 1.6, 0, 1);
        }
        static void Stand(Card c, ImageSource s) { if (s == null || c.Thumb != IntPtr.Zero) return; c.Hole.Child = null; c.Hole.Background = new ImageBrush(s) { Stretch = Stretch.Uniform }; c.Veil = true; }
        // The window is as wide as its cards; with many windows they get narrower, never smaller than readable.
        void Build(List<string> names, List<bool> min, double room)
        {
            foreach (Card c in cards) Unhook(c); cards.Clear(); root.Children.Clear(); int n = names.Count; double size = Config.Now.Moves.PeekSize; cw = Math.Max(120, Math.Min((n == 1 ? 264 : 224) * size, (room - 40 - Edge * 2 + Between) / n - Between)); ph = Math.Round(cw * 0.6); wide = Edge * 2 + n * cw + (n - 1) * Between; high = Edge * 2 + Head + ph; root.Width = wide; root.Height = high; rim.Width = wide; rim.Height = high;
            for (int i = 0; i < n; i++)
            {
                var c = new Card { Min = min[i] }; c.Name = Ui.T(names[i] == "" ? "Window" : names[i], 12, null, false); c.Name.TextTrimming = TextTrimming.CharacterEllipsis; c.Name.VerticalAlignment = VerticalAlignment.Center; c.Name.Margin = new Thickness(6, 0, 32, 0);
                var cross = Ui.I("\uE711", 9); cross.HorizontalAlignment = HorizontalAlignment.Center; var shut = new Border { Width = 28, Height = 24, CornerRadius = new CornerRadius(6), Background = Ui.Clear, Child = cross, HorizontalAlignment = HorizontalAlignment.Right, Opacity = 0.7, ToolTip = "Close" }; shut.MouseEnter += delegate { shut.Background = Ui.B(200, 214, 60, 60); shut.Opacity = 1; }; shut.MouseLeave += delegate { shut.Background = Ui.Clear; shut.Opacity = 0.7; }; c.Shut = shut;
                var head = new Grid { Height = Head - 4 }; head.Children.Add(c.Name); head.Children.Add(shut); var pic = new Border { Height = ph, CornerRadius = new CornerRadius(6), Background = Ui.B(26, 255, 255, 255) }; if (c.Min) { var t = Ui.T("Minimised", 12, Ui.Dim, false); t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; pic.Child = t; }
                c.Box = new Border { Width = cw + 8, Height = Head + ph + 8, CornerRadius = new CornerRadius(8), Background = Ui.Clear, Padding = new Thickness(4), Child = Ui.Col(head, pic.At(0, 4, 0, 0)) }; double x = Edge + i * (cw + Between); c.X = x; c.Hole = pic; c.Box.RenderTransform = c.Move; c.Move.Matrix = new Matrix(1, 0, 0, 1, x - 4, Edge - 4); root.Children.Add(c.Box); c.Pic = new RECT(Px(x), Px(Edge + Head), Px(x + cw), Px(Edge + Head + ph)); Card k = c;
                shut.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; left = DateTime.Now; if (k.W != null) { shut.Opacity = 0.3; Closer.Close(k.W); } }; shut.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };   // on the press: the preview may be leaving by the time of the release
                c.Box.MouseEnter += delegate { k.Box.Background = Ui.Hover; }; c.Box.MouseLeave += delegate { k.Box.Background = Ui.Clear; };
                c.Box.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; if (k.W == null) { DockItem w0 = of; Dock d0 = dock; if (closed && w0 != null && d0 != null && w0.Hop < 0) { Stow(); d0.Launch(w0); } return; } Win w = k.W; Stow(); Dock.Go(w); };
                c.Box.MouseUp += delegate(object s, MouseButtonEventArgs e) { if (e.ChangedButton == MouseButton.Middle && k.W != null) { e.Handled = true; Closer.Close(k.W); } }; cards.Add(c);
            }
            root.Children.Add(rim);
        }
        void Hook(Card c)
        {
            if (c.W == null || c.Thumb != IntPtr.Zero) return; if (N.DwmRegisterThumbnail(H, c.W.H, out c.Thumb) != 0) { c.Thumb = IntPtr.Zero; return; } POINT s;
            if (c.Min)
            {   // Windows often still has the last picture of a minimised window; when only its title bar is left, Halo's own picture stands in
                if (c.Veil || DwmQueryThumbnailSourceSize(c.Thumb, out s) != 0 || !Real(s.X, s.Y)) { Unhook(c); return; } int e = (int)(7 * M.Scale); c.Src = new RECT(e, 0, s.X - e, s.Y - e); c.Hole.Child = null; return;
            } RECT r = N.Rect(c.W.H), f = N.Frame(c.W.H); c.Src = new RECT(0, 0, Math.Max(1, r.W), Math.Max(1, r.H)); if (DwmQueryThumbnailSourceSize(c.Thumb, out s) != 0 || s.X < 1 || s.Y < 1) return;
            c.Src = new RECT(0, 0, s.X, s.Y); int a = f.L - r.L, b = f.T - r.T, x = r.R - f.R, y = r.B - f.B; if (s.X == r.W && s.Y == r.H && f.W > 0 && Math.Min(Math.Min(a, b), Math.Min(x, y)) >= 0 && Math.Max(Math.Max(a, b), Math.Max(x, y)) <= 40) c.Src = new RECT(a, b, s.X - x, s.Y - y);
        }
        internal static bool Real(int w, int h) { return w >= 240 && h >= 140; }
        static void Unhook(Card c) { if (c.Thumb == IntPtr.Zero) return; N.DwmUnregisterThumbnail(c.Thumb); c.Thumb = IntPtr.Zero; }
        void Fresh() { foreach (Card c in cards) { if (c.W == null) continue; string t = c.W.Title; if (t != "" && c.Name.Text != t) c.Name.Text = t; if (c.W.Min != c.Min) { Load(now, false); return; } } }
        void Draw()
        {
            double v = Ui.Clamp(show.Pos, 0, 1); Alpha = (byte)Math.Round(255 * v); byte o = Alpha; foreach (Card c in cards)
            {
                if (c.Thumb == IntPtr.Zero) continue; Matrix q = c.Move.Matrix; double z = q.M11, pcx = (q.OffsetX + z * (cw / 2 + 4)) * M.Scale, pcy = (q.OffsetY + z * (4 + Head + ph / 2)) * M.Scale, s = Math.Min(c.Pic.W / (double)c.Src.W, c.Pic.H / (double)c.Src.H) * z; int w = Math.Max(1, (int)(c.Src.W * s)), h = Math.Max(1, (int)(c.Src.H * s)), l = (int)Math.Round(pcx - w / 2.0), t = (int)Math.Round(pcy - h / 2.0); var d = new RECT(l, t, l + w, t + h); o = (byte)(Alpha * Ui.Clamp(c.In.X * 1.6, 0, 1)); if (d.Same(c.Seen) && c.Op == o) continue; c.Seen = d; c.Op = o;
                var p = new N.THUMB { Flags = 1 | 2 | 4 | 8, Dst = d, Src = c.Src, Opacity = o, Visible = o > 0 ? 1 : 0 }; N.DwmUpdateThumbnailProperties(c.Thumb, ref p);
            }
        }
        void Put() { int x = (int)Math.Round(at.Pos), y = py + (int)Math.Round(rise.Pos); Place(new RECT(x, y, x + pw, y + phx)); }
        void Go() { if (moving) return; moving = true; last = Stopwatch.GetTimestamp(); Pulse.Tick += Frame; } void Halt() { if (!moving) return; moving = false; Pulse.Tick -= Frame; }
        void Frame(object s, EventArgs e)
        {
            long n = Stopwatch.GetTimestamp(); double dt = Math.Min(0.034, (n - last) / (double)Stopwatch.Frequency), k = 190.0 / Math.Max(60, Config.Now.AnimationMs); last = n; at.Step(dt, 32 * k); rise.Step(dt, 30 * k); show.Step(dt, (leaving ? 46 : 36) * k); bool fan = false; foreach (Card c in cards) { if (c.Wait > 0) { c.Wait -= dt; fan = true; continue; } if (c.In.X == 1 && c.In.V == 0) continue; fan |= c.In.Go(1, 21 * k, Config.Now.Moves.PeekStyle == "fan" ? 0.62 : 0.9, dt, 0.002); Shape(c); } Put(); Draw(); if (fan && !leaving) return;
            if (Math.Abs(show.Pos - show.Goal) < 0.01 && Math.Abs(at.Pos - at.Goal) < 0.4 && Math.Abs(rise.Pos - rise.Goal) < 0.4) { at.Jump(at.Goal); rise.Jump(rise.Goal); show.Jump(show.Goal); if (leaving) { Kill(); return; } Put(); Draw(); Halt(); }
        }
        void Leave() { if (leaving) return; leaving = true; IsHitTestVisible = false; show.Goal = 0; rise.Goal = Px(8); if (Config.Now.AnimationMs == 0) Kill(); else Go(); }
        void Kill() { Halt(); foreach (Card c in cards) Unhook(c); if (it == this) { it = null; now = null; } try { Close(); } catch (InvalidOperationException) { } }
        public override void Keep() { }
        protected override void OnClosed(EventArgs e) { Halt(); foreach (Card c in cards) Unhook(c); if (it == this) it = null; base.OnClosed(e); }
        public static void Pictures(Mon m)
        {
            foreach (bool seen in new[] { false, true }) { var p = new DockPeek(m); p.closed = true; p.Build(new List<string> { "Night Drive" }, new List<bool> { false }, 1920); p.Vacant(p.cards[0], seen ? Sheets.Make(null, 480, 288, true) : null, new Image { Source = Sheets.Make(null, 46, 46, true), Width = 46, Height = 46 }); p.Say(); p.Content = null; App.Shoot(p.root, p.wide, p.high, seen ? "peek-closed-seen" : "peek-closed"); }
            foreach (int n in new[] { 1, 3 }) { var p = new DockPeek(m); p.Build(new[] { "Night Drive - Neon Harbour", "Halo - plan for the weekend and more words than fit", "Settings" }.Take(n).ToList(), new[] { false, false, true }.Take(n).ToList(), 1920); p.Content = null; Stand(p.cards[n - 1], n == 3 ? Sheets.Make(null, 480, 288, true) : null); App.Shoot(p.root, p.wide, p.high, "peek-" + n);
                if (n == 3) foreach (double at in new[] { 0.04, 0.09, 0.15, 0.24 }) { p.ox = p.wide * 0.38; p.oy = p.high + 26; p.Fan(); for (double t = 0; t < at; t += 0.003) foreach (Card c in p.cards) { if (c.Wait > 0) { c.Wait -= 0.003; continue; } c.In.Go(1, 21, 0.62, 0.003, 0.002); p.Shape(c); } App.Shoot(p.root, p.wide, p.high, "peek-fan-" + (int)(at * 1000)); } }
        }
    }
}

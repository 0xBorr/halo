using System; using System.Collections.Generic; using System.Diagnostics; using System.Globalization; using System.Linq; using System.Windows; using System.Windows.Controls; using System.Windows.Input; using System.Windows.Media; using System.Windows.Threading;
namespace Halo
{
    // The dark glass under Start: one quiet card that grows and shrinks with what is in it.
    class StartPlate : FrameworkElement
    {
        public Spring X, Y, W, H, R, Turn, Home, Glow; double gx, gy, gw, gh, gr, gt, ghome; public double Track; bool running; long last; public Func<double, bool> More;
        public StartPlate() { IsHitTestVisible = false; }
        public Rect Shape { get { return new Rect(X.X, Y.X, Math.Max(1, W.X), Math.Max(1, H.X)); } }
        public void Aim(Rect r, double round, double home) { gx = r.X; gy = r.Y; gw = r.Width; gh = r.Height; gr = round; ghome = home; }
        public void Spin(double deg) { gt += deg; Glow.V += 5; }
        public void Jump(Rect r, double round) { X = new Spring(r.X); Y = new Spring(r.Y); W = new Spring(r.Width); H = new Spring(r.Height); R = new Spring(round); }
        public void Run() { if (App.Preview || Config.Now.AnimationMs == 0) { Settle(1200); return; } if (running) return; running = true; last = Stopwatch.GetTimestamp(); Pulse.Tick += Frame; }
        public void Stop() { if (!running) return; running = false; Pulse.Tick -= Frame; }
        public void Settle(int ms) { for (int i = 0; i < ms / 4; i++) if (!Step(0.004) && i > 200) break; InvalidateVisual(); }
        void Frame(object s, EventArgs e) { long n = Stopwatch.GetTimestamp(); double dt = Math.Min(0.034, (n - last) / (double)Stopwatch.Frequency); if (dt < 0.002) return; last = n; if (!Step(dt)) Stop(); InvalidateVisual(); }
        bool Step(double dt)
        {
            double p = Ui.Clamp(190.0 / Math.Max(60, Config.Now.AnimationMs), 0.6, 2.4), w = 23 * p; bool m = X.Go(gx, w, 0.92, dt, 0.05); m |= Y.Go(gy, w, 0.92, dt, 0.05); m |= W.Go(gw, w, 0.92, dt, 0.05); m |= H.Go(gh, w, 0.92, dt, 0.05); m |= R.Go(gr, w * 1.1, 1, dt, 0.05); m |= Turn.Go(gt, 6.5, 1, dt, 0.05); m |= Home.Go(ghome, 26 * p, 1, dt, 0.003); m |= Glow.Go(0, 7, 1, dt, 0.004); if (More != null) m |= More(dt); return m;
        }
        protected override void OnRender(DrawingContext d)
        {
            Rect r = Shape; double q = Math.Min(Math.Max(0, R.X), Math.Min(r.Width, r.Height) / 2); for (int i = 0; i < 4; i++) { Rect o = r; double g = 1 + i * 2; o.Inflate(g, g); d.DrawRoundedRectangle(null, new Pen(Ui.B((byte)(26 - i * 6), 0, 0, 0), 2), o, q + g, q + g); }
            d.DrawRoundedRectangle(Ui.B(246, 20, 22, 30), new Pen(Ui.B(30, 255, 255, 255), 1), r, q, q);
        }
    }

    partial class StartView
    {
        // One app in the sky. Ring ones travel along the orbit, the others have a fixed place inside it.
        class Orb { public Border Box; public int Ring = -1; public double HX, HY, W, H, Wait; public Spring In; public readonly MatrixTransform Move = new MatrixTransform(); public int Cell = -1; }
        const double Full = 640, CX = 350, Orbit = 244, Disc = 310; const int Slots = 18, Across = 6;
        readonly Canvas sky = new Canvas(); readonly RectangleGeometry skyCut = new RectangleGeometry(); readonly StartPlate plate = new StartPlate(); readonly List<Orb> orbs = new List<Orb>(); readonly TextBlock big = Ui.T("", 46, null, false), small = Ui.T("", 13.5, Ui.Dim, false), hint = Ui.T("", 11.5, Ui.B(110, 255, 255, 255), false); Border box; readonly MatrixTransform boxAt = new MatrixTransform(); Logo mark; Spring boxY, boxW, wheel; double wheelTo, boxYTo, boxWTo, discScale = 1; int ring; bool awake; int turned;

        void Compose()   // once: what is always there
        {
            Body.Children.Add(plate); Body.Children.Add(sky); Body.Children.Add(stage); Body.Children.Add(box); Body.Children.Add(over); foreach (UIElement e in Body.Children) e.RenderTransform = new MatrixTransform(); box.RenderTransform = boxAt; sky.RenderTransformOrigin = new Point(0, 0); plate.More = Tick;
            big.FontFamily = new FontFamily("Segoe UI Variable Display Light, Segoe UI Light"); foreach (TextBlock t in new[] { big, small, hint }) { t.HorizontalAlignment = HorizontalAlignment.Center; t.TextAlignment = TextAlignment.Center; t.MaxWidth = 330; }
            sky.PreviewMouseWheel += delegate(object s, MouseWheelEventArgs e) { if (mode != 0 || leaves < 2) return; e.Handled = true; int now = Environment.TickCount; if (unchecked(now - turned) < 160) return; turned = now; Flip(-Math.Sign(e.Delta)); };
        }
        public bool Inside(Point p) { return over.Visibility == Visibility.Visible || plate.Shape.Contains(p); }
        int Rows { get { return Math.Max(1, (ring + Across - 1) / Across); } }
        // From the bottom up: the dock, the search box, and above it the apps or what was found, the best one nearest to the box. The box stays in its place.
        const double Tall = 98, Pad = 6; public double DockWide = 420; double Under { get { return Dock.High + Pad; } } double Low { get { return Under + 70; } } double RowY(int i) { return (Math.Max(1, hits.Count) - 1 - i) * RowH; }
        double HomeH { get { return (expanded ? 98 : 84) + Rows * Tall + 6 + Low; } } double BoxY { get { return High - Under - 62; } }
        Rect Card(double h) { return new Rect(10, High - h, 680, h); } Rect Seat { get { double w = Math.Min(680, DockWide); return new Rect(CX - w / 2, High - Under, w, Dock.High); } }
        public void Shrink() { if (App.Preview || Config.Now.AnimationMs == 0) return; plate.Aim(Seat, 10, 0); closing = true; plate.Run(); } bool closing;
        double High { get { return Body.Height; } }
        // Where the glass goes for what is on the stage now.
        void Aim()
        {
            double h = mode == 0 ? HomeH : mode == 2 ? High - 2 : Math.Min(High - 2, 26 + Math.Max(1, hits.Count) * RowH + Low); closing = false; plate.Aim(Card(h), 24, mode == 0 ? 1 : 0); boxYTo = BoxY; boxWTo = W; plate.Run();
        }
        void Enter()   // out of the dock
        {
            plate.Jump(Seat, 10); plate.Home = new Spring(0); boxY = new Spring(boxYTo + 16); boxW = new Spring(Math.Min(boxWTo, DockWide)); box.Opacity = 0; plate.Turn = new Spring(0); wheel = new Spring(0);
            foreach (Orb o in orbs) { o.In = new Spring(0.7); o.Wait = 0; } Shape(plate.Home.X);
        }
        bool Tick(double dt)
        {
            double p = Ui.Clamp(190.0 / Math.Max(60, Config.Now.AnimationMs), 0.6, 2.4); bool m = boxY.Go(boxYTo, 25 * p, 0.92, dt, 0.1); m |= boxW.Go(boxWTo, 25 * p, 0.86, dt, 0.2); m |= wheel.Go(wheelTo, 17, 0.8, dt, 0.002); boxAt.Matrix = new Matrix(1, 0, 0, 1, 0, boxY.X); double seen = Ui.Clamp((plate.Shape.Height - Dock.High - 30) / 60, 0, 1); if (box.Opacity != seen) box.Opacity = seen; if (stage.Opacity != seen) stage.Opacity = seen; double w = Math.Round(Math.Max(60, boxW.X)); if (box.Width != w) box.Width = w;
            foreach (Orb o in orbs) { if (o.Wait > 0 && mode == 0) { o.Wait -= dt; m = true; continue; } m |= o.In.Go(mode == 0 ? 1 : 0, (mode == 0 ? 19 : 34) * p, 1, dt, 0.002); } Shape(plate.Home.X); return m;
        }
        double GridX(int i) { if (!expanded) return (i < 3 ? -Half : Half) + (i % 3 - 1) * 100; int row = i / Across, n = Math.Min(Across, ring - row * Across); return (i % Across - (ring <= Across ? (n - 1) / 2.0 : (Across - 1) / 2.0)) * 106; }
        double GridY(int i) { return High - Low - 6 - Rows * Tall + Tall * (i / Across + 0.5); }
        void Shape(double home)
        {
            home = Ui.Clamp(home, 0, 1); sky.Opacity = home; Rect card = plate.Shape; skyCut.Rect = card; skyCut.RadiusX = skyCut.RadiusY = Math.Min(24, Math.Min(card.Width, card.Height) / 2); if (sky.Clip != skyCut) sky.Clip = skyCut;   // nothing shows outside the card while it grows
            Visibility v = home < 0.02 && mode != 0 ? Visibility.Collapsed : Visibility.Visible; if (sky.Visibility != v) sky.Visibility = v; if (v != Visibility.Visible) return; 
            foreach (Orb o in orbs)
            {
                double i = o.In.X, z = Math.Max(0.02, i), x = o.Ring >= 0 ? GridX(o.Ring) : o.HX, y = o.Ring >= 0 ? GridY(o.Ring) : o.HY; o.Move.Matrix = new Matrix(z, 0, 0, z, CX + x - z * o.W / 2, y - z * o.H / 2);
                if (o.Cell >= 0) { cells[o.Cell].X = x; cells[o.Cell].Y = y; }
            }
        }
        void Say(string name, string sub) { DateTime n = DateTime.Now; bool idle = name == null; big.Text = idle ? n.ToString("t", CultureInfo.CurrentCulture) : name; big.FontSize = idle ? 50 : name.Length > 22 ? 21 : name.Length > 14 ? 25 : 31; small.Text = idle ? n.ToString("dddd, d MMMM", CultureInfo.InvariantCulture) : sub ?? ""; hint.Text = idle && ring > Slots ? "Turn the wheel for more apps" : ""; }
        void Fixed(FrameworkElement e, double x, double y, double w, double h) { var o = new Orb { Box = e as Border ?? new Border { Child = e }, HX = x, HY = y, W = w, H = h, In = new Spring(mode == 0 || mode < 0 ? 1 : 0) }; o.Box.Width = w; o.Box.Height = h; o.Box.RenderTransform = o.Move; sky.Children.Add(o.Box); orbs.Add(o); }
        void App_(AppItem app, Pin pin, string name, string sub, int at, double x, double y, double icon)
        {
            var f = new StartFace(icon); f.App(app != null ? app.Id : null, app == null ? pin.Target : null, name); UIElement inside = f; bool on = at >= 0; double w = on ? 100 : icon + 12, h = on ? 92 : icon + 12; var grow = new ScaleTransform(1, 1); f.RenderTransform = grow; f.RenderTransformOrigin = new Point(0.5, 0.5);
            if (on) { f.Margin = new Thickness(0, 5, 0, 5); var t = Ui.T(name, 11.5, Ui.B(215, 255, 255, 255), false); t.HorizontalAlignment = HorizontalAlignment.Center; t.TextAlignment = TextAlignment.Center; t.MaxWidth = 86; inside = Ui.Col(f, t); } else { f.HorizontalAlignment = HorizontalAlignment.Center; f.VerticalAlignment = VerticalAlignment.Center; }
            var b = Live(inside, app, pin, 0, 0); b.CornerRadius = new CornerRadius(on ? 14 : w / 2); Cell c = cells[cells.Count - 1]; c.Name = name; c.Sub = sub; Fixed(b, x, y, w, h); Orb o = orbs[orbs.Count - 1]; o.Ring = at; o.Cell = cells.Count - 1;
            Action<double, int> size = (to, ms) => { foreach (var p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) grow.BeginAnimation(p, new System.Windows.Media.Animation.DoubleAnimation(to, Ui.Ms(ms)) { EasingFunction = SpringEase.One }); };
            b.MouseEnter += delegate { size(1.06, 200); Say(name, sub); }; b.MouseLeave += delegate { size(1, 220); Say(null, null); }; b.MouseLeftButtonDown += delegate { size(0.9, 120); }; b.Unloaded += delegate { grow.BeginAnimation(ScaleTransform.ScaleXProperty, null); grow.BeginAnimation(ScaleTransform.ScaleYProperty, null); };
        }
        // Small: the three games played last and three utilities, side by side. Expanded: everything, in two tabs.
        bool expanded; internal static bool ShotWide;
        internal RECT OnScreen() { double h = mode == 0 ? HomeH : mode == 2 ? High - 2 : Math.Min(High - 2, 26 + Math.Max(1, hits.Count) * RowH + Low); Point a = Body.PointToScreen(new Point(10, High - h)), b = Body.PointToScreen(new Point(690, High)); return new RECT((int)a.X, (int)a.Y, (int)b.X, (int)b.Y); }
        void BuildHome()
        {
            int tab = Config.Now.StartTab == 1 ? 1 : 0, pages = 1; List<AppItem> apps, tools = null;
            if (expanded) { List<AppItem> shelf = Shelves.Of(tab == 0, Listed, IsPinned, StartUse.Count, first); int room = Math.Min(Slots, Math.Max(1, (int)((High - 108 - Low) / Tall)) * Across); pages = Math.Max(1, (shelf.Count + room - 1) / room); leaf = Math.Max(0, Math.Min(pages - 1, leaf)); apps = shelf.Skip(leaf * room).Take(room).ToList(); }
            else { leaf = 0; var used = StartUse.Recent().ToDictionary(k => k.Key, k => k.Value, StringComparer.OrdinalIgnoreCase); apps = Shelves.Played(Listed, IsPinned, id => { long t; return Math.Max(Games.Played(id), used.TryGetValue(id, out t) ? t : 0); }, 3); tools = Shelves.Lately(Listed, IsPinned, StartUse.Count, id => { long t; return used.TryGetValue(id, out t) ? t : 0; }, first, 3); }
            leaves = pages; Say(null, null);
            string sig = expanded + "|" + tab + "|" + leaf + "/" + pages + "|" + High + "|" + Low + "|" + string.Join("|", apps.Concat(tools ?? new List<AppItem>()).Select(a => a.Name + a.Id)); if (sig == homeSig) return; homeSig = sig;
            sky.Children.Clear(); orbs.Clear(); cells = new List<Cell>(); ring = expanded ? apps.Count : 6; wheelTo = 0; wheel = new Spring(0);
            for (int i = 0; i < apps.Count; i++) App_(apps[i], null, apps[i].Name, !expanded || tab == 0 ? "Game" : "Utility", i, 0, 0, 44);
            if (tools != null) for (int i = 0; i < tools.Count; i++) App_(tools[i], null, tools[i].Name, "Utility", 3 + i, 0, 0, 44);
            if (apps.Count == 0) { var none = Ui.T(!expanded || tab == 0 ? "No games found yet" : "Everything is in your dock", 12.5, Ui.Dim, false); none.HorizontalAlignment = HorizontalAlignment.Center; Fixed(new Border { Child = none }, expanded ? 0 : -Half, GridY(0), expanded ? 400 : 280, 30); }
            double low = High - HomeH + 31;
            if (!expanded)
            {
                foreach (int side in new[] { -1, 1 }) { var t = Ui.T(side < 0 ? "Recently played" : "Recent utilities", 12, Ui.Dim, false); t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; Fixed(new Border { Child = t }, side * Half, low + 37, 280, 22); }
                Fixed(new Border { Background = Ui.Line }, 0, GridY(0), 1, 62);
            }
            else
            {
                SetPaint.Fresh(); var tabs = new SetPick(new[] { "Games", "Utilities" }, tab, n => Body.Dispatcher.BeginInvoke(new Action(delegate { Config.Now.StartTab = n; Config.Save(); leaf = 0; Turn(); }), DispatcherPriority.Background)) { HorizontalAlignment = HorizontalAlignment.Center, Focusable = false }; Fixed(new Border { Child = tabs }, 0, low + 44, 260, 36);
                if (pages > 1)
                {
                    var back = SetTap.Glyph("\uE76B", "Previous", () => Flip(-1), 10); var next = SetTap.Glyph("\uE76C", "More", () => Flip(1), 10); back.Opacity = leaf == 0 ? 0.35 : 1; next.Opacity = leaf == pages - 1 ? 0.35 : 1; var at = Ui.T((leaf + 1) + " of " + pages, 12, Ui.Dim, false).At(4, 0, 4, 0); var line = Ui.Row(back, at, next); line.HorizontalAlignment = HorizontalAlignment.Right; line.VerticalAlignment = VerticalAlignment.Center; Fixed(new Border { Child = line }, 249, low + 44, 140, 34);
                }
                var more = Link("\uE76C", "All apps", delegate { Go(2, true); Focus(); }, false); more.HorizontalAlignment = HorizontalAlignment.Left; more.VerticalAlignment = VerticalAlignment.Center; Fixed(new Border { Child = more }, -249, low + 44, 140, 34);
            }
            var grow = Link(expanded ? "\uE70D" : "\uE70E", expanded ? "Show less" : "Show more", delegate { expanded = !expanded; leaf = 0; Turn(); }, false); grow.HorizontalAlignment = HorizontalAlignment.Left; grow.VerticalAlignment = VerticalAlignment.Center; Fixed(new Border { Child = grow }, -249, low, 140, 34);
            if (foot == null) foot = Footer(); foot.HorizontalAlignment = HorizontalAlignment.Right; var held = foot.Parent as Border; if (held != null) held.Child = null; Fixed(new Border { Child = foot }, 154, low, 330, 38); Shape(plate.Home.X);
        }
        const double Half = 163;
        int leaf, leaves = 1; void Flip(int d) { int to = Math.Max(0, Math.Min(leaves - 1, leaf + d)); if (to == leaf) return; leaf = to; Turn(); }
        void Turn()   // another tab or page: the apps grow in softly, the card takes its new height
        {
            BuildHome(); sel = -1; Paint(); if (mode != 0) { Focus(); return; } if (Config.Now.AnimationMs > 0) foreach (Orb o in orbs) if (o.Ring >= 0) o.In = new Spring(0.78); Aim(); Focus();
        }
        FrameworkElement foot;
        // Arrow keys go to the nearest app in that direction.
        internal static int Nearest(IList<Point> all, int from, int dir)   // 0 left, 1 up, 2 right, 3 down
        {
            double best = 1e9; int hit = from; for (int i = 0; i < all.Count; i++) { if (i == from) continue; double dx = all[i].X - all[from].X, dy = all[i].Y - all[from].Y, along = dir == 0 ? -dx : dir == 1 ? -dy : dir == 2 ? dx : dy, across = Math.Abs(dir % 2 == 0 ? dy : dx); if (along < 6 || across > along * 2.2) continue; double d = along + across * 1.6; if (d < best) { best = d; hit = i; } } return hit;
        }
        internal static void Shot(string file, string text, bool all, int ms)   // for pictures: a moment of the opening
        {
            var v = new StartView(); v.Reset(Full, text, all); StartIcons.Wait(); v.Body.Width = 700; v.Reset(Full, text, all); if (ms > 0) { v.mode = v.mode < 0 ? 0 : v.mode; v.Aim(); v.Enter(); v.plate.Settle(ms); } App.Shoot(v.Body, 700, Full, file); v.Asleep();
        }
    }
}

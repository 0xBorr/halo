using System; using System.Collections.Generic; using System.Linq; using System.Windows; using System.Windows.Controls; using System.Windows.Input; using System.Windows.Media; using System.Windows.Media.Animation; using System.Windows.Threading;
namespace Halo
{
    // What stands in the two panels, how large and in which order. "net:2,dark:1,lock:0": 0 is hidden, 1 small, 2 large. For what is as wide as the panel: 1 is all of it, 2 is half.
    public class PanelSet { public string Gear { get; set; } public string Audio { get; set; } public PanelSet() { Gear = Audio = ""; } }
    public partial class Config { PanelSet panels; public PanelSet Panels { get { return panels ?? (panels = new PanelSet()); } set { panels = value; } } }

    static class PanelParts
    {
        public class Bit { public string Id, Name, Glyph; public int Size; public bool Wide, Half; public int Span(int v) { return Wide ? v == 2 ? 2 : 4 : v; } public Bit(string id, string name, string glyph, int size, bool wide = false, bool half = false) { Half = half; Id = id; Name = name; Glyph = glyph; Size = size; Wide = wide; } }
        internal static readonly Bit[] Gear = { new Bit("net", "Network", "\uE774", 2), new Bit("blue", "Bluetooth", "\uE702", 2), new Bit("quiet", "Quiet", "\uE7ED", 2), new Bit("dark", "Dark mode", "\uE793", 2), new Bit("night", "Night light", "\uE708", 2), new Bit("tiling", "Tiling", "\uE7C4", 1), new Bit("snap", "Snap", "\uE799", 1), new Bit("effects", "Sounds", "\uE8D6", 1), new Bit("shot", "Screenshot", "\uE722", 1), new Bit("places", "Same place", "\uE8A7", 1), new Bit("lock", "Lock", "\uE72E", 1), new Bit("ring", "Find pointer", "\uE962", 0), new Bit("share", "Sharing", "\uE7F4", 0), new Bit("sound", "Sound", "\uE767", 1, true, true), new Bit("bright", "Brightness", "\uE706", 1, true, true), new Bit("power", "Power mode", "\uE945", 1, true, true) },
            Audio = { new Bit("song", "Your music", "\uE8D6", 1, true), new Bit("out", "Speaker", "\uE7F5", 1, true), new Bit("mic", "Microphone", "\uE720", 1, true), new Bit("apps", "Volume per app", "\uE71D", 1, true) };
        // Pure: what was kept, completed with what is new, without what no longer exists.
        internal static List<KeyValuePair<Bit, int>> Read(string kept, Bit[] all)
        {
            var l = new List<KeyValuePair<Bit, int>>(); foreach (string s in (kept ?? "").Split(',')) { int i = s.IndexOf(':'), n; if (i < 1 || !int.TryParse(s.Substring(i + 1), out n) || n < 0 || n > 2) continue; Bit b = all.FirstOrDefault(x => x.Id == s.Substring(0, i)); if (b != null && !l.Exists(x => x.Key == b)) l.Add(new KeyValuePair<Bit, int>(b, b.Wide && !b.Half ? Math.Min(1, n) : n)); }
            for (int i = 0; i < all.Length; i++) if (!l.Exists(x => x.Key == all[i])) { int at = i == 0 ? 0 : l.FindIndex(x => x.Key == all[i - 1]) + 1; l.Insert(at, new KeyValuePair<Bit, int>(all[i], all[i].Size)); } return l;
        }
        internal static string Write(List<KeyValuePair<Bit, int>> l) { return string.Join(",", l.Select(x => x.Key.Id + ":" + x.Value)); }

        // Four columns, as on a phone. spans: 1, 2 or 4 for each tile. A key fills the first hole after the last wide one; a wide one starts a row of its own. Gives column and row.
        internal static List<int[]> Flow(List<int> spans)
        {
            var rows = new List<bool[]>(); var at = new List<int[]>(); int top = 0; foreach (int s in spans)
            {
                if (s == 4) { rows.Add(new[] { true, true, true, true }); at.Add(new[] { 0, rows.Count - 1 }); top = rows.Count; continue; }
                for (int r = top; ; r++) { if (r == rows.Count) rows.Add(new bool[4]); int c = 0; for (; c + s <= 4; c += s) if (Enumerable.Range(c, s).All(k => !rows[r][k])) break; if (c + s > 4) continue; for (int k = 0; k < s; k++) rows[r][c + k] = true; at.Add(new[] { c, r }); break; }
            } return at;
        }

        static Bar Any() { return Application.Current == null ? null : Application.Current.Windows.OfType<Bar>().FirstOrDefault(); }
        internal static bool EditNext;   // the next panel opens in the state in which you arrange it
        static void Arrange(bool sound) { Bar b = Any(); if (App.Preview || b == null) return; EditNext = true; if (sound) AudioPanel.Toggle(b, b.M.Full.R - b.Px(220)); else QuickSettings.Toggle(b, b.M.Full.R - b.Px(110)); EditNext = false; }
        // Settings > Personalise > Panels: the way in for who looks there. The arranging itself happens in the panels.
        internal static void Page(SetPage p)
        {
            PanelSet k = Config.Now.Panels; p.Card(new SetLine("\uE713", "Arrange Controls", "Drag the tiles, make them larger or smaller, take them away or add more", SetTap.Button("Arrange", () => Arrange(false), 1)), new SetLine("\uE767", "Arrange the sound panel", "Put what you use most at the top", SetTap.Button("Arrange", () => Arrange(true), 1)));
            p.Card(new SetLine("\uE946", "In the panels themselves", "Hold a tile, or press the small pencil. The tiles start to wiggle, and then you can move them", null), new SetLine("\uE72C", "Back to normal", "Both panels as Halo made them", SetTap.Button("Put back", delegate { k.Gear = k.Audio = ""; p.View.Save(); }, 0)));
        }

        public static void Checks(Dictionary<string, Action> all)
        {
            all["panel-check"] = delegate
            {
                var o = new System.Text.StringBuilder(); int bad = 0; Action<string, bool> ok = (n, r) => { if (!r) bad++; o.AppendLine((r ? "ok    " : "FAIL  ") + n); };
                var l = Read("lock:2,net:0,nonsense:1,blue:9,lock:1,power:2", Gear); ok("kept order and sizes, nonsense out, the rest added", l[0].Key.Id == "lock" && l[0].Value == 2 && l.Find(x => x.Key.Id == "net").Value == 0 && Read("mic:2", Audio).Find(x => x.Key.Id == "mic").Value == 1 && l.Find(x => x.Key.Id == "power").Value == 2 && l.Count == Gear.Length && l.Select(x => x.Key).Distinct().Count() == l.Count); ok("written and read", Write(Read(Write(l), Gear)) == Write(l));
                var f = Flow(new List<int> { 2, 1, 2, 1, 4, 1 }); ok("a hole is filled, but never above a wide one", f[0][0] == 0 && f[1][0] == 2 && f[1][1] == 0 && f[2][1] == 1 && f[3][0] == 3 && f[3][1] == 0 && f[4][1] == 2 && f[5][1] == 3); var rnd = new Random(7); bool clear = true; for (int t = 0; t < 300; t++) { var s = Enumerable.Range(0, rnd.Next(1, 16)).Select(x => new[] { 1, 2, 4 }[rnd.Next(3)]).ToList(); var g = Flow(s); var used = new HashSet<int>(); for (int i = 0; i < s.Count; i++) for (int k = 0; k < s[i]; k++) if (g[i][0] + k > 3 || !used.Add(g[i][1] * 4 + g[i][0] + k)) clear = false; } ok("never two tiles on one place", clear); var std = Flow(Read("", Gear).Where(x => x.Value > 0).Select(x => x.Key.Wide ? 4 : x.Value).ToList()); ok("as Halo made it: four full rows of keys", std.Last()[1] == 6);
                string kept = ""; int fits = 0; var h = new PanelHost(Gear, () => kept, s => kept = s, (b, n) => b.Wide ? new Border { Height = 32 } : (FrameworkElement)new RingKey(b.Glyph, b.Name, null, () => true, delegate { }, null, n == 1), () => fits++); h.Width = 330; h.Measure(new Size(330, 3000)); h.Arrange(new Rect(0, 0, 330, h.DesiredSize.Height)); double high = h.DesiredSize.Height; h.Edit(true); h.Take("net"); ok("taken away", kept.Contains("net:0")); h.Give("net"); ok("and back, as large as it was made", kept.Contains("net:2") && kept.EndsWith("net:2")); h.Size("net"); ok("made small", kept.Contains("net:1")); h.Move("net", 0); ok("put in front", kept.StartsWith("net:1")); h.Edit(false); h.Measure(new Size(330, 3000)); ok("lower than before: " + high.ToString("0"), high > 200 && high < 460); ok("the panel was fitted each time", fits >= 5);
                kept = ""; var d = new PanelHost(Gear, () => kept, s => kept = s, (b, n) => b.Wide ? new Border { Height = 32 } : (FrameworkElement)new RingKey(b.Glyph, b.Name, null, () => true, delegate { }, null, n == 1), delegate { }); d.Width = 330; d.Edit(true); d.Measure(new Size(330, 3000)); d.Arrange(new Rect(0, 0, 330, d.DesiredSize.Height)); d.UpdateLayout();
                PanelItem net = d.Tiles.Order[0], power = d.Tiles.Order.Find(x => x.Bit.Id == "power"); Point from = new Point(net.At.X + 40, net.At.Y + 30), to = new Point(power.At.X + 60, power.At.Y + 10); bool stuck = true; net.Grab(from); for (int i = 1; i <= 20; i++) { var p = new Point(from.X + (to.X - from.X) * i / 20, from.Y + (to.Y - from.Y) * i / 20); System.Threading.Thread.Sleep(20); net.Pull(p); if (Math.Abs(net.Seen.X - (p.X - 40)) > 1 || Math.Abs(net.Seen.Y - (p.Y - 30)) > 1) stuck = false; }
                ok("dragged: the tile stays under the pointer all the way", stuck); System.Threading.Thread.Sleep(200); net.Pull(to); net.Drop(); d.UpdateLayout(); ok("dropped: it stands at its new place and that is kept", d.Tiles.Order.IndexOf(net) > 6 && kept.IndexOf("net:2") > kept.IndexOf("lock:")); ok("nothing got lost", d.Tiles.Order.Count == Gear.Count(b => b.Size > 0) && Read(kept, Gear).Count == Gear.Length);
                Action lay = delegate { d.InvalidateMeasure(); d.Tiles.InvalidateMeasure(); d.Measure(new Size(330, 3000)); d.Arrange(new Rect(0, 0, 330, d.DesiredSize.Height)); d.UpdateLayout(); }; Func<string, PanelItem> tile = id => d.Tiles.Order.Find(x => x.Bit.Id == id);
                PanelItem lk = tile("lock"); lay(); double small = lk.At.Width; lk.Hold(new Point(300, 300)); int turns = 0, before = lk.Value; for (int i = 1; i <= 60; i++) { lk.Stretch(new Point(300 + i, 300)); if (lk.Value != before) { turns++; before = lk.Value; } } lk.Free(); lay(); ok("pulled to the right: larger, once", lk.Value == 2 && turns == 1 && lk.At.Width > small * 1.9 && kept.Contains("lock:2") && tile("lock") == lk); lk.Hold(new Point(300, 300)); for (int i = 1; i <= 60; i++) lk.Stretch(new Point(300, 300 - i)); lk.Free(); lay(); ok("pulled up: small again", lk.Value == 1 && Math.Abs(lk.At.Width - small) < 1);
                d.Move("bright", 99); d.Move("sound", 99); foreach (string id in new[] { "sound", "bright" }) d.Size(id); lay(); ok("two sliders of half the width stand beside each other", tile("sound").At.Y == tile("bright").At.Y && tile("sound").At.Width < 170); ok("half is kept", Read(kept, Gear).Find(x => x.Key.Id == "sound").Value == 2); d.Size("sound"); lay(); ok("and all of the width again", tile("sound").At.Width > 320); foreach (Bit b in Gear.Where(x => tile(x.Id) != null)) { int v = tile(b.Id).Value; d.Size(b.Id); lay(); d.Size(b.Id); lay(); if (tile(b.Id).Value != v) ok(b.Id + " there and back", false); }
                // real clicks, as Windows would send them
                Action<UIElement> click = e => { foreach (RoutedEvent r in new[] { Mouse.MouseDownEvent, Mouse.MouseUpEvent }) e.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = r }); };
                int flips = 0; bool on = true; Func<SetToggle> sw = () => new SetToggle(() => on, v => { on = v; flips++; }); SetToggle beside = sw(), alone = sw(), free = sw(); var row = new SetLine("\uE962", "Beside a button", "x", Ui.Row(new Border { Width = 40 }, beside)); var plain = new SetLine("\uE962", "Alone in its row", "x", alone);
                click(beside); ok("a switch beside a button goes off, once", !on && flips == 1); click(beside); ok("and on again", on && flips == 2); click(alone); ok("a switch alone in its row: once", !on && flips == 3); click(plain); ok("a click on the row itself: once", on && flips == 4); click(free); ok("a loose switch: once", !on && flips == 5);
                Func<int, SetFold> list = n => new SetFold("\uE701", "Networks", "x", Enumerable.Range(0, n).Select(i => (UIElement)new SetLine(null, "Net " + i, null, null)).Concat(new UIElement[] { new SetLine(null, "Look again", null, null) }).ToArray()); SetFold nets = list(12); nets.Open(true); SetFold more = nets.Folds.Single(); ok("the rest has its own button", more.Head.Title.Text == "Show 5 more"); ok("Look again stays in sight", nets.Inside.Last().Title.Text == "Look again");
                more.Open(true); nets.Measure(new Size(600, 9000)); nets.Arrange(new Rect(0, 0, 600, nets.DesiredSize.Height)); double head = more.Head.TranslatePoint(new Point(), nets).Y, last = more.Inside.Last().TranslatePoint(new Point(), nets).Y; ok("open: Show less, below all of it", more.Head.Title.Text == "Show less" && head > last); double tall = nets.DesiredSize.Height; click(more.Head); nets.UpdateLayout(); nets.InvalidateMeasure(); nets.Measure(new Size(600, 9000)); ok("closed again: Show 5 more, and shorter", !more.Opened && more.Head.Title.Text == "Show 5 more" && nets.DesiredSize.Height < tall - 200); o.AppendLine("      " + tall + " to " + nets.DesiredSize.Height); ok("a short list has no button", !list(9).Folds.Any());
                o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); System.IO.File.WriteAllText(System.IO.Path.Combine(App.outDir, "panel-check.txt"), o.ToString());
            };
            all["set-panels"] = delegate { if (App.Asked("set-panels")) SettingsTest.Shoot(1060, 560, "set-panels", v => v.Go("look", "Panels"), "#8AB4FF"); };
        }
    }

    // One tile. While you arrange: it wiggles, a minus takes it away, the corner changes its size, and it goes where you drag it.
    class PanelItem : Grid
    {
        public readonly PanelParts.Bit Bit; public PanelHost Host; public int Value; public Rect At; public bool Placed; readonly PanelHost host; readonly Grid body = new Grid(); readonly RotateTransform turn = new RotateTransform(); readonly ScaleTransform zoom = new ScaleTransform(1, 1); readonly TranslateTransform go = new TranslateTransform(); Border cover; FrameworkElement minus, corner; readonly DispatcherTimer hold = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(480) }; bool swallow, drag; Point down; static readonly Random dice = new Random();
        public int Span { get { return Bit.Span(Value); } } bool Can { get { return !Bit.Wide || Bit.Half; } }
        public PanelItem(PanelHost h, PanelParts.Bit b, int value, FrameworkElement content)
        {
            host = h; Bit = b; Value = value; body.RenderTransformOrigin = new Point(0.5, 0.5); body.RenderTransform = turn; Children.Add(body); Remake(value, content); RenderTransformOrigin = new Point(0.5, 0.5); var g = new TransformGroup(); g.Children.Add(zoom); g.Children.Add(go); RenderTransform = g;
            hold.Tick += delegate { hold.Stop(); if (host.Editing || Mouse.LeftButton != MouseButtonState.Pressed) return; swallow = true; host.Edit(true); };
            if (!b.Wide) { PreviewMouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { if (host.Editing) return; swallow = false; down = e.GetPosition(host); hold.Start(); }; PreviewMouseMove += delegate(object s, MouseEventArgs e) { if (hold.IsEnabled && (e.GetPosition(host) - down).Length > 6) hold.Stop(); }; PreviewMouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { hold.Stop(); if (swallow) { swallow = false; e.Handled = true; if (Mouse.Captured != null) Mouse.Captured.ReleaseMouseCapture(); } }; MouseLeave += delegate { hold.Stop(); }; }
        }
        public FrameworkElement Content { get; private set; }
        // Another size: the same tile, with what belongs to that size.
        public void Remake(int value, FrameworkElement content) { Value = value; body.Children.Clear(); Content = content; body.Children.Add(content); if (App.Preview) return; body.BeginAnimation(OpacityProperty, new DoubleAnimation(0.35, 1, TimeSpan.FromMilliseconds(200))); }
        // The grip in the corner, as on a phone: pull it, or click it.
        FrameworkElement Grip()
        {
            var arc = new System.Windows.Shapes.Path { Data = Geometry.Parse("M 19,5 L 19,8 A 11,11 0 0 1 8,19 L 5,19"), Stroke = Ui.White, StrokeThickness = 4, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, IsHitTestVisible = false }; var g = new Border { Width = 34, Height = 34, Background = Ui.Clear, Cursor = Cursors.SizeNWSE, Child = arc, Padding = new Thickness(12, 12, 0, 0), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 0), ToolTip = SetPaint.Tip("Pull, or click, to make it larger or smaller") };
            g.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Hold(e.GetPosition(host)); g.CaptureMouse(); }; g.MouseMove += delegate(object s, MouseEventArgs e) { if (g.IsMouseCaptured) Stretch(e.GetPosition(host)); }; g.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; bool mine = g.IsMouseCaptured; g.ReleaseMouseCapture(); if (mine && !pulled) host.Size(Bit.Id); Free(); }; g.LostMouseCapture += delegate { Free(); }; return g;
        }
        Point held; bool pulled; const double Step = 26;
        internal void Hold(Point p) { held = p; pulled = false; }
        // To the right or down is larger. After each change it counts again from there, so it never jumps to and fro.
        internal void Stretch(Point p)
        {
            double x = p.X - held.X, y = p.Y - held.Y, d = Math.Abs(x) >= Math.Abs(y) ? x : y; if (Math.Abs(d) > 4) pulled = true; if (!pulled) return; int other = Value == 2 ? 1 : 2; bool larger = Bit.Span(other) > Span; if (larger ? d > Step : d < -Step) { host.Size(Bit.Id); held = p; d = 0; }
            zoom.BeginAnimation(ScaleTransform.ScaleXProperty, null); zoom.BeginAnimation(ScaleTransform.ScaleYProperty, null); zoom.ScaleX = zoom.ScaleY = 1 + Math.Max(-Step, Math.Min(Step, d)) / 420;
        }
        internal void Free() { if (!pulled) return; pulled = false; Zoom(1); }
        static Border Badge(string glyph, Action act, string tip) { var t = Ui.I(glyph, 8); t.Foreground = Ui.B(255, 24, 26, 34); t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; var b = new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(9), Background = Ui.B(240, 236, 238, 244), Child = t, Cursor = Cursors.Hand, ToolTip = SetPaint.Tip(tip) }; b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; }; b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; act(); }; return b; }
        public void Edit(bool on)
        {
            if (on == (cover != null)) return; if (!on) { Children.Remove(cover); Children.Remove(minus); if (corner != null) Children.Remove(corner); cover = null; minus = corner = null; turn.BeginAnimation(RotateTransform.AngleProperty, null); turn.Angle = 0; return; }
            bool empty = Content.Visibility != Visibility.Visible; cover = new Border { Background = Ui.Clear, Cursor = Cursors.SizeAll }; if (empty) cover.Child = QuickTiles.Plate(Ui.Row(Ui.I(Bit.Glyph, 15).At(4, 0, 10, 0), Ui.T(Bit.Name + ", when it plays", 13, Ui.Dim, false)), 12); Children.Add(cover); minus = Badge("\uE738", () => host.Take(Bit.Id), "Take away"); minus.HorizontalAlignment = HorizontalAlignment.Left; minus.VerticalAlignment = VerticalAlignment.Top; minus.Margin = new Thickness(-1, -4, 0, 0); Children.Add(minus);
            if (Can) { corner = Grip(); Children.Add(corner); }
            if (Config.Now.AnimationMs > 0 && !App.Preview) { double a = Bit.Wide ? 0.35 : Value == 2 ? 0.7 : 1.3; turn.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(-a, a, TimeSpan.FromMilliseconds(118 + dice.Next(34))) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, BeginTime = TimeSpan.FromMilliseconds(-dice.Next(200)), EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } }); }
            cover.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Grab(e.GetPosition(host.Tiles)); cover.CaptureMouse(); };
            cover.MouseMove += delegate(object s, MouseEventArgs e) { if (cover != null && cover.IsMouseCaptured) Pull(e.GetPosition(host.Tiles)); };
            cover.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; if (cover != null) cover.ReleaseMouseCapture(); }; cover.LostMouseCapture += delegate { Drop(); };
        }
        internal void Grab(Point p) { drag = false; down = p; start = At; }
        internal void Pull(Point p) { if (!drag) { if ((p - down).Length < 4) return; drag = true; Panel.SetZIndex(this, 9); Zoom(1.05); } go.BeginAnimation(TranslateTransform.XProperty, null); go.BeginAnimation(TranslateTransform.YProperty, null); host.Over(this, p); go.X = p.X - down.X + start.X - At.X; go.Y = p.Y - down.Y + start.Y - At.Y; }
        internal void Drop() { if (!drag) return; drag = false; Zoom(1); Slide(go.X, go.Y); Panel.SetZIndex(this, 0); host.Dropped(); }
        internal Point Seen { get { return new Point(At.X + go.X, At.Y + go.Y); } }   // where you see it now
        Rect start; void Zoom(double to) { zoom.BeginAnimation(ScaleTransform.ScaleXProperty, Ui.Ease(to, 140)); zoom.BeginAnimation(ScaleTransform.ScaleYProperty, Ui.Ease(to, 140)); }
        // Its place has changed: it glides there from where it was.
        public void Went(Rect to) { Rect was = At; At = to; if (!Placed) { Placed = true; return; } if (Config.Now.AnimationMs == 0 || App.Preview) return; if (Math.Abs(was.Width - to.Width) > 1) body.BeginAnimation(MarginProperty, new ThicknessAnimation(new Thickness(0, 0, to.Width - was.Width, 0), new Thickness(0), TimeSpan.FromMilliseconds(240)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }); if (drag || was.X == to.X && was.Y == to.Y) return; Slide(was.X - to.X + go.X, was.Y - to.Y + go.Y); }
        void Slide(double x, double y) { var a = new DoubleAnimation(x, 0, TimeSpan.FromMilliseconds(230)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }; var b = a.Clone(); b.From = y; go.X = go.Y = 0; go.BeginAnimation(TranslateTransform.XProperty, a); go.BeginAnimation(TranslateTransform.YProperty, b); }
    }

    class PanelTiles : Panel
    {
        public const double Gap = 8, Key = 60; public List<PanelItem> Order = new List<PanelItem>(); readonly List<Rect> rects = new List<Rect>();
        protected override Size MeasureOverride(Size a)
        {
            double w = double.IsInfinity(a.Width) ? 330 : a.Width, cell = (w - 3 * Gap) / 4; rects.Clear(); var l = Shown(); var at = PanelParts.Flow(l.Select(x => x.Span).ToList()); var high = new Dictionary<int, double>(); for (int i = 0; i < l.Count; i++) { double s = l[i].Span * cell + (l[i].Span - 1) * Gap; bool all = l[i].Span == 4; l[i].Measure(new Size(s, all ? double.PositiveInfinity : Key)); high[at[i][1]] = all ? l[i].DesiredSize.Height : Key; }
            var tops = new Dictionary<int, double>(); double y = 0; foreach (int r in high.Keys.OrderBy(x => x)) { tops[r] = y; y += high[r] + Gap; } for (int i = 0; i < l.Count; i++) rects.Add(new Rect(at[i][0] * (cell + Gap), tops[at[i][1]], l[i].Span * cell + (l[i].Span - 1) * Gap, high[at[i][1]])); return new Size(w, Math.Max(0, y - Gap));
        }
        List<PanelItem> Shown() { return Order.Where(x => x.Content.Visibility == Visibility.Visible || x.Host.Editing).ToList(); }
        protected override Size ArrangeOverride(Size a) { var l = Shown(); foreach (PanelItem x in Order.Except(l)) { x.Arrange(new Rect(0, 0, 0, 0)); x.Placed = false; } for (int i = 0; i < l.Count && i < rects.Count; i++) { l[i].Arrange(rects[i]); l[i].Went(rects[i]); } return a; }
    }

    // The tiles, and below them what you can add.
    class PanelHost : StackPanel
    {
        readonly PanelParts.Bit[] all; readonly Action<string> set; readonly Func<PanelParts.Bit, int, FrameworkElement> make; readonly Action refit; readonly List<KeyValuePair<PanelParts.Bit, int>> order; public readonly PanelTiles Tiles = new PanelTiles(); readonly StackPanel tray = new StackPanel { Visibility = Visibility.Collapsed }; int moved; public bool Editing { get; private set; } public Action Turned;
        public PanelHost(PanelParts.Bit[] bits, Func<string> get, Action<string> put, Func<PanelParts.Bit, int, FrameworkElement> how, Action fit) { all = bits; set = put; make = how; refit = fit; order = PanelParts.Read(get(), bits); Children.Add(Tiles); Children.Add(tray); foreach (var x in order) if (x.Value > 0) Put(x.Key, x.Value); Sort(); }
        PanelItem Item(string id) { return Tiles.Order.Find(x => x.Bit.Id == id); }
        FrameworkElement Made(PanelParts.Bit b, int value) { FrameworkElement e = make(b, value); return b.Wide ? e : QuickTiles.Plate(e, value == 2 ? 6 : 2); }
        PanelItem Put(PanelParts.Bit b, int value) { var i = new PanelItem(this, b, value, Made(b, value)) { Host = this }; Tiles.Children.Add(i); Tiles.Order.Add(i); return i; }
        void Sort() { Tiles.Order = Tiles.Order.OrderBy(x => order.FindIndex(y => y.Key == x.Bit)).ToList(); Tiles.InvalidateMeasure(); Tiles.InvalidateArrange(); }
        readonly DispatcherTimer save = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };   // kept right away, not only after Done
        void Keep() { set(PanelParts.Write(order)); if (!App.Preview) { save.Stop(); save.Tick -= Saved; save.Tick += Saved; save.Start(); } Sort(); if (Editing) Tray(); refit(); }
        public void Edit(bool on) { if (Editing == on) return; Editing = on; foreach (PanelItem i in Tiles.Order) i.Edit(on); Tray(); if (on && !App.Preview) KeySound.Ui("on"); Tiles.InvalidateMeasure(); if (Turned != null) Turned(); refit(); }
        void Saved(object s, EventArgs e) { save.Stop(); Config.Save(); }
        void Value(string id, int v, bool last) { int i = order.FindIndex(x => x.Key.Id == id); if (i < 0) return; var b = order[i].Key; order.RemoveAt(i); order.Insert(last ? order.Count : i, new KeyValuePair<PanelParts.Bit, int>(b, v)); }
        public void Take(string id) { PanelItem i = Item(id); if (i == null) return; Value(id, 0, false); Tiles.Order.Remove(i); Tiles.Children.Remove(i); Keep(); }
        public void Give(string id) { PanelParts.Bit b = all.First(x => x.Id == id); if (Item(id) != null) return; int v = Math.Max(1, b.Size); Value(id, v, true); Put(b, v).Edit(Editing); Keep(); }
        public void Size(string id) { PanelItem i = Item(id); if (i == null || i.Bit.Wide && !i.Bit.Half) return; int v = i.Value == 2 ? 1 : 2; Value(id, v, false); i.Remake(v, Made(i.Bit, v)); Keep(); if (!App.Preview) KeySound.Ui("on"); }
        public void Move(string id, int to) { PanelItem i = Item(id); if (i == null) return; var l = Tiles.Order; l.Remove(i); l.Insert(Math.Max(0, Math.Min(l.Count, to)), i); var hidden = order.Where(x => x.Value == 0).ToList(); order.Clear(); order.AddRange(l.Select(x => new KeyValuePair<PanelParts.Bit, int>(x.Bit, x.Value))); order.AddRange(hidden); Keep(); }
        // While dragging: the tile under the pointer makes room.
        internal void Over(PanelItem i, Point p) { if (unchecked(Environment.TickCount - moved) < 170) return; PanelItem on = Tiles.Order.Find(x => x != i && x.Placed && x.At.Contains(p)); if (on == null) return; moved = Environment.TickCount; Move(i.Bit.Id, Tiles.Order.IndexOf(on)); Tiles.UpdateLayout(); }
        internal void Dropped() { if (!App.Preview) { Config.Save(); KeySound.Ui("off"); } }
        void Tray()
        {
            tray.Children.Clear(); tray.Visibility = Editing ? Visibility.Visible : Visibility.Collapsed; if (!Editing) { if (!App.Preview) Config.Save(); return; } var gone = order.Where(x => x.Value == 0).Select(x => x.Key).ToList(); tray.Children.Add(Ui.T(gone.Count == 0 ? "Everything is in your panel" : "Add", 12, Ui.Dim, true).At(4, 12, 0, 6)); var w = new WrapPanel(); foreach (PanelParts.Bit b in gone) { string id = b.Id; w.Children.Add(new SetTap(Ui.Row(Ui.I("\uE710", 10).At(0, 1, 8, 0), Ui.T(b.Name, 12.5, null, false)), () => Give(id), 0, 24) { Padding = new Thickness(11, 6, 12, 7), Margin = new Thickness(0, 0, 6, 6), CornerRadius = new CornerRadius(14) }); } tray.Children.Add(w);
        }
        // At the top of a panel: a pencil, and Done while you arrange.
        public FrameworkElement Pencil(FrameworkElement usual)
        {
            var done = SetTap.Button("Done", () => Edit(false), 1); var pen = new SetTap(SetPaint.Icon("\uE70F", 12, Ui.Dim), () => Edit(true), 1, 24) { Padding = new Thickness(8, 5, 8, 6), ToolTip = SetPaint.Tip("Arrange this panel. Holding a tile does it too"), VerticalAlignment = VerticalAlignment.Center }; System.Windows.Automation.AutomationProperties.SetName(pen, "Arrange this panel"); var r = Ui.Row(pen); if (usual != null) r.Children.Add(usual); r.Children.Add(done); Action draw = delegate { done.Visibility = Editing ? Visibility.Visible : Visibility.Collapsed; pen.Visibility = Editing ? Visibility.Collapsed : Visibility.Visible; if (usual != null) usual.Visibility = pen.Visibility; }; draw(); Turned += draw; return r;
        }
    }
}

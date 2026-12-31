using System; using System.Collections.Generic; using System.Linq; using System.Windows; using System.Windows.Controls; using System.Windows.Interop; using System.Windows.Media; using System.Windows.Threading;
namespace Halo
{
    // Draws a living look with WPF. Brushes, pens and shapes that come back are kept, so a picture hardly makes anything new: that is what keeps it smooth.
    class SkinInk : ISkinInk
    {
        // Two generations: what was not used for a long time falls out, without starting all over.
        class Memory<T> where T : class { Dictionary<ulong, T> now = new Dictionary<ulong, T>(), old = new Dictionary<ulong, T>(); public T Get(ulong k) { T v; if (now.TryGetValue(k, out v)) return v; if (old.TryGetValue(k, out v)) { now[k] = v; return v; } return null; } public T Put(ulong k, T v) { if (now.Count >= 900) { old = now; now = new Dictionary<ulong, T>(); } now[k] = v; return v; } public void Clear() { now.Clear(); old.Clear(); } }
        static readonly Memory<Brush> brushes = new Memory<Brush>(); static readonly Memory<Pen> pens = new Memory<Pen>(); static readonly Dictionary<double[], Geometry> shapes = new Dictionary<double[], Geometry>(); public static void Forget() { brushes.Clear(); pens.Clear(); shapes.Clear(); }
        readonly DrawingContext d; ulong key; public SkinInk(DrawingContext x) { d = x; }
        static Color Of(uint c) { return Color.FromArgb((byte)(c >> 24), (byte)(c >> 16), (byte)(c >> 8), (byte)c); }
        static uint Near(uint c) { uint o = 0; for (int s = 0; s < 32; s += 8) o |= Math.Min(255, ((c >> s & 255) + 2) & 0x1FC) << s; return (c >> 24) == 0 ? c & 0xFFFFFF : o; }   // steps of four: too small to see, and most brushes come back
        void Mix(long v) { unchecked { key = (key ^ (ulong)v) * 1099511628211UL; key ^= key >> 29; } }
        Brush B(Hue h, double x, double y, double w, double t)   // for something with these bounds; w 0: unknown
        {
            key = 14695981039346656037UL; Mix(h.Kind); if (h.Kind == 0) { uint c = Near(h.C[0]); Mix(c); Brush s = brushes.Get(key); if (s != null) return s; s = new SolidColorBrush(Of(c)); s.Freeze(); return brushes.Put(key, s); }
            // Told as parts of the shape, a brush fits every place that the shape goes to
            double a = h.X0, b = h.Y0, c0 = h.X1, c1 = h.Kind == 2 ? h.X1 : h.Y1; bool part = w > 0 && t > 0 && (h.Kind == 2 || h.X0 == h.X1 || h.Y0 == h.Y1); if (part)
            {
                Func<double, double, double> cut = (v, size) => { double q = Math.Round(v / size * 128) / 128; if (Math.Abs(q * size - v) > 0.2) part = false; return q; }; bool two = h.Kind == 2; double e = cut(h.X0 - x, w), f = cut(h.Y0 - y, t), g0 = cut(two ? h.X1 : h.X1 - x, w), g1 = cut(two ? h.X1 : h.Y1 - y, t); if (two && (g0 <= 0 || g1 <= 0)) part = false; if (part) { a = e; b = f; c0 = g0; c1 = g1; }
            }
            Mix(part ? 1 : 2); Mix((long)(a * 128)); Mix((long)(b * 128)); Mix((long)(c0 * 128)); Mix((long)(c1 * 128)); for (int i = 0; i < h.C.Length; i++) { Mix(Near(h.C[i])); Mix((long)(h.At[i] * 1000)); } Brush k = brushes.Get(key); if (k != null) return k;
            GradientBrush g; if (h.Kind == 1) g = new LinearGradientBrush { StartPoint = new Point(a, b), EndPoint = new Point(c0, c1) }; else g = new RadialGradientBrush { Center = new Point(a, b), GradientOrigin = new Point(a, b), RadiusX = c0, RadiusY = c1 }; g.MappingMode = part ? BrushMappingMode.RelativeToBoundingBox : BrushMappingMode.Absolute; for (int i = 0; i < h.C.Length; i++) g.GradientStops.Add(new GradientStop(Of(Near(h.C[i])), h.At[i])); g.Freeze(); return brushes.Put(key, g);
        }
        Pen P(Hue h, double t) { Brush b = B(h, 0, 0, 0, 0); Mix((long)(t * 20)); Pen p = pens.Get(key); if (p != null) return p; p = new Pen(b, Math.Round(t * 20) / 20); p.Freeze(); return pens.Put(key, p); }
        public void Box(double x, double y, double w, double h, double r, Hue c) { if (w > 0 && h > 0) d.DrawRoundedRectangle(B(c, x, y, w, h), null, new Rect(x, y, w, h), r, r); }
        public void Edge(double x, double y, double w, double h, double r, double t, Hue c) { if (w > 0 && h > 0) d.DrawRoundedRectangle(null, P(c, t), new Rect(x, y, w, h), r, r); }
        public void Dot(double x, double y, double a, double b, Hue c) { if (a > 0 && b > 0) d.DrawEllipse(B(c, x - a, y - b, 2 * a, 2 * b), null, new Point(x, y), a, b); }
        static Geometry Line(double[] p, bool smooth, bool fill)
        {
            var g = new StreamGeometry(); int n = p.Length / 2; Func<int, Point> at = i => { i = Math.Max(0, Math.Min(n - 1, i)); return new Point(p[i * 2], p[i * 2 + 1]); };
            using (StreamGeometryContext s = g.Open()) { s.BeginFigure(at(0), fill, fill); for (int i = 0; i < n - 1; i++) if (!smooth) s.LineTo(at(i + 1), true, true); else { Point a = at(i - 1), b = at(i), e = at(i + 1), f = at(i + 2); s.BezierTo(new Point(b.X + (e.X - a.X) / 6, b.Y + (e.Y - a.Y) / 6), new Point(e.X - (f.X - b.X) / 6, e.Y - (f.Y - b.Y) / 6), e, true, true); } } g.Freeze(); return g;
        }
        public void Way(double[] p, bool smooth, double t, Hue c) { if (p.Length == 4 && t > 0) { d.DrawLine(P(c, t), new Point(p[0], p[1]), new Point(p[2], p[3])); return; } Geometry g = Line(p, smooth, t <= 0); if (t <= 0) d.DrawGeometry(B(c, 0, 0, 0, 0), null, g); else d.DrawGeometry(null, P(c, t), g); }
        public void Stamp(double[] q, bool smooth, double x, double y, double sx, double sy, double turn, double t, Hue c)
        {
            Geometry g; if (!shapes.TryGetValue(q, out g)) shapes[q] = g = Line(q, smooth, true); double a = Math.Cos(turn), b = Math.Sin(turn); var m = new MatrixTransform(a * sx, b * sx, -b * sy, a * sy, x, y); m.Freeze(); d.PushTransform(m); if (t <= 0) d.DrawGeometry(B(c, 0, 0, 0, 0), null, g); else d.DrawGeometry(null, Fine(c, t), g); d.Pop();
        }
        Pen Fine(Hue h, double t) { Brush b = B(h, 0, 0, 0, 0); long k = (long)(t * 500); Mix(k + 1000000); Pen p = pens.Get(key); if (p != null) return p; p = new Pen(b, Math.Max(1, k) / 500.0); p.Freeze(); return pens.Put(key, p); }
    }

    // The beat of everything that moves here: with the pictures of the screen, and about 60 to 80 of them a second. On a faster screen it takes every second or third one, never an uneven number.
    static class SkinBeat
    {
        static readonly List<Action<double>> on = new List<Action<double>>(); static readonly EventHandler tick = Tick; static double last, gap = 1 / 60.0, drawn; static int count; public static int Turn;   // which picture this is: whatever moves at half the rate does it in the same ones
        public static void Add(Action<double> a) { if (on.Contains(a)) return; on.Add(a); if (on.Count == 1) { last = drawn = Pulse.Seconds; Pulse.Tick += tick; } } public static void Remove(Action<double> a) { if (on.Remove(a) && on.Count == 0) Pulse.Tick -= tick; }
        internal static int Every(double gap) { return Math.Max(1, (int)Math.Ceiling(0.0099 / Math.Max(0.001, gap))); }
        static void Tick(object s, EventArgs e) { double now = Pulse.Seconds, d = now - last; last = now; if (d > 0.002 && d < 0.04) gap += (d - gap) * 0.05; if (++count < Every(gap)) return; count = 0; Turn = Turn + 1 & 0xFFFFFF; double dt = Math.Min(0.05, now - drawn); drawn = now; foreach (Action<double> a in on.ToArray()) if (on.Contains(a)) try { a(dt); } catch (Exception x) { Remove(a); Log.Write("a look stopped: " + x); } }
    }

    // Living looks: what lies on the glass of every bar, dock, panel and window of Halo. Behind the words, so nothing gets harder to read, and only as long as somebody can see it.
    static class Skins
    {
        class Coat { public Window W; public IntPtr H; public readonly DrawingGroup G = new DrawingGroup(), Rest = new DrawingGroup(), Live = new DrawingGroup(); public DrawingBrush B; public double Time, Speed, Cost, Rw, Rh, Rr; public Skin Rs; public bool Owed; public Skin S; public int Seed; public double At = -9, Px = -1e6, Py = -1e6; public bool Lit; public Action Off; }
        static readonly Dictionary<IntPtr, Coat> coats = new Dictionary<IntPtr, Coat>(); static readonly HashSet<IntPtr> known = new HashSet<IntPtr>(); static DispatcherTimer beat; static readonly Action<double> step = Step; static int seeds; static POINT was;  static bool broken;
        static readonly HashSet<IntPtr> held = new HashSet<IntPtr>(); // A window that glides keeps its picture; the theme goes on when it has arrived.
        public static void Hold(IntPtr h, bool on) { if (on) held.Add(h); else held.Remove(h); }
        public static Skin Now { get { return SkinArt.Find(Config.Now.Theme.Skin); } }
        static bool Skips(Window w) { string n = w.GetType().Name; return w.AllowsTransparency || n == "Overview" || n == "DropPreview"; }
        // From N.GlassRaw, on every thread and often: quick when there is nothing to do.
        public static void Dress(IntPtr h)
        {
            if (App.Preview || broken) return; Application a = Application.Current; if (a == null || !a.Dispatcher.CheckAccess()) return; known.Add(h); Skin s = Now; Coat c; coats.TryGetValue(h, out c); if (s == null && c == null || c != null && c.S == s) return;
            try { if (s == null) { Off(c); return; } if (!Round.Works) return; if (c == null) { Window w = Round.Of(h); if (w == null || Skips(w)) return; c = On(w, h); } c.S = s; Draw(c); if (beat == null) { beat = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(90) }; beat.Tick += delegate { try { Beat(); } catch (Exception e) { beat.Stop(); broken = true; Log.Write("looks stopped: " + e); } }; } beat.Start(); }
            catch (Exception e) { broken = true; Log.Write("looks: " + e); }
        }
        static Coat On(Window w, IntPtr h)
        {
            var c = new Coat { W = w, H = h, Seed = ++seeds, Time = 40 + 17 * (seeds % 9) }; c.G.Children.Add(c.Rest); c.G.Children.Add(c.Live); c.B = new DrawingBrush(c.G) { Stretch = Stretch.None, TileMode = TileMode.None, ViewboxUnits = BrushMappingMode.Absolute, ViewportUnits = BrushMappingMode.Absolute }; w.Background = c.B; coats[h] = c;
            SizeChangedEventHandler size = delegate { if (coats.ContainsKey(h)) Draw(c); }; EventHandler gone = null; gone = delegate { c.Off(); coats.Remove(h); known.Remove(h); }; w.SizeChanged += size; w.Closed += gone; c.Off = delegate { w.SizeChanged -= size; w.Closed -= gone; }; return c;
        }
        static void Off(Coat c) { c.Off(); coats.Remove(c.H); c.W.Background = Brushes.Transparent; if (coats.Count == 0) { if (beat != null) beat.Stop(); SkinBeat.Remove(step); SkinInk.Forget(); } }
        // After a choice: every open window follows at once.
        public static void Refresh() { broken = false; foreach (IntPtr h in known.ToList()) if (N.IsWindow(h)) Dress(h); else { known.Remove(h); coats.Remove(h); } }
        static double Corner(Window w) { if (w.WindowState == WindowState.Maximized) return 0; var g = w as GlassWindow; if (g != null && g.Radius == 0) return 0; if (g != null && g.Radius > 8) return g.Radius; int c = Config.Now.Theme.Corners; return c == 0 ? 0 : c == 1 ? 4 : 8; }
        static void Draw(Coat c)
        {
            double w = c.W.ActualWidth, h = c.W.ActualHeight; if (w < 4 || h < 4 || c.S == null) return; bool strip = c.W is Bar && ((GlassWindow)c.W).Radius == 0; double r = Corner(c.W); double from = Pulse.Seconds; Func<DrawingContext, SkinPen> pen = d => new SkinPen { I = new SkinInk(d), W = w, H = h, R = r, T = c.Time, Px = c.Px, Py = c.Py, Seed = c.Seed, Strip = strip, Low = strip && Bar.Low };
            if (c.Rs != c.S || c.Rw != w || c.Rh != h || c.Rr != r) { c.Rs = c.S; c.Rw = w; c.Rh = h; c.Rr = r; c.B.Viewbox = c.B.Viewport = new Rect(0, 0, w, h); var clip = new RectangleGeometry(new Rect(0, 0, w, h), r, r); clip.Freeze(); c.G.ClipGeometry = clip; using (DrawingContext d = c.Rest.Open()) if (c.S.Still != null) c.S.Still(pen(d)); }
            using (DrawingContext d = c.Live.Open()) c.S.Draw(pen(d)); c.At = Pulse.Seconds; c.Cost += ((c.At - from) * 1000 - c.Cost) * 0.1;
        }
        // 0 not now, else the shortest time between two pictures in ms. fixture: the bar and the dock, that are always there.
        internal static int Pace(bool moves, int motion, bool fixture, bool near, bool front, double area) { return !moves || motion == 0 ? 0 : near || !fixture && front ? (area > 420000 ? 2 : 1) : motion == 2 ? 2 : 0; }   // a large window full of things is painted again as a whole for each picture: half as many
        // How many beats lie between two pictures: a look that takes long on this PC gets fewer, so the rest of Halo stays quick.
        internal static int Gap(int pace, double cost) { return (pace == 2 ? 2 : 1) * (cost > 7 ? 3 : cost > 3.5 ? 2 : 1); }
        static bool Seen(Coat c) { if (!c.W.IsVisible || c.W.WindowState == WindowState.Minimized) return false; var g = c.W as GlassWindow; return g == null || g.Alpha > 0; }
        static int Look(Coat c, int motion, POINT p, out bool near, out RECT r) { near = false; r = N.Rect(c.H); if (held.Contains(c.H) || !Seen(c) || r.W < 4 || r.L < -15000) return 0; int m = (int)(150 * r.W / Math.Max(1, c.W.ActualWidth)); near = motion > 0 && (c.W is GlassWindow || c.W.IsActive) && p.X > r.L - m && p.X < r.R + m && p.Y > r.T - m && p.Y < r.B + m; return Pace(c.S.Moves, motion, c.W is Bar || c.W.GetType().Name == "Plate", near, c.W is GlassWindow || c.W.IsActive, c.W.ActualWidth * c.W.ActualHeight); }
        static int Motion { get { return Easy.On || Config.Now.AnimationMs == 0 || App.Tiler == null || App.Tiler.Playing() ? 0 : Config.Now.Theme.SkinMove; } }
        static int motion;
        // At rest: a look a few times a second whether something has to move. While it moves, Step follows the screen.
        static void Beat()
        {
            if (coats.Count == 0) { beat.Stop(); return; } motion = Motion; POINT p; N.GetCursorPos(out p); foreach (Coat c in coats.Values) { bool near; RECT r; if (Look(c, motion, p, out near, out r) > 0 || near || c.Lit || c.Speed > 0) { SkinBeat.Add(step); return; } } if ((int)beat.Interval.TotalMilliseconds != 90) beat.Interval = TimeSpan.FromMilliseconds(90);
        }
        static void Step(double dt)
        {
            POINT p; N.GetCursorPos(out p); bool moved = p.X != was.X || p.Y != was.Y, any = false; was = p; foreach (Coat c in coats.Values.ToList())
            {
                bool near; RECT r; int pace = Look(c, motion, p, out near, out r); if (held.Contains(c.H)) { any = true; continue; } if (!Seen(c)) { c.Speed = 0; continue; } bool light = near ? moved || !c.Lit : c.Lit; c.Lit = near; if (light) { c.Owed = true; double k = r.W / Math.Max(1, c.W.ActualWidth); c.Px = near ? (p.X - r.L) / k : -1e6; c.Py = near ? (p.Y - r.T) / k : -1e6; }
                // It has a clock of its own, that starts and stops softly: nothing jumps after a rest.
                double to = pace > 0 ? 1 : 0; c.Speed += (to - c.Speed) * (1 - Math.Exp(-dt * 3.2)); if (to == 0 && c.Speed < 0.02) c.Speed = 0; c.Time += dt * c.Speed; if (c.Time > 90000) c.Time = 40; if (c.Owed || c.Speed > 0) any = true; else continue; if (SkinBeat.Turn % Gap(pace, c.Cost) != 0) continue; c.Owed = false; Draw(c);
            }
            if (!any) SkinBeat.Remove(step);
        }

        public static void Use(Skin s) { Config k = Config.Now; if (s == null) { Themes.Apply("halo"); return; } Set(k, s); if (App.Preview) return; Config.Save(); SetPaint.Glide(); Themes.Paint(true); Refresh(); }
        internal static void Set(Config k, Skin s) { k.Accent = s.Accent; k.Theme.Tint = s.Tint; k.Theme.Glass = s.Glass; k.Theme.Corners = s.Corners; k.Theme.Skin = s.Id; }

        // ---- Settings > Personalise > Living looks
        internal static void Page(SetPage p)
        {
            LookPicture big = LookTabs.Head(p, 1); DeskStyle now = Styles.Now(); string on = Config.Now.Theme.Skin; var grid = new SetTiles { Least = 236, Gap = 12 }; var list = new List<Skin> { null }; list.AddRange(SkinArt.All);
            foreach (Skin x in list)
            {
                Skin s = x; DeskStyle look = LookTabs.With(s); bool me = (s == null ? "" : s.Id) == on; var card = new Border { Child = Ui.Col(new LookPicture(look, 470, false) { Height = 146 }, Ui.T(s == null ? "Plain" : s.Name, 14, null, true).At(4, 10, 4, 0), SetPaint.Wrap(s == null ? "Calm glass that stands still, in your own colours" : s.What, 12, SetPaint.Quiet, false).At(4, 3, 4, 4)), Padding = new Thickness(7), CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1.5), BorderBrush = me ? (Brush)SetPaint.Accent : SetHalo.Rim, Background = SetHalo.Glass };
                var tap = new SetTap(card, delegate { if (s == null && on == "") return; Use(s); Config.Now.Theme.Keep = s != null; if (!App.Preview) Config.Save(); p.View.Again(); }, 1, 14) { CornerRadius = new CornerRadius(15), BorderThickness = new Thickness(0), Pushes = false }; System.Windows.Automation.AutomationProperties.SetName(tap, s == null ? "Plain" : s.Name); tap.MouseEnter += delegate { big.Set(look); }; tap.MouseLeave += delegate { big.Set(now); }; grid.Children.Add(tap);
            }
            p.Children.Add(grid); p.Section("Movement"); p.Card(new SetLine("\uE945", "When it moves", "When you use it: the bar and the dock wake up near your pointer. Never during a game, and not on battery saver", new SetPick(new[] { "Never", "When you use it", "Always" }, Config.Now.Theme.SkinMove, n => { Config.Now.Theme.SkinMove = n; p.View.Save(); })));
            if (!Round.Works) p.Card(new SetLine("\uE946", "Only the colours on this PC", "Windows does not draw round glass here, for example on Windows 10 or over a remote connection", null)); if (Easy.On) p.Card(new SetLine("\uE946", "Standing still for now", "Light effects or battery saver are on. The looks stay, but do not move", null));
        }

        public static void Checks(Dictionary<string, Action> all)
        {
            all["skin-check"] = delegate
            {
                var o = new System.Text.StringBuilder(); int bad = 0; Action<string, bool> ok = (n, r) => { if (!r) bad++; o.AppendLine((r ? "ok    " : "FAIL  ") + n); }; ok("ids", SkinArt.All.Select(s => s.Id).Distinct().Count() == SkinArt.All.Length && SkinArt.Find("nonsense") == null && SkinArt.Find("") == null);
                foreach (Skin s in SkinArt.All)
                {
                    Color t, a; ok(s.Id + ": colours", Themes.Read(s.Tint, out t) && Themes.Read(s.Accent, out a) && Themes.Contrast(Colors.White, Themes.Over(Themes.FitTint(t), Themes.Solid(0.8, Themes.FitTint(t), s.Glass), Colors.White)) >= (s.Glass == Themes.Liquid ? 3 : 4.5)); bool good = true; try { foreach (var z in new[] { new Size(1920, 28), new Size(320, 420), new Size(280, 60), new Size(12, 8), new Size(2560, 1400) }) foreach (double time in new[] { 0.0, 3.7, 99999 }) foreach (double px in new[] { -1e6, 40 }) { var g = new DrawingGroup(); using (DrawingContext d = g.Open()) s.Paint(new SkinPen { I = new SkinInk(d), W = z.Width, H = z.Height, R = 8, T = time, Px = px, Py = 20, Seed = 3, Strip = z.Height == 28 }); } } catch (Exception e) { good = false; o.AppendLine(e.ToString()); } ok(s.Id + ": every size, at every time", good);
                    var w = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 30; i++) { var g = new DrawingGroup(); using (DrawingContext d = g.Open()) s.Paint(new SkinPen { I = new SkinInk(d), W = 320, H = 520, R = 8, T = i / 30.0, Px = 60, Py = 60, Seed = 3 }); } double ms = w.Elapsed.TotalMilliseconds / 30; ok(s.Id + ": " + ms.ToString("0.0") + " ms for a panel", ms < 9);
                }
                ok("pace: the bar rests until you come near", Pace(true, 1, true, false, false, 9e4) == 0 && Pace(true, 1, true, true, false, 9e4) == 1 && Pace(true, 2, true, false, false, 9e4) == 2 && Pace(true, 0, false, true, true, 9e4) == 0 && Pace(false, 2, false, true, true, 9e4) == 0 && Pace(true, 1, false, false, true, 9e5) == 2); ok("beats: 60, 120, 144, 240", SkinBeat.Every(1 / 60.0) == 1 && SkinBeat.Every(1 / 120.0) == 2 && SkinBeat.Every(1 / 144.0) == 2 && SkinBeat.Every(1 / 240.0) == 3); ok("a slow look gets fewer", Gap(1, 1) == 1 && Gap(1, 4) == 2 && Gap(1, 9) == 3);
                Config was = Config.Now; try { Config.Now = new Config(); Set(Config.Now, SkinArt.Find("stars")); ok("the dragon is whole", SkinArt.DragonWhole()); ok("a theme of colours takes the look away", Themes.Current == ""); Themes.Apply("ocean"); ok("and then there is none", Config.Now.Theme.Skin == ""); Styles.Put(Styles.Find("mac")); ok("macOS style brings Liquid Glass", Config.Now.Theme.Skin == "liquid" && Styles.Now().Skin == "liquid"); Styles.Put(Styles.Find("halo")); ok("and takes it along again", Config.Now.Theme.Skin == ""); } finally { Config.Now = was; }
                o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); System.IO.File.WriteAllText(System.IO.Path.Combine(App.outDir, "skin-check.txt"), o.ToString());
            };
        }
    }
}

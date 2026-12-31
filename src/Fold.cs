using System; using System.Collections.Generic; using System.Diagnostics; using System.Linq; using System.Runtime.InteropServices; using System.Threading; using System.Windows; using System.Windows.Controls; using System.Windows.Interop; using System.Windows.Media; using System.Windows.Media.Imaging; using System.Windows.Media.Media3D; using System.Windows.Threading;
namespace Halo
{
    // Small pictures of the windows you use, in memory only. Taken on a background thread when a window gets or loses the focus, or when you move to the dock.
    static class Shots
    {
        [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f); [DllImport("user32.dll")] static extern bool GetWindowDisplayAffinity(IntPtr h, out uint a); [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h); [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr d); [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr d); [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr d, IntPtr o); [DllImport("gdi32.dll")] static extern int SetStretchBltMode(IntPtr d, int m); [DllImport("gdi32.dll")] static extern bool GdiFlush();
        [DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, int sw, int sh, int op); [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr d, ref INFO i, uint use, out IntPtr bits, IntPtr sec, uint off);
        [StructLayout(LayoutKind.Sequential)] struct INFO { public int Size, W, H; public short Planes, Bpp; public int Comp, Image, X, Y, Used, Important, Quad; }
        class Shot { public BitmapSource Pic; public int Bytes; public long Used; }
        public const int Most = 10, Budget = 24 * 1024 * 1024, Long = 1200; static readonly object gate = new object(); static readonly Dictionary<IntPtr, Shot> have = new Dictionary<IntPtr, Shot>(); static readonly List<IntPtr> asked = new List<IntPtr>(); static readonly AutoResetEvent wake = new AutoResetEvent(false); static int turn; static long since, tick; static bool running; static int stuck;

        // Only for motions and previews; without those no picture is ever taken.
        static bool Needed { get { MoveSet m = Config.Now.Moves; return Config.Now.AnimationMs > 0 && (m.Open != "none" || m.Close != "none") || m.Peek; } }
        static int Side { get { return Easy.On ? 720 : Long; } } static int Many { get { return Easy.On ? 5 : Most; } }
        public static BitmapSource Get(IntPtr h) { lock (gate) { Shot s; if (!have.TryGetValue(h, out s)) return null; s.Used = ++tick; return s.Pic; } }
        // The last look of an app that has been closed since, small, in memory only. Never of a window that does not want to be pictured.
        static readonly Dictionary<string, BitmapSource> looks = new Dictionary<string, BitmapSource>(); static readonly List<string> order = new List<string>(); static readonly Dictionary<IntPtr, string> owner = new Dictionary<IntPtr, string>();
        public static void Owner(IntPtr h, string key) { lock (gate) owner[h] = key; }
        public static BitmapSource Look(string key) { BitmapSource p; lock (gate) return key != null && looks.TryGetValue(key, out p) ? p : null; }
        internal static void Keep(string key, BitmapSource p)
        {
            if (key == null || p == null) return; double k = Math.Min(1, 440.0 / Math.Max(p.PixelWidth, p.PixelHeight)); var s = new CachedBitmap(new FormatConvertedBitmap(new TransformedBitmap(p, new ScaleTransform(k, k)), PixelFormats.Bgr32, null, 0), BitmapCreateOptions.None, BitmapCacheOption.OnLoad); s.Freeze(); order.Remove(key); order.Add(key); looks[key] = s; if (order.Count > 12) { looks.Remove(order[0]); order.RemoveAt(0); }
        }
        public static void Forget(IntPtr h) { lock (gate) { Shot had; string who; if (owner.TryGetValue(h, out who)) { if (have.TryGetValue(h, out had)) try { Keep(who, had.Pic); } catch (Exception e) { Log.Write("window picture: " + e.Message); } if (!N.IsWindow(h)) owner.Remove(h); } have.Remove(h); asked.Remove(h); } }
        public static void Clear() { lock (gate) { have.Clear(); looks.Clear(); order.Clear(); asked.Clear(); } }
        // Asks for a fresh picture. Costs the caller nothing.
        public static void Take(IntPtr h)
        {
            if (h == IntPtr.Zero || App.Preview || !Needed) return; lock (gate)
            {
                asked.Remove(h); asked.Add(h); if (asked.Count > 4) asked.RemoveAt(0);
                if (since != 0 && (Stopwatch.GetTimestamp() - since) / (double)Stopwatch.Frequency > 4 && stuck < 2) { stuck++; turn++; running = false; since = 0; Log.Write("a window did not give its picture; going on without it"); }   // a program that hangs keeps the old thread; it ends by itself
                if (!running) { running = true; int me = turn; new Thread(delegate() { Loop(me); }) { IsBackground = true, Name = "window pictures", Priority = ThreadPriority.BelowNormal }.Start(); }
            }
            wake.Set();
        }
        static void Loop(int me)
        {
            while (true)
            {
                IntPtr h = IntPtr.Zero; lock (gate) { if (me != turn) return; if (asked.Count > 0) { h = asked[asked.Count - 1]; asked.RemoveAt(asked.Count - 1); since = Stopwatch.GetTimestamp(); } }
                if (h == IntPtr.Zero) { wake.WaitOne(); continue; } BitmapSource p = null; bool deny = false; try { p = Picture(h, out deny); } catch (Exception e) { Log.Write("window picture: " + e.Message); }
                lock (gate)
                {
                    if (me != turn) return; since = 0; if (deny) have.Remove(h); if (p == null || !N.IsWindow(h)) continue; have[h] = new Shot { Pic = p, Bytes = p.PixelWidth * p.PixelHeight * 4, Used = ++tick };
                    var keys = have.Keys.ToList(); foreach (int i in Evict(keys.Select(k => have[k].Used).ToList(), keys.Select(k => have[k].Bytes).ToList(), Many, Budget)) have.Remove(keys[i]);
                }
            }
        }
        // Which pictures go when there are too many: the ones not used for longest.
        public static List<int> Evict(IList<long> used, IList<int> bytes, int most, long budget)
        {
            var order = Enumerable.Range(0, used.Count).OrderByDescending(i => used[i]).ToList(); var gone = new List<int>(); long sum = 0; int n = 0; foreach (int i in order) { if (n >= most || sum + bytes[i] > budget) gone.Add(i); else { n++; sum += bytes[i]; } } return gone;
        }
        public static bool Size(int w, int h, out int pw, out int ph) { double k = Math.Min(1, Side / (double)Math.Max(1, Math.Max(w, h))); pw = Math.Max(1, (int)(w * k)); ph = Math.Max(1, (int)(h * k)); return w >= 120 && h >= 80 && w <= 8000 && h <= 8000; }
        static bool Covers(IntPtr h, RECT r) { var i = new N.MONITORINFOEX { cb = Marshal.SizeOf(typeof(N.MONITORINFOEX)) }; return (N.GetLong(h, -16).ToInt64() & 0x00C00000) != 0x00C00000 && N.GetMonitorInfo(N.MonitorFromWindow(h, 2), ref i) && r.L <= i.Mon.L && r.T <= i.Mon.T && r.R >= i.Mon.R && r.B >= i.Mon.B; }
        internal static string Why = "";
        internal static BitmapSource Picture(IntPtr h, out bool deny)
        {
            Why = "";
            uint a; deny = GetWindowDisplayAffinity(h, out a) && a != 0; if (deny || !N.IsWindow(h) || !N.IsWindowVisible(h) || N.IsIconic(h) || N.Cloaked(h) || N.IsHungAppWindow(h)) return null; RECT r = N.Rect(h), f = N.Frame(h); int pw, ph; if (r.W < 1 || !Size(f.W, f.H, out pw, out ph) || Covers(h, r)) { Why = "size " + f.W + "x" + f.H; return null; }
            IntPtr sc = GetDC(IntPtr.Zero), d1 = CreateCompatibleDC(sc), d2 = CreateCompatibleDC(sc), b1 = IntPtr.Zero, b2 = IntPtr.Zero, o1 = IntPtr.Zero, o2 = IntPtr.Zero, x, bits;
            try
            {
                var i = new INFO { Size = 40, W = r.W, H = -r.H, Planes = 1, Bpp = 32 }; b1 = CreateDIBSection(sc, ref i, 0, out x, IntPtr.Zero, 0); i.W = pw; i.H = -ph; b2 = CreateDIBSection(sc, ref i, 0, out bits, IntPtr.Zero, 0); if (b1 == IntPtr.Zero || b2 == IntPtr.Zero) { Why = "no memory"; return null; } o1 = SelectObject(d1, b1); o2 = SelectObject(d2, b2);
                if (!PrintWindow(h, d1, 2)) { Why = "refused"; return null; } SetStretchBltMode(d2, pw == f.W ? 3 : 4); StretchBlt(d2, 0, 0, pw, ph, d1, Math.Max(0, f.L - r.L), Math.Max(0, f.T - r.T), f.W, f.H, 0x00CC0020); GdiFlush();
                bool any = false; for (int n = 0; n < 160 && !any; n++) any = (Marshal.ReadInt32(bits, ((n * 7919 % ph) * pw + n * 104729 % pw) * 4) & 0xFFFFFF) != 0; if (!any) { Why = "black"; return null; }   // off the screen, or a program that shows nothing
                var p = BitmapSource.Create(pw, ph, 96, 96, PixelFormats.Bgr32, null, bits, pw * ph * 4, pw * 4); p.Freeze(); return p;
            }
            finally { if (o1 != IntPtr.Zero) SelectObject(d1, o1); if (o2 != IntPtr.Zero) SelectObject(d2, o2); if (b1 != IntPtr.Zero) N.DeleteObject(b1); if (b2 != IntPtr.Zero) N.DeleteObject(b2); DeleteDC(d1); DeleteDC(d2); ReleaseDC(IntPtr.Zero, sc); }
        }
    }

    // Decides which window gets which motion. Everything here runs on the UI thread; drawing happens on the stage's own thread.
    static class Fold
    {
        class Seen { public RECT Frame; public bool Full, Min; }
        [StructLayout(LayoutKind.Sequential)] struct PLACE { public int Len, Flags, Cmd; public POINT Min, Max; public RECT Normal; } [DllImport("user32.dll")] static extern bool GetWindowPlacement(IntPtr h, ref PLACE p);
        static readonly Dictionary<IntPtr, Seen> seen = new Dictionary<IntPtr, Seen>(); static readonly HashSet<IntPtr> busy = new HashSet<IntPtr>(); static IntPtr focus, before; static RECT from; static DateTime fromAt, freshAt, leftAt, movedAt; static DispatcherTimer later; static readonly DateTime born = DateTime.Now;

        public static bool On { get { return Config.Now.AnimationMs > 0 && !App.Preview && !App.Leaving; } }
        // Never over a game or a film: not on its screen, and not at all while one has the focus.
        static bool Room(RECT r) { if (App.Tiler == null || App.Tiler.Playing()) return false; var p = new POINT { X = (r.L + r.R) / 2, Y = (r.T + r.B) / 2 }; IntPtr m = N.MonitorFromPoint(p, 2); Mon n = App.Tiler.Mons.Find(x => x.Handle == m); return n != null && !App.Tiler.FullscreenOn(n); }

        public static void Focused(IntPtr h)
        {
            if (h == focus) return; IntPtr was = focus; focus = h; before = was; leftAt = DateTime.Now; if (App.Preview) return; if (App.Tiler.Find(was) != null) { Note(was); if (!Easy.On) Shots.Take(was); }
            if (later == null) { later = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(500) }; later.Tick += delegate { later.Stop(); if (App.Tiler.Find(focus) != null) { Note(focus); Shots.Take(focus); } }; } later.Stop(); later.Start();   // once it is really drawn
        }
        public static void Fresh() { if (On && App.Tiler.Find(focus) != null) { Note(focus); Shots.Take(focus); } }   // the pointer comes to the dock: a new picture before it is needed
        public static void Moved(IntPtr h) { DateTime n = DateTime.Now; if ((n - movedAt).TotalMilliseconds < 50) return; movedAt = n; if (On) Note(h); }   // the last place is noted when it has come to rest
        static void Note(IntPtr h)
        {
            if (busy.Contains(h)) return; if (N.IsIconic(h)) { Seen q; if (seen.TryGetValue(h, out q)) q.Min = true; return; } if (!N.IsWindowVisible(h)) return; RECT f = N.Frame(h); if (f.W < 60 || f.H < 40 || f.T > 15000) return; Seen s; if (!seen.TryGetValue(h, out s)) { if (seen.Count > 200) seen.Clear(); seen[h] = s = new Seen(); } s.Frame = f; s.Min = false;
            var i = new N.MONITORINFOEX { cb = Marshal.SizeOf(typeof(N.MONITORINFOEX)) }; s.Full = (N.GetLong(h, -16).ToInt64() & 0x00C00000) != 0x00C00000 && N.GetMonitorInfo(N.MonitorFromWindow(h, 2), ref i) && f.L <= i.Mon.L && f.T <= i.Mon.T && f.R >= i.Mon.R && f.B >= i.Mon.B;
        }
        public static void Note(Win w) { if (!w.Parked && On) Note(w.H); }

        // An app was started from this spot (its icon in Start); its window comes out of there.
        public static void Launched(FrameworkElement e) { try { if (e == null || PresentationSource.FromVisual(e) == null) return; Point a = e.PointToScreen(new Point(0, 0)), b = e.PointToScreen(new Point(e.ActualWidth, e.ActualHeight)); from = new RECT((int)a.X, (int)a.Y, (int)b.X, (int)b.Y); fromAt = DateTime.Now; } catch (InvalidOperationException) { } }
        static RECT Icon(Win w, RECT f, out ImageSource face)
        {
            RECT r; if (Dock.IconOf(w, out r, out face)) return r; if (Dock.EndOf(w.Mon, out r)) return r; if ((DateTime.Now - fromAt).TotalSeconds < 8 && from.W > 0) { fromAt = DateTime.MinValue; return from; }
            Mon m = App.Tiler.MonOf(w); int c = Dock.SearchAt(m), s = (int)(22 * m.Scale); return new RECT(c - s, m.Full.B - 3 * s, c + s, m.Full.B - s);
        }

        // Windows tells that a window went. known: it is in the tiler's list. New ones come through Arrive.
        public static void Event(uint ev, IntPtr h, Win known)
        {
            if (!On || (DateTime.Now - born).TotalSeconds < 6) return; MoveSet o = Config.Now.Moves;
            if (ev == 0x8001 || ev == 0x8003)
            {
                if (known == null || known.Parked || busy.Contains(h)) return; Seen s; if (!seen.TryGetValue(h, out s)) return; if (N.IsWindow(h) && (N.IsWindowVisible(h) || N.IsIconic(h))) return; seen.Remove(h);
                BitmapSource p = Shots.Get(h); Shots.Forget(h); bool front = OnTop(h, focus, before, (DateTime.Now - leftAt).TotalMilliseconds); if (p == null || s.Full || s.Min || !front || o.Close == "none" || !Room(s.Frame)) return;
                if (o.Close == "dock")
                {
                    ImageSource f1; RECT goal = Icon(known, s.Frame, out f1); double ms = o.Ms(330); string key = known.Key; Dispatcher ui = Dispatcher.CurrentDispatcher; Dock.Hold(known.Mon, ms + 650); Dock.Stay(key, ms + 900);
                    if (!FoldStage.Play(new Act { Kind = 1, Style = "genie", Win = s.Frame, Icon = goal, Pic = p, Ms = ms, Done = delegate { ui.BeginInvoke(new Action(delegate { Dock.Swallow(key); })); } })) Dock.Swallow(key); return;
                } FoldStage.Play(new Act { Kind = 2, Style = o.Close, Win = s.Frame, Icon = s.Frame, Pic = p, Ms = o.Ms(560) }); return;
            }
        }
        // From any thread: do new windows come with a motion?
        public static bool Opens { get { return On && Config.Now.Moves.Open != "none" && (DateTime.Now - born).TotalSeconds >= 6; } }
        // A window has just appeared and is kept unseen (Arrive). True: it stays so until the glass that comes out of its icon has its shape, so it arrives once.
        public static bool Arrived(IntPtr h)
        {
            MoveSet o = Config.Now.Moves; if (!Opens || App.Tiler.Find(h) != null || N.GetAncestor(h, 2) != h || (DateTime.Now - freshAt).TotalMilliseconds < 300 || !Tiler.IsApp(h) || N.IsIconic(h)) return false;
            RECT f; if (!AppKeep.Arrive(h, out f)) f = WinFit.One(h); if (f.W < 200 || f.H < 120 || !Room(f)) return false; freshAt = DateTime.Now; Win w = Tiler.Make(h); w.Mon = N.MonitorFromWindow(h, 2); ImageSource face; RECT icon = Icon(w, f, out face); Dock.Hold(w.Mon, 900);
            if (face != null && !face.IsFrozen) face = null; int lifted = 0; Action show = delegate { System.Threading.Tasks.Task.Run(delegate { Veil.Off(h); Interlocked.Exchange(ref lifted, 1); }); };
            return FoldStage.Play(new Act { Kind = 0, Style = o.Open, Win = f, Icon = icon, Face = face, Ms = Math.Min(360, o.Ms(280)), Sheet = true, Land = show, There = () => Thread.VolatileRead(ref lifted) == 1, Done = show });
        }

        // Only the window you were working in dissolves; one that closes behind others just goes, or its flakes would fly over them.
        internal static bool OnTop(IntPtr h, IntPtr now, IntPtr was, double ago) { return h == now || h == was && ago < 700; }
        // Should the stage ever fail to answer, the window is never lost.
        static void Safety(IntPtr h, bool open) { var t = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(1600) }; t.Tick += delegate { t.Stop(); if (!busy.Remove(h)) return; N.Attr(h, 3, 0); Log.Write("a window animation did not finish"); if (open) N.Focus(h); else if (!N.IsIconic(h)) N.ShowWindowAsync(h, 6); }; t.Start(); }
        // Back from the dock. True when the motion takes care of it, also of the focus.
        public static bool Restore(Win w)
        {
            MoveSet o = Config.Now.Moves; if (!On || o.Open == "none" || !w.Min || busy.Contains(w.H) || N.IsHungAppWindow(w.H)) return busy.Contains(w.H); BitmapSource p = Shots.Get(w.H); Seen s; if (p == null || !seen.TryGetValue(w.H, out s) || s.Full) return false;
            RECT f = s.Frame; var pl = new PLACE { Len = Marshal.SizeOf(typeof(PLACE)) }; if (GetWindowPlacement(w.H, ref pl) && Config.Now.Tiling && w.Tileable && !w.Floating) return false; if (!Room(f)) return false;   // while tiling its place is only known afterwards
            ImageSource face; RECT icon = Icon(w, f, out face); IntPtr h = w.H; Dock.Hold(w.Mon, 900); busy.Add(h); N.Attr(h, 3, 1); Dispatcher ui = Dispatcher.CurrentDispatcher; Action free = delegate { ui.BeginInvoke(new Action(delegate { if (busy.Remove(h)) N.Attr(h, 3, 0); })); };
            if (!FoldStage.Play(new Act { Kind = 0, Style = o.Open, Win = f, Icon = icon, Pic = p, Ms = Math.Min(330, o.Ms(270)), Land = delegate { ui.BeginInvoke(DispatcherPriority.Send, new Action(delegate { N.Focus(h); })); }, There = () => !N.IsIconic(h), Done = free })) { busy.Remove(h); N.Attr(h, 3, 0); return false; } Safety(h, true);
            return true;
        }
        // Into the dock. False: the caller minimises it the plain way.
        public static bool Minimise(Win w)
        {
            MoveSet o = Config.Now.Moves; if (!On || o.Open == "none" || busy.Contains(w.H) || w.Min || N.IsHungAppWindow(w.H)) return false; Note(w.H); BitmapSource p = Shots.Get(w.H); Seen s; if (p == null || !seen.TryGetValue(w.H, out s) || s.Full || !Room(s.Frame)) return false;
            ImageSource face; RECT icon = Icon(w, s.Frame, out face); IntPtr h = w.H; Dock.Hold(w.Mon, 1000); busy.Add(h); N.Attr(h, 3, 1); Dispatcher ui = Dispatcher.CurrentDispatcher;
            if (!FoldStage.Play(new Act { Kind = 1, Style = o.Open, Win = s.Frame, Icon = icon, Pic = p, Ms = o.Ms(270), Cover = delegate { N.ShowWindowAsync(h, 6); }, Done = delegate { ui.BeginInvoke(new Action(delegate { if (busy.Remove(h)) N.Attr(h, 3, 0); Dock.Gulp(h); })); } })) { busy.Remove(h); N.Attr(h, 3, 0); return false; } Safety(h, false);
            return true;
        }
        public static void Gone(IntPtr h) { seen.Remove(h); Shots.Forget(h); }
        // Shows the chosen motion with a made-up window, from Settings.
        public static void Demo(bool open)
        {
            if (!On || App.Tiler == null) return; Mon m = App.Tiler.Mons[0]; MoveSet o = Config.Now.Moves; string s = open ? o.Open : o.Close; if (s == "none") return; int w = (int)(m.Full.W * 0.4), h = (int)(m.Full.H * 0.42), x = (m.Full.L + m.Full.R - w) / 2, y = m.Full.T + (int)(m.Full.H * 0.2), c = (m.Full.L + m.Full.R) / 2, k = (int)(24 * m.Scale);
            var r = new RECT(x, y, x + w, y + h); if (!Room(r)) return; FoldStage.Play(new Act { Kind = open ? 0 : s == "dock" ? 1 : 2, Style = s == "dock" ? "genie" : s, Win = r, Icon = new RECT(c - k, m.Full.B - 3 * k, c + k, m.Full.B - k), Pic = Sheets.Make(null, w, h, true), Ms = o.Ms(open ? 280 : s == "dock" ? 330 : 620) });
        }
    }

    // One motion. Kind: 0 opens out of the icon, 1 folds into it, 2 dissolves.
    class Act { public int Kind; public string Style; public RECT Win, Icon; public BitmapSource Pic; public ImageSource Face; public bool Sheet; public double Ms; public Action Cover, Land, Done; public Func<bool> There; }

    // A sheet of dark glass with the app's icon, for windows of which there is no picture yet.
    static class Sheets
    {
        public static BitmapSource Make(ImageSource face, int w, int h, bool lines)
        {
            double k = Math.Min(1, 900.0 / Math.Max(w, h)); int W = Math.Max(8, (int)(w * k)), H = Math.Max(8, (int)(h * k)); var v = new DrawingVisual(); Color a = Ui.Accent;
            using (DrawingContext d = v.RenderOpen())
            {
                var all = new Rect(0, 0, W, H); d.DrawRectangle(new LinearGradientBrush(Color.FromRgb(44, 49, 66), Color.FromRgb(18, 20, 28), 65), null, all);
                var glow = new RadialGradientBrush(Color.FromArgb(70, a.R, a.G, a.B), Color.FromArgb(0, a.R, a.G, a.B)) { GradientOrigin = new Point(0.5, 0.5), RadiusX = 0.42, RadiusY = 0.42 * W / H }; d.DrawRectangle(glow, null, all); d.DrawRectangle(Ui.B(14, 255, 255, 255), null, new Rect(0, 0, W, 26));
                double s = Ui.Clamp(Math.Min(W, H) * 0.24, 24, 104); if (lines) for (int i = 0; i < 6; i++) d.DrawRoundedRectangle(Ui.B((byte)(46 - i * 5), 255, 255, 255), null, new Rect(28, 58 + i * 30, W * (i % 3 == 0 ? 0.44 : i % 3 == 1 ? 0.30 : 0.37), 12), 6, 6);
                if (face != null) d.DrawImage(face, new Rect((W - s) / 2, (H - s) / 2, s, s)); d.DrawRectangle(null, new Pen(Ui.B(60, 255, 255, 255), 1.6), new Rect(0.8, 0.8, W - 1.6, H - 1.6));
            }
            var b = new RenderTargetBitmap(W, H, 96, 96, PixelFormats.Pbgra32); b.Render(v); if (face == null) { var mark = new Logo(Math.Min(W, H) * 0.3); double q = mark.Width; mark.Measure(new Size(q, q)); mark.Arrange(new Rect((W - q) / 2, (H - q) / 2, q, q)); b.Render(mark); Hush.Here(); } b.Freeze(); return b;
        }
    }

    // The picture as a mesh that the graphics card draws: a sheet of 12 x 32 fields, or up to 760 loose flakes with embers.
    class ActScene
    {
        const int GX = 12, GY = 32; readonly Act act; readonly Rect win, icon; readonly double k; readonly int nx, ny; readonly MeshGeometry3D mesh = new MeshGeometry3D(), over = new MeshGeometry3D(); readonly Point3DCollection pts; readonly PointCollection tone; readonly Point3DCollection hot; readonly double[] seed; readonly Brush pic; readonly Fx fx; readonly Viewport3D view = new Viewport3D { IsHitTestVisible = false, ClipToBounds = false }; public readonly Grid Root = new Grid { IsHitTestVisible = false }; readonly double W, H; readonly TranslateTransform none = new TranslateTransform();
        class Fx : FrameworkElement { public Action<DrawingContext> Draw; protected override void OnRender(DrawingContext d) { if (Draw != null) Draw(d); } }
        // All places in the units of the stage window; k = its scale.
        public ActScene(Act a, Rect w, Rect i, double width, double height, double scale)
        {
            act = a; win = w; icon = i; W = width; H = height; k = scale; Root.Width = W; Root.Height = H; BitmapSource b = a.Pic ?? Sheets.Make(a.Face, a.Win.W, a.Win.H, false); pic = new ImageBrush(b) { ViewportUnits = BrushMappingMode.Absolute, Stretch = Stretch.Fill };
            RenderOptions.SetCachingHint(pic, CachingHint.Cache); var tri = new Int32Collection(); var tex = new PointCollection();
            if (a.Kind == 2)
            {
                FoldMath.Cut(win.Width, win.Height, out nx, out ny); int n = nx * ny; pts = new Point3DCollection(n * 4); hot = new Point3DCollection(n * 4); seed = new double[n * 3]; var r = new Random(7); for (int q = 0; q < seed.Length; q++) seed[q] = r.NextDouble(); var t2 = new PointCollection(n * 4);
                for (int y = 0; y < ny; y++) for (int x = 0; x < nx; x++) { Quad(tri, pts.Count); for (int c = 0; c < 4; c++) { double cx = c & 1, cy = c >> 1; pts.Add(new Point3D()); hot.Add(new Point3D()); tex.Add(new Point((x + cx) / nx, (y + cy) / ny)); t2.Add(new Point(cx, cy)); } } t2.Freeze(); over.TextureCoordinates = t2;
            }
            else
            {
                pts = new Point3DCollection((GX + 1) * (GY + 1)); tone = new PointCollection(pts.Count); for (int y = 0; y <= GY; y++) for (int x = 0; x <= GX; x++) { pts.Add(new Point3D()); tone.Add(new Point()); tex.Add(new Point(x / (double)GX, y / (double)GY)); }
                for (int y = 0; y < GY; y++) for (int x = 0; x < GX; x++) { int p = y * (GX + 1) + x; foreach (int q in new[] { p, p + GX + 1, p + 1, p + 1, p + GX + 1, p + GX + 2 }) tri.Add(q); }
            }
            tri.Freeze(); tex.Freeze(); mesh.TriangleIndices = tri; mesh.TextureCoordinates = tex; over.TriangleIndices = tri; Color ac = Ui.Accent; Brush top;
            if (a.Kind == 2) { var g = new RadialGradientBrush(); g.GradientStops.Add(new GradientStop(Color.FromArgb(255, 255, 255, 255), 0)); g.GradientStops.Add(new GradientStop(Color.FromArgb(225, (byte)(ac.R / 2 + 128), (byte)(ac.G / 2 + 122), (byte)(ac.B / 2 + 116)), 0.18)); g.GradientStops.Add(new GradientStop(Color.FromArgb(90, 255, 178, 140), 0.45)); g.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 150, 120), 1)); g.Freeze(); var dot = new DrawingBrush(new GeometryDrawing(g, null, new RectangleGeometry(new Rect(0, 0, 1, 1)))); dot.Freeze(); top = dot; }
            else { var g = new LinearGradientBrush(Color.FromArgb(0, 4, 6, 14), Color.FromArgb(215, 4, 6, 14), 0) { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) }; g.Freeze(); top = g; }
            var all = new Model3DGroup(); all.Children.Add(new AmbientLight(Colors.White)); all.Children.Add(new GeometryModel3D(mesh, new DiffuseMaterial(pic)) { BackMaterial = new DiffuseMaterial(pic) }); all.Children.Add(new GeometryModel3D(over, new DiffuseMaterial(top)) { BackMaterial = new DiffuseMaterial(top) }); view.Children.Add(new ModelVisual3D { Content = all }); view.Camera = new OrthographicCamera(new Point3D(W / 2, -H / 2, 100), new Vector3D(0, 0, -1), new Vector3D(0, 1, 0), W) { NearPlaneDistance = 1, FarPlaneDistance = 200 }; view.Width = W; view.Height = H;
            Root.Children.Add(view); fx = new Fx(); Root.Children.Add(fx); Put(0);
        }
        static void Quad(Int32Collection t, int p) { t.Add(p); t.Add(p + 2); t.Add(p + 1); t.Add(p + 1); t.Add(p + 2); t.Add(p + 3); }
        double at;
        public void Put(double t)   // 0 to 1
        {
            at = Ui.Clamp(t, 0, 1); mesh.Positions = null; over.Positions = null; if (act.Kind == 2) { Flakes(); fx.Draw = Sweep; } else { over.TextureCoordinates = null; Sheet(act.Kind == 0 ? FoldMath.Smooth(at) * 0.35 + at * 0.65 : 1 - at); fx.Draw = Edge; } fx.InvalidateVisual();
        }
        public double Opacity { set { Root.Opacity = value; } }
        void Sheet(double t)
        {
            int n = 0; for (int y = 0; y <= GY; y++) for (int x = 0; x <= GX; x++, n++) { double s; Point p = FoldMath.Map(act.Style, x / (double)GX, y / (double)GY, t, win, icon, out s); pts[n] = new Point3D(p.X, -p.Y, 0); tone[n] = new Point(s, 0.5); }
            mesh.Positions = pts; over.Positions = pts; over.TextureCoordinates = tone; pic.Opacity = act.Kind == 1 ? Ui.Clamp(t / 0.08, 0, 1) : Ui.Clamp(t / 0.10 + 0.2, 0, 1); view.Opacity = act.Kind == 1 ? Ui.Clamp(t / 0.1, 0, 1) : 1; edge = t;
        }
        double edge;
        void Edge(DrawingContext d)   // a rim of light that is strongest on the way and gone at the end
        {
            double o = 4 * edge * (1 - edge); if (o < 0.02) return; Color a = Ui.Accent; var g = new StreamGeometry(); double s; using (StreamGeometryContext c = g.Open()) { c.BeginFigure(FoldMath.Map(act.Style, 0, 0, edge, win, icon, out s), false, true); for (int i = 1; i <= 8; i++) c.LineTo(FoldMath.Map(act.Style, i / 8.0, 0, edge, win, icon, out s), true, true); for (int i = 1; i <= 32; i++) c.LineTo(FoldMath.Map(act.Style, 1, i / 32.0, edge, win, icon, out s), true, true); for (int i = 1; i <= 8; i++) c.LineTo(FoldMath.Map(act.Style, 1 - i / 8.0, 1, edge, win, icon, out s), true, true); for (int i = 1; i < 32; i++) c.LineTo(FoldMath.Map(act.Style, 0, 1 - i / 32.0, edge, win, icon, out s), true, true); } g.Freeze();
            foreach (double w in new[] { 13.0, 6.0 }) d.DrawGeometry(null, new Pen(Ui.B((byte)(26 * o), a.R, a.G, a.B), w), g); d.DrawGeometry(null, new Pen(Ui.B((byte)(190 * o), (byte)(a.R / 2 + 127), (byte)(a.G / 2 + 127), (byte)(a.B / 2 + 127)), 1.4), g);
        }
        void Flakes()
        {
            double w = win.Width / nx, h = win.Height / ny, dx, dy, size, turn, glow; int n = 0; for (int y = 0; y < ny; y++) for (int x = 0; x < nx; x++, n++)
            {
                double u = (x + 0.5) / nx, v = (y + 0.5) / ny; FoldMath.Flake(act.Style, u, v, at, seed[n * 3], seed[n * 3 + 1], seed[n * 3 + 2], out dx, out dy, out size, out turn, out glow); double cx = win.X + u * win.Width + dx, cy = win.Y + v * win.Height + dy, c = Math.Cos(turn) * size, s = Math.Sin(turn) * size, z = size < 1 ? 1 + n * 0.002 : 0;
                double e = seed[n * 3 + 1] > 0.42 ? 0 : Math.Min(w, 26) * (0.35 + 0.95 * seed[n * 3 + 2]) * glow; for (int q = 0; q < 4; q++) { double ax = ((q & 1) - 0.5), ay = ((q >> 1) - 0.5), px = ax * w, py = ay * h; pts[n * 4 + q] = size <= 0 ? new Point3D(cx, -cy, 0) : size >= 1 ? new Point3D(win.X + (x + (q & 1)) * w, -(win.Y + (y + (q >> 1)) * h), 0) : new Point3D(cx + px * c - py * s, -(cy + px * s + py * c), z); hot[n * 4 + q] = new Point3D(cx + ax * 2 * e, -(cy + ay * 2 * e), 10 + n * 0.002); }
            }
            mesh.Positions = pts; over.Positions = hot;
        }
        void Sweep(DrawingContext d)   // the light that sets it off
        {
            double t = at / 0.62; if (t <= 0 || t >= 1) return; double o = Math.Sin(Math.PI * t); Color a = Ui.Accent;
            if (act.Style == "ring")
            {
                double r = 0.5 * Math.Sqrt(win.Width * win.Width + win.Height * win.Height) * t; var c = new Point(win.X + win.Width / 2, win.Y + win.Height / 2); double rx = r * win.Width / Math.Max(1, Math.Sqrt(win.Width * win.Width + win.Height * win.Height)) * 1.42, ry = rx * win.Height / win.Width; d.PushClip(new RectangleGeometry(win)); foreach (double w in new[] { 26.0, 13.0, 5.0 }) d.DrawEllipse(null, new Pen(Ui.B((byte)(34 * o), a.R, a.G, a.B), w), c, rx, ry); d.DrawEllipse(null, new Pen(Ui.B((byte)(230 * o), 255, 255, 255), 2), c, rx, ry); d.Pop();
            }
            else if (act.Style == "light")
            {
                double x = win.X + win.Width * 1.22 * t, lean = win.Width * 0.22; d.PushClip(new RectangleGeometry(win)); for (double w = 96; w > 5; w *= 0.72) d.DrawLine(new Pen(Ui.B((byte)(13 * o), a.R, a.G, a.B), w), new Point(x, win.Y - 4), new Point(x - lean, win.Bottom + 4)); d.DrawLine(new Pen(Ui.B((byte)(235 * o), 255, 255, 255), 2.2), new Point(x, win.Y - 4), new Point(x - lean, win.Bottom + 4)); d.Pop();
            }
        }
    }

    // Up to three click-through, see-through windows on a thread of their own, so a busy UI thread never makes a motion stutter. Asleep and tiny when nothing moves.
    class FoldStage
    {
        const int Layered = 0x80000; [StructLayout(LayoutKind.Sequential)] struct STYLES { public int Old, New; }
        static readonly List<FoldStage> all = new List<FoldStage>(); static Dispatcher own; static int using_; static readonly object gate = new object();
        HwndSource src; IntPtr h; Act act; ActScene scene; long start, late; int frames; bool landed, covered; double fade; DispatcherTimer rest; public static double Worst; public static int Frames;

        public static void Warm()   // the thread, its first window and the code, before anything needs them
        {
            Arrive.Begin(); if (Easy.On || Config.Now.Moves.Open == "none" && Config.Now.Moves.Close == "none") return; Start(); own.BeginInvoke(DispatcherPriority.Background, new Action(delegate { try { if (all.Count == 0) { var s = new FoldStage(); all.Add(s); s.Make(); } var a = new Act { Kind = 2, Style = "ash", Win = new RECT(0, 0, 60, 40), Icon = new RECT(0, 0, 9, 9), Pic = Sheets.Make(null, 60, 40, true) }; new ActScene(a, new Rect(0, 0, 60, 40), new Rect(0, 0, 9, 9), 60, 40, 1).Put(0.4); a.Kind = 0; a.Style = "unfold"; new ActScene(a, new Rect(0, 0, 60, 40), new Rect(0, 0, 9, 9), 60, 40, 1).Put(0.4); } catch (Exception e) { Log.Write("stage: " + e); } }));
        }
        static void Start() { lock (gate) { if (own != null) return; var ready = new ManualResetEvent(false); var t = new Thread(delegate() { own = Dispatcher.CurrentDispatcher; own.UnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e) { e.Handled = true; Log.Write("stage: " + e.Exception); }; ready.Set(); Dispatcher.Run(); }) { IsBackground = true, Name = "stage", Priority = ThreadPriority.AboveNormal }; t.SetApartmentState(ApartmentState.STA); t.Start(); ready.WaitOne(); } }
        public static bool Play(Act a) { if (a.Ms <= 0) return false; Start(); if (Interlocked.Increment(ref using_) > 3) { Interlocked.Decrement(ref using_); return false; } if (a.Face != null && !a.Face.IsFrozen) a.Face = null; own.BeginInvoke(DispatcherPriority.Send, new Action(delegate { Begin(a); })); return true; }
        static void Begin(Act a)
        {
            FoldStage s = all.Find(x => x.act == null); if (s == null) { s = new FoldStage(); all.Add(s); } try { s.Go(a); } catch (Exception e) { Log.Write("stage: " + e); s.act = a; s.End(); }
        }
        void Make()
        {
            src = new HwndSource(new HwndSourceParameters("Halo stage") { WindowStyle = unchecked((int)0x80000000), ExtendedWindowStyle = 0x80 | 0x08000000 | 0x20 | 0x8 | Layered, PositionX = -20000, PositionY = -20000, Width = 16, Height = 16 }); h = src.Handle; src.AddHook(Hook); src.CompositionTarget.BackgroundColor = Colors.Transparent; N.SetLong(h, -20, new IntPtr(N.GetLong(h, -20).ToInt64() | Layered)); N.Alpha(h, 0); N.Extend(h); N.Attr(h, 33, 1); N.Attr(h, 3, 1);
        }
        static IntPtr Hook(IntPtr h, int m, IntPtr w, IntPtr l, ref bool done)
        {
            if (m == 0x7C && w.ToInt64() == -20) { var s = (STYLES)Marshal.PtrToStructure(l, typeof(STYLES)); s.New |= Layered | 0x20; Marshal.StructureToPtr(s, l, false); done = true; } else if (m == 0x84) { done = true; return new IntPtr(-1); } else if (m == 0x21) { done = true; return new IntPtr(3); } return IntPtr.Zero;
        }
        // The stage is only as large as the motion needs.
        public static RECT Bounds(RECT win, RECT icon, bool flakes, double k)
        {
            int a = (int)((flakes ? 150 : 26) * k), r = (int)((flakes ? 250 : 26) * k), t = (int)((flakes ? 200 : 60) * k); return new RECT(Math.Min(win.L, icon.L) - a, Math.Min(win.T, icon.T) - t, Math.Max(win.R, icon.R) + r, Math.Max(win.B, icon.B) + a);
        }
        void Go(Act a)
        {
            act = a; if (rest != null) rest.Stop(); if (src == null) Make(); double k = src.CompositionTarget.TransformToDevice.M11; RECT b = Bounds(a.Win, a.Icon, a.Kind == 2, k); IntPtr mh = N.MonitorFromPoint(new POINT { X = (a.Win.L + a.Win.R) / 2, Y = (a.Win.T + a.Win.B) / 2 }, 2); var mi = new N.MONITORINFOEX { cb = Marshal.SizeOf(typeof(N.MONITORINFOEX)) };
            if (N.GetMonitorInfo(mh, ref mi)) b = new RECT(Math.Max(b.L, mi.Mon.L), Math.Max(b.T, mi.Mon.T), Math.Min(b.R, mi.Mon.R), Math.Min(b.B, mi.Mon.B)); if (b.W < 8 || b.H < 8) { End(); return; }
            Func<RECT, Rect> to = r => new Rect((r.L - b.L) / k, (r.T - b.T) / k, r.W / k, r.H / k); scene = new ActScene(a, to(a.Win), to(a.Icon), b.W / k, b.H / k, k); frames = 0; landed = covered = false; fade = 1; start = late = 0; N.Alpha(h, 0); src.RootVisual = scene.Root; N.SetWindowPos(h, new IntPtr(-1), b.L, b.T, b.W, b.H, N.NOACTIVATE | 0x40); CompositionTarget.Rendering += Frame; before = born = Stopwatch.GetTimestamp(); if (watch == null) { watch = new DispatcherTimer(DispatcherPriority.Send) { Interval = TimeSpan.FromMilliseconds(60) }; watch.Tick += delegate { if (act == null) { watch.Stop(); return; } long n = Stopwatch.GetTimestamp(); if (Ms(born, n) > act.Ms + 900) End(); else if (Ms(before, n) > 90) Frame(null, null); }; } watch.Start();
        }
        static double Ms(long a, long b) { return (b - a) * 1000.0 / Stopwatch.Frequency; }
        long before, born; DispatcherTimer watch;   // should the screen ever stop asking for pictures, the motion still ends
        void Frame(object s, EventArgs e)
        {
            try
            {
                long n = Stopwatch.GetTimestamp(); frames++; if (frames == 1) { scene.Put(0.0001); before = n; return; } if (frames == 2) { N.Alpha(h, 255); start = n; } Frames++; if (frames > 3) Worst = Math.Max(Worst, Ms(before, n)); before = n;
                double t = Ms(start, n) / act.Ms; if (!covered && frames >= 4) { covered = true; if (act.Cover != null) act.Cover(); }
                if (act.Kind == 1 && !covered) { start = n; t = 0; }   // the real window leaves only once its picture lies over it
                scene.Put(t); if (act.Kind == 2 || act.Kind == 1) { if (t >= 1) End(); return; }
                if (!landed && t >= 1) { landed = true; if (act.Land != null) act.Land(); }
                if (t < 1) return; if (late == 0) late = n; double wait = Ms(late, n); if (act.There != null && !act.There() && wait < 260) { fadeAt = 0; return; } if (fadeAt == 0) fadeAt = n; double gone = Ms(fadeAt, n) - (act.There == null ? 0 : 22); if (gone > 0) { fade = 1 - gone / (act.Sheet ? 120 : 70); if (fade <= 0) { End(); return; } N.Alpha(h, (byte)(255 * fade * fade)); }
            }
            catch (Exception x) { Log.Write("stage: " + x); End(); }
        }
        long fadeAt;
        void End()
        {
            CompositionTarget.Rendering -= Frame; if (h != IntPtr.Zero) { N.Alpha(h, 0); N.ShowWindow(h, 0); } if (src != null) src.RootVisual = null; scene = null; fadeAt = 0; Act a = act; act = null; if (a == null) return; Interlocked.Decrement(ref using_);
            try { if (!covered && a.Cover != null) a.Cover(); if (!landed && a.Land != null) a.Land(); if (a.Done != null) a.Done(); } catch (Exception x) { Log.Write("stage: " + x.Message); }
            if (rest == null) { rest = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(5) }; rest.Tick += delegate { rest.Stop(); if (act == null && h != IntPtr.Zero) N.SetWindowPos(h, IntPtr.Zero, -20000, -20000, 16, 16, N.NOACTIVATE | N.NOZORDER); }; } rest.Start();   // gives the graphics memory back
        }
    }
}

using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq; using System.Runtime.InteropServices; using System.Threading.Tasks; using System.Windows; using System.Windows.Controls; using System.Windows.Interop; using System.Windows.Media; using System.Windows.Media.Imaging; using System.Windows.Threading;
namespace Halo
{
    // Your own wallpaper for the examples in Settings, once sharp and once as the blur behind glass. Read in the background, and small.
    static class LookWall
    {
        [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f); [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h); [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc); [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint f); delegate bool Each(IntPtr h, IntPtr l); [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr h, Each e, IntPtr l);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr h); [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleBitmap(IntPtr h, int w, int t); [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr h, IntPtr o); [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o); [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr h);
        public static ImageSource Sharp, Soft; public static event Action Ready; static bool busy; static DateTime at; internal static bool Try;   // Try: tests that want the real one
        public static void Need()
        {
            if (App.Preview) { if (Try && Sharp == null) Read(); return; } if (busy || (DateTime.Now - at).TotalSeconds < 20) return; busy = true; Dispatcher ui = Dispatcher.CurrentDispatcher; Task.Run(delegate { try { Read(); } catch (Exception e) { Log.Write("examples, wallpaper: " + e.Message); } ui.BeginInvoke(new Action(delegate { busy = false; at = DateTime.Now; if (Ready != null) Ready(); })); });
        }
        static void Read()
        {
            BitmapSource b = Moving(); if (b == null) { string f = SetMore.Wall().File; if (string.IsNullOrEmpty(f) || !File.Exists(f)) { Sharp = Soft = null; return; } var i = new BitmapImage(); using (var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { i.BeginInit(); i.CacheOption = BitmapCacheOption.OnLoad; i.CreateOptions = BitmapCreateOptions.IgnoreColorProfile; i.DecodePixelWidth = 960; i.StreamSource = s; i.EndInit(); } i.Freeze(); b = i; } Soft = Small(Small(b, 240), 48); Sharp = b;
        }
        internal static BitmapSource Small(BitmapSource b, int w) { double k = Math.Min(1, (double)w / b.PixelWidth); var t = new WriteableBitmap(new FormatConvertedBitmap(new TransformedBitmap(b, new ScaleTransform(k, k)), PixelFormats.Bgr32, null, 0)); t.Freeze(); return t; }
        // Wallpaper Engine draws in a window of its own, behind the icons. It is asked for one picture; when that is empty, the picture of Windows is used.
        static BitmapSource Moving()
        {
            IntPtr found = IntPtr.Zero; Each one = delegate(IntPtr h, IntPtr l) { if (N.IsWindowVisible(h) && N.Class(h).StartsWith("WPEDesktop")) { RECT q = N.Rect(h); bool main = q.L == 0 && q.T == 0; if (main || found == IntPtr.Zero) found = h; return !main; } return true; }; N.EnumWindows(delegate(IntPtr h, IntPtr l) { string c = N.Class(h); if (c == "WorkerW" || c == "Progman") EnumChildWindows(h, one, IntPtr.Zero); return found == IntPtr.Zero; }, IntPtr.Zero); if (found == IntPtr.Zero) return null; RECT r = N.Rect(found); if (r.W < 200 || r.H < 200) return null; IntPtr holder = GetAncestor(found, 1); RECT p0 = N.Rect(holder); if (holder == IntPtr.Zero || r.L < p0.L || r.T < p0.T || r.R > p0.R || r.B > p0.B) { holder = found; p0 = r; }   // its own picture is empty; the window around it has it, for all screens together
            IntPtr sc = GetDC(IntPtr.Zero), dc = CreateCompatibleDC(sc), bm = CreateCompatibleBitmap(sc, p0.W, p0.H), old = SelectObject(dc, bm); try
            {
                if (!PrintWindow(holder, dc, 2)) return null; SelectObject(dc, old); BitmapSource s = Small(Imaging.CreateBitmapSourceFromHBitmap(bm, IntPtr.Zero, new Int32Rect(r.L - p0.L, r.T - p0.T, r.W, r.H), BitmapSizeOptions.FromEmptyOptions()), 960); BitmapSource t = Small(s, 32); var p = new byte[t.PixelWidth * t.PixelHeight * 4]; t.CopyPixels(p, t.PixelWidth * 4, 0); int lit = 0; for (int i = 0; i < p.Length; i += 4) if (p[i] + p[i + 1] + p[i + 2] > 36) lit++; return lit < 2 ? null : s;   // a black wallpaper with one star on it is a wallpaper too
            }
            finally { SelectObject(dc, old); DeleteObject(bm); DeleteDC(dc); ReleaseDC(IntPtr.Zero, sc); }
        }
    }

    // An example of your own desktop: your wallpaper, your apps, your bar and dock at their real size, only smaller. The glass is drawn by the same code as the real one.
    class LookPicture : FrameworkElement
    {
        DeskStyle s; Skin k; readonly double wide; readonly bool alive; double t = 7.3, cost; bool going, awake; int seen; Action<double> step; Brush accent, pane; Point at = new Point(-1e6, -1e6); static readonly Dictionary<string, ImageSource> icons = new Dictionary<string, ImageSource>();
        // wide: how many real pixels fit in its width. alive: moves by itself, for the one large example; the others move under the pointer.
        public LookPicture(DeskStyle x, double real, bool moves)
        {
            wide = real; alive = moves; Set(x); ClipToBounds = true; Action again = InvalidateVisual; Loaded += delegate { LookWall.Ready -= again; LookWall.Ready += again; LookWall.Need(); if (alive) Run(true); else Rest(); }; Unloaded += delegate { LookWall.Ready -= again; Run(false); CacheMode = null; };
            MouseEnter += delegate { Run(true); }; MouseMove += delegate(object o, System.Windows.Input.MouseEventArgs e) { at = e.GetPosition(this); if (!going) InvalidateVisual(); }; MouseLeave += delegate { at = new Point(-1e6, -1e6); if (!alive) Run(false); InvalidateVisual(); };
        }
        public void Set(DeskStyle x) { s = x; k = SkinArt.Find(x.Skin); Color ti = Themes.FitTint(SetupTheme.Of(s.Tint)); accent = Fixed(SetupTheme.Of(s.Accent)); pane = Fixed(Color.FromArgb((byte)(255 * Themes.Solid(0.8, ti, s.Glass)), ti.R, ti.G, ti.B)); InvalidateVisual(); }
        static Brush Fixed(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; } static readonly Brush white = Fixed(Color.FromArgb(240, 255, 255, 255)), quiet = Fixed(Color.FromArgb(165, 255, 255, 255)), faint = Fixed(Color.FromArgb(36, 255, 255, 255)); static readonly Dictionary<string, FormattedText> texts = new Dictionary<string, FormattedText>();
        void Run(bool on)
        {
            if (!on) { if (going) { going = false; SkinBeat.Remove(step); Rest(); } return; } if (going || App.Preview || Easy.On || Config.Now.AnimationMs == 0) return; going = true; CacheMode = null; if (step == null) step = Step; SkinBeat.Add(step);
        }
        // Standing still it is one picture, so a page full of them scrolls lightly.
        void Rest() { if (alive || App.Preview) return; PresentationSource o = PresentationSource.FromVisual(this); CacheMode = new BitmapCache(o == null || o.CompositionTarget == null ? 1 : o.CompositionTarget.TransformToDevice.M11) { SnapsToDevicePixels = true }; }
        internal static bool Awake;   // tests only: as if you were using the window
        void Step(double dt)
        {
            if (k == null || !IsVisible) return; if (seen-- <= 0) { seen = 30; Window w = Window.GetWindow(this); awake = Awake || w != null && (w.IsActive || IsMouseOver); } if (!awake) return; t += dt; if (SkinBeat.Turn % Skins.Gap(2, cost) != 0) return; InvalidateVisual();
        }
        static FormattedText Text(string x, double size, bool bold, Brush b, FontFamily f = null) { string key = x + "|" + size + bold + b + (f == null ? "" : "i"); FormattedText o; if (texts.TryGetValue(key, out o)) return o; if (texts.Count > 160) texts.Clear(); return texts[key] = new FormattedText(x, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(f ?? Ui.Font, FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal), size, b); }
        ImageSource Icon(Pin p)
        {
            ImageSource i; if (icons.TryGetValue(p.Match, out i)) return i; string id = p.Target.StartsWith("shell:AppsFolder\\", StringComparison.OrdinalIgnoreCase) ? p.Target.Substring(17) : "", path = id == "" ? p.Target : "", exe = id == "" && p.Match.IndexOfAny(new[] { '!', '\\', '/' }) < 0 ? p.Match : ""; if (icons.Count > 60) icons.Clear(); icons[p.Match] = null;
            if (App.Preview) return icons[p.Match] = IconLook.Of(Icons.Pixels(id, path, exe, p.Name, 64)); ImageSource now = Icons.Later(id, path, exe, p.Name, 64, x => { icons[p.Match] = IconLook.Of(x); InvalidateVisual(); }); return icons[p.Match] = now == null ? null : IconLook.Of(now);
        }
        static readonly Color[] tiles = { Color.FromRgb(90, 150, 255), Color.FromRgb(70, 214, 130), Color.FromRgb(140, 116, 255), Color.FromRgb(255, 180, 60), Color.FromRgb(255, 104, 134), Color.FromRgb(90, 210, 220) };
        static readonly Brush ring = Ring(); static Brush Ring() { var g = new LinearGradientBrush(Color.FromRgb(230, 236, 255), Color.FromRgb(255, 178, 140), 45); g.GradientStops.Add(new GradientStop(Color.FromRgb(138, 180, 255), 0.45)); g.Freeze(); return g; }
        static readonly Brush sky = Sky(); static Brush Sky() { var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0.8, 1) }; g.GradientStops.Add(new GradientStop(Color.FromRgb(70, 92, 160), 0)); g.GradientStops.Add(new GradientStop(Color.FromRgb(142, 116, 176), 0.5)); g.GradientStops.Add(new GradientStop(Color.FromRgb(226, 158, 132), 1)); g.Freeze(); return g; }
        protected override void OnRender(DrawingContext d)
        {
            if (ActualWidth < 60 || ActualHeight < 40) return; double z = ActualWidth / wide, W = wide, H = ActualHeight / z; d.PushClip(new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight), 9, 9)); d.PushTransform(new ScaleTransform(z, z)); double began = Pulse.Seconds; var rim = new Pen(faint, 1);
            Action<ImageSource> cover = i => { if (i == null) { d.DrawRectangle(sky, null, new Rect(0, 0, W, H)); return; } double q = Math.Max(W / i.Width, H / i.Height), a = i.Width * q, b = i.Height * q; d.DrawImage(i, new Rect((W - a) / 2, (H - b) / 2, a, b)); }; ImageSource sharp = LookWall.Sharp, soft = LookWall.Soft; cover(sharp); int seed = 0; Point me = new Point(at.X / z, at.Y / z);
            double r = s.Corners == 0 ? 0 : s.Corners == 1 ? 4 : 8;
            Action<double, double, double, double, double, bool> glass = (x, y, w, h, c, strip) =>
            {
                d.PushClip(new RectangleGeometry(new Rect(x, y, w, h), c, c)); cover(soft); d.DrawRectangle(pane, null, new Rect(x, y, w, h)); if (k != null) { d.PushTransform(new TranslateTransform(x, y)); k.Paint(new SkinPen { I = new SkinInk(d), W = w, H = h, R = c, T = t, Px = at.X < -1e5 ? -1e6 : me.X - x, Py = at.X < -1e5 ? -1e6 : me.Y - y, Seed = ++seed, Strip = strip, Low = strip && s.BarLow }); d.Pop(); } d.Pop(); if (k == null && !strip) d.DrawRoundedRectangle(null, rim, new Rect(x + 0.5, y + 0.5, Math.Max(0, w - 1), Math.Max(0, h - 1)), c, c);
            };
            Action<FormattedText, double, double> put = (f, x, y) => d.DrawText(f, new Point(x, y - f.Height / 2)); bool bar = !s.Off.Contains("bar"), dock = !s.Off.Contains("dock"), inBar = s.DockForm == "bar", left = s.DockForm == "left"; double g = s.Gap, bh = bar ? s.BarHeight : 0, by = s.BarLow ? H - bh - g : g, my = by + bh / 2, ic = s.DockIcon, pad = 8, end = W - g - 12; bool inside = inBar && bar, low = bar && s.BarLow;
            // the bar
            if (bar)
            {
                glass(g, by, W - 2 * g, bh, g > 0 ? r : 0, g == 0); d.DrawEllipse(null, new Pen(ring, 2), new Point(g + 24, my), 7, 7); double x = g + 51; if (!s.Off.Contains("spaces")) { d.DrawRoundedRectangle(accent, null, new Rect(x, my - 3, 20, 6), 3, 3); for (int i = 0; i < 3; i++) d.DrawEllipse(quiet, null, new Point(x + 32 + i * 15, my), 2, 2); }
                string now = DateTime.Now.ToString(W < 620 ? "HH:mm" : "ddd d MMM   HH:mm"); FormattedText c = Text(now, 13, false, white); if (s.BarLow || s.Clock == "end") { put(c, end - c.Width, my); end -= c.Width + 14; } else put(c, (W - c.Width) / 2, my); foreach (string glyph in new[] { "\uE713", "\uE995", "\uE701" }) { FormattedText f = Text(glyph, 14, false, white, Ui.Icons); put(f, end - f.Width, my); end -= 28; }
            }
            // the dock, with your own apps
            double foot = low ? bh + g : 0; if (dock && (inside || !inBar))
            {
                List<Pin> pins = Config.Now.Pins ?? new List<Pin>(); double room = left ? H - (low ? foot : bh + 2 * g) - 24 : inside ? Math.Min(W * 0.46, end - 60) : W - 60, step = ic + 8; int n = (int)Math.Max(1, Math.Min(pins.Count == 0 ? 6 : pins.Count, (room - 2 * pad) / step)); double len = n * step - 8, x0, y0; if (left) { x0 = 8 + pad; y0 = (low ? 0 : bh) + (H - bh - len) / 2; glass(8, y0 - pad, ic + 2 * pad, len + 2 * pad, r, false); } else { x0 = inside && s.DockPlace < 0 ? 44 : (W - len) / 2; y0 = inside ? my - ic / 2 : H - foot - 8 - pad - ic; if (!inside) glass(x0 - pad, y0 - pad, len + 2 * pad, ic + 2 * pad, r, false); }
                for (int i = 0; i < n; i++) { var box = left ? new Rect(x0, y0 + i * step, ic, ic) : new Rect(x0 + i * step, y0, ic, ic); ImageSource pic = i < pins.Count ? Icon(pins[i]) : null; if (pic != null) d.DrawImage(pic, box); else d.DrawRoundedRectangle(new SolidColorBrush(tiles[i % 6]), null, new Rect(box.X + ic * 0.06, box.Y + ic * 0.06, ic * 0.88, ic * 0.88), ic * 0.22, ic * 0.22); if (i < 2) { if (left) d.DrawEllipse(i == 0 ? accent : quiet, null, new Point(x0 - 5, box.Y + ic / 2), 1.8, 1.8); else d.DrawRoundedRectangle(i == 0 ? accent : quiet, null, new Rect(box.X + ic / 2 - (i == 0 ? 6 : 2), box.Bottom + 2.5, i == 0 ? 12 : 4, 2.6), 1.3, 1.3); } }
                if (!inside && !left) foot += ic + 2 * pad + 8;
            }
            // a panel, as large as there is room for
            double pt = (low ? 0 : bar ? bh + g : 0) + 10, pb = H - foot - 10, pw = Math.Min(296, W * 0.56), ph = Math.Min(208, pb - pt), px = s.BarLow || W < 620 ? W - pw - 14 - g : W * 0.5 - pw / 2 + W * 0.2, py = low ? pb - ph : pt; if (ph < 60) { d.Pop(); d.Pop(); return; } glass(px, py, pw, ph, r, false); put(Text("Sound", 15, true, white), px + 18, py + 25); FormattedText per = Text("68%", 12.5, false, quiet); put(per, px + pw - 18 - per.Width, py + 25);
            double sx = px + 18, sw = pw - 36, sy = py + 54; d.DrawRoundedRectangle(faint, null, new Rect(sx, sy - 2.5, sw, 5), 2.5, 2.5); d.DrawRoundedRectangle(accent, null, new Rect(sx, sy - 2.5, sw * 0.68, 5), 2.5, 2.5); d.DrawEllipse(Brushes.White, null, new Point(sx + sw * 0.68, sy), 7, 7); string[] rows = { "\uE7F5", "Speakers", "\uE7F6", "Headphones", "\uE720", "Microphone" }; for (int i = 0; i < 3 && 78 + i * 40 + 34 < ph; i++) { double y = py + 78 + i * 40; if (i == 0) d.DrawRoundedRectangle(Ui.B(26, 255, 255, 255), null, new Rect(px + 10, y, pw - 20, 34), Math.Min(r, 8), Math.Min(r, 8)); put(Text(rows[i * 2], 15, false, i == 0 ? accent : quiet, Ui.Icons), px + 21, y + 17); put(Text(rows[i * 2 + 1], 13, false, i == 0 ? white : quiet), px + 48, y + 17); if (i == 0) put(Text("\uE73E", 12, false, accent, Ui.Icons), px + pw - 34, y + 17); } d.Pop(); d.Pop(); cost += ((Pulse.Seconds - began) * 1000 - cost) * 0.1;
        }
    }

    // Settings > Personalise: layout, glass and colours are three layers of one thing. Three pages with the same head: your desktop as it will be, and the way to the other two.
    static class LookTabs
    {
        public static readonly string[] Pages = { "Style", "Themes", "Colours" };
        public static bool Tucked(SetSub x) { return x.Page == "look" && Array.IndexOf(Pages, x.Name) > 0; }
        // Now, with another glass or other colours over it.
        public static DeskStyle With(Skin k) { DeskStyle s = Styles.Now(); if (k == null) { if (s.Skin != "") { Theme t = Themes.All().Find(x => x.Id == "halo"); Dress(s, t.Accent, t.Tint, t.Glass, t.Corners, ""); } } else Dress(s, k.Accent, k.Tint, k.Glass, k.Corners, k.Id); return s; }
        internal static void Dress(DeskStyle s, string accent, string tint, int glass, int corners, string skin) { s.Accent = accent; s.Tint = tint; s.Glass = glass; s.Corners = corners; s.Skin = skin; }
        // How a style becomes when your own glass and colours stay.
        public static DeskStyle Kept(DeskStyle x) { if (!Config.Now.Theme.Keep) return x; DeskStyle s = x.Copy(), n = Styles.Now(); Dress(s, n.Accent, n.Tint, n.Glass, n.Corners, n.Skin); return s; }
        public static LookPicture Head(SetPage p, int here)
        {
            var big = new LookPicture(Styles.Now(), 860, true) { Height = 286 }; p.Children.Add(new Border { Child = big, CornerRadius = new CornerRadius(12), BorderBrush = SetHalo.Rim, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 0, 12) });
            p.Children.Add(new SetPick(new[] { "1  Layout", "2  Themes", "3  Colours" }, here, n => { if (n != here) p.View.Go("look", Pages[n]); }) { HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 0, 0, 6) }); p.Children.Add(SetPaint.Wrap(new[] { "Where the bar and the dock stand, and how windows behave. Point at one to see it above", "How everything looks and moves. Fits over every layout", "Accent and tint, for when you want it plain. A ready-made set puts the moving theme off" }[here], 12.5, SetPaint.Quiet, false).At(4, 0, 0, 14)); return big;
        }
        public static void Checks(Dictionary<string, Action> all)
        {
            all["look-check"] = delegate
            {
                var o = new System.Text.StringBuilder(); int bad = 0; Action<string, bool> ok = (n, r) => { if (!r) bad++; o.AppendLine((r ? "ok    " : "FAIL  ") + n); }; Config was = Config.Now; try
                {
                    Config.Now = new Config(); Skins.Set(Config.Now, SkinArt.Find("stars")); Config.Now.Theme.Keep = true; DeskStyle s = Kept(Styles.Find("win11")); ok("another layout keeps your glass", s.Skin == "stars" && s.BarLow && s.Accent == SkinArt.Find("stars").Accent && Styles.Find("win11").Skin == ""); Styles.Put(s); ok("and has it when it is used", Config.Now.Theme.Skin == "stars" && Config.Now.Shell.BarLow); Config.Now.Theme.Keep = false; ok("or brings its own", Kept(Styles.Find("mac")).Skin == "liquid"); ok("plain glass", With(null).Skin == "" && With(SkinArt.Find("gold")).Skin == "gold"); foreach (string x in Pages) ok("page " + x, SetTable.Part("look", x) != null);
                    Config.Now = was; LookWall.Try = Environment.GetEnvironmentVariable("HALO_SKY") != "1"; try { LookWall.Need(); } catch (Exception e) { o.AppendLine("wallpaper: " + e.Message); } ok("wallpaper: " + (LookWall.Sharp == null ? "none, the sky instead" : LookWall.Sharp.Width.ToString("0") + " wide"), LookWall.Sharp == null || LookWall.Soft != null);
                    foreach (DeskStyle x in Styles.All) App.Shoot(new LookPicture(x, 860, false) { Width = 860, Height = 340 }, 860, 340, "look-" + x.Id); var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Width = 1500, Background = Ui.B(255, 14, 15, 20) }; foreach (Skin k in SkinArt.All) grid.Children.Add(new LookPicture(With(k), 470, false) { Margin = new Thickness(8), Height = 290 }); int tall = (SkinArt.All.Length + 2) / 3 * 306; grid.Height = tall; App.Shoot(grid, 1500, tall, "look-glass"); var watch = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 10; i++) App.Shoot(new LookPicture(With(SkinArt.All[1]), 470, false) { Width = 470, Height = 290 }, 470, 290, "look-time"); o.AppendLine("one example, saved as a file: " + (watch.ElapsedMilliseconds / 10) + " ms");
                }
                finally { Config.Now = was; LookWall.Try = false; }
                o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); File.WriteAllText(Path.Combine(App.outDir, "look-check.txt"), o.ToString());
            };
        }
    }
}

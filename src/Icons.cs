using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Halo
{
    // One icon theme for the whole shell: every app gets the same squircle tile. Well known apps are drawn here as vectors,
    // every other app has its own icon placed on (or grown into) a matching tile. A PNG in the "icons" folder next to Halo.exe wins.
    // All painting happens on one background thread, so any thread may ask for an icon; results are frozen.
    public static partial class Icons
    {
        class Entry { public BitmapSource Pic; public int Bytes; public long Used; }
        static readonly Dictionary<string, Entry> cache = new Dictionary<string, Entry>(); static long bytes, clock; const long Limit = 28 * 1024 * 1024;
        static readonly object gate = new object(); static Dispatcher painter;

        // Drawn at twice the size asked for, so it stays sharp when zoomed or on a scaled screen. Waits for the picture: do not call it on the UI thread for a long list.
        public static ImageSource For(string id, string path, string exe, string name, double size) { return Pixels(id, path, exe, name, (int)Math.Ceiling(size * 2)); }
        public static ImageSource Pixels(string id, string path, string exe, string name, int px)
        {
            px = Snap(px); string k = Key(id, path, exe, name, px); BitmapSource b = Cached(k); if (b != null) return b;
            try { return (BitmapSource)Painter().Invoke(new Func<BitmapSource>(delegate { return Paint(k, id, path, exe, name, px); })); }
            catch (Exception e) { Log.Write("icon " + name + ": " + e.Message); return Empty(); }
        }
        // Returns the icon at once when it is known; otherwise null, and calls ready on the calling thread's dispatcher later.
        public static ImageSource Later(string id, string path, string exe, string name, int px, Action<ImageSource> ready)
        {
            px = Snap(px); string k = Key(id, path, exe, name, px); BitmapSource b = Cached(k); if (b != null) return b; Dispatcher home = Dispatcher.CurrentDispatcher;
            Painter().BeginInvoke(new Action(delegate { BitmapSource p; try { p = Paint(k, id, path, exe, name, px); } catch (Exception e) { Log.Write("icon " + name + ": " + e.Message); p = Empty(); } home.BeginInvoke(new Action(delegate { ready(p); })); }));
            return null;
        }
        // As Later, for programs that may have no icon in their file: spare (called on the painter's thread) then gives a small picture to put on a tile. Such tiles are not kept.
        public static ImageSource Later(string id, string path, string name, int px, Func<BitmapSource> spare, Action<ImageSource> ready)
        {
            px = Snap(px); string k = Key(id, path, "", name, px); BitmapSource b = Cached(k); if (b != null) return b; Dispatcher home = Dispatcher.CurrentDispatcher;
            Painter().BeginInvoke(new Action(delegate { BitmapSource p; try { p = Paint(k, id, path, "", name, px, spare); } catch (Exception e) { Log.Write("icon " + name + ": " + e.Message); p = Empty(); } home.BeginInvoke(new Action(delegate { ready(p); })); }));
            return null;
        }
        // One of Halo's own drawings by name: "halo", "terminal", "apps", "settings", "explorer" ... Never waits for the painter, so it is safe on the UI thread.
        public static ImageSource Tile(string key, double size)
        {
            int px = Snap((int)Math.Ceiling(size * 2)); string w = (key ?? "").ToLowerInvariant(), k = "tile:" + w + "|" + px; return Cached(k) ?? Keep(k, Render(w.StartsWith("stream:") ? Streamed("Halo.Stream." + w.Substring(7) + "!App") : Logo(w) ?? Letter(key ?? ""), px));
        }
        // Forget everything, for example after the user changed the icons folder.
        public static void Clear() { lock (gate) { cache.Clear(); bytes = 0; } }

        static int Snap(int px) { return px <= 32 ? 32 : px >= 512 ? 512 : (px + 7) / 8 * 8; }
        static string Key(string id, string path, string exe, string name, int px) { return (id + "|" + path + "|" + exe + "|" + name + "|" + px).ToLowerInvariant(); }
        static BitmapSource Cached(string k) { lock (gate) { Entry e; if (!cache.TryGetValue(k, out e)) return null; e.Used = ++clock; return e.Pic; } }
        static BitmapSource Empty() { var b = BitmapSource.Create(1, 1, 96, 96, PixelFormats.Pbgra32, null, new byte[4], 4); b.Freeze(); return b; }
        static Dispatcher Painter()
        {
            lock (gate)
            {
                if (painter != null) return painter; var ready = new ManualResetEvent(false);
                var t = new Thread(delegate() { painter = Dispatcher.CurrentDispatcher; ready.Set(); Dispatcher.Run(); }) { IsBackground = true, Name = "Icon painter", Priority = ThreadPriority.BelowNormal };
                t.SetApartmentState(ApartmentState.STA); t.Start(); ready.WaitOne(); return painter;
            }
        }
        static BitmapSource Paint(string k, string id, string path, string exe, string name, int px) { return Paint(k, id, path, exe, name, px, null); }
        static BitmapSource Paint(string k, string id, string path, string exe, string name, int px, Func<BitmapSource> spare)
        {
            BitmapSource b = Cached(k); if (b != null) return b;
            bool loose = false; b = Render(Compose(id ?? "", path ?? "", exe ?? "", name ?? "", spare, ref loose), px); return loose ? b : Keep(k, b);
        }
        static BitmapSource Keep(string k, BitmapSource b)
        {
            int px = b.PixelWidth; lock (gate)
            {
                Entry had; if (cache.TryGetValue(k, out had)) return had.Pic;
                var e = new Entry { Pic = b, Bytes = px * px * 4, Used = ++clock }; bytes += e.Bytes; cache[k] = e;
                if (bytes > Limit) foreach (var old in cache.OrderBy(x => x.Value.Used).Take(cache.Count / 3).ToList()) { bytes -= old.Value.Bytes; cache.Remove(old.Key); }
            }
            return b;
        }
        static BitmapSource Render(Drawing d, int px)
        {
            var v = new DrawingVisual(); RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality);
            using (DrawingContext c = v.RenderOpen()) { c.PushTransform(new ScaleTransform(px / 100.0, px / 100.0)); c.DrawDrawing(d); }
            var r = new RenderTargetBitmap(px, px, 96, 96, PixelFormats.Pbgra32); r.Render(v); Hush.Here(); var raw = new byte[px * px * 4]; r.CopyPixels(raw, px * 4, 0);
            var b = BitmapSource.Create(px, px, 96, 96, PixelFormats.Pbgra32, null, raw, px * 4); b.Freeze(); return b;
        }

        // ---- which picture
        static Drawing Compose(string id, string path, string exe, string name, Func<BitmapSource> spare, ref bool loose)
        {
            if (exe == "" && path != "" && path.IndexOf("shell:", StringComparison.OrdinalIgnoreCase) != 0) exe = Stem(path);
            if (exe == "" && id.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && id.IndexOf('\\') >= 0) exe = Stem(id);
            if (path.IndexOf("\\opera gx\\", StringComparison.OrdinalIgnoreCase) >= 0 && (exe.Equals("opera", StringComparison.OrdinalIgnoreCase) || exe.Equals("browser_assistant", StringComparison.OrdinalIgnoreCase))) exe = "*operagx";   // plain Opera uses the same file names
            Drawing own = Override(exe, name, id); if (own != null) return own; if (FilmWeb.Is(id)) return Streamed(id) ?? Letter(name);
            string w = Which(id.ToLowerInvariant(), exe.ToLowerInvariant(), name.Trim().ToLowerInvariant()); Drawing d = w == null ? null : Logo(w); if (d != null) return d;
            BitmapSource b = null; if (id != "") b = N.Icon("shell:AppsFolder\\" + id, 256); if (b == null && path != "" && (spare == null || HasIcon(path))) b = N.Icon(path, 256);
            d = b == null ? null : Fit(b, 24); if (d == null && spare != null) { b = spare(); if (b != null) { d = Fit(b, 12); loose = true; } }
            return d ?? Letter(name);
        }
        [System.Runtime.InteropServices.DllImport("shell32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern uint ExtractIconEx(string f, int i, IntPtr big, IntPtr small, uint n);
        static bool HasIcon(string path) { uint n = ExtractIconEx(path, -1, IntPtr.Zero, IntPtr.Zero, 0); return n > 0 && n != uint.MaxValue; }   // only counts; the shell would hand out a blank window picture for a file without one
        static string Stem(string p) { try { return Path.GetFileNameWithoutExtension(p) ?? ""; } catch { return ""; } }
        static Drawing Override(string exe, string name, string id)
        {
            try
            {
                string dir = Path.Combine(Config.Dir, "icons"); if (!Directory.Exists(dir)) return null;
                foreach (string s in new[] { exe, name, id })
                {
                    if (s == "" || s.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) continue; string f = Path.Combine(dir, s + ".png"); if (!File.Exists(f)) continue;
                    var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.StreamSource = new MemoryStream(File.ReadAllBytes(f)); b.EndInit(); b.Freeze();
                    var c = new FormatConvertedBitmap(b, PixelFormats.Pbgra32, null, 0); c.Freeze(); int st = c.PixelWidth * 4; var px = new byte[st * c.PixelHeight]; c.CopyPixels(px, st, 0);
                    bool square = px[3] > 200 && px[st - 1] > 200 && px[px.Length - 1] > 200; double w = c.PixelWidth, h = c.PixelHeight, k = 92 / (square ? Math.Min(w, h) : Math.Max(w, h)); var r = new Rect(50 - w * k / 2, 50 - h * k / 2, w * k, h * k);
                    return Draw(g => { if (square) Tile(g, Colors.Gray, Colors.Gray, x => x.DrawImage(c, r)); else g.DrawImage(c, r); });
                }
            }
            catch (Exception e) { Log.Write("own icon: " + e.Message); }
            return null;
        }
        static string Which(string id, string exe, string name)
        {
            if (name == "apps" && id == "" && exe == "*launcher") return "apps"; if (id.Contains("._crx_")) return null;   // web apps keep their own icon
            string[] t =
            {   // logo | exe names | part of the app id | exact names
                "explorer||microsoft.windows.explorer|file explorer", "brave|brave|=brave|brave", "spotify|spotify|spotifyab.spotifymusic|spotify", "discord|discord,discordptb,discordcanary|com.squirrel.discord|discord",
                "steam|steam,steamwebhelper||steam", "claude|claude|claude_pzs8sxrjxfjjc|claude", "terminal|windowsterminal,wt|microsoft.windowsterminal|terminal,windows terminal,halo terminal", "powershell|powershell,pwsh||windows powershell,windows powershell (x86)", "cmd|cmd||command prompt",
                "settings|systemsettings|windows.immersivecontrolpanel|settings", "paint|mspaint|microsoft.paint_|paint", "notepad|notepad|microsoft.windowsnotepad|notepad", "calculator|calculatorapp|microsoft.windowscalculator|calculator", "taskmgr|taskmgr||task manager",
                "photos|photos|microsoft.onedrive.photos,microsoft.windows.photos|photos", "store|winstore.app|microsoft.windowsstore|microsoft store", "chrome|chrome|=chrome|google chrome", "vscode|code|microsoft.visualstudiocode|visual studio code",
                "word|winword|office.winword|word", "excel|excel|office.excel|excel", "powerpoint|powerpnt|office.powerpnt|powerpoint", "outlook|outlook,olk|office.outlook,microsoft.outlookforwindows|outlook,outlook (classic)",
                "epic|epicgameslauncher||epic games launcher", "valorant|valorant,valorant-win64-shipping||valorant",
                "security|securityhealthsystray,sechealthui|microsoft.sechealthui|windows security", "nvidia|nvidia app,nvcontainer||nvidia app", "operagx|*operagx||opera gx,opera gx browser",
                "icloud|icloud,icloudhome,icloudservices,iclouddrive,icloudhome-appx,icloudservices-appx,iclouddrive-appx||icloud", "onedrive|onedrive||onedrive,microsoft onedrive", "halo|halo,*halo||halo"
            };
            foreach (string row in t)
            {
                string[] c = row.Split('|');
                if (name != "" && c[3].Split(',').Contains(name)) return c[0];
                if (id != "" && c[2] != "" && c[2].Split(',').Any(x => x[0] == '=' ? id == x.Substring(1) : id.Contains(x))) return c[0];
                if (exe != "" && c[1].Split(',').Contains(exe)) return c[0];
            }
            return id == "" && exe == "explorer" ? "explorer" : null;
        }

        // ---- drawing helpers, all on a 100 x 100 field; the tile covers 4 to 96
        static Color Hex(string s) { return (Color)ColorConverter.ConvertFromString(s); }
        static Color A(byte a, Color c) { return Color.FromArgb(a, c.R, c.G, c.B); }
        static Brush Solid(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
        static Brush Solid(string s) { return Solid(Hex(s)); }
        static Brush Down(Color a, Color b) { var g = new LinearGradientBrush(a, b, 90); g.Freeze(); return g; }
        static Brush Down(string a, string b) { return Down(Hex(a), Hex(b)); }
        static Pen Line(Brush b, double w) { var p = new Pen(b, w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; p.Freeze(); return p; }
        static Drawing Draw(Action<DrawingContext> a) { var g = new DrawingGroup(); RenderOptions.SetBitmapScalingMode(g, BitmapScalingMode.HighQuality); using (DrawingContext c = g.Open()) a(c); g.Freeze(); return g; }
        static readonly Geometry Shape = Squircle(50, 50, 46);
        // Continuous corners as on Apple's icons: the bend starts long before the end of the straight side and has no visible joint, unlike a rounded rectangle.
        static Geometry Squircle(double cx, double cy, double half)
        {
            double r = half * 2 * 0.2237; var g = new StreamGeometry(); double[] k = { 1.52866, 0, 1.08849, 0, 0.86841, 0, 0.63149, 0.07491, 0.37282, 0.16906, 0.16906, 0.37282, 0.07491, 0.63149, 0, 0.86841, 0, 1.08849, 0, 1.52866 };
            using (StreamGeometryContext c = g.Open()) for (int q = 0; q < 4; q++)
                {
                    var p = new Point[10]; for (int i = 0; i < 10; i++) { double x = half - k[i * 2] * r, y = -half + k[i * 2 + 1] * r; for (int n = 0; n < q; n++) { double z = x; x = -y; y = z; } p[i] = new Point(cx + x, cy + y); }   // one corner, turned four times
                    if (q == 0) c.BeginFigure(p[0], true, true); else c.LineTo(p[0], true, true);
                    for (int i = 1; i < 10; i += 3) c.BezierTo(p[i], p[i + 1], p[i + 2], true, true);
                }
            g.Freeze(); return g;
        }
        static readonly Brush Gloss = Stops(0, "#26FFFFFF", 0.5, "#00FFFFFF", 0.72, "#00000000", 1, "#1C000000"), Rim = Stops(0, "#80FFFFFF", 0.3, "#24FFFFFF", 0.75, "#14FFFFFF", 1, "#2EFFFFFF");
        static Brush Stops(params object[] s) { var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) }; for (int i = 0; i < s.Length; i += 2) g.GradientStops.Add(new GradientStop(Hex((string)s[i + 1]), Convert.ToDouble(s[i]))); g.Freeze(); return g; }
        static void Tile(DrawingContext c, Color top, Color bottom, Action<DrawingContext> inside)
        {
            c.PushTransform(new TranslateTransform(0, 1.3)); foreach (double w in new[] { 5.4, 3.6, 1.8 }) c.DrawGeometry(null, Line(Solid(Color.FromArgb(20, 0, 0, 0)), w), Shape); c.Pop();   // soft shadow
            c.DrawGeometry(Down(top, bottom), null, Shape); c.PushClip(Shape); inside(c); c.DrawGeometry(Gloss, null, Shape); c.DrawGeometry(null, Line(Rim, 2.4), Shape); c.Pop();
        }
        static Drawing Tiled(string top, string bottom, Action<DrawingContext> inside) { return Draw(c => Tile(c, Hex(top), Hex(bottom), inside)); }
        static void Round(DrawingContext c, Brush b, double x, double y, double w, double h, double r) { c.DrawRoundedRectangle(b, null, new Rect(x, y, w, h), r, r); }
        static void Dot(DrawingContext c, Brush b, double x, double y, double r) { c.DrawEllipse(b, null, new Point(x, y), r, r); }
        static void Stroke(DrawingContext c, Brush b, double w, string path) { c.DrawGeometry(null, Line(b, w), Path_(path)); }
        static Geometry Path_(string svg) { Geometry g = Geometry.Parse(Clean(svg)); g.Freeze(); return g; }
        // Places a shape so that it is centred on the tile and its longest side has the given length; a faint shadow lifts it off the tile.
        static void Mark(DrawingContext c, Geometry g, Brush b, double size, double dx, double dy)
        {
            Rect r = g.Bounds; double k = size / Math.Max(r.Width, r.Height); var m = new Matrix(k, 0, 0, k, 50 + dx - (r.X + r.Width / 2) * k, 50 + dy - (r.Y + r.Height / 2) * k);
            c.PushTransform(new MatrixTransform(m)); c.PushTransform(new TranslateTransform(0, 1.2 / k)); c.DrawGeometry(Solid(Color.FromArgb(34, 0, 0, 0)), null, g); c.Pop(); c.DrawGeometry(b, null, g); c.Pop();
        }
        // SVG allows "0 01.5" for arc flags; WPF does not. Rewrites a path with every number apart.
        static string Clean(string s)
        {
            var o = new StringBuilder(); char cmd = 'M'; int i = 0, n = 0;
            while (i < s.Length)
            {
                char ch = s[i];
                if (char.IsLetter(ch)) { cmd = ch; n = 0; o.Append(' ').Append(ch).Append(' '); i++; continue; }
                if (ch == ' ' || ch == ',' || ch == '\n' || ch == '\r') { i++; continue; }
                if ((cmd == 'a' || cmd == 'A') && (n % 7 == 3 || n % 7 == 4)) { o.Append(ch).Append(' '); i++; n++; continue; }
                int st = i; if (s[i] == '-' || s[i] == '+') i++; bool dot = false; while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.' && !dot)) { if (s[i] == '.') dot = true; i++; }
                if (i == st) { i++; continue; } o.Append(s, st, i - st).Append(' '); n++;
            }
            return o.ToString();
        }

        // ---- the hand-drawn set
        static readonly Brush White = Solid("#FFFFFF");
        static Drawing Logo(string w)
        {
            switch (w)
            {
                case "apps": return Tiled("#FBFCFE", "#CFD6E2", c =>
                    {
                        string[] k = { "#FF6B6B", "#E03E52", "#FFB547", "#F58A1F", "#5BD98A", "#22AE63", "#4DB8FF", "#1F7FEA", "#A98BFF", "#7450E8", "#FF8AC0", "#E44C93", "#46D9D0", "#16A5A6", "#FFD84D", "#F2AE14", "#8A97AD", "#5D6880" };
                        for (int i = 0; i < 9; i++) Round(c, Down(k[i * 2], k[i * 2 + 1]), 22.5 + i % 3 * 20, 22.5 + i / 3 * 20, 15, 15, 4.6);
                    });
                case "explorer": return Tiled("#6CCBFF", "#1877EC", c =>
                    {
                        c.DrawGeometry(Down("#F6B23C", "#E08C16"), null, Path_("M22 36 A5 5 0 0 1 27 31 H41.5 A5 5 0 0 1 45.2 32.6 L49.3 37 H73 A5 5 0 0 1 78 42 V60 H22 Z"));
                        Round(c, Solid("#FFFFFF"), 28, 41, 44, 18, 2.4);
                        c.DrawGeometry(Solid(Color.FromArgb(40, 120, 60, 0)), null, Path_("M22 46.6 H78 V60 H22 Z")); c.DrawRoundedRectangle(Down("#FFE07A", "#FFBC31"), null, new Rect(22, 48, 56, 24.5), 5, 5);
                        c.DrawRectangle(Solid(Color.FromArgb(120, 255, 255, 255)), null, new Rect(26.5, 48, 47, 0.9));
                    });
                case "brave": return Tiled("#FF7A45", "#EE3014", c => Mark(c, Path_(Svg.Brave), White, 60, 0, 0.5));
                case "spotify": return Tiled("#33E676", "#13AD4C", c => { var g = Path_(Svg.SpotifyWaves); Mark(c, g, Solid("#08210F"), 60, 0, 0); });
                case "discord": return Tiled("#7C88FF", "#4650E0", c => Mark(c, Path_(Svg.Discord), White, 61, 0, 0));
                case "steam": return Tiled("#15233F", "#1C7CC4", c =>
                    {
                        var arm = Geometry.Combine(new EllipseGeometry(new Point(12, 12), 11.96, 11.96), Path_(Svg.Steam), GeometryCombineMode.Exclude, null, 0.002, ToleranceType.Absolute); arm.Freeze();
                        c.PushTransform(new MatrixTransform(4.3, 0, 0, 4.3, -3.2, -1.6)); c.DrawGeometry(White, null, arm); c.Pop();
                    });
                case "claude": return Tiled("#E8906F", "#CB5F3D", c => Mark(c, Path_(Svg.Claude), Solid("#FFF8F1"), 61, 0, 0));
                case "terminal": return Tiled("#2C3040", "#0E1016", c => { Ring(c, 27.5, 5); Stroke(c, White, 6.4, "M45 39.5 L55.5 50 L45 60.5"); });
                case "halo": return Tiled("#2C3040", "#0E1016", c => Ring(c, 26, 7));
                case "security": return Tiled("#4FB2FF", "#0B53C6", c =>
                    {
                        var g = Path_("M50 21 C57 26.8 66 29.6 76 29.8 V49 C76 63.8 65.8 74 50 80 C34.2 74 24 63.8 24 49 V29.8 C34 29.6 43 26.8 50 21 Z"); Mark(c, g, White, 59, 0, 0.5);
                        c.PushClip(g); Brush q = Solid("#A9D3FF"); c.DrawRectangle(q, null, new Rect(50, 0, 50, 50.5)); c.DrawRectangle(q, null, new Rect(0, 50.5, 50, 50)); c.Pop();
                    });
                case "nvidia": return Tiled("#8FD11B", "#4B8A00", c => Mark(c, Path_(Svg.Nvidia), White, 64, 0, 0));
                case "operagx": return Tiled("#3A1722", "#12060B", c => { var g = Geometry.Combine(new EllipseGeometry(new Point(50, 50), 29, 29), new EllipseGeometry(new Point(50, 50), 12.6, 21.5), GeometryCombineMode.Exclude, null, 0.002, ToleranceType.Absolute); g.Freeze(); Mark(c, g, Down("#FF5B7C", "#E3002F"), 58, 0, 0); });
                case "icloud": return Tiled("#FFFFFF", "#D9E6F8", c => Mark(c, Path_(Svg.Cloud), Down("#62CBFF", "#1C74EE"), 64, 0, 0));
                case "onedrive": return Tiled("#3FB4FF", "#0A4FBE", c =>
                    {
                        c.PushTransform(new MatrixTransform(0.8, 0, 0, 0.8, -1.5, 3)); c.DrawGeometry(Solid("#8FD0FF"), null, Path_(Svg.Cloud)); c.Pop();
                        c.PushTransform(new MatrixTransform(0.94, 0, 0, 0.94, 6, 8)); c.DrawGeometry(Down("#FFFFFF", "#DDEEFF"), null, Path_(Svg.Cloud)); c.Pop();
                    });
                case "cmd": return Tiled("#2B2E34", "#050506", c => { Stroke(c, Solid("#E8EBF0"), 6.2, "M25 36 L38 48.5 L25 61"); Stroke(c, Solid("#8B93A1"), 6.2, "M46 62 H64"); });
                case "powershell": return Tiled("#5E9BFF", "#1F4FC0", c => { Stroke(c, White, 7, "M34 31 L53 49.5 L30 68"); Stroke(c, White, 7, "M54 68 H70"); });
                case "settings": return Tiled("#A9B2C1", "#59626F", c => { Mark(c, Gear(), Down("#FFFFFF", "#E4E9F1"), 63, 0, 0); });
                case "paint": return Tiled("#FFFFFF", "#DDE4EF", c =>
                    {
                        c.DrawGeometry(Down("#5AB8FF", "#2C7BEA"), null, Path_("M50 22 C32.5 22 20 34.5 20 50 C20 65.5 33 78 49 78 C54.6 78 57.4 74.4 56.6 70 C55.7 65.2 58.4 61.5 63.6 61.5 H69 C75.6 61.5 80 57 80 50 C80 34 67 22 50 22 Z"));
                        Dot(c, Solid("#FFD23F"), 36.5, 38.5, 5.4); Dot(c, Solid("#FF5D5D"), 53, 33.5, 5.4); Dot(c, Solid("#FFFFFF"), 67.3, 42.8, 5.4); Dot(c, Solid("#4BE08A"), 32.6, 54.8, 5.4);
                    });
                case "notepad": return Tiled("#FFFFFF", "#E3E9F2", c =>
                    {
                        c.DrawRectangle(Down("#5CC9FA", "#2B95E6"), null, new Rect(0, 0, 100, 29)); c.DrawRectangle(Solid(Color.FromArgb(30, 0, 40, 90)), null, new Rect(0, 29, 100, 1));
                        for (int i = 0; i < 5; i++) Round(c, Solid(Color.FromArgb(235, 255, 255, 255)), 22.4 + i * 12.8, 13.5, 4, 9.5, 2);
                        Brush b = Solid("#9AA7BA"); Stroke(c, b, 4, "M25 43.5 H75"); Stroke(c, b, 4, "M25 56 H75"); Stroke(c, b, 4, "M25 68.5 H56");
                    });
                case "calculator": return Tiled("#565C69", "#1F2228", c =>
                    {
                        Round(c, Solid(Color.FromArgb(235, 208, 240, 226)), 23, 21, 54, 14, 4.5); Brush k = Down("#F4F6FA", "#CDD4DF"), o = Down("#FFB04A", "#FF8412");
                        for (int y = 0; y < 3; y++) for (int x = 0; x < 4; x++) Dot(c, x == 3 ? o : k, 28.2 + x * 14.5, 46.5 + y * 13.6, 5.2);
                    });
                case "taskmgr": return Tiled("#2FD0B8", "#0B6F83", c => { Stroke(c, Solid(Color.FromArgb(70, 255, 255, 255)), 2, "M18 66 H82"); Stroke(c, White, 6, "M19 53 H33 L42 31 L54 68 L62.5 47.5 L66 53 H81"); });
                case "photos": return Tiled("#7FD4FF", "#1E63E6", c =>
                    {
                        Dot(c, Down("#FFF3B0", "#FFD24A"), 66.5, 32.5, 8); c.DrawGeometry(Solid(Color.FromArgb(150, 255, 255, 255)), null, Path_("M34 100 L62 54.5 Q67 47 72 54.5 L104 100 Z"));
                        c.DrawGeometry(Down("#FFFFFF", "#DCEBFF"), null, Path_("M-8 100 L33.5 43.5 Q39 36.5 44.5 43.5 L86 100 Z"));
                    });
                case "store": return Tiled("#5AB4FF", "#0F5FD8", c =>
                    {
                        c.DrawGeometry(null, Line(Solid("#FFFFFF"), 4.4), Path_("M38.5 37 V32.5 A6 6 0 0 1 44.5 26.5 H55.5 A6 6 0 0 1 61.5 32.5 V37")); c.DrawGeometry(Down("#FFFFFF", "#E6EEF9"), null, Path_("M22.5 41 A4 4 0 0 1 26.5 37 H73.5 A4 4 0 0 1 77.5 41 V66 A9 9 0 0 1 68.5 75 H31.5 A9 9 0 0 1 22.5 66 Z"));
                        c.DrawRectangle(Solid("#F25022"), null, new Rect(39, 45, 10, 10)); c.DrawRectangle(Solid("#7FBA00"), null, new Rect(51, 45, 10, 10)); c.DrawRectangle(Solid("#00A4EF"), null, new Rect(39, 57, 10, 10)); c.DrawRectangle(Solid("#FFB900"), null, new Rect(51, 57, 10, 10));
                    });
                case "chrome": return Tiled("#FFFFFF", "#DFE5EE", c =>
                    {
                        string[] k = { "#FFD23F", "#FBBC04", "#34B85A", "#188038", "#F2564A", "#D93025" };
                        for (int i = 0; i < 3; i++) { c.PushTransform(new RotateTransform(i * 120, 50, 50)); c.DrawGeometry(Solid(k[i * 2]), null, Path_("M50 34.5 H76.85 A31 31 0 0 1 50 81 L63.42 57.75 A15.5 15.5 0 0 0 50 34.5 Z")); c.Pop(); }
                        Dot(c, White, 50, 50, 15.6); Dot(c, Down("#5AA2FF", "#1A66E0"), 50, 50, 12);
                    });
                case "vscode": return Tiled("#3FB3F7", "#0A5DB0", c => Mark(c, Path_(Svg.VsCode), White, 56, -1, 0));
                case "word": return Office("#5AB1FF", "#1549B4", c => Stroke(c, White, 7.4, "M26 34 L37 67 L50 38 L63 67 L74 34"));
                case "excel": return Office("#4BD387", "#0A6638", c => Stroke(c, White, 7.8, "M34 33 L66 67 M66 33 L34 67"));
                case "powerpoint": return Office("#FF9A66", "#C2341A", c => Stroke(c, White, 7.8, "M38 69 V32.5 H52 A11.5 11.5 0 0 1 52 55.5 H38"));
                case "outlook": return Tiled("#4FC3FF", "#0A55BF", c => { Round(c, Down("#FFFFFF", "#DCEBFB"), 21, 31, 58, 39, 6); Stroke(c, Solid("#2C84DB"), 3.8, "M25.5 37 L46.6 53.2 A5.6 5.6 0 0 0 53.4 53.2 L74.5 37"); });
                case "epic": return Tiled("#3F4046", "#0D0D0F", c => { var g = Path_("F0 " + Svg.Epic); Mark(c, g, White, 64, 0, 1); });
                case "valorant": return Tiled("#FF6670", "#DC2B3B", c => Mark(c, Path_(Svg.Valorant), White, 62, 0, 0.5));
            }
            return null;
        }
        // The mark of Halo itself, as in Logo: a ring from white over periwinkle to peach, with a spark at the upper right.
        static void Ring(DrawingContext c, double r, double t)
        {
            var at = new Point(50, 50); string[] k = { "FFFFFF", "A8C4FF", "FFB28C" }; double[] s = { 0, 0.45, 1 };
            Func<string, Brush> tone = a => { var g = new LinearGradientBrush { StartPoint = new Point(0.1, 0), EndPoint = new Point(0.9, 1) }; for (int i = 0; i < 3; i++) g.GradientStops.Add(new GradientStop(Hex("#" + a + k[i]), s[i])); g.Freeze(); return g; };
            var o = new RadialGradientBrush(); o.GradientStops.Add(new GradientStop(Color.FromArgb(0, 196, 206, 255), 0.42)); o.GradientStops.Add(new GradientStop(Color.FromArgb(74, 196, 206, 255), 0.72)); o.GradientStops.Add(new GradientStop(Color.FromArgb(22, 220, 190, 200), 0.85)); o.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 178, 140), 1)); o.Freeze(); c.DrawEllipse(o, null, at, r / 0.72, r / 0.72);
            c.DrawEllipse(null, Line(tone("FF"), t), at, r, r);
            double x = 50 + r * Math.Cos(-52 * Math.PI / 180), y = 50 + r * Math.Sin(-52 * Math.PI / 180); Dot(c, Solid("#50FFFFFF"), x, y, t * 1.35); Dot(c, White, x, y, t * 0.85);
        }
        static Drawing Office(string a, string b, Action<DrawingContext> letter)
        {
            return Tiled(a, b, c => { Brush f = Solid(Color.FromArgb(30, 255, 255, 255)); c.DrawGeometry(f, null, Path_("M100 0 H46 C64 14 74 30 74 52 C74 74 64 90 50 100 H100 Z")); c.DrawGeometry(f, null, Path_("M100 0 H70 C84 16 90 34 90 54 C90 74 84 88 74 100 H100 Z")); letter(c); });
        }
        static Geometry Gear()   // ten soft teeth
        {
            const int teeth = 10; var g = new StreamGeometry { FillRule = FillRule.EvenOdd };
            using (StreamGeometryContext c = g.Open())
            {
                for (int i = 0; i <= 720; i++) { double t = i * Math.PI / 360, s = Math.Cos(t * teeth) * 2.6, r = 41.5 + 6.2 * Math.Tanh(s) / Math.Tanh(2.6); var p = new Point(r * Math.Cos(t), r * Math.Sin(t)); if (i == 0) c.BeginFigure(p, true, true); else c.LineTo(p, true, true); }
                c.BeginFigure(new Point(19, 0), true, true); c.ArcTo(new Point(-19, 0), new Size(19, 19), 0, false, SweepDirection.Clockwise, true, true); c.ArcTo(new Point(19, 0), new Size(19, 19), 0, false, SweepDirection.Clockwise, true, true);
            }
            g.Freeze(); return g;
        }
        static Drawing Letter(string name)
        {
            string s = name.Trim() == "" ? "?" : name.Trim().Substring(0, 1).ToUpperInvariant(); int h = 0; foreach (char x in name) h = (h * 31 + x) & 0xFFFF; double hue = h % 360;
#pragma warning disable 618
            var t = new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI Variable Display, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 50, White);
#pragma warning restore 618
            Geometry g = t.BuildGeometry(new Point()); g.Freeze(); return Draw(c => Tile(c, Hsl(hue, 0.5, 0.58), Hsl(hue, 0.55, 0.36), x => { if (!g.Bounds.IsEmpty) Mark(x, g, White, Math.Min(38, 38 * Math.Max(g.Bounds.Width, g.Bounds.Height) / Math.Max(1, g.Bounds.Height)), 0, 0); }));
        }

        // ---- every other app: its own icon, made to match
        static double Light(double r, double g, double b) { return (0.2126 * r + 0.7152 * g + 0.0722 * b) / 255; }
        static Color Hsl(double h, double s, double l)
        {
            h = (h % 360 + 360) % 360 / 60; double c = (1 - Math.Abs(2 * l - 1)) * s, x = c * (1 - Math.Abs(h % 2 - 1)), m = l - c / 2, r = h < 1 || h >= 5 ? c : h < 2 || h >= 4 ? x : 0, g = h >= 1 && h < 3 ? c : h < 1 || h >= 3 && h < 4 ? x : 0, b = h >= 3 && h < 5 ? c : h >= 2 && h < 3 || h >= 5 ? x : 0;
            return Color.FromRgb((byte)Math.Round((r + m) * 255), (byte)Math.Round((g + m) * 255), (byte)Math.Round((b + m) * 255));
        }
        static BitmapSource Crop(byte[] p, int w, int x, int y, int cw, int ch)
        {
            var o = new byte[cw * ch * 4]; for (int r = 0; r < ch; r++) Buffer.BlockCopy(p, ((y + r) * w + x) * 4, o, r * cw * 4, cw * 4);
            var b = BitmapSource.Create(cw, ch, 96, 96, PixelFormats.Pbgra32, null, o, cw * 4); b.Freeze(); return b;
        }
        static Drawing Fit(BitmapSource src, int least)
        {
            if (src.Format != PixelFormats.Pbgra32) { src = new FormatConvertedBitmap(src, PixelFormats.Pbgra32, null, 0); }
            int w = src.PixelWidth, h = src.PixelHeight; var p = new byte[w * h * 4]; src.CopyPixels(p, w * 4, 0); if (w < least || h < least) return null;
            Func<int, int, int> al = (x, y) => p[(y * w + x) * 4 + 3];

            // Windows puts icons that only exist in a small size in the middle of a thin frame: drop the frame.
            bool frame = w >= 128; int inset = w / 20; for (int i = inset; frame && i < w - inset; i += 3) if (al(i, inset) > 0 || al(i, h - 1 - inset) > 0 || al(inset, i * h / w) > 0 || al(w - 1 - inset, i * h / w) > 0) frame = false;
            if (frame) for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (x < inset || y < inset || x >= w - inset || y >= h - inset) Array.Clear(p, (y * w + x) * 4, 4);

            int l = w, t = h, r = -1, b = -1; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (al(x, y) > 48) { if (x < l) l = x; if (x > r) r = x; if (y < t) t = y; if (y > b) b = y; }
            if (r < l || r - l < 6 || b - t < 6) return null; int bw = r - l + 1, bh = b - t + 1; bool square = Math.Abs(bw - bh) <= Math.Max(bw, bh) * 0.07, small = Math.Max(bw, bh) < 90;

            if (square)
            {
                bool tile = true; int e = Math.Max(1, bw / 40);   // straight, filled sides
                for (int side = 0; side < 4 && tile; side++) { int ok = 0, all = 0; for (int i = bw * 3 / 10; i < bw * 7 / 10; i++) { int u = Math.Min(i, bh - 1); all++; if (al(side == 0 ? l + i : side == 1 ? l + i : side == 2 ? l + e : r - e, side == 0 ? t + e : side == 1 ? b - e : t + u) > 235) ok++; } tile = ok >= all * 0.97; }
                double cx = (l + r) / 2.0, cy = (t + b) / 2.0, rad = Math.Min(bw, bh) / 2.0; bool disc = !tile;
                for (int i = 0; i < 72 && disc; i++) { double a = i * Math.PI / 36; if (al((int)Math.Round(cx + Math.Cos(a) * rad * 0.95), (int)Math.Round(cy + Math.Sin(a) * rad * 0.95)) < 200) disc = false; if (al((int)Ui.Clamp(cx + Math.Cos(a) * rad * 1.09, 0, w - 1), (int)Ui.Clamp(cy + Math.Sin(a) * rad * 1.09, 0, h - 1)) > 120 && i % 18 > 5 && i % 18 < 13) disc = false; }
                double rough = Rim_(p, w, h, l, t, bw, bh, disc);
                if (small && tile && rough < 14) { byte[] c0 = At_(p, w, l + e + 1, cy); Color q = Color.FromRgb(c0[2], c0[1], c0[0]); return Draw(c => Tile(c, Lift(q, 1.12), Lift(q, 0.9), x => x.DrawImage(Crop(p, w, l, t, bw, bh), new Rect(21, 21, 58, 58)))); }
                if (small && Math.Max(bw, bh) < 40)   // too small to fill the tile without blur: keep it sharp on a soft, dark copy of itself
                {
                    var self = Crop(p, w, l, t, bw, bh); if (!tile) Spread(p, w, h, l, t, bw, bh); var soft = Soft(p, w, l, t, bw, bh); var at = new Rect(24, 24, 52, 52); var round = new RectangleGeometry(at, 11, 11); round.Freeze();
                    return Draw(c => Tile(c, Colors.Black, Colors.Black, x => { x.DrawImage(soft, new Rect(-6, -6, 112, 112)); x.DrawRectangle(Solid(Color.FromArgb(105, 8, 10, 16)), null, new Rect(0, 0, 100, 100)); if (tile) x.PushClip(round); x.DrawImage(self, at); if (tile) { x.Pop(); x.DrawGeometry(null, Line(Solid(Color.FromArgb(50, 255, 255, 255)), 0.9), round); } }));
                }
                if (tile || disc && rough < 14)
                {
                    Spread(p, w, h, l, t, bw, bh); var full = Crop(p, w, l, t, bw, bh); double o = tile ? 0.4 : 0.8;
                    return Draw(c => Tile(c, Colors.Black, Colors.Black, x => x.DrawImage(full, new Rect(4 - o, 4 - o, 92 + 2 * o, 92 + 2 * o))));
                }
            }
            // A loose logo: pick the tile it stands out on, tinted with its own main colour.
            double sum = 0, lum = 0, dark = 0, lite = 0; var hue = new double[36]; double strong = 0;
            for (int y = t; y <= b; y += 2) for (int x = l; x <= r; x += 2)
                {
                    int i = (y * w + x) * 4; double a = p[i + 3] / 255.0; if (a < 0.3) continue; double B = p[i] / a, G = p[i + 1] / a, R = p[i + 2] / a, L = Light(R, G, B), mx = Math.Max(R, Math.Max(G, B)), mn = Math.Min(R, Math.Min(G, B)), c = (mx - mn) / 255;
                    sum += a; lum += L * a; if (L < 0.16) dark += a; if (L > 0.8) lite += a; if (c < 0.12) continue; double H = mx == R ? (G - B) / (mx - mn) : mx == G ? 2 + (B - R) / (mx - mn) : 4 + (R - G) / (mx - mn); hue[((int)Math.Round(H * 6) + 36) % 36] += c * a; strong += c * a;
                }
            int best = 0; for (int i = 1; i < 36; i++) if (hue[i] > hue[best]) best = i; lum /= sum; double tint = Math.Min(1, strong / sum * 2.2) * (best >= 4 && best <= 10 ? 0.55 : 1);   // dark yellow looks muddy
            bool pale = lum < 0.2 || dark > sum * 0.45 && lite < sum * 0.3;
            Color top = pale ? Hsl(best * 10, 0.35 * tint, 0.985) : Hsl(best * 10, 0.42 * tint, 0.27), bot = pale ? Hsl(best * 10, 0.3 * tint, 0.86) : Hsl(best * 10, 0.5 * tint, 0.11);
            var logo = Crop(p, w, l, t, bw, bh); double m = Math.Max(bw, bh), fill = small ? Math.Min(60, Math.Max(46, m * 1.0)) : square ? 62 : 66, k = fill / m;
            return Draw(c => Tile(c, top, bot, x => x.DrawImage(logo, new Rect(50 - bw * k / 2, 50 - bh * k / 2, bw * k, bh * k))));
        }
        static BitmapSource Soft(byte[] p, int w, int l, int t, int bw, int bh)   // average colours in 5 x 5 cells; the stretch does the rest
        {
            const int n = 5; var o = new byte[n * n * 4];
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
                { int x0 = l + bw * i / n, x1 = l + bw * (i + 1) / n, y0 = t + bh * j / n, y1 = t + bh * (j + 1) / n, c = Math.Max(1, (x1 - x0) * (y1 - y0)); for (int q = 0; q < 3; q++) { int s = 0; for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) s += p[(y * w + x) * 4 + q]; o[(j * n + i) * 4 + q] = (byte)(s / c); } o[(j * n + i) * 4 + 3] = 255; }
            var b = BitmapSource.Create(n, n, 96, 96, PixelFormats.Pbgra32, null, o, n * 4); b.Freeze(); return b;
        }
        static Color Lift(Color c, double f) { return Color.FromRgb((byte)Math.Min(255, c.R * f + (f > 1 ? 10 : 0)), (byte)Math.Min(255, c.G * f + (f > 1 ? 10 : 0)), (byte)Math.Min(255, c.B * f + (f > 1 ? 10 : 0))); }
        static byte[] At_(byte[] p, int w, double x, double y) { int i = ((int)Math.Round(y) * w + (int)Math.Round(x)) * 4; return new[] { p[i], p[i + 1], p[i + 2], p[i + 3] }; }
        // How much the colour jumps along the outer edge (0 = one even colour): an even edge can be grown outwards without a seam.
        static double Rim_(byte[] p, int w, int h, int l, int t, int bw, int bh, bool disc)
        {
            double cx = l + bw / 2.0 - 0.5, cy = t + bh / 2.0 - 0.5, worst = 0; byte[] last = null; const int n = 90; var jumps = new List<double>();
            for (int i = 0; i <= n; i++)
            {
                double a = i * 2 * Math.PI / n, c = Math.Cos(a), s = Math.Sin(a), q = disc ? 1 : 1 / Math.Max(Math.Abs(c), Math.Abs(s)); if (!disc && Math.Abs(Math.Abs(c) - Math.Abs(s)) < 0.35) continue;   // skip corners
                byte[] u = At_(p, w, cx + c * bw / 2 * q * 0.955, cy + s * bh / 2 * q * 0.955), v = At_(p, w, cx + c * bw / 2 * q * 0.9, cy + s * bh / 2 * q * 0.9);
                double d = Math.Max(Math.Abs(u[0] - v[0]), Math.Max(Math.Abs(u[1] - v[1]), Math.Abs(u[2] - v[2]))); if (last != null) d = Math.Max(d, Math.Max(Math.Abs(u[0] - last[0]), Math.Max(Math.Abs(u[1] - last[1]), Math.Abs(u[2] - last[2])))); jumps.Add(d); last = u;
            }
            jumps.Sort(); if (jumps.Count > 0) worst = jumps[(int)(jumps.Count * 0.94)]; return worst;
        }
        // Fills the see-through corners with the nearest colour on the way to the middle.
        static void Spread(byte[] p, int w, int h, int l, int t, int bw, int bh)
        {
            double cx = l + bw / 2.0, cy = t + bh / 2.0; var o = (byte[])p.Clone();
            for (int y = t; y < t + bh; y++) for (int x = l; x < l + bw; x++)
                {
                    int i = (y * w + x) * 4; int a = o[i + 3]; if (a > 250) continue; double dx = cx - x, dy = cy - y, d = Math.Sqrt(dx * dx + dy * dy); if (d < 1) continue; dx /= d; dy /= d;
                    for (double s = 1; s < d; s++) { int j = ((int)(y + dy * s) * w + (int)(x + dx * s)) * 4; if (o[j + 3] <= 250) continue; double z = Math.Min(d - 1, s + bw * 0.022); int m = ((int)(y + dy * z) * w + (int)(x + dx * z)) * 4; if (o[m + 3] <= 250) m = j; for (int c = 0; c < 3; c++) p[i + c] = (byte)Math.Min(255, o[i + c] + o[m + c] * (255 - a) / 255); p[i + 3] = 255; break; }
                }
        }

        static class Svg
        {
            public const string Cloud = "M31 68 A13.5 13.5 0 0 1 29.5 41.2 A19 19 0 0 1 65.5 36.5 A15.9 15.9 0 1 1 69 68 Z";
            public const string Nvidia = "M8.948 8.798v-1.43a6.7 6.7 0 0 1 .424-.018c3.922-.124 6.493 3.374 6.493 3.374s-2.774 3.851-5.75 3.851c-.398 0-.787-.062-1.158-.185v-4.346c1.528.185 1.837.857 2.747 2.385l2.04-1.714s-1.492-1.952-4-1.952a6.016 6.016 0 0 0-.796.035m0-4.735v2.138l.424-.027c5.45-.185 9.01 4.47 9.01 4.47s-4.08 4.964-8.33 4.964c-.37 0-.733-.035-1.095-.097v1.325c.3.035.61.062.91.062 3.957 0 6.82-2.023 9.593-4.408.459.371 2.34 1.263 2.73 1.652-2.633 2.208-8.772 3.984-12.253 3.984-.335 0-.653-.018-.971-.053v1.864H24V4.063zm0 10.326v1.131c-3.657-.654-4.673-4.46-4.673-4.46s1.758-1.944 4.673-2.262v1.237H8.94c-1.528-.186-2.73 1.245-2.73 1.245s.68 2.412 2.739 3.11M2.456 10.9s2.164-3.197 6.5-3.533V6.201C4.153 6.59 0 10.653 0 10.653s2.35 6.802 8.948 7.42v-1.237c-4.84-.6-6.492-5.936-6.492-5.936z";
            public const string SpotifyWaves = "M17.521 17.34c-.24.359-.66.48-1.021.24-2.82-1.74-6.36-2.101-10.561-1.141-.418.122-.779-.179-.899-.539-.12-.421.18-.78.54-.9 4.56-1.021 8.52-.6 11.64 1.32.42.18.479.659.301 1.02zm1.44-3.3c-.301.42-.841.6-1.262.3-3.239-1.98-8.159-2.58-11.939-1.38-.479.12-1.02-.12-1.14-.6-.12-.48.12-1.021.6-1.141C9.6 9.9 15 10.561 18.72 12.84c.361.181.54.78.241 1.2zm.12-3.36C15.24 8.4 8.82 8.16 5.16 9.301c-.6.179-1.2-.181-1.38-.721-.18-.601.18-1.2.72-1.381 4.26-1.26 11.28-1.02 15.721 1.621.539.3.719 1.02.419 1.56-.299.421-1.02.599-1.559.3z";
            public const string Discord = "M20.317 4.3698a19.7913 19.7913 0 00-4.8851-1.5152.0741.0741 0 00-.0785.0371c-.211.3753-.4447.8648-.6083 1.2495-1.8447-.2762-3.68-.2762-5.4868 0-.1636-.3933-.4058-.8742-.6177-1.2495a.077.077 0 00-.0785-.037 19.7363 19.7363 0 00-4.8852 1.515.0699.0699 0 00-.0321.0277C.5334 9.0458-.319 13.5799.0992 18.0578a.0824.0824 0 00.0312.0561c2.0528 1.5076 4.0413 2.4228 5.9929 3.0294a.0777.0777 0 00.0842-.0276c.4616-.6304.8731-1.2952 1.226-1.9942a.076.076 0 00-.0416-.1057c-.6528-.2476-1.2743-.5495-1.8722-.8923a.077.077 0 01-.0076-.1277c.1258-.0943.2517-.1923.3718-.2914a.0743.0743 0 01.0776-.0105c3.9278 1.7933 8.18 1.7933 12.0614 0a.0739.0739 0 01.0785.0095c.1202.099.246.1981.3728.2924a.077.077 0 01-.0066.1276 12.2986 12.2986 0 01-1.873.8914.0766.0766 0 00-.0407.1067c.3604.698.7719 1.3628 1.225 1.9932a.076.076 0 00.0842.0286c1.961-.6067 3.9495-1.5219 6.0023-3.0294a.077.077 0 00.0313-.0552c.5004-5.177-.8382-9.6739-3.5485-13.6604a.061.061 0 00-.0312-.0286zM8.02 15.3312c-1.1825 0-2.1569-1.0857-2.1569-2.419 0-1.3332.9555-2.4189 2.157-2.4189 1.2108 0 2.1757 1.0952 2.1568 2.419 0 1.3332-.9555 2.4189-2.1569 2.4189zm7.9748 0c-1.1825 0-2.1569-1.0857-2.1569-2.419 0-1.3332.9554-2.4189 2.1569-2.4189 1.2108 0 2.1757 1.0952 2.1568 2.419 0 1.3332-.946 2.4189-2.1568 2.4189Z";
            public const string Steam = "M11.979 0C5.678 0 .511 4.86.022 11.037l6.432 2.658c.545-.371 1.203-.59 1.912-.59.063 0 .125.004.188.006l2.861-4.142V8.91c0-2.495 2.028-4.524 4.524-4.524 2.494 0 4.524 2.031 4.524 4.527s-2.03 4.525-4.524 4.525h-.105l-4.076 2.911c0 .052.004.105.004.159 0 1.875-1.515 3.396-3.39 3.396-1.635 0-3.016-1.173-3.331-2.727L.436 15.27C1.862 20.307 6.486 24 11.979 24c6.627 0 11.999-5.373 11.999-12S18.605 0 11.979 0zM7.54 18.21l-1.473-.61c.262.543.714.999 1.314 1.25 1.297.539 2.793-.076 3.332-1.375.263-.63.264-1.319.005-1.949s-.75-1.121-1.377-1.383c-.624-.26-1.29-.249-1.878-.03l1.523.63c.956.4 1.409 1.5 1.009 2.455-.397.957-1.497 1.41-2.454 1.012H7.54zm11.415-9.303c0-1.662-1.353-3.015-3.015-3.015-1.665 0-3.015 1.353-3.015 3.015 0 1.665 1.35 3.015 3.015 3.015 1.663 0 3.015-1.35 3.015-3.015zm-5.273-.005c0-1.252 1.013-2.266 2.265-2.266 1.249 0 2.266 1.014 2.266 2.266 0 1.251-1.017 2.265-2.266 2.265-1.253 0-2.265-1.014-2.265-2.265z";
            public const string Claude = "M4.7144 15.9555l4.7174-2.6471.079-.2307-.079-.1275h-.2307l-.7893-.0486-2.6956-.0729-2.3375-.0971-2.2646-.1214-.5707-.1215-.5343-.7042.0546-.3522.4797-.3218.686.0608 1.5179.1032 2.2767.1578 1.6514.0972 2.4468.255h.3886l.0546-.1579-.1336-.0971-.1032-.0972L6.973 9.8356l-2.55-1.6879-1.3356-.9714-.7225-.4918-.3643-.4614-.1578-1.0078.6557-.7225.8803.0607.2246.0607.8925.686 1.9064 1.4754 2.4893 1.8336.3643.3035.1457-.1032.0182-.0728-.164-.2733-1.3539-2.4467-1.445-2.4893-.6435-1.032-.17-.6194c-.0607-.255-.1032-.4674-.1032-.7285L6.287.1335 6.6997 0l.9957.1336.419.3642.6192 1.4147 1.0018 2.2282 1.5543 3.0296.4553.8985.2429.8318.091.255h.1579v-.1457l.1275-1.706.2368-2.0947.2307-2.6957.0789-.7589.3764-.9107.7468-.4918.5828.2793.4797.686-.0668.4433-.2853 1.8517-.5586 2.9021-.3643 1.9429h.2125l.2429-.2429.9835-1.3053 1.6514-2.0643.7286-.8196.85-.9046.5464-.4311h1.0321l.759 1.1293-.34 1.1657-1.0625 1.3478-.8804 1.1414-1.2628 1.7-.7893 1.36.0729.1093.1882-.0183 2.8535-.607 1.5421-.2794 1.8396-.3157.8318.3886.091.3946-.3278.8075-1.967.4857-2.3072.4614-3.4364.8136-.0425.0304.0486.0607 1.5482.1457.6618.0364h1.621l3.0175.2247.7892.522.4736.6376-.079.4857-1.2142.6193-1.6393-.3886-3.825-.9107-1.3113-.3279h-.1822v.1093l1.0929 1.0686 2.0035 1.8092 2.5075 2.3314.1275.5768-.3218.4554-.34-.0486-2.2039-1.6575-.85-.7468-1.9246-1.621h-.1275v.17l.4432.6496 2.3436 3.5214.1214 1.0807-.17.3521-.6071.2125-.6679-.1214-1.3721-1.9246L14.38 17.959l-1.1414-1.9428-.1397.079-.674 7.2552-.3156.3703-.7286.2793-.6071-.4614-.3218-.7468.3218-1.4753.3886-1.9246.3157-1.53.2853-1.9004.17-.6314-.0121-.0425-.1397.0182-1.4328 1.9672-2.1796 2.9446-1.7243 1.8456-.4128.164-.7164-.3704.0667-.6618.4008-.5889 2.386-3.0357 1.4389-1.882.929-1.0868-.0062-.1579h-.0546l-6.3385 4.1164-1.1293.1457-.4857-.4554.0608-.7467.2307-.2429 1.9064-1.3114Z";
            public const string Brave = "M15.68 0l2.096 2.38s1.84-.512 2.709.358c.868.87 1.584 1.638 1.584 1.638l-.562 1.381.715 2.047s-2.104 7.98-2.35 8.955c-.486 1.919-.818 2.66-2.198 3.633-1.38.972-3.884 2.66-4.293 2.916-.409.256-.92.692-1.38.692-.46 0-.97-.436-1.38-.692a185.796 185.796 0 01-4.293-2.916c-1.38-.973-1.712-1.714-2.197-3.633-.247-.975-2.351-8.955-2.351-8.955l.715-2.047-.562-1.381s.716-.768 1.585-1.638c.868-.87 2.708-.358 2.708-.358L8.321 0h7.36zm-3.679 14.936c-.14 0-1.038.317-1.758.69-.72.373-1.242.637-1.409.742-.167.104-.065.301.087.409.152.107 2.194 1.69 2.393 1.866.198.175.489.464.687.464.198 0 .49-.29.688-.464.198-.175 2.24-1.759 2.392-1.866.152-.108.254-.305.087-.41-.167-.104-.689-.368-1.41-.741-.72-.373-1.617-.69-1.757-.69zm0-11.278s-.409.001-1.022.206-1.278.46-1.584.46c-.307 0-2.581-.434-2.581-.434S4.119 7.152 4.119 7.849c0 .697.339.881.68 1.243l2.02 2.149c.192.203.59.511.356 1.066-.235.555-.58 1.26-.196 1.977.384.716 1.042 1.194 1.464 1.115.421-.08 1.412-.598 1.776-.834.364-.237 1.518-1.19 1.518-1.554 0-.365-1.193-1.02-1.413-1.168-.22-.15-1.226-.725-1.247-.95-.02-.227-.012-.293.284-.851.297-.559.831-1.304.742-1.8-.089-.495-.95-.753-1.565-.986-.615-.232-1.799-.671-1.947-.74-.148-.068-.11-.133.339-.175.448-.043 1.719-.212 2.292-.052.573.16 1.552.403 1.632.532.079.13.149.134.067.579-.081.445-.5 2.581-.541 2.96-.04.38-.12.63.288.724.409.094 1.097.256 1.333.256s.924-.162 1.333-.256c.408-.093.329-.344.288-.723-.04-.38-.46-2.516-.541-2.961-.082-.445-.012-.45.067-.579.08-.129 1.059-.372 1.632-.532.573-.16 1.845.009 2.292.052.449.042.487.107.339.175-.148.069-1.332.508-1.947.74-.615.233-1.476.49-1.565.986-.09.496.445 1.241.742 1.8.297.558.304.624.284.85-.02.226-1.026.802-1.247.95-.22.15-1.413.804-1.413 1.169 0 .364 1.154 1.317 1.518 1.554.364.236 1.355.755 1.776.834.422.079 1.08-.4 1.464-1.115.384-.716.039-1.422-.195-1.977-.235-.555.163-.863.355-1.066l2.02-2.149c.341-.362.68-.546.68-1.243 0-.697-2.695-3.96-2.695-3.96s-2.274.436-2.58.436c-.307 0-.972-.256-1.585-.461-.613-.205-1.022-.206-1.022-.206z";
            public const string Epic = "M3.537 0C2.165 0 1.66.506 1.66 1.879V18.44a4.262 4.262 0 00.02.433c.031.3.037.59.316.92.027.033.311.245.311.245.153.075.258.13.43.2l8.335 3.491c.433.199.614.276.928.27h.002c.314.006.495-.071.928-.27l8.335-3.492c.172-.07.277-.124.43-.2 0 0 .284-.211.311-.243.28-.33.285-.621.316-.92a4.261 4.261 0 00.02-.434V1.879c0-1.373-.506-1.88-1.878-1.88zm13.366 3.11h.68c1.138 0 1.688.553 1.688 1.696v1.88h-1.374v-1.8c0-.369-.17-.54-.523-.54h-.235c-.367 0-.537.17-.537.539v5.81c0 .369.17.54.537.54h.262c.353 0 .523-.171.523-.54V8.619h1.373v2.143c0 1.144-.562 1.71-1.7 1.71h-.694c-1.138 0-1.7-.566-1.7-1.71V4.82c0-1.144.562-1.709 1.7-1.709zm-12.186.08h3.114v1.274H6.117v2.603h1.648v1.275H6.117v2.774h1.74v1.275h-3.14zm3.816 0h2.198c1.138 0 1.7.564 1.7 1.708v2.445c0 1.144-.562 1.71-1.7 1.71h-.799v3.338h-1.4zm4.53 0h1.4v9.201h-1.4zm-3.13 1.235v3.392h.575c.354 0 .523-.171.523-.54V4.965c0-.368-.17-.54-.523-.54z";
            public const string VsCode = "M23.15 2.587L18.21.21a1.494 1.494 0 0 0-1.705.29l-9.46 8.63-4.12-3.128a.999.999 0 0 0-1.276.057L.327 7.261A1 1 0 0 0 .326 8.74L3.899 12 .326 15.26a1 1 0 0 0 .001 1.479L1.65 17.94a.999.999 0 0 0 1.276.057l4.12-3.128 9.46 8.63a1.492 1.492 0 0 0 1.704.29l4.942-2.377A1.5 1.5 0 0 0 24 20.06V3.939a1.5 1.5 0 0 0-.85-1.352zm-5.146 14.861L10.826 12l7.178-5.448v10.896z";
            public const string Valorant = "M23.792 2.152a.252.252 0 0 0-.098.083c-3.384 4.23-6.769 8.46-10.15 12.69-.107.093-.025.288.119.265 2.439.003 4.877 0 7.316.001a.66.66 0 0 0 .552-.25l2.324-2.903a.72.72 0 0 0 .144-.49c-.002-3.077 0-6.153-.003-9.23.016-.11-.1-.206-.204-.167zM.077 2.166c-.077.038-.074.132-.076.205.002 3.074.001 6.15.001 9.225a.679.679 0 0 0 .158.463l7.64 9.55c.12.152.308.25.505.247 2.455 0 4.91.003 7.365 0 .142.02.222-.174.116-.265C10.661 15.176 5.526 8.766.4 2.35c-.08-.094-.174-.272-.322-.184z";
        }
    }
}

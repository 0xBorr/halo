using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Linq; using System.Text; using System.Windows; using System.Windows.Controls; using System.Windows.Threading;
namespace Halo
{
    // Tests with real windows, below the edge of every screen and without taking the keyboard. Only when asked for by name.
    static class LiveTest
    {
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern IntPtr FindWindow(string c, string t);
        static void Pump(int ms) { var f = new DispatcherFrame(); var t = new DispatcherTimer(DispatcherPriority.Send) { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += delegate { t.Stop(); f.Continue = false; }; t.Start(); Dispatcher.PushFrame(f); }
        static int Count(string exe) { return Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)).Length; }
        // The windows of one test program, seen or not.
        static Win Look(string exe, string title) { foreach (Process p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe))) { IntPtr h = FindWindow(null, title); if (h != IntPtr.Zero) return new Win { H = h, Path = exe, Exe = Path.GetFileNameWithoutExtension(exe), Pid = N.Pid(h) }; } return null; }
        static Win Begin(string exe, string mode) { Process.Start(exe, mode); for (int i = 0; i < 60; i++) { Pump(50); Win w = Look(exe, "Halo close test " + mode); if (w != null && N.IsWindowVisible(w.H)) return w; } return null; }
        static void Close()
        {
            string exe = Environment.GetEnvironmentVariable("HALO_TEST_APP"); var o = new StringBuilder(); int bad = 0; Action<string, bool> ok = (n, r) => { if (!r) bad++; o.AppendLine((r ? "ok    " : "FAIL  ") + n); };
            try
            {
                if (string.IsNullOrEmpty(exe) || !File.Exists(exe)) { o.AppendLine("no test program"); return; } Win w = Begin(exe, "hide"); ok("the test program is there", w != null); if (w == null) return;
                foreach (int wait in new[] { 300, 1000, 2000 }) { Closer.Close(w); Pump(wait); ok("closed after " + wait + " ms", !N.IsWindowVisible(w.H)); ok("a click would start it again", !Closer.Here(w)); Process.Start(exe, "hide"); Pump(700); bool up = N.IsWindowVisible(w.H); Pump(3200); ok("opened again, and it stays", up && N.IsWindowVisible(w.H)); }
                Closer.Quit(new List<Win> { w }); Pump(1200); ok("quit: gone", Count(exe) == 0); w = Begin(exe, "parent"); Pump(400); ok("two of them run", Count(exe) == 2); Closer.Quit(new List<Win> { w }); Pump(1200); ok("quit: both gone", Count(exe) == 0); w = Begin(exe, "refuse"); N.PostMessage(w.H, 0x10, IntPtr.Zero, IntPtr.Zero); Pump(400); ok("it refuses to close", N.IsWindowVisible(w.H)); var s = Stopwatch.StartNew(); Closer.Quit(new List<Win> { w }); while (Count(exe) > 0 && s.ElapsedMilliseconds < 5000) Pump(20); ok("quit: gone in " + s.ElapsedMilliseconds + " ms", Count(exe) == 0);
            }
            finally { o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); File.WriteAllText(Path.Combine(App.outDir, "closer-live.txt"), o.ToString()); }
        }
        class Plate : GlassWindow { public Plate(Mon m) : base(m) { ClickThrough = true; } }
        static GlassWindow Put(GlassWindow g, Mon m, int x, int y, int w, int h) { g.Content = new TextBlock { Text = "Halo", Margin = new Thickness(16) }; g.Alpha = 0; var r = new RECT(m.Full.L + x, m.Full.T + 20000 + y, m.Full.L + x + w, m.Full.T + 20000 + y + h); g.Place(r); g.Show(); g.Place(r); g.Alpha = 255; return g; }
        static double Busy(int ms) { Process p = Process.GetCurrentProcess(); double a = p.TotalProcessorTime.TotalMilliseconds; var s = Stopwatch.StartNew(); Pump(ms); p.Refresh(); return (p.TotalProcessorTime.TotalMilliseconds - a) / s.Elapsed.TotalMilliseconds * 100 / Environment.ProcessorCount; }
        // What a look costs this program: the bar and the dock at rest, then with a panel and a window as large as Settings open.
        static void Cost()
        {
            var o = new StringBuilder(); App.Preview = false; Mon m = N.Monitors()[0];
            try
            {
                foreach (string way in new[] { "", "halo", "stars", "dragon", "stars, no fade", "dragon, no fade" })
                {
                    string id = way.Split(',')[0]; GlassWindow.Hold = !way.Contains("no fade"); Skin s = SkinArt.Find(id); if (s != null) Skins.Set(Config.Now, s); else Config.Now.Theme.Skin = ""; var l = new List<GlassWindow> { Put(new Plate(m) { Radius = 0 }, m, 0, 0, 1920, 28), Put(new Plate(m), m, 700, 1000, 520, 64) }; Pump(900); DateTime a = DateTime.Now; double rest = Busy(2200); DateTime b = DateTime.Now; l.Add(Put(new GlassWindow(m), m, 40, 60, 320, 520)); l.Add(Put(new GlassWindow(m), m, 400, 60, 1100, 760)); Pump(400); int drawn = 0; Action<SkinPen> real = s == null ? null : s.Draw; if (s != null) s.Draw = p => { drawn++; real(p); }; DateTime c = DateTime.Now; double open = Busy(2600); if (s != null) s.Draw = real; DateTime d = DateTime.Now;
                    o.AppendLine((way == "" ? "none" : way).PadRight(16) + " rest " + rest.ToString("0.00") + "%, open " + open.ToString("0.00") + "% of the processor, " + Process.GetCurrentProcess().PrivateMemorySize64 / 1048576 + " MB, " + (drawn / 2.6).ToString("0") + " pictures a second | " + a.ToString("HH:mm:ss") + "-" + b.ToString("HH:mm:ss") + " " + c.ToString("HH:mm:ss") + "-" + d.ToString("HH:mm:ss")); foreach (GlassWindow g in l) g.Close(); Pump(150);
                }
            }
            finally { GlassWindow.Hold = true; App.Preview = true; File.WriteAllText(Path.Combine(App.outDir, "skin-live.txt"), o.ToString()); }
        }
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] struct MBI { public IntPtr Base, All; public uint P0, P1; public IntPtr Size; public uint State, Prot, Type, P2; } [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern IntPtr VirtualQuery(IntPtr a, out MBI i, IntPtr n);
        static string Kinds() { long all = 0, art = 0, at = 0; MBI i; while (VirtualQuery(new IntPtr(at), out i, new IntPtr(System.Runtime.InteropServices.Marshal.SizeOf(typeof(MBI)))) != IntPtr.Zero) { long s = i.Size.ToInt64(), n = i.Base.ToInt64() + s; if (i.State == 0x1000 && i.Type == 0x20000) { all += s; if ((i.Prot & 0x400) != 0) art += s; } if (n <= at) break; at = n; } return (all >> 20) + " MB, of which pictures " + (art >> 20) + ", own code " + (GC.GetTotalMemory(false) >> 20); }
        // Memory while a window as large as Settings goes from look to look.
        static void Memory()
        {
            var o = new StringBuilder(); App.Preview = false; Mon m = N.Monitors()[0]; try
            {
                Config.Now.Theme.Skin = ""; o.AppendLine("before: " + Kinds()); var l = new List<GlassWindow> { Put(new Plate(m) { Radius = 0 }, m, 0, 0, 1920, 28), Put(new Plate(m), m, 700, 1000, 520, 64), Put(new GlassWindow(m), m, 400, 0, 960, 1048) }; Pump(1500); o.AppendLine("none: " + Kinds());
                foreach (string id in new[] { "halo", "silk", "orbit", "peaks", "bubble", "liquid", "sakura", "code", "aurora", "hive" }) { Skins.Set(Config.Now, SkinArt.Find(id)); foreach (GlassWindow g in l) { Skins.Dress(g.H); } Pump(900); string a = Kinds(); Pump(900); o.AppendLine(id + ": " + a + " | " + Kinds()); }
                Config.Now.Theme.Skin = ""; Skins.Refresh(); Pump(2500); o.AppendLine("none again: " + Kinds());
                for (int i = 0; i < 3; i++) { var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3 }; g.Children.Add(new LookPicture(Styles.Now(), 860, true)); foreach (Skin s in SkinArt.All) g.Children.Add(new LookPicture(LookTabs.With(s), 470, false) { Height = 146 }); l[2].Content = g; Pump(3000); o.AppendLine("examples open: " + Kinds()); l[2].Content = null; Pump(2500); o.AppendLine("examples closed: " + Kinds()); } foreach (GlassWindow g in l) g.Close(); Pump(1500); GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); Pump(800); o.AppendLine("closed: " + Kinds());
            }
            finally { App.Preview = true; File.WriteAllText(Path.Combine(App.outDir, "skin-mem.txt"), o.ToString()); }
        }
        // The volume bar in every living look, as a picture.
        static void Looks()
        {
            Config was = Config.Now; try { var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Width = 1020, Height = 5 * 104, Background = new System.Windows.Media.LinearGradientBrush(System.Windows.Media.Color.FromRgb(70, 92, 160), System.Windows.Media.Color.FromRgb(226, 158, 132), 30) }; var ids = new List<string> { "" }; ids.AddRange(SkinArt.All.Select(s => s.Id)); foreach (string id in ids) { Config.Now = new Config(); if (id != "") Skins.Set(Config.Now, SkinArt.Find(id)); var f = new VolumeView.Face(); f.Show(64, false, true); f.Measure(new Size(VolumeView.W, VolumeView.H)); f.Arrange(new Rect(0, 0, VolumeView.W, VolumeView.H)); f.UpdateLayout(); var t = new System.Windows.Media.Imaging.RenderTargetBitmap((int)VolumeView.W, (int)VolumeView.H, 96, 96, System.Windows.Media.PixelFormats.Pbgra32); t.Render(f); g.Children.Add(new Image { Source = t, Width = VolumeView.W, Height = VolumeView.H }); } App.Shoot(g, 1020, 5 * 104, "volume-looks"); } finally { Config.Now = was; }
        }
        public static void Checks(Dictionary<string, Action> all) { all["closer-live"] = () => { if (App.Asked("closer-live")) Close(); }; all["skin-mem"] = () => { if (App.Asked("skin-mem")) Memory(); }; all["volume-looks"] = Looks; all["set-skins"] = () => { SettingsTest.Shoot(1060, 1260, "set-skins", v => v.Go("look", "Themes"), "#8AB4FF"); SettingsTest.Shoot(560, 1260, "set-skins-narrow", v => v.Go("look", "Themes"), "#8AB4FF"); }; all["skin-live"] = () => { if (App.Asked("skin-live")) Cost(); }; }
    }
}

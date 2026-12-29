using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Text; using System.Windows; using System.Windows.Controls; using System.Windows.Media; using System.Windows.Threading;
namespace Halo
{
    // How smoothly the moving themes really run, below the edge of the screen: the time between two pictures, what one costs, and what the whole program uses. Works on every version, because it only listens in on Draw.
    static class FlowTest
    {
        class Pane : GlassWindow { public Pane(Mon m) : base(m) { ClickThrough = true; } }
        static void Pump(int ms) { var f = new DispatcherFrame(); var t = new DispatcherTimer(DispatcherPriority.Send) { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += delegate { t.Stop(); f.Continue = false; }; t.Start(); Dispatcher.PushFrame(f); }
        static double Ms(long a) { return a * 1000.0 / Stopwatch.Frequency; }
        static double Q(List<double> l, double q) { return l.Count == 0 ? 0 : l[(int)Math.Min(l.Count - 1, l.Count * q)]; }
        static void Run()
        {
            var o = new StringBuilder("theme    window   pictures/s  between: middle  99%  longest | one picture ms: middle  99% | beat of WPF 99%  longest | processor %\r\n"); App.Preview = false; Mon m = N.Monitors()[0]; string only = Environment.GetEnvironmentVariable("HALO_FLOW");
            try
            {
                foreach (string id in (string.IsNullOrEmpty(only) ? "sakura,code,hive,aurora,silk,bubble" : only).Split(','))
                {
                    Skin s = SkinArt.Find(id); if (s == null) { o.AppendLine(id.PadRight(9) + "not in this version"); continue; } Action<SkinPen> real = s.Draw; var at = new List<long>(); var cost = new List<double>(); s.Draw = p => { long a = Stopwatch.GetTimestamp(); real(p); at.Add(a); cost.Add(Ms(Stopwatch.GetTimestamp() - a)); }; Skins.Set(Config.Now, s);
                    try
                    {
                        foreach (var z in new[] { new { N = "bar", W = 1920, H = 32 }, new { N = "dock", W = 520, H = 64 }, new { N = "Settings", W = 960, H = 1040 } })
                        {
                            var g = new Pane(m); g.Content = new TextBlock { Text = "Halo", Margin = new Thickness(16) }; var r = new RECT(m.Full.L, m.Full.T + 20000, m.Full.L + z.W, m.Full.T + 20000 + z.H); g.Alpha = 0; g.Place(r); g.Show(); g.Place(r); g.Alpha = 255; Pump(700); at.Clear(); cost.Clear(); var beat = new List<double>(); long last = 0; TimeSpan seen = TimeSpan.Zero;
                            EventHandler h = (x, e) => { TimeSpan t = ((RenderingEventArgs)e).RenderingTime; if (t == seen) return; seen = t; long n = Stopwatch.GetTimestamp(); if (last != 0) beat.Add(Ms(n - last)); last = n; }; CompositionTarget.Rendering += h; Process me = Process.GetCurrentProcess(); double c0 = me.TotalProcessorTime.TotalMilliseconds; var w = Stopwatch.StartNew(); Pump(1500); double sec = w.Elapsed.TotalSeconds; me.Refresh(); double cpu = (me.TotalProcessorTime.TotalMilliseconds - c0) / sec / 10 / Environment.ProcessorCount; CompositionTarget.Rendering -= h;
                            var gap = new List<double>(); for (int i = 1; i < at.Count; i++) gap.Add(Ms(at[i] - at[i - 1])); int count = at.Count; gap.Sort(); var cs = new List<double>(cost); cs.Sort(); beat.Sort(); o.AppendLine(id.PadRight(9) + z.N.PadRight(9) + (count / sec).ToString("0").PadLeft(8) + Q(gap, 0.5).ToString("0.0").PadLeft(16) + Q(gap, 0.99).ToString("0.0").PadLeft(8) + Q(gap, 1).ToString("0.0").PadLeft(8) + "  |" + Q(cs, 0.5).ToString("0.00").PadLeft(8) + Q(cs, 0.99).ToString("0.00").PadLeft(8) + "  |" + Q(beat, 0.99).ToString("0.0").PadLeft(8) + Q(beat, 1).ToString("0.0").PadLeft(8) + "  |" + cpu.ToString("0.00").PadLeft(7)); g.Close(); Pump(120);
                        }
                    }
                    finally { s.Draw = real; }
                }
            }
            finally { App.Preview = true; File.WriteAllText(Path.Combine(App.outDir, "skin-flow.txt"), o.ToString()); }
        }
        // The page with all themes, open and in use, as in the real Settings: this is what costs most.
        static void Page()
        {
            var o = new StringBuilder(); App.Preview = false; LookPicture.Awake = true; Mon m = N.Monitors()[0]; try
            {
                foreach (string id in new[] { "halo", "stars", "sakura" }) SettingsTest.With(v =>
                {
                    Skin s = SkinArt.Find(id); Config.Now.AnimationMs = 220; Skins.Set(Config.Now, s); var g = new Pane(m); var root = (FrameworkElement)v.Parent; root.Width = root.Height = double.NaN; g.Content = root; var r = new RECT(m.Full.L, m.Full.T + 20000, m.Full.L + 960, m.Full.T + 21040); g.Place(r); g.Show(); g.Place(r); v.Go("look", LookTabs.Pages[1]); Pump(2500);
                    var gap = new List<double>(); long last = 0; TimeSpan seen = TimeSpan.Zero; EventHandler h = (x, e) => { TimeSpan t = ((RenderingEventArgs)e).RenderingTime; if (t == seen) return; seen = t; long n = Stopwatch.GetTimestamp(); if (last != 0) gap.Add(Ms(n - last)); last = n; }; CompositionTarget.Rendering += h; Process me = Process.GetCurrentProcess(); double c0 = me.TotalProcessorTime.TotalMilliseconds; var w = Stopwatch.StartNew(); Pump(4000); me.Refresh(); double cpu = (me.TotalProcessorTime.TotalMilliseconds - c0) / w.ElapsedMilliseconds * 100; CompositionTarget.Rendering -= h; gap.Sort();
                    o.AppendLine(id.PadRight(8) + "Themes page in use: " + cpu.ToString("0") + "% of one core, " + (cpu / Environment.ProcessorCount).ToString("0.0") + "% of the processor; WPF every " + Q(gap, 0.5).ToString("0.0") + " ms, 99% " + Q(gap, 0.99).ToString("0.0") + ", longest " + Q(gap, 1).ToString("0.0") + "; " + me.PrivateMemorySize64 / 1048576 + " MB"); g.Content = null; g.Close(); Pump(200);
                });
            }
            finally { LookPicture.Awake = false; App.Preview = true; File.WriteAllText(Path.Combine(App.outDir, "page-flow.txt"), o.ToString()); }
        }
        public static void Checks(Dictionary<string, Action> all) { all["page-flow"] = () => { if (App.Asked("page-flow")) Page(); }; all["skin-flow"] = () => { if (App.Asked("skin-flow")) Run(); }; }
    }
}

using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Linq; using System.Runtime.InteropServices; using System.Text; using System.Windows; using System.Windows.Interop; using System.Windows.Media; using System.Windows.Threading;
namespace Halo
{
    // How quick and smooth the volume bar really is, and whether it stays on top of a window that keeps putting itself in front, like a game. Never touches the real volume.
    static class VolumeTest
    {
        [DllImport("user32.dll")] static extern IntPtr GetTopWindow(IntPtr h); [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint c);
        static double Ms(long a, long b) { return (b - a) * 1000.0 / Stopwatch.Frequency; }
        static void Pump(int ms) { var f = new DispatcherFrame(); var t = new DispatcherTimer(DispatcherPriority.Send) { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += delegate { t.Stop(); f.Continue = false; }; t.Start(); Dispatcher.PushFrame(f); }
        static AudioLevel L(double p) { return new AudioLevel { Has = true, Percent = p }; }
        // The one that comes first from the top lies over the other.
        static bool Over(IntPtr a, IntPtr b) { IntPtr h = GetTopWindow(IntPtr.Zero); for (int i = 0; h != IntPtr.Zero && i < 5000; i++) { if (h == a) return true; if (h == b) return false; h = GetWindow(h, 2); } return false; }
        static double First(double p) { long seen = 0; VolumeView.Face.Seen = delegate { if (seen == 0) seen = 1; }; EventHandler r = null; r = delegate { if (seen == 1) { N.DwmFlush(); seen = Stopwatch.GetTimestamp(); } }; CompositionTarget.Rendering += r; long t = Stopwatch.GetTimestamp(); VolumeView.Put(L(p)); Pump(300); CompositionTarget.Rendering -= r; VolumeView.Face.Seen = null; return seen <= 1 ? -1 : Ms(t, seen); }
        static string Hold(string name)
        {
            var at = new List<long>(); VolumeView.Face.Seen = delegate { at.Add(Stopwatch.GetTimestamp()); }; int n = 0; var key = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(33) }; key.Tick += delegate { n++; int k = n * 2 % 160; VolumeView.Put(L(10 + (k < 80 ? k : 160 - k))); };
            key.Start(); Pump(2000); key.Stop(); VolumeView.Face.Seen = null; var gap = new List<double>(); for (int i = 4; i < at.Count; i++) gap.Add(Ms(at[i - 1], at[i])); gap.Sort(); if (gap.Count == 0) return name + ": nothing drawn";
            return name + ": " + n + " presses, " + at.Count + " pictures, middle " + gap[gap.Count / 2].ToString("0.0") + ", 99% " + gap[(int)(gap.Count * 0.99)].ToString("0.0") + ", longest " + gap[gap.Count - 1].ToString("0.0") + " ms, over 13 ms: " + gap.Count(g => g > 13);
        }
        static void Live()
        {
            var o = new StringBuilder(); App.Preview = false;
            try
            {
                VolumeView.Warm(); Pump(200); o.AppendLine("first, made ahead: " + First(30).ToString("0.0") + " ms"); Pump(1900); var warm = new List<double>(); for (int i = 0; i < 5; i++) { warm.Add(First(30 + i * 8)); Pump(1500); } o.AppendLine("warm: " + string.Join(", ", warm.ConvertAll(x => x.ToString("0.0")).ToArray()) + " ms"); o.AppendLine(Hold("held")); Pump(1700);
                Mon m = N.Monitors()[0]; var g = new Window { Title = "Halo volume test", WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Left = -30000, Top = -30000, Width = 100, Height = 100, Background = new SolidColorBrush(Color.FromRgb(28, 34, 46)), Content = new System.Windows.Controls.TextBlock { Text = "A short test of Halo\u2019s volume bar. It closes by itself.", Foreground = Brushes.White, FontSize = 20, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
                g.Show(); IntPtr h = new WindowInteropHelper(g).Handle; Action front = delegate { N.SetWindowPos(h, new IntPtr(-1), m.Full.L, m.Full.T, m.Full.W, m.Full.H, N.NOACTIVATE); }; front(); g.Activate(); Pump(300); bool had = N.GetForegroundWindow() == h; int lost = 0, looks = 0, under = 0, run = 0, worst = 0; var again = new DispatcherTimer(DispatcherPriority.Send) { Interval = TimeSpan.FromMilliseconds(100) }; again.Tick += delegate { front(); };
                var look = new DispatcherTimer(DispatcherPriority.Send) { Interval = TimeSpan.FromMilliseconds(10) }; look.Tick += delegate { if (N.GetForegroundWindow() != h) lost++; if (!VolumeView.Up) return; looks++; if (Over(VolumeView.Handle, h)) run = 0; else { under++; run++; worst = Math.Max(worst, run); } }; VolumeView.Put(L(40)); again.Start(); look.Start(); string held = Hold("held over the window"); int u1 = under, n1 = looks; Pump(1100);
                Mon at = N.Monitors().Find(q => q.Handle == N.MonitorFromWindow(VolumeView.Handle, 2)); again.Stop(); look.Stop(); g.Close(); o.AppendLine(held); o.AppendLine("window had the focus: " + had + ", looks without it: " + lost); o.AppendLine("bar under the window while held: " + u1 + " of " + n1 + " looks; in all " + under + " of " + looks + "; longest in a row " + worst + " (10 ms or more each)"); o.AppendLine("bar on that window's screen: " + (at != null && at.Handle == m.Handle)); Pump(700); o.AppendLine("gone afterwards: " + !VolumeView.Up);
            }
            finally { App.Preview = true; File.WriteAllText(Path.Combine(App.outDir, "volume-live.txt"), o.ToString()); }
        }
        public static void Checks(Dictionary<string, Action> all)
        {
            // Nobody sees the bar: then it does nothing at all, also with a theme that moves. Below the edge of the screen.
            all["volume-rest"] = delegate
            {
                if (!App.Asked("volume-rest")) return; var o = new StringBuilder(); int bad = 0; Action<string, bool> ok = (s, r) => { if (!r) bad++; o.AppendLine((r ? "ok    " : "FAIL  ") + s); }; var old = App.Tiler.Mons; App.Preview = false; App.Tiler.Mons = old.ConvertAll(m => new Mon { Handle = m.Handle, Name = m.Name, Primary = m.Primary, Scale = m.Scale, Full = new RECT(m.Full.L, m.Full.T + 20000, m.Full.R, m.Full.B + 20000), Work = new RECT(m.Work.L, m.Work.T + 20000, m.Work.R, m.Work.B + 20000) });
                try { Skins.Set(Config.Now, SkinArt.Find("stars")); int none = Pulse.Count; VolumeView.Warm(); Pump(200); ok("made ahead, it moves for a moment", Pulse.Count > none); Pump(1300); ok("made ahead, then it rests: " + (Pulse.Count - none), Pulse.Count == none); int drawn = 0; VolumeView.Face.Seen = delegate { drawn++; }; VolumeView.Put(L(40)); Pump(1000); ok("in view, the theme moves: " + drawn + " pictures", drawn > 30); Pump(1500); ok("gone: " + !VolumeView.Up, !VolumeView.Up); drawn = 0; Pump(600); ok("gone, then it rests: " + (Pulse.Count - none) + ", " + drawn + " pictures", Pulse.Count == none && drawn == 0); }
                finally { VolumeView.Face.Seen = null; App.Tiler.Mons = old; App.Preview = true; o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); File.WriteAllText(Path.Combine(App.outDir, "volume-rest.txt"), o.ToString()); }
            };
            all["volume-live"] = () => { if (App.Asked("volume-live")) Live(); };
            all["volume-once"] = delegate
            {
                var o = new StringBuilder(); int bad = 0, n = 0; Action<string, bool> ok = (s, r) => { if (!r) bad++; o.AppendLine((r ? "ok    " : "FAIL  ") + s); }; for (int i = 0; i < 40 && !Audio.Level(false).Has; i++) Pump(50); double was = Audio.Level(false).Percent, to = was > 50 ? was - 20 : was + 20; ok("there are speakers", Audio.Level(false).Has); Action hear = delegate { n++; }; Audio.Outside += hear;
                Audio.Pretend(true, to); Pump(60); ok("Halo's own change is not told again", n == 0); Audio.Pretend(false, to); Pump(60); ok("a knob or a game is told once", n == 1); Audio.Pretend(false, to); Pump(60); ok("the same level again is not", n == 1); Audio.Outside -= hear;
                o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); File.WriteAllText(Path.Combine(App.outDir, "volume-once.txt"), o.ToString());
            };
        }
    }
}

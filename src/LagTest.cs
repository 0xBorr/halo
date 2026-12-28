using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Linq; using System.Runtime.InteropServices; using System.Text; using System.Threading; using System.Windows; using System.Windows.Controls; using System.Windows.Media; using System.Windows.Threading;
namespace Halo
{
    // How smoothly does Windows really show our glass? Counts the pictures of the compositor while a click-through pane moves and fades in different ways.
    static class LagTest
    {
        class Glass : GlassWindow { public Glass(Mon m, bool blur) : base(m) { ClickThrough = true; Blur = blur; Shade = 0xCC1C1614; Content = new Border { BorderBrush = Ui.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8) }; } public override void Keep() { } }
        [DllImport("user32.dll")] static extern int SetWindowCompositionAttribute(IntPtr h, ref WCA d); [StructLayout(LayoutKind.Sequential)] struct WCA { public int Attr; public IntPtr Data; public int Size; } [StructLayout(LayoutKind.Sequential)] struct ACCENT { public int State, Flags; public uint Color; public int Anim; }
        static void Accent(IntPtr h, int state, uint c) { var a = new ACCENT { State = state, Color = c }; IntPtr p = Marshal.AllocHGlobal(16); Marshal.StructureToPtr(a, p, false); var d = new WCA { Attr = 19, Data = p, Size = 16 }; SetWindowCompositionAttribute(h, ref d); Marshal.FreeHGlobal(p); }
        static void Pump(int ms) { var f = new DispatcherFrame(); var t = new DispatcherTimer(DispatcherPriority.Send) { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += delegate { t.Stop(); f.Continue = false; }; t.Start(); Dispatcher.PushFrame(f); }
        static double Q(List<double> l, double q) { if (l.Count == 0) return 0; l.Sort(); return l[(int)Math.Min(l.Count - 1, l.Count * q)]; }
        static bool pulse; static string Case(string name, Glass g, Glass under, RECT at, Action<double, int> frame)
        {
            var dwm = new List<double>(); var ui = new List<double>(); var work = new List<double>(); bool stop = false; var th = new Thread(delegate() { long a = Stopwatch.GetTimestamp(); while (!stop) { N.DwmFlush(); long b = Stopwatch.GetTimestamp(); dwm.Add((b - a) * 1000.0 / Stopwatch.Frequency); a = b; } }) { IsBackground = true, Priority = ThreadPriority.Highest };
            long last = 0, start = Stopwatch.GetTimestamp(); int n = 0; Action body = delegate { long t = Stopwatch.GetTimestamp(); if (last != 0) ui.Add((t - last) * 1000.0 / Stopwatch.Frequency); last = t; frame((t - start) / (double)Stopwatch.Frequency, n++); work.Add((Stopwatch.GetTimestamp() - t) * 1000.0 / Stopwatch.Frequency); };
            EventHandler h = delegate { body(); }; th.Start(); if (pulse) Pulse.Tick += h; else CompositionTarget.Rendering += h; Pump(1300); if (pulse) Pulse.Tick -= h; else CompositionTarget.Rendering -= h; stop = true; th.Join(500); if (dwm.Count > 4) dwm.RemoveRange(0, 3); if (ui.Count > 4) ui.RemoveRange(0, 3);
            double sum = dwm.Sum(); int late = dwm.Count(x => x > 9.5); return name.PadRight(46) + " screen " + (dwm.Count * 1000 / sum).ToString("0") + "/s, late " + late + ", worst " + Q(dwm, 1).ToString("0.0") + " ms | app " + (ui.Count * 1000 / Math.Max(1, ui.Sum())).ToString("0") + "/s, 99% " + Q(ui, 0.99).ToString("0.0") + " | work " + Q(work, 0.5).ToString("0.00") + " / " + Q(work, 0.99).ToString("0.00") + " ms";
        }
        // What happens around a window in your hand, one thing at a time: as it is, see-through, with the trail of echoes, and with a pane of glass under it that grows or stands still.
        public static void Drag(string file)
        {
            var o = new StringBuilder(); Mon m = N.Monitors()[0]; int w = 620, h = 420, x = m.Full.R - w - 90, y = m.Full.B - h - 90; var at = new RECT(x, y, x + w, y + h); pulse = true;
            var win = new Window { Title = "Halo drag test", WindowStyle = WindowStyle.SingleBorderWindow, ShowActivated = false, ShowInTaskbar = false, Topmost = true, Left = -30000, Top = -30000, Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(32, 36, 48)), Content = new TextBlock { Text = "A short test of Halo. It closes by itself.", Foreground = Brushes.White, Margin = new Thickness(24), FontSize = 16 } }; win.Show(); IntPtr f = new System.Windows.Interop.WindowInteropHelper(win).Handle;
            Func<double, int> wave = t => (int)(50 * Math.Sin(t * 6)); Action<double> move = t => N.SetWindowPos(f, IntPtr.Zero, x + wave(t), y + wave(t * 0.7) / 2, w, h, N.NOACTIVATE | N.NOZORDER); long style = N.GetLong(f, -20).ToInt64(); Pump(300);
            Action<string> four = name => { o.AppendLine(Case(name, null, null, at, (t, n) => move(t))); Mover.Trail(f); o.AppendLine(Case(name + " + trail", null, null, at, (t, n) => move(t))); Mover.NoTrail(); Pump(350); };
            four("a window moves"); N.Alpha(f, 38); if ((N.GetLong(f, -20).ToInt64() & 0x80000) == 0) { N.SetLong(f, -20, new IntPtr(style | 0x80000)); N.Alpha(f, 38); } Pump(100); four("85% see-through");
            var g = new Glass(m, true); int gw = m.Full.W / 2, gh = m.Full.H - 60; Func<int, RECT> pane = d => new RECT(m.Full.R - gw + d, m.Full.T + 40 + d, m.Full.R - 8 - d, m.Full.T + 40 + gh - d); g.Alpha = 0; g.Place(pane(0)); g.Show(); g.Place(pane(0)); g.Alpha = 200; Pump(150);
            o.AppendLine(Case("85% + landing pane that stands still", null, null, at, (t, n) => move(t))); o.AppendLine(Case("85% + landing pane that grows", null, null, at, (t, n) => { move(t); RECT r = pane((int)(20 + 20 * Math.Sin(t * 9))); N.SetWindowPos(g.H, IntPtr.Zero, r.L, r.T, r.W, r.H, N.NOACTIVATE | N.NOZORDER); }));
            g.Close(); win.Close(); File.WriteAllText(file, o.ToString());
        }
        public static void Run(string file)
        {
            var o = new StringBuilder(); Mon m = N.Monitors()[0]; int w = 640, h = 560, x = m.Full.R - w - 40, y = m.Full.B - h - 60; var at = new RECT(x, y, x + w, y + h); Func<double, int> wave = t => (int)(18 * Math.Sin(t * 14)); Func<double, byte> fade = t => (byte)(20 + 235 * (0.5 + 0.5 * Math.Sin(t * 14)));
            Action<Glass, int> go = (g, d) => N.SetWindowPos(g.H, new IntPtr(-1), at.L, at.T + d, w, h, N.NOACTIVATE);
            foreach (bool p in new[] { false, true })
            {
                pulse = p; string b = p ? "PULSE  " : "WPF    "; var g = new Glass(m, true); g.Alpha = 0; g.Place(at); g.Show(); g.Place(at); g.Alpha = 255; Pump(250);
                o.AppendLine(Case(b + "move", g, null, at, (t, n) => go(g, wave(t)))); o.AppendLine(Case(b + "fade, new glass each time (as it was)", g, null, at, (t, n) => { g.Alpha = fade(t); })); o.AppendLine(Case(b + "move + fade, new glass (as it was)", g, null, at, (t, n) => { g.Alpha = fade(t); go(g, wave(t)); }));
                o.AppendLine(Case(b + "move + fade, glass left alone", g, null, at, (t, n) => { N.Alpha(g.H, fade(t)); go(g, wave(t)); }));
                foreach (int every in new[] { 4, 8 }) { int k = every; o.AppendLine(Case(b + "move + fade, new glass every " + k + "th", g, null, at, (t, n) => { if (n % k == 0) g.Alpha = fade(t); else N.Alpha(g.H, fade(t)); go(g, wave(t)); })); }
                g.Close(); Pump(60);
            }
            File.WriteAllText(file, o.ToString());
        }
    }
}

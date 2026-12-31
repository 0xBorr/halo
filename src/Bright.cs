using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace Halo
{
    // Brightness of every monitor at once, over the monitor cable, and of the built-in screen of a laptop (BrightPanel). A monitor takes about a twentieth of a second per change, so this runs aside and only the newest wish counts.
    static class Bright
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct PM { public IntPtr H; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Name; }
        delegate bool Each(IntPtr m, IntPtr dc, IntPtr r, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr a, IntPtr b, Each p, IntPtr c);
        [DllImport("dxva2.dll")] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr m, out uint n);
        [DllImport("dxva2.dll", CharSet = CharSet.Unicode)] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr m, uint n, [Out] PM[] a);
        [DllImport("dxva2.dll")] static extern bool GetMonitorBrightness(IntPtr h, out uint lo, out uint now, out uint hi);
        [DllImport("dxva2.dll")] static extern bool SetMonitorBrightness(IntPtr h, uint v);
        static readonly HashSet<string> deaf = new HashSet<string>();
        [DllImport("dxva2.dll")] static extern bool DestroyPhysicalMonitors(uint n, PM[] a);
        static readonly object one = new object(), gate = new object(); static int want = -1; static bool busy;

        public struct Level { public int Percent, Screens, Silent; }   // Silent: screens that do not answer
        internal static uint Raw(int percent, uint lo, uint hi) { percent = Math.Max(0, Math.Min(100, percent)); return hi <= lo ? lo : lo + (uint)Math.Round((hi - lo) * percent / 100.0); }
        internal static int Percent(uint now, uint lo, uint hi) { return hi <= lo ? 0 : (int)Math.Round(100.0 * (Math.Max(lo, Math.Min(hi, now)) - lo) / (hi - lo)); }

        // set below 0: only look. Slow, so never on the UI thread.
        static Level Go(int set)
        {
            var o = new Level(); int sum = 0; var no = new List<string>(); var where = new Dictionary<string, RECT>();
            lock (one)
            {
                var all = new List<IntPtr>(); Each e = (m, d, r, l) => { all.Add(m); return true; }; EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, e, IntPtr.Zero); GC.KeepAlive(e);
                foreach (IntPtr m in all)
                {
                    string dev; RECT area; Where(m, out dev, out area); where[dev] = area; if (Kept(dev) < 100) lock (deaf) deaf.Add(dev); bool off; lock (deaf) off = deaf.Contains(dev) || Config.Now.Calm.Layer; if (off) { if (set >= 0) Sheet(dev, area, set); sum += set >= 0 ? set : Kept(dev); o.Screens++; continue; }
                    if (mute.Contains(dev)) { o.Silent++; continue; } uint n; if (!GetNumberOfPhysicalMonitorsFromHMONITOR(m, out n) || n == 0) { o.Silent++; no.Add(dev); continue; } var a = new PM[n]; if (!GetPhysicalMonitorsFromHMONITOR(m, n, a)) { o.Silent++; no.Add(dev); continue; }
                    try
                    {
                        foreach (PM p in a)
                        {
                            uint lo = 0, now = 0, hi = 0; bool ok = false; for (int i = 0; i < 3 && !ok; i++) { ok = GetMonitorBrightness(p.H, out lo, out now, out hi); if (!ok) Thread.Sleep(40); } if (!ok || hi <= lo) { o.Silent++; no.Add(dev); continue; } heard.Add(dev);
                            if (set >= 0) { uint v = Raw(set, lo, hi); if (v != now) { ok = false; for (int i = 0; i < 3 && !ok; i++) { ok = SetMonitorBrightness(p.H, v); if (!ok) Thread.Sleep(40); } if (ok && !sure.Contains(dev))
                                {   // some monitors say yes and do nothing: look once whether it really changed
                                    uint a1, b1, c1; bool moved = false, told = false; for (int i = 0; i < 4 && !moved; i++) { Thread.Sleep(120); if (GetMonitorBrightness(p.H, out a1, out b1, out c1)) { told = true; moved = b1 != now; } } if (moved) sure.Add(dev); else if (told) ok = false;
                                }
                                if (!ok) { lock (deaf) deaf.Add(dev); Log.Write("brightness: a monitor ignores the command, Halo dims it itself"); Sheet(dev, area, set); sum += set; o.Screens++; continue; } now = v; } } sum += Percent(now, lo, hi); o.Screens++;
                        }
                    }
                    finally { DestroyPhysicalMonitors(n, a); }
                }
            }
            if (o.Silent > 0) { int v = set < 0 ? BrightPanel.Now() : BrightPanel.Set(set); if (v >= 0) { o.Silent--; o.Screens++; sum += v; if (no.Count == 1) mute.Add(no[0]); } else foreach (string dev in new HashSet<string>(no)) { if (dev == "" || heard.Contains(dev)) continue; o.Silent--; o.Screens++; sum += set >= 0 ? set : Kept(dev); if (set < 0) continue; lock (deaf) deaf.Add(dev); Sheet(dev, where[dev], set); } }   // the one that does not answer is the laptop's own: from now on it is not asked over the cable any more
            if (o.Screens > 0) o.Percent = (int)Math.Round(sum / (double)o.Screens); Seen = o.Screens > 0 ? 1 : -1; return o;
        }
        static readonly HashSet<string> mute = new HashSet<string>(); public static volatile int Seen;   // 0 not looked yet, 1 the brightness can be set, -1 no screen of this PC lets us
        static readonly HashSet<string> heard = new HashSet<string>(); static readonly HashSet<string> sure = new HashSet<string>();
        static void Where(IntPtr m, out string dev, out RECT area) { var i = new N.MONITORINFOEX { cb = Marshal.SizeOf(typeof(N.MONITORINFOEX)) }; dev = ""; area = new RECT(); foreach (Mon x in N.Monitors()) if (x.Handle == m) { dev = x.Name; area = x.Full; } }
        static int Kept(string dev) { var d = Config.Now.Dimmed; int v; return d != null && d.TryGetValue(dev, out v) ? v : 100; }
        static void Sheet(string dev, RECT r, int percent) { if (dev == "" || App.Preview) return; System.Windows.Application.Current.Dispatcher.BeginInvoke(new Action(delegate { try { Dim.Set(dev, r, percent); var d = Config.Now.Dimmed == null ? new Dictionary<string, int>() : new Dictionary<string, int>(Config.Now.Dimmed); int was; if (!d.TryGetValue(dev, out was) || was != percent) { d[dev] = percent; Config.Now.Dimmed = d; Config.Save(); } } catch (Exception e) { Log.Write("dimmer: " + e.Message); } })); }
        // The layer instead of the monitor itself, or back. The picture stays as bright as it was as far as that is possible.
        public static void Way(bool layer) { if (App.Preview) return; Config.Now.Calm.Layer = layer; if (!layer) { lock (deaf) deaf.Clear(); var d = Config.Now.Dimmed; Config.Now.Dimmed = null; if (d != null) foreach (string s in d.Keys) Dim.Set(s, new RECT(), 100); } Config.Save(); }
        // From here to there in small steps, so that it does not jump. A newer wish wins.
        public static void Glide(int from, int to)
        {
            if (from < 0 || Math.Abs(from - to) < 6) { Set(to); return; } int me = ++glide; Task.Run(delegate { const int n = 14; for (int i = 1; i <= n && me == glide; i++) { double k = i / (double)n; Put(from + (to - from) * (k * k * (3 - 2 * k))); Thread.Sleep(90); } });
        }
        static volatile int glide; public static void Set(double percent) { glide++; Put(percent); }
        public static void Again() { foreach (Mon x in N.Monitors()) if (Kept(x.Name) < 100) Dim.Set(x.Name, x.Full, Kept(x.Name)); }
        public static Task<Level> Look() { return Task.Run(() => Go(-1)); }
        static void Put(double percent)
        {
            lock (gate) { want = (int)Math.Round(percent); if (busy) return; busy = true; }
            Task.Run(delegate { while (true) { int w; lock (gate) { w = want; want = -1; if (w < 0) { busy = false; return; } } try { Go(w); } catch (Exception e) { Log.Write("brightness: " + e.Message); } } });
        }
    }

    // Windows shows its own pop-ups in one window that it keeps and reuses. While Halo shows them, that window is see-through and lets clicks pass. No setting of Windows changes; Give() puts it back.
    static class WindowsPopup
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint k, byte a, uint f);
        [DllImport("user32.dll")] static extern bool GetLayeredWindowAttributes(IntPtr h, out uint k, out byte a, out uint f);
        const int Style = -20, Layered = 0x80000, Through = 0x20; static readonly string[] names = { "New notification", "Nieuwe melding", "Neue Benachrichtigung", "Nouvelle notification", "Nueva notificación" };
        internal static IEnumerable<IntPtr> Find() { foreach (string n in names) { IntPtr h = IntPtr.Zero; while ((h = FindWindowEx(IntPtr.Zero, h, "Windows.UI.Core.CoreWindow", n)) != IntPtr.Zero) yield return h; } }
        static bool Ours(IntPtr h) { uint k, f; byte a; return (GetWindowLong(h, Style) & Layered) != 0 && GetLayeredWindowAttributes(h, out k, out a, out f) && a == 0; }
        public static void Keep(bool hide) { if (App.Preview) return; if (!hide) { Give(); return; } foreach (IntPtr h in Find()) if (!Ours(h)) { SetWindowLong(h, Style, GetWindowLong(h, Style) | Layered | Through); SetLayeredWindowAttributes(h, 0, 0, 2); } }
        public static void Give() { foreach (IntPtr h in Find()) if (Ours(h)) { SetLayeredWindowAttributes(h, 0, 255, 2); SetWindowLong(h, Style, GetWindowLong(h, Style) & ~Layered & ~Through); } }
    }
}

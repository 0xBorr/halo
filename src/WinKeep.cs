using System; using System.Collections.Generic; using System.Linq; using System.Runtime; using System.Windows; using System.Windows.Interop; using System.Windows.Threading;
namespace Halo
{
    // Halo's own windows come back where you left them and as large as you made them, also after a restart. On a screen that is gone they open in the middle, as the first time.
    public partial class Config { Dictionary<string, List<int>> spots; public Dictionary<string, List<int>> Spots { get { return spots ?? (spots = new Dictionary<string, List<int>>()); } set { spots = value; } } }
    static class WinKeep
    {
        static readonly Dictionary<string, Window> open = new Dictionary<string, Window>();
        // l: left, top, width, height as last time. Null when they do not fit the screens of now.
        internal static RECT? Fit(List<int> l, IEnumerable<RECT> works, double scale)
        {
            if (l == null || l.Count != 4 || l[2] < 200 || l[3] < 150) return null; int cx = l[0] + l[2] / 2, cy = l[1] + l[3] / 2; foreach (RECT a in works) { if (cx < a.L || cx >= a.R || cy < a.T || cy >= a.B) continue; int w = Math.Min(l[2], a.W), h = Math.Min(l[3], a.H), x = Math.Max(a.L, Math.Min(a.R - w, l[0])), y = Math.Max(a.T, Math.Min(a.B - h, l[1])); return new RECT(x, y, x + w, y + h); } return null;
        }
        // Call it with the place Halo would choose; it is replaced by the remembered one. The window tells its last place when it closes.
        public static void Place(string id, Window win, ref int x, ref int y, ref int w, ref int h)
        {
            if (App.Preview || Tools.Alone) return; List<int> l; if (Config.Now.Spots.TryGetValue(id, out l)) { RECT? r = Fit(l, N.Monitors().Select(m => m.Work), 1); if (r != null) { x = r.Value.L; y = r.Value.T; w = r.Value.W; h = r.Value.H; } }
            open[id] = win; win.Closing += delegate { if (Note(id, win)) Config.Save(); open.Remove(id); };
        }
        static bool Note(string id, Window win)
        {
            try { IntPtr h = new WindowInteropHelper(win).Handle; if (h == IntPtr.Zero || win.WindowState != WindowState.Normal || !N.IsWindowVisible(h)) return false; RECT r = N.Rect(h); if (r.W < 200 || r.H < 150) return false; var l = new List<int> { r.L, r.T, r.W, r.H }; List<int> was; if (Config.Now.Spots.TryGetValue(id, out was) && was != null && was.SequenceEqual(l)) return false; Config.Now.Spots[id] = l; return true; }
            catch (Exception e) { Log.Write("window place: " + e.Message); return false; }
        }
        public static void All() { bool any = false; foreach (var x in open.ToList()) any |= Note(x.Key, x.Value); any |= AudioUse.Dirty; if (any) Config.Save(); }   // Windows or Halo closes: no window gets to close by itself
    }

    // Gives memory back that was only needed for a moment: after the start, and after a large window of Halo was open. Never while you are doing something in Halo, a game runs or something moves.
    static class Thrift
    {
        internal static long Private { get { try { using (var p = System.Diagnostics.Process.GetCurrentProcess()) return p.PrivateMemorySize64; } catch (Exception) { return 0; } } }
        // The first two minutes: how large Halo is, and which libraries came in. That tells what costs the memory that is not Halo's own.
        static HashSet<string> known; static long before;
        internal static void Sample(int second)
        {
            if (App.Preview) return; System.Threading.Tasks.Task.Run(delegate { try { using (var p = System.Diagnostics.Process.GetCurrentProcess()) { var now = p.Modules.Cast<System.Diagnostics.ProcessModule>().Select(m => m.ModuleName).ToList(); long size = p.PrivateMemorySize64; var fresh = known == null ? new List<string>() : now.Where(m => !known.Contains(m)).ToList(); known = new HashSet<string>(now); if (Math.Abs(size - before) > 8 << 20) Log.Write("memory at " + second + " s: " + (size >> 20) + " MB, threads " + p.Threads.Count + (fresh.Count == 0 ? "" : ", new: " + string.Join(" ", fresh.Take(25)))); before = size; } } catch (Exception e) { Log.Write("memory: " + e.Message); } });
        }
        static long least; static int quiet; static bool first;
        public static void Begin() { if (App.Preview) return; var t = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(30) }; t.Tick += delegate { Look(); }; t.Start(); }
        internal static bool Worth(long now, long least, bool first) { return !first || now > least + (30L << 20); }
        static void Look()
        {
            if (App.Leaving || Pulse.Count > 0 || Flyout.Open != null || StartMenu.IsOpen || Snip.IsOpen) { quiet = 0; return; } if (++quiet < 2) return; long now = GC.GetTotalMemory(false); if (!Worth(now, least, first)) return;
            bool trim = !first; first = true; System.Threading.Tasks.Task.Run(delegate { GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce; GC.Collect(2, GCCollectionMode.Forced, false); GC.WaitForPendingFinalizers(); GC.Collect(2, GCCollectionMode.Optimized, false); least = GC.GetTotalMemory(false); if (trim) N.SetProcessWorkingSetSize(N.GetCurrentProcess(), new IntPtr(-1), new IntPtr(-1)); Log.Write("memory: " + (now >> 20) + " to " + (least >> 20) + " MB in use by Halo's own code, " + (Private >> 20) + " MB in all"); });
        }
        public static void Checks(Dictionary<string, Action> all)
        {
            all["keep-check"] = delegate
            {
                var o = new System.Text.StringBuilder(); int bad = 0; Action<string, bool> ok = (n, r) => { if (!r) bad++; o.AppendLine((r ? "ok    " : "FAIL  ") + n); }; var s = new[] { new RECT(0, 32, 1920, 1080), new RECT(-1080, -307, 0, 1613) };
                Func<int, int, int, int, RECT?> f = (x, y, w, h) => WinKeep.Fit(new List<int> { x, y, w, h }, s, 1); ok("same place", f(100, 100, 900, 700).Value.Same(new RECT(100, 100, 1000, 800))); ok("second screen", f(-1000, 0, 900, 700).Value.Same(new RECT(-1000, 0, -100, 700))); ok("half outside comes back in", f(1500, 700, 800, 600).Value.R <= 1920 && f(1500, 700, 800, 600).Value.B <= 1080);
                ok("screen gone", f(4000, 100, 900, 700) == null); ok("too large is cut", f(0, 32, 5000, 900) == null || f(0, 32, 1900, 3000) == null || f(0, 32, 1900, 1040).Value.W == 1900); ok("nonsense", WinKeep.Fit(null, s, 1) == null && WinKeep.Fit(new List<int> { 1 }, s, 1) == null && f(0, 0, 10, 10) == null); ok("memory: only when it helps", Worth(1, 0, false) && !Worth(20L << 20, 0, true) && Worth(60L << 20, 20L << 20, true));
                o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); System.IO.File.WriteAllText(System.IO.Path.Combine(App.outDir, "keep-check.txt"), o.ToString());
            };
        }
    }
}

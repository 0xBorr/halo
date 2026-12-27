using System; using System.Runtime.InteropServices; using System.Threading; using System.Threading.Tasks;
namespace Halo
{
    // A window you are dragging becomes a little see-through. The mark on the window tells that it was Halo's doing, so it is put right again also after a crash (Tiler.Rescue, by the guard).
    // Everything that touches the other program runs aside, one after the other: a slow app never holds up the drag, and "back to normal" always comes last.
    static class DragGlass
    {
        const string Mark = "HaloDrag"; const long Layered = 0x80000;
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SetProp(IntPtr h, string s, IntPtr v); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetProp(IntPtr h, string s); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr RemoveProp(IntPtr h, string s);
        [DllImport("user32.dll")] static extern bool RedrawWindow(IntPtr h, IntPtr r, IntPtr g, uint f); [DllImport("user32.dll")] static extern int GetWindowRgnBox(IntPtr h, out RECT r);
        static readonly object gate = new object(); static Task line = Task.FromResult(0); static volatile IntPtr held;

        internal static byte Strength(int clear) { return (byte)Math.Round(255 * (100 - Math.Max(0, Math.Min(90, clear))) / 100.0); }
        // A window that cuts its own shape: Windows would still draw its edge as a square around it.
        public static bool Cut(IntPtr h) { RECT r; return GetWindowRgnBox(h, out r) != 0; }
        public static void On(IntPtr h, bool game)
        {
            byte a = Strength(Config.Now.Shell.DragClear); if (App.Leaving || a == 255 || game) return; held = h; Next(delegate { Put(h, a); });
        }
        public static void Off(IntPtr h) { if (held == h) held = IntPtr.Zero; Next(delegate { Clear(h); }); }
        static void Next(Action a) { lock (gate) line = line.ContinueWith(delegate { try { a(); } catch (Exception e) { Log.Write("dragging: " + e.Message); } }); }
        static void Put(IntPtr h, byte a)
        {
            if (held != h || !N.IsWindow(h) || N.IsHungAppWindow(h) || (N.GetLong(h, -20).ToInt64() & Layered) != 0 || !SetProp(h, Mark, new IntPtr(1))) return;   // a program that has its own see-through window keeps it
            N.Alpha(h, 255); if ((N.GetLong(h, -20).ToInt64() & Layered) == 0) { RemoveProp(h, Mark); return; }   // not allowed: it runs as administrator
            int steps = Config.Now.AnimationMs == 0 ? 1 : 5; for (int i = 1; i <= steps && held == h; i++) { N.Alpha(h, (byte)(255 - (255 - a) * i / steps)); if (i < steps) Thread.Sleep(14); }
        }
        // Also called for every window at the start and by the guard: does nothing without the mark.
        public static void Clear(IntPtr h)
        {
            if (GetProp(h, Mark) == IntPtr.Zero) return; N.Alpha(h, 255); RemoveProp(h, Mark); N.SetLong(h, -20, new IntPtr(N.GetLong(h, -20).ToInt64() & ~Layered)); RedrawWindow(h, IntPtr.Zero, IntPtr.Zero, 0x1 | 0x4 | 0x80 | 0x400);
        }
        public static void Finish(int ms) { Task t; lock (gate) t = line; try { t.Wait(ms); } catch (Exception) { } }   // Halo ends: what still waits is done first

        // Settings > Windows and tiling.
        public static void Rows(SetPage p)
        {
            ShellSet s = Config.Now.Shell; Action save = p.View.Save; p.Section("While you drag a window"); p.Card(
                p.Slide("\uE7C4", "How see-through it gets", "0% leaves it as it is", 0, 90, 5, s.DragClear, v => (int)v + "%", v => { s.DragClear = (int)v; save(); }, null),
                p.Switch("\uE922", "Halo border around it", "Like the selection box on the desktop, until you let go", () => s.DragLine, v => { s.DragLine = v; save(); }));
        }
        // A window of our own, far outside the screen, goes through the whole thing.
        internal static void Check(Action<string, bool> ok)
        {
            ok("drag: 85% see-through by default, never invisible", Strength(new ShellSet().DragClear) == 38 && Strength(0) == 255 && Strength(500) == 26); IntPtr h = Sh.CreateWindowExW(0x80 | 0x08000000, "Static", "Halo test", 0x90000000, -20000, -20000, 200, 100, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero); if (h == IntPtr.Zero) { ok("drag: a window to test with", false); return; }
            try
            {
                Action wait = delegate { var w = System.Diagnostics.Stopwatch.StartNew(); while (w.ElapsedMilliseconds < 160) { System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(new Action(delegate { }), System.Windows.Threading.DispatcherPriority.Background); Thread.Sleep(3); } }; Func<bool> clear = () => (N.GetLong(h, -20).ToInt64() & Layered) != 0;
                On(h, false); wait(); ok("drag: see-through and marked", clear() && GetProp(h, Mark) != IntPtr.Zero); Off(h); wait(); ok("drag: back to normal", !clear() && GetProp(h, Mark) == IntPtr.Zero); On(h, false); wait(); held = IntPtr.Zero; Clear(h); ok("drag: put right after a crash", !clear() && GetProp(h, Mark) == IntPtr.Zero);
                On(h, true); wait(); ok("drag: games are left alone", !clear()); N.Alpha(h, 120); On(h, false); wait(); Off(h); wait(); ok("drag: a program's own see-through window is left alone", clear()); On(h, false); Off(h); wait(); ok("drag: a quick click leaves nothing", GetProp(h, Mark) == IntPtr.Zero);
            }
            finally { held = IntPtr.Zero; Sh.DestroyWindow(h); }
        }
    }
}

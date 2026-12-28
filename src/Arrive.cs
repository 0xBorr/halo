using System; using System.Collections.Generic; using System.Diagnostics; using System.Threading; using System.Threading.Tasks; using System.Windows; using System.Windows.Threading;
namespace Halo
{
    // Sees a new window the moment it appears, on a thread that does nothing else, and keeps it unseen until its motion is over. When this went by way of the UI thread
    // the window was often on the screen for a few pictures first, went away, and came back at the end.
    static class Arrive
    {
        static Dispatcher own, ui; static readonly N.WinEventProc heard = Heard; static IntPtr last; static int lastAt; static readonly uint me = (uint)Process.GetCurrentProcess().Id;
        public static bool Live { get { return own != null; } }
        public static void Begin()   // UI thread
        {
            if (App.Preview || own != null) return; ui = Dispatcher.CurrentDispatcher; var ready = new ManualResetEvent(false);
            var t = new Thread(delegate() { own = Dispatcher.CurrentDispatcher; foreach (uint e in new uint[] { 0x8000, 0x8002, 0x8018 }) N.SetWinEventHook(e, e, IntPtr.Zero, heard, 0, 0, 2); ready.Set(); Dispatcher.Run(); }) { IsBackground = true, Name = "new windows", Priority = ThreadPriority.Highest };   // shown, and no longer cloaked (Store apps); not Halo's own
            t.SetApartmentState(ApartmentState.STA); t.Start(); ready.WaitOne();
        }
        // An ordinary window with a title bar, not a tool, a menu or an overlay.
        internal static bool Plain(long style, long ex) { return (style & 0x40000000) == 0 && (style & 0x00C00000) == 0x00C00000 && (ex & 0x80000) == 0 && ((ex & 0x40000) != 0 || (ex & (0x80 | 0x08000000)) == 0); }
        // A window is often made a moment before it is shown. Taking the light away then means that not even one picture of it is seen. What never shows, or shows without a motion, gets its light back by itself.
        static readonly Dictionary<IntPtr, int> early = new Dictionary<IntPtr, int>(); static readonly Dictionary<uint, bool> games = new Dictionary<uint, bool>(); static Timer sweep;
        static bool Game(uint pid) { bool g; if (games.TryGetValue(pid, out g)) return g; if (games.Count > 300) games.Clear(); string path, id; N.Process(pid, out path, out id); return games[pid] = string.IsNullOrEmpty(path) || GameLine.IsGame(path); }
        static void Early(IntPtr h)
        {
            long style = N.GetLong(h, -16).ToInt64(); if ((style & 0x10000000) != 0 || (style & 0x00040000) == 0 || !Plain(style, N.GetLong(h, -20).ToInt64()) || N.GetWindow(h, 4) != IntPtr.Zero || N.GetAncestor(h, 2) != h) return; uint pid = N.Pid(h); if (pid == me || Game(pid)) return;
            lock (early) { if (early.Count > 40 || early.ContainsKey(h)) return; if (!Veil.On(h, 20000)) return; early[h] = Environment.TickCount; if (sweep == null) sweep = new Timer(delegate { Sweep(); }, null, 150, 150); else sweep.Change(150, 150); }
        }
        static bool Waiting(IntPtr h) { lock (early) return early.ContainsKey(h); }
        static readonly Dictionary<IntPtr, int> seenAt = new Dictionary<IntPtr, int>();
        static void Sweep()
        {
            var off = new List<IntPtr>(); lock (early)
            {
                int now = Environment.TickCount; foreach (IntPtr h in new List<IntPtr>(early.Keys))
                {
                    if (!N.IsWindow(h)) { early.Remove(h); seenAt.Remove(h); continue; } bool up = N.IsWindowVisible(h); int t; if (up && !seenAt.ContainsKey(h)) seenAt[h] = now;
                    if (seenAt.TryGetValue(h, out t) && unchecked(now - t) > 900 || unchecked(now - early[h]) > 19000) { early.Remove(h); seenAt.Remove(h); off.Add(h); }
                }
                if (early.Count == 0 && sweep != null) sweep.Change(Timeout.Infinite, Timeout.Infinite);
            }
            foreach (IntPtr h in off) Veil.Off(h);
        }
        static void Heard(IntPtr k, uint ev, IntPtr h, int obj, int child, uint th, uint time)
        {
            try
            {
                if (obj != 0 || child != 0 || h == IntPtr.Zero || !Fold.Opens) return; if (ev == 0x8000) { Early(h); return; } bool early = Waiting(h); if (!early && !Plain(N.GetLong(h, -16).ToInt64(), N.GetLong(h, -20).ToInt64())) return;
                Tiler t = App.Tiler; bool cloaked = N.Cloaked(h), twice = h == last && unchecked(Environment.TickCount - lastAt) < 1500; if (cloaked || twice) return; RECT f = N.Frame(h);
                if (t == null || Array.IndexOf(t.Handles, h) >= 0 || N.Pid(h) == me || N.IsIconic(h) || !N.IsWindowVisible(h) || f.W < 200 || f.H < 120) { if (early) { lock (Arrive.early) { Arrive.early.Remove(h); seenAt.Remove(h); } Task.Run(delegate { Veil.Off(h); }); } return; }   // no motion for this one: it is simply there
                last = h; lastAt = Environment.TickCount;
                long seen = Stopwatch.GetTimestamp(); bool hidden = early || Veil.On(h, 1200); if (!hidden) return; bool late = !early && (Stopwatch.GetTimestamp() - seen) * 1000 / Stopwatch.Frequency > 60;   // it answered too late: do not hide what is already seen
                if (late) { Veil.Off(h); return; } ui.BeginInvoke(DispatcherPriority.Send, new Action(delegate { bool plays = false; try { plays = Fold.Arrived(h); } catch (Exception e) { Log.Write("new window: " + e.Message); } if (!plays) Task.Run(delegate { Veil.Off(h); }); }));
            }
            catch (Exception e) { Log.Write("new window: " + e.Message); }
        }
    }
}

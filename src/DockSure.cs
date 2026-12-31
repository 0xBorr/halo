using System; using System.Collections.Generic; using System.Linq; using System.Windows.Threading;
namespace Halo
{
    // One click in the dock has to be enough. A moment later Halo looks whether the app really stands in front, and helps once when it does not. It never pulls you back when you went somewhere else meanwhile.
    static class DockSure
    {
        static int turn;
        // The window that has the focus belongs to this app: itself, or a question that it asks.
        internal static bool InFront(IntPtr h) { IntPtr f = N.GetForegroundWindow(); return f == h || f != IntPtr.Zero && N.GetAncestor(f, 3) == h; }
        internal static bool Ours(IntPtr h) { return h == IntPtr.Zero || N.Pid(h) == (uint)System.Diagnostics.Process.GetCurrentProcess().Id; }
        public static void Stop() { turn++; }   // you put it away yourself
        static DispatcherTimer Every(int ms, Func<bool> done) { var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += delegate { bool end = true; try { end = done(); } catch (Exception e) { Log.Write("dock: " + e.Message); } if (end) t.Stop(); }; t.Start(); return t; }
        public static void Front(Win w)
        {
            if (App.Preview) return; int me = ++turn, n = 0; IntPtr h = w.H, was = N.GetForegroundWindow(); string exe = w.Exe; bool low = N.IsIconic(h); Every(520, delegate
            {
                if (me != turn || App.Leaving || !N.IsWindow(h) || InFront(h) && !N.IsIconic(h) || N.IsIconic(h) && !low) return true; IntPtr f = N.GetForegroundWindow(); if (f != was && !Ours(f)) return true; if (N.IsHungAppWindow(h) || ++n > 2) return true; Log.Write("dock: " + exe + " did not come in front, once more"); N.Focus(h); return false;
            });
        }
        // An app was started. Its window comes later and Windows may put it behind the others.
        public static void Started(DockItem d)
        {
            if (App.Preview) return; int me = ++turn, n = 0; IntPtr was = N.GetForegroundWindow(); var before = new HashSet<IntPtr>(d.Wins.Select(w => w.H)); Win seen = null; Every(300, delegate
            {
                if (me != turn || App.Leaving || ++n > 50) return true; if (seen == null) { seen = d.Wins.Find(w => !before.Contains(w.H) && Closer.Here(w)); return false; }   // one look later, so that it can come in front by itself
                if (!N.IsWindow(seen.H) || InFront(seen.H)) return true; IntPtr f = N.GetForegroundWindow(); if (f != was && !Ours(f)) return true; Log.Write("dock: " + seen.Exe + " opened behind another window, brought in front"); N.Focus(seen.H); return true;
            });
        }
    }
}

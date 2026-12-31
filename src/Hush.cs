using System; using System.Collections.Generic; using System.Runtime.CompilerServices; using System.Runtime.InteropServices; using System.Text; using System.Threading; using System.Windows.Threading;
namespace Halo
{
    // Drawing a picture on one of Windows' worker threads leaves an unseen window behind on it, and nobody there ever answers it. Every program that tells something to all windows then waits for it. So: out of the row right after drawing.
    static class Hush
    {
        delegate bool Each(IntPtr h, IntPtr l); [DllImport("user32.dll")] static extern bool EnumThreadWindows(uint t, Each e, IntPtr l); [DllImport("user32.dll")] static extern bool EnumWindows(Each e, IntPtr l); [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId(); [DllImport("user32.dll")] static extern IntPtr SetParent(IntPtr h, IntPtr p); [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h); [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint p); [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint t, out IntPtr r); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        internal static string Name(IntPtr h) { var s = new StringBuilder(60); GetWindowText(h, s, 60); return s.ToString(); }
        static List<IntPtr> Of(uint thread) { var l = new List<IntPtr>(); EnumThreadWindows(thread, (h, x) => { l.Add(h); return true; }, IntPtr.Zero); return l; }
        // After drawing. On a thread that listens to its windows there is nothing to do.
        public static void Here() { if (Thread.CurrentThread.IsThreadPoolThread) Now(); }
        internal static void Now() { foreach (IntPtr h in Of(GetCurrentThreadId())) if (Name(h) == "MediaContextNotificationWindow") SetParent(h, new IntPtr(-3)); else if (N.Class(h) == "IME") DestroyWindow(h); }
        // Windows of this program that do not answer.
        internal static int Deaf(uint pid) { var seen = new HashSet<uint>(); int n = 0; EnumWindows((h, x) => { uint p, t = GetWindowThreadProcessId(h, out p); if (p != pid || !seen.Add(t)) return true; IntPtr r; if (SendMessageTimeout(h, 0, IntPtr.Zero, IntPtr.Zero, 0, 120, out r) == IntPtr.Zero) n++; return true; }, IntPtr.Zero); return n; }
        public static void Report() { if (App.Preview) return; System.Threading.Tasks.Task.Run(delegate { try { int n = Deaf((uint)System.Diagnostics.Process.GetCurrentProcess().Id); Log.Write("windows that do not answer: " + n); } catch (Exception e) { Log.Write("windows that do not answer: " + e.Message); } }); }
        public static void Checks(Dictionary<string, Action> all)
        {
            all["hush-check"] = delegate
            {
                uint id = 0; var drawn = new ManualResetEvent(false); var end = new ManualResetEvent(false); Exception bad = null; Func<bool, int> run = hush =>
                {
                    drawn.Reset(); end.Reset(); ThreadPool.UnsafeQueueUserWorkItem(delegate { try { id = GetCurrentThreadId(); var v = new System.Windows.Media.DrawingVisual(); using (var c = v.RenderOpen()) c.DrawRectangle(System.Windows.Media.Brushes.Red, null, new System.Windows.Rect(0, 0, 9, 9)); var b = new System.Windows.Media.Imaging.RenderTargetBitmap(9, 9, 96, 96, System.Windows.Media.PixelFormats.Pbgra32); b.Render(v); if (hush) { Here(); b.Render(v); } } catch (Exception e) { bad = e; } drawn.Set(); end.WaitOne(); if (hush) Here(); }, null); drawn.WaitOne(8000); int n = Of(id).Count; end.Set(); Thread.Sleep(100); return n;
                };
                int plain = run(false), quiet = run(true); string t = "left behind without: " + plain + ", with: " + quiet + (bad == null ? "" : " " + bad); System.IO.File.WriteAllText(System.IO.Path.Combine(App.outDir, "hush-check.txt"), t + "\r\n" + (plain > 0 && quiet == 0 && bad == null ? "ALL PASSED" : "FAILED"));
            };
        }
    }

    // What you type stays where you type it. When a notification takes the keyboard without a click of yours, it goes straight back, and the log says who it was.
    static class KeepTyping
    {
        static DispatcherTimer t; static int until; static IntPtr mine; static bool told;
        internal static bool Wrong(IntPtr front, ICollection<IntPtr> popups, bool ours, string title) { return front != IntPtr.Zero && (popups.Contains(front) || ours && title == "Halo notification"); }
        public static void Guard()
        {
            if (App.Preview || App.Tiler == null) return; until = Environment.TickCount + 2500; mine = App.Tiler.Active; if (t == null) { t = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(50) }; t.Tick += delegate { Look(); }; } t.Start(); Look();
        }
        static void Look()
        {
            if (unchecked(Environment.TickCount - until) > 0 || App.Leaving) { t.Stop(); return; } if ((N.GetAsyncKeyState(1) & 0x8001) != 0 || (N.GetAsyncKeyState(2) & 0x8001) != 0) { t.Stop(); return; }   // your own click
            IntPtr f = N.GetForegroundWindow(); if (f == mine) return; bool ours = DockSure.Ours(f); if (!Wrong(f, new List<IntPtr>(WindowsPopup.Find()), ours, ours ? "Halo notification" == Title(f) ? "Halo notification" : "" : "")) return; if (!N.IsWindow(mine)) return; if (!told) { told = true; Log.Write("a notification took the keyboard (" + N.Class(f) + "), given back"); } N.Focus(mine);
        }
        static string Title(IntPtr h) { return Hush.Name(h); }
        public static void Checks(Dictionary<string, Action> all) { all["typing-check"] = delegate { var p = new List<IntPtr> { new IntPtr(7) }; bool ok = Wrong(new IntPtr(7), p, false, "") && !Wrong(new IntPtr(8), p, false, "") && Wrong(new IntPtr(9), p, true, "Halo notification") && !Wrong(new IntPtr(9), p, true, "") && !Wrong(IntPtr.Zero, p, false, ""); System.IO.File.WriteAllText(System.IO.Path.Combine(App.outDir, "typing-check.txt"), ok ? "ALL PASSED" : "FAILED"); }; }
    }
}

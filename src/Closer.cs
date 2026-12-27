using System; using System.Collections.Generic; using System.Diagnostics; using System.Linq; using System.Runtime.InteropServices; using System.Threading; using System.Threading.Tasks; using System.Windows.Threading;
namespace Halo
{
    // Closing a window from the dock. First the request that the cross of the window itself sends; when nothing happens, the plainer one. A window that asks something (save this?) comes forward.
    static class Closer
    {
        [DllImport("user32.dll", SetLastError = true)] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l); [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr h);
        static bool Up(IntPtr h) { return N.IsWindow(h) && N.IsWindowVisible(h) && !N.Cloaked(h); }
        static IntPtr Question(IntPtr h) { IntPtr q = N.GetWindow(h, 6); return !IsWindowEnabled(h) && q != IntPtr.Zero && q != h && N.IsWindowVisible(q) ? q : IntPtr.Zero; }
        static void Say(string title, string text) { Toast.Own(new Note { App = "Halo", Title = title, Text = text, At = DateTime.Now }); }
        public static void Close(Win w)   // UI thread
        {
            if (w == null || !N.IsWindow(w.H)) return; IntPtr h = w.H; string name = Bar.Name(w); if (Question(h) != IntPtr.Zero) { Front(w, h); return; }
            bool sent = PostMessage(h, 0x112, new IntPtr(0xF060), IntPtr.Zero); int e = sent ? 0 : Marshal.GetLastWin32Error(); Log.Write("close " + w.Exe + ": " + (sent ? "asked" : "error " + e));
            if (!sent) { if (e == 5) Say(name + " runs as administrator", "Windows lets only you close it, in the window itself."); return; }
            Later(900, delegate
            {
                if (!Up(h)) return; if (Question(h) != IntPtr.Zero) { Front(w, h); return; } PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); Log.Write("close " + w.Exe + ": asked again");
                Later(1600, delegate { if (!Up(h)) return; Front(w, h); if (Question(h) == IntPtr.Zero) Say(name + " stays open", N.IsHungAppWindow(h) ? "It does not answer. Right-click it in the dock and choose Quit completely." : "It may be asking you something first."); });
            });
        }
        static void Front(Win w, IntPtr h) { Dock.Go(w); IntPtr q = Question(h); if (q != IntPtr.Zero) N.Focus(q); }
        static void Later(int ms, Action a) { var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += delegate { t.Stop(); try { a(); } catch (Exception e) { Log.Write("close: " + e.Message); } }; t.Start(); }

        // Many apps (Discord, Spotify, Steam) only hide beside the clock when their window closes. This ends the program itself: politely first, and what is left after three seconds is stopped.
        internal static bool Mine(string exe) { return !new[] { "explorer", "halo", "haloos", "applicationframehost", "dwm", "csrss", "winlogon", "svchost" }.Contains((exe ?? "").ToLowerInvariant()); }
        public static void Quit(List<Win> wins)
        {
            var l = wins.Where(w => N.IsWindow(w.H) && Mine(w.Exe)).ToList(); if (l.Count == 0) return; string name = Bar.Name(l[0]); int session = Process.GetCurrentProcess().SessionId; var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase); foreach (Win w in l) if (!string.IsNullOrEmpty(w.Path)) paths.Add(w.Path);
            foreach (Win w in l) PostMessage(w.H, 0x112, new IntPtr(0xF060), IntPtr.Zero);
            Later(3000, delegate
            {
                Win asks = l.FirstOrDefault(w => N.IsWindow(w.H) && Question(w.H) != IntPtr.Zero); if (asks != null) { Front(asks, asks.H); return; }   // unsaved work: the user answers, nothing is stopped
                Task.Run(delegate
                {
                    int left = 0; foreach (string p in paths) foreach (Process x in Process.GetProcessesByName(System.IO.Path.GetFileNameWithoutExtension(p))) using (x) try { string at, id; N.Process((uint)x.Id, out at, out id); if (x.SessionId != session || !string.Equals(at, p, StringComparison.OrdinalIgnoreCase)) continue; x.Kill(); } catch (Exception e) { left++; Log.Write("quit " + name + ": " + e.Message); }
                    if (left > 0) System.Windows.Application.Current.Dispatcher.BeginInvoke(new Action(delegate { Say(name + " is still running", "It runs as administrator, so Halo may not stop it."); }));
                });
            });
        }
    }
}

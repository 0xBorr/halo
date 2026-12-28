using System; using System.Diagnostics; using System.Runtime.InteropServices; using System.Threading; using System.Threading.Tasks; using System.Windows.Interop; using System.Windows.Threading;
namespace Halo
{
    // A mouse at 8000 Hz reports far more often than any screen draws. Halo looks at one report per 6 ms; the last one is never lost.
    static class Calm
    {
        [StructLayout(LayoutKind.Sequential)] struct PT { public int X, Y; } [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr h, ref PT p); [DllImport("user32.dll")] static extern IntPtr GetCapture();
        static long last; static bool owed; static IntPtr win, keys; static DispatcherTimer rest; internal static int Passed, Held;
        public static void Start() { rest = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(8) }; rest.Tick += delegate { rest.Stop(); Pay(); }; ComponentDispatcher.ThreadFilterMessage += Filter; }
        internal static bool Due(long now, ref long was) { if (was != 0 && now - was < Stopwatch.Frequency * 6 / 1000) return false; was = now; return true; }
        static void Filter(ref MSG m, ref bool done)
        {
            if (m.message == 0x2A3 || m.message >= 0x201 && m.message <= 0x20E) { owed = false; return; } if (done || m.message != 0x200) return;
            if (Due(Stopwatch.GetTimestamp(), ref last)) { owed = false; Passed++; return; } done = true; Held++; owed = true; win = m.hwnd; keys = m.wParam; if (!rest.IsEnabled) rest.Start();
        }
        static void Pay()
        {
            if (!owed) return; owed = false; POINT p; if (!N.GetCursorPos(out p) || N.WindowFromPoint(p) != win && GetCapture() != win) return; var c = new PT { X = p.X, Y = p.Y }; if (ScreenToClient(win, ref c)) N.PostMessage(win, 0x200, keys, new IntPtr((c.Y << 16) | (c.X & 0xFFFF)));
        }
    }

    // Keeps a window of another program unseen for a moment, so it can arrive with one motion instead of appearing twice. It always comes back by itself.
    static class Veil
    {
        const string Mark = "HaloVeil"; const long Layered = 0x80000;
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SetProp(IntPtr h, string s, IntPtr v); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetProp(IntPtr h, string s); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr RemoveProp(IntPtr h, string s);
        [DllImport("user32.dll")] static extern bool RedrawWindow(IntPtr h, IntPtr r, IntPtr g, uint f);
        // May wait for the other program, so never on the UI thread. False: this window does not allow it.
        public static bool On(IntPtr h, int longest)
        {
            if ((N.GetLong(h, -20).ToInt64() & Layered) != 0 || !SetProp(h, Mark, new IntPtr(1))) return false; N.Alpha(h, 0);
            if ((N.GetLong(h, -20).ToInt64() & Layered) == 0) { RemoveProp(h, Mark); return false; } Task.Delay(longest).ContinueWith(t => Off(h)); return true;
        }
        public static void Off(IntPtr h)
        {
            if (GetProp(h, Mark) == IntPtr.Zero) return; N.Alpha(h, 255); RemoveProp(h, Mark); N.SetLong(h, -20, new IntPtr(N.GetLong(h, -20).ToInt64() & ~Layered)); RedrawWindow(h, IntPtr.Zero, IntPtr.Zero, 0x1 | 0x4 | 0x80 | 0x400);
        }
    }

    // Spotify's DJ, started without Spotify coming to the front. Its page is opened behind a veil and its own play button is pressed (SpotifyTap).
    static class QuietDj
    {
        const string Page = "spotify:playlist:37i9dQZF1EYkqdzj48dyYq"; static int busy;
        internal static IntPtr Window() { IntPtr f = IntPtr.Zero; N.EnumWindows(delegate(IntPtr h, IntPtr l) { if ((N.IsWindowVisible(h) || N.IsIconic(h)) && N.Class(h) == "Chrome_WidgetWin_1" && SpotifyTap.Owner(h)) { f = h; return false; } return true; }, IntPtr.Zero); return f; }
        // From the button in the date panel: that stays open, also while Spotify pulls the focus towards itself.
        public static void Press(System.Windows.Controls.Border b)
        {
            if (App.Preview || Interlocked.Exchange(ref busy, 1) == 1) return; Flyout f = Flyout.Open; Func<bool> stay = f == null ? null : f.Stay; if (f != null) f.Stay = () => true; object tip = b.ToolTip; b.Opacity = 0.5; Dispatcher ui = Dispatcher.CurrentDispatcher;
            Task.Run(delegate
            {
                string why = "Spotify did not offer its DJ. It is for Premium, and not in every country"; bool guard = true; IntPtr w = IntPtr.Zero; try
                {
                    IntPtr front = N.GetForegroundWindow(); w = Window(); bool there = w != IntPtr.Zero, small = there && N.IsIconic(w), mine = there && front == w; int limit = there ? 7000 : 20000; if (there && !mine) Veil.On(w, limit + 2500);
                    Process.Start(new ProcessStartInfo(Page) { UseShellExecute = true }); var t = Stopwatch.StartNew(); long next = 700;
                    if (!mine) Task.Run(delegate { while (guard) { Thread.Sleep(25); IntPtr s = w; if (s == IntPtr.Zero || N.GetForegroundWindow() != s) continue; N.SetWindowPos(s, new IntPtr(1), 0, 0, 0, 0, N.NOSIZE | N.NOMOVE | N.NOACTIVATE | N.ASYNC); ui.BeginInvoke(new Action(delegate { if (N.IsWindow(front)) N.Focus(front); })); } });
                    while (t.ElapsedMilliseconds < limit)
                    {
                        Thread.Sleep(40); if (w == IntPtr.Zero) { w = Window(); if (w == IntPtr.Zero) continue; Veil.On(w, limit + 2500); next = t.ElapsedMilliseconds + 1500; }
                        if (t.ElapsedMilliseconds < next) continue; if (SpotifyTap.Dj(w)) { why = null; break; } next = t.ElapsedMilliseconds + 400;
                    }
                    if (!mine && w != IntPtr.Zero && (small || !there)) { N.ShowWindowAsync(w, 6); Thread.Sleep(250); }
                }
                catch (Exception e) { Log.Write("dj: " + e.GetType().Name); why = "Spotify is not installed, or it did not answer"; }
                guard = false; if (w != IntPtr.Zero) Veil.Off(w);
                ui.BeginInvoke(new Action(delegate { busy = 0; b.Opacity = 1; b.ToolTip = why ?? tip; if (f == null || Flyout.Open != f) return; f.Stay = stay; if (N.GetForegroundWindow() != f.H) { N.Focus(f.H); f.Activate(); } }));
            });
        }
    }
}

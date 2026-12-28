using System; using System.Collections.Generic; using System.Linq;
namespace Halo
{
    // Apps remember where they stood, also from when the bar or the dock was somewhere else. A window that would lie under one of them is put beside it.
    static class WinFit
    {
        // Where a window goes. The same when nothing is in its way, or when it is not only the strip that it crosses (it hangs off the screen, or over two screens).
        internal static RECT Fit(RECT f, RECT full, RECT work)
        {
            int l = f.L, t = f.T, w = f.W, h = f.H; const int slack = 12; if (work.W < 200 || work.H < 200 || f.R <= full.L || f.L >= full.R || f.B <= full.T || f.T >= full.B) return f;
            if (h > work.H && (work.T > full.T && t < work.T || work.B < full.B && f.B > work.B)) h = work.H; if (w > work.W && work.L > full.L && l < work.L) w = work.W;
            if (work.B < full.B && t + h > work.B && f.B <= full.B + slack) t = work.B - h; if (work.T > full.T && t < work.T && f.T >= full.T - slack) t = work.T;
            if (work.R < full.R && l + w > work.R && f.R <= full.R + slack) l = work.R - w; if (work.L > full.L && l < work.L && f.L >= full.L - slack) l = work.L; return new RECT(l, t, l + w, t + h);
        }
        // Puts one window right. Gives back the frame it will have.
        public static RECT One(IntPtr h)
        {
            RECT f = N.Frame(h); if (App.Preview || Config.Now.Tiling || h == IntPtr.Zero || !N.IsWindowVisible(h) && !N.Cloaked(h) || N.IsIconic(h) || N.IsZoomed(h) || N.IsHungAppWindow(h) || (N.GetLong(h, -16).ToInt64() & 0x00C00000) != 0x00C00000) return f; IntPtr at = N.MonitorFromWindow(h, 2); Mon m = N.Monitors().Find(x => x.Handle == at); if (m == null || f.W < 60 || f.H < 40) return f;
            RECT to = Fit(f, m.Full, m.Work); if (to.Same(f)) return f; if (f.W >= m.Full.W && f.H >= m.Full.H) return f; string path, id; N.Process(N.Pid(h), out path, out id); if (string.IsNullOrEmpty(path) || GameLine.IsGame(path)) return f;
            bool size = to.W != f.W || to.H != f.H; if (size && (N.GetLong(h, -16).ToInt64() & 0x00040000) == 0) { size = false; to = new RECT(to.L, to.T, to.L + f.W, to.T + f.H); }
            RECT r = N.Rect(h); N.SetWindowPos(h, IntPtr.Zero, r.L + to.L - f.L, r.T + to.T - f.T, r.W + to.W - f.W, r.H + to.H - f.H, N.NOZORDER | N.NOACTIVATE | N.ASYNC | (size ? 0u : (uint)N.NOSIZE)); return to;
        }
        public static void All() { if (App.Preview || App.Leaving || App.Tiler == null) return; foreach (Win w in App.Tiler.Wins.Where(x => !x.Parked && !x.Min).ToList()) try { One(w.H); } catch (Exception e) { Log.Write("place of a window: " + e.Message); } }
        internal static void Check(Action<string, bool> ok)
        {
            var full = new RECT(0, 0, 1920, 1080); Func<RECT, RECT, RECT, bool> to = (f, work, want) => Fit(f, full, work).Same(want);
            ok("place: under a bar at the top", to(new RECT(100, 0, 900, 600), new RECT(0, 38, 1920, 1080), new RECT(100, 38, 900, 638))); ok("place: behind a taskbar", to(new RECT(100, 500, 900, 1080), new RECT(0, 0, 1920, 1030), new RECT(100, 450, 900, 1030)));
            ok("place: behind a dock at the left", to(new RECT(0, 100, 700, 600), new RECT(70, 28, 1920, 1080), new RECT(70, 100, 770, 600))); ok("place: too tall", to(new RECT(100, 0, 900, 1080), new RECT(0, 38, 1920, 1080), new RECT(100, 38, 900, 1080)));
            ok("place: fine stays", to(new RECT(100, 100, 900, 700), new RECT(70, 38, 1920, 1030), new RECT(100, 100, 900, 700))); ok("place: pushed off the screen on purpose stays", to(new RECT(-400, 200, 300, 700), new RECT(70, 38, 1920, 1030), new RECT(-400, 200, 300, 700)));
        }
    }
}

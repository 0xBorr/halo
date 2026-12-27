using System; using System.Windows.Threading;
namespace Halo
{
    // The frame around the window in your hand: the same border as the selection box on the desktop. One border that follows the window; the window itself is already see-through, so nothing else has to be drawn.
    static class LiftBox
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint k, byte a, uint f);
        static IntPtr rim, of; static byte set; static bool going, shown; static double alpha, was; static RECT last, last2;
        public static void On(IntPtr h) { if (App.Preview || !Config.Now.Shell.DragLine) return; places = 0; worst = 0; begun = moved = Pulse.Seconds; of = h; alpha = 0; last = new RECT(); if (going) return; going = true; was = Pulse.Seconds; Pulse.Tick += Tick; }   // UI thread
        // How smoothly a real program followed the mouse, in the log: how often it stood somewhere new, and the longest time that it stayed behind while the mouse went on.
        static int places; static double worst, begun, moved; static POINT hand; static RECT stood;
        static void Follow(RECT r, double now) { POINT p; N.GetCursorPos(out p); bool went = p.X != hand.X || p.Y != hand.Y; hand = p; if (r.L != stood.L || r.T != stood.T) { stood = r; places++; moved = now; } else if (went) worst = Math.Max(worst, now - moved); else moved = now; }
        public static void Off()
        {
            double s = Pulse.Seconds - begun; if (of != IntPtr.Zero && s > 0.6 && places > 5) Log.Write("drag: " + N.Class(of) + ", " + (places / s).ToString("0") + " places a second, longest wait " + (worst * 1000).ToString("0") + " ms, see-through " + Config.Now.Shell.DragClear); of = IntPtr.Zero;
        }
        static void Tick(object s, EventArgs e)
        {
            double now = Pulse.Seconds, dt = Math.Min(0.05, now - was); was = now; bool on = of != IntPtr.Zero && N.IsWindow(of), still = Config.Now.AnimationMs == 0; alpha = still ? on ? 255 : 0 : Math.Max(0, Math.Min(255, alpha + dt * 255 / (on ? 0.09 : -0.14)));
            if (on)
            {
                if (rim == IntPtr.Zero) { rim = DropPreview.Make(true); if (rim == IntPtr.Zero) { Stop(); return; } }
                RECT r = N.Frame(of); if (r.W < 20 || r.H < 20) return; Follow(r, now); if (!shown) { DropPreview.Paint(rim, 0, 0); N.Attr(rim, 33, Themes.Corner); }
                if (!shown || !r.Same(last)) { last = r; bool same = shown && last2.W == r.W && last2.H == r.H; last2 = r; N.SetWindowPos(rim, new IntPtr(-1), r.L, r.T, r.W, r.H, N.NOACTIVATE | (same ? (uint)(N.NOZORDER | N.NOSIZE) : shown ? (uint)N.NOZORDER : 0x40u)); shown = true; }
            }
            byte v = (byte)alpha; if (v != set && rim != IntPtr.Zero) { set = v; SetLayeredWindowAttributes(rim, 0, v, 3); }   // only when it changes: every call makes Windows look at the whole pane again
            if (!on && alpha <= 0) Stop();
        }
        static void Stop() { Pulse.Tick -= Tick; going = false; if (shown) N.SetWindowPos(rim, IntPtr.Zero, 0, 0, 0, 0, N.NOSIZE | N.NOMOVE | N.NOZORDER | N.NOACTIVATE | 0x80); shown = false; }
    }
}

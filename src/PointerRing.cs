using System; using System.Collections.Generic; using System.Runtime.InteropServices; using System.Windows; using System.Windows.Interop; using System.Windows.Media; using System.Windows.Threading;
namespace Halo
{
    // Press Ctrl alone and Halo's ring closes in on the pointer. Windows has circles for this too, but they stay away over many windows; while Halo does it, those are off.
    static class PointerRing
    {
        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")] static extern bool Set(uint a, uint n, IntPtr v, uint f); [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")] static extern bool Get(uint a, uint n, out int v, uint f);
        // Pure: was it Ctrl and nothing else, pressed shortly?
        internal class Tap
        {
            bool held, alone; uint since; public bool Key(uint vk, bool down, uint time) { bool ctrl = vk == 0x11 || vk == 0xA2 || vk == 0xA3; if (!ctrl) { if (down) alone = false; return false; } if (down) { if (!held) { held = alone = true; since = time; } return false; } bool yes = held && alone && unchecked(time - since) < 420; held = alone = false; return yes; }
            public void Spoil() { alone = false; }
        }
        static readonly Tap tap = new Tap(); static Dispatcher ui; static volatile bool on; static Ring now;
        public static bool On { get { return Config.Now.Once.Find; } set { Config.Now.Once.Find = value; Apply(); } }
        public static void Begin() { if (App.Preview) return; ui = Dispatcher.CurrentDispatcher; OnceSet o = Config.Now.Once; if (!o.Own) { o.Own = true; if (o.Find) { o.Find = false; Config.Save(); } } Apply(); }   // only on when you switched it on yourself. For a short while Halo did that by itself, for who had the circles of Windows: that is undone once
        static void Apply() { on = Config.Now.Once.Find; if (!App.Preview) Set(0x101D, 0, IntPtr.Zero, 3); }
        // From the thread that hears the keys: as little as possible.
        public static void Key(uint vk, bool down, uint time) { if (!on) return; if (tap.Key(vk, down, time) && ui != null) ui.BeginInvoke(DispatcherPriority.Input, new Action(Show)); }
        public static void Press() { if (on) tap.Spoil(); }
        public static void Show() { try { if (App.Preview || App.Leaving) return; if (now != null) now.Close(); now = new Ring(); now.Go(); } catch (Exception e) { Log.Write("pointer ring: " + e.Message); } }

        // One small window that goes along with the pointer and is gone after a second.
        class Ring : Window
        {
            const double Size = 300; readonly Art art = new Art(); IntPtr h; long from; int px;
            public Ring() { WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; ShowActivated = false; Topmost = true; IsHitTestVisible = false; Focusable = false; Title = "Halo pointer ring"; Left = Top = -32000; Width = Height = Size; Content = art; }
            public void Go()
            {
                h = new WindowInteropHelper(this).EnsureHandle(); N.SetLong(h, -20, new IntPtr(N.GetLong(h, -20).ToInt64() | 0x20 | 0x80 | 0x8000000)); POINT p; N.GetCursorPos(out p); IntPtr m = N.MonitorFromPoint(p, 2); Mon on = App.Tiler.Mons.Find(x => x.Handle == m) ?? App.Tiler.Mons[0]; px = (int)Math.Round(Size * on.Scale); Put(); Show(); Put(); from = System.Diagnostics.Stopwatch.GetTimestamp(); CompositionTarget.Rendering += Beat; Closed += delegate { CompositionTarget.Rendering -= Beat; if (now == this) now = null; };
            }
            void Put() { POINT p; N.GetCursorPos(out p); N.SetWindowPos(h, new IntPtr(-1), p.X - px / 2, p.Y - px / 2, px, px, N.NOACTIVATE); }
            void Beat(object s, EventArgs e) { double t = (System.Diagnostics.Stopwatch.GetTimestamp() - from) / (double)System.Diagnostics.Stopwatch.Frequency / 0.95; if (t >= 1) { Close(); return; } Put(); art.At = t; art.InvalidateVisual(); }
        }
        internal class Art : FrameworkElement
        {
            public double At;
            protected override void OnRender(DrawingContext d)
            {
                double w = ActualWidth, c = w / 2, u = 1 - Math.Pow(1 - Math.Min(1, At / 0.62), 3), r = c * 0.92 + (22 - c * 0.92) * u, a = Math.Min(1, At / 0.12) * (1 - Math.Max(0, (At - 0.72) / 0.28)); Color k = Ui.Accent; var o = new Point(c, c);
                foreach (double g in new[] { 14.0, 8.0, 4.0 }) d.DrawEllipse(null, new Pen(Ui.B((byte)(26 * a), k.R, k.G, k.B), g), o, r, r); d.DrawEllipse(null, new Pen(Ui.B((byte)(90 * a), 0, 0, 0), 4.4), o, r, r); d.DrawEllipse(null, new Pen(Ui.B((byte)(255 * a), k.R, k.G, k.B), 2.6), o, r, r);
                double f = -0.9 + At * 4.2; var q = new Point(c + r * Math.Cos(f), c + r * Math.Sin(f)); d.DrawEllipse(Ui.B((byte)(70 * a), 255, 255, 255), null, q, 9, 9); d.DrawEllipse(Ui.B((byte)(255 * a), 255, 255, 255), null, q, 4, 4);
            }
        }
        public static void Checks(Dictionary<string, Action> all)
        {
            all["ring-check"] = delegate
            {
                var t = new Tap(); bool ok = !t.Key(0xA2, true, 0) && t.Key(0xA2, false, 100); t.Key(0xA2, true, 0); t.Key(0x43, true, 20); ok &= !t.Key(0xA2, false, 100); t.Key(0xA2, true, 0); ok &= !t.Key(0xA2, false, 900); t.Key(0xA2, true, 0); t.Key(0xA2, true, 300); ok &= t.Key(0xA2, false, 400); t.Key(0xA2, true, 0); t.Spoil(); ok &= !t.Key(0xA2, false, 90); t.Key(0x10, true, 0); ok &= !t.Key(0x10, false, 20);
                System.IO.File.WriteAllText(System.IO.Path.Combine(App.outDir, "ring-check.txt"), ok ? "ALL PASSED" : "FAILED"); int i = 0; foreach (double at in new[] { 0.1, 0.3, 0.55, 0.85 }) App.Shoot(new Art { At = at, Width = 300, Height = 300 }, 300, 300, "ring-" + i++);
            };
        }
    }
}

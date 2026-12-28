using System; using System.Threading; using System.Windows; using System.Windows.Threading;
namespace Halo
{
    // The box you pull over the desktop, in Halo's colours, also when its icons are shown. Windows itself draws the pane, so following the mouse costs next to nothing.
    // The mouse hook only reports the press and the release (Press, Release); the box follows on the UI thread. The click still reaches the desktop.
    static class DeskBox
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint k, byte a, uint f);
        const double Fill = 0.2;   // 20% colour, 80% see-through. Two panes: tint is the colour, h only the border (its black middle is cut out)
        static IntPtr tint;
        const int Least = 5; static IntPtr h; static POINT from; static RECT last; static double alpha, was; static bool shown, going; static volatile bool held, eaten; static int turn;
        public static bool Eaten { get { return eaten; } }   // the press was kept from Windows, so its release is too
        internal static Func<POINT> Where = Pointer; internal static Func<bool> Down = Pressed;
        static POINT Pointer() { POINT p; N.GetCursorPos(out p); return p; }
        static bool Pressed() { return ((N.GetAsyncKeyState(1) | N.GetAsyncKeyState(2)) & 0x8000) != 0; }   // either button: they can be swapped
        public static void Press(POINT p, bool among) { int t = Interlocked.Increment(ref turn); held = true; eaten = among; Application a = Application.Current; if (a != null) a.Dispatcher.BeginInvoke(DispatcherPriority.Send, new Action(delegate { if (t == turn && held) { Begin(p); if (among) { icons = true; DeskIcons.Bare(p); } } })); }
        public static void Release() { held = eaten = false; }
        static bool icons;   // between the icons: Halo chooses them itself
        internal static void Begin(POINT p) { Gone(); icons = false; from = p; held = true; going = true; was = Pulse.Seconds; Pulse.Tick += Tick; }
        internal static RECT Box(POINT a, POINT b) { return new RECT(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y)); }
        static void Tick(object s, EventArgs e)
        {
            double now = Pulse.Seconds, dt = Math.Min(0.05, now - was); was = now; bool still = Config.Now.AnimationMs == 0;
            if (held && (!eaten && !Down() || (N.GetAsyncKeyState(0x1B) & 0x8000) != 0)) { if (icons) DeskIcons.Choose(new RECT()); held = false; }   // a release that got lost, or Escape: nothing is chosen
            if (held)
            {
                RECT r = Box(from, Where()); if (!shown) { if (r.W < Least && r.H < Least) return; if (h == IntPtr.Zero) { tint = DropPreview.Make(true); h = DropPreview.Make(true); } if (h == IntPtr.Zero || tint == IntPtr.Zero) { Gone(); return; } DropPreview.Paint(h, 0, 0); DropPreview.Paint(tint, 255, 1); N.Attr(tint, 34, unchecked((int)0xFFFFFFFE)); N.Attr(tint, 2, 1); shown = true; alpha = 0; last = new RECT(); }
                alpha = still ? 255 : Math.Min(255, alpha + dt * 255 / 0.05); Put(r); return;
            }
            if (!shown) { Gone(); return; } alpha -= dt * 255 / 0.17; if (still || alpha <= 0) { Gone(); return; } Fade();
        }
        static void Fade() { SetLayeredWindowAttributes(h, 0, (byte)alpha, 3); DropPreview.Layer(tint, (byte)Math.Round(alpha * Fill)); }
        static void Put(RECT r)
        {
            Fade(); if (r.Same(last)) return; if (icons) DeskIcons.Choose(r); bool first = last.W == 0 && last.H == 0; last = r; N.SetWindowPos(tint, new IntPtr(-1), r.L, r.T, Math.Max(1, r.W), Math.Max(1, r.H), N.NOACTIVATE | (first ? 0x40u : (uint)N.NOZORDER)); N.SetWindowPos(h, new IntPtr(-1), r.L, r.T, Math.Max(1, r.W), Math.Max(1, r.H), N.NOACTIVATE | (first ? 0x40u : (uint)N.NOZORDER));
        }
        static void Gone() { if (going) Pulse.Tick -= Tick; going = false; held = false; if (shown) { alpha = 0; Fade(); foreach (IntPtr x in new[] { h, tint }) N.SetWindowPos(x, IntPtr.Zero, 0, 0, 0, 0, N.NOSIZE | N.NOMOVE | N.NOZORDER | N.NOACTIVATE | 0x80); } shown = false; }
        // How see-through is it really? Laid over a small white and a small black square, and read back from the screen.
        public static void Look()
        {
            var o = new System.Text.StringBuilder(); int y = (int)SystemParameters.PrimaryScreenHeight - 190; var w = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false, Topmost = true, Left = 20, Top = y, Width = 240, Height = 120 }; var g = new System.Windows.Controls.Grid(); g.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition()); g.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition()); for (int i = 0; i < 2; i++) { var b = new System.Windows.Controls.Border { Background = i == 0 ? System.Windows.Media.Brushes.White : System.Windows.Media.Brushes.Black }; System.Windows.Controls.Grid.SetColumn(b, i); g.Children.Add(b); } w.Content = g; w.Show();
            Action<int> run = ms => { var t = System.Diagnostics.Stopwatch.StartNew(); while (t.ElapsedMilliseconds < ms) { Dispatcher.CurrentDispatcher.Invoke(new Action(delegate { }), DispatcherPriority.Background); Thread.Sleep(2); } }; run(250);
            foreach (uint f in new uint[] { 1 }) { POINT at = new POINT { X = 40, Y = y + 20 }; Where = () => at; Down = () => true; Begin(at); at.X += 200; at.Y += 80; run(300); using (var b = new System.Drawing.Bitmap(240, 120)) { using (var q = System.Drawing.Graphics.FromImage(b)) q.CopyFromScreen(20, y, 0, 0, b.Size); b.Save(System.IO.Path.Combine(App.outDir, "box-" + f + ".png")); var p1 = b.GetPixel(70, 60); var p2 = b.GetPixel(170, 60); var e = b.GetPixel(20, 60); o.AppendLine(f + ": white " + p1 + ", black " + p2 + ", edge " + e + ", see-through " + ((p1.R - p2.R + p1.G - p2.G + p1.B - p2.B) / 7.65).ToString("0") + "%"); } Release(); run(250); }
            w.Close(); System.IO.File.WriteAllText(System.IO.Path.Combine(App.outDir, "box.txt"), o.ToString());
        }
        internal static void Check(Action<string, bool> ok)
        {
            POINT at = new POINT { X = -20000, Y = -20000 }; bool down = true; Where = () => at; Down = () => down; Action<int> run = ms => { var w = System.Diagnostics.Stopwatch.StartNew(); while (w.ElapsedMilliseconds < ms) { Dispatcher.CurrentDispatcher.Invoke(new Action(delegate { }), DispatcherPriority.Background); Thread.Sleep(2); } };
            try
            {
                Begin(at); run(80); ok("box: a plain click shows nothing", !shown); at.X += 300; at.Y += 200; run(200); RECT r = N.Rect(h); ok("box: follows the mouse", shown && N.IsWindowVisible(h) && r.Same(new RECT(-20000, -20000, -19700, -19800)));
                at.X = -20400; at.Y = -20050; run(80); ok("box: also up and to the left", N.Rect(h).Same(new RECT(-20400, -20050, -20000, -20000))); Release(); run(350); ok("box: gone after letting go", !shown && !going && !N.IsWindowVisible(h));
                Begin(at); at.X += 90; run(60); down = false; run(350); ok("box: gone when the release got lost", !going && !N.IsWindowVisible(h));
            }
            finally { Gone(); Where = Pointer; Down = Pressed; }
        }
    }
}

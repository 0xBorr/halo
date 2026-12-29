using System; using System.Collections.Generic; using System.Runtime.InteropServices; using System.Threading; using System.Threading.Tasks; using System.Windows; using System.Windows.Interop; using System.Windows.Media;
namespace Halo
{
    // Round corners on every PC. Windows 11 rounds windows itself. Windows 10 does not, and neither does Windows 11 over remote desktop, in some virtual machines and with a plain display driver:
    // there the glass stayed a square behind Halo's round line. On such a PC Halo paints the pane itself, with soft corners and without glass, and asks for no line around windows, because Windows would draw that square.
    static class Round
    {
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int n); [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h); [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc); [DllImport("gdi32.dll")] static extern uint GetPixel(IntPtr dc, int x, int y); [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int l, int t, int r, int b);
        [StructLayout(LayoutKind.Sequential)] struct BLUR { public int Flags; [MarshalAs(UnmanagedType.Bool)] public bool On; public IntPtr Rgn; [MarshalAs(UnmanagedType.Bool)] public bool Max; } [DllImport("dwmapi.dll")] static extern int DwmEnableBlurBehindWindow(IntPtr h, ref BLUR b);
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct CARD { public int cb; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Text; public int Flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key; }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevices(string dev, uint n, ref CARD d, uint f);
        const int Eleven = 22000; static readonly int build = Environment.OSVersion.Version.Build; static int state;   // 0 unknown, 1 Windows rounds, 2 Halo does

        // Pure, so it can be tested. seen: what was found on this PC before; now: this PC.
        internal static bool Judge(int build, bool remote, string mode, string seen, string now) { if (build < Eleven) return false; if (mode == "windows") return true; if (mode == "halo") return false; return !remote && seen != now + "|square"; }
        public static bool Works { get { if (state == 0) state = App.Preview || Judge(build, GetSystemMetrics(0x1000) != 0, Config.Now.Shell.Round, Config.Now.Shell.RoundSeen, Me()) ? 1 : 2; return state == 1; } }
        public static bool Lines { get { return build >= Eleven; } }   // Windows 10 has no colour for the edge of a window at all
        public static void Again() { state = 0; }
        static string Me() { try { for (uint i = 0; i < 8; i++) { var c = new CARD { cb = Marshal.SizeOf(typeof(CARD)) }; if (!EnumDisplayDevices(null, i, ref c, 0)) break; if ((c.Flags & 4) != 0) return build + " " + c.Text; } } catch (Exception e) { Log.Write("corners: " + e.Message); } return build + " ?"; }

        // ---- painting the pane ourselves
        static readonly Dictionary<IntPtr, int> asked = new Dictionary<IntPtr, int>();   // the corners each window asked Windows for: 1 square, 2 round, 3 a little
        public static void Asked(IntPtr h, int v) { if (state == 1 || Works) return; lock (asked) { if (asked.Count > 80) foreach (IntPtr k in new List<IntPtr>(asked.Keys)) if (!N.IsWindow(k)) asked.Remove(k); asked[h] = v; } }
        class Pane { public Window W; public uint Col; public double R = -1; public RectangleGeometry Shape; public DrawingBrush Brush; }
        static readonly DependencyProperty PaneProperty = DependencyProperty.RegisterAttached("Pane", typeof(object), typeof(Round), new PropertyMetadata(null));
        // True: this window has its round pane, no glass is needed. Always on the thread of the window.
        public static bool Take(IntPtr h, uint abgr)
        {
            if (state == 1 || Works) return false; int want; lock (asked) if (!asked.TryGetValue(h, out want)) return false; if (want != 2 && want != 3) { Drop(h); return false; }
            try
            {
                Window w = Of(h); if (w == null || w.AllowsTransparency) return false; var p = w.GetValue(PaneProperty) as Pane;
                if (p == null)
                {
                    p = new Pane { W = w, Shape = new RectangleGeometry() }; w.SetValue(PaneProperty, p); HwndSource s = HwndSource.FromHwnd(h); if (s != null && s.CompositionTarget != null) s.CompositionTarget.BackgroundColor = Colors.Transparent; IntPtr none = CreateRectRgn(0, 0, -1, -1); var b = new BLUR { Flags = 3, On = true, Rgn = none }; DwmEnableBlurBehindWindow(h, ref b); N.DeleteObject(none);   // every pixel keeps its own see-through-ness
                    N.Accent(h, 0, 0); if (Lines) N.Attr(h, 34, -2); Pane me = p; w.SizeChanged += delegate { if (me.R >= 0) Fit(me, h); };
                }
                uint c = abgr & 0xFFFFFF; double r = want == 3 ? 4 : 8; if (p.Brush == null || p.Col != c) { p.Col = c; var ink = new SolidColorBrush(Color.FromArgb(250, (byte)c, (byte)(c >> 8), (byte)(c >> 16))); ink.Freeze(); p.Brush = new DrawingBrush(new GeometryDrawing(ink, null, p.Shape)) { Stretch = Stretch.None, TileMode = TileMode.None, ViewboxUnits = BrushMappingMode.Absolute, ViewportUnits = BrushMappingMode.Absolute }; w.Background = p.Brush; p.R = -1; }
                if (p.R != r) { p.R = r; Fit(p, h); } return true;
            }
            catch (Exception e) { Log.Write("corners: " + e.Message); return false; }
        }
        static void Fit(Pane p, IntPtr h) { double w = p.W.ActualWidth, t = p.W.ActualHeight; if (w < 1 || t < 1) return; var all = new Rect(0, 0, w, t); p.Shape.Rect = all; p.Shape.RadiusX = p.Shape.RadiusY = N.IsZoomed(h) ? 0 : p.R; p.Brush.Viewbox = p.Brush.Viewport = all; }
        static void Drop(IntPtr h) { Window w = Of(h); var p = w == null ? null : w.GetValue(PaneProperty) as Pane; if (p == null) return; w.ClearValue(PaneProperty); p.R = -1; w.Background = Brushes.Transparent; }   // the theme with square corners: glass again
        internal static Window Of(IntPtr h)
        {
            HwndSource s = HwndSource.FromHwnd(h); if (s == null || !s.CheckAccess()) return null; var w = s.RootVisual as Window; if (w != null) return w; Application a = Application.Current; if (a == null || !a.CheckAccess()) return null;   // while a window is being made it is not the root yet
            foreach (Window x in a.Windows) if (new WindowInteropHelper(x).Handle == h) return x; return null;
        }

        // ---- looking whether Windows 11 really does it: a small, almost clear pane in the corner of the screen. Its middle colours what lies behind it; with round corners its outermost pixel does not.
        internal static int Look(uint corner0, uint corner1, uint mid0, uint mid1) { int m = Far(mid0, mid1); if (m < 12) return 0; return Far(corner0, corner1) * 10 >= m * 6 ? 2 : 1; }   // 0 no idea, 1 round, 2 square
        static int Far(uint a, uint b) { int d = 0; for (int s = 0; s < 24; s += 8) d = Math.Max(d, Math.Abs((int)(a >> s & 255) - (int)(b >> s & 255))); return d; }
        internal static bool Square(int[] seen) { foreach (int x in seen) if (x != 2) return false; return seen.Length > 2; }   // only when it was square every time
        public static void Begin()   // UI thread, once per PC and graphics card
        {
            try
            {
                if (App.Preview || build < Eleven || Config.Now.Shell.Round != "auto" || GetSystemMetrics(0x1000) != 0) return; string me = Me(); if ((Config.Now.Shell.RoundSeen ?? "").StartsWith(me + "|")) return; if (App.Tiler.FullscreenOn(App.Tiler.Mons[0])) return;
                IntPtr h = DropPreview.Make(true); if (h == IntPtr.Zero) return; N.Attr(h, 34, -2); N.Attr(h, 3, 1); Mon m = App.Tiler.Mons[0]; int side = 40, x = m.Full.R - side - 2, y = m.Full.T + m.Full.H / 2; var ui = Application.Current.Dispatcher;
                Task.Run(delegate
                {
                    var seen = new int[3]; try
                    {
                        for (int i = 0; i < 3; i++)
                        {
                            uint c0, m0, c1, m1; Read(x, y, side, out c0, out m0); bool dark = ((m0 & 255) + (m0 >> 8 & 255) + (m0 >> 16 & 255)) < 380; N.Accent(h, 2, dark ? 0x50FFFFFFu : 0x50000000u); DropPreview.Layer(h, 255); N.SetWindowPos(h, new IntPtr(-1), x, y, side, side, N.NOACTIVATE | 0x40); Thread.Sleep(90);
                            Read(x, y, side, out c1, out m1); N.SetWindowPos(h, IntPtr.Zero, 0, 0, 0, 0, N.NOSIZE | N.NOMOVE | N.NOZORDER | N.NOACTIVATE | 0x80); Thread.Sleep(110); seen[i] = Look(c0, c1, m0, m1);
                        }
                    }
                    catch (Exception e) { Log.Write("corners: " + e.Message); }
                    ui.BeginInvoke(new Action(delegate { N.PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); bool bad = Square(seen); if (!bad && Array.IndexOf(seen, 1) < 0) return; Config.Now.Shell.RoundSeen = me + (bad ? "|square" : "|round"); Config.Save(); Log.Write("corners: Windows draws them " + (bad ? "square, Halo takes over" : "round")); if (bad) Redo(); }));
                });
            }
            catch (Exception e) { Log.Write("corners: " + e.Message); }
        }
        static void Redo()   // everything on screen changes over at once
        {
            Again(); Themes.Paint(true); foreach (Window w in Application.Current.Windows)
            {
                var g = w as GlassWindow; IntPtr h = g != null ? g.H : new WindowInteropHelper(w).Handle; if (h == IntPtr.Zero || w.AllowsTransparency || g != null && g.Radius != 8) continue; if (Works) { if (!(w.GetValue(PaneProperty) is Pane)) continue; Drop(h); if (Lines) N.Attr(h, 34, -1); }
                N.Attr(h, 33, Themes.Corner); N.GlassRaw(h, Themes.Shade(0xD21C1614));
            }
            if (App.Tiler != null) App.Tiler.Lines(false);
        }
        static void Read(int x, int y, int side, out uint corner, out uint mid) { IntPtr dc = GetDC(IntPtr.Zero); try { corner = GetPixel(dc, x, y); mid = GetPixel(dc, x + side / 2, y + side / 2); } finally { ReleaseDC(IntPtr.Zero, dc); } }

        // Settings: a row for whoever sees it go wrong.
        public static SetLine Row(SetPage p)
        {
            string[] ids = { "auto", "windows", "halo" }; ShellSet s = Config.Now.Shell; return new SetLine("\uE8A4", "Who draws the round corners", "Automatic is right on almost every PC. Choose Halo when you see square corners behind the round ones", new SetPick(new[] { "Automatic", "Windows", "Halo" }, Math.Max(0, Array.IndexOf(ids, s.Round)), n => { s.Round = ids[n]; p.View.Save(); if (!App.Preview) Redo(); else Again(); }));
        }
    }
}

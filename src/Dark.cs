using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Imaging; using System.Runtime.InteropServices;
namespace Halo
{
    // The very first thing after signing in: every screen dark at once, before the graphics card is ready for the ring. Nothing of the old desktop is seen or clicked.
    sealed class Dark : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] struct PT { public int X, Y; } [StructLayout(LayoutKind.Sequential)] struct BLEND { public byte Op, Flags, Alpha, Format; }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateWindowEx(int ex, string c, string n, int s, int x, int y, int w, int h, IntPtr p, IntPtr m, IntPtr i, IntPtr l); [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dc, ref PT at, ref PT size, IntPtr src, ref PT from, uint key, ref BLEND b, uint f); [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr d); [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr d); [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr d, IntPtr o); [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
        readonly List<IntPtr> all = new List<IntPtr>();
        public Dark()
        {
            try
            {
                foreach (var m in HaloGlow.Pane.Screens())
                {
                    Rectangle r = m.At; IntPtr h = CreateWindowEx(0x8 | 0x80 | 0x80000 | 0x08000000, "Static", "Halo", unchecked((int)0x80000000), r.X, r.Y, r.Width, r.Height, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero); if (h == IntPtr.Zero) continue; all.Add(h);
                    float s = Math.Max(1, Math.Min(r.Width / 1920f, r.Height / 1080f)); using (var b = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppPArgb))
                    {
                        using (var g = Graphics.FromImage(b)) { g.Clear(Color.FromArgb(255, 1, 1, 3)); if (m.Primary) using (var p = new System.Drawing.Drawing2D.GraphicsPath()) { float cx = r.Width / 2f, cy = r.Height > r.Width ? r.Height * .335f : r.Height * .467f, q = 26 * s; p.AddEllipse(cx - q, cy - q, 2 * q, 2 * q); using (var glow = new System.Drawing.Drawing2D.PathGradientBrush(p) { CenterPoint = new PointF(cx, cy), CenterColor = Color.FromArgb(150, 214, 226, 255), SurroundColors = new[] { Color.FromArgb(0, 214, 226, 255) } }) { glow.SetSigmaBellShape(.25f); g.FillPath(glow, p); } } }   // the point of light that the ring springs from
                        IntPtr bm = b.GetHbitmap(Color.FromArgb(0)), dc = CreateCompatibleDC(IntPtr.Zero), old = SelectObject(dc, bm); var at = new PT { X = r.X, Y = r.Y }; var size = new PT { X = r.Width, Y = r.Height }; var from = new PT(); var bl = new BLEND { Alpha = 255, Format = 1 }; UpdateLayeredWindow(h, IntPtr.Zero, ref at, ref size, dc, ref from, 0, ref bl, 2); SelectObject(dc, old); DeleteObject(bm); DeleteDC(dc);
                    }
                    N.SetWindowPos(h, new IntPtr(-1), 0, 0, 0, 0, 0x53);
                }
            }
            catch (Exception e) { Log.Write("loading, dark: " + e.Message); }
        }
        public void Dispose() { foreach (IntPtr h in all) DestroyWindow(h); all.Clear(); }
    }
}

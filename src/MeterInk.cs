using System;
using System.Runtime.InteropServices;
using System.Windows.Media;

namespace Halo
{
    // Where the bars stand on the screen while the pill is at rest.
    class Spot { public IntPtr Bar; public int X, Y; public double Scale; public Color A, B; }

    // The dancing bars as a stamp of a few hundred pixels right above Halo's bar. WPF would present the whole bar again for every step, which costs
    // about five times as much. Lives on the meter's own thread; clicks go through it.
    class MeterInk : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] struct SIZE { public int W, H; }
        [StructLayout(LayoutKind.Sequential)] struct BLEND { public byte Op, Flags, Alpha, Format; }
        [StructLayout(LayoutKind.Sequential)] struct INFO { public int Size, W, H; public short Planes, Bits; public int Comp, Img, Xp, Yp, Used, Imp, Pal; }
        [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr H; public uint M; public IntPtr W, L; public uint T; public POINT P; }
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateWindowEx(uint ex, string cls, string name, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr p);
        [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dc, ref POINT at, ref SIZE size, IntPtr src, ref POINT from, int key, ref BLEND b, int flags);
        [DllImport("user32.dll")] static extern bool PeekMessage(out MSG m, IntPtr h, uint a, uint b, uint remove);
        [DllImport("user32.dll")] static extern IntPtr DispatchMessage(ref MSG m);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr d);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr d);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr d, IntPtr o);
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref INFO i, uint use, out IntPtr bits, IntPtr s, uint off);

        IntPtr h, dc, bmp, old, bits; int w, t; int[] px; Spot at; int age; bool shown;
        public bool Shown { get { return shown; } }
        public static int Wide(double s) { return (int)Math.Ceiling((Beats.Pitch * (Dance.N - 1) + Beats.Wide) * s) + 1; }
        public static int Tall(double s) { return (int)Math.Ceiling(Beats.High * s) + 1; }

        // Five rounded bars with soft edges, premultiplied.
        public static void Paint(int[] px, int w, int t, Spot s, int[] steps)
        {
            Array.Clear(px, 0, px.Length); double r = Beats.Wide * s.Scale / 2;
            for (int i = 0; i < Dance.N; i++)
            {
                double f = i / (double)(Dance.N - 1), cx = i * Beats.Pitch * s.Scale + r, half = Math.Max(Beats.Wide, steps[i] * Beats.High / Beats.Steps) * s.Scale / 2 - r, cy = Beats.High * s.Scale / 2; int R = (int)(s.A.R + (s.B.R - s.A.R) * f), G = (int)(s.A.G + (s.B.G - s.A.G) * f), B = (int)(s.A.B + (s.B.B - s.A.B) * f);
                for (int x = Math.Max(0, (int)(cx - r - 1)); x < Math.Min(w, cx + r + 1); x++) for (int y = 0; y < t; y++)
                    {
                        double dx = x + 0.5 - cx, dy = Math.Max(0, Math.Abs(y + 0.5 - cy) - half), c = r + 0.5 - Math.Sqrt(dx * dx + dy * dy); if (c <= 0) continue; int a = (int)(255 * Math.Min(1, c)); int was = (int)((uint)px[y * w + x] >> 24); if (a <= was) continue;
                        px[y * w + x] = a << 24 | R * a / 255 << 16 | G * a / 255 << 8 | B * a / 255;
                    }
            }
        }
        public void Draw(Spot s, int[] steps, bool moved)
        {
            bool fresh = !ReferenceEquals(s, at); if (!fresh && !moved && shown) { Keep(); return; } int nw = Wide(s.Scale), nt = Tall(s.Scale); if (h == IntPtr.Zero) h = CreateWindowEx(0x080800A8, "Static", "Halo", 0x80000000, s.X, s.Y, nw, nt, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            if (h == IntPtr.Zero) throw new InvalidOperationException(); if (nw != w || nt != t) { Drop(); w = nw; t = nt; px = new int[w * t]; var i = new INFO { Size = 40, W = w, H = -t, Planes = 1, Bits = 32 }; dc = CreateCompatibleDC(IntPtr.Zero); bmp = CreateDIBSection(dc, ref i, 0, out bits, IntPtr.Zero, 0); if (bmp == IntPtr.Zero) throw new InvalidOperationException(); old = SelectObject(dc, bmp); }
            at = s; Paint(px, w, t, s, steps); Marshal.Copy(px, 0, bits, px.Length); var p = new POINT { X = s.X, Y = s.Y }; var z = new SIZE { W = w, H = t }; var o = new POINT(); var b = new BLEND { Alpha = 255, Format = 1 }; UpdateLayeredWindow(h, IntPtr.Zero, ref p, ref z, dc, ref o, 0, ref b, 2);
            if (!shown) { shown = true; Above(); N.ShowWindow(h, 8); } else Keep();
        }
        void Keep() { if (++age % 8 == 0) Above(); }
        // Exactly one step above the bar, so everything that covers the bar covers this too.
        void Above() { IntPtr up = N.GetWindow(at.Bar, 3); if (up == h) return; N.SetWindowPos(h, up == IntPtr.Zero ? new IntPtr(-1) : up, 0, 0, 0, 0, N.NOSIZE | N.NOMOVE | N.NOACTIVATE); }
        public void Hide() { if (!shown) return; shown = false; at = null; N.ShowWindow(h, 0); }
        public static void Pump() { MSG m; while (PeekMessage(out m, IntPtr.Zero, 0, 0, 1)) DispatchMessage(ref m); }
        void Drop() { if (dc == IntPtr.Zero) return; SelectObject(dc, old); N.DeleteObject(bmp); DeleteDC(dc); dc = IntPtr.Zero; w = t = 0; }
        public void Dispose() { shown = false; Drop(); if (h != IntPtr.Zero) DestroyWindow(h); h = IntPtr.Zero; }
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace Halo
{
    // A card falls apart into its own pixels, which drift off. All grains of a panel are painted into one picture, so hundreds of them cost about as much as one.
    class Dust : FrameworkElement
    {
        struct Grain { public float X, Y, Vx, Vy, Late, Life, Turn; public byte A, R, G, B, S; }
        readonly List<Grain> all = new List<Grain>(); readonly Random rnd = new Random(7); WriteableBitmap map; int[] buf; int w, h; double clock; long last; bool run; public Action Done; const int Most = 6000, Sweep = 240;
        public Dust() { IsHitTestVisible = false; Unloaded += delegate { Stop(); }; }
        public bool Busy { get { return all.Count > 0; } }

        // e starts to crumble after some ms; at is its place in this layer. The caller removes e afterwards (Time ms later).
        public static int Time { get { return Sweep + 60; } }
        public void Burst(FrameworkElement e, Point at, int wait)
        {
            int ew = (int)Math.Ceiling(e.ActualWidth), eh = (int)Math.Ceiling(e.ActualHeight); if (ew < 4 || eh < 4 || ew > 1200 || eh > 900 || ActualWidth < 4) return;
            Room(); var v = new DrawingVisual(); using (DrawingContext d = v.RenderOpen()) d.DrawRectangle(new VisualBrush(e) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, new Rect(0, 0, ew, eh));
            var r = new RenderTargetBitmap(ew, eh, 96, 96, PixelFormats.Pbgra32); r.Render(v); var px = new byte[ew * eh * 4]; r.CopyPixels(px, ew * 4, 0); int step = all.Count > 2500 ? 5 : 3; if (all.Count == 0) { clock = 0; last = Stopwatch.GetTimestamp(); }
            for (int y = 1; y < eh && all.Count < Most; y += step) for (int x = 1; x < ew && all.Count < Most; x += step)
                {
                    int i = (y * ew + x) * 4; byte a = px[i + 3]; if (a < 8) continue; bool faint = a < 110; if (faint && rnd.Next(100) < 72) continue; double k = 255.0 / a; float f = (float)rnd.NextDouble();
                    all.Add(new Grain { X = (float)at.X + x, Y = (float)at.Y + y, Vx = 34 + 90 * f, Vy = -14 - 46 * (float)rnd.NextDouble(), Turn = (float)(rnd.NextDouble() * 6.28), Late = (float)(clock + (wait + Sweep * (double)x / ew + 50 * rnd.NextDouble()) / 1000), Life = 0.36f + 0.34f * (float)rnd.NextDouble(), A = (byte)(faint ? 90 : 235), R = Up(px[i + 2] * k), G = Up(px[i + 1] * k), B = Up(px[i] * k), S = (byte)(rnd.Next(4) == 0 ? 3 : 2) });
                }
            var m = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) }; GradientStop one = new GradientStop(Colors.Transparent, -0.2), two = new GradientStop(Colors.Black, 0); m.GradientStops.Add(one); m.GradientStops.Add(two); e.OpacityMask = m;
            foreach (GradientStop s in m.GradientStops) { double from = s.Offset; s.BeginAnimation(GradientStop.OffsetProperty, new DoubleAnimation(from, from + 1.2, Ui.Ms(Sweep)) { BeginTime = TimeSpan.FromMilliseconds(wait) }); }
            if (!run) { run = true; Pulse.Tick += Frame; }
        }
        static byte Up(double v) { return (byte)Math.Min(255, v); }
        void Room() { int nw = (int)Math.Ceiling(ActualWidth), nh = (int)Math.Ceiling(ActualHeight); if (map != null && nw == w && nh == h) return; w = nw; h = nh; buf = new int[w * h]; map = new WriteableBitmap(w, h, 96, 96, PixelFormats.Pbgra32, null); InvalidateVisual(); }
        void Frame(object s, EventArgs e) { long n = Stopwatch.GetTimestamp(); double t = (n - last) / (double)Stopwatch.Frequency; if (t < 0.007) return; last = n; Step(Math.Min(0.05, t)); }
        internal void Step(double t)
        {
            clock += t; Array.Clear(buf, 0, buf.Length); int keep = 0;
            for (int i = 0; i < all.Count; i++)
            {
                Grain g = all[i]; double age = clock - g.Late; if (age >= g.Life) continue; all[keep++] = g; if (age <= 0) continue; double q = age / g.Life, o = (1 - q) * (1 - q); double slow = 1 - Math.Exp(-3 * age);
                int x = (int)(g.X + g.Vx * slow + 7 * Math.Sin(g.Turn + age * 6) * q), y = (int)(g.Y + g.Vy * age + 26 * age * age), a = (int)(g.A * o), size = q > 0.6 ? 1 : g.S; if (a < 6) continue;
                int c = a << 24 | g.R * a / 255 << 16 | g.G * a / 255 << 8 | g.B * a / 255; for (int yy = Math.Max(0, y); yy < Math.Min(h, y + size); yy++) for (int xx = Math.Max(0, x); xx < Math.Min(w, x + size); xx++) buf[yy * w + xx] = c;
            }
            all.RemoveRange(keep, all.Count - keep); map.WritePixels(new Int32Rect(0, 0, w, h), buf, w * 4, 0); if (all.Count == 0) Stop();
        }
        public void Stop() { all.Clear(); if (run) { run = false; Pulse.Tick -= Frame; } if (map == null) return; map = null; buf = null; InvalidateVisual(); if (Done != null) Done(); }
        protected override void OnRender(DrawingContext d) { if (map != null) d.DrawImage(map, new Rect(0, 0, w, h)); }
    }
}

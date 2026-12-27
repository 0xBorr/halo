using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Halo
{
    // Paints the lock screen picture pixel by pixel in linear light, so every glow is a true curve and nothing shows steps.
    // Only used by "--preview" to make the PNG files; it never runs while Halo is in use.
    // Units: the picture is always 1080 units high, u = 0 is the middle, v = 0 the top.
    public static class LockDraw
    {
        struct C3
        {
            public double R, G, B; public C3(double r, double g, double b) { R = r; G = g; B = b; }
            public static C3 operator +(C3 a, C3 b) { return new C3(a.R + b.R, a.G + b.G, a.B + b.B); }
            public static C3 operator *(C3 a, double k) { return new C3(a.R * k, a.G * k, a.B * k); }
            public static C3 operator *(C3 a, C3 b) { return new C3(a.R * b.R, a.G * b.G, a.B * b.B); }
        }
        static C3 S(int r, int g, int b) { return new C3(Lin(r), Lin(g), Lin(b)); }   // from screen colours
        static double Lin(int v) { double x = v / 255.0; return x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }
        static double Enc(double x) { return x <= 0.0031308 ? x * 12.92 : 1.055 * Math.Pow(x, 1 / 2.4) - 0.055; }
        static C3 Mix(C3 a, C3 b, double t) { return a * (1 - t) + b * t; }
        static double Sat(double x) { return x < 0 ? 0 : x > 1 ? 1 : x; }
        static double Step(double a, double b, double x) { x = Sat((x - a) / (b - a)); return x * x * (3 - 2 * x); }
        static double Hash(int x, int y, int s) { unchecked { uint h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)s * 2246822519u; h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16; h *= 2654435769u; h ^= h >> 15; return h / 4294967296.0; } }
        static double Noise(double x, double y, int s)
        {
            int i = (int)Math.Floor(x), j = (int)Math.Floor(y); double f = x - i, g = y - j; f = f * f * f * (f * (f * 6 - 15) + 10); g = g * g * g * (g * (g * 6 - 15) + 10);
            double a = Hash(i, j, s), b = Hash(i + 1, j, s), c = Hash(i, j + 1, s), d = Hash(i + 1, j + 1, s); return a + (b - a) * f + (c - a) * g + (a - b - c + d) * f * g;
        }
        static double Fbm(double x, double y, int s, int oct) { double v = 0, a = 0.5, n = 0; for (int i = 0; i < oct; i++) { v += a * Noise(x, y, s + i); n += a; a *= 0.5; x = x * 2.03 + 17.1; y = y * 2.03 + 5.7; } return v / n; }

        class Look
        {
            public C3 Top, Mid, Low, GlowL, GlowR, Haze, Dark, Water; public double Stars, Ring = 1, Glow = 1, Expose = 1, Low2 = 1;
        }
        static Look Pick(string time)
        {
            var k = new Look();
            if (time == "dawn") { k.Top = S(12, 18, 38); k.Mid = S(38, 46, 82); k.Low = S(122, 96, 122); k.GlowL = S(150, 160, 226); k.GlowR = S(255, 176, 146); k.Haze = S(126, 108, 140); k.Dark = S(15, 17, 32); k.Water = S(9, 13, 26); k.Stars = 0.35; k.Low2 = 1.25; }
            else if (time == "day") { k.Top = S(16, 34, 68); k.Mid = S(42, 74, 122); k.Low = S(112, 138, 178); k.GlowL = S(150, 190, 248); k.GlowR = S(240, 206, 196); k.Haze = S(118, 142, 180); k.Dark = S(14, 26, 48); k.Water = S(8, 18, 36); k.Stars = 0; }
            else if (time == "night") { k.Top = S(4, 6, 13); k.Mid = S(10, 15, 34); k.Low = S(26, 34, 66); k.GlowL = S(84, 112, 196); k.GlowR = S(150, 128, 186); k.Haze = S(48, 56, 96); k.Dark = S(5, 7, 14); k.Water = S(4, 6, 13); k.Stars = 1.7; k.Low2 = 0.62; }
            else { k.Top = S(6, 9, 20); k.Mid = S(20, 24, 50); k.Low = S(66, 52, 84); k.GlowL = S(104, 124, 208); k.GlowR = S(255, 154, 112); k.Haze = S(86, 74, 114); k.Dark = S(8, 9, 18); k.Water = S(6, 8, 16); k.Stars = 1; }
            return k;
        }

        class Ridge { public double Base, Depth; public double[] H; }
        class World
        {
            public string Kind; public Look K; public double Cy, R, Hz; public bool Ring = true; public Ridge[] Ridges;
            public World(string kind, Look k)
            {
                Kind = kind; K = k; Cy = 505; R = 430; Hz = 792;
                if (kind == "a") Ridges = new[] { Make(Hz, 150, 1.0, 14, 270, 0.12), Make(Hz, 104, 0.62, 28, 230, 0.06), Make(Hz, 58, 0.22, 45, 200, 0.03)};
                else if (kind == "b") { Hz = 860; Ridges = new[] { Make(850, 190, 1.0, 51, 260, 0.25), Make(880, 170, 0.78, 62, 230, 0.2), Make(930, 160, 0.55, 73, 210, 0.2), Make(990, 150, 0.32, 84, 190, 0.2), Make(1060, 130, 0.10, 95, 150, 0.25) }; }
                else { Hz = 1010; Ridges = new Ridge[0]; }
            }
            // Mountains low in the middle and higher towards the sides, so the ring stands free.
            static Ridge Make(double bas, double amp, double depth, int seed, double scale, double mid)
            {
                var r = new Ridge { Base = bas, Depth = depth, H = new double[8001] };
                for (int i = 0; i <= 8000; i++)
                {
                    double u = (i - 4000) * 0.25, x = u / scale + 40, v = 0, a = 0.5, w = 1, n = 0;
                    for (int o = 0; o < 8; o++) { double z = 2 * Noise(x, o * 7.3, seed + o) - 1, q = 1.02 - Math.Sqrt(z * z + 0.006); if (o == 0) q = 0.55 * q + 0.45 * Noise(x * 0.8, 3.1, seed + 90); v += a * q * w; n += a; w = Sat(0.25 + q); a *= 0.44; x = x * 2.07 + 3.1; }
                    double e = mid + (1 - mid) * Step(120, 1000, Math.Abs(u + 40 * Math.Sin(seed)));
                    r.H[i] = bas - amp * Soft(2.4 * (v / n - 0.36)) * e;
                }
                return r;
            }
        }
        static double Soft(double x) { return 0.04 + 0.09 * Math.Log(1 + Math.Exp(x / 0.09)); }   // valleys run out gently
        static double Top(Ridge r, double u) { double x = Math.Max(0, Math.Min(7999, (u + 1000) * 4)); int i = (int)x; return r.H[i] + (r.H[i + 1] - r.H[i]) * (x - i); }

        static readonly C3 White = S(255, 255, 255), Peri = S(168, 196, 255), Peach = S(255, 178, 140);
        static C3 Signature(double du, double dv) { double t = Sat(0.5 + (du * 0.8 + dv) / 2.56); return t < 0.45 ? Mix(White, Peri, t / 0.45) : Mix(Peri, Peach, (t - 0.45) / 0.55); }
        const double SparkA = -52 * Math.PI / 180;

        static C3 RingLight(World w, double u, double v)
        {
            if (!w.Ring) return new C3();
            double du = u, dv = v - w.Cy, q = Math.Sqrt(du * du + dv * dv) + 1e-6, d = q - w.R, a = Math.Abs(d); du /= q; dv /= q;
            C3 c = Signature(du, dv); double near = du * Math.Cos(SparkA) + dv * Math.Sin(SparkA), power = 0.62 + 0.38 * Step(-0.6, 1, near); double side = d > 0 ? 1 : 0.42 + 0.58 * Math.Exp(-a / 9);
            double g = 2.6 * Math.Exp(-d * d / 1.9) + (0.50 / (1 + a * a / 14) + 0.17 * Math.Exp(-a / 15) + 0.085 * Math.Exp(-a / 52) + 0.040 * Math.Exp(-a / 170)) * side * w.K.Glow;
            if (w.Kind == "c" && d > 0) { double an = Math.Atan2(dv, du), f = Fbm(an * 5 + 30, d * 0.004, 5, 5); g += 0.16 * Math.Exp(-a / (60 + 190 * f * f)) * Math.Pow(f, 2) * 2.2; }
            double su = u - w.R * Math.Cos(SparkA), sv = v - w.Cy - w.R * Math.Sin(SparkA), s2 = su * su + sv * sv;
            double line = 2.6 * Math.Exp(-d * d / 1.9); C3 air = Mix(c, Peri, 0.75 * (1 - Step(0.35, 0.62, 0.5 + (du * 0.8 + dv) / 2.56))); C3 o = (c * line + air * (g - line)) * (power * w.K.Ring);
            double sp = 5 * Math.Exp(-s2 / 22) + 0.9 / Math.Pow(1 + s2 / 60, 1.25) + 0.05 * Math.Exp(-Math.Sqrt(s2) / 60);
            return o + Mix(White, Peri, 0.25) * (sp * w.K.Ring);
        }

        static double Stars(World w, double u, double v)
        {
            double o = 0; const double cell = 27; int i = (int)Math.Floor(u / cell), j = (int)Math.Floor(v / cell);
            for (int y = j - 1; y <= j + 1; y++) for (int x = i - 1; x <= i + 1; x++)
                {
                    double m = Hash(x, y, 901); if (m > 0.42) continue; double px = (x + Hash(x, y, 902)) * cell - u, py = (y + Hash(x, y, 903)) * cell - v, b = Math.Pow(Hash(x, y, 904), 7), s = 0.36 + 0.30 * b;
                    double e = (px * px + py * py) / (2 * s * s); if (e < 30) o += (0.09 + 2.6 * b) * Math.Exp(-e);
                }
            double q = Math.Sqrt(u * u + (v - w.Cy) * (v - w.Cy));
            return o * w.K.Stars * Math.Pow(Sat(1 - v / (w.Hz - 40)), 0.7) * (0.12 + 0.88 * Step(w.R - 20, w.R + 60, q));
        }

        static C3 Sky(World w, double u, double v, bool fine)
        {
            Look k = w.K; double t = Sat(v / w.Hz); C3 c = t < 0.55 ? Mix(k.Top, k.Mid, Step(0, 0.55, t)) : Mix(k.Mid, k.Low, Step(0.55, 1.05, t));
            C3 warm = Mix(k.GlowL, k.GlowR, Step(-700, 620, u)); double up = Math.Max(0, w.Hz - v);
            c += warm * (0.30 * k.Low2 * Math.Exp(-up / 62) * Math.Exp(-u * u / 520000) + 0.10 * Math.Exp(-up / 190) * Math.Exp(-u * u / 900000));
            double q = Math.Sqrt(u * u + (v - w.Cy) * (v - w.Cy)); c *= 1 - 0.38 * (1 - Step(w.R - 90, w.R + 4, q)) * Step(0, 200, w.Hz - v);   // calmer inside the ring: clock and sign-in stay readable
            double dust = Fbm(u * 0.0021 + 9, v * 0.0034 + u * 0.0011, 71, 5); c *= 0.80 + 0.42 * dust;
            if (fine) c += Mix(White, Peri, 0.35) * (Stars(w, u, v) * 0.55);
            return c + RingLight(w, u, v);
        }

        static C3 Land(World w, double u, double v, bool fine)
        {
            C3 c = Sky(w, u, v, fine); Look k = w.K; C3 warm = Mix(k.GlowL, k.GlowR, Step(-700, 620, u)); double px = 0.5;
            C3 mist = Mix(k.Haze, warm, 0.20);
            for (int i = 0; i < w.Ridges.Length; i++)
            {
                Ridge r = w.Ridges[i]; double top = Top(r, u), cov = Step(top - px, top + px, v); if (cov <= 0) continue;
                double down = v - top, fog = 0.10 + 0.52 * r.Depth + (w.Kind == "b" ? 0.42 * (1 - Math.Exp(-down / 95)) * (0.3 + 0.7 * r.Depth) : 0.36 * Math.Exp(-(w.Hz - v) / 26));
                C3 m = Mix(k.Dark, mist, Sat(fog) * 0.62); double lit = Math.Exp(-u * u / 260000);
                m += warm * (0.05 * lit * Math.Exp(-down / 14)); c = Mix(c, m, cov);
            }
            return c;
        }

        static C3 Point(World w, double u, double v, int px, int py)
        {
            Look k = w.K;
            if (w.Kind == "a" && v > w.Hz)
            {
                double d = v - w.Hz, far = d / (1080 - w.Hz); C3 sum = new C3(); const int n = 26;
                double z = 900 / (d + 7), n1 = Fbm(u * z * 0.010, z * 2.1, 201, 4) - 0.5; var wave = new double[6]; for (int i = 0; i < 6; i++) wave[i] = Fbm(u * z * 0.022 + 7 + i * 31, z * 5.1, 301 + 10 * i, 3) - 0.5;
                for (int i = 0; i < n; i++)
                {
                    double s = (i + Hash(px, py, 500 + i)) / n * 2 - 1, s2 = Hash(px, py, 600 + i) * 2 - 1; s2 *= Math.Abs(s2); double n2 = wave[(int)(Hash(px, py, 700 + i) * 6)] * 1.5; double dv = s * (1.2 + d * 0.16) + (n1 * 0.55 + n2 * 0.25) * (3 + d * 0.62), du = (n1 * 0.55 + n2 * 0.55) * (1.5 + d * 0.085) + s2 * (1.0 + d * 0.075);
                    sum += Land(w, u + du, Math.Min(w.Hz - 0.6, w.Hz - d * 0.94 + dv), false);
                }
                double fres = 0.66 - 0.30 * Math.Pow(far, 0.6); C3 o = sum * (fres / n) + k.Water * 0.5;
                C3 warm = Mix(k.GlowL, k.GlowR, Step(-700, 620, u)); o += warm * (0.10 * Math.Exp(-d / 3.2) * Math.Exp(-u * u / 420000)); return o;
            }
            C3 c = Land(w, u, v, true);
            if (w.Kind == "c")
            {
                double f = Fbm(u * 0.0032 + 3, v * 0.011, 401, 6), top = 830 + 110 * (Fbm(u * 0.004 + 8, 0.3, 421, 5) - 0.5) - 60 * Step(200, 1000, Math.Abs(u)), cov = Step(top - 50, top + 90, v + (f - 0.5) * 190);
                C3 warm = Mix(k.GlowL, k.GlowR, Step(-700, 620, u)); double li = Math.Exp(-(v - top) / 100.0) * Math.Exp(-u * u / 360000);
                C3 cl = Mix(k.Dark, k.Haze, 0.25 + 0.5 * f) * 0.8 + warm * (0.30 * Sat(li) * Math.Pow(f, 1.8)); c = Mix(c, cl, cov);
            }
            return c;
        }

        public static BitmapSource Paint(string kind, string time, bool ring, int W, int H, int fine = 0)   // fine: looks per dot in each direction; 0 = as many as this PC does in a reasonable time
        {
            var w = new World(kind, Pick(time)) { Ring = ring }; var px = new byte[W * H * 4]; double k = 1080.0 / H; int n = fine > 0 ? fine : Environment.ProcessorCount >= 8 ? 3 : 2;
            Parallel.For(0, H, y =>
            {
                for (int x = 0; x < W; x++)
                {
                    C3 c = new C3(); for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
                        { C3 p = Point(w, (x + (i + 0.5) / n - W / 2.0) * k, (y + (j + 0.5) / n) * k, x * 3 + i, y * 3 + j); c += new C3(1 - Math.Exp(-p.R * w.K.Expose), 1 - Math.Exp(-p.G * w.K.Expose), 1 - Math.Exp(-p.B * w.K.Expose)); }
                    c *= 1.0 / (n * n); double grain = (Hash(x, y, 1) + Hash(x, y, 2) - 1) * 0.9; int o = (y * W + x) * 4;   // fine grain: no bands in the dark
                    px[o] = Byte(c.B, grain + Hash(x, y, 3) + Hash(x, y, 4) - 1); px[o + 1] = Byte(c.G, grain + Hash(x, y, 5) + Hash(x, y, 6) - 1); px[o + 2] = Byte(c.R, grain + Hash(x, y, 7) + Hash(x, y, 8) - 1); px[o + 3] = 255;
                }
            });
            var b = BitmapSource.Create(W, H, 96, 96, PixelFormats.Bgr32, null, px, W * 4); b.Freeze(); return b;
        }
        static byte Byte(double c, double noise) { double v = Enc(Sat(c)) * 255 + noise * 0.75 + 0.5; return (byte)(v < 0 ? 0 : v > 255 ? 255 : v); }

        public static void Jpg(BitmapSource b, string file) { var p = new JpegBitmapEncoder { QualityLevel = 100 }; p.Frames.Add(BitmapFrame.Create(b)); using (var f = File.Create(file)) p.Save(f); }
        public static void Png(BitmapSource b, string file) { var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(b)); using (var f = File.Create(file)) p.Save(f); }

        // All files for one part of the day: the lock screen picture with logo and name, and the two layers the greeting is made of.
        public static void Make(string dir, string part)
        {
            BitmapSource art = Paint("a", part, true, 1920, 1080), bare = Paint("a", part, false, 1920, 1080); Jpg(art, Path.Combine(dir, "scene-" + part + ".jpg")); Jpg(bare, Path.Combine(dir, "plate-" + part + ".jpg"));
            if (Plate(Path.Combine(dir, "halo-" + part + ".png"), part)) return;   // below: only for a PC whose graphics card cannot draw it
            var c = new Canvas { Width = 1920, Height = 1080 }; c.Children.Add(new Image { Source = art, Width = 1920, Height = 1080 }); c.Children.Add(Welcome.Mark(Welcome.Name())); c.Measure(new Size(1920, 1080)); c.Arrange(new Rect(0, 0, 1920, 1080)); c.UpdateLayout();
            var t = new RenderTargetBitmap(1920, 1080, 96, 96, PixelFormats.Pbgra32); t.Render(c); var full = new FormatConvertedBitmap(t, PixelFormats.Bgr24, null, 0); Png(full, Path.Combine(dir, "halo-" + part + ".png"));
            Mock(full, "clock", 1920, 1080, Path.Combine(dir, "mock-" + part + "-clock.png")); Mock(full, "pin", 1920, 1080, Path.Combine(dir, "mock-" + part + "-pin.png")); Mock(full, "none", 1080, 1920, Path.Combine(dir, "mock-" + part + "-tall.png"));
        }

        // What stands around Windows' sign-in form. It is the very scene of the picture before it and of the greeting after it, with the ring around the form: a dial with the hours of the day, a calm place for the form, and the owner's name.
        internal static bool Plate(string file, string part)
        {
            try
            {
                const int W = 1920, H = 1080; string who = Welcome.Name(); using (var gpu = new HaloGlow.Gpu.Device()) using (var st = new HaloGlow.Stage(gpu, W, H))
                {
                    st.Light(part == "dawn" ? 7.5 : part == "day" ? 13 : part == "dusk" ? 19 : 23.5); var m = HaloGlow.Stage.Loading(38, 9000, -1); m.Name = m.NameStrength = m.Words = 0;
                    using (var b = st.Shot(m)) using (var o = new System.Drawing.Bitmap(W, H, System.Drawing.Imaging.PixelFormat.Format24bppRgb)) using (var g = System.Drawing.Graphics.FromImage(o))
                    {
                        g.DrawImage(b, 0, 0, W, H); g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias; float cx = W / 2f, cy = H * .467f, r = 430; Func<int, System.Drawing.Color> white = a => System.Drawing.Color.FromArgb(a, 236, 242, 255);
                        // A calm, slightly darker place for the form: soft at its edge, so it is felt more than seen.
                        using (var p = new System.Drawing.Drawing2D.GraphicsPath()) { float q = r - 6; p.AddEllipse(cx - q, cy - q, 2 * q, 2 * q); using (var br = new System.Drawing.Drawing2D.PathGradientBrush(p) { CenterPoint = new System.Drawing.PointF(cx, cy), CenterColor = System.Drawing.Color.FromArgb(118, 8, 10, 20), SurroundColors = new[] { System.Drawing.Color.FromArgb(0, 8, 10, 20) } }) { br.Blend = new System.Drawing.Drawing2D.Blend { Positions = new[] { 0f, .3f, .7f, 1f }, Factors = new[] { 0f, .62f, 1f, 1f } }; g.FillPath(br, p); } }
                        using (var pen = new System.Drawing.Pen(white(30), 1.2f)) g.DrawEllipse(pen, cx - r + 22, cy - r + 22, 2 * r - 44, 2 * r - 44);
                        using (var big = new System.Drawing.Font("Segoe UI Light", 44, System.Drawing.GraphicsUnit.Pixel)) using (var full = new System.Drawing.SolidBrush(white(238))) using (var mid = new System.Drawing.StringFormat { Alignment = System.Drawing.StringAlignment.Center }) g.DrawString((part == "dawn" ? "Good morning, " : part == "day" ? "Hello, " : "Good evening, ") + who, big, full, cx, 952, mid);
                        using (var small = new System.Drawing.Font("Segoe UI", 21, System.Drawing.GraphicsUnit.Pixel)) using (var soft = new System.Drawing.SolidBrush(white(205))) using (var mid = new System.Drawing.StringFormat { Alignment = System.Drawing.StringAlignment.Center }) g.DrawString("Your PC is ready \u00B7 press any key or click", small, soft, cx, 1014, mid);
                        o.Save(file, System.Drawing.Imaging.ImageFormat.Png); return true;
                    }
                }
            }
            catch (Exception e) { Log.Write("sign-in picture: " + e.Message); return false; }
        }
        // Only to judge the composition: Windows draws the real clock and sign-in form itself.
        public static void Mock(BitmapSource art, string what, int W, int H, string file)
        {
            var g = new Grid { Width = W, Height = H, ClipToBounds = true }; g.Children.Add(new Image { Source = art, Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center });
            var big = new FontFamily("Segoe UI Variable Display"); var col = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top };
            if (what == "clock") { col.Margin = new Thickness(0, 84, 0, 0); col.Children.Add(new TextBlock { Text = "21:47", FontSize = 134, FontFamily = big, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center }); col.Children.Add(new TextBlock { Text = "Friday, 25 December", FontSize = 26, FontFamily = big, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, -14, 0, 0) }); }
            else
            {
                col.Margin = new Thickness(0, H / 2.0 - 225, 0, 0); col.Children.Add(new System.Windows.Shapes.Ellipse { Width = 192, Height = 192, Fill = new SolidColorBrush(Color.FromRgb(128, 130, 138)) });
                col.Children.Add(new TextBlock { Text = "Name", FontSize = 32, FontFamily = big, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 18, 0, 18) });
                col.Children.Add(new Border { Width = 296, Height = 36, CornerRadius = new CornerRadius(4), Background = new SolidColorBrush(Color.FromArgb(170, 30, 30, 34)), BorderBrush = new SolidColorBrush(Color.FromArgb(120, 255, 255, 255)), BorderThickness = new Thickness(1) });
            }
            g.Children.Add(col); g.Measure(new Size(W, H)); g.Arrange(new Rect(0, 0, W, H)); g.UpdateLayout(); var t = new RenderTargetBitmap(W, H, 96, 96, PixelFormats.Pbgra32); t.Render(g); Png(t, file);
        }
    }
}

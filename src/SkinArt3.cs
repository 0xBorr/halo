using System; using System.Collections.Generic;
namespace Halo
{
    static partial class SkinArt
    {
        static Skin[] Best() { return new[] {
            new Skin { Id = "dragon", Name = "Red Dragon", What = "Clear black glass with a Chinese dragon in the corner. Its eye glows", Accent = "#F9494D", Tint = "#0B0809", Glass = 44, Still = DragonStill, Draw = DragonDraw },
            new Skin { Id = "halo", Name = "Halo Light", What = "Halo\u2019s own ring, with quiet waves of light around it", Accent = "#A8C4FF", Tint = "#0D111C", Glass = 62, Draw = HaloRing },
            new Skin { Id = "silk", Name = "Silk", What = "Soft folds of colour that flow into each other", Accent = "#C9B6FF", Tint = "#100C1E", Glass = 60, Draw = Silk },
            new Skin { Id = "orbit", Name = "Orbit", What = "Space: a planet at dawn, and a small moon on its way around it", Accent = "#9CCBFF", Tint = "#04060D", Glass = 80, Still = OrbitStill, Draw = Orbit },
            new Skin { Id = "peaks", Name = "Misty Peaks", What = "Mountains behind mountains, with the last sun and a slow mist", Accent = "#FFC49A", Tint = "#1A1722", Glass = 62, Still = PeaksStill, Draw = Peaks },
            new Skin { Id = "bubble", Name = "Bubbles", What = "Clear soap bubbles with every colour on their edge", Accent = "#B5EAF5", Tint = "#0E1826", Glass = 52, Draw = Bubbles } }; }

        static void HaloRing(SkinPen p)
        {
            const uint a = 0xA8C4FF, b = 0xFFB28C; double w = p.W, h = p.H, t = p.T, cx = p.Strip ? w * 0.5 : w * 0.72, cy = p.Strip ? h * 0.5 : h * 0.60, r = p.Strip ? 44 : Math.Max(18, Math.Min(150, Math.Min(w, h) * 0.34)), far = p.Strip ? 520 : Math.Max(w, h) * 0.95; p.All(Hue.Line(0, 0, w, h, 0, a, 0.10, 0.5, White, 0.01, 1, b, 0.10));
            for (int i = 0; i < 4; i++) { double u = SkinPen.Mod(t * 0.055 + i / 4.0, 1), q = r + (far - r) * u, v = Math.Sin(Math.PI * Math.Min(1, u * 5) / 2) * (1 - u) * (1 - u); p.I.Dot(cx, cy, q, q, Hue.Round(cx, cy, q, 0, a, 0, 0.78, a, 0, 0.985, Mix(a, b, u), 0.17 * v, 1, White, 0.02 * v)); p.I.Edge(cx - q, cy - q, 2 * q, 2 * q, q, 1, Hue.One(Mix(a, b, u), 0.42 * v)); }
            if (!p.Strip)
            {
                double beat = 0.9 + 0.1 * Math.Sin(t * 0.8), g = r * 1.5; p.I.Dot(cx, cy, g, g, Hue.Round(cx, cy, g, 0, a, 0, 0.42, a, 0.02, 0.655, a, 0.26 * beat, 0.70, White, 0.20 * beat, 0.80, b, 0.09 * beat, 1, b, 0)); p.I.Edge(cx - r, cy - r, 2 * r, 2 * r, r, Math.Max(1.6, r * 0.045), Hue.Line(cx - r * 0.8, cy - r, cx + r * 0.8, cy + r, 0, White, 0.85, 0.45, a, 0.75, 1, b, 0.80));
                double q = t * 0.42, x = cx + Math.Cos(q) * r, y = cy + Math.Sin(q) * r; p.I.Dot(x, y, r * 0.17, r * 0.17, Hue.Round(x, y, r * 0.17, 0, White, 0.75, 0.35, White, 0.22, 1, White, 0)); p.I.Dot(x, y, Math.Max(1.6, r * 0.04), Math.Max(1.6, r * 0.04), Hue.One(White, 1));
            }
            p.Rim(0.8, 1.3, Hue.Line(0, 0, w, h, 0, a, 0.80, 0.4, White, 0.18, 0.7, White, 0.14, 1, b, 0.75)); p.Shine(White, 0.95, 110, 1.6);
        }
        static void Silk(SkinPen p)
        {
            double w = p.W, h = p.H, t = p.T * 0.30; uint[] c = { 0x5E8BFF, 0x8A5CFF, 0xE25FC0, 0xFF8C7A, 0xFFC48A }; p.All(Hue.Line(0, 0, w, h, 0, 0x4A6BFFu, 0.13, 1, 0xFF7AA8u, 0.10)); int n = p.Strip ? 3 : 5, m = (int)Math.Max(7, Math.Min(22, w / 60)); double wide = w + 160;
            for (int k = 0; k < n; k++)
            {
                double at = h * (p.Strip ? 0.25 + 0.3 * k : 0.20 + 0.17 * k), amp = Math.Min(h * 0.16, 74), thick = Math.Min(h * 0.34, 170); var f = new double[(m + 1) * 4]; var top = new double[(m + 1) * 2]; for (int i = 0; i <= m; i++)
                {
                    double x = -80 + wide * i / m, u = x / Math.Max(320, w) * 5.2, y = at + (x / w - 0.5) * h * 0.22 + amp * Math.Sin(u + t * (0.8 + 0.12 * k) + k * 1.1) + amp * 0.45 * Math.Sin(u * 1.9 - t * 0.9 + k * 2.3), z = y + thick * (0.55 + 0.45 * Math.Sin(u * 0.8 - t * 0.6 + k * 1.7)); top[2 * i] = f[2 * i] = x; top[2 * i + 1] = f[2 * i + 1] = y; f[f.Length - 2 - 2 * i] = x; f[f.Length - 1 - 2 * i] = z;
                }
                uint a = c[k], b = c[(k + 1) % 5]; p.I.Way(f, true, 0, Hue.Line(0, at - amp, w * 0.25, at + amp + thick, 0, Mix(a, White, 0.35), 0.40, 0.35, a, 0.24, 1, b, 0.015)); p.I.Way(top, true, 1.1, Hue.Line(0, 0, w, 0, 0, White, 0.06, 0.4, White, 0.42, 1, White, 0.08));
            }
            p.Rim(0.8, 1.3, Hue.Line(0, 0, w, h, 0, 0xC4D2FFu, 0.75, 0.45, 0xC79BFFu, 0.24, 1, 0xFFC0B0u, 0.75)); p.Shine(White, 0.95, 110, 1.6);
        }
        static void Globe(SkinPen p, out double x, out double y, out double r) { r = p.Strip ? 900 : Math.Max(60, Math.Min(340, Math.Min(p.W * 0.62, p.H * 0.55))); x = p.Strip ? p.W * 0.72 : p.W * 0.80; y = p.Strip ? p.H * 0.62 + r : p.H * 1.04; }
        static void OrbitStill(SkinPen p)
        {
            double w = p.W, h = p.H, x, y, r; Globe(p, out x, out y, out r); p.All(Hue.Round(w * 0.15, 0, Math.Max(w, h) * 0.8, 0, 0x2B3F8Au, 0.26, 0.5, 0x3A2A70u, 0.10, 1, Black, 0)); int n = p.Count(1300, 170); for (int i = 0; i < n; i++) { double q = Math.Pow(p.Rnd(i * 4), 6), s = 0.4 + 0.8 * q; p.I.Dot(p.Rnd(i * 4 + 1) * w, p.Rnd(i * 4 + 2) * h, s, s, Hue.One(i % 7 == 0 ? 0xBFD6FF : White, 0.18 + 0.6 * p.Rnd(i * 4 + 3))); }
            double g = r * 1.22; p.I.Dot(x, y, g, g, Hue.Round(x, y, g, 0, 0x5AA8FFu, 0.5, 0.80, 0x5AA8FFu, 0.42, 0.84, 0x6FB8FFu, 0.26, 0.92, 0x4A7CFFu, 0.08, 1, 0x4A7CFFu, 0)); p.I.Dot(x, y, r, r, Hue.Round(x - r * 0.42, y - r * 0.52, r * 1.55, 0, 0x6FA9E8u, 1, 0.22, 0x2F66B4u, 1, 0.5, 0x12305Fu, 1, 0.78, 0x071327u, 1, 1, 0x03060Du, 1));
            if (!p.Strip) for (int i = 0; i < 9; i++) { double v = -0.86 + 0.17 * i, half = Math.Sqrt(Math.Max(0, 1 - v * v)) * r, cx = x + (p.Rnd(600 + i) - 0.62) * half * 0.9, l = half * (0.25 + 0.3 * p.Rnd(620 + i)); p.I.Dot(cx, y + v * r, l, r * 0.045, Hue.Round(cx, y + v * r, l, 0, White, 0.11, 0.5, White, 0.05, 1, White, 0)); }
            p.I.Edge(x - r, y - r, 2 * r, 2 * r, r, 1.4, Hue.Line(x - r, y - r, x + r * 0.5, y + r * 0.2, 0, White, 0.85, 0.4, 0xA8D4FFu, 0.6, 1, 0x5AA8FFu, 0));
        }
        static void Orbit(SkinPen p)
        {
            double w = p.W, h = p.H, t = p.T, x, y, r; Globe(p, out x, out y, out r); for (int i = 0; i < p.Count(16000, 12); i++) { double q = Math.Pow(0.5 + 0.5 * Math.Sin(t * (0.5 + 0.8 * p.Rnd(i * 3 + 800)) + i * 2), 3), a = p.Rnd(i * 3 + 801) * w, b = p.Rnd(i * 3 + 802) * h * 0.55; p.I.Dot(a, b, 3.6, 3.6, Hue.Round(a, b, 3.6, 0, White, 0.55 * q, 0.3, 0xCFE2FFu, 0.16 * q, 1, White, 0)); p.I.Dot(a, b, 0.9, 0.9, Hue.One(White, 0.35 + 0.65 * q)); }
            double u = t * 0.11 + p.Seed, mx, my, s, front; if (p.Strip) { mx = SkinPen.Mod(t * 7 + p.Seed * 300, w + 40) - 20; my = h * 0.42; s = 3.2; front = 1; }
            else { double ex = r * 1.42, ey = r * 0.50, k = -0.32, X = Math.Cos(u) * ex, Y = Math.Sin(u) * ey; var ring = new double[2 * 61]; for (int i = 0; i <= 60; i++) { double q = Math.PI * 2 * i / 60, A = Math.Cos(q) * ex, B = Math.Sin(q) * ey; ring[2 * i] = x + A * Math.Cos(k) - B * Math.Sin(k); ring[2 * i + 1] = y - r * 0.35 + A * Math.Sin(k) + B * Math.Cos(k); } p.I.Way(ring, true, 0.8, Hue.One(0xBFD9FF, 0.17)); mx = x + X * Math.Cos(k) - Y * Math.Sin(k); my = y - r * 0.35 + X * Math.Sin(k) + Y * Math.Cos(k); s = Math.Max(3, r * 0.055) * (1 + 0.22 * Math.Sin(u)); double dx = mx - x, dy = my - y; front = Math.Sin(u) > 0 ? 1 : Math.Max(0, Math.Min(1, (Math.Sqrt(dx * dx + dy * dy) - r) / s)); }
            if (front > 0.01) { p.I.Dot(mx, my, s * 3, s * 3, Hue.Round(mx, my, s * 3, 0, 0xDCE8FFu, 0.30 * front, 1, 0xDCE8FFu, 0)); p.I.Dot(mx, my, s, s, Hue.Round(mx - s * 0.4, my - s * 0.45, s * 1.6, 0, White, front, 0.45, 0xC2CCDEu, front, 1, 0x3A4458u, front)); }
            p.Rim(0.7, 1.2, Hue.Line(0, 0, w, h, 0, 0x9CCBFFu, 0.34, 0.5, 0x9CCBFFu, 0.16, 1, 0xCFE6FFu, 0.85)); p.Shine(White, 0.95, 110, 1.5);
        }
        static double Ridge(SkinPen p, int k, double x) { double s = 150 - 16 * k, u = x / s + k * 7.3 + p.Seed * 0.7, y = 0, a = 1; for (int o = 0; o < 4; o++) { double f = Math.Floor(u), q = u - f, v0 = p.Rnd(5000 + 97 * k + o * 1000 + (int)f), v1 = p.Rnd(5001 + 97 * k + o * 1000 + (int)f); y += a * (v0 + (v1 - v0) * (o == 0 ? q * q * (3 - 2 * q) : q)); u *= 2.1; a *= 0.42; } return y / 1.6; }
        static void PeaksStill(SkinPen p)
        {
            double w = p.W, h = p.H, sx = w * 0.70, sy = h * (p.Strip ? 0.6 : 0.40), sr = p.Strip ? 6 : Math.Max(12, Math.Min(34, h * 0.075)); p.All(Hue.Line(0, 0, 0, h, 0, 0x4B4A8Cu, 0.34, 0.34, 0xB06A9Au, 0.28, 0.58, 0xFFA878u, 0.34, 1, 0x3A2A44u, 0.20)); p.All(Hue.Round(sx, sy, Math.Max(90, sr * 7), 0, 0xFFD9A8u, 0.50, 0.3, 0xFFB07Au, 0.20, 1, 0xFF9A78u, 0)); p.I.Dot(sx, sy, sr, sr, Hue.Line(sx, sy - sr, sx, sy + sr, 0, 0xFFF3DCu, 0.95, 1, 0xFFC08Au, 0.85));
            uint[] c = { 0x8C6A92, 0x5F4E7C, 0x3B355C, 0x1C1B33 }; double tall = Math.Min(h * 0.34, 150); for (int k = 0; k < 4; k++) { double low = h * (p.Strip ? 0.72 + 0.12 * k : 0.60 + 0.125 * k); var l = new List<double> { -4, h + 4 }; for (double x = -4; x <= w + 6; x += 5) { l.Add(x); l.Add(low - (Ridge(p, k, x) - 0.42) * tall * (1.05 - 0.1 * k)); } l.Add(w + 6); l.Add(h + 4); p.I.Way(l.ToArray(), false, 0, Hue.Line(0, low - tall * 0.5, 0, low + tall * 0.75, 0, c[k], 0.72 + 0.07 * k, 1, Mix(c[k], 0xE8A890, 0.34 - 0.08 * k), 0.62 + 0.09 * k)); }
        }
        static void Peaks(SkinPen p)
        {
            double w = p.W, h = p.H, t = p.T; int n = p.Strip ? 5 : 7; for (int i = 0; i < n; i++) { double l = Math.Max(120, w * (0.22 + 0.16 * p.Rnd(i * 4 + 60))), x = SkinPen.Mod(p.Rnd(i * 4 + 61) * (w + 2 * l) + t * (3 + 5 * p.Rnd(i * 4 + 62)), w + 2 * l) - l, y = h * (0.60 + 0.38 * i / n), a = (0.13 + 0.07 * Math.Sin(t * 0.25 + i * 2)) * (1 - 0.45 * i / n); p.I.Dot(x, y, l, Math.Min(h * 0.10, 34), Hue.Round(x, y, l, 0, 0xFFE4D6u, a, 0.5, 0xFFD6CCu, a * 0.45, 1, 0xFFD6CCu, 0)); }
            p.Rim(0.8, 1.3, Hue.Line(0, 0, 0, h, 0, 0xFFD9BCu, 0.72, 0.5, 0xFFB890u, 0.24, 1, 0xB9A2E0u, 0.46)); p.Shine(0xFFF1E2, 0.95, 110, 1.6);
        }
        static void Bubbles(SkinPen p)
        {
            double w = p.W, h = p.H, t = p.T; p.All(Hue.Line(0, 0, w, h, 0, 0x7FD6FFu, 0.16, 0.5, 0xB7A0FFu, 0.05, 1, 0xFF9ED2u, 0.13)); int n = p.Strip ? (int)Math.Min(26, w / 70) : p.Count(13000, 26); for (int i = 0; i < n; i++)
            {
                double big = p.Rnd(i * 6), r = p.Strip ? 2.5 + 6.5 * big : 6 + Math.Min(30, h * 0.13) * big * big, y = h + r - SkinPen.Mod(p.Rnd(i * 6 + 1) * (h + 2 * r) + t * (5 + 9 * (1 - big)), h + 2 * r), x = SkinPen.Mod(p.Rnd(i * 6 + 2) * (w + 2 * r) + t * 1.5 + 11 * Math.Sin(t * 0.45 + i * 1.9), w + 2 * r) - r, k = 0.02 * Math.Sin(t * 1.3 + i), rx = r * (1 + k), ry = r * (1 - k); uint a = i % 3 == 0 ? 0xFF9ED8u : i % 3 == 1 ? 0x8FE9FFu : 0xFFE0A0u, b = i % 3 == 0 ? 0x9FD8FFu : i % 3 == 1 ? 0xD0A8FFu : 0xFF9EC8u;
                p.I.Dot(x, y, rx, ry, Hue.Round(x, y, r, 0, White, 0.015, 0.62, White, 0.03, 0.84, a, 0.16, 0.94, b, 0.42, 0.985, White, 0.62, 1, White, 0)); p.I.Dot(x - r * 0.36, y - r * 0.42, r * 0.30, r * 0.20, Hue.Round(x - r * 0.36, y - r * 0.42, r * 0.30, 0, White, 0.85, 0.5, White, 0.30, 1, White, 0)); p.I.Dot(x + r * 0.34, y + r * 0.46, r * 0.26, r * 0.14, Hue.Round(x + r * 0.34, y + r * 0.46, r * 0.26, 0, a, 0.42, 1, a, 0));
            }
            p.Rim(0.8, 1.4, Hue.Line(0, 0, w, h, 0, 0xC9F3FFu, 0.85, 0.35, 0xD8C2FFu, 0.28, 0.7, 0xFFC2E2u, 0.26, 1, 0xFFE6B8u, 0.7)); p.Shine(White, 1, 110, 1.7);
        }

        // ---- shapes that come back in every picture: made once
        static readonly double[] petal = { 0, 1.15, 0.62, 0.45, 0.72, -0.42, 0.24, -1.05, 0, -0.78, -0.24, -1.05, -0.72, -0.42, -0.62, 0.45, 0, 1.15 }, cell = Six(); static readonly double[][] signs = new double[1024][];
        static double[] Six() { var a = new double[14]; for (int k = 0; k <= 6; k++) { double u = Math.PI / 3 * k + Math.PI / 6; a[2 * k] = Math.Cos(u); a[2 * k + 1] = Math.Sin(u); } return a; }
        static double[] Sign(int bits) { bits &= 1023; double[] s = signs[bits]; if (s != null) return s; var l = new List<double> { 0, 0 }; for (int i = 0; i < 10; i++) if ((bits >> i & 1) != 0) { double x = i % 2 * 2.6, y = i / 2 * 1.7; l.AddRange(new[] { x, y, x + 2, y, x + 2, y + 1.1, x, y + 1.1, x, y, 0, 0 }); } return signs[bits] = l.ToArray(); }
    }
}

using System; using System.Collections.Generic;
namespace Halo
{
    static partial class SkinArt
    {
        internal static Skin[] More() { return new[] {
            new Skin { Id = "galaxy", Name = "Galaxy", What = "A spiral of coloured stars that turns very slowly", Accent = "#D9B8FF", Tint = "#090617", Glass = 76, Draw = Galaxy },
            new Skin { Id = "rain", Name = "Rainy Window", What = "Drops on the glass, and the lights of a city behind it", Accent = "#BBD8EC", Tint = "#121A22", Glass = 50, Still = RainStill, Draw = Rain },
            new Skin { Id = "lava", Name = "Lava Lamp", What = "Warm blobs that rise, meet and sink again", Accent = "#FFA98F", Tint = "#1B0716", Glass = 66, Draw = Lava },
            new Skin { Id = "hive", Name = "Hive", What = "Dark cells that light up around your pointer", Accent = "#FFCE6B", Tint = "#0E0C08", Glass = 80, Light = true, Still = HiveStill, Draw = Hive },
            new Skin { Id = "firefly", Name = "Fireflies", What = "A summer night in the grass", Accent = "#D6F58A", Tint = "#07130D", Glass = 68, Draw = Firefly },
            new Skin { Id = "spectrum", Name = "Spectrum", What = "White light that falls apart into every colour", Accent = "#F1E9FF", Tint = "#0B0B10", Glass = 70, Draw = Spectrum } }; }

        static void Galaxy(SkinPen p)
        {
            double w = p.W, h = p.H, t = p.T, big = Math.Max(w * 0.5, Math.Min(h * 1.1, 520)), cx = w * 0.66, cy = h * 0.46, flat = p.Strip ? 0.12 : 0.5, ca = Math.Cos(-0.42), sa = Math.Sin(-0.42) * (p.Strip ? 0.1 : 1); p.All(Hue.Round(cx, cy, big * 0.9, 0, 0x8E5BFFu, 0.30, 0.45, 0x3A49C8u, 0.13, 1, 0x1A1E60u, 0)); p.All(Hue.Round(cx - big * 0.35, cy + h * 0.2, big * 0.55, 0, 0xFF5FA8u, 0.13, 1, 0xFF5FA8u, 0));
            for (int i = 0; i < p.Count(3800, 70); i++) p.I.Dot(p.Rnd(i * 3) * w, p.Rnd(i * 3 + 1) * h, 0.6, 0.6, Hue.One(White, 0.15 + 0.4 * p.Rnd(i * 3 + 2))); int n = (int)Math.Min(330, 90 + w * h / 500);
            for (int i = 0; i < n; i++)
            {
                double u = Math.Pow((i + 0.5) / n, 0.72), arm = i % 2 * Math.PI, turn = arm + u * 6.4 + t * 0.05 * (1.35 - u) + (p.Rnd(4000 + i * 3) - 0.5) * (0.35 + 0.5 * (1 - u)), r = u * big * 0.56 * (0.9 + 0.2 * p.Rnd(4001 + i * 3)), x0 = Math.Cos(turn) * r, y0 = Math.Sin(turn) * r * flat, x = cx + x0 * ca - y0 * sa, y = cy + x0 * sa + y0 * ca; if (x < -4 || y < -4 || x > w + 4 || y > h + 4) continue;
                uint c = u < 0.3 ? Mix(0xFFF0D8, 0xFFB0DC, u / 0.3) : Mix(0xFFB0DC, 0x86B4FF, (u - 0.3) / 0.7); double a = (0.9 - 0.55 * u) * (0.7 + 0.3 * Math.Sin(t * 1.3 + i * 2.1)), s = 0.55 + 1.15 * Math.Pow(p.Rnd(4002 + i * 3), 3); if (i % 3 == 0) p.I.Dot(x, y, s * 4.2, s * 4.2, Hue.Round(x, y, s * 4.2, 0, c, a * 0.32, 1, c, 0)); p.I.Dot(x, y, s, s, Hue.One(c, a));
            }
            double core = Math.Min(big * 0.13, h * 0.5); p.I.Dot(cx, cy, core, core * (p.Strip ? 1 : 0.7), Hue.Round(cx, cy, core, 0, 0xFFF6E6u, 0.85, 0.25, 0xFFD9F0u, 0.42, 1, 0xB88CFFu, 0)); p.Rim(0.7, 1.2, Hue.Line(0, 0, w, h, 0, 0xCDB4FFu, 0.75, 0.4, 0x7F6BFFu, 0.2, 1, 0xFF9AD0u, 0.65)); p.Shine(White, 0.95, 110, 1.5);
        }
        static void Drop(SkinPen p, double x, double y, double r, double a) { p.I.Dot(x, y + r * 0.12, r * 1.12, r * 1.2, Hue.One(Black, 0.22 * a)); p.I.Dot(x, y, r, r * 1.1, Hue.Line(x, y - r, x, y + r, 0, 0x0A1016u, 0.42 * a, 0.55, 0xBFD8E8u, 0.16 * a, 1, White, 0.62 * a)); p.I.Dot(x - r * 0.32, y - r * 0.4, r * 0.26, r * 0.22, Hue.One(White, 0.9 * a)); }
        static void RainStill(SkinPen p)
        {
            double w = p.W, h = p.H; uint[] city = { 0xFFC27A, 0xFF8E6B, 0x8CC4FF, 0xFFE2A8, 0xA7F0D8 }; for (int i = 0; i < (p.Strip ? 16 : 9); i++) { double r = Math.Min(h * 0.42, 22 + 34 * p.Rnd(50 + i * 4)), x = p.Rnd(51 + i * 4) * w, y = h * (0.35 + 0.6 * p.Rnd(52 + i * 4)); p.All(Hue.Round(x, y, r, 0, city[i % 5], 0.13, 0.82, city[i % 5], 0.19, 0.93, city[i % 5], 0.08, 1, city[i % 5], 0)); } p.All(Hue.Line(0, 0, 0, h, 0, 0xCFE6F5u, 0.10, 0.5, White, 0.01, 1, White, 0.05));
            int n = p.Count(1150, 190); for (int i = 0; i < n; i++) { double r = 0.7 + 2.5 * Math.Pow(p.Rnd(i * 4), 3); Drop(p, p.Rnd(i * 4 + 1) * w, p.Rnd(i * 4 + 2) * h, r, 0.55 + 0.45 * p.Rnd(i * 4 + 3)); }
        }
        static void Rain(SkinPen p)
        {
            double w = p.W, h = p.H, t = p.T; int m = p.Count(13000, 16); for (int i = 0; i < m; i++) { double lap = 5 + 9 * p.Rnd(900 + i * 3), u = SkinPen.Mod(t / lap + p.Rnd(901 + i * 3), 1), go = u + 0.045 * Math.Sin(u * 38), x = p.Rnd(902 + i * 3) * w + 3 * Math.Sin(u * 19 + i), y = go * (h + 70) - 20, l = Math.Min(80, 16 + 100 * u); p.I.Way(new[] { x, y - l, x, y }, false, 2.4, Hue.Line(x, y - l, x, y, 0, 0xD6ECFAu, 0, 1, 0xD6ECFAu, 0.30)); Drop(p, x, y, 2.9, 1); }
            p.Rim(0.8, 1.3, Hue.Line(0, 0, 0, h, 0, 0xE2F3FFu, 0.62, 0.5, 0xBBD8ECu, 0.18, 1, 0xBBD8ECu, 0.42)); p.Shine(White, 0.9, 110, 1.6);
        }
        static void Lava(SkinPen p)
        {
            double w = p.W, h = p.H, t = p.T; p.All(Hue.Line(0, h, 0, 0, 0, 0xFF4D6Du, 0.34, 0.45, 0x9A1E6Bu, 0.16, 1, 0x3B0D4Fu, 0.18)); int n = (int)Math.Max(5, Math.Min(13, w / 62)); double most = Math.Min(74, Math.Max(16, Math.Min(w, h) * 0.30)); for (int pass = 0; pass < 2; pass++) for (int i = 0; i < n; i++)
                {
                    double q = 0.10 + 0.08 * p.Rnd(i * 5), u = t * q + p.Rnd(i * 5 + 1) * 6.28, y = h * (0.52 - 0.60 * Math.Sin(u)), x = w * (i + 0.5) / n + 20 * Math.Sin(t * 0.17 + i * 1.7), r = most * (0.55 + 0.45 * p.Rnd(i * 5 + 2)), ry = r * (1 + 0.22 * Math.Cos(u) * Math.Cos(u)), hot = 0.5 + 0.5 * Math.Min(1, Math.Max(-1, (y - h * 0.4) / h * 2)); uint c = Mix(0xFF4FA0, 0xFF9A3D, hot);
                    if (pass == 0) p.I.Dot(x, y, r * 1.7, ry * 1.7, Hue.Round(x, y, r * 1.7, 0, c, 0.34, 1, c, 0)); else { p.I.Dot(x, y, r, ry, Hue.Round(x - r * 0.18, y - r * 0.24, r * 1.12, 0, Mix(c, White, 0.36), 0.58, 0.55, c, 0.44, 0.9, c, 0.33, 1, c, 0)); p.I.Dot(x - r * 0.34, y - ry * 0.42, r * 0.26, r * 0.15, Hue.Round(x - r * 0.34, y - ry * 0.42, r * 0.26, 0, White, 0.42, 1, White, 0)); }
                }
            p.All(Hue.Line(0, 0, 0, h, 0, Black, 0.26, 0.5, Black, 0.10, 1, Black, 0.05)); p.Rim(0.8, 1.4, Hue.Line(0, 0, w, h, 0, 0xFF9AC6u, 0.75, 0.5, 0xFF6A8Au, 0.26, 1, 0xFFB37Au, 0.85)); p.Glow(0xFF7A8A, 0.08, 8, 3); p.Shine(0xFFE6DC, 0.95, 110, 1.6);
        }
        static double Cell(SkinPen p) { return Math.Max(11, Math.Sqrt(p.W * p.H / 520 / 2.6)); }
        static void HiveStill(SkinPen p)
        {
            double s = Cell(p), dx = s * Math.Sqrt(3), dy = s * 1.5; p.All(Hue.Line(0, 0, p.W, p.H, 0, 0xFFB52Eu, 0.07, 0.5, Black, 0, 1, 0xFFB52Eu, 0.04)); int row = 0; for (double y = 0; y < p.H + s; y += dy, row++) for (double x = row % 2 * dx / 2; x < p.W + dx; x += dx) p.I.Stamp(cell, false, x, y, s * 0.93, s * 0.93, 0, 0.8 / s, Hue.One(0xFFB52E, 0.08));
        }
        static void Hive(SkinPen p)
        {
            double w = p.W, h = p.H, t = p.T, s = Cell(p), dx = s * Math.Sqrt(3), dy = s * 1.5; const uint g = 0xFFB52E, hi = 0xFFE7A8; int row = 0; for (double y = 0; y < h + s; y += dy, row++) for (double x = row % 2 * dx / 2; x < w + dx; x += dx)
                {
                    int id = (int)(x * 7 + y * 131); double wave = Math.Pow(Math.Max(0, Math.Sin(x * 0.012 + y * 0.009 - t * 0.7 + 1.4 * Math.Sin(y * 0.006))), 9), own = Math.Pow(Math.Max(0, Math.Sin(t * (0.3 + 0.5 * p.Rnd(id)) + 6.28 * p.Rnd(id + 1))), 14), near = p.Near ? Math.Exp(-((x - p.Px) * (x - p.Px) + (y - p.Py) * (y - p.Py)) / 7200) : 0, b = Math.Min(1, 0.17 * wave + 0.30 * own * p.Rnd(id + 2) + 0.9 * near); if (b < 0.03) continue;
                    p.I.Stamp(cell, false, x, y, s * 0.93, s * 0.93, 0, 0, Hue.One(Mix(g, hi, near), 0.30 * b)); p.I.Stamp(cell, false, x, y, s * 0.93, s * 0.93, 0, (0.8 + 0.7 * b) / s, Hue.One(Mix(g, hi, b), 0.72 * b));
                }
            p.Rim(0.8, 1.5, Hue.Line(0, 0, w, h, 0, hi, 0.85, 0.35, g, 0.25, 0.7, g, 0.2, 1, g, 0.7)); p.Shine(hi, 1, 110, 1.7);
        }
        static void Firefly(SkinPen p)
        {
            double w = p.W, h = p.H, t = p.T; p.All(Hue.Line(0, 0, 0, h, 0, 0x2E6B62u, 0.22, 0.55, 0x1B4A34u, 0.10, 1, 0x7FB04Au, 0.17)); p.All(Hue.Round(w * 0.84, h * 0.12, Math.Min(150, h), 0, 0xE6F6D8u, 0.15, 0.3, 0xCFEBC0u, 0.05, 1, White, 0)); for (int i = 0; i < p.Count(9000, 24); i++) p.I.Dot(p.Rnd(i * 3) * w, p.Rnd(i * 3 + 1) * h * 0.5, 0.6, 0.6, Hue.One(White, 0.2 + 0.35 * p.Rnd(i * 3 + 2)));
            if (h > 40) for (int i = 0; i < w / 5; i++) { double x = i * 5 + 4 * p.Rnd(i * 3 + 300), l = Math.Min(h * 0.32, 46) * (0.35 + 0.65 * p.Rnd(i * 3 + 301)), lean = (p.Rnd(i * 3 + 302) - 0.5) * 16 + 3 * Math.Sin(t * 0.8 + x * 0.02); p.I.Way(new[] { x - 1.5, h, x + lean * 0.35, h - l * 0.6, x + lean, h - l, x + lean * 0.35 + 1.6, h - l * 0.55, x + 1.7, h }, false, 0, Hue.Line(0, h, 0, h - l, 0, 0x050D08u, 0.85, 1, 0x3C6B32u, 0.42)); }
            int n = p.Count(4300, 48); for (int i = 0; i < n; i++) { double a0 = p.Rnd(i * 6 + 700) * 6.28, s1 = 0.10 + 0.16 * p.Rnd(i * 6 + 701), s2 = 0.09 + 0.17 * p.Rnd(i * 6 + 702), x = w * p.Rnd(i * 6 + 703) + 46 * Math.Sin(t * s1 * 2 + a0) + 15 * Math.Sin(t * s2 * 5 + i), y = h * (0.12 + 0.8 * p.Rnd(i * 6 + 704)) + Math.Min(30, h * 0.3) * Math.Cos(t * s2 * 2.6 + a0), a = Math.Pow(Math.Max(0, Math.Sin(t * (0.6 + 0.7 * p.Rnd(i * 6 + 705)) + a0 * 3)), 2); if (a < 0.02) continue; double r = 7 + 7 * p.Rnd(i * 6 + 701); p.I.Dot(x, y, r, r, Hue.Round(x, y, r, 0, 0xE6FF8Au, 0.62 * a, 0.3, 0xB9F05Au, 0.24 * a, 1, 0x8ED63Au, 0)); p.I.Dot(x, y, 1.3, 1.3, Hue.One(0xFBFFE2, a)); }
            p.Rim(0.8, 1.3, Hue.Line(0, 0, 0, h, 0, 0xDDF5B8u, 0.55, 0.5, 0x8EC26Au, 0.18, 1, 0xC8F07Au, 0.6)); p.Shine(0xF4FFD8, 0.95, 110, 1.6);
        }
        static void Spectrum(SkinPen p)
        {
            double w = p.W, h = p.H, t = p.T; uint[] c = { 0xFF4D5E, 0xFF9A3D, 0xFFE14D, 0x4DEB8A, 0x3DC8FF, 0x5B6BFF, 0xC05BFF }; for (int f = 0; f < (p.Strip ? 5 : 2); f++)
            {
                double x0 = p.Strip ? w * (f * 0.24 - 0.06) : f == 0 ? -w * 0.16 : w * 1.12, y0 = f % 2 == 0 ? -h * 0.25 : h * 1.2, l = p.Strip ? w * 0.3 : Math.Sqrt(w * w + h * h) * 1.25, b = Math.Atan2(h * 0.62 - y0, (p.Strip ? x0 + w * 0.3 : f == 0 ? w : 0) - x0) + 0.10 * Math.Sin(t * 0.21 + f * 2) - 0.21, d = p.Strip ? 0.012 : 0.072 + 0.014 * Math.Sin(t * 0.33 + f), k = f % 2 == 0 ? 0.29 : 0.18; const int fine = 36; for (int i = 0; i < fine; i++) { double q = i * 6.0 / (fine - 1), a = b + q * d, wide = d * 6 / fine * 0.53, v = k * 0.95 * Math.Min(1, Math.Min(i + 1, fine - i) / 7.0); int j = Math.Min(5, (int)q); uint u = Mix(c[j], c[j + 1], q - j); p.I.Way(new[] { x0, y0, x0 + Math.Cos(a - wide) * l, y0 + Math.Sin(a - wide) * l, x0 + Math.Cos(a + wide) * l, y0 + Math.Sin(a + wide) * l }, false, 0, Hue.Round(x0, y0, l, 0, White, 0, 0.18, u, v * 0.35, 0.6, u, v, 1, u, v * 0.15)); }
            }
            for (int i = 0; i < 3 && !p.Strip; i++) { double x = w * (0.18 + 0.31 * i) + 18 * Math.Sin(t * 0.13 + i * 2); p.I.Way(new[] { x, 0, x + 26 + 14 * i, 0, x + 26 + 14 * i - h * 0.42, h, x - h * 0.42, h }, false, 0, Hue.Line(x, 0, x + 40, 0, 0, White, 0.055, 1, White, 0.005)); }
            p.Glow(White, 0.08, Math.Min(9, h * 0.2), 4); double m = SkinPen.Mod(t * 0.05, 1); Func<double, Hue> run = a => { var o = new List<object>(); for (int i = 0; i <= 7; i++) { double q = SkinPen.Mod(i + m * 7, 7); int k = (int)q; o.Add(i / 7.0); o.Add(Mix(c[k], c[(k + 1) % 7], q - k)); o.Add(a); } return Hue.Line(0, 0, w, h * 0.6, o.ToArray()); }; p.Rim(0.9, 1.5, run(0.85)); p.Rim(0.6, 0.6, Hue.One(White, 0.35)); p.Shine(White, 1, 110, 1.8);
        }
    }
}

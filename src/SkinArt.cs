using System; using System.Collections.Generic;
namespace Halo
{
    // A colour or a run of colours. Kind: 0 plain, 1 along a line from X0,Y0 to X1,Y1, 2 round X0,Y0 with radius X1. Colours are 0xAARRGGBB.
    class Hue
    {
        public int Kind; public double X0, Y0, X1, Y1; public uint[] C; public double[] At;
        public static uint A(uint rgb, double a) { return (uint)Math.Round(255 * Math.Max(0, Math.Min(1, a))) << 24 | rgb & 0xFFFFFF; }
        public static Hue One(uint rgb, double a) { return new Hue { C = new[] { A(rgb, a) } }; }
        public static Hue Line(double x0, double y0, double x1, double y1, params object[] s) { return Fill(new Hue { Kind = 1, X0 = x0, Y0 = y0, X1 = x1, Y1 = y1 }, s); }
        public static Hue Round(double x, double y, double r, params object[] s) { return Fill(new Hue { Kind = 2, X0 = x, Y0 = y, X1 = Math.Max(0.5, r) }, s); }
        static Hue Fill(Hue h, object[] s) { int n = s.Length / 3; h.C = new uint[n]; h.At = new double[n]; for (int i = 0; i < n; i++) { h.At[i] = Convert.ToDouble(s[i * 3]); h.C[i] = A(Convert.ToUInt32(s[i * 3 + 1]), Convert.ToDouble(s[i * 3 + 2])); } return h; }
    }
    // What a look is drawn with. Kept this small so that it can be tried without a window.
    interface ISkinInk { void Box(double x, double y, double w, double h, double r, Hue c); void Edge(double x, double y, double w, double h, double r, double thick, Hue c); void Dot(double x, double y, double rx, double ry, Hue c); void Way(double[] p, bool smooth, double thick, Hue c);
        // A shape made once (keep the array), put down at x, y, turned and stretched. The colours are in the shape's own measure. thick 0 = filled.
        void Stamp(double[] shape, bool smooth, double x, double y, double sx, double sy, double turn, double thick, Hue c); }
    class Skin { public string Id, Name, What, Accent, Tint; public int Glass, Corners = 2; public bool Moves = true, Light; public Action<SkinPen> Still, Draw;   // Still: the part that never moves, drawn once for each size
        public void Paint(SkinPen p) { if (Still != null) Still(p); Draw(p); } }

    // One picture of a look: the place (W by H, corners R), the time in seconds, and where the pointer is.
    class SkinPen
    {
        public ISkinInk I; public double W, H, R, T, Px = -1e6, Py = -1e6; public int Seed; public bool Strip, Low;   // Strip: a bar from edge to edge, that has only one side of its own
        public bool Near { get { return Px > -200 && Py > -200 && Px < W + 200 && Py < H + 200; } }
        public double Rnd(int n) { unchecked { uint x = (uint)(n * 374761393 + (Seed + 11) * 668265263); x = (x ^ x >> 13) * 1274126177; x ^= x >> 16; return (x & 0xFFFFFF) / 16777216.0; } }
        public static double Mod(double a, double b) { a %= b; return a < 0 ? a + b : a; }
        public void All(Hue c) { I.Box(0, 0, W, H, R, c); }
        // The outline, pushed inwards by d.
        public void Rim(double d, double thick, Hue c) { if (Strip) { double y = Low ? d : H - d; I.Way(new[] { 0, y, W, y }, false, thick, c); return; } if (W - 2 * d < 4 || H - 2 * d < 4) return; I.Edge(d, d, W - 2 * d, H - 2 * d, Math.Max(0, R - d), thick, c); }
        // Soft light along the inside of the outline.
        public void Glow(uint rgb, double a, double deep, int steps) { for (int i = 0; i < steps; i++) { double k = (i + 0.5) / steps; Rim(k * deep * 0.5, k * deep, Hue.One(rgb, a / steps * (1.35 - k * 0.7))); } }
        // The rim shines where the pointer is.
        public void Shine(uint rgb, double a, double reach, double thick) { if (Near) Rim(0.8, thick, Hue.Round(Px, Py, reach, 0, rgb, a, 0.45, rgb, a * 0.35, 1, rgb, 0)); }
        public int Count(double per, int most) { return (int)Math.Max(3, Math.Min(most, W * H / per)); }
    }

    static partial class SkinArt
    {
        const uint White = 0xFFFFFF, Black = 0;
        public static readonly Skin[] All = Join(More(), new[] {
            new Skin { Id = "liquid", Name = "Liquid Glass", What = "Nearly clear, with bright edges that bend the light", Accent = "#4DA3FF", Tint = "#1C1C20", Glass = 6, Moves = false, Light = true, Draw = Liquid },
            new Skin { Id = "stars", Name = "Starlight", What = "Black and white. A sky that twinkles, and now and then a falling star", Accent = "#F2F4F8", Tint = "#000000", Glass = 82, Draw = Stars },
            new Skin { Id = "aurora", Name = "Northern Lights", What = "Green and violet curtains that drift past", Accent = "#8CF5C8", Tint = "#061420", Glass = 62, Draw = Aurora },
            new Skin { Id = "neon", Name = "Neon Nights", What = "A light that runs around every window, over a glowing grid", Accent = "#FF8AE2", Tint = "#0C0618", Glass = 74, Corners = 1, Draw = Neon },
            new Skin { Id = "pearl", Name = "Mother of Pearl", What = "Pink, mint and sky, like the inside of a shell", Accent = "#EBD9FF", Tint = "#191822", Glass = 45, Light = true, Draw = Pearl },
            new Skin { Id = "gold", Name = "Black Gold", What = "Art deco: thin gold lines with a glint that passes by", Accent = "#EBCB84", Tint = "#0B0A08", Glass = 84, Corners = 1, Still = GoldStill, Draw = Gold },
            new Skin { Id = "ember", Name = "Embers", What = "Sparks that rise from a fire below", Accent = "#FFAE7A", Tint = "#160A07", Glass = 72, Draw = Ember },
            new Skin { Id = "snow", Name = "First Snow", What = "Slow snow, and frost in the corners", Accent = "#CFEBFF", Tint = "#101C2A", Glass = 52, Still = SnowStill, Draw = Snow },
            new Skin { Id = "sakura", Name = "Sakura", What = "Petals on a quiet spring evening", Accent = "#FFBED2", Tint = "#22111B", Glass = 58, Draw = Sakura },
            new Skin { Id = "sea", Name = "Deep Sea", What = "Light from above, moving through the water", Accent = "#7FE6F5", Tint = "#04161F", Glass = 60, Draw = Sea },
            new Skin { Id = "code", Name = "Phosphor", What = "An old green screen with falling code", Accent = "#8CFFB9", Tint = "#020A05", Glass = 84, Corners = 0, Still = CodeStill, Draw = Code },
            new Skin { Id = "plan", Name = "Blueprint", What = "White lines on blue paper, measured to the millimetre", Accent = "#CFE0FF", Tint = "#0B2450", Glass = 78, Corners = 0, Moves = false, Light = true, Still = PlanStill, Draw = Plan } });
        // The brightest ones of both lists stand first.
        static Skin[] Join(Skin[] more, Skin[] first) { var l = new List<Skin>(first); l.InsertRange(4, more); l.InsertRange(2, Best()); return l.ToArray(); }
        public static Skin Find(string id) { if (string.IsNullOrEmpty(id)) return null; foreach (Skin s in All) if (s.Id == id) return s; return null; }

        // After Apple's own: the middle is almost clear, and the glass shows itself at its edge, where it bends the light. A bright line at the upper left, its echo at the lower right, a hint of colour in between, and a soft dark side that lifts it off the wallpaper. No gloss across the top: that was the glass of twenty years ago.
        static void Liquid(SkinPen p)
        {
            double w = p.W, h = p.H, bend = Math.Min(16, h * 0.32), far = Math.Max(w, 1); p.All(Hue.Line(0, 0, 0, h, 0, White, 0.055, 0.5, White, 0.02, 1, White, 0.045));
            for (int i = 0; i < 12; i++) { double k = (i + 1) / 12.0, thick = k * k * bend, a = 0.030 * (1.15 - k); p.Rim(thick / 2, thick, Hue.Line(0, 0, far * 0.8, h, 0, 0xEAF8FFu, a * 1.6, 0.35, White, a * 0.55, 0.65, White, a * 0.45, 1, 0xFFF0F8u, a * 1.4)); }   // many thin layers from the edge inwards, so that no line shows where one ends
            if (p.Near) { p.All(Hue.Round(p.Px, p.Py, 150, 0, White, 0.10, 0.45, White, 0.035, 1, White, 0)); }
            p.Rim(1.9, 1.0, Hue.Line(0, 0, w * 0.6, h, 0, Black, 0.05, 0.5, Black, 0.13, 1, Black, 0.05)); p.Rim(0.7, 1.35, Hue.Line(0, 0, w * 0.55, h, 0, White, 0.92, 0.16, White, 0.62, 0.42, White, 0.13, 0.62, White, 0.10, 0.86, White, 0.46, 1, White, 0.78)); p.Shine(White, 0.95, 120, 1.7);
        }
        static void Stars(SkinPen p)
        {
            double w = p.W, h = p.H, t = p.T; p.All(Hue.Line(0, h, w, 0, 0, White, 0, 0.38, White, 0.012, 0.5, White, 0.06, 0.62, White, 0.012, 1, White, 0)); int n = p.Count(w > 900 && h < 80 ? 620 : 1500, 190);
            for (int i = 0; i < n; i++)
            {
                double x = p.Rnd(i * 5) * w, y = p.Rnd(i * 5 + 1) * h, big = Math.Pow(p.Rnd(i * 5 + 2), 5), r = 0.45 + 1.15 * big, a = (0.25 + 0.6 * p.Rnd(i * 5 + 3)) * (0.62 + 0.38 * Math.Sin(t * (0.5 + 1.6 * p.Rnd(i * 5 + 4)) + i)); if (p.Near) { double dx = x - p.Px, dy = y - p.Py, q = Math.Exp(-(dx * dx + dy * dy) / 9000); a = Math.Min(1, a + 0.55 * q); r *= 1 + 0.35 * q; }
                p.I.Dot(x, y, r, r, Hue.One(White, a)); if (big > 0.55) { double l = 3.5 + 7 * big; p.I.Way(new[] { x - l, y, x + l, y }, false, 0.7, Hue.Line(x - l, y, x + l, y, 0, White, 0, 0.5, White, a * 0.8, 1, White, 0)); p.I.Way(new[] { x, y - l, x, y + l }, false, 0.7, Hue.Line(x, y - l, x, y + l, 0, White, 0, 0.5, White, a * 0.8, 1, White, 0)); p.I.Dot(x, y, 4.5, 4.5, Hue.Round(x, y, 4.5, 0, White, a * 0.4, 1, White, 0)); }
            }
            double lap = 8.5, k = SkinPen.Mod(t + p.Seed * 1.7, lap); if (k < 1.0) { int m = (int)Math.Floor((t + p.Seed * 1.7) / lap); double x0 = (0.1 + 0.75 * p.Rnd(9000 + m)) * w, y0 = p.Rnd(9100 + m) * h * 0.35, go = Math.Max(120, Math.Min(420, w * 0.5)), ang = h < 80 ? 0.06 : 0.42, e = 1 - Math.Pow(1 - k, 2), x = x0 + Math.Cos(ang) * go * e, y = y0 + Math.Sin(ang) * go * e, l = 90 * Math.Sin(k * Math.PI), a = Math.Sin(k * Math.PI); double bx = x - Math.Cos(ang) * l, by = y - Math.Sin(ang) * l; p.I.Way(new[] { bx, by, x, y }, false, 1.5, Hue.Line(bx, by, x + 0.1, y + 0.1, 0, White, 0, 1, White, a)); p.I.Dot(x, y, 5, 5, Hue.Round(x, y, 5, 0, White, a, 0.3, White, a * 0.4, 1, White, 0)); }
            p.Rim(0.6, 1.1, Hue.Line(0, 0, w, h, 0, White, 0.62, 0.3, White, 0.13, 0.7, White, 0.13, 1, White, 0.5)); p.Shine(White, 0.9, 110, 1.4);
        }
        static void Aurora(SkinPen p)
        {
            double w = p.W, h = p.H, t = p.T * 0.22; uint[] c = { 0x3DF2A2, 0x36D6E0, 0x9A6BFF }; for (int i = 0; i < 3; i++) { double x = w * (0.5 + 0.46 * Math.Sin(t * (0.7 + i * 0.23) + i * 2.2)), r = Math.Max(w * 0.42, 140); p.I.Box(0, 0, w, h, p.R, Hue.Round(x, -r * 0.35, r, 0, c[i], 0.34, 0.6, c[i], 0.11, 1, c[i], 0)); }
            int n = (int)Math.Max(24, Math.Min(230, w / 4)); for (int i = 0; i < n; i++)
            {
                double u = (i + 0.5) / n, x = u * w, fold = 0.5 + 0.5 * Math.Sin(u * 7 + t * 2.4 + 0.9 * Math.Sin(u * 11 - t)) * Math.Sin(u * 3.1 - t * 1.3), fine = 0.78 + 0.22 * Math.Sin(u * 61 + 3 * Math.Sin(u * 9 + t * 1.7) + t), l = Math.Min(h, 300) * (0.28 + 0.72 * fold) * (0.86 + 0.14 * fine), a = (0.07 + 0.30 * fold * fold) * fine, b = w / n + 0.35, hue = 2 * Math.Max(0, Math.Min(1, u + 0.16 * Math.Sin(t + u * 4))); uint k = hue < 1 ? Mix(c[0], c[1], hue) : Mix(c[1], c[2], hue - 1); p.I.Box(x - b / 2, 0, b, l, 0, Hue.Line(0, 0, 0, l, 0, k, a * 0.35, 0.35, k, a, 1, k, 0));
            }
            for (int i = 0; i < p.Count(9000, 26); i++) p.I.Dot(p.Rnd(i * 3) * w, p.Rnd(i * 3 + 1) * h, 0.7, 0.7, Hue.One(White, 0.2 + 0.35 * p.Rnd(i * 3 + 2))); p.Rim(0.6, 1.2, Hue.Line(0, 0, w, 0, 0, c[0], 0.7, 0.5, c[1], 0.45, 1, c[2], 0.75)); p.Shine(0xC9FFE9, 0.9, 120, 1.5);
        }
        static void Neon(SkinPen p)
        {
            double w = p.W, h = p.H, t = p.T; const uint pink = 0xFF3DCB, blue = 0x29E3FF; if (h > 150)
            {
                double top = h - Math.Min(150, h * 0.34), cx = w / 2; p.I.Box(0, top - 50, w, 100, 0, Hue.Line(0, top - 50, 0, top + 50, 0, pink, 0, 0.5, pink, 0.15, 1, pink, 0)); for (int i = 0; i < 8; i++) { double q = (i + SkinPen.Mod(t * 0.22, 1)) / 8, y = top + (h - top) * q * q; p.I.Way(new[] { 0, y, w, y }, false, 0.6 + q, Hue.One(pink, 0.05 + 0.26 * q)); } for (int i = -9; i <= 9; i++) { double x1 = cx + i * w * 0.16; p.I.Way(new[] { cx + i * w * 0.028, top, x1, h }, false, 0.9, Hue.Line(0, top, 0, h, 0, pink, 0.02, 1, pink, 0.28)); }
            }
            else p.All(Hue.Line(0, 0, w, 0, 0, pink, 0.13, 0.5, 0x7A3DFFu, 0.05, 1, blue, 0.13));
            double run = p.Strip ? SkinPen.Mod(t * 0.12, 1) * 2 * Math.PI : t * 0.75, ax = Math.Cos(run) * w * 0.62, ay = Math.Sin(run) * h * 0.62; Func<double, Hue> c = a => p.Strip ? Hue.Line(-w * 0.4 + SkinPen.Mod(t * 0.1, 1) * w * 1.8 - w * 0.4, 0, SkinPen.Mod(t * 0.1, 1) * w * 1.8, 0, 0, pink, a * 0.35, 0.35, pink, a, 0.5, White, a, 0.65, blue, a, 1, blue, a * 0.35) : Hue.Line(w / 2 - ax, h / 2 - ay, w / 2 + ax, h / 2 + ay, 0, pink, a, 0.38, pink, a * 0.25, 0.62, blue, a * 0.25, 1, blue, a);
            foreach (double g in new[] { 11.0, 7.0, 4.0 }) p.Rim(g * 0.4, g, c(0.10)); p.Rim(1, 1.8, c(1)); p.Rim(1, 0.7, Hue.One(White, 0.28)); p.Shine(White, 0.9, 90, 2);
        }
        static void Pearl(SkinPen p)
        {
            double w = p.W, h = p.H, s = p.T * 0.045 + (p.Near ? p.Px / Math.Max(200, w) * 0.35 : 0); uint[] c = { 0xFFB3D9, 0xFFD9B0, 0xC9FFD9, 0xA9DEFF, 0xD0B8FF }; Func<double, Hue> run = a => { var o = new List<object>(); for (int i = 0; i <= 10; i++) { double q = SkinPen.Mod(i * 0.5 + s * 5, 5); int k = (int)q; double f = q - k; uint u = Mix(c[k], c[(k + 1) % 5], f); o.Add(i / 10.0); o.Add(u); o.Add(a * (0.72 + 0.28 * Math.Sin(i * 1.7))); } return Hue.Line(0, 0, w * 0.9, Math.Max(h, w * 0.35), o.ToArray()); };
            p.All(run(0.17)); p.All(Hue.Line(0, 0, 0, h, 0, White, 0.10, 0.4, White, 0, 1, White, 0.03)); p.Glow(White, 0.10, Math.Min(9, h * 0.2), 4); p.Rim(0.9, 1.6, run(0.95)); if (p.Near) p.All(Hue.Round(p.Px, p.Py, 150, 0, White, 0.13, 1, White, 0)); p.Shine(White, 1, 110, 1.8);
        }
        static uint Mix(uint a, uint b, double f) { uint o = 0; for (int s = 0; s < 24; s += 8) o |= (uint)Math.Round((a >> s & 255) + ((double)(b >> s & 255) - (a >> s & 255)) * f) << s; return o; }
        static void GoldStill(SkinPen p)
        {
            double w = p.W, h = p.H; const uint g = 0xE9C477; for (double x = -h; x < w; x += 7) p.I.Way(new[] { x, h, x + h, 0 }, false, 0.6, Hue.One(g, 0.035)); p.All(Hue.Line(0, 0, w, h, 0, g, 0.07, 0.5, Black, 0, 1, g, 0.05));
            if (h > 130 && w > 200) foreach (int side in new[] { 0, 1 }) { double cx = side == 0 ? 0 : w, r = Math.Min(130, h * 0.42); for (int i = 1; i <= 5; i++) { var a = new List<double>(); double q = r * i / 5; for (int k = 0; k <= 14; k++) { double u = Math.PI / 2 * k / 14; a.Add(cx + (side == 0 ? 1 : -1) * Math.Cos(u) * q); a.Add(h - Math.Sin(u) * q); } p.I.Way(a.ToArray(), true, i == 5 ? 1.2 : 0.8, Hue.One(g, 0.30 - i * 0.035)); } for (int k = 1; k < 6; k++) { double u = Math.PI / 2 * k / 6; p.I.Way(new[] { cx + (side == 0 ? 1 : -1) * Math.Cos(u) * r * 0.2, h - Math.Sin(u) * r * 0.2, cx + (side == 0 ? 1 : -1) * Math.Cos(u) * r, h - Math.Sin(u) * r }, false, 0.7, Hue.One(g, 0.13)); } }
        }
        static void Gold(SkinPen p)
        {
            double w = p.W, h = p.H; const uint g = 0xE9C477, hi = 0xFFF0C9, lo = 0x8A6428; double m = SkinPen.Mod(p.T * 0.13 + p.Seed * 0.13, 1) * (w + 700) - 350; Func<double, Hue> c = a => Hue.Line(m - 170, 0, m + 170, 90, 0, g, a * 0.72, 0.32, lo, a * 0.8, 0.5, hi, a, 0.68, lo, a * 0.8, 1, g, a * 0.72); p.Rim(0.9, 1.6, c(1)); p.Rim(4.6, 0.8, c(0.6)); if (h > 60) p.All(Hue.Line(m - 90, 0, m + 90, 60, 0, hi, 0, 0.5, hi, 0.055, 1, hi, 0)); p.Shine(hi, 1, 100, 1.8);
        }
        static void Ember(SkinPen p)
        {
            double w = p.W, h = p.H, t = p.T, f = 0.85 + 0.15 * Math.Sin(t * 1.9) * Math.Sin(t * 3.1); p.All(Hue.Line(0, h, 0, h - Math.Min(h, 190), 0, 0xFF5A1Fu, 0.30 * f, 0.4, 0xFF3A10u, 0.10 * f, 1, 0xFF3A10u, 0)); for (int i = 0; i < 3; i++) { double x = w * (0.2 + 0.3 * i) + 30 * Math.Sin(t * 0.4 + i * 2), r = Math.Max(90, Math.Min(w * 0.3, 260)); p.All(Hue.Round(x, h + r * 0.45, r, 0, 0xFFA04Au, 0.26 * f, 1, 0xFF5A1Fu, 0)); }
            int n = p.Count(2600, 74); for (int i = 0; i < n; i++) { double life = 4 + 5 * p.Rnd(i * 4), u = SkinPen.Mod(t / life + p.Rnd(i * 4 + 1), 1), x = p.Rnd(i * 4 + 2) * w + 16 * Math.Sin(t * (0.8 + p.Rnd(i * 4 + 3)) + i) * u, y = h + 6 - u * (h + 12) * (0.55 + 0.45 * p.Rnd(i * 4 + 3)), a = Math.Sin(Math.PI * Math.Min(1, u * 1.15)) * (0.6 + 0.4 * Math.Sin(t * 9 + i * 3)), r = 0.6 + 1.2 * p.Rnd(i * 4 + 5); if (a <= 0.02) continue; p.I.Dot(x, y, r * 3.4, r * 3.4, Hue.Round(x, y, r * 3.4, 0, 0xFF7A2Au, a * 0.5, 1, 0xFF7A2Au, 0)); p.I.Dot(x, y, r, r, Hue.One(Mix(0xFFE2A0, 0xFF7A2A, u), a)); }
            p.Rim(0.8, 1.4, Hue.Line(0, h, 0, 0, 0, 0xFF9A4Du, 0.95, 0.5, 0xFF6A2Au, 0.35, 1, 0xFF9A4Du, 0.16)); p.Glow(0xFF7A2A, 0.07, 8, 3); p.Shine(0xFFD9A8, 0.95, 110, 1.6);
        }
        static void SnowStill(SkinPen p)
        {
            double w = p.W, h = p.H; p.All(Hue.Line(0, 0, 0, h, 0, 0xBFE4FFu, 0.10, 0.6, White, 0, 1, White, 0.07)); double r = Math.Min(150, Math.Max(40, h * 0.5)); if (!p.Strip) foreach (int i in new[] { 0, 1, 2, 3 }) { double x = i % 2 * w, y = i / 2 * h; p.All(Hue.Round(x, y, r, 0, White, 0.26, 0.4, 0xDDF1FFu, 0.08, 1, White, 0)); if (h > 90) for (int k = 0; k < 9; k++) Fern(p, x, y, (i % 2 == 0 ? 1 : -1), (i / 2 == 0 ? 1 : -1), k, r); }
        }
        static void Snow(SkinPen p)
        {
            double w = p.W, h = p.H, t = p.T; int n = p.Count(2100, 95); for (int i = 0; i < n; i++) { double near = p.Rnd(i * 4), fall = 9 + 24 * near, y = SkinPen.Mod(p.Rnd(i * 4 + 1) * (h + 10) + t * fall, h + 10) - 5, x = SkinPen.Mod(p.Rnd(i * 4 + 2) * w + 14 * Math.Sin(t * 0.5 + i) + t * 3, w), s = 0.7 + 1.7 * near * near; p.I.Dot(x, y, s, s, Hue.One(White, 0.25 + 0.55 * near)); if (near > 0.86) p.I.Dot(x, y, s * 3, s * 3, Hue.Round(x, y, s * 3, 0, White, 0.28, 1, White, 0)); }
            p.Rim(0.8, 1.4, Hue.Line(0, 0, w, h, 0, White, 0.85, 0.4, 0xBFE4FFu, 0.26, 0.7, 0xBFE4FFu, 0.22, 1, White, 0.7)); p.Shine(White, 0.95, 110, 1.6);
        }
        static void Fern(SkinPen p, double x, double y, int sx, int sy, int k, double r)   // one needle of ice from a corner, with side branches
        {
            double a = (k + 0.5) / 9 * Math.PI / 2, l = r * (0.32 + 0.5 * p.Rnd(700 + k + (int)(x + y))), cx = Math.Cos(a) * sx, cy = Math.Sin(a) * sy; p.I.Way(new[] { x, y, x + cx * l, y + cy * l }, false, 0.8, Hue.Line(x, y, x + cx * l, y + cy * l, 0, White, 0.42, 1, White, 0)); for (int i = 1; i < 5; i++) { double q = l * i / 5, b = (l - q) * 0.34; foreach (int s in new[] { -1, 1 }) { double c = a + s * 0.95; p.I.Way(new[] { x + cx * q, y + cy * q, x + cx * q + Math.Cos(c) * sx * b, y + cy * q + Math.Sin(c) * sy * b }, false, 0.6, Hue.One(White, 0.26 * (1 - i / 5.5))); } }
        }
        static void Sakura(SkinPen p)
        {
            double w = p.W, h = p.H, t = p.T; p.All(Hue.Line(0, 0, w, h, 0, 0xFF9EC0u, 0.13, 0.5, 0xFF9EC0u, 0.015, 1, 0xB98CFFu, 0.10)); double g = Math.Min(90, h * 0.8); p.All(Hue.Round(w * 0.86, g * 0.5, g * 1.3, 0, 0xFFE3ECu, 0.17, 0.35, 0xFFC4D8u, 0.07, 1, 0xFFC4D8u, 0));
            int n = p.Count(5200, 44); for (int i = 0; i < n; i++)
            {
                double near = p.Rnd(i * 6), y = SkinPen.Mod(p.Rnd(i * 6 + 1) * (h + 30) + t * (8 + 15 * near), h + 30) - 15, x = SkinPen.Mod(p.Rnd(i * 6 + 2) * (w + 40) + t * (7 + 9 * near) + 18 * Math.Sin(t * 0.7 + i * 1.3), w + 40) - 20, turn = t * (0.5 + p.Rnd(i * 6 + 3)) + i, flat = 0.35 + 0.65 * Math.Abs(Math.Cos(t * (0.6 + p.Rnd(i * 6 + 4)) + i)), s = (2.4 + 3.6 * near) * Math.Min(1, 0.55 + h / 260), a = 0.32 + 0.5 * near;
                p.I.Stamp(petal, true, x, y, s * flat, s, turn, 0, Hue.Line(-1, -1, 1, 1, 0, 0xFFF1F5u, a, 1, 0xFF8FB4u, a));
            }
            p.Rim(0.8, 1.3, Hue.Line(0, 0, w, h, 0, 0xFFD3E1u, 0.85, 0.45, 0xFF9EC0u, 0.24, 1, 0xCFAEFFu, 0.7)); p.Shine(0xFFF0F5, 0.95, 110, 1.6);
        }
        static void Sea(SkinPen p)
        {
            double w = p.W, h = p.H, t = p.T * 0.5; p.All(Hue.Line(0, 0, 0, h, 0, 0x4FD8F0u, 0.24, 0.35, 0x1F8FC0u, 0.10, 1, 0x001822u, 0.10)); for (int i = 0; i < 5; i++) { double x = w * (0.08 + 0.21 * i) + 26 * Math.Sin(t * 0.8 + i), b = 20 + 34 * p.Rnd(i), l = Math.Min(h, 420), a = 0.07 + 0.05 * Math.Sin(t * 1.4 + i * 2); p.I.Way(new[] { x, 0, x + b, 0, x + b * 2.1 + l * 0.35, l, x + l * 0.35 - b * 0.4, l, x, 0 }, false, 0, Hue.Line(0, 0, 0, l, 0, 0xBFF6FFu, a, 1, 0xBFF6FFu, 0)); }
            int rows = (int)Math.Max(2, Math.Min(6, h / 34)); double deep = Math.Min(h, 210); for (int k = 0; k < rows; k++) { var a = new List<double>(); var b = new List<double>(); for (double x = -20; x <= w + 20; x += 22) { double y = (k + 0.5) / rows * deep; a.Add(x); a.Add(y + 6 * Math.Sin(x * 0.045 + t * 2 + k * 1.9) + 4 * Math.Sin(x * 0.021 - t * 1.4 + k)); b.Add(x); b.Add(y + 7 * Math.Sin(x * 0.038 - t * 1.7 + k * 2.6 + 2) + 3 * Math.Sin(x * 0.08 + t + k)); } double v = 0.20 * (1 - k / (double)rows); p.I.Way(a.ToArray(), true, 1.3, Hue.One(0xBFF6FF, v)); p.I.Way(b.ToArray(), true, 0.9, Hue.One(0x7FE6F5, v * 0.8)); }
            int n = p.Count(9000, 26); for (int i = 0; i < n; i++) { double s = 0.9 + 2.6 * p.Rnd(i * 4), y = h + 8 - SkinPen.Mod(p.Rnd(i * 4 + 1) * (h + 16) + p.T * (9 + 12 * p.Rnd(i * 4)), h + 16), x = p.Rnd(i * 4 + 2) * w + 5 * Math.Sin(p.T * 1.6 + i); p.I.Dot(x, y, s, s, Hue.Round(x - s * 0.3, y - s * 0.3, s * 1.3, 0, White, 0.10, 0.7, 0xBFF6FFu, 0.22, 1, White, 0.5)); }
            p.Rim(0.8, 1.4, Hue.Line(0, 0, 0, h, 0, 0xBFF6FFu, 0.85, 0.5, 0x4FD8F0u, 0.26, 1, 0x1F8FC0u, 0.4)); p.Shine(0xE6FCFF, 0.95, 110, 1.6);
        }
        static void CodeStill(SkinPen p) { for (double y = 0; y < p.H; y += 3) p.I.Box(0, y, p.W, 1, 0, Hue.One(Black, 0.20)); p.Glow(0x39FF88, 0.09, 10, 4); }
        static void Code(SkinPen p)
        {
            double w = p.W, h = p.H, t = p.T, cw = 9, ch = 11; const uint g = 0x39FF88; int cols = (int)(w / cw); for (int i = 0; i < cols; i++)
            {
                if (p.Rnd(i * 3) < 0.45) continue; double fast = 2.5 + 5 * p.Rnd(i * 3 + 1), tail = 5 + 9 * p.Rnd(i * 3 + 2), span = h / ch + tail + 8, head = SkinPen.Mod(t * fast + p.Rnd(i * 7) * span, span); for (int k = 0; k < tail; k++) { int row = (int)head - k; if (row < 0 || row * ch > h) continue; double a = k == 0 ? 0.62 : 0.26 * (1 - k / tail); Glyph(p, i * cw + 2, row * ch + 2, (int)(p.Rnd(i * 131 + row * 17 + (int)(t * (k == 0 ? 6 : 0.7) + row)) * 1023), k == 0 ? 0xD8FFE8u : g, a); }
            }
            double s = SkinPen.Mod(t * 0.11, 1.25) * h; p.I.Box(0, s - 40, w, 44, 0, Hue.Line(0, s - 40, 0, s + 4, 0, g, 0, 1, g, 0.07)); p.Rim(0.8, 1.3, Hue.One(g, 0.62)); p.Shine(0xE6FFEF, 0.95, 90, 1.6);
        }
        static void Glyph(SkinPen p, double x, double y, int bits, uint c, double a) { p.I.Stamp(Sign(bits), false, x, y, 1, 1, 0, 0, Hue.One(c, a)); }
        static void PlanStill(SkinPen p)
        {
            double w = p.W, h = p.H; const uint l = 0xBFD6FF; for (int i = 0; i * 10 < w; i++) p.I.Way(new[] { i * 10 + 0.5, 0, i * 10 + 0.5, h }, false, i % 5 == 0 ? 0.8 : 0.5, Hue.One(l, i % 5 == 0 ? 0.13 : 0.05)); for (int i = 0; i * 10 < h; i++) p.I.Way(new[] { 0, i * 10 + 0.5, w, i * 10 + 0.5 }, false, i % 5 == 0 ? 0.8 : 0.5, Hue.One(l, i % 5 == 0 ? 0.13 : 0.05)); p.All(Hue.Line(0, 0, w, h, 0, White, 0.06, 0.5, White, 0, 1, Black, 0.10));
            p.Rim(0.8, 1.4, Hue.One(White, 0.8)); if (h > 90 && w > 160) { p.Rim(5.5, 0.6, Hue.One(White, 0.36)); foreach (int i in new[] { 0, 1, 2, 3 }) { double x = i % 2 == 0 ? 16 : w - 16, y = i / 2 == 0 ? 16 : h - 16; p.I.Way(new[] { x - 6, y, x + 6, y }, false, 0.7, Hue.One(White, 0.45)); p.I.Way(new[] { x, y - 6, x, y + 6 }, false, 0.7, Hue.One(White, 0.45)); } double r = Math.Min(150, h * 0.4); for (int i = 1; i < 4; i++) p.I.Edge(w - r * i / 3.0, h - r * i / 3.0, 2 * r * i / 3.0, 2 * r * i / 3.0, r * i / 3.0, 0.7, Hue.One(White, 0.16)); }
        }
        static void Plan(SkinPen p)
        {
            double w = p.W, h = p.H; if (p.Near) { p.I.Way(new[] { 0, p.Py, w, p.Py }, false, 0.7, Hue.Line(p.Px - 260, 0, p.Px + 260, 0, 0, White, 0, 0.5, White, 0.5, 1, White, 0)); p.I.Way(new[] { p.Px, 0, p.Px, h }, false, 0.7, Hue.Line(0, p.Py - 200, 0, p.Py + 200, 0, White, 0, 0.5, White, 0.5, 1, White, 0)); }
        }
    }
}

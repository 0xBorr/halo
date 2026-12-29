using System;
namespace Halo
{
    // The volume bar as a picture: a pill with round ends, Halo's own ring that fills with the volume, and a line of light beside it. Drawn with the small set of the living looks, so it can be tried anywhere.
    static class VolumeArt
    {
        public const double W = 324, H = 82, X = 14, Y = 13, Pw = W - 2 * X, Ph = 54, R = Ph / 2, Cx = X + R + 1, Cy = Y + R, Rr = 18, L0 = X + 66, L1 = W - X - 74;
        const uint White = 0xFFFFFF; static uint Mix(uint a, uint b, double f) { f = Math.Max(0, Math.Min(1, f)); uint o = 0; for (int s = 0; s < 24; s += 8) o |= (uint)Math.Round((a >> s & 255) + ((double)(b >> s & 255) - (a >> s & 255)) * f) << s; return o; }
        // p: 0 to 1; off: 0 to 1, how much it is muted; a, b: the two colours of Halo; ground: the colour of the glass; look: a living look, or null
        public static void Ground(ISkinInk i, uint ground)
        {
            for (int k = 7; k > 0; k--) i.Box(X - k * 1.5, Y - k * 1.5 + 2.5, Pw + k * 3, Ph + k * 3, R + k * 1.5, Hue.One(0, 0.052)); i.Box(X, Y, Pw, Ph, R, Hue.Line(0, Y, 0, Y + Ph, 0, Mix(ground, White, 0.07), 0.95, 1, ground, 0.95));
        }
        public static void Rim(ISkinInk i, uint a, uint b)
        {
            i.Box(X, Y, Pw, Ph, R, Hue.Round(Cx, Cy, 92, 0, a, 0.17, 1, a, 0)); i.Box(X, Y, Pw, Ph, R, Hue.Round(W - X, Y + Ph, 120, 0, b, 0.10, 1, b, 0)); i.Edge(X + 0.6, Y + 0.6, Pw - 1.2, Ph - 1.2, R - 0.6, 1.2, Hue.Line(X, Y, X + Pw, Y + Ph, 0, a, 0.80, 0.35, White, 0.16, 0.7, White, 0.12, 1, b, 0.75));
            i.Way(new[] { X + R, Y + 1.8, X + Pw - R, Y + 1.8 }, false, 1, Hue.Line(X + R, 0, X + Pw - R, 0, 0, White, 0, 0.3, White, 0.30, 1, White, 0));
        }
        public static void Level(ISkinInk i, double p, double off, uint a, uint b)
        {
            p = Math.Max(0, Math.Min(1, p)); double on = 1 - 0.68 * Math.Max(0, Math.Min(1, off)); uint ga = Mix(a, 0x9AA0AC, off * 0.8), gb = Mix(b, 0x9AA0AC, off * 0.8); Func<double, double[]> at = u => new[] { Cx + Rr * Math.Sin(u * 2 * Math.PI), Cy - Rr * Math.Cos(u * 2 * Math.PI) };
            Func<double, uint> tone = u => u < 0.16 ? Mix(White, ga, u / 0.16) : Mix(ga, gb, (u - 0.16) / 0.84);   // white, then blue, then peach, as in the logo
            i.Edge(Cx - Rr, Cy - Rr, 2 * Rr, 2 * Rr, Rr, 4, Hue.One(White, 0.13)); int n = (int)Math.Ceiling(p * 56); if (n > 0) { var way = new double[2 * n + 2]; for (int k = 0; k <= n; k++) { double[] q = at(p * k / n); way[2 * k] = q[0]; way[2 * k + 1] = q[1]; } foreach (double thick in new[] { 11.0, 7.5 }) i.Way(way, false, thick, Hue.Line(Cx + Rr, Cy - Rr, Cx - Rr, Cy + Rr, 0, ga, 0.13 * on, 1, gb, 0.13 * on)); }
            for (int k = 0; k < n; k++) { double u = p * k / n; double[] q = at(u), r = at(Math.Min(p, p * (k + 1) / n + (on > 0.99 ? 0.004 : 0))); i.Way(new[] { q[0], q[1], r[0], r[1] }, false, 4, Hue.One(tone(u), on)); }
            double[] e = at(p); if (n > 0) i.Dot(e[0], e[1], 9, 9, Hue.Round(e[0], e[1], 9, 0, White, 0.75 * on, 0.4, tone(p), 0.35 * on, 1, tone(p), 0)); i.Dot(e[0], e[1], 3.4, 3.4, Hue.One(White, on));
            double w = L1 - L0, f = p * w, x = L0 + f; i.Box(L0 - 3, Cy - 3, w + 6, 6, 3, Hue.One(White, 0.13)); i.Box(L0 - 6, Cy - 7, f + 12, 14, 7, Hue.Line(L0, 0, L1, 0, 0, ga, 0.12 * on, 1, gb, 0.16 * on)); i.Box(L0 - 3, Cy - 3, f + 6, 6, 3, Hue.Line(L0, 0, L1, 0, 0, White, on, 0.14, ga, on, 1, gb, on)); i.Dot(x, Cy, 15, 15, Hue.Round(x, Cy, 15, 0, White, 0.55 * on, 0.35, tone(p), 0.28 * on, 1, tone(p), 0)); i.Dot(x, Cy, 6, 6, Hue.One(White, 0.35 + 0.65 * on));
        }
    }
}

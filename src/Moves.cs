using System; using System.Collections.Generic; using System.Linq; using System.Windows; using System.Windows.Media;
namespace Halo
{
    // What you chose for the dock's previews and for windows that open, fold and dissolve. Part of halo.json.
    public class MoveSet
    {
        public bool Peek { get; set; } public double PeekSize { get; set; } public int PeekDelay { get; set; } public string PeekStyle { get; set; }   // fan, rise, fade
        public string Open { get; set; } public string Close { get; set; } public double Speed { get; set; } public bool Bubble { get; set; }   // unfold, genie, bubble, none | ash, light, ring, none
        public MoveSet() { Peek = Bubble = true; PeekSize = 1; PeekDelay = 220; PeekStyle = "fan"; Open = "unfold"; Close = "ash"; Speed = 1; }
        public int Made { get; set; }   // 2: windows come out of the dock and are drawn back into it
        public void Fix()
        {
            PeekSize = Ui.Clamp(PeekSize, 0.7, 1.6); PeekDelay = (int)Ui.Clamp(PeekDelay, 60, 1500); Speed = Ui.Clamp(Speed, 0.5, 2);
            if (!MovePage.PeekStyles.Contains(PeekStyle)) PeekStyle = "fan"; if (Made < 2) { Made = 2; Open = "genie"; Close = "dock"; } if (!MovePage.Opens.Contains(Open)) Open = "genie"; if (!MovePage.Closes.Contains(Close)) Close = "dock";
        }
        // How long a motion of this many milliseconds takes with the chosen speeds. 0 = no motion at all.
        public double Ms(double normal) { return Config.Now.AnimationMs == 0 ? 0 : normal * Ui.Clamp(Config.Now.AnimationMs / 190.0, 0.5, 1.6) / Speed; }
    }

    // Settings > Halo > Dock and animations.
    static class MovePage
    {
        public static readonly string[] PeekStyles = { "fan", "rise", "fade" }, Opens = { "genie", "unfold", "bubble", "none" }, Closes = { "dock", "ash", "light", "ring", "none" };
        static string[] Say(string[] l) { return l.Select(x => char.ToUpperInvariant(x[0]) + x.Substring(1)).ToArray(); }
        public static void Add(SetPage p)
        {
            MoveSet m = Config.Now.Moves; Action save = p.View.Save; p.Section("Dock and animations"); p.Card(
                p.Switch("\uE7C4", "Window previews", "Rest on an app in the dock to see its windows, also minimised ones", () => m.Peek, v => { m.Peek = v; save(); if (!v) DockPeek.Stow(); }),
                p.Slide("\uE740", "Preview size", null, 0.7, 1.6, 0.05, m.PeekSize, v => Math.Round(v * 100) + "%", v => { m.PeekSize = Math.Round(v, 2); save(); }, null),
                p.Slide("\uE916", "Preview delay", "How long you rest on an app first", 60, 1000, 20, m.PeekDelay, v => (int)v + " ms", v => { m.PeekDelay = (int)v; save(); }, null),
                new SetLine("\uE8A9", "Previews arrive", "Fan springs the cards out of the icon", new SetPick(Say(PeekStyles), Array.IndexOf(PeekStyles, m.PeekStyle), n => { m.PeekStyle = PeekStyles[n]; save(); })),
                p.Switch("\uE945", "Dock bubble", "A wave runs through the dock when you press the Windows key", () => m.Bubble, v => { m.Bubble = v; save(); }));
            p.Card(new SetLine("\uE8A7", "Opening and minimising", "How a window comes out of its dock icon and goes back", new SetPick(Say(Opens), Array.IndexOf(Opens, m.Open), n => { m.Open = Opens[n]; save(); Fold.Demo(true); })),
                new SetLine("\uE711", "Closing", "Dock: drawn back into its icon. The others dissolve", new SetPick(Say(Closes), Array.IndexOf(Closes, m.Close), n => { m.Close = Closes[n]; save(); Fold.Demo(false); })),
                p.Slide("\uE916", "Animation speed", "For opening, minimising and closing", 0.5, 2, 0.1, m.Speed, v => Math.Round(v, 1) + "\u00D7", v => { m.Speed = Math.Round(v, 1); save(); }, null));
        }
    }

    // Where every point of a window's picture is while it moves. No windows here, so it can be tested. u, v: 0 to 1 across the picture; t: 0 = in the icon, 1 = the whole window.
    static class FoldMath
    {
        public const int Panels = 4;
        static double Lerp(double a, double b, double t) { return a + (b - a) * t; }
        public static double Smooth(double t) { t = Ui.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }
        public static double Out(double t) { t = 1 - Ui.Clamp(t, 0, 1); return 1 - t * t * t; }
        // A hair past the goal and back; exactly 1 at the end.
        public static double Spring(double t) { t = Ui.Clamp(t, 0, 1); double c = 1.15, x = t - 1; return 1 + (c + 1) * x * x * x + c * x * x; }

        // The picture is a sheet folded in four that opens out of the icon, a genie, or a bubble. shade: 0 light, 1 dark.
        public static Point Map(string style, double u, double v, double t, Rect win, Rect icon, out double shade)
        {
            shade = 0; double ix = icon.X + icon.Width / 2, iy = icon.Y + icon.Height / 2; if (t >= 1) return new Point(win.X + u * win.Width, win.Y + v * win.Height);
            if (style == "genie" && iy > win.Y + win.Height * 0.6)
            {
                double s = 1 - t, bend = Smooth(s / 0.38), yb = Lerp(win.Bottom, iy + icon.Height / 2, Smooth(s / 0.62)), yt = Lerp(win.Y, iy - icon.Height / 2, Smooth((s - 0.2) / 0.8)), y = Lerp(yt, yb, v), q = Smooth((y - win.Y) / Math.Max(1, iy - icon.Height / 2 - win.Y)) * bend;
                shade = 0.18 * q; return new Point(Lerp(Lerp(win.X, icon.X, q), Lerp(win.Right, icon.Right, q), u), y);
            }
            if (style == "unfold")
            {
                double z = Spring(t), sx = Lerp(icon.Width / win.Width, 1, z), sy = Lerp(icon.Height / win.Height, 1, Out(t)), h = 1.0 / Panels, up = 0, deep = 0, w = (1 - v) * Panels; int k = Math.Min(Panels - 1, (int)Math.Floor(w + 1e-9)); double part = w - k;
                Func<int, double> bent = j => 1.30 * (1 - Smooth(t * 1.36 - j * 0.12)); for (int j = 0; j <= k; j++) up += h * Math.Cos(bent(j)) * (j < k ? 1 : part);
                Func<int, double> back = j => j <= 0 || j >= Panels || j % 2 == 0 ? 0 : h * (Math.Sin(bent(j - 1)) + Math.Sin(bent(j))) / 2; deep = Lerp(back(k), back(k + 1), part); shade = Math.Sin(bent(k)) * (k % 2 == 0 ? 0.10 + 0.25 * part : 0.92 - 0.42 * part);   // every second fold lies further away, and in the shade
                double far = 1 / (1 + deep * 1.5), by = Lerp(iy + icon.Height / 2, win.Bottom, Out(t)), cx = Lerp(ix, win.X + win.Width / 2, Out(t)); return new Point(cx + (u - 0.5) * win.Width * sx * far, by - up * win.Height * sy);
            }
            {
                double z = Spring(t), sx = Lerp(icon.Width / win.Width, 1, z), sy = Lerp(icon.Height / win.Height, 1, z), cx = Lerp(ix, win.X + win.Width / 2, Out(t)), cy = Lerp(iy, win.Y + win.Height / 2, z), a = u * 2 - 1, b = v * 2 - 1, round = 0.30 * (1 - t) * (1 - t * 0.4);   // bulges like a soap bubble, flat at the end
                double rx = a * Math.Sqrt(Math.Max(0, 1 - b * b * round * 1.6)), ry = b * Math.Sqrt(Math.Max(0, 1 - a * a * round * 1.6)); return new Point(cx + rx * win.Width / 2 * sx, cy + ry * win.Height / 2 * sy);
            }
        }

        // One flake of a dissolving picture. seed values a, b, c: 0 to 1. Answers the shift in units of the window's scale, its size (0 = gone), its turn and its glow.
        public static double Begins(string style, double u, double v, double a)
        {
            if (style == "light") return 0.60 * (u + v * 0.22) / 1.22 + 0.03 * a; if (style == "ring") { double x = u - 0.5, y = v - 0.5; return 0.58 * Math.Sqrt((x * x + y * y) / 0.5) + 0.05 * a; }
            return 0.44 * (0.62 * u + 0.38 * (1 - v)) + 0.16 * a;
        }
        public static void Flake(string style, double u, double v, double t, double a, double b, double c, out double dx, out double dy, out double size, out double turn, out double glow)
        {
            double l = Ui.Clamp((t - Begins(style, u, v, a)) / 0.36, 0, 1), k = Math.Pow(l, 1.55); dx = dy = turn = 0; size = 1; glow = 0; if (l <= 0) return; size = l >= 1 ? 0 : 1 - l * l; glow = l < 0.22 ? l / 0.22 : Math.Max(0, 1 - (l - 0.22) / 0.78);
            if (style == "light") { dx = 34 * k * (b - 0.3); dy = -(16 + 46 * c) * k; turn = (c - 0.5) * 1.6 * l; }
            else if (style == "ring") { double x = u - 0.5, y = v - 0.5, r = Math.Max(0.02, Math.Sqrt(x * x + y * y)), f = (50 + 110 * b) * k; dx = x / r * f; dy = y / r * f - 14 * k; turn = (c - 0.5) * 3 * l; }
            else { dx = (70 + 170 * a) * k + 12 * Math.Sin(l * 5 + b * 6) * l; dy = -(40 + 150 * b) * k + 9 * Math.Sin(l * 6 + c * 6) * l; turn = (c - 0.5) * 5 * l; }
        }
        // How the picture is cut: squares, never more than 760.
        public static void Cut(double w, double h, out int nx, out int ny) { double s = Math.Max(13, Math.Sqrt(w * h / 740)); nx = Math.Max(2, (int)Math.Floor(w / s)); ny = Math.Max(2, (int)Math.Floor(h / s)); while (nx * ny > 760) if (nx > ny) nx--; else ny--; }
        // One icon in the dock's wave. s: seconds since its turn. Answers how much larger and how much higher (parts of the icon's size).
        public static double Wave(double s, out double lift) { lift = 0; if (s <= 0 || s >= 0.75) return 0; double e = Math.Exp(-6.2 * s) * (1 - s / 0.75); lift = 0.62 * e * Math.Abs(Math.Sin(s * 11)); return 0.40 * e * Math.Sin(s * 15); }
    }
}

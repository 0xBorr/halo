using System; using System.Collections.Generic; using System.Linq;
namespace Halo
{
    // A key is not a tone. Cap and stem hit a plate; plate and case then ring in dozens of small resonances, the high ones gone within a few milliseconds.
    // So: one table of resonances per keyboard (always the same one: that is what makes it one keyboard), struck a little differently for every take.
    class KeyBody
    {
        public readonly double[] Hz, Fade, Amp;
        // peaks: middle in Hz, width in octaves, strength. fade: milliseconds at 300 Hz; slope: how much sooner the high ones die.
        public KeyBody(int seed, int count, double lo, double hi, double fade, double slope, params double[] peaks)
        {
            var r = new Random(seed); Hz = new double[count]; Fade = new double[count]; Amp = new double[count]; double step = Math.Log(hi / lo) / count;
            for (int i = 0; i < count; i++)
            {
                double f = lo * Math.Exp(step * (i + 0.15 + 0.7 * r.NextDouble())), a = 0; for (int k = 0; k + 2 < peaks.Length; k += 3) { double d = Math.Log(f / peaks[k], 2) / peaks[k + 1]; a += peaks[k + 2] * Math.Exp(-d * d); }
                Hz[i] = f; Amp[i] = a * (0.55 + 0.75 * r.NextDouble()) * (r.Next(2) == 0 ? 1 : -1); double part = Math.Pow(f / 300, -slope); Fade[i] = fade * part * (0.75 + 0.5 * r.NextDouble()); Amp[i] /= Math.Sqrt(part);   // so a peak says how much is heard, also of what dies sooner
            }
        }
    }
    class KeyKind { public KeyBody Case, Snap; public double Hit, Air, AirTop, Bounce, Room, UpPart = 0.4, UpPitch = 1.22, SnapPart, UpSnap, Late = 2; }

    partial class SoundMaker
    {
        static readonly Dictionary<string, KeyKind> kinds = new Dictionary<string, KeyKind> {
            { "creamy", new KeyKind { Case = new KeyBody(11, 36, 150, 5200, 15, 0.55, 420, 0.6, 0.95, 1000, 0.5, 0.8, 2200, 0.6, 0.5), Hit = 0.45, Air = 0.035, AirTop = 3200, Bounce = 0.12, Room = 0.16 } },
            { "thocky", new KeyKind { Case = new KeyBody(12, 34, 95, 3600, 19, 0.6, 185, 0.5, 0.85, 370, 0.5, 1, 850, 0.6, 0.75, 2000, 0.5, 0.42), Hit = 0.6, Air = 0.03, AirTop = 2200, Bounce = 0.14, Room = 0.18 } },
            { "linear", new KeyKind { Case = new KeyBody(13, 40, 180, 8000, 10, 0.5, 560, 0.6, 0.75, 1450, 0.6, 0.9, 3200, 0.6, 0.6), Hit = 0.26, Air = 0.07, AirTop = 5200, Bounce = 0.18, Room = 0.14, UpPart = 0.5 } },
            { "tactile", new KeyKind { Case = new KeyBody(14, 38, 160, 7000, 11, 0.5, 480, 0.6, 0.9, 1200, 0.6, 0.85, 2800, 0.6, 0.45), Snap = new KeyBody(24, 12, 900, 4500, 3, 0.3, 1700, 0.6, 1, 3000, 0.5, 0.5), SnapPart = 0.38, UpSnap = 0.1, Hit = 0.3, Air = 0.06, AirTop = 4200, Bounce = 0.16, Room = 0.14, Late = 8, UpPart = 0.46 } },
            { "clicky", new KeyKind { Case = new KeyBody(15, 38, 200, 7000, 9, 0.5, 640, 0.6, 0.6, 1600, 0.6, 0.7, 3000, 0.6, 0.4), Snap = new KeyBody(25, 18, 2300, 10500, 1.9, 0.12, 3300, 0.35, 0.9, 5200, 0.35, 1, 7800, 0.35, 0.5), SnapPart = 1.95, UpSnap = 0.7, Hit = 0.28, Air = 0.05, AirTop = 5200, Bounce = 0.16, Room = 0.08, Late = 13, UpPart = 0.5 } },
            { "silent", new KeyKind { Case = new KeyBody(16, 26, 90, 1600, 7, 0.6, 165, 0.5, 0.9, 340, 0.5, 0.9, 650, 0.5, 0.25), Hit = 2.4, Air = 0.04, AirTop = 1400, Room = 0.08, UpPart = 0.45, UpPitch = 1.12 } },
            { "soft", new KeyKind { Case = new KeyBody(17, 30, 120, 3400, 8, 0.55, 240, 0.5, 0.75, 520, 0.5, 1, 1200, 0.5, 0.65, 2400, 0.5, 0.28), Hit = 1.5, Air = 0.12, AirTop = 2000, Bounce = 0.08, Room = 0.12, UpPart = 0.42, UpPitch = 1.35 } },
            { "laptop", new KeyKind { Case = new KeyBody(18, 32, 260, 7000, 4.6, 0.35, 850, 0.5, 0.8, 2000, 0.5, 1, 3700, 0.5, 0.6), Hit = 0.32, Air = 0.06, AirTop = 4200, Bounce = 0.1, Room = 0.1, UpPart = 0.5 } },
            { "typewriter", new KeyKind { Case = new KeyBody(19, 44, 110, 8500, 15, 0.3, 165, 0.45, 0.45, 900, 0.5, 0.7, 2200, 0.5, 1, 4300, 0.5, 0.6), Snap = new KeyBody(29, 14, 700, 4000, 5, 0.3, 1500, 0.7, 1), SnapPart = 0.22, UpSnap = 0.1, Hit = 0.16, Air = 0.05, AirTop = 5000, Bounce = 0.24, Room = 0.2, Late = 8, UpPart = 0.3 } } };

        // One blow. hit = how long the two parts touch, in ms: the longer, the duller. rough = grain in the contact itself.
        void Strike(KeyBody m, double at, double hit, double amp, double pitch, double rough)
        {
            int s = (int)(at * 48), h = Math.Max(4, (int)(About(hit, 0.1) * 48)); var x = new double[h]; double sum = 0, grain = 0; for (int i = 0; i < h; i++) { grain = 0.6 * grain + 0.4 * (r.NextDouble() * 2 - 1); double w = Math.Sin(Math.PI * (i + 0.5) / h); x[i] = w * w * (1 + rough * 2 * grain); sum += w * w; }
            for (int k = 0; k < m.Hz.Length; k++)
            {
                double f = About(m.Hz[k] * pitch, 0.012), a = m.Amp[k] * amp * (0.62 + 0.76 * r.NextDouble()) / sum, fade = m.Fade[k] * 48; if (f > 15000 || Math.Abs(a) * sum < amp * 0.004) continue; int n = h + (int)(fade * 7); Room(s + n);   // where the finger lands decides how much each one joins in
                double w = 2 * Math.PI * f / Rate, q = Math.Exp(-1 / fade), c = 2 * q * Math.Cos(w), d = -q * q, y1 = 0, y2 = 0, z = a * Math.Sin(w); for (int i = 0; i < n; i++) { double y = c * y1 + d * y2 + (i < h ? x[i] * z : 0); y2 = y1; y1 = y; b[s + i] += y; }
            }
        }
        // The sliding and the air: noise that gets duller while it fades, never bright hiss.
        void Air(double at, double rise, double fade, double top, double amp)
        {
            int s = (int)(at * 48), n = (int)((rise + fade * 6) * 48); Room(s + n); double l1 = 0, l2 = 0, low = 0; for (int i = 0; i < n; i++)
            { double t = i / 48.0, e = t < rise ? 0.5 - 0.5 * Math.Cos(Math.PI * t / rise) : Math.Exp(-(t - rise) / fade), k = 1 - Math.Exp(-2 * Math.PI * (350 + (top - 350) * (0.35 + 0.65 * e)) / Rate); l1 += k * (r.NextDouble() * 2 - 1 - l1); l2 += k * (l1 - l2); low += 0.025 * (l2 - low); b[s + i] += (l2 - low) * e * amp * 3; }
        }
        // The desk and the wall behind it: a few soft, dull reflections, very short.
        void Desk(double part)
        {
            int n = b.Count; Room(n + 3400); int[] len = { 263, 397, 541, 719 }; var line = len.Select(x => new double[x]).ToArray(); var at = new int[4]; var dull = new double[4]; for (int i = 0; i < b.Count; i++)
            { double x = b[i], sum = 0, all = 0; for (int k = 0; k < 4; k++) { dull[k] += 0.32 * (line[k][at[k]] - dull[k]); sum += dull[k]; } for (int k = 0; k < 4; k++) { line[k][at[k]] = x * 0.5 + (dull[k] - sum * 0.5) * 0.62; at[k] = (at[k] + 1) % len[k]; all += (k & 1) == 0 ? dull[k] : -dull[k]; } b[i] = x + all * part; }
        }
        void Real(string id, int kind, bool up)
        {
            KeyKind v = kinds[id]; double p = size[kind] * (up ? v.UpPitch : 1), a = loud[kind], hit = v.Hit * (kind == KeySound.Space ? 1.25 : 1); bool wide = kind >= 1 && kind <= 3;
            if (up)
            {
                a *= v.UpPart; if (v.UpSnap > 0) Strike(v.Snap, 0.3, 0.18, v.UpSnap / v.UpPart * a, About(1.05, 0.02), 0.3); double t = About(v.UpSnap > 0 ? 3.5 : 1, 0.2);   // the stem comes up against its housing
                Air(0, 1.5, 4, v.AirTop * 1.1, v.Air * a * 1.4); Air(t, 0.15, 1.8, v.AirTop * 1.4, v.Air * a * 5); Strike(v.Case, t, hit * 0.8, a, p, 0.3); if (wide) Strike(v.Case, t + About(6, 0.2), hit * 0.7, a * 0.25, p * 1.2, 0.4); Desk(v.Room); return;
            }
            // the thump of a space bar is bigger than its click
            double at = About(v.Late, 0.15); if (v.Snap != null) Strike(v.Snap, 0, id == "clicky" ? 0.14 : 0.35, v.SnapPart * a * (kind == KeySound.Space ? 0.65 : 1), About(kind == KeySound.Space ? 0.86 : 1, 0.02), 0.35); Air(0, at, 5, v.AirTop, v.Air * a); Air(at, 0.15, 2.4, v.AirTop * 1.3, v.Air * a * 6); Strike(v.Case, at, hit, a, p, 0.3);
            if (v.Bounce > 0) Strike(v.Case, at + About(7.5, 0.25), hit * 0.8, a * About(v.Bounce, 0.4), p * 1.06, 0.4);   // it bounces once, hardly
            if (wide) { Strike(v.Case, at + About(3.2, 0.3), hit * 0.8, a * 0.3, p * 1.35, 0.5); if (id != "silent" && id != "soft") Strike(v.Case, at + About(11, 0.2), hit * 0.6, a * 0.09, p * 1.9, 0.6); }   // the two wires that keep a wide key level
            if (id == "typewriter" && kind == KeySound.Enter) { for (int i = 0; i < 7; i++) Strike(v.Snap, 34 + i * 16 + r.NextDouble() * 2, 0.3, 0.3, About(1.25, 0.04), 0.4); double[] part = { 2093, 1, 150, 4210, 0.45, 95, 5730, 0.28, 60, 8010, 0.1, 35 }; for (int i = 0; i < part.Length; i += 3) Ring(160, part[i], part[i + 2], 0.13 * part[i + 1]); }
            Desk(v.Room);
        }
    }
}

using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Text;
namespace Halo
{
    // Numbers for a key sound: how high, how long, how loud, how many separate strikes. Used to level the packs and to check that each one is what its name says.
    static class KeyMeasure
    {
        // Loudness as an ear weighs it (the K curve of ITU-R BS.1770, made for 48 kHz), over the loudest 40 milliseconds. In decibels.
        public static double Loud(SoundClip c)
        {
            double x1 = 0, x2 = 0, y1 = 0, y2 = 0, z1 = 0, z2 = 0; var d = c.Data; int win = Math.Max(1, c.Rate / 25); var e = new double[d.Length]; double sum = 0, best = 0;
            for (int i = 0; i < d.Length; i++)
            {
                double x = d[i], y = 1.53512485958697 * x - 2.69169618940638 * x1 + 1.19839281085285 * x2 + 1.69065929318241 * y1 - 0.73248077421585 * y2, z = y - 2 * y1 + y2 + 1.99004745483398 * z1 - 0.99007225036621 * z2;
                x2 = x1; x1 = x; y2 = y1; y1 = y; z2 = z1; z1 = z; e[i] = z * z; sum += e[i]; if (i >= win) sum -= e[i - win]; if (sum > best) best = sum;
            }
            return 10 * Math.Log10(Math.Max(best / win, 1e-12));
        }
        // The power of the sound in steps of about 12 Hz.
        static double[] Power(float[] d)
        {
            const int n = 4096; var re = new double[n]; var im = new double[n]; for (int i = 0; i < Math.Min(n, d.Length); i++) re[i] = d[i];
            for (int i = 1, j = 0; i < n; i++) { int bit = n >> 1; for (; (j & bit) != 0; bit >>= 1) j ^= bit; j ^= bit; if (i < j) { double t = re[i]; re[i] = re[j]; re[j] = t; } }
            for (int len = 2; len <= n; len <<= 1) { double a = -2 * Math.PI / len; for (int i = 0; i < n; i += len) for (int k = 0; k < len / 2; k++) { double cs = Math.Cos(a * k), sn = Math.Sin(a * k); int p = i + k, q = p + len / 2; double r = re[q] * cs - im[q] * sn, m = re[q] * sn + im[q] * cs; re[q] = re[p] - r; im[q] = im[p] - m; re[p] += r; im[p] += m; } }
            var o = new double[n / 2]; for (int i = 0; i < o.Length; i++) o[i] = re[i] * re[i] + im[i] * im[i]; return o;
        }
        public static double Centre(float[] d) { double[] p = Power(d); double a = 0, b = 0; for (int i = 2; i < p.Length; i++) { a += p[i]; b += p[i] * i * 48000.0 / 4096; } return a == 0 ? 0 : b / a; }
        public static double Above(float[] d, double hz) { double[] p = Power(d); int k = (int)(hz * 4096 / 48000); return p.Skip(k).Sum() / Math.Max(1e-12, p.Sum()); }
        // Milliseconds from the loudest moment until only a hundredth of the energy is left.
        public static double Decay(float[] d)
        {
            double all = 0, left = 0; int top = 0; for (int i = 0; i < d.Length; i++) { all += d[i] * d[i]; if (Math.Abs(d[i]) > Math.Abs(d[top])) top = i; } int end = d.Length; while (end > 0 && left < all * 0.01) { end--; left += d[end] * d[end]; } return Math.Max(0, end - top) / 48.0;
        }
        // Moments where the sound suddenly gets at least twice as strong, and strong enough to hear next to its loudest part. floor: that part.
        public static List<double> Strikes(float[] d, double floor)
        {
            int n = d.Length / 24; var e = new double[n]; for (int i = 0; i < n; i++) { double s = 0; for (int j = 0; j < 24; j++) s += d[i * 24 + j] * d[i * 24 + j]; e[i] = Math.Sqrt(s / 24); }   // steps of half a millisecond
            double top = e.Length == 0 ? 0 : e.Max(); var o = new List<double>(); int wait = 0; for (int i = 0; i < n; i++) { if (wait > 0) { wait--; continue; } double low = i == 0 ? 0 : 1e9; for (int j = Math.Max(0, i - 5); j < i; j++) low = Math.Min(low, e[j]); if (e[i] < top * floor || e[i] < low * 2) continue; int k = i; while (k + 1 < n && k < i + 4 && e[k + 1] > e[k]) k++; o.Add(i / 2.0); wait = Math.Max(5, k - i + 3); }
            return o;
        }
        static double Level(float[] d, int from, int to) { double s = 0; to = Math.Min(to, d.Length); for (int i = from; i < to; i++) s += d[i] * d[i]; return to <= from ? 0 : Math.Sqrt(s / (to - from)); }
        // The pitch between two moments, from how often the wave crosses zero. Only for a clear tone.
        static double Pitch(float[] d, int from, int to) { int n = 0, a = -1, b = -1; for (int i = from + 1; i < to; i++) if (d[i - 1] < 0 && d[i] >= 0) { if (a < 0) a = i; else n++; b = i; } return n == 0 ? 0 : 48000.0 * n / (b - a); }
        // Every pack must be what its name says, and "Try it" must be exactly what typing gives. Only numbers; nothing is played.
        public static string Report()
        {
            int bad = 0; var o = new StringBuilder(); Action<string, bool> is_ = (s, ok) => { if (!ok) bad++; o.AppendLine((ok ? "ok   " : "FAIL ") + s); }; var all = new Dictionary<string, SoundPack>(); foreach (string id in KeySound.Packs.Where(x => x != "own")) all[id] = SoundMaker.Make(id);
            Func<SoundClip[], Func<float[], double>, double> av = (l, f) => l.Average(c => f(c.Data)); string[] k = { "key", "space", "enter", "back", "mod" }; var mid = new Dictionary<string, double>(); var loud = new Dictionary<string, double>(); var high = new Dictionary<string, double>();
            foreach (var x in all)
            {
                SoundPack p = x.Value; for (int i = 0; i < 5; i++) foreach (bool up in new[] { false, true }) { if (i > 0 && up) continue; var l = (up ? p.Up : p.Down)[i]; o.AppendLine((x.Key + (up ? " key up" : " " + k[i])).PadRight(20) + "centre " + av(l, Centre).ToString("0").PadLeft(5) + " Hz  above 3 kHz " + (100 * av(l, d => Above(d, 3000))).ToString("0").PadLeft(3) + "%  fades in " + av(l, Decay).ToString("0.0").PadLeft(5) + " ms  loudness " + l.Average(c => Loud(c)).ToString("0.0").PadLeft(6) + " dB  peak " + l.Max(c => SoundMaker.Peak(c)).ToString("0.00")); }
                mid[x.Key] = av(p.Down[0], Centre); loud[x.Key] = p.Down[0].Average(c => Loud(c)); high[x.Key] = av(p.Down[0], d => Above(d, 3000));
            }
            foreach (var x in all) { SoundPack p = x.Value; is_(x.Key + ": space is lower than a letter", av(p.Down[1], Centre) < mid[x.Key] * 0.9); is_(x.Key + ": Enter is lower too", av(p.Down[2], Centre) < mid[x.Key] * 0.97); is_(x.Key + ": letting go is softer", p.Up[0].Average(c => Loud(c)) < loud[x.Key] - 4); is_(x.Key + ": as loud as planned", Math.Abs(loud[x.Key] - SoundMaker.loudness[x.Key]) < 1); }
            // the click of a blue switch: high, first, and apart from the key that lands after it
            foreach (string id in new[] { "clicky", "tactile", "linear" }) { var l = all[id].Down[0]; double first = av(l, d => Level(d, 0, 144)), gap = av(l, d => Level(d, 240, 336)), land = av(l, d => Enumerable.Range(7, 12).Max(i => Level(d, i * 48, i * 48 + 48))); o.AppendLine(id + ": first 3 ms " + first.ToString("0.000") + ", at 5-7 ms " + gap.ToString("0.000") + ", landing " + land.ToString("0.000")); if (id == "clicky") is_("clicky: a click, a gap, then the key lands", first > gap * 2 && land > gap * 1.5); if (id == "tactile") is_("tactile: a small bump before the key lands", first > land * 0.03 && first < land * 0.8); }
            is_("clicky: the click is high and crisp", high["clicky"] > 0.35 && all.Keys.Where(x => x != "clicky").All(x => high[x] < high["clicky"] * 0.6)); is_("clicky: also clicks on the way up", av(all["clicky"].Up[0], d => Above(d, 3000)) > 0.2);
            is_("clicky is the brightest", mid["clicky"] == mid.Values.Max()); is_("tactile and linear have no click", high["tactile"] < 0.12 && high["linear"] < 0.12); is_("thocky is the deepest of the mechanical ones, then creamy, then linear", mid["thocky"] < 450 && mid["thocky"] < mid["creamy"] * 0.8 && mid["creamy"] < mid["tactile"] && mid["creamy"] < mid["linear"] * 0.7);
            is_("silent is the softest and the dullest", loud["silent"] == loud.Values.Min() && loud["silent"] < loud["clicky"] - 9 && mid["silent"] == mid.Values.Min() && av(all["silent"].Down[0], d => Above(d, 1200)) < 0.02); is_("soft is soft and dull", loud["soft"] < loud["creamy"] - 4 && av(all["soft"].Down[0], d => Above(d, 2000)) < 0.03);
            is_("laptop is short and light", av(all["laptop"].Down[0], Decay) == all.Values.Min(p => av(p.Down[0], Decay)) && av(all["laptop"].Down[0], Decay) < 13 && loud["laptop"] < loud["linear"] - 3);
            is_("typewriter: metal, and a bell at Enter", mid["typewriter"] > 1300 && av(all["typewriter"].Down[2], Decay) > 120 && av(all["typewriter"].Down[2], d => { var tail = d.Skip(48 * 260).ToArray(); return Above(tail, 1900) - Above(tail, 2300); }) > 0.4); is_("bubble: one tone that slides up", all["bubble"].Down[0].All(c => Pitch(c.Data, 0, 720) * 1.3 < Pitch(c.Data, 1680, 2880)));
            // the preview against real key presses, through the real queue
            SoundPack halo = SoundMaker.Halo(); var mix = new SoundMixer(); Func<float[]> render = delegate { var a = new float[96000]; var part = new float[480]; for (int i = 0; i < a.Length; i += 480) { mix.Mix(part, 480, KeySound.Loud(50)); Array.Copy(part, 0, a, i, 480); } mix.Clear(); return a; };
            foreach (bool up in new[] { true, false }) foreach (string id in new[] { "creamy", "clicky", "silent" })
                {
                    KeySound.Take(new SoundSet { On = true, Up = up, Pack = id }); while (KeySound.Pull() >= 0) { } KeySound.ResetTake(); KeySound.Start(mix, KeySound.Demo, all[id], halo, new Random(3), 48000); float[] demo = render();
                    var hands = new List<KeyValuePair<int, Action>>(); for (int i = 0; i < KeySound.DemoAt.Length; i++) { uint v = KeySound.DemoKeys[i]; hands.Add(new KeyValuePair<int, Action>(KeySound.DemoAt[i], () => KeySound.Key(v, true))); hands.Add(new KeyValuePair<int, Action>(KeySound.DemoAt[i] + KeySound.DemoHold[i], () => KeySound.Key(v, false))); }
                    KeySound.ResetTake(); var r = new Random(3); foreach (var h in hands.OrderBy(x => x.Key)) { h.Value(); int code; while ((code = KeySound.Pull()) >= 0) KeySound.Start(mix, code, all[id], halo, r, 48000, h.Key); } float[] typed = render();
                    is_(id + ": the preview is sample for sample what typing gives" + (up ? "" : ", also without the release"), demo.Max() > 0.001 && demo.SequenceEqual(typed));
                }
            KeySound.Take(new SoundSet()); o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); return o.ToString();
        }
    }
}

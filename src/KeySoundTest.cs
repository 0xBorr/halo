using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace Halo
{
    // Checks for KeySound.cs. Only used by --preview; nothing is ever heard, everything is calculated into arrays and WAV files.
    static class KeySoundTest
    {
        static int good, bad; static readonly StringBuilder o = new StringBuilder(); static void Is(string what, bool ok) { if (ok) good++; else { bad++; o.AppendLine("FAIL " + what); } }
        static double Rms(float[] d, int s, int n) { double e = 0; n = Math.Min(n, d.Length - s); for (int i = s; i < s + n; i++) e += d[i] * d[i]; return n <= 0 ? 0 : Math.Sqrt(e / n); }
        static double Bright(float[] d)   // the middle of the spectrum, in Hz
        {
            const int n = 2048; double top = 0, sum = 0; for (int k = 1; k < 400; k++) { double re = 0, im = 0, w = 2 * Math.PI * k / n; for (int i = 0; i < Math.Min(n, d.Length); i++) { re += d[i] * Math.Cos(w * i); im += d[i] * Math.Sin(w * i); } double p = re * re + im * im; sum += p; top += p * k * 48000.0 / n; } return sum == 0 ? 0 : top / sum;
        }
        static byte[] Wav(int kind, int ch, int rate, int bits, Func<int, double> f, int n, bool junk)
        {
            var m = new MemoryStream(); var w = new BinaryWriter(m); Action<string> tag = s => w.Write(Encoding.ASCII.GetBytes(s)); int size = n * ch * bits / 8; tag("RIFF"); w.Write(36 + size); tag("WAVE"); if (junk) { tag("LIST"); w.Write(3); w.Write(new byte[4]); }
            tag("fmt "); w.Write(16); w.Write((short)kind); w.Write((short)ch); w.Write(rate); w.Write(rate * ch * bits / 8); w.Write((short)(ch * bits / 8)); w.Write((short)bits); tag("data"); w.Write(size);
            for (int i = 0; i < n; i++) for (int c = 0; c < ch; c++) { double v = f(i); if (kind == 3) { if (bits == 32) w.Write((float)v); else w.Write(v); } else if (bits == 8) w.Write((byte)(128 + v * 127)); else if (bits == 16) w.Write((short)(v * 32767)); else if (bits == 24) { int x = (int)(v * 8388607); w.Write((byte)x); w.Write((byte)(x >> 8)); w.Write((byte)(x >> 16)); } else w.Write((int)(v * 2147483647)); }
            return m.ToArray();
        }
        static float[] Render(SoundMixer m, float gain, int frames) { var all = new float[frames]; var part = new float[480]; for (int i = 0; i + 480 <= frames; i += 480) { m.Mix(part, 480, gain); Array.Copy(part, 0, all, i, 480); } return all; }
        static List<int> Drain() { var l = new List<int>(); int c; while ((c = KeySound.Pull()) >= 0) l.Add(c); return l; }

        // Only the sound files, in a second.
        public static void Files(string dir)
        {
            SoundPack halo = SoundMaker.Halo(); foreach (string id in KeySound.Packs.Where(x => x != "own")) { SoundPack p = SoundMaker.Make(id); var m = new SoundMixer(); KeySound.Start(m, KeySound.Demo, p, halo, new Random(3), 48000); float[] d = Render(m, KeySound.Loud(80), 72000); File.WriteAllBytes(Path.Combine(dir, "keysound-" + id + ".wav"), Wav(1, 1, 48000, 16, i => d[i], d.Length, false)); }
        }
        public static void Check(string dir)
        {
            string work = Path.Combine(dir, "keysound-files"); try
            {
                // ---- every pack
                var tone = new Dictionary<string, double>(); SoundPack halo = SoundMaker.Halo(); var clock = new Stopwatch();
                foreach (string id in KeySound.Packs.Where(x => x != "own"))
                {
                    clock.Restart(); SoundPack p = SoundMaker.Make(id); long made = clock.ElapsedMilliseconds; float top = 0, least = 9; double off = 0, longest = 0; bool fine = true, ends = true, prompt = true;
                    for (int k = 0; k < 5; k++) foreach (var l in new[] { p.Down[k], p.Up[k] }) foreach (SoundClip c in l)
                            {
                                float peak = SoundMaker.Peak(c); top = Math.Max(top, peak); least = Math.Min(least, peak); fine &= c.Data.All(x => !float.IsNaN(x) && !float.IsInfinity(x)); off = Math.Max(off, Math.Abs(c.Data.Average(x => (double)x))); longest = Math.Max(longest, c.Data.Length / 48.0);
                                ends &= c.Data[c.Data.Length - 1] == 0 && Rms(c.Data, c.Data.Length - 240, 240) < peak * 0.01; prompt &= Rms(c.Data, 0, 720) > peak * 0.02;
                            }
                    Is(id + " is heard", least > 0.025); Is(id + " does not clip", top <= 0.93); Is(id + " numbers", fine); Is(id + " has no offset", off < 0.002); Is(id + " ends in silence", ends); Is(id + " starts at once", prompt); Is(id + " is short", longest < (id == "typewriter" ? 1200 : 260)); Is(id + " takes differ", !p.Down[0][0].Data.SequenceEqual(p.Down[0][1].Data)); Is(id + " release is softer", SoundMaker.Peak(p.Up[0][0]) < SoundMaker.Peak(p.Down[0][0]));
                    double b = p.Down[0].Average(c => Bright(c.Data)), deep = p.Down[1].Average(c => Bright(c.Data)), up = p.Up[0].Average(c => Bright(c.Data)); tone[id] = b; Is(id + " space is deeper", deep < b);
                    var m = new SoundMixer(); KeySound.Start(m, KeySound.Demo, p, halo, new Random(3), 48000); float[] demo = Render(m, KeySound.Loud(100), 48000 * 3); Is(id + " demo", demo.Max(x => Math.Abs(x)) < 0.99 && Rms(demo, 0, 48000) > 0.004 && m.Count == 0 && Rms(demo, 48000 * 3 - 4800, 4800) == 0);
                    File.WriteAllBytes(Path.Combine(dir, "keysound-" + id + ".wav"), Wav(1, 1, 48000, 16, i => demo[i], demo.Length, false));
                    o.AppendLine(id + ": key " + Math.Round(b) + " Hz, space " + Math.Round(deep) + " Hz, release " + Math.Round(up) + " Hz, normal key " + Math.Round(p.Down[0].Average(c => c.Data.Length / 48.0)) + " ms, longest " + Math.Round(longest) + " ms, peak " + top.ToString("0.00") + ", loudness " + Rms(p.Down[0][0].Data, 0, 1440).ToString("0.000") + ", offset " + off.ToString("0.00000") + ", made in " + made + " ms");
                }
                Is("thocky is deepest, clicky brightest", tone["silent"] < tone["creamy"] && tone["thocky"] < tone["creamy"] && tone["soft"] < tone["creamy"] && tone["creamy"] < tone["linear"] && tone["tactile"] < tone["linear"] && tone["linear"] < tone["clicky"]);
                for (int k = 0; k < 5; k++) foreach (SoundClip c in halo.Down[k]) Is("halo sound " + k, SoundMaker.Peak(c) > 0.1 && SoundMaker.Peak(c) < 0.5 && Math.Abs(c.Data.Average(x => (double)x)) < 0.002 && c.Data[c.Data.Length - 1] == 0);

                Is("every sound of Halo is there", halo.Extra != null && halo.Extra.Length == KeySound.Named.Length); for (int k = 0; k < halo.Extra.Length; k++) { SoundClip c = halo.Extra[k]; Is("halo sound " + KeySound.Named[k], SoundMaker.Peak(c) > 0.1 && SoundMaker.Peak(c) < 0.5 && Math.Abs(c.Data.Average(x => (double)x)) < 0.002 && c.Data[c.Data.Length - 1] == 0 && c.Data.Take(48).Max(x => Math.Abs(x)) < SoundMaker.Peak(c) * 0.5); File.WriteAllBytes(Path.Combine(dir, "halo-" + KeySound.Named[k] + ".wav"), Wav(1, 1, 48000, 16, i => c.Data[i], c.Data.Length, false)); }
                foreach (int k in new[] { 2, 3, 4 }) { SoundClip c = halo.Down[k][0]; File.WriteAllBytes(Path.Combine(dir, "halo-" + new[] { "open", "close", "space" }[k - 2] + ".wav"), Wav(1, 1, 48000, 16, i => c.Data[i], c.Data.Length, false)); }

                // ---- keys
                Is("kinds", KeySound.Kind(0x20) == 1 && KeySound.Kind(0x0D) == 2 && KeySound.Kind(8) == 3 && KeySound.Kind(0xA0) == 4 && KeySound.Kind(0x5B) == 4 && KeySound.Kind(0x14) == 4 && KeySound.Kind('A') == 0 && KeySound.Kind(0x70) == 0 && KeySound.Kind(0xFF) == -1 && KeySound.Kind(0xE8) == -1 && KeySound.Kind(1) == -1 && KeySound.Kind(5000) == -1);
                var s = new SoundSet { On = true }; KeySound.Take(new SoundSet()); Drain(); KeySound.Key('A', true); KeySound.Key('A', false); KeySound.Click(0x201); KeySound.Ui("open"); Is("off is off", Drain().Count == 0);
                KeySound.Take(s); KeySound.Key('A', true); for (int i = 0; i < 30; i++) KeySound.Key('A', true); KeySound.Key('A', false); Is("repeat ignored", Drain().SequenceEqual(new[] { 0, 8 })); KeySound.Key('A', true); KeySound.Key('S', true); KeySound.Key('A', true); KeySound.Key('A', false); KeySound.Key('S', false); KeySound.Key('A', true); KeySound.Key('A', false); Is("two keys at once", Drain().SequenceEqual(new[] { 0, 0, 8, 8, 0, 8 }));
                KeySound.Key(0x20, true); KeySound.Key(0x0D, true); KeySound.Key(8, true); KeySound.Key(0xA0, true); Is("kinds are queued", Drain().SequenceEqual(new[] { 1, 2, 3, 4 })); foreach (uint k in new uint[] { 0x20, 0x0D, 8, 0xA0 }) KeySound.Key(k, false); Drain(); KeySound.Key(0xA2, true); KeySound.Key(0xA5, true); Is("AltGr is one key", Drain().Count == 1); KeySound.Key(0xA2, false); KeySound.Key(0xA5, false); Is("AltGr up", Drain().Count == 1);
                KeySound.Key('B', true); Thread.Sleep(1300); KeySound.Key('B', true); Is("a lost release does not mute a key", Drain().Count == 2); KeySound.Key('B', false); Drain(); s.Up = false; KeySound.Take(s); KeySound.Key('A', true); KeySound.Key('A', false); Is("only down", Drain().SequenceEqual(new[] { 0 }));
                KeySound.Game = true; KeySound.Key('A', true); KeySound.Key('A', false); Is("silent in a game", Drain().Count == 0 && !KeySound.InGames); s.Games = true; KeySound.Take(s); KeySound.Key('A', true); KeySound.Key('A', false); Is("also in games", Drain().Count == 1 && KeySound.InGames); KeySound.Game = false;
                s.Mouse = s.Ui = true; KeySound.Take(s); KeySound.Click(0x201); KeySound.Click(0x202); KeySound.Click(0x20A); KeySound.Ui("open"); KeySound.Ui("space"); KeySound.Ui("nonsense"); Is("mouse and Halo", Drain().SequenceEqual(new[] { 16, 17, 18, 20 }));
                s.Up = true; KeySound.Take(s); for (int i = 0; i < 500; i++) { KeySound.Key('A', true); KeySound.Key('A', false); } Is("a full queue keeps the newest", Drain().Count == 128); KeySound.Key(0x20, true); KeySound.Key(0x20, false); Is("and goes on", Drain().SequenceEqual(new[] { 1, 9 }));
                const int many = 200000; clock.Restart(); for (int i = 0; i < many; i++) KeySound.Key('A', (i & 1) == 0); double each = clock.Elapsed.TotalMilliseconds * 1000 / many; Drain(); Is("Key takes under 5 microseconds", each < 5); clock.Restart(); for (int i = 0; i < many; i++) KeySound.Key('A', true); double repeat = clock.Elapsed.TotalMilliseconds * 1000 / many; KeySound.Key('A', false); Drain(); KeySound.Take(new SoundSet()); clock.Restart(); for (int i = 0; i < many; i++) KeySound.Key('A', (i & 1) == 0); double none = clock.Elapsed.TotalMilliseconds * 1000 / many;
                o.AppendLine("Key(): " + each.ToString("0.00") + " microseconds, a repeat " + repeat.ToString("0.00") + ", switched off " + none.ToString("0.000"));

                // ---- mixing
                var pack = SoundMaker.Make("thocky"); var mix = new SoundMixer(); var rnd = new Random(1); for (int i = 0; i < 200; i++) KeySound.Start(mix, i % 5, pack, halo, rnd, 48000); Is("at most 32 voices", mix.Count == SoundMixer.Most); float[] loud = Render(mix, KeySound.Loud(100), 48000); Is("many keys do not clip", loud.Max(x => Math.Abs(x)) < 0.99f && loud.All(x => !float.IsNaN(x))); Is("mix goes quiet", mix.Count == 0 && loud[47999] == 0);
                KeySound.Start(mix, 0, pack, halo, rnd, 48000); Is("volume 0", Render(mix, KeySound.Loud(0), 48000).All(x => x == 0)); foreach (int rate in new[] { 44100, 96000, 192000 }) { KeySound.Start(mix, 0, pack, halo, rnd, rate); Is("rate " + rate, Rms(Render(mix, 1, rate), 0, rate / 50) > 0.02 && mix.Count == 0); }
                var ramp = new SoundClip { Data = Enumerable.Range(0, 4800).Select(i => (float)Math.Sin(i * 0.05) * 0.5f).ToArray() }; mix.Add(ramp, 1, 1, 100, 48000); float[] same = Render(mix, 1, 9600); Is("exact and on time", same.Take(100).All(x => x == 0) && Enumerable.Range(0, 4800).All(i => Math.Abs(same[i + 100] - ramp.Data[i]) < 1e-5));
                for (int i = 0; i < 32; i++) mix.Add(ramp, 1, 0.02f, 0, 48000); float before = Render(mix, 1, 480)[479]; var x0 = new float[480]; mix.Add(ramp, 1, 0.02f, 0, 48000); mix.Mix(x0, 480, 1); Is("no click when a voice is dropped", Math.Abs(x0[0] - before) < 0.03 && Enumerable.Range(1, 479).All(i => Math.Abs(x0[i] - x0[i - 1]) < 0.03)); mix.Clear();
                clock.Restart(); for (int i = 0; i < 100; i++) { while (mix.Count < 32) KeySound.Start(mix, 0, pack, halo, rnd, 48000); mix.Mix(x0, 480, 1); } o.AppendLine("mixing 10 ms with up to 32 voices: " + (clock.Elapsed.TotalMilliseconds / 100).ToString("0.000") + " ms"); mix.Clear(); mix.Mix(x0, 480, 1); Is("nothing playing is silent", x0.All(x => x == 0));

                // ---- your own files
                string said; Func<int, double> sine = i => 0.5 * Math.Sin(i * 0.1); foreach (var f in new[] { new[] { 1, 8 }, new[] { 1, 16 }, new[] { 1, 24 }, new[] { 1, 32 }, new[] { 3, 32 }, new[] { 3, 64 } }) for (int ch = 1; ch <= 2; ch++) { SoundClip c = SoundFiles.Wav(Wav(f[0], ch, 44100, f[1], sine, 3000, ch == 2), out said); Is("wav " + f[0] + "/" + f[1] + "/" + ch, c != null && c.Rate == 44100 && c.Data.Length == 3000 && Enumerable.Range(0, 3000).All(i => Math.Abs(c.Data[i] - sine(i)) < 0.012)); }
                byte[] ok = Wav(1, 1, 48000, 16, sine, 3000, false); Func<byte[], string> no = b => { string t; return SoundFiles.Wav(b, out t) == null ? t : null; }; Is("empty", no(new byte[0]) != null && no(null) != null && no(new byte[12]) != null); Is("text", no(Encoding.ASCII.GetBytes("this is just some text, no sound")) == "This is not a WAV file"); Is("ogg", (no(Encoding.ASCII.GetBytes("OggS plus a lot more bytes")) ?? "").Contains("OGG"));
                byte[] c1 = (byte[])ok.Clone(); c1[20] = 85; Is("compressed", (no(c1) ?? "").Contains("compressed")); c1 = (byte[])ok.Clone(); c1[22] = 0; Is("no channels", no(c1) != null); c1 = (byte[])ok.Clone(); c1[24] = c1[25] = c1[26] = c1[27] = 0; Is("no rate", no(c1) != null); c1 = (byte[])ok.Clone(); for (int i = 40; i < 44; i++) c1[i] = 255; SoundClip cc = SoundFiles.Wav(c1, out said); Is("wrong size", cc != null && cc.Data.Length == 3000); Is("cut short", SoundFiles.Wav(ok.Take(1000).ToArray(), out said).Data.Length == 478); Is("only a head", no(ok.Take(40).ToArray()) != null && no(ok.Take(44).ToArray()) != null);
                var dice = new Random(5); int crash = 0; for (int i = 0; i < 4000; i++) { var z = ok.Take(200 + dice.Next(400)).ToArray(); for (int j = 0; j < 6; j++) z[dice.Next(i % 2 == 0 ? 48 : z.Length)] = (byte)dice.Next(256); try { string t; SoundClip q = SoundFiles.Wav(z, out t); if (q == null ? string.IsNullOrEmpty(t) : q.Data.Any(v => float.IsNaN(v) || float.IsInfinity(v))) crash++; } catch (Exception) { crash++; } } Is("4000 damaged files (" + crash + ")", crash == 0);
                if (Directory.Exists(work)) Directory.Delete(work, true); Directory.CreateDirectory(work); Action<string, byte[]> put = (n, b) => { string f = Path.Combine(work, n); Directory.CreateDirectory(Path.GetDirectoryName(f)); File.WriteAllBytes(f, b); }; Func<string, SoundPack> load = n => SoundFiles.Load(Path.Combine(work, n), out said); Func<string, byte[]> text = t => Encoding.UTF8.GetBytes(t.Replace('\'', '"'));
                put("one.wav", Wav(1, 1, 48000, 16, i => i < 9600 ? 0 : 0.3 * Math.Sin(i * 0.1), 200000, false)); SoundPack mine = load("one.wav"); Is("one file", mine != null && mine.Up[0] == null && Math.Abs(SoundMaker.Peak(mine.Down[0][0]) - 0.48) < 0.05); Is("silence in front is gone and long ones are cut", mine.Down[0][0].Data.Length == 96000 && Rms(mine.Down[0][0].Data, 0, 480) > 0.2 && said.Contains("first 2 seconds")); mix.Clear(); KeySound.Start(mix, KeySound.Space, mine, halo, rnd, 48000); Is("space borrows the key sound", mix.Count == 1); mix.Clear();
                put("silent.wav", Wav(1, 1, 48000, 16, i => 0, 3000, false)); Is("silent file", load("silent.wav") == null && said.Contains("silence")); Is("not there", load("nothing.wav") == null && SoundFiles.Load("", out said) == null && SoundFiles.Load("a|b*?", out said) == null && said != "");
                put("set\\down.wav", ok); put("set\\up.wav", ok); put("set\\space.wav", ok); put("set\\enter.wav", text("broken")); mine = load("set"); Is("folder", mine != null && mine.Up[0] != null && mine.Down[1] != null && mine.Down[2] == null && said == "Using set: down, space, up"); put("none\\x.ogg", text("OggS")); Is("folder with ogg", load("none") == null && said.Contains("OGG"));
                put("mv\\s.wav", Wav(1, 2, 48000, 16, sine, 96000, false)); put("mv\\config.json", text("{'name':'Test pack','sound':'s.wav','defines':{'30':[100,80],'31':[200,90.5],'57':[300,120],'28':[400,100],'2':null,'3':[99999,50],'4':[-5,50],'5':['x',1]}}")); mine = load("mv"); Is("Mechvibes", mine != null && mine.Down[0].Length == 2 && mine.Down[1].Length == 1 && mine.Down[2].Length == 1 && mine.Down[3] == null && mine.Down[0].Any(c => Math.Abs(c.Data.Length - 3840) < 60) && said == "Using Test pack"); Is("Mechvibes by its config", load("mv\\config.json") != null);
                put("mv2\\a.wav", ok); put("mv2\\config.json", text("{'key_define_type':'multi','defines':{'30':'a.wav','57':'a.wav'}}")); Is("Mechvibes with loose files", load("mv2") != null); put("mv3\\config.json", text("{'sound':'sound.ogg','defines':{'30':[0,80]}}")); Is("Mechvibes ogg", load("mv3") == null && said.Contains("OGG")); put("mv4\\config.json", text("{'sound':'../one.wav','defines':{'30':[0,80]}}")); Is("Mechvibes stays in its folder", load("mv4") == null); foreach (string j in new[] { "{", "[]", "{}", "{'defines':3}", "{'defines':{'1':[]},'sound':'x.wav'}" }) { put("mv5\\config.json", text(j)); Is("Mechvibes damaged " + j, load("mv5") == null && !string.IsNullOrEmpty(said)); }

                // ---- older and odd settings
                string home = Config.Dir; Config real = Config.Now; try { Config.Dir = work; Action<string> cfg = t => { File.WriteAllBytes(Path.Combine(work, "halo.json"), text(t)); Config.Load(); }; cfg("{'Gap':3}"); Is("older halo.json", Config.Now.Gap == 3 && Config.Now.Sounds != null && !Config.Now.Sounds.On && !Config.Now.Sounds.Ui && !Config.Now.Sounds.Mouse && Config.Now.Sounds.Volume == 20 && Config.Now.Sounds.Pack == "linear"); cfg("{'Sounds':{'On':false,'Pack':'creamy','Volume':50}}"); Is("old start values become the new ones", Config.Now.Sounds.Volume == 20 && Config.Now.Sounds.Pack == "linear"); cfg("{'Sounds':{'On':true,'Pack':'creamy','Volume':50}}"); Is("but what you use stays", Config.Now.Sounds.Volume == 50 && Config.Now.Sounds.Pack == "creamy"); cfg("{'Sounds':null}"); Is("null", Config.Now.Sounds != null); cfg("{'Sounds':{'On':true,'Pack':null,'Volume':900,'File':null}}"); Is("odd values", Config.Now.Sounds.On && Config.Now.Sounds.Pack == "linear" && Config.Now.Sounds.Volume == 100 && Config.Now.Sounds.File == ""); Config.Now.Sounds.File = "C:\\a b\\x.wav"; Config.Now.Sounds.Pack = "own"; Config.Save(); Config.Load(); Is("saved and read", Config.Now.Sounds.File == "C:\\a b\\x.wav" && Config.Now.Sounds.Pack == "own"); } finally { Config.Dir = home; Config.Now = real; }
                Is("folder chooser", SoundDialog.Test());

                // ---- the real output, with nothing but zeros
                var t0 = new Thread(delegate()
                {
                    try
                    {
                        var w = Stopwatch.StartNew(); SoundOut x = SoundOut.Open(); double open = w.Elapsed.TotalMilliseconds; var q = new SoundMixer(); w.Restart(); x.Start(q, 0); double start = w.Elapsed.TotalMilliseconds; int steps = 0; w.Restart(); TimeSpan cpu = Process.GetCurrentProcess().TotalProcessorTime; while (w.ElapsedMilliseconds < 1000) { x.Wait(); if (steps % 20 == 0) q.Add(pack.Down[0][0], 1, 1, 0, x.Rate); x.Fill(q, 0); steps++; } double used = (Process.GetCurrentProcess().TotalProcessorTime - cpu).TotalMilliseconds;
                        w.Restart(); x.Stop(); double stop = w.Elapsed.TotalMilliseconds; w.Restart(); bool cur = x.Current(); double ask = w.Elapsed.TotalMilliseconds; w.Restart(); x.Start(q, 0); double again = w.Elapsed.TotalMilliseconds; x.Wait(); x.Stop(); x.Close(); w.Restart(); x = SoundOut.Open(); double second = w.Elapsed.TotalMilliseconds; x.Close(); Func<double, string> ms = v => v.ToString("0.0") + " ms"; Is("still the default", cur); Is("steady stream", steps > 50);
                        o.AppendLine("output (silent): " + x.Rate + " Hz, step " + ms(1000.0 * x.Period / x.Rate) + ", buffer " + ms(1000.0 * x.Frames / x.Rate) + ", first open " + ms(open) + ", open again " + ms(second) + ", start " + ms(start) + ", after a pause " + ms(ask + again) + ", stop " + ms(stop) + ", " + steps + " steps in a second using " + ms(used) + " of processor");
                    }
                    catch (Exception e) { o.AppendLine("output NOT tested: " + e.Message); }
                }); t0.SetApartmentState(ApartmentState.MTA); t0.Start(); if (!t0.Join(8000)) { bad++; o.AppendLine("FAIL output hangs"); }
                if (!o.ToString().Contains("output NOT tested"))
                {
                    Drain(); KeySound.Take(new SoundSet { On = true, Volume = 0 }); KeySound.Trial(pack); Thread.Sleep(150); Is("asleep before the first key", KeySound.State == 0); KeySound.Key(65, true); KeySound.Key(65, false); clock.Restart(); while (KeySound.State != 2 && clock.ElapsedMilliseconds < 1000) Thread.Sleep(1); long first = clock.ElapsedMilliseconds; Is("wakes up", KeySound.State == 2);
                    for (int i = 0; i < 20; i++) { KeySound.Key(66, true); Thread.Sleep(20); KeySound.Key(66, false); Thread.Sleep(20); } Is("plays on", KeySound.State == 2); clock.Restart(); while (KeySound.State == 2 && clock.ElapsedMilliseconds < 4000) Thread.Sleep(5); long idle = clock.ElapsedMilliseconds; Is("stops when nobody types", KeySound.State == 1 && idle > 1300 && idle < 2500);
                    TimeSpan busy = Process.GetCurrentProcess().TotalProcessorTime; Thread.Sleep(2000); double rest = (Process.GetCurrentProcess().TotalProcessorTime - busy).TotalMilliseconds; KeySound.Key(67, true); KeySound.Key(67, false); clock.Restart(); while (KeySound.State != 2 && clock.ElapsedMilliseconds < 1000) Thread.Sleep(0); double back = clock.Elapsed.TotalMilliseconds; Is("resumes", KeySound.State == 2 && back < 60);
                    clock.Restart(); while (KeySound.State != 0 && clock.ElapsedMilliseconds < 25000) Thread.Sleep(50); Is("lets go of the device", KeySound.State == 0); o.AppendLine("the playing thread: first key " + first + " ms, stops after " + idle + " ms, whole process while idle " + rest.ToString("0") + " ms of processor in 2 s, resumes in " + back.ToString("0.0") + " ms, device closed after " + clock.ElapsedMilliseconds + " ms");
                }
            }
            catch (Exception e) { bad++; o.AppendLine("CRASH " + e); }
            finally { KeySound.Take(new SoundSet { Volume = 0 }); try { if (Directory.Exists(work)) Directory.Delete(work, true); } catch (IOException) { } }
            File.WriteAllText(Path.Combine(dir, "keysound-check.txt"), good + " passed, " + bad + " failed\r\n" + o);
        }
    }
}

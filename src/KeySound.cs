using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Halo
{
    // Saved inside halo.json. Everything is off until you switch it on.
    public class SoundSet
    {
        public bool On { get; set; }          // a sound for every key
        public string Pack { get; set; }      // one of KeySound.Packs
        public int Volume { get; set; }       // 0 to 100, apart from the Windows volume
        public string File { get; set; }      // your own WAV file, or a folder with sounds
        public bool Up { get; set; }          // also when a key comes up
        public bool Mouse { get; set; }
        public bool Ui { get; set; }          // panels and workspaces
        public bool Games { get; set; }       // also while a full-screen game is in front
        public SoundSet() { Pack = "linear"; Volume = 20; File = ""; Up = true; }
        public void Fix() { Pack = (Pack ?? "").Trim().ToLowerInvariant(); if (Array.IndexOf(KeySound.Packs, Pack) < 0) Pack = "linear"; if (!On && Pack == "creamy" && Volume == 50) { Pack = "linear"; Volume = 20; }   // the old start values, never used
            Volume = Math.Max(0, Math.Min(100, Volume)); File = File ?? ""; }
    }

    class SoundClip { public float[] Data; public int Rate = 48000; }
    // For each kind of key a few takes of the same sound, so a word never sounds like a machine gun. No take = borrow the one of a normal key.
    class SoundPack { public SoundClip[] Extra; public readonly SoundClip[][] Down = new SoundClip[5][], Up = new SoundClip[5][]; }

    // Sounds for the keyboard, the mouse and Halo itself.
    // Privacy: a key is turned into one of five kinds at once and forgotten. Nothing is logged or saved, and the pitch is random, not tied to the key.
    public static class KeySound
    {
        public static readonly string[] Packs = { "creamy", "thocky", "linear", "tactile", "clicky", "silent", "soft", "laptop", "typewriter", "bubble", "own" }, Names = { "Creamy mechanical", "Thocky mechanical", "Linear, red switches", "Tactile, brown switches", "Clicky, blue switches", "Silent mechanical", "Soft keys, rubber dome", "Laptop", "Typewriter", "Bubble", "My own sounds" };
        internal const int Normal = 0, Space = 1, Enter = 2, Back = 3, Modifier = 4, Released = 8, MouseDown = 16, MouseUp = 17, Opening = 18, Closing = 19, Moving = 20, Tick = 21, Demo = 30;

        static volatile bool on, ups, mouse, ui, games; public static volatile bool Game;   // Game: a full-screen game is in front, set by Keys.Enable
        static float gain; static volatile SoundPack pack; static volatile string want = "", have = ""; static volatile bool pending; static Thread thread; static readonly AutoResetEvent wake = new AutoResetEvent(false);
        public static bool InGames { get { return on && games; } }   // then the keyboard hook stays while a game runs

        // ---- called from the keyboard and mouse hook: decide, queue, return
        static readonly int[] held = new int[256]; static long ctrl;   // only while a key is down: when it was last reported, to tell a repeat from a press
        static readonly int[] ring = new int[128]; static int head, tail; const int Stale = 1200;   // Windows waits at most a second before it starts repeating

        internal static int Kind(uint vk)   // -1 = not a real key
        {
            if (vk == 0x20) return Space; if (vk == 0x0D) return Enter; if (vk == 0x08 || vk == 0x2E) return Back;
            if (vk >= 0x10 && vk <= 0x12 || vk >= 0xA0 && vk <= 0xA5 || vk == 0x5B || vk == 0x5C || vk == 0x14) return Modifier;
            return vk < 8 || vk >= 0xFF || vk == 0xE5 || vk == 0xE7 || vk == 0xE8 ? -1 : Normal;
        }
        public static void Key(uint vk, bool down)
        {
            if (!on || Game && !games) return; int k = Kind(vk); if (k < 0) return;
            if (down) { int t = Environment.TickCount | 1, was = held[vk]; held[vk] = t; if (was != 0 && unchecked(t - was) < Stale) return; } else { held[vk] = 0; if (!ups) return; }
            if (vk == 0xA2) ctrl = Stopwatch.GetTimestamp(); else if (vk == 0xA5 && Stopwatch.GetTimestamp() - ctrl < Stopwatch.Frequency / 500) return;   // AltGr arrives as Ctrl and Alt together: one sound
            Push(down ? k : k | Released);
        }
        public static void Click(int msg)   // WM_xBUTTONDOWN and UP
        {
            if (!mouse || Game && !games) return; if (msg == 0x201 || msg == 0x204 || msg == 0x207) Push(MouseDown); else if (msg == 0x202 || msg == 0x205 || msg == 0x208) Push(MouseUp);
        }
        // Halo's own sounds: "open", "close", "space" (another workspace), "tick".
        // The others are in Named: what happens and what it sounds like go together.
        internal const int First = 40; internal static readonly string[] Named = { "on", "off", "note", "place", "shot", "wrong", "hello", "bye", "sweep" };
        public static void Ui(string what) { if (!ui || Game && !games) return; int k = what == "open" ? Opening : what == "close" ? Closing : what == "space" ? Moving : what == "tick" ? Tick : Array.IndexOf(Named, what) + First; if (k >= First || k >= Opening && k <= Tick) if (k != First - 1) Push(k); }
        static void Push(int code) { int i = Interlocked.Increment(ref head) & 127; Volatile.Write(ref ring[i], code + 1); wake.Set(); }
        internal static int Pull()   // -1 = nothing waiting
        {
            int h = Volatile.Read(ref head); if (h == tail) return -1; if (unchecked(h - tail) > 128) tail = h - 128;
            int v = Interlocked.Exchange(ref ring[(tail + 1) & 127], 0); if (v == 0) return -1; tail++; return v - 1;
        }
        static void Forget() { int t = Environment.TickCount; for (int i = 0; i < 256; i++) if (held[i] != 0 && unchecked(t - held[i]) > Stale) held[i] = 0; }   // a release that got lost

        // ---- settings
        public static void Apply() { Config.Now.Sounds.Fix(); Take(Config.Now.Sounds); if (App.Preview || !(on || mouse || ui)) return; Begin(); Fetch(Config.Now.Sounds, false); }
        internal static void Take(SoundSet s) { gain = Loud(s.Volume); ups = s.Up; mouse = s.Mouse; ui = s.Ui; games = s.Games; on = s.On; }
        public static void Try() { if (App.Preview) return; Config.Now.Sounds.Fix(); Take(Config.Now.Sounds); Begin(); Fetch(Config.Now.Sounds, true); }
        internal static void Trial(SoundPack p) { gain = 0; pack = p; Begin(); }   // checks: everything runs, nothing is heard
        internal static float Loud(int volume) { double v = volume / 100.0; return (float)(v * v * 1.7); }
        static void Begin() { if (thread != null) return; thread = new Thread(Loop) { IsBackground = true, Name = "key sounds", Priority = ThreadPriority.Highest }; thread.SetApartmentState(ApartmentState.MTA); thread.Start(); Audio.Changed += delegate { moved = true; }; }
        static void Fetch(SoundSet s, bool demo)   // made on another thread; until it is ready the old sounds play on
        {
            string id = s.Pack, file = s.File, key = id + "|" + (id == "own" ? file : ""); if (key == want && pack != null) { if (demo) { if (have == key) Push(Demo); else pending = true; } return; } want = key; pending = false;   // have: what really plays now. An example waits for the new sound, so you never hear the old one
            Task.Run(() => { string said = ""; SoundPack p = null; try { p = id == "own" ? SoundFiles.Load(file, out said) : SoundMaker.Make(id); } catch (Exception e) { said = e.Message; } if (key != want) return; if (p == null) Log.Write("key sounds: " + said); pack = p ?? new SoundPack(); have = key; if (demo || pending) { pending = false; Push(Demo); } });
        }
        public static void Reread() { want = ""; }   // the file may have changed

        // ---- playing: one thread that sleeps until something is queued
        static volatile bool moved; internal static volatile int State;   // 0 no device open, 1 open but stopped, 2 playing
        const int Quiet = 1500, Release = 20000;
        [DllImport("avrt.dll", CharSet = CharSet.Unicode)] static extern IntPtr AvSetMmThreadCharacteristics(string task, ref int index);
        static void Loop()
        {
            int n = 0; try { AvSetMmThreadCharacteristics("Pro Audio", ref n); } catch (Exception e) { Log.Write("key sounds: " + e.Message); }
            var mix = new SoundMixer(); var r = new Random(); SoundOut o = null; int failed = 0; SoundPack halo = SoundMaker.Halo(false); ThreadPool.QueueUserWorkItem(delegate { try { SoundPack all = SoundMaker.Halo(); halo.Down[4] = all.Down[4]; halo.Down[3] = all.Down[3]; halo.Down[2] = all.Down[2]; halo.Extra = all.Extra; } catch (Exception e) { Log.Write("halo sounds: " + e.Message); } });   // the first key must not wait for these
            while (true)
                try
                {
                    if (o == null) wake.WaitOne(); else if (!wake.WaitOne(Release)) { o.Close(); o = null; State = 0; Forget(); continue; }   // stopped a while ago: let the device go altogether
                    int code = Pull(); if (code < 0) continue;
                    if (failed != 0 && unchecked(Environment.TickCount - failed) < 2000) { while (Pull() >= 0) { } continue; }   // no speakers: do not try again at every key
                    if (o != null && !o.Current()) { o.Close(); o = null; } moved = false; if (o == null) o = SoundOut.Open(); failed = 0;
                    do Start(mix, code, pack, halo, r, o.Rate); while ((code = Pull()) >= 0);
                    o.Start(mix, gain); State = 2; int last = Environment.TickCount;
                    while (true)
                    {
                        bool heard = false; o.Wait(); while ((code = Pull()) >= 0) { Start(mix, code, pack, halo, r, o.Rate); heard = true; }
                        if (heard || mix.Count > 0) last = Environment.TickCount; else if (unchecked(Environment.TickCount - last) > Quiet) break;
                        if (moved) { moved = false; if (!o.Current()) { int rate = o.Rate; o.Close(); o = null; o = SoundOut.Open(); if (o.Rate != rate) mix.Clear(); o.Start(mix, gain); continue; } }   // another device became the default
                        o.Fill(mix, gain);
                    }
                    o.Stop(); State = 1; Forget();
                }
                catch (Exception e)
                {
                    // Unplugged, or Windows restarted its sound. The next key opens whatever is the default by then.
                    if (failed == 0) Log.Write("key sounds: " + e.Message); failed = Environment.TickCount | 1; mix.Clear(); State = 0; if (o != null) { o.Close(); o = null; }
                }
        }
        // "Try it" types these keys: Shift, words, Space, Backspace and Enter. When each goes down, how long it stays down (ms), and which key.
        internal static readonly int[] DemoAt = { 0, 110, 205, 330, 420, 530, 700, 790, 900, 1080 }, DemoHold = { 84, 76, 91, 72, 97, 80, 74, 88, 78, 95 }; internal static readonly uint[] DemoKeys = { 0xA0, 'H', 'A', 'L', 0x20, 'O', 'K', 8, 'E', 0x0D };
        // The same codes that Key would have queued, so the preview cannot sound different from typing.
        internal static List<KeyValuePair<int, int>> Typing(bool up) { var l = new List<KeyValuePair<int, int>>(); for (int i = 0; i < DemoAt.Length; i++) { int k = Kind(DemoKeys[i]); l.Add(new KeyValuePair<int, int>(DemoAt[i], k)); if (up) l.Add(new KeyValuePair<int, int>(DemoAt[i] + DemoHold[i], k | Released)); } return l.OrderBy(x => x.Key).ToList(); }
        internal static void Start(SoundMixer mix, int code, SoundPack p, SoundPack halo, Random r, int rate) { if (code == Demo) foreach (var x in Typing(ups)) Start(mix, x.Value, p, halo, r, rate, x.Key); else Start(mix, code, p, halo, r, rate, 0); }
        internal static void Start(SoundMixer mix, int code, SoundPack p, SoundPack halo, Random r, int rate, int wait)
        {
            if (code >= First) { if (halo.Extra != null && code - First < halo.Extra.Length) mix.Add(halo.Extra[code - First], 1, 1, (int)((long)wait * rate / 1000), rate); return; }
            if (code < 16) Play(mix, p, code & 7, (code & Released) != 0, r, rate, wait); else if (code - 16 < 6) Play(mix, halo.Down, code == MouseDown ? 0 : code == MouseUp ? 1 : code == Opening ? 2 : code == Closing ? 3 : code == Tick ? 0 : 4, r, rate, wait, code == MouseDown || code == MouseUp ? 0.05 : 0, code == Tick ? 1.25 : 1);
        }
        static void Play(SoundMixer mix, SoundPack p, int kind, bool up, Random r, int rate, int wait)
        {
            if (p == null) return; SoundClip[][] l = up ? p.Up : p.Down; double pitch = 1; if (l[kind] == null) { pitch = kind == Space ? 0.86 : kind == Enter ? 0.91 : kind == Back ? 0.95 : 1; kind = 0; } Play(mix, l, kind, r, rate, wait, 0.03, pitch);
        }
        internal static void ResetTake() { lastTake = null; }
        static SoundClip lastTake;   // never the same take twice in a row
        static void Play(SoundMixer mix, SoundClip[][] l, int kind, Random r, int rate, int wait, double vary, double pitch)
        {
            SoundClip[] takes = l[kind]; if (takes == null || takes.Length == 0) return; int pick = r.Next(takes.Length); if (takes.Length > 1 && takes[pick] == lastTake) pick = (pick + 1) % takes.Length; lastTake = takes[pick]; mix.Add(takes[pick], pitch * (1 + (r.NextDouble() - 0.5) * vary), (float)(vary == 0 ? 1 : 0.78 + r.NextDouble() * 0.22), (int)((long)wait * rate / 1000), rate);
        }
    }

    // Adds up everything that sounds at the same time. Never more than 32 voices, and never louder than full scale.
    class SoundMixer
    {
        public const int Most = 32; struct Voice { public SoundClip Clip; public double At, Step; public float Gain; public int Wait; }
        readonly Voice[] v = new Voice[Most]; int n; float left;   // left: what a voice was doing when it had to go, fading so it does not click
        public int Count { get { return n; } } public void Clear() { n = 0; left = 0; }
        public void Add(SoundClip c, double pitch, float gain, int wait, int rate)
        {
            if (c == null || c.Data.Length < 4) return; int i = n;
            if (n == Most) { double far = -1; for (int k = 0; k < n; k++) { double part = v[k].Wait > 0 ? 0 : v[k].At / v[k].Clip.Data.Length; if (part > far) { far = part; i = k; } } if (v[i].Wait == 0) left += At(v[i].Clip.Data, v[i].At) * v[i].Gain; } else n++;   // the one nearest its end makes room
            v[i] = new Voice { Clip = c, Step = pitch * c.Rate / rate, Gain = gain, Wait = wait };
        }
        static float At(float[] d, double at)   // a smooth curve through four points
        {
            int i = (int)at; if (i >= d.Length) return 0; float f = (float)(at - i), a = i > 0 ? d[i - 1] : 0, b = d[i], c = i + 1 < d.Length ? d[i + 1] : 0, e = i + 2 < d.Length ? d[i + 2] : 0;
            return b + 0.5f * f * (c - a + f * (2 * a - 5 * b + 4 * c - e + f * (3 * (b - c) + e - a)));
        }
        public void Mix(float[] o, int frames, float gain)
        {
            Array.Clear(o, 0, frames);
            for (int k = n - 1; k >= 0; k--)
            {
                Voice x = v[k]; float[] d = x.Clip.Data; int i = Math.Min(frames, x.Wait); x.Wait -= i; for (; i < frames && x.At < d.Length; i++) { o[i] += At(d, x.At) * x.Gain; x.At += x.Step; }
                if (x.At >= d.Length) v[k] = v[--n]; else v[k] = x;
            }
            for (int i = 0; i < frames; i++) { float s = o[i] + left; left *= 0.98f; o[i] = Soft(s * gain); } if (Math.Abs(left) < 1e-5f) left = 0;
        }
        internal static float Soft(float s) { float a = Math.Abs(s); if (a <= 0.8f) return s; a = 0.8f + 0.18f * (float)Math.Tanh((a - 0.8f) / 0.18f); return s < 0 ? -a : a; }
    }

    // ================================================================ the sounds, all calculated: short bursts of filtered noise and struck, quickly damped resonances
    partial class SoundMaker
    {
        const int Rate = 48000; readonly Random r; readonly List<double> b = new List<double>(); SoundMaker(Random x) { r = x; }
        double About(double v, double part) { return v * (1 + (r.NextDouble() * 2 - 1) * part); }
        void Room(int n) { while (b.Count < n) b.Add(0); }
        void Noise(double at, double hz, double q, double fade, double amp)   // times in milliseconds
        {
            hz = About(hz, 0.05); amp = About(amp, 0.12); int s = (int)(at * 48), n = (int)(fade * 7 * 48); Room(s + n); double w = 2 * Math.PI * hz / Rate, al = Math.Sin(w) / (2 * q), a0 = 1 + al, b0 = al / a0, a1 = -2 * Math.Cos(w) / a0, a2 = (1 - al) / a0, x1 = 0, x2 = 0, y1 = 0, y2 = 0; double even = 1.6 / Math.Sqrt(Math.Min(1, hz / q / 9000));   // a narrow band lets less through
            for (int i = 0; i < n; i++) { double x = r.NextDouble() * 2 - 1, y = b0 * (x - x2) - a1 * y1 - a2 * y2; x2 = x1; x1 = x; y2 = y1; y1 = y; b[s + i] += y * even * amp * Math.Min(1, i / 10.0) * Math.Exp(-i / (fade * 48)); }
        }
        // A struck glass: a soft start, and overtones that die sooner than the note itself.
        void Glass(double at, double hz, double fade, double amp)
        {
            double[] part = { 1, 2.003, 3.01, 5.2 }, much = { 1, 0.26, 0.10, 0.03 }, last = { 1, 0.6, 0.38, 0.16 }; int s = (int)(at * 48), n = (int)(fade * 7 * 48); Room(s + n);
            for (int k = 0; k < 4; k++) { double f = hz * part[k]; if (f > 9000) break; double w = 2 * Math.PI * f / Rate, e = fade * last[k] * 48; for (int i = 0; i < n; i++) { double rise = Math.Min(1, i / 260.0); rise = rise * rise * (3 - 2 * rise); b[s + i] += (Math.Sin(w * i) + 0.35 * Math.Sin(w * 1.0025 * i)) * much[k] * amp * rise * Math.Exp(-i / e); } }
        }
        // Air that moves: a band of noise that glides from one height to another and swells in the middle.
        void Breath(double at, double hz, double to, double ms, double amp)
        {
            int s = (int)(at * 48), n = (int)(ms * 48); Room(s + n); double low = 0, band = 0; for (int i = 0; i < n; i++) { double u = i / (double)n, f = 2 * Math.Sin(Math.PI * hz * Math.Pow(to / hz, u) / Rate), x = r.NextDouble() * 2 - 1; low += f * band; double high = x - low - 0.9 * band; band += f * high; b[s + i] += band * amp * Math.Pow(Math.Sin(Math.PI * u), 1.5) * 1.6; }
        }
        // A small room around it.
        void Hall(double wet)
        {
            var dry = b.ToArray(); int tail = 48 * 420; var sum = new double[dry.Length + tail]; foreach (double d in new[] { 29.7, 37.1, 41.1, 43.7 }) { int m = (int)(d * 48); var y = new double[sum.Length]; double soft = 0; for (int i = 0; i < y.Length; i++) { double back = i >= m ? y[i - m] : 0; soft += 0.45 * (back - soft); y[i] = (i < dry.Length ? dry[i] : 0) + soft * 0.72; if (i >= m) sum[i] += y[i - m] * 0.25; } }
            Room(sum.Length); for (int i = 0; i < sum.Length; i++) b[i] += sum[i] * wet * Math.Min(1, (sum.Length - i) / 9600.0);
        }
        void Ring(double at, double hz, double fade, double amp) { Slide(at, hz, hz, 1, fade, amp); }
        void Slide(double at, double hz, double to, double over, double fade, double amp)
        {
            double k = About(1, 0.025), p = 0; amp = About(amp, 0.1); int s = (int)(at * 48), n = (int)(fade * 8 * 48); Room(s + n);
            for (int i = 0; i < n; i++) { double part = Math.Min(1, i / (over * 48)); p += 2 * Math.PI * k * (hz + (to - hz) * part) / Rate; b[s + i] += Math.Sin(p) * amp * Math.Min(1, i / 24.0) * Math.Exp(-i / (fade * 48)); }
        }
        SoundClip Done()   // no rumble or offset, and a clean end
        {
            double k = Math.Exp(-2 * Math.PI * 55 / Rate); for (int pass = 0; pass < 2; pass++) { double x = 0, y = 0; for (int i = 0; i < b.Count; i++) { double v = b[i]; y = k * (y + v - x); x = v; b[i] = y; } }
            double top = b.Max(v => Math.Abs(v)); int n = b.Count; while (n > 480 && Math.Abs(b[n - 1]) < top * 0.0006) n--; int end = Math.Min(n / 3, 240); var d = new float[n]; for (int i = 0; i < n; i++) d[i] = (float)(b[i] * Math.Min(1, (n - 1 - i) / (double)end)); return new SoundClip { Data = d };
        }
        // The sounds a notification can have: one, two or three soft notes of the same chord.
        public static SoundClip Note(string name)
        {
            var s = new SoundMaker(new Random(77)); const double D4 = 293.66, A4 = 440, D5 = 587.33, F5 = 739.99, A5 = 880, D6 = 1174.66;
            if (name == "Pearl") { s.Glass(0, D5, 90, 0.42); s.Glass(80, F5, 110, 0.42); s.Glass(160, A5, 210, 0.48); s.Hall(0.26); }
            else if (name == "Calm") { s.Glass(0, D4, 330, 0.5); s.Glass(14, A4, 280, 0.34); s.Glass(30, F5, 170, 0.10); s.Breath(0, 300, 700, 420, 0.06); s.Hall(0.34); }
            else if (name == "Wood") { s.Glass(0, A4, 42, 0.6); s.Glass(115, D5, 58, 0.6); s.Ring(0, A4 * 3.9, 7, 0.05); s.Ring(115, D5 * 3.9, 7, 0.05); s.Hall(0.12); }
            else { s.Glass(0, F5, 150, 0.45); s.Glass(95, D6, 230, 0.5); s.Glass(95, A5, 200, 0.22); s.Hall(0.3); } return s.Done();
        }
        static readonly double[] size = { 1, 0.72, 0.82, 0.9, 0.95 }, loud = { 1, 1.15, 1.1, 1, 0.85 };   // bigger keys sound deeper
        void Key(string id, int kind, bool up)
        {
            if (kinds.ContainsKey(id)) { Real(id, kind, up); return; } double k = size[kind], a = loud[kind] * (up ? 0.42 : 1);   // else: bubble
            double f = (up ? 560 : 330) * k, fade = up ? 13 : 21; Slide(0, f, f * (up ? 1.7 : 2.4), up ? 28 : 46, fade, 0.85 * a); Slide(0, f * 2, f * 4.4, 40, fade * 0.45, 0.1 * a); Air(0, 1, 2, 1200, 0.05 * a);
        }
        public static SoundPack Make(string id)
        {
            var p = new SoundPack(); var r = new Random(7919 + id.Length * 131 + id[0]); const int takes = 8;
            for (int k = 0; k < 5; k++) { p.Down[k] = new SoundClip[takes]; p.Up[k] = new SoundClip[takes]; for (int i = 0; i < takes; i++) { var d = new SoundMaker(r); d.Key(id, k, false); p.Down[k][i] = d.Done(); var u = new SoundMaker(r); u.Key(id, k, true); p.Up[k][i] = u.Done(); } }
            Even(p, loudness[id]); return p;
        }
        // How loud a normal key of each pack is to an ear (KeyMeasure.Loud, in decibels): mechanical ones alike, soft and laptop keys clearly softer, silent ones softest.
        internal static readonly Dictionary<string, double> loudness = new Dictionary<string, double> { { "creamy", -19.5 }, { "thocky", -19 }, { "linear", -20 }, { "tactile", -19.5 }, { "clicky", -19.2 }, { "silent", -29 }, { "soft", -25 }, { "laptop", -24.5 }, { "typewriter", -18.5 }, { "bubble", -20.5 } };
        static void Even(SoundPack p, double db)
        {
            float f = (float)Math.Pow(10, (db - p.Down[0].Average(c => KeyMeasure.Loud(c))) / 20); foreach (SoundClip c in p.Down.Concat(p.Up).SelectMany(x => x)) { float k = Math.Min(f, 0.92f / Math.Max(1e-6f, Peak(c))); for (int i = 0; i < c.Data.Length; i++) c.Data[i] *= k; }
        }
        // The whole pack gets one factor, so the differences between keys stay.
        internal static void Level(SoundPack p, double to)
        {
            var all = p.Down.Concat(p.Up).Where(x => x != null).SelectMany(x => x).Distinct().ToList(); if (all.Count == 0) return; double mid = p.Down[0].Average(c => (double)Peak(c)), top = all.Max(c => (double)Peak(c)); if (top <= 0) return;
            float f = (float)Math.Min(to / Math.Max(mid, 1e-6), 0.92 / top); foreach (SoundClip c in all) for (int i = 0; i < c.Data.Length; i++) c.Data[i] *= f;
        }
        internal static float Peak(SoundClip c) { float m = 0; foreach (float x in c.Data) m = Math.Max(m, Math.Abs(x)); return m; }
        // In Down: 0 mouse down, 1 mouse up, 2 open, 3 close, 4 another workspace
        public static SoundPack Halo() { return Halo(true); }
        public static SoundPack Halo(bool all)
        {
            var p = new SoundPack(); var r = new Random(4242); Func<Action<SoundMaker>, double, SoundClip[]> make = (f, peak) => Enumerable.Range(0, 3).Select(i => { var s = new SoundMaker(r); f(s); var c = s.Done(); float k = (float)(peak / Peak(c)); for (int j = 0; j < c.Data.Length; j++) c.Data[j] *= k; return c; }).ToArray();
            p.Down[0] = make(s => { s.Noise(0, 2700, 1, 1.4, 0.6); s.Ring(0, 1250, 4, 0.4); s.Ring(0, 520, 7, 0.3); }, 0.36); p.Down[1] = make(s => { s.Noise(0, 3300, 1, 1, 0.6); s.Ring(0, 1700, 3, 0.4); }, 0.2);
            // One family: soft glass, always notes of the same chord (D), so whatever follows each other fits. Up is something coming, down is something going.
            if (!all) return p; Func<Action<SoundMaker>, double, SoundClip> one = (f, peak) => { var s = new SoundMaker(r); f(s); var c = s.Done(); float k = (float)(peak / Peak(c)); for (int j = 0; j < c.Data.Length; j++) c.Data[j] *= k; return c; }; const double D3 = 146.83, D4 = 293.66, F4 = 369.99, A4 = 440, D5 = 587.33, E5 = 659.26, F5 = 739.99, A5 = 880, D6 = 1174.66;
            p.Down[2] = new[] { one(s => { s.Glass(0, A4, 70, 0.6); s.Glass(55, D5, 110, 0.7); s.Breath(0, 500, 1500, 110, 0.10); s.Hall(0.20); }, 0.27) };
            p.Down[3] = new[] { one(s => { s.Glass(0, D5, 55, 0.6); s.Glass(50, A4, 85, 0.55); s.Breath(0, 1300, 450, 90, 0.08); s.Hall(0.14); }, 0.2) };
            p.Down[4] = new[] { one(s => { s.Breath(0, 260, 1100, 170, 0.34); s.Glass(40, D4, 80, 0.35); s.Glass(95, A4, 90, 0.3); s.Hall(0.18); }, 0.24) };
            p.Extra = new[] {
                one(s => { s.Glass(0, D5, 35, 0.5); s.Glass(45, A5, 60, 0.5); }, 0.2), one(s => { s.Glass(0, A5, 30, 0.4); s.Glass(45, D5, 55, 0.5); }, 0.18),   // a switch: on, off
                one(s => { s.Glass(0, F5, 150, 0.45); s.Glass(95, D6, 230, 0.5); s.Glass(95, A5, 200, 0.22); s.Hall(0.3); }, 0.3),                                  // a notification
                one(s => { s.Breath(0, 900, 240, 70, 0.22); s.Glass(42, D3, 60, 0.9); s.Glass(46, D4, 70, 0.4); s.Hall(0.1); }, 0.3),                                // a window falls into its place
                one(s => { s.Breath(0, 3600, 2400, 20, 0.5); s.Breath(62, 2600, 1700, 28, 0.45); s.Glass(80, D6, 110, 0.3); s.Hall(0.16); }, 0.26),                         // a picture is taken
                one(s => { s.Glass(0, F4, 60, 0.6); s.Glass(120, D4, 110, 0.7); s.Hall(0.1); }, 0.26),                                                              // that did not work
                one(s => { double[] n = { D3, D4, A4, D5, F5, A5 }; for (int i = 0; i < n.Length; i++) s.Glass(i * 85, n[i], 420 - i * 30, 0.5 - i * 0.045); s.Breath(0, 240, 1900, 620, 0.12); s.Hall(0.38); }, 0.36),   // Halo opens
                one(s => { double[] n = { A5, F5, D5, A4, D4, D3 }; for (int i = 0; i < n.Length; i++) s.Glass(i * 120, n[i], 240 + i * 45, 0.32 + i * 0.035); s.Breath(0, 1700, 200, 900, 0.10); s.Hall(0.38); }, 0.33),   // Halo closes
                one(s => { s.Glass(0, E5, 60, 0.4); s.Glass(50, D5, 60, 0.4); s.Breath(0, 1500, 500, 140, 0.16); s.Hall(0.15); }, 0.2) };                            // cleared away
            return p;
        }
    }

    // ================================================================ your own sounds
    static class SoundFiles
    {
        const string Ogg = "This pack uses OGG files, which Halo cannot play. Convert them to WAV first."; const long Largest = 40L << 20;
        // A WAV file, a folder with down.wav (and up, space, enter, backspace, modifier), or a Mechvibes pack. null = said tells why not.
        public static SoundPack Load(string path, out string said)
        {
            path = (path ?? "").Trim().Trim('"'); if (path == "") { said = "Choose a WAV file or a folder first"; return null; }
            try
            {
                if (File.Exists(path) && string.Equals(Path.GetFileName(path), "config.json", StringComparison.OrdinalIgnoreCase)) path = Path.GetDirectoryName(path);
                if (Directory.Exists(path)) return File.Exists(Path.Combine(path, "config.json")) ? Mechvibes(path, out said) : Folder(path, out said);
                if (!File.Exists(path)) { said = "This file or folder is not there any more"; return null; }
                SoundClip c = Read(path, out said); if (c == null) return null; bool cut; c = Tidy(c, 2000, out cut); if (c == null) { said = "There is only silence in this file"; return null; } var p = new SoundPack(); p.Down[0] = new[] { c }; SoundMaker.Level(p, 0.48); said = "Using " + Path.GetFileName(path) + (cut ? ", the first 2 seconds" : ""); return p;
            }
            catch (Exception e) { if (!(e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)) throw; said = "This could not be read: " + e.Message; return null; }
        }
        static SoundPack Folder(string dir, out string said)
        {
            if (!File.Exists(Path.Combine(dir, "down.wav"))) { said = Directory.EnumerateFiles(dir, "*.ogg").Any() ? Ogg : "There is no down.wav in this folder"; return null; }
            var p = new SoundPack(); string[] names = { "down", "space", "enter", "backspace", "modifier" }, ups = { "up", "space-up", "enter-up", "backspace-up", "modifier-up" }; var got = new List<string>();
            for (int i = 0; i < 10; i++)
            {
                string n = i < 5 ? names[i] : ups[i - 5], f = Path.Combine(dir, n + ".wav"); if (!File.Exists(f)) continue; string bad; bool cut; SoundClip c = Read(f, out bad); if (c != null) c = Tidy(c, 2000, out cut); else if (i == 0) { said = "down.wav: " + bad; return null; }
                if (c == null) { if (i == 0) { said = "There is only silence in down.wav"; return null; } continue; } (i < 5 ? p.Down : p.Up)[i % 5] = new[] { c }; got.Add(n);
            }
            SoundMaker.Level(p, 0.48); said = "Using " + Path.GetFileName(dir) + ": " + string.Join(", ", got); return p;
        }
        // Mechvibes counts keys by their place on the keyboard; only the kind of key matters here.
        static int Kind(string scan)
        {
            switch (scan) { case "57": return KeySound.Space; case "28": case "3612": return KeySound.Enter; case "14": case "3667": return KeySound.Back; case "42": case "54": case "29": case "3613": case "56": case "3640": case "3675": case "3676": case "58": return KeySound.Modifier; default: return KeySound.Normal; }
        }
        static SoundPack Mechvibes(string dir, out string said)
        {
            const string odd = "The config.json of this pack could not be read"; string cfg = Path.Combine(dir, "config.json"); if (new FileInfo(cfg).Length > 2 << 20) { said = odd; return null; }
            Dictionary<string, object> j = null; try { j = new JavaScriptSerializer().DeserializeObject(File.ReadAllText(cfg)) as Dictionary<string, object>; } catch (ArgumentException) { } catch (InvalidOperationException) { }
            object v; var keys = j != null && j.TryGetValue("defines", out v) ? v as Dictionary<string, object> : null; if (keys == null || keys.Count == 0) { said = odd; return null; }
            string name = j.TryGetValue("name", out v) && v is string && ((string)v).Trim() != "" ? ((string)v).Trim() : Path.GetFileName(dir); if (name.Length > 60) name = name.Substring(0, 60);
            var files = new Dictionary<string, SoundClip>(StringComparer.OrdinalIgnoreCase); string bad = null; var lists = new List<SoundClip>[5]; for (int i = 0; i < 5; i++) lists[i] = new List<SoundClip>();
            Func<string, SoundClip> file = f =>
            {
                SoundClip c; if (files.TryGetValue(f, out c)) return c; string b = null;
                if (f.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase)) b = Ogg; else if (f != Path.GetFileName(f) || !File.Exists(Path.Combine(dir, f))) b = "The sound file of this pack is missing"; else c = Read(Path.Combine(dir, f), out b); if (c == null && bad == null) bad = b; return files[f] = c;   // only files inside the pack itself
            };
            string whole = j.TryGetValue("sound", out v) ? v as string : null;
            foreach (var k in keys)
            {
                List<SoundClip> l = lists[Kind(k.Key)]; if (l.Count >= 12) continue; SoundClip c = null; bool cut; var span = k.Value as object[]; string own = k.Value as string;
                if (own != null && own != "") { if (files.Count < 40 || files.ContainsKey(own)) c = file(own); }
                else if (span != null && span.Length >= 2 && !string.IsNullOrEmpty(whole)) { SoundClip all = file(whole); double at, len; if (all != null && Num(span[0], out at) && Num(span[1], out len) && at >= 0 && len > 0) { long s = (long)(at / 1000 * all.Rate), n = Math.Min((long)(Math.Min(len, 2000) / 1000 * all.Rate), all.Data.Length - s); if (n > 16) { var d = new float[n]; Array.Copy(all.Data, s, d, 0, n); c = new SoundClip { Data = d, Rate = all.Rate }; } } }
                if (c != null) c = Tidy(c, 2000, out cut); if (c != null) l.Add(c);
            }
            if (lists[0].Count == 0) { said = bad ?? "There are no usable sounds in this pack"; return null; }
            var p = new SoundPack(); for (int i = 0; i < 5; i++) if (lists[i].Count > 0) p.Down[i] = lists[i].ToArray(); SoundMaker.Level(p, 0.48); said = "Using " + name; return p;
        }
        static bool Num(object o, out double v) { v = 0; try { if (o is int || o is decimal || o is double || o is long) { v = Convert.ToDouble(o); return !double.IsNaN(v) && Math.Abs(v) < 1e8; } } catch (OverflowException) { } return false; }

        // Sound at once: silence at the start goes, long ones are cut, and the end fades. null = nothing to hear.
        internal static SoundClip Tidy(SoundClip c, int most, out bool cut)
        {
            cut = false; float top = SoundMaker.Peak(c); if (top < 0.001f) return null; int s = 0; while (Math.Abs(c.Data[s]) < top * 0.02f) s++; s = Math.Max(0, s - c.Rate / 2000);
            int n = c.Data.Length - s, room = (int)((long)most * c.Rate / 1000); if (n > room) { n = room; cut = true; } var d = new float[n]; Array.Copy(c.Data, s, d, 0, n); double mean = d.Average(x => (double)x); int end = Math.Min(n / 2, c.Rate / 100), start = Math.Min(n / 4, c.Rate / 4000);
            for (int i = 0; i < n; i++) { double k = 1; if (i < start) k = (double)i / start; if (n - 1 - i < end) k *= (n - 1.0 - i) / end; d[i] = (float)((d[i] - mean) * k); } return new SoundClip { Data = d, Rate = c.Rate };
        }
        static SoundClip Read(string file, out string bad) { if (new FileInfo(file).Length > Largest) { bad = "This file is too large; 40 MB is the most"; return null; } return Wav(File.ReadAllBytes(file), out bad); }
        // Plain WAV: 8, 16, 24 or 32 bits or floating point, any number of channels up to eight, made mono.
        internal static SoundClip Wav(byte[] b, out string bad)
        {
            bad = "This is not a WAV file"; if (b == null || b.Length < 12) return null; if (Tag(b, 0) == "OggS") { bad = Ogg; return null; } if (Tag(b, 0) != "RIFF" || Tag(b, 8) != "WAVE") return null;
            int kind = 0, ch = 0, rate = 0, bits = 0; long at = 12;
            while (at + 8 <= b.Length)
            {
                string id = Tag(b, (int)at); long size = BitConverter.ToUInt32(b, (int)at + 4), room = b.Length - at - 8; int p = (int)at + 8;
                if (id == "fmt ") { if (size < 16 || room < 16) break; kind = BitConverter.ToUInt16(b, p); ch = BitConverter.ToUInt16(b, p + 2); rate = BitConverter.ToInt32(b, p + 4); bits = BitConverter.ToUInt16(b, p + 14); if (kind == 0xFFFE && size >= 26 && room >= 26) kind = BitConverter.ToUInt16(b, p + 24); }
                else if (id == "data")
                {
                    bool ok = kind == 1 && (bits == 8 || bits == 16 || bits == 24 || bits == 32) || kind == 3 && (bits == 32 || bits == 64); if (kind == 0) { bad = "This WAV file is damaged"; return null; } if (!ok) { bad = "This WAV file is compressed; save it as plain PCM"; return null; }
                    if (ch < 1 || ch > 8 || rate < 8000 || rate > 384000) { bad = "This WAV file is damaged"; return null; } int w = bits / 8, step = w * ch; long n = Math.Min(size, room) / step; if (n < 16) { bad = "There is no sound in this file"; return null; } n = Math.Min(n, 600L * rate); var d = new float[n];   // a size that is too large happens when recording was cut short
                    for (int i = 0; i < n; i++) { double s = 0; for (int c = 0; c < ch; c++) { int q = p + i * step + c * w; s += kind == 3 ? w == 4 ? BitConverter.ToSingle(b, q) : BitConverter.ToDouble(b, q) : w == 1 ? (b[q] - 128) / 128.0 : w == 2 ? BitConverter.ToInt16(b, q) / 32768.0 : w == 3 ? (b[q] << 8 | b[q + 1] << 16 | b[q + 2] << 24) / 2147483648.0 : BitConverter.ToInt32(b, q) / 2147483648.0; } s /= ch; d[i] = double.IsNaN(s) || double.IsInfinity(s) ? 0 : (float)Math.Max(-4, Math.Min(4, s)); }
                    bad = ""; return new SoundClip { Data = d, Rate = rate };
                }
                at += 8 + size + (size & 1);
            }
            bad = "This WAV file is damaged"; return null;
        }
        static string Tag(byte[] b, int at) { return System.Text.Encoding.ASCII.GetString(b, at, 4); }
    }

    // ================================================================ the way out: Windows Core Audio, shared with everything else, in the smallest steps the device offers
    class SoundOut
    {
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFinder { [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out IntPtr c); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IPlace d); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPlace { [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, out IntPtr o); [PreserveSig] int OpenPropertyStore(int access, out IntPtr s); [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id); }
        [ComImport, Guid("7ED4EE07-8E67-4CD4-8C1A-2B7A5987AD42"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IClient3
        {
            [PreserveSig] int Initialize(int share, uint flags, long buffer, long period, IntPtr format, IntPtr session); [PreserveSig] int GetBufferSize(out int frames); [PreserveSig] int GetStreamLatency(out long t); [PreserveSig] int GetCurrentPadding(out int frames); [PreserveSig] int IsFormatSupported(int share, IntPtr format, IntPtr near); [PreserveSig] int GetMixFormat(out IntPtr format); [PreserveSig] int GetDevicePeriod(out long normal, out long least);
            [PreserveSig] int Start(); [PreserveSig] int Stop(); [PreserveSig] int Reset(); [PreserveSig] int SetEventHandle(IntPtr h); [PreserveSig] int GetService(ref Guid iid, out IntPtr o);
            [PreserveSig] int IsOffloadCapable(int category, out int yes); [PreserveSig] int SetClientProperties(IntPtr p); [PreserveSig] int GetBufferSizeLimits(IntPtr format, int events, out long least, out long most);
            [PreserveSig] int GetSharedModeEnginePeriod(IntPtr format, out int normal, out int step, out int least, out int most); [PreserveSig] int GetCurrentSharedModeEnginePeriod(out IntPtr format, out int period); [PreserveSig] int InitializeSharedAudioStream(uint flags, int period, IntPtr format, IntPtr session);
        }
        [ComImport, Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IRender { [PreserveSig] int GetBuffer(int frames, out IntPtr data); [PreserveSig] int ReleaseBuffer(int frames, int flags); }
        [DllImport("ole32.dll")] static extern int CoCreateInstance(ref Guid cls, IntPtr outer, int ctx, ref Guid iid, out IntPtr p);

        IFinder finder; IClient3 client; IRender render; readonly AutoResetEvent due = new AutoResetEvent(false); int size, channels; string id = ""; float[] mono, all; bool running; public int Rate, Period; public int Frames { get { return size; } }
        static object Own(IntPtr p) { try { return Marshal.GetUniqueObjectForIUnknown(p); } finally { Marshal.Release(p); } }   // a wrapper of our own; Audio.cs explains why
        static void Free(object o) { if (o != null) Marshal.ReleaseComObject(o); }
        static void Need(int hr, string what) { if (hr < 0) throw new IOException(what + " failed (0x" + hr.ToString("X8") + ")"); }
        public static SoundOut Open()
        {
            var o = new SoundOut(); try
            {
                Guid cls = new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"), iid = typeof(IFinder).GUID; IntPtr p; Need(CoCreateInstance(ref cls, IntPtr.Zero, 1, ref iid, out p), "device list"); o.finder = (IFinder)Own(p);
                IPlace d; Need(o.finder.GetDefaultAudioEndpoint(0, 1, out d), "default output"); try { Need(d.GetId(out o.id), "device name"); if (!o.Set(d, true)) o.Set(d, false); } finally { Free(d); } return o;
            }
            catch { o.Close(); throw; }
        }
        bool Set(IPlace d, bool small)
        {
            Free(client); client = null; Guid g = typeof(IClient3).GUID; IntPtr p, f; Need(d.Activate(ref g, 23, IntPtr.Zero, out p), "opening the output"); client = (IClient3)Own(p); Need(client.GetMixFormat(out f), "sound format"); bool own = false;
            try
            {
                int bits = Marshal.ReadInt16(f, 14), kind = (ushort)Marshal.ReadInt16(f); if (kind == 0xFFFE) kind = Marshal.ReadInt32(f, 24); channels = Marshal.ReadInt16(f, 2); Rate = Marshal.ReadInt32(f, 4);
                if (kind != 3 || bits != 32) { if (small) return false; own = true; Marshal.FreeCoTaskMem(f); f = Marshal.AllocCoTaskMem(18); channels = 2; Rate = 48000; Marshal.WriteInt16(f, 0, 3); Marshal.WriteInt16(f, 2, 2); Marshal.WriteInt32(f, 4, Rate); Marshal.WriteInt32(f, 8, Rate * 8); Marshal.WriteInt16(f, 12, 8); Marshal.WriteInt16(f, 14, 32); Marshal.WriteInt16(f, 16, 0); }
                if (small)
                {
                    int normal, step, least, most; if (client.GetSharedModeEnginePeriod(f, out normal, out step, out least, out most) < 0 || step <= 0) return false; int want = least; while (want < Rate / 200 && want + step <= normal) want += step;   // 5 ms: nobody hears the difference, and a short hiccup in Halo no longer crackles
                    if (client.InitializeSharedAudioStream(0x40000, want, f, IntPtr.Zero) < 0) return false; Period = want;
                }
                else { Need(client.Initialize(0, 0x40000 | (own ? 0x88000000 : 0), 0, 0, f, IntPtr.Zero), "starting the output"); long a, b; client.GetDevicePeriod(out a, out b); Period = (int)(a * Rate / 10000000); }
            }
            finally { Marshal.FreeCoTaskMem(f); }
            Need(client.GetBufferSize(out size), "buffer size"); Need(client.SetEventHandle(due.SafeWaitHandle.DangerousGetHandle()), "buffer event"); Guid r = typeof(IRender).GUID; Need(client.GetService(ref r, out p), "sound buffer"); render = (IRender)Own(p); mono = new float[size]; all = new float[size * channels]; return true;
        }
        public bool Current() { IPlace d; if (finder.GetDefaultAudioEndpoint(0, 1, out d) < 0 || d == null) return false; try { string now; return d.GetId(out now) >= 0 && now == id; } finally { Free(d); } }
        public void Start(SoundMixer m, float gain) { if (running) return; due.Reset(); Fill(m, gain); Need(client.Start(), "playing"); running = true; }
        public void Wait() { if (!due.WaitOne(400)) throw new IOException("the output stopped asking for sound"); }
        public void Fill(SoundMixer m, float gain)
        {
            int used; Need(client.GetCurrentPadding(out used), "buffer level"); int n = size - used; if (n <= 0) return; IntPtr p; Need(render.GetBuffer(n, out p), "sound buffer"); if (m.Count == 0) { m.Mix(mono, n, gain); if (mono[0] == 0) { Need(render.ReleaseBuffer(n, 2), "sound buffer"); return; } } else m.Mix(mono, n, gain);
            Array.Clear(all, 0, n * channels); for (int i = 0; i < n; i++) { all[i * channels] = mono[i]; if (channels > 1) all[i * channels + 1] = mono[i]; } Marshal.Copy(all, 0, p, n * channels); Need(render.ReleaseBuffer(n, 0), "sound buffer");
        }
        public void Stop() { if (!running) return; running = false; Need(client.Stop(), "stopping"); Need(client.Reset(), "stopping"); }
        public void Close() { try { if (running) client.Stop(); } catch (Exception) { } running = false; Free(render); Free(client); Free(finder); render = null; client = null; finder = null; due.Dispose(); }
    }

    // The Windows window to choose a file or a folder.
    static class SoundDialog
    {
        [ComImport, Guid("42F85136-DB7E-439C-85F1-E4075D135FC8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFileDialog
        {
            [PreserveSig] int Show(IntPtr owner); void SetFileTypes(); void SetFileTypeIndex(); void GetFileTypeIndex(); void Advise(); void Unadvise(); void SetOptions(uint o); void GetOptions(out uint o); void SetDefaultFolder(); void SetFolder(); void GetFolder(); void GetCurrentSelection(); void SetFileName(); void GetFileName();
            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string s); void SetOkButtonLabel(); void SetFileNameLabel(); void GetResult(out IItem i);
        }
        [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IItem { void BindToHandler(); void GetParent(); void GetDisplayName(uint form, [MarshalAs(UnmanagedType.LPWStr)] out string s); }
        [ComImport, Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")] class Dialog { }
        static IFileDialog Folder() { var d = (IFileDialog)new Dialog(); uint o; d.GetOptions(out o); d.SetOptions(o | 0x20 | 0x40); d.SetTitle("Choose a folder with sounds"); return d; }
        internal static bool Test() { IFileDialog d = Folder(); uint o; d.GetOptions(out o); Marshal.ReleaseComObject(d); return (o & 0x60) == 0x60; }   // without showing it
        public static string Pick(System.Windows.Media.Visual from, bool folder)   // null = changed your mind
        {
            if (App.Preview) return null; var src = System.Windows.PresentationSource.FromVisual(from) as System.Windows.Interop.HwndSource; var win = src == null ? null : src.RootVisual as System.Windows.Window;
            if (!folder) { var f = new Microsoft.Win32.OpenFileDialog { Title = "Choose a sound", Filter = "Sounds|*.wav;config.json|All files|*.*" }; return (win == null ? f.ShowDialog() : f.ShowDialog(win)) == true ? f.FileName : null; }
            IFileDialog d = Folder(); try { if (d.Show(src == null ? IntPtr.Zero : src.Handle) < 0) return null; IItem i; d.GetResult(out i); string s; i.GetDisplayName(0x80058000, out s); Marshal.ReleaseComObject(i); return s; } finally { Marshal.ReleaseComObject(d); }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Halo
{
    // Turns one loudness value into five bars. Windows gives only the peak of a program, not its tones, so this looks like a spectrum but is not one:
    // every bar listens in its own way (some to the beat, some to the level) and hangs on its own spring.
    class Dance
    {
        public const int N = 5; public const double Low = 0.18;
        static readonly double[] beat = { 1.15, 0.55, 0.85, 0.45, 0.95 }, body = { 0.42, 0.72, 0.60, 0.66, 0.34 }, stiff = { 760, 330, 520, 270, 900 }, speed = { 5.1, 7.3, 6.1, 8.9, 11.7 };
        readonly Glide[] bar = new Glide[N]; readonly double[] phase = { 0, 1.7, 3.1, 4.4, 5.6 }; double top = 0.05, mean;
        public Dance() { for (int i = 0; i < N; i++) bar[i] = new Glide { X = Low, Goal = Low }; }
        public double this[int i] { get { return Ui.Clamp(bar[i].X, Low, 1); } }
        public void Feed(double peak, double t)
        {
            top = Math.Max(Math.Max(peak, 0.02), top * Math.Exp(-t / 5)); double x = peak / top; mean += (x - mean) * (1 - Math.Exp(-t / 0.35)); double hit = Math.Max(0, x - mean) * 2.4;   // a quiet player dances as high as a loud one
            for (int i = 0; i < N; i++) { phase[i] += t * speed[i]; bar[i].Goal = Ui.Clamp(Low + 0.82 * (Math.Pow(x, 1.5) * body[i] * (0.78 + 0.42 * Math.Sin(phase[i])) + hit * beat[i]), Low, 1); bar[i].Step(t, stiff[i], 0.62); }
        }
    }

    // Reads the peak of the music program's own sound session. Nothing is recorded. One small thread, only while bars that can be seen want it.
    static class Meter
    {
        #region COM
        [DllImport("ole32.dll")] static extern int CoCreateInstance(ref Guid cls, IntPtr outer, int ctx, ref Guid iid, out IntPtr p);
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDevices { [PreserveSig] int Enum(int flow, int mask, out IList c); [PreserveSig] int Default(int flow, int role, out IDev d); }
        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IList { [PreserveSig] int GetCount(out int n); [PreserveSig] int Item(int i, out IDev d); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDev { [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, out IntPtr o); }
        [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IManager { [PreserveSig] int A(); [PreserveSig] int B(); [PreserveSig] int Sessions(out ISessions s); }
        [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISessions { [PreserveSig] int GetCount(out int n); [PreserveSig] int Get(int i, out ISession s); }
        [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISession2
        {
            [PreserveSig] int GetState(out int s); [PreserveSig] int B(); [PreserveSig] int C(); [PreserveSig] int D(); [PreserveSig] int E(); [PreserveSig] int F(); [PreserveSig] int G(); [PreserveSig] int H(); [PreserveSig] int I();
            [PreserveSig] int J(); [PreserveSig] int K(); [PreserveSig] int GetProcessId(out uint pid);
        }
        [ComImport, Guid("F4B1A599-7266-4319-A8CA-E70ACB11E8CD"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISession { [PreserveSig] int GetState(out int s); }
        [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMeter { [PreserveSig] int GetPeakValue(out float v); }
        static object Own(IntPtr p) { try { return Marshal.GetUniqueObjectForIUnknown(p); } finally { Marshal.Release(p); } }   // private, so other parts of Halo never share it
        static void Free(object o) { if (o != null && Marshal.IsComObject(o)) try { Marshal.ReleaseComObject(o); } catch { } }
        #endregion

        static readonly List<Beats> users = new List<Beats>(); static volatile Beats[] views = new Beats[0]; static readonly AutoResetEvent wake = new AutoResetEvent(false); static volatile int turn; static volatile string id = ""; static Dispatcher ui; static int busy, faults; internal static Func<double, double> Fake; internal static bool Test;   // tests
        public static volatile float Loud;   // 0 to 1, while the dancing bars listen
        public static void Song(string app) { id = app ?? ""; }
        public static void Join(Beats b) { if (users.Contains(b)) return; users.Add(b); views = users.ToArray(); if (users.Count > 1) return; ui = Dispatcher.CurrentDispatcher; int me = ++turn; new Thread(delegate() { Loop(me); }) { IsBackground = true, Name = "Halo meter", Priority = ThreadPriority.BelowNormal }.Start(); }
        public static void Part(Beats b) { if (!users.Remove(b)) return; views = users.ToArray(); if (users.Count == 0) turn++; wake.Set(); }
        public static void Wake() { wake.Set(); }

        internal static bool Match(uint pid, string app)
        {
            if (pid == 0 || app == "") return false; string path, aumid; Halo.N.Process(pid, out path, out aumid); if (aumid != "" && string.Equals(aumid, app, StringComparison.OrdinalIgnoreCase)) return true;
            string exe = path == "" ? "" : Path.GetFileNameWithoutExtension(path); return exe.Length > 2 && app.IndexOf(exe, StringComparison.OrdinalIgnoreCase) >= 0;
        }
        static IMeter In(IDev d, string app)   // the loudest matching session of one device
        {
            IManager m = null; ISessions l = null; IMeter best = null; float most = -1;
            try
            {
                Guid g = typeof(IManager).GUID; IntPtr p; if (d.Activate(ref g, 23, IntPtr.Zero, out p) < 0 || p == IntPtr.Zero) return null; m = (IManager)Own(p); int n; if (m.Sessions(out l) < 0 || l.GetCount(out n) < 0) return null;
                for (int i = 0; i < n; i++)
                {
                    ISession s; if (l.Get(i, out s) < 0 || s == null) continue; bool keep = false;
                    try { uint pid; int st; float v; var two = s as ISession2; if (two == null || two.GetProcessId(out pid) < 0 || !Match(pid, app)) continue; if (s.GetState(out st) < 0 || st == 2) continue; var k = s as IMeter; if (k == null || k.GetPeakValue(out v) < 0) continue; if (st != 1) v = -0.5f; if (v > most) { Free(best); best = k; most = v; keep = true; } }
                    finally { if (!keep) Free(s); }
                }
                return best;
            }
            finally { Free(l); Free(m); }
        }
        static IMeter Find(string app)
        {
            IDevices e = null; IList l = null;
            try
            {
                Guid cls = new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"), iid = typeof(IDevices).GUID; IntPtr p; if (CoCreateInstance(ref cls, IntPtr.Zero, 1, ref iid, out p) < 0) return null; e = (IDevices)Own(p); IDev d; IMeter m;
                if (e.Default(0, 1, out d) >= 0 && d != null) { try { m = In(d, app); } finally { Free(d); } if (m != null) return m; }
                int n; if (e.Enum(0, 1, out l) < 0 || l.GetCount(out n) < 0) return null;
                for (int i = 0; i < n; i++) { if (l.Item(i, out d) < 0) continue; try { m = In(d, app); } finally { Free(d); } if (m != null) return m; } return null;
            }
            finally { Free(l); Free(e); }
        }
        internal static string Probe(string app)   // one look, for the preview
        {
            string r = ""; var t = new Thread(delegate() { try { var k = Stopwatch.StartNew(); IMeter m = Find(app); r = m == null ? "no sound session found" : "sound session found in " + k.ElapsedMilliseconds + " ms"; if (m == null) return; float v, most = 0; k.Restart(); for (int i = 0; i < 40; i++) { m.GetPeakValue(out v); most = Math.Max(most, v); Thread.Sleep(25); } k.Restart(); for (int i = 0; i < 1000; i++) m.GetPeakValue(out v); r += "; highest level in a second " + most.ToString("0.000") + "; one reading " + k.Elapsed.TotalMilliseconds.ToString("0.00") + " us"; Free(m); } catch (Exception e) { r = e.GetType().Name; } }); t.Start(); t.Join(8000); return r;
        }

        static void Loop(int me)
        {
            IMeter m = null; string now = null; var d = new Dance(); var shown = new int[Dance.N]; var next = new int[Dance.N]; long last = Stopwatch.GetTimestamp(); double silent = 0, retry = 0; var inks = new Dictionary<Beats, MeterInk>(); bool wpf = false;
            try
            {
                while (turn == me)
                {
                    bool called = wake.WaitOne(50); if (turn != me) break; if (called) { foreach (var x in inks) if (x.Key.Place == null) x.Value.Hide(); } long k = Stopwatch.GetTimestamp(); double t = Math.Min(0.1, (k - last) / (double)Stopwatch.Frequency); last = k; string want = id; float v = 0; Func<double, double> fake = Fake;
                    if (fake != null) v = (float)fake(k / (double)Stopwatch.Frequency);
                    else
                    {
                        retry -= t; if (now != want || silent > 4 && retry <= 0 || m == null && retry <= 0) { Free(m); m = null; now = want; silent = 0; retry = 3; m = Find(want); }   // another program, another device, or not there yet
                        if (m != null && m.GetPeakValue(out v) < 0) { Free(m); m = null; v = 0; } if (v < 0.0005f) { silent += t; v = 0; } else silent = 0;
                    }
                    Loud = v; d.Feed(v, t); int off = 0; for (int i = 0; i < Dance.N; i++) { next[i] = (int)Math.Round(d[i] * Beats.Steps); off += Math.Abs(next[i] - shown[i]); } bool diff = off > 2 || off > 0 && v == 0; if (diff) Array.Copy(next, shown, next.Length);   // a hair of movement is not worth a picture
                    Beats[] now5 = views; bool plain = false;
                    foreach (Beats b in now5)
                    {
                        Spot at = b.Place; MeterInk ink; inks.TryGetValue(b, out ink); if (at == null) { plain = true; if (ink != null) ink.Hide(); continue; }
                        if (ink == null) inks[b] = ink = new MeterInk(); bool first = !ink.Shown; ink.Draw(at, shown, diff); if (first) { Beats who = b; ui.BeginInvoke(DispatcherPriority.Render, new Action(who.Cover)); }
                    }
                    foreach (var x in inks) if (Array.IndexOf(now5, x.Key) < 0) x.Value.Hide(); MeterInk.Pump();
                    bool send = plain && (diff || !wpf); wpf = plain; if (!send || Interlocked.CompareExchange(ref busy, 1, 0) != 0) continue; var copy = (int[])shown.Clone();
                    ui.BeginInvoke(DispatcherPriority.Render, new Action(delegate { Interlocked.Exchange(ref busy, 0); if (turn == me) foreach (Beats b in users) if (b.Place == null) b.Put(copy); }));
                }
            }
            catch (Exception e) { ui.BeginInvoke(new Action(delegate { foreach (Beats b in users) b.Settle(false); })); if (faults++ < 3) Log.Write("music level: " + e.GetType().Name + " 0x" + e.HResult.ToString("X8")); Interlocked.Exchange(ref busy, 0); }
            finally { Free(m); foreach (MeterInk x in inks.Values) x.Dispose(); }
        }
    }

    // The five little bars at the end of the pill. They follow the music as long as it plays and rest as dots when it does not.
    class Beats : FrameworkElement
    {
        public const double High = 12, Wide = 2, Pitch = 3.5; public const int Steps = 24; readonly DrawingVisual[] bars = new DrawingVisual[Dance.N]; readonly int[] now = new int[Dance.N]; Color a, b; bool on, live, calm; public volatile Spot Place;
        public Beats()
        {
            Width = Pitch * (Dance.N - 1) + Wide; Height = High; VerticalAlignment = VerticalAlignment.Center; HorizontalAlignment = HorizontalAlignment.Left; IsHitTestVisible = false;
            for (int i = 0; i < bars.Length; i++) { bars[i] = new DrawingVisual(); AddVisualChild(bars[i]); now[i] = 4; } IsVisibleChanged += delegate { Live(); };
        }
        protected override int VisualChildrenCount { get { return bars.Length; } }
        protected override Visual GetVisualChild(int i) { return bars[i]; }
        public void Tint(Color x, Color y) { if (x == a && y == b) return; a = x; b = y; if (Place != null) Settle(true); for (int i = 0; i < bars.Length; i++) Bar(i); }
        void Bar(int i)
        {
            double f = i / (double)(bars.Length - 1), h = Math.Max(Wide, now[i] * High / Steps); var c = Color.FromRgb((byte)(a.R + (b.R - a.R) * f), (byte)(a.G + (b.G - a.G) * f), (byte)(a.B + (b.B - a.B) * f));
            using (DrawingContext d = bars[i].RenderOpen()) d.DrawRoundedRectangle(Tints.Flat(c), null, new Rect(i * Pitch, (High - h) / 2, Wide, h), Wide / 2, Wide / 2);
        }
        public void Put(int[] h) { for (int i = 0; i < bars.Length; i++) if (h[i] != now[i]) { now[i] = h[i]; Bar(i); } }
        public void Set(bool play, bool move) { if (play == on) return; on = play; Live(); }
        void Live()
        {
            bool want = on && IsVisible && Config.Now.AnimationMs > 0 && (!App.Preview || Meter.Fake != null || Meter.Test); if (want == live) return; live = want;
            if (want) { Meter.Join(this); Settle(calm); } else { Meter.Part(this); Bare(); Put(new[] { 4, 4, 4, 4, 4 }); }
        }
        public void Hush() { if (live) { live = false; Meter.Part(this); Bare(); Put(new[] { 4, 4, 4, 4, 4 }); } }
        void Bare() { Place = null; Opacity = 1; }
        // The pill stands still: the little window takes over. While it moves, the bars are part of the pill and move with it.
        public void Settle(bool still)
        {
            calm = still; if (!still || !live || !IsVisible) { if (Place != null) { Bare(); Meter.Wake(); } return; } var src = PresentationSource.FromVisual(this) as System.Windows.Interop.HwndSource; if (src == null || src.CompositionTarget == null) return;
            double k = src.CompositionTarget.TransformToDevice.M11; Point p = PointToScreen(new Point()); var n = new Spot { Bar = src.Handle, X = (int)Math.Round(p.X), Y = (int)Math.Round(p.Y), Scale = k, A = a, B = b }; Spot o = Place; if (o != null && o.Bar == n.Bar && o.X == n.X && o.Y == n.Y && o.Scale == n.Scale && o.A == n.A && o.B == n.B) return; Place = n;
        }
        public void Cover() { if (Place != null) Opacity = 0; }   // the window is on screen now
    }
}

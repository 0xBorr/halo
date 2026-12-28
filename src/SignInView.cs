using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Threading;
using HaloGlow;

namespace HaloSignIn
{
    // The picture over the Windows sign-in. Started by the service on the sign-in desktop; it has no rights worth mentioning, starts nothing, writes nothing and has no network code.
    // Whatever goes wrong: it ends, and Windows' own sign-in is what you see.
    static class Display
    {
        public const int NoGraphics = 10, NoDesktop = 11, Failed = 12;
        [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint t);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("user32.dll", SetLastError = true)] static extern bool GetUserObjectInformation(IntPtr h, int what, out int v, int size, out int need);
        [DllImport("user32.dll")] static extern IntPtr RegisterPowerSettingNotification(IntPtr h, ref Guid g, int f);
        [DllImport("user32.dll")] static extern bool UnregisterPowerSettingNotification(IntPtr h);
        [DllImport("winmm.dll")] static extern int timeBeginPeriod(int ms);
        [DllImport("winmm.dll")] static extern int timeEndPeriod(int ms);
        [DllImport("kernel32.dll")] static extern uint GetTickCount();
        [DllImport("kernel32.dll")] static extern bool SetProcessWorkingSetSize(IntPtr p, IntPtr a, IntPtr b);
        public static bool Pretend;   // tests only: a desktop that is never in front counts as if it were
        static bool InFront(IntPtr desk) { int v, n; return Pretend || GetUserObjectInformation(desk, 6, out v, 4, out n) && v != 0; }

        // Halo.exe --signin-view <name of the sign of life>
        public static int Main(string name)
        {
            try { using (var beat = EventWaitHandle.OpenExisting(name, EventWaitHandleRights.Modify | EventWaitHandleRights.Synchronize)) return new Show(beat).Run(int.MaxValue); } catch { return Failed; }
        }

        internal sealed class Show
        {
            sealed class Side { public Pane P; public Stage S; public Gpu.Device.Surface F; public bool Primary; }
            readonly EventWaitHandle beat; readonly List<Side> sides = new List<Side>(); Gpu.Device gpu; volatile Feed feed; volatile bool reading; Curtain curtain = new Curtain(); readonly Stopwatch clock = Stopwatch.StartNew();
            bool rebuild, screenOff; int minute = -1; Dictionary<Side, Stage.Sheet> ready; volatile bool composing; IntPtr power; readonly object gate = new object();
            public int Frames; public double Worst, Cpu; public string Log = ""; public Action<Show> Watch; public Curtain Curtain { get { return curtain; } } public Func<uint> Input = Pane.LastInput;
            public Show(EventWaitHandle b) { beat = b; }

            public int Run(int most)
            {
                IntPtr desk = GetThreadDesktop(GetCurrentThreadId()); if (desk == IntPtr.Zero) return NoDesktop; ReadFeed(); try { gpu = new Gpu.Device(); } catch (Exception e) { Log = e.Message; return NoGraphics; }
                timeBeginPeriod(1);
                try
                {
                    for (int i = 0; reading && i < 40; i++) Thread.Sleep(10);   // at most 0.4 s: the picture does not depend on it
                    Feed f0 = feed; double past = f0 == null ? 1e9 : (DateTime.UtcNow - f0.Seen).TotalSeconds; if (past > -5 && past < 8) curtain = new Curtain(true);   // Halo's own lock screen was up until a second ago
                    Build(); var beaten = Stopwatch.StartNew(); beat.Set(); double last = 0; var state = Curtain.State.Waiting; TimeSpan cpu0 = Process.GetCurrentProcess().TotalProcessorTime; bool trimmed = false;
                    while (clock.ElapsedMilliseconds < most)
                    {
                        Pane.Pump(); if (beaten.ElapsedMilliseconds > 250) { beat.Set(); beaten.Restart(); }
                        if (rebuild) { rebuild = false; Build(); }
                        Point c = Pane.Cursor(); uint tick = GetTickCount(); var now = curtain.Step(tick, Input(), c.X, c.Y, InFront(desk));
                        if (now != state)
                        {
                            if (now == Curtain.State.Shown) { ReadFeed(); minute = -1; trimmed = false; Compose(true); }
                            if (now == Curtain.State.Gone) foreach (Side s in sides) s.P.Hide(); state = now;
                        }
                        if (!curtain.Up || screenOff) { if (!trimmed && curtain.Now == Curtain.State.Gone) { trimmed = true; SetProcessWorkingSetSize(Process.GetCurrentProcess().Handle, new IntPtr(-1), new IntPtr(-1)); } if (Watch != null) Watch(this); Pane.Wait(200); last = 0; continue; }
                        if (DateTime.Now.Minute != minute) Compose(false); Take();
                        uint shown = tick - (uint)curtain.Since; bool leaving = now == Curtain.State.Leaving, calm = shown > 2200 && !leaving; Moment m = Stage.SignIn(clock.Elapsed.TotalSeconds % 7200, leaving ? 5000 : shown, leaving ? (double)shown : -1);
                        if (!leaving) m.Fade = Math.Min(1, shown / 420f);
                        for (int i = 0; i < sides.Count; i++) { Side s = sides[i]; s.S.Draw(s.F, m); if (!s.F.Present(s.Primary && !calm ? 1u : 0u)) return Failed; if (!s.P.Visible) s.P.Show(); }
                        Frames++; double t = clock.Elapsed.TotalMilliseconds; if (last > 0 && Frames > 5) Worst = Math.Max(Worst, t - last); double gap = calm ? shown > 180000 ? 33 : 16 : t - last < 8 ? 13 : 0;   // at the start and the end in step with the screen; in between by the clock, which costs far less; after three minutes alone, half the pace
                        if (Watch != null) Watch(this); if (last > 0 && t - last < gap - 1) Pane.Wait((int)(gap - (t - last))); last = clock.Elapsed.TotalMilliseconds;
                    }
                    Cpu = (Process.GetCurrentProcess().TotalProcessorTime - cpu0).TotalMilliseconds; return 0;
                }
                catch (Exception e) { Log = e.ToString(); return Failed; }
                finally { timeEndPeriod(1); Clear(); gpu.Dispose(); }
            }

            void Clear() { if (power != IntPtr.Zero) { UnregisterPowerSettingNotification(power); power = IntPtr.Zero; } foreach (Side s in sides) { if (s.F != null) s.F.Dispose(); s.S.Dispose(); s.P.Dispose(); } sides.Clear(); }
            void Build()
            {
                Clear(); lock (gate) ready = null; List<Pane.Screen> all = Pane.Screens(); if (all.Count == 0) { rebuild = false; return; } bool any = all.Exists(x => x.Primary);
                foreach (Pane.Screen x in all) { var s = new Side { Primary = x.Primary || !any && sides.Count == 0, P = new Pane(x.At, x.Primary), S = new Stage(gpu, x.At.Width, x.At.Height) }; sides.Add(s); s.F = gpu.Attach(s.P.H, x.At.Width, x.At.Height); s.P.Heard = Heard; }
                Guid g = new Guid("6fe69556-704a-47a0-8f24-c28d936fda47"); power = RegisterPowerSettingNotification(sides[0].P.H, ref g, 0); Compose(true);   // tells whether the screens are on
            }
            void Heard(uint m, IntPtr w, IntPtr l)
            {
                if (m == 0x7E) rebuild = true; else if (m == 0x21 || m == 0x246) curtain.Press(); else if (m == 0x218 && w.ToInt64() == 0x8013 && l != IntPtr.Zero && Marshal.ReadInt32(l, 16) == 4) screenOff = Marshal.ReadInt32(l, 20) == 0;
            }

            // The file belongs to an ordinary account, so reading it happens on the side: if it never answers, there is simply no weather.
            void ReadFeed() { if (reading) return; reading = true; new Thread(delegate() { Feed f = Feed.Read(Feed.FileName); if (f != null) feed = f; reading = false; }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }.Start(); }
            void Compose(bool here)
            {
                if (composing) return; DateTime now = DateTime.Now; minute = now.Minute; if (!here && minute % 5 == 0) ReadFeed(); Feed f = feed ?? new Feed(); foreach (Side s in sides) { s.S.Light(now.Hour + now.Minute / 60.0); s.S.Weather(f.Sky && f.HasNow && (now.ToUniversalTime() - f.Taken).TotalHours < 6 ? f.Code : 0); }
                var l = new List<Side>(sides); Func<Dictionary<Side, Stage.Sheet>> make = delegate { var d = new Dictionary<Side, Stage.Sheet>(); foreach (Side s in l) d[s] = s.S.Compose(f, now, s.Primary); return d; };
                if (here) { foreach (var x in make()) x.Key.S.Use(x.Value); return; }
                composing = true; ThreadPool.QueueUserWorkItem(delegate { try { var d = make(); lock (gate) ready = d; } catch { } finally { composing = false; } });
            }
            void Take() { Dictionary<Side, Stage.Sheet> d; lock (gate) { d = ready; ready = null; } if (d == null) return; foreach (var x in d) if (sides.Contains(x.Key)) x.Key.S.Use(x.Value); else x.Value.Dispose(); }
        }
    }
}

using System; using System.Collections.Generic; using System.Diagnostics; using System.Runtime.InteropServices; using System.Threading;
namespace Halo
{
    // While the loading or the goodbye screen is up, the keyboard is held: nothing you press can bring Windows' own Start, search or taskbar in front.
    // Ctrl + Alt + Del belongs to Windows itself and always works.
    sealed class KeyGuard : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr H; public uint M; public IntPtr W, L; public uint T; public int X, Y; public uint P; }
        [DllImport("user32.dll")] static extern int GetMessage(out MSG m, IntPtr h, uint a, uint b); [DllImport("user32.dll")] static extern bool PostThreadMessage(uint t, uint m, IntPtr w, IntPtr l); [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId(); [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint f, UIntPtr extra);
        volatile bool esc, enter, any, off; uint thread; readonly N.HookProc keep; readonly HashSet<uint> mine = new HashSet<uint>(); IntPtr hook; int last; Timer fresh;
        public bool Esc { get { bool r = esc; esc = false; return r; } } public bool Enter { get { bool r = enter; enter = false; return r; } } public bool Any { get { bool r = any; any = false; return r; } }
        public bool On { get { return hook != IntPtr.Zero; } }
        public void Clicked() { any = true; }
        // Loudness, brightness and media keys are for everybody.
        internal static bool Free(uint vk) { return vk >= 0xAD && vk <= 0xB3; }
        internal static bool Alone(uint vk) { return vk == 0x10 || vk == 0x11 || vk == 0x12 || vk >= 0xA0 && vk <= 0xA5 || vk == 0x14 || vk == 0x90 || vk == 0x91; }   // Shift, Ctrl, Alt, the lock keys: not yet "a key"
        internal static bool Win(uint vk) { return vk == 0x5B || vk == 0x5C; }
        // again: Windows quietly drops a listener when the PC is too busy, and right after signing in it is. So this one signs up anew all the time.
        public KeyGuard(bool again = true)
        {
            keep = Hook; var ready = new ManualResetEvent(false);
            var t = new Thread(delegate()
            {
                thread = GetCurrentThreadId(); hook = N.SetWindowsHookEx(13, keep, IntPtr.Zero, 0); ready.Set(); if (hook == IntPtr.Zero) { Log.Write("loading: the keyboard could not be held"); return; }
                if ((N.GetAsyncKeyState(0x5B) & 0x8000) != 0 || (N.GetAsyncKeyState(0x5C) & 0x8000) != 0) N.Tap(0xE8);   // the Windows key is down already: with another key in between, letting go does not open Start
                MSG m; while (!off && GetMessage(out m, IntPtr.Zero, 0, 0) > 0) if (m.M == 0x8001 && !off) { IntPtr now = N.SetWindowsHookEx(13, keep, IntPtr.Zero, 0); if (now != IntPtr.Zero) { N.UnhookWindowsHookEx(hook); hook = now; } } N.UnhookWindowsHookEx(hook); hook = IntPtr.Zero;
            }) { IsBackground = true, Priority = ThreadPriority.Highest, Name = "guard" };
            t.Start(); ready.WaitOne(1000); if (again && On) fresh = new Timer(delegate { if (!off) PostThreadMessage(thread, 0x8001, IntPtr.Zero, IntPtr.Zero); }, null, 600, 600);
        }
        IntPtr Hook(int code, IntPtr w, IntPtr l)
        {
            if (code == 0 && !off) try
                {
                    uint vk = (uint)Marshal.ReadInt32(l); int m = w.ToInt32(); bool down = m == 0x100 || m == 0x104; if (Marshal.ReadIntPtr(l, 16) == unchecked((IntPtr)(long)N.Mine.ToUInt64())) return N.CallNextHookEx(IntPtr.Zero, code, w, l);   // sent by Halo itself
                    if (!Free(vk))
                    {
                        if (down) { bool again = !mine.Add(vk); if (!again) { if (vk == 0x1B) esc = true; if (vk == 0x0D) enter = true; if (!Alone(vk)) any = true; } return new IntPtr(1); } if (mine.Remove(vk)) return new IntPtr(1);
                        if (Win(vk)) { keybd_event(0xE8, 0, 0, N.Mine); keybd_event(0xE8, 0, 2, N.Mine); keybd_event((byte)vk, 0, 3, N.Mine); return new IntPtr(1); }   // it went down before this was here: let go of it for Windows, but not alone, or Start opens
                    }   // the release of any other key that was already down goes to whoever saw it go down
                }
                catch (Exception) { }
            return N.CallNextHookEx(IntPtr.Zero, code, w, l);
        }
        public void Dispose() { if (Interlocked.Exchange(ref last, 1) == 1) return; off = true; if (fresh != null) fresh.Dispose(); if (thread != 0) PostThreadMessage(thread, 0, IntPtr.Zero, IntPtr.Zero); }
    }

    // From the very first moment of Halo after signing in, before anything is read or drawn, until the desktop really is Halo's. The loading screen has a guard of its own on top of this one; this one covers the time before and after it, and a PC without a loading screen. The limit (cap) counts from the first moment, also when Halo gets stuck before Watch.
    static class Held
    {
        static KeyGuard guard; static readonly Stopwatch since = new Stopwatch(); static Timer look, cap; internal static int Most = 40000; static double after;
        internal static bool On { get { KeyGuard g = guard; return g != null && g.On; } }
        public static void Begin() { try { since.Start(); after = (DateTime.Now - Process.GetCurrentProcess().StartTime).TotalSeconds; cap = new Timer(delegate { if (look == null) End(); }, null, Most, Timeout.Infinite); guard = new KeyGuard(false); } catch (Exception) { } }
        // Let go when Halo listens itself, or when it takes too long: a PC without a keyboard would be worse.
        internal static bool Enough(bool ready, bool curtain, long ms) { return ready && !curtain || !curtain && ms > Most || ms > Welcome.Limit; }
        public static void Watch() { if (guard != null && look == null) look = new Timer(delegate { if (Enough(App.Ready != null && App.Ready.WaitOne(0), Curtain.Down, since.ElapsedMilliseconds)) End(); }, null, 200, 60); }
        public static void End() { KeyGuard g = Interlocked.Exchange(ref guard, null); if (g == null) return; if (cap != null) cap.Dispose(); if (look != null) look.Dispose(); g.Dispose(); Log.Write("keyboard held for " + (since.ElapsedMilliseconds / 1000.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s, from " + after.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " s after Windows started Halo"); }
    }

    // Windows' Start or search that somebody just managed to open before Halo was there: it closes again behind the loading screen.
    static class Slipped
    {
        static int looked, tries; static readonly string[] theirs = { "searchhost", "searchapp", "startmenuexperiencehost", "shellexperiencehost" };
        internal static bool Theirs(string exe) { return Array.IndexOf(theirs, (exe ?? "").ToLowerInvariant()) >= 0; }
        public static void Look()
        {
            int t = Environment.TickCount; if (App.Preview || tries > 12 || unchecked((uint)(t - looked)) < 220) return; looked = t; IntPtr h = N.GetForegroundWindow(); if (h == IntPtr.Zero || N.Class(h) != "Windows.UI.Core.CoreWindow") return; string at, id; try { N.Process(N.Pid(h), out at, out id); } catch (Exception) { return; }
            if (!Theirs(System.IO.Path.GetFileNameWithoutExtension(at ?? ""))) return; tries++; if (tries == 1) Log.Write("loading: Windows' own Start was open, closed it"); N.Tap(0x1B);
        }
    }
}

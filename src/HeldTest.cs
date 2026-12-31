using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Runtime.InteropServices; using System.Threading;
namespace Halo
{
    // TEST ONLY: does the keyboard really stay held, and does it always come free again? A second Halo holds it; this one stands behind it, counts what gets through and keeps its own test keys away from every other program.
    static class HeldTest
    {
        [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr H; public uint M; public IntPtr W, L; public uint T; public int X, Y; public uint P; }
        [DllImport("user32.dll")] static extern int GetMessage(out MSG m, IntPtr h, uint a, uint b); [DllImport("user32.dll")] static extern bool PostThreadMessage(uint t, uint m, IntPtr w, IntPtr l); [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId(); [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint f, UIntPtr extra);
        static readonly UIntPtr sign = new UIntPtr(0x7E57A); static int seen, own; static uint thread; static N.HookProc keep; static IntPtr hook;
        static IntPtr Hook(int code, IntPtr w, IntPtr l)
        {
            if (code == 0) { long x = Marshal.ReadIntPtr(l, 16).ToInt64(); if (x == (long)sign.ToUInt64()) { Interlocked.Increment(ref seen); return new IntPtr(1); } if (x == (long)N.Mine.ToUInt64()) Interlocked.Increment(ref own); }
            return N.CallNextHookEx(IntPtr.Zero, code, w, l);
        }
        static void Down(byte k) { keybd_event(k, 0, 0, sign); } static void Up(byte k) { keybd_event(k, 0, 2, sign); }
        static readonly byte[] keys = { 0x5B, 0x53, 0x7E, 0xA0, 0xA2, 0x1B, 0x0D };   // Win, S, F15, Shift, Ctrl, Esc, Enter
        static int Go(byte[] k) { Thread.Sleep(30); int a = seen; foreach (byte b in k) { Down(b); Up(b); } Thread.Sleep(120); return seen - a; }
        static Process Child(string how, out bool on)
        {
            string dir = Path.Combine(App.outDir, "child-" + how + DateTime.Now.Ticks); Directory.CreateDirectory(dir); using (var e = new EventWaitHandle(false, EventResetMode.ManualReset, "Local\\HaloHeldTest"))
            {
                e.Reset(); var s = new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName, "--preview \"" + dir + "\" held-" + how) { UseShellExecute = false }; Process p = Process.Start(s); on = e.WaitOne(15000); return p;
            }
        }
        static void Hold(int most, bool two)
        {
            Held.Most = most; Held.Begin(); KeyGuard g = two ? new KeyGuard() : null; using (var e = new EventWaitHandle(false, EventResetMode.ManualReset, "Local\\HaloHeldTest")) if (Held.On && (g == null || g.On)) e.Set(); Thread.Sleep(20000); GC.KeepAlive(g);
        }
        static string Front() { IntPtr h = N.GetForegroundWindow(); string at = "", id; try { N.Process(N.Pid(h), out at, out id); } catch (Exception) { } return Path.GetFileNameWithoutExtension(at ?? "") + " / " + N.Class(h) + " / " + h.ToInt64().ToString("X"); }   // the program and the kind of window, never its title
        static void Run()
        {
            var o = new List<string>(); int bad = 0; Action<string, bool> ok = (n, r) => { if (!r) bad++; o.Add((r ? "ok    " : "FAIL  ") + n + "   [" + Front() + "]"); }; var ready = new ManualResetEvent(false); keep = Hook;
            var t = new Thread(delegate() { thread = GetCurrentThreadId(); hook = N.SetWindowsHookEx(13, keep, IntPtr.Zero, 0); ready.Set(); MSG m; while (GetMessage(out m, IntPtr.Zero, 0, 0) > 0) { } N.UnhookWindowsHookEx(hook); }) { IsBackground = true, Priority = ThreadPriority.Highest }; t.Start(); ready.WaitOne();
            int all = keys.Length * 2; ok("nothing held: every key comes through", Go(keys) == all); bool on; IntPtr front = N.GetForegroundWindow();
            using (Process p = Child("cap", out on)) { var w = Stopwatch.StartNew(); ok("held", on); int n = Go(keys); ok("no key gets through (" + n + ")", n == 0); while (w.ElapsedMilliseconds < 3300) Thread.Sleep(20); n = Go(keys); ok("stuck before Watch: free by itself after the limit (" + n + " of " + all + ")", n == all && !p.HasExited); try { p.Kill(); p.WaitForExit(3000); } catch (Exception) { } }
            using (Process p = Child("one", out on)) { int n = Go(keys); ok("held again (" + n + ")", on && n == 0); p.Kill(); p.WaitForExit(3000); n = Go(keys); ok("killed: free at once (" + n + " of " + all + ")", n == all); }
            using (Process p = Child("two", out on)) { int a = seen; for (int i = 0; i < 260; i++) { byte k = keys[i % keys.Length]; Down(k); Up(k); Thread.Sleep(12); } Thread.Sleep(150); int n = seen - a; ok("260 keys while it keeps signing up anew (" + n + " got through)", on && n == 0); p.Kill(); p.WaitForExit(3000); n = Go(keys); ok("loading screen killed: free at once (" + n + " of " + all + ")", n == all); }
            Down(0xA0); Down(0x5B); Thread.Sleep(60); int s0 = seen;
            using (Process p = Child("one", out on)) { int o0 = own; Up(0xA0); Thread.Sleep(120); ok("Shift that was down already is let go of", on && seen - s0 == 1); Up(0x5B); Thread.Sleep(200); ok("Windows key that was down already is let go of, not alone (" + (own - o0) + ")", own - o0 == 3); p.Kill(); p.WaitForExit(3000); }
            Thread.Sleep(150); string stuck = ""; foreach (int k in new[] { 0x5B, 0x5C, 0x10, 0x11, 0x12, 0xA0, 0xA1, 0xA2, 0xA3, 0xA4, 0xA5, 0x53, 0x7E, 0x1B, 0x0D }) if ((N.GetAsyncKeyState(k) & 0x8000) != 0) stuck += " " + k.ToString("X"); ok("no key hangs" + stuck, stuck == ""); ok("the same window is still in front", N.GetForegroundWindow() == front);
            PostThreadMessage(thread, 0x12, IntPtr.Zero, IntPtr.Zero); o.Add(bad == 0 ? "ALL PASSED" : bad + " FAILED"); File.WriteAllLines(Path.Combine(App.outDir, "held-live.txt"), o.ToArray());
        }
        internal static void Checks(Dictionary<string, Action> all)
        {
            all["held-live"] = delegate { if (App.Asked("held-live")) Run(); }; all["held-cap"] = delegate { if (App.Asked("held-cap")) Hold(3000, false); }; all["held-one"] = delegate { if (App.Asked("held-one")) Hold(40000, false); }; all["held-two"] = delegate { if (App.Asked("held-two")) Hold(40000, true); };
        }
    }
}

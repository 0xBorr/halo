using System; using System.Collections.Generic; using System.Runtime.InteropServices; using System.Threading;
namespace Halo
{
    // While the loading or goodbye screen is up, the keyboard belongs to that screen: no Start menu, no search, no Alt+Tab of Windows behind it. Lives in the program of that screen,
    // so it can never stay behind. Ctrl+Alt+Del always works, that is Windows' own. What is pressed is only remembered as "Esc", "Enter" or "something".
    sealed class KeyGuard : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr H; public uint M; public IntPtr W, L; public uint T; public int X, Y; public uint P; }
        [DllImport("user32.dll")] static extern int GetMessage(out MSG m, IntPtr h, uint a, uint b); [DllImport("user32.dll")] static extern bool PostThreadMessage(uint t, uint m, IntPtr w, IntPtr l); [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        volatile bool esc, enter, any, off; uint thread; readonly N.HookProc keep; readonly HashSet<uint> mine = new HashSet<uint>(); IntPtr hook; int last;
        public bool Esc { get { bool r = esc; esc = false; return r; } } public bool Enter { get { bool r = enter; enter = false; return r; } } public bool Any { get { bool r = any; any = false; return r; } }
        public bool On { get { return hook != IntPtr.Zero; } }
        public void Clicked() { any = true; }
        // Loudness, brightness and media keys are for everybody.
        internal static bool Free(uint vk) { return vk >= 0xAD && vk <= 0xB3; }
        internal static bool Alone(uint vk) { return vk == 0x10 || vk == 0x11 || vk == 0x12 || vk >= 0xA0 && vk <= 0xA5 || vk == 0x14 || vk == 0x90 || vk == 0x91; }   // Shift, Ctrl, Alt, the lock keys: not yet "a key"
        public KeyGuard()
        {
            keep = Hook; var ready = new ManualResetEvent(false);
            var t = new Thread(delegate() { thread = GetCurrentThreadId(); hook = N.SetWindowsHookEx(13, keep, IntPtr.Zero, 0); ready.Set(); if (hook == IntPtr.Zero) { Log.Write("loading: the keyboard could not be held"); return; } MSG m; while (!off && GetMessage(out m, IntPtr.Zero, 0, 0) > 0) { } N.UnhookWindowsHookEx(hook); hook = IntPtr.Zero; }) { IsBackground = true, Priority = ThreadPriority.Highest, Name = "guard" };
            t.Start(); ready.WaitOne(1000);
        }
        IntPtr Hook(int code, IntPtr w, IntPtr l)
        {
            if (code == 0 && !off) try
                {
                    uint vk = (uint)Marshal.ReadInt32(l); int m = w.ToInt32(); bool down = m == 0x100 || m == 0x104;
                    if (!Free(vk)) { if (down) { bool again = !mine.Add(vk); if (!again) { if (vk == 0x1B) esc = true; if (vk == 0x0D) enter = true; if (!Alone(vk)) any = true; } return new IntPtr(1); } if (mine.Remove(vk)) return new IntPtr(1); }   // the release of a key that was already down goes to whoever saw it go down
                }
                catch (Exception) { }
            return N.CallNextHookEx(IntPtr.Zero, code, w, l);
        }
        public void Dispose() { if (Interlocked.Exchange(ref last, 1) == 1) return; off = true; if (thread != 0) PostThreadMessage(thread, 0, IntPtr.Zero, IntPtr.Zero); }
    }
}

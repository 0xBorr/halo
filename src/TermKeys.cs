using System; using System.Collections.Generic;
namespace Halo
{
    // The shortcuts that everybody knows, also in the terminal. Windows Terminal has them all, but behind Ctrl + Shift; Halo adds the Shift while a terminal is in front.
    // Its settings file is not touched. Ctrl + C stays as it is: it copies what is selected, and else stops what runs.
    static class TermKeys
    {
        const string Class = "CASCADIA_HOSTING_WINDOW_CLASS"; static readonly HashSet<uint> held = new HashSet<uint>();
        // V paste, T another tab of the same kind, W close it, F find, A select all. 0: not one of them.
        internal static byte For(uint vk) { switch (vk) { case 0x56: return 0x56; case 0x54: return 0x44; case 0x57: return 0x57; case 0x46: return 0x46; case 0x41: return 0x41; } return 0; }
        internal static bool Wants(uint vk, Func<int, bool> down) { return For(vk) != 0 && down(0x11) && !down(0x10) && !down(0x12) && !down(0x5B) && !down(0x5C); }   // Alt too: AltGr is Ctrl + Alt
        // On the thread of the keyboard hook. True: this key does not go on.
        public static bool Take(uint vk, bool down, Func<int, bool> state)
        {
            if (!down) return held.Remove(vk); if (!Wants(vk, state)) return false; TermSet t = Config.Now.Term; if (!t.Own || !t.Keys || N.Class(N.GetForegroundWindow()) != Class) return false;
            if (!held.Add(vk) && vk != 0x56) return true; N.Tap(0x10, For(vk)); return true;   // held down: only pasting repeats
        }
        public static void Forget() { held.Clear(); }
        internal static void Check(Action<string, bool> ok)
        {
            var d = new HashSet<int>(); Func<int, bool> s = k => d.Contains(k); ok("shortcuts: nothing without Ctrl", !Wants(0x56, s)); d.Add(0x11); ok("shortcuts: Ctrl + V, T, W, F and A", Wants(0x56, s) && Wants(0x54, s) && Wants(0x57, s) && Wants(0x46, s) && Wants(0x41, s)); ok("shortcuts: Ctrl + C, D, L, R and Z stay with the program", !Wants(0x43, s) && !Wants(0x44, s) && !Wants(0x4C, s) && !Wants(0x52, s) && !Wants(0x5A, s));
            d.Add(0x10); ok("shortcuts: with Shift the terminal does it itself", !Wants(0x56, s)); d.Remove(0x10); d.Add(0x12); ok("shortcuts: AltGr stays a letter", !Wants(0x56, s)); d.Remove(0x12); d.Add(0x5B); ok("shortcuts: not with the Windows key", !Wants(0x56, s)); ok("shortcuts: another tab is one of the same kind", For(0x54) == 0x44);
        }
    }
}

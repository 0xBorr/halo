using System; using System.Runtime.InteropServices;
namespace Halo
{
    // Is this a weak PC, or a laptop that is saving its battery? Everything in the shell that can do with less asks here, and only here.
    static class Easy
    {
        [StructLayout(LayoutKind.Sequential)] struct POWER { public byte Ac, Flag, Percent, Saver; public int Life, Full; } [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out POWER p);
        public static Func<bool> Decide = Guess;   // Halo's own setting for weak PCs can take this place
        static int asked; static bool known, was;
        public static bool On
        {
            get
            {
                if (App.Preview) return false; int t = Environment.TickCount; if (known && unchecked(t - asked) < 15000) return was; asked = t; known = true; bool now; try { now = Decide(); } catch (Exception e) { Log.Write("easy: " + e.Message); now = false; }
                was = now; return now;
            }
        }
        // One processor core or two, or less than 5 GB of memory, or Windows itself is saving the battery.
        internal static bool Judge(int cores, double gb, bool saver) { return saver || cores <= 2 || gb > 0 && gb < 5; }
        static bool Guess() { var m = new N.MEMSTAT { Len = (uint)Marshal.SizeOf(typeof(N.MEMSTAT)) }; double gb = N.GlobalMemoryStatusEx(ref m) ? m.Total / 1073741824.0 : 0; POWER p; return Judge(Environment.ProcessorCount, gb, GetSystemPowerStatus(out p) && p.Saver == 1 && (p.Flag & 128) == 0); }
    }
}

using System; using System.Runtime.InteropServices;
namespace Halo
{
    // The built-in screen of a laptop. It does not listen to the monitor cable: Windows' own display driver does it, or else the BIOS by way of WMI. Neither needs an administrator.
    static class BrightPanel
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateFile(string n, uint access, uint share, IntPtr sec, uint how, uint flags, IntPtr t);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool DeviceIoControl(IntPtr h, uint code, byte[] a, int an, byte[] b, int bn, out int got, IntPtr o);
        const uint Steps = 0x230494, Query = 0x230498, Write = 0x23049C;   // IOCTL_VIDEO_QUERY_SUPPORTED_BRIGHTNESS, _QUERY_DISPLAY_BRIGHTNESS, _SET_DISPLAY_BRIGHTNESS
        static int way;   // 0 not looked yet, 1 driver, 2 WMI, -1 none

        static bool Io(uint code, byte[] a, byte[] b, out int got)
        {
            got = 0; IntPtr h = CreateFile("\\\\.\\LCD", 0x80000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero); if (h == new IntPtr(-1) || h == IntPtr.Zero) return false; try { return DeviceIoControl(h, code, a, a == null ? 0 : a.Length, b, b == null ? 0 : b.Length, out got, IntPtr.Zero); } finally { CloseHandle(h); }
        }
        // Three bytes: which of the two counts (1 plugged in, 2 battery, 3 both), the level when plugged in, the level on the battery.
        internal static int Level(byte[] b, int got) { if (got < 3) return -1; int v = b[0] == 1 ? b[1] : b[0] == 2 ? b[2] : Math.Max(b[1], b[2]); return v >= 0 && v <= 100 ? v : -1; }
        static int Driver() { var b = new byte[3]; int n; return Io(Query, null, b, out n) ? Level(b, n) : -1; }
        internal static int Nearest(byte[] steps, int n, int want) { int best = want, far = 1000; for (int i = 0; i < n; i++) if (steps[i] <= 100 && Math.Abs(steps[i] - want) < far) { far = Math.Abs(steps[i] - want); best = steps[i]; } return best; }

        static object Wmi(string cls) { dynamic w = Marshal.BindToMoniker("winmgmts:\\\\.\\root\\WMI"); foreach (dynamic x in w.InstancesOf(cls)) if ((bool)x.Active) return x; return null; }
        static int Bios() { try { dynamic x = Wmi("WmiMonitorBrightness"); return x == null ? -1 : Convert.ToInt32(x.CurrentBrightness); } catch (Exception) { return -1; } }   // a desktop PC simply has no such thing

        // The level now, 0 to 100; -1: this PC has no built-in screen that can be set. Slow, never on the UI thread.
        public static int Now()
        {
            if (way < 0) return -1; if (way != 2) { int v = Driver(); if (v >= 0) { way = 1; return v; } if (way == 1) return -1; } int b = Bios(); way = b >= 0 ? 2 : -1; return b;
        }
        // Sets it, looks whether it really changed, and gives the level that is true then. -1: it does not work.
        public static int Set(int percent)
        {
            int was = Now(); if (was < 0) return -1; percent = Math.Max(0, Math.Min(100, percent)); if (Try(percent, was)) return Now(); if (way == 1 && Bios() >= 0) { way = 2; if (Try(percent, was)) return Now(); } way = -1; Log.Write("brightness: the built-in screen does not follow"); return -1;
        }
        static bool Try(int percent, int was)
        {
            int to = percent, n; if (way == 1)
            {
                var steps = new byte[256]; if (Io(Steps, null, steps, out n) && n > 0) to = Nearest(steps, n, percent); if (to == was) return true; if (!Io(Write, new byte[] { 3, (byte)to, (byte)to }, null, out n)) return false;
            }
            else { try { dynamic m = Wmi("WmiMonitorBrightnessMethods"); if (m == null) return false; m.WmiSetBrightness(1, percent); } catch (Exception e) { Log.Write("brightness: " + e.Message); return false; } if (Math.Abs(percent - was) < 6) return true; }   // some panels have few steps: a small change may land on the same one
            for (int i = 0; i < 6; i++) { System.Threading.Thread.Sleep(70); int now = way == 1 ? Driver() : Bios(); if (now >= 0 && (now != was || Math.Abs(now - to) <= 3)) return true; } return false;
        }
        internal static void Check(Action<string, bool> ok)
        {
            ok("brightness, laptop: the level that counts", Level(new byte[] { 1, 70, 40 }, 3) == 70 && Level(new byte[] { 2, 70, 40 }, 3) == 40 && Level(new byte[] { 3, 55, 55 }, 3) == 55 && Level(new byte[] { 3, 0, 0 }, 0) == -1);
            ok("brightness, laptop: the nearest step", Nearest(new byte[] { 0, 10, 40, 100 }, 4, 33) == 40 && Nearest(new byte[] { 0, 10, 40, 100 }, 4, 71) == 100 && Nearest(new byte[4], 0, 33) == 33);
        }
    }
}

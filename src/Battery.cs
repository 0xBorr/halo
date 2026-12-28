using System; using System.Collections.Generic; using System.Runtime.InteropServices; using System.Windows; using System.Windows.Media;
namespace Halo
{
    class BatteryState { public bool Here, Plugged, Charging; public int Percent; public int Minutes = -1; }   // Minutes: left, or until it is full; -1 unknown

    // The battery of a laptop or tablet. A desktop PC has none, and a UPS behind a desktop PC is not one either.
    static class Battery
    {
        [StructLayout(LayoutKind.Sequential)] struct POWER { public byte Ac, Flag, Percent, Saver; public int Life, Full; }
        [StructLayout(LayoutKind.Sequential)] struct CELL { public byte Ac, Present, Charging, Discharging, A, B, C, Tag; public uint Most, Left; public int Rate; public uint Seconds, Low, Warn; }
        [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out POWER p); [DllImport("powrprof.dll")] static extern int CallNtPowerInformation(int level, IntPtr a, uint an, out CELL c, uint n); [DllImport("powrprof.dll")] static extern int PowerDeterminePlatformRoleEx(uint version);
        static int role = -1, asked; static BatteryState last;

        // What kind of PC is this? 1 desktop, 3 workstation, 4, 5 and 7 servers. Everything else may be a laptop, also when the maker did not say.
        internal static bool Portable(int role) { return role != 1 && role != 3 && role != 4 && role != 5 && role != 7; }
        // flag: 128 no battery, 255 unknown, 8 charging. life: seconds left. rate: milliwatts, below zero while it is used.
        internal static BatteryState Judge(int role, int ac, int flag, int percent, int life, uint most, uint left, int rate)
        {
            var s = new BatteryState { Plugged = ac == 1, Percent = Math.Max(0, Math.Min(100, percent)) }; s.Here = Portable(role) && flag != 255 && (flag & 128) == 0 && percent <= 100; if (!s.Here) return s; s.Charging = s.Plugged && (flag & 8) != 0 && s.Percent < 100;
            if (s.Charging && rate > 0 && most > left) s.Minutes = (int)Math.Min(24 * 60, (long)(most - left) * 60 / rate); else if (!s.Plugged && life > 0) s.Minutes = life / 60; else if (!s.Plugged && rate < 0 && left > 0) s.Minutes = (int)Math.Min(48 * 60, (long)left * 60 / -(long)rate); return s;
        }
        public static BatteryState Now   // cheap: one question to Windows, at most every four seconds
        {
            get
            {
                int t = Environment.TickCount; if (last != null && unchecked(t - asked) < 4000) return last; asked = t; try
                {
                    if (role < 0) role = PowerDeterminePlatformRoleEx(2); POWER p; if (!Portable(role) || !GetSystemPowerStatus(out p)) return last = new BatteryState(); CELL c; if (CallNtPowerInformation(5, IntPtr.Zero, 0, out c, (uint)Marshal.SizeOf(typeof(CELL))) != 0) c = new CELL(); return last = Judge(role, p.Ac, p.Flag, p.Percent, p.Life, c.Most, c.Left, c.Rate);
                }
                catch (Exception e) { Log.Write("battery: " + e.Message); role = 1; return last = new BatteryState(); }
            }
        }
        public static bool Here { get { return Now.Here; } }
        internal static string Time(int m) { return m < 1 ? "less than a minute" : m < 60 ? m + " min" : m / 60 + " h" + (m % 60 == 0 ? "" : " " + m % 60 + " min"); }
        internal static string Say(BatteryState s) { return s.Percent + "%" + (s.Charging ? ", charging" + (s.Minutes >= 0 ? ". Full in about " + Time(s.Minutes) : "") : s.Plugged ? s.Percent >= 95 ? ", full" : ", plugged in, not charging" : s.Minutes >= 0 ? ". About " + Time(s.Minutes) + " left" : ", on the battery"); }

        // ---- a warning at 20, 10 and 5 percent, each once, until it has been plugged in again
        static int warned = 100;
        internal static int Warn(BatteryState s, ref int before) { if (!s.Here || s.Plugged) { before = 100; return 0; } foreach (int at in new[] { 5, 10, 20 }) if (s.Percent <= at) { if (before <= at) return 0; before = at; return at; } return 0; }
        public static void Watch(BatteryState s)
        {
            int at = Warn(s, ref warned); if (at == 0 || App.Preview) return; string left = s.Minutes >= 0 ? "About " + Time(s.Minutes) + " left. " : "";
            Toast.Offer(new List<Note> { new Note { App = "Halo", Title = at == 5 ? "Battery almost empty: " + s.Percent + "%" : "Battery low: " + s.Percent + "%", Text = left + (at == 5 ? "Plug the laptop in now, or save your work." : "Plug the laptop in when you can."), At = DateTime.Now, Fresh = true } });
        }
        internal static void Check(Action<string, bool> ok)
        {
            Func<int, int, int, int, int, uint, uint, int, BatteryState> j = Judge; BatteryState a = j(2, 0, 1, 62, 7500, 50000, 31000, -14000), b = j(2, 1, 8, 40, -1, 50000, 20000, 30000), c = j(1, 0, 1, 80, 600, 0, 0, 0), d = j(2, 1, 128, 255, -1, 0, 0, 0), e = j(0, 0, 1, 50, -1, 50000, 25000, -25000), f = j(2, 1, 0, 80, -1, 50000, 40000, 0);
            ok("battery: on the battery", a.Here && !a.Plugged && a.Minutes == 125 && Say(a) == "62%. About 2 h 5 min left"); ok("battery: charging, with the time until it is full", b.Charging && b.Minutes == 60 && Say(b) == "40%, charging. Full in about 1 h"); ok("battery: a desktop with a UPS shows nothing", !c.Here); ok("battery: none in this PC", !d.Here); ok("battery: time from what it uses when Windows does not say", e.Minutes == 60); ok("battery: plugged in and held at 80%", f.Here && !f.Charging && Say(f) == "80%, plugged in, not charging");
            int w = 100; var s = new BatteryState { Here = true, Percent = 21 }; string got = ""; foreach (int p in new[] { 21, 20, 19, 10, 9, 5, 4 }) { s.Percent = p; int x = Warn(s, ref w); if (x > 0) got += x + ";"; } s.Plugged = true; Warn(s, ref w); s.Plugged = false; s.Percent = 8; got += Warn(s, ref w); ok("battery: warns once per level, and again after charging", got == "20;10;5;10");
        }
    }

    // A small battery in the bar: how full it is, and a bolt while it charges.
    class BatteryMark : FrameworkElement
    {
        double level; bool bolt; static readonly Pen soft = Line(90); static readonly Brush red = Ui.B(255, 255, 122, 112), amber = Ui.B(255, 255, 196, 92), green = Ui.B(255, 143, 227, 169); static readonly Geometry flash = Flash();
        static Pen Line(byte a) { var p = new Pen(Ui.B(a, 255, 255, 255), 1.1); p.Freeze(); return p; } static Geometry Flash() { var g = Geometry.Parse("M12.6,1.6 L8.2,7.4 H11 L9.8,12.4 L14.4,6.4 H11.5 Z"); g.Freeze(); return g; }
        public BatteryMark() { Width = 24; Height = 14; VerticalAlignment = VerticalAlignment.Center; IsHitTestVisible = false; }
        public void Show(int percent, bool charging) { double l = percent / 100.0; if (l == level && charging == bolt) return; level = l; bolt = charging; InvalidateVisual(); }
        protected override void OnRender(DrawingContext d)
        {
            d.DrawRoundedRectangle(null, soft, new Rect(0.55, 1.55, 20.9, 10.9), 3.4, 3.4); d.DrawRoundedRectangle(Ui.Dim, null, new Rect(22.4, 5, 1.4, 4), 0.7, 0.7); double w = Math.Max(2, 17.4 * level); d.DrawRoundedRectangle(bolt ? green : level <= 0.1 ? red : level <= 0.2 ? amber : Ui.White, null, new Rect(2.3, 3.3, w, 7.4), 1.8, 1.8);
            if (bolt) { d.DrawGeometry(Brushes.Black, new Pen(Brushes.Black, 1.6) { LineJoin = PenLineJoin.Round }, flash); d.DrawGeometry(Brushes.White, null, flash); }
        }
    }
}

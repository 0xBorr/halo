using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Edge = System.Windows.Controls.Dock;

namespace Halo
{
    // What Windows documents for making itself easier to use (SystemParametersInfo). By name, through Tuned and Tune.
    static class SetEase
    {
        [StructLayout(LayoutKind.Sequential)] struct KEYS { public int Size, Flags; }
        [StructLayout(LayoutKind.Sequential)] struct FILTER { public int Size, Flags, Wait, Delay, Repeat, Bounce; }
        [DllImport("user32.dll", SetLastError = true)] static extern bool SystemParametersInfo(uint what, uint a, ref KEYS p, uint save);
        [DllImport("user32.dll", SetLastError = true)] static extern bool SystemParametersInfo(uint what, uint a, ref FILTER p, uint save);
        [DllImport("user32.dll", SetLastError = true)] static extern bool SystemParametersInfo(uint what, uint a, ref int p, uint save);
        [DllImport("user32.dll", SetLastError = true)] static extern bool SystemParametersInfo(uint what, uint a, IntPtr p, uint save);
        // name, the number to read with (writing is always one higher)
        static readonly Dictionary<string, uint> plain = new Dictionary<string, uint> { { "motion", 0x1042 }, { "sonar", 0x101C }, { "cues", 0x100A }, { "caret", 0x2006 }, { "stay", 0x2016 } };
        static void Need(bool ok) { if (!ok) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()); }
        static KEYS Keys(uint what) { var k = new KEYS { Size = 8 }; Need(SystemParametersInfo(what, 8, ref k, 0)); return k; }
        static FILTER Filter() { var k = new FILTER { Size = 24 }; Need(SystemParametersInfo(0x32, 24, ref k, 0)); return k; }
        public static int Get(string what)
        {
            uint n; if (plain.TryGetValue(what, out n)) { int v = 0; Need(SystemParametersInfo(n, 0, ref v, 0)); return v; }
            switch (what) { case "sticky": return Keys(0x3A).Flags & 1; case "stickykey": return (Keys(0x3A).Flags & 4) != 0 ? 1 : 0; case "toggle": return Keys(0x34).Flags & 1; case "filter": return Filter().Flags & 1; } throw new ArgumentException(what);
        }
        static int Bit(int flags, int bit, int v) { return v != 0 ? flags | bit : flags & ~bit; }
        public static void Set(string what, int v)
        {
            uint n; if (plain.TryGetValue(what, out n)) { Need(SystemParametersInfo(n + 1, 0, new IntPtr(v), 3)); return; }
            KEYS k; switch (what)
            {
                case "sticky": k = Keys(0x3A); k.Flags = Bit(k.Flags, 1, v); Need(SystemParametersInfo(0x3B, 8, ref k, 3)); return; case "stickykey": k = Keys(0x3A); k.Flags = Bit(k.Flags, 4, v); Need(SystemParametersInfo(0x3B, 8, ref k, 3)); return;
                case "toggle": k = Keys(0x34); k.Flags = Bit(k.Flags, 1, v); Need(SystemParametersInfo(0x35, 8, ref k, 3)); return; case "filter": var f = Filter(); f.Flags = Bit(f.Flags, 1, v); Need(SystemParametersInfo(0x33, 24, ref f, 3)); return;
            }
            throw new ArgumentException(what);
        }
    }

    static partial class SetPages
    {
        // The main program points this at the Optimise tab of the task manager.
        public static Action OpenTuning = () => TaskHub.Open("optimise");
        static SetLine Does(SetPage p, string glyph, string title, string sub, string what) { return p.Switch(glyph, title, sub, () => Sys.Tuned(what) != 0, v => Sys.Tune(what, v ? 1 : 0)); }
        static SetLine Tool(string glyph, string title, string sub, string exe) { return new SetLine(glyph, title, sub, SetTap.Button("Start", () => { if (!App.Preview) global::Halo.Apps.Open(exe, null); }, 0)); }
        public static void Easier(SetPage p)
        {
            p.Section("See"); p.Card(new SetLine("\uE962", "Find the pointer with Ctrl", "Tap Ctrl alone and a ring closes in on your pointer", Ui.Row(SetTap.Button("Show me", () => PointerRing.Show(), 0).At(0, 0, 12, 0), new SetToggle(() => PointerRing.On, v => { PointerRing.On = v; p.View.Save(); }))), Dial(p, "\uE8AC", "Text cursor", "How thick the blinking line is", "caret", 1, 20, 1, v => (int)v + " px"), Does(p, "\uE8D2", "Underline shortcut letters", "In menus of older programs", "cues"), Does(p, "\uE945", "Motion in Windows", "Fading and sliding in Windows and apps. Halo\u2019s own is under Personalise, Animations.", "motion"));
            p.Section("Hear"); p.Card(Dial(p, "\uEA8F", "Keep messages on screen", "How long a notification of Windows stays", "stay", 5, 30, 1, v => (int)v + " s"));
            p.Section("Type"); p.Card(Does(p, "\uE765", "Sticky keys", "Press Shift, Ctrl, Alt and Win one after the other", "sticky"), Does(p, "\uE7FC", "Sticky keys by pressing Shift five times", "Many players switch this off", "stickykey"), Does(p, "\uE767", "Beep for Caps Lock", "A tone when Caps, Num or Scroll Lock goes on or off", "toggle"), Does(p, "\uE916", "Filter keys", "Ignores very short and repeated presses", "filter"));
            p.Section("Tools"); p.Card(Tool("\uE8A3", "Magnifier", "Win and Esc together stop it", "magnify.exe"), Tool("\uE765", "Keyboard on the screen", null, "osk.exe"), Tool("\uE7F3", "Narrator", "Reads the screen aloud. Win, Ctrl and Enter together stop it.", "narrator.exe"));
        }

        static Border Badge(SetPage p)
        {
            var t = Ui.Col(Ui.T(Os.Full, 18, null, true), Ui.T("Your own desktop, on this PC", 12.5, Ui.Dim, false).At(0, 3, 0, 0)); t.VerticalAlignment = VerticalAlignment.Center; var b = SetTap.Button("About this PC", AboutPc.Open, 0); DockPanel.SetDock(b, Edge.Right); var d = new DockPanel(); d.Children.Add(b); d.Children.Add(Ui.Row(new Logo(56), t.At(14, 0, 0, 0))); return new Border { Child = d, Padding = new Thickness(12, 12, 18, 12) };
        }
    }

    partial class SetView
    {
        static SetFind[] Extra { get { return new[] {
            new SetFind("access", "Find the pointer with Ctrl", "muisaanwijzer zoeken,cursor zoeken,find mouse"), new SetFind("access", "Text cursor", "tekstcursor,caret,dikte,cursor thickness"), new SetFind("access", "Underline shortcut letters", "sneltoetsen onderstrepen,access keys"), new SetFind("access", "Motion in Windows", "animaties,animations,beweging,windows animations"), new SetFind("access", "Keep messages on screen", "meldingen langer,notification time,duur"),
            new SetFind("access", "Sticky keys", "plaktoetsen,shift,toegankelijkheid"), new SetFind("access", "Sticky keys by pressing Shift five times", "plaktoetsen uitzetten,shift 5"), new SetFind("access", "Beep for Caps Lock", "schakeltoetsen,toggle keys,caps lock geluid"), new SetFind("access", "Filter keys", "filtertoetsen"), new SetFind("access", "Magnifier", "vergrootglas,loep,zoom"), new SetFind("access", "Keyboard on the screen", "schermtoetsenbord,on-screen keyboard,osk"), new SetFind("access", "Narrator", "verteller,schermlezer,screen reader,voorlezen"),
            new SetFind("tuning", "Optimise", "performance,prestaties,sneller,optimaliseren,optimize,tweaks,fps,speed up,versnellen"), new SetFind("network", "VPN", "vpn"), new SetFind("network", "Wi-Fi", "wifi,draadloos,wireless"), new SetFind("network", "Mobile hotspot", "hotspot,delen,tethering"), new SetFind("display", "Graphics", "gpu voorkeur,vrr,variable refresh"), new SetFind("look", "Themes", "thema,muisaanwijzers,bureaubladpictogrammen"), new SetFind("look", "Lock screen", "vergrendelingsscherm"), new SetFind("apps", "Optional features", "optionele onderdelen,windows features"), new SetFind("account", "Other users", "gebruikers,gezin,family"), new SetFind("system", "Recovery", "herstel,reset,opnieuw installeren") }; } }
    }
}

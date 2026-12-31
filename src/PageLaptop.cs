using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Halo
{
    // Should Halo be economical right now? One decision, made here, for everything that draws or looks around. Reading Saving is quick and safe on every thread; nothing polls:
    // Windows tells when the cable goes in or out and when the charge changes; its own energy saver is seen at that moment too.
    static class Laptop
    {
        [StructLayout(LayoutKind.Sequential)] struct POWER { public byte Ac, Flag, Percent, Saver; public int Life, Full; }
        [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out POWER p);
        static volatile bool saving, battery, has, begun; static Dispatcher ui;
        public static bool Saving { get { if (!begun) Look(); return saving; } }              // the one to ask
        public static bool OnBattery { get { if (!begun) Look(); return battery; } }          // running on it now
        public static bool HasBattery { get { if (!begun) Look(); return has; } }
        public static event Action Changed;                                                    // on the UI thread, when Saving changed

        // ---- what economical means, so that everybody does the same
        public static int Frames { get { return Saving ? 30 : 120; } }                        // most pictures per second for motion that Halo draws itself
        public static bool Effects { get { return !Saving; } }                                // blur, glow, particles, bars that dance with the music
        public static int Every(int ms) { return Saving ? ms * 3 : ms; }                       // how long to wait between two looks at something
        // For a timer that has to keep its own pace: true means skip this round. Give every timer its own counter.
        public static bool Skip(ref int n) { return Saving && ++n % 3 != 0; }

        internal static bool Decide(string when, bool onBattery, bool saver) { return when == "always" || when != "never" && (onBattery || saver); }
        // Percent 255 or flag 128: no battery. A desktop with a UPS counts as one with a battery, which is right: then it is worth saving too.
        internal static bool Real(byte flag, byte percent) { return (flag & 128) == 0 && flag != 255 && percent <= 100; }
        static void Look()
        {
            POWER p; bool ok = GetSystemPowerStatus(out p); has = ok && Real(p.Flag, p.Percent); battery = has && p.Ac == 0; bool now = Decide(Config.Now.Laptop.When, battery, ok && p.Saver == 1 || tight) || ShareWatch.Live; if (now == saving) return; saving = now; if (!begun) return;
            Log.Write(now ? "economical: on" : "economical: off"); Action a = Changed; if (a != null && ui != null) ui.BeginInvoke(new Action(delegate { foreach (Action x in a.GetInvocationList()) try { x(); } catch (Exception e) { Log.Write("economical: " + e.Message); } }));
        }
        // Once, on the UI thread, after the settings were read.
        public static void Begin()
        {
            if (App.Preview || begun) return; tight = HaloPlans.Current == 0; Look(); begun = true; ui = Dispatcher.CurrentDispatcher; SystemEvents.PowerModeChanged += delegate(object s, PowerModeChangedEventArgs e) { if (e.Mode == PowerModes.Suspend) return; bool was = battery; Look(); if (was != battery) Swap(); }; Swap();
        }
        static volatile bool tight; public static void Weigh() { if (App.Preview || !begun) return; tight = HaloPlans.Current == 0; Look(); }   // the power mode changed, or the screen is shared
        public static void Again() { if (App.Preview) return; Look(); Swap(); }   // a setting changed
        // The power mode goes along when the user wants that. What was chosen by hand in the meantime wins.
        internal static int Next(bool wants, bool onBattery, int now, ref int before)
        {
            if (wants && onBattery) { if (now == 0 || before >= 0) return -1; before = now < 0 ? 1 : now; return 0; } if (before < 0) return -1; int to = before; before = -1; return now == 0 ? to : -1;
        }
        static void Swap()
        {
            LaptopSet s = Config.Now.Laptop; if (!s.Mode && s.Before < 0) return; int before = s.Before, to = Next(s.Mode, battery, HaloPlans.Current, ref before); if (before != s.Before) { s.Before = before; ui.BeginInvoke(new Action(Config.Save)); } if (to >= 0) PaceMode.Choose(to == 0 ? SetPages.Saver : to == 2 ? SetPages.Quick : Guid.Empty, false, true);
        }
    }

    static partial class SetPages
    {
        // "Halo on a battery", at the top of the Power page. On a desktop it is a way to make Halo lighter.
        public static void LaptopCard(SetPage p)
        {
            LaptopSet s = K.Laptop; bool has = App.Preview || Laptop.HasBattery; Action save = p.View.Save; SetLine line = null; Func<string> say = () => (has ? "Fewer effects, calmer motion and less work in the background" : "Fewer effects and calmer motion, for a PC that is not so fast") + (App.Preview ? "" : Laptop.Saving ? ". On now" : ". Off now"); string[] ids = has ? LaptopSet.Whens : new[] { "always", "never" }, names = has ? new[] { "On battery", "Always", "Never" } : new[] { "On", "Off" }; int at = Array.IndexOf(ids, s.When); if (at < 0) at = has ? 0 : 1;
            line = new SetLine("\uE83F", "Economical Halo", say(), new SetPick(names, at, n => { s.When = ids[n]; save(); Laptop.Again(); line.Say(say()); })); p.Card(line, has ? p.Switch("\uEC49", "Power saving on battery", "Also switches the power mode, and back when the cable is in again", () => s.Mode, v => { s.Mode = v; save(); Laptop.Again(); }) : null);
        }
    }
}

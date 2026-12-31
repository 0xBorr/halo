using System; using System.Collections.Generic; using System.Linq; using System.Runtime.InteropServices; using System.Threading.Tasks; using System.Windows; using System.Windows.Threading;
namespace Halo
{
    // Power saving while you are away: after some minutes without mouse or keys, and back to exactly what it was at the first movement. Not during a game or a film.
    public class AwaySet { public bool On { get; set; } public int After { get; set; } public bool Dark { get; set; } public string Was { get; set; } public AwaySet() { After = 5; Dark = true; Was = ""; } }   // Was: the plan and the two power modes from before
    public partial class Config { AwaySet away; public AwaySet Away { get { return away ?? (away = new AwaySet()); } set { away = value; } } }
    static class IdleSaver
    {
        [DllImport("powrprof.dll")] static extern uint CallNtPowerInformation(int what, IntPtr a, int an, out uint b, int bn);
        static volatile bool live; internal static bool Live { get { return live; } } static int n; static uint at; static DispatcherTimer quick; static Task chain = Task.FromResult(0); static readonly List<string> dark = new List<string>(); static AwaySet S { get { return Config.Now.Away; } }
        internal static bool Due(int minutes, uint idle, bool busy, int mode) { return !busy && mode != 0 && idle >= minutes * 60000L; }
        // A film, a call with picture or a presentation asks Windows to keep the screen on.
        static bool Shown() { uint f; return CallNtPowerInformation(16, IntPtr.Zero, 0, out f, 4) == 0 && (f & 2) != 0; }
        static bool Busy() { return GameBoost.Live || SongPopup.Owned() || App.Tiler.Playing() || App.Tiler.Wins.Any(w => GameLine.IsGame(w.Path)) || Shown(); }
        public static void Tick()   // every second, UI thread
        {
            ShareWatch.Tick(); if (App.Preview || App.Leaving || live || !S.On || ++n % 5 != 0) return; uint last = global::HaloGlow.Pane.LastInput(); if (last == 0) return; uint idle = unchecked((uint)Environment.TickCount - last); if (idle < S.After * 60000L || !Due(S.After, idle, Busy(), HaloPlans.Current)) return;
            live = true; at = last; IPlanSystem y = HaloPlans.Sys; Func<Guid?, string> say = g => g == null ? "" : g.Value.ToString(); S.Was = y.Active() + "|" + say(y.Mode(true)) + "|" + say(y.Mode(false)); Config.Save(); Log.Write("away: power saving");
            if (S.Dark) foreach (Mon m in N.Monitors()) { dark.Add(m.Name + "|away"); Dim.Set(m.Name + "|away", m.Full, 25, 1600); }
            Do(delegate { if (y.All().Contains(HaloPlans.Ids[0])) HaloPlans.Use(0); else foreach (bool mains in new[] { true, false }) y.Mode(mains, SetPages.Saver); });   // its own plan only when it is there already: making it can ask a question, and nobody is here to answer
            if (quick == null) { quick = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(120) }; quick.Tick += delegate { if (global::HaloGlow.Pane.LastInput() != at) End(); }; } quick.Start();
        }
        static void Do(Action a) { chain = chain.ContinueWith(t => { try { a(); } catch (Exception e) { Log.Write("away: " + e.Message); } PaceMode.Say(); }); }
        static void Light() { if (quick != null) quick.Stop(); foreach (string s in dark) Dim.Set(s, new RECT(), 100, 850); dark.Clear(); }   // it gets light again softly
        static void End() { if (!live) return; live = false; Light(); string was = S.Was; S.Was = ""; Config.Save(); Log.Write("away: back"); Do(() => Restore(was)); }
        static void Restore(string was)
        {
            string[] l = (was ?? "").Split('|'); Guid g; if (l.Length != 3 || HaloPlans.Current > 0) return; IPlanSystem y = HaloPlans.Sys;   // somebody chose something else meanwhile: that stays
            if (Guid.TryParse(l[0], out g) && y.Active() != g && y.All().Contains(g)) y.Activate(g); for (int i = 1; i < 3; i++) if (Guid.TryParse(l[i], out g)) y.Mode(i == 1, g);
        }
        // A mode chosen by hand wins.
        public static void Forget() { if (App.Preview || !live && string.IsNullOrEmpty(S.Was)) return; Application.Current.Dispatcher.BeginInvoke(new Action(delegate { live = false; Light(); S.Was = ""; Config.Save(); })); }
        public static void Begin() { if (App.Preview || live || string.IsNullOrEmpty(S.Was)) return; string was = S.Was; S.Was = ""; Config.Save(); Do(() => Restore(was)); }   // Halo stopped while you were away
        public static void Stop() { if (!live) return; live = false; Light(); try { chain.Wait(2000); Restore(S.Was); S.Was = ""; Config.Save(); } catch (Exception e) { Log.Write("away: " + e.Message); } }

        static readonly int[] times = { 1, 2, 3, 5, 10, 15, 30 };
        internal static void Rows(SetPage p)
        {
            Action save = p.View.Save; int now = Array.IndexOf(times, S.After); p.Section("Power saving");
            p.Card(new SetLine("\uEC0A", "Switch to power saving by itself", "After this long without mouse or keys. Touch anything and your own mode and brightness come back softly. Not during a game or a film", new SetDrop(new[] { "Never" }.Concat(times.Select(t => t == 1 ? "After 1 minute" : "After " + t + " minutes")).ToArray(), !S.On ? 0 : (now < 0 ? 3 : now) + 1, i => { S.On = i > 0; if (i > 0) S.After = times[i - 1]; save(); if (i == 0 && !App.Preview) End(); })),
                p.Switch("\uE706", "Dim the screens while away", "To 25%, with a dark layer. Your own brightness is not touched", () => S.Dark, v => { S.Dark = v; save(); }),
                p.Slide("\uE7E8", "Brightness in power saving", "When you choose that mode yourself. Afterwards your own brightness comes back", 10, 100, 5, Config.Now.Calm.Level, v => (int)v + "%", v => { Config.Now.Calm.Level = (int)v; save(); }, null),
                p.Switch("\uE7F4", "Lighter while you share your screen", "Halo\u2019s moving themes and effects stand still, so your stream stays smooth", () => Config.Now.Calm.Share, v => { Config.Now.Calm.Share = v; save(); }));
        }
        internal static void Lamp(SetPage p)
        {
            SetRail r = null; bool mine = false; var b = SetPage.Rail(0, 100, 1, 80, v => Math.Round(v) + "%", v => { mine = true; if (!App.Preview) Bright.Set(v); }, null, out r); SetLine l = new SetLine("\uE706", "Brightness", "Of all screens. A screen that does not listen is dimmed by Halo itself", b); p.Card(l, p.Switch("\uE708", "Dim with a dark layer", "Turn this on when the slider moves but your screen stays as bright as it was", () => Config.Now.Calm.Layer, v => { if (App.Preview) { Config.Now.Calm.Layer = v; return; } Bright.Way(v); }));
            if (!App.Preview) Bright.Look().ContinueWith(t => p.Dispatcher.BeginInvoke(new Action(delegate { if (!p.Dead && !mine && !t.IsFaulted && t.Result.Screens > 0) r.Show(t.Result.Percent, false); })));
        }
    }
}

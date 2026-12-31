using System; using System.Collections.Generic; using System.Diagnostics; using System.Globalization; using System.IO; using System.Linq; using System.Text; using System.Text.RegularExpressions; using System.Threading; using System.Threading.Tasks; using System.Windows;
namespace Halo
{
    // The three power modes. Each has its own power plan in Windows (HaloPlans), sets the screens and the graphics card, and tells afterwards what really changed.
    class ModeState { public int Light = -1, Cpu = -1, Least = -1, Awake = -1, Link = -1, Cool = -1, Watt = -1; public bool? Fan; }   // Fan: true = the quiet curve
    static class PaceMode
    {
        static readonly Guid Cpu = new Guid("54533251-82be-4824-96c1-47b60b740d00"), Max = new Guid("bc5038f7-23e0-4960-96da-33abaf5935ec"), Cool = new Guid("94d3a615-a899-4ac5-ae2b-e4d8f634367f");
        static readonly string[] names = { "Power saving", "Balanced", "Performance" }; // Which brightness goes with a mode; -1: as it is. Power saving dims, and leaving it gives back what you had.
        internal static int Level(int mode, int was, int now, int saver, int before) { if (now < 0) return -1; if (mode == 0) return was == 0 || now <= saver ? -1 : saver; if (was != 0) return -1; return before >= 0 ? before : now <= saver + 1 ? 100 : -1; }
        internal static int Shown(int mode, int now) { return Level(mode, HaloPlans.Current, now, Config.Now.Calm.Level, Config.Now.Calm.Was); }
        static void Screens(int mode, int was, int now) { CalmSet c = Config.Now.Calm; int to = Level(mode, was, now, c.Level, c.Was); if (mode == 0 && was != 0) c.Was = now; else if (mode != 0) c.Was = -1; Application.Current.Dispatcher.BeginInvoke(new Action(Config.Save)); if (to >= 0) Bright.Glide(now, to); }
        static readonly object gate = new object(); static int want = -1; static bool busy;
        static readonly Guid Pci = new Guid("501a4d13-42af-4429-9fd1-a8218c268e20"), Least = new Guid("893dee8e-2bef-41e0-89c6-b55d0929964c"), Awake = new Guid("0cc5b647-c1df-4637-891a-dec35c318583"), Link = new Guid("ee12f906-d277-404b-b6da-e5fa1a576df5");
        public static int Of(Guid g) { return g == SetPages.Saver ? 0 : g == SetPages.Quick ? 2 : 1; }

        // ---- Afterburner's fan curve: pairs of temperature and fan speed
        const string Burner = "MSI Afterburner"; static string Dir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), Burner); } } static string Cfg { get { return Path.Combine(Dir, "Profiles\\MSIAfterburner.cfg"); } } static string Kept { get { return Path.Combine(Config.Dir, "fan-curve-before.txt"); } }
        internal static string Curve(string old, params float[] v)   // same length and head as before, other points
        {
            if (old == null || old.Length < 24 + v.Length * 8 || !Regex.IsMatch(old, "^[0-9A-Fa-f]+\\z") || !old.StartsWith("0000010004000000")) return null; var b = new StringBuilder(old.Substring(0, 24)); foreach (float f in v) foreach (byte x in BitConverter.GetBytes(f)) b.Append(x.ToString("X2")); return b + new string('0', old.Length - b.Length);
        }
        static readonly float[] calm = { 54, 0, 57, 35, 80, 80, 88, 100 };
        static string Line(string text, string key) { Match m = Regex.Match(text, "(?m)^" + key + "=([^\\r\\n]*)"); return m.Success ? m.Groups[1].Value : null; }
        static string With(string text, string key, string v) { return Regex.Replace(text, "(?m)^" + key + "=[^\\r\\n]*", key + "=" + v); }
        static bool? FanQuiet() { try { if (!File.Exists(Cfg)) return null; string t = File.ReadAllText(Cfg, Encoding.Default), c = Line(t, "SwAutoFanControlCurve"); if (Line(t, "SwAutoFanControl") != "1" || c == null) return null; return Curve(c, calm) == c; } catch (Exception) { return null; } }
        // Administrator part: "power quiet" or "power normal", nothing else.
        internal static int Admin(string how)
        {
            bool quiet = how == "quiet"; if (!quiet && how != "normal") return 2; int bad = 0; bool? now = FanQuiet();
            if (now != null && now != quiet) try
                {
                    string t = File.ReadAllText(Cfg, Encoding.Default); string[] keys = { "SwAutoFanControlCurve", "SwAutoFanControlCurve2" }; string made = t; if (quiet) File.WriteAllLines(Kept, keys.Select(k => Line(t, k) ?? "").ToArray()); string[] was = File.Exists(Kept) ? File.ReadAllLines(Kept) : new string[0];
                    for (int i = 0; i < 2; i++) { string c = Line(t, keys[i]), to = quiet ? Curve(c, calm) : was.Length > i && Curve(was[i], calm) != null ? was[i] : null; if (c != null && to != null) made = With(made, keys[i], to); }
                    if (made != t)
                    {
                        string exe = Path.Combine(Dir, "MSIAfterburner.exe"); bool ran = false; foreach (var p in Process.GetProcessesByName("MSIAfterburner")) using (p) { ran = true; p.Kill(); p.WaitForExit(5000); }
                        try { File.WriteAllText(Cfg, made, Encoding.Default); } finally { if (ran) { Process.Start(new ProcessStartInfo(exe, "/s") { UseShellExecute = false, WorkingDirectory = Dir }); Thread.Sleep(5000); if (Process.GetProcessesByName("MSIAfterburner").Length == 0) bad = 3; } }   // it must run again: it steers the fan
                    }
                }
                catch (Exception e) { Log.Write("fan curve: " + e.Message); bad = 3; }
            int full = Watts("power.default_limit"), least = Watts("power.min_limit"); if (full > 0) { int to = quiet ? Math.Max(least, full / 2) : full; if (Watts("power.limit") != to && Smi("-pl " + to) == null) bad = 4; } return bad;
        }
        static string Smi(string args)
        {
            string f = Path.Combine(Environment.SystemDirectory, "nvidia-smi.exe"); if (!File.Exists(f)) return null; using (var p = Process.Start(new ProcessStartInfo(f, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })) { string s = p.StandardOutput.ReadToEnd(); return p.WaitForExit(8000) && p.ExitCode == 0 ? s : null; }
        }
        static int Watts(string what) { string s = Smi("--query-gpu=" + what + " --format=csv,noheader,nounits"); double v; return s != null && double.TryParse(s.Split('\n')[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? (int)Math.Round(v) : -1; }

        static int Get(Guid what, bool pci = false) { try { uint? v = HaloPlans.Sys.Get(HaloPlans.Sys.Active(), pci ? Pci : Cpu, what, !Laptop.OnBattery); return v == null ? -1 : (int)v.Value; } catch (Exception) { return -1; } }
        static ModeState Look() { var l = Bright.Look().Result; return new ModeState { Light = l.Screens > 0 ? l.Percent : -1, Cpu = Get(Max), Least = Get(Least), Awake = Get(Awake), Link = Get(Link, true), Cool = Get(Cool), Watt = Watts("power.limit"), Fan = FanQuiet() }; }
        internal static string Changes(ModeState a, ModeState b)
        {
            var o = new List<string>(); if (a.Light >= 0 && b.Light >= 0 && a.Light != b.Light) o.Add("Brightness " + a.Light + " \u2192 " + b.Light + "%"); if (a.Cpu >= 0 && b.Cpu >= 0 && a.Cpu != b.Cpu) o.Add("Processor limit " + a.Cpu + " \u2192 " + b.Cpu + "%");
            if (a.Least >= 0 && b.Least >= 0 && a.Least != b.Least) o.Add("Slowest speed " + a.Least + " \u2192 " + b.Least + "%"); if (a.Awake >= 0 && b.Awake >= 0 && a.Awake != b.Awake) o.Add(b.Awake == 100 ? "All cores awake" : "Cores may rest"); if (a.Link >= 0 && b.Link >= 0 && a.Link != b.Link) o.Add(b.Link == 0 ? "Graphics link: always full" : "Graphics link: may save power");
            if (a.Watt > 0 && b.Watt > 0 && a.Watt != b.Watt) o.Add("Graphics card limit " + a.Watt + " \u2192 " + b.Watt + " W"); if (a.Fan != null && b.Fan != null && a.Fan != b.Fan) o.Add(b.Fan == true ? "Its fan: quiet" : "Its fan: your own curve"); if (a.Cool >= 0 && b.Cool >= 0 && a.Cool != b.Cool) o.Add(b.Cool == 0 ? "Cooling: slow down first" : "Cooling: fans first");
            return o.Count == 0 ? "" : string.Join("  \u00B7  ", o);
        }
        // The newest wish counts; everything slow runs aside.
        static bool light = true, card = true; public static void Choose(Guid g) { Choose(g, true, true); }
        public static void Choose(Guid g, bool screens, bool graphics)   // the setup lets you leave these two out
        {
            if (App.Preview) return; IdleSaver.Forget(); lock (gate) { light = screens; card = graphics; want = Of(g); if (busy) return; busy = true; }
            Task.Run(delegate { while (true) { int w; lock (gate) { w = want; want = -1; if (w < 0) { busy = false; return; } } try { Go(w); Say(); } catch (Exception e) { Say(); Log.Write("power mode: " + e); Tell("Power mode did not fully change", "Try it once more. What went wrong is in halo.log."); } } });
        }
        static void Go(int w)
        {
            ModeState a = Look(); int was = HaloPlans.Current; Guid g = w == 0 ? SetPages.Saver : w == 2 ? SetPages.Quick : Guid.Empty; string plan = HaloPlans.Use(w); if (plan != null) try { SetPages.Pace(g); } catch (Exception e) { Log.Write("power mode: " + e.Message); }   // without a plan of its own at least Windows' power mode
            if (light && Parts.On("light")) Screens(w, was, a.Light); string sad = card ? Card(w == 0, a) : ""; Thread.Sleep(1700); ModeState b = Look(); string t = Changes(a, b); if (plan == null && was != w) t = (t == "" ? "" : t + "  \u00B7  ") + "Power plan: " + HaloPlans.Names[w]; if (plan != null) t = plan + (t == "" ? "" : "  \u00B7  " + t); if (sad != "") t = sad + (t == "" ? "" : "  \u00B7  " + t);
            Log.Write("power mode " + names[w] + ": " + (t == "" ? "nothing changed" : t)); Tell(plan == null ? names[w] + " is on" : names[w] + " is only partly on", t == "" ? "Everything was already set this way." : t);
        }
        static string Card(bool quiet, ModeState a)
        {
            int full = Watts("power.default_limit"); bool ok = full <= 0 || (quiet ? a.Watt < full : a.Watt == full); if (ok && (a.Fan == null || a.Fan == quiet)) return ""; return Own.Run("power", quiet ? "quiet" : "normal", 40000) ? "" : "The graphics card did not take every change";
        }
        // The card forgets its limit when the PC restarts.
        public static void Begin() { if (App.Preview) return; Task.Run(delegate { try { int own = HaloPlans.Of(HaloPlans.Sys.Active()); if (own >= 0 && !GameBoost.Live) foreach (bool mains in new[] { true, false }) if (HaloPlans.Sys.Mode(mains) != Id(own)) HaloPlans.Sys.Mode(mains, Id(own)); if (HaloPlans.Current == 0 && !IdleSaver.Live) Card(true, Look()); } catch (Exception e) { Log.Write("power mode: " + e.Message); } }); }
        // Everything that shows the power mode draws itself again. On the UI thread.
        public static event Action Changed; internal static void Say() { Application a = Application.Current; if (a != null) a.Dispatcher.BeginInvoke(new Action(delegate { Laptop.Weigh(); Action x = Changed; if (x != null) foreach (Action one in x.GetInvocationList()) try { one(); } catch (Exception e) { Log.Write("power mode: " + e.Message); } })); }
        internal static Guid Id(int mode) { return mode == 0 ? SetPages.Saver : mode == 2 ? SetPages.Quick : Guid.Empty; }
        // First the mode, then the rest: what follows is written into the plan of that mode.
        internal static void Then(int mode, Action next)
        {
            if (App.Preview) { if (next != null) next(); return; } IdleSaver.Forget(); System.Windows.Threading.Dispatcher ui = Application.Current.Dispatcher; Task.Run(delegate { try { int was = HaloPlans.Current; string bad = HaloPlans.Current == mode ? null : HaloPlans.Use(mode); if (bad != null) SetPages.Pace(Id(mode)); if (Parts.On("light")) { Bright.Level l = Bright.Look().Result; Screens(mode, was, l.Screens > 0 ? l.Percent : -1); } } catch (Exception e) { Log.Write("power mode: " + e.Message); } Say(); if (next != null) ui.BeginInvoke(next); });
        }
        static void Tell(string title, string text) { Application.Current.Dispatcher.BeginInvoke(new Action(delegate { Toast.Offer(new List<Note> { new Note { App = "Halo", Title = title, Text = text, At = DateTime.Now, Fresh = true } }); })); }
    }
}

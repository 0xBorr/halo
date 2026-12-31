using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Halo
{
    // One of Halo's own versions of the tools for the inside of Windows. Real: the program of Windows it stands in for.
    public class ToolDef
    {
        public string Id, Name, Sub, Glyph, Words, Real; internal Func<ToolApp> Make;
        internal ToolDef(string id, string name, string sub, string glyph, string words, string real, Func<ToolApp> make) { Id = id; Name = name; Sub = sub; Glyph = glyph; Words = words; Real = real; Make = make; }
    }

    public static class Tools
    {
        public static readonly ToolDef[] All = {
            new ToolDef("registry", "Registry Editor", "The settings behind the settings", "\uE74C", "regedit,registry,register,registereditor,registrierungseditor,editeur du registre", "regedit.exe", () => new RegApp()),
            new ToolDef("devices", "Device Manager", "Every part of this PC and its driver", "\uE772", "devmgmt,device manager,devices,drivers,apparaatbeheer,apparaten,stuurprogramma,geraete-manager,gestionnaire de peripheriques", "devmgmt.msc", () => new DevApp()),
            new ToolDef("sysinfo", "System Information", "Everything about this PC, to read, search and save", "\uE946", "msinfo32,system information,hardware,bios,motherboard,memory,systeemgegevens,moederbord,geheugen,systeminformationen", "msinfo32.exe", () => new InfoApp()),
            new ToolDef("management", "Computer Management", "Services, problems, disks and planned jobs", "\uE912", "compmgmt,computer management,services,event viewer,disk management,task scheduler,computerbeheer,services,logboeken,schijfbeheer,taakplanner", "compmgmt.msc", () => new ManageApp()),
            new ToolDef("sysconfig", "System Configuration", "How this PC starts, and safe mode", "\uE7E8", "msconfig,system configuration,safe mode,boot,systeemconfiguratie,veilige modus,opstarten", "msconfig.exe", () => new ConfigApp()),
            new ToolDef("control", "Control Panel", "Everything of the old control panel, in Halo", "\uE713", "control panel,configuratiescherm,systemsteuerung", "control.exe", () => new ControlApp()) };

        // The names Windows uses, and where they lead: id, or id/part. For Takeover, SetRoute, Run and the search.
        public static readonly Dictionary<string, string> Map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
            { "regedit.exe", "registry" }, { "regedt32.exe", "registry" },
            { "devmgmt.msc", "devices" }, { "hdwwiz.cpl", "devices" },
            { "msinfo32.exe", "sysinfo" }, { "msconfig.exe", "sysconfig" }, { "compmgmt.msc", "management" }, { "services.msc", "management/services" }, { "eventvwr.msc", "management/events" }, { "eventvwr.exe", "management/events" }, { "diskmgmt.msc", "management/disks" }, { "taskschd.msc", "management/tasks" }, { "fsmgmt.msc", "management/shares" }, { "Microsoft.Windows.ControlPanel", "control" } };

        public static ToolDef Find(string id) { return All.FirstOrDefault(x => x.Id == id); }
        // Is this command one of those? "regedit", "C:\Windows\System32\devmgmt.msc", "mmc.exe" with "services.msc", or the way Start writes them. Anything with extra words (a .reg file, another computer) stays with Windows.
        public static bool Route(string target, string args, out string id)
        {
            id = null; string s = (target ?? "").Trim().Trim('"').ToLowerInvariant().Replace('/', '\\'), a = (args ?? "").Trim().ToLowerInvariant();
            if (s.StartsWith("shell:appsfolder\\")) s = s.Substring(17);
            int cut = s.LastIndexOf('\\'); if (cut >= 0) { string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows).ToLowerInvariant(), dir = s.Substring(0, cut).Replace("%windir%", win).Replace("%systemroot%", win); if (dir != win && dir != win + "\\system32" && dir != win + "\\syswow64" && dir != win + "\\sysnative" && dir != "{1ac14e77-02e7-4e5d-b744-2eb1ae5198b7}" && dir != "{f38bf404-1d43-42f2-9305-67de0b28fc23}") return false; s = s.Substring(cut + 1); }
            if (s == "mmc" || s == "mmc.exe") { string f = a.Trim('"'); if (f.EndsWith("\\s")) return false; if (f.EndsWith(" /s")) f = f.Substring(0, f.Length - 3).Trim().Trim('"'); return f.EndsWith(".msc") && f.IndexOf(' ') < 0 && Route(f, "", out id); }
            if (s == "control" || s == "control.exe") { if (a == "") { id = "control"; return true; } if (a != "/name microsoft.devicemanager") return false; id = "devices"; return true; }
            if (a == "/s" && s.EndsWith(".msc")) a = ""; if (a != "") return false; return Map.TryGetValue(s, out id) || s.IndexOf('.') < 0 && Map.TryGetValue(s + ".exe", out id);
        }
        // Opens Halo's version and says so, or does nothing. Respects the switch "Halo's own apps".
        public static bool Take(string target, string args) { string id; return Config.Now.OwnApps && Route(target, args, out id) && Open(id); }

        // ---- opening. id, or id/part: "management/services", "registry/HKEY_CURRENT_USER\Software"
        static readonly Dictionary<string, ToolWindow> open = new Dictionary<string, ToolWindow>(); static readonly Dictionary<IntPtr, string> made = new Dictionary<IntPtr, string>();
        internal static bool Alone;   // this Halo.exe shows nothing but one tool
        public static bool Open(string id)
        {
            id = id ?? ""; int cut = id.IndexOf('/'); string part = cut < 0 ? "" : id.Substring(cut + 1); ToolDef d = Find(cut < 0 ? id : id.Substring(0, cut)); if (d == null) return false; if (App.Preview) return true;
            Dispatcher ui = Application.Current.Dispatcher; if (!ui.CheckAccess()) { ui.BeginInvoke(new Action(delegate { Show(d, part); })); return true; } return Show(d, part);
        }
        static bool Show(ToolDef d, string part)
        {
            try
            {
                if (Flyout.Open != null) Flyout.Open.Shut(); ToolWindow w; if (open.TryGetValue(d.Id, out w)) { if (part != "") w.App.Go(part); w.Front(); return true; }
                w = new ToolWindow(d, d.Make()); ToolWindow me = w; w.Closed += delegate { open.Remove(d.Id); made.Remove(me.H); }; w.Begin(part); open[d.Id] = w; made[w.H] = d.Id; return true;
            }
            catch (Exception e) { Log.Write("tool " + d.Id + ": " + e); return false; }
        }
        // For the bar, the dock and the window list: which tool is this window? null: none.
        public static string IdOf(IntPtr h) { string s; return made.TryGetValue(h, out s) ? s : null; }
        public static string NameOf(IntPtr h) { string s = IdOf(h); return s == null ? null : Find(s).Name; }

        // Windows' own version, on purpose. Does not pass through Halo's own routes.
        internal static void Windows(string id)
        {
            ToolDef d = Find(id); if (d == null || App.Preview) return; Start(d.Real);
        }
        internal static void Start(string file)   // a program that belongs to Windows, by its full path
        {
            if (App.Preview) return; string f = Path.Combine(file == "regedit.exe" ? Environment.GetFolderPath(Environment.SpecialFolder.Windows) : Environment.SystemDirectory, file);
            try { Process.Start(new ProcessStartInfo(f) { UseShellExecute = true }); } catch (Win32Exception e) { if (e.NativeErrorCode != 1223) Log.Write("Windows' own " + file + ": " + e.Message); }
        }
        // To another part of Halo. A tool on its own (as administrator) hands it to the Halo that is running, so nothing else runs with those rights.
        internal static void Settings(string page, string row) { if (App.Preview) return; if (!Alone) { SettingsHub.Open(page, row); return; } Self("--settings " + (row == "Startup apps" ? "apps" : page)); }
        internal static void Folder(string path) { if (App.Preview || string.IsNullOrEmpty(path)) return; if (!Alone) Takeover.OpenFiles(path); else if (path.IndexOf('"') < 0) Self("--files \"" + path.TrimEnd('\\') + (path.Length < 4 ? "\\\\" : "") + "\""); }
        internal static void Goal(string goal) { if (goal.StartsWith("tool:")) { Open(goal.Substring(5)); return; } if (goal.StartsWith("task:")) { if (Alone) Settings("apps", null); else TaskHub.Open(goal.Substring(5)); return; } int i = goal.IndexOf('/'); Settings(i < 0 ? goal : goal.Substring(0, i), i < 0 ? null : goal.Substring(i + 1)); }
        static void Self(string args) { try { Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, args) { UseShellExecute = false }); } catch (Win32Exception e) { Log.Write("hand over: " + e.Message); } }

        // ---- as administrator: Halo.exe --tool <id> [part]. Only this one window, in a program of its own.
        public static bool Admin { get { if (admin == null) admin = Opt.Elevated(); return admin.Value; } } static bool? admin;
        internal static string Pack(string s) { return Convert.ToBase64String(Encoding.UTF8.GetBytes(s ?? "")); }
        internal static string Unpack(string s) { return Encoding.UTF8.GetString(Convert.FromBase64String(s)); }
        // "" it is opening, else why not. Not on the UI thread: Windows asks its question meanwhile.
        internal static string AsAdmin(string id, string part)
        {
            if (App.Preview) return "Not in a preview."; try { using (Process p = Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, "--tool " + id + (string.IsNullOrEmpty(part) ? "" : " " + Pack(part))) { UseShellExecute = true, Verb = "runas" })) return ""; }
            catch (Win32Exception e) { if (e.NativeErrorCode == 1223) return "You said no, so nothing changed."; Log.Write("tool as administrator: " + e.Message); return "Windows did not start it: " + e.Message; }
        }
        // From App.Main, for "--tool". The window is all there is; the program ends with it.
        public static int Run(string[] a)
        {
            ToolDef d = a.Length > 1 ? Find(a[1]) : null; if (d == null || a.Length > 3) return 2; string part = ""; if (a.Length == 3) try { part = Unpack(a[2]); } catch (FormatException) { return 2; }
            Alone = true; Config.Load(); Timeline.DesiredFrameRateProperty.OverrideMetadata(typeof(Timeline), new FrameworkPropertyMetadata(60)); int faults = 0; var app = new Application { ShutdownMode = ShutdownMode.OnLastWindowClose };
            app.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e) { Log.Write("tool " + d.Id + ": " + e.Exception); if (++faults < 20) e.Handled = true; };
            app.Startup += delegate { if (!Show(d, part)) app.Shutdown(1); }; return app.Run();
        }

        // The mark of a tool on a rounded tile, for windows, Start and the search.
        static readonly Dictionary<string, ImageSource> icons = new Dictionary<string, ImageSource>();
        public static ImageSource Icon(string id)
        {
            ImageSource b; if (icons.TryGetValue(id, out b)) return b; ToolDef d = Find(id); if (d == null) return null; const int n = 64; var v = new DrawingVisual();
            using (var c = v.RenderOpen())
            {
                var g = new LinearGradientBrush(Color.FromRgb(72, 80, 108), Color.FromRgb(38, 42, 58), 60); c.DrawRoundedRectangle(g, new Pen(Ui.B(60, 255, 255, 255), 1.5), new Rect(3, 3, n - 6, n - 6), 15, 15);
                var t = new FormattedText(d.Glyph, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(Ui.Icons, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), 31, new SolidColorBrush(Color.FromRgb(214, 226, 255))); c.DrawText(t, new Point((n - t.Width) / 2, (n - t.Height) / 2));
            }
            var r = new RenderTargetBitmap(n, n, 96, 96, PixelFormats.Pbgra32); r.Render(v); Hush.Here(); r.Freeze(); return icons[id] = r;
        }
    }

    // What needs an administrator: "Halo.exe --tool-do <verb> <words>", one thing and then it ends. The verbs are fixed and check their own words; the words travel as base64, so nothing in them can become part of a command.
    static class ToolWork
    {
        public const int Done = 0, Restart = 3010, Refused = 2, Cancelled = 1223, NotFound = 1168, Slow = 1460;
        static readonly Dictionary<string, Func<string[], int>> verbs = new Dictionary<string, Func<string[], int>> {
            { "device-on", a => a.Length == 1 ? DevWork.Switch(a[0], true) : Refused }, { "device-off", a => a.Length == 1 ? DevWork.Switch(a[0], false) : Refused }, { "device-remove", a => a.Length == 1 ? DevWork.Remove(a[0]) : Refused }, { "device-scan", a => a.Length == 0 ? DevWork.Scan() : Refused },
            { "service-start", a => a.Length == 1 ? Services.Start(a[0]) : Refused }, { "service-stop", a => a.Length == 1 && Services.Keep(a[0]) == null ? Services.Stop(a[0]) : Refused }, { "service-again", a => a.Length == 1 && Services.Keep(a[0]) == null ? Services.Again(a[0]) : Refused }, { "service-mode", a => a.Length == 2 && Services.Keep(a[0]) == null ? Services.Mode(a[0], a[1]) : Refused },
            { "task-on", a => a.Length == 1 ? Plans.Switch(a[0], true) : Refused }, { "task-off", a => a.Length == 1 ? Plans.Switch(a[0], false) : Refused }, { "task-run", a => a.Length == 1 ? Plans.Run(a[0]) : Refused },
            { "drive-letter", a => a.Length == 2 ? DiskWork.Letter(a[0], a[1]) : Refused }, { "drive-label", a => a.Length == 2 ? DiskWork.Label(a[0], a[1]) : Refused }, { "boot-safe", a => a.Length == 1 ? BootWork.Safe(a[0]) : Refused }, { "boot-normal", a => a.Length == 0 ? BootWork.Normal() : Refused } };
        internal static IEnumerable<string> Verbs { get { return verbs.Keys; } }

        // Here when this program already has the rights, else in a second Halo after Windows' question. Not on the UI thread.
        public static int Do(string verb, params string[] words)
        {
            if (App.Preview || !verbs.ContainsKey(verb)) return Refused; if (Tools.Admin) return Here(verb, words);
            try
            {
                using (Process p = Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, "--tool-do " + verb + string.Concat(words.Select(w => " " + (w == "" ? "-" : Tools.Pack(w))))) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden }))
                    return p == null ? 1 : p.WaitForExit(120000) ? p.ExitCode : Slow;
            }
            catch (Win32Exception e) { if (e.NativeErrorCode != 1223) Log.Write("tool, " + verb + ": " + e.Message); return e.NativeErrorCode == 0 ? 1 : e.NativeErrorCode; }
        }
        // From App.Main, for "--tool-do".
        public static int Helper(string[] a)
        {
            if (a.Length < 2 || a.Length > 5 || !verbs.ContainsKey(a[1]) || !Tools.Admin) return Refused; string[] w; try { w = a.Skip(2).Select(x => x == "-" ? "" : Tools.Unpack(x)).ToArray(); } catch (FormatException) { return Refused; } return Here(a[1], w);
        }
        static int Here(string verb, string[] w)
        {
            if (w.Any(x => x.Length > 1000 || x.Any(char.IsControl))) return Refused; try { int r = verbs[verb](w); Log.Write("tool: " + verb + (r == 0 ? "" : " ended with " + r)); return r; }
            catch (Win32Exception e) { Log.Write("tool, " + verb + ": " + e.Message); return e.NativeErrorCode == 0 ? 1 : e.NativeErrorCode; } catch (Exception e) { Log.Write("tool, " + verb + ": " + e.Message); int h = System.Runtime.InteropServices.Marshal.GetHRForException(e); return (h & 0x7FFF0000) == 0x70000 ? h & 0xFFFF : 1; }
        }
        // In words. null: it worked.
        public static string Say(int code)
        {
            if (code == Done) return null; if (code == Restart) return "Done. Restart this PC to finish."; if (code == Cancelled) return "You said no, so nothing changed."; if (code == Refused) return "Halo does not do this one, because Windows needs it."; if (code == Slow) return "It takes longer than usual. Look again in a moment."; if (code == NotFound) return "It is no longer there."; if (code == 5) return "Windows keeps this for itself, also for an administrator.";
            if (code == 1) return "Windows did not accept this."; string t = new Win32Exception(code).Message; return "Windows did not accept this: " + t + " (" + code + ")";
        }
        public static bool Good(int code) { return code == Done || code == Restart; }
    }

    // What was changed here, with the value from before, so that it can always go back. Kind is the verb family: service, task, device, letter, label.
    class ToolChange { public string Kind { get; set; } public string Id { get; set; } public string Name { get; set; } public string Before { get; set; } public string After { get; set; } public string When { get; set; } }
    static class ToolPast
    {
        internal static string Dir = Config.Dir; static readonly object gate = new object(); static string At { get { return Path.Combine(Dir, "tools-changes.json"); } }
        public static List<ToolChange> List()
        {
            lock (gate) try { var f = new FileInfo(At); if (!f.Exists || f.Length > 1000000) return new List<ToolChange>(); return (new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<List<ToolChange>>(File.ReadAllText(At)) ?? new List<ToolChange>()).Where(x => x != null && x.Kind != null && x.Id != null && x.Before != null).ToList(); }
                catch (Exception e) { Log.Write("tools, earlier changes: " + e.Message); return new List<ToolChange>(); }
        }
        static void Save(List<ToolChange> l) { string t = At + ".tmp"; File.WriteAllText(t, new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(l)); if (File.Exists(At)) File.Replace(t, At, null); else File.Move(t, At); }
        public static void Note(string kind, string id, string name, string before, string after)
        {
            if (before == after) return; lock (gate) try
                {
                    var l = List(); ToolChange c = l.Find(x => x.Kind == kind && string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase)); if (c == null) l.Add(c = new ToolChange { Kind = kind, Id = id, Before = before }); c.Name = name; c.After = after; c.When = DateTime.Now.ToString("s"); if (string.Equals(c.Before, after, StringComparison.OrdinalIgnoreCase)) l.Remove(c); Save(l);
                }
                catch (Exception e) { Log.Write("tools, remembering a change: " + e.Message); }
        }
        // The words for going back. null: not one that Halo knows.
        internal static string[] Verb(ToolChange c)
        {
            switch (c.Kind)
            {
                case "service": return new[] { "service-mode", c.Id, c.Before };
                case "task": return new[] { c.Before == "on" ? "task-on" : "task-off", c.Id };
                case "device": return new[] { c.Before == "on" ? "device-on" : "device-off", c.Id };
                case "letter": return new[] { "drive-letter", c.Id, c.Before };
                case "label": return new[] { "drive-label", c.Id, c.Before };
            }
            return null;
        }
        // Not on the UI thread.
        public static int Back(ToolChange c) { string[] v = Verb(c); if (v == null) return ToolWork.Refused; int r = ToolWork.Do(v[0], v.Skip(1).ToArray()); if (ToolWork.Good(r)) Note(c.Kind, c.Id, c.Name, c.After, c.Before); return r; }
        // Everything, for when Halo leaves this PC. Call it from a program that has administrator rights, else Windows asks once for every line. Returns what did not go back.
        public static List<ToolChange> BackAll() { var bad = new List<ToolChange>(); foreach (ToolChange c in List()) if (!ToolWork.Good(Back(c))) bad.Add(c); return bad; }
        public static string Text(ToolChange c)
        {
            Func<string, string> m = s => c.Kind == "service" ? Services.Say(s) : c.Kind == "letter" ? s + ":" : c.Kind == "label" ? (s == "" ? "no name" : s) : s == "on" ? "On" : "Off"; return m(c.Before) + "  \u2192  " + m(c.After);
        }
    }
}

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace Halo
{
    class Guard { public string Name = "", File = ""; public bool On, Fresh, Snoozed, Expired; }   // a virus scanner or firewall that told Windows about itself
    class ShieldNow
    {
        public bool Known; public string Mode = "", Engine = "", List = "", SmartApp = ""; public bool? Live, Tamper, Cloud; public int Age = -1; public DateTime? ListWhen, Quick, Full; public double QuickTook = -1, FullTook = -1; public List<Guard> Scanners = new List<Guard>();
        public bool Defends { get { return Known && Live == true && !Mode.StartsWith("Passive", StringComparison.OrdinalIgnoreCase) && !Mode.StartsWith("SxS", StringComparison.OrdinalIgnoreCase); } }
        public List<Guard> Others { get { return Scanners.Where(g => !g.Name.StartsWith("Windows Defender", StringComparison.OrdinalIgnoreCase) && !g.Name.StartsWith("Microsoft Defender", StringComparison.OrdinalIgnoreCase)).ToList(); } }
    }
    class WallNow { public bool Known; public bool[] On = new bool[3]; public int Now; public List<Guard> Others = new List<Guard>(); }   // domain, private, public; Now: which ones are in use, as bits 1, 2, 4
    class WallApp { public string Name = "", File = ""; public int Nets; }
    class DeviceNow { public int Secure = -1, Tpm = -1, Memory = -1, MemoryWish = -1, Lsa = -1, Locked = -1; }   // -1 unknown, 0 off or missing, 1 on; Tpm 12 or 20
    class ThreatPast { public string Name = "", Where = ""; public DateTime? When; public bool Solved; public int Weight; }

    // What Windows Security knows. Everything here only reads, except scanning, new virus lists and the list of exclusions. Halo has no way to switch protection off, on purpose.
    static class Shield
    {
        const string Space = "root\\Microsoft\\Windows\\Defender";
        public static Func<ShieldNow> Virus = ReadVirus; public static Func<WallNow> Wall = ReadWall; public static Func<List<WallApp>> Allowed = ReadAllowed; public static Func<DeviceNow> Device = ReadDevice; public static Func<List<ThreatPast>> Past = ReadPast; public static ShieldNow Last;

        // ---- virus scanners. productState: 0x1000 watching, 0x2000 paused, 0x3000 out of date subscription; 0x10 old lists
        internal static Guard State(string name, string file, long state) { int run = (int)(state & 0xF000); return new Guard { Name = name, File = file, On = run == 0x1000, Snoozed = run == 0x2000, Expired = run == 0x3000, Fresh = (state & 0xF0) == 0 }; }
        static List<Guard> Center(string kind) { return Wmi.Try("root\\SecurityCenter2", "SELECT * FROM " + kind, 6000).Select(r => State(r.Text("displayName"), r.Text("pathToSignedProductExe"), r.Num("productState", 0))).Where(g => g.Name != "").GroupBy(g => g.Name).Select(g => g.OrderByDescending(x => x.On).First()).ToList(); }
        static double Took(DateTime? a, DateTime? b) { return a == null || b == null || b < a ? -1 : (b.Value - a.Value).TotalSeconds; }
        internal static ShieldNow Of(Wmi.Row r)
        {
            DateTime? qs = r.When("QuickScanStartTime"), qe = r.When("QuickScanEndTime"), fs = r.When("FullScanStartTime"), fe = r.When("FullScanEndTime"); long age = r.Num("AntivirusSignatureAge");
            return new ShieldNow { Known = true, Mode = r.Text("AMRunningMode"), Live = r.Yes("RealTimeProtectionEnabled"), Tamper = r.Yes("IsTamperProtected"), Engine = r.Text("AMProductVersion"), List = r.Text("AntivirusSignatureVersion"), ListWhen = r.When("AntivirusSignatureLastUpdated"), Age = age > 60000 ? -1 : (int)age, Quick = qe, Full = fe, QuickTook = Took(qs, qe), FullTook = Took(fs, fe), SmartApp = r.Text("SmartAppControlState") };   // 65535 days and more: never
        }
        static ShieldNow ReadVirus()
        {
            var center = Task.Run(() => Center("AntiVirusProduct")); ShieldNow o; try { var l = Wmi.Read(Space, "SELECT * FROM MSFT_MpComputerStatus", 9000); o = l.Count == 0 ? new ShieldNow() : Of(l[0]); } catch (Exception e) { Log.Write("defender: " + e.Message); o = new ShieldNow(); }   // another scanner may have switched the whole service off
            o.Scanners = center.Result; return Last = o;
        }

        // ---- firewall
        static WallNow ReadWall()
        {
            var o = new WallNow { Others = Center("FirewallProduct") }; object p = Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2")); try { o.Now = Convert.ToInt32(Com.Get(p, "CurrentProfileTypes")); for (int i = 0; i < 3; i++) o.On[i] = Convert.ToBoolean(Com.Get(p, "FirewallEnabled", 1 << i)); o.Known = true; return o; } finally { Marshal.ReleaseComObject(p); }
        }
        // Rules that let something in, one line per app. Windows has hundreds; most belong to parts of Windows and share a group name.
        static List<WallApp> ReadAllowed()
        {
            var d = new Dictionary<string, WallApp>(StringComparer.CurrentCultureIgnoreCase); object p = Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2")); try
            {
                foreach (dynamic r in (System.Collections.IEnumerable)Com.Get(p, "Rules"))
                {
                    if (!(bool)r.Enabled || (int)r.Direction != 1 || (int)r.Action != 1) continue; int nets = (int)r.Profiles & 7; string name = Com.Words(r.Name as string, ""), grp = Com.Words(r.Grouping as string, ""), file = r.ApplicationName as string ?? ""; if (file.Equals("System", StringComparison.OrdinalIgnoreCase) || file.IndexOf("svchost", StringComparison.OrdinalIgnoreCase) >= 0) file = "";
                    string key = grp != "" ? grp : name; if (key == "") continue; WallApp a; if (!d.TryGetValue(key, out a)) d[key] = a = new WallApp { Name = key }; a.Nets |= nets; if (a.File == "") a.File = Environment.ExpandEnvironmentVariables(file);
                }
            }
            finally { Marshal.ReleaseComObject(p); }
            return d.Values.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        internal static string Nets(int n) { n &= 7; return n == 7 ? "On every network" : n == 0 ? "On no network" : "On " + string.Join(" and ", new[] { (n & 2) != 0 ? "private" : null, (n & 4) != 0 ? "public" : null, (n & 1) != 0 ? "work" : null }.Where(x => x != null)) + " networks"; }

        // ---- the PC itself
        [StructLayout(LayoutKind.Sequential)] struct TPM { public uint Struct, Version, Interface, Revision; }
        [DllImport("tbs.dll")] static extern uint Tbsi_GetDeviceInfo(uint size, out TPM t);
        static int Word(string key, string name) { object v = SetSystem.Now.Get(key, name); return v is int ? (int)v : -1; }
        static DeviceNow ReadDevice()
        {
            var o = new DeviceNow { Secure = Word("HKLM\\SYSTEM\\CurrentControlSet\\Control\\SecureBoot\\State", "UEFISecureBootEnabled"), MemoryWish = Word("HKLM\\SYSTEM\\CurrentControlSet\\Control\\DeviceGuard\\Scenarios\\HypervisorEnforcedCodeIntegrity", "Enabled"), Lsa = Math.Min(1, Word("HKLM\\SYSTEM\\CurrentControlSet\\Control\\Lsa", "RunAsPPL")) };
            try { TPM t; uint r = Tbsi_GetDeviceInfo(16, out t); o.Tpm = r == 0 ? t.Version == 2 ? 20 : t.Version == 1 ? 12 : -1 : r == 0x8028400F ? 0 : -1; } catch (Exception e) { Log.Write("tpm: " + e.Message); }
            var g = Wmi.Try("root\\Microsoft\\Windows\\DeviceGuard", "SELECT * FROM Win32_DeviceGuard", 6000); if (g.Count > 0) o.Memory = g[0].List("SecurityServicesRunning").Contains("2") ? 1 : 0;
            try   // 1 on, 2 off, 3 to 5 busy, 6 locked
            { object v = Wmi.Within<object>(() => { dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); return (object)sh.NameSpace(Path.GetPathRoot(Environment.SystemDirectory)).Self.ExtendedProperty("System.Volume.BitLockerProtection"); }, 5000); int n = v == null ? -1 : Convert.ToInt32(v); o.Locked = n == 1 || n == 3 || n == 6 ? 1 : n == 2 || n == 4 || n == 5 ? 0 : -1; }
            catch (Exception e) { Log.Write("encryption: " + e.Message); }
            return o;
        }

        // ---- what was found before
        internal static List<ThreatPast> Join(List<Wmi.Row> seen, List<Wmi.Row> known)
        {
            var l = new List<ThreatPast>(); foreach (Wmi.Row r in seen)
            {
                Wmi.Row k = known.FirstOrDefault(x => x.Text("ThreatID") == r.Text("ThreatID")); string where = r.List("Resources").FirstOrDefault() ?? ""; int c = where.IndexOf(":_"); if (c > 0 && c < 20) where = where.Substring(c + 2);   // "file:_C:\..."
                l.Add(new ThreatPast { Name = k == null || k.Text("ThreatName") == "" ? "Threat " + r.Text("ThreatID") : k.Text("ThreatName"), Where = where, When = r.When("InitialDetectionTime"), Solved = r.Yes("ActionSuccess") == true && (k == null || k.Yes("IsActive") != true), Weight = k == null ? 0 : (int)k.Num("SeverityID", 0) });
            }
            return l.OrderByDescending(x => x.When ?? DateTime.MinValue).ToList();
        }
        static List<ThreatPast> ReadPast() { return Join(Wmi.Read(Space, "SELECT * FROM MSFT_MpThreatDetection", 9000), Wmi.Try(Space, "SELECT * FROM MSFT_MpThreat", 9000)); }

        // ---- Defender's own program
        static string Program()
        {
            var l = new List<string>(); object home = SetSystem.Now.Get("HKLM\\SOFTWARE\\Microsoft\\Windows Defender", "InstallLocation"); if (home is string) l.Add((string)home); Version v = null;
            try { l.AddRange(Directory.GetDirectories(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Microsoft\\Windows Defender\\Platform")).OrderByDescending(d => Version.TryParse(Path.GetFileName(d).Replace('-', '.'), out v) ? v : new Version(0, 0))); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            l.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Windows Defender")); return l.Select(d => Path.Combine(d, "MpCmdRun.exe")).FirstOrDefault(File.Exists);
        }
        internal static string Quoted(string path) { return "\"" + path + (path.EndsWith("\\") ? "\\" : "") + "\""; }   // a \ before the closing quote would swallow it
        internal static string ScanArgs(int kind, string path) { return "-Scan -ScanType " + kind + (kind == 3 ? " -File " + Quoted(path) : ""); }
        public static int Run(string args, int ms) { string exe = Program(), said; if (exe == null) throw new FileNotFoundException("Microsoft Defender is not on this PC"); int r = PageAdmin.Tool(exe, args, ms, null, out said); if (r != 0) Log.Write("defender " + args.Split(' ')[0] + ": " + r); return r; }

        // ---- the helper with administrator rights
        internal static Dictionary<string, object> AdminLook()   // Windows shows exclusions and the whole history only to an administrator
        {
            var p = Wmi.Read(Space, "SELECT * FROM MSFT_MpPreference", 15000); var o = new Dictionary<string, object>(); if (p.Count > 0) { o["path"] = p[0].List("ExclusionPath"); o["process"] = p[0].List("ExclusionProcess"); o["extension"] = p[0].List("ExclusionExtension"); }
            o["past"] = ReadPast().Take(60).Select(x => new Dictionary<string, object> { { "name", x.Name }, { "where", x.Where }, { "when", x.When == null ? "" : x.When.Value.ToString("o") }, { "solved", x.Solved } }).ToList(); return o;
        }
        static readonly string[] kinds = { "path", "process", "extension" }, names = { "ExclusionPath", "ExclusionProcess", "ExclusionExtension" };
        // Why this may not be skipped, or null. Whole drives, Windows, program folders, download and temporary folders are where viruses arrive.
        internal static string TooWide(string kind, string what)
        {
            what = (what ?? "").Trim(); if (what == "" || what.Length > 400 || what.IndexOfAny(new[] { '*', '?', '"', '<', '>', '|' }) >= 0 || what.Any(char.IsControl)) return "Type one exact name, without signs such as * and ?.";
            if (kind == "extension") { string e = what.TrimStart('.').ToLowerInvariant(); return !Regex.IsMatch(e, "^[a-z0-9_]{1,12}\\z") ? "Type only the letters after the dot, such as log." : Regex.IsMatch(e, "^(exe|dll|sys|com|scr|bat|cmd|ps1|psm1|vbs|vbe|js|jse|wsf|hta|msi|msp|lnk|jar|docm|xlsm|pptm|zip|rar|7z|iso|img|cpl|reg|url|inf|pif)\\z") ? "Viruses use this kind of file, so Halo does not skip all of them. Skip one folder instead." : null; }
            if (kind == "process" && what.IndexOf('\\') < 0) return "Choose the program itself, not only its name: a virus could use the same name.";
            string f; try { f = Path.GetFullPath(what).TrimEnd('\\'); } catch (Exception) { return "That is not a folder or file."; } if (!Regex.IsMatch(f, "^[A-Za-z]:\\\\.") || !f.Equals(what.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return f.Length < 4 ? "A whole drive cannot be skipped." : "Choose a folder or file on this PC.";
            var no = new List<string>(); Action<string, bool> add = (d, inside) => { if (!string.IsNullOrEmpty(d)) no.Add((inside ? "+" : "=") + d.TrimEnd('\\')); }; add(Environment.GetFolderPath(Environment.SpecialFolder.Windows), true); add(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), false); add(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), false); add(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), false);
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); add(Path.GetDirectoryName(home ?? "") ?? "", false);
            foreach (string x in no) { string d = x.Substring(1); if (f.Equals(d, StringComparison.OrdinalIgnoreCase) || x[0] == '+' && f.StartsWith(d + "\\", StringComparison.OrdinalIgnoreCase)) return "This folder is too important to skip."; }
            if (Regex.IsMatch(f, "^[A-Za-z]:\\\\Users\\\\[^\\\\]+(\\\\(Downloads|Desktop|Documents|AppData(\\\\(Local|Roaming|LocalLow)(\\\\(Temp|Packages|Programs|Microsoft))?)?))?\\z", RegexOptions.IgnoreCase)) return "New files arrive here, so this folder has to stay checked. Choose one folder inside it.";
            return kind == "process" && !f.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? "Choose a program (.exe)." : null;
        }
        internal static Dictionary<string, object> AdminSkip(Dictionary<string, object> d)
        {
            string kind = PageAdmin.Text(d, "kind"), what = PageAdmin.Text(d, "what").Trim(); bool add = PageAdmin.Yes(d, "add"); int i = Array.IndexOf(kinds, kind); if (i < 0 || what == "") throw new AdminNo("Halo does not know this kind."); if (add) { string no = TooWide(kind, what); if (no != null) throw new AdminNo(no); }
            Func<List<string>> now = () => { var l = Wmi.Read(Space, "SELECT * FROM MSFT_MpPreference", 15000); return l.Count == 0 ? new List<string>() : l[0].List(names[i]); }; if (!add && !now().Contains(what, StringComparer.OrdinalIgnoreCase)) return AdminLook();
            Wmi.Within(() => { dynamic w = Wmi.Open(Space), c = w.Get("MSFT_MpPreference"); string verb = add ? "Add" : "Remove"; dynamic a = c.Methods_.Item(verb).InParameters.SpawnInstance_(); a.Properties_.Item(names[i]).Value = new object[] { what }; c.ExecMethod_(verb, a); return 0; }, 30000);
            for (int n = 0; n < 10; n++) { if (now().Contains(what, StringComparer.OrdinalIgnoreCase) == add) return AdminLook(); System.Threading.Thread.Sleep(300); } throw new AdminNo("Windows did not take this over. On a PC of a school or company this can be locked.");
        }
    }

    // One scan at a time. It goes on when the page is closed, and the page finds it again.
    static class ShieldScan
    {
        public static bool Busy; public static int Kind; public static string Said = ""; public static double Usual; static Stopwatch clock = new Stopwatch(); static bool stopped; public static event Action Changed;
        static readonly string[] names = { "", "Quick scan", "Full scan", "Scan of your folder" }; public static string Name { get { return names[Kind]; } } public static double Seconds { get { return clock.Elapsed.TotalSeconds; } }
        // Defender does not tell how far it is. What the last one took says something; without that there is no number.
        internal static int Percent(double seconds, double usual) { return usual < 5 ? -1 : (int)Math.Min(95, 100 * seconds / usual); }
        internal static string Long(double s) { return s < 60 ? "less than a minute" : s < 5400 ? Math.Round(s / 60) + (Math.Round(s / 60) == 1 ? " minute" : " minutes") : (s / 3600).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " hours"; }
        static void Tell() { Action a = Changed; if (a != null) a(); }
        public static void Start(int kind, string path, double usual)
        {
            if (App.Preview || Busy) return; Busy = true; Kind = kind; Said = ""; Usual = usual; stopped = false; clock.Restart(); Tell();
            Task.Factory.StartNew(() => { try { int r = Shield.Run(Shield.ScanArgs(kind, path), 24 * 3600 * 1000); Said = stopped ? "Stopped" : r == 0 ? "Done after " + Long(Seconds) + ". Nothing needs your attention." : "Finished, but something needs a look. See the history below or open Windows Security."; } catch (Exception e) { Log.Write("scan: " + e.Message); Said = "The scan did not start. Another virus scanner may be in charge."; } clock.Stop(); Busy = false; Tell(); }, TaskCreationOptions.LongRunning);
        }
        public static void Stop() { if (!Busy) return; stopped = true; Task.Run(() => { try { Shield.Run("-Scan -Cancel", 60000); } catch (Exception e) { Log.Write("scan, stop: " + e.Message); } }); }
    }
}

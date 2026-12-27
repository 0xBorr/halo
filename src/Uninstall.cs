using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Threading;
using Microsoft.Win32;
using Windows.ApplicationModel;
using Windows.Management.Deployment;

namespace Halo
{
    // One program on this PC, from the desktop kind or from the Store.
    class Prog
    {
        public string Name = "", Maker = "", Version = "", Icon = "", Location = "", Command = "", Quiet = "", Key = "", Hive = "", Full = "", Family = ""; public long Kb; public bool Msi, Store; public DateTime? Used;
        public string Kept;    // why Halo does not remove it; null = it may go
        public string Clean { get { return Uninst.Bare(Name); } }
        public string Id { get { return Store ? Family : Hive + "\\" + Key; } }
    }
    // How a program is removed.
    class Plan { public string File = "", Args = "", Trouble; public bool Quiet, Admin; }

    static class Uninst
    {
        const string U = "Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall";
        // ---------------------------------------------------------------- reading
        public static Func<List<Prog>> All = Read;
        static List<Prog> Read()
        {
            if (App.Preview) return SetData.Apps().Select(a => new Prog { Name = a.Name, Maker = a.Maker, Kb = a.Kb, Command = a.Command, Hive = "TEST", Key = a.Name }).Concat(SetMore.Store().Select(s => new Prog { Name = s.Name, Maker = s.Maker, Full = s.Full, Family = s.Family == "" ? s.Name : s.Family, Store = true })).ToList();   // pictures never look at the real PC
            var l = Desktop(); try { l.AddRange(FromStore()); } catch (Exception e) { Log.Write("store apps: " + e.Message); } var used = Usage.Read(); foreach (Prog p in l) p.Used = Usage.Of(p, used); return l;
        }
        static RegistryKey Root(string hive) { return RegistryKey.OpenBaseKey(hive == "HKCU" ? RegistryHive.CurrentUser : RegistryHive.LocalMachine, hive == "HKLM32" ? RegistryView.Registry32 : RegistryView.Registry64); }
        internal static List<Prog> Desktop()
        {
            var l = new List<Prog>(); foreach (string hive in new[] { "HKLM64", "HKLM32", "HKCU" }) using (var root = Root(hive)) using (var k = root.OpenSubKey(U)) if (k != null) foreach (string n in k.GetSubKeyNames()) try
                                {
                                    using (var a = k.OpenSubKey(n))
                                    {
                                        if (a == null) continue; Func<string, string> s = v => (a.GetValue(v) as string ?? "").Trim(); Func<string, long> num = v => { object o = a.GetValue(v); return o is int ? (uint)(int)o : 0; };
                                        var p = new Prog { Name = s("DisplayName"), Maker = s("Publisher"), Version = s("DisplayVersion"), Location = PathGuard.Tidy(s("InstallLocation")) ?? "", Command = s("UninstallString"), Quiet = s("QuietUninstallString"), Key = n, Hive = hive, Kb = num("EstimatedSize"), Msi = num("WindowsInstaller") == 1, Icon = IconFile(s("DisplayIcon")) };
                                        if (p.Name == "" || p.Command == "" && !p.Msi || num("SystemComponent") == 1 || a.GetValue("ParentKeyName") != null) continue; string rel = s("ReleaseType"); if (rel.Contains("Update") || rel == "Hotfix" || l.Exists(x => x.Name == p.Name && x.Version == p.Version)) continue;
                                        if (p.Location == "") p.Location = Guess(p); p.Kept = num("NoRemove") == 1 ? "Windows does not allow removing it" : Keep(p); l.Add(p);
                                    }
                                }
                                catch (System.Security.SecurityException) { }
            return l;
        }
        static string IconFile(string s) { s = Environment.ExpandEnvironmentVariables(s).Trim().Trim('"'); int c = s.LastIndexOf(','); if (c > 2) s = s.Substring(0, c).Trim().Trim('"'); return s; }
        // Many programs do not say where they live: the folder of their own uninstaller, when it lies in one of the usual places.
        static string Guess(Prog p)
        {
            foreach (string cmd in new[] { p.Quiet, p.Command }) { string f, a; SetApp.Split(Environment.ExpandEnvironmentVariables(cmd), File.Exists, out f, out a); f = PathGuard.Tidy(f); if (f == null || !Regex.IsMatch(Fp.Name(f), "unin|remove|update\\.exe", RegexOptions.IgnoreCase)) continue; string d = Fp.Parent(f); if (d != null && PathGuard.Real.Why(d, null) == null) return d; } return "";
        }
        internal static List<Prog> FromStore()
        {
            var l = new List<Prog>(); foreach (Package p in new PackageManager().FindPackagesForUserWithPackageTypes("", PackageTypes.Main)) try
                {
                    if (p.IsFramework || p.IsResourcePackage || p.SignatureKind == PackageSignatureKind.System) continue; var x = new Prog { Store = true, Full = p.Id.FullName, Family = p.Id.FamilyName, Hive = "STORE" }; AppItem a = SetStore.Entry(x.Family);
                    x.Name = a != null ? a.Name : p.DisplayName ?? ""; if (x.Name == "" || x.Name.StartsWith("ms-resource")) x.Name = ""; try { x.Maker = p.PublisherDisplayName ?? ""; if (x.Maker.StartsWith("ms-resource")) x.Maker = ""; } catch (Exception) { }
                    if (a != null) x.Icon = "shell:AppsFolder\\" + a.Id; else if (x.Name == "") continue; x.Kept = KeepStore(p.Id.Name); if (a == null && x.Kept == null) x.Kept = "A part without a window; other apps may need it"; l.Add(x);
                }
                catch (Exception e) { Log.Write("store app: " + e.GetType().Name); }
            return l;
        }
        // Store apps do not say how big they are, so they are measured afterwards.
        public static void Measure(List<Prog> l, Func<bool> stop)
        {
            if (App.Preview) return; var by = l.Where(p => p.Store && p.Kb == 0).ToDictionary(p => p.Full, p => p, StringComparer.OrdinalIgnoreCase); if (by.Count == 0) return;
            foreach (Package k in new PackageManager().FindPackagesForUserWithPackageTypes("", PackageTypes.Main)) { if (stop()) return; Prog p; try { if (!by.TryGetValue(k.Id.FullName, out p)) continue; p.Kb = CleanDisk.Size(k.InstalledLocation.Path, stop).Bytes / 1024; } catch (Exception) { } }
        }

        // ---------------------------------------------------------------- what stays
        static bool Is(string s, string pattern) { return Regex.IsMatch(s, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant); }
        public static string Keep(Prog p)
        {
            string n = p.Name.Trim(); if (p.Location != "" && (Fp.Under(p.Location, Fp.Trim(Config.Dir)) || Fp.Under(Fp.Trim(Config.Dir), p.Location)) || n == "Halo" && (p.Maker == "" || p.Maker == "Halo")) return "This is Halo itself";
            if (Is(n, "Visual C\\+\\+.*(Redistributable|Runtime)|Microsoft \\.NET|Microsoft Windows Desktop Runtime|Windows Desktop Runtime|ASP\\.NET Core|\\.NET (Core|Framework|Runtime|Host)|WebView2|DirectX|XNA Framework|\\bOpenAL\\b|Vulkan (Run ?Time|Runtime)|Windows App Runtime|Microsoft GameInput|PhysX")) return "Other programs need this part";
            if (Is(n, "\\b(drivers?|stuurprogramma'?s?|treiber|pilote|chipset)\\b") && !Is(n, "driver[ -]?(booster|easy|updater|update|genius|support|max|fix|hub|reviver)")) return "A driver: your hardware needs it"; if (Is(n, "Apple Mobile Device Support|Intel\\(R\\) (Management|Serial|Rapid)|AMD Software|Realtek")) return "Your hardware needs it";
            if (Is(n, "^(Security |Hotfix |Update )?(Update|Hotfix) for (Microsoft )?Windows|Update Health Tools|Microsoft Edge Update")) return "A part of Windows"; if (n == "Microsoft Edge") return "See the From Windows tab"; if (n == "Microsoft OneDrive") return "See the From Windows tab"; return null;
        }
        public static string KeepStore(string name)
        {
            if (name == "Microsoft.WindowsStore" || name == "Microsoft.StorePurchaseApp" || name == "Microsoft.DesktopAppInstaller" || name == "Microsoft.Winget.Source") return "Needed to put apps back"; if (name == "Microsoft.SecHealthUI") return "Protects this PC";
            if (Is(name, "^Microsoft\\.(NET\\.|VCLibs|UI\\.Xaml|WindowsAppRuntime|Services\\.Store|DirectX|WinAppRuntime|WidgetsPlatformRuntime|LanguageExperiencePack|ApplicationCompatibilityEnhancements|OneDriveSync|Xbox\\.TCUI|XboxIdentityProvider|GamingServices|Office\\.ActionsServer|OfficePushNotificationUtility)")) return "Other apps need this part"; if (Is(name, "^Microsoft\\..*(Extensions?|VideoExtension)$")) return "Needed to show some films and pictures";
            if (Is(name, "NVIDIAControlPanel|RealtekAudioControl|AMDRadeonSoftware|IntelGraphicsExperience|DolbyLaboratories")) return "Your hardware needs it"; if (Is(name, "^Microsoft\\.MicrosoftEdge")) return "See the From Windows tab"; return null;
        }

        // ---------------------------------------------------------------- how it goes
        const string Guid_ = "\\{[0-9A-Fa-f]{8}(-[0-9A-Fa-f]{4}){3}-[0-9A-Fa-f]{12}\\}";
        public static Plan How(Prog p, Func<string, bool> exists)
        {
            string sys = Environment.SystemDirectory; bool all = p.Hive != "HKCU"; Match g = Regex.Match(p.Key, "^" + Guid_ + "$"); string cmd = Environment.ExpandEnvironmentVariables(p.Command), quiet = Environment.ExpandEnvironmentVariables(p.Quiet);
            Match m = Regex.Match(cmd, "^\\s*\"?([^\"]*\\\\)?msiexec(\\.exe)?\"?\\s.*?(" + Guid_ + ")", RegexOptions.IgnoreCase); string msi = p.Msi && g.Success ? g.Value : m.Success ? m.Groups[3].Value : null;
            if (msi != null) return new Plan { File = Path.Combine(sys, "msiexec.exe"), Args = "/X" + msi + " /qn /norestart", Quiet = true, Admin = all };
            foreach (string s in new[] { quiet, cmd })
            {
                if (s.Trim() == "") continue; string f, a; SetApp.Split(s, exists, out f, out a); f = f.Trim().Replace('/', '\\'); string bare = f.ToLowerInvariant(); bool q = ReferenceEquals(s, quiet);
                if (bare == "rundll32" || bare == "rundll32.exe") f = Path.Combine(sys, "rundll32.exe"); if (PathGuard.Tidy(f) == null || !f.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && !f.EndsWith(".msi", StringComparison.OrdinalIgnoreCase) || !exists(f)) continue;
                return new Plan { File = f, Args = a, Quiet = q, Admin = q && all };   // one that asks nothing also shows no error, so it gets its permission first
            }
            return new Plan { Trouble = "Its own uninstaller is missing. Install it again and then remove it, or look for it in Windows." };
        }
        static bool There(Prog p)
        {
            if (p.Store) return new PackageManager().FindPackagesForUser("", p.Family).Any(); using (var r = Root(p.Hive)) using (var k = r.OpenSubKey(U + "\\" + p.Key)) return k != null && (p.Msi || (k.GetValue("UninstallString") as string ?? "") != "");
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct ONE { public int Size, Usage, Pid; public IntPtr Heap; public int Module, Threads, Parent, Pri, Flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Exe; }
        [DllImport("kernel32.dll")] static extern IntPtr CreateToolhelp32Snapshot(int f, int p); [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32FirstW")] static extern bool First(IntPtr h, ref ONE e); [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32NextW")] static extern bool Next(IntPtr h, ref ONE e);
        // Uninstallers often hand over to a copy of themselves; that whole family is followed.
        static bool Busy(HashSet<int> family)
        {
            IntPtr h = CreateToolhelp32Snapshot(2, 0); if (h == new IntPtr(-1)) return false; var live = new List<ONE>(); try { var e = new ONE { Size = Marshal.SizeOf(typeof(ONE)) }; for (bool ok = First(h, ref e); ok; ok = Next(h, ref e)) live.Add(e); } finally { CloseHandle(h); }
            for (bool more = true; more;) { more = false; foreach (ONE e in live) if (family.Contains(e.Parent) && family.Add(e.Pid)) more = true; } return live.Any(e => family.Contains(e.Pid));
        }
        // Not on the UI thread. null: it is gone. skip: the user does not want to wait any longer.
        public static string Remove(Prog p, Func<bool> skip)
        {
            if (App.Preview) throw new InvalidOperationException("a preview never removes anything"); if (p.Kept != null) return p.Kept; Log.Write("uninstall: " + p.Name);
            if (p.Store) { string why = SetSystem.Now.Unstore(p.Full); return There(p) ? why ?? "Windows did not remove it" : null; }
            if (!There(p)) return null; Plan w = How(p, File.Exists); if (w.Trouble != null) return w.Trouble; int code = 0; var family = new HashSet<int>();
            try
            {
                using (var r = Process.Start(new ProcessStartInfo(w.File, w.Args) { UseShellExecute = true, Verb = w.Admin ? "runas" : "", WorkingDirectory = Path.GetDirectoryName(w.File), WindowStyle = w.Quiet ? ProcessWindowStyle.Hidden : ProcessWindowStyle.Normal }))
                    if (r != null) { try { family.Add(r.Id); } catch (Exception) { } while (!r.WaitForExit(400)) { Busy(family); if (skip()) return There(p) ? "Not waited for. It may still be busy." : null; } try { code = r.ExitCode; } catch (Exception) { } }
            }
            catch (Win32Exception e) { if (e.NativeErrorCode == 1223) return "You said no to the question of Windows"; Log.Write("uninstall " + p.Name + ": " + e.Message); return "Its uninstaller did not start"; }
            if (code == 1602) return "It was cancelled"; if (code == 1618) return "Windows is busy with another installation. Try again in a moment.";
            string file = Fp.Name(w.File).ToLowerInvariant(); bool shop = w.Args.IndexOf("steam://", StringComparison.OrdinalIgnoreCase) >= 0 || !w.Quiet && (file.StartsWith("blizzard") || file.StartsWith("riotclient")); int calm = shop ? 180 : w.Quiet ? 12 : 5, still = 0;
            while (There(p)) { if (skip()) return "Not waited for. It may still be busy."; Thread.Sleep(1000); still = Busy(family) ? 0 : still + 1; if (still >= calm) return code == 3010 || code == 1641 ? "It goes completely when you restart the PC" : shop ? "Its launcher has not removed it yet" : "It is still here. Its uninstaller stopped" + (code == 0 ? "." : " with number " + code + "."); }
            Thread.Sleep(1200); return null;   // the last files are often cleared just after the entry
        }

        // ---------------------------------------------------------------- the app behind a tile in Start
        // target: the program that the shortcut starts, or null.
        public static Prog Match(string id, string name, string target, List<Prog> l)
        {
            id = id ?? ""; int bang = id.IndexOf('!'); if (bang > 0) { string fam = id.Substring(0, bang); return l.Find(p => p.Store && p.Family.Equals(fam, StringComparison.OrdinalIgnoreCase)); }
            if (id.StartsWith("steam://rungameid/", StringComparison.OrdinalIgnoreCase)) return l.Find(p => p.Key.Equals("Steam App " + id.Substring(18), StringComparison.OrdinalIgnoreCase));
            var desk = l.Where(p => !p.Store).ToList(); string n = StartFind.Fold(Bare(name)); if (n == "") return null; Prog hit = desk.Find(p => StartFind.Fold(p.Name) == StartFind.Fold(name)) ?? One(desk.Where(p => StartFind.Fold(p.Clean) == n)); if (hit != null) return hit; string t = PathGuard.Tidy(target); if (t == null) return null;
            hit = One(desk.Where(p => PathGuard.Tidy(p.Icon) != null && Fp.Same(PathGuard.Tidy(p.Icon), t))); if (hit != null) return hit; return One(desk.Where(p => p.Location != "" && Fp.Under(t, p.Location)).OrderByDescending(p => p.Location.Length).GroupBy(p => p.Location.Length).Take(1).SelectMany(g => g));
        }
        static Prog One(IEnumerable<Prog> l) { var two = l.Take(2).ToList(); return two.Count == 1 ? two[0] : null; }
        // On a thread of its own: the shell wants that.
        public static string Target(string id)
        {
            string r = null; if (App.Preview || string.IsNullOrEmpty(id)) return null; var t = new Thread(delegate() { try { dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); dynamic i = sh.NameSpace("shell:AppsFolder").ParseName(id); if (i != null) r = i.ExtendedProperty("System.Link.TargetParsingPath") as string; } catch (Exception e) { Log.Write("uninstall, target: " + e.Message); } }) { IsBackground = true }; t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(5000); return r;
        }
        internal static AppItem Want;   // chosen in Start; the page asks about it as soon as it is there
        public static bool Offers(AppItem a) { return a != null && !FilmWeb.Is(a.Id) && a.Id != "Microsoft.Windows.Explorer" && !a.Id.StartsWith("windows.immersivecontrolpanel", StringComparison.OrdinalIgnoreCase) && !a.Id.StartsWith("Microsoft.WindowsStore_", StringComparison.OrdinalIgnoreCase); }
        public static void Show(AppItem a) { Want = a; SettingsHub.Open("apps", AppPages.Top); AppPages.Ask(); }

        // "Example Studio 2026.1 (64-bit)" -> "Example Studio"
        public static string Bare(string name)
        {
            string s = Regex.Replace(name ?? "", "\\(.*?\\)|\\[.*?\\]", " "); s = Regex.Replace(s, "\\b(x64|x86|64-?bit|32-?bit|version|versie|user|machine)\\b", " ", RegexOptions.IgnoreCase); s = Regex.Replace(s, "\\s+[-\u2013]?\\s*v?\\d+(\\.\\d+)+\\S*", " ", RegexOptions.IgnoreCase); s = Regex.Replace(s, "[\u2122\u00AE\u00A9]", ""); return Regex.Replace(s, "\\s+", " ").Trim(' ', '-', '.');
        }
    }

    // When Windows last saw a program being started. It keeps this for Start and Explorer; the names are written with every letter thirteen places further.
    static class Usage
    {
        static readonly string[] Known = { "{6D809377-6AF0-444B-8957-A3773F02200E}", "%ProgramW6432%", "{7C5A40EF-A0FB-4BFC-874A-C0F2E0B9FA8E}", "%ProgramFiles(x86)%", "{F38BF404-1D43-42F2-9305-67DE0B28FC23}", "%SystemRoot%", "{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}", "%SystemRoot%\\System32", "{D65231B0-B2F1-4857-A4CE-A8E7C6EA7D27}", "%SystemRoot%\\SysWOW64" };
        internal static string Turn(string s) { var b = new StringBuilder(); foreach (char c in s) b.Append(c >= 'a' && c <= 'z' ? (char)('a' + (c - 'a' + 13) % 26) : c >= 'A' && c <= 'Z' ? (char)('A' + (c - 'A' + 13) % 26) : c); return b.ToString(); }
        internal static DateTime? When(byte[] v) { if (v == null || v.Length < 68) return null; long t = BitConverter.ToInt64(v, 60); if (t <= 0) return null; try { var d = DateTime.FromFileTime(t); return d.Year < 2010 || d > DateTime.Now.AddDays(1) ? (DateTime?)null : d; } catch (ArgumentOutOfRangeException) { return null; } }
        public static Dictionary<string, DateTime> Read()
        {
            var o = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase); using (var k = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\UserAssist\\{CEBFF5CD-ACE2-4F4F-9178-9926F41749EA}\\Count")) if (k != null) foreach (string n in k.GetValueNames())
                    {
                        DateTime? d = When(k.GetValue(n) as byte[]); if (d == null) continue; string s = Turn(n); for (int i = 0; i < Known.Length; i += 2) if (s.StartsWith(Known[i], StringComparison.OrdinalIgnoreCase)) s = Environment.ExpandEnvironmentVariables(Known[i + 1]) + s.Substring(Known[i].Length); DateTime was; if (!o.TryGetValue(s, out was) || was < d.Value) o[s] = d.Value;
                    }
            return o;
        }
        public static DateTime? Of(Prog p, Dictionary<string, DateTime> l)
        {
            DateTime? best = null; string icon = PathGuard.Tidy(p.Icon); foreach (var x in l) if (p.Store ? x.Key.StartsWith(p.Family + "!", StringComparison.OrdinalIgnoreCase) : p.Location != "" && Fp.Under(x.Key, p.Location) || icon != null && Fp.Same(icon, x.Key)) if (best == null || x.Value > best) best = x.Value; return best;
        }
        public static string Say(DateTime? d) { if (d == null) return ""; int n = (DateTime.Today - d.Value.Date).Days; return n <= 0 ? "used today" : n == 1 ? "used yesterday" : n < 31 ? "used " + n + " days ago" : n < 60 ? "used last month" : n < 365 ? "used " + n / 30 + " months ago" : "used over a year ago"; }
    }

    // What a removed program left behind.
    class Rest { public string Path = "", What = "", App = ""; public long Bytes; public bool Sure, Ticked; }
    static class Leftover
    {
        static List<KeyValuePair<string, string>> Places(Prog gone, IEnumerable<Prog> others) { return others.Where(o => o.Id != gone.Id && !o.Store && o.Location != "").Select(o => new KeyValuePair<string, string>(o.Location, o.Name)).ToList(); }
        // others: what is still installed. links: every shortcut in Start with where it leads. Only looks; changes nothing.
        public static List<Rest> Find(Prog gone, List<Prog> others, PathGuard g, List<KeyValuePair<string, string>> links)
        {
            var l = new List<Rest>(); if (gone.Store) return l; var used = Places(gone, others); string bare = StartFind.Fold(gone.Clean).Replace(" ", ""), maker = StartFind.Fold(Maker(gone.Maker)).Replace(" ", "");
            Action<string, string, bool> add = (p, what, sure) => { p = PathGuard.Tidy(p); if (p == null) return; p = Fp.Trim(Fp.Full(p)); if (l.Exists(x => Fp.Under(p, x.Path)) || (Fp.Attr(p) & 0x10) == 0 || !Fp.Exists(p) || g.Why(p, used) != null) return; l.RemoveAll(x => Fp.Under(x.Path, p)); l.Add(new Rest { Path = p, What = what, App = gone.Name, Sure = sure, Ticked = sure }); };
            Func<string, bool> same = n => { string f = StartFind.Fold(n).Replace(" ", ""); return f.Length >= 3 && (f == bare || f == StartFind.Fold(gone.Name).Replace(" ", "")); };
            bool named = others.Any(o => o.Id != gone.Id && StartFind.Fold(o.Clean).Replace(" ", "") == bare);   // another version of the same program is still there
            if (gone.Location != "" && !named) { string p = PathGuard.Tidy(gone.Location); if (p != null) { bool sure = same(Fp.Name(p)), top = Fp.Parent(Fp.Parent(p) ?? "") == null; if (sure || !top) add(p, "Program folder", sure); } }
            if (bare.Length >= 3 && !named) foreach (string root in g.Roots) foreach (Ent e in CleanDisk.List(root))
                    {
                        if (!e.Dir || e.Link) continue; string p = Fp.Join(root, e.Name); bool program = Fp.Same(root, g.Roots[0]) || g.Roots.Count > 1 && Fp.Same(root, g.Roots[1]); string what = program ? "Program folder" : "Settings and data. May hold saved games or accounts";
                        if (same(e.Name)) { add(p, what, false); continue; } if (maker.Length < 3 || StartFind.Fold(e.Name).Replace(" ", "") != maker) continue; foreach (Ent k in CleanDisk.List(p)) if (k.Dir && !k.Link && same(k.Name)) add(Fp.Join(p, k.Name), what, false);
                    }
            if (gone.Location != "") foreach (var s in links ?? new List<KeyValuePair<string, string>>()) { string t = PathGuard.Tidy(s.Value); if (t == null || !Fp.Under(t, gone.Location) || Fp.Exists(t) || used.Any(u => Fp.Under(t, PathGuard.Tidy(u.Key) ?? "?"))) continue; l.Add(new Rest { Path = s.Key, What = "Shortcut that leads nowhere", App = gone.Name, Sure = true, Ticked = true }); }
            foreach (Rest r in l) if ((Fp.Attr(r.Path) & 0x10) != 0) r.Bytes = CleanDisk.Size(r.Path, null).Bytes; return l;
        }
        internal static string Maker(string m) { return Regex.Replace(m ?? "", "[,.]?\\s*\\b(inc|llc|ltd|limited|gmbh|corp|corporation|b\\.?v|s\\.?a|s\\.?r\\.?o|co|ag|ab|oy|aps|software|ood)\\b\\.?", "", RegexOptions.IgnoreCase).Trim(' ', ',', '.'); }
        // Read before the program goes, because afterwards the targets are hard to tell.
        public static List<KeyValuePair<string, string>> Shortcuts()
        {
            var l = new List<KeyValuePair<string, string>>(); if (App.Preview) return l; var t = new Thread(delegate() { foreach (Environment.SpecialFolder f in new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms, Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.CommonDesktopDirectory }) Walk(Environment.GetFolderPath(f), 0, l); }) { IsBackground = true }; t.SetApartmentState(ApartmentState.STA); t.Start(); return t.Join(15000) ? l : new List<KeyValuePair<string, string>>();
        }
        static void Walk(string dir, int deep, List<KeyValuePair<string, string>> l) { if (string.IsNullOrEmpty(dir) || deep > 5) return; foreach (Ent e in CleanDisk.List(dir)) { if (e.Link) continue; string p = Fp.Join(dir, e.Name); if (e.Dir) Walk(p, deep + 1, l); else if (Fp.Ext(e.Name) == ".lnk") try { string t = Sh.Target(p); if (t != null) l.Add(new KeyValuePair<string, string>(p, t)); } catch (Exception) { } } }

        internal static Func<List<string>, string> Bin = ToBin;
        // Judged once more right before it goes, then Windows itself moves it to the recycle bin. null = done.
        public static string Remove(List<Rest> l, List<Prog> now, PathGuard g)
        {
            var ok = new List<string>(); string why = null; foreach (Rest r in l) { if (!Fp.Exists(r.Path)) continue; bool dir = (Fp.Attr(r.Path) & 0x10) != 0; string no = dir ? g.Why(r.Path, now.Where(o => !o.Store && o.Location != "").Select(o => new KeyValuePair<string, string>(o.Location, o.Name))) : Fp.Ext(r.Path) == ".lnk" && (Fp.Attr(r.Path) & 0x400) == 0 ? null : "Not a shortcut"; if (no == null) ok.Add(r.Path); else why = Fp.Name(r.Path) + ": " + no; }
            if (ok.Count > 0) why = Bin(ok) ?? why; return why;
        }
        static string ToBin(List<string> l)
        {
            if (App.Preview) throw new InvalidOperationException("a preview never removes anything"); string why = null; using (var done = new ManualResetEvent(false)) { FileOps.Run(new FileJob { Op = FileOp.Recycle, From = l, Done = r => { why = r.Error ?? (r.Aborted ? "Not everything was moved" : null); done.Set(); } }); done.WaitOne(); } return why;
        }
    }
}

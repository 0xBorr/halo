using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace Halo
{
    // Opens Halo's task manager on one page: processes, performance, lighting, startup, optimise.
    public static class TaskMan { public static void OpenAt(string page) { TaskHub.Open(page); } }

    enum OptTag { Safe, Mild, Risky, Dangerous }

    // One value in Windows. At says where, On and Off are the only two values Halo itself ever chooses (null = the value is not there), Good is what an undo may put back.
    class OptCell
    {
        public string At, On, Off; public bool NullOn; public Func<string, bool> Good;
        public OptCell(string at, string on, string off, Func<string, bool> good) { At = at; On = on; Off = off; Good = good; }
        public static string Bare(string v) { int i = v == null ? -1 : v.IndexOf('@'); return i < 0 ? v : v.Substring(0, i); }   // "100@plan" -> "100"
        public bool IsOn(string v) { return v == null ? NullOn || On == null : string.Equals(Bare(v), On, StringComparison.OrdinalIgnoreCase); }
        public bool Fits(string v) { return v == null || Good(v); }
    }
    class OptNow { public string Text = "", Why; public bool? On; public int Mark; public OptNow() { } public OptNow(int mark, string text) { Mark = mark; Text = text; } }   // Mark: 0 only information, 1 fine, 2 could be better

    class OptItem
    {
        public string Id, Group, Glyph, Title, What, Expect, Risk = "", Source, SourceName, OnSay = "On", OffSay = "Off", NoneSay, LinkText, Target; public OptTag Tag; public bool Admin, Restart, Taste; public OptCell[] Cells; public Func<OptFacts, OptNow> Look; public Func<OptFacts, string> More;
        public bool Counts { get { return Tag == OptTag.Safe && !Taste; } }   // for the ring
        public OptNow See(OptFacts f)
        {
            if (Cells == null) return Look(f); var v = Cells.Select(c => f.Sys.Read(c.At)).ToArray();
            if (Cells.Any(c => (c.At.StartsWith("nic:") || c.At.StartsWith("service:") || c.At.StartsWith("power:")) && f.Sys.Read(c.At) == null)) return new OptNow(0, "Not on this PC");
            bool on = Cells.Select((c, i) => c.IsOn(v[i])).All(x => x); string more = More == null ? null : More(f); return new OptNow { On = on, Mark = on ? 1 : 2, Text = (on ? OnSay : NoneSay != null && v.All(y => y == null) ? NoneSay : OffSay) + (string.IsNullOrEmpty(more) ? "" : "  \u00B7  " + more) };
        }
    }

    interface IOptSystem { string Read(string at); void Write(string at, string value); }

    // ================================================================ Windows itself
    class OptWindows : IOptSystem
    {
        [DllImport("user32.dll", SetLastError = true)] static extern bool SystemParametersInfo(uint a, uint n, [In, Out] int[] v, uint f);
        [DllImport("powrprof.dll")] static extern uint PowerGetActiveScheme(IntPtr r, out IntPtr g); [DllImport("powrprof.dll")] static extern uint PowerSetActiveScheme(IntPtr r, ref Guid g);
        [DllImport("powrprof.dll")] static extern uint PowerReadACValueIndex(IntPtr r, ref Guid s, ref Guid a, ref Guid b, out uint v); [DllImport("powrprof.dll")] static extern uint PowerWriteACValueIndex(IntPtr r, ref Guid s, ref Guid a, ref Guid b, uint v);
        [DllImport("powrprof.dll")] static extern bool GetPwrCapabilities(byte[] b); [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr OpenSCManager(string m, string d, uint a); [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr OpenService(IntPtr m, string n, uint a); [DllImport("advapi32.dll")] static extern bool CloseServiceHandle(IntPtr h);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool ChangeServiceConfig(IntPtr s, uint type, uint start, uint err, string path, string grp, IntPtr tag, string dep, string user, string pass, string name);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool ControlService(IntPtr s, uint c, int[] st); [DllImport("advapi32.dll", SetLastError = true)] static extern bool QueryServiceStatus(IntPtr s, int[] st); [DllImport("advapi32.dll", SetLastError = true)] static extern bool StartService(IntPtr s, int n, IntPtr a);
        const string Net = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e972-e325-11ce-bfc1-08002be10318}", Dx = @"Software\Microsoft\DirectX\UserGpuPreferences";

        static RegistryKey Root(string p) { return RegistryKey.OpenBaseKey(p.StartsWith("HKLM\\") ? RegistryHive.LocalMachine : RegistryHive.CurrentUser, RegistryView.Registry64); }
        static string[] Cut(string at) { return at.Substring(at.IndexOf(':') + 1).Split('|'); }
        static Guid Plan() { IntPtr p; if (PowerGetActiveScheme(IntPtr.Zero, out p) != 0) throw new Win32Exception("no power plan"); try { return (Guid)Marshal.PtrToStructure(p, typeof(Guid)); } finally { LocalFree(p); } }
        // The wired network card on the PCI bus.
        static string Card() { using (var k = Registry.LocalMachine.OpenSubKey(Net)) foreach (string n in k.GetSubKeyNames().Where(x => x.Length == 4 && x.All(char.IsDigit))) using (var x = k.OpenSubKey(n)) if (x != null && Convert.ToString(x.GetValue("*IfType")) == "6" && Convert.ToString(x.GetValue("ComponentId")).StartsWith("pci\\", StringComparison.OrdinalIgnoreCase)) return Net + "\\" + n; return null; }
        public static Dictionary<string, string> Pairs(string s) { var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); foreach (string p in (s ?? "").Split(';')) { int i = p.IndexOf('='); if (i > 0) d[p.Substring(0, i).Trim()] = p.Substring(i + 1).Trim(); } return d; }

        public string Read(string at)
        {
            string[] c = Cut(at); if (at.StartsWith("reg:")) { using (var r = Root(c[0])) using (var k = r.OpenSubKey(c[0].Substring(5))) { object v = k == null ? null : k.GetValue(c[1]); return v == null ? null : v is int ? ((uint)(int)v).ToString() : v is string[] ? string.Join("\n", (string[])v) : Convert.ToString(v, CultureInfo.InvariantCulture); } }
            if (at.StartsWith("dx:")) { using (var k = Registry.CurrentUser.OpenSubKey(Dx)) { string v; return Pairs(k == null ? null : k.GetValue("DirectXUserGlobalSettings") as string).TryGetValue(c[0], out v) ? v : null; } }
            if (at == "plan:") return Plan().ToString();
            if (at.StartsWith("power:")) { Guid p = Plan(), a = new Guid(c[0]), b = new Guid(c[1]); uint v; return PowerReadACValueIndex(IntPtr.Zero, ref p, ref a, ref b, out v) == 0 ? v + "@" + p : null; }
            if (at == "mouse:") { var m = new int[3]; return SystemParametersInfo(3, 0, m, 0) ? string.Join(",", m) : null; }
            if (at == "anim:") { var m = new[] { 8, 0 }; return SystemParametersInfo(0x48, 8, m, 0) ? (m[1] != 0 ? "1" : "0") : null; }
            if (at == "hiber:") { var b = new byte[256]; return GetPwrCapabilities(b) ? (b[8] != 0 ? "1" : "0") : null; }
            if (at.StartsWith("nic:")) { string p = Card(); if (p == null) return null; using (var k = Registry.LocalMachine.OpenSubKey(p)) return k.GetValue(c[0]) as string; }
            if (at.StartsWith("service:")) { string start = Read(@"reg:HKLM\SYSTEM\CurrentControlSet\Services\" + c[0] + "|Start"); if (start == null) return null; return start + (Running(c[0]) ? "+" : "-"); }
            throw new ArgumentException(at);
        }
        static bool Running(string n) { IntPtr m = OpenSCManager(null, null, 1), s = m == IntPtr.Zero ? IntPtr.Zero : OpenService(m, n, 4); try { var st = new int[7]; return s != IntPtr.Zero && QueryServiceStatus(s, st) && st[1] != 1 && st[1] != 3; } finally { if (s != IntPtr.Zero) CloseServiceHandle(s); if (m != IntPtr.Zero) CloseServiceHandle(m); } }
        static void Sure(bool ok) { if (!ok) throw new Win32Exception(Marshal.GetLastWin32Error()); } static void Sure(uint r) { if (r != 0) throw new Win32Exception((int)r); }

        public void Write(string at, string v)
        {
            if (App.Preview) throw new InvalidOperationException("a preview never changes a setting"); string[] c = Cut(at);
            if (at.StartsWith("reg:")) { using (var r = Root(c[0])) using (var k = r.CreateSubKey(c[0].Substring(5))) if (v == null) k.DeleteValue(c[1], false); else k.SetValue(c[1], unchecked((int)uint.Parse(v)), RegistryValueKind.DWord); }
            else if (at.StartsWith("dx:")) { using (var k = Registry.CurrentUser.CreateSubKey(Dx)) { var d = Pairs(k.GetValue("DirectXUserGlobalSettings") as string); if (v == null) d.Remove(c[0]); else d[c[0]] = v; if (d.Count == 0) k.DeleteValue("DirectXUserGlobalSettings", false); else k.SetValue("DirectXUserGlobalSettings", string.Concat(d.Select(x => x.Key + "=" + x.Value + ";")), RegistryValueKind.String); } }
            else if (at == "plan:") { var g = new Guid(v); Sure(PowerSetActiveScheme(IntPtr.Zero, ref g)); }
            else if (at.StartsWith("power:")) { Guid now = Plan(), p = v.Contains("@") ? new Guid(v.Substring(v.IndexOf('@') + 1)) : now, a = new Guid(c[0]), b = new Guid(c[1]); Sure(PowerWriteACValueIndex(IntPtr.Zero, ref p, ref a, ref b, uint.Parse(OptCell.Bare(v)))); if (p == now) Sure(PowerSetActiveScheme(IntPtr.Zero, ref p)); }
            else if (at == "mouse:") Sure(SystemParametersInfo(4, 0, v.Split(',').Select(int.Parse).ToArray(), 3)); else if (at == "anim:") Sure(SystemParametersInfo(0x49, 8, new[] { 8, v == "1" ? 1 : 0 }, 3));
            else if (at == "hiber:") { using (var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "powercfg.exe"), v == "1" ? "/hibernate on" : "/hibernate off") { UseShellExecute = false, CreateNoWindow = true })) if (!p.WaitForExit(20000) || p.ExitCode != 0) throw new InvalidOperationException("powercfg refused"); }
            else if (at.StartsWith("nic:")) { string p = Card(); if (p == null) throw new InvalidOperationException("no wired card"); using (var k = Registry.LocalMachine.OpenSubKey(p, true)) k.SetValue(c[0], v, RegistryValueKind.String); }
            else if (at.StartsWith("service:")) Service(c[0], uint.Parse(v.Substring(0, 1)), v.EndsWith("+")); else throw new ArgumentException(at);
        }
        static void Service(string n, uint start, bool run)
        {
            IntPtr m = OpenSCManager(null, null, 1); Sure(m != IntPtr.Zero); IntPtr s = IntPtr.Zero;
            try { s = OpenService(m, n, 2 | 4 | 0x10 | 0x20); Sure(s != IntPtr.Zero); Sure(ChangeServiceConfig(s, 0xFFFFFFFF, start, 0xFFFFFFFF, null, null, IntPtr.Zero, null, null, null, null)); bool now = Running(n); if (run && !now) Sure(StartService(s, 0, IntPtr.Zero)); else if (!run && now) Sure(ControlService(s, 1, new int[7])); }
            finally { if (s != IntPtr.Zero) CloseServiceHandle(s); CloseServiceHandle(m); }
        }
    }

    // ================================================================ facts for the checks that change nothing
    class OptFacts
    {
        public IOptSystem Sys; public List<SetScreen> Screens = new List<SetScreen>(); public string Ram = "", Driver = "", Card = ""; public DateTime DriverDate; public List<TaskDrive> Drives = new List<TaskDrive>(); public long Hiber, Temp = -1, Bin = -1, Bar = -1, BootMem; public int BootOn = -1; public DateTime Now = DateTime.Now;
        public static Func<OptFacts> Read = Real; public static void Reset() { Read = Real; }
        [StructLayout(LayoutKind.Sequential)] struct BIN { public int Size; public long Bytes, Count; } [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHQueryRecycleBin(string root, ref BIN b);
        [StructLayout(LayoutKind.Sequential)] struct BAR { public ulong Total, Free, Used; } [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr LoadLibrary(string f);
        [DllImport("nvml.dll")] static extern int nvmlInit_v2(); [DllImport("nvml.dll")] static extern int nvmlShutdown(); [DllImport("nvml.dll")] static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr d); [DllImport("nvml.dll")] static extern int nvmlDeviceGetBAR1MemoryInfo(IntPtr d, out BAR b);
        static void Try(string n, Action a) { try { a(); } catch (Exception e) { Log.Write("optimise, " + n + ": " + e.Message); } }
        static OptFacts Real()
        {
            var f = new OptFacts { Sys = Opt.Sys }; Try("screens", () => f.Screens = SetSystem.Screens()); Try("memory", () => { TaskDeep.Once(); f.Ram = TaskDeep.Kind; }); Try("drives", () => f.Drives = TaskDrive.Find().Where(d => d.Bus != "USB" && d.Bus != "SD card").ToList()); Try("driver", f.Graphics);
            Try("hibernation file", () => { var h = new FileInfo(Path.Combine(Path.GetPathRoot(Environment.SystemDirectory), "hiberfil.sys")); if (h.Exists) f.Hiber = h.Length; }); Try("temporary files", () => f.Temp = Weigh(Path.GetTempPath(), 1500)); Try("recycle bin", () => { var b = new BIN { Size = Marshal.SizeOf(typeof(BIN)) }; if (SHQueryRecycleBin(null, ref b) == 0) f.Bin = b.Bytes; });
            Try("graphics memory", () => { if (LoadLibrary(Path.Combine(Environment.SystemDirectory, "nvml.dll")) == IntPtr.Zero || nvmlInit_v2() != 0) return; try { IntPtr d; BAR b; if (nvmlDeviceGetHandleByIndex_v2(0, out d) == 0 && nvmlDeviceGetBAR1MemoryInfo(d, out b) == 0) f.Bar = (long)b.Total; } finally { nvmlShutdown(); } });
            Try("startup", () => { var on = SetBoot.Read().Where(b => b.On).ToList(); f.BootOn = on.Count; foreach (string n in on.Where(b => b.File != "").Select(b => Path.GetFileNameWithoutExtension(b.File)).Distinct(StringComparer.OrdinalIgnoreCase)) foreach (Process p in Process.GetProcessesByName(n)) using (p) try { f.BootMem += p.WorkingSet64; } catch (InvalidOperationException) { } catch (Win32Exception) { } }); return f;
        }
        void Graphics()
        {
            long best = -1; using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}")) foreach (string n in k.GetSubKeyNames().Where(x => x.Length == 4 && x.All(char.IsDigit))) using (var x = k.OpenSubKey(n))
                    { object m = x == null ? null : x.GetValue("HardwareInformation.qwMemorySize"); long size = m is long ? (long)m : 0; DateTime t; if (x == null || size <= best || !DateTime.TryParseExact(Convert.ToString(x.GetValue("DriverDate")), "M-d-yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out t)) continue; best = size; DriverDate = t; Card = Convert.ToString(x.GetValue("DriverDesc")); Driver = Short(Convert.ToString(x.GetValue("DriverVersion")), Card); }
        }
        public static string Short(string v, string card) { string d = v.Replace(".", ""); return card.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0 && d.Length > 5 ? d.Substring(d.Length - 5, 3) + "." + d.Substring(d.Length - 2) : v; }
        // Adds up a folder without following links; stops after a while, the number is then "at least".
        static long Weigh(string dir, int ms)
        {
            long sum = 0; var clock = Stopwatch.StartNew(); var todo = new Stack<DirectoryInfo>(); todo.Push(new DirectoryInfo(dir));
            while (todo.Count > 0 && clock.ElapsedMilliseconds < ms) try { foreach (FileSystemInfo x in todo.Pop().EnumerateFileSystemInfos()) { var d = x as DirectoryInfo; if (d == null) sum += ((FileInfo)x).Length; else if ((d.Attributes & FileAttributes.ReparsePoint) == 0) todo.Push(d); } } catch (IOException) { } catch (UnauthorizedAccessException) { } return sum;
        }
    }

    // ================================================================ changing and undoing
    class OptSaved { public string Id { get; set; } public bool WasOn { get; set; } public string When { get; set; } public Dictionary<string, string> Before { get; set; } }

    static class Opt
    {
        public const string Done = "", Cancelled = "cancelled"; public static IOptSystem Sys = new OptWindows(); public static string Dir = Config.Dir; static readonly object gate = new object();
        public static Func<bool> Elevated = () => { using (var i = WindowsIdentity.GetCurrent()) return new WindowsPrincipal(i).IsInRole(WindowsBuiltInRole.Administrator); };
        public static Func<string, bool, int> AskAdmin = Launch; static string FileName { get { return Path.Combine(Dir, "optimise-undo.json"); } }
        public static OptItem Find(string id) { return OptList.All.FirstOrDefault(x => x.Id == id); }

        public static List<OptSaved> Load()
        {
            var f = new FileInfo(FileName); if (!f.Exists) return new List<OptSaved>(); if (f.Length > 200000) throw new InvalidDataException("optimise-undo.json is too large"); return new JavaScriptSerializer().Deserialize<List<OptSaved>>(File.ReadAllText(FileName)) ?? new List<OptSaved>();
        }
        static void Save(List<OptSaved> l) { string tmp = FileName + ".tmp"; File.WriteAllText(tmp, new JavaScriptSerializer().Serialize(l)); if (File.Exists(FileName)) File.Replace(tmp, FileName, null); else File.Move(tmp, FileName); }
        public static Dictionary<string, string> Values(OptItem x) { return x.Cells.ToDictionary(c => c.At, c => Sys.Read(c.At)); }
        static bool IsOn(OptItem x) { return x.Cells.All(c => c.IsOn(Sys.Read(c.At))); }
        static bool Same(OptItem x, OptSaved s) { return x.Cells.All(c => s.Before.ContainsKey(c.At) && Sys.Read(c.At) == s.Before[c.At]); }
        static bool Fits(OptItem x, OptSaved s) { return s != null && s.Before != null && s.Before.Count == x.Cells.Length && x.Cells.All(c => s.Before.ContainsKey(c.At) && c.Fits(s.Before[c.At])); }
        // Items that now differ from what they were before Halo touched them.
        public static List<OptItem> Changed() { return Load().Select(s => new { S = s, X = Find(s.Id) }).Where(p => p.X != null && p.X.Cells != null && Fits(p.X, p.S) && IsOn(p.X) != p.S.WasOn).Select(p => p.X).ToList(); }

        // "" = done, "cancelled", or a sentence that says what went wrong. Safe to call away from the UI thread.
        public static string Set(string id, bool on)
        {
            lock (gate)
            {
                OptItem x = Find(id); if (x == null || x.Cells == null) return "Halo has no switch for this."; bool fresh = false; List<OptSaved> all;
                try
                {
                    if (IsOn(x) == on) return Done; all = Load(); OptSaved s = all.Find(y => y.Id == id);
                    if (s != null && (!Fits(x, s) || s.WasOn != on && IsOn(x) == s.WasOn && !Same(x, s))) { all.Remove(s); s = null; }   // changed elsewhere since: what it is now becomes the value to go back to
                    if (s == null) { s = new OptSaved { Id = id, WasOn = !on, When = DateTime.Now.ToString("s"), Before = Values(x) }; if (!Fits(x, s)) return "This PC uses a value Halo does not know, so it leaves it alone."; all.Add(s); Save(all); fresh = true; }
                    if (!x.Admin) Put(x, on, s); else
                    {
                        int r = AskAdmin(id, on); if (r != 0) { if (fresh && Same(x, s)) { all.Remove(s); Save(all); } return r == 1223 ? Cancelled : r == 2 ? "Halo's helper refused this change." : "Windows did not accept the change."; }
                    }
                    if (s.WasOn == on ? !Same(x, s) : IsOn(x) != on) return "Windows did not keep the change."; if (s.WasOn == on) { all.Remove(s); Save(all); } Log.Write("optimise: " + id + (on ? " on" : " off")); return Done;
                }
                catch (Exception e) { Log.Write("optimise " + id + ": " + e.Message); return "That did not work: " + e.Message; }
            }
        }
        // Several that need an administrator, with one question from Windows. Every one is written down first and looked at afterwards, just as with Set.
        public static string Many(KeyValuePair<OptItem, bool>[] l, bool undo)
        {
            lock (gate) try
            {
                var all = Load(); var todo = new List<KeyValuePair<OptItem, bool>>(); var bad = new List<string>(); foreach (var p in l)
                {
                    OptItem x = p.Key; OptSaved s = all.Find(y => y.Id == x.Id); bool on = p.Value; if (undo) { if (s == null) continue; if (IsOn(x) == s.WasOn && !Same(x, s)) { bad.Add(x.Title + ": something else changed this since; Halo leaves it alone."); continue; } on = s.WasOn; } if (IsOn(x) == on) continue;
                    if (s != null && (!Fits(x, s) || s.WasOn != on && IsOn(x) == s.WasOn && !Same(x, s))) { all.Remove(s); s = null; } if (s == null) { s = new OptSaved { Id = x.Id, WasOn = !on, When = DateTime.Now.ToString("s"), Before = Values(x) }; if (!Fits(x, s)) { bad.Add(x.Title + ": this PC uses a value Halo does not know, so it leaves it alone."); continue; } all.Add(s); } todo.Add(new KeyValuePair<OptItem, bool>(x, on));
                }
                if (todo.Count == 0) return string.Join("\n", bad); Save(all); bool stopped = false; string words = string.Join(",", todo.Select(p => p.Key.Id + (p.Value ? "+" : "-"))); int r = AskAdmin(words, true); stopped = r == 1223;
                foreach (var p in todo) { OptSaved s = all.Find(y => y.Id == p.Key.Id); if (s == null) continue; bool good = s.WasOn == p.Value ? Same(p.Key, s) : IsOn(p.Key) == p.Value; if (good) Log.Write("optimise: " + p.Key.Id + (p.Value ? " on" : " off")); else if (!stopped) bad.Add(p.Key.Title + ": Windows did not keep the change."); if (Same(p.Key, s)) all.Remove(s); }
                Save(all); return stopped ? Cancelled : string.Join("\n", bad);
            }
            catch (Exception e) { Log.Write("optimise, several: " + e.Message); return "That did not work: " + e.Message; }
        }
        public static string Undo(string id) { try { OptSaved s = Load().Find(y => y.Id == id); OptItem x = Find(id); if (s == null || x == null) return Done; if (IsOn(x) == s.WasOn && !Same(x, s)) return "Something else changed this since; Halo leaves it alone."; return Set(id, s.WasOn); } catch (Exception e) { Log.Write("optimise undo " + id + ": " + e.Message); return "That did not work: " + e.Message; } }

        internal static void Tidy() { lock (gate) { var l = Load(); int n = l.Count; l.RemoveAll(s => { OptItem x = Find(s.Id); return x == null || x.Cells == null || !Fits(x, s) || IsOn(x) == s.WasOn; }); if (l.Count == 0) File.Delete(FileName); else if (l.Count != n) Save(l); } }   // after uninstalling: only what is still changed stays in the record

        // Going back restores exactly what was saved; going forward writes the fixed value from the list. If one part fails, the parts before it go back.
        static void Put(OptItem x, bool on, OptSaved s)
        {
            var was = Values(x); int n = 0; try { foreach (OptCell c in x.Cells) { string v = s.WasOn == on ? s.Before[c.At] : on ? c.On : c.Off; n++; if (was[c.At] != v) Sys.Write(c.At, v); } }
            catch { for (int i = 0; i < n; i++) try { Sys.Write(x.Cells[i].At, was[x.Cells[i].At]); } catch (Exception e) { Debug.WriteLine(e.Message); } throw; }
        }

        // ---- the helper with administrator rights: Halo.exe --optimise <id> on|off
        // It takes nothing but the name of an item that is marked Admin in OptList and one of two words. It never writes a file, and what it reads back from optimise-undo.json must pass the item's own check.
        // 0 done, 1 Windows refused, 2 not allowed
        public static int Helper(string[] a)
        {
            if (a.Length != 3 || a[0] != "--optimise" || a[2] != "on" && a[2] != "off") return 2; if (a[1].EndsWith("+") || a[1].EndsWith("-")) { string[] w = a[1].Split(','); int worst = w.Length > 60 ? 2 : 0; if (worst == 0) foreach (string one in w) worst = Math.Max(worst, one.Length < 2 ? 2 : Helper(new[] { a[0], one.Substring(0, one.Length - 1), one.EndsWith("+") ? "on" : "off" })); return worst; } OptItem x = Find(a[1]); bool on = a[2] == "on"; if (x == null || x.Cells == null || !x.Admin || !Elevated()) return 2;
            try { OptSaved s = Load().Find(y => y.Id == x.Id); if (!Fits(x, s) || s.WasOn != on && !Same(x, s)) return 2; Put(x, on, s); return 0; } catch (Exception) { return 1; }
        }
        static int Launch(string id, bool on)
        {
            if (App.Preview) return 2; try { using (Process p = Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, "--optimise " + id + (on ? " on" : " off")) { UseShellExecute = true, Verb = "runas" })) { if (!p.WaitForExit(60000)) return 1; return p.ExitCode; } }
            catch (Win32Exception e) { return e.NativeErrorCode == 1223 ? 1223 : 1; }
        }
    }
}

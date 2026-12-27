using System; using System.Collections.Generic; using System.Diagnostics; using System.Globalization; using System.IO; using System.Linq; using System.Runtime.InteropServices; using System.Security.Principal; using System.Text; using System.Text.RegularExpressions; using System.Threading; using System.Web.Script.Serialization; using Microsoft.Win32; using Windows.Management.Deployment;
namespace Halo
{
    // Cleaning up Windows: what may go, how it goes, and how every bit of it comes back.
    // One place in Windows and the only value Halo ever puts there. At:
    //   HKCU\key|name           the user's own settings, written by Halo itself
    //   USER\key|name           the user's policies, which Windows lets only an administrator write
    //   HKLM\key|name  service:Name  task:\folder\name  feature:Name  burner:min     for the administrator helper
    // Values: d:1 (number)  s:text  e:text with %names%  q: x: m: (other kinds)  none:2 (not there, and neither are the two keys around it).  null = this PC does not have it.   ? = it is there, but only an administrator may look
    class SlimCell { public readonly string At, On; public SlimCell(string at, string on) { At = at; On = on; } public bool Admin { get { return !At.StartsWith("HKCU\\"); } } }
    enum SlimLevel { Safe, Careful, Expert }
    class SlimItem
    {
        public string Id, Group, Name, What, Lose, Glyph; public SlimLevel Level; public bool Tip, Restart; public int From, To = int.MaxValue; public SlimCell[] Cells = new SlimCell[0]; public Func<SlimCell[]> Make; public Func<bool> Here; public BloatItem App;   // From, To: Windows builds. Make: cells that depend on this PC. App: something to remove
        public SlimCell[] All { get { return Make == null ? Cells : Make(); } }
    }
    // What was there before one change.
    public class SlimWas { public string Id { get; set; } public string At { get; set; } public string On { get; set; } public string Before { get; set; } public string When { get; set; } }
    public class SlimGone { public string Id { get; set; } public string Name { get; set; } public string Family { get; set; } public string When { get; set; } }
    public class SlimFile { public List<SlimWas> Was { get; set; } public List<SlimGone> Apps { get; set; } public SlimFile() { Was = new List<SlimWas>(); Apps = new List<SlimGone>(); } }
    interface ISlimWindows { string Read(string at); void Write(string at, string v); }
    interface ISlimBook { List<SlimWas> All(); void Put(SlimWas w); void Drop(string at); }

    // ================================================================ the rules, without Windows
    static class SlimCore
    {
        // Every change is written down before it is made. Gives back what did not work.
        public static List<string> Do(string id, IEnumerable<SlimCell> cells, ISlimWindows w, ISlimBook book)
        {
            var bad = new List<string>(); foreach (SlimCell c in cells)
            {
                bool fresh = false; try
                {
                    string now = w.Read(c.At); if (now == null || now == c.On) continue; SlimWas old = book.All().Find(x => Same(x.At, c.At));
                    if (old == null || old.On != now) { if (old != null) book.Drop(c.At); book.Put(new SlimWas { Id = id, At = c.At, On = c.On, Before = now, When = DateTime.Now.ToString("s") }); fresh = true; } else if (old.On != c.On) { book.Drop(c.At); book.Put(new SlimWas { Id = id, At = c.At, On = c.On, Before = old.Before, When = old.When }); }
                    w.Write(c.At, c.On);
                }
                catch (Exception e) { bad.Add(c.At); Log.Write("clean up, " + c.At + ": " + e.Message); if (fresh) try { if (w.Read(c.At) != c.On) book.Drop(c.At); } catch (Exception) { } }
            } return bad;
        }
        // Puts back what was there, the last change first. What somebody else changed since then stays as it is now.
        public static List<string> Back(Func<SlimWas, bool> which, ISlimWindows w, ISlimBook book)
        {
            var bad = new List<string>(); foreach (SlimWas x in Enumerable.Reverse(book.All()).Where(which)) try { if (w.Read(x.At) == x.On) w.Write(x.At, x.Before); book.Drop(x.At); } catch (Exception e) { bad.Add(x.At); Log.Write("clean up, back " + x.At + ": " + e.Message); } return bad;
        }
        public static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
        // -1 not on this PC, 0 can be done, 1 is so already
        public static int State(IEnumerable<SlimCell> cells, Func<string, string> read, Func<string, bool> did)
        {
            bool any = false, all = true; foreach (SlimCell c in cells) { string v = read(c.At); if (v == null) continue; any = true; if (v == "?" ? !did(c.At) : v != c.On) all = false; } return !any ? -1 : all ? 1 : 0;
        }
        internal static bool GoodSid(string s) { return s != null && Regex.IsMatch(s, @"^S-1-(5-21|12-1)(-\d{1,10}){3,5}\z"); }
        internal static bool GoodIds(string s) { return s != null && s.Length < 6000 && Regex.IsMatch(s, @"^[a-z0-9\-]{1,30}(,[a-z0-9\-]{1,30})*\z"); }
    }

    // ================================================================ Windows itself
    class SlimWindows : ISlimWindows
    {
        Dictionary<string, bool> features;   // read once for each time somebody looks
        static RegistryKey Root(string at, out string path, out string name)
        {
            int bar = at.IndexOf('|'), cut = at.IndexOf('\\'); string hive = at.Substring(0, cut); path = at.Substring(cut + 1, bar - cut - 1); name = at.Substring(bar + 1); return RegistryKey.OpenBaseKey(hive == "HKLM" ? RegistryHive.LocalMachine : hive == "HKU" ? RegistryHive.Users : RegistryHive.CurrentUser, RegistryView.Registry64);
        }
        internal static string Pack(object v, RegistryValueKind k)
        {
            switch (k) { case RegistryValueKind.DWord: return "d:" + unchecked((uint)(int)v).ToString(CultureInfo.InvariantCulture); case RegistryValueKind.QWord: return "q:" + ((long)v).ToString(CultureInfo.InvariantCulture); case RegistryValueKind.String: return "s:" + v; case RegistryValueKind.ExpandString: return "e:" + v; case RegistryValueKind.MultiString: return "m:" + Convert.ToBase64String(Encoding.UTF8.GetBytes(string.Join("\0", (string[])v))); case RegistryValueKind.Binary: return "x:" + BitConverter.ToString((byte[])v).Replace("-", ""); } throw new NotSupportedException("a kind of value Halo does not know");
        }
        internal static object Unpack(string s, out RegistryValueKind k)
        {
            string v = s.Substring(2); switch (s[0]) { case 'd': k = RegistryValueKind.DWord; return unchecked((int)uint.Parse(v, CultureInfo.InvariantCulture)); case 'q': k = RegistryValueKind.QWord; return long.Parse(v, CultureInfo.InvariantCulture); case 's': k = RegistryValueKind.String; return v; case 'e': k = RegistryValueKind.ExpandString; return v; case 'm': k = RegistryValueKind.MultiString; return Encoding.UTF8.GetString(Convert.FromBase64String(v)).Split('\0'); case 'x': k = RegistryValueKind.Binary; return Enumerable.Range(0, v.Length / 2).Select(i => Convert.ToByte(v.Substring(i * 2, 2), 16)).ToArray(); } throw new FormatException(s);
        }
        static dynamic Task(string path) { dynamic s = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")); s.Connect(); int i = path.LastIndexOf('\\'); return s.GetFolder(i == 0 ? "\\" : path.Substring(0, i)).GetTask(path.Substring(i + 1)); }
        Dictionary<string, bool> Features()
        {
            if (features != null) return features; var d = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase); try { dynamic w = Marshal.BindToMoniker("winmgmts:"); foreach (dynamic f in w.ExecQuery("SELECT Name, InstallState FROM Win32_OptionalFeature")) { int st = Convert.ToInt32(f.InstallState); if (st == 1 || st == 2) d[(string)f.Name] = st == 1; } } catch (Exception e) { Log.Write("optional features: " + e.Message); } return features = d;
        }
        public string Read(string at)
        {
            if (at.StartsWith("service:")) return new OptWindows().Read(at); if (at == Burner.Cell) return Burner.Read();
            if (at.StartsWith("feature:")) { bool on; return Features().TryGetValue(at.Substring(8), out on) ? on ? "1" : "0" : null; }
            if (at.StartsWith("task:")) { try { return (bool)Task(at.Substring(5)).Enabled ? "1" : "0"; } catch (UnauthorizedAccessException) { return "?"; } catch (IOException) { return null; } catch (COMException) { return null; } }
            string path, name; using (var r = Root(at, out path, out name))
            {
                using (var k = r.OpenSubKey(path)) if (k != null) { object v = k.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames); return v == null ? "none:0" : Pack(v, k.GetValueKind(name)); }
                int n = 0; for (string p = path; p != ""; p = p.Contains("\\") ? p.Substring(0, p.LastIndexOf('\\')) : "") { using (var k = r.OpenSubKey(p)) if (k != null) break; n++; } return "none:" + n;
            }
        }
        public void Write(string at, string v)
        {
            if (App.Preview) throw new InvalidOperationException("a preview never changes a setting"); if (at.StartsWith("service:")) { new OptWindows().Write(at, v); return; } if (at == Burner.Cell) { Burner.Write(v); return; }
            if (at.StartsWith("task:")) { Task(at.Substring(5)).Enabled = v == "1"; return; }
            if (at.StartsWith("feature:"))
            {
                string f = at.Substring(8); if (!Regex.IsMatch(f, @"^[A-Za-z0-9\-]+\z") || v != "0" && v != "1") throw new ArgumentException(at); using (var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "Dism.exe"), "/Online /" + (v == "1" ? "Enable" : "Disable") + "-Feature /FeatureName:" + f + (v == "1" ? " /All" : "") + " /NoRestart /Quiet") { UseShellExecute = false, CreateNoWindow = true }))
                { if (!p.WaitForExit(600000)) throw new TimeoutException("DISM takes too long"); if (p.ExitCode != 0 && p.ExitCode != 3010) throw new InvalidOperationException("DISM says " + p.ExitCode); } if (features != null) features[f] = v == "1"; return;
            }
            string path, name; using (var r = Root(at, out path, out name))
            {
                if (!v.StartsWith("none:")) { RegistryValueKind kind; object o = Unpack(v, out kind); using (var k = r.CreateSubKey(path)) k.SetValue(name, o, kind); return; }
                using (var k = r.OpenSubKey(path, true)) if (k != null) k.DeleteValue(name, false);
                int n = int.Parse(v.Substring(5), CultureInfo.InvariantCulture); for (string p = path; n > 0 && p.Contains("\\"); n--, p = p.Substring(0, p.LastIndexOf('\\'))) { using (var k = r.OpenSubKey(p)) { if (k == null) continue; if (k.SubKeyCount > 0 || k.ValueCount > 0) return; } r.DeleteSubKey(p, false); }   // only keys that Halo made, and only when they are empty
            }
        }
    }

    // What the user's own part looked like, beside halo.json.
    class SlimUserBook : ISlimBook
    {
        public static readonly object Gate = new object(); static string FileName { get { return Path.Combine(Config.Dir, "slim-undo.json"); } }
        public static SlimFile Load() { lock (Gate) { var i = new FileInfo(FileName); if (!i.Exists) return new SlimFile(); if (i.Length > 2000000) throw new InvalidDataException("slim-undo.json is too large"); var f = new JavaScriptSerializer().Deserialize<SlimFile>(File.ReadAllText(FileName)) ?? new SlimFile(); if (f.Was == null) f.Was = new List<SlimWas>(); if (f.Apps == null) f.Apps = new List<SlimGone>(); f.Was.RemoveAll(w => w == null || w.At == null || w.On == null || w.Before == null || !w.At.StartsWith("HKCU\\")); f.Apps.RemoveAll(a => a == null || a.Id == null); return f; } }
        public static void Change(Action<SlimFile> a) { lock (Gate) { SlimFile f = Load(); a(f); string tmp = FileName + ".tmp"; File.WriteAllText(tmp, new JavaScriptSerializer().Serialize(f)); if (File.Exists(FileName)) File.Replace(tmp, FileName, null); else File.Move(tmp, FileName); } }
        public List<SlimWas> All() { return Load().Was; } public void Put(SlimWas w) { Change(f => f.Was.Add(w)); } public void Drop(string at) { Change(f => f.Was.RemoveAll(x => SlimCore.Same(x.At, at))); }
    }
    // What only an administrator changes is remembered where only an administrator can write: nobody can make the helper write something else.
    class SlimAdminBook : ISlimBook
    {
        const string Key = @"SOFTWARE\Halo\Slim"; static RegistryKey Root { get { return RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64); } }
        public List<SlimWas> All() { var l = new List<SlimWas>(); using (var r = Root) using (var k = r.OpenSubKey(Key)) if (k != null) foreach (string n in k.GetValueNames()) { var p = (k.GetValue(n) as string ?? "").Split(new[] { '\t' }, 4); if (p.Length == 4) l.Add(new SlimWas { At = n, Id = p[0], When = p[1], On = p[2], Before = p[3] }); } return l.OrderBy(x => x.When, StringComparer.Ordinal).ToList(); }
        public void Put(SlimWas w) { using (var r = Root) using (var k = r.CreateSubKey(Key)) k.SetValue(w.At, w.Id + "\t" + w.When + "\t" + w.On + "\t" + w.Before, RegistryValueKind.String); }
        public void Drop(string at) { using (var r = Root) { using (var k = r.OpenSubKey(Key, true)) { if (k == null) return; k.DeleteValue(at, false); if (k.ValueCount > 0) return; } r.DeleteSubKey(Key, false); using (var h = r.OpenSubKey(@"SOFTWARE\Halo")) if (h == null || h.SubKeyCount > 0 || h.ValueCount > 0) return; r.DeleteSubKey(@"SOFTWARE\Halo", false); } }
    }

    // ================================================================ doing it
    static class Slim
    {
        internal static ISlimWindows Sys = new SlimWindows(); internal static ISlimBook Mine = new SlimUserBook(), Admin = new SlimAdminBook();
        internal static Func<string, string, int> Ask = delegate(string what, string ids) { if (App.Preview) return 2; try { using (Process p = Own.Start("slim", what + " " + ids + " " + Sid)) { if (p == null) return 1; return p.WaitForExit(1800000) ? p.ExitCode : 1; } } catch (System.ComponentModel.Win32Exception e) { return e.NativeErrorCode == 1223 ? 1223 : 1; } };
        internal static string Sid { get { using (var i = WindowsIdentity.GetCurrent()) return i.User.Value; } }
        static string Full(string at, string sid) { return at.StartsWith("USER\\") ? "HKU\\" + sid + at.Substring(4) : at; }

        // Everything that this PC has, with what is so already. Slow: never on the UI thread.
        public static Func<List<SlimLine>> Look = delegate
        {
            var l = new List<SlimLine>(); if (App.Preview) return l; var book = new HashSet<string>(StringComparer.OrdinalIgnoreCase); string sid = Sid; try { foreach (SlimWas w in Admin.All()) book.Add(w.At); } catch (Exception e) { Log.Write("clean up, record: " + e.Message); } var sys = new SlimWindows();
            foreach (SlimItem x in SlimList.Settings) try { if (Install.Build < x.From || Install.Build > x.To || x.Here != null && !x.Here()) continue; int s = SlimCore.State(x.All, sys.Read, at => book.Contains(Full(at, sid))); if (s >= 0) l.Add(new SlimLine { Item = x, Done = s == 1 }); } catch (Exception e) { Log.Write("clean up, " + x.Id + ": " + e.Message); }
            try { l.AddRange((Bloat.Find() ?? new List<BloatItem>()).Select(b => new SlimLine { Item = SlimList.Of(b) })); } catch (Exception e) { Log.Write("clean up, apps: " + e.Message); } return l;
        };
        // Null = all good, otherwise a short reason. Never on the UI thread.
        public static string Apply(ICollection<string> ids)
        {
            var l = SlimList.Settings.Where(x => ids.Contains(x.Id)).ToList(); int bad = 0; var admin = new List<string>(); foreach (SlimItem x in l) { SlimCell[] c = x.All; bad += SlimCore.Do(x.Id, c.Where(k => !k.Admin), Sys, Mine).Count; if (c.Any(k => k.Admin)) admin.Add(x.Id); }
            int code = admin.Count == 0 ? 0 : Ask("on", string.Join(",", admin)); Say(); return code == 1223 ? (l.Count > admin.Count ? "The part that needs permission was not done" : "Permission was refused") : code != 0 || bad > 0 ? "Done, but Windows did not take every part. What went wrong is in halo.log" : null;
        }
        // ids: null = everything
        public static string Undo(ICollection<string> ids)
        {
            string sid = Sid; bool bad = SlimCore.Back(w => ids == null || ids.Contains(w.Id), Sys, Mine).Count > 0, admin = Admin.All().Any(w => (ids == null || ids.Contains(w.Id)) && Yours(w.At, sid)); int code = admin ? Ask("back", ids == null ? "all" : string.Join(",", ids)) : 0; Say(); return code == 1223 ? "Permission was refused, so a part is still changed" : code != 0 || bad ? "Not everything could be put back. What went wrong is in halo.log" : null;
        }
        internal static bool Yours(string at, string sid) { return !at.StartsWith("HKU\\", StringComparison.OrdinalIgnoreCase) || at.StartsWith("HKU\\" + sid + "\\", StringComparison.OrdinalIgnoreCase); }
        // Names of what Halo changed and can put back.
        public static List<string> Changed() { try { string sid = Sid; return Mine.All().Concat(Admin.All().Where(w => Yours(w.At, sid))).Select(w => w.Id).Distinct().ToList(); } catch (Exception e) { Log.Write("clean up, changed: " + e.Message); return new List<string>(); } }
        public static List<SlimGone> Gone() { try { return SlimUserBook.Load().Apps; } catch (Exception e) { Log.Write("clean up, removed apps: " + e.Message); return new List<SlimGone>(); } }

        // ---- the administrator's part: Halo.exe --own slim on|back|leave <ids|all> <the user>. It knows only the names in SlimList and the record in HKLM.
        public static int Helper(string[] a)
        {
            if (a.Length != 5 || !SlimCore.GoodSid(a[4]) || !SlimCore.GoodIds(a[3]) || !Opt.Elevated()) return 2; string sid = a[4]; using (var k = Registry.Users.OpenSubKey(sid)) if (k == null) return 2; var ids = new HashSet<string>(a[3].Split(',')); int bad = 0;
            if (a[2] == "on") { foreach (SlimItem x in SlimList.Settings.Where(x => ids.Contains(x.Id))) bad += SlimCore.Do(x.Id, x.All.Where(c => c.Admin).Select(c => new SlimCell(Full(c.At, sid), c.On)), Sys, Admin).Count; return bad == 0 ? 0 : 1; }
            if (a[2] == "back" || a[2] == "leave") bad = SlimCore.Back(w => (a[3] == "all" || ids.Contains(w.Id)) && Yours(w.At, sid), Sys, Admin).Count; else return 2;
            if (a[2] == "leave") { var was = Opt.Load(); foreach (OptItem x in Opt.Changed().Where(x => x.Admin)) if (Opt.Helper(new[] { "--optimise", x.Id, was.Find(s => s.Id == x.Id).WasOn ? "on" : "off" }) != 0) bad++; if (PowerKeep.CardChanged && PaceMode.Admin("normal") != 0) bad++; }
            return bad == 0 ? 0 : 1;
        }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, string l, uint f, uint ms, out IntPtr r);
        static void Say() { if (App.Preview) return; IntPtr r; SendMessageTimeout(new IntPtr(0xFFFF), 0x1A, IntPtr.Zero, "Policy", 2, 400, out r); }

        // ---- apps that Halo removed
        internal static void Note(string id, string name, string family) { try { SlimUserBook.Change(f => { f.Apps.RemoveAll(a => a.Id == id && a.Family == family); f.Apps.Add(new SlimGone { Id = id, Name = name, Family = family, When = DateTime.Now.ToString("s") }); }); } catch (Exception e) { Log.Write("clean up, note: " + e.Message); } }
        static void Forget(SlimGone g) { try { SlimUserBook.Change(f => f.Apps.RemoveAll(a => a.Id == g.Id && a.Family == g.Family)); } catch (Exception e) { Log.Write("clean up, forget: " + e.Message); } }
        // Null = it is back. Windows often still has the files of its own apps, then it takes a moment; otherwise the app comes from the Microsoft Store.
        public static string Return(SlimGone g, Func<bool> stop)
        {
            if (App.Preview) return "Not in a preview"; try
            {
                if (g.Family == "") { string file = null; if (g.Id == "onedrive") file = new[] { "System32", "SysWOW64" }.Select(d => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), d, "OneDriveSetup.exe")).FirstOrDefault(File.Exists); if (file != null) { using (var p = Process.Start(new ProcessStartInfo(file, "/silent") { UseShellExecute = true })) if (p != null) p.WaitForExit(240000); Forget(g); return null; } string id = g.Id == "onedrive" ? "Microsoft.OneDrive" : g.Id == "edge" ? "Microsoft.Edge" : null; if (id == null) return "It came from the maker of the PC. Look on their website"; return Winget(g, new SetupApp { Id = id }, stop); }
                Func<bool> here = () => new PackageManager().FindPackagesForUser("", g.Family).Any(); if (here()) { Forget(g); return null; }
                try { var op = new PackageManager().RegisterPackageByFamilyNameAsync(g.Family, null, DeploymentOptions.None, null, null); for (int i = 0; i < 1500 && op.Status == Windows.Foundation.AsyncStatus.Started; i++) Thread.Sleep(80); } catch (Exception e) { Log.Write("clean up, register " + g.Family + ": " + e.Message); }
                if (here()) { Forget(g); return null; } string shop; if (SlimList.Shop.TryGetValue(g.Family.Split('_')[0], out shop)) return Winget(g, new SetupApp { Id = shop }, stop); return "Get it from the Microsoft Store";
            }
            catch (Exception e) { Log.Write("clean up, return " + g.Id + ": " + e.Message); return "It did not work: " + e.Message; }
        }
        static string Winget(SlimGone g, SetupApp a, Func<bool> stop) { var w = new WinGet(); if (!w.Here) return "Get it from the Microsoft Store"; string why; int code = w.Run(WinGet.Args(a), s => { }, stop); if (!WinGet.Good(code, out why)) return why; Forget(g); return null; }
        public static void Store(SlimGone g) { if (App.Preview) return; try { Process.Start(new ProcessStartInfo(g.Family == "" ? "ms-windows-store://home" : "ms-windows-store://pdp/?PFN=" + g.Family) { UseShellExecute = true }); } catch (Exception e) { Log.Write("store: " + e.Message); } }
    }
    class SlimLine { public SlimItem Item; public bool Done; }
}

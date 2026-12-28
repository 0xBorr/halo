using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace Halo
{
    // Everything here works on made-up programs and on folders this test makes itself, inside its own output folder. Nothing real is removed or uninstalled.
    static class CleanTest
    {
        static int good, bad; static StringBuilder o; static string own;
        static void Is(string what, bool ok) { if (ok) good++; else bad++; o.AppendLine((ok ? "ok    " : "FAIL ") + what); }
        static string Mine(string p) { if (own == null || !Fp.Under(p, own) || Fp.Same(p, own)) throw new InvalidOperationException("outside the folder of this test: " + p); return p; }
        static void Put(string f, int n) { Mine(f); Directory.CreateDirectory(Path.GetDirectoryName(f)); File.WriteAllBytes(f, new byte[n]); }
        static void Age(string f, int days) { Mine(f); var d = DateTime.UtcNow.AddDays(-days); if (Directory.Exists(f)) { Directory.SetCreationTimeUtc(f, d); Directory.SetLastWriteTimeUtc(f, d); } else { File.SetCreationTimeUtc(f, d); File.SetLastWriteTimeUtc(f, d); } }
        static Swept Wipe(string dir, DateTime? before, Func<bool> stop) { return CleanDisk.Clear(Mine(dir), before, null, stop); }
        static void Junction(string at, string to) { Mine(at); Mine(to); using (var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/c mklink /J \"" + at + "\" \"" + to + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })) { p.StandardOutput.ReadToEnd(); p.WaitForExit(); } }
        public static void Run()
        {
            good = bad = 0; o = new StringBuilder(); string root = Path.Combine(App.outDir, "made-up-" + Guid.NewGuid().ToString("N").Substring(0, 6)); Directory.CreateDirectory(root); own = root = Fp.Full(Path.GetFullPath(root));
            foreach (Action a in new Action[] { Guards, () => Disk(root), Plans, Kept, Matches, () => Left(root), Bloats, Streams, () => Cleaning(root), Pages }) try { a(); } catch (Exception e) { bad++; o.AppendLine("FAIL Exception: " + e); }
            try { Real(); } catch (Exception e) { bad++; o.AppendLine("FAIL Exception: " + e); }
            o.AppendLine(bad == 0 ? "ALL PASSED " + good : "FAILED " + bad + " of " + (good + bad)); File.WriteAllText(Path.Combine(App.outDir, "clean-check.txt"), o.ToString());
        }
        // Reads what is on this PC and only writes down how many, never which.
        static void Real()
        {
            var c = Stopwatch.StartNew(); var d = Uninst.Desktop(); var s = Uninst.FromStore(); var u = Usage.Read(); foreach (Prog p in d.Concat(s)) p.Used = Usage.Of(p, u); var may = d.Where(p => p.Kept == null).ToList();
            o.AppendLine("here: desktop " + d.Count + " (kept " + d.Count(p => p.Kept != null) + ", folder known " + d.Count(p => p.Location != "") + ", no way to remove " + may.Count(p => Uninst.How(p, File.Exists).Trouble != null) + ", quiet " + may.Count(p => Uninst.How(p, File.Exists).Quiet) + "), store " + s.Count + " (kept " + s.Count(p => p.Kept != null) + "), last used known " + d.Concat(s).Count(p => p.Used != null) + ", browsers " + FilmWeb.Browsers().Count + ", " + c.ElapsedMilliseconds + " ms"); Is("reading works", d.Count > 0);
        }
        static KeyValuePair<string, string>[] Of(string dir) { return new[] { new KeyValuePair<string, string>(dir, "Example Neighbour") }; }
        // Only asks the guard for its opinion about names; touches nothing.
        static void Guards()
        {
            var g = PathGuard.Real; Func<Environment.SpecialFolder, string> at = f => Environment.GetFolderPath(f); string pf = at(Environment.SpecialFolder.ProgramFiles), home = at(Environment.SpecialFolder.UserProfile), win = at(Environment.SpecialFolder.Windows), roam = at(Environment.SpecialFolder.ApplicationData), local = at(Environment.SpecialFolder.LocalApplicationData);
            foreach (string p in new[] { "", null, "C:", "C:\\", "D:\\", "\\\\server\\share\\x", "relative\\x", "C:\\a\\..\\b", win, win + "\\System32", win.ToUpperInvariant() + "\\", pf, at(Environment.SpecialFolder.ProgramFilesX86), pf + "\\Common Files", pf + "\\WindowsApps\\x", at(Environment.SpecialFolder.CommonApplicationData), home, Path.GetDirectoryName(home), home + "\\Documents\\Example", home + "\\Example", roam, roam + "\\Microsoft", local, local + "\\Packages\\x", "C:\\Exa*mple", "C:\\Example.", "C:\\x:stream" }) Is("refuses " + (p ?? "null"), g.Why(p, null) != null);
            Is("an own folder may go", g.Why(pf + "\\Example Studio Zz", null) == null && g.Why("\"" + pf.Replace('\\', '/') + "/Example Studio Zz/\"", null) == null && g.Why(roam + "\\Example Studio Zz", null) == null);
            string mine = pf + "\\Example Zz"; Is("shared: same", g.Why(mine, Of(mine)) != null); Is("shared: neighbour inside", g.Why(mine, Of(mine + "\\Other")) != null); Is("shared: inside neighbour", g.Why(mine + "\\Sub", Of(mine)) != null); Is("not shared: name begins the same", g.Why(mine, Of(mine + " Two")) == null); Is("Halo itself", g.Why(Config.Dir, null) != null);
        }
        static void Disk(string root)
        {
            string a = root + "\\disk", keep = root + "\\precious"; Put(keep + "\\photo.jpg", 5000); Put(a + "\\old.tmp", 1000); Put(a + "\\new.tmp", 2000); Put(a + "\\sub\\deep.tmp", 3000); Put(a + "\\busy.tmp", 400); Junction(a + "\\link", keep); foreach (string f in new[] { "\\old.tmp", "\\sub\\deep.tmp", "\\sub", "\\busy.tmp" }) Age(a + f, 5); Age(keep + "\\photo.jpg", 5);
            Is("junction made", CleanDisk.List(a).Exists(e => e.Name == "link" && e.Link)); Is("size leaves the link out", CleanDisk.Size(a, null).Bytes == 6400); Is("size of old ones", CleanDisk.Size(a, DateTime.UtcNow.AddDays(-2), null).Bytes == 4400); Is("size of a link is nothing", CleanDisk.Size(a + "\\link", null).Bytes == 0); Is("guard: link", PathGuard.Real.Why(a + "\\link", null) != null);
            Is("clearing a link does nothing", Wipe(a + "\\link", null, null).Files == 0 && File.Exists(keep + "\\photo.jpg"));
            Swept s; using (new FileStream(a + "\\busy.tmp", FileMode.Open, FileAccess.Read, FileShare.Read)) s = Wipe(a, DateTime.UtcNow.AddDays(-2), null);
            Is("old ones went", !File.Exists(a + "\\old.tmp") && !File.Exists(a + "\\sub\\deep.tmp")); Is("new and busy stayed: " + s.Files + " " + s.Busy, File.Exists(a + "\\new.tmp") && File.Exists(a + "\\busy.tmp") && s.Busy == 1 && s.Files == 2); Is("counted what went: " + s.Bytes, s.Bytes >= 4000 && s.Bytes <= 16384); Is("behind the link stayed", File.Exists(keep + "\\photo.jpg") && Directory.Exists(a + "\\link"));
            Is("stops when asked", Wipe(a, null, () => true).Files == 0 && File.Exists(a + "\\new.tmp")); Wipe(a, null, null); Is("everything, not the folder itself", Directory.Exists(a) && !File.Exists(a + "\\new.tmp") && File.Exists(keep + "\\photo.jpg"));
        }
        static Prog P(string name, string cmd, string quiet, string key, string hive) { return new Prog { Name = name, Command = cmd, Quiet = quiet ?? "", Key = key, Hive = hive }; }
        // Only works out which command would be used; starts nothing.
        static void Plans()
        {
            const string id = "{12345678-90AB-CDEF-1234-567890ABCDEF}", two = "C:\\Program Files\\Example Two\\unins000.exe"; string sys = Environment.SystemDirectory; Func<string, bool> all = f => f.EndsWith(".exe", StringComparison.OrdinalIgnoreCase), exact = f => f.Replace('/', '\\') == two; Plan p;
            p = Uninst.How(P("a", "MsiExec.exe /I" + id, null, id, "HKLM64"), all); Is("msi", p.File == sys + "\\msiexec.exe" && p.Args == "/X" + id + " /qn /norestart" && p.Quiet && p.Admin); var m = P("a", "", null, id, "HKCU"); m.Msi = true; p = Uninst.How(m, all); Is("msi without a command, own account", p.Trouble == null && p.Args.StartsWith("/X" + id) && !p.Admin);
            p = Uninst.How(P("b", "\"" + two + "\"", "\"" + two + "\" /SILENT", "b", "HKLM64"), exact); Is("quiet one first", p.Quiet && p.Admin && p.File == two && p.Args.Trim() == "/SILENT"); p = Uninst.How(P("b", two + " /x \"a b\"", null, "b", "HKLM64"), exact); Is("spaces without quotes", p.File == two && p.Args.Trim() == "/x \"a b\"" && !p.Quiet && !p.Admin);
            p = Uninst.How(P("b", "", "\"C:/Program Files/Example Two/unins000.exe\" /S", "b", "HKCU"), exact); Is("slashes the other way", p.File == two && p.Quiet && !p.Admin); p = Uninst.How(P("s", "\"C:\\Example\\steam.exe\" steam://uninstall/42", null, "Steam App 42", "HKLM64"), all); Is("steam", p.Args.Trim() == "steam://uninstall/42" && !p.Quiet); p = Uninst.How(P("r", "rundll32.exe \"C:\\Example\\x.dll\",Go", null, "r", "HKLM64"), all); Is("rundll32 from Windows", p.File == sys + "\\rundll32.exe");
            foreach (string x in new[] { "", "C:\\gone\\x.exe", "\\\\server\\x.exe", "x.bat", "other.exe" }) Is("no plan for \"" + x + "\"", Uninst.How(P("t", x, null, "t", "HKLM64"), f => false).Trouble != null);
        }
        static void Kept()
        {
            foreach (string n in new[] { "Microsoft Visual C++ 2015-2022 Redistributable (x64) - 14.40", "Microsoft .NET Runtime - 8.0.1 (x64)", "Microsoft Windows Desktop Runtime - 8.0.1 (x64)", "Microsoft Edge WebView2 Runtime", "Microsoft Edge Update", "Microsoft Edge", "Microsoft OneDrive", "NVIDIA Graphics Driver 600.1", "AMD Chipset Software", "Realtek Audio Driver", "Halo" }) Is("kept: " + n, Uninst.Keep(new Prog { Name = n }) != null);
            foreach (string n in new[] { "Halo Infinite", "Halo: The Master Chief Collection", "Driver Booster 11", "DriverEasy", "Screwdriver Studio", "Example Studio", "Mozilla Firefox (x64 en-US)", "Runtime Heroes" }) Is("may go: " + n, Uninst.Keep(new Prog { Name = n }) == null);
            foreach (string n in new[] { "Microsoft.WindowsStore", "Microsoft.DesktopAppInstaller", "Microsoft.SecHealthUI", "Microsoft.HEVCVideoExtension", "Microsoft.XboxIdentityProvider" }) Is("store kept: " + n, Uninst.KeepStore(n) != null); Is("store may go", Uninst.KeepStore("Example.Notes") == null && Uninst.KeepStore("Microsoft.BingNews") == null);
        }
        static void Matches()
        {
            Is("bare", Uninst.Bare("Example Studio 2026.1 (64-bit)") == "Example Studio" && Uninst.Bare("7-Zip 24.08 (x64)") == "7-Zip" && Uninst.Bare("Example\u2122 Tool") == "Example Tool" && Uninst.Bare("Portal 2") == "Portal 2");
            var l = new List<Prog> { new Prog { Name = "Example Studio 4.2.0 (x64)", Key = "a", Location = "C:\\Example\\Studio" }, new Prog { Name = "Example Game", Key = "Steam App 42" }, new Prog { Name = "Example Notes", Store = true, Family = "Example.Notes_abc" }, new Prog { Name = "Example Twin 1.0", Key = "c", Location = "C:\\Example\\T" }, new Prog { Name = "Example Twin 2.0", Key = "d", Location = "C:\\Example\\T" } };
            Is("by name", Uninst.Match("x.exe", "Example Studio", null, l) == l[0]); Is("steam", Uninst.Match("steam://rungameid/42", "x", null, l) == l[1]); Is("store", Uninst.Match("Example.Notes_abc!App", "x", null, l) == l[2]); Is("by its program", Uninst.Match("x", "Something else", "C:\\Example\\Studio\\bin\\s.exe", l) == l[0]); Is("two fit: no guess", Uninst.Match("x", "Example Twin", "C:\\Example\\T\\t.exe", l) == null); Is("nothing fits", Uninst.Match("x", "Unknown", null, l) == null && Uninst.Match("Other_abc!App", "Example Studio", null, l) == null);
            var v = new byte[72]; BitConverter.GetBytes(new DateTime(2026, 11, 3, 10, 0, 0).ToFileTime()).CopyTo(v, 60); Is("last used", Usage.When(v) == new DateTime(2026, 11, 3, 10, 0, 0) && Usage.When(new byte[72]) == null && Usage.When(new byte[4]) == null && Usage.When(null) == null && Usage.Turn("Uryyb.rkr") == "Hello.exe" && Usage.Say(DateTime.Now) == "used today" && Usage.Say(null) == "");
        }
        // Looks for leftovers in made-up folders. The recycle bin is replaced by a list, so nothing is moved.
        static void Left(string root)
        {
            string pf = root + "\\pf", ad = root + "\\ad"; var g = new PathGuard(); g.Roots.AddRange(new[] { pf, pf, ad }); g.Never.AddRange(new[] { pf, ad, root }); Put(pf + "\\Example Studio\\a.bin", 700); Put(pf + "\\Example Studio Tools\\b.bin", 1); Put(ad + "\\Example Studio\\save.dat", 300); Put(ad + "\\Example Works\\Example Studio\\x", 10); Put(ad + "\\Example Works\\Other\\y", 10); Put(root + "\\precious2\\p", 9); Junction(ad + "\\ExampleStudio", root + "\\precious2"); Put(root + "\\s\\Example Studio.lnk", 5);
            var gone = new Prog { Name = "Example Studio 4.2 (x64)", Maker = "Example Works, Inc.", Key = "a", Hive = "HKCU", Location = pf + "\\Example Studio" }; var links = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>(root + "\\s\\Example Studio.lnk", pf + "\\Example Studio\\gone.exe"), new KeyValuePair<string, string>(root + "\\s\\Other.lnk", "C:\\Example\\o.exe") }; var l = Leftover.Find(gone, new List<Prog>(), g, links);
            Is("finds four: " + string.Join(" | ", l.Select(r => r.Path)), l.Count == 4); var one = l.Find(r => r.Path == pf + "\\Example Studio"); Is("its own folder is certain", one != null && one.Sure && one.Ticked && one.Bytes == 700); var two = l.Find(r => r.Path == ad + "\\Example Studio"); Is("settings are not ticked", two != null && !two.Ticked && two.Bytes == 300); Is("maker's folder: only the part of this program", l.Exists(r => r.Path == ad + "\\Example Works\\Example Studio" && !r.Ticked) && !l.Exists(r => r.Path == ad + "\\Example Works")); Is("dead shortcut", l.Exists(r => r.Path.EndsWith(".lnk") && r.Ticked));
            var other = new List<Prog> { new Prog { Name = "Neighbour", Key = "b", Location = pf + "\\Example Studio\\Neighbour" } }; Is("shared with another program: not offered", !Leftover.Find(gone, other, g, null).Exists(r => r.Path == pf + "\\Example Studio")); Is("another version is still there: nothing", Leftover.Find(gone, new List<Prog> { new Prog { Name = "Example Studio 5.0", Key = "c" } }, g, null).Count == 0);
            gone.Location = pf; Is("whole program folder: never", !Leftover.Find(gone, new List<Prog>(), g, null).Exists(r => r.Path == pf)); var bin = Leftover.Bin; List<string> went = null; try { Leftover.Bin = x => { went = x; return null; }; string why = Leftover.Remove(new List<Rest> { one, two }, new List<Prog> { new Prog { Name = "New one", Location = pf + "\\Example Studio" } }, g); Is("judged again at the end", went != null && went.Count == 1 && went[0] == two.Path && why != null); } finally { Leftover.Bin = bin; }
        }
        static void Bloats()
        {
            var l = Bloat.From(new[] { "Microsoft.BingNews", "Microsoft.WindowsStore", "Microsoft.SecHealthUI", "Microsoft.DesktopAppInstaller", "Microsoft.GamingApp", "Microsoft.XboxGamingOverlay", "Microsoft.XboxIdentityProvider", "king.com.CandyCrushSaga", "MSTeams", "Example.Notes", "Microsoft.NET.Native.Runtime.2.2" }); Is("known ones: " + string.Join(",", l.Select(x => x.Id)), l.Select(x => x.Id).OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(new[] { "candy", "news", "teams-new", "xbox" }));
            Is("xbox: warned, not suggested", l.Any(x => x.Id == "xbox" && !x.Suggested && x.Warning.Contains("Game Pass"))); Is("complete", l.All(x => x.Name != "" && x.What != "" && x.Glyph.Length == 1)); Is("star", Bloat.Fits("*.CandyCrush*", "a.CandyCrushSoda") && !Bloat.Fits("Microsoft.People", "Microsoft.PeopleX"));
            Is("edge: only where Windows offers it", EdgeGone.Why(244, false, true).Contains("European") && EdgeGone.Why(176, false, true) == null && EdgeGone.Why(176, true, true) != null && EdgeGone.Why(176, false, false).Contains("another browser") && EdgeGone.Why(242, false, true) != null); Is("onedrive warnings", OneDrive.Warn(3, true).Contains("3 files") && OneDrive.Warn(0, true) != null && OneDrive.Warn(0, false) == null); Is("nothing real in a preview", Bloat.Find().Count == 0);
        }
        static void Streams()
        {
            var b = FilmWeb.Make("C:\\Example\\brave.exe"); var f = FilmWeb.Make("C:\\Example\\firefox.exe"); Is("never edge", FilmWeb.Make("C:\\Example\\msedge.exe") == null && FilmWeb.Make("C:\\Example\\iexplore.exe") == null); Is("edge as standard: another", FilmWeb.Choose(new List<StreamBrowser> { b, f }, "", "C:\\Example\\msedge.exe") == b); Is("the usual one", FilmWeb.Choose(new List<StreamBrowser> { b, f }, "", f.Exe) == f); Is("the chosen one", FilmWeb.Choose(new List<StreamBrowser> { b, f }, b.Exe, f.Exe) == b); Is("none", FilmWeb.Choose(new List<StreamBrowser>(), "", null) == null);
            Is("arguments", FilmWeb.Args(b, "https://www.netflix.com/") == "--app=https://www.netflix.com/" && FilmWeb.Args(f, "https://www.netflix.com/") == "-new-window https://www.netflix.com/"); Func<string, string> of = w => { var s = FilmWeb.Fits(w); return s == null ? "-" : s.Id; }; Is("windows", of("Brave._crx_www.netflix.com__") == "netflix" && of("Chrome.www.disneyplus.com_/.Default") == "disney" && of("www.primevideo.com_/") == "prime" && of("notnetflix.com") == "-" && of("netflix.com.example.org") == "-" && of("Brave") == "-" && of(null) == "-");
            Is("ids", FilmWeb.All.All(s => FilmWeb.Find(FilmWeb.IdOf(s)) == s && s.Url.StartsWith("https://")) && !FilmWeb.Is("Microsoft.X!App") && !FilmWeb.Is(null)); var was = FilmWeb.Browsers; var run = FilmWeb.Run; string ran = ""; try { FilmWeb.Browsers = () => new List<StreamBrowser> { b }; FilmWeb.Run = (e, a) => ran = e + " " + a; Is("opens", FilmWeb.Take("Halo.Stream.netflix!App") && ran == "C:\\Example\\brave.exe --app=https://www.netflix.com/" && !FilmWeb.Take("other")); } finally { FilmWeb.Browsers = was; FilmWeb.Run = run; }
            foreach (StreamTo s in FilmWeb.All) Is("drawing " + s.Id, Icons.Streamed(s) != null); var c = new Config(); Is("settings", c.Streaming.On.Contains("netflix")); c.Streaming = null; Is("never empty", c.Streaming.On != null && c.Streaming.Browser != null);
        }
        static void Cleaning(string root)
        {
            string u = root + "\\browser"; foreach (string f in new[] { "Default\\Cache\\a", "Default\\Code Cache\\b", "Default\\Network\\Cookies", "Default\\Login Data", "Default\\History", "Profile 1\\GPUCache\\c", "Other\\Cache\\d" }) Put(u + "\\" + f, 100); var l = CleanUp.Caches(u); Is("browser: only copies of pages", l.Count == 3 && l.All(x => x.EndsWith("Cache")) && !l.Any(x => x.Contains("Other")));
            string d = root + "\\dl"; Put(d + "\\setup.exe", 900); Put(d + "\\new.exe", 900); Put(d + "\\letter.pdf", 900); Age(d + "\\setup.exe", 40); Age(d + "\\letter.pdf", 40); Is("old installers", CleanUp.Old(d, DateTime.UtcNow.AddDays(-14)).Select(x => Fp.Name(x.Path)).SequenceEqual(new[] { "setup.exe" }) && CleanUp.Old("", DateTime.UtcNow).Count == 0);
            var ran = new List<string>(); Func<string, Swept, CleanKind> k = (id, s) => new CleanKind { Id = id, Name = id, Clear = stop => { ran.Add(id); return s; } }; var shut = k("shut", null); shut.Check = () => "Close Example first"; string said = CleanUp.Clean(new List<CleanKind> { k("one", new Swept { Bytes = 5 << 20, Files = 3, Busy = 2 }), shut }, new List<OldFile>(), x => { }, () => false); Is("says it: " + said, ran.SequenceEqual(new[] { "one" }) && said.StartsWith("Freed ") && said.Contains("3 files") && said.Contains("2 files were in use") && said.Contains("Close Example first")); Is("nothing", CleanUp.Say(new Swept(), 0) == "Nothing was cleared.");
            string b = root + "\\big"; Put(b + "\\films\\film.bin", 60 << 20); Put(b + "\\films\\small", 5000); Put(b + "\\x", 100); Junction(b + "\\loop", b); var big = CleanUp.Walk(b, () => false, x => { }); Is("biggest", big != null && big[0].Path == b + "\\films" && big[0].Dir && big.First(x => !x.Dir).Path.EndsWith("film.bin") && big.Count(x => !x.Dir) == 3); Is("stopped", CleanUp.Walk(b, () => true, x => { }) == null);
        }
        static void Pages() { foreach (string r in new[] { "Installed apps", "Free up space", "Biggest files and folders", "Apps that came with Windows", "Startup apps", "Optional features" }) Is("page for " + r, SetTable.Find("apps", r).Page == "apps"); Is("not offered for Windows itself", !Uninst.Offers(new AppItem { Name = "x", Id = "Microsoft.Windows.Explorer" }) && !Uninst.Offers(new AppItem { Name = "x", Id = "Halo.Stream.netflix!App" }) && Uninst.Offers(new AppItem { Name = "x", Id = "Example!App" })); }
    }

    // Pictures of the Apps page with made-up programs.
    static partial class SettingsTest
    {
        public static void CleanPics()
        {
            var find = Bloat.Find; var kinds = CleanUp.Kinds; var setups = CleanUp.Setups; var big = CleanUp.Biggest; var brow = FilmWeb.Browsers; var ready = FilmWeb.Ready; var all = Uninst.All;
            try
            {
                Bloat.Find = () => { var l = Bloat.From(new[] { "Microsoft.BingNews", "Clipchamp.Clipchamp", "Microsoft.GamingApp", "king.com.x", "Microsoft.YourPhone", "Microsoft.MicrosoftSolitaireCollection" }); l.Insert(0, new BloatItem { Id = "onedrive", Name = "OneDrive", Glyph = "\uE753", What = "Microsoft\u2019s online storage", Admin = true, Warning = OneDrive.Warn(214, true) }); return l; };
                CleanUp.Kinds = () => new List<CleanKind> { Kind("Temporary files", "Left by programs, and not touched for two days", 3100, true, null), Kind("Crash reports of programs", "Only useful for somebody who is looking for the cause of a crash", 210, true, null), Kind("Prepared graphics of games", "Games have to make them again: the first time they start slower and may stutter. Only useful when a game looks wrong.", 5400, false, null), Kind("Stored pages of Example Browser", "Copies of pages and pictures. Bookmarks, passwords, history and sign-ins stay.", 900, false, "Close Example Browser first"), new CleanKind { Name = "Old parts of Windows updates", What = "Windows\u2019 own cleaner takes them out. This can take a quarter of an hour. Windows asks for your permission.", Glyph = "\uE895", Admin = true, Unknown = true } };
                CleanUp.Setups = () => new List<OldFile> { new OldFile { Path = "C:\\Example\\ExampleStudioSetup-4.2-x64.exe", Bytes = 240 << 20, Date = new DateTime(2026, 3, 9) } }; CleanUp.Biggest = (r, s, t) => new List<Big> { new Big { Path = "D:\\Games\\Example Game", Bytes = 88L << 30, Dir = true }, new Big { Path = "D:\\Videos\\holiday.mp4", Bytes = 9L << 30 } };
                Uninst.All = () => { var l = all(); for (int i = 0; i < l.Count; i += 3) l[i].Used = DateTime.Now.AddDays(-i * 40); l.Add(new Prog { Name = "Example Runtime", Kept = "Other programs need this part" }); return l; };
                FilmWeb.Browsers = () => new List<StreamBrowser> { FilmWeb.Make("C:\\Example\\brave.exe"), FilmWeb.Make("C:\\Example\\firefox.exe") }; FilmWeb.Ready = b => false; CleanPage.Sample = true;
                foreach (int w in new[] { 1060, 560 }) { string t = w == 1060 ? "" : "-small"; int h = w == 1060 ? 900 : 760; foreach (var x in new[] { new { F = "installed", R = AppPages.Top }, new { F = "windows", R = AppPages.Came }, new { F = "space", R = AppPages.Free }, new { F = "startup", R = "Startup apps" } }) { var y = x; Shoot(w, h, "clean-" + y.F + t, v => v.Go("apps", y.R), "#8AB4FF"); } }
                var a = new Prog { Name = "Example Studio" }; Remover.Tab = "installed"; Remover.Jobs = new List<RemoveJob> { new RemoveJob { Name = "Example Studio", App = a, Done = true, State = "Gone" }, new RemoveJob { Name = "Example Player", Done = true, Why = "It was cancelled", State = "It was cancelled" } }; Remover.Rests = new List<Rest> { new Rest { Path = "C:\\Program Files\\Example Studio", What = "Program folder", App = "Example Studio", Bytes = 88 << 20, Sure = true, Ticked = true }, new Rest { Path = "C:\\Users\\Sam\\AppData\\Roaming\\Example Studio", What = "Settings and data. May hold saved games or accounts", App = "Example Studio", Bytes = 3 << 20 } }; Shoot(1060, 900, "clean-left", v => v.Go("apps", AppPages.Top), "#FFB28C"); Remover.Clear();
                Shoot(1060, 700, "clean-ask", v => { v.Go("apps", AppPages.Top); AppPages.Sure(new SetPage(v, "apps"), Uninst.All().Take(3).ToList()); }, "#8AB4FF");
            }
            finally { Bloat.Find = find; CleanUp.Kinds = kinds; CleanUp.Setups = setups; CleanUp.Biggest = big; FilmWeb.Browsers = brow; FilmWeb.Ready = ready; Uninst.All = all; CleanPage.Sample = false; Remover.Jobs = new List<RemoveJob>(); }
        }
        static CleanKind Kind(string n, string w, long mb, bool on, string no) { return new CleanKind { Name = n, What = w, Bytes = mb << 20, Tick = on, Check = no == null ? (Func<string>)null : () => no }; }
    }
}

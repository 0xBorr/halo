using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace Halo
{
    // Halo's terminal. Everything it needs is inside Halo.exe and is written to this user's own folder.
    // Windows Terminal learns about it through a fragment (Microsoft's way for programs to add a profile), so the user's own
    // settings, default profile, PowerShell profile and cmd are never changed. Without Windows Terminal it opens in the plain console.
    static class HaloTerm
    {
        internal const string Name = "Halo"; const string StoreApp = "Microsoft.WindowsTerminal_"; static readonly object gate = new object();
        static readonly string[] files = { "start.ps1", "banner.ps1", "halo.png", "banner.txt" };   // banner.txt is made by the script itself
        static string Local { get { return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); } }
        internal static string Folder(string local) { return Path.Combine(local, "Halo\\Terminal"); }
        internal static string Fragment(string local) { return Path.Combine(local, "Microsoft\\Windows Terminal\\Fragments\\Halo\\halo.json"); }
        static string Shell { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell\\v1.0\\powershell.exe"); } }

        // ---------------------------------------------------------------- what is written
        internal static string Line(string shell, string script) { return "\"" + shell + "\" " + Args(script); }
        // RemoteSigned is what Windows Server has as standard: scripts of this PC run, downloaded ones must be signed. It counts for this one window only.
        static string Args(string script) { return "-NoLogo -NoExit -ExecutionPolicy RemoteSigned -File \"" + script + "\""; }
        internal static string Json(string folder, string shell)
        {
            var p = new Dictionary<string, object> { { "name", Name }, { "commandline", Line(shell, Path.Combine(folder, "start.ps1")) }, { "icon", Path.Combine(folder, "halo.png") }, { "startingDirectory", "%USERPROFILE%" }, { "colorScheme", Name }, { "useAcrylic", true }, { "opacity", 88 }, { "padding", "16, 12, 16, 12" }, { "cursorShape", "bar" }, { "font", new Dictionary<string, object> { { "face", "Cascadia Mono" }, { "size", 11 } } } };
            var s = new Dictionary<string, object> { { "name", Name } }; string[] c = { "background", "#0B0E1A", "foreground", "#E8ECF6", "cursorColor", "#FFB28C", "selectionBackground", "#3A4672", "black", "#1B2036", "red", "#F2788C", "green", "#8FD9A8", "yellow", "#F5CF87", "blue", "#86A8F7", "purple", "#C3A3F5", "cyan", "#7FD3E0", "white", "#D7DDED", "brightBlack", "#6A769E", "brightRed", "#FF9AAA", "brightGreen", "#ABEBC0", "brightYellow", "#FFE0A6", "brightBlue", "#A8C4FF", "brightPurple", "#D9C2FF", "brightCyan", "#A3E6F0", "brightWhite", "#F6F8FD" };
            for (int i = 0; i < c.Length; i += 2) s[c[i]] = c[i + 1];
            return new JavaScriptSerializer().Serialize(new Dictionary<string, object> { { "profiles", new object[] { p } }, { "schemes", new object[] { s } } });
        }
        static void Put(string file, byte[] want)   // only when it is different, so nothing is written on most starts
        {
            if (File.Exists(file) && new FileInfo(file).Length == want.Length && File.ReadAllBytes(file).SequenceEqual(want)) return; Directory.CreateDirectory(Path.GetDirectoryName(file)); string t = file + ".new"; File.WriteAllBytes(t, want); if (File.Exists(file)) File.Delete(file); File.Move(t, file);
        }
        static byte[] Script(string s) { var e = new UTF8Encoding(true); return e.GetPreamble().Concat(e.GetBytes(s.Replace("\r\n", "\n").Replace("\n", "\r\n"))).ToArray(); }
        internal static void Write(string local)
        {
            string d = Folder(local); lock (gate) { Put(Path.Combine(d, "halo.png"), Convert.FromBase64String(TermFiles.Icon)); Put(Path.Combine(d, "banner.ps1"), Script(TermFiles.Banner)); Put(Path.Combine(d, "start.ps1"), Script(TermFiles.Start)); Put(Fragment(local), new UTF8Encoding(false).GetBytes(Json(d, Shell))); }
        }
        // Takes away exactly what Write made; a folder goes only when it is empty.
        internal static void Remove(string local)
        {
            string d = Folder(local), f = Fragment(local); lock (gate)
            {
                foreach (string x in files.SelectMany(n => new[] { Path.Combine(d, n), Path.Combine(d, n + ".new") }).Concat(new[] { f, f + ".new" })) if (File.Exists(x)) File.Delete(x);
                foreach (string x in new[] { d, Path.GetDirectoryName(d), Path.GetDirectoryName(f) }) if (Directory.Exists(x) && !Directory.EnumerateFileSystemEntries(x).Any()) Directory.Delete(x);
            }
        }
        public static void Forget(IInstallWindows w) { try { Remove(w.Local); } catch (Exception e) { Log.Write("terminal, remove: " + e.Message); } }
        // A while after the start, and after the switch in the settings was used. Windows Terminal reads fragments when it starts, so they have to be there early.
        public static void Begin()
        {
            if (App.Preview) return; bool own = Config.Now.Term.Own; ThreadPool.QueueUserWorkItem(delegate { try { if (own) Write(Local); else Remove(Local); } catch (Exception e) { Log.Write("terminal: " + e.Message); } });
        }

        // ---------------------------------------------------------------- opening
        internal static bool Plain(string t) { string n = Path.GetFileName((t ?? "").Trim().Trim('"')).ToLowerInvariant(); return n == "" || n == "wt" || n == "wt.exe"; }   // the setting was never changed
        static bool Mine { get { return Config.Now.Term.Own && Plain(Config.Now.Terminal); } }
        // From Apps.Open: the terminal in the dock, in search and behind Win+Enter all lead to Halo's. False: not a terminal, or switched off.
        public static bool Take(string id, string args)
        {
            if (id == null || !string.IsNullOrEmpty(args) || !Mine || !(id.StartsWith(StoreApp, StringComparison.OrdinalIgnoreCase) || Plain(id) && id != "")) return false; Open(null, false, null); return true;
        }
        static bool HasWt { get { try { return File.Exists(Path.Combine(Local, "Microsoft\\WindowsApps\\wt.exe")) || RunLine.Find("wt.exe") != null; } catch (Exception) { return false; } } }
        // A folder as one argument for wt: it splits at ; and a backslash before a quote would swallow the quote.
        internal static string Dir(string d) { d = (d ?? "").Replace("\"", "").Replace(";", "\\;"); return "\"" + (d.EndsWith("\\") ? d + "\\" : d) + "\""; }
        // What to start: program and arguments. As administrator only the looks are Halo's: a script that every program of this user could change is not run with those rights.
        internal static string[] Plan(bool wt, string folder, string shell, string dir, bool admin)
        {
            string script = Path.Combine(folder, "start.ps1"), run = admin ? "-NoLogo" : Args(script); if (!wt) return new[] { shell, run };
            return new[] { "wt.exe", "-p \"" + Name + "\" -d " + Dir(dir) + " \"" + shell + "\" " + (admin ? run : Args(script.Replace(";", "\\;"))) };
        }
        static void Start(string[] p, string dir, bool admin) { using (Process.Start(new ProcessStartInfo(p[0], p[1]) { UseShellExecute = true, WorkingDirectory = dir, Verb = admin ? "runas" : "" })) { } }
        // dir: null = the user's own folder. fail (on the UI thread) says why it did not work.
        public static void Open(string dir, bool admin, Action<string> fail)
        {
            if (App.Preview) return; string own = Config.Now.Terminal; bool mine = Mine; if (fail == null) fail = s => Log.Write("terminal: " + s); string at = string.IsNullOrEmpty(dir) ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) : dir;
            FileRun.Worker(delegate
            {
                if (!mine) { if (Plain(own)) { if (HasWt) Start(new[] { "wt.exe", "-d " + Dir(at) }, at, admin); else Start(new[] { Shell, "" }, at, admin); } else Start(new[] { own, "" }, at, admin); return; }
                try { Write(Local); } catch (Exception e) { Log.Write("terminal: " + e.Message); }
                if (!File.Exists(Path.Combine(Folder(Local), "start.ps1"))) { Start(new[] { Shell, "" }, at, admin); return; }
                if (HasWt) try { Start(Plan(true, Folder(Local), Shell, at, admin), at, admin); return; } catch (System.ComponentModel.Win32Exception e) { if (e.NativeErrorCode == 1223) return; Log.Write("Windows Terminal did not start: " + e.Message); }   // 1223: the user said no
                Start(Plan(false, Folder(Local), Shell, at, admin), at, admin);
            }, fail);
        }

        // One row for the settings, beside "Terminal".
        public static void Row(SetPage p)
        {
            p.Card(p.Switch("\uE756", "Halo terminal", "Halo\u2019s colours, banner and commands. Your own Windows Terminal settings stay as they are", () => Config.Now.Term.Own, v => { Config.Now.Term.Own = v; Config.Save(); Begin(); }));
        }

        static void Checks(Dictionary<string, Action> all) { all["terminal-check"] = Check; }
        static void Check()
        {
            var o = new StringBuilder(); int bad = 0; Action<string, bool> ok = (n, r) => { if (!r) bad++; o.AppendLine((r ? "ok    " : "FAIL  ") + n); };
            string local = Path.Combine(App.outDir, "terminal local"), d = Folder(local), f = Fragment(local); if (Directory.Exists(local)) Directory.Delete(local, true); Directory.CreateDirectory(Path.Combine(local, "Microsoft\\Windows Terminal\\Fragments\\Other")); Write(local);
            ok("the files are there", File.Exists(d + "\\start.ps1") && File.Exists(d + "\\banner.ps1") && File.Exists(d + "\\halo.png") && File.Exists(f)); ok("scripts say that they are UTF-8", File.ReadAllBytes(d + "\\start.ps1").Take(3).SequenceEqual(new byte[] { 0xEF, 0xBB, 0xBF }));
            var j = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(f)); var p = (Dictionary<string, object>)((System.Collections.IList)j["profiles"])[0]; ok("the profile points to the script", (string)p["name"] == "Halo" && ((string)p["commandline"]).Contains("\"" + d + "\\start.ps1\"") && !p.ContainsKey("updates") && (string)p["icon"] == d + "\\halo.png"); ok("nothing of the user is changed: only a profile and a colour scheme", j.Count == 2 && ((System.Collections.IList)j["schemes"]).Count == 1);
            DateTime t = new DateTime(2020, 1, 1); File.SetLastWriteTimeUtc(d + "\\start.ps1", t); Write(local); ok("nothing is written twice", File.GetLastWriteTimeUtc(d + "\\start.ps1") == t); File.WriteAllText(d + "\\start.ps1", "old"); Write(local); ok("an old script is replaced", new FileInfo(d + "\\start.ps1").Length > 2000);
            ok("folders as one argument", Dir("C:\\") == "\"C:\\\\\"" && Dir("C:\\a;b") == "\"C:\\a\\;b\"" && Dir("C:\\my files") == "\"C:\\my files\""); string[] w = Plan(true, d, "C:\\ps.exe", "C:\\x", false), a = Plan(true, d, "C:\\ps.exe", "C:\\x", true), c = Plan(false, d, "C:\\ps.exe", "C:\\x", false);
            ok("with Windows Terminal", w[0] == "wt.exe" && w[1].StartsWith("-p \"Halo\" -d \"C:\\x\" \"C:\\ps.exe\" -NoLogo -NoExit") && w[1].EndsWith("start.ps1\"")); ok("without it", c[0] == "C:\\ps.exe" && c[1].EndsWith("start.ps1\"")); ok("as administrator no script of the user", !a[1].Contains("start.ps1") && a[1].EndsWith("-NoLogo")); ok("a terminal of your own choice stays", Plain("wt.exe") && Plain("") && !Plain("C:\\x\\alacritty.exe"));
            File.WriteAllText(d + "\\mine.txt", "x"); Remove(local); ok("removing takes only its own files", !File.Exists(f) && !Directory.Exists(Path.GetDirectoryName(f)) && Directory.GetFiles(d).Length == 1 && Directory.Exists(Path.Combine(local, "Microsoft\\Windows Terminal\\Fragments\\Other"))); File.Delete(d + "\\mine.txt"); Remove(local); ok("and then nothing is left", !Directory.Exists(Path.GetDirectoryName(d)));
            string s = Path.Combine(App.outDir, "terminal-parse.ps1"); File.WriteAllText(s, "$e=$null; foreach($f in $args){ [void][Management.Automation.Language.Parser]::ParseFile($f,[ref]$null,[ref]$e); if($e.Count){ exit 1 } }; exit 0", Encoding.ASCII); Write(local);
            using (var q = Process.Start(new ProcessStartInfo(Shell, "-NoProfile -ExecutionPolicy RemoteSigned -File \"" + s + "\" \"" + d + "\\start.ps1\" \"" + d + "\\banner.ps1\"") { UseShellExecute = false, CreateNoWindow = true })) ok("both scripts are valid PowerShell", q.WaitForExit(30000) && q.ExitCode == 0);
            using (var q = Process.Start(new ProcessStartInfo(Shell, "-NoProfile -ExecutionPolicy RemoteSigned -File \"" + d + "\\banner.ps1\"") { UseShellExecute = false, CreateNoWindow = true })) ok("the banner can be drawn on this PC", q.WaitForExit(30000) && q.ExitCode == 0 && File.Exists(d + "\\banner.txt") && File.ReadAllText(d + "\\banner.txt").Contains("@UP@")); Remove(local);
            o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); File.WriteAllText(Path.Combine(App.outDir, "terminal-check.txt"), o.ToString());
        }
    }
}

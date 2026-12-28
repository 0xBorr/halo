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
        static readonly string[] files = { "start.ps1", "banner.ps1", "halo.png", "banner.txt", "banner-cmd.txt" };   // banner.txt is made by the script itself
        static string Local { get { return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); } }
        internal static string Folder(string local) { return Path.Combine(local, "Halo\\Terminal"); }
        internal static string Fragment(string local) { return Path.Combine(local, "Microsoft\\Windows Terminal\\Fragments\\Halo\\halo.json"); }
        static string Shell { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell\\v1.0\\powershell.exe"); } }

        static string Prompt { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe"); } } internal const string CmdName = "Halo Command Prompt";
        // /d: what other programs hang on every cmd stays out of this one. Nothing is changed for cmd itself, so other programs that use it notice nothing.
        static string CmdArgs(string script) { return "/d /k \"" + script + "\""; }
        static byte[] Batch(string s) { return Encoding.ASCII.GetBytes(s.Replace("\r\n", "\n").Replace("\n", "\r\n")); }
        // The picture with the facts of now, for cmd: UTF-16, which "type" prints right in every language of Windows.
        internal static string Fill(string banner, TimeSpan up, double used) { string t = (up.Days > 0 ? up.Days + (up.Days == 1 ? " day, " : " days, ") : "") + (up.Hours > 0 ? up.Hours + (up.Hours == 1 ? " hour, " : " hours, ") : "") + up.Minutes + (up.Minutes == 1 ? " min" : " mins"); return System.Text.RegularExpressions.Regex.Replace(banner.Replace("@UP@", t).Replace("@MEM@", used.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)), @"PowerShell \d+\.\d+", "Command Prompt"); }
        static void Picture(string d)
        {
            try
            {
                string f = Path.Combine(d, "banner.txt"); if (!File.Exists(f) || (DateTime.Now - File.GetLastWriteTime(f)).TotalDays > 1) using (var q = Process.Start(new ProcessStartInfo(Shell, "-NoProfile -ExecutionPolicy RemoteSigned -File \"" + Path.Combine(d, "banner.ps1") + "\"") { UseShellExecute = false, CreateNoWindow = true })) q.WaitForExit(8000);
                if (!File.Exists(f)) return; var m = new N.MEMSTAT { Len = (uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(N.MEMSTAT)) }; N.GlobalMemoryStatusEx(ref m); File.WriteAllText(Path.Combine(d, "banner-cmd.txt"), Fill(File.ReadAllText(f, Encoding.UTF8), TimeSpan.FromSeconds(Pulse.Seconds), (m.Total - m.Avail) / 1073741824.0), Encoding.Unicode);
            }
            catch (Exception e) { Log.Write("terminal, picture: " + e.Message); }
        }

        // ---------------------------------------------------------------- what is written
        internal static string Line(string shell, string script) { return "\"" + shell + "\" " + Args(script); }
        // RemoteSigned is what Windows Server has as standard: scripts of this PC run, downloaded ones must be signed. It counts for this one window only.
        static string Args(string script) { return "-NoLogo -NoExit -ExecutionPolicy RemoteSigned -File \"" + script + "\""; }
        internal static string Json(string folder, string shell)
        {
            var p = new Dictionary<string, object> { { "name", Name }, { "commandline", Line(shell, Path.Combine(folder, "start.ps1")) }, { "icon", Path.Combine(folder, "halo.png") }, { "startingDirectory", "%USERPROFILE%" }, { "colorScheme", Name }, { "useAcrylic", true }, { "opacity", 88 }, { "padding", "16, 12, 16, 12" }, { "cursorShape", "bar" }, { "rightClickContextMenu", Config.Now.Term.Menu }, { "experimental.rightClickContextMenu", Config.Now.Term.Menu }, { "font", new Dictionary<string, object> { { "face", "Cascadia Mono" }, { "size", 11 } } } };
            var q = new Dictionary<string, object>(p); q["name"] = CmdName; q["commandline"] = "\"" + Prompt + "\" " + CmdArgs(Path.Combine(folder, "start.cmd"));
            var s = new Dictionary<string, object> { { "name", Name } }; string[] c = { "background", "#0B0E1A", "foreground", "#E8ECF6", "cursorColor", "#FFB28C", "selectionBackground", "#3A4672", "black", "#1B2036", "red", "#F2788C", "green", "#8FD9A8", "yellow", "#F5CF87", "blue", "#86A8F7", "purple", "#C3A3F5", "cyan", "#7FD3E0", "white", "#D7DDED", "brightBlack", "#6A769E", "brightRed", "#FF9AAA", "brightGreen", "#ABEBC0", "brightYellow", "#FFE0A6", "brightBlue", "#A8C4FF", "brightPurple", "#D9C2FF", "brightCyan", "#A3E6F0", "brightWhite", "#F6F8FD" };
            for (int i = 0; i < c.Length; i += 2) s[c[i]] = c[i + 1];
            return new JavaScriptSerializer().Serialize(new Dictionary<string, object> { { "profiles", new object[] { p, q } }, { "schemes", new object[] { s } } });
        }
        static void Put(string file, byte[] want)   // only when it is different, so nothing is written on most starts
        {
            if (File.Exists(file) && new FileInfo(file).Length == want.Length && File.ReadAllBytes(file).SequenceEqual(want)) return; Directory.CreateDirectory(Path.GetDirectoryName(file)); string t = file + ".new"; File.WriteAllBytes(t, want); if (File.Exists(file)) File.Delete(file); File.Move(t, file);
        }
        static byte[] Script(string s) { var e = new UTF8Encoding(true); return e.GetPreamble().Concat(e.GetBytes(s.Replace("\r\n", "\n").Replace("\n", "\r\n"))).ToArray(); }
        internal static void Write(string local)
        {
            string d = Folder(local); lock (gate) { Put(Path.Combine(d, "halo.png"), Convert.FromBase64String(TermFiles.Icon)); Put(Path.Combine(d, "banner.ps1"), Script(TermFiles.Banner)); Put(Path.Combine(d, "start.ps1"), Script(TermFiles.Start)); for (int i = 0; i < TermFiles.Cmd.Length; i += 2) Put(Path.Combine(d, TermFiles.Cmd[i]), Batch(TermFiles.Cmd[i + 1])); Put(Fragment(local), new UTF8Encoding(false).GetBytes(Json(d, Shell))); }
        }
        // Takes away exactly what Write made; a folder goes only when it is empty.
        internal static void Remove(string local)
        {
            string d = Folder(local), f = Fragment(local); lock (gate)
            {
                foreach (string x in files.Concat(TermFiles.Cmd.Where((c, i) => i % 2 == 0)).SelectMany(n => new[] { Path.Combine(d, n), Path.Combine(d, n + ".new") }).Concat(new[] { f, f + ".new" })) if (File.Exists(x)) File.Delete(x);
                foreach (string x in new[] { d, Path.GetDirectoryName(d), Path.GetDirectoryName(f) }) if (Directory.Exists(x) && !Directory.EnumerateFileSystemEntries(x).Any()) Directory.Delete(x);
            }
        }
        public static void Forget(IInstallWindows w) { try { Remove(w.Local); } catch (Exception e) { Log.Write("terminal, remove: " + e.Message); } }
        // A while after the start, and after the switch in the settings was used. Windows Terminal reads fragments when it starts, so they have to be there early.
        public static void Begin()
        {
            if (App.Preview) return; bool own = Config.Now.Term.Own; ThreadPool.QueueUserWorkItem(delegate { try { if (own) { Write(Local); Picture(Folder(Local)); } else Remove(Local); } catch (Exception e) { Log.Write("terminal: " + e.Message); } });
        }

        // ---------------------------------------------------------------- opening
        internal static bool Plain(string t) { string n = Path.GetFileName((t ?? "").Trim().Trim('"')).ToLowerInvariant(); return n == "" || n == "wt" || n == "wt.exe"; }   // the setting was never changed
        static bool Mine { get { return Config.Now.Term.Own && Plain(Config.Now.Terminal); } }
        // From Apps.Open: the terminal in the dock, in search and behind Win+Enter all lead to Halo's. False: not a terminal, or switched off.
        public static bool Take(string id, string args)
        {
            if (id == null || !string.IsNullOrEmpty(args) || !Mine) return false; int k = Kind(id); if (k == 0) return false; Open(null, false, null, k == 2); return true;
        }
        // 1 PowerShell or Windows Terminal, 2 the command prompt, 0 something else. By name, by path, and by the ids that Windows gives them.
        internal static int Kind(string id)
        {
            if (string.IsNullOrEmpty(id)) return 0; if (id.StartsWith(StoreApp, StringComparison.OrdinalIgnoreCase) || Plain(id)) return 1; string sys = Environment.GetFolderPath(Environment.SpecialFolder.System), n = id.Trim().Trim('"').ToLowerInvariant(), file = n.Substring(n.LastIndexOf('\\') + 1), dir = n.Length > file.Length ? n.Substring(0, n.Length - file.Length - 1) : "";
            bool home = dir == "" || dir.StartsWith("{") || dir.StartsWith(sys.ToLowerInvariant()); if (!home) return 0; return file == "cmd" || file == "cmd.exe" ? 2 : file == "powershell" || file == "powershell.exe" ? 1 : 0;   // a cmd.exe in some other folder is somebody else's
        }
        // From the Run box, the search and the path bar of Files: only the bare name. With anything behind it, it is a command and goes to Windows as it is.
        public static bool TakeRun(string file, string args, string dir) { if (!string.IsNullOrEmpty((args ?? "").Trim()) || !Mine) return false; int k = Kind(file); if (k == 0) return false; Open(dir, false, null, k == 2); return true; }
        static bool HasWt { get { try { return File.Exists(Path.Combine(Local, "Microsoft\\WindowsApps\\wt.exe")) || RunLine.Find("wt.exe") != null; } catch (Exception) { return false; } } }
        // A folder as one argument for wt: it splits at ; and a backslash before a quote would swallow the quote.
        internal static string Dir(string d) { d = (d ?? "").Replace("\"", "").Replace(";", "\\;"); return "\"" + (d.EndsWith("\\") ? d + "\\" : d) + "\""; }
        // What to start: program and arguments. As administrator only the looks are Halo's: a script that every program of this user could change is not run with those rights.
        internal static string[] CmdPlan(bool wt, string folder, string prompt, string dir, bool admin)
        {
            string run = admin ? "/d" : CmdArgs(Path.Combine(folder, "start.cmd")); return wt ? new[] { "wt.exe", "-p \"" + CmdName + "\" -d " + Dir(dir) + " \"" + prompt + "\" " + run.Replace(";", "\\;") } : new[] { prompt, run };
        }
        internal static string[] Plan(bool wt, string folder, string shell, string dir, bool admin)
        {
            string script = Path.Combine(folder, "start.ps1"), run = admin ? "-NoLogo" : Args(script); if (!wt) return new[] { shell, run };
            return new[] { "wt.exe", "-p \"" + Name + "\" -d " + Dir(dir) + " \"" + shell + "\" " + (admin ? run : Args(script.Replace(";", "\\;"))) };
        }
        static void Start(string[] p, string dir, bool admin) { using (Process.Start(new ProcessStartInfo(p[0], p[1]) { UseShellExecute = true, WorkingDirectory = dir, Verb = admin ? "runas" : "" })) { } }
        // dir: null = the user's own folder. fail (on the UI thread) says why it did not work.
        public static void Open(string dir, bool admin, Action<string> fail) { Open(dir, admin, fail, false); }
        public static void Open(string dir, bool admin, Action<string> fail, bool cmd)
        {
            if (App.Preview) return; string own = Config.Now.Terminal; bool mine = Mine; if (fail == null) fail = s => Log.Write("terminal: " + s); string at = string.IsNullOrEmpty(dir) ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) : dir;
            FileRun.Worker(delegate
            {
                if (!mine) { if (Plain(own)) { if (HasWt) Start(new[] { "wt.exe", "-d " + Dir(at) }, at, admin); else Start(new[] { Shell, "" }, at, admin); } else Start(new[] { own, "" }, at, admin); return; }
                try { Write(Local); } catch (Exception e) { Log.Write("terminal: " + e.Message); }
                if (cmd && File.Exists(Path.Combine(Folder(Local), "start.cmd")))
                {
                    Picture(Folder(Local)); if (HasWt) try { Start(CmdPlan(true, Folder(Local), Prompt, at, admin), at, admin); return; } catch (System.ComponentModel.Win32Exception e) { if (e.NativeErrorCode == 1223) return; Log.Write("Windows Terminal did not start: " + e.Message); }
                    Start(CmdPlan(false, Folder(Local), Prompt, at, admin), at, admin); return;
                }
                if (!File.Exists(Path.Combine(Folder(Local), "start.ps1"))) { Start(new[] { Shell, "" }, at, admin); return; }
                if (HasWt) try { Start(Plan(true, Folder(Local), Shell, at, admin), at, admin); return; } catch (System.ComponentModel.Win32Exception e) { if (e.NativeErrorCode == 1223) return; Log.Write("Windows Terminal did not start: " + e.Message); }   // 1223: the user said no
                Start(Plan(false, Folder(Local), Shell, at, admin), at, admin);
            }, fail);
        }

        // One row for the settings, beside "Terminal".
        public static void Row(SetPage p)
        {
            p.Card(p.Switch("\uE756", "Halo terminal", "Halo\u2019s colours, banner and commands. Your own Windows Terminal settings stay as they are", () => Config.Now.Term.Own, v => { Config.Now.Term.Own = v; Config.Save(); Begin(); }), p.Switch("\uE765", "Everyday shortcuts in the terminal", "Ctrl + V pastes, T opens another tab, W closes it, F finds, A selects all. Ctrl + C copies what is selected", () => Config.Now.Term.Keys, v => { Config.Now.Term.Keys = v; Config.Save(); }), p.Switch("\uE8B0", "Menu under the right button", "Copy, paste and find. Off: a right-click pastes at once. Counts when you open the terminal again", () => Config.Now.Term.Menu, v => { Config.Now.Term.Menu = v; Config.Save(); Begin(); }));
        }

        static void Checks(Dictionary<string, Action> all) { all["terminal-check"] = Check; }
        static void Check()
        {
            var o = new StringBuilder(); int bad = 0; Action<string, bool> ok = (n, r) => { if (!r) bad++; o.AppendLine((r ? "ok    " : "FAIL  ") + n); };
            string local = Path.Combine(App.outDir, "terminal local"), d = Folder(local), f = Fragment(local); if (Directory.Exists(local)) Directory.Delete(local, true); Directory.CreateDirectory(Path.Combine(local, "Microsoft\\Windows Terminal\\Fragments\\Other")); Write(local);
            ok("the files are there", File.Exists(d + "\\start.ps1") && File.Exists(d + "\\banner.ps1") && File.Exists(d + "\\halo.png") && File.Exists(f)); ok("scripts say that they are UTF-8", File.ReadAllBytes(d + "\\start.ps1").Take(3).SequenceEqual(new byte[] { 0xEF, 0xBB, 0xBF }));
            var j = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(f)); var p = (Dictionary<string, object>)((System.Collections.IList)j["profiles"])[0]; ok("the profile points to the script", (string)p["name"] == "Halo" && ((string)p["commandline"]).Contains("\"" + d + "\\start.ps1\"") && !p.ContainsKey("updates") && (string)p["icon"] == d + "\\halo.png"); ok("nothing of the user is changed: only a profile and a colour scheme", j.Count == 2 && ((System.Collections.IList)j["schemes"]).Count == 1);
            DateTime t = new DateTime(2020, 1, 1); File.SetLastWriteTimeUtc(d + "\\start.ps1", t); Write(local); ok("nothing is written twice", File.GetLastWriteTimeUtc(d + "\\start.ps1") == t); File.WriteAllText(d + "\\start.ps1", "old"); Write(local); ok("an old script is replaced", new FileInfo(d + "\\start.ps1").Length > 2000);
            TermKeys.Check(ok); ok("a menu under the right button, for cmd too", ((System.Collections.IList)j["profiles"]).Count == 2 && true.Equals(p["rightClickContextMenu"]) && true.Equals(((Dictionary<string, object>)((System.Collections.IList)j["profiles"])[1])["rightClickContextMenu"]));
            ok("folders as one argument", Dir("C:\\") == "\"C:\\\\\"" && Dir("C:\\a;b") == "\"C:\\a\\;b\"" && Dir("C:\\my files") == "\"C:\\my files\""); string[] w = Plan(true, d, "C:\\ps.exe", "C:\\x", false), a = Plan(true, d, "C:\\ps.exe", "C:\\x", true), c = Plan(false, d, "C:\\ps.exe", "C:\\x", false);
            ok("with Windows Terminal", w[0] == "wt.exe" && w[1].StartsWith("-p \"Halo\" -d \"C:\\x\" \"C:\\ps.exe\" -NoLogo -NoExit") && w[1].EndsWith("start.ps1\"")); ok("without it", c[0] == "C:\\ps.exe" && c[1].EndsWith("start.ps1\"")); ok("as administrator no script of the user", !a[1].Contains("start.ps1") && a[1].EndsWith("-NoLogo")); ok("a terminal of your own choice stays", Plain("wt.exe") && Plain("") && !Plain("C:\\x\\alacritty.exe"));
            ok("cmd is known by name, path and id", Kind("cmd") == 2 && Kind("CMD.EXE") == 2 && Kind(Prompt) == 2 && Kind("{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\\cmd.exe") == 2 && Kind("powershell") == 1 && Kind("D:\\tools\\cmd.exe") == 0 && Kind("notepad") == 0);
            ok("the files of the command prompt", TermFiles.Cmd.Where((c0, i) => i % 2 == 0).All(n => File.Exists(Path.Combine(d, n)))); string[] cw = CmdPlan(true, d, "C:\\cmd.exe", "C:\\x", false); ok("cmd in Windows Terminal", cw[0] == "wt.exe" && cw[1].Contains("\"C:\\cmd.exe\" /d /k \"") && cw[1].EndsWith("start.cmd\"")); ok("the facts of now", Fill("@UP@|@MEM@|PowerShell 5.1", new TimeSpan(1, 2, 3, 0), 4.25).StartsWith("1 day, 2 hours, 3 mins|4.") && Fill("PowerShell 5.1", TimeSpan.Zero, 0) == "Command Prompt");
            using (var q = Process.Start(new ProcessStartInfo(Prompt, "/d /c \"\"" + d + "\\start.cmd\" & set HALO_\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })) { string said = q.StandardOutput.ReadToEnd(); ok("the command prompt starts on this PC", q.WaitForExit(15000) && said.Contains("HALO_DIR=") && said.Contains("HALO_ARROW=>")); }
            File.WriteAllText(d + "\\mine.txt", "x"); Remove(local); ok("removing takes only its own files", !File.Exists(f) && !Directory.Exists(Path.GetDirectoryName(f)) && Directory.GetFiles(d).Length == 1 && Directory.Exists(Path.Combine(local, "Microsoft\\Windows Terminal\\Fragments\\Other"))); File.Delete(d + "\\mine.txt"); Remove(local); ok("and then nothing is left", !Directory.Exists(Path.GetDirectoryName(d)));
            string s = Path.Combine(App.outDir, "terminal-parse.ps1"); File.WriteAllText(s, "$e=$null; foreach($f in $args){ [void][Management.Automation.Language.Parser]::ParseFile($f,[ref]$null,[ref]$e); if($e.Count){ exit 1 } }; exit 0", Encoding.ASCII); Write(local);
            using (var q = Process.Start(new ProcessStartInfo(Shell, "-NoProfile -ExecutionPolicy RemoteSigned -File \"" + s + "\" \"" + d + "\\start.ps1\" \"" + d + "\\banner.ps1\"") { UseShellExecute = false, CreateNoWindow = true })) ok("both scripts are valid PowerShell", q.WaitForExit(30000) && q.ExitCode == 0);
            using (var q = Process.Start(new ProcessStartInfo(Shell, "-NoProfile -ExecutionPolicy RemoteSigned -File \"" + d + "\\banner.ps1\"") { UseShellExecute = false, CreateNoWindow = true })) ok("the banner can be drawn on this PC", q.WaitForExit(30000) && q.ExitCode == 0 && File.Exists(d + "\\banner.txt") && File.ReadAllText(d + "\\banner.txt").Contains("@UP@")); Remove(local);
            o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); File.WriteAllText(Path.Combine(App.outDir, "terminal-check.txt"), o.ToString());
        }
    }
}

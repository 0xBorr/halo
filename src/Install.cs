using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Linq; using System.Reflection; using System.Runtime.InteropServices; using System.Security.Cryptography; using System.Security.Principal; using System.Text; using System.Threading; using System.Web.Script.Serialization; using Microsoft.Win32;
namespace Halo
{
    // Everything that installing changes outside its own folder goes through here, so that the tests can use an invented Windows. Only the current user's part of the registry.
    public interface IInstallWindows
    {
        object Get(string key, string name); void Set(string key, string name, object value); void Drop(string key, string name); void DropTree(string key); bool Has(string key); bool Empty(string key);
        string Local { get; } string Menu { get; }                       // where programs of this user live; the Start menu's folder
        void Link(string file, string target, string args, string about);
        bool Stop(string exe);                                           // asks the Halo in that file to quit and waits. False: it is still there
        void Start(string exe, string args); void Settled();             // Settled: tells Windows that folders, PATH and such changed
    }

    class RealWindows : IInstallWindows
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, string l, uint f, uint ms, out IntPtr r);
        [DllImport("shell32.dll")] static extern void SHChangeNotify(int e, uint f, IntPtr a, IntPtr b);
        static void Guard() { if (App.Preview) throw new InvalidOperationException("not in a preview"); }
        public static bool Expands(string s) { return s != null && System.Text.RegularExpressions.Regex.IsMatch(s, "%[A-Za-z]{2,}%"); }
        public object Get(string key, string name) { using (var k = Registry.CurrentUser.OpenSubKey(key)) return k == null ? null : k.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames); }
        public void Set(string key, string name, object v) { Guard(); using (var k = Registry.CurrentUser.CreateSubKey(key)) k.SetValue(name, v, v is int ? RegistryValueKind.DWord : key == "Environment" || Expands(v as string) ? RegistryValueKind.ExpandString : RegistryValueKind.String); }
        public void Drop(string key, string name) { Guard(); using (var k = Registry.CurrentUser.OpenSubKey(key, true)) if (k != null) k.DeleteValue(name, false); }
        public void DropTree(string key) { Guard(); if (key.Length < 12 || key.IndexOf('\\') < 0) throw new ArgumentException(key); Registry.CurrentUser.DeleteSubKeyTree(key, false); }
        public bool Has(string key) { using (var k = Registry.CurrentUser.OpenSubKey(key)) return k != null; }
        public bool Empty(string key) { using (var k = Registry.CurrentUser.OpenSubKey(key)) return k != null && k.SubKeyCount == 0 && k.ValueCount == 0; }
        public string Local { get { return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); } }
        public string Menu { get { return Environment.GetFolderPath(Environment.SpecialFolder.Programs); } }
        public void Link(string file, string target, string args, string about)
        {
            Guard(); dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); dynamic l = sh.CreateShortcut(file);
            l.TargetPath = target; l.Arguments = args ?? ""; l.WorkingDirectory = Path.GetDirectoryName(target); l.IconLocation = target + ",0"; l.Description = about; l.Save();
        }
        static List<Process> At(string exe)
        {
            var l = new List<Process>(); int me = Process.GetCurrentProcess().Id;
            foreach (Process p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe))) { string path, id; N.Process((uint)p.Id, out path, out id); if (p.Id != me && string.Equals(path, exe, StringComparison.OrdinalIgnoreCase)) l.Add(p); else p.Dispose(); } return l;
        }
        public bool Stop(string exe)
        {
            Guard(); if (At(exe).Count == 0) return true; EventWaitHandle q; if (EventWaitHandle.TryOpenExisting("Local\\HaloQuit", out q)) using (q) q.Set();
            for (int i = 0; i < 80; i++) { Thread.Sleep(250); if (At(exe).Count == 0) return true; }
            foreach (Process p in At(exe)) using (p) try { p.Kill(); p.WaitForExit(3000); } catch (Exception e) { Log.Write("install, stop: " + e.Message); }   // hanging: Halo and its watcher together, so nothing starts it again
            return At(exe).Count == 0;
        }
        public void Start(string exe, string args) { Guard(); using (Process.Start(new ProcessStartInfo(exe, args ?? "") { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe) })) { } }
        public void Settled() { if (App.Preview) return; IntPtr r; SendMessageTimeout(new IntPtr(0xFFFF), 0x1A, IntPtr.Zero, "Environment", 2, 400, out r); SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero); }
    }

    // Puts Halo on a PC for one user, without an administrator, and takes it off again.
    public static class Install
    {
        public static IInstallWindows Win = new RealWindows();
        const string Entry = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Halo", Runs = @"Software\Microsoft\Windows\CurrentVersion\Run", Classes = @"Software\Classes";
        // Discord and others take a program called Halo.exe for the game, so on other PCs it is called HaloOS.exe. An older install is renamed by its next update.
        internal const string Old = "Halo.exe", New = "HaloOS.exe";
        internal static bool Has(string dir) { return File.Exists(Path.Combine(dir, New)) || File.Exists(Path.Combine(dir, Old)); }
        public static string ExeIn(string dir) { string a = Path.Combine(dir, New), b = Path.Combine(dir, Old); return !File.Exists(a) && (File.Exists(b) || Workshop(dir)) ? b : a; }
        static bool Ours(string cmd) { return cmd != null && (cmd.IndexOf("\\" + Old + "\" --files", StringComparison.OrdinalIgnoreCase) >= 0 || cmd.IndexOf("\\" + New + "\" --files", StringComparison.OrdinalIgnoreCase) >= 0); }
        public static string Me { get { return Assembly.GetExecutingAssembly().Location; } }
        public static string Usual { get { return Path.Combine(Win.Local, "Programs\\Halo"); } }
        static string Trim(string d) { return (d ?? "").TrimEnd('\\'); }
        static bool Same(string a, string b) { return string.Equals(Trim(a), Trim(b), StringComparison.OrdinalIgnoreCase); }

        // The folder of the Halo that runs now. With two on one PC, this is the one that somebody uses.
        public static string Running()
        {
            if (App.Preview) return null; int me = Process.GetCurrentProcess().Id; foreach (string n in new[] { New, Old }) foreach (Process p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(n))) using (p) try { string path, id; if (p.Id == me) continue; N.Process((uint)p.Id, out path, out id); string d = string.IsNullOrEmpty(path) ? null : Path.GetDirectoryName(path); if (d != null && File.Exists(Path.Combine(d, "halo.json")) && Has(d)) return Trim(d); } catch (Exception) { }
            return null;
        }
        // The folder of the Halo that is already on this PC, or null. One in another place than usual (its settings are beside it) counts just as much, and is never moved.
        public static string Target;   // the Halo that asked for the update, or the one that is running
        public static string Found()
        {
            if (Target != null && Has(Target)) return Trim(Target);
            string d = Win.Get(Entry, "InstallLocation") as string; if (!string.IsNullOrEmpty(d) && Has(d)) return Trim(d);
            string run = (Win.Get(Runs, "Halo") as string ?? "").Trim(); if (run.StartsWith("\"") && run.IndexOf('"', 1) > 0) run = run.Substring(1, run.IndexOf('"', 1) - 1);
            try { if (run != "" && File.Exists(run) && File.Exists(Path.Combine(Path.GetDirectoryName(run), "halo.json"))) return Trim(Path.GetDirectoryName(run)); } catch (ArgumentException) { }
            return Has(Usual) ? Usual : null;
        }
        // Does the program in this file already stand where it belongs? Otherwise it is a download that wants to be installed.
        public static bool AtHome(string exe)
        {
            string dir = Path.GetDirectoryName(exe); if (Path.GetFileName(exe).StartsWith("HaloSetup", StringComparison.OrdinalIgnoreCase)) return false;
            return File.Exists(Path.Combine(dir, "halo.json")) || Same(dir, Usual) || Same(dir, Win.Get(Entry, "InstallLocation") as string);
        }
        public static string Version(string exe) { try { return File.GetLastWriteTime(exe).ToString("yyyy.M.d"); } catch (Exception) { return "1.0"; } }
        // Why this PC cannot have it, or null. note: works, but worth knowing.
        public static string Refuse(int build, bool x64, bool admin, out string note)
        {
            note = build < 22000 ? "Halo is made for Windows 11. On Windows 10 it runs, but some parts look plainer or are missing." : admin ? "This was started as administrator. Halo is meant for your own account: if somebody else\u2019s password was needed for that, close this and open it in the normal way." : null;
            return !x64 ? "Halo needs a 64-bit Windows." : build < 17763 ? "This Windows is too old for Halo. It needs Windows 11, or Windows 10 of 2018 or later." : null;
        }
        public static int Build { get { try { using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion")) return int.Parse((string)k.GetValue("CurrentBuildNumber")); } catch (Exception) { return 22000; } } }
        public static bool Admin { get { using (var i = WindowsIdentity.GetCurrent()) return new WindowsPrincipal(i).IsInRole(WindowsBuiltInRole.Administrator); } }

        static string Sum(string f) { using (var s = File.OpenRead(f)) using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(s)); }
        // Copies the program in from; an older one steps aside until the new one has been checked, and comes back when something fails. Settings and notes are never touched. Slow: not on the UI thread.
        public static string Put(string from, Action<string> say)
        {
            string old = Found(), dir = old ?? Usual, exe = Path.Combine(dir, Workshop(dir) ? Old : New), was = ExeIn(dir), aside = Path.Combine(dir, "Halo-before.bak"); if (string.Equals(from, exe, StringComparison.OrdinalIgnoreCase)) return dir;
            say(old == null ? "Making its folder" : "Closing the Halo that is running"); Directory.CreateDirectory(dir); if (File.Exists(was) && !Win.Stop(was) || was != exe && File.Exists(exe) && !Win.Stop(exe)) throw new IOException("Halo is still running. Sign out and in again, then try once more.");
            var room = new DriveInfo(Path.GetPathRoot(dir)); if (room.IsReady && room.AvailableFreeSpace < 60L << 20) throw new IOException("There is not enough space on the disk.");
            say("Copying Halo"); bool had = File.Exists(was); if (had) { if (File.Exists(aside)) File.Delete(aside); File.Move(was, aside); if (File.Exists(exe)) File.Delete(exe); }
            try { using (var a = File.OpenRead(from)) using (var b = File.Create(exe)) a.CopyTo(b); if (Sum(from) != Sum(exe)) throw new IOException("The copy is not the same as the original."); }
            catch { try { if (File.Exists(exe)) File.Delete(exe); if (had) File.Move(aside, was); } catch (Exception e) { Log.Write("install, back: " + e.Message); } throw; }
            say("Telling Windows about it"); if (had && was != exe) Renamed(dir); Know(dir, from); if (had) try { File.Delete(aside); } catch (Exception) { } return dir;
        }
        // The record of the folders names the program too, otherwise folders would point to a file that is gone.
        static void Renamed(string dir) { try { string f = Path.Combine(dir, "takeover.json"); if (File.Exists(f)) File.WriteAllText(f, File.ReadAllText(f).Replace("\\" + Old, "\\" + New)); } catch (Exception e) { Log.Write("install, folders: " + e.Message); } }
        static void Know(string dir, string from)
        {
            string exe = ExeIn(dir); if (string.IsNullOrEmpty(Win.Get(Entry, "InstallDate") as string)) Win.Set(Entry, "InstallDate", DateTime.Now.ToString("yyyyMMdd"));
            foreach (var x in new Dictionary<string, object> { { "DisplayName", "Halo" }, { "DisplayIcon", exe + ",0" }, { "DisplayVersion", Version(from) }, { "Publisher", "Halo" }, { "InstallLocation", dir }, { "UninstallString", "\"" + exe + "\" --uninstall" }, { "NoModify", 1 }, { "NoRepair", 1 }, { "EstimatedSize", (int)(new FileInfo(exe).Length / 1024) } }) Win.Set(Entry, x.Key, x.Value);
            if (!File.Exists(Path.Combine(dir, "halo.json")) || Win.Get(Runs, "Halo") != null) { if (Win is RealWindows) Autostart.Register(exe); else Win.Set(Runs, "Halo", Autostart.Command(exe)); }   // somebody who switched it off keeps it off
            try { Win.Link(Path.Combine(Win.Menu, "Halo.lnk"), exe, "", "The Halo desktop"); } catch (Exception e) { Log.Write("install, Start menu: " + e.Message); }
            Command(dir); Win.Settled();
        }
        // The "halo" command for the terminal and the Run box. An existing one stays as it is.
        const string Cmd = "@echo off\r\nset \"HALO=%~dp0..\\HaloOS.exe\"\r\nif not exist \"%HALO%\" set \"HALO=%~dp0..\\Halo.exe\"\r\nif not exist \"%HALO%\" (echo Halo is not here any more. & exit /b 1)\r\nif /i \"%~1\"==\"windows\" (start \"\" /wait \"%HALO%\" --windows & echo Windows is as it was. \"halo on\" brings Halo back. & exit /b)\r\nif /i \"%~1\"==\"on\" (start \"\" \"%HALO%\" --on & echo Halo is starting. & exit /b)\r\nif /i \"%~1\"==\"settings\" (start \"\" \"%HALO%\" --settings %2 & exit /b)\r\nif /i \"%~1\"==\"files\" (start \"\" \"%HALO%\" --files %2 & exit /b)\r\nif /i \"%~1\"==\"update\" (start \"\" \"%HALO%\" --settings update & exit /b)\r\nif /i \"%~1\"==\"style\" (start \"\" \"%HALO%\" --settings look & exit /b)\r\nif /i \"%~1\"==\"restart\" (start \"\" /wait \"%HALO%\" --quit & timeout /t 3 /nobreak >nul & start \"\" \"%HALO%\" & echo Halo is starting again. & exit /b)\r\nif /i \"%~1\"==\"setup\" (start \"\" \"%HALO%\" --setup & exit /b)\r\nif /i \"%~1\"==\"uninstall\" (start \"\" \"%HALO%\" --uninstall & exit /b)\r\necho halo windows     give everything back to Windows and turn Halo off\r\necho halo on          let Halo take over again\r\necho halo settings    open the settings\r\necho halo files       open your files\r\necho halo style       choose another look\r\necho halo update      look for a new version\r\necho halo restart     close Halo and start it again\r\necho halo setup       run the setup screen again\r\necho halo uninstall   remove Halo (asks first)\r\n";
        // At every start: a terminal that Halo opens knows the command at once, also right after installing, when Windows itself has not told the running programs yet.
        public static void Ready()
        {
            if (App.Preview) return; string dir = Config.Dir.TrimEnd('\\'), bin = Path.Combine(dir, "bin"); try { if (!File.Exists(Path.Combine(bin, "halo.cmd"))) { Command(dir); Win.Settled(); } } catch (Exception e) { Log.Write("halo command: " + e.Message); }
            string p = Environment.GetEnvironmentVariable("PATH") ?? ""; if (!p.Split(';').Any(x => Same(x.TrimEnd('\\'), bin))) Environment.SetEnvironmentVariable("PATH", p.TrimEnd(';') + ";" + bin);
        }
        static void Command(string dir)
        {
            string bin = Path.Combine(dir, "bin"), f = Path.Combine(bin, "halo.cmd"); if (File.Exists(Path.Combine(bin, "lib\\halo.ps1"))) return;
            try { Directory.CreateDirectory(bin); File.WriteAllText(f, Cmd, Encoding.ASCII); string p = Win.Get("Environment", "Path") as string ?? ""; if (!p.Split(';').Any(x => Same(x, bin))) Win.Set("Environment", "Path", p == "" || p.EndsWith(";") ? p + bin : p + ";" + bin); } catch (Exception e) { Log.Write("install, command: " + e.Message); }
        }

        // ---------------------------------------------------------------- folders from other programs open in Halo. The same record that "halo on" writes and Takeover reads.
        static string OpenWith(string exe) { return "\"" + exe + "\" --files \"%1\""; }
        public static bool FoldersOn(string dir) { try { return File.Exists(Path.Combine(dir, "takeover.json")) && File.ReadAllText(Path.Combine(dir, "takeover.state")).Trim() == "on"; } catch (Exception) { return false; } }
        // Returns null when it is done, otherwise why not. Takeover.Apply does the rest, only while Halo runs.
        public static string Folders(string dir, bool on)
        {
            string record = Path.Combine(dir, "takeover.json"), state = Path.Combine(dir, "takeover.state"); if (!on) { if (File.Exists(state)) File.WriteAllText(state, "off"); return null; }
            foreach (string c in new[] { "Directory", "Drive" }) if (!string.IsNullOrEmpty(Win.Get(Classes + "\\" + c + @"\shell\open\command", "DelegateExecute") as string)) return "Another file manager is already in that place";
            if (!File.Exists(record))
            {
                string open = OpenWith(ExeIn(dir)); var values = new List<object>(); var made = new List<string>();
                foreach (var w in new[] { new[] { @"\Directory\shell\open\command", open }, new[] { @"\Drive\shell\open\command", open }, new[] { @"\Directory\shell", "open" }, new[] { @"\Drive\shell", "open" } })   // the command first: the default never points to nothing
                {
                    string key = Classes + w[0], old = Win.Get(key, "") as string; if (old != null && Ours(old)) old = null;
                    values.Add(new Dictionary<string, object> { { "key", key }, { "name", "" }, { "set", w[1] }, { "had", old != null }, { "old", old }, { "kind", RealWindows.Expands(old) ? "ExpandString" : "String" } });
                    for (string p = key; p != Classes; p = p.Substring(0, p.LastIndexOf('\\'))) if (!Win.Has(p) && !made.Contains(p)) made.Add(p);
                }
                File.WriteAllText(record, new JavaScriptSerializer().Serialize(new Dictionary<string, object> { { "version", 1 }, { "date", DateTime.Now.ToString("s") }, { "values", values }, { "made", made } }));
            }
            File.WriteAllText(state, "on"); return null;
        }

        // ---------------------------------------------------------------- back to plain Windows
        public class Undone { public readonly List<string> Did = new List<string>(), Failed = new List<string>(); }
        static void Step(Undone u, string what, Action a) { try { a(); u.Did.Add(what); } catch (Exception e) { u.Failed.Add(what); Log.Write("restore, " + what + ": " + e.Message); } }
        // live: what only the running system can do (taskbar, screen, colours). Null in the tests.
        public static Undone Restore(string dir, Action live)
        {
            var u = new Undone(); string exe = ExeIn(dir), json = Path.Combine(dir, "halo.json");
            Step(u, "Folders open in File Explorer", () => { Folders(dir, false); });
            Step(u, "Halo is closed", () => { if (!Win.Stop(exe)) throw new IOException("still running"); });
            Step(u, "Halo no longer starts with Windows", () => { Win.Drop(Runs, "Halo"); if (live != null) Autostart.Remove(); if (File.Exists(json)) { string t = File.ReadAllText(json), n = System.Text.RegularExpressions.Regex.Replace(t, "(\"AutoStart\"\\s*:\\s*)true", "${1}false"); if (n != t) File.WriteAllText(json, n); } });
            if (live != null) Step(u, "The Windows taskbar, colours and screen saver are back", live);
            Step(u, "Folder settings are as before", () => { GiveFolders(dir); });
            return u;
        }
        static void GiveFolders(string dir)
        {
            string record = Path.Combine(dir, "takeover.json"); var made = new List<string>();
            if (File.Exists(record))
            {
                var d = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(record)); foreach (object s in (System.Collections.IEnumerable)d["made"]) made.Add((string)s);
                foreach (Dictionary<string, object> v in ((System.Collections.IEnumerable)d["values"]).Cast<Dictionary<string, object>>().Reverse()) { string key = (string)v["key"], name = (string)v["name"]; if (!key.StartsWith(Classes + "\\", StringComparison.OrdinalIgnoreCase) || !v["set"].Equals(Win.Get(key, name))) continue; if ((bool)v["had"]) Win.Set(key, name, v["old"] as string ?? ""); else Win.Drop(key, name); }
            }
            foreach (string c in new[] { "Directory", "Drive" })   // whatever still points to Halo goes, record or not
            {
                string shell = Classes + "\\" + c + "\\shell", cmd = shell + @"\open\command"; string now = Win.Get(cmd, "") as string; if (now == null || !Ours(now)) continue;
                if ((Win.Get(shell, "") as string) == "open") Win.Drop(shell, ""); Win.Drop(cmd, ""); made.AddRange(new[] { cmd, shell + "\\open", shell });
            }
            foreach (string k in made.Distinct().Where(k => k.StartsWith(Classes + "\\", StringComparison.OrdinalIgnoreCase)).OrderByDescending(k => k.Length)) if (Win.Empty(k)) Win.DropTree(k);
            if (File.Exists(record)) File.Delete(record);
        }
        // "halo windows" without its script, and the first half of uninstalling.
        public static void Live()
        {
            Tiler.Rescue(); WindowsSnap.Back(); Taskbar.Restore(); WindowsPopup.Give(); Night.Give(); NoteSound.Back(); bool was = Config.Now.LockShow; Config.Now.LockShow = false; try { LockShow.Apply(); } finally { Config.Now.LockShow = was; }
            HaloPlans.Undo(); if (File.Exists(Path.Combine(Config.Dir, "card-lights-before.txt"))) CardLight.Restore(); SlimBack.Everyone();
        }
        public static int Windows() { Config.Load(); Undone u = Restore(Trim(Config.Dir), Live); Win.Settled(); return u.Failed.Count == 0 ? 0 : 1; }
        public static int On()
        {
            string dir = Trim(Config.Dir), exe = ExeIn(dir); Config.Load(); Config.Now.AutoStart = true; Config.Save(); Autostart.Register(exe); Folders(dir, true); Win.Start(exe, ""); return 0;
        }

        // ---------------------------------------------------------------- uninstalling
        // A folder in which Halo itself is being made, or with its own undo script, is somebody's work: Windows is restored, the folder stays.
        public static bool Workshop(string dir) { return Directory.Exists(Path.Combine(dir, "src")) || Directory.Exists(Path.Combine(dir, "work-in-progress")) || File.Exists(Path.Combine(dir, "Undo-Halo.ps1")); }
        // What Halo writes beside itself. Nothing else is ever deleted, and the folder only goes when it is empty.
        static readonly string[] mine = { "Halo.exe", "HaloOS.exe", "Halo-before.bak", "halo.log", "restarts.txt", "fallback.txt", "takeover.json", "takeover.state", "windows.state", "welcomed.txt", "loading-times.txt", "tray.txt", "run.txt", "start.json", "files.json", "update-progress.txt", "night-colours.bin", "Halo Notes.txt", "halo.json.tmp", "halo.json.damaged", "setup-first.txt", "setup-done.txt", "background-before.txt", "taskbar-before.txt", "lights-before.txt", "card-lights-before.txt", "fan-curve-before.txt" }, own = { "halo.json", "halo.json.last", "halo.json.day", "optimise-undo.json", "slim-undo.json", "power-before.txt", "balanced-before.txt" };
        static readonly string[] art = { "scene-", "plate-", "halo-" }, times = { "dawn", "day", "dusk", "night" };
        // keep: settings and notes stay for a next time. Null = done, otherwise a short reason. Halo must have been stopped, and this must not run from dir.
        public static string Delete(string dir, bool keep)
        {
            if (Workshop(dir)) return "This is the folder where Halo is made, so it stays"; if (!Has(dir) && !File.Exists(Path.Combine(dir, "halo.json"))) return "That is not a Halo folder";
            var left = new List<string>(); Action<string> cut = f => { if (!File.Exists(f)) return; for (int i = 0; ; i++) try { File.Delete(f); return; } catch (Exception e) { if (i < 20 && !(e is ArgumentException)) { Thread.Sleep(250); continue; } left.Add(Path.GetFileName(f)); return; } };
            foreach (string f in mine) cut(Path.Combine(dir, f)); if (!keep) foreach (string f in own) cut(Path.Combine(dir, f)); string l = Path.Combine(dir, "lockscreen"); foreach (string a in art) foreach (string t in times) foreach (string x in new[] { ".jpg", ".png" }) cut(Path.Combine(l, a + t + x));
            cut(Path.Combine(dir, "bin\\halo.cmd")); string tones = Path.Combine(dir, "sounds"); if (Directory.Exists(tones) && (File.GetAttributes(tones) & FileAttributes.ReparsePoint) == 0) foreach (string f in Directory.GetFiles(tones, "note-*.wav")) cut(f); cut(Path.Combine(tones, "before.txt")); var folders = new List<string> { tones }; if (!keep) foreach (string f in SlimBack.Files()) { cut(Path.Combine(dir, f)); string up = Path.GetDirectoryName(f); if (up != "") folders.Add(Path.Combine(dir, up)); } string notes = Path.Combine(dir, "notes"); if (!keep) foreach (string d in new[] { notes, Path.Combine(notes, "deleted") }) if (Directory.Exists(d) && (File.GetAttributes(d) & FileAttributes.ReparsePoint) == 0) foreach (string f in Directory.GetFiles(d, "*.txt")) cut(f);
            foreach (string d in folders.Distinct().OrderByDescending(x => x.Length).Concat(new[] { l, Path.Combine(dir, "bin"), Path.Combine(notes, "deleted"), notes, dir })) try { if (Directory.Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d); } catch (Exception) { }
            return left.Count == 0 ? null : "Could not be deleted: " + string.Join(", ", left);
        }
        // The traces in Windows itself. All of them are named here; only what is Halo's goes.
        public static void Forget(string dir)
        {
            HaloKinds.Forget(Win, Path.Combine(dir, "Halo.exe")); HaloTerm.Forget(Win);
            string exe = ExeIn(dir); foreach (string e in new[] { ".txt", ".log", ".md", ".ini", ".cfg", ".nfo" }) Win.Drop(Classes + "\\" + e + "\\OpenWithProgids", "HaloNotes");
            string note = Win.Get(Classes + @"\HaloNotes\shell\open\command", "") as string; if (note != null && note.IndexOf(exe, StringComparison.OrdinalIgnoreCase) >= 0) { Win.DropTree(Classes + "\\HaloNotes"); Win.Drop(@"Software\RegisteredApplications", "Halo Notes"); Win.DropTree(@"Software\Halo\Capabilities"); if (Win.Empty(@"Software\Halo")) Win.DropTree(@"Software\Halo"); }
            string bin = Path.Combine(dir, "bin"), p = Win.Get("Environment", "Path") as string; if (p != null && p.Split(';').Any(x => Same(x, bin)) && !File.Exists(Path.Combine(bin, "lib\\halo.ps1"))) Win.Set("Environment", "Path", string.Join(";", p.Split(';').Where(x => !Same(x, bin))));
            string link = Path.Combine(Win.Menu, "Halo.lnk"); if (File.Exists(link)) File.Delete(link); if (Same(Win.Get(Entry, "InstallLocation") as string, dir)) Win.DropTree(Entry); Win.Settled();
        }
        // The program cannot delete its own file, so a copy in the temporary folder does the last bit.
        public static void Leave(string dir, bool keep)
        {
            string t = Path.Combine(Path.GetTempPath(), "Halo-" + Guid.NewGuid().ToString("N").Substring(0, 8)); Directory.CreateDirectory(t); string exe = Path.Combine(t, "Halo.exe"); File.Copy(ExeIn(dir), exe); Win.Start(exe, "--uninstalled " + Process.GetCurrentProcess().Id + " " + (keep ? "keep" : "all") + " \"" + dir + "\"");
        }
        public static int Last(string[] a)   // --uninstalled <process> keep|all <folder>
        {
            if (a.Length != 4 || !Path.GetFullPath(Me).StartsWith(Path.GetFullPath(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase)) return 1; try { using (var p = Process.GetProcessById(int.Parse(a[1]))) p.WaitForExit(20000); } catch (ArgumentException) { }
            string why = Delete(Trim(a[3]), a[2] == "keep"); return why == null ? 0 : 1;
        }
    }
}

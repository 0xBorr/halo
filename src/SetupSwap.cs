using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Runtime.InteropServices; using System.Text; using System.Text.RegularExpressions; using System.Threading; using System.Windows; using System.Windows.Threading;
namespace Halo
{
    // After the setup: what is still open in Windows' own folders, Notepad, Settings and Task Manager opens again in Halo, in the same place, and then the old window closes.
    // Halo Notes shows one file at a time, so with several Notepads only the first one moves. Text that is not saved is never touched: such a window stays, and Halo says so.
    static class SetupSwap
    {
        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextW(IntPtr h, StringBuilder s, int n);
        internal class Folder { public IntPtr H; public List<string> Paths = new List<string>(); }   // null in Paths: the start view
        const string Home = "";
        // What a window of File Explorer shows. null: something only File Explorer has, such as the Control Panel. "": its start page.
        internal static string PathOf(string url, string self)
        {
            Uri u; if (!string.IsNullOrEmpty(url) && Uri.TryCreate(url, UriKind.Absolute, out u) && u.IsFile) return u.LocalPath; string s = (self ?? "").ToUpperInvariant(); return s == "::{20D04FE0-3AEA-1069-A2D8-08002B30309D}" || s == "::{F874310E-B6B7-47DC-BC84-B9E6B38F5903}" || s == "::{679F85CB-0220-4080-B29B-5540CC05AAB6}" ? Home : Regex.IsMatch(self ?? "", @"^([A-Za-z]:\\|\\\\[^\\?.])") ? self : null;
        }
        // The file of an editor, when it is certain: it stands behind the program's name and in the title, and the title has no star.
        internal static string FileOf(string title, string command, Func<string, bool> exists, out bool unsaved)
        {
            title = title ?? ""; unsaved = title.StartsWith("*") || title.StartsWith("\u25CF"); if (unsaved || string.IsNullOrEmpty(command)) return null; string s = command.Trim(); if (s.StartsWith("\"")) { int i = s.IndexOf('"', 1); s = i < 0 ? "" : s.Substring(i + 1); } else { int i = s.IndexOf(".exe", StringComparison.OrdinalIgnoreCase); s = i < 0 ? "" : s.Substring(i + 4); }
            s = s.Trim(); string f = s.StartsWith("\"") && s.IndexOf('"', 1) > 0 ? s.Substring(1, s.IndexOf('"', 1) - 1) : s; if (!Regex.IsMatch(f, @"^([A-Za-z]:\\|\\\\[^\\?.])") || f.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || !exists(f)) return null; string n = Path.GetFileName(f), bare = Path.GetFileNameWithoutExtension(f); return title.StartsWith(n, StringComparison.OrdinalIgnoreCase) || title.StartsWith(bare + " - ", StringComparison.OrdinalIgnoreCase) ? f : null;
        }
        static string Text(IntPtr h) { var s = new StringBuilder(400); GetWindowTextW(h, s, 400); return s.ToString(); }
        static List<Folder> Folders()   // on a thread of its own: the shell wants that
        {
            var l = new List<Folder>(); dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); dynamic all = sh.Windows(); int n = (int)all.Count; var no = new HashSet<IntPtr>(); for (int i = 0; i < n; i++) try
                {
                    dynamic w = all.Item(i); if (w == null) continue; IntPtr h = new IntPtr(Convert.ToInt64(w.HWND)); if (N.Class(h) != "CabinetWClass") continue; string self = null; try { self = (string)w.Document.Folder.Self.Path; } catch (Exception) { } string p = PathOf((string)w.LocationURL, self); if (p == null) { no.Add(h); continue; }
                    Folder f = l.Find(x => x.H == h); if (f == null) l.Add(f = new Folder { H = h }); f.Paths.Add(p == Home ? null : p);   // each tab is one more
                }
                catch (Exception e) { Log.Write("open folders: " + e.Message); } l.RemoveAll(f => no.Contains(f.H)); return l;
        }
        static Dictionary<uint, string> Commands()
        {
            var d = new Dictionary<uint, string>(); try { dynamic w = Marshal.BindToMoniker("winmgmts:"); foreach (dynamic p in w.ExecQuery("SELECT ProcessId, CommandLine FROM Win32_Process WHERE Name='notepad.exe'")) d[Convert.ToUInt32(p.ProcessId)] = p.CommandLine as string; } catch (Exception e) { Log.Write("open files: " + e.Message); } return d;
        }
        static void Shut(IntPtr h) { N.PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); }   // asks; a program with unsaved work still asks you first
        static void Place(IntPtr from, Window w, IntPtr to)
        {
            if (N.IsIconic(from)) { w.WindowState = WindowState.Minimized; return; } RECT r = N.Rect(from); if (r.W < 200 || r.H < 150) return; bool full = IsZoomed(from); N.SetWindowPos(to, IntPtr.Zero, r.L, r.T, r.W, r.H, N.NOZORDER | N.NOACTIVATE); if (full) w.WindowState = WindowState.Maximized;
        }
        // On the UI thread, once, when the setup is finished.
        public static void Run()
        {
            if (App.Preview) return; Dispatcher ui = Dispatcher.CurrentDispatcher; var edit = new List<Win>(); Win settings = null, tasks = null; uint me = (uint)System.Diagnostics.Process.GetCurrentProcess().Id; foreach (Win w in App.Tiler.Wins.ToList()) { if (N.Pid(w.H) == me) continue; string e = (w.Exe ?? "").ToLowerInvariant(); if (e == "notepad" || e == "notepad.exe") edit.Add(w); else if (e.StartsWith("taskmgr")) tasks = w; else if ((w.Aumid ?? "").StartsWith("windows.immersivecontrolpanel", StringComparison.OrdinalIgnoreCase)) settings = w; }
            var t = new Thread(delegate ()
            {
                List<Folder> l = new List<Folder>(); var cmd = new Dictionary<uint, string>(); try { if (Parts.On("files") && Install.FoldersOn(Config.Dir)) l = Folders(); if (edit.Count > 0) cmd = Commands(); } catch (Exception e) { Log.Write("swap: " + e.Message); }
                ui.BeginInvoke(new Action(delegate
                {
                    foreach (Folder f in l) try { var w = new FilesWindow(f.Paths[0]); w.Appear(); foreach (string p in f.Paths.Skip(1)) w.Shell.Tab(p, false); Place(f.H, w, w.H); Shut(f.H); } catch (Exception e) { Log.Write("swap, folder: " + e.Message); }
                    int left = 0; bool one = false; if (Parts.On("notes") && Config.Now.OwnApps) foreach (Win w in edit) try { string c; bool unsaved; cmd.TryGetValue(w.Pid, out c); string file = FileOf(Text(w.H), c, File.Exists, out unsaved); if (unsaved) left++; if (file != null && !one && NoteFiles.Is(file) && DeskWindow.TextFile(file, true)) { one = true; Shut(w.H); } } catch (Exception e) { Log.Write("swap, text: " + e.Message); }
                    if (settings != null) { SettingsHub.Open(""); Shut(settings.H); } if (tasks != null && Parts.On("tasks")) { Shut(tasks.H); IntPtr h = tasks.H; var wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) }; wait.Tick += delegate { wait.Stop(); if (!N.IsWindowVisible(h)) TaskHub.Open(""); }; wait.Start(); }   // Windows does not let Halo close a Task Manager that runs as administrator; then it stays
                    if (left > 0) Toast.Offer(new List<Note> { new Note { App = "Halo", Title = "Notepad stays open", Text = "There is text in it that is not saved yet. Save it first; after that, text files open in Halo Notes.", At = DateTime.Now, Fresh = true } });
                }));
            }) { IsBackground = true }; t.SetApartmentState(ApartmentState.STA); t.Start();
        }

        static void Checks(Dictionary<string, Action> all) { all["swap-check"] = Check; }
        static void Check()
        {
            var o = new StringBuilder(); int bad = 0; Action<string, bool> ok = (s, r) => { if (!r) bad++; o.AppendLine((r ? "ok   " : "FAIL ") + s); }; try
            {
                ok("a folder", PathOf("file:///C:/My%20work/a%23b", null) == @"C:\My work\a#b"); ok("a network folder", PathOf("file://server/share/x", null) == @"\\server\share\x"); ok("this PC", PathOf("", "::{20D04FE0-3AEA-1069-A2D8-08002B30309D}") == ""); ok("the Control Panel stays", PathOf("", "::{26EE0668-A00A-44D7-9371-BEB064C98683}") == null && PathOf(null, null) == null);
                bool u; Func<string, bool> yes = f => true; ok("a text file", FileOf("list.txt - Notepad", "\"C:\\Windows\\notepad.exe\" C:\\My work\\list.txt", yes, out u) == @"C:\My work\list.txt" && !u); ok("with quotes, extension hidden", FileOf("list - Kladblok", "\"C:\\x\\Notepad.exe\" \"D:\\list.txt\"", yes, out u) == @"D:\list.txt"); ok("not saved: stays", FileOf("*list.txt - Notepad", "notepad.exe C:\\list.txt", yes, out u) == null && u);
                ok("another file is open by now", FileOf("other.txt - Notepad", "notepad.exe C:\\list.txt", yes, out u) == null && !u); ok("no file", FileOf("Untitled - Notepad", "\"C:\\Windows\\notepad.exe\"", yes, out u) == null && FileOf("a", null, yes, out u) == null); ok("a file that is gone", FileOf("list.txt - Notepad", "notepad.exe C:\\list.txt", f => false, out u) == null);
            }
            catch (Exception e) { ok("no exception: " + e, false); } o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " WRONG"); File.WriteAllText(Path.Combine(App.outDir, "swap-check.txt"), o.ToString());
        }
    }
}

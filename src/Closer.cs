using System; using System.Collections.Generic; using System.ComponentModel; using System.Diagnostics; using System.IO; using System.Linq; using System.Runtime.InteropServices; using System.Threading.Tasks; using System.Windows.Threading;
namespace Halo
{
    // Closing a window from the dock. First the request that the cross of the window itself sends; when nothing happens, the plainer one. A window that asks something (save this?) comes forward.
    static class Closer
    {
        [DllImport("user32.dll", SetLastError = true)] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l); [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr h);
        static bool Up(IntPtr h) { return N.IsWindow(h) && N.IsWindowVisible(h) && !N.Cloaked(h); }
        static IntPtr Question(IntPtr h) { IntPtr q = N.GetWindow(h, 6); return !IsWindowEnabled(h) && q != IntPtr.Zero && q != h && N.IsWindowVisible(q) ? q : IntPtr.Zero; }
        static void Say(string title, string text) { Toast.Own(new Note { App = "Halo", Title = title, Text = text, At = DateTime.Now }); }
        // Windows that were asked to close and are still there. As soon as one was gone for a moment it is done: an app that hides beside the clock comes back with the same window, and that one must stay.
        static readonly Dictionary<IntPtr, int> asked = new Dictionary<IntPtr, int>(); static int turn;
        internal static bool Here(Win w) { return N.IsWindow(w.H) && N.IsWindowVisible(w.H); }
        public static void Keep(IEnumerable<Win> wins) { foreach (Win w in wins) if (asked.Remove(w.H)) Log.Write("close " + w.Exe + ": wanted again"); }   // you clicked the app: it stays
        public static void Close(Win w)   // UI thread
        {
            if (w == null || !N.IsWindow(w.H)) return; IntPtr h = w.H; string name = Bar.Name(w); if (Question(h) != IntPtr.Zero) { Front(w, h); return; }
            bool sent = PostMessage(h, 0x112, new IntPtr(0xF060), IntPtr.Zero); int e = sent ? 0 : Marshal.GetLastWin32Error(); Log.Write("close " + w.Exe + ": " + (sent ? "asked" : "error " + e));
            if (!sent) { if (e == 5) Say(name + " runs as administrator", "Windows lets only you close it, in the window itself."); return; }
            int me = ++turn; asked[h] = me; bool again = false; var since = Stopwatch.StartNew(); var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) }; t.Tick += delegate
            {
                try
                {
                    int now; if (!asked.TryGetValue(h, out now) || now != me) { t.Stop(); return; } if (!Up(h)) { t.Stop(); asked.Remove(h); return; } if (since.ElapsedMilliseconds < 900) return; if (Question(h) != IntPtr.Zero) { t.Stop(); asked.Remove(h); Front(w, h); return; }
                    if (!again) { again = true; PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); Log.Write("close " + w.Exe + ": asked again"); return; } if (since.ElapsedMilliseconds < 2500) return;
                    t.Stop(); asked.Remove(h); Front(w, h); Say(name + " stays open", N.IsHungAppWindow(h) ? "It does not answer. Right-click it in the dock and choose Quit completely." : "It may be asking you something first.");
                }
                catch (Exception x) { t.Stop(); asked.Remove(h); Log.Write("close: " + x.Message); }
            }; t.Start();
        }
        static void Front(Win w, IntPtr h) { Dock.Go(w); IntPtr q = Question(h); if (q != IntPtr.Zero) N.Focus(q); }

        // ---- Quit completely: the program is stopped at once, with everything of it that runs in the background. What was not saved is lost, as in a task manager.
        internal static bool Mine(string exe) { return !new[] { "explorer", "halo", "haloos", "applicationframehost", "dwm", "csrss", "winlogon", "svchost", "services", "lsass", "smss", "wininit", "sihost", "shellexperiencehost", "searchhost", "startmenuexperiencehost" }.Contains((exe ?? "").ToLowerInvariant()); }
        // Programs that run other programs: another one of the same file may be somebody else's.
        static readonly string[] shared = { "java", "javaw", "python", "pythonw", "node", "electron", "msedgewebview2", "powershell", "pwsh", "cmd", "conhost", "wscript", "mshta", "rundll32", "mmc" };
        internal class One { public int Id, Parent; public string Path = ""; }
        // Which processes belong to it: the windows' own, all others of the same file, and what these started out of their own folder. A game that Steam started is not Steam.
        internal static List<int> Family(List<One> all, HashSet<int> windows, HashSet<string> files, string system, int me)
        {
            Func<string, string> name = p => Path.GetFileNameWithoutExtension(p ?? "").ToLowerInvariant(); var got = new HashSet<int>(); foreach (One x in all) if (x.Id != me && Mine(name(x.Path)) && (windows.Contains(x.Id) || files.Contains(x.Path) && !shared.Contains(name(x.Path)) && !x.Path.StartsWith(system, StringComparison.OrdinalIgnoreCase))) got.Add(x.Id);
            var homes = files.Where(f => !f.StartsWith(system, StringComparison.OrdinalIgnoreCase)).Select(f => Path.GetDirectoryName(f) + "\\").Where(d => d.Length > 4).ToList(); bool more = true; while (more) { more = false; foreach (One x in all) if (!got.Contains(x.Id) && x.Id != me && got.Contains(x.Parent) && x.Path != "" && Mine(name(x.Path)) && x.Path.IndexOf("\\steamapps\\", StringComparison.OrdinalIgnoreCase) < 0 && homes.Any(d => x.Path.StartsWith(d, StringComparison.OrdinalIgnoreCase))) { got.Add(x.Id); more = true; } } return got.ToList();
        }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct ENTRY { public int Size, Usage, Id; public IntPtr Heap; public int Module, Threads, Parent, Pri, Flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Exe; }
        [DllImport("kernel32.dll")] static extern IntPtr CreateToolhelp32Snapshot(int f, int p); [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32FirstW(IntPtr h, ref ENTRY e); [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32NextW(IntPtr h, ref ENTRY e); [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h); [DllImport("kernel32.dll")] static extern bool ProcessIdToSessionId(int p, out int s);
        internal static List<One> Running()   // of this user's session
        {
            var l = new List<One>(); int mine, his; ProcessIdToSessionId(Process.GetCurrentProcess().Id, out mine); IntPtr h = CreateToolhelp32Snapshot(2, 0); if (h == new IntPtr(-1)) return l;
            try { var e = new ENTRY { Size = Marshal.SizeOf(typeof(ENTRY)) }; for (bool on = Process32FirstW(h, ref e); on; on = Process32NextW(h, ref e)) { if (!ProcessIdToSessionId(e.Id, out his) || his != mine) continue; string at = "", id; try { N.Process((uint)e.Id, out at, out id); } catch (Exception) { } l.Add(new One { Id = e.Id, Parent = e.Parent, Path = at ?? "" }); } } finally { CloseHandle(h); } return l;
        }
        public static void Quit(List<Win> wins)
        {
            var l = wins.Where(w => N.IsWindow(w.H) && Mine(w.Exe) && !Tiler.Own.Contains(w.H)).ToList(); if (l.Count == 0) return; Keep(l); string name = Bar.Name(l[0]); var ids = new HashSet<int>(l.Select(w => (int)N.Pid(w.H))); var files = new HashSet<string>(l.Select(w => w.Path ?? "").Where(p => p != ""), StringComparer.OrdinalIgnoreCase); int me = Process.GetCurrentProcess().Id; Dispatcher ui = Dispatcher.CurrentDispatcher;
            Task.Run(delegate
            {
                try
                {
                    string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\"; var no = new List<int>(); int done = 0; foreach (int id in Family(Running(), ids, files, windows, me)) try { using (Process p = Process.GetProcessById(id)) { p.Kill(); done++; } } catch (ArgumentException) { } catch (InvalidOperationException) { } catch (Win32Exception e) { if (e.NativeErrorCode == 5) no.Add(id); else Log.Write("quit " + name + ": " + e.Message); }
                    System.Threading.Thread.Sleep(250); no.RemoveAll(id => { try { using (Process p = Process.GetProcessById(id)) return p.HasExited; } catch (ArgumentException) { return true; } catch (Exception) { return false; } }); Log.Write("quit " + name + ": " + done + " stopped, " + no.Count + " refused"); if (no.Count == 0) return;
                    // It runs as administrator: Windows asks you, and then stops it.
                    try { using (Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "taskkill.exe"), "/F " + string.Join(" ", no.Select(i => "/PID " + i))) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden })) { } }
                    catch (Win32Exception) { ui.BeginInvoke(new Action(delegate { Say(name + " is still running", "It runs as administrator, so Windows needs your yes to stop it."); })); }
                }
                catch (Exception e) { Log.Write("quit " + name + ": " + e.Message); }
            });
        }

        public static void Checks(Dictionary<string, Action> all)
        {
            all["closer-check"] = delegate
            {
                var o = new System.Text.StringBuilder(); int bad = 0; Action<string, bool> ok = (n, r) => { if (!r) bad++; o.AppendLine((r ? "ok    " : "FAIL  ") + n); }; Func<int, int, string, One> P = (i, q, f) => new One { Id = i, Parent = q, Path = f }; const string W = "C:\\Windows\\";
                var l = new List<One> { P(1, 0, "C:\\Apps\\Chat\\chat.exe"), P(2, 1, "C:\\Apps\\Chat\\chat.exe"), P(3, 1, "C:\\Apps\\Chat\\helper\\crash.exe"), P(4, 0, "C:\\Other\\chat.exe"), P(5, 0, "D:\\Steam\\steam.exe"), P(6, 5, "D:\\Steam\\bin\\web.exe"), P(7, 5, "D:\\Steam\\steamapps\\common\\Game\\game.exe"), P(8, 0, "C:\\Java\\javaw.exe"), P(9, 0, "C:\\Java\\javaw.exe"), P(10, 0, "C:\\Windows\\explorer.exe"), P(11, 0, "C:\\Windows\\System32\\notepad.exe"), P(12, 0, "C:\\Windows\\System32\\notepad.exe"), P(99, 1, "C:\\Apps\\Chat\\chat.exe") };
                Func<int, string, string> of = (id, f) => string.Join(",", Family(l, new HashSet<int> { id }, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { f }, W, 99).OrderBy(x => x)); ok("the whole app, also what hides beside the clock: " + of(1, l[0].Path), of(1, l[0].Path) == "1,2,3"); ok("Steam without the game it started: " + of(5, l[4].Path), of(5, l[4].Path) == "5,6"); ok("only this one of a shared program", of(8, l[7].Path) == "8" && of(11, l[10].Path) == "11"); ok("never Windows itself", of(10, l[9].Path) == ""); ok("this PC can be read", Running().Any(x => x.Id == Process.GetCurrentProcess().Id));
                o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); File.WriteAllText(Path.Combine(App.outDir, "closer-check.txt"), o.ToString());
            };
        }
    }
}

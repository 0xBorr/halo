using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;

namespace Halo
{
    // Finding files by name. No UI in here.
    static class FileFind
    {
        [StructLayout(LayoutKind.Sequential, Pack = 4)] struct DATA { public uint Attr; public long Made, Used, Changed; public uint High, Low; }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool GetFileAttributesExW(string p, int level, out DATA d);

        // One file or folder as it is on the disk now; null = not there. Touches the disk.
        public static FileItem Item(string p)
        {
            DATA d; if (p == null || !GetFileAttributesExW(Fp.Long(p), 0, out d)) return null; string dir = Fp.Parent(p); if (dir == null) return null; return new FileItem { Dir = dir, Name = Fp.Name(p), Attr = d.Attr, Time = d.Changed, Size = (long)d.High << 32 | d.Low };
        }
        static readonly char[] gap = { ' ' };
        public static bool Hit(string name, string q) { foreach (string w in q.Split(gap, StringSplitOptions.RemoveEmptyEntries)) if (name.IndexOf(w, StringComparison.CurrentCultureIgnoreCase) < 0) return false; return true; }
        // How close a name is: 0 = exactly this, higher = further away.
        public static int Rank(string name, string q)
        {
            q = q.Trim(); int dot = name.LastIndexOf('.'); string stem = dot > 0 ? name.Substring(0, dot) : name; const StringComparison c = StringComparison.CurrentCultureIgnoreCase; if (name.Equals(q, c) || stem.Equals(q, c)) return 0; if (name.StartsWith(q, c)) return 1;
            int i = name.IndexOf(q, c); if (i > 0 && !char.IsLetterOrDigit(name[i - 1])) return 2; string[] w = q.Split(gap, StringSplitOptions.RemoveEmptyEntries); if (w.Length > 1 && w.All(x => Begins(name, x))) return 3; return i >= 0 ? 4 : 5;
        }
        static bool Begins(string name, string w) { for (int i = name.IndexOf(w, StringComparison.CurrentCultureIgnoreCase); i >= 0; i = i + 1 < name.Length ? name.IndexOf(w, i + 1, StringComparison.CurrentCultureIgnoreCase) : -1) if (i == 0 || !char.IsLetterOrDigit(name[i - 1])) return true; return false; }
        public static void Sort(List<FileItem> l, string q)
        {
            var k = l.Select(i => new KeyValuePair<int, FileItem>(Rank(i.Name, q) * 2 + (i.Folder ? 0 : 1), i)).ToList(); var names = new FileSort("name", false, l.Count);
            try { k.Sort((a, b) => a.Key != b.Key ? a.Key.CompareTo(b.Key) : names.Compare(a.Value, b.Value)); } catch (InvalidOperationException) { return; } for (int i = 0; i < k.Count; i++) l[i] = k[i].Value;
        }

        // ---------------------------------------------------------------- Windows' own index: the same question that File Explorer asks
        static string Quote(string s) { return s.Replace("'", "''"); }
        static string Like(string s) { var o = new StringBuilder(); foreach (char c in s) if (c == '%' || c == '_' || c == '[') o.Append('[').Append(c).Append(']'); else if (c == '\'') o.Append("''"); else if (c >= ' ') o.Append(c); return o.ToString(); }
        // root null = everything in the index. starts: only words that begin with it (quick, for the search in Start); otherwise anywhere in the name.
        internal static string Sql(string root, string q, int most, bool starts)
        {
            var w = new List<string> { "SCOPE='file:" + (root == null ? "" : Quote(root.Replace('\\', '/'))) + "'" };
            foreach (string x in q.Split(gap, StringSplitOptions.RemoveEmptyEntries).Take(6)) { if (!starts) { w.Add("System.FileName LIKE '%" + Like(x) + "%'"); continue; } string t = new string(x.Where(c => char.IsLetterOrDigit(c) || c == '-' || c == '_').ToArray()); if (t != "") w.Add("CONTAINS(System.FileName, '\"" + t + "*\"')"); }
            return w.Count < 2 ? null : "SELECT TOP " + most + " System.ItemUrl FROM SystemIndex WHERE " + string.Join(" AND ", w);
        }
        internal static string FromUrl(string u)   // "file:C:/a b/c.txt" and "file://server/share/x"
        {
            if (u == null || !u.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) return null; string p = u.Substring(5); if (p.StartsWith("///")) p = p.Substring(3); p = p.Replace('/', '\\'); return p.Length > 3 && p[1] == ':' || p.StartsWith("\\\\") ? p : null;
        }
        static bool broken; static DateTime brokenAt;
        // False: the index is switched off or did not answer. each returns false to stop.
        public static bool Index(string root, string q, int most, bool starts, Func<string, bool> each)
        {
            if (broken && (DateTime.UtcNow - brokenAt).TotalMinutes < 5) return false; string sql = Sql(root, q, most, starts); if (sql == null) return false;
            try
            {
                FindHelper.Ask(sql, u => { string p = FromUrl(u); return p == null || each(p); }); broken = false; return true;
            }
            catch (Exception e) { if (!broken) Log.Write("the index of Windows does not answer, Halo looks through the folders itself: " + e.Message); broken = true; brokenAt = DateTime.UtcNow; return false; }
        }
        // Where a search from the home view looks: the user's own folders, also when they were moved to another drive.
        public static List<string> Homes()
        {
            var l = new List<string>(); string me = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); if (!string.IsNullOrEmpty(me) && !App.Preview) l.Add(me); foreach (Place p in FilesApp.Places) if (!l.Any(x => Fp.Under(p.Path, x))) l.Add(p.Path); return l;
        }
    }

    // One search: the index gives its answers at once, while Halo goes through the folders itself, nearest first, so that nothing is missed.
    class FileSearch
    {
        public const int Most = 10000; readonly List<string> roots; readonly string q; readonly bool hidden; readonly List<FileItem> hits = new List<FileItem>(); readonly HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase); volatile bool stop, full; int folders;
        readonly Action<List<FileItem>, int, bool, bool> tell; public bool UseIndex = true;   // results, folders looked at, finished, there are more. Called on the threads of the search
        public FileSearch(IEnumerable<string> where, string words, bool withHidden, IEnumerable<FileItem> already, Action<List<FileItem>, int, bool, bool> told) { roots = where.ToList(); q = words; hidden = withHidden; tell = told; if (already != null) foreach (FileItem i in already) Add(i); }
        public void Stop() { stop = true; }
        bool Add(FileItem i) { lock (hits) { if (hits.Count >= Most) { full = true; return false; } if (seen.Add(i.Path)) hits.Add(i); return true; } }
        void Post(bool end) { if (stop) return; List<FileItem> l; lock (hits) l = new List<FileItem>(hits); tell(l, folders, end, full); }
        public void Start()
        {
            if (UseIndex) new Thread(FromIndex) { IsBackground = true, Name = "search, index" }.Start(); new Thread(Walk) { IsBackground = true, Name = "search, folders", Priority = ThreadPriority.BelowNormal }.Start();
        }
        void FromIndex()
        {
            try { Fp.Quiet(); int n = 0; foreach (string r in roots) { if (stop || r.StartsWith("\\\\")) continue; FileFind.Index(r, q, 2000, false, p => { if (stop || full) return false; if (!FileFind.Hit(Fp.Name(p), q)) return true; FileItem i = FileFind.Item(p); if (i != null && (hidden || !i.Hidden)) { if (Add(i)) n++; } return true; }); } if (n > 0 && !done) Post(false); } catch (Exception e) { Log.Write("search: " + e.Message); }
        }
        volatile bool done;
        void Walk()
        {
            Fp.Quiet(); var todo = new Queue<string>(roots); var clock = Stopwatch.StartNew(); double next = 80; int told = -1;
            while (todo.Count > 0 && !stop && !full)
            {
                string d = todo.Dequeue(); folders++;
                try { FileList.Read(d, delegate(FileItem i) { if (stop) return false; if (i.Hidden && !hidden) return true; if (FileFind.Hit(i.Name, q) && !Add(i)) return false; if (i.Folder && !FileList.Link(i) && (i.Attr & 0x40000) == 0) todo.Enqueue(i.Path); return true; }); } catch (Exception e) { Log.Write("search: " + e.Message); }
                if (clock.Elapsed.TotalMilliseconds > next) { int n; lock (hits) n = hits.Count; if (n != told) { told = n; Post(false); } next = clock.Elapsed.TotalMilliseconds * 1.4 + 180; }
            }
            done = true; Post(true);
        }
    }

    // A command in the path bar or the search box: cmd, powershell, wt, "notepad list.txt"... It starts in the folder that is open, as in File Explorer.
    static class FileCommand
    {
        static readonly HashSet<string> known = new HashSet<string>("cmd powershell pwsh wt bash wsl regedit notepad control calc mspaint taskmgr msconfig msinfo32 dxdiag winver mmc explorer code devmgmt.msc diskmgmt.msc compmgmt.msc services.msc eventvwr.msc taskschd.msc gpedit.msc".Split(' '), StringComparer.OrdinalIgnoreCase);
        static string First(string s) { s = (s ?? "").Trim(); if (s.StartsWith("\"")) { int e = s.IndexOf('"', 1); return e < 0 ? s.Substring(1) : s.Substring(1, e - 1); } int i = s.IndexOf(' '); return i < 0 ? s : s.Substring(0, i); }
        // For the search box, where most of what is typed is no command: only the well-known ones.
        public static bool Looks(string s) { string f = First(s); return f != "" && f.IndexOf('\\') < 0 && f.IndexOf('/') < 0 && known.Contains(f.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? f.Substring(0, f.Length - 4) : f); }
        // Full path of a program. Never from the folder that is open: a file somebody put there must not run in the place of Windows' own.
        internal static string Full(string n)
        {
            if (n.IndexOf('\\') >= 0) return n; string s = RunLine.Program(n); return s;
        }
        static readonly string[] names = { "desktop,bureaublad", "documents,documenten,mijn documenten", "downloads", "pictures,afbeeldingen,fotos,foto's", "music,muziek", "videos,video's,video" };
        internal static string Place(string s) { s = s.Trim().ToLowerInvariant(); for (int i = 0; i < names.Length; i++) if (names[i].Split(',').Contains(s)) { string n = names[i].Split(',')[0]; foreach (Place p in FilesApp.Places) if (p.Name.Equals(n, StringComparison.OrdinalIgnoreCase)) return p.Path; } return null; }

        // go: open this folder. All answers come on the UI thread.
        public static void Run(string line, string dir, Action<string> go, Action<string> fail)
        {
            string at = dir ?? RunLine.Home, place = Place(line); var ui = Application.Current.Dispatcher;
            FileRun.Worker(delegate
            {
                string p = Fp.Typed(line, dir); if (p != null && Fp.Exists(p)) { ui.BeginInvoke(new Action(delegate { go(p); })); return; }
                if (place != null) { ui.BeginInvoke(new Action(delegate { go(place); })); return; }
                if (First(line).ToLowerInvariant() == "wt" && line.Trim().Length == 2) { ui.BeginInvoke(new Action(delegate { HaloTerm.Open(at, false, fail); })); return; }
                RunPlan r = RunLine.Plan(line); if (r != null && r.Folder) { string f = r.File; ui.BeginInvoke(new Action(delegate { go(f); })); return; }
                bool path = line.IndexOf('\\') >= 0 || line.Trim().Length == 2 && line.Trim()[1] == ':', link = r != null && System.Text.RegularExpressions.Regex.IsMatch(r.File, @"^[A-Za-z][A-Za-z0-9+.\-]+:"); string exe = r == null ? null : link || r.File.StartsWith("\\\\") ? r.File : Full(r.File);
                if (exe == null) { if (path && p != null) ui.BeginInvoke(new Action(delegate { go(p); })); else throw new Exception("There is no folder or program called \u201C" + line.Trim() + "\u201D."); return; }   // a path that is gone: the folder view says why
                if (App.Preview) return; int code = RunLine.Start(new RunPlan { File = exe, Args = r.Args }, false, IntPtr.Zero, at); if (code != 0 && code != 1223) throw new Exception(RunLine.Explain(code, r.File));
            }, fail);
        }
    }

    // Files and folders used lately: Halo's own list of folders and Windows' list of shortcuts. Only built-in drives are looked at, so nothing can stall.
    static class FileRecent
    {
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern void SHAddToRecentDocs(uint kind, string path);
        public static void Note(string path) { if (App.Preview) return; try { SHAddToRecentDocs(3, path); } catch (Exception e) { Log.Write("recent: " + e.Message); } }
        // Places that are one click away already are no news.
        internal static bool Plain(string p, IEnumerable<string> places) { return Fp.Parent(p) == null || places.Any(x => Fp.Same(x, p)); }
        public static void Load(int files, int folders, Action<List<FileItem>, List<FileItem>> done)
        {
            var own = FilesApp.State.Last.ToList(); var places = FilesApp.Places.Select(p => p.Path).Concat(new[] { Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) }).ToList(); if (FilesApp.TestRecent != null) { done(FilesApp.TestRecent.Take(files).ToList(), FilesApp.TestRecent.Select(i => i.Dir).Distinct().Take(folders).Select(FileFind.Item).Where(i => i != null).ToList()); return; }
            var ui = System.Windows.Threading.Dispatcher.CurrentDispatcher; string dir = Environment.GetFolderPath(Environment.SpecialFolder.Recent, Environment.SpecialFolderOption.DoNotVerify);
            FileRun.Worker(delegate
            {
                var f = new List<FileItem>(); var d = new List<FileItem>(); var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase); Action<string, long> add = delegate(string t, long time)
                {
                    if (t == null || t.Length < 4 || t[1] != ':' || !seen.Add(Fp.Trim(t)) || !FilesApp.Steady(t)) return; FileItem i = FileFind.Item(t); if (i == null || i.Hidden) return; if (time > 0) i.Time = time; if (!i.Folder) { if (f.Count < files) f.Add(i); } else if (d.Count < folders && !Plain(t, places)) d.Add(i);
                };
                foreach (string p in own) add(p, 0); var l = new List<FileItem>(); FileList.Read(dir, delegate(FileItem i) { if (i.Ext == ".lnk") l.Add(i); return true; }); l.Sort((a, b) => b.Time.CompareTo(a.Time));
                foreach (FileItem i in l.Take(90)) { if (f.Count >= files && d.Count >= folders) break; add(Sh.Target(i.Path), i.Time); } ui.BeginInvoke(new Action(delegate { done(f, d); }));
            }, null);
        }
    }

    static class FilesFindTest
    {
        static void Checks(Dictionary<string, Action> all) { all["files-find"] = Check; }
        static void Check()
        {
            var o = new StringBuilder(); int bad = 0; Action<string, bool> ok = (n, r) => { if (!r) bad++; o.AppendLine((r ? "ok    " : "FAIL  ") + n); };
            ok("closest name first", FileFind.Rank("plan.txt", "plan") == 0 && FileFind.Rank("Plan of the house.txt", "plan") == 1 && FileFind.Rank("the plan.txt", "plan") == 2 && FileFind.Rank("house 2 plan b.txt", "plan hou") == 3 && FileFind.Rank("explanation.txt", "plan") == 4); ok("all words, any order", FileFind.Hit("Garden house plan.pdf", "plan gar") && !FileFind.Hit("Garden.pdf", "plan gar"));
            ok("a question with odd characters stays one question", FileFind.Sql("C:\\it's", "a'b 50% x_[", 10, false) == "SELECT TOP 10 System.ItemUrl FROM SystemIndex WHERE SCOPE='file:C:/it''s' AND System.FileName LIKE '%a''b%' AND System.FileName LIKE '%50[%]%' AND System.FileName LIKE '%x[_][[]%'"); ok("words that begin with it", FileFind.Sql(null, "pla\"') OR", 5, true) == "SELECT TOP 5 System.ItemUrl FROM SystemIndex WHERE SCOPE='file:' AND CONTAINS(System.FileName, '\"pla*\"') AND CONTAINS(System.FileName, '\"OR*\"')" && FileFind.Sql(null, "\"'", 5, true) == null);
            ok("addresses of the index", FileFind.FromUrl("file:C:/a b/c.txt") == "C:\\a b\\c.txt" && FileFind.FromUrl("file://srv/share/x") == "\\\\srv\\share\\x" && FileFind.FromUrl("mapi://x") == null);
            string d = Path.Combine(App.outDir, "find"); Directory.CreateDirectory(d + "\\one\\two\\three"); foreach (string f in new[] { "\\note.txt", "\\one\\my note.txt", "\\one\\two\\three\\denoted.txt", "\\one\\other.txt" }) File.WriteAllText(d + f, "x"); File.WriteAllText(d + "\\one\\hidden note.txt", "x"); File.SetAttributes(d + "\\one\\hidden note.txt", FileAttributes.Hidden);
            Func<bool, bool, List<FileItem>> run = (hidden, index) => { var end = new ManualResetEvent(false); List<FileItem> got = null; new FileSearch(new[] { d }, "note", hidden, new[] { FileFind.Item(d + "\\note.txt") }, (l, n, fin, more) => { if (fin) { got = l; end.Set(); } }) { UseIndex = index }.Start(); end.WaitOne(15000); return got ?? new List<FileItem>(); };
            var a = run(false, false); FileFind.Sort(a, "note"); ok("found in all folders, nothing twice: " + a.Count, string.Join("|", a.Select(i => i.Name)) == "note.txt|my note.txt|denoted.txt"); ok("hidden files only when asked", run(true, false).Count == 4); ok("with the index beside it", run(false, true).Count == 3);
            int calls = 0; var s = new FileSearch(new[] { d }, "note", false, null, (l, n, fin, more) => calls++) { UseIndex = false }; s.Stop(); s.Start(); Thread.Sleep(400); ok("a stopped search says nothing", calls == 0); bool there = FileFind.Index(null, "a", 1, true, p => false); o.AppendLine("info  index of Windows: " + (there ? "answers" : "not available"));
            ok("commands", FileCommand.Looks("cmd") && FileCommand.Looks("powershell -nologo") && FileCommand.Looks("WT.exe") && !FileCommand.Looks("command list") && !FileCommand.Looks("C:\\cmd") && !FileCommand.Looks("") && !FileCommand.Looks("report")); string c = FileCommand.Full("cmd"); ok("cmd is Windows' own: " + c, c != null && c.Equals(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe"), StringComparison.OrdinalIgnoreCase)); ok("no such program", FileCommand.Full("no-such-program-here") == null);
            ok("places that are no news", FileRecent.Plain("C:\\", new string[0]) && FileRecent.Plain("C:\\Users\\a\\Documents\\", new[] { "c:\\users\\a\\documents" }) && !FileRecent.Plain("C:\\Users\\a\\Documents\\x", new[] { "c:\\users\\a\\documents" }));
            o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); File.WriteAllText(Path.Combine(App.outDir, "files-find.txt"), o.ToString());
        }
    }
}

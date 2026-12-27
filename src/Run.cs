using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Halo
{
    public class RunPlan { public string File = "", Args = ""; public bool Folder; }

    // What a line in the Run box means. Halo only decides where the program ends and its arguments begin; finding and starting it is left to Windows (ShellExecuteEx).
    public static class RunLine
    {
        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)] static extern IntPtr PathGetArgsW(string s);
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct EXEC { public int cb; public uint mask; public IntPtr hwnd; public string verb, file, args, dir; public int show; public IntPtr inst, list; public string cls; public IntPtr key; public uint hot; public IntPtr icon, proc; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool ShellExecuteExW(ref EXEC e);
        internal static string Home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        public static RunPlan Plan(string line)   // may touch a slow network path: call it off the UI thread
        {
            string s = Environment.ExpandEnvironmentVariables(line ?? "").Trim(); if (s == "" || s == "\"\"") return null;
            string bare = s.Length > 1 && s[0] == '"' && s.IndexOf('"', 1) == s.Length - 1 ? s.Substring(1, s.Length - 2) : s;
            if (Regex.IsMatch(bare, @"^[A-Za-z][A-Za-z0-9+.\-]+:")) return new RunPlan { File = bare };                       // http:, shell:, ms-settings:, mailto:
            if (Regex.IsMatch(bare, @"^www\.[^\s\\]+$", RegexOptions.IgnoreCase)) return new RunPlan { File = "https://" + bare };
            string dir = FolderOf(bare); if (dir != null) return new RunPlan { File = dir, Folder = true };
            if (bare.StartsWith(@"\\") && bare.IndexOf('\\', 2) < 0) return new RunPlan { File = bare };                       // a whole computer: Windows shows its shares
            if (IsFile(bare)) return new RunPlan { File = bare };
            if (s[0] == '"') return Split(s);
            if (s.IndexOf('\\') >= 0 || s.IndexOf('/') > 0 && s.IndexOf(' ') < 0)   // C:\Program Files\App\app.exe -x : the longest piece before a space that is a real file
                for (int i = s.LastIndexOf(' '); i > 0; i = s.LastIndexOf(' ', i - 1)) { string head = s.Substring(0, i).Trim(); if (IsFile(head)) return new RunPlan { File = head, Args = s.Substring(i + 1).Trim() }; }
            RunPlan p = Split(s); if (Find(p.File) != null) return p;
            dir = bare.IndexOfAny(new[] { ':', '*', '?', '"', '<', '>', '|' }) < 0 ? FolderOf(Path.Combine(Home, bare)) : null; return dir != null ? new RunPlan { File = dir, Folder = true } : p;   // "Downloads"
        }
        static RunPlan Split(string s)
        {
            string a = Marshal.PtrToStringUni(PathGetArgsW(s)) ?? "", f = s.Substring(0, s.Length - a.Length).Trim(); if (f.Length > 1 && f[0] == '"') f = f.Trim('"'); string full = Find(f);
            return new RunPlan { File = full != null && full.IndexOf('\\') >= 0 && !Known(f) ? full : f, Args = a.Trim() };
        }
        static string FolderOf(string s)
        {
            if (s == "\\") s = Path.GetPathRoot(Home); else if (s == ".") s = Home; else if (s == "..") s = Path.GetDirectoryName(Home); else if (Regex.IsMatch(s, "^[A-Za-z]:$")) s += "\\";
            return Takeover.Folder(s);
        }
        static bool IsFile(string s) { try { if (s.IndexOf('\\') < 0) return false; return Tries(s).Any(File.Exists); } catch { return false; } }
        static IEnumerable<string> Tries(string s) { yield return s; if (Path.GetExtension(s) == "") foreach (string x in Ext) yield return s + x; }
        static readonly string[] Ext = { ".com", ".exe", ".bat", ".cmd", ".lnk", ".msc", ".cpl" };

        // Programs without a path: Windows' own list of apps, then PATH as it is now (Halo's own copy is as old as its start).
        static bool Known(string n) { return AppPath(n) != null || Folders(false).Any(d => Tries(Path.Combine(d, n)).Any(File.Exists)); }
        internal static string Find(string n)
        {
            try { if (n == "" || n.IndexOfAny(Path.GetInvalidPathChars()) >= 0) return null; if (n.IndexOf('\\') >= 0) return IsFile(n) ? n : null; if (AppPath(n) != null) return n; return Folders(true).SelectMany(d => Tries(Path.Combine(d, n))).FirstOrDefault(File.Exists); } catch { return null; }
        }
        static string AppPath(string n)
        {
            if (!n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) n += ".exe";
            foreach (var r in new[] { Registry.CurrentUser, Registry.LocalMachine }) using (var k = r.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\App Paths\" + n)) if (k != null && k.GetValue("") is string) return n; return null;
        }
        internal static List<string> Folders(bool fresh)
        {
            string s = Environment.GetEnvironmentVariable("PATH") ?? ""; if (fresh) foreach (var t in new[] { EnvironmentVariableTarget.Machine, EnvironmentVariableTarget.User }) s += ";" + Environment.GetEnvironmentVariable("PATH", t);
            return s.Split(';').Select(x => x.Trim().Trim('"')).Where(x => x.Length > 2 && x[1] == ':' && x.IndexOfAny(Path.GetInvalidPathChars()) < 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }
        // 0 = started, otherwise Windows' error number.
        public static int Start(RunPlan p, bool admin, IntPtr owner) { return Start(p, admin, owner, Home); }
        // Full path of a program: Windows' own folders first, then PATH, then the list of apps. Null = there is none.
        internal static string Program(string n)
        {
            try
            {
                if (string.IsNullOrEmpty(n) || n.IndexOfAny(Path.GetInvalidPathChars()) >= 0) return null; string sys = Environment.GetFolderPath(Environment.SpecialFolder.System), win = Environment.GetFolderPath(Environment.SpecialFolder.Windows); bool ext = Ext.Contains(Path.GetExtension(n).ToLowerInvariant());
                foreach (string d in new[] { sys, win }.Concat(Folders(true))) foreach (string x in ext ? new[] { "" } : Ext) { string f = Path.Combine(d, n + x); if (File.Exists(f)) return f; }
                string k0 = n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? n : n + ".exe"; foreach (var r in new[] { Registry.CurrentUser, Registry.LocalMachine }) using (var k = r.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\App Paths\" + k0)) { string f = k == null ? null : k.GetValue("") as string; if (f != null) { f = Environment.ExpandEnvironmentVariables(f).Trim().Trim('"'); if (File.Exists(f)) return f; } }
            }
            catch (Exception) { } return null;
        }
        public static int Start(RunPlan p, bool admin, IntPtr owner, string dir)
        {
            string bare = Path.GetFileNameWithoutExtension(p.File ?? ""); if (!admin && p.Args == "" && bare.Equals("taskmgr", StringComparison.OrdinalIgnoreCase)) { Application.Current.Dispatcher.BeginInvoke(new Action(delegate { TaskHub.Open(""); })); return 0; }
            if (!admin && HaloTerm.TakeRun(p.File, p.Args, dir)) return 0;
            string tool; if (!admin && Config.Now.OwnApps && Tools.Route(p.File, p.Args, out tool)) { Application.Current.Dispatcher.BeginInvoke(new Action(delegate { Tools.Open(tool); })); return 0; }
            string page, row; if (!admin && SetRoute.To(p.File, p.Args, out page, out row)) { string a = page, b = row; Application.Current.Dispatcher.BeginInvoke(new Action(delegate { SettingsHub.Open(a, b); })); return 0; }
            var e = new EXEC { cb = Marshal.SizeOf(typeof(EXEC)), mask = 0x400 | 0x100 | 0x4000, hwnd = owner, verb = admin ? "runas" : null, file = p.File, args = p.Args == "" ? null : p.Args, dir = dir, show = 1 };   // no message boxes of its own, finish before the thread ends
            return ShellExecuteExW(ref e) ? 0 : Marshal.GetLastWin32Error();
        }
        public static string Explain(int code, string what)
        {
            if (code == 2 || code == 3) return "Windows can\u2019t find \u201C" + what + "\u201D. Check the spelling and try again.";
            if (code == 5) return "Windows doesn\u2019t allow you to open \u201C" + what + "\u201D."; if (code == 1155) return "No app is set to open \u201C" + what + "\u201D.";
            if (code == 53 || code == 67 || code == 1231) return "\u201C" + what + "\u201D can\u2019t be reached on the network."; return new Win32Exception(code).Message;
        }
    }

    // Suggestions: what was run before, then folders or programs that match. Reads only; Halo's own history is run.txt next to Halo.exe.
    static class RunHints
    {
        static List<string> programs; static string Store { get { return Path.Combine(Takeover.Dir, "run.txt"); } }
        static readonly string[] Starters = { "cmd", "powershell", "shell:startup", "notepad", "%appdata%" };
        public static List<string> History()
        {
            var l = new List<string>(); try { if (File.Exists(Store)) l.AddRange(File.ReadAllLines(Store, Encoding.UTF8)); } catch { }
            try { using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\RunMRU")) if (k != null) foreach (char c in k.GetValue("MRUList") as string ?? "") { string s = k.GetValue(c.ToString()) as string; if (s != null) l.Add(s.EndsWith("\\1") ? s.Substring(0, s.Length - 2) : s); } } catch { }
            return l.Where(x => x.Trim() != "").Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }
        public static void Add(string line)
        {
            try { var l = File.Exists(Store) ? File.ReadAllLines(Store, Encoding.UTF8).ToList() : new List<string>(); l.RemoveAll(x => x.Equals(line, StringComparison.OrdinalIgnoreCase)); l.Insert(0, line); File.WriteAllLines(Store, l.Take(40), Encoding.UTF8); }
            catch (Exception e) { Log.Write("run history: " + e.Message); }
        }
        static List<string> Programs()
        {
            if (programs != null) return programs; var h = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var r in new[] { Registry.CurrentUser, Registry.LocalMachine }) try { using (var k = r.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\App Paths")) if (k != null) foreach (string n in k.GetSubKeyNames()) h.Add(Path.GetFileNameWithoutExtension(n)); } catch { }
            foreach (string d in RunLine.Folders(true)) try { foreach (string f in Directory.EnumerateFiles(d)) { string x = Path.GetExtension(f).ToLowerInvariant(); if (x == ".exe" || x == ".cmd" || x == ".bat") h.Add(Path.GetFileNameWithoutExtension(f)); else if (x == ".msc" || x == ".cpl") h.Add(Path.GetFileName(f)); } } catch { }
            return programs = h.OrderBy(x => x.Length).ThenBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
        }
        public static List<KeyValuePair<string, string>> For(string typed, int max)   // text, kind; off the UI thread
        {
            var o = new List<KeyValuePair<string, string>>(); string s = typed.Trim().TrimStart('"'); Action<string, string> add = (t, k) => { if (o.Count < max && !o.Exists(x => x.Key.Equals(t, StringComparison.OrdinalIgnoreCase))) o.Add(new KeyValuePair<string, string>(t, k)); };
            foreach (string h in History()) if (h.StartsWith(s, StringComparison.OrdinalIgnoreCase)) add(h, "Used before");
            if (s == "") { foreach (string x in Starters) add(x, ""); return o; }
            int cut = s.LastIndexOf('\\'); string full = Environment.ExpandEnvironmentVariables(s);
            if (cut >= 0 && !full.StartsWith(@"\\"))   // folders; never searches the network by itself
                try
                {
                    int c = full.LastIndexOf('\\'); string dir = full.Substring(0, c + 1), rest = full.Substring(c + 1), shown = s.Substring(0, cut + 1); if (dir == "\\") dir = Path.GetPathRoot(RunLine.Home);
                    if (Path.IsPathRooted(dir)) { foreach (string d in Directory.EnumerateDirectories(dir, rest + "*").Where(x => (File.GetAttributes(x) & FileAttributes.Hidden) == 0).Take(max)) add(shown + Path.GetFileName(d), "Folder"); foreach (string d in Directory.EnumerateFiles(dir, rest + "*").Take(max)) add(shown + Path.GetFileName(d), "File"); }
                }
                catch { }
            else if (cut < 0) foreach (string p in Programs().Where(x => x.StartsWith(s, StringComparison.OrdinalIgnoreCase)).Take(max)) add(p, p.EndsWith(".msc") ? "Tool" : "Program");
            return o;
        }
    }

    // Win+R.
    public static class RunBox
    {
        internal static Func<RunPlan, bool, IntPtr, int> Launch = RunLine.Start; internal static Action<string> Folder = Takeover.OpenFiles;
        const double W = 460, RowH = 34; const int Rows = 5;
        [DllImport("shell32.dll", EntryPoint = "#61", CharSet = CharSet.Unicode)] static extern void RunFileDlg(IntPtr owner, IntPtr icon, string dir, string title, string text, uint flags);

        public static void Open() { if (!Parts.On("run")) { Windows(); return; } try { Show(null, null); } catch (Exception e) { Log.Write("run box: " + e); Windows(); } }
        static void Windows()   // Windows' own box, from Halo's process: Shell.Application's FileRun is posted to the first tray window, and that is Halo's
        {
            var t = new Thread(delegate() { try { RunFileDlg(IntPtr.Zero, IntPtr.Zero, RunLine.Home, null, null, 0); } catch (Exception e) { Log.Write("Windows' Run: " + e.Message); } }) { IsBackground = true, Name = "run" }; t.SetApartmentState(ApartmentState.STA); t.Start();
        }
        class Row { public Border Box; public TextBlock Text, Kind; }

        internal static void Show(string sample, string sampleError)   // the two texts are for the preview pictures
        {
            if (!Flyout.Toggle("run")) return; Mon m = Takeover.Here(); Dispatcher ui = Dispatcher.CurrentDispatcher; Flyout f = null; int turn = 0, sel = -1; bool busy = false, quiet = false; var list = new List<KeyValuePair<string, string>>(); string typed = "";
            var q = new TextBox { FontSize = 16, Foreground = Ui.White, CaretBrush = Ui.White, SelectionBrush = Ui.AccentB, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(0), FontFamily = Ui.Font, VerticalContentAlignment = VerticalAlignment.Center, MaxLength = 2000, ContextMenu = null, FocusVisualStyle = null };
            var ghost = Ui.T("Program, folder, document or web address", 15, Ui.B(110, 255, 255, 255), false).At(2, 0, 0, 0); ghost.IsHitTestVisible = false; var field = new Grid { ClipToBounds = true }; field.Children.Add(ghost); field.Children.Add(q);
            var logo = new Logo(18) { VerticalAlignment = VerticalAlignment.Center }.At(14, 0, 11, 0); DockPanel.SetDock(logo, System.Windows.Controls.Dock.Left); var inside = new DockPanel(); inside.Children.Add(logo); inside.Children.Add(field);
            var box = new Border { Child = inside, Height = 44, Padding = new Thickness(0, 0, 12, 0), CornerRadius = new CornerRadius(10), Background = Ui.Faint, BorderBrush = Ui.Line, BorderThickness = new Thickness(1), Cursor = Cursors.IBeam }; box.MouseLeftButtonDown += delegate { q.Focus(); };
            var way = Ui.T("Open Windows\u2019 Run", 11.5, Ui.Dim, false); var wayB = Ui.Button(way, delegate { if (f != null) f.Shut(); Windows(); }, null); wayB.HorizontalAlignment = HorizontalAlignment.Right; var head = new Grid { Margin = new Thickness(4, 0, 0, 9) }; head.Children.Add(Ui.T("Run", 15, null, true)); head.Children.Add(wayB);

            // five fixed rows, so the glass keeps its size while you type
            var stage = new Grid { Height = Rows * RowH, Margin = new Thickness(0, 9, 0, 7), ClipToBounds = true }; var glowAt = new TranslateTransform(); var glow = new Border { Height = RowH, VerticalAlignment = VerticalAlignment.Top, CornerRadius = new CornerRadius(8), Background = Ui.Hover, RenderTransform = glowAt, Opacity = 0 }; stage.Children.Add(glow);
            var rows = new List<Row>(); Action<bool> go = null; Action mark = null;
            for (int i = 0; i < Rows; i++)
            {
                int n = i; var r = new Row { Text = Ui.T("", 13, null, false), Kind = Ui.T("", 11.5, Ui.Dim, false) }; DockPanel.SetDock(r.Kind, System.Windows.Controls.Dock.Right); r.Kind.Margin = new Thickness(12, 0, 0, 0); var d = new DockPanel(); d.Children.Add(r.Kind); d.Children.Add(r.Text);
                r.Box = new Border { Child = d, Height = RowH, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, i * RowH, 0, 0), Padding = new Thickness(12, 0, 12, 1), Background = Ui.Clear, Visibility = Visibility.Hidden };
                r.Box.MouseMove += delegate { if (sel != n && n < list.Count) { sel = n; mark(); } }; r.Box.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { if (n >= list.Count) return; e.Handled = true; quiet = true; q.Text = list[n].Key; quiet = false; go(false); }; rows.Add(r); stage.Children.Add(r.Box);
            }
            const string Help = "Enter  run        Ctrl+Shift+Enter  as administrator"; var foot = Ui.T("", 12, Ui.Dim, false); foot.Text = Help; var oops = Ui.T("", 13, Ui.B(255, 255, 178, 140), false).At(12, 6, 12, 0); oops.TextWrapping = TextWrapping.Wrap; oops.VerticalAlignment = VerticalAlignment.Top; stage.Children.Add(oops); var footBox = new Border { Child = foot, Height = 34, Padding = new Thickness(4, 0, 4, 0) };
            Action<string> bad = s => { oops.Text = s ?? ""; if (s != null) { turn++; list = new List<KeyValuePair<string, string>>(); sel = -1; glow.Opacity = 0; foreach (Row r in rows) r.Box.Visibility = Visibility.Hidden; } };   // the message takes the place of the suggestions
            mark = delegate
            {
                bool still = Config.Now.AnimationMs == 0 || glow.Opacity == 0; if (sel < 0) { glow.Opacity = 0; return; } glow.Opacity = 1;
                if (still) { glowAt.BeginAnimation(TranslateTransform.YProperty, null); glowAt.Y = sel * RowH; } else glowAt.BeginAnimation(TranslateTransform.YProperty, Ui.Ease(sel * RowH, 170));
            };
            Action<List<KeyValuePair<string, string>>> fill = l => { list = l; sel = -1; mark(); for (int i = 0; i < Rows; i++) { bool has = i < l.Count; rows[i].Box.Visibility = has ? Visibility.Visible : Visibility.Hidden; if (has) { rows[i].Text.Text = l[i].Key; rows[i].Kind.Text = l[i].Value; } } };
            Action look = delegate { int mine = ++turn; string s = typed; ThreadPool.QueueUserWorkItem(delegate { List<KeyValuePair<string, string>> l; try { l = RunHints.For(s, Rows); } catch { return; } ui.BeginInvoke(new Action(delegate { if (mine == turn) fill(l); })); }); };
            q.TextChanged += delegate { ghost.Visibility = q.Text == "" ? Visibility.Visible : Visibility.Collapsed; if (quiet) return; bad(null); typed = q.Text; look(); };
            Action<int> pick = n => { sel = n; mark(); quiet = true; q.Text = n < 0 ? typed : list[n].Key; q.CaretIndex = q.Text.Length; quiet = false; };
            go = admin =>
            {
                string line = q.Text.Trim(); if (line == "" || busy) return; busy = true; bad(null); IntPtr owner = f == null ? IntPtr.Zero : f.H;
                var t = new Thread(delegate()
                {
                    int code = 0; string what = line, err = null; RunPlan p = null;
                    try { p = RunLine.Plan(line); if (p == null) code = 2; else { what = p.File; if (!p.Folder) code = Launch(p, admin, owner); } } catch (Exception e) { err = e.Message; Log.Write("run: " + e.Message); }
                    ui.BeginInvoke(new Action(delegate
                    {
                        busy = false; if (code == 1223) return;   // "No" at the administrator question: keep the text
                        if (code != 0 || err != null) { bad(err ?? RunLine.Explain(code, what)); q.SelectAll(); return; }
                        RunHints.Add(line); if (f != null) f.Shut(); if (p.Folder) Folder(p.File);
                    }));
                }) { IsBackground = true, Name = "run" }; t.SetApartmentState(ApartmentState.STA); t.Start();
            };
            q.PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter) { e.Handled = true; go((Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) == (ModifierKeys.Control | ModifierKeys.Shift)); }
                else if (e.Key == Key.Down && list.Count > 0) { e.Handled = true; pick(sel + 1 >= list.Count ? -1 : sel + 1); }
                else if (e.Key == Key.Up && list.Count > 0) { e.Handled = true; pick(sel < 0 ? list.Count - 1 : sel - 1); }
                else if (e.Key == Key.Tab && list.Count > 0) { e.Handled = true; string x = list[Math.Max(0, sel)].Key; if (list[Math.Max(0, sel)].Value == "Folder") x += "\\"; q.Text = x; q.CaretIndex = x.Length; }
            };
            var body = Ui.Col(head, box, stage, footBox); if (sample != null) { quiet = true; q.Text = sample; quiet = false; fill(RunHints.For(sample == "" ? "" : sample, Rows)); if (list.Count > 1 && sampleError == null) { sel = 1; mark(); } if (sampleError != null) bad(sampleError); }
            f = new Flyout(m, "run", body, W); f.Drop((m.Full.L + m.Full.R) / 2, m.Full.T + (int)(m.Full.H * 0.24), true); if (App.Preview) return;
            var past = RunHints.History(); quiet = true; if (past.Count > 0) q.Text = past[0]; quiet = false; q.SelectAll(); q.Focus(); Keyboard.Focus(q); look();   // like Windows: the last line stands ready
        }
    }
}

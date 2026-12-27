using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Halo
{
    // Pictures and tests of the file manager. Everything happens in a made-up folder beside the pictures; FileOps refuses anything outside it.
    static class FilesTest
    {
        static string root, home; static readonly StringBuilder log = new StringBuilder(); static int bad;
        static void Pump(Func<bool> until, int ms) { var c = Stopwatch.StartNew(); do { Dispatcher.CurrentDispatcher.Invoke(new Action(delegate { }), DispatcherPriority.ApplicationIdle); Thread.Sleep(4); } while (!until() && c.ElapsedMilliseconds < ms); }
        static void Is(string what, bool ok) { if (!ok) bad++; log.AppendLine((ok ? "ok    " : "FAIL  ") + what); }
        static void Prepare()
        {
            root = Path.Combine(Path.GetDirectoryName(App.outDir.TrimEnd('\\')), "test"); home = Path.Combine(root, "home"); FileOps.Fence = root; FileOps.Silent = true; if (!Directory.Exists(home)) Seed();
            FilesApp.Places = new List<Place> { new Place("Desktop", home + "\\Desktop", "\uE8FC"), new Place("Documents", home + "\\Documents", "\uE8A5"), new Place("Downloads", home + "\\Downloads", "\uE896"), new Place("Pictures", home + "\\Pictures", "\uE91B"), new Place("Music", home + "\\Music", "\uE8D6"), new Place("Videos", home + "\\Videos", "\uE714") };
            FilesApp.TestDrives = new List<FileDrive> { new FileDrive { Root = "C:\\", Kind = 3, Label = "System", Total = 1e12, Free = 4.1e11 }, new FileDrive { Root = "D:\\", Kind = 3, Label = "Projects", Total = 2e12, Free = 1.1e11 }, new FileDrive { Root = "E:\\", Kind = 2, Label = "Stick", Total = 6.4e10, Free = 5.1e10 } };
            FilesApp.State.Pins = new List<string> { home + "\\Documents\\Garden house" }; FilesApp.State.StarFiles = new List<string>(); FilesApp.TestRecent = Directory.GetFiles(home + "\\Documents\\Garden house").Concat(Directory.GetFiles(home + "\\Pictures")).Take(9).Select(Item).ToList();
        }
        static FileItem Item(string p) { var f = new FileInfo(p); return new FileItem { Dir = Path.GetDirectoryName(p), Name = f.Name, Size = f.Length, Time = f.LastWriteTime.ToFileTime(), Attr = (uint)f.Attributes }; }
        static void Write(string p, int size, int days) { Directory.CreateDirectory(Path.GetDirectoryName(p)); File.WriteAllBytes(p, new byte[size]); File.SetLastWriteTime(p, DateTime.Now.AddDays(-days).AddMinutes(-days * 47)); }
        static void Seed()
        {
            string g = home + "\\Documents\\Garden house\\"; foreach (string s in new[] { "Desktop", "Downloads", "Music", "Videos", "Documents\\Letters", "Documents\\Empty shelf", "Documents\\Recipes", "Documents\\Garden house\\Drawings", "Documents\\Garden house\\Photos of the site", "Documents\\Garden house\\Quotes" }) Directory.CreateDirectory(home + "\\" + s);
            Write(g + "Plan 1.pdf", 1240000, 3); Write(g + "Plan 2.pdf", 1510000, 1); Write(g + "Plan 10.pdf", 905000, 0); Write(g + "Budget.xlsx", 48200, 1); Write(g + "Notes from the builder.txt", 2100, 0); Write(g + "Timber list with every length and the supplier for each piece.docx", 73000, 12); Write(g + "Website.html", 9100, 40); Write(g + "Model.zip", 38400000, 8); Write(g + "Garden song.mp3", 5200000, 300); Write(g + "readme.md", 900, 25); Write(g + "Data.json", 14000, 6); Write(g + "Drawings\\Roof.svg", 5000, 2); Write(g + "Quotes\\Plan for the roof.pdf", 91000, 2); Write(home + "\\Documents\\Letters\\Planning letter.docx", 21000, 90);
            Write(g + "hidden notes.ini", 100, 9); File.SetAttributes(g + "hidden notes.ini", FileAttributes.Hidden);
            Directory.CreateDirectory(home + "\\Pictures\\Summer"); Color[] c = { Color.FromRgb(255, 178, 140), Color.FromRgb(120, 160, 255), Color.FromRgb(90, 180, 150), Color.FromRgb(200, 120, 190), Color.FromRgb(240, 210, 120), Color.FromRgb(80, 100, 150), Color.FromRgb(220, 90, 90) }; string[] n = { "Lake at dusk.png", "Mountain road.png", "Old bridge.png", "Harbour.png", "Dunes.png", "Forest path in the rain, long name.png", "Tulips.png" };
            for (int i = 0; i < c.Length; i++) { var v = new DrawingVisual(); int w = i % 3 == 1 ? 300 : 480, h = i % 3 == 1 ? 450 : 320; using (var d = v.RenderOpen()) { d.DrawRectangle(new LinearGradientBrush(c[i], Color.FromRgb(24, 28, 48), 90), null, new Rect(0, 0, w, h)); d.DrawEllipse(Brushes.White, null, new Point(w * 0.72, h * 0.25), 24, 24); d.DrawRectangle(Brushes.Black, null, new Rect(0, h - 30, w, 30)); } var b = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); b.Render(v); var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(b)); using (var f = File.Create(home + "\\Pictures\\" + n[i])) p.Save(f); }
            dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); dynamic l = sh.CreateShortcut(home + "\\Pictures\\Garden house.lnk"); l.TargetPath = home + "\\Documents\\Garden house"; l.Save();
        }
        static FilesShell shell; static Border host;
        static FilesPane Start(double w, double h, string path)
        {
            shell = new FilesShell(null); FilesApp.TestShell = shell; host = new Border { Child = shell, Width = w, Height = h }; System.Windows.Documents.TextElement.SetFontFamily(host, Ui.Font); System.Windows.Documents.TextElement.SetForeground(host, Ui.White); shell.Tab(path, true); Lay(); Pump(() => !shell.Now.Loading, 4000); Lay(); return shell.Now;
        }
        static void Lay() { host.Measure(new Size(host.Width, host.Height)); host.Arrange(new Rect(0, 0, host.Width, host.Height)); host.UpdateLayout(); }
        static void Snap(string name) { Lay(); Pump(() => FileImages.Waiting == 0, 3000); Pump(() => false, 260); Lay(); double w = host.Width, h = host.Height; host.Child = null; App.Shoot(shell, w, h, name); shell.Close(); FilesApp.TestShell = null; }

        public static void Pictures()
        {
            Prepare(); string g = home + "\\Documents\\Garden house"; FilesState s = FilesApp.State;
            Start(1080, 700, null); Snap("f-home"); var p = Start(1080, 700, g); shell.Tab(home + "\\Pictures", false); p.View.Pick(new[] { g + "\\Budget.xlsx", g + "\\Plan 2.pdf" }, false); p.Toast("\u201COld plan.pdf\u201D moved to the Recycle Bin", true); Snap("f-list");
            s.View = "grid"; p = Start(1080, 700, home + "\\Pictures"); p.View.Only(2); Snap("f-grid"); s.Details = true; p = Start(1180, 700, home + "\\Pictures"); p.View.Only(2); Snap("f-details"); s.Details = false; s.View = "list";
            p = Start(1080, 560, home + "\\Documents"); p.Try("plan", true); Pump(() => !p.Searching, 3000); Snap("f-search"); p = Start(1080, 560, null); p.Try("plan", true); Pump(() => !p.Searching, 3000); Snap("f-home-search"); p = Start(1080, 560, g); p.Try("cmd", false); Snap("f-command"); Start(900, 480, home + "\\Documents\\Empty shelf"); Snap("f-empty"); Start(900, 480, home + "\\Documents\\Gone"); Snap("f-error");
            p = Start(900, 480, g); p.View.Pick(new[] { g + "\\Plan 10.pdf" }, false); p.Rename(); Snap("f-rename"); Start(540, 900, g); Snap("f-narrow"); s.View = "grid"; Start(1880, 1000, g); Snap("f-wide"); s.View = "list";
        }

        static FileResult Do(FileJob j) { FileResult r = null; j.Done = x => r = x; FileOps.Run(j); Pump(() => r != null, 15000); return r ?? new FileResult { Error = "no answer" }; }
        static FileResult Back() { FileResult r = null; if (!FileOps.Undo(new RECT(), (x, u) => r = x)) return new FileResult { Error = "nothing to undo" }; Pump(() => r != null, 15000); return r ?? new FileResult { Error = "no answer" }; }
        static List<string> L(params string[] s) { return s.ToList(); }
        public static void Run()
        {
            try { Prepare(); Test(); } catch (Exception e) { bad++; log.AppendLine("FAIL  " + e); } log.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); File.WriteAllText(Path.Combine(App.outDir, "files-test.txt"), log.ToString());
        }
        static void Test()
        {
            string t = root + "\\work" + Environment.TickCount; Directory.CreateDirectory(t + "\\sub"); FileOps.Trace = new List<string[]>(); Func<string, string> at = n => t + "\\" + n; Func<string, string> read = q => File.Exists(q) ? File.ReadAllText(q) : null; FileResult r;
            r = Do(new FileJob { Op = FileOp.Folder, To = t, Name = "New folder" }); Is("new folder", r.Ok && Directory.Exists(at("New folder"))); r = Do(new FileJob { Op = FileOp.Folder, To = t, Name = "New folder" }); Is("second new folder gets another name: " + (r.Made.Count > 0 ? Fp.Name(r.Made[0]) : r.Error), r.Ok && r.Made.Count == 1 && !Fp.Same(r.Made[0], at("New folder")) && Directory.Exists(r.Made[0]));
            r = Back(); Is("undo new folder " + r.Error, r.Ok && Directory.GetDirectories(t).Length == 2); r = Do(new FileJob { Op = FileOp.File, To = t, Name = "New text file.txt" }); Is("new text file", r.Ok && new FileInfo(at("New text file.txt")).Length == 0);
            File.WriteAllText(at("a.txt"), "aaa"); File.WriteAllText(at("b.txt"), "bbb"); r = Do(new FileJob { Op = FileOp.Rename, From = L(at("a.txt")), Name = "A \u00E9\u6587 & 'x' %1.txt" }); Is("rename to odd characters " + r.Error, r.Ok && read(at("A \u00E9\u6587 & 'x' %1.txt")) == "aaa"); r = Back(); Is("undo rename " + r.Error, r.Ok && read(at("a.txt")) == "aaa");
            r = Do(new FileJob { Op = FileOp.Rename, From = L(at("a.txt")), Name = "A.txt" }); Is("rename only the case", Directory.GetFiles(t, "a.txt").Select(Path.GetFileName).First() == "A.txt"); r = Do(new FileJob { Op = FileOp.Rename, From = L(at("A.txt")), Name = "a?.txt" }); Is("bad name refused", r.Error != null && File.Exists(at("A.txt")));
            r = Do(new FileJob { Op = FileOp.Copy, From = L(at("a.txt"), at("b.txt")), To = at("sub") }); Is("copy two " + r.Error, r.Ok && read(at("sub\\a.txt")) == "aaa" && read(at("sub\\b.txt")) == "bbb" && File.Exists(at("a.txt")) && r.Undo != null && r.Undo.Pairs.Count == 2); r = Back(); Is("undo copy " + r.Error, r.Ok && !File.Exists(at("sub\\a.txt")) && read(at("a.txt")) == "aaa");
            r = Do(new FileJob { Op = FileOp.Copy, From = L(at("a.txt")), To = t, KeepBoth = true }); Is("copy beside itself: " + (r.Made.Count > 0 ? Fp.Name(r.Made[0]) : r.Error), r.Ok && r.Made.Count == 1 && read(r.Made[0]) == "aaa" && read(at("a.txt")) == "aaa" && !Fp.Same(r.Made[0], at("a.txt")));
            r = Do(new FileJob { Op = FileOp.Move, From = L(at("a.txt")), To = at("sub") }); Is("move " + r.Error, r.Ok && !File.Exists(at("a.txt")) && read(at("sub\\a.txt")) == "aaa"); File.WriteAllText(at("a.txt"), "other"); r = Back(); Is("undo move is refused when the place is taken", r.Error != null && read(at("a.txt")) == "other" && read(at("sub\\a.txt")) == "aaa");
            r = Do(new FileJob { Op = FileOp.Copy, From = L(at("a.txt")), To = at("sub") }); Is("after replacing a file, undo is not offered", r.Undo == null); r = Do(new FileJob { Op = FileOp.Move, From = L(at("a.txt")), To = t }); Is("move to the same place does nothing", r.Ok && File.Exists(at("a.txt")));
            Directory.CreateDirectory(at("tree\\deep")); File.WriteAllText(at("tree\\deep\\x.txt"), "xxx"); r = Do(new FileJob { Op = FileOp.Move, From = L(at("tree")), To = at("tree\\deep") }); Is("folder into itself refused", r.Error != null && File.Exists(at("tree\\deep\\x.txt"))); r = Do(new FileJob { Op = FileOp.Move, From = L(at("tree")), To = at("sub") }); bool mv = r.Ok && File.Exists(at("sub\\tree\\deep\\x.txt")); r = Back(); Is("move folder and undo " + r.Error, mv && r.Ok && read(at("tree\\deep\\x.txt")) == "xxx");
            r = Do(new FileJob { Op = FileOp.Recycle, From = L(at("tree"), at("b.txt")) }); bool gone = r.Ok && !Directory.Exists(at("tree")) && !File.Exists(at("b.txt")); Is("recycle " + r.Error + (r.Undo == null ? " (not in the bin!)" : ""), gone && r.Undo != null && r.Undo.Pairs.Count == 2); r = Back(); Is("restore from the bin " + r.Error, r.Ok && read(at("tree\\deep\\x.txt")) == "xxx" && read(at("b.txt")) == "bbb");
            r = Do(new FileJob { Op = FileOp.Delete, From = L(at("New text file.txt")) }); Is("permanent delete, no undo", r.Ok && !File.Exists(at("New text file.txt")) && r.Undo == null);
            File.WriteAllText(at("dot"), "keep"); using (var f = new FileStream(Make("\\\\?\\" + at("dot.")), FileAccess.Write)) f.WriteByte(1); r = Do(new FileJob { Op = FileOp.Recycle, From = L(at("dot.")) }); Is("name ending in a dot is refused, its neighbour is safe", r.Error != null && read(at("dot")) == "keep"); var seen = new List<string>(); FileList.Read(t, i => { seen.Add(i.Name); return true; }); Is("name ending in a dot is listed", seen.Contains("dot.") && seen.Contains("dot")); DeleteFileW("\\\\?\\" + at("dot."));
            r = Do(new FileJob { Op = FileOp.Recycle, From = L("C:\\Windows\\notepad.exe") }); Is("outside the test folder refused", r.Error != null); r = Do(new FileJob { Op = FileOp.Recycle, From = L(at("not there")) }); Is("missing file: " + r.Error, r.Error != null);
            string deep = t; while (deep.Length < 270) { deep += "\\a long folder name to make it deep"; CreateDirectoryW("\\\\?\\" + deep, IntPtr.Zero); } int c = 0; int err = FileList.Read(Fp.Parent(deep), i => { c++; return true; }); Is("long path is listed", err == 0 && c == 1); r = Do(new FileJob { Op = FileOp.Folder, To = deep, Name = "inside" }); log.AppendLine("info  new folder at " + deep.Length + " characters: " + (r.Ok ? "works" : r.Error));
            Is("typed paths", Fp.Typed("C:", null) == "C:\\" && Fp.Typed("\"C:\\a\\..\\b\\\"", null) == "C:\\b" && Fp.Typed("sub", t) == at("sub") && Fp.Typed("..", t) == root && Fp.Typed("\\\\srv\\share\\x", null) == "\\\\srv\\share\\x" && Fp.Parent("\\\\srv\\share") == null && Fp.Parent("C:\\x") == "C:\\" && Fp.Parent("C:\\") == null && Fp.Full(t) == t);
            Is("shortcut to a folder", Sh.Target(home + "\\Pictures\\Garden house.lnk") == home + "\\Documents\\Garden house"); int m = 0, m2 = 0; var th = new Thread(delegate() { m = ShellHost.Probe(t, L("a.txt", "b.txt")); m2 = ShellHost.Probe(t, L()); }); th.SetApartmentState(ApartmentState.STA); th.Start(); Pump(() => !th.IsAlive, 12000); Is("Windows' own menu: " + m + " and " + m2 + " entries", m > 5 && m2 > 3);

            // ---- the pane itself
            var clock = Stopwatch.StartNew(); var p = Start(1000, 700, t); log.AppendLine("info  shell built and first folder shown in " + clock.ElapsedMilliseconds + " ms, folder read " + p.ReadMs.ToString("0.0") + " ms"); int before = p.View.Items.Count; p.View.Pick(new[] { at("b.txt") }, false); File.WriteAllText(at("came later.txt"), "1"); Pump(() => p.View.Items.Count > before, 3000); Is("new file appears by itself, selection kept", p.View.Items.Count == before + 1 && p.View.Selected.Count == 1 && p.View.Selected[0].Name == "b.txt");
            File.WriteAllText(at("b.txt"), "longer now"); Pump(() => p.View.Items.Any(i => i.Name == "b.txt" && i.Size == 10), 3000); Is("changed file updates, selection kept", p.View.Items.Any(i => i.Name == "b.txt" && i.Size == 10) && p.View.Selected.Count == 1); Is("menu entries", p.ItemMenu().Count > 8 && p.BackMenu().Count > 8);
            p.Trash(false); Pump(() => !File.Exists(at("b.txt")) && !p.View.Items.Any(i => i.Name == "b.txt"), 5000); Is("Delete in the window", !File.Exists(at("b.txt")) && p.View.Selected.Count == 0); p.Undo(); Pump(() => p.View.Selected.Count == 1, 6000); Is("Ctrl+Z in the window", read(at("b.txt")) == "longer now" && p.View.Selected.Count == 1);
            p.View.All(); p.Try("came", false); Is("filtered-out files are not selected", p.View.Items.Count == 1 && p.View.Selected.Count == 1); p.Try("", false); Is("clearing the search keeps only what was seen selected", p.View.Selected.Count == 1); p.Go(at("sub")); Pump(() => !p.Loading, 3000); p.Up(); Pump(() => !p.Loading, 3000); Is("up selects the folder you came from", p.View.Selected.Count == 1 && p.View.Selected[0].Name == "sub"); shell.Close();
            p = Start(1000, 700, null); p.Try("plan", true); Pump(() => !p.Searching, 5000); Is("search from the home view goes through your folders: " + p.View.Items.Count, p.Path == null && p.View.Items.Count >= 5 && p.View.Items[0].Name == "Plan 1.pdf" && p.View.Visibility == Visibility.Visible && p.ItemMenu().Count > 3); p.Try("", false); Is("clearing it brings the home view back", p.Path == null && p.View.Visibility == Visibility.Collapsed);
            int stars = 0; Action seen1 = () => stars++; FilesApp.PinsChanged += seen1; string fav = home + "\\Documents\\Garden house\\Budget.xlsx"; FilesApp.Pin(fav, true, true); Is("a file can be a favourite", FilesApp.Pinned(fav) && FilesApp.State.StarFiles.Count == 1 && FilesApp.State.Pins.Count == 1 && stars == 1); FilesApp.Pin(fav, false, true); Is("and stop being one", !FilesApp.Pinned(fav) && stars == 2); FilesApp.PinsChanged -= seen1; shell.Close();
            if (Directory.Exists(root + "\\big")) { clock.Restart(); p = Start(1000, 700, root + "\\big"); double first = clock.ElapsedMilliseconds; int n = p.View.Items.Count; clock.Restart(); int k = 0; double worst = 0; for (double y = 0; y < 60000; y += 250) { double s0 = clock.Elapsed.TotalMilliseconds; p.View.Scroll(y, false); worst = Math.Max(worst, clock.Elapsed.TotalMilliseconds - s0); k++; } double each = clock.Elapsed.TotalMilliseconds / k; Is(n + " files: complete after " + first + " ms, read+sort " + p.ReadMs.ToString("0") + " ms; scroll step " + each.ToString("0.0") + " ms, worst " + worst.ToString("0.0") + ", rows alive " + p.View.Shown, n >= 100000 && p.View.Shown < 40); clock.Restart(); p.View.All(); log.AppendLine("info  select all " + clock.ElapsedMilliseconds + " ms"); shell.Close(); }
            FilesApp.TestShell = null; clock.Restart(); var w = new FilesWindow(null); new WindowInteropHelper(w).EnsureHandle(); log.AppendLine("info  window made (not shown) in " + clock.ElapsedMilliseconds + " ms"); long st = N.GetLong(w.H, -16).ToInt64(), ex = N.GetLong(w.H, -20).ToInt64(); Is("window: resizable, titled, not a tool window, known to the tiler", (st & 0x40000) != 0 && (st & 0xC00000) == 0xC00000 && (st & 0x30000) == 0x30000 && (ex & 0x80) == 0 && N.GetWindow(w.H, 4) == IntPtr.Zero && N.Text(w.H) == "Home" && Tiler.Own.Contains(w.H) && !N.IsWindowVisible(w.H)); w.Close(); Is("closing cleans up", Tiler.Own.Count == 0 && FilesApp.Open == 0);

            // What the tests put in the Recycle Bin comes out again and is removed from the test folder.
            foreach (string[] x in Binned()) { if (Fp.Exists(x[1])) Do(new FileJob { Op = FileOp.Delete, From = L(x[1]) }); r = Do(new FileJob { Op = FileOp.Restore, Undoing = true, Pairs = new List<string[]> { x } }); if (r.Ok) Do(new FileJob { Op = FileOp.Delete, From = L(x[1]) }); }
            log.AppendLine("info  test files left in the Recycle Bin: " + Binned().Count);
        }
        static List<string[]> Binned()   // only what came from the test folder
        {
            var l = new List<string[]>(); dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); foreach (dynamic i in sh.NameSpace(10).Items()) { string from = (string)i.ExtendedProperty("System.Recycle.DeletedFrom") ?? ""; if (!Fp.Under(from, root)) continue; string bin = (string)i.Path, n = (string)i.Name; if (Fp.Ext(n) != Fp.Ext(bin)) n += Fp.Ext(bin); l.Add(new[] { bin, Fp.Join(from, n) }); } return l;
        }
        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFileW(string n, uint a, uint s, IntPtr x, uint d, uint f, IntPtr t);
        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern bool DeleteFileW(string n);
        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern bool CreateDirectoryW(string n, IntPtr a);
        static Microsoft.Win32.SafeHandles.SafeFileHandle Make(string p) { return CreateFileW(p, 0x40000000, 0, IntPtr.Zero, 2, 0x80, IntPtr.Zero); }
    }
}

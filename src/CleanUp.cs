using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace Halo
{
    // One kind of thing that can be cleared.
    class CleanKind
    {
        public string Id = "", Name = "", What = "", Glyph = "\uE74D", Blocked; public bool Tick, Ticked, Admin, Unknown; public long Bytes; public int Files;   // Blocked: why it is not possible now. Unknown: only an administrator can see how much it is.
        public Func<Func<bool>, Swept> Count, Clear; public Func<string> Check;
        public string Size { get { return Unknown ? "Unknown until you allow it" : Bytes == 0 ? "Empty" : Fp.Size(Bytes); } }
    }
    class OldFile { public string Path = ""; public long Bytes; public DateTime Date; public bool Ticked; }
    class Big { public string Path = ""; public long Bytes; public bool Dir; }

    static class CleanUp
    {
        static string At(Environment.SpecialFolder f) { return Environment.GetFolderPath(f, Environment.SpecialFolderOption.DoNotVerify); }
        static readonly string local = At(Environment.SpecialFolder.LocalApplicationData), roam = At(Environment.SpecialFolder.ApplicationData), data = At(Environment.SpecialFolder.CommonApplicationData), win = At(Environment.SpecialFolder.Windows), low = Path.Combine(Path.GetDirectoryName(local) ?? "", "LocalLow");
        static Swept Sum(IEnumerable<string> dirs, DateTime? before, Func<bool> stop) { var s = new Swept(); foreach (string d in dirs) s.Add(CleanDisk.Size(d, before, stop)); return s; }
        static Swept Wipe(IEnumerable<string> dirs, DateTime? before, Func<bool> stop) { var s = new Swept(); foreach (string d in dirs) if (!stop()) s.Add(CleanDisk.Clear(d, before, null, stop)); return s; }
        static CleanKind Folders(string id, string name, string what, bool tick, DateTime? before, params string[] dirs) { return new CleanKind { Id = id, Name = name, What = what, Tick = tick, Count = stop => Sum(dirs, before, stop), Clear = stop => Wipe(dirs, before, stop) }; }

        // ---- browsers: only the folders with copies of web pages. Cookies, passwords and history are never in these.
        internal static readonly string[] Stored = { "Cache", "Code Cache", "GPUCache", "DawnCache", "DawnGraphiteCache", "DawnWebGPUCache", "GrShaderCache", "ShaderCache", "GraphiteDawnCache" };
        internal static List<string> Caches(string user)
        {
            var l = new List<string>(); var homes = new List<string> { user }; foreach (Ent e in CleanDisk.List(user)) if (e.Dir && !e.Link && (e.Name == "Default" || e.Name.StartsWith("Profile ") || e.Name == "Guest Profile")) homes.Add(Fp.Join(user, e.Name));
            foreach (string h in homes) foreach (Ent e in CleanDisk.List(h)) if (e.Dir && !e.Link && Stored.Contains(e.Name, StringComparer.OrdinalIgnoreCase)) l.Add(Fp.Join(h, e.Name)); return l;
        }
        internal static bool Runs(string exe) { var l = Process.GetProcessesByName(exe); foreach (Process p in l) p.Dispose(); return l.Length > 0; }
        static CleanKind Browser(string name, string exe, Func<List<string>> dirs)
        {
            Func<string> open = () => Runs(exe) ? "Close " + name + " first" : null; return new CleanKind { Id = "web-" + exe + name.Length, Name = "Stored pages of " + name, Glyph = "\uE774", What = "Copies of pages and pictures. Bookmarks, passwords, history and sign-ins stay.", Check = open, Count = stop => Sum(dirs(), null, stop), Clear = stop => open() != null ? new Swept() : Wipe(dirs(), null, () => stop() || Runs(exe)) };
        }
        static void Browsers(List<CleanKind> l)
        {
            string[] t = { "Brave", "brave", "BraveSoftware\\Brave-Browser\\User Data", "Chrome", "chrome", "Google\\Chrome\\User Data", "Vivaldi", "vivaldi", "Vivaldi\\User Data", "Edge", "msedge", "Microsoft\\Edge\\User Data", "Opera", "opera", "Opera Software\\Opera Stable", "Opera GX", "opera", "Opera Software\\Opera GX Stable" };
            for (int i = 0; i < t.Length; i += 3) { string dir = Path.Combine(local, t[i + 2]); if (Directory.Exists(dir)) l.Add(Browser(t[i], t[i + 1], () => Caches(dir))); }
            string fox = Path.Combine(local, "Mozilla\\Firefox\\Profiles"); if (Directory.Exists(fox)) l.Add(Browser("Firefox", "firefox", () => CleanDisk.List(fox).Where(e => e.Dir && !e.Link).SelectMany(e => new[] { "cache2", "startupCache", "shader-cache" }.Select(c => Fp.Join(Fp.Join(fox, e.Name), c))).Where(Directory.Exists).ToList()));
        }

        // ---- the list
        static DateTime Limit { get { return DateTime.UtcNow.AddDays(-2); } }
        static string[] WinTemp { get { return new[] { Path.Combine(win, "Temp") }; } }
        static string[] Dumps { get { return new[] { Path.Combine(win, "Minidump"), Path.Combine(win, "LiveKernelReports"), Path.Combine(data, "Microsoft\\Windows\\WER\\ReportArchive"), Path.Combine(data, "Microsoft\\Windows\\WER\\ReportQueue") }; } }
        public static Func<List<CleanKind>> Kinds = Real;
        static List<CleanKind> Real()
        {
            if (App.Preview) return new List<CleanKind>(); var l = new List<CleanKind>(); string temp = SetClean.Temp(); if (SetClean.Safe(temp)) l.Add(Folders("temp", "Temporary files", "Left by programs, and not touched for two days", true, Limit, temp));
            l.Add(Folders("crash", "Crash reports of programs", "Only useful for somebody who is looking for the cause of a crash", true, null, Path.Combine(local, "CrashDumps"), Path.Combine(local, "Microsoft\\Windows\\WER\\ReportArchive"), Path.Combine(local, "Microsoft\\Windows\\WER\\ReportQueue")));
            string exp = Path.Combine(local, "Microsoft\\Windows\\Explorer"); Func<string, bool> thumb = n => n.StartsWith("thumbcache_", StringComparison.OrdinalIgnoreCase) && n.EndsWith(".db", StringComparison.OrdinalIgnoreCase); l.Add(new CleanKind { Id = "thumbs", Name = "Small previews of pictures", What = "Windows makes them again. The ones it is using now stay.", Glyph = "\uE91B", Tick = true, Count = stop => new Swept { Bytes = CleanDisk.List(exp).Where(e => !e.Dir && thumb(e.Name)).Sum(e => e.Size) }, Clear = stop => Files(exp, thumb) });
            string[] shade = { "NVIDIA\\DXCache", "NVIDIA\\GLCache", "NVIDIA\\OptixCache", "AMD\\DxCache", "AMD\\DxcCache", "AMD\\VkCache", "AMD\\GLCache", "D3DSCache" }; l.Add(Folders("shaders", "Prepared graphics of games", "Games have to make them again: the first time they start slower and may stutter. Only useful when a game looks wrong.", false, null, shade.Select(s => Path.Combine(local, s)).Concat(new[] { Path.Combine(low, "NVIDIA\\PerDriverVersion\\DXCache"), Path.Combine(low, "Intel\\ShaderCache") }).ToArray())); l[l.Count - 1].Glyph = "\uE7FC";
            Browsers(l);
            l.Add(new CleanKind { Id = "bin", Name = "Recycle bin", What = "Everything in it is gone for good after this", Count = stop => { SetSum b = SetClean.Read().Bin; return new Swept { Bytes = b.Bytes, Files = b.Files }; }, Clear = stop => { SetSum b = SetClean.Read().Bin; SetSystem.Now.EmptyBin(); return new Swept { Bytes = Math.Max(0, b.Bytes - SetClean.Read().Bin.Bytes), Files = b.Files }; } });
            Action<string, string, string, string> admin = (id, name, what, glyph) => l.Add(new CleanKind { Id = id, Name = name, What = what + " Windows asks for your permission.", Glyph = glyph, Admin = true, Unknown = true }); admin("wintemp", "Temporary files of Windows", "Not touched for two days.", "\uE74D"); admin("windumps", "Crash reports of Windows", "Only useful for finding the cause of a blue screen.", "\uE74D"); admin("updates", "Old parts of Windows updates", "Windows\u2019 own cleaner takes them out. This can take a quarter of an hour, and the last updates can still be undone.", "\uE895"); admin("delivery", "Updates kept for other PCs", "Windows shares downloaded updates with PCs nearby. Its own command clears them.", "\uE896"); return l;
        }
        static Swept Files(string dir, Func<string, bool> want) { var s = new Swept(); foreach (Ent e in CleanDisk.List(dir)) if (!e.Dir && !e.Link && want(e.Name)) CleanDisk.File(Fp.Long(Fp.Join(Fp.Full(dir), e.Name)), null, s); return s; }

        // Installers that have been in Downloads for more than two weeks.
        static readonly string[] setups = { ".exe", ".msi", ".msix", ".msixbundle", ".appx", ".appxbundle" };
        public static Func<List<OldFile>> Setups = () => App.Preview ? new List<OldFile>() : Old(SetClean.Downloads(), DateTime.UtcNow.AddDays(-14));
        internal static List<OldFile> Old(string dir, DateTime before) { if (string.IsNullOrEmpty(dir)) return new List<OldFile>(); return CleanDisk.List(dir).Where(e => !e.Dir && !e.Link && !e.Away && setups.Contains(Fp.Ext(e.Name)) && CleanDisk.Old(e.Write, e.Made, before)).Select(e => new OldFile { Path = Fp.Join(dir, e.Name), Bytes = e.Size, Date = e.Made.ToLocalTime() }).OrderByDescending(x => x.Bytes).ToList(); }

        // ---- the parts for which Windows wants an administrator: Halo asks Windows once, does only these fixed things, and ends.
        internal static readonly string[] Fixed = { "wintemp", "windumps", "updates", "delivery" };
        // KB that were freed, or less than zero: it did not happen.
        static long Asked(List<string> ids)
        {
            if (App.Preview) return -1; string l = string.Join(",", ids.Where(i => Fixed.Contains(i))); if (l == "") return 0;
            try { using (var p = Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, "--clean " + l) { Verb = "runas", UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden })) { if (p == null) return -1; p.WaitForExit(); return p.ExitCode; } } catch (Win32Exception) { return -1; }
        }
        public static int Helper(string[] a)
        {
            var ids = a.Length > 1 ? a[1].Split(',').Where(i => Fixed.Contains(i)).ToList() : new List<string>(); if (ids.Count == 0 || App.Preview) return -2; var s = new Swept(); Func<bool> no = () => false; try
            {
                if (ids.Contains("wintemp")) s.Add(Wipe(WinTemp, Limit, no)); if (ids.Contains("windumps")) { s.Add(Wipe(Dumps, null, no)); CleanDisk.File(Fp.Long(Path.Combine(win, "MEMORY.DMP")), null, s); }
                if (ids.Contains("delivery")) s.Bytes += Freed(() => Quiet("WindowsPowerShell\\v1.0\\powershell.exe", "-NoProfile -NonInteractive -Command \"Delete-DeliveryOptimizationCache -Force\"", 5)); if (ids.Contains("updates")) s.Bytes += Freed(() => Quiet("Dism.exe", "/Online /Cleanup-Image /StartComponentCleanup /NoRestart /Quiet", 90));
            }
            catch (Exception e) { Log.Write("cleaning up: " + e.Message); } return (int)Math.Min(int.MaxValue, s.Bytes / 1024);
        }
        static long Freed(Action a) { var d = new DriveInfo(Path.GetPathRoot(win)); long was = d.TotalFreeSpace; a(); return Math.Max(0, d.TotalFreeSpace - was); }   // these say nothing about sizes themselves
        static void Quiet(string exe, string args, int minutes) { using (var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, exe), args) { UseShellExecute = false, CreateNoWindow = true })) p.WaitForExit(minutes * 60000); }

        // Clears what is ticked. Not on the UI thread. say: what is being done now.
        public static string Clean(List<CleanKind> l, List<OldFile> files, Action<string> say, Func<bool> stop)
        {
            var s = new Swept(); var notes = new List<string>(); foreach (CleanKind k in l.Where(x => !x.Admin)) { if (stop()) break; say(k.Name); string no = k.Check == null ? null : k.Check(); if (no != null) { notes.Add(no + "."); continue; } try { s.Add(k.Clear(stop)); } catch (Exception e) { Log.Write("clean " + k.Id + ": " + e.Message); notes.Add(k.Name + " did not work."); } }
            var ask = l.Where(x => x.Admin).Select(x => x.Id).ToList(); if (ask.Count > 0 && !stop()) { say(ask.Contains("updates") ? "Windows is cleaning. This can take a quarter of an hour" : "The parts of Windows"); long kb = Asked(ask); if (kb < 0) notes.Add("The parts of Windows were left alone, because it did not get your permission."); else s.Bytes += kb * 1024; }
            long binned = 0; if (files.Count > 0 && !stop()) { say("Installers"); string why = Bin(files.Select(f => f.Path).ToList()); foreach (OldFile f in files) if (!Fp.Exists(f.Path)) binned += f.Bytes; if (why != null) notes.Add(why); }
            return Say(s, binned) + (notes.Count > 0 ? " " + string.Join(" ", notes) : "");
        }
        internal static Func<List<string>, string> Bin = l => Leftover.Bin(l);
        internal static string Say(Swept s, long binned) { return (s.Bytes == 0 && binned == 0 ? "Nothing was cleared." : s.Bytes > 0 ? "Freed " + Fp.Size(s.Bytes) + (s.Files > 0 ? " (" + s.Files.ToString("N0") + (s.Files == 1 ? " file)" : " files)") : "") + "." : "") + (binned > 0 ? (s.Bytes > 0 ? " " : "") + "Installers of " + Fp.Size(binned) + " are in the recycle bin; empty it to get that space." : "") + (s.Busy > 0 ? " " + s.Busy.ToString("N0") + (s.Busy == 1 ? " file was" : " files were") + " in use and stayed." : ""); }

        // ---- the biggest files and folders: only for looking
        public static Func<string, Func<bool>, Action<string>, List<Big>> Biggest = Walk;
        internal static List<Big> Walk(string root, Func<bool> stop, Action<string> say)
        {
            const int most = 15; var files = new List<Big>(); var dirs = new List<Big>(); long floor = 0; int seen = 0; string skip = Fp.Same(Fp.Root(win), Fp.Root(root)) ? win : null;
            Action<List<Big>, Big, int> keep = (l, b, n) => { int i = l.FindIndex(x => x.Bytes < b.Bytes); if (i < 0) { if (l.Count < n) l.Add(b); return; } l.Insert(i, b); if (l.Count > n) l.RemoveAt(n); };
            Func<string, int, long> walk = null; walk = (d, deep) =>
            {
                if (stop()) return 0; long sum = 0, top = 0; if (++seen % 400 == 0) say(d); foreach (Ent e in CleanDisk.List(d))
                {
                    if (e.Link) continue; if (e.Dir) { string p = Fp.Join(d, e.Name); if (deep > 200 || skip != null && Fp.Same(p, skip)) continue; long n = walk(p, deep + 1); sum += n; top = Math.Max(top, n); continue; }
                    if (e.Away) continue; sum += e.Size; if (e.Size > floor || files.Count < most) { keep(files, new Big { Path = Fp.Join(d, e.Name), Bytes = e.Size }, most); if (files.Count == most) floor = files[most - 1].Bytes; }
                }
                if (deep > 0 && sum > 50L << 20 && top < sum * 0.8) keep(dirs, new Big { Path = d, Bytes = sum, Dir = true }, most); return sum;   // a folder that is nearly all one folder would only say the same twice
            }; walk(root, 0); return stop() ? null : dirs.Concat(files).ToList();
        }
    }

    // The "Free space" tab.
    static class CleanPage
    {
        static string last;   // what the last cleaning did, while this window is open
        static volatile bool busy;
        public static void Build(SetPage p, Func<bool> live, Action<Action> bye)
        {
            bool gone = false; bye(delegate { gone = true; }); var card = p.Card(); Action start = null, scan = null; var where = p.View;
            start = delegate { var go = SetTap.Button("Look", () => scan(), 1); p.Lines.RemoveAll(l => l.Key == AppPages.Free); p.Fill(card, new[] { new SetLine("\uEDA2", AppPages.Free, last ?? "Halo looks for files that nobody needs. You choose what goes.", go) }); };
            scan = delegate
            {
                bool quit = false; Func<bool> stop = () => quit || gone; var end = SetTap.Button("Stop", delegate { quit = true; start(); }, 0); var line = new SetLine("\uE895", "Looking\u2026", "This takes a moment. Nothing is deleted.", end); p.Fill(card, new[] { line }); List<CleanKind> kinds = null; List<OldFile> files = null;
                Action work = delegate { kinds = CleanUp.Kinds(); foreach (CleanKind k in kinds) { if (stop()) return; k.Ticked = k.Tick; if (k.Check != null) k.Blocked = k.Check(); if (k.Count == null) continue; CleanKind x = k; if (!SetView.Sync) p.Dispatcher.BeginInvoke(new Action(delegate { if (live() && !stop()) line.Say(x.Name); })); try { Swept s = k.Count(stop); k.Bytes = s.Bytes; k.Files = s.Files; } catch (Exception e) { Log.Write("look " + k.Id + ": " + e.Message); } } files = CleanUp.Setups(); };
                Action then = delegate { if (live() && !stop() && files != null) Show(p, card, kinds, files, live, start); }; if (SetView.Sync) { work(); then(); return; } Task.Run(() => { try { work(); } catch (Exception e) { Log.Write("free space: " + e); files = files ?? new List<OldFile>(); kinds = kinds ?? new List<CleanKind>(); } p.Dispatcher.BeginInvoke(then); });
            };
            if (busy) p.Fill(card, new[] { new SetLine("\uE895", AppPages.Free, "Still cleaning. Open this page again in a moment.", null) }); else start(); if (SetView.Sync && Sample) scan(); BigFiles(p, live, () => gone);
        }
        internal static bool Sample;   // pictures: show the results at once
        static void Show(SetPage p, Border card, List<CleanKind> kinds, List<OldFile> files, Func<bool> live, Action start)
        {
            SetTap go = null; SetLine head = null; Action count = delegate { var on = kinds.Where(k => k.Ticked).ToList(); long n = on.Sum(k => k.Bytes) + files.Where(f => f.Ticked).Sum(f => f.Bytes); bool any = on.Count > 0 || files.Any(f => f.Ticked); head.Say(any ? "About " + Fp.Size(n) + " chosen" + (on.Any(k => k.Unknown) ? ", and what Windows finds" : "") : "Nothing chosen"); go.Opacity = any ? 1 : 0.45; go.IsHitTestVisible = any; };
            go = SetTap.Button("Clean up", delegate
            {
                var on = kinds.Where(k => k.Ticked).ToList(); var f = files.Where(x => x.Ticked).ToList(); var text = new StackPanel(); text.Children.Add(new SetScroll(SetPaint.Wrap(string.Join("\n", on.Select(k => k.Name + (k.Unknown ? "" : ", " + k.Size)).Concat(f.Select(x => Fp.Name(x.Path) + ", to the recycle bin"))), 12.5, null, false)) { MaxHeight = 230, Margin = new Thickness(0, 0, 0, 12) }); text.Children.Add(AppPages.Small("Except for installers, this is deleted at once and cannot be undone. Files in use stay."));
                p.View.Ask("Clean this up?", text, "Clean up", "Cancel", true, delegate
                {
                    if (App.Preview || busy) return; busy = true; bool quit = false; SetLine line = new SetLine("\uE895", "Cleaning\u2026", " ", SetTap.Button("Stop", delegate { quit = true; }, 0)); p.Fill(card, new[] { line }); var ui = p.Dispatcher;
                    Task.Run(() => { string r; try { r = CleanUp.Clean(on, f, s => ui.BeginInvoke(new Action(delegate { if (live()) line.Say(s); })), () => quit); } catch (Exception e) { r = "It did not work: " + e.Message; } Log.Write("free space: " + r); busy = false; ui.BeginInvoke(new Action(delegate { last = r; if (live()) start(); })); });
                }, null);
            }, 1);
            var again = SetTap.Button("Close", start, 0); again.Margin = new Thickness(0, 0, 8, 0); head = new SetLine("\uEDA2", AppPages.Free, " ", Ui.Row(again, go)); var l = new List<UIElement> { head };
            foreach (CleanKind k in kinds.Where(x => x.Bytes > 0 || x.Unknown || x.Blocked != null))
            {
                CleanKind x = k; if (x.Blocked != null) { x.Ticked = false; l.Add(new SetLine(x.Glyph, x.Name, x.Blocked + (x.Bytes > 0 ? "  \u00B7  " + x.Size : ""), SetPaint.Icon("\uE72E", 12, Ui.Dim))); continue; }
                SetTick t = null; Action flip = delegate { x.Ticked = !x.Ticked; t.Show(x.Ticked); count(); }; t = new SetTick(x.Ticked, flip); var size = Ui.T(x.Unknown ? "" : x.Size, 12.5, Ui.B(205, 255, 255, 255), false).At(0, 0, 14, 0); l.Add(new SetLine(x.Glyph, x.Name, x.What, Ui.Row(size, t)) { Tap = flip });
            }
            if (files.Count > 0)
            {
                l.Add(new SetLine("\uE896", "Old installers in Downloads", "Older than two weeks. Some may be programs that run without installing, so nothing is ticked. They go to the recycle bin.", null));
                foreach (OldFile f in files.Take(40)) { OldFile x = f; SetTick t = null; Action flip = delegate { x.Ticked = !x.Ticked; t.Show(x.Ticked); count(); }; t = new SetTick(false, flip); l.Add(new SetLine(null, Fp.Name(x.Path), Fp.Size(x.Bytes) + "  \u00B7  " + x.Date.ToString("d MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture), t) { MinHeight = 46, Tap = flip }); }
            }
            p.Lines.RemoveAll(x => x.Key == AppPages.Free); p.Fill(card, l); count();
        }
        static void BigFiles(SetPage p, Func<bool> live, Func<bool> gone)
        {
            const string key = "Biggest files and folders"; var card = p.Card(); var roots = App.Preview ? new List<string> { "C:\\", "D:\\" } : DriveInfo.GetDrives().Where(d => { try { return d.DriveType == DriveType.Fixed && d.IsReady; } catch (Exception) { return false; } }).Select(d => d.Name).ToList(); if (roots.Count == 0) { card.Visibility = Visibility.Collapsed; return; }
            int at = Math.Max(0, roots.FindIndex(r => Fp.Same(r, Path.GetPathRoot(Environment.SystemDirectory)))); Action start = null, look = null; List<Big> found = null; string sub = "Only for looking. A click shows it in Files.";
            start = delegate
            {
                var tools = Ui.Row(); if (roots.Count > 1) { var d = new SetDrop(roots.Select(r => r.TrimEnd('\\')).ToArray(), at, n => at = n); d.Margin = new Thickness(0, 0, 8, 0); tools.Children.Add(d); } tools.Children.Add(SetTap.Button("Look", () => look(), 0)); var l = new List<UIElement> { new SetLine("\uE9D9", key, sub, tools) };
                if (found != null) { bool dirs = false, files = false; foreach (Big b in found) { if (b.Dir && !dirs) { dirs = true; l.Add(new Border { Child = Ui.T("Folders", 12, Ui.Dim, true), Padding = new Thickness(16, 10, 16, 8) }); } if (!b.Dir && !files) { files = true; l.Add(new Border { Child = Ui.T("Files", 12, Ui.Dim, true), Padding = new Thickness(16, 10, 16, 8) }); } Big x = b; l.Add(new SetLine(b.Dir ? "\uE8B7" : "\uE8A5", Fp.Name(b.Path), Fp.Parent(b.Path), Ui.T(Fp.Size(b.Bytes), 12.5, Ui.B(205, 255, 255, 255), false)) { MinHeight = 46, Tap = () => Files.Open(x.Path), ToolTip = SetPaint.Tip(b.Path) }); } }
                p.Lines.RemoveAll(x => x.Key == key); p.Fill(card, l);
            };
            look = delegate
            {
                bool quit = false; var line = new SetLine("\uE895", "Measuring " + roots[at].TrimEnd('\\') + "\u2026", " ", SetTap.Button("Stop", delegate { quit = true; }, 0)); p.Fill(card, new[] { line }); string root = roots[at]; Action<List<Big>> then = r => { found = r; sub = r == null ? "Stopped." : (Fp.Same(root, Path.GetPathRoot(Environment.SystemDirectory)) ? "Without Windows itself. " : "") + "A click shows it in Files."; start(); };
                Func<List<Big>> work = () => CleanUp.Biggest(root, () => quit || gone(), s => p.Dispatcher.BeginInvoke(new Action(delegate { if (live() && !quit) line.Say(s); }))); if (SetView.Sync) { then(work()); return; }
                new Thread(delegate() { List<Big> r = null; try { r = work(); } catch (Exception e) { Log.Write("biggest files: " + e); } p.Dispatcher.BeginInvoke(new Action(delegate { if (live()) then(r); })); }, 8 << 20) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "biggest files" }.Start();
            }; start(); if (SetView.Sync && Sample) look();
        }
    }
}

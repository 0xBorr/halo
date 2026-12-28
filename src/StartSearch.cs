using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Halo
{
    // Names people use for the same app, in English and Dutch, and the tools of Windows that start with a command. No UI, unit tested.
    static class StartNames
    {
        // beginning of the id, or name of its program | name in Halo (empty = keep) | other names
        static readonly string[][] apps = @"Microsoft.Windows.Explorer|Files|file explorer,explorer,windows explorer,verkenner,bestandsverkenner,windows verkenner,bestanden,mappen,folders,this pc,deze pc,halo files
windows.immersivecontrolpanel|Settings|instellingen,halo settings,halo instellingen,windows settings,windows instellingen,configuratie,preferences,voorkeuren,opties
Microsoft.WindowsNotepad_||notes,halo notes,notities,notepad,kladblok,text editor,teksteditor
Microsoft.Paint_||paint,tekenen,tekening,draw,drawing
Microsoft.WindowsCalculator_||calculator,rekenmachine,calc
Microsoft.Windows.Photos_||photos,fotos,pictures,afbeeldingen,plaatjes
Microsoft.WindowsTerminal_||terminal,halo terminal,console,command line,opdrachtregel
Microsoft.ScreenSketch_||snip,snipping tool,knipprogramma,screenshot,schermafbeelding,schermafdruk
Microsoft.Windows.ControlPanel||control panel,control,configuratiescherm
Microsoft.WindowsStore_||store,microsoft store,app store,winkel
Microsoft.WindowsAlarms_||clock,klok,alarm,wekker,timer,stopwatch
Microsoft.WindowsCamera_||camera,webcam
Microsoft.WindowsSoundRecorder_||sound recorder,geluidsrecorder,opnemen,voice recorder
Microsoft.Windows.AdministrativeTools||windows tools,systeembeheer,administrative tools
MSEdge||edge,microsoft edge".Split('\n').Select(l => l.Trim().Split('|')).ToArray();
        // command | name | other names
        static readonly string[][] tools = @"cmd|Command Prompt|opdrachtprompt,dos,command line
powershell|Windows PowerShell|powershell
regedit|Registry Editor|register editor,registereditor,registry,register,regedt32
control|Control Panel|configuratiescherm
msconfig|System Configuration|systeemconfiguratie,boot options,opstartopties
msinfo32|System Information|systeeminformatie,system info,systeeminfo
devmgmt.msc|Device Manager|apparaatbeheer,drivers,stuurprogrammas,devices
compmgmt.msc|Computer Management|computerbeheer
diskmgmt.msc|Disk Management|schijfbeheer,partitions,partities,format disk
services.msc|Services|services,windows services
eventvwr|Event Viewer|logboeken,event log
taskschd.msc|Task Scheduler|taakplanner
taskmgr|Task Manager|taakbeheer,processes,processen
resmon|Resource Monitor|broncontrole
perfmon|Performance Monitor|prestatiemeter
dxdiag|DirectX Diagnostic Tool|directx
cleanmgr|Disk Clean-up|schijfopruiming,disk cleanup
dfrgui|Defragment and Optimise Drives|defragmenteren,schijven optimaliseren,trim
mstsc|Remote Desktop Connection|verbinding met extern bureaublad,rdp
charmap|Character Map|speciale tekens,special characters
osk|On-Screen Keyboard|schermtoetsenbord
magnify|Magnifier|vergrootglas
winver|About Windows|windows version,windows versie
appwiz.cpl|Programs and Features|programmas en onderdelen
ncpa.cpl|Network Connections|netwerkverbindingen,network adapters
sysdm.cpl|System Properties|systeemeigenschappen,environment variables,omgevingsvariabelen
firewall.cpl|Windows Defender Firewall|firewall
powercfg.cpl|Power Options|energiebeheer,power plan
optionalfeatures|Windows Features|windows onderdelen,turn windows features on or off
gpedit.msc|Local Group Policy Editor|groepsbeleid,group policy
certmgr.msc|Certificates|certificaten".Split('\n').Select(l => l.Trim().Split('|')).ToArray();

        // The program behind an app's id, without ending: "{1AC14E77-...}\cmd.exe" -> "cmd". Empty for store apps.
        internal static string Base(string id) { id = id ?? ""; int i = id.LastIndexOf('\\'); string f = id.Substring(i + 1).ToLowerInvariant(); if (f.EndsWith(".exe") || f.EndsWith(".msc") || f.EndsWith(".cpl")) return f.Substring(0, f.Length - 4); return i >= 0 ? f : ""; }
        static string Bare(string cmd) { return cmd.EndsWith(".msc") || cmd.EndsWith(".cpl") ? cmd.Substring(0, cmd.Length - 4) : cmd; }
        static string[] Row(string id) { return apps.FirstOrDefault(a => id.StartsWith(a[0], StringComparison.OrdinalIgnoreCase)); }
        // What it is called in Halo, and the other names it can be found by.
        internal static string Name(AppItem a, bool files) { string[] r = Row(a.Id); return r == null || r[1] == "" || r[1] == "Files" && !files ? a.Name : r[1]; }
        internal static string[] Also(AppItem a)
        {
            var l = new List<string> { a.Name }; string[] r = Row(a.Id); if (r != null) l.AddRange(r[2].Split(',')); string b = Base(a.Id); if (b != "") { l.Add(b); r = tools.FirstOrDefault(t => Bare(t[0]) == b); if (r != null) { l.Add(r[1]); l.AddRange(r[2].Split(',')); } } return l.Select(StartFind.Fold).Where(x => x != "").Distinct().ToArray();
        }
        internal class Tool { public string Command, Name; public StartTerm Term; public string[] Also; }
        internal static readonly Tool[] Tools = tools.Select(t => new Tool { Command = t[0], Name = t[1], Term = new StartTerm(t[1], (t[0] + "," + Bare(t[0]) + "," + t[2]).Split(',')), Also = (t[0] + "," + Bare(t[0]) + "," + t[2]).Split(',').Select(StartFind.Fold).ToArray() }).ToArray();
        internal static string Same(string command) { return Bare(command.ToLowerInvariant().Replace(".exe", "")); }
    }

    // The list of apps without what nobody needs twice.
    static class StartList
    {
        static readonly Regex bits = new Regex(@"\s*\((x86|x64|32[- ]?bits?|64[- ]?bits?)\)\s*$", RegexOptions.IgnoreCase), small = new Regex(@"\((x86|32[- ]?bits?)\)\s*$", RegexOptions.IgnoreCase), junk = new Regex(@"\b(read ?me|release notes|documentation|user guide|user manual|module docs|faqs?|support cent(er|re)|website|web site|license|licence|what'?s new)\b", RegexOptions.IgnoreCase);
        // Manuals, web pages and uninstallers. A program that is made to uninstall others ("Revo Uninstaller") is an app.
        internal static bool Noise(AppItem a)
        {
            if (Games.Is(a.Id)) return false; string i = a.Id.ToLowerInvariant(), n = StartFind.Fold(a.Name); if (i.StartsWith("http") || new[] { ".chm", ".html", ".htm", ".pdf", ".txt", ".url", ".rtf", ".hlp" }.Any(i.EndsWith)) return true;
            return (n.StartsWith("uninstall ") || n.StartsWith("verwijder ") || n.StartsWith("deinstall") || n == "uninstall") && n != "uninstall tool" || junk.IsMatch(a.Name);
        }
        // Halo itself: it is already there.
        static bool Self(AppItem a) { return !Games.Is(a.Id) && (a.Name == "Halo" || a.Name == "HaloSetup"); }
        static readonly string[] keep = { "cmd", "taskmgr", "snippingtool", "mspaint", "notepad", "control", "powershell", "calc", "mstsc", "magnify", "osk" }, tips = { "Microsoft.GetHelp_", "Microsoft.Getstarted_", "Microsoft.WindowsFeedbackHub_", "Microsoft.Windows.SecHealthUI", "MicrosoftWindows.Client.CBS_" };
        // Old tools and tips of Windows: found when you look for them, not shown in the lists.
        internal static bool Quiet(AppItem a) { string i = a.Id; if (tips.Any(t => i.StartsWith(t, StringComparison.OrdinalIgnoreCase))) return true; if (i.StartsWith("{D65231B0", StringComparison.OrdinalIgnoreCase)) return true; return (i.StartsWith("{1AC14E77", StringComparison.OrdinalIgnoreCase) || i.StartsWith("{F38BF404", StringComparison.OrdinalIgnoreCase)) && !keep.Contains(StartNames.Base(i)); }
        public static List<AppItem> Clean(IEnumerable<AppItem> all, bool files)
        {
            return all.Where(a => a != null && !string.IsNullOrEmpty(a.Name) && !string.IsNullOrEmpty(a.Id) && !Noise(a) && !Self(a)).Select(a => new { Was = a, Name = StartNames.Name(a, files) }).GroupBy(x => { string k = StartFind.Fold(bits.Replace(x.Name, "")); return k == "" ? x.Name : k; })
                .Select(g => g.OrderBy(x => small.IsMatch(x.Name) || x.Was.Id.StartsWith("{D65231B0", StringComparison.OrdinalIgnoreCase) ? 1 : 0).ThenBy(x => Games.Is(x.Was.Id) || x.Was.Id.StartsWith("windows.immersivecontrolpanel", StringComparison.OrdinalIgnoreCase) ? 0 : 1).First()).Select(x => x.Name == x.Was.Name ? x.Was : new AppItem { Id = x.Was.Id, Name = x.Name }).ToList();
        }
        // What is worth showing beside the best match. Without anything good, guesses are welcome.
        internal static bool Worth(double best, double score) { return score >= (best >= 780 ? 700 : best >= 560 ? 450 : 1); }
        internal const int Most = 6;
    }

    // Files for the search in Start: words at the beginning of a name, from the index of Windows, else a short look in your own folders.
    static class StartFiles
    {
        internal static bool Dull(string p) { string x = p.ToLowerInvariant(); return x.Contains("\\appdata\\") || x.Contains("\\node_modules\\") || x.Contains("\\.") || x.Contains("\\$recycle.bin\\") || x.EndsWith(".lnk") || x.EndsWith("\\desktop.ini") || Regex.IsMatch(x, @"^[a-z]:\\(windows|programdata|program files|program files \(x86\))(\\|$)"); }
        public static List<FileItem> Find(string q, int most, Func<bool> stop)
        {
            var l = new List<FileItem>(); var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase); Action<FileItem> add = i => { if (i != null && !i.Hidden && FileFind.Rank(i.Name, q) <= 3 && !Dull(i.Path) && seen.Add(i.Path)) l.Add(i); };
            if (!FileFind.Index(null, q, 150, true, p => { if (stop()) return false; if (!Dull(p) && FileFind.Hit(Fp.Name(p), q)) add(FileFind.Item(p)); return l.Count < 80; }))
            {
                var clock = Stopwatch.StartNew(); var todo = new Queue<string>(FilesApp.Places.Select(x => x.Path)); while (todo.Count > 0 && !stop() && clock.ElapsedMilliseconds < 700) FileList.Read(todo.Dequeue(), i => { if (stop() || clock.ElapsedMilliseconds > 700) return false; if (i.Hidden) return true; if (FileFind.Hit(i.Name, q)) add(i); if (i.Folder && !FileList.Link(i) && (i.Attr & 0x40000) == 0) todo.Enqueue(i.Path); return true; });
            }
            return l.OrderBy(i => FileFind.Rank(i.Name, q)).ThenByDescending(i => i.Time).Take(most).ToList();
        }
    }

    partial class StartView
    {
        int asked; bool looking, enterWaits; readonly DispatcherTimer lookSoon = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(110) }, enterSoon = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) }; bool lookReady; string lookFor = "";
        IEnumerable<AppItem> Listed { get { return known.Where(k => !k.Quiet).Select(k => k.App); } }
        static readonly StartTerm SetupTerm = new StartTerm("Halo setup", "setup", "install apps", "installatie", "apps installeren", "bloatware");
        // Exactly the name of a settings page counts as much as the name of an app; anything less comes after the apps.
        static double Page(double p, double less) { return p >= 1000 ? 990 : p - less; } static double One(double p, int n) { return p >= 600 ? Page(p, 120) : 340 - n; }

        void Search(string s)
        {
            asked++; enterWaits = false; enterSoon.Stop(); lookSoon.Stop(); looking = false; string f = StartFind.Fold(s); var l = new List<Hit>(); var programs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Known k in known) { double p = StartFind.App(f, k.Term, StartUse.Count(k.App.Id), IsPinned(k.App.Id)); if (f != "" && k.Also.Contains(f)) p = Math.Max(p, 985); if (p <= 0) continue; AppItem a = k.App; l.Add(new Hit { Name = a.Name, Hint = "App", Id = a.Id, App = a, Score = p }); }
            { double p = StartFind.Score(f, SetupTerm); if (p > 0) l.Add(new Hit { Name = "Halo setup", Hint = "Colours, parts and apps", Glyph = "\uE9E9", Score = Page(p, 100), Go = x => Setup.Open() }); }
            foreach (StartPage g in StartPage.All) { double p = StartFind.Score(f, g.Term); if (p > 0) { string u = "ms-settings:" + g.Uri; string to, row; l.Add(new Hit { Name = g.Name, Hint = SetRoute.To(u, null, out to, out row) ? "Settings" : "Windows settings", Glyph = g.Glyph, Score = Page(p, 110), Go = x => Apps.Open(u, null) }); } }
            { double p = StartFind.Score(f, Guide.Term); if (p > 0) l.Add(new Hit { Name = "Guide: where is everything", Hint = "Halo", Glyph = "\uE897", Score = Page(p, 60), Go = x => Guide.Open() }); }
            foreach (Hit h in l) if (h.App != null) programs.Add(StartNames.Base(h.App.Id));
            if (f.Length > 1) foreach (StartNames.Tool t in StartNames.Tools) { double p = StartFind.Score(f, t.Term); if (t.Also.Contains(f)) p = Math.Max(p, 980); if (p <= 0 || programs.Contains(StartNames.Same(t.Command))) continue; string c = t.Command; l.Add(new Hit { Name = t.Name, Hint = "Windows tool", Glyph = "\uE90F", Score = p >= 980 ? p : p - 40, Go = x => Command(c, x) }); }
            if (f.Length > 2) { int n = 0; foreach (SetFind found1 in SetView.Hits(f)) { SetFind g = found1; if (g.Hint == "Page" || l.Exists(h => string.Equals(h.Name, g.Row, StringComparison.OrdinalIgnoreCase))) continue; l.Add(new Hit { Name = g.Label ?? g.Row, Hint = "Settings  \u00B7  " + g.Hint, Glyph = g.Glyph, Score = One(StartFind.Score(f, new StartTerm(g.Label ?? g.Row)), n), Go = x => SettingsHub.Open(g.Page, g.Row) }); if (++n == 3) break; } }   // single settings, also under another name
            if (App.Tiler != null) foreach (Win w in App.Tiler.Wins.ToList())   // open windows, by their title. The app itself is in the list already, so its windows are not listed beside it
                {
                    string title = w.Title; if (title == "") continue; double p = StartFind.Score(f, new StartTerm(title)); if (p <= 450) continue; Win v = w; string flat = " " + StartFind.Fold(title) + " "; if (l.Exists(h => h.App != null && h.Score >= 600 && (string.Equals(h.App.Id, w.Aumid, StringComparison.OrdinalIgnoreCase) || string.Equals(StartNames.Base(h.App.Id), w.Exe, StringComparison.OrdinalIgnoreCase) && w.Exe != "" || flat.Contains(" " + StartFind.Fold(h.Name) + " ")))) continue;
                    l.Add(new Hit { Name = title, Hint = "Open window", Id = w.Aumid, Path = w.Path, Glyph = null, Score = p - 130, Go = x => Dock.Go(v) });
                }
            double best = l.Count > 0 ? l.Max(x => x.Score) : 0; l.RemoveAll(x => !StartList.Worth(best, x.Score));
            hits = new List<Hit>(); string sum = StartCalc.Eval(s); if (sum != null) hits.Add(new Hit { Name = sum, Hint = "Enter to copy", Glyph = "\uE8EF", Go = x => Copy(sum) }); sumRow = sum != null;
            string url = StartFind.Url(s); int room = Math.Min(StartList.Most, max - hits.Count - 1 - (url != null ? 1 : 0)), pages = 0, wins = 0; var names = new HashSet<string>();
            foreach (Hit h in l.OrderByDescending(x => x.Score).ThenBy(x => x.Name.Length).ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)) { if (room <= 0) break; if (h.Hint != "Open window" && !names.Add(StartFind.Fold(h.Name)) || h.Hint == "Windows settings" && ++pages > 2 || h.Hint == "Open window" && ++wins > 2) continue; hits.Add(h); room--; }
            if (url != null) hits.Add(new Hit { Name = "Open " + s, Hint = "Web", Glyph = "\uE774", Tail = true, Go = x => Apps.Open(url, null) });
            hits.Add(new Hit { Name = "Search the web for \u201C" + s + "\u201D", Hint = Web.Name, Glyph = "\uE721", Tail = true, Go = x => Web.Search(s) }); sel = 0; LayHits();
            if (App.Preview || !awake || s.Length < 2) return; looking = true; lookFor = s; if (!lookReady) { lookReady = true; lookSoon.Tick += delegate { lookSoon.Stop(); Look(lookFor, asked); }; enterSoon.Tick += delegate { enterSoon.Stop(); if (enterWaits && mode == 1) { enterWaits = false; if (hits.Count > 0) Run(hits[0], false); } }; } lookSoon.Start();
        }
        bool sumRow;
        void LayHits()
        {
            while (rows.Count < hits.Count) rows.Add(ResultRow(rows.Count));
            for (int i = 0; i < rows.Count; i++)
            {
                Row r = rows[i]; Hit h = i < hits.Count ? hits[i] : null; r.Hit = h; r.Box.Visibility = h == null ? Visibility.Collapsed : Visibility.Visible; if (h == null) continue;
                bool result = sumRow && i == 0; r.Name.Text = result ? "= " + h.Name : h.Name; r.Name.FontSize = result ? 17 : 14; r.Name.FontWeight = result ? FontWeights.SemiBold : FontWeights.Normal; r.Hint.Text = h.Hint; if (h.Glyph != null) r.Face.Glyph(h.Glyph); else r.Face.App(h.Id, h.Path, h.Name);
            }
            foundBox.Height = hits.Count * RowH; foundBox.Width = W; found.Jump(0); for (int i = 0; i < rows.Count; i++) Canvas.SetTop(rows[i].Box, RowY(i)); glowAt.BeginAnimation(TranslateTransform.YProperty, null); glowAt.Y = RowY(Math.Max(0, sel));
        }

        // Files and other commands take a moment, so they join what is already shown.
        class Late { public List<FileItem> Files = new List<FileItem>(); public string Command, Folder; }
        void Look(string s, int my)
        {
            Dispatcher ui = Body.Dispatcher; bool good = hits.Exists(h => !h.Tail && h.Score >= 700); var th = new Thread(delegate()
            {
                var r = new Late(); try
                {
                    Fp.Quiet(); Func<bool> stop = () => my != Volatile.Read(ref asked);
                    if (s.IndexOf('\\') >= 0) { string p = Fp.Typed(s, null); if (p != null && Fp.Exists(p)) { FileItem i = FileFind.Item(p); if (i != null) r.Files.Add(i); else r.Folder = p; } }
                    if (r.Files.Count == 0 && r.Folder == null) { string first = s.Split(' ')[0], x = Path.GetExtension(first).ToLowerInvariant(); if (first.Length > 1 && first.IndexOfAny("\\/:*?\"<>|".ToCharArray()) < 0 && (!good || x == ".exe" || x == ".msc" || x == ".cpl") && RunLine.Program(first) != null) r.Command = s; }
                    if (r.Files.Count == 0 && s.Length > 2 && !stop()) r.Files = StartFiles.Find(s, 3, stop);
                }
                catch (Exception e) { Log.Write("start, files: " + e.Message); }
                ui.BeginInvoke(new Action(delegate { if (my == asked && mode == 1) Join(s, r); }));
            }) { IsBackground = true, Name = "start search" }; th.Start();
        }
        internal static int Slot(int count, int tail, bool strong) { return strong ? count - tail : 0; }   // new rows come after the good answers and before the web, or on top when there are only guesses
        void Join(string s, Late r)
        {
            looking = false; Hit was = sel > 0 && sel < hits.Count ? hits[sel] : null; int tail = hits.Count(h => h.Tail); var more = new List<Hit>(); if (r.Command != null && !hits.Exists(h => h.Hint == "Windows tool" && h.Score >= 980)) more.Add(new Hit { Name = "Run " + r.Command, Hint = "Command", Glyph = "\uE756", Score = 600, Go = x => Command(r.Command, x) });
            if (r.Folder != null) more.Add(new Hit { Name = r.Folder, Hint = "Folder", Glyph = "\uE8B7", Go = x => Files.Open(r.Folder) });
            foreach (FileItem x in r.Files) { FileItem i = x; more.Add(new Hit { Name = i.Label, Hint = (i.Folder ? "Folder in " : "") + FilesApp.NameOf(i.Dir), Glyph = i.Folder ? "\uE8B7" : "\uE8A5", Go = y => { if (i.Folder) Files.Open(i.Path); else FileRun.Open(i, y, p => Files.Open(p), m => Log.Write("start, open: " + m)); } }); }
            int room = max - hits.Count; if (more.Count > room) { int cut = Math.Min(more.Count - room, hits.Count(h => !h.Tail) - 3); for (int i = 0; i < cut; i++) hits.RemoveAt(hits.Count - tail - 1); more = more.Take(Math.Max(0, max - hits.Count)).ToList(); }
            if (more.Count > 0) { hits.InsertRange(sumRow ? hits.Count - tail : Slot(hits.Count, tail, hits.Exists(h => !h.Tail && h.Score >= 560)), more); sel = was == null ? 0 : Math.Max(0, hits.IndexOf(was)); LayHits(); Aim(); }
            if (enterWaits) { enterWaits = false; enterSoon.Stop(); Run(hits[0], false); }
        }
        // Enter before the files and commands are in: wait a moment when there is nothing better than the web yet.
        bool Hold() { if (!looking || sel != 0 || hits.Count == 0 || !hits[0].Tail) return false; enterWaits = true; enterSoon.Stop(); enterSoon.Start(); return true; }
        static void Command(string line, bool admin)
        {
            var th = new Thread(delegate() { try { RunPlan p = RunLine.Plan(line); if (p == null) return; if (p.Folder) { Application.Current.Dispatcher.BeginInvoke(new Action(delegate { Files.Open(p.File); })); return; } int code = RunLine.Start(p, admin, IntPtr.Zero); if (code != 0 && code != 1223) Log.Write("command from search: " + RunLine.Explain(code, p.File)); } catch (Exception e) { Log.Write("command from search: " + e.Message); } }) { IsBackground = true }; th.SetApartmentState(ApartmentState.STA); th.Start();
        }

        // ---------------------------------------------------------------- tests, with an invented list of apps
        internal static string Best(IEnumerable<AppItem> apps, string s, int n) { var v = new StartView(); v.source = null; v.Take(apps.ToList()); v.max = 9; v.Search(s); return string.Join(",", v.hits.Where(h => !h.Tail).Take(n).Select(h => h.Name)); }
        static void Checks(Dictionary<string, Action> all) { all["start-search"] = Check; }
        static void Check()
        {
            var o = new StringBuilder(); int bad = 0; Action<string, bool> ok = (n, r) => { if (!r) bad++; o.AppendLine((r ? "ok    " : "FAIL  ") + n); }; Func<string, string, AppItem> a = (n, i) => new AppItem { Name = n, Id = i }; const string sys = "{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\\";
            var apps = new[] { a("Verkenner", "Microsoft.Windows.Explorer"), a("Instellingen", "windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel"), a("Kladblok", "Microsoft.WindowsNotepad_8wekyb3d8bbwe!App"), a("Opdrachtprompt", sys + "cmd.exe"), a("Halo", "C:\\x\\Halo.exe"), a("Discord", "com.squirrel.Discord.Discord"), a("Uninstall Discord", "x\\unins.exe"), a("Revo Uninstaller", "VS.Revo.Group"), a("Windows PowerShell", sys + "WindowsPowerShell\\v1.0\\powershell.exe"), a("Windows PowerShell (x86)", "{D65231B0-B2F1-4857-A4CE-A8E7C6EA7D27}\\WindowsPowerShell\\v1.0\\powershell.exe"), a("Visual Studio Code", "Microsoft.VisualStudioCode"), a("Git Release Notes", "x\\notes.html"), a("Hades", "steam://rungameid/1"), a("Hades\u2122", "x\\hades.lnk"), a("iSCSI-initiator", sys + "iscsicpl.exe"), a("Steam", "Valve.Steam"), a("SteamVR", "steam://rungameid/2"), a("Spotify", "Spotify.Spotify"), a("Rekenmachine", "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App") };
            var c = StartList.Clean(apps, true); Func<string, int> times = n => c.Count(x => x.Name == n); ok("one Files, one Settings", times("Files") == 1 && times("Settings") == 1 && times("Instellingen") == 0); ok("nothing twice", times("Windows PowerShell") == 1 && !c.Any(x => x.Name.Contains("x86")) && c.Count(x => x.Name.StartsWith("Hades")) == 1 && c.First(x => x.Name.StartsWith("Hades")).Id.StartsWith("steam:")); ok("no manuals, uninstallers or Halo itself; an uninstall program stays", times("Uninstall Discord") + times("Git Release Notes") + times("Halo") == 0 && times("Revo Uninstaller") == 1);
            ok("old tools stay out of the lists", StartList.Quiet(a("x", sys + "iscsicpl.exe")) && !StartList.Quiet(a("x", sys + "cmd.exe")) && !StartList.Quiet(a("Discord", "com.squirrel.Discord.Discord"))); ok("Windows' own explorer keeps its name when Halo Files is off", StartList.Clean(apps, false).Any(x => x.Name == "Verkenner"));
            var windows = App.Tiler == null ? null : App.Tiler.Wins.ToList(); if (App.Tiler != null) App.Tiler.Wins.Clear();
            try
            {
                Action<string, string> best = (q, want) => { string got = Best(apps, q, 1); ok(q + " -> " + got, got == want); }; foreach (string q in new[] { "verkenner", "files", "explorer", "file explorer", "bestanden", "verk" }) best(q, "Files"); foreach (string q in new[] { "settings", "instellingen", "halo settings" }) best(q, "Settings"); best("disc", "Discord"); best("dicsord", "Discord"); best("cmd", "Opdrachtprompt"); best("command prompt", "Opdrachtprompt"); best("regedit", "Registry Editor"); best("register editor", "Registry Editor"); best("control", "Control Panel"); best("services.msc", "Services"); best("apparaatbeheer", "Device Manager"); best("vsc", "Visual Studio Code"); best("steam", "Steam"); best("kladblok", "Kladblok"); best("notepad", "Kladblok"); best("calc", "Rekenmachine"); best("sound", "Sound"); best("geluid", "Sound");
                string many = Best(apps, "s", 20); ok("a short word does not give everything: " + many, many.Split(',').Length <= StartList.Most); string few = Best(apps, "discord", 20); ok("a full name gives little else: " + few, few.Split(',').Length <= 2); string st = Best(apps, "settings", 20); ok("Settings only once: " + st, st.Split(',').Count(x => x.IndexOf("settings", StringComparison.OrdinalIgnoreCase) >= 0) == 1);
            }
            finally { if (windows != null) App.Tiler.Wins.AddRange(windows); }
            ok("files come after good answers and before the web", Slot(4, 1, true) == 3 && Slot(1, 1, false) == 0 && Slot(3, 2, false) == 0); ok("files of programs are left out", StartFiles.Dull("C:\\Windows\\a.txt") && StartFiles.Dull("C:\\Users\\a\\AppData\\Local\\b.txt") && StartFiles.Dull("D:\\x\\.git\\c") && !StartFiles.Dull("C:\\Users\\a\\Documents\\b.txt"));
            o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); File.WriteAllText(Path.Combine(App.outDir, "start-search.txt"), o.ToString());
        }
    }
}

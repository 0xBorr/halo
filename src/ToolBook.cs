using System; using System.Collections.Generic; using System.Linq; using System.Windows; using System.Windows.Controls; using System.Windows.Input; using System.Windows.Media;
namespace Halo
{
    // One chapter of a tool that shows lists: how it is read, what a chosen row says, and what can be done with it.
    class BookPart { public string Id, Name, Glyph, None = "Nothing here"; public ToolCol[] Cols; public Func<List<ToolRow>> Read; public Action<ToolSplit, ToolRow> Tell; public Func<ToolRow, List<MenuEntry>> Do; internal ToolList List; internal ToolSplit Split; internal List<ToolRow> All; internal bool Busy; }

    // A tool with chapters at the left, a list, and facts beside it. Everything is read aside; the search works in the chapter that is open.
    abstract class ToolBook : ToolApp
    {
        protected readonly List<BookPart> Parts2 = new List<BookPart>(); ToolNav nav; string find = "", first = "";
        protected BookPart Now { get { return Parts2.Find(p => p.Id == nav.Now); } }
        protected void Ready()
        {
            nav = new ToolNav(Parts2.SelectMany(p => new[] { p.Id, p.Name, p.Glyph }).ToArray(), id => Make(Parts2.Find(p => p.Id == id))); nav.Moved = id => { BookPart p = Now; if (find != "") View.Field.Box.Text = ""; if (p.All == null) Load(p); else Fill(p, true); }; Body = nav; Hint = "Search in this list";
        }
        FrameworkElement Make(BookPart p)
        {
            p.List = new ToolList(p.Cols) { CanSort = p.Cols.Length > 1, High = 36, Empty = "Looking\u2026" }; p.Split = new ToolSplit(p.List); p.List.Chosen = r => Chose(p, r); p.List.Menu = r => { if (r == null || r.Head || p.Do == null) return; var l = p.Do(r); if (l == null || l.Count == 0) return; POINT q; N.GetCursorPos(out q); HaloMenu.Show(q.X, q.Y, l); }; return p.Split;
        }
        public override void Start() { nav.Go(first != "" && nav.Has(first) ? first : Parts2[0].Id); }
        public override void Go(string part) { if (part == "" || !nav.Has(part)) return; if (nav.Now == "") first = part; else nav.Go(part); }
        public override string Place { get { return nav.Now; } }
        public override void Find(string s) { find = s; BookPart p = Now; if (p != null && p.All != null) Fill(p, false); }
        public override bool Key(Key k, ModifierKeys m) { if (k == System.Windows.Input.Key.F5 && Now != null) { Load(Now); return true; } return false; }
        protected void Load(BookPart p)
        {
            if (p.Busy) return; p.Busy = true; View.Load(p.All == null ? "Looking\u2026" : null, p.Read, l => { p.Busy = false; p.All = l; Fill(p, true); }, e => { p.Busy = false; Log.Write("tool, " + p.Id + ": " + e.Message); p.List.Empty = e is UnauthorizedAccessException ? "This needs an administrator" : "Windows did not answer: " + e.Message; p.List.Show(new List<ToolRow>(), false); });
        }
        void Fill(BookPart p, bool keep)
        {
            if (p.List == null) return; var l = find == "" ? p.All : p.All.Where(r => !r.Head && (r.Cells.Any(c => (c ?? "").IndexOf(find, StringComparison.CurrentCultureIgnoreCase) >= 0) || (r.Sub ?? "").IndexOf(find, StringComparison.CurrentCultureIgnoreCase) >= 0)).ToList(); p.List.Empty = find == "" ? p.None : "Nothing with those words"; p.List.Show(l, keep); Chose(p, p.List.Row);
        }
        void Chose(BookPart p, ToolRow r)
        {
            bool on = r != null && !r.Head && p.Tell != null; p.Split.Show(on); if (!on) return; p.Tell(p.Split, r); var l = p.Do == null ? null : p.Do(r); if (l == null) return; var b = Wraps(); int n = 0; foreach (MenuEntry e in l) { if (e.Line || e.Off) continue; MenuEntry me = e; var t = SetTap.Button(e.Text, () => me.Go(), n++ == 0 ? 1 : 0); t.Margin = new Thickness(0, 0, 8, 8); b.Children.Add(t); } if (b.Children.Count > 0) p.Split.Info.Children.Insert(Math.Min(1, p.Split.Info.Children.Count), b);
        }
        protected void After(string say, string verb, string[] words, string done, Action good) { BookPart p = Now; View.Work(say, verb, words, r => { if (ToolWork.Good(r)) { if (good != null) good(); if (r == 0 && done != null) View.Say(done, false); } Load(p); }); }
        protected static string May { get { return Tools.Admin ? "" : "\n\nWindows asks for your permission."; } }
        protected static string Size(long b) { return b >= 1L << 40 ? (b / 1099511627776.0).ToString("0.0") + " TB" : b >= 1L << 30 ? (b / 1073741824.0).ToString(b < 10L << 30 ? "0.0" : "0") + " GB" : (b >> 20) + " MB"; }
        protected static ToolRow Title(string key, string name) { return new ToolRow("#" + key, null, name) { Head = true }; }
        protected static ToolRow Leads(string glyph, string name, string sub, string goal) { return new ToolRow(goal + "|" + name, goal, name) { Glyph = glyph, Sub = sub, Mark = SetPaint.Accent }; }
    }

    // Computer Management: what runs, what happened, the disks and the planned jobs.
    class ManageApp : ToolBook
    {
        public ManageApp()
        {
            Parts2.Add(new BookPart { Id = "services", Name = "Services", Glyph = "\uE912", Cols = new[] { new ToolCol("Name", 3), new ToolCol("Now", 90), new ToolCol("Starts", 1) }, Read = Serve, Tell = TellService, Do = DoService });
            Parts2.Add(new BookPart { Id = "events", Name = "Problems", Glyph = "\uE81C", None = "No errors in the last week. Good.", Cols = new[] { new ToolCol("What happened", 4), new ToolCol("Last", 1), new ToolCol("Times", 60) { Right = true } }, Read = Events, Tell = TellEvent });
            Parts2.Add(new BookPart { Id = "disks", Name = "Disks", Glyph = "\uEDA2", Cols = new[] { new ToolCol("Part", 3), new ToolCol("Size", 90) { Right = true }, new ToolCol("Free", 90) { Right = true } }, Read = Disks, Tell = TellPart, Do = DoPart });
            Parts2.Add(new BookPart { Id = "tasks", Name = "Planned jobs", Glyph = "\uE823", Cols = new[] { new ToolCol("Name", 3), new ToolCol("State", 90), new ToolCol("When", 2) }, Read = Jobs, Tell = TellJob, Do = DoJob });
            Parts2.Add(new BookPart { Id = "shares", Name = "Shared folders", Glyph = "\uE8F4", None = "This PC shares no folders", Cols = new[] { new ToolCol("Name", 1), new ToolCol("Folder", 2) }, Read = () => Shares.Read().Select(s => new ToolRow(s.Name, s, s.Name, s.Path) { Faint = s.Hidden, Glyph = "\uE8F4" }).ToList(), Tell = (s, r) => { var x = (ShareInfo)r.Tag; s.Head("\uE8F4", x.Name, x.Hidden ? "Windows shares this for administrators" : "Others on your network can see this"); var f = new ToolFacts(90); f.Add("Folder", x.Path); f.Add("Note", x.Note); s.Info.Children.Add(f); }, Do = r => new List<MenuEntry> { new MenuEntry("\uE838", "Open the folder", null, () => Tools.Folder(((ShareInfo)r.Tag).Path)) { Off = string.IsNullOrEmpty(((ShareInfo)r.Tag).Path) } } });
            Parts2.Add(new BookPart { Id = "more", Name = "Elsewhere in Halo", Glyph = "\uE8A7", Cols = new[] { new ToolCol("", 1) }, Read = () => new List<ToolRow> { Leads("\uE772", "Device Manager", "Every part of this PC and its driver", "tool:devices"), Leads("\uE716", "Other users", "Accounts on this PC", "account/Other users"), Leads("\uE9D9", "Performance", "Processor, memory and graphics card, live", "task:performance"), Leads("\uE74C", "Registry Editor", "The settings behind the settings", "tool:registry") }, Do = r => new List<MenuEntry> { new MenuEntry("\uE8A7", "Open", null, () => Tools.Goal((string)r.Tag)) }, Tell = (s, r) => s.Head(r.Glyph, r.Cells[0], r.Sub) }); Ready();
        }
        static List<ToolRow> Serve() { return Services.Read().OrderBy(s => s.Title, StringComparer.CurrentCultureIgnoreCase).Select(s => new ToolRow(s.Name, s, s.Title, Services.State(s.State), Services.Say(s.Mode)) { Faint = s.State == 1, Glyph = "\uE912" }).ToList(); }
        void TellService(ToolSplit s, ToolRow r)
        {
            var x = (ServiceInfo)r.Tag; s.Head("\uE912", x.Title, x.Windows ? "Part of Windows" : x.Maker); string keep = Services.Keep(x.Name); if (keep != null) s.Note(keep, Ui.Dim); if (x.About != "") s.Info.Children.Add(SetPaint.Wrap(x.About, 12.5, SetPaint.Quiet, false).At(0, 0, 0, 10)); var f = new ToolFacts(90); f.Add("Now", Services.State(x.State)); f.Add("Starts", Services.Say(x.Mode)); f.Add("Runs as", x.Account); f.Add("Program", x.Command); f.Add("Name", x.Name); s.Info.Children.Add(f);
        }
        List<MenuEntry> DoService(ToolRow r)
        {
            var x = (ServiceInfo)r.Tag; bool keep = Services.Keep(x.Name) != null || x.Mode == "boot"; var l = new List<MenuEntry>(); string[] me = { x.Name };
            if (x.State == 4 && x.Stoppable && !keep) { l.Add(new MenuEntry("\uE72C", "Start again", null, () => After("Starting again\u2026", "service-again", me, x.Title + " has started again.", null))); l.Add(new MenuEntry("\uE71A", "Stop", null, delegate { var needs = Services.Needing(x.Name); View.Warn("Stop " + x.Title + "?", (needs.Count > 0 ? "These stop with it: " + string.Join(", ", needs.Take(6)) + ".\n\n" : "") + "It comes back when you start it, or with the PC." + May, "Stop", x.Windows, () => { After("Stopping\u2026", "service-stop", me, x.Title + " has stopped.", null); return null; }); })); }
            else if (x.State == 1 && x.Mode != "disabled") l.Add(new MenuEntry("\uE768", "Start", null, () => After("Starting\u2026", "service-start", me, x.Title + " runs.", null)));
            if (!keep) { l.Add(MenuEntry.Rule); foreach (string m in new[] { "auto", "delayed", "manual", "disabled" }) { string to = m; l.Add(new MenuEntry("\uE823", "Starts: " + Services.Say(m).ToLowerInvariant(), null, delegate { Action go = () => After("Changing\u2026", "service-mode", new[] { x.Name, to }, x.Title + ": " + Services.Say(to).ToLowerInvariant() + ".", () => ToolPast.Note("service", x.Name, x.Title, x.Mode, to)); if (to != "disabled") { go(); return; } View.Warn("Never start " + x.Title + "?", "Apps or parts of Windows that need it stop working. You can change it back here." + May, "Never start it", x.Windows, () => { go(); return null; }); }) { Off = x.Mode == m, Checked = x.Mode == m }); } }
            return l;
        }
        static List<ToolRow> Events()
        {
            var o = new List<ToolRow>(); foreach (string log in new[] { "System", "Application" }) { var l = EventBook.Read(log, 2, 7); if (l.Count == 0) continue; o.Add(Title(log, log == "System" ? "Windows and drivers" : "Apps")); foreach (EventGroup g in l.OrderBy(g => g.Level).ThenByDescending(g => g.Last)) o.Add(new ToolRow(log + g.Source + g.Id + g.Text.GetHashCode(), g, g.Plain != "" ? g.Plain : EventText.Source(g.Source) + ": " + g.Text.Split('\n')[0], EventText.When(g.Last, DateTime.Now), g.Count.ToString()) { Glyph = "\uE7BA", Mark = g.Level == 1 ? SetPaint.Danger : Ui.B(255, 255, 196, 120), Order = new object[] { null, g.Last, g.Count } }); } return o;
        }
        void TellEvent(ToolSplit s, ToolRow r) { var g = (EventGroup)r.Tag; s.Head("\uE7BA", g.Plain != "" ? g.Plain : EventText.Source(g.Source), EventText.Level(g.Level) + ", " + (g.Count == 1 ? "once" : g.Count + " times") + " in the last week"); s.Info.Children.Add(ToolFacts.Text(g.Text, SetPaint.Quiet)); var f = new ToolFacts(90); f.Margin = new Thickness(0, 12, 0, 0); f.Add("From", EventText.Source(g.Source)); f.Add("Number", g.Id.ToString()); f.Add("First", EventText.When(g.First, DateTime.Now)); f.Add("Last", EventText.When(g.Last, DateTime.Now)); s.Info.Children.Add(f); }
        static List<ToolRow> Disks()
        {
            var o = new List<ToolRow>(); foreach (DiskInfo d in DiskWork.Read()) { o.Add(Title("d" + d.No, "Disk " + d.No + "   " + d.Name + "   " + Size(d.Size))); foreach (PartInfo p in d.Parts) o.Add(new ToolRow(d.No + ":" + p.No + ":" + p.From, p, (p.Letter != "" ? p.Letter + ":  " : "") + (p.Label != "" ? p.Label : p.Gap ? "Not in use" : p.Kind != "" ? p.Kind : "Part " + p.No), Size(p.Size), p.Total > 0 ? Size(p.Free) : "") { Glyph = p.Gap ? "\uE711" : "\uEDA2", Faint = p.Gap }); } return o;
        }
        void TellPart(ToolSplit s, ToolRow r) { var p = (PartInfo)r.Tag; s.Head("\uEDA2", r.Cells[0], p.System ? "Windows needs this part" : p.Gap ? "Space that belongs to no part" : p.Kind); if (p.Locked) s.Note("Locked with BitLocker.", Ui.Dim); if (p.Total > 0) s.Info.Children.Add(new PageBar(1 - p.Free / (double)p.Total, p.Free < p.Total / 10) { Margin = new Thickness(0, 2, 0, 12) }); var f = new ToolFacts(90); f.Add("Size", Size(p.Size)); if (p.Total > 0) f.Add("Free", Size(p.Free)); f.Add("Format", p.Format); f.Add("Volume", p.Volume); s.Info.Children.Add(f); s.Info.Children.Add(SetPaint.Wrap("Halo does not format disks or remove parts.", 12, Ui.Dim, false).At(0, 10, 0, 0)); }
        List<MenuEntry> DoPart(ToolRow r)
        {
            var p = (PartInfo)r.Tag; if (p.Gap || p.Volume == "") return null; string stays = DiskWork.Fixed(p.Letter); var l = new List<MenuEntry>(); if (p.Letter != "") l.Add(new MenuEntry("\uE838", "Open", null, () => Tools.Folder(p.Letter + ":\\")));
            if (p.Format != "") l.Add(new MenuEntry("\uE8AC", "Change its name", null, delegate { var box = new SetField(p.Label, "Name", null, null, false) { Height = 34 }; View.Ask("Name of this part", box, "Change", false, () => { string n = box.Box.Text.Trim(), bad = DiskWork.BadLabel(n, p.Format); if (bad != null) return bad; After("Changing\u2026", "drive-label", new[] { p.Volume, n }, "The name is changed.", () => ToolPast.Note("label", p.Volume, r.Cells[0], p.Label, n)); return null; }); }));
            if (p.Kind != "Start-up files") { var free = DiskWork.Letters(); l.Add(new MenuEntry("\uE8AB", "Change its letter", null, delegate { string to = free.FirstOrDefault() ?? ""; var pick = new SetDrop(free.Select(x => x + ":").ToArray(), 0, n => to = free[n]); View.Warn("Another letter for " + r.Cells[0].Trim() + "?", "Apps and shortcuts that point to the old letter no longer find their files." + May, "Choose", true, () => { View.Ask("Which letter?", pick, "Change", false, () => { if (to == "") return "No letter is free."; After("Changing\u2026", "drive-letter", new[] { p.Volume, to }, "It is " + to + ": now.", () => ToolPast.Note("letter", p.Volume, r.Cells[0], p.Letter, to)); return null; }); return null; }); }) { Off = stays != null || free.Count == 0 || p.System }); } return l;
        }
        static List<ToolRow> Jobs() { var all = Plans.Read(); var o = new List<ToolRow>(); foreach (bool win in new[] { false, true }) { var l = all.Where(p => p.Windows == win).OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList(); if (l.Count == 0) continue; o.Add(Title(win ? "w" : "a", win ? "Windows" : "Apps")); foreach (PlanInfo p in l) o.Add(new ToolRow(p.Path, p, p.Name, Plans.State(p), p.When) { Faint = !p.On, Glyph = "\uE823" }); } return o; }
        void TellJob(ToolSplit s, ToolRow r)
        {
            var p = (PlanInfo)r.Tag; s.Head("\uE823", p.Name, p.Windows ? "Part of Windows" : p.Author); string keep = Plans.Keep(p.Path); if (keep != null) s.Note(keep, Ui.Dim); if (p.About != "") s.Info.Children.Add(SetPaint.Wrap(p.About, 12.5, SetPaint.Quiet, false).At(0, 0, 0, 10)); var f = new ToolFacts(90); f.Add("State", Plans.State(p)); f.Add("When", p.When); f.Add("Runs", p.Runs); f.Add("Last time", p.Last == null ? "Never" : EventText.When(p.Last.Value, DateTime.Now) + ". " + Plans.Result(p.Result, true)); if (p.Next != null) f.Add("Next", p.Next.Value.ToString("g")); f.Add("Path", p.Path); s.Info.Children.Add(f);
        }
        List<MenuEntry> DoJob(ToolRow r)
        {
            var p = (PlanInfo)r.Tag; BookPart part = Now; Action<string, string, string> go = (verb, say, done) => View.Load(say, () => Plans.Do(verb, p.Path), n => { string bad = ToolWork.Say(n); if (bad != null) View.Say(bad, !ToolWork.Good(n)); else { if (verb != "task-run") ToolPast.Note("task", p.Path, p.Name, p.On ? "on" : "off", verb == "task-on" ? "on" : "off"); View.Say(done, false); } Load(part); });
            return new List<MenuEntry> { new MenuEntry("\uE768", "Run it now", null, () => go("task-run", "Starting\u2026", p.Name + " is started.")) { Off = !p.On }, p.On ? new MenuEntry("\uE711", "Switch off", null, () => View.Warn("Switch off " + p.Name + "?", "It no longer runs by itself. You can switch it on again here." + (p.Windows ? May : ""), "Switch off", p.Windows, () => { go("task-off", "Switching off\u2026", p.Name + " is off."); return null; })) { Off = Plans.Keep(p.Path) != null } : new MenuEntry("\uE73E", "Switch on", null, () => go("task-on", "Switching on\u2026", p.Name + " is on.")) };
        }
    }

    // System Configuration: how this PC starts.
    class ConfigApp : ToolBook
    {
        public ConfigApp()
        {
            Parts2.Add(new BookPart { Id = "start", Name = "Starting", Glyph = "\uE7E8", Cols = new[] { new ToolCol("", 1) }, Read = Read, Tell = Tell, Do = Do });
            Parts2.Add(new BookPart { Id = "changes", Name = "What I changed", Glyph = "\uE81C", None = "Nothing was changed with Halo's tools", Cols = new[] { new ToolCol("What", 2), new ToolCol("From and to", 2), new ToolCol("When", 1) }, Read = () => ToolPast.List().Select(c => new ToolRow(c.Kind + c.Id, c, c.Name, ToolPast.Text(c), (c.When ?? "").Replace('T', ' '))).ToList(), Tell = (s, r) => s.Head("\uE81C", r.Cells[0], r.Cells[1]), Do = r => new List<MenuEntry> { new MenuEntry("\uE7A7", "Put it back", null, delegate { BookPart p = Now; View.Load("Putting it back\u2026", () => ToolPast.Back((ToolChange)r.Tag), n => { string bad = ToolWork.Say(n); if (bad != null) View.Say(bad, !ToolWork.Good(n)); else View.Say("It is as it was.", false); Load(p); }); }) } });
            Parts2.Add(new BookPart { Id = "more", Name = "Elsewhere in Halo", Glyph = "\uE8A7", Cols = new[] { new ToolCol("", 1) }, Read = () => new List<ToolRow> { Leads("\uE7E8", "Startup apps", "What starts with this PC", "task:startup"), Leads("\uE912", "Services", "What runs in the background", "tool:management/services"), Leads("\uE823", "Planned jobs", "What runs at a set time", "tool:management/tasks"), Leads("\uE946", "System Information", "Everything about this PC", "tool:sysinfo") }, Do = r => new List<MenuEntry> { new MenuEntry("\uE8A7", "Open", null, () => Tools.Goal((string)r.Tag)) }, Tell = (s, r) => s.Head(r.Glyph, r.Cells[0], r.Sub) }); Ready();
        }
        static List<ToolRow> Read()
        {
            int m = BootWork.Mode(); string w = BootWork.Waiting; var l = new List<ToolRow> { Title("now", m == 0 ? w == "" ? "This PC starts normally" : "The next start is in safe mode" : "This PC is in safe mode now") }; if (m != 0 || w != "") l.Add(new ToolRow("normal", "normal", "Start normally again") { Glyph = "\uE73E", Mark = SetPaint.Good, Sub = "Takes the safe start away" });
            if (m == 0) { l.Add(new ToolRow("minimal", "minimal", "Safe mode, once") { Glyph = "\uE7BA", Sub = "Only what Windows needs. For when something keeps going wrong" }); l.Add(new ToolRow("network", "network", "Safe mode with network, once") { Glyph = "\uE774", Sub = "The same, with internet" }); }
            l.Add(Title("facts", "Facts")); l.Add(new ToolRow("since", "", "Started " + EventText.When(BootWork.Started(), DateTime.Now)) { Glyph = "\uE823" }); string f = BootWork.Firmware(); if (f != "") l.Add(new ToolRow("fw", "", "Starts through " + f) { Glyph = "\uE950" }); l.Add(new ToolRow("fast", "", BootWork.Fast() ? "Fast start-up is on" : "Fast start-up is off") { Glyph = "\uE945" }); return l;
        }
        void Tell(ToolSplit s, ToolRow r) { string k = (string)r.Tag; s.Head(r.Glyph, r.Cells[0], r.Sub); if (k == "minimal" || k == "network") s.Note("Only the next start. After that this PC starts normally by itself. In safe mode your PIN may not work: keep your password at hand.", Ui.B(255, 255, 206, 140)); }
        List<MenuEntry> Do(ToolRow r)
        {
            string k = (string)r.Tag; if (k == "normal") return new List<MenuEntry> { new MenuEntry("\uE73E", "Start normally", null, () => After("Changing\u2026", "boot-normal", new string[0], "The next start is an ordinary one.", () => BootWork.Waiting = "")) }; if (k != "minimal" && k != "network") return null;
            return new List<MenuEntry> { new MenuEntry("\uE7BA", "Use it at the next start", null, () => View.Load("Looking at your disk\u2026", BootWork.Encrypted, locked => View.Warn("Start in safe mode once?", (locked ? "Your disk is locked with BitLocker, so Windows may ask for its 48-digit recovery key. Do not go on without that key.\n\n" : "") + "You need your password, because a PIN often does not work there. The start after that is normal again." + May, "Use safe mode", true, () => { After("Changing\u2026", "boot-safe", new[] { k }, "Restart when you are ready. It is only for the next start.", () => BootWork.Waiting = k); return null; }))) };
        }
    }

    // Everything that stood in the old Control Panel, and where it is in Halo.
    class ControlApp : ToolBook
    {
        static readonly string[] all = {
            "#System and security", "Security|Virus protection, firewall and more|\uEA18|privacy/Windows Security", "Power options|Plans, sleep and the lid|\uE945|power", "System|Name, memory and Windows version|\uE977|system", "Device Manager|Every part and its driver|\uE772|tool:devices", "Computer Management|Services, problems, disks and jobs|\uE912|tool:management", "System Configuration|How this PC starts|\uE7E8|tool:sysconfig", "Registry Editor|The settings behind the settings|\uE74C|tool:registry", "System Information|All hardware and software|\uE946|tool:sysinfo", "Updates|Halo and Windows|\uE895|update", "Storage|How full it is, and the health of your drives|\uEDA2|system/Storage",
            "#Network", "Network and sharing|Connection, Wi-Fi and addresses|\uE774|network", "Internet options|Proxy|\uE774|network/Proxy", "Shared folders|What others can see|\uE8F4|tool:management/shares",
            "#Hardware and sound", "Devices and printers|Printers and scanners|\uE749|printers", "Bluetooth|Headphones, controllers and more|\uE702|bluetooth", "Mouse|Speed, buttons and wheel|\uE962|input", "Keyboard|Repeat, layouts and languages|\uE765|input", "Sound|Speakers, microphone and volume|\uE767|sound", "AutoPlay|What happens with a stick or card|\uE7C3|printers/AutoPlay", "Display|Resolution, scale and HDR|\uE7F4|display",
            "#Programs", "Programs and features|Installed apps, and removing them|\uE71D|apps/Installed apps", "Default programs|Which app opens what|\uE8E5|apps/Default apps", "Startup apps|What starts with this PC|\uE7E8|task:startup",
            "#You", "User accounts|Your picture and sign-in|\uE77B|account", "Other users|Add or remove somebody|\uE716|account/Other users",
            "#Look, clock and ease", "Personalisation|Themes, wallpaper and colours|\uE771|look", "Fonts|Halo\u2019s letters and your fonts|\uE8D2|look/Fonts", "Taskbar|Halo\u2019s top bar and dock|\uE90E|look/Top bar", "Date and time|Clock and time zone|\uE823|time", "Region|How dates and numbers look|\uE774|time/Numbers and dates as in", "Ease of access|Easier to see, hear and use|\uE776|access" };
        public ControlApp()
        {
            var parts = new List<ToolRow>(); foreach (string s in all) { if (s[0] == '#') { parts.Add(Title(s, s.Substring(1))); continue; } string[] w = s.Split('|'); parts.Add(Leads(w[2], w[0], w[1], w[3])); }
            Parts2.Add(new BookPart { Id = "all", Name = "Everything", Glyph = "\uE713", Cols = new[] { new ToolCol("", 1) }, Read = () => parts, Do = r => new List<MenuEntry> { new MenuEntry("\uE8A7", "Open", null, () => Tools.Goal((string)r.Tag)) }, Tell = (s, r) => s.Head(r.Glyph, r.Cells[0], r.Sub) }); Ready(); Hint = "Search the control panel";
        }
        internal static IEnumerable<string> Goals { get { return all.Where(s => s[0] != '#').Select(s => s.Split('|')[3]); } }
    }
    static class ToolBookTest
    {
        public static void Checks(Dictionary<string, Action> all)
        {
            all["book-check"] = delegate
            {
                var o = new System.Text.StringBuilder(); int bad = 0; Action<string, bool> ok = (n, r) => { if (!r) bad++; o.AppendLine((r ? "ok    " : "FAIL  ") + n); };
                foreach (string g in ControlApp.Goals) { if (g.StartsWith("task:")) continue; if (g.StartsWith("tool:")) { ok(g, Tools.Find(g.Substring(5).Split('/')[0]) != null); continue; } int i = g.IndexOf('/'); SetStop s = SetTable.Find(i < 0 ? g : g.Substring(0, i), i < 0 ? null : g.Substring(i + 1)); ok(g, s.Known && s.Page == (i < 0 ? g : g.Substring(0, i))); }
                foreach (string id in new[] { "management", "sysconfig", "control" }) { ToolDef d = Tools.Find(id); try { ok(id + " is made", d != null && d.Make() != null); } catch (Exception e) { ok(id + ": " + e.Message, false); } } string got; ok("services.msc", Tools.Route("services.msc", "", out got) && got == "management/services"); ok("msconfig", Tools.Route("msconfig", "", out got) && got == "sysconfig"); ok("control", Tools.Route("control.exe", "", out got) && got == "control");
                o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); System.IO.File.WriteAllText(System.IO.Path.Combine(App.outDir, "book-check.txt"), o.ToString());
            };
        }
    }
}

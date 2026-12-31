using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Reflection; using System.Threading.Tasks; using System.Windows; using System.Windows.Controls; using System.Windows.Media; using Edge = System.Windows.Controls.Dock;
namespace Halo
{
    // What the setup reads about this PC before it starts: only to show it and to guess how long things take. Nothing leaves the PC.
    class SetupFacts
    {
        public int Cores = 4; public double Ram = 8, Free = -1; public string Cpu = "", Card = "", Driver = ""; public DateTime DriverDate; public bool Quick;
        public static Func<SetupFacts> Read = Real; [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool GetPhysicallyInstalledSystemMemory(out long kb);
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] struct MEMORY { public uint Size, Load; public ulong Total, Free, a, b, c, d, e; } [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEMORY m);   // for PCs whose board does not say how much it has
        static SetupFacts Real()
        {
            var f = new SetupFacts { Cores = Environment.ProcessorCount }; Action<string, Action> one = (n, a) => { try { a(); } catch (Exception e) { Log.Write("setup, reading " + n + ": " + e.Message); } };
            one("processor", () => f.Cpu = Neat(Convert.ToString(Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", "")))); one("memory", () => { long kb; if (GetPhysicallyInstalledSystemMemory(out kb)) { f.Ram = Math.Round(kb / 1048576.0); return; } var m = new MEMORY { Size = 64 }; if (GlobalMemoryStatusEx(ref m)) f.Ram = Math.Round(m.Total / 1073741824.0, 1); }); one("disk", () => f.Free = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)).AvailableFreeSpace / 1073741824.0);
            one("the rest", () => { OptFacts o = OptFacts.Read(); f.Card = Neat(o.Card); f.Driver = o.Driver ?? ""; f.DriverDate = o.DriverDate; f.Quick = o.Drives.Any(d => d.Bus == "NVMe"); }); return f;
        }
        internal static string Neat(string s) { s = System.Text.RegularExpressions.Regex.Replace(s ?? "", @"\((R|TM|C)\)|\bCPU\b|@.*$|\bProcessor\b|\d+-Core", " ", System.Text.RegularExpressions.RegexOptions.IgnoreCase); return System.Text.RegularExpressions.Regex.Replace(s, @"\s+", " ").Trim(); }
        public bool Nvidia { get { return Card.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0; } }
        public string Say { get { var l = new List<string>(); if (Cpu != "") l.Add(Cpu); l.Add(Ram.ToString("0") + " GB memory"); if (Card != "") l.Add(Card); if (Free >= 0) l.Add(Free.ToString("0") + " GB free"); return string.Join("  \u00B7  ", l); } }
    }

    // A guess, given as "from - to", because nobody knows how fast the internet and the makers' servers are.
    static class SetupTime
    {
        static readonly Dictionary<string, int> big = new Dictionary<string, int> { { "Microsoft.Office", 3000 }, { "Microsoft.VisualStudio.2022.Community", 2500 }, { "Google.AndroidStudio", 1200 }, { "Docker.DockerDesktop", 600 }, { "FreeCAD.FreeCAD", 500 }, { "BlenderFoundation.Blender", 380 }, { "TheDocumentFoundation.LibreOffice", 350 }, { "GIMP.GIMP", 330 }, { "Ultimaker.Cura", 300 }, { "7zip.7zip", 2 }, { "Valve.Steam", 3 }, { "voidtools.Everything", 2 }, { "VideoLAN.VLC", 45 }, { "Notepad++.Notepad++", 6 } };
        public static int Mb(SetupApp a) { int n; return big.TryGetValue(a.Id, out n) ? n : 120; }
        static double Pace(SetupFacts f) { return f == null ? 1 : (f.Quick ? 0.8 : 1.4) * (f.Cores >= 8 ? 0.85 : f.Cores <= 4 ? 1.4 : 1); }
        // Seconds. mbit: how fast the internet is thought to be.
        internal static double Apps(ICollection<SetupApp> l, SetupFacts f, double mbit) { double load = l.Sum(a => Mb(a) * 8 / mbit + 3), put = l.Sum(a => (12 + Math.Min(240, Mb(a) * 0.12)) * Pace(f)); return l.Count == 0 ? 0 : l.Count == 1 ? load + put : Math.Max(load, put) + Math.Min(load, put) * 0.25; }   // two at a time: one is downloaded while the other is installed
        public static double Bloat(int n, SetupFacts f) { return n * 5 * Pace(f); }
        public static string Say(double lo, double hi) { int a = (int)Math.Max(1, Math.Round(lo / 60)), b = (int)Math.Ceiling(hi / 60); return hi < 50 ? "less than a minute" : b <= a ? "about " + a + (a == 1 ? " minute" : " minutes") : "about " + a + " to " + b + " minutes"; }
        public static string For(ICollection<SetupApp> l, int bloat, SetupFacts f) { double x = Bloat(bloat, f); return Say(Apps(l, f, 300) + x, Apps(l, f, 60) + x); }
        // While it runs: what really happened so far says more than the guess.
        public static string Left(int done, int all, double seconds) { if (done < 1 || all <= done || seconds < 5) return ""; double s = seconds / done * (all - done); return ", " + Say(s * 0.8, s * 1.3) + " left"; }
    }

    // Performance, Balanced or Power saving, with a tick for every part of it. Everything goes through what Halo already has, so the Optimise page can undo it.
    class PaceItem { public string Id, Name, What, Warn; public bool Best; }
    static class SetupPace
    {
        public static readonly string[] Names = { "Power saving", "Balanced", "Performance" };
        static PaceItem Of(string id, bool best) { OptItem x = Opt.Find(id); return new PaceItem { Id = id, Name = x.Title, What = x.What, Warn = (x.Admin ? "Windows asks for permission. " : "") + (x.Restart ? "Works after a restart." : ""), Best = best }; }
        public static List<PaceItem> For(int mode, SetupFacts f)
        {
            var l = new List<PaceItem> { new PaceItem { Id = "plan", Name = mode == 0 ? "Processor at 60%" : mode == 2 ? "Processor always at full speed" : "Processor speeds up when needed", What = mode == 0 ? "Cooler and quieter. Heavy work takes longer." : mode == 2 ? "All cores stay awake. Uses more power and makes more heat." : "Fast when you work, at rest when you do not.", Best = true } };
            if (f != null && f.Nvidia) l.Add(new PaceItem { Id = "card", Name = mode == 0 ? "NVIDIA card at half power" : "NVIDIA card at its normal full power", What = mode == 0 ? "Quiet fans. Games run slower." : "The limit that the maker chose. Halo does not overclock.", Warn = "Windows may ask for permission.", Best = true });
            if (mode == 0) l.Add(new PaceItem { Id = "light", Name = "Screens at " + Config.Now.Calm.Level + "%", What = "Your own brightness comes back when you leave this mode.", Best = false });
            foreach (string s in mode == 2 ? new[] { "+game-mode", "+windowed", "+vrr", "hags", "media-reserve" } : mode == 1 ? new[] { "+game-mode", "+windowed", "storage-sense" } : new[] { "+cpu-rest", "storage-sense" }) l.Add(Of(s.TrimStart('+'), s[0] == '+')); return l;
        }
        // One job in the list. null = good.
        public static string Go(int mode, ICollection<string> on, Func<string, bool, string> set)
        {
            if (App.Preview && set == null) return null; var bad = new List<string>(); if (on.Contains("plan") && !App.Preview) PaceMode.Choose(mode == 0 ? SetPages.Saver : mode == 2 ? SetPages.Quick : Guid.Empty, on.Contains("light"), on.Contains("card"));
            foreach (string id in on.Where(x => x != "plan" && x != "card" && x != "light")) { string r = (set ?? Opt.Set)(id, true); if (r != Opt.Done) bad.Add(Opt.Find(id).Title + (r == Opt.Cancelled ? " (no permission)" : "")); } return bad.Count == 0 ? null : "Not done: " + string.Join(", ", bad);
        }
    }

    // Choices that survive a wipe: a folder on another disk with the installer and one small list. Only names that Halo knows are ever read back.
    static class AfterReset
    {
        public const string Folder = "Halo after reset", List = "choices.txt";
        public static Func<List<DriveInfo>> Drives = () => { string sys = Path.GetPathRoot(Environment.SystemDirectory); return DriveInfo.GetDrives().Where(d => { try { return (d.DriveType == DriveType.Removable || d.DriveType == DriveType.Fixed) && d.IsReady && !d.Name.Equals(sys, StringComparison.OrdinalIgnoreCase) && d.AvailableFreeSpace > 50L << 20; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }).ToList(); };
        internal static void Save(string root, SetupPlan p, string exe)
        {
            string dir = Path.Combine(root, Folder); Directory.CreateDirectory(dir); if (exe != null) File.Copy(exe, Path.Combine(dir, "HaloSetup.exe"), true);
            File.WriteAllLines(Path.Combine(dir, List), p.Bloat.Select(x => "bloat " + x).Concat(p.Apps.Select(x => "app " + x)).Concat(string.IsNullOrEmpty(p.Look) ? new string[0] : new[] { "look " + p.Look }).Concat(p.Style == null ? new string[0] : new[] { "style " + p.Style.Id }).Concat(p.Pace < 0 ? new string[0] : new[] { "pace " + p.Pace }).ToArray());
            kept = Mark(p);
        }
        static string kept; static string Mark(SetupPlan p) { return string.Join(",", p.Bloat.Concat(p.Apps).OrderBy(x => x)) + p.Look + (p.Style == null ? "" : p.Style.Id) + p.Pace; } internal static bool Kept(SetupPlan p) { return kept == Mark(p); }   // saved, and nothing changed since
        internal static List<string> Read(string root) { string f = Path.Combine(root, Folder, List); var i = new FileInfo(f); return i.Exists && i.Length < 20000 ? File.ReadAllLines(f).ToList() : null; }
        internal static int Use(IEnumerable<string> l, SetupPlan p)
        {
            int n = 0; foreach (string s in l.OrderBy(x => x.StartsWith("style ") ? 0 : 1)) { int i = s.IndexOf(' '); if (i < 0) continue; string k = s.Substring(0, i), v = s.Substring(i + 1).Trim(); if (k == "bloat" && System.Text.RegularExpressions.Regex.IsMatch(v, @"^[a-z0-9\-]{1,30}\z")) { p.Bloat.Add(v); n++; } else if (k == "app" && SetupApps.All.Exists(a => a.Id == v)) { p.Apps.Add(v); n++; } else if (k == "look" && SetupTheme.Looks().Exists(x => x.Id == v)) { p.Look = v; n++; } else if (k == "style" && Styles.Find(v) != null) { p.Take(Styles.Find(v)); n++; } else if (k == "pace" && (v == "0" || v == "1" || v == "2")) { p.Pace = v[0] - '0'; n++; } } return n;
        }
    }

    partial class SetupView
    {
        public SetupFacts Facts; readonly List<Action> onFacts = new List<Action>(); bool brought;
        internal void Know(SetupFacts f) { Facts = f; Lite.Know(f, RenderCapability.Tier >> 16); foreach (Action a in onFacts) a(); }
        // The card on the first page: what this PC is and how long it will take.
        Border PcCard()
        {
            var head = Ui.T("Reading this PC\u2026", 13.5, null, true); var text = SetPaint.Wrap("One moment", 12.5, Ui.B(170, 255, 255, 255), false); var time = Ui.T("", 13, SetPaint.Accent, true); var kept = SetPaint.Wrap("", 12.5, SetPaint.Good, false); time.Visibility = kept.Visibility = Visibility.Collapsed; var pic = new Border { Width = 26, Child = SetPaint.Icon("\uE950", 20, SetPaint.Accent) }; if (!SetMo.Off) Loop.Play(pic, OpacityProperty, 1.6, 0, 1, 0.8, 0.35, 1.6, 1);
            onFacts.Add(delegate
            {
                pic.BeginAnimation(OpacityProperty, null); head.Text = "This PC"; text.Text = Facts.Say; var some = SetupApps.All.Where(a => a.Sets.Contains("home") && !a.Installed).ToList(); time.Text = "Recommended: less than a minute.  Your own choices with " + some.Count + " apps: " + SetupTime.For(some, 12, Facts); time.TextWrapping = TextWrapping.Wrap; time.Visibility = Visibility.Visible;
                if (brought) { kept.Text = "Found your choices from before the reset. They are ticked for you."; kept.Visibility = Visibility.Visible; } if (Facts.Free >= 0 && Facts.Free < 10) { kept.Text = "There is little space left on this disk. Large apps may not fit."; kept.Foreground = Ui.B(255, 255, 200, 130); kept.Visibility = Visibility.Visible; }
            });
            return Card(Beside(pic, head, text.At(0, 2, 0, 0), time.At(0, 5, 0, 0), kept.At(0, 5, 0, 0)), 14);
        }
        // You chose all of this before the reset, so nothing is asked again. Ten seconds to stop it.
        void Return()
        {
            LookSlim(); int left = 12; var text = Ui.T("", 13, SetPaint.Accent, true); var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; Action stop = delegate { t.Stop(); }; Action begin = delegate
            {
                t.Stop(); if (Finished) return; if (Asking) Answer(null); if (Queue.Runner.Here) { var l = Wanted(); if (l.Count > 0) { Queue.Install(l); Plan.Apps.Clear(); } } var gone = Gone2(); if (gone.Count > 0) Sweep(gone); if (Plan.Pace >= 0 && Plan.PaceOn.Count == 0 && Facts != null) foreach (var x in SetupPace.For(Plan.Pace, Facts).Where(x => x.Best)) Plan.PaceOn.Add(x.Id); Show(Steps.FindIndex(x => x.Id == "last")); Finish();
            };
            Ask("Welcome back. Shall Halo put everything back?", Ui.Col(Say("Halo found what you chose before the reset: " + Plan.Apps.Count + " apps, " + Plan.Bloat.Count + " things to clean up" + (Plan.Style == null ? "" : ", and " + Plan.Style.Name) + ". It installs and sets everything by itself."), text.At(0, 12, 0, 0)), "Start now", "Let me look first", false, begin);
            Action say = () => text.Text = "Starts by itself in " + left + " seconds"; say(); t.Tick += delegate { if (!Asking) { t.Stop(); return; } if (slim == null && left <= 1) { text.Text = "Looking at this PC\u2026"; return; } if (--left <= 0) begin(); else say(); }; t.Start();
        }
        void Study()
        {
            if (App.Preview) return; LookDrivers(); Task.Run(new Action(WinGet.Wake)); bool first = First; Task.Run(delegate
            {
                SetupFacts f = SetupFacts.Read(); List<string> old = null; if (first) try { foreach (DriveInfo d in AfterReset.Drives()) if ((old = AfterReset.Read(d.Name)) != null) break; } catch (Exception e) { Log.Write("setup, earlier choices: " + e.Message); }
                Dispatcher.BeginInvoke(new Action(delegate { if (old != null && At == 0 && AfterReset.Use(old, Plan) > 0) { brought = true; Return(); } Know(f); }));
            });
        }

        // In the wipe card: what may go afterwards, and a place that survives the reset.
        UIElement AfterWipe(UIElement list)
        {
            var said = SetPaint.Wrap("", 12.5, SetPaint.Good, false).At(0, 8, 0, 0); var where = new WrapPanel(); Action look = null; look = delegate
            {
                where.Children.Clear(); var l = App.Preview ? new List<DriveInfo>() : AfterReset.Drives(); foreach (DriveInfo x in l) { DriveInfo d = x; string n = ""; try { n = d.VolumeLabel; } catch (IOException) { } where.Children.Add(SetTap.Button("Save to " + d.Name.TrimEnd('\\') + (n == "" ? "" : " " + n), delegate { try { AfterReset.Save(d.Name, Plan, Assembly.GetExecutingAssembly().Location); said.Foreground = SetPaint.Good; said.Text = "Saved in \u201C" + AfterReset.Folder + "\u201D on " + d.Name + " After the reset, start HaloSetup.exe there and your choices are ticked again."; } catch (Exception e) { said.Foreground = SetPaint.Danger; said.Text = "That did not work: " + e.Message; } }, 0).At(0, 0, 8, 8)); }
                if (l.Count == 0) where.Children.Add(SetPaint.Wrap("Plug in a USB stick to keep these choices and Halo\u2019s installer.", 12.5, Ui.Dim, false).At(0, 5, 12, 8)); where.Children.Add(SetTap.Button("Look again", look, 0));
            }; look();
            return Ui.Col(SetPaint.Wrap("Clean up after the reset", 14, null, true), SetPaint.Wrap("A fresh Windows brings its extra apps and advertisements back. Choose what may go then (the next step shows every line), and save your choices on another disk or a USB stick, also the apps you ticked. In the reset, let Windows erase only the disk that Windows is on, and unplug the stick.", 12.5, Ui.B(190, 255, 255, 255), false).At(0, 4, 0, 10), list, where.At(0, 10, 0, 0), said);
        }

        // ================================================================ performance, balanced, power saving
        SetupStep PaceStep()
        {
            var tiles = new List<Choice>(); var list = new StackPanel(); string[] say = { "Quiet and cool. For a laptop on its battery or a PC that may take its time.", "Fast when needed, quiet when not. Right for most people.", "Speed goes before everything. For games and heavy work." }, pic = { "\uEC0A", "\uE9E9", "\uE945" };
            var halo = new Border(); Action draw = delegate
            {
                halo.Child = Card(new SetLine("\uE7F8", "Light version of Halo", (Facts == null || Lite.Now != 1 ? "" : "Ticked, because this PC is not very strong. ") + "Fewer effects and no live window pictures. Everything keeps working", new SetToggle(() => Plan.Light ?? Lite.On, v => Plan.Light = v)), 0); for (int i = 0; i < tiles.Count; i++) tiles[i].On = i == Plan.Pace; list.Children.Clear(); if (Plan.Pace < 0) { list.Children.Add(SetPaint.Wrap("Nothing changes until you pick one. Skip this step to leave it as it is.", 12.5, Ui.Dim, false).At(3, 4, 0, 0)); return; }
                list.Children.Add(Ui.T("What it does", 14, null, true).At(2, 2, 0, 8)); list.Children.Add(Board(330, SetupPace.For(Plan.Pace, Facts).Select(p => { PaceItem x = p; return (UIElement)TickRow(x.Name, (x.What + " " + x.Warn).Trim(), null, false, () => Plan.PaceOn.Contains(x.Id), true, delegate { if (!Plan.PaceOn.Remove(x.Id)) Plan.PaceOn.Add(x.Id); }); })));
                list.Children.Add(SetPaint.Wrap("Every tick is set when you click Finish. Undo it later in Settings, under Optimise, or with the power modes. " + (Facts != null && !Facts.Nvidia && Facts.Card != "" ? "The power limit of " + Facts.Card + " is set in its maker\u2019s own app." : ""), 12, Ui.Dim, false).At(2, 10, 0, 0));
            };
            PickPace = m => { Plan.Pace = Plan.Pace == m ? -1 : m; Plan.PaceOn.Clear(); if (Plan.Pace >= 0) foreach (PaceItem p in SetupPace.For(m, Facts)) if (p.Best) Plan.PaceOn.Add(p.Id); draw(); };
            for (int i = 0; i < 3; i++) { int m = i; tiles.Add(new Choice(Big3(pic[i], SetupPace.Names[i], say[i]), () => PickPace(m), 15)); } onFacts.Add(draw); draw();
            return new SetupStep { Id = "pace", Title = "Fast, quiet or in between?", Sub = "Pick how this PC should work. You decide about every part.", Body = Ui.Col(halo.At(0, 0, 0, 12), Board(220, tiles), list.At(0, 14, 0, 0)) };
        }
        internal Action<int> PickPace;
    }
}

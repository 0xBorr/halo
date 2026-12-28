using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Linq; using System.Threading.Tasks; using System.Windows; using System.Windows.Controls; using System.Windows.Media; using Edge = System.Windows.Controls.Dock;
namespace Halo
{
    // What this PC could do, measured by Halo. Points mean nothing by themselves: they are there to compare before and after.
    public class SpeedSet { public double Cpu { get; set; } public double Ram { get; set; } public double Disk { get; set; } public string When { get; set; } }
    public class BoostSet { public bool On { get; set; } public string Before { get; set; } public SpeedSet First { get; set; } public SpeedSet Last { get; set; } }
    public partial class Config { BoostSet boost; public BoostSet Boost { get { return boost ?? (boost = new BoostSet()); } set { boost = value; } } }

    // While a game is in front: Windows' power mode goes to best performance and Halo does less itself. Afterwards everything is as it was. The game itself is never touched, so no anti-cheat has anything to see.
    static class GameBoost
    {
        public static bool Live { get; private set; } static int quiet, seen; public static event Action Changed;
        static bool InGame() { if (App.Tiler == null || !App.Tiler.Playing()) return false; string path, id; N.Process(N.Pid(N.GetForegroundWindow()), out path, out id); return !string.IsNullOrEmpty(path) && GameLine.IsGame(path); }
        public static void Tick()   // every five seconds, UI thread
        {
            if (App.Preview) return; BoostSet b = Config.Now.Boost; if (!Live && !string.IsNullOrEmpty(b.Before)) Back();   // Halo stopped in the middle of a game
            if (!b.On && !Live) return; bool game = b.On && InGame(); if (game) { quiet = 0; if (!Live && ++seen >= 2) Start(); } else { seen = 0; if (Live && (!b.On || ++quiet >= 6)) { Live = false; Back(); if (Changed != null) Changed(); } }
        }
        static void Start()
        {
            Live = true; seen = quiet = 0; try { Guid now = SetSystem.Now.Pace(); if (now != SetPages.Quick) { Config.Now.Boost.Before = now.ToString(); Config.Save(); SetSystem.Now.SetPace(SetPages.Quick); } Log.Write("game boost: on"); } catch (Exception e) { Log.Write("game boost: " + e.Message); } if (Changed != null) Changed();
        }
        public static void Back() { string s = Config.Now.Boost.Before; if (string.IsNullOrEmpty(s)) return; Guid g; try { if (Guid.TryParse(s, out g) && SetSystem.Now.Pace() == SetPages.Quick) SetSystem.Now.SetPace(g); Log.Write("game boost: back"); } catch (Exception e) { Log.Write("game boost, back: " + e.Message); } Config.Now.Boost.Before = ""; Config.Save(); }   // a mode that somebody chose meanwhile stays
    }

    static class SpeedCheck
    {
        // About five seconds. Off the UI thread.
        public static SpeedSet Run(Action<string> say)
        {
            var r = new SpeedSet { When = DateTime.Now.ToString("s") }; say("Processor\u2026"); long n = 0; double x = 1.1; var k = Stopwatch.StartNew(); while (k.ElapsedMilliseconds < 1500) { for (int i = 0; i < 20000; i++) x = x * 1.0000001 + Math.Sqrt(x) * 1e-9; n += 20000; } r.Cpu = Math.Round(n / k.Elapsed.TotalSeconds / 1e6 + (x < 0 ? 1 : 0), 1);
            say("Memory\u2026"); var a = new byte[64 << 20]; var b = new byte[64 << 20]; for (int i = 0; i < a.Length; i += 4096) a[i] = b[i] = 1; long bytes = 0; k.Restart(); while (k.ElapsedMilliseconds < 1000) { Buffer.BlockCopy(a, 0, b, 0, a.Length); bytes += a.Length; } r.Ram = Math.Round(bytes / k.Elapsed.TotalSeconds / 1073741824.0, 1);
            say("Disk\u2026"); string f = Path.Combine(Path.GetTempPath(), "halo-speed-" + Guid.NewGuid().ToString("N") + ".tmp"); try { bytes = 0; k.Restart(); using (var s = new FileStream(f, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1 << 20, FileOptions.WriteThrough | FileOptions.DeleteOnClose)) { while (k.ElapsedMilliseconds < 1500 && bytes < 1L << 30) { s.Write(a, 0, 16 << 20); bytes += 16 << 20; } s.Flush(true); k.Stop(); } r.Disk = Math.Round(bytes / k.Elapsed.TotalSeconds / 1048576.0); } catch (IOException e) { Log.Write("speed check, disk: " + e.Message); }
            a = b = null; GC.Collect(); return r;
        }
        internal static string Than(double now, double was) { if (now <= 0 || was <= 0) return ""; double p = (now / was - 1) * 100; return Math.Abs(p) < 3 ? "about the same" : (p > 0 ? "+" : "\u2212") + Math.Abs(p).ToString("0") + "%"; }
    }

    // Everything above the list: what the PC does now, one-click sets, the game boost, the speed check and the big programs.
    class OptDeck : StackPanel
    {
        class Set { public int Mode = 1; public string Name, Text, Glyph; public string[] On, Off; }
        static readonly Set[] sets = {
            new Set { Mode = 2, Name = "Gaming", Glyph = "\uE7FC", Text = "Steady frames and a quick mouse", On = new[] { "game-mode", "windowed", "vrr", "background-recording", "pointer", "usb", "pcie", "media-reserve", "net-throttle", "power-throttling", "cooling" }, Off = new string[0] },
            new Set { Name = "Everyday", Glyph = "\uE80F", Text = "Quick to start, nothing extra running", On = new[] { "game-mode", "background-recording", "cpu-rest", "delivery", "startup-wait", "restart-apps", "wake-timers" }, Off = new[] { "high-plan", "parking" } },
            new Set { Mode = 0, Name = "Cool and quiet", Glyph = "\uEC0A", Text = "For a laptop, or a fan that annoys you", On = new[] { "cpu-rest", "background-recording", "delivery", "wake-timers", "restart-apps" }, Off = new[] { "high-plan", "parking", "boost", "pcie", "usb", "power-throttling", "cooling" } } };
        internal static IEnumerable<string> Ids { get { return sets.SelectMany(s => s.On.Concat(s.Off)); } }
        readonly OptPage page; readonly SetTiles tiles = new SetTiles { Least = 164, Gap = 10 }, now = new SetTiles { Least = 150, Gap = 10 }; readonly StackPanel big = new StackPanel(); readonly Dictionary<string, Action> draws = new Dictionary<string, Action>(); string cat = ""; bool looking;
        static Border Box(UIElement e, double pad) { return new Border { Child = e, Background = SetHalo.Glass, BorderBrush = SetHalo.Rim, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(16), Padding = new Thickness(pad) }; }
        public OptDeck(OptPage p)
        {
            page = p; Margin = new Thickness(0, 12, 0, 0); Children.Add(now);
            Children.Add(SetHalo.Heading("One click")); var pick = new SetTiles { Least = 200, Gap = 10 }; foreach (Set x in sets) { Set s = x; pick.Children.Add(new SetTap(Ui.Col(new Border { Child = SetHalo.Sign(s.Glyph), HorizontalAlignment = HorizontalAlignment.Left }, Ui.T(s.Name, 14.5, null, true).At(2, 10, 0, 0), SetPaint.Wrap(s.Text, 12, Ui.Dim, false).At(2, 3, 0, 0)), () => Use(s), 14, 32) { Padding = new Thickness(14, 13, 14, 14), CornerRadius = new CornerRadius(16), BorderBrush = SetHalo.Rim, Pushes = true }); } Children.Add(pick);
            var boost = new SetLine("\uE945", "Game boost", "", new SetToggle(() => Config.Now.Boost.On, v => { Config.Now.Boost.On = v; if (!App.Preview) Config.Save(); })); Action say = () => boost.Say(GameBoost.Live ? "On right now: best performance until you leave the game" : "While a game is in front, the power mode goes to best performance and Halo rests. It never touches the game"); say(); Loaded += delegate { GameBoost.Changed -= say; GameBoost.Changed += say; say(); }; Unloaded += delegate { GameBoost.Changed -= say; };
            var speed = new SetLine("\uEC4A", "Speed check", "", null); SetTap go = null; go = SetTap.Button("Measure", delegate { Measure(speed, go); }, 0); speed.Beside2(go); Speed(speed); var mid = Ui.Col(boost, new Border { Height = 1, Background = SetPaint.Hair, Margin = new Thickness(16, 0, 16, 0) }, speed); var card = Box(mid, 0); card.Margin = new Thickness(0, 12, 0, 0); Children.Add(card);
            Children.Add(SetHalo.Heading("What uses the most now")); Children.Add(Box(big, 4)); Children.Add(SetHalo.Heading("All settings")); Children.Add(tiles); foreach (string g in new[] { "" }.Concat(OptList.Groups)) Tile(g); if (App.Preview) Numbers(Sample());
        }
        // ---- the groups
        static readonly string[] signs = { "\uE71D", "\uE7FC", "\uE7F4", "\uE950", "\uE774", "\uEDA2", "\uEA18" };
        void Tile(string g)
        {
            int at = g == "" ? 0 : Array.IndexOf(OptList.Groups, g) + 1; var sub = Ui.T(" ", 11.5, Ui.Dim, false); var bar = new Fill { Height = 4, Margin = new Thickness(0, 9, 0, 0) }; var row = Ui.Row(SetPaint.Icon(signs[Math.Min(at, signs.Length - 1)], 15, SetPaint.Accent), Ui.T(g == "" ? "Everything" : g, 13, null, true).At(10, 0, 0, 0)); SetTap tap = null; tap = new SetTap(Ui.Col(row, sub.At(1, 6, 0, 0), bar), delegate { cat = g; page.Group(g); foreach (Action a in draws.Values) a(); }, 12, 28) { Padding = new Thickness(13, 11, 13, 12), CornerRadius = new CornerRadius(14), Pushes = false }; tiles.Children.Add(tap);
            draws[g] = delegate { var l = page.Rows.Where(r => (g == "" || r.X.Group == g) && r.X.Counts && r.Now.Mark != 0).ToList(); int fine = l.Count(r => r.Now.Mark == 1); sub.Text = l.Count == 0 ? page.Rows.Count(r => g == "" || r.X.Group == g) + " points" : fine == l.Count ? "All fine" : fine + " of " + l.Count + " fine"; bar.Part = l.Count == 0 ? 0 : fine / (double)l.Count; bar.InvalidateVisual(); tap.BorderBrush = cat == g ? (Brush)SetPaint.Accent : SetHalo.Rim; };
        }
        class Fill : FrameworkElement { public double Part; protected override void OnRender(DrawingContext d) { d.DrawRoundedRectangle(Ui.B(26, 255, 255, 255), null, new Rect(0, 0, ActualWidth, ActualHeight), 2, 2); if (Part > 0) d.DrawRoundedRectangle(Part >= 1 ? OptPaint.B(OptPaint.Green, 255) : (Brush)SetPaint.Accent, null, new Rect(0, 0, ActualWidth * Part, ActualHeight), 2, 2); } }
        public void Fresh() { foreach (Action a in draws.Values) a(); if (!App.Preview) Look(); }
        // ---- a set
        void Use(Set s)
        {
            var l = new List<KeyValuePair<OptItem, bool>>(); foreach (OptRow r in page.Rows) if (r.X.Cells != null && r.X.Id != "high-plan" && r.Now.On != null) { if (s.On.Contains(r.X.Id) && r.Now.On == false) l.Add(new KeyValuePair<OptItem, bool>(r.X, true)); else if (s.Off.Contains(r.X.Id) && r.Now.On == true) l.Add(new KeyValuePair<OptItem, bool>(r.X, false)); }
            var on = l.Where(x => x.Value).Select(x => x.Key).ToList(); var off = l.Where(x => !x.Value).Select(x => x.Key.Title).ToList(); string pace = new[] { "Power saving", "Balanced", "Performance" }[s.Mode]; if (l.Count == 0) { bool same = App.Preview || HaloPlans.Current == s.Mode; if (!same) PaceMode.Then(s.Mode, null); page.Ask(s.Name, null, OptPaint.Green, new[] { same ? "This PC is already set like this." : "The settings were already right. The power mode goes to " + pace + "." }, null, null, false, null); return; }
            var text = new List<string> { "Halo saves the present values first, so you can undo everything." + (l.Any(x => x.Key.Admin) ? " Windows asks for administrator rights." : ""), "The power mode goes to " + pace + "." }; if (off.Count > 0) text.Add("Goes off: " + string.Join(", ", off) + "."); if (on.Count > 0) text.Add("Goes on:"); page.Ask(s.Name + ": " + l.Count + (l.Count == 1 ? " change" : " changes"), null, Ui.Accent, text.ToArray(), on.Count > 0 ? on : null, "Apply", false, () => PaceMode.Then(s.Mode, () => page.Run(l.ToArray(), false)));
        }
        // ---- the speed check
        static void Speed(SetLine l) { BoostSet b = Config.Now.Boost; SpeedSet n = b.Last; if (n == null) { l.Say("Measures processor, memory and disk in five seconds. Do it before and after a change to see if it helped"); return; } string c = b.First == null || b.First.When == n.When ? "" : "   Since the first time: processor " + SpeedCheck.Than(n.Cpu, b.First.Cpu) + ", memory " + SpeedCheck.Than(n.Ram, b.First.Ram) + ", disk " + SpeedCheck.Than(n.Disk, b.First.Disk); l.Say("Processor " + n.Cpu.ToString("0") + "   Memory " + n.Ram.ToString("0.0") + " GB/s   Disk " + n.Disk.ToString("0") + " MB/s." + c); }
        void Measure(SetLine l, SetTap go)
        {
            if (App.Preview) return; go.IsHitTestVisible = false; go.Opacity = 0.5; Task.Run(() => SpeedCheck.Run(s => Dispatcher.BeginInvoke(new Action(() => l.Say("Measuring: " + s.ToLowerInvariant() + " Leave the PC alone for a moment"))))).ContinueWith(t => Dispatcher.BeginInvoke(new Action(delegate { go.IsHitTestVisible = true; go.Opacity = 1; if (t.IsFaulted) { Log.Write("speed check: " + t.Exception.InnerException.Message); l.Say("That did not work. Try again"); return; } BoostSet b = Config.Now.Boost; if (b.First == null) b.First = t.Result; b.Last = t.Result; Config.Save(); Speed(l); })));
        }
        // ---- what the PC does now
        class Now { public double Used, Total, Free, Disk; public int Programs, Days; public List<Heavy> Big = new List<Heavy>(); } class Heavy { public string Name; public long Bytes; public int Id; public bool Window; }
        static Now Sample() { return new Now { Used = 11.4, Total = 32, Free = 412, Disk = 931, Programs = 214, Days = 2, Big = new List<Heavy> { new Heavy { Name = "Browser", Bytes = 1900L << 20, Window = true }, new Heavy { Name = "Chat", Bytes = 640L << 20, Window = true }, new Heavy { Name = "Music", Bytes = 410L << 20 } } }; }
        static Now Read()
        {
            var n = new Now(); var m = new N.MEMSTAT { Len = (uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(N.MEMSTAT)) }; if (N.GlobalMemoryStatusEx(ref m)) { n.Total = m.Total / 1073741824.0; n.Used = (m.Total - m.Avail) / 1073741824.0; } var d = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)); n.Free = d.AvailableFreeSpace / 1073741824.0; n.Disk = d.TotalSize / 1073741824.0; n.Days = (int)(Pulse.Seconds / 86400);
            string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\"; int me = Process.GetCurrentProcess().Id, mine; using (var x = Process.GetCurrentProcess()) mine = x.SessionId; var g = new Dictionary<string, Heavy>(StringComparer.OrdinalIgnoreCase); foreach (Process p in Process.GetProcesses()) using (p) try { n.Programs++; if (p.Id == me || p.SessionId != mine) continue; string path, id; N.Process((uint)p.Id, out path, out id); if (string.IsNullOrEmpty(path) || path.StartsWith(win, StringComparison.OrdinalIgnoreCase) || GameLine.IsGame(path)) continue; Heavy h; if (!g.TryGetValue(path, out h)) { string name = ""; try { name = FileVersionInfo.GetVersionInfo(path).FileDescription; } catch (Exception) { } g[path] = h = new Heavy { Name = string.IsNullOrWhiteSpace(name) ? p.ProcessName : name.Trim() }; } h.Bytes += p.PrivateMemorySize64; if (p.MainWindowHandle != IntPtr.Zero) { h.Id = p.Id; h.Window = true; } } catch (Exception) { }
            n.Big = g.Values.Where(h => h.Bytes > 150L << 20).OrderByDescending(h => h.Bytes).Take(5).ToList(); return n;
        }
        void Look() { if (looking) return; looking = true; Task.Run(() => Read()).ContinueWith(t => Dispatcher.BeginInvoke(new Action(delegate { looking = false; if (t.IsFaulted) Log.Write("optimise, now: " + t.Exception.InnerException.Message); else Numbers(t.Result); }))); }
        static UIElement Gauge(string glyph, string name, string value, string sub, double part, bool bad) { var f = new Fill { Part = Ui.Clamp(part, 0, 1), Height = 4, Margin = new Thickness(0, 9, 0, 0) }; return Box(Ui.Col(Ui.Row(SetPaint.Icon(glyph, 13, Ui.Dim), Ui.T(name, 12, Ui.Dim, false).At(8, 0, 0, 0)), Ui.T(value, 19, bad ? OptPaint.B(OptPaint.Amber, 255) : null, true).At(0, 5, 0, 0), Ui.T(sub, 11.5, Ui.Dim, false).At(0, 1, 0, 0), part < 0 ? new Border { Height = 13 } : (UIElement)f), 13); }
        void Numbers(Now n)
        {
            now.Children.Clear(); now.Children.Add(Gauge("\uE950", "Memory in use", n.Used.ToString("0.0") + " GB", "of " + n.Total.ToString("0") + " GB", n.Total > 0 ? n.Used / n.Total : 0, n.Total > 0 && n.Used / n.Total > 0.85)); now.Children.Add(Gauge("\uEDA2", "Free on this disk", n.Free.ToString("0") + " GB", "of " + n.Disk.ToString("0") + " GB", n.Disk > 0 ? 1 - n.Free / n.Disk : 0, n.Disk > 0 && n.Free / n.Disk < 0.1)); now.Children.Add(Gauge("\uE9F5", "Programs running", n.Programs.ToString(), "hidden ones too", -1, false)); now.Children.Add(Gauge("\uE777", "Since a real restart", n.Days == 0 ? "Today" : n.Days + (n.Days == 1 ? " day" : " days"), n.Days > 7 ? "Restarting solves many small things" : "Fresh enough", -1, n.Days > 7));
            big.Children.Clear(); if (n.Big.Count == 0) big.Children.Add(new SetLine("\uE73E", "Nothing big is running", "No program uses more than 150 MB", null)); foreach (Heavy x in n.Big) { Heavy h = x; if (big.Children.Count > 0) big.Children.Add(new Border { Height = 1, Background = SetPaint.Hair, Margin = new Thickness(16, 0, 16, 0) }); SetTap b = h.Window ? SetTap.Button("Close", delegate { Shut(h); }, 0) : SetTap.Button("Show", delegate { if (page.Go != null) page.Go("processes"); }, 0); big.Children.Add(new SetLine("\uE71D", h.Name, (h.Bytes >= 1L << 30 ? (h.Bytes / 1073741824.0).ToString("0.0") + " GB" : (h.Bytes >> 20) + " MB") + (h.Window ? "" : ", in the background"), b)); }
        }
        // Asks the program to close, as its own cross does: it can still ask you to save.
        void Shut(Heavy h) { if (App.Preview) return; page.Ask("Close " + h.Name + "?", null, OptPaint.Quiet, new[] { "It is asked to close, as with its own cross. If something is not saved, it can still ask." }, null, "Close it", false, delegate { try { using (Process p = Process.GetProcessById(h.Id)) p.CloseMainWindow(); } catch (Exception e) { Log.Write("close: " + e.Message); } var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(2) }; t.Tick += delegate { t.Stop(); Look(); }; t.Start(); }); }

        public static void Checks(Dictionary<string, Action> all)
        {
            all["deck-check"] = delegate { var o = new System.Text.StringBuilder(); int bad = 0; Action<string, bool> ok = (n, r) => { if (!r) bad++; o.AppendLine((r ? "ok    " : "FAIL  ") + n); }; foreach (string id in Ids.Distinct()) { OptItem x = Opt.Find(id); ok(id + " is a switch that is not risky", x != null && x.Cells != null && x.Tag <= OptTag.Mild); } ok("nothing goes on and off in one set", sets.All(s => !s.On.Intersect(s.Off).Any())); ok("comparing", SpeedCheck.Than(110, 100) == "+10%" && SpeedCheck.Than(101, 100) == "about the same" && SpeedCheck.Than(0, 5) == ""); o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); File.WriteAllText(Path.Combine(App.outDir, "deck-check.txt"), o.ToString()); };
        }
    }
}

using System; using System.Collections.Generic; using System.Linq; using System.Windows; using System.Windows.Controls; using System.Windows.Input; using System.Windows.Media; using System.Windows.Media.Animation; using System.Windows.Shell;
namespace Halo
{
    // What you know a desktop by: the buttons of its windows, the marks under open apps, its workspaces, its clock and its letters. A style sets them; each can be changed on its own.
    public class FeelSet
    {
        public string Keys { get; set; } public string Marks { get; set; } public string Rooms { get; set; } public string Clock { get; set; }
        public string Font { get; set; }   // the font that a style chose. Another one is your own choice and stays
        public bool Given { get; set; } public int Round { get; set; }
        public FeelSet() { Keys = Marks = Rooms = Clock = "halo"; Font = ""; }
    }
    public partial class Config { FeelSet feel; public FeelSet Feel { get { return feel ?? (feel = new FeelSet()); } set { feel = value; } } }

    static class Feel
    {
        public static readonly string[] Keys = { "halo", "mac", "win", "ubuntu", "quiet" }, Marks = { "halo", "dot", "line", "wide", "dots" }, Rooms = { "halo", "numbers" }, Clocks = { "halo", "end", "two", "plain" };
        static string One(string v, string[] of) { return Array.IndexOf(of, v) < 0 ? of[0] : v; }
        public static string Key { get { return One(Config.Now.Feel.Keys, Keys); } } public static string Mark { get { return One(Config.Now.Feel.Marks, Marks); } } public static bool Numbers { get { return Config.Now.Feel.Rooms == "numbers"; } } public static string Clock { get { return One(Config.Now.Feel.Clock, Clocks); } }
        public static bool Tall { get { return Clock == "two" && Config.Now.BarHeight >= 40; } }   // two lines need a high bar
        public static bool Flat { get { return Clock != "halo"; } }   // the clock stands on the bar itself, without a pill
        public static FontFamily BarFont { get { return Config.Now.Style == "hypr" && Config.Now.Face.Name == "" ? new FontFamily("Cascadia Mono, Consolas, " + Faces.Usual) : Ui.Font; } }
        public static string Time(DateTime n, bool date) { if (!date) return n.ToString("HH:mm"); return Tall ? n.ToString("HH:mm") + "\n" + n.ToString("d") : Clock == "plain" ? n.ToString("d MMM   HH:mm") : Clock == "end" ? n.ToString("ddd d MMM  HH:mm") : n.ToString("ddd d MMM   HH:mm"); }

        public static event Action Changed; public static void Say() { Action a = Changed; if (a != null) a(); }
        static FontFamily seen;
        public static void Put(Config k, DeskStyle s)
        {
            FeelSet f = k.Feel; if (seen == null) seen = Faces.Now; f.Keys = One(s.Keys, Keys); f.Marks = One(s.Marks, Marks); f.Rooms = One(s.Rooms, Rooms); f.Clock = One(s.Clock, Clocks); f.Given = true;
            string face = s.Face ?? ""; if (k.Face.Name == "" || k.Face.Name == f.Font) { k.Face.Name = face; f.Font = face; }
        }
        // Open windows take the letters and the buttons over at once.
        public static void Show() { FontFamily old = seen, now = Faces.Now; seen = null; if (old != null && old.Source != now.Source && Application.Current != null) foreach (Window w in Application.Current.Windows) if (w.FontFamily.Source == old.Source) w.FontFamily = now; Say(); }
        // Until version 15 a style had none of this. Who already uses one gets it once, together with its truer colours, as long as those were not changed.
        internal static readonly Dictionary<string, string[]> Were = new Dictionary<string, string[]> { { "mac", new[] { "#7CC4FF", "#1B1C22" } }, { "win11", new[] { "#6FD0F2", "#1A1D24" } }, { "win10", new[] { "#7CC4FF", "#0E1014" } }, { "ubuntu", new[] { "#FF9E7D", "#1F0D19" } }, { "hypr", new[] { "#CBA0FF", "#101018" } } };
        // Version 19 follows the real ones more closely. Who has such a style and never changed these numbers gets the new ones too.
        internal static readonly Dictionary<string, object[]> Were19 = new Dictionary<string, object[]> { { "mac", new object[] { "#4DA3FF", "#1E1E22", 12, 28 } }, { "win11", new object[] { "#4CC2FF", "#1C2027", 60, 50 } }, { "win10", new object[] { "#4AA0EE", "#101010", 85, 46 } }, { "ubuntu", new object[] { "#F27B50", "#2C0F22", 75, 28 } } };
        internal static bool Truer(Config k)
        {
            if (k.Feel.Round >= 19) return false; k.Feel.Round = 19; DeskStyle s = Styles.Find(k.Style ?? ""); object[] w; if (s == null || !Were19.TryGetValue(s.Id, out w)) return false; if (!Themes.Same(k.Accent, (string)w[0]) || !Themes.Same(k.Theme.Tint, (string)w[1]) || k.Theme.Glass != (int)w[2] || k.BarHeight != (int)w[3]) return false; k.Accent = s.Accent; k.Theme.Tint = s.Tint; k.Theme.Glass = s.Glass; k.BarHeight = s.BarHeight; return true;
        }
        public static void Give(Config k)
        {
            Truer(k); if (k.Feel.Given) return; DeskStyle s = Styles.Find(k.Style ?? ""); if (s != null) { Put(k, s); seen = null; string[] w; if (Were.TryGetValue(s.Id, out w)) { if (Themes.Same(k.Accent, w[0])) k.Accent = s.Accent; if (Themes.Same(k.Theme.Tint, w[1])) k.Theme.Tint = s.Tint; } } k.Feel.Given = true;
        }

        // ---- the marks under open apps, for the dock. x: its middle; act: 0 to 1, how much it is the one in front; more: its other windows, at most two
        public static void Draw(DrawingContext c, string kind, double x, double floor, double size, double on, double act, double more, Color accent, Func<double, byte, byte, byte, Brush> ink)
        {
            double t = Ui.Clamp(act, 0, 1); byte r = (byte)(255 + (accent.R - 255) * t), g = (byte)(255 + (accent.G - 255) * t), b = (byte)(255 + (accent.B - 255) * t);
            if (kind == "dot") c.DrawEllipse(ink(0.85 * on, 255, 255, 255), null, new Point(x, floor + 6.5), 2 * on, 2 * on);
            else if (kind == "line") { double w = (6 + 10 * act) * on; c.DrawRoundedRectangle(ink((0.55 + 0.45 * t) * on, r, g, b), null, new Rect(x - w / 2, floor + 6, w, 3), 1.5, 1.5); }
            else if (kind == "wide")
            {
                double half = size / 2 + 2.5; if (t > 0.02) c.DrawRectangle(ink(0.15 * t * on, 255, 255, 255), null, new Rect(x - half, floor - size - 9, half * 2, size + 22)); double w = (size * 0.8 + (half * 2 - size * 0.8) * t) * on; c.DrawRectangle(ink(on, accent.R, accent.G, accent.B), null, new Rect(x - w / 2, floor + 11, w, 2));
            }
            else { int n = 1 + (int)Math.Ceiling(Ui.Clamp(more, 0, 2) - 0.02); for (int i = 0; i < n; i++) { double e = i == 0 ? 1 : Ui.Clamp(more - i + 1, 0, 1); c.DrawEllipse(ink((0.6 + 0.4 * t) * on * e, r, g, b), null, new Point(x + (i - (n - 1) / 2.0) * 7, floor + 6.5), 2.2 * e, 2.2 * e); } }
        }

        // ---- Settings > Personalise > Style, the last part
        internal static void Rows(SetPage p)
        {
            FeelSet f = Config.Now.Feel; Action use = delegate { f.Given = true; if (App.Preview) return; Config.Save(); Say(); App.Rebuild(); };
            Func<string, string[], string[], string, Action<string>, SetPick> pick = (now, ids, names, tip, set) => new SetPick(names, Math.Max(0, Array.IndexOf(ids, now)), n => { set(ids[n]); use(); });
            p.Section("The details"); p.Card(
                new SetLine("\uE8BB", "Window buttons", "Of Halo\u2019s own windows. Quiet: they light up when you point at them", pick(Key, Keys, new[] { "Halo", "macOS", "Windows", "Ubuntu", "Quiet" }, "", v => f.Keys = v)),
                new SetLine("\uE75B", "Marks under open apps", "In the dock and in the taskbar", pick(Mark, Marks, new[] { "Halo", "Dot", "Line", "Wide", "Dots" }, "", v => f.Marks = v)),
                new SetLine("\uE7C4", "Workspaces", "In the top bar", pick(Numbers ? "numbers" : "halo", Rooms, new[] { "Dots", "Numbers" }, "", v => f.Rooms = v)),
                new SetLine("\uE823", "Clock", "Two lines need a bar at the bottom that is at least 40 high", pick(Clock, Clocks, new[] { "Pill", "At the end", "Two lines", "Plain" }, "", v => f.Clock = v)));
        }

        public static void Checks(Dictionary<string, Action> all)
        {
            all["feel-drag"] = () => { if (App.Asked("feel-drag")) FeelTest.Drag(); };
            all["feel-check"] = delegate
            {
                var o = new System.Text.StringBuilder(); int bad = 0; Action<string, bool> ok = (n, r) => { if (!r) bad++; o.AppendLine((r ? "ok    " : "FAIL  ") + n); }; Config was = Config.Now; try
                {
                    Config.Now = new Config(); foreach (DeskStyle s in Styles.All) { ok(s.Id + ": known details", Keys.Contains(s.Keys) && Marks.Contains(s.Marks) && Rooms.Contains(s.Rooms) && Clocks.Contains(s.Clock)); Styles.Put(s); DeskStyle n = Styles.Now(); ok(s.Id + ": the details come back", n.Keys == s.Keys && n.Marks == s.Marks && n.Rooms == s.Rooms && n.Clock == s.Clock); }
                    Config k = new Config(); Config.Now = k; Styles.Put(Styles.Find("mac")); ok("macOS style brings its letters", k.Face.Name == Faces.Inter); Styles.Put(Styles.Find("halo")); ok("and they go with it", k.Face.Name == ""); k.Face.Name = "Georgia"; Styles.Put(Styles.Find("mac")); ok("your own font stays", k.Face.Name == "Georgia"); Styles.Put(Styles.Find("halo")); ok("also on the way back", k.Face.Name == "Georgia");
                    k = new Config { Style = "ubuntu", Accent = "#FF9E7D" }; k.Theme.Tint = "#1F0D19"; Give(k); ok("an older Ubuntu style is brought up to date", k.Accent == Styles.Find("ubuntu").Accent && k.Theme.Tint == Styles.Find("ubuntu").Tint && k.Feel.Keys == "ubuntu"); k = new Config { Style = "ubuntu", Accent = "#112233" }; Give(k); ok("but not a colour of your own", k.Accent == "#112233"); k.Feel.Keys = "mac"; Give(k); ok("only once", k.Feel.Keys == "mac"); k = new Config(); k.Feel.Keys = "nonsense"; Config.Now = k; ok("nonsense in the file does no harm", Key == "halo");
                    var d = new DateTime(2026, 12, 28, 9, 5, 0); foreach (string c in Clocks) { k.Feel.Clock = c; k.BarHeight = 50; ok("clock " + c, Time(d, true).Contains("09:05") && Time(d, false) == "09:05"); } k.Feel.Clock = "two"; k.BarHeight = 28; ok("a low bar keeps one line", !Tall && Time(d, true).IndexOf('\n') < 0);
                    var row = new StackPanel { Background = Ui.B(255, 24, 26, 34) }; foreach (string x in Keys) { k = new Config(); k.Feel.Keys = x; Config.Now = k; var w = new WinKeys(() => { }, () => { }, () => { }, 44); var bar = new DockPanel { Height = 44, Width = 460, Margin = new Thickness(0, 0, 0, 10), Background = Ui.B(255, 34, 37, 48), LastChildFill = false }; DockPanel.SetDock(w.Left, System.Windows.Controls.Dock.Left); DockPanel.SetDock(w.Right, System.Windows.Controls.Dock.Right); bar.Children.Add(w.Left); var t = Ui.T(x, 13, null, true).At(16, 0, 0, 0); bar.Children.Add(t); bar.Children.Add(w.Right); row.Children.Add(bar); ok("buttons " + x + ": on one side", (w.Left.Visibility == Visibility.Visible) == (x == "mac") && w.Left.Visibility != w.Right.Visibility); } App.Shoot(row, 460, 270, "win-keys");
                    Config.Now = new Config(); FeelTest.Edges(ok);
                    var v = new DrawingVisual(); using (DrawingContext c = v.RenderOpen()) { c.DrawRectangle(Ui.B(255, 24, 26, 34), null, new Rect(0, 0, 500, 90)); for (int i = 1; i < Marks.Length; i++) for (int a = 0; a < 2; a++) { double x = i * 110 - 70 + a * 46; c.DrawRoundedRectangle(Ui.B(255, 90, 130, 220), null, new Rect(x - 14, 26, 28, 28), 7, 7); Draw(c, Marks[i], x, 54, 28, 1, a, a * 2, Color.FromRgb(76, 194, 255), (al, r, g, b) => Ui.B((byte)(255 * al), r, g, b)); } } var host = new Hold1(v); App.Shoot(host, 500, 90, "dock-marks");
                }
                finally { Config.Now = was; seen = null; }
                o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); System.IO.File.WriteAllText(System.IO.Path.Combine(App.outDir, "feel-check.txt"), o.ToString());
            };
        }
        class Hold1 : FrameworkElement { readonly Visual v; public Hold1(Visual x) { v = x; AddVisualChild(x); Width = 500; Height = 90; } protected override int VisualChildrenCount { get { return 1; } } protected override Visual GetVisualChild(int i) { return v; } }
    }

    // Minimise, maximise and close, the way the style draws them. There are two places for them, and only one is in use: macOS has them at the left. An open window follows a new style at once.
    class WinKeys
    {
        class Side : StackPanel
        {
            readonly WinKeys k; readonly bool left; bool live;
            public Side(WinKeys o, bool l) { k = o; left = l; Orientation = Orientation.Horizontal; Background = Brushes.Transparent; WindowChrome.SetIsHitTestVisibleInChrome(this, true); Loaded += delegate { if (!live) { live = true; Feel.Changed += Draw; } if (drawn != Feel.Key) Draw(); }; Unloaded += delegate { live = false; Feel.Changed -= Draw; }; MouseEnter += delegate { Near(true); }; MouseLeave += delegate { Near(false); }; }
            string drawn; readonly List<UIElement> signs = new List<UIElement>(); public TextBlock Max;
            void Near(bool on) { if (drawn == "mac") foreach (UIElement e in signs) e.BeginAnimation(OpacityProperty, new DoubleAnimation(on ? 1 : 0, Ui.Ms(90))); if (drawn == "quiet") BeginAnimation(OpacityProperty, new DoubleAnimation(on ? 1 : 0.3, Ui.Ms(140))); }
            public void Draw()
            {
                drawn = Feel.Key; Children.Clear(); signs.Clear(); Max = null; BeginAnimation(OpacityProperty, null); Opacity = drawn == "quiet" ? 0.3 : 1; bool mine = left == (drawn == "mac"); Visibility = mine ? Visibility.Visible : Visibility.Collapsed; VerticalAlignment = drawn == "win" ? VerticalAlignment.Top : VerticalAlignment.Center; Margin = left ? new Thickness(0, 0, 10, 0) : drawn == "win" ? new Thickness(8, 0, 0, 0) : new Thickness(8, 0, drawn == "ubuntu" ? 12 : 8, 0); if (!mine) return;
                if (left) { Children.Add(Dot("\uE8BB", "Close", k.close, Color.FromRgb(255, 95, 87))); Children.Add(Dot("\uE921", "Minimise", k.min, Color.FromRgb(254, 188, 46))); Children.Add(Dot("\uE922", "Maximise", k.max, Color.FromRgb(40, 200, 64))); return; }
                Children.Add(Key("\uE921", "Minimise", k.min)); SetTap m = Key(k.full ? "\uE923" : "\uE922", "Maximise", k.max); Children.Add(m); Children.Add(Key("\uE8BB", "Close", k.close));
            }
            SetTap Done(SetTap t, string tip) { t.Focusable = false; t.ToolTip = SetPaint.Tip(tip); System.Windows.Automation.AutomationProperties.SetName(t, tip); return t; }
            SetTap Dot(string g, string tip, Action go, Color c)
            {
                var s = Ui.I(g, 6.5); s.Foreground = Ui.B(170, 0, 0, 0); s.Opacity = 0; s.VerticalAlignment = VerticalAlignment.Center; signs.Add(s); var b = new Border { Width = 12.5, Height = 12.5, CornerRadius = new CornerRadius(6.25), Background = new SolidColorBrush(c), Child = s, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; return Done(new SetTap(b, go, 0, 0) { Width = 20.5, Height = 24, BorderThickness = new Thickness(0) }, tip);
            }
            SetTap Key(string g, string tip, Action go)
            {
                bool shut = tip == "Close", win = drawn == "win", round = drawn == "ubuntu"; var s = Ui.I(g, win ? 10 : round ? 8 : 9); s.VerticalAlignment = VerticalAlignment.Center; if (tip == "Maximise") Max = s; if (!win && !round) return Done(new SetTap(s, go, 1, 32) { Width = 36, Height = 30 }, tip);
                Color rest = round ? Color.FromArgb(34, 255, 255, 255) : Color.FromArgb(1, 255, 255, 255), hot = shut && win ? Color.FromRgb(196, 43, 28) : round ? Color.FromArgb(64, 255, 255, 255) : Color.FromArgb(28, 255, 255, 255); var bg = new SolidColorBrush(rest); var b = new Border { Child = s, Background = bg, CornerRadius = new CornerRadius(round ? 12 : 0), Width = round ? 24 : 46, Height = round ? 24 : k.tall - 12, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                var t = new SetTap(b, go, 0, 0) { Width = round ? 34 : 46, Height = round ? 30 : k.tall - 12, BorderThickness = new Thickness(0), Pushes = !win }; t.MouseEnter += delegate { SetMo.Tint(bg, hot, 90); }; t.MouseLeave += delegate { SetMo.Tint(bg, rest, 160); }; return Done(t, tip);
            }
        }
        readonly Action min, max, close; readonly double tall; bool full; readonly Side a, b; public FrameworkElement Left { get { return a; } } public FrameworkElement Right { get { return b; } }
        public WinKeys(Action onMin, Action onMax, Action onClose, double barHeight) { min = onMin; max = onMax; close = onClose; tall = barHeight; a = new Side(this, true); b = new Side(this, false); a.Draw(); b.Draw(); }
        public static bool AtLeft { get { return Feel.Key == "mac"; } }
        public void Zoomed(bool on) { full = on; if (b.Max != null) b.Max.Text = on ? "\uE923" : "\uE922"; }
    }
}

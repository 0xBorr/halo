using System; using System.Collections.Generic; using System.Linq; using System.Windows; using System.Windows.Controls; using System.Windows.Media;
namespace Halo
{
    // A style is a whole way of working: where the bar and the dock stand, what is in them, how windows are placed, how things move, and the colours.
    // It never touches your pinned apps, your wallpaper, or what Halo does in place of Windows.
    public class DeskStyle
    {
        public string Id { get; set; } public string Name { get; set; } public string What { get; set; }
        public string Accent { get; set; } public string Tint { get; set; } public int Glass { get; set; } public int Corners { get; set; }
        public int BarHeight { get; set; } public bool BarLow { get; set; } public int Gap { get; set; }
        public string DockForm { get; set; } public int DockPlace { get; set; } public int DockIcon { get; set; } public double DockZoom { get; set; } public bool DockHide { get; set; } public bool DockAll { get; set; }
        public bool Tiling { get; set; } public string Lines { get; set; } public string Open { get; set; } public string Close { get; set; } public int Ms { get; set; }
        public List<string> Off { get; set; } public List<string> Extra { get; set; } public List<string> Left { get; set; } public List<string> Right { get; set; }
        public string Keys { get; set; } public string Marks { get; set; } public string Rooms { get; set; } public string Clock { get; set; } public string Face { get; set; } public string Skin { get; set; }   // see Feel
        public DeskStyle()
        {
            Id = Name = What = ""; Accent = "#8AB4FF"; Tint = Themes.Plain; Glass = 50; Corners = 2; BarHeight = 32; DockForm = "float"; DockIcon = 44; DockZoom = 1.45; DockHide = DockAll = true; Lines = "all"; Open = "genie"; Close = "dock"; Ms = 190; Off = new List<string>(); Extra = new List<string>(); Keys = Marks = Rooms = Clock = "halo"; Face = Skin = ""; Left = PlaceSet.Left0.ToList(); Right = PlaceSet.Right0.ToList();
        }
        public DeskStyle Copy() { var s = (DeskStyle)MemberwiseClone(); s.Off = Off.ToList(); s.Extra = Extra.ToList(); s.Left = Left.ToList(); s.Right = Right.ToList(); return s; }
    }
    public partial class Config { public string Style { get; set; } public DeskStyle StyleBefore { get; set; } }   // the style chosen last, and how it was before that

    static class Styles
    {
        // The parts that a style decides about. All the others stay as you have them.
        internal static readonly string[] Own = { "bar", "dock", "spaces", "title", "song", "beats", "date", "weather", "layout", "tray", "sound", "network", "battery", "gear", "bell" };
        public static readonly DeskStyle[] All = {
            new DeskStyle { Id = "halo", Name = "Halo", What = "A thin bar at the top, and a dock that comes when you need it" },
            new DeskStyle { Id = "mac", Name = "macOS style", What = "A floating dock that is always there, with icons that swell under the pointer", Keys = "mac", Marks = "dot", Clock = "end", Face = Faces.Inter, Skin = "liquid", Accent = "#4DA3FF", Tint = "#1C1C20", Glass = 6, BarHeight = 28, DockIcon = 52, DockZoom = 1.6, Close = "none", Ms = 230, DockHide = false, DockAll = false, Lines = "off", Off = { "spaces", "weather", "layout", "tray" } }.Order("title,spaces", "tray,battery,sound,network,weather,layout,bell,gear"),
            new DeskStyle { Id = "win11", Name = "Windows 11 style", What = "One taskbar at the bottom: apps in the middle, the clock at the right", Keys = "win", Marks = "line", Clock = "two", Accent = "#4CC2FF", Tint = "#202020", Glass = 62, BarHeight = 48, BarLow = true, DockForm = "bar", DockIcon = 26, DockZoom = 1, DockHide = false, Lines = "off", Open = "bubble", Close = "none", Ms = 160, Off = { "title", "layout", "spaces", "beats" } }.Order("weather,spaces,title", "tray,layout,network,sound,battery,gear,bell"),
            new DeskStyle { Id = "win10", Name = "Windows 10 style", What = "A straight, dark taskbar with your apps at the left", Keys = "win", Marks = "wide", Clock = "two", Accent = "#4AA0EE", Tint = "#101010", Glass = 88, Corners = 0, BarHeight = 40, BarLow = true, DockForm = "bar", DockPlace = -1, DockIcon = 24, DockZoom = 1, DockHide = false, Lines = "off", Open = "bubble", Close = "none", Ms = 120, Off = { "title", "layout", "spaces", "weather", "song", "beats" } }.Order("spaces,title,weather", "tray,layout,network,sound,battery,gear,bell"),
            new DeskStyle { Id = "ubuntu", Name = "Ubuntu style", What = "The dock stands at the left, a slim bar at the top", Keys = "ubuntu", Marks = "dots", Clock = "plain", Accent = "#F0703F", Tint = "#1D1A1D", Glass = 80, BarHeight = 30, DockForm = "left", DockIcon = 46, DockZoom = 1, DockHide = false, Lines = "off", Open = "bubble", Close = "none", Ms = 200, Off = { "layout", "title", "weather", "beats" } }.Order("spaces,title", "tray,weather,layout,network,sound,battery,gear,bell"),
            new DeskStyle { Id = "hypr", Name = "Hyprland style", What = "Windows lay themselves in tiles, with space around them. Made for the keyboard", Keys = "quiet", Rooms = "numbers", Accent = "#CBA6F7", Tint = "#1E1E2E", Glass = 35, BarHeight = 34, Gap = 10, Tiling = true, Lines = "active", Open = "bubble", Close = "none", Ms = 120, Off = { "dock", "gear", "weather" }, Extra = { "pulse" } }.Order("spaces,title", "pulse,weather,layout,tray,sound,network,battery,gear,bell"),
            new DeskStyle { Id = "zen", Name = "Zen", What = "An empty screen. Press the Windows key, or touch the bottom edge", Keys = "quiet", Accent = "#D6D9E0", Tint = "#121212", Glass = 65, DockIcon = 40, DockZoom = 1.2, DockAll = false, Lines = "off", Close = "ash", Ms = 280, Off = { "bar" } },
            new DeskStyle { Id = "cockpit", Name = "Cockpit", What = "Everything in sight: meters, clipboard, screenshots and a dock on every screen", Rooms = "numbers", Accent = "#6FDDB0", Tint = "#0B1716", Glass = 70, Corners = 1, BarHeight = 36, DockIcon = 38, DockZoom = 1.2, DockHide = false, Ms = 120, Extra = { "pulse", "shot", "clip", "night", "power" } } };
        static DeskStyle Order(this DeskStyle s, string left, string right) { s.Left = left.Split(',').ToList(); s.Right = right.Split(',').ToList(); return s; }
        public static DeskStyle Find(string id) { return All.FirstOrDefault(s => s.Id == id); }

        // How it is now, so that you can always go back.
        public static DeskStyle Now()
        {
            Config k = Config.Now; PlaceSet p = k.Places.Clean(); return new DeskStyle { Id = k.Style ?? "", Name = "Before", Accent = k.Accent, Tint = k.Theme.Tint, Glass = k.Theme.Glass, Corners = k.Theme.Corners, BarHeight = k.BarHeight, BarLow = k.Shell.BarLow, Gap = k.Gap, DockForm = k.Shell.DockForm, DockPlace = p.Dock, DockIcon = k.DockIcon, DockZoom = k.DockZoom, DockHide = k.DockAutoHide, DockAll = k.Shell.DockAll, Tiling = k.Tiling, Lines = k.KeySet.Lines, Open = k.Moves.Open, Close = k.Moves.Close, Ms = k.AnimationMs, Off = Own.Where(x => !Parts.On(x)).ToList(), Extra = k.Shell.Extra.ToList(), Left = p.Left.ToList(), Right = p.Right.ToList(), Keys = Feel.Key, Marks = Feel.Mark, Rooms = Feel.Numbers ? "numbers" : "halo", Clock = Feel.Clock, Face = k.Face.Name, Skin = k.Theme.Skin };
        }
        // Only the settings; Show puts it on the screen.
        public static void Put(DeskStyle s)
        {
            Config k = Config.Now; k.FormWas = null; k.Accent = s.Accent; k.Theme.Tint = s.Tint; k.Theme.Glass = s.Glass; k.Theme.Corners = s.Corners; k.BarHeight = s.BarHeight; k.Shell.BarLow = s.BarLow; k.Gap = s.Gap; k.Shell.DockForm = s.DockForm; k.DockIcon = s.DockIcon; k.DockZoom = s.DockZoom; k.DockAutoHide = s.DockHide; k.Shell.DockAll = s.DockAll;
            k.KeySet.Lines = s.Lines; k.Moves.Open = s.Open; k.Moves.Close = s.Close; k.AnimationMs = s.Ms; k.Shell.Extra = BarNew.Keep(s.Extra, k.Shell.Extra); k.Places = new PlaceSet { Left = s.Left.ToList(), Right = s.Right.ToList(), Dock = s.DockPlace };
            foreach (string id in Own.Where(x => !s.Off.Contains(x)).Concat(Own.Where(x => s.Off.Contains(x)))) k.Parts.Set(id, !s.Off.Contains(id));   // on first: one of bar, dock and search always has to stay
            if (App.Tiler != null && !App.Preview) App.Tiler.SetTiling(s.Tiling); k.Tiling = s.Tiling; k.Style = s.Id; k.Theme.Skin = SkinArt.Find(s.Skin) == null ? "" : s.Skin; Feel.Put(k, s);
        }
        // The strips of the bar and the dock change, and Windows then sometimes brings windows back that you had put away. They go back at once, and the window you were in stays in front.
        static void Calm()
        {
            if (App.Tiler == null) return; IntPtr front = N.GetForegroundWindow(); var away = App.Tiler.Wins.Where(w => w.Min).Select(w => w.H).ToList(); var aside = App.Tiler.Wins.Where(w => w.Parked).ToDictionary(w => w.H, w => N.Rect(w.H));
            foreach (int ms in new[] { 150, 450, 1000 })
            {
                var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += delegate
                {
                    t.Stop(); foreach (IntPtr h in away) if (N.IsWindow(h) && !N.IsIconic(h)) { Log.Write("style: a minimised window came back, " + N.Class(h)); N.ShowWindowAsync(h, 7); }
                    foreach (Win w in App.Tiler.Wins) { RECT r; if (w.Parked && aside.TryGetValue(w.H, out r) && !N.Rect(w.H).Same(r)) { Log.Write("style: a window of another workspace moved, " + N.Class(w.H)); N.SetWindowPos(w.H, IntPtr.Zero, r.L, r.T, r.W, r.H, N.NOZORDER | N.NOACTIVATE | N.ASYNC); } }
                    IntPtr now = N.GetForegroundWindow(); if (now != front && N.IsWindow(front) && !N.IsIconic(front)) { Log.Write("style: another window came in front, " + N.Class(now)); N.Focus(front); }
                }; t.Start();
            }
        }
        public static void Show() { if (App.Preview) return; Calm(); Feel.Show(); Themes.Paint(true); Notify.Gate(); Weather.Refresh(); if (App.Tiler != null) { App.Tiler.Lines(false); App.Tiler.Soon(); } }
        public static void Use(DeskStyle s) { DeskStyle was = Now(); Put(s); Config.Now.StyleBefore = was; if (!App.Preview) Config.Save(); SetPaint.Glide(); Show(); }
        // What the parts of the setup screen are in this style. Null: a style says nothing about it.
        public static bool? Says(DeskStyle s, string part) { if (part == "hide") return s.DockHide; if (part == "dockall") return s.DockAll; if (part == "song") return null; return Own.Contains(part) ? !s.Off.Contains(part) : (bool?)null; }

        internal static FrameworkElement Tagged(FrameworkElement e, bool on)
        {
            if (!on) return e; var g = new Grid(); g.Children.Add(e); g.Children.Add(new Border { Child = Ui.T("Recommended", 11, SetPaint.Ink, true), Background = SetPaint.Accent, CornerRadius = new CornerRadius(9), Padding = new Thickness(8, 2, 8, 3), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(6) }); return g;
        }
        // ---------------------------------------------------------------- Settings > Personalise > Style
        internal static void Page(SetPage p)
        {
            LookPicture big = LookTabs.Head(p, 0); string on = Config.Now.Style ?? "halo"; DeskStyle now = Now(); var grid = new SetTiles { Least = 208, Gap = 10 };
            foreach (DeskStyle x in All)
            {
                DeskStyle s = x; FrameworkElement small = Tagged(new StylePicture { S = s, Height = 112 }, s.Id == "halo"); var card = new Border { Child = Ui.Col(small, Ui.T(s.Name, 14, null, true).At(4, 10, 4, 0), SetPaint.Wrap(s.What, 12, SetPaint.Quiet, false).At(4, 3, 4, 4)), Padding = new Thickness(7), CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1.5), BorderBrush = s.Id == on ? (Brush)SetPaint.Accent : SetHalo.Rim, Background = SetHalo.Glass };
                var tap = new SetTap(card, delegate { Use(LookTabs.Kept(s)); p.View.Again(); }, 1, 14) { CornerRadius = new CornerRadius(15), BorderThickness = new Thickness(0), Pushes = false }; tap.MouseEnter += delegate { big.Set(LookTabs.Kept(s)); }; tap.MouseLeave += delegate { big.Set(now); }; System.Windows.Automation.AutomationProperties.SetName(tap, s.Name); grid.Children.Add(tap);
            }
            p.Children.Add(grid); p.Card(p.Switch("\uE790", "Keep my theme and colours", "On: another layout changes only the layout. Off: it brings the look that belongs to it. Turns itself on when you choose a theme or colours", () => Config.Now.Theme.Keep, v => { Config.Now.Theme.Keep = v; p.View.Save(); }));
            Feel.Rows(p); DeskStyle before = Config.Now.StyleBefore; var back = SetTap.Button("Go back", delegate { if (Config.Now.StyleBefore != null) { Use(Config.Now.StyleBefore); p.View.Again(); } }, 0); if (before == null) { back.IsEnabled = false; back.Opacity = 0.4; }
            p.Section("Not what you wanted?"); p.Card(new SetLine("\uE7A7", "Undo the last style", before == null ? "You have not chosen another style yet" : "Everything as it was before you chose it", back), p.Link("Change the parts yourself", "Top bar, dock, colours and borders stay yours to change after choosing a style", "look", "\uE771"));
        }

        public static void Checks(Dictionary<string, Action> all)
        {
            Feel.Checks(all);
            // The settings of this PC with each style in it, for trying them on a real screen (tools\try-styles.ps1). Only copies are written.
            all["style-files"] = delegate { string home = Config.Dir; foreach (DeskStyle s in All) try { Config.Load(); Put(s); string d = System.IO.Path.Combine(App.outDir, s.Id); System.IO.Directory.CreateDirectory(d); Config.Dir = d; Config.Save(); } finally { Config.Dir = home; } };
            all["style-check"] = delegate
            {
                var o = new System.Text.StringBuilder(); int bad = 0; Action<string, bool> ok = (n, r) => { if (!r) bad++; o.AppendLine((r ? "ok    " : "FAIL  ") + n); }; Config was = Config.Now; try
                {
                    Config.Now = new Config(); foreach (DeskStyle s in All)
                    {
                        Put(s); DeskStyle n = Now(); ok(s.Id + ": comes back the same", n.BarLow == s.BarLow && n.DockForm == s.DockForm && n.Tiling == s.Tiling && n.Gap == s.Gap && n.DockHide == s.DockHide && n.Accent == s.Accent && n.Off.OrderBy(x => x).SequenceEqual(s.Off.OrderBy(x => x)) && n.Extra.SequenceEqual(s.Extra)); ok(s.Id + ": every part has one place", n.Left.Concat(n.Right).Distinct().Count() == PlaceSet.Left0.Length + PlaceSet.Right0.Length);
                        ok(s.Id + ": something to start apps with", Parts.On("bar") || Parts.On("dock") || Parts.On("search")); ok(s.Id + ": known motions", MovePage.Opens.Contains(s.Open) && MovePage.Closes.Contains(s.Close)); ok(s.Id + ": colours that can be read", Themes.Is(s.Accent) && Themes.Is(s.Tint));
                    }
                    Put(All[0]); DeskStyle first = Now(); Use(Find("ubuntu")); Use(Config.Now.StyleBefore); DeskStyle again = Now(); ok("going back", again.DockForm == first.DockForm && again.Accent == first.Accent && again.Off.Count == first.Off.Count); ok("the setup follows", Says(Find("hypr"), "dock") == false && Says(Find("mac"), "hide") == false && Says(Find("mac"), "keys") == null);
                    foreach (DeskStyle s in All) { var pic = new StylePicture { S = s, Width = 640, Height = 360 }; App.Shoot(pic, 640, 360, "style-" + s.Id); }
                }
                finally { Config.Now = was; }
                o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); System.IO.File.WriteAllText(System.IO.Path.Combine(App.outDir, "style-check.txt"), o.ToString());
            };
        }
    }

    // A small desktop, drawn from what a style really says.
    class StylePicture : FrameworkElement
    {
        DeskStyle s; public DeskStyle S { get { return s; } set { if (s == value) return; s = value; InvalidateVisual(); } }
        static readonly Brush sky = Sky(); static Brush Sky() { var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0.7, 1) }; g.GradientStops.Add(new GradientStop(Color.FromRgb(38, 46, 74), 0)); g.GradientStops.Add(new GradientStop(Color.FromRgb(88, 82, 112), 0.6)); g.GradientStops.Add(new GradientStop(Color.FromRgb(150, 112, 106), 1)); g.Freeze(); return g; }
        void Keys(DrawingContext d, Rect w, double u, Brush faint, Brush soft, Brush accent)
        {
            double y = w.Y + 11 * u; if (s.Keys == "mac") { Color[] c = { Color.FromRgb(255, 95, 87), Color.FromRgb(254, 188, 46), Color.FromRgb(40, 200, 64) }; for (int i = 0; i < 3; i++) d.DrawEllipse(new SolidColorBrush(c[i]), null, new Point(w.X + (12 + i * 11) * u, y), 3.4 * u, 3.4 * u); return; } if (s.Keys == "quiet") return;
            if (s.Keys == "win") { var p = new Pen(soft, Math.Max(0.8, 1.1 * u)); double x = w.Right - 13 * u, q = 3 * u; d.DrawLine(p, new Point(x - q, y - q), new Point(x + q, y + q)); d.DrawLine(p, new Point(x - q, y + q), new Point(x + q, y - q)); x -= 18 * u; d.DrawRectangle(null, p, new Rect(x - q, y - q, 2 * q, 2 * q)); x -= 18 * u; d.DrawLine(p, new Point(x - q, y), new Point(x + q, y)); return; }
            for (int i = 0; i < 3; i++) d.DrawEllipse(s.Keys == "halo" && i == 0 ? accent : faint, null, new Point(w.Right - (12 + i * (s.Keys == "ubuntu" ? 14 : 11)) * u, y), (s.Keys == "ubuntu" ? 5 : 3) * u, (s.Keys == "ubuntu" ? 5 : 3) * u);
        }
        protected override void OnRender(DrawingContext d)
        {
            double W = ActualWidth, H = ActualHeight; if (s == null || W < 40 || H < 30) return; Color ac = SetupTheme.Of(s.Accent), ti = SetupTheme.Of(s.Tint); double u = Math.Min(W / 640, H / 360) * 1.15, r = s.Corners == 0 ? 0 : s.Corners == 1 ? 4 * u : 9 * u;
            Brush accent = new SolidColorBrush(ac), pane = new SolidColorBrush(Color.FromArgb((byte)(255 * Themes.Solid(0.8, Themes.FitTint(ti), s.Glass)), ti.R, ti.G, ti.B)), white = Ui.B(225, 255, 255, 255), soft = Ui.B(120, 255, 255, 255), faint = Ui.B(42, 255, 255, 255); var rim = new Pen(faint, Math.Max(0.7, u)); var edge = new Pen(accent, Math.Max(1, 1.8 * u));
            d.PushClip(new RectangleGeometry(new Rect(0, 0, W, H), 9, 9)); d.DrawRectangle(sky, null, new Rect(0, 0, W, H)); Color g2 = Color.FromArgb(70, ac.R, ac.G, ac.B); d.DrawRectangle(new RadialGradientBrush(g2, Color.FromArgb(0, ac.R, ac.G, ac.B)) { Center = new Point(0.8, 0.15), GradientOrigin = new Point(0.8, 0.15), RadiusX = 0.8, RadiusY = 0.9 }, null, new Rect(0, 0, W, H));
            Action<Brush, Pen, double, double, double, double, double> box = (b, p, x, y, w, h, c) => d.DrawRoundedRectangle(b, p, new Rect(x, y, Math.Max(0, w), Math.Max(0, h)), c, c);
            bool bar = !s.Off.Contains("bar"), dock = !s.Off.Contains("dock"), inBar = s.DockForm == "bar", left = s.DockForm == "left"; double gap = s.Gap * u, bh = bar ? s.BarHeight * 0.8 * u : 0, by = s.BarLow ? H - bh : gap, ic = s.DockIcon * 0.72 * u, pad = 7 * u; double top = bar && !s.BarLow ? bh + gap : 0, low = bar && s.BarLow ? bh : 0, side = 0;
            if (dock && !s.DockHide && !inBar) { if (left) side = ic + 2 * pad; else low += ic + 2 * pad + 8 * u; }
            // windows
            var area = new Rect(side, top, W - side, Math.Max(10, H - top - low)); Action<Rect, bool> win = (w, main) => { d.DrawRoundedRectangle(pane, main && s.Lines != "off" ? edge : rim, w, r, r); Keys(d, w, u, faint, soft, accent); for (int i = 0; i < 4 && 40 + i * 20 < w.Height / u; i++) box(i == 0 ? white : faint, null, w.X + 16 * u, w.Y + (28 + i * 19) * u, w.Width * (i == 0 ? 0.36 : 0.72 - i * 0.12), 7 * u, 3 * u); };
            if (s.Tiling) { double hw = (area.Width - 3 * gap) / 2, hh = (area.Height - 3 * gap) / 2; win(new Rect(area.X + gap, area.Y + gap, hw, area.Height - 2 * gap), true); win(new Rect(area.X + 2 * gap + hw, area.Y + gap, hw, hh), false); win(new Rect(area.X + 2 * gap + hw, area.Y + 2 * gap + hh, hw, hh), false); }
            else if (s.Id == "zen") { box(pane, rim, W * 0.27, H * 0.4, W * 0.46, 34 * u, 17 * u); d.DrawEllipse(null, new Pen(accent, 1.8 * u), new Point(W * 0.27 + 20 * u, H * 0.4 + 17 * u), 5.5 * u, 5.5 * u); box(soft, null, W * 0.27 + 38 * u, H * 0.4 + 14 * u, W * 0.18, 6 * u, 3 * u); }
            else { win(new Rect(area.X + area.Width * 0.12, area.Y + area.Height * 0.12, area.Width * 0.5, area.Height * 0.68), true); win(new Rect(area.X + area.Width * 0.5, area.Y + area.Height * 0.3, area.Width * 0.38, area.Height * 0.58), false); }
            // bar
            if (bar)
            {
                double bx = s.Gap > 0 ? gap : 0, bw = W - 2 * bx, my = by + bh / 2; box(pane, s.Gap > 0 ? rim : null, bx, by, bw, bh, s.Gap > 0 ? r * 0.8 : 0); double x = bx + 14 * u; d.DrawEllipse(null, new Pen(white, 1.7 * u), new Point(x, my), 5 * u, 5 * u); x += 16 * u;
                foreach (string id in s.Left) if (!s.Off.Contains(id)) { if (id == "spaces" && s.Rooms == "numbers") { for (int i = 0; i < 4; i++) box(i == 0 ? accent : faint, null, x + i * 14 * u - 4 * u, my - 5.5 * u, 11 * u, 11 * u, 3 * u); x += 58 * u; } else if (id == "spaces") { for (int i = 0; i < 4; i++) d.DrawEllipse(i == 0 ? accent : soft, null, new Point(x + i * 11 * u, my), (i == 0 ? 3.4 : 2.6) * u, (i == 0 ? 3.4 : 2.6) * u); x += 50 * u; } else { box(soft, null, x, my - 3 * u, 48 * u, 6 * u, 3 * u); x += 60 * u; } }
                double at = bx + bw - 12 * u; if (s.BarLow) { box(white, null, at - 34 * u, my - 7 * u, 34 * u, 5 * u, 2 * u); box(soft, null, at - 26 * u, my + 2 * u, 26 * u, 4.5 * u, 2 * u); at -= 46 * u; } else if (s.Clock == "end") { box(white, null, at - 46 * u, my - 3 * u, 46 * u, 6 * u, 3 * u); at -= 58 * u; } else { if (s.Clock == "halo") box(Ui.B(120, 0, 0, 0), null, W / 2 - 33 * u, my - bh * 0.36, 66 * u, bh * 0.72, bh * 0.36); box(white, null, W / 2 - 24 * u, my - 3 * u, 48 * u, 6 * u, 3 * u); }
                foreach (string id in Enumerable.Reverse(s.Right)) { bool on = BarBits.Extra(id) ? s.Extra.Contains(id) : !s.Off.Contains(id); if (!on || id == "battery") continue; box(id == "pulse" ? accent : soft, null, at - 9 * u, my - 4.5 * u, 9 * u, 9 * u, 3 * u); at -= 17 * u; }
            }
            // dock
            if (dock)
            {
                Color[] c = { ac, Color.FromRgb(120, 190, 255), Color.FromRgb(255, 170, 120), Color.FromRgb(150, 220, 160), Color.FromRgb(235, 140, 190), Color.FromRgb(240, 215, 130) }; int n = 6; double step = ic + 6 * u, len = n * step - 6 * u; if (!s.DockHide || s.Id == "halo")
                {
                    if (left) { double hh = len + 2 * pad, y = top + (H - top - hh) / 2; box(pane, rim, 7 * u, y, ic + 2 * pad, hh, r); for (int i = 0; i < n; i++) { box(new SolidColorBrush(c[i]), null, 7 * u + pad, y + pad + i * step, ic, ic, ic * 0.24); if (i < 3) d.DrawEllipse(i == 1 ? accent : soft, null, new Point(7 * u + pad * 0.5, y + pad + i * step + ic / 2), 1.8 * u, 1.8 * u); } }
                    else
                    {
                        double x = inBar && s.DockPlace < 0 ? 42 * u : (W - len) / 2, y = inBar ? by + (bh - ic) / 2 : H - ic - pad - 8 * u; if (!inBar) box(pane, rim, x - pad, y - pad, len + 2 * pad, ic + 2 * pad, r);
                        for (int i = 0; i < n; i++) { double z = s.DockZoom > 1.5 ? i == 2 ? 1.35 : i == 1 || i == 3 ? 1.14 : 1 : 1, q = ic * z; box(new SolidColorBrush(c[i]), null, x + i * step - (q - ic) / 2, y - (q - ic), q, q, q * 0.24); } for (int i = 0; i < 3; i++) { double q = x + i * step + ic / 2; if (s.Marks == "wide") box(accent, null, q - ic * (i == 1 ? 0.62 : 0.42), by + bh - 2 * u, ic * (i == 1 ? 1.24 : 0.84), 2 * u, 0); else if (inBar) box(i == 1 ? accent : soft, null, q - ic * (i == 1 ? 0.28 : 0.12), by + bh - 4 * u, ic * (i == 1 ? 0.56 : 0.24), 2 * u, u); else if (s.Marks == "dot") d.DrawEllipse(white, null, new Point(q, y + ic + pad * 0.5), 1.5 * u, 1.5 * u); else box(i == 1 ? accent : soft, null, q - (i == 1 ? 5 : 2) * u, y + ic + pad * 0.35, (i == 1 ? 10 : 4) * u, 2.4 * u, u); }
                    }
                }
            }
            d.Pop();
        }
    }
}

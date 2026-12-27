using System; using System.Collections.Generic; using System.Linq; using System.Windows; using System.Windows.Controls; using System.Windows.Input; using System.Windows.Media;
namespace Halo
{
    // Where the parts of the top bar and the dock stand. The clock always stays in the middle.
    public class PlaceSet
    {
        public List<string> Left { get; set; } public List<string> Right { get; set; } public int Dock { get; set; }   // the dock: -1 left, 0 middle, 1 right
        public static readonly string[] Left0 = { "spaces", "title" }, Right0 = BarBits.Extras.Concat(new[] { "weather", "layout", "tray", "sound", "network", "battery", "gear", "bell" }).ToArray();
        public PlaceSet() { Left = Left0.ToList(); Right = Right0.ToList(); }
        // Every part exactly once, whatever stands in the file. A part that is new gets its usual place: after the one that usually stands before it.
        public PlaceSet Clean()
        {
            var all = Left0.Concat(Right0).ToList(); var seen = new HashSet<string>(); Left = (Left ?? new List<string>()).Where(x => all.Contains(x) && seen.Add(x)).ToList(); Right = (Right ?? new List<string>()).Where(x => all.Contains(x) && seen.Add(x)).ToList();
            foreach (string[] usual in new[] { Left0, Right0 }) for (int i = 0; i < usual.Length; i++)
                {
                    if (!seen.Add(usual[i])) continue; List<string> l = usual == Left0 ? Left : Right; int at = i == 0 ? 0 : l.IndexOf(usual[i - 1]) + 1; if (at == 0 && i > 0 && usual == Right0 && !Array.Exists(BarBits.Extras, x => x == usual[i])) at = l.Count; l.Insert(at, usual[i]);
                }
            Dock = Math.Max(-1, Math.Min(1, Dock)); return this;
        }
        public bool Plain { get { return Dock == 0 && Left.SequenceEqual(Left0) && Right.SequenceEqual(Right0); } }
    }
    public partial class Config { PlaceSet places; public PlaceSet Places { get { if (places == null) places = new PlaceSet(); return places; } set { places = value == null ? null : value.Clean(); } } }

    // A small picture of the screen. Drag the parts of the bar, and the dock, to where you want them; drag a part down or click it to switch it off, and up again to add it. The real ones follow at once.
    class ArrangeBoard : Border
    {
        class Chip { public string Id, Name; public Border Box; public TranslateTransform At = new TranslateTransform(); public ScaleTransform Big = new ScaleTransform(1, 1); }
        const double Tall = 222, Strip = 44, ShelfY = 72, DockW = 150; readonly Canvas c = new Canvas { Height = Tall, ClipToBounds = true }; readonly List<Chip> chips = new List<Chip>(); readonly Border strip, clock, dock; readonly TranslateTransform dockAt = new TranslateTransform(); readonly ScaleTransform dockBig = new ScaleTransform(1, 1); readonly TextBlock tell, shelf; readonly StackPanel pills; readonly List<Action> looks = new List<Action>(); readonly Action done;
        Chip held; bool dockHeld, moved; double grab, grabY, downX, downY, w; readonly List<string> left, right; const string Usual = "Click: on or off   \u00B7   Right-click: its settings   \u00B7   Drag: another place";
        public ArrangeBoard(Action changed)
        {
            done = changed; PlaceSet p = Config.Now.Places.Clean(); left = p.Left.ToList(); right = p.Right.ToList(); Child = c; CornerRadius = new CornerRadius(12); BorderThickness = new Thickness(1); BorderBrush = SetPaint.Rim; ClipToBounds = true; Margin = new Thickness(16, 4, 16, 14);
            Color k = SetPaint.Accent.Color; Background = new LinearGradientBrush(Color.FromArgb(58, k.R, k.G, k.B), Color.FromArgb(14, k.R, k.G, k.B), 60);
            strip = new Border { Height = Strip, Background = Ui.B(215, 24, 26, 34), BorderBrush = SetPaint.Hair, BorderThickness = new Thickness(0, 0, 0, 1) }; c.Children.Add(strip);
            clock = new Border { Height = 30, Width = 74, CornerRadius = new CornerRadius(9), Background = Ui.B(26, 255, 255, 255), Child = Ui.T(DateTime.Now.ToString("HH:mm"), 13, null, true), ToolTip = SetPaint.Tip("The clock stays in the middle") }; ((TextBlock)clock.Child).HorizontalAlignment = HorizontalAlignment.Center; Canvas.SetTop(clock, 7); c.Children.Add(clock);
            shelf = Ui.T("Switched off", 11.5, SetPaint.Soft, false); shelf.TextAlignment = TextAlignment.Center; Canvas.SetTop(shelf, 52); c.Children.Add(shelf);
            foreach (BarBit b in BarBits.All) { if (b.Id == "battery" && !App.Preview && !Battery.Here) continue; Add(b); }
            pills = Ui.Row(Pill("date", "Date"), Pill("song", "Song"), Pill("beats", "Dancing bars"), new Border { Width = 14 }, Pill("bar", "Top bar"), Pill("dock", "Dock")); pills.HorizontalAlignment = HorizontalAlignment.Center; Canvas.SetTop(pills, 114); c.Children.Add(pills);
            tell = Ui.T(Usual, 12.5, Ui.B(200, 255, 255, 255), false); tell.TextAlignment = TextAlignment.Center; Canvas.SetTop(tell, 148); c.Children.Add(tell);
            var icons = Ui.Row(Enumerable.Range(0, 5).Select(i => (UIElement)new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(5), Background = i == 2 ? (Brush)SetPaint.Accent : Ui.B(90, 255, 255, 255), Margin = new Thickness(4, 0, 4, 0) }).ToArray()); icons.HorizontalAlignment = HorizontalAlignment.Center;
            dock = new Border { Width = DockW, Height = 34, CornerRadius = new CornerRadius(11), Background = Ui.B(225, 34, 37, 47), BorderBrush = SetPaint.Rim, BorderThickness = new Thickness(1), Child = icons, Cursor = Cursors.SizeWE, Focusable = true, FocusVisualStyle = null, ToolTip = SetPaint.Tip("The dock and the search"), RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new TransformGroup { Children = { dockBig, dockAt } } }; Canvas.SetTop(dock, Tall - 44); c.Children.Add(dock);
            dock.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Menu("dock", "the dock", Parts.On("dock"), delegate { if (Parts.Set("dock", !Parts.On("dock"))) { Look(); done(); } else tell.Text = "Keep the top bar, the dock or the search: one of them"; }); };
            looks.Add(delegate { dock.Opacity = Parts.On("dock") ? 1 : 0.35; strip.Opacity = Parts.On("bar") ? 1 : 0.45; });
            dock.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; dockHeld = true; grab = e.GetPosition(c).X - dockAt.X; Lift(dockBig, 1.07); dock.CaptureMouse(); dock.Focus(); }; dock.MouseMove += delegate(object s, MouseEventArgs e) { if (dockHeld) Set(dockAt, TranslateTransform.XProperty, Ui.Clamp(e.GetPosition(c).X - grab, 8, w - DockW - 8)); };
            dock.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; dock.ReleaseMouseCapture(); }; dock.LostMouseCapture += delegate { if (!dockHeld) return; dockHeld = false; Lift(dockBig, 1); DockTo(Nearest(dockAt.X + DockW / 2)); };
            dock.KeyDown += delegate(object s, KeyEventArgs e) { int d = Way(e.Key); if (d == 0) return; e.Handled = true; DockTo(Math.Max(-1, Math.Min(1, Config.Now.Places.Dock + d))); }; dock.GotKeyboardFocus += delegate { dock.BorderBrush = SetPaint.Accent; }; dock.LostKeyboardFocus += delegate { dock.BorderBrush = SetPaint.Rim; };
            Look(); c.SizeChanged += delegate { w = c.ActualWidth; strip.Width = shelf.Width = tell.Width = pills.Width = w; Lay(false); };
        }
        void Add(BarBit b)
        {
            var x = new Chip { Id = b.Id, Name = b.Name }; x.Box = new Border { Height = 30, CornerRadius = new CornerRadius(9), Background = Ui.B(34, 255, 255, 255), BorderThickness = new Thickness(1.5), BorderBrush = Brushes.Transparent, Child = SetPaint.Icon(b.Glyph, 14, null), Cursor = Cursors.Hand, Focusable = true, FocusVisualStyle = null, ToolTip = SetPaint.Tip(b.Name), RenderTransformOrigin = new Point(0.5, 0.5) };
            System.Windows.Automation.AutomationProperties.SetName(x.Box, b.Name); ((FrameworkElement)x.Box.Child).HorizontalAlignment = HorizontalAlignment.Center; x.Box.RenderTransform = new TransformGroup { Children = { x.Big, x.At } }; Canvas.SetTop(x.Box, 7);
            x.Box.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Begin(x, e.GetPosition(c)); x.Box.CaptureMouse(); x.Box.Focus(); }; x.Box.MouseMove += delegate(object s, MouseEventArgs e) { if (held == x) Move(e.GetPosition(c)); }; x.Box.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; if (held == x) Move(e.GetPosition(c)); x.Box.ReleaseMouseCapture(); }; x.Box.LostMouseCapture += delegate { if (held == x) End(); };
            x.Box.KeyDown += delegate(object s, KeyEventArgs e) { int d = Way(e.Key); if (d != 0) { e.Handled = true; Step(x.Id, d); } else if (e.Key == Key.Space || e.Key == Key.Enter || e.Key == Key.Delete) { e.Handled = true; Flip(x.Id); } }; x.Box.GotKeyboardFocus += delegate { x.Box.BorderBrush = SetPaint.Accent; Say(x); }; x.Box.LostKeyboardFocus += delegate { Paint(x); };
            x.Box.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Menu(x.Id, x.Name, BarBits.On(x.Id), () => Flip(x.Id)); }; x.Box.MouseEnter += delegate { if (held == null) Say(x); }; x.Box.MouseLeave += delegate { if (held == null) tell.Text = Usual; };
            chips.Add(x); c.Children.Add(x.Box);
        }
        // On: filled in your colour. Off: only an empty outline with a line through it.
        void Paint(Chip x)
        {
            bool on = BarBits.On(x.Id); var t = (TextBlock)x.Box.Child; Color a = SetPaint.Accent.Color; x.Box.Background = on ? (Brush)new SolidColorBrush(Color.FromArgb(120, a.R, a.G, a.B)) : Ui.B(8, 255, 255, 255); x.Box.BorderBrush = on ? (Brush)SetPaint.Accent : Ui.B(90, 255, 255, 255); t.Foreground = on ? Ui.White : Ui.B(130, 255, 255, 255); t.TextDecorations = on ? null : TextDecorations.Strikethrough;
            x.Box.ToolTip = SetPaint.Tip(x.Name + (on ? ": on. Click to switch it off, right-click for its settings" : ": off. Click to switch it on")); System.Windows.Automation.AutomationProperties.SetName(x.Box, x.Name + (on ? ", on" : ", off"));
        }
        // Where the settings of a part are.
        internal static string Goal(string id)
        {
            switch (id) { case "spaces": return "tiling/Workspaces"; case "layout": return "tiling"; case "sound": return "sound"; case "network": return "network"; case "bell": return "notify"; case "battery": case "power": return "power"; case "weather": return "look/Weather city"; case "song": case "beats": return "sound/Music"; case "date": return "time"; case "night": return "display/Night light"; case "clip": return "input/Clipboard history"; case "gear": return "home"; case "pulse": return "task"; case "dock": return "look/Dock"; default: return "look/Top bar"; }
        }
        static void Menu(string id, string name, bool on, Action flip)
        {
            if (App.Preview) return; string g = Goal(id); Action open = delegate { if (g == "task") { TaskHub.Open("performance"); return; } int i = g.IndexOf('/'); if (Flyout.Open != null) Flyout.Open.Shut(); SettingsHub.Open(i < 0 ? g : g.Substring(0, i), i < 0 ? null : g.Substring(i + 1)); };
            POINT q; N.GetCursorPos(out q); if (Flyout.Open != null) Flyout.Open.Stay = () => HaloMenu.IsOpen; HaloMenu.Show(q.X, q.Y, new List<MenuEntry> { new MenuEntry("\uE713", "Settings of " + name, null, open), new MenuEntry(on ? "\uE711" : "\uE73E", on ? "Switch off" : "Switch on", null, flip) });
        }
        static int Way(Key k) { return k == Key.Left ? -1 : k == Key.Right ? 1 : 0; }
        // A part that has no place of its own: in the clock, or the bar and the dock as a whole.
        Border Pill(string id, string name)
        {
            var t = Ui.T(name, 11.5, null, false); var tap = new SetTap(t, delegate { bool on = !Parts.On(id); if (!Parts.Set(id, on)) { tell.Text = "Keep the top bar, the dock or the search: one of them"; return; } if (!on && id == "bar") BarPanel.Gone(); Look(); done(); }, 1, 34) { Padding = new Thickness(9, 3, 9, 4), Margin = new Thickness(2, 0, 2, 0), CornerRadius = new CornerRadius(12) }; var back = new Border { Child = tap, CornerRadius = new CornerRadius(12) };
            back.BorderThickness = new Thickness(1.5); tap.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Menu(id, name, Parts.On(id), () => tap.Go()); };
            looks.Add(delegate { bool on = Parts.On(id); back.Background = on ? (Brush)SetPaint.Accent : Ui.B(8, 255, 255, 255); back.BorderBrush = on ? (Brush)SetPaint.Accent : Ui.B(90, 255, 255, 255); t.Text = (on ? "\u2713  " : "") + name; t.Foreground = on ? (Brush)SetPaint.Ink : Ui.B(150, 255, 255, 255); t.TextDecorations = on ? null : TextDecorations.Strikethrough; tap.ToolTip = SetPaint.Tip(on ? "On. Click to switch it off, right-click for its settings" : "Off. Click to switch it on"); }); return back;
        }
        void Look() { foreach (Action a in looks) a(); }

        // ---- moving things. The lists keep every part, also those that are off, so that they come back where they were.
        static List<string> Shown(List<string> l) { return l.Where(BarBits.On).ToList(); }
        void Put(string id, List<string> l, int at) { left.Remove(id); right.Remove(id); var v = Shown(l); if (at < v.Count) l.Insert(l.IndexOf(v[Math.Max(0, at)]), id); else l.Insert(v.Count == 0 ? l.Count : l.IndexOf(v[v.Count - 1]) + 1, id); }
        // The answer to a drag, without a mouse: also what the tests use.
        internal void Step(string id, int d)
        {
            if (!BarBits.On(id)) return; List<string> l = left.Contains(id) ? left : right; var v = Shown(l); int to = v.IndexOf(id) + d; if (l == left && to >= v.Count) Put(id, right, 0); else if (l == right && to < 0) Put(id, left, 99); else Put(id, l, Math.Max(0, to)); Lay(true); Keep();
        }
        internal void Flip(string id) { bool on = !BarBits.On(id); BarBits.Set(id, on); Lay(true); Keep(); Chip x = chips.Find(y => y.Id == id); if (x != null) Say(x); }
        internal void DockTo(int n) { Config.Now.Places.Dock = n; Lay(true); Dock.Settle(); done(); }
        internal void Reset()
        {
            left.Clear(); left.AddRange(PlaceSet.Left0); right.Clear(); right.AddRange(PlaceSet.Right0); Config.Now.Places.Dock = 0; foreach (BarBit b in BarBits.All) BarBits.Set(b.Id, !b.Extra); foreach (string s in new[] { "date", "song", "beats", "bar", "dock" }) Parts.Set(s, true); Look(); Lay(true); Dock.Settle(); Keep(); tell.Text = "Everything is back in its own place";
        }
        void Keep() { PlaceSet p = Config.Now.Places; p.Left = left.ToList(); p.Right = right.ToList(); if (!App.Preview) App.PartsChanged("places"); done(); }
        int Count { get { return Math.Max(1, chips.Count(x => BarBits.On(x.Id))); } }
        double Wide { get { return Math.Max(18, Math.Min(38, (w - 74 - 40) / Count - 4)); } }
        int Nearest(double x) { return x < w * 0.36 ? -1 : x > w * 0.64 ? 1 : 0; }
        void Lay(bool glide)
        {
            if (w < 50) return; double a = Wide, step = a + 4; var l = Shown(left).Where(Mine).ToList(); var r = Shown(right).Where(Mine).ToList(); var off = chips.Where(x => !BarBits.On(x.Id)).ToList(); shelf.Visibility = off.Count > 0 ? Visibility.Visible : Visibility.Hidden;
            foreach (Chip x in chips)
            {
                bool on = BarBits.On(x.Id); x.Box.Width = on ? a : 34; x.Box.Opacity = 1; if (x == held) continue; Paint(x); int i = l.IndexOf(x.Id), n = off.IndexOf(x);
                Glide(x.At, TranslateTransform.XProperty, n >= 0 ? (w - off.Count * 40 + 6) / 2 + n * 40 : i >= 0 ? 10 + i * step : w - 10 - a - (r.Count - 1 - r.IndexOf(x.Id)) * step, glide); Glide(x.At, TranslateTransform.YProperty, n >= 0 ? ShelfY - 7 : 0, glide);
            }
            Canvas.SetLeft(clock, (w - 74) / 2); int d = Config.Now.Places.Dock; if (!dockHeld) Glide(dockAt, TranslateTransform.XProperty, d < 0 ? 14 : d > 0 ? w - DockW - 14 : (w - DockW) / 2, glide);
        }
        bool Mine(string id) { return chips.Exists(x => x.Id == id); }
        static void Glide(TranslateTransform t, DependencyProperty p, double x, bool glide) { SetMo.To(t, p, x, glide ? 340 : 0, true); }
        static void Set(TranslateTransform t, DependencyProperty p, double x) { t.BeginAnimation(p, null); t.SetValue(p, x); }
        static void Lift(ScaleTransform s, double v) { SetMo.To(s, ScaleTransform.ScaleXProperty, v, 220, true); SetMo.To(s, ScaleTransform.ScaleYProperty, v, 220, true); }
        void Say(Chip x) { tell.Text = x.Name + (BarBits.On(x.Id) ? ": on" : ": off"); }
        void Begin(Chip x, Point p) { held = x; moved = false; downX = p.X; downY = p.Y; double ax = x.At.X, ay = x.At.Y; grab = p.X - ax; grabY = p.Y - ay; Set(x.At, TranslateTransform.XProperty, ax); Set(x.At, TranslateTransform.YProperty, ay); Panel.SetZIndex(x.Box, 9); Lift(x.Big, 1.2); x.Box.Background = SetPaint.Accent; ((TextBlock)x.Box.Child).Foreground = SetPaint.Ink; Say(x); }
        void Move(Point p)
        {
            if (!moved && Math.Abs(p.X - downX) + Math.Abs(p.Y - downY) < 9) return; moved = true; bool on = p.Y < Strip + 12; Set(held.At, TranslateTransform.XProperty, Ui.Clamp(p.X - grab, 2, w - 40)); Set(held.At, TranslateTransform.YProperty, Ui.Clamp(p.Y - grabY, -2, ShelfY + 14));
            if (on != BarBits.On(held.Id)) { BarBits.Quiet(held.Id, on); tell.Text = held.Name + (on ? "" : ": let go to switch it off"); }
            if (on) { double a = Wide, step = a + 4, m = held.At.X + a / 2; left.Remove(held.Id); right.Remove(held.Id); int l = Shown(left).Count(Mine), r = Shown(right).Count(Mine); if (m < w / 2) Put(held.Id, left, Math.Max(0, Math.Min(l, (int)Math.Round((m - 10 - a / 2) / step)))); else Put(held.Id, right, Math.Max(0, Math.Min(r, r - (int)Math.Round((w - 10 - a / 2 - m) / step)))); }
            Lay(true);
        }
        void End() { Chip x = held; held = null; Panel.SetZIndex(x.Box, 0); Lift(x.Big, 1); Paint(x); if (!moved) { Flip(x.Id); return; } BarBits.Set(x.Id, BarBits.On(x.Id)); Lay(true); Keep(); }

        public static void Add(SetPage p)
        {
            ArrangeBoard b = new ArrangeBoard(p.View.Save); p.Section("Arrange"); p.Card(new SetLine("\uE7C2", "Arrange the bar and dock", "Click a part to switch it on or off, right-click it for its settings, drag it to another place", SetTap.Button("Back to normal", b.Reset, 0)), new Border { Child = b, Tag = "joined" });
        }
        internal static string Check()
        {
            var was = Config.Now.Places; var parts = Config.Now.Parts; var extra = Config.Now.Shell.Extra; try
            {
                Config.Now.Places = new PlaceSet(); Config.Now.Parts = new PartSet(); Config.Now.Shell.Extra = new List<string>(); var b = new ArrangeBoard(delegate { }); b.Measure(new Size(700, 400)); b.Arrange(new Rect(0, 0, 700, 250)); b.UpdateLayout(); Func<PlaceSet> now = () => Config.Now.Places; int all = PlaceSet.Left0.Length + PlaceSet.Right0.Length; b.Step("bell", -1); if (now().Right.IndexOf("bell") != PlaceSet.Right0.Length - 2) return "step"; for (int i = 0; i < 9; i++) if (now().Right.Contains("bell")) b.Step("bell", -1); if (!now().Left.Contains("bell")) return "over the middle";
                Chip x = b.chips.Find(y => y.Id == "weather"); Action<double, double> drag = (px, py) => { b.Begin(x, new Point(x.At.X + 5, x.At.Y + 20)); b.Move(new Point(px, py)); b.End(); }; drag(12, 20); if (now().Left[0] != "weather") return "drag to the front"; drag(b.w - 5, 20); if (now().Right.Last() != "weather") return "drag to the end";
                drag(300, 100); if (BarBits.On("weather")) return "drag down switches off"; drag(b.w - 5, 20); if (!BarBits.On("weather")) return "drag up adds"; b.Begin(x, new Point(x.At.X + 5, 20)); b.End(); if (BarBits.On("weather")) return "a click switches off"; b.Flip("weather"); if (BarBits.On("shot")) return "extras start off"; b.Flip("shot"); if (!BarBits.On("shot") || !Config.Now.Shell.Extra.Contains("shot")) return "add an extra";
                b.DockTo(1); if (now().Dock != 1) return "dock"; if (now().Left.Concat(now().Right).Distinct().Count() != all) return "a part is lost"; b.Reset(); if (!now().Plain || BarBits.On("shot")) return "reset"; var bad = new PlaceSet { Left = new List<string> { "bell", "bell", "x" }, Right = null, Dock = 7 }.Clean(); if (bad.Left.Count + bad.Right.Count != all || bad.Dock != 1) return "repair";
                var old = new PlaceSet { Left = new List<string> { "spaces", "title" }, Right = new List<string> { "weather", "layout", "tray", "sound", "network", "gear", "bell" } }.Clean(); return old.Right.IndexOf("battery") == old.Right.IndexOf("network") + 1 && old.Right.Last() == "bell" ? null : "a new part gets its usual place";
            }
            finally { Config.Now.Places = was; Config.Now.Parts = parts; Config.Now.Shell.Extra = extra; }
        }
    }
}

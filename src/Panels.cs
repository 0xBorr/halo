using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Halo
{
    public static class Panels
    {
        static void Then(Action a) { if (Flyout.Open != null) Flyout.Open.Shut(); a(); }
        static Border Item(string icon, string text, string hint, Action a)
        {
            var g = new DockPanel(); var pic = new Border { Width = 20, Child = Ui.I(icon, 14) }; DockPanel.SetDock(pic, System.Windows.Controls.Dock.Left); g.Children.Add(pic);
            if (hint != null) { var h = Ui.T(hint, 11.5, Ui.Dim, false).At(12, 0, 0, 0); DockPanel.SetDock(h, System.Windows.Controls.Dock.Right); g.Children.Add(h); }
            g.Children.Add(Ui.T(text, 13, null, false).At(12, 0, 0, 0)); var b = Ui.Button(g, () => Then(a), null); b.Padding = new Thickness(8, 0, 10, 0); b.Height = 32; return b;
        }
        static Border Rule() { return new Border { Height = 1, Background = Ui.Faint, Margin = new Thickness(8, 6, 8, 6) }; }
        // A quiet tile: icon above its name.
        static Border Tile(string icon, string text, Action a, string tip)
        {
            var t = Ui.T(text, 11.5, null, false).At(0, 7, 0, 0); t.HorizontalAlignment = HorizontalAlignment.Center; var bg = new SolidColorBrush(Color.FromArgb(18, 255, 255, 255)); Action<byte, int> to = (o, ms) => bg.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(Color.FromArgb(o, 255, 255, 255), Ui.Ms(ms)));
            var b = new Border { Child = Ui.Col(Ui.I(icon, 16), t), Background = bg, CornerRadius = new CornerRadius(10), Padding = new Thickness(0, 12, 0, 10), Margin = new Thickness(3, 0, 3, 0), ToolTip = tip };
            b.MouseEnter += delegate { to(44, 110); }; b.MouseLeave += delegate { to(18, 190); }; b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Then(a); }; return b;
        }
        // Name, value and a thin line that shows how much is in use.
        class Meter
        {
            readonly TextBlock text = Ui.T("", 13, null, true); readonly ScaleTransform size = new ScaleTransform(0, 1); public readonly FrameworkElement View;
            public Meter(string name)
            {
                var top = new DockPanel(); DockPanel.SetDock(text, System.Windows.Controls.Dock.Right); top.Children.Add(text); top.Children.Add(Ui.T(name, 12, Ui.Dim, false));
                var fill = new Border { Background = Ui.AccentB, CornerRadius = new CornerRadius(1.5), RenderTransform = size }; var line = new Grid { Height = 3, Margin = new Thickness(0, 8, 0, 0), ClipToBounds = true }; line.Children.Add(new Border { Background = Ui.Hover, CornerRadius = new CornerRadius(1.5) }); line.Children.Add(fill); View = Ui.Col(top, line);
            }
            public void Set(string s, double part, bool smooth) { if (text.Text != s) text.Text = s; part = Ui.Clamp(part, 0, 1); if (smooth && Config.Now.AnimationMs > 0) size.BeginAnimation(ScaleTransform.ScaleXProperty, Ui.Ease(part, 320)); else size.ScaleX = part; }
        }
        static string Uptime() { var t = TimeSpan.FromMilliseconds(System.Diagnostics.Stopwatch.GetTimestamp() * 1000.0 / System.Diagnostics.Stopwatch.Frequency); return t.TotalDays >= 1 ? (int)t.TotalDays + " d " + t.Hours + " h" : t.TotalHours >= 1 ? t.Hours + " h " + t.Minutes + " min" : t.Minutes + " min"; }

        public static void Home(Bar b)
        {
            if (!Flyout.Toggle("home")) return;
            var cpu = new Meter("Processor"); var ram = new Meter("Memory"); Action<bool> st = smooth => { int p; string r = Stats.Ram(out p); int q = Stats.Cpu(); cpu.Set(q + "%", q / 100.0, smooth); ram.Set(r, p / 100.0, smooth); }; st(false);
            var meters = new Grid(); meters.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); meters.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.35, GridUnitType.Star) }); cpu.View.Margin = new Thickness(0, 0, 10, 0); ram.View.Margin = new Thickness(10, 0, 0, 0); Grid.SetColumn(ram.View, 1); meters.Children.Add(cpu.View); meters.Children.Add(ram.View);
            var tm = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; tm.Tick += delegate { st(true); }; if (!App.Preview) tm.Start();
            var title = Ui.Col(Ui.T(PcTitle.Now, 16, null, true), Ui.T("On for " + Uptime(), 12, Ui.Dim, false).At(0, 1, 0, 0)); title.VerticalAlignment = VerticalAlignment.Center; var head = Ui.Row(new Logo(40), title.At(8, 0, 0, 0)).At(4, 0, 0, 12);
            var card = Ui.Card(meters); card.Padding = new Thickness(14, 11, 14, 14); card.Unloaded += delegate { tm.Stop(); };
            var power = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4, Margin = new Thickness(-3, 0, -3, 0) };
            power.Children.Add(Tile("\uE72E", "Lock", () => LockShow.Lock(), "Win+L")); power.Children.Add(Tile("\uE708", "Sleep", () => Farewell.Sleep(), null));
            power.Children.Add(Tile("\uE777", "Restart", () => Confirm(b, "Restart the PC?", "Restart", "/r /t 0"), null)); power.Children.Add(Tile("\uE7E8", "Shut down", () => Confirm(b, "Shut down the PC?", "Shut down", "/s /t 0"), null));
            var c = Ui.Col(head, card, Item("\uE8B7", "Files", null, () => Files.Open(null)), Rooms.On ? Item("\uE7C4", "Overview", "Win+W", () => Overview.Toggle()) : new Border(), Item("\uE92E", "Shortcuts", null, () => Help(b)), Item("\uE897", "Guide", null, () => Guide.Open()), Rule(),
                Item("\uE713", "Settings", null, () => SettingsHub.Open("")), Item("\uE9D9", "Task Manager", null, () => TaskHub.Open("")), Item("\uE946", "About this PC", null, AboutPc.Open), Rule(),
                Item("\uE711", "Quit Halo", "Taskbar returns", () => App.Quit()), power.At(-3, 10, -3, 0));
            new Flyout(b.M, "home", c, 330).Drop(b.M.Full.L + b.Px(8), b.Under, false);
        }

        internal static void Confirm(Bar b, string q, string yes, string args)
        {
            Func<string, bool, Action, Border> key = (s, main, a) =>
            {
                Color k = Ui.Accent; bool dark = 0.3 * k.R + 0.59 * k.G + 0.11 * k.B > 150; var t = Ui.T(s, 13, main && dark ? Ui.B(255, 24, 26, 32) : null, main); t.HorizontalAlignment = HorizontalAlignment.Center;
                var x = new Border { Child = t, Height = 34, CornerRadius = new CornerRadius(7), Background = main ? Ui.AccentB : Ui.Faint, Margin = new Thickness(main ? 4 : 0, 0, main ? 0 : 4, 0) }; x.MouseEnter += delegate { x.BeginAnimation(UIElement.OpacityProperty, Ui.Ease(0.85, 110)); }; x.MouseLeave += delegate { x.BeginAnimation(UIElement.OpacityProperty, Ui.Ease(1, 190)); };
                x.MouseLeftButtonUp += delegate(object s2, MouseButtonEventArgs e) { e.Handled = true; Then(a); }; return x;
            };
            var two = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new Thickness(0, 16, 0, 0) }; two.Children.Add(key("Cancel", false, () => { })); two.Children.Add(key(yes, true, () => Apps.Open("shutdown.exe", args)));
            new Flyout(b.M, "ask", Ui.Col(Ui.T(q, 15, null, true).At(4, 2, 4, 0), Ui.T("Save your work first: open apps are closed.", 12, Ui.Dim, false).At(4, 4, 4, 0), two), 310).Drop(b.M.Full.L + b.Px(8), b.Under, false);
        }

        // ---- shortcuts. Keys are split at the bar, everything else is plain text.
        internal static FrameworkElement Keys(string keys)
        {
            var r = Ui.Row(); r.HorizontalAlignment = HorizontalAlignment.Left;
            foreach (string k in keys.Split('|')) { bool glyph = k[0] >= '\uE000'; var t = glyph ? Ui.I(k, 10) : Ui.T(k, 11.5, null, true); t.HorizontalAlignment = HorizontalAlignment.Center; r.Children.Add(new Border { Child = t, MinWidth = 24, Height = 22, Padding = new Thickness(6, 0, 6, 1), Margin = new Thickness(0, 0, 4, 0), CornerRadius = new CornerRadius(6), Background = Ui.Faint, BorderBrush = Ui.Faint, BorderThickness = new Thickness(1) }); }
            return r;
        }
        static Border Group(string name, params string[] k)
        {
            var c = Ui.Col(Ui.T(name, 12, Ui.Dim, true).At(0, 0, 0, 8)); for (int i = 0; i < k.Length; i += 2) { var d = new DockPanel { Height = 30 }; var key = Keys(k[i]); DockPanel.SetDock(key, System.Windows.Controls.Dock.Right); key.Margin = new Thickness(8, 0, -4, 0); d.Children.Add(key); d.Children.Add(Ui.T(k[i + 1], 13, null, false)); c.Children.Add(d); }
            var x = Ui.Card(c); x.Padding = new Thickness(14, 12, 14, 8); return x;
        }
        public static void Help(Bar b)
        {
            if (!Flyout.Toggle("help")) return; const string L = "\uE76B", R = "\uE76C";
            var one = Ui.Col(!Rooms.On ? new Border() : Group("Workspaces", "Win|1 - 9", "Go to workspace", "Win|Shift|1 - 9", "Send window there", "Win|Ctrl|" + L + "|" + R, "Previous or next", "Win|W", "Overview"),
                Group("Halo", "Win", "Start and search", "Win|E", "Files", "Win|I", "Settings", "Win|R", "Run", "Win|A", "Quick tools", "Win|N", "Notifications", "Win|X", "Power menu", "Win|Shift|S", "Screenshot", "Ctrl|Shift|Esc", "Task Manager", "Win|Enter", "Terminal", "Win|J", Config.Now.Tiling ? "Change layout" : "Place window")).At(0, 0, 4, 0);
            var two = Ui.Col(Group("Windows", "Alt|Tab", "Switch, close, search", "Win|Arrows", Config.Now.Tiling ? "Focus the next one" : "Put on a side", "Win|Shift|Arrows", Config.Now.Tiling ? "Swap places" : "To the other monitor", "Win|Shift|T", Config.Now.Tiling ? "Tiling off" : "Tiling on", "Win|F", "Maximise", "Win|Q", "Close"),
                Group("Mouse", "Win|Drag", "Move, right button resizes", Config.Now.Tiling ? "Drop in middle" : "Drag to the top", Config.Now.Tiling ? "Swap two windows" : "Choose a place", Config.Now.Tiling ? "Drop at edge" : "Drag to a side", Config.Now.Tiling ? "Place on that side" : "Half, or a corner")).At(4, 0, 0, 0);
            var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition()); Grid.SetColumn(two, 1); g.Children.Add(one); g.Children.Add(two);
            new Flyout(b.M, "help", Ui.Col(Ui.T("Shortcuts", 16, null, true).At(4, 2, 0, 12), g.At(0, 0, 0, -8)), 680).Drop((b.M.Full.L + b.M.Full.R) / 2, b.Under, true);
        }

        // ---- calendar: the player (when music is on), the month, the weather
        // One slim line, right under the music. Also when there is nothing to show yet: then it says why.
        static FrameworkElement Sky()
        {
            Border c; if (!Parts.On("sky") || Config.Now.City == "" || Weather.Text == "")
            {
                bool off = !Parts.On("sky"), city = Config.Now.City == ""; var t = Ui.T(off ? "The weather is off" : city ? "Which city should the weather be for?" : "Looking up the weather\u2026", 12.5, Ui.Dim, false); t.VerticalAlignment = VerticalAlignment.Center; var row = new DockPanel(); if (off || city) { var go = Ui.Button(Ui.T(off ? "Turn on" : "Choose", 12.5, null, true), delegate { if (off) { Parts.Set("sky", true); return; } Bar b = App.BarHere(); if (Flyout.Open != null) Flyout.Open.Shut(); CityAsk.Open(b, b.Middle); }, null); go.Padding = new Thickness(10, 4, 10, 5); DockPanel.SetDock(go, System.Windows.Controls.Dock.Right); row.Children.Add(go); } row.Children.Add(t);
                c = Ui.Card(row); c.Margin = new Thickness(0, 0, 0, 10); c.Padding = new Thickness(14, 5, 6, 6); return c;
            }
            int cut = Weather.Text.IndexOf(' '); string deg = cut < 0 ? Weather.Text : Weather.Text.Substring(0, cut), what = cut < 0 ? "" : Weather.Text.Substring(cut + 1); var words = Ui.Col(Ui.T(what, 12.5, null, true), Ui.T(Weather.Detail, 11.5, Ui.Dim, false)); words.VerticalAlignment = VerticalAlignment.Center;
            var d = new DockPanel(); var g = new Glyph(Glyph.Sky(), 22); DockPanel.SetDock(g, System.Windows.Controls.Dock.Left); d.Children.Add(g); var n = Ui.T(deg, 18, null, true).At(10, 0, 12, 1); DockPanel.SetDock(n, System.Windows.Controls.Dock.Left); d.Children.Add(n); d.Children.Add(words); c = Ui.Card(d); c.Margin = new Thickness(0, 0, 0, 10); c.Padding = new Thickness(14, 7, 14, 8); return c;
        }
        static FrameworkElement Beside(FrameworkElement a, FrameworkElement b) { var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(294) }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(294) }); Grid.SetColumn(b, 2); a.VerticalAlignment = b.VerticalAlignment = VerticalAlignment.Top; g.Children.Add(a); g.Children.Add(b); return g; }
        public static void Calendar(Bar b)
        {
            if (!Flyout.Toggle("calendar")) return; var month = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1); Flyout f = null; var view = new DayView();
            var song = new Border(); var sky = new Border(); var name = Ui.T("", 15, null, true); var days = new Border { ClipToBounds = true };
            Action<int> show = by =>
            {
                month = month.AddMonths(by); name.Text = month.ToString("MMMM yyyy"); var g = view.Month(month); days.Child = g; if (by == 0 || Config.Now.AnimationMs == 0) return;
                var t = new TranslateTransform(); g.RenderTransform = t; Ui.Fade(g, 0, 1, 0, 200); t.BeginAnimation(TranslateTransform.XProperty, Ui.From(by > 0 ? 18 : -18, 0, 0, 280));
            }; show(0);
            Action today = delegate { var n = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1); int by = (n.Year - month.Year) * 12 + n.Month - month.Month; if (by != 0) show(by); }; view.Redraw = () => show(0); view.Show();
            var left = Ui.Button(Ui.I("\uE76B", 11), () => show(-1), "Previous month"); var right = Ui.Button(Ui.I("\uE76C", 11), () => show(1), "Next month"); var plus = Ui.Button(Ui.I("\uE710", 11), () => view.Add(), "Add a date to the chosen day"); foreach (Border x in new[] { left, right, plus }) { x.Width = x.Height = 30; x.Padding = new Thickness(0); }
            var nav = Ui.Row(plus, left, right); DockPanel.SetDock(nav, System.Windows.Controls.Dock.Right); var title = Ui.Button(name, today, "Back to today"); title.HorizontalAlignment = HorizontalAlignment.Left; title.Margin = new Thickness(-4, 0, 0, 0);
            var head = new DockPanel { Margin = new Thickness(4, 0, 0, 6) }; head.Children.Add(nav); head.Children.Add(title); var cal = Ui.Col(head, days); cal.Background = Ui.Clear; cal.MouseWheel += delegate(object s, MouseWheelEventArgs e) { e.Handled = true; show(e.Delta > 0 ? -1 : 1); };
            Action music = delegate   // the card follows the song by itself; here it only comes and goes. A longer title or an album can change its height, hence the refit.
            {
                if (!Parts.On("card") || Media.Now != null && song.Child != null) return; var mc = MusicCard.Make(); if (mc != null || song.Child != null) song.Child = mc;
            }; music();
            Action wx = delegate { sky.Child = Sky(); }; wx();
            // With music on, the month stands beside it instead of below it. Never higher than half the screen when that can be: music and weather stay, your dates scroll when they have to. On a low screen the whole month still fits when there is room for it.
            bool wide = song.Child != null; var roll = new SetScroll(wide ? Ui.Col(view.List) : Ui.Col(cal, view.List)); Action size = delegate { double room = b.Room / b.M.Scale - 34, most = Math.Min(room, Math.Max(430, b.M.Full.H / b.M.Scale * 0.5) - 26), used = 0; foreach (Border x in new[] { song, sky }) { x.Measure(new Size(294, 2000)); used += x.DesiredSize.Height; } roll.MaxHeight = wide ? Math.Max(90, most - used) : Math.Max(180, Math.Max(most - used, Math.Min(262, room - used))); }; size();
            song.SizeChanged += delegate { if (f != null) f.Dispatcher.BeginInvoke(new Action(view.Fit)); }; f = new Flyout(b.M, "calendar", wide ? Beside(Ui.Col(song, sky, roll), cal) : Ui.Col(song, sky, roll), wide ? 642 : 320); view.Fit = delegate { size(); f.Refit(); }; Action media = delegate { music(); f.Dispatcher.BeginInvoke(new Action(view.Fit)); }, air = delegate { wx(); view.Fit(); };
            Action dates = delegate { show(0); if (!view.Typing) view.Show(); }; if (!App.Preview) { Media.Changed += media; Weather.Changed += air; Dates.Changed += dates; f.Closed += delegate { Media.Changed -= media; Weather.Changed -= air; Dates.Changed -= dates; }; }
            f.Drop(b.Middle, b.Under, true);
        }

        public static void Settings(Bar b) { SettingsHub.Open("halo"); }

        // ---- right-click on a dock icon
        internal static List<MenuEntry> DockEntries(Dock d, DockItem i)
        {
            var l = new List<MenuEntry>(); var wins = i.Wins.ToList();
            foreach (Win w in wins.Take(8)) { Win x = w; string t = w.Title; if (t == "") t = i.Name; if (t.Length > 42) t = t.Substring(0, 41) + "\u2026"; l.Add(new MenuEntry("\uE737", t, null, () => Dock.Go(x)) { Checked = w.H == App.Tiler.Active }); }
            if (wins.Count > 0) l.Add(MenuEntry.Rule);
            bool explorer = i.Key == "explorer" || i.Pin != null && string.Equals(i.Pin.Match, "explorer", StringComparison.OrdinalIgnoreCase) || wins.Exists(w => w.Exe == "explorer");
            if (explorer) l.Add(new MenuEntry("\uE8B7", "Open Halo Files", null, () => Files.Open(null)));
            l.Add(new MenuEntry("\uE710", wins.Count > 0 ? "New window" : "Open", null, () => d.Launch(i)));
            if (i.Pin != null) { Pin p = i.Pin; l.Add(new MenuEntry("\uE77A", "Remove from dock", null, () => { Config.Now.Pins.Remove(p); Config.Save(); App.Tiler.Soon(); })); }
            else l.Add(new MenuEntry("\uE718", "Keep in dock", null, () => { Config.Now.Pins.Add(new Pin { Name = i.Name, Target = string.IsNullOrEmpty(i.Id) ? i.Path : "shell:AppsFolder\\" + i.Id, Match = string.IsNullOrEmpty(i.Id) ? System.IO.Path.GetFileNameWithoutExtension(i.Path) : i.Id }); Config.Save(); App.Tiler.Soon(); }));
            if (wins.Count > 0) { l.Add(MenuEntry.Rule); l.Add(new MenuEntry("\uE711", wins.Count > 1 ? "Close all" : "Close", null, () => { foreach (Win w in wins) Closer.Close(w); }) { Danger = wins.Count > 1 }); if (Closer.Mine(wins[0].Exe) && !Tiler.Own.Contains(wins[0].H)) l.Add(new MenuEntry("\uE7E8", "Quit completely", null, () => Closer.Quit(wins)) { Danger = true }); }
            return l;
        }
        public static void DockMenu(Dock d, DockItem i)
        {
            POINT p; N.GetCursorPos(out p); if (i.Launcher) { BarPanel.Toggle(App.BarHere(), p.X, d.Upright || Bar.Low ? 0 : d.Zone.T); return; } if (Flyout.Open != null) Flyout.Open.Shut(); HaloMenu.Show(d.Upright ? d.Zone.R + d.Px(8) : p.X, d.Upright ? p.Y : d.Zone.T - d.Px(8), DockEntries(d, i)); d.Menu = true;
        }
    }

    // Mission Control: live previews of every workspace on this monitor. It opens by stepping back from the current workspace and closes by stepping into the chosen one.
    // Only the previews and one transform move; no window changes its size.
    public class Overview : Window
    {
        [DllImport("dwmapi.dll")] static extern int DwmQueryThumbnailSourceSize(IntPtr id, out SIZE s); [StructLayout(LayoutKind.Sequential)] struct SIZE { public int W, H; }
        struct Pic { public IntPtr Id; public double L, T, R, B; public RECT Src; }
        class Cell { public Border Box; public double X, Y; }

        internal static bool IsOpen { get { return open != null; } } static Overview open; readonly Mon m; readonly List<Pic> pics = new List<Pic>(); readonly List<Cell> cells = new List<Cell>(); readonly List<TextBlock> labels = new List<TextBlock>(); readonly ScaleTransform zoom = new ScaleTransform(1, 1); IntPtr h; bool shut, moving; double sc, cw, ch, from, to, ms; long start; int focus = -1;
        public static void Toggle() { if (!Rooms.On) return; if (open != null) { open.Leave(0); return; } if (Flyout.Open != null) Flyout.Open.Shut(); open = new Overview(App.Tiler.ActiveMon()); open.Go(); }
        // Draws it to a picture, with plain tiles in the place of the live previews.
        public static void Shoot(Mon mon, string name, double at) { var o = new Overview(mon); var c = o.Build(true); o.focus = App.Tiler.Current(mon) - 1; o.Put(at); App.Shoot(c, mon.Full.W / mon.Scale, mon.Full.H / mon.Scale, name); }
        Overview(Mon mon)
        {
            m = mon; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; Background = Brushes.Transparent; Title = "Halo"; FontFamily = Ui.Font; Left = -9000; Top = -9000; UseLayoutRounding = false; Deactivated += delegate { Leave(0); };
            KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape) Leave(0); else if (e.Key >= Key.D1 && e.Key <= Key.D9 && e.Key - Key.D0 <= Rooms.Count) Pick(e.Key - Key.D0, null); };
        }
        void Pick(int n, Win w)
        {
            if (shut) return; Tiler t = App.Tiler; if (w == null) { Leave(n); t.Go(m, n, true); return; }
            Leave(n); if (n != t.Current(m)) t.Go(m, n, false); N.Focus(w.H);
        }
        void Leave(int n)   // n = the workspace to step into, 0 = the current one
        {
            if (shut) return; shut = true; if (open == this) open = null; if (Content is Canvas) ((Canvas)Content).IsHitTestVisible = false; focus = (n == 0 ? App.Tiler.Current(m) : n) - 1;
            if (Config.Now.AnimationMs == 0 || App.Leaving || cells.Count <= focus || h == IntPtr.Zero) { End(); return; } Run(0, 220);
        }
        void End() { Halt(); foreach (Pic p in pics) N.DwmUnregisterThumbnail(p.Id); pics.Clear(); try { Close(); } catch (InvalidOperationException) { } }
        protected override void OnClosed(EventArgs e) { Halt(); shut = true; if (open == this) open = null; foreach (Pic p in pics) N.DwmUnregisterThumbnail(p.Id); pics.Clear(); base.OnClosed(e); }

        static string Apps(IEnumerable<Win> l) { string s = string.Join(", ", l.Select(w => Bar.Name(w)).Distinct().Take(3)); return s == "" ? "Empty" : s; }
        Canvas Build(bool fake)
        {
            double k = m.Scale; int count = Rooms.Count, cols = m.Full.W >= m.Full.H ? (count <= 4 ? 2 : 3) : (count <= 3 ? 1 : 2), rws = (count + cols - 1) / cols; double gapX = 32 * k, gapY = 60 * k, tw = m.Full.W - 160 * k, th = m.Full.H - 200 * k;
            sc = Math.Min((tw - gapX * (cols - 1)) / cols / m.Full.W, (th - gapY * (rws - 1)) / rws / m.Full.H); cw = m.Full.W * sc; ch = m.Full.H * sc; double oy = (m.Full.H - rws * ch - (rws - 1) * gapY) / 2 + 12 * k;
            var order = new Dictionary<IntPtr, int>(); N.EnumWindows(delegate(IntPtr a, IntPtr b2) { order[a] = order.Count; return true; }, IntPtr.Zero); Func<Win, int> depth = w => { int o; return order.TryGetValue(w.H, out o) ? -o : 0; };   // the window at the back first, so that previews overlap as the windows do
            var c = new Canvas { Background = Ui.Clear }; c.MouseLeftButtonUp += delegate { Leave(0); }; var all = new Canvas { RenderTransform = zoom }; c.Children.Add(all); Tiler t = App.Tiler; int cur = t.Current(m);
            for (int i = 0; i < count; i++)
            {
                int n = i + 1, row = i / cols, inRow = Math.Min(cols, count - row * cols); double x = (m.Full.W - inRow * cw - (inRow - 1) * gapX) / 2 + i % cols * (cw + gapX), y = oy + row * (ch + gapY); bool here = n == cur; var wins = t.Wins.Where(z => z.Mon == m.Handle && z.Space == n && !z.Min).OrderBy(depth).ToList();
                // the frame lies around the picture, so the previews fill it edge to edge
                double f = here ? 2 : 1; var cell = new Border { Width = cw / k + 2 * f, Height = ch / k + 2 * f, CornerRadius = new CornerRadius(4), Background = Ui.Faint, BorderThickness = new Thickness(f), BorderBrush = here ? Ui.AccentB : Ui.Line }; Canvas.SetLeft(cell, x / k - f); Canvas.SetTop(cell, y / k - f); all.Children.Add(cell);
                cell.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Pick(n, null); }; cells.Add(new Cell { Box = cell, X = x, Y = y });
                var lab = Ui.T("", 13, null, true); lab.Inlines.Add(new System.Windows.Documents.Run(n.ToString())); lab.Inlines.Add(new System.Windows.Documents.Run("   " + Apps(wins)) { Foreground = Ui.Dim, FontWeight = FontWeights.Normal, FontSize = 12.5 }); lab.MaxWidth = cw / k - 8; Canvas.SetLeft(lab, x / k + 2); Canvas.SetTop(lab, y / k - 27); all.Children.Add(lab); labels.Add(lab);
                cell.MouseEnter += delegate { if (!here) cell.BorderBrush = Ui.White; }; cell.MouseLeave += delegate { if (!here) cell.BorderBrush = Ui.Line; };
                foreach (Win w in wins)
                {
                    RECT r = N.Rect(w.H); if (w.Parked) { int dy = r.T - w.ParkedFrom.T; r = new RECT(r.L, r.T - dy, r.R, r.B - dy); } if (r.W < 8 || r.H < 8) continue;
                    var seen = new RECT(r.L + w.PadL, r.T + w.PadT, r.R - w.PadR, r.B - w.PadB); var v = new RECT(Math.Max(seen.L, m.Full.L), Math.Max(seen.T, m.Full.T), Math.Min(seen.R, m.Full.R), Math.Min(seen.B, m.Full.B)); if (v.W < 8 || v.H < 8) continue;   // without the invisible border, and only what is on this monitor
                    double L = x + (v.L - m.Full.L) * sc + 1, T = y + (v.T - m.Full.T) * sc + 1, R = x + (v.R - m.Full.L) * sc - 1, B = y + (v.B - m.Full.T) * sc - 1; if (R - L < 4 || B - T < 4) continue;
                    if (fake) { var q = new Border { Width = (R - L) / k, Height = (B - T) / k, Background = Ui.B(70, 210, 220, 245), CornerRadius = new CornerRadius(2), Child = new Image { Width = 36, Height = 36, Source = Icons.Pixels(w.Aumid, w.Path, "", Bar.Name(w), 72) } }; Canvas.SetLeft(q, L / k); Canvas.SetTop(q, T / k); all.Children.Add(q); continue; }
                    IntPtr id; if (N.DwmRegisterThumbnail(h, w.H, out id) != 0) continue; SIZE z; var p = new Pic { Id = id, L = L, T = T, R = R, B = B };
                    if (DwmQueryThumbnailSourceSize(id, out z) == 0 && z.W > 0 && z.H > 0)
                    {
                        bool padded = Math.Abs(z.W - r.W) <= 1 && Math.Abs(z.H - r.H) <= 1; int bx = padded ? r.L : seen.L, by = padded ? r.T : seen.T, bw = padded ? r.W : seen.W, bh = padded ? r.H : seen.H; double fx = (double)z.W / bw, fy = (double)z.H / bh;
                        p.Src = new RECT((int)((v.L - bx) * fx), (int)((v.T - by) * fy), (int)((v.R - bx) * fx), (int)((v.B - by) * fy));
                    }
                    pics.Add(p); Win wn = w; var hit = new Border { Width = (R - L) / k, Height = (B - T) / k, Background = Ui.Clear }; hit.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Pick(n, wn); }; Canvas.SetLeft(hit, L / k); Canvas.SetTop(hit, T / k); all.Children.Add(hit);
                }
            }
            return c;
        }
        void Go()
        {
            h = new WindowInteropHelper(this).EnsureHandle(); N.ToolStyle(h, false, false); HwndSource.FromHwnd(h).CompositionTarget.BackgroundColor = Colors.Transparent; N.Attr(h, 33, 1); N.Glass(h, 0xB0140F0C);
            Content = Build(false); focus = App.Tiler.Current(m) - 1; bool still = Config.Now.AnimationMs == 0 || focus >= cells.Count; Put(still ? 1 : 0);
            Show(); N.SetWindowPos(h, new IntPtr(-1), m.Full.L, m.Full.T, m.Full.W, m.Full.H, 0); N.Focus(h); Activate(); if (!still && !shut) Run(1, 320);
        }

        // ---- motion. at = 1: everything in its place; at = 0: the focused workspace fills the screen, exactly where its windows are.
        double at;
        void Put(double v)
        {
            at = v; double z = Math.Pow(1 / sc, 1 - v), k = m.Scale, px = 0, py = 0; if (focus >= 0 && focus < cells.Count) { px = cells[focus].X / (1 - sc); py = cells[focus].Y / (1 - sc); }   // the one point that stays put
            zoom.CenterX = px / k; zoom.CenterY = py / k; zoom.ScaleX = zoom.ScaleY = z; double soft = Ui.Clamp(v * 1.6 - 0.6, 0, 1); foreach (TextBlock l in labels) l.Opacity = soft;
            foreach (Pic p in pics) { var d = new N.THUMB { Flags = 1 | 4 | 8 | (p.Src.W > 0 && p.Src.H > 0 ? 2 : 0), Dst = new RECT(To(p.L, px, z), To(p.T, py, z), To(p.R, px, z), To(p.B, py, z)), Src = p.Src, Opacity = 255, Visible = 1 }; N.DwmUpdateThumbnailProperties(p.Id, ref d); }
        }
        static int To(double v, double c, double z) { return (int)Math.Round(c + (v - c) * z); }
        void Run(double goal, int time) { from = at; to = goal; ms = time * Ui.Clamp(Config.Now.AnimationMs / 190.0, 0.4, 2); start = System.Diagnostics.Stopwatch.GetTimestamp(); if (!moving) { moving = true; Pulse.Tick += Frame; } }
        void Halt() { if (moving) { moving = false; Pulse.Tick -= Frame; } }
        void Frame(object s, EventArgs e)
        {
            try
            {
                double t = (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency / ms; if (t < 1) { Put(from + (to - from) * (1 - Math.Pow(1 - t, 4))); return; }
                Halt(); Put(to); if (shut) End();
            }
            catch (Exception x) { Halt(); Log.Write("overview: " + x.Message); shut = true; End(); }
        }
    }
}

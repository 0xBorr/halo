using System; using System.Collections.Generic; using System.Linq; using System.Windows; using System.Windows.Controls; using System.Windows.Input; using System.Windows.Media; using System.Windows.Media.Animation; using System.Windows.Shapes; using System.Windows.Threading; using Edge = System.Windows.Controls.Dock;
namespace Halo
{
    // One thing to try. Done: has it happened? Help: Halo does it for you.
    class TourStep { public string Id, Title, Text, Keys, How = "tap", Mouse, Part, Well; public Func<bool> Done, When; public Action Help; public Func<Point?> Spot; public bool Middle; }

    // The guide that you play: it shows which key or button to press, notices when you did it, and goes on by itself.
    class TourView : Border
    {
        public const double Wide = 440, High = 404, Room = Wide - 48, Stage = 152;
        static Action With(Action<Bar> a) { return () => { Bar b = App.BarHere(); if (b != null) a(b); }; }
        static bool Panel(string kind) { return Flyout.Open != null && Flyout.Open.Kind == kind; }
        static readonly TourStep[] all = {
            new TourStep { Id = "hello", Title = "Hi{0}, this is Halo", Text = "Learn it by doing. I show you what to press, you try it, and we go on by ourselves. It takes about two minutes.", Middle = true },
            new TourStep { Id = "search", Part = "search", Title = "Press the Windows key", Text = "One tap opens the search. Everything on this PC starts here.", Keys = "Win", Done = () => StartMenu.IsOpen, Help = () => { if (!StartMenu.IsOpen) StartMenu.Toggle(App.Tiler.Mons[0]); }, Well = "That is the search" },
            new TourStep { Id = "type", Part = "search", Title = "Now just type", Text = "Try \u201Ccalc\u201D, or the name of a game. Apps, settings, sums and the web, in English or Dutch. Closed it? Press the Windows key again.", Keys = "C|A|L", How = "type", Done = () => StartMenu.IsOpen && StartMenu.Query.Trim().Length > 1, Help = () => { if (!StartMenu.IsOpen) StartMenu.Toggle(App.Tiler.Mons[0]); StartMenu.Say("calc"); }, Well = "Enter would open the first one" },
            new TourStep { Id = "esc", Part = "search", Title = "Esc closes it again", Text = "This works for every panel in Halo. The first press clears what you typed, the next one closes the search.", Keys = "Esc", Done = () => !StartMenu.IsOpen, Help = () => { if (StartMenu.IsOpen) StartMenu.Toggle(App.Tiler.Mons[0]); }, Well = "Gone" },
            new TourStep { Id = "dock", Part = "dock", Title = "Go to the bottom edge", Text = "Your apps are there, in the dock. Rest on an icon to see its windows; drag icons to change their order.", Mouse = "dock", Done = () => Dock.Under() || helped, Help = () => { Dock.Hold(App.Tiler.Mons[0].Handle, TourView.Stay + 400); helped = true; }, Spot = () => { RECT f = App.Tiler.Mons[0].Full; double k = App.Tiler.Mons[0].Scale; return AtLeft ? new Point(f.L + 14 * k, (f.T + f.B) / 2.0) : new Point((f.L + f.R) / 2.0, f.B - 14 * k); }, Well = "There is the dock" },
            new TourStep { Id = "clock", Part = "bar", Title = "Click the clock", Text = "The month, the weather and your music are behind it. The other things in the bar open in the same way.", Mouse = "clock", Done = () => Panel("calendar"), Help = With(b => { if (!Panel("calendar")) Panels.Calendar(b); }), Spot = () => { Bar b = App.BarHere(); return b == null ? null : b.ClockAt(); }, Well = "Your day in one place" },
            new TourStep { Id = "quick", Title = "Quick tools: Win + A", Text = "Hold the Windows key and tap A. Handy things that you need for a moment.", Keys = "Win|A", Done = () => Panel("quick"), Help = () => { if (!Panel("quick")) Takeover.Do("quick"); }, Well = "Quick tools" },
            new TourStep { Id = "notify", Part = "bell", Title = "Missed something? Win + N", Text = "Notifications wait here. Click one to go to the app it came from.", Keys = "Win|N", Done = () => Panel("notify"), Help = With(b => { if (!Panel("notify")) NotifyCenter.Toggle(b); }), Well = "Nothing gets lost" },
            new TourStep { Id = "drag", When = () => Config.Now.Snap && !Config.Now.Tiling, Title = "Give a window a place", Text = "Drag any window to the top, and drop it on a place in the small board. To a side works too. You can see through it while you hold it. No window open? Use the arrow.", Mouse = "drag", Done = () => Mover.Shows, Well = "Drop it wherever you like" },
            new TourStep { Id = "switch", Part = "switcher", Title = "Switch windows: Alt + Tab", Text = "Hold Alt and tap Tab to go through your windows. Let go on the one you want. This works in games too.", Keys = "Alt|Tab", Done = () => Switcher.Times != switched, Well = "Quick as that" },
            new TourStep { Id = "tile", When = () => Config.Now.Tiling, Title = "Windows find their own place", Text = "In this style they lie next to each other by themselves. Win + the arrow keys go to the next one; add Shift and the window moves along.", Keys = "Win|Arrows" },
            new TourStep { Id = "over", When = () => Rooms.On && Parts.On("winkeys"), Title = "See everything: Win + Tab", Text = "All your workspaces side by side. Each one is a desktop of its own. Win + 1 to 9 goes straight to one.", Keys = "Win|Tab", Done = () => Overview.IsOpen, Help = () => { if (!Overview.IsOpen) Overview.Toggle(); }, Well = "Room for everything" },
            new TourStep { Id = "set", Title = "Change anything: Win + I", Text = "Open the settings and just start typing what you want to change. The closest match stands on top.", Keys = "Win|I", Done = () => SettingsHub.IsOpen, Help = () => { if (!SettingsHub.IsOpen) SettingsHub.Open(""); } },
            new TourStep { Id = "done", Title = "You know your way", Text = "Forgot something? Win + F1 opens the full guide, with every shortcut.", Middle = true } };
        internal static bool AtLeft { get { return Config.Now.Shell.DockForm == "left"; } } static bool InBar { get { return Config.Now.Shell.DockForm == "bar"; } }
        // The words that depend on where things stand in your style.
        internal static string Head(TourStep s) { return s.Id != "dock" ? s.Title : AtLeft ? "Go to the left edge" : InBar ? "Your apps are in the taskbar" : s.Title; }
        internal static string Words(TourStep s) { return s.Id == "dock" && InBar ? "Go to the bottom of the screen. Rest on an icon to see its windows; drag icons to change their order." : s.Text; }
        // The small film shows a dock at the bottom and a clock at the top in the middle. Where that is not so, the light on the screen itself shows the place.
        static bool Film(TourStep s) { return s.Id == "dock" ? !AtLeft : s.Id != "clock" || !Config.Now.Shell.BarLow && Feel.Clock != "end"; }
        static int switched; static bool helped;
        public static TourStep[] Steps { get { return all.Where(s => (s.Part == null || Parts.On(s.Part)) && (s.When == null || s.When())).ToArray(); } }

        public readonly TourStep[] Now = Steps; public int At = -1; public bool Won; public Action OnClose = delegate { }, OnStep = delegate { }; public KeyBoard Board; DateTime since;
        readonly PartRing ring = new PartRing(24); readonly TextBlock where = Ui.T("", 12, Ui.Dim, false), title = Ui.T("", 21, null, true), text = SetPaint.Wrap("", 13.5, Ui.B(205, 255, 255, 255), false); readonly Grid stage = new Grid { Height = Stage }; readonly StackPanel words; readonly Border left = new Border { HorizontalAlignment = HorizontalAlignment.Left }, right = new Border { HorizontalAlignment = HorizontalAlignment.Right }, turns = new Border(); readonly Border line; readonly ScaleTransform run = new ScaleTransform(0, 1);
        public TourView()
        {
            SetPaint.Glide(); Width = Wide; Height = High; Padding = new Thickness(24, 18, 24, 18); Background = Ui.Clear; System.Windows.Documents.TextElement.SetForeground(this, Ui.White); System.Windows.Documents.TextElement.SetFontFamily(this, Ui.Font); title.FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI");
            var top = new DockPanel { Height = 30, Margin = new Thickness(0, 0, -8, 14) }; var shut = SetTap.Glyph("\uE8BB", "Stop the tour", () => OnClose(), 10); foreach (FrameworkElement e in new FrameworkElement[] { shut, turns }) { DockPanel.SetDock(e, Edge.Right); top.Children.Add(e); } top.Children.Add(Ui.Row(ring, where.At(10, 0, 0, 0)));
            text.MinHeight = 74; words = Ui.Col(title, text.At(0, 7, 0, 0)); words.Margin = new Thickness(0, 18, 0, 0); line = new Border { Height = 2, CornerRadius = new CornerRadius(1), Background = SetPaint.Accent, RenderTransform = run, Opacity = 0, Margin = new Thickness(0, 0, 0, 12) };
            var foot = new Grid { Height = 34 }; foot.Children.Add(left); foot.Children.Add(right); var d = new DockPanel(); DockPanel.SetDock(top, Edge.Top); DockPanel.SetDock(stage, Edge.Top); DockPanel.SetDock(foot, Edge.Bottom); DockPanel.SetDock(line, Edge.Bottom); d.Children.Add(top); d.Children.Add(stage); d.Children.Add(foot); d.Children.Add(line); d.Children.Add(words); Child = d; Show(0);
        }
        static UIElement Mid(FrameworkElement e) { e.HorizontalAlignment = HorizontalAlignment.Center; e.VerticalAlignment = VerticalAlignment.Center; return e; }
        public TourStep Step { get { return Now[At]; } }
        public void Show(int n)
        {
            n = Math.Max(0, Math.Min(Now.Length - 1, n)); if (n == At) return; int from = At; At = n; Won = false; since = DateTime.Now; TourStep s = Now[n]; switched = Switcher.Times; helped = false; string who = Welcome.Name(); title.Text = string.Format(Head(s), string.IsNullOrEmpty(who) ? "" : " " + who); text.Text = Words(s); where.Text = n == 0 ? "Guide" : n == Now.Length - 1 ? "All done" : "Step " + n + " of " + (Now.Length - 2);
            SetMo.To(ring, PartRing.PartProperty, n / (double)(Now.Length - 1), 700, false); line.Opacity = 0; run.BeginAnimation(ScaleTransform.ScaleXProperty, null); run.ScaleX = 0; stage.Children.Clear(); Board = null; UIElement e;
            if (s.Keys != null) { Board = new KeyBoard(Room); Board.Show(s.Keys, s.How); e = Mid(Board); } else if (s.Mouse != null) e = Film(s) ? Mid(new MouseShow(s.Mouse, Room, Stage)) : Hello(); else e = s.Id == "hello" ? Hello() : End(); stage.Children.Add(e);
            bool last = n == Now.Length - 1; turns.Child = n == 0 || last ? null : Ui.Row(SetTap.Glyph("\uE76B", "Back", () => Show(At - 1), 11), SetTap.Glyph("\uE76C", "Next", Next, 11)); left.Child = n == 0 ? SetTap.Button("Not now", () => OnClose(), 0) : last ? SetTap.Button("Open the full guide", () => { OnClose(); Guide.Open(); }, 0) : SetTap.Button("Stop the tour", () => OnClose(), 0);
            right.Child = s.Help != null ? SetTap.Button("Do it for me", () => Assist(), 0) : SetTap.Button(n == 0 ? "Let\u2019s go" : last ? "Start using Halo" : s.Done != null ? "Skip this one" : "Next", Next, s.Done == null ? 1 : 0);
            if (n == 0) KeySound.Ui("open"); OnStep(); if (SetMo.Off || from < 0) return; double way = n > from ? 30 : -30; foreach (FrameworkElement x in new FrameworkElement[] { stage, words }) { var m = new TranslateTransform(); x.RenderTransform = m; Ui.Fade(x, 0, 1, x == words ? 60 : 0, 260); m.BeginAnimation(TranslateTransform.XProperty, Ui.From(way, 0, x == words ? 60 : 0, 460)); }
        }
        void Assist() { Action a = Step.Help; if (a == null || Won) return; try { a(); } catch (Exception e) { Log.Write("tour, " + Step.Id + ": " + e.Message); } }
        public void Next() { if (At == Now.Length - 1) OnClose(); else Show(At + 1); }

        // Several times a second: has it happened? Then the tick, a moment to look, and on.
        public void Look(Func<int, bool> held)
        {
            if (Board != null) foreach (string k in Board.Lit) { int c = KeyBoard.Code(k); Board.Press(k, Won || c != 0 && held(c)); } TourStep s = Step; if (Won || s.Done == null || (DateTime.Now - since).TotalMilliseconds < 380) return; bool ok; try { ok = s.Done(); } catch (Exception e) { Log.Write("tour, " + s.Id + ": " + e.Message); return; } if (ok) Win();
        }
        public const int Stay = 2100;
        internal void Win()
        {
            if (Won) return; Won = true; int me = At; KeySound.Ui("place"); TourStep s = Step; right.Child = SetTap.Button("Next", Next, 1); var good = new RingTick(92); foreach (UIElement e in stage.Children) { if (SetMo.Off) e.Opacity = 0.12; else { var a = new DoubleAnimation(0.12, Ui.Ms(260)); e.BeginAnimation(OpacityProperty, a); } } stage.Children.Add(good); title.Text = s.Well ?? "Well done"; if (!SetMo.Off) Ui.Fade(title, 0, 1, 0, 260); line.Opacity = 1; if (App.Preview) { run.ScaleX = 0.6; return; }
            run.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0, 1, Ui.Ms(Stay))); var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(Stay) }; t.Tick += delegate { if (At == me && Won && IsMouseOver && Mouse.LeftButton == MouseButtonState.Pressed) return; t.Stop(); if (At == me && Won) { if (s.Id == "over" && Overview.IsOpen) Overview.Toggle(); Next(); } }; t.Start();
        }

        // ---- the three steps without a key
        UIElement Hello()
        {
            var g = new Grid(); foreach (int i in new[] { 2, 1 }) { var r = new Ellipse { Width = 96, Height = 96, Stroke = SetPaint.Accent, StrokeThickness = 1.4, Opacity = 0.14 * i, RenderTransformOrigin = new Point(0.5, 0.5) }; var z = new ScaleTransform(1 + 0.24 * (3 - i), 1 + 0.24 * (3 - i)); r.RenderTransform = z; g.Children.Add(r); double w = i * 0.7; Loop.Play(z, ScaleTransform.ScaleXProperty, 3.2, 0, 0.8, w, 0.8, 3.1, 1.6, 3.2, 1.6); Loop.Play(z, ScaleTransform.ScaleYProperty, 3.2, 0, 0.8, w, 0.8, 3.1, 1.6, 3.2, 1.6); Loop.Play(r, OpacityProperty, 3.2, 0, 0, w, 0, w + 0.3, 0.5, 3, 0, 3.2, 0); }
            var logo = new Logo(118); var turn = new RotateTransform(); logo.RenderTransformOrigin = new Point(0.5, 0.5); logo.RenderTransform = turn; if (!SetMo.Off) { var a = new DoubleAnimation(0, 360, Ui.Ms(9000)) { RepeatBehavior = RepeatBehavior.Forever }; Timeline.SetDesiredFrameRate(a, 60); turn.BeginAnimation(RotateTransform.AngleProperty, a); } g.Children.Add(Mid(logo)); return g;
        }
        // The last card only names what this style has.
        internal static List<string[]> Kept() { var l = new List<string[]>(); Action<bool, string, string> put = (on, k, n) => { if (on) l.Add(new[] { k, n }); }; put(Parts.On("search"), "Win", "Search"); put(true, "Win|A", "Tools"); put(Parts.On("bell"), "Win|N", "Bell"); put(Parts.On("switcher"), "Alt|Tab", "Windows"); put(Rooms.On && Parts.On("winkeys"), "Win|Tab", "Overview"); return l; }
        UIElement End()
        {
            var keys = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center }; foreach (var k in Kept()) { var row = Ui.Row(Panels.Keys(k[0]), Ui.T(k[1], 12, Ui.B(205, 255, 255, 255), false).At(2, 0, 0, 0)); keys.Children.Add(new Border { Child = row, Background = SetPaint.Card, CornerRadius = new CornerRadius(9), Padding = new Thickness(8, 4, 10, 4), Margin = new Thickness(3) }); }
            var c = Ui.Col(new RingTick(66), keys.At(0, 12, 0, 0)); return Mid(c);
        }
    }

    // A quiet pulse on the thing itself, so that you see where to go. Clicks fall through it.
    class Beacon : GlassWindow
    {
        protected override bool PerPixel { get { return true; } } const double S = 92;
        public Beacon(Mon m) : base(m)
        {
            ClickThrough = true; Blur = false; Radius = 0; var g = new Grid { Width = S, Height = S }; for (int i = 0; i < 2; i++) { var r = new Ellipse { Width = 84, Height = 84, Stroke = SetPaint.Accent, StrokeThickness = 2.5, Opacity = 0, RenderTransformOrigin = new Point(0.5, 0.5) }; var z = new ScaleTransform(0.2, 0.2); r.RenderTransform = z; g.Children.Add(r); double w = i * 0.55; Loop.Play(z, ScaleTransform.ScaleXProperty, 2.2, 0, 0.2, w, 0.2, w + 1.4, 1, 2.2, 1); Loop.Play(z, ScaleTransform.ScaleYProperty, 2.2, 0, 0.2, w, 0.2, w + 1.4, 1, 2.2, 1); Loop.Play(r, OpacityProperty, 2.2, 0, 0, w, 0, w + 0.08, 0.95, w + 1.4, 0, 2.2, 0); } Content = g; Width = Height = S;
        }
        public void To(Point p) { int s = Px(S); var r = new RECT((int)p.X - s / 2, (int)p.Y - s / 2, (int)p.X - s / 2 + s, (int)p.Y - s / 2 + s); Place(r); if (!IsVisible) Show(); Place(r); }
    }

    // The card itself. It never takes the keyboard, so search and panels stay open while you follow it, and it glides away from whatever opens.
    class Tour : GlassWindow
    {
        static Tour open; public static bool IsOpen { get { return open != null; } }
        public static void Open() { if (App.Preview || App.Tiler.Mons.Count == 0) return; if (open != null) { open.Raise(); return; } try { if (Flyout.Open != null) Flyout.Open.Shut(); open = new Tour(App.Tiler.Mons[0]); open.Begin(); } catch (Exception e) { if (open != null) try { open.Close(); } catch (Exception) { } open = null; Log.Write("tour: " + e); } }
        public static void Stop() { if (open != null) open.Leave(); }
        readonly TourView v; readonly DispatcherTimer eye = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(40) }; Beacon beacon; double x, y, sx, sy; int tx, ty, w, h; bool closing, moving, drag; long last; POINT grab; Point? mine; int turn;
        Tour(Mon m) : base(m)
        {
            Radius = 8; Shade = 0xD81C1614; Title = "Halo guide"; v = new TourView(); Content = v; w = Px(TourView.Wide); h = Px(TourView.High); Width = TourView.Wide; Height = TourView.High; v.OnClose = Leave; v.OnStep = Stepped; eye.Tick += delegate { Look(); };
            v.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { drag = true; N.GetCursorPos(out grab); grab.X -= (int)x; grab.Y -= (int)y; v.CaptureMouse(); e.Handled = true; }; v.MouseMove += delegate { if (!drag) return; POINT p; N.GetCursorPos(out p); x = tx = p.X - grab.X; y = ty = p.Y - grab.Y; sx = sy = 0; Put(); }; v.MouseLeftButtonUp += delegate { if (!drag) return; drag = false; v.ReleaseMouseCapture(); mine = new Point(x, y); }; v.LostMouseCapture += delegate { drag = false; };
        }
        protected override void OnSourceInitialized(EventArgs e) { base.OnSourceInitialized(e); N.Attr(H, 34, unchecked((int)0xFFFFFFFE)); }   // no line around it
        void Begin() { Aim(true); x = tx; y = ty; Alpha = 0; Put(); Show(); Put(); Fade(0, 1, 260, null); eye.Start(); if (Config.Now.AnimationMs != 0) { y += Px(26); Run(); } }
        void Put() { Place(new RECT((int)Math.Round(x), (int)Math.Round(y), (int)Math.Round(x) + w, (int)Math.Round(y) + h)); }
        void Raise() { N.SetWindowPos(H, new IntPtr(-1), 0, 0, 0, 0, N.NOSIZE | N.NOMOVE | N.NOACTIVATE); }
        void Stepped() { if (H == IntPtr.Zero) return; mine = null; Point? p = v.Step.Spot == null ? null : v.Step.Spot(); if (p == null) Dark(); else { if (beacon == null) beacon = new Beacon(M); beacon.To(p.Value); } Aim(false); Raise(); }
        void Dark() { if (beacon == null) return; Beacon b = beacon; beacon = null; b.Close(); }
        void Look()
        {
            if (closing) return; bool was = v.Won; v.Look(k => (N.GetAsyncKeyState(k) & 0x8000) != 0); if (v.Won && !was) { Dark(); Raise(); } if (++turn % 3 == 0 && !drag) Aim(false);
        }
        // What is open now and must stay visible.
        static List<RECT> Busy()
        {
            var l = new List<RECT>(); if (StartMenu.IsOpen) l.Add(StartMenu.Card); else if (Flyout.Open != null && Flyout.Open.H != IntPtr.Zero) l.Add(N.Rect(Flyout.Open.H)); l.AddRange(Dock.Seen()); return l.Where(r => r.W > 4 && r.H > 4).ToList();
        }
        internal static long Lap(RECT a, RECT b) { long p = Math.Min(a.R, b.R) - Math.Max(a.L, b.L), q = Math.Min(a.B, b.B) - Math.Max(a.T, b.T); return p <= 0 || q <= 0 ? 0 : p * q; }
        // The best place for a card of w by h: where it stands when that is free, else the first of the good places that covers the least.
        internal static RECT Spot(RECT work, int w, int h, int edge, bool middle, RECT? now, IList<RECT> busy)
        {
            int l = work.L + edge, r = work.R - edge - w, t = work.T + edge, b = work.B - edge - h, cx = (work.L + work.R - w) / 2, cy = (work.T + work.B - h) / 2; Func<int, int, RECT> at = (p, q) => new RECT(p, q, p + w, q + h); var places = new List<RECT> { at(l, cy), at(r, cy), at(l, t), at(r, t), at(l, b), at(r, b), at(cx, t), at(cx, cy) }; if (middle) places.Insert(0, at(cx, cy)); if (now.HasValue) places.Insert(0, now.Value);
            return places.OrderBy(p => busy.Sum(x => Lap(p, x))).First();   // OrderBy keeps the order of equals
        }
        void Aim(bool first)
        {
            RECT? now = null; if (!first && mine.HasValue) now = new RECT((int)mine.Value.X, (int)mine.Value.Y, (int)mine.Value.X + w, (int)mine.Value.Y + h); RECT r = Spot(M.Work, w, h, Px(24), v.Step.Middle, now, Busy()); if (r.L == tx && r.T == ty) return; tx = r.L; ty = r.T; if (!first) Run();
        }
        void Run() { if (Config.Now.AnimationMs == 0) { x = tx; y = ty; Put(); return; } if (moving) return; moving = true; last = System.Diagnostics.Stopwatch.GetTimestamp(); Pulse.Tick += Frame; }
        void Frame(object s, EventArgs e)
        {
            long n = System.Diagnostics.Stopwatch.GetTimestamp(); double t = Math.Min(0.05, (n - last) / (double)System.Diagnostics.Stopwatch.Frequency); if (t < 0.002) return; last = n; if (drag) return; const double k = 130, c = 20;
            for (double a = t; a > 0; a -= 0.002) { double q = Math.Min(a, 0.002); sx += (k * (tx - x) - c * sx) * q; sy += (k * (ty - y) - c * sy) * q; x += sx * q; y += sy * q; } if (Math.Abs(tx - x) < 0.5 && Math.Abs(ty - y) < 0.5 && Math.Abs(sx) < 8 && Math.Abs(sy) < 8) { x = tx; y = ty; sx = sy = 0; moving = false; Pulse.Tick -= Frame; } Put();
        }
        void Leave() { if (closing) return; closing = true; eye.Stop(); Dark(); IsHitTestVisible = false; Fade(1, 0, 170, Close); }
        protected override void OnClosed(EventArgs e) { closing = true; eye.Stop(); Dark(); if (moving) { moving = false; Pulse.Tick -= Frame; } if (open == this) open = null; base.OnClosed(e); }

        // ---- pictures and checks
        public static void Look2()
        {
            var g = new WrapPanel { Width = 4 * (TourView.Wide + 12), Background = Ui.B(255, 60, 66, 84) }; int n = TourView.Steps.Length; Action<TourView> add = v => g.Children.Add(new Border { Margin = new Thickness(6), Background = Ui.B(235, 20, 22, 29), CornerRadius = new CornerRadius(8), Child = v }); for (int i = 0; i < n; i++) { var v = new TourView(); v.Show(i); add(v); } var won = new TourView(); won.Show(1); won.Win(); add(won); double H = (n + 4) / 4 * (TourView.High + 12); g.Measure(new Size(g.Width, H)); App.Shoot(g, g.Width, H, "tour");
            var l = new WrapPanel { Width = 1140, Background = Ui.B(255, 24, 27, 37) }; foreach (SetupApp a in SetupApps.All) l.Children.Add(new Border { Width = 110, Height = 74, Child = Ui.Col(new Border { Child = AppLogos.For(a, 40), Height = 44 }, KeyBoard.Label(a.Name, 10.5, Ui.Dim, false)) }); l.Measure(new Size(1140, 4000)); App.Shoot(l, 1140, l.DesiredSize.Height, "logos");
            var o = new System.Text.StringBuilder(); int bad = 0; Action<string, bool> ok = (s, r) => { if (!r) bad++; o.AppendLine((r ? "ok    " : "FAIL  ") + s); }; Check(ok); o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); System.IO.File.WriteAllText(System.IO.Path.Combine(App.outDir, "tour-check.txt"), o.ToString());
        }
        static void Check(Action<string, bool> ok)
        {
            foreach (SetupApp a in SetupApps.All) { string[] r = AppLogos.Row(a.Id); ok("logo of " + a.Name, r != null && (r[2].Length == 4 && r[2][0] == 'E' || AppLogos.Mark(r[2]) != null && AppLogos.Mark(r[2]).Bounds.Width > 6 && AppLogos.Mark(r[2]).Bounds.Right < 24.6)); }
            foreach (TourStep s in TourView.Steps) { if (s.Keys != null) ok("keys of " + s.Id, KeyBoard.Names(s.Keys).Count == s.Keys.Split('|').Length && KeyBoard.Names(s.Keys).All(k => KeyBoard.Code(k) != 0)); ok("fits: " + s.Id, s.Text.Length < 175); } foreach (GuideKey k in GuideText.Keys()) ok("on the keyboard: " + k.Keys, KeyBoard.Names(k.Keys).Count >= k.Keys.Split('|').Length - (k.Keys.EndsWith("|.") ? 0 : 0));
            var work = new RECT(0, 32, 1920, 1080); var none = new RECT[0]; Func<RECT, IList<RECT>, bool> free = (r, b) => b.All(x => Lap(r, x) == 0) && r.L >= work.L && r.R <= work.R && r.T >= work.T && r.B <= work.B; RECT start = new RECT(597, 340, 1323, 1040), dock = new RECT(500, 1000, 1420, 1080), quick = new RECT(700, 40, 1220, 700), bell = new RECT(1500, 40, 1910, 1060);
            foreach (var b in new[] { new[] { start, dock }, new[] { dock }, new[] { quick, dock }, new[] { bell, dock }, new[] { new RECT(10, 40, 470, 1000), dock } }) foreach (bool mid in new[] { false, true }) ok("out of the way", free(Spot(work, 440, 462, 24, mid, null, b), b)); RECT own = new RECT(900, 100, 1340, 562); ok("stays where you put it", Spot(work, 440, 462, 24, false, own, none).Same(own)); ok("until something opens there", !Spot(work, 440, 462, 24, false, own, new[] { start }).Same(own)); ok("the middle when nothing is open", Spot(work, 440, 462, 24, true, null, none).L == 740);
            // The keys that open the guide, also the one that laptops send for F1. Mute by itself stays mute.
            Func<bool, uint, string> hit = (win, vk) => { var down = new HashSet<int>(); string did = ""; uint t = 1000; var k = new KeyBrain { Held = x => down.Contains(x), Do = (d, x) => did += d + ";", Mask = () => { }, Spaces = () => 5 }; if (win) { k.Key(0x5B, true, t); down.Add(0x5B); } bool ate = k.Key(vk, true, t + 20); down.Add((int)vk); k.Key(vk, false, t + 60); down.Remove((int)vk); if (win) { down.Remove(0x5B); k.Key(0x5B, false, t + 90); } return did + (ate ? "ours" : "Windows"); };
            foreach (uint vk in new uint[] { 0x70, 0xBF, 0xAD }) ok("the guide opens with Win + " + (vk == 0x70 ? "F1" : vk == 0xBF ? "/" : "mute"), hit(true, vk) == "guide;ours"); string quiet = hit(false, 0xAD); ok("mute alone stays mute: " + quiet, quiet.IndexOf("guide") < 0 && (Parts.On("volume") ? quiet.Contains("mute") : quiet == "Windows")); ok("a slash alone is a slash", hit(false, 0xBF) == "Windows");
            // The tour in every style: only things that exist there are asked for.
            Config was = Config.Now; try
            {
                foreach (DeskStyle x in Styles.All)
                {
                    Config.Now = new Config(); Styles.Put(x); var on = TourView.Steps.Select(q => q.Id).ToList(); ok("tour in " + x.Id + ": workspaces only when there are any", on.Contains("over") == Rooms.On); ok("tour in " + x.Id + ": the dock only when there is one", on.Contains("dock") == Parts.On("dock")); ok("tour in " + x.Id + ": tiles or dragging", on.Contains("tile") == x.Tiling && !(on.Contains("drag") && x.Tiling));
                    TourStep d = TourView.Steps.FirstOrDefault(q => q.Id == "dock"); if (d != null) ok("tour in " + x.Id + ": the right edge", TourView.Head(d).Contains("left") == (x.DockForm == "left")); var v = new TourView(); for (int i = 0; i < v.Now.Length; i++) { v.Show(i); v.Measure(new Size(TourView.Wide, TourView.High)); } ok("tour in " + x.Id + ": every step can be drawn", v.At == v.Now.Length - 1); ok("tour in " + x.Id + ": the last card names only what is there", TourView.Kept().Any(q => q[0] == "Win|Tab") == Rooms.On); foreach (TourStep q in TourView.Steps) if (q.Done != null) { bool fine = true; try { q.Done(); } catch (Exception) { fine = false; } ok("tour in " + x.Id + ", " + q.Id + ": can be watched", fine); }
                }
            }
            catch (Exception e) { ok("tour in the styles: " + e, false); } finally { Config.Now = was; }
            bool force = SetMo.Force; SetMo.Force = true; try { var v = new TourView(); for (int i = 0; i < v.Now.Length; i++) { v.Show(i); v.Measure(new Size(TourView.Wide, TourView.High)); v.Arrange(new Rect(0, 0, TourView.Wide, TourView.High)); } ok("every step can be drawn while it moves", v.At == v.Now.Length - 1); } catch (Exception e) { ok("moving: " + e, false); } finally { SetMo.Force = force; }
        }
    }
}

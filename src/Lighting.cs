using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Linq; using System.Threading; using System.Windows; using System.Windows.Controls; using System.Windows.Media; using System.Windows.Threading; using Microsoft.Win32; using Edge = System.Windows.Controls.Dock;
namespace Halo
{
    // One light can be tuned: how strong its red, green and blue are against the others, and a colour of its own ("" = the shared one).
    public class LightTrim { public string Id { get; set; } public int R { get; set; } public int G { get; set; } public int B { get; set; } public string Own { get; set; } public LightTrim() { Id = ""; R = G = B = 100; Own = ""; } }

    // Every device has a worker of its own: one that hangs or is missing never holds up the others.
    static partial class Lights
    {
        public static readonly string[] Names = { "Still", "Breathing", "Flashing", "Colour pulse", "Colour wave", "Meteor", "Rainbow", "Fire", "Off" }; static readonly byte[] codes = { 1, 2, 3, 21, 23, 7, 26, 38, 1 };
        public static readonly string[] Ids = { "onboard", "jrgb", "pipe", "rain1", "rain2", "corsair", "card", "mouse", "windows" }, Called = { "Motherboard", "Header JRGB", "Header JPIPE", "Strip header 1", "Strip header 2", "Corsair header", "Graphics card", "Logitech mouse", "Gear lit by Windows" };
        public static bool Paints(int mode) { return mode < 6; } public static bool Moves(int mode) { return mode > 0 && mode < 8; } static LightSet S { get { return Config.Now.Lights; } }
        public static bool InStep(LightSet s) { return s.Together && (s.Mode == 1 || s.Mode == 2 || s.Mode == 3 || s.Mode == 6); }
        public static event Action Told; public static string BoardSays { get { return board.Says; } } public static string MouseSays { get { return mouse.Says; } } public static string CardSays { get { return card.Says; } } public static string WindowsSays { get { return windows.Says; } }
        static volatile string test, blink; static volatile bool give; static readonly Stopwatch clock = Stopwatch.StartNew(); public static string Testing { get { return test ?? ""; } }

        class Worker
        {
            public string Name; public int Pace, Check; public Action Turn, Look; volatile string says = ""; Thread t; readonly AutoResetEvent wake = new AutoResetEvent(false); long busy;
            public string Says { get { long b = Interlocked.Read(ref busy); return b != 0 && clock.ElapsedMilliseconds - b > 8000 ? "Does not answer" : says; } set { says = value ?? ""; } }
            public void Kick() { lock (wake) if (t == null) { t = new Thread(Loop) { IsBackground = true, Name = "lights " + Name, Priority = ThreadPriority.BelowNormal }; t.Start(); } wake.Set(); }
            void Loop()
            {
                bool moving = false; while (true)
                {
                    bool news = wake.WaitOne(moving ? Pace : Check); if (news) { Thread.Sleep(30); wake.WaitOne(0); } LightSet s = S; moving = !give && s.On && test == null && blink == null && InStep(s); string was = says; Interlocked.Exchange(ref busy, Math.Max(1, clock.ElapsedMilliseconds));
                    try { if (news || moving) Turn(); else if (Look != null) Look(); } catch (Exception e) { moving = false; says = "Could not be reached"; Log.Write("lights, " + Name + ": " + e.Message); } Interlocked.Exchange(ref busy, 0); if (news || was != says) Tell();
                }
            }
        }
        static void Tell() { Action a = Told; if (a != null) a(); }
        static readonly Worker board = new Worker { Name = "board", Pace = 90, Check = 60000, Turn = BoardTurn, Look = BoardLook }, card = new Worker { Name = "card", Pace = 260, Check = -1, Turn = CardTurn }, mouse = new Worker { Name = "mouse", Pace = 100, Check = -1, Turn = MouseTurn }, windows = new Worker { Name = "windows", Pace = 60000, Check = -1, Turn = WindowsTurn };

        // At start: only when the person chose something before. Devices may wake up later than Halo, so the ones that did not answer are asked again.
        public static void Begin()
        {
            if (!S.On || App.Preview) return; Send(); foreach (int s in new[] { 15, 45, 120 }) { var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(s) }; t.Tick += delegate { t.Stop(); if (!S.On) return; if (S.Board && board.Says != "") board.Kick(); if (S.Card && card.Says != "") card.Kick(); if (S.Mouse && mouse.Says != "") mouse.Kick(); }; t.Start(); }
            SystemEvents.PowerModeChanged += delegate(object o, PowerModeChangedEventArgs e) { if (e.Mode == PowerModes.Resume) Later(4000); }; SystemEvents.SessionSwitch += delegate(object o, SessionSwitchEventArgs e) { if (e.Reason == SessionSwitchReason.SessionUnlock) Later(1500); };
        }
        static void Later(int ms) { ThreadPool.QueueUserWorkItem(delegate { Thread.Sleep(ms); if (S.On) Send(); }); }
        public static void Send() { if (App.Preview) return; give = false; All(); }
        public static void Back() { if (App.Preview) return; give = true; All(); }   // everything as it was before Halo
        static void All() { board.Kick(); card.Kick(); mouse.Kick(); windows.Kick(); }
        // Red, green, blue and white on everything, then the chosen colour again.
        public static void Try() { if (App.Preview || test != null || blink != null) return; test = "#FF0000"; give = false; ThreadPool.QueueUserWorkItem(delegate { foreach (string c in new[] { "#FF0000", "#00FF00", "#0000FF", "#FFFFFF" }) { test = c; All(); Tell(); Thread.Sleep(2500); } test = null; if (S.On) All(); else Back(); Tell(); }); }
        // Lets one light blink white, so you can see which one it is.
        public static void Find(string id) { if (App.Preview || test != null || blink != null) return; blink = id; give = false; ThreadPool.QueueUserWorkItem(delegate { Worker w = id == "card" ? card : id == "mouse" ? mouse : id == "windows" ? windows : board; for (int i = 0; i < 8; i++) { on = i % 2 == 0; w.Kick(); Thread.Sleep(420); } blink = null; if (S.On) w.Kick(); else Back(); Tell(); }); } static volatile bool on;

        public static LightTrim Trim(LightSet s, string id, bool make) { LightTrim t = s.Trims.FirstOrDefault(x => x.Id == id); if (t == null) { t = new LightTrim { Id = id }; if (make) s.Trims.Add(t); } return t; }
        // Screens and lamps count brightness differently: without this step every mixed colour comes out pale on LEDs.
        public static Color Lamp(Color c, LightTrim t)
        {
            Func<byte, int, byte> f = (v, k) => { double x = Math.Pow(v / 255.0, 2.2) * Ui.Clamp(k, 10, 100) / 100; return (byte)(v == 0 ? 0 : Math.Max(1, Math.Round(255 * x))); }; return Color.FromRgb(f(c.R, t.R), f(c.G, t.G), f(c.B, t.B));
        }
        // The shared colour at a moment; the same clock drives every device.
        public static Color Shared(LightSet s, double ms)
        {
            Color c = LightField.Parse(s.Color); if (s.Mode == 8) return Colors.Black; if (!InStep(s)) return c; double turn = s.Mode == 6 ? new[] { 24000.0, 12000, 6000 }[Pace(s)] : new[] { 6000.0, 3600, 2000 }[Pace(s)], p = ms % turn / turn;
            if (s.Mode == 6) return LightField.Of(p * 360, 1); if (s.Mode == 2) return p < 0.5 ? c : Colors.Black; double k = 0.5 - 0.5 * Math.Cos(p * 2 * Math.PI); if (s.Mode == 3) k = 0.35 + 0.65 * k; else k = 0.04 + 0.96 * k; return Color.FromRgb((byte)(c.R * k), (byte)(c.G * k), (byte)(c.B * k));
        }
        static int Pace(LightSet s) { return Math.Max(0, Math.Min(2, s.Speed)); }
        static Color For(string id, LightSet s)
        {
            if (blink != null) return blink == id && on ? Color.FromRgb(200, 200, 200) : Colors.Black; LightTrim t = Trim(s, id, false); if (test != null) return Lamp(LightField.Parse(test), new LightTrim()); return Lamp(t.Own != "" && s.Mode == 0 ? LightField.Parse(t.Own) : Shared(s, clock.ElapsedMilliseconds), t);
        }
        static bool Plain(LightSet s) { return test != null || blink != null || InStep(s); }
        static int Mode(LightSet s) { return Math.Max(0, Math.Min(8, s.Mode)); }
        static void BoardTurn() { LightSet s = S; if (give || !s.Board) { if (Board.Changed || give) board.Says = Board.Restore() ? "" : "Could not be put back"; return; } bool plain = Plain(s), show = test != null || blink != null; int m = plain ? 0 : Mode(s); board.Says = Board.Set(codes[m], id => For(id, s), show ? 100 : s.Bright, s.Speed, m == 7); }
        static void BoardLook() { if (S.On && S.Board && !give && test == null && blink == null && !Board.Same()) BoardTurn(); }   // something else, or a reset, took the colour away
        static void CardTurn() { LightSet s = S; if (give || !s.Card) { if (CardLight.Changed || give && File.Exists(Path.Combine(Config.Dir, "card-lights-before.txt"))) card.Says = CardLight.Restore() ? "" : "Could not be put back"; return; } card.Says = CardLight.Set(Plain(s) ? 0 : Mode(s), For("card", s), test != null || blink != null ? 100 : s.Bright, s.Speed); }
        static void WindowsTurn()   // Windows runs its effects itself, so it only hears about a change
        {
            LightSet s = S; if (give || !Config.Now.LightMore.Windows) { windows.Says = (WinLight.Changed || give && WinLight.Kept) && !WinLight.Restore() ? "Could not be put back" : ""; return; }
            bool show = test != null || blink != null; LightTrim t = Trim(s, "windows", false); Color c = blink != null ? blink == "windows" && on ? Colors.White : Colors.Black : LightField.Parse(test ?? (t.Own != "" && s.Mode == 0 ? t.Own : s.Color)); windows.Says = WinLight.Set(show ? 0 : Mode(s), c, show ? 100 : s.Bright, s.Speed);
        }
        static void MouseTurn() { LightSet s = S; if (give || !s.Mouse) { Mouse.Leave(); mouse.Says = ""; return; } mouse.Says = Mouse.Go(Plain(s) ? 0 : Mode(s), For("mouse", s), test != null || blink != null ? 100 : s.Bright, s.Speed); }
    }

    // The page in the task manager.
    class LightPage : StackPanel
    {
        readonly LightField field; readonly Border now; readonly TextBlock hex, trying; readonly SetLine colour, speed, step; SetLine board, mouse, card, windows; LightScan scan; readonly StackPanel choice, match, gear; readonly FrameworkElement paint; readonly SetTap back; readonly StackPanel tune; string tuned = "onboard"; static LightSet S { get { return Config.Now.Lights; } }
        static readonly string[] quick = { "#FFFFFF", "#00C8FF", "#1E50FF", "#8A2BFF", "#FF2D9B", "#FF0000", "#FF7A00", "#00E05A" };
        static StackPanel Card(Panel to) { var s = new StackPanel(); to.Children.Add(new Border { Child = s, Background = SetPaint.Card, BorderBrush = SetPaint.Rim, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Margin = new Thickness(0, 0, 0, 10) }); return s; }
        static void Add(StackPanel s, UIElement e) { if (s.Children.Count > 0) s.Children.Add(new Border { Height = 1, Background = SetPaint.Hair, Margin = new Thickness(16, 0, 16, 0) }); s.Children.Add(e); }
        public LightPage()
        {
            Margin = new Thickness(28, 20, 28, 28); MaxWidth = 780; Children.Add(SetPaint.Wrap("One colour for everything Halo can reach. Nothing changes until you choose something here.", 12.5, Ui.Dim, false).At(3, 0, 0, 14)); Color c = LightField.Parse(S.Color);
            now = new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(15), Background = new SolidColorBrush(c), BorderBrush = Ui.Line, BorderThickness = new Thickness(1) }; hex = Ui.T(LightField.Hex(c), 12.5, Ui.Dim, false); field = new LightField(c, (x, done) => { S.Color = LightField.Hex(x); Go(done); });
            var dots = new WrapPanel(); foreach (string q in quick) { string k = q; dots.Children.Add(new SetTap(new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(11), Background = new SolidColorBrush(LightField.Parse(k)) }, () => { S.Color = k; field.Put(LightField.Parse(k)); Go(true); }, 1, 32) { Width = 32, Height = 32, CornerRadius = new CornerRadius(16), ToolTip = SetPaint.Tip(k) }); }
            var a = choice = Card(this); var line = new DockPanel { Margin = new Thickness(0, 12, 0, 0) }; var right = Ui.Row(hex, now.At(10, 0, 0, 0)); DockPanel.SetDock(right, Edge.Right); line.Children.Add(right); line.Children.Add(dots); paint = Ui.Col(field, line); paint.Margin = new Thickness(16, 16, 16, 12); a.Children.Add(paint);
            colour = new SetLine("\uE790", "Effect", null, new SetDrop(Lights.Names, Math.Max(0, Math.Min(Lights.Names.Length - 1, S.Mode)), n => { S.Mode = n; Go(true); })); Add(a, colour); SetRail r; Add(a, new SetLine("\uE706", "Brightness", null, SetPage.Rail(10, 100, 10, S.Bright, v => (int)v + "%", v => { S.Bright = (int)v; Go(false); }, () => Go(true), out r)));
            speed = new SetLine("\uE916", "Speed", null, new SetPick(new[] { "Slow", "Normal", "Fast" }, S.Speed, n => { S.Speed = n; Go(true); })); Add(a, speed);
            step = new SetLine("\uE895", "Everything in step", "Breathing, flashing, pulse and rainbow run on one clock, so all your gear shows the same colour at the same moment", new SetToggle(() => S.Together, v => { S.Together = v; Go(true); })); Add(a, step);

            Children.Add(Ui.T("Your gear", 13.5, null, true).At(3, 10, 0, 8)); gear = Card(this); Add(gear, new SetLine("\uE721", "Looking for lights\u2026", "Everything that is connected now", null));

            Children.Add(Ui.T("Make them match", 13.5, null, true).At(3, 10, 0, 8)); match = Card(this); trying = Ui.T("", 12, Ui.Dim, false); trying.VerticalAlignment = VerticalAlignment.Center;
            Add(match, new SetLine("\uE8B3", "Colour test", "Red, green, blue and white on everything, 2.5 seconds each", Ui.Row(trying.At(0, 0, 10, 0), SetTap.Button("Start", () => Lights.Try(), 0)))); tune = new StackPanel();
            back = SetTap.Button("Put my old lights back", () => { S.On = false; Config.Save(); Lights.Back(); Fresh(); }, 0); back.HorizontalAlignment = HorizontalAlignment.Left; Children.Add(back.At(0, 6, 0, 0)); Fresh();
            choice.IsEnabled = match.IsEnabled = false; choice.Opacity = match.Opacity = 0.5; if (App.Preview) Show(LightScan.Look()); else ThreadPool.QueueUserWorkItem(delegate { LightScan found = LightScan.Look(); Dispatcher.BeginInvoke(new Action(delegate { Show(found); })); });
            Action told = () => Dispatcher.BeginInvoke(new Action(Fresh)); Loaded += delegate { Lights.Told -= told; Lights.Told += told; Fresh(); }; Unloaded += delegate { Lights.Told -= told; };
        }
        void Tune()
        {
            tune.Children.Clear(); LightTrim t = Lights.Trim(S, tuned, false); string id = tuned; Action<Action<LightTrim>, bool> set = (f, done) => { f(Lights.Trim(S, id, true)); Go(done); }; SetRail r;
            if (tuned != "windows") { Add(tune, new SetLine("\uEA3A", "Red", null, SetPage.Rail(20, 100, 5, t.R, v => (int)v + "%", v => set(x => x.R = (int)v, false), () => Go(true), out r))); Add(tune, new SetLine("\uEA3A", "Green", null, SetPage.Rail(20, 100, 5, t.G, v => (int)v + "%", v => set(x => x.G = (int)v, false), () => Go(true), out r))); Add(tune, new SetLine("\uEA3A", "Blue", null, SetPage.Rail(20, 100, 5, t.B, v => (int)v + "%", v => set(x => x.B = (int)v, false), () => Go(true), out r))); }
            Add(tune, new SetLine("\uE771", "Colour", t.Own == "" ? "The same as the rest" : "Its own: " + t.Own, Ui.Row(SetTap.Button("Keep the colour above", () => { set(x => x.Own = S.Color, true); Tune(); }, 0).At(0, 0, 8, 0), SetTap.Button("Same as the rest", () => { set(x => x.Own = "", true); Tune(); }, 0))));
        }
        // What the scan found. Whatever Halo cannot really light is locked, and says why.
        void Show(LightScan s)
        {
            const string No = "Not supported on this hardware or software"; scan = s; gear.Children.Clear();
            Func<string, string, bool, Func<bool>, Action<bool>, SetLine> row = (g, name, can, get, set) => { var l = new SetLine(g, name, null, new SetToggle(() => can && get(), can ? v => { set(v); Go(true); } : (Action<bool>)null)); Add(gear, l); if (!can) Tips.Lock(l, No); return l; };
            windows = row("\uE782", "Gear lit by Windows", s.Windows, () => Config.Now.LightMore.Windows, v => Config.Now.LightMore.Windows = v); board = row("\uE950", "Motherboard and its light headers", s.Board, () => S.Board, v => S.Board = v); card = row("\uE7F4", "Graphics card", s.Card, () => S.Card, v => S.Card = v); mouse = row("\uE962", "Logitech devices", s.Mouse, () => S.Mouse, v => S.Mouse = v); foreach (string[] o in Others()) Add(gear, new SetLine(o[0], o[1], o[2], null));
            foreach (StackPanel p in new[] { choice, match }) { p.IsEnabled = true; p.Opacity = 1; if (!s.Any) Tips.Lock(p, No); }
            var ids = Lights.Ids.Where(x => x == "card" ? s.Card : x == "mouse" ? s.Mouse : x == "windows" ? s.Windows : s.Board).ToList();
            if (ids.Count > 0) { tuned = ids[0]; Add(match, new SetLine("\uE707", "Light", "Every brand has its own LEDs. Turn down the colour that is too strong", Ui.Row(SetTap.Button("Blink it", () => Lights.Find(tuned), 0).At(0, 0, 8, 0), new SetDrop(ids.Select(x => Lights.Called[Array.IndexOf(Lights.Ids, x)]).ToArray(), 0, n => { tuned = ids[n]; Tune(); })))); Add(match, tune); Tune(); } Fresh();
        }
        // Gear with lights that Halo recognises but cannot steer.
        static IEnumerable<string[]> Others()
        {
            var l = new List<string[]>(); try { using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\USB")) if (k != null) foreach (string n in k.GetSubKeyNames()) if (n.StartsWith("VID_373B&PID_106E", StringComparison.OrdinalIgnoreCase) && n.Length < 18) l.Add(new[] { "\uE765", "MAD 68 R keyboard", "Its maker has not published how its lights work. Set it with the keyboard\u2019s own keys or website" }); } catch (Exception e) { Log.Write("lights: " + e.Message); } return l;
        }
        void Go(bool done) { S.On = true; if (done) Config.Save(); Lights.Send(); Fresh(); }
        void Fresh()
        {
            Color c = LightField.Parse(S.Color); now.Background = new SolidColorBrush(c); hex.Text = LightField.Hex(c); bool p = Lights.Paints(S.Mode); paint.Opacity = p ? 1 : 0.35; paint.IsHitTestVisible = p; colour.Say(p || S.Mode == 8 ? null : "Uses its own colours"); speed.Opacity = Lights.Moves(S.Mode) ? 1 : 0.45; speed.IsHitTestVisible = Lights.Moves(S.Mode); back.Opacity = S.On ? 1 : 0.4; back.IsHitTestVisible = S.On;
            string t = Lights.Testing; trying.Text = t == "" ? "" : "Now: " + (t == "#FF0000" ? "red" : t == "#00FF00" ? "green" : t == "#0000FF" ? "blue" : "white");
            if (scan == null || mouse == null) return; Action<SetLine, bool, string, string, string> say = (l, can, why, says, good) => l.Say(!can ? why : says != "" && S.On ? says : good); say(card, scan.Card, scan.CardWhy, Lights.CardSays, "Zotac RTX 3090 Trinity, through NVIDIA's driver"); say(board, scan.Board, "No lighting chip that Halo knows", Lights.BoardSays, "MSI Mystic Light: the board, and the RAM, cooler and fans plugged into it");
            say(mouse, scan.Mouse, "Needs Logitech G HUB", Lights.MouseSays, "Through G HUB"); say(windows, scan.Windows, WinLight.Why, Lights.WindowsSays, string.Join(", ", WinLight.Found.Distinct().Take(4)) + ". Halo passes the colour to Windows");
        }
    }
}

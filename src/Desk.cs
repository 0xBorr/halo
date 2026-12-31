using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq; using System.Runtime.InteropServices; using System.Text; using System.Windows; using System.Windows.Controls; using System.Windows.Ink; using System.Windows.Input; using System.Windows.Interop; using System.Windows.Media; using System.Windows.Media.Imaging; using System.Windows.Threading;
namespace Halo
{
    // A small Halo app in its own glass window: a bar with a name and buttons on top, the app below it.
    class DeskWindow : Window
    {
        [DllImport("user32.dll")] static extern IntPtr DefWindowProc(IntPtr h, int m, IntPtr w, IntPtr l); const double Bar = 46; IntPtr H; readonly DeskApp app; static readonly Dictionary<string, DeskWindow> open = new Dictionary<string, DeskWindow>();
        DeskWindow(DeskApp a, string icon)
        {
            app = a; Title = a.Name; WindowStyle = WindowStyle.SingleBorderWindow; Background = Brushes.Transparent; WindowStartupLocation = WindowStartupLocation.Manual; FontFamily = Ui.Font; Foreground = Ui.White; UseLayoutRounding = true; MinWidth = a.Least.Width; MinHeight = a.Least.Height; TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display); try { Icon = Apps.Icon(icon, null); } catch (Exception) { }
            Content = Frame(a, () => WindowState = WindowState.Minimized, () => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized, Close); PreviewKeyDown += delegate(object s, KeyEventArgs e) { if (app.Key(e.Key, Keyboard.Modifiers)) e.Handled = true; }; Closed += delegate { app.Leave(); Tiler.Own.Remove(H); made.Remove(H); open.Remove(app.Name); };
        }
        internal static FrameworkElement Frame(DeskApp a, Action min, Action max, Action close)
        {
            var top = new DockPanel { Height = Bar, LastChildFill = false }; var keys = new WinKeys(min, max, close, Bar); keys.Left.RenderTransform = new TranslateTransform(14, 0); top.Children.Add(keys.Left); var name = Ui.T(a.Name, 14, null, true).At(18, 0, 14, 0); name.VerticalAlignment = VerticalAlignment.Center; top.Children.Add(name); a.Tools(top);
            DockPanel.SetDock(keys.Right, Edge(true)); top.Children.Add(keys.Right);
            var all = new DockPanel(); DockPanel.SetDock(top, Dock.Top); all.Children.Add(top); all.Children.Add(a.Body); return all;
        }
        static System.Windows.Controls.Dock Edge(bool right) { return right ? System.Windows.Controls.Dock.Right : System.Windows.Controls.Dock.Left; }
        static class Dock { public const System.Windows.Controls.Dock Top = System.Windows.Controls.Dock.Top; }
        string id; static readonly Dictionary<IntPtr, DeskWindow> made = new Dictionary<IntPtr, DeskWindow>();
        public static string IdOf(IntPtr h) { DeskWindow w; return made.TryGetValue(h, out w) ? w.id : null; } public static string NameOf(IntPtr h) { DeskWindow w; return made.TryGetValue(h, out w) ? w.app.Name : null; }
        public static bool Take(string id)   // Windows' own small apps: Halo's versions open instead
        {
            if (id == null || !Config.Now.OwnApps || !Parts.App(id)) return false; Func<DeskApp> make = id.StartsWith("Microsoft.WindowsNotepad_", StringComparison.OrdinalIgnoreCase) ? () => new NotesApp(Path.Combine(Config.Dir, "notes")) : id.StartsWith("Microsoft.Paint_", StringComparison.OrdinalIgnoreCase) ? () => new PaintApp() : id.StartsWith("Microsoft.WindowsCalculator_", StringComparison.OrdinalIgnoreCase) ? (Func<DeskApp>)(() => new CalcApp()) : id.StartsWith("Microsoft.Windows.Photos_", StringComparison.OrdinalIgnoreCase) ? (Func<DeskApp>)(() => new PhotosApp(null)) : null; if (make == null) return false;
            try
            {
                string n = id.Substring(0, id.IndexOf('_')); DeskWindow w = open.Values.FirstOrDefault(x => x.Tag as string == n); if (w != null) { if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal; N.Focus(w.H); w.Activate(); return true; }
                w = new DeskWindow(make(), id) { Tag = n, id = id }; w.Begin(); open[w.app.Name] = w; return true;
            }
            catch (Exception e) { Log.Write("halo app: " + e); return false; }
        }
        // A picture from Halo's Files. false: not one of ours, Windows opens it.
        public static bool Picture(string file)
        {
            if (App.Preview || !Config.Now.OwnApps || !Parts.On("photos") || !PhotosApp.Is(file) || !File.Exists(file)) return false; Application.Current.Dispatcher.BeginInvoke(new Action(delegate { try { DeskWindow w; if (open.TryGetValue("Photos", out w)) ((PhotosApp)w.app).Load(file); if (!Take("Microsoft.Windows.Photos_8wekyb3d8bbwe!App")) return; if (w == null && open.TryGetValue("Photos", out w)) ((PhotosApp)w.app).Load(file); } catch (Exception e) { Log.Write("photos: " + e.Message); } })); return true;
        }
        // A text file from Halo's Files, or one Windows hands over. false: not one of ours.
        public static bool TextFile(string file, bool asked)
        {
            if (asked && PhotosApp.Is(file)) { if (!Picture(file)) HaloKinds.Elsewhere(file); return true; }   // Windows opened a picture with Halo
            if (App.Preview || !asked && (!Config.Now.OwnApps || !Parts.On("notes") || !NoteFiles.Is(file)) || !File.Exists(file)) return false; Application.Current.Dispatcher.BeginInvoke(new Action(delegate { try { DeskWindow w; if (!open.TryGetValue("Notes", out w)) { w = new DeskWindow(new NotesApp(Path.Combine(Config.Dir, "notes")), "Microsoft.WindowsNotepad_8wekyb3d8bbwe!App") { Tag = "Microsoft.WindowsNotepad", id = "Microsoft.WindowsNotepad_8wekyb3d8bbwe!App" }; w.Begin(); open["Notes"] = w; } else { if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal; N.Focus(w.H); w.Activate(); } if (!((NotesApp)w.app).OpenFile(file)) Takeover.Notepad(file); } catch (Exception e) { Log.Write("notes: " + e); Takeover.Notepad(file); } })); return true;
        }
        void Begin()
        {
            Mon m = App.Tiler.MouseMon(); RECT a = m.Work; int w = Math.Min((int)(app.Size.Width * m.Scale), a.W - 40), h = Math.Min((int)(app.Size.Height * m.Scale), a.H - 40), x = a.L + (a.W - w) / 2, y = a.T + (a.H - h) / 2; WinKeep.Place("desk-" + app.Name, this, ref x, ref y, ref w, ref h); Left = x / m.Scale; Top = y / m.Scale; Width = w / m.Scale; Height = h / m.Scale;
            new WindowInteropHelper(this).EnsureHandle(); N.SetWindowPos(H, IntPtr.Zero, x, y, w, h, N.NOZORDER | N.NOACTIVATE | N.FRAMECHANGED); Show(); N.Focus(H); Activate(); app.Focus();
        }
        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e); H = new WindowInteropHelper(this).Handle; var src = HwndSource.FromHwnd(H); src.CompositionTarget.BackgroundColor = Colors.Transparent; src.AddHook(Proc); made[H] = this; Tiler.Own.Add(H); N.SetLong(H, -20, new IntPtr(N.GetLong(H, -20).ToInt64() | 0x40000)); N.Attr(H, 20, 1); N.Attr(H, 33, Themes.Corner); N.Glass(H, 0xD81C1614); N.SetWindowPos(H, IntPtr.Zero, 0, 0, 0, 0, N.NOSIZE | N.NOMOVE | N.NOZORDER | N.NOACTIVATE | N.FRAMECHANGED);
        }
        IntPtr Proc(IntPtr w, int m, IntPtr wp, IntPtr lp, ref bool done)
        {
            if (m == 0x83 && wp != IntPtr.Zero) { if (N.IsZoomed(w)) { var r = (RECT)Marshal.PtrToStructure(lp, typeof(RECT)); var i = new N.MONITORINFOEX { cb = Marshal.SizeOf(typeof(N.MONITORINFOEX)) }; if (N.GetMonitorInfo(N.MonitorFromPoint(new POINT { X = (r.L + r.R) / 2, Y = (r.T + r.B) / 2 }, 2), ref i)) Marshal.StructureToPtr(i.Work, lp, false); } done = true; return IntPtr.Zero; }
            if (m == 0x86) { done = true; return DefWindowProc(w, m, wp, new IntPtr(-1)); } if (m != 0x84) return IntPtr.Zero;
            long l = lp.ToInt64(); int x = (short)(l & 0xFFFF), y = (short)(l >> 16 & 0xFFFF); RECT q = N.Rect(w); if (!N.IsZoomed(w)) { int b = 6; bool le = x < q.L + b, ri = x >= q.R - b, up = y < q.T + b, lo = y >= q.B - b; int hit = up ? (le ? 13 : ri ? 14 : 12) : lo ? (le ? 16 : ri ? 17 : 15) : le ? 10 : ri ? 11 : 0; if (hit != 0) { done = true; return new IntPtr(hit); } }
            var f = (FrameworkElement)Content; Point p = f.PointFromScreen(new Point(x, y)); if (p.Y < 0 || p.Y > Bar) return IntPtr.Zero; var on = f.InputHitTest(p) as DependencyObject; for (; on != null && on != f; on = VisualTreeHelper.GetParent(on)) if (on is SetTap || on is PaintDot) return IntPtr.Zero; done = true; return new IntPtr(2);
        }
        // A window of its own beside the apps, such as Properties.
        public static void Extra(DeskApp a) { new DeskWindow(a, "") { id = null }.Begin(); }
        public static void Save() { foreach (var w in open.Values.ToList()) w.app.Leave(); }
        public static void Pictures()
        {
            string d = Path.Combine(App.outDir, "notes-example"); Directory.CreateDirectory(d); File.WriteAllText(Path.Combine(d, "a.txt"), "Shopping\r\nMilk\r\nBread"); File.WriteAllText(Path.Combine(d, "b.txt"), "Ideas for the weekend\r\nFilm night"); var p = new PaintApp(); p.Example(); var c = new CalcApp(); c.Put("12*(7+3)"); c.Equal();
            foreach (var a in new DeskApp[] { new NotesApp(d), p, c }) { var root = new Border { Width = a.Size.Width, Height = a.Size.Height, Background = Ui.B(235, 20, 22, 29), Child = Frame(a, null, null, null) }; System.Windows.Documents.TextElement.SetForeground(root, Ui.White); App.Shoot(root, a.Size.Width, a.Size.Height, "app-" + a.Name.ToLowerInvariant()); }
            Check();
        }
        static bool Pours() { var p = new PaintApp(); p.Example(); int n = p.Count; bool a = p.Pour(new Point(5, 5), Colors.Red); return a && p.Count == n + 1 && !p.Pour(new Point(-4, 5), Colors.Red); }
        static void Locks(Action<string, bool> ok)
        {
            string d = Path.Combine(App.outDir, "notes-locked"); var a = new NotesApp(d); a.New(); a.Text = "Secret plan\r\nvery secret"; a.Toggle(); bool asked = a.Gate; a.Answer("ab", "ab"); bool shortNo = a.Gate; a.Answer("abcd", "abce"); bool other = a.Gate; a.Answer("test-word", "test-word"); string f = Directory.GetFiles(d).Single(); ok("locking asks for a new password twice", asked && shortNo && other && !a.Gate && a.Locked && f.EndsWith(".locked")); ok("nothing readable on the disk", Encoding.UTF8.GetString(File.ReadAllBytes(f)).IndexOf("ecret", StringComparison.Ordinal) < 0); a.Text += "\r\nmore"; a.Leave();
            var b = new NotesApp(d); ok("closed: not shown or found", b.Text == "" && b.Shown == 1); b.Find("secret"); ok("search does not give it away", b.Shown == 0); b.Find(""); byte[] raw = File.ReadAllBytes(f), salt = NoteLock.SaltOf(raw); ok("right password only", NoteLock.Open(raw, NoteLock.Key("test-word", salt)) == "Secret plan\r\nvery secret\r\nmore" && NoteLock.Open(raw, NoteLock.Key("Test-word", salt)) == null); raw[40] ^= 1; ok("a changed file is noticed", NoteLock.Open(raw, NoteLock.Key("test-word", salt)) == null); a.Toggle(); ok("the lock comes off", !a.Locked && Directory.GetFiles(d).Single().EndsWith(".txt"));
            string t = Path.Combine(App.outDir, "win.txt"); File.WriteAllBytes(t, Encoding.Default.GetBytes("caf\u00E9\n2")); var n = new NotesApp(Path.Combine(App.outDir, "notes-out")); bool op = n.OpenFile(t); string was = n.Text; n.Text += "\r\n3"; n.Save(); ok("text file keeps alphabet and line ends", op && was == "caf\u00E9\n2" && File.ReadAllBytes(t).SequenceEqual(Encoding.Default.GetBytes("caf\u00E9\n2\n3"))); n.Text += "x"; n.Leave(); ok("unsaved file becomes a note, file untouched", Directory.GetFiles(Path.Combine(App.outDir, "notes-out")).Length == 1 && File.ReadAllBytes(t).Length == 8); File.WriteAllBytes(t, new byte[] { 1, 0, 2 }); ok("not a text: refused", !n.OpenFile(t));
            var g = new NotesApp(d); g.Toggle(); var root = new Border { Width = 820, Height = 560, Background = Ui.B(235, 20, 22, 29), Child = Frame(g, null, null, null) }; System.Windows.Documents.TextElement.SetForeground(root, Ui.White); App.Shoot(root, 820, 560, "app-notes-lock");
        }
        static void Check()
        {
            var o = new StringBuilder(); int bad = 0; Action<string, bool> ok = (n, r) => { if (!r) bad++; o.AppendLine((r ? "ok    " : "FAIL  ") + n); }; Func<string, string> s = CalcApp.Solve;
            ok("sums", s("2+3*4") == "14" && s("(2+3)*4") == "20" && s("-5+2") == "-3" && s("2^3^2") == "512" && s("50%") == "0.5" && s("0.1+0.2") == "0.3" && s("7/2") == "3.5" && s("2*-3") == "-6"); ok("wrong sums give no answer", s("1/0") == null && s("2+") == null && s("(3") == null && s("") == null && s("2 3") == null && s("a") == null);
            string d = Path.Combine(App.outDir, "notes-check"); var a = new NotesApp(d); a.New(); a.Text = "First\r\nhello"; a.Leave(); a.New(); a.Text = "Second"; a.Leave(); ok("notes are kept", Directory.GetFiles(d, "*.txt").Length == 2); var b = new NotesApp(d); ok("newest first", b.Text == "Second"); b.Find("hello"); ok("found by its text", b.Shown == 1); b.Find(""); b.Delete(); ok("a deleted note can come back", Directory.GetFiles(d, "*.txt").Length == 1 && Directory.GetFiles(Path.Combine(d, "deleted")).Length == 1);
            var p = new PaintApp(); p.Example(); int n0 = p.Count; p.Clear(); int n1 = p.Count; p.Undo(); ok("paint: clear and undo", n0 > 0 && n1 == 0 && p.Count == n0); p.Redo(); ok("paint: redo", p.Count == 0); p.Undo(); var fr = new PaintApp(); fr.Use("box"); fr.Clear(); ok("paint: fill stays inside", Pours()); string f = Path.Combine(App.outDir, "drawing.png"); p.Write(f); ok("paint: picture saved", new FileInfo(f).Length > 500);
            string pd = Path.GetDirectoryName(f); p.Write(Path.Combine(pd, "zz.png")); File.WriteAllText(Path.Combine(pd, "zzz.png"), "no picture"); var v = new PhotosApp(f); int all = v.Count; ok("photos: opens and steps", v.Shown && v.File1 == Path.GetFullPath(f) && all >= 3); v.Load(Path.Combine(pd, "zz.png")); v.Step(1); ok("photos: a broken file does no harm", !v.Shown); v.Step(-1); ok("photos: and goes on", v.Shown && PhotosApp.Is("a.JPG") && !PhotosApp.Is("a.exe") && !PhotosApp.Is(null)); var vr = new Border { Width = 1040, Height = 720, Background = Ui.B(235, 20, 22, 29), Child = Frame(v, null, null, null) }; System.Windows.Documents.TextElement.SetForeground(vr, Ui.White); App.Shoot(vr, 1040, 720, "app-photos"); string cu = "0000010004000000000000000000F0410000204200004842000048420000A0420000A0420000B4420000C842" + new string('0', 80), cq = PaceMode.Curve(cu, 45, 30, 65, 40, 80, 80, 88, 100); string sp, sr; ok("startup apps leads to the task manager", SetRoute.To("ms-settings:startupapps", null, out sp, out sr) && SettingsHub.Boots(sp, sr) && SettingsHub.Boots("startup", null) && !SettingsHub.Boots("apps", "Installed apps")); Locks(ok); DeskBox.Check(ok); ok("fan curve keeps its shape", cq != null && cq.Length == cu.Length && cq.StartsWith("000001000400000000000000" + "00003442" + "0000F041") && PaceMode.Curve(cu, 30, 40, 50, 50, 80, 80, 90, 100) == cu && PaceMode.Curve("xyz", 1) == null);
            ok("says exactly what changed", PaceMode.Changes(new ModeState { Light = 30, Cpu = 100, Watt = 350, Fan = false }, new ModeState { Light = 10, Cpu = 60, Watt = 175, Fan = true }) == "Brightness 30 \u2192 10%  \u00B7  Processor limit 100 \u2192 60%  \u00B7  Graphics card limit 350 \u2192 175 W  \u00B7  Its fan: quiet" && PaceMode.Changes(new ModeState(), new ModeState()) == "" && PaceMode.Admin("x") == 2); ok("dimming", Dim.Alpha(100) == 0 && Dim.Alpha(0) <= 220 && Dim.Alpha(0) >= 180 && Dim.Alpha(50) > 0 && Dim.Alpha(-5) == Dim.Alpha(0)); o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); File.WriteAllText(Path.Combine(App.outDir, "desk-check.txt"), o.ToString());
        }
    }
    abstract class DeskApp
    {
        public string Name = ""; public Size Size = new Size(820, 560), Least = new Size(420, 320); public FrameworkElement Body; public virtual void Tools(DockPanel top) { } public virtual bool Key(Key k, ModifierKeys m) { return false; } public virtual void Focus() { } public virtual void Leave() { }
        protected static SetTap Tool(DockPanel top, string glyph, string tip, Action go) { var b = SetTap.Glyph(glyph, tip, go, 14); b.VerticalAlignment = VerticalAlignment.Center; b.Margin = new Thickness(0, 0, 4, 0); top.Children.Add(b); return b; }
        protected static TextBox Box(double size) { return new TextBox { Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Ui.White, CaretBrush = Ui.White, FontSize = size, FontFamily = Ui.Font, FocusVisualStyle = null, SelectionBrush = Ui.B(255, 120, 150, 230) }; }
        protected static Border Card(UIElement e) { return new Border { CornerRadius = new CornerRadius(12), Background = Ui.B(16, 255, 255, 255), Child = e }; }
    }

    class CalcApp : DeskApp
    {
        readonly TextBlock line = Ui.T("", 15, Ui.Dim, false), big = Ui.T("0", 38, null, false); string sum = ""; bool done;
        public CalcApp()
        {
            Name = "Calculator"; Size = new Size(340, 500); Least = new Size(300, 440); line.HorizontalAlignment = big.HorizontalAlignment = HorizontalAlignment.Right; line.Height = 22; big.TextTrimming = TextTrimming.CharacterEllipsis; var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4, Margin = new Thickness(10, 0, 10, 10) };
            foreach (string s in new[] { "C", "(", ")", "÷", "7", "8", "9", "×", "4", "5", "6", "−", "1", "2", "3", "+", "%", "0", ".", "=" }) { string k = s; bool number = char.IsDigit(k[0]) || k == ".", main = k == "="; var t = Ui.T(k, 19, main ? Ui.B(255, 18, 20, 27) : null, false); t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; Brush rest = main ? new SolidColorBrush(Color.FromRgb(168, 196, 255)) : Ui.B((byte)(number ? 26 : 12), 255, 255, 255); var b = new Border { CornerRadius = new CornerRadius(12), Margin = new Thickness(4), Background = rest, Child = t }; b.MouseEnter += delegate { b.Opacity = 0.78; }; b.MouseLeave += delegate { b.Opacity = 1; }; b.MouseLeftButtonUp += delegate { Press(k); }; g.Children.Add(b); }
            var top = Ui.Col(line, big); top.Margin = new Thickness(20, 4, 20, 14); var all = new DockPanel { Background = Ui.Clear, Focusable = true, FocusVisualStyle = null }; DockPanel.SetDock(top, System.Windows.Controls.Dock.Top); all.Children.Add(top); all.Children.Add(g); all.PreviewTextInput += delegate(object s, TextCompositionEventArgs e) { foreach (char c in e.Text) { string k = c == '*' || c == 'x' ? "×" : c == '/' ? "÷" : c == '-' ? "−" : c == ',' ? "." : c.ToString(); if ("0123456789.+−×÷()%^=".Contains(k)) Press(k); } e.Handled = true; }; Body = all;
        }
        public override void Tools(DockPanel top) { Tool(top, "\uE8C8", "Copy the answer (Ctrl+C)", Copy); }
        void Copy() { try { Clipboard.SetText(big.Text); } catch (Exception) { } }
        void Press(string k) { if (k == "=") Equal(); else if (k == "C") { sum = ""; done = false; line.Text = ""; Paint(); } else Put(k); }
        public void Put(string k) { if (done && k.Length == 1 && (char.IsDigit(k[0]) || k == "." || k == "(")) { sum = ""; } done = false; sum += k; line.Text = ""; Paint(); }
        void Paint() { big.Text = sum == "" ? "0" : sum; big.FontSize = sum.Length > 26 ? 18 : sum.Length > 16 ? 24 : sum.Length > 11 ? 30 : 38; }
        public void Equal() { string a = Solve(sum); if (sum == "") return; if (a == null) { line.Text = "That sum is not complete"; return; } line.Text = sum + " ="; sum = a; Paint(); done = true; }
        public override bool Key(Key k, ModifierKeys m) { if (k == System.Windows.Input.Key.Enter) { Equal(); return true; } if (k == System.Windows.Input.Key.Back) { if (sum != "") sum = sum.Substring(0, sum.Length - 1); done = false; line.Text = ""; Paint(); return true; } if (k == System.Windows.Input.Key.Escape || k == System.Windows.Input.Key.Delete) { Press("C"); return true; } if (m == ModifierKeys.Control && k == System.Windows.Input.Key.C) { Copy(); return true; } return false; }
        public override void Focus() { Body.Focus(); }
        // null = not a sum
        internal static string Solve(string s)
        {
            s = (s ?? "").Replace("×", "*").Replace("÷", "/").Replace("−", "-"); int i = 0; Func<double> add = null, mul = null, pow = null, one = null; Action skip = () => { while (i < s.Length && s[i] == ' ') i++; };
            one = () => { skip(); if (i >= s.Length) throw new FormatException(); double v; if (s[i] == '(') { i++; v = add(); skip(); if (i >= s.Length || s[i] != ')') throw new FormatException(); i++; } else { int a = i; while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.')) i++; v = double.Parse(s.Substring(a, i - a), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture); } skip(); while (i < s.Length && s[i] == '%') { v /= 100; i++; skip(); } return v; };
            pow = () => { skip(); if (i < s.Length && (s[i] == '-' || s[i] == '+')) { bool n = s[i++] == '-'; double v = pow(); return n ? -v : v; } double b = one(); skip(); if (i < s.Length && s[i] == '^') { i++; return Math.Pow(b, pow()); } return b; };
            mul = () => { double v = pow(); while (true) { skip(); if (i >= s.Length || s[i] != '*' && s[i] != '/') return v; bool t = s[i++] == '*'; double r = pow(); v = t ? v * r : v / r; } }; add = () => { double v = mul(); while (true) { skip(); if (i >= s.Length || s[i] != '+' && s[i] != '-') return v; bool p = s[i++] == '+'; double r = mul(); v = p ? v + r : v - r; } };
            if (s.Length > 300) return null; try { double v = add(); skip(); if (i < s.Length || double.IsNaN(v) || double.IsInfinity(v)) return null; return v.ToString("G12", CultureInfo.InvariantCulture); } catch (FormatException) { return null; } catch (OverflowException) { return null; }
        }
    }

    // For a monitor that ignores the brightness command: a black, see-through sheet over that screen. Clicks pass, and screenshots do not show it.
    static class Dim
    {
        [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr h, uint a); static readonly Dictionary<string, Window> sheets = new Dictionary<string, Window>();
        // WPF takes the see-through property away from a window that it draws itself. Without it this layer would be solid black, so it is held on to, and looked after before anybody sees it.
        [StructLayout(LayoutKind.Sequential)] struct STYLES { public uint Old, New; } [DllImport("user32.dll")] static extern bool GetLayeredWindowAttributes(IntPtr h, out uint k, out byte a, out uint f);
        static IntPtr Layer(IntPtr h, int m, IntPtr w, IntPtr l, ref bool done) { if (m == 0x7C && w.ToInt64() == -20) { var x = (STYLES)Marshal.PtrToStructure(l, typeof(STYLES)); x.New |= 0x80000 | 0x20 | 0x80 | 0x8000000; Marshal.StructureToPtr(x, l, false); done = true; } return IntPtr.Zero; }
        static bool Clear(IntPtr h) { uint k, f; byte a; return (N.GetLong(h, -20).ToInt64() & 0x80000) != 0 && GetLayeredWindowAttributes(h, out k, out a, out f) && a == 0; }
        internal static int Alpha(int percent) { return (int)Math.Round((100 - Math.Max(0, Math.Min(100, percent))) * 2.1); }
        public static void Set(string dev, RECT r, int percent) { Set(dev, r, percent, 0); }
        // ms: how long it takes to get there. The layer is one even colour, so Windows only has to be told how much of it: that costs nothing.
        public static void Set(string dev, RECT r, int percent, int ms)   // UI thread
        {
            Window w; sheets.TryGetValue(dev, out w); if (Alpha(percent) == 0) { if (w == null) return; if (ms > 0) { Glide(dev, w, 0, ms); return; } fades.Remove(dev); sheets.Remove(dev); much.Remove(w); w.Close(); return; }
            if (w == null)
            {
                w = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, Background = Brushes.Black, ShowInTaskbar = false, ShowActivated = false, Topmost = true, IsHitTestVisible = false, Focusable = false, Title = "Halo dimmer", Left = -32000, Top = -32000, Width = 10, Height = 10 }; IntPtr h = new WindowInteropHelper(w).EnsureHandle(); N.SetLong(h, -20, new IntPtr(N.GetLong(h, -20).ToInt64() | 0x20 | 0x80 | 0x8000000)); HwndSource.FromHwnd(h).AddHook(Layer); N.Alpha(h, 0); SetWindowDisplayAffinity(h, 0x11); w.Show(); N.Alpha(h, 0); if (!Clear(h)) { Log.Write("dimmer: Windows does not let it be see-through, left out"); w.Close(); return; } sheets[dev] = w; much[w] = 0;
            }
            if (ms > 0) Glide(dev, w, Alpha(percent), ms); else { fades.Remove(dev); Much(w, Alpha(percent)); } N.SetWindowPos(new WindowInteropHelper(w).Handle, new IntPtr(-1), r.L, r.T, r.W, r.H, N.NOACTIVATE);
        }
        static readonly Dictionary<Window, int> much = new Dictionary<Window, int>(); static void Much(Window w, int a) { much[w] = a; N.Alpha(new WindowInteropHelper(w).Handle, (byte)a); }
        class Step { public Window W; public double From, To; public long At; public int Ms; } static readonly Dictionary<string, Step> fades = new Dictionary<string, Step>(); static DispatcherTimer beat;
        static void Glide(string dev, Window w, int alpha, int ms)
        {
            fades[dev] = new Step { W = w, From = much.ContainsKey(w) ? much[w] : 0, To = alpha, At = System.Diagnostics.Stopwatch.GetTimestamp(), Ms = ms }; if (beat == null) { beat = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(15) }; beat.Tick += delegate { Beat(); }; } beat.Start();
        }
        static void Beat()
        {
            foreach (var x in fades.ToList()) { Step s = x.Value; double k = Math.Min(1, (System.Diagnostics.Stopwatch.GetTimestamp() - s.At) * 1000.0 / System.Diagnostics.Stopwatch.Frequency / s.Ms); Much(s.W, (int)Math.Round(s.From + (s.To - s.From) * (k * k * (3 - 2 * k)))); if (k < 1) continue; fades.Remove(x.Key); if (s.To <= 0) { sheets.Remove(x.Key); much.Remove(s.W); s.W.Close(); } } if (fades.Count == 0) beat.Stop();
        }
        public static void Begin() { if (App.Preview) return; Again(); Microsoft.Win32.SystemEvents.DisplaySettingsChanged += delegate { Application.Current.Dispatcher.BeginInvoke(new Action(delegate { fades.Clear(); much.Clear(); foreach (var w in sheets.Values.ToList()) w.Close(); sheets.Clear(); Again(); })); }; }
        static void Again() { if (Config.Now.Dimmed != null && Config.Now.Dimmed.Values.Any(v => v < 100)) Bright.Again(); }
    }
}

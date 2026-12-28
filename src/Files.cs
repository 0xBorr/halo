using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;

namespace Halo
{
    // Halo's file manager. path: a folder (or a file, which is then shown selected), or null for the home view.
    public static class Files
    {
        public static void Open(string path)
        {
            var app = Application.Current; if (app == null || App.Preview) return; if (!app.Dispatcher.CheckAccess()) { app.Dispatcher.BeginInvoke(new Action(delegate { Open(path); })); return; }
            if (!Parts.On("files")) { Takeover.ToWindows(path); return; }
            try { new FilesWindow(path).Appear(); } catch (Exception e) { Log.Write("files: " + e); }
        }
        // The window used last comes to the front; opens one when there is none.
        public static void Show() { var w = FilesApp.Windows.LastOrDefault(); if (w == null) { Open(null); return; } if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal; w.Activate(); N.Focus(new WindowInteropHelper(w).Handle); }
        public static bool Owns(IntPtr h) { return FilesApp.Windows.Any(w => w.H == h); }
        public static void Finish() { FileOps.Finish(); }   // waits for copies that are still going
    }

    public class Place { public string Name, Path, Icon; public Place() { } public Place(string n, string p, string i) { Name = n; Path = p; Icon = i; } }
    public class FileDrive { public string Root, Label = ""; public uint Kind; public double Total, Free; }
    public class FilesState
    {
        public double W { get; set; } public double H { get; set; } public string View { get; set; } public string Sort { get; set; } public bool Desc { get; set; } public bool Hidden { get; set; } public bool Details { get; set; } public List<string> Last { get; set; } public List<string> Pins { get; set; } public List<string> StarFiles { get; set; }   // favourites: folders and files
        public FilesState() { W = 1080; H = 700; View = "list"; Sort = "name"; Last = new List<string>(); Pins = new List<string>(); StarFiles = new List<string>(); }
    }

    // What all file windows share.
    public static class FilesApp
    {
        [DllImport("shell32.dll")] static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid g, uint f, IntPtr t, out IntPtr p);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool GetDiskFreeSpaceExW(string p, out ulong free, out ulong total, out ulong all);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool GetVolumeInformationW(string p, StringBuilder n, int c, IntPtr a, IntPtr b, IntPtr d, IntPtr e, int f);
        [DllImport("kernel32.dll")] static extern uint GetLogicalDrives();
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateFileW(string n, uint a, uint s, IntPtr x, uint d, uint f, IntPtr t);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll")] static extern bool DeviceIoControl(IntPtr h, uint c, byte[] i, int ni, byte[] o, int no, out int n, IntPtr x);

        static FilesState state; public static readonly List<FilesWindow> Windows = new List<FilesWindow>(); public static int Open { get { return Windows.Count; } } public static event Action PinsChanged; static List<Place> places; public static List<FileDrive> TestDrives; public static List<FileItem> TestRecent; public static FilesShell TestShell;
        static string FileName { get { return System.IO.Path.Combine(Config.Dir, "files.json"); } }
        public static FilesState State
        {
            get { if (state != null) return state; state = new FilesState(); if (App.Preview) return state; try { if (File.Exists(FileName)) state = new JavaScriptSerializer().Deserialize<FilesState>(File.ReadAllText(FileName)) ?? state; } catch (Exception e) { Log.Write("files.json: " + e.Message); } if (state.Last == null) state.Last = new List<string>(); if (state.Pins == null) state.Pins = new List<string>(); if (state.StarFiles == null) state.StarFiles = new List<string>(); return state; }
        }
        public static void Save() { if (App.Preview || state == null) return; try { string t = FileName + ".tmp"; File.WriteAllText(t, new JavaScriptSerializer().Serialize(state)); if (File.Exists(FileName)) File.Replace(t, FileName, null); else File.Move(t, FileName); } catch (Exception e) { Log.Write("files.json: " + e.Message); } }
        public static void Seen(string p) { State.Last.RemoveAll(x => Fp.Same(x, p)); State.Last.Insert(0, p); if (State.Last.Count > 20) State.Last.RemoveAt(20); Soon(); }
        static DispatcherTimer soon; static void Soon() { if (App.Preview) return; if (soon == null) { soon = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) }; soon.Tick += delegate { soon.Stop(); Save(); }; } soon.Stop(); soon.Start(); }   // also kept when the PC goes off with a window open
        public static bool Pinned(string p) { return p != null && State.Pins.Concat(State.StarFiles).Any(x => Fp.Same(x, p)); }
        public static void Pin(string p, bool on, bool file) { State.Pins.RemoveAll(x => Fp.Same(x, p)); State.StarFiles.RemoveAll(x => Fp.Same(x, p)); if (on) (file ? State.StarFiles : State.Pins).Add(p); Save(); if (PinsChanged != null) PinsChanged(); }
        public static IEnumerable<FilesPane> Panes() { if (TestShell != null) return TestShell.Panes.ToList(); return Windows.SelectMany(w => w.Shell.Panes).ToList(); }
        public static void Tell(FilesPane p, string s, bool undo) { var l = Panes().ToList(); if (!l.Contains(p)) p = l.FirstOrDefault(); if (p != null) p.Toast(s, undo); else Log.Write("files: " + s); }

        public static List<Place> Places
        {
            get
            {
                if (places != null) return places; var l = new List<Place>(); Action<string, Environment.SpecialFolder, string> add = delegate(string n, Environment.SpecialFolder f, string i) { string p = Environment.GetFolderPath(f, Environment.SpecialFolderOption.DoNotVerify); if (!string.IsNullOrEmpty(p)) l.Add(new Place(n, p, i)); };
                add("Desktop", Environment.SpecialFolder.DesktopDirectory, "\uE8FC"); add("Documents", Environment.SpecialFolder.MyDocuments, "\uE8A5"); IntPtr d; if (SHGetKnownFolderPath(new Guid("374DE290-123F-4565-9164-39C4925E467B"), 0x4000, IntPtr.Zero, out d) == 0) { l.Add(new Place("Downloads", Marshal.PtrToStringUni(d), "\uE896")); Sh.CoTaskMemFree(d); }
                add("Pictures", Environment.SpecialFolder.MyPictures, "\uE91B"); add("Music", Environment.SpecialFolder.MyMusic, "\uE8D6"); add("Videos", Environment.SpecialFolder.MyVideos, "\uE714"); return places = l;
            }
            set { places = value; }
        }
        public static string NameOf(string p) { foreach (Place x in Places) if (Fp.Same(x.Path, p)) return x.Name; return Fp.Name(p); }

        // ---- drives: the letters at once, names and sizes as each drive answers
        public static List<FileDrive> Drives() { if (TestDrives != null) return TestDrives; var l = new List<FileDrive>(); uint m = GetLogicalDrives(); for (int i = 0; i < 26; i++) if ((m >> i & 1) != 0) { string r = (char)('A' + i) + ":\\"; l.Add(new FileDrive { Root = r, Kind = Fp.Kind(r) }); } return l; }
        public static void Fill(FileDrive d, Action done)
        {
            if (TestDrives != null) { done(); return; } var ui = Dispatcher.CurrentDispatcher; new Thread(delegate() { try { Fp.Quiet(); ulong f, t, a; var n = new StringBuilder(260); if (GetVolumeInformationW(d.Root, n, 260, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0)) d.Label = n.ToString(); if (GetDiskFreeSpaceExW(d.Root, out f, out t, out a)) { d.Free = f; d.Total = t; } ui.BeginInvoke(done); } catch { } }) { IsBackground = true, Name = "drive size" }.Start();
        }
        public static double Free(string p) { ulong f, t, a; return GetDiskFreeSpaceExW(Fp.Long(p.EndsWith("\\") ? p : p + "\\"), out f, out t, out a) ? (double)f : -1; }
        // Built-in drives only: watching a folder keeps it in use, which would stop a USB drive from being removed safely.
        static readonly Dictionary<string, bool> steady = new Dictionary<string, bool>();
        public static bool Steady(string p)
        {
            if (p.StartsWith("\\\\")) return false; string r = Fp.Root(p); bool b; lock (steady) if (steady.TryGetValue(r, out b)) return b; b = false;
            if (Fp.Kind(r) == 3) { IntPtr h = CreateFileW("\\\\.\\" + r.Substring(0, 2), 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero); if (h != new IntPtr(-1)) { var o = new byte[1024]; int n; if (DeviceIoControl(h, 0x2D1400, new byte[12], 12, o, 1024, out n, IntPtr.Zero) && n >= 32) { int bus = BitConverter.ToInt32(o, 28); b = o[10] == 0 && bus != 7 && bus != 12 && bus != 13 && bus != 4; } CloseHandle(h); } }
            lock (steady) steady[r] = b; return b;
        }
        public static void DrivesChanged() { lock (steady) steady.Clear(); }

        // ---- files that were cut look faded until they are pasted or something else is copied
        static HashSet<string> cut; static uint cutStamp;
        public static void SetCut(string[] l) { cut = l == null ? null : new HashSet<string>(l, StringComparer.OrdinalIgnoreCase); cutStamp = Sh.GetClipboardSequenceNumber(); foreach (FilesPane p in Panes()) p.Recut(); }
        public static HashSet<string> CutNow() { if (cut != null && Sh.GetClipboardSequenceNumber() != cutStamp) cut = null; return cut; }

        public static TextBox Box() { return new TextBox { Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Ui.White, CaretBrush = Brushes.White, SelectionBrush = Ui.B(255, 120, 156, 236), FontFamily = Ui.Font, FontSize = 13, Padding = new Thickness(0), VerticalContentAlignment = VerticalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, ContextMenu = null, FocusVisualStyle = null, UndoLimit = 50 }; }

        // The last window closed: nothing keeps running and the memory goes back.
        public static void Rest() { if (Windows.Count > 0) return; FileImages.Clear(); places = null; var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) }; t.Tick += delegate { t.Stop(); if (Windows.Count == 0) { FileImages.Clear(); GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); } }; t.Start(); }
        static ImageSource icon; public static ImageSource Icon { get { if (icon != null) return icon; var v = new DrawingVisual(); using (var d = v.RenderOpen()) d.DrawImage(FileArt.Folder, new Rect(0, 0, 64, 64)); var b = new RenderTargetBitmap(64, 64, 96, 96, PixelFormats.Pbgra32); b.Render(v); b.Freeze(); return icon = b; } }
    }

    // An ordinary window (resizable, in Alt+Tab, tiled by Halo like any program) with Halo's glass and its own title bar.
    public class FilesWindow : Window
    {
        [StructLayout(LayoutKind.Sequential)] struct BLUR { public int Flags; public bool On; public IntPtr Rgn; public bool Max; }
        [DllImport("dwmapi.dll")] static extern int DwmEnableBlurBehindWindow(IntPtr h, ref BLUR b);
        [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int l, int t, int r, int b);
        public IntPtr H; public readonly FilesShell Shell; readonly Grid frame = new Grid(); readonly DispatcherTimer drives = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        public FilesWindow(string path)
        {
            FilesState s = FilesApp.State; Title = "Files"; Width = Math.Max(480, s.W); Height = Math.Max(360, s.H); MinWidth = 440; MinHeight = 320; WindowStartupLocation = WindowStartupLocation.Manual; ShowInTaskbar = true; AllowsTransparency = false; Background = Brushes.Transparent; Icon = FilesApp.Icon;
            FontFamily = Ui.Font; Foreground = Ui.White; UseLayoutRounding = true; TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display); ToolTipService.SetInitialShowDelay(this, 600);
            WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 42, CornerRadius = new CornerRadius(0), GlassFrameThickness = new Thickness(0, 1, 0, 0), ResizeBorderThickness = new Thickness(6), UseAeroCaptionButtons = false });
            Shell = new FilesShell(this); frame.Children.Add(Shell); Content = frame; Shell.Tab(path, true); drives.Tick += delegate { drives.Stop(); FilesApp.DrivesChanged(); Shell.Side.Load(); };
        }
        public void Appear()
        {
            Mon m = App.Tiler != null ? App.Tiler.MouseMon() : N.Monitors()[0]; double k = m.Scale; Width = Math.Min(Width, m.Work.W / k - 24); Height = Math.Min(Height, m.Work.H / k - 24); int step = FilesApp.Windows.Count % 6 * 26; new WindowInteropHelper(this).EnsureHandle();
            int w = (int)(Width * k), h = (int)(Height * k), x = Math.Min(m.Work.R - w, m.Work.L + (m.Work.W - w) / 2 + step), y = Math.Min(m.Work.B - h, m.Work.T + (m.Work.H - h) / 2 + step); N.SetWindowPos(H, IntPtr.Zero, x, y, w, h, N.NOZORDER | N.NOACTIVATE); Show(); Activate(); N.Focus(H); Shell.Now.View.Focus();
        }
        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e); H = new WindowInteropHelper(this).Handle; Tiler.Own.Add(H); if (!FilesApp.Windows.Contains(this)) FilesApp.Windows.Add(this); var src = HwndSource.FromHwnd(H); src.CompositionTarget.BackgroundColor = Colors.Transparent; N.Attr(H, 20, 1); N.Attr(H, 33, Themes.Corner);
            IntPtr r = CreateRectRgn(0, 0, -1, -1); var b = new BLUR { Flags = 3, On = true, Rgn = r }; DwmEnableBlurBehindWindow(H, ref b); N.DeleteObject(r); N.Glass(H, 0xD41C1614);
            src.AddHook(delegate(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool done) { if (msg == 0x219) { drives.Stop(); drives.Start(); } return IntPtr.Zero; });   // a drive came or went
        }
        // A maximised window hangs over the edges of the screen by its invisible border: keep the contents inside.
        void Edges() { if (WindowState != WindowState.Maximized || H == IntPtr.Zero) { frame.Margin = new Thickness(); return; } var i = new N.MONITORINFOEX { cb = Marshal.SizeOf(typeof(N.MONITORINFOEX)) }; if (!N.GetMonitorInfo(N.MonitorFromWindow(H, 2), ref i)) return; RECT r = N.Rect(H), a = i.Work; double k = VisualTreeScale(); frame.Margin = new Thickness(Math.Max(0, a.L - r.L) / k, Math.Max(0, a.T - r.T) / k, Math.Max(0, r.R - a.R) / k, Math.Max(0, r.B - a.B) / k); }
        double VisualTreeScale() { var s = PresentationSource.FromVisual(this); return s == null ? 1 : s.CompositionTarget.TransformToDevice.M11; }
        protected override void OnStateChanged(EventArgs e) { base.OnStateChanged(e); Shell.Maxed(WindowState == WindowState.Maximized); Dispatcher.BeginInvoke(new Action(Edges)); if (WindowState != WindowState.Minimized && Shell.Now != null) Shell.Now.Wake(); }
        protected override void OnRenderSizeChanged(SizeChangedInfo i) { base.OnRenderSizeChanged(i); if (WindowState == WindowState.Maximized) Edges(); }
        protected override void OnActivated(EventArgs e) { base.OnActivated(e); FilesApp.Windows.Remove(this); FilesApp.Windows.Add(this); if (Shell.Now != null) { Shell.Now.Wake(); Shell.Side.Again(); foreach (FilesPane p in Shell.Panes) p.Recut(); } }
        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e); drives.Stop(); if (WindowState == WindowState.Normal && ActualWidth > 100) { FilesApp.State.W = Math.Round(ActualWidth); FilesApp.State.H = Math.Round(ActualHeight); } Tiler.Own.Remove(H); FilesApp.Windows.Remove(this); Shell.Close(); Content = null; FilesApp.Save(); FilesApp.Rest();
        }
    }

    // Sidebar, tabs and window buttons around the panes. Can be drawn without a window (previews).
    public class FilesShell : Grid
    {
        class Tag1 { public FilesPane Pane; public Border Box, Cross; public TextBlock Text; }
        readonly Window win; readonly ColumnDefinition sideCol = new ColumnDefinition { Width = new GridLength(196) }; public readonly FileSide Side; readonly StackPanel strip = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left }; readonly List<Tag1> tabs = new List<Tag1>(); readonly Grid stage = new Grid(), top = new Grid(); Tag1 now; TextBlock max;
        public FilesPane Now { get { return now == null ? null : now.Pane; } } public IEnumerable<FilesPane> Panes { get { return tabs.Select(t => t.Pane); } } public int Tabs { get { return tabs.Count; } }
        public FilesShell(Window w)
        {
            win = w; ColumnDefinitions.Add(sideCol); ColumnDefinitions.Add(new ColumnDefinition()); if (App.Preview) Background = Ui.B(212, 20, 22, 28); Side = new FileSide(this); Children.Add(new Border { Child = Side, Background = Ui.B(34, 0, 0, 0), BorderBrush = Ui.B(18, 255, 255, 255), BorderThickness = new Thickness(0, 0, 1, 0) });
            var main = new Grid(); main.RowDefinitions.Add(new RowDefinition { Height = new GridLength(42) }); main.RowDefinitions.Add(new RowDefinition()); SetColumn(main, 1); Children.Add(main); main.Children.Add(top); SetRow(stage, 1); main.Children.Add(stage);
            var ctl = Ui.Row(Ctl("\uE921", "Minimise", delegate { win.WindowState = WindowState.Minimized; }), Ctl("\uE922", "Maximise", delegate { win.WindowState = win.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; }), Ctl("\uE8BB", "Close", delegate { win.Close(); })); max = (TextBlock)((Border)ctl.Children[1]).Child; ctl.Margin = new Thickness(0, 4, 6, 0); ctl.VerticalAlignment = VerticalAlignment.Top; ctl.HorizontalAlignment = HorizontalAlignment.Right;
            var add = Ui.Button(Ui.I("\uE710", 10.5), delegate { Tab(null, true); }, "New tab (Ctrl+T)"); add.Width = 28; add.Height = 28; add.Padding = new Thickness(0); add.Margin = new Thickness(3, 0, 0, 0); WindowChrome.SetIsHitTestVisibleInChrome(add, true); var left = Ui.Row(strip, add); left.HorizontalAlignment = HorizontalAlignment.Left; left.Margin = new Thickness(8, 5, 0, 0); top.Children.Add(left); top.Children.Add(ctl); top.SizeChanged += delegate { Widths(); };
            SizeChanged += delegate { bool slim = ActualWidth < 760; if (slim != Side.Slim) { Side.Slim = slim; sideCol.Width = new GridLength(slim ? 54 : 196); Side.Load(); } }; PreviewKeyDown += Keys; PreviewMouseDown += Buttons; Side.Load();
        }
        Border Ctl(string g, string tip, Action a)
        {
            bool x = g == "\uE8BB"; var bg = new SolidColorBrush(Color.FromArgb(1, 255, 255, 255)); var b = new Border { Child = Ui.I(g, 10), Width = 42, Height = 32, CornerRadius = new CornerRadius(7), Background = bg, ToolTip = tip }; Color hot = x ? Color.FromArgb(225, 226, 72, 82) : Color.FromArgb(34, 255, 255, 255);
            b.MouseEnter += delegate { bg.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(hot, Ui.Ms(110))); }; b.MouseLeave += delegate { bg.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(Color.FromArgb(1, 255, 255, 255), Ui.Ms(190))); }; b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; a(); }; WindowChrome.SetIsHitTestVisibleInChrome(b, true); return b;
        }
        public void Maxed(bool on) { max.Text = on ? "\uE923" : "\uE922"; }
        public bool Awake(FilesPane p) { return p == Now && (win == null || win.WindowState != WindowState.Minimized && win.IsVisible); }

        // ---- tabs
        public void Tab(string path, bool front)
        {
            var t = new Tag1 { Pane = new FilesPane(this) }; t.Text = Ui.T("", 12.5, null, false); t.Text.Margin = new Thickness(8, 0, 6, 0); t.Cross = Ui.Button(Ui.I("\uE8BB", 7.5), delegate { Shut(t); }, "Close tab (Ctrl+W)"); t.Cross.Width = t.Cross.Height = 20; t.Cross.Padding = new Thickness(0); t.Cross.CornerRadius = new CornerRadius(5); var g = new DockPanel(); var ic = new Image { Source = FileArt.Folder, Width = 16, Height = 16, Margin = new Thickness(10, 0, 0, 0) }; DockPanel.SetDock(ic, Dock1.Left); DockPanel.SetDock(t.Cross, Dock1.Right); g.Children.Add(ic); g.Children.Add(t.Cross); g.Children.Add(t.Text);
            t.Box = new Border { Child = g, Height = 32, CornerRadius = new CornerRadius(8), Padding = new Thickness(0, 0, 6, 0), Margin = new Thickness(0, 0, 3, 0), Background = Ui.Clear }; WindowChrome.SetIsHitTestVisibleInChrome(t.Box, true);
            t.Box.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Front(t); }; t.Box.MouseDown += delegate(object s, MouseButtonEventArgs e) { if (e.ChangedButton == MouseButton.Middle) { e.Handled = true; Shut(t); } }; t.Box.MouseEnter += delegate { if (t != now) t.Box.Background = Ui.B(14, 255, 255, 255); }; t.Box.MouseLeave += delegate { if (t != now) t.Box.Background = Ui.Clear; };
            t.Pane.Moved += delegate { Label(t); }; tabs.Insert(now == null ? 0 : tabs.IndexOf(now) + 1, t); strip.Children.Insert(tabs.IndexOf(t), t.Box); t.Pane.Visibility = Visibility.Collapsed; stage.Children.Add(t.Pane); if (front || now == null) Front(t); t.Pane.Go(path); Label(t); Widths(); if (!App.Preview && tabs.Count > 1 && Config.Now.AnimationMs > 0) Ui.Fade(t.Box, 0, 1, 0, 180);
        }
        void Label(Tag1 t) { t.Text.Text = t.Pane.Title; t.Box.ToolTip = t.Pane.Path; if (t != now) return; if (win != null) win.Title = t.Pane.Title; Side.Mark(t.Pane.Path); }
        void Front(Tag1 t)
        {
            if (now == t) return; if (now != null) { now.Pane.Visibility = Visibility.Collapsed; now.Pane.Sleep(); now.Box.Background = Ui.Clear; now.Text.Foreground = Ui.Dim; } now = t; t.Pane.Visibility = Visibility.Visible; t.Box.Background = Ui.B(28, 255, 255, 255); t.Text.Foreground = Ui.White; t.Pane.Resume(); Label(t); if (win != null && win.IsActive) t.Pane.View.Focus(); if (!App.Preview && Config.Now.AnimationMs > 0) Ui.Fade(t.Pane, 0, 1, 0, 160);
        }
        void Shut(Tag1 t) { if (tabs.Count == 1) { if (win != null) win.Close(); return; } int i = tabs.IndexOf(t); if (i < 0) return; if (now == t) Front(tabs[i == tabs.Count - 1 ? i - 1 : i + 1]); tabs.Remove(t); strip.Children.Remove(t.Box); stage.Children.Remove(t.Pane); t.Pane.Close(); Widths(); }
        void Widths() { if (tabs.Count == 0 || top.ActualWidth < 50) return; double w = Ui.Clamp((top.ActualWidth - 190) / tabs.Count - 3, 44, 190); foreach (Tag1 t in tabs) { t.Box.Width = w; t.Cross.Visibility = tabs.Count > 1 && (w > 80 || t == now) ? Visibility.Visible : Visibility.Collapsed; } }

        void Buttons(object s, MouseButtonEventArgs e)
        {
            if (Now == null) return; if (e.ChangedButton == MouseButton.XButton1) { e.Handled = true; Now.Back(); } else if (e.ChangedButton == MouseButton.XButton2) { e.Handled = true; Now.Ahead(); }
            else if (e.ChangedButton == MouseButton.Middle && Now.View.IsMouseOver) { FileItem i = Now.View.ItemAt(e.GetPosition(Now.View)); if (i != null && i.Folder) { e.Handled = true; Tab(i.Path, false); } }
        }
        void Keys(object s, KeyEventArgs e)
        {
            if (Now == null) return; Key k = e.Key == Key.System ? e.SystemKey : e.Key; ModifierKeys m = Keyboard.Modifiers; bool c = m.HasFlag(ModifierKeys.Control), h = m.HasFlag(ModifierKeys.Shift), a = m.HasFlag(ModifierKeys.Alt); if (m.HasFlag(ModifierKeys.Windows) || c && a) return;
            if (c && k == Key.T) Tab(null, true); else if (c && k == Key.W) Shut(now); else if (c && !h && k == Key.N) Files.Open(Now.Path); else if (c && k == Key.Tab) { int i = tabs.IndexOf(now); Front(tabs[(i + (h ? tabs.Count - 1 : 1)) % tabs.Count]); Widths(); } else if (!Now.Press(k, c, h, a, e.IsRepeat)) return; e.Handled = true;
        }
        public void Close() { foreach (Tag1 t in tabs) t.Pane.Close(); tabs.Clear(); now = null; Side.Close(); }
    }

    // The places on the left. One light glides to where you are.
    public class FileSide : DockPanel
    {
        readonly FilesShell shell; readonly StackPanel list = new StackPanel { Margin = new Thickness(8, 0, 8, 10) }; readonly Border glow = new Border { Height = 32, CornerRadius = new CornerRadius(8), Background = Ui.B(36, 168, 196, 255), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(8, 0, 8, 0), Opacity = 0 }; readonly TranslateTransform at = new TranslateTransform(); readonly List<KeyValuePair<string, FrameworkElement>> rows = new List<KeyValuePair<string, FrameworkElement>>(); string mark = "?"; public bool Slim; int turn; readonly TextBlock title;
        public FileSide(FilesShell s)
        {
            shell = s; title = Ui.T("Files", 14, null, true).At(9, 0, 0, 1); var head = Ui.Row(new Logo(20), title); head.Margin = new Thickness(17, 5, 0, 0); head.Height = 42; SetDock(head, Dock1.Top); Children.Add(head); glow.RenderTransform = at; var g = new Grid(); g.Children.Add(glow); g.Children.Add(list); Children.Add(new SmoothScroll { Content = g }); FilesApp.PinsChanged += Load; list.LayoutUpdated += delegate { if (late) { late = false; Place1(false); } };
        }
        public void Close() { FilesApp.PinsChanged -= Load; }
        public void Load()
        {
            int my = ++turn; title.Visibility = Slim ? Visibility.Collapsed : Visibility.Visible; list.Children.Clear(); rows.Clear(); Add("\uE80F", "Home", null, 0); Gap(); foreach (Place p in FilesApp.Places) Add(p.Icon, p.Name, p.Path, 0);
            if (FilesApp.State.Pins.Count + FilesApp.State.StarFiles.Count > 0) { Gap(); Head("Favourites"); foreach (string p in FilesApp.State.Pins) Add("\uE8B7", FilesApp.NameOf(p), p, 1); foreach (string p in FilesApp.State.StarFiles) One(list, p, true); }
            Gap(); foreach (FileDrive x in FilesApp.Drives()) { FileDrive d = x; var r = Add(d.Kind == 4 ? "\uE968" : d.Kind == 5 ? "\uE958" : d.Kind == 2 ? "\uE88E" : "\uEDA2", d.Root.Substring(0, 2), d.Root, 0); FilesApp.Fill(d, delegate { if (my == turn) Usage(r, d); }); } list.Children.Add(lately); Lately(); late = true; Place1(false);
        }
        // ---- the last few files and folders, at the bottom so that nothing above them moves
        readonly StackPanel lately = new StackPanel(); DateTime asked = DateTime.MinValue; int ask;
        public void Again() { if ((DateTime.Now - asked).TotalSeconds > 20) Lately(); }
        void Lately()
        {
            asked = DateTime.Now; int my = ++ask; if (Slim) { lately.Children.Clear(); return; }
            FileRecent.Load(4, 3, delegate(List<FileItem> files, List<FileItem> folders) { if (my != ask || Slim) return; lately.Children.Clear(); if (files.Count + folders.Count == 0) return; Gap(lately); Head(lately, "Recent"); foreach (FileItem i in folders) One(lately, i.Path, false); foreach (FileItem i in files) One(lately, i.Path, true); });
        }
        void Head(string s) { Head(list, s); }
        void Head(Panel to, string s) { if (!Slim) to.Children.Add(Ui.T(s, 11.5, Ui.Dim, true).At(11, 0, 0, 5)); }
        // A favourite file, or something recent. No glow: that is for the places themselves.
        void One(Panel to, string path, bool file)
        {
            string name = file ? Fp.Name(path) : FilesApp.NameOf(path); var i = Ui.I(file ? "\uE8A5" : "\uE8B7", 13.5); i.Width = 18; i.TextAlignment = TextAlignment.Center; i.Foreground = Ui.B(170, 206, 220, 250); var t = Ui.T(name, 12.5, null, false); t.Margin = new Thickness(11, 0, 0, 1); var g = new DockPanel(); SetDock(i, Dock1.Left); g.Children.Add(i); if (!Slim) g.Children.Add(t);
            Action open = delegate { if (file) shell.Now.Open(new FileItem { Dir = Fp.Parent(path), Name = Fp.Name(path) }); else { shell.Now.Go(path); shell.Now.View.Focus(); } }; var b = Ui.Button(g, open, path); b.Height = 30; b.CornerRadius = new CornerRadius(8); b.Padding = new Thickness(10, 0, 8, 0); b.Margin = new Thickness(0, 0, 0, 1); to.Children.Add(b); b.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; FileHome.Menu(shell.Now, path, file); };
        }
        bool late; void Gap() { Gap(list); } void Gap(Panel list) { list.Children.Add(new Border { Height = 1, Background = Ui.B(20, 255, 255, 255), Margin = new Thickness(Slim ? 8 : 10, 8, Slim ? 8 : 10, 8) }); }
        Border Add(string icon, string name, string path, int pin)
        {
            var i = Ui.I(icon, 14.5); i.Width = 18; i.TextAlignment = TextAlignment.Center; i.Foreground = Ui.B(205, 206, 220, 250); var t = Ui.T(name, 13, null, false); t.Margin = new Thickness(11, 0, 0, 1); var g = new DockPanel(); SetDock(i, Dock1.Left); g.Children.Add(i); if (!Slim) g.Children.Add(t); var b = Ui.Button(g, delegate { shell.Now.Go(path); shell.Now.View.Focus(); }, Slim ? name : path); b.Height = 32; b.CornerRadius = new CornerRadius(8); b.Padding = new Thickness(10, 0, 8, 0); b.Margin = new Thickness(0, 0, 0, 1); list.Children.Add(b); rows.Add(new KeyValuePair<string, FrameworkElement>(path, b));
            b.MouseDown += delegate(object s, MouseButtonEventArgs e) { if (e.ChangedButton == MouseButton.Middle) { e.Handled = true; shell.Tab(path, false); } };
            b.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; if (App.Preview) return; var m = new List<MenuEntry> { new MenuEntry("\uE8B4", "Open in new tab", null, delegate { shell.Tab(path, true); }), new MenuEntry("\uE78B", "Open in new window", null, delegate { Files.Open(path); }) }; if (path != null) { m.Add(MenuEntry.Rule); if (pin == 1) m.Add(new MenuEntry("\uE8D9", "Remove from favourites", null, delegate { FilesApp.Pin(path, false, false); })); m.Add(new MenuEntry("\uE946", "Properties", null, delegate { ShellHost.Properties(path, new List<string>(), c => { }); })); } POINT p; N.GetCursorPos(out p); HaloMenu.Show(p.X, p.Y, m); }; return b;
        }
        void Usage(Border b, FileDrive d)
        {
            if (Slim) { b.ToolTip = (d.Label == "" ? d.Root.Substring(0, 2) : d.Label) + (d.Total > 0 ? "   " + Fp.Size((long)d.Free) + " free" : ""); return; } var g = (DockPanel)b.Child; var t = (TextBlock)g.Children[1]; t.Text = d.Label == "" ? (d.Kind == 3 ? "Local disk " : "Drive ") + d.Root.Substring(0, 2) : d.Label + "  " + d.Root.Substring(0, 2); if (d.Total <= 0) return;
            g.Children.Remove(t); var bar = FileHome.Bar(d, 3); bar.Margin = new Thickness(11, 4, 4, 0); t.VerticalAlignment = VerticalAlignment.Bottom; var p = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; p.Children.Add(t); p.Children.Add(bar); g.Children.Add(p); b.Height = 42; b.ToolTip = Fp.Size((long)d.Free) + " free of " + Fp.Size((long)d.Total); late = true;
        }
        public void Mark(string path) { if (path == mark) return; mark = path; Place1(true); }
        void Place1(bool glide)
        {
            FrameworkElement on = null; int best = -1; foreach (var r in rows) if (r.Key == null ? mark == null : mark != null && Fp.Under(mark, r.Key) && r.Key.Length > best) { on = r.Value; best = r.Key == null ? 0 : r.Key.Length; } if (on == null || !on.IsDescendantOf(list) || list.ActualHeight == 0 && !App.Preview) { if (on == null && !App.Preview) glow.BeginAnimation(OpacityProperty, Ui.Ease(0, 160)); return; }
            double y = on.TranslatePoint(new Point(), list).Y; bool move = glide && glow.Opacity > 0.5 && !App.Preview && Config.Now.AnimationMs > 0; glow.Height = on.Height; if (move) at.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(y, Ui.Ms(280)) { EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut } }); else { at.BeginAnimation(TranslateTransform.YProperty, null); at.Y = y; } if (App.Preview) glow.Opacity = 1; else glow.BeginAnimation(OpacityProperty, Ui.Ease(1, 160));
        }
    }

    public class SmoothScroll : ScrollViewer
    {
        double goal; bool on; TimeSpan last; public SmoothScroll() { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden; HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled; Focusable = false; Unloaded += delegate { Halt(); }; }
        protected override void OnMouseWheel(MouseWheelEventArgs e) { e.Handled = true; if (!on) goal = VerticalOffset; goal = Ui.Clamp(goal - e.Delta, 0, ScrollableHeight); if (Config.Now.AnimationMs == 0) { ScrollToVerticalOffset(goal); return; } if (!on && Math.Abs(goal - VerticalOffset) > 0.5) { on = true; last = TimeSpan.MinValue; CompositionTarget.Rendering += Frame; } }
        void Halt() { if (on) { on = false; CompositionTarget.Rendering -= Frame; } }
        void Frame(object s, EventArgs e) { TimeSpan t = ((RenderingEventArgs)e).RenderingTime; if (t == last) return; double dt = last == TimeSpan.MinValue ? 0.008 : Ui.Clamp((t - last).TotalSeconds, 0.001, 0.05); last = t; double y = VerticalOffset + (goal - VerticalOffset) * (1 - Math.Exp(-dt * 17)); if (Math.Abs(goal - y) < 0.5) { y = goal; Halt(); } ScrollToVerticalOffset(y); }
    }

    // Where a new window starts: quick folders, drives, recent files.
    public class FileHome : StackPanel
    {
        readonly FilesPane pane; readonly WrapPanel stars = new WrapPanel(), quick = new WrapPanel(), drives = new WrapPanel(), trips = new WrapPanel(); readonly StackPanel recent = new StackPanel(); readonly TextBlock recentHead, starHead, tripHead; int turn; bool closed; readonly List<FileImages.Want> wants = new List<FileImages.Want>();
        public FileHome(FilesPane p) { pane = p; Margin = new Thickness(18, 6, 12, 18); Children.Add(starHead = HeadLine("Favourites")); Children.Add(stars); Children.Add(HeadLine("Folders")); Children.Add(quick); Children.Add(HeadLine("Drives").At(4, 16, 0, 8)); Children.Add(drives); Children.Add(tripHead = HeadLine("Recent folders").At(4, 16, 0, 8)); Children.Add(trips); tripHead.Visibility = Visibility.Collapsed; FilesApp.PinsChanged += Stars; Children.Add(recentHead = HeadLine("Recent files").At(4, 16, 0, 6)); Children.Add(recent); }
        static TextBlock HeadLine(string s) { return Ui.T(s, 12, Ui.Dim, true).At(4, 4, 0, 8); }
        static Border Card(UIElement c, double w, double h, Action go, string tip) { var b = Ui.Button(c, go, tip); b.Width = w; b.Height = h; b.CornerRadius = new CornerRadius(11); b.Padding = new Thickness(13, 0, 13, 0); b.Margin = new Thickness(0, 0, 8, 8); return new Border { Child = b }; }
        static UIElement Plate(Border card) { var g = new Grid(); g.Children.Add(new Border { Background = Ui.B(15, 255, 255, 255), CornerRadius = new CornerRadius(11), Margin = new Thickness(0, 0, 8, 8) }); g.Children.Add(card); return g; }
        public void Load()
        {
            int my = ++turn; Stars(); quick.Children.Clear(); drives.Children.Clear();
            foreach (Place x in FilesApp.Places) { Place p = x; var g = new Grid { Width = 26, Height = 26 }; g.Children.Add(new Image { Source = FileArt.Folder, Width = 30, Height = 30, Margin = new Thickness(-2) }); var i = Ui.I(p.Icon, 9.5); i.Foreground = Ui.B(200, 28, 40, 78); i.Margin = new Thickness(0, 7, 0, 0); g.Children.Add(i); quick.Children.Add(Plate(Card(Ui.Row(g, Ui.T(p.Name, 13, null, false).At(12, 0, 0, 1)), 158, 54, delegate { pane.Go(p.Path); }, p.Path))); }
            foreach (FileDrive x in FilesApp.Drives()) { FileDrive d = x; var h = new Border(); drives.Children.Add(h); DriveCard(h, d); FilesApp.Fill(d, delegate { if (my == turn && !closed) DriveCard(h, d); }); }
            FileRecent.Load(12, 5, delegate(List<FileItem> l, List<FileItem> dirs)
            {
                if (my != turn || closed) return; foreach (var w in wants) w.Dead = true; wants.Clear(); recent.Children.Clear(); trips.Children.Clear(); recentHead.Visibility = l.Count > 0 ? Visibility.Visible : Visibility.Collapsed; tripHead.Visibility = dirs.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
                foreach (FileItem i in dirs) trips.Children.Add(Tile(i.Path, false)); foreach (FileItem i in l) recent.Children.Add(Row(i)); if (!App.Preview && Config.Now.AnimationMs > 0) { Ui.Fade(recent, 0, 1, 0, 180); Ui.Fade(trips, 0, 1, 0, 180); }
            });
        }
        void Stars()
        {
            if (closed) return; stars.Children.Clear(); foreach (string p in FilesApp.State.Pins) stars.Children.Add(Tile(p, false)); foreach (string p in FilesApp.State.StarFiles) stars.Children.Add(Tile(p, true)); starHead.Visibility = stars.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        // One favourite or recent folder. The disk is only touched when it is clicked.
        UIElement Tile(string path, bool file)
        {
            var i = new Image { Source = file ? FileArt.Page : FileArt.Folder, Width = 24, Height = 24, VerticalAlignment = VerticalAlignment.Center }; if (file) { FileImages.Want w; var f = new FileItem { Dir = Fp.Parent(path), Name = Fp.Name(path) }; i.Source = FileImages.Get(f, 48, false, false, s => { i.Source = s; }, out w) ?? FileArt.Page; }
            var t = Ui.T(file ? Fp.Name(path) : FilesApp.NameOf(path), 13, null, false); t.MaxWidth = 128; var up = Ui.T(FilesApp.NameOf(Fp.Parent(path) ?? path), 11, Ui.Dim, false); up.MaxWidth = 128; up.HorizontalAlignment = HorizontalAlignment.Left; var words = Ui.Col(t, up); words.VerticalAlignment = VerticalAlignment.Center; words.Margin = new Thickness(11, 0, 0, 1);
            var c = Card(Ui.Row(i, words), 199, 50, delegate { if (file) pane.Open(new FileItem { Dir = Fp.Parent(path), Name = Fp.Name(path) }); else pane.Go(path); }, path); c.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Menu(pane, path, file); }; return Plate(c);
        }
        // The right-click menu of a favourite or something recent.
        internal static void Menu(FilesPane pane, string path, bool file)
        {
            if (App.Preview) return; bool star = FilesApp.Pinned(path); string up = Fp.Parent(path); var m = new List<MenuEntry>(); if (file) m.Add(new MenuEntry("\uE8E5", "Open", null, delegate { pane.Open(new FileItem { Dir = up, Name = Fp.Name(path) }); })); else { m.Add(new MenuEntry("\uE838", "Open", null, delegate { pane.Go(path); })); m.Add(new MenuEntry("\uE78B", "Open in new window", null, delegate { Files.Open(path); })); }
            if (up != null) m.Add(new MenuEntry("\uE8DA", "Show where it is", null, delegate { pane.Go(up, path); })); m.Add(MenuEntry.Rule); m.Add(new MenuEntry(star ? "\uE8D9" : "\uE734", star ? "Remove from favourites" : "Add to favourites", null, delegate { FilesApp.Pin(path, !star, file); })); POINT p; N.GetCursorPos(out p); HaloMenu.Show(p.X, p.Y, m);
        }
        void DriveCard(Border h, FileDrive d)
        {
            string n = d.Label != "" ? d.Label : d.Kind == 3 ? "Local disk" : d.Kind == 4 ? "Network drive" : d.Kind == 5 ? "Disc" : "Drive"; var t = Ui.Col(Ui.T(n + "  " + d.Root.Substring(0, 2), 13, null, false), Ui.T(d.Total > 0 ? Fp.Size((long)d.Free) + " free of " + Fp.Size((long)d.Total) : "Not ready", 11.5, Ui.Dim, false).At(0, 1, 0, 0)); if (d.Total > 0) { var b = Bar(d, 4); b.Margin = new Thickness(0, 6, 0, 0); t.Children.Add(b); } t.VerticalAlignment = VerticalAlignment.Center; var g = new DockPanel(); var i = new Image { Source = FileArt.Drive, Width = 30, Height = 30, Margin = new Thickness(0, 0, 13, 0) }; DockPanel.SetDock(i, Dock1.Left); g.Children.Add(i); g.Children.Add(t); h.Child = Plate(Card(g, 241, 72, delegate { pane.Go(d.Root); }, null));
        }
        public static Grid Bar(FileDrive d, double h) { double u = Ui.Clamp(1 - d.Free / d.Total, 0.01, 1); var g = new Grid { Height = h }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(u, GridUnitType.Star) }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1 - u, GridUnitType.Star) }); var all = new Border { Background = Ui.B(30, 255, 255, 255), CornerRadius = new CornerRadius(h / 2) }; Grid.SetColumnSpan(all, 2); g.Children.Add(all); g.Children.Add(new Border { Background = u > 0.92 ? Ui.B(230, 255, 178, 140) : Ui.B(210, 168, 196, 255), CornerRadius = new CornerRadius(h / 2) }); return g; }
        UIElement Row(FileItem i)
        {
            var im = new Image { Width = 20, Height = 20, Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); FileImages.Want w; im.Source = FileImages.Get(i, 48, false, true, s => { im.Source = s; }, out w) ?? FileArt.Page; if (w != null) wants.Add(w);
            var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.5, GridUnitType.Star) }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
            var a = Ui.T(i.Label, 13, null, false); var b = Ui.T(FilesApp.NameOf(i.Dir), 12, Ui.Dim, false).At(12, 0, 0, 0); var c = Ui.T(Fp.When(i.Time), 12, Ui.Dim, false).At(12, 0, 0, 0); Grid.SetColumn(a, 1); Grid.SetColumn(b, 2); Grid.SetColumn(c, 3); g.Children.Add(im); g.Children.Add(a); g.Children.Add(b); g.Children.Add(c);
            var r = Ui.Button(g, null, i.Path); r.Height = 34; r.Padding = new Thickness(10, 0, 8, 0); r.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { if (e.ClickCount == 2) { e.Handled = true; pane.Open(i); } }; r.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Menu(pane, i.Path, true); }; return r;
        }
        public void Close() { closed = true; turn++; FilesApp.PinsChanged -= Stars; foreach (var w in wants) w.Dead = true; }
    }

    // Details of what is selected.
    public class FileInfoPane : StackPanel
    {
        readonly Image pic = new Image { Height = 150, Margin = new Thickness(0, 6, 0, 16), Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly }; readonly TextBlock name = Ui.T("", 14.5, null, true), sub = Ui.T("", 12, Ui.Dim, false); readonly StackPanel facts = new StackPanel { Margin = new Thickness(0, 16, 0, 0) }; FileImages.Want want; FileItem last;
        public FileInfoPane() { Margin = new Thickness(18, 16, 18, 16); RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality); name.TextWrapping = TextWrapping.Wrap; name.MaxHeight = 62; Children.Add(pic); Children.Add(name); Children.Add(sub.At(0, 3, 0, 0)); Children.Add(facts); }
        void Fact(string a, string b) { if (string.IsNullOrEmpty(b)) return; var v = Ui.T(b, 12.5, null, false); v.TextWrapping = TextWrapping.Wrap; v.MaxHeight = 56; facts.Children.Add(Ui.Col(Ui.T(a, 11.5, Ui.Dim, false), v.At(0, 1, 0, 10))); }
        void Picture(ImageSource s) { pic.Source = s; var b = s as BitmapSource; pic.MaxHeight = b == null ? 84 : 150; pic.Height = b == null ? 84 : b.PixelHeight < 100 ? 84 : 150; }
        public void Show(FileItem one, int n, int folders, long size, string dir, int count, bool local)
        {
            facts.Children.Clear(); if (want != null && !(n == 1 && one == last)) { want.Dead = true; want = null; }
            if (n == 1) { name.Text = one.Label; sub.Text = FileImages.TypeName(one); if (one != last || pic.Source == null) { var s = FileImages.Get(one, 256, true, local, Picture, out want); Picture(s ?? FileArt.Page); } if (!one.Folder) Fact("Size", Fp.Size(one.Size)); Fact("Modified", Fp.When(one.Time)); Fact("Where", one.Dir); if (one.Cloud) Fact("Status", "Only in the cloud; opening it downloads it"); if (one.Hidden) Fact("Attributes", "Hidden"); last = one; return; }
            last = null; Picture(n > 1 ? FileArt.Page : FileArt.Folder); if (n > 1) { name.Text = Fp.Count(n, "item") + " selected"; sub.Text = folders == 0 ? Fp.Count(n, "file") : folders == n ? Fp.Count(n, "folder") : Fp.Count(folders, "folder") + ", " + Fp.Count(n - folders, "file"); if (n > folders) Fact("Size of the files", Fp.Size(size)); } else { name.Text = FilesApp.NameOf(dir); sub.Text = Fp.Count(count, "item"); Fact("Where", dir); }
        }
        public void Close() { if (want != null) want.Dead = true; last = null; }
    }
}

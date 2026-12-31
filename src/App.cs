using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;

[assembly: AssemblyTitle("HaloOS")]
[assembly: AssemblyVersion("2.0.0.0")] [assembly: AssemblyFileVersion("2.0.0.0")] [assembly: AssemblyProduct("HaloOS")] [assembly: AssemblyCompany("0xBorr")] [assembly: AssemblyDescription("Halo, a desktop for Windows")] [assembly: AssemblyCopyright("0xBorr")]

namespace Halo
{
    public static class Startup
    {
        public static bool Get() { return Config.Now.AutoStart; }
        public static void Set(bool on) { Config.Now.AutoStart = on; Config.Save(); Autostart.Set(on); }
    }

    public static class App
    {
        public static Tiler Tiler; static readonly List<Bar> bars = new List<Bar>(); static readonly List<Dock> docks = new List<Dock>(); static Keys keys; static Application app; static bool leaving; public static bool Leaving { get { return leaving; } } static EventWaitHandle quit; static string screens = "";

        [STAThread]
        static int Main(string[] a)
        {
            string arg = a.Length > 0 ? a[0] : ""; logon = arg == "--logon"; if (logon) Held.Begin(); if (arg.StartsWith("--signin-")) return SignIn.Run(a);   // the sign-in screen: before anything of Halo itself
            if (arg == "--update") return SetupCard.RunInstall(true, a.Length > 1 ? a[1] : null); if (arg == "--uninstalled") return Install.Last(a); if ((arg == "" || arg == "--setup") && !Install.AtHome(Install.Me)) return SetupCard.RunInstall(); if (arg == "--uninstall") return SetupCard.RunUninstall(a.Length > 1 ? a[1] : ""); if (arg == "--windows") return Install.Windows(); if (arg == "--on") return Install.On();
            int asked = Takeover.Client(a); if (asked >= 0) return asked; Setup.Asked(arg);   // --files, --settings, --setup
            if (arg.Length > 1 && arg[0] == '/' && "spc".IndexOf(char.ToLowerInvariant(arg[1])) >= 0) return LockShow.Run(a);   // Windows starts Halo as its screen saver
            if (arg == "--tool") return Tools.Run(a); if (arg == "--tool-do") return ToolWork.Helper(a);
            if (arg == "--find") return FindHelper.Serve();
            if (arg == "--guard") return Guard(int.Parse(a[1]));
            if (arg == "--welcome") return Welcome.Run(a); if (arg == "--farewell") return Farewell.Run(a);
            if (arg == "--shell") return ShellHost.Serve(a); if (arg == "--optimise") return Opt.Helper(a); if (arg == "--own") return Own.Helper(a); if (arg == "--clean") return CleanUp.Helper(a);
            if (arg == "--restore") { Tiler.Rescue(); Taskbar.Restore(); WindowsPopup.Give(); Night.Give(); return 0; }
            if (arg == "--preview") { only = a.Length > 2 ? a[2].Split(',') : null; return ShootAll(a[1]); }
            if (arg.StartsWith("--startup-")) Config.Load();
            if (arg == "--startup-on") { Startup.Set(true); return 0; }
            if (arg == "--startup-off") { Startup.Set(false); return 0; }
            quit = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\HaloQuit");
            if (arg == "--quit") { quit.Set(); return 0; }
            bool first; var one = new Mutex(true, "Local\\HaloApp", out first); if (!first) return 0; Ready = new EventWaitHandle(false, EventResetMode.ManualReset, "Local\\HaloReady"); Ready.Reset(); if (logon && (Autostart.Refused() || !Config.WantsStart())) return 0; if (logon) { LoadNote.Begin(); Curtain.Close(Welcome.Play()); Held.Watch(); } quit.Reset();   // the greeting is the very first thing
            Config.Load(); DockForms.Sky(Config.Now); BarNew.Give(Config.Now); Feel.Give(Config.Now); if (DockForms.Mend(Config.Now)) Log.Write("dock: size and place put right"); if (arg == "--logon" && !Config.Now.AutoStart) return 0;   // started by the logon task, before the other startup apps
            Lang.Begin(); if (!File.Exists(Path.Combine(Config.Dir, "halo.json"))) Config.Save(); Log.Write("start");
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e) { Log.Write("CRASH " + e.ExceptionObject); };
            Tiler.Rescue(); Shade.Back();   // in case the last run ended badly
            Backdrop.Apply();
            Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, "--guard " + Process.GetCurrentProcess().Id) { UseShellExecute = false });
            Timeline.DesiredFrameRateProperty.OverrideMetadata(typeof(Timeline), new FrameworkPropertyMetadata(Lite.Fps));
            app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; int faults = 0;
            app.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e) { Log.Write("ERROR " + e.Exception); if (++faults < 20) e.Handled = true; };
            app.SessionEnding += delegate { ending = true; Night.Give(); try { using (var e = EventWaitHandle.OpenExisting("Local\\HaloEnding")) e.Set(); } catch (Exception) { } Quit(); };   // the farewell screen is up: nothing of Windows may come through it
            app.Startup += delegate { Begin(); };
            app.Run(); Log.Write("stopped"); GC.KeepAlive(one);
            Files.Finish(); N.TerminateProcess(N.GetCurrentProcess(), 0);   // everything is restored: leave at once, before Windows can call into a runtime that is shutting down
            return 0;
        }

        // Waits for Halo to end. Whatever the reason, the desktop is put back; after a crash Halo is started again.
        static int Guard(int pid)
        {
            int code = 1; var closing = new EventWaitHandle(false, EventResetMode.ManualReset, "Local\\HaloEnding"); closing.Reset(); string dir = Config.Dir, stamp = Path.Combine(dir, "restarts.txt");
            try { using (var p = Process.GetProcessById(pid)) { IntPtr keep = p.Handle; GC.KeepAlive(keep); N.SetProcessWorkingSetSize(Process.GetCurrentProcess().Handle, new IntPtr(-1), new IntPtr(-1)); p.WaitForExit(); code = p.ExitCode; } } catch { }
            if (closing.WaitOne(0)) { for (int i = 0; i < 40; i++) { Thread.Sleep(1000); if (i > 8 && !PowerOff.Closing) break; } Shade.Back(); Log.Write("Windows did not close after all: Halo comes back"); Tiler.Rescue(); Process.Start(Assembly.GetExecutingAssembly().Location); return 0; }   // normally Windows ends this program long before
            Tiler.Rescue(); WindowsSnap.Back(); Taskbar.Restore(); WindowsPopup.Give(); Night.Give(); if (code == 0) return 0;
            Log.Write("Halo ended unexpectedly (code " + code + "); desktop restored");
            try
            {
                var recent = (File.Exists(stamp) ? File.ReadAllLines(stamp) : new string[0]).Select(x => { DateTime t; return DateTime.TryParse(x, out t) ? t : DateTime.MinValue; }).Where(t => t > DateTime.Now.AddMinutes(-10)).ToList();
                if (recent.Count >= 3) { Log.Write("too many restarts; staying off"); Takeover.Release(); return 1; }
                recent.Add(DateTime.Now); File.WriteAllLines(stamp, recent.Select(t => t.ToString("o"))); Thread.Sleep(1500); Process.Start(Assembly.GetExecutingAssembly().Location);
            }
            catch { }
            return 1;
        }

        // Draws every panel to a picture without showing anything on screen.
        public static bool Preview; public static string outDir; static string[] only;   // --preview <folder> [names]: only these pictures
        internal static bool Asked(string n) { return only != null && only.Contains(n); } static bool Want(string n) { return only == null || only.Contains(n); }
        public static void Shoot(FrameworkElement e, double w, double h, string name)
        {
            var v = new System.Windows.Controls.Border { Width = w, Height = h, Child = e.Parent == null ? e : null, Background = new System.Windows.Media.LinearGradientBrush(System.Windows.Media.Color.FromRgb(38, 40, 62), System.Windows.Media.Color.FromRgb(96, 62, 58), 20) };
            System.Windows.Documents.TextElement.SetForeground(v, Ui.White); System.Windows.Documents.TextElement.SetFontFamily(v, Ui.Font);
            v.Measure(new Size(w, h)); v.Arrange(new Rect(0, 0, w, h)); v.UpdateLayout(); app.Dispatcher.Invoke(new Action(delegate { }), DispatcherPriority.ApplicationIdle); v.UpdateLayout();
            var b = new System.Windows.Media.Imaging.RenderTargetBitmap((int)w, (int)h, 96, 96, System.Windows.Media.PixelFormats.Pbgra32); b.Render(v);
            var p = new System.Windows.Media.Imaging.PngBitmapEncoder(); p.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(b)); using (var f = File.Create(Path.Combine(outDir, name + ".png"))) p.Save(f); v.Child = null;
        }
        static int ShootAll(string dir)
        {
            Preview = true; outDir = dir; Config.Load(); app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; Tiler = new Tiler(app.Dispatcher) { Paused = true }; Apps.Load(); Media.Refresh(); Audio.Start();
            var until = DateTime.Now.AddSeconds(4); while (DateTime.Now < until) { app.Dispatcher.Invoke(new Action(delegate { }), DispatcherPriority.ApplicationIdle); Thread.Sleep(30); }
            Tiler.Scan(); var b = new Bar(Tiler.Mons[0]); var c = (FrameworkElement)b.Content; b.Fill(); b.Content = null; Shoot(c, Tiler.Mons[0].Full.W - 16, Config.Now.BarHeight, "bar");
            var all = new Dictionary<string, Action> { { "home", () => Panels.Home(b) }, { "audio", () => AudioPanel.Toggle(b, 1600) }, { "tray", () => TrayPanel.Toggle(b, 1700) }, { "layout", () => LayoutPanel.Toggle(b, 1600) }, { "calendar", () => Panels.Calendar(b) }, { "settings", () => Panels.Settings(b) }, { "help", () => Panels.Help(b) }, { "start", () => StartMenu.Toggle(Tiler.Mons[0]) }, { "dock", () => new Dock(Tiler.Mons[0]).Shoot(-120) }, { "motion", () => { if (only != null) Motion(); } }, { "files", () => FilesTest.Pictures() }, { "filestest", () => { if (only != null) FilesTest.Run(); } }, { "menu_desktop", MenuPreview.Desktop }, { "menu_sub", MenuPreview.Subs }, { "menu_states", MenuPreview.Rows }, { "menu_test", MenuPreview.Tests }, { "logo", () => Shoot(new Logo(120), 160, 160, "logo") } };
            all["gear"] = () => SettingsTest.Quick(b); all["gear-dragon"] = () => { if (Asked("gear-dragon")) SettingsTest.QuickIn(b, "dragon", "#F9494D"); }; all["gear-edit"] = () => { if (Asked("gear-edit")) SettingsTest.QuickEdit(b); }; all["own-check"] = OwnTest.Run; all["desk"] = DeskWindow.Pictures; all["box-look"] = DeskBox.Look; all["emoji"] = EmojiPanel.Look; all["tour"] = Tour.Look2; all["clips"] = delegate { var cs = new ClipStore(); cs.Add(new ClipItem { Text = "Kind regards,\nSam de Vries", From = "Notes", Pinned = true, At = DateTime.Now.AddDays(-2) }); cs.Add(new ClipItem { Text = "https://example.com/articles/how-glass-is-made", From = "Brave", At = DateTime.Now.AddMinutes(-64) }); cs.Add(new ClipItem { Text = "See you at half past seven, I will bring the cake.", From = "Discord", At = DateTime.Now.AddMinutes(-3) }); ClipPanel.Open(b.M, cs, i => { }, "clips", ""); }; all["about"] = SettingsTest.About; all["clean-check"] = CleanTest.Run; all["clean-pics"] = SettingsTest.CleanPics; all["ask"] = SettingsTest.Sheets; all["mixer"] = () => SettingsTest.Mixer(b);
            foreach (SetDef d in SetView.Pages) { string id = d.Id; all["set-" + id] = () => SettingsTest.Page(id); } all["set-rows"] = SettingsTest.Rows; all["docs"] = () => { SettingsTest.Shoot(1180, 860, "settings", v => v.Go("home", null), "#8AB4FF"); SettingsTest.Shoot(1180, 860, "personalise", v => v.Go("look", "Style"), "#8AB4FF"); SettingsTest.Shoot(1180, 860, "guide", v => v.Go("guide", null), "#8AB4FF"); SettingsTest.Shoot(1180, 860, "sound", v => v.Go("sound", null), "#8AB4FF"); }; all["set-tag"] = () => { Release.News was = Release.Known; try { NewTag.Tell(new List<string> { "One", "Two", "Three" }); SettingsTest.Shoot(1060, 860, "tag-windows", v => v.Go("update", null), "#8AB4FF"); Release.Known = new Release.News { Number = Release.Number + 1, When = "Soon", What = new[] { "An example of something new" } }; SettingsTest.Shoot(1060, 860, "tag-halo", v => v.Go("update", null), "#8AB4FF"); } finally { Release.Known = was; NewTag.Tell(new List<string>()); } }; all["low"] = () => { foreach (string id in new[] { "win10", "win11" }) { Styles.Put(Styles.Find(id)); var bb = new Bar(Tiler.Mons[0]); bb.Choose(); bb.Fill(); var bc = (FrameworkElement)bb.Content; bb.Content = null; Shoot(bc, 1904, Config.Now.BarHeight, "low-" + id); new Dock(Tiler.Mons[0]).Shoot(double.NaN, "low-dock-" + id); } }; foreach (var low in new[] { new { N = "calendar-768", W = 1366, H = 768, S = 1.0 }, new { N = "calendar-150", W = 1920, H = 1080, S = 1.5 } }) { var z = low; all[z.N] = () => Panels.Calendar(new Bar(new Mon { Handle = Tiler.Mons[0].Handle, Name = "low", Full = new RECT(0, 0, z.W, z.H), Work = new RECT(0, 32, z.W, z.H), Primary = true, Scale = z.S })); } all["type-check"] = TypeTest.Go; all["icons-live"] = () => DeskIcons.Try(Path.Combine(dir, "icons-live.txt")); foreach (string form in new[] { "left", "bar" }) { string f = form; all["dock-" + f] = () => { Config.Now.Shell.DockForm = f; Config.Now.Shell.BarLow = f == "bar"; if (f == "bar") Config.Now.BarHeight = 48; var bb = new Bar(Tiler.Mons[0]); bb.Choose(); bb.Fill(); var bc = (FrameworkElement)bb.Content; bb.Content = null; Shoot(bc, 1904, Config.Now.BarHeight, "bar-" + f); new Dock(Tiler.Mons[0]).Shoot(-120, "dock-" + f); }; } all["set-find2"] = () => SettingsTest.Shoot(1060, 740, "set-find2", v => { v.Go("home", null); v.Type("boarder games"); }, "#8AB4FF"); all["set-find"] = () => SettingsTest.Shoot(1060, 600, "set-find", v => { v.Go("halo", null); v.Type("geluid"); }, "#F2F4F8"); all["set-ask"] = () => SettingsTest.Shoot(1060, 700, "set-ask", v => { v.Go("display", null); v.Trial.Until = DateTime.Now.AddSeconds(15); v.Confirm(new SetMode { W = 1920, H = 1080, Hz = 144 }); }, "#8AB4FF"); all["set-test"] = () => SettingsTest.Run(dir);
            foreach (var x in new Dictionary<string, Action> { { "icons", TrayPreview.Sheet }, { "tray-many", () => TrayPreview.Many(b) }, { "tray-tip", TrayPreview.Tip }, { "tray-check", () => TrayPreview.Check(Path.Combine(dir, "tray-check.txt")) } }) all[x.Key] = x.Value;
            foreach (string k in new[] { "dawn", "day", "dusk", "night" }) { string z = k; all.Add("lock-" + z, () => { if (only != null) LockDraw.Make(dir, z); }); } all.Add("welcome", () => { if (only != null) { WelcomeTest.Frames(dir); WelcomeTest.Strip(dir); } }); all.Add("welcome-live", () => { if (only != null) WelcomeTest.Live(dir); }); all.Add("signin-check", () => File.WriteAllText(Path.Combine(dir, "signin-check.txt"), SignInFeed.Check())); all.Add("signin-card", () => SettingsTest.Shoot(1060, 2300, "signin-card", v => v.Go("halo", null), "#8AB4FF"));
            all["switch-check"] = () => { string t = Switcher.Test(); File.WriteAllText(Path.Combine(outDir, "switch-check.txt"), t + (t.Contains("FAILED") ? "" : "\r\nALL PASSED")); }; foreach (string n in new[] { "2", "6", "14", "30", "find", "none", "gap", "tall", "many" }) { string k = n; all["switch" + k] = () => Switcher.Shoot(k); }
            foreach (var x in SetupTest.All()) if (only != null) all[x.Key] = x.Value; foreach (var x in NotifyPreview.All(b)) all[x.Key] = x.Value; foreach (var x in MusicPreview.All(b)) all[x.Key] = x.Value; foreach (var x in ForecastTest.All(b)) if (only != null) all[x.Key] = x.Value; all["net"] = () => NetTest.Pictures(b); all["net-wifi"] = () => NetTest.Wifi(b); all["net-check"] = () => NetTest.Check(Path.Combine(outDir, "net-check.txt")); all["tasks"] = TaskTest.Pictures; all["optimise"] = () => OptimiseTest.Pictures(dir); all["optimise-check"] = () => OptimiseTest.Check(Path.Combine(outDir, "optimise-check.txt"), dir); all["snip"] = SnipTest.Pictures; all["snap"] = SnapTest.Pictures; all["card-read"] = () => File.WriteAllText(Path.Combine(dir, "card.txt"), CardLight.Report()); all["peek"] = () => DockPeek.Pictures(b.M); all["lockshow"] = () => LockShow.Pictures(dir); all["lag"] = () => LagTest.Run(Path.Combine(dir, "lag.txt")); all["lag-drag"] = () => LagTest.Drag(Path.Combine(dir, "lag-drag.txt")); all["rate"] = () => { if (only != null) SnapTest.Rate(Path.Combine(outDir, "rate.txt")); }; all["keysound-check"] = () => KeySoundTest.Check(dir); all["keysound-files"] = () => KeySoundTest.Files(dir); all["custom-check"] = () => CustomTest.Run(dir); all["custom-tabs"] = () => CustomTest.Tabs(dir, null); all["custom-look"] = () => CustomTest.Tabs(dir, "halo"); all["custom-guide"] = CustomTest.Guides; all["custom-tall"] = () => CustomTest.Tall(b); all["custom-music"] = () => CustomTest.Music(b); all["key-measure"] = () => File.WriteAllText(Path.Combine(dir, "measure.txt"), KeyMeasure.Report()); all["snap-check"] = () => SnapTest.Check(Path.Combine(outDir, "snap-check.txt")); all["snip-check"] = () => SnipTest.Check(Path.Combine(outDir, "snip-check.txt"), dir); all["task-check"] = () => TaskTest.Check(Path.Combine(outDir, "task-check.txt")); all["shell-check"] = () => ShellTest.Check(Path.Combine(outDir, "shell-check.txt")); all["shell-pics"] = () => { if (only != null) ShellTest.Pictures(); }; all["shell-start"] = () => { if (only != null) ShellTest.StartPictures(); }; all["shell-live"] = () => { if (only != null) ShellTest.Live(Path.Combine(outDir, "shell-live.txt")); }; all["shell-probe"] = () => { if (only != null) ShellTest.Probe(Path.Combine(outDir, "shell-probe.txt")); }; all["games"] = () => Games.Test(Path.Combine(outDir, "games.txt"));
            // Every class with a static method Checks(Dictionary<string, Action>) adds its own tests and pictures, so nobody has to edit the lists above.
            foreach (Type ty in Assembly.GetExecutingAssembly().GetTypes()) { var me = ty.GetMethod("Checks", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(Dictionary<string, Action>) }, null); if (me != null) me.Invoke(null, new object[] { all }); }
            foreach (var x in all) if (Want(x.Key))
                try { Flyout.Open = null; Flyout.LastTag = ""; x.Value(); } catch (Exception e) { File.AppendAllText(Path.Combine(dir, "errors.txt"), e + "\r\n"); }
            Environment.Exit(0); return 0;
        }

        [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, int op);
        [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr d);
        [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleBitmap(IntPtr d, int w, int h);
        [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr d, IntPtr o);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        class Probe : GlassWindow { public Probe(Mon m, int kind) : base(m) { Blur = kind == 0; Content = Ui.T(kind == 0 ? "tint" : "backdrop", 20, null, true); ClickThrough = true; } }
        // Tiny windows that never take focus, over our own backdrop: which kind of glass really fades?
        static void Motion()
        {
            Mon m = Tiler.Mons[0]; int X = m.Full.R - 420, Y = m.Full.B - 260; var back = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false, Focusable = false, Topmost = true, Left = X, Top = Y, Width = 400, Height = 200, Background = System.Windows.Media.Brushes.Orange }; back.Show();
            Preview = false; Action<int> pump = ms => { var f = new DispatcherFrame(); var t = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += delegate { t.Stop(); f.Continue = false; }; t.Start(); Dispatcher.PushFrame(f); };
            var p0 = new Probe(m, 0) { Alpha = 0 }; p0.Place(new RECT(X + 20, Y + 20, X + 190, Y + 180)); p0.Show(); p0.Place(new RECT(X + 20, Y + 20, X + 190, Y + 180)); var p1 = new Probe(m, 1) { Alpha = 0 }; p1.Place(new RECT(X + 210, Y + 20, X + 380, Y + 180)); p1.Show(); N.Attr(p1.H, 20, 1); N.Attr(p1.H, 38, 3); N.Extend(p1.H);
            IntPtr sc = GetDC(IntPtr.Zero); var log = new List<string>(); pump(300);
            foreach (int al in new[] { 0, 40, 100, 180, 255 })
            {
                p0.Alpha = (byte)al; p1.Alpha = (byte)al; uint t = (uint)(8 + (0xCC - 8) * al / 255); N.Glass(p0.H, t << 24 | 0x1C1614); pump(130);
                IntPtr d = CreateCompatibleDC(sc), b = CreateCompatibleBitmap(sc, 400, 200); SelectObject(d, b); BitBlt(d, 0, 0, 400, 200, sc, X, Y, 0x00CC0020); var bs = System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(b, IntPtr.Zero, Int32Rect.Empty, System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
                var px = new byte[4]; string l = al + ":"; foreach (int x in new[] { 60, 260 }) { bs.CopyPixels(new Int32Rect(x, 150, 1, 1), px, 4, 0); l += "  " + px[2] + "," + px[1] + "," + px[0]; } log.Add(l);
            }
            File.WriteAllLines(Path.Combine(outDir, "motion.txt"), log); p0.Close(); p1.Close(); back.Close();
        }

        internal static EventWaitHandle Ready;   // tells the loading screen that bar and dock are there
        static void Begin()
        {
            LoadNote.Done(LoadNote.Settings); Curtain.Wait(); Calm.Start(); Tiler = new Tiler(app.Dispatcher); Audio.Start(); Apps.Load(); Build(); Tiler.Start();
            StartMenu.OpenChanged += delegate { if (!StartMenu.IsOpen) Config.Now.StartTab = 0; Dock.Peek = StartMenu.IsOpen; Look(); };
            Switcher.Start(Tiler, app.Dispatcher); keys = new Keys(Tiler, app.Dispatcher, Do) { AtEdge = Look }; keys.Enable(true); Edge();
            var h = new HwndSourceParameters("HaloMessages") { Width = 0, Height = 0, WindowStyle = 0, ExtendedWindowStyle = 0x80 }; var src = new HwndSource(h); uint tb = N.RegisterWindowMessage("TaskbarCreated");
            src.AddHook(delegate(IntPtr w, int m, IntPtr wp, IntPtr lp, ref bool d) { if (m == 0x4A && Takeover.Receive(m, lp)) { d = true; return new IntPtr(1); } if (m == (int)tb && (DateTime.Now - Tray.LastBroadcast).TotalSeconds > 3) { Log.Write("Explorer restarted"); Later(1500, delegate { HideTaskbar(); foreach (Bar b in bars) b.Reset(); }); } else if (m == 0x7E) Later(900, Screens); return IntPtr.Zero; });
            Later(400, Takeover.Apply); Later(2500, () => NoteSound.Apply(false)); Later(5000, NoteFiles.Register); Later(1500, Clips.Apply);
            GC.KeepAlive(src); keepSrc = src; screens = Sig(); HideTaskbar(); Media.Refresh(); Weather.Refresh();
            int n = 0; Every(1000, delegate
            {
                n++; if (quit.WaitOne(0)) { Quit(); return; }
                bool shell = Taskbar.Main != IntPtr.Zero; if (shell != tray) { tray = shell; if (shell) Tray.Start(); else Tray.Stop(); }   // only beside a running Explorer
                if (Apps.All.Count == 0 && n % 5 == 0) Apps.Load();
                Timed("taskbar", HideTaskbar); Timed("bar", delegate { foreach (Bar b in bars) { b.Keep(); b.Tick(); } }); Timed("dock", delegate { foreach (Dock d in docks) d.Keep(); }); if (!Easy.On || n % 2 == 0) Timed("music", delegate { Media.Refresh(); }); if (n % 5 == 1) Timed("network", delegate { foreach (Bar b in bars) b.Net(); }); if (n % 3 == 0) Timed("windows", Tiler.Scan); if (n % 1800 == 0 || Weather.Text == "" && n % (n < 60 ? 3 : 60) == 0) Weather.Refresh(); if (n % 600 == 30) LockArt.Tick(); if (n % 5 == 2) GameBoost.Tick(); IdleSaver.Tick(); Presence.Tick(); Dates.Tick(); if (n % 60 == 40) { AudioUse.Minute(); Pulse.Look(); } if (n <= 120 && n % 10 == 0) Thrift.Sample(n); 
            });
            if (trial.Length > 0) Log.Write("trial without: " + string.Join(", ", trial)); if (Array.IndexOf(trial, "software") >= 0) System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly; Later(2000, Night.Begin); Later(2600, Dim.Begin); Later(1100, Setup.Begin); Later(90000, Release.Begin); Later(14000, Release.Fresh); Later(12000, Autostart.Check); Later(1500, Install.Ready); Later(900, Pointers.Give); Later(3500, Laptop.Begin); Later(6500, Lyrics.Begin); Later(3900, IdleSaver.Begin); Later(2200, delegate { AppKeep.Begin(logon); }); Later(7000, Once.Begin); Thrift.Begin(); Easy.Decide = () => Lite.On || Laptop.Saving || GameBoost.Live; Later(30000, PaceMode.Begin); Later(1200, FoldStage.Warm); Later(logon ? 5200 : 9000, StartMenu.Rewarm); Later(3000, StartMenu.Warm); Later(3400, VolumeView.Warm); Later(4300, Toast.Warm); Later(4000, HaloMenu.Warm); Later(5000, WarmBoards); Later(6000, Lights.Begin); Later(9000, SignInFeed.Write); Later(75000, Hush.Report); Later(6200, BlueAsk.Begin); Later(150000, NewTag.Watch); KeySound.Apply(); Later(7000, LockShow.Begin); Later(logon ? 5600 : 8000, delegate { TrayPanel.Warm(Tiler.Mons[0].Scale); LoadNote.Done(LoadNote.Warm); }); Every(60, delegate { if (Easy.On && ++thin % 2 != 0) return; Timed("watch", Watch); }); Later(600, delegate { Ready.Set(); }); Log.Write("ready: " + Tiler.Mons.Count + " screens, " + Tiler.Wins.Count + " windows");
        }
        static HwndSource keepSrc; static bool logon;
        static void HideTaskbar() { if (!Config.Now.HideWindowsTaskbar) return; TaskbarWatch.Look(); Taskbar.Apply(); }
        static void Edge() { Mon m = Tiler.Mons.Find(x => x.Primary) ?? Tiler.Mons[0]; if (keys != null) keys.Low = m.Full.B - 2; }
        static void Look() { if (leaving || Snip.IsOpen || Setup.IsOpen || gaming) return; POINT p; N.GetCursorPos(out p); foreach (Dock d in docks) d.Watch(p, Tiler.FullscreenOn(d.M)); }
        // Work on this thread holds up every animation, so it is noted when it takes long.
        static readonly Dictionary<string, DateTime> noted = new Dictionary<string, DateTime>();
        static void Timed(string n, Action a) { var k = System.Diagnostics.Stopwatch.StartNew(); a(); DateTime t; if (k.ElapsedMilliseconds < 14 || noted.TryGetValue(n, out t) && (DateTime.Now - t).TotalMinutes < 10) return; noted[n] = DateTime.Now; Log.Write("slow: " + n + " " + k.ElapsedMilliseconds + " ms"); }
        static void Every(int ms, Action a) { var t = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += delegate { if (!leaving) a(); }; t.Start(); }
        static void WarmBoards() { SnapDrag.Warm(Tiler.Mons); }
        // For measuring only: HALO_TRIAL=FoldStage,StartMenu,WarmBoards,HaloMenu,LockShow leaves those out at the start; "software" draws without the graphics card.
        static readonly string[] trial = (Environment.GetEnvironmentVariable("HALO_TRIAL") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
        static bool Skipped(Action a) { return trial.Length > 0 && (Array.IndexOf(trial, a.Method.DeclaringType.Name) >= 0 || Array.IndexOf(trial, a.Method.Name) >= 0); }
        static void Later(int ms, Action a) { var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += delegate { t.Stop(); if (leaving || Skipped(a)) return; if (ms < 1000 || Environment.TickCount - born > 40000) { a(); return; } long m = Thrift.Private; a(); long d = Thrift.Private - m; if (d > 3 << 20) Log.Write("memory: +" + (d >> 20) + " MB by " + a.Method.DeclaringType.Name + "." + a.Method.Name + " at " + ms); }; t.Start(); }
        static string Sig() { return string.Join(";", N.Monitors().Select(m => m.Name + m.Full.L + "," + m.Full.T + "," + m.Full.R + "," + m.Full.B + "@" + m.Scale)); }
        static void Screens() { string s = Sig(); if (s == screens) return; screens = s; Switcher.Cancel(); Log.Write("screens: " + s); Tiler.ScreensChanged(); Edge(); Rebuild(); }
        static void Build() { foreach (Mon m in Tiler.Mons) { var b = new Bar(m); bars.Add(b); if (Parts.On("bar")) b.Show(); else new WindowInteropHelper(b).EnsureHandle(); if ((m.Primary || Config.Now.Shell.DockAll) && Parts.On("dock")) { var d = new Dock(m); docks.Add(d); d.Begin(); } } }
        static void Clear() { HaloMenu.Close(); if (Flyout.Open != null) Flyout.Open.Shut(); foreach (Bar b in bars) { b.Undock(); b.Close(); } foreach (Dock d in docks) d.Close(); bars.Clear(); docks.Clear(); }
        public static void Rebuild() { app.Dispatcher.BeginInvoke(new Action(delegate { Clear(); Build(); HideTaskbar(); foreach (Bar b in bars) b.Net(); Tiler.Soon(); foreach (int ms in new[] { 60, 180, 400 }) Later(ms, HideTaskbar); Later(900, WinFit.All); })); }

        internal static Bar BarOf(Mon m) { return bars.Find(x => x.M.Handle == m.Handle); }
        internal static Bar BarHere() { return bars.Count == 0 ? null : bars.Find(x => x.M.Handle == Tiler.MouseMon().Handle) ?? bars[0]; }
        // Something was switched on or off (Parts). "" = perhaps everything.
        internal static void PartsChanged(string id)
        {
            if (id == "weather" || id == "sky" || id == "") Weather.Refresh(); if (id == "files" || id == "") System.Threading.Tasks.Task.Run(new Action(Takeover.Apply)); if (id == "search" || id == "") StartMenu.Warm(); if (id == "bar" || id == "dock" || id == "") Rebuild(); else foreach (Bar b in bars) b.Choose(); if (id == "bell" || id == "bar" || id == "") Notify.Gate(); if (id == "bell") Toast.Clear();
        }
        static void Watch()
        {
            if (Environment.TickCount - born < 60000) HideTaskbar();   // at sign-in the taskbar appears after Halo: hide it at once
            if (gaming && Flyout.Open == null && !panel && ++skip % 5 != 0) return;   // look less often while a game is running
            if (Snip.IsOpen) return; POINT p; N.GetCursorPos(out p); bool any = false;
            foreach (Bar b in bars) { bool f = Tiler.FullscreenOn(b.M); any |= f; GameLine.Watch(b.M, f); bool mine = Flyout.Open != null && Flyout.Open.M.Handle == b.M.Handle; panel = f && mine; var v = f && !mine || !Parts.On("bar") ? Visibility.Hidden : Visibility.Visible; if (b.Visibility != v) b.Visibility = v; foreach (Dock d in docks) if (d.M.Handle == b.M.Handle) d.Watch(p, f); }
            gaming = any;  keys.Enable(!Tiler.Playing());
            if (Taskbar.Wanted && DateTime.Now > trayUntil)
            { IntPtr t = Taskbar.Main; string c = N.Class(N.GetForegroundWindow()); if (!N.Rect(t).Has(p.X, p.Y) && c != "Shell_TrayWnd" && c != "TopLevelWindowForOverflowXamlIsland" && c != "XamlExplorerHostIslandWindow") { Taskbar.Wanted = false; HideTaskbar(); } }
        }
        static bool gaming, tray, panel; static int skip, thin, born = Environment.TickCount; static DateTime trayUntil;
        public static void ShowTray() { Taskbar.Wanted = !Taskbar.Wanted; trayUntil = DateTime.Now.AddSeconds(6); Taskbar.Apply(); if (Taskbar.Wanted) Later(120, delegate { N.Focus(Taskbar.Main); }); }

        static void Do(string a, int n)
        {
            if (Takeover.Do(a)) return; if (a == "notify") { NotifyCenter.Toggle(bars.Find(x => x.M.Handle == Takeover.Here().Handle) ?? bars[0]); return; }
            if (a == "start" || a == "launcher") StartMenu.Toggle(Tiler.Mons[0]); else if (a == "overview") Overview.Toggle(); else if (a == "tiling") { Tiler.SetTiling(!Config.Now.Tiling); Config.Save(); } else if (a == "layout" && !Config.Now.Tiling) { Bar b = bars.Find(x => x.M.Handle == Tiler.ActiveMon().Handle) ?? bars[0]; LayoutPanel.Toggle(b, (b.M.Full.L + b.M.Full.R) / 2); } else if (a == "terminal") Apps.Open(Config.Now.Terminal, null); else Tiler.Act(a, n);
        }
        static bool ending;   // Windows is closing
        public static void Quit()
        {
            if (leaving) return; leaving = true; Log.Write("quitting"); if (!ending) IdleSaver.Stop(); WinKeep.All(); AppKeep.Freeze(); Takeover.Release();
            if (ending)   // Windows closes: every second counts, or Windows shows its own "still open" page. Nothing on the screen has to be put back; if Windows stays after all, the watcher does that.
            {
                try { DeskWindow.Save(); } catch (Exception) { } try { Files.Finish(); } catch (Exception) { } Log.Write("stopped with Windows"); N.TerminateProcess(N.GetCurrentProcess(), 0);
            }
            try { GameLine.Clear(); Clips.Stop(); } catch (Exception e) { Log.Write("quit: " + e.Message); }
            try { if (keys != null) keys.Enable(false); Switcher.Stop(); Clear(); try { Audio.Stop(); Tray.Stop(); } catch (Exception e) { Log.Write("quit: " + e.Message); } Tiler.Stop(); } catch (Exception e) { Log.Write("quit: " + e.Message); }
            if (!ending) { Backdrop.Back(); Taskbar.Wanted = true; Taskbar.Restore(); WindowsPopup.Give(); } try { DeskWindow.Save(); } catch (Exception) { } Night.Give(); app.Shutdown(0);
        }
    }
}

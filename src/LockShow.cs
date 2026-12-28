using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq; using System.Reflection; using System.Runtime.InteropServices; using System.Threading; using System.Windows; using System.Windows.Controls; using System.Windows.Input; using System.Windows.Interop; using System.Windows.Media; using System.Windows.Media.Animation; using System.Windows.Media.Imaging; using System.Windows.Threading; using Microsoft.Win32;
namespace Halo
{
    // The living lock screen. It is an ordinary Windows screen saver with "ask for the password" on, so the safety stays with Windows: a key or a click, or the
    // end of this program for whatever reason, brings Windows' own sign-in. What it shows is made of parts that can be switched on and off. The drawing is in LockView.cs.
    public static class LockShow
    {
        public static readonly string[] Parts = { "weather", "music", "status", "stars", "light", "seconds" }, Names = { "Weather", "Music that is playing", "Processor and memory", "Stars", "Light around the ring", "Seconds" };
        public static readonly string[] More = { "greeting", "hours", "battery" }, MoreNames = { "Greeting with your name", "Weather of the next hours", "Battery" };
        const string Desk = @"Control Panel\Desktop", Value = "SCRNSAVE.EXE"; const int Never = 599940; static readonly string[] kept = { Value, "ScreenSaveActive", "ScreenSaverIsSecure", "ScreenSaveTimeOut" };
        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)] static extern bool Spi(uint a, uint n, IntPtr p, uint f);
        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)] static extern bool Ask(uint a, uint n, out int v, uint f);
        [DllImport("user32.dll")] static extern IntPtr GetDesktopWindow();
        static string Me { get { return Assembly.GetExecutingAssembly().Location; } }
        static string Note { get { return Path.Combine(Config.Dir, "screensaver-before.txt"); } }
        public static bool Has(string part) { return Array.IndexOf(More, part) >= 0 ? !Config.Now.LockMore.Off.Contains(part) : Config.Now.LockParts.Contains(part); }
        public static void Set(string part, bool on)
        {
            if (Array.IndexOf(More, part) >= 0) { Config.Now.LockMore.Off.Remove(part); if (!on) Config.Now.LockMore.Off.Add(part); return; }
            var l = new List<string>(Config.Now.LockParts); l.Remove(part); if (on) l.Add(part); Config.Now.LockParts = l;
        }
        static string Saver() { using (var k = Registry.CurrentUser.OpenSubKey(Desk)) return k == null ? "" : k.GetValue(Value) as string ?? ""; }
        public static bool Ours { get { return string.Equals(Saver(), Me, StringComparison.OrdinalIgnoreCase); } }
        // At the start. A Halo that was moved or installed again takes its place back; so does one whose place was empty. Another screen saver is kept in a note and comes back when this is switched off.
        public static void Begin()
        {
            if (App.Preview) return; try { LockArt.Prepare(); if (Config.Now.LockShow && (!Ours || !File.Exists(Note))) Apply(); if (SignInFeed.Installed) Media.Changed += SignInFeed.Write; LockPicture.Begin(); } catch (Exception e) { Log.Write("lock screen: " + e.Message); }
        }
        internal static bool Halos(string file) { try { return Path.GetFileName((file ?? "").Trim('"')).StartsWith("Halo", StringComparison.OrdinalIgnoreCase); } catch (ArgumentException) { return false; } }
        static void Keep()
        {
            if (File.Exists(Note)) return; using (var k = Registry.CurrentUser.OpenSubKey(Desk)) { bool mine = Halos(k == null ? "" : k.GetValue(Value) as string); File.WriteAllLines(Note, kept.Select(n => { object v = k == null || mine && n == Value ? null : k.GetValue(n); return n + "|" + (v == null ? "-" : "=" + v); }).ToArray()); }
        }
        public static void Apply()
        {
            if (App.Preview) return; if (!Config.Now.LockShow) { Back(); return; }
            Keep(); if (!Ours) using (var k = Registry.CurrentUser.CreateSubKey(Desk)) k.SetValue(Value, Me); Spi(0x77, 1, IntPtr.Zero, 3); Spi(0x0F, (uint)(Config.Now.LockIdle > 0 ? Config.Now.LockIdle * 60 : Never), IntPtr.Zero, 3); Spi(0x11, 1, IntPtr.Zero, 3);
        }
        // The screen saver of before. Also for the uninstaller.
        public static void Back()
        {
            if (App.Preview) return; try
            {
                if (!Halos(Saver())) { if (File.Exists(Note)) File.Delete(Note); return; } var was = new Dictionary<string, string>(); if (File.Exists(Note)) foreach (string l in File.ReadAllLines(Note)) { int i = l.IndexOf('|'); if (i > 0 && l.Length > i + 1 && l[i + 1] == '=') was[l.Substring(0, i)] = l.Substring(i + 2); }
                string old; was.TryGetValue(Value, out old); using (var k = Registry.CurrentUser.CreateSubKey(Desk)) if (string.IsNullOrEmpty(old)) k.DeleteValue(Value, false); else k.SetValue(Value, old);
                int n; string s; Spi(0x77, was.TryGetValue("ScreenSaverIsSecure", out s) && s == "1" ? 1u : 0, IntPtr.Zero, 3); if (was.TryGetValue("ScreenSaveTimeOut", out s) && int.TryParse(s, out n) && n > 0) Spi(0x0F, (uint)n, IntPtr.Zero, 3); Spi(0x11, !string.IsNullOrEmpty(old) && was.TryGetValue("ScreenSaveActive", out s) && s == "1" ? 1u : 0, IntPtr.Zero, 3); if (File.Exists(Note)) File.Delete(Note);
            }
            catch (Exception e) { Log.Write("lock screen, back: " + e.Message); }
        }
        // Lock, from Halo's menus. Windows starts its screen saver on a desktop of its own. When it does not, for whatever reason, the PC is locked the ordinary way.
        public static void Lock()
        {
            if (App.Preview) return; if (Flyout.Open != null) Flyout.Open.Shut(); if (!Config.Now.LockShow) { N.LockWorkStation(); return; }
            started.Reset(); try { if (!Ours) Apply(); } catch (Exception e) { Log.Write("lock screen: " + e.Message); } if (!Ours) { N.LockWorkStation(); return; }
            Wait(250, delegate { if (!N.PostMessage(GetDesktopWindow(), 0x112, new IntPtr(0xF140), IntPtr.Zero)) { N.LockWorkStation(); return; } Wait(1500, delegate { int on; double age; bool locked; if (Ask(0x72, 0, out on, 0) && on != 0 || Welcome.Session(out age, out locked) && locked || started.WaitOne(0)) return; Log.Write("lock screen: Windows did not start it"); N.LockWorkStation(); }); });
        }
        static readonly EventWaitHandle started = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\HaloLockShow");   // set by the program that shows it
        static void Wait(int ms, Action a) { var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += delegate { t.Stop(); a(); }; t.Start(); }

        // Halo.exe /s : Windows starts the screen saver. /p and /c belong to the old Windows dialog.
        public static int Run(string[] a)
        {
            string x = a[0].ToLowerInvariant(); if (x.StartsWith("/p") || x.StartsWith("/c")) return 0; started.Set(); Config.Load();
            try
            {
                Timeline.DesiredFrameRateProperty.OverrideMetadata(typeof(Timeline), new FrameworkPropertyMetadata(30)); var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; app.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e) { e.Handled = true; Log.Write("lock screen: " + e.Exception); app.Shutdown(); };
                app.Startup += delegate { Open(app); }; app.Run();
            }
            catch (Exception e) { Log.Write("lock screen: " + e); }
            finally { SignInFeed.Seen(); N.LockWorkStation(); } return 0;   // Windows allows a few seconds' grace; this closes that gap
        }
        // Keys that do something of their own while the PC is locked: louder, softer, next song.
        internal static bool Goes(Key k) { return !(k == Key.VolumeUp || k == Key.VolumeDown || k == Key.VolumeMute || k == Key.MediaNextTrack || k == Key.MediaPreviousTrack || k == Key.MediaPlayPause || k == Key.MediaStop || k == Key.PrintScreen || k == Key.None); }
        static void Open(Application app)
        {
            BitmapSource art = null, plate = null; string part = LockArt.PartNow(); foreach (string p in new[] { part, "dusk", "night", "day", "dawn" }) if (LockArt.Ready(p)) try { art = Load(LockArt.Layer(p)); plate = Load(LockArt.Plate(p)); break; } catch (Exception e) { art = null; Log.Write("lock screen picture: " + e.Message); }
            DateTime born = DateTime.Now, moved = DateTime.MinValue; bool ended = false, still = false; var views = new List<LockView>(); var wins = new List<Window>(); POINT from; N.GetCursorPos(out from);
            Action end = delegate { if (ended) return; ended = true; app.Shutdown(); }; Func<bool> early = () => (DateTime.Now - born).TotalMilliseconds < 600; Action<bool> pointer = on => { foreach (Window w in wins) w.Cursor = on ? Cursors.Arrow : Cursors.None; };
            foreach (Mon m in N.Monitors())
            {
                var v = new LockView(art, plate, m.Full.W / m.Scale, m.Full.H / m.Scale, m.Primary); views.Add(v); var w = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Topmost = true, Background = Brushes.Black, Content = v.Root, Cursor = Cursors.None, Title = "Halo lock screen", Left = m.Full.L, Top = m.Full.T, Width = 100, Height = 100, FontFamily = Ui.Font }; Mon k = m;
                w.SourceInitialized += delegate { IntPtr h = new WindowInteropHelper(w).Handle; N.Attr(h, 33, 1); N.SetWindowPos(h, new IntPtr(-1), k.Full.L, k.Full.T, k.Full.W, k.Full.H, 0); };
                // Only a key, a click or a touch goes on. Moving the mouse shows the pointer, so the buttons of the music can be used; nothing here ever takes the keyboard, so Enter always means "go on".
                w.PreviewKeyDown += delegate(object s, KeyEventArgs e) { Key key = e.Key == Key.System ? e.SystemKey : e.Key; if (!Goes(key)) return; e.Handled = true; if (!early() && !e.IsRepeat) end(); };
                w.PreviewMouseDown += delegate(object s, MouseButtonEventArgs e) { if (v.Holds(e.OriginalSource as DependencyObject)) return; e.Handled = true; if (!early()) end(); };
                w.PreviewMouseMove += delegate { POINT p; N.GetCursorPos(out p); if (Math.Abs(p.X - from.X) + Math.Abs(p.Y - from.Y) < 6) return; from = p; if (moved == DateTime.MinValue) pointer(true); moved = DateTime.Now; if (still) { still = false; foreach (LockView y in views) y.Move(true); } };
                w.Closed += delegate { end(); }; w.Show(); wins.Add(w);
            }
            if (wins.Count == 0) { end(); return; } wins[0].Activate(); Keyboard.Focus(wins[0]); foreach (LockView v in views) v.Begin(); if (art == null) Sketch(part, views);
            if (Has("weather") || Has("hours")) Weather.Refresh(); if (Has("music")) Media.Refresh(); int n = 0; var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            t.Tick += delegate
            {
                n++; if (moved != DateTime.MinValue && (DateTime.Now - moved).TotalSeconds > 3) { moved = DateTime.MinValue; pointer(false); } if (n % 4 == 0 && Has("music")) Media.Refresh(); if ((n % 1800 == 0 || Weather.Text == "" && n % 60 == 0) && (Has("weather") || Has("hours"))) Weather.Refresh(); foreach (LockView v in views) v.Tick(n);
                if (!still && n % 20 == 0) { int p; bool plugged; bool laptop = HaloGlow.Stage.Power(out p, out plugged); if (n > (laptop && !plugged ? 240 : 1800)) { still = true; foreach (LockView v in views) v.Move(false); } }   // nobody looks any more: after 15 minutes, on a battery after two, only the clock still moves
            }; t.Start(); foreach (LockView v in views) v.Tick(0);
        }
        // A new PC, where the large pictures are not painted yet: a small one is made in a second and slides under the ring.
        static void Sketch(string part, List<LockView> views)
        {
            Dispatcher ui = Dispatcher.CurrentDispatcher; var t = new Thread(delegate() { try { BitmapSource b = LockDraw.Paint("a", part, false, 640, 360, 1); ui.BeginInvoke(new Action(delegate { foreach (LockView v in views) v.Wear(b); })); } catch (Exception e) { Log.Write("lock screen sketch: " + e.Message); } }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }; t.Start();
        }
        static BitmapSource Load(string f) { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.UriSource = new Uri(f); b.EndInit(); b.Freeze(); return b; }

        // For checking: the picture without the movement.
        internal static void Pictures(string dir)
        {
            if (!App.Asked("lockshow")) return; var parts = Config.Now.LockParts; var off = Config.Now.LockMore.Off; string text = Weather.Text; var sky = Forecast.Sky; string city = Config.Now.City; try
            {
                Config.Now.LockParts = Parts.Take(5).ToList(); Config.Now.LockMore.Off = new List<string>(); Weather.Text = "12\u00B0 Partly cloudy"; Config.Now.City = "Sample Town"; Forecast.Sky = LockView.Sample();
                foreach (string part in new[] { "dusk", "day" }) { BitmapSource b = LockDraw.Paint("a", part, true, 960, 540, 1), c = LockDraw.Paint("a", part, false, 960, 540, 1); foreach (int[] z in new[] { new[] { 1920, 1080 }, new[] { 1440, 900 }, new[] { 1366, 768 }, new[] { 1024, 768 }, new[] { 720, 1280 }, new[] { 2560, 1080 } }) { if (part == "day" && z[0] != 1920) continue; var v = new LockView(b, c, z[0], z[1], true) { Fake = LockView.Song_(), Power = 64 }; v.Tick(4); App.Shoot(v.Root, z[0], z[1], "lockshow-" + part + "-" + z[0] + "x" + z[1]); } }
                { var v = new LockView(null, null, 1920, 1080, true) { Power = 9 }; v.Wear(LockDraw.Paint("a", "dusk", false, 640, 360, 1)); v.Tick(4); App.Shoot(v.Root, 1920, 1080, "lockshow-new-pc"); }
            }
            finally { Config.Now.LockParts = parts; Config.Now.LockMore.Off = off; Weather.Text = text; Forecast.Sky = sky; Config.Now.City = city; }
        }
    }

    // What this desktop calls itself. Windows keeps its own name for itself: programs and updates depend on that.
    public static class Os { public const string Name = "HaloOS 12 Pro", Version = "26H2", Full = Name + " " + Version; }
}

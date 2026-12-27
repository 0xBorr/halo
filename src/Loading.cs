using System; using System.Collections.Generic; using System.Diagnostics; using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging; using System.Globalization; using System.IO; using System.IO.MemoryMappedFiles; using System.Linq; using System.Runtime.InteropServices; using System.Threading; using Microsoft.Win32;
namespace Halo
{
    // What Halo has finished so far, for the loading screen, which is a program of its own.
    static class LoadNote
    {
        const string Name = "Local\\HaloLoad"; public const int Settings = 1, Dock = 2, AppList = 4, Warm = 8; static MemoryMappedFile map; static int bits;
        public static void Begin() { try { map = MemoryMappedFile.CreateOrOpen(Name, 16); bits = 0; Put(); } catch (Exception e) { Log.Write("loading: " + e.Message); } }
        static void Put() { if (map != null) using (var v = map.CreateViewAccessor()) v.Write(0, bits); }
        public static void Done(int what) { if (map == null || (bits & what) != 0) return; bits |= what; try { Put(); } catch (Exception) { } }
        public static int Read() { try { using (var m = MemoryMappedFile.OpenExisting(Name)) using (var v = m.CreateViewAccessor()) return v.ReadInt32(0); } catch (Exception) { return 0; } }
    }

    // The steps, how long they took the last times, and how far it is now.
    class LoadPlan
    {
        public static readonly string[] Steps = { "Starting HaloOS", "Building the top bar and dock", "Loading your apps", "Starting Wallpaper Engine", "Loading your wallpaper", "Starting your other apps", "Making everything ready" };
        readonly double[] took; readonly double[] real = new double[N]; double at, shown; int step; bool done; public string Extra = "";
        public LoadPlan(double[] before) { took = before != null && before.Length == N ? before : new double[] { 1500, 2500, 800, 4000, 1200, 6000, 3000 }; } public const int N = 7;
        public int Step { get { return step; } } public double Shown { get { return shown; } } public string Text { get { return done ? "Ready" : Steps[step]; } } public bool Full { get { return done && shown > 99.6; } } public double[] Real { get { return real; } }
        // now: the first step that is not finished, N = all are. ms: since the last call.
        public void Go(int now, double ms)
        {
            if (!done) { real[step] += ms; at += ms; if (now > step) { step = Math.Min(N - 1, now); at = 0; if (now >= N) done = true; } }
            double all = took.Sum(), before = took.Take(step).Sum(), x = at / Math.Max(1, took[step]), part = x < 0.8 ? x : 0.8 + 0.18 * (1 - Math.Exp(-(x - 0.8) * 2.2)), goal = done ? 100 : Math.Min(99, (before + took[step] * part) / all * 100); if (goal > shown) shown += (goal - shown) * Math.Min(1, ms / (done ? 110.0 : 260.0)); if (done && shown > 99.6) shown = 100;
        }
        public string Left { get { if (done) return ""; double s = (took.Skip(step + 1).Sum() + Math.Max(0, took[step] - at)) / 1000; return s < 1 ? "almost there" : "about " + Math.Ceiling(s).ToString("0", CultureInfo.InvariantCulture) + " s left"; } }
        static string FileName { get { return Path.Combine(Config.Dir, "loading-times.txt"); } }
        public static double[] Before() { try { var d = File.ReadAllLines(FileName).Select(l => double.Parse(l, CultureInfo.InvariantCulture)).ToArray(); return d.Length == N && d.All(x => x >= 0 && x < 60000) && d.Sum() > 500 ? d : null; } catch (Exception) { return null; } }
        public void Keep() { try { File.WriteAllLines(FileName, real.Select((r, i) => Math.Max(50, took[i] * 0.35 + r * 0.65).ToString("0", CultureInfo.InvariantCulture)).ToArray()); } catch (Exception) { } }
    }

    // Looks around on its own thread, so the picture never stutters.
    class LoadWatch
    {
        volatile int step; volatile string extra = ""; volatile bool stop; public int Step { get { return step; } } public string Extra { get { return extra; } }
        public LoadWatch(uint halo)
        {
            var t = new Thread(delegate()
            {
                bool wall = Welcome.WallpaperStarts(); if (wall) Welcome.WallpaperNow(); var names = Startup(); int n = 0; var since = Stopwatch.StartNew(); long i0 = 0, t0 = 0; double busy = 100; long last = 0, settled = 0; int here = 0; var bar = new EventWaitHandle(false, EventResetMode.ManualReset, "Local\\HaloReady");
                while (!stop)
                {
                    try
                    {
                        int b = LoadNote.Read(); bool gone = !Welcome.Alive(halo), up = gone || bar.WaitOne(0); int s = !gone && (b & LoadNote.Settings) == 0 && !up ? 0 : !up ? 1 : !gone && (b & LoadNote.AppList) == 0 ? 2 : !wall || Welcome.WallpaperShown() ? 5 : Process.GetProcessesByName("wallpaper64").Length + Process.GetProcessesByName("wallpaper32").Length == 0 ? 3 : 4;
                        if (since.ElapsedMilliseconds - last >= 700) { long i, k, u; if (Halo.N.GetSystemTimes(out i, out k, out u)) { long t1 = k + u; if (t0 != 0 && t1 > t0) busy = busy * 0.4 + 0.6 * (100 - 100.0 * (i - i0) / (t1 - t0)); i0 = i; t0 = t1; } last = since.ElapsedMilliseconds; }
                        // Everything of Halo is prepared, the apps that start with Windows are there, and the processor has come to rest: only then the desktop does not stutter. Each has an end, so one slow app never holds everybody up.
                        if (s == 5 && !gone) { if ((b & LoadNote.Warm) != 0 && (here >= names.Count || since.ElapsedMilliseconds > 30000)) { if (settled == 0) settled = since.ElapsedMilliseconds; long rest = since.ElapsedMilliseconds - settled; s = rest > 1400 && busy < 40 || rest > 12000 ? LoadPlan.N : 6; } } else if (s == 5) s = LoadPlan.N; if (s > step) step = s;
                        if (n++ % 6 == 0 && names.Count > 0) { var run = new HashSet<string>(Process.GetProcesses().Select(p => { using (p) return p.ProcessName; }), StringComparer.OrdinalIgnoreCase); here = names.Count(run.Contains); extra = "startup apps " + here + " of " + names.Count; }
                    }
                    catch (Exception) { }
                    Thread.Sleep(150);
                }
            }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }; t.Start();
        }
        public void Stop() { stop = true; }
        static List<string> Startup()
        {
            var o = new HashSet<string>(StringComparer.OrdinalIgnoreCase); foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine }) try
                {
                    using (var k = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")) using (var a = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run")) if (k != null) foreach (string n in k.GetValueNames())
                            { byte[] b = a == null ? null : a.GetValue(n) as byte[]; if (b != null && b.Length > 0 && (b[0] & 1) == 1) continue; string e = Exe(k.GetValue(n) as string); if (e != null && !e.Equals("Halo", StringComparison.OrdinalIgnoreCase) && !e.Equals("HaloOS", StringComparison.OrdinalIgnoreCase)) o.Add(e); }
                } catch (Exception) { } return o.ToList();
        }
        internal static string Exe(string cmd) { if (cmd == null) return null; int i = cmd.IndexOf(".exe", StringComparison.OrdinalIgnoreCase); if (i < 0) return null; string p = cmd.Substring(0, i).Trim('"', ' '); return p.Substring(p.LastIndexOf('\\') + 1); }
    }

    // One line of text with a bar under it, on top of the big picture.
    sealed class LoadStrip : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] struct PT { public int X, Y; } [StructLayout(LayoutKind.Sequential)] struct BLEND { public byte Op, Flags, Alpha, Format; }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateWindowEx(int ex, string c, string n, int s, int x, int y, int w, int h, IntPtr p, IntPtr m, IntPtr i, IntPtr l); [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dc, ref PT at, ref PT size, IntPtr src, ref PT from, uint key, ref BLEND b, uint f); [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr d); [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr d); [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr d, IntPtr o); [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
        readonly IntPtr h; readonly int w, t, x, y; readonly float s; string was = "";
        public LoadStrip(Rectangle screen, PointF under, float unit)
        {
            s = unit; w = (int)(400 * s); t = (int)(86 * s); x = screen.X + (int)under.X - w / 2; y = screen.Y + (int)under.Y; h = CreateWindowEx(0x8 | 0x80 | 0x80000 | 0x20 | 0x08000000, "Static", "Halo", unchecked((int)0x80000000), x, y, w, t, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        }
        public void Raise() { N.SetWindowPos(h, new IntPtr(-1), 0, 0, 0, 0, 0x53); }
        public static Bitmap Draw(int w, int t, float s, string left, string right, string low, double part)   // part below 0: no bar
        {
            var b = new Bitmap(w, t, PixelFormat.Format32bppPArgb); using (var g = Graphics.FromImage(b)) using (var f = new Font("Segoe UI", 16 * s, FontStyle.Regular, GraphicsUnit.Pixel)) using (var small = new Font("Segoe UI", 13 * s, FontStyle.Regular, GraphicsUnit.Pixel)) using (var white = new SolidBrush(Color.FromArgb(225, 255, 255, 255))) using (var dim = new SolidBrush(Color.FromArgb(135, 255, 255, 255))) using (var far = new StringFormat { Alignment = StringAlignment.Far }) using (var mid = new StringFormat { Alignment = StringAlignment.Center })
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias; if (right == "") g.DrawString(left, f, white, new RectangleF(0, 2 * s, w, 26 * s), mid); else { g.DrawString(left, f, white, new RectangleF(0, 2 * s, w - 60 * s, 26 * s)); g.DrawString(right, f, white, new RectangleF(w - 90 * s, 2 * s, 90 * s, 26 * s), far); }
                if (part >= 0) { float y = 36 * s, k = 4 * s, a = 3 * s, l = w - 6 * s; using (var back = new Pen(Color.FromArgb(38, 255, 255, 255), k) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(back, a + k / 2, y, a + l - k / 2, y); float e = a + k / 2 + (float)((l - k) * Math.Max(0.004, Math.Min(1, part))); using (var br = new LinearGradientBrush(new PointF(a - 1, 0), new PointF(a + l + 1, 0), Color.FromArgb(235, 214, 222, 255), Color.FromArgb(245, 255, 214, 178))) using (var p = new Pen(br, k) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(p, a + k / 2, y, e, y); }
                if (low != "") g.DrawString(low, small, dim, new RectangleF(0, 50 * s, w, 24 * s), mid);
            } return b;
        }
        public void Put(string left, string right, string low, double part, double strength)
        {
            left = Lang.T(left); low = Lang.T(low); byte a = (byte)(255 * Math.Max(0, Math.Min(1, strength))); string now = left + right + low + (int)(part * w) + "|" + a; if (now == was) return; bool first = was == ""; was = now;
            using (Bitmap b = Draw(w, t, s, left, right, low, part)) { IntPtr bm = b.GetHbitmap(Color.FromArgb(0)), dc = CreateCompatibleDC(IntPtr.Zero), old = SelectObject(dc, bm); var at = new PT { X = x, Y = y }; var size = new PT { X = w, Y = t }; var from = new PT(); var bl = new BLEND { Alpha = a, Format = 1 }; UpdateLayeredWindow(h, IntPtr.Zero, ref at, ref size, dc, ref from, 0, ref bl, 2); SelectObject(dc, old); DeleteObject(bm); DeleteDC(dc); }
            if (first) Raise();
        }
        public void Dispose() { DestroyWindow(h); }
    }

    // While the loading screen is up, nothing of Halo itself is on the screen: every window is made and drawn, but stays behind a curtain.
    static class Curtain
    {
        static readonly List<IntPtr> behind = new List<IntPtr>(); static Process show; static EventWaitHandle lift; static volatile bool down; static readonly Stopwatch since = new Stopwatch();
        public static void Close(Process p) { if (p == null) return; show = p; lift = new EventWaitHandle(false, EventResetMode.ManualReset, "Local\\HaloLift"); lift.Reset(); down = true; since.Start(); }
        public static bool Down { get { return down; } }   // Halo's own keys wait too
        public static void Hide(IntPtr h) { if (!down) return; behind.Add(h); N.Attr(h, 13, 1); }
        public static void Wait()   // on the UI thread
        {
            if (!down) return; var t = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(40) }; t.Tick += delegate { bool over; try { over = show.HasExited; } catch (Exception) { over = true; } if (!over && !lift.WaitOne(0) && since.ElapsedMilliseconds < Welcome.Limit) return; t.Stop(); down = false; foreach (IntPtr h in behind) if (N.IsWindow(h)) N.Attr(h, 13, 0); behind.Clear(); KeySound.Ui("hello"); show.Dispose(); }; t.Start();
        }
        public static void Open() { try { using (var e = new EventWaitHandle(false, EventResetMode.ManualReset, "Local\\HaloLift")) e.Set(); } catch (Exception) { } }   // from the loading screen
    }

    // Letters typed between the Windows key and the moment the search box can take them are kept, then typed into it.
    static class Typed
    {
        static readonly object gate = new object(); static readonly List<byte> kept = new List<byte>(); static readonly HashSet<uint> held = new HashSet<uint>(); static long until; static bool on;
        internal static bool Letter(uint vk) { return vk >= 0x30 && vk <= 0x5A || vk == 0x20 || vk >= 0xBA && vk <= 0xC0 || vk >= 0xDB && vk <= 0xDF || vk == 0xE2 || vk >= 0x60 && vk <= 0x6F; }
        public static void Begin() { lock (gate) { on = true; kept.Clear(); until = Stopwatch.GetTimestamp() + Stopwatch.Frequency * 9 / 10; } }
        public static bool Eat(uint vk, bool down)   // on the keyboard thread
        {
            lock (gate)
            {
                if (!down) return held.Remove(vk); if (!on) return false; if (Stopwatch.GetTimestamp() > until) { Flush(); return false; }
                if (!Letter(vk) || Key(0x11) || Key(0x12) || Key(0x5B) || Key(0x5C)) return false; if (kept.Count < 40) kept.Add((byte)vk); held.Add(vk); return true;
            }
        }
        static bool Key(int k) { return (N.GetAsyncKeyState(k) & 0x8000) != 0; }
        public static void Flush() { byte[] all; lock (gate) { if (!on) return; on = false; all = kept.ToArray(); kept.Clear(); } foreach (byte b in all) N.Tap(b); }
        public static void Drop() { lock (gate) { on = false; kept.Clear(); } }
    }

    // The plain colour that Windows shows before the wallpaper is there: as dark as Halo's loading screen, so the two run into each other. A picture of your own stays.
    static class Backdrop
    {
        [DllImport("user32.dll")] static extern bool SetSysColors(int n, int[] what, int[] color); [DllImport("user32.dll")] static extern int GetSysColor(int n); const int Dark = 14 | 16 << 8 | 23 << 16; static string Old { get { return Path.Combine(Config.Dir, "background-before.txt"); } }
        public static void Apply()
        {
            try
            {
                if (App.Preview) return; using (var d = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop")) if (d == null || (d.GetValue("WallPaper") as string ?? "") != "") return; int now = GetSysColor(1); if (now == Dark) return; if (!File.Exists(Old)) File.WriteAllText(Old, now.ToString(CultureInfo.InvariantCulture)); Put(Dark);
            }
            catch (Exception e) { Log.Write("background: " + e.Message); }
        }
        public static void Back() { try { int c; if (File.Exists(Old) && int.TryParse(File.ReadAllText(Old), out c)) { if (GetSysColor(1) == Dark) Put(c); File.Delete(Old); } } catch (Exception e) { Log.Write("background: " + e.Message); } }
        static void Put(int c) { using (var k = Registry.CurrentUser.CreateSubKey(@"Control Panel\Colors")) k.SetValue("Background", (c & 255) + " " + (c >> 8 & 255) + " " + (c >> 16 & 255)); SetSysColors(1, new[] { 1 }, new[] { c }); }
    }

    // The screen for sleep, restart and shutting down. A program of its own, so it stays while everything else closes.
    static class Farewell
    {
        [DllImport("kernel32.dll")] static extern bool SetProcessShutdownParameters(uint level, uint flags); static DateTime asked;
        internal static string Kind(string args) { string a = " " + (args ?? "").ToLowerInvariant() + " "; if (a.Contains(" /l ")) return "signout"; if (!a.Contains(" /t 0 ")) return null; return a.Contains(" /r ") ? "restart" : a.Contains(" /s ") ? "shutdown" : null; }
        public static bool Go(string kind)
        {
            if (kind == null || App.Preview || Config.Now.AnimationMs == 0 || !Parts.On("farewell")) return false; if ((DateTime.Now - asked).TotalSeconds < 4) return true; asked = DateTime.Now; KeySound.Ui("bye");
            try { if (Flyout.Open != null) Flyout.Open.Shut(); using (Process.Start(new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location, "--farewell " + kind + " " + Process.GetCurrentProcess().Id) { UseShellExecute = false })) { } return true; } catch (Exception e) { Log.Write("farewell: " + e.Message); return false; }
        }
        public static void Sleep() { if (!Go("sleep")) ThreadPool.QueueUserWorkItem(delegate { N.SetSuspendState(false, false, false); }); }
        static void Do(string kind, bool force)
        {
            if (kind == "sleep") { N.SetSuspendState(false, false, false); return; } if (PowerOff.Do(kind, force)) return; string a = kind == "restart" ? "/r /t 0" : kind == "signout" ? "/l" : "/s /t 0"; using (Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "shutdown.exe"), a) { UseShellExecute = false, CreateNoWindow = true })) { }
        }
        internal static string[] Words(string k) { return k == "sleep" ? new[] { "Good night", "Going to sleep" } : k == "restart" ? new[] { "Back in a moment", "Restarting" } : k == "signout" ? new[] { "See you soon", "Signing out" } : new[] { "See you soon", "Shutting down" }; }
        public static int Run(string[] a)
        {
            string kind = a.Length > 1 ? a[1] : ""; uint halo; if (a.Length < 3 || !uint.TryParse(a[2], out halo) || Array.IndexOf(new[] { "sleep", "restart", "signout", "shutdown" }, kind) < 0) return 2; SetProcessShutdownParameters(0x100, 0); bool sent = false; Welcome.Show up = null; Action go = delegate { if (sent) return; sent = true; if (kind != "sleep") Shade.Hide(); Do(kind, up != null && up.Force); };   // among the last to be closed
            try { Config.Load(); Lang.Begin(); using (var guard = new KeyGuard()) using (var show = up = new Welcome.Show(HaloGlow.Pane.Screens(), halo) { Keys = guard }) show.Part(Words(kind)[0], Welcome.Name(), Words(kind)[1], go, kind == "sleep"); }
            catch (Exception e) { Log.Write("farewell: " + e); go(); } if (sent && kind != "sleep" && !PowerOff.Closing) Shade.Back(); return 0;
        }
    }
}

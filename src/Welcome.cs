using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WinLock = Windows.System.UserProfile.LockScreen;

namespace Halo
{
    // Greeting right after sign-in: the ring that flew away on the sign-in screen comes back, light writes the name, and it stays until Halo and the wallpaper are really there. Then it fades.
    // It is a program of its own (Halo.exe --welcome), the very first thing Halo starts: it waits for nothing, nothing can make it stutter, and its memory is gone afterwards.
    public static class Welcome
    {
        public const int Limit = 84000, Longest = 75000;   // ms after which it is gone whatever happens
        static int logged;

        // From Main, before Halo loads anything.
        public static Process Play()
        {
            try { return Process.Start(new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location, "--welcome " + Process.GetCurrentProcess().Id) { UseShellExecute = false }); } catch (Exception e) { Fault(e); return null; }
        }
        [DllImport("kernel32.dll")] static extern ulong GetTickCount64();
        // In that other program.
        public static int Run(string[] a)
        {
            using (new Timer(delegate { N.TerminateProcess(N.GetCurrentProcess(), 0); }, null, Limit, Timeout.Infinite))   // also when the drawing itself should hang
            try
            {
                int halo; if (a.Length < 2 || !int.TryParse(a[1], out halo)) return 0; try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.AboveNormal; } catch { }
                if (!JustSignedIn() || FullscreenInFront()) return 0; using (var guard = new KeyGuard()) using (var dark = new Dark()) { var ready = new Thread(Config.Load) { IsBackground = true }; ready.Start();   // the graphics card gets ready at the same time
                using (var show = new Show(Screens(), (uint)halo) { Keys = guard, Cover = dark }) { if (!ready.Join(1500) || Config.Now.AnimationMs == 0 || !Config.Now.Welcome) return 0; Lang.Begin(); show.Play(First() ? HaloGlow.Stage.Hello(DateTime.Now.Hour) : "Welcome back", Name(), (uint)halo); } }
            }
            catch (Exception e) { Fault(e); }
            return 0;
        }
        static List<HaloGlow.Pane.Screen> Screens() { return HaloGlow.Pane.Screens(); }
        // Is this the first sign-in since the PC was switched on? With "fast startup" Windows only sleeps deeply, so the time of the last shutdown counts as well.
        static bool First()
        {
            try
            {
                string file = System.IO.Path.Combine(Config.Dir, "welcomed.txt"), down = ""; using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Windows")) { byte[] b = k == null ? null : k.GetValue("ShutdownTime") as byte[]; if (b != null) down = BitConverter.ToString(b); }
                string was = File.Exists(file) ? File.ReadAllText(file) : ""; DateTime boot = DateTime.UtcNow.AddMilliseconds(-(double)GetTickCount64()); bool same = Same(was, boot, down); File.WriteAllText(file, boot.ToString("o", CultureInfo.InvariantCulture) + "|" + down); return !same;
            }
            catch { return false; }
        }
        internal static bool Same(string was, DateTime boot, string down) { string[] p = (was ?? "").Split('|'); DateTime t; return p.Length == 2 && p[1] == down && DateTime.TryParse(p[0], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out t) && Math.Abs((t - boot).TotalMinutes) < 3; }
        internal static void Fault(Exception e) { if (Interlocked.Exchange(ref logged, 1) == 0) Log.Write("welcome: " + e); }

        // Windows knows when this session was opened and whether it is locked at this moment.
        [DllImport("wtsapi32.dll", EntryPoint = "WTSQuerySessionInformationW")] static extern bool Query(IntPtr server, int session, int what, out IntPtr data, out int size);
        [DllImport("wtsapi32.dll")] static extern void WTSFreeMemory(IntPtr p);
        internal static bool Session(out double seconds, out bool locked)
        {
            seconds = 0; locked = false; IntPtr p; int size; if (!Query(IntPtr.Zero, -1, 25, out p, out size)) return false;   // WTSSessionInfoEx
            try
            {
                if (size < 176 || Marshal.ReadInt32(p) != 1) return false; locked = Marshal.ReadInt32(p, 16) == 0; long at = Marshal.ReadInt64(p, 168); if (at <= 0) return false;
                seconds = (DateTime.UtcNow - DateTime.FromFileTimeUtc(at)).TotalSeconds; return true;
            }
            finally { WTSFreeMemory(p); }
        }
        // ---- what it waits for
        delegate bool Each(IntPtr h, IntPtr l); [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr h, Each e, IntPtr l);
        internal static bool WallpaperShown() { bool yes = false; Each one = delegate(IntPtr h, IntPtr l) { if (N.IsWindowVisible(h) && N.Class(h).StartsWith("WPEDesktop")) yes = true; return !yes; }; N.EnumWindows(delegate(IntPtr h, IntPtr l) { string c = N.Class(h); if (c == "WorkerW" || c == "Progman") EnumChildWindows(h, one, IntPtr.Zero); return !yes; }, IntPtr.Zero); return yes; }
        // Windows starts the startup apps late. The wallpaper is what you look at, so Halo starts it at once, the same way as its own startup entry does.
        internal static void WallpaperNow()
        {
            try
            {
                if (App.Preview || wallCommand == null || Process.GetProcessesByName("wallpaper64").Length + Process.GetProcessesByName("wallpaper32").Length > 0) return; string c = wallCommand.Trim(); int e = c.IndexOf(".exe", StringComparison.OrdinalIgnoreCase); if (e < 0) return;
                string exe = c.Substring(0, e + 4).Trim('"', ' '), args = c.Substring(e + 4).TrimStart('"').Trim(); if (!System.IO.File.Exists(exe)) return; using (Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = true, WorkingDirectory = System.IO.Path.GetDirectoryName(exe) })) { } Log.Write("wallpaper engine: started early");
            }
            catch (Exception x) { Log.Write("wallpaper engine: " + x.Message); }
        }
        static string wallCommand;
        internal static bool WallpaperStarts()   // Wallpaper Engine starts with Windows and is not switched off there
        {
            foreach (var root in new[] { Microsoft.Win32.Registry.CurrentUser, Microsoft.Win32.Registry.LocalMachine }) using (var k = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")) if (k != null) foreach (string n in k.GetValueNames())
                        {
                            string v = k.GetValue(n) as string ?? ""; if (v.IndexOf("wallpaper64.exe", StringComparison.OrdinalIgnoreCase) < 0 && v.IndexOf("wallpaper32.exe", StringComparison.OrdinalIgnoreCase) < 0) continue;
                            using (var a = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run")) { byte[] b = a == null ? null : a.GetValue(n) as byte[]; if (b == null || b.Length == 0 || (b[0] & 1) == 0) { wallCommand = v; return true; } }
                        }
            return false;
        }
        internal static bool Alive(uint id) { try { using (var p = Process.GetProcessById((int)id)) return !p.HasExited; } catch (Exception) { return false; } }
        static bool JustSignedIn() { double s; bool locked; return Session(out s, out locked) && !locked && s >= 0 && s <= 90; }

        static bool FullscreenInFront()
        {
            IntPtr h = N.GetForegroundWindow(); if (h == IntPtr.Zero) return false; string c = N.Class(h);
            if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Windows.UI.Core.CoreWindow" || c == "XamlExplorerHostIslandWindow" || c == "ForegroundStaging" || N.Cloaked(h) || !N.IsWindowVisible(h)) return false;
            if ((N.GetLong(h, -16).ToInt64() & 0x00C00000) == 0x00C00000) return false; RECT r = N.Rect(h);
            foreach (Mon m in N.Monitors()) if (r.L <= m.Full.L && r.T <= m.Full.T && r.R >= m.Full.R && r.B >= m.Full.B) return true;
            return false;
        }

        // First name from the account's full name, else the user name.
        [DllImport("netapi32.dll", CharSet = CharSet.Unicode)] static extern int NetUserGetInfo(string server, string user, int level, out IntPtr data);
        [DllImport("netapi32.dll")] static extern int NetApiBufferFree(IntPtr p);
        internal static string FirstName()
        {
            string user = Environment.UserName, full = ""; IntPtr p = IntPtr.Zero;
            try { if (string.Equals(Environment.UserDomainName, Environment.MachineName, StringComparison.OrdinalIgnoreCase) && NetUserGetInfo(null, user, 10, out p) == 0) full = Marshal.PtrToStringUni(Marshal.ReadIntPtr(p, 3 * IntPtr.Size)) ?? ""; }
            catch { }
            finally { if (p != IntPtr.Zero) NetApiBufferFree(p); }
            int comma = full.IndexOf(','); if (comma >= 0) full = full.Substring(comma + 1);
            string[] w = full.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); return w.Length == 0 || w[0].Contains("@") ? user : w[0];
        }
        internal static string Name()
        {
            string s = (Config.Now.UserName ?? "").Trim(); if (s == "") s = FirstName(); return s == "" ? "you" : s.Length > 24 ? s.Substring(0, 24) : s;
        }
        // Halo's logo with "Welcome <name>", resting just above the water. Used for the lock screen picture and the greeting alike, so both match.
        internal static StackPanel Mark(string name)
        {
            var t = new TextBlock { Text = "Welcome " + name, FontSize = 34, FontFamily = Display, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 3) };
            TextOptions.SetTextFormattingMode(t, TextFormattingMode.Ideal); TextOptions.SetTextRenderingMode(t, TextRenderingMode.Grayscale);
            var p = new StackPanel { Orientation = Orientation.Horizontal, Height = 60 }; p.Children.Add(new Logo(56)); p.Children.Add(t); p.Measure(new Size(1920, 60)); Canvas.SetLeft(p, Math.Round(960 - p.DesiredSize.Width / 2)); Canvas.SetTop(p, 690); return p;
        }
        static readonly FontFamily Display = new FontFamily("Segoe UI Variable Display, Segoe UI");

        internal sealed class Show : IDisposable
        {
            sealed class Side { public HaloGlow.Pane P; public HaloGlow.Stage S; public HaloGlow.Gpu.Device.Surface F; }
            readonly HaloGlow.Gpu.Device gpu; readonly List<Side> sides = new List<Side>(); readonly uint halo, me = (uint)Process.GetCurrentProcess().Id; double age;
            public Dark Cover; public KeyGuard Keys; public bool Force, Again;   // Again: a restart, the ring turns. Force: programs that are busy are closed as well
            bool Esc { get { return !App.Preview && (Keys != null && Keys.On ? Keys.Esc : (N.GetAsyncKeyState(0x1B) & 0x8000) != 0); } }
            public int Frames, Slow; public double Worst, Ready; readonly Stopwatch born = Stopwatch.StartNew();
            public Show(List<HaloGlow.Pane.Screen> at, uint parent)
            {
                halo = parent; gpu = new HaloGlow.Gpu.Device();
                try { foreach (var m in at) { var s = new Side { P = new HaloGlow.Pane(m.At, m.Primary), S = new HaloGlow.Stage(gpu, m.At.Width, m.At.Height) }; sides.Add(s); s.F = gpu.Attach(s.P.H, m.At.Width, m.At.Height); s.P.Heard = Heard; } } catch { Dispose(); throw; }
            }
            public void Dispose() { foreach (LoadStrip t in strips) t.Dispose(); strips.Clear(); foreach (Side s in sides) { s.P.Hide(); if (s.F != null) s.F.Dispose(); s.S.Dispose(); s.P.Dispose(); } sides.Clear(); gpu.Dispose(); }
            void Heard(uint m, IntPtr w, IntPtr l) { if (m == 0x7E) age = 1e9; if (m == 0x21 && Keys != null) Keys.Clicked(); }   // the screens changed

            public void Play(string first, string who, uint waitFor)
            {
                var watch = new LoadWatch(waitFor); try { Play(first, who, () => watch.Step, () => watch.Extra, true); } finally { watch.Stop(); }
            }
            readonly List<LoadStrip> strips = new List<LoadStrip>();
            void Open(string first, string who) { foreach (Side s in sides) { s.S.Greet(Lang.T(first), who); s.S.Quiet(); strips.Add(new LoadStrip(s.P.At, s.S.Under, s.S.Unit)); } }
            bool Paint(HaloGlow.Moment m, uint pace)
            {
                for (int i = 0; i < sides.Count; i++) { Side s = sides[i]; s.S.Draw(s.F, m); if (!s.F.Present(i == 0 ? pace : 0u)) return false; if (!s.P.Visible) { s.P.Show(); strips[i].Raise(); } } if (Cover != null && Frames > 3) { Cover.Dispose(); Cover = null; } return true;
            }
            public void Play(string first, string who, Func<int> state, Func<string> extra, bool real)
            {
                if (sides.Count == 0) return; Open(first, who); var plan = new LoadPlan(real ? LoadPlan.Before() : null); double last = 0, start = Environment.TickCount / 1000 % 3600, left = -1, full = 0; bool may = false, leave = false; var clock = Stopwatch.StartNew(); Ready = born.Elapsed.TotalMilliseconds;
                while (left < HaloGlow.Stage.Going)
                {
                    HaloGlow.Pane.Pump(); double n = clock.Elapsed.TotalMilliseconds, dt = last == 0 ? 0 : n - last; last = n; Frames++; if (Frames > 2) { if (dt > 25) Slow++; if (dt > Worst) Worst = dt; } if (age > 1e8) return;
                    age += Math.Min(dt, 40); if (left >= 0) left += Math.Min(dt, 40); plan.Go(state(), dt);
                    if (left < 0)
                    {
                        if (plan.Full) full += dt; may = may || n > 20000; bool esc = leave = leave || Esc && may; if (n > Longest || age > HaloGlow.Stage.Least && (esc || full > 450)) { left = 0; if (real) { Curtain.Open(); if (plan.Full) plan.Keep(); Log.Write("loading screen: " + (n / 1000).ToString("0.0", CultureInfo.InvariantCulture) + " s; " + string.Join(", ", System.Linq.Enumerable.Select(plan.Real, (r, i) => LoadPlan.Steps[i] + " " + (r / 1000).ToString("0.0", CultureInfo.InvariantCulture))) + (plan.Full ? "" : esc ? "; left with a key" : "; took too long")); } }
                    }
                    HaloGlow.Moment m = HaloGlow.Stage.Loading(start + n / 1000, age, left, plan.Shown / 100); if (!Paint(m, left < 0 && age > 2600 ? 2u : 1u)) return;   // half the pictures while it only waits: the PC has better things to do
                    string low = plan.Left, more = extra(); if (low != "" && more != "") low += "  \u00B7  " + more; bool tell = may && low != "" && Keys != null; if (tell) low = "This takes longer than usual  \u00B7  Press Esc to go to your desktop"; foreach (LoadStrip t in strips) t.Put(Lang.T(plan.Text) + (plan.Full ? "" : "  \u00B7  " + (int)plan.Shown + "%"), "", low, -1, Math.Min(1, Math.Max(0, age - 260) / 300) * (left < 0 ? 1 : Math.Max(0, 1 - left / 280)));
                    if (left < 0) { OnTop(); Slipped.Look(); } double used = clock.Elapsed.TotalMilliseconds - n; if (used < 6 && dt < 8) HaloGlow.Pane.Wait((int)(12 - used));   // the screen itself sets the pace; this is for when it does not
                }
            }
            // Sleep, restart, shut down: two seconds in which Esc still stops it, then the light goes out, and only in the dark Windows is told. It stays dark until Windows is done.
            public void Part(string first, string who, string what, Action go, bool sleeps)
            {
                if (sides.Count == 0) { go(); return; } Open(first, who); const double Grace = 2700; double last = 0, start = Environment.TickCount / 1000 % 3600, left = -1, dim = -1, wait = 0; bool sent = false; string says = what, busy = ""; using (var blockers = sleeps || App.Preview ? null : new Blockers()) {  var clock = Stopwatch.StartNew(); Ready = born.Elapsed.TotalMilliseconds;
                while (left < HaloGlow.Stage.Going)
                {
                    HaloGlow.Pane.Pump(); double n = clock.Elapsed.TotalMilliseconds, dt = last == 0 ? 0 : n - last, step = Math.Min(dt, 40); last = n; Frames++; if (Frames > 2) { if (dt > 25) Slow++; if (dt > Worst) Worst = dt; } age = Math.Min(age, 1e7) + step; if (left >= 0) left += step; else if (sent) wait += dt; else if (dim >= 0) dim += step;
                    bool enter = Keys != null && Keys.Enter; if (Esc && !sent && left < 0) { left = 0; says = "OK, your PC stays on"; busy = ""; }
                    if (!sent && left < 0 && dim < 0 && age >= Grace) { busy = blockers == null || Force ? "" : blockers.Now; if (busy != "" && enter) { Force = true; busy = ""; } if (busy == "") dim = 0; }
                    if (!sent && left < 0 && dim >= HaloGlow.Stage.Dimming + 40) { sent = true; go(); last = clock.Elapsed.TotalMilliseconds; if (sleeps) { left = 0; says = ""; } }   // sleeping returns when the PC wakes up
                    if (sent && !sleeps && left < 0 && wait > 30000) { left = 0; says = "An app kept your PC on"; }   // the desktop comes back
                    HaloGlow.Moment m = HaloGlow.Stage.Farewell(start + age / 1000, age, dim, left, Again, Grace); if (!Paint(m, 1)) { if (!sent) go(); return; }
                    bool late = wait > 12000; double see = left >= 0 ? Math.Max(0, 1 - left / 300) : late ? Math.Min(1, (wait - 12000) / 700) : dim >= 0 ? Math.Max(0, 1 - dim / 300) : Math.Min(1, Math.Max(0, age - 850) / 500);
                    foreach (LoadStrip t in strips) t.Put(late && left < 0 ? "Still closing your apps" : busy != "" ? busy : says, "", dim >= 0 || left >= 0 ? "" : busy != "" ? "Enter: go on anyway  \u00B7  Esc: stay here" : "Changed your mind? Press Esc", -1, see); if (left < 0) OnTop(); double used = clock.Elapsed.TotalMilliseconds - n; if (used < 6 && dt < 8) HaloGlow.Pane.Wait((int)(12 - used));
                } }
            }
            // Halo's new bar and dock are born on top of everything: stay above them until the picture falls apart.
            void OnTop()
            {
                foreach (Side s in sides)
                {
                    int count = 0; for (IntPtr p = N.GetWindow(s.P.H, 3); p != IntPtr.Zero && count++ < 200; p = N.GetWindow(p, 3)) { if (!N.IsWindowVisible(p)) continue; uint pid = N.Pid(p); if (pid == me) continue; string c; if (pid == halo || (c = N.Class(p)) == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd") { s.P.Raise(); foreach (LoadStrip t in strips) t.Raise(); break; } }
                }
            }
        }
    }
    // The lock screen picture follows the light outside: dawn, day, dusk, night. Only replaces a picture that Halo put there itself.
    public static class LockArt
    {
        static readonly string[] parts = { "dawn", "day", "dusk", "night" }; static volatile string done = ""; static int busy, failures;
        static string Folder { get { return System.IO.Path.Combine(Config.Dir, "lockscreen"); } }
        public static string Picture(string part) { return System.IO.Path.Combine(Folder, "halo-" + part + ".png"); }
        public static string Plate(string part) { return System.IO.Path.Combine(Folder, "plate-" + part + ".jpg"); }
        public static string Layer(string part) { return System.IO.Path.Combine(Folder, "scene-" + part + ".jpg"); }   // the picture without logo and name
        // The pictures are not part of the program: on a new PC Halo paints them itself, once, in the background.
        static int painting;
        public static void Prepare()
        {
            if (App.Preview) return; Fresh(); if (!Config.Now.LockShow || Array.TrueForAll(parts, Ready) || Interlocked.Exchange(ref painting, 1) == 1) return; Paint(Folder);
        }
        // The pictures carry the name of whoever uses this PC: another name, or a newer design, and they are made again.
        static void Fresh()
        {
            string note = System.IO.Path.Combine(Folder, "made-for.txt"), now = "5|" + Welcome.Name(); try { if (File.Exists(note) && File.ReadAllText(note) == now) return; } catch (Exception) { }
            var t = new Thread(delegate()
            {
                try
                {
                    System.IO.Directory.CreateDirectory(Folder); foreach (string p in parts) { string f = Picture(p), w = f + ".new"; if (!LockDraw.Plate(w, p)) return; if (File.Exists(f)) File.Delete(f); File.Move(w, f); }
                    string part = PartNow(); Uri u = WinLock.OriginalImageFile; if (u != null && u.IsFile && Array.Exists(parts, p => string.Equals(u.LocalPath, Picture(p), StringComparison.OrdinalIgnoreCase))) { var get = Windows.Storage.StorageFile.GetFileFromPathAsync(Picture(part)); Wait(get); var set = WinLock.SetImageFileAsync(get.GetResults()); Wait(set); set.GetResults(); done = part; }
                    File.WriteAllText(note, now); Log.Write("sign-in picture: made");
                }
                catch (Exception e) { Log.Write("sign-in picture: " + e.Message); }
            }) { IsBackground = true, Priority = ThreadPriority.Lowest }; t.Start();
        }
        internal static Thread Paint(string to, params string[] only)
        {
            // First in a folder of its own and then moved, so half a picture is never used when the PC is switched off.
            var t = new Thread(delegate()
            {
                string work = System.IO.Path.Combine(to, "painting"); try
                {
                    string now = PartNow(); foreach (string p in only.Length > 0 ? only : System.Linq.Enumerable.ToArray(System.Linq.Enumerable.OrderBy(parts, z => z == now ? 0 : z == "dusk" ? 1 : 2)))   // what is needed first comes first
                    {
                        if (File.Exists(System.IO.Path.Combine(to, "scene-" + p + ".jpg"))) continue; System.IO.Directory.CreateDirectory(work); LockDraw.Make(work, p);
                        foreach (string n in new[] { "halo-" + p + ".png", "plate-" + p + ".jpg", "scene-" + p + ".jpg" }) { string f = System.IO.Path.Combine(to, n); if (File.Exists(f)) File.Delete(f); File.Move(System.IO.Path.Combine(work, n), f); }
                    }
                }
                catch (Exception e) { Log.Write("lock screen pictures: " + e.Message); }
                finally { try { if (System.IO.Directory.Exists(work)) System.IO.Directory.Delete(work, true); } catch (Exception e) { Log.Write("lock screen pictures: " + e.Message); } painting = 0; }
            }) { IsBackground = true, Priority = ThreadPriority.Lowest }; t.SetApartmentState(ApartmentState.STA); t.Start(); return t;
        }
        public static bool Ready(string part) { return File.Exists(Layer(part)) && File.Exists(Plate(part)); }

        public static string PartNow() { return PartAt(DateTime.UtcNow, DateTime.Now.Hour, Config.Now.Lat, Config.Now.Lon); }
        // From the height of the sun at the place chosen for the weather; by the clock if there is none.
        public static string PartAt(DateTime utc, int hour, double lat, double lon)
        {
            if (lat == 0 && lon == 0) return hour >= 6 && hour < 9 ? "dawn" : hour >= 9 && hour < 17 ? "day" : hour >= 17 && hour < 21 ? "dusk" : "night";
            const double rad = Math.PI / 180; double d = (utc - new DateTime(2000, 1, 1, 12, 0, 0, DateTimeKind.Utc)).TotalDays, g = (357.529 + 0.98560028 * d) * rad, q = 280.459 + 0.98564736 * d, l = (q + 1.915 * Math.Sin(g) + 0.020 * Math.Sin(2 * g)) * rad, e = 23.439 * rad;
            double dec = Math.Asin(Math.Sin(e) * Math.Sin(l)), ra = Math.Atan2(Math.Cos(e) * Math.Sin(l), Math.Cos(l)) / rad, side = (280.46062 + 360.98564737 * d + lon - ra) % 360; if (side > 180) side -= 360; if (side < -180) side += 360;   // hour angle: negative before noon
            double up = Math.Asin(Math.Sin(lat * rad) * Math.Sin(dec) + Math.Cos(lat * rad) * Math.Cos(dec) * Math.Cos(side * rad)) / rad; return up > 8 ? "day" : up < -9 ? "night" : side < 0 ? "dawn" : "dusk";
        }

        // Call every ten minutes. Costs one small sum unless the part of the day changed.
        public static void Tick()
        {
            string part = PartNow(); if (part == done || failures >= 3 || Interlocked.Exchange(ref busy, 1) == 1) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string shown = Shown(); if (shown != null && shown != part && File.Exists(Picture(part)))
                    {
                        var get = Windows.Storage.StorageFile.GetFileFromPathAsync(Picture(part)); Wait(get); var set = WinLock.SetImageFileAsync(get.GetResults()); Wait(set); set.GetResults();
                    }
                    done = part; failures = 0;
                }
                catch (Exception e) { if (++failures == 3) Log.Write("lock screen picture not changed: " + e.Message); }
                finally { Interlocked.Exchange(ref busy, 0); }
            });
        }
        static void Wait(Windows.Foundation.IAsyncInfo a) { for (int i = 0; a.Status == Windows.Foundation.AsyncStatus.Started; i++) { if (i > 500) { a.Cancel(); throw new TimeoutException("Windows did not answer"); } Thread.Sleep(20); } }

        // Which of the four pictures Windows shows now; null if the user chose something else (another picture, a slide show or Spotlight).
        public static string Shown()
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager")) if (k != null && Convert.ToInt32(k.GetValue("RotatingLockScreenEnabled", 0)) != 0) return null;
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Lock Screen")) if (k != null && Convert.ToInt32(k.GetValue("SlideshowEnabled", 0)) != 0) return null;
                Uri u = WinLock.OriginalImageFile; if (u == null || !u.IsFile) return null;
                foreach (string p in parts) if (string.Equals(u.LocalPath, Picture(p), StringComparison.OrdinalIgnoreCase))
                        using (var s = WinLock.GetImageStream()) return s != null && File.Exists(Picture(p)) && (long)s.Size == new FileInfo(Picture(p)).Length ? p : null;
            }
            catch { }
            return null;
        }
    }
}

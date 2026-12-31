using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using Windows.Devices.Enumeration;
using Windows.Devices.Radios;
using Windows.Networking.Connectivity;
using Windows.Networking.NetworkOperators;

namespace Halo
{
    // Warm colours in the evening, made by Halo itself through the colour table of each screen. The table that was there is kept on disk and put back, also after a crash.
    static class Night
    {
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateDC(string a, string d, string p, IntPtr m);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr d);
        [DllImport("gdi32.dll")] static extern bool GetDeviceGammaRamp(IntPtr d, ushort[] r);
        [DllImport("gdi32.dll")] static extern bool SetDeviceGammaRamp(IntPtr d, ushort[] r);
        static string Kept { get { return Path.Combine(Config.Dir, "night-colours.bin"); } }
        static readonly Dictionary<string, ushort[]> normal = new Dictionary<string, ushort[]>(); static readonly object gate = new object(); static DispatcherTimer minute, glide; static double at, goal; static DateTime until; static bool forced; public static bool Failed;

        // How much of red, green and blue is left. warm: 0 daylight, 1 the warmest Windows allows.
        internal static double[] Tint(double warm) { warm = Ui.Clamp(warm, 0, 1); return new[] { 1.0, 1 - 0.24 * warm, 1 - 0.49 * warm }; }
        internal static ushort[] Table(ushort[] from, double warm) { double[] t = Tint(warm); var o = new ushort[768]; for (int i = 0; i < 768; i++) o[i] = (ushort)Math.Round(from[i] * t[i / 256]); return o; }
        internal static ushort[] Plain() { var o = new ushort[768]; for (int i = 0; i < 768; i++) o[i] = (ushort)(i % 256 * 257); return o; }
        internal static bool Within(DateTime n, int from, int to) { int h = n.Hour; return from == to || (from < to ? h >= from && h < to : h >= from || h < to); }
        static DateTime Next(DateTime n, int from, int to) { DateTime a = n.Date.AddHours(from), b = n.Date.AddHours(to); if (a <= n) a = a.AddDays(1); if (b <= n) b = b.AddDays(1); return a < b ? a : b; }
        public static bool On { get { Config c = Config.Now; if (!c.NightAuto) return c.NightOn; return DateTime.Now < until ? forced : Within(DateTime.Now, c.NightFrom, c.NightTo); } }
        // By hand: while the clock decides, a click counts until the next change of the clock.
        public static void Set(bool on) { Config c = Config.Now; if (c.NightAuto) { forced = on; until = Next(DateTime.Now, c.NightFrom, c.NightTo); } else { c.NightOn = on; Config.Save(); } Follow(); }
        public static void Plan(bool auto) { Config.Now.NightAuto = auto; until = DateTime.MinValue; Config.Save(); Follow(); }
        public static void Begin()
        {
            if (App.Preview) return; Give(); minute = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(45) }; minute.Tick += delegate { Follow(); if (at > 0) Paint(at); }; minute.Start(); Follow();   // again now and then: a game or a screen that wakes up resets it
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += delegate { minute.Dispatcher.BeginInvoke(new Action(delegate { if (at > 0) Paint(at); })); };
        }
        public static void Follow()
        {
            if (App.Preview) return; goal = On ? Ui.Clamp(Config.Now.NightWarm, 0.1, 1) : 0; if (Math.Abs(goal - at) < 0.001) return;
            if (glide == null) { glide = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) }; glide.Tick += delegate { double d = goal - at; at = Math.Abs(d) < 0.03 ? goal : at + Math.Sign(d) * 0.03; Paint(at); if (at == goal) glide.Stop(); }; } glide.Start();
        }
        static void Paint(double warm)
        {
            lock (gate) try
                {
                    if (warm <= 0) { Give(); return; } bool bad = false; foreach (var s in Screens())
                    {
                        IntPtr d = CreateDC(s, s, null, IntPtr.Zero); if (d == IntPtr.Zero) continue; try { ushort[] n; if (!normal.TryGetValue(s, out n)) { n = new ushort[768]; if (!GetDeviceGammaRamp(d, n)) { bad = true; continue; } normal[s] = n; Keep(); } if (!SetDeviceGammaRamp(d, Table(n, warm))) bad = true; } finally { DeleteDC(d); }
                    }
                    if (bad && !Failed) Log.Write("night light: a screen did not take the colours"); Failed = bad;
                }
                catch (Exception e) { Log.Write("night light: " + e.Message); }
        }
        static List<string> Screens() { return SetSystem.Screens().Select(x => x.Dev).ToList(); }
        static void Keep() { using (var w = new BinaryWriter(File.Create(Kept))) { w.Write(normal.Count); foreach (var p in normal) { w.Write(p.Key); foreach (ushort u in p.Value) w.Write(u); } } }
        // Puts every screen back as it was. Also run by the guard, when Halo has ended in whatever way.
        public static void Give()
        {
            lock (gate) try
                {
                    normal.Clear(); if (!File.Exists(Kept)) return; using (var r = new BinaryReader(File.OpenRead(Kept))) { int n = Math.Min(16, r.ReadInt32()); for (int i = 0; i < n; i++) { string s = r.ReadString(); var t = new ushort[768]; for (int k = 0; k < 768; k++) t[k] = r.ReadUInt16(); IntPtr d = CreateDC(s, s, null, IntPtr.Zero); if (d == IntPtr.Zero) continue; try { SetDeviceGammaRamp(d, t); } finally { DeleteDC(d); } } } File.Delete(Kept);
                }
                catch (Exception e) { Log.Write("night light, back: " + e.Message); }
        }
    }

    // Bluetooth: on and off, looking for devices, pairing and removing.
    class BlueSeen { public string Id = "", Name = ""; public bool On, Paired; public DeviceInformation Info; }
    static class Blue
    {
        const string Classic = "{e0cbf06c-cd8b-4647-bb8a-263b43f0f974}", Small = "{bb7bb05e-5972-42b5-94fc-76eaa7084d49}", Link = "System.Devices.Aep.IsConnected";
        static string Query(string paired) { return "(System.Devices.Aep.ProtocolId:=\"" + Classic + "\" OR System.Devices.Aep.ProtocolId:=\"" + Small + "\")" + (paired == null ? "" : " AND System.Devices.Aep.IsPaired:=System.StructuredQueryType.Boolean#" + paired); }
        internal static T Get<T>(Windows.Foundation.IAsyncOperation<T> op, int ms) { var t = new TaskCompletionSource<T>(); op.Completed = delegate(Windows.Foundation.IAsyncOperation<T> o, Windows.Foundation.AsyncStatus st) { try { if (st == Windows.Foundation.AsyncStatus.Completed) t.TrySetResult(o.GetResults()); else t.TrySetException(o.ErrorCode ?? new OperationCanceledException()); } catch (Exception e) { t.TrySetException(e); } }; if (!t.Task.Wait(ms)) { try { op.Cancel(); } catch (Exception) { } throw new TimeoutException(); } return t.Task.Result; }
        internal static bool Switch(RadioKind kind, bool on)
        {
            if (App.Preview) return false; if (Get(Radio.RequestAccessAsync(), 5000) != RadioAccessStatus.Allowed) return false; bool any = false; foreach (Radio r in Get(Radio.GetRadiosAsync(), 5000)) if (r.Kind == kind) any |= Get(r.SetStateAsync(on ? RadioState.On : RadioState.Off), 8000) == RadioAccessStatus.Allowed; return any;
        }
        // -1: there is none, 0: off, 1: on
        internal static int State(RadioKind kind) { if (App.Preview) return 1; Radio r = Get(Radio.GetRadiosAsync(), 5000).FirstOrDefault(x => x.Kind == kind); return r == null ? -1 : r.State == RadioState.On ? 1 : 0; }
        static BlueSeen Make(DeviceInformation d) { object c; return new BlueSeen { Id = d.Id, Name = d.Name ?? "", Info = d, Paired = d.Pairing != null && d.Pairing.IsPaired, On = d.Properties.TryGetValue(Link, out c) && c is bool && (bool)c }; }
        public static List<BlueSeen> Known()
        {
            if (!mute) try { return Asked(); } catch (Exception e) { mute = true; Log.Write("paired devices: " + e.GetBaseException().Message + "; asking in another way"); }
            // On some PCs Windows leaves that question unanswered. Then each kind of Bluetooth is asked by itself, and one that fails does not hide the other.
            var l = new List<BlueSeen>(); int bad = 0; foreach (string s in new[] { global::Windows.Devices.Bluetooth.BluetoothDevice.GetDeviceSelectorFromPairingState(true), global::Windows.Devices.Bluetooth.BluetoothLEDevice.GetDeviceSelectorFromPairingState(true) }) try { l.AddRange(Get(DeviceInformation.FindAllAsync(s, new[] { Link }), 8000).Select(Make)); } catch (Exception e) { bad++; Log.Write("paired devices: " + e.GetBaseException().Message); }
            if (bad == 2) throw new TimeoutException("Windows did not say which devices are paired"); foreach (BlueSeen b in l) b.Paired = true; return Tidy(l);
        }
        static volatile bool mute;   // the first question got no answer on this PC: do not wait for it again
        static List<BlueSeen> Asked() { return Tidy(Get(DeviceInformation.FindAllAsync(Query("True"), new[] { Link }, DeviceInformationKind.AssociationEndpoint), 1500).Select(Make)); }
        static List<BlueSeen> Tidy(IEnumerable<BlueSeen> l) { return l.Where(x => x.Name != "").GroupBy(x => x.Name).Select(g => g.OrderByDescending(x => x.On).First()).OrderByDescending(x => x.On).ThenBy(x => x.Name).ToList(); }
        // The paired ones, as soon as Windows names each of them. Asking for all at once (Known) waits until Windows has looked around the room, which can take seconds.
        public static Action Follow(Action<List<BlueSeen>, bool> show)   // true: this is all of them
        {
            var got = new Dictionary<string, BlueSeen>(); Action<bool> tell = all => { List<BlueSeen> l; lock (got) l = Tidy(got.Values.ToList()); show(l, all); }; DeviceWatcher w = DeviceInformation.CreateWatcher(Query("True"), new[] { Link }, DeviceInformationKind.AssociationEndpoint);
            Windows.Foundation.TypedEventHandler<DeviceWatcher, DeviceInformation> added = (s, d) => { lock (got) got[d.Id] = Make(d); tell(false); }; Windows.Foundation.TypedEventHandler<DeviceWatcher, object> done = (s, d) => tell(true); Windows.Foundation.TypedEventHandler<DeviceWatcher, DeviceInformationUpdate> gone = (s, d) => { lock (got) got.Remove(d.Id); tell(false); };
            Windows.Foundation.TypedEventHandler<DeviceWatcher, DeviceInformationUpdate> changed = (s, d) => { object c; if (!d.Properties.TryGetValue(Link, out c) || !(c is bool)) return; lock (got) { BlueSeen b; if (!got.TryGetValue(d.Id, out b) || b.On == (bool)c) return; b.On = (bool)c; } tell(false); };
            var off = new[] { Media.On(w, "Added", added), Media.On(w, "Updated", changed), Media.On(w, "Removed", gone), Media.On(w, "EnumerationCompleted", done) }; w.Start(); return delegate { try { if (w.Status == DeviceWatcherStatus.Started || w.Status == DeviceWatcherStatus.EnumerationCompleted) w.Stop(); foreach (Action a in off) a(); } catch (Exception) { } };
        }
        // Tells about every new device in the room until it is stopped. Many tell their name only a moment later.
        public static Action Look(Action<BlueSeen> found)
        {
            DeviceWatcher w = DeviceInformation.CreateWatcher(Query("False"), new[] { Link }, DeviceInformationKind.AssociationEndpoint); var all = new Dictionary<string, DeviceInformation>(); Windows.Foundation.TypedEventHandler<DeviceWatcher, DeviceInformation> added = (s, d) => { lock (all) all[d.Id] = d; if (!string.IsNullOrEmpty(d.Name)) found(Make(d)); }; Windows.Foundation.TypedEventHandler<DeviceWatcher, DeviceInformationUpdate> changed = (s, u) => { DeviceInformation d; bool named; lock (all) { if (!all.TryGetValue(u.Id, out d)) return; named = !string.IsNullOrEmpty(d.Name); d.Update(u); } if (!named && !string.IsNullOrEmpty(d.Name)) found(Make(d)); }; Action off1 = Media.On(w, "Added", added), off2 = Media.On(w, "Updated", changed); w.Start();
            return delegate { try { if (w.Status == DeviceWatcherStatus.Started || w.Status == DeviceWatcherStatus.EnumerationCompleted) w.Stop(); off1(); off2(); } catch (Exception) { } };
        }
        // code: shows a number; for "does it match" it answers later through the action. Answers null when it worked, else why not.
        public static string Pair(BlueSeen b, Action<string, Action<bool>> code, Action<Action<string>> type = null)
        {
            var c = b.Info.Pairing.Custom; Windows.Foundation.TypedEventHandler<DeviceInformationCustomPairing, DevicePairingRequestedEventArgs> ask = (s, e) =>
            {
                if (e.PairingKind == DevicePairingKinds.ConfirmOnly) { e.Accept(); return; } if (e.PairingKind == DevicePairingKinds.DisplayPin) { code(e.Pin, null); e.Accept(); return; }
                if (e.PairingKind == DevicePairingKinds.ProvidePin && type != null) { var hold = e.GetDeferral(); int one = 0; type(pin => { if (Interlocked.Exchange(ref one, 1) != 0) return; if (!string.IsNullOrEmpty(pin)) e.Accept(pin); hold.Complete(); }); return; }
                if (e.PairingKind == DevicePairingKinds.ConfirmPinMatch) { var wait = e.GetDeferral(); int once = 0; code(e.Pin, yes => { if (Interlocked.Exchange(ref once, 1) != 0) return; if (yes) e.Accept(); wait.Complete(); }); }
            };
            Action off = Media.On(c, "PairingRequested", ask); BlueAsk.Mine = true; try { var r = Get(c.PairAsync(DevicePairingKinds.ConfirmOnly | DevicePairingKinds.DisplayPin | DevicePairingKinds.ConfirmPinMatch | (type == null ? DevicePairingKinds.None : DevicePairingKinds.ProvidePin)), 60000); return r.Status == DevicePairingResultStatus.Paired || r.Status == DevicePairingResultStatus.AlreadyPaired ? null : Why(r.Status); } finally { off(); BlueAsk.Mine = false; }
        }
        internal static string Why(DevicePairingResultStatus s)
        {
            return s == DevicePairingResultStatus.NotReadyToPair || s == DevicePairingResultStatus.ConnectionRejected ? "The device is not ready. Put it in pairing mode and try again." : s == DevicePairingResultStatus.RejectedByHandler || s == DevicePairingResultStatus.PairingCanceled ? "Pairing was cancelled." : s == DevicePairingResultStatus.AuthenticationTimeout ? "It took too long. Try again." : s == DevicePairingResultStatus.AuthenticationFailure ? "The code was not accepted." : "It did not work (" + s + ").";
        }
        public static bool Remove(BlueSeen b) { var s = Get(b.Info.Pairing.UnpairAsync(), 15000).Status; return s == DeviceUnpairingResultStatus.Unpaired || s == DeviceUnpairingResultStatus.AlreadyUnpaired; }
    }

    // Sharing this PC's connection.
    class HotspotNow { public bool Can, On; public string Name = "", Key = "", Why = ""; public uint Guests; }
    static class Hotspot
    {
        static NetworkOperatorTetheringManager Man() { ConnectionProfile p = NetworkInformation.GetInternetConnectionProfile(); return p == null ? null : NetworkOperatorTetheringManager.CreateFromConnectionProfile(p); }
        public static HotspotNow Read()
        {
            if (App.Preview) return new HotspotNow { Can = true, Name = "Halo", Key = "example" }; try { var m = Man(); if (m == null) return new HotspotNow { Why = "There is no internet connection to share" }; var c = m.GetCurrentAccessPointConfiguration(); return new HotspotNow { Can = true, On = m.TetheringOperationalState == TetheringOperationalState.On, Name = c.Ssid, Key = c.Passphrase, Guests = m.ClientCount }; }
            catch (Exception e) { Log.Write("hotspot: " + e.Message); return new HotspotNow { Why = "This PC cannot share its connection" }; }
        }
        public static string Set(bool on) { var m = Man(); if (m == null) return "There is no internet connection to share."; var r = Blue.Get(on ? m.StartTetheringAsync() : m.StopTetheringAsync(), 25000); return r.Status == TetheringOperationStatus.Success ? null : r.Status == TetheringOperationStatus.WiFiDeviceOff ? "Turn on Wi-Fi first." : "Windows did not start it (" + r.Status + ")."; }
    }

    // Which screens are used: the choice behind Win+P. A choice goes back by itself unless you keep it.
    static class Screens
    {
        [DllImport("user32.dll")] static extern int SetDisplayConfig(int n, IntPtr p, int m, IntPtr q, uint flags);
        [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flags, out int paths, out int modes);
        [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint flags, ref int paths, byte[] p, ref int modes, byte[] m, out int topology);
        public static readonly int[] Ways = { 1, 2, 4, 8 }; public static readonly string[] Names = { "First screen only", "Same picture on both", "Extend", "Second screen only" }; static DispatcherTimer back;
        public static int Now() { int p, m, t; if (GetDisplayConfigBufferSizes(4, out p, out m) != 0) return 0; return QueryDisplayConfig(4, ref p, new byte[Math.Max(1, p) * 72], ref m, new byte[Math.Max(1, m) * 64], out t) == 0 ? t : 0; }
        internal static bool Can(int way) { return SetDisplayConfig(0, IntPtr.Zero, 0, IntPtr.Zero, 0x40 | (uint)way) == 0; }   // asks only
        static bool Use(int way) { int e = SetDisplayConfig(0, IntPtr.Zero, 0, IntPtr.Zero, 0x80 | (uint)way); if (e != 0) Log.Write("screens: Windows refused (" + e + ")"); return e == 0; }
        public static void Menu(int x, int y) { int now = Now(); var l = new List<MenuEntry>(); for (int i = 0; i < Ways.Length; i++) { int w = Ways[i]; l.Add(new MenuEntry("\uE7F4", Names[i], null, delegate { Try(w); }) { Checked = w == now }); } HaloMenu.Show(x, y, l); }
        static void Try(int way)
        {
            int was = Now(); if (way == was || App.Preview || !Use(way) || was == 0) return; int left = 15; if (back != null) back.Stop(); back = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; var text = Ui.T("", 12.5, Ui.Dim, false); Action say = delegate { text.Text = "Goes back in " + left + " s"; }; say(); Flyout f = null; DispatcherTimer mine = back; bool shown = false;
            Action end = delegate { mine.Stop(); if (f != null && Flyout.Open == f) f.Shut(); }; var keep = SetTap.Button("Keep", delegate { Log.Write("screens: kept"); end(); }, 1); var no = SetTap.Button("Go back", delegate { end(); Use(was); }, 0); no.Margin = new System.Windows.Thickness(0, 0, 8, 0); var row = Ui.Row(no, keep); row.HorizontalAlignment = System.Windows.HorizontalAlignment.Right; var body = Ui.Col(Ui.T("Keep the screens like this?", 15, null, true), text.At(0, 6, 0, 16), row);
            mine.Tick += delegate { if (--left <= 0) { end(); Use(was); return; } say(); if (!shown && left <= 13) { shown = true; SetPaint.Fresh(); Mon m = Takeover.Here(); f = new Flyout(m, "screens", body, 320); f.Drop((m.Full.L + m.Full.R) / 2, m.Full.T + m.Full.H / 3, true); } }; mine.Start();
        }
    }

    // What needs an administrator runs in a second Halo that does one thing and ends.
    static class Own
    {
        internal static string Report { get { return Path.Combine(Config.Dir, "update-progress.txt"); } }
        internal static bool GoodName(string s) { return s != null && Regex.IsMatch(s, "^[A-Za-z0-9-]{1,15}\\z") && !Regex.IsMatch(s, "^[0-9]+\\z") && !s.StartsWith("-") && !s.EndsWith("-"); }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetComputerNameEx(int kind, string name);
        public static Process Start(string verb, string arg) { if (App.Preview) return null; return Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, "--own " + verb + (arg == null ? "" : " " + arg)) { Verb = "runas", UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden }); }
        public static bool Run(string verb, string arg, int ms) { using (Process p = Start(verb, arg)) return p != null && p.WaitForExit(ms) && p.ExitCode == 0; }
        public static int Helper(string[] a)
        {
            try
            {
                string v = a.Length > 1 ? a[1] : ""; if (a.Length == 3 && PageAdmin.Has(v)) return PageAdmin.Serve(v, a[2]); if (v == "rename") return a.Length > 2 && GoodName(a[2]) && SetComputerNameEx(5, a[2]) ? 0 : 2; if (v == "clock") { Quiet("net.exe", "start w32time"); return Quiet("w32tm.exe", "/resync /force"); } if (v == "updates") return Updates(Wanted, null); if (v == "drivers") return a.Length == 3 && Drivers.GoodIds(a[2]) ? Updates(Drivers.Wanted, a[2].ToLowerInvariant().Split(',')) : 2; if (v == "slim") return Slim.Helper(a); if (v == "power") return a.Length > 2 ? PaceMode.Admin(a[2]) : 2; return 2;
            }
            catch (Exception e) { Log.Write("administrator task: " + e.Message); if (a.Length > 1 && (a[1] == "updates" || a[1] == "drivers")) Say("failed", 0, "Windows stopped: " + e.Message); return 1; }
        }
        static int Quiet(string exe, string args) { using (var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, exe), args) { UseShellExecute = false, CreateNoWindow = true })) return p.WaitForExit(30000) ? p.ExitCode : 1; }
        static void Say(string state, int percent, string text) { for (int i = 0; i < 5; i++) try { File.WriteAllText(Report, state + "\t" + percent + "\t" + (text ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ')); return; } catch (IOException) { Thread.Sleep(40); } }
        public static string[] Heard() { try { using (var f = new FileStream(Report, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) using (var r = new StreamReader(f)) { var p = r.ReadToEnd().Split('\t'); return p.Length == 3 ? p : null; } } catch (IOException) { return null; } }
        internal const string Wanted = "IsInstalled=0 and IsHidden=0 and BrowseOnly=0";
        public static dynamic Search(bool online) { dynamic session = Activator.CreateInstance(Type.GetTypeFromProgID("Microsoft.Update.Session")); session.ClientApplicationID = "Halo"; dynamic s = session.CreateUpdateSearcher(); s.Online = online; return s.Search(Wanted).Updates; }
        // Downloads and installs one after the other. Never restarts the PC, and never accepts a licence for you.
        static int Updates(string wanted, string[] only)   // only: the ids that were ticked
        {
            Say("busy", 0, "Looking for updates"); dynamic session = Activator.CreateInstance(Type.GetTypeFromProgID("Microsoft.Update.Session")); session.ClientApplicationID = "Halo"; dynamic all = session.CreateUpdateSearcher().Search(wanted).Updates; var list = new List<object>(); for (int i = 0; i < (int)all.Count; i++) { dynamic x = all.Item(i); if (only == null || only.Contains(((string)x.Identity.UpdateID).ToLowerInvariant())) list.Add((object)x); } int n = list.Count, done = 0, bad = 0, skipped = 0; bool restart = false; if (n == 0) { Say("done", 100, "Nothing to install"); return 0; }
            for (int i = 0; i < n; i++)
            {
                dynamic u = list[i]; string name = u.Title as string ?? "Update"; if (!(bool)u.EulaAccepted || (bool)u.InstallationBehavior.CanRequestUserInput) { skipped++; continue; } dynamic one = Activator.CreateInstance(Type.GetTypeFromProgID("Microsoft.Update.UpdateColl")); one.Add(u);
                try
                {
                    if (!(bool)u.IsDownloaded) { Say("busy", 100 * i / n, "Downloading " + (i + 1) + " of " + n + ": " + name); dynamic d = session.CreateUpdateDownloader(); d.Updates = one; if ((int)d.Download().ResultCode != 2) { bad++; continue; } }
                    Say("busy", (100 * i + 50) / n, "Installing " + (i + 1) + " of " + n + ": " + name); dynamic q = session.CreateUpdateInstaller(); q.Updates = one; dynamic r = q.Install(); if ((int)r.ResultCode == 2 || (int)r.ResultCode == 3) done++; else bad++; restart |= (bool)r.RebootRequired;
                }
                catch (COMException e) { bad++; Log.Write("update: 0x" + e.ErrorCode.ToString("X8")); }
            }
            Say(restart ? "restart" : bad > 0 && done == 0 ? "failed" : "done", 100, done + " installed" + (bad > 0 ? ", " + bad + " did not work" : "") + (skipped > 0 ? ", " + skipped + " need a licence you accept on the Windows page" : "") + (restart ? ". Restart to finish." : "")); return bad > 0 ? 1 : 0;
        }
    }

    // Joining a network this PC does not know yet. The password goes straight to Windows; Halo keeps nothing.
    static class WifiJoin
    {
        [DllImport("wlanapi.dll")] static extern int WlanOpenHandle(int version, IntPtr no, out int got, out IntPtr h);
        [DllImport("wlanapi.dll")] static extern int WlanCloseHandle(IntPtr h, IntPtr no);
        [DllImport("wlanapi.dll", CharSet = CharSet.Unicode)] static extern int WlanSetProfile(IntPtr h, ref Guid card, int flags, string xml, string security, bool replace, IntPtr no, out int reason);
        [DllImport("wlanapi.dll", CharSet = CharSet.Unicode)] static extern int WlanDeleteProfile(IntPtr h, ref Guid card, string name, IntPtr no);
        public static string Want;   // chosen in the panel; the settings page asks for its password
        // How Windows calls the lock of this network. null: one Halo cannot do (offices with their own accounts, or the old and unsafe WEP).
        internal static string Lock(WifiNet n) { return !n.Locked ? n.Auth == 10 ? "OWE" : n.Auth <= 1 ? "open" : null : n.Auth == 9 ? "WPA3SAE" : n.Auth == 7 ? "WPA2PSK" : n.Auth == 4 ? "WPAPSK" : null; }
        internal static bool GoodKey(string k) { return k != null && (k.Length >= 8 && k.Length <= 63 || k.Length == 64 && Regex.IsMatch(k, "^[0-9A-Fa-f]{64}$")); }
        internal static string Profile(WifiNet n, string key)
        {
            string how = Lock(n), name = SecurityElement.Escape(n.Name), hex = BitConverter.ToString(Encoding.UTF8.GetBytes(n.Name)).Replace("-", ""); bool open = how == "open", locked = n.Locked;
            return "<?xml version=\"1.0\"?><WLANProfile xmlns=\"http://www.microsoft.com/networking/WLAN/profile/v1\"><name>" + name + "</name><SSIDConfig><SSID><hex>" + hex + "</hex><name>" + name + "</name></SSID></SSIDConfig><connectionType>ESS</connectionType><connectionMode>auto</connectionMode><MSM><security><authEncryption><authentication>" + how + "</authentication><encryption>" + (open ? "none" : how == "WPAPSK" ? "TKIP" : "AES") + "</encryption><useOneX>false</useOneX></authEncryption>" + (locked ? "<sharedKey><keyType>" + (key.Length == 64 ? "networkKey" : "passPhrase") + "</keyType><protected>false</protected><keyMaterial>" + SecurityElement.Escape(key) + "</keyMaterial></sharedKey>" : "") + "</security></MSM></WLANProfile>";
        }
        // Not on the UI thread. null when connected, else what went wrong. A password that did not work is not left behind.
        public static string Join(WifiNet n, string key)
        {
            if (App.Preview) return null; if (Lock(n) == null) return "This kind of network needs the Windows page."; if (n.Locked && !GoodKey(key)) return "A Wi-Fi password has at least 8 characters."; int v, why; IntPtr h; if (WlanOpenHandle(2, IntPtr.Zero, out v, out h) != 0) return "Wi-Fi does not answer.";
            try
            {
                Guid g = n.Card; int e = WlanSetProfile(h, ref g, 2, Profile(n, key), null, false, IntPtr.Zero, out why); if (e != 0) { Log.Write("wifi: profile refused (" + e + ")"); return e == 183 ? "Windows already knows this network. Choose it in the list." : "Windows did not accept this."; }
                bool ok = Wifi.Connect(new WifiNet { Name = n.Name, Profile = n.Name, Saved = true, Kind = n.Kind, Card = n.Card }); for (int i = 0; ok && i < 30; i++) { Thread.Sleep(500); if (Wifi.Read(false).All.Exists(x => x.On && x.Name == n.Name)) return null; } WlanDeleteProfile(h, ref g, n.Name, IntPtr.Zero); return n.Locked ? "Could not connect. Check the password." : "Could not connect.";
            }
            finally { WlanCloseHandle(h, IntPtr.Zero); }
        }
    }
}

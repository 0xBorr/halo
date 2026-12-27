using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Windows.Devices.Enumeration;

namespace Halo
{
    class PrintJob { public uint Id, State; public string Name = "", Who = ""; public int Pages, Done; public bool Paused { get { return (State & 1) != 0; } } public string Say { get { return (State & 2) != 0 ? "Went wrong" : (State & 4) != 0 ? "Being removed" : (State & 1) != 0 ? "Paused" : (State & 0x10) != 0 ? "Printing" : (State & 0x20) != 0 ? "The printer is off or out of reach" : (State & 0x40) != 0 ? "Out of paper" : (State & 0x400) != 0 ? "The printer asks for you" : "Waiting"; } } }
    class PrinterNow { public string Name = "", Driver = "", Port = "", Place = ""; public uint State, Flags; public int Jobs; public bool Shared { get { return (Flags & 0x10) != 0 || Name.StartsWith("\\\\"); } } }
    // A printer or scanner that answers on the network.
    class PrinterSeen { public string Name = "", Host = "", Path = "", Kinds = "", Id = ""; public int Port; public bool Scanner, Raw; public string Url { get { return "http://" + (Host.IndexOf(':') >= 0 ? "[" + Host + "]" : Host) + ":" + (Port > 0 ? Port : 631) + "/" + Path.Trim('/'); } } }

    static class Printing
    {
        [StructLayout(LayoutKind.Sequential)] struct DEFAULTS { public IntPtr Type, Mode; public uint Access; }
        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool OpenPrinter(string n, out IntPtr h, IntPtr d); [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool OpenPrinter(string n, out IntPtr h, ref DEFAULTS d); [DllImport("winspool.drv", SetLastError = true)] static extern bool ClosePrinter(IntPtr h);
        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool GetPrinter(IntPtr h, uint level, IntPtr b, int size, out int need); [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool EnumJobs(IntPtr h, uint first, uint most, uint level, IntPtr b, int size, out int need, out int count);
        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetJob(IntPtr h, uint id, uint level, IntPtr b, uint what); [DllImport("winspool.drv", SetLastError = true)] static extern bool DeletePrinter(IntPtr h); [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool DeletePrinterConnection(string n); [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool AddPrinterConnection(string n);
        [StructLayout(LayoutKind.Sequential)] struct INFO2 { public IntPtr Server, Name, Share, Port, Driver, Comment, Location, Mode, Sep, Processor, Type, Params, Security; public uint Attributes, Priority, Default, Start, Until, Status, Jobs, Ppm; }
        [StructLayout(LayoutKind.Sequential)] struct JOB1 { public uint Id; public IntPtr Printer, Machine, User, Document, Type, StatusText; public uint Status, Priority, Position, Total, Printed; public ushort a, b, c, d, e, f, g, h; }
        public static Func<string, PrinterNow> Look = RealLook; public static Func<string, List<PrintJob>> Queue = RealQueue; public static Func<List<string>> Scanners = RealScanners;
        static string S(IntPtr p) { return p == IntPtr.Zero ? "" : Marshal.PtrToStringUni(p) ?? ""; }
        static T With<T>(string name, Func<IntPtr, T> f) { IntPtr h; if (!OpenPrinter(name, out h, IntPtr.Zero)) throw new Win32Exception(Marshal.GetLastWin32Error()); try { return f(h); } finally { ClosePrinter(h); } }
        static PrinterNow RealLook(string name)   // may wait for a printer on the network: never on the UI thread
        {
            return With(name, h => { int need; GetPrinter(h, 2, IntPtr.Zero, 0, out need); if (need <= 0) throw new Win32Exception(Marshal.GetLastWin32Error()); IntPtr b = Marshal.AllocHGlobal(need); try { if (!GetPrinter(h, 2, b, need, out need)) throw new Win32Exception(Marshal.GetLastWin32Error()); var i = (INFO2)Marshal.PtrToStructure(b, typeof(INFO2)); return new PrinterNow { Name = name, Driver = S(i.Driver), Port = S(i.Port), Place = S(i.Location), State = i.Status, Flags = i.Attributes, Jobs = (int)i.Jobs }; } finally { Marshal.FreeHGlobal(b); } });
        }
        static List<PrintJob> RealQueue(string name)
        {
            return With(name, h => { var l = new List<PrintJob>(); int need, n; EnumJobs(h, 0, 100, 1, IntPtr.Zero, 0, out need, out n); if (need <= 0) return l; IntPtr b = Marshal.AllocHGlobal(need); try { if (EnumJobs(h, 0, 100, 1, b, need, out need, out n)) for (int i = 0; i < n; i++) { var j = (JOB1)Marshal.PtrToStructure(b + i * Marshal.SizeOf(typeof(JOB1)), typeof(JOB1)); l.Add(new PrintJob { Id = j.Id, State = j.Status, Name = S(j.Document) == "" ? "Document" : S(j.Document), Who = S(j.User), Pages = (int)j.Total, Done = (int)j.Printed }); } return l; } finally { Marshal.FreeHGlobal(b); } });
        }
        public const uint Pause = 1, Go = 2, Drop = 5, Again = 4;
        public static bool Job(string name, uint id, uint what) { return With(name, h => { bool ok = SetJob(h, id, 0, IntPtr.Zero, what); if (!ok) Log.Write("print job: " + Marshal.GetLastWin32Error()); return ok; }); }

        // What the state of a printer means, most important first. "" = ready.
        internal static string Say(uint s, uint flags)
        {
            if ((flags & 0x400) != 0) return "Off, or set to work offline"; string[] w = { "8", "Paper jam", "10", "Out of paper", "40000", "Out of toner or ink", "400000", "A cover is open", "80", "Out of reach", "2", "Something is wrong", "100000", "It needs you", "1", "Paused", "20000", "Toner or ink is running low", "400", "Printing", "10000", "Warming up", "1000000", "Asleep" };
            for (int i = 0; i < w.Length; i += 2) if ((s & Convert.ToUInt32(w[i], 16)) != 0) return w[i + 1]; return "";
        }
        // Names that are not a machine: PDF, XPS, OneNote and fax.
        internal static bool Paper(PrinterNow p) { return !Regex.IsMatch(p.Port ?? "", "^(PORTPROMPT:|nul:?|SHRFAX:|XPSPort:|FILE:|Microsoft\\.Office\\.OneNote|OneNote)", RegexOptions.IgnoreCase); }

        // Windows' own test page. null = sent
        public static string Test(string name)
        {
            return Wmi.Within(() => { dynamic w = Wmi.Open("root\\cimv2"); foreach (dynamic p in w.ExecQuery("SELECT * FROM Win32_Printer")) if (string.Equals((string)p.Name, name, StringComparison.OrdinalIgnoreCase)) { int r = Convert.ToInt32((object)p.PrintTestPage()); return r == 0 ? null : r == 5 ? "Windows did not allow it" : "Windows said " + r; } return "The printer is gone"; }, 60000);
        }

        // ---- looking around on the network: printers that speak IPP (almost all since 2010), older ones on port 9100, and scanners
        const string Protocol = "{4526e8c1-8aac-4153-9b16-55e86ada0e54}"; static readonly string[] services = { "_ipp._tcp", "_pdl-datastream._tcp", "_uscan._tcp" };
        static string Query(string service) { return "System.Devices.AepService.ProtocolId:=\"" + Protocol + "\" AND System.Devices.Dnssd.Domain:=\"local\" AND System.Devices.Dnssd.ServiceName:=\"" + service + "\""; }
        internal static PrinterSeen Make(string service, string id, string name, string[] ip, object port, string[] text)
        {
            var o = new PrinterSeen { Id = id, Name = name ?? "", Scanner = service == services[2], Raw = service == services[1], Host = (ip ?? new string[0]).OrderBy(x => x.IndexOf(':') >= 0 ? 1 : 0).FirstOrDefault() ?? "" }; int n; o.Port = int.TryParse(Convert.ToString(port, CultureInfo.InvariantCulture), out n) ? n : 0; o.Path = o.Raw || o.Scanner ? "" : "ipp/print";
            foreach (string t in text ?? new string[0]) { int i = t.IndexOf('='); if (i <= 0) continue; string k = t.Substring(0, i).ToLowerInvariant(), v = t.Substring(i + 1).Trim(); if (k == "rp" && v != "" && !o.Raw && !o.Scanner) o.Path = v; if (k == "pdl") o.Kinds = v.ToLowerInvariant(); if (k == "ty" && v != "") o.Name = v; } return o;
        }
        public static Action Find(Action<PrinterSeen> found)
        {
            var stop = new List<Action>(); foreach (string s in services)
            {
                string service = s; DeviceWatcher w = DeviceInformation.CreateWatcher(Query(service), new[] { "System.Devices.IpAddress", "System.Devices.Dnssd.PortNumber", "System.Devices.Dnssd.TextAttributes", "System.Devices.Dnssd.InstanceName" }, DeviceInformationKind.AssociationEndpointService); Func<DeviceInformation, string, object> of = (d, k) => { object v; return d.Properties.TryGetValue(k, out v) ? v : null; };
                Windows.Foundation.TypedEventHandler<DeviceWatcher, DeviceInformation> added = (x, d) => { try { var p = Make(service, d.Id, of(d, "System.Devices.Dnssd.InstanceName") as string ?? d.Name, of(d, "System.Devices.IpAddress") as string[], of(d, "System.Devices.Dnssd.PortNumber"), of(d, "System.Devices.Dnssd.TextAttributes") as string[]); if (p.Host != "" && p.Name != "") found(p); } catch (Exception e) { Log.Write("printer found: " + e.Message); } }; Windows.Foundation.TypedEventHandler<DeviceWatcher, DeviceInformationUpdate> changed = (x, d) => { };
                Action off1 = Media.On(w, "Added", added), off2 = Media.On(w, "Updated", changed); w.Start(); stop.Add(delegate { try { if (w.Status == DeviceWatcherStatus.Started || w.Status == DeviceWatcherStatus.EnumerationCompleted) w.Stop(); off1(); off2(); } catch (Exception) { } });
            }
            return delegate { foreach (Action a in stop) a(); };
        }
        static List<string> RealScanners() { return Wmi.Within(() => { var l = new List<string>(); dynamic m = Activator.CreateInstance(Type.GetTypeFromProgID("WIA.DeviceManager")); foreach (dynamic d in m.DeviceInfos) if ((int)d.Type == 1) l.Add(Convert.ToString((object)d.Properties.Item("Name").Value)); return l; }, 8000); }

        // ---- what somebody typed
        internal static bool Share(string s) { return Regex.IsMatch(s ?? "", "^\\\\\\\\[A-Za-z0-9._\\-]{1,253}\\\\[^\\\\/:*?\"<>|\\x00-\\x1f]{1,200}\\z"); }
        internal static bool Host(string s) { System.Net.IPAddress a; return !string.IsNullOrEmpty(s) && s.Length < 254 && (System.Net.IPAddress.TryParse(s, out a) && (a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6 || Regex.IsMatch(s, "^\\d+\\.\\d+\\.\\d+\\.\\d+\\z")) || Regex.IsMatch(s, "^(?![0-9.]+\\z)[A-Za-z0-9]([A-Za-z0-9\\-]{0,61}[A-Za-z0-9])?(\\.[A-Za-z0-9]([A-Za-z0-9\\-]{0,61}[A-Za-z0-9])?)*\\z")); }
        internal static PrinterSeen Typed(string s)   // 192.168.1.20, printer.local, or http://192.168.1.20:631/ipp/print
        {
            s = (s ?? "").Trim(); if (Host(s)) return new PrinterSeen { Name = "Printer " + s, Host = s, Port = 631, Path = "ipp/print", Kinds = "?" }; Uri u; if (!Uri.TryCreate(Regex.Replace(s, "^ipp:", "http:", RegexOptions.IgnoreCase), UriKind.Absolute, out u) || u.Scheme != "http" && u.Scheme != "https" || u.UserInfo != "" || u.Query != "" || !Host(u.DnsSafeHost)) return null;
            return new PrinterSeen { Name = "Printer " + u.DnsSafeHost, Host = u.DnsSafeHost, Port = u.IsDefaultPort ? 631 : u.Port, Path = u.AbsolutePath.Trim('/') == "" ? "ipp/print" : u.AbsolutePath.Trim('/') };
        }
        internal static string Clean(string s) { s = Regex.Replace(s ?? "", "[\\\\,!\"\\x00-\\x1f]", " ").Trim(); return s.Length > 120 ? s.Substring(0, 120).Trim() : s; }   // signs a printer's name may not have

        // A printer that another PC shares is only for this user and needs no administrator.
        public static string Connect(string share) { if (!Share(share)) return "Type it like \\\\pc\\printer"; if (AddPrinterConnection(share)) return null; int e = Marshal.GetLastWin32Error(); Log.Write("shared printer: " + e); return e == 5 ? "That PC does not let you in, or Windows wants an administrator to add its driver" : e == 1801 ? "There is no printer with that name" : "It could not be reached"; }
        public static AdminReply Add(PrinterSeen p) { return PageAdmin.Ask("printer-add", new Dictionary<string, object> { { "name", Clean(p.Name) }, { "host", p.Host }, { "port", p.Port.ToString(CultureInfo.InvariantCulture) }, { "path", p.Path }, { "raw", p.Raw }, { "kinds", p.Kinds } }, 240000); }
        // null = gone. Asks for an administrator only when Windows wants one.
        public static string Remove(string name)
        {
            if (name.StartsWith("\\\\")) return DeletePrinterConnection(name) ? null : "Windows did not remove it"; int e = Kill(name); if (e == 0) return null; if (e != 5) return "Windows did not remove it"; AdminReply r = PageAdmin.Ask("printer-remove", new Dictionary<string, object> { { "name", name } }, 60000); return r.Ok ? null : r.Say;
        }
        static int Kill(string name) { var d = new DEFAULTS { Access = 0xF000C }; IntPtr h; if (!OpenPrinter(name, out h, ref d)) return Marshal.GetLastWin32Error(); try { return DeletePrinter(h) ? 0 : Marshal.GetLastWin32Error(); } finally { ClosePrinter(h); } }

        // ---- the helper with administrator rights
        internal static Dictionary<string, object> AdminRemove(Dictionary<string, object> d) { string n = PageAdmin.Text(d, "name"); if (!SetPrinter.Read().Any(p => p.Name == n)) throw new AdminNo("That printer is not there any more."); int e = Kill(n); if (e != 0) throw new AdminNo("Windows did not remove it (" + e + ")."); return null; }
        // The drivers that come with Windows, by the language the printer speaks. Their names are the same in every language of Windows.
        internal static string[] Drivers(string kinds) { var l = new List<string>(); if (kinds.Contains("pclxl") || kinds.Contains("pcl6")) l.Add("Microsoft PCL6 Class Driver"); if (kinds.Contains("postscript")) l.Add("Microsoft PS Class Driver"); if (kinds.Contains("pclm") || kinds.Contains("vnd.hp-pcl") && l.Count == 0) l.Add("Microsoft PCL6 Class Driver"); return l.Distinct().ToArray(); }
        const string Modern = "$ErrorActionPreference='Stop'; try { if (-not (Get-Command Add-Printer).Parameters.ContainsKey('IppURL')) { exit 7 }; Add-Printer -Name $env:HALO_NAME -IppURL $env:HALO_URL; exit 0 } catch { [Console]::Error.WriteLine($_.Exception.Message); exit 1 }",
            Classic = "$ErrorActionPreference='Stop'; try { if (-not (Get-PrinterDriver -Name $env:HALO_DRIVER -ErrorAction SilentlyContinue)) { Add-PrinterDriver -Name $env:HALO_DRIVER }; if (-not (Get-PrinterPort -Name $env:HALO_PORT -ErrorAction SilentlyContinue)) { Add-PrinterPort -Name $env:HALO_PORT -PrinterHostAddress $env:HALO_HOST -PortNumber 9100 }; Add-Printer -Name $env:HALO_NAME -DriverName $env:HALO_DRIVER -PortName $env:HALO_PORT; exit 0 } catch { [Console]::Error.WriteLine($_.Exception.Message); exit 1 }";
        internal static string Fixed(string which) { return which == "modern" ? Modern : Classic; }
        internal static Dictionary<string, object> AdminAdd(Dictionary<string, object> d)
        {
            int port; string host = PageAdmin.Text(d, "host"), path = PageAdmin.Text(d, "path").Trim('/'), name = Clean(PageAdmin.Text(d, "name")), kinds = PageAdmin.Text(d, "kinds").ToLowerInvariant(); if (!Host(host) || name == "" || !int.TryParse(PageAdmin.Text(d, "port"), out port) || port < 0 || port > 65535 || !Regex.IsMatch(path, "^[A-Za-z0-9/_.%\\-]{0,200}\\z")) throw new AdminNo("That address cannot be used.");
            var have = new HashSet<string>(SetPrinter.Read().Select(p => p.Name), StringComparer.OrdinalIgnoreCase); string made = name; for (int i = 2; have.Contains(made); i++) made = name + " (" + i + ")"; var env = new Dictionary<string, string> { { "HALO_NAME", made }, { "HALO_HOST", host }, { "HALO_PORT", "IP_" + host }, { "HALO_URL", new PrinterSeen { Host = host, Port = port, Path = path }.Url } }; string said; Func<bool> there = () => SetPrinter.Read().Any(p => p.Name == made);
            if (!PageAdmin.Yes(d, "raw")) { int r = PageAdmin.Script(Modern, env, 120000, out said); if (there()) return new Dictionary<string, object> { { "name", made } }; if (r != 7) Log.Write("printer, ipp: " + r + " " + said.Trim()); }
            foreach (string drv in Drivers(kinds)) { env["HALO_DRIVER"] = drv; int r = PageAdmin.Script(Classic, env, 120000, out said); if (there()) return new Dictionary<string, object> { { "name", made } }; Log.Write("printer, " + drv + ": " + r + " " + said.Trim()); }
            throw new AdminNo(kinds == "?" ? "There is no printer at that address that Windows can use by itself. Check the address on the printer\u2019s own screen, or use the maker\u2019s program." : "Windows has no driver of its own that fits. The maker\u2019s program can add it, or Windows\u2019 own page.");
        }
    }

    static partial class SetPages
    {
        const string PrintKey = "HKCU\\Software\\Microsoft\\Windows NT\\CurrentVersion\\Windows";
        public static void PrinterPage(SetPage p)
        {
            p.Section("Printers"); var card = p.Card(); p.Wait(card, 2); var one = p.Card(); one.Visibility = Visibility.Collapsed; Action<string> open = null; Action load = null; string shown = null; List<SetPrinter> all = new List<SetPrinter>(); var beat = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(3) }; bool asking = false; Action<List<PrintJob>> jobs = null; Action ask = null; p.OnLeave(beat.Stop);
            Action shut = delegate { shown = null; beat.Stop(); one.Visibility = Visibility.Collapsed; };
            Action<List<SetPrinter>> show = null; show = l =>
            {
                all = l; var rows = new List<UIElement>(); foreach (SetPrinter x in l) { SetPrinter me = x; var s = new SetLine("\uE749", x.Name, x.Main ? "Used unless you choose another" : null, Ui.Row(SetPaint.Icon("\uE73E", 12, x.Main ? (Brush)SetPaint.Accent : Brushes.Transparent).At(0, 0, 12, 0), SetPaint.Icon(shown == x.Name ? "\uE70E" : "\uE70D", 10, SetPaint.Soft))) { MinHeight = 48, Tap = () => { if (shown == me.Name) shut(); else open(me.Name); show(all); } }; rows.Add(s); p.Load(() => { try { return Printing.Look(me.Name); } catch (Exception e) { Log.Write("printer: " + e.Message); return null; } }, n => { if (n == null) return; string say = Printing.Say(n.State, n.Flags); s.Say(string.Join(", ", new[] { me.Main ? "Used unless you choose another" : null, say == "" ? null : say, n.Jobs > 0 ? n.Jobs == 1 ? "1 waiting" : n.Jobs + " waiting" : null }.Where(y => y != null))); }); }
                if (l.Count == 0) rows.Add(new SetLine("\uE749", "No printers", "A printer with a USB cable comes by itself when you plug it in", null)); else rows.Add(p.Switch("\uE895", "Follow the last one used", "The printer you used last becomes the default", () => Num(PrintKey, "LegacyDefaultPrinterMode", 0) == 0, v => Sys.Put(PrintKey, "LegacyDefaultPrinterMode", v ? 0 : 1, RegistryValueKind.DWord))); if (rows[0] is SetLine) ((SetLine)rows[0]).Key = "Printers"; Put(p, card, rows);
            };
            load = () => Get(p, card, "Printers", SetMore.Printers, show);
            open = name =>
            {
                shown = name; one.Visibility = Visibility.Visible; SetPrinter me = all.Find(x => x.Name == name); SetLine test = null; string seen = null; SetToggle main = null;
                main = new SetToggle(() => me.Main, v => { if (!v) { p.Dispatcher.BeginInvoke(new Action(main.Show)); return; } Sys.Put(PrintKey, "LegacyDefaultPrinterMode", 1, RegistryValueKind.DWord); Sys.Printer(name); foreach (SetPrinter y in all) y.Main = y == me; show(all); });
                test = new SetLine("\uE8A5", "Test page", "To see if it works", SetTap.Button("Print", () => { if (App.Preview) return; test.Say("Sending\u2026"); string no = null; Work(p, () => { no = "Windows did not answer"; no = Printing.Test(name); }, () => test.Say(no ?? "It is on its way to the printer")); }, 0));
                var rest = new List<UIElement> { new SetLine("\uE749", name, null, null), new SetLine("\uE73E", "Default printer", "Used unless you choose another", main), test, new SetLine("\uE74D", "Remove this printer", null, SetTap.Button("Remove", () => p.View.Ask("Remove " + name + "?", SetPaint.Wrap("You can add it again later. What still waits to be printed is lost.", 12.5, Ui.Dim, false), "Remove", "Cancel", true, () => { string no = null; Work(p, () => { no = "Windows did not remove it"; no = Printing.Remove(name); }, () => { if (no != null) Says(p, name + " is still there", no); else shut(); load(); }); }, null), 2)) };
                jobs = l =>
                {
                    if (shown != name) return; string sig = string.Join("|", l.Select(j => j.Id + "," + j.State + "," + j.Done)); if (sig == seen) return; seen = sig; Action<uint, uint> act = (id, what) => { Work(p, () => { foreach (uint x in id == 0 ? l.Select(j => j.Id).ToArray() : new[] { id }) Printing.Job(name, x, what); }, () => { seen = null; }); }; var q = new List<UIElement> { new SetLine("\uE8FD", "Waiting to be printed", l.Count == 0 ? "Nothing" : l.Count == 1 ? "1 document" : l.Count + " documents", l.Count < 2 ? null : SetTap.Button("Remove all", () => act(0, Printing.Drop), 0)) };
                    foreach (PrintJob j in l) { PrintJob x = j; q.Add(new SetLine(null, j.Name, j.Say + (j.Pages > 0 ? ", " + (j.Done > 0 ? j.Done + " of " : "") + j.Pages + (j.Pages == 1 ? " page" : " pages") : "") + (j.Who == "" || j.Who.Equals(Environment.UserName, StringComparison.OrdinalIgnoreCase) ? "" : ", from " + j.Who), Ui.Row(SetTap.Button(j.Paused ? "Go on" : "Pause", () => act(x.Id, x.Paused ? Printing.Go : Printing.Pause), 0), SetTap.Button("Remove", () => act(x.Id, Printing.Drop), 0).At(6, 0, 0, 0))) { MinHeight = 46 }); } Put(p, one, rest.Concat(q));
                };
                jobs(new List<PrintJob>()); beat.Start(); ask();
            };
            ask = delegate { if (asking || shown == null || p.Dead) return; asking = true; string name = shown; p.Load(() => { try { return Printing.Queue(name); } catch (Exception) { return new List<PrintJob>(); } }, l => { asking = false; if (jobs != null && shown == name) jobs(l); }); }; beat.Tick += delegate { ask(); }; load();

            // ---- adding
            p.Section("Add"); var add = p.Card(); var near = p.Card(); near.Visibility = Visibility.Collapsed; Action stop = null; bool busy = false; var seen2 = new List<PrinterSeen>(); Action list = null; p.OnLeave(delegate { if (stop != null) stop(); stop = null; }); Action quit = delegate { if (stop != null) stop(); stop = null; };
            Action<PrinterSeen> take = x => { if (busy || App.Preview) return; busy = true; list(); AdminReply r = null; Work(p, () => r = Printing.Add(x), () => { busy = false; list(); if (r == null || !r.Ok) { if (r == null || !r.Cancelled) Says(p, x.Name + " was not added", r == null ? "Something went wrong." : r.Say); return; } Says(p, "Added", PageAdmin.Text(r.Data, "name") + " is ready. A test page shows if it really works."); load(); }); };
            list = delegate
            {
                var rows = new List<UIElement> { new SetLine("\uE721", busy ? "Adding\u2026" : stop == null ? "Found on your network" : "Looking around\u2026", busy ? "Windows looks for a driver. This can take a minute" : seen2.Count == 0 ? "The printer must be on, and on the same network as this PC" : null, stop == null ? null : SetTap.Button("Stop", () => { quit(); list(); }, 0)) }; foreach (PrinterSeen s in seen2.Where(x => !x.Raw || !seen2.Exists(y => !y.Raw && !y.Scanner && y.Host == x.Host)).OrderBy(x => x.Scanner).ThenBy(x => x.Name)) { PrinterSeen x = s; rows.Add(new SetLine(s.Scanner ? "\uE8FE" : "\uE749", s.Name, (s.Scanner ? "Scanner, " : "") + s.Host, s.Scanner ? SetTap.Button("Add in Windows", () => SetView.Launch("ms-settings:printers"), 0) : SetTap.Button("Add", () => take(x), 1)) { MinHeight = 46 }); } Put(p, near, rows);
            };
            Action look = delegate { if (stop != null) return; near.Visibility = Visibility.Visible; seen2.Clear(); if (!App.Preview) try { stop = Printing.Find(x => p.Dispatcher.BeginInvoke(new Action(delegate { if (p.Dead || seen2.Exists(y => y.Id == x.Id || y.Scanner == x.Scanner && y.Raw == x.Raw && y.Host == x.Host)) return; seen2.Add(x); list(); }))); var end = new DispatcherTimer { Interval = TimeSpan.FromSeconds(40) }; end.Tick += delegate { end.Stop(); if (p.Dead || stop == null) return; quit(); list(); }; end.Start(); } catch (Exception e) { Log.Write("printers, looking: " + e.Message); } list(); };
            Action type = delegate
            {
                var f = new SetField("", "192.168.1.20 or \\\\pc\\printer", null, null, false) { Width = 300, HorizontalAlignment = HorizontalAlignment.Left }; p.View.Ask("Where is the printer?", Ui.Col(SetPaint.Wrap("The address stands on the printer\u2019s own screen, under network. A printer of another PC starts with \\\\", 12.5, Ui.Dim, false), f.At(0, 12, 0, 0)), "Add", "Cancel", false, delegate
                {
                    string s = f.Box.Text.Trim(); if (s.StartsWith("\\\\")) { string no = null; Work(p, () => { no = "It could not be reached"; no = Printing.Connect(s); }, () => { if (no != null) Says(p, "The printer was not added", no); load(); }); return; } PrinterSeen x = Printing.Typed(s); if (x == null) { Says(p, "That is not an address", "Type numbers such as 192.168.1.20, a name such as printer.local, or \\\\pc\\printer."); return; } near.Visibility = Visibility.Visible; take(x);
                }, null); f.Dispatcher.BeginInvoke(new Action(delegate { f.Box.Focus(); }), DispatcherPriority.Input);
            };
            Put(p, add, new UIElement[] { new SetLine("\uE721", "Find a printer", "On your Wi-Fi or cable network", SetTap.Button("Look", look, 1)) { Key = "Add a printer" }, new SetLine("\uE774", "Add by address", "When it is not found, or belongs to another PC", SetTap.Button("Type it", type, 0)), new SetLine("\uE88E", "With a USB cable", "Plug it in and turn it on. Windows adds it by itself", null), Outside("\uE713", "Something else", "An old printer, or one with its own disk: the page of Windows", "ms-settings:printers") });
            p.Section("Scanners"); var scan = p.Card(); p.Wait(scan, 1); Get(p, scan, "Scanners", Printing.Scanners, l => Put(p, scan, (l.Count == 0 ? new List<UIElement> { new SetLine("\uE8FE", "No scanners", "One with a USB cable comes by itself. For one on the network, use Find a printer", null) } : l.Select(s => (UIElement)new SetLine("\uE8FE", s, "Ready", null) { MinHeight = 46 }).ToList())));
        }
    }
}

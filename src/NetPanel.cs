using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Edge = System.Windows.Controls.Dock;

namespace Halo
{
    public class NetLink { public string Id = "", Name = "", Device = "", Network = ""; public bool Up, Wifi, Vpn, Public; public long Speed; public int Index; internal IPAddress Gateway; internal NetworkInterface Card; }
    public class NetSnap { public NetLink Main; public List<NetLink> Others = new List<NetLink>(); public bool HasWifi, Online = true; }

    // What is connected right now. Read on another thread by the bar's regular check; the panel opens with the latest answer.
    public static class NetInfo
    {
        public static volatile NetSnap Now; public static event Action Changed; static readonly object gate = new object();
        static Dictionary<string, KeyValuePair<string, bool>> names; static string namesFor; static int namesAt; static bool online = true; internal static volatile bool Watched;   // the panel is open: look more often
        [DllImport("iphlpapi.dll")] static extern int GetBestInterface(uint to, out int index);   // only looks in the routing table; nothing is sent
        public static void Say() { Action c = Changed; if (c != null) c(); }
        static readonly string[] vpnWords = { "vpn", "wireguard", "wintun", "tap-", "tailscale", "zerotier", "nordlynx", "openvpn", "anyconnect", "fortinet" };
        internal static bool IsVpn(string device, string name, int type) { string s = (device + " " + name).ToLowerInvariant(); return type == 23 || type == 53 || type == 131 || vpnWords.Any(s.Contains); }
        public static NetSnap Read()
        {
            lock (gate)
            {
                var s = new NetSnap(); var l = new List<NetLink>();
                foreach (NetworkInterface i in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (i.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue; bool wifi = i.NetworkInterfaceType == NetworkInterfaceType.Wireless80211; if (wifi && !i.Name.Contains("*")) s.HasWifi = true; if (i.OperationalStatus != OperationalStatus.Up) continue;
                    try
                    {
                        IPInterfaceProperties p = i.GetIPProperties(); if (!p.UnicastAddresses.Any(a => a.Address.AddressFamily == AddressFamily.InterNetwork && !a.Address.ToString().StartsWith("169.254."))) if (p.GatewayAddresses.Count == 0) continue;   // no usable address: not worth a row
                        int n = 0; try { n = p.GetIPv4Properties().Index; } catch (NetworkInformationException) { }
                        l.Add(new NetLink { Id = i.Id, Name = i.Name, Device = i.Description, Up = true, Wifi = wifi, Vpn = !wifi && IsVpn(i.Description, i.Name, (int)i.NetworkInterfaceType), Speed = i.Speed, Index = n, Card = i, Gateway = p.GatewayAddresses.Select(g => g.Address).FirstOrDefault(g => g.AddressFamily == AddressFamily.InterNetwork && !g.Equals(IPAddress.Any)) ?? p.GatewayAddresses.Select(g => g.Address).FirstOrDefault() });
                    }
                    catch (NetworkInformationException) { }
                }
                int best; if (GetBestInterface(0x08080808, out best) != 0) best = -1; s.Main = Pick(l, best);
                string sig = string.Join("|", l.Select(x => x.Id)); if (names == null || sig != namesFor || Environment.TickCount - namesAt > (Watched ? 2000 : 30000))
                {
                    names = SetNet.Names(); namesFor = sig; namesAt = Environment.TickCount;
                    try { dynamic m = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("DCB00C01-570F-4A9B-8D69-199FDBA5723B"))); online = (bool)m.IsConnectedToInternet; } catch (Exception) { online = true; }
                }
                s.Online = online; foreach (NetLink x in l) { KeyValuePair<string, bool> n; if (names.TryGetValue(x.Id, out n)) { x.Network = n.Key; x.Public = n.Value; } }
                s.Others = l.Where(x => x != s.Main).OrderByDescending(x => x.Vpn).ThenBy(x => x.Name).ToList(); Now = s; return s;
            }
        }
        // The connection Windows uses, unless that is a VPN: then the one underneath it.
        internal static NetLink Pick(List<NetLink> l, int best) { var g = l.Where(x => x.Gateway != null).ToList(); return g.FirstOrDefault(x => x.Index == best && !x.Vpn) ?? g.Where(x => !x.Vpn).OrderBy(x => x.Wifi).FirstOrDefault() ?? g.FirstOrDefault(); }
        public static string Link(long bits) { return bits <= 0 || bits >= 1000000000000L ? "" : bits >= 1000000000 ? (bits / 1e9).ToString("0.#", CultureInfo.InvariantCulture) + " Gbps" : bits >= 1000000 ? bits / 1000000 + " Mbps" : ""; }
        public static string Rate(double b) { b = Math.Max(0, b); return b < 1000 * 1024 ? Math.Round(b / 1024) + " KB/s" : (b / 1048576).ToString(b < 99.95 * 1048576 ? "0.0" : "0", CultureInfo.InvariantCulture) + " MB/s"; }
        public static string Ms(int ms) { return ms == -2 ? "\u2026" : ms < 0 ? "No answer" : ms < 1 ? "< 1 ms" : ms + " ms"; }
    }

    // Counts bytes into a speed. A new adapter or a counter that starts again gives 0, never a wild number.
    public class NetMeter
    {
        string id; long down, up; double at;
        public void Add(string card, long d, long u, double sec, out double downRate, out double upRate)
        {
            downRate = upRate = 0; double t = sec - at; if (card == id && t > 0.02 && d >= down && u >= up) { downRate = (d - down) / t; upRate = (u - up) / t; } else if (card == id && t <= 0.02) return; id = card; down = d; up = u; at = sec;
        }
    }

    // Lives only while the panel is open: two samples of the speed a second and a ping every two seconds, on their own threads.
    class NetPulse
    {
        readonly CancellationTokenSource stop = new CancellationTokenSource(); public Action<double, double> Speed; public Action<int, int> Ping;   // called on the panel's thread
        public void Start(Dispatcher ui)
        {
            CancellationToken t = stop.Token; Task.Factory.StartNew(delegate
            {
                var m = new NetMeter(); var clock = System.Diagnostics.Stopwatch.StartNew();
                do
                {
                    double d = 0, u = 0; NetSnap s = NetInfo.Now; if (s != null && s.Main != null && s.Main.Card != null) try { var x = s.Main.Card.GetIPv4Statistics(); m.Add(s.Main.Id, x.BytesReceived, x.BytesSent, clock.Elapsed.TotalSeconds, out d, out u); } catch (NetworkInformationException) { }
                    double a = d, b = u; ui.BeginInvoke(new Action(delegate { if (!t.IsCancellationRequested) Speed(a, b); }));
                } while (!t.WaitHandle.WaitOne(500));
            }, t, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            Task.Factory.StartNew(delegate
            {
                do
                {
                    NetSnap s = NetInfo.Now; IPAddress gw = s == null || s.Main == null ? null : s.Main.Gateway; if (s == null) continue; var near = Task.Run(() => Once(gw)); int far = s.Main == null ? -1 : Once(new IPAddress(new byte[] { 1, 1, 1, 1 })); if (far < 0 && s.Main != null) far = Once(new IPAddress(new byte[] { 8, 8, 8, 8 }));
                    int a = near.Result, b = far; ui.BeginInvoke(new Action(delegate { if (!t.IsCancellationRequested) Ping(a, b); }));
                } while (!t.WaitHandle.WaitOne(2000));
            }, t, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }
        static int Once(IPAddress a) { if (a == null) return -1; try { using (var p = new Ping()) { PingReply r = p.Send(a, 1000); return r.Status == IPStatus.Success ? (int)r.RoundtripTime : -1; } } catch (PingException) { return -1; } catch (ObjectDisposedException) { return -1; } }
        public void Stop() { stop.Cancel(); }
    }

    // ================================================================ Wi-Fi
    public class WifiNet { public string Name = "", Profile = ""; public int Signal, Kind, Auth; public bool Locked, Saved, On; public Guid Card; }
    public class WifiList { public enum Is { Ready, NoCard, Off, NotAllowed, Failed } public Is State; public List<WifiNet> All = new List<WifiNet>(); }

    static class Wifi
    {
        public static volatile WifiList Now;   // from the last time the panel was open
        [DllImport("wlanapi.dll")] static extern int WlanOpenHandle(int version, IntPtr no, out int got, out IntPtr h);
        [DllImport("wlanapi.dll")] static extern int WlanCloseHandle(IntPtr h, IntPtr no);
        [DllImport("wlanapi.dll")] static extern int WlanEnumInterfaces(IntPtr h, IntPtr no, out IntPtr list);
        [DllImport("wlanapi.dll")] static extern int WlanGetAvailableNetworkList(IntPtr h, ref Guid card, int flags, IntPtr no, out IntPtr list);
        [DllImport("wlanapi.dll")] static extern int WlanScan(IntPtr h, ref Guid card, IntPtr ssid, IntPtr ie, IntPtr no);
        [DllImport("wlanapi.dll")] static extern void WlanFreeMemory(IntPtr p);
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct CONNECT { public int Mode; [MarshalAs(UnmanagedType.LPWStr)] public string Profile; public IntPtr Ssid, Bssids; public int Kind, Flags; }
        [DllImport("wlanapi.dll")] static extern int WlanConnect(IntPtr h, ref Guid card, ref CONNECT c, IntPtr no);
        const int Row = 628, CardRow = 532;

        // One adapter's list as Windows returns it: a count, an unused number, then rows of 628 bytes.
        internal static List<WifiNet> Parse(byte[] b, Guid card)
        {
            var l = new List<WifiNet>(); if (b == null || b.Length < 8) return l; int n = Math.Min(BitConverter.ToInt32(b, 0), (b.Length - 8) / Row);
            for (int i = 0; i < n; i++)
            {
                int o = 8 + i * Row, len = BitConverter.ToInt32(b, o + 512); if (len <= 0 || len > 32) continue;   // hidden networks have no name
                string profile = Encoding.Unicode.GetString(b, o, 512); int z = profile.IndexOf('\0'); if (z >= 0) profile = profile.Substring(0, z); int flags = BitConverter.ToInt32(b, o + 620); string name = Encoding.UTF8.GetString(b, o + 516, len).Trim('\0', ' '); if (name == "") continue;
                l.Add(new WifiNet { Name = name, Profile = profile, Kind = BitConverter.ToInt32(b, o + 548), Signal = (int)Ui.Clamp(BitConverter.ToInt32(b, o + 604), 0, 100), Locked = BitConverter.ToInt32(b, o + 608) != 0, Auth = BitConverter.ToInt32(b, o + 612), On = (flags & 1) != 0, Saved = (flags & 2) != 0 && profile != "", Card = card });
            }
            return l;
        }
        // Every network once: connected first, then the ones this PC knows, then by strength.
        internal static List<WifiNet> Tidy(IEnumerable<WifiNet> l)
        {
            return l.GroupBy(x => x.Name).Select(g => { WifiNet a = g.OrderByDescending(x => x.On).ThenByDescending(x => x.Saved).ThenByDescending(x => x.Signal).First(); a.Signal = g.Max(x => x.Signal); return a; }).OrderByDescending(x => x.On).ThenByDescending(x => x.Saved).ThenByDescending(x => x.Signal).ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        internal static WifiList.Is Meaning(int error) { return error == 0 ? WifiList.Is.Ready : error == 5 ? WifiList.Is.NotAllowed : error == unchecked((int)0x80342002) ? WifiList.Is.Off : error == 1062 ? WifiList.Is.NoCard : WifiList.Is.Failed; }   // 1062: the Wi-Fi service is not running
        internal static int Count() { int v; IntPtr h; if (WlanOpenHandle(2, IntPtr.Zero, out v, out h) != 0) return 0; try { bool off; return Cards(h, out off).Count; } finally { WlanCloseHandle(h, IntPtr.Zero); } }
        static List<Guid> Cards(IntPtr h, out bool off)
        {
            var l = new List<Guid>(); off = false; IntPtr p; if (WlanEnumInterfaces(h, IntPtr.Zero, out p) != 0) return l;
            try { int n = Marshal.ReadInt32(p); for (int i = 0; i < n; i++) { IntPtr r = IntPtr.Add(p, 8 + i * CardRow); l.Add((Guid)Marshal.PtrToStructure(r, typeof(Guid))); if (Marshal.ReadInt32(r, 528) == 0) off = true; } } finally { WlanFreeMemory(p); } return l;
        }
        // Not on the panel's thread: the first answer can take a moment. scan: also ask the card to look around again; results come with a later read.
        public static WifiList Read(bool scan)
        {
            var o = new WifiList { State = WifiList.Is.NoCard }; int v; IntPtr h; int e = WlanOpenHandle(2, IntPtr.Zero, out v, out h); if (e != 0) { o.State = Meaning(e); return o; }
            try
            {
                bool off; var cards = Cards(h, out off); var all = new List<WifiNet>(); if (cards.Count == 0) return o; o.State = off ? WifiList.Is.Off : WifiList.Is.Failed;
                foreach (Guid c in cards)
                {
                    Guid g = c; IntPtr p; if (scan) WlanScan(h, ref g, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero); e = WlanGetAvailableNetworkList(h, ref g, 0, IntPtr.Zero, out p); if (e != 0) { if (o.State != WifiList.Is.Ready && !off) o.State = Meaning(e); continue; }
                    try { int n = (int)Ui.Clamp(Marshal.ReadInt32(p), 0, 500); var b = new byte[8 + n * Row]; Marshal.Copy(p, b, 0, b.Length); all.AddRange(Parse(b, c)); o.State = WifiList.Is.Ready; } finally { WlanFreeMemory(p); }
                }
                o.All = Tidy(all); return o;
            }
            finally { WlanCloseHandle(h, IntPtr.Zero); }
        }
        // Only for networks Windows already has a password for.
        public static bool Connect(WifiNet n)
        {
            if (App.Preview || !n.Saved) return false; int v; IntPtr h; if (WlanOpenHandle(2, IntPtr.Zero, out v, out h) != 0) return false;
            try { Guid g = n.Card; var c = new CONNECT { Mode = 0, Profile = n.Profile, Kind = n.Kind == 2 ? 2 : 1 }; int e = WlanConnect(h, ref g, ref c, IntPtr.Zero); if (e != 0) Log.Write("wifi: could not connect (" + e + ")"); return e == 0; } finally { WlanCloseHandle(h, IntPtr.Zero); }
        }
    }

    // ================================================================ the graph: download as a filled line, upload as a thin one on top, on one scale
    class NetGraph : FrameworkElement
    {
        static readonly DependencyProperty SlideProperty = DependencyProperty.Register("Slide", typeof(double), typeof(NetGraph), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
        const int Keep = 60; const double Least = 96 * 1024; readonly double[] down = new double[Keep + 2], up = new double[Keep + 2]; double top = Least, topWas = Least; int over = -1;
        readonly Pen a, b; readonly Brush fill, dotA, dotB; static readonly Pen grid = Line(Ui.B(16, 255, 255, 255), 1), cross = Line(Ui.B(70, 255, 255, 255), 1); public Action<double, double, bool> Point;   // the values under the mouse, or the newest ones
        static Pen Line(Brush b, double w) { var p = new Pen(b, w) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; p.Freeze(); return p; }
        public NetGraph(Color d, Color u)
        {
            Height = 72; ClipToBounds = true; dotA = Ui.B(255, d.R, d.G, d.B); dotB = Ui.B(255, u.R, u.G, u.B); a = Line(dotA, 2); b = Line(dotB, 1.5); var g = new LinearGradientBrush(Color.FromArgb(78, d.R, d.G, d.B), Color.FromArgb(2, d.R, d.G, d.B), 90); g.Freeze(); fill = g;
        }
        public void Add(double d, double u, bool glide)
        {
            Array.Copy(down, 1, down, 0, Keep + 1); Array.Copy(up, 1, up, 0, Keep + 1); down[Keep + 1] = d; up[Keep + 1] = u; topWas = top + (topWas - top) * (double)GetValue(SlideProperty); top = Math.Max(Least, Math.Max(down.Max(), up.Max()) * 1.15); Tell();
            if (!glide || SetMo.Off) { BeginAnimation(SlideProperty, null); topWas = top; InvalidateVisual(); return; }
            var s = new DoubleAnimation(1, 0, Ui.Ms(520)) { FillBehavior = FillBehavior.Stop }; Timeline.SetDesiredFrameRate(s, 60); BeginAnimation(SlideProperty, s);   // steady, so the line flows instead of stepping
        }
        void Tell() { int i = over < 0 ? Keep + 1 : over; if (Point != null) Point(down[i], up[i], over >= 0); }
        protected override void OnMouseMove(MouseEventArgs e) { int i = (int)Ui.Clamp(Math.Round(e.GetPosition(this).X / Math.Max(1, ActualWidth - 4) * Keep) + 1, 1, Keep + 1); if (i == over) return; over = i; Tell(); InvalidateVisual(); }
        protected override void OnMouseLeave(MouseEventArgs e) { over = -1; Tell(); InvalidateVisual(); }
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, h = ActualHeight, s = (double)GetValue(SlideProperty), step = (w - 4) / Keep, t = top + (topWas - top) * s; if (w < 10) return; d.DrawRectangle(Ui.Clear, null, new Rect(0, 0, w, h)); foreach (double y in new[] { 0.5, Math.Round(h / 2) - 0.5, h - 0.5 }) d.DrawLine(grid, new Point(0, y), new Point(w, y));
            Curve(d, down, w, h, s, step, t, fill, a, dotA); Curve(d, up, w, h, s, step, t, null, b, dotB); if (over >= 0) { double x = Math.Round((over - 1) * step) + 0.5; d.DrawLine(cross, new Point(x, 0), new Point(x, h)); }
        }
        // A soft curve through the samples that never swings past them.
        static void Curve(DrawingContext d, double[] v, double w, double h, double s, double step, double top, Brush fill, Pen line, Brush dot)
        {
            Func<int, Point> at = i => new Point((i - 1 + s) * step, h - 2 - (h - 9) * Ui.Clamp(v[i] / top, 0, 1)); Func<int, double> lean = i => { if (i <= 0 || i > Keep) return 0; double l = at(i).Y - at(i - 1).Y, r = at(i + 1).Y - at(i).Y; return l * r <= 0 ? 0 : 2 * l * r / (l + r) / 3; }; var g = new StreamGeometry(); var f = new StreamGeometry();
            foreach (bool area in new[] { false, true }) using (var c = (area ? f : g).Open()) { Point p = at(0); if (area) { c.BeginFigure(new Point(p.X, h), true, true); c.LineTo(p, false, false); } else c.BeginFigure(p, false, false); for (int i = 1; i <= Keep + 1; i++) { Point q = at(i); c.BezierTo(new Point(p.X + step / 3, p.Y + lean(i - 1)), new Point(q.X - step / 3, q.Y - lean(i)), q, !area, true); p = q; } if (area) c.LineTo(new Point(p.X, h), false, false); }
            f.Freeze(); g.Freeze(); if (fill != null) d.DrawGeometry(fill, null, f); d.DrawGeometry(null, line, g); if (s < 0.01) d.DrawEllipse(dot, null, at(Keep + 1), 3, 3); else { double y0 = at(Keep).Y, y1 = at(Keep + 1).Y, k = 1 - s; k = k * k * (3 - 2 * k); d.DrawEllipse(dot, null, new Point(w - 4, y0 + (y1 - y0) * k), 3, 3); }
        }
    }

    // ================================================================ the panel's contents
    class NetView
    {
        public const double W = 350; const double RowH = 40; public readonly StackPanel Body; public Action<WifiNet> Pick = delegate { }; public Action<string> Go = delegate { }; public Action Resized = delegate { };
        readonly Glyph icon = new Glyph("wired", 20); readonly TextBlock name = Ui.T("", 15, null, true), about = Ui.T("", 12, Ui.Dim, false), state = Ui.T("", 12, null, false), near = Ui.T("", 13, null, true), far = Ui.T("", 13, null, true), rateDown = Ui.T("", 15, null, true), rateUp = Ui.T("", 15, null, true), then = Ui.T("", 11.5, Ui.Dim, false); readonly System.Windows.Shapes.Ellipse dot = new System.Windows.Shapes.Ellipse { Width = 8, Height = 8, Margin = new Thickness(0, 1, 7, 0), VerticalAlignment = VerticalAlignment.Center };
        readonly StackPanel live, rows = new StackPanel(), others = new StackPanel(); readonly Border wifi, more; readonly AudioPanel.SoftScroll scroll; readonly TextBlock none = SetPaint.Wrap("", 12.5, Ui.Dim, false); readonly Border ask; readonly TextBlock askText = Ui.T("", 12.5, null, false); string askGo = "", shown = "", busy; readonly double most; readonly NetGraph graph; WifiList last;
        public static Color UpColor(Color a) { Color u = Color.FromRgb(255, 178, 140); return Math.Abs(a.R - u.R) + Math.Abs(a.G - u.G) + Math.Abs(a.B - u.B) < 150 ? Color.FromRgb(127, 224, 230) : u; }   // peach, unless the accent already is

        public NetView(double room)
        {
            most = room; Color d = Ui.Accent, u = UpColor(d); graph = new NetGraph(d, u) { Point = Rates, Margin = new Thickness(0, 10, 0, 0) };
            var tile = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(10), Background = Ui.Faint, Child = icon, Margin = new Thickness(0, 0, 12, 0) }; var words = Ui.Col(name, about.At(0, 1, 0, 0)); words.VerticalAlignment = VerticalAlignment.Center; var right = Ui.Row(dot, state).At(10, 0, 2, 0); right.VerticalAlignment = VerticalAlignment.Center;
            var head = new DockPanel(); DockPanel.SetDock(tile, Edge.Left); DockPanel.SetDock(right, Edge.Right); head.Children.Add(tile); head.Children.Add(right); head.Children.Add(words);
            var speeds = new DockPanel(); DockPanel.SetDock(then, Edge.Right); then.VerticalAlignment = VerticalAlignment.Top; speeds.Children.Add(then); speeds.Children.Add(Ui.Row(Speed("Download", d, rateDown), Speed("Upload", u, rateUp)));
            var ping = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new Thickness(-3, 12, -3, 0) }; ping.Children.Add(Reply("Router", near, "How long your router takes to answer")); ping.Children.Add(Reply("Internet", far, "How long a server on the internet takes to answer")); live = Ui.Col(speeds.At(0, 14, 0, 0), graph, ping);
            scroll = new AudioPanel.SoftScroll(rows); ask = Ui.Button(askText, () => Go(askGo), null); ask.HorizontalAlignment = HorizontalAlignment.Left; ask.Background = Ui.Faint; ask.Padding = new Thickness(12, 5, 12, 6); ask.Margin = new Thickness(6, 8, 0, 2); none.Margin = new Thickness(6, 2, 6, 2);
            wifi = Ui.Card(Ui.Col(AudioPanel.Head("Wi-Fi"), scroll, none, ask)); more = Ui.Card(Ui.Col(AudioPanel.Head("Also connected"), others));
            var go = new DockPanel(); var arrow = Ui.I("\uE76C", 10); arrow.Foreground = Ui.Dim; DockPanel.SetDock(arrow, Edge.Right); go.Children.Add(arrow); go.Children.Add(Ui.T("Advanced settings", 13, Ui.Dim, false)); var foot = Ui.Button(go, () => Go(""), null); foot.Padding = new Thickness(16, 7, 14, 8);
            Body = Ui.Col(Ui.Card(Ui.Col(head, live)), wifi, more, foot); Ping(-2, -2); Rates(0, 0, false); Show((NetSnap)null); Show((WifiList)null);
        }
        static FrameworkElement Speed(string what, Color c, TextBlock t) { t.Width = 104; t.TextTrimming = TextTrimming.None; return Ui.Col(Ui.Row(new Border { Width = 8, Height = 3, CornerRadius = new CornerRadius(1.5), Background = Ui.B(255, c.R, c.G, c.B), Margin = new Thickness(0, 1, 6, 0) }, Ui.T(what, 11.5, Ui.Dim, false)), t.At(0, 1, 0, 0)); }
        static FrameworkElement Reply(string what, TextBlock t, string tip) { var d = new DockPanel(); DockPanel.SetDock(t, Edge.Right); d.Children.Add(t); d.Children.Add(Ui.T(what, 12, Ui.Dim, false)); return new Border { Child = d, Background = Ui.B(14, 255, 255, 255), CornerRadius = new CornerRadius(8), Padding = new Thickness(11, 7, 11, 8), Margin = new Thickness(3, 0, 3, 0), ToolTip = tip }; }

        public void Beat(double d, double u, bool glide) { graph.Add(d, u, glide); }
        void Rates(double d, double u, bool past) { Say(rateDown, NetInfo.Rate(d)); Say(rateUp, NetInfo.Rate(u)); Say(then, past ? "Earlier" : ""); }
        static void Say(TextBlock t, string s) { if (t.Text != s) t.Text = s; }
        public void Ping(int router, int internet) { Say(near, NetInfo.Ms(router)); near.Foreground = router == -1 ? Ui.Dim : Ui.White; Say(far, NetInfo.Ms(internet)); far.Foreground = internet == -1 ? Ui.Dim : Ui.White; }
        static bool Set(UIElement e, bool on) { var v = on ? Visibility.Visible : Visibility.Collapsed; if (e.Visibility == v) return false; e.Visibility = v; return true; }

        public void Show(NetSnap s)
        {
            NetLink m = s == null ? null : s.Main; bool moved = Set(live, m != null || s == null); icon.Kind = m == null ? s == null ? "wired" : "offline" : m.Wifi ? "wifi" : "wired"; Say(name, s == null ? "Looking\u2026" : m == null ? "No connection" : m.Network != "" ? m.Network : m.Name);
            string link = m == null ? "" : NetInfo.Link(m.Speed); Say(about, s == null ? "" : m == null ? s.HasWifi ? "Check the cable or choose a network" : "Check the network cable" : (m.Wifi ? "Wi-Fi" : m.Vpn ? "VPN" : "Ethernet") + (link == "" ? "" : ", " + link)); about.ToolTip = m == null ? null : m.Device;
            bool well = m != null && s.Online; Say(state, s == null ? "" : m == null ? "Offline" : well ? "Connected" : "No internet"); dot.Fill = well ? SetPaint.Good : m != null ? Ui.B(255, 255, 208, 128) : SetPaint.Danger; moved |= Set(dot, s != null);
            moved |= Set(wifi, s != null && s.HasWifi && (last == null || last.State != WifiList.Is.NoCard)); var l = s == null ? new List<NetLink>() : s.Others.Take(4).ToList(); string sig = string.Join("|", l.Select(x => x.Id + x.Name + x.Network + x.Speed + x.Vpn));
            if (!Equals(others.Tag, sig)) { others.Tag = sig; others.Children.Clear(); foreach (NetLink x in l) others.Children.Add(Other(x)); moved = true; } moved |= Set(more, l.Count > 0); if (moved) Resized();
        }
        static FrameworkElement Other(NetLink x)
        {
            var d = new DockPanel { Height = 34, ToolTip = x.Device, Background = Ui.Clear }; UIElement g = x.Wifi ? (UIElement)new Glyph("wifi", 15) : Ui.I(x.Vpn ? "\uE705" : "\uE839", 14); var pic = new Border { Width = 40, Child = g }; DockPanel.SetDock(pic, Edge.Left); var kind = Ui.T(x.Vpn ? "VPN" : x.Wifi ? "Wi-Fi" : NetInfo.Link(x.Speed) == "" ? "On" : NetInfo.Link(x.Speed), 12, Ui.Dim, false).At(8, 0, 6, 0); DockPanel.SetDock(kind, Edge.Right);
            d.Children.Add(pic); d.Children.Add(kind); d.Children.Add(Ui.T(x.Name, 13, null, false)); return d;
        }

        public void Busy(string n) { busy = n; shown = null; if (last != null) Show(last); }
        public string Waiting { get { return busy; } }
        public void Show(WifiList l)
        {
            last = l; if (l != null && busy != null && l.All.Exists(x => x.On && x.Name == busy)) busy = null;
            string sig = l == null ? "?" : l.State + "|" + busy + "|" + string.Join("|", l.All.Select(x => x.Name + "\t" + Bars(x.Signal) + x.On + x.Saved + x.Locked)); if (sig == shown) return; shown = sig; rows.Children.Clear(); var all = l == null || l.State != WifiList.Is.Ready ? new List<WifiNet>() : l.All; foreach (WifiNet n in all.Take(40)) rows.Children.Add(Row(n));
            scroll.Fit(Math.Min(40, all.Count) * RowH, most); Set(scroll, all.Count > 0); Set(none, all.Count == 0); string b = "", go = "";
            if (l == null) none.Text = "Looking for networks\u2026"; else if (l.State == WifiList.Is.NotAllowed) { none.Text = "Windows hides nearby networks while location is off. Your own connection keeps working."; b = "Location settings"; go = "ms-settings:privacy-location"; }
            else if (l.State == WifiList.Is.Off) { none.Text = "Wi-Fi is off"; b = "Turn on Wi-Fi"; go = "wifi-on"; } else if (l.State == WifiList.Is.Failed) { none.Text = "Windows did not give a list just now"; b = "Open Wi-Fi in Windows"; go = "ms-settings:network-wifi"; } else none.Text = "No networks in range";
            askText.Text = b; askGo = go; Set(ask, b != ""); if (l != null && l.State == WifiList.Is.NoCard) Set(wifi, false); Resized();
        }
        internal static int Bars(int signal) { return signal >= 66 ? 3 : signal >= 33 ? 2 : 1; }
        FrameworkElement Row(WifiNet n)
        {
            bool wait = busy == n.Name; Glyph g = new Glyph(Bars(n.Signal) == 3 ? "wifi" : "wifi" + Bars(n.Signal), 16) { Opacity = n.On ? 1 : 0.8 }; var pic = new Border { Width = 40, Child = g }; DockPanel.SetDock(pic, Edge.Left);
            var end = Ui.Row(); if (wait || n.On || n.Saved) end.Children.Add(Ui.T(wait ? "Connecting\u2026" : n.On ? "Connected" : "Saved", 12, Ui.Dim, false)); if (n.Locked) { var k = Ui.I("\uE72E", 11); k.Foreground = Ui.Dim; k.Margin = new Thickness(10, 0, 0, 0); end.Children.Add(k); } else end.Children.Add(new Border { Width = 21 }); end.Margin = new Thickness(8, 0, 10, 0); DockPanel.SetDock(end, Edge.Right);
            var d = new DockPanel(); d.Children.Add(pic); d.Children.Add(end); d.Children.Add(Ui.T(n.Name, 13, null, n.On)); var b = new Border { Height = RowH, CornerRadius = new CornerRadius(8), Child = d, ToolTip = n.On || wait ? null : n.Saved ? "Connect" : "Connect" }; Color a = Ui.Accent;
            if (n.On) b.Background = Ui.B(34, a.R, a.G, a.B); else AudioPanel.Hovering(b, 1, 24); b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; if (!n.On && busy == null) Pick(n); }; return b;
        }
    }

    public static class NetPanel
    {
        public static void Toggle(Bar b, int anchorX)
        {
            if (!Flyout.Toggle("net")) return; Flyout f = null; bool off = false; NetSnap now = NetInfo.Now; var v = new NetView(4.5 * 40); v.Resized = delegate { if (f != null) f.Refit(); }; v.Show(now); if (Wifi.Now != null) v.Show(Wifi.Now);
            v.Go = to => { if (to == "wifi-on") { Task.Run(() => { try { Blue.Switch(Windows.Devices.Radios.RadioKind.WiFi, true); } catch (Exception e) { Log.Write("wifi, on: " + e.Message); } }); return; } if (to == "") { SettingsHub.Open("network"); return; } f.Shut(); Apps.Open(to, null); }; f = new Flyout(b.M, "net", v.Body, NetView.W); if (App.Preview) { f.Drop(anchorX, b.Under, true); return; }
            var pulse = new NetPulse { Speed = (d, u) => v.Beat(d, u, true), Ping = v.Ping }; Action links = delegate { v.Show(NetInfo.Now); }; bool reading = false; int turn = 0; DateTime since = DateTime.MinValue;
            Action look = delegate   // the Wi-Fi list, every few seconds while the panel is open
            {
                if (off || reading || NetInfo.Now != null && !NetInfo.Now.HasWifi) return; reading = true; bool scan = turn++ % 4 == 0;
                Task.Run(() => { WifiList l; try { l = Wifi.Read(scan); } catch (DllNotFoundException) { l = new WifiList { State = WifiList.Is.NoCard }; } catch (Exception e) { Log.Write("wifi: " + e.Message); l = new WifiList { State = WifiList.Is.Failed }; } Wifi.Now = l; b.Dispatcher.BeginInvoke(new Action(delegate { reading = false; if (off) return; if (v.Waiting != null && (DateTime.Now - since).TotalSeconds > 14) v.Busy(null); v.Show(l); })); });
            };
            v.Pick = n =>
            {
                if (!n.Saved) { f.Shut(); WifiJoin.Want = n.Name; SettingsHub.Open("network", "Wi-Fi"); return; } since = DateTime.Now; v.Busy(n.Name);
                Task.Run(() => { bool ok = false; try { ok = Wifi.Connect(n); } catch (Exception e) { Log.Write("wifi: " + e.Message); } if (!ok) b.Dispatcher.BeginInvoke(new Action(delegate { if (!off) v.Busy(null); })); });
            };
            var every = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) }; every.Tick += delegate { b.Net(); look(); };
            Action end = delegate { if (off) return; off = true; NetInfo.Watched = false; every.Stop(); pulse.Stop(); NetInfo.Changed -= links; }; NetInfo.Changed += links; v.Body.Unloaded += delegate { end(); }; f.Closed += delegate { end(); };
            f.Drop(anchorX, b.Under, true); NetInfo.Watched = true; b.Net(); every.Start(); pulse.Start(b.Dispatcher); look();
        }
    }
}

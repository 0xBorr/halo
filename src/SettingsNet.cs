using System; using System.Collections.Generic; using System.Linq; using System.Net.NetworkInformation; using System.Threading; using System.Windows; using System.Windows.Controls; using System.Windows.Media; using System.Windows.Threading; using Input = System.Windows.Input; using Windows.Devices.Radios;
namespace Halo
{
    // The network page: the connection, a list of Wi-Fi networks that unfolds, and the addresses, folded away.
    static partial class SetPages
    {
        public static void Network(SetPage p)
        {
            var gate = new PrivacyGate(() => Privacy.Window(p)); p.OnLeave(gate.Close); var main = p.Card(); p.Wait(main, 2); WifiPick(p); bool open = false;
            Action load = () => p.Load(SetData.Nets, all =>
            {
                gate.Forget(); p.Forget(main); SetNet m = all.FirstOrDefault(x => x.Main); var dot = new System.Windows.Shapes.Ellipse { Width = 8, Height = 8, Fill = m != null ? SetPaint.Good : SetPaint.Danger, Margin = new Thickness(0, 1, 8, 0) }; var state = Ui.Row(dot, Ui.T(m != null ? "Connected" : "Not connected", 12.5, null, false));
                var o = new List<UIElement> { new SetLine(m == null || !m.Wifi ? "\uE839" : "\uE701", m == null ? "No connection" : m.Network != "" ? m.Network : m.Name, m == null ? "Check the cable or choose a Wi-Fi network" : (m.Wifi ? "Wi-Fi" : "Cable") + (m.Speed != "" ? ", " + m.Speed : "") + (m.Public ? ", public network" : ", private network"), state) { Key = "Connection" } };
                if (m != null)
                {
                    var f = new SetFold("\uE946", "Addresses", "IP address, router and DNS", Value("Adapter", m.Device, null), Guard(gate, "Show the addresses"), Secret(gate, "IPv4 address", m.Ip, null), Secret(gate, "IPv6 address", m.Ip6, null), Secret(gate, "Router", m.Gateway, null), Secret(gate, "DNS", m.Dns, null), Secret(gate, "Hardware address", m.Mac, null));
                    f.Open(open); f.Head.Tap += delegate { open = f.Opened; }; o.Add(f);
                }
                var others = all.Where(x => x != m).Take(8).Select(x => (UIElement)new SetLine(x.Wifi ? "\uE701" : "\uE839", x.Name, x.Device, Ui.T(x.Up ? "On" : "Not connected", 12, Ui.Dim, false)) { MinHeight = 46 }).ToArray(); if (others.Length > 0) o.Add(new SetFold("\uE968", "Other connections", others.Length == 1 ? "1 more on this PC" : others.Length + " more on this PC", others)); p.Fill(main, o);
            }); load(); if (App.Preview) return;
            NetworkAddressChangedEventHandler h = delegate { p.Dispatcher.BeginInvoke(new Action(delegate { if (!p.Dead) load(); })); }; NetworkChange.NetworkAddressChanged += h; p.OnLeave(() => NetworkChange.NetworkAddressChanged -= h);
        }

        internal static Func<WifiList> WifiRead = delegate { if (App.Preview) return new WifiList { State = WifiList.Is.NoCard }; try { return Wifi.Read(true); } catch (DllNotFoundException) { return new WifiList { State = WifiList.Is.NoCard }; } };
        internal static string Bars(int signal) { return signal >= 75 ? "Strong" : signal >= 45 ? "Good" : signal >= 20 ? "Weak" : "Very weak"; }
        // The switch for Wi-Fi, and below it the networks nearby.
        static void WifiPick(SetPage p)
        {
            var card = p.Card(); p.Wait(card, 1); bool busy = false, open = false; Action load = null; Action<WifiNet> join = null; string trying = null;
            join = n =>
            {
                if (busy) return; if (n.Saved) { busy = true; trying = n.Name; Work(p, delegate { Wifi.Connect(n); Thread.Sleep(3500); }, delegate { busy = false; trying = null; load(); }); load(); return; } if (WifiJoin.Lock(n) == null) { SetView.Launch("ms-settings:network-wifi"); return; }   // a company network with its own way in
                PasswordBox box = null; FrameworkElement more; if (n.Locked) { box = new PasswordBox { FontSize = 14, Foreground = Ui.White, CaretBrush = Ui.White, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(4, 6, 4, 7), MaxLength = 64 }; more = Ui.Col(SetPaint.Wrap("The password goes to Windows. Halo does not keep it.", 12.5, Ui.Dim, false), new Border { Child = box, Background = SetPaint.Well, CornerRadius = new CornerRadius(7), Margin = new Thickness(0, 12, 0, 0) }); } else more = SetPaint.Wrap("This network has no password. Others nearby may be able to see what you do on it.", 12.5, Ui.Dim, false);
                p.View.Ask("Connect to " + n.Name, more, "Connect", "Cancel", false, delegate { string key = box == null ? "" : box.Password, why = null; if (box != null) box.Clear(); busy = true; trying = n.Name; Work(p, delegate { why = "It did not work."; why = WifiJoin.Join(n, key); key = null; }, delegate { busy = false; trying = null; if (why != null) Says(p, "Not connected to " + n.Name, why); load(); }); }, null);
                if (box != null) { box.KeyDown += delegate(object s, Input.KeyEventArgs e) { if (e.Key == Input.Key.Enter) { e.Handled = true; p.View.Yes(); } }; box.Dispatcher.BeginInvoke(new Action(delegate { box.Focus(); }), DispatcherPriority.Input); }
            };
            load = delegate
            {
                p.Load(WifiRead, l =>
                {
                    p.Forget(card); string want = WifiJoin.Want; WifiJoin.Want = null; if (l.State == WifiList.Is.NoCard) { p.Fill(card, new UIElement[] { new SetLine("\uE701", "Wi-Fi", "This PC has no Wi-Fi", null) }); return; }
                    bool off = l.State == WifiList.Is.Off; WifiNet now = l.All.Find(x => x.On); var o = new List<UIElement> { p.Switch("\uE701", "Wi-Fi", off ? "Off" : trying != null ? "Connecting to " + trying + "\u2026" : now != null ? "Connected to " + now.Name : "On, not connected", () => !off, v => { bool ok = false; Work(p, delegate { ok = Blue.Switch(RadioKind.WiFi, v); Thread.Sleep(v ? 2500 : 600); }, delegate { if (!ok) Says(p, "Wi-Fi did not change", "Windows did not allow it."); load(); }); }) };
                    if (!off)
                    {
                        var rows = new List<UIElement>(); foreach (WifiNet n in l.All.Take(25)) { WifiNet me = n; string what = n.On ? "Connected" : n.Saved ? "Saved" : n.Locked ? "Needs a password" : "Open"; Action go = () => join(me); rows.Add(new SetLine("\uE701", n.Name, what + ", " + Bars(n.Signal).ToLowerInvariant(), n.On ? (FrameworkElement)SetPaint.Icon("\uE73E", 13, SetPaint.Accent) : SetTap.Button("Connect", go, 0)) { MinHeight = 46, Tap = n.On ? (Action)null : go }); }
                        if (rows.Count == 0) rows.Add(new SetLine("\uE946", l.State == WifiList.Is.NotAllowed ? "Windows hides the networks nearby" : "No network found", l.State == WifiList.Is.NotAllowed ? "It only shows them while location is on. Click here to switch it on" : "Look again in a moment", null) { Tap = l.State == WifiList.Is.NotAllowed ? () => p.View.Go("privacy", "Location") : (Action)null });
                        rows.Add(new SetLine("\uE72C", "Look again", null, null) { MinHeight = 42, Tap = () => { if (!busy) load(); } }); var f = new SetFold("\uE968", "Choose a network", l.All.Count == 1 ? "1 network nearby" : l.All.Count + " networks nearby", rows.ToArray()); f.Open(open || want != null); f.Head.Tap += delegate { open = f.Opened; }; o.Add(f);
                    }
                    p.Fill(card, o); WifiNet w = want == null ? null : l.All.Find(x => x.Name == want); if (w != null) join(w);
                });
            }; load();
        }

        // Sharing, and the smaller things.
        internal static void NetMore(SetPage p)
        {
            p.Section("Sharing"); var share = p.Card(); p.Wait(share, 1); var gate = new PrivacyGate(() => Privacy.Window(p)); p.OnLeave(gate.Close); Action spot = null; spot = delegate
            {
                p.Load(Hotspot.Read, h =>
                {
                    gate.Forget(); p.Forget(share); if (!h.Can) { p.Fill(share, new UIElement[] { new SetLine("\uE88A", "Mobile hotspot", h.Why, null) }); return; }
                    p.Fill(share, new UIElement[] { p.Switch("\uE88A", "Mobile hotspot", h.On ? h.Guests == 1 ? "1 device uses it" : h.Guests + " devices use it" : "Share this connection with your phone or laptop", () => h.On, v => { string why = null; Work(p, delegate { why = "It did not work."; why = Hotspot.Set(v); }, delegate { if (why != null) Says(p, "The hotspot did not change", why); spot(); }); }),
                        new SetFold("\uE8D7", "Name and password", "What your phone asks for", Value("Hotspot name", h.Name, null), Hidden(gate, "Hotspot password", h.Key, null)) });
                });
            }; spot();
            p.Section("At work or school"); Proxy(p);
        }
    }
}

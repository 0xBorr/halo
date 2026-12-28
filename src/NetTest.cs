using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Halo
{
    // Pictures and checks for the network panel and the hidden values. Only used by --preview; every name and address here is made up.
    static class NetTest
    {
        class FakeCheck : IPrivacyCheck { public Action<bool> Done; public int Times; public void Ask(IntPtr h, Action<bool> done) { Times++; Done = done; } }

        // ---- pictures
        static NetSnap Wired() { return new NetSnap { HasWifi = false, Main = new NetLink { Id = "a", Name = "Ethernet", Device = "2.5 Gigabit network adapter", Network = "Home network", Up = true, Speed = 2500000000 }, Others = new List<NetLink> { new NetLink { Id = "b", Name = "Example VPN", Device = "Example VPN Tunnel", Vpn = true, Up = true }, new NetLink { Id = "c", Name = "Virtual switch", Device = "Virtual adapter", Up = true, Speed = 10000000000 } } }; }
        static NetSnap Air() { return new NetSnap { HasWifi = true, Main = new NetLink { Id = "w", Name = "Wi-Fi", Device = "Wireless network adapter", Network = "Maple House", Up = true, Wifi = true, Speed = 866000000 } }; }
        static WifiList Nets() { Func<string, int, bool, bool, bool, WifiNet> n = (s, q, l, k, o) => new WifiNet { Name = s, Signal = q, Locked = l, Saved = k, On = o }; return new WifiList { All = Halo.Wifi.Tidy(new[] { n("Maple House", 88, true, true, true), n("Maple House", 40, true, true, false), n("Maple Garden", 55, true, true, false), n("Corner Cafe Guest", 61, false, false, false), n("Birch 5G", 72, true, false, false), n("A network with a really very long name", 28, true, false, false), n("Lantern", 20, true, false, false) }) }; }
        static void Draw(Bar b, string file, NetSnap s, WifiList w, Action<NetView> more)
        {
            var v = new NetView(4.5 * 40); v.Show(s); if (w != null) v.Show(w); var r = new Random(7); double d = 0, u = 0;
            for (int i = 0; i < 70; i++) { double goal = i > 26 && i < 46 ? 34e6 : i > 54 ? 9e6 : 0.4e6; d += (goal - d) * 0.35 + (r.NextDouble() - 0.5) * goal * 0.25; u += ((i > 40 && i < 60 ? 7e6 : 0.6e6) - u) * 0.4 + (r.NextDouble() - 0.5) * 6e5; v.Beat(Math.Max(0, d), Math.Max(0, u), false); }
            v.Ping(1, 12); if (more != null) more(v); new Flyout(b.M, file, v.Body, NetView.W).Drop(1600, b.Under, true);
        }
        static void With(string accent, Action a) { string was = Config.Now.Accent; Config.Now.Accent = accent; try { a(); } finally { Config.Now.Accent = was; } }
        public static void Pictures(Bar b)
        {
            With("#8AB4FF", () => { Draw(b, "net", Wired(), null, null); Draw(b, "net-offline", new NetSnap(), null, null); Draw(b, "net-first", null, null, null); });
            With("#FFB28C", () => Draw(b, "net-peach", Wired(), null, v => v.Ping(-1, 8)));
        }
        public static void Wifi(Bar b)
        {
            With("#8AB4FF", () => { Draw(b, "net-wifi", Air(), Nets(), null); Draw(b, "net-wifi-busy", Air(), Nets(), v => v.Busy("Maple Garden")); Draw(b, "net-wifi-denied", Air(), new WifiList { State = WifiList.Is.NotAllowed }, null); Draw(b, "net-wifi-off", new NetSnap { HasWifi = true }, new WifiList { State = WifiList.Is.Off }, null); });
        }

        // ---- checks
        static int good, bad; static StringBuilder o; static void Is(string what, bool ok) { if (ok) good++; else { bad++; o.AppendLine("FAIL " + what); } }
        static readonly string[] secrets = { "192.0.2.24", "2001:db8::24", "192.0.2.1", "192.0.2.2", "00:00:5E:00:53:01", "HALO-PC" };
        // Everything a screen reader, a tooltip or another program could read from this element and all below it.
        static void Gather(object x, List<string> l, HashSet<object> seen)
        {
            if (x == null) return; if (x is string || x.GetType().IsPrimitive) { l.Add(x.ToString()); return; } var d = x as DependencyObject; if (d == null || !seen.Add(d)) return;
            var t = d as TextBlock; if (t != null) l.Add(t.Text); var run = d as System.Windows.Documents.Run; if (run != null) l.Add(run.Text); var box = d as TextBox; if (box != null) l.Add(box.Text); var line = d as SetLine; if (line != null) l.Add(line.Key ?? "");
            l.Add(AutomationProperties.GetName(d) ?? ""); l.Add(AutomationProperties.GetHelpText(d) ?? ""); l.Add(AutomationProperties.GetItemStatus(d) ?? ""); l.Add(AutomationProperties.GetAutomationId(d) ?? "");
            var u = d as UIElement; if (u != null) { AutomationPeer p = UIElementAutomationPeer.CreatePeerForElement(u); if (p != null) { l.Add(p.GetName()); l.Add(p.GetHelpText()); } }
            var f = d as FrameworkElement; if (f != null) { Gather(f.ToolTip, l, seen); Gather(f.Tag, l, seen); Gather(f.DataContext, l, seen); l.Add(f.Name); if (f.ContextMenu != null) Gather(f.ContextMenu, l, seen); }
            var c = d as ContentControl; if (c != null) Gather(c.Content, l, seen); foreach (object k in LogicalTreeHelper.GetChildren(d)) Gather(k, l, seen); if (d is Visual) for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++) Gather(VisualTreeHelper.GetChild(d, i), l, seen);
        }
        static List<string> All(DependencyObject r) { var l = new List<string>(); Gather(r, l, new HashSet<object>()); return l; }
        static int Leaks(DependencyObject r) { return All(r).Count(s => secrets.Any(x => (s ?? "").IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0)); }
        static SetTap Eye(DependencyObject d) { var t = d as SetTap; if (t != null) { string n = AutomationProperties.GetName(t); if (n.StartsWith("Show.") || n == "Hide" || n.StartsWith("Waiting")) return t; } for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++) { t = Eye(VisualTreeHelper.GetChild(d, i)); if (t != null) return t; } return null; }
        static byte[] Raw(int count, params WifiNet[] n)
        {
            var b = new byte[8 + n.Length * 628]; BitConverter.GetBytes(count).CopyTo(b, 0); for (int i = 0; i < n.Length; i++)
            { int at = 8 + i * 628; Encoding.Unicode.GetBytes(n[i].Profile).CopyTo(b, at); var s = Encoding.UTF8.GetBytes(n[i].Name); BitConverter.GetBytes(s.Length).CopyTo(b, at + 512); s.CopyTo(b, at + 516); BitConverter.GetBytes(1).CopyTo(b, at + 548); BitConverter.GetBytes(n[i].Signal).CopyTo(b, at + 604); BitConverter.GetBytes(n[i].Locked ? 1 : 0).CopyTo(b, at + 608); BitConverter.GetBytes((n[i].On ? 1 : 0) | (n[i].Saved ? 2 : 0)).CopyTo(b, at + 620); } return b;
        }
        static void Pump(int ms) { var f = new DispatcherFrame(); var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += delegate { t.Stop(); f.Continue = false; }; t.Start(); Dispatcher.PushFrame(f); }

        public static void Check(string file)
        {
            good = bad = 0; o = new StringBuilder(); var check = Privacy.Check; var clock = Privacy.Clock; var locked = Privacy.IsLocked; long now = 1000000; bool isLocked = false; var fake = new FakeCheck();
            try
            {
                Is("the real check refuses in a preview", RealRefuses());
                Privacy.Check = fake; Privacy.Clock = () => now; Privacy.IsLocked = () => isLocked;
                // the gate by itself
                var g = new PrivacyGate(() => new IntPtr(1)); int draws = 0; g.Watch(() => draws++); g.Toggle(); Is("asks, shows nothing yet", g.Asking && !g.Shown && fake.Times == 1); g.Toggle(); Is("asks only once at a time", fake.Times == 1); fake.Done(false); Is("cancel stays hidden", !g.Shown && !g.Asking && g.Refused); fake.Done(true); Is("a second answer does not count", !g.Shown);
                g.Toggle(); fake.Done(true); Is("yes shows", g.Shown && g.Left == 60); now += 59900; g.Step(); Is("still there after 59.9 s", g.Shown && g.Left == 1); now += 100; g.Step(); Is("gone after 60 s", !g.Shown); g.Toggle(); fake.Done(true); g.Toggle(); Is("the eye hides without asking", !g.Shown && fake.Times == 3);
                g.Toggle(); fake.Done(true); Privacy.SayLocked(); Is("locking hides", !g.Shown); g.Toggle(); Action<bool> late = fake.Done; Privacy.SayLocked(); late(true); Is("a yes from before the lock is too late", !g.Shown && !g.Asking); g.Toggle(); isLocked = true; fake.Done(true); Is("a yes while locked is no", !g.Shown); isLocked = false; g.Toggle(); fake.Done(true); isLocked = true; g.Step(); Is("sees the lock by itself too", !g.Shown); isLocked = false;
                g.Toggle(); late = fake.Done; now += PrivacyGate.Patience * 1000L; g.Step(); late(true); Is("no answer in time is a no", !g.Shown && !g.Asking); g.Toggle(); late = fake.Done; g.Close(); late(true); Is("a yes after the page closed", !g.Shown); g.Toggle(); Is("closed stays closed", !g.Asking); int threw = fake.Times; Privacy.Check = new Broken(); var g2 = new PrivacyGate(() => IntPtr.Zero); g2.Toggle(); Is("an error is a no", !g2.Shown && !g2.Asking && g2.Refused); Privacy.Check = fake;

                // the settings pages
                foreach (string id in new[] { "network", "system" })
                {
                    string page = id; int want = page == "network" ? 5 : 1; SettingsTest.Shoot(1060, 800, page == "network" ? "net-private" : "net-private-pc", v =>
                    {
                        v.Go(page, page == "network" ? "IPv4 address" : null); v.UpdateLayout(); Is(page + ": hidden at first", Leaks(v) == 0); var texts = All(v); Is(page + ": dots, always eight", texts.Contains(Privacy.Dots) && !texts.Any(s => s != null && s.StartsWith("\u2022") && s != Privacy.Dots)); SetTap eye = Eye(v); Is(page + ": has an eye", eye != null); if (eye == null) return;
                        eye.Go(); v.UpdateLayout(); Is(page + ": hidden while Windows asks", Leaks(v) == 0); fake.Done(false); v.UpdateLayout(); Is(page + ": hidden after cancel", Leaks(v) == 0);
                        eye.Go(); fake.Done(true); v.UpdateLayout(); int seen = secrets.Count(x => All(v).Any(s => s.Contains(x))); Is(page + ": shown after a yes (" + seen + ")", seen >= want); now += 60000; Pump(400); v.UpdateLayout(); Is(page + ": hidden after a minute, by its own timer", Leaks(v) == 0);
                        eye.Go(); fake.Done(true); Privacy.SayLocked(); v.UpdateLayout(); Is(page + ": hidden after locking", Leaks(v) == 0); eye.Go(); fake.Done(true); v.Go("halo", null); v.Go(page, page == "network" ? "IPv4 address" : null); v.UpdateLayout(); Is(page + ": hidden when you come back", Leaks(v) == 0); eye = Eye(v); eye.Go(); fake.Done(true); v.Again(); v.UpdateLayout(); Is(page + ": hidden after a fresh page", Leaks(v) == 0);
                        foreach (string s in secrets.Concat(new[] { "ip address", "mac" })) { v.Type(s); v.UpdateLayout(); Is(page + ": search for a value", !SetView.Hits(s).Any(h => secrets.Any(x => h.Row.Contains(x) || h.Hint.Contains(x))) && All(v).Count(t => secrets.Any(x => t != null && t.Contains(x))) <= All(v).Count(t => t != null && t.Contains(s))); } v.Type("");
                        v.Go(page, page == "network" ? "IPv4 address" : null); v.UpdateLayout(); eye = Eye(v); eye.Go(); fake.Done(true); v.UpdateLayout();   // the picture shows the open state
                    }, "#8AB4FF");
                }
                // the task manager
                var tv = new TaskView { Windows = () => new HashSet<int>() }; tv.Go("performance"); var hold = new Border { Child = tv }; Action lay = delegate { hold.Measure(new Size(960, 1500)); hold.Arrange(new Rect(0, 0, 960, 1500)); hold.UpdateLayout(); }; lay(); Action take = delegate { tv.Take(new TaskSnap { Net = "Ethernet", Address = "192.0.2.24", MemTotal = 100, MemUsed = 50, Link = 1000000000 }); lay(); }; take(); Is("tasks: hidden", Leaks(tv) == 0 && All(tv).Contains(Privacy.Dots)); SetTap te = Eye(tv); Is("tasks: has an eye", te != null);
                if (te != null) { te.Go(); take(); Is("tasks: hidden while asking", Leaks(tv) == 0); fake.Done(true); take(); Is("tasks: shown", Leaks(tv) > 0); tv.Go("processes"); tv.Go("performance"); take(); Is("tasks: hidden after another page", Leaks(tv) == 0); te.Go(); fake.Done(true); tv.Stop(); lay(); Is("tasks: hidden when closed", Leaks(tv) == 0); }

                // Windows' part, as far as it goes without asking anything
                Is("Windows Hello for a window", WindowsCheck.Factory() is WindowsCheck.IUserConsentVerifierInterop); Is("id of the answer", typeof(Windows.Foundation.IAsyncOperation<Windows.Security.Credentials.UI.UserConsentVerificationResult>).GUID == new Guid("fd596ffd-2318-558f-9dbe-d21df43764a5")); Is("password packet", Packet());

                // speed
                double d, u; var m = new NetMeter(); m.Add("a", 1000, 500, 0, out d, out u); Is("first sample is nothing", d == 0 && u == 0); m.Add("a", 3000, 1000, 0.5, out d, out u); Is("bytes over seconds", d == 4000 && u == 1000); m.Add("a", 10, 10, 1, out d, out u); Is("counter starts again", d == 0 && u == 0); m.Add("a", 1010, 10, 2, out d, out u); Is("and goes on", d == 1000 && u == 0); m.Add("b", 9000000, 9000000, 3, out d, out u); Is("another adapter", d == 0 && u == 0); m.Add("b", 9100000, 9000000, 3, out d, out u); Is("no time passed", d == 0 && u == 0); m.Add("b", 9001000, 9000000, 4, out d, out u); Is("nothing lost", d == 1000);
                Is("rates", NetInfo.Rate(0) == "0 KB/s" && NetInfo.Rate(-5) == "0 KB/s" && NetInfo.Rate(500 * 1024) == "500 KB/s" && NetInfo.Rate(1024 * 1024) == "1.0 MB/s" && NetInfo.Rate(12.34 * 1048576) == "12.3 MB/s" && NetInfo.Rate(280 * 1048576.0) == "280 MB/s"); Is("links", NetInfo.Link(2500000000) == "2.5 Gbps" && NetInfo.Link(866000000) == "866 Mbps" && NetInfo.Link(-1) == "" && NetInfo.Link(long.MaxValue) == ""); Is("answers", NetInfo.Ms(0) == "< 1 ms" && NetInfo.Ms(12) == "12 ms" && NetInfo.Ms(-1) == "No answer" && NetInfo.Ms(-2) == "\u2026");
                var gw = System.Net.IPAddress.Parse("192.0.2.1"); var e1 = new NetLink { Id = "e", Index = 1, Gateway = gw }; var w1 = new NetLink { Id = "w", Index = 2, Wifi = true, Gateway = gw }; var v1 = new NetLink { Id = "v", Index = 3, Vpn = true, Gateway = gw }; var x1 = new NetLink { Id = "x", Index = 4 }; Func<int, NetLink[], string> pick = (n, l) => { var r = NetInfo.Pick(l.ToList(), n); return r == null ? "" : r.Id; }; Is("main one", pick(2, new[] { e1, w1 }) == "w" && pick(3, new[] { v1, w1, e1 }) == "e" && pick(-1, new[] { x1 }) == "" && pick(3, new[] { v1 }) == "v" && pick(9, new NetLink[0]) == ""); Is("vpn", NetInfo.IsVpn("WireGuard Tunnel", "x", 53) && NetInfo.IsVpn("TAP-Windows Adapter V9", "x", 6) && !NetInfo.IsVpn("Example Gigabit Ethernet", "Ethernet", 6));

                // Wi-Fi lists
                Func<byte[], List<WifiNet>> parse = b => Halo.Wifi.Parse(b, Guid.Empty); Is("empty lists", parse(null).Count == 0 && parse(new byte[0]).Count == 0 && parse(Raw(0)).Count == 0 && parse(Raw(5)).Count == 0 && parse(Raw(-1)).Count == 0); var a = new WifiNet { Name = "Caf\u00E9 North", Profile = "Caf\u00E9 North", Signal = 71, Locked = true, Saved = true, On = true }; var h1 = new WifiNet { Name = "", Signal = 90 }; var c1 = new WifiNet { Name = "Birch", Signal = 300 };
                var got = parse(Raw(3, a, h1, c1)); Is("two of three have a name", got.Count == 2 && got[0].Name == "Caf\u00E9 North" && got[0].Profile == got[0].Name && got[0].Signal == 71 && got[0].Locked && got[0].Saved && got[0].On && got[1].Signal == 100 && !got[1].Locked && !got[1].Saved && !got[1].On); Is("cut off", parse(Raw(3, a, h1, c1).Take(700).ToArray()).Count == 1); var tidy = Nets().All; Is("tidy", tidy.Count == 6 && tidy[0].On && tidy[0].Signal == 88 && tidy[1].Name == "Maple Garden" && tidy[2].Name == "Birch 5G"); Is("saved needs a profile", !parse(Raw(1, new WifiNet { Name = "x", Saved = true }))[0].Saved);
                Is("errors", Halo.Wifi.Meaning(5) == WifiList.Is.NotAllowed && Halo.Wifi.Meaning(1062) == WifiList.Is.NoCard && Halo.Wifi.Meaning(unchecked((int)0x80342002)) == WifiList.Is.Off && Halo.Wifi.Meaning(87) == WifiList.Is.Failed); Is("no connecting in a preview", !Halo.Wifi.Connect(a));
                foreach (WifiList w in new[] { null, new WifiList(), new WifiList { State = WifiList.Is.NoCard }, new WifiList { State = WifiList.Is.Failed }, Nets() }) foreach (NetSnap s in new[] { null, new NetSnap(), Air(), Wired() }) { var v = new NetView(180); v.Show(s); v.Show(w); v.Show(s); v.Beat(0, 0, false); v.Body.Measure(new Size(324, 2000)); } Is("every state draws", true);

                // the real PC, only counted and timed
                var sw = System.Diagnostics.Stopwatch.StartNew(); NetSnap real = NetInfo.Read(); long first = sw.ElapsedMilliseconds; sw.Restart(); real = NetInfo.Read(); o.AppendLine("info  reading: first " + first + " ms, then " + sw.ElapsedMilliseconds + " ms; connected " + (real.Main != null) + ", others " + real.Others.Count + ", wifi card " + real.HasWifi + ", wlan cards " + Halo.Wifi.Count()); Is("wifi card agrees", real.HasWifi == Halo.Wifi.Count() > 0);
                sw.Restart(); var fast = new NetView(180); fast.Show(real); fast.Body.Measure(new Size(324, 2000)); fast.Body.Arrange(new Rect(0, 0, 324, fast.Body.DesiredSize.Height)); o.AppendLine("info  building the panel: " + sw.ElapsedMilliseconds + " ms");
                int beats = 0, pings = 0; int near = -2, far = -2; var pulse = new NetPulse { Speed = (p, q) => beats++, Ping = (p, q) => { pings++; near = p; far = q; } }; pulse.Start(Dispatcher.CurrentDispatcher); Pump(3300); pulse.Stop(); int had = beats, hadP = pings; Pump(1300); Is("samples while open (" + had + ", " + hadP + ")", had >= 5 && had <= 8 && hadP >= 1); Is("none after closing", beats == had && pings == hadP); o.AppendLine("info  answers: router " + (near >= 0) + ", internet " + (far >= 0));
            }
            catch (Exception e) { bad++; o.AppendLine("CRASH " + e); }
            finally { Privacy.Check = check; Privacy.Clock = clock; Privacy.IsLocked = locked; }
            File.WriteAllText(file, good + " passed, " + bad + " failed\r\n" + o);
        }
        class Broken : IPrivacyCheck { public void Ask(IntPtr h, Action<bool> done) { throw new InvalidOperationException("made up"); } }
        static bool RealRefuses() { bool? said = null; new WindowsCheck().Ask(new IntPtr(1), x => said = x); return said == false; }
        // A made-up password through the same packet Windows' dialog returns.
        static bool Packet()
        {
            int n = 0; WindowsCheck.Password.Pack(4, "PC\\someone", "made up 123", IntPtr.Zero, ref n); IntPtr b = Marshal.AllocHGlobal(n); try { if (!WindowsCheck.Password.Pack(4, "PC\\someone", "made up 123", b, ref n)) return false; string s = ""; int r = WindowsCheck.Password.Open(b, (uint)n, p => { s = Marshal.PtrToStringUni(p); return 0; }); return r == 0 && s == "made up 123"; } finally { Marshal.FreeHGlobal(b); }
        }
    }
}

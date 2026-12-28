using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Net; using System.Net.NetworkInformation; using System.Runtime.InteropServices; using System.Text.RegularExpressions; using System.Web.Script.Serialization; using System.Windows; using System.Windows.Controls; using Microsoft.Win32; using Family = System.Net.Sockets.AddressFamily; using Proc = System.Diagnostics.Process; using ProcInfo = System.Diagnostics.ProcessStartInfo; using Jobs = System.Threading.Tasks.Task; using NotStarted = System.ComponentModel.Win32Exception;
namespace Halo
{
    // The last pages that still opened Windows: graphics per app, VPN, cable and DNS, resetting the network, typing help, optional features, repair, contrast and colour filters.
    static class MoreWork
    {
        // ---- what the administrator helper may do (PageAdmin). Everything is checked here once more.
        internal static bool GoodIp(string s) { IPAddress a; return s != null && Regex.IsMatch(s, @"\A\d{1,3}(\.\d{1,3}){3}\z") && IPAddress.TryParse(s, out a); }
        static string Index(Dictionary<string, object> d) { string i = PageAdmin.Text(d, "index"); if (!Regex.IsMatch(i, @"\A\d{1,6}\z")) throw new AdminNo("That connection is not known."); return i; }
        static void Net(string args) { string said; int r = PageAdmin.Tool("netsh.exe", args, 20000, null, out said); if (r != 0) { Log.Write("netsh: " + r + " " + said.Trim()); throw new AdminNo("Windows did not accept these numbers."); } }
        public static Dictionary<string, object> AdminDns(Dictionary<string, object> d)
        {
            string i = Index(d); var l = PageAdmin.Texts(d, "dns"); if (l.Count > 2 || l.Any(x => !GoodIp(x))) throw new AdminNo("Type addresses like 1.1.1.1."); if (l.Count == 0) Net("interface ipv4 set dnsservers name=" + i + " source=dhcp"); else { Net("interface ipv4 set dnsservers name=" + i + " source=static address=" + l[0] + " validate=no"); if (l.Count > 1) Net("interface ipv4 add dnsservers name=" + i + " address=" + l[1] + " index=2 validate=no"); }
            string no; PageAdmin.Tool("ipconfig.exe", "/flushdns", 10000, null, out no); return null;
        }
        public static Dictionary<string, object> AdminIp(Dictionary<string, object> d)
        {
            string i = Index(d), ip = PageAdmin.Text(d, "ip"), mask = PageAdmin.Text(d, "mask"), gate = PageAdmin.Text(d, "gate"); if (ip == "") { Net("interface ipv4 set address name=" + i + " source=dhcp"); return null; }
            if (!GoodIp(ip) || !GoodMask(mask) || gate != "" && !GoodIp(gate)) throw new AdminNo("One of the addresses is not right."); Net("interface ipv4 set address name=" + i + " source=static address=" + ip + " mask=" + mask + (gate == "" ? "" : " gateway=" + gate)); return null;
        }
        internal static bool GoodMask(string s) { if (!GoodIp(s)) return false; byte[] b = IPAddress.Parse(s).GetAddressBytes(); uint v = (uint)(b[0] << 24 | b[1] << 16 | b[2] << 8 | b[3]), n = ~v; return v != 0 && (n & n + 1) == 0; }
        public static Dictionary<string, object> AdminReset() { string a; int bad = 0; foreach (string s in new[] { "winsock reset", "interface ip reset", "interface ipv6 reset" }) if (PageAdmin.Tool("netsh.exe", s, 30000, null, out a) != 0) bad++; PageAdmin.Tool("ipconfig.exe", "/flushdns", 10000, null, out a); if (bad == 3) throw new AdminNo("Windows did not accept this."); return null; }
        internal static readonly string[] Features = { "Microsoft-Hyper-V-All", "Hyper-V", "Run other computers inside this one", "VirtualMachinePlatform", "Virtual Machine Platform", "Needed by Linux and Android on Windows", "Microsoft-Windows-Subsystem-Linux", "Windows Subsystem for Linux", "Linux programs in the terminal", "Containers-DisposableClientVM", "Windows Sandbox", "A throw-away Windows for trying things", "NetFx3", ".NET Framework 3.5", "For older programs and games", "Printing-PrintToPDFServices-Features", "Print to PDF", "Save as PDF from every program", "Printing-XPSServices-Features", "XPS document writer", "An old format, hardly used", "WindowsMediaPlayer", "Windows Media Player (old)", "The classic player", "WorkFolders-Client", "Work Folders", "Files of a company", "TelnetClient", "Telnet", "Old, for technicians", "SMB1Protocol", "Old file sharing (SMB 1)", "Unsafe. Only for very old network drives", "DirectPlay", "DirectPlay", "For games from before 2008" };
        public static Dictionary<string, object> AdminFeature(Dictionary<string, object> d)
        {
            string n = PageAdmin.Text(d, "name"); bool on = PageAdmin.Yes(d, "on"); if (Array.IndexOf(Features, n) % 3 != 0) throw new AdminNo("Halo does not change this one."); string said; int r = PageAdmin.Tool("Dism.exe", "/Online /" + (on ? "Enable" : "Disable") + "-Feature /FeatureName:" + n + (on ? " /All" : "") + " /NoRestart /Quiet", 900000, null, out said);
            if (r != 0 && r != 3010) { Log.Write("feature " + n + ": " + r); throw new AdminNo("Windows did not accept this (" + r + ")."); } return new Dictionary<string, object> { { "restart", r == 3010 } };
        }

        // ---- VPN, through the module that Windows has for it. What is typed travels as environment variables, never as a part of the command.
        internal static List<Dictionary<string, object>> Vpns() { string s; PageAdmin.Script("ConvertTo-Json -Compress -InputObject @(Get-VpnConnection -ErrorAction SilentlyContinue | Select-Object Name,ServerAddress,@{n='Up';e={$_.ConnectionStatus -eq 'Connected'}})", null, 25000, out s); int i = s.IndexOf('['); if (i < 0) return new List<Dictionary<string, object>>(); return new JavaScriptSerializer().Deserialize<List<Dictionary<string, object>>>(s.Substring(i, s.LastIndexOf(']') - i + 1)) ?? new List<Dictionary<string, object>>(); }
        internal static string BadVpn(string name, string server) { name = (name ?? "").Trim(); server = (server ?? "").Trim(); return name == "" || name.Length > 60 || name.IndexOfAny("\"'%\\/;|<>&`$".ToCharArray()) >= 0 ? "Give it a short name, with letters and numbers." : !Regex.IsMatch(server, @"\A[A-Za-z0-9.\-]{3,250}\z") ? "The server looks like vpn.example.com." : null; }
        internal static string VpnDo(string script, string name, string server, string kind) { string s; int r = PageAdmin.Script("$ErrorActionPreference='Stop'; " + script, new Dictionary<string, string> { { "HALO_NAME", name ?? "" }, { "HALO_SERVER", server ?? "" }, { "HALO_KIND", kind ?? "" } }, 30000, out s); if (r == 0) return null; Log.Write("vpn: " + s.Trim()); return "Windows did not accept this."; }
        internal static string Dial(string name, bool up)
        {
            if (BadVpn(name, "abc") != null) return "Open this one from Windows: its name has unusual signs."; string s; int r = PageAdmin.Tool("rasdial.exe", "\"" + name + "\"" + (up ? "" : " /disconnect"), 45000, null, out s); if (r == 0) return null; if (!up) return "It did not disconnect.";
            Proc.Start(new ProcInfo(Path.Combine(Environment.SystemDirectory, "rasphone.exe"), "-d \"" + name + "\"") { UseShellExecute = false }); return "It needs your name and password. Windows asks for them now and remembers them.";
        }
        public static void Checks(Dictionary<string, Action> all)
        {
            all["more-check"] = delegate
            {
                var o = new System.Text.StringBuilder(); int bad = 0; Action<string, bool> ok = (n, r) => { if (!r) bad++; o.AppendLine((r ? "ok    " : "FAIL  ") + n); };
                ok("addresses", GoodIp("1.1.1.1") && !GoodIp("1.1.1") && !GoodIp("1.1.1.1 & calc") && !GoodIp("300.1.1.1")); ok("masks", GoodMask("255.255.255.0") && GoodMask("255.255.254.0") && !GoodMask("255.0.255.0") && !GoodMask("0.0.0.0"));
                ok("vpn names", BadVpn("Work", "vpn.example.com") == null && BadVpn("a\"b", "vpn.example.com") != null && BadVpn("Work", "x;y") != null && BadVpn("", "vpn.example.com") != null); ok("features in threes", Features.Length % 3 == 0); ok("helper", new[] { "net-dns", "net-ip", "net-reset", "feature" }.All(PageAdmin.Has));
                ok("graphics choice", SetPages.Gpu("GpuPreference=2;") == 2 && SetPages.Gpu("SwapEffectUpgradeEnable=1;GpuPreference=1;") == 1 && SetPages.Gpu("") == 0 && SetPages.GpuPut("A=1;GpuPreference=1;", 2) == "A=1;GpuPreference=2;" && SetPages.GpuPut("GpuPreference=1;", 0) == "GpuPreference=0;");
                o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); File.WriteAllText(Path.Combine(App.outDir, "more-check.txt"), o.ToString());
            };
        }
    }

    static partial class SetPages
    {
        static void Admin(SetPage p, SetLine l, string verb, Dictionary<string, object> d, int ms, Action<AdminReply> done) { AdminReply r = null; l.Say("Windows asks for permission\u2026"); Work(p, delegate { r = PageAdmin.Ask(verb, d, ms); }, delegate { done(r ?? new AdminReply { Say = "That did not work." }); }); }

        // ---- graphics per app
        const string gpu = @"Software\Microsoft\DirectX\UserGpuPreferences";
        internal static int Gpu(string s) { Match m = Regex.Match(s ?? "", @"GpuPreference=(\d)"); return m.Success ? Math.Min(2, m.Groups[1].Value[0] - '0') : 0; }
        internal static string GpuPut(string s, int v) { s = s ?? ""; return Regex.IsMatch(s, @"GpuPreference=\d+;?") ? Regex.Replace(s, @"GpuPreference=\d+;?", "GpuPreference=" + v + ";") : s + (s == "" || s.EndsWith(";") ? "" : ";") + "GpuPreference=" + v + ";"; }
        public static void GraphicsPage(SetPage p)
        {
            const string all = "DirectXUserGlobalSettings"; Func<string, string> read = n => { if (App.Preview) return ""; using (var k = Registry.CurrentUser.OpenSubKey(gpu)) return k == null ? "" : k.GetValue(n) as string ?? ""; }; Action<string, string> write = (n, v) => { if (App.Preview) return; using (var k = Registry.CurrentUser.CreateSubKey(gpu)) if (v == null) k.DeleteValue(n, false); else k.SetValue(n, v); };
            Func<string, bool> on = w => Regex.IsMatch(read(all), w + "=1"); Action<string, bool> put = (w, v) => { string s = read(all); s = Regex.IsMatch(s, w + @"=\d;?") ? Regex.Replace(s, w + @"=\d;?", w + "=" + (v ? 1 : 0) + ";") : s + w + "=" + (v ? 1 : 0) + ";"; write(all, s); };
            p.Section("For everything"); p.Card(p.Switch("\uE7F4", "Variable refresh rate", "Smoother full screen games on screens that can do it", () => on("VRROptimizeEnable"), v => put("VRROptimizeEnable", v)), p.Switch("\uE7FC", "Better windowed games", "Less delay for games in a window", () => on("SwapEffectUpgradeEnable"), v => put("SwapEffectUpgradeEnable", v)));
            p.Section("Per app"); var card = p.Card(); Action draw = null; draw = delegate
            {
                p.Forget(card); var rows = new List<UIElement>(); var names = new List<string>(); if (!App.Preview) using (var k = Registry.CurrentUser.OpenSubKey(gpu)) if (k != null) names.AddRange(k.GetValueNames().Where(n => n != all && n != "")); foreach (string x in names.OrderBy(n => Path.GetFileName(n))) { string n = x; string s = read(n); rows.Add(new SetLine("\uE950", Path.GetFileNameWithoutExtension(n), n, new SetDrop(new[] { "Windows chooses", "Saves energy", "Fastest graphics card", "Take it off the list" }, Gpu(s), i => { if (i == 3) { write(n, null); draw(); } else write(n, GpuPut(s, i)); }))); }
                rows.Add(new SetLine("\uE710", "Add an app", "It counts from the next time you start that app", SetTap.Button("Choose\u2026", delegate { if (App.Preview) return; var d = new OpenFileDialog { Title = "Which app?", Filter = "Programs|*.exe" }; if (d.ShowDialog() == true) { write(d.FileName, GpuPut(read(d.FileName), 2)); draw(); } }, 1))); p.Fill(card, rows);
            }; draw();
        }

        // ---- VPN
        public static void VpnPage(SetPage p)
        {
            var card = p.Card(); p.Wait(card, 2); Action load = null; load = delegate
            {
                p.Load(() => App.Preview ? new List<Dictionary<string, object>>() : MoreWork.Vpns(), l =>
                {
                    p.Forget(card); var rows = new List<UIElement>(); foreach (var x in l)
                    {
                        string n = PageAdmin.Text(x, "Name"); bool up = PageAdmin.Yes(x, "Up"); SetLine line = null; var go = SetTap.Button(up ? "Disconnect" : "Connect", delegate { string why = null; line.Say(up ? "Disconnecting\u2026" : "Connecting\u2026"); Work(p, delegate { why = MoreWork.Dial(n, !up); }, delegate { if (why != null) line.Say(why); else load(); }); }, up ? 0 : 1);
                        var off = SetTap.Button("Remove", delegate { string why = null; Work(p, delegate { why = MoreWork.VpnDo("Remove-VpnConnection -Name $env:HALO_NAME -Force", n, "", ""); }, delegate { if (why != null) line.Say(why); else load(); }); }, 0); off.Margin = new Thickness(0, 0, 8, 0); if (up) off.Visibility = Visibility.Collapsed; rows.Add(line = new SetLine("\uE705", n, up ? "Connected" : PageAdmin.Text(x, "ServerAddress"), Ui.Row(off, go)));
                    }
                    if (rows.Count == 0) rows.Add(new SetLine("\uE705", "No VPN yet", "Many VPN apps, such as Mullvad or Proton, keep their own and do not stand here", null)); p.Fill(card, rows);
                });
            }; load();
            p.Section("Add one"); string kind = "Automatic"; string[] kinds = { "Automatic", "Ikev2", "Sstp", "L2tp" }; var name = new SetField("", "Work", null, null, false) { Width = 240, Height = 34 }; var server = new SetField("", "vpn.example.com", null, null, false) { Width = 240, Height = 34 }; SetLine add = null;
            add = new SetLine("\uE710", "Add this VPN", "Your name and password are asked the first time you connect", SetTap.Button("Add", delegate { string n = name.Box.Text.Trim(), s = server.Box.Text.Trim(), bad = MoreWork.BadVpn(n, s); if (bad != null) { add.Say(bad); return; } if (App.Preview) return; string why = null; add.Say("Adding\u2026"); Work(p, delegate { why = MoreWork.VpnDo("Add-VpnConnection -Name $env:HALO_NAME -ServerAddress $env:HALO_SERVER -TunnelType $env:HALO_KIND -RememberCredential -Force", n, s, kind); }, delegate { add.Say(why ?? "Added"); if (why == null) load(); }); }, 1));
            p.Card(new SetLine("\uE8AC", "Name", null, name), new SetLine("\uE774", "Server", "The address you got for it", server), new SetLine("\uE713", "Kind", "Automatic is almost always right", new SetPick(new[] { "Automatic", "IKEv2", "SSTP", "L2TP" }, 0, i => kind = kinds[i])), add);
        }

        // ---- cable, DNS, data and the reset
        class Wire { public string Name, Kind, Ip = "", Mask = "", Gate = "", Dns = ""; public int Index; public bool Auto, AutoDns; public long In, Out; }
        static List<Wire> Wires()
        {
            var l = new List<Wire>(); foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces()) try
                {
                    if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback || n.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue; var q = n.GetIPProperties(); var v = q.GetIPv4Properties(); if (v == null) continue; var st = n.GetIPv4Statistics(); var a = q.UnicastAddresses.FirstOrDefault(x => x.Address.AddressFamily == Family.InterNetwork); var g = q.GatewayAddresses.FirstOrDefault(x => x.Address.AddressFamily == Family.InterNetwork);
                    string set = ""; using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\" + n.Id)) if (k != null) set = k.GetValue("NameServer") as string ?? "";
                    l.Add(new Wire { Name = n.Name, Kind = n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? "\uE701" : "\uE839", Index = v.Index, Auto = v.IsDhcpEnabled, AutoDns = set.Trim() == "", Ip = a == null ? "" : a.Address.ToString(), Mask = a == null || a.IPv4Mask == null ? "" : a.IPv4Mask.ToString(), Gate = g == null ? "" : g.Address.ToString(), Dns = string.Join(", ", q.DnsAddresses.Where(x => x.AddressFamily == Family.InterNetwork).Select(x => x.ToString()).Take(2)), In = st.BytesReceived, Out = st.BytesSent });
                }
                catch (NetworkInformationException) { } return l;
        }
        static string Much(long b) { return b >= 1L << 30 ? (b / 1073741824.0).ToString("0.0") + " GB" : (b >> 20) + " MB"; }
        static readonly string[][] dns = { new string[0], new[] { "1.1.1.1", "1.0.0.1" }, new[] { "9.9.9.9", "149.112.112.112" }, new[] { "8.8.8.8", "8.8.4.4" } };
        public static void WirePage(SetPage p)
        {
            var holds = new StackPanel(); p.Children.Add(holds); var gate = new PrivacyGate(() => Privacy.Window(p)); p.OnLeave(gate.Close); Action load = null; load = delegate
            {
                p.Load(() => App.Preview ? new List<Wire> { new Wire { Name = "Ethernet", Kind = "\uE839", Ip = "192.0.2.10", Mask = "255.255.255.0", Gate = "192.0.2.1", Auto = true, AutoDns = true, In = 5L << 30, Out = 1L << 30 } } : Wires(), l =>
                {
                    gate.Forget(); holds.Children.Clear(); if (l.Count == 0) holds.Children.Add(Ui.T("Nothing is connected right now.", 13, Ui.Dim, false).At(4, 6, 0, 10)); foreach (Wire x in l)
                    {
                        Wire w = x; SetLine d = null, own = null; int at = w.AutoDns ? 0 : Math.Max(0, Array.FindIndex(dns, a => a.Length > 0 && w.Dns.StartsWith(a[0]))); Action<AdminReply, SetLine> told = (r, line) => { if (r.Ok) load(); else line.Say(r.Say); };
                        Action<string[]> setDns = v => Admin(p, d, "net-dns", new Dictionary<string, object> { { "index", w.Index.ToString() }, { "dns", v } }, 60000, r => told(r, d)); var mine = new SetField(w.AutoDns || at > 0 ? "" : w.Dns, "1.1.1.1, 1.0.0.1", null, null, false) { Width = 210, Height = 34 };
                        d = new SetLine("\uE774", "DNS", w.AutoDns ? "The one from your router" : w.Dns, new SetDrop(new[] { "From the router", "Cloudflare", "Quad9 (blocks bad sites)", "Google" }, at, i => { if (!App.Preview) setDns(dns[i]); }));
                        var ip = new SetField(w.Ip, "192.168.1.50", null, null, false) { Width = 180, Height = 34 }; var mask = new SetField(w.Mask, "255.255.255.0", null, null, false) { Width = 180, Height = 34 }; var way = new SetField(w.Gate, "192.168.1.1", null, null, false) { Width = 180, Height = 34 };
                        own = new SetLine("\uE73E", "Use these addresses", "Only when somebody told you to. A wrong number cuts the connection until you switch back", SetTap.Button("Use", delegate { string a = ip.Box.Text.Trim(), m = mask.Box.Text.Trim(), g = way.Box.Text.Trim(); if (!MoreWork.GoodIp(a) || !MoreWork.GoodMask(m) || g != "" && !MoreWork.GoodIp(g)) { own.Say("One of the addresses is not right"); return; } if (!App.Preview) Admin(p, own, "net-ip", new Dictionary<string, object> { { "index", w.Index.ToString() }, { "ip", a }, { "mask", m }, { "gate", g } }, 60000, r => told(r, own)); }, 1));
                        var type = new SetLine("\uE8D3", "Another DNS", "One or two addresses, with a comma between", Ui.Row(mine.At(0, 0, 8, 0), SetTap.Button("Use", delegate { var v = mine.Box.Text.Split(',', ' ').Select(s => s.Trim()).Where(s => s != "").ToArray(); if (v.Length == 0 || v.Length > 2 || v.Any(s => !MoreWork.GoodIp(s))) { d.Say("Type addresses like 1.1.1.1"); return; } if (!App.Preview) setDns(v); }, 0)));
                        var auto = SetTap.Button("Automatic", delegate { if (!App.Preview) Admin(p, own, "net-ip", new Dictionary<string, object> { { "index", w.Index.ToString() }, { "ip", "" } }, 60000, r => told(r, own)); }, 0);
                        holds.Children.Add(Ui.T(w.Name, 14, null, true).At(3, 10, 0, 8)); var c = p.Card(); p.Children.Remove(c); holds.Children.Add(c);
                        p.Fill(c, new UIElement[] { new SetLine(w.Kind, w.Auto ? "Gets its address by itself" : "Has its own address", "Since the PC started: " + Much(w.In) + " in, " + Much(w.Out) + " out", w.Auto ? null : (FrameworkElement)auto), d, new SetFold("\uE713", "By hand", "Your own address or DNS", type, new SetLine("\uE8D3", "Address", null, ip), new SetLine("\uE8D3", "Mask", null, mask), new SetLine("\uE8D3", "Router", null, way), own) });
                    }
                });
            }; load();
            p.Section("When nothing works"); SetLine reset = null; reset = new SetLine("\uE777", "Set the network back", "Clears the network settings of Windows and forgets fixed addresses. Restart afterwards. Wi-Fi passwords stay", SetTap.Button("Set back", delegate { if (!App.Preview) p.View.Ask("Set the network back?", SetPaint.Wrap("You are offline for a moment, and VPN apps may have to be installed again.", 12.5, SetPaint.Quiet, false), "Set back", "Cancel", true, delegate { Admin(p, reset, "net-reset", null, 120000, r => reset.Say(r.Ok ? "Done. Restart your PC to finish" : r.Say)); }, null); }, 2)); p.Card(reset);
        }

        // ---- typing help of Windows
        static SetLine Reg01(SetPage p, string glyph, string title, string sub, string key, string name, int none) { return p.Switch(glyph, title, sub, () => Num("HKCU\\" + key, name, none) != 0, v => { if (!App.Preview) Sys.Put("HKCU\\" + key, name, v ? 1 : 0, RegistryValueKind.DWord); }); }
        public static void TypingHelp(SetPage p)
        {
            const string touch = @"Software\Microsoft\TabletTip\1.7", hard = @"Software\Microsoft\Input\Settings"; p.Section("On your keyboard"); p.Card(Reg01(p, "\uE8D2", "Suggest words while you type", "In the apps of Windows that support it", hard, "EnableHwkbTextPrediction", 0), Reg01(p, "\uE73E", "Correct words by itself", null, hard, "EnableHwkbAutocorrection", 0), Reg01(p, "\uE774", "Suggestions in more than one language", "For the languages you have added", hard, "MultilingualEnabled", 0));
            p.Section("On a touch screen"); p.Card(Reg01(p, "\uE73E", "Correct words", null, touch, "EnableAutocorrection", 1), Reg01(p, "\uE8D2", "Underline mistakes", null, touch, "EnableSpellchecking", 1), Reg01(p, "\uE765", "Suggest words", null, touch, "EnableTextPrediction", 1), Reg01(p, "\uE765", "A period after two spaces", null, touch, "EnableDoubleTapSpace", 1)); p.Children.Add(Ui.T("Halo Notes has its own spelling check, in the menu of a note.", 12.5, Ui.Dim, false).At(4, 2, 0, 0));
        }

        // ---- extra parts of Windows
        public static void FeaturePage(SetPage p)
        {
            var card = p.Card(); p.Wait(card, 5); Get(p, card, "Optional features", () => Wmi.Read("root\\cimv2", "SELECT Name, InstallState FROM Win32_OptionalFeature", 30000).GroupBy(r => r.Text("Name"), StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().Num("InstallState") == 1, StringComparer.OrdinalIgnoreCase), have =>
            {
                var rows = new List<UIElement>(); for (int i = 0; i < MoreWork.Features.Length; i += 3)
                {
                    string n = MoreWork.Features[i], sub = MoreWork.Features[i + 2]; bool now; if (!have.TryGetValue(n, out now)) continue; SetLine l = null; SetToggle t = null; bool busy = false;
                    t = new SetToggle(() => now, v => { if (busy || App.Preview) { p.Dispatcher.BeginInvoke(new Action(t.Show)); return; } busy = true; now = v; Admin(p, l, "feature", new Dictionary<string, object> { { "name", n }, { "on", v } }, 920000, r => { busy = false; if (!r.Ok) { now = !v; t.Show(); l.Say(r.Say); } else l.Say(PageAdmin.Yes(r.Data, "restart") ? "Restart your PC to finish" : v ? "It is there now" : "It is gone"); }); }); l = new SetLine("\uE710", MoreWork.Features[i + 1], sub, t); rows.Add(l);
                }
                Put(p, card, rows);
            }); p.Children.Add(SetPaint.Wrap("Windows downloads a part when you switch it on. That can take some minutes; you can go on with other things.", 12.5, Ui.Dim, false).At(4, 2, 0, 0));
        }

        // ---- repair
        public static void RepairPage(SetPage p)
        {
            Action<string, string, bool> run = (exe, args, admin) => { if (App.Preview) return; try { Proc.Start(new ProcInfo(Path.Combine(Environment.SystemDirectory, exe), args) { UseShellExecute = true, Verb = admin ? "runas" : "" }); } catch (NotStarted e) { if (e.NativeErrorCode != 1223) Log.Write("repair: " + e.Message); } };
            p.Section("Something is wrong"); p.Card(new SetLine("\uE81C", "Go back to an earlier moment", "Restore points: drivers and settings go back, your files stay", SetTap.Button("Choose\u2026", () => run("rstrui.exe", "", false), 0)), new SetLine("\uE777", "Restart into the repair options", "For safe mode, start-up repair, UEFI settings and starting from a USB stick", SetTap.Button("Restart\u2026", () => p.View.Ask("Restart now?", SetPaint.Wrap("Save your work first. Your PC shows a blue page of Windows with the repair options.", 12.5, SetPaint.Quiet, false), "Restart", "Cancel", false, () => run("shutdown.exe", "/r /o /t 0", true), null), 0)), new SetLine("\uE7E8", "Safe mode, once", "And how this PC starts", SetTap.Button("Open", () => Tools.Open("sysconfig"), 0)));
            p.Section("Starting over"); p.Card(new SetLine("\uE74D", "Reset this PC", "Windows does this itself and asks what may stay. Halo cannot do it by accident", SetTap.Button("Read more", () => p.View.Go("setup", "Set up again"), 0)));
        }

        // ---- contrast and colours
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct CONTRAST { public int Size, Flags; public IntPtr Scheme; } [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)] static extern bool HighContrast(uint a, int n, ref CONTRAST c, uint f);
        static bool Contrast(bool? to) { var c = new CONTRAST { Size = Marshal.SizeOf(typeof(CONTRAST)) }; if (!HighContrast(0x42, c.Size, ref c, 0)) return false; if (to != null) { c.Flags = to.Value ? c.Flags | 1 : c.Flags & ~1; HighContrast(0x43, c.Size, ref c, 3); } return (c.Flags & 1) != 0; }
        public static void SeePage(SetPage p)
        {
            const string f = @"HKCU\Software\Microsoft\ColorFiltering"; int[] kinds = { 0, 1, 2, 3, 4, 5 }; string[] names = { "Grey", "Inverted", "Grey, inverted", "Red and green (green weak)", "Red and green (red weak)", "Blue and yellow" };
            p.Section("Contrast"); p.Card(p.Switch("\uE7A1", "High contrast", "Strong colours in Windows and its apps. It takes a few seconds", () => !App.Preview && Contrast(null), v => { if (!App.Preview) Jobs.Run(() => Contrast(v)); }));
            p.Section("Colour filter"); int now = Math.Max(0, Math.Min(5, Num(f, "FilterType", 0))); p.Card(new SetLine("\uE790", "Filter", "For the whole screen", new SetDrop(names, now, i => { if (!App.Preview) Sys.Put(f, "FilterType", kinds[i], RegistryValueKind.DWord); })), p.Switch("\uE765", "Win + Ctrl + C switches it", "Press the three keys together to turn the filter on or off", () => Num(f, "HotkeyEnabled", 0) != 0, v => { if (!App.Preview) Sys.Put(f, "HotkeyEnabled", v ? 1 : 0, RegistryValueKind.DWord); }));
            string cap = Path.Combine(Environment.SystemDirectory, "LiveCaptions.exe"); if (App.Preview || File.Exists(cap)) { p.Section("Hear"); p.Card(new SetLine("\uE7F0", "Live captions", "Writes along with what is said on this PC", SetTap.Button("Start", () => { if (!App.Preview) global::Halo.Apps.Open(cap, null); }, 0))); }
        }
        // ---- speech and handwriting
        static SetLine[] Speech(SetPage p) { return new[] { Reg01(p, "\uE720", "Online speech recognition", "Your voice goes to Microsoft to be understood", @"Software\Microsoft\Speech_OneCore\Settings\OnlineSpeechPrivacy", "HasAccepted", 0), p.Switch("\uE70F", "Learn from what I type and write", "Windows keeps a list of your words on this PC", () => Num(@"HKCU\Software\Microsoft\InputPersonalization", "RestrictImplicitTextCollection", 0) == 0, v => { if (App.Preview) return; foreach (string n in new[] { "RestrictImplicitTextCollection", "RestrictImplicitInkCollection" }) Sys.Put(@"HKCU\Software\Microsoft\InputPersonalization", n, v ? 0 : 1, RegistryValueKind.DWord); }) }; }
        // ---- Halo's own sound for notifications: off leaves it to Windows, on starts with Wood
        static SetLine OwnNote(SetPage p) { Func<bool> on = () => Array.IndexOf(NoteSound.Names, K.NoteSound) < 4; return p.Switch("\uEA8F", "Halo\u2019s own notification sound", "Off leaves the sound of Windows", on, v => { K.NoteSound = v ? "Wood" : "Windows"; p.View.Save(); NoteSound.Apply(v); p.View.Again(); }); }
    }
}

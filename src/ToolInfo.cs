using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace Halo
{
    class InfoLine { public string Name = "", Value = ""; public bool Private, Bad; }
    class InfoGroup { public string Name = "", Glyph = ""; public List<InfoLine> Lines = new List<InfoLine>(); public InfoGroup(string n, string g) { Name = n; Glyph = g; } public void Add(string n, string v) { if (!string.IsNullOrWhiteSpace(v)) Lines.Add(new InfoLine { Name = n, Value = v.Trim() }); } public void Hide(string n, string v) { if (!string.IsNullOrWhiteSpace(v)) Lines.Add(new InfoLine { Name = n, Value = v.Trim(), Private = true }); } }

    // The tables that the makers of this PC left in its firmware (SMBIOS). The reading is apart from the asking, so it can be tested.
    class DmiPart
    {
        public int Type; public byte[] B = new byte[0]; public List<string> S = new List<string>();
        public int Byte(int o) { return o < B.Length ? B[o] : 0; } public int Word(int o) { return o + 1 < B.Length ? B[o] | B[o + 1] << 8 : 0; } public long Long(int o) { return o + 3 < B.Length ? BitConverter.ToUInt32(B, o) : 0; }
        static readonly string[] empty = { "default string", "to be filled by o.e.m.", "to be filled by o.e.m", "not specified", "not provided", "none", "unknown", "n/a", "system product name", "system manufacturer", "system version", "system serial number", "system sku", "sku", "o.e.m.", "oem", "empty", "undefined", "invalid", "no dimm", "0", "00000000", "0x00000000", "123456789", "not applicable", "no asset tag", "no module installed" };
        public string Text(int o) { int i = Byte(o); string s = i > 0 && i <= S.Count ? S[i - 1].Trim() : ""; return empty.Contains(s.ToLowerInvariant()) || s.Trim('0', ' ', 'F') == "" ? "" : s; }
    }
    static class Dmi
    {
        [DllImport("kernel32.dll", SetLastError = true)] static extern uint GetSystemFirmwareTable(uint kind, uint id, byte[] b, uint n);
        public static List<DmiPart> Read() { const uint rsmb = 0x52534D42; uint n = GetSystemFirmwareTable(rsmb, 0, null, 0); if (n < 8 || n > 4 << 20) return new List<DmiPart>(); var b = new byte[n]; if (GetSystemFirmwareTable(rsmb, 0, b, n) != n) return new List<DmiPart>(); int len = BitConverter.ToInt32(b, 4); var t = new byte[Math.Min(Math.Max(0, len), b.Length - 8)]; Buffer.BlockCopy(b, 8, t, 0, t.Length); return Parse(t); }
        internal static List<DmiPart> Parse(byte[] b)
        {
            var l = new List<DmiPart>(); int i = 0; while (i + 4 <= b.Length)
            {
                int type = b[i], len = b[i + 1]; if (len < 4 || i + len > b.Length) break; var p = new DmiPart { Type = type, B = new byte[len] }; Buffer.BlockCopy(b, i, p.B, 0, len); int k = i + len; if (k + 1 < b.Length && b[k] == 0 && b[k + 1] == 0) k += 2; else { while (k < b.Length && b[k] != 0) { int e = Array.IndexOf(b, (byte)0, k); if (e < 0) e = b.Length; p.S.Add(Encoding.ASCII.GetString(b, k, e - k)); k = e + 1; } k++; } l.Add(p); if (type == 127) break; i = k;
            }
            return l;
        }
        static readonly string[] cases = { "", "", "", "Desktop", "Low desktop", "Pizza box", "Small tower", "Tower", "Portable", "Laptop", "Notebook", "Hand held", "Docking station", "All in one", "Sub notebook", "Space saving", "Lunch box", "Server", "", "", "", "", "", "Rack server", "Sealed PC", "", "", "", "Blade", "Blade", "Tablet", "Convertible", "Detachable", "", "", "Mini PC", "Stick PC" };
        public static string Case(int t) { t &= 0x7F; return t < cases.Length ? cases[t] : ""; }
        static readonly Dictionary<int, string> rams = new Dictionary<int, string> { { 0x12, "DDR" }, { 0x13, "DDR2" }, { 0x14, "DDR2" }, { 0x18, "DDR3" }, { 0x1A, "DDR4" }, { 0x1B, "LPDDR" }, { 0x1C, "LPDDR2" }, { 0x1D, "LPDDR3" }, { 0x1E, "LPDDR4" }, { 0x20, "HBM" }, { 0x21, "HBM2" }, { 0x22, "DDR5" }, { 0x23, "LPDDR5" } };
        public static string Ram(int t) { string s; return rams.TryGetValue(t, out s) ? s : ""; }
        public static string Form(int t) { return t == 9 ? "DIMM" : t == 0xD ? "SO-DIMM" : t == 0xB ? "Soldered" : ""; }
        // Megabytes of one memory module; 0: the place is empty.
        public static long Mb(DmiPart p) { int w = p.Word(0x0C); if (w == 0 || w == 0xFFFF) return 0; if (w == 0x7FFF) return p.Long(0x1C) & 0x7FFFFFFF; return (w & 0x8000) != 0 ? (w & 0x7FFF) / 1024 : w; }
        public static string Module(DmiPart p) { long mb = Mb(p); if (mb == 0) return "Empty"; int top = p.Word(0x15), now = p.Word(0x20); if (now == 0) now = top; var l = new List<string> { mb >= 1024 ? (mb / 1024.0).ToString("0.#") + " GB" : mb + " MB", (Ram(p.Byte(0x12)) + " " + Form(p.Byte(0x0E))).Trim(), now > 0 && now < 0xFFFF ? now + " MT/s" + (top > now && top < 0xFFFF ? " (can do " + top + ")" : "") : "", (p.Text(0x17) + " " + p.Text(0x1A)).Trim() }; return string.Join(", ", l.Where(x => x != "")); }
    }

    static class InfoBook
    {
        [DllImport("tbs.dll")] static extern uint Tbsi_GetDeviceInfo(uint n, [Out] uint[] info); [DllImport("kernel32.dll")] static extern bool IsProcessorFeaturePresent(uint f); [DllImport("kernel32.dll")] static extern bool GetPhysicallyInstalledSystemMemory(out long kb);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool GetLogicalProcessorInformationEx(int what, IntPtr b, ref int n);
        static string Reg(string key, string name) { try { using (var k = Registry.LocalMachine.OpenSubKey(key)) { object v = k == null ? null : k.GetValue(name); return v == null ? "" : Convert.ToString(v, CultureInfo.CurrentCulture).Trim(); } } catch (System.Security.SecurityException) { return ""; } }
        static int Num(string key, string name) { try { using (var k = Registry.LocalMachine.OpenSubKey(key)) { object v = k == null ? null : k.GetValue(name); return v is int ? (int)v : -1; } } catch (System.Security.SecurityException) { return -1; } }
        static string Gb(double b) { return b >= 1e12 ? (b / 1e12).ToString("0.##") + " TB" : (b / 1e9).ToString("0") + " GB"; } static string Yes(bool b) { return b ? "On" : "Off"; }
        static string Cache(int level) { int n = 0; GetLogicalProcessorInformationEx(2, IntPtr.Zero, ref n); if (n <= 0) return ""; IntPtr b = Marshal.AllocHGlobal(n); try { if (!GetLogicalProcessorInformationEx(2, b, ref n)) return ""; long sum = 0; for (int i = 0; i + 16 <= n; ) { IntPtr p = IntPtr.Add(b, i); int size = Marshal.ReadInt32(p, 4); if (Marshal.ReadInt32(p) == 2 && Marshal.ReadByte(p, 8) == level) sum += (uint)Marshal.ReadInt32(p, 12); if (size <= 0) break; i += size; } return sum == 0 ? "" : sum >= 1 << 20 ? (sum / 1048576.0).ToString("0.#") + " MB" : sum / 1024 + " KB"; } finally { Marshal.FreeHGlobal(b); } }
        static int RealCores() { int n = 0; GetLogicalProcessorInformationEx(0, IntPtr.Zero, ref n); if (n <= 0) return 0; IntPtr b = Marshal.AllocHGlobal(n); try { if (!GetLogicalProcessorInformationEx(0, b, ref n)) return 0; int c = 0; for (int i = 0; i + 8 <= n; ) { int size = Marshal.ReadInt32(b, i + 4); if (Marshal.ReadInt32(b, i) == 0) c++; if (size <= 0) break; i += size; } return c; } finally { Marshal.FreeHGlobal(b); } }
        public static string Tpm() { try { var t = new uint[4]; return Tbsi_GetDeviceInfo(16, t) != 0 ? "None that is switched on" : t[1] == 2 ? "2.0" : t[1] == 1 ? "1.2" : "Yes"; } catch (DllNotFoundException) { return ""; } catch (EntryPointNotFoundException) { return ""; } }
        public static string Secure() { int v = Num(@"SYSTEM\CurrentControlSet\Control\SecureBoot\State", "UEFISecureBootEnabled"); return v < 0 ? "Not on this PC" : Yes(v == 1); }

        public static Func<List<InfoGroup>> Source = Read;
        // Every part by itself: when one does not answer, the rest is still there.
        static List<InfoGroup> Read()
        {
            var all = new List<InfoGroup>(); Action<string, string, Action<InfoGroup>> part = (n, g, a) => { var x = new InfoGroup(n, g); try { a(x); } catch (Exception e) { Log.Write("system information, " + n + ": " + e.Message); x.Add("Not everything could be read", e.Message); } if (x.Lines.Count > 0) all.Add(x); };
            List<DmiPart> dmi = new List<DmiPart>(); try { dmi = Dmi.Read(); } catch (Exception e) { Log.Write("firmware tables: " + e.Message); } Func<int, DmiPart> one = t => dmi.Find(p => p.Type == t) ?? new DmiPart(); SetPc pc = SetPc.Read(); List<DevInfo> devs = new List<DevInfo>(); try { devs = DevWork.Read(false); } catch (Exception e) { Log.Write("devices: " + e.Message); } string bios = @"HARDWARE\DESCRIPTION\System\BIOS", ver = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";
            part("Overview", "\uE977", g =>
            {
                g.Add("Name", pc.Name); string mk = one(1).Text(4), md = one(1).Text(5); if (mk == "") mk = Dmi2(Reg(bios, "SystemManufacturer")); if (md == "") md = Dmi2(Reg(bios, "SystemProductName")); g.Add("Made by", mk); g.Add("Model", md); g.Add("Kind", Dmi.Case(one(3).Byte(5))); g.Add("Windows", pc.Windows); g.Add("Processor", pc.Cpu); g.Add("Memory", pc.Ram); g.Add("Graphics", pc.Gpu); g.Add("On for", pc.Up); foreach (DevInfo d in devs.Where(d => d.Bad)) g.Lines.Add(new InfoLine { Name = "Needs a look", Value = d.Name + ": " + DevText.Why(d.Problem), Bad = true });
            });
            part("Motherboard and BIOS", "\uE964", g =>
            {
                DmiPart b = one(2), f = one(0), s = one(1); string v = b.Text(4); g.Add("Motherboard", ((v == "" ? Dmi2(Reg(bios, "BaseBoardManufacturer")) : v) + " " + (b.Text(5) == "" ? Dmi2(Reg(bios, "BaseBoardProduct")) : b.Text(5))).Trim()); g.Add("Its version", b.Text(6)); g.Hide("Its serial number", b.Text(7)); g.Add("BIOS from", f.Text(4) == "" ? Reg(bios, "BIOSVendor") : f.Text(4)); g.Add("BIOS version", f.Text(5) == "" ? Reg(bios, "BIOSVersion") : f.Text(5)); g.Add("BIOS date", f.Text(8) == "" ? Reg(bios, "BIOSReleaseDate") : f.Text(8)); g.Add("Starts with", BootWork.Firmware()); g.Add("Secure Boot", Secure()); g.Add("Security chip (TPM)", Tpm()); g.Hide("Serial number of this PC", s.Text(7)); g.Add("SKU", s.Text(0x19)); double post = BootWork.Post(); if (post > 0) g.Add("The BIOS took", post.ToString("0.0") + " s at the last start");
            });
            part("Processor", "\uE950", g =>
            {
                const string k = @"HARDWARE\DESCRIPTION\System\CentralProcessor\0"; g.Add("Name", pc.Cpu); g.Add("Made by", Reg(k, "VendorIdentifier")); int real = RealCores(); g.Add("Cores", real > 0 ? real.ToString() : ""); g.Add("Threads", Environment.ProcessorCount.ToString()); int mhz = Num(k, "~MHz"); if (mhz > 0) g.Add("Normal speed", (mhz / 1000.0).ToString("0.00") + " GHz"); DmiPart p = dmi.Find(x => x.Type == 4 && (x.Byte(0x18) & 0x40) != 0) ?? one(4); g.Add("Socket", p.Text(4)); g.Add("Cache L2", Cache(2)); g.Add("Cache L3", Cache(3)); g.Add("Family", Reg(k, "Identifier")); g.Add("Virtual machines", IsProcessorFeaturePresent(21) ? "Possible, switched on in the BIOS" : "Off in the BIOS, or already used by Windows itself");
            });
            part("Memory", "\uE964", g =>
            {
                long kb; if (GetPhysicallyInstalledSystemMemory(out kb)) g.Add("Installed", (kb / 1048576.0).ToString("0.#") + " GB"); var m = new N.MEMSTAT { Len = (uint)Marshal.SizeOf(typeof(N.MEMSTAT)) }; if (N.GlobalMemoryStatusEx(ref m)) { g.Add("Windows can use", (m.Total / 1073741824.0).ToString("0.0") + " GB"); g.Add("In use now", ((m.Total - m.Avail) / 1073741824.0).ToString("0.0") + " GB"); } int n = 0; foreach (DmiPart p in dmi.Where(p => p.Type == 17)) { string at = p.Text(0x10); g.Add(at == "" ? "Place " + ++n : at, Dmi.Module(p)); g.Hide((at == "" ? "Place " + n : at) + ", serial number", p.Text(0x18)); } long most = dmi.Where(p => p.Type == 16 && p.Byte(5) == 3).Sum(p => p.Long(7) == 0x80000000L ? 0 : p.Long(7)); if (most > 0) g.Add("The board can hold", (most / 1048576.0).ToString("0") + " GB");
            });
            part("Graphics and screens", "\uE7F4", g =>
            {
                foreach (DevInfo d in devs.Where(d => d.Class == "Display")) { g.Add("Graphics card", d.Name); g.Add("Driver", d.Version + (d.Date == null ? "" : " of " + d.Date.Value.ToString("d")) + (OptFacts.Short(d.Version, d.Name) != d.Version ? " (" + OptFacts.Short(d.Version, d.Name) + ")" : "")); } g.Add("Graphics memory", pc.Gpu); foreach (SetScreen s in SetSystem.Screens()) g.Add(s.Name == "" ? "Screen" : s.Name, s.Now.Size + ", " + s.Now.Hz + " Hz" + (s.Primary ? ", the main one" : ""));
            });
            part("Storage", "\uEDA2", g => { foreach (DiskInfo d in DiskWork.Read()) { g.Add("Disk " + d.No, d.Name + ", " + d.Bus + ", " + Gb(d.Size) + (d.Style == "" ? "" : ", " + d.Style)); if (d.Worn >= 0) g.Add("Its health", Math.Max(0, 100 - d.Worn) + "%"); if (d.Temp > 0) g.Add("Its temperature", d.Temp + " \u00B0C"); foreach (PartInfo p in d.Parts.Where(p => p.Letter != "")) g.Add(p.Letter + ": " + p.Label, p.Format + ", " + Gb(p.Free) + " free of " + Gb(p.Total)); } });
            part("Network", "\uE839", g => { foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces().Where(n => n.NetworkInterfaceType != NetworkInterfaceType.Loopback && n.NetworkInterfaceType != NetworkInterfaceType.Tunnel)) { bool up = n.OperationalStatus == OperationalStatus.Up; g.Add(n.Name, n.Description + (up ? n.Speed > 0 ? ", connected at " + (n.Speed >= 1e9 ? (n.Speed / 1e9).ToString("0.#") + " Gb/s" : (n.Speed / 1e6).ToString("0") + " Mb/s") : ", connected" : ", not connected")); string mac = string.Join(":", n.GetPhysicalAddress().GetAddressBytes().Select(x => x.ToString("X2"))); g.Hide(n.Name + ", hardware address", mac); if (up) g.Hide(n.Name + ", address", string.Join("\n", n.GetIPProperties().UnicastAddresses.Select(a => a.Address.ToString()))); } });
            part("Sound", "\uE767", g => { foreach (DevInfo d in devs.Where(d => d.Class == "MEDIA")) g.Add(d.Name, (d.Maker + " " + d.Version).Trim()); });
            part("Windows", "\uE782", g =>
            {
                g.Add("Edition", pc.Windows); g.Add("Edition name", Reg(ver, "EditionID")); int at = Num(ver, "InstallDate"); if (at > 0) g.Add("Installed or last upgraded", new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(at).ToLocalTime().ToString("g")); g.Add("Folder", Environment.GetFolderPath(Environment.SpecialFolder.Windows)); g.Add("Last start", BootWork.Started().ToString("g")); g.Add("Kind of start", BootWork.Mode() == 0 ? "Normal" : "Safe mode"); g.Add("Fast start-up", Yes(BootWork.Fast())); g.Add("Language", CultureInfo.InstalledUICulture.NativeName); g.Add("Numbers and dates as in", CultureInfo.CurrentCulture.NativeName); g.Add("Time zone", TimeZoneInfo.Local.DisplayName); g.Hide("Your account", Environment.UserDomainName + "\\" + Environment.UserName); int net = Num(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full", "Release"); g.Add(".NET Framework", net >= 533320 ? "4.8.1" : net >= 528040 ? "4.8" : net > 0 ? "4.x (" + net + ")" : ""); g.Add("Halo", Os.Full); int uac = Num(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "EnableLUA"); if (uac >= 0) g.Add("Asks before changes to the PC", Yes(uac == 1));
            });
            part("Programs", "\uE71D", g => { foreach (Prog p in Uninst.Desktop().OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)) g.Add(p.Name, p.Version + (p.Maker == "" ? "" : (p.Version == "" ? "" : ", ") + p.Maker) + (p.Version == "" && p.Maker == "" ? "Installed" : "")); });
            part("Drivers", "\uE772", g => { foreach (DevInfo d in devs.Where(d => d.Version != "" && d.Provider != "Microsoft").GroupBy(d => d.Name + d.Version).Select(x => x.First()).OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase)) g.Add(d.Name, d.Version + (d.Date == null ? "" : ", " + d.Date.Value.ToString("d")) + (d.Provider == "" ? "" : ", " + d.Provider)); });
            return all;
        }
        static string Dmi2(string s) { return new DmiPart { B = new byte[] { 1 }, S = new List<string> { s } }.Text(0); }
        // The whole of it as plain text. secret: also serial numbers and addresses.
        public static string Text(IEnumerable<InfoGroup> l, bool secret) { var b = new StringBuilder("System information\r\n" + DateTime.Now.ToString("f") + "\r\n"); foreach (InfoGroup g in l) { b.Append("\r\n" + g.Name + "\r\n" + new string('-', g.Name.Length) + "\r\n"); foreach (InfoLine x in g.Lines) if (secret || !x.Private) b.Append(x.Name + ": " + x.Value.Replace("\r", "").Replace("\n", ", ") + "\r\n"); } return b.ToString(); }
    }

    class InfoApp : ToolApp
    {
        List<InfoGroup> all = new List<InfoGroup>(); readonly ToolList list = new ToolList(new ToolCol("", 2), new ToolCol("", 3)) { High = 32 }; readonly PrivacyGate gate; readonly SetTap eye; string find = ""; ToolNav nav; bool loaded;
        public InfoApp()
        {
            Hint = "Search in everything"; gate = new PrivacyGate(() => Privacy.Window(list)); list.Empty = "Looking at this PC\u2026"; eye = SetTap.Button("Show private values", gate.Toggle, 0); var save = SetTap.Button("Save as text", Save, 0); var copy = SetTap.Button("Copy", Copy, 0); var foot = Buttons(copy, save, eye); foot.Margin = new System.Windows.Thickness(16, 8, 16, 12); hold = Dock3(null, foot, list); Body = new System.Windows.Controls.Border { Child = hold };
            list.Menu = r => { var x = r == null ? null : r.Tag as InfoLine; if (x == null) return; POINT p; N.GetCursorPos(out p); HaloMenu.Show(p.X, p.Y, new List<MenuEntry> { new MenuEntry("\uE8C8", "Copy", "Ctrl+C", () => Put(x.Name + ": " + x.Value)) { Off = x.Private && !gate.Shown }, new MenuEntry("\uE8C8", "Copy everything", null, Copy) }); };
        }
        readonly System.Windows.Controls.DockPanel hold;
        public override void Start() { View.Load("Looking at this PC\u2026", InfoBook.Source, l => { all = l; loaded = true; var ids = new List<string>(); foreach (InfoGroup g in l) ids.AddRange(new[] { g.Name, g.Name, g.Glyph }); var b = (System.Windows.Controls.Border)Body; b.Child = null; nav = new ToolNav(ids.ToArray(), n => new System.Windows.Controls.Border()); nav.Moved = n => { if (find != "") View.Field.Box.Text = ""; Fill(false); }; var over = new System.Windows.Controls.Grid(); over.Children.Add(nav); nav.Put(hold); b.Child = over; if (l.Count > 0) nav.Go(l[0].Name); gate.Watch(() => { ((System.Windows.Controls.TextBlock)eye.Child).Text = gate.Shown ? "Hide private values (" + gate.Left + ")" : gate.Asking ? "Asking\u2026" : "Show private values"; if (shown != gate.Shown) { shown = gate.Shown; Fill(true); } }); }); }
        bool shown; public override void Stop() { gate.Close(); }
        public override void Find(string s) { find = s; if (loaded) Fill(false); }
        public override bool Key(System.Windows.Input.Key k, System.Windows.Input.ModifierKeys m) { if (m == System.Windows.Input.ModifierKeys.Control && k == System.Windows.Input.Key.S) { Save(); return true; } if (m == System.Windows.Input.ModifierKeys.Control && k == System.Windows.Input.Key.C && list.IsKeyboardFocused && list.Row != null) { var x = (InfoLine)list.Row.Tag; if (!x.Private || gate.Shown) Put(x.Name + ": " + x.Value); return true; } return false; }
        void Fill(bool keep)
        {
            var l = new List<ToolRow>(); int n = 0; foreach (InfoGroup g in all) { if (find == "" && g.Name != nav.Now) continue; var see = g.Lines.Where(x => find == "" || x.Name.IndexOf(find, StringComparison.CurrentCultureIgnoreCase) >= 0 || (!x.Private || gate.Shown) && x.Value.IndexOf(find, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList(); if (see.Count == 0) continue; l.Add(new ToolRow("#" + g.Name, null, g.Name, see.Count.ToString()) { Head = true }); foreach (InfoLine x in see) l.Add(new ToolRow((n++).ToString() + g.Name, x, x.Name, x.Private && !gate.Shown ? Privacy.Dots : x.Value) { Ink = x.Bad ? SetPaint.Danger : null }); }
            list.Empty = "Nothing with those words"; list.Show(l, keep);
        }
        void Put(string s) { try { System.Windows.Clipboard.SetText(s); View.Say("Copied.", false); } catch (COMException) { View.Say("Another program is using the clipboard. Try again.", true); } }
        void Copy() { if (loaded) Put(InfoBook.Text(all, gate.Shown)); }
        void Save()
        {
            if (App.Preview || !loaded) return; var d = new Microsoft.Win32.SaveFileDialog { Title = "Save system information", Filter = "Text|*.txt", FileName = "System information " + DateTime.Now.ToString("yyyy-MM-dd") + ".txt" }; if (d.ShowDialog(System.Windows.Window.GetWindow(View)) != true) return; string f = d.FileName, t = InfoBook.Text(all, gate.Shown); bool hid = !gate.Shown;
            View.Load("Saving\u2026", () => { File.WriteAllText(f, t, new UTF8Encoding(true)); return 0; }, r => View.Say("Saved" + (hid ? ", without serial numbers and addresses." : "."), false, "Show it", () => Tools.Folder(Path.GetDirectoryName(f))), e => View.Say("Not saved: " + e.Message, true));
        }
    }
}

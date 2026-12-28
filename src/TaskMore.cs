using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using Edge = System.Windows.Controls.Dock;

namespace Halo
{
    // ================================================================ processor and memory, beyond the load
    class TaskDeep
    {
        [StructLayout(LayoutKind.Sequential)] struct PERF { public int Size; public IntPtr Commit, Limit, Peak, Total, Avail, Cache, Kernel, Paged, NonPaged, Page; public int Handles, Processes, Threads; }
        [DllImport("psapi.dll", SetLastError = true)] static extern bool GetPerformanceInfo(out PERF p, int size);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetLogicalProcessorInformation(IntPtr b, ref int size);
        [DllImport("kernel32.dll")] static extern int GetSystemFirmwareTable(uint kind, uint id, byte[] b, int size);

        public static void Memory(TaskSnap s)
        {
            PERF p; if (!GetPerformanceInfo(out p, Marshal.SizeOf(typeof(PERF)))) return; long page = p.Page.ToInt64(); s.Commit = p.Commit.ToInt64() * page; s.CommitMax = p.Limit.ToInt64() * page; s.Kernel = p.Kernel.ToInt64() * page; TaskProc c = s.All.Find(x => x.Name == "Memory Compression"); s.Packed = c == null ? 0 : c.Mem;
        }

        // Asked once: neither changes while Windows runs.
        public static int Cores; public static long Cache; public static string Sticks = "", Kind = ""; static bool known;
        public static void Once()
        {
            if (known) return; known = true; int size = 0; GetLogicalProcessorInformation(IntPtr.Zero, ref size); if (size > 0)
            {
                IntPtr b = Marshal.AllocHGlobal(size); try { if (GetLogicalProcessorInformation(b, ref size)) for (int i = 0; i + 32 <= size; i += 32) { int what = Marshal.ReadInt32(b, i + 8); if (what == 0) Cores++; else if (what == 2 && Marshal.ReadByte(b, i + 16) == 3) Cache += (uint)Marshal.ReadInt32(b, i + 20); } } finally { Marshal.FreeHGlobal(b); }
            }
            try { Boards(); } catch (Exception e) { Log.Write("memory modules: " + e.Message); }
        }
        // The board's own list of what sits in the memory slots.
        static void Boards()
        {
            const uint RSMB = 0x52534D42; int n = GetSystemFirmwareTable(RSMB, 0, null, 0); if (n < 16) return; var t = new byte[n]; if (GetSystemFirmwareTable(RSMB, 0, t, n) != n) return; int slots = 0, used = 0, speed = 0, type = 0; long each = 0; bool same = true;
            for (int p = 8; p + 4 <= n; )
            {
                int kind = t[p], len = t[p + 1]; if (len < 4 || kind == 127) break;
                if (kind == 17 && len >= 0x15 && p + len <= n)
                {
                    slots++; long mb = BitConverter.ToUInt16(t, p + 12); if (mb == 0x7FFF && len >= 0x20) mb = BitConverter.ToUInt32(t, p + 28) & 0x7FFFFFFF; else if ((mb & 0x8000) != 0) mb = (mb & 0x7FFF) / 1024;
                    if (mb > 0 && mb != 0xFFFF) { used++; if (each != 0 && each != mb) same = false; each = mb; type = t[p + 18]; int now = len >= 0x22 ? BitConverter.ToUInt16(t, p + 32) : 0; if (now == 0 && len >= 0x17) now = BitConverter.ToUInt16(t, p + 21); speed = speed == 0 ? now : Math.Min(speed, now); }
                }
                p += len; while (p + 1 < n && (t[p] != 0 || t[p + 1] != 0)) p++; p += 2;   // the texts of this entry end with two zeros
            }
            if (used == 0) return; Kind = (type == 26 ? "DDR4" : type == 34 ? "DDR5" : type == 24 ? "DDR3" : type == 30 ? "LPDDR4" : type == 35 ? "LPDDR5" : "RAM") + (speed > 0 ? "-" + speed : ""); Sticks = used + (same ? " \u00D7 " + each / 1024 + " GB" : " of " + slots);
        }

        // MSI Afterburner shares what its sensors say while it runs. Only a system driver can read an Intel processor's temperature, and Halo does not bring one.
        public static string Burner = Find();
        static string Find() { try { foreach (string b in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) }) { string f = Path.Combine(b, @"MSI Afterburner\MSIAfterburner.exe"); if (File.Exists(f)) return f; } } catch (ArgumentException) { } return ""; }
        public static bool BurnerRuns { get { var l = Process.GetProcessesByName("MSIAfterburner"); foreach (Process p in l) p.Dispose(); return l.Length > 0; } }
        public static void StartBurner() { try { Process.Start(new ProcessStartInfo(Burner, "/s") { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(Burner) }); } catch (System.ComponentModel.Win32Exception e) { if (e.NativeErrorCode != 1223) Log.Write("Afterburner: " + e.Message); } }
        public static void Heat(TaskSnap s)
        {
            try
            {
                using (var m = MemoryMappedFile.OpenExisting("MAHMSharedMemory", MemoryMappedFileRights.Read)) using (var v = m.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read))
                {
                    if (v.Capacity < 32 || v.ReadUInt32(0) != 0x4D41484D) return; long head = v.ReadUInt32(8), n = v.ReadUInt32(12), size = v.ReadUInt32(16); if (size < 1304 || n > 512) return; var name = new byte[260];
                    for (long i = 0; i < n; i++)
                    {
                        long p = head + i * size; if (p + size > v.Capacity) break; v.ReadArray(p, name, 0, 260); int z = Array.IndexOf(name, (byte)0); string t = Encoding.ASCII.GetString(name, 0, z < 0 ? 260 : z); float x = v.ReadSingle(p + 1300); if (float.IsNaN(x) || x <= 0 || x > 150) continue;
                        if (t == "CPU temperature") s.Heat = x; else if (t.StartsWith("CPU") && t.EndsWith(" temperature")) s.Hottest = Math.Max(s.Hottest, x);
                    }
                    if (s.Heat <= 0) s.Heat = s.Hottest;
                }
            }
            catch (FileNotFoundException) { } catch (UnauthorizedAccessException) { } catch (IOException) { }
        }
    }

    // ================================================================ drives
    class TaskDrive
    {
        public int No, Temp = -1, Worn = -1; public string Name = "", Bus = "", Letters = ""; public long Size; public double Busy, Read, Write, Wait, Written = -1, Loaded = -1; public long Hours = -1, Starts = -1; public List<SetDrive> Parts = new List<SetDrive>();
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeFileHandle CreateFile(string n, uint access, uint share, IntPtr sec, uint how, uint flags, IntPtr t);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool DeviceIoControl(SafeFileHandle h, uint code, byte[] i, int il, byte[] o, int ol, out int got, IntPtr ov);
        const uint QUERY = 0x2D1400, GEOMETRY = 0x700A0;
        static string Text(byte[] b, int at, int got) { if (at <= 0 || at >= got) return ""; int e = Array.IndexOf(b, (byte)0, at); if (e < 0 || e > got) e = got; return Encoding.ASCII.GetString(b, at, e - at).Trim(); }

        // Name, size and health. Asks for no rights to the contents of the drive, so it needs no administrator and cannot change anything.
        public static List<TaskDrive> Find()
        {
            var l = new List<TaskDrive>(); for (int i = 0; i < 24; i++) { var d = new TaskDrive { No = i }; if (d.Ask(true)) l.Add(d); } return l;
        }
        public bool Ask(bool all)
        {
            using (SafeFileHandle h = CreateFile(@"\\.\PhysicalDrive" + No, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
            {
                if (h.IsInvalid) return false; int got; var q = new byte[12]; var o = new byte[1024];
                if (all)
                {
                    if (!DeviceIoControl(h, QUERY, q, 12, o, o.Length, out got, IntPtr.Zero) || got < 36) return false; string maker = Text(o, BitConverter.ToInt32(o, 12), got), model = Text(o, BitConverter.ToInt32(o, 16), got); Name = model.StartsWith(maker, StringComparison.OrdinalIgnoreCase) || maker == "NVMe" ? model : (maker + " " + model).Trim();
                    int bus = BitConverter.ToInt32(o, 28); Bus = bus == 17 ? "NVMe SSD" : bus == 7 ? "USB" : bus == 11 ? "SATA" : bus == 8 ? "RAID" : bus == 12 ? "SD card" : "Drive"; if (DeviceIoControl(h, GEOMETRY, null, 0, o, o.Length, out got, IntPtr.Zero) && got >= 32) Size = BitConverter.ToInt64(o, 24);
                }
                if (Bus == "USB" || Bus == "SD card") return true;   // these boxes do not pass the question on
                Array.Clear(o, 0, o.Length); q[0] = 52; if (DeviceIoControl(h, QUERY, q, 12, o, o.Length, out got, IntPtr.Zero) && got >= 28 && BitConverter.ToInt16(o, 12) > 0) { int t = BitConverter.ToInt16(o, 26); if (t > 0 && t < 120) Temp = t; }
                if (Bus != "NVMe SSD") return true; var b = new byte[560]; Action<int, int> put = (at, v) => BitConverter.GetBytes(v).CopyTo(b, at); put(0, 50); put(8, 3); put(12, 2); put(16, 2); put(24, 40); put(28, 512);   // the drive's own health page
                if (DeviceIoControl(h, QUERY, b, b.Length, b, b.Length, out got, IntPtr.Zero) && got >= 48 + 192) { const int s = 48; Worn = b[s + 5]; Loaded = BitConverter.ToUInt64(b, s + 32) * 512000.0; Written = BitConverter.ToUInt64(b, s + 48) * 512000.0; Starts = (long)BitConverter.ToUInt64(b, s + 112); Hours = (long)BitConverter.ToUInt64(b, s + 128); if (Temp < 0) { int t = BitConverter.ToUInt16(b, s + 1) - 273; if (t > 0 && t < 120) Temp = t; } }
                return true;
            }
        }
        public void Space() { Parts = new List<SetDrive>(); foreach (string x in Letters.Split(' ').Where(x => x.Length == 2 && x[1] == ':')) try { var d = new DriveInfo(x); if (d.IsReady) Parts.Add(new SetDrive { Letter = x.ToUpperInvariant(), Label = d.VolumeLabel, Total = d.TotalSize, Free = d.TotalFreeSpace }); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        public static string Big(double b) { return b >= 1e12 ? (b / 1e12).ToString("0.0") + " TB" : (b / 1e9).ToString("0") + " GB"; }
    }

    class TaskSpace : FrameworkElement   // how full every part of the drive is
    {
        static readonly Typeface face = new Typeface(Ui.Font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal); static readonly Brush soft = Ui.B(150, 255, 255, 255); List<SetDrive> l = new List<SetDrive>(); readonly Brush full; string last = "";
        public TaskSpace(Color c) { full = Ui.B(255, c.R, c.G, c.B); } public bool Show(List<SetDrive> x) { string s = string.Join("|", x.Select(d => d.Letter + d.Label + (d.Free >> 24))); if (s == last) return false; bool more = x.Count != l.Count; last = s; l = x; Height = Math.Max(0, x.Count * 34 - 4); InvalidateVisual(); return more; }
        static FormattedText Say(string s, Brush b, double max) { return new FormattedText(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, face, 12, b, null, TextFormattingMode.Display) { MaxTextWidth = Math.Max(10, max), MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis }; }
        protected override void OnRender(DrawingContext d) { double w = ActualWidth, y = 0; if (w < 40) return; const double G = 1073741824.0; foreach (SetDrive x in l) { double used = x.Total <= 0 ? 0 : 1 - (double)x.Free / x.Total; var r = Say((x.Free / G).ToString("0") + " of " + (x.Total / G).ToString("0") + " GB free", soft, w * 0.6); d.DrawText(r, new Point(w - r.Width, y)); d.DrawText(Say(x.Letter + "  " + x.Label, Ui.White, w - r.Width - 10), new Point(0, y)); d.DrawRoundedRectangle(SetPaint.Well, null, new Rect(0, y + 22, w, 5), 2.5, 2.5); if (used > 0) d.DrawRoundedRectangle(used > 0.92 ? SetPaint.Danger : full, null, new Rect(0, y + 22, Math.Max(5, w * used), 5), 2.5, 2.5); y += 34; } }
    }

    // ================================================================ lights
    // What the person chose. Untouched = Halo leaves every light alone.
    public class LightSet { public bool On { get; set; } public string Color { get; set; } public int Mode { get; set; } public int Bright { get; set; } public int Speed { get; set; } public bool Board { get; set; } public bool Mouse { get; set; } public bool Card { get; set; } public bool Together { get; set; } public List<LightTrim> Trims { get; set; } public LightSet() { Card = true; Together = true; Trims = new List<LightTrim>(); Color = "#8AB4FF"; Bright = 100; Speed = 1; Board = true; Mouse = true; } }

    static partial class Lights   // the other half, with the workers, is in Lighting.cs
    {
        // The lighting chip on MSI boards, over USB. Read, change only effect and colour, write the same block back. The save byte stays 0, so the board itself keeps
        // what it had and shows that again after a restart. Only for the board this was checked for: another one may lay out the block differently.
        public static class Board
        {
            [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid g); [DllImport("hid.dll", SetLastError = true)] static extern bool HidD_GetFeature(SafeFileHandle h, byte[] b, int n); [DllImport("hid.dll", SetLastError = true)] static extern bool HidD_SetFeature(SafeFileHandle h, byte[] b, int n);
            [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr e, IntPtr w, int f); [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInterfaces(IntPtr s, IntPtr d, ref Guid g, int i, ref FACE o); [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr s, ref FACE d, IntPtr b, int l, out int r, IntPtr x); [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr s);
            [StructLayout(LayoutKind.Sequential)] struct FACE { public int Size; public Guid G; public int F; public IntPtr R; } [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeFileHandle CreateFile(string n, uint a, uint s, IntPtr p, uint c, uint f, IntPtr t);
            const int Len = 185, Sent = 725, Save = 184; const byte Id = 0x52; static readonly int[] zones = { 1, 11, 21, 31, 42, 53, 74, 84, 94, 104, 114, 124, 134, 174 }; const int Master = 74; static string path; public static bool Changed;
            static string Keep { get { return Path.Combine(Config.Dir, "lights-before.txt"); } }
            static string Where()
            {
                if (path != null) return path; Guid g; HidD_GetHidGuid(out g); IntPtr s = SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, 0x12); var d = new FACE(); d.Size = Marshal.SizeOf(typeof(FACE)); string found = "";
                for (int i = 0; found == "" && SetupDiEnumDeviceInterfaces(s, IntPtr.Zero, ref g, i, ref d); i++) { int n; SetupDiGetDeviceInterfaceDetail(s, ref d, IntPtr.Zero, 0, out n, IntPtr.Zero); if (n < 8) continue; IntPtr b = Marshal.AllocHGlobal(n); try { Marshal.WriteInt32(b, 8); if (SetupDiGetDeviceInterfaceDetail(s, ref d, b, n, out n, IntPtr.Zero)) { string p = Marshal.PtrToStringUni(new IntPtr(b.ToInt64() + 4)); if (p.IndexOf("vid_1462&pid_7c71", StringComparison.OrdinalIgnoreCase) >= 0) found = p; } } finally { Marshal.FreeHGlobal(b); } }
                SetupDiDestroyDeviceInfoList(s); if (found != "") path = found; return found;   // not there yet: look again next time
            }
            public static bool Here { get { return Where() != ""; } }
            static SafeFileHandle Open() { return CreateFile(path ?? Where(), 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero); }
            static byte[] Read(SafeFileHandle h) { var b = new byte[Len]; b[0] = Id; return HidD_GetFeature(h, b, Len) && Sane(b) ? b : null; }
            // A block that does not look like the one we know is never written.
            public static bool Sane(byte[] b) { if (b == null || b.Length != Len || b[0] != Id || b[Save] > 1) return false; foreach (int z in zones) if (b[z] > 39) return false; return b[53] <= 39 && b[64] <= 39; }
            static bool Write(SafeFileHandle h, byte[] b) { b[Save] = 0; if (!Sane(b)) return false; var full = new byte[Sent]; Array.Copy(b, full, Len); return HidD_SetFeature(h, full, Sent); }
            static string Id2(int z) { return z == 1 || z == 174 ? "jrgb" : z == 11 || z == 21 ? "pipe" : z == 31 ? "rain1" : z == 42 ? "rain2" : z == 53 ? "corsair" : "onboard"; }
            public static byte[] Mix(byte[] was, byte code, Func<string, Color> of, int bright, int speed, bool own)
            {
                var b = (byte[])was.Clone(); int level = Math.Max(0, Math.Min(10, (int)Math.Round(bright / 10.0))), pace = Math.Max(0, Math.Min(2, speed)); var got = new Dictionary<string, Color>();
                foreach (int z in zones) { Color c; string id = Id2(z); if (!got.TryGetValue(id, out c)) got[id] = c = of(id); b[z] = code; b[z + 1] = c.R; b[z + 2] = c.G; b[z + 3] = c.B; b[z + 4] = (byte)(level << 2 | pace); b[z + 5] = c.R; b[z + 6] = c.G; b[z + 7] = c.B; b[z + 8] = (byte)(own ? b[z + 8] & 0x7F : b[z + 8] | 0x80); if ((z == 31 || z == 42) && b[z + 10] == 0) b[z + 10] = 40; }
                b[Master + 8] |= 1; if (code > 5) { b[Master + 4] |= 0x80; b[Master + 8] |= 0x30; } else b[Master + 8] &= 0xCF; b[Save] = 0; return b;
            }
            static byte[] sent; static bool Alike(byte[] a, byte[] b) { if (a == null || b == null) return false; foreach (int z in zones) for (int i = 0; i < 4; i++) if (a[z + i] != b[z + i]) return false; return true; }
            public static bool Same() { if (sent == null) return true; if (!Here) return true; using (SafeFileHandle h = Open()) return h.IsInvalid || Alike(Read(h), sent); }
            public static string Set(byte code, Func<string, Color> of, int bright, int speed, bool own)
            {
                if (!Here) return "Not found"; using (SafeFileHandle h = Open())
                {
                    if (h.IsInvalid) { path = null; return "In use by another program"; } byte[] was = Read(h); if (was == null) return "Gave an answer Halo does not know, so nothing was sent"; if (!File.Exists(Keep)) File.WriteAllText(Keep, BitConverter.ToString(was));
                    byte[] b = Mix(was, code, of, bright, speed, own); if (!Write(h, b)) return "Did not accept the change"; Changed = true; sent = b; Thread.Sleep(20); return Alike(Read(h), b) ? "" : "Did not take the change over";
                }
            }
            public static bool Restore()
            {
                if (!Here || !File.Exists(Keep)) return true; byte[] b = File.ReadAllText(Keep).Trim().Split('-').Select(x => Convert.ToByte(x, 16)).ToArray(); if (!Sane(b)) return false; using (SafeFileHandle h = Open()) { if (h.IsInvalid || !Write(h, b)) return false; Changed = false; sent = null; return true; }
            }
            public static string Now() { if (!Here) return ""; using (SafeFileHandle h = Open()) { byte[] b = h.IsInvalid ? null : Read(h); return b == null ? "" : BitConverter.ToString(b); } }
        }

        // Logitech devices through G HUB's own library. G HUB takes over again as soon as Halo lets go.
        public static class Mouse
        {
            const string Lib = "sdk_legacy_led_x64.dll"; const CallingConvention C = CallingConvention.Cdecl; [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibrary(string f);
            [DllImport(Lib, CallingConvention = C)] [return: MarshalAs(UnmanagedType.I1)] static extern bool LogiLedInit(); [DllImport(Lib, CallingConvention = C)] [return: MarshalAs(UnmanagedType.I1)] static extern bool LogiLedSetTargetDevice(int t); [DllImport(Lib, CallingConvention = C)] [return: MarshalAs(UnmanagedType.I1)] static extern bool LogiLedSetLighting(int r, int g, int b);
            [DllImport(Lib, CallingConvention = C)] [return: MarshalAs(UnmanagedType.I1)] static extern bool LogiLedPulseLighting(int r, int g, int b, int ms, int gap); [DllImport(Lib, CallingConvention = C)] [return: MarshalAs(UnmanagedType.I1)] static extern bool LogiLedFlashLighting(int r, int g, int b, int ms, int gap); [DllImport(Lib, CallingConvention = C)] [return: MarshalAs(UnmanagedType.I1)] static extern bool LogiLedStopEffects(); [DllImport(Lib, CallingConvention = C)] static extern void LogiLedShutdown();
            static bool loaded, held; static string file;
            static string Where() { if (file == null) { file = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Classes\CLSID\{a6519e67-7632-4375-afdf-caa889744403}\ServerBinary", "", "") as string ?? ""; if (!File.Exists(file) || !file.EndsWith(Lib, StringComparison.OrdinalIgnoreCase)) file = ""; } return file; }
            public static bool Here { get { return Where() != ""; } }
            static bool Hold() { if (held) return true; if (!Here) return false; if (!loaded) loaded = LoadLibrary(file) != IntPtr.Zero; if (!loaded || !LogiLedInit()) return false; Thread.Sleep(700); LogiLedSetTargetDevice(6); return held = true; }   // it needs a moment to find the devices
            static int P(byte x, int bright) { return (int)Math.Round(x / 255.0 * bright); }
            public static bool Set(Color c, int bright) { return held && LogiLedSetLighting(P(c.R, bright), P(c.G, bright), P(c.B, bright)); }
            public static string Go(int mode, Color c, int bright, int speed)
            {
                if (!Here) return "Needs Logitech G HUB"; if (!Hold()) return "G HUB is not running"; if (mode != 0) LogiLedStopEffects(); int r = P(c.R, bright), g = P(c.G, bright), b = P(c.B, bright), ms = speed == 0 ? 2600 : speed == 1 ? 1500 : 800; bool ok = mode == 1 || mode == 3 ? LogiLedPulseLighting(r, g, b, 0, ms / 10) : mode == 2 ? LogiLedFlashLighting(r, g, b, 0, ms / 2) : LogiLedSetLighting(r, g, b);
                if (!ok) { Leave(); return "G HUB refused. Check that games may control the lighting there"; } return "";
            }
            public static void Leave() { if (!held) return; held = false; LogiLedStopEffects(); LogiLedShutdown(); }
        }
    }

    // Every colour in one field: left to right the colour, downwards paler until white.
    class LightField : FrameworkElement
    {
        double x, y; bool drag; readonly Action<Color, bool> pick; static readonly Brush hues = Hues(), pale = Pale(); static readonly Pen ring = new Pen(Brushes.White, 2.5), dark = new Pen(Ui.B(90, 0, 0, 0), 1);
        static Brush Hues() { var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) }; for (int i = 0; i <= 12; i++) g.GradientStops.Add(new GradientStop(Of(i * 30, 1), i / 12.0)); g.Freeze(); return g; } static Brush Pale() { var g = new LinearGradientBrush(Color.FromArgb(0, 255, 255, 255), Colors.White, 90); g.Freeze(); return g; }
        public LightField(Color c, Action<Color, bool> to) { pick = to; Height = 132; Cursor = Cursors.Cross; Focusable = true; FocusVisualStyle = null; Put(c); }
        public void Put(Color c) { if (drag) return; double max = Math.Max(c.R, Math.Max(c.G, c.B)), min = Math.Min(c.R, Math.Min(c.G, c.B)), d = max - min, h = d == 0 ? x * 360 : max == c.R ? 60 * ((c.G - c.B) / d) : max == c.G ? 60 * ((c.B - c.R) / d + 2) : 60 * ((c.R - c.G) / d + 4); if (h < 0) h += 360; x = h / 360; y = max == 0 ? 0 : min / max; InvalidateVisual(); }
        public static Color Of(double hue, double strong) { hue = (hue % 360 + 360) % 360; double f = hue / 60, t = 1 - Math.Abs(f % 2 - 1), r = 0, g = 0, b = 0; if (f < 1) { r = 1; g = t; } else if (f < 2) { r = t; g = 1; } else if (f < 3) { g = 1; b = t; } else if (f < 4) { g = t; b = 1; } else if (f < 5) { r = t; b = 1; } else { r = 1; b = t; } Func<double, byte> z = v => (byte)Math.Round(255 * (1 - strong + strong * v)); return Color.FromRgb(z(r), z(g), z(b)); }
        public static Color Parse(string s) { try { return (Color)ColorConverter.ConvertFromString(s); } catch (FormatException) { return Color.FromRgb(138, 180, 255); } } public static string Hex(Color c) { return "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2"); }
        void Go(Point p, bool done) { x = Ui.Clamp(p.X / Math.Max(1, ActualWidth), 0, 1); y = Ui.Clamp(p.Y / Math.Max(1, ActualHeight), 0, 1); InvalidateVisual(); pick(Of(x * 359.99, 1 - y), done); }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { e.Handled = true; Focus(); drag = CaptureMouse(); Go(e.GetPosition(this), false); } protected override void OnMouseMove(MouseEventArgs e) { if (drag) Go(e.GetPosition(this), false); } protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (!drag) return; e.Handled = true; Point p = e.GetPosition(this); drag = false; ReleaseMouseCapture(); Go(p, true); } protected override void OnLostMouseCapture(MouseEventArgs e) { drag = false; }
        protected override void OnKeyDown(KeyEventArgs e) { double dx = e.Key == Key.Right ? 0.02 : e.Key == Key.Left ? -0.02 : 0, dy = e.Key == Key.Down ? 0.05 : e.Key == Key.Up ? -0.05 : 0; if (dx == 0 && dy == 0) return; e.Handled = true; Go(new Point((x + dx) * ActualWidth, (y + dy) * ActualHeight), true); }
        protected override void OnRender(DrawingContext d) { double w = ActualWidth, h = ActualHeight; var r = new Rect(0, 0, w, h); d.DrawRoundedRectangle(hues, null, r, 9, 9); d.DrawRoundedRectangle(pale, null, r, 9, 9); var p = new Point(Ui.Clamp(x * w, 9, Math.Max(9, w - 9)), Ui.Clamp(y * h, 9, h - 9)); d.DrawEllipse(null, dark, p, 9.5, 9.5); d.DrawEllipse(new SolidColorBrush(Of(x * 359.99, 1 - y)), ring, p, 8, 8); }
    }
}

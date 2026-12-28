using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace Halo
{
    class PartInfo { public int No; public long From, Size; public string Kind = "", Volume = "", Letter = "", Label = "", Format = ""; public long Total, Free; public bool Gap, System, Locked; }
    class DiskInfo { public int No; public string Name = "", Bus = "", Style = ""; public long Size; public int Worn = -1, Temp = -1; public List<PartInfo> Parts = new List<PartInfo>(); }

    // Which disks there are and how they are divided. Needs no administrator, and never opens a disk for writing.
    static class DiskWork
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeFileHandle CreateFileW(string n, uint access, uint share, IntPtr sec, uint how, uint flags, IntPtr t);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool DeviceIoControl(SafeFileHandle h, uint code, IntPtr i, int il, [Out] byte[] o, int ol, out int got, IntPtr ov);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr FindFirstVolumeW(StringBuilder s, int n);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool FindNextVolumeW(IntPtr h, StringBuilder s, int n);
        [DllImport("kernel32.dll")] static extern bool FindVolumeClose(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool GetVolumePathNamesForVolumeNameW(string v, [Out] char[] s, int n, out int need);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool GetVolumeInformationW(string root, StringBuilder label, int n, out uint serial, out uint most, out uint flags, StringBuilder fs, int m);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool GetDiskFreeSpaceExW(string root, out long mine, out long total, out long free);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool GetVolumeNameForVolumeMountPointW(string at, StringBuilder v, int n);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetVolumeMountPointW(string at, string volume);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool DeleteVolumeMountPointW(string at);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetVolumeLabelW(string root, string label);
        [DllImport("kernel32.dll")] static extern uint SetErrorMode(uint m);

        class Vol { public string Name = "", Letter = "", Label = "", Format = ""; public int Disk = -1, Part = -1; public long Total, Free; public bool Locked; }
        static List<Vol> Volumes()
        {
            var l = new List<Vol>(); var s = new StringBuilder(260); IntPtr h = FindFirstVolumeW(s, s.Capacity); if (h == new IntPtr(-1)) return l; try { do { l.Add(new Vol { Name = s.ToString() }); } while (FindNextVolumeW(h, s, s.Capacity)); } finally { FindVolumeClose(h); }
            foreach (Vol v in l)
            {
                using (SafeFileHandle f = CreateFileW(v.Name.TrimEnd('\\'), 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero)) { var o = new byte[12]; int got; if (!f.IsInvalid && DeviceIoControl(f, 0x2D1080, IntPtr.Zero, 0, o, 12, out got, IntPtr.Zero) && got >= 12 && BitConverter.ToInt32(o, 0) == 7) { v.Disk = BitConverter.ToInt32(o, 4); v.Part = BitConverter.ToInt32(o, 8); } }
                var names = new char[2048]; int need; if (GetVolumePathNamesForVolumeNameW(v.Name, names, names.Length, out need)) foreach (string p in new string(names, 0, Math.Min(Math.Max(0, need), names.Length)).Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries)) if (p.Length == 3 && p[1] == ':') v.Letter = p.Substring(0, 1).ToUpperInvariant(); if (v.Disk < 0) continue;
                uint a, b, c; var label = new StringBuilder(261); var fs = new StringBuilder(261); if (GetVolumeInformationW(v.Name, label, 261, out a, out b, out c, fs, 261)) { v.Label = label.ToString(); v.Format = fs.ToString(); long mine, total, free; if (GetDiskFreeSpaceExW(v.Name, out mine, out total, out free)) { v.Total = total; v.Free = free; } } else v.Locked = true;
            }
            return l;
        }
        internal static readonly Dictionary<string, string> Kinds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { { "c12a7328-f81f-11d2-ba4b-00a0c93ec93b", "Start-up files" }, { "e3c9e316-0b5c-4db8-817d-f92df00215ae", "Kept free by Windows" }, { "ebd0a0a2-b9e5-4433-87c0-68b6b72699c7", "Files" }, { "de94bba4-06d1-4d40-a16a-bfd50179d6ac", "Recovery" }, { "0fc63daf-8483-4772-8e79-3d69d8477de4", "Linux" }, { "0657fd6d-a4ab-43c4-84e5-0933c84b4f4f", "Linux swap" }, { "e75caf8f-f680-4cee-afa3-b001e56efc2d", "Storage space" }, { "5808c8aa-7e8f-42e0-85d2-e1e90434cfb3", "Dynamic disk" }, { "af9b60a0-1431-4f62-bc68-3311714a69ad", "Dynamic disk" }, { "48465300-0000-11aa-aa11-00306543ecac", "Mac" }, { "7c3457ef-0000-11aa-aa11-00306543ecac", "Mac" } };
        static string Mbr(byte t) { return t == 7 || t == 6 || t == 0xB || t == 0xC || t == 0xE || t == 4 || t == 1 ? "Files" : t == 0x27 ? "Recovery" : t == 0xEF ? "Start-up files" : t == 0x83 ? "Linux" : t == 0x82 ? "Linux swap" : t == 0x42 ? "Dynamic disk" : "Something else"; }
        // The table of a disk, as Windows gives it. Room of more than 8 MB that nothing uses is shown as well.
        internal static List<PartInfo> Layout(byte[] o, int got, long size, out string style)
        {
            var l = new List<PartInfo>(); style = ""; if (got < 48) return l; int kind = BitConverter.ToInt32(o, 0), n = BitConverter.ToInt32(o, 4); style = kind == 1 ? "GPT" : kind == 0 ? "MBR" : "Not prepared";
            for (int i = 0; i < n && 48 + (i + 1) * 144 <= got; i++) { int p = 48 + i * 144; long from = BitConverter.ToInt64(o, p + 8), len = BitConverter.ToInt64(o, p + 16); int no = BitConverter.ToInt32(o, p + 24); if (len <= 0) continue; if (kind == 0 && (o[p + 32] == 0 || o[p + 32] == 5 || o[p + 32] == 0xF)) continue; string k; if (kind == 1) { var g = new byte[16]; Array.Copy(o, p + 32, g, 0, 16); string id = new Guid(g).ToString(); if (!Kinds.TryGetValue(id, out k)) k = "Something else"; } else k = Mbr(o[p + 32]); l.Add(new PartInfo { No = no, From = from, Size = len, Kind = k }); }
            l = l.OrderBy(x => x.From).ToList(); var all = new List<PartInfo>(); long at = 0; const long least = 8 << 20; Action<long> gap = to => { if (to - at > least) all.Add(new PartInfo { Gap = true, From = at, Size = to - at, Kind = "Not used" }); }; foreach (PartInfo x in l) { gap(x.From); all.Add(x); at = Math.Max(at, x.From + x.Size); } gap(size); return all;
        }
        public static List<DiskInfo> Read()
        {
            uint was = SetErrorMode(0x8001); try
            {
                var vols = Volumes(); string sys = Environment.GetFolderPath(Environment.SpecialFolder.Windows).Substring(0, 1).ToUpperInvariant(); var o = new List<DiskInfo>();
                foreach (TaskDrive t in TaskDrive.Find())
                {
                    var d = new DiskInfo { No = t.No, Name = t.Name, Bus = t.Bus, Size = t.Size, Worn = t.Worn, Temp = t.Temp }; using (SafeFileHandle h = CreateFileW(@"\\.\PhysicalDrive" + t.No, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero)) { var b = new byte[48 + 144 * 132]; int got; if (!h.IsInvalid && DeviceIoControl(h, 0x70050, IntPtr.Zero, 0, b, b.Length, out got, IntPtr.Zero)) d.Parts = Layout(b, got, d.Size, out d.Style); }
                    foreach (PartInfo p in d.Parts.Where(p => !p.Gap)) { Vol v = vols.Find(x => x.Disk == d.No && x.Part == p.No); if (v == null) continue; p.Volume = v.Name; p.Letter = v.Letter; p.Label = v.Label; p.Format = v.Format; p.Total = v.Total; p.Free = v.Free; p.Locked = v.Locked && p.Kind == "Files"; p.System = v.Letter == sys; }
                    foreach (Vol v in vols.Where(x => x.Disk == d.No && !d.Parts.Exists(p => p.Volume == x.Name))) d.Parts.Add(new PartInfo { No = v.Part, Size = v.Total > 0 ? v.Total : d.Size, Kind = "Files", Volume = v.Name, Letter = v.Letter, Label = v.Label, Format = v.Format, Total = v.Total, Free = v.Free, System = v.Letter == sys }); if (d.Parts.Count > 1 && d.Parts[0].Gap && d.Parts[0].Size >= d.Size - (8 << 20)) d.Parts.RemoveAt(0); o.Add(d);   // a stick without a table
                }
                return o;
            }
            finally { SetErrorMode(was); }
        }

        // ---- letter and name; the only two things Halo changes about a disk
        internal static bool GoodVolume(string v) { return v != null && Regex.IsMatch(v, @"\A\\\\\?\\Volume\{[0-9a-fA-F-]{36}\}\\\z"); }
        // null: the letter may change. Else why not.
        public static string Fixed(string letter)
        {
            if (string.IsNullOrEmpty(letter)) return null; string l = letter.ToUpperInvariant(); foreach (string p in new[] { Environment.GetFolderPath(Environment.SpecialFolder.Windows), Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Config.Dir }) if (p != "" && p.Substring(0, 1).ToUpperInvariant() == l) return "Windows, your own files or Halo are on this drive, so its letter stays.";
            try { using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management")) { var files = k == null ? null : k.GetValue("ExistingPageFiles") as string[]; if (files != null && files.Any(f => f.ToUpperInvariant().Contains("\\" + l + ":\\"))) return "Windows keeps a part of its memory on this drive, so its letter stays."; } } catch (System.Security.SecurityException) { } return null;
        }
        public static List<string> Letters() { uint used = 0; foreach (string s in Environment.GetLogicalDrives()) used |= 1u << (char.ToUpperInvariant(s[0]) - 'A'); return Enumerable.Range(2, 24).Where(i => (used & 1u << i) == 0).Select(i => ((char)('A' + i)).ToString()).ToList(); }
        static string LetterOf(string volume) { foreach (string s in Environment.GetLogicalDrives()) { var b = new StringBuilder(60); if (GetVolumeNameForVolumeMountPointW(s.Substring(0, 2) + "\\", b, 60) && b.ToString().Equals(volume, StringComparison.OrdinalIgnoreCase)) return s.Substring(0, 1).ToUpperInvariant(); } return ""; }
        // letter: "" takes it away.
        public static int Letter(string volume, string letter)
        {
            if (!GoodVolume(volume) || !Regex.IsMatch(letter, @"\A[C-Z]?\z")) return ToolWork.Refused; string old = LetterOf(volume); if (old == letter) return 0; if (Fixed(old) != null || letter != "" && !Letters().Contains(letter)) return ToolWork.Refused;
            if (old != "" && !DeleteVolumeMountPointW(old + ":\\")) return Marshal.GetLastWin32Error(); if (letter == "" || SetVolumeMountPointW(letter + ":\\", volume)) return 0; int e = Marshal.GetLastWin32Error(); if (old != "") SetVolumeMountPointW(old + ":\\", volume); return e == 0 ? 1 : e;
        }
        // null: good
        public static string BadLabel(string s, string format) { bool fat = (format ?? "").StartsWith("FAT", StringComparison.OrdinalIgnoreCase); int most = fat || (format ?? "").Equals("exFAT", StringComparison.OrdinalIgnoreCase) ? 11 : 32; return s.Length > most ? "At most " + most + " characters." : s.Any(char.IsControl) || (fat ? s.IndexOfAny("*?/\\|.,;:+=<>[]\"".ToCharArray()) >= 0 : s.IndexOfAny("*?/\\|:<>\"".ToCharArray()) >= 0) ? "That name has a character a drive cannot have." : null; }
        public static int Label(string volume, string label) { if (!GoodVolume(volume) || BadLabel(label, "") != null) return ToolWork.Refused; string at = LetterOf(volume); return SetVolumeLabelW(at == "" ? volume : at + ":\\", label == "" ? null : label) ? 0 : Marshal.GetLastWin32Error(); }
    }

    // Folders that others in the network can open.
    class ShareInfo { public string Name = "", Path = "", Note = ""; public bool Hidden; public uint Kind; }
    static class Shares
    {
        [DllImport("netapi32.dll", CharSet = CharSet.Unicode)] static extern int NetShareEnum(string pc, int level, out IntPtr b, int most, out int read, out int all, ref int go); [DllImport("netapi32.dll")] static extern int NetApiBufferFree(IntPtr b);
        public static List<ShareInfo> Read()
        {
            var l = new List<ShareInfo>(); IntPtr b; int read, all, go = 0, e = NetShareEnum(null, 1, out b, -1, out read, out all, ref go); if (e == 2114) return l; if (e != 0) throw new Win32Exception(e); try { for (int i = 0; i < read; i++) { IntPtr p = IntPtr.Add(b, i * 24); uint t = unchecked((uint)Marshal.ReadInt32(p, 8)); string n = Marshal.PtrToStringUni(Marshal.ReadIntPtr(p)) ?? ""; l.Add(new ShareInfo { Name = n, Kind = t & 0xFF, Hidden = (t & 0x80000000) != 0 || n.EndsWith("$"), Note = Marshal.PtrToStringUni(Marshal.ReadIntPtr(p, 16)) ?? "" }); } } finally { NetApiBufferFree(b); }
            try { using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\LanmanServer\Shares")) foreach (ShareInfo s in l) { var v = k == null ? null : k.GetValue(s.Name) as string[]; string p = v == null ? null : v.FirstOrDefault(x => x.StartsWith("Path=", StringComparison.OrdinalIgnoreCase)); if (p != null) s.Path = p.Substring(5); else if (s.Name.Length == 2 && s.Name[1] == '$') s.Path = s.Name[0] + ":\\"; } } catch (System.Security.SecurityException) { } return l;
        }
    }
}

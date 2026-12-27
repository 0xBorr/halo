using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Halo
{
    // One thing in a folder, as Windows lists it. Nothing is opened for this, so files that only exist in the cloud stay there.
    struct Ent
    {
        public string Name; public uint Attr, Tag; public long Size; public DateTime Write, Made;
        public bool Dir { get { return (Attr & 0x10) != 0; } }
        public bool Cloud { get { return (Attr & 0x400) != 0 && (Tag & 0xFFFF0FFF) == 0x9000001A; } }          // OneDrive and the like: an ordinary file or folder
        public bool Link { get { return (Attr & 0x400) != 0 && !Cloud; } }                                        // junctions, symbolic links and everything unknown: never followed
        public bool Away { get { return (Attr & (0x400000 | 0x40000 | 0x1000)) != 0; } }                          // the contents are not on this PC
    }

    // What was cleared.
    class Swept { public long Bytes; public int Files, Busy; public void Add(Swept o) { Bytes += o.Bytes; Files += o.Files; Busy += o.Busy; } }

    static class CleanDisk
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct FIND { public uint Attr; public uint MadeL, MadeH, SeenL, SeenH, WriteL, WriteH, SizeH, SizeL, Tag, R1; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)] public string Short; }
        [StructLayout(LayoutKind.Sequential)] struct BASIC { public long Made, Seen, Write, Change; public uint Attr, Pad; }
        [StructLayout(LayoutKind.Sequential)] struct STANDARD { public long Alloc, End; public uint Links; public byte Gone, Dir; public ushort Pad; }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr FindFirstFileExW(string p, int level, out FIND f, int op, IntPtr no, int flags);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool FindNextFileW(IntPtr h, out FIND f);
        [DllImport("kernel32.dll")] static extern bool FindClose(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeFileHandle CreateFileW(string p, uint access, uint share, IntPtr sec, uint how, uint flags, IntPtr t);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern uint GetFinalPathNameByHandleW(SafeFileHandle h, StringBuilder b, uint n, uint flags);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetFileInformationByHandleEx(SafeFileHandle h, int what, out BASIC b, int size);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetFileInformationByHandleEx(SafeFileHandle h, int what, out STANDARD b, int size);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool SetFileInformationByHandle(SafeFileHandle h, int what, ref int gone, int size);

        static DateTime Time(uint hi, uint lo) { long t = (long)hi << 32 | lo; try { return DateTime.FromFileTimeUtc(t); } catch (ArgumentOutOfRangeException) { return DateTime.UtcNow; } }
        // Everything in a folder; empty when it cannot be read.
        public static List<Ent> List(string dir)
        {
            bool ok; return List(dir, out ok);
        }
        public static List<Ent> List(string dir, out bool ok)
        {
            var l = new List<Ent>(); FIND f; IntPtr h = FindFirstFileExW(Fp.Join(Fp.Long(dir), "*"), 1, out f, 0, IntPtr.Zero, 2); ok = h != new IntPtr(-1); if (!ok) return l;
            try { do { if (f.Name == "." || f.Name == "..") continue; l.Add(new Ent { Name = f.Name, Attr = f.Attr, Tag = f.Tag, Size = (long)f.SizeH << 32 | f.SizeL, Write = Time(f.WriteH, f.WriteL), Made = Time(f.MadeH, f.MadeL) }); } while (FindNextFileW(h, out f)); } finally { FindClose(h); }
            return l;
        }
        // The size of a folder on this PC. Links are not followed; files that only exist in the cloud count as nothing.
        public static Swept Size(string dir, Func<bool> stop) { return Size(dir, null, stop); }
        public static Swept Size(string dir, DateTime? before, Func<bool> stop)
        {
            var s = new Swept(); uint a = Fp.Attr(dir); if (a == Fp.None || (a & 0x400) != 0) return s; var todo = new Stack<string>(); todo.Push(dir);
            while (todo.Count > 0) { if (stop != null && stop()) break; string d = todo.Pop(); foreach (Ent e in List(d)) { if (e.Link) continue; if (e.Dir) { todo.Push(Fp.Join(d, e.Name)); continue; } if (e.Away || before != null && !Old(e.Write, e.Made, before.Value)) continue; s.Bytes += e.Size; s.Files++; } }
            return s;
        }
        internal static bool Old(DateTime write, DateTime made, DateTime before) { return write < before && made < before; }

        // ---- really deleting: only for temporary files and caches
        // Every folder on the way stays open without letting anybody rename or replace it, and each file is judged by the handle that deletes it.
        // So a folder that is swapped for a link halfway leads nowhere else.
        const uint Del = 0x10000, Look = 0x80, Read = 1, Wait = 0x100000, Asis = 0x02200000;   // open the link itself, also folders
        static string Real(SafeFileHandle h) { var b = new StringBuilder(32768); uint n = GetFinalPathNameByHandleW(h, b, 32768, 0); return n == 0 || n >= 32768 ? null : b.ToString(); }
        static SafeFileHandle Open(string p, uint access, uint share) { return CreateFileW(Fp.Long(p), access, share, IntPtr.Zero, 3, Asis, IntPtr.Zero); }
        static SafeFileHandle Hold(string dir, string real, out bool mayGo)
        {
            mayGo = true; var h = Open(dir, Del | Look | Read | Wait, 3); if (h.IsInvalid) { mayGo = false; h.Dispose(); h = Open(dir, Look | Read | Wait, 3); } if (h.IsInvalid) { h.Dispose(); return null; }
            BASIC b; string r = Real(h); if (GetFileInformationByHandleEx(h, 0, out b, 40) && (b.Attr & 0x10) != 0 && (b.Attr & 0x400) == 0 && r != null && r.Equals(real, StringComparison.OrdinalIgnoreCase)) return h; h.Dispose(); return null;
        }
        // Clears a folder out; the folder itself stays. before: only what nobody made or changed since. want: which files, null = all.
        public static Swept Clear(string dir, DateTime? before, Func<string, bool> want, Func<bool> stop)
        {
            var s = new Swept(); if (string.IsNullOrEmpty(dir) || Fp.Odd(dir) || Fp.Parent(dir) == null || !Fp.Exists(dir)) return s; string real = Fp.Long(Fp.Full(Fp.Trim(dir))); bool go; using (var h = Hold(dir, real, out go)) { if (h != null) Inside(real, before, want, stop, s, 0); } return s;
        }
        static void Inside(string real, DateTime? before, Func<string, bool> want, Func<bool> stop, Swept s, int deep)
        {
            foreach (Ent e in List(real))
            {
                if (stop != null && stop()) return; if (e.Link || e.Cloud) continue; string p = Fp.Join(real, e.Name); if (Fp.Odd(e.Name)) continue;
                if (!e.Dir) { if (want != null && !want(e.Name)) continue; if (before != null && !Old(e.Write, e.Made, before.Value)) continue; File(p, before, s); continue; }
                if (deep > 60) continue; bool go; using (var h = Hold(p, p, out go)) { if (h == null) continue; Inside(p, before, want, stop, s, deep + 1); if (go && want == null && (before == null || Old(e.Write, e.Made, before.Value))) { int one = 1; SetFileInformationByHandle(h, 4, ref one, 1); } }   // a folder that is not empty refuses
            }
        }
        // One file, unless somebody has it open.
        public static bool File(string real, DateTime? before, Swept s)
        {
            using (var h = Open(real, Del | Look, 0))
            {
                if (h.IsInvalid) { if (Marshal.GetLastWin32Error() != 2) s.Busy++; return false; } BASIC b; STANDARD z; if (!GetFileInformationByHandleEx(h, 0, out b, 40) || !GetFileInformationByHandleEx(h, 1, out z, 24)) return false;
                string r = Real(h); if ((b.Attr & (0x10 | 0x400)) != 0 || r == null || !r.Equals(Fp.Long(real), StringComparison.OrdinalIgnoreCase)) return false; if (before != null && !(b.Write < before.Value.ToFileTimeUtc() && b.Made < before.Value.ToFileTimeUtc())) return false;
                int one = 1; if (!SetFileInformationByHandle(h, 4, ref one, 1)) { s.Busy++; return false; } s.Files++; if (z.Links <= 1) s.Bytes += z.Alloc; return true;
            }
        }
    }

    // Says which folders may never be offered for removal. Every answer is a reason, or null when it is fine.
    class PathGuard
    {
        public readonly List<string> Never = new List<string>(), Closed = new List<string>(), Roots = new List<string>(); public string Home = ""; public string AppData = "";   // Never: these and everything above them. Closed: these and everything in them.
        internal static readonly string[] Common = { "microsoft", "common files", "common", "windowsapps", "packages", "package cache", "programs", "google", "adobe", "apple", "apple inc", "nvidia corporation", "nvidia", "intel", "amd", "temp", "local", "roaming", "locallow", "data", "games", "steam", "steamlibrary", "epic games", "mozilla", "java", "drivers", "windows", "users", "public", "default", "applications", "apps", "tools", "utilities", "system", "start menu", "cache", "config", "backup" };
        static PathGuard real; public static PathGuard Real { get { return real ?? (real = Make()); } }
        static PathGuard Make()
        {
            var g = new PathGuard(); Func<Environment.SpecialFolder, string> at = f => { try { return Fp.Trim(Environment.GetFolderPath(f, Environment.SpecialFolderOption.DoNotVerify)); } catch { return ""; } };
            foreach (Environment.SpecialFolder f in Enum.GetValues(typeof(Environment.SpecialFolder))) { string p = at(f); if (p != "") g.Never.Add(p); }
            string local = at(Environment.SpecialFolder.LocalApplicationData), roam = at(Environment.SpecialFolder.ApplicationData), data = at(Environment.SpecialFolder.CommonApplicationData), pf = at(Environment.SpecialFolder.ProgramFiles), pf86 = at(Environment.SpecialFolder.ProgramFilesX86); g.Home = at(Environment.SpecialFolder.UserProfile); g.AppData = Fp.Parent(local) ?? "";
            g.Never.Add(local + "\\Programs"); g.Never.Add(local + "\\Temp"); g.Never.Add(g.AppData + "\\LocalLow"); g.Never.Add(SetClean.Downloads()); if (g.Home != "") g.Never.Add(Fp.Parent(g.Home) ?? g.Home);
            g.Closed.Add(at(Environment.SpecialFolder.Windows)); foreach (string r in new[] { pf, pf86 }) if (r != "") foreach (string n in new[] { "WindowsApps", "ModifiableWindowsApps", "Common Files", "Windows Defender", "Windows Defender Advanced Threat Protection", "Windows NT", "Windows Security", "Internet Explorer", "Microsoft\\EdgeWebView", "Reference Assemblies", "dotnet" }) g.Closed.Add(r + "\\" + n);
            foreach (string r in new[] { data, local, roam, g.AppData + "\\LocalLow" }) if (r != "") foreach (string n in new[] { "Microsoft", "Packages", "Package Cache", "Temp", "Windows" }) g.Closed.Add(r + "\\" + n);
            foreach (Environment.SpecialFolder f in new[] { Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.MyPictures, Environment.SpecialFolder.MyMusic, Environment.SpecialFolder.MyVideos, Environment.SpecialFolder.CommonDocuments }) { string p = at(f); if (p != "") g.Closed.Add(p); } g.Closed.Add(SetClean.Downloads()); g.Closed.Add(Fp.Trim(Config.Dir));
            foreach (string v in new[] { "OneDrive", "OneDriveConsumer", "OneDriveCommercial" }) { string p = Environment.GetEnvironmentVariable(v); if (!string.IsNullOrEmpty(p)) g.Closed.Add(p); }
            g.Closed.RemoveAll(string.IsNullOrEmpty); g.Never.RemoveAll(string.IsNullOrEmpty); g.Roots.AddRange(new[] { pf, pf86, data, local, local + "\\Programs", roam, g.AppData + "\\LocalLow" }.Where(x => x != "" && x != "\\Programs").Distinct(StringComparer.OrdinalIgnoreCase)); return g;
        }
        // Cleans up a path from the registry: quotes, slashes, variables. null when it is not a plain folder on a drive.
        public static string Tidy(string p)
        {
            p = Environment.ExpandEnvironmentVariables(p ?? "").Trim().Trim('"').Trim().Replace('/', '\\'); if (p.Length < 3 || p[1] != ':' || p[2] != '\\' || !char.IsLetter(p[0])) return null; if (p.IndexOfAny("*?\"<>|".ToCharArray()) >= 0 || p.IndexOf(':', 2) >= 0) return null;
            while (p.IndexOf("\\\\", StringComparison.Ordinal) >= 0) p = p.Replace("\\\\", "\\"); foreach (string s in p.Split('\\')) if (s == ".." || s == ".") return null; return Fp.Trim(p);
        }
        // others: folders of every other program that is still installed, with its name.
        public string Why(string path, IEnumerable<KeyValuePair<string, string>> others)
        {
            string p = Tidy(path); if (p == null) return "Not an ordinary folder on this PC"; if (Fp.Odd(p)) return "Windows cannot handle this name safely"; p = Fp.Trim(Fp.Full(p)); if (Fp.Parent(p) == null) return "This is a whole drive"; if (Fp.Kind(p) != 3) return "Not on a drive inside this PC";
            foreach (string n in Never) if (Fp.Under(n, p)) return "Windows needs this folder"; foreach (string c in Closed) if (Fp.Under(p, c) || Fp.Under(c, p)) return "This folder is used by Windows, Halo or your own files"; if (Home != "" && Fp.Under(p, Home) && !Fp.Under(p, AppData)) return "This folder is among your own files";
            string dad = Fp.Parent(p), name = Fp.Name(p).ToLowerInvariant(); if (Common.Contains(name) && (Fp.Parent(dad) == null || Roots.Any(r => Fp.Same(r, dad)))) return "This folder is shared by several programs";
            if (others != null) foreach (var o in others) { string q = Tidy(o.Key); if (q == null) continue; q = Fp.Full(q); if (Fp.Under(p, q) || Fp.Under(q, p)) return "Also used by " + o.Value; }
            for (string x = p; x != null; x = Fp.Parent(x)) { uint a = Fp.Attr(x); if (a != Fp.None && (a & 0x400) != 0) return "This folder leads to another place"; } return null;
        }
    }
}

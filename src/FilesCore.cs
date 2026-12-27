using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Halo
{
    // Path text helpers. System.IO.Path is avoided on purpose: it throws on long paths and on some legal names.
    public static class Fp
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern uint GetFileAttributesW(string p);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern uint GetDriveTypeW(string p);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern uint GetLongPathNameW(string a, StringBuilder b, uint n);
        [DllImport("kernel32.dll")] static extern bool SetThreadErrorMode(uint m, out uint old);
        public const uint None = 0xFFFFFFFF;

        public static void Quiet() { uint o; SetThreadErrorMode(0x8001, out o); }   // no "insert a disk" boxes from this thread
        public static string Long(string p) { return p.StartsWith("\\\\?\\") ? p : p.StartsWith("\\\\") ? "\\\\?\\UNC\\" + p.Substring(2) : "\\\\?\\" + p; }
        public static string Join(string d, string n) { return d.EndsWith("\\") ? d + n : d + "\\" + n; }
        public static string Trim(string p) { return p.Length > 3 ? p.TrimEnd('\\') : p; }
        public static string Parent(string p)
        {
            p = Trim(p); if (p.Length <= 3) return null; int i = p.LastIndexOf('\\'); if (i < 0) return null;
            if (p.StartsWith("\\\\")) { int s = p.IndexOf('\\', 2); return s < 0 || i <= s ? null : p.Substring(0, i); }
            return i == 2 ? p.Substring(0, 3) : p.Substring(0, i);
        }
        public static string Name(string p) { p = Trim(p); int i = p.LastIndexOf('\\'); return p.Length <= 3 || i < 0 ? p.TrimEnd('\\') : p.Substring(i + 1); }
        public static string Ext(string n) { int i = n.LastIndexOf('.'); return i < 0 || i == n.Length - 1 ? "" : n.Substring(i).ToLowerInvariant(); }
        public static bool Same(string a, string b) { return a != null && b != null && string.Equals(Trim(a), Trim(b), StringComparison.OrdinalIgnoreCase); }
        public static bool Under(string child, string dir) { return child != null && dir != null && (Same(child, dir) || child.StartsWith(dir.EndsWith("\\") ? dir : dir + "\\", StringComparison.OrdinalIgnoreCase)); }
        public static uint Attr(string p) { return GetFileAttributesW(Long(p)); }           // touches the disk: never on the UI thread
        public static bool Exists(string p) { return Attr(p) != None; }
        public static string Root(string p) { if (p.StartsWith("\\\\")) { int s = p.IndexOf('\\', 2); if (s < 0) return p; int e = p.IndexOf('\\', s + 1); return e < 0 ? p : p.Substring(0, e); } return p.Length >= 2 && p[1] == ':' ? char.ToUpperInvariant(p[0]) + ":\\" : p; }
        public static uint Kind(string p) { return p.StartsWith("\\\\") ? 4 : GetDriveTypeW(Root(p)); }   // 2 removable, 3 fixed, 4 network, 5 disc
        public static string Full(string p) { var b = new StringBuilder(32768); uint n = GetLongPathNameW(Long(p), b, 32768); if (n == 0 || n >= 32768) return p; string s = b.ToString(); return s.StartsWith("\\\\?\\UNC\\") ? "\\\\" + s.Substring(8) : s.StartsWith("\\\\?\\") ? s.Substring(4) : s; }
        // Windows silently drops dots and spaces at the end of a name, so "a." would act on "a". Such items are only listed, never changed.
        public static bool Odd(string p) { foreach (string s in p.Split('\\')) if (s.Length > 0 && s != "?" && (s[s.Length - 1] == '.' || s[s.Length - 1] == ' ')) return true; return false; }
        // What somebody typed or pasted in the path field, or null.
        public static string Typed(string s, string current)
        {
            s = Environment.ExpandEnvironmentVariables(s.Trim().Trim('"')).Replace('/', '\\'); if (s == "") return null;
            if (s.StartsWith("file:\\\\\\", StringComparison.OrdinalIgnoreCase)) s = Uri.UnescapeDataString(s.Substring(8));
            if (s == "~" || s.StartsWith("~\\")) s = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + s.Substring(1);
            if (s.StartsWith("\\\\?\\") || s.StartsWith("\\\\.\\")) return null;
            if (s.Length >= 2 && s[1] == ':') { if (s.Length == 2) s += "\\"; else if (s[2] != '\\') return null; } else if (!s.StartsWith("\\\\")) { if (current == null) return null; s = s.StartsWith("\\") ? Root(current).TrimEnd('\\') + s : Join(current, s); }
            bool unc = s.StartsWith("\\\\"); var l = new List<string>(); foreach (string x in s.Split('\\')) { if (x == "" || x == ".") continue; if (x == "..") { if (l.Count > (unc ? 2 : 1)) l.RemoveAt(l.Count - 1); } else l.Add(x); }
            if (l.Count == 0) return null; return unc ? "\\\\" + string.Join("\\", l) : l.Count == 1 ? l[0] + "\\" : string.Join("\\", l);
        }
        public static string Size(long n)
        {
            if (n < 1024) return n + " B"; string[] u = { "KB", "MB", "GB", "TB", "PB" }; double v = n; int i = -1; do { v /= 1024; i++; } while (v >= 999.5 && i < 4);
            return v.ToString(v < 9.95 && i > 0 ? "0.0" : "0", CultureInfo.InvariantCulture) + " " + u[i];
        }
        public static string When(long t)
        {
            if (t <= 0) return ""; DateTime d; try { d = DateTime.FromFileTime(t); } catch { return ""; } int days = (DateTime.Today - d.Date).Days; string c = d.ToString("HH:mm", CultureInfo.InvariantCulture);
            return days == 0 ? "Today, " + c : days == 1 ? "Yesterday, " + c : d.ToString("d MMM yyyy, ", CultureInfo.InvariantCulture) + c;
        }
        public static string Count(int n, string one) { return n.ToString("#,0", CultureInfo.InvariantCulture) + " " + one + (n == 1 ? "" : "s"); }
    }

    public class FileItem
    {
        public string Name, Dir; public long Size, Time; public uint Attr; public bool Sel; public FileItem Prev; string ext;
        public string Path { get { return Fp.Join(Dir, Name); } }
        public bool Folder { get { return (Attr & 0x10) != 0; } }
        public bool Hidden { get { return (Attr & 6) != 0; } }
        public bool Cloud { get { return (Attr & (0x1000 | 0x40000 | 0x400000)) != 0; } }   // contents are not on this PC: opening it would download it
        public string Ext { get { return ext ?? (ext = Folder ? "" : Fp.Ext(Name)); } }
        public string Label { get { return Ext == ".lnk" || Ext == ".url" ? Name.Substring(0, Name.Length - 4) : Name; } }
        public bool Same(FileItem o) { return Size == o.Size && Time == o.Time && Attr == o.Attr && Name == o.Name && Dir == o.Dir; }
    }

    // Reads folders with one large request at a time. Only ever called on worker threads.
    public static class FileList
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr FindFirstFileExW(string p, int level, IntPtr data, int op, IntPtr f, int flags);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool FindNextFileW(IntPtr h, IntPtr data);
        [DllImport("kernel32.dll")] static extern bool FindClose(IntPtr h);

        // each returns false to stop. The result is a Windows error code, 0 = fine.
        public static int Read(string dir, Func<FileItem, bool> each)
        {
            IntPtr d = Marshal.AllocHGlobal(600), h = IntPtr.Zero; IntPtr bad = new IntPtr(-1);
            try
            {
                h = FindFirstFileExW(Fp.Long(Fp.Join(dir, "*")), 1, d, 0, IntPtr.Zero, 2);
                if (h == bad) { int e = Marshal.GetLastWin32Error(); if (e == 2 && Fp.Exists(dir)) return 0; return e == 0 ? 2 : e; }   // an empty drive has no entries at all
                do
                {
                    string n = Marshal.PtrToStringUni(new IntPtr(d.ToInt64() + 44)); if (n == "." || n == "..") continue;
                    var i = new FileItem { Name = n, Dir = dir, Attr = (uint)Marshal.ReadInt32(d), Time = Marshal.ReadInt64(d, 20), Size = (long)(uint)Marshal.ReadInt32(d, 28) << 32 | (uint)Marshal.ReadInt32(d, 32) };
                    uint tag = (uint)Marshal.ReadInt32(d, 36); if ((i.Attr & 0x400) != 0 && (tag == 0xA0000003 || tag == 0xA000000C)) i.Attr |= 0x80000000;   // junction or link to a folder
                    if (!each(i)) return 0;
                } while (FindNextFileW(h, d));
                int x = Marshal.GetLastWin32Error(); return x == 18 ? 0 : x;
            }
            finally { if (h != IntPtr.Zero && h != bad) FindClose(h); Marshal.FreeHGlobal(d); }
        }
        public static bool Link(FileItem i) { return (i.Attr & 0x80000000) != 0; }
        public static string Why(int e)
        {
            if (e == 5) return "You don't have permission to see this folder."; if (e == 2 || e == 3) return "This folder doesn't exist any more, or the drive was removed.";
            if (e == 21 || e == 1112) return "There is no disc or card in this drive."; if (e == 53 || e == 67 || e == 1231 || e == 1203 || e == 64 || e == 121 || e == 1222) return "This network place can't be reached right now.";
            return new System.ComponentModel.Win32Exception(e).Message;
        }
    }

    public class FileSort : IComparer<FileItem>
    {
        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)] static extern int StrCmpLogicalW(string a, string b);
        readonly string key; readonly int dir; readonly bool fast;
        public FileSort(string k, bool desc, int count) { key = k; dir = desc ? -1 : 1; fast = count > 6000; }
        public int Compare(FileItem a, FileItem b)
        {
            if (ReferenceEquals(a, b)) return 0; bool f = a.Folder; if (f != b.Folder) return f ? -1 : 1; int c = 0;
            if (key == "date") c = a.Time.CompareTo(b.Time); else if (key == "size") c = f ? 0 : a.Size.CompareTo(b.Size); else if (key == "type") c = f ? 0 : string.CompareOrdinal(a.Ext, b.Ext);
            if (c != 0) return c * dir; int n = Names(a.Name, b.Name); if (n == 0) n = string.CompareOrdinal(a.Path, b.Path); return key == "name" ? n * dir : n;
        }
        int Names(string a, string b) { return fast ? Natural(a, b) : StrCmpLogicalW(a, b); }
        // The same idea as Windows' own order (2 before 10), several times faster; used for very large folders.
        static int Natural(string a, string b)
        {
            int i = 0, j = 0;
            while (i < a.Length && j < b.Length)
            {
                char x = a[i], y = b[j]; bool p = x >= '0' && x <= '9', q = y >= '0' && y <= '9';
                if (p && q)
                {
                    while (i < a.Length - 1 && a[i] == '0' && a[i + 1] >= '0' && a[i + 1] <= '9') i++; while (j < b.Length - 1 && b[j] == '0' && b[j + 1] >= '0' && b[j + 1] <= '9') j++;
                    int s = i, t = j; while (i < a.Length && a[i] >= '0' && a[i] <= '9') i++; while (j < b.Length && b[j] >= '0' && b[j] <= '9') j++;
                    if (i - s != j - t) return i - s < j - t ? -1 : 1; for (; s < i; s++, t++) if (a[s] != b[t]) return a[s] < b[t] ? -1 : 1; continue;
                }
                if (x != y) { x = char.ToUpperInvariant(x); y = char.ToUpperInvariant(y); if (x != y) { bool l = char.IsLetterOrDigit(x), m = char.IsLetterOrDigit(y); if (l != m) return l ? 1 : -1; return x < y ? -1 : 1; } }
                i++; j++;
            }
            return (a.Length - i).CompareTo(b.Length - j);
        }
        public static void Sort(List<FileItem> l, string key, bool desc) { try { l.Sort(new FileSort(key, desc, l.Count)); } catch (InvalidOperationException) { l.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path)); } }
    }

    // ---- the shell's own objects
    internal static class Sh
    {
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern int SHCreateItemFromParsingName(string n, IntPtr bc, [MarshalAs(UnmanagedType.LPStruct)] Guid g, [MarshalAs(UnmanagedType.Interface)] out object o);
        [DllImport("ole32.dll")] public static extern void CoTaskMemFree(IntPtr p);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr CreateWindowExW(int ex, string cls, string name, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr p);
        [DllImport("user32.dll")] public static extern bool DestroyWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
        [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int pid);
        [DllImport("user32.dll")] public static extern bool IsClipboardFormatAvailable(uint f);
        [DllImport("user32.dll")] public static extern uint GetClipboardSequenceNumber();

        [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IShellItem
        {
            [PreserveSig] int BindToHandler(IntPtr bc, [MarshalAs(UnmanagedType.LPStruct)] Guid h, [MarshalAs(UnmanagedType.LPStruct)] Guid g, out IntPtr o);
            [PreserveSig] int GetParent(out IShellItem p);
            [PreserveSig] int GetDisplayName(uint kind, out IntPtr s);
            [PreserveSig] int GetAttributes(uint mask, out uint a);
            [PreserveSig] int Compare(IShellItem o, uint hint, out int order);
        }
        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IImages { [PreserveSig] int GetImage(SIZE s, int flags, out IntPtr bmp); }
        [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int W, H; }

        [ComImport, Guid("947aab5f-0a5c-4c13-b4d6-4bf7836fc9f8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IFileOperation
        {
            [PreserveSig] int Advise(ISink s, out uint cookie);
            [PreserveSig] int Unadvise(uint cookie);
            [PreserveSig] int SetOperationFlags(uint f);
            [PreserveSig] int SetProgressMessage([MarshalAs(UnmanagedType.LPWStr)] string s);
            [PreserveSig] int SetProgressDialog(IntPtr p);
            [PreserveSig] int SetProperties(IntPtr p);
            [PreserveSig] int SetOwnerWindow(IntPtr h);
            [PreserveSig] int ApplyPropertiesToItem(IShellItem i);
            [PreserveSig] int ApplyPropertiesToItems(IntPtr p);
            [PreserveSig] int RenameItem(IShellItem i, [MarshalAs(UnmanagedType.LPWStr)] string name, ISink s);
            [PreserveSig] int RenameItems(IntPtr p, [MarshalAs(UnmanagedType.LPWStr)] string name);
            [PreserveSig] int MoveItem(IShellItem i, IShellItem to, [MarshalAs(UnmanagedType.LPWStr)] string name, ISink s);
            [PreserveSig] int MoveItems(IntPtr p, IShellItem to);
            [PreserveSig] int CopyItem(IShellItem i, IShellItem to, [MarshalAs(UnmanagedType.LPWStr)] string name, ISink s);
            [PreserveSig] int CopyItems(IntPtr p, IShellItem to);
            [PreserveSig] int DeleteItem(IShellItem i, ISink s);
            [PreserveSig] int DeleteItems(IntPtr p);
            [PreserveSig] int NewItem(IShellItem to, uint attr, [MarshalAs(UnmanagedType.LPWStr)] string name, [MarshalAs(UnmanagedType.LPWStr)] string template, ISink s);
            [PreserveSig] int PerformOperations();
            [PreserveSig] int GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)] out bool any);
        }
        [ComImport, Guid("3ad05575-8857-4850-9277-11b85bdb8e09")] public class FileOperation { }
        [ComImport, Guid("04b0f1a7-9490-44bc-96e1-4296a31252e2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface ISink
        {
            [PreserveSig] int StartOperations();
            [PreserveSig] int FinishOperations(int hr);
            [PreserveSig] int PreRenameItem(uint f, IShellItem i, IntPtr name);
            [PreserveSig] int PostRenameItem(uint f, IShellItem i, IntPtr name, int hr, IShellItem made);
            [PreserveSig] int PreMoveItem(uint f, IShellItem i, IShellItem to, IntPtr name);
            [PreserveSig] int PostMoveItem(uint f, IShellItem i, IShellItem to, IntPtr name, int hr, IShellItem made);
            [PreserveSig] int PreCopyItem(uint f, IShellItem i, IShellItem to, IntPtr name);
            [PreserveSig] int PostCopyItem(uint f, IShellItem i, IShellItem to, IntPtr name, int hr, IShellItem made);
            [PreserveSig] int PreDeleteItem(uint f, IShellItem i);
            [PreserveSig] int PostDeleteItem(uint f, IShellItem i, int hr, IShellItem made);
            [PreserveSig] int PreNewItem(uint f, IShellItem to, IntPtr name);
            [PreserveSig] int PostNewItem(uint f, IShellItem to, IntPtr name, IntPtr template, uint attr, int hr, IShellItem made);
            [PreserveSig] int UpdateProgress(uint total, uint done);
            [PreserveSig] int ResetTimer();
            [PreserveSig] int PauseTimer();
            [PreserveSig] int ResumeTimer();
        }
        [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IShellLink
        {
            [PreserveSig] int GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n, IntPtr fd, uint flags);
        }
        [ComImport, Guid("0000010b-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IPersistFile
        {
            [PreserveSig] int GetClassID(out Guid g); [PreserveSig] int IsDirty();
            [PreserveSig] int Load([MarshalAs(UnmanagedType.LPWStr)] string f, uint mode);
        }
        [ComImport, Guid("00021401-0000-0000-C000-000000000046")] public class ShellLink { }

        public static string PathOf(IShellItem i, uint kind) { if (i == null) return null; IntPtr p; if (i.GetDisplayName(kind, out p) != 0 || p == IntPtr.Zero) return null; string s = Marshal.PtrToStringUni(p); CoTaskMemFree(p); return s; }
        public static string PathOf(IShellItem i) { return PathOf(i, 0x80058000); }
        public static void Free(object o) { if (o != null && Marshal.IsComObject(o)) Marshal.ReleaseComObject(o); }

        // Where a shortcut points, read from the shortcut itself; nothing is searched or repaired, and the target is not touched.
        public static string Target(string lnk)
        {
            object o = null;
            try { o = new ShellLink(); if (((IPersistFile)o).Load(lnk, 0x40) != 0) return null; var s = new StringBuilder(1024); if (((IShellLink)o).GetPath(s, 1024, IntPtr.Zero, 0) != 0) return null; string t = s.ToString(); return t == "" ? null : t; }
            catch { return null; } finally { Free(o); }
        }

        [StructLayout(LayoutKind.Sequential)] struct BITMAP { public int Type, W, H, Stride; public short Planes, Bpp; public IntPtr Bits; }
        [StructLayout(LayoutKind.Sequential)] struct HEAD { public int Size, W, H; public short Planes, Bpp; public int Comp, Bytes, X, Y, Used, Imp, C0, C1, C2; }
        [DllImport("gdi32.dll")] static extern int GetObject(IntPtr h, int n, out BITMAP b);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h); [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] static extern int GetDIBits(IntPtr dc, IntPtr bmp, uint first, uint n, byte[] to, ref HEAD i, uint use);
        // flags: 0 picture or icon, 4 icon only, 8 picture only, 0x10 only what Windows already has in its cache
        public static BitmapSource Image(string path, int px, int flags)
        {
            object o = null; IntPtr h = IntPtr.Zero;
            try
            {
                if (SHCreateItemFromParsingName(path, IntPtr.Zero, typeof(IImages).GUID, out o) != 0) return null;
                if (((IImages)o).GetImage(new SIZE { W = px, H = px }, flags, out h) != 0 || h == IntPtr.Zero) return null;
                BITMAP b; GetObject(h, Marshal.SizeOf(typeof(BITMAP)), out b); BitmapSource s;
                if (b.Bpp == 32)
                {   // icons are stored upside down, thumbnails are not: asking for the rows from the top down is right for both
                    var up = new byte[b.W * 4 * b.H]; bool alpha = false; var i = new HEAD { Size = 40, W = b.W, H = -b.H, Planes = 1, Bpp = 32 }; IntPtr dc = GetDC(IntPtr.Zero); int got = GetDIBits(dc, h, 0, (uint)b.H, up, ref i, 0); ReleaseDC(IntPtr.Zero, dc); if (got == 0) return null;
                    for (int k = 3; k < up.Length && !alpha; k += 4) alpha = up[k] != 0;
                    s = BitmapSource.Create(b.W, b.H, 96, 96, alpha ? PixelFormats.Pbgra32 : PixelFormats.Bgr32, null, up, b.W * 4);
                }
                else s = Imaging.CreateBitmapSourceFromHBitmap(h, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                s.Freeze(); return s;
            }
            catch { return null; }
            finally { if (h != IntPtr.Zero) N.DeleteObject(h); Free(o); }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct SHFILEINFO { public IntPtr Icon; public int Index; public uint Attr; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string Type; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SHGetFileInfoW(string p, uint attr, ref SHFILEINFO i, int cb, uint f);
        [DllImport("shell32.dll")] static extern int SHGetImageList(int which, [MarshalAs(UnmanagedType.LPStruct)] Guid g, [MarshalAs(UnmanagedType.Interface)] out IImageList o);
        [ComImport, Guid("46EB5926-582E-4017-9FDF-E8998DAA0950"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IImageList { void a(); void b(); void c(); void d(); void e(); void f(); void g(); [PreserveSig] int GetIcon(int i, int flags, out IntPtr icon); }
        // The icon and description of a kind of file, from its extension alone.
        public static BitmapSource TypeIcon(string ext, out string type)
        {
            var i = new SHFILEINFO(); type = null; IImageList l = null; IntPtr h = IntPtr.Zero;
            try
            {
                if (SHGetFileInfoW("x" + ext, 0x80, ref i, Marshal.SizeOf(typeof(SHFILEINFO)), 0x4000 | 0x10 | 0x400) == IntPtr.Zero) return null; type = i.Type;
                if (SHGetImageList(2, typeof(IImageList).GUID, out l) != 0 || l.GetIcon(i.Index, 1, out h) != 0 || h == IntPtr.Zero) return null;
                var s = Imaging.CreateBitmapSourceFromHIcon(h, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); s.Freeze(); return s;
            }
            catch { return null; } finally { if (h != IntPtr.Zero) DestroyIcon(h); Free(l); }
        }
    }

    // Icons and thumbnails: two background threads that work only on what is in view and end when there is nothing to do.
    public static class FileImages
    {
        public class Want { public string Key, Path, Ext; public int Px, How; public volatile bool Dead; public Action<ImageSource> Done; internal BitmapSource Pic; internal string Type; }   // How: 0 kind of file, 1 the file's own icon, 2 thumbnail
        class Lane { public readonly List<Want> Queue = new List<Want>(); public bool Alive; }
        static readonly Lane[] lanes = { new Lane(), new Lane() }; static readonly List<Want> ready = new List<Want>(); static bool posted;
        static readonly Dictionary<string, LinkedListNode<KeyValuePair<string, ImageSource>>> cache = new Dictionary<string, LinkedListNode<KeyValuePair<string, ImageSource>>>(); static readonly LinkedList<KeyValuePair<string, ImageSource>> order = new LinkedList<KeyValuePair<string, ImageSource>>();
        static readonly Dictionary<string, string> types = new Dictionary<string, string>(); static long bytes; public static int Cached { get { return cache.Count; } } public static long Bytes { get { return bytes; } }
        static readonly HashSet<string> own = new HashSet<string> { ".exe", ".ico", ".cur", ".lnk", ".url", ".scr", ".appref-ms" };
        static readonly HashSet<string> pictures = new HashSet<string> { ".jpg", ".jpeg", ".jfif", ".png", ".gif", ".bmp", ".webp", ".tif", ".tiff", ".heic", ".heif", ".avif", ".jxl", ".svg", ".dng", ".cr2", ".cr3", ".nef", ".arw", ".mp4", ".mov", ".mkv", ".avi", ".webm", ".m4v", ".wmv", ".mp3", ".flac", ".m4a", ".pdf", ".psd" };

        public static string TypeName(FileItem i) { if (i.Folder) return FileList.Link(i) ? "Folder link" : "Folder"; string t; if (types.TryGetValue(i.Ext, out t) && t != null) return t; return i.Ext == "" ? "File" : i.Ext.Substring(1).ToUpperInvariant() + " file"; }
        // The best picture there is right now (or null), and a request for the right one when it is not in memory yet. local = the drive is quick and safe to touch.
        public static ImageSource Get(FileItem i, int px, bool big, bool local, Action<ImageSource> done, out Want want)
        {
            want = null; if (i.Folder) return FileArt.Folder; int how = local && !i.Cloud ? big && pictures.Contains(i.Ext) ? 2 : own.Contains(i.Ext) ? 1 : 0 : 0;
            string kind = "t|" + i.Ext + (big && local && !i.Cloud ? "|b" : ""), key = how == 0 ? kind : how + "|" + i.Path + "|" + i.Time + "|" + px; ImageSource p = Peek(key); if (p != null) return p;
            want = new Want { Key = key, Path = i.Path, Ext = i.Ext, Px = px, How = how == 0 && big && local && !i.Cloud ? 3 : how, Done = done }; Lane l = lanes[how == 2 ? 1 : 0];
            lock (l) { l.Queue.Add(want); if (l.Alive) Monitor.Pulse(l); else { l.Alive = true; var t = new Thread(Work) { IsBackground = true, Name = "file pictures", Priority = ThreadPriority.BelowNormal }; t.SetApartmentState(ApartmentState.STA); t.Start(l); } }
            return how == 0 ? null : Peek("t|" + i.Ext);
        }
        static ImageSource Peek(string k) { LinkedListNode<KeyValuePair<string, ImageSource>> n; if (!cache.TryGetValue(k, out n)) return null; order.Remove(n); order.AddFirst(n); return n.Value.Value; }
        static long Weight(ImageSource s) { var b = s as BitmapSource; return b == null ? 100 : b.PixelWidth * b.PixelHeight * 4L; }
        static void Put(string k, ImageSource s)
        {
            LinkedListNode<KeyValuePair<string, ImageSource>> n; if (cache.TryGetValue(k, out n)) { order.Remove(n); bytes -= Weight(n.Value.Value); }
            cache[k] = order.AddFirst(new KeyValuePair<string, ImageSource>(k, s)); bytes += Weight(s);
            while ((bytes > 40000000 || cache.Count > 700) && order.Count > 1) { var o = order.Last; order.RemoveLast(); cache.Remove(o.Value.Key); bytes -= Weight(o.Value.Value); }
        }
        static void Work(object o)
        {
            var l = (Lane)o; Fp.Quiet();
            while (true)
            {
                Want w = null;
                lock (l)
                {
                    while (true)
                    {
                        while (l.Queue.Count > 0) { w = l.Queue[l.Queue.Count - 1]; l.Queue.RemoveAt(l.Queue.Count - 1); if (!w.Dead) break; w = null; }   // the newest first: that is what the user looks at
                        if (w != null) break; if (!Monitor.Wait(l, 8000) && l.Queue.Count == 0) { l.Alive = false; return; }
                    }
                }
                try
                {
                    string p = w.Path; if (p.Length > 255) p = null;
                    if (w.How == 2 && p != null) w.Pic = Sh.Image(p, w.Px, 8); if (w.How == 1 && p != null || w.How == 3 && p != null) w.Pic = Sh.Image(p, w.Px, 4);
                    if (w.Pic == null || w.How == 0 || w.How == 3) { string t; var b = Sh.TypeIcon(w.Ext, out t); w.Type = t; if (w.Pic == null) w.Pic = b; }
                }
                catch { }
                lock (ready) { ready.Add(w); if (posted) continue; posted = true; }
                var app = Application.Current; if (app != null) app.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(Deliver));
            }
        }
        static void Deliver()
        {
            Want[] all; lock (ready) { all = ready.ToArray(); ready.Clear(); posted = false; }
            foreach (Want w in all)
            {
                if (w.Type != null) types[w.Ext] = w.Type; ImageSource s = w.Pic != null ? (ImageSource)w.Pic : FileArt.Page; if (FilesApp.Open == 0 && !App.Preview) continue; Put(w.Key, s);
                if (!w.Dead) try { w.Done(s); } catch (Exception e) { Log.Write("file picture: " + e.Message); }
            }
        }
        public static void Clear() { cache.Clear(); order.Clear(); types.Clear(); bytes = 0; foreach (Lane l in lanes) lock (l) l.Queue.Clear(); }
        public static int Waiting { get { int n = 0; foreach (Lane l in lanes) lock (l) n += l.Queue.Count; return n; } }
    }

    // Halo's own folder and page pictures.
    public static class FileArt
    {
        static Brush G(Color a, Color b) { var g = new LinearGradientBrush(a, b, new Point(0, 0), new Point(0.35, 1)); g.Freeze(); return g; }
        static Color C(byte a, byte r, byte g, byte b) { return Color.FromArgb(a, r, g, b); }
        public static readonly ImageSource Folder = Draw(delegate(DrawingContext d)
        {
            d.DrawGeometry(G(C(255, 122, 148, 214), C(255, 86, 108, 172)), null, Geometry.Parse("M4,12 a3.5,3.5 0 0 1 3.5,-3.5 h11 a4,4 0 0 1 2.8,1.2 l2.6,2.6 h16.6 a3.5,3.5 0 0 1 3.5,3.5 v20 a3.5,3.5 0 0 1 -3.5,3.5 h-33 a3.5,3.5 0 0 1 -3.5,-3.5 z"));
            d.DrawGeometry(G(C(255, 196, 214, 255), C(255, 128, 158, 232)), null, Geometry.Parse("M4,19.5 a3.5,3.5 0 0 1 3.5,-3.5 h33 a3.5,3.5 0 0 1 3.5,3.5 v17 a3.5,3.5 0 0 1 -3.5,3.5 h-33 a3.5,3.5 0 0 1 -3.5,-3.5 z"));
            d.DrawGeometry(null, new Pen(Ui.B(120, 255, 255, 255), 0.8), Geometry.Parse("M4.6,19.6 a3,3 0 0 1 3,-3 h32.8 a3,3 0 0 1 3,3"));
        });
        public static readonly ImageSource Page = Draw(delegate(DrawingContext d)
        {
            d.DrawGeometry(G(C(255, 236, 240, 250), C(255, 190, 198, 218)), null, Geometry.Parse("M11,7 a3,3 0 0 1 3,-3 h14 l9,9 v28 a3,3 0 0 1 -3,3 h-20 a3,3 0 0 1 -3,-3 z")); d.DrawGeometry(Ui.B(255, 150, 162, 192), null, Geometry.Parse("M28,4 l9,9 h-7 a2,2 0 0 1 -2,-2 z"));
        });
        public static readonly ImageSource Drive = Draw(delegate(DrawingContext d)
        {
            d.DrawRoundedRectangle(G(C(255, 190, 200, 224), C(255, 112, 122, 152)), null, new Rect(5, 13, 38, 22), 5, 5); d.DrawRoundedRectangle(Ui.B(70, 0, 0, 0), null, new Rect(5, 25, 38, 10), 5, 5); d.DrawEllipse(Ui.B(255, 168, 196, 255), null, new Point(37, 30), 1.8, 1.8); d.DrawRoundedRectangle(Ui.B(120, 255, 255, 255), null, new Rect(10, 29.2, 12, 1.6), 0.8, 0.8);
        });
        static ImageSource Draw(Action<DrawingContext> a)
        {
            var g = new DrawingGroup(); using (var d = g.Open()) { d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 48, 48)); a(d); } g.Freeze(); var i = new DrawingImage(g); i.Freeze(); return i;
        }
    }
}

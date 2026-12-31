using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace Halo
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int L, T, R, B;
        public RECT(int l, int t, int r, int b) { L = l; T = t; R = r; B = b; }
        public int W { get { return R - L; } }
        public int H { get { return B - T; } }
        public bool Has(int x, int y) { return x >= L && x < R && y >= T && y < B; }
        public bool Same(RECT o) { return L == o.L && T == o.T && R == o.R && B == o.B; }
    }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }

    public static class N
    {
        public delegate bool EnumProc(IntPtr h, IntPtr l);
        public delegate bool MonProc(IntPtr m, IntPtr dc, ref RECT r, IntPtr l);
        public delegate void WinEventProc(IntPtr k, uint ev, IntPtr h, int obj, int child, uint thread, uint time);
        public delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);

        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
        [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr h, EnumProc p, IntPtr l);
        [DllImport("user32.dll")] public static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonProc p, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFOEX i);
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr h, uint f);
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromPoint(POINT p, uint f);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsHungAppWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr h, int c);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
        [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint c);
        [DllImport("kernel32.dll")] public static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")] public static extern bool TerminateProcess(IntPtr h, uint code);
        [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, uint c);
        [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT p);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint f);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern IntPtr GetLong(IntPtr h, int i);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] public static extern IntPtr SetLong(IntPtr h, int i, IntPtr v);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern uint RegisterWindowMessage(string s);
        [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint a, uint b, IntPtr m, WinEventProc p, uint pid, uint tid, uint f);
        [DllImport("user32.dll")] public static extern IntPtr SetWindowsHookEx(int id, HookProc p, IntPtr m, uint t);
        [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr h, int c, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int k);
        [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint f, UIntPtr extra);
        [DllImport("user32.dll")] public static extern int SetWindowRgn(IntPtr h, IntPtr r, bool redraw);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateRoundRectRgn(int l, int t, int r, int b, int w, int h);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr h);
        [DllImport("user32.dll")] static extern int SetWindowCompositionAttribute(IntPtr h, ref WCA d);
        [DllImport("user32.dll")] public static extern bool LockWorkStation();
        [DllImport("powrprof.dll")] public static extern bool SetSuspendState(bool hib, bool force, bool noWake);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT r, int s);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out int r, int s);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);
        [DllImport("dwmapi.dll")] public static extern int DwmFlush();
        [DllImport("dwmapi.dll")] public static extern int DwmRegisterThumbnail(IntPtr dst, IntPtr src, out IntPtr id);
        [DllImport("dwmapi.dll")] public static extern int DwmUnregisterThumbnail(IntPtr id);
        [DllImport("dwmapi.dll")] public static extern int DwmUpdateThumbnailProperties(IntPtr id, ref THUMB p);
        [DllImport("shell32.dll")] public static extern IntPtr SHAppBarMessage(uint m, ref APPBARDATA d);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr m, int t, out uint x, out uint y);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint a, bool i, uint p);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, int f, StringBuilder s, ref int n);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetApplicationUserModelId(IntPtr h, ref int n, StringBuilder s);
        [DllImport("kernel32.dll")] public static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
        [DllImport("kernel32.dll")] public static extern bool GlobalMemoryStatusEx(ref MEMSTAT m);
        [DllImport("kernel32.dll")] public static extern bool SetProcessWorkingSetSize(IntPtr p, IntPtr a, IntPtr b);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        static extern void SHCreateItemFromParsingName(string n, IntPtr bc, [MarshalAs(UnmanagedType.LPStruct)] Guid g, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory o);

        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE s, int flags, out IntPtr bmp); }
        [StructLayout(LayoutKind.Sequential)] struct SIZE { public int W, H; }
        [StructLayout(LayoutKind.Sequential)] struct WCA { public int Attr; public IntPtr Data; public int Size; }
        [StructLayout(LayoutKind.Sequential)] struct ACCENT { public int State, Flags; public uint Color; public int Anim; }
        [StructLayout(LayoutKind.Sequential)] public struct APPBARDATA { public int cb; public IntPtr hWnd; public uint msg, edge; public RECT rc; public IntPtr lParam; }
        [StructLayout(LayoutKind.Sequential)] public struct MEMSTAT { public uint Len, Load; public ulong Total, Avail, a, b, c, d, e; }
        [StructLayout(LayoutKind.Sequential)] public struct THUMB { public int Flags; public RECT Dst, Src; public byte Opacity; public int Visible, ClientOnly; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct MONITORINFOEX { public int cb; public RECT Mon, Work; public uint Flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name; }

        public const uint NOSIZE = 1, NOMOVE = 2, NOZORDER = 4, NOACTIVATE = 0x10, FRAMECHANGED = 0x20, ASYNC = 0x4000;
        public static readonly UIntPtr Mine = new UIntPtr(0x48414C4F);

        public static string Text(IntPtr h) { var s = new StringBuilder(300); GetWindowText(h, s, 300); return s.ToString(); }
        public static string Class(IntPtr h) { var s = new StringBuilder(200); GetClassName(h, s, 200); return s.ToString(); }
        public static uint Pid(IntPtr h) { uint p; GetWindowThreadProcessId(h, out p); return p; }
        public static bool Cloaked(IntPtr h) { int c; return DwmGetWindowAttribute(h, 14, out c, 4) == 0 && c != 0; }
        public static RECT Rect(IntPtr h) { RECT r; GetWindowRect(h, out r); return r; }
        public static RECT Frame(IntPtr h) { RECT r; if (DwmGetWindowAttribute(h, 9, out r, 16) != 0) GetWindowRect(h, out r); return r; }

        public static void Process(uint pid, out string path, out string aumid)
        {
            path = ""; aumid = "";
            IntPtr p = OpenProcess(0x1000, false, pid);
            if (p == IntPtr.Zero) return;
            try
            {
                int n = 1024; var s = new StringBuilder(n);
                if (QueryFullProcessImageName(p, 0, s, ref n)) path = s.ToString();
                n = 260; s = new StringBuilder(n);
                if (GetApplicationUserModelId(p, ref n, s) == 0) aumid = s.ToString();
            }
            finally { CloseHandle(p); }
        }

        public static void Tap(params byte[] keys)
        {
            foreach (byte k in keys) keybd_event(k, 0, 0, Mine);
            for (int i = keys.Length - 1; i >= 0; i--) keybd_event(keys[i], 0, 2, Mine);
        }

        // Windows only lets the program that received the last input change the focus; a harmless key press satisfies that.
        [DllImport("user32.dll", EntryPoint = "AllowSetForegroundWindow")] static extern bool Allow(int pid);
        // What Halo starts after a click of yours may come in front. Without this a program can open behind your other windows.
        public static void AllowFront() { Allow(-1); }
        public static void Focus(IntPtr h)
        {
            if (!IsWindow(h)) return;
            if (IsIconic(h)) ShowWindowAsync(h, 9);
            if (!SetForegroundWindow(h) || GetForegroundWindow() != h) { Tap(0xE8); SetForegroundWindow(h); }
        }
        [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool on); [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        // For a program that does not let go of the keyboard, such as a game: share its input queue for a moment. Never with a program that hangs.
        public static void FocusHard(IntPtr h)
        {
            IntPtr f = GetForegroundWindow(); uint p, me = GetCurrentThreadId(); if (!IsWindow(h) || f == h) return; uint t = f == IntPtr.Zero ? 0 : GetWindowThreadProcessId(f, out p); if (t == 0 || t == me || IsHungAppWindow(f)) { Focus(h); return; }
            bool on = AttachThreadInput(me, t, true); try { SetForegroundWindow(h); } finally { if (on) AttachThreadInput(me, t, false); }
        }

        public static void Glass(IntPtr h, uint abgr) { GlassRaw(h, Themes.Kept(h, abgr)); }   // in the colours of the theme
        internal static void GlassRaw(IntPtr h, uint abgr)
        {
            if (Round.Take(h, abgr)) return; Skins.Dress(h); if (Easy.On) Accent(h, 2, Math.Min(245, (abgr >> 24) * 245 / 0x9A) << 24 | abgr & 0xFFFFFF); else Accent(h, 4, abgr);   // blurring what lies behind costs a weak PC too much: the same colour, nearly solid
        }
        internal static void Accent(IntPtr h, int state, uint abgr)   // 0 nothing, 2 a see-through colour, 4 glass
        {
            var a = new ACCENT { State = state, Flags = 0, Color = abgr };
            IntPtr p = Marshal.AllocHGlobal(Marshal.SizeOf(a));
            Marshal.StructureToPtr(a, p, false);
            var d = new WCA { Attr = 19, Data = p, Size = Marshal.SizeOf(a) };
            SetWindowCompositionAttribute(h, ref d);
            Marshal.FreeHGlobal(p);
        }
        [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);
        public static void Alpha(IntPtr h, byte a) { long s = GetLong(h, -20).ToInt64(); if ((s & 0x80000) == 0) SetLong(h, -20, new IntPtr(s | 0x80000)); SetLayeredWindowAttributes(h, 0, a, 2); }
        [StructLayout(LayoutKind.Sequential)] struct MARGINS { public int L, R, T, B; }
        [DllImport("dwmapi.dll")] static extern int DwmExtendFrameIntoClientArea(IntPtr h, ref MARGINS m);
        public static void Extend(IntPtr h) { var m = new MARGINS { L = -1, R = -1, T = -1, B = -1 }; DwmExtendFrameIntoClientArea(h, ref m); }
        public static void Attr(IntPtr h, int a, int v) { DwmSetWindowAttribute(h, a, ref v, 4); if (a == 33) Round.Asked(h, v); }

        // A window that never takes focus and stays out of Alt+Tab.
        public static void ToolStyle(IntPtr h, bool noActivate, bool clickThrough)
        {
            long s = GetLong(h, -20).ToInt64() | 0x80;
            if (noActivate) s |= 0x08000000;
            if (clickThrough) s |= 0x20;
            SetLong(h, -20, new IntPtr(s));
        }

        public static BitmapSource Icon(string shellName, int size)
        {
            BitmapSource game = Games.Icon(shellName, size); if (game != null) return game;
            IntPtr bmp = IntPtr.Zero; IShellItemImageFactory f = null;
            try
            {
                SHCreateItemFromParsingName(shellName, IntPtr.Zero, typeof(IShellItemImageFactory).GUID, out f);
                if (f.GetImage(new SIZE { W = size, H = size }, 4, out bmp) != 0) return null;
                return FromBitmap(bmp);
            }
            catch { return null; }
            finally { if (bmp != IntPtr.Zero) DeleteObject(bmp); if (f != null) Marshal.ReleaseComObject(f); }
        }

        [StructLayout(LayoutKind.Sequential)] struct BITMAP { public int Type, W, H, Stride; public short Planes, Bpp; public IntPtr Bits; }
        [DllImport("gdi32.dll")] static extern int GetObject(IntPtr h, int n, out BITMAP b);
        static BitmapSource FromBitmap(IntPtr h)
        {
            BITMAP b; GetObject(h, Marshal.SizeOf(typeof(BITMAP)), out b);
            BitmapSource s;
            if (b.Bpp == 32 && b.Bits != IntPtr.Zero)
            {
                var px = new byte[b.Stride * b.H]; Marshal.Copy(b.Bits, px, 0, px.Length);
                var flip = new byte[px.Length];   // shell bitmaps are stored bottom-up
                for (int y = 0; y < b.H; y++) Buffer.BlockCopy(px, (b.H - 1 - y) * b.Stride, flip, y * b.Stride, b.Stride);
                s = BitmapSource.Create(b.W, b.H, 96, 96, System.Windows.Media.PixelFormats.Pbgra32, null, flip, b.Stride);
            }
            else s = Imaging.CreateBitmapSourceFromHBitmap(h, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            s.Freeze(); return s;
        }

        public static List<Mon> Monitors()
        {
            var o = new List<Mon>();
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate(IntPtr m, IntPtr dc, ref RECT r, IntPtr l)
            {
                var i = new MONITORINFOEX { cb = Marshal.SizeOf(typeof(MONITORINFOEX)) };
                GetMonitorInfo(m, ref i); uint x = 96, y; GetDpiForMonitor(m, 0, out x, out y);
                o.Add(new Mon { Handle = m, Name = i.Name, Full = i.Mon, Work = i.Work, Primary = (i.Flags & 1) != 0, Scale = x / 96.0 });
                return true;
            }, IntPtr.Zero);
            o.Sort((a, b) => a.Primary == b.Primary ? a.Full.L.CompareTo(b.Full.L) : a.Primary ? -1 : 1);
            return o;
        }
    }

    public class Mon { public IntPtr Handle; public string Name; public RECT Full, Work; public bool Primary; public double Scale; }

    // The real Windows taskbar: hidden while Halo runs, always put back.
    public static class Taskbar
    {
        public static bool Wanted;   // the user asked to see it for a moment (tray icons)
        static IEnumerable<IntPtr> All()
        {
            foreach (string c in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" })
                for (IntPtr h = N.FindWindowEx(IntPtr.Zero, IntPtr.Zero, c, null); h != IntPtr.Zero; h = N.FindWindowEx(IntPtr.Zero, h, c, null)) { if (c == "Shell_TrayWnd" && h != Tray.RealTaskbar()) continue; yield return h; }   // never Halo's own tray window
        }
        public static IntPtr Main { get { return Tray.RealTaskbar(); } }
        // A hidden taskbar still keeps its strip of the screen, and then full windows end above it. One that hides itself keeps nothing. What it was is remembered and given back.
        static string Was { get { return Path.Combine(Config.Dir, "taskbar-before.txt"); } }
        static int turn; static long State(uint msg, long v) { var d = new N.APPBARDATA { hWnd = Main, lParam = new IntPtr(v) }; d.cb = Marshal.SizeOf(typeof(N.APPBARDATA)); return N.SHAppBarMessage(msg, ref d).ToInt64(); }
        static void Room() { if (App.Preview || Main == IntPtr.Zero || turn++ % 15 != 0) return; try { long s = State(4, 0); if ((s & 1) != 0) return; if (!System.IO.File.Exists(Was)) System.IO.File.WriteAllText(Was, s.ToString()); State(10, s | 1); Log.Write("taskbar: its strip of the screen is free now"); } catch (Exception e) { Log.Write("taskbar: " + e.Message); } }
        static void Back() { if (App.Preview) return; turn = 0; try { long s; if (!System.IO.File.Exists(Was)) return; if (long.TryParse(System.IO.File.ReadAllText(Was), out s) && Main != IntPtr.Zero) State(10, s); System.IO.File.Delete(Was); } catch (Exception e) { Log.Write("taskbar: " + e.Message); } }
        public static void Apply() { if (!Wanted) Room(); foreach (IntPtr h in All()) if (N.IsWindowVisible(h) != Wanted) N.ShowWindowAsync(h, Wanted ? 8 : 0); }
        public static void Restore() { Back(); foreach (IntPtr h in All()) N.ShowWindow(h, 8); }
    }

    public static class Log
    {
        static readonly object gate = new object();
        public static string File { get { return Path.Combine(Config.Dir, "halo.log"); } }
        public static void Write(string s)
        {
            lock (gate) try
                {
                    var f = new FileInfo(File); if (f.Exists && f.Length > 400000) f.Delete();
                    System.IO.File.AppendAllText(File, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + s + "\r\n");
                }
                catch { }
        }
    }
}

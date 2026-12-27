using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Halo
{
    // One notification area icon. Panels get copies. Pic is Halo's own copy of the latest picture and may only be touched under Tray's lock: ask Tray.Look for pixels.
    public class TrayIcon
    {
        public int Serial; public IntPtr Hwnd; public uint Id, Pid, Callback, State, Version; public Guid Guid;
        public string Tip = "", Path = "", App = ""; public bool ShowTip; public RECT Rect; public bool Added;
        public IntPtr Pic; public int Stamp, Born; public ulong Normal; public uint KnownCall, KnownVer;   // Stamp counts pictures; Normal: fingerprint of the everyday picture, 0 while there has been only one
        public TrayIcon Copy() { return (TrayIcon)MemberwiseClone(); }
        public string Exe { get { try { return System.IO.Path.GetFileNameWithoutExtension(Path); } catch { return ""; } } }
        // Found in Explorer, but the program never told Halo how to reach it: a click opens the program instead.
        public bool Blind { get { return Callback == 0 && !Added; } }
        public bool Shown
        {
            get
            {
                if ((State & 1) != 0 || Callback == 0 && !Blind || Pic == IntPtr.Zero && Tip == "") return false;
                string e = Exe.ToLowerInvariant(); return !Tray.Builtin.Contains(Guid) && e != "ctfmon" && e != "textinputhost";
            }
        }
    }

    // The picture a program shows at this moment. Odd: not its everyday one, so it is telling something (unread, muted, busy).
    public class TrayLook { public BitmapSource Pic; public bool Odd; }

    // Programs hand their tray icons to the first window of class Shell_TrayWnd. Halo puts a hidden one in front of Explorer's,
    // reads the messages and passes every one on, so the Windows taskbar stays complete. The window has its own thread:
    // a busy Halo never holds up other programs.
    public static class Tray
    {
        public static event Action Changed;            // raised on the UI thread that called Start()
        public static DateTime LastBroadcast = DateTime.MinValue;
        public static IntPtr Window { get; private set; }

        // Windows' own volume, network and battery icons: the bar already shows these
        public static readonly HashSet<Guid> Builtin = new HashSet<Guid> { new Guid("7820ae73-23e3-4229-82c1-e41cb67d5b9c"), new Guid("7820ae74-23e3-4229-82c1-e41cb67d5b9c"), new Guid("7820ae75-23e3-4229-82c1-e41cb67d5b9c") };

        const string Cls = "Shell_TrayWnd"; const uint COPYDATA = 0x4A; const int Magic = 0x34753423;
        static readonly object gate = new object(); static readonly List<TrayIcon> list = new List<TrayIcon>(); static int serial, pending;
        static Thread thread; static uint tid; static ManualResetEvent ready; static W.Proc proc; static IntPtr real, child; static uint created; static Dispatcher ui; static readonly uint me = (uint)Process.GetCurrentProcess().Id;

        static class W
        {
            public delegate IntPtr Proc(IntPtr h, uint m, IntPtr w, IntPtr l);
            [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
            public struct WNDCLASSEX { public int cb; public uint style; public IntPtr proc; public int a, b; public IntPtr inst, icon, cursor, back; public string menu, name; public IntPtr small; }
            [StructLayout(LayoutKind.Sequential)] public struct MSG { public IntPtr h; public uint m; public IntPtr w, l; public uint time; public POINT p; }
            [StructLayout(LayoutKind.Sequential)] public struct COPY { public IntPtr kind; public int size; public IntPtr data; }
            [StructLayout(LayoutKind.Sequential)] public struct ICONINFO { public int icon, x, y; public IntPtr mask, color; }
            [StructLayout(LayoutKind.Sequential)] public struct BITMAP { public int Type, W, H, Stride; public short Planes, Bpp; public IntPtr Bits; }
            [StructLayout(LayoutKind.Sequential)] public struct BMI { public int size, w, h; public short planes, bpp; public int comp, img, xp, yp, used, imp; public uint c0, c1, c2, c3; }
            [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern ushort RegisterClassEx(ref WNDCLASSEX c);
            [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool UnregisterClass(string n, IntPtr inst);
            [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern IntPtr CreateWindowEx(uint ex, string c, string t, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr p);
            [DllImport("user32.dll")] public static extern bool DestroyWindow(IntPtr h);
            [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr DefWindowProc(IntPtr h, uint m, IntPtr w, IntPtr l);
            [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetMessage(out MSG m, IntPtr h, uint a, uint b);
            [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr DispatchMessage(ref MSG m);
            [DllImport("user32.dll")] public static extern bool PostThreadMessage(uint t, uint m, IntPtr w, IntPtr l);
            [DllImport("user32.dll")] public static extern IntPtr SetTimer(IntPtr h, IntPtr id, uint ms, IntPtr p);
            [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint ms, out IntPtr r);
            [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool SendNotifyMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
            [DllImport("user32.dll")] public static extern uint InSendMessageEx(IntPtr p);
            [DllImport("user32.dll")] public static extern bool ChangeWindowMessageFilterEx(IntPtr h, uint m, uint a, IntPtr s);
            [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetProp(IntPtr h, string n);
            [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool SetProp(IntPtr h, string n, IntPtr v);
            [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr RemoveProp(IntPtr h, string n);
            [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(uint pid);
            [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
            [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string n);
            [DllImport("user32.dll")] public static extern IntPtr CopyIcon(IntPtr h);
            [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
            [DllImport("user32.dll")] public static extern bool GetIconInfo(IntPtr h, out ICONINFO i);
            [DllImport("gdi32.dll")] public static extern int GetObject(IntPtr h, int n, out BITMAP b);
            [DllImport("gdi32.dll")] public static extern int GetDIBits(IntPtr dc, IntPtr bmp, uint start, uint lines, byte[] px, ref BMI i, uint use);
            [DllImport("shlwapi.dll", EntryPoint = "#7")] public static extern IntPtr SHAllocShared(byte[] d, int n, uint pid);
            [DllImport("shlwapi.dll", EntryPoint = "#8")] public static extern IntPtr SHLockShared(IntPtr h, uint pid);
            [DllImport("shlwapi.dll", EntryPoint = "#9")] public static extern bool SHUnlockShared(IntPtr p);
            [DllImport("shlwapi.dll", EntryPoint = "#10")] public static extern bool SHFreeShared(IntPtr h, uint pid);
            [StructLayout(LayoutKind.Sequential)] public struct NID { public int cb; public IntPtr h; public uint id; public Guid g; }
            [DllImport("shell32.dll")] public static extern int Shell_NotifyIconGetRect(ref NID n, out RECT r);
            [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
            [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
        }

        // ---- finding Explorer's own taskbar -------------------------------------------------------------------------

        // True for a taskbar window that belongs to Explorer (so never Halo's stand-in).
        public static bool IsExplorers(IntPtr h)
        {
            uint p = N.Pid(h); if (p == 0 || p == me) return false; string path, id; N.Process(p, out path, out id);
            return path.EndsWith("\\explorer.exe", StringComparison.OrdinalIgnoreCase);
        }
        public static IntPtr RealTaskbar()
        {
            IntPtr r = real; if (r != IntPtr.Zero && N.IsWindow(r) && N.Class(r) == Cls) return r;
            r = IntPtr.Zero; int guard = 0;
            for (IntPtr h = N.FindWindowEx(IntPtr.Zero, IntPtr.Zero, Cls, null); h != IntPtr.Zero && guard++ < 20; h = N.FindWindowEx(IntPtr.Zero, h, Cls, null)) if (IsExplorers(h)) { r = h; break; }
            real = r; return r;
        }

        // ---- start and stop -----------------------------------------------------------------------------------------

        public static void Start()
        {
            if (thread != null) return;
            ui = Dispatcher.CurrentDispatcher; ready = new ManualResetEvent(false);
            thread = new Thread(Run) { IsBackground = true, Name = "Tray" }; thread.SetApartmentState(ApartmentState.STA); thread.Start();
        }
        public static void Stop()
        {
            Thread t = thread; if (t == null) return; thread = null;
            try { if (ready.WaitOne(1000)) W.PostThreadMessage(tid, 0x12, IntPtr.Zero, IntPtr.Zero); if (!t.Join(1500)) Log.Write("tray: thread did not stop in time"); }
            catch (Exception e) { Log.Write("tray stop: " + e.Message); }
            lock (gate) { foreach (TrayIcon i in list) Drop(i); list.Clear(); }
        }

        static void Run()
        {
            IntPtr inst = W.GetModuleHandle(null), h = IntPtr.Zero;
            try
            {
                tid = W.GetCurrentThreadId(); created = N.RegisterWindowMessage("TaskbarCreated"); if (proc == null) proc = WndProc;
                var c = new W.WNDCLASSEX { cb = Marshal.SizeOf(typeof(W.WNDCLASSEX)), proc = Marshal.GetFunctionPointerForDelegate(proc), inst = inst, name = Cls };
                if (W.RegisterClassEx(ref c) == 0 && Marshal.GetLastWin32Error() != 1410) { Log.Write("tray: class failed " + Marshal.GetLastWin32Error()); return; }
                h = W.CreateWindowEx(0x08000088, Cls, "", 0x86000000, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, inst, IntPtr.Zero);   // hidden, topmost, tool window, never active
                if (h == IntPtr.Zero) { Log.Write("tray: window failed " + Marshal.GetLastWin32Error()); return; }
                Window = h; W.ChangeWindowMessageFilterEx(h, COPYDATA, 1, IntPtr.Zero);   // Store apps run with fewer rights
                c.name = "TrayNotifyWnd"; W.RegisterClassEx(ref c); child = W.CreateWindowEx(0, c.name, null, 0x40000000, 0, 0, 0, 0, h, IntPtr.Zero, inst, IntPtr.Zero);   // some programs measure this one
                Sync(); Front(); W.SetTimer(h, new IntPtr(1), 1000, IntPtr.Zero); ready.Set(); Learned(); if (!Quiet) Broadcast(); Later(4000, Adopt);
                W.MSG m; while (W.GetMessage(out m, IntPtr.Zero, 0, 0) > 0) W.DispatchMessage(ref m);
            }
            catch (Exception e) { Log.Write("tray: " + e); }
            finally
            {
                Window = IntPtr.Zero; ready.Set();
                if (h != IntPtr.Zero) { W.RemoveProp(h, "TaskbandHWND"); W.DestroyWindow(h); }
                W.UnregisterClass(Cls, inst); W.UnregisterClass("TrayNotifyWnd", inst);
            }
        }

        // Asks every program to register its icon again, as if the taskbar had just started. Explorer and Halo are left out; nothing here waits for an answer.
        static void Broadcast()
        {
            LastBroadcast = DateTime.Now; uint ex = N.Pid(RealTaskbar());
            N.EnumProc each = delegate(IntPtr h, IntPtr l) { uint p = N.Pid(h); if (p != me && p != ex) W.SendNotifyMessage(h, created, IntPtr.Zero, IntPtr.Zero); return true; };
            N.EnumWindows(each, IntPtr.Zero); GC.KeepAlive(each);
        }

        // Same place and same task list as Explorer's taskbar, for programs that look those up (progress on taskbar buttons goes through TaskbandHWND).
        static void Sync()
        {
            IntPtr t = RealTaskbar(), w = Window; if (t == IntPtr.Zero || w == IntPtr.Zero) return;
            IntPtr band = W.GetProp(t, "TaskbandHWND"); if (band != IntPtr.Zero && W.GetProp(w, "TaskbandHWND") != band) W.SetProp(w, "TaskbandHWND", band);
            RECT r = N.Rect(t); if (!r.Same(N.Rect(w))) N.SetWindowPos(w, IntPtr.Zero, r.L, r.T, r.W, r.H, N.NOACTIVATE | N.NOZORDER);
            IntPtr n = N.FindWindowEx(t, IntPtr.Zero, "TrayNotifyWnd", null);
            if (n != IntPtr.Zero && child != IntPtr.Zero) { RECT q = N.Rect(n); if (!q.Same(N.Rect(child))) N.SetWindowPos(child, IntPtr.Zero, q.L - r.L, q.T - r.T, q.W, q.H, N.NOACTIVATE | N.NOZORDER); }
        }
        static void Front()
        {
            if (N.FindWindowEx(IntPtr.Zero, IntPtr.Zero, Cls, null) != Window) N.SetWindowPos(Window, new IntPtr(-1), 0, 0, 0, 0, N.NOMOVE | N.NOSIZE | N.NOACTIVATE);
        }

        // ---- messages -----------------------------------------------------------------------------------------------

        static IntPtr WndProc(IntPtr h, uint m, IntPtr w, IntPtr l)
        {
            try
            {
                if (h != Window || Window == IntPtr.Zero) return W.DefWindowProc(h, m, w, l);
                if (m == COPYDATA) return Copy(w, l);
                if (m == 0x113) { Front(); Sync(); Prune(); return IntPtr.Zero; }
                if (m == created) { real = IntPtr.Zero; Sync(); Front(); return IntPtr.Zero; }   // Explorer restarted
                if (m == 0x10) return IntPtr.Zero;                                               // only Stop() closes it
                if (m == 0x46) { int f = Marshal.ReadInt32(l, 32); if ((f & 0x40) != 0) Marshal.WriteInt32(l, 32, f & ~0x40); return IntPtr.Zero; }   // never becomes visible
                if (m == 0x111 || m == 0x112 && (w.ToInt64() & 0xFFF0) == 0xF130 || m >= 0x400 && m < 0xC000) return Pass(m, w, l);   // registered messages are broadcasts: Explorer has its own copy
            }
            catch (Exception e) { Log.Write("tray message " + m.ToString("X") + ": " + e); }
            return W.DefWindowProc(h, m, w, l);
        }
        static IntPtr Pass(uint m, IntPtr w, IntPtr l)
        {
            IntPtr t = RealTaskbar(), r; if (t == IntPtr.Zero) return IntPtr.Zero;
            if ((W.InSendMessageEx(IntPtr.Zero) & 1) == 0) { N.PostMessage(t, m, w, l); return IntPtr.Zero; }
            return W.SendMessageTimeout(t, m, w, l, 2, 4000, out r) == IntPtr.Zero ? IntPtr.Zero : r;
        }

        static IntPtr Copy(IntPtr w, IntPtr l)
        {
            var c = (W.COPY)Marshal.PtrToStructure(l, typeof(W.COPY)); long kind = c.kind.ToInt64(); byte[] d = null;
            if ((kind == 1 || kind == 3) && c.data != IntPtr.Zero && c.size >= 32 && c.size <= 8192) { d = new byte[c.size]; Marshal.Copy(c.data, d, 0, d.Length); if (BitConverter.ToInt32(d, 0) != Magic) d = null; }
            if (d != null && kind == 3) { IntPtr at; if (Where(d, out at)) return at; }
            if (kind == 0) return c.data != IntPtr.Zero && c.size == 64 ? AppBar(w, c) : IntPtr.Zero;
            if (d == null || kind != 1) return Pass(COPYDATA, w, l);

            // Some programs send a new picture many times a second. Only the handle is copied here; it becomes pixels when a panel looks at it.
            int msg = I(d, 4); IntPtr pic = msg < 2 && (I(d, 20) & 2) != 0 ? W.CopyIcon(new IntPtr(I(d, 28))) : IntPtr.Zero; bool kept = false;
            try { return Forward(d, msg, w, l, pic, ref kept); } finally { if (pic != IntPtr.Zero && !kept) W.DestroyIcon(pic); }
        }
        static IntPtr Forward(byte[] d, int msg, IntPtr w, IntPtr l, IntPtr pic, ref bool kept)
        {
            IntPtr r = Pass(COPYDATA, w, l);
            // Explorer refuses to add what it already has, which is normal after our broadcast. Programs told "no" keep retrying or skip
            // choosing their message format, so give Explorer the same data as a change; if it accepts, the icon exists and "yes" is true.
            if (msg == 0 && r == IntPtr.Zero && real != IntPtr.Zero)
            {
                var again = (byte[])d.Clone(); again[4] = 1; again[20] = (byte)(again[20] & ~0x10);   // without repeating a notification
                GCHandle pin = GCHandle.Alloc(again, GCHandleType.Pinned); try { r = Give(w, 1, pin.AddrOfPinnedObject(), again.Length); } finally { pin.Free(); }
            }
            if (Trace != null) Trace(d, r);
            try { Apply(d, r != IntPtr.Zero || real == IntPtr.Zero, pic, ref kept); } catch (Exception e) { Log.Write("tray data: " + e); }
            return RealTaskbar() == IntPtr.Zero ? new IntPtr(1) : r;
        }
        public static Action<byte[], IntPtr> Trace; public static Action<byte[], bool, IntPtr> TraceBar; public static bool Quiet;   // for tests; Quiet: no broadcast

        static IntPtr Give(IntPtr sender, int kind, IntPtr data, int size)
        {
            var c = new W.COPY { kind = new IntPtr(kind), size = size, data = data }; IntPtr p = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(W.COPY)));
            try { Marshal.StructureToPtr(c, p, false); IntPtr r; return W.SendMessageTimeout(RealTaskbar(), COPYDATA, sender, p, 2, 4000, out r) == IntPtr.Zero ? IntPtr.Zero : r; } finally { Marshal.FreeHGlobal(p); }
        }

        // SHAppBarMessage: 40 bytes of APPBARDATA, 40 message, 48 shared memory for the answer, 56 sender's process. That memory is made for the
        // process that owns the taskbar window, now us, so Explorer cannot open it: lend it a copy and carry the answer back.
        static IntPtr AppBar(IntPtr w, W.COPY c)
        {
            IntPtr t = RealTaskbar(); if (t == IntPtr.Zero) return IntPtr.Zero;
            var d = new byte[c.size]; Marshal.Copy(c.data, d, 0, d.Length); IntPtr theirs = new IntPtr(BitConverter.ToInt64(d, 48)), mem = IntPtr.Zero, lent = IntPtr.Zero; uint ex = N.Pid(t); const int size = 40;
            try
            {
                if (theirs != IntPtr.Zero) mem = W.SHLockShared(theirs, me);
                if (mem != IntPtr.Zero) { var a = new byte[size]; Marshal.Copy(mem, a, 0, size); lent = W.SHAllocShared(a, size, ex); if (lent != IntPtr.Zero) BitConverter.GetBytes(lent.ToInt64()).CopyTo(d, 48); }
                if (theirs != IntPtr.Zero && lent == IntPtr.Zero) { Log.Write("tray: appbar message without readable data, dropped"); return IntPtr.Zero; }   // never pass on a foreign handle: Explorer can crash on it
                IntPtr r; GCHandle pin = GCHandle.Alloc(d, GCHandleType.Pinned); try { r = Give(w, 0, pin.AddrOfPinnedObject(), d.Length); } finally { pin.Free(); }
                if (lent != IntPtr.Zero) { IntPtr p = W.SHLockShared(lent, ex); if (p != IntPtr.Zero) { var a = new byte[size]; Marshal.Copy(p, a, 0, size); W.SHUnlockShared(p); Marshal.Copy(a, 0, mem, size); } }
                if (TraceBar != null) TraceBar(d, lent != IntPtr.Zero, r); return r;
            }
            finally { if (lent != IntPtr.Zero) W.SHFreeShared(lent, ex); if (mem != IntPtr.Zero) W.SHUnlockShared(mem); }
        }

        static int I(byte[] d, int at) { return at + 4 <= d.Length ? BitConverter.ToInt32(d, at) : 0; }
        static string S(byte[] d, int at, int chars)
        {
            int n = Math.Min(chars * 2, d.Length - at); if (n <= 0) return ""; string s = Encoding.Unicode.GetString(d, at, n & ~1); int z = s.IndexOf('\0'); return (z < 0 ? s : s.Substring(0, z)).Trim();
        }
        static Guid G(byte[] d, int at) { if (at + 16 > d.Length) return Guid.Empty; var b = new byte[16]; Buffer.BlockCopy(d, at, b, 0, 16); return new Guid(b); }

        // 8 byte header (magic, message), then NOTIFYICONDATAW with 32-bit handles, whatever the sender's own size is:
        // 8 size, 12 window, 16 id, 20 flags, 24 callback, 28 icon, 32 tip[128], 288 state, 292 mask, 296 info[256], 808 version, 812 title[64], 940 info flags, 944 guid
        // pic: a copy of the picture; kept becomes true when the list now owns it, otherwise the caller destroys it.
        public static void Apply(byte[] d, bool ok, IntPtr pic, ref bool kept)
        {
            int msg = I(d, 4); if (msg == 3 || msg < 0 || msg > 4) return; bool change = false; TrayIcon learn = null;
            IntPtr h = new IntPtr(I(d, 12)); uint id = (uint)I(d, 16), flags = (uint)I(d, 20); Guid g = (flags & 0x20) != 0 ? G(d, 944) : Guid.Empty;
            lock (gate)
            {
                TrayIcon i = Find(h, id, g);
                if (msg == 2) { if (i != null) { change = i.Shown; list.Remove(i); Drop(i); } }
                else
                {
                    if (!N.IsWindow(h)) return; uint pid = N.Pid(h);
                    if (i == null) { if (!ok && msg != 0) return; i = new TrayIcon { Serial = ++serial, Born = Environment.TickCount }; list.Add(i); }
                    else if (!ok && i.Pid != pid && N.IsWindow(i.Hwnd)) return;   // a second program using somebody else's identity
                    bool was = i.Shown;
                    i.Hwnd = h; i.Id = id; if (g != Guid.Empty) i.Guid = g;
                    if (i.Pid != pid) { string path, app; N.Process(pid, out path, out app); i.Pid = pid; i.Path = path; i.App = app; i.KnownCall = 0; i.Normal = 0; normals.TryGetValue(path + "|" + id, out i.Normal); change = true; }
                    if (msg == 4) i.Version = (uint)I(d, 808);
                    else
                    {
                        if (msg == 0) { i.Version = 0; i.State = 0; i.Added = true; }
                        if ((flags & 1) != 0) i.Callback = (uint)I(d, 24);
                        if ((flags & 2) != 0 && (pic != IntPtr.Zero || i.Pic != IntPtr.Zero)) { Settle(i); if (i.Pic != IntPtr.Zero) W.DestroyIcon(i.Pic); i.Pic = pic; kept = true; i.Stamp++; change = true; }
                        if ((flags & 4) != 0) { string t = S(d, 32, I(d, 8) == 152 ? 64 : 128); if (t != i.Tip) { i.Tip = t; change = true; } }
                        if ((flags & 8) != 0) { uint mask = (uint)I(d, 292); i.State = i.State & ~mask | (uint)I(d, 288) & mask; }
                        i.ShowTip = (flags & 0x80) != 0 || i.ShowTip && msg == 1 && (flags & 4) == 0;
                    }
                    change = change && (was || i.Shown) || was != i.Shown;
                    if (i.Callback != 0 && i.Path != "" && (i.Callback != i.KnownCall || i.Version != i.KnownVer)) { i.KnownCall = i.Callback; i.KnownVer = i.Version; learn = i.Copy(); }
                }
            }
            if (learn != null) Learn(learn); if (change) Tell();
        }
        static TrayIcon Find(IntPtr h, uint id, Guid g)
        {
            if (g != Guid.Empty) { TrayIcon a = list.Find(x => x.Guid == g); if (a != null) return a; }
            return list.Find(x => x.Hwnd == h && x.Id == id && (g == Guid.Empty || x.Guid == Guid.Empty));
        }
        // The picture that was up when the first change came is the everyday one; the first half minute does not count, programs then still show "starting".
        static readonly Dictionary<string, ulong> normals = new Dictionary<string, ulong>(StringComparer.OrdinalIgnoreCase);   // exe|id, for programs that take their icon away and bring it back
        static void Settle(TrayIcon i)
        {
            if (i.Normal != 0 || i.Pic == IntPtr.Zero || Environment.TickCount - i.Born < Young) return; int w, h; byte[] px = Pixels(i.Pic, out w, out h); if (px == null) return;
            i.Normal = Print(px); if (normals.Count > 100) normals.Clear(); normals[i.Path + "|" + i.Id] = i.Normal;
        }
        internal static int Young = 30000;
        static ulong Print(byte[] px) { ulong n = 14695981039346656037; unchecked { foreach (byte b in px) n = (n ^ b) * 1099511628211; } return n == 0 ? 1 : n; }
        static void Drop(TrayIcon i) { if (i.Pic != IntPtr.Zero) W.DestroyIcon(i.Pic); i.Pic = IntPtr.Zero; }
        static void Prune()
        {
            bool gone = false; lock (gate) for (int n = list.Count - 1; n >= 0; n--) { TrayIcon i = list[n]; if (N.IsWindow(i.Hwnd) && N.Pid(i.Hwnd) == i.Pid) continue; Drop(i); list.RemoveAt(n); gone = true; } if (gone) Tell();
        }
        static void Tell()
        {
            Dispatcher u = ui; if (u == null || Changed == null || Interlocked.Exchange(ref pending, 1) == 1) return;
            u.BeginInvoke(new Action(delegate { Interlocked.Exchange(ref pending, 0); Action c = Changed; if (c != null) try { c(); } catch (Exception e) { Log.Write("tray changed: " + e); } }), DispatcherPriority.Background);
        }

        // Shell_NotifyIconGetRect: where is this icon? Known once the icon has been on the panel; otherwise Explorer answers.
        static bool Where(byte[] d, out IntPtr at)
        {
            at = IntPtr.Zero; int part = I(d, 4); RECT r;
            lock (gate) { TrayIcon i = Find(new IntPtr(I(d, 16)), (uint)I(d, 20), G(d, 24)); if (i == null || i.Rect.W <= 0) return false; r = i.Rect; }
            if (part == 1) at = Pack(r.L, r.T); else if (part == 2) at = Pack(r.W, r.H); else return false; return true;
        }
        static IntPtr Pack(int lo, int hi) { return new IntPtr((long)(uint)((lo & 0xFFFF) | (hi << 16))); }

        // Colour and transparency of an icon, straight from its bitmaps.
        static byte[] Pixels(IntPtr icon, out int w, out int h)
        {
            w = h = 0; if (icon == IntPtr.Zero) return null; var i = new W.ICONINFO(); IntPtr dc = IntPtr.Zero;
            try
            {
                if (!W.GetIconInfo(icon, out i)) return null; bool colour = i.color != IntPtr.Zero; W.BITMAP b; if (W.GetObject(colour ? i.color : i.mask, Marshal.SizeOf(typeof(W.BITMAP)), out b) == 0) return null;
                w = b.W; h = colour ? b.H : b.H / 2; if (w < 1 || h < 1 || w > 512 || h > 512) return null;
                dc = W.GetDC(IntPtr.Zero); byte[] mask = Bits(dc, i.mask, w, colour ? h : h * 2), px = colour ? Bits(dc, i.color, w, h) : new byte[w * h * 4]; bool alpha = false;
                if (colour) for (int k = 3; k < px.Length; k += 4) if (px[k] != 0) { alpha = true; break; }
                if (!alpha) for (int k = 0; k < px.Length; k += 4)
                    {
                        bool see = mask[k] == 0; if (!colour) { byte v = mask[k + px.Length]; if (v != 0) see = true; px[k] = px[k + 1] = px[k + 2] = v; }
                        px[k + 3] = see ? (byte)255 : (byte)0;
                    }
                return px;
            }
            finally { if (dc != IntPtr.Zero) W.ReleaseDC(IntPtr.Zero, dc); if (i.color != IntPtr.Zero) N.DeleteObject(i.color); if (i.mask != IntPtr.Zero) N.DeleteObject(i.mask); }
        }
        static byte[] Bits(IntPtr dc, IntPtr bmp, int w, int h)
        {
            var px = new byte[w * h * 4]; var i = new W.BMI { size = 40, w = w, h = -h, planes = 1, bpp = 32 }; W.GetDIBits(dc, bmp, 0, (uint)h, px, ref i, 0); return px;
        }

        // ---- programs that do not answer the broadcast --------------------------------------------------------------

        // Some programs never register again. Ask Explorer which of their windows own an icon, and use what Halo learned about them earlier.
        static readonly Dictionary<string, string> learned = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);   // exe|id -> callback,version
        static string Book { get { return System.IO.Path.Combine(Config.Dir, "tray.txt"); } }
        static void Learned()
        {
            lock (learned) { writing = false; if (learned.Count == 0) try { if (System.IO.File.Exists(Book)) foreach (string s in System.IO.File.ReadAllLines(Book)) { var p = s.Split('\t'); if (p.Length == 2) learned[p[0]] = p[1]; } } catch (Exception e) { Log.Write("tray.txt: " + e.Message); } }
        }
        static void Learn(TrayIcon i)
        {
            if (i.Guid != Guid.Empty || i.Callback >= 0xC000) return;   // registered messages change with every sign-in
            string k = i.Path + "|" + i.Id, v = i.Callback + "," + i.Version, old;
            lock (learned) { if (learned.TryGetValue(k, out old) && old == v || learned.Count > 500) return; learned[k] = v; if (writing) return; writing = true; }
            Later(3000, delegate { string[] all; lock (learned) { writing = false; all = learned.Select(x => x.Key + "\t" + x.Value).ToArray(); } System.IO.File.WriteAllLines(Book, all); });
        }
        static bool writing;
        static void Later(int ms, Action a)
        {
            Thread mine = thread; Timer t = null; t = new Timer(delegate { t.Dispose(); if (thread != mine) return; try { a(); } catch (Exception e) { Log.Write("tray later: " + e.Message); } }); t.Change(ms, Timeout.Infinite);
        }
        static void Adopt()
        {
            IntPtr bar = RealTaskbar(); if (bar == IntPtr.Zero) return; uint ex = N.Pid(bar); HashSet<uint> have; lock (gate) have = new HashSet<uint>(list.Select(x => x.Pid));
            var wins = new List<IntPtr>(); N.EnumProc each = delegate(IntPtr h, IntPtr l) { uint p = N.Pid(h); if (p != me && p != ex && !have.Contains(p)) wins.Add(h); return true; }; N.EnumWindows(each, IntPtr.Zero); GC.KeepAlive(each);
            Dictionary<uint, string> paths = new Dictionary<uint, string>(), apps = new Dictionary<uint, string>(); int n = 0; bool any = false;
            try
            {
                foreach (IntPtr h in wins)
                {
                    uint pid = N.Pid(h); string path, app; if (!paths.TryGetValue(pid, out path)) { N.Process(pid, out path, out app); paths[pid] = path; apps[pid] = app; } if (path == "") continue;
                    var ids = new List<uint> { 0, 1, 2, 3, 100 }; lock (learned) foreach (string k in learned.Keys) if (k.StartsWith(path + "|", StringComparison.OrdinalIgnoreCase)) { uint q; if (uint.TryParse(k.Substring(path.Length + 1), out q) && !ids.Contains(q)) ids.Add(q); }
                    foreach (uint id in ids)
                    {
                        if (++n % 40 == 0) Thread.Sleep(1); if (Window == IntPtr.Zero) return;
                        var ask = new W.NID { cb = Marshal.SizeOf(typeof(W.NID)), h = h, id = id }; RECT at; if (W.Shell_NotifyIconGetRect(ref ask, out at) != 0) continue;   // Explorer does not know this one
                        var i = new TrayIcon { Hwnd = h, Id = id, Pid = pid, Path = path, App = apps[pid], Born = Environment.TickCount }; string known; string[] p;
                        lock (learned) if (learned.TryGetValue(path + "|" + id, out known) && (p = known.Split(',')).Length == 2) { uint.TryParse(p[0], out i.Callback); uint.TryParse(p[1], out i.Version); }

                        try { var v = FileVersionInfo.GetVersionInfo(path); i.Tip = (v.FileDescription ?? "").Trim(); } catch { } if (i.Tip == "") i.Tip = i.Exe;
                        lock (gate) if (Find(h, id, Guid.Empty) == null) { i.Serial = ++serial; list.Add(i); any = true; }
                    }
                }
            }
            finally { if (any) Tell(); }
        }

        // ---- for the panel ------------------------------------------------------------------------------------------

        public static List<TrayIcon> Icons() { lock (gate) return list.Where(x => x.Shown).Select(x => x.Copy()).ToList(); }
        // The picture of this moment as pixels, for any thread but the message pump's.
        public static TrayLook Look(int serial)
        {
            IntPtr mine = IntPtr.Zero; ulong normal = 0; lock (gate) { TrayIcon i = list.Find(x => x.Serial == serial); if (i != null && i.Pic != IntPtr.Zero) { mine = W.CopyIcon(i.Pic); normal = i.Normal; } } if (mine == IntPtr.Zero) return new TrayLook();
            try
            {
                int w, h; byte[] px = Pixels(mine, out w, out h); if (px == null) return new TrayLook();
                var s = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, w * 4); s.Freeze(); return new TrayLook { Pic = s, Odd = normal != 0 && Print(px) != normal };
            }
            finally { W.DestroyIcon(mine); }
        }
        public static List<TrayIcon> Everything() { lock (gate) return list.Select(x => x.Copy()).ToList(); }
        public static void At(int serial, RECT r) { lock (gate) { TrayIcon i = list.Find(x => x.Serial == serial); if (i != null) i.Rect = r; } }

        public const uint MOVE = 0x200, LDOWN = 0x201, LUP = 0x202, LDBL = 0x203, RDOWN = 0x204, RUP = 0x205, MDOWN = 0x207, MUP = 0x208, MENU = 0x7B, SELECT = 0x400, POPOPEN = 0x406, POPCLOSE = 0x407;

        // Tells the program what happened to its icon, in the format it asked for. Never waits.
        public static void Send(int serial, uint msg) { POINT p; N.GetCursorPos(out p); Send(serial, msg, p); }
        public static void Send(int serial, uint msg, POINT p)   // p: where it happened on the screen
        {
            TrayIcon i; lock (gate) { i = list.Find(x => x.Serial == serial); if (i != null) i = i.Copy(); } if (i == null) return;
            if (i.Callback == 0)
            {
                if (msg == LUP && i.Blind) Apps.Open(i.Exe.Equals("SecurityHealthSystray", StringComparison.OrdinalIgnoreCase) ? "windowsdefender:" : i.Path, null);
                return;
            }
            if (msg == MENU || msg == SELECT) { if (i.Version < 3) return; }
            if (msg != MOVE && msg != POPOPEN && msg != POPCLOSE) W.AllowSetForegroundWindow(i.Pid);   // so its menu or window can come to the front
            if (i.Version >= 4) W.SendNotifyMessage(i.Hwnd, i.Callback, Pack(p.X, p.Y), Pack((int)msg, (int)i.Id));
            else W.SendNotifyMessage(i.Hwnd, i.Callback, new IntPtr((long)i.Id), new IntPtr((long)msg));
        }
    }

    // The arrow on the bar: every program in the background as a tile from Halo's own icon set, with its name. The live tray picture appears as a small badge when it has something to say.
    public static class TrayPanel
    {
        const double CellW = 72, CellH = 80, Pic = 44; static readonly Brush Soft = Ui.B(200, 255, 255, 255), Plate = Ui.B(245, 26, 28, 36), Mark = Ui.B(120, 255, 255, 255);
        class Slot
        {
            public Border Box, Badge, Plate; public Image Img, Small; public TextBlock Name; public TrayIcon Icon; public ToolTip Tip; public int Stamp = -1; public bool Busy, Again; public volatile bool Live;   // Live: the tile itself is the tray picture
            public readonly ScaleTransform Size = new ScaleTransform(1, 1); public readonly TranslateTransform Lift = new TranslateTransform(); public SolidColorBrush Back; public bool Lit;
        }

        public static void Toggle(Bar b, int anchorX) { if (Flyout.Toggle("tray")) Show(b, anchorX, "tray", Tray.Icons, Tray.Look, -1); }
        // Optional: paints the tiles some time after sign-in, so that even the first opening is instant.
        public static void Warm(double scale) { foreach (TrayIcon i in Tray.Icons()) { int n = i.Serial; Icons.Later(i.App, i.Path, Pretty(i.Exe), Px(scale), () => Tray.Look(n).Pic, p => { }); Describe(i.Path, null); } }
        static int Px(double scale) { return (int)Math.Ceiling(Pic * Math.Max(2, scale)); }

        // lit: for pictures, the tile drawn as if the mouse were on it
        internal static void Show(Bar b, int anchorX, string kind, Func<List<TrayIcon>> from, Func<int, TrayLook> look, int lit)
        {
            var first = from().OrderBy(x => Known(x) ?? Pretty(x.Exe), StringComparer.CurrentCultureIgnoreCase).ToList(); int cols = first.Count > 8 ? 5 : 4; double wide = cols * CellW;
            var title = Ui.T("Background apps", 15, null, true); title.HorizontalAlignment = HorizontalAlignment.Left; var count = Ui.T("", 12, Ui.Dim, false); count.HorizontalAlignment = HorizontalAlignment.Right;
            var head = new Grid { Margin = new Thickness(8, 1, 8, 10) }; head.Children.Add(title); head.Children.Add(count);
            var grid = new WrapPanel { Width = wide, HorizontalAlignment = HorizontalAlignment.Center };
            var view = new ScrollViewer { Content = grid, MaxHeight = Math.Max(CellH * 2, Math.Floor(b.M.Full.H / b.M.Scale * 0.65 / CellH) * CellH), VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
            var ring = new Logo(40) { Opacity = 0.85, HorizontalAlignment = HorizontalAlignment.Center }; Func<string, double, Brush, TextBlock> line = (s, z, c) => { var t = Ui.T(s, z, c, false); t.HorizontalAlignment = HorizontalAlignment.Center; return t; };
            var none = Ui.Col(ring, line("All quiet", 13, null).At(0, 10, 0, 0), line("Apps running in the background appear here", 11.5, Ui.Dim).At(0, 3, 0, 0)).At(0, 14, 0, 20);
            var body = Ui.Col(head, view, none); var slots = new Dictionary<int, Slot>(); Slot over = null; bool byKey = false, gone = false, popped = false; Flyout f = null; int lastMove = 0;
            var rest = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };   // hover long enough: programs with their own hover window open it
            var close = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(Math.Max(200, Math.Min(600, Native.GetDoubleClickTime()))) };   // stays for a possible second click
            var soon = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(160) };   // however often programs update, the panel follows at most six times a second

            // The menu that a program shows after a right click takes the focus. The panel stays while that menu is open, and closes when you go somewhere else.
            bool menu = false, seen = false; int asked = 0, quiet = 0; uint whose = 0; POINT spot = new POINT(); var guard = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(70) };
            Action<TrayIcon, POINT> expect = (i, p) => { menu = true; seen = false; quiet = 0; asked = Environment.TickCount; whose = i.Pid; spot = p; guard.Start(); };
            guard.Tick += delegate
            {
                if (gone || f == null) { guard.Stop(); return; } IntPtr front = N.GetForegroundWindow(); bool open = MenuOpen(front, whose, spot, f.H); if (open) { seen = true; quiet = 0; return; } int passed = unchecked(Environment.TickCount - asked); if (!seen && passed < 1500) return; if (seen && ++quiet < 3) return;
                guard.Stop(); menu = false; if (front == f.H) return; POINT p; N.GetCursorPos(out p); if (N.Rect(f.H).Has(p.X, p.Y) || !seen && (front == IntPtr.Zero || N.Pid(front) == whose && !N.IsWindowVisible(front))) { N.Focus(f.H); f.Activate(); return; } f.Shut();
            };
            Action leave = delegate { rest.Stop(); if (popped && over != null) Tray.Send(over.Icon.Serial, Tray.POPCLOSE); popped = false; };
            Action<Slot, bool> pick = (s, key) =>
            {
                if (over == s && byKey == key) return; if (over != s) leave(); Slot was = over; over = s; byKey = key; if (was != null && was != s) Light(was, false, false); if (s != null) Light(s, true, key);
            };
            POINT keyAt = new POINT(); Func<bool> still = () => { POINT p; N.GetCursorPos(out p); return byKey && over != null && p.X == keyAt.X && p.Y == keyAt.Y; };   // WPF also reports a move when things shift under a resting mouse
            rest.Tick += delegate { rest.Stop(); if (over != null && !byKey && over.Icon.Version >= 4 && !over.Icon.ShowTip) { popped = true; Tray.Send(over.Icon.Serial, Tray.POPOPEN); } };
            close.Tick += delegate { close.Stop(); if (f != null && !gone) f.Shut(); };
            Func<Slot, RECT> where = s =>
            {
                if (PresentationSource.FromVisual(s.Box) == null) return new RECT(); Point p = s.Box.PointToScreen(new Point(0, 0)), q = s.Box.PointToScreen(new Point(s.Box.ActualWidth, s.Box.ActualHeight)); var r = new RECT((int)p.X, (int)p.Y, (int)q.X, (int)q.Y); Tray.At(s.Icon.Serial, r); return r;
            };

            Action<Slot> face = s =>
            {
                int n = s.Icon.Serial; Func<BitmapSource> spare = () => { TrayLook l = look(n); s.Live = l != null && l.Pic != null; return s.Live ? l.Pic : null; };
                Action<ImageSource> show = p => { if (gone) return; bool fade = s.Img.Source == null; s.Img.Source = p; s.Plate.Visibility = Visibility.Collapsed; if (fade) Grow(s.Img, UIElement.OpacityProperty, 0, 1, 160); };
                if (App.Preview) { ImageSource done = null; var stop = new DispatcherFrame(); done = Icons.Later(s.Icon.App, s.Icon.Path, Pretty(s.Icon.Exe), Px(b.M.Scale), spare, p => { done = p; stop.Continue = false; }); if (done == null) Dispatcher.PushFrame(stop); show(done); return; }
                ImageSource now = Icons.Later(s.Icon.App, s.Icon.Path, Pretty(s.Icon.Exe), Px(b.M.Scale), spare, show); if (now != null) show(now);
            };
            Action<Slot, TrayLook> badge = (s, l) =>
            {
                bool on = !s.Live && l != null && l.Pic != null && (l.Odd || Signals(s.Icon)); if (on) s.Small.Source = l.Pic; if (on == (s.Badge.Visibility == Visibility.Visible)) return;
                s.Badge.Visibility = on ? Visibility.Visible : Visibility.Collapsed; if (on) { var z = (ScaleTransform)s.Badge.RenderTransform; Grow(z, ScaleTransform.ScaleXProperty, 0.4, 1, 240); Grow(z, ScaleTransform.ScaleYProperty, 0.4, 1, 240); } else s.Small.Source = null;
            };
            Action<Slot> check = null; check = s =>
            {
                if (App.Preview) { badge(s, look(s.Icon.Serial)); return; } if (s.Busy) { s.Again = true; return; } s.Busy = true; int n = s.Icon.Serial; Dispatcher home = s.Box.Dispatcher;
                ThreadPool.QueueUserWorkItem(delegate
                {
                    TrayLook l = null; try { l = look(n); } catch (Exception e) { Log.Write("tray picture: " + e.Message); }
                    home.BeginInvoke(new Action(delegate { s.Busy = false; if (gone) return; badge(s, l); if (s.Again) { s.Again = false; check(s); } }));
                });
            };

            Func<TrayIcon, Slot> make = icon =>
            {
                var s = new Slot { Icon = icon, Img = new Image { Width = Pic, Height = Pic }, Small = new Image { Width = 16, Height = 16 }, Plate = new Border { Width = Pic - 4, Height = Pic - 4, CornerRadius = new CornerRadius(10), Background = Ui.Faint } };
                RenderOptions.SetBitmapScalingMode(s.Img, BitmapScalingMode.HighQuality); RenderOptions.SetBitmapScalingMode(s.Small, BitmapScalingMode.HighQuality);
                s.Badge = new Border { Child = s.Small, Width = 22, Height = 22, CornerRadius = new CornerRadius(7), Background = Plate, BorderBrush = Ui.Line, BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, -6, -5), Visibility = Visibility.Collapsed, RenderTransform = new ScaleTransform(1, 1), RenderTransformOrigin = new Point(0.5, 0.5) };
                var move = new TransformGroup(); move.Children.Add(s.Size); move.Children.Add(s.Lift);
                var tile = new Grid { Width = Pic, Height = Pic, Margin = new Thickness(0, 7, 0, 0), HorizontalAlignment = HorizontalAlignment.Center, RenderTransform = move, RenderTransformOrigin = new Point(0.5, 0.5) }; tile.Children.Add(s.Plate); tile.Children.Add(s.Img); tile.Children.Add(s.Badge);
                s.Name = Ui.T("", 11.5, Soft, false).At(3, 5, 3, 0); s.Name.HorizontalAlignment = HorizontalAlignment.Center; s.Back = new SolidColorBrush(Color.FromArgb(1, 255, 255, 255));
                s.Box = new Border { Child = Ui.Col(tile, s.Name), Width = CellW, Height = CellH, CornerRadius = new CornerRadius(10), Background = s.Back, BorderThickness = new Thickness(1.5), BorderBrush = Brushes.Transparent };
                s.Tip = Hint(); s.Tip.PlacementTarget = s.Box; s.Box.ToolTip = s.Tip; ToolTipService.SetInitialShowDelay(s.Box, 500); ToolTipService.SetShowDuration(s.Box, 20000); s.Tip.Opened += delegate { Say(s); };
                bool held = false, twice = false;
                s.Box.MouseEnter += delegate { if (still()) return; pick(s, false); where(s); rest.Stop(); rest.Start(); };
                s.Box.MouseLeave += delegate { held = false; if (over == s && !byKey) pick(null, false); };
                s.Box.MouseMove += delegate { if (still()) return; if (over != s || byKey) pick(s, false); int t = Environment.TickCount; if (Math.Abs((double)t - lastMove) < 60) return; lastMove = t; Tray.Send(s.Icon.Serial, Tray.MOVE); };
                s.Box.MouseDown += delegate(object o, MouseButtonEventArgs e)
                {
                    e.Handled = true; leave(); where(s); int n = s.Icon.Serial;
                    if (e.ChangedButton == MouseButton.Left) { close.Stop(); held = true; twice = e.ClickCount == 2; Press(s, 0.92, 90); Tray.Send(n, twice ? Tray.LDBL : Tray.LDOWN); }
                    else if (e.ChangedButton == MouseButton.Right) { close.Stop(); Press(s, 0.92, 90); Tray.Send(n, Tray.RDOWN); }
                    else if (e.ChangedButton == MouseButton.Middle) Tray.Send(n, Tray.MDOWN);
                };
                s.Box.MouseUp += delegate(object o, MouseButtonEventArgs e)
                {
                    e.Handled = true; Press(s, s.Lit ? 1.06 : 1, 220); int n = s.Icon.Serial;
                    if (e.ChangedButton == MouseButton.Left) { if (!held) return; held = false; Tray.Send(n, Tray.LUP); if (!twice) Tray.Send(n, Tray.SELECT); if (twice || s.Icon.Blind) f.Shut(); else close.Start(); }
                    else if (e.ChangedButton == MouseButton.Right) { POINT p; N.GetCursorPos(out p); expect(s.Icon, p); Tray.Send(n, Tray.RUP); Tray.Send(n, Tray.MENU); }
                    else if (e.ChangedButton == MouseButton.Middle) Tray.Send(n, Tray.MUP);
                };
                return s;
            };
            Action fill = delegate
            {
                if (gone) return; var now = f == null ? first : from(); var ids = new HashSet<int>(now.Select(x => x.Serial)); int had = slots.Count;
                foreach (int k in slots.Keys.Where(k => !ids.Contains(k)).ToList()) { Slot s = slots[k]; if (over == s) { rest.Stop(); popped = false; over = null; } s.Tip.IsOpen = false; grid.Children.Remove(s.Box); slots.Remove(k); }
                foreach (TrayIcon i in now)
                {
                    Slot s; bool fresh = !slots.TryGetValue(i.Serial, out s); if (fresh) { s = make(i); slots[i.Serial] = s; grid.Children.Add(s.Box); }
                    bool other = fresh || s.Icon.Path != i.Path, text = s.Icon.Tip != i.Tip; s.Icon = i;
                    if (other) { s.Live = false; face(s); Describe(i.Path, delegate { if (!gone) Label(s); }); } if (other || text) { Label(s); if (s.Tip.IsOpen) Say(s); }
                    if (s.Stamp != i.Stamp) { s.Stamp = i.Stamp; if (s.Live) { if (!other) face(s); } else if (i.Normal != 0 || Signals(i)) check(s); }
                }
                none.Visibility = slots.Count == 0 ? Visibility.Visible : Visibility.Collapsed; view.Visibility = slots.Count == 0 ? Visibility.Collapsed : Visibility.Visible; count.Text = slots.Count == 0 ? "" : slots.Count == 1 ? "1 app" : slots.Count + " apps";
                if (f != null && had != slots.Count) f.Dispatcher.BeginInvoke(new Action(delegate { if (!gone && Flyout.Open == f) f.Refit(); }), DispatcherPriority.Loaded);
            };
            fill(); if (lit >= 0) Light(((IEnumerable<Slot>)slots.Values).ElementAt(lit), true, false); f = new Flyout(b.M, kind, body, wide + 26); f.Stay = () => menu;
            soon.Tick += delegate { soon.Stop(); fill(); };
            if (!App.Preview)
            {
                Action changed = delegate { if (!soon.IsEnabled) soon.Start(); }; Tray.Changed += changed; f.Closed += delegate { leave(); gone = true; close.Stop(); soon.Stop(); guard.Stop(); Tray.Changed -= changed; };
                f.PreviewKeyDown += delegate(object o, KeyEventArgs e)
                {
                    Key k = e.Key == Key.System ? e.SystemKey : e.Key; int n = grid.Children.Count; if (n == 0 || e.Handled || Flyout.Open != f) return; int at = over == null ? -1 : grid.Children.IndexOf(over.Box), to = at; bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
                    if (k == Key.Right || k == Key.Tab && !shift) to = at < 0 ? 0 : k == Key.Tab ? (at + 1) % n : Math.Min(n - 1, at + 1); else if (k == Key.Left || k == Key.Tab) to = at < 0 ? n - 1 : k == Key.Tab ? (at + n - 1) % n : Math.Max(0, at - 1);
                    else if (k == Key.Down) to = at < 0 ? 0 : at + cols < n ? at + cols : at / cols < (n - 1) / cols ? n - 1 : at; else if (k == Key.Up) to = at < 0 ? n - 1 : at >= cols ? at - cols : at; else if (k == Key.Home) to = 0; else if (k == Key.End) to = n - 1;
                    else
                    {
                        bool go = k == Key.Enter || k == Key.Space, context = k == Key.Apps || k == Key.F10 && shift; if (!go && !context) return; e.Handled = true; if (over == null || e.IsRepeat) return;
                        Slot s = over; leave(); RECT r = where(s); var p = new POINT { X = (r.L + r.R) / 2, Y = (r.T + r.B) / 2 }; int id = s.Icon.Serial;
                        if (context) { expect(s.Icon, p); Tray.Send(id, Tray.RDOWN, p); Tray.Send(id, Tray.RUP, p); Tray.Send(id, Tray.MENU, p); } else { Tray.Send(id, Tray.LDOWN, p); Tray.Send(id, Tray.LUP, p); Tray.Send(id, Tray.SELECT, p); f.Shut(); }
                        return;
                    }
                    e.Handled = true; Slot next = slots.Values.FirstOrDefault(x => x.Box == grid.Children[to]); if (next == null) return; N.GetCursorPos(out keyAt); pick(next, true); next.Box.BringIntoView();
                };
            }
            f.Drop(anchorX, b.Under, true);
        }

        // An ordinary Windows menu, or a small window of the program itself near the place that was clicked (some draw their own menu).
        static bool MenuOpen(IntPtr front, uint pid, POINT at, IntPtr panel)
        {
            IntPtr h = IntPtr.Zero; for (int i = 0; i < 40 && (h = N.FindWindowEx(IntPtr.Zero, h, "#32768", null)) != IntPtr.Zero; i++) if (N.IsWindowVisible(h)) return true;
            return front != IntPtr.Zero && front != panel && N.IsWindowVisible(front) && N.Pid(front) == pid && Near(N.Rect(front), at);
        }
        internal static bool Near(RECT r, POINT p) { return r.W > 20 && r.H > 20 && r.W < 640 && r.H < 900 && p.X > r.L - 60 && p.X < r.R + 60 && p.Y > r.T - 60 && p.Y < r.B + 60; }

        // ---- look and movement
        static void Go(System.Windows.Media.Animation.IAnimatable a, DependencyProperty p, double to, int ms) { if (Config.Now.AnimationMs == 0 || App.Preview) { a.BeginAnimation(p, null); ((DependencyObject)a).SetValue(p, to); } else a.BeginAnimation(p, Ui.Ease(to, ms)); }
        static void Grow(System.Windows.Media.Animation.IAnimatable a, DependencyProperty p, double from, double to, int ms) { if (Config.Now.AnimationMs != 0 && !App.Preview) a.BeginAnimation(p, Ui.From(from, to, 0, ms)); }
        static void Press(Slot s, double to, int ms) { Go(s.Size, ScaleTransform.ScaleXProperty, to, ms); Go(s.Size, ScaleTransform.ScaleYProperty, to, ms); }
        static void Light(Slot s, bool on, bool key)
        {
            s.Lit = on; Press(s, on ? 1.06 : 1, 200); Go(s.Lift, TranslateTransform.YProperty, on ? -2 : 0, 200); s.Name.Foreground = on ? Ui.White : Soft; s.Box.BorderBrush = on && key ? Mark : Brushes.Transparent;
            Color c = Color.FromArgb((byte)(on ? 26 : 1), 255, 255, 255); if (Config.Now.AnimationMs == 0 || App.Preview) { s.Back.BeginAnimation(SolidColorBrush.ColorProperty, null); s.Back.Color = c; } else s.Back.BeginAnimation(SolidColorBrush.ColorProperty, new System.Windows.Media.Animation.ColorAnimation(c, Ui.Ms(on ? 110 : 190)));
        }
        static ControlTemplate glass;
        static ToolTip Hint()
        {
            if (glass == null)
            {
                var b = new FrameworkElementFactory(typeof(Border)); b.SetValue(Border.BackgroundProperty, Plate); b.SetValue(Border.BorderBrushProperty, Ui.Line); b.SetValue(Border.BorderThicknessProperty, new Thickness(1)); b.SetValue(Border.CornerRadiusProperty, new CornerRadius(8)); b.SetValue(Border.PaddingProperty, new Thickness(11, 7, 11, 8));
                b.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter))); glass = new ControlTemplate(typeof(ToolTip)) { VisualTree = b }; glass.Seal();
            }
            return new ToolTip { Template = glass, HasDropShadow = false, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom, VerticalOffset = 2, FontFamily = Ui.Font, Content = "" };
        }
        static void Say(Slot s) { s.Tip.Content = Words(s.Icon); }
        // The first line stands out; the rest is what the program tells about itself.
        internal static FrameworkElement Words(TrayIcon i)
        {
            var l = i.Tip.Split('\n').Select(x => x.Trim()).Where(x => x != "").ToList(); if (l.Count == 0) l.Add(Friendly(i)); if (i.Blind) l.Add("Click to open");
            var p = new StackPanel { MaxWidth = 320 }; for (int n = 0; n < l.Count; n++) { var t = Ui.T(l[n], n == 0 ? 12.5 : 12, n == 0 ? Ui.White : Soft, n == 0); t.TextWrapping = TextWrapping.Wrap; t.TextTrimming = TextTrimming.None; if (n > 0) t.Margin = new Thickness(0, 2, 0, 0); p.Children.Add(t); } return p;
        }

        // ---- names
        static readonly Dictionary<string, string> names = Names("securityhealthsystray=Security;steelseriesgg,steelseriesggclient,steelseriesengine=SteelSeries;lghub,lghub_agent,lghub_system_tray=G HUB;medal=Medal;nvidia app,nvcontainer=NVIDIA;onedrive=OneDrive;riotclientservices,riotclientux=Riot Client;vgtray=Vanguard;" +
            "battle.net=Battle.net;wallpaper32,wallpaper64=Wallpaper;portmaster,portmaster-app=Portmaster;protonvpn,protonvpn.client=Proton VPN;protondrive=Proton Drive;fdm=Downloads;epicgameslauncher=Epic Games;steam,steamwebhelper=Steam;discord,discordptb,discordcanary=Discord;spotify=Spotify;claude=Claude;" +
            "ms-teams,teams=Teams;slack=Slack;telegram=Telegram;whatsapp,whatsapp.root=WhatsApp;signal=Signal;obs64,obs32=OBS;eadesktop,eabackgroundservice=EA app;galaxyclient=GOG Galaxy;upc,ubisoftconnect=Ubisoft;msiafterburner=Afterburner;rtss=RivaTuner;icue=iCUE;docker desktop=Docker;tailscale-ipn=Tailscale;" +
            "googledrivefs=Google Drive;dropbox=Dropbox;1password=1Password;bitwarden=Bitwarden;keepassxc=KeePassXC;qbittorrent=qBittorrent;everything,everything64=Everything;powertoys=PowerToys;sharex=ShareX;nordvpn=NordVPN;rtkauduservice64,ravcpl64=Realtek;taskmgr=Task Manager");
        static Dictionary<string, string> Names(string all) { var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); foreach (string row in all.Split(';')) { var p = row.Split('='); foreach (string k in p[0].Split(',')) d[k] = p[1]; } return d; }
        // Programs whose tray picture always tells their state.
        static bool Signals(TrayIcon i) { string e = i.Exe.ToLowerInvariant(); return e == "securityhealthsystray" || e == "onedrive" || e == "protonvpn.client" || e == "protonvpn" || e == "portmaster" || e == "portmaster-app"; }
        static string Known(TrayIcon i)
        {
            string e = i.Exe, s; if (e.StartsWith("icloud", StringComparison.OrdinalIgnoreCase)) return "iCloud"; if ((e.Equals("opera", StringComparison.OrdinalIgnoreCase) || e.Equals("browser_assistant", StringComparison.OrdinalIgnoreCase)) && i.Path.IndexOf("\\opera", StringComparison.OrdinalIgnoreCase) >= 0) return i.Path.IndexOf("\\opera gx\\", StringComparison.OrdinalIgnoreCase) >= 0 ? "Opera GX" : "Opera";
            return names.TryGetValue(e, out s) ? s : null;
        }
        internal static string Friendly(TrayIcon i)
        {
            string s = Known(i); if (s != null) return s; lock (told) told.TryGetValue(i.Path, out s); if (string.IsNullOrEmpty(s)) s = Tidy(i.Tip); return s != "" ? s : Pretty(i.Exe);
        }
        static void Label(Slot s) { string n = Friendly(s.Icon); if (s.Name.Text != n) { s.Name.Text = n; System.Windows.Automation.AutomationProperties.SetName(s.Box, n); } }
        static readonly Dictionary<string, string> told = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);   // path -> name from the file's description
        static void Describe(string path, Action done)
        {
            if (path == "") return; lock (told) if (told.ContainsKey(path)) return; Dispatcher home = Dispatcher.CurrentDispatcher;
            WaitCallback read = delegate
            {
                string s = ""; try { s = Tidy(FileVersionInfo.GetVersionInfo(path).FileDescription ?? ""); } catch { } string low = s.ToLowerInvariant(); if (low == "electron" || low == "application" || low.StartsWith("java") || low == "python" || low.StartsWith("autohotkey") || low == "node.js") s = "";
                lock (told) { if (told.Count > 200) told.Clear(); told[path] = s; } if (done != null && !App.Preview) home.BeginInvoke(done);
            };
            if (App.Preview) read(null); else ThreadPool.QueueUserWorkItem(read);
        }
        // "Contoso Sync(R) Tray - connected" -> "Contoso Sync"
        internal static string Tidy(string s)
        {
            s = s.Split('\n')[0]; foreach (string c in new[] { "\u00AE", "\u2122", "\u00A9", "(R)", "(TM)" }) s = s.Replace(c, ""); foreach (string c in new[] { " - ", " \u2013 ", " \u2014 ", " | ", ": ", " (" }) { int n = s.IndexOf(c); if (n > 1) s = s.Substring(0, n); } s = s.Trim();
            foreach (string c in new[] { ".exe", " system tray", " tray icon", " tray", " application", " notifier" }) if (s.Length > c.Length + 1 && s.EndsWith(c, StringComparison.OrdinalIgnoreCase)) s = s.Substring(0, s.Length - c.Length).Trim();
            if (s.Length > 12 && s.StartsWith("Microsoft ")) s = s.Substring(10); while (s.Length > 13 && s.LastIndexOf(' ') > 2) s = s.Substring(0, s.LastIndexOf(' ')).Trim(); return s;
        }
        static string Pretty(string s) { return s == "" ? "Unknown app" : char.ToUpper(s[0]) + s.Substring(1).Replace('_', ' '); }
        static class Native { [DllImport("user32.dll")] public static extern uint GetDoubleClickTime(); }
    }
}

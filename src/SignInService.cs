using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;

namespace HaloSignIn
{
    // Watches for the sign-in and lock screen and starts the picture there. It reads no user files, opens no network and no way in for other programs.
    // Runs as Halo.exe --signin-service from a copy in Program Files that only an administrator can change. Talks to Windows' service manager directly: that needs no extra library.
    static class HaloService
    {
        public const string Id = "HaloSignIn"; static readonly object gate = new object(); static Keeper keeper; static Timer timer; static bool ticking; static IntPtr handle; static readonly ManualResetEvent over = new ManualResetEvent(false);
        [StructLayout(LayoutKind.Sequential)] struct STATUS { public int Type, State, Accepts, Exit, Own, Check, Hint; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct ENTRY { public string Name; public ServiceMain Main; }
        [StructLayout(LayoutKind.Sequential)] struct SESSION { public int Size, Id; }
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void ServiceMain(int n, IntPtr args); [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Handler(int control, int what, IntPtr data, IntPtr context);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool StartServiceCtrlDispatcher([In] ENTRY[] table);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr RegisterServiceCtrlHandlerEx(string name, Handler h, IntPtr context);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool SetServiceStatus(IntPtr h, ref STATUS s);
        static readonly ServiceMain main = Main; static readonly Handler hear = Hear;   // kept, because Windows calls them
        const int Stopped = 1, Starting = 2, Running = 4;

        // Returns when the service has ended. Started by hand it ends at once.
        public static int Run() { return StartServiceCtrlDispatcher(new[] { new ENTRY { Name = Id, Main = main }, new ENTRY() }) ? 0 : 1; }
        static void Tell(int state) { var s = new STATUS { Type = 0x10, State = state, Accepts = state == Running ? 1 | 4 | 0x80 : 0, Hint = state == Starting ? 10000 : 0 }; SetServiceStatus(handle, ref s); }   // stop, shutdown, sessions
        static void Main(int n, IntPtr args)
        {
            handle = RegisterServiceCtrlHandlerEx(Id, hear, IntPtr.Zero); if (handle == IntPtr.Zero) return; Tell(Starting);
            try { lock (gate) { keeper = new Keeper(new RealWorld(AppDomain.CurrentDomain.BaseDirectory)); timer = new Timer(delegate { Do(k => k.Tick()); }, null, Timeout.Infinite, Timeout.Infinite); } Tell(Running); Do(k => k.Look()); over.WaitOne(); }
            catch (Exception e) { RealWorld.Note("service: " + e.Message); }
            End(); Tell(Stopped);
        }
        static int Hear(int control, int what, IntPtr data, IntPtr context)
        {
            try
            {
                if (control == 1 || control == 5) { over.Set(); return 0; }
                if (control == 14 && data != IntPtr.Zero) { int s = ((SESSION)Marshal.PtrToStructure(data, typeof(SESSION))).Id; bool? locked = Means(what); Do(k => { k.Heard(s, locked); return true; }); return 0; }
            }
            catch (Exception e) { RealWorld.Note("service: " + e.Message); }
            return control == 4 ? 0 : 120;   // 4: how are you; 120: not known
        }
        // 5 sign-in, 6 sign-out, 7 lock, 8 unlock. The rest: look again.
        internal static bool? Means(int what) { return what == 7 || what == 6 ? true : what == 8 || what == 5 ? false : (bool?)null; }
        static void Do(Func<Keeper, bool> f)
        {
            lock (gate) { if (keeper == null) return; bool more = false; try { more = f(keeper); } catch (Exception e) { RealWorld.Note("service: " + e.Message); try { keeper.Stop(); } catch { } } if (more || keeper.Running) { ticking = true; timer.Change(500, Timeout.Infinite); } else if (ticking) { ticking = false; timer.Change(Timeout.Infinite, Timeout.Infinite); } }
        }
        static void End() { lock (gate) { if (keeper != null) keeper.Stop(); keeper = null; if (timer != null) timer.Dispose(); } }
    }

    class RealWorld : IWorld
    {
        [DllImport("kernel32.dll")] static extern int WTSGetActiveConsoleSessionId();
        [DllImport("wtsapi32.dll", EntryPoint = "WTSQuerySessionInformationW", SetLastError = true)] static extern bool Query(IntPtr server, int session, int what, out IntPtr data, out int size);
        [DllImport("wtsapi32.dll")] static extern void WTSFreeMemory(IntPtr p);
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int n);
        protected readonly string dir; public RealWorld(string d) { dir = d; }
        public virtual int Console() { return WTSGetActiveConsoleSessionId(); }
        public virtual bool SignIn(int s)
        {
            IntPtr p; int n; if (!Query(IntPtr.Zero, s, 5, out p, out n)) return false; string user; try { user = Marshal.PtrToStringUni(p) ?? ""; } finally { WTSFreeMemory(p); } if (user == "") return true;   // nobody there yet
            if (!Query(IntPtr.Zero, s, 25, out p, out n)) return false; try { return n >= 20 && Marshal.ReadInt32(p) == 1 && Marshal.ReadInt32(p, 16) == 0; } finally { WTSFreeMemory(p); }   // 0 = locked
        }
        public virtual bool Allowed() { return GetSystemMetrics(67) == 0 && !File.Exists(Path.Combine(dir, "off.txt")); }
        public void Say(string s) { Note(s); }
        internal static void Note(string s) { try { string f = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "log.txt"); if (File.Exists(f) && new FileInfo(f).Length > 65536) File.Delete(f); File.AppendAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + s + "\r\n"); } catch { } }
        public virtual IPicture Launch(int session, out Start result) { return Picture.Open(Path.Combine(dir, "HaloSignIn.exe"), session, @"winsta0\winlogon", false, "", out result); }
    }

    // One running picture, in a box: it cannot start other programs, touch the clipboard or the screens' settings, and it ends when the service ends.
    sealed class Picture : IPicture
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct STARTUPINFO { public int Size; public string Res, Desktop, Title; public int X, Y, W, H, Cx, Cy, Fill, Flags; public short Show, Res2; public IntPtr Res3, In, Out, Err; }
        [StructLayout(LayoutKind.Sequential)] struct PROCINFO { public IntPtr Process, Thread; public int Pid, Tid; }
        [StructLayout(LayoutKind.Sequential)] struct SIDATTR { public IntPtr Sid; public uint Attr; }
        [StructLayout(LayoutKind.Sequential)] struct LIMITS { public long T1, T2; public uint Flags; public UIntPtr Min, Max; public uint Active; public UIntPtr Aff; public uint Prio, Sched; public ulong I1, I2, I3, I4, I5, I6; public UIntPtr ProcMem, JobMem, Peak1, Peak2; }
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool OpenProcessToken(IntPtr p, uint a, out IntPtr t);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool CreateRestrictedToken(IntPtr t, uint flags, uint nOff, SIDATTR[] off, uint nPriv, IntPtr priv, uint nRes, IntPtr res, out IntPtr o);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool SetTokenInformation(IntPtr t, int what, ref int v, int size);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool SetTokenInformation(IntPtr t, int what, ref SIDATTR v, int size);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CreateProcessAsUser(IntPtr t, string app, StringBuilder cmd, IntPtr a, IntPtr b, bool inherit, uint flags, byte[] env, string dir, ref STARTUPINFO s, out PROCINFO p);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateJobObject(IntPtr a, string n);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool SetInformationJobObject(IntPtr j, int what, ref LIMITS l, int size);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool SetInformationJobObject(IntPtr j, int what, ref uint l, int size);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool AssignProcessToJobObject(IntPtr j, IntPtr p);
        [DllImport("kernel32.dll")] static extern uint ResumeThread(IntPtr t);
        [DllImport("kernel32.dll")] static extern bool TerminateJobObject(IntPtr j, uint c);
        [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr p, uint c);
        [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms);
        [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr p, out int c);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();

        internal static bool SameSession;   // tests only
        IntPtr process, job; EventWaitHandle beat; public int Pid;
        public bool Alive { get { return process != IntPtr.Zero && WaitForSingleObject(process, 0) == 0x102; } }
        public int Code { get { int c; return process != IntPtr.Zero && GetExitCodeProcess(process, out c) ? c : -1; } }
        public bool Beat() { return beat.WaitOne(0); }
        public void Kill() { if (job != IntPtr.Zero) TerminateJobObject(job, 1); if (process != IntPtr.Zero) { TerminateProcess(process, 1); WaitForSingleObject(process, 1000); CloseHandle(process); process = IntPtr.Zero; } if (job != IntPtr.Zero) { CloseHandle(job); job = IntPtr.Zero; } beat.Dispose(); }
        static void Must(bool ok, string what) { if (!ok) throw new Win32Exception(Marshal.GetLastWin32Error(), what + ": error " + Marshal.GetLastWin32Error()); }

        // plain: for tests as an ordinary user (stays in its own session, keeps its own level)
        public static Picture Open(string exe, int session, string desktop, bool plain, string more, out Start result)
        {
            result = Start.Failed; IntPtr own = IntPtr.Zero, t = IntPtr.Zero; IntPtr admin = IntPtr.Zero, level = IntPtr.Zero; var p = new Picture(); var pi = new PROCINFO(); bool done = false;
            try
            {
                if (!File.Exists(exe)) throw new FileNotFoundException("the picture program is missing");
                string name = "Global\\HaloSignIn-" + Guid.NewGuid().ToString("N"); var who = new EventWaitHandleSecurity(); who.AddAccessRule(new EventWaitHandleAccessRule(WindowsIdentity.GetCurrent().User, EventWaitHandleRights.FullControl, AccessControlType.Allow)); bool fresh;
                p.beat = new EventWaitHandle(false, EventResetMode.AutoReset, name, out fresh, who); if (!fresh) throw new InvalidOperationException("name in use");
                // Our own identity, because Windows lets nobody else draw on that desktop, but without a single privilege, without the administrators' group, and one level lower.
                Must(OpenProcessToken(GetCurrentProcess(), 0x18B, out own), "token"); var sid = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null); admin = Bytes(sid); var off = new[] { new SIDATTR { Sid = admin } };
                Must(CreateRestrictedToken(own, 1, 1, off, 0, IntPtr.Zero, 0, IntPtr.Zero, out t), "restricted token"); if (!plain) Must(SetTokenInformation(t, 12, ref session, 4), "session");
                level = Bytes(new SecurityIdentifier("S-1-16-8192")); var ml = new SIDATTR { Sid = level, Attr = 0x20 }; Must(SetTokenInformation(t, 25, ref ml, Marshal.SizeOf(typeof(SIDATTR))), "level");

                p.job = CreateJobObject(IntPtr.Zero, null); Must(p.job != IntPtr.Zero, "job"); var l = new LIMITS { Flags = 0x2000 | 0x400 | 0x100 | 0x8, Active = 1, ProcMem = new UIntPtr(1536u << 20) }; Must(SetInformationJobObject(p.job, 9, ref l, Marshal.SizeOf(typeof(LIMITS))), "job limits");
                // Limits on the clipboard and settings only work for a box in the same session, and the service lives in another one: Windows then refuses the box (error 5). The picture has no privileges anyway.
                if (plain || SameSession) { uint ui = 0x2 | 0x4 | 0x8 | 0x10 | 0x40 | 0x80; Must(SetInformationJobObject(p.job, 4, ref ui, 4), "screen limits"); }

                var si = new STARTUPINFO { Desktop = desktop }; si.Size = Marshal.SizeOf(typeof(STARTUPINFO)); string dir = Path.GetDirectoryName(exe);
                Must(CreateProcessAsUser(t, exe, new StringBuilder("\"" + exe + "\" --signin-view " + name + more), IntPtr.Zero, IntPtr.Zero, false, 0x4 | 0x400 | 0x08000000, plain ? null : Env(), dir, ref si, out pi), "start");
                p.process = pi.Process; p.Pid = pi.Pid; Must(AssignProcessToJobObject(p.job, pi.Process), "into the box"); ResumeThread(pi.Thread); done = true; result = Start.Running; return p;
            }
            finally { if (pi.Thread != IntPtr.Zero) CloseHandle(pi.Thread); if (!done && p.beat != null) p.Kill(); if (own != IntPtr.Zero) CloseHandle(own); if (t != IntPtr.Zero) CloseHandle(t); Marshal.FreeHGlobal(admin); Marshal.FreeHGlobal(level); }
        }
        static IntPtr Bytes(SecurityIdentifier s) { var b = new byte[s.BinaryLength]; s.GetBinaryForm(b, 0); IntPtr p = Marshal.AllocHGlobal(b.Length); Marshal.Copy(b, 0, p, b.Length); return p; }
        // A fixed environment: nothing from machine-wide variables that could load code (profilers, search paths).
        static byte[] Env()
        {
            string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows), sys = Environment.SystemDirectory, prof = Path.Combine(sys, @"config\systemprofile"), drive = win.Substring(0, 2); var v = new System.Collections.Generic.SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            v["APPDATA"] = prof + @"\AppData\Roaming"; v["LOCALAPPDATA"] = prof + @"\AppData\Local"; v["USERPROFILE"] = prof; v["PATH"] = sys + ";" + win; v["ProgramData"] = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData); v["ProgramFiles"] = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles); v["SystemDrive"] = drive; v["SystemRoot"] = win; v["windir"] = win; v["TEMP"] = v["TMP"] = Path.Combine(win, "SystemTemp"); v["NUMBER_OF_PROCESSORS"] = Environment.ProcessorCount.ToString(); v["PROCESSOR_ARCHITECTURE"] = "AMD64";
            var b = new StringBuilder(); foreach (var x in v) b.Append(x.Key + "=" + x.Value + "\0"); b.Append('\0'); return Encoding.Unicode.GetBytes(b.ToString());
        }
    }
}

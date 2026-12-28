using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;
using Edge = System.Windows.Controls.Dock;

namespace Halo
{
    // Halo's task manager. page: "" = the first page, or processes, performance, lighting, startup, optimise. Nothing is measured while it is closed.
    public static class TaskHub
    {
        static TaskWindow open;
        public static void Open(string page)
        {
            try
            {
                if (Flyout.Open != null) Flyout.Open.Shut(); if (App.Preview) return; if (!Parts.On("tasks")) { if (page == "startup") Apps.Windows("ms-settings:startupapps"); else if (page != "optimise") { Windows(); return; } if (page == "startup") return; }
                if (open != null && open.H != IntPtr.Zero && !N.IsWindow(open.H)) open = null; if (open != null) { if (page != "") open.View.Go(page); open.Front(); return; }
                var w = new TaskWindow(); open = w; w.Closed += delegate { if (open == w) open = null; }; w.View.Go(page == "" ? "processes" : page); w.Begin();
            }
            catch (Exception e) { open = null; Log.Write("task manager: " + e); Windows(); }
        }
        // Is this Windows' task manager? By its program, by its name in the list of apps (which differs per version of Windows), or by what it is called in your language.
        static readonly HashSet<string> called = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase) { "Task Manager", "Taakbeheer", "Windows Taakbeheer", "Windows Task Manager", "Task-Manager", "Gestionnaire des t\u00E2ches", "Administrador de tareas", "Gestione attivit\u00E0", "Gerenciador de Tarefas", "Mened\u017Cer zada\u0144" };
        public static bool Is(string target) { if (string.IsNullOrEmpty(target)) return false; string id = target.StartsWith("shell:AppsFolder\\", StringComparison.OrdinalIgnoreCase) ? target.Substring(17) : target; return Named(id, a => { AppItem x = Apps.All.Find(y => string.Equals(y.Id, a, StringComparison.OrdinalIgnoreCase)); return x == null ? "" : x.Name; }); }
        internal static bool Named(string id, Func<string, string> name) { string f = id.Substring(id.LastIndexOfAny(new[] { '\\', '/' }) + 1); return f.Equals("taskmgr", StringComparison.OrdinalIgnoreCase) || f.Equals("taskmgr.exe", StringComparison.OrdinalIgnoreCase) || id.StartsWith("Microsoft.", StringComparison.OrdinalIgnoreCase) && id.IndexOf("TaskManager", StringComparison.OrdinalIgnoreCase) >= 0 || !id.Contains(":") && called.Contains(name(id)); }
        public static bool Owns(IntPtr h) { return open != null && open.H == h; }
        public static string Exe { get { return Path.Combine(Environment.SystemDirectory, "Taskmgr.exe"); } }
        // Microsoft's own, for the rare thing this one does not do.
        public static void Windows() { try { Process.Start(new ProcessStartInfo(Exe) { UseShellExecute = true }); } catch (System.ComponentModel.Win32Exception e) { if (e.NativeErrorCode != 1223) Log.Write("Windows task manager: " + e.Message); } }
    }

    // ================================================================ measuring
    class TaskProc { public int Pid, Threads, Handles; public long Born, Mem; public double Cpu, Gpu, Io; public string Name = "", File = "", Aumid = "", Title = ""; public bool Window; }
    class TaskSnap
    {
        public List<TaskProc> All = new List<TaskProc>(); public double Cpu, Gpu, Disk, Read, Write, Down, Up, Ghz; public double[] Cores = new double[0]; public long MemUsed, MemTotal, GpuMem; public int Threads, Handles; public string Net = ""; public double Took; public TaskGpu Card; public double[] Engines = new double[4]; public double Heat, Hottest, Watt, Dram; public long Commit, CommitMax, Kernel, Packed, Cached, Empty, NetIn, NetOut, Link; public string Address = "", Maker = ""; public List<TaskDrive> Drives = new List<TaskDrive>();
    }

    // What the NVIDIA driver tells about the card. Other makes simply have no Card. The library comes with the driver.
    class TaskGpu
    {
        const string Lib = "nvml.dll"; [StructLayout(LayoutKind.Sequential)] struct MEM { public ulong Total, Free, Used; }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr LoadLibrary(string f);
        [DllImport(Lib)] static extern int nvmlInit_v2(); [DllImport(Lib)] static extern int nvmlShutdown(); [DllImport(Lib)] static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr d);
        [DllImport(Lib)] static extern int nvmlDeviceGetTemperature(IntPtr d, int kind, out uint v); [DllImport(Lib)] static extern int nvmlDeviceGetPowerUsage(IntPtr d, out uint v); [DllImport(Lib)] static extern int nvmlDeviceGetEnforcedPowerLimit(IntPtr d, out uint v);
        [DllImport(Lib)] static extern int nvmlDeviceGetFanSpeed(IntPtr d, out uint v); [DllImport(Lib)] static extern int nvmlDeviceGetClockInfo(IntPtr d, int kind, out uint v); [DllImport(Lib)] static extern int nvmlDeviceGetMemoryInfo(IntPtr d, ref MEM m);
        public int Temp = -1, Watt = -1, MaxWatt = -1, Fan = -1, Core = -1, Mem = -1; public long Used, Total; static IntPtr dev; static bool off;
        public static TaskGpu Read()   // only called on the measuring thread
        {
            if (off) return null; try
            {
                if (dev == IntPtr.Zero) { if (LoadLibrary(Path.Combine(Environment.SystemDirectory, Lib)) == IntPtr.Zero || nvmlInit_v2() != 0) { off = true; return null; } if (nvmlDeviceGetHandleByIndex_v2(0, out dev) != 0) { nvmlShutdown(); off = true; return null; } }
                var g = new TaskGpu(); uint v; if (nvmlDeviceGetTemperature(dev, 0, out v) == 0) g.Temp = (int)v; if (nvmlDeviceGetPowerUsage(dev, out v) == 0) g.Watt = (int)Math.Round(v / 1000.0); if (nvmlDeviceGetEnforcedPowerLimit(dev, out v) == 0) g.MaxWatt = (int)Math.Round(v / 1000.0); if (nvmlDeviceGetFanSpeed(dev, out v) == 0) g.Fan = (int)v;
                if (nvmlDeviceGetClockInfo(dev, 0, out v) == 0) g.Core = (int)v; if (nvmlDeviceGetClockInfo(dev, 2, out v) == 0) g.Mem = (int)v; var m = new MEM(); if (nvmlDeviceGetMemoryInfo(dev, ref m) == 0) { g.Used = (long)m.Used; g.Total = (long)m.Total; } return g;
            }
            catch (DllNotFoundException) { off = true; } catch (EntryPointNotFoundException) { off = true; } return null;
        }
        public static void Close() { if (dev == IntPtr.Zero) return; dev = IntPtr.Zero; try { nvmlShutdown(); } catch { } }   // let the card rest when nobody looks
    }

    // One call to Windows gives every process; two more give the graphics card and the disks. Runs on its own quiet thread.
    class TaskEye : IDisposable
    {
        [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int what, IntPtr buf, int size, out int need);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhOpenQueryW(string src, IntPtr user, out IntPtr q);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhAddEnglishCounterW(IntPtr q, string path, IntPtr user, out IntPtr c);
        [DllImport("pdh.dll")] static extern int PdhCollectQueryData(IntPtr q);
        [DllImport("pdh.dll")] static extern int PdhCloseQuery(IntPtr q);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhGetFormattedCounterArrayW(IntPtr c, uint fmt, ref int size, ref int count, IntPtr buf);
        class Seen { public string File, Aumid, Title; public long Cpu, Io; public int Round; }
        readonly Dictionary<string, Seen> seen = new Dictionary<string, Seen>(); static readonly Dictionary<string, string> titles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        IntPtr buf, pdh, cGpu, cGpuMem, cIdle, cRead, cWrite, cPerf, cWait, cWatt, cStand, cStand2, cStand3, cMod, cFree; List<TaskDrive> drives; long asked; int size = 1 << 20, round; long at, idle, kernel, user; long[] coreIdle, coreAll; readonly Dictionary<string, long[]> net = new Dictionary<string, long[]>(); double mhz;
        readonly AutoResetEvent wake = new AutoResetEvent(false); volatile bool stop; public volatile bool Slow, Sensors = true; Action<TaskSnap> show;

        public TaskEye()
        {
            try { mhz = Convert.ToDouble(Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "~MHz", 0)); } catch { }
        }
        public void Start(Action<TaskSnap> to)
        {
            show = to; new Thread(delegate()
            {
                try
                {
                    Look(); wake.WaitOne(350);   // the first look only sets the starting point
                    while (!stop) { TaskSnap s = Look(); if (stop) break; show(s); wake.WaitOne(Slow ? 5000 : 1000); }
                }
                catch (Exception e) { Log.Write("task manager, measuring: " + e); }
                finally { Free(); }
            }) { IsBackground = true, Name = "tasks", Priority = ThreadPriority.BelowNormal }.Start();
        }
        public void Again() { Slow = false; wake.Set(); }
        public void Dispose() { stop = true; wake.Set(); }
        public void Free() { if (buf != IntPtr.Zero) Marshal.FreeHGlobal(buf); buf = IntPtr.Zero; if (pdh != IntPtr.Zero) PdhCloseQuery(pdh); pdh = IntPtr.Zero; TaskGpu.Close(); }

        bool Ask(int what)
        {
            for (int i = 0; i < 6; i++)
            {
                if (buf == IntPtr.Zero) buf = Marshal.AllocHGlobal(size); int need, r = NtQuerySystemInformation(what, buf, size, out need); if (r == 0) return true;
                if (r != unchecked((int)0xC0000004)) return false; Marshal.FreeHGlobal(buf); buf = IntPtr.Zero; size = Math.Max(size * 2, need + 65536);
            }
            return false;
        }
        static double Rate(double v) { return double.IsNaN(v) || v < 0 ? 0 : v; }
        public TaskSnap Look()
        {
            var clock = Stopwatch.StartNew(); var s = new TaskSnap(); long now = Stopwatch.GetTimestamp(); double sec = at == 0 ? 0 : (now - at) / (double)Stopwatch.Frequency; at = now; round++; int n = Environment.ProcessorCount;
            Dictionary<int, double> gpu = Counters(s); if (Sensors) Disks(s);
            if (Ask(5))
            {
                long p = buf.ToInt64();
                while (true)
                {
                    IntPtr b = new IntPtr(p); int next = Marshal.ReadInt32(b), pid = (int)Marshal.ReadInt64(b, 80);
                    if (pid != 0)
                    {
                        var t = new TaskProc { Pid = pid, Threads = Marshal.ReadInt32(b, 4), Mem = Marshal.ReadInt64(b, 8), Born = Marshal.ReadInt64(b, 32), Handles = Marshal.ReadInt32(b, 96) }; long cpu = Marshal.ReadInt64(b, 40) + Marshal.ReadInt64(b, 48), io = Marshal.ReadInt64(b, 232) + Marshal.ReadInt64(b, 240);
                        int len = Marshal.ReadInt16(b, 56) / 2; IntPtr name = Marshal.ReadIntPtr(b, 64); t.Name = pid == 4 ? "System" : name == IntPtr.Zero ? "" : Marshal.PtrToStringUni(name, len);
                        string k = pid + "|" + t.Born; Seen o; bool old = seen.TryGetValue(k, out o); if (!old) { o = new Seen(); N.Process((uint)pid, out o.File, out o.Aumid); if (o.File == "") o.File = Image(pid); o.Title = Called(o.File, t.Name); seen[k] = o; }
                        if (old && sec > 0) { t.Cpu = Ui.Clamp((cpu - o.Cpu) / 1e7 / sec / n * 100, 0, 100); t.Io = Math.Max(0, (io - o.Io) / sec); } o.Cpu = cpu; o.Io = io; o.Round = round; t.File = o.File; t.Aumid = o.Aumid; t.Title = o.Title; double g; if (gpu.TryGetValue(pid, out g)) t.Gpu = Math.Min(100, g);
                        s.Threads += t.Threads; s.Handles += t.Handles; s.All.Add(t);
                    }
                    if (next == 0) break; p += next;
                }
                foreach (string k in seen.Where(x => x.Value.Round != round).Select(x => x.Key).ToList()) seen.Remove(k);
            }
            long i, ke, u; if (N.GetSystemTimes(out i, out ke, out u)) { long all = ke - kernel + u - user; if (kernel != 0 && all > 0) s.Cpu = Ui.Clamp(100.0 * (all - (i - idle)) / all, 0, 100); idle = i; kernel = ke; user = u; }
            int got; if (buf != IntPtr.Zero && size >= n * 48 && NtQuerySystemInformation(8, buf, n * 48, out got) == 0)   // this one wants the exact size
            {
                s.Cores = new double[n]; bool first = coreAll == null; if (first) { coreAll = new long[n]; coreIdle = new long[n]; }
                for (int c = 0; c < n; c++) { long ci = Marshal.ReadInt64(buf, c * 48), ca = Marshal.ReadInt64(buf, c * 48 + 8) + Marshal.ReadInt64(buf, c * 48 + 16); if (!first && ca > coreAll[c]) s.Cores[c] = Ui.Clamp(100.0 * (1 - (ci - coreIdle[c]) / (double)(ca - coreAll[c])), 0, 100); coreAll[c] = ca; coreIdle[c] = ci; }
            }
            var m = new N.MEMSTAT { Len = (uint)Marshal.SizeOf(typeof(N.MEMSTAT)) }; if (N.GlobalMemoryStatusEx(ref m)) { s.MemTotal = (long)m.Total; s.MemUsed = (long)(m.Total - m.Avail); }
            Wire(s, sec); if (Sensors) { s.Card = TaskGpu.Read(); TaskDeep.Once(); TaskDeep.Memory(s); TaskDeep.Heat(s); } s.Took = clock.Elapsed.TotalMilliseconds; return s;
        }
        // The busiest connection that leads somewhere. A VPN carries the same traffic twice, so adding them up would be wrong.
        void Wire(TaskSnap s, double sec)
        {
            try
            {
                double best = -1;
                foreach (NetworkInterface f in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (f.OperationalStatus != OperationalStatus.Up || f.NetworkInterfaceType == NetworkInterfaceType.Loopback || f.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    var x = f.GetIPv4Statistics(); long[] o; long d = x.BytesReceived, u = x.BytesSent; if (net.TryGetValue(f.Id, out o) && sec > 0 && f.GetIPProperties().GatewayAddresses.Count > 0) { double a = Math.Max(0, (d - o[0]) / sec), b = Math.Max(0, (u - o[1]) / sec); if (a + b > best) { best = a + b; s.Down = a; s.Up = b; s.Net = f.Name; s.Maker = f.Description; s.Link = f.Speed; s.NetIn = d; s.NetOut = u; foreach (var ip in f.GetIPProperties().UnicastAddresses) if (ip.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork) s.Address = ip.Address.ToString(); } } net[f.Id] = new[] { d, u };
                }
            }
            catch (NetworkInformationException) { }
        }
        Dictionary<int, double> Counters(TaskSnap s)
        {
            var by = new Dictionary<int, double>(); if (pdh == IntPtr.Zero)
            {
                if (PdhOpenQueryW(null, IntPtr.Zero, out pdh) != 0) return by; PdhAddEnglishCounterW(pdh, @"\GPU Engine(*)\Utilization Percentage", IntPtr.Zero, out cGpu); PdhAddEnglishCounterW(pdh, @"\GPU Adapter Memory(*)\Dedicated Usage", IntPtr.Zero, out cGpuMem);
                PdhAddEnglishCounterW(pdh, @"\PhysicalDisk(*)\% Idle Time", IntPtr.Zero, out cIdle); PdhAddEnglishCounterW(pdh, @"\PhysicalDisk(*)\Disk Read Bytes/sec", IntPtr.Zero, out cRead); PdhAddEnglishCounterW(pdh, @"\PhysicalDisk(*)\Disk Write Bytes/sec", IntPtr.Zero, out cWrite); PdhAddEnglishCounterW(pdh, @"\Processor Information(_Total)\% Processor Performance", IntPtr.Zero, out cPerf);
                PdhAddEnglishCounterW(pdh, @"\PhysicalDisk(*)\Avg. Disk sec/Transfer", IntPtr.Zero, out cWait); PdhAddEnglishCounterW(pdh, @"\Energy Meter(*)\Power", IntPtr.Zero, out cWatt); PdhAddEnglishCounterW(pdh, @"\Memory\Standby Cache Normal Priority Bytes", IntPtr.Zero, out cStand); PdhAddEnglishCounterW(pdh, @"\Memory\Standby Cache Reserve Bytes", IntPtr.Zero, out cStand2); PdhAddEnglishCounterW(pdh, @"\Memory\Standby Cache Core Bytes", IntPtr.Zero, out cStand3); PdhAddEnglishCounterW(pdh, @"\Memory\Modified Page List Bytes", IntPtr.Zero, out cMod); PdhAddEnglishCounterW(pdh, @"\Memory\Free & Zero Page List Bytes", IntPtr.Zero, out cFree);
            }
            PdhCollectQueryData(pdh); var engine = new Dictionary<string, double>(); var each = new Dictionary<string, double>();
            foreach (var x in Read(cGpu))
            {
                if (!x.Key.StartsWith("pid_") || x.Value <= 0) continue; int a = x.Key.IndexOf('_', 4), pid, t = x.Key.IndexOf("_engtype_"); if (a < 0 || t < a || !int.TryParse(x.Key.Substring(4, a - 4), out pid)) continue; string e = x.Key.Substring(a, t - a), k = pid + x.Key.Substring(t); double v;
                engine.TryGetValue(e, out v); engine[e] = v + x.Value; string kind = x.Key.Substring(t + 9); int slot = kind == "3D" ? 0 : kind == "Copy" ? 1 : kind.StartsWith("VideoDecode") ? 2 : kind.StartsWith("VideoEncode") ? 3 : -1; if (slot >= 0) s.Engines[slot] = Math.Min(100, Math.Max(s.Engines[slot], engine[e])); each.TryGetValue(k, out v); each[k] = v + x.Value; double top; by.TryGetValue(pid, out top); by[pid] = Math.Max(top, v + x.Value);
            }
            s.Gpu = engine.Count == 0 ? 0 : Math.Min(100, engine.Values.Max()); foreach (var x in Read(cGpuMem)) s.GpuMem = Math.Max(s.GpuMem, (long)x.Value);
            idles = Read(cIdle); reads = Read(cRead); writes = Read(cWrite); foreach (var x in idles.Where(x => x.Key == "_Total")) s.Disk = Ui.Clamp(100 - x.Value, 0, 100); s.Read = Rate(One(reads, "_Total")); s.Write = Rate(One(writes, "_Total")); if (Sensors) { foreach (var x in Read(cWatt)) if (x.Key.EndsWith("_pkg", StringComparison.OrdinalIgnoreCase)) s.Watt += Rate(x.Value) / 1000; else if (x.Key.EndsWith("_dram", StringComparison.OrdinalIgnoreCase)) s.Dram += Rate(x.Value) / 1000; foreach (IntPtr c in new[] { cStand, cStand2, cStand3, cMod }) s.Cached += (long)Read(c).Select(x => x.Value).FirstOrDefault(); s.Empty = (long)Read(cFree).Select(x => x.Value).FirstOrDefault(); } s.Ghz = Rate(Read(cPerf).Select(x => x.Value).FirstOrDefault()) / 100 * mhz / 1000; return by;
        }
        List<KeyValuePair<string, double>> idles, reads, writes; static double One(List<KeyValuePair<string, double>> l, string name) { foreach (var x in l) if (x.Key == name) return x.Value; return 0; }
        // Every drive by itself. Its health is asked every ten seconds only; it hardly changes and a sleeping drive should stay asleep.
        void Disks(TaskSnap s)
        {
            if (idles == null) return; var names = idles.Select(x => x.Key).Where(x => x != "_Total" && x.Length > 0 && char.IsDigit(x[0])).ToList(); bool fresh = drives == null || drives.Count(d => d.Letters != "") != names.Count, due = Stopwatch.GetTimestamp() - asked > 10 * Stopwatch.Frequency; if (fresh && (due || drives == null)) drives = TaskDrive.Find(); if (drives == null) return; if (due) asked = Stopwatch.GetTimestamp(); var wait = Read(cWait);
            foreach (TaskDrive d in drives) { string k = names.Find(x => x.Split(' ')[0] == d.No.ToString()); if (k == null) continue; bool other = d.Letters == ""; d.Letters = k.IndexOf(' ') > 0 ? k.Substring(k.IndexOf(' ') + 1) : "-"; if (due || other) { if (!other) d.Ask(false); d.Space(); } d.Busy = Ui.Clamp(100 - One(idles, k), 0, 100); d.Read = Rate(One(reads, k)); d.Write = Rate(One(writes, k)); d.Wait = Rate(One(wait, k)) * 1000; } s.Drives = drives;
        }
        static List<KeyValuePair<string, double>> Read(IntPtr c)
        {
            var l = new List<KeyValuePair<string, double>>(); if (c == IntPtr.Zero) return l; int size = 0, count = 0; const uint fmt = 0x200 | 0x8000; PdhGetFormattedCounterArrayW(c, fmt, ref size, ref count, IntPtr.Zero); if (size == 0) return l;
            IntPtr b = Marshal.AllocHGlobal(size); try { if (PdhGetFormattedCounterArrayW(c, fmt, ref size, ref count, b) == 0) for (int i = 0; i < count; i++) if (Marshal.ReadInt32(b, i * 24 + 8) <= 1) l.Add(new KeyValuePair<string, double>(Marshal.PtrToStringUni(Marshal.ReadIntPtr(b, i * 24)), BitConverter.Int64BitsToDouble(Marshal.ReadInt64(b, i * 24 + 16)))); } finally { Marshal.FreeHGlobal(b); } return l;
        }
        // Windows keeps the path of protected programs to itself, except here; it comes as \\Device\\HarddiskVolume3\\...
        [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int what, ref IMAGE b, int size, IntPtr need);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int QueryDosDevice(string d, StringBuilder to, int max);
        [StructLayout(LayoutKind.Sequential)] struct IMAGE { public IntPtr Pid; public ushort Len, Max; public IntPtr Text; }
        static Dictionary<string, string> disks;
        static string Image(int pid)
        {
            IntPtr t = Marshal.AllocHGlobal(2048); try
            {
                var i = new IMAGE { Pid = new IntPtr(pid), Max = 2048, Text = t }; if (NtQuerySystemInformation(88, ref i, Marshal.SizeOf(typeof(IMAGE)), IntPtr.Zero) != 0 || i.Len == 0) return ""; string p = Marshal.PtrToStringUni(t, i.Len / 2);
                if (disks == null) { var d = new Dictionary<string, string>(); foreach (string l in Environment.GetLogicalDrives()) { var b = new StringBuilder(300); if (QueryDosDevice(l.Substring(0, 2), b, 300) > 0) d[b + "\\"] = l; } disks = d; }
                foreach (var d in disks) if (p.StartsWith(d.Key, StringComparison.OrdinalIgnoreCase)) return d.Value + p.Substring(d.Key.Length); return "";
            }
            finally { Marshal.FreeHGlobal(t); }
        }
        // What the program calls itself; else its file name.
        static string Called(string file, string name)
        {
            string bare = name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name.Substring(0, name.Length - 4) : name; if (file == "") return bare; string t; if (titles.TryGetValue(file, out t)) return t; t = "";
            try { t = (FileVersionInfo.GetVersionInfo(file).FileDescription ?? "").Trim(); } catch { } if (t.Length < 2 || t.Length > 60) t = bare; titles[file] = t; return t;
        }
    }

    // ================================================================ ending
    static class TaskEnd
    {
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint a, bool i, int p);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetProcessTimes(IntPtr h, out long born, out long died, out long k, out long u);
        [DllImport("kernel32.dll")] static extern bool IsProcessCritical(IntPtr h, out bool c);
        static readonly HashSet<string> core = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "system", "secure system", "registry", "memory compression", "memcompression", "smss", "csrss", "wininit", "winlogon", "services", "lsass", "lsaiso", "svchost", "dwm", "fontdrvhost" };
        // Without these Windows stops or signs you out. Halo itself is left through its own menu, which puts the desktop back.
        public static bool Needed(TaskProc p) { string n = p.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? p.Name.Substring(0, p.Name.Length - 4) : p.Name; return core.Contains(n) || Mine(p); }
        public static bool Mine(TaskProc p) { return p.File != "" && string.Equals(p.File, System.Reflection.Assembly.GetExecutingAssembly().Location, StringComparison.OrdinalIgnoreCase); }
        public static string End(TaskProc p, uint code)   // "" done or already gone, "admin", or "needed"
        {
            if (Needed(p)) return "needed"; IntPtr h = OpenProcess(0x1001, false, p.Pid); if (h == IntPtr.Zero) return Marshal.GetLastWin32Error() == 5 ? "admin" : "";
            try { long b, d, k, u; if (!GetProcessTimes(h, out b, out d, out k, out u) || b != p.Born) return ""; bool c; if (IsProcessCritical(h, out c) && c) return "needed"; return N.TerminateProcess(h, code) || d != 0 ? "" : "admin"; }   // the number may belong to another program by now
            finally { CloseHandle(h); }
        }
        public static void AsAdmin(List<TaskProc> l)
        {
            var live = l.Where(p => !Needed(p)).ToList(); if (live.Count == 0) return;
            try { Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "taskkill.exe"), "/F " + string.Join(" ", live.Select(p => "/PID " + p.Pid))) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden }); } catch (System.ComponentModel.Win32Exception e) { if (e.NativeErrorCode != 1223) Log.Write("end task: " + e.Message); }
        }
        // The desktop, tray and taskbar live in Explorer: end the one that owns them and make sure it comes back.
        public static async void Shell()
        {
            IntPtr t = N.FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Shell_TrayWnd", null); if (t == IntPtr.Zero) return; int pid = (int)N.Pid(t); try { using (var p = Process.GetProcessById(pid)) if (p.ProcessName.Equals("explorer", StringComparison.OrdinalIgnoreCase)) p.Kill(); } catch (Exception e) { Log.Write("restart Explorer: " + e.Message); return; }
            for (int i = 0; i < 10; i++) { await Task.Delay(400); if (N.FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Shell_TrayWnd", null) != IntPtr.Zero) return; }
            try { Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe")) { UseShellExecute = false }); } catch (Exception e) { Log.Write("restart Explorer: " + e.Message); }
        }
    }

    // ================================================================ the list
    class TaskGroup
    {
        public string Key = "", Name = ""; public List<TaskProc> Of = new List<TaskProc>(); public double Cpu, Gpu, Io; public long Mem; public int Kind;   // 0 app, 1 background, 2 Windows
        public TaskProc First { get { return Of[0]; } } public bool Shell { get { return Key.EndsWith("\\explorer.exe"); } } public bool Needed { get { return Of.All(TaskEnd.Needed); } }
        public static List<TaskGroup> From(List<TaskProc> all, HashSet<int> windows)
        {
            string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows).ToLowerInvariant() + "\\"; var by = new Dictionary<string, TaskGroup>();
            foreach (TaskProc p in all)
            {
                p.Window = windows.Contains(p.Pid); string k = p.File != "" ? p.File.ToLowerInvariant() : p.Name.ToLowerInvariant(); TaskGroup g; if (!by.TryGetValue(k, out g)) by[k] = g = new TaskGroup { Key = k, Name = p.Title };
                g.Of.Add(p); g.Cpu += p.Cpu; g.Gpu += p.Gpu; g.Io += p.Io; g.Mem += p.Mem;
            }
            foreach (TaskGroup g in by.Values) { g.Cpu = Math.Min(100, g.Cpu); g.Gpu = Math.Min(100, g.Gpu); g.Kind = g.Of.Any(p => p.Window) && !g.Key.EndsWith("\\applicationframehost.exe") ? 0 : g.First.File == "" || g.Key.StartsWith(win) ? 2 : 1; g.Of = g.Of.OrderByDescending(p => p.Mem).ToList(); } return by.Values.ToList();
        }
    }
    class TaskRow { public string Key, Name = "", Side = "", Stamp = ""; public bool Head, Open, New = true; public TaskGroup G; public TaskProc P; public double Cpu, Gpu, Io, H, Y, At; public long Mem; public ImageSource Pic; public DrawingVisual Ink; }

    // Every row is a small finished drawing: it is only redrawn when its text changes, and only moved when the order changes.
    class TaskList : FrameworkElement
    {
        public const double Top = 50; static readonly Typeface face = new Typeface(Ui.Font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), bold = new Typeface(Ui.Font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), glyphs = new Typeface(Ui.Icons, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        static readonly Brush soft = Ui.B(170, 255, 255, 255), low = Ui.B(105, 255, 255, 255), hot = Ui.B(16, 255, 255, 255), rail = Ui.B(70, 255, 255, 255); static readonly string[] cols = { "Name", "CPU", "Memory", "GPU", "Read / write" };
        readonly ContainerVisual rows = new ContainerVisual(), box = new ContainerVisual(); readonly DrawingVisual head = new DrawingVisual(), bar = new DrawingVisual(); readonly Dictionary<string, TaskRow> all = new Dictionary<string, TaskRow>(); List<TaskRow> list = new List<TaskRow>(); readonly HashSet<string> wide = new HashSet<string>();
        List<TaskGroup> groups = new List<TaskGroup>(); TaskSnap snap = new TaskSnap(); List<string> order = new List<string>(); public int Sort = 1; public bool Up; string find = "", over = "", colOver = ""; public string Picked = ""; double scroll, target, tall; bool run, drag; double grabY, grabAt; TimeSpan last; DateTime moved; Point mouse;
        public event Action Changed; public Action<TaskRow> Menu; public Action EndIt;
        public TaskList() { Focusable = true; FocusVisualStyle = null; box.Children.Add(rows); AddVisualChild(box); AddVisualChild(head); AddVisualChild(bar); ClipToBounds = true; SizeChanged += delegate { Lay(false); }; Unloaded += delegate { Halt(); }; }
        protected override int VisualChildrenCount { get { return 3; } }
        protected override Visual GetVisualChild(int i) { return i == 0 ? (Visual)box : i == 1 ? head : bar; }
        protected override void OnRender(DrawingContext d) { d.DrawRectangle(Ui.Clear, null, new Rect(0, 0, ActualWidth, ActualHeight)); }
        public TaskRow Row { get { TaskRow r; return Picked != "" && all.TryGetValue(Picked, out r) && !r.Head ? r : null; } }

        public void Take(TaskSnap s, List<TaskGroup> g) { snap = s; groups = g; Calm(); Lay(true); }
        public void Find(string s) { find = (s ?? "").Trim(); order.Clear(); scroll = target = 0; Lay(false); }
        int Count { get { return ActualWidth < 430 ? 3 : ActualWidth < 610 ? 4 : 5; } }
        double Wide(int c) { return c == 1 ? 72 : c == 2 ? 88 : c == 3 ? 72 : 100; }
        double Left(int c) { double x = ActualWidth - 16; for (int i = Count - 1; i >= c; i--) x -= Wide(i); return x; }
        // Sorting looks at the last few seconds and treats next to nothing as nothing, so rows do not trade places over a tenth of a percent.
        readonly Dictionary<string, double[]> calm = new Dictionary<string, double[]>();
        void Calm() { var now = new Dictionary<string, double[]>(); foreach (TaskGroup g in groups) { double[] o; double[] v = { 0, g.Cpu, g.Mem, g.Gpu, g.Io }; if (calm.TryGetValue(g.Key, out o)) foreach (int i in new[] { 1, 3, 4 }) v[i] = o[i] * 0.7 + v[i] * 0.3; now[g.Key] = v; } calm.Clear(); foreach (var x in now) calm[x.Key] = x.Value; }
        double Val(TaskGroup g, int c) { double[] v; if (!calm.TryGetValue(g.Key, out v)) return 0; double x = v[c]; return c == 2 ? Math.Round(x / 2097152) : c == 4 ? (x < 65536 ? 0 : Math.Round(Math.Log(x, 1.5))) : x < 0.3 ? 0 : x < 3 ? Math.Round(x * 2) / 2 : Math.Round(x); }

        public void Lay(bool glide)
        {
            if (ActualWidth < 50) return; IEnumerable<TaskGroup> l = groups; if (find != "") l = l.Where(g => g.Name.IndexOf(find, StringComparison.CurrentCultureIgnoreCase) >= 0 || Path.GetFileName(g.Key).IndexOf(find, StringComparison.OrdinalIgnoreCase) >= 0 || g.Of.Any(p => p.Pid.ToString() == find));
            List<TaskGroup> s; bool still = Sort != 0 && order.Count > 0 && IsMouseOver && (DateTime.UtcNow - moved).TotalSeconds < 3;   // never move a row away from under the pointer
            if (still) { var at = new Dictionary<string, int>(); for (int i = 0; i < order.Count; i++) at[order[i]] = i; s = l.OrderBy(g => at.ContainsKey(g.Key) ? at[g.Key] : int.MaxValue).ToList(); }
            else if (Sort == 0) { s = l.OrderBy(g => g.Kind).ThenBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase).ToList(); if (Up) s = s.GroupBy(g => g.Kind).SelectMany(g => g.Reverse()).ToList(); }
            else { s = (Up ? l.OrderBy(g => Val(g, Sort)) : l.OrderByDescending(g => Val(g, Sort))).ThenByDescending(g => g.Mem).ToList(); }
            order = s.Select(g => g.Key).ToList(); var now = new List<TaskRow>(); int kind = -1;
            foreach (TaskGroup g in s)
            {
                if (Sort == 0 && g.Kind != kind) { kind = g.Kind; var h = Get("#" + kind); h.Head = true; h.H = 38; h.Name = kind == 0 ? "Apps" : kind == 1 ? "Background" : "Windows"; h.Side = s.Count(x => x.Kind == g.Kind).ToString(); now.Add(h); }
                var r = Get(g.Key); r.G = g; r.P = null; r.Open = wide.Contains(g.Key) && g.Of.Count > 1; r.H = 38; r.Name = g.Name; r.Side = g.Of.Count > 1 ? g.Of.Count.ToString() : ""; r.Cpu = g.Cpu; r.Gpu = g.Gpu; r.Io = g.Io; r.Mem = g.Mem; now.Add(r); if (!r.Open) continue;
                foreach (TaskProc p in g.Of) { var c = Get(g.Key + "|" + p.Pid + "|" + p.Born); c.G = g; c.P = p; c.H = 30; c.Name = Path.GetFileNameWithoutExtension(p.Name) + "   " + p.Pid; c.Cpu = p.Cpu; c.Gpu = p.Gpu; c.Io = p.Io; c.Mem = p.Mem; now.Add(c); }
            }
            var keep = new HashSet<string>(now.Select(r => r.Key)); foreach (string k in all.Keys.Where(k => !keep.Contains(k)).ToList()) { if (all[k].Ink != null) rows.Children.Remove(all[k].Ink); all.Remove(k); } if (Picked != "" && !keep.Contains(Picked)) Picked = "";
            list = now; double y = 0; foreach (TaskRow r in list) { r.Y = y; if (r.New || !glide || SetMo.Off) r.At = y; r.New = false; y += r.H; } tall = y + 8; target = Ui.Clamp(target, 0, Most); scroll = Ui.Clamp(scroll, 0, Most);
            Header(); Draw(); if (glide && list.Any(r => Math.Abs(r.At - r.Y) > 0.5)) Go(); if (Changed != null) Changed();
        }
        TaskRow Get(string k) { TaskRow r; if (!all.TryGetValue(k, out r)) all[k] = r = new TaskRow { Key = k }; return r; }
        double Room { get { return Math.Max(0, ActualHeight - Top); } }
        double Most { get { return Math.Max(0, tall - Room); } }

        void Go() { if (run) return; run = true; last = TimeSpan.MinValue; CompositionTarget.Rendering += Frame; }
        void Halt() { if (!run) return; run = false; CompositionTarget.Rendering -= Frame; }
        void Frame(object o, EventArgs e)
        {
            TimeSpan t = ((RenderingEventArgs)e).RenderingTime; if (t == last) return; double dt = last == TimeSpan.MinValue ? 0.006 : Ui.Clamp((t - last).TotalSeconds, 0.001, 0.05); last = t; double k = 1 - Math.Exp(-dt * 15), q = 1 - Math.Exp(-dt * 20); bool on = false;
            foreach (TaskRow r in list) { double d = r.Y - r.At; if (d == 0) continue; if (Math.Abs(d) < 0.4) r.At = r.Y; else { r.At += d * k; on = true; } } if (Math.Abs(target - scroll) < 0.4) scroll = target; else { scroll += (target - scroll) * q; on = true; } Draw(); if (!on) Halt();
        }
        void Draw()
        {
            box.Clip = new RectangleGeometry(new Rect(0, Top, ActualWidth, Room)); foreach (TaskRow r in list)
            {
                double y = r.At - scroll; if (y > Room || y + r.H < 0) { if (r.Ink != null) { rows.Children.Remove(r.Ink); r.Ink = null; r.Stamp = ""; } continue; }
                if (r.Ink == null) { r.Ink = new DrawingVisual(); rows.Children.Add(r.Ink); r.Stamp = ""; } r.Ink.Offset = new Vector(0, Math.Round(Top + y)); Paint(r);
            }
            using (var d = bar.RenderOpen()) if (Most > 0) { double h = Math.Max(30, Room * Room / tall); d.DrawRoundedRectangle(rail, null, new Rect(ActualWidth - 6, Top + (Room - h) * scroll / Most, 4, h), 2, 2); }
        }
        static FormattedText Say(string s, double size, Brush b, Typeface f, double max) { var t = new FormattedText(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, f, size, b, null, TextFormattingMode.Display) { MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis }; if (max > 0) t.MaxTextWidth = max; return t; }
        static string Pct(double v) { return v < 0.05 ? "" : v < 10 ? v.ToString("0.0") + "%" : v.ToString("0") + "%"; }
        public static string Size(double b) { return b < 1048576 ? (b / 1024).ToString("0") + " KB" : b < 1073741824.0 ? (b / 1048576).ToString(b < 10485760 ? "0.0" : "0") + " MB" : (b / 1073741824).ToString("0.0") + " GB"; }
        public static string Speed(double b) { return b < 1024 ? "" : Size(b) + "/s"; }
        static string Cell(TaskRow r, int c) { return c == 1 ? Pct(r.Cpu) : c == 2 ? Size(r.Mem) : c == 3 ? Pct(r.Gpu) : Speed(r.Io); }
        double Heat(TaskRow r, int c) { double v = c == 1 ? r.Cpu / 40 : c == 2 ? r.Mem / (double)Math.Max(1, snap.MemTotal) / 0.12 : c == 3 ? r.Gpu / 50 : r.Io / 50e6; return Ui.Clamp(Math.Sqrt(Ui.Clamp(v, 0, 1)), 0, 1); }
        void Paint(TaskRow r)
        {
            int n = Count; bool on = r.Key == over && !r.Head, sel = r.Key == Picked; var cells = new string[n]; for (int c = 1; c < n; c++) cells[c] = r.Head ? "" : Cell(r, c); string stamp = r.Name + "\n" + r.Side + r.Open + on + sel + ActualWidth + (r.Pic != null) + r.G.GetHash() + string.Join("|", cells); if (stamp == r.Stamp) return; r.Stamp = stamp;
            using (var d = r.Ink.RenderOpen())
            {
                double w = ActualWidth, h = r.H; if (r.Head) { var t = Say(r.Name, 12.5, soft, bold, 0); d.DrawText(t, new Point(16, h - 24)); d.DrawText(Say(r.Side, 12.5, low, face, 0), new Point(24 + t.Width, h - 24)); return; }
                if (sel) { d.DrawRoundedRectangle(Ui.B(30, 255, 255, 255), null, new Rect(8, 1, w - 20, h - 2), 7, 7); d.DrawRoundedRectangle(SetPaint.Accent, null, new Rect(8, h / 2 - 8, 3, 16), 1.5, 1.5); } else if (on) d.DrawRoundedRectangle(hot, null, new Rect(8, 1, w - 20, h - 2), 7, 7);
                double x = r.P == null ? 38 : 76, right = Left(1); bool many = r.P == null && r.G.Of.Count > 1; if (many) { var c = Say(r.Open ? "\uE70D" : "\uE76C", 9, low, glyphs, 0); d.DrawText(c, new Point(26 - c.Width / 2, h / 2 - c.Height / 2)); }
                if (r.P == null) { if (r.Pic == null) Picture(r); if (r.Pic != null) d.DrawImage(r.Pic, new Rect(x, h / 2 - 11, 22, 22)); x += 34; }
                var side = r.Side == "" ? null : Say(r.Side, 11, low, face, 0); double room = Math.Max(20, right - x - 10 - (side == null ? 0 : side.Width + 8)); var name = Say(r.Name, r.P == null ? 13 : 12, r.P == null ? Ui.White : soft, face, room); d.DrawText(name, new Point(x, h / 2 - name.Height / 2)); if (side != null) d.DrawText(side, new Point(x + name.Width + 8, h / 2 - side.Height / 2 + 0.5));
                for (int c = 1; c < n; c++)
                {
                    double l = Left(c), cw = Wide(c), heat = Heat(r, c); if (heat > 0.05) { d.PushOpacity(heat * 0.30); d.DrawRoundedRectangle(SetPaint.Accent, null, new Rect(l + 3, 4, cw - 6, h - 8), 5, 5); d.Pop(); }
                    if (cells[c] == "") { d.DrawRoundedRectangle(Ui.Faint, null, new Rect(l + cw - 18, h / 2 - 0.5, 6, 1.5), 0.7, 0.7); continue; } var t = Say(cells[c], 12.5, heat > 0.35 ? Ui.White : soft, face, 0); d.DrawText(t, new Point(l + cw - 12 - t.Width, h / 2 - t.Height / 2));
                }
            }
        }
        void Picture(TaskRow r)
        {
            TaskProc p = r.G.First; if (App.Preview) { r.Pic = Icons.For(p.Aumid, p.File, "", r.Name, 22); return; } string k = r.Key; r.Pic = Icons.Later(p.Aumid, p.File, "", r.Name, 44, delegate(ImageSource s) { TaskRow x; if (all.TryGetValue(k, out x)) { x.Pic = s; if (x.Ink != null) Paint(x); } });
        }
        void Header()
        {
            using (var d = head.RenderOpen()) for (int c = 0; c < Count; c++)
                {
                    bool mine = c == Sort; string arrow = Up ? "\uE70E" : "\uE70D"; Brush b = mine || colOver == cols[c] ? Ui.White : soft; var t = Say(cols[c], 11.5, b, mine ? bold : face, 0); var a = mine ? Say(arrow, 7.5, soft, glyphs, 0) : null; if (c == 0) { d.DrawText(t, new Point(38, 24)); if (a != null) d.DrawText(a, new Point(44 + t.Width, 29)); continue; }
                    double r = Left(c) + Wide(c) - 12; d.DrawText(t, new Point(r - t.Width, 24)); if (a != null) d.DrawText(a, new Point(r - t.Width - a.Width - 5, 29)); string v = c == 1 ? snap.Cpu.ToString("0") + "%" : c == 2 ? (snap.MemTotal == 0 ? 0 : 100.0 * snap.MemUsed / snap.MemTotal).ToString("0") + "%" : c == 3 ? snap.Gpu.ToString("0") + "%" : ""; if (v != "") { var big = Say(v, 14, Ui.White, bold, 0); d.DrawText(big, new Point(r - big.Width, 4)); }
                }
        }

        // ---- pointer and keys
        TaskRow Hit(Point p) { if (p.Y < Top) return null; double y = p.Y - Top + scroll; return list.Find(r => y >= r.At && y < r.At + r.H); }
        int Col(Point p) { for (int c = Count - 1; c > 0; c--) if (p.X >= Left(c)) return c; return 0; }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            Point p = e.GetPosition(this); if (p != mouse) { mouse = p; moved = DateTime.UtcNow; } if (drag) { double h = Math.Max(30, Room * Room / Math.Max(1, tall)); target = scroll = Ui.Clamp(grabAt + (p.Y - grabY) * Most / Math.Max(1, Room - h), 0, Most); Draw(); return; }
            string c = p.Y < Top ? cols[Col(p)] : ""; if (c != colOver) { colOver = c; Header(); } Over(Hit(p));
        }
        void Over(TaskRow r) { string k = r == null || r.Head ? "" : r.Key; if (k == over) return; string was = over; over = k; TaskRow o; if (all.TryGetValue(was, out o) && o.Ink != null) Paint(o); if (r != null && r.Ink != null) Paint(r); }
        protected override void OnMouseLeave(MouseEventArgs e) { Over(null); if (colOver != "") { colOver = ""; Header(); } }
        protected override void OnMouseWheel(MouseWheelEventArgs e) { e.Handled = true; moved = DateTime.UtcNow; target = Ui.Clamp(target - e.Delta * 0.95, 0, Most); if (SetMo.Off) { scroll = target; Draw(); } else Go(); }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            e.Handled = true; Focus(); Point p = e.GetPosition(this); moved = DateTime.UtcNow; if (p.Y < Top) { SortBy(Col(p)); return; } if (Most > 0 && p.X > ActualWidth - 10) { drag = true; grabY = p.Y; grabAt = scroll; CaptureMouse(); return; }
            TaskRow r = Hit(p); if (r == null || r.Head) { Pick(""); return; } bool fold = r.P == null && r.G.Of.Count > 1 && (p.X < 38 || e.ClickCount == 2); Pick(r.Key); if (fold) Fold(r);
        }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (drag) { drag = false; ReleaseMouseCapture(); } }
        protected override void OnMouseRightButtonUp(MouseButtonEventArgs e) { e.Handled = true; TaskRow r = Hit(e.GetPosition(this)); if (r == null || r.Head) return; Focus(); Pick(r.Key); if (Menu != null) Menu(r); }
        public void SortBy(int c) { if (c == Sort) Up = !Up; else { Sort = c; Up = false; } order.Clear(); target = 0; Lay(true); if (!SetMo.Off) Go(); }
        void Fold(TaskRow r) { if (!wide.Remove(r.Key)) wide.Add(r.Key); Lay(true); }
        public void Unfold(string k) { wide.Add(k); Lay(false); }
        public void Pick(string k) { Picked = k; foreach (TaskRow r in list) if (r.Ink != null) Paint(r); if (Changed != null) Changed(); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            int d = e.Key == Key.Down ? 1 : e.Key == Key.Up ? -1 : 0; if (d != 0)
            {
                e.Handled = true; moved = DateTime.UtcNow; int i = list.FindIndex(x => x.Key == Picked); do i += i < 0 && d < 0 ? 1 : d; while (i > 0 && i < list.Count && list[i].Head); if (i < 0 || i >= list.Count || list[i].Head) return; TaskRow r = list[i]; Pick(r.Key);
                if (r.Y < target) target = r.Y; else if (r.Y + r.H > target + Room) target = r.Y + r.H - Room; target = Ui.Clamp(target, 0, Most); if (SetMo.Off) { scroll = target; Draw(); } else Go(); return;
            }
            TaskRow at = Row; if (at == null) return; if (e.Key == Key.Delete && EndIt != null) { e.Handled = true; EndIt(); } else if (at.P == null && at.G.Of.Count > 1 && (e.Key == Key.Right && !at.Open || e.Key == Key.Left && at.Open || e.Key == Key.Enter)) { e.Handled = true; Fold(at); }
        }
    }
    static class TaskText { public static string GetHash(this TaskGroup g) { return g == null ? "" : g.Of.Count + (g.Kind == 0 ? "a" : ""); } }

    // ================================================================ the graphs
    class TaskChart : FrameworkElement
    {
        static readonly DependencyProperty SlideProperty = DependencyProperty.Register("Slide", typeof(double), typeof(TaskChart), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender)); static readonly Pen grid = Thin(Ui.B(13, 255, 255, 255), 1); static Pen Thin(Brush b, double w) { var p = new Pen(b, w) { LineJoin = PenLineJoin.Round }; p.Freeze(); return p; }
        public const int Keep = 60; readonly double[] v = Enumerable.Repeat(-1.0, Keep + 1).ToArray(); readonly Pen line; readonly Brush fill, dot; public double Least = 100; public bool Free; public double Top = 100;
        public TaskChart(Color c) { line = Thin(new SolidColorBrush(c), 1.8); var g = new LinearGradientBrush(Color.FromArgb(84, c.R, c.G, c.B), Color.FromArgb(4, c.R, c.G, c.B), 90); g.Freeze(); fill = g; dot = Ui.B(255, c.R, c.G, c.B); ClipToBounds = true; }
        public void Add(double x, bool glide)
        {
            Array.Copy(v, 1, v, 0, Keep); v[Keep] = x; Top = Free ? Math.Max(Least, v.Max() * 1.15) : 100; if (!glide || SetMo.Off) { BeginAnimation(SlideProperty, null); InvalidateVisual(); return; }
            var a = new DoubleAnimation(1, 0, Ui.Ms(260)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop }; Timeline.SetDesiredFrameRate(a, 60); BeginAnimation(SlideProperty, a);
        }
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, h = ActualHeight, step = w / (Keep - 1), s = (double)GetValue(SlideProperty); if (w < 10 || h < 10) return; for (int i = 1; i < 4; i++) { double y = Math.Round(h * i / 4) + 0.5; d.DrawLine(grid, new Point(0, y), new Point(w, y)); }
            int from = Array.FindIndex(v, x => x >= 0); if (from < 0) return; Func<int, Point> at = i => new Point(w - 4 + (i - Keep + s) * step, h - 2 - (h - 8) * Ui.Clamp(v[i] / Top, 0, 1)); var line1 = new StreamGeometry(); var area = new StreamGeometry();
            using (var c = line1.Open()) { c.BeginFigure(at(from), false, false); for (int i = from + 1; i <= Keep; i++) c.LineTo(at(i), true, true); } using (var c = area.Open()) { c.BeginFigure(new Point(at(from).X, h), true, true); for (int i = from; i <= Keep; i++) c.LineTo(at(i), false, false); c.LineTo(new Point(at(Keep).X, h), false, false); }
            line1.Freeze(); area.Freeze(); d.DrawGeometry(fill, null, area); d.DrawGeometry(null, line, line1); d.DrawEllipse(dot, null, at(Keep), 3, 3);
        }
    }
    class TaskCores : FrameworkElement   // one small bar for every thread of the processor
    {
        double[] v = new double[0]; readonly Brush full; public TaskCores(Color c) { full = Ui.B(255, c.R, c.G, c.B); Height = 34; } public void Show(double[] x) { v = x; InvalidateVisual(); }
        protected override void OnRender(DrawingContext d) { if (v.Length == 0) return; double gap = 4, w = Math.Min(40, (ActualWidth - gap * (v.Length - 1)) / v.Length); if (w < 1) return; for (int i = 0; i < v.Length; i++) { double x = i * (w + gap), h = Math.Max(2, 34 * v[i] / 100), r = Math.Min(3, w / 2); d.DrawRoundedRectangle(SetPaint.Card, null, new Rect(x, 0, w, 34), r, r); d.DrawRoundedRectangle(full, null, new Rect(x, 34 - h, w, h), Math.Min(r, h / 2), Math.Min(r, h / 2)); } }
    }
    class TaskParts : FrameworkElement   // what the graphics card is busy with
    {
        static readonly string[] names = { "3D", "Copy", "Video decode", "Video encode" }; static readonly Typeface face = new Typeface(Ui.Font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal); static readonly Brush soft = Ui.B(150, 255, 255, 255); double[] v = new double[4]; readonly Brush full;
        public TaskParts(Color c) { full = Ui.B(255, c.R, c.G, c.B); Height = 28; } public void Show(double[] x) { v = x; InvalidateVisual(); }
        static FormattedText Say(string s, Brush b, double max) { return new FormattedText(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, face, 11.5, b, null, TextFormattingMode.Display) { MaxTextWidth = Math.Max(10, max), MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis }; }
        protected override void OnRender(DrawingContext d) { double gap = 14, w = (ActualWidth - gap * 3) / 4; if (w < 20) return; for (int i = 0; i < 4; i++) { double x = i * (w + gap); var p = Say(v[i].ToString("0") + "%", Ui.White, 60); d.DrawText(p, new Point(x + w - p.Width, 0)); d.DrawText(Say(names[i], soft, w - p.Width - 6), new Point(x, 0)); d.DrawRoundedRectangle(SetPaint.Well, null, new Rect(x, 22, w, 4), 2, 2); if (v[i] >= 0.5) d.DrawRoundedRectangle(full, null, new Rect(x, 22, Math.Max(4, w * v[i] / 100), 4), 2, 2); } }
    }
    class TaskFacts : Panel   // small numbers with their names, as many next to each other as fit
    {
        readonly Dictionary<string, TextBlock> at = new Dictionary<string, TextBlock>();
        public void Show(string name, string value) { TextBlock t; if (!at.TryGetValue(name, out t)) { t = Ui.T("", 14, null, true); at[name] = t; Children.Add(Ui.Col(Ui.T(name, 11.5, Ui.Dim, false), t.At(0, 1, 0, 0))); TaskTiles.Again(this); } t.Text = value; }
        // A private value: dots, with an eye beside its name.
        readonly Dictionary<string, string> hidden = new Dictionary<string, string>(); public void Secret(string name, string value, PrivacyGate g)
        {
            hidden[name] = value; TextBlock t; if (at.TryGetValue(name, out t)) { t.Text = g.Shown ? value : Privacy.Dots; return; }
            t = Ui.T("", 14, null, true); at[name] = t; TextBlock x = t; var eye = SetPages.Eye(g); eye.Width = 24; eye.Height = 20; eye.Margin = new Thickness(4, -4, 0, -4); ((TextBlock)eye.Child).FontSize = 12; Children.Add(Ui.Col(Ui.Row(Ui.T(name, 11.5, Ui.Dim, false), eye), t.At(0, 1, 0, 0))); g.Watch(() => x.Text = g.Shown ? hidden[name] : Privacy.Dots); TaskTiles.Again(this);
        }
        double Lay(double w, bool put) { int n = InternalChildren.Count; if (n == 0) return 0; int per = Math.Max(1, Math.Min(n, (int)(w / 106))); double cw = w / per, y = 0; for (int i = 0; i < n; i++) { var r = new Rect(i % per * cw, y, cw, 36); if (put) InternalChildren[i].Arrange(r); else InternalChildren[i].Measure(r.Size); if (i % per == per - 1 || i == n - 1) y += 42; } return y - 6; }
        protected override Size MeasureOverride(Size a) { double w = double.IsInfinity(a.Width) ? 600 : a.Width; return new Size(w, Lay(w, false)); } protected override Size ArrangeOverride(Size s) { Lay(s.Width, true); return s; }
    }
    class TaskCard : Border
    {
        public readonly TaskChart Chart; readonly TextBlock value, sub, facts; public TaskCard(string name, string what, Color c, UIElement more)
        {
            Background = SetPaint.Card; BorderBrush = SetPaint.Rim; BorderThickness = new Thickness(1); CornerRadius = new CornerRadius(10); More = more; Padding = new Thickness(16, 12, 16, 14); Chart = new TaskChart(c); value = Ui.T("", 22, null, true); value.FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI"); sub = Ui.T(what, 11.5, Ui.Dim, false); facts = SetPaint.Wrap("", 12, Ui.Dim, false).At(0, 10, 0, 0);
            var top = new DockPanel(); DockPanel.SetDock(value, Edge.Right); value.Margin = new Thickness(12, 0, 0, 0); top.Children.Add(value); top.Children.Add(Ui.Col(Ui.T(name, 13.5, null, true), sub)); var g = new DockPanel(); DockPanel.SetDock(top, Edge.Top); g.Children.Add(top); DockPanel.SetDock(facts, Edge.Bottom); g.Children.Add(facts); if (more != null) { DockPanel.SetDock(more, Edge.Bottom); g.Children.Add(more); } Chart.Margin = new Thickness(0, 10, 0, 0); g.Children.Add(Chart); Child = g;
        }
        public bool Half; public UIElement More; public double Tall(double w, double chart) { double h = 78 + chart; var room = new Size(Math.Max(10, w - 34), double.PositiveInfinity); if (More != null) { More.Measure(room); h += More.DesiredSize.Height; } if (facts.Visibility == Visibility.Visible) { facts.Measure(room); h += facts.DesiredSize.Height; } return h; }
        public void Name2(string s) { sub.Text = s; } public void Show(string v, string f) { value.Text = v; facts.Text = f; facts.Visibility = f == "" ? Visibility.Collapsed : Visibility.Visible; }
    }
    class TaskTiles : Panel   // cards over the full width, small ones two by two while there is room; every card as high as its contents ask
    {
        readonly List<Rect> at = new List<Rect>(); public static void Again(DependencyObject x) { while (x != null) { var u = x as UIElement; if (u != null) u.InvalidateMeasure(); if (x is TaskTiles) return; x = VisualTreeHelper.GetParent(x); } }
        double Lay(double w)
        {
            at.Clear(); const double gap = 10; double y = 0; bool two = w >= 640; var l = InternalChildren.Cast<TaskCard>().ToList();
            for (int i = 0; i < l.Count; i++) { if (two && l[i].Half && i + 1 < l.Count && l[i + 1].Half) { double cw = (w - gap) / 2, h = Math.Max(l[i].Tall(cw, 88), l[i + 1].Tall(cw, 88)); at.Add(new Rect(0, y, cw, h)); at.Add(new Rect(cw + gap, y, cw, h)); y += h + gap; i++; } else { double h = l[i].Tall(w, l[i].Half ? 88 : 116); at.Add(new Rect(0, y, w, h)); y += h + gap; } } return Math.Max(0, y - gap);
        }
        protected override Size MeasureOverride(Size a) { double w = double.IsInfinity(a.Width) ? 700 : a.Width, h = Lay(w); for (int i = 0; i < at.Count; i++) InternalChildren[i].Measure(at[i].Size); return new Size(w, h); }
        protected override Size ArrangeOverride(Size s) { for (int i = 0; i < at.Count; i++) InternalChildren[i].Arrange(at[i]); return s; }
    }

    // ================================================================ the window's contents
    class TaskView : Grid
    {
        const double Bar = 44; public Action OnMinimise, OnMaximise, OnClose; public string Current = ""; static readonly string[] ids = { "processes", "performance", "lighting", "startup", "optimise" }, names = { "Processes", "Performance", "Lighting", "Startup apps", "Optimise" }, marks = { "\uE8FD", "\uE9D9", "\uE781", "\uE7E8", "\uEC4A" }; public OptPage Optimise;
        readonly Border nav, highlight, search; readonly TranslateTransform at = new TranslateTransform(); readonly List<TextBlock> labels = new List<TextBlock>(); readonly List<SetTap> items = new List<SetTap>(); readonly Grid hold = new Grid(); readonly TextBlock brand, own; readonly SetField field; bool slim;
        public readonly TaskList List = new TaskList(); readonly DockPanel processes = new DockPanel(); readonly TextBlock status, note; readonly SetTap end, admin; readonly TextBlock endText; List<TaskProc> refused = new List<TaskProc>(); DateTime noteUntil;
        readonly SetScroll charts; readonly TaskCard cpu, mem, gpu, net; readonly TaskCores cores; readonly TaskTiles tiles; readonly TaskFacts cpuFacts = new TaskFacts(), memFacts = new TaskFacts(), netFacts = new TaskFacts(); readonly DockPanel heat; readonly Dictionary<int, DiskCard> disks = new Dictionary<int, DiskCard>(); static readonly Color green = Color.FromRgb(143, 227, 169); readonly TaskParts parts; readonly TaskFacts gpuFacts = new TaskFacts(); TaskEye eye; bool first = true; static string cpuName, gpuName; static long gpuTotal; public Func<bool> Hidden = () => false; public Func<HashSet<int>> Windows = OpenWindows;

        class DiskCard { public TaskCard Card; public TaskFacts Facts = new TaskFacts(); public TaskSpace Space = new TaskSpace(green); }
        static HashSet<int> OpenWindows() { return new HashSet<int>(App.Tiler.Wins.Select(w => (int)w.Pid)); }
        public TaskView()
        {
            gate = new PrivacyGate(() => Privacy.Window(this)); SetPaint.Fresh(); ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); ColumnDefinitions.Add(new ColumnDefinition()); RowDefinitions.Add(new RowDefinition { Height = new GridLength(Bar) }); RowDefinitions.Add(new RowDefinition()); Background = Ui.Clear; ClipToBounds = true;
            brand = Ui.T("Task Manager", 13, null, true).At(9, 0, 0, 1); keys = new WinKeys(() => { if (OnMinimise != null) OnMinimise(); }, () => { if (OnMaximise != null) OnMaximise(); }, () => { if (OnClose != null) OnClose(); }, Bar); var name = Ui.Row(new Logo(20), brand); name.IsHitTestVisible = false; var front = Ui.Row(keys.Left, name).At(18, 0, 0, 0); SetColumnSpan(front, 2); Children.Add(front);
            field = new SetField("", "Find a program", "\uE721", null, false); field.Box.TextChanged += delegate { if (Optimise != null) { Optimise.Find(field.Box.Text); return; } if (field.Box.Text != "" && Current != "processes") Go("processes"); List.Find(field.Box.Text); }; search = new Border { Child = field, MaxWidth = 340, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Center };
            var buttons = keys.Right; topRow = new DockPanel(); var top = topRow; Loaded += delegate { Feel.Changed -= Room; Feel.Changed += Room; Room(); }; Unloaded += delegate { Feel.Changed -= Room; }; DockPanel.SetDock(buttons, Edge.Right); top.Children.Add(buttons); top.Children.Add(search); SetColumn(top, 1); Children.Add(top);
            highlight = new Border { Height = 36, CornerRadius = new CornerRadius(8), Background = Ui.B(28, 255, 255, 255), VerticalAlignment = VerticalAlignment.Top, RenderTransform = at, Child = new Border { Width = 3, Height = 16, CornerRadius = new CornerRadius(1.5), Background = SetPaint.Accent, HorizontalAlignment = HorizontalAlignment.Left } }; var list = new StackPanel();
            for (int i = 0; i < ids.Length; i++) { string id = ids[i]; list.Children.Add(Item(marks[i], names[i], () => Go(id))); } own = Ui.T("Windows' own", 12.5, Ui.Dim, false); labels.Add(own); var link = Item("\uE8A7", null, TaskHub.Windows); link.ToolTip = SetPaint.Tip("Open the Task Manager that comes with Windows");
            var stack = new Grid(); stack.Children.Add(highlight); stack.Children.Add(list); var side = new DockPanel { LastChildFill = false }; DockPanel.SetDock(stack, Edge.Top); side.Children.Add(stack); DockPanel.SetDock(link, Edge.Bottom); side.Children.Add(link); nav = new Border { Child = side }; SetRow(nav, 1); Children.Add(nav);
            var body = new Border { Background = Ui.B(10, 255, 255, 255), CornerRadius = new CornerRadius(12, 0, 0, 0), BorderBrush = SetPaint.Rim, BorderThickness = new Thickness(1, 1, 0, 0), Child = hold }; SetRow(body, 1); SetColumn(body, 1); Children.Add(body);
            // processes
            endText = Ui.T("End task", 12.5, null, false); end = new SetTap(endText, End, 24, 42) { Padding = new Thickness(14, 4, 14, 5), VerticalAlignment = VerticalAlignment.Center }; admin = SetTap.Button("End as administrator", () => { TaskEnd.AsAdmin(refused); Say("", null); }, 0); admin.Margin = new Thickness(0, 0, 8, 0); admin.Visibility = Visibility.Collapsed;
            status = Ui.T("", 12, Ui.Dim, false); note = Ui.T("", 12, null, false); note.Visibility = Visibility.Collapsed; var both = new Grid(); both.Children.Add(status); both.Children.Add(note); var foot = new DockPanel(); var act = Ui.Row(admin, end); DockPanel.SetDock(act, Edge.Right); foot.Children.Add(act); foot.Children.Add(both);
            var strip = new Border { Child = foot, Height = 48, Padding = new Thickness(18, 0, 12, 0), BorderBrush = SetPaint.Hair, BorderThickness = new Thickness(0, 1, 0, 0) }; DockPanel.SetDock(strip, Edge.Bottom); processes.Children.Add(strip); processes.Children.Add(List); List.Changed += Buttons; List.Menu = Menu; List.EndIt = End; Buttons();
            // performance
            Color blue = Color.FromRgb(158, 190, 255), violet = Color.FromRgb(200, 174, 255), peach = Color.FromRgb(255, 184, 148), teal = Color.FromRgb(120, 214, 226); cores = new TaskCores(blue) { Margin = new Thickness(0, 10, 0, 0) };
            var start = SetTap.Button("Start it", () => { TaskDeep.StartBurner(); heat.Visibility = Visibility.Collapsed; TaskTiles.Again(heat); burnAsk = DateTime.UtcNow.AddSeconds(20); }, 0); heat = new DockPanel { Margin = new Thickness(0, 12, 0, 0), Visibility = Visibility.Collapsed }; DockPanel.SetDock(start, Edge.Right); heat.Children.Add(start); heat.Children.Add(SetPaint.Wrap("The temperature comes from MSI Afterburner, which is not running.", 12, Ui.Dim, false));
            var cpuMore = Ui.Col(cores, cpuFacts.At(0, 14, 0, 0), heat); cpu = new TaskCard("Processor", cpuName ?? "", blue, cpuMore); memFacts.Margin = new Thickness(0, 12, 0, 0); mem = new TaskCard("Memory", "", violet, memFacts) { Half = true }; parts = new TaskParts(peach); var both2 = Ui.Col(parts, gpuFacts.At(0, 14, 0, 0)); both2.Margin = new Thickness(0, 12, 0, 0); gpu = new TaskCard("Graphics card", gpuName ?? "", peach, both2); netFacts.Margin = new Thickness(0, 12, 0, 0); net = new TaskCard("Network", "", teal, netFacts) { Half = true }; net.Chart.Free = true; net.Chart.Least = 100 * 1024;
            tiles = new TaskTiles { Margin = new Thickness(20, 18, 20, 12) }; foreach (var c in new[] { cpu, gpu, mem, net }) tiles.Children.Add(c); charts = new SetScroll(tiles); SizeChanged += delegate { Fit(ActualWidth < 760, false); }; Fit(false, true);
        }
        SetTap Item(string g, string text, Action go)
        {
            TextBlock l = text == null ? own : Ui.T(text, 13, null, false); if (text != null) labels.Add(l); var row = new DockPanel(); var b = new Border { Width = 38, Child = SetPaint.Icon(g, text == null ? 12 : 15, text == null ? Ui.Dim : null) }; DockPanel.SetDock(b, Edge.Left); row.Children.Add(b); row.Children.Add(l); var t = new SetTap(row, go, 1, 16) { Height = 36, CornerRadius = new CornerRadius(8), Pushes = false }; if (text != null) items.Add(t); return t;
        }
        void Fit(bool s, bool force)
        {
            if (s == slim && !force) return; slim = s; Room(); nav.Width = s ? 56 : 196; nav.Padding = s ? new Thickness(8, 4, 8, 8) : new Thickness(10, 4, 10, 8); foreach (var l in labels) l.Visibility = s ? Visibility.Collapsed : Visibility.Visible; brand.Visibility = s ? Visibility.Collapsed : Visibility.Visible; for (int i = 0; i < items.Count; i++) items[i].ToolTip = s ? SetPaint.Tip(names[i]) : null;
        }
        public void Go(string id)
        {
            int n = Array.IndexOf(ids, id), was = Array.IndexOf(ids, Current); if (n < 0) n = 0; if (n == was) return; gate.Hide(); if (Optimise != null || n == 4) { Optimise = null; field.Clear(); field.Hint(n == 4 ? "Find a setting" : "Find a program"); } Current = ids[n]; SetMo.To(at, TranslateTransform.YProperty, n * 36, was >= 0 ? 300 : 0, true); for (int i = 0; i < ids.Length; i++) labels[i].Foreground = i == n ? Ui.White : Ui.B(200, 255, 255, 255);
            if (eye != null && n == 1) { eye.Sensors = true; eye.Again(); } hold.Children.Clear(); FrameworkElement p = n == 0 ? processes : n == 1 ? (FrameworkElement)charts : n == 2 ? new SetScroll(new LightPage()) : n == 4 ? (Optimise = new OptPage { Go = Go }) : Startup(); hold.Children.Add(p); if (was >= 0) SetMo.Enter(p, n < was ? -12 : 12, 0);
        }
        FrameworkElement Startup()
        {
            var s = new StackPanel { Margin = new Thickness(28, 20, 28, 28), MaxWidth = 780 }; s.Children.Add(SetPaint.Wrap("These open by themselves when you sign in. Fewer means a faster start.", 12.5, Ui.Dim, false).At(3, 0, 0, 14)); var rows = new StackPanel(); s.Children.Add(new Border { Child = rows, Background = SetPaint.Card, BorderBrush = SetPaint.Rim, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10) });
            Action<List<SetBoot>> show = delegate(List<SetBoot> l)
            {
                foreach (SetBoot b in l) { SetBoot x = b; var pic = new Image { Width = 22, Height = 22 }; if (App.Preview) pic.Source = Icons.For("", x.File, "", x.Name, 22); else { var i = Icons.Later("", x.File, "", x.Name, 44, p => pic.Source = p); if (i != null) pic.Source = i; } if (rows.Children.Count > 0) rows.Children.Add(new Border { Height = 1, Background = SetPaint.Hair, Margin = new Thickness(16, 0, 16, 0) }); rows.Children.Add(new SetLine(pic, x.Name, x.Mine ? null : "For all users. Change it in Windows' own Task Manager.", new SetToggle(() => x.On, x.Mine ? v => x.Set(v) : (Action<bool>)null))); }
                if (l.Count == 0) rows.Children.Add(new SetLine("\uE73E", "Nothing starts by itself", null, null));
            };
            if (App.Preview) show(SetBoot.Read()); else Task.Run(() => { List<SetBoot> l; try { l = SetBoot.Read(); } catch (Exception e) { Log.Write("startup list: " + e.Message); return; } Dispatcher.BeginInvoke(new Action(delegate { show(l); })); }); return new SetScroll(s);
        }

        // ---- values
        public void Start() { if (eye != null) return; eye = new TaskEye(); if (cpuName == null) Task.Run(() => { Hardware(); Dispatcher.BeginInvoke(new Action(Named)); }); else Named(); eye.Start(s => Dispatcher.BeginInvoke(new Action(delegate { if (eye != null) Take(s); }), DispatcherPriority.Background)); }
        PrivacyGate gate;
        public void Stop() { gate.Hide(); if (eye != null) eye.Dispose(); eye = null; }
        public void Woke() { if (Optimise != null) Optimise.Look(); if (eye != null && eye.Slow) eye.Again(); }
        public static void Hardware()
        {
            string c = "", g = ""; long best = 0; try { c = (Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", "") as string ?? "").Replace("(R)", "").Replace("(TM)", "").Replace(" CPU", "").Trim(); int a = c.IndexOf(" @"); if (a > 0) c = c.Substring(0, a); } catch { }
            try { using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}")) foreach (string n in k.GetSubKeyNames().Where(x => x.Length == 4)) using (var x = k.OpenSubKey(n)) { object m = x == null ? null : x.GetValue("HardwareInformation.qwMemorySize"); if (m is long && (long)m > best) { gpuTotal = best = (long)m; g = x.GetValue("DriverDesc") as string ?? ""; } } } catch (Exception e) { Log.Write("graphics card: " + e.Message); } gpuName = g; cpuName = c;
        }
        public void Named() { cpu.Name2(cpuName ?? ""); gpu.Name2(gpuName ?? ""); }
        public void Take(TaskSnap s)
        {
            bool hidden = Hidden(); if (eye != null) { eye.Slow = hidden; eye.Sensors = !hidden && Current == "performance"; } bool seen = !hidden && !first, on = Current == "performance"; first = false; var g = TaskGroup.From(s.All, Windows()); if (!hidden && Current == "processes" || List.ActualWidth < 50) List.Take(s, g); double m = s.MemTotal == 0 ? 0 : 100.0 * s.MemUsed / s.MemTotal;
            cpu.Chart.Add(s.Cpu, seen && on); mem.Chart.Add(m, seen && on); gpu.Chart.Add(s.Gpu, seen && on); Drives(s, seen && on); net.Chart.Add(s.Down + s.Up, seen && on); if (DateTime.UtcNow > noteUntil && note.Visibility == Visibility.Visible) Say("", null);
            TimeSpan up = TimeSpan.FromMilliseconds(Up()); string age = up.TotalDays >= 1 ? (int)up.TotalDays + " d " + up.Hours + " h" : up.Hours + " h " + up.Minutes + " min"; status.Text = s.All.Count + " processes  \u00B7  on for " + age; if (!on) return; const double G = 1073741824.0;
            cpu.Show(s.Cpu.ToString("0") + "%", ""); cores.Show(s.Cores); if (s.Heat > 0) cpuFacts.Show("Temperature", s.Heat.ToString("0") + " \u00B0C"); if (s.Watt > 0) cpuFacts.Show("Power", s.Watt.ToString("0") + " W"); if (s.Ghz > 0) cpuFacts.Show("Speed", s.Ghz.ToString("0.0") + " GHz"); cpuFacts.Show("Busiest thread", (s.Cores.Length == 0 ? 0 : s.Cores.Max()).ToString("0") + "%"); if (TaskDeep.Cores > 0) cpuFacts.Show("Cores / threads", TaskDeep.Cores + " / " + s.Cores.Length); if (TaskDeep.Cache > 0) cpuFacts.Show("L3 cache", (TaskDeep.Cache >> 20) + " MB");
            cpuFacts.Show("Processes", s.All.Count.ToString()); cpuFacts.Show("Threads", s.Threads.ToString("N0")); cpuFacts.Show("Handles", s.Handles.ToString("N0")); cpuFacts.Show("On for", age); bool ask = s.Heat <= 0 && TaskDeep.Burner != "" && DateTime.UtcNow > burnAsk && !TaskDeep.BurnerRuns; if (ask != (heat.Visibility == Visibility.Visible)) { heat.Visibility = ask ? Visibility.Visible : Visibility.Collapsed; TaskTiles.Again(heat); }
            mem.Name2((s.MemTotal / G).ToString("0") + " GB" + (TaskDeep.Kind == "" ? "" : "  " + TaskDeep.Kind + ",  " + TaskDeep.Sticks)); mem.Show(m.ToString("0") + "%", ""); Func<long, string> gb = b => (b / G).ToString("0.0") + " GB"; memFacts.Show("In use", gb(s.MemUsed)); memFacts.Show("Available", gb(s.MemTotal - s.MemUsed)); if (s.Cached > 0) memFacts.Show("Cache", gb(s.Cached)); memFacts.Show("Compressed", gb(s.Packed)); memFacts.Show("Windows' core", gb(s.Kernel)); memFacts.Show("Committed", (s.Commit / G).ToString("0") + " / " + (s.CommitMax / G).ToString("0") + " GB");
            gpu.Show(s.Gpu.ToString("0") + "%", ""); parts.Show(s.Engines); TaskGpu k = s.Card; long used = s.GpuMem > 0 || k == null ? s.GpuMem : k.Used, total = k != null && k.Total > 0 ? k.Total : gpuTotal; gpuFacts.Show("Video memory", (used / G).ToString("0.0") + (total > 0 ? " / " + (total / G).ToString("0") : "") + " GB");
            if (k != null) { if (k.Temp >= 0) gpuFacts.Show("Temperature", k.Temp + " \u00B0C"); if (k.Watt >= 0) gpuFacts.Show("Power", k.Watt + (k.MaxWatt > 0 ? " / " + k.MaxWatt : "") + " W"); if (k.Fan >= 0) gpuFacts.Show("Fan", k.Fan == 0 ? "Off" : k.Fan + "%"); if (k.Core >= 0) gpuFacts.Show("Core clock", k.Core + " MHz"); if (k.Mem >= 0) gpuFacts.Show("Memory clock", k.Mem + " MHz"); }
            net.Name2(s.Net + (s.Maker == "" ? "" : ",  " + s.Maker)); net.Show(Rate(s.Down + s.Up), ""); netFacts.Show("Down", Rate(s.Down)); netFacts.Show("Up", Rate(s.Up)); if (s.Link > 0) netFacts.Show("Connection", s.Link >= 1000000000 ? (s.Link / 1e9).ToString("0.#") + " Gbit/s" : s.Link / 1000000 + " Mbit/s"); netFacts.Show("Received", TaskList.Size(s.NetIn)); netFacts.Show("Sent", TaskList.Size(s.NetOut)); if (s.Address != "") netFacts.Secret("Address", s.Address, gate);
        }
        DateTime burnAsk;
        void Drives(TaskSnap s, bool glide)
        {
            if (s.Drives.Count == 0) return; bool on = Current == "performance"; foreach (int gone in disks.Keys.Where(k => s.Drives.All(d => d.No != k)).ToList()) { tiles.Children.Remove(disks[gone].Card); disks.Remove(gone); }
            foreach (TaskDrive d in s.Drives)
            {
                DiskCard c; if (!disks.TryGetValue(d.No, out c)) { c = new DiskCard(); var more = Ui.Col(c.Facts, c.Space.At(0, 14, 0, 0)); more.Margin = new Thickness(0, 12, 0, 0); c.Card = new TaskCard(d.Name, d.Bus + ",  " + TaskDrive.Big(d.Size), green, more) { Half = true }; disks[d.No] = c; tiles.Children.Insert(2 + disks.Keys.Count(k => k < d.No), c.Card); }
                c.Card.Chart.Add(d.Busy, glide); if (!on) continue; c.Card.Show(d.Busy.ToString("0") + "%", ""); c.Facts.Show("Reading", Rate(d.Read)); c.Facts.Show("Writing", Rate(d.Write)); c.Facts.Show("Response", d.Wait.ToString(d.Wait < 10 ? "0.0" : "0") + " ms"); if (d.Temp > 0) c.Facts.Show("Temperature", d.Temp + " \u00B0C"); if (d.Worn >= 0) c.Facts.Show("Life left", Math.Max(0, 100 - d.Worn) + "%"); if (d.Written >= 0) c.Facts.Show("Written ever", TaskDrive.Big(d.Written)); if (d.Loaded >= 0) c.Facts.Show("Read ever", TaskDrive.Big(d.Loaded)); if (d.Hours >= 0) c.Facts.Show("Switched on", d.Hours.ToString("N0") + " h"); if (d.Starts >= 0) c.Facts.Show("Starts", d.Starts.ToString("N0")); if (c.Space.Show(d.Parts)) TaskTiles.Again(c.Space);
            }
        }
        [DllImport("kernel32.dll")] static extern ulong GetTickCount64(); static double Up() { return GetTickCount64(); }
        static string Rate(double b) { return b < 1024 ? "0 KB/s" : TaskList.Size(b) + "/s"; }

        // ---- actions
        void Say(string s, List<TaskProc> stuck) { note.Text = s; note.Visibility = s == "" ? Visibility.Collapsed : Visibility.Visible; status.Visibility = s == "" ? Visibility.Visible : Visibility.Collapsed; refused = stuck ?? new List<TaskProc>(); admin.Visibility = refused.Count > 0 ? Visibility.Visible : Visibility.Collapsed; noteUntil = DateTime.UtcNow.AddSeconds(12); }
        static bool Can(TaskRow r) { return r != null && (r.P != null ? !TaskEnd.Needed(r.P) : !r.G.Needed); }
        void Buttons() { TaskRow r = List.Row; bool can = Can(r); end.Opacity = can ? 1 : 0.4; end.IsHitTestVisible = can; end.Focusable = can; endText.Text = r != null && r.G.Shell && r.P == null ? "Restart" : "End task"; }
        void End()
        {
            TaskRow r = List.Row; if (r == null) return; if (!Can(r)) { Say(TaskEnd.Mine(r.G.First) ? "To stop Halo, choose Quit Halo in its menu." : "Windows needs " + r.Name + " to keep running.", null); return; } if (r.G.Shell && r.P == null) { TaskEnd.Shell(); Say("Explorer is starting again.", null); return; }
            var stuck = new List<TaskProc>(); bool needed = false; foreach (TaskProc p in r.P != null ? new List<TaskProc> { r.P } : r.G.Of) { string a = TaskEnd.End(p, 1); if (a == "admin") stuck.Add(p); else if (a == "needed") needed = true; }
            Say(stuck.Count > 0 ? r.G.Name + " runs with administrator rights." : needed ? "Windows needs " + r.G.Name + " to keep running." : r.G.Name + " ended.", stuck); if (eye != null) eye.Again();
        }
        void Menu(TaskRow r)
        {
            POINT p; N.GetCursorPos(out p); var l = new List<MenuEntry>(); bool can = Can(r); TaskProc one = r.P ?? r.G.First; if (r.P == null && r.G.Kind == 0 && !r.G.Shell) { var pids = new HashSet<int>(r.G.Of.Select(x => x.Pid)); l.Add(new MenuEntry("\uE8BB", "Close normally", null, delegate { foreach (Win w in App.Tiler.Wins.Where(x => pids.Contains((int)x.Pid)).ToList()) N.PostMessage(w.H, 0x10, IntPtr.Zero, IntPtr.Zero); })); }
            l.Add(new MenuEntry(r.G.Shell && r.P == null ? "\uE72C" : "\uE711", r.G.Shell && r.P == null ? "Restart" : "End task", "Del", End) { Danger = true, Off = !can }); l.Add(MenuEntry.Rule); var pri = new List<MenuEntry>(); foreach (var k in new[] { ProcessPriorityClass.High, ProcessPriorityClass.AboveNormal, ProcessPriorityClass.Normal, ProcessPriorityClass.BelowNormal, ProcessPriorityClass.Idle }) { var c = k; string t = c == ProcessPriorityClass.AboveNormal ? "Above normal" : c == ProcessPriorityClass.BelowNormal ? "Below normal" : c == ProcessPriorityClass.Idle ? "Low" : c.ToString(); pri.Add(new MenuEntry("", t, null, delegate { Priority(r, c, t); })); }
            l.Add(new MenuEntry { Icon = "\uE9E9", Text = "Priority", Sub = pri, Off = !can }); string f = one.File; l.Add(new MenuEntry("\uE8B7", "Open file location", null, delegate { Files.Open(Path.GetDirectoryName(f)); }) { Off = f == "" }); l.Add(new MenuEntry("\uE8C8", "Copy path", null, delegate { try { Clipboard.SetDataObject(f, true); } catch (COMException) { } }) { Off = f == "" });
            l.Add(new MenuEntry("\uE721", "Search the web", null, delegate { Web.Search(one.Name + " " + r.G.Name); })); HaloMenu.Show(p.X, p.Y, l);
        }
        void Priority(TaskRow r, ProcessPriorityClass c, string t) { bool no = false; foreach (TaskProc p in r.P != null ? new List<TaskProc> { r.P } : r.G.Of) try { using (var x = Process.GetProcessById(p.Pid)) if (x.StartTime.ToFileTimeUtc() == p.Born) x.PriorityClass = c; } catch (System.ComponentModel.Win32Exception) { no = true; } catch (ArgumentException) { } catch (InvalidOperationException) { } Say(no ? r.G.Name + " does not allow this." : r.G.Name + ": priority " + t.ToLowerInvariant() + " until it closes.", null); }

        // ---- window
        public bool Typed(string t) { if (field.Box.IsKeyboardFocused || string.IsNullOrEmpty(t) || t.Trim() == "" || char.IsControl(t[0])) return false; field.Box.Focus(); field.Box.Text += t; field.Box.CaretIndex = field.Box.Text.Length; return true; }   // just start typing
        readonly WinKeys keys; readonly DockPanel topRow; void Room() { topRow.Margin = new Thickness(slim && WinKeys.AtLeft ? 58 : 0, 0, 0, 0); }
        public void Zoomed(bool on) { keys.Zoomed(on); }
        public bool Caption(Point p) { if (p.Y >= Bar || p.Y < 0) return false; for (var x = InputHitTest(p) as DependencyObject; x != null && x != this; x = VisualTreeHelper.GetParent(x)) if (x is SetTap || x is SetField) return false; return true; }
        public bool Key(Key k, ModifierKeys m)
        {
            if (AskSheet.Now != null) return false;   // the password sheet has the keyboard
            if (k == System.Windows.Input.Key.F && m == ModifierKeys.Control) { field.Box.Focus(); field.Box.SelectAll(); return true; } if (k == System.Windows.Input.Key.Escape && field.Box.Text != "") { field.Clear(); List.Focus(); return true; }
            if (field.Box.IsKeyboardFocused && k == System.Windows.Input.Key.Down) { List.Focus(); return false; } return false;
        }
    }

    class TaskWindow : Window
    {
        [DllImport("user32.dll")] static extern IntPtr DefWindowProc(IntPtr h, int m, IntPtr w, IntPtr l); public readonly TaskView View = new TaskView(); public IntPtr H;
        public TaskWindow()
        {
            Title = "Task Manager"; WindowStyle = WindowStyle.SingleBorderWindow; ResizeMode = ResizeMode.CanResize; Background = Brushes.Transparent; WindowStartupLocation = WindowStartupLocation.Manual; FontFamily = Ui.Font; Foreground = Ui.White; UseLayoutRounding = true; MinWidth = 380; MinHeight = 280; Content = View; TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display); Icon = Icons.For("", TaskHub.Exe, "", "Task Manager", 32);
            View.OnMinimise = () => WindowState = WindowState.Minimized; View.OnMaximise = () => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; View.OnClose = Close; View.Hidden = delegate { if (WindowState == WindowState.Minimized) return true; Win w = App.Tiler.Wins.Find(x => x.H == H); return w != null && w.Parked; };
            StateChanged += delegate { View.Zoomed(WindowState == WindowState.Maximized); View.Woke(); }; Activated += delegate { View.Woke(); }; Closed += delegate { View.Stop(); Tiler.Own.Remove(H); }; PreviewKeyDown += delegate(object s, KeyEventArgs e) { if (View.Key(e.Key, Keyboard.Modifiers)) e.Handled = true; }; PreviewTextInput += delegate(object s, TextCompositionEventArgs e) { if (View.Typed(e.Text)) e.Handled = true; };
        }
        public void Begin()
        {
            Mon m = App.Tiler.MouseMon(); RECT a = m.Work; int w = Math.Min((int)(960 * m.Scale), a.W - 40), hh = Math.Min((int)(700 * m.Scale), a.H - 40), x = a.L + (a.W - w) / 2, y = a.T + (a.H - hh) / 2; WinKeep.Place("tasks", this, ref x, ref y, ref w, ref hh); Left = x / m.Scale; Top = y / m.Scale; Width = w / m.Scale; Height = hh / m.Scale;
            new WindowInteropHelper(this).EnsureHandle(); N.SetWindowPos(H, IntPtr.Zero, x, y, w, hh, N.NOZORDER | N.NOACTIVATE | N.FRAMECHANGED); View.Start(); Show(); N.Focus(H); Activate(); View.List.Focus();
        }
        public void Front() { if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; N.Focus(H); Activate(); }
        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e); H = new WindowInteropHelper(this).Handle; var src = HwndSource.FromHwnd(H); src.CompositionTarget.BackgroundColor = Colors.Transparent; src.AddHook(Proc); Tiler.Own.Add(H); N.SetLong(H, -20, new IntPtr(N.GetLong(H, -20).ToInt64() | 0x40000)); N.Attr(H, 20, 1); N.Attr(H, 33, Themes.Corner); N.Glass(H, 0xD81C1614); N.SetWindowPos(H, IntPtr.Zero, 0, 0, 0, 0, N.NOSIZE | N.NOMOVE | N.NOZORDER | N.NOACTIVATE | N.FRAMECHANGED);
        }
        // As the settings window: no Windows frame, the glass runs to the edges.
        IntPtr Proc(IntPtr w, int m, IntPtr wp, IntPtr lp, ref bool done)
        {
            if (m == 0x83 && wp != IntPtr.Zero)
            {
                if (N.IsZoomed(w)) { var r = (RECT)Marshal.PtrToStructure(lp, typeof(RECT)); var i = new N.MONITORINFOEX { cb = Marshal.SizeOf(typeof(N.MONITORINFOEX)) }; if (N.GetMonitorInfo(N.MonitorFromPoint(new POINT { X = (r.L + r.R) / 2, Y = (r.T + r.B) / 2 }, 2), ref i)) Marshal.StructureToPtr(i.Work, lp, false); } done = true; return IntPtr.Zero;
            }
            if (m == 0x86) { done = true; return DefWindowProc(w, m, wp, new IntPtr(-1)); } if (m != 0x84) return IntPtr.Zero;
            long l = lp.ToInt64(); int x = (short)(l & 0xFFFF), y = (short)(l >> 16 & 0xFFFF); RECT q = N.Rect(w); if (!N.IsZoomed(w)) { int b = 6; bool le = x < q.L + b, ri = x >= q.R - b, up = y < q.T + b, lo = y >= q.B - b; int hit = up ? (le ? 13 : ri ? 14 : 12) : lo ? (le ? 16 : ri ? 17 : 15) : le ? 10 : ri ? 11 : 0; if (hit != 0) { done = true; return new IntPtr(hit); } }
            if (View.Caption(View.PointFromScreen(new Point(x, y)))) { done = true; return new IntPtr(2); } return IntPtr.Zero;
        }
    }

    // Pictures and checks. Only used by --preview.
    static class TaskTest
    {
        static void Shoot(int w, int h, string name, string page, Action<TaskView, TaskSnap> then)
        {
            var eye = new TaskEye(); eye.Look(); TaskView.Hardware(); var v = new TaskView { Windows = () => new HashSet<int>(App.Tiler.Wins.Select(x => (int)x.Pid)) }; v.Named(); v.Go(page); var root = new Border { Width = w, Height = h, Child = v, Background = Ui.B(225, 20, 22, 29) }; root.Measure(new Size(w, h)); root.Arrange(new Rect(0, 0, w, h)); root.UpdateLayout();
            TaskSnap s = null; int n = page == "performance" ? 14 : 2; for (int i = 0; i < n; i++) { Thread.Sleep(page == "performance" ? 200 : 700); s = eye.Look(); v.Take(s); } if (then != null) then(v, s); root.UpdateLayout(); App.Shoot(root, w, h, name); eye.Free();
        }
        public static void Pictures()
        {
            Shoot(960, 700, "tasks", "processes", null); Shoot(960, 700, "tasks-name", "processes", (v, s) => { v.List.SortBy(0); var g = TaskGroup.From(s.All, v.Windows()).First(x => x.Kind == 0 && x.Of.Count > 2); v.List.Unfold(g.Key); v.List.Pick(g.Key); }); Shoot(500, 700, "tasks-500", "processes", (v, s) => v.List.SortBy(2)); Shoot(960, 1500, "tasks-perf", "performance", null); Shoot(500, 2300, "tasks-perf-500", "performance", null); Shoot(960, 700, "tasks-boot", "startup", null); Shoot(960, 720, "tasks-light", "lighting", null); Shoot(500, 760, "tasks-light-500", "lighting", null);
        }
        public static void Check(string file)
        {
            var o = new StringBuilder(); int bad = 0; Action<string, bool> ok = (n, r) => { if (!r) bad++; o.AppendLine((r ? "ok    " : "FAIL  ") + n); }; var eye = new TaskEye(); eye.Look(); var burn = new Thread(delegate() { var c = Stopwatch.StartNew(); while (c.ElapsedMilliseconds < 1500) { } }) { IsBackground = true }; burn.Start(); Thread.Sleep(1000); TaskSnap s = eye.Look(); int me = Process.GetCurrentProcess().Id; TaskProc mine = s.All.Find(p => p.Pid == me);
            var real = Process.GetProcesses(); ok("all processes (" + s.All.Count + ", .NET counts " + real.Length + ")", Math.Abs(s.All.Count - (real.Length - 1)) <= 6); ok("own cpu, one full thread: " + mine.Cpu.ToString("0.00") + "% of " + (100.0 / Environment.ProcessorCount).ToString("0.00"), Math.Abs(mine.Cpu - 100.0 / Environment.ProcessorCount) < 2.5);
            int same = 0, seen = 0; foreach (Process r in real) { TaskProc p = s.All.Find(x => x.Pid == r.Id); if (p == null || p.Pid == 4) continue; try { seen++; if (string.Equals(r.ProcessName, p.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? p.Name.Substring(0, p.Name.Length - 4) : p.Name, StringComparison.OrdinalIgnoreCase) && Math.Abs(r.Threads.Count - p.Threads) <= 12 && Math.Abs(r.HandleCount - p.Handles) <= Math.Max(80, p.Handles / 8)) same++; else o.AppendLine("      differs: " + r.ProcessName + " / " + p.Name + " threads " + r.Threads.Count + "/" + p.Threads + " handles " + r.HandleCount + "/" + p.Handles); } catch { } } ok("names, threads and handles agree " + same + "/" + seen, same >= seen * 0.97);
            ok("cpu " + s.Cpu.ToString("0.0") + ", cores " + s.Cores.Length + " average " + s.Cores.Average().ToString("0.0"), s.Cores.Length == Environment.ProcessorCount && Math.Abs(s.Cores.Average() - s.Cpu) < 4); ok("memory " + TaskList.Size(s.MemUsed) + " of " + TaskList.Size(s.MemTotal), s.MemUsed > 0 && s.MemUsed < s.MemTotal); ok("graphics " + s.Gpu.ToString("0.0") + "%, " + TaskList.Size(s.GpuMem), s.GpuMem > 0); TaskGpu gc = s.Card; if (gc != null) { o.AppendLine("info  card: " + gc.Temp + " C, " + gc.Watt + "/" + gc.MaxWatt + " W, fan " + gc.Fan + "%, " + gc.Core + "/" + gc.Mem + " MHz, " + (gc.Used >> 20) + "/" + (gc.Total >> 20) + " MB"); ok("card values make sense", gc.Temp > 10 && gc.Temp < 110 && gc.Watt > 0 && gc.Watt <= gc.MaxWatt * 1.2 && gc.Fan >= 0 && gc.Fan <= 100 && gc.Core > 0 && gc.Used > 0 && gc.Used < gc.Total); } else ok("card sensors", false); ok("speed " + s.Ghz.ToString("0.00") + " GHz", s.Ghz > 0.5 && s.Ghz < 7); ok("network " + (s.Net == "" ? "none" : "found"), s.Net != "");
            string ping = Path.Combine(Environment.SystemDirectory, "ping.exe"); var kid = Process.Start(new ProcessStartInfo(ping, "-n 60 127.0.0.1") { UseShellExecute = false, CreateNoWindow = true }); Thread.Sleep(300); s = eye.Look(); TaskProc k = s.All.Find(p => p.Pid == kid.Id); ok("sees a new process", k != null && k.File.Equals(ping, StringComparison.OrdinalIgnoreCase));
            var wrong = new TaskProc { Pid = k.Pid, Born = k.Born + 1, Name = k.Name, File = k.File }; TaskEnd.End(wrong, 1); ok("leaves a reused number alone", !kid.WaitForExit(300)); ok("ends it", TaskEnd.End(k, 1) == "" && kid.WaitForExit(2000)); ok("already gone is fine", TaskEnd.End(k, 1) == ""); foreach (string n in new[] { "csrss.exe", "lsass.exe", "svchost.exe", "dwm.exe", "winlogon.exe", "services.exe", "System" }) { TaskProc p = s.All.Find(x => x.Name.Equals(n, StringComparison.OrdinalIgnoreCase)); ok("protected: " + n, p != null && TaskEnd.Needed(p)); } ok("system programs known: " + s.All.Count(x => x.File != "") + "/" + s.All.Count, s.All.Count(x => x.File == "") <= 6 && s.All.Any(x => x.Name == "csrss.exe" && File.Exists(x.File))); ok("protected: Halo", TaskEnd.Needed(mine));
            var g = TaskGroup.From(s.All, new HashSet<int> { me }); ok("groups add up", g.Sum(x => x.Of.Count) == s.All.Count && g.Sum(x => x.Mem) == s.All.Sum(x => x.Mem)); ok("app by its window", g.Find(x => x.Of.Any(p => p.Pid == me)).Kind == 0);
            var took = new List<double>(); var cpu0 = Process.GetCurrentProcess().TotalProcessorTime; for (int i = 0; i < 12; i++) { Thread.Sleep(120); took.Add(eye.Look().Took); } o.AppendLine("info  one look: " + took.Average().ToString("0.0") + " ms, worst " + took.Max().ToString("0.0") + ", processor " + ((Process.GetCurrentProcess().TotalProcessorTime - cpu0).TotalMilliseconds / 12).ToString("0.0") + " ms"); eye.Free();
            string did = ""; var b = new KeyBrain { Do = (a, n) => did += a, Mask = delegate { }, Spaces = () => 5 }; var down = new HashSet<int>(); b.Held = x => down.Contains(x); down.Add(0x11); down.Add(0x10); ok("Ctrl+Shift+Esc", b.Key(0x1B, true, 1000) && did == "tasks" && b.Key(0x1B, true, 1030) && did == "tasks" && b.Key(0x1B, false, 1060)); down.Remove(0x10); did = ""; ok("Ctrl+Esc opens Halo's search", b.Key(0x1B, true, 2000) && did == "start" && b.Key(0x1B, false, 2050)); down.Clear(); did = ""; down.Add(0x12); ok("Alt+F4 stays with the app", !b.Key(0x73, true, 2500) && did == ""); b.Desk = () => true; ok("Alt+F4 on the desktop", b.Key(0x73, true, 2600) && did == "power" && b.Key(0x73, false, 2650)); down.Clear(); did = ""; ok("plain Esc", !b.Key(0x1B, true, 3000) && did == "");
            o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); File.WriteAllText(file, o.ToString());
        }
    }
}

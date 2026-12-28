using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;

namespace Halo
{
    class ServiceInfo { public string Name = "", Title = "", About = "", Command = "", Account = "", Maker = "", Mode = ""; public int State, Pid; public bool Windows, Stoppable; }   // Mode: auto, delayed, manual, disabled, boot; State: 1 stopped, 4 running

    // Windows' services: reading for everybody, changing for an administrator.
    static class Services
    {
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr OpenSCManagerW(string pc, string db, uint rights);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr OpenServiceW(IntPtr m, string name, uint rights);
        [DllImport("advapi32.dll")] static extern bool CloseServiceHandle(IntPtr h);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool EnumServicesStatusExW(IntPtr m, int level, uint type, uint state, IntPtr b, int size, out int need, out int count, ref int from, string group);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool QueryServiceConfigW(IntPtr s, IntPtr b, int size, out int need);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool QueryServiceConfig2W(IntPtr s, int level, IntPtr b, int size, out int need);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool ChangeServiceConfigW(IntPtr s, uint type, uint start, uint error, string file, string group, IntPtr tag, string need, string user, string pass, string title);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool ChangeServiceConfig2W(IntPtr s, int level, ref int on);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool StartServiceW(IntPtr s, int n, IntPtr args);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool ControlService(IntPtr s, int what, [Out] int[] status);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool QueryServiceStatus(IntPtr s, [Out] int[] status);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool EnumDependentServicesW(IntPtr s, uint state, IntPtr b, int size, out int need, out int count);
        // Windows needs these at every moment.
        static readonly HashSet<string> core = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "RpcSs", "RpcEptMapper", "DcomLaunch", "LSM", "SamSs", "PlugPlay", "Power", "ProfSvc", "UserManager", "gpsvc", "EventLog", "CoreMessagingRegistrar", "BrokerInfrastructure", "SystemEventsBroker", "CryptSvc", "Schedule", "StateRepository", "AppXSvc", "Winmgmt", "nsi", "KeyIso", "VaultSvc", "TrustedInstaller", "DeviceInstall", "Netlogon", "TimeBrokerSvc", "SgrmBroker" };
        // And these protect this PC. Halo leaves them on.
        static readonly HashSet<string> guard = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "WinDefend", "WdNisSvc", "WdFilter", "WdBoot", "WdNisDrv", "Sense", "SecurityHealthService", "wscsvc", "MpsSvc", "BFE", "mpssvc", "MDCoreSvc", "webthreatdefsvc", "wuauserv", "UsoSvc", "WaaSMedicSvc", "BITS", "AppIDSvc", "Appinfo", "TokenBroker" };
        static string Bare(string n) { return Regex.Replace(n ?? "", @"_[0-9a-f]{4,8}\z", "", RegexOptions.IgnoreCase); }   // one for every user: "CDPUserSvc_4f1a2"
        // null: it may be stopped or switched off. Else why not.
        public static string Keep(string name) { string n = Bare(name); return core.Contains(n) ? "Windows cannot do without this service, so Halo leaves it alone." : guard.Contains(n) ? "This service protects this PC or keeps Windows up to date, so Halo leaves it on." : null; }
        public static string Say(string mode) { return mode == "auto" ? "Automatic" : mode == "delayed" ? "Automatic, a little later" : mode == "manual" ? "When needed" : mode == "disabled" ? "Never" : mode == "boot" ? "With Windows itself" : "Unknown"; }
        public static string State(int s) { return s == 4 ? "Running" : s == 1 ? "Stopped" : s == 2 ? "Starting" : s == 3 ? "Stopping" : s == 7 ? "Paused" : "Busy"; }
        internal static bool GoodName(string n) { return !string.IsNullOrEmpty(n) && n.Length <= 256 && n.IndexOfAny(new[] { '/', '\\', '"' }) < 0; }

        static T With<T>(string name, uint rights, Func<IntPtr, T> f)
        {
            IntPtr m = OpenSCManagerW(null, null, 1); if (m == IntPtr.Zero) throw new Win32Exception(); try { IntPtr s = OpenServiceW(m, name, rights); if (s == IntPtr.Zero) throw new Win32Exception(); try { return f(s); } finally { CloseServiceHandle(s); } } finally { CloseServiceHandle(m); }
        }
        delegate bool Fill(IntPtr b, int size, out int need);
        static T Buffer<T>(Fill call, Func<IntPtr, T> read, T none) { int need; call(IntPtr.Zero, 0, out need); if (need <= 0 || need > 1 << 20) return none; IntPtr b = Marshal.AllocHGlobal(need); try { int n2; return call(b, need, out n2) ? read(b) : none; } finally { Marshal.FreeHGlobal(b); } }

        public static List<ServiceInfo> Read()
        {
            var l = new List<ServiceInfo>(); IntPtr m = OpenSCManagerW(null, null, 5); if (m == IntPtr.Zero) throw new Win32Exception(); try
            {
                int from = 0, size = 256 << 10; IntPtr b = Marshal.AllocHGlobal(size); try { while (true) { int need, count; bool ok = EnumServicesStatusExW(m, 0, 0x30, 3, b, size, out need, out count, ref from, null); if (!ok && Marshal.GetLastWin32Error() != 234) throw new Win32Exception(); for (int i = 0; i < count; i++) { IntPtr p = IntPtr.Add(b, i * 56); l.Add(new ServiceInfo { Name = Marshal.PtrToStringUni(Marshal.ReadIntPtr(p)) ?? "", Title = Marshal.PtrToStringUni(Marshal.ReadIntPtr(p, 8)) ?? "", State = Marshal.ReadInt32(p, 20), Stoppable = (Marshal.ReadInt32(p, 24) & 1) != 0, Pid = Marshal.ReadInt32(p, 44) }); } if (ok || count == 0) break; } } finally { Marshal.FreeHGlobal(b); }
                foreach (ServiceInfo x in l)
                {
                    IntPtr s = OpenServiceW(m, x.Name, 1); if (s == IntPtr.Zero) continue; try { Config1(s, x); } finally { CloseServiceHandle(s); }
                }
            }
            finally { CloseServiceHandle(m); }
            var makers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); foreach (ServiceInfo x in l) { string f = FileOf(x.Command), who; if (!makers.TryGetValue(f, out who)) makers[f] = who = Maker(f); x.Maker = who; x.Windows = who.StartsWith("Microsoft", StringComparison.OrdinalIgnoreCase); } return l;
        }
        static void Config1(IntPtr s, ServiceInfo x)
        {
            x.Mode = Mode(s); Buffer<bool>((IntPtr b, int n, out int need) => QueryServiceConfigW(s, b, n, out need), b => { x.Command = Marshal.PtrToStringUni(Marshal.ReadIntPtr(b, 16)) ?? ""; x.Account = Marshal.PtrToStringUni(Marshal.ReadIntPtr(b, 48)) ?? ""; return true; }, false); x.About = Buffer((IntPtr b, int n, out int need) => QueryServiceConfig2W(s, 1, b, n, out need), b => Marshal.PtrToStringUni(Marshal.ReadIntPtr(b)) ?? "", "");
        }
        static string Mode(IntPtr s) { int t = Buffer((IntPtr b, int n, out int need) => QueryServiceConfigW(s, b, n, out need), b => Marshal.ReadInt32(b, 4), -1); if (t == 2 && Buffer((IntPtr b, int n, out int need) => QueryServiceConfig2W(s, 3, b, n, out need), b => Marshal.ReadInt32(b), 0) != 0) return "delayed"; return t == 2 ? "auto" : t == 3 ? "manual" : t == 4 ? "disabled" : t == 0 || t == 1 ? "boot" : ""; }
        // The program in "C:\Program Files\X\x.exe" -k y, also without quotes.
        internal static string FileOf(string cmd)
        {
            string c = Environment.ExpandEnvironmentVariables(cmd ?? "").Trim(); if (c.StartsWith("\\??\\")) c = c.Substring(4); if (c.StartsWith("\"")) { int e = c.IndexOf('"', 1); return e < 0 ? c.Trim('"') : c.Substring(1, e - 1); } int i = c.IndexOf(".exe", StringComparison.OrdinalIgnoreCase); return i < 0 ? c.Split(' ')[0] : c.Substring(0, i + 4);
        }
        static string Maker(string f) { try { return f != "" && File.Exists(f) ? (FileVersionInfo.GetVersionInfo(f).CompanyName ?? "").Trim() : ""; } catch (Exception e) { if (e is IOException || e is UnauthorizedAccessException || e is ArgumentException) return ""; throw; } }
        // What runs because of this one, and stops with it.
        public static List<string> Needing(string name)
        {
            try { return With(name, 8, s => { int need, count; EnumDependentServicesW(s, 1, IntPtr.Zero, 0, out need, out count); if (need <= 0) return new List<string>(); IntPtr b = Marshal.AllocHGlobal(need); try { if (!EnumDependentServicesW(s, 1, b, need, out need, out count)) return new List<string>(); return Enumerable.Range(0, count).Select(i => Marshal.PtrToStringUni(Marshal.ReadIntPtr(b, i * 48))).Where(x => x != null).ToList(); } finally { Marshal.FreeHGlobal(b); } }); } catch (Win32Exception) { return new List<string>(); }
        }

        // ---- changing. A number of Windows comes back, 0 is good.
        static bool Wait(IntPtr s, int state, int ms) { var st = new int[7]; for (int i = 0; i < ms / 200; i++) { if (!QueryServiceStatus(s, st)) return false; if (st[1] == state) return true; Thread.Sleep(200); } return false; }
        public static int Start(string name) { if (!GoodName(name)) return ToolWork.Refused; return With(name, 0x14, s => { if (!StartServiceW(s, 0, IntPtr.Zero)) { int e = Marshal.GetLastWin32Error(); return e == 1056 ? 0 : e; } var st = new int[7]; for (int i = 0; i < 150; i++) { if (!QueryServiceStatus(s, st)) return 1; if (st[1] == 4) return 0; if (st[1] == 1) return st[3] != 0 ? st[3] : i < 5 ? 1053 : 0; Thread.Sleep(200); } return ToolWork.Slow; }); }
        public static int Stop(string name)
        {
            if (!GoodName(name) || Keep(name) != null) return ToolWork.Refused; List<string> also = Needing(name); if (also.Exists(x => Keep(x) != null)) return ToolWork.Refused; foreach (string n in also) { int r = One(n); if (r != 0) return r; } return One(name);
        }
        static int One(string name) { return With(name, 0x24, s => { if (!ControlService(s, 1, new int[7])) { int e = Marshal.GetLastWin32Error(); if (e != 1061 && e != 1062) return e; } return Wait(s, 1, 30000) ? 0 : ToolWork.Slow; }); }
        public static int Again(string name)
        {
            if (!GoodName(name) || Keep(name) != null) return ToolWork.Refused; List<string> also = Needing(name); int r = Stop(name); if (r != 0) return r; r = Start(name); if (r != 0) return r; also.Reverse(); foreach (string n in also) Start(n); return 0;
        }
        public static int Mode(string name, string mode)
        {
            int n = mode == "auto" || mode == "delayed" ? 2 : mode == "manual" ? 3 : mode == "disabled" ? 4 : -1; if (n < 0 || !GoodName(name) || Keep(name) != null) return ToolWork.Refused;
            return With(name, 3, s => { if (Mode(s) == "boot") return ToolWork.Refused; if (!ChangeServiceConfigW(s, uint.MaxValue, (uint)n, uint.MaxValue, null, null, IntPtr.Zero, null, null, null, null)) return Marshal.GetLastWin32Error(); int late = mode == "delayed" ? 1 : 0; if (n == 2 && !ChangeServiceConfig2W(s, 3, ref late) && late == 1) return Marshal.GetLastWin32Error(); return 0; });
        }
    }
}

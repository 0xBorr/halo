using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Halo
{
    class AdminReply { public bool Ok, Cancelled; public string Say = ""; public Dictionary<string, object> Data = new Dictionary<string, object>(); public List<Dictionary<string, object>> Rows(string n) { return PageAdmin.Rows(Data, n); } }
    class AdminNo : Exception { public AdminNo(string s) : base(s) { } }   // "no", with a reason that a person can read

    // What the pages need an administrator for. A second Halo does one thing from the list below and ends, like the rest of Own. What it needs to know (a name, a folder, a password)
    // goes through a private pipe and never stands on a command line. The helper only listens to the very same Halo.exe, and checks everything it is told once more.
    static class PageAdmin
    {
        static readonly Dictionary<string, Func<Dictionary<string, object>, SecurityIdentifier, Dictionary<string, object>>> verbs = new Dictionary<string, Func<Dictionary<string, object>, SecurityIdentifier, Dictionary<string, object>>> {
            { "security-more", (d, who) => Shield.AdminLook() }, { "security-skip", (d, who) => Shield.AdminSkip(d) }, { "drives", (d, who) => DriveHealth.AdminLook() }, { "net-dns", (d, who) => MoreWork.AdminDns(d) }, { "net-ip", (d, who) => MoreWork.AdminIp(d) }, { "net-reset", (d, who) => MoreWork.AdminReset() }, { "feature", (d, who) => MoreWork.AdminFeature(d) }, { "energy", (d, who) => EnergyUse.AdminLook() }, { "plans", (d, who) => HaloPlans.AdminMake() },
            { "printer-add", (d, who) => Printing.AdminAdd(d) }, { "printer-remove", (d, who) => Printing.AdminRemove(d) }, { "user-add", (d, who) => People.AdminAdd(d) }, { "user-kind", (d, who) => People.AdminKind(d, who) }, { "user-remove", (d, who) => People.AdminRemove(d, who) }, { "picture", (d, who) => Portrait.AdminSet(d, who) } };
        public static bool Has(string verb) { return verbs.ContainsKey(verb ?? ""); }
        internal static IEnumerable<string> Verbs { get { return verbs.Keys; } }

        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetNamedPipeClientProcessId(IntPtr pipe, out uint pid);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetNamedPipeServerProcessId(IntPtr pipe, out uint pid);
        [DllImport("kernel32.dll")] static extern int GetProcessId(IntPtr h);
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint a, bool i, uint pid);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool OpenProcessToken(IntPtr p, uint a, out IntPtr t);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        const int Most = 12 << 20;

        // ---- small readers, for both sides
        public static string Text(Dictionary<string, object> d, string n) { object v; return d != null && d.TryGetValue(n, out v) ? v as string ?? "" : ""; }
        public static bool Yes(Dictionary<string, object> d, string n) { object v; return d != null && d.TryGetValue(n, out v) && v is bool && (bool)v; }
        public static List<Dictionary<string, object>> Rows(Dictionary<string, object> d, string n) { object v; var a = d != null && d.TryGetValue(n, out v) ? v as System.Collections.IEnumerable : null; return a == null ? new List<Dictionary<string, object>>() : a.OfType<Dictionary<string, object>>().ToList(); }
        public static List<string> Texts(Dictionary<string, object> d, string n) { object v; var a = d != null && d.TryGetValue(n, out v) && !(v is string) ? v as System.Collections.IEnumerable : null; return a == null ? new List<string>() : a.OfType<string>().ToList(); }
        internal static string Pack(Dictionary<string, object> d) { return new JavaScriptSerializer { MaxJsonLength = Most }.Serialize(d); }
        internal static Dictionary<string, object> Unpack(string s) { return new JavaScriptSerializer { MaxJsonLength = Most }.Deserialize<Dictionary<string, object>>(s) ?? new Dictionary<string, object>(); }
        internal static void Send(Stream s, Dictionary<string, object> d) { byte[] b = Encoding.UTF8.GetBytes(Pack(d)); if (b.Length > Most) throw new IOException("too much to send"); s.Write(BitConverter.GetBytes(b.Length), 0, 4); s.Write(b, 0, b.Length); s.Flush(); Array.Clear(b, 0, b.Length); }
        internal static Dictionary<string, object> Take(Stream s) { int n = BitConverter.ToInt32(Exactly(s, 4), 0); if (n < 2 || n > Most) throw new IOException("not a message"); return Unpack(Encoding.UTF8.GetString(Exactly(s, n))); }
        static byte[] Exactly(Stream s, int n) { var b = new byte[n]; for (int at = 0; at < n; ) { int k = s.Read(b, at, n - at); if (k <= 0) throw new EndOfStreamException(); at += k; } return b; }
        static bool Mine(uint pid) { string path, id; N.Process(pid, out path, out id); return string.Equals(path, Install.Me, StringComparison.OrdinalIgnoreCase); }

        // ---- the asking side. Not on the UI thread. Windows shows its own question; "no" there is an ordinary answer.
        public static AdminReply Ask(string verb, Dictionary<string, object> data, int ms)
        {
            var o = new AdminReply(); if (App.Preview) { o.Say = "Not in a preview."; return o; } string name = "halo-" + Guid.NewGuid().ToString("N"); var may = new PipeSecurity();
            using (var me = WindowsIdentity.GetCurrent()) may.AddAccessRule(new PipeAccessRule(me.User, PipeAccessRights.FullControl, AccessControlType.Allow)); may.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), PipeAccessRights.ReadWrite, AccessControlType.Allow));
            try
            {
                using (var pipe = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 65536, 65536, may)) using (Process p = Own.Start(verb, name))
                {
                    if (p == null) { o.Say = "It did not start."; return o; } IAsyncResult come = pipe.BeginWaitForConnection(null, null); var clock = Stopwatch.StartNew();
                    while (!come.AsyncWaitHandle.WaitOne(120)) if (p.HasExited || clock.ElapsedMilliseconds > 30000) { o.Say = "Halo\u2019s helper did not start. Nothing was changed."; return o; }
                    pipe.EndWaitForConnection(come); uint pid; if (!GetNamedPipeClientProcessId(pipe.SafePipeHandle.DangerousGetHandle(), out pid) || pid != (uint)GetProcessId(p.Handle) && !Mine(pid)) { o.Say = "Another program answered, so nothing was sent."; return o; }
                    var talk = Task.Factory.StartNew(() => { Send(pipe, data ?? new Dictionary<string, object>()); return Take(pipe); }, TaskCreationOptions.LongRunning); if (!talk.Wait(ms)) { talk.ContinueWith(x => x.Exception, TaskContinuationOptions.OnlyOnFaulted); o.Say = "It takes too long. Look again in a moment to see if it was done."; return o; }
                    o.Data = talk.Result; o.Ok = Yes(o.Data, "ok"); o.Say = Text(o.Data, "say"); return o;
                }
            }
            catch (Win32Exception e) { o.Cancelled = e.NativeErrorCode == 1223; o.Say = o.Cancelled ? "Nothing was changed: Windows did not get permission." : "Windows did not start it."; if (!o.Cancelled) Log.Write("administrator, " + verb + ": " + e.Message); return o; }
            catch (Exception e) { Exception x = e.GetBaseException(); Log.Write("administrator, " + verb + ": " + x.Message); o.Say = "The helper stopped before it was done."; return o; }
        }

        // ---- the helper: Halo.exe --own <verb> <pipe>. 0 done, 1 did not work, 2 not allowed
        public static int Serve(string verb, string name)
        {
            if (!Has(verb) || name == null || !Regex.IsMatch(name, "^halo-[0-9a-f]{32}\\z") || !Opt.Elevated()) return 2;
            using (var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.None, TokenImpersonationLevel.Identification))
            {
                pipe.Connect(15000); uint pid; if (!GetNamedPipeServerProcessId(pipe.SafePipeHandle.DangerousGetHandle(), out pid) || !Mine(pid)) return 2; SecurityIdentifier who = Owner(pid); var data = Take(pipe); Dictionary<string, object> back; int code = 0;
                try { back = verbs[verb](data, who) ?? new Dictionary<string, object>(); back["ok"] = true; } catch (AdminNo e) { code = 1; back = new Dictionary<string, object> { { "ok", false }, { "say", e.Message } }; } catch (Exception e) { code = 1; Log.Write("administrator, " + verb + ": " + e); back = new Dictionary<string, object> { { "ok", false }, { "say", "Windows did not accept this." } }; }
                Send(pipe, back); pipe.WaitForPipeDrain(); return code;
            }
        }
        // The user whose Halo asks. With somebody else's administrator password the helper itself runs as that other person.
        static SecurityIdentifier Owner(uint pid)
        {
            IntPtr p = OpenProcess(0x1000, false, pid), t = IntPtr.Zero; try { if (p == IntPtr.Zero || !OpenProcessToken(p, 0xA, out t)) throw new Win32Exception(Marshal.GetLastWin32Error()); using (var i = new WindowsIdentity(t)) return i.User; } finally { if (t != IntPtr.Zero) CloseHandle(t); if (p != IntPtr.Zero) CloseHandle(p); }
        }

        // Runs one of Windows' own programs without a window. The arguments are always fixed text or a file name Halo made up.
        public static int Tool(string exe, string args, int ms, Dictionary<string, string> env, out string said)
        {
            string file = Path.IsPathRooted(exe) ? exe : Path.Combine(Environment.SystemDirectory, exe); var i = new ProcessStartInfo(file, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true }; if (env != null) foreach (var x in env) i.EnvironmentVariables[x.Key] = x.Value;
            using (var p = Process.Start(i)) { var a = p.StandardOutput.ReadToEndAsync(); var b = p.StandardError.ReadToEndAsync(); if (!p.WaitForExit(ms)) { try { p.Kill(); } catch (Exception) { } said = ""; return -1; } said = (a.Wait(3000) ? a.Result : "") + (b.Wait(1000) ? b.Result : ""); return p.ExitCode; }
        }
        // PowerShell, for the few things Windows offers no other documented way for. The script is fixed; what the user typed arrives as environment variables, so it can never become a command.
        public static int Script(string script, Dictionary<string, string> env, int ms, out string said) { if (script.IndexOf('"') >= 0) throw new ArgumentException("no double quotes in a script"); return Tool("WindowsPowerShell\\v1.0\\powershell.exe", "-NoProfile -NonInteractive -Command \"" + script.Replace("\r", " ").Replace("\n", " ") + "\"", ms, env, out said); }
    }
}

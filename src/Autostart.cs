using System; using System.Collections.Generic; using System.IO; using System.Reflection; using System.Runtime.InteropServices; using System.Security; using System.Security.Principal; using Microsoft.Win32;
namespace Halo
{
    // Halo has to be the first thing after signing in. Programs in the Run list have to wait until Explorer is done, so a task of this user starts Halo at the sign-in itself.
    // The Run entry stays as well: when tasks are not allowed on a PC, Halo still comes, only later. The second one to arrive leaves at once (App.Main).
    static class Autostart
    {
        const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run", Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        static string Me { get { return Assembly.GetExecutingAssembly().Location; } }
        internal static string Command(string exe) { return "\"" + exe + "\" --logon"; }
        internal static string TaskName(string sid) { int i = (sid ?? "").LastIndexOf('-'); return "Halo start " + (i < 0 ? "user" : sid.Substring(i + 1)); }   // every user of the PC has an own one
        internal static string Xml(string exe, string sid)
        {
            Func<string, string> e = SecurityElement.Escape;
            return "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\"><RegistrationInfo><Description>Starts the Halo desktop at sign-in</Description></RegistrationInfo>" +
                "<Triggers><LogonTrigger><Enabled>true</Enabled><UserId>" + e(sid) + "</UserId></LogonTrigger></Triggers><Principals><Principal id=\"Author\"><UserId>" + e(sid) + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals>" +
                "<Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><AllowHardTerminate>false</AllowHardTerminate><StartWhenAvailable>false</StartWhenAvailable><IdleSettings><StopOnIdleEnd>false</StopOnIdleEnd><RestartOnIdle>false</RestartOnIdle></IdleSettings><Enabled>true</Enabled><ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>4</Priority></Settings>" +
                "<Actions Context=\"Author\"><Exec><Command>" + e(exe) + "</Command><Arguments>--logon</Arguments><WorkingDirectory>" + e(Path.GetDirectoryName(exe)) + "</WorkingDirectory></Exec></Actions></Task>";
        }
        static string Sid { get { using (var i = WindowsIdentity.GetCurrent()) return i.User.Value; } }
        static void Tasks(Action<dynamic> work)
        {
            dynamic s = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true)); dynamic f = null; try { s.Connect(); f = s.GetFolder("\\"); work(f); }
            finally { if (f != null) Marshal.ReleaseComObject(f); Marshal.ReleaseComObject(s); }
        }
        // The task of this exe is there and on? Also the one that startup-task.ps1 makes on the maker's PC (named "Halo").
        static bool Has(dynamic folder, string name, string exe)
        {
            dynamic t = null; try { t = folder.GetTask(name); string x = t.Xml; return (bool)t.Enabled && x.IndexOf(SecurityElement.Escape(exe), StringComparison.OrdinalIgnoreCase) >= 0 && x.Contains("--logon"); }
            catch (Exception) { return false; } finally { if (t != null) Marshal.ReleaseComObject(t); }
        }
        // Switched off by the user in Windows' own list of startup apps (or in Halo's task manager, which uses the same list).
        public static bool Refused() { try { using (var k = Registry.CurrentUser.OpenSubKey(Approved)) { var b = k == null ? null : k.GetValue("Halo") as byte[]; return b != null && b.Length > 0 && (b[0] & 1) == 1; } } catch (Exception) { return false; } }
        // One way, not two: the task when Windows allows it, otherwise the Run list. Registering in both places, and again at every start, is what unwanted programs do, and Windows Security said so too.
        public static void Set(bool on)
        {
            if (App.Preview) return; if (on) { if (Refused()) try { using (var k = Registry.CurrentUser.OpenSubKey(Approved, true)) if (k != null) k.DeleteValue("Halo", false); } catch (Exception e) { Log.Write("start-up list: " + e.Message); } Register(Me); return; }
            using (var k = Registry.CurrentUser.CreateSubKey(Run)) k.DeleteValue("Halo", false); Aside(Remove);
        }
        public static void Register(string exe)
        {
            if (App.Preview) return; bool task = Aside(() => Make(exe)); using (var k = Registry.CurrentUser.CreateSubKey(Run)) if (task) k.DeleteValue("Halo", false); else k.SetValue("Halo", Command(exe));
        }
        static bool Aside(Action a)
        {
            Exception bad = null; bool done = false; var t = new System.Threading.Thread(delegate() { try { a(); done = true; } catch (Exception e) { bad = e; } }) { IsBackground = true }; t.SetApartmentState(System.Threading.ApartmentState.STA); t.Start(); t.Join(6000); if (bad != null) Log.Write("start-up task: " + bad.Message + " (Halo then starts with the other startup apps)"); return done;
        }
        static void Make(string exe)
        {
            string sid = Sid; Tasks(f =>
            {
                if (Has(f, "Halo", exe) || Has(f, TaskName(sid), exe)) return; object none = Type.Missing;
                dynamic t = f.RegisterTask(TaskName(sid), Xml(exe, sid), 6, none, none, 3, none); Marshal.ReleaseComObject(t); Log.Write("start-up task: made");   // 6 = make or replace, 3 = only while this user is signed in
            });
        }
        public static void Remove() { string sid = Sid; Tasks(f => { foreach (string n in new[] { TaskName(sid) }) { try { f.DeleteTask(n, 0); } catch (FileNotFoundException) { } } }); }
        // Only when Halo would not start at all any more, for example after its folder moved. Normally this looks and changes nothing.
        public static void Check()
        {
            if (App.Preview || !Config.Now.AutoStart || Refused()) return; System.Threading.Tasks.Task.Run(delegate
            {
                try { string exe = Me, run; Aside(() => Tasks(f => { string name = TaskName(Sid); if (Has(f, "Halo", exe) && !Has(f, name, exe)) try { f.DeleteTask(name, 0); Log.Write("start-up task: one of another Halo on this PC is gone"); } catch (FileNotFoundException) { } })); using (var k = Registry.CurrentUser.OpenSubKey(Run)) run = k == null ? null : k.GetValue("Halo") as string; if (run != null && run.IndexOf("\"" + exe + "\"", StringComparison.OrdinalIgnoreCase) >= 0) return; bool has = false; string sid = Sid; if (!Aside(() => Tasks(f => { has = Has(f, "Halo", exe) || Has(f, TaskName(sid), exe); }))) return; if (!has) Register(exe); string old = Path.Combine(Path.GetDirectoryName(exe), Path.GetFileName(exe) == Install.New ? Install.Old : Install.New); if (!File.Exists(old)) Aside(() => Tasks(f => { if (Has(f, "Halo", old)) { f.DeleteTask("Halo", 0); Log.Write("start-up task: the old name is gone"); } })); } catch (Exception e) { Log.Write("start-up task: " + e.Message); }
            });
        }
    }
}

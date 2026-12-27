using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows;
using HaloGlow;
using Microsoft.Win32;

namespace Halo
{
    // The Halo picture over the sign-in of Windows, on every PC: a copy of this very exe in Program Files that only an administrator can change, and one small service that starts it.
    // Nothing of Windows is patched, it is no credential provider, and it never sees the PIN: when it fails in whatever way, Windows' own sign-in is what you see.
    static class SignIn
    {
        const string Id = "HaloSignIn", Exe = "HaloSignIn.exe", Policy = @"SOFTWARE\Policies\Microsoft\Windows\System", Clear = "DisableAcrylicBackgroundOnLogon", Service = @"SYSTEM\CurrentControlSet\Services\HaloSignIn";
        internal static string Folder { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Halo Sign-in"); } }
        static string Copy { get { return Path.Combine(Folder, Exe); } } static string Before { get { return Path.Combine(Folder, "before.txt"); } }
        internal static string Command(string exe) { return "\"" + exe + "\" --signin-service"; }
        public static bool Installed { get { try { using (var k = Registry.LocalMachine.OpenSubKey(Service)) return k != null && File.Exists(Copy); } catch (Exception) { return false; } } }
        // An older Halo is there. It keeps working; the button in Settings brings the new one.
        public static bool Old { get { try { return Installed && FileVersion(Copy) != FileVersion(Me); } catch (Exception) { return false; } } }
        static string FileVersion(string f) { using (var r = new BinaryReader(new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))) { r.BaseStream.Position = 0x3C; int at = r.ReadInt32(); r.BaseStream.Position = at + 8; return r.ReadUInt32() + "/" + r.BaseStream.Length; } }   // the moment it was built, from its own header
        static string Me { get { return Assembly.GetExecutingAssembly().Location; } }

        // Main leads here for everything that begins with --signin-. This comes before Halo reads or loads anything of its own.
        [DllImport("kernel32.dll")] static extern bool SetDefaultDllDirectories(uint f);
        public static int Run(string[] a)
        {
            try { SetDefaultDllDirectories(0x800); } catch (EntryPointNotFoundException) { }   // Windows' own libraries only
            if (a[0] == "--signin-service") return HaloSignIn.HaloService.Run(); if (a[0] == "--signin-view") return a.Length == 2 ? HaloSignIn.Display.Main(a[1]) : 2;
            if (a[0] == "--signin-setup") return Helper(a); return 2;
        }

        // ---- asked for in Settings or in the setup. Shows the question of Windows. Not on the UI thread. Null when it worked, else what to say.
        public static string Ask(bool on)
        {
            if (App.Preview) return "Not in a preview"; try
            {
                string sid = WindowsIdentity.GetCurrent().User.Value; using (var p = Process.Start(new ProcessStartInfo(Me, "--signin-setup " + (on ? "on " + sid : "off")) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden }))
                {
                    if (p == null || !p.WaitForExit(90000)) return "It takes very long. Look again in a moment"; if (p.ExitCode == 0) { if (on) SignInFeed.Write(); return null; } return p.ExitCode == 5 ? "Windows did not give the rights for it" : "It did not work. Windows\u2019 own sign-in is still there";
                }
            }
            catch (Win32Exception e) { return e.NativeErrorCode == 1223 ? "You said no to the question of Windows" : e.Message; }
        }

        // ---- as administrator: exactly two things can be asked, and the only free part is the account that may write the weather, which has to be a real one.
        internal static bool GoodSid(string s) { try { var x = new SecurityIdentifier(s); return x.IsAccountSid() && x.Value == s; } catch (Exception) { return false; } }
        static int Helper(string[] a)
        {
            string log = ""; try
            {
                if (!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator)) return 5;
                if (a.Length == 3 && a[1] == "on" && GoodSid(a[2])) { On(new SecurityIdentifier(a[2])); return 0; } if (a.Length == 2 && a[1] == "off") { Off(); return 0; } return 2;
            }
            catch (Exception e) { log = e.Message; try { Log.Write("sign-in screen: " + e); } catch (Exception) { } if (a.Length > 1 && a[1] == "on") try { Off(); } catch (Exception) { } return 1; }   // half an installation is none
            finally { GC.KeepAlive(log); }
        }
        static readonly SecurityIdentifier Admins = new SecurityIdentifier("S-1-5-32-544"), Sys = new SecurityIdentifier("S-1-5-18"), Users = new SecurityIdentifier("S-1-5-32-545");
        static void Plain(string path) { if ((File.Exists(path) || Directory.Exists(path)) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new IOException(path + " points somewhere else"); }
        static void Protect(string path, bool folder, SecurityIdentifier writer)
        {
            InheritanceFlags down = folder ? InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit : InheritanceFlags.None; FileSystemSecurity s = folder ? (FileSystemSecurity)new DirectorySecurity() : new FileSecurity(); s.SetOwner(Admins); s.SetAccessRuleProtection(true, false);
            Action<SecurityIdentifier, FileSystemRights> give = (who, r) => s.AddAccessRule(new FileSystemAccessRule(who, r, down, PropagationFlags.None, AccessControlType.Allow)); give(Admins, FileSystemRights.FullControl); give(Sys, FileSystemRights.FullControl); give(Users, FileSystemRights.ReadAndExecute); if (writer != null) give(writer, FileSystemRights.Read | FileSystemRights.Write);
            if (folder) Directory.SetAccessControl(path, (DirectorySecurity)s); else File.SetAccessControl(path, (FileSecurity)s);
        }
        static int Quiet(string exe, string args) { using (var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, exe), args) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Environment.SystemDirectory })) return p.WaitForExit(30000) ? p.ExitCode : 1; }
        static bool There() { using (var k = Registry.LocalMachine.OpenSubKey(Service)) return k != null; }
        static void Halt()
        {
            if (!There()) return; Quiet("net.exe", "stop " + Id); for (int i = 0; i < 40; i++) { try { if (!File.Exists(Copy)) return; using (new FileStream(Copy, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) return; } catch (IOException) { Thread.Sleep(250); } }
        }
        static void On(SecurityIdentifier who)
        {
            string data = Feed.Folder, feed = Feed.FileName; Plain(Folder); Plain(data); Halt();
            Directory.CreateDirectory(Folder); Protect(Folder, true, null); Plain(Copy); using (var from = new FileStream(Me, FileMode.Open, FileAccess.Read, FileShare.Read)) using (var to = new FileStream(Copy, FileMode.Create, FileAccess.Write, FileShare.None)) from.CopyTo(to); Protect(Copy, false, null);
            string old = Path.Combine(Folder, "HaloSignInView.exe"); if (File.Exists(old)) File.Delete(old);   // from the time when it was two programs
            // Any account can make folders in ProgramData, so one that was already there is taken over and the file is made afresh.
            Directory.CreateDirectory(data); Plain(data); Protect(data, true, null); foreach (string f in Directory.GetFileSystemEntries(data)) Plain(f); if (File.Exists(feed)) File.Delete(feed);
            File.WriteAllText(feed, new Feed { Hours_ = true, Song_ = true, Battery = true, Hello = true }.Text(), new UTF8Encoding(false)); Protect(feed, false, who);   // this one file, not the folder: it cannot be swapped for a link

            string cmd = Command(Copy), quoted = cmd.Replace("\"", "\\\""); if (!There()) { if (Quiet("sc.exe", "create " + Id + " binPath= \"" + quoted + "\" start= auto DisplayName= \"Halo sign-in screen\"") != 0) throw new InvalidOperationException("the service was not made"); }
            else if (Quiet("sc.exe", "config " + Id + " binPath= \"" + quoted + "\" start= auto") != 0) throw new InvalidOperationException("the service was not changed");
            Quiet("sc.exe", "description " + Id + " \"Shows the Halo picture over the Windows sign-in until you press a key or click. Windows itself asks for your PIN.\"");
            if (Quiet("sc.exe", "privs " + Id + " SeTcbPrivilege/SeAssignPrimaryTokenPrivilege/SeIncreaseQuotaPrivilege/SeChangeNotifyPrivilege/SeCreateGlobalPrivilege/SeImpersonatePrivilege") != 0) throw new InvalidOperationException("the rights of the service could not be limited");
            using (var k = Registry.LocalMachine.OpenSubKey(Service)) if (k == null || (k.GetValue("ImagePath", "", RegistryValueOptions.DoNotExpandEnvironmentNames) as string ?? "") != cmd) throw new InvalidOperationException("unexpected service path");
            Sharp(true); Quiet("net.exe", "start " + Id);
        }
        static void Off()
        {
            Sharp(false); if (There()) { Halt(); Quiet("sc.exe", "delete " + Id); }
            foreach (string f in new[] { Copy, Path.Combine(Folder, "HaloSignInView.exe"), Path.Combine(Folder, "log.txt"), Path.Combine(Folder, "off.txt"), Before, Feed.FileName }) { string d = Path.GetDirectoryName(f); if (!Directory.Exists(d) || (File.GetAttributes(d) & FileAttributes.ReparsePoint) != 0) continue; if (File.Exists(f)) File.Delete(f); }   // only our own files
            foreach (string d in new[] { Folder, Feed.Folder }) if (Directory.Exists(d) && (File.GetAttributes(d) & FileAttributes.ReparsePoint) == 0 && Directory.GetFileSystemEntries(d).Length == 0) Directory.Delete(d);
        }
        // Windows' own policy "Show clear logon background": no blur behind the PIN box. What it was is kept and comes back.
        static void Sharp(bool on)
        {
            using (var k = Registry.LocalMachine.CreateSubKey(Policy))
            {
                if (on) { if (!File.Exists(Before)) { object v = k.GetValue(Clear); File.WriteAllText(Before, v == null ? "-" : v.ToString()); } k.SetValue(Clear, 1, RegistryValueKind.DWord); return; }
                if (!File.Exists(Before)) return; string was = File.ReadAllText(Before).Trim(); int n; if (was != "-" && int.TryParse(was, out n)) k.SetValue(Clear, n, RegistryValueKind.DWord); else k.DeleteValue(Clear, false); File.Delete(Before);
            }
        }
    }
}

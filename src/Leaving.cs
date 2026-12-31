using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Runtime.InteropServices; using System.Text; using System.Threading;
namespace Halo
{
    // Telling Windows to stop. Programs that hang are not waited for, so Windows' own "these apps are still open" page only comes when something really has work that is not saved.
    static class PowerOff
    {
        [DllImport("user32.dll", SetLastError = true)] static extern bool ExitWindowsEx(uint how, uint why); [DllImport("user32.dll")] static extern int GetSystemMetrics(int n);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool OpenProcessToken(IntPtr p, uint a, out IntPtr t); [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool LookupPrivilegeValue(string s, string n, out long id);
        [StructLayout(LayoutKind.Sequential, Pack = 4)] struct PRIV { public int Count; public long Id; public int Attr; } [DllImport("advapi32.dll", SetLastError = true)] static extern bool AdjustTokenPrivileges(IntPtr t, bool off, ref PRIV p, int n, IntPtr a, IntPtr b); [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        internal static uint Flags(string kind, bool force) { return (kind == "restart" ? 2u : kind == "signout" ? 0u : 8u) | (force ? 4u : 0x10u); }   // restart, sign out, power off; everything at once, or only what hangs
        public static bool Do(string kind, bool force)
        {
            if (App.Preview) return false; IntPtr t; if (OpenProcessToken(N.GetCurrentProcess(), 0x28, out t)) try { var p = new PRIV { Count = 1, Attr = 2 }; if (LookupPrivilegeValue(null, "SeShutdownPrivilege", out p.Id)) AdjustTokenPrivileges(t, false, ref p, 0, IntPtr.Zero, IntPtr.Zero); } finally { CloseHandle(t); }
            if (ExitWindowsEx(Flags(kind, force), 0x80000000)) return true; Log.Write("farewell: Windows said " + Marshal.GetLastWin32Error()); return false;
        }
        public static bool Closing { get { return GetSystemMetrics(0x2000) != 0; } }
    }

    // Which programs have told Windows that they are in the middle of something (a video that is being saved, a disc that is written)? Asked before the screen goes dark.
    sealed class Blockers : IDisposable
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool ShutdownBlockReasonQuery(IntPtr h, StringBuilder s, ref uint n);
        volatile string now = ""; volatile bool stop; public string Now { get { return now; } }   // "" = nothing is in the way
        public Blockers()
        {
            var t = new Thread(delegate() { while (!stop) { try { now = Look(); } catch (Exception) { now = ""; } Thread.Sleep(400); } }) { IsBackground = true }; t.Start();
        }
        static string Look()
        {
            string found = ""; uint me = (uint)Process.GetCurrentProcess().Id; N.EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                uint n = 512; var s = new StringBuilder(512); if (N.Pid(h) == me || !ShutdownBlockReasonQuery(h, s, ref n)) return true;
                string path, id, name = ""; try { N.Process(N.Pid(h), out path, out id); name = Path.GetFileNameWithoutExtension(path ?? ""); if (path != null && File.Exists(path)) { string d = FileVersionInfo.GetVersionInfo(path).FileDescription; if (!string.IsNullOrWhiteSpace(d)) name = d.Trim(); } } catch (Exception) { }
                found = Line(name, s.ToString()); return false;
            }, IntPtr.Zero); return found;
        }
        internal static string Line(string app, string why) { app = string.IsNullOrWhiteSpace(app) ? "An app" : app.Trim(); why = (why ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim(); string s = why == "" ? app + " is still busy" : app + ": " + why; return s.Length > 46 ? s.Substring(0, 45).TrimEnd() + "\u2026" : s; }
        public void Dispose() { stop = true; }
    }

    static class LeavingTest
    {
        public static void Checks(Dictionary<string, Action> all)
        {
            all["leave-check"] = delegate
            {
                var o = new StringBuilder(); int bad = 0; Action<string, bool> ok = (n, r) => { if (!r) bad++; o.AppendLine((r ? "ok    " : "FAIL  ") + n); };
                ok("shut down, polite", PowerOff.Flags("shutdown", false) == 0x18); ok("restart, polite", PowerOff.Flags("restart", false) == 0x12); ok("sign out", PowerOff.Flags("signout", false) == 0x10); ok("anyway", PowerOff.Flags("shutdown", true) == 0xC);
                ok("reason", Blockers.Line("Editor", "saving\r\nfilm") == "Editor: saving  film" && Blockers.Line("", "") == "An app is still busy" && Blockers.Line("A", new string('x', 90)).Length <= 46); ok("not closing now", !PowerOff.Closing);
                ok("media keys stay free", KeyGuard.Free(0xAD) && KeyGuard.Free(0xB3) && !KeyGuard.Free(0x5B) && !KeyGuard.Free(0x20)); ok("held until Halo listens", !Held.Enough(false, true, 5000) && !Held.Enough(true, true, 5000) && Held.Enough(true, false, 5000) && !Held.Enough(false, false, 5000) && Held.Enough(false, false, 41000) && Held.Enough(false, true, 90000)); ok("Windows\u2019 own Start is known", Slipped.Theirs("SearchHost") && Slipped.Theirs("StartMenuExperienceHost") && !Slipped.Theirs("Halo")); ok("Ctrl alone does not continue", KeyGuard.Alone(0xA2) && !KeyGuard.Alone(0x20));
                string x = Autostart.Xml(@"C:\A & B\Halo.exe", "S-1-5-21-1-2-3-1001"); var d = new System.Xml.XmlDocument(); d.LoadXml(x.Substring(x.IndexOf("<Task", StringComparison.Ordinal))); ok("start-up task is good XML", d.InnerText.Contains(@"C:\A & B\Halo.exe") && Autostart.TaskName("S-1-5-21-1-2-3-1001") == "Halo start 1001");
                using (var g = new KeyGuard()) ok("the keyboard can be held", g.On); o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); File.WriteAllText(Path.Combine(App.outDir, "leave-check.txt"), o.ToString());
            };
        }
    }
}
namespace Halo
{
    // While the PC goes off, Windows closes the goodbye screen a moment before its own appears, and the desktop used to flash up in between. So the desktop itself is out of sight then: behind the goodbye screen is only black.
    // Marked on the window, so whoever comes after (the watcher, the next start) can bring it back when Windows stays on after all.
    static class Shade
    {
        const string Mark = "HaloShade"; [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SetProp(IntPtr h, string s, IntPtr v); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetProp(IntPtr h, string s); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr RemoveProp(IntPtr h, string s);
        static List<IntPtr> All() { var l = new List<IntPtr>(); N.EnumWindows(delegate(IntPtr h, IntPtr x) { string c = N.Class(h); if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd") l.Add(h); return true; }, IntPtr.Zero); return l; }
        public static void Hide() { if (App.Preview) return; try { foreach (IntPtr h in All()) if (N.IsWindowVisible(h) && SetProp(h, Mark, new IntPtr(1))) N.ShowWindowAsync(h, 0); } catch (Exception e) { Log.Write("farewell, desktop: " + e.Message); } }
        public static void Back() { if (App.Preview) return; try { foreach (IntPtr h in All()) if (GetProp(h, Mark) != IntPtr.Zero) { RemoveProp(h, Mark); N.ShowWindowAsync(h, 8); } } catch (Exception e) { Log.Write("desktop back: " + e.Message); } }
    }
}

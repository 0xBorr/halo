using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Halo
{
    // Safe mode, but only for one start. The normal way of starting is never touched: Halo adds a second one beside it, outside the list, and tells Windows to use that once.
    // Whatever happens in safe mode, also when nobody can sign in: the next restart is a normal one again.
    static class BootWork
    {
        internal const string Mark = "Windows safe mode (Halo)"; const string One = @"\{[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}\}";
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int i); [DllImport("kernel32.dll")] static extern ulong GetTickCount64(); [DllImport("kernel32.dll")] static extern bool GetFirmwareType(out int t);
        static int Bcd(string args, out string said)
        {
            using (var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "bcdedit.exe"), args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })) { var read = p.StandardOutput.ReadToEndAsync(); if (!p.WaitForExit(20000)) { try { p.Kill(); } catch (InvalidOperationException) { } said = ""; return 1; } said = read.Result; return p.ExitCode; }
        }
        // The entries Halo made, out of what "bcdedit /enum all" says. The words differ per language, our own name does not.
        internal static List<string> Ours(string text) { var l = new List<string>(); foreach (string part in Regex.Split((text ?? "").Replace("\r", ""), @"\n\s*\n")) if (part.Contains(Mark)) { Match m = Regex.Match(part, One); if (m.Success) l.Add(m.Value); } return l; }
        internal static string First(string text) { Match m = Regex.Match(text ?? "", One); return m.Success ? m.Value : null; }
        static void Clean() { string s; if (Bcd("/enum all", out s) == 0) foreach (string id in Ours(s)) { string no; Bcd("/delete " + id, out no); } }
        // kind: minimal or network. Restarting is for the user.
        public static int Safe(string kind)
        {
            if (kind != "minimal" && kind != "network" || Mode() != 0) return ToolWork.Refused; Clean(); string s, id; int r = Bcd("/copy {current} /d \"" + Mark + "\"", out s); if (r != 0 || (id = First(s)) == null) return 1;
            r = Bcd("/set " + id + " safeboot " + kind, out s); if (r == 0) r = Bcd("/displayorder " + id + " /remove", out s); if (r == 0) r = Bcd("/bootsequence " + id, out s); if (r != 0) { Bcd("/delete " + id, out s); return 1; } return 0;
        }
        // Back to an ordinary start: takes away what Halo added, and also a safe mode that somebody set in another program.
        public static int Normal() { string s; Bcd("/deletevalue {bootmgr} bootsequence", out s); Clean(); Bcd("/deletevalue {current} safeboot", out s); Bcd("/deletevalue {default} safeboot", out s); return Bcd("/enum {current}", out s) == 0 && !Regex.IsMatch(s, @"(?im)^safeboot\s") ? 0 : 1; }

        public static int Mode() { return GetSystemMetrics(67); }   // 0 normal, 1 safe mode, 2 safe mode with network
        static string Flag { get { return Path.Combine(Config.Dir, "safe-start.txt"); } }
        // Waiting for the next start? Remembered until the PC has started again.
        public static string Waiting { get { try { string[] l = File.Exists(Flag) ? File.ReadAllLines(Flag) : null; if (l == null || l.Length < 2) return ""; DateTime at; return DateTime.TryParse(l[1], null, System.Globalization.DateTimeStyles.RoundtripKind, out at) && at > DateTime.UtcNow.AddMilliseconds(-(double)GetTickCount64()) ? l[0] : ""; } catch (IOException) { return ""; } } set { try { if (value == "") File.Delete(Flag); else File.WriteAllLines(Flag, new[] { value, DateTime.UtcNow.ToString("o") }); } catch (IOException e) { Log.Write("safe start: " + e.Message); } } }

        public static string Firmware() { int t; try { return GetFirmwareType(out t) ? t == 2 ? "UEFI" : t == 1 ? "BIOS (old way)" : "" : ""; } catch (EntryPointNotFoundException) { return ""; } }
        // Seconds the BIOS took at the last start. 0: unknown.
        public static double Post() { try { using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager\Power")) { object v = k == null ? null : k.GetValue("FwPOSTTime"); return v is int && (int)v > 0 && (int)v < 600000 ? (int)v / 1000.0 : 0; } } catch (System.Security.SecurityException) { return 0; } }
        public static DateTime Started() { return DateTime.Now.AddMilliseconds(-(double)GetTickCount64()); }
        public static bool Fast() { try { using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager\Power")) { object v = k == null ? null : k.GetValue("HiberbootEnabled"); return v is int && (int)v == 1; } } catch (System.Security.SecurityException) { return false; } }
        public static bool Encrypted()   // the drive of Windows; unknown counts as no
        {
            try { dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); object v = sh.NameSpace(Path.GetPathRoot(Environment.SystemDirectory)).Self.ExtendedProperty("System.Volume.BitLockerProtection"); return v is int && ((int)v == 1 || (int)v == 3 || (int)v == 5); } catch (Exception e) { Log.Write("encryption: " + e.Message); return false; }
        }
    }
}

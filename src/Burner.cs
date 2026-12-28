using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Linq; using System.Runtime.InteropServices; using System.Text; using System.Text.RegularExpressions; using System.Threading; using Microsoft.Win32;
namespace Halo
{
    // MSI Afterburner's window at sign-in. It opens for two reasons: its own setting StartMinimized is off, or something starts it a second time, and then the first one shows itself.
    // Both are put right by the administrator helper (the clean-up line "bg-burner"), because Afterburner lives in Program Files and runs as administrator.
    static class Burner
    {
        public const string Cell = "burner:min"; const string Name = "MSIAfterburner";
        // Wherever it was installed. The places that count are the ones an administrator wrote down.
        public static string Exe { get { return exe ?? (exe = Find()); } } static string exe;
        static string Find()
        {
            try
            {
                foreach (RegistryView v in new[] { RegistryView.Registry32, RegistryView.Registry64 }) using (var r = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, v)) using (var k = r.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall")) if (k != null) foreach (string n in k.GetSubKeyNames().Where(n => n.IndexOf("Afterburner", StringComparison.OrdinalIgnoreCase) >= 0)) using (var e = k.OpenSubKey(n)) if (e != null) foreach (string w in new[] { "InstallLocation", "UninstallString", "DisplayIcon" }) { string s = Folder(e.GetValue(w) as string); if (s != null && File.Exists(Path.Combine(s, Name + ".exe"))) return Path.Combine(s, Name + ".exe"); }
            }
            catch (Exception e) { Log.Write("Afterburner, looking: " + e.Message); } return TaskDeep.Burner ?? "";
        }
        internal static string Folder(string s)   // "C:\Tools\MSI Afterburner\uninstall.exe" /x -> C:\Tools\MSI Afterburner
        {
            s = (s ?? "").Trim(); if (s.StartsWith("\"")) { int i = s.IndexOf('"', 1); s = i > 0 ? s.Substring(1, i - 1) : s.Substring(1); } int e = s.IndexOf(".exe", StringComparison.OrdinalIgnoreCase); if (e > 0) { s = s.Substring(0, e); int b = s.LastIndexOf('\\'); s = b > 0 ? s.Substring(0, b) : ""; } s = s.TrimEnd('\\'); return Regex.IsMatch(s, @"^[A-Za-z]:\\") && s.IndexOfAny(Path.GetInvalidPathChars()) < 0 ? s : null;
        }
        static string Cfg { get { return Path.Combine(Path.GetDirectoryName(Exe), @"Profiles\MSIAfterburner.cfg"); } }

        // ---- its settings file
        internal static string Get(string text) { Match m = Regex.Match(text, @"(?m)^StartMinimized=([^\r\n]*)"); return m.Success ? "s:" + m.Groups[1].Value.Trim() : "none:0"; }
        internal static string Set(string text, string v)
        {
            bool gone = v.StartsWith("none"); string line = gone ? "" : "StartMinimized=" + v.Substring(2); if (Regex.IsMatch(text, "(?m)^StartMinimized=")) return Regex.Replace(text, gone ? @"(?m)^StartMinimized=[^\r\n]*\r?\n?" : @"(?m)^StartMinimized=[^\r\n]*", line); if (gone) return text;
            Match s = Regex.Match(text, @"(?m)^\[Settings\][^\r\n]*\r?\n"); return s.Success ? text.Insert(s.Index + s.Length, line + "\r\n") : "[Settings]\r\n" + line + "\r\n" + text;
        }
        public static string Read() { if (Exe == "") return null; try { return File.Exists(Cfg) ? Get(File.ReadAllText(Cfg, Encoding.Default)) : null; } catch (UnauthorizedAccessException) { return "?"; } }
        // In the helper only. Afterburner writes its file when it closes, so it has to be closed first; it starts again, small, because it steers the fan.
        public static void Write(string v)
        {
            if (v != "none:0" && v != "s:0" && v != "s:1") throw new ArgumentException(v); bool ran = false; foreach (Process p in Process.GetProcessesByName(Name)) using (p) { ran = true; p.Kill(); p.WaitForExit(5000); }
            try { File.WriteAllText(Cfg, Set(File.ReadAllText(Cfg, Encoding.Default), v), Encoding.Default); } finally { if (ran) using (Process.Start(new ProcessStartInfo(Exe, "/s") { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(Exe) })) { } }
        }

        // ---- what starts it: planned tasks and the Run list. One stays, the others rest.
        internal class Start { public string At; public bool Task, Own; }
        internal static List<SlimCell> Rest(List<Start> l) { Start keep = l.FirstOrDefault(s => s.Task && s.Own) ?? l.FirstOrDefault(s => s.Task) ?? l.FirstOrDefault(); return l.Where(s => s != keep).Select(s => new SlimCell(s.At, s.Task ? "0" : "none:0")).ToList(); }
        static List<Start> Starts()
        {
            var l = new List<Start>(); try
            {
                dynamic s = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")); s.Connect(); foreach (dynamic t in s.GetFolder("\\").GetTasks(1)) try { if (!(bool)t.Enabled) continue; foreach (dynamic a in t.Definition.Actions) if ((int)a.Type == 0 && ((string)a.Path ?? "").Trim('"').EndsWith(Name + ".exe", StringComparison.OrdinalIgnoreCase)) { l.Add(new Start { At = "task:" + (string)t.Path, Task = true, Own = (string)t.Name == Name }); break; } } catch (Exception) { }
            }
            catch (Exception e) { Log.Write("Afterburner, tasks: " + e.Message); }
            const string run = @"Software\Microsoft\Windows\CurrentVersion\Run"; try { using (var k = Registry.CurrentUser.OpenSubKey(run)) if (k != null) foreach (string n in k.GetValueNames()) if ((k.GetValue(n) as string ?? "").IndexOf(Name + ".exe", StringComparison.OrdinalIgnoreCase) >= 0) l.Add(new Start { At = "HKCU\\" + run + "|" + n }); } catch (Exception e) { Log.Write("Afterburner, run: " + e.Message); }
            return l;
        }
        public static SlimCell[] Cells() { if (App.Preview || Exe == "") return new SlimCell[0]; return new[] { new SlimCell(Cell, "s:1") }.Concat(Rest(Starts())).ToArray(); }

        // ---- the last net: just after sign-in its window still showed. It is put beside the clock once; after that it is yours.
        [DllImport("kernel32.dll")] static extern ulong GetTickCount64(); [DllImport("user32.dll", SetLastError = true)] static extern bool PostMessageW(IntPtr h, uint m, IntPtr w, IntPtr l);
        public static void Watch()
        {
            if (App.Preview || Exe == "") return; double since; bool locked; if (!Welcome.Session(out since, out locked) || since > 240) return;
            var t = new Thread(delegate ()
            {
                try
                {
                    for (int i = 0; i < 60; i++)
                    {
                        Thread.Sleep(2000); IntPtr hit = IntPtr.Zero; N.EnumWindows((h, l) => { if (N.IsWindowVisible(h) && !N.IsIconic(h) && Is(h)) { hit = h; return false; } return true; }, IntPtr.Zero); if (hit == IntPtr.Zero) continue;
                        bool ok = PostMessageW(hit, 0x112, new IntPtr(0xF020), IntPtr.Zero); int e = Marshal.GetLastWin32Error(); Log.Write("Afterburner opened its window: " + (ok ? "asked to go to the background" : "it runs as administrator, so Halo may not close it (" + e + "). The clean-up line \u201CMSI Afterburner\u2019s window\u201D solves it")); return;
                    }
                }
                catch (Exception e) { Log.Write("Afterburner: " + e.Message); }
            }) { IsBackground = true, Name = "Afterburner" }; t.Start();
        }
        static readonly Dictionary<uint, bool> known = new Dictionary<uint, bool>();
        // Minimised it only steers the fans: then it does not belong in the dock or in Alt+Tab. Its icon beside the clock brings it back.
        public static bool Resting(IntPtr h)
        {
            if (!N.IsIconic(h)) return false; uint p = N.Pid(h); bool mine; lock (known) { if (!known.TryGetValue(p, out mine)) { if (known.Count > 400) known.Clear(); string path, id; N.Process(p, out path, out id); known[p] = mine = path != null && path.EndsWith("\\" + Name + ".exe", StringComparison.OrdinalIgnoreCase) || N.Text(h).StartsWith("MSI Afterburner", StringComparison.OrdinalIgnoreCase); } } return mine;
        }
        static bool Is(IntPtr h) { string path, id; N.Process(N.Pid(h), out path, out id); return path != null && path.EndsWith("\\" + Name + ".exe", StringComparison.OrdinalIgnoreCase) && N.Rect(h).W > 120 && N.Rect(h).H > 80; }
    }

    // The power settings of Windows from before Halo touched them, so that uninstalling can put them back.
    static class PowerKeep
    {
        [DllImport("powrprof.dll")] static extern uint PowerReadACValueIndex(IntPtr r, ref Guid s, ref Guid a, ref Guid b, out uint v); [DllImport("powrprof.dll")] static extern uint PowerWriteACValueIndex(IntPtr r, ref Guid s, ref Guid a, ref Guid b, uint v);
        static readonly Guid Cpu = new Guid("54533251-82be-4824-96c1-47b60b740d00"), Pci = new Guid("501a4d13-42af-4429-9fd1-a8218c268e20"), Sleep = new Guid("238c9fa8-0aad-41ed-83f4-97be242c8f20");
        static readonly Guid[][] what = { new[] { Cpu, new Guid("bc5038f7-23e0-4960-96da-33abaf5935ec") }, new[] { Cpu, new Guid("94d3a615-a899-4ac5-ae2b-e4d8f634367f") }, new[] { Cpu, new Guid("893dee8e-2bef-41e0-89c6-b55d0929964c") }, new[] { Cpu, new Guid("0cc5b647-c1df-4637-891a-dec35c318583") }, new[] { Pci, new Guid("ee12f906-d277-404b-b6da-e5fa1a576df5") }, new[] { Cpu, new Guid("36687f9e-e3a5-4dbf-b1dc-15eb381c6863") },
            new[] { new Guid("7516b95f-f776-4464-8c53-06167f40cc99"), new Guid("3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e") }, new[] { Sleep, new Guid("29f6c1db-86da-48c5-9fdb-f2b67b1f44da") }, new[] { Sleep, new Guid("9d7815a6-7ee4-497e-8888-515a05f02364") }, new[] { new Guid("0012ee47-9041-4b5d-9b77-535fba8b1442"), new Guid("6738e2c4-e8a5-4a42-b16a-e040e769756e") } };
        static string FileName { get { return Path.Combine(Config.Dir, "power-before.txt"); } }
        public static bool CardChanged { get { return File.Exists(Path.Combine(Config.Dir, "fan-curve-before.txt")); } }
        // At the very first start. The plan that was in use, the power mode, and the numbers of the Balanced plan that Halo's modes may change.
        public static void Once()
        {
            if (App.Preview || File.Exists(FileName)) return; try
            {
                Guid even = SetPages.Even, pace = Guid.Empty; string mode = "-"; try { pace = SetSystem.Now.Pace(); mode = pace.ToString(); } catch (Exception) { }
                var l = new List<string> { SetSystem.Now.Plan().ToString(), mode }; foreach (Guid[] k in what) { Guid a = k[0], b = k[1]; uint v; l.Add(PowerReadACValueIndex(IntPtr.Zero, ref even, ref a, ref b, out v) == 0 ? v.ToString(System.Globalization.CultureInfo.InvariantCulture) : "-"); }
                string old = Path.Combine(Config.Dir, "balanced-before.txt"); if (File.Exists(old)) { string[] was = File.ReadAllLines(old); uint n; for (int i = 0; i < 4 && i < was.Length; i++) if (uint.TryParse(was[i], out n)) l[4 + i] = was[i]; }   // Halo's Performance mode is on right now
                File.WriteAllLines(FileName, l.ToArray());
            }
            catch (Exception e) { Log.Write("power, before: " + e.Message); }
        }
        public static void Back()
        {
            if (App.Preview || !File.Exists(FileName)) return; string[] l = File.ReadAllLines(FileName); Guid even = SetPages.Even, g; uint v; for (int i = 0; i < what.Length && i + 2 < l.Length; i++) if (uint.TryParse(l[i + 2], out v)) { Guid a = what[i][0], b = what[i][1]; uint now; if (PowerReadACValueIndex(IntPtr.Zero, ref even, ref a, ref b, out now) == 0 && now != v) PowerWriteACValueIndex(IntPtr.Zero, ref even, ref a, ref b, v); }
            if (l.Length > 1 && Guid.TryParse(l[1], out g)) try { SetSystem.Now.SetPace(g); } catch (Exception e) { Log.Write("power mode, back: " + e.Message); }
            if (l.Length > 0 && Guid.TryParse(l[0], out g) && g != Guid.Empty) SetSystem.Now.SetPlan(g); File.Delete(FileName); File.Delete(Path.Combine(Config.Dir, "balanced-before.txt"));
        }
    }
}

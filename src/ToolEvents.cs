using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Halo
{
    // Everything that says the same is one line: how often, and when for the last time.
    class EventGroup { public string Log = "", Source = "", Text = "", Plain = ""; public int Id, Level, Count; public DateTime Last, First; public List<DateTime> Times = new List<DateTime>(); public List<string> Words = new List<string>(); internal EventRecord Newest; }

    static class EventBook
    {
        public const int Most = 4000;
        // level: 0 only errors, 1 also warnings, 2 everything. Newest of each kind first; critical ones and errors above the rest.
        public static List<EventGroup> Read(string log, int level, int days)
        {
            string lv = level == 0 ? "(Level=1 or Level=2)" : level == 1 ? "(Level=1 or Level=2 or Level=3)" : "(Level=0 or Level=1 or Level=2 or Level=3 or Level=4)"; var by = new Dictionary<string, EventGroup>(); int n = 0;
            string q = "*[System[" + lv + " and TimeCreated[timediff(@SystemTime) <= " + (days * 86400000L).ToString(CultureInfo.InvariantCulture) + "]]]"; using (var r = new EventLogReader(new EventLogQuery(log, PathType.LogName, q) { ReverseDirection = true }))
            {
                EventRecord e; while (n < Most && (e = r.ReadEvent()) != null)
                {
                    n++; int lvl = e.Level ?? 4; if (lvl == 0) lvl = 4; string src = e.ProviderName ?? ""; List<string> words = Words(e); string k = src + "|" + e.Id + "|" + lvl + "|" + Same(src, e.Id, words); DateTime t = e.TimeCreated ?? DateTime.MinValue; EventGroup g; if (by.TryGetValue(k, out g)) { g.Count++; g.First = t; if (g.Times.Count < 12) g.Times.Add(t); e.Dispose(); continue; }
                    by[k] = g = new EventGroup { Log = log, Source = src, Id = e.Id, Level = lvl, Count = 1, Last = t, First = t, Words = words, Newest = e }; g.Times.Add(t);
                }
            }
            var l = by.Values.OrderBy(g => g.Level).ThenByDescending(g => g.Last).ToList(); foreach (EventGroup g in l) { g.Plain = EventText.Plain(g.Source, g.Id, g.Words); try { g.Text = Clean(g.Newest.FormatDescription()); } catch (Exception x) { if (x is OutOfMemoryException) throw; } g.Newest.Dispose(); g.Newest = null; if (g.Text == "") g.Text = string.Join("\n", g.Words.Where(w => w.Length < 300).Take(8)); if (g.Text == "") g.Text = "Windows has no text for this one."; } return l;
        }
        static List<string> Words(EventRecord e) { try { return e.Properties.Select(p => p.Value is byte[] ? "" : Convert.ToString(p.Value, CultureInfo.CurrentCulture) ?? "").ToList(); } catch (EventLogException) { return new List<string>(); } }
        // Crashes are told apart by program, trouble with services by service; the rest by its number only.
        internal static string Same(string source, int id, List<string> w) { return w.Count == 0 ? "" : source == "Application Error" || source == "Application Hang" || source == "Service Control Manager" || source == ".NET Runtime" ? w[0].ToLowerInvariant() : ""; }
        static string Clean(string s) { return Regex.Replace((s ?? "").Replace("\u200E", "").Replace("\u200F", ""), @"(\r?\n\s*){3,}", "\n\n").Trim(); }
        public static string Open(Exception e) { return e is EventLogNotFoundException ? "This PC does not keep this log." : e is UnauthorizedAccessException ? "Reading this log needs an administrator." : "Windows did not open this log: " + e.Message; }
    }

    static class EventText
    {
        public static string Level(int l) { return l == 1 ? "Critical" : l == 2 ? "Error" : l == 3 ? "Warning" : "Information"; }
        public static string Source(string s) { return Regex.Replace((s ?? "").Replace("Microsoft-Windows-", ""), @"[-_]", " ").Trim(); }
        static string W(List<string> w, int i) { return i < w.Count ? w[i].Trim() : ""; }
        // What it means, for what people meet most. "" when Halo does not know it.
        public static string Plain(string source, int id, List<string> w)
        {
            string s = (source ?? "").Replace("Microsoft-Windows-", ""); Func<string, string> or = x => x == "" ? "A program" : x;
            if (s == "Kernel-Power" && id == 41) return "This PC stopped without shutting down: the power went, it froze, or it was held off."; if (s == "EventLog" && id == 6008) return "The last time, this PC was not shut down properly."; if (s == "WER-SystemErrorReporting" && id == 1001) return "Windows stopped with a blue screen and started again."; if (s == "WHEA-Logger") return id == 17 ? "The hardware corrected a small fault by itself. Now and then is fine; many of them point at a device or slot." : id == 19 || id == 47 ? "The processor or the memory corrected a fault. If it comes back, look at overclocking and temperature." : "The hardware reported a fault. Look at temperature, power and memory.";
            if (s == "Application Error" && id == 1000) return or(W(w, 0)) + " stopped working" + (W(w, 3) != "" && !W(w, 3).Equals(W(w, 0), StringComparison.OrdinalIgnoreCase) ? ", in its part " + W(w, 3) : "") + "."; if (s == "Application Hang" && id == 1002) return or(W(w, 0)) + " no longer answered and was closed."; if (s == ".NET Runtime" && id == 1026) return "A program stopped because of a fault it did not catch.";
            if (s == "Service Control Manager") { string n = W(w, 0); if (n == "") n = "A service"; if (id == 7000 || id == 7009 || id == 7011) return (id == 7000 ? n + " did not start." : "A service took too long to answer."); if (id == 7001) return n + " did not start, because something it needs did not."; if (id == 7023 || id == 7024) return n + " stopped with a fault."; if (id == 7031 || id == 7034) return n + " stopped unexpectedly" + (id == 7031 ? "; Windows starts it again." : "."); if (id == 7022) return n + " was very slow to start."; if (id == 7026) return "One or more drivers were not loaded at the start."; if (id == 7030) return n + " is set up in a way Windows no longer allows. It still works."; }
            if ((s == "disk" || s == "Disk") && (id == 7 || id == 51 || id == 11 || id == 153)) return id == 7 ? "A drive has a bad spot. Make a copy of what you want to keep." : "A drive answered badly or late. Look at its cable and its health."; if (s == "Ntfs" && (id == 55 || id == 98 || id == 137)) return id == 98 ? "Windows looked at the file system of a drive." : "The file system of a drive is damaged. Let Windows check that drive."; if ((s == "storahci" || s == "stornvme") && id == 129) return "A drive did not answer in time and was started again."; if (s == "volmgr" && (id == 161 || id == 46)) return "Windows could not write down why it stopped.";
            if (s == "Display" && id == 4101) return "The graphics driver stopped answering and recovered."; if (s == "DistributedCOM" && (id == 10016 || id == 10010 || id == 10005)) return id == 10016 ? "Harmless. Windows asks itself for permission it does not need." : "A part of Windows took too long to start. Usually harmless."; if (s == "DNS Client Events" && id == 1014) return "A name on the internet was not found in time. Your connection was slow or away."; if (s == "WindowsUpdateClient" && id == 20) return "An update was not installed. Windows tries again."; if (s == "Kernel-PnP" && (id == 219 || id == 411)) return "A driver of a device was not loaded."; if (s == "ESENT") return "A small database of Windows had a hiccup. Usually it repairs itself."; if (s == "Time-Service") return "The clock could not be set by the internet."; if (s == "Kernel-General" && id == 5) return "A damaged part of the registry was repaired."; if (s == "Security-SPP") return "About the licence of Windows. Usually harmless."; if (s == "User Profiles Service") return "Something did not go right while an account signed in or out."; if (s == "TPM-WMI") return "About the security chip and Secure Boot."; if (s == "Perflib" || s == "PerfNet" || s == "WMI") return "About counting how busy the PC is. Harmless."; if (s == "BTHUSB") return "The Bluetooth adapter had trouble."; if (s == "Netwtw10" || s == "Netwtw08" || s == "Netwtw14") return "The Wi-Fi adapter reported something."; if (s == "MsiInstaller") return "About installing or removing a program."; if (s == "Windows Error Reporting") return "Windows wrote down a fault of a program."; if (s == "VSS") return "About the copies that restore points use."; return "";
        }
        public static string When(DateTime t, DateTime now) { return t == DateTime.MinValue ? "" : t.Date == now.Date ? "Today " + t.ToString("t") : t.Date == now.Date.AddDays(-1) ? "Yesterday " + t.ToString("t") : t.ToString("g"); }
    }
}

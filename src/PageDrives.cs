using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32.SafeHandles;

namespace Halo
{
    // How healthy one SSD or hard disk is, from what the drive itself says. -1: it does not say.
    class DriveState
    {
        public int No, Health = -1, Temp = -1; public long Size, Hours = -1, Bad = -1; public double Written = -1; public string Name = "", Kind = "", Letters = "", From = ""; public bool Guess, Failing, Spins, Asked;   // Guess: a hard disk has no official number; Asked: an administrator has looked too
        public string Say { get { return Failing ? "Replace it soon" : Health < 0 ? "Not available" : (Guess ? "About " : "") + Health + "%"; } }
        public bool Poor { get { return Failing || Health >= 0 && Health < 20 || Guess && Health >= 0 && Health < 60; } }
        // What stands under the name.
        public string About { get { var l = new List<string>(); if (Kind != "") l.Add(Kind); if (Size > 0) l.Add(TaskDrive.Big(Size)); if (Letters != "") l.Add(Letters); if (Temp >= 0) l.Add(Temp + " \u00B0C"); if (Hours >= 0) l.Add(Hours.ToString("N0", CultureInfo.InvariantCulture) + (Hours == 1 ? " hour used" : " hours used")); if (Written > 0) l.Add(TaskDrive.Big(Written) + " written"); return string.Join(", ", l); } }
    }

    // Reads the health of every drive. NVMe drives tell it to anybody; a SATA drive often only to an administrator, and most USB boxes to nobody.
    static class DriveHealth
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeFileHandle CreateFile(string n, uint access, uint share, IntPtr sec, uint how, uint flags, IntPtr t);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool DeviceIoControl(SafeFileHandle h, uint code, byte[] i, int il, byte[] o, int ol, out int got, IntPtr ov);
        public static Func<List<DriveState>> Read = Real; public static List<DriveState> Last;

        // ---- SMART: 30 entries of 12 bytes behind a version number. id, flags (2), value now, worst value, six raw bytes, one spare
        public class Attr { public int Id, Now, Worst; public long Raw; }
        internal static List<Attr> Attrs(byte[] b, int at)
        {
            var l = new List<Attr>(); if (b == null || b.Length < at + 362) return l; for (int i = 0; i < 30; i++) { int k = at + 2 + i * 12; if (b[k] == 0) continue; long raw = 0; for (int n = 5; n >= 0; n--) raw = raw << 8 | b[k + 5 + n]; l.Add(new Attr { Id = b[k], Now = b[k + 3], Worst = b[k + 4], Raw = raw }); } return l;
        }
        static readonly int[] life = { 231, 202, 233, 177, 169, 173 };   // names differ per maker, but all of these count down from 100
        internal static void Fill(DriveState d, List<Attr> l)
        {
            if (l.Count == 0) return; Func<int, Attr> of = id => l.Find(a => a.Id == id); Func<int, long> raw = id => { Attr a = of(id); return a == null ? 0 : a.Raw & 0xFFFFFFFF; }; Attr h = of(9), t = of(194) ?? of(190);
            if (h != null) { long n = h.Raw & 0xFFFFFFFF; if (n < 200000) d.Hours = n; } if (t != null) { int c = (int)(t.Raw & 0xFF); if (c > 0 && c < 100) d.Temp = c; }
            long bad = raw(5) + raw(197) + raw(198); d.Bad = bad; if (!d.Spins) { foreach (int id in life) { Attr a = of(id); if (a != null && a.Now >= 1 && a.Now <= 100) { d.Health = a.Now; d.From = "Its own wear counter"; return; } } if (of(5) == null) return; }
            if (of(5) == null && of(197) == null) return; d.Health = Sectors(raw(5), raw(197), raw(198)); d.Guess = true; d.From = bad == 0 ? "No bad spots found" : bad == 1 ? "1 bad spot" : bad + " bad spots";
        }
        // A hard disk has no official percentage. Spots that were replaced weigh lightly, spots that cannot be read weigh heavily.
        internal static int Sectors(long moved, long waiting, long lost) { double p = 100 - (moved <= 0 ? 0 : 5 + 10 * Math.Log10(moved + 1)) - (waiting <= 0 ? 0 : 15 + 12 * Math.Log10(waiting + 1)) - (lost <= 0 ? 0 : 15 + 12 * Math.Log10(lost + 1)); return (int)Math.Max(5, Math.Min(100, Math.Round(p))); }
        internal static int Left(int worn) { return worn < 0 ? -1 : Math.Max(0, 100 - worn); }   // a drive may go past 100% of what its maker promised

        static SafeFileHandle Open(int no, bool full) { return CreateFile("\\\\.\\PhysicalDrive" + no, full ? 0xC0000000u : 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero); }
        // Windows' own watch over failing drives. Needs no rights, and for most SATA drives the whole SMART table comes along.
        static byte[] Predict(int no, out bool failing)
        {
            failing = false; using (SafeFileHandle h = Open(no, false)) { if (h.IsInvalid) return null; var o = new byte[516]; int got; if (!DeviceIoControl(h, 0x2D1100, null, 0, o, o.Length, out got, IntPtr.Zero) || got < 4) return null; failing = BitConverter.ToInt32(o, 0) != 0; return got >= 366 ? o : null; }
        }
        // The same table straight from the drive: SMART READ DATA, which changes nothing. Administrators only.
        static byte[] Smart(int no)
        {
            using (SafeFileHandle h = Open(no, true)) { if (h.IsInvalid) return null; var i = new byte[33]; BitConverter.GetBytes(512).CopyTo(i, 0); i[4] = 0xD0; i[5] = 1; i[6] = 1; i[7] = 0x4F; i[8] = 0xC2; i[9] = 0xA0; i[10] = 0xB0; i[12] = (byte)no; var o = new byte[16 + 512]; int got; if (!DeviceIoControl(h, 0x7C088, i, 32, o, o.Length, out got, IntPtr.Zero) || got < 16 + 362) return null; return o.Skip(16).ToArray(); }
        }
        internal static string Letters(int no)
        {
            var l = new List<string>(); foreach (DriveInfo d in DriveInfo.GetDrives()) try
                {
                    if (d.DriveType != DriveType.Fixed && d.DriveType != DriveType.Removable) continue; string n = d.Name.TrimEnd('\\'); using (SafeFileHandle h = CreateFile("\\\\.\\" + n, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero)) { if (h.IsInvalid) continue; var o = new byte[12]; int got; if (DeviceIoControl(h, 0x2D1080, null, 0, o, 12, out got, IntPtr.Zero) && got >= 12 && BitConverter.ToInt32(o, 0) == 7 && BitConverter.ToInt32(o, 4) == no) l.Add(n); }
                }
                catch (Exception) { }
            return string.Join(" ", l);
        }
        static bool? Turns(int no) { using (SafeFileHandle h = Open(no, false)) { if (h.IsInvalid) return null; var q = new byte[12]; q[0] = 7; var o = new byte[12]; int got; return DeviceIoControl(h, 0x2D1400, q, 12, o, 12, out got, IntPtr.Zero) && got >= 9 ? o[8] != 0 : (bool?)null; } }   // does it have to seek? then it spins
        static DriveState Of(TaskDrive t)
        {
            var d = new DriveState { No = t.No, Name = t.Name == "" ? "Drive " + (t.No + 1) : t.Name, Size = t.Size, Temp = t.Temp, Hours = t.Hours, Written = t.Written, Letters = Letters(t.No) }; bool nvme = t.Bus == "NVMe SSD", outside = t.Bus == "USB" || t.Bus == "SD card"; bool? turns = nvme || outside ? (bool?)false : Turns(t.No); d.Spins = turns == true;
            d.Kind = nvme ? "NVMe SSD" : outside ? t.Bus : turns == true ? "Hard disk" : turns == false ? "SSD" : t.Bus; if (t.Worn >= 0) { d.Health = Left(t.Worn); d.From = "Its own wear counter"; }
            if (!outside) try { bool bad; byte[] b = Predict(t.No, out bad); d.Failing = bad; if (d.Health < 0 && b != null) Fill(d, Attrs(b, 4)); } catch (Exception e) { Log.Write("drive " + t.No + ": " + e.Message); }
            if (d.Health < 0) d.From = outside ? "Its USB connection does not pass this on" : nvme ? "The drive did not answer" : "Windows shows this only to an administrator"; return d;
        }
        static List<DriveState> Real()
        {
            var l = TaskDrive.Find().Where(t => t.Size > 0).Select(Of).ToList(); foreach (Wmi.Row r in l.Count == 0 ? new List<Wmi.Row>() : Wmi.Try("root\\Microsoft\\Windows\\Storage", "SELECT DeviceId, MediaType, HealthStatus FROM MSFT_PhysicalDisk", 6000))   // Windows' own verdict: 1 warning, 2 unhealthy
            { DriveState d = l.Find(x => x.No.ToString() == r.Text("DeviceId")); if (d == null) continue; if (r.Num("HealthStatus") == 2) d.Failing = true; if (d.Kind == "SATA" || d.Kind == "RAID" || d.Kind == "Drive") { long m = r.Num("MediaType"); if (m == 3) { d.Kind = "Hard disk"; d.Spins = true; } else if (m == 4) d.Kind = "SSD"; } }
            if (Last != null) foreach (DriveState d in l) { DriveState was = Last.Find(x => x.No == d.No && x.Name == d.Name && x.Asked); if (was != null && d.Health < 0) { d.Health = was.Health; d.Guess = was.Guess; d.From = was.From; d.Hours = was.Hours; d.Asked = true; if (d.Temp < 0) d.Temp = was.Temp; } } return Last = l;
        }

        // ---- the helper with administrator rights: only reads
        internal static Dictionary<string, object> AdminLook()
        {
            var rows = new List<Dictionary<string, object>>(); var counters = new Dictionary<string, Wmi.Row>();
            try { Wmi.Within(() => { dynamic w = Wmi.Open("root\\Microsoft\\Windows\\Storage"); foreach (dynamic disk in w.ExecQuery("SELECT * FROM MSFT_PhysicalDisk")) { string id = Convert.ToString((object)disk.DeviceId); foreach (object c in disk.Associators_("MSFT_PhysicalDiskToStorageReliabilityCounter")) counters[id] = Wmi.Of(c); } return 0; }, 20000); } catch (Exception e) { Log.Write("drive counters: " + e.Message); }
            foreach (TaskDrive t in TaskDrive.Find().Where(x => x.Size > 0))
            {
                DriveState d = Of(t); if (d.Health < 0 && !(t.Bus == "NVMe SSD")) try { Fill(d, Attrs(Smart(t.No), 0)); } catch (Exception e) { Log.Write("smart " + t.No + ": " + e.Message); }
                Wmi.Row c; if (counters.TryGetValue(t.No.ToString(), out c)) { long worn = c.Num("Wear"), hot = c.Num("Temperature"), hours = c.Num("PowerOnHours"); if (d.Health < 0 && !d.Spins && worn > 0 && worn <= 100) { d.Health = Left((int)worn); d.From = "Its own wear counter"; } if (d.Temp < 0 && hot > 0 && hot < 100) d.Temp = (int)hot; if (d.Hours < 0 && hours > 0) d.Hours = hours; }
                rows.Add(new Dictionary<string, object> { { "no", d.No.ToString() }, { "health", d.Health.ToString() }, { "temp", d.Temp.ToString() }, { "hours", d.Hours.ToString() }, { "guess", d.Guess }, { "from", d.Health < 0 ? "The drive does not tell how worn it is" : d.From }, { "failing", d.Failing } });
            }
            return new Dictionary<string, object> { { "drives", rows } };
        }
        internal static void Join(List<DriveState> l, List<Dictionary<string, object>> rows)
        {
            Func<Dictionary<string, object>, string, long> num = (r, n) => { long v; return long.TryParse(PageAdmin.Text(r, n), out v) ? v : -1; };
            foreach (var r in rows) { DriveState d = l.Find(x => x.No == num(r, "no")); if (d == null) continue; d.Asked = true; if (d.Health < 0) { d.Health = (int)num(r, "health"); d.Guess = PageAdmin.Yes(r, "guess"); d.From = PageAdmin.Text(r, "from"); } if (d.Temp < 0) d.Temp = (int)num(r, "temp"); if (d.Hours < 0) d.Hours = num(r, "hours"); d.Failing |= PageAdmin.Yes(r, "failing"); }
        }
    }

    static partial class SetPages
    {
        // The health of every drive, under "Storage" on the page of this PC.
        public static void DriveCard(SetPage p)
        {
            var card = p.Card(); p.Wait(card, 2); Action<List<DriveState>> show = null; show = l =>
            {
                var rows = new List<UIElement> { new SetLine("\uEDA2", "Drive health", l.Any(d => d.Poor) ? "Copy what you want to keep to another place" : "What each drive says about itself. Keep a copy of what matters anyway", l.Any(d => d.Health < 0 && !d.Asked && d.Kind != "USB" && d.Kind != "SD card") ? SetTap.Button("Ask as administrator", () => { AdminReply r = null; Work(p, () => r = PageAdmin.Ask("drives", null, 60000), () => { if (r == null || !r.Ok) { if (r != null && !r.Cancelled) Says(p, "That did not work", r.Say); return; } DriveHealth.Join(l, r.Rows("drives")); show(l); }); }, 0) : null) };
                foreach (DriveState d in l) { var t = Ui.T(d.Health < 0 && !d.Failing ? "Not available" : d.Failing || d.Guess ? d.Say : d.Say + " healthy", 13, d.Poor ? SetPaint.Danger : d.Health < 0 ? Ui.Dim : SetPaint.Good, true); rows.Add(new SetLine(null, d.Name, d.About + (d.From == "" ? "" : "\n" + d.From + (d.Guess ? d.Spins ? ". A hard disk has no official percentage, so this is an estimate" : ". This drive gives no percentage, so this is an estimate" : "")), t)); if (d.Health >= 0) rows.Add(new Border { Child = new PageBar(d.Health / 100.0, d.Poor), Padding = new Thickness(16, 0, 16, 14), Tag = "joined" }); }
                if (l.Count == 0) rows.Add(new SetLine(null, "Windows did not name any drive", null, null)); Put(p, card, rows);
            };
            if (DriveHealth.Last != null) show(DriveHealth.Last); Get(p, card, "Drive health", DriveHealth.Read, show);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using Windows.Devices.Power;

namespace Halo
{
    class BatteryNow { public string Name = "", Maker = "", Kind = ""; public int Design = -1, Full = -1, Left = -1, Rate, Cycles = -1; public int Health { get { return Design > 0 && Full > 0 ? (int)Math.Min(100, Math.Round(100.0 * Full / Design)) : -1; } } }   // in mWh and mW
    class BatteryPast { public DateTime From, To; public int Full = -1, Design = -1; public double Hours = -1; }
    class BatteryBook { public List<BatteryNow> All = new List<BatteryNow>(); public List<BatteryPast> Past = new List<BatteryPast>(); public double NowHours = -1, NewHours = -1; }   // how long a charge lasts, and how long it would when new

    static class Batteries
    {
        public static Func<List<BatteryNow>> Read = Real; public static Func<BatteryBook> Report = RealReport;
        static List<BatteryNow> Real()
        {
            var l = new List<BatteryNow>(); if (App.Preview || !Laptop.HasBattery) return l; try { BatteryReport r = global::Windows.Devices.Power.Battery.AggregateBattery.GetReport(); if (r.FullChargeCapacityInMilliwattHours == null) return l; l.Add(new BatteryNow { Design = r.DesignCapacityInMilliwattHours ?? -1, Full = r.FullChargeCapacityInMilliwattHours ?? -1, Left = r.RemainingCapacityInMilliwattHours ?? -1, Rate = r.ChargeRateInMilliwatts ?? 0 }); } catch (Exception e) { Log.Write("battery: " + e.Message); } return l;
        }

        // ---- Windows' battery report (powercfg /batteryreport /xml). The same facts stand as elements in one place and as attributes in another.
        static XmlNode Kid(XmlNode n, string name) { return n.ChildNodes.Cast<XmlNode>().FirstOrDefault(x => x.LocalName.Equals(name, StringComparison.OrdinalIgnoreCase)); }
        static string Of(XmlNode n, string name) { if (n == null) return ""; XmlNode a = n.Attributes == null ? null : n.Attributes.Cast<XmlNode>().FirstOrDefault(x => x.LocalName.Equals(name, StringComparison.OrdinalIgnoreCase)); if (a != null) return a.Value.Trim(); XmlNode k = Kid(n, name); return k == null ? "" : k.InnerText.Trim(); }
        static int Num(XmlNode n, string name) { int v; return int.TryParse(Regex.Replace(Of(n, name), "[^0-9]", ""), out v) ? v : -1; }
        internal static double Hours(string s) { if (string.IsNullOrEmpty(s)) return -1; try { return XmlConvert.ToTimeSpan(s).TotalHours; } catch (FormatException) { return -1; } catch (OverflowException) { return -1; } }   // PT5H12M
        static IEnumerable<XmlNode> Named(XmlNode n, string name) { foreach (XmlNode k in n.ChildNodes) { if (k.LocalName.Equals(name, StringComparison.OrdinalIgnoreCase)) yield return k; foreach (XmlNode x in Named(k, name)) yield return x; } }
        internal static BatteryBook Parse(string xml)
        {
            var d = new XmlDocument { XmlResolver = null }; d.LoadXml(xml); var o = new BatteryBook();
            foreach (XmlNode b in Named(d, "Battery").Where(x => Num(x, "DesignCapacity") > 0)) o.All.Add(new BatteryNow { Name = Of(b, "Id"), Maker = Of(b, "Manufacturer"), Kind = Of(b, "Chemistry"), Design = Num(b, "DesignCapacity"), Full = Num(b, "FullChargeCapacity"), Cycles = Num(b, "CycleCount") > 0 ? Num(b, "CycleCount") : -1 });
            foreach (XmlNode h in Named(d, "HistoryEntry"))
            {
                DateTime a, z; string s = Of(h, "LocalStartDate"), e = Of(h, "LocalEndDate"); if (s == "") s = Of(h, "StartDate"); if (e == "") e = Of(h, "EndDate"); if (!DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out a)) continue; if (!DateTime.TryParse(e, CultureInfo.InvariantCulture, DateTimeStyles.None, out z)) z = a; int full = Num(h, "FullChargeCapacity"); if (full > 0) o.Past.Add(new BatteryPast { From = a, To = z, Full = full, Design = Num(h, "DesignCapacity"), Hours = Hours(Of(h, "ActiveDcTime")) });
            }
            XmlNode est = Named(d, "RuntimeEstimates").FirstOrDefault(); if (est != null) { o.NowHours = Hours(Of(Kid(est, "FullChargeCapacity"), "ActiveRuntime")); o.NewHours = Hours(Of(Kid(est, "DesignCapacity"), "ActiveRuntime")); } return o;
        }
        static BatteryBook RealReport()
        {
            string f = Path.Combine(Path.GetTempPath(), "halo-battery-" + Guid.NewGuid().ToString("N") + ".xml"), said; try { int r = PageAdmin.Tool("powercfg.exe", "/batteryreport /xml /output \"" + f + "\"", 60000, null, out said); if (r != 0 || !File.Exists(f)) throw new IOException("powercfg said " + r); return Parse(File.ReadAllText(f)); } finally { try { File.Delete(f); } catch (Exception) { } }
        }
        // The report as Windows makes it, as a web page in the place that was chosen. null = done
        public static string Save(string file) { string said; int r = PageAdmin.Tool("powercfg.exe", "/batteryreport /output \"" + file + "\"", 60000, null, out said); return r == 0 && File.Exists(file) ? null : "Windows did not make the report"; }
        // One line per month, the newest first: what the battery could hold.
        internal static List<BatteryPast> Months(List<BatteryPast> l) { return l.GroupBy(x => x.From.Year * 100 + x.From.Month).OrderByDescending(g => g.Key).Select(g => g.OrderByDescending(x => x.From).First()).ToList(); }
        internal static string Say(double hours) { if (hours < 0) return ""; int m = (int)Math.Round(hours * 60); return m < 60 ? m + " min" : m / 60 + " h" + (m % 60 > 0 ? " " + m % 60 + " min" : ""); }
    }

    // Energy per app. Windows keeps this in a book that only an administrator may read (powercfg /srumutil).
    class EnergyApp { public string Name = ""; public double Part; }
    static class EnergyUse
    {
        internal static List<string> Cut(string line)
        {
            var l = new List<string>(); var b = new StringBuilder(); bool quoted = false; foreach (char c in line) { if (c == '"') quoted = !quoted; else if (c == ',' && !quoted) { l.Add(b.ToString().Trim()); b.Clear(); } else b.Append(c); } l.Add(b.ToString().Trim()); return l;
        }
        // "\Device\HarddiskVolume3\Program Files\Browser\browser.exe" or "Maker.App_8wekyb3d8bbwe" or a service.
        internal static string Name(string id)
        {
            id = (id ?? "").Trim(); if (id == "") return ""; int i = id.LastIndexOf('\\'); string n = i >= 0 ? id.Substring(i + 1) : id; n = Regex.Replace(n, "\\.exe.*$", "", RegexOptions.IgnoreCase); if (i < 0 && Regex.IsMatch(n, "^[A-Za-z0-9.\\-]+_.*[a-z0-9]{13}")) return SetStore.Plain(n);
            return n == "" ? "" : n.Substring(0, 1).ToUpperInvariant() + n.Substring(1);
        }
        // null: this Windows does not write down energy.
        internal static Dictionary<string, double> Sum(IEnumerable<string> lines)
        {
            int app = -1, all = -1; List<int> parts = null; var d = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            foreach (string line in lines)
            {
                List<string> c = Cut(line); if (app < 0) { app = c.FindIndex(x => x.Equals("AppId", StringComparison.OrdinalIgnoreCase)); if (app < 0) continue; all = c.FindIndex(x => x.Equals("TotalEnergyConsumption", StringComparison.OrdinalIgnoreCase)); parts = c.Select((x, i) => x.EndsWith("EnergyConsumption", StringComparison.OrdinalIgnoreCase) && i != all ? i : -1).Where(i => i >= 0).ToList(); if (all < 0 && parts.Count == 0) return null; continue; }
                if (c.Count <= app) continue; Func<int, double> num = i => { double v; return i < c.Count && double.TryParse(c[i], NumberStyles.Float, CultureInfo.InvariantCulture, out v) && v > 0 ? v : 0; }; double e = all >= 0 ? num(all) : parts.Sum(num); string n = Name(c[app]); if (e <= 0 || n == "") continue; double was; d.TryGetValue(n, out was); d[n] = was + e;
            }
            return app < 0 ? null : d;
        }
        internal static List<EnergyApp> Top(Dictionary<string, double> d, int most) { double all = d.Values.Sum(); return all <= 0 ? new List<EnergyApp>() : d.OrderByDescending(x => x.Value).Take(most).Select(x => new EnergyApp { Name = x.Key, Part = x.Value / all }).ToList(); }
        internal static Dictionary<string, object> AdminLook()
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp"), f = Path.Combine(dir, "halo-energy-" + Guid.NewGuid().ToString("N") + ".csv"), said; try
            {
                int r = PageAdmin.Tool("powercfg.exe", "/srumutil /output \"" + f + "\" /csv", 150000, null, out said); if (r != 0 || !File.Exists(f)) throw new AdminNo("This Windows does not keep a list of energy per app."); var d = Sum(File.ReadLines(f)); if (d == null || d.Count == 0) throw new AdminNo("Windows has not written down any energy per app. Many desktops do not measure it.");
                return new Dictionary<string, object> { { "apps", Top(d, 40).Select(x => new Dictionary<string, object> { { "name", x.Name }, { "part", x.Part.ToString("R", CultureInfo.InvariantCulture) } }).ToList() } };
            }
            finally { try { File.Delete(f); } catch (Exception) { } }
        }
    }
}

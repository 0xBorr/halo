using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq; using System.Net; using System.Text; using System.Text.RegularExpressions; using System.Threading.Tasks; using System.Windows;
namespace Halo
{
    public class OwnDate { public string Id { get; set; } public string Name { get; set; } public int Day { get; set; } public int Month { get; set; } public int Year { get; set; } }   // Year 0: every year
    public class DateFeed { public string Name { get; set; } public string Url { get; set; } public bool On { get; set; } }
    public class DateSet
    {
        public bool Tell { get; set; } public int Hour { get; set; } public string When { get; set; } public int Early { get; set; } public bool Card { get; set; }   // Card: what is on the day stands under the calendar. When: day, before, both. Early: minutes before something in your own calendar
        List<string> on, off, told; List<OwnDate> own; List<DateFeed> feeds;
        public List<string> On { get { return on ?? (on = new List<string>()); } set { on = value; } } public List<string> Off { get { return off ?? (off = new List<string>()); } set { off = value; } }   // only what differs from the standard choice
        public List<string> Told { get { return told ?? (told = new List<string>()); } set { told = value; } } public List<OwnDate> Own { get { return own ?? (own = new List<OwnDate>()); } set { own = value; } } public List<DateFeed> Feeds { get { return feeds ?? (feeds = new List<DateFeed>()); } set { feeds = value; } }
        public DateSet() { Tell = Card = true; Hour = 9; When = "both"; Early = 15; }
    }
    public partial class Config { DateSet dates; public DateSet Dates { get { return dates ?? (dates = new DateSet()); } set { dates = value; } } }

    class DayItem { public string Key, Name; public DateTime At, End; public bool Whole; public int Kind; public string Id; }   // Kind: 0 a well-known day, 1 your own, 2 from a calendar of yours
    class KnownDay { public string Id, Group, Name; public bool Usual; public Func<int, DateTime?> On; }

    static class Dates
    {
        static DateSet S { get { return Config.Now.Dates; } } public static event Action Changed; internal static void Say() { Action a = Changed; if (a != null) a(); }
        // ---------------------------------------------------------------- well-known days
        internal static DateTime Easter(int y) { int a = y % 19, b = y / 100, c = y % 100, d = b / 4, e = b % 4, f = (b + 8) / 25, g = (b - f + 1) / 3, h = (19 * a + b - d - g + 15) % 30, i = c / 4, k = c % 4, l = (32 + 2 * e + 2 * i - h - k) % 7, m = (a + 11 * h + 22 * l) / 451, n = h + l - 7 * m + 114; return new DateTime(y, n / 31, n % 31 + 1); }
        internal static DateTime Nth(int y, int month, DayOfWeek w, int n) { if (n > 0) { var d = new DateTime(y, month, 1); return d.AddDays(((int)w - (int)d.DayOfWeek + 7) % 7 + 7 * (n - 1)); } var e = new DateTime(y, month, DateTime.DaysInMonth(y, month)); return e.AddDays(-(((int)e.DayOfWeek - (int)w + 7) % 7)); }   // n -1: the last one
        // A day of another calendar that falls in this year. The moon decides about some of these, so they can be a day off.
        static DateTime? Other(Calendar c, int y, int month, int day) { try { for (int k = c.GetYear(new DateTime(y, 1, 1)); k <= c.GetYear(new DateTime(y, 12, 31)); k++) { DateTime d = c.ToDateTime(k, month, day, 0, 0, 0, 0); if (d.Year == y) return d; } } catch (ArgumentException) { } return null; }
        static DateTime? Hanukkah(int y) { try { var c = new HebrewCalendar(); return c.ToDateTime(c.GetYear(new DateTime(y, 12, 1)), 3, 25, 0, 0, 0, 0); } catch (ArgumentException) { return null; } }
        static KnownDay K(string id, string group, string name, bool usual, Func<int, DateTime?> on) { return new KnownDay { Id = id, Group = group, Name = name, Usual = usual, On = on }; } static KnownDay F(string id, string group, string name, bool usual, int month, int day) { return K(id, group, name, usual, y => new DateTime(y, month, day)); }
        static readonly string land = Land(); static string Land() { try { return RegionInfo.CurrentRegion.TwoLetterISORegionName; } catch (Exception) { return ""; } }
        public static readonly string[] Groups = { "Well-known days", "Netherlands and Belgium", "Other countries", "Faith", "Just for fun" };
        public static readonly KnownDay[] All = Make(); static KnownDay[] Make()
        {
            string a = Groups[0], n = Groups[1], o = Groups[2], f = Groups[3], u = Groups[4]; bool nl = land == "NL", be = land == "BE", us = land == "US", gb = land == "GB", de = land == "DE";
            return new[] { F("newyear", a, "New Year\u2019s Day", true, 1, 1), F("valentine", a, "Valentine\u2019s Day", true, 2, 14), F("women", a, "International Women\u2019s Day", false, 3, 8), K("easter", a, "Easter", true, y => Easter(y)), K("easter2", a, "Easter Monday", !us, y => Easter(y).AddDays(1)), K("mother", a, "Mother\u2019s Day", true, y => gb ? Easter(y).AddDays(-21) : Nth(y, 5, DayOfWeek.Sunday, 2)), K("father", a, "Father\u2019s Day", true, y => Nth(y, 6, DayOfWeek.Sunday, be ? 2 : 3)),
                K("summertime", a, "The clock goes forward", !us, y => Nth(y, 3, DayOfWeek.Sunday, -1)), K("wintertime", a, "The clock goes back", !us, y => Nth(y, 10, DayOfWeek.Sunday, -1)), F("halloween", a, "Halloween", true, 10, 31), K("black", a, "Black Friday", true, y => Nth(y, 11, DayOfWeek.Thursday, 4).AddDays(1)), K("cyber", a, "Cyber Monday", false, y => Nth(y, 11, DayOfWeek.Thursday, 4).AddDays(4)), F("xmaseve", a, "Christmas Eve", false, 12, 24), F("xmas", a, "Christmas Day", true, 12, 25), F("xmas2", a, "Boxing Day", !us, 12, 26), F("eve", a, "New Year\u2019s Eve", true, 12, 31),
                K("king", n, "King\u2019s Day", nl, y => new DateTime(y, 4, 27).DayOfWeek == DayOfWeek.Sunday ? new DateTime(y, 4, 26) : new DateTime(y, 4, 27)), F("may4", n, "Remembrance Day", nl, 5, 4), F("may5", n, "Liberation Day", nl, 5, 5), K("carnival", n, "Carnival", nl || be, y => Easter(y).AddDays(-49)), F("animal", n, "World Animal Day", nl || be, 10, 4), F("maarten", n, "St Martin\u2019s Day", false, 11, 11), F("sint", n, "Sinterklaas", nl, 12, 5), F("sintbe", n, "Sinterklaas in Belgium", be, 12, 6), F("belgium", n, "Belgian National Day", be, 7, 21), K("prince", n, "Prinsjesdag", false, y => Nth(y, 9, DayOfWeek.Tuesday, 3)),
                F("patrick", o, "St Patrick\u2019s Day", land == "IE" || us, 3, 17), F("labour", o, "Labour Day, 1 May", be || de, 5, 1), F("july4", o, "Independence Day", us, 7, 4), F("bastille", o, "Bastille Day", land == "FR", 7, 14), F("unity", o, "German Unity Day", de, 10, 3), F("guy", o, "Bonfire Night", gb, 11, 5), K("thanks", o, "Thanksgiving", us, y => Nth(y, 11, DayOfWeek.Thursday, 4)), K("lunar", o, "Lunar New Year", false, y => Other(new ChineseLunisolarCalendar(), y, 1, 1)),
                K("friday", f, "Good Friday", false, y => Easter(y).AddDays(-2)), K("ascension", f, "Ascension Day", nl || be || de, y => Easter(y).AddDays(39)), K("pentecost", f, "Pentecost", nl || be || de, y => Easter(y).AddDays(49)), K("pentecost2", f, "Whit Monday", nl || be || de, y => Easter(y).AddDays(50)), K("ramadan", f, "Ramadan begins", false, y => Other(new UmAlQuraCalendar(), y, 9, 1)), K("eid", f, "Eid al-Fitr", false, y => Other(new UmAlQuraCalendar(), y, 10, 1)), K("adha", f, "Eid al-Adha", false, y => Other(new UmAlQuraCalendar(), y, 12, 10)), K("hanukkah", f, "Hanukkah begins", false, Hanukkah),
                F("pi", u, "Pi Day", false, 3, 14), F("fool", u, "April Fools\u2019 Day", true, 4, 1), F("force", u, "Star Wars Day", false, 5, 4), F("cat", u, "International Cat Day", false, 8, 8), K("code", u, "Programmers\u2019 Day", false, y => new DateTime(y, 1, 1).AddDays(255)), F("dog", u, "International Dog Day", false, 8, 26) };
        }
        public static bool Has(KnownDay d) { return d.Usual ? !S.Off.Contains(d.Id) : S.On.Contains(d.Id); }
        public static void Set(KnownDay d, bool on) { S.On.Remove(d.Id); S.Off.Remove(d.Id); if (on != d.Usual) (on ? S.On : S.Off).Add(d.Id); Keep(); }
        static void Keep() { if (!App.Preview) Config.Save(); Say(); }
        public static OwnDate Add(string name, DateTime d, bool yearly) { var o = new OwnDate { Id = Guid.NewGuid().ToString("N").Substring(0, 10), Name = name.Trim(), Day = d.Day, Month = d.Month, Year = yearly ? 0 : d.Year }; S.Own.Add(o); Keep(); return o; }
        public static void Remove(DayItem i) { if (i.Kind == 1) { S.Own.RemoveAll(o => o.Id == i.Id); Keep(); } else if (i.Kind == 0) { KnownDay d = All.FirstOrDefault(x => x.Id == i.Id); if (d != null) Set(d, false); } }

        // Everything between two days, both included.
        public static List<DayItem> Between(DateTime a, DateTime b)
        {
            var l = new List<DayItem>(); for (int y = a.Year; y <= b.Year; y++)
            {
                foreach (KnownDay k in All) { if (!Has(k)) continue; DateTime? d = k.On(y); if (d != null) l.Add(new DayItem { Id = k.Id, Key = k.Id + y, Name = k.Name, At = d.Value.Date, End = d.Value.Date, Whole = true }); }
                foreach (OwnDate o in S.Own) { if (o.Year != 0 && o.Year != y || o.Month < 1 || o.Month > 12 || o.Day < 1) continue; var d = new DateTime(y, o.Month, Math.Min(o.Day, DateTime.DaysInMonth(y, o.Month))); l.Add(new DayItem { Id = o.Id, Key = o.Id + y, Name = o.Name, At = d, End = d, Whole = true, Kind = 1 }); }   // 29 February is on the 28th in other years
            }
            l.AddRange(fed); return l.Where(i => i.At.Date <= b.Date && i.End.Date >= a.Date).OrderBy(i => i.At).ThenBy(i => i.Kind).ToList();
        }

        // ---------------------------------------------------------------- your own calendars, by their link
        static volatile List<DayItem> fed = new List<DayItem>(); static readonly Dictionary<string, List<DayItem>> last = new Dictionary<string, List<DayItem>>(); static bool busy, anew; public static readonly Dictionary<string, string> Trouble = new Dictionary<string, string>();   // by link; the link itself is as good as a password and never goes into the log
        internal static string Tidy(string s) { s = (s ?? "").Trim().Trim('"'); if (s.StartsWith("webcal://", StringComparison.OrdinalIgnoreCase)) s = "https://" + s.Substring(9); Uri u; if (Uri.TryCreate(s, UriKind.Absolute, out u) && (u.Scheme == "https" || u.IsFile && !u.IsUnc && s.EndsWith(".ics", StringComparison.OrdinalIgnoreCase))) return s; return null; }
        static string Load(string url)
        {
            Uri u = new Uri(url); if (u.IsFile) return File.ReadAllText(u.LocalPath); ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; var r = (HttpWebRequest)WebRequest.Create(url); r.Timeout = r.ReadWriteTimeout = 15000; r.UserAgent = "calendar-reader"; r.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate; r.MaximumAutomaticRedirections = 5;
            using (var a = (HttpWebResponse)r.GetResponse()) { if (a.ResponseUri.Scheme != "https") throw new IOException("not a safe link"); using (var s = a.GetResponseStream()) using (var m = new MemoryStream()) { var b = new byte[65536]; int n; while ((n = s.Read(b, 0, b.Length)) > 0) { m.Write(b, 0, n); if (m.Length > 12 << 20) throw new IOException("too big"); } return Encoding.UTF8.GetString(m.ToArray()); } }
        }
        public static void Fetch()   // UI thread
        {
            if (App.Preview) return; if (busy) { anew = true; return; } var todo = S.Feeds.Where(f => f.On).Select(f => f.Url).ToList(); if (todo.Count == 0) { if (fed.Count > 0) { fed = new List<DayItem>(); Say(); } return; } busy = true; var ui = Application.Current.Dispatcher;
            Task.Run(delegate
            {
                var got = new Dictionary<string, List<DayItem>>(); var bad = new Dictionary<string, string>(); foreach (string x in todo) try { string t = Load(x); if (t.IndexOf("BEGIN:VCALENDAR", StringComparison.OrdinalIgnoreCase) < 0) { bad[x] = "This link does not lead to a calendar"; continue; } got[x] = Ics.Read(t, DateTime.Today.AddMonths(-3), DateTime.Today.AddMonths(15)); }
                    catch (WebException e) { var r = e.Response as HttpWebResponse; bad[x] = r != null ? "The calendar answered: " + (int)r.StatusCode + ". Is the link still right?" : "No answer. Halo tries again later"; } catch (Exception e) { Log.Write("calendar: " + e.GetType().Name); bad[x] = "This calendar could not be read"; }
                ui.BeginInvoke(new Action(delegate { busy = false; Trouble.Clear(); foreach (var b in bad) Trouble[b.Key] = b.Value; foreach (var g in got) last[g.Key] = g.Value; foreach (string k in last.Keys.Where(k => !S.Feeds.Any(f => f.On && f.Url == k)).ToList()) last.Remove(k); fed = last.Values.SelectMany(v => v).ToList(); Say(); if (anew) { anew = false; Fetch(); } }));
            });
        }
        public static int CountOf(string url) { List<DayItem> l; return last.TryGetValue(url, out l) ? l.Count(i => i.End >= DateTime.Today) : -1; }

        // ---------------------------------------------------------------- telling you
        static int n; public static void Tick()   // every second, UI thread
        {
            if (App.Preview || App.Leaving) return; ++n; if (n == 20 || n % 1800 == 0) Fetch(); if (n % 20 != 5 || n < 40 || !S.Tell || Config.Now.Quiet) return; DateTime now = DateTime.Now;
            foreach (KeyValuePair<string, DayItem> x in Due(Between(now.Date, now.Date.AddDays(1)), now, S)) { DayItem i = x.Value; if (S.Told.Contains(x.Key)) continue; if (!Toast.Own(new Note { App = "Calendar", Title = Title(i, now), Text = i.Kind == 1 ? "One of your own dates" : i.Kind == 0 ? (i.At.Date == now.Date ? "It is " : "It is on ") + i.At.ToString("dddd d MMMM") : When(i, now), At = now, Fresh = true, Go = () => Panels.Calendar(App.BarHere()) })) return; S.Told.Add(x.Key); if (S.Told.Count > 300) S.Told.RemoveRange(0, 100); Config.Save(); return; }   // one at a time
        }
        static string Title(DayItem i, DateTime now) { return i.At.Date > now.Date ? "Tomorrow: " + i.Name : i.Whole ? "Today: " + i.Name : i.Name; }
        static string When(DayItem i, DateTime now) { if (i.Whole) return i.At.Date > now.Date ? "All day tomorrow" : "All day"; int m = (int)Math.Ceiling((i.At - now).TotalMinutes); return (m <= 0 ? "Now" : m == 1 ? "In a minute" : "In " + m + " minutes") + ", at " + i.At.ToString("t"); }
        // What has to be told at this moment, each with the name under which it is remembered.
        internal static List<KeyValuePair<string, DayItem>> Due(List<DayItem> l, DateTime now, DateSet s)
        {
            var o = new List<KeyValuePair<string, DayItem>>(); foreach (DayItem i in l)
            {
                if (!i.Whole) { double m = (i.At - now).TotalMinutes; if (m <= s.Early && m > -3) o.Add(new KeyValuePair<string, DayItem>(i.Key + "|e", i)); continue; }
                if (now.Hour < s.Hour) continue; if (i.At.Date == now.Date && s.When != "before") o.Add(new KeyValuePair<string, DayItem>(i.Key + "|d", i)); if (i.At.Date == now.Date.AddDays(1) && s.When != "day") o.Add(new KeyValuePair<string, DayItem>(i.Key + "|b", i));
            }
            return o;
        }
    }

    // Reads the calendar format that Google, Outlook, iCloud and others all give (iCalendar): events, all-day events, and the usual ways to repeat.
    static class Ics
    {
        class Ev { public string Id = "", Name = "", Rule = ""; public DateTime At, End, Again; public bool Whole, Gone, HasEnd, One; public List<DateTime> Not = new List<DateTime>(); }
        static readonly Dictionary<string, string> zones = Zones(); static Dictionary<string, string> Zones() { var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); foreach (string s in new[] { "W. Europe Standard Time=Europe/Amsterdam,Europe/Berlin,Europe/Rome,Europe/Vienna,Europe/Zurich,Europe/Stockholm,Europe/Oslo,Europe/Luxembourg", "Romance Standard Time=Europe/Brussels,Europe/Paris,Europe/Madrid,Europe/Copenhagen", "Central European Standard Time=Europe/Warsaw", "Central Europe Standard Time=Europe/Prague,Europe/Budapest,Europe/Belgrade", "GMT Standard Time=Europe/London,Europe/Dublin,Europe/Lisbon", "FLE Standard Time=Europe/Helsinki,Europe/Kiev,Europe/Kyiv", "GTB Standard Time=Europe/Athens,Europe/Bucharest", "Turkey Standard Time=Europe/Istanbul", "Russian Standard Time=Europe/Moscow", "Eastern Standard Time=America/New_York,America/Toronto", "Central Standard Time=America/Chicago", "Mountain Standard Time=America/Denver", "Pacific Standard Time=America/Los_Angeles,America/Vancouver", "E. South America Standard Time=America/Sao_Paulo", "India Standard Time=Asia/Kolkata,Asia/Calcutta", "China Standard Time=Asia/Shanghai", "Tokyo Standard Time=Asia/Tokyo", "Arabian Standard Time=Asia/Dubai", "Morocco Standard Time=Africa/Casablanca", "SA Eastern Standard Time=America/Paramaribo", "AUS Eastern Standard Time=Australia/Sydney,Australia/Melbourne", "New Zealand Standard Time=Pacific/Auckland", "UTC=Etc/UTC,UTC,GMT" }) { int i = s.IndexOf('='); foreach (string x in s.Substring(i + 1).Split(',')) d[x] = s.Substring(0, i); } return d; }
        static TimeZoneInfo Zone(string id) { string w; if (string.IsNullOrEmpty(id)) return null; id = id.Trim('"'); if (zones.TryGetValue(id, out w)) id = w; try { return TimeZoneInfo.FindSystemTimeZoneById(id); } catch (Exception) { return null; } }
        static bool Time(string v, string zone, out DateTime t, out bool whole)
        {
            whole = false; v = v.Trim(); if (v.Length == 8) { whole = true; return DateTime.TryParseExact(v, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out t); } bool utc = v.EndsWith("Z"); if (!DateTime.TryParseExact(v.TrimEnd('Z'), "yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out t)) return false;
            try { if (utc) t = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(t, DateTimeKind.Utc), TimeZoneInfo.Local); else { TimeZoneInfo z = Zone(zone); if (z != null) t = TimeZoneInfo.ConvertTime(DateTime.SpecifyKind(t, DateTimeKind.Unspecified), z, TimeZoneInfo.Local); } } catch (ArgumentException) { } t = DateTime.SpecifyKind(t, DateTimeKind.Unspecified); return true;
        }
        static string Text(string s) { return s.Replace("\\n", " ").Replace("\\N", " ").Replace("\\,", ",").Replace("\\;", ";").Replace("\\\\", "\\").Trim(); }
        public static List<DayItem> Read(string text, DateTime from, DateTime to)
        {
            var all = new List<Ev>(); Ev e = null; int deep = 0; foreach (string line in Regex.Replace(text, "\\r?\\n[ \\t]", "").Split('\n'))
            {
                string l = line.TrimEnd('\r'); int c = -1; bool quote = false; for (int i = 0; i < l.Length; i++) { if (l[i] == '"') quote = !quote; else if (l[i] == ':' && !quote) { c = i; break; } } if (c < 1) continue; string head = l.Substring(0, c), v = l.Substring(c + 1), name = head.Split(';')[0].ToUpperInvariant();
                if (name == "BEGIN") { if (e != null) deep++; else if (v.Trim().ToUpperInvariant() == "VEVENT") { e = new Ev(); deep = 0; } continue; } if (e == null) continue; if (name == "END") { if (deep > 0) { deep--; continue; } if (e.At != DateTime.MinValue) all.Add(e); e = null; continue; } if (deep > 0) continue;   // an alarm inside it
                Match z = Regex.Match(head, "TZID=(\"[^\"]*\"|[^;:]*)", RegexOptions.IgnoreCase); string zone = z.Success ? z.Groups[1].Value : ""; DateTime t; bool w;
                switch (name)
                {
                    case "UID": e.Id = v.Trim(); break; case "SUMMARY": e.Name = Text(v); break; case "STATUS": e.Gone = v.Trim().ToUpperInvariant() == "CANCELLED"; break; case "RRULE": e.Rule = v.Trim().ToUpperInvariant(); break;
                    case "DTSTART": if (Time(v, zone, out t, out w)) { e.At = t; e.Whole = w; } break; case "DTEND": if (Time(v, zone, out t, out w)) { e.End = t; e.HasEnd = true; } break;
                    case "RECURRENCE-ID": if (Time(v, zone, out t, out w)) { e.Again = t; e.One = true; } break; case "EXDATE": foreach (string x in v.Split(',')) if (Time(x, zone, out t, out w)) e.Not.Add(t); break;
                }
            }
            foreach (Ev o in all.Where(x => x.One)) foreach (Ev m in all.Where(x => !x.One && x.Id == o.Id && x.Rule != "")) m.Not.Add(o.Again);   // one time of a series that was moved or taken out
            var r = new List<DayItem>(); foreach (Ev x in all) { if (x.Gone) continue; TimeSpan len = x.HasEnd && x.End > x.At ? x.End - x.At : x.Whole ? TimeSpan.FromDays(1) : TimeSpan.Zero; foreach (DateTime d in Times(x, from, to)) { DateTime end = d + len; if (len > TimeSpan.Zero) end = end.AddSeconds(-1); if (end < from || d > to) continue; r.Add(new DayItem { Kind = 2, Id = x.Id, Key = (x.Id.Length > 60 ? x.Id.Substring(0, 60) : x.Id) + d.ToString("yyMMddHHmm"), Name = x.Name == "" ? "Busy" : x.Name, At = d, End = end, Whole = x.Whole }); if (r.Count > 6000) return r; } } return r;
        }
        static readonly string[] days = { "SU", "MO", "TU", "WE", "TH", "FR", "SA" };
        static IEnumerable<DateTime> Times(Ev e, DateTime from, DateTime to)
        {
            if (e.Rule == "") return new[] { e.At }; var p = e.Rule.Split(';').Select(x => x.Split('=')).Where(x => x.Length == 2).GroupBy(x => x[0]).ToDictionary(g => g.Key, g => g.First()[1]); Func<string, string> get = k => { string s; return p.TryGetValue(k, out s) ? s : ""; };
            int every, count; if (!int.TryParse(get("INTERVAL"), out every) || every < 1) every = 1; if (!int.TryParse(get("COUNT"), out count)) count = int.MaxValue; DateTime until = DateTime.MaxValue, u; bool w; if (get("UNTIL") != "" && Time(get("UNTIL"), "", out u, out w)) until = w ? u.AddDays(1).AddSeconds(-1) : u;
            string f = get("FREQ"); var by = get("BYDAY").Split(',').Where(x => x.Length >= 2 && Array.IndexOf(days, x.Substring(x.Length - 2)) >= 0).Select(x => { int k; int.TryParse(x.Substring(0, x.Length - 2), out k); return new { N = k, D = (DayOfWeek)Array.IndexOf(days, x.Substring(x.Length - 2)) }; }).ToList(); var dom = get("BYMONTHDAY").Split(',').Select(x => { int k; return int.TryParse(x, out k) ? k : 0; }).Where(x => x != 0).ToList(); var moy = get("BYMONTH").Split(',').Select(x => { int k; return int.TryParse(x, out k) && k >= 1 && k <= 12 ? k : 0; }).Where(x => x != 0).ToList(); int pos; int.TryParse(get("BYSETPOS"), out pos);
            var o = new List<DateTime>(); int seen = 0; TimeSpan at = e.At.TimeOfDay; DateTime d0 = e.At.Date; int first = get("WKST") == "SU" ? 0 : 1;
            Func<int, int, List<DateTime>> month = (y, m) =>
            {
                var q = new List<DateTime>(); int n = DateTime.DaysInMonth(y, m); if (by.Count > 0) foreach (var b in by) { if (b.N == 0) { for (int i = 1; i <= n; i++) if (new DateTime(y, m, i).DayOfWeek == b.D) q.Add(new DateTime(y, m, i)); } else { var x = b.N > 0 ? Dates.Nth(y, m, b.D, b.N) : Dates.Nth(y, m, b.D, -1).AddDays(7 * (b.N + 1)); if (x.Month == m) q.Add(x); } } else foreach (int k in dom.Count > 0 ? dom : new List<int> { d0.Day }) { int i = k > 0 ? k : n + 1 + k; if (i >= 1 && i <= n) q.Add(new DateTime(y, m, i)); }
                q = q.Distinct().OrderBy(x => x).ToList(); if (pos != 0) { int i = pos > 0 ? pos - 1 : q.Count + pos; q = i >= 0 && i < q.Count ? new List<DateTime> { q[i] } : new List<DateTime>(); } return q;
            };
            for (int step = 0; step < 20000; step++)
            {
                List<DateTime> now; DateTime begin; if (f == "DAILY") { begin = d0.AddDays((double)step * every); now = new List<DateTime> { begin }; if (by.Count > 0 && !by.Any(b => b.D == begin.DayOfWeek) || moy.Count > 0 && !moy.Contains(begin.Month)) now.Clear(); }
                else if (f == "WEEKLY") { begin = d0.AddDays(-(((int)d0.DayOfWeek - first + 7) % 7) + 7.0 * step * every); now = (by.Count > 0 ? by.Select(b => begin.AddDays(((int)b.D - first + 7) % 7)) : new[] { begin.AddDays(((int)d0.DayOfWeek - first + 7) % 7) }).OrderBy(x => x).ToList(); }
                else if (f == "MONTHLY") { begin = new DateTime(d0.Year, d0.Month, 1).AddMonths(step * every); now = moy.Count > 0 && !moy.Contains(begin.Month) ? new List<DateTime>() : month(begin.Year, begin.Month); }
                else if (f == "YEARLY") { int y = d0.Year + step * every; if (y > 9000) break; begin = new DateTime(y, 1, 1); now = (moy.Count > 0 ? moy : new List<int> { d0.Month }).SelectMany(m => month(y, m)).OrderBy(x => x).ToList(); } else return new[] { e.At };
                if (begin > to || begin > until) break; foreach (DateTime d in now) { DateTime t = d + at; if (t < e.At) continue; if (t > until || ++seen > count) return o; if (!e.Not.Contains(t) && !(e.Whole && e.Not.Contains(d)) && t <= to && t >= from.AddDays(-62)) o.Add(t); }
            }
            return o;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.Xml;

namespace Halo
{
    // Numbers that the service left out are NaN and are shown as a dash.
    class SkyHour { public DateTime T; public double Temp, Chance, Rain, Vis, Uv, Press; public int Code; public bool Day; }
    class SkyDay { public DateTime D, Rise, Set; public double Min, Max, Chance, Rain, Uv; public int Code; public bool Sun { get { return Rise.Date == D && Set > Rise; } } }
    class SkyData   // never changed after it is published
    {
        public string Key; public DateTime Taken; public int Offset, Code; public bool Day; public double Temp, Feels, Humid, Press, Wind, Dir, Gust, Vis, Uv;
        public List<SkyHour> Hours = new List<SkyHour>(); public List<SkyDay> Days = new List<SkyDay>();
        public DateTime Local { get { return Forecast.Utc.AddSeconds(Offset); } }   // the clock in that city
    }
    class AirData { public string Key; public DateTime Taken; public double Index, Fine; }
    class NewsItem { public string Title, Source; public Uri Link; public DateTime When; }   // When: UTC, MinValue = unknown
    class NewsSet { public string Key, From; public DateTime Taken; public List<NewsItem> Items = new List<NewsItem>(); }

    // The panel behind the weather in the bar: now, the next 24 hours, 7 days, details, and headlines from around the city.
    public static class Forecast
    {
        internal static DateTime? At; internal static DateTime Utc { get { return At ?? DateTime.UtcNow; } }   // At: a fixed clock for tests
        internal static volatile SkyData Sky; internal static volatile AirData Air; internal static volatile NewsSet News;
        internal static volatile bool SkyFailed, NewsFailed; internal static event Action Changed;   // always on the UI thread
        static int airBusy, newsBusy;

        // ---- weather. The bar and this panel share one request, so they always agree and the panel has its numbers before it is opened.
        internal static string Url()
        {
            return string.Format(CultureInfo.InvariantCulture, "https://api.open-meteo.com/v1/forecast?latitude={0:0.##}&longitude={1:0.##}", Config.Now.Lat, Config.Now.Lon)
                + "&current=temperature_2m,apparent_temperature,relative_humidity_2m,is_day,weather_code,pressure_msl,wind_speed_10m,wind_direction_10m,wind_gusts_10m"
                + "&hourly=temperature_2m,precipitation_probability,precipitation,weather_code,is_day,visibility,uv_index,pressure_msl"
                + "&daily=weather_code,temperature_2m_max,temperature_2m_min,sunrise,sunset,uv_index_max,precipitation_sum,precipitation_probability_max&forecast_days=7&timezone=auto";
        }
        internal static string Words(int k) { return k == 0 ? "Clear" : k <= 2 ? "Partly cloudy" : k == 3 ? "Cloudy" : k <= 48 ? "Fog" : k <= 57 ? "Drizzle" : k <= 67 ? "Rain" : k <= 77 ? "Snow" : k <= 82 ? "Showers" : k <= 86 ? "Snow showers" : "Thunderstorm"; }
        internal static string Icon(int k, bool day) { return k == 0 ? (day ? "sun" : "moon") : k > 0 && k <= 2 && day ? "partly" : k <= 3 ? "cloud" : k <= 48 ? "fog" : k <= 67 ? "rain" : k <= 77 ? "snow" : k <= 82 ? "rain" : k <= 86 ? "snow" : "storm"; }
        // From Weather.Refresh, on a background thread.
        internal static void Take(Dictionary<string, object> j, string url)
        {
            try { SkyData d = Read(j); d.Key = url; Sky = d; SkyFailed = false; SignInFeed.Write(); } catch (Exception e) { Log.Write("forecast: " + e.Message); SkyFailed = true; }
            Raise();
        }
        internal static void Failed() { SkyFailed = true; Raise(); }
        static void Raise()
        {
            var app = Application.Current; if (app == null) return;
            app.Dispatcher.BeginInvoke(new Action(delegate { if (Changed != null) Changed(); }));
        }

        static object Get(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) ? o : null; }
        static object At_(Dictionary<string, object> d, string k, int i) { var a = Get(d, k) as object[]; return a != null && i < a.Length ? a[i] : null; }
        static double Num(object o) { return o is int || o is long || o is decimal || o is double ? Convert.ToDouble(o, CultureInfo.InvariantCulture) : double.NaN; }
        static int Int(object o, int none) { double v = Num(o); return double.IsNaN(v) || Math.Abs(v) > 1e8 ? none : (int)Math.Round(v); }
        static DateTime Time(object o) { DateTime t; return DateTime.TryParseExact(o as string, new[] { "yyyy-MM-dd'T'HH:mm", "yyyy-MM-dd" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out t) ? t : DateTime.MinValue; }
        internal static SkyData Read(Dictionary<string, object> j)
        {
            var c = Get(j, "current") as Dictionary<string, object>; var h = Get(j, "hourly") as Dictionary<string, object>; var y = Get(j, "daily") as Dictionary<string, object>; if (c == null) throw new FormatException("no current weather in the answer");
            var d = new SkyData { Taken = Utc, Offset = Int(Get(j, "utc_offset_seconds"), 0), Code = Int(Get(c, "weather_code"), 3), Temp = Num(Get(c, "temperature_2m")), Feels = Num(Get(c, "apparent_temperature")), Humid = Num(Get(c, "relative_humidity_2m")), Press = Num(Get(c, "pressure_msl")), Wind = Num(Get(c, "wind_speed_10m")), Dir = Num(Get(c, "wind_direction_10m")), Gust = Num(Get(c, "wind_gusts_10m")), Vis = double.NaN, Uv = double.NaN };
            if (Math.Abs(d.Offset) > 86400) d.Offset = 0;
            for (int i = 0; i < 16; i++)
            {
                DateTime t = Time(At_(y, "time", i)); if (t == DateTime.MinValue) continue;
                d.Days.Add(new SkyDay { D = t.Date, Code = Int(At_(y, "weather_code", i), -1), Max = Num(At_(y, "temperature_2m_max", i)), Min = Num(At_(y, "temperature_2m_min", i)), Rise = Time(At_(y, "sunrise", i)), Set = Time(At_(y, "sunset", i)), Uv = Num(At_(y, "uv_index_max", i)), Rain = Num(At_(y, "precipitation_sum", i)), Chance = Num(At_(y, "precipitation_probability_max", i)) });
            }
            for (int i = 0; i < 400; i++)
            {
                DateTime t = Time(At_(h, "time", i)); double v = Num(At_(h, "temperature_2m", i)); if (t == DateTime.MinValue || double.IsNaN(v)) continue;
                d.Hours.Add(new SkyHour { T = t, Temp = v, Code = Int(At_(h, "weather_code", i), 3), Chance = Num(At_(h, "precipitation_probability", i)), Rain = Num(At_(h, "precipitation", i)), Vis = Num(At_(h, "visibility", i)), Uv = Num(At_(h, "uv_index", i)), Press = Num(At_(h, "pressure_msl", i)), Day = IsDay(At_(h, "is_day", i), d, t) });
            }
            d.Day = IsDay(Get(c, "is_day"), d, d.Local); return d;
        }
        static bool IsDay(object said, SkyData d, DateTime t)
        {
            int v = Int(said, -1); if (v >= 0) return v == 1; SkyDay y = d.Days.Find(x => x.D == t.Date); if (y != null && y.Sun) return t >= y.Rise && t < y.Set; return t.Hour >= 7 && t.Hour < 20;
        }
        // The running hour and the 24 after it.
        internal static List<SkyHour> Next(SkyData d) { DateTime n = d.Local; return d.Hours.Where(x => x.T > n.AddHours(-1) && x.T <= n.AddHours(24)).Take(25).ToList(); }
        internal static List<SkyDay> Week(SkyData d) { DateTime n = d.Local.Date; return d.Days.Where(x => x.D >= n && !double.IsNaN(x.Min) && !double.IsNaN(x.Max)).Take(7).ToList(); }

        // ---- the internet, never on the UI thread
        const int Most = 3000000;
        internal class Refused : Exception { public Refused() : base("too many requests") { } }
        internal static byte[] Bytes(string url)
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12; var clock = Stopwatch.StartNew();
            var r = (HttpWebRequest)WebRequest.Create(url); r.Timeout = 10000; r.ReadWriteTimeout = 6000; r.UserAgent = "desktop-weather"; r.MaximumAutomaticRedirections = 4; r.AutomaticDecompression = DecompressionMethods.GZip;   // not Deflate: servers disagree about its format
            try
            {
                using (var x = (HttpWebResponse)r.GetResponse())
                {
                    if (x.ResponseUri.Scheme != Uri.UriSchemeHttps) throw new IOException("not a secure answer"); if (x.ContentLength > Most) throw new IOException("the answer is too large");
                    using (Stream s = x.GetResponseStream()) return Limited(s, Most, () => clock.ElapsedMilliseconds > 15000);
                }
            }
            catch (WebException e) { var x = e.Response as HttpWebResponse; if (x == null) throw; int k = (int)x.StatusCode; x.Close(); if (k == 429 || k == 503) throw new Refused(); throw; }
        }
        internal static byte[] Limited(Stream s, int most, Func<bool> late)
        {
            var m = new MemoryStream(); var b = new byte[16384]; int n;
            while ((n = s.Read(b, 0, b.Length)) > 0) { if (m.Length + n > most) throw new IOException("the answer is too large"); if (late()) throw new TimeoutException("the answer took too long"); m.Write(b, 0, n); } return m.ToArray();
        }
        static Dictionary<string, object> Json(string url) { return new JavaScriptSerializer().DeserializeObject(Encoding.UTF8.GetString(Bytes(url))) as Dictionary<string, object>; }

        static bool Old(DateTime taken, double minutes) { double m = (Utc - taken).TotalMinutes; return m > minutes || m < 0; }
        internal static string Here { get { return Config.Now.City + "|" + Config.Now.Lat.ToString("0.##", CultureInfo.InvariantCulture) + "|" + Config.Now.Lon.ToString("0.##", CultureInfo.InvariantCulture); } }
        // What the panel may show: only what belongs to the city that is set now.
        internal static SkyData SkyHere { get { SkyData d = Sky; return d != null && d.Key == Url() ? d : null; } }
        internal static AirData AirHere { get { AirData d = Air; return d != null && d.Key == Here && !Old(d.Taken, 180) ? d : null; } }
        internal static NewsSet NewsHere { get { NewsSet d = News; return d != null && d.Key == Here ? d : null; } }

        // Called when the panel opens, and by its refresh button (which accepts fresher answers only after a minute).
        internal static void Load(bool force)
        {
            if (App.Preview || Config.Now.City == "") return; double max = force ? 1 : 15;
            if (SkyHere == null || SkyFailed || Old(SkyHere.Taken, max)) Weather.Refresh();
            if (AirHere == null || Old(AirHere.Taken, force ? 1 : 30)) LoadAir();
            if (Parts.On("news")) if (NewsHere == null || NewsFailed || Old(NewsHere.Taken, force ? 1 : 20)) LoadNews();
        }
        static async void LoadAir()
        {
            if (Interlocked.Exchange(ref airBusy, 1) == 1) return; string key = Here;
            try { string u = AirUrl(); AirData a = await Task.Run(() => ReadAir(Json(u))).ConfigureAwait(false); a.Key = key; Air = a; Raise(); }
            catch (Exception e) { Note("air quality", e); } finally { airBusy = 0; }
        }
        internal static string AirUrl() { return string.Format(CultureInfo.InvariantCulture, "https://air-quality-api.open-meteo.com/v1/air-quality?latitude={0:0.##}&longitude={1:0.##}&current=european_aqi,pm2_5&timezone=auto", Config.Now.Lat, Config.Now.Lon); }
        internal static AirData ReadAir(Dictionary<string, object> j) { var c = Get(j, "current") as Dictionary<string, object>; return new AirData { Taken = Utc, Index = Num(Get(c, "european_aqi")), Fine = Num(Get(c, "pm2_5")) }; }
        internal static AirData LiveAir() { return ReadAir(Json(AirUrl())); }
        internal static SkyData LiveSky() { return Read(Json(Url())); }

        static async void LoadNews()
        {
            if (Interlocked.Exchange(ref newsBusy, 1) == 1) return; string key = Here, city = Config.Now.City; double lat = Config.Now.Lat, lon = Config.Now.Lon;
            try { NewsSet n = await Task.Run(() => Headlines.Fetch(city, lat, lon)).ConfigureAwait(false); n.Key = key; News = n; NewsFailed = false; }
            catch (Exception e) { Note("news", e); NewsFailed = true; }
            finally { newsBusy = 0; } Raise();
        }
        static readonly HashSet<string> noted = new HashSet<string>();
        internal static void Note(string what, Exception e) { string s = what + ": " + e.Message; lock (noted) if (noted.Count > 40 || !noted.Add(s)) return; Log.Write(s); }

        // ---- words
        internal static string Ago(DateTime utc)
        {
            if (utc == DateTime.MinValue) return ""; double m = (Utc - utc).TotalMinutes; if (m < 1.5) return "just now"; if (m < 60) return (int)m + " min ago"; if (m < 1440) return (int)(m / 60) + " h ago"; int d = (int)(m / 1440); if (d == 1) return "yesterday"; if (d < 14) return d + " days ago"; return utc.ToString(utc.Year == Utc.Year ? "d MMM" : "d MMM yyyy", CultureInfo.InvariantCulture);
        }
        internal static string Deg(double v) { return double.IsNaN(v) ? "\u2013" : Whole(v) + "\u00B0"; }
        internal static string Whole(double v) { if (double.IsNaN(v)) return "\u2013"; double r = Math.Round(v); return (r == 0 ? 0 : r).ToString("0", CultureInfo.InvariantCulture).Replace('-', '\u2212'); }   // never "-0"
        internal static string Compass(double v) { return double.IsNaN(v) ? "" : new[] { "N", "NE", "E", "SE", "S", "SW", "W", "NW" }[(int)Math.Round(((v % 360 + 360) % 360) / 45) % 8]; }

        public static void Toggle(Bar b, int anchorX)
        {
            if (Config.Now.City == "") { CityAsk.Open(b, anchorX); return; } if (!Flyout.Toggle("weather")) return; Show(b, anchorX, "weather", 0); Load(false);
        }
        internal static ForecastView Show(Bar b, int x, string kind, double tall)
        {
            double room = tall > 0 ? tall : Math.Min(1000, (b.M.Full.B - b.Under) / b.M.Scale - 8); var v = new ForecastView(room - 28); var f = new Flyout(b.M, kind, v, ForecastView.Wide + 26);
            if (!App.Preview)
            {
                Action change = delegate { v.Update(false); f.Refit(); }; var clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) }; clock.Tick += delegate { v.Ages(); };
                Changed += change; clock.Start(); f.Closed += delegate { Changed -= change; clock.Stop(); };
            }
            f.Drop(x, b.Under, true); return v;
        }
        // A headline: only ordinary web addresses, only on a click.
        internal static void Open(Uri u) { if (u == null || !Headlines.Safe(u)) return; if (Flyout.Open != null) Flyout.Open.Shut(); Apps.Open(u.AbsoluteUri, null); }
    }

    // Headlines from around a city. Google News has a page per place; Bing News is asked when Google has no answer.
    // They are sent the name of the city and the country and language of the edition, nothing else.
    static class Headlines
    {
        internal class Place { public string Key, Name, Land = "US", Lang = "en"; public bool Google = true; }
        static volatile Place place; static DateTime calm = DateTime.MinValue;   // Google asked us to slow down: leave it alone until then

        // country = language, or two of them. A "!" means that Google has no edition there.
        const string Lands = "US=en GB=en AU=en CA=en,fr IE=en IN=en NZ=en ZA=en SG=en NG=en KE=en GH=en PH=en PK=en MY=en ID=id CZ=cs DE=de AT=de CH=de,fr ES=es AR=es MX=es CL=es CO=es PE=es VE=es CU=es FR=fr BE=nl,fr MA=fr SN=fr IT=it LV=lv LT=lt HU=hu NL=nl NO=no PL=pl BR=pt PT=pt RO=ro SK=sk SI=sl SE=sv VN=vi TR=tr GR=el BG=bg RU=ru RS=sr UA=uk TH=th JP=ja KR=ko CN=zh TW=zh HK=zh AE=ar SA=ar EG=ar LB=ar BD=bn IL=iw "
            + "DK=da! FI=fi! EE=et! HR=hr! IS=is! LU=fr! LI=de! MC=fr! CY=el! MT=en! JM=en! EC=es! UY=es! BO=es! PY=es! CR=es! GT=es! DO=es! PA=es! TN=fr! DZ=fr! CI=fr! CM=fr! JO=ar! KW=ar! QA=ar! BY=ru! KZ=ru! MD=ro!";
        internal static Place Edition(string name, string land, string region)
        {
            var p = new Place { Name = name }; land = (land ?? "").ToUpperInvariant(); region = (region ?? "").ToLowerInvariant(); string e = Lands.Split(' ').FirstOrDefault(x => x.StartsWith(land + "=", StringComparison.Ordinal)); if (land.Length != 2 || e == null) return p;
            p.Land = land; p.Google = !e.EndsWith("!"); string[] l = e.Substring(3).TrimEnd('!').Split(','); p.Lang = l[0]; if (l.Length < 2) return p;
            string[] french = land == "BE" ? new[] { "wal", "brux", "brus" } : land == "CA" ? new[] { "qu\u00E9bec", "quebec" } : new[] { "genev", "gen\u00E8v", "vaud", "neuch", "jura", "fribourg", "valais" }; if (french.Any(x => region.Contains(x))) p.Lang = l[1]; return p;
        }
        static string Tongue(Place p) { return p.Lang == "en" ? "en-" + p.Land : p.Lang == "es" && p.Land != "ES" ? "es-419" : p.Lang == "pt" || p.Lang == "zh" ? p.Lang + "-" + p.Land : p.Lang == "fr" && p.Land == "CA" ? "fr-CA" : p.Lang; }
        static string Google(Place p)
        {
            string c = p.Lang == "zh" ? (p.Land == "CN" ? "zh-Hans" : "zh-Hant") : p.Lang == "pt" ? (p.Land == "BR" ? "pt-419" : "pt-150") : p.Lang == "es" && p.Land != "ES" ? "es-419" : p.Lang; return "hl=" + Tongue(p) + "&gl=" + p.Land + "&ceid=" + p.Land + ":" + c;
        }
        static string Esc(string s) { return Uri.EscapeDataString(s); }
        internal static string Near(Place p) { return "https://news.google.com/rss/headlines/section/geo/" + Esc(p.Name) + "?" + Google(p); }
        internal static string Search(Place p) { return "https://news.google.com/rss/search?q=" + Esc("intitle:\"" + p.Name.Replace("\"", "") + "\" when:14d") + "&" + Google(p); }
        internal static string Bing(Place p) { return "https://www.bing.com/news/search?q=" + Esc("\"" + p.Name.Replace("\"", "") + "\"") + "&format=rss&setlang=" + (p.Lang == "iw" ? "he" : p.Lang == "no" ? "nb" : p.Lang) + "&cc=" + p.Land; }

        // In which country is this city, and what is it called there? ("The Hague" is "Den Haag" in Dutch headlines.)
        internal static Dictionary<string, object> Nearest(Dictionary<string, object> j, double lat, double lon)
        {
            object o; if (j == null || !j.TryGetValue("results", out o) || !(o is object[])) return null; Dictionary<string, object> best = null; double far = 0.5;
            foreach (object x in (object[])o) { var d = x as Dictionary<string, object>; object a, b; if (d == null || !d.TryGetValue("latitude", out a) || !d.TryGetValue("longitude", out b)) continue; double k; try { k = Math.Abs(Convert.ToDouble(a) - lat) + Math.Abs(Convert.ToDouble(b) - lon); } catch { continue; } if (k < far) { far = k; best = d; } } return best;
        }
        static string Str(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) ? o as string ?? "" : ""; }
        static Dictionary<string, object> Geo(string city, string lang) { return new JavaScriptSerializer().DeserializeObject(Encoding.UTF8.GetString(Forecast.Bytes("https://geocoding-api.open-meteo.com/v1/search?count=10&name=" + Esc(city) + (lang == "" ? "" : "&language=" + lang)))) as Dictionary<string, object>; }
        internal static Place Find(string city, double lat, double lon)
        {
            string key = city + "|" + lat + "|" + lon; Place p = place; if (p != null && p.Key == key) return p; var d = Nearest(Geo(city, ""), lat, lon); p = Edition(city, Str(d, "country_code"), Str(d, "admin1"));
            if (d != null && p.Lang != "en") try { string n = Str(Nearest(Geo(city, p.Lang), lat, lon), "name"); if (n != "") p.Name = n; } catch (Exception e) { Forecast.Note("city name", e); }
            p.Key = key; place = p; return p;
        }

        internal static NewsSet Fetch(string city, double lat, double lon)
        {
            Place p = Find(city, lat, lon); Exception bad = null; NewsSet few = null;
            foreach (int way in p.Google ? new[] { 0, 1, 2 } : new[] { 2, 0 })
            {
                if (way < 2 && DateTime.UtcNow < calm) continue;
                try
                {
                    var n = new NewsSet { Taken = Forecast.Utc, From = way == 2 ? "Bing News" : "Google News", Items = Tidy(Parse(new MemoryStream(Forecast.Bytes(way == 0 ? Near(p) : way == 1 ? Search(p) : Bing(p))))) };
                    if (n.Items.Count >= 4) return n; if (few == null || n.Items.Count > few.Items.Count) few = n;
                }
                catch (Forecast.Refused e) { bad = e; if (way < 2) calm = DateTime.UtcNow.AddHours(1); Forecast.Note(way < 2 ? "Google News" : "Bing News", e); }
                catch (Exception e) { bad = e; Forecast.Note(way < 2 ? "Google News" : "Bing News", e); }
            }
            if (few != null && (few.Items.Count > 0 || bad == null)) return few; throw bad ?? new IOException("no news source answered");
        }

        // Reads a feed from outside: no document types, no entities, nothing loaded from elsewhere, everything is plain text. A feed that breaks off keeps what came before.
        internal static List<NewsItem> Parse(Stream s)
        {
            var l = new List<NewsItem>(); var o = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 3000000, MaxCharactersFromEntities = 1000, IgnoreComments = true, IgnoreProcessingInstructions = true, IgnoreWhitespace = true };
            using (XmlReader r = XmlReader.Create(s, o))
            {
                try
                {
                    string title = null, link = null, date = null, source = null, field = null; bool item = false; int depth = 0; var text = new StringBuilder();
                    while (l.Count < 150 && r.Read())
                    {
                        if (r.NodeType == XmlNodeType.Element)
                        {
                            if (!item) { if (r.LocalName == "item" && !r.IsEmptyElement) { item = true; depth = r.Depth; title = link = date = source = field = null; } }
                            else if (r.Depth == depth + 1) { field = r.IsEmptyElement ? null : r.LocalName.ToLowerInvariant(); text.Length = 0; }
                        }
                        else if (item && (r.NodeType == XmlNodeType.Text || r.NodeType == XmlNodeType.CDATA)) { if (field != null && text.Length < 8000) text.Append(r.Value); }
                        else if (item && r.NodeType == XmlNodeType.EndElement)
                        {
                            if (r.Depth == depth + 1 && field != null) { string v = text.ToString().Trim(); if (field == "title") title = v; else if (field == "link") link = v; else if (field == "pubdate") date = v; else if (field == "source") source = v; field = null; }
                            else if (r.Depth == depth) { item = false; NewsItem n = Make(title, link, date, source); if (n != null) l.Add(n); }
                        }
                    }
                }
                catch (XmlException) { if (l.Count == 0) throw; }
            }
            return l;
        }
        internal static NewsItem Make(string title, string link, string date, string source)
        {
            string t = Clean(title, 220), s = Clean(source, 60); if (s != "" && t.EndsWith(" - " + s, StringComparison.OrdinalIgnoreCase)) t = t.Substring(0, t.Length - s.Length - 3).Trim(); Uri u = Link(link); if (t == "" || u == null) return null;
            if (s == "") { s = u.Host; if (s.StartsWith("www.")) s = s.Substring(4); } return new NewsItem { Title = t, Source = s, Link = u, When = Date(date) };
        }
        // Plain text on one line, without the invisible characters that can turn or hide text.
        internal static string Clean(string s, int most)
        {
            if (string.IsNullOrEmpty(s)) return ""; if (s.Length > 4000) s = s.Substring(0, 4000); var b = new StringBuilder(); bool gap = false;
            foreach (char c in WebUtility.HtmlDecode(s))
            {
                if (char.IsWhiteSpace(c) || char.IsControl(c)) { gap = b.Length > 0; continue; } var k = char.GetUnicodeCategory(c); if (k == UnicodeCategory.Format && c != '\u200D' || k == UnicodeCategory.PrivateUse || k == UnicodeCategory.OtherNotAssigned) continue;
                if (gap) { b.Append(' '); gap = false; } b.Append(c);
            }
            if (b.Length > most) { int n = most - 1; if (char.IsHighSurrogate(b[n - 1])) n--; b.Length = n; return b.ToString().TrimEnd() + "\u2026"; } return b.ToString();
        }
        internal static DateTime Date(string s)
        {
            DateTimeOffset d; if (string.IsNullOrEmpty(s) || !DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out d)) return DateTime.MinValue; DateTime u = d.UtcDateTime; return u.Year < 2000 || u > Forecast.Utc.AddHours(2) ? DateTime.MinValue : u;
        }
        internal static bool Safe(Uri u)
        {
            return u.IsAbsoluteUri && (u.Scheme == Uri.UriSchemeHttp || u.Scheme == Uri.UriSchemeHttps) && u.UserInfo == "" && u.HostNameType == UriHostNameType.Dns && u.Host.IndexOf('.') > 0 && u.IsDefaultPort && u.AbsoluteUri.Length < 2000;
        }
        internal static Uri Link(string s)
        {
            Uri u; if (string.IsNullOrEmpty(s) || !Uri.TryCreate(s.Trim(), UriKind.Absolute, out u) || !Safe(u)) return null;
            if (u.Host.EndsWith("bing.com", StringComparison.OrdinalIgnoreCase) && u.AbsolutePath.EndsWith("apiclick.aspx", StringComparison.OrdinalIgnoreCase))   // Bing's click counter: go straight to the article
                foreach (string q in u.Query.TrimStart('?').Split('&')) if (q.StartsWith("url=", StringComparison.OrdinalIgnoreCase)) { Uri v; return Uri.TryCreate(Uri.UnescapeDataString(q.Substring(4)), UriKind.Absolute, out v) && Safe(v) ? v : null; }
            return u;
        }
        static HashSet<string> Main(string s) { var b = new StringBuilder(); foreach (char c in s.ToLowerInvariant()) b.Append(char.IsLetterOrDigit(c) ? c : ' '); return new HashSet<string>(b.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)); }
        // Newest first; the same story from several papers only once; nothing older than a month while there is enough.
        internal static List<NewsItem> Tidy(List<NewsItem> l)
        {
            var keep = new List<NewsItem>(); var words = new List<HashSet<string>>(); var links = new HashSet<string>();
            foreach (NewsItem n in l.OrderByDescending(x => x.When))
            {
                HashSet<string> w = Main(n.Title); if (w.Count == 0 || !links.Add(n.Link.AbsoluteUri)) continue; if (words.Any(o => { int both = o.Count(w.Contains); return both / (double)(o.Count + w.Count - both) >= 0.6; })) continue;
                if (keep.Count >= 6 && n.When < Forecast.Utc.AddDays(-30)) break; keep.Add(n); words.Add(w); if (keep.Count == 24) break;
            }
            return keep;
        }
    }

    // ---- what you see
    class ForecastView : StackPanel
    {
        public const double Wide = 402; static readonly Color Blue = Color.FromRgb(124, 178, 255); static readonly Brush Wet = Ui.B(255, 140, 188, 255);
        readonly TextBlock age = Ui.T("", 11.5, Ui.Dim, false), newsAge = Ui.T("", 11.5, Ui.Dim, false); readonly Border hero = new Border(), hours = new Border(), week = new Border(), facts = new Border(), news = new Border(); readonly SmoothScroll view; readonly Border thumb; readonly RotateTransform spin = new RotateTransform();
        readonly List<KeyValuePair<TextBlock, NewsItem>> rows = new List<KeyValuePair<TextBlock, NewsItem>>(); SkyData shown; AirData shownAir; NewsSet shownNews; bool drawn, lost, newsLost; int edge = -1;
        static readonly Brush[] masks = { null, Fade(true, false), Fade(false, true), Fade(true, true) };
        static Brush Fade(bool top, bool low)
        {
            var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) }; g.GradientStops.Add(new GradientStop(top ? Colors.Transparent : Colors.Black, 0)); g.GradientStops.Add(new GradientStop(Colors.Black, 0.022)); g.GradientStops.Add(new GradientStop(Colors.Black, 0.978)); g.GradientStops.Add(new GradientStop(low ? Colors.Transparent : Colors.Black, 1)); g.Freeze(); return g;
        }

        public ForecastView(double room)
        {
            var again = Ui.Button(Ui.I("\uE72C", 12), delegate { if (Config.Now.AnimationMs > 0) spin.BeginAnimation(RotateTransform.AngleProperty, Ui.From(0, 360, 0, 800)); Forecast.Load(true); }, "Refresh"); again.Width = 30; again.Height = 26; again.Padding = new Thickness(0); again.Margin = new Thickness(6, 0, -4, 0); var pic = (TextBlock)again.Child; pic.RenderTransformOrigin = new Point(0.5, 0.5); pic.RenderTransform = spin;
            var side = Ui.Row(age, again); DockPanel.SetDock(side, System.Windows.Controls.Dock.Right); var head = new DockPanel { Margin = new Thickness(4, 0, 0, 8), Height = 26 }; head.Children.Add(side); head.Children.Add(Ui.T(Config.Now.City, 16, null, true).At(0, 0, 10, 1));
            view = new SmoothScroll { MaxHeight = Math.Max(160, room - 34 - 88), Content = Ui.Col(hours, week, facts, news) };
            thumb = new Border { Width = 3, CornerRadius = new CornerRadius(1.5), Background = Ui.B(80, 255, 255, 255), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, -8, 0), IsHitTestVisible = false, Visibility = Visibility.Collapsed, RenderTransform = new TranslateTransform() };
            view.ScrollChanged += delegate { Edges(); }; var g = new Grid(); g.Children.Add(view); g.Children.Add(thumb); Children.Add(head); Children.Add(hero); Children.Add(g); Update(true);
        }
        void Edges()
        {
            bool more = view.ScrollableHeight > 0.5; thumb.Visibility = more ? Visibility.Visible : Visibility.Collapsed; int e = !more ? 0 : (view.VerticalOffset > 2 ? 1 : 0) + (view.VerticalOffset < view.ScrollableHeight - 2 ? 2 : 0); if (e != edge) { edge = e; view.OpacityMask = masks[e]; } if (!more) return;
            double h = view.ViewportHeight, k = Math.Max(28, h * h / view.ExtentHeight); if (thumb.Height != k) thumb.Height = k; ((TranslateTransform)thumb.RenderTransform).Y = (h - k) * view.VerticalOffset / view.ScrollableHeight;
        }
        // Draws only the parts that changed.
        public void Update(bool first)
        {
            SkyData d = Forecast.SkyHere; AirData a = Forecast.AirHere; NewsSet n = Forecast.NewsHere; bool gone = Forecast.SkyFailed, off = Forecast.NewsFailed;
            if (!drawn || d != shown || d == null && gone != lost)
            {
                hero.Child = d == null ? Empty(gone) : Hero(d); hours.Child = d == null ? null : Hours(d, first); week.Child = d == null ? null : Week(d); facts.Child = d == null ? null : Facts(d, a);
            }
            else if (a != shownAir) facts.Child = Facts(d, a);
            news.Visibility = Parts.On("news") ? Visibility.Visible : Visibility.Collapsed; if (!drawn || n != shownNews || n == null && off != newsLost) news.Child = News(n, off);
            shown = d; shownAir = a; shownNews = n; lost = gone; newsLost = off; drawn = true; Ages();
        }
        public void Ages()
        {
            Say(age, shown == null ? "" : (lost ? "Offline \u00B7 updated " : "Updated ") + Forecast.Ago(shown.Taken)); NewsSet n = shownNews; Say(newsAge, n == null ? "" : newsLost ? "Offline \u00B7 updated " + Forecast.Ago(n.Taken) : n.From);
            foreach (var r in rows) { string w = Forecast.Ago(r.Value.When); Say(r.Key, r.Value.Source + (w == "" ? "" : "  \u00B7  " + w)); }
        }
        static void Say(TextBlock t, string s) { if (t.Text != s) t.Text = s; }
        static Border Box(UIElement c, double l, double t, double r, double b) { var x = Ui.Card(c); x.Padding = new Thickness(l, t, r, b); return x; }

        // ---- now
        static UIElement Hero(SkyData d)
        {
            List<SkyDay> w = Forecast.Week(d); SkyDay day = w.Count > 0 && w[0].D == d.Local.Date ? w[0] : null; string icon = Forecast.Icon(d.Code, d.Day);
            var deg = Ui.T(Forecast.Deg(d.Temp), 42, null, false); deg.FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI"); deg.FontWeight = FontWeights.Light; deg.Margin = new Thickness(14, -6, 18, 0);
            string range = day == null ? "" : "   High " + Forecast.Deg(day.Max) + "   Low " + Forecast.Deg(day.Min); var words = Ui.Col(Ui.T(Forecast.Words(d.Code), 15.5, null, true), Ui.T("Feels like " + Forecast.Deg(d.Feels) + range, 12, Ui.B(190, 255, 255, 255), false).At(0, 3, 0, 0)); words.VerticalAlignment = VerticalAlignment.Center;
            var row = new DockPanel(); foreach (FrameworkElement e in new FrameworkElement[] { new Glyph(icon, 44), deg }) { DockPanel.SetDock(e, System.Windows.Controls.Dock.Left); row.Children.Add(e); } row.Children.Add(words);
            Color one = !d.Day ? Color.FromRgb(120, 120, 230) : icon == "sun" ? Color.FromRgb(255, 190, 110) : icon == "partly" ? Color.FromRgb(150, 195, 255) : Color.FromRgb(140, 170, 215), two = !d.Day ? Color.FromRgb(70, 90, 170) : icon == "sun" || icon == "partly" ? Color.FromRgb(255, 178, 140) : Color.FromRgb(110, 130, 180);
            var c = Box(row, 16, 0, 14, 0); c.Height = 80; c.Background = Tints.Line(Tints.Alpha(one, 62), Tints.Alpha(two, 24), 25); return c;
        }
        static UIElement Empty(bool gone)
        {
            var t = Ui.T(gone ? "The weather can't be reached" : "Getting the weather\u2026", 14, null, true); var row = new DockPanel(); var g = new Glyph(gone ? "offline" : "partly", 30); DockPanel.SetDock(g, System.Windows.Controls.Dock.Left); row.Children.Add(g); var words = Ui.Col(t); words.VerticalAlignment = VerticalAlignment.Center; words.Margin = new Thickness(16, 0, 0, 0);
            if (gone) { t = Ui.T("Check your internet connection. Halo keeps trying by itself.", 12, Ui.Dim, false).At(0, 3, 0, 0); words.Children.Add(t); } row.Children.Add(words); var c = Box(row, 16, 0, 14, 0); c.Height = 80; return c;
        }

        // ---- the next 24 hours
        static UIElement Hours(SkyData d, bool draw)
        {
            List<SkyHour> l = Forecast.Next(d); if (l.Count < 3) return null; var s = new HourStrip(l, d, Wide, draw && !App.Preview && Config.Now.AnimationMs > 0); var c = Box(s, 0, 10, 0, 8); return c;
        }

        // ---- the week
        internal static Color Heat(double t)
        {
            double[] at = { -8, 2, 10, 17, 24, 32 }; Color[] c = { Color.FromRgb(150, 160, 255), Color.FromRgb(120, 180, 255), Color.FromRgb(125, 215, 215), Color.FromRgb(190, 224, 140), Color.FromRgb(255, 206, 110), Color.FromRgb(255, 128, 96) };
            if (t <= at[0]) return c[0]; for (int i = 1; i < at.Length; i++) if (t <= at[i]) { double k = (t - at[i - 1]) / (at[i] - at[i - 1]); Color a = c[i - 1], b = c[i]; return Color.FromRgb((byte)(a.R + (b.R - a.R) * k), (byte)(a.G + (b.G - a.G) * k), (byte)(a.B + (b.B - a.B) * k)); } return c[c.Length - 1];
        }
        static TextBlock Put(Grid g, int col, TextBlock t, HorizontalAlignment h) { t.HorizontalAlignment = h; Grid.SetColumn(t, col); g.Children.Add(t); return t; }
        static UIElement Week(SkyData d)
        {
            List<SkyDay> l = Forecast.Week(d); if (l.Count == 0) return null; double lo = l.Min(x => x.Min), hi = Math.Max(l.Max(x => x.Max), lo + 1), full = 146; var p = new StackPanel(); DateTime today = d.Local.Date;
            foreach (SkyDay x in l)
            {
                var g = new Grid { Height = 27 }; foreach (double w in new[] { 58.0, 30, 48, 36, full + 20, 36 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w) });
                Put(g, 0, Ui.T(x.D == today ? "Today" : x.D.ToString("ddd", CultureInfo.InvariantCulture), 13, null, x.D == today), HorizontalAlignment.Left); if (x.Code >= 0) { var i = new Glyph(Forecast.Icon(x.Code, true), 17); Grid.SetColumn(i, 1); g.Children.Add(i); }
                if (x.Chance >= 10) Put(g, 2, Ui.T(Forecast.Whole(x.Chance) + "%", 11.5, Wet, false), HorizontalAlignment.Right); Put(g, 3, Ui.T(Forecast.Deg(x.Min), 13, Ui.Dim, false), HorizontalAlignment.Right); Put(g, 5, Ui.T(Forecast.Deg(x.Max), 13, null, true), HorizontalAlignment.Right);
                double a = (x.Min - lo) / (hi - lo) * full, b = Math.Max(a + 6, (x.Max - lo) / (hi - lo) * full); if (b > full) { a -= b - full; b = full; }
                var bar = new Grid { Width = full, Height = 5, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; bar.Children.Add(new Border { CornerRadius = new CornerRadius(2.5), Background = Ui.Faint });
                bar.Children.Add(new Border { CornerRadius = new CornerRadius(2.5), HorizontalAlignment = HorizontalAlignment.Left, Width = b - a, Margin = new Thickness(a, 0, 0, 0), Background = Tints.Line(Heat(x.Min), Heat(x.Max), 0) }); Grid.SetColumn(bar, 4); g.Children.Add(bar);
                g.ToolTip = (x.Code < 0 ? "" : Forecast.Words(x.Code)) + (x.Rain > 0.05 ? (x.Code < 0 ? "" : ", ") + Mm(x.Rain) + " mm of rain" : ""); if ((string)g.ToolTip == "") g.ToolTip = null; g.Background = Ui.Clear; p.Children.Add(g);
            }
            return Box(p, 14, 6, 14, 6);
        }
        static string Mm(double v) { return double.IsNaN(v) ? "\u2013" : v.ToString(v < 10 ? "0.#" : "0", CultureInfo.InvariantCulture); }

        // ---- details
        static UIElement Facts(SkyData d, AirData air)
        {
            var g = new Grid { Margin = new Thickness(0, 0, 0, 8) }; for (int i = 0; i < 4; i++) g.ColumnDefinitions.Add(new ColumnDefinition()); g.RowDefinitions.Add(new RowDefinition()); g.RowDefinitions.Add(new RowDefinition()); DateTime n = d.Local; List<SkyHour> next = Forecast.Next(d); SkyHour h = next.Count > 0 ? next[0] : null; List<SkyDay> w = Forecast.Week(d); SkyDay day = w.Count > 0 && w[0].D == n.Date ? w[0] : d.Days.Find(x => x.D == n.Date); double no = double.NaN;
            string from = Forecast.Compass(d.Dir); var arrow = double.IsNaN(d.Dir) ? null : new Needle(d.Dir);
            Cell(g, 0, "Wind", Forecast.Whole(d.Wind), "km/h", double.IsNaN(d.Gust) ? from : "Gusts " + Forecast.Whole(d.Gust), new Scale(d.Wind / 100, d.Gust / 100, Blue), arrow, "Wind from the " + (from == "" ? "\u2013" : from));
            Cell(g, 1, "Humidity", Forecast.Whole(d.Humid), "%", double.IsNaN(d.Humid) ? "" : d.Humid < 30 ? "Dry" : d.Humid < 61 ? "Comfortable" : d.Humid < 81 ? "Humid" : "Very humid", new Scale(d.Humid / 100, no, Blue), null, null);
            double uv = h == null ? no : h.Uv, top = day == null ? no : day.Uv; Cell(g, 2, "UV index", Forecast.Whole(uv), "", double.IsNaN(top) ? Uv(uv) : "Max " + Forecast.Whole(top) + " today", new Scale(uv / 11, true, Color.FromRgb(140, 215, 140), Color.FromRgb(255, 206, 110), Color.FromRgb(255, 120, 96)), null, double.IsNaN(top) ? null : "Strongest today: " + Uv(top).ToLowerInvariant());
            double q = air == null ? no : air.Index; Cell(g, 3, "Air quality", Forecast.Whole(q), "", double.IsNaN(q) ? (air == null ? "Not known yet" : "") : q <= 20 ? "Good" : q <= 40 ? "Fair" : q <= 60 ? "Moderate" : q <= 80 ? "Poor" : q <= 100 ? "Very poor" : "Extremely poor", new Scale(q / 100, true, Color.FromRgb(110, 210, 170), Color.FromRgb(255, 206, 110), Color.FromRgb(230, 100, 120)), null, "European index: 0 to 20 is good, above 80 is very poor" + (air == null || double.IsNaN(air.Fine) ? "" : "\nFine dust (PM2.5): " + Mm(air.Fine) + " \u00B5g/m\u00B3"));
            double rain = day == null ? no : day.Rain, ch = day == null ? no : day.Chance; Cell(g, 4, "Rain today", Mm(rain), "mm", double.IsNaN(ch) ? "" : Forecast.Whole(ch) + "% chance", new Scale(ch / 100, no, Blue), null, null);
            SkyHour late = next.Count > 3 ? next[3] : null; double turn = h == null || late == null ? no : late.Press - h.Press; Cell(g, 5, "Pressure", Forecast.Whole(d.Press), "hPa", double.IsNaN(turn) ? "" : turn > 0.8 ? "Rising" : turn < -0.8 ? "Falling" : "Steady", new Scale((d.Press - 970) / 80, true, Color.FromRgb(150, 160, 255), Color.FromRgb(200, 210, 235), Color.FromRgb(255, 206, 150)), null, "The next three hours");
            double v = h == null ? no : h.Vis / 1000; Cell(g, 6, "Visibility", double.IsNaN(v) ? "\u2013" : v < 10 ? Mm(v) : Forecast.Whole(v), "km", double.IsNaN(v) ? "" : v < 1 ? "Fog" : v < 4 ? "Poor" : v < 10 ? "Moderate" : v < 20 ? "Good" : "Very good", new Scale(v / 30, no, Blue), null, null);
            var sun = new StackPanel(); sun.Children.Add(Ui.T("Sun", 11.5, Ui.Dim, false)); bool ok = day != null && day.Sun; sun.Children.Add(new SunArc(ok ? (n - day.Rise).TotalMinutes / (day.Set - day.Rise).TotalMinutes : double.NaN)); var times = new Grid { Margin = new Thickness(0, 4, 0, 0) };
            if (ok) { var a = Ui.T(day.Rise.ToString("HH:mm"), 11, null, false); a.HorizontalAlignment = HorizontalAlignment.Left; var b = Ui.T(day.Set.ToString("HH:mm"), 11, null, false); b.HorizontalAlignment = HorizontalAlignment.Right; times.Children.Add(a); times.Children.Add(b); } else times.Children.Add(Ui.T("No sunrise", 11, Ui.Dim, false)); sun.Children.Add(times);
            Tile(g, 7, sun, !ok ? null : "Sunrise " + day.Rise.ToString("HH:mm") + ", sunset " + day.Set.ToString("HH:mm")); return g;
        }
        static string Uv(double v) { return double.IsNaN(v) ? "" : v < 2.5 ? "Low" : v < 5.5 ? "Moderate" : v < 7.5 ? "High" : v < 10.5 ? "Very high" : "Extreme"; }
        static void Tile(Grid g, int i, UIElement c, string tip) { var b = new Border { Child = c, Height = 82, Background = Ui.Faint, CornerRadius = new CornerRadius(11), Padding = new Thickness(10, 9, 10, 0), ToolTip = tip, Margin = new Thickness(i % 4 * 2, i / 4 * 8, 6 - i % 4 * 2, 0) }; Grid.SetColumn(b, i % 4); Grid.SetRow(b, i / 4); g.Children.Add(b); }
        static void Cell(Grid g, int i, string name, string value, string unit, string sub, FrameworkElement scale, FrameworkElement corner, string tip)
        {
            var top = new Grid(); top.Children.Add(Ui.T(name, 11.5, Ui.Dim, false)); if (corner != null) { corner.HorizontalAlignment = HorizontalAlignment.Right; top.Children.Add(corner); } bool none = value == "\u2013"; var v = Ui.T(value, 17, none ? Ui.Dim : null, true); var row = Ui.Row(v); if (unit != "" && !none) { var u = Ui.T(unit, 11, Ui.Dim, false).At(3, 4, 0, 0); row.Children.Add(u); }
            Tile(g, i, Ui.Col(top, row.At(0, 1, 0, 0), Ui.T(sub, 11, Ui.B(185, 255, 255, 255), false), scale.At(0, 5, 0, 0)), tip);
        }

        // ---- the news
        UIElement News(NewsSet n, bool off)
        {
            rows.Clear(); var p = new StackPanel { Margin = new Thickness(0, 4, 0, 0) }; if (newsAge.Parent != null) ((Panel)newsAge.Parent).Children.Remove(newsAge); DockPanel.SetDock(newsAge, System.Windows.Controls.Dock.Right); var head = new DockPanel { Margin = new Thickness(4, 0, 4, 6) }; head.Children.Add(newsAge); head.Children.Add(Ui.T("News around " + Config.Now.City, 14, null, true)); p.Children.Add(head);
            if (n == null || n.Items.Count == 0)
            {
                var t = Ui.T(n != null ? "There is no recent news for this place." : off ? "The news can't be reached right now. Press refresh to try again." : "Looking for the latest headlines\u2026", 12.5, Ui.Dim, false); t.TextWrapping = TextWrapping.Wrap; var c = Box(t, 14, 12, 14, 12); if (n == null && !off) { t.VerticalAlignment = VerticalAlignment.Top; c.Height = 330; } p.Children.Add(c); return p;   // while waiting it already has about its final size
            }
            var l = new StackPanel(); Action<NewsItem> add = i =>
            {
                var t = Ui.T(i.Title, 13, null, false); t.TextWrapping = TextWrapping.Wrap; t.LineHeight = 17.5; t.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; t.MaxHeight = 35.5; var by = Ui.T("", 11.5, Ui.Dim, false).At(0, 2, 0, 0); rows.Add(new KeyValuePair<TextBlock, NewsItem>(by, i));
                var b = Ui.Button(Ui.Col(t, by), delegate { Forecast.Open(i.Link); }, null); b.Padding = new Thickness(12, 7, 12, 8); b.CornerRadius = new CornerRadius(9); b.Cursor = Cursors.Hand; l.Children.Add(b);
            };
            foreach (NewsItem x in n.Items.Take(8)) add(x); if (n.Items.Count > 8) Dispatcher.BeginInvoke(new Action(delegate { if (shownNews != n) return; foreach (NewsItem x in n.Items.Skip(8)) add(x); Ages(); }), DispatcherPriority.Background);   // the ones further down come a moment later, so the panel opens at once
            p.Children.Add(Box(l, 4, 4, 4, 4)); return p;
        }

        // A thin scale: filled up to a value (with a fainter part up to a second one), or a colour range with a marker.
        class Scale : FrameworkElement
        {
            readonly double a, b; readonly bool mark; readonly Color[] c;
            public Scale(double v, double more, Color k) { a = v; b = more; c = new[] { k }; Height = 6; }
            public Scale(double v, bool marker, params Color[] k) { a = v; b = double.NaN; mark = marker; c = k; Height = 6; }
            protected override void OnRender(DrawingContext d)
            {
                double w = ActualWidth, x = Ui.Clamp(a, 0, 1) * w; if (!mark || double.IsNaN(a)) d.DrawRoundedRectangle(Ui.Faint, null, new Rect(0, 1, w, 4), 2, 2); if (double.IsNaN(a)) return;
                if (mark)
                {
                    var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0), Opacity = 0.75 }; for (int i = 0; i < c.Length; i++) g.GradientStops.Add(new GradientStop(c[i], i / (double)(c.Length - 1))); g.Freeze(); d.DrawRoundedRectangle(g, null, new Rect(0, 1, w, 4), 2, 2);
                    x = Ui.Clamp(x, 3, w - 3); d.DrawEllipse(Ui.B(255, 40, 42, 54), null, new Point(x, 3), 4.4, 4.4); d.DrawEllipse(Brushes.White, null, new Point(x, 3), 3, 3); return;
                }
                if (b > a) d.DrawRoundedRectangle(Tints.Flat(Tints.Alpha(c[0], 90)), null, new Rect(0, 1, Math.Max(4, Ui.Clamp(b, 0, 1) * w), 4), 2, 2); if (x > 0.5) d.DrawRoundedRectangle(Tints.Flat(c[0]), null, new Rect(0, 1, Math.Max(4, x), 4), 2, 2);
            }
        }
        // Points to where the wind goes.
        class Needle : FrameworkElement
        {
            static readonly Geometry Shape = Make(); readonly double turn; static Geometry Make() { var g = Geometry.Parse("M8,1.6 L12.4,13.6 L8,10.9 L3.6,13.6 Z"); g.Freeze(); return g; }
            public Needle(double from) { turn = from + 180; Width = Height = 14; VerticalAlignment = VerticalAlignment.Center; }
            protected override void OnRender(DrawingContext d) { d.PushTransform(new ScaleTransform(14 / 16.0, 14 / 16.0)); d.PushTransform(new RotateTransform(turn, 8, 8)); d.DrawGeometry(Tints.Flat(Blue), null, Shape); d.Pop(); d.Pop(); }
        }
        // The path of the sun: how far along is the day?
        class SunArc : FrameworkElement
        {
            readonly double at; public SunArc(double k) { at = k; Height = 32; Margin = new Thickness(0, 4, 0, 0); }
            protected override void OnRender(DrawingContext d)
            {
                double w = ActualWidth, h = 31, r = w / 2 - 3, y = h - 5; Func<double, Point> p = k => new Point(w / 2 - r * Math.Cos(k * Math.PI), y - (y - 4) * Math.Sin(k * Math.PI));
                Action<double, Brush> arc = (to, b) => { var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(p(0), false, false); for (int i = 1; i <= 40; i++) c.LineTo(p(to * i / 40), true, true); } g.Freeze(); d.DrawGeometry(null, new Pen(b, 1.8) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, g); };
                d.DrawLine(new Pen(Ui.Faint, 1), new Point(0, y + 0.5), new Point(w, y + 0.5)); arc(1, Ui.Hover); if (double.IsNaN(at) || at <= 0 || at >= 1) return;
                arc(at, Tints.Flat(Color.FromRgb(255, 206, 120))); d.DrawEllipse(Ui.B(70, 255, 206, 120), null, p(at), 6, 6); d.DrawEllipse(Tints.Flat(Color.FromRgb(255, 222, 160)), null, p(at), 3.4, 3.4);
            }
        }

        // Temperature as one smooth line, the chance of rain as small bars. Wider than the panel: the wheel moves it sideways.
        class HourStrip : Border
        {
            const double Col = 45, High = 130, Pad = 6; readonly TranslateTransform at = new TranslateTransform(); double goal; readonly double most; static readonly Brush[] masks = { Side(false, true), Side(true, true), Side(true, false) };
            static Brush Side(bool l, bool r) { var g = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(0, 0), EndPoint = new Point(Wide, 0) }; g.GradientStops.Add(new GradientStop(l ? Colors.Transparent : Colors.Black, 0.01)); g.GradientStops.Add(new GradientStop(Colors.Black, 0.08)); g.GradientStops.Add(new GradientStop(Colors.Black, 0.92)); g.GradientStops.Add(new GradientStop(r ? Colors.Transparent : Colors.Black, 0.99)); g.Freeze(); return g; }
            public HourStrip(List<SkyHour> l, SkyData d, double wide, bool draw)
            {
                double full = Pad * 2 + l.Count * Col; most = Math.Max(0, full - wide); var c = new Canvas { Width = full, Height = High, RenderTransform = at, HorizontalAlignment = HorizontalAlignment.Left }; Height = High; ClipToBounds = true; Background = Ui.Clear; Child = c; if (most > 0) OpacityMask = masks[0];
                double[] t = l.Select(x => x.Temp).ToArray(); if (!double.IsNaN(d.Temp)) t[0] = d.Temp; double lo = t.Min(), hi = t.Max(), span = Math.Max(4, hi - lo), mid = (hi + lo) / 2; var p = new Point[l.Count]; for (int i = 0; i < p.Length; i++) p[i] = new Point(Pad + Col * (i + 0.5), 75 - (t[i] - mid) / span * 34);
                var line = new Curve(p, mid + span / 2, mid - span / 2) { Width = full, Height = High }; c.Children.Add(line); c.Children.Add(new Marks(l, p, t) { Width = full, Height = High });
                for (int i = 0; i < l.Count; i++) { var g = new Glyph(i == 0 ? Forecast.Icon(d.Code, d.Day) : Forecast.Icon(l[i].Code, l[i].Day), 17); Canvas.SetLeft(g, Math.Round(p[i].X - 8.5)); Canvas.SetTop(g, 18); c.Children.Add(g); }
                MouseWheel += delegate(object s, MouseWheelEventArgs e) { double to = Ui.Clamp(goal + e.Delta / 120.0 * Col * 3, -most, 0); if (to == goal) return; e.Handled = true; goal = to; OpacityMask = masks[to > -1 ? 0 : to < 1 - most ? 2 : 1]; if (Config.Now.AnimationMs == 0) at.X = to; else at.BeginAnimation(TranslateTransform.XProperty, Ui.Ease(to, 320)); };   // at its end the panel itself scrolls on
                if (!draw) return; var clip = new RectangleGeometry(new Rect(0, 0, full, High)); line.Clip = clip; var a = new RectAnimation(new Rect(0, 0, 10, High), new Rect(0, 0, wide + 40, High), Ui.Ms(620)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }, FillBehavior = FillBehavior.Stop }; a.Completed += delegate { line.Clip = null; }; clip.BeginAnimation(RectangleGeometry.RectProperty, a);
            }
            class Curve : FrameworkElement
            {
                readonly Point[] p; readonly double hot, cold; public Curve(Point[] at, double hi, double lo) { p = at; hot = hi; cold = lo; IsHitTestVisible = false; }
                protected override void OnRender(DrawingContext d)
                {
                    int n = p.Length; var m = new double[n]; var k = new double[n - 1]; for (int i = 0; i < n - 1; i++) k[i] = (p[i + 1].Y - p[i].Y) / Col; m[0] = k[0]; m[n - 1] = k[n - 2]; for (int i = 1; i < n - 1; i++) m[i] = k[i - 1] * k[i] <= 0 ? 0 : 2 * k[i - 1] * k[i] / (k[i - 1] + k[i]);   // never swings past a real value
                    Func<bool, Geometry> make = area =>
                    {
                        var g = new StreamGeometry(); using (var c = g.Open()) { Point a = new Point(p[0].X - Col / 2 - Pad, p[0].Y), z = new Point(p[n - 1].X + Col / 2 + Pad, p[n - 1].Y); c.BeginFigure(area ? new Point(a.X, 112) : a, area, false); c.LineTo(a, !area, true); c.LineTo(p[0], !area, true); for (int i = 0; i < n - 1; i++) c.BezierTo(new Point(p[i].X + Col / 3, p[i].Y + m[i] * Col / 3), new Point(p[i + 1].X - Col / 3, p[i + 1].Y - m[i + 1] * Col / 3), p[i + 1], !area, true); c.LineTo(z, !area, true); if (area) c.LineTo(new Point(z.X, 112), false, true); } g.Freeze(); return g;
                    };
                    var s = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(0, 58), EndPoint = new Point(0, 92) }; for (int i = 0; i <= 4; i++) s.GradientStops.Add(new GradientStop(Heat(hot + (cold - hot) * i / 4), i / 4.0)); s.Freeze(); Color h = Heat((hot + cold) / 2);
                    var f = new LinearGradientBrush(Tints.Alpha(h, 70), Tints.Alpha(h, 0), new Point(0, 58), new Point(0, 110)) { MappingMode = BrushMappingMode.Absolute }; f.Freeze(); d.DrawGeometry(f, null, make(true)); d.DrawGeometry(null, new Pen(s, 2.2) { LineJoin = PenLineJoin.Round }, make(false)); d.DrawEllipse(Ui.B(255, 40, 42, 54), null, p[0], 5.5, 5.5); d.DrawEllipse(Brushes.White, null, p[0], 3.6, 3.6);
                }
            }
            class Marks : FrameworkElement
            {
                readonly List<SkyHour> l; readonly Point[] p; readonly double[] t; public Marks(List<SkyHour> a, Point[] b, double[] c) { l = a; p = b; t = c; IsHitTestVisible = false; }
                static void Text(DrawingContext d, string s, double size, Brush b, bool bold, double x, double y, double shift) { var f = new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(Ui.Font, FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal), size, b, null, TextFormattingMode.Display); d.DrawText(f, new Point(Math.Round(x - f.Width / 2 + shift), y)); }
                protected override void OnRender(DrawingContext d)
                {
                    for (int i = 0; i < l.Count; i++)
                    {
                        double x = p[i].X; bool turn = i > 0 && l[i].T.Hour == 0; Text(d, i == 0 ? "Now" : turn ? l[i].T.ToString("ddd", CultureInfo.InvariantCulture) : l[i].T.ToString("HH:mm", CultureInfo.InvariantCulture), 11, i == 0 || turn ? Ui.White : Ui.Dim, i == 0 || turn, x, 0, 0);
                        Text(d, Forecast.Deg(t[i]), 13, Ui.White, true, x, Math.Round(p[i].Y - 21), 2); double c = l[i].Chance; if (!(c >= 5)) continue;
                        double h = Math.Max(3, Ui.Clamp(c / 100, 0, 1) * 20); d.DrawRoundedRectangle(Ui.B((byte)(110 + 1.2 * Ui.Clamp(c, 0, 100)), 124, 178, 255), null, new Rect(Math.Round(x) - 4, 114 - h, 8, h), 2.5, 2.5); if (c >= 15) Text(d, Forecast.Whole(c) + "%", 10.5, Wet, false, x, 116, 0);
                    }
                }
            }
        }
    }
}

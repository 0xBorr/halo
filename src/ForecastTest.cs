using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace Halo
{
    // Pictures and checks for --preview, with made-up weather and made-up headlines. Only "weather-live" uses the internet.
    static class ForecastTest
    {
        static readonly DateTime Noon = new DateTime(2026, 5, 14, 11, 20, 0, DateTimeKind.Utc);
        static string N(double v) { return double.IsNaN(v) ? "null" : v.ToString("0.##", CultureInfo.InvariantCulture); }
        static string List(int n, Func<int, string> f) { return "[" + string.Join(",", Enumerable.Range(0, n).Select(f)) + "]"; }
        static string Json(int code, bool day, double warm)
        {
            DateTime z = Noon.AddHours(2).Date; Func<int, double> temp = i => warm + 5 * Math.Sin((i % 24 - 9) / 24.0 * 2 * Math.PI) + 1.5 * Math.Sin(i / 9.0), wet = i => Math.Max(0, 85 * Math.Sin((i - 14) / 9.0) - 12);
            int[] codes = { 2, 61, 3, 0, 95, 73, 45 }; Func<int, string> q = i => "\"" + z.AddHours(i).ToString("yyyy-MM-dd'T'HH:mm") + "\"", d = i => "\"" + z.AddDays(i).ToString("yyyy-MM-dd") + "\"";
            return "{\"utc_offset_seconds\":7200,\"current\":{\"time\":\"x\",\"temperature_2m\":" + N(warm + 3) + ",\"apparent_temperature\":" + N(warm + 1.4) + ",\"relative_humidity_2m\":64,\"is_day\":" + (day ? 1 : 0) + ",\"weather_code\":" + code + ",\"pressure_msl\":1016.4,\"wind_speed_10m\":18.4,\"wind_direction_10m\":255,\"wind_gusts_10m\":38.9},"
                + "\"hourly\":{\"time\":" + List(168, q) + ",\"temperature_2m\":" + List(168, i => N(temp(i))) + ",\"precipitation_probability\":" + List(168, i => N(Math.Round(wet(i)))) + ",\"precipitation\":" + List(168, i => N(wet(i) / 60)) + ",\"weather_code\":" + List(168, i => (wet(i) > 30 ? 61 : i % 24 > 19 ? 0 : i % 5 == 0 ? 3 : 1).ToString()) + ",\"is_day\":" + List(168, i => i % 24 > 5 && i % 24 < 22 ? "1" : "0") + ",\"visibility\":" + List(168, i => "24140") + ",\"uv_index\":" + List(168, i => N(Math.Max(0, 6 * Math.Sin((i % 24 - 6) / 15.0 * Math.PI)))) + ",\"pressure_msl\":" + List(168, i => N(1016 + i * 0.4)) + "},"
                + "\"daily\":{\"time\":" + List(7, d) + ",\"weather_code\":" + List(7, i => codes[i].ToString()) + ",\"temperature_2m_max\":" + List(7, i => N(warm + 5 + 4 * Math.Sin(i * 1.3))) + ",\"temperature_2m_min\":" + List(7, i => N(warm - 5 + 3 * Math.Sin(i * 0.9))) + ",\"sunrise\":" + List(7, i => "\"" + z.AddDays(i).AddMinutes(350).ToString("yyyy-MM-dd'T'HH:mm") + "\"") + ",\"sunset\":" + List(7, i => "\"" + z.AddDays(i).AddMinutes(1290).ToString("yyyy-MM-dd'T'HH:mm") + "\"") + ",\"uv_index_max\":[6.1,3,4,5,2,1,4],\"precipitation_sum\":[2.4,7.1,0,0,12.6,3,0.4],\"precipitation_probability_max\":[73,88,5,0,95,60,20]}}";
        }
        static Dictionary<string, object> Obj(string s) { return (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(s); }
        static string Item(string title, string link, DateTime when, string source) { return "<item><title>" + title + "</title><link>" + link + "</link><pubDate>" + when.ToString("r") + "</pubDate><description>&lt;b&gt;not used&lt;/b&gt;</description>" + (source == null ? "" : "<source url=\"https://paper.example\">" + source + "</source>") + "</item>"; }
        static string Feed(string items) { return "<?xml version=\"1.0\" encoding=\"UTF-8\"?><rss version=\"2.0\"><channel><title>Feed</title><link>https://feed.example.com</link>" + items + "</channel></rss>"; }
        static List<NewsItem> Parse(string s) { return Headlines.Parse(new MemoryStream(Encoding.UTF8.GetBytes(s))); }
        static string Sample()
        {
            string[] t = { "New footbridge over the old harbour opens this weekend", "City council approves plan for more trees and less traffic in the centre, with a trial in three streets that starts right after the summer holidays and lasts a year", "Library stays open later on weekdays", "Local bakery wins national prize for its rye bread", "Roadworks on the ring road finish two weeks early", "Museum shows unknown drawings found in an attic", "Swimming pool closed for maintenance until June", "Night market returns to the main square", "Volunteers plant four hundred oaks along the river", "Tram line 2 runs again after repairs" }; string[] p = { "Harbour Post", "City Courier", "Northside News", "The Daily Example", "Radio 105" };
            var b = new StringBuilder(); for (int i = 0; i < t.Length; i++) b.Append(Item(t[i] + " - " + p[i % 5], "https://news.example.com/a/" + i, Noon.AddMinutes(-9 - i * i * 47), p[i % 5])); return Feed(b.ToString());
        }
        static void Fill(int code, bool day, double warm)
        {
            Forecast.At = Noon; var d = Forecast.Read(Obj(Json(code, day, warm))); d.Key = Forecast.Url(); d.Taken = Noon.AddMinutes(-4); Forecast.Sky = d; Forecast.SkyFailed = Forecast.NewsFailed = false; Forecast.Air = new AirData { Key = Forecast.Here, Taken = Noon, Index = 34, Fine = 8.2 };
            Forecast.News = new NewsSet { Key = Forecast.Here, From = "Google News", Taken = Noon, Items = Headlines.Tidy(Parse(Sample())) };
        }
        static void Clear() { Forecast.At = null; Forecast.Sky = null; Forecast.Air = null; Forecast.News = null; Forecast.SkyFailed = Forecast.NewsFailed = false; }
        static void Pose(Action a) { Config had = Config.Now; try { Config.Now = new Config { Accent = had.Accent, City = "Exampleton", Lat = 10, Lon = 20, BarHeight = had.BarHeight, AnimationMs = had.AnimationMs }; a(); } finally { Clear(); Config.Now = had; } }

        public static Dictionary<string, Action> All(Bar b)
        {
            return new Dictionary<string, Action> {
                { "weather", () => Pose(delegate { Fill(2, true, 14); Forecast.Show(b, 0, "weather", 0); }) },
                { "weather-full", () => Pose(delegate { Fill(61, false, -2); Forecast.Show(b, 0, "weather-full", 1240); }) },
                { "weather-small", () => Pose(delegate { Fill(0, true, 27); Forecast.Show(b, 0, "weather-small", 640); }) },
                { "weather-old", () => Pose(delegate { Fill(2, true, 14); Forecast.Sky.Taken = Noon.AddHours(-3); Forecast.SkyFailed = Forecast.NewsFailed = true; Forecast.Air = null; Forecast.News = null; Forecast.Show(b, 0, "weather-old", 0); }) },
                { "weather-wait", () => Pose(delegate { Forecast.Show(b, 0, "weather-wait", 0); }) },
                { "weather-offline", () => Pose(delegate { Forecast.SkyFailed = Forecast.NewsFailed = true; Forecast.Show(b, 0, "weather-offline", 0); }) },
                { "weather-check", () => Pose(delegate { Check(Path.Combine(App.outDir, "weather-check.txt")); }) },
                { "weather-live", () => Live(b) } };
        }

        static void Check(string file)
        {
            var o = new StringBuilder(); int bad = 0, n = 0; Action<string, bool, object> say = (what, ok, got) => { n++; if (!ok) bad++; o.AppendLine((ok ? "ok    " : "FAIL  ") + what + (ok ? "" : "  got: " + got)); }; Func<Action, string> error = a => { try { a(); return ""; } catch (Exception e) { return e.GetType().Name; } };
            Forecast.At = Noon;
            // weather
            SkyData d = Forecast.Read(Obj(Json(2, true, 14))); var h = Forecast.Next(d); say("current temperature", d.Temp == 17, d.Temp); say("city clock", d.Local == Noon.AddHours(2), d.Local); say("25 hours from the running hour", h.Count == 25 && h[0].T.Hour == 13, h.Count + " from " + h[0].T); say("7 days from today", Forecast.Week(d).Count == 7 && Forecast.Week(d)[0].D == d.Local.Date, Forecast.Week(d).Count);
            say("night icons in the hours", h.Where(x => x.Code == 0 && !x.Day).All(x => Forecast.Icon(x.Code, x.Day) == "moon") && h.Any(x => !x.Day), ""); say("sunrise read", d.Days[0].Sun && d.Days[0].Rise.Hour == 5, d.Days[0].Rise);
            say("clear: sun and moon", Forecast.Icon(0, true) == "sun" && Forecast.Icon(0, false) == "moon", ""); say("partly: day and night", Forecast.Icon(2, true) == "partly" && Forecast.Icon(2, false) == "cloud", ""); foreach (int k in new[] { 0, 1, 3, 45, 51, 61, 71, 80, 85, 95 }) say("code " + k + " day = the bar's icon", Forecast.Icon(k, true) == Glyph.Sky("1\u00B0 " + Forecast.Words(k)) || k < 3, Forecast.Icon(k, true) + "/" + Glyph.Sky("1\u00B0 " + Forecast.Words(k)));
            var hole = Forecast.Read(Obj("{\"current\":{\"temperature_2m\":3}}")); say("only a temperature", hole.Temp == 3 && double.IsNaN(hole.Wind) && hole.Hours.Count == 0 && Forecast.Week(hole).Count == 0, ""); say("no current weather is an error", error(() => Forecast.Read(Obj("{\"error\":true}"))) == "FormatException", "");
            var odd = Forecast.Read(Obj("{\"utc_offset_seconds\":\"x\",\"current\":{\"temperature_2m\":\"hot\",\"weather_code\":null},\"hourly\":{\"time\":[\"2026-05-14T11:00\",\"bad\",null],\"temperature_2m\":[null,4,5]},\"daily\":{\"time\":[\"2026-05-14\"],\"temperature_2m_max\":[],\"sunrise\":[null]}}")); say("wrong kinds and nulls are skipped", double.IsNaN(odd.Temp) && odd.Hours.Count == 0 && odd.Days.Count == 1 && !odd.Days[0].Sun, odd.Hours.Count); say("no is_day: from the sunset", !Forecast.Read(Obj(Json(0, true, 9).Replace("\"is_day\"", "\"gone\""))).Hours[23].Day, "");
            var polar = Forecast.Read(Obj("{\"current\":{\"temperature_2m\":-9},\"daily\":{\"time\":[\"2026-05-14\"],\"temperature_2m_max\":[-5],\"temperature_2m_min\":[-9],\"sunrise\":[\"1970-01-01T00:00\"],\"sunset\":[\"1970-01-01T00:00\"]}}")); say("no sunrise near the pole", !polar.Days[0].Sun, "");
            foreach (var x in new[] { hole, odd, polar }) { x.Key = Forecast.Url(); Forecast.Sky = x; say("the panel can draw it", error(() => new ForecastView(800)) == "", error(() => new ForecastView(800))); } Forecast.Sky = null;
            say("degrees", Forecast.Deg(-0.3) == "0\u00B0" && Forecast.Deg(double.NaN) == "\u2013" && Forecast.Deg(-4.6) == "\u22125\u00B0", Forecast.Deg(-4.6)); say("compass", Forecast.Compass(0) == "N" && Forecast.Compass(359) == "N" && Forecast.Compass(255) == "W" && Forecast.Compass(225) == "SW", ""); say("air", Forecast.ReadAir(Obj("{\"current\":{\"european_aqi\":24}}")).Index == 24 && double.IsNaN(Forecast.ReadAir(Obj("{}")).Index), "");
            // ages
            Action<double, string> age = (m, s) => say("age " + s, Forecast.Ago(Noon.AddMinutes(-m)) == s, Forecast.Ago(Noon.AddMinutes(-m))); age(0, "just now"); age(12, "12 min ago"); age(59.9, "59 min ago"); age(185, "3 h ago"); age(1500, "yesterday"); age(4400, "3 days ago"); say("age unknown", Forecast.Ago(DateTime.MinValue) == "", ""); say("a date in the future or without sense is unknown", Headlines.Date(Noon.AddDays(3).ToString("r")) == DateTime.MinValue && Headlines.Date("soon") == DateTime.MinValue, ""); say("time zones", Headlines.Date("Thu, 14 May 2026 12:00:00 +0200") == new DateTime(2026, 5, 14, 10, 0, 0), "");
            // feeds
            var l = Parse(Sample()); say("10 items", l.Count == 10, l.Count); say("source taken off the title", l[0].Title == "New footbridge over the old harbour opens this weekend" && l[0].Source == "Harbour Post", l[0].Title);
            string A = "https://a.example.com/1"; say("missing fields", Parse(Feed("<item/><item></item><item><title>No link</title></item><item><link>" + A + "</link></item><item><title>Fine</title><link>" + A + "</link></item>")).Count == 1, ""); var bare = Parse(Feed("<item><title>Fine</title><link>https://www.a.example.com/1</link></item>"))[0]; say("no source, no date", bare.Source == "a.example.com" && bare.When == DateTime.MinValue, bare.Source);
            say("broken off halfway keeps the first items", Parse(Sample().Substring(0, Sample().Length / 2)).Count >= 3, ""); say("not a feed", Parse("<html><body>Sorry</body></html>").Count == 0, ""); say("not XML", error(() => Parse("Sorry...")) == "XmlException", ""); say("empty", error(() => Parse("")) == "XmlException", "");
            say("document types refused (entity bomb)", error(() => Parse("<!DOCTYPE lolz [<!ENTITY a \"ha\"><!ENTITY b \"&a;&a;&a;\">]><rss><channel><item><title>&b;</title><link>" + A + "</link></item></channel></rss>")) == "XmlException", ""); say("external entity refused", error(() => Parse("<!DOCTYPE x [<!ENTITY f SYSTEM \"file:///c:/windows/win.ini\">]><rss><channel><item><title>&f;</title><link>" + A + "</link></item></channel></rss>")) == "XmlException", "");
            say("very deep nesting", error(() => Parse(Feed("<item><title>" + string.Concat(Enumerable.Repeat("<b>", 20000))))) == "XmlException", ""); say("too large", error(() => Headlines.Parse(new MemoryStream(Encoding.UTF8.GetBytes(Feed("<x>" + new string('a', 3100000) + "</x>"))))) == "XmlException", ""); say("download limit", error(() => Forecast.Limited(new MemoryStream(new byte[5000]), 4000, () => false)) == "IOException" && error(() => Forecast.Limited(new MemoryStream(new byte[5000]), 9000, () => true)) == "TimeoutException", "");
            var html = Parse(Feed(Item("&lt;script&gt;x&lt;/script&gt; Tom &amp;amp; Jerry\n  \u202Eevil\u202C", A, Noon, "S")))[0]; say("markup and turning characters are plain text", html.Title == "<script>x</script> Tom & Jerry evil", html.Title); say("long titles are cut", Headlines.Clean(new string('a', 9000), 220).Length == 220, "");
            // links
            foreach (string s in new[] { "https://news.example.com/a?b=c", "http://news.example.com/x" }) say("link allowed " + s, Headlines.Link(s) != null, ""); foreach (string s in new[] { "file:///c:/windows/system32/calc.exe", "javascript:alert(1)", "ms-settings:privacy", "shell:AppsFolder\\x", "\\\\server\\share\\a.exe", "C:\\a.exe", "/relative", "https://user:pw@example.com/", "http://localhost/x", "http://127.0.0.1/x", "http://[::1]/", "https://example.com:8443/", "", null }) say("link refused " + s, Headlines.Link(s) == null, Headlines.Link(s));
            Uri bing = Headlines.Link("http://www.bing.com/news/apiclick.aspx?ref=x&url=https%3a%2f%2fwww.paper.example%2fa%2f&c=1"); say("Bing leads straight to the article", bing != null && bing.AbsoluteUri == "https://www.paper.example/a/", bing); say("Bing with a bad target", Headlines.Link("http://www.bing.com/news/apiclick.aspx?url=file%3a%2f%2f%2fc%3a%2fa.exe") == null, ""); say("quotes cannot leave the address", Headlines.Link("https://a.example.com/\" --x \"").AbsoluteUri.IndexOf('"') < 0, Headlines.Link("https://a.example.com/\" --x \""));
            // order and doubles
            var many = Parse(Feed(Item("Bridge closed after storm damage", A + "a", Noon.AddHours(-5), "One") + Item("Bridge closed after the storm damage", A + "b", Noon.AddHours(-2), "Two") + Item("Something else entirely", A + "c", Noon.AddHours(-1), "One") + Item("Something else, a second time", A + "c", Noon.AddHours(-3), "One") + Item("Undated story here", A + "d", Noon.AddYears(5), "One"))); var tidy = Headlines.Tidy(many); say("same story once, newest first, undated last", tidy.Count == 3 && tidy[0].Title.StartsWith("Something") && tidy[1].Source == "Two" && tidy[2].Title.StartsWith("Undated"), string.Join(" | ", tidy.Select(x => x.Title)));
            // editions
            Action<string, string, string, string> ed = (land, region, want, bing2) => { var p = Headlines.Edition("Bad \"X\" & Y", land, region); string u = Headlines.Near(p); say("edition " + land + " " + region, u.EndsWith("?" + want) && u.Contains("/Bad%20%22X%22%20%26%20Y?") && Headlines.Bing(p).EndsWith(bing2), u); }; ed("NL", "North Holland", "hl=nl&gl=NL&ceid=NL:nl", "setlang=nl&cc=NL"); ed("BE", "Wallonia", "hl=fr&gl=BE&ceid=BE:fr", "setlang=fr&cc=BE"); ed("BE", "Flanders", "hl=nl&gl=BE&ceid=BE:nl", "setlang=nl&cc=BE"); ed("GB", "England", "hl=en-GB&gl=GB&ceid=GB:en", "setlang=en&cc=GB"); ed("BR", "", "hl=pt-BR&gl=BR&ceid=BR:pt-419", "setlang=pt&cc=BR"); ed("MX", "", "hl=es-419&gl=MX&ceid=MX:es-419", "setlang=es&cc=MX"); ed("XX", "", "hl=en-US&gl=US&ceid=US:en", "setlang=en&cc=US"); say("no Google edition: Bing first", !Headlines.Edition("K", "DK", "").Google, "");
            var near = Headlines.Nearest(Obj("{\"results\":[{\"name\":\"A\",\"latitude\":10.1,\"longitude\":20,\"country_code\":\"NL\"},{\"name\":\"B\",\"latitude\":-30,\"longitude\":20,\"country_code\":\"ZA\"}]}"), -30.01, 20); say("the city nearest to the saved place", near != null && (string)near["name"] == "B", ""); say("no city found", Headlines.Nearest(Obj("{}"), 0, 0) == null, "");
            // keeping apart, and speed
            Fill(2, true, 14); Config.Now.Lat = 11; say("another city never shows the old one's data", Forecast.SkyHere == null && Forecast.AirHere == null && Forecast.NewsHere == null, ""); Config.Now.Lat = 10; say("back again", Forecast.SkyHere != null && Forecast.NewsHere != null, "");
            int ms = Config.Now.AnimationMs; Config.Now.AnimationMs = 0; var turn = new ForecastView(1000); turn.Measure(new System.Windows.Size(402, 2000)); turn.Arrange(new System.Windows.Rect(0, 0, 402, turn.DesiredSize.Height)); Func<System.Windows.DependencyObject, string, System.Windows.UIElement> seek = null; seek = (e, name) => { for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(e); i++) { var c = System.Windows.Media.VisualTreeHelper.GetChild(e, i); var y = c.GetType().Name == name ? (System.Windows.UIElement)c : seek(c, name); if (y != null) return y; } return null; };
            var strip = (System.Windows.Controls.Border)seek(turn, "HourStrip"); var body = (System.Windows.Controls.ScrollViewer)seek(turn, "SmoothScroll"); Func<double> slid = () => ((System.Windows.Media.TranslateTransform)strip.Child.RenderTransform).X; Action<int> wheel = v => { strip.RaiseEvent(new System.Windows.Input.MouseWheelEventArgs(System.Windows.Input.InputManager.Current.PrimaryMouseDevice, 0, v) { RoutedEvent = System.Windows.UIElement.MouseWheelEvent }); turn.UpdateLayout(); };
            wheel(-120); say("the wheel moves the hours, not the panel", slid() == -135 && body.VerticalOffset == 0, slid() + " / " + body.VerticalOffset); for (int i = 0; i < 9; i++) wheel(-120); say("at the last hour the panel scrolls on", Math.Abs(slid() - (402 - 12 - 25 * 45)) < 0.1 && body.VerticalOffset > 0, slid() + " / " + body.VerticalOffset); App.Shoot(turn, 402, turn.DesiredSize.Height, "weather-end"); Config.Now.AnimationMs = ms;
            Func<double> build = () => { var t = Stopwatch.StartNew(); var v = new ForecastView(1000); v.Measure(new System.Windows.Size(402, 2000)); v.Arrange(new System.Windows.Rect(0, 0, 402, v.DesiredSize.Height)); return t.Elapsed.TotalMilliseconds; }; double one = build(), two = Enumerable.Range(0, 15).Select(x => build()).OrderBy(x => x).ElementAt(7); o.AppendLine("build and lay out the panel: first " + N(one) + " ms, later " + N(two) + " ms"); var same = new ForecastView(1000); var k2 = Stopwatch.StartNew(); same.Update(false); o.AppendLine("update without news: " + N(k2.Elapsed.TotalMilliseconds) + " ms");
            o.Insert(0, (bad == 0 ? "ALL OK" : bad + " FAILED") + " (" + n + " checks)\r\n\r\n"); File.WriteAllText(file, o.ToString());
        }

        // One real question to every service, for the city in halo.json.
        static void Live(Bar b)
        {
            if (Config.Now.City == "") return; var o = new StringBuilder(); Clear(); Action<string, Func<string>> ask = (what, f) => { var t = Stopwatch.StartNew(); string r; try { r = f(); } catch (Exception e) { r = "ERROR " + e.Message; } o.AppendLine(what + " (" + t.ElapsedMilliseconds + " ms): " + r); };
            ask("weather", () => { var d = Forecast.LiveSky(); d.Key = Forecast.Url(); Forecast.Sky = d; return Forecast.Deg(d.Temp) + " " + Forecast.Words(d.Code) + ", " + Forecast.Next(d).Count + " hours, " + Forecast.Week(d).Count + " days"; }); ask("air", () => { var a = Forecast.LiveAir(); a.Key = Forecast.Here; Forecast.Air = a; return N(a.Index); });
            Headlines.Place p = null; ask("place", () => { p = Headlines.Find(Config.Now.City, Config.Now.Lat, Config.Now.Lon); return p.Name + ", " + p.Land + ", " + p.Lang; });
            ask("news", () => { var s = Headlines.Fetch(Config.Now.City, Config.Now.Lat, Config.Now.Lon); s.Key = Forecast.Here; Forecast.News = s; return s.From + ", " + s.Items.Count + " items\r\n" + string.Join("\r\n", s.Items.Select(x => "    " + Forecast.Ago(x.When) + " | " + x.Source + " | " + x.Title + " | " + x.Link.Host)); });
            if (p != null) ask("Bing on its own", () => { var l = Headlines.Tidy(Headlines.Parse(new MemoryStream(Forecast.Bytes(Headlines.Bing(p))))); return l.Count + " items\r\n" + string.Join("\r\n", l.Take(5).Select(x => "    " + Forecast.Ago(x.When) + " | " + x.Source + " | " + x.Title + " | " + x.Link.Host)); });
            File.WriteAllText(Path.Combine(App.outDir, "weather-live.txt"), o.ToString()); Forecast.Show(b, 0, "weather-live", 0); Clear();
        }
    }
}

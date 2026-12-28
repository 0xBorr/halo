using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq; using System.Net; using System.Text; using System.Text.RegularExpressions; using System.Threading.Tasks; using System.Web.Script.Serialization; using System.Windows; using System.Windows.Controls; using System.Windows.Media; using System.Windows.Media.Effects; using System.Windows.Threading;
namespace Halo
{
    public class LyricSet { public bool On { get; set; } public bool Desk { get; set; } public bool Pill { get; set; } public LyricSet() { Pill = true; } } public partial class Config { LyricSet lyric; public LyricSet Lyric { get { return lyric ?? (lyric = new LyricSet()); } set { lyric = value; } } }

    // The words of the song, in time. Off until you switch it on: then the title, the artist and the length go to lrclib.net, a free service without an account.
    static class Lyrics
    {
        internal class Words { public string Key; public List<KeyValuePair<double, string>> Lines = new List<KeyValuePair<double, string>>(); }
        static readonly Dictionary<string, Words> kept = new Dictionary<string, Words>(); static Words now; static string asked = ""; static DispatcherTimer beat; static int at = -2, users; static LyricSet S { get { return Config.Now.Lyric; } } public static event Action Changed;
        public static string Line { get { return Pick(at); } } public static string Next { get { return Pick(at + 1); } } public static bool Has { get { return now != null && now.Lines.Count > 0; } } public static bool Busy { get; private set; }
        static string Pick(int i) { return now == null || i < 0 || i >= now.Lines.Count ? "" : now.Lines[i].Value; }
        // How far the line of this moment has been sung, 0 to 1, and how many seconds until the next one that has words. A line is not stretched over a long pause after it.
        // The service knows when a line begins, not when each word is sung. So the light runs over the whole line at its beginning, and does not pretend to follow the voice.
        internal static double Length(string s, double gap) { return Math.Max(0.2, Math.Min(gap - 0.1, 0.35 + Math.Min(0.35, s.Length * 0.008))); }
        public static double Part { get { Words w = now; Track t = Media.Now; if (w == null || t == null || at < 0 || at >= w.Lines.Count) return 0; double from = w.Lines[at].Key, to = at + 1 < w.Lines.Count ? w.Lines[at + 1].Key : from + 5; return Math.Max(0, Math.Min(1, (t.Position + 0.12 - from) / Length(w.Lines[at].Value, to - from))); } }
        public static double Wait { get { Words w = now; Track t = Media.Now; if (w == null || t == null) return 99; for (int i = Math.Max(0, at + 1); i < w.Lines.Count; i++) if (w.Lines[i].Value != "") return w.Lines[i].Key - t.Position; return 99; } }
        public static void Begin() { if (App.Preview) return; Media.Changed += Song; Song(); } public static void Use(int d) { users += d; Run(); }
        internal static List<KeyValuePair<double, string>> Read(string t)
        {
            var o = new List<KeyValuePair<double, string>>(); foreach (string l in (t ?? "").Split('\n')) { var m = Regex.Matches(l, @"\[(\d{1,3}):(\d{1,2}(?:[.:]\d{1,3})?)\]"); if (m.Count == 0) continue; string s = Regex.Replace(l, @"\[[^\]]*\]|<\d[^>]*>", "").Trim(); foreach (Match x in m) o.Add(new KeyValuePair<double, string>(int.Parse(x.Groups[1].Value) * 60 + double.Parse(x.Groups[2].Value.Replace(':', '.'), CultureInfo.InvariantCulture), s)); } return o.OrderBy(x => x.Key).ToList();
        }
        internal static int Where(List<KeyValuePair<double, string>> l, double s) { int i = -1; while (i + 1 < l.Count && l[i + 1].Key <= s) i++; return i; }
        static string Get(string url) { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; var r = (HttpWebRequest)WebRequest.Create(url); r.Timeout = r.ReadWriteTimeout = 9000; r.UserAgent = "desktop-lyrics"; try { using (var a = r.GetResponse()) using (var s = new StreamReader(a.GetResponseStream(), Encoding.UTF8)) return s.ReadToEnd(); } catch (WebException e) { var h = e.Response as HttpWebResponse; if (h != null && h.StatusCode == HttpStatusCode.NotFound) return null; throw; } }
        static string Clean(string s) { return Regex.Replace(s ?? "", @"\s*[\(\[][^\)\]]*(feat|ft\.|remaster|official|video|audio|lyric)[^\)\]]*[\)\]]", "", RegexOptions.IgnoreCase).Trim(); }
        // People have timed the same song several times, up to seconds apart. The one that agrees most with the others, at the beginning of its first lines, is the best guess.
        internal static List<KeyValuePair<double, string>> Best(List<List<KeyValuePair<double, string>>> l)
        {
            if (l.Count == 0) return new List<KeyValuePair<double, string>>(); if (l.Count < 3) return l[0]; Func<string, string> plain = x => new string(x.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray()); var at = l.Select(x => x.Where(y => plain(y.Value) != "").GroupBy(y => plain(y.Value)).ToDictionary(g => g.Key, g => g.Min(y => y.Key))).ToList();
            var mid = at.SelectMany(d => d).GroupBy(d => d.Key).Where(g => g.Count() * 2 > l.Count).ToDictionary(g => g.Key, g => { var v = g.Select(d => d.Value).OrderBy(d => d).ToList(); return v[v.Count / 2]; }); if (mid.Count == 0) return l[0]; int best = 0; double least = double.MaxValue; for (int i = 0; i < l.Count; i++) { double off = mid.Average(m => { double v; return at[i].TryGetValue(m.Key, out v) ? Math.Min(3, Math.Abs(v - m.Value)) : 1.0; }); if (off < least - 0.001) { least = off; best = i; } } return l[best];
        }
        static Words Ask(string key, string title, string artist, double length)
        {
            var w = new Words { Key = key }; var js = new JavaScriptSerializer { MaxJsonLength = 4000000 }; string q = "track_name=" + Uri.EscapeDataString(Clean(title)) + "&artist_name=" + Uri.EscapeDataString(artist), t = length > 20 ? Get("https://lrclib.net/api/get?" + q + "&duration=" + (int)Math.Round(length)) : null; Func<Dictionary<string, object>, string> words = d => { object v; return d != null && d.TryGetValue("syncedLyrics", out v) ? v as string : null; }; string got = t == null ? null : words(js.DeserializeObject(t) as Dictionary<string, object>);
            t = Get("https://lrclib.net/api/search?" + q); object[] l = t == null ? null : js.DeserializeObject(t) as object[]; var all = l == null ? new List<string>() : l.OfType<Dictionary<string, object>>().Where(d => !string.IsNullOrEmpty(words(d)) && (length <= 20 || Math.Abs(Convert.ToDouble(d["duration"], CultureInfo.InvariantCulture) - length) < 2.6)).Select(words).ToList(); if (!string.IsNullOrEmpty(got)) all.Insert(0, got);
            w.Lines = Best(all.Select(Read).Where(x => x.Any(y => y.Value != "")).ToList()); return w;
        }
        public static void Song()
        {
            Track t = Media.Now; string key = !S.On || !S.Pill && !S.Desk || t == null || t.Title == "" || t.Artist == "" ? "" : t.Artist + "\n" + t.Title; if (key != asked)
            {
                asked = key; now = null; at = -2; Busy = false; Words w; if (key != "" && kept.TryGetValue(key, out w)) now = w; else if (key != "") { Busy = true; var ui = Application.Current.Dispatcher; string a = t.Artist, n = t.Title; double len = t.Duration; Task.Run(() => Ask(key, n, a, len)).ContinueWith(x => ui.BeginInvoke(new Action(delegate { if (x.IsFaulted) Log.Write("lyrics: " + x.Exception.InnerException.GetType().Name); else { if (kept.Count > 30) kept.Clear(); kept[key] = x.Result; } if (asked != key) return; Busy = false; now = x.IsFaulted ? null : x.Result; at = -2; Run(); Say(); }))); } Say();
            }
            Run();
        }
        internal static void Say() { Action a = Changed; if (a != null) a(); }
        static void Run()   // nothing ticks while nobody looks, or while the music rests
        {
            if (App.Preview) return; bool on = S.On && Has && Media.Now != null && Media.Now.Playing && (users > 0 || S.Desk || S.Pill); if (on) { if (beat == null) { beat = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(120) }; beat.Tick += delegate { Tick(); }; } if (!beat.IsEnabled) beat.Start(); Tick(); } else { if (beat != null) beat.Stop(); LyricStage.Wake(); }
        }
        static void Tick() { if (now == null || Media.Now == null) return; int i = Where(now.Lines, Media.Now.Position + 0.18); if (i == at) return; at = i; Say(); LyricStage.Wake(); }

        internal static void Rows(SetPage p)
        {
            Action save = p.View.Save; p.Section("Lyrics"); p.Card(p.Switch("\uE8D2", "Lyrics", "Line by line with your music. Halo then sends the title, artist and length of the song to lrclib.net, a free service. Off asks nothing", () => S.On, v => { S.On = v; save(); if (!App.Preview) Song(); }), p.Switch("\uE787", "Lyrics under the date", "The pill with the clock opens downwards and the words flow out of it", () => S.Pill, v => { S.Pill = v; if (v) S.On = true; save(); if (!App.Preview) Song(); p.View.Again(); }), p.Switch("\uE7F4", "Lyrics on the desktop", "Large above the dock. Clicks go through it, and it steps aside for full screen", () => S.Desk, v => { S.Desk = v; if (v) S.On = true; save(); if (!App.Preview) { Song(); Run(); } p.View.Again(); }));
        }
        public static void Checks(Dictionary<string, Action> all)
        {
            all["fourteen-look"] = delegate   // pictures: the dock in every icon style, the bar with the new parts, the calendar with lyrics, the shelf
            {
                Mon m = App.Tiler.Mons[0]; foreach (string id in IconLook.Ids) { Config.Now.DockMore.Icons = id; new Dock(m).Shoot(-120, "dock-" + id); } Config.Now.DockMore.Icons = "own";
                BarNew.Give(Config.Now); var b = new Bar(m); b.Choose(); b.Fill(); var c = (FrameworkElement)b.Content; b.Content = null; App.Shoot(c, m.Full.W - 16, Config.Now.BarHeight, "bar-new");
                LyricStage.Pictures(); S.On = true; now = new Words { Key = "x", Lines = Read("[00:01]An example line that is sung now\n[00:05]And the line that comes after it") }; at = 0; LyricFold.Open0 = true; Panels.Calendar(b); LyricFold.Open0 = false; Flyout.Open = null; Flyout.LastTag = ""; App.Shoot(new Border { Child = MusicCard.Make(), Padding = new Thickness(13), Background = Ui.B(255, 58, 48, 66) }, 320, 330, "player-folded");
                Flyout.Open = null; Flyout.LastTag = ""; Config.Now.ShelfFiles = new List<string> { @"C:\Users\Sam\Pictures\Harbour.png", @"C:\Users\Sam\Documents\Plan for the summer, a rather long name for a file.docx" }; FileShelf.Toggle(b, 1600);
                SettingsTest.Shoot(1060, 1500, "set-dock", v => v.Go("look", "Dock"), "#8AB4FF"); SettingsTest.Shoot(1060, 1300, "set-music", v => v.Go("sound", "Music"), "#8AB4FF");
            };
            all["fourteen-check"] = delegate
            {
                var o = new StringBuilder(); int bad = 0; Action<string, bool> ok = (n, r) => { if (!r) bad++; o.AppendLine((r ? "ok    " : "FAIL  ") + n); };
                var l = Read("[ar:Somebody]\n[00:12.50]First line\n[01:02.3][00:20.10]Twice\n[00:30.00]\nno time"); ok("lyrics: read and in order", l.Count == 4 && l[0].Value == "First line" && l[1].Value == "Twice" && Math.Abs(l[3].Key - 62.3) < 0.01 && l[2].Value == ""); ok("lyrics: the right line", Where(l, 5) == -1 && Where(l, 13) == 0 && Where(l, 25) == 1 && Where(l, 999) == 3); Func<double, string> take = z => "[00:" + (10 + z).ToString("00.00", CultureInfo.InvariantCulture) + "]One\n[00:" + (15 + z).ToString("00.00", CultureInfo.InvariantCulture) + "]Two"; ok("lyrics: of several versions the one that most agree with", Math.Abs(Best(new[] { 1.6, 0.0, 0.1, 0.05, 3.0 }.Select(z => Read(take(z))).ToList())[0].Key - 10.1) < 0.06 && Best(new List<List<KeyValuePair<double, string>>>()).Count == 0); ok("lyrics: words share the time of a line", LyricInk.Shares(new[] { "a", "longer" })[1] < 0.35 && LyricInk.Shares(new[] { "a", "longer" })[3] == 1); ok("lyrics: a line is not stretched over a pause", Length("Hello there", 20) < 2 && Length("Hello there", 1.2) < 1.2); ok("lyrics: the pill keeps its own place free", !LyricDrop.Shape(100, 200, 24, 31, 300, 42, 1).FillContains(new Point(150, 12)) && LyricDrop.Shape(100, 200, 24, 31, 300, 42, 1).FillContains(new Point(150, 50)) && LyricDrop.Shape(100, 200, 24, 31, 300, 42, 1).FillContains(new Point(150, 27)) && !LyricDrop.Shape(100, 200, 24, 31, 300, 42, 1).FillContains(new Point(80, 20))); ok("lyrics: titles without extras", Clean("Song (Official Video)") == "Song" && Clean("Song (Live)") == "Song (Live)");
                ok("shelf: newest first, nothing twice", FileShelf.Join(new List<string> { "C:\\a", "C:\\b" }, new[] { "C:\\c", "c:\\A" }).SequenceEqual(new[] { "C:\\c", "c:\\A", "C:\\b" })); ok("shelf: not endless", FileShelf.Join(Enumerable.Range(0, 50).Select(i => "C:\\" + i).ToList(), new string[0]).Count == 30);
                var v = new List<SetVoice> { new SetVoice { Key = "*" }, new SetVoice { Key = "k1", File = @"C:\Apps\one.exe" }, new SetVoice { Key = "k2", File = @"D:\two.exe" } }; ok("wheel: finds the app", DockWheel.Match(v, @"c:\apps\ONE.exe", "x").Key == "k1" && DockWheel.Match(v, "", "two").Key == "k2" && DockWheel.Match(v, "", "three") == null);
                var k = new Config(); BarNew.Give(k); ok("new parts of the bar come once", k.Shell.Extra.Contains("live") && k.BitsGiven); k.Shell.Extra = new List<string>(); BarNew.Give(k); ok("and stay away when taken out", k.Shell.Extra.Count == 0); ok("a style leaves them alone", BarNew.Keep(new List<string> { "pulse" }, new List<string> { "shelf", "clip" }).SequenceEqual(new[] { "pulse", "shelf" }));
                var px = new byte[32 * 32 * 4]; for (int i = 0; i < px.Length; i += 4) { bool sign = i / 4 % 32 > 12 && i / 4 % 32 < 20 && i / 128 > 12 && i / 128 < 20; px[i] = px[i + 1] = px[i + 2] = (byte)(sign ? 20 : 250); px[i + 3] = 255; } var pic = System.Windows.Media.Imaging.BitmapSource.Create(32, 32, 96, 96, PixelFormats.Bgra32, null, px, 128); Func<string, int, int, byte[]> dot = (how, x, y) => { var q = new byte[4]; IconLook.Make(pic, how, Color.FromRgb(100, 160, 255)).CopyPixels(new Int32Rect(x, y, 1, 1), q, 4, 0); return q; };
                ok("icons: dark turns a white ground dark and its sign light", dot("dark", 4, 16)[1] < 60 && dot("dark", 16, 16)[1] > 180); for (int i = 0; i < px.Length; i += 4) { bool sign = i / 4 % 32 > 12 && i / 4 % 32 < 20 && i / 128 > 12 && i / 128 < 20; px[i] = (byte)(sign ? 250 : 220); px[i + 1] = (byte)(sign ? 250 : 90); px[i + 2] = (byte)(sign ? 250 : 80); } var white = pic; pic = System.Windows.Media.Imaging.BitmapSource.Create(32, 32, 96, 96, PixelFormats.Bgra32, null, px, 128); ok("icons: dark keeps a white sign on a colour bright, and the colour deep", dot("dark", 16, 16)[1] > 225 && dot("dark", 4, 16)[0] < 150); pic = white; ok("icons: clear leaves the ground nearly see-through", dot("clear", 4, 16)[3] < 70 && dot("clear", 16, 16)[3] > 230); ok("icons: tint takes your colour", dot("tint", 16, 16)[0] > dot("tint", 16, 16)[2]);
                o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); File.WriteAllText(Path.Combine(App.outDir, "fourteen-check.txt"), o.ToString());
            };
        }
    }
}

using System; using System.Collections.Generic; using System.IO; using System.IO.Pipes; using System.Linq; using System.Text; using System.Threading; using System.Web.Script.Serialization; using System.Windows;
namespace Halo
{
    // Shows Halo on your Discord profile, only when you switch it on. It talks to the Discord app on this PC and sends a line about Halo, a picture in the colour of your style, and your own text: never which apps, files or songs.
    public class PresenceSet { public bool On { get; set; } public bool Time { get; set; } public bool Link { get; set; } public bool Games { get; set; } public string Text { get; set; } public string Mine { get; set; } List<int> verbs; public List<int> Says { get { return verbs ?? (verbs = new List<int> { 0 }); } set { verbs = value; } } public PresenceSet() { Time = Link = Games = true; Text = "both"; Mine = ""; } }
    public partial class Config { PresenceSet presence; public PresenceSet Presence { get { return presence ?? (presence = new PresenceSet()); } set { presence = value; } } }
    static class Presence
    {
        // The public number of Halo's own application at Discord (discord.com/developers). Not a secret. Its name is what people see after "Playing".
        public const string App0 = "1587018631005474942";
        const string Site = "https://github.com/0xBorr/halo", Pics = "https://raw.githubusercontent.com/0xBorr/halo/main/docs/discord/";
        static PresenceSet S { get { return Config.Now.Presence; } } internal static bool Good(string s) { return s != null && s.Length >= 17 && s.Length <= 20 && s.All(c => c >= '0' && c <= '9'); }
        static string Id { get { return App0; } } static readonly int pid = System.Diagnostics.Process.GetCurrentProcess().Id; static readonly long since = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds;
        static readonly AutoResetEvent wake = new AutoResetEvent(false); static readonly object gate = new object(); static volatile string want, wantId = ""; static volatile bool lost; static volatile NamedPipeClientStream cur; static volatile string say = "Off"; static Thread worker; static int n; internal static string State { get { return say; } } internal static event Action Said;

        // type: 0 playing, 2 listening, 3 watching, 5 competing. one null: nothing to show any more. link: a click on the picture or the line opens Halo's page, and there is a button.
        internal static string Json(int type, string one, string two, string style, long start, bool link, int me, string nonce)
        {
            Dictionary<string, object> a = null; if (one != null)
            {
                var pic = new Dictionary<string, object> { { "large_image", Pics + "nova-" + style + ".gif" }, { "large_text", "Windows 11, reborn." } }; if (link) pic["large_url"] = Site; a = new Dictionary<string, object> { { "type", type }, { "details", Cut(one) }, { "state", Cut(two) }, { "assets", pic } };   // under the name: one of the lines, and why somebody should try it
                if (start > 0) a["timestamps"] = new Dictionary<string, object> { { "start", start } }; if (link) { a["details_url"] = a["state_url"] = Site; a["buttons"] = new[] { new Dictionary<string, object> { { "label", "Get Halo" }, { "url", Site } } }; }
            }
            return new JavaScriptSerializer().Serialize(new Dictionary<string, object> { { "cmd", "SET_ACTIVITY" }, { "args", new Dictionary<string, object> { { "pid", me }, { "activity", a } } }, { "nonce", nonce } });
        }
        static string Cut(string s) { s = (s ?? "").Trim(); return s.Length < 2 ? s + "  " : s.Length > 120 ? s.Substring(0, 119) + "\u2026" : s; }   // Discord wants 2 to 128 letters
        static readonly int[] types = { 0, 3, 2, 5 }; static readonly string[] verbs = { "Playing", "Watching", "Listening to", "Competing in" };
        internal static string[] Own(string s) { return (s ?? "").Split('|').Select(x => x.Trim()).Where(x => x.Length > 1).Take(5).ToArray(); }
        // What is shown in turn, in the user's own words.
        internal static readonly string[] Usual = { "\u2728 Windows 11 Redesigned", "\U0001FA9F On top of Windows 11", "\U0001F680 Better than Windows 11", "\u26A1 Easy to download", "\U0001F3A8 8 styles, one desktop", "\U0001F4BF Using HaloOS 12 Pro 26H2", "\U0001F6E0\uFE0F Windows 11 Revamped", "\U0001F4A0 Truly Unique", "\U0001F305 Windows 11, reborn." };
        internal static List<string> Lines(PresenceSet s) { var l = new List<string>(); if (s.Text != "own") l.AddRange(Usual); if (s.Text != "halo") l.AddRange(Own(s.Mine)); if (l.Count == 0) l.AddRange(Usual); return l.Distinct().ToList(); }
        // All of them once in a random order, then a new order. The last one never comes twice in a row.
        static readonly Random dice = new Random(); internal static List<string> Mix(List<string> l, string last) { l = l.OrderBy(x => dice.Next()).ToList(); if (l.Count > 1 && l[0] == last) { l.RemoveAt(0); l.Add(last); } return l; }
        internal static void Check(Action<string, bool> ok)
        {
            var s = new PresenceSet(); ok("Discord: the usual lines", Lines(s).Count == Usual.Length); s.Mine = "Hunting bugs | Building Halo"; ok("Discord: your own text among them", Lines(s).Count == Usual.Length + 2 && Lines(s).Contains("Hunting bugs")); s.Text = "own"; ok("Discord: only your own text", Lines(s).Count == 2); s.Mine = ""; ok("Discord: never empty", Lines(s).Count == Usual.Length);
            bool good = true; for (int i = 0; i < 200; i++) { var m = Mix(Usual.ToList(), Usual[i % Usual.Length]); if (m[0] == Usual[i % Usual.Length] || m.Distinct().Count() != Usual.Length) good = false; } ok("Discord: random, each one once, never twice in a row", good); PresencePitch.Check(ok); ok("Discord: also without links", Plain(Json(0, "one", "two", "halo", 5, true, 1, "x")).IndexOf("_url") < 0 && Plain(Json(0, "one", "two", "halo", 5, true, 1, "x")).IndexOf("buttons") < 0 && Plain(Json(0, "one", "two", "halo", 5, true, 1, "x")).Contains("large_image") && Plain(Json(0, null, null, null, 0, false, 1, "x")).Contains("null")); ok("Discord: length", Cut(new string('a', 300)).Length == 120 && Cut("a").Length >= 2);
        }
        internal static byte[] Frame(int op, string json) { byte[] b = Encoding.UTF8.GetBytes(json); return BitConverter.GetBytes(op).Concat(BitConverter.GetBytes(b.Length)).Concat(b).ToArray(); }

        static int turn, step; public static void Tick() { if (App.Preview) return; if (++n % 25 == 0) turn++; if (n % 5 == 0) Look(); }   // every second, UI thread; another line every 25 seconds
        internal static void Look()
        {
            string id = S.On && Good(Id) && !App.Leaving ? Id : ""; if (id == "" && wantId == "" && want == null) return; bool hide = S.Games && (GameBoost.Live || App.Tiler != null && App.Tiler.Playing()); string j = null;
            if (id != "" && !hide)
            {
                DeskStyle s = Styles.Find(Config.Now.Style ?? "halo") ?? Styles.All[0]; if (lines == null || step != turn) { if (lines != null && step != turn) lines.RemoveAt(0); step = turn; if (lines == null || lines.Count == 0) lines = Mix(Lines(S), shown); shown = lines[0]; pitch = PresencePitch.Next(); }
                int[] v = types.Where((x, i) => S.Says.Contains(i)).DefaultIfEmpty(0).ToArray(); j = Json(v[turn % v.Length], lines[0], pitch, s.Id, S.Time ? since : 0, S.Link, pid, "halo");
            }
            if (j == want && id == wantId) return; want = j; wantId = id; if (id != "" && worker == null) { worker = new Thread(Work) { IsBackground = true, Name = "Discord" }; worker.Start(); } wake.Set();
        }
        static List<string> lines; static string shown, pitch; static void Anew() { lines = null; if (!App.Preview) Look(); }
        static void Tell(string t) { if (say == t) return; say = t; Log.Write("discord: " + t); Application a = Application.Current; if (a != null) a.Dispatcher.BeginInvoke(new Action(delegate { Action x = Said; if (x != null) x(); })); }
        static bool Fill(Stream s, byte[] b) { int at = 0; while (at < b.Length) { int k = s.Read(b, at, b.Length - at); if (k <= 0) return false; at += k; } return true; }
        static string Read(Stream s, out int op) { op = -1; var h = new byte[8]; if (!Fill(s, h)) return null; op = BitConverter.ToInt32(h, 0); int len = BitConverter.ToInt32(h, 4); if (len < 0 || len > 1 << 20) return null; var b = new byte[len]; return Fill(s, b) ? Encoding.UTF8.GetString(b) : null; }
        // A Discord that hangs must not hold this up for ever: after four seconds the line is given up and made again.
        static void Send(Stream s, int op, string json) { byte[] b = Frame(op, json); lock (gate) { IAsyncResult r = s.BeginWrite(b, 0, b.Length, null, null); if (!r.AsyncWaitHandle.WaitOne(4000)) { s.Dispose(); throw new IOException("Discord does not take anything"); } s.EndWrite(r); } }
        static readonly ManualResetEvent ready = new ManualResetEvent(false); static volatile bool refused, simple; static int from, used;
        // The same without the links and the button, for a Discord that does not take those.
        internal static string Plain(string json) { var js = new JavaScriptSerializer(); var o = js.DeserializeObject(json) as Dictionary<string, object>; var a = ((Dictionary<string, object>)o["args"])["activity"] as Dictionary<string, object>; if (a != null) { foreach (string k in new[] { "buttons", "details_url", "state_url" }) a.Remove(k); object pic; if (a.TryGetValue("assets", out pic)) ((Dictionary<string, object>)pic).Remove("large_url"); } return js.Serialize(o); }
        static string Why(string t) { var m = System.Text.RegularExpressions.Regex.Match(t, "\"message\":\"([^\"]{1,140})"); return m.Success ? m.Groups[1].Value : "no reason given"; }
        static NamedPipeClientStream Open()
        {
            for (int q = 0; q < 10; q++) { int i = (from + q) % 10; var p = new NamedPipeClientStream(".", "discord-ipc-" + i, PipeDirection.InOut, PipeOptions.Asynchronous); try { p.Connect(60); used = i; return p; } catch (Exception) { p.Dispose(); } } return null;
        }
        static void Listen(NamedPipeClientStream p)
        {
            try
            {
                while (true)
                {
                    int op; string t = Read(p, out op); if (t == null) break; if (op == 3) { Send(p, 4, t); continue; } if (op == 2) { Tell(t.Contains("4000") ? "Discord does not know this application ID" : "Discord closed the line"); break; }
                    if (t.Contains("\"evt\":\"READY\"")) { ready.Set(); continue; } if (t.Contains("\"evt\":\"ERROR\"")) { Log.Write("discord, refused: " + Why(t)); if (!simple) { simple = refused = true; wake.Set(); } else Tell("Discord did not accept it"); } else if (t.Contains("\"SET_ACTIVITY\"")) Tell(want == null ? "Hidden while you play" : "On your Discord profile now");
                }
            }
            catch (Exception e) { Log.Write("discord: " + e.GetType().Name); }
            if (cur == p) { lost = true; wake.Set(); }
        }
        static void Work()
        {
            NamedPipeClientStream p = null; string sent = null, id = "";
            while (true)
            {
                int rest = 30000; try
                {
                    if (p != null && (lost || id != wantId)) { if (!lost) try { Send(p, 1, Json(0, null, null, null, 0, false, pid, "bye")); Thread.Sleep(200); } catch (IOException) { } cur = null; p.Dispose(); p = null; sent = null; if (wantId == "") Tell("Off"); }
                    if (wantId == "") rest = Timeout.Infinite;
                    else
                    {
                        if (p == null) { p = Open(); if (p == null) Tell("Waiting for the Discord app"); else { lost = refused = false; ready.Reset(); cur = p; id = wantId; Send(p, 0, "{\"v\":1,\"client_id\":\"" + id + "\"}"); var q = p; new Thread(() => Listen(q)) { IsBackground = true, Name = "Discord, listening" }.Start(); if (!ready.WaitOne(8000)) { if (!lost) { from = (used + 1) % 10; Tell("Discord does not answer yet"); } lost = true; } } }
                        if (refused) { refused = false; sent = null; }
                        string w = want; if (p != null && !lost && w != sent && (w != null || sent != null)) { Send(p, 1, w == null ? Json(0, null, null, null, 0, false, pid, "off") : simple ? Plain(w) : w); sent = w; Thread.Sleep(4500); }   // Discord takes five changes in twenty seconds
                        if (want != sent && p != null) rest = 1000; if (p == null || lost) rest = 5000;
                    }
                }
                catch (Exception e) { Log.Write("discord: " + e.Message); lost = true; rest = 15000; }
                wake.WaitOne(rest);
            }
        }

        internal static void Page(SetPage p)
        {
            Action save = () => { p.View.Save(); Anew(); }; SetLine main = null; Func<string> line = () => App.Preview || !S.On ? "Your friends see that you use Halo, with a link to get it" : say; Action draw = () => main.Say(line());
            main = p.Switch("\uE8BD", "Show Halo on Discord", line(), () => S.On, v => { S.On = v; save(); draw(); }); p.Card(main); Said += draw; p.OnLeave(delegate { Said -= draw; });
            p.Section("What stands before HaloOS"); p.Card(verbs.Select((x, i) => (UIElement)p.Switch(new[] { "\uE7FC", "\uE7F4", "\uE7F6", "\uE734" }[i], x + " HaloOS", i == 0 ? "Choose more than one and they take turns" : null, () => S.Says.Contains(i), v => { S.Says.RemoveAll(k => k == i); if (v) S.Says.Add(i); save(); })).ToArray());
            string[] ids = { "halo", "both", "own" }; SetLine mine = null; SetField f = new SetField(S.Mine, "Hunting bugs | Building Halo", null, x => { S.Mine = (x ?? "").Trim(); if (S.Mine != "" && S.Text == "halo") S.Text = "both"; save(); mine.Say(S.Mine == "" ? "Everybody can read this. A | between them makes more lines that take turns" : "Saved. " + Own(S.Mine).Length + (Own(S.Mine).Length == 1 ? " line" : " lines")); }, true) { Width = 260 };
            mine = new SetLine("\uE70F", "Your own text", "Everybody can read this. A | between them makes more lines that take turns", f); p.Section("What it says"); p.Card(new SetLine("\uE8AB", "Which lines", "In a random order, another one every 25 seconds", new SetPick(new[] { "Halo\u2019s", "Both", "Only mine" }, Math.Max(0, Array.IndexOf(ids, S.Text)), i => { S.Text = ids[i]; save(); })), mine);
            p.Section("And also"); p.Card(p.Switch("\uE823", "How long Halo is running", null, () => S.Time, v => { S.Time = v; save(); }), p.Switch("\uE71B", "A link to get Halo", "A click on the picture or the text opens Halo\u2019s page. The button is only seen by others", () => S.Link, v => { S.Link = v; save(); }), p.Switch("\uE7FC", "Step aside for games", "While a game fills the screen, Discord shows only the game", () => S.Games, v => { S.Games = v; save(); }));
            p.Section("Good to know"); p.Card(new SetLine("\uE72E", "What Halo never sends", "Which apps, files, songs or websites you have open", null), new SetLine("\uE946", "Other apps", "Programs that listen in the same way as Discord can show it too. Steam and Xbox only show games from their own shop", null));
        }
    }
}

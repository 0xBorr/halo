using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Linq; using System.Web.Script.Serialization; using System.Windows; using System.Windows.Threading;
namespace Halo
{
    public class AppSet { public bool Places { get; set; } public int Again { get; set; } public string Skip { get; set; } public AppSet() { Places = true; Again = 1; Skip = ""; } }   // Again: the apps of last time after starting the PC: 0 never, 1 ask, 2 always
    public partial class Config { AppSet appSet; public AppSet AppSet { get { return appSet ?? (appSet = new AppSet()); } set { appSet = value; } } }

    // Other programs open where you left them, as large as they were and on the same screen. And after a restart Halo can open what was open.
    // Kept on this PC only, in app-places.json: which program and where. Never what is in it, no titles, no command lines.
    static class AppKeep
    {
        public class Spot { public int L { get; set; } public int T { get; set; } public int W { get; set; } public int H { get; set; } public bool Max { get; set; } internal RECT R { get { return new RECT(L, T, L + W, T + H); } } }
        public class Was { public string Key { get; set; } public string Name { get; set; } public string Path { get; set; } public string Id { get; set; } }
        public class Book { public Dictionary<string, List<Spot>> Apps { get; set; } public List<Was> Open { get; set; } public Book() { Apps = new Dictionary<string, List<Spot>>(); Open = new List<Was>(); } }
        class Eye { public string Key; public RECT Seen, Good; public bool Has, Max; }
        class Up { public Was W; public DateTime? Gone; }

        static Book book = new Book(); static List<Was> before = new List<Was>(); static readonly Dictionary<IntPtr, Eye> eyes = new Dictionary<IntPtr, Eye>(); static readonly Dictionary<string, Up> ups = new Dictionary<string, Up>(); static readonly Dictionary<IntPtr, RECT> placed = new Dictionary<IntPtr, RECT>(); static bool dirty, frozen, ready; static DateTime saved, frozenAt; static DispatcherTimer look;
        static AppSet K { get { return Config.Now.AppSet; } } static string FileName { get { return Path.Combine(Config.Dir, "app-places.json"); } }
        const int Most = 4;   // places for each program: its windows closed last

        // ---- pure, so it can be tested
        internal static bool Near(RECT a, RECT b, int d) { return Math.Abs(a.L - b.L) <= d && Math.Abs(a.T - b.T) <= d && Math.Abs(a.R - b.R) <= d && Math.Abs(a.B - b.B) <= d; }
        internal static void Remember(List<Spot> l, RECT r, bool max) { l.RemoveAll(s => Near(s.R, r, 24)); l.Insert(0, new Spot { L = r.L, T = r.T, W = r.W, H = r.H, Max = max }); if (l.Count > Most) l.RemoveRange(Most, l.Count - Most); }
        // Which place a new window gets. others: the windows this program has open already. The first one gets the place it had; a further one only when it is about as large, because a small extra window (a picture in a corner, a question) knows best where it belongs.
        internal static Spot Choose(List<Spot> l, RECT now, List<RECT> others)
        {
            if (l == null) return null; foreach (Spot s in l) { if (others.Exists(o => Near(o, s.R, 24))) continue; if (others.Count > 0 && (Math.Abs(now.W - s.W) > s.W * 0.15 || Math.Abs(now.H - s.H) > s.H * 0.15)) continue; return s; } return null;
        }
        static readonly string[] never = { "haloos", "halo", "applicationframehost", "shellexperiencehost", "searchhost", "startmenuexperiencehost", "lockapp", "textinputhost", "systemsettings" };
        static readonly string[] once = { "explorer", "taskmgr", "msiexec", "regedit", "mmc", "cmd", "powershell", "pwsh", "conhost", "openconsole", "windowsterminal", "wt", "rundll32", "wscript", "consent", "werfault", "snippingtool" };   // has a place, but is not opened again by itself
        internal static bool Listed(string list, string exe) { return (list ?? "").Split(',', ';').Any(x => { x = x.Trim(); if (x.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) x = x.Substring(0, x.Length - 4); return x != "" && string.Equals(x, exe, StringComparison.OrdinalIgnoreCase); }); }
        internal static bool Setup(string path) { string f = Path.GetFileNameWithoutExtension(path ?? "").ToLowerInvariant(); return f.Contains("setup") || f.Contains("install") || f.StartsWith("unins") || f.Contains("updater") || (path ?? "").IndexOf("\\temp\\", StringComparison.OrdinalIgnoreCase) >= 0; }
        internal static bool Again(string exe, string path) { return !string.IsNullOrEmpty(path) && Array.IndexOf(once, exe) < 0 && !Setup(path); }

        // Programs such as Discord get a new folder with every update (app-1.0.9180): that is still the same program.
        static readonly System.Text.RegularExpressions.Regex version = new System.Text.RegularExpressions.Regex(@"\\(app-)?v?\d+(\.\d+)+[^\\]*(?=\\)");
        internal static string Same(string key) { return version.Replace(key ?? "", @"\*"); }
        static string Key(Win w) { return Same(w.Key); }
        // Where the program is now: its old place, or the newest folder beside it.
        internal static string Now(string path)
        {
            try { if (string.IsNullOrEmpty(path)) return ""; if (File.Exists(path)) return path; string dir = Path.GetDirectoryName(path), up = Path.GetDirectoryName(dir), f = Path.GetFileName(path); if (up == null || Same(path) == path || !Directory.Exists(up)) return ""; return Directory.GetDirectories(up).Select(d => Path.Combine(d, f)).Where(File.Exists).OrderByDescending(File.GetLastWriteTime).FirstOrDefault() ?? ""; } catch (Exception) { return ""; }
        }
        static bool Knows(Win w) { return w.Path != "" && Array.IndexOf(never, w.Exe) < 0 && !Tiler.Own.Contains(w.H) && !GameLine.IsGame(w.Path) && !Listed(K.Skip, w.Exe) && !Setup(w.Path); }
        // An ordinary window: one you can make larger and smaller, and that does not lie on top of everything.
        static bool Plain(IntPtr h) { long s = N.GetLong(h, -16).ToInt64(), ex = N.GetLong(h, -20).ToInt64(); return (s & 0x00040000) != 0 && ((s & 0x00C00000) == 0x00C00000 || (s & 0x00020000) != 0) && (ex & 8) == 0; }
        static bool Whole(IntPtr h, RECT r) { Mon m = App.Tiler.Mons.Find(x => x.Handle == N.MonitorFromWindow(h, 2)); return m != null && r.L <= m.Full.L && r.T <= m.Full.T && r.R >= m.Full.R && r.B >= m.Full.B; }

        // ---- looking and keeping
        public static void Begin(bool logon)
        {
            if (App.Preview) return; try { if (File.Exists(FileName)) book = new JavaScriptSerializer { MaxJsonLength = 4000000 }.Deserialize<Book>(File.ReadAllText(FileName)) ?? new Book(); } catch (Exception e) { Log.Write("app places: " + e.Message); book = new Book(); }
            if (book.Apps == null) book.Apps = new Dictionary<string, List<Spot>>(); if (book.Open == null) book.Open = new List<Was>(); before = book.Open.Where(w => w != null && !string.IsNullOrEmpty(w.Key)).ToList(); ready = true;
            look = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(3) }; look.Tick += delegate { try { Look(); } catch (Exception e) { look.Stop(); Log.Write("app places: " + e); } }; look.Start(); if (logon && K.Again > 0) Offer();
        }
        static void Look()
        {
            if (App.Tiler == null || App.Leaving) return; if (PowerOff.Closing) { Freeze(); return; } if (frozen) { if ((DateTime.Now - frozenAt).TotalSeconds < 45) return; frozen = false; } if (App.Tiler.Playing()) return;
            DateTime now = DateTime.Now; var here = new HashSet<IntPtr>(); var keys = new HashSet<string>(); bool tiles = Config.Now.Tiling;
            foreach (Win w in App.Tiler.Wins.ToList())
            {
                if (!Knows(w)) continue; keys.Add(Key(w)); here.Add(w.H); Up u; if (Again(w.Exe, w.Path)) { if (!ups.TryGetValue(Key(w), out u)) { ups[Key(w)] = new Up { W = new Was { Key = Key(w), Name = Bar.Name(w), Path = w.Path, Id = w.Aumid } }; dirty = true; } else u.Gone = null; }
                Eye e; if (!eyes.TryGetValue(w.H, out e)) eyes[w.H] = e = new Eye { Key = Key(w) }; if (w.Min || w.Parked || tiles && w.Tileable && !w.Floating || Mover.Busy(w.H) || !Plain(w.H)) continue;
                if (N.IsZoomed(w.H)) { e.Max = true; if (!e.Has) { RECT z = N.Rect(w.H); Mon m = App.Tiler.MonOf(w); int dw = m.Work.W / 6, dh = m.Work.H / 6; e.Good = new RECT(m.Work.L + dw, m.Work.T + dh, m.Work.R - dw, m.Work.B - dh); e.Has = true; } else { Mon m = App.Tiler.MonOf(w); int cx = (e.Good.L + e.Good.R) / 2, cy = (e.Good.T + e.Good.B) / 2; if (!m.Full.Has(cx, cy)) { int x = m.Work.L + Math.Max(0, (m.Work.W - e.Good.W) / 2), y = m.Work.T + Math.Max(0, (m.Work.H - e.Good.H) / 2); e.Good = new RECT(x, y, x + e.Good.W, y + e.Good.H); } } continue; }   // maximised on another screen: that is the screen it belongs to
                RECT r = N.Rect(w.H); if (r.W < 200 || r.H < 150 || r.T > 15000 || Whole(w.H, r)) continue; e.Max = false; if (r.Same(e.Seen)) { e.Good = r; e.Has = true; } e.Seen = r;   // twice the same: it stands still
            }
            foreach (IntPtr h in eyes.Keys.Where(x => !here.Contains(x)).ToList()) { Keep(eyes[h]); eyes.Remove(h); placed.Remove(h); }
            foreach (string k in ups.Keys.ToList()) if (!keys.Contains(k)) { Up u = ups[k]; if (u.Gone == null) u.Gone = now; else if ((now - u.Gone.Value).TotalSeconds > 15) { ups.Remove(k); dirty = true; } }   // a little later: when Windows stops, everything closes just before Halo does
            if (dirty && (now - saved).TotalSeconds > 20) Save();
        }
        static void Keep(Eye e) { if (!e.Has || !K.Places) return; List<Spot> l; if (!book.Apps.TryGetValue(e.Key, out l) || l == null) { if (book.Apps.Count > 300) book.Apps.Remove(book.Apps.Keys.First()); book.Apps[e.Key] = l = new List<Spot>(); } Remember(l, e.Good, e.Max); dirty = true; }
        static void Save()
        {
            if (App.Preview || !ready) return; saved = DateTime.Now; dirty = false; book.Open = K.Again == 0 ? new List<Was>() : ups.Values.Select(u => u.W).ToList();
            try { string t = FileName + ".new"; File.WriteAllText(t, new JavaScriptSerializer { MaxJsonLength = 4000000 }.Serialize(book)); if (File.Exists(FileName)) File.Replace(t, FileName, null); else File.Move(t, FileName); } catch (Exception e) { Log.Write("app places: " + e.Message); }
        }
        // The PC or Halo stops: this is how it was. What closes from now on was not closed by you.
        public static void Freeze()
        {
            if (App.Preview || !ready || frozen) return; frozen = true; frozenAt = DateTime.Now; foreach (Eye e in eyes.Values.ToList()) Keep(e); Save();
        }

        // ---- a new window
        static bool Find(IntPtr h, Win w, out Spot spot, out RECT to)
        {
            spot = null; to = new RECT(); if (!ready || !K.Places || frozen || App.Leaving || placed.ContainsKey(h) || Config.Now.Tiling || App.Tiler.Playing() || !Knows(w) || !Plain(h) || N.IsIconic(h) || N.IsHungAppWindow(h)) return false; List<Spot> l; if (!book.Apps.TryGetValue(Key(w), out l)) return false; RECT now = N.Rect(h); if (now.W < 200 || now.H < 150 || Whole(h, now) && !N.IsZoomed(h)) return false;
            var others = App.Tiler.Wins.Where(o => o.H != h && Key(o) == Key(w) && !o.Min && N.IsWindowVisible(o.H)).Select(o => N.Rect(o.H)).ToList(); spot = Choose(l, now, others); if (spot == null) return false; RECT? fit = WinKeep.Fit(new List<int> { spot.L, spot.T, spot.W, spot.H }, App.Tiler.Mons.Select(m => m.Work), 1); if (fit == null) return false; to = Same(fit.Value, spot.R) ? spot.R : fit.Value; return true;
        }
        // A window hangs a few pixels over the edge of its screen when it fills it: that is its invisible border, not a mistake.
        internal static bool Same(RECT fit, RECT was) { return Near(fit, was, 16); }
        static void Go(IntPtr h, RECT to, bool max) { placed[h] = to; if (N.IsZoomed(h)) { if (max) return; N.ShowWindowAsync(h, 9); } N.SetWindowPos(h, IntPtr.Zero, to.L, to.T, to.W, to.H, N.NOZORDER | N.NOACTIVATE | N.ASYNC); if (max) N.ShowWindowAsync(h, 3); else Again(h, to); }
        // From Fold, while the window is still unseen: it opens at once where it belongs. frame: what you will see of it.
        public static bool Arrive(IntPtr h, out RECT frame)
        {
            frame = new RECT(); try
            {
                Spot s; RECT to; if (App.Tiler == null || App.Tiler.Find(h) != null || !Find(h, Tiler.Make(h), out s, out to)) return false; RECT r = N.Rect(h), f = N.Frame(h); Go(h, to, s.Max); if (s.Max) { Mon m = App.Tiler.Mons.Find(x => x.Full.Has((to.L + to.R) / 2, (to.T + to.B) / 2)); if (m != null) { frame = m.Work; return true; } }
                frame = new RECT(to.L + f.L - r.L, to.T + f.T - r.T, to.R + f.R - r.R, to.B + f.B - r.B); return true;
            }
            catch (Exception e) { Log.Write("app places: " + e.Message); return false; }
        }
        // From the tiler, for windows that came without a motion.
        public static void Came(Win w) { try { Spot s; RECT to; if (Find(w.H, w, out s, out to)) Go(w.H, to, s.Max); } catch (Exception e) { Log.Write("app places: " + e.Message); } }
        // Some programs choose their own place a moment after they appear. Once more, but never against your hand.
        internal static Func<bool> Hand = () => (N.GetAsyncKeyState(1) & 0x8000) != 0;
        static void Again(IntPtr h, RECT to)
        {
            int n = 0, put = 0; var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) }; t.Tick += delegate
            {
                if (++n > 17 || !N.IsWindow(h) || N.IsIconic(h) || N.IsZoomed(h) || App.Leaving || Mover.Busy(h) || Hand()) { t.Stop(); return; }   // looks often: a short pull with the mouse must be seen as well
                if (n != 8 && n != 16 || put == 2 || Near(N.Rect(h), to, 3)) return; put++; N.SetWindowPos(h, IntPtr.Zero, to.L, to.T, to.W, to.H, N.NOZORDER | N.NOACTIVATE | N.ASYNC);
            }; t.Start();
        }

        // ---- go on where you left off
        static bool Runs(Was w) { if (App.Tiler.Wins.Exists(x => Key(x) == w.Key)) return true; try { var l = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(w.Path)); foreach (Process p in l) p.Dispose(); return l.Length > 0; } catch (Exception) { return false; } }
        static List<Was> Missing() { return before.Where(w => Now(w.Path) != "" && Again(Path.GetFileNameWithoutExtension(w.Path).ToLowerInvariant(), w.Path) && !GameLine.IsGame(w.Path) && !Listed(K.Skip, Path.GetFileNameWithoutExtension(w.Path)) && !Runs(w)).Take(12).ToList(); }
        internal static string Names(List<string> l) { return l.Count == 0 ? "" : l.Count == 1 ? l[0] : l.Count <= 4 ? string.Join(", ", l.Take(l.Count - 1)) + " and " + l[l.Count - 1] : string.Join(", ", l.Take(3)) + " and " + (l.Count - 3) + " more"; }
        static void Offer()
        {
            int calm = 0, tries = 0; var t = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) }; t.Tick += delegate
            {
                if (Curtain.Down || App.Tiler == null) { calm = 0; return; } if (++calm < (K.Again == 2 ? 5 : 4)) return; List<Was> l = Missing(); if (l.Count == 0 || K.Again == 0) { t.Stop(); return; } if (K.Again == 2) { t.Stop(); Open(l); return; }
                if (Toast.Own(new Note { App = "Halo", Title = "Go on where you left off?", Text = Names(l.Select(w => w.Name).ToList()) + (l.Count == 1 ? " was" : " were") + " open last time. Click to open " + (l.Count == 1 ? "it" : "them") + " again.", At = DateTime.Now, Go = OpenLast }) || ++tries > 20) t.Stop();
            }; t.Start();
        }
        public static void OpenLast() { Open(Missing()); }
        static void Open(List<Was> l)
        {
            if (l.Count == 0) return; Log.Write("opening " + l.Count + " apps of last time"); int i = 0; Action one = delegate { Was w = l[i++]; if (!Runs(w)) Apps.Open(!string.IsNullOrEmpty(w.Id) ? "shell:AppsFolder\\" + w.Id : Now(w.Path), null); }; one(); if (l.Count == 1) return;
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) }; t.Tick += delegate { if (App.Leaving || i >= l.Count) { t.Stop(); return; } one(); }; t.Start();   // one after another, so the PC stays quick
        }

        // On the page Apps, because that is where people look as well: one line that says how it stands and leads there.
        internal static void Door(SetPage p) { p.Card(new SetLine("\uE8A7", "Where your apps open", K.Places ? "On: the same place, size and screen as last time" : "Off: every app chooses for itself", SetPaint.Icon("\uE76C", 11, SetPaint.Soft)) { MinHeight = 44, Tap = () => p.View.Go("tiling", "Apps open where you left them") }); }
        // ---- Settings > Windows and workspaces
        internal static void Rows(SetPage p)
        {
            p.Section("Where your apps open"); int n = App.Preview ? 3 : App.Tiler == null ? 0 : Missing().Count;
            p.Card(p.Switch("\uE8A7", "Apps open where you left them", "The same place, size and screen as last time. Off lets every app choose for itself. Games always do", () => K.Places, v => { K.Places = v; p.View.Save(); }),
                new SetLine("\uE777", "After starting the PC", "The apps that were open when you switched off. Halo opens the app; what was open in it is up to the app", new SetPick(new[] { "Nothing", "Ask me", "Open them" }, K.Again, i => { K.Again = i; p.View.Save(); dirty = true; })),
                new SetLine("\uE768", "Apps of last time", n == 0 ? "All of them are open, or there were none" : n + (n == 1 ? " is" : " are") + " not open now", n == 0 ? null : SetTap.Button("Open", delegate { if (App.Preview) return; OpenLast(); }, 0)),
                new SetLine("\uE711", "Leave these apps alone", "The names of their programs, with a comma in between", new SetField(K.Skip, "chrome, obs64", null, s => { K.Skip = (s ?? "").Trim(); p.View.Save(); }, true) { Width = 220 }),
                new SetLine("\uE74D", "Forget all places", "Every app then opens where it wants, until you move it again", SetTap.Button("Forget", delegate { if (App.Preview) return; book.Apps.Clear(); eyes.Clear(); dirty = true; Save(); p.View.Again(); }, 0)));
        }

        // TEST ONLY, live: a little program of our own (HALO_TEST_PLACE) on two made-up screens far beside the real ones.
        static void Pump(int ms) { var f = new DispatcherFrame(); var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += delegate { t.Stop(); f.Continue = false; }; t.Start(); Dispatcher.PushFrame(f); }
        static void Live()
        {
            var o = new System.Text.StringBuilder(); int bad = 0; Action<string, bool> ok = (n, r) => { if (!r) bad++; o.AppendLine((r ? "ok    " : "FAIL  ") + n); }; string exe = Environment.GetEnvironmentVariable("HALO_TEST_PLACE") ?? ""; var mine = new List<Process>(); Tiler ti = App.Tiler; var mons = ti.Mons; var wins = ti.Wins.ToList(); bool tiling = Config.Now.Tiling; Func<bool> hand = Hand; AppSet set = Config.Now.AppSet;
            Mon a = new Mon { Handle = new IntPtr(-11), Name = "A", Full = new RECT(10000, 0, 11920, 1080), Work = new RECT(10000, 32, 11920, 1080), Primary = true, Scale = 1 }, b = new Mon { Handle = new IntPtr(-12), Name = "B", Full = new RECT(12500, 0, 13580, 1920), Work = new RECT(12500, 32, 13580, 1920), Scale = 1 }; Func<RECT, string> say = r => r.L + "," + r.T + " " + r.W + "x" + r.H;
            Func<string, IntPtr> open = args => { Process p = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false }); mine.Add(p); for (int i = 0; i < 200; i++) { System.Threading.Thread.Sleep(20); p.Refresh(); IntPtr x = IntPtr.Zero; int id = p.Id; N.EnumWindows(delegate(IntPtr y, IntPtr z) { if (N.Pid(y) == id && N.IsWindowVisible(y) && N.Rect(y).W > 100) { x = y; return false; } return true; }, IntPtr.Zero); if (x != IntPtr.Zero && N.IsWindowVisible(x)) return x; } return IntPtr.Zero; };
            Action<IntPtr> known = h => { Win w = Tiler.Make(h); w.Mon = N.Rect(h).L >= 12400 ? b.Handle : a.Handle; ti.Wins.Add(w); }; Action<IntPtr> close = h => { Process p = mine.Find(x => !x.HasExited && x.Id == N.Pid(h)); if (p != null) { p.Kill(); p.WaitForExit(3000); } ti.Wins.RemoveAll(w => w.H == h); Look(); };
            Action<IntPtr, int, int, int, int> move = (h, x, y, w, t) => { N.SetWindowPos(h, IntPtr.Zero, x, y, w, t, N.NOZORDER | N.NOACTIVATE); System.Threading.Thread.Sleep(60); Win k = ti.Find(h); if (k != null) k.Mon = x >= 12400 ? b.Handle : a.Handle; }; RECT f;
            try
            {
                ti.Mons = new List<Mon> { a, b }; ti.Wins.Clear(); Config.Now.Tiling = false; Config.Now.AppSet = new AppSet(); Hand = () => false; ready = true; book = new Book(); eyes.Clear(); placed.Clear();
                IntPtr h1 = open("10100 100 700 500"); ok("the test window is there", h1 != IntPtr.Zero); ok("first time: nothing known, left alone", !Arrive(h1, out f) && Near(N.Rect(h1), new RECT(10100, 100, 10800, 600), 1)); known(h1); Look(); Look(); move(h1, 12600, 300, 650, 620); Look(); Look(); close(h1); ok("kept when it closes", book.Apps.Count == 1 && book.Apps.Values.First()[0].L == 12600);
                var at = new RECT(12600, 300, 13250, 920); IntPtr h2 = open("10100 100 700 500"); bool did = Arrive(h2, out f); System.Threading.Thread.Sleep(80); ok("opens where it was, on the other screen: " + say(N.Rect(h2)), did && Near(N.Rect(h2), at, 1)); ok("the motion ends at the right place: " + say(f), Near(f, at, 12)); known(h2); Look(); Look();
                IntPtr h3 = open("10300 200 320 240"); did = Arrive(h3, out f); ok("a small second window is left alone", !did && Near(N.Rect(h3), new RECT(10300, 200, 10620, 440), 1)); close(h3);
                IntPtr h4 = open("10400 250 640 600"); ok("no other place left: a second window is left alone", !Arrive(h4, out f)); known(h4); Look(); Look(); close(h4); h4 = open("10100 100 640 600"); did = Arrive(h4, out f); System.Threading.Thread.Sleep(80); ok("two windows, two places: " + say(N.Rect(h4)), did && Near(N.Rect(h4), new RECT(10400, 250, 11040, 850), 1)); known(h4); Look(); Look(); close(h4); close(h2);
                Look(); IntPtr h5 = open("10100 100 700 500 300"); did = Arrive(h5, out f); Pump(1700); ok("a program that moves itself after 0.3 s still ends where it was: " + say(N.Rect(h5)), did && Near(N.Rect(h5), at, 3)); close(h5);
                int looks = 0; Hand = () => ++looks == 3; IntPtr h6 = open("10100 100 700 500"); did = Arrive(h6, out f); Pump(260); move(h6, 10900, 400, 600, 400); Pump(1500); ok("pulled away by hand, short: stays with the hand: " + say(N.Rect(h6)), did && Near(N.Rect(h6), new RECT(10900, 400, 11500, 800), 1)); Hand = () => false; close(h6);
                ti.Mons = new List<Mon> { a }; IntPtr h7 = open("10100 100 700 500"); ok("its screen is gone: left alone", !Arrive(h7, out f) && Near(N.Rect(h7), new RECT(10100, 100, 10800, 600), 1)); close(h7); ti.Mons = new List<Mon> { a, b };
                Config.Now.Tiling = true; IntPtr h8 = open("10100 100 700 500"); ok("tiling on: left alone", !Arrive(h8, out f)); Config.Now.Tiling = false; Config.Now.AppSet.Skip = Path.GetFileNameWithoutExtension(exe); ok("on your own list: left alone", !Arrive(h8, out f)); Config.Now.AppSet.Skip = ""; Config.Now.AppSet.Places = false; ok("switched off: left alone", !Arrive(h8, out f)); Config.Now.AppSet.Places = true; close(h8);
                string cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe"), calc = Path.Combine(Environment.SystemDirectory, "charmap.exe"); before = new List<Was> { new Was { Key = "t1", Name = "Place test", Path = exe, Id = "" }, new Was { Key = "t2", Name = "Prompt", Path = cmd, Id = "" }, new Was { Key = "t3", Name = "Gone", Path = @"C:\No\Such\app.exe", Id = "" }, new Was { Key = "t4", Name = "Characters", Path = calc, Id = "" } };
                foreach (Process p in mine) if (!p.HasExited) { p.Kill(); p.WaitForExit(3000); } var l = Missing(); ok("offered: only what is not open, exists and is no terminal: " + Names(l.Select(w => w.Name).ToList()), l.Count == 2 && l[0].Key == "t1" && l[1].Key == "t4"); IntPtr h9 = open("10100 100 700 500"); ok("not offered while it runs", Missing().Count == 1);
            }
            catch (Exception e) { ok("no error: " + e, false); }
            finally { foreach (Process p in mine) try { if (!p.HasExited) p.Kill(); } catch (Exception) { } ti.Mons = mons; ti.Wins.Clear(); ti.Wins.AddRange(wins); Config.Now.Tiling = tiling; Config.Now.AppSet = set; Hand = hand; ready = false; before = new List<Was>(); }
            o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); File.WriteAllText(Path.Combine(App.outDir, "apps-live.txt"), o.ToString());
        }

        public static void Checks(Dictionary<string, Action> all)
        {
            all["apps-live"] = delegate { if (App.Asked("apps-live")) Live(); }; all["glass-look"] = delegate { if (App.Asked("glass-look")) foreach (string id in new[] { "liquid", "dragon", "" }) { string k = id; SettingsTest.Shoot(1060, 520, "glass-" + (k == "" ? "plain" : k), v => { Config.Now.Theme.Skin = k; if (k != "") Skins.Set(Config.Now, SkinArt.Find(k)); v.Go("look", "Themes"); }, "#8AB4FF"); } }; all["apps-card"] = delegate { if (App.Asked("apps-card")) SettingsTest.Shoot(1060, 1000, "apps-card", v => v.Go("tiling", null), "#8AB4FF"); }; all["apps-door"] = delegate { if (App.Asked("apps-door")) SettingsTest.Shoot(1060, 1100, "apps-door", v => v.Go("apps", null), "#8AB4FF"); };
            all["apps-check"] = delegate
            {
                var o = new System.Text.StringBuilder(); int bad = 0; Action<string, bool> ok = (n, r) => { if (!r) bad++; o.AppendLine((r ? "ok    " : "FAIL  ") + n); }; var l = new List<Spot>(); Func<int, int, int, int, RECT> R = (x, y, w, h) => new RECT(x, y, x + w, y + h); var none = new List<RECT>();
                Remember(l, R(100, 100, 900, 600), false); Remember(l, R(110, 95, 900, 600), false); ok("nearly the same place counts once", l.Count == 1 && l[0].L == 110); Remember(l, R(1000, 200, 800, 700), true); ok("the last one comes first", l.Count == 2 && l[0].Max); for (int i = 0; i < 6; i++) Remember(l, R(i * 60, 400, 500, 400), false); ok("never more than four", l.Count == Most);
                l.Clear(); Remember(l, R(1000, 200, 800, 700), false); Remember(l, R(100, 100, 900, 600), false); ok("first window: the last place", Choose(l, R(0, 0, 400, 300), none).L == 100); ok("second window: the other place", Choose(l, R(0, 0, 820, 690), new List<RECT> { R(100, 100, 900, 600) }).L == 1000); ok("a small extra window is left alone", Choose(l, R(0, 0, 320, 240), new List<RECT> { R(100, 100, 900, 600) }) == null); ok("no more places", Choose(l, R(0, 0, 900, 600), new List<RECT> { R(100, 100, 900, 600), R(1000, 200, 800, 700) }) == null && Choose(null, R(0, 0, 9, 9), none) == null);
                ok("your own list", Listed("chrome, OBS64.exe", "obs64") && Listed("chrome", "Chrome") && !Listed("chrome", "chromium") && !Listed("", "x")); ok("no setups, tools or terminals again", !Again("cmd", @"C:\Windows\System32\cmd.exe") && !Again("app-setup", @"D:\app-setup.exe") && !Again("x", @"C:\Users\Sam\AppData\Local\Temp\x.exe") && !Again("y", "") && Again("notes", @"C:\Apps\notes.exe"));
                ok("an update keeps the place", Same(@"c:\x\discord\app-1.0.9180\discord.exe") == Same(@"c:\x\discord\app-1.0.9201\discord.exe") && Same(@"c:\x\app\y.exe") == @"c:\x\app\y.exe" && Same("spotify_1!App") == "spotify_1!App"); ok("names", Names(new List<string> { "A" }) == "A" && Names(new List<string> { "A", "B" }) == "A and B" && Names(new List<string> { "A", "B", "C", "D", "E" }) == "A, B, C and 2 more"); ok("the invisible border is no mistake", Same(R(0, 32, 960, 1000), R(-7, 32, 974, 1007)));
                var b = new Book(); b.Apps["x"] = l; b.Open.Add(new Was { Key = "x", Name = "X", Path = "p", Id = "" }); var j = new JavaScriptSerializer(); var back = j.Deserialize<Book>(j.Serialize(b)); ok("written and read", back.Apps["x"].Count == 2 && back.Apps["x"][0].W == 900 && back.Open[0].Name == "X"); foreach (string q in new[] { "app location", "app position", "where apps open", "remember window position", "same place", "last place", "waar apps openen", "app locatie", "zelfde plek", "onthouden" }) { var hit = SetView.Hits(q).ToList(); int at = hit.FindIndex(x => x.Row == "Apps open where you left them" || x.Row == "Where your apps open"); ok("found with \u201C" + q + "\u201D: number " + (at + 1), at >= 0 && at < 3); }
                ok("a new PC asks", new AppSet().Places && new AppSet().Again == 1);
                o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); File.WriteAllText(Path.Combine(App.outDir, "apps-check.txt"), o.ToString());
            };
        }
    }
}

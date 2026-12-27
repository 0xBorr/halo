using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using HaloGlow;

namespace HaloSignIn
{
    // Tests. Everything happens in memory or on a separate desktop that is never put in front, so nothing appears on the screens.
    static class Test
    {
        static int good, bad; static void Is(bool ok, string what) { if (ok) good++; else bad++; said.Add((ok ? "ok    " : "FAIL  ") + what); }

        internal static void Checks(Dictionary<string, Action> all)
        {
            all["signin-view-check"] = delegate
            {
                string dir = Halo.App.outDir; good = bad = 0; said.Clear(); Parser(); Song(); CurtainTest(); KeeperTest(); ReadTest(dir); Setup(); said.Insert(0, good + " ok, " + bad + " FAIL"); said.Add(bad == 0 ? "ALL PASSED" : "NOT GOOD"); File.WriteAllLines(Path.Combine(dir, "signin-view-check.txt"), said);
            };
            all["signin-view-pics"] = delegate { if (Halo.App.Asked("signin-view-pics")) Pictures(Halo.App.outDir); };
        }
        static readonly List<string> said = new List<string>();
        static void Song()
        {
            string h = Feed.First + "\n"; DateTime u = new DateTime(2026, 12, 27, 20, 0, 0, DateTimeKind.Utc); var f = new Feed { Title = "Slow <b>Light", Artist = "M\u00F6we", Until = u, Seen = u.AddSeconds(-5), Song_ = true, Battery = true, Hello = true }; Feed r = P(f.Text());
            Is(r != null && r.Title == "Slow bLight" && r.Artist == "M\u00F6we" && r.Until == u && r.Seen == u.AddSeconds(-5) && r.Song_ && r.Battery && r.Hello && !r.Hours_, "a song comes back"); Is(P(h + "song=x\nuntil=99999999999").Until == DateTime.MinValue, "no nonsense time"); Is(P(h + "parts=clock,weather").Title == "" && !P(h + "parts=clock").Battery, "an old file has none of it");
        }
        static void Setup()
        {
            Is(Halo.SignIn.GoodSid("S-1-5-21-1-2-3-1001") && !Halo.SignIn.GoodSid("S-1-5-32-544") && !Halo.SignIn.GoodSid("S-1-1-0") && !Halo.SignIn.GoodSid("x\" on") && !Halo.SignIn.GoodSid(null), "only a real account may write the weather");
            Is(Halo.SignIn.Command(@"C:\A b\H.exe") == "\"C:\\A b\\H.exe\" --signin-service", "the path stands between quotes"); Is(HaloService.Means(7) == true && HaloService.Means(6) == true && HaloService.Means(8) == false && HaloService.Means(5) == false && HaloService.Means(1) == null, "what Windows says about a session");
        }

        // ---- the file
        static Feed P(string s) { byte[] b = Encoding.UTF8.GetBytes(s); return Feed.Parse(b, b.Length); }
        public static Feed Sample(DateTime now, double age, int code)
        {
            var f = new Feed { Name = "Borr", Place = "Sample Town", HasNow = true, Temp = 7, Code = code, Day = now.Hour > 7 && now.Hour < 18, Humid = 71, Wind = 14, Taken = now.ToUniversalTime().AddHours(-age) }; int[] c = { code, 2, 61, 63, 3, 1, 0, 0, 71 }, t = { 7, 7, 6, 6, 5, 4, 3, 2, 1 };
            for (int i = 0; i < 9; i++) { int h = (now.Hour + i) % 24; f.Hours.Add(new Feed.Hour { At = h, Temp = t[i], Code = c[i], Day = h > 7 && h < 18 }); } int[] dc = { 61, 2, 0, 73, 95 }, lo = { 2, 3, -1, -4, 1 }, hi = { 8, 9, 6, 1, 7 }; for (int i = 0; i < 5; i++) f.Days.Add(new Feed.DayItem { Week = ((int)now.DayOfWeek + i) % 7, Low = lo[i], High = hi[i], Code = dc[i] }); return f;
        }
        static void Parser()
        {
            string h = Feed.First + "\n"; Feed s = Sample(new DateTime(2026, 12, 25, 21, 47, 0), 0.2, 2), r = P(s.Text()); Is(r != null && r.Name == "Borr" && r.Place == "Sample Town" && r.HasNow && r.Temp == 7 && r.Hours.Count == 9 && r.Days.Count == 5 && r.Days[2].Low == -1, "own file comes back");
            Is(Feed.Parse(null, 0) == null, "nothing"); Is(P("") == null, "empty"); Is(P("hello") == null, "other file"); Is(P("\uFEFF" + h) == null, "mark at the start"); Is(Feed.Parse(new byte[] { 0xff, 0xfe, 0x80 }, 3) == null, "broken text"); Is(P(h + new string('x', 5000)) == null, "too large"); Is(P(h + new string('\n', 100)) == null, "too many lines"); Is(Feed.Parse(new byte[10], 4000) == null, "count beyond the data");
            foreach (string x in new[] { "now=999,0,1,5,5", "now=5,100,1,5,5", "now=5,0,2,5,5", "now=5,0,1,101,5", "now=5,0,1,5,451", "now=5,0,1,5", "now=5,0,1,5,5,5", "now=--5,0,1,5,5", "now=+5,0,1,5,5", "now=5.5,0,1,5,5", "now=1e1,0,1,5,5", "now=NaN,0,1,5,5", "now= 5,0,1,5,5", "now=99999999999999999999,0,1,5,5", "now=\u0665,0,1,5,5", "now=,,,,", "now=", "now" }) Is(!P(h + x).HasNow, "refuse " + x);
            Is(P(h + "hour=24,1,1,1\nhour=-1,1,1,1").Hours.Count == 0, "hours of the day"); Is(P(h + "day=7,1,2,0\nday=1,9,2,0").Days.Count == 0, "days"); var many = new StringBuilder(h); for (int i = 0; i < 50; i++) many.Append("hour=1,1,1,1\n"); Is(P(many.ToString()).Hours.Count == 12, "never more than 12 hours");
            Is(P(h + "name=" + new string('A', 90)).Name.Length == 24, "long name"); Is(P(h + "name=" + new string('A', 200)).Name == "", "line too long"); Is(P(h + @"name=C:\x\..\y%n<b>{0}").Name == "Cx..ynb0", "marks of paths and code: " + P(h + @"name=C:\x\..\y%n<b>{0}").Name);
            Is(P(h + "name=Bo\u202Err\u0000\t").Name == "Borr", "turning marks"); Is(P(h + "name=Z\u0351\u0352\u0353o\u0300").Name == "Zo", "stacked marks"); Is(P(h + "name=\u0627\u0644\uFDFD\uD83D\uDE00Bo").Name == "Bo", "far letters and pictures"); Is(P(h + "name=J\u00F6rg \u0141").Name == "J\u00F6rg \u0141", "European letters"); Is(P(h + "name=  a   b  ").Name == "a b", "spaces");
            foreach (string x in new[] { "0", "99999999999", "-5", "1e9", "123456789012", "" }) Is(P(h + "taken=" + x).Taken == DateTime.MinValue, "time " + x); Is(P(h + "parts=clock").Clock && !P(h + "parts=clock").Weather, "parts"); Is(!P(h + "parts=").Clock, "no parts");
            var rnd = new Random(5); byte[] own = Encoding.UTF8.GetBytes(s.Text()); bool fine = true; for (int i = 0; i < 200000; i++) { var b = (byte[])own.Clone(); int n = 1 + rnd.Next(6); for (int j = 0; j < n; j++) b[rnd.Next(i % 2 == 0 ? b.Length : 0 + b.Length - 14) + (i % 2 == 0 ? 0 : 14)] = (byte)rnd.Next(256); try { Feed f = Feed.Parse(b, rnd.Next(20) == 0 ? rnd.Next(b.Length) : b.Length); if (f != null && (f.Name.Length > 24 || f.Place.Length > 28 || f.Temp < -90 || f.Temp > 70 || f.Hours.Count > 12 || f.Days.Count > 7)) fine = false; } catch { fine = false; } } Is(fine, "200000 damaged files");
        }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool CreateHardLink(string n, string old, IntPtr a);
        static void ReadTest(string dir)
        {
            string f = Path.GetFullPath(Path.Combine(dir, "feed.txt")), l = Path.GetFullPath(Path.Combine(dir, "feed-link.txt")); File.Delete(l); File.WriteAllText(f, Sample(DateTime.Now, 0, 0).Text()); Is(Feed.Read(f) != null, "read"); if (CreateHardLink(l, f, IntPtr.Zero)) { Is(Feed.Read(l) == null && Feed.Read(f) == null, "a file with two names is refused"); File.Delete(l); } else Is(false, "no link made");
            string j = Path.GetFullPath(Path.Combine(dir, "junction")); var p = Process.Start(new ProcessStartInfo("cmd.exe", "/c mklink /J \"" + j + "\" \"" + Path.GetDirectoryName(f) + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true }); p.WaitForExit(); Is(Directory.Exists(j) && File.Exists(Path.Combine(j, "feed.txt")) && Feed.Read(Path.Combine(j, "feed.txt")) == null, "a folder that points elsewhere is refused"); if (Directory.Exists(j)) Directory.Delete(j);
            File.WriteAllBytes(f, new byte[5000]); Is(Feed.Read(f) == null, "large file"); Is(Feed.Read(@"\\.\nul") == null && Feed.Read(@"\\.\pipe\none") == null && Feed.Read(dir) == null && Feed.Read(f + ".none") == null, "devices, folders, nothing"); File.Delete(f);
        }

        // ---- when the picture is up
        static void CurtainTest()
        {
            var c = new Curtain(); uint t = 0xFFFFF000, input = t; int x = 0; Func<int, bool, Curtain.State> look = delegate(int ms, bool act) { t += (uint)ms; return c.Step(t, input, x, 0, act); };   // starts just before the tick counter begins again at zero
            Action<int> idle = delegate(int ms) { for (int i = 0; i < ms; i += 16) look(16, true); }; Action key = delegate { input = t; look(16, true); look(16, true); look(16, true); input = t; look(16, true); };
            Is(look(0, true) == Curtain.State.Shown, "shows at the start"); idle(200); key(); Is(c.Now == Curtain.State.Shown, "the release of the lock key"); idle(5000); Is(c.Now == Curtain.State.Shown, "stays");
            for (int i = 0; i < 300; i++) { x += 9; input = t; look(16, true); } idle(400); Is(c.Now == Curtain.State.Shown, "moving the mouse does nothing"); for (int i = 0; i < 100; i++) { input = t; look(16, true); } idle(400); Is(c.Now == Curtain.State.Shown, "pushing against the edge does nothing");
            key(); idle(100); Is(c.Now == Curtain.State.Leaving, "a key"); idle(400); Is(c.Now == Curtain.State.Gone, "gone"); idle(59000); Is(c.Now == Curtain.State.Gone, "stays away a minute"); idle(1500); Is(c.Now == Curtain.State.Shown, "comes back"); idle(1300);
            x += 30; input = t; look(16, true); c.Press(); Is(look(16, true) == Curtain.State.Leaving, "a click, also right after moving"); Is(look(10, false) == Curtain.State.Gone, "another desktop in front"); input = t; Is(look(200, true) == Curtain.State.Gone, "Windows' picture taken away by a key: no second cover"); idle(3000);
            c = new Curtain(); input = t; look(16, true); idle(1300); for (int i = 0; i < 12; i++) { input = t; look(16, true); look(16, true); look(16, true); } Is(c.Now == Curtain.State.Leaving || c.Now == Curtain.State.Gone, "somebody who types at once");
            c = new Curtain(true); input = t; Is(look(16, true) == Curtain.State.Gone, "after Halo's own lock screen no second one"); idle(61000); Is(c.Now == Curtain.State.Shown, "but it comes when nobody signs in"); c = new Curtain(); t = 100000; input = t; Is(look(0, false) == Curtain.State.Waiting && look(9000, true) == Curtain.State.Shown, "comes to the front without a key: shows");
        }

        // ---- the service with a made-up Windows
        class Fake : IWorld, IPicture
        {
            public int S = 1, Starts, Kills, C; public bool Lock = true, Ok = true, Dead, Beats = true, Throw; public Start R = Start.Running; public List<string> Said = new List<string>();
            public int Console() { return S; } public bool SignIn(int s) { return Lock; } public bool Allowed() { return Ok; } public void Say(string s) { Said.Add(s); }
            public IPicture Launch(int s, out Start r) { Starts++; if (Throw) throw new Exception("no"); r = R; Dead = false; return R == Start.Running ? this : null; }
            public bool Alive { get { return !Dead; } } public int Code { get { return C; } } public bool Beat() { return Beats; } public void Kill() { Kills++; Dead = true; }
        }
        static void KeeperTest()
        {
            var f = new Fake(); var k = new Keeper(f); k.Look(); Is(k.Running && f.Starts == 1, "boot: starts"); k.Look(); k.Tick(); Is(f.Starts == 1, "only one"); k.Heard(1, false); Is(!k.Running && f.Kills == 1, "sign-in: gone at once"); f.Lock = false; Is(!k.Look(), "nothing to do: no ticking"); k.Heard(1, true); Is(k.Running, "lock"); k.Heard(1, false); k.Heard(1, true); k.Heard(1, true); Is(k.Running && f.Starts == 3, "lock, unlock, lock");
            f.S = 2; f.Lock = true; k.Heard(2, null); Is(k.Running && f.Starts == 4, "other user"); f.S = -1; k.Tick(); Is(!k.Running, "no screen"); f.S = 0; k.Look(); Is(!k.Running, "never in session 0"); f.S = 2; k.Look(); f.Ok = false; k.Tick(); Is(!k.Running, "switch-off file works while it runs"); k.Heard(2, true); Is(!k.Running, "and afterwards"); Is(k.Failures == 0, "none of that is a failure");
            f = new Fake(); k = new Keeper(f); k.Look(); f.Beats = true; k.Tick(); f.Beats = false; int n = 0; while (k.Running && n < 50) { k.Tick(); n++; if (f.Kills > 0) break; } Is(n * 500 <= 3000 && f.Kills == 1, "hang: ended after " + n * 500 + " ms"); Is(k.Failures == 1, "counted");
            for (int i = 0; i < 100; i++) { f.Beats = i < 8; k.Tick(); } Is(k.Failures == 2 && f.Starts == 2 && !k.Running, "second hang: stays off, starts " + f.Starts); k.Heard(1, true); k.Heard(2, null); Is(!k.Running && f.Starts == 2, "until the next boot");
            f = new Fake { C = 12 }; k = new Keeper(f); k.Look(); for (int i = 0; i < 60; i++) { f.Dead = true; k.Tick(); } Is(f.Starts == 2 && !k.Running, "crash: two tries"); f = new Fake { C = 0 }; k = new Keeper(f); k.Look(); for (int i = 0; i < 60; i++) { f.Dead = true; k.Tick(); } Is(f.Starts == 2, "leaving politely counts too");
            f = new Fake { C = 11 }; k = new Keeper(f); k.Look(); for (int i = 0; i < 9; i++) { if (i < 3) f.Dead = true; k.Tick(); } Is(k.Running && k.Failures == 0, "Windows not ready yet: tries again"); f = new Fake { C = 10, Beats = false }; k = new Keeper(f); k.Look(); for (int i = 0; i < 500; i++) { f.Dead = true; k.Tick(); } Is(f.Starts <= 15 && !k.Running, "but not for ever: " + f.Starts); f = new Fake { Throw = true }; k = new Keeper(f); k.Look(); for (int i = 0; i < 60; i++) k.Tick(); Is(f.Starts == 2, "cannot start");
        }

        // ---- moments as pictures, over a made-up desktop or PIN screen
        static void Pictures(string dir)
        {
            using (var g = new Gpu.Device()) foreach (bool tall in new[] { false, true })
                {
                    int w = tall ? 1080 : 1920, h = tall ? 1920 : 1080; string z = tall ? "tall-" : "wide-"; DateTime now = new DateTime(2026, 12, 25, 21, 47, 0);
                    using (var s = new Stage(g, w, h))
                    {
                        s.Light(21.8); s.Weather(2); s.Use(s.Compose(Sample(now, .3, 2), now, true)); foreach (int t in tall ? new[] { 900, 6000 } : new[] { 250, 700, 1150, 6000 }) Save(s, Stage.SignIn(40 + t / 1000.0, t, -1), Path.Combine(dir, z + "in-" + t.ToString("0000") + ".png"), false); foreach (int t in tall ? new[] { 160 } : new[] { 60, 140, 220, 300 }) Save(s, Stage.SignIn(46, 6000, t), Path.Combine(dir, z + "out-" + t.ToString("000") + ".png"), false);
                        foreach (var x in new[] { new { H = 8, C = 73, A = 5.0, N = "snow-dawn" }, new { H = 13, C = 63, A = .2, N = "rain-day" }, new { H = 19, C = 0, A = 0.0, N = "clear-dusk" } }) if (!tall) { DateTime n = now.Date.AddHours(x.H); s.Light(x.H); s.Weather(x.C); s.Use(s.Compose(Sample(n, x.A, x.C), n, true)); Save(s, Stage.SignIn(300, 6000, -1), Path.Combine(dir, z + x.N + ".png"), false); }
                    }
                    using (var s = new Stage(g, w, h)) { s.Light(21.8); s.Greet("Welcome back", "Borr"); foreach (int t in tall ? new[] { 1500, 2700, 3700 } : new[] { 150, 400, 900, 1300, 1700, 2700, 3300, 3600, 3900, 4150 }) Save(s, Stage.Welcome(50 + t / 1000.0, t), Path.Combine(dir, z + "hello-" + t.ToString("0000") + ".png"), true); }
                }
        }
        static void Save(Stage s, Moment m, string file, bool desk)
        {
            using (Bitmap b = s.Shot(m)) using (var o = new Bitmap(b.Width, b.Height, PixelFormat.Format32bppRgb)) using (Graphics g = Graphics.FromImage(o))
            using (var br = new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0, 0, b.Width, b.Height), desk ? Color.FromArgb(60, 90, 120) : Color.FromArgb(20, 60, 110), desk ? Color.FromArgb(150, 100, 90) : Color.FromArgb(10, 20, 50), 60f))
            {
                g.FillRectangle(br, 0, 0, b.Width, b.Height); using (var w = new SolidBrush(Color.FromArgb(190, 240, 240, 245))) if (desk) { g.FillRectangle(w, b.Width * .2f, b.Height * .2f, b.Width * .45f, b.Height * .5f); g.FillRectangle(w, b.Width * .3f, b.Height * .94f, b.Width * .4f, b.Height * .045f); } else { g.FillEllipse(w, b.Width / 2f - 90, b.Height * .3f, 180, 180); g.FillRectangle(w, b.Width / 2f - 140, b.Height * .56f, 280, 34); } g.DrawImage(b, 0, 0, b.Width, b.Height); o.Save(file, ImageFormat.Png);
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Halo
{
    // Pictures and checks for the settings window. Only used by --preview; not needed in the shipped program.
    static partial class SettingsTest
    {
        partial class Fake : ISetSystem
        {
            public readonly Dictionary<string, object> Store = new Dictionary<string, object>(); public readonly List<string> Did = new List<string>(); public int Refuse = -1; public string Ran = ""; Guid plan = new Guid("381b4222-f694-41f0-9685-ff5bb260df2e");
            public object Get(string k, string n) { object v; return Store.TryGetValue(k + "|" + n, out v) ? v : null; }
            public void Put(string k, string n, object v, RegistryValueKind kind) { if (!k.StartsWith("HKCU\\")) throw new UnauthorizedAccessException(); Store[k + "|" + n] = v; Did.Add("put " + n + " " + kind); }
            public void ThemeChanged() { Did.Add("theme"); }
            public int Mode(string d, SetMode m, uint f) { Did.Add("mode " + (m == null ? "back" : m.Size + "@" + m.Hz) + " " + f); return m != null && f == Refuse ? -2 : 0; }
            public int Place(List<SetSpot> l, string main) { Did.Add("place " + main + " " + string.Join(" ", l.Select(s => s.Dev + s.X + "," + s.Y))); return 0; }
            public Guid Plan() { return plan; } public void SetPlan(Guid g) { plan = g; Did.Add("plan"); }
            public uint PowerGet(Guid a, Guid b) { object v; return Store.TryGetValue("p" + b, out v) ? (uint)v : 600; } public void PowerPut(Guid a, Guid b, uint s) { Store["p" + b] = s; Did.Add("power " + s); }
            public void Run(string f, string a) { Ran = f + " " + a; }
        }
        static void Invent()
        { Invent2();
            Func<int, int, int[], IEnumerable<SetMode>> m = (w, h, r) => r.Select(x => new SetMode { W = w, H = h, Hz = x }); var a = new SetScreen { Dev = "A", Name = "Nova 24 Pro", Primary = true, Full = new RECT(0, 0, 1920, 1080), Now = new SetMode { W = 1920, H = 1080, Hz = 165 }, Modes = m(1920, 1080, new[] { 60, 100, 120, 144, 165 }).Concat(m(1600, 900, new[] { 60, 120 })).Concat(m(1280, 720, new[] { 60 })).ToList() };
            var b = new SetScreen { Dev = "B", Name = "Lumen 22", Full = new RECT(-1080, -420, 0, 1500), Now = new SetMode { W = 1080, H = 1920, Hz = 60 }, Modes = m(1080, 1920, new[] { 60, 75 }).ToList() }; SetData.Screens = () => new List<SetScreen> { a, b };
            SetData.Nets = () => new List<SetNet> { new SetNet { Name = "Ethernet", Device = "2.5 Gigabit network adapter", Network = "Home network", Ip = "192.0.2.24", Ip6 = "2001:db8::24", Gateway = "192.0.2.1", Dns = "192.0.2.1, 192.0.2.2", Mac = "00:00:5E:00:53:01", Speed = "1 Gbps", Up = true, Main = true }, new SetNet { Name = "Wi-Fi", Device = "Wireless network adapter", Wifi = true } };
            SetData.Blues = () => new List<SetBlue> { new SetBlue { Name = "Studio headphones", On = true }, new SetBlue { Name = "Desk keyboard" }, new SetBlue { Name = "Game controller" } };
            string[] n = { "Aurora Browser", "Birch Notes", "Cobalt Studio 2026", "Delta Archive", "Ember Chat", "Fjord Maps", "Glyph Editor", "Harbor Sync", "Iris Photo", "Juniper Player", "Kite Launcher", "Lumen Control", "Meadow Mail", "Nimbus Backup", "Onyx Capture", "Pixel Forge" }; SetData.Apps = () => n.Select((x, i) => new SetApp { Name = x, Maker = "Example Software", Kb = (long)(38000 * Math.Pow(1.63, i * 7 % 16)), Command = "\"C:\\Example\\u.exe\"" }).ToList();
            SetData.Boots = () => new[] { "Ember Chat", "Harbor Sync", "Kite Launcher", "Lumen Control" }.Select((x, i) => new SetBoot { Name = x, Value = x, State = "HKCU\\test", Mine = i != 3, On = i % 2 == 0 }).ToList();
            SetData.Pc = () => new SetPc { Name = "HALO-PC", Cpu = "Example 8-Core Processor", Gpu = "Example RTX (12 GB)", Ram = "32 GB, 14 GB in use", Windows = "Windows 11 Pro 26H1 (26300.1)", Up = "1 day 4 h", Drives = new List<SetDrive> { new SetDrive { Letter = "C:", Label = "System", Total = 1000L << 30, Free = 412L << 30 }, new SetDrive { Letter = "D:", Label = "Games", Total = 2000L << 30, Free = 96L << 30 } } };
            SetData.Plans = () => new List<KeyValuePair<Guid, string>> { new KeyValuePair<Guid, string>(new Guid("381b4222-f694-41f0-9685-ff5bb260df2e"), "Balanced"), new KeyValuePair<Guid, string>(Guid.NewGuid(), "High performance") }; SetData.Running = () => new List<string> { "auroraplayer", "embergame" };
            Audio.Apply(new List<AudioDevice> { new AudioDevice { Id = "1", Name = "Desk speakers", Glyph = "\uE7F5", Current = true, Calls = true }, new AudioDevice { Id = "2", Name = "Studio headphones", Glyph = "\uE7F6" } }, new List<AudioDevice> { new AudioDevice { Id = "3", Name = "Desk microphone", Glyph = "\uE720", Input = true, Current = true, Calls = true } }, new AudioLevel { Has = true, Percent = 62 }, new AudioLevel { Has = true, Percent = 80, Muted = true });
        }
        static readonly string[] few = { "examplegame", "samplelauncher", "somethingelse" };
        internal static Config Sample(string acc) { return new Config { Accent = acc, Gap = 0, City = "Utrecht", NeverTile = few.Concat(Enumerable.Range(1, 30).Select(i => "game" + i)).ToList() }; }
        public static void Shoot(int w, int h, string file, Action<SetView> go, string accent)
        {
            var real = Config.Now; var sys = SetSystem.Now; bool sync = SetView.Sync; try
            {
                Config.Now = Sample(accent); SetSystem.Now = new Fake(); ((Fake)SetSystem.Now).Store["HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize|SystemUsesLightTheme"] = 0; ((Fake)SetSystem.Now).Store["HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize|AppsUseLightTheme"] = 0; SetView.Sync = true; Invent(); var v = new SetView();
                var root = new Border { Width = w, Height = h, Child = v, Background = Ui.B(225, 20, 22, 29) }; root.Measure(new Size(w, h)); root.Arrange(new Rect(0, 0, w, h)); go(v); root.UpdateLayout(); App.Shoot(root, w, h, file); v.Leave();
            }
            finally { Config.Now = real; SetSystem.Now = sys; SetView.Sync = sync; }
        }
        internal static ISetSystem Pretend() { var f = new Fake(); foreach (string s in new[] { "SystemUsesLightTheme", "AppsUseLightTheme" }) f.Store["HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize|" + s] = 0; Invent(); return f; }
        internal static void With(Action<SetView> go) { var real = Config.Now; var sys = SetSystem.Now; bool sync = SetView.Sync; try { Config.Now = Sample("#8AB4FF"); SetSystem.Now = Pretend(); SetView.Sync = true; var v = new SetView(); var root = new Border { Width = 1060, Height = 740, Child = v }; root.Measure(new Size(1060, 740)); root.Arrange(new Rect(0, 0, 1060, 740)); go(v); v.Leave(); } finally { Config.Now = real; SetSystem.Now = sys; SetView.Sync = sync; } }
        // The names and explanations of all rows, with made-up data: rows.py turns them into SetRows.cs.
        public static void Rows() { var l = new List<string>(); With(v => { foreach (SetSub x in SetTable.All) try { v.Go(x.Page, x.Name == "" ? null : x.Name); foreach (SetLine y in v.Shown.Lines) if (!string.IsNullOrEmpty(y.Key) && SetTable.Part(x.Page, y.Key) == null) l.Add(x.Page + "|" + y.Key + "|" + y.Sub.Text.Replace("|", " ").Replace("\r", "").Replace("\n", " ")); } catch (Exception e) { l.Add("!" + x.Page + " " + e.Message); } }); System.IO.File.WriteAllLines(System.IO.Path.Combine(Config.Dir, "rows.txt"), l.Distinct()); }
        public static void Page(string id) { Shoot(1060, id == "home" || id == "apps" ? 860 : id == "display" || id == "tiling" || id == "sound" || id == "access" || id == "privacy" || id == "bluetooth" || id == "system" ? 880 : 740, "set-" + id, v => v.Go(id, null), "#F2F4F8"); Shoot(540, 900, "set-" + id + "-540", v => v.Go(id, null), "#8AB4FF"); }

        static int bad, good; static readonly StringBuilder o = new StringBuilder(); static void Is(string what, bool ok) { if (ok) good++; else { bad++; o.AppendLine("FAIL " + what); } }
        public static void Run(string dir)
        {
            var real = Config.Now; var sys = SetSystem.Now; string home = Config.Dir; try
            {
                // startup entries: twelve bytes, as Task Manager writes them
                var t = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc); byte[] off = SetBoot.Bytes(new byte[] { 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, false, t), on = SetBoot.Bytes(off, true, t);
                Is("off bytes", off.Length == 12 && off[0] == 3 && off[1] == 0 && off[2] == 0 && off[3] == 0 && BitConverter.ToInt64(off, 4) == t.ToFileTimeUtc()); Is("on bytes", on.Length == 12 && on[0] == 2 && on.Skip(1).All(b => b == 0)); Is("six", SetBoot.Bytes(new byte[] { 6 }, false, t)[0] == 7 && SetBoot.Bytes(new byte[] { 7 }, true, t)[0] == 6); Is("one", !SetBoot.IsOn(new byte[] { 1 }) && SetBoot.Bytes(new byte[] { 1 }, true, t)[0] == 2); Is("missing is on", SetBoot.IsOn(null) && SetBoot.Bytes(null, false, t)[0] == 3);
                var f = new Fake(); SetSystem.Now = f; var boot = new SetBoot { Value = "X", State = "HKCU\\S", Mine = true, On = true }; boot.Set(false); Is("boot written", !boot.On && !SetBoot.IsOn(f.Get("HKCU\\S", "X")) && f.Did.Last() == "put X Binary"); bool no = false; try { new SetBoot { Value = "Y", State = "HKLM\\S" }.Set(false); } catch (UnauthorizedAccessException) { no = true; } Is("HKLM refused", no && f.Did.Count == 1);
                // theme
                f.Did.Clear(); SetPages.SetFlag("AppsUseLightTheme", false); Is("theme", f.Did.SequenceEqual(new[] { "put AppsUseLightTheme DWord", "theme" }) && !SetPages.Flag("AppsUseLightTheme") && SetPages.Flag("EnableTransparency"));
                // display trial: test, try, then save only on request
                var mode = new SetMode { W = 1920, H = 1080, Hz = 144 }; var now = DateTime.Now; f.Did.Clear(); var tr = new SetTrial(f); Is("try", tr.Try("D", mode, now) && f.Did.SequenceEqual(new[] { "mode " + mode.Size + "@144 2", "mode " + mode.Size + "@144 0" })); Is("waits", !tr.Tick(now.AddSeconds(14.9)) && tr.Left(now) == 15); Is("goes back", tr.Tick(now.AddSeconds(15)) && f.Did.Last() == "mode back 0" && !tr.Open); Is("once", !tr.Tick(now.AddSeconds(16)) && f.Did.Count == 3);
                var L = new RECT(0, 0, 1920, 1080); var P = new RECT(-1080, -420, 0, 1500); var one = new List<RECT> { L }; Func<int, int, int, RECT> fit = (px, py, pull) => SetPlace.Fit(new RECT(px, py, px + 1080, py + 1920), one, pull);
                Is("stays put", fit(-1080, -420, 0).Same(P)); Is("closes the gap", fit(-1300, -300, 0).L == -1080 && fit(-1300, -300, 0).T == -300); Is("never over", fit(100, -200, 0).L == -1080 && fit(1500, -100, 0).L == 1920); Is("one pixel", fit(-1080, -421, 0).T == -421); Is("pull", fit(-1100, -15, 40).T == 0 && fit(-1100, -15, 5).T == -15); Is("keeps touching", SetPlace.Seams(new[] { L, fit(-1080, 5000, 0) }).Count == 1 && SetPlace.Seams(new[] { L, fit(4000, 900, 0) }).Count == 1); Is("above", fit(300, -2500, 0).B == 0);
                var seams = SetPlace.Seams(new[] { L, P }); Is("seam", seams.Count == 1 && seams[0].Same(new RECT(0, 0, 0, 1080))); var two = new List<SetScreen> { new SetScreen { Dev = "A", Full = L, Primary = true }, new SetScreen { Dev = "B", Full = P } }; var sp = SetPlace.Spots(two, new[] { L, P }, 1); Is("main at zero", sp[1].X == 0 && sp[1].Y == 0 && sp[0].X == 1080 && sp[0].Y == 420);
                f.Did.Clear(); var was0 = SetPlace.Spots(two, new[] { L, P }, 0); var want0 = SetPlace.Spots(two, new[] { L, new RECT(-1080, 0, 0, 1920) }, 0); Is("try places", tr.TryPlaces(was0, "A", want0, "A", now) && f.Did.Last() == "place A A0,0 B-1080,0"); Is("places go back", tr.Tick(now.AddSeconds(15)) && f.Did.Last() == "place A A0,0 B-1080,-420" && !tr.Open); tr.TryPlaces(was0, "A", want0, "A", now); int d0 = f.Did.Count; Is("places keep", tr.Keep() && !tr.Tick(now.AddSeconds(60)) && f.Did.Count == d0);
                f.Did.Clear(); tr.Try("D", mode, now); Is("keep", tr.Keep() && f.Did.Last().EndsWith("@144 1") && !tr.Tick(now.AddSeconds(60))); int n0 = f.Did.Count; tr.Back(); Is("no late undo", f.Did.Count == n0); f.Refuse = 2; f.Did.Clear(); Is("refused by test", !tr.Try("D", mode, now) && f.Did.Count == 1); f.Refuse = 0; Is("refused later", !tr.Try("D", mode, now) && f.Did.Last() == "mode back 0"); f.Refuse = 1; tr.Try("D", mode, now); Is("cannot save", !tr.Keep() && f.Did.Last() == "mode back 0"); Is("DEVMODE size", SetSystem.ModeSize == 220);
                // command lines
                string x, a; Func<string, bool> disk = p => p == "C:\\Program Files\\A.exe Tool\\un.exe"; SetApp.Split("\"C:\\A B\\u.exe\" /S /x", disk, out x, out a); Is("quoted", x == "C:\\A B\\u.exe" && a == "/S /x"); SetApp.Split("C:\\Program Files\\A.exe Tool\\un.exe /S", disk, out x, out a); Is("spaces", x == "C:\\Program Files\\A.exe Tool\\un.exe" && a == "/S"); SetApp.Split("MsiExec.exe /I{G}", disk, out x, out a); Is("bare", x == "MsiExec.exe" && a == "/I{G}"); new SetApp { Msi = true, Key = "{G}", Command = "MsiExec.exe /I{G}" }.Uninstall(out x, out a); Is("msi removes", x == "msiexec.exe" && a == "/X{G}");
                Is("times", SetPages.Time(0) == "Never" && SetPages.Time(60) == "1 minute" && SetPages.Time(5400) == "90 minutes" && SetPages.Time(7200) == "2 hours" && SetPages.Times(1234).Contains(1234u) && SetPages.Times(600).Last() == 0); Is("sizes", SetApp.Size(512) == "512 KB" && SetApp.Size(2048) == "2 MB" && SetApp.Size(1572864) == "1.5 GB"); Is("edition", SetPc.Edition("Windows 10 Pro", "25H2", 26200, 5) == "Windows 11 Pro 25H2 (26200.5)"); Is("speed", SetPages.Speed(0) == 0 && SetPages.Speed(280) == 1 && SetPages.Speed(190) == 2 && SetPages.Speed(120) == 3);
                // the real system refuses to write in a preview
                no = false; try { new SetSystem().Put("HKCU\\Software\\HaloTest", "x", 1, RegistryValueKind.DWord); } catch (InvalidOperationException) { no = true; } Is("guard", no); no = false; try { new SetSystem().Mode("x", null, 0); } catch (InvalidOperationException) { no = true; } Is("guard mode", no);
                // every search entry leads to a row that exists, and every Windows page is listed once
                Invent(); SetView.Sync = true; Config.Now = Sample("#8AB4FF"); foreach (var g in SetView.Index.GroupBy(i => i.Page)) { var view = new SetView(); foreach (SetFind i in g) { SetStop to = SetTable.Find(i.Page, i.Row); bool there = to.Known; if (there && to.Row != null) { var pg = new SetPage(view, to.Page); foreach (SetSub sub in SetTable.Of(to.Page)) if ((to.Part ?? "") == sub.Name) sub.Build(pg); there = pg.Lines.Exists(l => l.Key == to.Row); pg.Gone(); } Is("row " + g.Key + "/" + i.Row, there); } }
                var all = SetPages.Grouped(); foreach (var pair in new[] { "boarder games|look/Border around games", "border|look/Border around apps", "rand om games|look/Border around games", "icons desktop|look/Icons on the desktop", "wallpapper|look/Wallpaper" }) { var wish = pair.Split('|'); var h0 = SetView.Hits(wish[0]); Is("finds " + wish[0] + ", first: " + (h0.Count == 0 ? "nothing" : h0[0].Page + "/" + h0[0].Row), h0.Take(3).Any(y => y.Page + "/" + y.Row == wish[1])); } Is("nonsense finds nothing", SetView.Hits("xqzvw").Count == 0); Is("windows pages", all.Count == all.Distinct().Count() && StartPage.All.All(p => all.Contains(p.Uri) || SetRoute.Names.Contains(p.Uri))); Func<string, string> first = q => { var h = SetView.Hits(q); return h.Count == 0 ? "" : h[0].Page + "/" + h[0].Row; }; Is("find gap", first("gap") == "tiling/Window gap"); Is("find hertz", first("hertz") == "display/Refresh rate"); Is("find dutch", first("verwijderen") == "apps/Installed apps" && first("slaapstand") == "power/Put the PC to sleep"); Is("find windows", SetView.Hits("printer").Exists(h => h.Page == "printers")); Is("names", SetView.Named("personal") == "look" && SetView.Named("display") == "display" && SetView.Named("ms-settings:about") == "system" && SetView.Named("nonsense") == ""); Is("find nothing", SetView.Hits("zzqqxx").Count == 0);
                Newer(f);
                // Halo's own file, on a copy
                string copy = Path.Combine(dir, "cfg"); Directory.CreateDirectory(copy); Config.Dir = copy; Config.Now.Gap = 7; Config.Now.NeverTile = new List<string> { "it's&co" }; Config.Save(); Config.Now = new Config(); Config.Load(); Is("config copy", Config.Now.Gap == 7 && Config.Now.NeverTile[0] == "it's&co" && File.Exists(Path.Combine(copy, "halo.json")));
                Config.Dir = home; Config.Now = Sample("#8AB4FF");
                // animated life: pages, typing and closing while everything moves
                SetMo.Force = true; SetView.Sync = false; var life = new SetView(); var box = new Border { Child = life }; Action<int> size = w => { box.Measure(new Size(w, 700)); box.Arrange(new Rect(0, 0, w, 700)); box.UpdateLayout(); }; size(1000); foreach (SetDef d in SetView.Pages) { life.Go(d.Id, null); size(1000); Pump(40); } size(500); Pump(60); life.Type("hz"); Pump(30); life.Type("zzz"); life.Type(""); Pump(60); life.Go("tiling", "Layout"); life.Step(-1); life.Step(1); Pump(200); life.Confirm(mode); Pump(30); life.Answer(false); Pump(200); life.Leave(); SetMo.Force = false; Is("no question left", life.Children.OfType<Grid>().Count() == 0);
                // real reading, only counted and timed
                SetSystem.Now = sys; Time("displays", () => SetSystem.Screens().Sum(s => s.Modes.Count) + " modes, names " + SetSystem.Screens().Count(s => s.Name != "")); Time("network", () => { var l = SetNet.Read(); return l.Count + " adapters, main " + l.Count(n => n.Main && n.Ip != "" && n.Network != ""); }); Time("bluetooth", () => { var l = SetBlue.Read(); return l == null ? "none" : l.Count.ToString(); }); Time("apps", () => { var l = SetApp.Read(); return l.Count + ", with a runnable uninstaller " + l.Count(s => { string p, q; s.Uninstall(out p, out q); return p.IndexOf('\\') < 0 || File.Exists(p); }); }); Time("startup", () => { var l = SetBoot.Read(); return l.Count + ", on " + l.Count(s => s.On) + ", own " + l.Count(s => s.Mine); });
                Time("pc", () => { var p = SetPc.Read(); return new[] { p.Cpu, p.Gpu, p.Ram, p.Windows, p.Up }.Count(s => s != "") + " of 5, drives " + p.Drives.Count; }); Time("power", () => SetSystem.Plans().Count + " plans, screen " + SetPages.Time(sys.PowerGet(SetPages.Video, SetPages.VideoOff)) + ", sleep " + SetPages.Time(sys.PowerGet(SetPages.Sleep, SetPages.SleepAfter)));
                SetView.Sync = false; for (int i = 0; i < 3; i++) Time("open window contents " + (i + 1), () => { var v = new SetView(); var b = new Border { Child = v }; v.Go("halo", null); b.Measure(new Size(1060, 740)); b.Arrange(new Rect(0, 0, 1060, 740)); b.UpdateLayout(); v.Leave(); return "halo page"; });
            }
            catch (Exception e) { bad++; o.AppendLine("CRASH " + e); }
            finally { Config.Now = real; Config.Dir = home; SetSystem.Now = sys; SetMo.Force = false; SetView.Sync = false; }
            File.WriteAllText(Path.Combine(dir, "settings-test.txt"), good + " passed, " + bad + " failed\r\n" + o);
        }
        static void Time(string what, Func<string> f) { var w = System.Diagnostics.Stopwatch.StartNew(); string s; try { s = f(); } catch (Exception e) { s = "ERROR " + e.GetType().Name + " " + e.Message; bad++; } o.AppendLine(what + ": " + s + " (" + w.ElapsedMilliseconds + " ms)"); }
        static void Pump(int ms) { var f = new DispatcherFrame(); var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += delegate { t.Stop(); f.Continue = false; }; t.Start(); Dispatcher.PushFrame(f); }
    }
}

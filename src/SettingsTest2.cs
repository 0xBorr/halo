using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace Halo
{
    // Pictures and checks for the newer pages, the routes, the password sheet, quick settings and "About this PC". Only used by --preview.
    static partial class SettingsTest
    {
        partial class Fake
        {
            public readonly Dictionary<string, int> Knobs = new Dictionary<string, int> { { "speed", 10 }, { "left", 0 }, { "wheel", 3 }, { "double", 500 }, { "delay", 1 }, { "rate", 31 }, { "exact", 0 }, { "sonar", 1 }, { "caret", 2 }, { "cues", 0 }, { "motion", 1 }, { "stay", 5 }, { "sticky", 0 }, { "stickykey", 1 }, { "toggle", 0 }, { "filter", 0 } }; Guid pace;
            public void Tell(string a) { Did.Add("tell " + a); } public int Tuned(string w) { return Knobs[w]; } public void Tune(string w, int v) { Knobs[w] = v; Did.Add("tune " + w + " " + v); }
            public int Dpi(string d, int p) { Did.Add("dpi " + p); return 0; } public int Hdr(string d, bool on) { Did.Add("hdr " + on); return 0; } public void Voice(string a, double p, int m) { Did.Add("voice " + a + " " + p + " " + m); } public void Calls(string id) { Did.Add("calls " + id); } public void Printer(string n) { Did.Add("printer"); }
            public void Wallpaper(string f, int fit) { Did.Add("wall " + fit); } public void Locale(int w, string v) { Did.Add("locale " + v); } public void Layout(IntPtr h) { Did.Add("layout"); } public Guid Pace() { return pace; } public void SetPace(Guid g) { pace = g; Did.Add("pace"); } public void EmptyBin() { Did.Add("bin"); }
            public SetSum CleanTemp(string d, DateTime b) { Did.Add("temp"); return new SetSum(); } public string Unstore(string p) { Did.Add("unstore"); return null; } public string Access(string w) { return "yes"; }
        }
        static void Invent2()
        {
            SetMore.Voices = () => new List<SetVoice> { new SetVoice { Key = "auroraplayer", Name = "Aurora Player", Percent = 74 }, new SetVoice { Key = "embergame", Name = "Ember Game", Percent = 48 }, new SetVoice { Key = "fjordtalk", Name = "Fjord Talk", Percent = 100, Muted = true }, new SetVoice { Key = "*", Name = "System sounds", Percent = 30 } }; SetMore.Format = () => "48 kHz, 24 bit, stereo"; SetMore.Printers = () => new List<SetPrinter> { new SetPrinter { Name = "Studio printer", Main = true } };
            SetMore.Wall = () => new SetWall { File = "C:\\Example\\dunes.jpg" }; SetMore.Beeps = () => new List<string>(); SetMore.Fonts = () => new List<string> { "Arial", "Calibri", "Cambria", "Consolas", "Georgia", "Segoe UI", "Verdana" }; SetMore.Store = () => new List<SetStore> { new SetStore { Name = "Example Notes", Maker = "Example Software", Full = "x" } }; SetMore.Usual = () => new List<SetUsual> { new SetUsual { What = "Web links", App = "Aurora Browser", Glyph = "\uE774" }, new SetUsual { What = "Music", App = "Aurora Player", Glyph = "\uE8D6" } };
            SetMore.Senders = () => new[] { "Aurora Browser", "Ember Chat", "Meadow Mail" }.Select((n, i) => new SetSender { Name = n, Key = "HKCU\\test\\" + n, On = i != 1 }).ToList(); SetMore.Grants = w => new SetGrants { What = w, All = new SetGrant { Key = "HKCU\\test\\" + w, State = "Allow" }, Desktop = new SetGrant { Key = "HKCU\\test\\d" + w, State = "Allow" }, Lately = new List<string> { "Fjord Talk" } };
            SetMore.Space = () => new SetSpace { Temp = new SetSum { Bytes = 1L << 30, Files = 812, Dir = "C:\\Example\\Temp" }, Downloads = new SetSum { Bytes = 9L << 30, Files = 64 }, Bin = new SetSum { Bytes = 40 << 20, Files = 12 } }; SetMore.Update = () => new SetUpdate { Checked = DateTime.Today.AddHours(9), Installed = DateTime.Today.AddDays(-6), Past = new List<SetPast> { new SetPast { Title = "Example update", When = DateTime.Today.AddDays(-6), Ok = true } } };
            SetMore.Waiting = () => new List<string>(); SetMore.Shield = () => new[] { 0, 0, 0 }; SetMore.Me = () => new SetMe { Name = "Sam Example", Login = "sam", Online = true }; SetMore.Clock = () => new SetClock { Zone = "(UTC+01:00) Example", Display = "English", Region = "Netherlands", Boards = new List<SetLang> { new SetLang { Name = "English, US International", Now = true } } };
        }
        static void With(Action a) { var sys = SetSystem.Now; var cfg = Config.Now; bool sync = SetView.Sync; try { SetSystem.Now = new Fake(); Config.Now = Sample("#8AB4FF"); Config.Now.MusicApps = new List<string> { "auroraplayer" }; SetView.Sync = true; Invent(); a(); } finally { SetSystem.Now = sys; Config.Now = cfg; SetView.Sync = sync; } }
        public static void Quick(Bar b) { With(() => QuickSettings.Toggle(b, 1600)); }
        // The control panel in another look: the theme and its accent.
        public static void QuickIn(Bar b, string skin, string accent) { With(() => { Config.Now.Accent = accent; Config.Now.Theme.Skin = skin; Config.Now.Panels.Gear = "net:2,blue:2,quiet:1,dark:1,night:1,shot:1,tiling:2,lock:2,sound:2,bright:2,power:2,snap:0,effects:0,places:0"; PanelParts.EditNext = true; try { QuickSettings.Toggle(b, 1600); } finally { PanelParts.EditNext = false; } }); }
        public static void QuickEdit(Bar b) { PanelParts.EditNext = true; try { With(() => QuickSettings.Toggle(b, 1600)); } finally { PanelParts.EditNext = false; } }
        public static void Mixer(Bar b) { Track was = Media.Now; try { Media.Now = null; With(() => AudioPanel.Toggle(b, 1600)); } finally { Media.Now = was; } }
        public static void About() { With(() => { var v = new AboutView(); v.Fill(SetData.Pc(), SetData.Screens(), 0.44); var back = new Border { Width = AboutView.W, Height = AboutView.H, Background = Ui.B(225, 20, 22, 29), Child = v }; App.Shoot(back, AboutView.W, AboutView.H, "about"); }); }
        static AskSheet Sheet(SetView v, AskLimit l, Func<SecureString, int> test, bool? pin, Action<bool> said) { var s = new AskSheet(v, l, test, () => Task.FromResult(pin), said); s.Open(); return s; }
        public static void Sheets()
        {
            long t = 5000; Shoot(1060, 700, "ask", v => { v.Go("system", null); Sheet(v, new AskLimit(() => t), s => 1326, false, x => { }); }, "#8AB4FF");
            Shoot(1060, 700, "ask-wrong", v => { v.Go("system", null); var s = Sheet(v, new AskLimit(() => t), z => 1326, false, x => { }); s.Box.Password = "made up"; s.Try(); }, "#FFB28C");
        }

        static void Newer(Fake f)
        {
            // routes: every target is a page and a row that exists
            foreach (string g in SetRoute.Goals) { string[] x = g.Split('/'); SetDef d = SetView.Find(x[0]); Is("route page " + g, d != null); if (d == null || x.Length < 2) continue; SetStop to = SetTable.Find(x[0], x[1]); Is("route row " + g, to.Known && to.Page == x[0]); }
            Is("no name twice", !SetRoute.Names.Intersect(SetRoute.Outside.Where((s, i) => i % 2 == 1).SelectMany(s => s.Split(','))).Any()); Is("start pages known", StartPage.All.All(p => SetRoute.Names.Contains(p.Uri) || SetRoute.Outside.Where((s, i) => i % 2 == 1).Any(s => s.Split(',').Contains(p.Uri))));
            Func<string, string, string> go = (t, a) => { string p, r; return SetRoute.To(t, a, out p, out r) ? p + "/" + r : "-"; };
            Is("route sound", go("ms-settings:sound", null) == "sound/Output"); Is("route mixer", go("ms-settings:apps-volume", "") == "sound/Volume per app"); Is("route home", go("ms-settings:", null) == "/"); Is("route about", go("ms-settings:about", null) == "system/"); Is("route default app stays", go("ms-settings:defaultapps?registeredAppUser=x", null) == "-" && go("ms-settings:defaultapps", null) == "apps/Default apps"); Is("route access", go("ms-settings:easeofaccess", null) == "access/");
            Is("route panels", go("control.exe", "mmsys.cpl,,1") == "sound/Input" && go("mmsys.cpl", null) == "sound/Output" && go("control", "/name Microsoft.PowerOptions") == "power/Power plan" && go("rundll32.exe", "shell32.dll,Control_RunDLL main.cpl,@1") == "input/Repeat speed" && go("ncpa.cpl", null) == "network/"); Is("route leaves alone", go("control", "") == "-" && go("appwiz.cpl", ",2") == "-" && go("sysdm.cpl", null) == "-" && go("C:\\Example\\main.cpl", null) == "-" && go("notepad.exe", null) == "-" && go("ms-settings:windowsupdate-action", null) == "-" && go(null, null) == "-");
            var show = SetRoute.Show; string shown = ""; try { SetRoute.Show = (p, r) => shown = p + "/" + r; Is("take", SetRoute.Take("ms-settings:printers", null) && shown == "printers/Default printer" && !SetRoute.Take("calc.exe", null)); } finally { SetRoute.Show = show; }
            var win = SetView.ToWindows; string went = ""; try { SetView.ToWindows = u => went = u; var v = new SetView(); v.Go("network", null); var l = new SetPage(v, "network").Link("VPN", null, "network-vpn", null); l.Tap(); Is("own page leads to Windows", went == "ms-settings:network-vpn"); went = ""; new SetPage(v, "sound").Link("x", null, "privacy-microphone", null).Tap(); Is("another page stays in Halo", went == "" && v.Current == "privacy"); v.Leave(); } finally { SetView.ToWindows = win; }
            Func<string, string> first = q => { var h = SetView.Hits(q); return h.Count == 0 ? "" : h[0].Page + "/" + h[0].Row; }; foreach (string x in new[] { "meldingen=notify", "microfoon=sound", "achtergrond=look", "lettertypen=look", "prullenbak=system", "plaktoetsen=access", "vergrootglas=access", "sneller=power", "tweaks=power", "tijdzone=time", "klembord=input", "afdrukken=printers", "standaardbrowser=apps", "geluid per app=sound", "spelmodus=gaming", "muissnelheid=input" }) { string[] y = x.Split('='); Is("dutch " + x + " -> " + first(y[0]), SetView.Hits(y[0]).Take(3).Any(h => h.Page == y[1])); }
            // sound: music first; accessibility and performance do what they say
            Is("music first", SetMixer.Music("spotify") && !SetMixer.Music("embergame")); f.Did.Clear(); var ap = new SetPage(new SetView(), "access"); SetPages.Easier(ap); var sticky = ap.Lines.Find(l => l.Key == "Sticky keys by pressing Shift five times"); SetPages.Find<SetToggle>(sticky).Flip(); Is("sticky shortcut off", f.Did.SequenceEqual(new[] { "tune stickykey 0" })); int opened = 0; var was = SetPages.OpenTuning; try { SetPages.OpenTuning = () => opened++; var tp = new SetPage(new SetView(), "power"); SetPages.Power(tp); tp.Lines.Find(l => l.Key == "Optimise").Tap(); Is("performance opens the task manager", opened == 1); } finally { SetPages.OpenTuning = was; }
            // the name of the PC
            Func<string, string, string> pc = (n, o) => PcTitle.Say(n, () => o); Is("pc names", pc("DESKTOP-AB12CD3", "Sam") == "Sam\u2019s PC" && pc("LAPTOP-9XK2", "Sam") == "Sam\u2019s PC" && pc("NOVA-PC", "Sam") == "Nova\u2019s PC" && pc("", "") == "This PC" && pc("Workbench", "Sam") == "Workbench\u2019s PC" && pc("PC", "Sam") == "Sam\u2019s PC");
            Guarded();
        }
        // The password sheet, with made-up answers. No real password is ever tried here.
        static void Guarded()
        {
            long now = 1000000; var lim = new AskLimit(() => now); Is("limit three", lim.Take() && lim.Take() && lim.Left == 1 && lim.Take() && !lim.Take() && lim.Wait == AskLimit.First); now += AskLimit.First * 1000L - 1; Is("limit holds", !lim.Take()); now += 1; Is("limit opens", lim.Left == 3 && lim.Wait == 0); lim.Take(); lim.Take(); lim.Take(); Is("second pause is longer", lim.Wait == AskLimit.Later); now += AskLimit.Later * 1000L; Is("opens again", lim.Take()); lim.Right(); Is("right clears", lim.Left == 3);
            lim.Take(); lim.Take(); now += AskLimit.Later * 1000L; Is("old mistakes fade", lim.Left == 3); lim.Take(); lim.Take(); lim.Take(); lim.Refund(); Is("not Windows' fault", lim.Wait == 0 && lim.Left == 1);
            var v = new SetView(); v.Go("system", null); int kids = v.Children.Count; int said = 0; bool yes = false; Action<bool> hear = ok => { said++; yes = ok; }; int calls = 0; int len = 0; bool gone = false; SecureString kept = null; int reply = 1326; Func<SecureString, int> test = s => { calls++; len = s.Length; kept = s; return reply; }; lim = new AskLimit(() => now);
            var a = Sheet(v, lim, test, null, hear); a.Try(); Is("empty is no try", calls == 0 && lim.Left == 3); a.Box.Password = "made up 1"; a.Try(); Is("wrong", calls == 1 && len == 9 && said == 0 && a.Box.SecurePasswordLength() == 0 && a.Said.Contains("2 tries")); try { gone = kept.Length < 0; } catch (ObjectDisposedException) { gone = true; } Is("copy wiped", gone);
            a.Close(false); Is("cancel is a no", said == 1 && !yes && v.Children.Count == kids && AskSheet.Now == null); a.Close(true); Is("only one answer", said == 1); a = Sheet(v, lim, test, null, hear); Is("closing does not reset", lim.Left == 2); a.Box.Password = "x"; a.Try(); a.Box.Password = "x"; a.Try(); Is("pause", calls == 3 && a.Said.StartsWith("Three times") && !a.Box.IsEnabled); a.Box.Password = "x"; a.Try(); Is("shut while paused", calls == 3); a.Pin(); Is("no PIN is no yes", !a.Closed && said == 1); a.Close(false);
            a = Sheet(v, lim, test, true, hear); a.Pin(); Is("PIN works in the pause", yes && a.Closed && said == 3); now += AskLimit.First * 1000L; reply = 0; yes = false; a = Sheet(v, lim, test, false, hear); a.Box.Password = "right"; a.Try(); Is("right", yes && a.Closed && lim.Left == 3 && a.Box.SecurePasswordLength() == 0); yes = false; reply = 5; a = Sheet(v, lim, test, false, hear); a.Box.Password = "y"; a.Try(); Is("error is no yes and no try", !yes && !a.Closed && lim.Left == 3); a.Close(false);
            a = Sheet(v, lim, s => { throw new InvalidOperationException(); }, false, hear); a.Box.Password = "y"; a.Try(); Is("a crash is no yes", !yes && !a.Closed); int before = said; Privacy.SayDropped(); Is("nobody waits any more", a.Closed && said == before + 1 && !yes); Is("keys stay with the sheet", !v.Key(System.Windows.Input.Key.F, System.Windows.Input.ModifierKeys.None));
            bool? real = null; new HaloCheck().Ask(new IntPtr(1), x => real = x); Is("the real sheet refuses in a preview", real == false); v.Leave();
        }
    }
}

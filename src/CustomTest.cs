using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Text; using System.Windows; using System.Windows.Controls; using System.Windows.Media;
namespace Halo
{
    // Checks and pictures of tabs, themes, switches, the music volume and the guide. Everything made up; nothing on screen, nothing real is changed.
    static class CustomTest
    {
        static readonly string[] tabbed = { "look", "sound", "setup", "privacy", "apps" };   // pages with other pages behind their rows
        // Several settings views in one picture.
        static void Sheet(string file, int cols, int w, int h, string accent, List<Action<SetView>> go)
        {
            var real = Config.Now; var sys = SetSystem.Now; bool sync = SetView.Sync; var views = new List<SetView>(); try
            {
                Config.Now = SettingsTest.Sample(accent); SetSystem.Now = SettingsTest.Pretend(); SetView.Sync = true; int rows = (go.Count + cols - 1) / cols; var g = new WrapPanel { Width = cols * (w + 10), Background = Ui.B(255, 60, 66, 84) }; int W = cols * (w + 10), H = rows * (h + 10);
                foreach (var a in go) { var v = new SetView(); views.Add(v); var b = new Border { Width = w, Height = h, Margin = new Thickness(5), Child = v, Background = Ui.B(225, 20, 22, 29) }; g.Children.Add(b); } g.Measure(new Size(W, H)); g.Arrange(new Rect(0, 0, W, H)); for (int i = 0; i < go.Count; i++) go[i](views[i]); g.UpdateLayout(); App.Shoot(g, W, H, file); foreach (var v in views) v.Leave();
            }
            finally { Config.Now = real; SetSystem.Now = sys; SetView.Sync = sync; }
        }
        public static void Tabs(string dir, string only) { foreach (string id in tabbed.Where(x => only == null || only.Split('+').Contains(x))) { string page = id; Sheet("tabs-" + id, 3, 820, 900, "#8AB4FF", SetTable.Of(id).Where(x => x.Name != "").Select(x => (Action<SetView>)(v => v.Go(page, x.Name))).ToList()); } Sheet("tabs-narrow", 4, 420, 700, "#FFB28C", SetTable.Of("look").Select(x => (Action<SetView>)(v => v.Go("look", x.Name))).ToList()); }

        static int bad, good; static StringBuilder o; static void Is(string what, bool ok) { if (ok) good++; else bad++; o.AppendLine((ok ? "ok   " : "FAIL ") + what); }
        public static void Run(string dir)
        {
            o = new StringBuilder(); bad = good = 0; foreach (Action a in new Action[] { ThemeCheck, PartCheck, VoiceCheck, GuideCheck }) try { a(); } catch (Exception e) { bad++; o.AppendLine("FAIL crash " + e); }
            o.AppendLine(bad == 0 ? "ALL PASSED (" + good + ")" : bad + " FAILED"); File.WriteAllText(Path.Combine(dir, "custom-check.txt"), o.ToString());
        }
        static void ThemeCheck()
        {
            string arranged = ArrangeBoard.Check(); Is("arranging: " + arranged, arranged == null);
            var real = Config.Now; try
            {
                Config.Now = new Config(); Is("the normal look is unchanged", Math.Abs((int)(Themes.Shade(0x9A1C1614) >> 24) - 0x9A) < 5 && (Themes.Shade(0xD81C1614) & 0xFFFFFF) == 0x1C1614 && Math.Abs((int)(Themes.Shade(0xB0140F0C) >> 24) - 0xB0) < 5 && Themes.Current == "halo" && Themes.Corner == 2 && Ui.B(252, 37, 39, 48).ToString() == "#FC252730"); Is(Themes.Ready + " themes and 24 accents", Themes.All().Count == Themes.Ready + 1 && Themes.Accents.Length == 24 && Themes.Accents.Distinct().Count() == 24 && Themes.AccentNames.Length == 24);
                foreach (string id in Themes.All().Select(t => t.Id).ToList()) { Theme t = Themes.All().Find(x => x.Id == id); if (id == "wallpaper") continue; Themes.Apply(id); Is("theme " + t.Name + " is the one in use", Themes.Current == id); foreach (int g in new[] { 0, t.Glass, 100 }) { Config.Now.Theme.Glass = g; Read(t.Name + ", glass " + g); } }
                foreach (string a in Themes.Accents) { Color c; Themes.Read(a, out c); Is("accent " + a + " " + Themes.Contrast(Themes.Ink(c), c).ToString("0.0"), Themes.Contrast(Themes.Ink(c), c) >= 4.5 && Themes.Contrast(Color.FromRgb(24, 27, 36), c) >= 4.5 && Themes.FitAccent(c) == c); }
                double least = 99; for (double x = 0; x <= 1; x += 0.05) for (double y = 0; y <= 1; y += 0.1) { Color c = SetPages.AccentAt(x, y); least = Math.Min(least, Themes.Contrast(Color.FromRgb(24, 27, 36), c)); Config.Now.Accent = Themes.Hex(c); Config.Now.Theme.Tint = Themes.Hex(SetPages.TintAt(x, y)); Config.Now.Theme.Glass = 0; Worst(); } Is("any picked colour stays readable " + least.ToString("0.0"), least >= 4.5 && worst >= 4.5);
                Config.Now = new Config(); Config.Now.Accent = "#FF9AE0"; Config.Now.Theme.Corners = 0; Is("own theme is kept", Themes.Keep(" Mine ") && Themes.Current == "own:Mine" && !Themes.Keep("  ")); Themes.Apply("ocean"); Themes.Apply("own:Mine"); Is("and comes back", Config.Now.Accent == "#FF9AE0" && Themes.Corner == 1); string s = new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(Config.Now); var back = new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Config>(s); Is("saved and read again", back.Theme.Own.Count == 1 && back.Theme.Corners == 0); Themes.Forget("own:Mine"); Is("and can go", Themes.All().Count == Themes.Ready + 1);
                back = new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Config>("{\"Theme\":null}"); Is("nothing saved is the normal look", back.Theme.Tint == Themes.Plain); back = new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Config>("{\"Theme\":{\"Tint\":\"x\",\"Glass\":900,\"Own\":[null]}}"); Is("nonsense is put right", back.Theme.Tint == Themes.Plain && back.Theme.Glass == 50 && back.Theme.Own.Count == 0);
                foreach (var x in new[] { new { C = Color.FromRgb(200, 90, 30), Lo = 5.0, Hi = 40.0 }, new { C = Color.FromRgb(30, 90, 200), Lo = 200.0, Hi = 235.0 } }) { var px = new byte[64 * 4]; for (int i = 0; i < 64; i++) { px[i * 4] = i < 40 ? x.C.B : (byte)128; px[i * 4 + 1] = i < 40 ? x.C.G : (byte)128; px[i * 4 + 2] = i < 40 ? x.C.R : (byte)128; px[i * 4 + 3] = 255; } Theme t = Themes.FromPixels(System.Windows.Media.Imaging.BitmapSource.Create(8, 8, 96, 96, PixelFormats.Bgra32, null, px, 32)); Color c; Themes.Read(t.Accent, out c); double h, sa, l; Themes.ToHsl(c, out h, out sa, out l); Is("the colour of a wallpaper: " + t.Accent, h >= x.Lo && h <= x.Hi); }
                Is("a grey wallpaper gives grey", Themes.FromPixels(System.Windows.Media.Imaging.BitmapSource.Create(8, 8, 96, 96, PixelFormats.Bgra32, null, Enumerable.Repeat((byte)90, 256).ToArray(), 32)).Accent == "#C3CAD6");
            }
            finally { Config.Now = real; }
        }
        // Presses a combination on Halo's own keyboard brain. Returns what Halo did, "" = Windows gets the key.
        static string Press(uint vk, bool win, bool shift, bool ctrl)
        {
            var down = new HashSet<int>(); string did = ""; bool mask = false, kept = false; var b = new KeyBrain { Held = k => down.Contains(k), Do = (s, n) => did = s, Mask = () => mask = true, Spaces = () => 9 }; uint t = 1000; Action<int> press = k => { if (b.Key((uint)k, true, t)) kept = true; down.Add(k); }; if (ctrl) press(0x11); if (shift) press(0x10); if (win) press(0x5B); if (vk != 0) press((int)vk); if (vk != 0) { b.Key(vk, false, t + 50); down.Remove((int)vk); } if (win) { down.Remove(0x5B); b.Key(0x5B, false, t + 90); }
            return did != "" && (kept || vk == 0) ? did : did == "" && kept == mask ? "" : "half: " + did + kept + mask;
        }
        static void PartCheck()
        {
            var real = Config.Now; try
            {
                Config.Now = new Config(); Is("everything is on at first, keyboard sounds are not", Parts.AllOn && !Parts.Find("keys").Get()); Is("no name is used twice", Parts.All.Select(p => p.Id).Distinct().Count() == Parts.All.Length && Parts.All.Select(p => p.Name).Distinct().Count() == Parts.All.Length);
                foreach (PartDef p in Parts.All) { bool was = p.Get(); Parts.Set(p.Id, !was); bool other = p.Get() == !was; int off = Parts.All.Count(x => x.Id != "keys" && !x.Get()); Parts.Set(p.Id, was); Is("switch " + p.Name + ": off and on again", other && p.Get() == was && off == (p.Id == "keys" ? 0 : 1)); }
                Parts.Set("bar", false); Parts.Set("dock", false); Is("the last way in is refused", !Parts.Set("search", false) && Parts.On("search") && Parts.Set("dock", true) && Parts.Set("search", false) && !Parts.Set("dock", false)); Is("also when halo.json says so", new PartSet { Off = new List<string> { "bar", "dock", "search" } }.Has("bar")); Parts.Restore(); Is("everything back on", Parts.AllOn && Parts.On("search"));
                Config.Now.Moves.Open = "unfold"; Config.Now.Moves.Close = "ash"; Parts.Set("fold", false); Is("window motion off", Config.Now.Moves.Open == "none" && Config.Now.Moves.Close == "none"); Parts.Set("fold", true); Is("and back to what it was", Config.Now.Moves.Open == "unfold" && Config.Now.Moves.Close == "ash");
                Config.Now.PlainApps = true; Is("the old switch for own apps counts", !Parts.Find("calc").Get()); Parts.Set("calc", true); Is("one of them on leaves the others off", Parts.Find("calc").Get() && !Parts.Find("notes").Get() && !Parts.App("Microsoft.WindowsNotepad_8wekyb3d8bbwe!App") && Parts.App("Microsoft.WindowsCalculator_8wekyb3d8bbwe!App"));
                var js = new System.Web.Script.Serialization.JavaScriptSerializer(); Config.Now = new Config(); Parts.Set("run", false); Is("saved and read again", !js.Deserialize<Config>(js.Serialize(Config.Now)).Parts.Has("run") && js.Deserialize<Config>("{\"Parts\":null}").Parts.Has("run"));
                var keys = new[] { new { P = "search", V = 0u, S = false, C = false, W = true, D = "start" }, new { P = "search", V = 0x20u, S = false, C = false, W = true, D = "launcher" }, new { P = "files", V = 0x45u, S = false, C = false, W = true, D = "files" }, new { P = "run", V = 0x52u, S = false, C = false, W = true, D = "run" }, new { P = "bell", V = 0x4Eu, S = false, C = false, W = true, D = "notify" }, new { P = "snip", V = 0x53u, S = true, C = false, W = true, D = "snip" }, new { P = "snip", V = 0x2Cu, S = false, C = false, W = false, D = "snip" }, new { P = "tasks", V = 0x1Bu, S = true, C = true, W = false, D = "tasks" }, new { P = "volume", V = 0xAFu, S = false, C = false, W = false, D = "volup" }, new { P = "winkeys", V = 0x25u, S = false, C = false, W = true, D = "focus" }, new { P = "winkeys", V = 0x33u, S = true, C = false, W = true, D = "send" }, new { P = "winkeys", V = 0x51u, S = false, C = false, W = true, D = "close" } };
                foreach (var k in keys) { Config.Now = new Config(); string on = Press(k.V, k.W, k.S, k.C); Parts.Set(k.P, false); string off = Press(k.V, k.W, k.S, k.C); string still = Press(0x49, true, false, false); Is("key for " + k.D + ": Halo's when on, Windows' own when off" + (on == k.D && off == "" ? "" : " (" + on + " / " + off + ")"), on == k.D && off == "" && still == "settings"); }
                var b = new Bar(App.Tiler.Mons[0]); Config.Now = new Config(); b.Choose(); var tree = new List<FrameworkElement>(); Action<DependencyObject> walk = null; walk = x => { var f = x as FrameworkElement; if (f != null) tree.Add(f); foreach (object c in LogicalTreeHelper.GetChildren(x)) if (c is DependencyObject) walk((DependencyObject)c); }; walk((DependencyObject)b.Content); Func<int> seen = () => tree.Count(f => f.Visibility == Visibility.Visible); int all = seen(); foreach (string id in new[] { "spaces", "title", "layout", "tray", "sound", "network", "gear", "bell" }) { Parts.Set(id, false); b.Choose(); Is("top bar without " + id, seen() == all - 1); Parts.Set(id, true); b.Choose(); } Is("top bar complete again", seen() == all); b.Close();
                Config.Now = new Config(); Is("search finds a switch", SetView.Hits("switch off dock").Concat(SetView.Hits("features")).Any(f => f.Row == "Turn everything back on" || f.Row == "Feature: Dock"));
            }
            finally { Config.Now = real; }
        }
        static void VoiceCheck()
        {
            var sets = new List<string>(); SetVoice now = new SetVoice { Percent = 40 }; string asked = ""; int fits = 0; try
            {
                MusicVoice.Fake = id => { asked = id; return now == null ? null : new SetVoice { Key = id, Percent = now.Percent, Muted = now.Muted }; }; MusicVoice.FakeSet = (id, p, m) => sets.Add(id + " " + p + " " + m); var b = new MusicBar(() => fits++); var song = MusicPreview.Sample();
                Is("hidden before a song", !b.Has && b.Visibility == Visibility.Collapsed); b.For(song); Is("asks the app that plays", asked == song.AppId && b.Has && b.Percent == 40 && fits == 1); now.Percent = 65; b.For(song); Is("follows the Windows mixer", b.Percent == 65);
                b.Put(30); Is("moves only that app", sets.Last() == song.AppId + " 30 -1"); now.Percent = 65; b.For(song); Is("does not jump back while you drag", b.Percent == 30); b.Mute(); Is("mute", b.Muted && sets.Last() == song.AppId + " -1 1"); b.Put(20); Is("moving it brings the sound back", !b.Muted && sets.Last() == song.AppId + " 20 0");
                var c = new MusicBar(() => fits++); c.For(song); now = null; c.For(song); Is("goes away without a sound session", !c.Has && c.Visibility == Visibility.Collapsed); c.For(null); Is("no song, no slider", !c.Has); Is("looks at nothing when not on screen", !b.Live && !c.Live);
                Func<int, double, bool, KeyValuePair<int, SetVoice>> v = (s, p, m) => new KeyValuePair<int, SetVoice>(s, new SetVoice { Percent = p, Muted = m }); Is("several sessions: the one that plays", MusicVoice.Best(new List<KeyValuePair<int, SetVoice>> { v(0, 100, false), v(1, 35, false), v(0, 80, true) }).Percent == 35 && MusicVoice.Best(new List<KeyValuePair<int, SetVoice>>()) == null);
            }
            finally { MusicVoice.Fake = null; MusicVoice.FakeSet = null; }
        }
        static void GuideCheck()
        {
            var real = Config.Now; try
            {
                Config.Now = new Config(); foreach (bool tile in new[] { false, true }) { Config.Now.Tiling = tile; foreach (GuideKey k in GuideText.Keys()) { string did = Press(k.Vk, k.Win, k.Shift, k.Ctrl); Is("guide: " + (tile ? "tiled, " : "") + k.Keys + " does " + k.Do + (did == k.Do ? "" : " (" + did + ")"), did == k.Do); } }
                var known = new HashSet<string>(GuideText.Keys().Select(k => k.Do)); var all = new List<string>(); foreach (bool s in new[] { false, true }) foreach (bool c in new[] { false, true }) for (uint vk = 0x08; vk < 0x5B; vk++) if (vk != 0x10 && vk != 0x11 && vk != 0x12) { string d = Press(vk, true, s, c); if (d != "" && !known.Contains(d)) all.Add(d + " " + vk.ToString("X")); } Is("the guide has every shortcut with the Windows key" + (all.Count > 0 ? ": " + string.Join(", ", all) : ""), all.Count == 0);
                foreach (GuideChapter c in GuideText.All) { var v = new GuideView(); v.Go(c.Id); v.Measure(new Size(900, 700)); v.Arrange(new Rect(0, 0, 900, 700)); Is("chapter " + c.Name, v.Current == c.Id && v.Rows >= 2); }
                foreach (string q in new[] { "sneltoetsen", "wifi", "helderheid", "afsluiten", "halo windows", "spotify", "meldingen", "taakbeheer", "rgb", "screenshot", "win e", "werkblad", "kleur" }) Is("guide finds " + q, GuideText.Search(q).Count > 0);
                foreach (string pair in "background>look|achtergrond veranderen>look|how do i change the wallpaper>look|behang>look|taakbalk>look|taskbar>look|speaker>sound|koptelefoon>sound|sound effects>sound|hoe maak ik mijn pc sneller>power|fps boost>power|remove apps>apps|autostart>apps|wachtwoord>account|blauw licht>display|beeldscherm>display|wifi>network|meldingen uitzetten>notify|meldingsgeluid>sound|niet storen>notify|factory reset>setup|hotkeys>guide|tijdzone>time|camera>privacy|muis>input|split screen>tiling|opslag>system|hibernate>power|vergrendelscherm>look|rounded corners>look".Split('|')) { string[] x = pair.Split('>'); var h = SetView.Hits(x[0]); int at = h.FindIndex(y => y.Page == x[1]); Is("search: " + x[0] + " leads to " + x[1] + (at >= 0 && at < 4 ? "" : " (got " + string.Join(", ", h.Take(4).Select(y => y.Page + "/" + y.Row)) + ")"), at >= 0 && at < 4); }
                { string bad1 = NoteSound.Check(); Is("notification sound: set, changed, quiet, put back" + (bad1 == "" ? "" : " (" + bad1 + ")"), bad1 == ""); foreach (string n in NoteSound.Names.Take(4)) { SoundClip c = SoundMaker.Note(n); Is("notification " + n + " is soft and short", c.Data.Length < 48000 * 2.6 && c.Data.Take(48).Max(x => Math.Abs(x)) < SoundMaker.Peak(c) * 0.3 && NoteSound.Make(n, 65).Length > 20000); File.WriteAllBytes(Path.Combine(App.outDir, "note-" + n + ".wav"), NoteSound.Make(n, 65)); } }
                { var w = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 20; i++) SetView.Hits("achtergrond veranderen"); o.AppendLine("one search: " + (w.ElapsedMilliseconds / 20.0).ToString("0.0") + " ms"); Is("search nonsense finds nothing", SetView.Hits("qzxwvk").Count == 0); }
                foreach (string q in new[] { "gids", "uitleg", "help", "sneltoetsen", "guide" }) Is("search finds the guide with " + q, StartFind.Score(StartFind.Fold(q), Guide.Term) > 0 && SetView.Hits(q).Any(h => h.Page == "guide"));
                var rows = new[] { "halo|Theme", "halo|Turn everything back on", "halo|Weather city", "halo|Window previews", "halo|Dock size", "tiling|Places for windows", "tiling|Tile windows", "halo|Opening and minimising", "sound|Volume of your music", "halo|Announce new songs", "halo|Music apps", "sound|Sound when you type", "halo|Quiet", "halo|Halo pop-ups", "halo|Living lock screen", "halo|Feature: Brightness follows the power mode", "guide|Guide in its own window" };
                SettingsTest.With(v => { foreach (string r in rows) { string[] a = r.Split('|'); v.Go(a[0], a[1]); SetStop to = SetTable.Find(a[0], a[1]); Is("the guide's button lands on " + a[1], to.Known && v.Current == to.Page && v.Part == to.Part && (to.Row == null || v.Shown.Lines.Any(l => l.Key == to.Row))); } });
            }
            finally { Config.Now = real; }
        }
        public static void Guides()
        {
            Action<string, int, int, int, IEnumerable<Action<GuideView>>> sheet = (file, cols, w, h, go) => { var l = go.ToList(); int W = cols * (w + 10), H = (l.Count + cols - 1) / cols * (h + 10); var g = new WrapPanel { Width = W, Background = Ui.B(255, 60, 66, 84) }; var vs = l.Select(a => new GuideView()).ToList(); foreach (var v in vs) g.Children.Add(new Border { Width = w, Height = h, Margin = new Thickness(5), Child = v, Background = Ui.B(225, 20, 22, 29) }); g.Measure(new Size(W, H)); g.Arrange(new Rect(0, 0, W, H)); for (int i = 0; i < l.Count; i++) l[i](vs[i]); g.UpdateLayout(); App.Shoot(g, W, H, file); };
            var all = GuideText.All.Select(c => (Action<GuideView>)(v => v.Go(c.Id))).ToList(); sheet("guide-1", 3, 820, 660, all.Take(6)); sheet("guide-2", 3, 820, 660, all.Skip(6).Take(6)); sheet("guide-3", 3, 820, 1500, all.Skip(12).Concat(new Action<GuideView>[] { v => v.Find("volume") })); sheet("guide-narrow", 5, 420, 620, all.Take(10));
        }
        public static void Music(Bar b)
        {
            try { MusicVoice.Fake = id => new SetVoice { Key = id, Percent = 62 }; Media.Now = MusicPreview.Sample(); Flyout.Open = null; Flyout.LastTag = ""; Panels.Calendar(b); Flyout.Open = null; Flyout.LastTag = ""; AudioPanel.Toggle(b, 1600); Sheet("music-settings", 2, 820, 640, "#8AB4FF", new List<Action<SetView>> { v => v.Go("sound", "Volume of your music"), v => { Media.Now = null; v.Go("sound", "Volume of your music"); } }); }
            finally { MusicVoice.Fake = null; Media.Now = null; }
        }
        public static void Tall(Bar b)
        {
            Sheet("tall", 2, 820, 1500, "#8AB4FF", new List<Action<SetView>> { v => v.Go("halo", "Theme"), v => v.Go("halo", "Turn everything back on") }); Sheet("tall-narrow", 4, 420, 1500, "#8AB4FF", new List<Action<SetView>> { v => v.Go("halo", "Theme"), v => v.Go("halo", "Turn everything back on"), v => v.Go("sound", "Volume of your music"), v => v.Go("sound", "Sound when you type") });
            var real = Config.Now; try { Config.Now = SettingsTest.Sample("#8AB4FF"); foreach (string id in new[] { "spaces", "layout", "tray", "network", "beats", "date" }) Parts.Set(id, false); b = new Bar(App.Tiler.Mons[0]); b.Choose(); b.Fill(); var c = (FrameworkElement)b.Content; b.Content = null; App.Shoot(c, 1500, 32, "bar-less"); b.Close(); } finally { Config.Now = real; }
            var fold = new MixerFold(200, null); fold.Open(true); App.Shoot(fold, 326, 260, "mixer-open"); fold.Open(false);
        }
        static double worst = 99;
        // Letters over the glass over a completely white wallpaper: the hardest case there is.
        static double Worst()
        {
            double w = 99; foreach (uint shade in new uint[] { 0x9A1C1614, 0xCC1C1614, 0xD81C1614 }) { uint c = Themes.Shade(shade); Color back = Themes.Over(Color.FromRgb((byte)c, (byte)(c >> 8), (byte)(c >> 16)), (c >> 24) / 255.0, Colors.White); w = Math.Min(w, Themes.Contrast(Themes.Over(Colors.White, 240 / 255.0, back), back)); if (shade >> 24 > 0xC0) w = Math.Min(w, Themes.Contrast(Themes.Over(Colors.White, 150 / 255.0, back), back)); } worst = Math.Min(worst, w); return w;
        }
        static void Read(string what) { double w = Worst(); Color tint; Themes.Read(Config.Now.Theme.Tint, out tint); Is(what + ": letters " + w.ToString("0.0") + ", accent " + Themes.Contrast(Ui.Accent, tint).ToString("0.0"), w >= 4.5 && Themes.Contrast(Ui.Accent, tint) >= 4.5 && Themes.Contrast(Themes.Ink(Ui.Accent), Ui.Accent) >= 4.5); }
        static bool Seen(FrameworkElement e) { for (DependencyObject x = e; x != null; x = LogicalTreeHelper.GetParent(x) ?? VisualTreeHelper.GetParent(x)) { var u = x as UIElement; if (u != null && u.Visibility != Visibility.Visible) return false; if (x is SetPage) return true; } return false; }
    }
}

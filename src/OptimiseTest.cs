using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Halo
{
    // Pictures and checks for the Optimise page, against an invented Windows. Only used by --preview.
    static class OptimiseTest
    {
        class Fake : IOptSystem
        {
            public const string Plan = "11111111-2222-3333-4444-555555555555"; public Dictionary<string, string> Store = new Dictionary<string, string>(); public bool Admin; public int Writes; public string Fail = "";
            public string Read(string at) { string v; return Store.TryGetValue(at, out v) ? v : null; }
            public void Write(string at, string v)
            {
                if (at == Fail) throw new IOException("refused"); if (!Admin && (at.StartsWith("reg:HKLM") || at.StartsWith("service:") || at.StartsWith("nic:") || at == "hiber:")) throw new UnauthorizedAccessException(at);
                Writes++; if (v == null) Store.Remove(at); else Store[at] = at.StartsWith("power:") && !v.Contains("@") ? v + "@" + Plan : v;
            }
        }
        static Fake Invent()
        {
            var f = new Fake(); foreach (OptItem x in OptList.All.Where(x => x.Cells != null)) foreach (OptCell c in x.Cells) { string v = c.Off; if (v != null) f.Store[c.At] = c.At.StartsWith("power:") ? v + "@" + Fake.Plan : v; }
            Action<string> on = id => { foreach (OptCell c in Opt.Find(id).Cells) f.Store[c.At] = c.At.StartsWith("power:") ? c.On + "@" + Fake.Plan : c.On; }; foreach (string id in new[] { "game-mode", "background-recording", "game-capture", "pointer", "boost" }) on(id); f.Store["plan:"] = Fake.Plan;
            f.Store["service:WSearch"] = "2+"; f.Store["service:wuauserv"] = "3-"; f.Store[@"reg:HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management|PagingFiles"] = "?:\\pagefile.sys"; f.Store[@"reg:HKLM\SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity|Enabled"] = "1"; f.Store[@"reg:HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System|EnableLUA"] = "1"; foreach (string p in new[] { "StandardProfile", "PublicProfile" }) f.Store[@"reg:HKLM\SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\" + p + "|EnableFirewall"] = "1"; return f;
        }
        static OptFacts Facts(int hz)
        {
            var f = new OptFacts { Sys = Opt.Sys, Ram = "DDR4-3000", Driver = "591.44", Now = new DateTime(2026, 12, 25), DriverDate = new DateTime(2026, 11, 3), Hiber = 13L << 30, Temp = 2L << 30, Bin = 700L << 20, Bar = 256L << 20, BootOn = 6, BootMem = 840L << 20 };
            f.Screens.Add(new SetScreen { Name = "Example 27", Now = new SetMode { W = 2560, H = 1440, Hz = hz }, Modes = new List<SetMode> { new SetMode { W = 2560, H = 1440, Hz = 60 }, new SetMode { W = 2560, H = 1440, Hz = 165 }, new SetMode { W = 1920, H = 1080, Hz = 240 } } }); f.Drives.Add(new TaskDrive { Worn = 4, Temp = 43 }); return f;
        }
        // Everything runs in its own folder with an invented system; afterwards the real one is put back.
        static void With(string dir, Action<Fake> act)
        {
            var sys = Opt.Sys; var was = Opt.Dir; var ask = Opt.AskAdmin; var up = Opt.Elevated; string box = Path.Combine(dir, "optimise-box"); if (Directory.Exists(box)) Directory.Delete(box, true); Directory.CreateDirectory(box); var f = Invent();
            try { Opt.Sys = f; Opt.Dir = box; Opt.Elevated = () => f.Admin; Opt.AskAdmin = (id, on) => { f.Admin = true; try { return Opt.Helper(new[] { "--optimise", id, on ? "on" : "off" }); } finally { f.Admin = false; } }; OptFacts.Read = () => Facts(60); act(f); }
            finally { Opt.Sys = sys; Opt.Dir = was; Opt.AskAdmin = ask; Opt.Elevated = up; OptFacts.Reset(); try { Directory.Delete(box, true); } catch (IOException) { } }
        }
        static void Shoot(int w, int h, string name, Action<OptPage> then)
        {
            var v = new TaskView(); v.Go("optimise"); var root = new Border { Width = w, Height = h, Child = v, Background = Ui.B(225, 20, 22, 29) }; root.Measure(new Size(w, h)); root.Arrange(new Rect(0, 0, w, h)); root.UpdateLayout(); if (then != null) then(v.Optimise); root.UpdateLayout(); App.Shoot(root, w, h, name);
        }
        static OptRow Row(OptPage p, string id) { return p.Rows.First(r => r.X.Id == id); }
        public static void Pictures(string dir)
        {
            With(dir, f =>
            {
                Shoot(960, 700, "optimise", null); Shoot(960, 700, "optimise-sweep", p => p.Still(0.32)); Shoot(960, 760, "optimise-open", p => { p.ScrollTo(0); Row(p, "windowed").Unfold(true, false); }); Shoot(960, 700, "optimise-risky", p => { p.Filter(2); Row(p, "timer").Unfold(true, false); }); Shoot(960, 700, "optimise-ask", p => p.Flip(Row(p, "nic-moderation"), true)); Shoot(960, 700, "optimise-danger", p => { p.Filter(3); Row(p, "sec-integrity").Unfold(true, false); });
                Shoot(960, 700, "optimise-all", p => { var b = Buttons(p).First(); b.Go(); }); Shoot(500, 860, "optimise-500", null); Shoot(960, 3000, "optimise-long", null); Opt.Set("windowed", true); Opt.Set("delivery", true); OptFacts.Read = () => Facts(165); Shoot(960, 700, "optimise-done", null);
            });
        }
        static IEnumerable<SetTap> Buttons(DependencyObject o) { for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) { var c = VisualTreeHelper.GetChild(o, i); var t = c as SetTap; if (t != null) yield return t; foreach (SetTap x in Buttons(c)) yield return x; } }

        public static void Check(string file, string dir)
        {
            var o = new StringBuilder(); int bad = 0; Action<string, bool> ok = (n, r) => { if (!r) bad++; o.AppendLine((r ? "ok    " : "FAIL  ") + n); }; Func<Fake, string> all = f => string.Join("\n", f.Store.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => k.Key + "=" + k.Value));
            var l = OptList.All; ok("ids are unique, " + l.Count + " items", l.Select(x => x.Id).Distinct().Count() == l.Count); ok("every item is explained and has a source", l.All(x => x.What.Length > 10 && x.Expect.Length > 10 && x.Source.StartsWith("https://") && x.SourceName != "" && OptList.Groups.Contains(x.Group) && (x.Cells == null) != (x.Look == null))); ok("every risk is explained", l.All(x => x.Tag == OptTag.Safe || x.Risk.Length > 20)); ok("every tag is used", Enum.GetValues(typeof(OptTag)).Cast<OptTag>().All(t => l.Any(x => x.Tag == t)));
            ok("dangerous: no switch, only a link", l.Where(x => x.Tag == OptTag.Dangerous).All(x => x.Cells == null && !x.Admin && x.Target != null)); ok("security is always dangerous", l.Where(x => x.Group == "Security").All(x => x.Tag == OptTag.Dangerous)); ok("only admin items touch the whole PC", l.Where(x => x.Cells != null).All(x => x.Cells.All(c => (c.At.StartsWith("reg:HKLM") || c.At.StartsWith("service:") || c.At.StartsWith("nic:") || c.At == "hiber:") == x.Admin))); ok("no value on two items", l.Where(x => x.Cells != null).SelectMany(x => x.Cells).GroupBy(c => c.At).All(g => g.Count() == 1)); ok("own values pass their own check", l.Where(x => x.Cells != null).SelectMany(x => x.Cells).Where(c => !c.At.StartsWith("power:")).All(c => c.Fits(c.On) && c.Fits(c.Off)));

            foreach (OptItem item in l.Where(x => x.Cells != null)) { OptItem x = item; With(dir, f =>
                {
                    bool was = x.Cells.All(c => c.IsOn(f.Read(c.At))); string before = all(f), a = Opt.Set(x.Id, !was); bool turned = x.Cells.All(c => c.IsOn(f.Read(c.At))) == !was, saved = Opt.Load().Count == 1 && Opt.Changed().Count == 1; string b = Opt.Undo(x.Id); bool one = a == "" && turned && saved && b == "" && all(f) == before && Opt.Load().Count == 0;
                    foreach (OptCell c in x.Cells) if (c.Off != null || c.NullOn) f.Store.Remove(c.At); if (!x.Cells.Any(c => c.At.StartsWith("power:") || c.At.StartsWith("service:") || c.At.StartsWith("nic:") || c.At == "plan:" || c.At == "mouse:" || c.At == "anim:" || c.At == "hiber:")) { was = x.Cells.All(c => c.IsOn(f.Read(c.At))); before = all(f); one &= Opt.Set(x.Id, !was) == "" && all(f) != before && Opt.Set(x.Id, was) == "" && all(f) == before; }   // a value that was not there is removed again
                    ok("round trip: " + x.Id, one);
                }); }

            With(dir, f =>
            {
                string before = all(f); f.Admin = true; foreach (var a in new[] { new[] { "--optimise", "nothing", "on" }, new[] { "--optimise", "sec-uac", "on" }, new[] { "--optimise", "game-mode", "off" }, new[] { "--optimise", "hags", "maybe" }, new[] { "--optimise", "hags" }, new[] { "--optimise", "hags", "on", "extra" }, new[] { "--optimise", @"reg:HKLM\SOFTWARE|x", "on" }, new[] { "--optimise", "hags", "on" } }) ok("helper refuses: " + string.Join(" ", a.Skip(1)) + (a[1] == "hags" && a.Length == 3 && a[2] == "on" ? " (nothing saved yet)" : ""), Opt.Helper(a) == 2);
                f.Admin = false; ok("helper refuses without administrator rights", Opt.Helper(new[] { "--optimise", "hags", "on" }) == 2); ok("nothing was written", all(f) == before && f.Writes == 0); ok("unknown and security ids have no switch", Opt.Set("nothing", true) != "" && Opt.Set("sec-defender", false) != "" && f.Writes == 0);
                Opt.Set("hags", true); string path = Path.Combine(Opt.Dir, "optimise-undo.json"), good = File.ReadAllText(path); File.WriteAllText(path, good.Replace(":\"1\"", ":\"77\"")); before = all(f); f.Admin = true; ok("helper refuses a saved value that does not belong", File.ReadAllText(path) != good && Opt.Helper(new[] { "--optimise", "hags", "off" }) == 2 && all(f) == before); f.Admin = false; File.WriteAllText(path, good); ok("and takes the real one", Opt.Undo("hags") == "" && f.Read(Opt.Find("hags").Cells[0].At) == "1");
            });
            With(dir, f =>
            {
                // Several at once: one question, everything back with one, and a no changes nothing.
                Func<string, bool, KeyValuePair<OptItem, bool>> to = (id, on) => new KeyValuePair<OptItem, bool>(Opt.Find(id), on); string before = all(f); int asked = 0; var normal = Opt.AskAdmin; Opt.AskAdmin = (id, on) => { asked++; return normal(id, on); };
                var three = new[] { to("hags", true), to("power-throttling", true) }; ok("several: one question", Opt.Many(three, false) == "" && asked == 1 && three.All(p => p.Key.Cells.All(c => c.IsOn(f.Read(c.At)))) && Opt.Load().Count == 2); ok("several: nothing to do, nothing asked", Opt.Many(three, false) == "" && asked == 1);
                ok("several: all back with one question", Opt.Many(three, true) == "" && asked == 2 && all(f) == before && Opt.Load().Count == 0); Opt.AskAdmin = (id, on) => 1223; ok("several: a no changes nothing", Opt.Many(three, false) == Opt.Cancelled && all(f) == before && Opt.Load().Count == 0);
                f.Admin = true; foreach (string w in new[] { "hags+,nothing+", "hags+,sec-uac+", "hags", "hags+,", "hags*", "hags+ power-throttling+" }) ok("several: the helper refuses " + w, Opt.Helper(new[] { "--optimise", w, "on" }) != 0 && (w == "hags" || all(f) == before)); f.Admin = false;
            });
            With(dir, f => { string before = all(f); Opt.AskAdmin = (id, on) => 1223; ok("no at Windows' question: nothing changed or saved", Opt.Set("hags", true) == Opt.Cancelled && all(f) == before && Opt.Load().Count == 0); });
            With(dir, f => { f.Store[Opt.Find("game-capture").Cells[0].At] = "1"; string before = all(f); f.Fail = Opt.Find("game-capture").Cells[1].At; f.Store[f.Fail] = "1"; before = all(f); ok("half a change goes back", Opt.Set("game-capture", true) != "" && all(f) == before); });
            With(dir, f => { string at = Opt.Find("cpu-rest").Cells[0].At; f.Store[at] = "37@" + Fake.Plan; Opt.Set("cpu-rest", true); bool five = OptCell.Bare(f.Read(at)) == "5"; ok("an odd old value comes back exactly", five && Opt.Undo("cpu-rest") == "" && f.Read(at) == "37@" + Fake.Plan); f.Store[at] = "37@" + Fake.Plan; Opt.Set("cpu-rest", true); f.Store[at] = "60@" + Fake.Plan; ok("changed elsewhere: undo leaves it alone", Opt.Undo("cpu-rest") != "" && f.Read(at) == "60@" + Fake.Plan); Opt.Set("cpu-rest", true); ok("and a new change goes back to that", Opt.Undo("cpu-rest") == "" && f.Read(at) == "60@" + Fake.Plan); });
            With(dir, f => { string path = Path.Combine(Opt.Dir, "optimise-undo.json"); File.WriteAllText(path, "broken"); string before = all(f); ok("a broken undo file stops every change", Opt.Set("windowed", true) != "" && all(f) == before && File.ReadAllText(path) == "broken"); });

            With(dir, f =>
            {
                var v = new TaskView(); v.Go("optimise"); OptPage p = v.Optimise; var root = new Border { Width = 960, Height = 700, Child = v }; root.Measure(new Size(960, 700)); root.Arrange(new Rect(0, 0, 960, 700)); root.UpdateLayout(); string before = all(f); ok("opening the page changes nothing", f.Writes == 0 && Opt.Load().Count == 0);
                foreach (OptItem x in l.Where(x => x.Cells != null && x.Tag == OptTag.Risky)) { p.Flip(Row(p, x.Id), true); bool asks = p.Asked.Contains(x.Risk) && f.Writes == 0; ok("asks first: " + x.Id, asks && all(f) == before); } p.Yes(); ok("yes does it", f.Writes == 1 && Opt.Changed().Count == 1); p.Undo(Row(p, Opt.Changed()[0].Id)); ok("undo button", all(f) == before);
                string went = ""; p.Opens = t => { went = t; return true; }; foreach (OptItem x in l.Where(x => x.Tag == OptTag.Dangerous)) { went = ""; p.Follow(x); bool waits = went == "" && p.Asked.ToLowerInvariant().Contains(x.Risk.ToLowerInvariant()); if (p.Yes != null) p.Yes(); ok("warns, then only opens a page: " + x.Id, waits && went == x.Target); } ok("security was never written", all(f) == before);
                int safe = p.Todo().Count; ok("all safe ones: only safe, no matters of taste (" + safe + ")", safe > 2 && p.Todo().All(x => x.Tag == OptTag.Safe && !x.Taste)); int w0 = f.Writes; var buttons = Buttons(p).ToList(); buttons[0].Go(); ok("shows the list first", f.Writes == w0 && p.Todo().All(x => p.Asked != "") && p.Yes != null); p.Yes(); ok("then applies them", p.Todo().Count == 0 && Opt.Changed().Count == safe); buttons[1].Go(); ok("undo everything asks", p.Yes != null && Opt.Changed().Count == safe); p.Yes(); ok("and restores everything exactly", all(f) == before && Opt.Load().Count == 0);
                for (int t = 0; t < 4; t++) { p.Filter(t); ok("filter " + OptPaint.Names[t], p.Visible == l.Count(x => (int)x.Tag == t)); } p.Filter(-1); p.Find("spectre"); ok("search", p.Visible == 1); p.Find("hz"); ok("search in the text", p.Visible >= 1); p.Find("zzzz"); ok("search without a result", p.Visible == 0); p.Find(""); ok("search cleared", p.Visible == l.Count); v.Go("processes"); ok("leaving the page", v.Optimise == null && v.Current == "processes");
            });
            var parts = OptPage.Parts(new[] { new KeyValuePair<OptItem, OptNow>(Opt.Find("windowed"), new OptNow(1, "")), new KeyValuePair<OptItem, OptNow>(Opt.Find("refresh"), new OptNow(2, "")), new KeyValuePair<OptItem, OptNow>(Opt.Find("timer"), new OptNow(1, "")), new KeyValuePair<OptItem, OptNow>(Opt.Find("sec-uac"), new OptNow(1, "")) }); var ring = new OptRing(); ring.Show(parts); ok("score counts only safe points", parts.Count == 2 && ring.Score == 50);
            ok("refresh rate below the best", Opt.Find("refresh").Look(Facts(60)).Mark == 2 && Opt.Find("refresh").Look(Facts(165)).Mark == 1); var pairs = OptWindows.Pairs("VRROptimizeEnable=1;SwapEffectUpgradeEnable=0;"); ok("graphics settings text", pairs.Count == 2 && pairs["SwapEffectUpgradeEnable"] == "0"); ok("driver name", OptFacts.Short("32.0.15.9144", "NVIDIA GeForce RTX 3090") == "591.44");
            // the real Windows, only read
            int blank = 0; var clock = System.Diagnostics.Stopwatch.StartNew(); OptFacts real = OptFacts.Read(); long took = clock.ElapsedMilliseconds; foreach (OptItem x in l) { string s; try { var n = x.See(real); s = n.Text + (n.On == null ? "" : n.On.Value ? " [on]" : " [off]"); } catch (Exception e) { s = "ERROR " + e.GetType().Name; blank++; } o.AppendLine("live  " + x.Id + ": " + s); if (x.Cells != null) foreach (OptCell c in x.Cells) { string raw = Opt.Sys.Read(c.At); if (!c.Fits(raw) || raw == null && !c.At.StartsWith("reg:") && !c.At.StartsWith("dx:")) { blank++; o.AppendLine("      unknown value " + raw); } } }
            ok("every item can be read here (" + took + " ms)", blank == 0); bool guarded = false; try { Opt.Sys.Write("anim:", "0"); } catch (InvalidOperationException) { guarded = true; } ok("a preview cannot write to the real Windows", guarded);
            o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); File.WriteAllText(file, o.ToString());
        }
    }
}

using System; using System.Collections.Generic; using System.Linq; using System.Threading; using System.Threading.Tasks; using System.Windows; using System.Windows.Controls; using System.Windows.Media; using Edge = System.Windows.Controls.Dock;
namespace Halo
{
    // The clean-up step of the setup: everything in groups, with search, ready-made choices, and for every line what it is and what you lose.
    static class SlimPick
    {
        public static readonly string[] Names = { "Only settings", "Recommended", "Thorough", "Nothing" }, Tips = { "Advertisements, tips and what Windows sends. No app goes", "What most people never miss", "Also what needs a little care, but nothing that is for experts and no app that keeps something of yours", "Untick everything" };
        internal static bool In(int set, SlimItem x) { return set == 0 ? x.Tip && x.App == null && x.Group != "old" : set == 1 ? x.Tip : set == 2 && (x.Tip || x.Level == SlimLevel.Safe || x.Level == SlimLevel.Careful && x.App == null && x.Group != "old"); }
        public static HashSet<string> Of(int set, IEnumerable<SlimLine> l) { return new HashSet<string>(l.Where(x => !x.Done && In(set, x.Item)).Select(x => x.Item.Id)); }
        public static List<SlimLine> Find(string text, string group, List<SlimLine> l)   // text looks through all groups
        {
            string q = StartFind.Fold(text ?? "").Trim(); if (q == "") return l.Where(x => x.Item.Group == group).OrderBy(x => x.Done).ThenBy(x => x.Item.Level).ThenByDescending(x => x.Item.Tip).ToList();
            string[] w = q.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); return l.Select(x => new { x, n = StartFind.Fold(x.Item.Name), t = StartFind.Fold(x.Item.Name + " " + x.Item.What + " " + x.Item.Lose + " " + SlimList.Groups.First(g => g[0] == x.Item.Group)[1]) }).Where(a => w.All(k => a.t.Contains(k))).OrderBy(a => a.n.StartsWith(q) ? 0 : a.n.Contains(q) ? 1 : 2).Select(a => a.x).ToList();
        }
        // Seconds.
        public static double Time(ICollection<SlimLine> l, SetupFacts f) { int apps = l.Count(x => x.Item.App != null), old = l.Count(x => x.Item.Cells.Any(c => c.At.StartsWith("feature:"))); return SetupTime.Bloat(apps, f) + (l.Count > apps ? 12 : 0) + old * 70; }
        public static string Count(ICollection<SlimLine> l) { int apps = l.Count(x => x.Item.App != null), set = l.Count - apps; return (apps == 0 ? "" : apps + (apps == 1 ? " app" : " apps")) + (apps > 0 && set > 0 ? " and " : "") + (set == 0 ? "" : set + (set == 1 ? " setting" : " settings")); }
        public static string Tag(SlimLevel v) { return v == SlimLevel.Safe ? "Safe" : v == SlimLevel.Careful ? "Careful" : "Expert"; }
        internal static Brush Ink(SlimLevel v) { return v == SlimLevel.Safe ? SetPaint.Good : v == SlimLevel.Careful ? (Brush)Ui.B(255, 255, 200, 130) : SetPaint.Danger; }
    }

    partial class SetupView
    {
        List<SlimLine> slim; Action slimMain; bool asked2, again, ticked; int way; string slimGroup = "", slimText = ""; readonly List<Action> slimDraws = new List<Action>(); public Action<List<SlimLine>> Found;
        void SlimAll() { foreach (Action a in slimDraws.ToList()) a(); if (At < Steps.Count) Label(); }
        void LookSlim()
        {
            if (again && !Queue.Busy) { again = false; asked2 = false; slim = null; } if (asked2 || slim != null || App.Preview) return; asked2 = true;
            Task.Run(delegate { List<SlimLine> l; try { l = Slim.Look() ?? new List<SlimLine>(); } catch (Exception e) { Log.Write("setup, clean up: " + e.Message); l = new List<SlimLine>(); } Dispatcher.BeginInvoke(new Action(delegate { Found(l); })); });
        }
        List<SlimLine> Gone2() { return slim == null ? new List<SlimLine>() : slim.Where(b => !b.Done && Plan.Bloat.Contains(b.Item.Id)).ToList(); }

        // ---- one line
        static SetTap SlimRow(SlimLine line, Func<bool> on, Action flip)
        {
            SlimItem x = line.Item; bool can = !line.Done; var box = new Border { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 1, 12, 0) }; Brush ink = SlimPick.Ink(x.Level); var tag = new Border { Child = Ui.T(line.Done ? "Already so" : SlimPick.Tag(x.Level), 11, line.Done ? Ui.Dim : ink, true), Background = Ui.B(18, 255, 255, 255), CornerRadius = new CornerRadius(8), Padding = new Thickness(8, 2, 8, 3), Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Top };
            var top = new DockPanel(); DockPanel.SetDock(tag, Edge.Right); top.Children.Add(tag); top.Children.Add(SetPaint.Wrap(x.Name, 13.5, null, true)); var text = Ui.Col(top); if (!string.IsNullOrEmpty(x.What)) text.Children.Add(SetPaint.Wrap(x.What, 12, Ui.B(185, 255, 255, 255), false).At(0, 2, 0, 0));
            string lose = string.IsNullOrEmpty(x.Lose) ? x.App != null ? "You lose only the app itself." : "" : (x.App != null ? "Mind: " : "You lose: ") + x.Lose + (x.Lose.EndsWith(".") ? "" : "."); if (lose != "") text.Children.Add(SetPaint.Wrap(lose, 12, x.Level == SlimLevel.Safe ? Ui.Dim : Ui.B(230, 255, 200, 130), false).At(0, 3, 0, 0)); if (x.Restart) text.Children.Add(SetPaint.Wrap("Ready after a restart.", 11.5, Ui.Dim, false).At(0, 2, 0, 0));
            var row = new DockPanel(); DockPanel.SetDock(box, Edge.Left); row.Children.Add(box); row.Children.Add(text); Action draw = () => box.Child = Tick(line.Done || on(), !can); draw();
            return new SetTap(row, () => { if (!can) return; flip(); draw(); }, 10, (byte)(can ? 26 : 10)) { Padding = new Thickness(13, 10, 13, 11), CornerRadius = new CornerRadius(10), Pushes = false, Focusable = can, Opacity = can ? 1 : 0.6 };
        }
        internal void SlimShow(string group, string text) { slimGroup = group; slimText = text; SlimAll(); }   // for the pictures
        void SlimSet(int set) { if (slim == null) return; Plan.Bloat.Clear(); foreach (string s in SlimPick.Of(set, slim)) Plan.Bloat.Add(s); SlimAll(); }
        FrameworkElement SlimChips()
        {
            var row = new WrapPanel(); Action draw = delegate { row.Children.Clear(); if (slim == null) { row.Children.Add(Ui.T("Looking at what is on this PC\u2026", 12.5, Ui.Dim, false).At(2, 6, 0, 7)); return; } for (int i = 0; i < SlimPick.Names.Length; i++) { int k = i; row.Children.Add(Chip(null, SlimPick.Names[k], () => Plan.Bloat.SetEquals(SlimPick.Of(k, slim)), () => SlimSet(k), SlimPick.Tips[k])); } }; slimDraws.Add(draw); draw(); return row;
        }

        SetupStep SlimStep()
        {
            var find = new SetField("", "Search in everything", "\uE721", null, false) { Height = 36 }; var side = new StackPanel { Width = 226, Margin = new Thickness(0, 0, 10, 0) }; var tray = new SetScroll(side) { Margin = new Thickness(0, 0, 6, 0) }; var list = new Tiles { Least = 320, Gap = 7 }; var head = new Border { Margin = new Thickness(0, 0, 14, 9) }; var hold = new StackPanel(); hold.Children.Add(head); hold.Children.Add(list); var scroll = new SetScroll(new Border { Child = hold, Padding = new Thickness(0, 0, 14, 0) }); var drop = new Border { Margin = new Thickness(10, 0, 0, 0) };
            var top = new DockPanel(); DockPanel.SetDock(drop, Edge.Right); top.Children.Add(drop); top.Children.Add(find); Action<string> to = null; Action left = null, rows = null, total = null; var sum = SetPaint.Wrap("", 12, Ui.Dim, false).At(2, 9, 0, 0);
            Func<List<string[]>> groups = () => slim == null ? new List<string[]>() : SlimList.Groups.Where(g => slim.Any(x => x.Item.Group == g[0])).ToList();
            total = delegate { var g = Gone2(); sum.Text = (g.Count == 0 ? "Nothing is ticked." : SlimPick.Count(g) + ". " + (g.Any(x => x.Item.App == null || x.Item.App.Admin) ? "Windows asks for permission. " : "")) + " Halo remembers everything as it was. You put it back in Settings > Install, and uninstalling Halo does it by itself."; };
            left = delegate { side.Children.Clear(); foreach (string[] x in groups()) { string[] g = x; int n = slim.Count(a => a.Item.Group == g[0] && !a.Done && Plan.Bloat.Contains(a.Item.Id)); bool here = slimText == "" && slimGroup == g[0]; var row = new DockPanel(); if (n > 0) { var c = Ui.T(n.ToString(), 11.5, SetPaint.Accent, true); DockPanel.SetDock(c, Edge.Right); row.Children.Add(c); } var pic = SetPaint.Icon(g[2], 13, here ? Ui.White : Ui.Dim); pic.Width = 24; DockPanel.SetDock(pic, Edge.Left); row.Children.Add(pic); row.Children.Add(Ui.T(g[1], 13, here ? null : Ui.B(180, 255, 255, 255), here)); side.Children.Add(new SetTap(row, () => to(g[0]), (byte)(here ? 30 : 1), 30) { Padding = new Thickness(9, 5, 11, 6), Pushes = false, Margin = new Thickness(0, 0, 0, 1) }); } };
            rows = delegate
            {
                list.Children.Clear(); head.Child = null; if (slim == null) { head.Child = Card(Beside(SetPaint.Icon("\uE895", 20, SetPaint.Accent), Ui.T("Looking at what is on this PC\u2026", 14, null, true), SetPaint.Wrap("This takes a few seconds.", 12.5, Ui.Dim, false))); return; }
                if (slim.Count == 0) { head.Child = Card(Beside(SetPaint.Icon("\uE73E", 18, SetPaint.Good), Ui.T("Nothing to clean up", 14, null, true), SetPaint.Wrap("There is nothing extra from Windows on this PC that Halo knows.", 12.5, Ui.Dim, false))); return; }
                var l = SlimPick.Find(slimText, slimGroup, slim); if (l.Count == 0) { head.Child = SetPaint.Wrap("Nothing found for \u201C" + slimText + "\u201D.", 13, Ui.Dim, false).At(4, 10, 0, 0); return; } string[] g = SlimList.Groups.FirstOrDefault(x => x[0] == slimGroup);
                var mine = l.Where(x => !x.Done && x.Item.Level != SlimLevel.Expert).ToList(); bool full = mine.Count > 0 && mine.All(x => Plan.Bloat.Contains(x.Item.Id)); var all = mine.Count == 0 ? null : SetTap.Button(full ? "Untick all" : "Tick all", delegate { foreach (SlimLine x in mine) if (full) Plan.Bloat.Remove(x.Item.Id); else Plan.Bloat.Add(x.Item.Id); SlimAll(); }, 0); if (all != null) all.ToolTip = SetPaint.Tip(full ? "Everything in this list" : "Everything in this list, except what is for experts");
                var bar = new DockPanel(); if (all != null) { DockPanel.SetDock(all, Edge.Right); all.VerticalAlignment = VerticalAlignment.Center; bar.Children.Add(all); } bar.Children.Add(slimText != "" ? Ui.Col(Ui.T(l.Count + " found", 14, null, true)) : Ui.Col(Ui.T(g[1], 14.5, null, true), SetPaint.Wrap(g[3] + ".", 12, Ui.Dim, false).At(0, 2, 12, 0))); head.Child = bar;
                foreach (SlimLine x in l) { SlimLine a = x; list.Children.Add(SlimRow(a, () => Plan.Bloat.Contains(a.Item.Id), delegate { if (!Plan.Bloat.Remove(a.Item.Id)) Plan.Bloat.Add(a.Item.Id); left(); total(); foreach (Action d in slimDraws) if (d != slimMain) d(); if (At < Steps.Count) Label(); })); }
            };
            to = s => { slimGroup = s; slimText = ""; find.Clear(); left(); rows(); scroll.Go(0, false); };
            Action draw = delegate { var gs = groups(); if (gs.Count > 0 && !gs.Any(g => g[0] == slimGroup)) slimGroup = gs[0][0]; left(); rows(); total(); tray.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible; drop.Child = narrow && gs.Count > 0 ? new SetDrop(gs.Select(g => g[1]).ToArray(), Math.Max(0, gs.FindIndex(g => g[0] == slimGroup)), n => to(gs[n][0])) : null; };
            find.Box.TextChanged += delegate { string t = find.Box.Text.Trim(); if (t == slimText) return; slimText = t; left(); rows(); scroll.Go(0, false); };
            Found = l => { slim = l; if (!ticked && !brought) foreach (SlimLine x in l) if (x.Item.Tip && !x.Done) Plan.Bloat.Add(x.Item.Id); ticked = true; SlimAll(); };
            var chips = SlimChips(); slimMain = draw; slimDraws.Add(draw); relay.Add(draw); var body = new DockPanel(); DockPanel.SetDock(sum, Edge.Bottom); body.Children.Add(sum); DockPanel.SetDock(tray, Edge.Left); body.Children.Add(tray); body.Children.Add(scroll);
            return new SetupStep { Id = "bloat", Title = "Clean up and debloat", Sub = "What is ticked can go without missing it. Every line says what it is and what you lose.", Fill = true, Top = Ui.Col(top, chips.At(0, 11, 0, 4)).At(0, 0, 14, 0), Body = body, Next = TidyWord, Leave = Tidy, Enter = delegate { LookSlim(); draw(); } };
        }
        string TidyWord() { int n = Gone2().Count; return n == 0 || way == 2 ? "Next" : "Clean up " + n + (n == 1 ? " thing" : " things"); }
        bool Tidy()   // true = nothing to do, go on
        {
            if (way == 2) return true; var l = Gone2(); if (l.Count == 0) return true; double t = SlimPick.Time(l, Facts); var apps = l.Where(x => x.Item.App != null).ToList(); var set = l.Where(x => x.Item.App == null).ToList(); var c = Ui.Col(Say("It takes " + SetupTime.Say(t * 0.7, t * 1.5) + ", and you can go on meanwhile. Halo remembers how it was."));
            if (apps.Count > 0) c.Children.Add(SetPaint.Wrap("These apps go", 13, null, true).At(0, 12, 0, 0)); if (apps.Count > 0) c.Children.Add(SetPaint.Wrap(string.Join(", ", apps.Select(b => b.Item.Name)), 12.5, Ui.B(200, 255, 255, 255), false).At(0, 3, 0, 0)); if (set.Count > 0) c.Children.Add(SetPaint.Wrap("These are switched off", 13, null, true).At(0, 12, 0, 0)); if (set.Count > 0) c.Children.Add(SetPaint.Wrap(string.Join(", ", set.Select(b => b.Item.Name)), 12.5, Ui.B(200, 255, 255, 255), false).At(0, 3, 0, 0));
            foreach (SlimLine b in l.Where(b => b.Item.Level != SlimLevel.Safe && !string.IsNullOrEmpty(b.Item.Lose))) c.Children.Add(SetPaint.Wrap(b.Item.Name + ": " + b.Item.Lose, 12.5, Ui.B(255, 255, 200, 130), false).At(0, 8, 0, 0));
            Ask("Clean up " + SlimPick.Count(l) + "?", c, "Clean up", "Not yet", true, delegate { Sweep(l); Next2(); }); return false;
        }
        void Sweep(List<SlimLine> l)
        {
            var apps = l.Where(x => x.Item.App != null).ToList(); var set = l.Where(x => x.Item.App == null).ToList();
            {
                var jobs2 = new List<SetupJob>(); if (set.Count > 0) { var ids = set.Select(x => x.Item.Id).ToList(); bool later = set.Any(x => x.Item.Restart); jobs2.Add(new SetupJob { Key = "slim:" + DateTime.Now.Ticks, Name = SlimPick.Count(set) + " of Windows", Verb = "Cleaning up", Body = j => { string why = Slim.Apply(ids); if (why == null && later) j.Note = "Ready after you restart the PC"; return why; } }); }
                foreach (SlimLine x in apps) { BloatItem b = x.Item.App; jobs2.Add(new SetupJob { Key = "bloat:" + b.Id, Name = b.Name, Verb = "Removing", Body = j => Bloat.Remove(b) }); }
                Queue.Add(jobs2); foreach (SlimLine x in l) Plan.Bloat.Remove(x.Item.Id); slim = slim.Where(b => !l.Contains(b)).ToList(); again = true; SlimAll();
            }
        }
    }

    // What Halo changed in Windows, with a way back. For a page of the settings: SlimPage.Show(p).
    static class SlimPage
    {
        static bool busy; static string said;
        public static void Show(SetPage p)
        {
            p.Section("What Halo changed in Windows"); var card = p.Card(); Action draw = null; draw = delegate
            {
                p.Load(() => new { Ids = App.Preview ? new List<string>() : Slim.Changed(), Apps = App.Preview ? new List<SlimGone>() : Slim.Gone() }, d =>
                {
                    if (p.Dead) return; var rows = new List<UIElement>(); int n = d.Ids.Count; Action<string, Func<string>> run = (what, job) => { if (busy || App.Preview) return; busy = true; said = what + "\u2026"; draw(); Task.Run(delegate { string why; try { why = job(); } catch (Exception e) { Log.Write("clean up: " + e.Message); why = e.Message; } p.Dispatcher.BeginInvoke(new Action(delegate { busy = false; said = why; draw(); })); }); };
                    rows.Add(new SetLine("\uE9F5", "Clean up Windows", said ?? "Advertisements, tips, extra apps and what runs in the background", SetTap.Button("Open", () => Setup.Open("bloat"), 1)) { Key = "Remove what came with Windows" }); if (n > 0) rows.Add(new SetLine("\uE777", n + (n == 1 ? " setting is changed" : " settings are changed"), "Exactly what was there before comes back. What you changed yourself since then stays", busy ? null : SetTap.Button("Put all back", () => p.View.Ask("Put all of it back?", SetPaint.Wrap("Windows shows its advertisements, tips and widgets again.", 12.5, Ui.Dim, false), "Put back", "Cancel", false, () => run("Putting it back", () => Slim.Undo(null)), null), 0)));
                    foreach (string s in d.Ids) { string id = s; SlimItem x = SlimList.Settings.Find(y => y.Id == id); if (x != null) rows.Add(new SetLine(x.Glyph, x.Name, x.What, busy ? null : SetTap.Button("Undo", () => run("Putting back " + x.Name, () => Slim.Undo(new[] { id })), 0)) { MinHeight = 44 }); }
                    foreach (SlimGone x in d.Apps) { SlimGone g = x; bool lost = g.Id.StartsWith("t-"); rows.Add(new SetLine("\uE74D", g.Name, lost ? "Removed. It came from the maker of the PC, and only they can give it back" : "Removed on " + Day(g.When), busy || lost ? null : SetTap.Button("Install again", () => run("Getting " + g.Name, () => { string why = Slim.Return(g, () => false); if (why != null) Slim.Store(g); return why; }), 0)) { MinHeight = 44 }); }
                    if (n == 0 && d.Apps.Count == 0) rows.Add(new SetLine("\uE73E", "Nothing yet", "Windows is as you had it", null) { MinHeight = 44 }); p.Fill(card, rows);
                });
            }; draw();
        }
        static string Day(string s) { DateTime d; return DateTime.TryParse(s, out d) ? d.ToString("d MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture) : "an earlier day"; }
    }
}

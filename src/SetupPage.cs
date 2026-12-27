using System; using System.Collections.Generic; using System.Linq; using System.Windows; using System.Windows.Controls; using System.Windows.Threading;
namespace Halo
{
    // Two pages of the settings window: "Install", everything of the setup screen at any time, and "Guide".
    static class SetupPage
    {
        internal static SetupQueue Queue = SetupQueue.Main;   // another one in the tests
        public static void Install(SetPage p)
        {
            SetupQueue q = Queue; var fresh = new List<Action>(); bool can = q.Runner.Here; Action all = delegate { foreach (Action a in fresh.ToList()) a(); };
            p.Section("Ready-made sets"); p.Card(new SetLine("\uE9E9", "Install step by step", "A window that helps you choose: colours, parts, apps and what may go. After it comes a short tour", SetTap.Button("Start", () => Setup.Open(null), 1))); if (!can) p.Card(new SetLine("\uE7BA", "App Installer is missing", "Halo uses this free part of Windows to install apps", SetTap.Button("Open the Microsoft Store", () => { if (!App.Preview) SetView.Launch(WinGet.StorePage); }, 1)));
            p.Card(SetupApps.Sets.Select(x =>
            {
                SetupSet s = x; Func<List<SetupApp>> left = () => SetupApps.All.Where(a => a.Sets.Contains(s.Id) && !a.Installed && !Busy(q, a)).ToList(); var end = new Border(); var l = new SetLine(s.Glyph, s.Name, s.What, end);
                Action draw = delegate { int n = left().Count; end.Child = n == 0 ? (UIElement)Ui.T("All here", 12.5, Ui.Dim, false) : SetTap.Button("Install " + n, () => Sure(p, q, s.Name, left()), 0); }; draw(); fresh.Add(draw); return (UIElement)l;
            }).ToArray());
            p.Section("All apps"); var find = new SetField("", "Search " + SetupApps.All.Count + " apps", "\uE721", null, false) { Width = 210 }; int group = 0; var groups = new List<string> { "" }; groups.AddRange(SetupApps.Groups); var body = new StackPanel { Tag = "joined" }; Action list = null; bool more = false;
            var pick = new SetDrop(groups.Select(g => g == "" ? "Popular" : g).ToArray(), 0, n => { group = n; more = false; if (find.Box.Text != "") find.Clear(); list(); }); p.Card(new SetLine("\uE896", "Find an app", "Halo gets it from its own maker", find), new SetLine("\uE71D", "Kind of app", null, pick), body); var rows = new List<Action>();
            list = delegate
            {
                foreach (Action a in rows) fresh.Remove(a); rows.Clear(); body.Children.Clear(); var l = SetupApps.Find(find.Box.Text.Trim(), find.Box.Text.Trim() == "" ? groups[group] : ""); int most = more ? l.Count : 10; Action<UIElement> add = e => { body.Children.Add(new Border { Height = 1, Background = SetPaint.Hair, Margin = new Thickness(16, 0, 16, 0) }); body.Children.Add(e); };
                foreach (SetupApp x in l.Take(most)) { SetupApp a = x; var end = new Border(); var line = new SetLine(AppLogos.For(a, 26), a.Name, a.What, end) { MinHeight = 46 }; string was = null; Action draw = delegate { string now = State(q, a); if (now == was) return; was = now; end.Child = now == "" ? (UIElement)SetTap.Button("Install", () => { if (!App.Preview && can) q.Install(new[] { a }); }, 0) : Ui.T(now, 12.5, a.Installed ? SetPaint.Good : Ui.Dim, false); }; draw(); rows.Add(draw); fresh.Add(draw); add(line); }
                if (l.Count == 0) add(Ui.T("Nothing found. The Microsoft Store or the maker\u2019s website may have it.", 12.5, Ui.Dim, false).At(16, 14, 16, 16)); if (l.Count > most) add(new SetLine("\uE70D", "Show all " + l.Count, null, null) { MinHeight = 42, Tap = delegate { more = true; list(); } });
            };
            find.Box.TextChanged += delegate { more = false; list(); }; list(); p.Children.Add(SetPaint.Wrap("The apps and their licence terms belong to their makers; with Install you accept those terms. Some ask for permission.", 11.5, Ui.Dim, false).At(3, 0, 0, 8));
            Func<string, string, string, string, string, SetLine> go = (g, t, s, page, row) => new SetLine(g, t, s, SetPaint.Icon("\uE76C", 11, SetPaint.Soft)) { MinHeight = 46, Tap = () => p.View.Go(page, row) };
            p.Section("Remove"); p.Card(go("\uE74D", "Remove an app", "Anything you installed, with what it leaves behind", "apps", AppPages.Top), go("\uE75C", "Clean up files", "Old and needless files, and what takes the most space", "apps", AppPages.Free));
            Func<string, string, string, string, SetLine> step = (g, t, s, id) => new SetLine(g, t, s, SetTap.Button("Open", () => Setup.Open(id), 0));
            SlimPage.Show(p); p.Section("This PC"); p.Card(Lite.Row(p));
            p.Section("Start again"); p.Card(step("\uE777", "Keep this PC or wipe it", "Halo explains both. Wiping is done by Windows itself, and never without asking you there", "clean"));
            if (App.Preview) return; Dispatcher ui = p.Dispatcher; bool due = false; Action look = delegate { if (due) return; due = true; ui.BeginInvoke(new Action(delegate { due = false; if (!p.Dead) all(); }), DispatcherPriority.Background); }; q.Changed += look; p.OnLeave(delegate { q.Changed -= look; }); p.Load(() => SetupApps.Names(), n => { SetupApps.Mark(n); all(); });
        }
        static SetupJob Job(SetupQueue q, SetupApp a) { return q.Jobs.Find(j => j.Key == "app:" + a.Id); }
        static bool Busy(SetupQueue q, SetupApp a) { SetupJob j = Job(q, a); return j != null && !j.Over; }
        internal static string State(SetupQueue q, SetupApp a)
        {
            if (a.Installed) return "On this PC"; SetupJob j = Job(q, a); if (j == null || j.State == SetupState.Cancelled) return ""; if (j.State == SetupState.Failed) return "Did not work"; return j.State == SetupState.Waiting ? "Waiting" : j.State == SetupState.Downloading ? j.Percent > 0 ? "Getting it, " + j.Percent + "%" : "Getting it\u2026" : j.State == SetupState.Done ? "On this PC" : "Installing\u2026";
        }
        static void Sure(SetPage p, SetupQueue q, string name, List<SetupApp> l)
        {
            var c = Ui.Col(SetPaint.Wrap(string.Join(", ", l.Select(a => a.Name)), 13, null, true), SetPaint.Wrap("Halo installs them one after another. With Install you accept the licence terms of their makers.", 12.5, Ui.Dim, false).At(0, 8, 0, 0));
            p.View.Ask("Install " + l.Count + (l.Count == 1 ? " app" : " apps") + " for " + name + "?", c, "Install", "Not now", false, () => { if (!App.Preview && q.Runner.Here) q.Install(l); }, null);
        }

        public static void Help(SetPage p)
        {
            p.Card(new SetLine("\uE768", "Learn by doing", "A small card shows what to press and goes on when you did it. Stop whenever you like", SetTap.Button("Start", Tour.Open, 1)), new SetLine("\uE8A7", "Guide in its own window", "Handy to keep beside what you are doing. Win + F1 opens it too", SetTap.Button("Open", Guide.Open, 0)));
            foreach (GuideChapter x in GuideText.All)
            {
                p.Section(x.Name); IEnumerable<GuideItem> items = x.Id == "keys" ? GuideText.Lines() : x.Items; p.Card(items.Select(i =>
                {
                    if (i.Keys != null) { bool on = GuideText.On(i); var caps = Panels.Keys(i.Keys); caps.Margin = new Thickness(0, 0, -4, 0); return (UIElement)new SetLine(null, i.Name, on ? null : "Switched off in Halo", caps) { Opacity = on ? 1 : 0.45, MinHeight = 40 }; }
                    Action go = i.Go; return new SetLine(i.Glyph, i.Name, i.Text, go == null ? null : SetTap.Button(i.Button, () => { try { go(); } catch (Exception e) { Log.Write("guide: " + e.Message); } }, 0));
                }).ToArray());
            }
        }
    }

    partial class SetupView
    {
        // ================================================================ 8 the guide in short
        SetupStep GuideStep()
        {
            var board = new KeyBoard(470) { HorizontalAlignment = HorizontalAlignment.Center }; var all = new List<Choice>(); int now = -1; bool own = false; var keys = new[] { "Win", "Win|I", "Win|E", "Alt|Tab", "Win|A", "Win|Shift|S", "Win|V", "Win|N", "Win|Tab", "Win|Enter", "Win|.", "Win|F1" };
            Action<int> pick = n => { if (n == now) return; now = n; for (int i = 0; i < all.Count; i++) all[i].On = i == n; board.Show(keys[n], "tap"); };
            Action<string, string> card = (title, text) => { int n = all.Count; var k = Panels.Keys(keys[n]); k.HorizontalAlignment = HorizontalAlignment.Left; Choice c = new Choice(Ui.Col(k, Ui.T(title, 13.5, null, true).At(1, 8, 0, 0), SetPaint.Wrap(text, 12, Ui.Dim, false).At(1, 2, 0, 0)), () => { own = true; pick(n); }, 12); c.Over = () => { own = true; pick(n); }; all.Add(c); };
            card("Search", "Apps, files and settings"); card("Settings", "Just start typing"); card("Files", "With favourites and recent"); card("Switch", "To another window, in games too"); card("Quick tools", "For a moment"); card("Screenshot", "With drawing"); card("Clipboard", "What you copied before"); card("Notifications", "What you missed"); card("Overview", "All your workspaces"); card("Terminal", "Halo\u2019s own"); card("Emoji", "And special signs"); card("Guide", "Where everything is"); pick(0);
            var film = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2700) }; film.Tick += delegate { if (Steps[At].Id != "guide" || !IsVisible) { film.Stop(); return; } if (!own) pick((now + 1) % all.Count); };
            return new SetupStep { Id = "guide", Title = "Find your way", Sub = "Point at a card and watch the keys. After Finish, a short tour lets you try them for real.", Body = Ui.Col(board.At(0, 0, 0, 16), Board(190, all)), Enter = delegate { own = false; if (!App.Preview) film.Start(); } };
        }
    }
}

using System; using System.Collections.Generic; using System.Linq; using System.Windows; using System.Windows.Controls; using System.Windows.Media;
namespace Halo
{
    // Personalise: everything about how the desktop looks, each part on a page of its own. And the pages of "Install and setup".
    static partial class SetPages
    {
        // ---- switches for parts of Halo. Each stands where you would look for it; the rest is under "Parts of Halo".
        internal const string InBar = "title,song,beats,date,layout,tray,sound,network,gear,weather,news"; const string Elsewhere = "bar,dock," + InBar + ",card,dj,box,menu,light,farewell";
        internal static string Loose { get { var gone = Elsewhere.Split(','); return string.Join(",", Parts.All.Where(x => x.See == null && !gone.Contains(x.Id)).Select(x => x.Id)); } }
        internal static string Named(string ids) { return string.Join(",", ids.Split(',').Select(x => "Feature: " + Parts.Find(x).Name)); }
        internal static UIElement[] Switches(SetPage p, string ids, Action told = null) { return ids.Split(',').Select(x => (UIElement)Part(p, Parts.Find(x), told)).ToArray(); }
        static SetLine Part(SetPage p, PartDef d, Action told)
        {
            SetToggle t = null; t = new SetToggle(d.Get, v => { if (Parts.Set(d.Id, v)) { if (told != null) told(); return; } t.Dispatcher.BeginInvoke(new Action(t.Show)); Says(p, "Keep one of these", Parts.Last); }); return new SetLine(d.Glyph, d.Name, d.Sub, t) { Key = "Feature: " + d.Name };
        }
        internal static void Features(SetPage p)
        {
            SetLine top = null; Action say = null; top = new SetLine("\uE73E", "Turn everything back on", "", SetTap.Button("Turn on", delegate { Parts.Restore(); p.View.Again(); }, 0)); say = delegate { int n = Parts.All.Count(x => x.Id != "keys" && !x.Get()); top.Say(n == 0 ? "Everything is on. Switch off what you do not like; it is gone at once" : n == 1 ? "One thing is off" : n + " things are off, also counting the bar, the dock and borders"); }; say(); p.Card(top);
            foreach (var g in Loose.Split(',').Select(Parts.Find).GroupBy(x => x.Group)) { p.Section(g.Key); p.Card(Switches(p, string.Join(",", g.Select(x => x.Id)), say)); }
        }

        internal static void ThemesPage(SetPage p) { LookCards(p); }

        // ---- the top bar and the dock
        static void Moved(SetPage p) { p.View.Save(); if (!App.Preview) App.PartsChanged("places"); }
        internal static void TopBar(SetPage p)
        {
            Action save = p.View.Save; p.Card(Switches(p, "bar").Concat(new UIElement[] { p.Slide("\uE740", "Bar height", null, 26, 56, 1, K.BarHeight, v => (int)v + " px", v => { K.BarHeight = (int)v; save(); }, Redraw), new SetLine("\uE7C2", "Place of the bar", "At the bottom it becomes a taskbar, with the clock at the right", new SetPick(new[] { "Top", "Bottom" }, K.Shell.BarLow ? 1 : 0, n => { K.Shell.BarLow = n == 1; if (n == 0 && K.Shell.DockForm == "bar") K.Shell.DockForm = "float"; save(); if (!App.Preview) App.Rebuild(); })) }).ToArray());
            ArrangeBoard.Add(p); p.Section("What stands in it"); p.Card(Switches(p, "title,song,beats,date,layout,tray,sound,network,gear")); p.Card(p.Link("Workspaces", "The dots at the left, and how many there are", "multitasking", "\uE8A9"));
            p.Section("Weather and news"); SetLine line = null; SetField f = null; f = new SetField(K.City, "City", null, async s =>
            {
                if (App.Preview) return; if (s == "") { K.City = ""; Weather.Text = Weather.Detail = ""; save(); SignInFeed.Write(); Redraw(); line.Say("Weather is off"); return; }
                line.Say("Looking for " + s + "\u2026"); bool ok = await Weather.SetCity(s); line.Say(ok ? "Found " + K.City : "No city found with that name"); if (ok) f.Box.Text = K.City;
            }, false) { Width = 200 }; line = new SetLine("\uE707", "Weather city", "Press Enter. Leave it empty for no weather", f); p.Card(new UIElement[] { line }.Concat(Switches(p, "weather,news")).ToArray());
        }
        internal static void DockPage(SetPage p)
        {
            Action save = p.View.Save; p.Card(Switches(p, "dock").Concat(new UIElement[] {
                p.Slide("\uE740", "Dock size", null, 24, 72, 1, K.DockIcon, v => (int)v + " px", v => { K.DockIcon = (int)v; Retile(); save(); }, null),
                p.Slide("\uE8A3", "Dock zoom", "How much icons grow under the pointer", 1, 2, 0.05, K.DockZoom, v => (int)Math.Round(v * 100) == 100 ? "Off" : Math.Round(v * 100) + "%", v => { K.DockZoom = Math.Round(v, 2); Retile(); save(); }, null),
                new SetLine("\uE7F4", "Edge of the dock", "In the bar: for a bar at the bottom", new SetPick(new[] { "Bottom", "Left", "In the bar" }, K.Shell.DockForm == "left" ? 1 : K.Shell.DockForm == "bar" ? 2 : 0, n => { K.Shell.DockForm = n == 1 ? "left" : n == 2 ? "bar" : "float"; if (n == 2) { K.Shell.BarLow = true; K.DockAutoHide = false; K.DockIcon = Math.Min(K.DockIcon, 30); K.BarHeight = Math.Max(K.BarHeight, K.DockIcon + 22); } save(); if (!App.Preview) App.Rebuild(); p.View.Again(); })),
                new SetLine("\uE7C2", "Place of the dock", "Along that edge", new SetPick(new[] { "Start", "Middle", "End" }, K.Places.Dock + 1, n => { K.Places.Dock = n - 1; Moved(p); })),
                p.Switch("\uE7B3", "Hide the dock by itself", "It comes back when you move to the bottom edge", () => K.DockAutoHide, v => { K.DockAutoHide = v; Retile(); save(); }) }).ToArray());
            p.Section("When you use it"); p.Card(p.Take(MovePage.Add, "Window previews", "Preview size", "Preview delay", "Previews arrive").Concat(p.Take(KeyPage.Add, "Previews of closed apps")).Concat(p.Take(MovePage.Add, "Dock bubble")).ToArray());
            p.Section("Windows"); p.Card(p.Switch("\uE7F4", "Dock on every screen", "Off keeps it on your main screen", () => K.Shell.DockAll, v => { K.Shell.DockAll = v; save(); if (!App.Preview) App.Rebuild(); }), p.Switch("\uE75B", "Hide the Windows taskbar", "Halo\u2019s bar and dock take its place", () => K.HideWindowsTaskbar, v => { K.HideWindowsTaskbar = v; save(); if (App.Preview) return; if (v) Taskbar.Apply(); else Taskbar.Restore(); }));
        }
        internal static void Borders(SetPage p)
        {
            KeySet k = K.KeySet; UIElement[] more = null; Action use = delegate { p.View.Save(); foreach (UIElement e in more) { e.Opacity = k.Lines == "off" ? 0.4 : 1; e.IsHitTestVisible = k.Lines != "off"; } if (App.Preview || App.Tiler == null) return; App.Tiler.Lines(false); if (k.Lines == "off") GameLine.Clear(); };
            var games = p.Take(KeyPage.Borders, "Border around games", "Thickness in games"); var only = p.Switch("\uE737", "Only the app you work in", "The others have no border", () => k.Lines == "active", v => { k.Lines = v ? "active" : "all"; use(); }); more = new UIElement[] { only }.Concat(games).ToArray();
            p.Card(p.Switch("\uE922", "Border around apps", "A thin line in your accent colour. Off takes it away everywhere, around games too", () => k.Lines != "off", v => { k.Lines = v ? "all" : "off"; use(); foreach (SetToggle t in new[] { Find<SetToggle>(only) }) if (t != null) t.Show(); })); p.Card(more);
            foreach (UIElement e in more) { e.Opacity = k.Lines == "off" ? 0.4 : 1; e.IsHitTestVisible = k.Lines != "off"; }
        }
        internal static void Animations(SetPage p)
        {
            Action save = p.View.Save; p.Card(new SetLine("\uE945", "Motion", "How quickly everything in Halo glides. Off is the lightest for a slow PC", new SetPick(speeds, Speed(K.AnimationMs), n => { K.AnimationMs = speedMs[n]; save(); })));
            p.Section("Opening and closing windows"); p.Card(p.Take(MovePage.Add, "Opening and minimising", "Closing", "Animation speed"));
        }
        // ---- Install and setup
        internal static void GetApps(SetPage p) { SetupPage.Install(p); p.Without("Remove", "Set up Halo", "Start clean"); }
        internal static void SetupAgain(SetPage p)
        {
            Func<string, string, string, string, SetLine> step = (g, t, s, id) => new SetLine(g, t, s, SetTap.Button("Open", () => { if (!App.Preview) Setup.Open(id); }, 0));
            p.Card(step("\uE9E9", "The whole setup screen", "All steps, one after another. What you have now stays until you click Finish", "hello"), step("\uE777", "Keep this PC or wipe it", "Halo explains both. Wiping is done by Windows itself, and never without asking you there", "clean"));
        }
        internal static void Starting(SetPage p)
        {
            Action save = p.View.Save; p.Card(new UIElement[] { p.Switch("\uE7E8", "Start with the PC", null, Startup.Get, v => { if (!App.Preview) Startup.Set(v); }), p.Switch("\uE76E", "Greeting after sign-in", "The loading screen, and a short welcome while your desktop gets ready", () => K.Welcome, v => { K.Welcome = v; save(); }) }.Concat(Switches(p, "farewell")).ToArray());
            p.Card(new SetLine("\uE711", "Quit Halo", "Brings back the Windows taskbar. Everything here applies at once, so there is no need to restart.", SetTap.Button("Quit", () => p.View.Ask("Quit Halo?", SetPaint.Wrap("The bar and dock stop and the Windows taskbar returns. Your windows stay open.", 12.5, Ui.Dim, false), "Quit", "Cancel", true, () => { if (!App.Preview) App.Quit(); }, null), 0)));
        }
        internal static void GuideTop(SetPage p) { SetupPage.Help(p); p.Only(s => s == ""); }
        internal static void Chapter(SetPage p, GuideChapter c) { SetupPage.Help(p); p.Only(s => s == c.Name); }
    }
}

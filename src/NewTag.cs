using System; using System.Collections.Generic; using System.Linq; using System.Threading.Tasks; using System.Windows; using System.Windows.Controls; using System.Windows.Media;
namespace Halo
{
    // What is waiting: a new Halo, updates of Windows, or both. The little tag beside Updates in the settings shows it.
    static class NewTag
    {
        public static int Windows { get; private set; } public static event Action Changed; static DateTime looked;   // UI thread
        public static bool Halo { get { return Release.Known != null && Release.Known.Number > Release.Number && Release.Known.Number > Config.Now.Updates.SeenHalo; } }
        static List<string> waiting; static List<string> Seen { get { return Config.Now.Updates.Seen; } }
        internal static int New(IEnumerable<string> now, ICollection<string> seen) { return now == null ? 0 : now.Count(t => !seen.Contains(t)); }
        static int Unread { get { return New(waiting, Seen); } }
        // The page was opened: read. It comes back only for a newer Halo, or for an update of Windows that you have not seen there. Before Windows has answered, nothing is known, so nothing is forgotten either.
        public static void Read()
        {
            if (App.Preview) return; var u = Config.Now.Updates; int h = Release.Known == null ? u.SeenHalo : Math.Max(u.SeenHalo, Release.Known.Number); var l = waiting == null ? u.Seen : u.Seen.Concat(waiting).Distinct().ToList(); if (l.Count > 80) l = l.Skip(l.Count - 80).ToList(); if (h == u.SeenHalo && l.Count == u.Seen.Count) return; u.SeenHalo = h; u.Seen = l; Config.Save(); Say();
        }
        public static void Say() { if (Changed != null) Changed(); }
        public static void Tell(List<string> l) { if (l == null) return; waiting = l; Windows = l.Count; Say(); }
        internal static string Text(bool halo, int windows) { return halo ? "New" : windows > 0 ? Math.Min(windows, 99).ToString() : ""; }
        internal static string Tip(bool halo, int windows) { string w = windows == 1 ? "1 update of Windows" : windows + " updates of Windows"; return halo && windows > 0 ? "A new version of Halo, and " + w : halo ? "A new version of Halo" : windows > 0 ? w : ""; }
        // Only when the settings open, and not more than once in ten minutes. Asks what Windows already knows; nothing goes over the internet.
        public static void Look()
        {
            if (App.Preview || (DateTime.Now - looked).TotalMinutes < 10) return; looked = DateTime.Now; var ui = System.Windows.Threading.Dispatcher.CurrentDispatcher;
            Task.Run(delegate { List<string> n = null; try { n = SetMore.Waiting(); } catch (Exception e) { Log.Write("updates waiting: " + e.Message); } ui.BeginInvoke(new Action(delegate { Tell(n); })); });
        }
        // By itself, a few times a day, so that you also hear of an update of Windows when you never open the settings. Once for the same updates.
        public static void Watch() { if (App.Preview) return; Round(); var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromHours(4) }; t.Tick += delegate { Round(); }; t.Start(); }
        static void Round() { var ui = System.Windows.Threading.Dispatcher.CurrentDispatcher; Task.Run(delegate { List<string> n = null; try { n = SetMore.Waiting(); } catch (Exception e) { Log.Write("updates waiting: " + e.Message); } ui.BeginInvoke(new Action(delegate { Tell(n); Say(n); })); }); }
        static void Say(List<string> l)
        {
            var u = Config.Now.Updates; if (l == null || l.Count == 0 || !u.Tell || Config.Now.Quiet || New(l, Seen) == 0) return; string sig = string.Join("|", l.OrderBy(x => x)); if (sig.Length > 600) sig = sig.Substring(0, 600); if (sig == u.ToldWindows) return;
            if (Toast.Own(new Note { App = "Halo", Title = l.Count == 1 ? "Windows has an update" : "Windows has " + l.Count + " updates", Text = "Click to see and install " + (l.Count == 1 ? "it" : "them"), At = DateTime.Now, Go = () => SettingsHub.Open("update") })) { u.ToldWindows = sig; Config.Save(); }
        }
        // Something waits, also when you have seen it already.
        public static bool Mute { get { return !App.Preview && !Config.Now.Updates.Tell; } }   // switched off on the Updates page: no pop-up, no light on the gear, no line in the panels. The tag beside Updates in the settings stays
        public static bool Any { get { return App.Preview || Release.Known != null && Release.Known.Number > Release.Number || Windows > 0; } }
        internal static string Line(int halo, int windows) { string w = windows == 1 ? "1 Windows update" : windows + " Windows updates"; return halo > 0 ? "Halo " + halo + " is ready" + (windows > 0 ? ", and " + w : "") : windows > 0 ? w + (windows == 1 ? " is waiting" : " are waiting") : ""; }
        // A clear line with a button, for the start page of the settings and the control panel. It is there as long as something waits.
        public static FrameworkElement Bar(Action go)
        {
            var t = Ui.T("", 13, null, true); t.VerticalAlignment = VerticalAlignment.Center; t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(0, 0, 8, 0); var d = new DockPanel(); var b = SetTap.Button("Update", go, 1); DockPanel.SetDock(b, System.Windows.Controls.Dock.Right); var i = SetPaint.Icon("\uE895", 15, SetPaint.Accent).At(4, 0, 10, 0); DockPanel.SetDock(i, System.Windows.Controls.Dock.Left); d.Children.Add(b); d.Children.Add(i); d.Children.Add(t);
            var x = new Border { Child = d, Padding = new Thickness(10, 8, 8, 8), CornerRadius = new CornerRadius(16), Background = SetHalo.Lit(), BorderBrush = SetHalo.Rim, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 0, 10) };
            Action draw = delegate { string s = App.Preview ? Line(Release.Number + 1, 2) : Line(Release.Known != null && Release.Known.Number > Release.Number ? Release.Known.Number : 0, Windows); t.Text = s; x.Visibility = s == "" || Mute ? Visibility.Collapsed : Visibility.Visible; }; draw(); x.Loaded += delegate { Changed -= draw; Changed += draw; draw(); }; x.Unloaded += delegate { Changed -= draw; }; return x;
        }
        // A small light on the gear in the bar.
        public static FrameworkElement Dot(FrameworkElement on)
        {
            var g = new Grid(); g.Children.Add(on); var e = new System.Windows.Shapes.Ellipse { Width = 7, Height = 7, Fill = Ui.AccentB, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -1, -3, 0), IsHitTestVisible = false }; g.Children.Add(e); Action draw = delegate { e.Visibility = Any && !App.Preview && !Mute ? Visibility.Visible : Visibility.Collapsed; }; draw(); g.Loaded += delegate { Changed -= draw; Changed += draw; draw(); }; g.Unloaded += delegate { Changed -= draw; }; return g;
        }
        public static FrameworkElement Make()
        {
            var t = Ui.T("", 11, SetPaint.Ink, true); t.HorizontalAlignment = HorizontalAlignment.Center; var b = new Border { Child = t, Background = SetPaint.Accent, CornerRadius = new CornerRadius(9), Padding = new Thickness(7, 1, 7, 2), MinWidth = 20, Height = 18, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 8, 0), Visibility = Visibility.Collapsed };
            Action draw = delegate { string s = Text(Halo, Unread); bool quiet = s == "" && !App.Preview && Any; t.Text = s; b.MinWidth = quiet ? 8 : 20; b.Height = quiet ? 8 : 18; b.Padding = quiet ? new Thickness(0) : new Thickness(7, 1, 7, 2); b.Visibility = s == "" && !quiet ? Visibility.Collapsed : Visibility.Visible; b.ToolTip = SetPaint.Tip(Tip(Halo, Unread)); }; draw(); b.Loaded += delegate { Changed -= draw; Changed += draw; draw(); }; b.Unloaded += delegate { Changed -= draw; }; return b;
        }
        public static void Checks(Dictionary<string, Action> all)
        {
            all["tag-check"] = delegate { bool ok = Text(false, 0) == "" && Text(true, 3) == "New" && Text(false, 3) == "3" && Tip(true, 1) == "A new version of Halo, and 1 update of Windows" && Tip(false, 2) == "2 updates of Windows" && New(new[] { "a", "b" }, new[] { "a" }) == 1 && New(null, new string[0]) == 0 && Line(20, 0) == "Halo 20 is ready" && Line(20, 2) == "Halo 20 is ready, and 2 Windows updates" && Line(0, 1) == "1 Windows update is waiting" && Line(0, 0) == ""; System.IO.File.WriteAllText(System.IO.Path.Combine(App.outDir, "tag-check.txt"), ok ? "ALL PASSED" : "FAILED"); };
        }
    }
}

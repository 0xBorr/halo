using System; using System.Collections.Generic; using System.Threading.Tasks; using System.Windows; using System.Windows.Controls; using System.Windows.Media;
namespace Halo
{
    // What is waiting: a new Halo, updates of Windows, or both. The little tag beside Updates in the settings shows it.
    static class NewTag
    {
        public static int Windows { get; private set; } public static event Action Changed; static DateTime looked;   // UI thread
        public static bool Halo { get { return Release.Known != null && Release.Known.Number > Release.Number && Release.Known.Number > Config.Now.Updates.SeenHalo; } }
        static int Unread { get { return Windows > Config.Now.Updates.SeenWindows ? Windows : 0; } }
        // The page was opened: read. It comes back only for a newer Halo, or when Windows has more than you saw.
        public static void Read() { if (App.Preview) return; var u = Config.Now.Updates; int h = Release.Known == null ? u.SeenHalo : Math.Max(u.SeenHalo, Release.Known.Number); if (h == u.SeenHalo && Windows == u.SeenWindows) return; u.SeenHalo = h; u.SeenWindows = Windows; Config.Save(); Say(); }
        public static void Say() { if (Changed != null) Changed(); }
        public static void Count(int n) { if (n < 0) return; if (n < Config.Now.Updates.SeenWindows) { Config.Now.Updates.SeenWindows = n; if (!App.Preview) Config.Save(); } if (n == Windows) return; Windows = n; Say(); }
        internal static string Text(bool halo, int windows) { return halo ? "New" : windows > 0 ? Math.Min(windows, 99).ToString() : ""; }
        internal static string Tip(bool halo, int windows) { string w = windows == 1 ? "1 update of Windows" : windows + " updates of Windows"; return halo && windows > 0 ? "A new version of Halo, and " + w : halo ? "A new version of Halo" : windows > 0 ? w : ""; }
        // Only when the settings open, and not more than once in ten minutes. Asks what Windows already knows; nothing goes over the internet.
        public static void Look()
        {
            if (App.Preview || (DateTime.Now - looked).TotalMinutes < 10) return; looked = DateTime.Now; var ui = System.Windows.Threading.Dispatcher.CurrentDispatcher;
            Task.Run(delegate { int n = -1; try { n = SetMore.Waiting().Count; } catch (Exception e) { Log.Write("updates waiting: " + e.Message); } ui.BeginInvoke(new Action(delegate { Count(n); })); });
        }
        public static FrameworkElement Make()
        {
            var t = Ui.T("", 11, SetPaint.Ink, true); t.HorizontalAlignment = HorizontalAlignment.Center; var b = new Border { Child = t, Background = SetPaint.Accent, CornerRadius = new CornerRadius(9), Padding = new Thickness(7, 1, 7, 2), MinWidth = 20, Height = 18, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 8, 0), Visibility = Visibility.Collapsed };
            Action draw = delegate { string s = Text(Halo, Unread); t.Text = s; b.Visibility = s == "" ? Visibility.Collapsed : Visibility.Visible; b.ToolTip = SetPaint.Tip(Tip(Halo, Unread)); }; draw(); b.Loaded += delegate { Changed -= draw; Changed += draw; draw(); }; b.Unloaded += delegate { Changed -= draw; }; return b;
        }
        public static void Checks(Dictionary<string, Action> all)
        {
            all["tag-check"] = delegate { bool ok = Text(false, 0) == "" && Text(true, 3) == "New" && Text(false, 3) == "3" && Tip(true, 1) == "A new version of Halo, and 1 update of Windows" && Tip(false, 2) == "2 updates of Windows"; System.IO.File.WriteAllText(System.IO.Path.Combine(App.outDir, "tag-check.txt"), ok ? "ALL PASSED" : "FAILED"); };
        }
    }
}

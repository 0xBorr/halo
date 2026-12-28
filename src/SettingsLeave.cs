using System; using System.Diagnostics; using System.IO; using System.Windows; using System.Windows.Controls; using System.Windows.Media;
namespace Halo
{
    // The last page of the settings: taking Halo off this PC, with everything that happens said beforehand.
    static class LeavePage
    {
        internal static bool Keep = true, Windows = true, Apps = true; internal static Action<bool> Go = delegate(bool keep) { if (!App.Preview) Process.Start(new ProcessStartInfo(Install.Me, "--uninstall " + (keep ? "keep" : "all") + (Windows ? "" : "-nowindows") + (Apps ? "" : "-noapps")) { UseShellExecute = true }); };
        static UIElement Lines(string head, string glyph, Brush b, params string[] l)
        {
            var c = Ui.Col(Ui.T(head, 14, null, true).At(0, 0, 0, 4)); foreach (string s in l) { var d = new DockPanel(); var i = SetPaint.Icon(glyph, 12, b); i.VerticalAlignment = VerticalAlignment.Top; i.Margin = new Thickness(0, 4, 11, 0); DockPanel.SetDock(i, System.Windows.Controls.Dock.Left); d.Children.Add(i); d.Children.Add(SetPaint.Wrap(s, 13, Ui.B(205, 255, 255, 255), false)); c.Children.Add(d.At(0, 5, 0, 0)); } c.Margin = new Thickness(16, 13, 16, 15); return c;
        }
        public static void Show(SetPage p)
        {
            string dir = Config.Dir.TrimEnd('\\'); bool shop = Install.Workshop(dir); Keep = Windows = Apps = true;
            p.Card(Lines("This comes back", "\uE73E", SetPaint.Good, "The taskbar, the Start menu and the notifications of Windows", "File Explorer opens your folders again", "Your own lock screen and screen colours", "Halo no longer starts with the PC", "The power plan, the notification sound, and every setting of Windows that Halo switched off, exactly as it was"));
            p.Card(Lines("This stays", "\uE8B7", SetPaint.Accent, "All your files, photos, games and apps", "Apps and drivers that you installed with Halo", "What was saved inside an app that you removed, and trial versions from the maker of the PC. Those cannot come back", "Changes you made to Windows yourself, such as the screen size"));
            if (shop) p.Card(new SetLine("\uE8B7", "Halo\u2019s own folder", "Halo is made in this folder, so nothing in it is deleted: " + dir, null)); else p.Card(p.Switch("\uE74E", "Keep my settings and notes", "For when you install Halo again", () => Keep, v => Keep = v)); p.Card(p.Switch("\uE777", "Put Windows\u2019 settings back", "Off: what you cleaned up in Windows stays that way", () => Windows, v => Windows = v), p.Switch("\uE896", "Get removed apps back", "Most return at once, others come from the Microsoft Store", () => Apps, v => Apps = v));
            p.Card(new SetLine("\uE74D", "Uninstall Halo", "Takes less than a minute. You can install it again with HaloSetup.exe", SetTap.Button("Uninstall", () => p.View.Ask("Uninstall Halo?", SetPaint.Wrap(shop ? "Halo closes and Windows gets its own desktop back. Halo\u2019s folder stays." : Keep ? "Halo closes and is deleted from this PC. Your settings and notes stay." : "Halo closes and is deleted from this PC, with your Halo settings and your Halo notes. That cannot be undone.", 12.5, Ui.Dim, false), "Uninstall", "Keep Halo", true, () => { try { Go(Keep); } catch (Exception e) { Log.Write("uninstall: " + e.Message); } }, null), 2)));
        }
    }
}

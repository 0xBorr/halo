using System; using System.Collections.Generic; using System.Linq; using System.Windows; using System.Windows.Controls; using System.Windows.Media;
namespace Halo
{
    class BarBit { public string Id, Name, Glyph; public bool Extra; public BarBit(string id, string name, string glyph, bool extra) { Id = id; Name = name; Glyph = glyph; Extra = extra; } }

    // Every part of the top bar that can have a place of its own. The extras are additions: off until somebody wants them.
    static class BarBits
    {
        public static readonly string[] Extras = { "pulse", "shot", "clip", "night", "power", "live", "shelf" };
        public static readonly BarBit[] All = {
            new BarBit("spaces", "Workspaces", "\uE8A9", false), new BarBit("title", "Name of the app", "\uE8D2", false), new BarBit("weather", "Weather", "\uE753", false), new BarBit("layout", "Window layout", "\uE799", false), new BarBit("tray", "Background apps", "\uE70E", false), new BarBit("sound", "Sound", "\uE767", false), new BarBit("network", "Network", "\uE774", false),
            new BarBit("battery", "Battery", "\uE83F", false), new BarBit("gear", "Quick settings", "\uE713", false), new BarBit("bell", "Notifications", "\uEA8F", false),
            new BarBit("pulse", "Processor and memory", "\uE9D9", true), new BarBit("shot", "Screenshot", "\uE7F9", true), new BarBit("clip", "Clipboard history", "\uE77F", true), new BarBit("night", "Night light", "\uE708", true), new BarBit("power", "Power menu", "\uE7E8", true), new BarBit("live", "Microphone and camera light", "\uE720", true), new BarBit("shelf", "Shelf for files", "\uE7B8", true) };
        public static bool Extra(string id) { return Array.IndexOf(Extras, id) >= 0; }
        public static bool On(string id) { return Extra(id) ? Config.Now.Shell.Extra.Contains(id) : Parts.On(id); }
        public static void Quiet(string id, bool on)   // only remembered; nothing is saved or redrawn yet
        {
            if (!Extra(id)) { Config.Now.Parts.Set(id, on); return; } var l = Config.Now.Shell.Extra.Where(x => x != id).ToList(); if (on) l.Add(id); Config.Now.Shell.Extra = l;
        }
        public static void Set(string id, bool on)
        {
            if (!Extra(id) && Parts.Find(id).Get() != on) { Parts.Set(id, on); return; } Quiet(id, on); if (App.Preview) return; Config.Save(); if (id == "spaces") Rooms.Fit(); else App.PartsChanged(id);
        }
    }

    // The battery and the extras in one bar. Nothing here has a clock of its own: the bar's second does it, and only for what is really there.
    class BarCells
    {
        public readonly Dictionary<string, FrameworkElement> All = new Dictionary<string, FrameworkElement>(); readonly BatteryMark mark = new BatteryMark(); readonly TextBlock percent = Ui.T("", 12.5, null, false), load = Ui.T("", 12.5, null, false); readonly Border battery, pulse, night; readonly LiveLight live; readonly TextBlock held = Ui.T("", 12, null, true); int turn;
        public BarCells(Bar b, Func<UIElement, Action, string, Border> cell)
        {
            battery = cell(Ui.Row(mark, percent.At(6, 0, 0, 0)), () => SettingsHub.Open("power"), "Battery"); All["battery"] = battery;
            pulse = cell(load, () => TaskHub.Open("performance"), "Processor and memory. Click for the task manager"); All["pulse"] = pulse; All["shot"] = cell(Ui.I("\uE7F9", 14), () => Snip.Open(), "Screenshot"); All["clip"] = cell(Ui.I("\uE77F", 14), () => ClipPanel.Toggle(), "Clipboard history");
            night = cell(Ui.I("\uE708", 14), delegate { Night.Set(!Night.On); Tick(true); }, "Night light"); All["night"] = night; Border power = null; power = cell(Ui.I("\uE7E8", 14), delegate { if (Flyout.Open != null) Flyout.Open.Shut(); Point p = power.PointToScreen(new Point(0, 0)); HaloMenu.Show((int)p.X, Bar.MenuY(b.M), Takeover.PowerItems()); }, "Shut down, restart, and Windows\u2019 own tools"); All["power"] = power; live = new LiveLight(cell); All["live"] = live; Border shelf = null; var tray = Ui.Row(Ui.I("\uE7B8", 14), held.At(5, 0, 0, 0)); shelf = cell(tray, delegate { FileShelf.Toggle(b, (int)shelf.PointToScreen(new Point(shelf.ActualWidth / 2, 0)).X); }, "Shelf: drop files here to keep them at hand"); FileShelf.Catch(shelf, on => tray.Opacity = on ? 0.45 : 1); All["shelf"] = shelf;
        }
        public static bool Fits(string id) { return id != "battery" || Battery.Here || App.Preview; }
        public void Tick(bool now)
        {
            if (!now && turn++ % 2 != 0) return; if (battery.Visibility == Visibility.Visible)
            {
                BatteryState s = App.Preview ? new BatteryState { Here = true, Percent = 72, Plugged = true, Charging = true, Minutes = 48 } : Battery.Now; mark.Show(s.Percent, s.Charging); string t = s.Percent + "%", tip = Battery.Say(s); if (percent.Text != t) percent.Text = t; if (!tip.Equals(battery.ToolTip)) battery.ToolTip = tip; Battery.Watch(s);
            }
            if (pulse.Visibility == Visibility.Visible) { int m; Stats.Ram(out m); string t = Stats.Cpu() + "%  \u00B7  " + m + "%"; if (load.Text != t) load.Text = t; }
            if (live.Visibility == Visibility.Visible) live.Look(); string kept = FileShelf.Count == 0 ? "" : FileShelf.Count.ToString(); if (held.Text != kept) held.Text = kept; held.Visibility = kept == "" ? Visibility.Collapsed : Visibility.Visible;
            if (night.Visibility == Visibility.Visible) { double o = Night.On ? 1 : 0.5; if (night.Opacity != o) night.Opacity = o; }
        }
    }
}

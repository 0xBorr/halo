using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using K = System.Windows.Input.Key;

namespace Halo
{
    // A list with the details of the chosen row beside it, or below it when the window is narrow.
    class ToolSplit : Grid
    {
        public readonly StackPanel Info = new StackPanel(); readonly Border card; readonly FrameworkElement list; int way;
        public ToolSplit(FrameworkElement l)
        {
            list = l; card = new Border { Background = SetPaint.Card, BorderBrush = SetPaint.Rim, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Child = new SetScroll(new Border { Child = Info, Padding = new Thickness(16, 14, 16, 14) }), Visibility = Visibility.Collapsed }; Children.Add(l); Children.Add(card); SizeChanged += delegate { Lay(); };
        }
        void Lay()
        {
            int w = card.Visibility != Visibility.Visible ? 1 : ActualWidth < 700 ? 2 : ActualWidth < 960 ? 3 : 4; if (w == way) return; way = w; ColumnDefinitions.Clear(); RowDefinitions.Clear(); SetRow(card, 0); SetColumn(card, 0); if (w == 1) return;
            if (w == 2) { RowDefinitions.Add(new RowDefinition { Height = new GridLength(3, GridUnitType.Star) }); RowDefinitions.Add(new RowDefinition { Height = new GridLength(2, GridUnitType.Star) }); SetRow(card, 1); card.Margin = new Thickness(10, 4, 10, 10); } else { ColumnDefinitions.Add(new ColumnDefinition()); ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w == 3 ? 290 : 350) }); SetColumn(card, 1); card.Margin = new Thickness(4, 4, 12, 12); }
        }
        public void Show(bool on) { card.Visibility = on ? Visibility.Visible : Visibility.Collapsed; Lay(); }
        public void Head(string glyph, string name, string sub) { Info.Children.Clear(); var t = SetPaint.Wrap(name, 16, null, true); var c = Ui.Col(t); if (!string.IsNullOrEmpty(sub)) c.Children.Add(SetPaint.Wrap(sub, 12.5, Ui.Dim, false).At(0, 2, 0, 0)); var d = new DockPanel { Margin = new Thickness(0, 0, 0, 12) }; if (glyph != null) { var i = new Border { Width = 30, Child = SetPaint.Icon(glyph, 20, SetPaint.Accent), VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(0, 2, 6, 0) }; DockPanel.SetDock(i, System.Windows.Controls.Dock.Left); d.Children.Add(i); } d.Children.Add(c); Info.Children.Add(d); }
        public void Note(string text, Brush b) { Info.Children.Add(new Border { Child = SetPaint.Wrap(text, 12.5, b, false), Background = SetPaint.Well, CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 9, 12, 10), Margin = new Thickness(0, 0, 0, 12) }); }
    }

    class DevApp : ToolApp
    {
        readonly ToolList list = new ToolList(new ToolCol("", 1)) { Tree = true, High = 32 }; readonly ToolSplit split; readonly HashSet<string> open = new HashSet<string>(); List<DevInfo> all = new List<DevInfo>(); string find = "", want = ""; bool hidden, loaded, again, busy; readonly TextBlock count;
        public static Func<bool, List<DevInfo>> Source = DevWork.Read;
        public DevApp()
        {
            Hint = "Search devices"; split = new ToolSplit(list); var scan = SetTap.Button("Scan for changes", Scan, 0); var hid = SetTap.Button("Show hidden devices", null, 0); hid.Go = () => { hidden = !hidden; ((TextBlock)hid.Child).Text = hidden ? "Hide what is not there" : "Show hidden devices"; Read(); };
            var bar = Buttons(scan, hid); bar.Margin = new Thickness(14, 2, 14, 8); count = Ui.T("", 12, Ui.Dim, false).At(16, 6, 16, 8); Body = Dock3(bar, count, split); list.Empty = "Looking at your devices\u2026";
            list.Folded = r => { string k = (string)r.Tag; if (!open.Remove(k)) open.Add(k); Flat(); }; list.Chosen = Chose; list.Menu = Menu; list.Keys = (k, r) => { var d = r == null ? null : r.Tag as DevInfo; if (d == null || k != K.Delete) return false; Remove(d); return true; };
        }
        public override void Start() { Read(); list.Focus(); } public override void Changed() { if (loaded) Read(); }
        public override bool Key(Key k, ModifierKeys m) { if (k == K.F5) { Scan(); return true; } return false; }
        public override void Find(string s) { find = s; Flat(); }
        void Read()
        {
            if (busy) { again = true; return; } busy = true; bool h = hidden; View.Load(loaded ? null : "Looking at your devices\u2026", () => Source(h), l => { busy = false; loaded = true; all = l; Flat(); Chose(list.Row); if (again) { again = false; Read(); } }, e => { busy = false; list.Empty = "Windows did not say which devices there are"; list.Show(new List<ToolRow>(), false); });
        }
        static bool Has(DevInfo d, string s) { return new[] { d.Name, DevText.Kind(d), d.Maker, d.Driver, d.Id, d.Provider, d.Service }.Concat(d.Hardware).Any(x => x.IndexOf(s, StringComparison.CurrentCultureIgnoreCase) >= 0); }
        void Flat()
        {
            if (!loaded) return; var l = new List<ToolRow>(); var see = (find == "" ? all : all.Where(d => Has(d, find))).ToList(); var bad = see.Where(d => d.Bad).OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            if (bad.Count > 0) { l.Add(new ToolRow("#bad", null, "Needs a look", bad.Count.ToString()) { Head = true }); foreach (DevInfo d in bad) l.Add(new ToolRow("!" + d.Id, d, d.Name) { Glyph = "\uE7BA", Mark = SetPaint.Danger, Sub = DevText.Why(d.Problem) }); l.Add(new ToolRow("#all", null, "Everything", see.Count.ToString()) { Head = true }); }
            foreach (var g in see.GroupBy(DevText.Kind).OrderBy(g => g.Key, StringComparer.CurrentCultureIgnoreCase)) { bool on = find != "" || open.Contains(g.Key); l.Add(new ToolRow("%" + g.Key, g.Key, g.Key + "   " + g.Count()) { Fold = on ? 2 : 1, Glyph = DevText.Glyph(g.First()), Mark = SetPaint.Accent }); if (on) foreach (DevInfo d in g.OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase)) l.Add(new ToolRow(d.Id, d, d.Name + (d.Off ? "   (off)" : "")) { Depth = 1, Glyph = d.Bad ? "\uE7BA" : d.Off ? "\uE711" : DevText.Glyph(d), Mark = d.Bad ? SetPaint.Danger : null, Faint = !d.There || d.Off }); }
            list.Empty = find == "" ? "No devices" : "Nothing with that name"; list.Show(l, true); int gone = all.Count(d => !d.There); count.Text = all.Count + " devices" + (gone > 0 ? ", " + gone + " not there now" : "") + (all.Any(d => d.Bad) ? "" : ". All of them work.");
            if (want != "") { string w = want; DevInfo x = all.Find(d => d.Id == w); want = ""; if (x != null) { open.Add(DevText.Kind(x)); Flat(); list.Pick(w, true); list.Bring(w, true); } }
        }
        void Chose(ToolRow r)
        {
            var d = r == null ? null : r.Tag as DevInfo; split.Show(d != null); if (d == null) return; split.Head(DevText.Glyph(d), d.Name, DevText.Kind(d)); if (!d.There) split.Note("Not plugged in now.", Ui.Dim); else if (d.Problem != 0) split.Note(DevText.Why(d.Problem) + (d.Off ? "" : " (code " + d.Problem + ")"), d.Bad ? SetPaint.Danger : null); else split.Note("It works.", SetPaint.Good);
            bool never = DevText.Never(d); var b = Wraps(); if (d.There && !never) { if (d.Off) b.Children.Add(SetTap.Button("Switch on", () => On(d), 1)); else if (d.CanDisable) b.Children.Add(SetTap.Button("Switch off", () => Off(d), 0)); } if (!never) b.Children.Add(SetTap.Button("Remove", () => Remove(d), 0)); if (d.Problem == 28 || d.Bad) b.Children.Add(SetTap.Button("Look for a driver", () => Tools.Settings("update", null), 0)); foreach (FrameworkElement f in b.Children) f.Margin = new Thickness(0, 0, 8, 8); split.Info.Children.Add(b); if (never) split.Info.Children.Add(SetPaint.Wrap("This PC cannot do without it, so there is nothing to switch here.", 12, Ui.Dim, false).At(0, 0, 0, 10));
            var x = new ToolFacts(104); x.Margin = new Thickness(0, 6, 0, 0); x.Add("Maker", d.Maker); x.Add("Driver from", d.Provider); x.Add("Version", d.Version); if (d.Date != null) x.Add("Date", d.Date.Value.ToString("d")); x.Add("Driver file", d.Inf); x.Add("Service", d.Service); x.Add("Where", d.Place); x.Add("Hardware ID", string.Join("\n", d.Hardware.Take(4))); x.Add("Address", d.Id); split.Info.Children.Add(x);
        }
        void Menu(ToolRow r)
        {
            var d = r == null ? null : r.Tag as DevInfo; POINT p; N.GetCursorPos(out p); if (d == null) { HaloMenu.Show(p.X, p.Y, new List<MenuEntry> { new MenuEntry("\uE72C", "Scan for changes", "F5", Scan) }); return; } bool never = DevText.Never(d);
            HaloMenu.Show(p.X, p.Y, new List<MenuEntry> { d.Off ? new MenuEntry("\uE73E", "Switch on", null, () => On(d)) : new MenuEntry("\uE711", "Switch off", null, () => Off(d)) { Off = never || !d.CanDisable || !d.There }, new MenuEntry("\uE74D", "Remove", "Del", () => Remove(d)) { Off = never, Danger = true }, MenuEntry.Rule, new MenuEntry("\uE8C8", "Copy the name", null, () => Copy(d.Name)), new MenuEntry("\uE8C8", "Copy the hardware ID", null, () => Copy(d.Hardware.FirstOrDefault() ?? d.Id)), MenuEntry.Rule, new MenuEntry("\uE72C", "Scan for changes", "F5", Scan) });
        }
        void Copy(string s) { try { Clipboard.SetText(s); View.Say("Copied.", false); } catch (System.Runtime.InteropServices.COMException) { View.Say("Another program is using the clipboard. Try again.", true); } }
        string May { get { return Tools.Admin ? "" : "\n\nWindows asks for your permission."; } }
        void On(DevInfo d) { View.Work("Switching on\u2026", "device-on", new[] { d.Id }, r => { if (ToolWork.Good(r)) { ToolPast.Note("device", d.Id, d.Name, "off", "on"); if (r == 0) View.Say(d.Name + " is on.", false); } want = d.Id; Read(); }); }
        void Off(DevInfo d)
        {
            if (DevText.Never(d) || !d.CanDisable) return; bool heavy; string risk = DevText.Risk(d, all, false, out heavy); View.Warn("Switch off " + d.Name + "?", risk + "\n\nYou can switch it on again here." + May, "Switch off", heavy, () => { View.Work("Switching off\u2026", "device-off", new[] { d.Id }, r => { if (ToolWork.Good(r)) { ToolPast.Note("device", d.Id, d.Name, "on", "off"); if (r == 0) View.Say(d.Name + " is off.", false, "Switch on again", () => On(d)); } want = d.Id; Read(); }); return null; });
        }
        void Remove(DevInfo d)
        {
            if (DevText.Never(d)) return; bool heavy = false; string risk = d.There ? DevText.Risk(d, all, true, out heavy) : "It is not plugged in now, so you lose nothing you use."; View.Warn("Remove " + d.Name + "?", risk + "\n\nIts settings go. The driver stays on this PC, so Windows normally finds the device again after \u201CScan for changes\u201D or a restart." + May, "Remove", heavy, () => { View.Work("Removing\u2026", "device-remove", new[] { d.Id }, r => { if (r == 0) View.Say(d.Name + " is removed.", false, "Scan for changes", Scan); Read(); }); return null; });
        }
        void Scan() { View.Work("Scanning\u2026", "device-scan", new string[0], r => { if (r == 0) View.Say("Windows has looked for devices again.", false); Read(); }); }
    }
}

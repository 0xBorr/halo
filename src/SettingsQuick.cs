using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Edge = System.Windows.Controls.Dock;

namespace Halo
{
    // "Borr's PC". From the name of the PC; when Windows made that name up, from the name of its owner.
    static class PcTitle
    {
        internal static Func<string> Machine = () => App.Preview ? "NOVA-PC" : Environment.MachineName, Owner = Welcome.Name;
        public static string Now { get { return Say(Machine(), Owner); } }
        internal static string Say(string pc, Func<string> owner)
        {
            string s = (pc ?? "").Trim(); if (s == "" || Regex.IsMatch(s, "^(DESKTOP|LAPTOP|WIN|MININT|WINDOWS)-[A-Z0-9]+$", RegexOptions.IgnoreCase)) s = ""; else s = Regex.Replace(s, "[-_ ]*(PC|COMPUTER|DESKTOP|LAPTOP)$", "", RegexOptions.IgnoreCase).Replace('_', ' ').Trim('-', ' ');
            if (s == "") s = (owner() ?? "").Trim(); if (s == "") return "This PC"; if (s == s.ToUpperInvariant() && s.Length > 3) s = s.ToLowerInvariant(); s = s.Substring(0, 1).ToUpperInvariant() + s.Substring(1); return Regex.IsMatch(s, "['\u2019]s$|s['\u2019]$") ? s + " PC" : s + "\u2019s PC";
        }
    }

    // A round key with a ring that closes when it is on.
    class RingKey : Border
    {
        class Ring : FrameworkElement
        {
            public static readonly DependencyProperty AtProperty = DependencyProperty.Register("At", typeof(double), typeof(Ring), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender)); static readonly Pen dim = Line(Ui.B(40, 255, 255, 255), 1.6); static Pen Line(Brush b, double w) { var p = new Pen(b, w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; p.Freeze(); return p; }
            protected override void OnRender(DrawingContext d)
            {
                double k = Ui.Clamp((double)GetValue(AtProperty), 0, 1); var c = new Point(21, 21); const double r = 19; Color a = Ui.Accent; d.DrawEllipse(Ui.B((byte)(16 + 40 * k), 255, 255, 255), dim, c, r, r); if (k <= 0.001) return; d.DrawEllipse(Ui.B((byte)(56 * k), a.R, a.G, a.B), null, c, r, r); var pen = Line(Ui.B(255, a.R, a.G, a.B), 2.2);
                double f = -52 * Math.PI / 180, t = f + k * 2 * Math.PI; var q = new Point(21 + r * Math.Cos(t), 21 + r * Math.Sin(t)); if (k > 0.995) d.DrawEllipse(null, pen, c, r, r); else { var g = new StreamGeometry(); using (var x = g.Open()) { x.BeginFigure(new Point(21 + r * Math.Cos(f), 21 + r * Math.Sin(f)), false, false); x.ArcTo(q, new Size(r, r), 0, k > 0.5, SweepDirection.Clockwise, true, false); } g.Freeze(); d.DrawGeometry(null, pen, g); }
                d.DrawEllipse(Brushes.White, null, q, 2.4, 2.4);
            }
        }
        readonly Ring ring = new Ring { Width = 42, Height = 42 }; readonly TextBlock sub; readonly Func<bool> on; public Func<string> Words;   // Words: what stands below, when that is more than On or Off
        // go: a click. more: a right-click, which always leads to the settings of this thing.
        public RingKey(string glyph, string name, string hint, Func<bool> state, Action go, Action more)
        {
            on = state; var g = new Grid { Width = 42, Height = 42, HorizontalAlignment = HorizontalAlignment.Center }; g.Children.Add(ring); g.Children.Add(Ui.I(glyph, 16)); var t = Ui.T(name, 12, null, false).At(0, 7, 0, 0); t.HorizontalAlignment = HorizontalAlignment.Center; sub = Ui.T(hint ?? " ", 11, Ui.Dim, false); sub.HorizontalAlignment = HorizontalAlignment.Center; sub.MaxWidth = 92;
            var tap = new SetTap(Ui.Col(g, t, sub), delegate { go(); Draw(true); }, 1, 22) { Padding = new Thickness(4, 9, 4, 8), CornerRadius = new CornerRadius(12) }; System.Windows.Automation.AutomationProperties.SetName(tap, name); tap.ToolTip = SetPaint.Tip("Click: on or off. Right-click: settings"); tap.MouseRightButtonUp += delegate(object s, System.Windows.Input.MouseButtonEventArgs e) { e.Handled = true; if (more != null) more(); }; Child = tap; Draw(false); if (hint != null) Say(hint);
        }
        public void Say(string s) { sub.Text = string.IsNullOrEmpty(s) ? " " : s; }
        public void Draw(bool glide) { bool x = on != null && on(); if (glide) SetMo.To(ring, Ring.AtProperty, x ? 1 : 0, 420, false); else ring.SetValue(Ring.AtProperty, x ? 1.0 : 0.0); if (Words != null) Say(Words()); else if (on != null) Say(x ? "On" : "Off"); }
    }

    // Behind the gear: what people change most. Everything is read when it opens; nothing runs once it is closed.
    static class QuickSettings
    {
        const double W = 356; static Config K { get { return Config.Now; } }
        static FrameworkElement Line(string glyph, string text, FrameworkElement c) { var d = new DockPanel { Height = 42, ToolTip = SetPaint.Tip(text) }; var i = new Border { Width = 20, Margin = new Thickness(0, 0, 4, 0), Child = Ui.I(glyph, 15) }; DockPanel.SetDock(i, Edge.Left); d.Children.Add(i); d.Children.Add(Ui.Col(c)); ((FrameworkElement)d.Children[1]).VerticalAlignment = VerticalAlignment.Center; return d; }
        static Border Tight(UIElement e) { var c = Ui.Card(e); c.Padding = new Thickness(12, 5, 12, 5); return c; }
        static void To(string page, string row) { if (Flyout.Open != null) Flyout.Open.Shut(); SettingsHub.Open(page, row); }
        public static void Toggle(Bar b, int anchorX)
        {
            if (!Flyout.Toggle("gear")) return; SetPaint.Fresh(); Flyout f = null; bool gone = false;
            // keys
            int radio = -2, wifi = -2, linked = 0; string line = "\u2026"; RingKey net = null, blue = null; bool busy = false;   // radios: -2 not known yet, -1 this PC has none, 0 off, 1 on
            Action<RingKey, global::Windows.Devices.Radios.RadioKind, bool, Action<bool>> flip = (key, kind, on, back) => { busy = true; Task.Run(() => { bool ok = false; try { ok = Blue.Switch(kind, on); } catch (Exception e) { Log.Write("quick settings, radio: " + e.Message); } f.Dispatcher.BeginInvoke(new Action(delegate { busy = false; if (!ok) { back(!on); if (!gone) { key.Draw(true); key.Say("Did not work"); } } })); }); };
            net = new RingKey("\uE774", "Network", "\u2026", () => wifi == 1 || line == "Cable" || line == "Wi-Fi", delegate { if (App.Preview || busy) return; if (wifi < 0) { if (wifi == -1) net.Dispatcher.BeginInvoke(new Action(() => net.Say(line == "Cable" ? "Cable, always on" : line))); return; } bool to = wifi != 1; wifi = to ? 1 : 0; if (line != "Cable") line = to ? "Wi-Fi on" : "Wi-Fi off"; flip(net, global::Windows.Devices.Radios.RadioKind.WiFi, to, v => wifi = v ? 1 : 0); }, () => To("network", null)) { Words = () => line == "Cable" && wifi >= 0 ? wifi == 1 ? "Cable, Wi-Fi on" : "Cable, Wi-Fi off" : line };
            blue = new RingKey("\uE702", "Bluetooth", "\u2026", () => radio == 1, delegate { if (App.Preview || busy || radio < 0) return; bool to = radio != 1; radio = to ? 1 : 0; linked = 0; flip(blue, global::Windows.Devices.Radios.RadioKind.Bluetooth, to, v => radio = v ? 1 : 0); }, () => To("bluetooth", null)) { Words = () => radio == -2 ? "\u2026" : radio == -1 ? "Not on this PC" : radio == 0 ? "Off" : linked > 0 ? linked + " connected" : "On" }; var night = new RingKey("\uE708", "Night light", null, () => Night.On, () => { if (!App.Preview) Night.Set(!Night.On); }, () => To("display", "Night light")); var calm = new RingKey("\uE7ED", "Quiet", null, () => K.Quiet, delegate { K.Quiet = !K.Quiet; Config.Save(); if (K.Quiet) Toast.Clear(); Notify.Say(); }, () => To("notify", "Do not disturb"));
            var dark = new RingKey("\uE793", "Dark mode", null, () => !SetPages.Flag("AppsUseLightTheme"), delegate { bool light = !SetPages.Flag("AppsUseLightTheme"); SetPages.SetFlag("AppsUseLightTheme", light); SetPages.SetFlag("SystemUsesLightTheme", light); }, () => To("look", "Light and dark"));
            var tile = new RingKey("\uE7C4", "Tiling", null, () => K.Tiling, delegate { if (App.Preview || App.Tiler == null) return; App.Tiler.SetTiling(!K.Tiling); Config.Save(); }, () => To("tiling", "Tile windows")); var snap = new RingKey("\uE799", "Snap places", null, () => K.Snap, delegate { K.Snap = !K.Snap; Config.Save(); }, () => To("tiling", "Places for windows"));
            var keys = new RingKey("\uE8D6", "Sound effects", null, () => K.Sounds.On || K.Sounds.Mouse, delegate { bool on = !(K.Sounds.On || K.Sounds.Mouse); K.Sounds.On = K.Sounds.Mouse = on; Config.Save(); KeySound.Apply(); }, () => To("sound", "Sound effects"));
            var grid = new UniformGrid { Columns = 4, Margin = new Thickness(-5, 0, -5, 6) }; foreach (var k in new[] { net, blue, night, calm, dark, tile, snap, keys }) grid.Children.Add(k);
            // light and power
            bool mine = false; SetPick pace = null; SetRail lamp; var beam = SetPage.Rail(0, 100, 1, 80, v => Math.Round(v) + "%", v => { mine = true; if (!App.Preview) Bright.Set(v); }, null, out lamp); beam.Height = 38; beam.Children.Insert(0, new Border { Width = 28, Child = Ui.I("\uE706", 15) }); beam.ToolTip = SetPaint.Tip("Brightness of all screens"); System.Windows.Automation.AutomationProperties.SetName(lamp, "Brightness"); FrameworkElement power = null;
            try { Guid now = SetSystem.Now.Pace(); var modes = new[] { SetPages.Saver, Guid.Empty, SetPages.Quick }; power = pace = new SetPick(new[] { "Power saving", "Balanced", "Performance" }, HaloPlans.Current, n => { PaceMode.Choose(modes[n]); if (Parts.On("light")) lamp.Show(PaceMode.Light[n], true); }, 5); } catch (Exception e) { Log.Write("quick settings, power: " + e.Message); }
            var speed = new StackPanel(); speed.Children.Add(beam); if (power != null) speed.Children.Add(Line("\uEC49", "Power mode", power));
            var all2 = new SetTap(Ui.Row(Ui.T("All settings", 12, Ui.Dim, false), SetPaint.Icon("\uE76C", 9, Ui.Dim).At(6, 1, 0, 0)), () => To("", null), 1, 24) { Padding = new Thickness(8, 4, 8, 5), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            var top = new Grid { Margin = new Thickness(4, 0, 0, 8) }; top.Children.Add(Ui.T("Settings", 16, null, true)); top.Children.Add(all2);
            var body = Ui.Col(top, grid, Tight(speed));
            f = new Flyout(b.M, "gear", body, W); Action end = delegate { if (gone) return; gone = true; };
            Action<List<SetNet>> nets = l => { SetNet m = l.FirstOrDefault(x => x.Main); line = m == null ? "Offline" : m.Wifi ? "Wi-Fi" : "Cable"; if (!busy) net.Draw(true); }; Action<List<SetBlue>> blues = l => { linked = l == null ? 0 : l.Count(x => x.On); if (App.Preview) { radio = 1; wifi = 1; } if (!busy) blue.Draw(true); };
            if (App.Preview) { nets(SetData.Nets()); blues(SetData.Blues()); }
            else
            {
                Action paced = delegate { if (!gone && pace != null) pace.Show(HaloPlans.Current); }; PaceMode.Changed += paced; f.Closed += delegate { PaceMode.Changed -= paced; }; Bright.Look().ContinueWith(t => f.Dispatcher.BeginInvoke(new Action(delegate { if (gone || mine || t.IsFaulted || t.Result.Screens == 0) return; lamp.Show(t.Result.Percent, true); if (beam.Visibility != Visibility.Visible) { beam.Visibility = Visibility.Visible; f.Refit(); } beam.Opacity = 1; beam.IsHitTestVisible = true; if (t.Result.Silent > 0) beam.ToolTip = SetPaint.Tip("One screen does not answer"); })));
                f.Closed += delegate { end(); };
                Task.Run(() => { try { int w = -1, q = -1; try { w = Blue.State(global::Windows.Devices.Radios.RadioKind.WiFi); } catch (Exception e) { Log.Write("quick settings, wifi: " + e.Message); } try { q = Blue.State(global::Windows.Devices.Radios.RadioKind.Bluetooth); } catch (Exception e) { Log.Write("quick settings, bluetooth: " + e.Message); } f.Dispatcher.BeginInvoke(new Action(delegate { if (gone || busy) return; wifi = w; radio = q; net.Draw(true); blue.Draw(true); })); var n = SetData.Nets(); f.Dispatcher.BeginInvoke(new Action(delegate { if (!gone) nets(n); })); var l = SetData.Blues(); f.Dispatcher.BeginInvoke(new Action(delegate { if (!gone) blues(l); })); } catch (Exception e) { Log.Write("quick settings: " + e.Message); } });
            }
            f.Drop(anchorX, b.Under, true);
        }
    }

    // The volume of each app in the panel under the speaker. The music app comes first.
    class MixerCard
    {
        public readonly Border View; readonly StackPanel rows = new StackPanel(); readonly TextBlock none = Ui.T("Apps appear here as soon as they make a sound", 12, Ui.Dim, false).At(6, 4, 0, 4); readonly DispatcherTimer beat = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2) }; readonly Dictionary<string, Action<SetVoice>> set = new Dictionary<string, Action<SetVoice>>(); readonly Action fit; string seen; bool busy, off; int touched = Environment.TickCount - 9999; public const double RowH = 38;
        public MixerCard(double most, Action refit)
        {
            fit = refit; SetPaint.Fresh(); View = Ui.Card(Ui.Col(AudioPanel.Head("Apps"), new SetScroll(rows) { MaxHeight = most }, none)); if (App.Preview) { Show(SetMore.Voices()); return; } beat.Tick += delegate { Ask(); };
        }
        public Func<SetVoice, bool> Skip;
        public void Begin() { off = false; Ask(); beat.Start(); } public void End() { off = true; beat.Stop(); }
        void Ask() { if (busy || off) return; busy = true; Task.Run(() => { List<SetVoice> l = null; try { l = SetMore.Voices(); } catch (Exception e) { Log.Write("app volumes: " + e.Message); } View.Dispatcher.BeginInvoke(new Action(delegate { busy = false; if (l != null && !off) Show(l); })); }); }
        void Show(List<SetVoice> l)
        {
            if (Skip != null) l = l.Where(v => !Skip(v)).ToList(); if (unchecked(Environment.TickCount - touched) < 1500) return; string sig = string.Join("|", l.Select(v => v.Key)); if (sig == seen) { foreach (SetVoice v in l) set[v.Key](v); return; } seen = sig; set.Clear(); rows.Children.Clear();
            foreach (SetVoice v in l)
            {
                SetVoice x = v; SetRail rail; var bar = SetPage.Rail(0, 100, 1, Math.Round(x.Percent), n => Math.Round(n) + "%", n => { touched = Environment.TickCount; x.Percent = n; SetSystem.Now.Voice(x.Key, n, x.Muted ? 0 : -1); if (x.Muted) { x.Muted = false; set[x.Key](x); } }, null, out rail); FrameworkElement icon = Ui.I(x.Key == "*" ? "\uE7F3" : "\uE8D6", 15);
                if (x.Key != "*" && x.File != "") { var p = new Image { Width = 20, Height = 20 }; string file = x.File; icon = p; if (!App.Preview) Task.Run(() => { try { var s = N.Icon(file, 48); if (s != null) p.Dispatcher.BeginInvoke(new Action(() => p.Source = s)); } catch (Exception e) { Log.Write("app icon: " + e.Message); } }); }
                var hold = new Grid(); hold.Children.Add(icon); var cross = Ui.I("\uE74F", 13); hold.Children.Add(cross); var key = new SetTap(hold, null, 1, 32) { Width = 32, Height = 30 }; DockPanel.SetDock(key, Edge.Left); var t = Ui.T(x.Name, 12.5, null, false).At(6, 0, 6, 0); t.Width = 92; DockPanel.SetDock(t, Edge.Left); bar.Children.Insert(0, key); bar.Children.Insert(1, t); bar.Height = RowH;
                set[x.Key] = n => { x.Percent = n.Percent; x.Muted = n.Muted; rail.Show(Math.Round(n.Percent), true); rail.Opacity = n.Muted ? 0.4 : 1; icon.Opacity = n.Muted ? 0.25 : 1; cross.Visibility = n.Muted ? Visibility.Visible : Visibility.Collapsed; key.ToolTip = SetPaint.Tip(x.Name + (n.Muted ? ": sound on" : ": mute")); }; key.Go = delegate { touched = Environment.TickCount; x.Muted = !x.Muted; SetSystem.Now.Voice(x.Key, -1, x.Muted ? 1 : 0); set[x.Key](x); }; set[x.Key](x); rows.Children.Add(bar);
            }
            none.Visibility = l.Count == 0 ? Visibility.Visible : Visibility.Collapsed; if (fit != null) fit();
        }
    }
}

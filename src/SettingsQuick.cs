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
            // keys. Which ones, how large and in which order is yours to choose: PanelParts.
            int radio = -2, wifi = -2, linked = 0; string line = "\u2026"; RingKey net = null, blue = null; bool busy = false;   // radios: -2 not known yet, -1 this PC has none, 0 off, 1 on
            Action<RingKey, global::Windows.Devices.Radios.RadioKind, bool, Action<bool>> flip = (key, kind, on, back) => { busy = true; Task.Run(() => { bool ok = false; try { ok = Blue.Switch(kind, on); } catch (Exception e) { Log.Write("quick settings, radio: " + e.Message); } f.Dispatcher.BeginInvoke(new Action(delegate { busy = false; if (!ok) { back(!on); if (!gone) { key.Draw(true); key.Say("Did not work"); } } })); }); };
            Func<bool, RingKey> netKey = tiny => net = new RingKey("\uE774", "Network", "\u2026", () => wifi == 1 || line == "Cable" || line == "Wi-Fi", delegate { if (App.Preview || busy) return; if (wifi < 0) { if (wifi == -1) net.Dispatcher.BeginInvoke(new Action(() => net.Say(line == "Cable" ? "Cable, always on" : line))); return; } bool to = wifi != 1; wifi = to ? 1 : 0; if (line != "Cable") line = to ? "Wi-Fi on" : "Wi-Fi off"; flip(net, global::Windows.Devices.Radios.RadioKind.WiFi, to, v => wifi = v ? 1 : 0); }, () => To("network", null), tiny) { Words = () => line == "Cable" && wifi >= 0 ? wifi == 1 ? "Cable, Wi-Fi on" : "Cable, Wi-Fi off" : line };
            Func<bool, RingKey> blueKey = tiny => blue = new RingKey("\uE702", "Bluetooth", "\u2026", () => radio == 1, delegate { if (App.Preview || busy || radio < 0) return; bool to = radio != 1; radio = to ? 1 : 0; linked = 0; flip(blue, global::Windows.Devices.Radios.RadioKind.Bluetooth, to, v => radio = v ? 1 : 0); }, () => To("bluetooth", null), tiny) { Words = () => radio == -2 ? "\u2026" : radio == -1 ? "Not on this PC" : radio == 0 ? "Off" : linked > 0 ? linked + " connected" : "On" }; Func<bool, RingKey> night = tiny => new RingKey("\uE708", "Night light", null, () => Night.On, () => { if (!App.Preview) Night.Set(!Night.On); }, () => To("display", "Night light"), tiny); Func<bool, RingKey> calm = tiny => new RingKey("\uE7ED", "Quiet", null, () => K.Quiet, delegate { K.Quiet = !K.Quiet; Config.Save(); if (K.Quiet) Toast.Clear(); Notify.Say(); }, () => To("notify", "Do not disturb"), tiny);
            Func<bool, RingKey> dark = tiny => new RingKey("\uE793", "Dark mode", null, () => !SetPages.Flag("AppsUseLightTheme"), delegate { bool light = !SetPages.Flag("AppsUseLightTheme"); SetPages.SetFlag("AppsUseLightTheme", light); SetPages.SetFlag("SystemUsesLightTheme", light); }, () => To("look", "Light and dark"), tiny);
            Func<bool, RingKey> tile = tiny => new RingKey("\uE7C4", "Tiling", null, () => K.Tiling, delegate { if (App.Preview || App.Tiler == null) return; App.Tiler.SetTiling(!K.Tiling); Config.Save(); }, () => To("tiling", "Tile windows"), tiny); Func<bool, RingKey> snap = tiny => new RingKey("\uE799", "Snap", null, () => K.Snap, delegate { K.Snap = !K.Snap; Config.Save(); }, () => To("tiling", "Places for windows"), tiny);
            Func<bool, RingKey> keys = tiny => new RingKey("\uE8D6", "Sounds", null, () => K.Sounds.On || K.Sounds.Mouse, delegate { bool on = !(K.Sounds.On || K.Sounds.Mouse); K.Sounds.On = K.Sounds.Mouse = on; Config.Save(); KeySound.Apply(); }, () => To("sound", "Sound effects"), tiny); Func<bool, RingKey> shot = tiny => new RingKey("\uE722", "Screenshot", null, () => false, delegate { if (App.Preview) return; if (Flyout.Open != null) Flyout.Open.Shut(); Apps.Open("ms-screenclip:", null); }, () => To("apps", null), tiny);
            Func<bool, RingKey> places = tiny => new RingKey("\uE8A7", "Same place", null, () => K.AppSet.Places, delegate { K.AppSet.Places = !K.AppSet.Places; Config.Save(); }, () => To("tiling", "Apps open where you left them"), tiny); Func<bool, RingKey> point = tiny => new RingKey("\uE962", "Find pointer", null, () => PointerRing.On, delegate { PointerRing.On = !PointerRing.On; Config.Save(); }, () => To("access", "Find the pointer with Ctrl"), tiny);
            Func<bool, RingKey> share = tiny => new RingKey("\uE7F4", "Sharing", null, () => K.Calm.Share, delegate { K.Calm.Share = !K.Calm.Share; Config.Save(); }, () => To("power", "Lighter while you share your screen"), tiny); Func<bool, RingKey> shut = tiny => new RingKey("\uE72E", "Lock", tiny ? null : "Now", () => false, delegate { if (App.Preview) return; if (Flyout.Open != null) Flyout.Open.Shut(); N.LockWorkStation(); }, () => To("look", "Lock screen"), tiny);
            var by = new Dictionary<string, Func<bool, RingKey>> { { "net", netKey }, { "blue", blueKey }, { "quiet", calm }, { "dark", dark }, { "night", night }, { "tiling", tile }, { "snap", snap }, { "effects", keys }, { "shot", shot }, { "places", places }, { "ring", point }, { "share", share }, { "lock", shut } }; netKey(false); blueKey(false);
            // light and power
            bool mine = false; int level = -1; SetPick pace = null; SetRail lamp, loud; var beam = QuickTiles.Slim("Brightness", "\uE706", Ui.White, 80, v => { mine = true; if (!App.Preview) Bright.Set(v); }, out lamp); int vol = App.Preview ? 60 : Volume.Get(); var voice = QuickTiles.Slim("Sound", "\uE767", SetPaint.Accent, vol < 0 ? 0 : vol, v => { if (!App.Preview) Volume.Set(v); }, out loud); FrameworkElement power = null;
            try { Guid now = SetSystem.Now.Pace(); var modes = new[] { SetPages.Saver, Guid.Empty, SetPages.Quick }; power = pace = new SetPick(new[] { "Power saving", "Balanced", "Performance" }, HaloPlans.Current, n => { PaceMode.Choose(modes[n]); int glow = Parts.On("light") ? PaceMode.Shown(n, level) : -1; if (glow >= 0) lamp.Show(glow, true); }, 5); } catch (Exception e) { Log.Write("quick settings, power: " + e.Message); }
            if (power != null) power.ToolTip = SetPaint.Tip("Power mode"); RingKey half = null; Func<PanelParts.Bit, int, FrameworkElement> make = (bit, size) => { if (!bit.Wide) { RingKey one = by[bit.Id](size == 1); one.VerticalAlignment = VerticalAlignment.Center; return one; } if (bit.Id == "power" && size == 2) { string[] modes = { "Power saving", "Balanced", "Performance" }; RingKey k = null; k = new RingKey("\uE945", "Power", modes[Math.Max(0, Math.Min(2, HaloPlans.Current))], () => HaloPlans.Current != 1, delegate { if (App.Preview || pace == null) return; int next = (HaloPlans.Current + 1) % 3; PaceMode.Choose(new[] { SetPages.Saver, Guid.Empty, SetPages.Quick }[next]); pace.Show(next); }, () => To("power", null)) { Words = () => modes[Math.Max(0, Math.Min(2, HaloPlans.Current))] }; k.Draw(false); half = k; return QuickTiles.Plate(k); } if (bit.Id == "power") half = null; FrameworkElement e = bit.Id == "bright" ? beam : bit.Id == "sound" ? voice : power ?? new Border(); var lane = e as Lane2; if (lane != null) lane.Shape(size == 2); var old = e.Parent as Border; if (old != null) old.Child = null; return QuickTiles.Plate(e, bit.Id == "power" ? 6 : 4); };
            var host = new PanelHost(PanelParts.Gear, () => K.Panels.Gear, t => K.Panels.Gear = t, make, delegate { if (f != null) f.Refit(); });
            var all2 = new SetTap(Ui.Row(Ui.T("All settings", 12, Ui.Dim, false), SetPaint.Icon("\uE76C", 9, Ui.Dim).At(6, 1, 0, 0)), () => To("", null), 1, 24) { Padding = new Thickness(8, 4, 8, 5), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            var top = new Grid { Margin = new Thickness(4, 0, 0, 8) }; top.Children.Add(Ui.T("Controls", 16, null, true)); all2.HorizontalAlignment = HorizontalAlignment.Left; var ends = host.Pencil(all2); ends.HorizontalAlignment = HorizontalAlignment.Right; top.Children.Add(ends);
            var body = Ui.Col(top, NewTag.Bar(() => To("update", null)), host);
            f = new Flyout(b.M, "gear", body, W); Action end = delegate { if (gone) return; gone = true; };
            Action<List<SetNet>> nets = l => { SetNet m = l.FirstOrDefault(x => x.Main); line = m == null ? "Offline" : m.Wifi ? "Wi-Fi" : "Cable"; if (!busy) net.Draw(true); }; Action<List<SetBlue>> blues = l => { linked = l == null ? 0 : l.Count(x => x.On); if (App.Preview) { radio = 1; wifi = 1; } if (!busy) blue.Draw(true); };
            if (App.Preview) { nets(SetData.Nets()); blues(SetData.Blues()); }
            else
            {
                Action paced = delegate { if (!gone && pace != null) pace.Show(HaloPlans.Current); if (!gone && half != null) half.Draw(true); }; PaceMode.Changed += paced; f.Closed += delegate { PaceMode.Changed -= paced; }; Bright.Look().ContinueWith(t => f.Dispatcher.BeginInvoke(new Action(delegate { if (gone || mine || t.IsFaulted || t.Result.Screens == 0) return; level = t.Result.Percent; lamp.Show(level, true); if (beam.Visibility != Visibility.Visible) { beam.Visibility = Visibility.Visible; f.Refit(); } beam.Opacity = 1; beam.IsHitTestVisible = true; if (t.Result.Silent > 0) beam.ToolTip = SetPaint.Tip("One screen does not answer"); })));
                f.Closed += delegate { end(); };
                Task.Run(() => { try { int w = -1, q = -1; try { w = Blue.State(global::Windows.Devices.Radios.RadioKind.WiFi); } catch (Exception e) { Log.Write("quick settings, wifi: " + e.Message); } try { q = Blue.State(global::Windows.Devices.Radios.RadioKind.Bluetooth); } catch (Exception e) { Log.Write("quick settings, bluetooth: " + e.Message); } f.Dispatcher.BeginInvoke(new Action(delegate { if (gone || busy) return; wifi = w; radio = q; net.Draw(true); blue.Draw(true); })); var n = SetData.Nets(); f.Dispatcher.BeginInvoke(new Action(delegate { if (!gone) nets(n); })); var l = SetData.Blues(); f.Dispatcher.BeginInvoke(new Action(delegate { if (!gone) blues(l); })); } catch (Exception e) { Log.Write("quick settings: " + e.Message); } });
            }
            if (PanelParts.EditNext) host.Edit(true); f.Drop(anchorX, b.Under, true);
        }
    }

    // The volume of each app in the panel under the speaker. The music app comes first.
    class MixerCard
    {
        public readonly Border View; readonly StackPanel rows = new StackPanel(); readonly TextBlock none = Ui.T("Apps appear here as soon as they make a sound", 12, Ui.Dim, false).At(6, 4, 0, 4); readonly DispatcherTimer beat = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2) }; readonly Dictionary<string, Action<SetVoice>> set = new Dictionary<string, Action<SetVoice>>(); readonly Action fit; string seen; bool busy, off; int touched = Environment.TickCount - 9999; public const double RowH = 30; static bool rest;   // rest: also what you rarely change
        public MixerCard(double most, Action refit)
        {
            fit = refit; SetPaint.Fresh(); rows.Margin = new Thickness(0, 0, 10, 0); View = Ui.Card(Ui.Col(new SetScroll(rows) { MaxHeight = most }, none)); if (App.Preview) { Show(SetMore.Voices()); return; } beat.Tick += delegate { Ask(); };
        }
        public Func<SetVoice, bool> Skip;
        public void Begin() { off = false; Ask(); beat.Start(); } public void End() { off = true; beat.Stop(); }
        void Ask() { if (busy || off) return; busy = true; Task.Run(() => { List<SetVoice> l = null; try { l = SetMore.Voices(); } catch (Exception e) { Log.Write("app volumes: " + e.Message); } View.Dispatcher.BeginInvoke(new Action(delegate { busy = false; if (l != null && !off) Show(l); })); }); }
        // Sounds of Windows and of Halo itself: they stand behind one line, so that your own apps fit without scrolling.
        internal static bool Behind(SetVoice v) { string f = v.File ?? ""; return v.Key == "*" || f.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows), StringComparison.OrdinalIgnoreCase) || f.EndsWith("\\HaloOS.exe", StringComparison.OrdinalIgnoreCase); }
        void Show(List<SetVoice> l)
        {
            if (Skip != null) l = l.Where(v => !Skip(v)).ToList(); if (unchecked(Environment.TickCount - touched) < 1500) return; List<SetVoice> back = l.Where(Behind).ToList(); if (back.Count < 2 || back.Count == l.Count) back.Clear(); string sig = rest + string.Join("|", l.Select(v => v.Key)); if (sig == seen) { foreach (SetVoice v in l) if (set.ContainsKey(v.Key)) set[v.Key](v); return; } seen = sig; set.Clear(); rows.Children.Clear();
            foreach (SetVoice v in l.Except(back).Concat(rest ? back : new List<SetVoice>()))
            {
                SetVoice x = v; SetRail rail; var bar = SetPage.Rail(0, 100, 1, Math.Round(x.Percent), n => Math.Round(n) + "%", n => { touched = Environment.TickCount; x.Percent = n; SetSystem.Now.Voice(x.Key, n, x.Muted ? 0 : -1); if (x.Muted) { x.Muted = false; set[x.Key](x); } }, null, out rail); FrameworkElement icon = Ui.I(x.Key == "*" ? "\uE7F3" : "\uE8D6", 15);
                if (x.Key != "*" && x.File != "") { var p = new Image { Width = 20, Height = 20 }; string file = x.File; icon = p; if (!App.Preview) Task.Run(() => { try { var s = N.Icon(file, 48); if (s != null) p.Dispatcher.BeginInvoke(new Action(() => p.Source = s)); } catch (Exception e) { Log.Write("app icon: " + e.Message); } }); }
                var hold = new Grid(); hold.Children.Add(icon); var cross = Ui.I("\uE74F", 13); hold.Children.Add(cross); var key = new SetTap(hold, null, 1, 32) { Width = 30, Height = 28 }; DockPanel.SetDock(key, Edge.Left); var t = Ui.T(x.Name, 12.5, null, false).At(6, 0, 6, 0); t.Width = 92; DockPanel.SetDock(t, Edge.Left); bar.Children.Insert(0, key); bar.Children.Insert(1, t); bar.Height = RowH;
                set[x.Key] = n => { x.Percent = n.Percent; x.Muted = n.Muted; rail.Show(Math.Round(n.Percent), true); rail.Opacity = n.Muted ? 0.4 : 1; icon.Opacity = n.Muted ? 0.25 : 1; cross.Visibility = n.Muted ? Visibility.Visible : Visibility.Collapsed; key.ToolTip = SetPaint.Tip(x.Name + (n.Muted ? ": sound on" : ": mute")); }; key.Go = delegate { touched = Environment.TickCount; x.Muted = !x.Muted; SetSystem.Now.Voice(x.Key, -1, x.Muted ? 1 : 0); set[x.Key](x); }; set[x.Key](x); rows.Children.Add(bar);
            }
            if (back.Count > 0) { List<SetVoice> kept = l; var t = Ui.T(rest ? "Show less" : back.Count + " more: " + string.Join(", ", back.Select(v => v.Name)), 12, Ui.Dim, false); t.TextTrimming = TextTrimming.CharacterEllipsis; rows.Children.Add(new SetTap(t, delegate { rest = !rest; touched = Environment.TickCount - 9999; Show(kept); }, 1, 24) { Padding = new Thickness(8, 5, 8, 6) }); }
            none.Visibility = l.Count == 0 ? Visibility.Visible : Visibility.Collapsed; if (fit != null) fit();
        }
    }
}

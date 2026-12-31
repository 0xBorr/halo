using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Input = System.Windows.Input;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Windows.Devices.Radios;

namespace Halo
{
    static partial class SetPages
    {
        // ---- Display: night light and which screens are used
        static void NightCard(SetPage p)
        {
            p.Section("Night light"); var card = p.Card(); string[] hours = Enumerable.Range(0, 24).Select(h => h.ToString("00") + ":00").ToArray(); Action draw = null; draw = delegate
            {
                p.Lines.RemoveAll(x => x.Parent == card.Child); var l = new List<UIElement> { p.Switch("\uE708", "Night light", Night.Failed ? "A screen does not take the colours, for example while HDR is on" : "Warmer colours, on all screens", () => Night.On, v => Night.Set(v)),
                    p.Slide("\uE790", "Warmth", null, 0.1, 1, 0.05, K.NightWarm, v => Math.Round(v * 100) + "%", v => { K.NightWarm = Math.Round(v, 2); Night.Follow(); }, () => p.View.Save()), p.Switch("\uE823", "By the clock", "On in the evening, off in the morning", () => K.NightAuto, v => { Night.Plan(v); draw(); }) };
                if (K.NightAuto) { l.Add(new SetLine(null, "From", null, Pick(hours, K.NightFrom, i => { K.NightFrom = i; p.View.Save(); Night.Follow(); })) { MinHeight = 46 }); l.Add(new SetLine(null, "Until", null, Pick(hours, K.NightTo, i => { K.NightTo = i; p.View.Save(); Night.Follow(); })) { MinHeight = 46 }); } p.Fill(card, l);
            }; draw();
            SetLine use = null; use = new SetLine("\uE7F4", "Which screens", "One screen, the same picture, or both. Goes back by itself unless you keep it.", SetPaint.Icon("\uE76C", 11, SetPaint.Soft)) { Tap = delegate { if (App.Preview) return; POINT at; N.GetCursorPos(out at); Screens.Menu(at.X, at.Y); } }; p.Card(use);
        }

        // ---- Bluetooth
        static int blueState = -2; static List<SetBlue> blueList;   // from the last time this page was open; -2: not asked yet
        static void BluePage(SetPage p)
        {
            p.Section("Bluetooth"); var top = p.Card(); p.Wait(top, 1); var card = p.Card(); p.Wait(card, 2); var find = p.Card(); find.Visibility = Visibility.Collapsed; Action stop = null; Action load = null; bool busy = false; var seen = new List<BlueSeen>(); p.OnLeave(delegate { if (stop != null) stop(); stop = null; });
            Action quit = delegate { if (stop != null) stop(); stop = null; find.Visibility = Visibility.Collapsed; }; Action draw = null, again = null; var mid = new HashSet<string>();   // mid: being connected or disconnected now
            Action<BlueSeen> pair = b =>
            {
                if (busy) return; busy = true; if (stop != null) stop(); stop = null; draw(); string why = null; Work(p, delegate { why = "It did not work. Put it in pairing mode and try once more."; why = Blue.Pair(b, (pin, answer) => p.Dispatcher.BeginInvoke(new Action(delegate { if (p.Dead) { if (answer != null) answer(false); return; } if (answer == null) Says(p, "Type this code on " + b.Name, pin); else p.View.Ask("Does " + b.Name + " show this code?", SetPaint.Wrap(pin, 24, null, true), "Yes, pair", "No", false, () => answer(true), () => answer(false)); })), answer => p.Dispatcher.BeginInvoke(new Action(delegate { if (p.Dead) { answer(null); return; } var f = new SetField("", "0000", null, null, false) { Width = 200, HorizontalAlignment = HorizontalAlignment.Left }; p.View.Ask("What is the code of " + b.Name + "?", Ui.Col(SetPaint.Wrap("It is in its manual. Often it is 0000 or 1234.", 12.5, Ui.Dim, false), f.At(0, 12, 0, 0)), "Pair", "Cancel", false, () => answer(f.Box.Text.Trim()), () => answer(null)); }))); },
                    delegate { busy = false; if (why == null) { seen.RemoveAll(x => x.Id == b.Id); quit(); load(); } else { draw(); Says(p, b.Name + " is not paired", why); } });
            };
            draw = delegate { var l = new List<UIElement> { new SetLine("\uE721", busy ? "Pairing\u2026" : stop != null ? "Looking for devices\u2026" : "Found nearby", "Put your device in pairing mode", busy ? null : SetTap.Button(stop != null ? "Stop" : "Look again", () => { if (stop != null) quit(); else again(); }, 0)) }; foreach (BlueSeen b in seen.Take(12)) { BlueSeen me = b; l.Add(new SetLine("\uE702", b.Name, null, SetTap.Button("Pair", () => pair(me), 0)) { MinHeight = 46 }); } p.Fill(find, l); };
            Action look = delegate
            {
                if (stop != null || App.Preview) return; seen.Clear(); find.Visibility = Visibility.Visible; draw(); try { stop = Blue.Look(b => p.Dispatcher.BeginInvoke(new Action(delegate { if (p.Dead || seen.Exists(x => x.Id == b.Id)) return; int twin = seen.FindIndex(x => x.Name == b.Name); if (twin >= 0) { if (!seen[twin].Id.StartsWith("BluetoothLE#") || b.Id.StartsWith("BluetoothLE#")) return; seen[twin] = b; } else seen.Add(b); if (!busy) draw(); }))); } catch (Exception e) { Log.Write("bluetooth, looking: " + e.Message); quit(); Says(p, "Bluetooth does not answer", "Turn it off and on again."); } draw();
            }; again = look;
            // What Halo knew last time stands there at once; the first time it is the list Windows has in memory, which costs nothing. The rest comes in from other threads, in whatever order.
            int state = blueState; List<SetBlue> now = blueList; Action head = delegate
            {
                p.Lines.RemoveAll(x => x.Parent == top.Child); if (state < 0) { p.Fill(top, new UIElement[] { new SetLine("\uE702", "Paired devices", "This PC has no Bluetooth, or Windows does not answer", null) }); card.Visibility = Visibility.Collapsed; return; }
                p.Fill(top, new UIElement[] { p.Switch("\uE702", "Bluetooth", state == 1 ? "On" : "Off", () => state == 1, v => { if (!v) quit(); bool ok = false; Work(p, delegate { ok = Blue.Switch(RadioKind.Bluetooth, v); }, delegate { if (ok) blueState = state = v ? 1 : 0; else Says(p, "Bluetooth did not change", "Windows did not allow it."); load(); }); }) }); card.Visibility = Visibility.Visible;
            };
            Action<List<SetBlue>> rows = null; rows = all =>
            {
                p.Lines.RemoveAll(x => x.Parent == card.Child); var l = new List<UIElement>(); int n = 0; if (state != 1 || all == null || all.Count == 0) l.Add(new SetLine("\uE702", state != 1 ? "Turn on Bluetooth to see your devices" : all == null ? "Looking\u2026" : "Nothing paired yet", null, null) { Key = "Paired devices" }); else foreach (SetBlue b in all.Take(20)) { SetBlue me = b; bool now2 = mid.Contains(b.Name); l.Add(new SetLine("\uE702", b.Name, now2 ? b.On ? "Disconnecting\u2026" : "Connecting\u2026" : b.On ? "Connected" : "Paired, not connected", b.Seen == null && !App.Preview ? null : now2 ? (FrameworkElement)null : Ui.Row(SetTap.Button(b.On ? "Disconnect" : "Connect", () => { if (App.Preview || !mid.Add(me.Name)) return; bool to = !me.On; string why = null; rows(now); Work(p, delegate { why = "It did not work. Try once more."; why = BlueLink.Set(me.Seen, to); }, delegate { mid.Remove(me.Name); if (why != null) Says(p, me.Name + (to ? " is not connected" : " is still connected"), why); load(); }); }, b.On ? 0 : 1).At(0, 0, 8, 0), SetTap.Button("Remove", () => p.View.Ask("Remove " + me.Name + "?", SetPaint.Wrap("It no longer connects by itself. You can pair it again later.", 12.5, Ui.Dim, false), "Remove", "Cancel", true, delegate { bool ok = false; Work(p, delegate { ok = me.Seen != null && Blue.Remove(me.Seen); }, delegate { if (ok) { if (now != null) now = now.Where(x => x != me).ToList(); } else Says(p, me.Name + " is still paired", "Windows did not remove it."); load(); }); }, null), 0))) { MinHeight = 46, Key = n++ == 0 ? "Paired devices" : b.Name }); }
                if (state == 1) l.Add(new SetLine("\uE710", "Add a device", "Headphones, controllers, mice and phones", SetPaint.Icon("\uE76C", 11, SetPaint.Soft)) { MinHeight = 44, Tap = look }); p.Fill(card, l);
            };
            Action follow = null; int round = 0; p.OnLeave(delegate { if (follow != null) follow(); follow = null; });
            load = delegate
            {
                if (App.Preview) { p.Load(() => { try { return Blue.State(RadioKind.Bluetooth); } catch (Exception) { return -1; } }, s => { state = s; head(); if (s >= 0) p.Load(SetData.Blues, rows); }); return; }
                int me = ++round; bool sure = false, better = false; if (state != -2) { head(); rows(now); } else p.Load(() => { try { return SetBlue.Read(); } catch (Exception) { return null; } }, l => { if (me != round || l == null || sure && state != 1) return; if (!sure) { state = 1; head(); } if (!better) rows(now = l); });
                p.Load(() => { try { return Blue.State(RadioKind.Bluetooth); } catch (TimeoutException) { return -2; } catch (Exception e) { Log.Write("bluetooth: " + e.Message); return -1; } }, s => { if (me != round) return; if (s == -2) { if (state != -2) return; s = -1; } sure = true; bool same = state == s; blueState = state = s; if (same) return; head(); if (s >= 0) rows(now); });
                Action<List<BlueSeen>, bool> show = (l, all) => p.Dispatcher.BeginInvoke(new Action(delegate { if (p.Dead || me != round || !all && !better && now != null && l.Count < now.Count) return; better = true; now = l.Select(x => new SetBlue { Name = x.Name, On = x.On, Seen = x }).ToList(); if (all || blueList != null) blueList = now; if (state == 1) rows(now); }));   // a short list does not push a longer one away while Windows is still naming them
                Task.Run(() => { Action end = null; try { end = Blue.Follow(show); } catch (Exception e) { Log.Write("bluetooth list: " + e.Message); } p.Dispatcher.BeginInvoke(new Action(delegate { if (follow != null) follow(); follow = null; if (p.Dead || me != round) { if (end != null) end(); } else follow = end; })); });
            }; load();
        }

        // ---- Network: Wi-Fi and sharing
        static void WifiCard(SetPage p, PrivacyGate gate)
        {
            var card = p.Card(); p.Wait(card, 2); bool busy = false; Action load = null; Action<WifiNet> join = null; var share = p.Card(); p.Wait(share, 1);
            join = n =>
            {
                if (busy) return; if (n.Saved) { busy = true; Work(p, delegate { Wifi.Connect(n); Thread.Sleep(3500); }, delegate { busy = false; load(); }); return; } if (WifiJoin.Lock(n) == null) { SetView.Launch("ms-settings:network-wifi"); return; }
                PasswordBox box = null; FrameworkElement more; if (n.Locked) { box = new PasswordBox { FontSize = 14, Foreground = Ui.White, CaretBrush = Ui.White, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(4, 6, 4, 7), MaxLength = 64 }; more = Ui.Col(SetPaint.Wrap("The password goes to Windows. Halo does not keep it.", 12.5, Ui.Dim, false), new Border { Child = box, Background = SetPaint.Well, CornerRadius = new CornerRadius(7), Margin = new Thickness(0, 12, 0, 0) }); } else more = SetPaint.Wrap("This network has no password. Others nearby may be able to see what you do on it.", 12.5, Ui.Dim, false);
                p.View.Ask("Connect to " + n.Name, more, "Connect", "Cancel", false, delegate { string key = box == null ? "" : box.Password, why = null; if (box != null) box.Clear(); busy = true; Work(p, delegate { why = "It did not work."; why = WifiJoin.Join(n, key); key = null; }, delegate { busy = false; if (why != null) Says(p, "Not connected to " + n.Name, why); load(); }); }, null);
                if (box != null) { box.KeyDown += delegate(object s, Input.KeyEventArgs e) { if (e.Key == Input.Key.Enter) { e.Handled = true; p.View.Yes(); } }; box.Dispatcher.BeginInvoke(new Action(delegate { box.Focus(); }), DispatcherPriority.Input); }
            };
            load = delegate
            {
                p.Load(() => { if (App.Preview) return new WifiList { State = WifiList.Is.NoCard }; try { return Wifi.Read(true); } catch (DllNotFoundException) { return new WifiList { State = WifiList.Is.NoCard }; } }, l =>
                {
                    p.Lines.RemoveAll(x => x.Parent == card.Child); bool none = l.State == WifiList.Is.NoCard, off = l.State == WifiList.Is.Off; var o = new List<UIElement>(); if (none) o.Add(new SetLine("\uE701", "Wi-Fi", "Not found on this PC", null)); else o.Add(p.Switch("\uE701", "Wi-Fi", off ? "Off" : l.State == WifiList.Is.NotAllowed ? "Windows hides nearby networks while location is off" : "On", () => !off, v => { bool ok = false; Work(p, delegate { ok = Blue.Switch(RadioKind.WiFi, v); Thread.Sleep(v ? 2500 : 600); }, delegate { if (!ok) Says(p, "Wi-Fi did not change", "Windows did not allow it."); load(); }); }));
                    foreach (WifiNet n in l.All.Take(12)) { WifiNet me = n; o.Add(new SetLine(null, n.Name, n.On ? "Connected" : n.Saved ? "Saved" : n.Locked ? "Needs a password" : "Open", n.On ? null : SetTap.Button("Connect", () => join(me), 0)) { MinHeight = 46 }); } p.Fill(card, o); string want = WifiJoin.Want; WifiJoin.Want = null; WifiNet w = want == null ? null : l.All.Find(x => x.Name == want); if (w != null) join(w);
                });
            }; load();
            Action spot = null; spot = delegate
            {
                p.Load(Hotspot.Read, h => { p.Lines.RemoveAll(x => x.Parent == share.Child); if (!h.Can) { p.Fill(share, new UIElement[] { new SetLine("\uE88A", "Mobile hotspot", h.Why, null) }); return; } var o = new List<UIElement> { p.Switch("\uE88A", "Mobile hotspot", h.On ? h.Guests == 1 ? "1 device uses it" : h.Guests + " devices use it" : "Share this connection with your phone or laptop", () => h.On, v => { string why = null; Work(p, delegate { why = "It did not work."; why = Hotspot.Set(v); }, delegate { if (why != null) Says(p, "The hotspot did not change", why); spot(); }); }), Value("Hotspot name", h.Name, null), Secret(gate, "Hotspot password", h.Key, null) }; p.Fill(share, o.Where(x => x != null)); });
            }; spot();
        }

        // ---- Windows updates, without leaving Halo
        static bool installing;
        static void UpdateRun(SetPage p, SetLine line, Action done)
        {
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) }; int quiet = 0; p.OnLeave(t.Stop);
            t.Tick += delegate { string[] s = Own.Heard(); if (s == null) { if (++quiet > 60) { t.Stop(); installing = false; line.Say("It did not start"); } return; } line.Title.Text = s[0] == "busy" ? "Updating, " + s[1] + "%" : s[0] == "restart" ? "Restart to finish updating" : s[0] == "failed" ? "Updating did not work" : "Updated"; line.Say(s[2]); if (s[0] != "busy") { t.Stop(); installing = false; done(); } }; t.Start();
        }
        static void UpdateStart(SetPage p, SetLine line, Action done)
        {
            if (App.Preview || installing) return; p.View.Ask("Install the updates now?", SetPaint.Wrap("You can keep using the PC. Some updates need a restart afterwards; Halo never restarts by itself.", 12.5, Ui.Dim, false), "Install", "Not now", false, delegate
            {
                installing = true; try { File.Delete(Own.Report); Process x = Own.Start("updates", null); if (x != null) x.Dispose(); UpdateRun(p, line, done); } catch (Exception e) { installing = false; Log.Write("updates: " + e.Message); line.Say("Windows did not let it start"); }
            }, null);
        }

        // ---- the name of the PC, the time zone and the clock
        static SetLine NameLine(SetPage p)
        {
            SetLine l = null; l = new SetLine("\uE8AC", "Rename this PC", "Counts after a restart", SetTap.Button("Rename", delegate { var f = new SetField("", "New name", null, null, false) { Width = 260, HorizontalAlignment = HorizontalAlignment.Left }; p.View.Ask("Rename this PC", Ui.Col(SetPaint.Wrap("Letters, numbers and dashes, 15 at most.", 12.5, Ui.Dim, false), f.At(0, 12, 0, 0)), "Rename", "Cancel", false, delegate { string s = f.Box.Text.Trim(); if (!Own.GoodName(s)) { Says(p, "That name cannot be used", "Use letters, numbers and dashes, 15 at most, and not only numbers."); return; } bool ok = false; Work(p, delegate { ok = Own.Run("rename", s, 30000); }, delegate { l.Say(ok ? "It is called " + s + " after a restart" : "Windows did not change the name"); }); }, null); }, 0)); return l;
        }
        static UIElement[] ZoneLines(SetPage p, string shown)
        {
            var all = App.Preview ? new List<TimeZoneInfo> { TimeZoneInfo.Utc } : TimeZoneInfo.GetSystemTimeZones().ToList(); if (!App.Preview) TimeZoneInfo.ClearCachedData(); int now = App.Preview ? 0 : all.FindIndex(z => z.Id == TimeZoneInfo.Local.Id); SetLine set = null, clock = null;
            set = new SetLine("\uE81E", "Time zone", shown == "" ? null : shown, Pick(all.Select(z => z.DisplayName).ToArray(), now, i => { bool ok = false; string id = all[i].Id; Work(p, delegate { using (var x = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "tzutil.exe"), "/s \"" + id + "\"") { UseShellExecute = false, CreateNoWindow = true })) ok = x.WaitForExit(10000) && x.ExitCode == 0; }, delegate { TimeZoneInfo.ClearCachedData(); set.Say(ok ? all[i].DisplayName : "Windows did not change it"); }); }));
            clock = new SetLine("\uE823", "Set the clock right", "Asks the time server", SetTap.Button("Now", delegate { if (App.Preview) return; bool ok = false; clock.Say("Asking\u2026"); Work(p, delegate { ok = Own.Run("clock", null, 60000); }, delegate { clock.Say(ok ? "The clock is right" : "The time server did not answer"); }); }, 0)); return new UIElement[] { set, clock };
        }
    }
}

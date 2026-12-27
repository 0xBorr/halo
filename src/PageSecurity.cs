using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Halo
{
    static partial class SetPages
    {
        static SetLine Mark(string glyph, string title, string sub, int good, string yes, string no) { return Fact(glyph, title, sub, good > 0 ? yes : good == 0 ? no : "Windows did not say", good > 0 ? SetPaint.Good : good == 0 ? SetPaint.Danger : Ui.Dim); }
        static SetLine Outside(string glyph, string title, string sub, string target) { return new SetLine(glyph, title, sub, SetPaint.Icon("\uE8A7", 11, SetPaint.Soft)) { MinHeight = 44, Tap = () => SetView.Launch(target) }; }
        static string Ago(DateTime? d) { return d == null ? "Never" : Day(d); }

        public static void SecurityPage(SetPage p)
        {
            p.Section("Viruses"); var top = p.Card(); p.Wait(top, 2); var scan = p.Card(); Action rescan = ScanRows(p, scan); var lists = p.Card(); p.Wait(lists, 1); var past = p.Card(); p.Wait(past, 1);
            Action<ShieldNow> show = null; bool updating = false; show = s =>
            {
                var rows = new List<UIElement>(); var others = s.Others; bool other = others.Any(g => g.On);
                foreach (Guard g in others) { Guard me = g; rows.Add(new SetLine("\uEA18", g.Name, g.On ? g.Fresh ? "Watches this PC, and is up to date" : "Watches this PC, but its virus lists are old" : g.Expired ? "Its subscription has ended, so it no longer protects you" : g.Snoozed ? "Paused for a moment" : "Installed, but not watching", File.Exists(Environment.ExpandEnvironmentVariables(g.File)) && g.File.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? (FrameworkElement)SetTap.Button("Open", () => { if (!App.Preview) try { Sys.Run(Environment.ExpandEnvironmentVariables(me.File), null); } catch (Exception e) { Log.Write("virus scanner: " + e.Message); } }, 0) : null)); }
                if (s.Defends) rows.Add(Fact("\uE73E", "Microsoft Defender", "Looks at every file when it is opened", "On", SetPaint.Good));
                else if (other) rows.Add(Fact("\uE946", "Microsoft Defender", s.Mode.StartsWith("Passive", StringComparison.OrdinalIgnoreCase) ? "Steps aside for the other scanner, and can still scan when you ask" : "Steps aside for the other scanner, as it should", "Resting", Ui.Dim));
                else rows.Add(Fact("\uE7BA", "Microsoft Defender", s.Known ? "Nothing watches this PC now. Turn real-time protection on in Windows Security" : "Windows did not say how it is", s.Known ? "Off" : "Unknown", s.Known ? SetPaint.Danger : Ui.Dim));
                if (s.Known && s.Tamper != null) rows.Add(Mark("\uE72E", "Tamper protection", "Keeps other programs from switching Defender off", s.Tamper == true ? 1 : 0, "On", "Off")); rows[0] = Keyed(rows[0], "Virus protection");
                rows.Add(Outside("\uE713", "Switching protection on or off", "Only in Windows Security itself. A switch in Halo could be pressed by accident, or by a program", "windowsdefender://threat")); Put(p, top, rows);
                SetLine u = null; u = new SetLine("\uE895", "Virus lists", !s.Known ? "Defender is not in use here" : "Version " + s.List + ", " + (s.Age <= 0 ? "from today" : s.Age == 1 ? "from yesterday" : s.Age + " days old") + (s.Age > 3 && s.Defends ? ". That is old" : ""), s.Known ? SetTap.Button("Update", () => { if (updating || App.Preview) return; updating = true; u.Say("Asking Microsoft for new lists\u2026"); int r = -1; Work(p, () => r = Shield.Run("-SignatureUpdate", 300000), () => { updating = false; if (r != 0) { u.Say("That did not work now. Windows Update brings them too"); return; } p.Load(Shield.Virus, show); }); }, 0) : null); Put(p, lists, new UIElement[] { u });
                rescan();
            };
            if (Shield.Last != null) show(Shield.Last); Get(p, top, "Virus protection", Shield.Virus, show); PastRows(p, past, null);

            p.Section("Firewall"); var wall = p.Card(); p.Wait(wall, 3); Get(p, wall, "Firewall", Shield.Wall, w =>
            {
                var rows = new List<UIElement>(); foreach (Guard g in w.Others.Where(x => x.On)) rows.Add(Fact("\uE83D", g.Name, "This firewall is in charge", "On", SetPaint.Good)); bool other = rows.Count > 0; string[] names = { "At work", "Private networks", "Public networks" }, subs = { "Networks that a company manages", "At home, with devices you trust", "Caf\u00e9s, stations and hotels" };
                foreach (int i in new[] { 1, 2, 0 }) { bool here = (w.Now & 1 << i) != 0; if (i == 0 && !here && w.On[0]) continue; rows.Add(Fact("\uE83D", names[i], subs[i] + (here ? ". You are on one now" : ""), !w.Known ? "Unknown" : w.On[i] ? "On" : other ? "Left to the other one" : "Off", !w.Known || !w.On[i] && other ? Ui.Dim : w.On[i] ? SetPaint.Good : SetPaint.Danger)); }
                rows[0] = Keyed(rows[0], "Firewall"); rows.Add(Outside("\uE713", "Change the firewall", "Windows Security does this, and asks for permission", "windowsdefender://network")); Put(p, wall, rows);
            });
            var list = p.Card(); p.Wait(list, 3); Get(p, list, "Apps that may be reached", Shield.Allowed, l => Many(p, list, new SetLine("\uE71D", "Apps that may be reached", l.Count + " may take calls from the network. Your own apps can always go out", null) { Tag = "\uE71D" }, "Find an app", l.Select(a => Item(a.Name, () => new SetLine(a.File != "" && File.Exists(a.File) ? (object)Pic(p, a.File) : "\uECAA", a.Name, Shield.Nets(a.Nets), null) { MinHeight = 44, ToolTip = a.File == "" ? null : SetPaint.Tip(a.File) })).ToList(), 5, "No app may be reached from outside"));

            p.Section("Account"); var acc = p.Card(); p.Wait(acc, 3); Get(p, acc, "Account protection", () => { var h = SignInWays.Read(); return new object[] { h, SetMore.Shield() }; }, o =>
            {
                var h = (SignInNow)o[0]; int[] s = (int[])o[1]; int uac = s.Length > 2 ? s[2] : -1; Put(p, acc, new UIElement[] { Keyed(Fact("\uE77B", "Your account", h.Online ? "A Microsoft account" : "Only on this PC", h.Admin ? "Administrator" : "Standard user", null), "Account protection"), Mark("\uE8D7", "Windows Hello", "A PIN, face or finger that only works on this PC", h.Pin, "Set up", "Not set up"), Mark("\uE7EF", "Permission questions", "Programs must ask before they change the PC", uac < 0 ? -1 : uac == 0 ? 1 : 0, "On", "Off"), p.Link("Sign-in options", "PIN, password, face, finger and key", "signinoptions", "\uE8D7") });
            });

            p.Section("Apps and browser"); var apps = p.Card(); p.Wait(apps, 3); Get(p, apps, "Downloads and unknown apps", ReadSmart, x => Put(p, apps, new UIElement[] {
                Mark("\uE8B0", "Downloads and unknown apps", "SmartScreen warns before a strange program starts", x[0], "On", "Off"), Mark("\uE774", "Microsoft Edge", "SmartScreen for websites. Other browsers have their own", x[1], "On", "Off"), Mark("\uE719", "Store apps", "SmartScreen for what they open", x[2], "On", "Off"),
                Fact("\uE9F5", "Smart App Control", "Lets only apps through that Microsoft or their maker vouches for. Once off, only a fresh Windows can turn it on again", x[3] == 1 ? "On" : x[3] == 2 ? "Trying it out" : x[3] == 0 ? "Off" : "Not on this Windows", x[3] == 1 ? SetPaint.Good : Ui.Dim), Outside("\uE713", "Change these", "In Windows Security", "windowsdefender://appbrowser") }));

            p.Section("This device"); var dev = p.Card(); p.Wait(dev, 4); Get(p, dev, "Secure Boot", Shield.Device, d => Put(p, dev, new UIElement[] {
                Mark("\uE7E8", "Secure Boot", "Nothing strange can start before Windows does", d.Secure, "On", "Off"), Fact("\uE950", "Security chip (TPM)", "Keeps keys and your PIN safe", d.Tpm == 20 ? "Version 2.0" : d.Tpm == 12 ? "Version 1.2" : d.Tpm == 0 ? "None, or off in the BIOS" : "Windows did not say", d.Tpm == 20 ? SetPaint.Good : Ui.Dim),
                Mark("\uE9F5", "Core isolation", d.Memory == 0 && d.MemoryWish == 1 ? "Memory integrity is switched on, but does not run. A restart or a newer driver may help" : "Memory integrity keeps bad drivers out of the heart of Windows", d.Memory >= 0 ? d.Memory : d.MemoryWish, "On", "Off"),
                d.Lsa < 0 ? null : Mark("\uE8D7", "Protection of passwords in memory", "Local Security Authority", d.Lsa, "On", "Off"), Fact("\uE72E", "Encryption of the Windows drive", "Without your key nobody can read it in another PC", d.Locked == 1 ? "On" : d.Locked == 0 ? "Off" : "Windows did not say", d.Locked == 1 ? SetPaint.Good : Ui.Dim), Outside("\uE713", "Change these", "In Windows Security. Some need a restart", "windowsdefender://devicesecurity") }));

            p.Section("Health"); var well = p.Card(); p.Wait(well, 3); Get(p, well, "Storage space", () => new object[] { SetData.Pc(), Batteries.Read(), QuickTools.RestartPending() }, o =>
            {
                var pc = (SetPc)o[0]; var bat = (List<BatteryNow>)o[1]; string sys = App.Preview ? "C:" : Path.GetPathRoot(Environment.SystemDirectory).TrimEnd('\\'); SetDrive c = pc.Drives.Find(x => x.Letter.Equals(sys, StringComparison.OrdinalIgnoreCase)); int free = c == null || c.Total <= 0 ? -1 : (int)(100.0 * c.Free / c.Total); int worst = bat.Count == 0 ? -1 : bat.Min(b => b.Health);
                Put(p, well, new UIElement[] { Mark("\uEDA2", "Storage space", free < 0 ? "Of the Windows drive" : free + "% of the Windows drive is free", free < 0 ? -1 : free >= 8 ? 1 : 0, "Enough", "Almost full"), bat.Count == 0 ? null : Fact("\uE83F", "Battery", worst < 0 ? "Windows does not know how worn it is" : "Can hold " + worst + "% of what it could when new", worst < 0 ? "Unknown" : worst >= 60 ? "Good" : "Worn", worst >= 60 ? SetPaint.Good : worst < 0 ? Ui.Dim : SetPaint.Danger), Mark("\uE72C", "Restart", (bool)o[2] ? "Windows waits for a restart to finish updating" : "Nothing waits for one", (bool)o[2] ? 0 : 1, "Not needed", "Needed"), p.Link("Drives", "How healthy each SSD and hard disk is", "storagesense", "\uEDA2"), p.Link("Updates", null, "windowsupdate", "\uE895") });
            });
            p.Section("Exclusions"); SkipRows(p);
        }
        static UIElement Keyed(UIElement e, string key) { var l = e as SetLine; if (l != null) l.Key = key; return e; }

        // SmartScreen: for programs, Edge, Store apps, and Smart App Control. -1 unknown. A missing value means Windows' own choice, which is on.
        static int[] ReadSmart()
        {
            string shell = Sys.Get("HKLM\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Explorer", "SmartScreenEnabled") as string; int rule = Num("HKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\System", "EnableSmartScreen", -1); object edge = Sys.Get("HKCU\\Software\\Microsoft\\Edge\\SmartScreenEnabled", "");
            return new[] { rule >= 0 ? Math.Min(1, rule) : string.Equals(shell, "Off", StringComparison.OrdinalIgnoreCase) ? 0 : 1, edge is int ? Math.Min(1, (int)edge) : 1, Num("HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\AppHost", "EnableWebContentEvaluation", 1) != 0 ? 1 : 0, Num("HKLM\\SYSTEM\\CurrentControlSet\\Control\\CI\\Policy", "VerifiedAndReputablePolicyState", -1) };
        }

        static Action ScanRows(SetPage p, Border card)
        {
            var bar = new PageBar(0, false); var t = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) }; SetLine run = null; Action beat = null, draw = null; bool? was = null;
            beat = delegate { if (run == null) return; int n = ShieldScan.Percent(ShieldScan.Seconds, ShieldScan.Usual); run.Say(n < 0 ? "Busy for " + ShieldScan.Long(ShieldScan.Seconds) + ". You can keep working, and close this" : "About " + n + "%, judging by the last one. You can keep working, and close this"); bar.Show(n < 0 ? 0 : n / 100.0, false); };
            Func<int, double, Action> go = (kind, usual) => () => { if (kind != 3) { ShieldScan.Start(kind, null, usual); return; } string d = FolderAsk.Pick(p, "Which folder should be checked?"); if (d != null) ShieldScan.Start(3, d, -1); };
            draw = delegate
            {
                if (p.Dead || was == ShieldScan.Busy && was == true) return; was = ShieldScan.Busy; run = null; ShieldNow s = Shield.Last ?? new ShieldNow();
                if (ShieldScan.Busy) { run = new SetLine("\uE721", ShieldScan.Name, "", SetTap.Button("Stop", () => { run.Say("Stopping\u2026"); ShieldScan.Stop(); }, 0)) { Key = "Quick scan" }; Put(p, card, new UIElement[] { run, ShieldScan.Kind == 1 && ShieldScan.Usual > 5 || ShieldScan.Kind == 2 && ShieldScan.Usual > 5 ? new Border { Child = bar, Padding = new Thickness(52, 0, 16, 14), Tag = "joined" } : null }); beat(); t.Start(); return; }
                t.Stop(); Put(p, card, new UIElement[] { ShieldScan.Said == "" ? null : new SetLine("\uE946", ShieldScan.Name, ShieldScan.Said, null), new SetLine("\uE721", "Quick scan", "Where viruses usually hide. Last one: " + Ago(s.Quick) + (s.QuickTook >= 5 ? ", took " + ShieldScan.Long(s.QuickTook) : ""), SetTap.Button("Scan now", go(1, s.QuickTook), 1)), new SetLine("\uEDA2", "Full scan", "Every file, which can take hours. Last one: " + Ago(s.Full), SetTap.Button("Scan", go(2, s.FullTook), 0)), new SetLine("\uE8B7", "One folder", "Something you downloaded, or a stick", SetTap.Button("Choose", go(3, -1), 0)) });
            };
            Action change = () => p.Dispatcher.BeginInvoke(new Action(delegate { draw(); if (!ShieldScan.Busy) p.Load(Shield.Virus, x => { was = null; draw(); }); })); t.Tick += delegate { beat(); }; ShieldScan.Changed += change; p.OnLeave(delegate { ShieldScan.Changed -= change; t.Stop(); }); draw(); return () => { if (!ShieldScan.Busy) { was = null; draw(); } };
        }

        static void PastRows(SetPage p, Border card, List<ThreatPast> ready)
        {
            Action<List<ThreatPast>, bool> show = (l, more) => { Many(p, card, new SetLine("\uE81C", "Protection history", l.Count == 0 ? "Defender has found nothing, as far as Windows shows you" : l.Count == 1 ? "1 thing was found" : l.Count + " things were found", !more ? null : SetTap.Button("Show all", () => More(p, () => { }), 0)) { Tag = "\uE81C", Key = "Protection history" }, null, l.Select(x => Item(x.Name, () => new SetLine(x.Solved ? "\uE73E" : "\uE7BA", x.Name, (x.Where == "" ? "" : x.Where + ", ") + Ago(x.When), Ui.T(x.Solved ? "Dealt with" : "Look at this", 12.5, x.Solved ? Ui.Dim : SetPaint.Danger, false)) { MinHeight = 46 })).ToList(), 3, "Nothing here"); };
            if (ready != null) { show(ready, false); return; }
            p.Load(() => { try { return Shield.Past(); } catch (Exception e) { if (!Wmi.Refused(e)) Log.Write("protection history: " + e.Message); return null; } }, l => { if (l == null) Put(p, card, new UIElement[] { new SetLine("\uE81C", "Protection history", "Windows shows this only to an administrator", SetTap.Button("Show", () => More(p, () => { }), 0)) }); else show(l, l.Count > 0); }); morePast[p] = l => show(l, false); p.OnLeave(() => { morePast.Remove(p); moreSkip.Remove(p); });
        }
        static readonly Dictionary<SetPage, Action<List<ThreatPast>>> morePast = new Dictionary<SetPage, Action<List<ThreatPast>>>(); static readonly Dictionary<SetPage, Action<Dictionary<string, object>, string>> moreSkip = new Dictionary<SetPage, Action<Dictionary<string, object>, string>>();
        // One question from Windows fills both the history and the list of exclusions.
        static void More(SetPage p, Action done) { AdminReply r = null; Work(p, () => r = PageAdmin.Ask("security-more", null, 60000), () => { done(); Took(p, r); }); }
        static void Took(SetPage p, AdminReply r)
        {
            if (r == null || !r.Ok) { if (r != null && !r.Cancelled) Says(p, "That did not work", r.Say); return; } Action<Dictionary<string, object>, string> skip; if (moreSkip.TryGetValue(p, out skip)) skip(r.Data, null);
            Action<List<ThreatPast>> past; if (morePast.TryGetValue(p, out past)) past(r.Rows("past").Select(x => { DateTime d; return new ThreatPast { Name = PageAdmin.Text(x, "name"), Where = PageAdmin.Text(x, "where"), Solved = PageAdmin.Yes(x, "solved"), When = DateTime.TryParse(PageAdmin.Text(x, "when"), global::System.Globalization.CultureInfo.InvariantCulture, global::System.Globalization.DateTimeStyles.RoundtripKind, out d) ? d : (DateTime?)null }; }).ToList());
        }

        // ---- what Defender skips. Windows shows the list only to an administrator, so it stays closed until you ask.
        static void SkipRows(SetPage p)
        {
            p.Card(new SetLine("\uE7BA", "What Defender does not check", "A virus in one of these places is never found. Add only what you are sure of, and as little as you can", null) { Key = "Exclusions" }); var card = p.Card(); bool busy = false; Action<string, string, bool> change = null;
            change = (kind, what, add) => { if (busy) return; busy = true; AdminReply r = null; Work(p, () => r = PageAdmin.Ask("security-skip", new Dictionary<string, object> { { "kind", kind }, { "what", what }, { "add", add } }, 90000), () => { busy = false; Took(p, r); }); };
            Action<string, string> sure = (kind, what) => { string no = Shield.TooWide(kind, what); if (no != null) { Says(p, "Halo does not skip this", no); return; } p.View.Ask("Never check this again?", SetPaint.Wrap((kind == "extension" ? "Files ending in ." + what.TrimStart('.') : what) + (kind == "process" ? "\n\nDefender no longer looks at the files this program opens." : "") + "\n\nIf a virus gets in there, Defender will not see it and will not warn you. Were you asked to do this by a website, a download or a stranger? Then do not.", 12.5, Ui.Dim, false), "Skip it", "Cancel", true, () => change(kind, what, true), null); };
            var plus = Ui.Row(SetTap.Button("Folder", () => { string d = FolderAsk.Pick(p, "Which folder should Defender skip?"); if (d != null) sure("path", d); }, 0), SetTap.Button("File", () => { string f = File1(p, "Which file should Defender skip?", "All files|*.*"); if (f != null) sure("path", f); }, 0).At(6, 0, 0, 0), SetTap.Button("Program", () => { string f = File1(p, "Which program should Defender skip?", "Programs|*.exe"); if (f != null) sure("process", f); }, 0).At(6, 0, 0, 0), SetTap.Button("Kind of file", () => { var f = new SetField("", "log", null, null, false) { Width = 160, HorizontalAlignment = HorizontalAlignment.Left }; p.View.Ask("Which kind of file?", Ui.Col(SetPaint.Wrap("The letters after the dot.", 12.5, Ui.Dim, false), f.At(0, 12, 0, 0)), "Next", "Cancel", false, () => sure("extension", f.Box.Text.Trim()), null); }, 0).At(6, 0, 0, 0));
            Action<Dictionary<string, object>, string> show = (d, x) =>
            {
                var rows = new List<UIElement> { new SetLine("\uE710", "Add an exclusion", "Windows asks for permission", plus) }; string[] kinds = { "path", "process", "extension" }, say = { "Folder or file", "Program", "Kind of file" };
                if (d == null) rows.Add(new SetLine("\uE71D", "The list", "Windows shows it only to an administrator", SetTap.Button("Show", () => More(p, () => { }), 0)));
                else { for (int i = 0; i < 3; i++) foreach (string s in PageAdmin.Texts(d, kinds[i])) { string kind = kinds[i], what = s; rows.Add(new SetLine("\uE71D", kind == "extension" ? "." + what.TrimStart('.') : what, say[i], SetTap.Button("Check again", () => change(kind, what, false), 0)) { MinHeight = 46 }); } if (rows.Count == 1) rows.Add(new SetLine("\uE73E", "Defender checks everything", "There are no exclusions", null)); }
                Put(p, card, rows);
            }; moreSkip[p] = show; show(null, null);
        }
        static string File1(SetPage p, string title, string kinds) { if (App.Preview) return null; var d = new OpenFileDialog { Title = title, Filter = kinds, DereferenceLinks = true }; return d.ShowDialog(Window.GetWindow(p)) == true ? d.FileName : null; }
    }
}

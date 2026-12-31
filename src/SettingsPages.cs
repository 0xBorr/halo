using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Edge = System.Windows.Controls.Dock;

namespace Halo
{
    partial class SetView
    {
        // Something about a monitor on trial, like TryMode: it goes back by itself unless you keep it.
        public void TryAny(string dev, string title, string what, Func<bool> go, Action back)
        {
            Action<bool> then = ok => { if (page == null) { Trial.Back(); return; } if (ok) { Trial.Dev = dev; Confirm(title, what); } else { Ask("This monitor did not accept that", SetPaint.Wrap("Nothing was changed.", 12.5, Ui.Dim, false), "OK", "Close", false, null, null); Again(); } };
            Func<bool> run = () => { try { return Trial.TryAny(go, back, DateTime.Now); } catch (Exception e) { Log.Write("display setting: " + e.Message); return false; } };
            if (Sync) then(run()); else Task.Run(() => { bool ok = run(); Dispatcher.BeginInvoke(new Action(() => then(ok))); });
        }
        static SetFind[] More { get { return new[] {
            new SetFind("sound", "Volume per app", "mixer,geluid per app,volumemixer,app volume"), new SetFind("sound", "Speakers for calls", "calls,bellen,communication,communicatie,discord"), new SetFind("sound", "Sound format", "khz,bit,kwaliteit,quality,sample rate"), new SetFind("sound", "Mono sound", "mono,een oor,accessibility"), new SetFind("sound", "Windows sounds", "systeemgeluiden,beeps,piepjes,sound scheme,geluidsschema"),
            new SetFind("bluetooth", "Pointer speed", "mouse,muis,muissnelheid,cursor,sensitivity,gevoeligheid"), new SetFind("bluetooth", "Pointer precision", "acceleration,muisversnelling,enhance pointer precision,precisie"), new SetFind("bluetooth", "Main button", "linkshandig,left handed,muisknop,swap buttons"), new SetFind("bluetooth", "Lines per notch", "scroll,wheel,scrollwiel,scrollen,muiswiel"), new SetFind("bluetooth", "Double-click time", "dubbelklikken,dubbelklik"),
            new SetFind("bluetooth", "Repeat delay", "keyboard,toetsenbord,herhalen,vertraging"), new SetFind("bluetooth", "Repeat speed", "keyboard,toetsenbord,herhaalsnelheid,key repeat"), new SetFind("bluetooth", "Default printer", "printer,afdrukken,standaardprinter,scanner"), new SetFind("bluetooth", "AutoPlay", "usb,automatisch afspelen,stick,geheugenkaart"),
            new SetFind("look", "Accent colour of Windows", "accentkleur,color,kleur"), new SetFind("look", "Colour on title bars", "titelbalk,vensterrand,border"), new SetFind("look", "Wallpaper", "achtergrond,background,bureaubladachtergrond,desktop"), new SetFind("look", "Text size", "tekstgrootte,letters,larger text,grotere tekst"), new SetFind("look", "Fonts", "lettertypen,lettertypes,typeface"),
            new SetFind("apps", "Default apps", "standaard apps,browser,standaardbrowser,openen met,open with"),
            new SetFind("notify", "Show notifications", "meldingen,notificaties,toast,popup"), new SetFind("notify", "Do not disturb", "niet storen,focus,concentratie,stil"), new SetFind("notify", "Apps that notify", "meldingen per app,notificaties per app"),
            new SetFind("power", "Power mode", "energiestand,energiemodus,prestaties,performance,zuinig,snel"), new SetFind("power", "Power button", "aan uit knop,uitknop,aan-uitknop"), new SetFind("power", "Hibernate", "sluimerstand"), new SetFind("power", "Fast start-up", "snel opstarten,fast boot"),
            new SetFind("privacy", "Virus protection", "antivirus,defender,virusscanner,beveiliging,security"), new SetFind("privacy", "Firewall", "beveiliging,security"), new SetFind("privacy", "Microphone", "microfoon toegang,mic access,toestemming,permission"), new SetFind("privacy", "Camera", "webcam,toestemming,permission"), new SetFind("privacy", "Location", "locatie,gps,plaats,toestemming"), new SetFind("privacy", "Contacts", "contacten,adresboek,toestemming,permission"), new SetFind("privacy", "Calendar", "agenda,toestemming,permission"), new SetFind("privacy", "Tasks", "taken,to do,toestemming,permission"), new SetFind("privacy", "Email", "mail,toestemming,permission"), new SetFind("privacy", "Messages", "sms,berichten,toestemming,permission"), new SetFind("privacy", "Phone calls", "bellen,telefoon,toestemming,permission"), new SetFind("privacy", "Call history", "gesprekken,belgeschiedenis,toestemming,permission"), new SetFind("privacy", "Account details", "naam,accountgegevens,toestemming,permission"), new SetFind("privacy", "Notifications of other apps", "meldingen lezen,toestemming,permission"), new SetFind("privacy", "Documents", "documenten,toestemming,permission"), new SetFind("privacy", "Downloads", "downloads,toestemming,permission"), new SetFind("privacy", "Pictures", "foto,afbeeldingen,toestemming,permission"), new SetFind("privacy", "Videos", "video,toestemming,permission"), new SetFind("privacy", "Music library", "muziek,toestemming,permission"), new SetFind("privacy", "All files", "bestanden,toestemming,permission"), new SetFind("privacy", "Pictures of the screen", "schermopname,screenshot,toestemming,permission"), new SetFind("privacy", "Radios", "bluetooth aan uit,toestemming,permission"), new SetFind("privacy", "Details of other apps", "diagnose,toestemming,permission"), new SetFind("input", "Clipboard history", "klembord,geschiedenis,plakken,kopieren,win v"), new SetFind("privacy", "Advertising ID", "reclame,advertentie,ads,tracking"),
            new SetFind("time", "Clock", "klok,tijd,24 uur,12 hour,24 hour,time format"), new SetFind("time", "Date", "datum,datumnotatie,date format"), new SetFind("time", "Week starts on", "maandag,zondag,monday,sunday,eerste dag"), new SetFind("time", "Keyboard layouts", "toetsenbordindeling,qwerty,azerty,us international"), new SetFind("time", "Time zone", "tijdzone,zomertijd"), new SetFind("time", "Display language", "taal,language,weergavetaal"),
            new SetFind("gaming", "Game Mode", "spelmodus,gamemodus,games"), new SetFind("gaming", "Record in the background", "opnemen,clips,schermopname,capture,dvr"), new SetFind("gaming", "Game Bar button", "xbox,controller,gamebar"), new SetFind("gaming", "Graphics scheduling", "gpu,hags,hardware accelerated,videokaart"),
            new SetFind("system", "Storage", "temp,tijdelijke bestanden,opruimen,clean up,opschonen"), new SetFind("system", "Recycle bin", "prullenbak,trash,leegmaken"), new SetFind("system", "Downloads", "gedownload,map"),
            new SetFind("gaming", "Border around games", "rand,randen,lijn,line,border,outline,kader,rand om games,rand om spellen,game border,spel,spellen"), new SetFind("look", "Border around apps", "rand,randen,lijn,line,outline,kader,rand om apps"), new SetFind("look", "Icons on the desktop", "desktop icons,bureaubladpictogrammen,pictogrammen,icoontjes,hide icons"), new SetFind("network", "Proxy", "proxyserver"), new SetFind("update", "Update notifications", "update melding,updates melding uit,meldingen updates,stop update notifications,disable update notifications,turn off update notifications"), new SetFind("update", "Halo", "halo update,nieuwe versie,new version"), new SetFind("update", "Status", "updates,bijwerken,windows update"), new SetFind("update", "History", "geschiedenis,geinstalleerde updates"), new SetFind("account", "Name in Halo", "naam,begroeting,greeting"), new SetFind("account", "Picture", "foto,profielfoto,avatar"), new SetFind("account", "Sign-in options", "pin,wachtwoord,password,windows hello,vingerafdruk,fingerprint") }; } }
    }

    static partial class SetPages
    {
        // ---------------------------------------------------------------- small helpers
        class Got<T> { public bool Ok; public T Value; }
        static ISetSystem Sys { get { return SetSystem.Now; } }
        // Reads off this thread and shows it. No answer is a calm line in the card, never an empty hole.
        static void Get<T>(SetPage p, Border card, string key, Func<T> read, Action<T> show)
        {
            Action sorry = () => Put(p, card, new[] { new SetLine("\uE946", "Windows did not answer", "Your settings are as they were. Open this page again to try once more.", null) { Key = key } });
            p.Load(() => { var g = new Got<T>(); try { g.Value = read(); g.Ok = g.Value != null; } catch (Exception e) { Log.Write("settings, " + p.Id + ": " + e.Message); } return g; }, g => { if (!g.Ok) { sorry(); return; } try { show(g.Value); } catch (Exception e) { Log.Write("settings, " + p.Id + ": " + e); if (App.Preview) throw; sorry(); } });
        }
        static void Put(SetPage p, Border card, IEnumerable<UIElement> rows) { var l = rows.Where(r => r != null).ToList(); p.Forget(card); p.Fill(card, l); }
        static void Work(SetPage p, Action slow, Action then) { if (SetView.Sync) { slow(); then(); return; } Task.Run(() => { try { slow(); } catch (Exception e) { Log.Write("setting: " + e.Message); } p.Dispatcher.BeginInvoke(new Action(() => { if (!p.Dead) then(); })); }); }
        static int Num(string key, string name, int none) { object v = Sys.Get(key, name); return v is int ? (int)v : none; }
        static SetLine Flag(SetPage p, string glyph, string title, string sub, string key, string name, bool none) { return p.Switch(glyph, title, sub, () => Num(key, name, none ? 1 : 0) != 0, v => Sys.Put(key, name, v ? 1 : 0, RegistryValueKind.DWord)); }
        static SetLine Fact(string glyph, string title, string sub, string value, Brush b) { var t = Ui.T(value, 12.5, b ?? Ui.B(205, 255, 255, 255), false); t.MaxWidth = 330; return new SetLine(glyph, title, sub, t) { MinHeight = 46 }; }
        static string Day(DateTime? d) { if (d == null || d.Value.Year < 2002) return "Unknown"; int n = (DateTime.Today - d.Value.Date).Days; string t = d.Value.ToString("HH:mm", CultureInfo.InvariantCulture); return n == 0 ? "Today, " + t : n == 1 ? "Yesterday, " + t : d.Value.ToString(d.Value.Year == DateTime.Today.Year ? "d MMMM" : "d MMMM yyyy", CultureInfo.InvariantCulture); }
        static SetDrop Pick(string[] names, int now, Action<int> go) { return new SetDrop(names, now >= 0 && now < names.Length ? now : -1, go); }
        static void Says(SetPage p, string title, string text) { p.View.Ask(title, SetPaint.Wrap(text, 12.5, Ui.Dim, false), "OK", "Close", false, null, null); }

        // Many rows: the first few, and the rest when you ask for them. With a hint there is a search box too.
        static void Many(SetPage p, Border card, SetLine head, string hint, List<KeyValuePair<string, Func<SetLine>>> all, int few, string none)
        {
            var rows = new StackPanel(); string find = ""; bool open = false; int run = 0; var kept = new Dictionary<int, SetLine>(); Action draw = null; SetField box = null;
            if (hint != null && all.Count > few) { box = new SetField("", hint, "\uE721", null, false) { Width = 170 }; box.Box.TextChanged += delegate { find = StartFind.Fold(box.Box.Text); draw(); }; head = new SetLine(head.Tag ?? "\uE71D", head.Title.Text, head.Sub.Text, box) { Key = head.Key }; }
            draw = delegate
            {
                int me = ++run; rows.Children.Clear(); var hits = Enumerable.Range(0, all.Count).Where(i => find == "" || StartFind.Fold(all[i].Key).Contains(find)).ToList(); bool fold = !open && find == "" && hits.Count > few + 2; int most = fold ? few : hits.Count, at = 0;
                Action<UIElement> add = e => { rows.Children.Add(new Border { Height = 1, Background = SetPaint.Hair, Margin = new Thickness(16, 0, 16, 0) }); rows.Children.Add(e); };
                if (hits.Count == 0) { rows.Children.Add(Ui.T(find != "" ? "Nothing with that name" : none, 12.5, Ui.Dim, false).At(52, 6, 16, 16)); return; }
                Action some = null; some = delegate
                {
                    if (me != run || p.Dead) return; for (int n = 0; n < 14 && at < most; n++, at++) { int i = hits[at]; SetLine l; if (!kept.TryGetValue(i, out l)) kept[i] = l = all[i].Value(); add(l); }
                    if (at < most) { if (SetView.Sync) some(); else p.Dispatcher.BeginInvoke(some, DispatcherPriority.Background); }   // a handful at a time keeps the window fluent
                    else if (hits.Count > few + 2 && find == "") add(new SetLine(fold ? "\uE70D" : "\uE70E", fold ? "Show all " + all.Count : "Show fewer", null, null) { MinHeight = 42, Tap = delegate { open = fold; draw(); } });
                }; some();
            };
            Put(p, card, new UIElement[] { head, rows }); rows.Tag = "joined"; draw();
        }
        static KeyValuePair<string, Func<SetLine>> Item(string name, Func<SetLine> make) { return new KeyValuePair<string, Func<SetLine>>(name, make); }

        // ---------------------------------------------------------------- Display
        static SetLine Size(SetPage p, SetScreen s)
        {
            if (s.Scales.Count == 0) return Fact("\uE8A3", "Scale", "The size of text and apps", s.Scale + "%", null);
            return new SetLine("\uE8A3", "Scale", s.Scale == s.Advised ? "The size of text and apps" : "The size of text and apps. Windows advises " + s.Advised + "% here.", Pick(s.Scales.Select(x => x + "%").ToArray(), s.Scales.IndexOf(s.Scale), i => { int want = s.Scales[i], was = s.Scale; p.View.TryAny(s.Dev, "Keep this size?", "Text and apps at " + want + "%.", () => Sys.Dpi(s.Dev, want) == 0, () => Sys.Dpi(s.Dev, was)); }));
        }
        static readonly string[] turns = { "Landscape", "Portrait", "Landscape, upside down", "Portrait, upside down" };
        internal static SetMode Turn(SetScreen s, int to) { bool swap = ((s.Turn ^ to) & 1) != 0; return new SetMode { W = swap ? s.Now.H : s.Now.W, H = swap ? s.Now.W : s.Now.H, Hz = s.Now.Hz, Turn = to }; }
        static SetLine Turned(SetPage p, SetScreen s) { return new SetLine("\uE7AD", "Orientation", "For a monitor that stands on its side", Pick(turns, s.Turn, i => p.View.TryMode(s, Turn(s, i)))); }
        static SetLine Hdr(SetPage p, SetScreen s)
        {
            if (!s.HdrCan) return Fact("\uE706", "HDR", "Brighter highlights in films and games", "Not on this monitor", Ui.Dim);
            return p.Switch("\uE706", "HDR", "Brighter highlights in films and games", () => s.Hdr, v => { s.Hdr = v; p.View.TryAny(s.Dev, v ? "Keep HDR on?" : "Keep HDR off?", v ? "Colours may look a little different." : "Back to ordinary colours.", () => Sys.Hdr(s.Dev, v) == 0, () => Sys.Hdr(s.Dev, !v)); });
        }

        // ---------------------------------------------------------------- Sound
        internal static void Voices(SetPage p)
        {
            var card = p.Card(); p.Wait(card, 2); string seen = null; var rails = new Dictionary<string, Action<SetVoice>>(); int touched = Environment.TickCount - 9999;
            Action<List<SetVoice>> show = l =>
            {
                if (unchecked(Environment.TickCount - touched) < 1500) return; string sig = string.Join("|", l.Select(v => v.Key)); if (sig == seen) { foreach (SetVoice v in l) rails[v.Key](v); return; } seen = sig; rails.Clear(); var rows = new List<UIElement>();
                foreach (SetVoice v in l)
                {
                    SetVoice x = v; SetRail rail; Action paint = null; var mute = new SetTap(Ui.I("", 14), null, 1, 32) { Width = 30, Height = 28, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
                    var bar = SetPage.Rail(0, 100, 1, Math.Round(x.Percent), n => Math.Round(n) + "%", n => { touched = Environment.TickCount; x.Percent = n; Sys.Voice(x.Key, n, x.Muted ? 0 : -1); x.Muted = false; paint(); }, null, out rail); DockPanel.SetDock(mute, Edge.Left); bar.Children.Insert(0, mute);
                    paint = delegate { ((TextBlock)mute.Child).Text = x.Muted ? "\uE74F" : x.Percent < 34 ? "\uE993" : x.Percent < 67 ? "\uE994" : "\uE995"; mute.ToolTip = SetPaint.Tip(x.Muted ? "Sound on" : "Mute"); rail.Opacity = x.Muted ? 0.4 : 1; }; mute.Go = delegate { touched = Environment.TickCount; x.Muted = !x.Muted; Sys.Voice(x.Key, -1, x.Muted ? 1 : 0); paint(); }; paint();
                    rails[x.Key] = n => { x.Percent = n.Percent; x.Muted = n.Muted; rail.Show(Math.Round(n.Percent), true); paint(); }; rows.Add(new SetLine(x.Key == "*" ? (object)"\uE7F3" : Pic(p, x.File), x.Name, null, bar) { Key = rows.Count == 0 ? "Volume per app" : x.Name });
                }
                if (rows.Count == 0) rows.Add(new SetLine("\uE8D6", "Nothing is playing", "Apps appear here as soon as they make a sound", null) { Key = "Volume per app" }); Put(p, card, rows);
            };
            Get(p, card, "Volume per app", SetMore.Voices, show); if (App.Preview) return; bool busy = false;
            var t = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2) }; t.Tick += delegate { if (busy || p.Dead) return; busy = true; Task.Run(() => { List<SetVoice> l = null; try { l = SetMore.Voices(); } catch (Exception) { } p.Dispatcher.BeginInvoke(new Action(delegate { busy = false; if (l != null && !p.Dead) show(l); })); }); }; t.Start(); p.OnLeave(t.Stop);
        }
        internal static void SoundMore(SetPage p)
        {
            var card = p.Card(); string seen = null; Action draw = delegate
            {
                string sig = string.Join("|", Audio.Outputs.Concat(Audio.Inputs).Select(d => d.Id + d.Name + d.Calls)); if (sig == seen) return; seen = sig; var rows = new List<UIElement>();
                foreach (bool input in new[] { false, true })
                {
                    var l = input ? Audio.Inputs : Audio.Outputs; var line = l.Count == 0 ? Fact(input ? "\uE720" : "\uE717", input ? "Microphone for calls" : "Speakers for calls", "Apps for calling can use their own device", "None connected", Ui.Dim)
                        : new SetLine(input ? "\uE720" : "\uE717", input ? "Microphone for calls" : "Speakers for calls", "Apps for calling can use their own device", Pick(l.Select(d => d.Detail == "" ? d.Name : d.Name + ", " + d.Detail).ToArray(), l.FindIndex(d => d.Calls), i => Sys.Calls(l[i].Id))); rows.Add(line);
                }
                Put(p, card, rows);
            }; draw(); Audio.Changed += draw; p.OnLeave(delegate { Audio.Changed -= draw; });
            var extra = p.Card(); SetLine fmt = Fact("\uE9E9", "Sound format", "Quality of the output you use now", "\u2026", null), mono = Flag(p, "\uE7F6", "Mono sound", "The same in both ears. Counts after the next restart.", "HKCU\\Software\\Microsoft\\Multimedia\\Audio", "AccessibilityMonoMixState", false);
            var beeps = p.Switch("\uE7F3", "Windows sounds", "The little sounds for messages and errors", () => SetBeeps.On, v => { SetBeeps.Set(v, SetMore.Beeps()); }); p.Fill(extra, new UIElement[] { fmt, mono, beeps, p.Link("Classic sound panel", "Change the format, effects, listen to a device", "mmsys.cpl", "\uE713") });
            p.Load(() => { try { return SetMore.Format() ?? ""; } catch (Exception e) { Log.Write("sound format: " + e.Message); return ""; } }, s => { var t = Find<TextBlock>(fmt.Children[fmt.Children.Count - 1]); if (t != null) t.Text = s == "" ? "Unknown" : s; });
            p.Card(p.Link("Own speakers for one app", "Windows has no open way for this, so its page opens", "apps-volume", "\uE7F5"));
        }

        // ---------------------------------------------------------------- Devices
        static SetLine Dial(SetPage p, string glyph, string title, string sub, string what, double lo, double hi, double step, Func<double, string> show)
        {
            double v = Ui.Clamp(Sys.Tuned(what), lo, hi), want = v; return p.Slide(glyph, title, sub, lo, hi, step, v, show, n => want = n, () => Sys.Tune(what, (int)want));   // written once you let go
        }
        internal static void Mouse(SetPage p)
        {
            ISetSystem s = Sys; p.Section("Mouse"); p.Card(Dial(p, "\uE962", "Pointer speed", null, "speed", 1, 20, 1, v => ((int)v).ToString()), p.Switch("\uE81D", "Pointer precision", "Moving faster also goes further. Many players switch this off.", () => Sys.Tuned("exact") != 0, v => Sys.Tune("exact", v ? 1 : 0)),
                new SetLine("\uE8B0", "Main button", "The one you select with", new SetPick(new[] { "Left", "Right" }, s.Tuned("left") != 0 ? 1 : 0, n => Sys.Tune("left", n))), Dial(p, "\uE8CB", "Lines per notch", s.Tuned("wheel") == -1 ? "The wheel now moves a whole screen at a time" : "How far one click of the wheel scrolls", "wheel", 1, 20, 1, v => ((int)v).ToString()), Dial(p, "\uE8B3", "Double-click time", "How far apart two clicks may be", "double", 200, 900, 50, v => (int)v + " ms"));
        }
        internal static void Keys(SetPage p)
        {
            ISetSystem s = Sys; Action save = p.View.Save; p.Section("Keyboard"); p.Card(new SetLine("\uE916", "Repeat delay", "How long a key waits before it repeats", new SetPick(new[] { "Short", "Medium", "Long", "Longest" }, Math.Max(0, Math.Min(3, s.Tuned("delay"))), n => Sys.Tune("delay", n))), Dial(p, "\uE765", "Repeat speed", null, "rate", 0, 31, 1, v => Math.Round(2.5 + v * 27.5 / 31) + " /s"),
                p.Link("Keyboard layouts", null, "keyboard", "\uE774"));
            p.Section("Shortcuts"); p.Card(p.Take(KeyPage.Add, "Clipboard history").Concat(new UIElement[] { new SetLine("\uE756", "Terminal", "Opened with Win + Enter", new SetField(K.Terminal, "wt.exe", null, x => { K.Terminal = x == "" ? "wt.exe" : x; save(); }, true) { Width = 200 }) }).ToArray());
        }
        internal static void Printers(SetPage p)
        {
            p.Section("Printers"); var card = p.Card(); p.Wait(card, 2);
            const string dev = "HKCU\\Software\\Microsoft\\Windows NT\\CurrentVersion\\Windows"; Action<List<SetPrinter>> show = null; show = l =>
            {
                var rows = new List<UIElement>(); foreach (SetPrinter x in l) { SetPrinter me = x; rows.Add(new SetLine("\uE749", x.Name, x.Main ? "Used unless you choose another" : null, SetPaint.Icon("\uE73E", 12, x.Main ? (Brush)SetPaint.Accent : Brushes.Transparent)) { Key = rows.Count == 0 ? "Default printer" : x.Name, MinHeight = 46, Tap = delegate { if (me.Main) return; Sys.Put(dev, "LegacyDefaultPrinterMode", 1, RegistryValueKind.DWord); Sys.Printer(me.Name); foreach (SetPrinter y in l) y.Main = y == me; show(l); } }); }
                if (l.Count == 0) rows.Add(new SetLine("\uE749", "No printers", "Add one below", null) { Key = "Default printer" }); else rows.Add(p.Switch("\uE895", "Follow the last one used", "The printer you used last becomes the default", () => Num(dev, "LegacyDefaultPrinterMode", 0) == 0, v => Sys.Put(dev, "LegacyDefaultPrinterMode", v ? 0 : 1, RegistryValueKind.DWord)));
                Put(p, card, rows);
            };
            Get(p, card, "Default printer", SetMore.Printers, show);
            const string play = "HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\AutoplayHandlers"; p.Section("USB and cards"); p.Card(p.Switch("\uE88E", "AutoPlay", "Offers something to do when you plug in a stick or card", () => Num(play, "DisableAutoplay", 0) == 0, v => Sys.Put(play, "DisableAutoplay", v ? 0 : 1, RegistryValueKind.DWord)), Flag(p, "\uE7BA", "Tell me about USB problems", "When a device does not work as it should", "HKCU\\Software\\Microsoft\\Shell\\USB", "NotifyOnUsbErrors", true));
        }

        // ---------------------------------------------------------------- Personalise
        static readonly string[] tints = { "#0078D4", "#744DA9", "#C30052", "#DA3B01", "#107C10", "#018574", "#5D6B73" }, tintNames = { "Blue", "Violet", "Rose", "Orange", "Green", "Teal", "Grey" };
        static FrameworkElement Tints(Action done)
        {
            var row = Ui.Row(); var rings = new List<Border>(); var own = new List<Color>(); var tips = new List<string>(); Color? now = SetTint.Read(); for (int i = 0; i < tints.Length; i++) { own.Add((Color)ColorConverter.ConvertFromString(tints[i])); tips.Add(tintNames[i]); } if (now != null && !own.Contains(now.Value)) { own.Insert(0, now.Value); tips.Insert(0, "What it is now"); } int mine = own.IndexOf(Ui.Accent); if (mine < 0) { own.Add(Ui.Accent); tips.Add("Same as Halo"); }
            Action mark = delegate { for (int i = 0; i < rings.Count; i++) SetMo.To(rings[i], UIElement.OpacityProperty, now != null && own[i] == now.Value ? 1 : 0, 180, false); };
            for (int i = 0; i < own.Count; i++)
            {
                Color c = own[i]; var ring = new Border { BorderBrush = Ui.B(230, 255, 255, 255), BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(12), Opacity = 0 }; rings.Add(ring); var g = new Grid { Width = 24, Height = 24 }; g.Children.Add(new System.Windows.Shapes.Ellipse { Width = 16, Height = 16, Fill = Ui.B(255, c.R, c.G, c.B) }); g.Children.Add(ring);
                row.Children.Add(new SetTap(g, delegate { if (now == c) return; now = c; SetTint.Write(c); mark(); if (done != null) done(); }, 1, 1) { Padding = new Thickness(2), CornerRadius = new CornerRadius(15), ToolTip = SetPaint.Tip(tips[i]) });
            }
            mark(); return row;
        }
        static readonly string[] fits = { "Fill the screen", "Fit inside", "Stretch", "Centre", "Tile", "Across all monitors" }; static readonly int[] fitIds = { 4, 3, 2, 0, 1, 5 };
        static BitmapSource Small(string f) { using (var s = File.OpenRead(f)) { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelWidth = 220; b.StreamSource = s; b.EndInit(); b.Freeze(); return b; } }
        static void TintCard(SetPage p)
        {
            const string dwm = "HKCU\\Software\\Microsoft\\Windows\\DWM"; p.Section("Colour of Windows"); SetLine tint = null; tint = new SetLine("\uE790", "Accent colour of Windows", "Halo has its own, under Themes and colours", Tints(() => tint.Say("Some parts of Windows follow after you sign in again"))); p.Card(tint, Flag(p, "\uE737", "Colour on title bars", "Around ordinary windows", dwm, "ColorPrevalence", false));
        }
        internal static void Desktop(SetPage p)
        {
            var wall = p.Card(); p.Wait(wall, 3); Get(p, wall, "Wallpaper", SetMore.Wall, w =>
            {
                string now = w.File ?? ""; var plates = new Dictionary<string, Border>(StringComparer.OrdinalIgnoreCase); SetLine head = null; Action mark = delegate { foreach (var x in plates) x.Value.BorderBrush = x.Key.Equals(now, StringComparison.OrdinalIgnoreCase) ? (Brush)SetPaint.Accent : Ui.Faint; };
                Action<string> use = f => { Sys.Wallpaper(f, -1); now = f; mark(); head.Say(Path.GetFileName(f)); }; var choose = SetTap.Button("Choose a picture", delegate { if (App.Preview) return; var d = new OpenFileDialog { Title = "Choose a wallpaper", Filter = "Pictures|*.jpg;*.jpeg;*.png;*.bmp;*.webp;*.heic;*.tif;*.tiff" }; if (d.ShowDialog(Window.GetWindow(p)) == true) use(d.FileName); }, 0);
                head = new SetLine("\uE91B", "Wallpaper", now == "" ? "A plain colour" : Path.GetFileName(now), choose); var grid = new SetTiles { Least = 104, Gap = 10 };
                foreach (string f in w.Ready)
                {
                    string file = f; var pic = new Border { Height = 62, CornerRadius = new CornerRadius(7), BorderThickness = new Thickness(1.5), Background = SetPaint.Well }; plates[f] = pic; grid.Children.Add(new SetTap(pic, () => use(file), 1, 1) { BorderThickness = new Thickness(0), CornerRadius = new CornerRadius(8) }); if (!File.Exists(file)) continue;
                    p.Load(() => { try { return Small(file); } catch (Exception) { return null; } }, b => { if (b != null) pic.Background = new ImageBrush(b) { Stretch = Stretch.UniformToFill }; });
                }
                mark(); Put(p, wall, new UIElement[] { head, w.Ready.Count == 0 ? null : new Border { Child = grid, Padding = new Thickness(16, 2, 16, 14), Tag = "joined" }, new SetLine("\uE9A6", "How it fits", "An app such as Wallpaper Engine draws over all of this", Pick(fits, Array.IndexOf(fitIds, w.Fit), i => Sys.Wallpaper(null, fitIds[i]))) });
            });
            p.Section("Desktop"); p.Card(new UIElement[] { DeskIcons(p) }.Concat(Switches(p, "box,menu")).ToArray());
        }
        internal static void Letters(SetPage p)
        {
            const string acc = "HKCU\\Software\\Microsoft\\Accessibility"; double size = Ui.Clamp(Num(acc, "TextScaleFactor", 100), 100, 225); SetLine text = null; text = p.Slide("\uE8E9", "Text size", "Only the letters, in apps that support it", 100, 225, 5, size, v => (int)v + "%", v => size = v, () => { Sys.Put(acc, "TextScaleFactor", (int)size, RegistryValueKind.DWord); Sys.Tell("WindowMetrics"); text.Say("Open apps follow when you start them again"); }); p.Card(text);
        }

        // ---------------------------------------------------------------- Apps
        internal static void Usually(SetPage p) { Usual(p); }
        static void Usual(SetPage p)
        {
            var card = p.Card(); p.Wait(card, 4); Get(p, card, "Default apps", SetMore.Usual, l => Many(p, card, new SetLine("\uE8E5", "Default apps", "Windows only lets you change these on its own page", SetTap.Button("Change", () => SetView.Launch("ms-settings:defaultapps"), 0)), null, l.Select(x => Item(x.What, () => Fact(x.Glyph, x.What, null, string.IsNullOrEmpty(x.App) ? "Not chosen" : x.App, string.IsNullOrEmpty(x.App) ? Ui.Dim : null))).ToList(), 3, ""));
        }

        // ---------------------------------------------------------------- Notifications
        public static void Notices(SetPage p)
        {
            Action save = p.View.Save; var a = global::Halo.Notify.Access; p.Card(new UIElement[] { Flag(p, "\uEA8F", "Show notifications", "From every app. Some notice this only after you sign in again.", "HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\PushNotifications", "ToastEnabled", true),
                p.Switch("\uE708", "Do not disturb", "No pop-ups and no ringing bell. Everything waits for you under the bell.", () => K.Quiet, v => { K.Quiet = v; save(); if (App.Preview) return; if (v) Toast.Clear(); global::Halo.Notify.Say(); }) }.Concat(p.Take(KeyPage.Add, "Notifications in games")).ToArray());
            p.Card(p.Switch("\uE8BD", "Halo pop-ups", "In the bottom right, instead of the ones from Windows", () => K.HaloToasts, v => { K.HaloToasts = v; K.ToastAsked = true; save(); if (App.Preview) return; global::Halo.Notify.Gate(); if (!v) Toast.Clear(); }),
                new SetLine("\uE7ED", "The bell in the bar", a == global::Halo.Notify.State.Denied ? "Halo may not read notifications. Click here to allow it" : a == global::Halo.Notify.State.Ask ? "Halo has not been allowed to read notifications yet" : "Halo shows your notifications there", SetPaint.Icon("\uE76C", 11, SetPaint.Soft)) { Tap = () => p.View.Go("privacy", "Notifications of other apps") });
            p.Section("Per app"); var card = p.Card(); p.Wait(card, 5); Get(p, card, "Apps that notify", SetMore.Senders, l => { SetLine head = null; Func<string> say = () => l.Count == 0 ? "No app has sent one yet" : l.Count(x => x.On) + " of " + l.Count + " may tell you something"; head = new SetLine("\uE71D", "Apps that notify", say(), null); Many(p, card, head, "Find an app", l.Select(x => Item(x.Name, () => { SetSender me = x; return new SetLine(Pic(p, me.Icon), me.Name, null, new SetToggle(() => me.On, v => me.Set(v))) { MinHeight = 44 }; })).ToList(), 8, "They appear here after their first notification"); });
        }

        // ---------------------------------------------------------------- Power
        // Windows only follows the power mode inside its Balanced plan, so choosing a mode also chooses that plan. Your own plans stay in the list.
        internal static readonly Guid Even = new Guid("381b4222-f694-41f0-9685-ff5bb260df2e");
        internal static void Pace(Guid mode)
        {
            var s = SetSystem.Now; if (s.Plan() != Even)
            {   // the times for the screen, sleep and disks stay what they were
                var keep = new[] { new[] { new Guid("7516b95f-f776-4464-8c53-06167f40cc99"), new Guid("3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e") }, new[] { new Guid("238c9fa8-0aad-41ed-83f4-97be242c8f20"), new Guid("29f6c1db-86da-48c5-9fdb-f2b67b1f44da") }, new[] { new Guid("238c9fa8-0aad-41ed-83f4-97be242c8f20"), new Guid("9d7815a6-7ee4-497e-8888-515a05f02364") }, new[] { new Guid("0012ee47-9041-4b5d-9b77-535fba8b1442"), new Guid("6738e2c4-e8a5-4a42-b16a-e040e769756e") } };
                var was = keep.Select(k => s.PowerGet(k[0], k[1])).ToArray(); s.SetPlan(Even); for (int i = 0; i < keep.Length; i++) if (s.PowerGet(keep[i][0], keep[i][1]) != was[i]) s.PowerPut(keep[i][0], keep[i][1], was[i]);
            }
            s.SetPace(mode);
        }
        internal static readonly Guid Buttons = new Guid("4f971e89-eebd-4455-a8de-9e59040e7347"), OnPower = new Guid("7648efa3-dd9c-4e3e-b566-50f929386280"), OnSleep = new Guid("96996bc0-ad50-47ec-923b-6f41874dd9eb"), OnLid = new Guid("5ca83367-6e45-459f-a27b-476b1d01c936"), Saver = new Guid("961cc777-2547-4f9d-8174-7d86181b8a7a"), Quick = new Guid("ded574b5-45a0-4f42-8737-46345c09c238"), Balanced = new Guid("381b4222-f694-41f0-9685-ff5bb260df2e");
        static SetLine Press(string glyph, string title, Guid what, bool deep)
        {
            uint now; try { now = Sys.PowerGet(Buttons, what); } catch (Exception) { return null; } var id = new List<uint> { 0, 1, 2, 3, 4 }; var name = new List<string> { "Do nothing", "Sleep", "Hibernate", "Shut down", "Turn off the screen" }; if (!deep && now != 2) { id.RemoveAt(2); name.RemoveAt(2); }
            return new SetLine(glyph, title, null, Pick(name.ToArray(), id.IndexOf(now), i => Sys.PowerPut(Buttons, what, id[i])));
        }
        static void PaceCard(SetPage p)
        {
            var modes = new[] { Saver, Guid.Empty, Quick }; Guid now = Guid.Empty; bool can = true; try { now = Sys.Pace(); } catch (Exception e) { can = false; Log.Write("power mode: " + e.Message); }
            if (can) { var pick = new SetPick(new[] { "Power saving", "Balanced", "Performance" }, HaloPlans.Current, n => PaceMode.Choose(modes[n])); p.Card(new SetLine("\uEC49", "Power mode", "How hard the PC works for you. Each has its own power plan in Windows", pick)); Action fresh = delegate { if (p.Dead) return; pick.Show(HaloPlans.Current); p.Dispatcher.BeginInvoke(new Action(delegate { if (!p.Dead) p.View.Again(); }), global::System.Windows.Threading.DispatcherPriority.Background); }; PaceMode.Changed += fresh; p.OnLeave(delegate { PaceMode.Changed -= fresh; }); } else p.Card(Fact("\uEC49", "Power mode", null, "Not on this PC", Ui.Dim));
        }
        static void PowerMore(SetPage p)
        {
            const string ctl = "HKLM\\SYSTEM\\CurrentControlSet\\Control\\"; int hib = Num(ctl + "Power", "HibernateEnabled", Num(ctl + "Power", "HibernateEnabledDefault", -1)), fast = Num(ctl + "Session Manager\\Power", "HiberbootEnabled", -1); p.Section("Buttons");
            var rows = new List<UIElement> { Press("\uE7E8", "Power button", OnPower, hib == 1) ?? Fact("\uE7E8", "Power button", null, "Unknown", Ui.Dim), Press("\uE708", "Sleep button on a keyboard", OnSleep, hib == 1) }; if (!App.Preview && QuickTools.Battery() != null) rows.Add(Press("\uE7F8", "Closing the lid", OnLid, hib == 1)); Put(p, p.Card(), rows); Func<int, string> say = n => n < 0 ? "Unknown" : n == 0 ? "Off" : "On";
            p.Section("Good to know"); p.Card(Fact("\uE74E", "Hibernate", "Saves open apps to the disk and uses no power. Only an administrator can change it.", say(hib), null), Fact("\uE945", "Fast start-up", "Shutting down keeps a part of Windows ready. Restart does a full, clean start.", hib == 0 ? "Off" : say(fast), null));
        }

        // ---------------------------------------------------------------- Privacy
        static SetLine Health(string glyph, string title, int h, string fine) { return Fact(glyph, title, h == 0 ? fine : h < 0 ? "Windows did not say" : h == 1 ? "Windows is not watching this" : h == 3 ? "Switched off for a moment" : "Look at this in Windows Security", h == 0 ? "On" : h < 0 ? "Unknown" : h == 1 ? "Not watched" : "Needs attention", h == 0 ? SetPaint.Good : h == 2 || h == 3 ? SetPaint.Danger : Ui.Dim); }
        internal static void ShieldCard(SetPage p)
        {
            p.Section("Protection"); var card = p.Card(); p.Wait(card, 3); Get(p, card, "Virus protection", SetMore.Shield, h => { Func<int, int> at = i => i < h.Length ? h[i] : -1; Put(p, card, new UIElement[] { Health("\uEA18", "Virus protection", at(0), "Up to date and watching"), Health("\uE83D", "Firewall", at(1), "Keeps strangers on the network out"), Health("\uE7EF", "Permission questions", at(2), "Programs must ask before they change the PC")}); });
        }
        internal static void MorePermissions(SetPage p)
        {
            var more = p.Card(); p.Wait(more, 5); Get(p, more, "Other permissions", () => Others.Where((x, i) => i % 3 == 0).Select((x, i) => SetMore.Grants(Others[i * 3 + 1])).ToList(), l => Put(p, more, l.Select((g, i) => Other(p, Others[i * 3], (char)Convert.ToInt32(Others[i * 3 + 2], 16) + "", g))));
            p.Section("Speech and handwriting"); p.Card(Speech(p));
        }
        internal static void Traces(SetPage p)
        {
            const string cv = "HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\"; p.Card(Flag(p, "\uE77F", "Clipboard history of Windows", "Win + V opens Halo\u2019s own, which only lives in memory", "HKCU\\Software\\Microsoft\\Clipboard", "EnableClipboardHistory", false),
                Flag(p, "\uE8EC", "Advertising ID", "Lets apps recognise you for advertisements", cv + "AdvertisingInfo", "Enabled", true), Flag(p, "\uE8F1", "Tips based on your use", "Microsoft may use diagnostic data for tips and offers", cv + "Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", true), Flag(p, "\uE81C", "Remember which apps you start", "Windows uses this for its own Start and search", cv + "Explorer\\Advanced", "Start_TrackProgs", true),
                p.Switch("\uE774", "Tell websites your languages", "They can show pages in your language", () => Num("HKCU\\Control Panel\\International\\User Profile", "HttpAcceptLanguageOptOut", 0) == 0, v => Sys.Put("HKCU\\Control Panel\\International\\User Profile", "HttpAcceptLanguageOptOut", v ? 0 : 1, RegistryValueKind.DWord)));
        }
        internal static readonly string[] Others = { "Contacts", "contacts", "E77B", "Calendar", "appointments", "E787", "Tasks", "userDataTasks", "E9D5", "Email", "email", "E715", "Messages", "chat", "E8BD", "Phone calls", "phoneCall", "E717", "Call history", "phoneCallHistory", "E81C", "Account details", "userAccountInformation", "E77B", "Notifications of other apps", "userNotificationListener", "EA8F", "Documents", "documentsLibrary", "E8A5", "Downloads", "downloadsFolder", "E896", "Pictures", "picturesLibrary", "E91B", "Videos", "videosLibrary", "E8B2", "Music library", "musicLibrary", "E8D6", "All files", "broadFileSystemAccess", "E8B7", "Pictures of the screen", "graphicsCaptureProgrammatic", "E722", "Radios", "radios", "E701", "Details of other apps", "appDiagnostics", "E9D9" };
        // One row for a smaller permission: for all Store apps at once. The names of the apps that asked for it stand under it.
        static SetLine Other(SetPage p, string title, string glyph, SetGrants g)
        {
            Func<string> say = () => g.Locked ? "Switched off for everyone on this PC" : g.All.State == "" ? "No app has asked for this yet" : g.What == "userNotificationListener" ? "Halo needs this to show your notifications" : !g.All.On ? "No Store app may use this" : g.Apps.Count == 0 ? "No Store app uses this now" : string.Join(", ", g.Apps.Take(3).Select(x => x.Name + (x.On ? "" : " (off)"))) + (g.Apps.Count > 3 ? " and " + (g.Apps.Count - 3) + " more" : "");
            SetLine l = null; l = new SetLine(glyph, title, say(), new SetToggle(() => !g.Locked && (g.All.On || g.All.State == ""), g.Locked ? (Action<bool>)null : v => { g.All.Set(v); l.Say(say()); })); return l;
        }
        internal static void Allow(SetPage p, string title, string what, string glyph, string verb, string uri)
        {
            var card = p.Card(); p.Wait(card, 3); Get(p, card, title, () => SetMore.Grants(what), g =>
            {
                SetLine all = null, desk = null; Action<SetLine> proof = line =>   // Windows has the last word: ask it whether the change counts
                {
                    bool want = g.All.On && g.Desktop.On && !g.Locked; string said = ""; Work(p, delegate { if (!SetView.Sync) global::System.Threading.Thread.Sleep(700); said = Sys.Access(what); }, delegate { if (said != "" && (said == "yes") != want && (g.All.On && g.Desktop.On && !g.Locked) == want) line.Say("Windows did not take this over. Use its own page, below."); else line.Say(line == all ? about(g, verb) : lately(g)); });
                };
                all = new SetLine(glyph, title, about(g, verb), new SetToggle(() => g.All.On && !g.Locked, g.Locked ? (Action<bool>)null : v => { g.All.Set(v); proof(all); })); desk = new SetLine("\uE7F4", "Desktop apps", lately(g), new SetToggle(() => g.Desktop.On, g.Locked ? (Action<bool>)null : v => { g.Desktop.Set(v); proof(desk); }));
                var rows = g.Apps.Select(x => Item(x.Name, () => { SetGrant me = x; SetLine l = null; l = new SetLine(Pic(p, me.Icon), me.Name, me.State == "Prompt" ? "Asks you first" : null, new SetToggle(() => me.On, v => { me.Set(v); l.Say(null); })) { MinHeight = 44 }; return l; })).ToList(); rows.Insert(0, Item("Desktop apps", () => desk)); rows.Add(Item("Windows", () => p.Link("The list in Windows", "What it says there is what counts", uri, "\uE713"))); Many(p, card, all, null, rows, 3, "");
            });
        }
        static string about(SetGrants g, string verb) { return g.Locked ? "Switched off for everyone on this PC" : g.All.On ? "Apps may " + verb + " when you allow them" : "No app may " + verb; }
        static string lately(SetGrants g) { return g.Lately.Count == 0 ? "All programs that are not from the Store" : "Lately " + string.Join(", ", g.Lately); }

        // ---------------------------------------------------------------- Time and language
        internal static List<string> Dates(string now) { var l = new List<string> { "dd-MM-yyyy", "d-M-yyyy", "dd/MM/yyyy", "MM/dd/yyyy", "dd.MM.yyyy", "yyyy-MM-dd" }; if (!string.IsNullOrEmpty(now) && !l.Contains(now)) l.Insert(0, now); return l; }
        static string Sample(string f) { string s; try { s = new DateTime(DateTime.Today.Year, 12, 31).ToString(f, CultureInfo.InvariantCulture); } catch (FormatException) { s = f; } return s; }
        public static void Clock(SetPage p)
        {
            var top = p.Card(); p.Wait(top, 3); p.Section("Keyboard layouts"); var keys = p.Card(); p.Wait(keys, 1); p.Section("Language and region"); var rest = p.Card(); p.Wait(rest, 3); Action<int, string> set = (what, v) => { Sys.Locale(what, v); };
            Get(p, top, "Clock", SetMore.Clock, c =>
            {
                bool day = c.Time.IndexOf('H') >= 0; var dates = Dates(c.Date); int first = c.First == 0 ? 0 : c.First == 6 ? 1 : c.First == 5 ? 2 : -1; int[] days = { 0, 6, 5 };
                Put(p, top, new UIElement[] { new SetLine("\uE823", "Clock", "In Windows and in apps that follow it", new SetPick(new[] { "24 hours", "12 hours" }, day ? 0 : 1, n => { set(0x1003, n == 0 ? "HH:mm:ss" : "h:mm:ss tt"); set(0x79, n == 0 ? "HH:mm" : "h:mm tt"); Sys.Tell("intl"); })),
                    new SetLine("\uE787", "Date", "Shown here with the last day of this year", Pick(dates.Select(Sample).ToArray(), dates.IndexOf(c.Date), i => { set(0x1F, dates[i]); Sys.Tell("intl"); })), new SetLine("\uE8BF", "Week starts on", null, new SetPick(new[] { "Monday", "Sunday", "Saturday" }, first, n => { set(0x100C, days[n].ToString()); Sys.Tell("intl"); })) });
                Action draw = null; draw = delegate
                {
                    var rows = new List<UIElement>(); foreach (SetLang x in c.Boards) { SetLang me = x; rows.Add(new SetLine("\uE765", x.Name, x.Now ? "In use for new windows" : null, SetPaint.Icon("\uE73E", 12, x.Now ? (Brush)SetPaint.Accent : Brushes.Transparent)) { Key = rows.Count == 0 ? "Keyboard layouts" : x.Name, MinHeight = 46, Tap = delegate { if (me.Now) return; Sys.Layout(me.Id); foreach (SetLang y in c.Boards) y.Now = y == me; draw(); } }); }
                    if (rows.Count == 0) rows.Add(new SetLine("\uE765", "Keyboard layouts", "Windows did not say which ones there are", null)); Put(p, keys, rows);
                }; draw();
                Put(p, rest, new UIElement[] { Fact("\uE774", "Display language", null, c.Display == "" ? "Unknown" : c.Display, null), Fact("\uE909", "Numbers and dates as in", null, c.Region == "" ? "Unknown" : c.Region, null), }.Concat(ZoneLines(p, c.Zone)).ToArray());
            });
        }

        // ---------------------------------------------------------------- Gaming
        public static void Gaming(SetPage p)
        {
            const string bar = "HKCU\\Software\\Microsoft\\GameBar", dvr = "HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\GameDVR"; int gpu = Num("HKLM\\SYSTEM\\CurrentControlSet\\Control\\GraphicsDrivers", "HwSchMode", 0); SetToggle caps = null, back = null;
            p.Card(Flag(p, "\uE7FC", "Game Mode", "Windows puts a game first and holds back updates while you play", bar, "AutoGameModeEnabled", true), Flag(p, "\uE990", "Game Bar button", "The Xbox button on a controller opens the Game Bar", bar, "UseNexusForGameBarEnabled", true)); p.Card(p.Take(KeyPage.Add, "Halo keys in games")); p.Section("Recording");
            caps = new SetToggle(() => Num(dvr, "AppCaptureEnabled", 1) != 0, v => { Sys.Put(dvr, "AppCaptureEnabled", v ? 1 : 0, RegistryValueKind.DWord); if (!v && Num(dvr, "HistoricalCaptureEnabled", 0) != 0) { Sys.Put(dvr, "HistoricalCaptureEnabled", 0, RegistryValueKind.DWord); back.Show(); } }); back = new SetToggle(() => Num(dvr, "HistoricalCaptureEnabled", 0) != 0, v => { Sys.Put(dvr, "HistoricalCaptureEnabled", v ? 1 : 0, RegistryValueKind.DWord); if (v && Num(dvr, "AppCaptureEnabled", 1) == 0) { Sys.Put(dvr, "AppCaptureEnabled", 1, RegistryValueKind.DWord); caps.Show(); } });
            p.Card(new SetLine("\uE714", "Record games", "Lets the Game Bar take clips and pictures", caps), new SetLine("\uE7C8", "Record in the background", "Keeps the last moments ready to save. Costs some speed.", back));
            p.Section("Graphics card"); p.Card(Fact("\uE950", "Graphics scheduling", "The graphics card manages its own memory", gpu == 2 ? "On" : gpu == 1 ? "Off" : "Windows decides", null));
        }

        // ---------------------------------------------------------------- Storage, under "This PC"
        static void Space(SetPage p, List<UIElement> rows)
        {
            var clean = SetTap.Button("Clean up", null, 0); var empty = SetTap.Button("Empty", null, 0); var open = SetTap.Button("Open", () => { if (!App.Preview) Files.Open(SetClean.Downloads()); }, 0); foreach (var b in new[] { clean, empty }) b.Visibility = Visibility.Hidden;
            var temp = new SetLine("\uE74C", "Temporary files", "Counting\u2026", clean) { Key = "Storage" }; var down = new SetLine("\uE896", "Downloads", "Counting\u2026", open) { Key = "Size of Downloads" }; var bin = new SetLine("\uE74D", "Recycle bin", "Counting\u2026", empty); rows.Add(temp); rows.Add(down); rows.Add(bin); Action load = null; string note = null;
            load = () => p.Load(() => { try { return SetMore.Space(); } catch (Exception e) { Log.Write("storage: " + e.Message); return null; } }, s =>
            {
                if (s == null) { foreach (var l in new[] { temp, down, bin }) l.Say("Windows did not answer"); return; } SetSum t = s.Temp, r = s.Bin; Func<int, string> files = n => n == 1 ? "1 file" : n + " files";
                temp.Say(note ?? (t.Files == 0 ? "Nothing old enough to clear" : SetClean.Say(t) + " that nothing touched for two days")); down.Say(SetClean.Say(s.Downloads) + (s.Downloads.Files > 0 ? ", " + files(s.Downloads.Files) : "")); bin.Say(r.Files == 0 ? "Empty" : SetClean.Say(r) + ", " + (r.Files == 1 ? "1 item" : r.Files + " items")); note = null;
                clean.Visibility = t.Files > 0 && t.Dir != "" ? Visibility.Visible : Visibility.Hidden; empty.Visibility = r.Files > 0 ? Visibility.Visible : Visibility.Hidden;
                clean.Go = () => p.View.Ask("Delete temporary files?", SetPaint.Wrap("This deletes " + (t.More ? "at least " : "") + files(t.Files) + " (" + SetClean.Say(t).Replace("More than ", "over ") + ") from " + t.Dir + ": everything there that was not changed for two days. Files in use stay. They do not go to the recycle bin, so this cannot be undone.", 12.5, Ui.Dim, false), "Delete", "Cancel", true, delegate { SetSum done = null; clean.Visibility = Visibility.Hidden; temp.Say("Clearing\u2026"); Work(p, () => done = Sys.CleanTemp(t.Dir, SetClean.Limit), delegate { note = done == null ? "Not everything could be cleared" : "Cleared " + (done.Files == 0 ? "nothing" : SetClean.Say(done)); load(); }); }, null);
                empty.Go = () => p.View.Ask("Empty the recycle bin?", SetPaint.Wrap("This deletes " + (r.Files == 1 ? "the 1 item" : "all " + r.Files + " items") + " (" + SetClean.Say(r) + ") in the recycle bin, on every drive. This cannot be undone.", 12.5, Ui.Dim, false), "Empty", "Cancel", true, delegate { empty.Visibility = Visibility.Hidden; bin.Say("Emptying\u2026"); Work(p, () => Sys.EmptyBin(), load); }, null);
            });
            load(); rows.Add(new SetLine("\uE74D", "More ways to free space", "Browsers, crash reports, old installers, and what is biggest", SetPaint.Icon("\uE76C", 11, SetPaint.Soft)) { MinHeight = 44, Tap = () => p.View.Go("apps", AppPages.Free) });
        }

        // ---------------------------------------------------------------- Account
        public static void Person(SetPage p)
        {
            var letter = Ui.T("", 24, null, true); letter.HorizontalAlignment = HorizontalAlignment.Center; var disc = new System.Windows.Shapes.Ellipse { Width = 64, Height = 64, Fill = Ui.Hover }; var face = new Grid { Width = 64, Height = 64 }; face.Children.Add(disc); face.Children.Add(letter); var name = Ui.T("", 18, null, true); var kind = Ui.T("", 12.5, Ui.Dim, false).At(0, 3, 0, 0); var text = Ui.Col(name, kind); text.VerticalAlignment = VerticalAlignment.Center; text.Margin = new Thickness(18, 0, 0, 0);
            var card = p.Card(); card.Child = new StackPanel(); ((StackPanel)card.Child).Children.Add(new Border { Child = Ui.Row(face, text), Padding = new Thickness(18, 18, 18, 18) });
            p.Load(() => { try { return SetMore.Me(); } catch (Exception e) { Log.Write("account: " + e.Message); return null; } }, m =>
            {
                if (m == null) m = new SetMe { Name = Environment.UserName, Login = Environment.UserName }; name.Text = m.Name; letter.Text = m.Name == "" ? "?" : m.Name.Substring(0, 1).ToUpperInvariant(); kind.Text = (m.Online ? "Microsoft account" : "Account on this PC") + ", " + (m.Admin ? "administrator" : "standard user");
                if (m.Picture != "") p.Load(() => { try { return Small(m.Picture); } catch (Exception) { return null; } }, b => { if (b == null) return; disc.Fill = new ImageBrush(b) { Stretch = Stretch.UniformToFill }; letter.Visibility = Visibility.Collapsed; });
            });
            Action save = p.View.Save; p.Card(new SetLine("\uE8AC", "Name in Halo", "For the greeting. Leave it empty to use your first name.", new SetField(K.UserName ?? "", "First name", null, s => { K.UserName = s; save(); }, true) { Width = 200 }));
        }
    }
}

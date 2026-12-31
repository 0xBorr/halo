using System; using System.Collections.Generic; using System.Linq; using System.Windows; using System.Windows.Controls;
namespace Halo
{
    // A piece of a settings page. With a name it is a page of its own, behind a row on the page it belongs to; without a name it stands on that page itself.
    class SetSub
    {
        public readonly string Page, Name, Glyph, Sub; public readonly string[] Rows; public readonly Action<SetPage> Build;
        public SetSub(string page, string name, string glyph, string sub, string rows, Action<SetPage> build) { Page = page; Name = name; Glyph = glyph; Sub = sub; Rows = System.Text.RegularExpressions.Regex.Split(rows ?? "", ",(?! )").Where(x => x != "").ToArray(); Build = build; }
        public bool Has(string row) { return Rows.Any(x => string.Equals(x, row, StringComparison.OrdinalIgnoreCase)); }
        public bool Called(string row) { return Name != "" && string.Equals(Name, row, StringComparison.OrdinalIgnoreCase); }
    }

    // Everything in the settings, one line per piece. ADDING SOMETHING IS ONE LINE HERE: page, name of the page behind a row ("" = on the page itself), picture, explanation, the names of the rows on it, and the method that builds it.
    // The names of the rows are for the search and for links; a comma without a space stands between them.
    static class SetTable
    {
        public static readonly List<SetSub> All = new List<SetSub> {
            new SetSub("home", "", "", "", "", SetPages.Front),

            new SetSub("network", "", "", "", "Connection,Wi-Fi,Choose a network,Addresses,Show the addresses,Adapter,IPv4 address,IPv6 address,Router,DNS,Hardware address,Other connections", SetPages.Network),
            new SetSub("network", "", "", "", "Mobile hotspot,Hotspot name,Hotspot password,Proxy", SetPages.NetMore),
            new SetSub("network", "VPN", "\uE705", "Connect, add and remove", "Add this VPN", SetPages.VpnPage),
            new SetSub("network", "Ethernet and DNS", "\uE839", "Addresses, DNS, data use, and setting the network back", "Another DNS,Set the network back,Ethernet,Advanced network settings", SetPages.WirePage),
            new SetSub("bluetooth", "", "", "", "Bluetooth,Paired devices,Add a device", SetPages.Bluetooth),
            new SetSub("input", "", "", "", "Pointer speed,Pointer precision,Main button,Lines per notch,Double-click time", SetPages.Mouse),
            new SetSub("input", "", "", "", "Repeat delay,Repeat speed,Clipboard history,Terminal", SetPages.Keys),
            new SetSub("input", "Spelling and suggestions", "\uE8D2", "Help from Windows while you type", "Suggest words while you type,Correct words by itself", SetPages.TypingHelp),
            new SetSub("input", "", "", "", "Halo terminal,Everyday shortcuts in the terminal,Menu under the right button", HaloTerm.Row),
            new SetSub("printers", "", "", "", "Default printer,Follow the last one used,AutoPlay,Tell me about USB problems", SetPages.Printers),
            new SetSub("printers", "Add a printer or scanner", "\uE749", "Add, remove, and see what is waiting", "Printers and scanners", SetPages.PrinterPage),

            new SetSub("display", "", "", "", "Brightness,Dim with a dark layer", IdleSaver.Lamp),
            new SetSub("display", "", "", "", "Resolution,Refresh rate,Scale,Orientation,HDR,Trying a mode is safe,Night light,Warmth,By the clock,Which screens", SetPages.Display),
            new SetSub("display", "Graphics", "\uE950", "Which graphics card an app uses", "Variable refresh rate,Better windowed games", SetPages.GraphicsPage),
            new SetSub("sound", "", "", "", "Output,Volume,Input,Microphone level", SetPages.Sound),
            new SetSub("sound", "Volume per app", "\uE994", "Louder or softer for each app", "System sounds", SetPages.Voices),
            new SetSub("sound", "Music", "\uE8D6", "Your song, and what Halo shows of it", "Volume of your music,Lyrics,Lyrics under the date,Lyrics on the desktop,Announce new songs,Also over games and full screen,Music apps," + SetPages.Named("card,dj"), SetPages.MusicPage),
            new SetSub("sound", "Sound effects", "\uE765", "Notifications, keyboard, mouse and Halo itself", "Notification sound,Loudness of notifications,Hear the notification,Sound when you type,Kind of sound,Loudness,Hear it,Your own sounds,When a key comes up,Also in games,Mouse clicks,Halo sounds", SetPages.Effects),
            new SetSub("sound", "Calls and quality", "\uE717", "Devices for calls, mono sound and the sounds of Windows", "Speakers for calls,Microphone for calls,Sound format,Mono sound,Windows sounds,Classic sound panel,Own speakers for one app", SetPages.SoundMore),
            new SetSub("notify", "", "", "", "Show notifications,Do not disturb,Halo pop-ups,Notifications in games,The bell in the bar,Apps that notify", SetPages.Notices),

            new SetSub("look", "Style", "\uE771", "Layout, themes and colours: macOS, Windows, Hyprland, Liquid Glass, Starlight and your own mix", "Keep my theme and colours,Undo the last style,Change the parts yourself,Window buttons,Marks under open apps,Workspaces,Clock", Styles.Page),
            new SetSub("look", "Themes", "\uE945", "Liquid Glass, Halo Light, Silk, Orbit, Starlight, Misty Peaks and more, all alive", "When it moves", Skins.Page),
            new SetSub("look", "Colours", "\uE790", "Ready-made sets, accent colour, glass and corners", "Ready-made colours,Save this look,Accent colour,Any colour,Panel colour,Glass,Corners", SetPages.ThemesPage),
            new SetSub("look", "Light and dark", "\uE793", "Windows and its apps", "Windows mode,App mode,Transparency effects,Accent colour of Windows,Colour on title bars", SetPages.Look),
            new SetSub("look", "Wallpaper and desktop", "\uE91B", "Your picture, and the icons on it", "Wallpaper,How it fits,Icons on the desktop," + SetPages.Named("box,menu"), SetPages.Desktop),
            new SetSub("look", "Panels", "\uE9E9", "Arrange Controls and the sound panel", "Arrange Controls,Arrange the sound panel,In the panels themselves,Back to normal", PanelParts.Page),
            new SetSub("look", "Top bar", "\uE90E", "Show or hide it, its height, and what stands in it", SetPages.Named("bar") + ",Bar height,Place of the bar,Arrange the bar and dock,Weather city," + SetPages.Named(SetPages.InBar), SetPages.TopBar),
            new SetSub("look", "Dock", "\uE75B", "Show or hide it, size, place and previews", SetPages.Named("dock") + ",Dock size,Dock zoom,Icon style,Volume with the wheel,Edge of the dock,Hide the dock by itself,Place of the dock,Hide the Windows taskbar,Window previews,Previews of closed apps,Preview size,Preview delay,Previews arrive,Dock bubble", SetPages.DockPage),
            new SetSub("look", "Borders", "\uE922", "The thin line around apps and games", "Border around apps,Only the app you work in,Border around games,Thickness in games", SetPages.Borders),
            new SetSub("look", "Animations", "\uE945", "How windows open and close, and how fast", "Motion,Opening and minimising,Closing,Animation speed", SetPages.Animations),
            new SetSub("look", "Text size", "\uE8E9", "Bigger letters", "", SetPages.Letters),
            new SetSub("look", "Lock screen", "\uE72E", "What it shows, and when it starts", "Living lock screen,Start by itself," + string.Join(",", LockShow.Names.Select(x => x + " on the lock screen")) + ",Time and date before the sign-in,Weather now before the sign-in,Next hours before the sign-in,Coming days before the sign-in,Weather in the picture before the sign-in,Halo sign-in screen", SetPages.LockPage),
            new SetSub("look", "Fonts", "\uE8D2", "Choose Halo\u2019s own letters, add a font or remove one", "Add a font", SetPages.FontPage),
            new SetSub("look", "Pointer style", "\uE962", "The arrow in another look, size and colour", "Pointer look", SetPages.PointerPage),
            new SetSub("look", "Halo on Discord", "\uE8BD", "Show your friends that you use Halo", "Show Halo on Discord,Playing HaloOS,Watching HaloOS,Listening to HaloOS,Competing in HaloOS,Which lines,Your own text,How long Halo is running,A link to get Halo,Step aside for games", Presence.Page),
            new SetSub("look", "Explanations", "\uE946", "The small texts when you rest on something", "Tooltips", SetPages.TipCards),
            new SetSub("tiling", "", "", "", "Apps open where you left them,After starting the PC,Apps of last time,Leave these apps alone,Forget all places", AppKeep.Rows),
            new SetSub("tiling", "", "", "", "Places for windows,Light while dragging,Window gap,Workspaces,Number of workspaces,Tile windows,Layout,Never tile", SetPages.Tiling),

            new SetSub("tiling", "", "", "", "", DragGlass.Rows),
            new SetSub("apps", "Installed apps", "\uE71D", "Look for an app, or uninstall it", "", p => AppPages.Part(p, 0)),
            new SetSub("apps", "Apps that came with Windows", "\uE8F6", "OneDrive, Edge and other extras you can miss", "", p => AppPages.Part(p, 1)),
            new SetSub("apps", "Free up space", "\uEDA2", "Old files that nobody needs, and what is biggest", "Biggest files and folders", p => AppPages.Part(p, 2)),
            new SetSub("apps", "Default apps", "\uE8E5", "Which app opens your links, music and pictures", "", SetPages.Usually),
            new SetSub("apps", "Optional features", "\uE710", "Extra parts of Windows, such as Sandbox and Linux", "", SetPages.FeaturePage),
            new SetSub("apps", "", "", "", "Text files,Picture files", HaloKinds.Row),
            new SetSub("apps", "", "", "", "Startup apps", SetPages.Boot),
            new SetSub("apps", "", "", "", "Where your apps open", AppKeep.Door),
            new SetSub("gaming", "", "", "", "Game Mode,Game Bar button,Halo keys in games,Volume bar in games,Record games,Record in the background,Graphics scheduling", SetPages.Gaming),
            new SetSub("power", "", "", "", "Power mode,Power plan,Turn off the screen,Put the PC to sleep,Optimise," + SetPages.Named("light") + ",Power button,Sleep button on a keyboard,Closing the lid,Hibernate,Fast start-up", SetPages.Power),
            new SetSub("power", "", "", "", "Switch to power saving by itself,Dim the screens while away,Brightness in power saving,Lighter while you share your screen", IdleSaver.Rows),
            new SetSub("power", "", "", "", "Laptop mode", SetPages.LaptopCard),
            new SetSub("power", "Details of the power plan", "\uE945", "Every setting of the plan, the battery and what uses energy", "Energy use,Battery", SetPages.PlanPage),

            new SetSub("privacy", "", "", "", "Virus protection,Firewall,Permission questions", SetPages.ShieldCard),
            new SetSub("privacy", "Windows Security", "\uEA18", "Scan now, and how well this PC is protected", "Account protection", SetPages.SecurityPage),
            new SetSub("privacy", "Microphone", "\uE720", "Which apps may listen", "", p => SetPages.Allow(p, "Microphone", "microphone", "\uE720", "listen", "privacy-microphone")),
            new SetSub("privacy", "Camera", "\uE722", "Which apps may use the camera", "", p => SetPages.Allow(p, "Camera", "webcam", "\uE722", "use the camera", "privacy-webcam")),
            new SetSub("privacy", "Location", "\uE707", "Which apps may know where you are", "", p => SetPages.Allow(p, "Location", "location", "\uE707", "know where you are", "privacy-location")),
            new SetSub("privacy", "Other permissions", "\uE8F1", "Contacts, calendar, pictures and more", string.Join(",", SetPages.Others.Where((x, i) => i % 3 == 0)) + ",Online speech recognition,Learn from what I type and write", SetPages.MorePermissions),
            new SetSub("privacy", "Traces", "\uE81C", "What Windows keeps about your use", "Clipboard history of Windows,Advertising ID,Tips based on your use,Remember which apps you start,Tell websites your languages", SetPages.Traces),
            new SetSub("time", "", "", "", "Clock,Date,Week starts on,Keyboard layouts,Display language,Numbers and dates as in,Time zone,Set the clock right", SetPages.Clock),
            new SetSub("time", "Calendar and dates", "\uE787", "Holidays, birthdays and your own calendar under the clock", "Show it under the calendar,Tell me about dates,Which day,From what time,Before an appointment,Connect a calendar,Add your own," + string.Join(",", Dates.All.Select(d => d.Name.Replace(",", ", ").Replace("  ", " "))), DatesPage.Page),
            new SetSub("time", "Language", "\uE774", "The language of Halo and of Windows", "Same language as Windows,Language of Halo,Language of Windows", Lang.Page),
            new SetSub("time", "Languages and keyboards", "\uE765", "What you type with, and in which order", "Add a language or keyboard", SetPages.KeyboardPage),
            new SetSub("access", "", "", "", "Find the pointer with Ctrl,Text cursor,Underline shortcut letters,Motion in Windows,Keep messages on screen,Sticky keys,Sticky keys by pressing Shift five times,Beep for Caps Lock,Filter keys,Magnifier,Keyboard on the screen,Narrator,Other accessibility settings", SetPages.Easier),
            new SetSub("access", "Contrast and colours", "\uE790", "High contrast, colour filters and captions", "High contrast,Colour filter,Live captions", SetPages.SeePage),
            new SetSub("account", "", "", "", "Name in Halo", SetPages.Person),
            new SetSub("account", "Your picture", "\uE722", "Windows shows it when you sign in", "Picture", SetPages.PicturePage),
            new SetSub("account", "Sign-in options", "\uE8D7", "The ways to get into this PC", "PIN,Password", SetPages.SignInPage),
            new SetSub("account", "Other users", "\uE716", "Who else has an account on this PC", "", SetPages.PeoplePage),

            new SetSub("update", "", "", "", "Updates,Halo,Status,Update notifications,What is new,Last check,Last installed,Paused until,History", SetPages.Updates),
            new SetSub("system", "", "", "", "Name,Processor,Graphics card,Memory,System,Built on,Running for,Storage,Size of Downloads,Recycle bin,Rename this PC", SetPages.System),
            new SetSub("system", "Recovery", "\uE777", "Go back, repair or start over", "Reset this PC,Restart into the repair options", SetPages.RepairPage),
            new SetSub("setup", "Get apps", "\uE896", "Ready-made sets, or one at a time", "Install step by step,Find an app,Kind of app,Home,Gaming,School,Work,Creative,Developer,Private", SetPages.GetApps),
            new SetSub("setup", "Parts of Halo", "\uE73A", "Switch off what you do not like, or turn everything back on", "Turn everything back on," + SetPages.Named(SetPages.Loose), SetPages.Features),
            new SetSub("setup", "Starting and stopping", "\uE7E8", "What happens when the PC starts and stops", "Start with the PC,Greeting after sign-in,Quit Halo," + SetPages.Named("farewell"), SetPages.Starting),
            new SetSub("setup", "Set up again", "\uE9E9", "The setup screen once more, or a clean start", "The whole setup screen,Keep this PC or wipe it", SetPages.SetupAgain),
            new SetSub("setup", "Uninstall Halo", "\uE74D", "Take Halo off this PC. Windows gets its own desktop back", "Halo\u2019s own folder", LeavePage.Show),
            new SetSub("guide", "", "", "", "Learn by doing,Guide in its own window", SetPages.GuideTop) };

        static SetTable() { foreach (GuideChapter c in GuideText.All) { GuideChapter me = c; All.Add(new SetSub("guide", c.Name, c.Glyph, c.Intro, "", p => SetPages.Chapter(p, me))); } }

        // Pages and rows that have another place or name now. Old links, and links from the rest of Halo, keep working.
        static readonly string[] old = {
            "look/Top bar", "halo,top bar,topbar", "look/Dock", "dock,taskbar", "look/Themes", "themes,thema,theme,living looks", "look/Colours", "colors,colours", "look/Lock screen", "lockscreen,lock screen,lock", "look/Fonts", "fonts",
            "power/Optimise", "tuning,performance,optimise,optimize,prestaties", "setup/Uninstall Halo", "uninstall,remove halo,halo verwijderen,deinstalleren", "sound/Sound effects", "sounds,keyboard sounds,keysounds,toetsgeluiden", "setup/Parts of Halo", "features,parts", "system/Storage", "storage,storagesense", "input/Repeat delay", "keyboard", "input/Pointer speed", "mouse", "apps/Startup apps", "startup,startupapps", "setup/Get apps", "installer" };
        static readonly string[] renamed = { "Quiet", "Do not disturb", "Living looks", "Themes", "Themes and colours", "Colours", "Theme", "Ready-made colours", "Remove what came with Windows", "Apps that came with Windows", "Remove an app", "Installed apps", "Clean up files", "Free up space", "Free space", "Free up space", "Run setup again", "The whole setup screen", "Choose your colours", "Ready-made colours", "Choose the animations", "Motion", "Choose the parts", "Turn everything back on", "Features", "Turn everything back on", "Features ", "Turn everything back on", "Refresh rate and HDR", "Refresh rate", "Graphics per app", "Graphics", "Add or remove a font", "Fonts", "Keyboard and mouse sound effects", "Sound when you type", "Films and series", "Find an app", "Feature: Workspaces", "Workspaces" };

        public static IEnumerable<SetSub> Of(string page) { return All.Where(x => x.Page == page); }
        public static SetSub Part(string page, string name) { return name == null ? null : All.FirstOrDefault(x => x.Page == page && x.Called(name)); }
        // Where a page and a row are now. Never null; an unknown page is the start page.
        public static SetStop Find(string id, string row)
        {
            string s = (id ?? "").Trim().ToLowerInvariant(); if (row != null) { row = row.Trim(); if (row == "") row = null; } if (row != null) { int r = Array.IndexOf(renamed, row); if (r >= 0 && r % 2 == 0) row = renamed[r + 1]; }
            string page = SetView.Find(s) != null ? s : null; if (page == null) for (int i = 0; i < old.Length; i += 2) if (old[i + 1].Split(',').Contains(s)) { int cut = old[i].IndexOf('/'); page = old[i].Substring(0, cut); if (row == null) row = old[i].Substring(cut + 1); break; }
            if (page == null) page = SetView.Named(s); if (page == "") page = "home"; if (row == null) return new SetStop { Page = page };
            // PartDefs with a row of their own are found under that row
            if (row.StartsWith("Feature: ", StringComparison.Ordinal)) { PartDef d = Parts.All.FirstOrDefault(x => row == "Feature: " + x.Name); if (d != null && d.See != null) { int cut = d.See.IndexOf('/'); return Find(d.See.Substring(0, cut), d.See.Substring(cut + 1)); } }
            return On(Of(page), row) ?? On(All, row) ?? new SetStop { Page = page, Row = row, Known = false };
        }
        static SetStop On(IEnumerable<SetSub> l, string row)
        {
            foreach (SetSub x in l) if (x.Called(row)) return new SetStop { Page = x.Page, Part = x.Name }; foreach (SetSub x in l) if (x.Has(row)) return new SetStop { Page = x.Page, Part = x.Name == "" ? null : x.Name, Row = x.Rows.First(y => string.Equals(y, row, StringComparison.OrdinalIgnoreCase)) }; return null;
        }
    }

    // A row that unfolds more rows below itself, in the same card.
    class SetFold : StackPanel
    {
        public readonly SetLine Head; readonly StackPanel body = new StackPanel { Visibility = Visibility.Collapsed }; string more; readonly TextBlock arrow = SetPaint.Icon("\uE70D", 11, Ui.B(205, 255, 255, 255)); public bool Opened { get; private set; } public Action OnOpen;
        public SetFold(string glyph, string title, string sub, params UIElement[] rows) { Head = new SetLine(glyph, title, sub, arrow) { Tap = Flip, Focusable = true }; Children.Add(Head); Children.Add(body); Fill(rows); }
        // The rest of a long list: the button stands below what it shows, and then closes it again.
        static SetFold Rest(List<UIElement> l) { string t = "Show " + l.Count + " more"; var f = new SetFold(null, t, null, l.ToArray()) { more = t }; f.Head.MinHeight = 44; f.Children.Remove(f.Head); f.Children.Add(new Border { Height = 1, Background = SetPaint.Hair, Margin = new Thickness(16, 0, 16, 0), Visibility = Visibility.Collapsed }); f.Children.Add(f.Head); return f; }
        static bool Last(UIElement e) { var l = e as SetLine; return l != null && l.Title.Text == "Look again"; }   // a button at the end of a list is no part of it: it stays in sight
        const int Few = 7;   // a longer list shows this many, and the rest under one more drop-down
        public void Fill(IEnumerable<UIElement> rows) { body.Children.Clear(); var all = rows.Where(x => x != null).ToList(); var ends = all.Where(Last).ToList(); all = all.Except(ends).ToList(); if (all.Count > Few + 2) { SetFold rest = Rest(all.Skip(Few).ToList()); all = all.Take(Few).ToList(); all.Add(rest); } all.AddRange(ends); rows = all; foreach (UIElement e in rows) { if (e == null) continue; var f = e as FrameworkElement; if (f == null || !Equals(f.Tag, "joined")) body.Children.Add(new Border { Height = 1, Background = SetPaint.Hair, Margin = new Thickness(16, 0, 16, 0) }); body.Children.Add(e); } }
        internal IEnumerable<SetFold> Folds { get { return body.Children.OfType<SetFold>(); } }
        public IEnumerable<SetLine> Inside { get { foreach (UIElement e in body.Children) { var l = e as SetLine; if (l != null) yield return l; var f = e as SetFold; if (f == null) continue; yield return f.Head; foreach (SetLine x in f.Inside) yield return x; } } }
        void Flip() { Open(!Opened); }
        public void Open(bool on) { if (on == Opened) return; Opened = on; arrow.Text = on ? "\uE70E" : "\uE70D"; body.Visibility = on ? Visibility.Visible : Visibility.Collapsed; if (more != null) { Head.Title.Text = on ? "Show less" : more; Children[1].Visibility = body.Visibility; if (!on) Dispatcher.BeginInvoke(new Action(Head.BringIntoView), System.Windows.Threading.DispatcherPriority.Loaded); } if (on) { SetMo.Enter(body, -6, 0); if (OnOpen != null) OnOpen(); } }
    }
}

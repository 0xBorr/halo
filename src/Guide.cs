using System; using System.Collections.Generic; using System.Linq; using System.Runtime.InteropServices; using System.Windows; using System.Windows.Controls; using System.Windows.Input; using System.Windows.Interop; using System.Windows.Media; using System.Windows.Threading;
using Edge = System.Windows.Controls.Dock;
namespace Halo
{
    // "Where is everything": one window that explains Halo in short plain lines, with buttons that open the thing itself.
    public static class Guide
    {
        static GuideWindow open;
        public static void Open() { Open(null); }
        public static void Open(string chapter)
        {
            try
            {
                if (Flyout.Open != null) Flyout.Open.Shut(); if (App.Preview) return; if (open != null && open.Dead) open = null; if (open != null) { if (chapter != null) open.View.Go(chapter); open.Front(); return; }
                var w = new GuideWindow(); open = w; w.Closed += delegate { if (open == w) open = null; }; w.View.Go(chapter ?? "start"); w.Begin();
            }
            catch (Exception e)
            {
                // Never keep a window that did not appear, or the guide would not open any more. The same chapters stand in the settings.
                Log.Write("guide: " + e); GuideWindow w = open; open = null; try { if (w != null) w.Close(); } catch (Exception) { } SettingsHub.Open("guide");
            }
        }
        internal static readonly StartTerm Term = new StartTerm("Guide", new[] { "gids", "uitleg", "help", "handleiding", "sneltoetsen", "shortcuts", "where is everything", "waar is alles", "hoe werkt", "manual", "keyboard shortcuts" });
    }

    class GuideItem
    {
        public string Glyph, Name, Text, Words = "", Button; public Action Go; public string Keys; public GuideKey Key;
        public GuideItem(string glyph, string name, string text, string words, string button, Action go) { Glyph = glyph; Name = name; Text = text; Words = words ?? ""; Button = button; Go = go; }
    }
    class GuideKey { public string Keys, Text, Do, Words; public uint Vk; public bool Win, Shift, Ctrl; }   // Do: what Halo's keyboard brain answers, so a test can check every line
    class GuideChapter { public string Id, Name, Intro, Glyph; public GuideItem[] Items; }

    static class GuideText
    {
        static GuideKey K(string keys, string text, string act, uint vk, bool shift, bool ctrl, string words) { return new GuideKey { Keys = keys, Text = text, Do = act, Vk = vk, Win = keys.StartsWith("Win"), Shift = shift, Ctrl = ctrl, Words = words }; }
        const string L = "\uE76B", R = "\uE76C", U = "\uE70E", D = "\uE70D";
        // Every combination Halo's keyboard brain (Tiles.cs) knows.
        public static List<GuideKey> Keys()
        {
            bool tile = Config.Now.Tiling; return new List<GuideKey> {
                K("Win", "Search and start apps", "start", 0, false, false, "zoeken starten"), K("Win|Space", "Search and start apps", "launcher", 0x20, false, false, "zoeken"), K("Win|E", "Files", "files", 0x45, false, false, "bestanden verkenner"), K("Win|I", "Settings", "settings", 0x49, false, false, "instellingen"), K("Win|A", "Quick tools", "quick", 0x41, false, false, "snel"), K("Win|N", "Notifications", "notify", 0x4E, false, false, "meldingen"), K("Win|R", "Run box", "run", 0x52, false, false, "uitvoeren"), K("Win|X", "Power menu", "power", 0x58, false, false, "afsluiten"), K("Win|Enter", "Terminal", "terminal", 0x0D, false, false, "opdrachtprompt"),
                K("Ctrl|Esc", "Search and start apps", "start", 0x1B, false, true, "zoeken"), K("Win|.", "Emoji and signs", "emoji", 0xBE, false, false, "smiley tekens symbolen"), K("Win|B", "Background apps", "tray", 0x42, false, false, "systeemvak"), K("Win|Ctrl|V", "Sound panel", "sounds", 0x56, false, true, "geluid volume"), K("Win|V", "What you copied before", "clips", 0x56, false, false, "klembord kopieren plakken"), K("Win|P", "Choose which screens to use", "project", 0x50, false, false, "scherm beamer"), K("Win|K", "Speakers and Bluetooth", "devices", 0x4B, false, false, "apparaten bluetooth"), K("Win|U", "Easier to see, hear and type", "access", 0x55, false, false, "toegankelijkheid"), K("Win|Pause", "About this PC", "about", 0x13, false, false, "over deze pc specificaties"), K("Win|F1", "This guide", "guide", 0x70, false, false, "gids hulp"),
                K("Win|Shift|S", "Screenshot", "snip", 0x53, true, false, "schermafbeelding knippen"), K("Print Screen", "Screenshot", "snip", 0x2C, false, false, "schermafbeelding"), K("Ctrl|Shift|Esc", "Task Manager", "tasks", 0x1B, true, true, "taakbeheer"),
                K("Win|1 - 9", "Go to a workspace", "space", 0x32, false, false, "werkblad bureaublad"), K("Win|Shift|1 - 9", "Send the window to a workspace", "send", 0x32, true, false, "werkblad verplaatsen"), K("Win|Ctrl|" + L, "Previous workspace", "prev", 0x25, false, true, "vorige"), K("Win|Ctrl|" + R, "Next workspace", "next", 0x27, false, true, "volgende"), K("Win|Tab", "Overview of all workspaces", "overview", 0x09, false, false, "overzicht"), K("Win|W", "Overview of all workspaces", "overview", 0x57, false, false, "overzicht"),
                K("Win|Arrows", tile ? "Go to the window on that side" : "Put the window on a side", "focus", 0x25, false, false, "pijltjes venster helft"), K("Win|Shift|Arrows", tile ? "Swap two windows" : "Move the window to the other monitor", "swap", 0x27, true, false, "pijltjes monitor"), K("Win|F", "Maximise", "max", 0x46, false, false, "groot maximaliseren"), K("Win|Q", "Close the window", "close", 0x51, false, false, "sluiten"), K("Win|J", tile ? "Change the layout" : "Choose a place for the window", "layout", 0x4A, false, false, "indeling"), K("Win|Shift|T", tile ? "Tiling off" : "Tiling on", "tiling", 0x54, true, false, "tegels") }.Concat(!tile ? new GuideKey[0] : new[] { K("Win|T", "Let this window float", "float", 0x54, false, false, "zweven"), K("Win|Ctrl|" + U, "Main window bigger", "grow", 0x26, false, true, "groter"), K("Win|Ctrl|" + D, "Main window smaller", "shrink", 0x28, false, true, "kleiner") }).ToList();
        }
        static Bar Here { get { return App.BarHere(); } } static int Right(Bar b, double back) { return b.M.Full.R - b.Px(back); }
        static Action Set(string page, string row) { return () => SettingsHub.Open(page, row); }
        static Action With(Action<Bar> a) { return () => { Bar b = Here; if (b != null) a(b); }; }
        static GuideItem I(string glyph, string name, string text, string words, string button, Action go) { return new GuideItem(glyph, name, text, words, button, go); }
        static GuideItem I(string glyph, string name, string text, string words) { return new GuideItem(glyph, name, text, words, null, null); }

        public static readonly GuideChapter[] All = {
            new GuideChapter { Id = "start", Name = "Start here", Glyph = "\uE734", Intro = "Three places are enough to find everything: the Halo button, the search and the settings.", Items = new[] {
                I("\uE768", "Learn by doing", "A small card shows which key or button to press, and goes on when you did it. Two minutes.", "tour rondleiding oefenen interactief play", "Start", Tour.Open),
                I("\uEA3A", "The Halo button", "The ring at the left of the top bar. Files, settings, the task manager, and the buttons to lock, sleep, restart and shut down.", "logo menu afsluiten shut down restart ring knop", "Show me", With(b => Panels.Home(b))),
                I("\uE721", "Search", "Press the Windows key and type. Apps, settings and sums, all in one place.", "windows key toets zoeken start apps", "Show me", With(b => StartMenu.Toggle(b.M))),
                I("\uE713", "Settings", "Press Win + I. Start typing at once: the closest match stands on top and Enter opens it.", "instellingen", "Show me", Set("", null)),
                I("\uE73A", "Switch off what you do not like", "Almost every part of Halo has a switch. One button turns everything back on.", "uitzetten features onderdelen off", "Show me", Set("setup", "Parts of Halo")) } },
            new GuideChapter { Id = "style", Name = "Make it yours", Glyph = "\uE771", Intro = "A style sets everything at once. After that each part can still be changed on its own.", Items = new[] {
                I("\uE945", "Themes that move", "Liquid Glass, Halo Light, Silk, Orbit, Starlight and more. They stand still in games, on battery saver and while you share your screen.", "thema glas liquid living bewegend", "Show me", Set("look", "Themes")),
                I("\uE771", "Eight styles", "Halo, macOS, Windows 11, Windows 10, Ubuntu, Hyprland, Zen and Cockpit. Point at one to see it; one button brings the old one back.", "stijl thema macos ubuntu hyprland windows", "Show me", Set("look", "Style")),
                I("\uE790", "Colours", "An accent, a colour for the glass, and how clear it is. Keep your own mix under a name.", "kleuren thema accent glas", "Show me", Set("look", "Colours")),
                I("\uE90E", "The bar", "At the top, or at the bottom as a taskbar. Choose what stands in it.", "balk taskbar onder boven", "Show me", Set("look", "Top bar")),
                I("\uE75B", "The dock", "At the bottom, at the left edge, or in the bar. Always there, or only when you need it.", "dock links zijkant", "Show me", Set("look", "Dock")),
                I("\uE7C4", "Tiles", "Windows lay themselves side by side. Hyprland style does this for you.", "tegels tiling", "Show me", Set("tiling", null)),
                I("\uE8D2", "Letters and pointer", "Halo\u2019s letters, and the arrow of your mouse.", "lettertype cursor", "Show me", Set("look", "Fonts")) } },
            new GuideChapter { Id = "bar", Name = "Top bar", Glyph = "\uE90E", Intro = "From left to right. Click a thing to open it.", Items = new[] {
                I("\uE8A9", "Workspaces", "The dots at the left. Each is a desktop of its own. Click one, or scroll over them. You can switch them off.", "werkbladen bureaubladen dots", "Settings", Set("tiling", "Workspaces")),
                I("\uE787", "Clock", "The month with holidays and your own dates, the weather, and the player while music is on. Choose a day and press the plus to add something.", "klok kalender datum agenda calendar", "Show me", With(b => Panels.Calendar(b))),
                I("\uE8D6", "Song", "Stands beside the clock while music plays. Click it to go to the music app.", "muziek liedje spotify"),
                I("\uE753", "Weather", "The coming days, and news from around your city. The first time it asks for your city right there.", "weer nieuws regen news forecast", "Choose a city", Set("look", "Weather city")),
                I("\uF0E2", "Window layout", "How windows share the screen, and tiling on or off.", "indeling tegels tiling", "Show me", With(b => LayoutPanel.Toggle(b, Right(b, 300)))),
                I("\uE70E", "Background apps", "The small icons that Windows keeps beside its clock.", "tray systeemvak pictogrammen achtergrond", "Show me", With(b => TrayPanel.Toggle(b, Right(b, 260)))),
                I("\uE767", "Sound", "Choose your speakers and microphone, and the volume of your music and every app. Scroll over it for the volume, right-click to mute.", "geluid volume dempen mute", "Show me", With(b => AudioPanel.Toggle(b, Right(b, 200)))),
                I("\uE702", "Bluetooth", "Pair a device once, then connect and disconnect it with one button.", "bluetooth koptelefoon koppelen verbinden", "Settings", Set("bluetooth", null)),
                I("\uE774", "Network", "Wi-Fi and your connection.", "netwerk internet wifi", "Show me", With(b => NetPanel.Toggle(b, Right(b, 150)))),
                I("\uE713", "Quick settings", "Network, Bluetooth, quiet, dark mode, brightness, sound and the power mode. A filled circle is on. Click switches, right-click opens the settings of it.", "snelle instellingen helderheid brightness donker", "Show me", With(b => QuickSettings.Toggle(b, Right(b, 110)))),
                I("\uE7C2", "Arrange it yourself", "Right-click an empty place in the bar. Click a part to switch it on or off, right-click it for its settings, or drag it to another place.", "schikken aanpassen topbar rechtermuisknop arrange", "Show me", With(b => BarPanel.Toggle(b, Right(b, 400), 0))),
                I("\uE83F", "Battery", "On a laptop: how full it is, and if it charges. On battery Halo does less by itself.", "batterij accu laptop opladen", "Settings", Set("power", "Laptop mode")),
                I("\uEA8F", "Bell", "Everything your apps told you.", "bel meldingen", "Show me", With(b => NotifyCenter.Toggle(b))) } },
            new GuideChapter { Id = "dock", Name = "Dock", Glyph = "\uE75B", Intro = "Your apps at the bottom of the screen. Click to open an app or go to it.", Items = new[] {
                I("\uE7C4", "Previews", "Rest on an app to see its windows, also the minimised ones. The cross closes one.", "voorbeeld vensters sluiten", "Settings", Set("look", "Window previews")),
                I("\uE718", "Keep an app in the dock", "Open the app, right-click its icon and choose Keep in dock. Remove from dock is in the same place.", "vastmaken pin losmaken"),
                I("\uE710", "One more window", "Click an icon with the middle mouse button, or right-click it and choose New window.", "nieuw venster middle"),
                I("\uE7E8", "Close or quit an app", "Right-click its icon. Close shuts the windows. Quit completely stops the program at once, also apps that hide beside the clock. What you did not save is lost.", "sluiten afsluiten quit discord"),
                I("\uE7F4", "On every screen", "Each screen has its own dock, with smaller icons on an upright or small screen.", "schermen monitor tweede", "Settings", Set("look", "Dock on every screen")),
                I("\uE7C2", "Change the order", "Drag an icon that you keep in the dock to another place.", "volgorde slepen"),
                I("\uE740", "Size and hiding", "Make it bigger or smaller, or let it hide until you move to the bottom edge.", "grootte verbergen groter kleiner", "Settings", Set("look", "Dock size")) } },
            new GuideChapter { Id = "search", Name = "Search", Glyph = "\uE721", Intro = "Press the Windows key and start typing. The best match stands on top and Enter opens it.", Items = new[] {
                I("\uE71D", "Apps", "Type a part of the name. Right-click an app for more choices.", "programma apps starten", "Show me", With(b => StartMenu.Toggle(b.M))),
                I("\uE713", "Settings", "Type what you want to change, in English or Dutch: volume, scherm, printer.", "instellingen"),
                I("\uE8EF", "Sums", "Type 12*8 and press Enter to copy the answer.", "rekenen som rekenmachine calculator"),
                I("\uE8B7", "Files and commands", "Your files and folders by name, and commands such as cmd or regedit.", "bestanden mappen verkenner opdracht cmd"),
                I("\uE737", "Open windows", "Windows that are open show up by their title.", "vensters"),
                I("\uE774", "The web", "The last line searches the web for what you typed. A web address can be opened too.", "internet website") } },
            new GuideChapter { Id = "windows", Name = "Windows and snapping", Glyph = "\uE7C4", Intro = "Give a window a place by dragging it, or with the keyboard.", Items = new[] {
                I("\uE8A7", "Drag to a place", "Drag a window to the top for the board with places, or to a side for half of the screen.", "slepen snap helft indeling naast elkaar", "Settings", Set("tiling", "Places for windows")),
                I("\uE7C2", "Move from anywhere", "Hold the Windows key and drag a window with the left mouse button. The right button makes it bigger or smaller.", "verplaatsen formaat resize"),
                I("\uE8A9", "Alt + Tab", "Hold Alt and press Tab to go through your windows. Works in games too.", "wisselen switch venster"),
                I("\uE80A", "Tiling", "All windows share the screen by themselves. Win + Shift + T switches it on and off.", "tegels automatisch", "Settings", Set("tiling", "Tile windows")),
                I("\uE81E", "Overview", "All workspaces side by side.", "overzicht werkbladen", "Show me", () => Overview.Toggle()),
                I("\uE8B0", "The desktop", "Right-click it for Halo\u2019s menu, also on an icon. Pull a box to choose several icons.", "bureaublad rechtermuisknop selecteren iconen"),
                I("\uE7C4", "While you drag", "The window becomes see-through with a border around it, so you see what is behind.", "slepen doorzichtig", "Settings", Set("tiling", null)),
                I("\uE777", "Where you left them", "Apps open at the same place, size and screen as last time. After starting the PC, Halo can open your last apps again.", "plek onthouden vensterpositie sessie herstellen", "Settings", Set("tiling", "Apps open where you left them")),
                I("\uE945", "Window motion", "How windows open, close and minimise.", "animatie genie", "Settings", Set("look", "Opening and minimising")) } },
            new GuideChapter { Id = "music", Name = "Music", Glyph = "\uE8D6", Intro = "The song you play is always near the clock.", Items = new[] {
                I("\uE8D6", "The player", "Click the clock. Cover, play and pause, next, and the place in the song.", "speler liedje pauze", "Show me", With(b => Panels.Calendar(b))),
                I("\uE767", "Volume of only your music", "The slider under the song changes just the music app. It is there as soon as the app makes a sound.", "volume mixer spotify zachter harder geluid", "Settings", Set("sound", "Volume of your music")),
                I("\uE93C", "Card for a new song", "Appears for a moment at the top when the next song starts.", "melding nieuw liedje popup", "Settings", Set("sound", "Announce new songs")),
                I("\uE7F6", "DJ", "Starts Spotify\u2019s own DJ without opening Spotify. For Premium.", "dj spotify"),
                I("\uE71D", "Which apps are music", "Only these count, so a video never takes over the bar.", "muziek apps", "Settings", Set("sound", "Music apps")),
                I("\uE765", "Sound effects", "For typing, clicks, notifications and Halo itself. You find them on the Sound page.", "toetsgeluid typen clicky", "Settings", Set("sound", "Sound when you type")) } },
            new GuideChapter { Id = "notify", Name = "Notifications", Glyph = "\uEA8F", Intro = "They wait under the bell at the right of the top bar.", Items = new[] {
                I("\uEA8F", "The list", "Click the bell or press Win + N.", "meldingen bel", "Show me", With(b => NotifyCenter.Toggle(b))),
                I("\uE708", "Quiet", "No Halo pop-ups and no ringing bell. Everything still waits in the list.", "stil niet storen do not disturb", "Settings", Set("notify", "Do not disturb")),
                I("\uE7F4", "Halo pop-ups", "Show new ones in Halo\u2019s style, instead of the ones from Windows.", "popup toast", "Settings", Set("notify", "Halo pop-ups")),
                I("\uE8D6", "Sound", "Switch on Halo\u2019s own notification sound. It starts with Wood.", "geluid melding wood hout", "Settings", Set("sound", "Notification sound")),
                I("\uE71D", "Per app", "Choose which apps may tell you something.", "per app uitzetten", "Settings", Set("notify", null)) } },
            new GuideChapter { Id = "settings", Name = "Settings", Glyph = "\uE713", Intro = "Windows and Halo in one window. Most things work at once.", Items = new[] {
                I("\uE721", "Search a setting", "Just start typing. The closest match stands on top, Enter opens it and lights up the line.", "zoeken", "Show me", Set("", null)),
                I("\uE72B", "Back and forward", "The arrows at the top, Alt with an arrow key, or the side buttons of your mouse.", "terug vooruit"),
                I("\uE771", "Personalise", "Themes, colours, borders, fonts, mouse pointers, explanations, top bar, dock and lock screen, all in one place.", "thema lettertype cursor kleuren uiterlijk", "Show me", Set("look", null)),
                I("\uE774", "Network", "Choose a Wi-Fi network, your addresses, DNS and VPN.", "wifi dns vpn netwerk", "Show me", Set("network", null)),
                I("\uEA18", "Security", "How well this PC is protected, and scanning for viruses.", "beveiliging virus defender", "Show me", Set("privacy", "Windows Security")),
                I("\uE895", "Updates", "New versions of Halo and Windows, with what changed. Halo tells you when there is a new one.", "bijwerken nieuw versie", "Show me", Set("update", null)),
                I("\uE72E", "Lock screen", "What it shows, and when it starts by itself. It stays until you press a key or click.", "vergrendelscherm", "Show me", Set("look", "Living lock screen")) } },
            new GuideChapter { Id = "tasks", Name = "Task manager", Glyph = "\uE9D9", Intro = "See what runs, and stop what hangs. Ctrl + Shift + Esc opens it.", Items = new[] {
                I("\uE8FD", "Processes", "Every app with its use of the processor, memory and graphics card.", "taakbeheer programma stoppen vastgelopen", "Show me", () => TaskHub.Open("processes")),
                I("\uE9D9", "Performance", "Graphs of what the PC is doing.", "prestaties grafiek", "Show me", () => TaskHub.Open("performance")),
                I("\uE7E8", "Startup apps", "Choose what starts together with Windows.", "opstarten startup", "Show me", () => TaskHub.Open("startup")),
                I("\uEC4A", "Optimise", "Clean up and make the PC a little lighter.", "opruimen sneller", "Show me", () => TaskHub.Open("optimise")) } },
            new GuideChapter { Id = "files", Name = "Files and own apps", Glyph = "\uE8B7", Intro = "Small apps that belong to Halo. Under Settings, Install and setup you can choose the ones from Windows instead.", Items = new[] {
                I("\uE8B7", "Files", "Your folders, with tabs: Ctrl + T opens one, Ctrl + W closes it.", "bestanden verkenner explorer mappen", "Show me", () => Files.Open(null)),
                I("\uE734", "Favourites and recent", "On the first page of Files. Right-click a file or folder to make it a favourite.", "favorieten recent"),
                I("\uE756", "Commands in Files", "Type cmd, powershell or another command in the path bar; it starts in that folder.", "cmd opdracht"),
                I("\uE70B", "Notes", "Checks your spelling, searches with Ctrl + F, saves as text, and folds its list away.", "kladblok notities spelling"),
                I("\uE790", "Paint", "Open Paint with the search.", "tekenen"),
                I("\uE8EF", "Calculator", "Open Calculator with the search.", "rekenmachine"),
                I("\uE8B9", "Photos", "Opens when you open a picture in Files.", "fotos afbeelding"),
                I("\uE7F9", "Screenshots", "Press Print Screen, or Win + Shift + S.", "schermafbeelding knippen snip") } },
            new GuideChapter { Id = "tools", Name = "Tools for the inside", Glyph = "\uE90F", Intro = "Halo's own versions of the tools of Windows. Search for them by name, also by their old one.", Items = new[] {
                I("\uE713", "Control Panel", "Everything that stood in the old one, with a search.", "configuratiescherm", "Show me", () => Tools.Open("control")),
                I("\uE912", "Computer Management", "Services, problems, disks and planned jobs.", "computerbeheer services schijfbeheer", "Show me", () => Tools.Open("management")),
                I("\uE772", "Device Manager", "Every part of this PC, and what does not work on top.", "apparaatbeheer drivers", "Show me", () => Tools.Open("devices")),
                I("\uE946", "System Information", "All about this PC, to read, search and save.", "systeeminfo hardware", "Show me", () => Tools.Open("sysinfo")),
                I("\uE7E8", "System Configuration", "How this PC starts, and safe mode for once.", "msconfig veilige modus", "Show me", () => Tools.Open("sysconfig")),
                I("\uE74C", "Registry Editor", "Makes a copy before every change, so you can go back.", "register regedit", "Show me", () => Tools.Open("registry")) } },
            new GuideChapter { Id = "light", Name = "Lighting", Glyph = "\uE781", Intro = "The lights in and around the PC, when Halo knows them.", Items = new[] {
                I("\uE781", "Colour and effect", "One colour for everything, or an effect such as breathing or a rainbow. It is in the task manager, under Lighting.", "rgb verlichting lampjes kleur led", "Show me", () => TaskHub.Open("lighting")),
                I("\uE950", "What Halo can light", "Some motherboards with their light headers, some graphics cards and Logitech devices. What is not found stays off.", "logitech moederbord videokaart") } },
            new GuideChapter { Id = "power", Name = "Power modes", Glyph = "\uE945", Intro = "Three modes, in quick settings behind the gear in the top bar.", Items = new[] {
                I("\uE8BE", "Power saving", "Its own power plan of Windows: the processor goes to 45% at most, the screens dim, and Halo itself stands still.", "energie zuinig besparen", "Show me", With(b => QuickSettings.Toggle(b, Right(b, 110)))),
                I("\uE9E9", "Balanced", "For every day. Your brightness stays as it is.", "gebalanceerd"),
                I("\uE945", "Performance", "The processor stays at full speed. Your brightness stays as it is.", "prestaties snel gamen"),
                I("\uEC0A", "When you are away", "Halo can save power after some minutes without mouse or keys, and comes back softly as soon as you move. Not during a game or a film.", "weg afwezig idle zuinig", "Settings", Set("power", "Switch to power saving by itself")),
                I("\uE706", "Leave my brightness alone", "Switch off \u201CBrightness follows the power mode\u201D.", "helderheid", "Settings", Set("power", "Brightness follows the power mode")) } },
            new GuideChapter { Id = "keys", Name = "Shortcuts", Glyph = "\uE765", Intro = "All keys of Halo. Point at a line and the keyboard shows how. A line is grey when you switched that part off; the key is for Windows then.", Items = new GuideItem[0] },
            new GuideChapter { Id = "back", Name = "Getting Windows back", Glyph = "\uE7A7", Intro = "Halo sits on top of Windows. You can always step back.", Items = new[] {
                I("\uE711", "For now", "Click the Halo button and choose Quit Halo. The taskbar of Windows returns.", "stoppen afsluiten quit taakbalk", "Show me", With(b => Panels.Home(b))),
                I("\uE756", "Give everything back", "Press Win + R and type \u201Chalo windows\u201D. Windows takes over again and Halo turns itself off.", "halo windows command terug herstellen", "Copy", () => { try { Clipboard.SetDataObject("halo windows", true); } catch (Exception) { } }),
                I("\uE72C", "Come back", "Type \u201Chalo on\u201D and Halo takes over again.", "halo on terug"),
                I("\uE74D", "Remove Halo", "In Settings, or type \u201Chalo uninstall\u201D. It asks first, and then puts Windows back as it was, with what the clean-up changed.", "verwijderen deinstalleren uninstall"),
                I("\uE73A", "Only one thing", "Does one part bother you? Switch just that off and keep the rest.", "uitzetten features", "Show me", Set("setup", "Parts of Halo")) } } };

        public static GuideChapter Find(string id) { return All.FirstOrDefault(c => c.Id == id); }
        // Every word you type must be somewhere in the line.
        public static List<KeyValuePair<GuideChapter, GuideItem>> Search(string s)
        {
            string[] q = StartFind.Fold(s ?? "").Split(new[] { ' ', '+' }, StringSplitOptions.RemoveEmptyEntries); var l = new List<KeyValuePair<GuideChapter, GuideItem>>(); if (q.Length == 0) return l;
            foreach (GuideChapter c in All) foreach (GuideItem i in c.Items.Concat(c.Id == "keys" ? Lines() : new GuideItem[0])) { string all = StartFind.Fold(i.Name + " " + c.Name + " " + i.Text + " " + i.Words); if (q.All(w => all.Contains(w))) l.Add(new KeyValuePair<GuideChapter, GuideItem>(c, i)); }
            return l.OrderBy(x => q.All(w => StartFind.Fold(x.Value.Name).Contains(w)) ? 0 : q.All(w => StartFind.Fold(x.Value.Words).Contains(w)) ? 1 : 2).ToList();
        }
        public static IEnumerable<GuideItem> Lines() { return Keys().Select(k => new GuideItem(null, k.Text, k.Keys.Replace("|", " + "), k.Words + " sneltoetsen shortcuts", null, null) { Keys = k.Keys, Key = k }).Concat(new[] { new GuideItem(null, "Go through your windows", "Alt + Tab", "wisselen sneltoetsen shortcuts", null, null) { Keys = "Alt|Tab" }, new GuideItem(null, "Move a window from anywhere", "Win + drag", "slepen verplaatsen", null, null) { Keys = "Win|Drag" }, new GuideItem(null, "Change its size from anywhere", "Win + drag with the right button", "formaat", null, null) { Keys = "Win|Right drag" } }); }
        public static bool On(GuideItem i) { if (i.Keys == "Alt|Tab") return Parts.On("switcher"); GuideKey k = i.Key; return k == null || (k.Vk == 0 ? Parts.On("search") : k.Win ? Parts.Key(k.Vk, k.Shift, k.Ctrl) : k.Vk == 0x2C ? Parts.On("snip") : Parts.On("tasks")); }
    }

    // A small drawing of the desktop; the part the chapter is about has the accent colour.
    class GuidePicture : FrameworkElement
    {
        readonly string what; public GuidePicture(string id) { what = id; Height = 128; HorizontalAlignment = HorizontalAlignment.Stretch; }
        protected override void OnRender(DrawingContext d)
        {
            double W = ActualWidth, H = ActualHeight, w = Math.Min(W - 16, 250), x = Math.Round((W - w) / 2); if (w < 60) return; Color k = SetPaint.Accent.Color; Brush back = new LinearGradientBrush(Color.FromArgb(70, k.R, k.G, k.B), Color.FromArgb(18, k.R, k.G, k.B), 60), pane = Ui.B(235, 30, 32, 40), dim = Ui.B(64, 255, 255, 255), line = Ui.B(120, 255, 255, 255), hot = SetPaint.Accent, soft = new SolidColorBrush(Color.FromArgb(70, k.R, k.G, k.B)); var rim = new Pen(Ui.B(40, 255, 255, 255), 1); var ring = new Pen(hot, 1.5);
            d.DrawRoundedRectangle(SetPaint.Card, null, new Rect(0, 0, W, H), 10, 10); d.PushTransform(new TranslateTransform(x, 8)); double h = H - 16; d.DrawRoundedRectangle(pane, rim, new Rect(0.5, 0.5, w - 1, h - 1), 7, 7); d.DrawRoundedRectangle(back, null, new Rect(1, 1, w - 2, h - 2), 6, 6);
            Func<string, bool> on = s => s.Split(',').Contains(what); Action<double, double, double, double, Brush, Pen, double> box = (a, b, c, e, f, p, r) => d.DrawRoundedRectangle(f, p, new Rect(a, b, Math.Max(0, c), Math.Max(0, e)), r, r);
            // top bar
            box(5, 5, w - 10, 11, on("bar") ? soft : pane, on("bar") ? ring : null, 3); d.DrawEllipse(on("start,back,bar") ? hot : line, null, new Point(12, 10.5), 3, 3); for (int i = 0; i < 3; i++) box(20 + i * 6, 8.5, 4, 4, i == 0 ? line : dim, null, 2); box(w / 2 - 14, 9, 28, 3, on("music") ? hot : line, null, 1.5); if (on("music")) box(w / 2 - 22, 8, 5, 5, hot, null, 1); for (int i = 0; i < 4; i++) box(w - 46 + i * 9, 8.5, 5, 4, i == 3 && on("notify") || i == 2 && on("power,settings") ? hot : dim, null, 2);
            // dock
            double dw = 96, dx = Math.Round((w - dw) / 2), dy = h - 19; if (!on("keys")) { box(dx, dy, dw, 14, on("dock") ? soft : pane, on("dock") ? ring : null, 4); for (int i = 0; i < 7; i++) box(dx + 6 + i * 12.5, dy + 3 - (on("dock") && i == 3 ? 3 : 0), 8, 8 + (on("dock") && i == 3 ? 3 : 0), on("dock") && i == 3 ? hot : dim, null, 2); }
            Action<double, double, double, double, bool> win = (a, b, c, e, lit) => { box(a, b, c, e, lit ? soft : pane, lit ? ring : rim, 4); for (int i = 0; i < 3; i++) box(a + c - 16 + i * 4.5, b + 4, 2.5, 2.5, line, null, 1.2); }; Action<double, double, double, int> text = (a, b, c, n) => { for (int i = 0; i < n; i++) box(a, b + i * 8, c * (i % 3 == 2 ? 0.6 : i % 2 == 1 ? 0.85 : 1), 3, dim, null, 1.5); };
            double top = 21, low = h - 24, mid = low - top;
            switch (what)
            {
                case "start": box(7, top, 62, mid - 4, pane, ring, 4); text(14, top + 8, 44, 6); win(82, top + 6, w - 100, mid - 16, false); text(92, top + 20, 70, 4); break;
                case "dock": box(w / 2 - 38, dy - 34, 76, 28, pane, ring, 4); box(w / 2 - 33, dy - 29, 31, 18, soft, null, 2); box(w / 2 + 2, dy - 29, 31, 18, dim, null, 2); break;
                case "search": box(w / 2 - 58, top + 4, 116, 14, pane, ring, 5); box(w / 2 - 50, top + 9.5, 44, 3, hot, null, 1.5); box(w / 2 - 58, top + 22, 116, mid - 26, pane, rim, 5); for (int i = 0; i < 4 && 34 + i * 10 < mid - 4; i++) { box(w / 2 - 51, top + 27 + i * 10, 6, 6, i == 0 ? hot : dim, null, 2); box(w / 2 - 40, top + 28.5 + i * 10, 60 - i * 9, 3, i == 0 ? line : dim, null, 1.5); } break;
                case "windows": win(7, top, w / 2 - 10, mid - 4, true); win(w / 2 + 3, top, w / 2 - 10, mid / 2 - 4, false); win(w / 2 + 3, top + mid / 2, w / 2 - 10, mid / 2 - 4, false); break;
                case "music": box(w / 2 - 50, top, 100, mid - 4, pane, ring, 5); box(w / 2 - 42, top + 7, 24, 24, soft, null, 3); text(w / 2 - 12, top + 12, 48, 2); box(w / 2 - 42, top + 40, 84, 3, dim, null, 1.5); box(w / 2 - 42, top + 40, 50, 3, hot, null, 1.5); d.DrawEllipse(Brushes.White, null, new Point(w / 2 + 8, top + 41.5), 3.5, 3.5); break;
                case "notify": for (int i = 0; i < 3; i++) { box(w - 92, top + i * 19, 85, 16, pane, i == 0 ? ring : rim, 4); d.DrawEllipse(i == 0 ? hot : dim, null, new Point(w - 84, top + 8 + i * 19), 3, 3); box(w - 76, top + 4 + i * 19, 46, 3, line, null, 1.5); box(w - 76, top + 9.5 + i * 19, 58, 2.5, dim, null, 1.2); } break;
                case "settings": win(30, top, w - 60, mid - 4, true); text(38, top + 12, 30, 5); for (int i = 0; i < 3; i++) box(84 + i * 24, top + 11, 18, 3, i == 0 ? hot : dim, null, 1.5); for (int i = 0; i < 2; i++) { box(84, top + 21 + i * 15, w - 124, 11, dim, null, 3); box(w - 57, top + 24 + i * 15, 11, 5, hot, null, 2.5); } break;
                case "tools": win(16, top, w - 76, mid - 4, true); win(w - 96, top + 14, 84, mid - 12, false); text(26, top + 14, 60, 4); break;
                case "style": for (int i = 0; i < 4; i++) { double a = 14 + i * (w - 28) / 4, q = (w - 28) / 4 - 6; Color[] c = { k, Color.FromRgb(255, 158, 125), Color.FromRgb(203, 160, 255), Color.FromRgb(111, 221, 176) }; box(a, top + 6, q, mid - 16, new SolidColorBrush(Color.FromArgb(150, c[i].R, c[i].G, c[i].B)), i == 0 ? ring : rim, 5); if (i == 1) box(a + 3, top + 12, 6, mid - 28, pane, null, 2); else box(a + 8, top + mid - 18, q - 16, 6, pane, null, 2); } break;
                case "tasks": case "light": win(30, top, w - 60, mid - 4, true); if (what == "light") { Color[] c = { Color.FromRgb(255, 110, 110), Color.FromRgb(255, 190, 90), Color.FromRgb(120, 220, 140), Color.FromRgb(110, 170, 255), Color.FromRgb(200, 130, 255) }; for (int i = 0; i < 5; i++) d.DrawEllipse(new SolidColorBrush(c[i]), null, new Point(w / 2 - 44 + i * 22, top + mid / 2), 7, 7); } else { double[] v = { 8, 14, 10, 22, 17, 28, 20, 24, 12, 18 }; for (int i = 0; i < 10; i++) box(44 + i * (w - 92) / 10, top + mid - 12 - v[i], 8, v[i], i == 5 ? hot : dim, null, 2); } break;
                case "files": win(30, top, w - 60, mid - 4, true); for (int i = 0; i < 8; i++) { double a = 44 + i % 4 * (w - 88) / 4, b = top + 14 + i / 4 * 21; box(a, b, 9, 5, i == 0 ? hot : dim, null, 1.5); box(a, b + 2.5, 22, 12, i == 0 ? hot : dim, null, 2); } break;
                case "power": box(w - 100, top, 93, mid - 4, pane, ring, 5); for (int i = 0; i < 3; i++) box(w - 93 + i * 27, top + 8, 24, 12, i == 1 ? hot : dim, null, 4); box(w - 93, top + 32, 78, 3, dim, null, 1.5); box(w - 93, top + 32, 40, 3, hot, null, 1.5); d.DrawEllipse(Brushes.White, null, new Point(w - 53, top + 33.5), 3.5, 3.5); break;
                case "keys": double kw = (w - 40) / 11; for (int r = 0; r < 4; r++) for (int i = 0; i < (r == 3 ? 5 : 11 - r % 2); i++) { double a = 20 + (r == 3 ? new[] { 0, 1.4, 2.8, 8.2, 9.6 }[i] * kw : i * kw + r % 2 * kw / 2), ww = r == 3 ? (i == 2 ? 5.2 * kw : 1.2 * kw) : kw - 2; box(a, top + 2 + r * 18, ww, 15, r == 3 && i == 1 || r == 1 && i == 2 ? hot : dim, null, 3); } break;
                case "back": win(30, top + 2, w - 60, mid - 8, false); box(40, top + 16, 8, 3, hot, null, 1.5); box(52, top + 16, 52, 3, line, null, 1.5); box(40, top + 25, 90, 3, dim, null, 1.5); box(40, top + 33, 70, 3, dim, null, 1.5); break;
                default: win(24, top + 6, w - 48, mid - 14, false); text(36, top + 22, w * 0.5, 4); break;
            }
            d.Pop();
        }
    }

    class GuideView : Grid
    {
        const double Bar = 44; public Action OnMinimise, OnMaximise, OnClose; public string Current = "start"; readonly SetField field; readonly StackPanel list = new StackPanel(); readonly Border nav, search, body, glow; readonly TranslateTransform at = new TranslateTransform(); readonly Grid hold = new Grid(), topSearch = new Grid(), navSearch = new Grid(); readonly List<TextBlock> labels = new List<TextBlock>(); readonly List<SetTap> items = new List<SetTap>(); bool narrow; StackPanel page; internal int Rows; KeyBoard board;
        public GuideView()
        {
            SetPaint.Fresh(); ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); ColumnDefinitions.Add(new ColumnDefinition()); RowDefinitions.Add(new RowDefinition { Height = new GridLength(Bar) }); RowDefinitions.Add(new RowDefinition()); Background = Ui.Clear; ClipToBounds = true;
            var brand = Ui.T("Guide", 13, null, true).At(9, 0, 0, 1); labels.Add(brand); keys = new WinKeys(() => { if (OnMinimise != null) OnMinimise(); }, () => { if (OnMaximise != null) OnMaximise(); }, () => { if (OnClose != null) OnClose(); }, Bar); var name = Ui.Row(new Logo(20), brand); name.IsHitTestVisible = false; var front = Ui.Row(keys.Left, name).At(18, 0, 0, 0); SetColumnSpan(front, 2); Children.Add(front);
            var buttons = keys.Right; topRow = new DockPanel(); var top = topRow; Loaded += delegate { Feel.Changed -= Room; Feel.Changed += Room; Room(); }; Unloaded += delegate { Feel.Changed -= Room; }; DockPanel.SetDock(buttons, Edge.Right); top.Children.Add(buttons); top.Children.Add(topSearch); SetColumn(top, 1); Children.Add(top);
            field = new SetField("", "Search the guide", "\uE721", null, false); field.Box.TextChanged += delegate { if (field.Box.Text.Trim() == "") Draw(Current, false); else Find(field.Box.Text); }; search = new Border { Child = field };
            glow = new Border { Height = 36, CornerRadius = new CornerRadius(8), Background = Ui.B(28, 255, 255, 255), VerticalAlignment = VerticalAlignment.Top, RenderTransform = at, Child = new Border { Width = 3, Height = 16, CornerRadius = new CornerRadius(1.5), Background = SetPaint.Accent, HorizontalAlignment = HorizontalAlignment.Left } };
            foreach (GuideChapter c in GuideText.All) { string id = c.Id; var l = Ui.T(c.Name, 13, null, false); labels.Add(l); var box = new Border { Width = 38, Child = SetPaint.Icon(c.Glyph, 15, null) }; DockPanel.SetDock(box, Edge.Left); var row = new DockPanel(); row.Children.Add(box); row.Children.Add(l); var t = new SetTap(row, () => { field.Clear(); Go(id); }, 1, 16) { Height = 36, CornerRadius = new CornerRadius(8), Pushes = false }; items.Add(t); list.Children.Add(t); }
            var stack = new Grid(); stack.Children.Add(glow); stack.Children.Add(list); var side = new DockPanel(); DockPanel.SetDock(navSearch, Edge.Top); side.Children.Add(navSearch); side.Children.Add(new SetScroll(stack)); nav = new Border { Child = side }; SetRow(nav, 1); Children.Add(nav);
            body = new Border { Background = Ui.B(10, 255, 255, 255), CornerRadius = new CornerRadius(12, 0, 0, 0), BorderBrush = SetPaint.Rim, BorderThickness = new Thickness(1, 1, 0, 0), Child = hold }; SetRow(body, 1); SetColumn(body, 1); Children.Add(body); SizeChanged += delegate { Fit(ActualWidth < 700, false); }; Fit(false, true);
        }
        void Fit(bool slim, bool force)
        {
            if (slim == narrow && !force) return; narrow = slim; Room(); nav.Width = slim ? 56 : 226; nav.Padding = slim ? new Thickness(8, 4, 8, 8) : new Thickness(10, 4, 10, 8); foreach (var l in labels) l.Visibility = slim ? Visibility.Collapsed : Visibility.Visible; for (int i = 0; i < items.Count; i++) items[i].ToolTip = slim ? SetPaint.Tip(GuideText.All[i].Name) : null;
            navSearch.Children.Clear(); topSearch.Children.Clear(); (slim ? topSearch : navSearch).Children.Add(search); search.Margin = slim ? new Thickness(0, 0, 4, 0) : new Thickness(0, 0, 0, 10); search.VerticalAlignment = VerticalAlignment.Center; Pad();
        }
        void Pad() { if (page != null) page.Margin = narrow ? new Thickness(14, 16, 14, 24) : new Thickness(28, 22, 28, 32); }
        readonly WinKeys keys; readonly DockPanel topRow; void Room() { topRow.Margin = new Thickness(narrow && WinKeys.AtLeft ? 58 : 0, 0, 0, 0); }
        public void Zoomed(bool on) { keys.Zoomed(on); }
        public bool Caption(Point p) { if (p.Y >= Bar || p.Y < 0) return false; for (var x = InputHitTest(p) as DependencyObject; x != null && x != this; x = VisualTreeHelper.GetParent(x)) if (x is SetTap || x is SetField) return false; return true; }
        public bool Key(Key k, ModifierKeys m)
        {
            if (k == System.Windows.Input.Key.F && m == ModifierKeys.Control || k == System.Windows.Input.Key.F3) { field.Box.Focus(); return true; }
            if (k == System.Windows.Input.Key.Escape) { if (field.Box.Text != "") field.Clear(); else if (OnClose != null) OnClose(); return true; }
            if (m == ModifierKeys.Control && k == System.Windows.Input.Key.Tab) { int i = Array.FindIndex(GuideText.All, c => c.Id == Current); field.Clear(); Go(GuideText.All[(i + 1) % GuideText.All.Length].Id); return true; } return false;
        }
        public void Go(string id) { if (GuideText.Find(id) == null) id = "start"; Draw(id, id != Current); }
        void Draw(string id, bool move)
        {
            if (id == "start") { Home(move); return; }
            Current = id; GuideChapter c = GuideText.Find(id); int n = Array.IndexOf(GuideText.All, c); glow.Opacity = 1; SetMo.To(at, TranslateTransform.YProperty, n * 36, page != null ? 260 : 0, false); var p = New(c.Name, c.Intro); board = null; if (id == "keys") { board = new KeyBoard(Math.Max(300, Math.Min(560, (narrow ? ActualWidth - 60 : ActualWidth - 290) - 40))) { HorizontalAlignment = HorizontalAlignment.Center }; board.Show("Win", "tap"); p.Children.Add(new Border { Child = board, Background = SetPaint.Card, CornerRadius = new CornerRadius(12), Padding = new Thickness(16, 14, 16, 16), Margin = new Thickness(0, 0, 0, 14) }); } else p.Children.Add(new GuidePicture(id) { Margin = new Thickness(0, 0, 0, 14) });
            if (id == "keys") foreach (var g in new[] { new { N = "Open something", F = 0, T = 12 }, new { N = "Workspaces", F = 12, T = 17 }, new { N = "Windows", F = 17, T = 99 } }) { p.Children.Add(Ui.T(g.N, 12.5, Ui.B(200, 255, 255, 255), true).At(2, 4, 0, 8)); p.Children.Add(Card(GuideText.Lines().Skip(g.F).Take(g.T - g.F).Select(Line))); } else p.Children.Add(Card(c.Items.Select(Line)));
            p.Children.Add(Onward(n)); Put(p, move);
        }
        // The first page: what Halo is, the tour, the keys you need, and every chapter with its picture.
        void Home(bool move)
        {
            Current = "start"; board = null; glow.Opacity = 1; SetMo.To(at, TranslateTransform.YProperty, 0, page != null ? 260 : 0, false); Rows = 0; var p = new StackPanel { MaxWidth = 860 };
            var words = Ui.Col(Ui.T("Hello. This is Halo", 26, null, true), SetPaint.Wrap("Three places are enough to find everything: the ring in the bar, the search, and the settings. The rest you learn when you need it.", 13.5, Ui.B(190, 255, 255, 255), false).At(0, 6, 0, 0), Ui.Row(SetTap.Button("Learn by doing", () => Tour.Open(), 1), SetTap.Button("Pick a style", () => SettingsHub.Open("look", "Style"), 0).At(8, 0, 0, 0)).At(0, 14, 0, 0)); words.VerticalAlignment = VerticalAlignment.Center;
            var logo = new Logo(104); logo.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible; DockPanel.SetDock(logo, Edge.Left); var hero = new DockPanel(); hero.Children.Add(logo); hero.Children.Add(words.At(narrow ? 4 : 20, 0, 0, 0)); p.Children.Add(new Border { Child = hero, Padding = new Thickness(20), CornerRadius = new CornerRadius(20), Background = SetHalo.Lit(), BorderBrush = SetHalo.Rim, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 0, 16) });
            var keys = new SetTiles { Least = 150, Gap = 10 }; string[] k = { "Win", "Search anything", "Win|I", "Settings", "Win|A", "Quick tools", "Alt|Tab", "Other window" }; for (int i = 0; i < k.Length; i += 2) { var caps = Panels.Keys(k[i]); caps.HorizontalAlignment = HorizontalAlignment.Left; keys.Children.Add(new Border { Child = Ui.Col(caps, Ui.T(k[i + 1], 13, null, false).At(2, 9, 0, 0)), Padding = new Thickness(14, 12, 14, 12), CornerRadius = new CornerRadius(14), Background = SetPaint.Card, BorderBrush = SetPaint.Rim, BorderThickness = new Thickness(1) }); } p.Children.Add(keys); p.Children.Add(SetHalo.Heading("What do you want to know?"));
            var all = new SetTiles { Least = 238, Gap = 10 }; foreach (GuideChapter c in GuideText.All) { if (c.Id == "start") continue; string id = c.Id; var pic = new GuidePicture(id) { Height = 104, IsHitTestVisible = false }; var name = Ui.Row(SetHalo.Sign(c.Glyph), Ui.T(c.Name, 14, null, true).At(10, 0, 0, 1)); all.Children.Add(new SetTap(Ui.Col(pic, name.At(4, 9, 0, 0), SetPaint.Wrap(c.Intro, 12, Ui.Dim, false).At(4, 6, 4, 2)), () => Go(id), 12, 26) { Padding = new Thickness(8, 8, 8, 10), CornerRadius = new CornerRadius(16), Pushes = false }); Rows++; }
            p.Children.Add(all); p.Children.Add(SetHalo.Heading("Also good to know")); p.Children.Add(Card(GuideText.Find("start").Items.Select(Line))); Put(p, move);
        }
        // Below every chapter: the one before and the one after it.
        UIElement Onward(int n)
        {
            var d = new Grid { Margin = new Thickness(0, 6, 0, 0) }; Func<int, bool, SetTap> way = (i, next) => { GuideChapter c = GuideText.All[i]; var t = Ui.T(c.Name, 13, null, true); var arrow = SetPaint.Icon(next ? "\uE76C" : "\uE76B", 10, SetPaint.Accent); return new SetTap(next ? Ui.Row(t, arrow.At(9, 1, 0, 0)) : Ui.Row(arrow.At(0, 1, 9, 0), t), () => Go(c.Id), 16, 34) { Padding = new Thickness(16, 8, 16, 9), CornerRadius = new CornerRadius(18), HorizontalAlignment = next ? HorizontalAlignment.Right : HorizontalAlignment.Left }; };
            if (n > 0) d.Children.Add(way(n - 1, false)); if (n < GuideText.All.Length - 1) d.Children.Add(way(n + 1, true)); return d;
        }
        internal void Find(string s)
        {
            var l = GuideText.Search(s); glow.Opacity = 0; var p = New(l.Count == 0 ? "Nothing found" : "Results", l.Count == 0 ? "Try another word, or look through the chapters at the left." : null);
            foreach (var g in l.Take(24).GroupBy(x => x.Key)) { string id = g.Key.Id; var head = new SetTap(Ui.Row(Ui.T(g.Key.Name, 12.5, Ui.B(200, 255, 255, 255), true), SetPaint.Icon("\uE76C", 8, Ui.Dim).At(6, 1, 0, 0)), () => { field.Clear(); Go(id); }, 1, 20) { HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(6, 3, 8, 4), Margin = new Thickness(-4, 2, 0, 5) }; p.Children.Add(head); p.Children.Add(Card(g.Select(x => Line(x.Value)))); } Put(p, false);
        }
        StackPanel New(string title, string intro) { Rows = 0; var p = new StackPanel { MaxWidth = 760 }; p.Children.Add(Ui.T(title, 21, null, true).At(2, 0, 0, intro == null ? 12 : 3)); if (intro != null) p.Children.Add(SetPaint.Wrap(intro, 12.5, Ui.Dim, false).At(2, 0, 0, 14)); return p; }
        void Put(StackPanel p, bool move) { page = p; Pad(); hold.Children.Clear(); hold.Children.Add(new SetScroll(p)); if (move && IsVisible) SetMo.Enter(p, 10, 0); }
        static Border Card(IEnumerable<UIElement> rows) { var s = new StackPanel(); foreach (UIElement r in rows) { if (s.Children.Count > 0) s.Children.Add(new Border { Height = 1, Background = SetPaint.Hair, Margin = new Thickness(16, 0, 16, 0) }); s.Children.Add(r); } return new Border { Child = s, Background = SetPaint.Card, BorderBrush = SetPaint.Rim, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Margin = new Thickness(0, 0, 0, 14) }; }
        UIElement Line(GuideItem i)
        {
            Rows++; if (i.Keys != null) { bool on = GuideText.On(i); var caps = Panels.Keys(i.Keys); caps.Margin = new Thickness(0, 0, -4, 0); var one = new SetLine(null, i.Name, on ? null : "Switched off in Halo", caps) { Opacity = on ? 1 : 0.45, MinHeight = 40 }; string press = i.Keys; one.MouseEnter += delegate { if (board != null) board.Show(press, "tap"); }; return one; }   // point at a line and the keyboard shows it
            Action go = i.Go; return new SetLine(i.Glyph, i.Name, i.Text, go == null ? null : SetTap.Button(i.Button, () => { try { go(); } catch (Exception e) { Log.Write("guide: " + e.Message); } }, 0));
        }
    }

    class GuideWindow : Window
    {
        [DllImport("user32.dll")] static extern IntPtr DefWindowProc(IntPtr h, int m, IntPtr w, IntPtr l);
        public readonly GuideView View = new GuideView(); IntPtr h;
        public GuideWindow()
        {
            Title = "Halo Guide"; WindowStyle = WindowStyle.SingleBorderWindow; ResizeMode = ResizeMode.CanResize; AllowsTransparency = false; Background = Brushes.Transparent; ShowInTaskbar = true; WindowStartupLocation = WindowStartupLocation.Manual; FontFamily = Ui.Font; Foreground = Ui.White; UseLayoutRounding = true; MinWidth = 380; MinHeight = 300; Content = View; TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display); ToolTipService.SetInitialShowDelay(this, 500); Icon = SettingsWindow.Mark(64);
            View.OnMinimise = () => WindowState = WindowState.Minimized; View.OnMaximise = () => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; View.OnClose = Close; StateChanged += delegate { View.Zoomed(WindowState == WindowState.Maximized); }; Closed += delegate { Tiler.Own.Remove(h); Tiler.Bare.Remove(h); }; PreviewKeyDown += delegate(object s, KeyEventArgs e) { if (View.Key(e.Key, Keyboard.Modifiers)) e.Handled = true; };
        }
        public void Begin()
        {
            Mon m = App.Tiler.MouseMon(); RECT a = m.Work; int w = Math.Min((int)(940 * m.Scale), a.W - 40), hh = Math.Min((int)(700 * m.Scale), a.H - 40), x = a.L + (a.W - w) / 2, y = a.T + (a.H - hh) / 2; WinKeep.Place("guide", this, ref x, ref y, ref w, ref hh); Left = x / m.Scale; Top = y / m.Scale; Width = w / m.Scale; Height = hh / m.Scale; new WindowInteropHelper(this).EnsureHandle(); N.SetWindowPos(h, IntPtr.Zero, x, y, w, hh, N.NOZORDER | N.NOACTIVATE | N.FRAMECHANGED); Show(); N.Focus(h); Activate();
        }
        internal bool Dead { get { return h == IntPtr.Zero || !N.IsWindow(h); } }
        public void Front() { if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; N.Focus(h); Activate(); }
        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e); h = new WindowInteropHelper(this).Handle; var src = HwndSource.FromHwnd(h); src.CompositionTarget.BackgroundColor = Colors.Transparent; src.AddHook(Proc);
            Tiler.Own.Add(h); Tiler.Bare.Add(h); N.SetLong(h, -20, new IntPtr(N.GetLong(h, -20).ToInt64() | 0x40000)); N.Attr(h, 20, 1); N.Attr(h, 33, Themes.Corner); N.Attr(h, 34, -2); N.Glass(h, 0xD81C1614); N.SetWindowPos(h, IntPtr.Zero, 0, 0, 0, 0, N.NOSIZE | N.NOMOVE | N.NOZORDER | N.NOACTIVATE | N.FRAMECHANGED);
        }
        IntPtr Proc(IntPtr w, int m, IntPtr wp, IntPtr lp, ref bool done)   // the same frame as the settings window
        {
            try
            {
                if (m == 0x83 && wp != IntPtr.Zero)
                {
                    if (N.IsZoomed(w)) { var r = (RECT)Marshal.PtrToStructure(lp, typeof(RECT)); var i = new N.MONITORINFOEX { cb = Marshal.SizeOf(typeof(N.MONITORINFOEX)) }; if (N.GetMonitorInfo(N.MonitorFromPoint(new POINT { X = (r.L + r.R) / 2, Y = (r.T + r.B) / 2 }, 2), ref i)) Marshal.StructureToPtr(i.Work, lp, false); }
                    done = true; return IntPtr.Zero;
                }
                if (m == 0x86) { done = true; return DefWindowProc(w, m, wp, new IntPtr(-1)); }
                if (m == 0x84)
                {
                    long l = lp.ToInt64(); int x = (short)(l & 0xFFFF), y = (short)(l >> 16 & 0xFFFF); RECT r = N.Rect(w);
                    if (!N.IsZoomed(w)) { int b = 6; bool le = x < r.L + b, ri = x >= r.R - b, up = y < r.T + b, lo = y >= r.B - b; int hit = up ? (le ? 13 : ri ? 14 : 12) : lo ? (le ? 16 : ri ? 17 : 15) : le ? 10 : ri ? 11 : 0; if (hit != 0) { done = true; return new IntPtr(hit); } }
                    if (View.Caption(View.PointFromScreen(new Point(x, y)))) { done = true; return new IntPtr(2); }
                }
            }
            catch (Exception e) { Log.Write("guide message: " + e.Message); }
            return IntPtr.Zero;
        }
    }
}

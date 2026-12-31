using System.Collections.Generic;
namespace Halo
{
    // What is new, newest first. tools\release.ps1 puts the top one into the update, and the Updates page shows them all.
    // Before making a new version: raise Release.Number and write its lines here, short and in plain English.
    static class Changes
    {
        public static readonly Release.News[] All =
        {
            new Release.News { Number = 19, When = "December 2026", What = new[] {
                "A new theme: Red Dragon. Clear black glass, white words and small red lights, with a Chinese dragon faintly in the corner of your panels. Its eye glows, and now and then it blinks",
                "Bluetooth: connect and disconnect a device with one button, find devices that Halo missed before, and answer a device that wants to connect in Halo itself",
                "A new control panel behind the gear, and you arrange it like widgets on a phone: hold a tile or press the pencil, then drag it, pull its corner to make it larger or smaller, take it away or add another. You put the sound panel in your own order too",
                "Update notifications have a switch on the Updates page. Off means no pop-up, no light on the gear and no line in the control panel",
                "One click in the dock is enough: Halo checks that the app really comes in front",
                "Sound and brightness are slim sliders with their name, and each can be half as wide. In the sound panel your apps fit without scrolling, and sounds of Windows stand behind one line",
                "Show more in a long list, such as the networks nearby: the button goes to the bottom and says Show less",
                "Pop-ups and panels fade in and out softly again. They used to come and go with a jump, most of all when a second message came",
                "A click on a Discord message goes to the channel where it was said, as long as Discord allows it",
                "Power saving is cooler and quieter, and leaving it brings your own brightness back softly. Halo can switch to it by itself after a time that you choose",
                "Brightness: when a monitor does not listen, one switch lets Halo dim the picture instead",
                "Find the pointer: tap Ctrl and Halo\u2019s ring closes in on it. It is off until you switch it on under Accessibility",
                "Lighter while you share your screen, so your stream stays smooth",
                "Long settings pages are drop-downs now, and so is the news of every version",
                "You always see when an update of Halo or Windows waits: on the gear, in the control panel and in the settings",
                "The date panel is much shorter: the month stands beside your music. The volume of each app is open right away in the sound panel",
                "Liquid Glass and the macOS, Windows and Ubuntu styles follow the real ones more closely",
                "Starting, restarting and shutting down are made anew, with clear words about what your PC is doing and how long it takes",
                "Before you sign in it is clear what to do: Your PC is ready, press any key or click. That line no longer stands on the screen where you type your PIN",
                "Keys wait until Halo is there after signing in, so the Windows key opens the old search far less often",
                "Apps open where you left them: the same place, size and screen as last time. Turn it off in Settings, under Windows and workspaces",
                "Go on where you left off: after starting the PC, Halo asks whether it may open the apps that were open. It can also do that by itself, or never" } },
            new Release.News { Number = 18, When = "December 2026", What = new[] {
                "Themes that live: twenty-three of them, such as Halo Light, Silk, Orbit, Liquid Glass, Starlight, Misty Peaks, Bubbles and Northern Lights",
                "They move evenly, in step with your screen, and start and stop softly",
                "Notifications are ready sooner, and the theme on them moves smoothly",
                "Layout, themes and colours are one place now, under Personalise > Style. The examples show your own wallpaper, bar and apps",
                "macOS style comes with Liquid Glass",
                "The volume bar is a round pill with Halo\u2019s own ring, which fills with the volume, and it wears your living look",
                "The volume bar over games can be switched off, and Halo tells you when a game does not let it through",
                "Quit completely stops an app at once, also what runs in the background. Save your work in it first",
                "An app that you open again right after closing it from the dock stays open" } },
            new Release.News { Number = 17, When = "December 2026", What = new[] {
                "A new volume bar: quicker, smoother, on the screen you look at, and on top of your game. It also shows when a knob or a headset changes the volume" } },
            new Release.News { Number = 16, When = "December 2026", What = new[] {
                "Halo terminal: a menu with copy and paste under the right button",
                "The shortcuts you know, also in the terminal: Ctrl + V, T, W, F and A",
                "Paste a link in Halo\u2019s PowerShell and press Enter: it opens in your browser. In both, Ctrl + click on a link opens it" } },
            new Release.News { Number = 15, When = "December 2026", What = new[] {
                "The guide works in every style: it asks only for what is there, and knows where your dock stands. It also opens with Win + /, and with Win + F1 on laptops",
                "Halo\u2019s round pointer also comes back after Halo was removed and installed again, and is tried again when Windows did not take it",
                "Lyrics follow the voice by themselves: for most songs every word lights up at the moment it is sung, and a small bar shows where you are in the line",
                "Under the song you can read when there are no lyrics for it",
                "Task Manager in the search always opens Halo\u2019s own",
                "The card under the calendar only shows what is on that very day, no longer what is coming up, and can be switched off. The plus stands beside the month",
                "Styles feel like the real thing: their own window buttons, marks under open apps, clock, workspaces, letters and truer colours. Each of them can be changed on its own under Personalise, Style" } },
            new Release.News { Number = 14, When = "December 2026", What = new[] {
                "Lyrics that flow out of the pill with the clock, or large on the desktop, line by line with your music. Off until you press Lyrics in the player under the clock",
                "Shelf: drop files on the tray in the bar and drag them out again somewhere else",
                "Turn the wheel over an app in the dock: only that app gets louder or softer",
                "A light in the bar while an app uses your microphone or camera. Click it to mute",
                "Four looks for the icons in the dock: original, dark, clear and tinted" } },
            new Release.News { Number = 13, When = "December 2026", What = new[] {
                "The selection box on the desktop is always Halo\u2019s own, also right after a click on an icon",
                "Halo\u2019s pointer clicks exactly on its tip, on every screen",
                "The board with places for windows is lighter, so dragging a window to the top is calmer" } },
            new Release.News { Number = 12, When = "December 2026", What = new[] {
                "Icons on the desktop can be chosen again after you moved them, and the box follows them quicker. Hold Ctrl to add to what is chosen",
                "More options and Properties are Halo\u2019s own now, on the desktop and in Files",
                "Apps no longer open under the bar or the dock, in any style",
                "The calendar under the clock knows holidays, birthdays and your own dates, tells you about them, and can show your Google, Outlook or iCloud calendar",
                "The volume of your music is only under the clock now, no longer also in the sound panel",
                "The weather is back under the clock, also in styles that leave it out of the bar",
                "Show Halo on your Discord profile when you switch it on: a moving picture in the colour of your style, lines that take turns, Playing or Watching, and your own text",
                "The dock gets its size, place and hiding back when you take it out of the bar",
                "With the bar at the bottom, music, the calendar, menus and notifications open where they belong",
                "Power saving puts the screens at 25%, Balanced and Performance at 100%",
                "Save power when you are away, and back at the first movement. Not during a game or a film",
                "The power mode, the power plan, quick settings and Optimise now always say the same",
                "Brightness works on every screen: Halo dims it itself when the screen does not listen" } },
            new Release.News { Number = 11, When = "December 2026", What = new[] {
                "Update Halo works again: it always asks for the newest file, and says why when something goes wrong",
                "Discord no longer thinks that you play the game Halo",
                "The loading screen only waits for what you see, not for every startup program",
                "Optimise: what your PC does now, sets for gaming, every day and quiet, a game boost, a speed check, and one question from Windows in place of many",
                "The tag beside Updates remembers what you have seen, and a new version of Halo always gets a notification" } },
            new Release.News { Number = 10, When = "December 2026", What = new[] {
                "Update Halo now updates the Halo that you use, also when there is a second one on the PC",
                "Halo\u2019s own command prompt: type cmd in the search, the Run box or Files",
                "The halo command works in it, on every PC",
                "Halo\u2019s round pointer comes by itself. You can switch it off under Personalise",
                "The tag beside Updates goes away once you have looked" } },
            new Release.News { Number = 9, When = "December 2026", What = new[] {
                "A tag beside Updates in the settings shows when there is a new Halo, or something from Windows",
                "Halo\u2019s round pointer comes with a new installation",
                "The halo command works in every terminal: halo style, halo update, halo restart and more" } },
            new Release.News { Number = 8, When = "December 2026", What = new[] {
                "Dragging a window and showing a notification ask less of your PC",
                "Setup: leaf through styles and colours with one large picture",
                "Debloat has a step of its own, with 25 more things to choose from",
                "After a reset of your PC, Halo installs your apps and choices again by itself",
                "Changing style no longer brings windows forward" } },
            new Release.News { Number = 7, When = "December 2026", What = new[] {
                "Eight styles: Halo, macOS, Windows 11, Windows 10, Ubuntu, Hyprland, Zen and Cockpit. The bar can stand at the bottom, the dock at the left",
                "A new setup and a new guide, with every style to see before you choose",
                "The place where a window lands is see-through, with a thin round border",
                "Less memory: searching your files no longer keeps more than 100 MB busy" } },
            new Release.News { Number = 6, When = "December 2026", What = new[] {
                "Quick settings: a click switches Bluetooth and Wi-Fi, a right-click opens the settings of anything there",
                "The search on the start page of Settings is a real field, with the answers right below it",
                "Sound shows your three most used speakers and microphones; the others fold away" } },
            new Release.News { Number = 5, When = "December 2026", What = new[] {
                "Settings look like Halo: the ring, light and glass everywhere, and switches with a clear on and off",
                "Just start typing in Settings to search",
                "Top bar and dock: click a part to switch it on or off, right-click it for its settings",
                "The setup, the guide and the tour show everything Halo can do now" } },
            new Release.News { Number = 4, When = "December 2026", What = new[] {
                "VPN, network addresses and DNS, graphics per app, optional features, repair, contrast and typing help are Halo pages now",
                "Task Manager, Guide and search always open at their first page",
                "Halo's own notification sound has a switch, and starts with Wood",
                "Halo does much less work on a slow PC or on battery",
                "Run and the path bar of Files open Halo's own tools",
                "Halo's windows come back where you left them, and Halo gives back memory it no longer needs" } },
            new Release.News { Number = 3, When = "December 2026", What = new[] {
                "Closing an app from the dock works, and Quit completely ends apps that hide beside the clock",
                "A dock on every screen, that fits upright and small screens",
                "New windows stay unseen until their animation is over",
                "A window you drag is 85% see-through with Halo's border, and the selection box works between icons",
                "The loading screen starts at once and waits until your apps and Halo are ready",
                "Shutting down stays dark until the end, and the old taskbar no longer appears",
                "MSI Afterburner stays in the background, out of the dock",
                "Settings in Halo's own style, with Computer Management, System Configuration and Control Panel as Halo apps" } },
            new Release.News { Number = 2, When = "December 2026", What = new[] {
                "Your settings are kept, also after a power cut or a crash",
                "Halo is the first thing after signing in, on every PC, and any key takes you to your desktop",
                "Shutting down is one smooth screen",
                "New versions come by themselves: a notification, then one click in Settings",
                "Settings are new: one clear list, back and forward, and a search that finds the right thing first",
                "Themes, fonts, pointers, top bar, dock and borders together under Personalise, with 42 themes",
                "Halo pages for security, power plans, printers, keyboards and accounts, and the health of your drives",
                "Registry editor, Device Manager and system information in Halo style",
                "Files searches in folders, runs commands and keeps favourites and recent files",
                "Notes checks your spelling, searches, folds its list away and saves as text",
                "Lock screen stays when you move the mouse, with more to see",
                "Right-click opens Halo's menu at once; battery in the bar on laptops",
                "A much deeper clean-up of Windows that can be undone, and a light version for slower PCs" } },
            new Release.News { Number = 1, When = "December 2026", What = new[] { "The first Halo for other people" } }
        };
    }
}

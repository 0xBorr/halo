using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Text; using System.Text.RegularExpressions;
namespace Halo
{
    // The apps that the setup screen offers. Every Id was looked up with "winget show" on 25 December 2026, and all of them again in winget's own list on 27 December 2026; an Id that starts with 9 and has no dot is from the Microsoft Store.
    public class SetupApp
    {
        public string Group, Name, Id, What; public string[] Sets; public bool Installed;
        public string Source { get { return Regex.IsMatch(Id, "^[9X][A-Z0-9]{11}\\z") ? "msstore" : "winget"; } }
    }
    public class SetupSet { public string Id, Name, Glyph, What; }

    public static class SetupApps
    {
        public static readonly SetupSet[] Sets = {
            new SetupSet { Id = "home", Name = "Home", Glyph = "\uE80F", What = "Browsing, music, chat and letters" }, new SetupSet { Id = "gaming", Name = "Gaming", Glyph = "\uE7FC", What = "Shops, voice chat and recording" },
            new SetupSet { Id = "school", Name = "School", Glyph = "\uE7BE", What = "Writing, notes and learning" }, new SetupSet { Id = "work", Name = "Work", Glyph = "\uE821", What = "Office, meetings and mail" },
            new SetupSet { Id = "creative", Name = "Creative", Glyph = "\uE790", What = "Photo, drawing, sound and video" }, new SetupSet { Id = "developer", Name = "Developer", Glyph = "\uE943", What = "Editor, Git and languages" },
            new SetupSet { Id = "private", Name = "Private", Glyph = "\uE72E", What = "Apps that leave your data alone" } };
        // group; name; id; sets; what it is
        const string list = @"
Browsers;Firefox;Mozilla.Firefox;home,private;Independent browser with good privacy settings
Browsers;Google Chrome;Google.Chrome;;The most used browser, works with your Google account
Browsers;Brave;Brave.Brave;private;Blocks ads and trackers by itself
Browsers;Opera;Opera.Opera;;Browser with a side bar for chat and music
Browsers;Opera GX;Opera.OperaGX;gaming;Opera for players, with limits on memory and network use
Browsers;Vivaldi;Vivaldi.Vivaldi;;For people who like to arrange everything themselves
Browsers;LibreWolf;LibreWolf.LibreWolf;private;Firefox with strict privacy settings already on
Browsers;Zen Browser;Zen-Team.Zen-Browser;;Calm browser with tabs at the side, based on Firefox
Browsers;Mullvad Browser;MullvadVPN.MullvadBrowser;;Makes you hard to follow online
Browsers;Tor Browser;TorProject.TorBrowser;;Hides where you are, but slower than others
Browsers;DuckDuckGo;DuckDuckGo.DesktopBrowser;;Simple private browser from the search engine
Passwords;KeePassXC;KeePassXCTeam.KeePassXC;private;Keeps your passwords in a locked file on your own PC
Passwords;Bitwarden;Bitwarden.Bitwarden;home,private;Free password manager for all your devices
Passwords;1Password;AgileBits.1Password;work;Password manager with family and work plans (paid)
Passwords;iCloud (with iCloud Passwords);9PKTQ5699M62;;Your iPhone's passwords, photos and files on this PC
Passwords;Proton Pass;Proton.ProtonPass;;Passwords and hidden e-mail addresses from Proton
Passwords;KeePass;DominikReichl.KeePass;;The classic: one locked file, no account
Passwords;Ente Auth;ente-io.auth-desktop;;Codes for signing in with two steps
Office;LibreOffice;TheDocumentFoundation.LibreOffice;home,school,private;Free writing, sheets and slides, opens Word and Excel files
Office;ONLYOFFICE;ONLYOFFICE.DesktopEditors;;Free office that looks a lot like Microsoft's
Office;Microsoft 365;Microsoft.Office;work;Word, Excel and PowerPoint (needs a subscription)
Office;Thunderbird;Mozilla.Thunderbird;work,private;Free e-mail and calendar for every mail address
Office;Obsidian;Obsidian.Obsidian;school;Notes that link to each other, kept on your own PC
Office;Notion;Notion.Notion;school,work;Notes, lists and plans, also together
Office;Joplin;Joplin.Joplin;;Free notes with to-do lists
Office;Todoist;Doist.Todoist;;To-do list that reminds you
Office;Adobe Acrobat Reader;Adobe.Acrobat.Reader.64-bit;work;Reads and fills in PDF files
Office;SumatraPDF;SumatraPDF.SumatraPDF;school;Very small and fast PDF and e-book reader
Office;PDF24 Creator;geeksoftwareGmbH.PDF24Creator;;Joins, splits and shrinks PDF files
Office;Zotero;DigitalScholar.Zotero;school;Collects sources for papers and makes the list
Office;Anki;Anki.Anki;school;Learn with flash cards that come back at the right time
Chat;WhatsApp;9NKSQGP7F2NH;home;Your WhatsApp chats and calls on the PC
Chat;Discord;Discord.Discord;gaming;Talking and chatting with friends and groups
Chat;Signal;OpenWhisperSystems.Signal;private;Private messages and calls
Chat;Telegram;Telegram.TelegramDesktop;;Fast chat with large groups
Chat;Zoom;Zoom.Zoom;work;Video meetings
Chat;Microsoft Teams;Microsoft.Teams;work;Meetings and chat for work and school
Chat;Slack;SlackTechnologies.Slack;;Chat for teams
Chat;TeamSpeak;TeamSpeakSystems.TeamSpeakClient;;Clear voice chat for players
Music and video;Spotify;Spotify.Spotify;home,gaming;Music and podcasts
Music and video;Apple Music;9PFHDD62MXS1;;Apple's music service
Music and video;VLC;VideoLAN.VLC;home,school;Plays nearly every film and sound file
Music and video;TIDAL;TIDALMusicAS.TIDAL;;Music in high quality
Music and video;Deezer;Deezer.Deezer;;Music service with millions of songs
Music and video;foobar2000;PeterPawlowski.foobar2000;;Light player for your own music files
Music and video;Plex;Plex.Plex;;Your own films and series on every screen
Music and video;Kodi;XBMCFoundation.Kodi;;Turns the PC into a media centre for the TV
Music and video;Stremio;Stremio.Stremio;;Brings films and series together in one place
Games;Steam;Valve.Steam;gaming;The largest shop and library for PC games
Games;Epic Games Launcher;EpicGames.EpicGamesLauncher;gaming;Fortnite and a free game every week
Games;GOG Galaxy;GOG.Galaxy;;Games without copy protection, all in one library
Games;EA app;ElectronicArts.EADesktop;;Games from EA, such as FC and The Sims
Games;Ubisoft Connect;Ubisoft.Connect;;Games from Ubisoft, such as Assassin's Creed
Games;Battle.net;Blizzard.BattleNet;;World of Warcraft, Overwatch and Diablo
Games;Xbox;9MV0B5HZVK9Z;;Game Pass and Xbox games on the PC
Games;Minecraft Launcher;Mojang.MinecraftLauncher;;Java and Bedrock edition
Games;Prism Launcher;PrismLauncher.PrismLauncher;;Minecraft with several versions and mods side by side
Games;Playnite;Playnite.Playnite;;All your games from all shops in one list
Games;Heroic;HeroicGamesLauncher.HeroicGamesLauncher;;Light launcher for Epic, GOG and Amazon games
Games;Modrinth App;Modrinth.ModrinthApp;gaming;Minecraft mods, packs and shaders, with a launcher of its own
Games;Roblox;Roblox.Roblox;;Play and make worlds with others
Games;NVIDIA GeForce NOW;Nvidia.GeForceNow;;Plays heavy games over the internet
Photo and design;GIMP;GIMP.GIMP.3;creative;Free photo editing with many tools
Photo and design;Krita;KDE.Krita;creative;Free drawing and painting
Photo and design;Inkscape;Inkscape.Inkscape;creative;Free logos and vector drawings
Photo and design;Paint.NET;dotPDN.PaintDotNet;home;Easy photo editing, more than Paint
Photo and design;darktable;darktable.darktable;;Develops raw photos
Photo and design;Canva;Canva.Canva;;Posters and posts from ready designs
Photo and design;Figma;Figma.Figma;;Design apps and websites together
Photo and design;Blender;BlenderFoundation.Blender;creative;Free 3D models, animation and film
Photo and design;FreeCAD;FreeCAD.FreeCAD;;Technical 3D drawings
Photo and design;IrfanView;IrfanSkiljan.IrfanView;;Very fast picture viewer
Photo and design;UltiMaker Cura;Ultimaker.Cura;;Prepares models for a 3D printer
Craft apps;PhotoCraft;ArtCraft.PhotoCraft;;Photo editing in layers, like Photoshop. Free, early version
Craft apps;VectorCraft;ArtCraft.VectorCraft;;Logos and vector drawings, like Illustrator. Free, early version
Craft apps;FilmCraft;ArtCraft.FilmCraft;;Video editing, like Premiere Pro. Free, early version
Craft apps;LightCraft;ArtCraft.LightCraft;;Develops raw photos, like Lightroom. Free, early version
Craft apps;PDFCraft;ArtCraft.PdfCraft;;Reads and changes PDF files, like Acrobat. Free, early version
Craft apps;EffectCraft;ArtCraft.EffectCraft;;Moving pictures and effects, like After Effects. Free, early version
Craft apps;DesignCraft;ArtCraft.DesignCraft;;Pages for print, like InDesign. Free, early version
Craft apps;FigCraft;ArtCraft.FigCraft;;Design for apps and websites, like Figma. Free, early version
Craft apps;WordCraft;ArtCraft.WordCraft;;Letters and documents, like Word. Free, early version
Craft apps;GridCraft;ArtCraft.GridCraft;;Sheets and sums, like Excel. Free, early version
Craft apps;DeckCraft;ArtCraft.DeckCraft;;Slides, like PowerPoint. Free, early version
Craft apps;SoundCraft;ArtCraft.SoundCraft;;Records and cuts sound, like Audition. Free, early version
Craft apps;CADCraft;ArtCraft.CadCraft;;Technical drawings, like AutoCAD. Free, early version
Craft apps;TextureCraft;ArtCraft.TextureCraft;;Paints on 3D models, like Substance Painter. Free, early version
Making music and video;OBS Studio;OBSProject.OBSStudio;gaming,creative;Record your screen and stream live
Making music and video;Audacity;Audacity.Audacity;creative;Record and cut sound
Making music and video;Kdenlive;KDE.Kdenlive;creative;Free video editing with several tracks
Making music and video;CapCut;ByteDance.CapCut;;Quick videos for social media
Making music and video;HandBrake;HandBrake.HandBrake;;Makes video files smaller
Making music and video;LosslessCut;ch.LosslessCut;;Cuts videos without losing quality
Making music and video;MuseScore Studio;Musescore.Musescore;;Write and play sheet music
Making music and video;REAPER;Cockos.REAPER;;Full recording studio for music
Tools;7-Zip;7zip.7zip;home,gaming,school,work,developer,private;Opens and makes zip, rar and 7z files
Tools;Everything;voidtools.Everything;work,developer;Finds any file by name at once
Tools;ShareX;ShareX.ShareX;;Screenshots with arrows, text and sharing
Tools;PowerToys;Microsoft.PowerToys;developer;Extra tools for Windows from Microsoft
Tools;Notepad++;Notepad++.Notepad++;developer;Notepad with tabs and colours
Tools;WizTree;AntibodySoftware.WizTree;;Shows what fills your disk, in seconds
Tools;Bulk Crap Uninstaller;Klocman.BulkCrapUninstaller;;Removes many programs in one go
Tools;qBittorrent;qBittorrent.qBittorrent;;Clean torrent program without ads
Tools;Free Download Manager;SoftDeluxe.FreeDownloadManager;;Faster downloads that can pause
Tools;Ditto;Ditto.Ditto;;Remembers everything you copied
Tools;AutoHotkey;AutoHotkey.AutoHotkey;;Make your own keys and shortcuts
Tools;TeamViewer;TeamViewer.TeamViewer;;Remote help, free for personal use
Tools;Rufus;Rufus.Rufus;;Makes a USB stick to install Windows from
Tools;balenaEtcher;Balena.Etcher;;Writes system images to a USB stick or card
Tools;LocalSend;LocalSend.LocalSend;private;Send files to a phone or PC nearby, without a cloud
Tools;Wallpaper Lively;rocksdanister.LivelyWallpaper;;Free moving wallpapers
Tools;Google Earth Pro;Google.EarthPro;;Look at the whole world from above
Development;Visual Studio Code;Microsoft.VisualStudioCode;developer;The most used code editor
Development;Git;Git.Git;developer;Keeps every version of your code
Development;GitHub Desktop;GitHub.GitHubDesktop;developer;GitHub with buttons in place of commands
Development;Node.js LTS;OpenJS.NodeJS.LTS;developer;Runs JavaScript outside the browser
Development;Python 3.13;Python.Python.3.13;developer;Easy programming language
Development;Windows Terminal;Microsoft.WindowsTerminal;developer;Command line with tabs
Development;PowerShell 7;Microsoft.PowerShell;;The newer PowerShell
Development;Docker Desktop;Docker.DockerDesktop;;Runs programs in closed-off boxes
Development;Cursor;Anysphere.Cursor;;Code editor with AI built in
Development;JetBrains Toolbox;JetBrains.Toolbox;;Installs IntelliJ, PyCharm and others
Development;Android Studio;Google.AndroidStudio;;Make apps for Android
Development;Visual Studio 2022;Microsoft.VisualStudio.2022.Community;;Large programs and games in C# and C++
Development;Godot;GodotEngine.GodotEngine;;Free engine to make games
Development;WinSCP;WinSCP.WinSCP;;Safe file transfer to servers
Security and VPN;Malwarebytes;Malwarebytes.Malwarebytes;;Looks for unwanted software, next to Windows Security
Security and VPN;Proton VPN;Proton.ProtonVPN;private;VPN with a free plan
Security and VPN;Mullvad VPN;MullvadVPN.MullvadVPN;;VPN without an account name or e-mail
Security and VPN;NordVPN;NordSecurity.NordVPN;;Large VPN service
Security and VPN;Tailscale;Tailscale.Tailscale;;Your own devices in one private network
Security and VPN;VeraCrypt;IDRIX.VeraCrypt;private;Locks folders and disks with a password
Security and VPN;Cryptomator;Cryptomator.Cryptomator;;Locks files before they go to a cloud
Security and VPN;Portmaster;Safing.Portmaster;;Shows and blocks what programs send
Cloud;Google Drive;Google.GoogleDrive;;Your Google files in a folder on this PC
Cloud;Dropbox;Dropbox.Dropbox;;Files the same on all your devices
Cloud;Proton Drive;Proton.ProtonDrive;;Locked cloud storage
Cloud;Nextcloud;Nextcloud.NextcloudDesktop;;Connects to your own cloud
Cloud;Syncthing;Syncthing.Syncthing;;Keeps folders the same between your own PCs
Hardware;CPU-Z;CPUID.CPU-Z;;Tells exactly what is inside your PC
Hardware;HWiNFO;REALiX.HWiNFO;gaming;Temperatures and speeds of all parts
Hardware;CrystalDiskInfo;CrystalDewWorld.CrystalDiskInfo;;Is my disk still healthy?
Hardware;MSI Afterburner;Guru3D.Afterburner;;Fan and speed of your graphics card
Hardware;Fan Control;Rem0o.FanControl;;Sets all fans the way you like
Hardware;Logitech G HUB;Logitech.GHUB;;Settings for Logitech mice and keyboards
Hardware;Logi Options+;Logitech.OptionsPlus;;Settings for Logitech office mice and keyboards
Hardware;SteelSeries GG;SteelSeries.GG;;Settings for SteelSeries headsets and mice
Hardware;Razer Synapse;RazerInc.RazerInstaller.Synapse4;;Settings for Razer devices
Hardware;Corsair iCUE;Corsair.iCUE.5;;Settings and lights for Corsair devices
Hardware;Elgato Stream Deck;Elgato.StreamDeck;;Settings for the Stream Deck keys
";
        static List<SetupApp> all;
        public static List<SetupApp> All
        {
            get
            {
                if (all != null) return all; var l = new List<SetupApp>();
                foreach (string s in list.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)) { string[] p = s.Split(';'); if (p.Length == 5) l.Add(new SetupApp { Group = p[0], Name = p[1], Id = p[2], Sets = p[3].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries), What = p[4] }); }
                return all = l;
            }
        }
        public static List<string> Groups { get { return All.Select(a => a.Group).Distinct().ToList(); } }
        public static List<SetupApp> Find(string text, string group)   // text wins over group; group "" = the ones that are in a set
        {
            string q = StartFind.Fold(text ?? "").Trim(); if (q == "") return All.Where(a => string.IsNullOrEmpty(group) ? a.Sets.Length > 0 : a.Group == group).ToList();
            string[] w = q.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); return All.Select(a => new { a, n = StartFind.Fold(a.Name), t = StartFind.Fold(a.Name + " " + a.What + " " + a.Group) }).Where(x => w.All(k => x.t.Contains(k))).OrderBy(x => x.n.StartsWith(q) ? 0 : x.n.Contains(q) ? 1 : 2).Select(x => x.a).ToList();
        }

        // ---- which are here already. By the names in Windows' own lists: nothing is sent anywhere and winget is not needed for it.
        static readonly Dictionary<string, string> other = new Dictionary<string, string> { { "Opera", "Opera Stable" }, { "OBS Studio", "OBS Studio" }, { "Adobe Acrobat Reader", "Adobe Acrobat" }, { "iCloud (with iCloud Passwords)", "iCloud" }, { "Zoom", "Zoom Workplace" }, { "Node.js LTS", "Node.js" }, { "Python 3.13", "Python 3.13" }, { "PowerShell 7", "PowerShell 7" }, { "Notion", "Notion" }, { "VLC", "VLC media player" }, { "TeamSpeak", "TeamSpeak 3 Client" }, { "Telegram", "Telegram Desktop" }, { "Epic Games Launcher", "Epic Games Launcher" }, { "Wallpaper Lively", "Lively Wallpaper" }, { "ONLYOFFICE", "ONLYOFFICE Desktop Editors" }, { "Visual Studio 2022", "Visual Studio Community 2022" }, { "Git", "Git" }, { "Roblox", "Roblox Player" }, { "Godot", "Godot Engine" }, { "Corsair iCUE", "Corsair iCUE5 Software" }, { "UltiMaker Cura", "UltiMaker Cura" }, { "Fan Control", "FanControl" } };
        static string Bare(string s) { s = (s ?? "").ToLowerInvariant().Trim(); foreach (string m in new[] { "microsoft ", "mozilla ", "cpuid " }) if (s.StartsWith(m)) s = s.Substring(m.Length); return s; }
        internal static bool Same(string app, string seen)
        {
            string a = Bare(app), b = Bare(seen); if (a == "" || b == "") return false; if (Regex.Replace(a, "[^a-z0-9+]", "") == Regex.Replace(b, "[^a-z0-9+]", "")) return true;
            if (!b.StartsWith(a)) return false; string rest = b.Substring(a.Length); return Regex.IsMatch(rest, @"^\s*(v|version )?\d") && !char.IsDigit(a[a.Length - 1]) || Regex.IsMatch(rest, @"^ ?(\(|- |\.\d)");
        }
        public static void Mark(IEnumerable<string> names) { var l = names.Where(n => !string.IsNullOrEmpty(n)).Distinct().ToList(); foreach (SetupApp a in All) { string o; a.Installed = l.Any(n => Same(a.Name, n)) || other.TryGetValue(a.Name, out o) && l.Any(n => Same(o, n)); } }
        // Slow: never on the UI thread.
        public static Func<List<string>> Names = delegate
        {
            var l = Apps.All.Select(a => a.Name).ToList(); foreach (var root in new[] { Microsoft.Win32.Registry.CurrentUser, Microsoft.Win32.Registry.LocalMachine }) foreach (string at in new[] { @"Software\Microsoft\Windows\CurrentVersion\Uninstall", @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" })
                    try { using (var k = root.OpenSubKey(at)) if (k != null) foreach (string n in k.GetSubKeyNames()) using (var s = k.OpenSubKey(n)) if (s != null) l.Add(s.GetValue("DisplayName") as string); } catch (Exception e) { Log.Write("setup, installed apps: " + e.Message); }
            return l;
        };
    }
}

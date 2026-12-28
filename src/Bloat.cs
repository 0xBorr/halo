using System; using System.Collections.Generic; using System.ComponentModel; using System.Diagnostics; using System.IO; using System.Linq; using System.Text.RegularExpressions; using System.Threading; using Microsoft.Win32; using Windows.ApplicationModel; using Windows.Management.Deployment;
namespace Halo
{
    // Programs that came with Windows and that most people do not need. Shared by the uninstall page and the setup screen.
    public class BloatItem { public string Id, Name, What, Glyph; public bool Suggested, Admin, Maker; public string Warning; }   // Warning: what you lose, or null
    public static class Bloat
    {
        // Only what is really on this PC. Slow: never on the UI thread.
        public static Func<List<BloatItem>> Find = Look;
        // Removes one. Returns null when it is gone, otherwise a short plain reason. Slow: never on the UI thread.
        public static Func<BloatItem, string> Remove = Away;

        class Known { public string Id, Name, What, Glyph, Warning; public bool Suggested, Maker; public string[] Packs; }
        static Known K(string id, string name, string glyph, bool tip, string packs, string what, string warning) { return new Known { Id = id, Name = name, Glyph = glyph, Suggested = tip, Packs = packs.Split(','), What = what, Warning = warning }; }
        static Known M(string id, string name, string glyph, bool tip, string packs, string what, string warning) { Known k = K(id, name, glyph, tip, packs, what, warning); k.Maker = true; return k; }   // from the maker of the PC
        // The names are package names without the part behind the underscore. A star at the end stands for anything.
        static readonly Known[] list = {
            K("copilot", "Copilot", "\uE99A", true, "Microsoft.Copilot,Microsoft.Windows.Ai.Copilot.Provider", "Microsoft\u2019s AI assistant", null),
            K("office", "Microsoft 365 Copilot", "\uE8A5", true, "Microsoft.MicrosoftOfficeHub,Microsoft.M365Companions", "The start page for Office on the web", "Word, Excel and PowerPoint themselves stay"),
            K("teams", "Microsoft Teams (personal)", "\uE716", true, "MicrosoftTeams", "Chat and video calls with friends", null),
            K("teams-new", "Microsoft Teams", "\uE716", false, "MSTeams", "Chat and video calls", "Also the one for work and school"),
            K("outlook", "Outlook (new)", "\uE715", false, "Microsoft.OutlookForWindows", "Mail and calendar", "Your mail stays with your provider. Classic Outlook from Office stays too"),
            K("mail", "Mail and Calendar (old)", "\uE715", true, "microsoft.windowscommunicationsapps", "No longer works; Microsoft replaced it by the new Outlook", null),
            K("clipchamp", "Clipchamp", "\uE714", true, "Clipchamp.Clipchamp", "Video editor", "Films you have not exported yet can be lost"),
            K("news", "News", "\uE7BC", true, "Microsoft.BingNews,Microsoft.StartExperiencesApp", "Headlines from MSN, also in the widgets", null),
            K("weather", "Weather", "\uE753", true, "Microsoft.BingWeather", "Weather from MSN. Halo shows the weather itself", null),
            K("bing", "Bing apps", "\uE721", true, "Microsoft.BingSearch,Microsoft.BingFinance,Microsoft.BingSports,Microsoft.BingTranslator,Microsoft.BingTravel,Microsoft.BingFoodAndDrink,Microsoft.BingHealthAndFitness", "Search, money, sports and the like from Bing", null),
            K("widgets", "Widgets", "\uE8A9", false, "MicrosoftWindows.Client.WebExperience", "The board behind Win + W", "Win + W no longer does anything"),
            K("solitaire", "Solitaire", "\uE7FC", true, "Microsoft.MicrosoftSolitaireCollection", "Card games with advertisements", null),
            K("tips", "Tips", "\uE82F", true, "Microsoft.Getstarted", "Hints about Windows", null),
            K("help", "Get Help", "\uE897", false, "Microsoft.GetHelp", "Microsoft\u2019s help desk", "Some troubleshooters of Windows open in it"),
            K("feedback", "Feedback Hub", "\uED15", true, "Microsoft.WindowsFeedbackHub", "For sending remarks to Microsoft", null),
            K("phone", "Phone Link", "\uE8EA", false, "Microsoft.YourPhone,MicrosoftWindows.CrossDevice", "Messages and pictures of your phone on the PC", "Your phone is no longer linked to this PC"),
            K("cortana", "Cortana", "\uE720", true, "Microsoft.549981C3F5F10", "The old voice assistant; Microsoft stopped with it", null),
            K("maps", "Maps", "\uE707", true, "Microsoft.WindowsMaps", "Microsoft stopped with this app", null),
            K("people", "People", "\uE716", true, "Microsoft.People", "The old address book", null),
            K("todo", "To Do", "\uE73E", false, "Microsoft.Todos", "Lists of tasks", "Your lists stay in your Microsoft account"),
            K("notes", "Sticky Notes", "\uE70B", false, "Microsoft.MicrosoftStickyNotes", "Little yellow notes", "Notes that are not in a Microsoft account are lost"),
            K("onenote", "OneNote for Windows 10", "\uE70B", true, "Microsoft.Office.OneNote", "The old version; the one from Office stays", "Notes that are not in OneDrive can be lost"),
            K("family", "Microsoft Family", "\uE716", false, "MicrosoftCorporationII.MicrosoftFamily", "Screen time and limits for children", "Do not remove it when somebody watches over this account"),
            K("quick", "Quick Assist", "\uE703", false, "MicrosoftCorporationII.QuickAssist", "Lets somebody help you from afar", null),
            K("power", "Power Automate", "\uE945", true, "Microsoft.PowerAutomateDesktop", "For making small robots that click for you", null),
            K("dev", "Dev Home", "\uE943", true, "Microsoft.Windows.DevHome", "For programmers; Microsoft stopped with it", null),
            K("3d", "3D apps", "\uE809", true, "Microsoft.Microsoft3DViewer,Microsoft.Print3D,Microsoft.3DBuilder,Microsoft.MixedReality.Portal", "3D Viewer, Print 3D and Mixed Reality", null),
            K("skype", "Skype", "\uE717", true, "Microsoft.SkypeApp", "Skype stopped in May 2025", null),
            K("films", "Films & TV", "\uE8B2", false, "Microsoft.ZuneVideo", "Plays video files", "Films you bought from Microsoft are watched in it"),
            K("pcmanager", "PC Manager", "\uE9D9", true, "Microsoft.MicrosoftPCManager,Microsoft.PCManager", "Microsoft\u2019s own cleaning app", null),
            K("xbox", "Xbox apps", "\uE7FC", false, "Microsoft.GamingApp,Microsoft.XboxApp,Microsoft.XboxGamingOverlay,Microsoft.XboxGameOverlay,Microsoft.XboxSpeechToTextOverlay", "The Xbox app and the Game Bar", "Game Pass and some games need them, and Win + G stops working"),
            K("linkedin", "LinkedIn", "\uE716", true, "7EE7776C.LinkedInforWindows*", "Opens the website", null),
            K("candy", "Candy Crush and other games", "\uE7FC", true, "king.com.*,*.CandyCrush*,*.BubbleWitch*,*.NYTCrossword*,*.FarmVille*,*.HiddenCity*,*.MarchofEmpires*,*.RoyalRevolt*,*.CaesarsSlots*,*.DisneyMagicKingdoms*,*.COOKINGFEVER*,*.Asphalt8Airborne*", "Games that were added as advertisements", "Your progress can be lost"),
            K("social", "Facebook, Instagram and TikTok", "\uE716", false, "Facebook.*,FACEBOOK.*,BytedancePte.Ltd.TikTok", "They also work in the browser", null),
            K("whatsapp", "WhatsApp", "\uE8BD", false, "5319275A.WhatsAppDesktop", "Chat, linked to your phone", null),
            K("spotify", "Spotify", "\uE8D6", false, "SpotifyAB.SpotifyMusic", "Music", "Remove it only when you do not listen with it"),
            K("tv", "Netflix, Disney+ and Prime Video from the Store", "\uE8B2", false, "4DF9E0F8.Netflix,Disney.37853FC22B2CE,AmazonVideo.PrimeVideo", "Halo can open them in your own browser", "Downloaded films are lost"),
            K("offers", "Shops and trial versions", "\uE719", true, "Amazon.com.Amazon,*.Booking*,*.ExpressVPN*,*.Duolingo*,*.Flipboard*,*.PicsArt*,*.PhototasticCollage*,*.WinZipUniversal*,AdobeSystemsIncorporated.AdobePhotoshopExpress,*.AutodeskSketchBook*,*.PandoraMediaInc*,*.iHeartRadio*,HULULLC.HULUPLUS,*.ACGMediaPlayer*,*.TuneInRadio*,*.SlingTV*,*.OneCalendar,*.DrawboardPDF,*.PolarrPhotoEditor*,*.LiveWallpaper", "Added by Microsoft or the maker of the PC", null),
            K("office-extra", "Sway, Journal and Power BI", "\uE8A5", true, "Microsoft.Office.Sway,Microsoft.MicrosoftJournal,Microsoft.MicrosoftPowerBIForWindows", "Small extras from Office", null),
            K("whiteboard", "Whiteboard", "\uE70F", false, "Microsoft.Whiteboard", "A drawing board to share", null),
            K("aihub", "AI Hub", "\uE99A", true, "Microsoft.Windows.AIHub", "Shows apps with AI", null),
            K("old-net", "Messaging, Mobile Plans and Speed Test", "\uE774", true, "Microsoft.OneConnect,Microsoft.Messaging,Microsoft.NetworkSpeedTest", "Old apps; Microsoft stopped with them", null),
            K("windows-app", "Windows App and Remote Desktop", "\uE703", false, "MicrosoftCorporationII.Windows365,Microsoft.RemoteDesktop", "Work on a PC somewhere else", "Some companies ask for it"),
            K("recorder", "Sound Recorder", "\uE720", false, "Microsoft.WindowsSoundRecorder", "Records your voice", "Recordings stay in your Documents"),
            K("clock", "Clock", "\uE916", false, "Microsoft.WindowsAlarms", "Alarms, timers and focus time", "Your alarms are lost"),
            K("media", "Media Player", "\uE8D6", false, "Microsoft.ZuneMusic", "Plays music and video files", "You need another player for your own files, such as VLC"),
            // ---- the maker of the PC
            M("hp-extra", "HP extras", "\uE977", true, "AD2F1837.HPAIExperienceCenter,AD2F1837.HPConnectedMusic,AD2F1837.HPConnectedPhotopoweredbySnapfish,AD2F1837.HPEasyClean,AD2F1837.HPJumpStarts,AD2F1837.HPPrivacySettings,AD2F1837.HPQuickDrop,AD2F1837.HPRegistration,AD2F1837.HPWelcome,AD2F1837.HPWorkWell,AD2F1837.HPFileViewer", "Welcome, registration and offers from HP", null),
            M("hp-tools", "HP tools", "\uE90F", false, "AD2F1837.HPSupportAssistant,AD2F1837.HPPowerManager,AD2F1837.HPPCHardwareDiagnosticsWindows,AD2F1837.HPQuickTouch,AD2F1837.HPSystemInformation,AD2F1837.HPDesktopSupportUtilities,AD2F1837.myHP,AD2F1837.OMENCommandCenter", "Help, tests and settings of an HP", "New drivers and the BIOS come through it, and so do the fan and light settings of a game laptop"),
            M("hp-print", "HP Smart", "\uE749", false, "AD2F1837.HPPrinterControl", "The app for HP printers", "Scanning with an HP printer may need it"),
            M("dell", "Dell apps", "\uE977", false, "DellInc.DellSupportAssistforPCs,DellInc.DellDigitalDelivery,DellInc.DellMobileConnect", "Help, software you bought with the PC, and a phone link", "New drivers and the BIOS come through SupportAssist"),
            M("lenovo", "Lenovo Vantage", "\uE977", false, "E046963F.LenovoCompanion,LenovoCompanyLimited.LenovoVantageService,E0469640.SmartAppearance", "Settings and updates of a Lenovo", "Battery limit, keyboard light and new drivers are set in it"),
            M("acer", "Acer apps", "\uE977", false, "AcerIncorporated.AcerCareCenterS,AcerIncorporated.AcerRegistration", "Care Center and registration", "New drivers come through Care Center"),
            M("asus", "ASUS apps", "\uE977", false, "B9ECED6F.ASUSPCAssistant,B9ECED6F.Glidex,B9ECED6F.ScreenPadMaster", "MyASUS, GlideX and ScreenPad", "Battery limit, a second screen in the laptop and new drivers are set in it"),
            M("msi", "MSI Center", "\uE977", false, "9426MICRO-STARINTERNATION.MSICenter,9426MICRO-STARINTERNATION.BusinessCenter", "Settings of an MSI", "Fans, lights and new drivers are set in it"),
            M("samsung", "Samsung apps", "\uE977", false, "SAMSUNGELECTRONICS*.PCGallery,SAMSUNGELECTRONICS*.SamsungFlux,SAMSUNGELECTRONICS*.SamsungNotes,SAMSUNGELECTRONICS*.SamsungStudio,SAMSUNGELECTRONICS*.SamsungScreenRecording,SAMSUNGELECTRONICS*.Bixby,SAMSUNGELECTRONICS*.SamsungWelcome,SAMSUNGELECTRONICS*.SmartThingsWindows,SAMSUNGELECTRONICS*.PENUP,SAMSUNGELECTRONICS*.SamsungQuickShare", "Gallery, Notes, Studio and more", "Notes that are not in your Samsung account are lost"),
            M("lg", "LG Monitor App", "\uE7F4", false, "LGElectronics.LGMonitorApp", "Settings of an LG screen", null) };
        // Trial versions and offers that are ordinary programs. They go by their own uninstaller.
        class Trial { public string Id, Name, Fits, What, Warning; public bool Tip; }
        static readonly Trial[] trials = {
            new Trial { Id = "t-mcafee", Name = "McAfee", Fits = "^(McAfee|WebAdvisor by McAfee)", What = "Virus scanner on trial", Warning = "Keep it when you pay for it. Without it, Windows Security takes over by itself" }, new Trial { Id = "t-norton", Name = "Norton", Fits = "^Norton ", What = "Virus scanner on trial", Warning = "Keep it when you pay for it. Without it, Windows Security takes over by itself" },
            new Trial { Id = "t-wild", Name = "WildTangent games", Fits = "^(WildTangent|WildGames)", What = "Trial games", Tip = true }, new Trial { Id = "t-booking", Name = "Booking.com", Fits = "^Booking\\.com", What = "Opens the website", Tip = true }, new Trial { Id = "t-express", Name = "ExpressVPN", Fits = "^ExpressVPN", What = "VPN on trial", Warning = "Keep it when you pay for it" }, new Trial { Id = "t-dropbox", Name = "Dropbox offer", Fits = "^Dropbox (Promotion|\\d+ GB)", What = "An offer from the maker of the PC. Dropbox itself stays", Tip = true } };
        static List<BloatItem> Trials() { var l = Uninst.Desktop(); return trials.Where(t => l.Any(p => Regex.IsMatch(p.Name, t.Fits, RegexOptions.IgnoreCase))).Select(t => new BloatItem { Id = t.Id, Name = t.Name, What = t.What, Warning = t.Warning, Suggested = t.Tip, Maker = true, Admin = true, Glyph = "\uE719" }).ToList(); }
        static string AwayTrial(Trial t)
        {
            string why = null; foreach (Prog p in Uninst.Desktop().Where(p => Regex.IsMatch(p.Name, t.Fits, RegexOptions.IgnoreCase)).ToList()) { var clock = Stopwatch.StartNew(); string w = Uninst.Remove(p, () => clock.Elapsed.TotalMinutes > 10); if (w != null) why = w; else Slim.Note(t.Id, p.Name, ""); } return why;
        }
        internal static bool Fits(string pattern, string name) { return Regex.IsMatch(name, "^" + Regex.Escape(pattern).Replace("\\*", ".*") + "$", RegexOptions.IgnoreCase); }
        static readonly string[] never = { "Microsoft.WindowsStore", "Microsoft.StorePurchaseApp", "Microsoft.DesktopAppInstaller", "Microsoft.SecHealthUI", "Microsoft.Winget.Source", "Microsoft.XboxIdentityProvider", "Microsoft.Xbox.TCUI" };
        // Which items belong to these package names.
        internal static List<BloatItem> From(IEnumerable<string> packs)
        {
            var l = packs.Where(n => !never.Contains(n, StringComparer.OrdinalIgnoreCase)).ToList(); return list.Where(k => l.Any(n => k.Packs.Any(q => Fits(q, n)))).Select(k => new BloatItem { Id = k.Id, Name = k.Name, What = k.What, Glyph = k.Glyph, Suggested = k.Suggested, Maker = k.Maker, Warning = k.Warning }).ToList();
        }
        static List<Package> Packs() { var l = new List<Package>(); foreach (Package p in new PackageManager().FindPackagesForUserWithPackageTypes("", PackageTypes.Main)) try { if (!p.IsFramework && p.SignatureKind != PackageSignatureKind.System) l.Add(p); } catch (Exception) { } return l; }
        static List<BloatItem> Look()
        {
            if (App.Preview) return new List<BloatItem>(); var l = new List<BloatItem>(); try { l = From(Packs().Select(p => p.Id.Name)); } catch (Exception e) { Log.Write("apps of Windows: " + e.Message); }
            try { l.AddRange(Trials()); } catch (Exception e) { Log.Write("trial versions: " + e.Message); }
            try { var o = OneDrive.Item(); if (o != null) l.Insert(0, o); } catch (Exception e) { Log.Write("OneDrive: " + e.Message); } try { var e = EdgeGone.Item(); if (e != null) l.Insert(Math.Min(1, l.Count), e); } catch (Exception e) { Log.Write("Edge: " + e.Message); } return l.OrderByDescending(x => x.Suggested).ToList();
        }
        static string Away(BloatItem i)
        {
            if (App.Preview) return "Not in a preview"; try
            {
                if (i.Id == "onedrive" || i.Id == "edge") { string w1 = i.Id == "edge" ? EdgeGone.Remove() : OneDrive.Remove(); if (w1 == null) Slim.Note(i.Id, i.Name, ""); return w1; } Trial t = trials.FirstOrDefault(x => x.Id == i.Id); if (t != null) return AwayTrial(t); Known k = list.FirstOrDefault(x => x.Id == i.Id); if (k == null) return "Halo does not know this one"; string why = null; Func<List<Package>> mine = () => Packs().Where(p => !never.Contains(p.Id.Name, StringComparer.OrdinalIgnoreCase) && k.Packs.Any(q => Fits(q, p.Id.Name))).ToList();
                foreach (Package p in mine()) { string full = p.Id.FullName, family = p.Id.FamilyName, name = i.Name; string w = SetSystem.Now.Unstore(full); if (w != null) why = w; else Slim.Note(i.Id, name, family); } return mine().Count == 0 ? null : why ?? "Windows did not remove it";
            }
            catch (Exception e) { Log.Write("remove " + i.Id + ": " + e); return "It did not work: " + e.Message; }
        }

        // ---- running the uninstaller that a program registered itself
        internal static string Run(string command, bool admin, Func<bool> there, int seconds)
        {
            string f, a; SetApp.Split(Environment.ExpandEnvironmentVariables(command ?? ""), File.Exists, out f, out a); if (PathGuard.Tidy(f) == null || !File.Exists(f)) return "Its uninstaller is missing"; var clock = Stopwatch.StartNew();
            try { using (var p = Process.Start(new ProcessStartInfo(f, a) { UseShellExecute = true, Verb = admin ? "runas" : "", WorkingDirectory = Path.GetDirectoryName(f) })) while (p != null && !p.WaitForExit(500)) if (clock.Elapsed.TotalSeconds > seconds) return "It takes very long. Look again in a moment."; } catch (Win32Exception e) { return e.NativeErrorCode == 1223 ? "You said no to the question of Windows" : "Its uninstaller did not start"; }
            for (int i = 0; i < 20 && there(); i++) Thread.Sleep(1000); return there() ? "It is still here. Its uninstaller stopped." : null;
        }
        internal static RegistryKey Entry(string name, out bool all)
        {
            const string u = "Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\"; foreach (var v in new[] { new { H = RegistryHive.CurrentUser, V = RegistryView.Registry64 }, new { H = RegistryHive.LocalMachine, V = RegistryView.Registry64 }, new { H = RegistryHive.LocalMachine, V = RegistryView.Registry32 } }) using (var r = RegistryKey.OpenBaseKey(v.H, v.V)) { var k = r.OpenSubKey(u + name); if (k == null) continue; if ((k.GetValue("UninstallString") as string ?? "") == "") { k.Dispose(); continue; } all = v.H == RegistryHive.LocalMachine; return k; } all = false; return null;
        }
    }

    // OneDrive goes by its own uninstaller. Files that were only online stay online, but no longer show up on this PC.
    static class OneDrive
    {
        static int told = -1;   // how many online-only files the user has been warned about
        static bool There() { bool all; using (var k = Bloat.Entry("OneDriveSetup.exe", out all)) return k != null; }
        static List<string> Folders()
        {
            var l = new List<string>(); using (var a = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\OneDrive\\Accounts")) if (a != null) foreach (string n in a.GetSubKeyNames()) using (var k = a.OpenSubKey(n)) { string p = k == null ? null : PathGuard.Tidy(k.GetValue("UserFolder") as string); if (p != null) l.Add(p); } return l;
        }
        // Files (or whole folders not listed yet) that are not on this PC. Only looks at the list, so nothing is downloaded.
        internal static int Online(IEnumerable<string> folders, int ms)
        {
            int n = 0; var clock = Stopwatch.StartNew(); var todo = new Stack<string>(folders); while (todo.Count > 0 && clock.ElapsedMilliseconds < ms) { string d = todo.Pop(); foreach (Ent e in CleanDisk.List(d)) { if (e.Link) continue; if (e.Dir) { if ((e.Attr & 0x40000) != 0) n++; else todo.Push(Fp.Join(d, e.Name)); } else if (e.Away) n++; } } return todo.Count > 0 && n == 0 ? 1 : n;
        }
        internal static string Warn(int online, bool linked) { return online > 0 ? "Careful: " + (online == 1 ? "1 file or folder is" : online + " files and folders are") + " only online and not on this PC. They stay on onedrive.com, but no longer open here. Choose \u201CAlways keep on this device\u201D for what you need first." : linked ? "What is in your OneDrive folder stays on this PC, but is no longer backed up or kept the same on other devices." : null; }
        public static BloatItem Item() { if (!There()) return null; bool all; using (Bloat.Entry("OneDriveSetup.exe", out all)) { } var f = Folders(); told = Online(f, 20000); return new BloatItem { Id = "onedrive", Name = "OneDrive", Glyph = "\uE753", What = "Microsoft\u2019s online storage", Suggested = told == 0 && f.Count == 0, Admin = all, Warning = Warn(told, f.Count > 0) }; }
        public static string Remove()
        {
            int now = Online(Folders(), 20000); if (now > 0 && now > told) { told = now; return "Some of your files are only online. Open this page again to read the warning first."; } bool all; string cmd; using (var k = Bloat.Entry("OneDriveSetup.exe", out all)) { if (k == null) return null; cmd = k.GetValue("UninstallString") as string; } return Bloat.Run(cmd, all, There, 300);
        }
    }

    // Edge goes only the way Windows itself offers, and Windows only offers it in the European Economic Area. No tricks for other places.
    static class EdgeGone
    {
        // Windows' own numbers of the 27 countries of the EU, Iceland, Liechtenstein and Norway.
        static readonly int[] eea = { 14, 21, 35, 108, 59, 75, 61, 70, 77, 84, 94, 98, 109, 110, 68, 118, 140, 145, 141, 147, 163, 176, 177, 191, 193, 200, 143, 212, 217, 221 };
        internal static bool Offered(int region) { return eea.Contains(region); }
        // The region the PC was set up with; Windows uses this one, not the one you can change in the settings.
        static int Region() { object v = Registry.GetValue("HKEY_LOCAL_MACHINE\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Control Panel\\DeviceRegion", "DeviceRegion", null); return v is int ? (int)v : -1; }
        static bool There() { bool all; using (var k = Bloat.Entry("Microsoft Edge", out all)) return k != null; }
        // null: it may go.
        internal static string Why(int region, bool blocked, bool other) { return !other ? "First install another browser. Without one you cannot get to the internet." : !Offered(region) ? "Windows only allows this in the European Economic Area, so Halo leaves Edge alone." : blocked ? "Windows does not offer to remove Edge on this PC, so Halo leaves it alone." : null; }
        static string Why() { bool all, no = true; using (var k = Bloat.Entry("Microsoft Edge", out all)) if (k != null) { object v = k.GetValue("NoRemove"); no = v is int && (int)v == 1; } return Why(Region(), no, FilmWeb.Browsers().Count > 0); }
        public static BloatItem Item() { if (!There()) return null; return new BloatItem { Id = "edge", Name = "Microsoft Edge", Glyph = "\uE774", What = "Microsoft\u2019s browser. WebView2 stays, because many apps need it", Admin = true, Warning = Why() ?? "Bookmarks and passwords that you kept only in Edge are lost" }; }
        public static string Remove() { string why = Why(); if (why != null) return why; bool all; string cmd; using (var k = Bloat.Entry("Microsoft Edge", out all)) { if (k == null) return null; cmd = k.GetValue("UninstallString") as string ?? ""; } if (cmd.IndexOf("webview", StringComparison.OrdinalIgnoreCase) >= 0) return "This would also remove a part that other apps need"; return Bloat.Run(cmd, all, There, 300); }
    }
}

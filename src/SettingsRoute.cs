using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Halo
{
    // Which page of Halo stands in for a page of Windows. Every ms-settings: link, classic control panel and Start entry comes past here.
    // Going to Windows on purpose is Apps.Windows, which never asks this table, so nothing can go round in circles.
    public static class SetRoute
    {
        // "page/row to light up", then the names Windows uses for it.
        static readonly string[] native = {
            "display/Resolution", "display", "display/Refresh rate", "display-advanced", "display/Orientation", "screenrotation",
            "sound/Output", "sound,sound-devices,sound-defaultoutputproperties", "sound/Input", "sound-defaultinputproperties", "sound/Volume per app", "apps-volume", "sound/Mono sound", "easeofaccess-audio",
            "network", "network,network-status,network-ethernet,datausage",
            "bluetooth/Paired devices", "bluetooth,connecteddevices", "input/Pointer speed", "mousetouchpad,easeofaccess-mouse", "input/Repeat speed", "typing", "printers/Default printer", "printers", "printers/AutoPlay", "autoplay,usb",
            "look/Windows mode", "personalization,personalization-colors,colors", "look/Wallpaper", "personalization-background", "look/Text size", "easeofaccess-display", "look/Fonts", "fonts", "look/Transparency effects", "easeofaccess-visualeffects",
            "apps/Installed apps", "appsfeatures", "apps/Free up space", "storagerecommendations,halo-cleanup", "apps/Biggest files and folders", "halo-biggest", "apps/Apps that came with Windows", "halo-bloat", "apps/Startup apps", "startupapps", "apps/Default apps", "defaultapps",
            "notify/Show notifications", "notifications",
            "power/Turn off the screen", "powersleep,batterysaver,batterysaver-settings",
            "privacy/Windows Security", "windowsdefender", "privacy/Advertising ID", "privacy,privacy-general,privacy-advertisingid", "privacy/Microphone", "privacy-microphone", "privacy/Camera", "privacy-webcam", "privacy/Location", "privacy-location", "privacy/Contacts", "privacy-contacts", "privacy/Calendar", "privacy-calendar", "privacy/Tasks", "privacy-tasks", "privacy/Email", "privacy-email", "privacy/Messages", "privacy-messaging", "privacy/Phone calls", "privacy-phonecalls", "privacy/Call history", "privacy-callhistory", "privacy/Account details", "privacy-accountinfo", "privacy/Notifications of other apps", "privacy-notifications", "privacy/Documents", "privacy-documents", "privacy/Downloads", "privacy-downloadsfolder", "privacy/Pictures", "privacy-pictures", "privacy/Videos", "privacy-videos", "privacy/Music library", "privacy-musiclibrary", "privacy/All files", "privacy-broadfilesystemaccess", "privacy/Pictures of the screen", "privacy-graphicscaptureprogrammatic", "privacy/Radios", "privacy-radios", "privacy/Details of other apps", "privacy-appdiagnostics", "input/Clipboard history", "clipboard",
            "time/Clock", "dateandtime,regionformatting", "time/Keyboard layouts", "keyboard", "time/Display language", "regionlanguage",
            "gaming/Game Mode", "gaming-gamemode", "gaming/Record in the background", "gaming-gamedvr", "gaming/Game Bar button", "gaming-gamebar",
            "system", "about", "system/Storage", "storagesense,storagepolicies",
            "update/Status", "windowsupdate", "update/History", "windowsupdate-history",
            "account", "yourinfo,accounts",
            "display/Night light", "nightlight", "display/Graphics", "display-advancedgraphics,display-advancedgraphics-default", "look/Dock", "taskbar", "network/Proxy", "network-proxy", "notify/Do not disturb", "quiethours,quietmomentshome,quietmomentsscheduled,quietmomentspresentation,quietmomentsgame", "network/Wi-Fi", "network-wifi,network-wifisettings", "network/VPN", "network-vpn", "network/Mobile hotspot", "network-mobilehotspot", "network/Advanced network settings", "network-advancedsettings",
            "account/Sign-in options", "signinoptions", "account/Other users", "otherusers", "look/Themes and colours", "themes", "look/Lock screen", "lockscreen", "tiling/Places for windows", "multitasking", "apps/Optional features", "optionalfeatures", "system/Recovery", "recovery",
            "access", "easeofaccess", "access/Text cursor", "easeofaccess-cursor", "access/Magnifier", "easeofaccess-magnifier", "access/Narrator", "easeofaccess-narrator", "access/Sticky keys", "easeofaccess-keyboard" };
        // What stays with Windows, and why.
        internal static readonly string[] Outside = {
            "No reliable way in for other programs", "project,crossdevice,presence,energyrecommendations,batterysaver-usagedetails,personalization-lighting,personalization-glance,easeofaccess-mousepointer,easeofaccess-cursorandpointersize,sound-properties,savelocations,disksandvolumes",
            "Connections with their own steps", "network-airplanemode,network-cellular,network-cellularsim,network-dialup,network-directaccess,network-wificalling,wifi-provisioning,nfctransactions,proximity,mobile-devices,mobile-devices-addphone,mobile-devices-addphone-direct",
            "Signing in and accounts", "emailandaccounts,family-group,signinoptions-launchfaceenrollment,signinoptions-launchfingerprintenrollment,signinoptions-launchsecuritykeyenrollment,signinoptions-dynamiclock,sync,backup,workplace,workplace-provisioning,workplace-repairtoken,provisioning,assignedaccess,savedpasskeys",
            "Changes the whole PC or needs an administrator", "windowsupdate-action,windowsupdate-activehours,windowsupdate-optionalupdates,windowsupdate-options,windowsupdate-restartoptions,windowsupdate-seekerondemand,windowsinsider,windowsinsider-optin,delivery-optimization,delivery-optimization-activity,delivery-optimization-advanced,activation,developers,findmydevice,deviceencryption,troubleshoot,remotedesktop",
            "About the Windows desktop itself", "personalization-start,personalization-start-places,personalization-navbar,personalization-textinput,personalization-textinput-copilot-hardwarekey,personalization-touchkeyboard,deviceusage,multitasking-sgupdate,controlcenter,search,search-permissions,search-moredetails,cortana,cortana-language,cortana-permissions,cortana-windowssearch",
            "Devices with their own page", "devices-touch,devices-touchpad,devicestyping-hwkbtextsuggestions,pen,wheel,camera",
            "Accessibility tools", "easeofaccess-closedcaptioning,easeofaccess-colorfilter,easeofaccess-colorfilter-adaptivecolorlink,easeofaccess-colorfilter-bluelightlink,easeofaccess-eyecontrol,easeofaccess-hearingaids,easeofaccess-highcontrast,easeofaccess-narrator-isautostartenabled,easeofaccess-otheroptions,easeofaccess-speechrecognition,speech",
            "Smaller permissions", "privacy-accessoryapps,privacy-activityhistory,privacy-automaticfiledownloads,privacy-backgroundapps,privacy-backgroundspatialperception,privacy-customdevices,privacy-eyetracker,privacy-feedback,privacy-graphicscapturewithoutborder,privacy-speechtyping,privacy-motion,privacy-speech,privacy-voiceactivation",
            "Languages and apps", "regionlanguage-adddisplaylanguage,regionlanguage-setdisplaylanguage,keyboard-advanced,appsfeatures-app,appsforwebsites,maps,maps-downloadmaps,videoplayback,gaming-broadcasting,gaming-trueplay,gaming-xboxnetworking,extras,messaging" };
        // The classic control panels. Those with more than Halo offers (sysdm.cpl, firewall.cpl, inetcpl.cpl, joy.cpl and so on) are left alone.
        static readonly string[] classic = {
            "sound/Output", "mmsys.cpl,microsoft.sound,sndvol,sndvol.exe", "display/Resolution", "desk.cpl,microsoft.display", "network", "ncpa.cpl,netconnections,microsoft.networkandsharingcenter", "input/Pointer speed", "main.cpl,mouse,microsoft.mouse", "input/Repeat speed", "keyboard,microsoft.keyboard",
            "bluetooth/Paired devices", "bthprops.cpl", "printers/Default printer", "printers,microsoft.devicesandprinters", "power/Power plan", "powercfg.cpl,microsoft.poweroptions", "apps/Installed apps", "appwiz.cpl,microsoft.programsandfeatures", "time/Clock", "timedate.cpl,intl.cpl,date/time,international,microsoft.dateandtime,microsoft.regionandlanguage",
            "look/Windows mode", "desktop,color,microsoft.personalization", "look/Fonts", "fonts,microsoft.fonts", "apps/Default apps", "microsoft.defaultprograms", "printers/AutoPlay", "microsoft.autoplay" };
        static readonly Dictionary<string, string> pages = Table(native), panels = Table(classic);
        static Dictionary<string, string> Table(string[] l) { var d = new Dictionary<string, string>(); for (int i = 0; i < l.Length; i += 2) foreach (string n in l[i + 1].Split(',')) d.Add(n, l[i]); return d; }
        internal static IEnumerable<string> Names { get { return pages.Keys; } }
        internal static IEnumerable<string> Goals { get { return pages.Values.Concat(panels.Values).Distinct(); } }

        internal static Action<string, string> Show = SettingsHub.Open;
        // Opens Halo's own page and says so, or does nothing.
        public static bool Take(string target, string args) { string p, r; if (!To(target, args, out p, out r)) return false; Show(p, r); return true; }

        public static bool To(string target, string args, out string page, out string row)
        {
            page = row = null; string s = (target ?? "").Trim().Trim('"').ToLowerInvariant(), a = (args ?? "").Trim().ToLowerInvariant(), goal;
            if (s.StartsWith("shell:appsfolder\\")) s = s.Substring(17);
            if (s.StartsWith("ms-settings:"))
            {
                string n = s.Substring(12).Trim('/', ' '); int q = n.IndexOfAny(new[] { '?', '#', '&' }); bool more = q >= 0; if (more) n = n.Substring(0, q).Trim('/');
                if (n == "" || n == "home") { page = ""; return !more; }
                if (more && n == "defaultapps") return false;   // "make this app the default": only Windows' page can do that
                if (!pages.TryGetValue(n, out goal)) return false;
            }
            else
            {
                string f = s; int cut = f.LastIndexOf('\\'); if (cut >= 0) { if (!System32(f.Substring(0, cut))) return false; f = f.Substring(cut + 1); }
                if (f == "rundll32" || f == "rundll32.exe") { const string run = "control_rundll "; int c = a.IndexOf(run); if (!a.StartsWith("shell32") || c < 0) return false; f = "control"; a = a.Substring(c + run.Length).Trim(); }
                if (f == "control" || f == "control.exe") { if (a.StartsWith("/name ")) a = a.Substring(6).Trim(); if (a == "") return false; }   // the Control Panel itself stays what it is
                else if (f.EndsWith(".cpl") || f == "sndvol" || f == "sndvol.exe") a = (f + " " + a).Trim(); else return false;
                a = a.Trim('"'); string tab = ""; int e = a.IndexOf(".cpl"); if (e > 0) { tab = a.Substring(e + 4).Trim('"', ' '); a = a.Substring(0, e + 4); int b = a.LastIndexOf('\\'); if (b >= 0) { if (!System32(a.Substring(0, b))) return false; a = a.Substring(b + 1); } }
                string sheet = tab.TrimStart(',', ' '); if (a == "main.cpl" && (sheet.StartsWith("@1") || sheet.StartsWith("keyboard"))) { a = "keyboard"; tab = ""; } if (a == "main.cpl" && sheet.StartsWith("@0")) tab = "";
                if (a == "mmsys.cpl" && tab.EndsWith(",1")) { page = "sound"; row = "Input"; return true; } if (a == "mmsys.cpl" && tab.EndsWith(",2")) { page = "sound"; row = "Windows sounds"; return true; }
                if (tab.Trim(',', '0', ' ') != "") return false;   // a tab that Halo does not have, such as Windows features (appwiz.cpl,,2)
                if (!panels.TryGetValue(a, out goal)) return false;
            }
            int i = goal.IndexOf('/'); page = i < 0 ? goal : goal.Substring(0, i); row = i < 0 ? null : goal.Substring(i + 1); return true;
        }
        static bool System32(string dir) { string w = Environment.GetFolderPath(Environment.SpecialFolder.Windows).ToLowerInvariant(); return dir == w + "\\system32" || dir == w + "\\syswow64" || dir == w + "\\sysnative" || dir == "%windir%\\system32" || dir == "%systemroot%\\system32"; }
    }
}

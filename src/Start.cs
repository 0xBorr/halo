using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Halo
{
    // ---------------------------------------------------------------- matching: no UI, unit tested
    public class StartTerm
    {
        public readonly string Text, Flat, Initials; public readonly string[] Words, More;
        public StartTerm(string name, params string[] more)
        {
            Text = StartFind.Fold(name); Flat = Text.Replace(" ", ""); Words = StartFind.Fold(StartFind.Split(name)).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            Initials = new string(Words.Select(w => w[0]).ToArray()); More = more.Select(StartFind.Fold).Where(x => x != "").ToArray();
        }
    }

    public static class StartFind
    {
        // Lower case, without accents; everything except letters, digits, + and # becomes a space.
        public static string Fold(string s)
        {
            var o = new StringBuilder(); bool gap = false;
            foreach (char c in (s ?? "").Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark || c == '\'' || c == '\u2019') continue;
                if (char.IsLetterOrDigit(c) || c == '+' || c == '#') { if (gap && o.Length > 0) o.Append(' '); gap = false; o.Append(char.ToLowerInvariant(c)); } else gap = true;
            }
            return o.ToString();
        }
        // "PowerShell" -> "Power Shell"
        public static string Split(string s)
        {
            var o = new StringBuilder(); s = s ?? "";
            for (int i = 0; i < s.Length; i++) { if (i > 0 && char.IsUpper(s[i]) && (char.IsLower(s[i - 1]) || i + 1 < s.Length && char.IsUpper(s[i - 1]) && char.IsLower(s[i + 1]))) o.Append(' '); o.Append(s[i]); }
            return o.ToString();
        }
        // q must be folded. 0 = no match; every kind of match has its own band of 100 or so points.
        public static double Score(string q, StartTerm t)
        {
            if (q == "" || t.Text == "") return 0;
            if (t.Text == q) return 1000;
            if (t.Text.StartsWith(q, StringComparison.Ordinal)) return 900;
            string flat = q.Replace(" ", ""); if (t.Flat.StartsWith(flat, StringComparison.Ordinal)) return 880;
            double best = 0;
            foreach (string m in t.More) { if (m == q) return 850; if (m.StartsWith(q, StringComparison.Ordinal)) best = Math.Max(best, 760); else if (m.IndexOf(" " + q, StringComparison.Ordinal) >= 0) best = Math.Max(best, 740); }
            if (t.Text.IndexOf(" " + q, StringComparison.Ordinal) >= 0) return 800;
            string[] parts = q.Split(' '); if (parts.All(p => t.Words.Any(w => w.StartsWith(p, StringComparison.Ordinal)))) return 780;
            if (best > 0) return best;
            if (flat.Length >= 2 && t.Initials.StartsWith(flat, StringComparison.Ordinal)) return 700;
            if (q.Length >= 2 && t.Text.IndexOf(q, StringComparison.Ordinal) >= 0) return 600;
            int allow = flat.Length >= 8 ? 2 : flat.Length >= 4 ? 1 : 0; if (allow == 0) return 0;
            int near = Near(flat, t.Flat, allow);
            foreach (string w in t.Words) near = Math.Min(near, Near(q, w, allow));
            foreach (string m in t.More) near = Math.Min(near, Near(q, m, allow));
            return near <= allow ? 420 - 60 * near : 0;
        }
        // Typing mistakes between q and the start of w (a swap of two letters counts once).
        public static int Near(string q, string w, int allow)
        {
            if (w.Length < q.Length - allow || w.Length == 0) return 99;
            if (q[0] != w[0] && !(q.Length > 1 && w.Length > 1 && q[0] == w[1] && q[1] == w[0])) return 99;
            int n = q.Length, m = Math.Min(w.Length, n + allow); var d = new int[n + 1, m + 1];
            for (int i = 0; i <= n; i++) d[i, 0] = i; for (int j = 0; j <= m; j++) d[0, j] = j;
            for (int i = 1; i <= n; i++) for (int j = 1; j <= m; j++)
                {
                    int c = q[i - 1] == w[j - 1] ? 0 : 1, v = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + c);
                    if (i > 1 && j > 1 && q[i - 1] == w[j - 2] && q[i - 2] == w[j - 1]) v = Math.Min(v, d[i - 2, j - 2] + 1); d[i, j] = v;
                }
            int best = 99; for (int j = 0; j <= m; j++) best = Math.Min(best, d[n, j]); return best;
        }
        // Moves an app up inside its own band, never past a better kind of match.
        public static double Boost(long launches, bool pinned) { return Math.Min(80, 18 * Math.Log(1 + Math.Max(0, launches), 2) + (pinned ? 15 : 0)); }
        public static bool Leftover(string folded) { return folded.StartsWith("uninstall", StringComparison.Ordinal) || folded.StartsWith("verwijder", StringComparison.Ordinal) || folded.StartsWith("deinstall", StringComparison.Ordinal) || folded.EndsWith("uninstall", StringComparison.Ordinal) || folded.EndsWith("uninstaller", StringComparison.Ordinal); }
        public static double App(string q, StartTerm t, long launches, bool pinned)
        {
            double s = Score(q, t); if (s <= 0) return 0; s += Boost(launches, pinned) - Math.Min(15, t.Text.Length / 4.0);
            return Leftover(t.Text) && !Leftover(q) && !(q.Length > 3 && "uninstall".StartsWith(q, StringComparison.Ordinal)) ? Math.Max(1, s - 550) : s;
        }
        // "github.com" or "https://..." -> address to open, otherwise null
        public static string Url(string s)
        {
            var m = System.Text.RegularExpressions.Regex.Match(s, @"^(https?://)?([a-z0-9-]+\.)+([a-z]{2,24})(:\d{1,5})?([/?#]\S*)?$", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);
            if (!m.Success || s.Length > 2000) return null; if (m.Groups[1].Value != "") return s;
            return "|exe|txt|dll|zip|png|jpg|pdf|doc|docx|xls|xlsx|json|lnk|bat|cmd|msi|".Contains("|" + m.Groups[3].Value.ToLowerInvariant() + "|") ? null : "https://" + s;
        }
    }

    // + - * / ^ % brackets sqrt, "20% of 80", "100 + 21%", decimal point or comma.
    public class StartCalc
    {
        readonly string s; int i, depth; bool pct, worked;
        StartCalc(string t) { s = t; }
        public static string Eval(string text) { return Eval(text, CultureInfo.CurrentCulture); }
        public static string Eval(string text, CultureInfo c)
        {
            if (string.IsNullOrEmpty(text) || text.Length > 200 || !text.Any(char.IsDigit)) return null;
            var p = new StartCalc(text.Trim().TrimStart('=').TrimEnd('=', ' ').ToLowerInvariant().Replace('\u00D7', '*').Replace('\u00F7', '/').Replace('\u2212', '-').Replace("**", "^").Replace(" van ", " of "));
            try
            {
                double v = p.Sum(); p.Gap(); if (p.i < p.s.Length || !p.worked || double.IsNaN(v) || double.IsInfinity(v)) return null;
                if (v == 0) v = 0; double a = Math.Abs(v);
                if (a != 0 && (a >= 1e15 || a < 1e-9)) return v.ToString("G10", c);
                double r = double.Parse(v.ToString("G13", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture); return r.ToString("0.############", c);
            }
            catch (FormatException) { return null; }
        }
        void Gap() { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }
        bool Eat(char c) { Gap(); if (i < s.Length && s[i] == c) { i++; return true; } return false; }
        double Sum()
        {
            if (++depth > 60) throw new FormatException(); double v = Mul();
            while (true)
            {
                bool plus = Eat('+'); if (!plus && !Eat('-')) break; worked = true; double r = Mul(); if (pct) r *= v; pct = false; v = plus ? v + r : v - r;
            }
            depth--; return v;
        }
        double Mul()
        {
            double v = Sign(); bool only = pct; pct = false;
            while (true)
            {
                Gap();
                if (Eat('*') || i + 1 < s.Length && s[i] == 'x' && Skip(1)) v *= Sign(); else if (Eat('/') || Eat(':')) v /= Sign();
                else if (only && i + 1 < s.Length && s[i] == 'o' && s[i + 1] == 'f' && Skip(2)) v *= Sign(); else if (Eat('%')) v %= Sign(); else break;
                worked = true; only = false; pct = false;
            }
            pct = only; return v;
        }
        bool Skip(int n) { i += n; return true; }
        double Sign() { if (++depth > 60) throw new FormatException(); double v; if (Eat('-')) v = -Sign(); else if (Eat('+')) v = Sign(); else v = Pow(); depth--; return v; }
        double Pow()
        {
            double v = Atom(); if (Eat('^')) { worked = true; v = Math.Pow(v, Sign()); }
            Gap(); if (i < s.Length && s[i] == '%')
            {   // a percentage, unless a number follows: then it is "remainder"
                int j = i + 1; while (j < s.Length && s[j] == ' ') j++;
                if (j >= s.Length || !(char.IsDigit(s[j]) || s[j] == '(')) { i++; v /= 100; pct = worked = true; }
            }
            return v;
        }
        double Atom()
        {
            Gap(); if (Eat('(')) { double v = Sum(); if (!Eat(')')) throw new FormatException(); pct = false; return v; }
            if (string.CompareOrdinal(s, i, "sqrt", 0, 4) == 0) { i += 4; worked = true; return Math.Sqrt(Atom()); }
            int a = i; while (i < s.Length && (s[i] >= '0' && s[i] <= '9' || s[i] == '.' || s[i] == ',')) i++; string n = s.Substring(a, i - a); if (n == "") throw new FormatException();
            int dot = n.LastIndexOf('.'), com = n.LastIndexOf(','), last = Math.Max(dot, com); bool both = dot >= 0 && com >= 0;
            if (last >= 0 && !both && n.IndexOf(n[last]) != last) last = -1;   // 1.000.000
            string whole = (last < 0 ? n : n.Substring(0, last)).Replace(".", "").Replace(",", ""), part = last < 0 ? "" : n.Substring(last + 1);
            if (whole == "" && part == "") throw new FormatException();
            return double.Parse((whole == "" ? "0" : whole) + "." + (part == "" ? "0" : part), NumberStyles.Float, CultureInfo.InvariantCulture);
        }
    }

    // ---------------------------------------------------------------- how often and when an app was opened; stays in start.json on this PC
    public static class StartUse
    {
        static Dictionary<string, long[]> all; static readonly object disk = new object(); static string lastId = ""; static DateTime lastAt;
        static string FileName { get { return System.IO.Path.Combine(Config.Dir, "start.json"); } }
        static Dictionary<string, long[]> All
        {
            get
            {
                if (all != null) return all; all = new Dictionary<string, long[]>(StringComparer.OrdinalIgnoreCase);
                try { if (File.Exists(FileName)) foreach (var k in new JavaScriptSerializer().Deserialize<Dictionary<string, long[]>>(File.ReadAllText(FileName)) ?? new Dictionary<string, long[]>()) if (k.Value != null && k.Value.Length == 2) all[k.Key] = k.Value; }
                catch (Exception e) { Log.Write("start.json: " + e.Message); }
                return all;
            }
        }
        public static long Now { get { return (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds; } }
        public static long Count(string id) { long[] v; return id != null && All.TryGetValue(id, out v) ? v[0] : 0; }
        public static List<string> Often() { return All.Where(k => k.Value[0] > 0).OrderByDescending(k => k.Value[0]).ThenByDescending(k => k.Value[1]).Select(k => k.Key).ToList(); }
        public static List<KeyValuePair<string, long>> Recent() { return All.OrderByDescending(k => k.Value[1]).Select(k => new KeyValuePair<string, long>(k.Key, k.Value[1])).ToList(); }
        public static void Add(string id)   // UI thread
        {
            if (string.IsNullOrEmpty(id) || id == lastId && (DateTime.Now - lastAt).TotalSeconds < 2) return; lastId = id; lastAt = DateTime.Now;
            long[] v; long n = All.TryGetValue(id, out v) ? v[0] : 0; All[id] = new[] { n + 1, Now };
            if (All.Count > 300) foreach (string old in All.OrderBy(k => k.Value[1]).Take(50).Select(k => k.Key).ToList()) All.Remove(old);
            string s = new JavaScriptSerializer().Serialize(All);
            ThreadPool.QueueUserWorkItem(delegate
            {
                lock (disk) try { string tmp = FileName + ".tmp"; File.WriteAllText(tmp, s); if (File.Exists(FileName)) File.Replace(tmp, FileName, null); else File.Move(tmp, FileName); } catch (Exception e) { Log.Write("start.json: " + e.Message); }
            });
        }
    }

    // ---------------------------------------------------------------- Windows settings pages, with English and Dutch search words
    public class StartPage
    {
        public string Name, Uri, Glyph; public StartTerm Term;
        StartPage(string name, string uri, string glyph, string words) { Name = name; Uri = uri; Glyph = glyph; Term = new StartTerm(name, words.Split(',')); }
        public static readonly StartPage[] All = {
            new StartPage("Sound", "sound", "\uE767", "geluid,audio,volume,speakers,luidsprekers,headphones,koptelefoon,output"),
            new StartPage("Volume mixer", "apps-volume", "\uE767", "geluidsmixer,volumemixer,geluid per app,app volume"),
            new StartPage("Microphone privacy", "privacy-microphone", "\uE720", "microfoon,mic,opnemen"),
            new StartPage("Bluetooth and devices", "bluetooth", "\uE702", "apparaten,koppelen,pair,devices,draadloos"),
            new StartPage("Display", "display", "\uE7F4", "beeldscherm,scherm,monitor,resolution,resolutie,schaal,scale,helderheid,brightness"),
            new StartPage("Advanced display", "display-advanced", "\uE7F4", "refresh rate,verversingssnelheid,hertz,hz"),
            new StartPage("Graphics", "display-advancedgraphics", "\uE7F4", "grafisch,gpu,videokaart,graphics card"),
            new StartPage("Night light", "nightlight", "\uE708", "nachtlamp,nachtlicht,blue light,blauw licht"),
            new StartPage("Wi-Fi", "network-wifi", "\uE701", "wifi,draadloos netwerk,internet,wlan"),
            new StartPage("Network and internet", "network-status", "\uE839", "netwerk,internet,verbinding,connection"),
            new StartPage("Ethernet", "network-ethernet", "\uE839", "kabel,lan,ip adres,ip address,dns"),
            new StartPage("VPN", "network-vpn", "\uE705", "virtueel netwerk"),
            new StartPage("Proxy", "network-proxy", "\uE774", "proxyserver"),
            new StartPage("Mobile hotspot", "network-mobilehotspot", "\uE701", "hotspot,internet delen,share internet"),
            new StartPage("Airplane mode", "network-airplanemode", "\uE709", "vliegtuigstand,vliegtuigmodus,flight mode"),
            new StartPage("Personalisation", "personalization", "\uE771", "personalization,persoonlijke instellingen,uiterlijk,appearance"),
            new StartPage("Background", "personalization-background", "\uE771", "achtergrond,wallpaper,bureaubladachtergrond"),
            new StartPage("Colours", "personalization-colors", "\uE790", "colors,kleuren,dark mode,donkere modus,accent,thema"),
            new StartPage("Themes", "themes", "\uE771", "thema,themas,desktop icons,bureaubladpictogrammen"),
            new StartPage("Lock screen", "lockscreen", "\uE72E", "vergrendelingsscherm,screensaver,schermbeveiliging"),
            new StartPage("Fonts", "fonts", "\uE8D2", "lettertypen,lettertypes"),
            new StartPage("Notifications", "notifications", "\uEA8F", "meldingen,notificaties,niet storen,do not disturb"),
            new StartPage("Focus", "quiethours", "\uE708", "concentratie,focus assist,niet storen"),
            new StartPage("Power and battery", "powersleep", "\uE7E8", "energie,batterij,battery,slaapstand,sleep,stroom,accu"),
            new StartPage("Storage", "storagesense", "\uEDA2", "opslag,schijfruimte,disk space,opruimen,clean up"),
            new StartPage("Multitasking", "multitasking", "\uE7C4", "snap,vensters,windows,virtual desktops"),
            new StartPage("Clipboard", "clipboard", "\uE77F", "klembord,copy,plakken,paste"),
            new StartPage("Remote Desktop", "remotedesktop", "\uE8AF", "extern bureaublad,rdp"),
            new StartPage("About this PC", "about", "\uE946", "info,specs,specificaties,over,computernaam,pc name,systeem,system"),
            new StartPage("Windows Update", "windowsupdate", "\uE895", "updates,bijwerken,update zoeken"),
            new StartPage("Recovery", "recovery", "\uE777", "herstel,reset pc,systeemherstel,opnieuw instellen"),
            new StartPage("Troubleshoot", "troubleshoot", "\uE90F", "problemen oplossen,probleemoplosser,repair"),
            new StartPage("Activation", "activation", "\uE73E", "activering,licence,licentie,product key"),
            new StartPage("For developers", "developers", "\uE943", "ontwikkelaars,developer mode"),
            new StartPage("Installed apps", "appsfeatures", "\uE71D", "geinstalleerde apps,uninstall,verwijderen,programmas,programs,deinstalleren"),
            new StartPage("Free up space", "halo-cleanup", "\uE74D", "opruimen,schoonmaken,schijf opruimen,ruimte vrijmaken,onnodige bestanden,tijdelijke bestanden,cache,clean up,disk cleanup"), new StartPage("Biggest files and folders", "halo-biggest", "\uE9D9", "grootste bestanden,grote bestanden,grote mappen,large files,schijfgebruik"),
            new StartPage("Remove Windows apps", "halo-bloat", "\uE74D", "bloatware,debloat,onedrive verwijderen,edge verwijderen,copilot verwijderen,voorgeinstalleerde apps"),
            new StartPage("Default apps", "defaultapps", "\uE71D", "standaard apps,standaardapps,default browser,standaardbrowser"),
            new StartPage("Startup apps", "startupapps", "\uE7B5", "opstarten,opstartapps,autostart,start with windows"),
            new StartPage("Optional features", "optionalfeatures", "\uE710", "optionele onderdelen,windows features"),
            new StartPage("Your account", "yourinfo", "\uE77B", "account,profiel,profile,picture,foto,gebruiker,user"),
            new StartPage("Sign-in options", "signinoptions", "\uE8D7", "aanmelden,aanmeldingsopties,pin,password,wachtwoord,windows hello,vingerafdruk,fingerprint"),
            new StartPage("Other users", "otherusers", "\uE716", "gebruikers,familie,family,andere gebruikers"),
            new StartPage("Date and time", "dateandtime", "\uE823", "datum,tijd,klok,clock,tijdzone,time zone"),
            new StartPage("Language and region", "regionlanguage", "\uE774", "taal,regio,toetsenbordindeling,keyboard layout"),
            new StartPage("Typing", "typing", "\uE765", "typen,toetsenbord,keyboard,spelling,autocorrect"),
            new StartPage("Mouse", "mousetouchpad", "\uE962", "muis,cursor,aanwijzer,pointer,scroll"),
            new StartPage("Touchpad", "devices-touchpad", "\uEFA5", "trackpad,gestures,gebaren"),
            new StartPage("Printers and scanners", "printers", "\uE749", "printer,afdrukken,print,scanner"),
            new StartPage("Camera privacy", "privacy-webcam", "\uE722", "webcam,camera toegang"),
            new StartPage("Location privacy", "privacy-location", "\uE707", "locatie,gps,plaats"),
            new StartPage("Privacy and security", "privacy", "\uE72E", "beveiliging,security,machtigingen,permissions"),
            new StartPage("Windows Security", "windowsdefender", "\uEA18", "defender,antivirus,firewall,virus,beveiliging"),
            new StartPage("Accessibility", "easeofaccess", "\uE776", "toegankelijkheid,ease of access"),
            new StartPage("Text size", "easeofaccess-display", "\uE8D2", "tekstgrootte,larger text,grotere tekst"),
            new StartPage("Game Mode", "gaming-gamemode", "\uE7FC", "spelmodus,gamemodus,gaming"),
            new StartPage("Game captures", "gaming-gamedvr", "\uE7FC", "opnamen,opnames,record,schermopname") };
    }

    // ---------------------------------------------------------------- the public part
    public static class StartMenu
    {
        const double Wide = 726, Tall = 700; static StartView view; static StartFlyout cur, next; static bool told; static DateTime listed = DateTime.Now;
        public static event Action OpenChanged;
        // Where the card stands on the screen while Start is open, in pixels; empty otherwise.
        internal static RECT Card { get { try { return IsOpen && view != null ? view.OnScreen() : new RECT(); } catch (InvalidOperationException) { return new RECT(); } } }
        public static bool IsOpen { get { return cur != null && Flyout.Open == cur; } }
        internal static string Query { get { return view == null ? "" : view.Query; } } internal static void Say(string s) { if (IsOpen && view != null) view.Query = s; }
        public static void Toggle(Mon m) { if (!Parts.On("search") && !App.Preview) { N.Tap(0x5B); return; } bool open = Flyout.Toggle("start"); if (open) { Open(m, "", false, "start"); Dock.Pop(); } Tell(); }
        // Optional: builds the menu in advance, so that the very first opening is quick too.
        public static void Warm() { if (!Parts.On("search")) return; try { Ready().Reset(Tall, "", false); view.Rehearse(); Prepare(); Compiled.Soon(); } catch (Exception e) { Log.Write("start: " + e); view = null; } }
        internal static string Trial(Action<int> pump)   // tests: how long from the key to the second picture, out of sight and without the focus
        {
            var o = new StringBuilder(); var k = Stopwatch.StartNew(); Warm(); o.AppendLine("warming up " + k.ElapsedMilliseconds + " ms"); pump(2500); for (int i = 0; i < 4; i++)
            {
                int n = 0; double at = 0; k.Restart(); EventHandler h = delegate { if (++n == 2) at = k.Elapsed.TotalMilliseconds; }; view.Reset(Tall, "", false); view.Awake(); double work = k.Elapsed.TotalMilliseconds; CompositionTarget.Rendering += h; pump(900); CompositionTarget.Rendering -= h; view.Asleep(); o.AppendLine("opening " + (i + 1) + ": work " + work.ToString("0.0") + " ms, second picture after " + at.ToString("0.0") + " ms"); pump(100);
            }
            Drop(); view = null; return o.ToString();
        }
        public static void Rewarm() { try { if (view != null && next != null && cur == null) view.Reset(Tall, "", false); } catch (Exception e) { Log.Write("start: " + e.Message); } }   // the app list has arrived by now
        // Optional: call with every app target Halo opens, so the dock counts for "often used" as well.
        public static void Used(string target) { const string p = "shell:AppsFolder\\"; if (target != null && target.StartsWith(p, StringComparison.OrdinalIgnoreCase)) StartUse.Add(target.Substring(p.Length)); }

        static StartView Ready() { if (view == null || view.Accent != Themes.Mark) { Drop(); view = new StartView(); } return view; }
        static void Drop() { var x = next; next = null; if (x != null) try { x.Close(); } catch { } }   // Close, not Shut: it was never open
        // Creating a window is by far the slowest part of opening, so the next one is made ahead of time, hidden.
        static void Prepare()
        {
            if (App.Preview || next != null || cur != null || view == null || App.Tiler == null || App.Tiler.Mons.Count == 0) return;
            try { view.Detach(); next = Make(App.Tiler.Mons[0], "start", view); next.Warm(); } catch (Exception e) { Log.Write("start: " + e.Message); Drop(); }
        }
        static StartFlyout Make(Mon m, string kind, StartView v)
        {
            var f = new StartFlyout(m, kind, v, Wide); f.Deactivated += delegate { Tell(); }; f.Activated += delegate { v.Focus(); }; f.PreviewTextInput += delegate(object s, TextCompositionEventArgs e) { if (v.Typing || string.IsNullOrEmpty(e.Text) || char.IsControl(e.Text[0])) return; e.Handled = true; v.Write(e.Text); };
            f.Closed += delegate { if (next == f) next = null; if (cur == f) { cur = null; v.Asleep(); f.Dispatcher.BeginInvoke(new Action(Prepare), DispatcherPriority.ApplicationIdle); } Tell(); }; return f;
        }
        internal static void Open(Mon m, string text, bool all, string kind)
        {
            try
            {
                StartView v = Ready(); double room = m.Full.H / m.Scale - Config.Now.BarHeight - 30; v.DockWide = Dock.Across(m); Games.Times(); v.Reset(Math.Max(420, Math.Min(Tall, room)), text, all);
                StartFlyout f = next; next = null; if (f == null || App.Preview) { v.Detach(); f = Make(m, kind, v); } f.M = m; f.Above = Dock.Behind(m); cur = f;
                var c = f.Content as FrameworkElement; double h = v.Body.Height + 26; if (c != null) { c.Measure(new Size(Wide, 4000)); if (c.DesiredSize.Height > 100) h = c.DesiredSize.Height; }
                if (App.Preview) StartIcons.Wait();
                f.Drop(Dock.SearchAt(m), m.Full.B - f.Px(2) + f.Px(13) - f.Px(h), true); if (App.Preview) return;
                v.Focus(); v.Awake(); Insist(f, v);
                if ((DateTime.Now - listed).TotalMinutes > 10) { listed = DateTime.Now; Apps.Load(); }   // notices newly installed apps
            }
            catch (Exception e) { Log.Write("start: " + e); view = null; Drop(); if (cur != null) { var x = cur; cur = null; try { x.Shut(); } catch { } } }
        }
        // Windows does not always hand over the keyboard at once. It keeps asking until the search box really has it; what was typed meanwhile follows then.
        static void Insist(StartFlyout f, StartView v)
        {
            int n = 0, good = 0; var t = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(12) }; EventHandler look = delegate { if (cur != f || ++n > 60) { t.Stop(); if (cur != f) Typed.Drop(); else { Typed.Flush(); Log.Write("search did not get the keyboard from " + N.Class(N.GetForegroundWindow())); } return; } if (N.GetForegroundWindow() != f.H) { good = 0; if (n % 12 == 0) N.FocusHard(f.H); else if (n % 3 == 1) N.Focus(f.H); return; } if (!v.Typing) { good = 0; f.Activate(); v.Focus(); return; } if (++good == 1) Typed.Flush(); if (good > 8) t.Stop(); }; t.Tick += look; t.Start();
        }
        internal static double Covered { get { return App.Preview || cur == null ? 0 : Dock.Covers(cur.M); } }
        static void Tell() { bool o = IsOpen; if (o == told) return; told = o; var h = OpenChanged; if (h != null) try { h(); } catch (Exception e) { Log.Write("start: " + e.Message); } }
        // Closes the menu, then does the work, so the menu never waits for a slow program.
        internal static void Leave(Action then)
        {
            Dispatcher d = Dispatcher.CurrentDispatcher; if (cur != null) cur.Shut(); Tell();
            if (then != null) d.BeginInvoke(new Action(delegate { try { then(); } catch (Exception e) { Log.Write("start: " + e.Message); } }), DispatcherPriority.Input);
        }
    }

    class StartFlyout : Flyout
    {
        readonly StartView v;
        public StartFlyout(Mon m, string kind, StartView view, double w) : base(m, kind, view.Body, w)
        {
            v = view; Blur = false; Radius = 0; ((Panel)Content).Children[1].Visibility = Visibility.Collapsed; ((Panel)Content).ClipToBounds = false;   // no box: only what the view draws is there
            PreviewMouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { if (!v.Inside(e.GetPosition(v.Body))) { e.Handled = true; Shut(); } };
        }
        protected override double Rise { get { return 0; } } protected override bool Free { get { return true; } } protected override int Gone { get { return 150; } } protected override void Leaving() { v.Shrink(); }
        protected override void OnSourceInitialized(EventArgs e) { base.OnSourceInitialized(e); N.Extend(H); System.Windows.Interop.HwndSource.FromHwnd(H).AddHook(Order); }
        // Windows puts a window in front of everything when it gets the keyboard. This one always goes right behind the dock, which it belongs to.
        IntPtr Order(IntPtr h, int m, IntPtr w, IntPtr l, ref bool done)
        {
            if (m != 0x46) return IntPtr.Zero; int f = System.Runtime.InteropServices.Marshal.ReadInt32(l, 32); if ((f & 4) != 0) return IntPtr.Zero; IntPtr dock = Dock.Behind(M); if (dock.ToInt64() <= 0 || dock == h) return IntPtr.Zero; System.Runtime.InteropServices.Marshal.WriteIntPtr(l, 8, dock); return IntPtr.Zero;
        }
        protected override void OnPreviewKeyDown(KeyEventArgs e) { try { if (v.OnKey(e)) e.Handled = true; } catch (Exception x) { Log.Write("start key: " + x.Message); } base.OnPreviewKeyDown(e); }
    }

    // ---------------------------------------------------------------- icons: fetched one by one on a single background thread, newest request first
    static class StartIcons
    {
        class Job { public string Key, Id, Path, Name; public int Px; public StartFace Face; }
        static readonly List<Job> jobs = new List<Job>(); static readonly Dictionary<string, ImageSource> have = new Dictionary<string, ImageSource>(); static readonly AutoResetEvent wake = new AutoResetEvent(false); static Thread th; static int busy;

        // THE ONLY PLACE THAT FETCHES AN ICON. Runs on a background STA thread; must return a frozen picture, or null for a letter tile.
        static ImageSource Pic(string id, string path, string name, int px)
        {
            return Icons.For(id, path, null, name, px / 2.0);
        }

        public static bool Has(string key, out ImageSource s) { lock (jobs) return have.TryGetValue(key, out s); }
        public static void Ask(StartFace f, string key, string id, string path, string name, int px)
        {
            lock (jobs) { jobs.RemoveAll(j => j.Face == f); jobs.Add(new Job { Key = key, Id = id, Path = path, Name = name, Px = px, Face = f }); }
            if (th == null) { th = new Thread(Loop) { IsBackground = true, Name = "start icons", Priority = ThreadPriority.BelowNormal }; th.SetApartmentState(ApartmentState.STA); th.Start(); }
            wake.Set();
        }
        static void Loop()
        {
            while (true)
            {
                Job j = null; ImageSource s = null;
                try
                {
                    lock (jobs) if (jobs.Count > 0) { j = jobs[jobs.Count - 1]; jobs.RemoveAt(jobs.Count - 1); busy++; }
                    if (j == null) { wake.WaitOne(); continue; }
                    bool known; lock (jobs) known = have.TryGetValue(j.Key, out s);
                    if (!known) { try { s = Pic(j.Id, j.Path, j.Name, j.Px); if (s != null && s.CanFreeze) s.Freeze(); } catch (Exception e) { Log.Write("start icon: " + e.Message); } if (s != null) lock (jobs) { if (have.Count > 700) have.Clear(); have[j.Key] = s; } }
                    Job d = j; ImageSource p = s; j.Face.Dispatcher.BeginInvoke(new Action(delegate { d.Face.Arrived(d.Key, p); }));
                }
                catch (Exception e) { Log.Write("start icons: " + e.Message); Thread.Sleep(50); }
                finally { if (j != null) lock (jobs) busy--; }
            }
        }
        public static void Wait()   // previews only
        {
            var until = DateTime.Now.AddSeconds(8);
            while (DateTime.Now < until) { Dispatcher.CurrentDispatcher.Invoke(new Action(delegate { }), DispatcherPriority.ApplicationIdle); lock (jobs) if (jobs.Count == 0 && busy == 0) break; Thread.Sleep(15); }
            Dispatcher.CurrentDispatcher.Invoke(new Action(delegate { }), DispatcherPriority.ApplicationIdle);
        }
    }

    // An app icon, a letter until it has loaded, or a symbol.
    class StartFace : Grid
    {
        readonly Image img = new Image { Stretch = Stretch.Uniform }; readonly Border plate; readonly TextBlock mark; readonly double size; string want = "";
        public StartFace(double s)
        {
            size = s; Width = Height = s; mark = Ui.T("", s * 0.42, Ui.Dim, true); mark.HorizontalAlignment = HorizontalAlignment.Center;
            plate = new Border { Background = Ui.Faint, CornerRadius = new CornerRadius(s * 0.24), Child = mark, Margin = new Thickness(s * 0.04) }; Children.Add(plate); Children.Add(img); RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
        }
        public void Glyph(string g) { want = ""; img.Source = null; mark.FontFamily = Ui.Icons; mark.FontWeight = FontWeights.Normal; mark.FontSize = size * 0.54; mark.Foreground = Ui.White; mark.Text = g; plate.Visibility = Visibility.Visible; }
        public void App(string id, string path, string name)
        {
            int px = size >= 34 ? 96 : 64; string key = id + "|" + path + "|" + px; if (key == want && img.Source != null) return; want = key; ImageSource s;
            if (StartIcons.Has(key, out s)) { Set(s, name); return; }
            Set(null, name); StartIcons.Ask(this, key, id, path, name, px);
        }
        void Set(ImageSource s, string name)
        {
            img.BeginAnimation(OpacityProperty, null); img.Source = s; plate.Visibility = s == null ? Visibility.Visible : Visibility.Collapsed;
            if (s == null) { mark.FontFamily = Ui.Font; mark.FontWeight = FontWeights.SemiBold; mark.FontSize = size * 0.42; mark.Foreground = Ui.Dim; mark.Text = string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1).ToUpperInvariant(); }
        }
        public void Arrived(string key, ImageSource s)
        {
            if (key != want || s == null) return; img.Source = s; plate.Visibility = Visibility.Collapsed;
            if (!Halo.App.Preview) img.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, Ui.Ms(140)) { FillBehavior = FillBehavior.Stop });
        }
    }

    // Scrolls smoothly; costs nothing when still.
    class StartScroll : ScrollViewer
    {
        double goal, pos; long last; bool run;
        public StartScroll() { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden; HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled; Focusable = false; PanningMode = PanningMode.VerticalOnly; Unloaded += delegate { Halt(); }; }
        protected override void OnMouseWheel(MouseWheelEventArgs e) { e.Handled = true; Glide((run ? goal : VerticalOffset) - e.Delta * 0.8); }
        public void Jump(double y) { Halt(); ScrollToVerticalOffset(y); }
        public void Glide(double y)
        {
            goal = Ui.Clamp(y, 0, ScrollableHeight); if (run) return; pos = VerticalOffset; if (Math.Abs(goal - pos) < 0.5) return;
            run = true; last = Stopwatch.GetTimestamp(); Pulse.Tick += Tick;
        }
        public void Reveal(double top, double height) { double at = run ? goal : VerticalOffset; if (top < at) Glide(top); else if (top + height > at + ViewportHeight) Glide(top + height - ViewportHeight); }
        void Halt() { if (!run) return; run = false; Pulse.Tick -= Tick; }
        void Tick(object s, EventArgs e)
        {
            long n = Stopwatch.GetTimestamp(); double dt = Math.Min(0.05, (n - last) / (double)Stopwatch.Frequency); if (dt < 0.002) return; last = n;
            goal = Ui.Clamp(goal, 0, ScrollableHeight); pos += (goal - pos) * (1 - Math.Exp(-dt * 15)); if (Math.Abs(goal - pos) < 0.4) { pos = goal; Halt(); } ScrollToVerticalOffset(pos);
        }
    }

    // ---------------------------------------------------------------- the menu itself; built once and used again for every opening
    partial class StartView
    {
        const double W = 654, RowH = 46, AllH = 42, HeadH = 34, TileH = 96; const int Cols = 6;
        class Known { public AppItem App; public StartTerm Term; public string[] Also; public bool Quiet; }   // Quiet: found, but not in the lists
        class Hit { public string Name, Hint, Glyph, Id, Path; public AppItem App; public double Score; public Action<bool> Go; public bool Tail; }   // Tail: the web, always last
        class Cell { public double X, Y; public string Name, Sub; public Border Box; public AppItem App; public int Row, Col; }
        class Line { public string Head; public AppItem App; public double Y; }
        class Row { public Border Box; public StartFace Face; public TextBlock Name, Hint, Head; public Hit Hit; public Line Line; }

        public readonly Grid Body = new Grid(); public readonly string Accent = Themes.Mark;
        internal string Query { get { return q.Text; } set { q.Text = value; q.CaretIndex = value.Length; } }
        readonly TextBox q; readonly TextBlock ghost; readonly Grid stage = new Grid { ClipToBounds = true, Margin = new Thickness(23, 18, 23, 0) }; readonly StartScroll found = new StartScroll { VerticalAlignment = VerticalAlignment.Bottom }, all = new StartScroll(); readonly Grid allBox = new Grid();
        readonly Canvas foundBox = new Canvas { VerticalAlignment = VerticalAlignment.Top }, allCanvas = new Canvas { Background = Ui.Clear }, over = new Canvas { Background = Ui.Clear, Visibility = Visibility.Collapsed }; readonly StackPanel index = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Background = Ui.Clear };
        readonly Border glow; readonly TranslateTransform glowAt = new TranslateTransform(); readonly List<Row> rows = new List<Row>(); readonly DispatcherTimer watch; readonly List<Action> calmPower = new List<Action>();
        List<AppItem> source; List<Known> known = new List<Known>(); Dictionary<string, AppItem> byId = new Dictionary<string, AppItem>(StringComparer.OrdinalIgnoreCase);
        List<Cell> cells = new List<Cell>(); List<Line> lines = new List<Line>(); List<Hit> hits = new List<Hit>(); readonly Dictionary<int, Row> live = new Dictionary<int, Row>(); readonly Stack<Row> spare = new Stack<Row>();
        readonly List<KeyValuePair<string, double>> letters = new List<KeyValuePair<string, double>>(); string homeSig = ""; int mode = -1, sel = -1, max = 9, ticks; bool quiet; double stageH; Point lastMouse = new Point(double.NaN, 0);

        public StartView()
        {
            // search box
            q = new TextBox { FontSize = 16, Foreground = Ui.White, CaretBrush = Ui.White, SelectionBrush = Ui.AccentB, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(0), FontFamily = Ui.Font, VerticalContentAlignment = VerticalAlignment.Center, MaxLength = 300, ContextMenu = null, FocusVisualStyle = null };
            ghost = Ui.T("Search apps, files, settings or the web", 16, Ui.B(120, 255, 255, 255), false).At(2, 0, 0, 0); ghost.IsHitTestVisible = false;
            var field = new Grid(); field.Children.Add(ghost); field.Children.Add(q); mark = new Logo(26) { Margin = new Thickness(16, 0, 11, 0) }; DockPanel.SetDock(mark, System.Windows.Controls.Dock.Left);
            var top = new DockPanel(); top.Children.Add(mark); top.Children.Add(field);
            box = new Border { Child = top, Height = 54, CornerRadius = new CornerRadius(27), Background = Ui.B(16, 255, 255, 255), BorderBrush = Ui.B(22, 255, 255, 255), BorderThickness = new Thickness(1), Cursor = Cursors.IBeam, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Center }; box.MouseLeftButtonDown += delegate { q.Focus(); };
            q.TextChanged += delegate { ghost.Visibility = q.Text == "" ? Visibility.Visible : Visibility.Collapsed; if (!quiet) Typed(true); };

            // three views on one stage
            glow = new Border { Width = W, Height = RowH, CornerRadius = new CornerRadius(9), Background = Ui.Hover, RenderTransform = glowAt, IsHitTestVisible = false, Child = new Border { Width = 3, Height = 18, CornerRadius = new CornerRadius(1.5), Background = Ui.AccentB, HorizontalAlignment = HorizontalAlignment.Left } };
            foundBox.Children.Add(glow); found.Content = foundBox; all.Content = allCanvas; all.ScrollChanged += delegate { Fill(); };
            all.HorizontalAlignment = HorizontalAlignment.Left; all.Width = W - 30; index.HorizontalAlignment = HorizontalAlignment.Right; index.Width = 26;
            var back = Link("\uE76B", "All apps", delegate { q.Text = ""; Go(0, true); }, true); var head = new Grid { Height = 34, VerticalAlignment = VerticalAlignment.Top }; back.HorizontalAlignment = HorizontalAlignment.Left; head.Children.Add(back); all.Margin = new Thickness(0, 40, 0, 0); index.Margin = new Thickness(0, 34, 0, 0);
            allBox.Children.Add(all); allBox.Children.Add(index); allBox.Children.Add(head);
            index.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { index.CaptureMouse(); Letter(e.GetPosition(index).Y); }; index.MouseMove += delegate(object s, MouseEventArgs e) { if (index.IsMouseCaptured) Letter(e.GetPosition(index).Y); }; index.MouseLeftButtonUp += delegate { index.ReleaseMouseCapture(); };
            foreach (var v in new FrameworkElement[] { found, allBox }) { v.Visibility = Visibility.Collapsed; v.RenderTransform = new TranslateTransform(); stage.Children.Add(v); }

            Compose();
            over.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { if (e.OriginalSource == over) { e.Handled = true; HideMenu(); } }; over.MouseRightButtonDown += delegate(object s, MouseButtonEventArgs e) { if (e.OriginalSource == over) HideMenu(); };
            Body.MouseMove += delegate(object s, MouseEventArgs e) { lastMouse = e.GetPosition(Body); };
            // the app list is read in the background when Halo starts: pick it up when it arrives
            watch = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; watch.Tick += delegate { if (Learn()) Typed(false); if (++ticks > 12) watch.Stop(); };
        }

        // ---- life
        public void Focus() { q.Focus(); Keyboard.Focus(q); } public bool Typing { get { return q.IsKeyboardFocused; } } public void Write(string s) { q.AppendText(s); q.CaretIndex = q.Text.Length; Focus(); }
        public void Awake() { awake = true; ticks = 0; watch.Start(); if (Config.Now.AnimationMs > 0) Enter(); plate.Run(); }
        // Goes through everything once, unseen, so that the first real opening finds it all drawn, measured and compiled.
        public void Rehearse() { if (App.Preview) return; quiet = true; q.Text = "se"; Search("se"); Go(1, false); q.Text = ""; Go(2, false); Go(0, false); quiet = false; Enter(); plate.Settle(1200); plate.InvalidateVisual(); }
        public void Asleep() { awake = false; asked++; looking = enterWaits = false; lookSoon.Stop(); enterSoon.Stop(); plate.Stop(); watch.Stop(); HideMenu(); foreach (Action a in calmPower) a(); }
        public void Detach()
        {
            DependencyObject p = Body.Parent; if (p == null) return;
            var d = p as Decorator; var n = p as Panel; var c = p as ContentControl; if (d != null) d.Child = null; else if (n != null) n.Children.Remove(Body); else if (c != null) c.Content = null;
        }
        public void Reset(double height, string text, bool showAll)
        { expanded = ShotWide; leaf = 0;
            Body.Height = height; stage.Margin = new Thickness(23, 18, 23, Low + 8); stageH = height - 26 - Low; max = Math.Max(3, Math.Min(9, (int)(stageH / RowH))); lastMouse = new Point(double.NaN, 0); HideMenu(); foreach (Action a in calmPower) a();
            Learn(); wheelTo = 0; quiet = true; q.Text = text ?? ""; quiet = false; q.CaretIndex = q.Text.Length; mode = -1; BuildHome(); all.Jump(0);
            if (showAll) Go(2, false); else Typed(false); if (!awake) { foreach (Orb o in orbs) { o.Wait = 0; o.In = new Spring(mode == 0 ? 1 : 0); } plate.Settle(1200); }
        }
        bool Learn()   // takes over the app list when it has changed
        {
            List<AppItem> now = Apps.All; bool own = files == Parts.On("files"); if (now == source && own) return false; bool same = source != null && source.Count == now.Count && source.Zip(now, (a, b) => a.Id == b.Id && a.Name == b.Name).All(x => x); if (same && own) { source = now; return false; } Take(now); return true;
        }
        bool files;
        void Take(List<AppItem> now)
        {
            source = now; files = Parts.On("files"); var was = now.GroupBy(a => a.Id ?? "").ToDictionary(g => g.Key, g => g.First()); known = StartList.Clean(now, files).Select(a => { string[] also = StartNames.Also(was[a.Id]); return new Known { App = a, Also = also, Quiet = StartList.Quiet(a), Term = new StartTerm(a.Name, also) }; }).ToList();
            byId.Clear(); foreach (Known k in known) byId[k.App.Id] = k.App; homeSig = ""; BuildAll(); if (mode == 2) { sel = -1; Fill(); }
        }
        void Typed(bool animate) { string s = q.Text.Trim(); HideMenu(); if (s != "") { Search(s); Go(1, animate); } else if (mode != 2 || animate) { BuildHome(); Go(0, animate); } }
        void Go(int m, bool animate)   // 0 start, 1 results, 2 all apps
        {
            if (m != 1) { sel = -1; Paint(); } if (m == 2) Fill(); if (m == mode) { if (m == 1) Aim(); return; } int from = mode; mode = m; if (from >= 0) foreach (Orb o in orbs) o.Wait = 0; Aim(); FrameworkElement[] v = { null, found, allBox };
            for (int i = 1; i < 3; i++)
            {
                v[i].BeginAnimation(UIElement.OpacityProperty, null); var t = (TranslateTransform)v[i].RenderTransform; t.BeginAnimation(TranslateTransform.XProperty, null); t.BeginAnimation(TranslateTransform.YProperty, null); v[i].Visibility = i == m ? Visibility.Visible : Visibility.Collapsed;
                if (i != m || !animate || App.Preview) continue;
                v[i].BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, Ui.Ms(100)) { FillBehavior = FillBehavior.Stop });
                bool side = m == 2 || from == 2; t.BeginAnimation(side ? TranslateTransform.XProperty : TranslateTransform.YProperty, Ui.Spring(side ? (m == 2 ? 34 : -34) : 9, 0, 0, 320));
            }
            if (m == 2) all.Jump(0);
        }

        // ---- start: pinned, often used, recent
        static bool IsPinned(string id) { return Config.Now.Pins.Exists(p => p.Target != null && p.Target.Equals("shell:AppsFolder\\" + id, StringComparison.OrdinalIgnoreCase)); }
        static readonly string[] first = { "Settings", "Instellingen", "Calculator", "Rekenmachine", "Notepad", "Kladblok", "Terminal", "Photos", "Foto's", "Snipping Tool", "Knipprogramma", "Task Manager", "Claude", "Microsoft Store", "NVIDIA App", "MSI Afterburner", "Logitech G HUB", "SteelSeries GG", "Word", "Excel", "Outlook", "Proton VPN", "Proton Mail", "WizTree", "Paint", "Clock", "Klok", "Camera" };
        static string Ago(long t)
        {
            long s = Math.Max(0, StartUse.Now - t); if (s < 90) return "Just now"; if (s < 3600) return s / 60 + " min ago"; if (s < 86400) return s / 3600 + " h ago"; long d = s / 86400; return d == 1 ? "Yesterday" : d + " days ago";
        }
        Border Live(UIElement c, AppItem app, Pin pin, int row, int col)
        {
            var b = Hover(c); cells.Add(new Cell { Box = b, App = app ?? new AppItem { Id = null, Name = pin.Target }, Row = row, Col = col });
            b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Fold.Launched(b); Launch(app, pin, false); }; if (app != null) b.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Menu(app, e.GetPosition(Body)); }; return b;
        }
        static Border Hover(UIElement c)
        {
            var bg = new SolidColorBrush(Color.FromArgb(1, 255, 255, 255)); var b = new Border { Child = c, Background = bg, CornerRadius = new CornerRadius(9), BorderThickness = new Thickness(1), BorderBrush = Brushes.Transparent };
            b.MouseEnter += delegate { bg.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(Color.FromArgb(28, 255, 255, 255), Ui.Ms(110))); }; b.MouseLeave += delegate { bg.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(Color.FromArgb(1, 255, 255, 255), Ui.Ms(200))); };
            b.Unloaded += delegate { bg.BeginAnimation(SolidColorBrush.ColorProperty, null); bg.Color = Color.FromArgb(1, 255, 255, 255); }; return b;   // the menu is reused: nothing may stay lit
        }
        static Border Link(string glyph, string text, Action go, bool before)
        {
            var g = Ui.I(glyph, 10); var t = Ui.T(text, before ? 13 : 12.5, before ? Ui.White : Ui.B(200, 255, 255, 255), before); g.Margin = before ? new Thickness(0, 1, 10, 0) : new Thickness(8, 1, 0, 0);
            var b = Hover(before ? Ui.Row(g, t) : Ui.Row(t, g)); b.Padding = new Thickness(10, 5, 10, 6); b.VerticalAlignment = VerticalAlignment.Center; b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; go(); }; return b;
        }

        // ---- results
        // The search itself is in StartSearch.cs.
        Row ResultRow(int i)
        {
            Row r = NewRow(W, RowH, 30, 14); Canvas.SetTop(r.Box, RowY(i)); foundBox.Children.Add(r.Box);
            r.Box.MouseMove += delegate(object s, MouseEventArgs e) { Point p = e.GetPosition(Body); bool moved = !double.IsNaN(lastMouse.X) && (Math.Abs(p.X - lastMouse.X) + Math.Abs(p.Y - lastMouse.Y) >= 1); if (moved && sel != i) { sel = i; Paint(); } };   // a mouse that lies still does not steal the selection
            r.Box.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Run(r.Hit, false); }; r.Box.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; if (r.Hit == null || r.Hit.App == null) return; sel = i; Paint(); Menu(r.Hit.App, e.GetPosition(Body)); }; return r;
        }
        Row NewRow(double w, double h, double icon, double font)
        {
            var r = new Row { Face = new StartFace(icon), Name = Ui.T("", font, null, false), Hint = Ui.T("", 11.5, Ui.Dim, false) }; r.Face.Margin = new Thickness(12, 0, 14, 0); r.Hint.Margin = new Thickness(16, 0, 14, 0); DockPanel.SetDock(r.Face, System.Windows.Controls.Dock.Left); DockPanel.SetDock(r.Hint, System.Windows.Controls.Dock.Right);
            var d = new DockPanel { LastChildFill = true }; d.Children.Add(r.Face); d.Children.Add(r.Hint); d.Children.Add(r.Name); r.Box = new Border { Child = d, Width = w, Height = h, Background = Ui.Clear }; return r;
        }
        void Run(Hit h, bool admin) { if (h == null) return; if (h.App != null) Launch(h.App, null, admin); else StartMenu.Leave(delegate { h.Go(admin); }); }
        static void Copy(string s)
        {   // on its own thread: the clipboard can be held by another program for a while
            var t = new Thread(delegate() { for (int i = 0; i < 5; i++) try { Clipboard.SetDataObject(s, true); return; } catch (Exception e) { if (i == 4) Log.Write("copy: " + e.Message); Thread.Sleep(60); } }) { IsBackground = true }; t.SetApartmentState(ApartmentState.STA); t.Start();
        }

        // ---- all apps: only the rows in view exist
        void BuildAll()
        {
            foreach (Row r in live.Values) { r.Box.Visibility = Visibility.Collapsed; spare.Push(r); } live.Clear(); lines = new List<Line>(); letters.Clear(); double y = 0;
            foreach (var g in known.Where(k => !k.Quiet).GroupBy(k => k.Term.Text != "" && char.IsLetter(k.Term.Text[0]) ? k.Term.Text.Substring(0, 1).ToUpperInvariant() : "#").OrderBy(g => g.Key == "#" ? "" : g.Key, StringComparer.Ordinal))
            {
                letters.Add(new KeyValuePair<string, double>(g.Key, y)); lines.Add(new Line { Head = g.Key, Y = y }); y += HeadH;
                foreach (Known k in g.OrderBy(k => k.App.Name, StringComparer.CurrentCultureIgnoreCase)) { lines.Add(new Line { App = k.App, Y = y }); y += AllH; }
            }
            allCanvas.Height = y + 8; allCanvas.Width = W - 30; index.Children.Clear();
            foreach (var l in letters) { var t = Ui.T(l.Key, 11, Ui.Dim, true); t.HorizontalAlignment = HorizontalAlignment.Center; index.Children.Add(new Border { Child = t, Background = Ui.Clear, Cursor = Cursors.Hand }); }
        }
        void Letter(double y) { if (letters.Count == 0) return; int i = (int)Ui.Clamp(y / Math.Max(1, index.ActualHeight) * letters.Count, 0, letters.Count - 1); all.Glide(letters[i].Value); }
        void Fill()
        {
            double h = stageH - 40, from = all.VerticalOffset - AllH, to = all.VerticalOffset + h + AllH; int a = 0, b = lines.Count; while (a < b) { int c = (a + b) / 2; if (lines[c].Y + AllH < from) a = c + 1; else b = c; }
            int end = a; while (end < lines.Count && lines[end].Y < to) end++;
            foreach (int k in live.Keys.Where(k => k < a || k >= end).ToList()) { live[k].Box.Visibility = Visibility.Collapsed; spare.Push(live[k]); live.Remove(k); }
            for (int i = a; i < end; i++)
            {
                if (live.ContainsKey(i)) continue; Line l = lines[i]; Row r = spare.Count > 0 ? spare.Pop() : AllRow(); live[i] = r; r.Line = l; bool head = l.Head != null; Canvas.SetTop(r.Box, l.Y); r.Box.Visibility = Visibility.Visible; r.Box.Height = head ? HeadH : AllH; r.Head.Visibility = head ? Visibility.Visible : Visibility.Collapsed; ((Grid)r.Box.Child).Children[1].Visibility = head ? Visibility.Collapsed : Visibility.Visible; r.Box.IsHitTestVisible = !head; Shade(r, i == sel);
                if (head) r.Head.Text = l.Head; else { r.Name.Text = l.App.Name; r.Face.App(l.App.Id, null, l.App.Name); }
            }
            double each = letters.Count == 0 ? 16 : Math.Min(17, h / letters.Count); int at = letters.FindLastIndex(x => x.Value <= all.VerticalOffset + 4);
            for (int i = 0; i < index.Children.Count; i++) { var c = (Border)index.Children[i]; c.Height = each; ((TextBlock)c.Child).Foreground = i == at ? Ui.White : Ui.B(105, 255, 255, 255); }
        }
        static void Shade(Row r, bool on) { r.Box.BorderBrush = on ? Ui.Line : Brushes.Transparent; r.Box.Background.BeginAnimation(SolidColorBrush.ColorProperty, null); ((SolidColorBrush)r.Box.Background).Color = Color.FromArgb((byte)(on ? 38 : 1), 255, 255, 255); }
        Row AllRow()
        {
            Row r = NewRow(W - 36, AllH, 28, 13); UIElement d = r.Box.Child; r.Box.Child = null; r.Head = Ui.T("", 12, Ui.AccentB, true).At(14, 6, 0, 0); var g = new Grid(); g.Children.Add(r.Head); g.Children.Add(d); var b = Hover(g); b.Width = W - 36; r.Box = b; allCanvas.Children.Add(b);
            b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; if (r.Line != null && r.Line.App != null) Launch(r.Line.App, null, false); }; b.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; if (r.Line != null && r.Line.App != null) Menu(r.Line.App, e.GetPosition(Body)); }; return r;
        }

        // ---- keyboard
        void Paint()
        {
            foreach (Cell c in cells) { bool on = mode == 0 && cells.IndexOf(c) == sel; c.Box.BorderBrush = on ? Ui.Line : Brushes.Transparent; var bg = (SolidColorBrush)c.Box.Background; bg.BeginAnimation(SolidColorBrush.ColorProperty, null); bg.Color = Color.FromArgb((byte)(on ? 38 : 1), 255, 255, 255); }
            foreach (var k in live) Shade(k.Value, mode == 2 && k.Key == sel);
            if (mode == 0 && sel >= 0 && sel < cells.Count) { Say(cells[sel].Name, cells[sel].Sub); if (ring > Slots && sel < ring) { double to = Ui.Clamp(wheelTo, sel - Slots + 1, sel); if (to != wheelTo) { wheelTo = to; plate.Run(); } } }
            if (mode == 1 && sel >= 0) glowAt.BeginAnimation(TranslateTransform.YProperty, Ui.Ease(RowY(sel), 150));
        }
        public bool OnKey(KeyEventArgs e)
        {
            Key k = e.Key == Key.System ? e.SystemKey : e.Key; bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0, ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
            if (over.Visibility == Visibility.Visible && k != Key.LeftCtrl && k != Key.RightCtrl && k != Key.LeftShift && k != Key.RightShift) { HideMenu(); if (k == Key.Escape) return true; }
            if (k == Key.Delete && !ctrl && !shift && q.SelectionLength == 0 && q.CaretIndex == q.Text.Length && sel >= 0)   // Delete on a chosen app: Halo asks before it removes anything
            {
                AppItem a = mode == 1 && sel < hits.Count ? hits[sel].App : mode == 2 && sel < lines.Count ? lines[sel].App : null; if (a != null && Uninst.Offers(a)) { StartMenu.Leave(delegate { Uninst.Show(a); }); return true; }
            }
            if (k == Key.Tab) k = shift ? Key.Up : Key.Down; else if (k == Key.Back && q.Text == "" && mode == 2) { Go(0, true); return true; }
            bool tab = e.Key == Key.Tab; if (k != Key.Up && k != Key.Down && k != Key.Left && k != Key.Right && k != Key.Enter && k != Key.PageDown && k != Key.PageUp) return false;
            if (mode == 1)
            {
                if (k == Key.Enter) { if (sel >= 0 && sel < hits.Count && !Hold()) Run(hits[sel], ctrl); return true; } if (k == Key.Left || k == Key.Right) return false; int n = hits.Count; if (n == 0) return true;
                bool next = tab ? k == Key.Down : k == Key.Up; sel = k == Key.PageDown ? 0 : k == Key.PageUp ? n - 1 : next ? (sel + 1) % n : (sel + n - 1) % n; Paint(); found.Reveal(RowY(sel), RowH); return true;
            }
            if (mode == 2)
            {
                if (k == Key.Enter) { if (sel >= 0 && sel < lines.Count && lines[sel].App != null) Launch(lines[sel].App, null, ctrl); return true; } if (k == Key.Left || k == Key.Right || lines.Count == 0) return true;
                if (sel < 0) { sel = lines.FindIndex(l => l.Y >= all.VerticalOffset && l.App != null); if (sel < 0) sel = 1; }
                else { int step = k == Key.Down ? 1 : k == Key.Up ? -1 : k == Key.PageDown ? 8 : -8, to = Math.Max(1, Math.Min(lines.Count - 1, sel + step)); if (lines[to].Head != null) to += step > 0 ? 1 : -1; sel = Math.Max(1, Math.Min(lines.Count - 1, to)); }
                double y = lines[sel].Y; all.Reveal(sel == 1 ? 0 : y, AllH); Paint(); return true;
            }
            if (cells.Count == 0) return true; if (k == Key.Enter) { if (sel >= 0 && sel < cells.Count) { Cell c = cells[sel]; Fold.Launched(c.Box); if (c.App.Id != null) Launch(c.App, null, ctrl); else Launch(null, new Pin { Target = c.App.Name }, ctrl); } return true; }
            if (sel < 0) sel = 0; else if (tab) sel = Math.Max(0, Math.Min(cells.Count - 1, sel + (k == Key.Down ? 1 : -1))); 
            else sel = Nearest(cells.Select(c => new Point(c.X, c.Y)).ToList(), sel, k == Key.Left ? 0 : k == Key.Up || k == Key.PageUp ? 1 : k == Key.Right ? 2 : 3);
            Paint(); return true;
        }

        // ---- opening, pinning
        static void Launch(AppItem app, Pin pin, bool admin)
        {
            string target = app != null ? "shell:AppsFolder\\" + app.Id : pin.Target;
            StartMenu.Leave(delegate { StartMenu.Used(target); if (admin && !(Parts.On("tasks") && TaskHub.Is(target))) Admin(target); else Apps.Open(target, null); });
        }
        static void Admin(string target)
        {   // Windows asks for permission first; that may take a while, so not on the UI thread
            var t = new Thread(delegate()
            {
                try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true, Verb = "runas", WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) }); }
                catch (System.ComponentModel.Win32Exception e) { if (e.NativeErrorCode != 1223) Log.Write("as administrator: " + target + ": " + e.Message); }
                catch (Exception e) { Log.Write("as administrator: " + e.Message); }
            }) { IsBackground = true }; t.SetApartmentState(ApartmentState.STA); t.Start();
        }
        // The dock recognises an app's windows by package id or by program name.
        internal static string MatchFor(string id, string name)
        {
            if (id.IndexOf('!') > 0) return id; if (id == "Microsoft.Windows.Explorer") return "explorer"; if (id.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return System.IO.Path.GetFileNameWithoutExtension(id.Substring(id.LastIndexOf('\\') + 1)).ToLowerInvariant();
            try
            {
                dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); dynamic it = Games.Is(id) ? null : sh.NameSpace("shell:AppsFolder").ParseName(id); if (it == null) return StartFind.Fold(name).Replace(" ", ""); string path = it.ExtendedProperty("System.Link.TargetParsingPath") as string ?? "", args = it.ExtendedProperty("System.Link.Arguments") as string ?? "";
                var m = System.Text.RegularExpressions.Regex.Match(args, "--processStart[ =]\"?([^\"\\s]+)\\.exe", System.Text.RegularExpressions.RegexOptions.IgnoreCase); if (m.Success) return m.Groups[1].Value.ToLowerInvariant();
                if (path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            }
            catch (Exception e) { Log.Write("pin: " + e.Message); }
            return StartFind.Fold(name).Replace(" ", "");
        }
        void Pin(AppItem a)
        {
            var ui = Body.Dispatcher; var t = new Thread(delegate()
            {
                string match = MatchFor(a.Id, a.Name); ui.BeginInvoke(new Action(delegate { if (IsPinned(a.Id)) return; Config.Now.Pins.Add(new Pin { Name = a.Name, Target = "shell:AppsFolder\\" + a.Id, Match = match }); Pinned(); }));
            }) { IsBackground = true }; t.SetApartmentState(ApartmentState.STA); t.Start();
        }
        void Unpin(AppItem a) { Config.Now.Pins.RemoveAll(p => p.Target != null && p.Target.Equals("shell:AppsFolder\\" + a.Id, StringComparison.OrdinalIgnoreCase)); Pinned(); }
        void Pinned() { Config.Save(); if (App.Tiler != null) App.Tiler.Soon(); BuildHome(); if (mode == 0) { sel = -1; Paint(); } }

        // ---- right-click menu, drawn inside the panel (a second window would close this one)
        void HideMenu() { over.Visibility = Visibility.Collapsed; over.Children.Clear(); }
        void Menu(AppItem a, Point at)
        {
            over.Children.Clear(); var c = new StackPanel(); Action<string, string, string, Action> add = (g, text, hint, act) =>
            {
                var d = new DockPanel(); var h = Ui.T(hint, 11.5, Ui.Dim, false).At(16, 0, 4, 0); DockPanel.SetDock(h, System.Windows.Controls.Dock.Right); d.Children.Add(h); d.Children.Add(Ui.Row(new Border { Width = 22, Child = Ui.I(g, 13) }, Ui.T(text, 13, null, false).At(10, 0, 0, 0)));
                var b = Hover(d); b.CornerRadius = new CornerRadius(6); b.Padding = new Thickness(7, 7, 7, 8); b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; HideMenu(); act(); }; c.Children.Add(b);
            };
            add("\uE8A7", "Open", "Enter", delegate { Launch(a, null, false); }); add("\uE7EF", "Run as administrator", "Ctrl+Enter", delegate { Launch(a, null, true); });
            c.Children.Add(new Border { Height = 1, Background = Ui.Line, Margin = new Thickness(6, 4, 6, 4) });
            if (IsPinned(a.Id)) add("\uE77A", "Remove from dock", "", delegate { Unpin(a); Focus(); }); else add("\uE718", "Pin to dock", "", delegate { Pin(a); Focus(); });
            bool game = Shelves.Game(a.Id, a.Name); add(game ? "\uE90F" : "\uE7FC", game ? "Move to Utilities" : "Move to Games", "", delegate { Shelves.Move(a.Id, !game); homeSig = ""; if (mode == 0) { BuildHome(); Aim(); } Focus(); });
            if (Uninst.Offers(a)) add("\uE74D", "Uninstall", "Del", delegate { StartMenu.Leave(delegate { Uninst.Show(a); }); });
            var box = new Border { Child = c, Width = 262, Padding = new Thickness(5), Background = Ui.B(252, 36, 38, 47), BorderBrush = Ui.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10) }; box.Measure(new Size(262, 600));
            Canvas.SetLeft(box, Ui.Clamp(at.X, 0, W - 262)); Canvas.SetTop(box, Ui.Clamp(at.Y, 0, Math.Max(0, Body.Height - box.DesiredSize.Height - StartMenu.Covered))); over.Children.Add(box); over.Visibility = Visibility.Visible;
            if (App.Preview) return; var sc = new ScaleTransform(0.96, 0.96); box.RenderTransform = sc; box.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, Ui.Ms(110))); sc.BeginAnimation(ScaleTransform.ScaleXProperty, Ui.Ease(1, 180)); sc.BeginAnimation(ScaleTransform.ScaleYProperty, Ui.Ease(1, 180));
        }
        internal void PreviewMenu() { if (known.Count > 0) Menu(known[0].App, new Point(150, 150)); }

        // ---- footer: who, and power
        [DllImport("secur32.dll", CharSet = CharSet.Unicode)] static extern bool GetUserNameEx(int kind, StringBuilder s, ref int n);
        FrameworkElement Footer()
        {
            string user = Environment.UserName; var letter = Ui.T(user.Length > 0 ? user.Substring(0, 1).ToUpperInvariant() : "?", 13, null, true); letter.HorizontalAlignment = HorizontalAlignment.Center; var pic = new Ellipse { Width = 30, Height = 30, Fill = Ui.Hover }; var face = new Grid { Width = 30, Height = 30 }; face.Children.Add(pic); face.Children.Add(letter);
            var name = Ui.T(user.Length > 0 ? user.Substring(0, 1).ToUpperInvariant() + user.Substring(1) : "", 13, null, false).At(10, 0, 0, 0); var who = Hover(face); who.Padding = new Thickness(4, 2, 4, 2); who.CornerRadius = new CornerRadius(19); who.ToolTip = "Your account"; who.HorizontalAlignment = HorizontalAlignment.Left; who.MouseLeftButtonUp += delegate { StartMenu.Leave(delegate { Apps.Open("ms-settings:yourinfo", null); }); };
            var ui = Body.Dispatcher; ThreadPool.QueueUserWorkItem(delegate
            {
                string full = null; BitmapSource shot = null;
                try { int n = 200; var s = new StringBuilder(n); if (GetUserNameEx(3, s, ref n) && s.ToString().Trim() != "") full = s.ToString().Trim().Split(' ')[0]; } catch { }
                try
                {
                    string sid; using (var id = System.Security.Principal.WindowsIdentity.GetCurrent()) sid = id.User.Value;
                    using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\AccountPicture\Users\" + sid))
                    { string p = k == null ? null : (k.GetValue("Image96") ?? k.GetValue("Image64") ?? k.GetValue("Image208")) as string; if (p != null && File.Exists(p)) using (var f = File.OpenRead(p)) { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelWidth = 64; b.StreamSource = f; b.EndInit(); b.Freeze(); shot = b; } }
                }
                catch (Exception e) { Log.Write("user picture: " + e.Message); }
                ui.BeginInvoke(new Action(delegate { if (full != null) { who.ToolTip = full + " \u2013 your account"; letter.Text = full.Substring(0, 1).ToUpperInvariant(); } if (shot != null) { pic.Fill = new ImageBrush(shot) { Stretch = Stretch.UniformToFill }; letter.Visibility = Visibility.Collapsed; } }));
            });
            var power = Ui.Row(Round("\uE713", "Settings", null, () => SettingsHub.Open("")), new Border { Width = 1, Height = 18, Background = Ui.Line, Margin = new Thickness(6, 0, 6, 0) },
                Round("\uE72E", "Lock", null, () => LockShow.Lock()), Round("\uE708", "Sleep", null, () => Farewell.Sleep()),
                Round("\uE777", "Restart", "Restart?", () => Apps.Open("shutdown.exe", "/r /t 0")), Round("\uE7E8", "Shut down", "Shut down?", () => Apps.Open("shutdown.exe", "/s /t 0"))); power.HorizontalAlignment = HorizontalAlignment.Right;
            var g = Ui.Row(who, power); g.Height = 38; g.HorizontalAlignment = HorizontalAlignment.Center; return g;
        }
        Border Round(string glyph, string tip, string ask, Action act)
        {
            var i = Ui.I(glyph, 14); var t = Ui.T(ask ?? "", 12.5, null, true).At(8, 0, 0, 0); t.Visibility = Visibility.Collapsed; var inner = Ui.Row(i, t); inner.HorizontalAlignment = HorizontalAlignment.Center; var b = Hover(inner); b.Height = 34; b.MinWidth = 38; b.Padding = new Thickness(10, 0, 10, 0); b.ToolTip = tip; bool armed = false; DateTime since = DateTime.MinValue;
            Brush normal = b.Background, dark = Ui.B(255, 16, 20, 30); DispatcherTimer off = null; Action calm = delegate { if (off != null) off.Stop(); if (!armed) return; armed = false; b.Background = normal; t.Visibility = Visibility.Collapsed; i.Foreground = Ui.White; };
            if (ask != null) { calmPower.Add(calm); off = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) }; off.Tick += delegate { calm(); }; }
            b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true; if (ask != null && !armed) { foreach (Action a in calmPower) a(); armed = true; since = DateTime.Now; b.Background = Ui.AccentB; i.Foreground = t.Foreground = dark; t.Visibility = Visibility.Visible; off.Start(); return; }
                if (ask != null && (DateTime.Now - since).TotalMilliseconds < 450) return;   // a double click is not a confirmation
                calm(); StartMenu.Leave(act);
            }; return b;
        }
    }
}

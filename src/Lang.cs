using System; using System.Collections.Generic; using System.Diagnostics; using System.Globalization; using System.IO; using System.Linq; using System.Text; using System.Text.RegularExpressions; using System.Threading.Tasks; using System.Windows; using System.Windows.Controls; using Microsoft.Win32;
namespace Halo
{
    // The language of Halo. The code is written in English; every text on the screen passes through HaloText, which looks up the line of the chosen language.
    // A line without a translation simply stays English. Numbers are left out of the search, so "3 apps" and "12 apps" are one line: "# apps".
    static class Lang
    {
        public class Tongue { public string Id, Name; public Func<string> Lines; public bool Ready { get { return Lines == null || Parse(Lines()).Count >= 500; } } }   // Ready: enough is translated to offer it
        public static readonly Tongue[] All = { new Tongue { Id = "en", Name = "English" }, new Tongue { Id = "nl", Name = "Nederlands", Lines = () => LangNl.Lines } };
        static Dictionary<string, string> table; static string at = "en"; static readonly Regex number = new Regex(@"\d+(?:[.,:]\d+)*", RegexOptions.CultureInvariant);
        public static string Now { get { return at; } }
        // "" in the settings: the language of Windows when Halo knows it, otherwise English.
        internal static string Choose(string wish, string windows) { foreach (string s in new[] { wish ?? "", windows ?? "" }) { string two = s.Split('-')[0].ToLowerInvariant(); if (All.Any(t => t.Id == two)) return two; } return "en"; }
        public static void Load(string id)
        {
            Tongue t = All.FirstOrDefault(x => x.Id == id) ?? All[0]; at = t.Id; table = t.Lines == null ? null : Parse(t.Lines());
        }
        public static void Begin() { string id = Choose(Config.Now.Language, App.Preview ? "en" : CultureInfo.CurrentUICulture.Name); Load(All.Any(t => t.Id == id && t.Ready) ? id : "en"); }
        internal static Dictionary<string, string> Parse(string lines)   // English = other language, one per line
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal); foreach (string l in lines.Split('\n')) { int i = l.IndexOf(" = ", StringComparison.Ordinal); if (i > 0) d[l.Substring(0, i).Trim().Replace("\\n", "\n")] = l.Substring(i + 3).Trim().Replace("\\n", "\n"); } return d;
        }
        public static string T(string s) { return table == null || string.IsNullOrEmpty(s) || s.Length > 600 ? s : Find(table, s); }
        internal static string Find(Dictionary<string, string> d, string s)
        {
            string r; string body = s.Trim(); if (body == "") return s; if (d.TryGetValue(body, out r)) return s.Replace(body, r);
            // several short facts in one line, each with its own translation
            foreach (string cut in new[] { "  \u00B7  ", " \u00B7 " }) if (body.Contains(cut)) return string.Join(cut, body.Split(new[] { cut }, StringSplitOptions.None).Select(p => Find(d, p)));
            foreach (string end in new[] { "\u2026", "...", ".", ":", "?" }) if (body.Length > end.Length && body.EndsWith(end, StringComparison.Ordinal) && d.TryGetValue(body.Substring(0, body.Length - end.Length), out r)) return s.Replace(body, r + end);
            if (body.Any(char.IsDigit))
            {
                var had = new List<string>(); string key = number.Replace(body, m => { had.Add(m.Value); return "#"; }); int n = 0;
                if (d.TryGetValue(key, out r) && r.Count(c => c == '#') == had.Count) return s.Replace(body, Regex.Replace(r, "#", m => had[n++]));
            }
            return s;
        }

        // ---------------------------------------------------------------- the page in the settings
        static List<string> Installed()   // the display languages that this Windows has
        {
            var l = new List<string>(); try { using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\MUI\UILanguages")) if (k != null) l.AddRange(k.GetSubKeyNames()); } catch (Exception e) { Log.Write("languages: " + e.Message); } return l;
        }
        internal static string Windows { get { try { using (var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop")) { var v = k == null ? null : (k.GetValue("PreferredUILanguagesPending") ?? k.GetValue("PreferredUILanguages")) as string[]; if (v != null && v.Length > 0) return v[0]; } } catch (Exception) { } return CultureInfo.InstalledUICulture.Name; } }
        static string Name(string tag) { try { var c = CultureInfo.GetCultureInfo(tag); string n = c.NativeName; return char.ToUpper(n[0], c) + n.Substring(1); } catch (CultureNotFoundException) { return tag; } }
        static bool Good(string tag) { return Regex.IsMatch(tag ?? "", "^[A-Za-z]{2,3}(-[A-Za-z0-9]{2,8}){0,3}$"); }
        // The documented way (International module of Windows itself). Works for this user only and from the next sign-in.
        static bool SetWindows(string tag)
        {
            if (App.Preview || !Good(tag)) return false; var i = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"), "-NoProfile -NonInteractive -Command \"Set-WinUILanguageOverride -Language '" + tag + "'\"") { UseShellExecute = false, CreateNoWindow = true };
            using (var p = Process.Start(i)) return p.WaitForExit(30000) && p.ExitCode == 0;
        }
        public static void Page(SetPage p)
        {
            var have = All.Select(t => t.Id).ToArray(); p.Section("Halo");
            var auto = p.Switch("\uE774", "Same language as Windows", "Halo follows Windows when it knows the language", () => string.IsNullOrEmpty(Config.Now.Language), v => { Config.Now.Language = v ? "" : at; p.View.Save(); Change(); }); var rows = new List<UIElement>(); if (All.Count(t => t.Ready) > 1) rows.Add(auto);
            foreach (Tongue t in All.Where(x => x.Ready)) { string id = t.Id; bool on = id == at; var b = SetTap.Button(on ? "In use" : "Use", null, on ? 0 : 1); b.IsEnabled = !on; b.Go = delegate { Config.Now.Language = id; p.View.Save(); Change(); }; rows.Add(new SetLine("\uE8C1", t.Name, null, b)); }
            p.Card(rows.ToArray());
            p.Section("Windows"); string now = Windows; var list = new List<UIElement>(); foreach (string s in Installed())
            {
                string tag = s; bool on = string.Equals(tag, now, StringComparison.OrdinalIgnoreCase); var b = SetTap.Button(on ? "In use" : "Use", null, on ? 0 : 1); b.IsEnabled = !on; var line = new SetLine("\uE8C1", Name(tag), on ? "Windows and most apps" : "From the next time you sign in", b);
                b.Go = delegate { b.IsEnabled = false; line.Say("One moment\u2026"); var ui = p.Dispatcher; Task.Run(() => { bool ok = false; try { ok = SetWindows(tag); } catch (Exception e) { Log.Write("languages: " + e.Message); } ui.BeginInvoke(new Action(delegate { b.IsEnabled = !ok; line.Say(ok ? "Sign out and in again to see it" : "Windows did not accept this"); })); }); }; list.Add(line);
            }
            if (list.Count > 0) p.Card(list.ToArray());
        }
        // The bar, dock and settings are made again; what was drawn before keeps its old words otherwise.
        static void Change() { Begin(); if (App.Preview) return; Application.Current.Dispatcher.BeginInvoke(new Action(delegate { App.PartsChanged(""); SettingsHub.Restart(); })); }
        public static void Checks(Dictionary<string, Action> all)
        {
            all["lang-check"] = delegate
            {
                var o = new StringBuilder(); int bad = 0; Action<string, bool> ok = (n, r) => { if (!r) bad++; o.AppendLine((r ? "ok    " : "FAIL  ") + n); }; Test(ok);
                foreach (Tongue t in All.Where(t => t.Lines != null)) foreach (var x in Parse(t.Lines())) if (x.Key.Count(c => c == '#') != x.Value.Count(c => c == '#')) ok(t.Id + ": numbers do not match in \"" + x.Key + "\"", false);
                o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); File.WriteAllText(Path.Combine(App.outDir, "lang-check.txt"), o.ToString());
            };
        }
        internal static void Test(Action<string, bool> ok)
        {
            var d = Parse("Settings = Instellingen\n# apps = # apps\nabout # s left = nog ongeveer # s\r\nSave = Bewaren\nVersion = Versie"); ok("a word", Find(d, "Settings") == "Instellingen"); ok("spaces stay", Find(d, " Save ") == " Bewaren "); ok("with dots", Find(d, "Save\u2026") == "Bewaren\u2026");
            ok("numbers", Find(d, "about 12 s left") == "nog ongeveer 12 s"); ok("two facts", Find(d, "about 1.5 s left  \u00B7  Settings") == "nog ongeveer 1.5 s  \u00B7  Instellingen"); ok("unknown stays", Find(d, "My song 7") == "My song 7" && Find(d, "") == "");
            ok("choice", Choose("", "nl-NL") == "nl" && Choose("en", "nl-NL") == "en" && Choose("", "ja-JP") == "en" && Choose(null, null) == "en"); ok("tags", Good("nl-NL") && Good("zh-Hans-CN") && !Good("x'; calc") && !Good(""));
        }
    }

    // A line of text that Halo wrote itself. What comes from somebody else (a file name, a song, a message) is shown with Raw and is never translated.
    class HaloText : TextBlock
    {
        bool raw; public bool Raw { get { return raw; } set { raw = value; CoerceValue(TextProperty); } }
        static HaloText() { TextProperty.OverrideMetadata(typeof(HaloText), new FrameworkPropertyMetadata("", null, delegate(DependencyObject o, object v) { string s = v as string ?? ""; return ((HaloText)o).raw ? s : Lang.T(s); })); }
    }
    public partial class Config { public string Language { get; set; } }
}

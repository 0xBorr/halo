using System; using System.Diagnostics; using System.IO; using System.Linq; using System.Text.RegularExpressions; using Microsoft.Win32;
namespace Halo
{
    // A web search in the browser that Windows opens links with. The browser uses the search engine that is set in the browser itself.
    static class Web
    {
        static readonly string[] chromium = { "brave", "chrome", "msedge", "vivaldi", "opera", "chromium", "thorium" }, gecko = { "firefox", "librewolf", "waterfox", "floorp" };
        static string Clean(string s) { return Regex.Replace(s ?? "", "[\\x00-\\x1f]+", " ").Trim(); }
        // What to give the browser; null = this browser cannot take a bare search.
        internal static string Args(string exe, string words)
        {
            string n = Path.GetFileNameWithoutExtension(exe ?? "").ToLowerInvariant(), q = Clean(words); if (q == "") return null;
            if (chromium.Contains(n)) return "--single-argument ? " + q;   // everything after the switch is one text, so nothing in it can become another switch
            if (gecko.Contains(n)) return "-search \"" + q.Replace("\"", "").TrimEnd('\\') + "\""; return null;
        }
        internal static string Exe(string command) { Match m = Regex.Match(command ?? "", "^\\s*(?:\"([^\"]+)\"|(\\S+\\.exe))", RegexOptions.IgnoreCase); return m.Success ? m.Groups[1].Value + m.Groups[2].Value : null; }
        static string Browser()
        {
            try
            {
                string id = Registry.GetValue("HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\Shell\\Associations\\UrlAssociations\\https\\UserChoice", "ProgId", null) as string; if (string.IsNullOrEmpty(id)) return null;
                using (var k = Registry.ClassesRoot.OpenSubKey(id + "\\shell\\open\\command")) { string f = k == null ? null : Exe(k.GetValue(null) as string); return f != null && File.Exists(f) ? f : null; }
            }
            catch (Exception e) { Log.Write("browser: " + e.Message); return null; }
        }
        internal static string Usual() { return Browser(); }   // the one Windows opens links with
        public static string Name { get { string f = Browser(); if (f == null) return "Web"; string n = Path.GetFileNameWithoutExtension(f).ToLowerInvariant(); return n == "msedge" ? "Edge" : char.ToUpper(n[0]) + n.Substring(1); } }
        public static void Search(string words)
        {
            string f = Browser(), a = f == null ? null : Args(f, words);
            if (a != null) try { Process.Start(new ProcessStartInfo(f, a) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(f) }); return; } catch (Exception e) { Log.Write("web search: " + e.Message); }
            Apps.Open("https://www.google.com/search?q=" + Uri.EscapeDataString(Clean(words)), null);
        }
    }
}

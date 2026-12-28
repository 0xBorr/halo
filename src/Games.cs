using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace Halo
{
    // Installed Steam and Epic games. Windows only knows the ones that got a Start shortcut, so Halo reads the launchers' own lists.
    public static class Games
    {
        const string Shell = "shell:AppsFolder\\";
        static readonly Dictionary<string, string> art = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);   // game address -> picture or program
        public static bool Is(string id) { return id != null && (id.StartsWith("steam://rungameid/", StringComparison.OrdinalIgnoreCase) || id.StartsWith("com.epicgames.launcher://apps/", StringComparison.OrdinalIgnoreCase)); }
        // A game's address works by itself, with or without a Start shortcut.
        public static string Address(string target) { return target != null && target.StartsWith(Shell, StringComparison.OrdinalIgnoreCase) && Is(target.Substring(Shell.Length)) ? target.Substring(Shell.Length) : target; }

        public static List<AppItem> Installed()
        {
            var l = new List<AppItem>(); try { ReadTimes(); } catch (Exception e) { Log.Write("steam times: " + e.Message); } try { Steam(l); } catch (Exception e) { Log.Write("steam games: " + e.Message); } try { Epic(l); } catch (Exception e) { Log.Write("epic games: " + e.Message); } return l;
        }
        static string Value(string text, string key) { Match m = Regex.Match(text, "\"" + key + "\"\\s*:?\\s*\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.IgnoreCase); return m.Success ? Regex.Replace(m.Groups[1].Value, "\\\\(.)", "$1") : ""; }
        static void Add(List<AppItem> l, string name, string id, string picture) { if (name == "") return; l.Add(new AppItem { Name = name, Id = id }); if (picture != null) lock (art) art[id] = picture; }
        static void Steam(List<AppItem> l)
        {
            string root = Registry.GetValue("HKEY_CURRENT_USER\\Software\\Valve\\Steam", "SteamPath", null) as string; if (string.IsNullOrEmpty(root)) return; root = root.Replace('/', '\\');
            var folders = new List<string> { root }; string list = Path.Combine(root, "steamapps\\libraryfolders.vdf");
            if (File.Exists(list)) foreach (Match m in Regex.Matches(File.ReadAllText(list), "\"path\"\\s*\"((?:[^\"\\\\]|\\\\.)*)\"")) folders.Add(m.Groups[1].Value.Replace("\\\\", "\\"));
            foreach (string f in folders.Select(x => x.TrimEnd('\\')).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                string apps = Path.Combine(f, "steamapps"); if (!Directory.Exists(apps)) continue;
                foreach (string file in Directory.GetFiles(apps, "appmanifest_*.acf"))
                {
                    string t = File.ReadAllText(file), id = Value(t, "appid"); int flags; if (id == "" || id == "228980" || !int.TryParse(Value(t, "StateFlags"), out flags) || (flags & 4) == 0) continue;   // 4 = installed
                    Add(l, Value(t, "name"), "steam://rungameid/" + id, Cover(root, id));
                }
            }
        }
        // When each Steam game was last played, from Steam's own list on this PC. Read again in the background when Start opens.
        static Dictionary<string, long> played = new Dictionary<string, long>(); static DateTime timed; static int timing;
        public static long Played(string id) { long t; var p = played; return id != null && id.StartsWith("steam://rungameid/", StringComparison.OrdinalIgnoreCase) && p.TryGetValue(id.Substring(18), out t) ? t : 0; }
        internal static void Times(string text, Dictionary<string, long> into)
        {
            foreach (Match m in Regex.Matches(text, "\"(\\d+)\"\\s*\\{[^{}]*?\"LastPlayed\"\\s*\"(\\d+)\"")) { long t, o; if (long.TryParse(m.Groups[2].Value, out t) && (!into.TryGetValue(m.Groups[1].Value, out o) || o < t)) into[m.Groups[1].Value] = t; }
        }
        static void ReadTimes()
        {
            string root = Registry.GetValue("HKEY_CURRENT_USER\\Software\\Valve\\Steam", "SteamPath", null) as string; if (string.IsNullOrEmpty(root)) return; string users = Path.Combine(root.Replace('/', '\\'), "userdata"); if (!Directory.Exists(users)) return;
            var l = new Dictionary<string, long>(); foreach (string u in Directory.GetDirectories(users)) { string f = Path.Combine(u, "config\\localconfig.vdf"); if (File.Exists(f)) try { Times(File.ReadAllText(f), l); } catch (IOException) { } } played = l;
        }
        public static void Times()
        {
            if (App.Preview || (DateTime.Now - timed).TotalSeconds < 60 || System.Threading.Interlocked.Exchange(ref timing, 1) == 1) return; timed = DateTime.Now;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate { try { ReadTimes(); } catch (Exception e) { Log.Write("steam times: " + e.Message); } finally { timing = 0; } });
        }
        static string Cover(string root, string id)
        {
            string d = Path.Combine(root, "appcache\\librarycache\\" + id); if (!Directory.Exists(d)) return null;
            foreach (string n in new[] { "library_600x900.jpg", "library_capsule.jpg", "header.jpg", "library_header.jpg" }) { string f = Directory.GetFiles(d, n, SearchOption.AllDirectories).FirstOrDefault(); if (f != null) return f; }
            return null;
        }
        static void Epic(List<AppItem> l)
        {
            string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Epic\\EpicGamesLauncher\\Data\\Manifests"); if (!Directory.Exists(d)) return;
            foreach (string file in Directory.GetFiles(d, "*.item"))
            {
                string t = File.ReadAllText(file); if (!Regex.IsMatch(t, "\"bIsApplication\"\\s*:\\s*true") || Regex.IsMatch(t, "\"bIsIncompleteInstall\"\\s*:\\s*true")) continue;
                string dir = Value(t, "InstallLocation"), exe = Value(t, "LaunchExecutable"), app = Value(t, "AppName"), ns = Value(t, "CatalogNamespace"), item = Value(t, "CatalogItemId"); if (app == "" || !Directory.Exists(dir)) continue;
                string key = ns != "" && item != "" ? Uri.EscapeDataString(ns + ":" + item + ":" + app) : app; string path = exe == "" ? null : Path.Combine(dir, exe.Replace('/', '\\'));
                Add(l, Value(t, "DisplayName"), "com.epicgames.launcher://apps/" + key + "?action=launch&silent=true", File.Exists(path) ? path : null);
            }
        }
        // The picture for a game without a shortcut: its cover, cut square around the middle.
        public static BitmapSource Icon(string target, int px)
        {
            string id = Address(target), f; if (!Is(id)) return null; lock (art) if (!art.TryGetValue(id, out f)) return null;
            try
            {
                if (f.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return N.Icon(f, px); if (!File.Exists(f)) return null;
                var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.UriSource = new Uri(f); b.EndInit(); int s = Math.Min(b.PixelWidth, b.PixelHeight);
                var c = new CroppedBitmap(b, new Int32Rect((b.PixelWidth - s) / 2, (int)((b.PixelHeight - s) * 0.4), s, s)); double k = (double)px / s; var w = new WriteableBitmap(new FormatConvertedBitmap(new TransformedBitmap(c, new System.Windows.Media.ScaleTransform(k, k)), System.Windows.Media.PixelFormats.Pbgra32, null, 0)); w.Freeze(); return w;
            }
            catch (Exception e) { Log.Write("game picture: " + e.Message); return null; }
        }
        public static void Test(string file)   // read-only: the list and which ones have a picture
        {
            File.WriteAllLines(file, Installed().OrderBy(a => a.Name).Select(a => a.Name + " | " + a.Id + " | " + (Icon(a.Id, 64) != null ? "picture" : "no picture")));
        }
    }
}

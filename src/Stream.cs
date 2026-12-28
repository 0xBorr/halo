using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace Halo
{
    class StreamTo { public string Id, Name, Url, Host, Words; }
    class StreamBrowser { public string Name = "", Exe = "", Stem = ""; public bool Fox { get { return Stem == "firefox" || Stem == "librewolf" || Stem == "waterfox" || Stem == "floorp"; } } }

    // Films and series as apps, each in its own clean window of the user's own browser. Never Edge.
    static class FilmWeb
    {
        const string Head = "Halo.Stream.", Tail = "!App";
        public static readonly StreamTo[] All = {
            S("netflix", "Netflix", "https://www.netflix.com/", "films,series"), S("disney", "Disney+", "https://www.disneyplus.com/", "disney plus,disneyplus,films,series"), S("prime", "Prime Video", "https://www.primevideo.com/", "amazon prime,films,series"), S("youtube", "YouTube", "https://www.youtube.com/", "videos,filmpjes"),
            S("videoland", "Videoland", "https://www.videoland.com/", "rtl,films,series"), S("npo", "NPO Start", "https://npo.nl/start", "uitzending gemist,televisie,tv"), S("hbo", "HBO Max", "https://www.hbomax.com/", "films,series"), S("apple", "Apple TV", "https://tv.apple.com/", "films,series"), S("plex", "Plex", "https://app.plex.tv/desktop", "films,series,media server") };
        static StreamTo S(string id, string name, string url, string words) { return new StreamTo { Id = id, Name = name, Url = url, Host = new Uri(url).Host.Replace("www.", ""), Words = words }; }
        public static string IdOf(StreamTo s) { return Head + s.Id + Tail; }
        public static bool Is(string id) { return id != null && id.StartsWith(Head, StringComparison.OrdinalIgnoreCase); }
        public static StreamTo Find(string id) { return Is(id) ? All.FirstOrDefault(s => IdOf(s).Equals(id, StringComparison.OrdinalIgnoreCase)) : null; }
        // For the list of apps in search.
        public static List<AppItem> Items() { return All.Where(s => Config.Now.Streaming.On.Contains(s.Id)).Select(s => new AppItem { Name = s.Name, Id = IdOf(s) }).ToList(); }

        // ---- the browser
        static readonly string[] known = { "brave", "Brave", "chrome", "Chrome", "vivaldi", "Vivaldi", "opera", "Opera", "firefox", "Firefox", "librewolf", "LibreWolf", "waterfox", "Waterfox", "floorp", "Floorp" };
        internal static StreamBrowser Make(string exe) { string f = PathGuard.Tidy(exe); if (f == null) return null; string stem = Path.GetFileNameWithoutExtension(f).ToLowerInvariant(); int i = Array.IndexOf(known, stem); if (i < 0 || i % 2 != 0) return null; return new StreamBrowser { Exe = f, Stem = stem, Name = stem == "opera" && f.IndexOf("Opera GX", StringComparison.OrdinalIgnoreCase) >= 0 ? "Opera GX" : known[i + 1] }; }
        // Every browser on this PC that can do this, the best choice first. Edge is never one of them.
        public static Func<List<StreamBrowser>> Browsers = Look;
        static List<StreamBrowser> Look()
        {
            var l = new List<StreamBrowser>(); foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine }) try { using (var k = root.OpenSubKey("Software\\Clients\\StartMenuInternet")) if (k != null) foreach (string n in k.GetSubKeyNames()) using (var c = k.OpenSubKey(n + "\\shell\\open\\command")) { StreamBrowser b = c == null ? null : Make(Web.Exe(c.GetValue(null) as string ?? "") ?? c.GetValue(null) as string); if (b != null && File.Exists(b.Exe) && !l.Exists(x => Fp.Same(x.Exe, b.Exe))) l.Add(b); } } catch (Exception e) { Log.Write("browsers: " + e.Message); } return l.OrderBy(b => Array.IndexOf(known, b.Stem)).ToList();
        }
        // The one the user chose, else the one Windows opens links with, else the best that is there.
        internal static StreamBrowser Choose(List<StreamBrowser> l, string wish, string usual) { return l.Find(b => !string.IsNullOrEmpty(wish) && Fp.Same(b.Exe, wish)) ?? l.Find(b => usual != null && Fp.Same(b.Exe, usual)) ?? l.FirstOrDefault(); }
        public static StreamBrowser Now { get { return Choose(Browsers(), Config.Now.Streaming.Browser, App.Preview ? null : Web.Usual()); } }
        internal static string Args(StreamBrowser b, string url) { return b.Fox ? "-new-window " + url : "--app=" + url; }

        // Brave only plays these services after you allowed Google's Widevine once; it then keeps it in this folder.
        internal static bool Allowed(string user) { return CleanDisk.List(Path.Combine(user, "WidevineCdm")).Any(e => e.Dir && File.Exists(Path.Combine(user, "WidevineCdm", e.Name, "_platform_specific\\win_x64\\widevinecdm.dll"))); }
        public static Func<StreamBrowser, bool> Ready = b => b.Stem != "brave" || Allowed(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BraveSoftware\\Brave-Browser\\User Data"));

        internal static Action<string, string> Run = (exe, args) => { if (App.Preview) return; Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe) }); };
        // True when this was one of ours. Without a fitting browser the page that explains it opens instead.
        public static bool Take(string id)
        {
            StreamTo s = Find(id); if (s == null) return Is(id); StreamBrowser b = Now; if (b == null) { SettingsHub.Open("setup", "Find an app"); return true; }
            try { Run(b.Exe, Args(b, s.Url)); } catch (Exception e) { Log.Write("films: " + e.Message); SettingsHub.Open("setup", "Find an app"); } return true;
        }

        // ---- which window belongs to which service. A browser gives such a window its own name with the address in it.
        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IStore { [PreserveSig] int GetCount(out int n); [PreserveSig] int GetAt(int i, out KEY k); [PreserveSig] int GetValue(ref KEY k, out PROP v); }
        [StructLayout(LayoutKind.Sequential)] struct KEY { public Guid Fmt; public int Pid; } [StructLayout(LayoutKind.Sequential)] struct PROP { public ushort Vt, a, b, c; public IntPtr P, Q; }
        [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr h, ref Guid iid, out IStore s); [DllImport("ole32.dll")] static extern int PropVariantClear(ref PROP v);
        static string NameOf(IntPtr h)
        {
            Guid g = typeof(IStore).GUID; IStore s; if (SHGetPropertyStoreForWindow(h, ref g, out s) != 0 || s == null) return null; try { var k = new KEY { Fmt = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), Pid = 5 }; PROP v; if (s.GetValue(ref k, out v) != 0) return null; try { return v.Vt == 31 ? Marshal.PtrToStringUni(v.P) : null; } finally { PropVariantClear(ref v); } } finally { Marshal.ReleaseComObject(s); }
        }
        internal static StreamTo Fits(string window) { if (string.IsNullOrEmpty(window)) return null; return All.FirstOrDefault(s => { int i = window.IndexOf(s.Host, StringComparison.OrdinalIgnoreCase); return i >= 0 && (i == 0 || window[i - 1] == '.' || window[i - 1] == '_') && (i + s.Host.Length == window.Length || window[i + s.Host.Length] == '_'); }); }
        public static string Owner(IntPtr h, string exe) { int i = Array.IndexOf(known, exe); if (i < 0 || i % 2 != 0 || i > 6) return null; try { StreamTo s = Fits(NameOf(h)); return s == null ? null : IdOf(s); } catch (Exception e) { Log.Write("film window: " + e.Message); return null; } }
    }

    // Halo's own drawings for them: what you do there, not the logos of the companies.
    public static partial class Icons
    {
        static Drawing Streamed(string id)
        {
            StreamTo s = FilmWeb.Find(id); if (s == null) return null; switch (s.Id)
            {
                case "netflix": return Tiled("#4A1518", "#17080A", c => { c.DrawRoundedRectangle(null, Line(Solid("#FF5A5F"), 5), new Rect(24, 28, 52, 36), 6, 6); Stroke(c, Solid("#FF5A5F"), 5, "M38 74 H62"); c.DrawGeometry(White, null, Path_("M44.5 37.5 L58.5 46 L44.5 54.5 Z")); });
                case "disney": return Tiled("#2E63D8", "#0B1E5C", c => { var moon = Geometry.Combine(new EllipseGeometry(new Point(47, 52), 24, 24), new EllipseGeometry(new Point(57, 45), 21, 21), GeometryCombineMode.Exclude, null); moon.Freeze(); c.DrawGeometry(Solid("#FFE9A8"), null, moon); Star(c, 63, 40, 11); Star(c, 72, 60, 5.5); });
                case "prime": return Tiled("#4CC3F2", "#1277BE", c => { Round(c, White, 24, 44, 52, 32, 5); c.PushTransform(new RotateTransform(-9, 24, 42)); Round(c, White, 24, 29, 52, 12, 3); foreach (double x in new[] { 32.0, 48, 64 }) c.DrawGeometry(Solid("#1277BE"), null, Path_("M" + Nr(x) + " 29 H" + Nr(x + 7) + " L" + Nr(x + 2) + " 41 H" + Nr(x - 5) + " Z")); c.Pop(); c.DrawGeometry(Solid("#1277BE"), null, Path_("M45 52.5 L58 60 L45 67.5 Z")); });
                case "youtube": return Tiled("#FF6A5C", "#D92A24", c => { Dot(c, White, 50, 41, 17); c.DrawGeometry(Solid("#D92A24"), null, Path_("M45 32.5 L59 41 L45 49.5 Z")); Stroke(c, Solid("#80FFFFFF"), 5, "M26 71 H74"); Stroke(c, White, 5, "M26 71 H45"); Dot(c, White, 46, 71, 5); });
                case "videoland": return Tiled("#FF7A59", "#D9265A", c => { c.PushTransform(new RotateTransform(-14, 50, 50)); var t = Geometry.Combine(new RectangleGeometry(new Rect(22, 34, 56, 32), 5, 5), new GeometryGroup { Children = { new EllipseGeometry(new Point(22, 50), 6, 6), new EllipseGeometry(new Point(78, 50), 6, 6) } }, GeometryCombineMode.Exclude, null); t.Freeze(); c.DrawGeometry(White, null, t); foreach (double y in new[] { 38.5, 46, 53.5, 61 }) Dot(c, Solid("#E23B5A"), 62, y, 1.9); c.DrawGeometry(Solid("#E23B5A"), null, Path_("M38 42 L51 50 L38 58 Z")); c.Pop(); });
                case "npo": return Tiled("#FFA04A", "#EF6410", c => { Stroke(c, White, 4.5, "M50 37 L38 23 M50 37 L62 23"); Round(c, White, 23, 36, 54, 38, 9); Round(c, Solid("#EF6410"), 29, 42, 32, 26, 5); Dot(c, Solid("#EF6410"), 69, 48, 3); Dot(c, Solid("#EF6410"), 69, 58, 3); });
                case "hbo": return Tiled("#8A63F2", "#3A1A8C", c => { Dot(c, White, 50, 50, 26); foreach (int i in new[] { 0, 1, 2, 3, 4 }) { double a = -Math.PI / 2 + i * Math.PI * 2 / 5; Dot(c, Solid("#5B36BE"), 50 + 15 * Math.Cos(a), 50 + 15 * Math.Sin(a), 5.6); } Dot(c, Solid("#5B36BE"), 50, 50, 3); });
                case "apple": return Tiled("#5A6172", "#1B1E27", c => { Round(c, White, 37, 21, 26, 58, 12); Dot(c, Solid("#2B303C"), 50, 36, 8); Dot(c, White, 50, 36, 3.4); foreach (double y in new[] { 52.0, 62 }) { Dot(c, Solid("#2B303C"), 45, y, 3); Dot(c, Solid("#2B303C"), 55, y, 3); } });
                case "plex": return Tiled("#FFCE54", "#E29A0C", c => { Brush k = Solid("#2A2410"); Round(c, k, 25, 27, 9, 40, 2.5); Round(c, k, 37, 33, 9, 34, 2.5); c.PushTransform(new RotateTransform(-14, 54, 67)); Round(c, k, 51, 28, 9, 39, 2.5); c.Pop(); Round(c, k, 22, 70, 56, 5, 2.5); });
            } return null;
        }
        static string Nr(double v) { return v.ToString(System.Globalization.CultureInfo.InvariantCulture); }
        static void Star(DrawingContext c, double x, double y, double r) { double q = r * 0.2; c.DrawGeometry(White, null, Path_("M" + Nr(x) + " " + Nr(y - r) + " L" + Nr(x + q) + " " + Nr(y - q) + " L" + Nr(x + r) + " " + Nr(y) + " L" + Nr(x + q) + " " + Nr(y + q) + " L" + Nr(x) + " " + Nr(y + r) + " L" + Nr(x - q) + " " + Nr(y + q) + " L" + Nr(x - r) + " " + Nr(y) + " L" + Nr(x - q) + " " + Nr(y - q) + " Z")); }
    }

    // The "Films" tab.
    static class StreamPage
    {
        public static void Build(SetPage p)
        {
            var l = FilmWeb.Browsers(); var c = Config.Now.Streaming; StreamBrowser now = FilmWeb.Now; Action save = delegate { p.View.Save(); if (!App.Preview) Apps.Load(); };
            if (now == null)
            {
                var some = Ui.Row(); string[] get = { "Brave", "https://brave.com/download/", "Chrome", "https://www.google.com/chrome/", "Firefox", "https://www.mozilla.org/firefox/new/" }; for (int i = 0; i < get.Length; i += 2) { string u = get[i + 1]; var b = SetTap.Button(get[i], () => { if (!App.Preview) Apps.Open(u, null); }, 0); b.Margin = new Thickness(i == 0 ? 0 : 8, 0, 0, 0); some.Children.Add(b); }
                p.Card(new SetLine("\uE774", AppPages.Films, "There is no browser on this PC that Halo can use for this; it never uses Edge. Choose one, and its download page opens. After installing it, come back here.", some));
            }
            else p.Card(new SetLine("\uE8B2", AppPages.Films, "Each in its own window, without Edge. You sign in there yourself; your browser remembers it.", l.Count > 1 ? (FrameworkElement)new SetDrop(l.Select(b => b.Name).ToArray(), l.FindIndex(b => b.Exe == now.Exe), n => { c.Browser = l[n].Exe; save(); if (!p.Dead) p.View.Go("apps", null); }) : Ui.T(now.Name, 12.5, Ui.Dim, false)),
                !FilmWeb.Ready(now) ? new SetLine("\uE946", "Brave asks one question first", "The first time you play something, choose Allow when Brave asks about Widevine. Or turn it on at brave://settings/extensions.", null) : null, now.Fox ? new SetLine("\uE946", now.Name + " has no windows for one site", "They open in an ordinary new window and share the place of " + now.Name + " in the dock.", null) : null);
            var rows = new List<UIElement>(); foreach (StreamTo s in FilmWeb.All)
            {
                StreamTo x = s; string id = FilmWeb.IdOf(x); var pic = new Image { Width = 26, Height = 26, Source = Icons.Streamed(x) }; var hold = new Grid { Width = 26, VerticalAlignment = VerticalAlignment.Center }; hold.Children.Add(pic); SetTap pin = null; Func<bool> on = () => Config.Now.Pins.Exists(q => q.Target == "shell:AppsFolder\\" + id);
                Action say = delegate { ((TextBlock)pin.Child).Text = on() ? "In the dock" : "Pin to dock"; }; pin = SetTap.Button("", delegate { if (on()) Config.Now.Pins.RemoveAll(q => q.Target == "shell:AppsFolder\\" + id); else Config.Now.Pins.Add(new Pin { Name = x.Name, Target = "shell:AppsFolder\\" + id, Match = id }); say(); p.View.Save(); if (!App.Preview && App.Tiler != null) App.Tiler.Soon(); }, 0); say();
                var open = SetTap.Button("Open", delegate { if (!App.Preview) FilmWeb.Take(id); }, 0); open.Margin = new Thickness(6, 0, 12, 0); var t = new SetToggle(() => c.On.Contains(x.Id), v => { c.On.Remove(x.Id); if (v) c.On.Add(x.Id); save(); }); rows.Add(new SetLine(hold, x.Name, null, Ui.Row(pin, open, t)) { MinHeight = 50, Tap = t.Flip });
            }
            p.Card(rows.ToArray()); p.Children.Add(AppPages.Small("The switch decides whether Halo\u2019s search shows it. Good to know: some services send less than 4K to browsers other than Edge, whatever Halo does. What yours gets is on the help page of the service.").At(4, 4, 4, 8));
        }
    }
    public static partial class Icons { internal static ImageSource Streamed(StreamTo s) { return Tile("stream:" + s.Id, 26); } }
}

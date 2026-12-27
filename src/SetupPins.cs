using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Text; using System.Text.RegularExpressions; using System.Threading; using System.Windows.Threading; using Microsoft.Win32;
namespace Halo
{
    // The apps that were pinned to the Windows taskbar move to Halo's dock, in the same order. Once, and only while the dock has no apps of its own.
    static class SetupPins
    {
        internal class Seen { public string Name, File, Id; public int At; }   // File: a shortcut. Id: an app from the Store
        // Windows keeps the order in one block: the names of the shortcuts, and for Store apps their id, both in letters of two bytes.
        internal static List<Seen> Order(byte[] block, IEnumerable<string> files)
        {
            var l = new List<Seen>(); block = block ?? new byte[0]; foreach (string f in files) l.Add(new Seen { File = f, Name = Path.GetFileNameWithoutExtension(f), At = Where(block, Path.GetFileName(f)) }); if (l.Any(x => x.At >= 0)) l.RemoveAll(x => x.At < 0); else foreach (Seen x in l) x.At = int.MaxValue;   // a shortcut that is not in the block was taken off long ago
            for (int off = 0; off < 2 && block.Length > off + 1; off++) { string s = Encoding.Unicode.GetString(block, off, (block.Length - off) / 2 * 2); foreach (Match m in Regex.Matches(s, @"(?<![A-Za-z0-9.\-_])[A-Za-z0-9.\-]{3,60}_[a-z0-9]{13}![A-Za-z0-9.\-_]{1,64}")) if (!l.Any(x => x.Id == m.Value)) l.Add(new Seen { Id = m.Value, At = off + m.Index * 2 }); } return l.OrderBy(x => x.At).ToList();
        }
        static int Where(byte[] block, string name)
        {
            for (int off = 0; off < 2 && block.Length > off + 1; off++) { int i = Encoding.Unicode.GetString(block, off, (block.Length - off) / 2 * 2).IndexOf(name, StringComparison.OrdinalIgnoreCase); if (i >= 0) return off + i * 2; } return -1;
        }
        // apps: what Windows lists as installed. link: a shortcut gives its program and what stands behind it.
        internal static List<Pin> Make(List<Seen> seen, List<AppItem> apps, Func<string, string[]> link, Func<string, string, string> match)
        {
            var o = new List<Pin>(); foreach (Seen s in seen)
            {
                AppItem a = s.Id != null ? apps.Find(x => x.Id.Equals(s.Id, StringComparison.OrdinalIgnoreCase)) : apps.Find(x => x.Name.Equals(s.Name, StringComparison.CurrentCultureIgnoreCase)); Pin p = null; if (a != null) p = new Pin { Name = a.Name, Target = "shell:AppsFolder\\" + a.Id, Match = match(a.Id, a.Name) };
                else if (s.File != null) { string[] t = link(s.File); if (t == null) continue; string exe = t[0] ?? ""; if (exe.EndsWith("\\explorer.exe", StringComparison.OrdinalIgnoreCase) || exe == "") p = s.Name == "File Explorer" ? new Pin { Name = s.Name, Target = "shell:AppsFolder\\Microsoft.Windows.Explorer", Match = "explorer" } : null; else p = new Pin { Name = s.Name, Target = string.IsNullOrEmpty(t[1]) ? exe : s.File, Match = Path.GetFileNameWithoutExtension(exe).ToLowerInvariant() }; }
                if (p != null && !string.IsNullOrEmpty(p.Match) && !o.Any(x => x.Match.Equals(p.Match, StringComparison.OrdinalIgnoreCase) || x.Target.Equals(p.Target, StringComparison.OrdinalIgnoreCase))) o.Add(p);
            } return o;
        }
        public static void Begin()
        {
            if (App.Preview || Config.Now.SetupKeep.PinsDone) return; if (Config.Now.Pins.Count > 0) { Config.Now.SetupKeep.PinsDone = true; Config.Save(); return; } Dispatcher ui = Dispatcher.CurrentDispatcher;
            var t = new Thread(delegate ()
            {
                try
                {
                    for (int i = 0; i < 120 && Apps.All.Count == 0; i++) Thread.Sleep(500); string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar"); byte[] block; using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Taskband")) block = k == null ? null : k.GetValue("Favorites") as byte[];
                    var l = Make(Order(block, Directory.Exists(dir) ? Directory.GetFiles(dir, "*.lnk") : new string[0]), Apps.All.ToList(), Link, StartView.MatchFor);
                    ui.BeginInvoke(new Action(delegate { if (Config.Now.SetupKeep.PinsDone) return; Config.Now.SetupKeep.PinsDone = true; if (Config.Now.Pins.Count == 0 && l.Count > 0) { Config.Now.Pins = l; Log.Write("dock: " + l.Count + " apps came from the taskbar"); App.Tiler.Soon(); } Config.Save(); }));
                }
                catch (Exception e) { Log.Write("dock, from the taskbar: " + e.Message); }
            }) { IsBackground = true }; t.SetApartmentState(ApartmentState.STA); t.Start();
        }
        static string[] Link(string f) { try { dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); dynamic l = sh.CreateShortcut(f); return new[] { Environment.ExpandEnvironmentVariables((string)l.TargetPath ?? ""), (string)l.Arguments ?? "" }; } catch (Exception e) { Log.Write("dock, shortcut: " + e.Message); return null; } }

        static void Checks(Dictionary<string, Action> all) { all["pins-check"] = Check; }
        static void Check()
        {
            var o = new StringBuilder(); int bad = 0; Action<string, bool> ok = (s, r) => { if (!r) bad++; o.AppendLine((r ? "ok   " : "FAIL ") + s); }; try
            {
                const string shop = "Example.Store_1234567890abc!App"; var b = new List<byte> { 0, 7, 3 }; Action<string> put = s => { b.AddRange(Encoding.Unicode.GetBytes(s)); b.AddRange(new byte[] { 0, 0, 9, 1 }); }; put("Music.lnk"); b.Add(5); put(shop); put("Editor.lnk"); put("Editor.lnk"); var seen = Order(b.ToArray(), new[] { @"C:\p\Editor.lnk", @"C:\p\Music.lnk", @"C:\p\Old.lnk" });
                ok("the order of the taskbar", string.Join("|", seen.Select(x => x.Id ?? x.Name)) == "Music|" + shop + "|Editor"); ok("no block: the shortcuts that are there", Order(null, new[] { @"C:\p\Editor.lnk" }).Count == 1 && Order(new byte[] { 1 }, new string[0]).Count == 0);
                var apps = new List<AppItem> { new AppItem { Name = "Music", Id = "Music.Desktop" }, new AppItem { Name = "Shop app", Id = shop } }; var pins = Make(seen, apps, f => new[] { @"C:\Apps\Editor.exe", "" }, (id, n) => n.ToLowerInvariant()); ok("pins", pins.Count == 3 && pins[0].Target == "shell:AppsFolder\\Music.Desktop" && pins[1].Name == "Shop app" && pins[2].Target == @"C:\Apps\Editor.exe" && pins[2].Match == "editor");
                ok("a web app keeps its shortcut", Make(new List<Seen> { new Seen { Name = "Site", File = @"C:\p\Site.lnk" } }, apps, f => new[] { @"C:\B\browser_proxy.exe", "--app-id=x" }, (id, n) => n)[0].Target == @"C:\p\Site.lnk"); ok("a broken shortcut is left out", Make(new List<Seen> { new Seen { Name = "X", File = "x" } }, apps, f => null, (id, n) => n).Count == 0);
            }
            catch (Exception e) { ok("no exception: " + e, false); } o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " WRONG"); File.WriteAllText(Path.Combine(App.outDir, "pins-check.txt"), o.ToString());
        }
    }
}

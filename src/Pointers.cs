using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Runtime.InteropServices; using System.Threading; using System.Windows; using System.Windows.Controls; using System.Windows.Media; using System.Windows.Threading; using Microsoft.Win32;
namespace Halo
{
    // Puts Halo's pointers in the place where Windows keeps the choice of the user (HKCU\Control Panel\Cursors) and tells it to read them again. What was there is kept in a file and comes back.
    static class Pointers
    {
        internal static string Root = @"Control Panel\Cursors", Folder; static string Dir { get { return Folder ?? Path.Combine(Config.Dir, "pointers"); } } static string Note { get { return Path.Combine(Dir, "before.txt"); } } static readonly object gate = new object();
        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)] static extern bool Spi(uint a, uint n, IntPtr p, uint f);
        static IEnumerable<string> Names { get { return new[] { "", "Scheme Source" }.Concat(PointerArt.Roles); } }
        static string Mark(PointerSet p) { return p.Shape + "-" + p.Size + "-" + p.Fill.Trim('#') + "-" + p.Edge.Trim('#') + (p.Shadow ? "-s" : "") + "-tip"; }   // tip: since the click is on the tip itself; another name makes them anew

        // Any thread; done says what went wrong, or null. Drawing happens on a thread of its own.
        public static void Apply(Action<string> done)
        {
            if (App.Preview) return; PointerSet c = Config.Now.Pointer; var p = new PointerSet { On = c.On, Shape = c.Shape, Size = c.Size, Fill = c.Fill, Edge = c.Edge, Shadow = c.Shadow }; var ui = Application.Current == null ? null : Application.Current.Dispatcher;
            var t = new Thread(delegate() { string bad = null; try { lock (gate) if (p.On) { string to = Write(p); Set(to); Clean(to); } else Restore(); Fresh(); } catch (Exception e) { bad = "Windows did not take the pointers: " + e.Message; Log.Write("pointers: " + e); } finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); } if (done != null && ui != null) ui.BeginInvoke(new Action(delegate { done(bad); })); }) { IsBackground = true, Name = "pointers", Priority = ThreadPriority.BelowNormal }; t.SetApartmentState(ApartmentState.STA); t.Start();
        }
        // Halo's round pointer comes by itself, once. Somebody who already chose one, here or from another maker, keeps it, and switching it off is for good.
        // What has to happen when Halo starts: "give" (a new PC), "again" (it should be there, but Halo never put it here, or it was taken away with an earlier Halo), "draw" (an older Halo drew it), or "" (nothing).
        internal static string Need(PointerSet p, string now, bool noted, Func<string, bool> there)
        {
            now = now ?? ""; bool plain = now == "" || now.IndexOf("\\cursors\\aero", StringComparison.OrdinalIgnoreCase) >= 0 || now.IndexOf("\\cursors\\arrow", StringComparison.OrdinalIgnoreCase) >= 0; if (!p.Given) return p.On ? "again" : plain ? "give" : "";
            if (!p.On) return ""; if (Mine(now)) return now.IndexOf("\\" + Mark(p) + "\\", StringComparison.OrdinalIgnoreCase) >= 0 && there(now) ? "" : "draw"; return plain && !noted ? "again" : "";   // with a note Halo did put it here, so this one was chosen since
        }
        public static void Give() { Give(true); }
        static void Give(bool first)
        {
            if (App.Preview) return; PointerSet p = Config.Now.Pointer; string now = ""; try { using (var k = Registry.CurrentUser.OpenSubKey(Root)) now = k == null ? "" : k.GetValue("Arrow") as string ?? ""; } catch (Exception e) { Log.Write("pointers: " + e.Message); }
            string need = Need(p, now, File.Exists(Note), File.Exists); bool gave = need == "give"; if (need == "") { if (!p.Given) { p.Given = true; Config.Save(); } return; } if (gave) { p.On = true; p.Shape = Array.IndexOf(PointerArt.Shapes, "Round"); }
            Apply(bad =>
            {
                Log.Write("pointers: " + need + (bad == null ? ", done" : ", " + bad)); if (bad == null) { p.Given = true; Config.Save(); return; }
                if (gave) p.On = false; p.Given = !gave && p.Given; Config.Save(); if (!first) return; var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(25) }; t.Tick += delegate { t.Stop(); Give(false); }; t.Start();   // once more in a moment, and else at the next start
            });
        }
        // Windows' own pointers, or whatever was there. Also for the uninstaller.
        public static void Back() { if (App.Preview) return; try { lock (gate) { Restore(); Fresh(); } } catch (Exception e) { Log.Write("pointers, back: " + e.Message); } }
        static void Fresh() { Spi(0x57, 0, IntPtr.Zero, 0); }   // SPI_SETCURSORS: read the registry again
        // A folder per look, because Windows keeps the files of the old one open for a moment.
        internal static string Write(PointerSet p)
        {
            string to = Path.Combine(Dir, Mark(p)), whole = Path.Combine(to, "ready"); if (File.Exists(whole) && PointerArt.Roles.All(r => File.Exists(Path.Combine(to, FileOf(r))))) return to; Directory.CreateDirectory(to); foreach (string r in PointerArt.Roles) File.WriteAllBytes(Path.Combine(to, FileOf(r)), PointerArt.Make(r, p)); File.WriteAllText(whole, "1"); return to;
        }
        static string FileOf(string role) { return role.ToLowerInvariant() + (PointerArt.Moves(role) ? ".ani" : ".cur"); }
        static void Clean(string keep) { try { foreach (string d in Directory.GetDirectories(Dir)) if (!string.Equals(d, keep, StringComparison.OrdinalIgnoreCase)) Directory.Delete(d, true); } catch (Exception) { } }   // next time, then
        internal static void Set(string folder)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(Root))
            {
                if (!File.Exists(Note)) { Directory.CreateDirectory(Dir); File.WriteAllLines(Note, Names.Select(n => { object v = k.GetValue(n, null, RegistryValueOptions.DoNotExpandEnvironmentNames); if (v == null || v is string && Mine((string)v)) return n + "|-"; return n + "|" + (v is int ? "#" + v : (k.GetValueKind(n) == RegistryValueKind.ExpandString ? "%" : "=") + v); }).ToArray()); }
                foreach (string r in PointerArt.Roles) k.SetValue(r, Path.Combine(folder, FileOf(r)), RegistryValueKind.String); k.SetValue("", "Halo", RegistryValueKind.String); k.SetValue("Scheme Source", 0, RegistryValueKind.DWord);
            }
        }
        static bool Mine(string v) { return v.StartsWith(Dir + "\\", StringComparison.OrdinalIgnoreCase); }
        internal static void Restore()
        {
            if (!File.Exists(Note)) return; using (var k = Registry.CurrentUser.CreateSubKey(Root))
            {
                bool all = (k.GetValue("") as string ?? "") == "Halo"; foreach (string l in File.ReadAllLines(Note))
                {
                    int i = l.IndexOf('|'); if (i < 0 || l.Length < i + 2) continue; string n = l.Substring(0, i), v = l.Substring(i + 2); if (!Names.Contains(n)) continue; bool role = n != "" && n != "Scheme Source"; if (role ? !Mine(k.GetValue(n) as string ?? "") : !all) continue;   // a pointer that was chosen since stays
                    int d; if (l[i + 1] == '=') k.SetValue(n, v, RegistryValueKind.String); else if (l[i + 1] == '%') k.SetValue(n, v, RegistryValueKind.ExpandString); else if (l[i + 1] == '#' && int.TryParse(v, out d)) k.SetValue(n, d, RegistryValueKind.DWord); else k.DeleteValue(n, false);
                }
            }
            File.Delete(Note);
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadImage(IntPtr i, string n, uint type, int w, int h, uint f); [DllImport("user32.dll")] static extern bool DestroyCursor(IntPtr h);
        internal static void Checks(Dictionary<string, Action> all)
        {
            all["pointer-check"] = delegate   // in a corner of the registry of its own; the pointer on the screen is not touched
            {
                var o = new List<string>(); Action<string, bool> Is = (n, ok) => o.Add((ok ? "ok    " : "FAIL  ") + n); string root = Root, folder = Folder; const string corner = @"Software\HaloPointerCheck"; try
                {
                    Root = corner; Folder = Path.Combine(App.outDir, "pointers"); using (var k = Registry.CurrentUser.CreateSubKey(corner)) { k.SetValue("Arrow", @"%SystemRoot%\cursors\aero_arrow.cur", RegistryValueKind.ExpandString); k.SetValue("", "Mine"); k.SetValue("Scheme Source", 2, RegistryValueKind.DWord); }
                    var p = new PointerSet { On = true }; string to = Write(p); foreach (string r in PointerArt.Roles) foreach (int size in new[] { 32, 48, 64 }) { IntPtr h = LoadImage(IntPtr.Zero, Path.Combine(to, FileOf(r)), 2, size, size, 0x10); Is("Windows reads " + r + " at " + size, h != IntPtr.Zero); if (h != IntPtr.Zero) DestroyCursor(h); }
                    foreach (int shape in new[] { 0, 1 }) for (int size = 0; size < 4; size++) foreach (string r in new[] { "Arrow", "Hand", "UpArrow", "NWPen", "Help" }) foreach (int px in new[] { 32, 48, 64, 96 })
                        {
                            var b = PointerArt.Draw(r, new PointerSet { Shape = shape, Size = size, Shadow = true }, px, 0); int[] t = PointerArt.Tip(r, b); var a = new byte[px * px * 4]; b.CopyPixels(a, px * 4, 0); Func<int, int, int> see = (x, y) => x < 0 || y < 0 ? 0 : a[(y * px + x) * 4 + 3]; bool near = Enumerable.Range(-1, 3).Any(i => Enumerable.Range(-1, 3).Any(j => see(t[0] + i, t[1] + j) >= 170)), edge = r == "Hand" || r == "UpArrow" ? see(t[0], t[1] - 2) < 170 : see(t[0] - 2, t[1] - 2) < 170; if (!near || !edge) Is("clicks on its tip: " + r + ", shape " + shape + ", size " + size + ", at " + px, false);
                        }
                    Is("every pointer clicks on its tip", !o.Exists(l => l.StartsWith("FAIL  clicks on its tip"))); Is("small files: " + Directory.GetFiles(to).Sum(f => new FileInfo(f).Length) / 1024 + " kB", Directory.GetFiles(to).Sum(f => new FileInfo(f).Length) < 6000000); Set(to); using (var k = Registry.CurrentUser.OpenSubKey(corner)) Is("all are set", PointerArt.Roles.All(r => File.Exists(k.GetValue(r) as string ?? "")) && (string)k.GetValue("") == "Halo"); Set(Write(new PointerSet { On = true, Shape = 1 }));
                    string own = Path.Combine(to, "arrow.cur"), usual = @"C:\Windows\cursors\aero_arrow.cur"; Func<bool, bool, string, bool, bool, string> need = (on, given, now, noted, there) => Need(new PointerSet { On = on, Given = given }, now, noted, f => there);
                    Is("a new PC gets it", need(false, false, usual, false, false) == "give" && need(false, false, "", false, false) == "give"); Is("not over one of another maker", need(false, false, @"D:\mine\cat.cur", false, false) == ""); Is("switched off stays off", need(false, true, usual, false, false) == ""); Is("Halo came back after it was removed", need(true, true, usual, false, false) == "again"); Is("Windows' own, chosen later, stays", need(true, true, usual, true, false) == ""); Is("all in order: nothing to do", need(true, true, own, true, true) == ""); Is("its files are gone: drawn again", need(true, true, own, true, false) == "draw");
                    Restore(); using (var k = Registry.CurrentUser.OpenSubKey(corner)) Is("and all are back", (string)k.GetValue("Arrow", null, RegistryValueOptions.DoNotExpandEnvironmentNames) == @"%SystemRoot%\cursors\aero_arrow.cur" && k.GetValueKind("Arrow") == RegistryValueKind.ExpandString && k.GetValue("Hand") == null && (string)k.GetValue("") == "Mine" && (int)k.GetValue("Scheme Source") == 2);
                    Set(to); using (var k = Registry.CurrentUser.CreateSubKey(corner)) k.SetValue("Hand", @"C:\own.cur"); Restore(); using (var k = Registry.CurrentUser.OpenSubKey(corner)) Is("one that was chosen since stays", (string)k.GetValue("Hand") == @"C:\own.cur");
                }
                catch (Exception e) { Is(e.ToString(), false); }
                finally { try { Registry.CurrentUser.DeleteSubKeyTree(corner, false); } catch (Exception) { } Root = root; Folder = folder; } o.Add(o.Exists(l => l.StartsWith("FAIL")) ? "NOT GOOD" : "ALL PASSED"); File.WriteAllLines(Path.Combine(App.outDir, "pointer-check.txt"), o);
            };
            all["pointer-look"] = delegate { if (!App.Asked("pointer-look")) return; int n = 0; foreach (var p in new[] { new PointerSet(), new PointerSet { Shape = 1, Fill = "#FFFFFF", Edge = "#101114" }, new PointerSet { Size = 3, Fill = "#8AB4FF" } }) App.Shoot(Sheet(p, 64), 700, 260, "pointers-" + n++); };
        }
        internal static WrapPanel Sheet(PointerSet p, double size)
        {
            var w = new WrapPanel(); foreach (string r in PointerArt.Roles) { int px = (int)(size * 1.5); w.Children.Add(new Border { Child = new Image { Source = PointerArt.Draw(r, p, px, 0.4), Width = size, Height = size }, Margin = new Thickness(6), Padding = new Thickness(5), CornerRadius = new CornerRadius(10), Background = SetPaint.Well }); } return w;
        }
    }

    static partial class SetPages
    {
        static readonly string[] pointFills = { "#101114", "#FFFFFF", "#6B7280", "#8AB4FF", "#B69CFF", "#FF9AC1", "#FF9E7D", "#8FE3A9", "#E95420", "#FFD166" }, pointNames = { "Black", "White", "Grey", "Blue", "Violet", "Pink", "Papaya", "Green", "Orange", "Gold" };
        // Settings > Mouse pointer
        public static void PointerPage(SetPage p)
        {
            Action save = p.View.Save; PointerSet s = K.Pointer; p.Section("Mouse pointer"); var see = new Border { Child = Pointers.Sheet(s, 40), Padding = new Thickness(12, 4, 12, 14), Tag = "joined" }; SetLine top = null; DispatcherTimer later = null;
            Action send = delegate { if (App.Preview) return; if (s.On) top.Say("One moment\u2026"); Pointers.Apply(bad => { if (!p.Dead) top.Say(bad ?? (s.On ? "In use everywhere in Windows" : "Windows\u2019 own pointer")); }); };
            Action again = delegate { save(); see.Child = Pointers.Sheet(s, 40); if (!s.On) return; if (later == null) { later = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) }; later.Tick += delegate { later.Stop(); send(); }; } later.Stop(); later.Start(); };
            top = p.Switch("\uE8B0", "Pointers of Halo", s.On ? "In use everywhere in Windows" : "Drawn by Halo, sharp on every screen. Your own ones come back when you switch this off", () => s.On, v => { s.On = v; save(); send(); });
            p.Card(top, see, new SetLine("\uE7C9", "Shape", null, new SetPick(PointerArt.Shapes, s.Shape, n => { s.Shape = n; again(); })), new SetLine("\uE740", "Size", null, new SetPick(PointerArt.Sizes, s.Size, n => { s.Size = n; again(); }, 10)), p.Switch("\uE7F7", "Soft shadow", null, () => s.Shadow, v => { s.Shadow = v; again(); }));
            Action<string, Func<string>, Action<string>> colours = (title, get, set) =>
            {
                var row = new WrapPanel(); var rings = new List<Border>(); Action mark = delegate { for (int i = 0; i < rings.Count; i++) rings[i].BorderBrush = string.Equals(i < pointFills.Length ? pointFills[i] : K.Accent, get(), StringComparison.OrdinalIgnoreCase) ? Ui.White : Brushes.Transparent; };
                for (int i = 0; i <= pointFills.Length; i++) { string code = i < pointFills.Length ? pointFills[i] : K.Accent; Color c; Themes.Read(code, out c); var ring = new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(13), BorderThickness = new Thickness(1.5), Child = new System.Windows.Shapes.Ellipse { Width = 18, Height = 18, Fill = Ui.B(255, c.R, c.G, c.B), Stroke = Ui.Line, StrokeThickness = 1 } }; rings.Add(ring); row.Children.Add(new SetTap(ring, delegate { set(code); mark(); again(); }, 1, 24) { Padding = new Thickness(1), CornerRadius = new CornerRadius(16), ToolTip = SetPaint.Tip(i < pointNames.Length ? pointNames[i] : "The accent of Halo") }); } mark();
                p.Card(new SetLine("\uE771", title, null, null), new Border { Child = row, Padding = new Thickness(46, 0, 16, 12), Tag = "joined" });
            };
            p.Section("Colours of the pointer"); colours("Inside", () => s.Fill, v => s.Fill = v); colours("Edge", () => s.Edge, v => s.Edge = v);
        }
    }
}

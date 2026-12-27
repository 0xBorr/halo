using System; using System.Collections.Generic; using System.IO; using System.IO.Compression; using System.Linq; using System.Reflection; using System.Runtime.InteropServices; using System.Windows; using System.Windows.Controls; using System.Windows.Media; using Microsoft.Win32;
namespace Halo
{
    // Fonts: which letters Halo uses, and fonts that were added for this user. Halo brings one of its own, Inter (free, SIL Open Font License; the licence lies beside it).
    static class Faces
    {
        public const string Usual = "Segoe UI Variable Text, Segoe UI", Inter = "Inter"; const string Key = @"Software\Microsoft\Windows NT\CurrentVersion\Fonts"; static readonly string[] files = { "Inter-Regular.otf", "Inter-SemiBold.otf" };
        static FontFamily now; static string made; static readonly object gate = new object();
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern int AddFontResourceEx(string f, uint how, IntPtr r); [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern bool RemoveFontResourceEx(string f, uint how, IntPtr r); [DllImport("user32.dll")] static extern bool SendNotifyMessage(IntPtr h, uint m, IntPtr w, IntPtr l);

        // The font of Halo. Any thread. Falls back to the one of Windows when the chosen font is gone or has no ordinary letters.
        public static FontFamily Now
        {
            get
            {
                string want = Config.Now.Face.Name; if (now != null && made == want) return now;
                lock (gate) { FontFamily f = null; if (want != "") try { f = Make(want); if (f != null && !Reads(f)) f = null; } catch (Exception e) { Log.Write("font: " + e.Message); f = null; } now = f ?? new FontFamily(Usual); made = want; return now; }
            }
        }
        internal static FontFamily Make(string name)
        {
            if (string.IsNullOrEmpty(name)) return new FontFamily(Usual); if (name.IndexOf(',') >= 0 || name.IndexOf('#') >= 0) return null; if (name == Inter) { string d = Own(); if (d != null) return In(d, Inter); }
            foreach (Added a in Mine()) if (a.Families.Contains(name)) return In(Path.GetDirectoryName(a.File), name); return new FontFamily(name + ", " + Usual);
        }
        // Folder with a slash at the end, and the name from there: the way WPF reads a font that Windows does not know.
        static FontFamily In(string folder, string name) { return new FontFamily(new Uri(folder.TrimEnd('\\') + "\\"), "./#" + name + ", " + Usual); }
        internal static bool Reads(FontFamily f) { GlyphTypeface g; return new Typeface(f, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal).TryGetGlyphTypeface(out g) && !g.Symbol && "aeZ09.".All(c => g.CharacterToGlyphMap.ContainsKey(c)); }

        // ---- the font inside the exe is put in Halo's own folder once: that is the way that works in every version of WPF
        internal static bool Has { get { return Assembly.GetExecutingAssembly().GetManifestResourceNames().Contains(files[0] + ".gz"); } }
        static string Own()
        {
            if (!Has) return null; string dir = Path.Combine(Config.Dir, "fonts"); Directory.CreateDirectory(dir); foreach (string f in files) if (!Put(f + ".gz", Path.Combine(dir, f), true)) return null; Put("Inter-LICENSE.txt", Path.Combine(dir, "Inter-LICENSE.txt"), false); return dir;
        }
        static bool Put(string res, string to, bool zip)
        {
            if (File.Exists(to) && new FileInfo(to).Length > 1000) return true; using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(res))
            {
                if (s == null) return false; string part = to + "." + System.Diagnostics.Process.GetCurrentProcess().Id + ".new"; using (var o = File.Create(part)) if (zip) using (var z = new GZipStream(s, CompressionMode.Decompress)) z.CopyTo(o); else s.CopyTo(o); try { File.Move(part, to); } catch (IOException) { File.Delete(part); } return File.Exists(to);   // another Halo was just ahead
            }
        }

        // Choose one: everything open follows at once.
        public static void Use(string name)
        {
            FontFamily old = Now; Config.Now.Face.Name = name ?? ""; FontFamily f = Now; if (App.Preview) return; Config.Save(); foreach (Window w in Application.Current.Windows) if (ReferenceEquals(w.FontFamily, old) || w.FontFamily.Source == old.Source) w.FontFamily = f; App.Rebuild();
        }

        // ---- fonts for this user only: no administrator needed. Windows keeps them in a folder and a list of their own.
        internal class Added { public string Title, File; public List<string> Families = new List<string>(); }
        static string UserFolder { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Fonts"); } }
        public static List<Added> Mine()
        {
            var l = new List<Added>(); string home = UserFolder; using (var k = Registry.CurrentUser.OpenSubKey(Key)) if (k != null) foreach (string n in k.GetValueNames()) { string f = k.GetValue(n) as string ?? ""; if (Inside(f, home) && File.Exists(f)) { var a = new Added { Title = Tidy(n), File = f }; try { a.Families = Names(f); } catch (Exception) { } l.Add(a); } } return l;
        }
        internal static bool Inside(string file, string folder) { try { return Path.IsPathRooted(file) && string.Equals(Path.GetDirectoryName(Path.GetFullPath(file)), Path.GetFullPath(folder).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase); } catch (Exception) { return false; } }
        internal static string Tidy(string n) { int i = n.LastIndexOf(" ("); return i > 0 && n.EndsWith(")") ? n.Substring(0, i) : n; }
        static List<string> Names(string file) { var g = new GlyphTypeface(new Uri(file)); var o = new List<string>(); foreach (var d in new[] { g.Win32FamilyNames, g.FamilyNames }) foreach (string s in d.Values) if (s != "" && !o.Contains(s)) o.Add(s); return o; }
        // Null when it worked, else why not. The file is only copied after Windows could really read it as a font.
        public static string Install(string file, out string family)
        {
            family = ""; try
            {
                string ext = Path.GetExtension(file).ToLowerInvariant(); if (ext != ".ttf" && ext != ".otf") return "Choose a .ttf or .otf file"; if (new FileInfo(file).Length > 80000000) return "That file is too large for a font";
                GlyphTypeface g; try { g = new GlyphTypeface(new Uri(file)); } catch (Exception) { return "That file is not a font Windows can read"; } string fam = g.Win32FamilyNames.Values.FirstOrDefault() ?? "", face = g.Win32FaceNames.Values.FirstOrDefault() ?? "", title = Clean(fam + (face == "" || face == "Regular" ? "" : " " + face)); if (title == "") return "That font has no name";
                string to = Path.Combine(UserFolder, Clean(Path.GetFileNameWithoutExtension(file)) + ext); Directory.CreateDirectory(UserFolder); using (var k = Registry.CurrentUser.CreateSubKey(Key))
                {
                    string value = title + " (TrueType)"; if (k.GetValue(value) != null) { family = fam; return "You already have " + title; } if (File.Exists(to)) to = Path.Combine(UserFolder, Clean(Path.GetFileNameWithoutExtension(file)) + "-" + Guid.NewGuid().ToString("N").Substring(0, 6) + ext);
                    File.Copy(file, to); if (AddFontResourceEx(to, 0, IntPtr.Zero) == 0) { File.Delete(to); return "Windows did not take this font"; } k.SetValue(value, to);
                }
                SendNotifyMessage(new IntPtr(0xFFFF), 0x1D, IntPtr.Zero, IntPtr.Zero); family = fam; return null;
            }
            catch (Exception e) { Log.Write("font: " + e.Message); return "It did not work: " + e.Message; }
        }
        internal static string Clean(string s) { return new string((s ?? "").Where(c => char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_' || c == '.').ToArray()).Trim(' ', '.'); }
        public static string Remove(Added a)
        {
            try
            {
                if (App.Preview || !Inside(a.File, UserFolder)) return "Only fonts you added yourself can be removed"; using (var k = Registry.CurrentUser.OpenSubKey(Key, true)) if (k != null) foreach (string n in k.GetValueNames()) if (string.Equals(k.GetValue(n) as string, a.File, StringComparison.OrdinalIgnoreCase)) k.DeleteValue(n, false);
                for (int i = 0; i < 20 && RemoveFontResourceEx(a.File, 0, IntPtr.Zero); i++) { } SendNotifyMessage(new IntPtr(0xFFFF), 0x1D, IntPtr.Zero, IntPtr.Zero); try { File.Delete(a.File); } catch (Exception) { return "Removed. Its file is still in use and can be deleted after a restart"; } return null;
            }
            catch (Exception e) { Log.Write("font: " + e.Message); return "It did not work: " + e.Message; }
        }
        // Every name to choose from. Slow the first time.
        public static List<string> All() { return Fonts.SystemFontFamilies.Select(f => f.Source).Concat(Mine().SelectMany(a => a.Families.Take(1))).Where(s => s != "" && s.IndexOf(',') < 0 && s.IndexOf('#') < 0).Distinct(StringComparer.CurrentCultureIgnoreCase).OrderBy(s => s, StringComparer.CurrentCultureIgnoreCase).ToList(); }

        internal static void Checks(Dictionary<string, Action> all)
        {
            all["faces-check"] = delegate
            {
                var o = new List<string>(); Action<string, bool> Is = (n, ok) => o.Add((ok ? "ok    " : "FAIL  ") + n); string was = Config.Now.Face.Name; try
                {
                    Is("the font of Windows", Now.Source.StartsWith("Segoe UI") && Reads(new FontFamily(Usual))); Is("Inter is in the exe", Has); if (Has) { FontFamily f = Make(Inter); GlyphTypeface g, h; Is("and can be read", Reads(f)); Is("and is really Inter", new Typeface(f, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal).TryGetGlyphTypeface(out g) && g.FontUri.LocalPath.EndsWith("Inter-Regular.otf", StringComparison.OrdinalIgnoreCase)); Is("with its own bold", new Typeface(f, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal).TryGetGlyphTypeface(out h) && h.FontUri.LocalPath.EndsWith("Inter-SemiBold.otf", StringComparison.OrdinalIgnoreCase)); Is("the licence lies beside it", File.Exists(Path.Combine(Config.Dir, "fonts", "Inter-LICENSE.txt"))); Config.Now.Face.Name = Inter; Is("Ui.Font follows", Ui.Font.Source.Contains("Inter")); }
                    Config.Now.Face.Name = "A font nobody has"; Is("a font that is gone", Reads(Now)); Config.Now.Face.Name = "Wingdings"; Is("a font without letters", Now.Source.StartsWith("Segoe UI")); Is("names", Tidy("Inter Bold (TrueType)") == "Inter Bold" && Clean("..\\a/b:c") == "abc" && Make("a,b") == null); Is("only inside the folder", Inside(@"C:\f\a.ttf", @"C:\f\") && !Inside(@"C:\f\x\..\..\a.ttf", @"C:\f") && !Inside("a.ttf", @"C:\f")); string fam; string bad = Path.Combine(App.outDir, "no-font.ttf"); File.WriteAllText(bad, "hello"); Is("a file that is no font is refused", Install(bad, out fam) != null && fam == ""); Is("a list of fonts", All().Count > 20);
                }
                catch (Exception e) { Is(e.ToString(), false); }
                finally { Config.Now.Face.Name = was; } o.Add(o.Exists(l => l.StartsWith("FAIL")) ? "NOT GOOD" : "ALL PASSED"); File.WriteAllLines(Path.Combine(App.outDir, "faces-check.txt"), o);
            };
            all["faces-look"] = delegate { if (!App.Asked("faces-look")) return; string was = Config.Now.Face.Name; try { foreach (string n in new[] { "", Inter }) { Config.Now.Face.Name = n; App.Shoot(Sample(n, 420), 460, 230, "font-" + (n == "" ? "windows" : n)); } } finally { Config.Now.Face.Name = was; } };
        }
        internal static FrameworkElement Sample(string name, double w)
        {
            FontFamily f = null; try { f = Make(name); } catch (Exception) { } f = f ?? new FontFamily(Usual); var a = Ui.T("21:47", 38, null, false); a.FontWeight = FontWeights.Light; var b = Ui.T("Good evening. This is Halo", 17, null, true); var c = SetPaint.Wrap("The quick brown fox jumps over the lazy dog. 0123456789 \u20AC & @ ? !", 13, SetPaint.Quiet, false); var col = Ui.Col(a, b.At(0, 2, 0, 0), c.At(0, 5, 0, 0)); foreach (TextBlock t in new[] { a, b, c }) t.FontFamily = f; col.Width = w; return col;
        }
    }

    static partial class SetPages
    {
        // Settings > Fonts
        public static void FontPage(SetPage p)
        {
            p.Section("The letters of Halo"); var show = new Border { Child = Faces.Sample(K.Face.Name, double.NaN), Padding = new Thickness(18, 12, 18, 18) }; SetLine head = new SetLine("\uE8D2", "Font of Halo", K.Face.Name == "" ? "The font of Windows" : K.Face.Name, K.Face.Name == "" ? null : SetTap.Button("Back to normal", delegate { Faces.Use(""); p.View.Again(); }, 0)); var first = new List<UIElement> { head, show };
            Action<string> use = n => { Faces.Use(n); p.View.Again(); }; if (Faces.Has && K.Face.Name != Faces.Inter) first.Add(new SetLine("\uE734", "Inter", "Comes with Halo: open, calm letters", SetTap.Button("Use", () => use(Faces.Inter), 1))); p.Card(first.ToArray());

            p.Section("Your fonts"); SetLine add = null; add = new SetLine("\uE710", "Add a font", "A .ttf or .otf file. Only for you, no administrator needed", SetTap.Button("Choose a file", delegate
            {
                if (App.Preview) return; var d = new OpenFileDialog { Title = "Choose a font", Filter = "Fonts|*.ttf;*.otf" }; if (d.ShowDialog() != true) return; string fam, bad = Faces.Install(d.FileName, out fam); if (bad != null) { add.Say(bad); return; } p.View.Again();
            }, 0)); var mine = p.Card(add);
            Get(p, mine, "Your fonts", Faces.Mine, l => { var rows = new List<UIElement> { add }; foreach (Faces.Added x in l) { Faces.Added a = x; string fam = a.Families.FirstOrDefault() ?? ""; SetLine row = null; var buttons = Ui.Row(); if (fam != "") buttons.Children.Add(SetTap.Button("Use", () => use(fam), 0).At(0, 0, 8, 0)); buttons.Children.Add(SetTap.Button("Remove", delegate { if (K.Face.Name == fam) Faces.Use(""); string s = Faces.Remove(a); if (s == null) p.View.Again(); else row.Say(s); }, 2)); row = new SetLine("\uE8D2", a.Title, null, buttons); rows.Add(row); } p.Fill(mine, rows); });

            var all = p.Card(); p.Wait(all, 3); Get(p, all, "All fonts", Faces.All, l => Many(p, all, new SetLine("\uE8D2", "All fonts", l.Count + " on this PC. Click one to use it in Halo", null), "Find a font", l.Select(f => Item(f, () => { var t = Ui.T("Hello 123", 15, Ui.B(205, 255, 255, 255), false); try { t.FontFamily = Faces.Make(f) ?? Ui.Font; } catch (Exception) { } t.MaxWidth = 170; t.MaxHeight = 26; return new SetLine(null, f, null, t) { MinHeight = 42, Tap = () => use(f) }; })).ToList(), 6, "No fonts"));
        }
    }
}

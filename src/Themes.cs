using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Threading.Tasks; using System.Windows; using System.Windows.Controls; using System.Windows.Interop; using System.Windows.Media; using System.Windows.Media.Imaging;
namespace Halo
{
    public class Theme { public string Id, Name, Accent, Tint; public int Glass = 50, Corners = 2; public bool Own; public Theme(string id, string name, string accent, string tint) { Id = id; Name = name; Accent = accent; Tint = tint; } }

    // Complete looks: accent, colour of the glass, how see-through, corners. Every colour Halo draws its glass with passes through here.
    public static class Themes
    {
        public const string Plain = "#14161C"; const string Wall = "wallpaper";
        internal static int Ready { get { return ready.Length; } } static readonly Theme[] ready = {
            new Theme("halo", "Halo", "#8AB4FF", Plain), new Theme("midnight", "Midnight", "#9DB2FF", "#0B1026"), new Theme("graphite", "Graphite", "#C9CED8", "#1C1D20") { Glass = 65 }, new Theme("aurora", "Aurora", "#7FE8C4", "#0C2127"), new Theme("ocean", "Ocean", "#6FC8FF", "#0A1C2B"), new Theme("forest", "Forest", "#9FDB9A", "#111F16"),
            new Theme("rose", "Rose", "#FF9AB8", "#24121B"), new Theme("sunset", "Sunset", "#FFB27A", "#271419"), new Theme("lavender", "Lavender", "#C4A9FF", "#1B1629"), new Theme("mocha", "Mocha", "#E6BE9A", "#221A16") { Glass = 60 }, new Theme("mono", "Mono", "#F2F4F8", "#121212") { Glass = 70, Corners = 1 }, new Theme("contrast", "High contrast", "#FFE14D", "#000000") { Glass = 100, Corners = 0 },
            new Theme("ember", "Ember", "#FF8A65", "#2A1210"), new Theme("cherry", "Cherry", "#FF8F8F", "#2B0F15"), new Theme("wine", "Wine", "#D9A8A0", "#30080F") { Glass = 60 },
            new Theme("blossom", "Blossom", "#FFC2D6", "#2A1A24") { Glass = 40 }, new Theme("peach", "Peach", "#FFC09A", "#2A1A14") { Glass = 45 }, new Theme("honey", "Honey", "#FFCF70", "#251B0C"),
            new Theme("desert", "Desert", "#E8C28E", "#281D13") { Glass = 55, Corners = 1 }, new Theme("copper", "Copper", "#EFA27C", "#1D1512") { Glass = 65, Corners = 1 }, new Theme("olive", "Olive", "#D3DB84", "#1B1D0E") { Glass = 55 },
            new Theme("moss", "Moss", "#B5DD8A", "#141D0F"), new Theme("mint", "Mint", "#9CF0CF", "#0F2420") { Glass = 40 }, new Theme("jade", "Jade", "#6FDDB0", "#07221C") { Glass = 55 },
            new Theme("lagoon", "Lagoon", "#6EE3DA", "#08222A") { Glass = 45 }, new Theme("glacier", "Glacier", "#B5E6FF", "#14232E") { Glass = 35 }, new Theme("fjord", "Fjord", "#9CC3E0", "#19202C") { Glass = 55 },
            new Theme("denim", "Denim", "#8FB8F5", "#15203A") { Glass = 55, Corners = 1 }, new Theme("cobalt", "Cobalt", "#7CA8FF", "#07144A"), new Theme("indigo", "Indigo", "#AAB0FF", "#170F3D"),
            new Theme("nebula", "Nebula", "#D79BFF", "#1C0B36") { Glass = 40 }, new Theme("grape", "Grape", "#C9A0F5", "#24103A") { Glass = 60 }, new Theme("orchid", "Orchid", "#F3A2EE", "#2A0F2A") { Glass = 45 },
            new Theme("plum", "Plum", "#DDA6CC", "#241424") { Glass = 60 }, new Theme("neon", "Neon", "#5CF2E3", "#120820") { Glass = 35, Corners = 1 }, new Theme("candy", "Candy", "#FF9AE0", "#141A33") { Glass = 40 },
            new Theme("citrus", "Citrus", "#E6F07A", "#0F1F1B") { Glass = 45 }, new Theme("slate", "Slate", "#A9B8CC", "#181C24") { Glass = 70, Corners = 1 }, new Theme("steel", "Steel", "#BFD3DB", "#111A1D") { Glass = 80, Corners = 0 },
            new Theme("carbon", "Carbon", "#FF9E7D", "#101010") { Glass = 85, Corners = 1 }, new Theme("night", "Pure black", "#8AB4FF", "#000000") { Glass = 90 }, new Theme("paper", "Paper", "#EAD9C0", "#221F1B") { Glass = 75, Corners = 1 } };
        // Accents in the order of the rainbow, the quiet ones last. Light enough for dark letters on them.
        public static readonly string[] Accents = { "#FF8F8F", "#FF9E7D", "#FFB28C", "#FFBE6B", "#FFD166", "#F5E27A", "#D3E67A", "#AEDD81", "#8FE3A9", "#6FDDB0", "#6EDCCB", "#7FE0E6", "#6FD0F2", "#7CC4FF", "#8AB4FF", "#A3AEFF", "#B69CFF", "#CBA0FF", "#E29BF5", "#FF9AE0", "#FF9AC1", "#E3C5A8", "#C3CAD6", "#F2F4F8" };
        public static readonly string[] AccentNames = { "Coral", "Papaya", "Peach", "Amber", "Gold", "Lemon", "Lime", "Leaf", "Green", "Jade", "Teal", "Aqua", "Sky", "Azure", "Blue", "Periwinkle", "Violet", "Purple", "Orchid", "Magenta", "Pink", "Sand", "Silver", "White" };
        static Theme wall;   // made from the wallpaper when asked for

        public static List<Theme> All()
        {
            var l = new List<Theme>(ready); l.Add(wall ?? new Theme(Wall, "From my wallpaper", Config.Now.Accent, Config.Now.Theme.Tint)); foreach (OwnTheme o in Config.Now.Theme.Own) l.Add(new Theme("own:" + o.Name, o.Name, o.Accent, o.Tint) { Glass = o.Glass, Corners = o.Corners, Own = true }); return l;
        }
        public static string Current { get { ThemeSet s = Config.Now.Theme; if (s.Skin != "") return ""; Theme t = All().Find(x => (x.Id != Wall || wall != null) && Same(x.Accent, Config.Now.Accent) && Same(x.Tint, s.Tint) && x.Glass == s.Glass && x.Corners == s.Corners); return t == null ? "" : t.Id; } }
        internal static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
        public static void Apply(string id) { Apply(id, null); }
        public static void Apply(string id, Action done)
        {
            if (id == Wall) { Action<Theme> use = t => { if (t != null) { wall = t; Use(t); } if (done != null) done(); }; if (App.Preview) { use(wall); return; } var ui = Application.Current.Dispatcher; Task.Run(delegate { Theme t = null; try { t = FromPicture(SetMore.Wall().File); } catch (Exception e) { Log.Write("theme from wallpaper: " + e.Message); } ui.BeginInvoke(new Action(delegate { use(t); })); }); return; }
            Theme x = All().Find(t => t.Id == id); if (x != null) Use(x); if (done != null) done();
        }
        static void Use(Theme t) { Config c = Config.Now; c.Accent = t.Accent; c.Theme.Tint = t.Tint; c.Theme.Glass = t.Glass; c.Theme.Corners = t.Corners; c.Theme.Skin = ""; if (!App.Preview) Config.Save(); Paint(true); }
        public static bool Keep(string name)   // the look of now, under your own name
        {
            name = (name ?? "").Trim(); if (name == "" || name.Length > 40) return false; ThemeSet s = Config.Now.Theme; s.Own.RemoveAll(o => Same(o.Name, name)); s.Own.Add(new OwnTheme { Name = name, Accent = Config.Now.Accent, Tint = s.Tint, Glass = s.Glass, Corners = s.Corners }); if (!App.Preview) Config.Save(); return true;
        }
        public static void Forget(string id) { if (!id.StartsWith("own:")) return; Config.Now.Theme.Own.RemoveAll(o => o.Name == id.Substring(4)); if (!App.Preview) Config.Save(); }

        // ---- colours
        public static bool Is(string s) { Color c; return Read(s, out c); }
        public static bool Read(string s, out Color c) { c = Colors.Black; s = (s ?? "").Trim().TrimStart('#'); uint v; if (s.Length != 6 || !uint.TryParse(s, System.Globalization.NumberStyles.HexNumber, null, out v)) return false; c = Color.FromRgb((byte)(v >> 16), (byte)(v >> 8), (byte)v); return true; }
        public static string Hex(Color c) { return "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2"); }
        static double Lin(double v) { v /= 255; return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); }
        public static double Lum(Color c) { return 0.2126 * Lin(c.R) + 0.7152 * Lin(c.G) + 0.0722 * Lin(c.B); }
        public static double Contrast(Color a, Color b) { double x = Lum(a), y = Lum(b); return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05); }
        public static Color Over(Color top, double part, Color under) { Func<byte, byte, byte> m = (t, u) => (byte)Math.Round(t * part + u * (1 - part)); return Color.FromRgb(m(top.R, under.R), m(top.G, under.G), m(top.B, under.B)); }
        public static Color Hsl(double h, double s, double l) { h = (h % 360 + 360) % 360; double c = (1 - Math.Abs(2 * l - 1)) * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = l - c / 2, r = 0, g = 0, b = 0; if (h < 60) { r = c; g = x; } else if (h < 120) { r = x; g = c; } else if (h < 180) { g = c; b = x; } else if (h < 240) { g = x; b = c; } else if (h < 300) { r = x; b = c; } else { r = c; b = x; } return Color.FromRgb((byte)Math.Round((r + m) * 255), (byte)Math.Round((g + m) * 255), (byte)Math.Round((b + m) * 255)); }
        public static void ToHsl(Color c, out double h, out double s, out double l) { double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0, hi = Math.Max(r, Math.Max(g, b)), lo = Math.Min(r, Math.Min(g, b)), d = hi - lo; l = (hi + lo) / 2; s = d == 0 ? 0 : d / (1 - Math.Abs(2 * l - 1)); h = d == 0 ? 0 : 60 * (hi == r ? ((g - b) / d + 6) % 6 : hi == g ? (b - r) / d + 2 : (r - g) / d + 4); }
        static readonly Color ink = Color.FromRgb(24, 27, 36);
        public static Color Ink(Color on) { return Contrast(ink, on) >= Contrast(Colors.White, on) ? ink : Colors.White; }
        public static Color FitAccent(Color c) { double h, s, l; ToHsl(c, out h, out s, out l); while (Contrast(ink, c) < 5 && l < 1) { l = Math.Min(1, l + 0.01); c = Hsl(h, s, l); } return c; }   // dark letters stand on it, and it must show on dark glass
        public static Color FitTint(Color c) { double h, s, l; ToHsl(c, out h, out s, out l); while (Lum(c) > 0.016 && l > 0) { l = Math.Max(0, l - 0.005); c = Hsl(h, s, l); } return c; }
        static Color Tint { get { Color c; return Read(Config.Now.Theme.Tint, out c) ? FitTint(c) : Color.FromRgb(20, 22, 28); } }

        // ---- the glass. The code asks for its usual dark glass (0xAABBGGRR); this gives the one of the theme.
        const uint Usual = 0x1C1614, Deeper = 0x140F0C;
        public static uint Shade(uint abgr)
        {
            uint rgb = abgr & 0xFFFFFF; if (rgb != Usual && rgb != Deeper) return abgr; Color t = Tint; if (rgb == Deeper) t = Over(t, 0.7, Colors.Black); return (uint)Math.Round(255 * Solid((abgr >> 24) / 255.0, t, Config.Now.Theme.Glass)) << 24 | (uint)(t.B << 16 | t.G << 8 | t.R);
        }
        // How solid. Clearer than normal goes no further than white letters allow on a white wallpaper; panels with small grey text need more. Only Liquid Glass (and the macOS style, which wears it) may go further, down to what large letters need.
        internal const int Liquid = 6; internal static double Solid(double a, Color t, int glass) { if (a < 0.5) return a; double least = Least(t, a > 0.75 ? 150 / 255.0 : 240 / 255.0, glass == Liquid ? 2.8 : 4.6); a = Math.Max(a, least); return glass > 50 ? a + (1 - a) * (glass - 50) / 50.0 : least + (a - least) * glass / 50.0; }
        internal static double Least(Color t, double text, double need = 4.6) { double a = 0.4; for (; a < 1; a += 0.005) { Color back = Over(t, a, Colors.White); if (Contrast(Over(Colors.White, text, back), back) >= need) break; } return Math.Min(1, a); }
        // Solid pieces that belong to the glass (menus of the settings window, tool bars) take its colour too.
        internal static Color Part(byte a, byte r, byte g, byte b) { if (a < 200 || r > 60 || g > 60 || b > 60 || Same(Config.Now.Theme.Tint, Plain)) return Color.FromArgb(a, r, g, b); Color t = Tint; Func<int, int, int, byte> m = (x, was, to) => (byte)Ui.Clamp(to + x - was, 0, 255); return Color.FromArgb(a, m(r, 20, t.R), m(g, 22, t.G), m(b, 28, t.B)); }
        public static int Corner { get { int c = Config.Now.Theme.Corners; return c == 0 ? 1 : c == 1 ? 3 : 2; } }   // what Windows calls them
        public static CornerRadius Rim { get { int c = Config.Now.Theme.Corners; return new CornerRadius(c == 0 ? 0 : c == 1 ? 4 : 8); } }
        public static string Mark { get { ThemeSet s = Config.Now.Theme; return Config.Now.Accent + s.Tint + s.Glass + s.Corners + s.Skin; } }

        // ---- everything on screen follows at once
        static readonly Dictionary<IntPtr, uint> glass = new Dictionary<IntPtr, uint>();
        internal static uint Kept(IntPtr h, uint abgr) { lock (glass) { if (glass.Count > 60) foreach (IntPtr x in glass.Keys.Where(k => !N.IsWindow(k)).ToList()) glass.Remove(x); glass[h] = abgr; } return Shade(abgr); }
        public static void Paint(bool all)   // all = also the accent and the corners; false = only the glass, while a slider moves
        {
            if (all) SetPaint.Glide(); if (App.Preview) return; List<KeyValuePair<IntPtr, uint>> l; lock (glass) l = glass.ToList(); foreach (var x in l) if (N.IsWindow(x.Key)) { N.GlassRaw(x.Key, Shade(x.Value)); if (all && Tiler.Own.Contains(x.Key)) N.Attr(x.Key, 33, Corner); }
            foreach (Window w in Application.Current.Windows) { var g = w as GlassWindow; if (g != null) g.Retheme(); } Skins.Refresh(); if (all) App.Rebuild();
        }
        internal static void Rims(DependencyObject o, List<Border> into, int deep) { if (o == null || deep > 5) return; var b = o as Border; if (b != null && !b.IsHitTestVisible && b.CornerRadius == new CornerRadius(8) && ReferenceEquals(b.BorderBrush, Ui.Line)) into.Add(b); foreach (object c in LogicalTreeHelper.GetChildren(o)) Rims(c as DependencyObject, into, deep + 1); }

        // ---- the main colour of a picture: hues weighed by how colourful they are; a grey picture gives a grey theme
        internal static Theme FromPicture(string file)
        {
            if (string.IsNullOrEmpty(file) || !File.Exists(file)) return null; var b = new BitmapImage(); using (var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) { b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelWidth = 96; b.StreamSource = f; b.EndInit(); } return FromPixels(new FormatConvertedBitmap(b, PixelFormats.Bgra32, null, 0));
        }
        internal static Theme FromPixels(BitmapSource s)
        {
            int w = s.PixelWidth, h = s.PixelHeight; var d = new byte[w * h * 4]; s.CopyPixels(d, w * 4, 0); var bins = new double[36]; double all = 0; for (int i = 0; i < d.Length; i += 4) { double hu, sa, li; ToHsl(Color.FromRgb(d[i + 2], d[i + 1], d[i]), out hu, out sa, out li); double weight = sa * (1 - Math.Abs(2 * li - 1)); bins[(int)(hu / 10) % 36] += weight; all += weight; }
            if (all / (w * h) < 0.03) return new Theme(Wall, "From my wallpaper", "#C3CAD6", "#17181B"); int top = 0; double most = -1; for (int i = 0; i < 36; i++) { double v = bins[i] + 0.6 * (bins[(i + 1) % 36] + bins[(i + 35) % 36]); if (v > most) { most = v; top = i; } } double hue = top * 10 + 5; return new Theme(Wall, "From my wallpaper", Hex(FitAccent(Hsl(hue, 0.85, 0.76))), Hex(FitTint(Hsl(hue, 0.4, 0.1))));
        }
    }
}

using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Runtime.InteropServices; using System.Windows; using System.Windows.Controls; using System.Windows.Input; using System.Windows.Media; using System.Windows.Threading;
namespace Halo
{
    // Win + . : emoji and signs. WPF draws emoji in one colour only, so the coloured layers are read from the font itself.
    public partial class Config { List<string> emoji; public List<string> Emoji { get { if (emoji == null) emoji = new List<string>(); return emoji; } set { emoji = value; } } }   // the ones used last, newest first

    class EmojiFont
    {
        readonly GlyphTypeface face; readonly byte[] colr, cpal; readonly int bases, layers, count, first; readonly Dictionary<int, Drawing> made = new Dictionary<int, Drawing>();
        static int U16(byte[] b, int i) { return b[i] << 8 | b[i + 1]; } static int U32(byte[] b, int i) { return b[i] << 24 | b[i + 1] << 16 | b[i + 2] << 8 | b[i + 3]; }
        EmojiFont(string file)
        {
            face = new GlyphTypeface(new Uri(file)); using (var f = File.OpenRead(file))
            {
                byte[] h = Take(f, 0, 12); int n = U16(h, 4); h = Take(f, 12, n * 16); int co = 0, cp = 0, cs = 0; for (int i = 0; i < n; i++) { string t = System.Text.Encoding.ASCII.GetString(h, i * 16, 4); if (t == "COLR") co = U32(h, i * 16 + 8); if (t == "CPAL") { cp = U32(h, i * 16 + 8); cs = U32(h, i * 16 + 12); } }
                if (co == 0 || cp == 0) throw new InvalidDataException("no colours"); h = Take(f, co, 14); count = U16(h, 2); bases = U32(h, 4); layers = U32(h, 8); int end = Math.Max(bases + count * 6, layers + U16(h, 12) * 4); if (count == 0 || end > 4 << 20) throw new InvalidDataException("other kind of colours"); colr = Take(f, co, end); cpal = Take(f, cp, Math.Min(cs, 1 << 20)); first = U32(cpal, 8);
            }
        }
        static byte[] Take(Stream f, long at, int n) { var b = new byte[n]; f.Position = at; for (int k = 0; k < n; ) { int r = f.Read(b, k, n - k); if (r <= 0) throw new EndOfStreamException(); k += r; } return b; }
        public static EmojiFont Open() { try { return new EmojiFont(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "seguiemj.ttf")); } catch (Exception e) { Log.Write("emoji: " + e.Message); return null; } }
        // One picture in a box of 1 by 1; null when this font has no coloured one.
        public Drawing Of(int code)
        {
            Drawing d; if (made.TryGetValue(code, out d)) return d; ushort g; if (!face.CharacterToGlyphMap.TryGetValue(code, out g)) return made[code] = null; int lo = 0, hi = count - 1, at = -1; while (lo <= hi) { int m = (lo + hi) / 2, v = U16(colr, bases + m * 6); if (v == g) { at = bases + m * 6; break; } if (v < g) lo = m + 1; else hi = m - 1; } if (at < 0) return made[code] = null;
            var all = new DrawingGroup(); int from = U16(colr, at + 2), n = U16(colr, at + 4); for (int i = 0; i < n; i++)
            {
                int l = layers + (from + i) * 4, pal = U16(colr, l + 2); if (l + 4 > colr.Length) break; Color c = Colors.White; if (pal != 0xFFFF) { int p = first + pal * 4; if (p + 4 > cpal.Length) continue; c = Color.FromArgb(cpal[p + 3], cpal[p + 2], cpal[p + 1], cpal[p]); }
                Geometry s = face.GetGlyphOutline((ushort)U16(colr, l), 1, 1); if (s.IsEmpty()) continue; var b = new SolidColorBrush(c); b.Freeze(); s.Freeze(); all.Children.Add(new GeometryDrawing(b, null, s));
            }
            if (all.Children.Count == 0) return made[code] = null; Rect r = all.Bounds; double k = 1 / Math.Max(r.Width, r.Height); all.Transform = new MatrixTransform(k, 0, 0, k, (1 - r.Width * k) / 2 - r.X * k, (1 - r.Height * k) / 2 - r.Y * k); all.Freeze(); return made[code] = all;
        }
    }

    class EmojiItem { public int Code; public string Text, Name, Find; }
    static class EmojiBook
    {
        const string signs = "\u20AC euro;\u00A3 pond pound;$ dollar;\u00A5 yen;\u00A9 copyright;\u00AE registered;\u2122 trademark merk;\u00B0 degree graden;\u2026 dots puntjes;\u2013 dash streepje;\u2014 long dash lang streepje;\u2022 bullet punt;\u00B7 dot;\u2192 arrow right pijl rechts;\u2190 arrow left pijl links;\u2191 arrow up pijl omhoog;\u2193 arrow down pijl omlaag;\u2194 arrow both pijl;\u21D2 double arrow pijl;\u2713 check vinkje;\u2717 cross kruis;\u00D7 times keer;\u00F7 divide delen;\u00B1 plus minus;\u2248 about ongeveer;\u2260 not equal ongelijk;\u2264 less or equal kleiner;\u2265 more or equal groter;\u221E infinity oneindig;\u221A root wortel;\u03C0 pi;\u00B5 micro;\u03A9 ohm omega;\u0394 delta;\u2211 sum som;\u00BD half;\u00BC quarter kwart;\u00BE three quarters driekwart;\u00B2 squared kwadraat;\u00B3 cubed;\u2070 zero up;\u00E9 e acute;\u00E8 e grave;\u00EB e trema;\u00EF i trema;\u00F6 o trema;\u00FC u trema;\u00E7 c cedilla;\u00F1 n tilde;\u00DF sharp s;\u00F8 o slash;\u00E5 a ring;\u201C quote open aanhaling;\u201D quote close aanhaling;\u2018 single quote;\u2019 apostrophe;\u00AB guillemet;\u00BB guillemet;\u2605 star ster;\u2606 star ster;\u2665 heart hart;\u266A note muziek;\u266B notes muziek;\u2640 female vrouw;\u2642 male man;\u25CF circle rondje;\u25A0 square vierkant;\u25B2 triangle driehoek;\u00A7 section paragraaf;\u00B6 paragraph alinea";
        static List<List<EmojiItem>> all; public const int Signs = 6;
        public static List<List<EmojiItem>> All { get { if (all == null) { all = EmojiList.All.Select(s => s.Split(';').Select(Read).ToList()).ToList(); all.Add(signs.Split(';').Select(s => new EmojiItem { Text = s.Substring(0, 1), Name = s.Substring(2).Split(' ')[0], Find = StartFind.Fold(s.Substring(2)) }).ToList()); } return all; } }
        static EmojiItem Read(string s) { int i = s.IndexOf(' '), c = Convert.ToInt32(s.Substring(0, i), 16); return new EmojiItem { Code = c, Text = char.ConvertFromUtf32(c) + (c < 0x10000 ? "\uFE0F" : ""), Name = s.Substring(i + 1).Split('|')[0], Find = StartFind.Fold(s.Substring(i + 1).Replace('|', ' ')) }; }
        public static List<EmojiItem> Search(string q)
        {
            var w = StartFind.Fold(q).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); if (w.Length == 0) return new List<EmojiItem>();
            return All.SelectMany(l => l).Where(i => w.All(x => (" " + i.Find).Contains(" " + x) || x.Length > 3 && i.Find.Contains(x))).OrderBy(i => (" " + i.Find + " ").Contains(" " + w[0] + " ") ? 0 : 1).Take(120).ToList();
        }
        public static List<EmojiItem> Recent() { return Config.Now.Emoji.Select(t => All.SelectMany(l => l).FirstOrDefault(i => i.Text == t)).Where(i => i != null).ToList(); }
        public static void Used(EmojiItem i) { var l = Config.Now.Emoji; l.Remove(i.Text); l.Insert(0, i.Text); if (l.Count > 27) l.RemoveRange(27, l.Count - 27); if (!App.Preview) Config.Save(); }
    }

    // The grid. Draws only what is in view, so a long list costs nothing.
    class EmojiGrid : FrameworkElement
    {
        public const int Across = 9; public const double Cell = 40; readonly EmojiFont font; List<EmojiItem> items = new List<EmojiItem>(); double top; int over = -1; public double See = 320; public int Pick; public Action<EmojiItem> Use, Hover;
        public EmojiGrid(EmojiFont f) { font = f; Cursor = Cursors.Hand; }
        public EmojiItem Now { get { return Pick >= 0 && Pick < items.Count ? items[Pick] : null; } } public int Count { get { return items.Count; } }
        public void Fill(List<EmojiItem> l) { items = l; Pick = 0; over = -1; top = 0; Height = Math.Max(1, Math.Ceiling(l.Count / (double)Across)) * Cell; InvalidateVisual(); if (Hover != null) Hover(Now); }
        public void Look(double at) { if (Math.Abs(at - top) < 0.01) return; int a = (int)(top / Cell), b = (int)(at / Cell); top = at; if (a != b) InvalidateVisual(); }
        public void Go(int n) { if (items.Count == 0) return; Pick = Math.Max(0, Math.Min(items.Count - 1, n)); InvalidateVisual(); if (Hover != null) Hover(Now); }
        int At(Point p) { int x = (int)(p.X / Cell), n = (int)(p.Y / Cell) * Across + x; return x < 0 || x >= Across || n < 0 || n >= items.Count ? -1 : n; }
        protected override void OnMouseMove(MouseEventArgs e) { int n = At(e.GetPosition(this)); if (n == over) return; over = n; if (n >= 0) Go(n); }
        protected override void OnMouseLeave(MouseEventArgs e) { over = -1; }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { int n = At(e.GetPosition(this)); if (n >= 0 && Use != null) { e.Handled = true; Use(items[n]); } }
        protected override void OnRender(DrawingContext c)
        {
            c.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, Across * Cell, Height)); int from = Math.Max(0, ((int)(top / Cell) - 1) * Across), to = Math.Min(items.Count, ((int)((top + See) / Cell) + 2) * Across);
            for (int i = from; i < to; i++)
            {
                double x = i % Across * Cell, y = i / Across * Cell; if (i == Pick) c.DrawRoundedRectangle(Ui.B(30, 255, 255, 255), new Pen(Ui.B(90, 255, 255, 255), 1), new Rect(x + 1.5, y + 1.5, Cell - 3, Cell - 3), 9, 9);
                Drawing d = items[i].Code == 0 || font == null ? null : font.Of(items[i].Code); if (d != null) { c.PushTransform(new MatrixTransform(25, 0, 0, 25, x + 7.5, y + 7.5)); c.DrawDrawing(d); c.Pop(); continue; }
                var t = new FormattedText(items[i].Text, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(items[i].Code == 0 ? "Segoe UI, Segoe UI Symbol" : "Segoe UI Emoji"), 19, Ui.White, 1.0); c.DrawText(t, new Point(x + (Cell - t.Width) / 2, y + (Cell - t.Height) / 2));
            }
        }
    }

    public static class EmojiPanel
    {
        static readonly uint me = (uint)System.Diagnostics.Process.GetCurrentProcess().Id; static readonly int[] marks = { 0x1F600, 0x1F43B, 0x1F354, 0x1F3AE, 0x1F4A1, 0x2764 };
        public static void Toggle()
        {
            IntPtr to = N.GetForegroundWindow(); if (N.Pid(to) == me && !Tiler.Own.Contains(to)) to = App.Tiler.Active; if (!Flyout.Toggle("emoji")) return;
            Open(App.Tiler.Mons.Find(x => x.Handle == N.MonitorFromWindow(to, 2)) ?? Takeover.Here(), i => Type(i.Text, to), "");
        }
        internal static void Open(Mon m, Action<EmojiItem> use, string typed)
        {
            SetPaint.Fresh(); Flyout f = null; EmojiFont font = EmojiFont.Open(); var grid = new EmojiGrid(font) { Width = EmojiGrid.Across * EmojiGrid.Cell, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top }; var scroll = new SetScroll(grid) { Height = grid.See }; var name = Ui.T("", 12.5, Ui.Dim, false); name.TextTrimming = TextTrimming.CharacterEllipsis;
            var field = new SetField(typed, "Search", "\uE721", null, false); int tab = 0; var tabs = new List<SetTap>(); var none = Ui.T("Nothing found. Try another word", 13, Ui.Dim, false); none.HorizontalAlignment = HorizontalAlignment.Center; none.VerticalAlignment = VerticalAlignment.Center; var recent = EmojiBook.Recent();
            grid.Hover = i => name.Text = i == null ? "" : char.ToUpper(i.Name[0]) + i.Name.Substring(1); grid.Use = i => { EmojiBook.Used(i); if (f != null) f.Shut(); use(i); };
            Action draw = delegate { bool find = field.Box.Text.Trim() != ""; var l = find ? EmojiBook.Search(field.Box.Text) : tab == 0 ? recent.Concat(EmojiBook.All[0].Except(recent)).ToList() : EmojiBook.All[tab - 1]; scroll.Go(0, false); grid.Fill(l); none.Visibility = l.Count == 0 ? Visibility.Visible : Visibility.Collapsed; for (int i = 0; i < tabs.Count; i++) { tabs[i].BorderBrush = !find && i == tab ? SetPaint.Accent : Brushes.Transparent; tabs[i].Opacity = !find && i == tab ? 1 : 0.62; } };
            Action<int> pick = n => { tab = (n + 8) % 8; if (tab == 0 && recent.Count == 0) tab = n < 0 ? 7 : 1; if (field.Box.Text != "") field.Box.Text = ""; draw(); };
            var row = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Margin = new Thickness(0, 0, 0, 10) }; string[] says = new[] { "Used last" }.Concat(EmojiList.Names).Concat(new[] { "Signs and letters" }).ToArray();
            for (int i = 0; i < 8; i++) { int n = i; FrameworkElement look; Drawing d = i > 0 && i < 7 && font != null ? font.Of(marks[i - 1]) : null; if (d != null) look = new Image { Source = new DrawingImage(d), Width = 18, Height = 18 }; else if (i == 0) look = Ui.I("\uE81C", 15); else look = Ui.T("\u20AC", 16, null, true); look.HorizontalAlignment = HorizontalAlignment.Center; look.VerticalAlignment = VerticalAlignment.Center; var t = new SetTap(look, () => pick(n), 0, 26) { Height = 32, CornerRadius = new CornerRadius(8), Focusable = false, ToolTip = says[i], Margin = new Thickness(1, 0, 1, 0), Visibility = i == 0 && recent.Count == 0 ? Visibility.Collapsed : Visibility.Visible }; tabs.Add(t); row.Children.Add(t); }
            field.Box.TextChanged += delegate { draw(); }; scroll.Moved += at => grid.Look(at); var hold = new Grid { Height = grid.See }; hold.Children.Add(scroll); hold.Children.Add(none); var body = Ui.Col(field.At(0, 0, 0, 10), row, hold, name.At(6, 10, 6, 0)); if (recent.Count == 0) tab = 1; draw();
            body.PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                e.Handled = true; int was = grid.Pick; if (e.Key == Key.Right) grid.Go(was + 1); else if (e.Key == Key.Left) grid.Go(was - 1); else if (e.Key == Key.Down) grid.Go(was + EmojiGrid.Across); else if (e.Key == Key.Up) grid.Go(was - EmojiGrid.Across);
                else if (e.Key == Key.Tab) { pick(tab + (Keyboard.Modifiers == ModifierKeys.Shift ? -1 : 1)); return; } else if (e.Key == Key.Enter && grid.Now != null) { grid.Use(grid.Now); return; } else { e.Handled = false; return; } scroll.Into(grid.Pick / EmojiGrid.Across * EmojiGrid.Cell, EmojiGrid.Cell);
            };
            f = new Flyout(m, "emoji", body, EmojiGrid.Across * EmojiGrid.Cell + 38); f.Drop((m.Full.L + m.Full.R) / 2, m.Full.T + (int)(m.Full.H * 0.24), true); if (!App.Preview) field.Box.Focus();
        }

        [StructLayout(LayoutKind.Sequential)] struct KEY { public ushort Vk, Scan; public uint Flags, Time; public IntPtr Extra; } [StructLayout(LayoutKind.Explicit, Size = 40)] struct INPUT { [FieldOffset(0)] public uint Kind; [FieldOffset(8)] public KEY K; }
        [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, INPUT[] i, int size);
        // Typed straight into your app; the clipboard is left alone.
        static void Type(string text, IntPtr to)
        {
            if (App.Preview || to == IntPtr.Zero || !N.IsWindow(to)) return; N.Focus(to); int n = 0; var t = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(30) };
            t.Tick += delegate { bool held = new[] { 0x10, 0x11, 0x12, 0x5B, 0x5C, 0x0D }.Any(k => N.GetAsyncKeyState(k) < 0); if (n++ > 0 && !held && N.GetForegroundWindow() == to) { t.Stop(); var l = new List<INPUT>(); foreach (char c in text) foreach (uint up in new uint[] { 0, 2 }) l.Add(new INPUT { Kind = 1, K = new KEY { Scan = c, Flags = 4 | up, Extra = unchecked((IntPtr)(long)N.Mine.ToUInt64()) } }); if (SendInput((uint)l.Count, l.ToArray(), Marshal.SizeOf(typeof(INPUT))) == 0) Log.Write("emoji could not be typed " + Marshal.GetLastWin32Error()); } else if (n > 30) t.Stop(); }; t.Start();
        }

        internal static void Look() { Config.Now.Emoji = new List<string> { "\U0001F602", "\u2764\uFE0F", "\U0001F525", "\U0001F44D" }; Open(App.Tiler.Mons[0], delegate { }, ""); }
        internal static List<string> Check()
        {
            var bad = new List<string>(); EmojiFont f = EmojiFont.Open(); if (f == null) { bad.Add("no colours from the font"); return bad; } int gone = EmojiBook.All.Take(EmojiBook.Signs).SelectMany(l => l).Count(i => f.Of(i.Code) == null); if (gone > 0) bad.Add(gone + " emoji without a picture");
            foreach (string q in new[] { "hart", "pizza", "lachen", "duim", "kerst", "euro", "pijl", "fire", "heart" }) if (EmojiBook.Search(q).Count == 0) bad.Add("nothing for " + q); if (EmojiBook.Search("qqzz").Count > 0) bad.Add("finds nonsense"); if (EmojiBook.All.SelectMany(l => l).GroupBy(i => i.Text).Any(g => g.Count() > 1)) bad.Add("one is there twice");
            var was = Config.Now; try { Config.Now = new Config(); foreach (EmojiItem i in EmojiBook.All[0].Take(40)) EmojiBook.Used(i); EmojiBook.Used(EmojiBook.All[0][39]); if (Config.Now.Emoji.Count != 27 || EmojiBook.Recent()[0] != EmojiBook.All[0][39]) bad.Add("recent list"); } finally { Config.Now = was; } if (Marshal.SizeOf(typeof(INPUT)) != 40) bad.Add("size of a key press"); return bad;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

// Alt+Tab. Three layers: SwitchBrain decides what a key means (hook thread, pure), SwitchModel and SwitchLayout hold the list and the grid (pure),
// SwitchView draws. Switcher ties them to Windows. The keyboard focus never moves to the panel: the hook keeps the keys away from the app instead,
// so cancelling needs no repair and the focus changes exactly once.
namespace Halo
{
    public enum SwitchOp { Open, OpenApp, Step, Key, Commit, Cancel }

    // Rules that keep keys from sticking:
    //  1. Alt, Ctrl, Shift and the Windows key are never kept from Windows, neither down nor up.
    //  2. A release is kept back only if its press was kept back.
    //  3. Whenever one of them goes up during a session, a harmless key is tapped first, so the app sees no lone Alt (its menu) and Windows no lone Alt+Shift (language).
    //  4. The real key state decides, not memory: a release that was lost (lock screen, administrator window) is noticed at the next key.
    public class SwitchBrain
    {
        public Func<int, bool> Held; public Action<SwitchOp, int> Do; public Action Mask; public Func<bool> Gone;   // Held: the state before this event. Gone: the panel ended by itself or no longer answers
        enum Mode { Off, Hold, Stay }
        Mode mode; bool app, tail, altgr; readonly bool[] eaten = new bool[256]; readonly uint[] seen = new uint[256];
        public bool Active { get { return mode != Mode.Off; } }
        public bool Staying { get { return mode == Mode.Stay; } }
        void Leave() { mode = Mode.Off; tail = Held(0x12); }
        public void Stop() { if (mode == Mode.Off) return; Leave(); Do(SwitchOp.Cancel, 0); }
        public void Reset() { if (mode != Mode.Off) Do(SwitchOp.Cancel, 0); mode = Mode.Off; tail = altgr = false; Array.Clear(eaten, 0, 256); }

        public bool Key(uint vk, uint scan, bool down, uint time)   // true = keep this key away from Windows
        {
            if (vk > 255) return false; if (mode != Mode.Off && Gone()) Stop();
            if (vk == 0xA2 && scan == 0x21D) { altgr = down; return false; }   // AltGr sends a left Ctrl of its own along
            if (vk == 0x12 || vk == 0xA4 || vk == 0xA5)
            {
                if (down) return false; bool other = vk == 0xA4 && Held(0xA5) || vk == 0xA5 && Held(0xA4);
                if (mode != Mode.Off || tail) Mask(); if (!other) tail = false;
                if (mode == Mode.Hold && !other) { mode = Mode.Off; Do(SwitchOp.Commit, 0); }
                return false;
            }
            if (vk == 0x10 || vk == 0x11 || vk >= 0xA0 && vk <= 0xA3) { if (!down && mode != Mode.Off) Mask(); return false; }
            if (vk == 0x5B || vk == 0x5C) { if (down) Stop(); return false; }
            if (!down) { bool mine = eaten[vk]; eaten[vk] = false; return mine; }

            if (mode == Mode.Hold && !Held(0x12)) Stop();
            bool old = eaten[vk]; if (old && unchecked(time - seen[vk]) > 1200) old = eaten[vk] = false; seen[vk] = time;   // an old entry: its release got lost
            bool passed = !old && Held((int)vk), again = old || passed, tab = vk == 9, grave = scan == 0x29 || scan == 0 && vk == 0xC0, shift = Held(0x10);
            if (mode == Mode.Off)
            {
                if (old) return true;   // still held down from the last session
                if (!tab && !grave || !Held(0x12) || Held(0x5B) || Held(0x5C)) return false; bool ctrl = Held(0xA3) || Held(0xA2) && !altgr;
                if (grave && (ctrl || Held(0xA5) || passed)) return false;   // AltGr with this key types a character on many keyboards
                mode = ctrl ? Mode.Stay : Mode.Hold; app = grave; tail = false; Mask(); Do(app ? SwitchOp.OpenApp : SwitchOp.Open, 0); Do(SwitchOp.Step, shift ? -1 : 1);
            }
            else if (vk == 0x14 || vk == 0x90 || vk == 0x91 || vk == 0x2C || vk >= 0xA6 && vk <= 0xB7) return false;   // lock keys, print screen, media and volume
            else if (tab || grave) { int d = shift != (grave && !app) ? -1 : 1; Do(SwitchOp.Step, again ? d * 2 : d); }   // 2 = held down: stops at the end. The key above Tab walks back
            else if (vk == 0x1B) { if (!again) Stop(); }
            else if (vk == 0x0D) { if (!again) { Leave(); Do(SwitchOp.Commit, 0); } }
            else if (!again || vk == 8 || vk >= 0x25 && vk <= 0x28) Do(SwitchOp.Key, (int)(vk | (scan & 0xFF) << 8 | (shift ? 1u << 16 : 0)));
            if (!passed) eaten[vk] = true; return true;   // a key that was already down before keeps its release
        }
    }

    public class SwitchItem
    {
        public IntPtr H; public Win W; public string Title = "", App = "", Exe = "", Path = "", Id = ""; public int Space; public bool Away, Min, Front, Closing; public double Aspect = 1.6; public DateTime Asked;
        internal SwitchTile Tile; internal IntPtr Thumb; internal RECT Src, Size, Dst; internal byte Seen; internal Rect Box; internal Spring X, Y, Show; internal bool On, Placed;
    }

    // The list, the filter and the selection.
    public class SwitchModel
    {
        public List<SwitchItem> All = new List<SwitchItem>(), Seen = new List<SwitchItem>(); public SwitchItem Sel; public string Query; public int Cap = int.MaxValue;   // Query null = not searching
        public int Index { get { return Seen.IndexOf(Sel); } }
        public int More { get { return Math.Max(0, All.Count(Fits) - Seen.Count); } }
        public void Load(List<SwitchItem> l) { All = l; Query = null; Cap = int.MaxValue; Sel = l.Count > 0 && l[0].Front ? l[0] : null; Seen = l.ToList(); }
        public static int Next(int i, int d, int n, bool wrap) { if (n == 0) return -1; if (i < 0) return d > 0 ? 0 : n - 1; int j = i + d; return j >= 0 && j < n ? j : wrap ? (j % n + n) % n : i; }
        public void Step(int d, bool wrap) { int i = Next(Index, d, Seen.Count, wrap); Sel = i < 0 ? null : Seen[i]; }
        bool Fits(SwitchItem i) { if (string.IsNullOrEmpty(Query)) return true; foreach (string w in Query.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) if (!Has(i.App, w) && !Has(i.Title, w) && !Has(i.Exe, w)) return false; return true; }
        static bool Has(string s, string w) { return s.IndexOf(w, StringComparison.CurrentCultureIgnoreCase) >= 0; }
        public void SetCap(int n) { Cap = Math.Max(1, n); Filter(false); }
        public void Find(string q) { Query = q; Filter(!string.IsNullOrEmpty(q)); }
        void Filter(bool pick)
        {
            int at = Math.Max(0, Index); Seen = All.Where(Fits).Take(Cap).ToList(); if (Seen.Count == 0) { Sel = null; return; }
            if (!pick) { if (Sel != null && !Seen.Contains(Sel)) Sel = Seen[Math.Min(at, Seen.Count - 1)]; return; }
            string q = Query.Trim(); Sel = Seen.Find(i => !i.Front && i.App.StartsWith(q, StringComparison.CurrentCultureIgnoreCase)) ?? Seen.Find(i => !i.Front) ?? Seen[0];
        }
        public void Remove(SwitchItem i) { if (!All.Remove(i)) return; int at = Index; bool was = Sel == i; Seen = All.Where(Fits).Take(Cap).ToList(); if (was) Sel = Seen.Count == 0 ? null : Seen[Math.Min(Math.Max(0, at), Seen.Count - 1)]; }
        public void Row(int d)   // to the tile above or below that is closest
        {
            if (Sel == null) { Step(d, true); return; } double y = Sel.Box.Y, x = Sel.Box.X + Sel.Box.Width / 2; var rows = Seen.Where(i => d > 0 ? i.Box.Y > y + 1 : i.Box.Y < y - 1).ToList(); if (rows.Count == 0) return;
            double to = d > 0 ? rows.Min(i => i.Box.Y) : rows.Max(i => i.Box.Y); Sel = rows.Where(i => Math.Abs(i.Box.Y - to) < 1).OrderBy(i => Math.Abs(i.Box.X + i.Box.Width / 2 - x)).First();
        }
    }

    // Rows of tiles that all have the same height and are as wide as their window's shape asks.
    public static class SwitchLayout
    {
        public const double Pad = 10, Cap = 34, CapGap = 9, Gap = 2, Most = 190, Least = 84;
        public static double Wide(double aspect, double h) { return Math.Round(Math.Max(116, Ui.Clamp(aspect, 0.6, 1.9) * h)) + 2 * Pad; }
        public static double RowH(double h) { return h + CapGap + Cap + 2 * Pad; }
        static int Rows(double[] w, double max) { int r = 1; double x = 0; foreach (double v in w) { if (x > 0 && x + Gap + v > max) { r++; x = v; } else x += (x > 0 ? Gap : 0) + v; } return r; }
        static double Even(double[] w, double max)   // the narrowest width that needs no more rows: evenly filled rows
        {
            if (w.Length == 0) return max; int r = Rows(w, max); double a = w.Max(), b = max; for (int i = 0; i < 14 && b - a > 1; i++) { double m = (a + b) / 2; if (Rows(w, m) <= r) b = m; else a = m; } return b;
        }
        // Picks the picture height, the size of the grid and how many windows fit.
        public static double Choose(IList<double> aspects, double maxW, double maxH, out Size size, out int fit)
        {
            double best = 0, pick = Least; fit = aspects.Count;
            for (double h = Most; h >= Least; h -= 2)
            {
                int r = Rows(aspects.Select(a => Wide(a, h)).ToArray(), maxW); if (r * RowH(h) > maxH) continue;
                double score = h * (1 - 0.09 * (r - 1)); if (score > best) { best = score; pick = h; }
            }
            if (best == 0) { int most = Math.Max(1, (int)(maxH / RowH(Least))); while (fit > 1 && Rows(aspects.Take(fit).Select(a => Wide(a, Least)).ToArray(), maxW) > most) fit--; }
            var w = aspects.Take(fit).Select(a => Wide(a, pick)).ToArray(); double even = Even(w, maxW); size = new Size(Math.Ceiling(even), Rows(w, even) * RowH(pick)); return pick;
        }
        // Places tiles centred in an area of this size.
        public static Rect[] Place(IList<double> aspects, double h, Size area)
        {
            var o = new Rect[aspects.Count]; if (o.Length == 0) return o; var w = aspects.Select(a => Wide(a, h)).ToArray(); double max = Even(w, area.Width), y = Math.Max(0, Math.Round((area.Height - Rows(w, max) * RowH(h)) / 2));
            for (int i = 0; i < w.Length; )
            {
                int j = i; double x = 0; while (j < w.Length && (j == i || x + Gap + w[j] <= max)) { x += (j > i ? Gap : 0) + w[j]; j++; }
                double at = Math.Round((area.Width - x) / 2); for (; i < j; i++) { o[i] = new Rect(at, y, w[i], RowH(h)); at += w[i] + Gap; } y += RowH(h);
            }
            return o;
        }
    }

    // One window in the grid. Moves and fades by transform only, so nothing is laid out again while it glides.
    class SwitchTile : Canvas
    {
        static readonly Brush card = Ui.B(20, 255, 255, 255); readonly Border face = new Border { CornerRadius = new CornerRadius(6), Background = card }, chip; readonly Image big = new Image { Width = 52, Height = 52 }, small = new Image { Width = 24, Height = 24 };
        readonly TextBlock title = Ui.T("", 12.5, null, false), sub = Ui.T("", 11.5, Ui.Dim, false), num = Ui.T("", 11, Ui.Dim, true); readonly StackPanel text; public readonly TranslateTransform Move = new TranslateTransform(); public readonly ScaleTransform Grow = new ScaleTransform(1, 1); public SwitchItem Item;
        public SwitchTile()
        {
            var t = new TransformGroup(); t.Children.Add(Grow); t.Children.Add(Move); RenderTransform = t; IsHitTestVisible = false; face.Child = big; num.HorizontalAlignment = HorizontalAlignment.Center;
            text = Ui.Col(title, sub); chip = new Border { Child = num, MinWidth = 18, Height = 18, CornerRadius = new CornerRadius(5), BorderBrush = Ui.Line, BorderThickness = new Thickness(1), Padding = new Thickness(3, 0, 3, 1) };
            RenderOptions.SetBitmapScalingMode(big, BitmapScalingMode.HighQuality); RenderOptions.SetBitmapScalingMode(small, BitmapScalingMode.HighQuality); foreach (UIElement e in new UIElement[] { face, small, text, chip }) Children.Add(e);
        }
        public void Fill(SwitchItem i, double h, double scale)
        {
            Item = i; double w = SwitchLayout.Wide(i.Aspect, h), p = SwitchLayout.Pad, y = p + h + SwitchLayout.CapGap; Width = w; Height = SwitchLayout.RowH(h); Grow.CenterX = w / 2; Grow.CenterY = Height / 2;
            face.Width = w - 2 * p; face.Height = h; SetLeft(face, p); SetTop(face, p); SetLeft(small, p); SetTop(small, y + 5); SetLeft(text, p + 32); SetTop(text, y); SetTop(chip, y + 8); SetLeft(chip, w - p - 18);
            title.Text = i.Title == "" ? i.App : i.Title; Mark(i); small.Source = big.Source = null; Icon(i, small, (int)(24 * scale * 1.5)); if (i.Min) Icon(i, big, (int)(52 * scale * 1.5));
        }
        public void Mark(SwitchItem i)   // what can change while the panel is open
        {
            chip.Visibility = i.Away ? Visibility.Visible : Visibility.Collapsed; num.Text = i.Space.ToString(); double room = Width - 2 * SwitchLayout.Pad - 32 - (i.Away ? 26 : 0); title.MaxWidth = sub.MaxWidth = Math.Max(20, room);
            sub.Text = i.Min ? "Minimised" : i.App; big.Visibility = i.Min ? Visibility.Visible : Visibility.Hidden; if (i.Min && big.Source == null) Icon(i, big, 104);
            if (App.Preview) face.Child = i.Min ? (UIElement)big : new SwitchFake(i.H.ToInt32(), i.Aspect);
        }
        void Icon(SwitchItem i, Image to, int px)
        {
            if (App.Preview) { to.Source = Icons.Pixels(i.Id, i.Path, i.Exe, i.App, px); return; }
            ImageSource s = Icons.Later(i.Id, i.Path, i.Exe, i.App, px, p => { if (Item == i) to.Source = p; }); if (s != null) to.Source = s;
        }
    }
    class SwitchFake : FrameworkElement   // stands in for a live picture, in previews only
    {
        readonly int n; readonly double a; public SwitchFake(int k, double aspect) { n = k; a = aspect; }
        protected override void OnRender(DrawingContext d)
        {
            double w = Math.Min(ActualWidth, ActualHeight * a), h = w / a; bool light = n % 3 == 1; d.PushTransform(new TranslateTransform((ActualWidth - w) / 2, (ActualHeight - h) / 2)); d.DrawRectangle(light ? Ui.B(255, 232, 234, 240) : Ui.B(255, 30, 33, 44), null, new Rect(0, 0, w, h)); Brush l = light ? Ui.B(40, 0, 0, 0) : Ui.B(34, 255, 255, 255);
            d.DrawRectangle(l, null, new Rect(0, 0, w, h * 0.09)); if (n % 2 == 0) d.DrawRectangle(l, null, new Rect(0, h * 0.09, w * 0.22, h * 0.91)); double x = n % 2 == 0 ? w * 0.28 : w * 0.08; for (int i = 0; i < 6; i++) d.DrawRectangle(l, null, new Rect(x, h * (0.2 + i * 0.12), w * (0.3 + 0.07 * ((n + i * 3) % 5)), h * 0.045)); d.Pop();
        }
    }
    class SwitchRing : FrameworkElement   // the plate behind the selected window, outlined in Halo's three tones
    {
        readonly DrawingVisual v = new DrawingVisual(); readonly RectangleGeometry g = new RectangleGeometry(new Rect(0, 0, 10, 10), 11, 11);
        public SwitchRing()
        {
            var b = new LinearGradientBrush { StartPoint = new Point(0.05, 0), EndPoint = new Point(0.95, 1) }; b.GradientStops.Add(new GradientStop(Color.FromArgb(235, 255, 255, 255), 0)); b.GradientStops.Add(new GradientStop(Color.FromArgb(215, 168, 196, 255), 0.5)); b.GradientStops.Add(new GradientStop(Color.FromArgb(215, 255, 178, 140), 1)); b.Freeze();
            var p = new Pen(b, 1.5); p.Freeze(); using (DrawingContext d = v.RenderOpen()) d.DrawDrawing(new GeometryDrawing(Ui.B(30, 255, 255, 255), p, g)); AddVisualChild(v); IsHitTestVisible = false;
        }
        public void Set(double x, double y, double w, double h) { g.Rect = new Rect(x + 1, y + 1, Math.Max(1, w - 2), Math.Max(1, h - 2)); }
        protected override int VisualChildrenCount { get { return 1; } } protected override Visual GetVisualChild(int i) { return v; }
    }

    // Made once, then kept fully transparent and far away. Its size is set before it appears and never changes while it is visible.
    class SwitchView : GlassWindow
    {
        const double Edge = 14, Foot = 38; public readonly SwitchModel Model; readonly Canvas root = new Canvas { ClipToBounds = true, Background = Ui.Clear }, grid = new Canvas(); readonly SwitchRing ring = new SwitchRing(); readonly Border rim; readonly StackPanel hints = Ui.Row(), find; readonly TextBlock query = Ui.T("", 14, null, false), count = Ui.T("", 12, Ui.Dim, false), note = Ui.T("", 12.5, Ui.Dim, false), full = Ui.T("", 12.5, null, false), none = Ui.T("No window matches", 13, Ui.Dim, false); readonly Border bottom;
        readonly Stack<SwitchTile> spare = new Stack<SwitchTile>(); double pic; Size area; Spring rx, ry, rw, ron, fade, rise; bool ringed, moving, leaving, up; long last; int px, py, pw, ph; POINT mouse; DateTime noteTill;
        public Action<SwitchItem> Hover, Click, Shut; public Action<int> Wheel; public bool Up { get { return up; } } public RECT Bounds { get { return new RECT(px, py, px + pw, py + ph); } }

        public SwitchView(Mon m, SwitchModel model) : base(m)
        {
            Model = model; Shade = 0xD21C1614; Title = "Halo switcher"; rim = new Border { BorderBrush = Ui.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), IsHitTestVisible = false };
            find = Ui.Row(Ui.I("\uE721", 13), query.At(10, 0, 0, 1), new Border { Width = 1.5, Height = 16, Background = Ui.White, Margin = new Thickness(2, 0, 0, 0) }, count.At(14, 0, 0, 0)); full.HorizontalAlignment = HorizontalAlignment.Left;
            var g = new Grid { Margin = new Thickness(Edge + SwitchLayout.Pad, 0, Edge + SwitchLayout.Pad, 0) }; g.Children.Add(full); g.Children.Add(hints); g.Children.Add(find); g.Children.Add(note); find.HorizontalAlignment = note.HorizontalAlignment = none.HorizontalAlignment = HorizontalAlignment.Center;
            bottom = new Border { Child = g, Height = Foot - 6 }; Canvas.SetLeft(grid, Edge); Canvas.SetTop(grid, Edge); foreach (UIElement e in new UIElement[] { grid, bottom, none, rim }) root.Children.Add(e); grid.Children.Add(ring); Content = root;
            root.MouseMove += delegate(object s, MouseEventArgs e) { POINT p; if (!up || !N.GetCursorPos(out p) || Math.Abs(p.X - mouse.X) + Math.Abs(p.Y - mouse.Y) < 3) return; mouse = p; SwitchItem i = At(e.GetPosition(grid)); if (i != null && i != Model.Sel) Hover(i); };
            root.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { SwitchItem i = At(e.GetPosition(grid)); if (up && i != null) Click(i); };
            root.MouseDown += delegate(object s, MouseButtonEventArgs e) { SwitchItem i = At(e.GetPosition(grid)); if (up && i != null && e.ChangedButton == MouseButton.Middle) Shut(i); };
            root.MouseWheel += delegate(object s, MouseWheelEventArgs e) { if (up) Wheel(e.Delta > 0 ? -1 : 1); };
        }
        SwitchItem At(Point p) { return Model.Seen.Find(i => i.Box.Contains(p)); }
        static double Pace { get { return Ui.Clamp(Config.Now.AnimationMs / 190.0, 0.4, 2); } }
        static bool Still { get { return Config.Now.AnimationMs == 0; } }
        static UIElement Cap(string k, string t) { return Ui.Row(new Border { Child = Ui.T(k, 11, Ui.B(190, 255, 255, 255), true), Background = Ui.Faint, CornerRadius = new CornerRadius(4), Padding = new Thickness(5, 0, 5, 1), Height = 18 }, Ui.T(t, 11.5, Ui.Dim, false).At(6, 0, 0, 0)).At(16, 0, 0, 0); }

        // Everything that takes time, done while the panel is still invisible.
        public void Prepare(Mon m)
        {
            M = m; leaving = false; noteTill = DateTime.MinValue; double k = m.Scale, mw = m.Full.W / k, mh = m.Full.H / k; int fit; var a = Model.All.Select(i => i.Aspect).ToList();
            pic = SwitchLayout.Choose(a, Math.Min(1640, mw * (mw > mh ? 0.86 : 0.93)) - 2 * Edge, mh * 0.74 - 2 * Edge - Foot, out area, out fit); Model.SetCap(fit); area.Width = Math.Max(area.Width, Math.Min(500, mw - 40)); double w = area.Width + 2 * Edge, h = area.Height + 2 * Edge + Foot;
            pw = Px(w); ph = Px(h); px = m.Full.L + (m.Full.W - pw) / 2; py = m.Full.T + (m.Full.H - ph) / 2; rim.Width = root.Width = w; rim.Height = root.Height = h; bottom.Width = w; Canvas.SetTop(bottom, h - Foot); Canvas.SetLeft(none, w / 2 - 56); Canvas.SetTop(none, h / 2 - 30);
            hints.Children.Clear(); hints.Children.Add(Cap("Q", "Close")); hints.Children.Add(Cap("M", "Minimise")); if (Rooms.Count > 1) hints.Children.Add(Cap("1\u2013" + Rooms.Count, "Send to workspace")); hints.Children.Add(Cap("Space", Model.More > 0 ? "Find (" + Model.More + " more)" : "Find"));
            bool room = w >= 900; full.Visibility = room ? Visibility.Visible : Visibility.Collapsed; full.MaxWidth = Math.Max(10, w - 540); hints.HorizontalAlignment = room ? HorizontalAlignment.Right : HorizontalAlignment.Center;
            fade.X = 0; fade.V = rise.V = 0; rise.X = Still ? 0 : 10; ringed = false; Lay(true); if (!App.Preview) { Alpha = 0; Away(); if (!IsVisible) { Show(); Away(); } }
        }
        void Away() { Place(new RECT(-30000, -30000, -30000 + Math.Max(10, pw), -30000 + Math.Max(10, ph))); }
        public void Reveal()
        {
            up = true; N.GetCursorPos(out mouse); foreach (SwitchItem i in Model.All) Hook(i); var r = new RECT(px, py + Px(rise.X), px + pw, py + ph + Px(rise.X)); Place(r); Place(r);   // twice: arriving on a screen with another scale changes the size once
            if (Still) { fade.X = 1; Draw(); } else Run();
        }
        public void Leave() { if (!up) { Park(); return; } up = false; leaving = true; if (Still) Park(); else Run(); }
        public void Park()   // closed for good: nothing left running or registered
        {
            if (moving) { moving = false; Pulse.Tick -= Frame; } up = leaving = false; if (!App.Preview && H != IntPtr.Zero) { Alpha = 0; Away(); }
            foreach (SwitchItem i in Model.All.Concat(going).ToList()) { Unhook(i); Free(i); } going.Clear(); Model.Load(new List<SwitchItem>());
        }
        readonly List<SwitchItem> going = new List<SwitchItem>();
        void Free(SwitchItem i) { if (i.Tile == null) return; grid.Children.Remove(i.Tile); i.Tile.Item = null; if (spare.Count < 40) spare.Push(i.Tile); i.Tile = null; }
        public void Lose(SwitchItem i) { if (i.Tile != null) { i.On = false; if (Still) { Unhook(i); Free(i); } else going.Add(i); } Model.Remove(i); Lay(false); }   // it shrinks away and the others close the gap

        // Where everything belongs now; the springs do the rest.
        public void Lay(bool jump)
        {
            var see = Model.Seen; var box = SwitchLayout.Place(see.Select(i => i.Aspect).ToList(), pic, area); foreach (SwitchItem i in Model.All) i.On = false; jump |= Still;
            for (int n = 0; n < see.Count; n++)
            {
                SwitchItem i = see[n]; i.On = true; i.Box = box[n]; if (i.Tile == null) { i.Tile = spare.Count > 0 ? spare.Pop() : new SwitchTile(); i.Tile.Fill(i, pic, M.Scale); grid.Children.Add(i.Tile); if (up) Hook(i); }
                if (jump || !i.Placed || i.Show.X < 0.02) { i.X = new Spring(box[n].X); i.Y = new Spring(box[n].Y); if (jump || !i.Placed && !up) i.Show = new Spring(1); i.Placed = true; }
            }
            if (jump) foreach (SwitchItem i in Model.All) if (!i.On) i.Show = new Spring(0); Select(jump); Words();
        }
        public void Select(bool jump)
        {
            SwitchItem s = Model.Sel; full.Text = s == null ? "" : s.Title; if (s != null && (jump || !ringed || Still)) { rx = new Spring(s.Box.X); ry = new Spring(s.Box.Y); rw = new Spring(s.Box.Width); ringed = true; if (jump || Still) ron = new Spring(1); } if (s == null && (jump || Still)) ron = new Spring(0);
            if (Still && up) Draw(); else if (up) Run(); else Draw();
        }
        public void Say(string s) { note.Text = s; noteTill = DateTime.Now.AddSeconds(3); Words(); }
        public void Tick() { if (noteTill != DateTime.MinValue && DateTime.Now > noteTill) { noteTill = DateTime.MinValue; Words(); } }
        void Words()
        {
            bool q = Model.Query != null, n = noteTill != DateTime.MinValue; query.Text = Model.Query ?? ""; count.Text = Model.Query == "" ? "Type an app or title" : Model.Seen.Count + " of " + Model.All.Count;
            Visibility no = Visibility.Hidden, yes = Visibility.Visible; note.Visibility = n ? yes : no; find.Visibility = q && !n ? yes : no; hints.Visibility = !q && !n ? yes : no; full.Opacity = q || n ? 0 : 0.86; none.Visibility = Model.Seen.Count == 0 ? yes : no;
        }

        // ---- live pictures
        [DllImport("dwmapi.dll")] static extern int DwmQueryThumbnailSourceSize(IntPtr id, out POINT s);
        void Hook(SwitchItem i)
        {
            if (App.Preview || !up || i.Thumb != IntPtr.Zero || i.Min || i.Tile == null) return; IntPtr id; if (N.DwmRegisterThumbnail(H, i.H, out id) != 0) return; i.Thumb = id; i.Dst = new RECT(); i.Seen = 0; Measure(i); Aim(i);
        }
        void Unhook(SwitchItem i) { if (i.Thumb == IntPtr.Zero) return; N.DwmUnregisterThumbnail(i.Thumb); i.Thumb = IntPtr.Zero; }
        static void Measure(SwitchItem i)   // leaves out the invisible border around a window
        {
            POINT s; RECT r = N.Rect(i.H), f = N.Frame(i.H); i.Size = r; if (DwmQueryThumbnailSourceSize(i.Thumb, out s) != 0 || s.X < 1 || s.Y < 1) { i.Src = new RECT(0, 0, Math.Max(1, r.W), Math.Max(1, r.H)); return; } i.Src = new RECT(0, 0, s.X, s.Y);
            int a = f.L - r.L, b = f.T - r.T, c = r.R - f.R, d = r.B - f.B; if (s.X == r.W && s.Y == r.H && Math.Min(Math.Min(a, b), Math.Min(c, d)) >= 0 && Math.Max(Math.Max(a, b), Math.Max(c, d)) <= 40 && f.W > 0) i.Src = new RECT(a, b, s.X - c, s.Y - d);
        }
        public void Refresh(SwitchItem i, bool min)   // minimised, restored, resized or sent away meanwhile
        {
            if (min != i.Min) { i.Min = min; if (min) Unhook(i); else Hook(i); if (i.Tile != null) i.Tile.Mark(i); return; }
            if (i.Thumb == IntPtr.Zero) return; RECT r = N.Rect(i.H); if (r.W != i.Size.W || r.H != i.Size.H) { Measure(i); i.Dst = new RECT(); Aim(i); }
        }
        public void Mark(SwitchItem i) { if (i.Tile != null) i.Tile.Mark(i); }
        void Aim(SwitchItem i)
        {
            if (i.Thumb == IntPtr.Zero) return; double k = M.Scale, g = 0.92 + 0.08 * i.Show.X, bw = (i.Box.Width - 2 * SwitchLayout.Pad) * g, bh = pic * g, s = Math.Min(bw / i.Src.W, bh / i.Src.H), w = i.Src.W * s, h = i.Src.H * s, rowh = SwitchLayout.RowH(pic);
            double cx = Edge + i.X.X + i.Box.Width / 2, cy = Edge + i.Y.X + rowh / 2 + (SwitchLayout.Pad + pic / 2 - rowh / 2) * g; int l = (int)Math.Round((cx - w / 2) * k), t = (int)Math.Round((cy - h / 2) * k); var d = new RECT(l, t, l + Math.Max(1, (int)Math.Round(w * k)), t + Math.Max(1, (int)Math.Round(h * k)));
            byte o = (byte)Math.Round(255 * Ui.Clamp(i.Show.X, 0, 1) * Ui.Clamp(fade.X, 0, 1) * (i.Closing ? 0.45 : 1)); if (d.Same(i.Dst) && o == i.Seen) return; i.Dst = d; i.Seen = o;
            var p = new N.THUMB { Flags = 1 | 2 | 4 | 8, Dst = d, Src = i.Src, Opacity = o, Visible = o > 0 ? 1 : 0 }; N.DwmUpdateThumbnailProperties(i.Thumb, ref p);
        }

        // ---- motion: runs only while something moves
        void Run() { if (moving || App.Preview) return; moving = true; last = Stopwatch.GetTimestamp(); Pulse.Tick += Frame; }
        void Frame(object s, EventArgs e)
        {
            try { long n = Stopwatch.GetTimestamp(); double dt = Math.Min(0.04, (n - last) / (double)Stopwatch.Frequency); if (dt < 0.002) return; last = n; bool busy = Step(dt); if (!moving) return; Draw(); if (busy) return; moving = false; Pulse.Tick -= Frame; if (leaving) Park(); }
            catch (Exception x) { Log.Write("switcher: " + x); Park(); Switcher.Broken(); }
        }
        public bool Step(double dt)   // true = still moving
        {
            double w = 5830.0 / (170 * Pace), f = 5830.0 / ((leaving ? 110 : 150) * Pace); bool b = fade.Go(leaving ? 0 : 1, f, 1, dt, 0.004); b |= rise.Go(leaving ? 5 : 0, f, 1, dt, 0.3);
            foreach (SwitchItem i in Model.All) b |= Step(i, w, dt); for (int n = going.Count - 1; n >= 0; n--) if (Step(going[n], w, dt)) b = true; else { Unhook(going[n]); Free(going[n]); going.RemoveAt(n); }
            SwitchItem s = Model.Sel; if (s != null) { b |= rx.Go(s.Box.X, w, 0.86, dt, 0.2); b |= ry.Go(s.Box.Y, w, 0.86, dt, 0.2); b |= rw.Go(s.Box.Width, w, 1, dt, 0.2); } b |= ron.Go(s == null ? 0 : 1, w, 1, dt, 0.01); return b;
        }
        static bool Step(SwitchItem i, double w, double dt) { if (i.Tile == null) return false; bool b = i.X.Go(i.Box.X, w, 1, dt, 0.2); b |= i.Y.Go(i.Box.Y, w, 1, dt, 0.2); return i.Show.Go(i.On ? 1 : 0, w, 1, dt, 0.006) || b; }
        public void Draw()
        {
            foreach (SwitchItem i in Model.All) Draw(i); foreach (SwitchItem i in going) Draw(i); ring.Set(rx.X, ry.X, rw.X, SwitchLayout.RowH(pic)); ring.Opacity = Ui.Clamp(ron.X, 0, 1);
            if (App.Preview || !up && !leaving) return; Alpha = (byte)Math.Round(255 * Ui.Clamp(fade.X, 0, 1)); int d = (int)Math.Round(rise.X * M.Scale); Place(new RECT(px, py + d, px + pw, py + d + ph));
        }
        void Draw(SwitchItem i)
        {
            SwitchTile t = i.Tile; if (t == null) return; t.Move.X = i.X.X; t.Move.Y = i.Y.X; t.Grow.ScaleX = t.Grow.ScaleY = 0.92 + 0.08 * i.Show.X; t.Opacity = Ui.Clamp(i.Show.X, 0, 1) * (i.Closing ? 0.45 : 1); Aim(i);
        }
        public void Picture(string name) { Draw(); Content = null; App.Shoot(root, root.Width, root.Height, name); }
        protected override void OnClosed(EventArgs e) { foreach (SwitchItem i in Model.All.Concat(going)) Unhook(i); if (moving) { moving = false; Pulse.Tick -= Frame; } base.OnClosed(e); }
    }

    public static class Switcher
    {
        [DllImport("user32.dll")] static extern IntPtr GetLastActivePopup(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr h);
        [DllImport("user32.dll")] static extern void SwitchToThisWindow(IntPtr h, bool altTab);
        [DllImport("user32.dll")] static extern IntPtr OpenInputDesktop(uint f, bool inherit, uint access);
        [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetKeyboardLayout(uint thread);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ToUnicodeEx(uint vk, uint scan, byte[] state, StringBuilder s, int n, uint f, IntPtr layout);
        class Order { public IntPtr[] H; public string[] App; }          // most recently used first
        class Aim { public IntPtr[] H; public int I; public int Id; }    // the list on screen and the selection
        class Box { public RECT R; }
        const int WaitMs = 120, EarlyMs = 45, SaveMs = 220;
        public static volatile bool On = true;   // false: Windows' own Alt+Tab

        // Shared between the threads. Every session has a number; each side only ever writes its own marks.
        static Dispatcher ui; static Tiler tiler; static SwitchBrain brain; static readonly object gate = new object();
        static volatile int id, freed, closed; static int claimed, ahead, waiting; static volatile int asked; static volatile bool appOnly; static volatile Order order = new Order { H = new IntPtr[0], App = new string[0] }; static volatile Aim aim; static volatile Box box; static System.Threading.Timer rescue;

        // ---- hook thread: a few microseconds each
        public static bool Hook(uint vk, uint scan, bool down, uint time) { return brain != null && (On && Parts.On("switcher") || brain.Active) && brain.Key(vk, scan, down, time); }
        public static void Press(int x, int y) { if (brain == null || !brain.Active) return; Box b = box; if (b != null && !b.R.Has(x, y)) brain.Stop(); }   // a click outside the panel ends it; the click itself goes through
        public static void Reset() { if (brain != null) brain.Reset(); }
        static bool Down(int k) { return (N.GetAsyncKeyState(k) & 0x8000) != 0; }
        static bool Gone() { return closed >= id || brain.Staying && Volatile.Read(ref waiting) > 0 && unchecked(Environment.TickCount - asked) > 1500; }   // Halo hangs: give the keyboard back
        static void Post(SwitchOp op, int arg)
        {
            if (op == SwitchOp.Open || op == SwitchOp.OpenApp) { id++; appOnly = op == SwitchOp.OpenApp; Interlocked.Exchange(ref ahead, 0); }
            int s = id; if (op == SwitchOp.Step) Interlocked.Add(ref ahead, Math.Sign(arg)); if (op == SwitchOp.Commit || op == SwitchOp.Cancel) freed = s; if (op == SwitchOp.Commit) rescue.Change(SaveMs, Timeout.Infinite);
            if (Interlocked.Increment(ref waiting) == 1) asked = Environment.TickCount; ui.BeginInvoke(DispatcherPriority.Send, new Action(delegate { try { Handle(s, op, arg); } finally { if (Interlocked.Decrement(ref waiting) > 0) asked = Environment.TickCount; } }));
        }
        // The release always counts. If Halo's own thread has not done the switch by now, this one does it without the panel; bringing a parked window
        // to the front makes the tiler show its workspace as soon as it is awake again.
        static void Rescue(object o)
        {
            try
            {
                int s = freed; if (s != id || closed >= s || !Claim(s)) return; Aim a = aim; IntPtr[] l; int i;
                if (a != null && a.Id == s) { l = a.H; i = a.I; }
                else { Order r = order; IntPtr f = Root(N.GetForegroundWindow()); l = r.H; i = l.Length > 0 && l[0] == f ? 0 : -1; if (appOnly) { int at = Array.IndexOf(r.H, f); if (at < 0) return; l = r.H.Where((h, n) => r.App[n] == r.App[at]).ToArray(); i = Array.IndexOf(l, f); } }
                int left = Volatile.Read(ref ahead); if (left != 0) i = i < 0 && left < 0 ? SwitchModel.Next(0, left, l.Length, true) : l.Length == 0 ? -1 : ((i + left) % l.Length + l.Length) % l.Length; if (i >= 0 && i < l.Length) Front(l[i]);
            }
            catch (Exception e) { Log.Write("switcher rescue: " + e.Message); }
        }
        static bool Claim(int s) { lock (gate) { if (claimed >= s) return false; claimed = s; return true; } }   // exactly one thread carries out a switch

        // ---- focus
        // Windows lets a program change the focus if it received the last input, and suspends the ban while Alt is used; the harmless tap covers both.
        // An app that shows a dialog gets the dialog in front, as with Windows' own Alt+Tab.
        static IntPtr Root(IntPtr h) { IntPtr r = h == IntPtr.Zero ? h : N.GetAncestor(h, 3); return r == IntPtr.Zero ? h : r; }
        static bool InFront(IntPtr h) { IntPtr f = N.GetForegroundWindow(); return f == h || Root(f) == h; }
        static void Front(IntPtr h)
        {
            if (!N.IsWindow(h)) return; if (N.IsIconic(h)) N.ShowWindowAsync(h, 9); IntPtr p = GetLastActivePopup(h), t = p != IntPtr.Zero && p != h && N.IsWindowVisible(p) && IsWindowEnabled(p) ? p : h;
            if (!N.SetForegroundWindow(t) || !InFront(h)) { N.Tap(0xE8); N.SetForegroundWindow(t); }
        }
        static void Go(SwitchItem i)
        {
            Win w = i.W; if (!N.IsWindow(i.H)) return; IntPtr was = N.GetForegroundWindow(); Mon m = tiler.MonOf(w); if (w.Space != tiler.Current(m)) tiler.Go(m, w.Space, false); Front(i.H);
            Later(90, delegate { if (N.GetForegroundWindow() == was && !InFront(i.H) && cur == 0) SwitchToThisWindow(i.H, true); });   // refused twice, for example a minimised administrator window: the call Windows' own Alt+Tab is built on
        }

        // ---- UI thread
        static readonly SwitchModel model = new SwitchModel(); static SwitchView view; static DispatcherTimer show, watch; static int cur, lost; static bool ready; static IntPtr front; static DateTime calm;
        public static bool IsOpen { get { return cur != 0; } }
        public static void Start(Tiler t, Dispatcher d)   // before the hooks start
        {
            tiler = t; ui = d; rescue = new System.Threading.Timer(Rescue, null, Timeout.Infinite, Timeout.Infinite);
            show = new DispatcherTimer(DispatcherPriority.Send, d); show.Tick += delegate { Guarded(Early); }; watch = new DispatcherTimer(DispatcherPriority.Normal, d) { Interval = TimeSpan.FromMilliseconds(80) }; watch.Tick += delegate { Guarded(Watch); };
            t.Changed += Publish; t.FocusChanged += Publish; Publish(); var x = new SwitchBrain { Held = k => k == 0x12 || k == 0xA4, Do = delegate { }, Mask = delegate { }, Gone = () => false };   // compile the hook's path now, not at the first Alt+Tab
            foreach (uint k in new uint[] { 9, 0x25, 0x1B, 0xA4 }) { x.Key(k, 0, true, 0); x.Key(k, 0, false, 0); } x.Reset(); brain = new SwitchBrain { Held = Down, Do = Post, Mask = delegate { N.Tap(0xE8); }, Gone = Gone }; Later(3500, Warm);
        }
        public static void Stop() { On = false; Cancel(); if (view != null) { view.Close(); view = null; } }
        public static void Cancel() { if (cur != 0) End(); }
        internal static void Broken() { if (view != null) { try { view.Close(); } catch { } view = null; } if (cur != 0) { closed = cur; cur = 0; box = null; show.Stop(); watch.Stop(); } }
        static void Later(int ms, Action a) { var t = new DispatcherTimer(DispatcherPriority.Normal, ui) { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += delegate { t.Stop(); Guarded(a); }; t.Start(); }
        static void Guarded(Action a) { try { a(); } catch (Exception e) { Log.Write("switcher: " + e); Broken(); } }
        static void Publish() { var l = tiler.ByUse(); order = new Order { H = l.Select(w => w.H).ToArray(), App = l.Select(w => w.Key).ToArray() }; }
        static SwitchView View()
        {
            if (view != null) return view; view = new SwitchView(tiler.Mons[0], model);
            view.Hover = i => { model.Sel = i; Moved(); }; view.Click = i => { model.Sel = i; int s = cur; if (s != 0 && Claim(s)) { closed = s; Land(); } }; view.Shut = Close; view.Wheel = d => { model.Step(d, false); Moved(); }; return view;
        }
        static void Warm()   // once, a few seconds after the start: window, tiles and icons are made while nobody waits
        {
            if (cur != 0 || view != null || !On) return; Fill(false); Titles(); View().Prepare(tiler.Mons[0]); view.Park();
        }

        static void Handle(int s, SwitchOp op, int arg)
        {
            try
            {
                if (op == SwitchOp.Open || op == SwitchOp.OpenApp) { Open(s, op == SwitchOp.OpenApp); return; }
                if (s != cur) return;
                if (op == SwitchOp.Step) { model.Step(Math.Sign(arg), Math.Abs(arg) == 1); if (s == id) Interlocked.Add(ref ahead, -Math.Sign(arg)); Moved(); }
                else if (op == SwitchOp.Key) Press(arg);
                else if (op == SwitchOp.Commit) { if (Claim(s)) Land(); else End(); }
                else End();
            }
            catch (Exception e) { Log.Write("switcher: " + e); SwitchItem i = model.Sel; Broken(); if (op == SwitchOp.Commit && i != null && N.IsWindow(i.H)) Front(i.H); }
        }
        static void Fill(bool app)
        {
            front = N.GetForegroundWindow(); IntPtr f = Root(front); var l = tiler.ByUse().Where(w => N.IsWindow(w.H)).ToList(); Win now = l.Find(w => w.H == f); if (now != null) { l.Remove(now); l.Insert(0, now); }
            if (app) l = now == null ? new List<Win>() : l.Where(w => w.Key == now.Key).ToList(); model.Load(l.Select(w => new SwitchItem { H = w.H, W = w, Front = w == now, Space = w.Space, Away = w.Space != tiler.Current(tiler.MonOf(w)) }).ToList());
        }
        static void Titles()   // only needed when the panel is really going to show
        {
            foreach (SwitchItem i in model.All)
            {
                Win w = i.W; i.Title = w.Title; i.App = Bar.Name(w); i.Exe = w.Exe; i.Path = w.Path; i.Id = w.Aumid; i.Min = w.Min; RECT r = N.Frame(i.H), t = w.Target; if (i.Min || r.W < 50 || r.H < 50) r = t.W > 50 && t.H > 50 ? t : new RECT(0, 0, 160, 100); i.Aspect = Ui.Clamp(r.W / (double)r.H, 0.4, 3.6);
            }
        }
        internal static int Times;   // how often it was asked for
        static void Open(int s, bool app)
        {
            Times++; if (cur != 0) End(); if (view != null) view.Park(); Fill(app); cur = s; ready = false; lost = 0; calm = DateTime.MinValue; if (model.All.Count == 0) { End(); return; }
            Tell(); show.Interval = TimeSpan.FromMilliseconds(EarlyMs); show.Start(); watch.Start();
        }
        static void Early()   // first tick: build it unseen. Second tick: still held? Then show it.
        {
            if (cur == 0 || freed >= cur) { show.Stop(); return; }
            if (!ready) { ready = true; Titles(); View().Prepare(tiler.ActiveMon()); Tell(); show.Interval = TimeSpan.FromMilliseconds(WaitMs - EarlyMs); return; }
            show.Stop(); if (Flyout.Open != null) { calm = DateTime.Now.AddSeconds(1); Flyout.Open.Shut(); } view.Reveal(); box = new Box { R = view.Bounds };
        }
        static void Moved() { Tell(); if (ready && view != null) view.Select(false); }
        static void Changed() { Tell(); if (ready && view != null) view.Lay(false); }
        static void Tell() { aim = new Aim { Id = cur, H = model.Seen.Select(i => i.H).ToArray(), I = model.Index }; }
        static void Land() { SwitchItem i = model.Sel; try { if (i != null && !InFront(i.H)) Go(i); } finally { End(); } }
        static void End() { closed = Math.Max(closed, cur); cur = 0; box = null; show.Stop(); watch.Stop(); if (view != null) view.Leave(); }

        static void Watch()   // about 12 times a second, only during a session
        {
            if (cur == 0) { watch.Stop(); return; } IntPtr f = N.GetForegroundWindow(); bool alt = Down(0x12);
            if (freed < cur && !brain.Staying)
            {   // Alt is up but nobody told us: the lock screen or an administrator window was in between
                if (alt) lost = 0; else if (++lost >= 2) { int s = cur; IntPtr d = OpenInputDesktop(0, false, 0x100); bool ours = d != IntPtr.Zero; if (ours) CloseDesktop(d); if (ours && f != IntPtr.Zero && f == front && Claim(s)) Land(); else End(); return; }
            }
            if (brain.Staying && f != front) { if (DateTime.Now < calm) front = f; else { End(); return; } }   // you went on with something else
            if (!ready || view == null) return; view.Tick(); bool gap = false;
            foreach (SwitchItem i in model.All.ToList())
            {
                if (!N.IsWindow(i.H) || !N.IsWindowVisible(i.H) || i.Closing && N.Cloaked(i.H)) { view.Lose(i); gap = true; continue; }
                if (i.Closing && (DateTime.Now - i.Asked).TotalMilliseconds > 1200) { i.Closing = false; IntPtr p = GetLastActivePopup(i.H); view.Say(p != i.H && p != IntPtr.Zero ? i.App + " has a question first. Switch to it to answer." : i.App + " did not close yet."); view.Select(false); }
                view.Refresh(i, N.IsIconic(i.H));
            }
            if (gap) { if (model.All.Count == 0) End(); else Tell(); }
        }
        static void Close(SwitchItem i)
        {
            if (i == null || i.Closing) return; calm = DateTime.Now.AddSeconds(2); if (!N.PostMessage(i.H, 0x10, IntPtr.Zero, IntPtr.Zero)) { view.Say(i.App + " runs as administrator, so Halo may not close it."); return; }
            i.Closing = true; i.Asked = DateTime.Now; view.Select(false);
        }
        static void Press(int k)
        {
            if (!ready) { ready = true; Titles(); View().Prepare(tiler.ActiveMon()); } uint vk = (uint)(k & 0xFF), scan = (uint)(k >> 8 & 0xFF); bool shift = (k & 0x10000) != 0, find = model.Query != null; SwitchItem s = model.Sel;
            if (vk == 0x25 || vk == 0x27) { model.Step(vk == 0x25 ? -1 : 1, true); Moved(); return; }
            if (vk == 0x26 || vk == 0x28) { model.Row(vk == 0x26 ? -1 : 1); Moved(); return; }
            if (vk == 0x24 || vk == 0x23) { if (model.Seen.Count > 0) model.Sel = vk == 0x24 ? model.Seen[0] : model.Seen[model.Seen.Count - 1]; Moved(); return; }
            if (vk == 0x2E) { Close(s); return; }
            if (vk == 8) { if (find) { model.Find(model.Query.Length > 1 ? model.Query.Substring(0, model.Query.Length - 1) : null); Changed(); } return; }
            if (!find)
            {
                int n = vk >= 0x31 && vk <= 0x39 ? (int)vk - 0x30 : vk >= 0x61 && vk <= 0x69 ? (int)vk - 0x60 : 0;
                if (vk == 0x51) { Close(s); return; } if (vk == 0x4D) { Minimise(s); return; } if (n > 0) { Send(s, n); return; } if (vk == 0x20) { model.Find(""); Changed(); return; }
            }
            string c = Letter(vk, scan, shift); if (c == "" || (model.Query ?? "").Length > 40 || c == " " && (model.Query ?? "").EndsWith(" ")) return; model.Find((model.Query ?? "") + c); Changed();
        }
        static string Letter(uint vk, uint scan, bool shift)   // in the keyboard layout of the app in front, without the Alt you are holding
        {
            var st = new byte[256]; if (shift) st[0x10] = 0x80; var s = new StringBuilder(8); uint pid; int n = ToUnicodeEx(vk, scan, st, s, 8, 4, GetKeyboardLayout(N.GetWindowThreadProcessId(N.GetForegroundWindow(), out pid))); return n == 1 && !char.IsControl(s[0]) ? s[0].ToString() : "";
        }
        static void Minimise(SwitchItem i)
        {
            if (i == null || i.Closing) return; calm = DateTime.Now.AddSeconds(2); if (i.W.Parked) { view.Say("Already out of sight, on workspace " + i.Space + "."); return; }   // minimised there it would come back off screen
            N.ShowWindowAsync(i.H, N.IsIconic(i.H) ? 4 : 6);   // the watch updates the tile
        }
        static void Send(SwitchItem i, int n)
        {
            if (i == null || n > Rooms.Count) return; calm = DateTime.Now.AddSeconds(2); tiler.Send(i.W, n); i.Space = i.W.Space; i.Away = i.Space != tiler.Current(tiler.MonOf(i.W)); view.Mark(i);
        }

        // ---- pictures and tests, reached through --preview only
        static readonly string[] demo = { "brave|Halo switcher design - Brave|1.6", "code|Switcher.cs - Halo - Visual Studio Code|1.6", "spotify|Spotify Premium|1.5", "windowsterminal|PowerShell|1.25", "discord|general - Discord|0.8", "notepad|Shopping list.txt - Notepad|1.1", "steam|Steam|1.55", "claude|Claude|0.62", "excel|Budget 2026 - Excel|1.78", "mspaint|Untitled - Paint|1.4", "taskmgr|Task Manager|1.3", "outlook|Inbox - Outlook|1.7", "winword|Letter to the municipality - Word|0.9", "calculatorapp|Calculator|0.66" };
        static readonly string[] names = { "Brave", "Visual Studio Code", "Spotify", "Terminal", "Discord", "Notepad", "Steam", "Claude", "Excel", "Paint", "Task Manager", "Outlook", "Word", "Calculator" };
        static List<SwitchItem> Demo(int n) { return Enumerable.Range(0, n).Select(k => { string[] c = demo[k % demo.Length].Split('|'); return new SwitchItem { H = new IntPtr(k + 1), Exe = c[0], Title = c[1], App = names[k % demo.Length], Aspect = double.Parse(c[2], System.Globalization.CultureInfo.InvariantCulture), Front = k == 0, Space = 1 + k % 4 / 2 + k % 5 / 4, Away = 1 + k % 4 / 2 + k % 5 / 4 > 1, Min = k == 3 || k == 9 || k == 17 }; }).ToList(); }
        public static void Shoot(string what)
        {
            int n; var wide = new Mon { Full = new RECT(0, 0, 1920, 1080), Work = new RECT(0, 0, 1920, 1080), Scale = 1, Name = "a" }; var tall = new Mon { Full = new RECT(-1080, 0, 0, 1920), Work = new RECT(-1080, 0, 0, 1920), Scale = 1, Name = "b" }; var m = new SwitchModel(); if (!int.TryParse(what, out n)) n = what == "tall" || what == "find" ? 14 : what == "none" || what == "gap" ? 6 : 80;
            m.Load(Demo(n)); m.Step(1, true); var v = new SwitchView(wide, m); v.Prepare(what == "tall" ? tall : wide); if (what == "find" || what == "none") { m.Find(what == "find" ? "no" : "zzz"); v.Lay(true); } if (what == "gap") { v.Lose(m.All[1]); for (int i = 0; i < 5; i++) v.Step(0.01); } v.Picture("switch" + what);
        }
        public static string Test()
        {
            var o = new StringBuilder(); Stopwatch c = Stopwatch.StartNew(); long keys = 0; string bad = null; int seed = 0; for (; seed < 3000 && bad == null; seed++) { var t = new SwitchTest(seed); bad = t.Run(700); keys += t.Count; }
            o.AppendLine(bad == null ? "keys: ok, " + keys + " events in " + seed + " runs, " + c.ElapsedMilliseconds + " ms, sessions " + SwitchTest.Sessions + ", commits " + SwitchTest.Commits + ", cancels " + SwitchTest.Cancels : "keys: FAILED seed " + (seed - 1) + ": " + bad); bad = SwitchTest.Grid(); o.AppendLine("grid: " + (bad ?? "ok")); bad = SwitchTest.Cases(); o.AppendLine("cases: " + (bad ?? "ok")); var w = new Mon { Full = new RECT(0, 0, 1920, 1080), Scale = 1 }; var m = new SwitchModel(); var v = new SwitchView(w, m); foreach (int n in new[] { 14, 14, 30, 30 }) { m.Load(Demo(n)); m.Step(1, true); c.Restart(); v.Prepare(w); var e = (FrameworkElement)v.Content; e.Measure(new Size(1700, 900)); e.Arrange(new Rect(0, 0, 1700, 900)); o.AppendLine("build " + n + " windows: " + c.Elapsed.TotalMilliseconds.ToString("0.0") + " ms"); v.Park(); }
            c.Restart(); var b = new SwitchBrain { Held = k => k == 0x12, Do = delegate { }, Mask = delegate { }, Gone = () => false }; for (uint i = 0; i < 1000000; i++) b.Key(9 + i % 2, 15, i % 4 < 2, i); o.AppendLine("decision per key: " + (c.Elapsed.TotalMilliseconds / 1000).ToString("0.000") + " microseconds"); return o.ToString();
        }
    }

    // A pretend keyboard, Windows and app around the brain, fed with long random input.
    class SwitchTest
    {
        public static int Sessions, Commits, Cancels; public int Count; readonly Random r; readonly SwitchBrain b; readonly HashSet<uint> phys = new HashSet<uint>(), sys = new HashSet<uint>(), app = new HashSet<uint>(), kept = new HashSet<uint>(); readonly List<uint> lone = new List<uint>();
        bool open, gone, hold, dirty, tabbed; uint time = 100000, last; string bad; readonly Queue<string> log = new Queue<string>();
        static readonly uint[] all = { 9, 9, 9, 0xA4, 0xA4, 0xA4, 0xA5, 0xA0, 0xA1, 0xA2, 0xA3, 0x5B, 0x1B, 0x0D, 0xC0, 0x41, 0x51, 0x31, 0x25, 8, 0xAF, 0x14 };
        public SwitchTest(int seed)
        {
            r = new Random(seed); b = new SwitchBrain { Held = Held, Mask = delegate { lone.Clear(); }, Gone = () => gone };
            b.Do = delegate(SwitchOp op, int a)
            {
                if (op == SwitchOp.Open || op == SwitchOp.OpenApp) { if (open && !gone) bad = "opened twice"; open = true; gone = false; Sessions++; return; }
                if (!open) { bad = op + " without a session"; return; } if (op == SwitchOp.Commit || op == SwitchOp.Cancel) { open = gone = false; if (op == SwitchOp.Commit) Commits++; else Cancels++; }
            };
        }
        bool Held(int k) { if (k == 0x12) return sys.Contains(0xA4) || sys.Contains(0xA5); if (k == 0x10) return sys.Contains(0xA0) || sys.Contains(0xA1); if (k == 0x11) return sys.Contains(0xA2) || sys.Contains(0xA3); return sys.Contains((uint)k); }
        static bool Mod(uint k) { return k >= 0xA0 && k <= 0xA5 || k == 0x5B; }
        void Send(uint k, bool down, uint scan)
        {
            Count++; bool was = b.Active; log.Enqueue(k.ToString("X") + (down ? "+" : "-")); if (log.Count > 24) log.Dequeue(); bool eat = b.Key(k, scan, down, time); if (eat && Mod(k)) bad = "kept a modifier: " + k.ToString("X");
            if (eat) { if (down) { if (!app.Contains(k)) kept.Add(k); if (b.Active && Held(0x12)) tabbed = true; } else if (!kept.Remove(k) && !dirty) bad = "kept a release whose press went through: " + k.ToString("X"); return; }
            if (down) { if (kept.Contains(k) && !dirty) bad = "leaked a key that was kept: " + k.ToString("X"); if (app.Add(k)) { if (!Mod(k)) lone.Clear(); else lone.Add(k); } sys.Add(k); }
            else { if (kept.Contains(k) && !dirty) bad = "leaked a release: " + k.ToString("X"); if ((k == 0xA4 || k == 0xA5) && tabbed && !dirty && lone.Contains(k)) bad = "the app sees a lone Alt"; app.Remove(k); sys.Remove(k); lone.Remove(k); if (!Held(0x12)) tabbed = false; }
        }
        void Down(uint k) { if (k == 0xA5 && !phys.Contains(k) && r.Next(2) == 0 && !phys.Contains(0xA2)) { phys.Add(0xA2); Send(0xA2, true, 0x21D); } phys.Add(k); last = k; Send(k, true, k == 0xC0 ? 0x29u : 30u); }
        void Up(uint k) { phys.Remove(k); if (last == k) last = 0; Send(k, false, k == 0xA2 && phys.Contains(0xA5) ? 0x21Du : k == 0xC0 ? 0x29u : 30u); }
        public string Run(int n)
        {
            for (int i = 0; i < n && bad == null; i++)
            {
                time += (uint)r.Next(1, 160); int a = r.Next(100);
                if (a < 40) { uint k = all[r.Next(all.Length)]; if (!phys.Contains(k)) Down(k); } else if (a < 72) { if (phys.Count > 0) Up(phys.ElementAt(r.Next(phys.Count))); } else if (a < 86) { if (last != 0) Send(last, true, last == 0xC0 ? 0x29u : 30u); }
                else if (a < 90) { if (open) gone = true; }                                   // the panel ended by itself: a click, a lost window
                else if (a < 92) { foreach (uint k in phys.ToList()) if (r.Next(2) == 0) { phys.Remove(k); sys.Remove(k); app.Remove(k); kept.Remove(k); if (last == k) last = 0; } dirty = true; }   // locked: these releases never reach the hook
                else if (a < 93) { b.Reset(); kept.Clear(); dirty = true; }                    // hooks off and on around a game
                else if (a < 96) { foreach (uint k in phys.ToList()) Up(k); Rest(); }
                hold = b.Active && !b.Staying; if (bad == null && hold && !Held(0x12) && !dirty) bad = "still open without Alt";
            }
            foreach (uint k in phys.ToList()) Up(k); Rest(); return bad == null ? null : bad + " after " + string.Join(" ", log);
        }
        void Rest()   // everything released: nothing may stick, and typing must work
        {
            if (bad != null) return; if (app.Count > 0 || sys.Count > 0) { bad = "stuck: " + string.Join(",", app.Select(k => k.ToString("X"))); return; } time += 1300; if (b.Staying) gone = true;
            app.Clear(); Send(0x42, true, 48); if (!app.Contains(0x42)) { bad = "typing was blocked"; return; } Send(0x42, false, 48); if (b.Active) bad = "still open at rest"; if (open) bad = "the panel was never told"; dirty = false; kept.Clear(); lone.Clear(); tabbed = false; last = 0;
            foreach (uint k in new uint[] { 9, 0x41, 0x51, 0x1B }) { Send(k, true, 30); if (!app.Contains(k)) { bad = "blocked after a session: " + k.ToString("X"); return; } Send(k, false, 30); }
        }
        public static string Grid()
        {
            var r = new Random(5);
            for (int n = 1; n <= 90; n++) foreach (Size s in new[] { new Size(1612, 730), new Size(976, 1350), new Size(1100, 480), new Size(600, 400) })
                {
                    var a = Enumerable.Range(0, n).Select(x => 0.4 + r.NextDouble() * 3).ToList(); Size z; int fit; double h = SwitchLayout.Choose(a, s.Width, s.Height, out z, out fit); if (z.Width > s.Width + 1 || z.Height > s.Height + 0.1 || fit < 1) return "size " + z + " for " + n + " in " + s; var q = SwitchLayout.Place(a.Take(fit).ToList(), h, z);
                    for (int i = 0; i < q.Length; i++) { if (q[i].X < -0.6 || q[i].Right > z.Width + 0.6 || q[i].Bottom > z.Height + 0.1) return "outside: " + n; for (int j = 0; j < i; j++) { Rect c = Rect.Intersect(q[i], q[j]); if (!c.IsEmpty && c.Width > 0.01 && c.Height > 0.01) return "overlap: " + n; } }
                    var m = new SwitchModel(); m.Load(a.Select((x, i) => new SwitchItem { Aspect = x, App = ((char)(97 + i % 26)).ToString(), Title = "t" + i, Front = i == 0 }).ToList()); m.SetCap(fit);
                    for (int i = 0; i < 60 && m.All.Count > 0; i++)
                    {
                        switch (r.Next(6)) { case 0: m.Step(1, true); break; case 1: m.Step(-1, false); break; case 2: m.Find(((char)(97 + r.Next(26))).ToString()); break; case 3: m.Find(null); break; case 4: if (m.Sel != null) m.Remove(m.Sel); break; case 5: var p = SwitchLayout.Place(m.Seen.Select(x => x.Aspect).ToList(), h, z); for (int j = 0; j < p.Length; j++) m.Seen[j].Box = p[j]; m.Row(r.Next(2) * 2 - 1); break; }
                        if (m.Sel != null && !m.Seen.Contains(m.Sel) || m.Seen.Count > fit) return "selection lost, " + n;
                    }
                }
            return null;
        }
        public static string Cases()
        {
            Func<string, string> run = s =>
            {
                var o = new StringBuilder(); var held = new HashSet<int>(); uint t = 5000; bool gone = false;
                var b = new SwitchBrain { Mask = delegate { o.Append('~'); }, Gone = () => gone }; b.Held = k => k == 0x12 ? held.Contains(0xA4) || held.Contains(0xA5) : k == 0x10 ? held.Contains(0xA0) : k == 0x11 ? held.Contains(0xA2) || held.Contains(0xA3) : held.Contains(k);
                b.Do = (op, a) => o.Append(op == SwitchOp.Step ? (a > 0 ? "+" : "-") : op == SwitchOp.Key ? "k" : op == SwitchOp.OpenApp ? "A" : op.ToString().Substring(0, 2));
                foreach (string x in s.Split(' ')) { t += 40; if (x == "gone") { gone = true; continue; } if (x == "lost") { held.Clear(); continue; } bool down = x[0] != '/'; string n = down ? x : x.Substring(1); int k = n == "alt" ? 0xA4 : n == "ralt" ? 0xA5 : n == "gr" ? 0xA2 : n == "tab" ? 9 : n == "shift" ? 0xA0 : n == "ctrl" ? 0xA3 : n == "win" ? 0x5B : n == "esc" ? 0x1B : n == "enter" ? 0x0D : n == "`" ? 0xC0 : n == "print" ? 0x2C : char.ToUpper(n[0]); bool e = b.Key((uint)k, n == "gr" ? 0x21Du : n == "`" ? 0x29u : 1u, down, t); if (!e) { if (down) held.Add(k); else held.Remove(k); o.Append(down ? 'v' : '^'); } else o.Append('.'); }
                return o.ToString();
            };
            string[] c = { "alt tab /tab /alt", "v~Op+..~Co^", "alt tab /alt /tab", "v~Op+.~Co^.", "alt shift tab /tab /shift /alt", "vv~Op-..~^~Co^", "alt tab /tab esc /esc /alt", "v~Op+..Ca..~^", "ctrl alt tab /tab /alt /ctrl tab /tab enter /enter a", "vv~Op+..~^~^+..Co..v", "win tab /tab /win", "vvv^^".Substring(1), "win alt tab /tab /alt", "vvv^^",
                "gr ralt tab /tab /gr /ralt", "vv~Op+..^~Co^", "gr ralt ` /` /gr /ralt", "vvv^^^", "alt ` /` ` /` /alt", "v~A+..+..~Co^", "alt tab /tab gone /alt a", "v~Op+..Ca~^v", "alt tab /tab lost a /a tab", "v~Op+..Cav^v", "a alt tab a /a /tab /alt", "vv~Op+..^.~Co^", "alt tab print /print /tab /alt", "v~Op+.v^.~Co^", "alt tab /tab win /win /alt", "v~Op+..Cav^~^", "alt /alt", "v^", "alt a /a /alt tab", "vv^^v" };
            for (int i = 0; i < c.Length; i += 2) { string g = run(c[i]); if (g != c[i + 1]) return "[" + c[i] + "] gave " + g + " instead of " + c[i + 1]; }
            for (int i = -1; i < 5; i++) if (SwitchModel.Next(i, 1, 5, true) != (i < 0 ? 0 : (i + 1) % 5) || SwitchModel.Next(i, -1, 5, true) != (i < 1 ? 4 : i - 1)) return "next"; return null;
        }
    }
}

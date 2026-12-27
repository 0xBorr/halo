using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Halo
{
    // Where the columns of the list are; shared by the heading and the rows.
    public struct FileCols
    {
        public double Name, NameW, Date, DateW, Type, TypeW, Size, SizeW;
        public static FileCols For(double w, bool found)   // found = search results show their folder instead of their type
        {
            var c = new FileCols(); double right = w - 22; if (w > 330) { c.SizeW = 74; right -= 74; c.Size = right; right -= 18; } if (w > 640 || found && w > 420) { c.TypeW = found ? Math.Max(130, w * 0.28) : 140; right -= c.TypeW; c.Type = right; right -= 14; } if (w > 470 && !(found && w < 640)) { c.DateW = 132; right -= 132; c.Date = right; right -= 14; }
            c.Name = 48; c.NameW = Math.Max(60, right - 48); return c;
        }
    }

    // The files themselves. Only what is in view exists as drawings, and those are reused, so 100,000 files cost the same as 30.
    public class FileSurface : FrameworkElement
    {
        class Row : ContainerVisual
        {
            public readonly DrawingVisual Back = new DrawingVisual(), Ink = new DrawingVisual(); public readonly SolidColorBrush Glow = new SolidColorBrush(Colors.Transparent), Edge = new SolidColorBrush(Colors.Transparent);
            public FileItem It; public int Index = -1; public FileImages.Want Want; public Color Goal; public double W; public Row() { Children.Add(Back); Children.Add(Ink); }
        }
        public const double RowH = 34, CellH = 122; const double Pad = 8;
        List<FileItem> items = new List<FileItem>(); bool grid, moving, found; double offset, target, barY, barH; readonly Dictionary<int, Row> rows = new Dictionary<int, Row>(); readonly Stack<Row> spare = new Stack<Row>();
        readonly VisualCollection kids; readonly ContainerVisual sheet = new ContainerVisual(); readonly DrawingVisual band = new DrawingVisual(), bar = new DrawingVisual(); TimeSpan last;
        int hover = -1, focus = -1, anchor = -1, drop = -1, pressAt = -1; bool ring, barHot, barDrag, banding, pressSel, dead; Point down, bandFrom; double barGrab; MouseButtonEventArgs click; string typed = ""; int typedAt; HashSet<FileItem> before;
        public bool Local = true; public HashSet<string> Cut; public FileItem Hide;   // Hide: its name is being edited
        public event Action<FileItem> Opened; public event Action<bool> Menu; public event Action SelectionChanged, DragOut; public event Action Scrolled;

        static readonly Typeface face = new Typeface(Ui.Font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal); static readonly Brush name = Ui.B(238, 255, 255, 255), dim = Ui.B(150, 255, 255, 255);
        static readonly Color None = Color.FromArgb(0, 200, 214, 255), Over = Color.FromArgb(20, 255, 255, 255), Picked = Color.FromArgb(54, 168, 196, 255), Both = Color.FromArgb(74, 168, 196, 255), DropC = Color.FromArgb(96, 168, 196, 255);
        static readonly Pen focusPen = Frozen(new Pen(Ui.B(120, 200, 216, 255), 1)); static readonly Brush barRest = Ui.B(58, 255, 255, 255), barOver = Ui.B(120, 255, 255, 255);
        static Pen Frozen(Pen p) { p.Freeze(); return p; }

        public FileSurface()
        {
            kids = new VisualCollection(this); kids.Add(sheet); kids.Add(band); kids.Add(bar); Focusable = true; FocusVisualStyle = null; ClipToBounds = true; AllowDrop = true; RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality); RenderOptions.SetBitmapScalingMode(sheet, BitmapScalingMode.HighQuality);
        }
        protected override int VisualChildrenCount { get { return kids.Count; } }
        protected override Visual GetVisualChild(int i) { return kids[i]; }
        protected override Size MeasureOverride(Size s) { return new Size(double.IsInfinity(s.Width) ? 400 : s.Width, double.IsInfinity(s.Height) ? 300 : s.Height); }
        protected override void OnRender(DrawingContext d) { d.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize)); }
        protected override void OnRenderSizeChanged(SizeChangedInfo i)
        {
            base.OnRenderSizeChanged(i); int top = grid && i.PreviousSize.Width > 0 ? (int)(offset / CellH) * PerRow(i.PreviousSize.Width) : -1; if (i.WidthChanged) Forget(); if (top > 0 && i.WidthChanged) offset = target = top / Per * CellH; Clamp(); Draw();
        }

        // ---- contents
        public List<FileItem> Items { get { return items; } }
        public bool Grid { get { return grid; } }
        public double Offset { get { return offset; } }
        public int Focused { get { return focus; } }
        public void Set(List<FileItem> l, bool asGrid, bool search, bool keepPlace)
        {
            FileItem f = focus >= 0 && focus < items.Count ? items[focus] : null, a = anchor >= 0 && anchor < items.Count ? items[anchor] : null; EndBand(); click = null; pressAt = -1; items = l; grid = asGrid; found = search; Forget(); hover = drop = -1;
            if (keepPlace) { focus = Find(f); anchor = Find(a); } else { focus = anchor = -1; offset = target = 0; ring = false; } Clamp(); Draw(); Hover(Mouse.GetPosition(this), IsMouseOver);
        }
        int Find(FileItem f) { if (f == null) return -1; int i = items.IndexOf(f); return i >= 0 ? i : items.FindIndex(x => x.Name == f.Name && x.Dir == f.Dir); }
        void Forget() { foreach (Row r in rows.Values) Drop1(r); rows.Clear(); }
        void Drop1(Row r) { if (r.Want != null) { r.Want.Dead = true; r.Want = null; } r.It = null; r.Index = -1; sheet.Children.Remove(r); if (spare.Count < 80) spare.Push(r); }
        public void Close() { dead = true; Halt(); Forget(); spare.Clear(); items = new List<FileItem>(); }
        public void Redraw() { Forget(); Draw(); }

        // ---- places
        int PerRow(double w) { return Math.Max(1, (int)((w - Pad - 14) / 112)); }
        int Per { get { return grid ? PerRow(ActualWidth) : 1; } }
        double CellW { get { return grid ? (ActualWidth - Pad - 14) / Per : ActualWidth - Pad - 14; } }
        double Step { get { return grid ? CellH : RowH; } }
        double Tall { get { return (items.Count + Per - 1) / Per * Step + 12; } }
        double Most { get { return Math.Max(0, Tall - ActualHeight); } }
        void Clamp() { target = Ui.Clamp(target, 0, Most); offset = Ui.Clamp(offset, 0, Most); }
        Rect Cell(int i) { int p = Per; double w = CellW; return new Rect(Pad + i % p * w, 4 + i / p * Step - offset, w, Step); }
        int At(Point p) { double x = p.X - Pad, y = p.Y - 4 + offset; if (x < 0 || y < 0 || x >= CellW * Per) return -1; int i = (int)(y / Step) * Per + (int)(x / CellW); return i < items.Count ? i : -1; }
        // The part of the cell that shows the icon and name: grabbing it drags the file, grabbing beside it starts a selection box.
        bool OnName(int i, Point p) { Rect c = Cell(i); if (grid) return p.X > c.X + 14 && p.X < c.Right - 14; return p.X < c.X + 48 + Text(items[i].Label, name, 13, FileCols.For(ActualWidth, found).NameW).Width + 14; }
        public Rect NameRect(int i) { Rect c = Cell(i); if (grid) return new Rect(c.X + 4, c.Y + 72, c.Width - 8, 26); return new Rect(43, c.Y + 4, Math.Min(FileCols.For(ActualWidth, found).NameW + 5, 460), 26); }
        public void Show(int i, bool smooth) { if (i < 0 || i >= items.Count) return; double y = i / Per * Step; double to = y < target ? y : y + Step + 8 > target + ActualHeight ? y + Step + 8 - ActualHeight : target; Scroll(to, smooth); }

        // ---- scrolling: glides towards its goal, and draws nothing once it is there
        public void Scroll(double to, bool smooth)
        {
            target = Ui.Clamp(to, 0, Most); if (!smooth || Config.Now.AnimationMs == 0 || App.Preview) { offset = target; Draw(); return; }
            if (!moving && Math.Abs(target - offset) > 0.3) { moving = true; last = TimeSpan.MinValue; CompositionTarget.Rendering += Frame; }
        }
        void Halt() { if (moving) { moving = false; CompositionTarget.Rendering -= Frame; } }
        void Frame(object s, EventArgs e)
        {
            TimeSpan t = ((RenderingEventArgs)e).RenderingTime; if (t == last) return; double dt = last == TimeSpan.MinValue ? 0.008 : Ui.Clamp((t - last).TotalSeconds, 0.001, 0.05); last = t;
            if (banding) { Point p = Mouse.GetPosition(this); double v = p.Y < 0 ? p.Y : p.Y > ActualHeight ? p.Y - ActualHeight : 0; if (v != 0) { target = offset = Ui.Clamp(offset + Ui.Clamp(v, -80, 80) * 14 * dt, 0, Most); Draw(); Band(p); return; } if (Math.Abs(target - offset) < 0.4) { Halt(); return; } }
            offset += (target - offset) * (1 - Math.Exp(-dt * 17)); bool end = Math.Abs(target - offset) < 0.4; if (end) { offset = target; Halt(); } Draw(); if (end) Hover(Mouse.GetPosition(this), IsMouseOver);
        }
        protected override void OnMouseWheel(MouseWheelEventArgs e) { base.OnMouseWheel(e); e.Handled = true; Scroll(target - e.Delta / 120.0 * (grid ? CellH : RowH * 3), true); }

        // ---- drawing
        void Draw()
        {
            if (dead || ActualHeight < 1 || ActualWidth < 40) return; int per = Per, first = Math.Max(0, (int)((offset - 4) / Step) * per), end = Math.Min(items.Count, ((int)((offset + ActualHeight) / Step) + 1) * per);
            List<int> gone = null; foreach (int k in rows.Keys) if (k < first || k >= end) (gone ?? (gone = new List<int>())).Add(k); if (gone != null) foreach (int k in gone) { Drop1(rows[k]); rows.Remove(k); }
            double top = Math.Round(offset) - offset;
            for (int i = first; i < end; i++)
            {
                Row r; if (!rows.TryGetValue(i, out r)) { r = spare.Count > 0 ? spare.Pop() : new Row(); r.It = items[i]; r.Index = i; rows[i] = r; sheet.Children.Add(r); Back(r); Tint(r, false); Ink(r, null); }
                Rect c = Cell(i); var v = new Vector(Math.Round(c.X), Math.Round(c.Y - top)); if (r.Offset != v) r.Offset = v;
            }
            Bar(); if (Scrolled != null) Scrolled();
        }
        void Back(Row r)
        {
            double w = CellW, h = Step; using (var d = r.Back.RenderOpen()) { var b = grid ? new Rect(3, 2, w - 6, h - 4) : new Rect(0, 1, w, h - 2); d.DrawRoundedRectangle(r.Glow, null, b, 7, 7); if (r.Index == focus && ring && IsKeyboardFocused) d.DrawRoundedRectangle(null, focusPen, new Rect(b.X + 0.5, b.Y + 0.5, b.Width - 1, b.Height - 1), 6.5, 6.5); }
        }
        // Hover and selection only change one colour; the text is not drawn again.
        void Tint(Row r, bool smooth)
        {
            Color c = r.Index == drop ? DropC : r.It.Sel ? r.Index == hover ? Both : Picked : r.Index == hover ? Over : None; if (smooth && c == r.Goal) return; r.Goal = c;
            if (smooth && Config.Now.AnimationMs > 0) r.Glow.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(c, Ui.Ms(c == None ? 170 : 90))); else { r.Glow.BeginAnimation(SolidColorBrush.ColorProperty, null); r.Glow.Color = c; }
        }
        void Tint(int i) { Row r; if (i >= 0 && rows.TryGetValue(i, out r)) Tint(r, true); }
        public void Tints() { foreach (Row r in rows.Values) Tint(r, true); }
        void Ring() { foreach (Row r in rows.Values) Back(r); }
        static FormattedText Text(string s, Brush b, double size, double w) { return new FormattedText(s.Length > 300 ? s.Substring(0, 300) : s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, size, b, null, TextFormattingMode.Display) { MaxTextWidth = Math.Max(8, w), MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis }; }
        void Ink(Row r, ImageSource pic)
        {
            FileItem f = r.It; double w = CellW;
            if (pic == null)
            {
                Row row = r; FileImages.Want want; pic = FileImages.Get(f, grid ? 128 : 48, grid, Local, delegate(ImageSource s) { if (row.It == f) { row.Want = null; Ink(row, s); } }, out want);
                if (r.Want != null) r.Want.Dead = true; r.Want = want; if (pic == null) pic = FileArt.Page;
            }
            r.Ink.Opacity = Cut != null && Cut.Contains(f.Path) ? 0.42 : f.Hidden ? 0.6 : 1;
            using (var d = r.Ink.RenderOpen())
            {
                if (grid)
                {
                    double pw = pic.Width, ph = pic.Height, box = 58, k = Math.Min(box / pw, box / ph); if (!(pic is DrawingImage) && pw <= 50 && ph <= 50) k = Math.Min(k, 1); var at = new Rect(Math.Round((w - pw * k) / 2), Math.Round(9 + box - ph * k), Math.Round(pw * k), Math.Round(ph * k)); d.DrawImage(pic, at);
                    if (f != Hide) { var t = Text(f.Label, name, 12, w - 16); t.MaxLineCount = 2; t.TextAlignment = TextAlignment.Center; d.DrawText(t, new Point(8, 75)); }
                    if (f.Ext == ".lnk" || FileList.Link(f)) Arrow(d, at.X - 2, at.Bottom - 13); else if (f.Cloud) Cloud(d, at.Right - 8, at.Bottom - 10); return;
                }
                d.DrawImage(pic, new Rect(12, 7, 20, 20)); if (f.Ext == ".lnk" || FileList.Link(f)) Arrow(d, 8, 16); FileCols c = FileCols.For(ActualWidth, found);
                if (f != Hide) { var t = Text(f.Label, name, 13, c.NameW); d.DrawText(t, new Point(c.Name - Pad, 8)); if (f.Cloud && t.Width + 26 < c.NameW) Cloud(d, c.Name - Pad + t.Width + 9, 13); }
                if (c.DateW > 0) d.DrawText(Text(Fp.When(f.Time), dim, 12, c.DateW), new Point(c.Date - Pad, 9)); if (c.TypeW > 0) d.DrawText(Text(found ? Fp.Name(f.Dir) : FileImages.TypeName(f), dim, 12, c.TypeW), new Point(c.Type - Pad, 9));
                if (c.SizeW > 0 && !f.Folder) { var t = Text(Fp.Size(f.Size), dim, 12, c.SizeW); t.TextAlignment = TextAlignment.Right; d.DrawText(t, new Point(c.Size - Pad, 9)); }
            }
        }
        static readonly Geometry arrow = G("M3.2,8.8 L8.6,3.4 M4.4,3.2 h4.4 v4.4"), cloud = G("M2.5,8 a2.3,2.3 0 0 1 0.3,-4.6 a3.2,3.2 0 0 1 6.1,0.8 a2,2 0 0 1 0.1,3.8 z"); static Geometry G(string s) { var g = Geometry.Parse(s); g.Freeze(); return g; }
        static readonly Pen arrowPen = Frozen(new Pen(Ui.B(255, 40, 46, 66), 1.5)), cloudPen = Frozen(new Pen(Ui.B(190, 168, 196, 255), 1.1)); static readonly Brush plate = Ui.B(240, 236, 241, 255);
        static void Arrow(DrawingContext d, double x, double y) { d.PushTransform(new TranslateTransform(x, y)); d.DrawRoundedRectangle(plate, null, new Rect(0, 0, 12, 12), 3.5, 3.5); d.DrawGeometry(null, arrowPen, arrow); d.Pop(); }
        static void Cloud(DrawingContext d, double x, double y) { d.PushTransform(new TranslateTransform(x, y)); d.DrawGeometry(null, cloudPen, cloud); d.Pop(); }
        void Bar()
        {
            double h = ActualHeight, all = Tall; using (var d = bar.RenderOpen())
            { if (all <= h + 1) { barH = 0; return; } barH = Math.Max(38, h * h / all); barY = 3 + (h - 6 - barH) * (Most <= 0 ? 0 : offset / Most); double w = barHot || barDrag ? 7 : 4; d.DrawRoundedRectangle(barHot || barDrag ? barOver : barRest, null, new Rect(ActualWidth - 3 - w, barY, w, barH), w / 2, w / 2); }
        }

        // ---- selection
        public List<FileItem> Selected { get { return items.FindAll(i => i.Sel); } }
        void Changed() { Tints(); if (SelectionChanged != null) SelectionChanged(); }
        public void Clear() { foreach (FileItem i in items) i.Sel = false; Changed(); }
        public void All() { foreach (FileItem i in items) i.Sel = true; Changed(); }
        public void Invert() { foreach (FileItem i in items) i.Sel = !i.Sel; Changed(); }
        public void Only(int i) { foreach (FileItem x in items) x.Sel = false; if (i >= 0 && i < items.Count) items[i].Sel = true; focus = anchor = i; Ring(); Changed(); }
        public void Pick(ICollection<string> names, bool show) { var s = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase); int at = -1; for (int i = 0; i < items.Count; i++) { items[i].Sel = s.Contains(items[i].Path); if (items[i].Sel && at < 0) at = i; } if (at >= 0) { focus = anchor = at; if (show) Show(at, false); } Ring(); Changed(); }
        void Range(int a, int b, bool add) { if (!add) foreach (FileItem x in items) x.Sel = false; if (a < 0) a = b; for (int i = Math.Min(a, b); i <= Math.Max(a, b); i++) items[i].Sel = true; }
        void Move(int to, bool shift, bool ctrl) { if (items.Count == 0) return; to = Math.Max(0, Math.Min(items.Count - 1, to)); ring = true; if (shift) { if (anchor < 0) anchor = focus < 0 ? 0 : focus; Range(anchor, to, ctrl); focus = to; } else if (ctrl) focus = to; else { foreach (FileItem x in items) x.Sel = false; items[to].Sel = true; focus = anchor = to; } Show(to, true); Ring(); Changed(); }

        protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e) { base.OnGotKeyboardFocus(e); Ring(); }
        protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e) { base.OnLostKeyboardFocus(e); Ring(); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e); if (Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)) return; bool s = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift), c = Keyboard.Modifiers.HasFlag(ModifierKeys.Control); int p = Per, page = Math.Max(1, (int)(ActualHeight / Step) - 1) * p, f = focus; e.Handled = true;
            if (e.Key == Key.Down) Move(f < 0 ? 0 : f + p < items.Count ? f + p : f / p < (items.Count - 1) / p ? items.Count - 1 : f, s, c); else if (e.Key == Key.Up) Move(f < 0 ? 0 : f - p >= 0 ? f - p : f, s, c); else if (e.Key == Key.Right && grid) Move(f + 1, s, c); else if (e.Key == Key.Left && grid) Move(f - 1, s, c);
            else if (e.Key == Key.Home) Move(0, s, c); else if (e.Key == Key.End) Move(items.Count - 1, s, c); else if (e.Key == Key.PageDown) Move(Math.Max(0, f) + page, s, c); else if (e.Key == Key.PageUp) Move(Math.Max(0, f) - page, s, c);
            else if (e.Key == Key.Space && (c || typed == "" || Environment.TickCount - typedAt > 1000)) { if (f >= 0 && f < items.Count) { items[f].Sel = c ? !items[f].Sel : true; anchor = f; ring = true; Ring(); Changed(); } } else e.Handled = false;
        }
        // Type the beginning of a name to jump to it; the same letter again goes to the next one.
        protected override void OnTextInput(TextCompositionEventArgs e)
        {
            base.OnTextInput(e); string t = e.Text; if (t == "" || t[0] < 32 || items.Count == 0) return; if (Environment.TickCount - typedAt > 1000) typed = ""; typedAt = Environment.TickCount; if (t == " " && typed == "") return; e.Handled = true;
            bool same = typed != "" && typed.All(x => char.ToLowerInvariant(x) == char.ToLowerInvariant(t[0])); typed += t; string look = same ? t : typed; int from = Math.Max(0, focus) + (look.Length == 1 && focus >= 0 && items[focus].Name.StartsWith(look, StringComparison.CurrentCultureIgnoreCase) ? 1 : 0);
            for (int k = 0; k < items.Count; k++) { int i = (from + k) % items.Count; if (items[i].Name.StartsWith(look, StringComparison.CurrentCultureIgnoreCase)) { Move(i, false, false); return; } }
        }

        // ---- mouse
        void Hover(Point p, bool inside) { int h = inside && !barDrag && !banding && p.X < ActualWidth - 14 ? At(p) : -1; if (h == hover) return; int o = hover; hover = h; Tint(o); Tint(h); }
        protected override void OnMouseLeave(MouseEventArgs e) { base.OnMouseLeave(e); Hover(new Point(), false); if (barHot && !barDrag) { barHot = false; Bar(); } }
        protected override void OnMouseDown(MouseButtonEventArgs e)
        {
            base.OnMouseDown(e); if (e.ChangedButton != MouseButton.Left && e.ChangedButton != MouseButton.Right) return; Focus(); e.Handled = true; Point p = e.GetPosition(this); bool right = e.ChangedButton == MouseButton.Right; if (ring) { ring = false; Ring(); }
            if (!right && barH > 0 && p.X > ActualWidth - 14) { barDrag = true; barGrab = p.Y >= barY && p.Y <= barY + barH ? p.Y - barY : barH / 2; CaptureMouse(); BarTo(p.Y); return; }
            int i = At(p); if (i >= 0 && grid && !new Rect(3, 2, CellW - 6, Step - 4).Contains(p.X - Cell(i).X, p.Y - Cell(i).Y)) i = -1; bool s = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift), c = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
            if (right) { if (i >= 0 && !items[i].Sel) Only(i); else if (i < 0) Clear(); if (i >= 0) focus = i; return; }
            if (e.ClickCount == 2 && i >= 0 && !s && !c) { pressAt = -1; Halt(); ReleaseMouseCapture(); if (Opened != null) Opened(items[i]); return; }
            down = p; pressAt = i; pressSel = i >= 0 && items[i].Sel; bandFrom = new Point(p.X, p.Y + offset); before = null; bool name = i >= 0 && (pressSel || OnName(i, p)); if (!name) before = c ? new HashSet<FileItem>(items.Where(x => x.Sel)) : new HashSet<FileItem>();
            if (i < 0) { if (!s && !c) { focus = anchor = -1; Clear(); } } else if (s) { Range(anchor, i, c); focus = i; Changed(); } else if (c) { if (!pressSel) { items[i].Sel = true; Changed(); } focus = anchor = i; } else if (!pressSel) Only(i); else focus = i;
            click = e; CaptureMouse();
        }
        void BarTo(double y) { double free = ActualHeight - 6 - barH; if (free <= 0) return; Halt(); offset = target = Ui.Clamp((y - barGrab - 3) / free, 0, 1) * Most; Draw(); }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e); Point p = e.GetPosition(this); if (barDrag) { BarTo(p.Y); return; }
            bool hot = barH > 0 && p.X > ActualWidth - 14 && IsMouseOver && !banding; if (hot != barHot) { barHot = hot; Bar(); } if (banding) { Band(p); if ((p.Y < 0 || p.Y > ActualHeight) && !moving) { moving = true; last = TimeSpan.MinValue; CompositionTarget.Rendering += Frame; } return; }
            if (click != null && e.LeftButton == MouseButtonState.Pressed && (Math.Abs(p.X - down.X) >= SystemParameters.MinimumHorizontalDragDistance || Math.Abs(p.Y - down.Y) >= SystemParameters.MinimumVerticalDragDistance))
            {
                click = null; if (before != null) { banding = true; Hover(p, false); Band(p); return; } int at = pressAt; pressAt = -1; if (at >= 0 && at < items.Count && items[at].Sel && DragOut != null) { ReleaseMouseCapture(); DragOut(); } return;
            }
            Hover(p, IsMouseOver);
        }
        void Band(Point p)
        {
            double x1 = Math.Min(bandFrom.X, p.X), x2 = Math.Max(bandFrom.X, p.X), y1 = Math.Min(bandFrom.Y, p.Y + offset), y2 = Math.Max(bandFrom.Y, p.Y + offset); int per = Per; double w = CellW, h = Step; bool any = false; var box = new Rect(x1, y1, x2 - x1, y2 - y1);
            int r1 = (int)Math.Floor((y1 - 4) / h), r2 = (int)Math.Floor((y2 - 4) / h);
            for (int i = 0; i < items.Count; i++) { int r = i / per, c = i % per; bool inside = r >= r1 && r <= r2 && (!grid || Pad + (c + 1) * w - 14 > x1 && Pad + c * w + 14 < x2 && 4 + r * h + 8 < y2 && 4 + (r + 1) * h - 8 > y1), sel = inside != (before.Contains(items[i])); if (items[i].Sel != sel) { items[i].Sel = sel; any = true; } }
            using (var d = band.RenderOpen()) d.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(0x33, Ui.Accent.R, Ui.Accent.G, Ui.Accent.B)), new Pen(new SolidColorBrush(Ui.Accent), 1.5), new Rect(Math.Round(x1) + 0.5, Math.Round(y1 - offset) + 0.5, Math.Max(1, Math.Round(x2 - x1)), Math.Max(1, Math.Round(y2 - y1))), 8, 8); if (any) Changed();
        }
        void EndBand() { if (!banding) return; banding = false; using (band.RenderOpen()) { } before = null; }
        protected override void OnMouseUp(MouseButtonEventArgs e)
        {
            base.OnMouseUp(e); Point p = e.GetPosition(this);
            if (e.ChangedButton == MouseButton.Right) { e.Handled = true; if (Menu != null) Menu(At(p) >= 0 && Selected.Count > 0); return; } if (e.ChangedButton != MouseButton.Left) return; e.Handled = true;
            bool simple = click != null && pressAt >= 0 && pressAt < items.Count && pressSel && Keyboard.Modifiers != ModifierKeys.Shift; int i = pressAt; click = null; pressAt = -1; EndBand(); barDrag = false; ReleaseMouseCapture(); Bar();
            if (simple) { if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) { items[i].Sel = false; anchor = i; Changed(); } else Only(i); } Hover(p, IsMouseOver);
        }
        protected override void OnLostMouseCapture(MouseEventArgs e) { base.OnLostMouseCapture(e); EndBand(); barDrag = false; click = null; }

        // ---- something is dragged over: the folder under the pointer lights up
        public FileItem DropOn(Point p, bool on) { int i = on ? At(p) : -1; if (i >= 0 && !items[i].Folder) i = -1; if (i != drop) { int o = drop; drop = i; Tint(o); Tint(i); } if (on && p.Y < 26) Scroll(target - 10, true); else if (on && p.Y > ActualHeight - 26) Scroll(target + 10, true); return i < 0 ? null : items[i]; }
        public FileItem ItemAt(Point p) { int i = At(p); return i < 0 ? null : items[i]; }
        public Point MenuPoint() { if (focus < 0 || focus >= items.Count || !items[focus].Sel) return new Point(60, 40); Rect r = Cell(focus); return new Point(r.X + 48, Ui.Clamp(r.Bottom, 0, ActualHeight)); }
        public int Shown { get { return rows.Count; } }
    }

    // The heading of the list: click to sort, click again to turn it round.
    public class FileHead : FrameworkElement
    {
        public string Key = "name"; public bool Desc, Found; public event Action<string> Pick; int over = -1; static readonly Typeface face = new Typeface(Ui.Font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), icon = new Typeface(Ui.Icons, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal); static readonly Brush lit = Ui.B(16, 255, 255, 255), dim = Ui.B(140, 255, 255, 255);
        static readonly string[] keys = { "name", "date", "type", "size" };
        public FileHead() { Height = 28; }
        double[] Xs() { FileCols c = FileCols.For(ActualWidth, Found); return new[] { c.Name, c.NameW, c.Date, c.DateW, c.Type, c.TypeW, c.Size, c.SizeW }; }
        protected override void OnRender(DrawingContext d)
        {
            d.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize)); var x = Xs(); string[] t = { "Name", "Modified", Found ? "Folder" : "Type", "Size" };
            for (int i = 0; i < 4; i++)
            {
                double w = x[i * 2 + 1]; if (w <= 0) continue; if (i == over) d.DrawRoundedRectangle(lit, null, new Rect(x[i * 2] - 8, 2, w + 16, 24), 6, 6); bool on = keys[i] == Key; var f = new FormattedText(t[i], CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, 11.5, on ? Ui.White : dim, null, TextFormattingMode.Display);
                double at = i == 3 ? x[6] + w - f.Width : x[i * 2]; d.DrawText(f, new Point(at, 6)); if (on) d.DrawText(new FormattedText(Desc ? "\uE70D" : "\uE70E", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, icon, 8, dim, null, TextFormattingMode.Display), new Point(i == 3 ? at - 13 : at + f.Width + 6, 10));
            }
        }
        int At(Point p) { var x = Xs(); for (int i = 0; i < 4; i++) if (x[i * 2 + 1] > 0 && p.X >= x[i * 2] - 8 && p.X <= x[i * 2] + x[i * 2 + 1] + 8) return i; return -1; }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); int o = At(e.GetPosition(this)); if (o != over) { over = o; InvalidateVisual(); } }
        protected override void OnMouseLeave(MouseEventArgs e) { base.OnMouseLeave(e); if (over >= 0) { over = -1; InvalidateVisual(); } }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { base.OnMouseLeftButtonUp(e); int i = At(e.GetPosition(this)); if (i >= 0 && Pick != null) Pick(keys[i]); }
    }
}

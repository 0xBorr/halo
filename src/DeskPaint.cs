using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq; using System.Windows; using System.Windows.Controls; using System.Windows.Ink; using System.Windows.Input; using System.Windows.Media; using System.Windows.Media.Imaging; using System.Windows.Threading;
namespace Halo
{
    class PaintDot : Border { }
    // Everything on the paper is a stroke, so undo, moving, resizing and saving work the same for all of it.
    class ShapeStroke : Stroke   // its points are the outline
    {
        public bool Filled, Open; public ShapeStroke(StylusPointCollection p, DrawingAttributes a) : base(p, a) { }
        protected override void DrawCore(DrawingContext c, DrawingAttributes a)
        {
            var g = new StreamGeometry(); using (var o = g.Open()) { o.BeginFigure(StylusPoints[0].ToPoint(), Filled && !Open, !Open); o.PolyLineTo(StylusPoints.Skip(1).Select(p => p.ToPoint()).ToList(), true, true); } var b = new SolidColorBrush(a.Color); c.DrawGeometry(Filled && !Open ? b : null, new Pen(b, a.Width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }, g);
        }
    }
    class BoxStroke : Stroke   // a picture or a text inside its rectangle
    {
        public BitmapSource Pic; public string Text; public double Font;
        public BoxStroke(Rect r, Color c) : base(Corners(r), new DrawingAttributes { Color = c, Width = 1, Height = 1 }) { }
        static StylusPointCollection Corners(Rect r) { return new StylusPointCollection(new[] { r.TopLeft, r.TopRight, r.BottomRight, r.BottomLeft, r.TopLeft }); }
        internal Rect Place { get { var x = StylusPoints.Select(p => p.X).ToList(); var y = StylusPoints.Select(p => p.Y).ToList(); return new Rect(new Point(x.Min(), y.Min()), new Point(x.Max(), y.Max())); } }
        internal static FormattedText Form(string s, double size, Color c) { return new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), size, new SolidColorBrush(c)); }
        protected override void DrawCore(DrawingContext c, DrawingAttributes a)
        {
            Rect r = Place; if (Pic != null) { c.DrawImage(Pic, r); return; } var t = Form(Text, Font, a.Color); c.PushTransform(new MatrixTransform(r.Width / Math.Max(1, t.WidthIncludingTrailingWhitespace), 0, 0, r.Height / Math.Max(1, t.Height), r.X, r.Y)); c.DrawText(t, new Point()); c.Pop();
        }
    }
    class RainbowStroke : Stroke
    {
        public RainbowStroke(StylusPointCollection p, DrawingAttributes a) : base(p, a) { }
        protected override void DrawCore(DrawingContext c, DrawingAttributes a) { double run = 0; for (int i = 1; i < StylusPoints.Count; i++) { Point p = StylusPoints[i - 1].ToPoint(), q = StylusPoints[i].ToPoint(); run += (q - p).Length; c.DrawLine(new Pen(new SolidColorBrush(PaintApp.Hue(run * 0.8 % 360, 0.6)), a.Width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, p, q); } }
    }

    class PaintApp : DeskApp
    {
        readonly InkCanvas ink = new InkCanvas { Background = Brushes.White, UseCustomCursor = true, Cursor = Cursors.Cross, ClipToBounds = true }; readonly Stack<StrokeCollection> past = new Stack<StrokeCollection>(), future = new Stack<StrokeCollection>(); StrokeCollection now; Color colour = Color.FromRgb(30, 32, 40); double size = 4; string tool = "pen"; bool filled, mirror, wiped, unsaved;
        readonly List<PaintDot> dots = new List<PaintDot>(); readonly Dictionary<string, SetTap> rail = new Dictionary<string, SetTap>(); readonly TextBlock says = Ui.T("", 12, Ui.Dim, false); Stroke half; Point from; bool pulling; TextBox typing;
        public int Count { get { return ink.Strokes.Count; } }
        public PaintApp()
        {
            Name = "Paint"; Size = new Size(1080, 720); Least = new Size(940, 600);
            var side = new StackPanel { Width = 40, Margin = new Thickness(12, 0, 10, 0) };
            Rail(side, "select", "\uE8B0", "Select, move and resize"); Rail(side, "pen", "\uE70F", "Pen"); Rail(side, "marker", "\uE7E6", "Highlighter"); Rail(side, "rainbow", "\uE790", "Rainbow pen"); Rail(side, "eraser", "\uE75C", "Eraser"); side.Children.Add(Line());
            foreach (var k in new[] { "line", "arrow", "box", "oval", "triangle", "star", "heart" }) Rail(side, k, null, k == "box" ? "Rectangle (Shift: square)" : k == "oval" ? "Oval (Shift: circle)" : char.ToUpper(k[0]) + k.Substring(1)); side.Children.Add(Line()); Rail(side, "text", "\uE8D2", "Text"); Rail(side, "fill", "\uE771", "Fill an area"); Rail(side, "pick", "\uEF3C", "Pick a colour from the drawing");
            var bottom = new DockPanel { Height = 40, Margin = new Thickness(62, 0, 14, 0), LastChildFill = false }; bottom.Children.Add(Switch("Filled shapes", () => filled = !filled)); bottom.Children.Add(Switch("Mirror", () => { mirror = !mirror; Say(mirror ? "Everything you draw appears on both sides" : ""); })); says.VerticalAlignment = VerticalAlignment.Center; says.Margin = new Thickness(12, 0, 0, 0); bottom.Children.Add(says);
            var all = new DockPanel(); DockPanel.SetDock(bottom, System.Windows.Controls.Dock.Bottom); DockPanel.SetDock(side, System.Windows.Controls.Dock.Left); all.Children.Add(bottom); all.Children.Add(side); all.Children.Add(new Border { Margin = new Thickness(0, 0, 14, 0), CornerRadius = new CornerRadius(10), Child = ink }); Body = all;
            ink.StrokeCollected += delegate(object s, InkCanvasStrokeCollectedEventArgs e) { if (tool == "rainbow" && e.Stroke.StylusPoints.Count > 1) { ink.Strokes.Remove(e.Stroke); Add(new RainbowStroke(e.Stroke.StylusPoints, e.Stroke.DrawingAttributes)); } else Twin(e.Stroke); Mark(); };
            ink.StrokeErasing += delegate(object s, InkCanvasStrokeErasingEventArgs e) { if (e.Stroke.GetType() == typeof(Stroke)) return; e.Cancel = true; Stroke x = e.Stroke; ink.Dispatcher.BeginInvoke(new Action(delegate { if (ink.Strokes.Contains(x)) { ink.Strokes.Remove(x); wiped = true; Wipe(); } }), DispatcherPriority.Background); }; ink.StrokeErased += delegate { wiped = true; };
            ink.PreviewMouseLeftButtonUp += delegate { Up(); ink.Dispatcher.BeginInvoke(new Action(Wipe), DispatcherPriority.Background); }; ink.PreviewMouseLeftButtonDown += Down; ink.PreviewMouseMove += delegate(object s, MouseEventArgs e) { if (pulling) Pull(e.GetPosition(ink), Keyboard.Modifiers == ModifierKeys.Shift); };
            ink.SelectionMoved += delegate { Mark(); }; ink.SelectionResized += delegate { Mark(); }; ink.SelectionChanging += delegate(object s, InkCanvasSelectionChangingEventArgs e) { if (e.GetSelectedElements().Count > 0) e.SetSelectedElements(new UIElement[0]); }; now = ink.Strokes.Clone(); Use("pen");
        }
        void Wipe() { if (wiped && Mouse.LeftButton != MouseButtonState.Pressed) { wiped = false; Mark(); } }
        static Border Line() { return new Border { Height = 1, Background = Ui.Line, Margin = new Thickness(8, 5, 8, 5) }; }
        void Rail(Panel p, string k, string glyph, string tip)
        {
            var b = glyph != null ? SetTap.Glyph(glyph, tip, () => Use(k), 15) : new SetTap(new System.Windows.Shapes.Path { Data = Outline(k, new Rect(0, 0, 15, 14)), Stroke = Ui.White, StrokeThickness = 1.3, StrokeLineJoin = PenLineJoin.Round, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }, () => Use(k), 1, 32) { ToolTip = SetPaint.Tip(tip) }; b.Width = 38; b.Height = 32; b.Margin = new Thickness(0, 0, 0, 2); System.Windows.Automation.AutomationProperties.SetName(b, tip); rail[k] = b; p.Children.Add(b);
        }
        static SetTap Switch(string text, Action go) { bool on = false; var t = Ui.T(text, 12.5, Ui.Dim, false); var dot = new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), BorderBrush = Ui.Dim, BorderThickness = new Thickness(1.2), Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center }; SetTap b = null; b = new SetTap(Ui.Row(dot, t), delegate { on = !on; dot.Background = on ? Ui.White : null; t.Foreground = on ? Ui.White : Ui.Dim; go(); }, 1, 28) { Padding = new Thickness(10, 5, 11, 6), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) }; return b; }
        void Say(string s) { says.Text = s; }

        // ---- tools
        public void Use(string t)
        {
            Commit(); tool = t; foreach (var k in rail) k.Value.Opacity = k.Key == t ? 1 : 0.55; foreach (var k in rail) k.Value.BorderBrush = k.Key == t ? Ui.B(120, 255, 255, 255) : Brushes.Transparent; Say(t == "fill" ? "Click inside an area" : t == "text" ? "Click where the text should start" : t == "select" ? "Click or circle something, then drag it. Delete removes it" : "");
            if (t == "eraser") { ink.EditingMode = InkCanvasEditingMode.None; ink.EraserShape = new EllipseStylusShape(size * 4 + 6, size * 4 + 6); ink.EditingMode = InkCanvasEditingMode.EraseByPoint; } else if (t == "select") ink.EditingMode = InkCanvasEditingMode.Select; else if (t == "pen" || t == "marker" || t == "rainbow") ink.EditingMode = InkCanvasEditingMode.Ink; else ink.EditingMode = InkCanvasEditingMode.None;
            ink.UseCustomCursor = t != "select" && t != "eraser"; ink.DefaultDrawingAttributes = Look(); foreach (PaintDot d in dots) d.BorderBrush = (Color)d.Tag == colour ? Ui.White : Brushes.Transparent;
        }
        DrawingAttributes Look() { bool m = tool == "marker"; return new DrawingAttributes { Color = m ? Color.FromArgb(110, colour.R, colour.G, colour.B) : colour, Width = m ? size * 2 + 10 : size, Height = m ? size * 2 + 10 : size, FitToCurve = true }; }
        void Tint(Color c)
        {
            colour = c; var l = ink.GetSelectedStrokes(); if (tool == "select" && l.Count > 0) { foreach (Stroke s in l) s.DrawingAttributes.Color = c; Mark(); } if (typing != null) typing.Foreground = new SolidColorBrush(c); if (tool == "eraser" || tool == "pick") Use("pen"); else { ink.DefaultDrawingAttributes = Look(); foreach (PaintDot d in dots) d.BorderBrush = (Color)d.Tag == colour ? Ui.White : Brushes.Transparent; }
        }
        void Add(Stroke s) { ink.Strokes.Add(s); Twin(s); }
        void Twin(Stroke s) { if (!mirror) return; double w = ink.ActualWidth < 1 ? 900 : ink.ActualWidth; Stroke o = s.Clone(); var b = o as BoxStroke; if (b != null) { double d = w - b.Place.Left - b.Place.Right; o.Transform(new Matrix(1, 0, 0, 1, d, 0), false); } else o.Transform(new Matrix(-1, 0, 0, 1, w, 0), false); ink.Strokes.Add(o); }
        void Down(object s, MouseButtonEventArgs e)
        {
            Point p = e.GetPosition(ink); if (typing != null) { if (typing.IsMouseOver) return; Commit(); e.Handled = true; return; }
            if (tool == "text") { e.Handled = true; Write(p); } else if (tool == "fill") { e.Handled = true; Pour(p, colour); } else if (tool == "pick") { e.Handled = true; Tint(At(Picture(), p)); } else if (ink.EditingMode == InkCanvasEditingMode.None) { e.Handled = true; from = p; pulling = ink.CaptureMouse(); }
        }
        internal void Pull(Point p, bool even)
        {
            if (half != null) ink.Strokes.Remove(half); half = null; Vector v = p - from; if (even && tool != "line" && tool != "arrow") { double m = Math.Max(Math.Abs(v.X), Math.Abs(v.Y)); v = new Vector(v.X < 0 ? -m : m, v.Y < 0 ? -m : m); } else if (even) { double a = Math.Round(Math.Atan2(v.Y, v.X) / (Math.PI / 4)) * Math.PI / 4; v = new Vector(Math.Cos(a) * v.Length, Math.Sin(a) * v.Length); } if (v.Length < 4) return; half = Shape(tool, from, from + v); ink.Strokes.Add(half);
        }
        void Up() { if (!pulling) return; pulling = false; ink.ReleaseMouseCapture(); if (half == null) return; Stroke h = half; half = null; Twin(h); Mark(); }
        internal ShapeStroke Shape(string k, Point a, Point b) { var pts = Points(k, a, b); return new ShapeStroke(new StylusPointCollection(pts), new DrawingAttributes { Color = colour, Width = size, Height = size }) { Filled = filled, Open = k == "line" || k == "arrow" }; }
        internal static List<Point> Points(string k, Point a, Point b)
        {
            var r = new Rect(a, b); double cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2, w = r.Width / 2, h = r.Height / 2; Func<int, Func<double, Point>, List<Point>> round = (n, f) => Enumerable.Range(0, n + 1).Select(i => f(i * 2 * Math.PI / n)).ToList();
            if (k == "line") return new List<Point> { a, b }; if (k == "arrow") { Vector v = b - a; double l = v.Length; if (l > 0) v.Normalize(); double head = Math.Min(l * 0.45, 26); Vector n = new Vector(-v.Y, v.X) * head * 0.55; Point c = b - v * head; return new List<Point> { a, b, c + n, b, c - n }; }
            if (k == "oval") return round(72, t => new Point(cx + w * Math.Cos(t), cy + h * Math.Sin(t))); if (k == "triangle") return new List<Point> { new Point(cx, r.Top), r.BottomRight, r.BottomLeft, new Point(cx, r.Top) };
            if (k == "star") return Enumerable.Range(0, 11).Select(i => { double q = i % 2 == 0 ? 1 : 0.42, t = i * Math.PI / 5 - Math.PI / 2; return new Point(cx + w * q * Math.Cos(t), cy + h * q * Math.Sin(t)); }).ToList();
            if (k == "heart") return round(60, t => new Point(cx + w * Math.Pow(Math.Sin(t), 3), cy - h * (13 * Math.Cos(t) - 5 * Math.Cos(2 * t) - 2 * Math.Cos(3 * t) - Math.Cos(4 * t) + 2.5) / 14.5)); return new List<Point> { r.TopLeft, r.TopRight, r.BottomRight, r.BottomLeft, r.TopLeft };
        }
        static Geometry Outline(string k, Rect r) { var p = Points(k, k == "line" || k == "arrow" ? r.BottomLeft : r.TopLeft, k == "line" || k == "arrow" ? r.TopRight : r.BottomRight); if (k == "arrow") p = Points("arrow", new Point(0, 13), new Point(14, 1)); var g = new StreamGeometry(); using (var o = g.Open()) { o.BeginFigure(p[0], false, false); o.PolyLineTo(p.Skip(1).ToList(), true, true); } g.Freeze(); return g; }
        internal static Color Hue(double h, double l) { Func<double, byte> f = n => { double k = (n + h / 30) % 12, a = Math.Min(l, 1 - l); return (byte)Math.Round(255 * (l - a * Math.Max(-1, Math.Min(Math.Min(k - 3, 9 - k), 1)))); }; return Color.FromRgb(f(0), f(8), f(4)); }

        // ---- text
        void Write(Point p)
        {
            typing = new TextBox { AcceptsReturn = true, MinWidth = 60, FontFamily = new FontFamily("Segoe UI"), FontSize = 14 + size * 4, Foreground = new SolidColorBrush(colour), CaretBrush = Brushes.Black, Background = Brushes.Transparent, BorderBrush = Ui.B(90, 60, 110, 220), BorderThickness = new Thickness(1), Padding = new Thickness(0), FocusVisualStyle = null }; InkCanvas.SetLeft(typing, p.X - 3); InkCanvas.SetTop(typing, p.Y - typing.FontSize * 0.7); ink.Children.Add(typing); TextBox t = typing; t.Dispatcher.BeginInvoke(new Action(delegate { t.Focus(); }), DispatcherPriority.Input); Say("Type, then click somewhere else");
        }
        void Commit() { if (typing == null) return; TextBox t = typing; typing = null; ink.Children.Remove(t); Say(""); if (t.Text.Trim() != "") { Letter(t.Text.TrimEnd(), new Point(InkCanvas.GetLeft(t) + 3, InkCanvas.GetTop(t) + 1), t.FontSize); Mark(); } }
        internal void Letter(string s, Point p, double font) { var f = BoxStroke.Form(s, font, colour); Add(new BoxStroke(new Rect(p, new Size(Math.Max(1, f.WidthIncludingTrailingWhitespace), Math.Max(1, f.Height))), colour) { Text = s, Font = font }); }

        // ---- colour out of, and into, the picture
        static Color At(BitmapSource b, Point p) { var x = new byte[4]; b.CopyPixels(new Int32Rect(Math.Max(0, Math.Min(b.PixelWidth - 1, (int)p.X)), Math.Max(0, Math.Min(b.PixelHeight - 1, (int)p.Y)), 1, 1), x, 4, 0); return Color.FromRgb(x[2], x[1], x[0]); }
        internal bool Pour(Point p, Color c)
        {
            BitmapSource b = Picture(); int w = b.PixelWidth, h = b.PixelHeight, sx = (int)p.X, sy = (int)p.Y; if (sx < 0 || sy < 0 || sx >= w || sy >= h) return false; var px = new int[w * h]; b.CopyPixels(px, w * 4, 0); int want = px[sy * w + sx]; var hit = new bool[w * h]; var todo = new Stack<int>(); todo.Push(sy * w + sx); hit[sy * w + sx] = true; int l = sx, r = sx, t = sy, o = sy;
            Func<int, bool> same = v => Math.Abs((v & 255) - (want & 255)) + Math.Abs((v >> 8 & 255) - (want >> 8 & 255)) + Math.Abs((v >> 16 & 255) - (want >> 16 & 255)) < 90;
            while (todo.Count > 0) { int i = todo.Pop(), x = i % w, y = i / w; if (x < l) l = x; if (x > r) r = x; if (y < t) t = y; if (y > o) o = y; if (x > 0 && !hit[i - 1] && same(px[i - 1])) { hit[i - 1] = true; todo.Push(i - 1); } if (x < w - 1 && !hit[i + 1] && same(px[i + 1])) { hit[i + 1] = true; todo.Push(i + 1); } if (y > 0 && !hit[i - w] && same(px[i - w])) { hit[i - w] = true; todo.Push(i - w); } if (y < h - 1 && !hit[i + w] && same(px[i + w])) { hit[i + w] = true; todo.Push(i + w); } }
            l = Math.Max(0, l - 1); t = Math.Max(0, t - 1); r = Math.Min(w - 1, r + 1); o = Math.Min(h - 1, o + 1); int W = r - l + 1, H = o - t + 1, ci = unchecked((int)0xFF000000) | c.R << 16 | c.G << 8 | c.B; var q = new int[W * H]; for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { int i = (y + t) * w + x + l; bool on = hit[i] || x + l > 0 && hit[i - 1] || x + l < w - 1 && hit[i + 1] || y + t > 0 && hit[i - w] || y + t < h - 1 && hit[i + w]; if (on) q[y * W + x] = ci; }   // one pixel wider, so no pale rim stays
            var pic = BitmapSource.Create(W, H, 96, 96, PixelFormats.Pbgra32, null, q, W * 4); pic.Freeze(); ink.Strokes.Add(new BoxStroke(new Rect(l, t, W, H), c) { Pic = pic }); Mark(); return true;
        }

        // ---- undo, saving, pictures
        void Mark() { past.Push(now); future.Clear(); now = ink.Strokes.Clone(); unsaved = true; }
        void Show(StrokeCollection s) { now = s; ink.Strokes = s.Clone(); unsaved = true; }
        public void Undo() { Commit(); if (past.Count == 0) return; future.Push(now); Show(past.Pop()); }
        public void Redo() { Commit(); if (future.Count == 0) return; past.Push(now); Show(future.Pop()); }
        public void Clear() { Commit(); if (Count == 0) return; ink.Strokes = new StrokeCollection(); Mark(); }
        // Closing never loses a drawing: what was not saved yet goes to Pictures, Halo Paint.
        public override void Leave() { Commit(); if (unsaved && !App.Preview && Count > 0) Save(); }
        BitmapSource Picture() { int w = Math.Max(1, (int)ink.ActualWidth), h = Math.Max(1, (int)ink.ActualHeight); if (ink.ActualWidth < 1) { w = 900; h = 560; } var v = new DrawingVisual(); using (var c = v.RenderOpen()) { c.DrawRectangle(Brushes.White, null, new Rect(0, 0, w, h)); ink.Strokes.Draw(c); } var b = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); b.Render(v); b.Freeze(); return b; }
        public void Write(string f) { var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(Picture())); using (var s = File.Create(f)) p.Save(s); }
        void Save() { Commit(); try { string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Halo Paint"); Directory.CreateDirectory(d); string f = "Drawing " + DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss", CultureInfo.InvariantCulture) + ".png"; Write(Path.Combine(d, f)); Say("Saved in Pictures, Halo Paint"); unsaved = false; } catch (Exception e) { Say("Could not save"); Log.Write("paint: " + e.Message); } }
        void Put(BitmapSource b) { double W = Math.Max(100, ink.ActualWidth), H = Math.Max(100, ink.ActualHeight), k = Math.Min(1, Math.Min(W * 0.9 / b.PixelWidth, H * 0.9 / b.PixelHeight)); if (b.CanFreeze) b.Freeze(); var s = new BoxStroke(new Rect((W - b.PixelWidth * k) / 2, (H - b.PixelHeight * k) / 2, b.PixelWidth * k, b.PixelHeight * k), Colors.Black) { Pic = b }; ink.Strokes.Add(s); Mark(); Use("select"); ink.Select(new StrokeCollection { s }); Say("Drag it to its place, or pull a corner"); }
        void Paste() { try { BitmapSource b = Clipboard.ContainsImage() ? Clipboard.GetImage() : null; if (b == null) { Say("No picture on the clipboard"); return; } Put(b); } catch (Exception e) { Log.Write("paint: " + e.Message); } }
        void Load() { var d = new Microsoft.Win32.OpenFileDialog { Title = "Add a picture", Filter = "Pictures|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp" }; if (d.ShowDialog() != true) return; try { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.UriSource = new Uri(d.FileName); b.EndInit(); Put(b); } catch (Exception) { Say("This picture could not be opened"); } }
        void Copy() { try { Commit(); Clipboard.SetImage(Picture()); Say("Copied"); } catch (Exception) { } }
        public override void Tools(DockPanel top)
        {
            foreach (string h in new[] { "#1E2028", "#8A90A0", "#E5484D", "#F2994A", "#F2C94C", "#3FB56B", "#3E8EF7", "#8B5CF6", "#EC6FB0", "#FFFFFF" }) { Color c = (Color)ColorConverter.ConvertFromString(h); var d = new PaintDot { Width = 22, Height = 22, CornerRadius = new CornerRadius(11), BorderThickness = new Thickness(2), Tag = c, Padding = new Thickness(2), Background = Ui.Clear, Margin = new Thickness(0, 0, 3, 0), VerticalAlignment = VerticalAlignment.Center, Child = new Border { CornerRadius = new CornerRadius(8), Background = new SolidColorBrush(c) } }; d.MouseLeftButtonUp += delegate { Tint(c); }; dots.Add(d); top.Children.Add(d); }
            var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) }; for (int i = 0; i <= 6; i++) g.GradientStops.Add(new GradientStop(Hue(i * 60 % 360, 0.55), i / 6.0)); var any = new PaintDot { Width = 96, Height = 18, CornerRadius = new CornerRadius(9), Background = g, Margin = new Thickness(6, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center, Cursor = Cursors.Cross, ToolTip = SetPaint.Tip("Any colour: higher is lighter, lower is darker") }; Action<MouseEventArgs> take = e => { Point p = e.GetPosition(any); Tint(Hue(Math.Max(0, Math.Min(359, p.X / 96 * 359)), 0.8 - 0.55 * Math.Max(0, Math.Min(1, p.Y / 18)))); }; any.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { any.CaptureMouse(); take(e); }; any.MouseMove += delegate(object s, MouseEventArgs e) { if (any.IsMouseCaptured) take(e); }; any.MouseLeftButtonUp += delegate { any.ReleaseMouseCapture(); }; top.Children.Add(any);
            foreach (double s in new[] { 2.0, 4, 9, 18 }) { double z = s; var d = new PaintDot { Width = 26, Height = 26, CornerRadius = new CornerRadius(13), Background = Ui.Clear, VerticalAlignment = VerticalAlignment.Center, ToolTip = SetPaint.Tip("Thickness"), Child = new Border { Width = 4 + s * 0.8, Height = 4 + s * 0.8, CornerRadius = new CornerRadius(12), Background = Ui.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } }; d.MouseEnter += delegate { d.Background = Ui.Hover; }; d.MouseLeave += delegate { d.Background = Ui.Clear; }; d.MouseLeftButtonUp += delegate { size = z; Use(tool); }; top.Children.Add(d); }
            var gap = new Border { Width = 8 }; top.Children.Add(gap); Tool(top, "\uE7A7", "Undo (Ctrl+Z)", Undo); Tool(top, "\uE7A6", "Redo (Ctrl+Y)", Redo); Tool(top, "\uE74D", "Clear everything", Clear); Tool(top, "\uE8B9", "Add a picture (Ctrl+O)", Load); Tool(top, "\uE77F", "Paste a picture (Ctrl+V)", Paste); Tool(top, "\uE8C8", "Copy (Ctrl+C)", Copy); Tool(top, "\uE74E", "Save (Ctrl+S)", Save); Use(tool);
        }
        public override bool Key(Key k, ModifierKeys m)
        {
            if (typing != null) { if (k == System.Windows.Input.Key.Escape) { Commit(); return true; } return false; }
            if (k == System.Windows.Input.Key.Delete && m == ModifierKeys.None) { var l = ink.GetSelectedStrokes(); if (l.Count == 0) return false; ink.Strokes.Remove(l); Mark(); return true; } if (m != ModifierKeys.Control) return false;
            if (k == System.Windows.Input.Key.Z) Undo(); else if (k == System.Windows.Input.Key.Y) Redo(); else if (k == System.Windows.Input.Key.S) Save(); else if (k == System.Windows.Input.Key.V) Paste(); else if (k == System.Windows.Input.Key.C) Copy(); else if (k == System.Windows.Input.Key.O) Load(); else return false; return true;
        }
        public void Example()
        {
            var p = new StylusPointCollection(); for (int i = 0; i < 90; i++) p.Add(new StylusPoint(60 + i * 7, 420 + Math.Sin(i / 9.0) * 50)); ink.Strokes.Add(new RainbowStroke(p, new DrawingAttributes { Width = 9, Height = 9 })); Mark(); var t = new[] { "box", "oval", "triangle", "star", "heart", "arrow" }; for (int i = 0; i < t.Length; i++) { colour = Hue(i * 55, 0.55); filled = i % 2 == 1; ink.Strokes.Add(Shape(t[i], new Point(50 + i * 140, 70), new Point(150 + i * 140, 170))); } filled = false; colour = Color.FromRgb(30, 32, 40); Letter("Halo Paint", new Point(60, 230), 54); Mark(); Pour(new Point(100, 120), Hue(200, 0.7)); Use("pen");
        }
    }
}

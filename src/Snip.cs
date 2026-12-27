using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Halo
{
    // Halo's snipping tool. The screen freezes; drag an area or click a window, draw on it, then copy, save, pin or read the text.
    public static class Snip
    {
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h); [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr d); [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr d); [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleBitmap(IntPtr d, int w, int h);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr d, IntPtr o); [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr d); [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o); [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, uint op);
        static readonly List<SnipWindow> open = new List<SnipWindow>(); static bool waiting; public static bool IsOpen { get { return open.Count > 0; } }

        public static BitmapSource Grab(RECT r)
        {
            IntPtr s = GetDC(IntPtr.Zero), d = CreateCompatibleDC(s), b = CreateCompatibleBitmap(s, r.W, r.H), old = SelectObject(d, b);
            try { BitBlt(d, 0, 0, r.W, r.H, s, r.L, r.T, 0x40CC0020); SelectObject(d, old); var p = new FormatConvertedBitmap(Imaging.CreateBitmapSourceFromHBitmap(b, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()), PixelFormats.Bgr32, null, 0); var w = new WriteableBitmap(p); w.Freeze(); return w; }
            finally { DeleteObject(b); DeleteDC(d); ReleaseDC(IntPtr.Zero, s); }
        }
        // Windows from front to back, in screen pixels.
        static List<RECT> Frames() { var l = new List<RECT>(); N.EnumWindows((h, x) => { if (!N.IsWindowVisible(h) || N.IsIconic(h) || N.Cloaked(h)) return true; long ex = N.GetLong(h, -20).ToInt64(); string c = N.Class(h); if ((ex & 0x20) != 0 || c == "Progman" || c == "WorkerW") return true; RECT r = N.Frame(h); if (r.W > 20 && r.H > 20) l.Add(r); return true; }, IntPtr.Zero); return l; }

        public static void Open()
        {
            if (App.Preview || waiting) return; if (!Parts.On("snip")) { Windows(); return; } if (IsOpen) { Close(); return; }
            try
            {
                List<RECT> frames = Frames(); var shots = App.Tiler.Mons.Select(m => new { M = m, Pic = Grab(m.Full) }).ToList(); IntPtr mouse = App.Tiler.MouseMon().Handle; if (Flyout.Open != null) Flyout.Open.Shut(); SnipWindow first = null;
                foreach (var s in shots) { var w = new SnipWindow(s.M, s.Pic, frames, s.M.Handle == mouse); open.Add(w); w.Begin(); if (s.M.Handle == mouse) first = w; }
                foreach (SnipWindow w in open) { SnipWindow me = w; w.View.Started = () => { foreach (SnipWindow o in open) if (o != me) o.View.Clean(); }; } first = first ?? open[0]; N.Focus(first.H); first.Activate(); first.View.Focus(); first.Escape(); Insist(first);
            }
            catch (Exception e) { Log.Write("screenshot: " + e); Close(); }
        }
        public static void Close() { foreach (SnipWindow w in open.ToList()) w.Close(); open.Clear(); }
        // Windows does not always hand over the keyboard at once, for example from a game or a program that runs as administrator.
        static void Insist(SnipWindow w) { int n = 0; var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) }; t.Tick += delegate { if (!open.Contains(w) || ++n > 15) { t.Stop(); return; } IntPtr f = N.GetForegroundWindow(); if (open.Any(x => x.H == f)) { t.Stop(); return; } N.FocusHard(w.H); w.Activate(); w.View.Focus(); }; t.Start(); }
        public static void Later(int seconds)
        {
            Mon m = App.Tiler.MouseMon(); Close(); waiting = true; int left = seconds; SnipNote.Say(m, "Screenshot in " + left + " s", "Open what you want to capture"); var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            t.Tick += delegate { left--; if (left > 0) { SnipNote.Say(m, "Screenshot in " + left + " s", "Open what you want to capture"); return; } t.Stop(); SnipNote.Gone(); var u = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) }; u.Tick += delegate { u.Stop(); waiting = false; Open(); }; u.Start(); }; t.Start();
        }
        // Microsoft's own, which can also record video.
        public static void Windows() { Close(); try { Process.Start(new ProcessStartInfo("ms-screenclip:") { UseShellExecute = true }); } catch (System.ComponentModel.Win32Exception e) { Log.Write("Windows snipping tool: " + e.Message); } }

        // ---- what happens with the picture
        public static string Folder { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots"); } }
        public static byte[] Png(BitmapSource p) { var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(p)); using (var m = new MemoryStream()) { e.Save(m); return m.ToArray(); } }
        public static string Save(byte[] png, string folder) { Directory.CreateDirectory(folder); string b = Path.Combine(folder, "Halo " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss", CultureInfo.InvariantCulture)), f = b + ".png"; for (int i = 2; File.Exists(f); i++) f = b + " (" + i + ").png"; File.WriteAllBytes(f, png); return f; }
        static bool Clip(DataObject o) { for (int i = 0; i < 6; i++) try { Clipboard.SetDataObject(o, true); return true; } catch (COMException) { Thread.Sleep(40); } return false; }
        public static bool ClipText(string s) { var o = new DataObject(); o.SetText(s); return Clip(o); }
        public static void Finish(Mon m, BitmapSource p, bool copy)
        {
            try { byte[] png = Png(p); bool ok = true; if (!App.Preview) KeySound.Ui("shot"); if (copy) { var o = new DataObject(); o.SetImage(p); o.SetData("PNG", new MemoryStream(png), false); ok = Clip(o); } string f = Save(png, Folder); SnipNote.Show(m, p, !copy ? "Saved" : ok ? "Copied and saved" : "Saved, but another program holds the clipboard", p.PixelWidth + " \u00D7 " + p.PixelHeight + ".  Click to open", f); }
            catch (Exception e) { Log.Write("screenshot: " + e.Message); SnipNote.Say(m, "Could not save the picture", e.Message); }
        }
        public static async void Read(Mon m, BitmapSource p) { try { string s = await Words(p); if (s == null) SnipNote.Say(m, "Windows cannot read text here", "Add a language with text recognition in Windows"); else if (s == "") SnipNote.Say(m, "No text found", "Try a slightly larger area"); else SnipNote.Say(m, ClipText(s) ? "Text copied" : "The clipboard is in use", s.Replace("\r\n", "  ")); } catch (Exception e) { Log.Write("reading text: " + e.Message); SnipNote.Say(m, "Could not read the text", ""); } }
        // Recognition that comes with Windows; the picture stays on this PC.
        public static Task<string> Words(BitmapSource p)
        {
            return Task.Run(delegate
            {
                var engine = global::Windows.Media.Ocr.OcrEngine.TryCreateFromUserProfileLanguages(); if (engine == null) return null; double max = global::Windows.Media.Ocr.OcrEngine.MaxImageDimension, k = Math.Min(p.PixelWidth < 1400 && p.PixelHeight < 1000 ? 2 : 1, Math.Min(max / p.PixelWidth, max / p.PixelHeight)); BitmapSource q = k == 1 ? p : new TransformedBitmap(p, new ScaleTransform(k, k)); q = new FormatConvertedBitmap(q, PixelFormats.Pbgra32, null, 0);
                int w = q.PixelWidth, h = q.PixelHeight; var b = new byte[w * h * 4]; q.CopyPixels(b, w * 4, 0); var to = new global::Windows.Storage.Streams.DataWriter(); to.WriteBytes(b);
                using (var s = global::Windows.Graphics.Imaging.SoftwareBitmap.CreateCopyFromBuffer(to.DetachBuffer(), global::Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8, w, h, global::Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied))
                {
                    var op = engine.RecognizeAsync(s); for (int i = 0; i < 1000 && op.Status == global::Windows.Foundation.AsyncStatus.Started; i++) Thread.Sleep(15); if (op.Status != global::Windows.Foundation.AsyncStatus.Completed) throw new InvalidOperationException("text recognition: " + op.Status);
                    return string.Join("\r\n", op.GetResults().Lines.Select(l => l.Text)).Trim();
                }
            });
        }
    }

    // ================================================================ drawing on the picture
    class SnipMark
    {
        public int Kind; public Color C; public double W; public List<Point> P = new List<Point>(); public string Text = ""; public int No; public ImageSource Mosaic; public bool Typing;
        public Rect Box { get { return P.Count < 2 ? new Rect(P[0], new Size(0, 0)) : new Rect(P[0], P[P.Count - 1]); } }
        static readonly Typeface face = new Typeface(Ui.Font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        static FormattedText Say(string s, double size, Brush b) { return new FormattedText(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, face, size, b); }
        public void Draw(DrawingContext d)
        {
            Brush b = Ui.B(255, C.R, C.G, C.B); var pen = new Pen(b, W) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
            if (Kind == 1 || Kind == 2)
            {
                if (Kind == 2) pen = new Pen(Ui.B(105, C.R, C.G, C.B), W * 5) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat, LineJoin = PenLineJoin.Round }; if (P.Count == 1) { d.DrawEllipse(pen.Brush, null, P[0], pen.Thickness / 2, pen.Thickness / 2); return; }
                var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(P[0], false, false); for (int i = 1; i < P.Count - 1; i++) c.QuadraticBezierTo(P[i], new Point((P[i].X + P[i + 1].X) / 2, (P[i].Y + P[i + 1].Y) / 2), true, true); c.LineTo(P[P.Count - 1], true, true); } g.Freeze(); d.DrawGeometry(null, pen, g);
            }
            else if (Kind == 3 && P.Count > 1)
            {
                Point a = P[0], z = P[P.Count - 1]; Vector v = z - a; if (v.Length < 3) return; double head = Math.Min(v.Length * 0.6, 9 + W * 3); v.Normalize(); var n = new Vector(-v.Y, v.X); Point neck = z - v * head * 0.8; d.DrawLine(pen, a, neck); var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(z, true, true); c.LineTo(z - v * head + n * head * 0.5, true, true); c.LineTo(neck, true, true); c.LineTo(z - v * head - n * head * 0.5, true, true); } g.Freeze(); d.DrawGeometry(b, new Pen(b, 1.5) { LineJoin = PenLineJoin.Round }, g);
            }
            else if (Kind == 4 && P.Count > 1) d.DrawRoundedRectangle(null, pen, Box, 4, 4);
            else if (Kind == 5) { var t = Say(Text + (Typing ? "|" : ""), 11 + W * 3.5, b); var under = Say(Text, 11 + W * 3.5, Ui.B(120, 0, 0, 0)); if (Text != "") d.DrawText(under, P[0] + new Vector(1, 1)); d.DrawText(t, P[0]); }
            else if (Kind == 6 && P.Count > 1) { if (Mosaic == null) d.DrawRectangle(Ui.B(200, 90, 94, 108), null, Box); else { var g = new DrawingGroup(); RenderOptions.SetBitmapScalingMode(g, BitmapScalingMode.NearestNeighbor); g.Children.Add(new ImageDrawing(Mosaic, Box)); d.DrawDrawing(g); } }
            else if (Kind == 7) { double r = 9 + W * 1.6; bool light = 0.299 * C.R + 0.587 * C.G + 0.114 * C.B > 150; d.DrawEllipse(b, new Pen(Ui.B(235, 255, 255, 255), 1.5), P[0], r, r); var t = Say(No.ToString(), r * 1.15, light ? Ui.B(255, 20, 22, 30) : Brushes.White); d.DrawText(t, new Point(P[0].X - t.Width / 2, P[0].Y - t.Height / 2)); }
        }
        // Real averages of the pixels below, so what is hidden cannot be brought back.
        public static BitmapSource Hide(BitmapSource p, Int32Rect r, int cell)
        {
            r.X = Math.Max(0, r.X); r.Y = Math.Max(0, r.Y); r.Width = Math.Min(p.PixelWidth - r.X, r.Width); r.Height = Math.Min(p.PixelHeight - r.Y, r.Height); if (r.Width < 1 || r.Height < 1) return null; var b = new byte[r.Width * r.Height * 4]; p.CopyPixels(r, b, r.Width * 4, 0); int w = Math.Max(1, (r.Width + cell - 1) / cell), h = Math.Max(1, (r.Height + cell - 1) / cell); var o = new byte[w * h * 4];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { long R = 0, G = 0, B = 0; int n = 0; for (int j = y * cell; j < Math.Min(r.Height, (y + 1) * cell); j++) for (int i = x * cell; i < Math.Min(r.Width, (x + 1) * cell); i++) { int k = (j * r.Width + i) * 4; B += b[k]; G += b[k + 1]; R += b[k + 2]; n++; } int q = (y * w + x) * 4; if (n > 0) { o[q] = (byte)(B / n); o[q + 1] = (byte)(G / n); o[q + 2] = (byte)(R / n); } o[q + 3] = 255; }
            var s = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, o, w * 4); s.Freeze(); return s;
        }
    }

    // One screen: the frozen picture, what is chosen on it, and the bars.
    class SnipView : Grid
    {
        class Sheet : FrameworkElement { public Action<DrawingContext> Paint; protected override void OnRender(DrawingContext d) { Paint(d); } }
        const int Move = 9, Fresh = 10, Mark = 11; readonly BitmapSource pic; readonly double scale; readonly Sheet sheet = new Sheet(); readonly Canvas top = new Canvas(); readonly List<Rect> frames; readonly Border modes, bar; readonly StackPanel more; readonly List<SetTap> tools = new List<SetTap>(); readonly List<Border> dots = new List<Border>(), sizes = new List<Border>(); readonly SetTap area, colour;
        public Rect Sel; public bool Has, Picking; public int Tool; public readonly List<SnipMark> Marks = new List<SnipMark>(); Point at = new Point(-1, -1), from; Rect was; int drag = -1; SnipMark now; public Color Ink = Color.FromRgb(255, 59, 48); public double Width2 = 3.5; Rect? hover;
        public Action Started = delegate { }, OnClose = delegate { }, OnWindows = delegate { }; public Action<string> OnColour = delegate { }; public Action<int> OnLater = delegate { }; public Action<BitmapSource, int> OnDone = delegate { };   // 0 copy, 1 save, 2 read, 3 pin
        static readonly Brush dim = Ui.B(118, 8, 10, 16), plate = Ui.B(244, 30, 32, 41), label = Ui.B(225, 24, 26, 34); static readonly Pen edge = Thin(Ui.B(255, 255, 255, 255), 1.5), soft = Thin(Ui.B(110, 0, 0, 0), 3.5), hair = Thin(Ui.B(70, 255, 255, 255), 1); static Pen Thin(Brush b, double w) { var p = new Pen(b, w); p.Freeze(); return p; }
        static readonly Color[] inks = { Color.FromRgb(255, 59, 48), Color.FromRgb(255, 159, 46), Color.FromRgb(255, 214, 10), Color.FromRgb(52, 214, 122), Color.FromRgb(61, 123, 255), Color.FromRgb(166, 107, 255), Colors.White, Color.FromRgb(20, 22, 30) }; static readonly double[] widths = { 2, 3.5, 6 };

        public SnipView(BitmapSource p, double k, List<Rect> windows, bool main)
        {
            pic = p; scale = k; frames = windows; Focusable = true; FocusVisualStyle = null; Background = Brushes.Black; Cursor = Cursors.Cross; Width = p.PixelWidth / k; Height = p.PixelHeight / k; var i = new Image { Source = p, Stretch = Stretch.Fill }; RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.NearestNeighbor); Children.Add(i); sheet.Paint = Paint; sheet.IsHitTestVisible = false; Children.Add(sheet); Children.Add(top);
            area = Tap("\uF407", "Area or window", () => Mode(false)); colour = Tap("\uEF3C", "Pick a colour", () => Mode(true)); var all = Tap("\uE7F4", "This whole screen", () => { Mode(false); Take(new Rect(0, 0, Width, Height)); }); var later = Tap("\uE916", "In 5 seconds", () => OnLater(5)); var own = Tap("\uE714", "Windows' own, to record video", () => OnWindows()); var shut = Tap("\uE711", "Close (Esc)", () => OnClose());
            modes = Plate(Ui.Row(area, all, colour, Line(), later, own, Line(), Ui.T("Drag an area, or click a window", 12.5, Ui.Dim, false).At(8, 0, 10, 1), shut)); top.Children.Add(modes); if (!main) modes.Visibility = Visibility.Collapsed;
            var row = new StackPanel { Orientation = Orientation.Horizontal }; string[] g = { "\uE76D", "\uE7E6", "\uE72A", "\uE739", "\uE8D2", "\uED1A", null }, t = { "Pen", "Marker", "Arrow", "Box", "Text", "Hide something", "Numbered steps" };
            for (int n = 0; n < g.Length; n++) { int me = n + 1; SetTap b = Tap(g[n], t[n], () => Use(Tool == me ? 0 : me)); if (g[n] == null) b.Child = new Border { Width = 17, Height = 17, CornerRadius = new CornerRadius(8.5), BorderBrush = Ui.White, BorderThickness = new Thickness(1.3), Child = new TextBlock { Text = "1", FontSize = 10.5, Foreground = Ui.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -1, 0, 0) } }; tools.Add(b); row.Children.Add(b); }
            foreach (UIElement e in new UIElement[] { Tap("\uE7A7", "Undo (Ctrl+Z)", Undo), Line(), Tap("\uE8C1", "Copy the text in it (T)", () => Done(2)), Tap("\uE718", "Pin on the screen (P)", () => Done(3)), Tap("\uE74E", "Save only (Ctrl+S)", () => Done(1)), Tap("\uE711", "Close (Esc)", () => OnClose()) }) row.Children.Add(e); Color ac = Ui.Accent; bool pale = 0.3 * ac.R + 0.59 * ac.G + 0.11 * ac.B > 150; var word = Ui.T("Copy", 12.5, pale ? Ui.B(255, 20, 22, 30) : Ui.White, true); var copy = new SetTap(new Border { Background = Ui.AccentB, CornerRadius = new CornerRadius(6), Child = word, Padding = new Thickness(13, 5, 13, 6) }, () => Done(0), 1, 42) { Focusable = false, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 3, 0), ToolTip = SetPaint.Tip("Copy and save (Enter)") }; row.Children.Add(copy);
            more = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 5, 4, 2), Visibility = Visibility.Collapsed }; foreach (Color c in inks) { Color x = c; var dot = new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(9), Background = Ui.B(255, c.R, c.G, c.B), BorderThickness = new Thickness(2) }; dots.Add(dot); more.Children.Add(new SetTap(dot, () => { Ink = x; Look(); }, 1, 32) { Width = 28, Height = 28, CornerRadius = new CornerRadius(14), Focusable = false }); }
            more.Children.Add(Line()); foreach (double w in widths) { double x = w; var dot = new Border { Width = 5 + w * 1.8, Height = 5 + w * 1.8, CornerRadius = new CornerRadius(9), Background = Ui.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; sizes.Add(dot); more.Children.Add(new SetTap(dot, () => { Width2 = x; Look(); }, 1, 32) { Width = 28, Height = 28, Focusable = false }); }
            bar = Plate(Ui.Col(row, more)); bar.Visibility = Visibility.Collapsed; top.Children.Add(bar); modes.SizeChanged += delegate { Seat(); }; bar.SizeChanged += delegate { Seat(); }; Mode(false); Look();
        }
        static Border Plate(UIElement c) { var b = new Border { Child = c, Background = plate, BorderBrush = Ui.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(5), Cursor = Cursors.Arrow }; b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; }; return b; }
        static SetTap Tap(string g, string tip, Action go) { var t = SetTap.Glyph(g ?? "", tip, go, 15); t.Width = 36; t.Height = 34; t.Focusable = false; t.CornerRadius = new CornerRadius(8); return t; }
        static Border Line() { return new Border { Width = 1, Height = 20, Background = Ui.Line, Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center }; }
        void Lit(SetTap t, bool on) { t.BorderBrush = on ? Ui.B(150, 255, 255, 255) : Brushes.Transparent; t.Opacity = on ? 1 : 0.82; }
        void Look() { for (int i = 0; i < tools.Count; i++) Lit(tools[i], Tool == i + 1); Lit(area, !Picking); Lit(colour, Picking); more.Visibility = Tool > 0 ? Visibility.Visible : Visibility.Collapsed; more.Opacity = Tool == 6 ? 0.35 : 1; for (int i = 0; i < dots.Count; i++) dots[i].BorderBrush = inks[i] == Ink ? Ui.White : Ui.B(40, 255, 255, 255); for (int i = 0; i < sizes.Count; i++) sizes[i].Opacity = widths[i] == Width2 ? 1 : 0.4; }
        public void Mode(bool pick) { Picking = pick; if (pick) Clean(); Look(); sheet.InvalidateVisual(); }
        public void Use(int t) { Typed(); Tool = t; Look(); Point(); }
        public void Clean() { Has = false; drag = -1; Typed(); Marks.Clear(); Tool = 0; bar.Visibility = Visibility.Collapsed; hover = null; at = new Point(-1, -1); Look(); sheet.InvalidateVisual(); }
        public void Take(Rect r) { Started(); r.Intersect(new Rect(0, 0, Width, Height)); if (r.IsEmpty || r.Width < 1 || r.Height < 1) return; Sel = r; Has = true; bool first = bar.Visibility != Visibility.Visible; bar.Visibility = Visibility.Visible; modes.Visibility = Visibility.Collapsed; Seat(); if (first && !App.Preview) SetMo.Enter(bar, 8, 0); sheet.InvalidateVisual(); }
        // The bar stands below the chosen part, else above it, else inside it.
        void Seat()
        {
            Canvas.SetLeft(modes, Math.Round((Width - modes.ActualWidth) / 2)); Canvas.SetTop(modes, 18); double w = bar.ActualWidth, h = bar.ActualHeight, y = Sel.Bottom + 10; if (y + h > Height - 8) y = Sel.Top - h - 10; if (y < 8) y = Math.Max(8, Math.Min(Sel.Bottom, Height) - h - 14); Canvas.SetLeft(bar, Math.Round(Ui.Clamp(Sel.X + Sel.Width / 2 - w / 2, 8, Math.Max(8, Width - w - 8)))); Canvas.SetTop(bar, Math.Round(y));
        }

        // ---- pointer
        static readonly Cursor[] cursors = { Cursors.SizeNWSE, Cursors.SizeNS, Cursors.SizeNESW, Cursors.SizeWE, Cursors.SizeNWSE, Cursors.SizeNS, Cursors.SizeNESW, Cursors.SizeWE };
        Point Grip(int i) { double x = i == 0 || i == 6 || i == 7 ? Sel.Left : i == 1 || i == 5 ? (Sel.Left + Sel.Right) / 2 : Sel.Right, y = i <= 2 ? Sel.Top : i == 3 || i == 7 ? (Sel.Top + Sel.Bottom) / 2 : Sel.Bottom; return new Point(x, y); }
        int Hit(Point p) { if (!Has) return -1; for (int i = 0; i < 8; i++) if ((Grip(i) - p).Length < 11) return i; if (p.X > Sel.Left && p.X < Sel.Right) { if (Math.Abs(p.Y - Sel.Top) < 5) return 1; if (Math.Abs(p.Y - Sel.Bottom) < 5) return 5; } if (p.Y > Sel.Top && p.Y < Sel.Bottom) { if (Math.Abs(p.X - Sel.Left) < 5) return 7; if (Math.Abs(p.X - Sel.Right) < 5) return 3; } return Sel.Contains(p) ? Move : -1; }
        void Point() { int h = Hit(at); Cursor = h >= 0 && h < 8 ? cursors[h] : h == Move ? (Tool == 5 ? Cursors.IBeam : Tool > 0 ? Cursors.Cross : Cursors.SizeAll) : Cursors.Cross; }
        public void Down(Point p, int clicks)
        {
            at = p; Focus(); if (Picking) { OnColour(LightField.Hex(Pixel(p))); return; } Typed(); int h = Hit(p); from = p; was = Sel; if (h == Move && Tool == 0 && clicks == 2) { Done(0); return; }
            if (h == Move && Tool > 0)
            {
                now = new SnipMark { Kind = Tool, C = Ink, W = Width2, No = Marks.Count(m => m.Kind == 7) + 1 }; now.P.Add(p); Marks.Add(now); if (Tool == 5) { now.Typing = true; } else drag = Mark; sheet.InvalidateVisual(); return;
            }
            if (h >= 0) { drag = h; return; } Started(); drag = Fresh;
        }
        public void Drag(Point p)
        {
            at = p; if (drag < 0) { if (!Has && !Picking) { int i = frames.FindIndex(f => f.Contains(p)); hover = i < 0 ? (Rect?)null : frames[i]; } Point(); if (!Has) sheet.InvalidateVisual(); return; } p = new Point(Ui.Clamp(p.X, 0, Width), Ui.Clamp(p.Y, 0, Height));
            if (drag == Mark) { if (now.Kind == 1 || now.Kind == 2) { if ((now.P[now.P.Count - 1] - p).Length >= 1.5) now.P.Add(p); } else if (now.Kind == 7) now.P[0] = p; else { if (now.P.Count > 1) now.P.RemoveAt(1); now.P.Add(p); } }
            else if (drag == Fresh) { if (!Has && (p - from).Length < 4) return; if (!Has) { Has = true; modes.Visibility = Visibility.Collapsed; } if (bar.Visibility == Visibility.Visible) bar.Visibility = Visibility.Collapsed; Sel = Snap(new Rect(from, p)); }
            else if (drag == Move) { var r = was; r.X = Ui.Clamp(was.X + p.X - from.X, 0, Width - was.Width); r.Y = Ui.Clamp(was.Y + p.Y - from.Y, 0, Height - was.Height); Sel = Snap(r); Seat(); }
            else { double l = was.Left, t = was.Top, r = was.Right, b = was.Bottom; if (drag == 0 || drag >= 6) l = p.X; if (drag >= 2 && drag <= 4) r = p.X; if (drag <= 2) t = p.Y; if (drag >= 4 && drag <= 6) b = p.Y; Sel = Snap(new Rect(new Point(l, t), new Point(r, b))); Seat(); } sheet.InvalidateVisual();
        }
        Rect Snap(Rect r) { Func<double, double> q = v => Math.Round(v * scale) / scale; double l = q(r.Left), t = q(r.Top); return new Rect(l, t, Math.Max(1 / scale, q(r.Right) - l), Math.Max(1 / scale, q(r.Bottom) - t)); }
        public void Up(Point p)
        {
            int d = drag; drag = -1; if (d < 0) return; if (d == Mark) { if (now.Kind != 7 && now.Kind > 2 && (now.P.Count < 2 || (now.P[1] - now.P[0]).Length < 4)) Marks.Remove(now); else if (now.Kind == 6) { Rect b = now.Box; now.Mosaic = SnipMark.Hide(pic, Px(b), Math.Max(8, (int)(12 * scale))); if (now.Mosaic == null) Marks.Remove(now); } now = null; sheet.InvalidateVisual(); return; }
            if (d == Fresh) { if ((p - from).Length < 4) { int i = frames.FindIndex(f => f.Contains(p)); if (!Has) Take(i < 0 ? new Rect(0, 0, Width, Height) : frames[i]); } else Take(Sel); } Point();
        }
        Int32Rect Px(Rect r) { int x = (int)Math.Round(r.X * scale), y = (int)Math.Round(r.Y * scale), w = (int)Math.Round(r.Right * scale) - x, h = (int)Math.Round(r.Bottom * scale) - y; x = Math.Max(0, Math.Min(pic.PixelWidth - 1, x)); y = Math.Max(0, Math.Min(pic.PixelHeight - 1, y)); return new Int32Rect(x, y, Math.Max(1, Math.Min(pic.PixelWidth - x, w)), Math.Max(1, Math.Min(pic.PixelHeight - y, h))); }
        public Color Pixel(Point p) { var b = new byte[4]; pic.CopyPixels(Px(new Rect(Math.Floor(p.X * scale) / scale, Math.Floor(p.Y * scale) / scale, 1 / scale, 1 / scale)), b, 4, 0); return Color.FromRgb(b[2], b[1], b[0]); }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { e.Handled = true; Point p = e.GetPosition(this); Down(p, e.ClickCount); if (drag >= 0) CaptureMouse(); }
        protected override void OnMouseMove(MouseEventArgs e) { Drag(e.GetPosition(this)); }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (IsMouseCaptured) ReleaseMouseCapture(); Up(e.GetPosition(this)); }
        protected override void OnMouseLeave(MouseEventArgs e) { if (drag < 0 && !Has) { at = new Point(-1, -1); hover = null; sheet.InvalidateVisual(); } }
        protected override void OnMouseRightButtonUp(MouseButtonEventArgs e) { e.Handled = true; if (Tool > 0) Use(0); else OnClose(); }

        // ---- keys
        SnipMark Pen { get { return Marks.Count > 0 && Marks[Marks.Count - 1].Typing ? Marks[Marks.Count - 1] : null; } }
        void Typed() { SnipMark t = Pen; if (t == null) return; t.Typing = false; if (t.Text.Trim() == "") Marks.Remove(t); sheet.InvalidateVisual(); }
        public bool Text(string s) { SnipMark t = Pen; if (t == null) return false; foreach (char c in s) if (!char.IsControl(c)) t.Text += c; sheet.InvalidateVisual(); return true; }
        public bool Key(Key k, ModifierKeys m)
        {
            if (k == System.Windows.Input.Key.Escape) { drag = -1; OnClose(); return true; }   // always closes, whatever you were doing
            SnipMark t = Pen; if (t != null) { if (k == System.Windows.Input.Key.Enter && m != ModifierKeys.Shift) Typed(); else if (k == System.Windows.Input.Key.Enter) t.Text += "\n"; else if (k == System.Windows.Input.Key.Back) { if (t.Text.Length > 0) t.Text = t.Text.Substring(0, t.Text.Length - 1); } else return false; sheet.InvalidateVisual(); return true; }
            if (m == ModifierKeys.Control && k == System.Windows.Input.Key.A) { Mode(false); Take(new Rect(0, 0, Width, Height)); return true; } if (!Has) return false;
            if (k == System.Windows.Input.Key.Enter || m == ModifierKeys.Control && k == System.Windows.Input.Key.C) { Done(0); return true; } if (m == ModifierKeys.Control && k == System.Windows.Input.Key.S) { Done(1); return true; } if (m == ModifierKeys.Control && k == System.Windows.Input.Key.Z) { Undo(); return true; }
            if (m == ModifierKeys.None && k == System.Windows.Input.Key.T) { Done(2); return true; } if (m == ModifierKeys.None && k == System.Windows.Input.Key.P) { Done(3); return true; } if (m == ModifierKeys.None && k >= System.Windows.Input.Key.D1 && k <= System.Windows.Input.Key.D7) { int n = k - System.Windows.Input.Key.D0; Use(Tool == n ? 0 : n); return true; }
            double x = k == System.Windows.Input.Key.Left ? -1 : k == System.Windows.Input.Key.Right ? 1 : 0, y = k == System.Windows.Input.Key.Up ? -1 : k == System.Windows.Input.Key.Down ? 1 : 0; if (x == 0 && y == 0) return false; x /= scale; y /= scale; Rect r = Sel;   // one pixel at a time; with Shift the size
            if (m == ModifierKeys.Shift) { r.Width = Ui.Clamp(r.Width + x, 1 / scale, Width - r.X); r.Height = Ui.Clamp(r.Height + y, 1 / scale, Height - r.Y); } else { r.X = Ui.Clamp(r.X + x, 0, Width - r.Width); r.Y = Ui.Clamp(r.Y + y, 0, Height - r.Height); } Sel = Snap(r); Seat(); sheet.InvalidateVisual(); return true;
        }
        void Undo() { Typed(); if (Marks.Count > 0) Marks.RemoveAt(Marks.Count - 1); sheet.InvalidateVisual(); }
        void Done(int what) { if (!Has) return; Typed(); OnDone(Export(), what); }

        // ---- pictures
        public BitmapSource Export()
        {
            Int32Rect r = Px(Sel); var cut = new CroppedBitmap(pic, r); if (Marks.Count == 0) { var c = new WriteableBitmap(cut); c.Freeze(); return c; } var v = new DrawingVisual(); RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.NearestNeighbor);
            using (DrawingContext d = v.RenderOpen()) { d.DrawImage(cut, new Rect(0, 0, r.Width, r.Height)); d.PushTransform(new MatrixTransform(scale, 0, 0, scale, -r.X, -r.Y)); foreach (SnipMark m in Marks) m.Draw(d); d.Pop(); } var b = new RenderTargetBitmap(r.Width, r.Height, 96, 96, PixelFormats.Pbgra32); b.Render(v); var f = new WriteableBitmap(new FormatConvertedBitmap(b, PixelFormats.Bgr32, null, 0)); f.Freeze(); return f;
        }
        static FormattedText Say(string s) { return new FormattedText(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(Ui.Font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 12, Ui.White, null, TextFormattingMode.Display); }
        void Plaque(DrawingContext d, string s, Point p) { var t = Say(s); double w = t.Width + 16; var r = new Rect(Math.Round(Ui.Clamp(p.X, 4, Math.Max(4, Width - w - 4))), Math.Round(p.Y), Math.Ceiling(w), 24); d.DrawRoundedRectangle(label, hair, r, 7, 7); d.DrawText(t, new Point(r.X + 8, r.Y + 4)); }
        void Paint(DrawingContext d)
        {
            var all = new Rect(0, 0, Width, Height); Rect? hole = Has ? Sel : Picking ? all : hover; if (hole.HasValue) { Rect h = hole.Value; h.Intersect(all); if (h.IsEmpty) hole = null; else hole = h; }
            if (hole == null) d.DrawRectangle(dim, null, all); else { Rect h = hole.Value; if (h.Top > 0) d.DrawRectangle(dim, null, new Rect(0, 0, Width, h.Top)); if (h.Bottom < Height) d.DrawRectangle(dim, null, new Rect(0, h.Bottom, Width, Height - h.Bottom)); if (h.Left > 0) d.DrawRectangle(dim, null, new Rect(0, h.Top, h.Left, h.Height)); if (h.Right < Width) d.DrawRectangle(dim, null, new Rect(h.Right, h.Top, Width - h.Right, h.Height)); }
            if (Has) { d.PushClip(new RectangleGeometry(Sel)); foreach (SnipMark m in Marks) m.Draw(d); d.Pop(); } if (hole != null && !Picking) { Rect h = hole.Value; d.DrawRectangle(null, soft, h); d.DrawRectangle(null, edge, h); }
            if (Has) { if (drag != Fresh) for (int i = 0; i < 8; i++) d.DrawEllipse(Brushes.White, hair, Grip(i), 4.5, 4.5); Int32Rect p = Px(Sel); Plaque(d, p.Width + " \u00D7 " + p.Height, new Point(Sel.X, Sel.Top >= 32 ? Sel.Top - 30 : Sel.Top + 8)); } if (at.X >= 0 && (Picking || drag == Fresh || drag >= 0 && drag < 8)) Loupe(d);
        }
        void Loupe(DrawingContext d)
        {
            const int n = 15; const double R = 58; int px = (int)(at.X * scale), py = (int)(at.Y * scale), x = Math.Max(0, Math.Min(pic.PixelWidth - n, px - n / 2)), y = Math.Max(0, Math.Min(pic.PixelHeight - n, py - n / 2)); double cx = at.X + 84 > Width - R ? at.X - 84 : at.X + 84, cy = at.Y + 84 > Height - R - 34 ? at.Y - 96 : at.Y + 84, u = 2 * R / n; var c = new Point(Math.Round(cx), Math.Round(cy));
            var g = new DrawingGroup { ClipGeometry = new EllipseGeometry(c, R, R) }; RenderOptions.SetBitmapScalingMode(g, BitmapScalingMode.NearestNeighbor); g.Children.Add(new ImageDrawing(new CroppedBitmap(pic, new Int32Rect(x, y, n, n)), new Rect(c.X - R, c.Y - R, 2 * R, 2 * R))); d.DrawEllipse(Brushes.Black, null, c, R, R); d.DrawDrawing(g); var one = new Rect(c.X - R + (px - x) * u, c.Y - R + (py - y) * u, u, u); d.DrawRectangle(null, soft, one); d.DrawRectangle(null, edge, one); d.DrawEllipse(null, soft, c, R, R); d.DrawEllipse(null, edge, c, R, R);
            if (Picking) { Color k = Pixel(at); var t = new Rect(c.X - 46, c.Y + R + 8, 92, 26); d.DrawRoundedRectangle(label, hair, t, 7, 7); d.DrawEllipse(Ui.B(255, k.R, k.G, k.B), hair, new Point(t.X + 15, t.Y + 13), 6.5, 6.5); d.DrawText(Say(LightField.Hex(k)), new Point(t.X + 28, t.Y + 5)); }
        }
        public void Enter() { if (!SetMo.Off) { Ui.Fade(sheet, 0, 1, 0, 140); if (modes.Visibility == Visibility.Visible) SetMo.Enter(modes, -10, 0); } }
    }

    class SnipWindow : Window
    {
        public readonly SnipView View; public IntPtr H; readonly Mon m;
        public SnipWindow(Mon mon, BitmapSource p, List<RECT> frames, bool main)
        {
            m = mon; double k = m.Scale; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false; Topmost = true; Background = Brushes.Black; Title = "Halo screenshot"; FontFamily = Ui.Font; Foreground = Ui.White; UseLayoutRounding = true; WindowStartupLocation = WindowStartupLocation.Manual; Left = m.Full.L / k; Top = m.Full.T / k; Width = m.Full.W / k; Height = m.Full.H / k; TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display); ToolTipService.SetInitialShowDelay(this, 500);
            View = new SnipView(p, k, frames.Where(f => f.R > m.Full.L && f.L < m.Full.R && f.B > m.Full.T && f.T < m.Full.B).Select(f => { var r = new Rect((f.L - m.Full.L) / k, (f.T - m.Full.T) / k, f.W / k, f.H / k); r.Intersect(new Rect(0, 0, m.Full.W / k, m.Full.H / k)); return r; }).Where(r => !r.IsEmpty).ToList(), main); Content = View;
            View.OnClose = Snip.Close; View.OnWindows = Snip.Windows; View.OnLater = Snip.Later; View.OnColour = s => { Snip.Close(); bool ok = Snip.ClipText(s); SnipNote.Say(m, ok ? s + " copied" : "The clipboard is in use", "Colour from the screen"); };
            View.OnDone = (b, what) => { Rect r = View.Sel; Snip.Close(); if (what == 2) Snip.Read(m, b); else if (what == 3) SnipPin.Put(m, b, m.Full.L + (int)Math.Round(r.X * k), m.Full.T + (int)Math.Round(r.Y * k)); else Snip.Finish(m, b, what == 0); };
            PreviewKeyDown += delegate(object s, KeyEventArgs e) { if (View.Key(e.Key == Key.System ? e.SystemKey : e.Key, Keyboard.Modifiers)) e.Handled = true; }; PreviewTextInput += delegate(object s, TextCompositionEventArgs e) { if (View.Text(e.Text)) e.Handled = true; };
        }
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk); [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id); bool esc;
        // While the picture is up, Escape is ours in every window: it also works when Windows did not give us the keyboard.
        public void Escape() { if (!esc) esc = RegisterHotKey(H, 1, 0, 0x1B); }
        IntPtr Hot(IntPtr h, int m, IntPtr w, IntPtr l, ref bool done) { if (m != 0x312) return IntPtr.Zero; done = true; Dispatcher.BeginInvoke(new Action(Snip.Close)); return IntPtr.Zero; }
        protected override void OnClosed(EventArgs e) { if (esc) { esc = false; UnregisterHotKey(H, 1); } base.OnClosed(e); }
        protected override void OnSourceInitialized(EventArgs e) { base.OnSourceInitialized(e); H = new WindowInteropHelper(this).Handle; HwndSource.FromHwnd(H).AddHook(Hot); N.ToolStyle(H, false, false); N.Attr(H, 33, 1); N.Attr(H, 3, 1); }   // square corners, no Windows animation
        public void Begin() { new WindowInteropHelper(this).EnsureHandle(); N.SetWindowPos(H, new IntPtr(-1), m.Full.L, m.Full.T, m.Full.W, m.Full.H, N.NOACTIVATE); Show(); N.SetWindowPos(H, new IntPtr(-1), m.Full.L, m.Full.T, m.Full.W, m.Full.H, N.NOACTIVATE); View.Enter(); }
    }

    // A picture that stays on top. Drag to move, wheel to resize, double-click to close.
    class SnipPin : Window
    {
        readonly double w, h; double k = 1;
        SnipPin(BitmapSource p, double s) { w = p.PixelWidth / s; h = p.PixelHeight / s; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false; Topmost = true; Background = Brushes.Black; Title = "Halo pin"; WindowStartupLocation = WindowStartupLocation.Manual; var i = new Image { Source = p, Stretch = Stretch.Fill }; RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality); Content = i; Width = w; Height = h; ToolTip = SetPaint.Tip("Drag to move, wheel to resize, double-click to close"); ToolTipService.SetInitialShowDelay(this, 900); Cursor = Cursors.SizeAll; }
        public static void Put(Mon m, BitmapSource p, int x, int y) { var t = new SnipPin(p, m.Scale); t.Left = x / m.Scale; t.Top = y / m.Scale; IntPtr hh = new WindowInteropHelper(t).EnsureHandle(); N.ToolStyle(hh, false, false); N.Attr(hh, 33, Themes.Corner); N.Attr(hh, 20, 1); N.SetWindowPos(hh, new IntPtr(-1), x, y, p.PixelWidth, p.PixelHeight, N.NOACTIVATE); t.Show(); if (!SetMo.Off) Ui.Fade((UIElement)t.Content, 0.35, 1, 0, 200); }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { if (e.ClickCount == 2) { Close(); return; } if (e.ButtonState == MouseButtonState.Pressed) DragMove(); }
        protected override void OnMouseWheel(MouseWheelEventArgs e) { double lo = Math.Min(1, 60 / Math.Min(w, h)), n = Ui.Clamp(k * (e.Delta > 0 ? 1.1 : 1 / 1.1), Math.Max(0.15, lo), 5), mx = Left + Width / 2, my = Top + Height / 2; k = n; Width = w * k; Height = h * k; Left = mx - Width / 2; Top = my - Height / 2; }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.Key == Key.Escape) Close(); } protected override void OnMouseRightButtonUp(MouseButtonEventArgs e) { Close(); }
    }

    // The small card afterwards.
    class SnipNote : GlassWindow
    {
        static SnipNote last; readonly DispatcherTimer end = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4.5) }; bool leaving;
        SnipNote(Mon m) : base(m) { }
        public static FrameworkElement Card(BitmapSource p, string title, string sub, string file, Action shut)
        {
            var words = Ui.Col(Ui.T(title, 13.5, null, true), Ui.T(sub, 12, Ui.Dim, false).At(0, 2, 0, 0)); words.VerticalAlignment = VerticalAlignment.Center; var d = new DockPanel { Margin = new Thickness(12), Background = Ui.Clear };
            if (p != null) { double k = Math.Min(1, Math.Min(96.0 / p.PixelWidth, 60.0 / p.PixelHeight)); BitmapSource small = new TransformedBitmap(p, new ScaleTransform(Math.Max(k, 1.0 / p.PixelWidth), Math.Max(k, 1.0 / p.PixelHeight))); small = new WriteableBitmap(small); small.Freeze(); var i = new Border { Width = Math.Max(24, small.PixelWidth), Height = Math.Max(24, small.PixelHeight), CornerRadius = new CornerRadius(6), Background = new ImageBrush(small) { Stretch = Stretch.UniformToFill }, BorderBrush = Ui.Line, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(i, System.Windows.Controls.Dock.Left); d.Children.Add(i); }
            if (file != null) { var b = SetTap.Glyph("\uE8B7", "Show the folder", () => { shut(); Files.Open(Path.GetDirectoryName(file)); }, 14); b.Focusable = false; b.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(b, System.Windows.Controls.Dock.Right); d.Children.Add(b); d.Cursor = Cursors.Hand; d.MouseLeftButtonUp += delegate { shut(); try { Process.Start(new ProcessStartInfo(file) { UseShellExecute = true }); } catch (System.ComponentModel.Win32Exception e) { Log.Write("open picture: " + e.Message); } }; } d.Children.Add(words); return d;
        }
        public static void Say(Mon m, string title, string sub) { Show(m, null, title, sub, null); }
        public static void Gone() { if (last != null) { last.end.Stop(); last.Close(); last = null; } }
        public static void Show(Mon m, BitmapSource p, string title, string sub, string file)
        {
            bool again = last != null && !last.leaving; Gone(); var n = new SnipNote(m); last = n; n.Content = Card(p, title, sub, file, n.Out); int w = (int)(340 * m.Scale), h = (int)((p == null ? 62 : 86) * m.Scale), gap = (int)(14 * m.Scale); n.Place(new RECT(m.Work.R - w - gap, m.Work.B - h - gap, m.Work.R - gap, m.Work.B - gap)); if (!again) n.Alpha = 0; n.Show(); if (!again) n.Fade(0, 1, 180, null);
            n.end.Tick += delegate { if (n.IsMouseOver) return; n.Out(); }; n.end.Start();
        }
        void Out() { if (leaving) return; leaving = true; end.Stop(); Fade(1, 0, 220, delegate { if (last == this) last = null; Close(); }); }
    }

    // Pictures and checks. Only used by --preview.
    static class SnipTest
    {
        static BitmapSource Scene()
        {
            var v = new DrawingVisual(); using (DrawingContext d = v.RenderOpen())
            {
                d.DrawRectangle(new LinearGradientBrush(Color.FromRgb(46, 60, 110), Color.FromRgb(190, 110, 90), 30), null, new Rect(0, 0, 1280, 800)); d.DrawRoundedRectangle(Brushes.White, null, new Rect(300, 170, 640, 420), 10, 10); d.DrawRectangle(Ui.B(255, 200, 30, 40), null, new Rect(20, 20, 10, 10));
                string[] l = { "Halo reads this line", "Order 4821 is ready", "secret password 9917", "The quick brown fox" }; for (int i = 0; i < l.Length; i++) d.DrawText(new FormattedText(l[i], CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 24, Brushes.Black), new Point(340, 210 + i * 80));
            } var b = new RenderTargetBitmap(1280, 800, 96, 96, PixelFormats.Pbgra32); b.Render(v); var f = new WriteableBitmap(new FormatConvertedBitmap(b, PixelFormats.Bgr32, null, 0)); f.Freeze(); return f;
        }
        static SnipView View(bool main) { var v = new SnipView(Scene(), 1, new List<Rect> { new Rect(300, 170, 640, 420) }, main); v.Measure(new Size(1280, 800)); v.Arrange(new Rect(0, 0, 1280, 800)); v.UpdateLayout(); return v; }
        static void Stroke(SnipView v, int tool, params Point[] p) { v.Use(tool); v.Down(p[0], 1); foreach (Point x in p.Skip(1)) v.Drag(x); v.Up(p[p.Length - 1]); }
        static void Fill(SnipView v)
        {
            v.Down(new Point(260, 140), 1); v.Drag(new Point(600, 400)); v.Drag(new Point(980, 620)); v.Up(new Point(980, 620)); Stroke(v, 6, new Point(335, 368), new Point(600, 410)); v.Ink = Color.FromRgb(61, 123, 255); Stroke(v, 4, new Point(332, 285), new Point(570, 332)); v.Ink = Color.FromRgb(255, 59, 48); Stroke(v, 3, new Point(800, 240), new Point(590, 300)); v.Ink = Color.FromRgb(255, 214, 10); Stroke(v, 2, new Point(340, 466), new Point(450, 467), new Point(560, 466));
            v.Ink = Color.FromRgb(166, 107, 255); Stroke(v, 7, new Point(320, 226), new Point(320, 226)); Stroke(v, 7, new Point(320, 306), new Point(320, 306)); v.Ink = Color.FromRgb(255, 59, 48); v.Use(5); v.Down(new Point(760, 200), 1); v.Text("Look here"); v.Key(Key.Enter, ModifierKeys.None); v.Use(3);
        }
        public static void Pictures()
        {
            var v = View(true); v.Drag(new Point(600, 300)); App.Shoot(v, 1280, 800, "snip-start"); v = View(true); Fill(v); App.Shoot(v, 1280, 800, "snip-draw"); v = View(true); v.Mode(true); v.Drag(new Point(338, 226)); App.Shoot(v, 1280, 800, "snip-colour"); v = View(true); v.Down(new Point(260, 140), 1); v.Drag(new Point(640, 480)); App.Shoot(v, 1280, 800, "snip-drag"); v = View(true); Fill(v); BitmapSource e = v.Export(); App.Shoot(new Border { Width = 340, Height = 86, CornerRadius = new CornerRadius(8), Background = Ui.B(225, 24, 26, 34), Child = SnipNote.Card(e, "Copied and saved", e.PixelWidth + " \u00D7 " + e.PixelHeight + ".  Click to open", "x", delegate { }) }, 380, 126, "snip-note");
        }
        public static void Check(string file, string dir)
        {
            var o = new StringBuilder(); int bad = 0; Action<string, bool> ok = (n, r) => { if (!r) bad++; o.AppendLine((r ? "ok    " : "FAIL  ") + n); }; Func<BitmapSource, int, int, Color> at = (b, x, y) => { var c = new byte[4]; b.CopyPixels(new Int32Rect(x, y, 1, 1), c, 4, 0); return Color.FromRgb(c[2], c[1], c[0]); };
            var v = View(true); v.Drag(new Point(600, 300)); v.Down(new Point(600, 300), 1); v.Up(new Point(600, 300)); ok("click takes the window", v.Has && v.Sel == new Rect(300, 170, 640, 420)); BitmapSource plain = v.Export(), scene = Scene(); ok("size", plain.PixelWidth == 640 && plain.PixelHeight == 420); ok("same pixels", at(plain, 45, 60) == at(scene, 345, 230) && at(plain, 0, 210) == at(scene, 300, 380));
            v.Down(new Point(940, 590), 1); v.Drag(new Point(900, 550)); v.Up(new Point(900, 550)); ok("corner resizes", v.Sel == new Rect(300, 170, 600, 380)); v.Down(new Point(600, 300), 1); v.Drag(new Point(620, 310)); v.Up(new Point(620, 310)); ok("inside moves", v.Sel == new Rect(320, 180, 600, 380)); v.Key(Key.Left, ModifierKeys.None); v.Key(Key.Down, ModifierKeys.Shift); ok("arrow keys", v.Sel == new Rect(319, 180, 600, 381)); v.Down(new Point(600, 300), 1); v.Drag(new Point(5000, 5000)); v.Up(new Point(5000, 5000)); ok("stays on the screen", v.Sel.Right <= 1280 && v.Sel.Bottom <= 800);
            v = View(true); Fill(v); ok("seven marks: " + v.Marks.Count, v.Marks.Count == 7 && v.Marks.Last().Text == "Look here" && !v.Marks.Last().Typing); BitmapSource e = v.Export(); ok("size with marks", e.PixelWidth == 720 && e.PixelHeight == 480); v.Key(Key.Z, ModifierKeys.Control); ok("undo", v.Marks.Count == 6); ok("steps count on", v.Marks.Where(m => m.Kind == 7).Select(m => m.No).SequenceEqual(new[] { 1, 2 }));
            int got = -1; v.OnDone = (b, w) => got = w; v.Key(Key.S, ModifierKeys.Control); ok("Ctrl+S saves", got == 1); v.Key(Key.Enter, ModifierKeys.None); ok("Enter copies", got == 0); v.Use(0); v.Key(Key.T, ModifierKeys.None); ok("T reads", got == 2); bool shut = false; v.OnClose = () => shut = true; v.Use(2); v.Key(Key.Escape, ModifierKeys.None); ok("Esc closes while drawing", shut); shut = false; v = View(true); v.OnClose = () => shut = true; v.Down(new Point(260, 140), 1); v.Drag(new Point(400, 300)); v.Key(Key.Escape, ModifierKeys.None); ok("Esc closes while selecting", shut); shut = false; v.Up(new Point(400, 300)); v.Use(5); v.Down(new Point(300, 200), 1); v.Text("a"); v.Key(Key.Escape, ModifierKeys.None); ok("Esc closes while typing", shut);
            string hex = ""; v = View(true); v.OnColour = s => hex = s; v.Mode(true); v.Down(new Point(25, 25), 1); ok("colour " + hex, hex == "#C81E28"); string words = null, hidden = null; Task.Run(async delegate { words = await Snip.Words(plain); hidden = await Snip.Words(e); }).Wait(20000); o.AppendLine("info  read: " + (words ?? "(no recognition)").Replace("\r\n", " / ")); ok("reads text", words != null && words.Contains("4821") && words.Contains("quick brown fox")); ok("hidden text stays hidden", hidden != null && !hidden.Contains("9917") && !hidden.Contains("password"));
            string f = Snip.Save(Snip.Png(e), dir), g = Snip.Save(Snip.Png(e), dir); ok("saves twice without overwriting", f != g && new FileInfo(f).Length > 2000); using (var s = File.OpenRead(f)) ok("file opens again", BitmapDecoder.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0].PixelWidth == 720); File.Delete(f); File.Delete(g);
            string did = ""; var down = new HashSet<int>(); var k = new KeyBrain { Do = (a, n) => did += a + ";", Mask = delegate { }, Spaces = () => 5 }; k.Held = x => down.Contains(x); ok("Print Screen", k.Key(0x2C, true, 100) && did == "snip;"); k.Key(0x2C, false, 120); did = ""; down.Add(0x12); ok("Alt+Print Screen stays with Windows", !k.Key(0x2C, true, 2000) && did == ""); k.Key(0x2C, false, 2020); down.Clear(); down.Add(0x5B); down.Add(0x10); ok("Win+Shift+S", k.Key(0x53, true, 4000) && did == "snip;"); k.Key(0x53, false, 4020); down.Remove(0x10); did = ""; ok("Win+S opens the search", k.Key(0x53, true, 6000) && did == "launcher;");
            o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); File.WriteAllText(file, o.ToString());
        }
    }
}

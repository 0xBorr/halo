using System; using System.Collections.Generic; using System.Linq; using System.Windows; using System.Windows.Controls; using System.Windows.Input; using System.Windows.Media; using System.Windows.Media.Imaging; using System.Windows.Threading; using Edge = System.Windows.Controls.Dock;
namespace Halo
{
    // A little desktop in the colours of a theme.
    class ThemePicture : FrameworkElement
    {
        readonly Theme t; public ThemePicture(Theme x) { t = x; Height = 62; }
        protected override void OnRender(DrawingContext d)
        {
            Color tint, acc; Themes.Read(t.Tint, out tint); Themes.Read(t.Accent, out acc); double w = ActualWidth, h = ActualHeight, r = t.Corners == 0 ? 0 : t.Corners == 1 ? 2.5 : 5; Color a = Themes.Over(acc, 0.42, tint), b = Themes.Over(acc, 0.14, tint); var back = new LinearGradientBrush(a, b, 60);
            d.PushClip(new RectangleGeometry(new Rect(0, 0, w, h), 6, 6)); d.DrawRectangle(back, null, new Rect(0, 0, w, h)); Brush pane = new SolidColorBrush(Color.FromArgb((byte)(255 * Themes.Solid(0.8, tint, t.Glass)), tint.R, tint.G, tint.B)), mark = new SolidColorBrush(acc), line = new SolidColorBrush(Color.FromArgb(150, 255, 255, 255)), dim = new SolidColorBrush(Color.FromArgb(70, 255, 255, 255));
            d.DrawRectangle(pane, null, new Rect(0, 0, w, 8)); d.DrawEllipse(mark, null, new Point(7, 4), 1.8, 1.8); d.DrawRectangle(line, null, new Rect(w - 22, 3.2, 16, 1.6)); double x = Math.Round(w * 0.2), pw = Math.Round(w * 0.6); d.DrawRoundedRectangle(pane, null, new Rect(x, 15, pw, 27), r, r); d.DrawRectangle(line, null, new Rect(x + 7, 21, pw * 0.4, 2)); d.DrawRectangle(dim, null, new Rect(x + 7, 27, pw * 0.62, 2)); d.DrawRoundedRectangle(mark, null, new Rect(x + 7, 33, pw * 0.3, 3), 1.5, 1.5);
            double dw = 58, dx = Math.Round((w - dw) / 2); d.DrawRoundedRectangle(pane, null, new Rect(dx, h - 14, dw, 11), Math.Min(r, 4), Math.Min(r, 4)); for (int i = 0; i < 5; i++) d.DrawRoundedRectangle(i == 1 ? mark : dim, null, new Rect(dx + 5 + i * 10, h - 11.5, 6, 6), 1.6, 1.6); d.Pop();
        }
    }

    // Pick a colour by pointing: every colour from left to right, a second choice from top to bottom.
    class ColourField : FrameworkElement
    {
        readonly Func<double, double, Color> at; readonly Action<Color, bool> set; readonly WriteableBitmap map; double x, y; bool drag;
        public ColourField(Func<double, double, Color> f, Color now, Action<Color, bool> s)   // s: the colour, and true when the mouse lets go
        {
            at = f; set = s; Height = 84; Cursor = Cursors.Cross; Focusable = true; FocusVisualStyle = null; const int w = 120, h = 24; map = new WriteableBitmap(w, h, 96, 96, PixelFormats.Bgra32, null); var d = new byte[w * h * 4]; for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) { Color c = f(i / (w - 1.0), j / (h - 1.0)); int k = (j * w + i) * 4; d[k] = c.B; d[k + 1] = c.G; d[k + 2] = c.R; d[k + 3] = 255; } map.WritePixels(new Int32Rect(0, 0, w, h), d, w * 4, 0); map.Freeze(); Place(now);
        }
        public void Place(Color now) { double best = 1e9; for (int j = 0; j <= 20; j++) for (int i = 0; i <= 72; i++) { Color c = at(i / 72.0, j / 20.0); double e = Math.Pow(c.R - now.R, 2) + Math.Pow(c.G - now.G, 2) + Math.Pow(c.B - now.B, 2); if (e < best) { best = e; x = i / 72.0; y = j / 20.0; } } InvalidateVisual(); }
        protected override void OnRender(DrawingContext d)
        {
            var r = new Rect(0, 0, ActualWidth, ActualHeight); d.PushClip(new RectangleGeometry(r, 8, 8)); d.DrawImage(map, r); d.Pop(); d.DrawRoundedRectangle(null, new Pen(Ui.Line, 1), new Rect(0.5, 0.5, Math.Max(0, r.Width - 1), r.Height - 1), 8, 8); var p = new Point(8 + x * (r.Width - 16), 8 + y * (r.Height - 16)); d.DrawEllipse(new SolidColorBrush(at(x, y)), new Pen(Brushes.White, 2), p, 7, 7); d.DrawEllipse(null, new Pen(Ui.B(120, 0, 0, 0), 1), p, 8.5, 8.5);
        }
        void Go(MouseEventArgs e, bool end) { Point p = e.GetPosition(this); x = Ui.Clamp((p.X - 8) / Math.Max(1, ActualWidth - 16), 0, 1); y = Ui.Clamp((p.Y - 8) / Math.Max(1, ActualHeight - 16), 0, 1); InvalidateVisual(); set(at(x, y), end); }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { e.Handled = true; Focus(); drag = CaptureMouse(); Go(e, false); }
        protected override void OnMouseMove(MouseEventArgs e) { if (drag) Go(e, false); }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (!drag) return; e.Handled = true; drag = false; ReleaseMouseCapture(); Go(e, true); }
        protected override void OnLostMouseCapture(MouseEventArgs e) { if (drag) { drag = false; set(at(x, y), true); } }
        protected override void OnKeyDown(KeyEventArgs e) { double dx = e.Key == Key.Right ? 1 : e.Key == Key.Left ? -1 : 0, dy = e.Key == Key.Down ? 1 : e.Key == Key.Up ? -1 : 0; if (dx == 0 && dy == 0) return; e.Handled = true; x = Ui.Clamp(x + dx / 72, 0, 1); y = Ui.Clamp(y + dy / 20, 0, 1); InvalidateVisual(); set(at(x, y), true); }
    }

    static partial class SetPages
    {
        internal static Color AccentAt(double x, double y) { return y > 0.96 ? Themes.FitAccent(Themes.Hsl(0, 0, 0.55 + 0.42 * x)) : Themes.FitAccent(Themes.Hsl(x * 359, 0.95 - 0.35 * y, 0.62 + 0.28 * y)); }   // the lowest line: greys
        internal static Color TintAt(double x, double y) { return Themes.FitTint(Themes.Hsl(x * 359, 0.55 * (1 - y), 0.115 - 0.03 * y)); }
        static void LookCards(SetPage p)
        {
            Action save = p.View.Save; p.Section("Ready made"); var grid = new SetTiles { Least = 112, Gap = 8 }; string now = Themes.Current; SetLine head = new SetLine("\uE790", "Theme", "Only the colours and the glass. For where things stand, see Style", null);
            var rest = new SetTiles { Least = 112, Gap = 8 }; int nth = 0;
            foreach (Theme x in Themes.All())
            {
                Theme t = x; var name = Ui.T(t.Name, 12, null, false).At(2, 7, 0, 0); FrameworkElement foot = name; if (t.Own) { var cross = new SetTap(SetPaint.Icon("\uE711", 8, Ui.Dim), delegate { Themes.Forget(t.Id); p.View.Again(); }, 1, 40) { Width = 20, Height = 18, CornerRadius = new CornerRadius(9), Margin = new Thickness(0, 6, 0, 0), ToolTip = SetPaint.Tip("Remove") }; var dp = new DockPanel(); DockPanel.SetDock(cross, Edge.Right); dp.Children.Add(cross); dp.Children.Add(name); foot = dp; }
                var b = new Border { Child = Ui.Col(new ThemePicture(t), foot), BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(9), Padding = new Thickness(5, 5, 5, 6), Background = Ui.Clear, BorderBrush = t.Id == now ? (Brush)SetPaint.Accent : Ui.Faint };
                (++nth <= 12 || t.Own || t.Id == now || t.Id == "wallpaper" ? grid : rest).Children.Add(new SetTap(b, delegate { if (t.Id == "wallpaper") head.Say("Looking at your wallpaper\u2026"); Themes.Apply(t.Id, delegate { if (!p.Dead) p.View.Again(); }); }, 1, 14) { CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(0), Pushes = false });
            }
            SetField keep = null; keep = new SetField("", "Give it a name", null, s => { if (Themes.Keep(s)) p.View.Again(); }, false) { Width = 200 };
            p.Card(head, new Border { Child = grid, Padding = new Thickness(16, 2, 16, 16), Tag = "joined" }, new SetFold("\uE790", "More colours", rest.Children.Count + " others", new UIElement[] { new Border { Child = rest, Padding = new Thickness(16, 8, 16, 14) } }), new SetLine("\uE74E", "Save this look", "Your colours and corners as a theme of your own. Press Enter", keep));

            p.Section("Your own mix"); Color acc = Ui.Accent, tint; Themes.Read(K.Theme.Tint, out tint); SetField hex = null; ColourField pick = null; Action fresh = null; var sw = Swatches(save, () => { hex.Box.Text = K.Accent; pick.Place(Ui.Accent); }, out fresh);
            Action<Color, bool> paint = (c, end) => { K.Accent = Themes.Hex(c); SetPaint.Glide(); fresh(); if (hex != null) hex.Box.Text = K.Accent; if (end) { save(); Themes.Paint(true); } }; pick = new ColourField(AccentAt, acc, paint);
            hex = new SetField(K.Accent, "#8AB4FF", null, s => { Color c; if (Themes.Read(s, out c)) { c = Themes.FitAccent(c); pick.Place(c); paint(c, true); } else hex.Box.Text = K.Accent; }, true) { Width = 96 };
            var line = new SetLine("\uE2B1", "Accent colour", "Marks, sliders and the window you work in", null);
            p.Card(line, new Border { Child = sw, Padding = new Thickness(46, 0, 16, 12), Tag = "joined" }, new SetLine("\uEF3C", "Any colour", "Point at one, or type its code. Very dark ones are made a little lighter, so you can read what is on them", hex), new Border { Child = pick, Padding = new Thickness(52, 0, 16, 16), Tag = "joined" });
            var glass = new ColourField(TintAt, tint, (c, end) => { K.Theme.Tint = Themes.Hex(c); Themes.Paint(false); if (end) { save(); Themes.Paint(true); } });
            p.Card(new SetLine("\uE771", "Panel colour", "The glass of the bar, the dock and every panel", SetTap.Button("Back to normal", delegate { K.Theme.Tint = Themes.Plain; save(); Themes.Paint(true); p.View.Again(); }, 0)), new Border { Child = glass, Padding = new Thickness(52, 0, 16, 16), Tag = "joined" },
                p.Slide("\uE7B3", "Glass", "How much of your wallpaper shines through. It never gets so clear that text is hard to read", 0, 100, 5, 100 - K.Theme.Glass, v => (int)v == 50 ? "Normal" : (int)v == 0 ? "Solid" : (int)v + "%", v => { K.Theme.Glass = 100 - (int)v; Themes.Paint(false); }, delegate { save(); }),
                new SetLine("\uE8A3", "Corners", "Of Halo\u2019s own panels and windows", new SetPick(new[] { "Square", "Small", "Round" }, K.Theme.Corners, n => { K.Theme.Corners = n; save(); Themes.Paint(true); })));
        }
        static FrameworkElement Swatches(Action save, Action told, out Action fresh)
        {
            var rings = new List<Border>(); var row = new WrapPanel(); Action mark = delegate { for (int i = 0; i < rings.Count; i++) { bool on = string.Equals(Themes.Accents[i], K.Accent, StringComparison.OrdinalIgnoreCase); SetMo.To(rings[i], UIElement.OpacityProperty, on ? 1 : 0, 180, false); var s = (ScaleTransform)rings[i].RenderTransform; SetMo.To(s, ScaleTransform.ScaleXProperty, on ? 1 : 0.7, 280, on); SetMo.To(s, ScaleTransform.ScaleYProperty, on ? 1 : 0.7, 280, on); } };
            for (int i = 0; i < Themes.Accents.Length; i++)
            {
                string code = Themes.Accents[i]; Color c; Themes.Read(code, out c); var ring = new Border { BorderBrush = Ui.B(230, c.R, c.G, c.B), BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(12), RenderTransform = new ScaleTransform(0.7, 0.7), RenderTransformOrigin = new Point(0.5, 0.5), Opacity = 0 }; rings.Add(ring);
                var g = new Grid { Width = 24, Height = 24 }; g.Children.Add(new System.Windows.Shapes.Ellipse { Width = 16, Height = 16, Fill = Ui.B(255, c.R, c.G, c.B) }); g.Children.Add(ring);
                row.Children.Add(new SetTap(g, delegate { if (string.Equals(K.Accent, code, StringComparison.OrdinalIgnoreCase)) return; K.Accent = code; save(); mark(); told(); Themes.Paint(true); }, 1, 1) { Padding = new Thickness(2), CornerRadius = new CornerRadius(15), ToolTip = SetPaint.Tip(Themes.AccentNames[i]) });
            }
            mark(); fresh = mark; return row;
        }
    }
}

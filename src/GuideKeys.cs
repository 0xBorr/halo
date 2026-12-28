using System; using System.Collections.Generic; using System.Linq; using System.Windows; using System.Windows.Controls; using System.Windows.Media; using System.Windows.Media.Animation; using System.Windows.Shapes;
namespace Halo
{
    // Films made of ordinary WPF animations: a list of moments, played again and again.
    static class Loop
    {
        public static void Play(IAnimatable o, DependencyProperty p, double total, params double[] at)   // seconds, value, seconds, value ...
        {
            if (SetMo.Off) return; var k = new DoubleAnimationUsingKeyFrames { Duration = Ui.Ms((int)(total * 1000)), RepeatBehavior = RepeatBehavior.Forever }; Timeline.SetDesiredFrameRate(k, 60);
            for (int i = 0; i < at.Length; i += 2) k.KeyFrames.Add(new SplineDoubleKeyFrame(at[i + 1], KeyTime.FromTimeSpan(TimeSpan.FromSeconds(at[i])), new KeySpline(0.35, 0, 0.15, 1))); o.BeginAnimation(p, k);
        }
    }

    // A keyboard that shows which keys to press and how: the first keys go down and stay, the last one taps. A key you really press lights up white.
    class KeyBoard : Canvas
    {
        class Cap { public string Name; public Rect At; public Border Box; public Border Wave; public SolidColorBrush Back; public TextBlock Text; public bool Down; }
        const double Units = 15; static readonly List<KeyValuePair<string, Rect>> plan = Plan(); readonly double unit; readonly List<Cap> caps = new List<Cap>();
        public KeyBoard(double width) { unit = width / Units; Width = width; Height = Math.Round(unit * 5.72); Children.Add(new Plate(this)); IsHitTestVisible = false; }
        static List<KeyValuePair<string, Rect>> Plan()
        {
            var l = new List<KeyValuePair<string, Rect>>(); double y = 0, x = 0; Action<string, double> k = (n, w) => { l.Add(new KeyValuePair<string, Rect>(n, new Rect(x, y, w, y == 0 ? 0.72 : 1))); x += w; };
            k("Esc", 1); for (int i = 1; i < 13; i++) k("F" + i, 1); k("Print Screen", 1); k("Pause", 1); y = 0.72; x = 0; k("`", 1); foreach (char c in "1234567890-=") k(c.ToString(), 1); k("Back", 2); y += 1; x = 0; k("Tab", 1.5); foreach (char c in "QWERTYUIOP[]") k(c.ToString(), 1); k("\\", 1.5);
            y += 1; x = 0; k("Caps", 1.75); foreach (char c in "ASDFGHJKL;'") k(c.ToString(), 1); k("Enter", 2.25); y += 1; x = 0; k("Shift", 2.25); foreach (char c in "ZXCVBNM,./") k(c.ToString(), 1); k("Shift2", 2.75);
            y += 1; x = 0; k("Ctrl", 1.25); k("Win", 1.25); k("Alt", 1.25); k("Space", 5.75); k("Alt2", 1.25); k("Ctrl2", 1.25); k("\uE76B", 1); l.Add(new KeyValuePair<string, Rect>("\uE70E", new Rect(x, y, 1, 0.5))); l.Add(new KeyValuePair<string, Rect>("\uE70D", new Rect(x, y + 0.5, 1, 0.5))); x += 1; k("\uE76C", 1); return l;
        }
        static string Face(string n) { switch (n) { case "Shift2": return "Shift"; case "Alt2": return "Alt"; case "Ctrl2": return "Ctrl"; case "Print Screen": return "Prt"; case "Pause": return "Pau"; case "Back": return "\uE750"; case "Space": return ""; } return n; }
        Rect On(Rect r) { double g = Math.Max(1.2, unit * 0.075); return new Rect(r.X * unit + g, r.Y * unit + g, Math.Max(1, r.Width * unit - 2 * g), Math.Max(1, r.Height * unit - 2 * g)); }
        // "Win|Shift|S", "Win|1 - 9", "Win|Arrows": the names that the guide uses. What is not on a keyboard, such as a drag, is left out.
        internal static List<string> Names(string keys)
        {
            var l = new List<string>(); foreach (string k in (keys ?? "").Split('|')) { if (k == "Arrows") l.AddRange(new[] { "\uE76B", "\uE70E", "\uE70D", "\uE76C" }); else if (k == "1 - 9") l.AddRange("123456789".Select(c => c.ToString())); else if (plan.Any(p => p.Key == k) && !l.Contains(k)) l.Add(k); } return l;
        }
        public static int Code(string n)
        {
            switch (n) { case "Win": return 0x5B; case "Alt": return 0x12; case "Ctrl": return 0x11; case "Shift": return 0x10; case "Tab": return 9; case "Esc": return 0x1B; case "Enter": return 13; case "Space": return 32; case "\uE76B": return 0x25; case "\uE70E": return 0x26; case "\uE76C": return 0x27; case "\uE70D": return 0x28; case "Print Screen": return 0x2C; case "Pause": return 0x13; }
            if (n.Length == 1 && (n[0] >= 'A' && n[0] <= 'Z' || n[0] >= '0' && n[0] <= '9')) return n[0]; int f; return n.Length > 1 && n[0] == 'F' && int.TryParse(n.Substring(1), out f) ? 0x6F + f : 0;
        }
        public IEnumerable<string> Lit { get { return caps.Select(c => c.Name); } }
        // How: "tap" together (the first ones are held), "type" one after another.
        public void Show(string keys, string how)
        {
            foreach (Cap c in caps) { Children.Remove(c.Wave); Children.Remove(c.Box); } caps.Clear(); List<string> l = Names(keys);
            for (int i = 0; i < l.Count; i++)
            {
                string n = l[i]; Rect r = On(plan.First(p => p.Key == n).Value); var c = new Cap { Name = n, At = r, Back = new SolidColorBrush(SetPaint.Accent.Color) }; double round = Math.Min(6, r.Height * 0.24); var move = new TranslateTransform(); var size = new ScaleTransform(1, 1); var both = new TransformGroup(); both.Children.Add(size); both.Children.Add(move);
                c.Text = Label(Face(n), Math.Min(12, unit * 0.44), SetPaint.Ink, true); UIElement face = n == "Win" ? (UIElement)Four(unit * 0.42, SetPaint.Ink) : c.Text; c.Box = new Border { Width = r.Width, Height = r.Height, CornerRadius = new CornerRadius(round), Background = c.Back, Child = face, RenderTransform = both, RenderTransformOrigin = new Point(0.5, 0.5) };
                c.Wave = new Border { Width = r.Width, Height = r.Height, CornerRadius = new CornerRadius(round), BorderBrush = SetPaint.Accent, BorderThickness = new Thickness(2), Opacity = 0, RenderTransformOrigin = new Point(0.5, 0.5) }; var wave = new ScaleTransform(1, 1); c.Wave.RenderTransform = wave; SetLeft(c.Box, r.X); SetTop(c.Box, r.Y); SetLeft(c.Wave, r.X); SetTop(c.Wave, r.Y); Children.Add(c.Wave); Children.Add(c.Box); caps.Add(c); if (SetMo.Off) continue;
                bool many = l.Count > 4 && how != "type"; bool last = i == l.Count - 1; double total = how == "type" ? 0.6 + l.Count * 0.34 + 1 : 2.6, down = how == "type" ? 0.5 + i * 0.34 : many ? 0.5 + i * 0.13 : last ? 0.55 + 0.24 * i : 0.4 + 0.2 * i, up = how == "type" ? down + 0.2 : many ? down + 0.25 : last ? down + 0.3 : 0.4 + 0.24 * l.Count + 0.85;
                Loop.Play(size, ScaleTransform.ScaleXProperty, total, 0, 1, down, 1, down + 0.1, 0.9, up, 0.9, up + 0.16, 1, total, 1); Loop.Play(size, ScaleTransform.ScaleYProperty, total, 0, 1, down, 1, down + 0.1, 0.86, up, 0.86, up + 0.16, 1, total, 1); Loop.Play(move, TranslateTransform.YProperty, total, 0, 0, down, 0, down + 0.1, 1.6, up, 1.6, up + 0.16, 0, total, 0);
                double far = 1 + unit * 0.75 / r.Width, tall = 1 + unit * 0.75 / r.Height; Loop.Play(wave, ScaleTransform.ScaleXProperty, total, 0, 1, down + 0.05, 1, down + 0.6, far, total, far); Loop.Play(wave, ScaleTransform.ScaleYProperty, total, 0, 1, down + 0.05, 1, down + 0.6, tall, total, tall); Loop.Play(c.Wave, OpacityProperty, total, 0, 0, down + 0.04, 0, down + 0.06, 0.9, down + 0.62, 0, total, 0);
            }
        }
        // The real key: white while you hold it.
        public void Press(string name, bool down)
        {
            foreach (Cap c in caps) if (c.Name == name && c.Down != down) { c.Down = down; SetMo.Tint(c.Back, down ? Colors.White : SetPaint.Accent.Color, down ? 50 : 260); }
        }
        internal static TextBlock Label(string s, double size, Brush b, bool bold) { bool glyph = s.Length == 1 && s[0] >= '\uE000'; var t = Ui.T(s, glyph ? size * 0.8 : size, b, bold && !glyph); if (glyph) t.FontFamily = Ui.Icons; t.HorizontalAlignment = HorizontalAlignment.Center; t.TextTrimming = TextTrimming.None; return t; }
        static FrameworkElement Four(double s, Brush b) { var g = new Canvas { Width = s, Height = s, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; double h = s * 0.46; for (int i = 0; i < 4; i++) { var r = new Rectangle { Width = h, Height = h, Fill = b, RadiusX = 0.6, RadiusY = 0.6 }; SetLeft(r, i % 2 * (s - h)); SetTop(r, i / 2 * (s - h)); g.Children.Add(r); } return g; }
        // All the other keys, drawn once.
        class Plate : FrameworkElement
        {
            readonly KeyBoard k; public Plate(KeyBoard b) { k = b; Width = b.Width; Height = b.Height; }
            protected override void OnRender(DrawingContext d)
            {
                Brush key = Ui.B(24, 255, 255, 255), ink = Ui.B(105, 255, 255, 255), low = Ui.B(60, 0, 0, 0); foreach (var p in plan)
                {
                    Rect r = k.On(p.Value); double q = Math.Min(6, r.Height * 0.24); d.DrawRoundedRectangle(low, null, new Rect(r.X, r.Y + 1.4, r.Width, r.Height), q, q); d.DrawRoundedRectangle(key, null, r, q, q); if (p.Key == "Win") { double s = k.unit * 0.36, h = s * 0.46; for (int i = 0; i < 4; i++) d.DrawRectangle(ink, null, new Rect(r.X + (r.Width - s) / 2 + i % 2 * (s - h), r.Y + (r.Height - s) / 2 + i / 2 * (s - h), h, h)); continue; }
                    string t = Face(p.Key); if (t == "") continue; bool glyph = t[0] >= '\uE000'; var f = new FormattedText(t, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(glyph ? Ui.Icons : Ui.Font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), Math.Max(6, k.unit * (t.Length > 2 ? 0.31 : glyph ? 0.3 : 0.38)), ink); if (f.Width < r.Width && f.Height < r.Height + 6) d.DrawText(f, new Point(r.X + (r.Width - f.Width) / 2, r.Y + (r.Height - f.Height) / 2));
                }
            }
        }
    }

    // A small film of what to do with the mouse: "dock", "clock" or "drag". At the right stands the mouse itself; its left button lights up when it is pressed.
    class MouseShow : Canvas
    {
        const double T = 3.4; readonly double w, h, sw; readonly TranslateTransform hand = new TranslateTransform(); static Brush Pane { get { return Ui.B(255, 34, 37, 48); } }
        static Border Box(Canvas c, double x, double y, double a, double b, Brush f, double r) { var e = new Border { Width = a, Height = b, Background = f, CornerRadius = new CornerRadius(r), RenderTransformOrigin = new Point(0.5, 0.5) }; SetLeft(e, x); SetTop(e, y); c.Children.Add(e); return e; }
        public MouseShow(string what, double width, double height)
        {
            w = width; h = height; Width = w; Height = h; IsHitTestVisible = false; sw = Math.Min(w - 92, h * 1.75); double x0 = (w - sw - 84) / 2; var screen = new Canvas { Width = sw, Height = h - 6, ClipToBounds = true }; Color a = SetPaint.Accent.Color; var sky = new LinearGradientBrush(Color.FromArgb(95, a.R, a.G, a.B), Color.FromArgb(26, a.R, a.G, a.B), 60);
            var frame = new Border { Width = sw, Height = h - 6, CornerRadius = new CornerRadius(9), Background = sky, BorderBrush = Ui.B(60, 255, 255, 255), BorderThickness = new Thickness(1.5), Child = screen }; SetLeft(frame, x0); SetTop(frame, 0); Children.Add(frame); double H = h - 9, cx = sw / 2;
            Box(screen, 5, 5, sw - 13, 11, Pane, 3); Border clock = Box(screen, cx - 17, 7.5, 31, 6, Ui.B(120, 255, 255, 255), 2); for (int i = 0; i < 3; i++) Box(screen, 10 + i * 7, 8.5, 4, 4, Ui.B((byte)(i == 0 ? 190 : 70), 255, 255, 255), 2);
            Action<Canvas, double, double> dock = (c, x, y) => { Box(c, x - 52, y, 104, 18, Pane, 5); for (int i = 0; i < 6; i++) Box(c, x - 45 + i * 15.6, y + 4, 10, 10, i == 2 ? (Brush)SetPaint.Accent : Ui.B(80, 255, 255, 255), 2.6); }; Func<double, double, double, double, Border> win = (x, y, p, q) => { var b = new Border { Width = p, Height = q, Background = Pane, CornerRadius = new CornerRadius(5), BorderBrush = Ui.B(70, 255, 255, 255), BorderThickness = new Thickness(1) }; var g = new Canvas(); for (int i = 0; i < 3; i++) Box(g, p - 24 + i * 6.5, 5, 3.4, 3.4, Ui.B(120, 255, 255, 255), 1.7); for (int i = 0; i < 4; i++) Box(g, 8, 16 + i * 8, (p - 20) * (i % 2 == 0 ? 0.8 : 0.55), 3, Ui.B(46, 255, 255, 255), 1.5); b.Child = g; SetLeft(b, x); SetTop(b, y); screen.Children.Add(b); return b; };
            var left = new SolidColorBrush(SetPaint.Accent.Color); bool click = what != "dock"; double[] go;
            if (what == "dock")
            {
                win(cx - 58, 30, 116, H * 0.46); var c = new Canvas { Width = sw, Height = 30 }; dock(c, cx, 4); SetTop(c, H - 29); var up = new TranslateTransform(); c.RenderTransform = up; screen.Children.Add(c); Loop.Play(up, TranslateTransform.YProperty, T, 0, 32, 1.15, 32, 1.6, 0, 2.9, 0, 3.25, 32, T, 32);
                go = new[] { cx + 46, H * 0.42, cx + 8, H - 12 }; Loop.Play(hand, TranslateTransform.XProperty, T, 0, go[0], 0.3, go[0], 1.15, go[2], 2.7, go[2] - 14, T, go[0]); Loop.Play(hand, TranslateTransform.YProperty, T, 0, go[1], 0.3, go[1], 1.15, go[3], 2.7, go[3], T, go[1]);
            }
            else if (what == "clock")
            {
                clock.Background = SetPaint.Accent; var card = Box(screen, cx - 43, 22, 83, H * 0.62, Pane, 6); card.BorderBrush = Ui.B(70, 255, 255, 255); card.BorderThickness = new Thickness(1); var g = new Canvas(); card.Child = g; for (int i = 0; i < 28; i++) Box(g, 8 + i % 7 * 9.6, 10 + i / 7 * 11, 5, 5, i == 17 ? (Brush)SetPaint.Accent : Ui.B(70, 255, 255, 255), 2.5);
                var size = new ScaleTransform(1, 1); card.RenderTransform = size; card.RenderTransformOrigin = new Point(0.5, 0); Loop.Play(card, OpacityProperty, T, 0, 0, 1.4, 0, 1.6, 1, 2.95, 1, 3.2, 0, T, 0); Loop.Play(size, ScaleTransform.ScaleYProperty, T, 0, 0.7, 1.4, 0.7, 1.8, 1, T, 1);
                go = new[] { cx - 70, H * 0.7, cx + 1, 11 }; Loop.Play(hand, TranslateTransform.XProperty, T, 0, go[0], 0.3, go[0], 1.1, go[2], 2.9, go[2], T, go[0]); Loop.Play(hand, TranslateTransform.YProperty, T, 0, go[1], 0.3, go[1], 1.1, go[3], 2.9, go[3], T, go[1]);
            }
            else
            {
                double ww = sw * 0.42, wh = H * 0.42, wx = cx - ww / 2 + 6, wy = H * 0.5; Border board = Box(screen, cx - 46, 20, 92, 24, Pane, 5); var g = new Canvas(); board.Child = g; board.BorderBrush = Ui.B(70, 255, 255, 255); board.BorderThickness = new Thickness(1); Box(g, 6, 5, 17, 12, SetPaint.Accent, 2); Box(g, 25, 5, 17, 12, Ui.B(60, 255, 255, 255), 2); Box(g, 49, 5, 11, 12, Ui.B(60, 255, 255, 255), 2); Box(g, 62, 5, 11, 12, Ui.B(60, 255, 255, 255), 2); Box(g, 75, 5, 11, 12, Ui.B(60, 255, 255, 255), 2);
                Color s = SetPaint.Accent.Color; Border place = Box(screen, 6, 21, sw / 2 - 11, H - 27, new SolidColorBrush(Color.FromArgb(80, s.R, s.G, s.B)), 5); place.BorderBrush = SetPaint.Accent; place.BorderThickness = new Thickness(1.5); Panel.SetZIndex(board, 2); Border b = win(wx, wy, ww, wh); var at = new TranslateTransform(); b.RenderTransform = at; go = new[] { wx + ww * 0.4, wy + 6, cx - 32, 32 }; double dx = go[2] - go[0], dy = go[3] - go[1];
                Loop.Play(hand, TranslateTransform.XProperty, T, 0, go[0] + 24, 0.5, go[0], 0.8, go[0], 1.7, go[2], 2.4, go[2], T, go[0] + 24); Loop.Play(hand, TranslateTransform.YProperty, T, 0, go[1] + 26, 0.5, go[1], 0.8, go[1], 1.7, go[3], 2.4, go[3], T, go[1] + 26); Loop.Play(at, TranslateTransform.XProperty, T, 0, 0, 0.8, 0, 1.7, dx, 2.4, dx, 2.5, dx, 2.95, 0, T, 0); Loop.Play(at, TranslateTransform.YProperty, T, 0, 0, 0.8, 0, 1.7, dy, 2.4, dy, 2.95, 0, T, 0);
                Loop.Play(place, OpacityProperty, T, 0, 0, 1.6, 0, 1.85, 1, 2.45, 1, 2.8, 0, T, 0); Loop.Play(board, OpacityProperty, T, 0, 0, 1.2, 0, 1.45, 1, 2.45, 1, 2.7, 0, T, 0); if (SetMo.Off) { at.X = dx * 0.55; at.Y = dy * 0.5; }
            }
            hand.X = go[2]; hand.Y = go[3]; if (what == "drag" && SetMo.Off) { hand.X = go[0] + (go[2] - go[0]) * 0.55; hand.Y = go[1] + (go[3] - go[1]) * 0.5; }
            if (click) { var ring = new Ellipse { Width = 20, Height = 20, Stroke = SetPaint.Accent, StrokeThickness = 2, Opacity = 0, RenderTransformOrigin = new Point(0.5, 0.5) }; var rs = new ScaleTransform(1, 1); ring.RenderTransform = rs; SetLeft(ring, go[what == "drag" ? 0 : 2] - 10); SetTop(ring, go[what == "drag" ? 1 : 3] - 10); screen.Children.Add(ring); double t0 = what == "drag" ? 0.7 : 1.25; Panel.SetZIndex(ring, 4); Loop.Play(rs, ScaleTransform.ScaleXProperty, T, 0, 0.3, t0, 0.3, t0 + 0.5, 1.5, T, 1.5); Loop.Play(rs, ScaleTransform.ScaleYProperty, T, 0, 0.3, t0, 0.3, t0 + 0.5, 1.5, T, 1.5); Loop.Play(ring, OpacityProperty, T, 0, 0, t0, 0, t0 + 0.02, 1, t0 + 0.5, 0, T, 0); }
            var arrow = new Path { Data = Geometry.Parse("M0,0 L0,15 L3.6,11.6 L6.2,17.4 L8.8,16.2 L6.2,10.6 L11,10.4 Z"), Fill = Brushes.White, Stroke = Ui.B(200, 0, 0, 0), StrokeThickness = 0.9, RenderTransform = hand }; Panel.SetZIndex(arrow, 5); screen.Children.Add(arrow);
            // the mouse beside it
            double mx = x0 + sw + 26, my = h / 2 - 43; var body = Box(this, mx, my, 54, 82, Ui.B(26, 255, 255, 255), 27); body.BorderBrush = Ui.B(90, 255, 255, 255); body.BorderThickness = new Thickness(1.5); var leftKey = new Path { Data = Geometry.Parse("M 26,3 L 26,34 L 3,34 L 3,27 A 24,24 0 0 1 26,3 Z"), Fill = left, Opacity = click ? 1 : 0 }; SetLeft(leftKey, mx); SetTop(leftKey, my); Children.Add(leftKey); Box(this, mx + 24.5, my + 12, 5, 14, Ui.B(170, 255, 255, 255), 2.5);
            var line = new Line { X1 = mx + 3, X2 = mx + 51, Y1 = my + 34.5, Y2 = my + 34.5, Stroke = Ui.B(70, 255, 255, 255), StrokeThickness = 1.2 }; Children.Add(line); if (what == "clock") Loop.Play(leftKey, OpacityProperty, T, 0, 0.12, 1.2, 0.12, 1.26, 1, 1.5, 1, 1.75, 0.12, T, 0.12); else if (what == "drag") Loop.Play(leftKey, OpacityProperty, T, 0, 0.12, 0.65, 0.12, 0.72, 1, 2.4, 1, 2.55, 0.12, T, 0.12);
            if (!click) { var way = new TextBlock { Text = "\uE74B", FontFamily = Ui.Icons, FontSize = 15, Foreground = SetPaint.Accent }; SetLeft(way, mx + 19.5); SetTop(way, my + 47); Children.Add(way); var m = new TranslateTransform(); way.RenderTransform = m; Loop.Play(m, TranslateTransform.YProperty, T / 2, 0, -4, 0.8, 5, T / 2, -4); }
        }
    }

    // Well done: the ring closes and the tick is drawn.
    class RingTick : Grid
    {
        public RingTick(double s)
        {
            Width = Height = s; HorizontalAlignment = HorizontalAlignment.Center; VerticalAlignment = VerticalAlignment.Center; double t = s * 0.06, r = (s - t) / 2; var ring = new Ellipse { Stroke = SetPaint.Accent, StrokeThickness = t, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new RotateTransform(-90) }; double round = 2 * Math.PI * r / t; ring.StrokeDashArray = new DoubleCollection { round, round };
            var tick = new Polyline { Points = new PointCollection { new Point(s * 0.29, s * 0.52), new Point(s * 0.44, s * 0.66), new Point(s * 0.72, s * 0.36) }, Stroke = Brushes.White, StrokeThickness = t * 1.15, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round }; double len = s * 0.62 / (t * 1.15); Children.Add(ring); Children.Add(tick); if (SetMo.Off) return;
            tick.StrokeDashArray = new DoubleCollection { len, len }; ring.BeginAnimation(Shape.StrokeDashOffsetProperty, new DoubleAnimation(round, 0, Ui.Ms(420)) { EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut } }); tick.StrokeDashOffset = len; tick.BeginAnimation(Shape.StrokeDashOffsetProperty, new DoubleAnimation(len, 0, Ui.Ms(260)) { BeginTime = TimeSpan.FromMilliseconds(230), EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut } });
            var z = new ScaleTransform(1, 1); RenderTransformOrigin = new Point(0.5, 0.5); RenderTransform = z; z.BeginAnimation(ScaleTransform.ScaleXProperty, Ui.Spring(0.8, 1, 0, 700)); z.BeginAnimation(ScaleTransform.ScaleYProperty, Ui.Spring(0.8, 1, 0, 700));
        }
    }

    // How far you are: Halo's ring, which fills step by step.
    class PartRing : FrameworkElement
    {
        public static readonly DependencyProperty PartProperty = DependencyProperty.Register("Part", typeof(double), typeof(PartRing), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender)); public double Part { get { return (double)GetValue(PartProperty); } set { SetValue(PartProperty, value); } }
        public PartRing(double s) { Width = Height = s; }
        protected override void OnRender(DrawingContext d)
        {
            double s = Width, t = Math.Max(2, s * 0.11), r = (s - t) / 2, p = Ui.Clamp(Part, 0, 1); var c = new Point(s / 2, s / 2); d.DrawEllipse(null, new Pen(Ui.B(38, 255, 255, 255), t), c, r, r); var pen = new Pen(SetPaint.Accent, t) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; if (p > 0.998) { d.DrawEllipse(null, pen, c, r, r); return; } if (p < 0.004) return;
            Func<double, Point> at = k => new Point(c.X + r * Math.Sin(k * 2 * Math.PI), c.Y - r * Math.Cos(k * 2 * Math.PI)); var g = new StreamGeometry(); using (var x = g.Open()) { x.BeginFigure(at(0), false, false); x.ArcTo(at(p), new Size(r, r), 0, p > 0.5, SweepDirection.Clockwise, true, false); } g.Freeze(); d.DrawGeometry(null, pen, g);
        }
    }
}

using System; using System.Collections.Generic; using System.Diagnostics; using System.Windows; using System.Windows.Media;
namespace Halo
{
    // A tiny desktop that plays one motion, with the same sums as the real thing (FoldMath). It only draws while it moves.
    class SetupMove : FrameworkElement
    {
        static readonly Brush back = Ui.B(70, 0, 0, 0), dock = Ui.B(34, 255, 255, 255), icon = Ui.B(70, 255, 255, 255), title = Ui.B(255, 92, 98, 116), body = Ui.B(255, 58, 63, 78), text = Ui.B(255, 104, 110, 130); static readonly Pen edge = Frozen(Ui.Line, 1);
        static Pen Frozen(Brush b, double w) { var p = new Pen(b, w); p.Freeze(); return p; }
        public string Style = "genie"; public bool Closing; public Func<double> Ms = () => 400; public double T = 1; long from; bool running; double span;
        public SetupMove() { ClipToBounds = true; Unloaded += delegate { Halt(); }; }
        public void Play() { if (SetMo.Off && !SetMo.Force || Style == "none" || Ms() <= 0) { Rest(); return; } span = Ms(); from = Stopwatch.GetTimestamp(); T = 0; if (!running) { running = true; CompositionTarget.Rendering += Frame; } }
        void Halt() { if (!running) return; running = false; CompositionTarget.Rendering -= Frame; }
        public void Rest() { Halt(); T = 1; InvalidateVisual(); }
        void Frame(object s, EventArgs e) { double t = (Stopwatch.GetTimestamp() - from) * 1000.0 / Stopwatch.Frequency; T = Math.Min(1, t / span); if (t > span + (Closing ? 420 : 0)) { Rest(); return; } InvalidateVisual(); }   // after closing the window is back for a next time
        static Brush At(double u, double v) { return v < 0.17 ? u < 0.10 ? (Brush)SetPaint.Accent : title : v > 0.30 && v < 0.40 && u > 0.1 && u < 0.62 || v > 0.50 && v < 0.60 && u > 0.1 && u < 0.85 || v > 0.70 && v < 0.80 && u > 0.1 && u < 0.5 ? text : body; }
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, h = ActualHeight; if (w < 20 || h < 20) return; d.DrawRoundedRectangle(back, null, new Rect(0, 0, w, h), 9, 9);
            double k = Math.Min(w, h * 1.7), s = k * 0.075; var pill = new Rect(w / 2 - s * 2.6, h - s * 1.75, s * 5.2, s * 1.4); d.DrawRoundedRectangle(dock, null, pill, s * 0.4, s * 0.4); Rect mine = new Rect(w / 2 - s / 2, pill.Y + s * 0.2, s, s);
            for (int i = -1; i < 2; i++) d.DrawRoundedRectangle(i == 0 ? (Brush)SetPaint.Accent : icon, null, new Rect(mine.X + i * s * 1.5, mine.Y, s, s), s * 0.28, s * 0.28);
            double ww = k * 0.56, hh = Math.Min(h * 0.56, ww * 0.62); var win = new Rect((w - ww) / 2, h * 0.10, ww, hh); if (T >= 1 && Closing && running) return; if (T >= 1) { Whole(d, win); return; }
            if (Closing && Style != "dock") Flakes(d, win); else Sheet(d, win, mine);
        }
        static void Whole(DrawingContext d, Rect r)
        {
            d.DrawRoundedRectangle(body, edge, r, 4, 4); double b = r.Height * 0.17; d.PushClip(new RectangleGeometry(r, 4, 4)); d.DrawRectangle(title, null, new Rect(r.X, r.Y, r.Width, b)); d.Pop(); d.DrawEllipse(SetPaint.Accent, null, new Point(r.X + b * 0.7, r.Y + b / 2), b * 0.2, b * 0.2);
            double[] y = { 0.30, 0.50, 0.70 }, l = { 0.52, 0.75, 0.40 }; for (int i = 0; i < 3; i++) d.DrawRoundedRectangle(text, null, new Rect(r.X + r.Width * 0.1, r.Y + r.Height * y[i], r.Width * l[i], r.Height * 0.08), 2, 2);
        }
        void Sheet(DrawingContext d, Rect win, Rect ic)
        {
            const int nx = 14, ny = 12; double t = Closing ? 1 - T : T, shade; string style = Closing ? "genie" : Style; if (style == "genie") t = FoldMath.Smooth(t); var p = new Point[nx + 1, ny + 1]; var dark = new double[ny + 1];
            for (int y = 0; y <= ny; y++) for (int x = 0; x <= nx; x++) { p[x, y] = FoldMath.Map(style, x / (double)nx, y / (double)ny, t, win, ic, out shade); dark[y] = shade; }
            for (int y = 0; y < ny; y++) for (int x = 0; x < nx; x++)
                {
                    var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(p[x, y], true, true); c.LineTo(p[x + 1, y], true, false); c.LineTo(p[x + 1, y + 1], true, false); c.LineTo(p[x, y + 1], true, false); }
                    Brush b = At((x + 0.5) / nx, (y + 0.5) / ny); d.DrawGeometry(b, new Pen(b, 0.7), g); double a = Ui.Clamp((dark[y] + dark[y + 1]) / 2, 0, 0.8); if (a > 0.02) d.DrawGeometry(Ui.B((byte)(a * 200), 0, 0, 0), null, g);
                }
        }
        void Flakes(DrawingContext d, Rect win)
        {
            const int nx = 18, ny = 12; double cw = win.Width / nx, ch = win.Height / ny, small = win.Width / 900;
            for (int y = 0; y < ny; y++) for (int x = 0; x < nx; x++)
                {
                    double u = (x + 0.5) / nx, v = (y + 0.5) / ny, dx, dy, size, turn, glow; int n = x * 73 + y * 179; double a = n * 37 % 101 / 100.0, b = n * 53 % 97 / 96.0, c = n * 29 % 89 / 88.0;
                    FoldMath.Flake(Style, u, v, T, a, b, c, out dx, out dy, out size, out turn, out glow); if (size <= 0.02) continue; var at = new Point(win.X + u * win.Width + dx * small, win.Y + v * win.Height + dy * small);
                    if (turn != 0) d.PushTransform(new RotateTransform(turn * 57.3, at.X, at.Y)); var r = new Rect(at.X - cw * size / 2, at.Y - ch * size / 2, cw * size + 0.4, ch * size + 0.4); d.DrawRectangle(At(u, v), null, r); if (glow > 0.05) { d.PushOpacity(glow * 0.6); d.DrawRectangle(SetPaint.Accent, null, r); d.Pop(); } if (turn != 0) d.Pop();
                }
        }
    }

    // How the desktop looks with a theme: bar, dock, a window with its line, and the music card. The colours glide.
    class SetupScene : FrameworkElement
    {
        readonly SolidColorBrush accent = new SolidColorBrush(), glass = new SolidColorBrush(); static readonly Brush soft = Ui.B(120, 255, 255, 255), faint = Ui.B(40, 255, 255, 255), wall = Wall(); static readonly Typeface face = new Typeface(Ui.Font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal); readonly Pen line, thin;
        static Brush Wall() { var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0.6, 1) }; g.GradientStops.Add(new GradientStop(Color.FromRgb(38, 46, 74), 0)); g.GradientStops.Add(new GradientStop(Color.FromRgb(88, 82, 112), 0.6)); g.GradientStops.Add(new GradientStop(Color.FromRgb(150, 112, 106), 1)); g.Freeze(); return g; }
        public SetupScene() { line = new Pen(accent, 1.6); thin = new Pen(Ui.B(46, 255, 255, 255), 0.8); ClipToBounds = true; }
        public void Show(SetupLook l) { Color g = SetupTheme.Of(l.Glass); SetMo.Tint(accent, SetupTheme.Of(l.Accent), 320); SetMo.Tint(glass, Color.FromArgb(222, g.R, g.G, g.B), 320); }
        protected override Size MeasureOverride(Size a) { double w = double.IsInfinity(a.Width) ? 560 : a.Width; return new Size(w, Math.Min(w * 0.5, double.IsInfinity(a.Height) ? 1e6 : a.Height)); }
        static void Say(DrawingContext d, string s, double size, Brush b, double x, double y, bool right) { var t = new FormattedText(s, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, size, b, 1); d.DrawText(t, new Point(right ? x - t.Width : x, y)); }
        protected override void OnRender(DrawingContext d)
        {
            double k = Math.Min(ActualWidth / 640, ActualHeight / 320); if (k <= 0) return; d.PushClip(new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight), 12, 12)); d.DrawRectangle(wall, null, new Rect(0, 0, ActualWidth, ActualHeight)); d.PushTransform(new TranslateTransform((ActualWidth - 640 * k) / 2, 0)); d.PushTransform(new ScaleTransform(k, k)); double side = (ActualWidth / k - 640) / 2;
            d.DrawRectangle(glass, null, new Rect(-side, 0, 640 + 2 * side, 20)); d.DrawEllipse(null, new Pen(Ui.White, 1.4), new Point(14, 10), 4.2, 4.2); for (int i = 0; i < 4; i++) d.DrawEllipse(i == 0 ? (Brush)accent : faint, null, new Point(34 + i * 11, 10), i == 0 ? 3.2 : 2.6, i == 0 ? 3.2 : 2.6); Say(d, "10:24", 9.5, Ui.White, 628, 3.6, true); Say(d, "Friday", 9.5, soft, 594, 3.6, true);
            var w = new Rect(56, 46, 330, 196); d.DrawRoundedRectangle(glass, line, w, 9, 9); d.DrawRoundedRectangle(faint, null, new Rect(70, 62, 74, 164), 6, 6); d.DrawRoundedRectangle(accent, null, new Rect(76, 70, 62, 15), 4, 4); for (int i = 0; i < 4; i++) d.DrawRoundedRectangle(faint, null, new Rect(80, 96 + i * 21, 42 + i * 13 % 17, 6), 3, 3);
            double[] l = { 128, 176, 150, 104 }; for (int i = 0; i < 4; i++) { d.DrawRoundedRectangle(i == 0 ? Ui.White : faint, null, new Rect(162, 72 + i * 26, l[i] * (i == 0 ? 0.6 : 1), i == 0 ? 7 : 6), 3, 3); }
            d.DrawRoundedRectangle(accent, null, new Rect(162, 196, 62, 20), 5, 5); d.DrawRoundedRectangle(faint, null, new Rect(232, 196, 54, 20), 5, 5); d.DrawRoundedRectangle(accent, null, new Rect(340, 200, 26, 13), 6.5, 6.5); d.DrawEllipse(Brushes.White, null, new Point(359, 206.5), 4.6, 4.6);
            d.DrawRoundedRectangle(glass, thin, new Rect(412, 46, 184, 78), 9, 9); d.DrawRoundedRectangle(accent, null, new Rect(422, 56, 38, 38), 6, 6); d.DrawRoundedRectangle(Ui.White, null, new Rect(472, 63, 78, 6), 3, 3); d.DrawRoundedRectangle(faint, null, new Rect(472, 79, 52, 6), 3, 3); d.DrawRoundedRectangle(faint, null, new Rect(422, 107, 164, 4), 2, 2); d.DrawRoundedRectangle(accent, null, new Rect(422, 107, 92, 4), 2, 2);
            d.DrawRoundedRectangle(glass, thin, new Rect(412, 136, 184, 106), 9, 9); Say(d, "14\u00B0", 24, Ui.White, 424, 144, false); for (int i = 0; i < 6; i++) { double y = 214 - 16 * Math.Sin(i * 0.9 + 0.4); d.DrawEllipse(i == 2 ? (Brush)accent : soft, null, new Point(432 + i * 29, y), 2.8, 2.8); }
            d.DrawRoundedRectangle(glass, thin, new Rect(210, 268, 220, 40), 11, 11); for (int i = 0; i < 6; i++) d.DrawRoundedRectangle(i == 1 ? (Brush)accent : faint, null, new Rect(221 + i * 34, 275, 26, 26), 7, 7); d.DrawEllipse(accent, null, new Point(268, 304.5), 1.6, 1.6); d.Pop(); d.Pop(); d.Pop();
        }
    }
}

using System; using System.Collections.Generic; using System.Linq; using System.Windows; using System.Windows.Controls; using System.Windows.Input; using System.Windows.Media;
namespace Halo
{
    // Draws one line of a song. Every word flies in by itself, lights up while it is sung, and the whole line dissolves upwards when the next one comes.
    class LyricInk : FrameworkElement
    {
        class Word { public Geometry G; public double X, Y, W, H, From, To; } class Spark { public double X, Y, VX, VY, Life, Size; }
        readonly double size, least; readonly int rows; readonly bool big; List<Word> now = new List<Word>(), was = new List<Word>(); readonly List<Spark> sparks = new List<Spark>(); static readonly Random dice = new Random(); double age, gone = 9, part, clock, owed, run; string text = ""; FormattedText next; Color a = Colors.White, b = Colors.White;
        public double Room = 600, Loud; public double Wide { get; private set; } public string Text { get { return text; } }
        public LyricInk(double size, int rows, bool big) { this.size = size; least = size * 0.62; this.rows = rows; this.big = big; IsHitTestVisible = false; }
        static FormattedText T(string s, double size, bool bold) { return new FormattedText(s, System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(Ui.Font, FontStyles.Normal, bold ? FontWeights.Bold : FontWeights.SemiBold, FontStretches.Normal), size, Brushes.White, null, TextFormattingMode.Ideal, 1); }
        // Words in rows, in the middle of 0; each knows which part of the line's time is its own, by its length.
        internal static double[] Shares(IList<string> w) { double all = w.Sum(x => x.Length + 1.6), at = 0; var o = new double[w.Count * 2]; for (int i = 0; i < w.Count; i++) { o[i * 2] = at / all; at += w[i].Length + 1.6; o[i * 2 + 1] = at / all; } return o; }
        List<Word> Set(string s, double[] marks, out double wide)
        {
            var l = new List<Word>(); wide = 0; string[] w = s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); if (w.Length == 0) return l; double[] share = marks != null && marks.Length == w.Length * 2 ? marks : Shares(w); for (double z = size; ; z *= 0.93)
            {
                l.Clear(); double gap = z * 0.27, x = 0, high = z * 1.3; int row = 0; var ends = new List<double>(); wide = 0; for (int i = 0; i < w.Length; i++) { FormattedText f = T(w[i], z, big); double q = f.WidthIncludingTrailingWhitespace; if (x > 0 && x + q > Room) { ends.Add(x - gap); row++; x = 0; } l.Add(new Word { X = x, Y = row, W = q, H = high, From = share[i * 2], To = share[i * 2 + 1], G = f.BuildGeometry(new Point()) }); x += q + gap; } ends.Add(x - gap);
                if ((row >= rows || ends.Max() > Room) && z > least) continue; foreach (Word k in l) { int r = (int)k.Y; k.X -= ends[r] / 2; k.Y = (r - (row + 1) / 2.0) * high; if (!k.G.IsFrozen) k.G.Freeze(); } wide = ends.Max(); return l;
            }
        }
        public void Say(string s, string after, Color c1, Color c2, double[] marks = null)
        {
            a = c1; b = c2; next = big && !string.IsNullOrEmpty(after) ? T(after, size * 0.4, false) : null; if (next != null) { next.MaxTextWidth = Math.Max(50, Room); next.MaxLineCount = 1; next.Trimming = TextTrimming.CharacterEllipsis; next.TextAlignment = TextAlignment.Center; } if (s == text) return; text = s; if (now.Count > 0) { was = now; gone = 0; } double w; now = Set(s, marks, out w); Wide = s == "" ? size * 2.4 : w; age = Config.Now.AnimationMs == 0 ? 9 : 0; part = run = 0; InvalidateVisual();
        }
        public bool Quick { get { return age < 0.9 || gone < 0.5; } } public bool Alive { get { return Quick || sparks.Count > 0 || text != "" && part < 1; } }
        public void Step(double dt, double p)
        {
            age += dt; gone += dt; clock += dt; part = p; double all = now.Sum(w => w.W), to = all <= 0 ? 0 : now.Sum(w => w.W * Ui.Clamp((p - w.From) / Math.Max(0.001, w.To - w.From), 0, 1)) / all; run += (to - run) * Math.Min(1, dt * 22); if (big && !Easy.On && Config.Now.AnimationMs > 0)
            {
                Word h = now.FirstOrDefault(w => p >= w.From && p < w.To); if (h != null && p > 0) { owed += dt * (26 + 60 * Loud); while (owed > 1) { owed--; if (sparks.Count > 70) continue; double f = (p - h.From) / Math.Max(0.001, h.To - h.From); sparks.Add(new Spark { X = h.X + h.W * f, Y = h.Y + h.H * (0.25 + 0.55 * dice.NextDouble()), VX = (dice.NextDouble() - 0.3) * 50, VY = -20 - dice.NextDouble() * 60, Life = 1, Size = 0.8 + dice.NextDouble() * 1.9 }); } }
                for (int i = sparks.Count - 1; i >= 0; i--) { Spark k = sparks[i]; k.Life -= dt * 1.15; k.X += k.VX * dt; k.Y += k.VY * dt; k.VY += 18 * dt; if (k.Life <= 0) sparks.RemoveAt(i); }
            }
            InvalidateVisual();
        }
        static double Out(double t) { t = Ui.Clamp(t, 0, 1); double c = 1.9, u = t - 1; return 1 + (c + 1) * u * u * u + c * u * u; } static Color Soft(Color c, double w) { return Color.FromRgb((byte)(c.R + (255 - c.R) * w), (byte)(c.G + (255 - c.G) * w), (byte)(c.B + (255 - c.B) * w)); } static Brush Br(double al, Color c) { var x = new SolidColorBrush(Color.FromArgb((byte)(255 * Ui.Clamp(al, 0, 1)), c.R, c.G, c.B)); x.Freeze(); return x; }
        static Pen P(Brush x, double w) { var p = new Pen(x, w) { LineJoin = PenLineJoin.Round }; p.Freeze(); return p; }
        protected override void OnRender(DrawingContext d)
        {
            d.PushTransform(new TranslateTransform(ActualWidth / 2, big ? ActualHeight * 0.46 : ActualHeight / 2)); Color la = Soft(a, 0.35), lb = Soft(b, 0.35); double w0 = Math.Max(Wide, 60); if (big && (text != "" || gone < 0.5))
            {   // light in the colours of the cover, breathing with the music
                double g = 0.75 + 0.1 * Math.Sin(clock * 1.7) + 0.5 * Loud; foreach (var k in new[] { new { C = a, X = -0.22, S = 1.0 }, new { C = b, X = 0.24, S = -1.0 } }) { var r = new RadialGradientBrush(Color.FromArgb((byte)Math.Min(120, 66 * g), k.C.R, k.C.G, k.C.B), Color.FromArgb(0, k.C.R, k.C.G, k.C.B)); r.Freeze(); d.DrawEllipse(r, null, new Point(w0 * k.X + 26 * Math.Sin(clock * 0.8 * k.S), 8 * Math.Cos(clock * k.S)), w0 * 0.46 + 60, size * 1.9 * g); }
            }
            if (gone < 0.5) foreach (Word k in was) { double t = gone / 0.42; if (t >= 1) break; Draw(d, k, 1 - t, -t * size * (big ? 0.95 : 0.7), 1 + t * 0.12, 0, 1, 0, la, lb, w0); }
            if (text == "") { if (age > 0.25) for (int i = 0; i < 3; i++) { double s = 0.5 + 0.5 * Math.Sin(clock * 3.2 - i * 0.8), q = size * (0.13 + 0.06 * s); d.DrawEllipse(Br((0.35 + 0.6 * s) * Ui.Clamp((age - 0.25) * 3, 0, 1), i == 0 ? la : i == 1 ? Colors.White : lb), null, new Point((i - 1) * size * 0.72, -s * size * 0.12), q, q); } }
            else for (int i = 0; i < now.Count; i++)
                {
                    Word k = now[i]; double t = age - i * Math.Min(0.055, 0.45 / now.Count), e = Out(t / 0.46), p = Ui.Clamp((part - k.From) / Math.Max(0.001, k.To - k.From), 0, 1), hop = p > 0 && p < 1 ? Math.Sin(p * Math.PI) * size * (big ? 0.10 : 0.07) : 0; if (t <= 0) continue; Draw(d, k, Ui.Clamp(t / 0.22, 0, 1), (1 - e) * size * 0.8 - hop, 0.78 + 0.22 * e, (1 - e) * (i % 2 == 0 ? -7 : 7), p, p > 0 && p < 1 ? 1 : 0, la, lb, w0);
                }
            if (big) foreach (Spark k in sparks) d.DrawEllipse(Br(k.Life * 0.9, k.Size > 1.7 ? Colors.White : la), null, new Point(k.X, k.Y), k.Size * k.Life + 0.3, k.Size * k.Life + 0.3);
            if (text != "" && now.Count > 0)
            {   // the little bar: how much of the line has been sung
                double o = Ui.Clamp((age - 0.18) / 0.3, 0, 1), wide = Math.Max(Wide, size * 2) * (0.6 + 0.4 * Out((age - 0.12) / 0.5)), h = big ? 4 : 2, y = big ? now.Max(k => k.Y + k.H) + 5 : size * 0.92, x = -wide / 2, f = Math.Max(h, wide * run); d.PushOpacity(o); d.DrawRoundedRectangle(Br(big ? 0.26 : 0.16, Colors.White), big ? P(Br(0.25, Colors.Black), 1) : null, new Rect(x, y, wide, h), h / 2, h / 2);
                if (run > 0.002) { var g = new LinearGradientBrush(la, lb, 0) { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(x, 0), EndPoint = new Point(-x, 0) }; g.Freeze(); d.DrawRoundedRectangle(g, null, new Rect(x, y, f, h), h / 2, h / 2); double r = big ? 4.6 : 2.6; d.DrawEllipse(Br(0.3, lb), null, new Point(x + f, y + h / 2), r * 2.1, r * 2.1); d.DrawEllipse(Brushes.White, null, new Point(x + f, y + h / 2), r, r); } d.Pop();
            }
            if (next != null && text != "") { double t = Ui.Clamp((age - 0.35) / 0.4, 0, 1); d.PushOpacity(0.62 * t); d.PushTransform(new TranslateTransform(-Room / 2, (now.Count == 0 ? 0 : now.Max(k => k.Y + k.H)) + size * 0.12 + 11 + (1 - t) * 8)); d.DrawText(next, new Point()); d.Pop(); d.Pop(); } d.Pop();
        }
        void Draw(DrawingContext d, Word k, double o, double dy, double z, double turn, double p, double hot, Color la, Color lb, double w0)
        {
            d.PushOpacity(o); d.PushTransform(new TranslateTransform(k.X, k.Y + dy)); d.PushTransform(new ScaleTransform(z, z, k.W / 2, k.H * 0.6)); if (turn != 0) d.PushTransform(new RotateTransform(turn, k.W / 2, k.H * 0.6));
            if (big) d.DrawGeometry(null, P(Br(0.30, Colors.Black), 7), k.G); d.DrawGeometry(Br(big ? 0.5 : 0.42, Colors.White), big ? P(Br(0.35, Colors.Black), 1.6) : null, k.G);
            if (p > 0) { Color c = Color.FromRgb((byte)(la.R + (lb.R - la.R) * Ui.Clamp(k.X / w0 + 0.5, 0, 1)), (byte)(la.G + (lb.G - la.G) * Ui.Clamp(k.X / w0 + 0.5, 0, 1)), (byte)(la.B + (lb.B - la.B) * Ui.Clamp(k.X / w0 + 0.5, 0, 1))); var clip = new RectangleGeometry(new Rect(-10, -10, (k.W + 12) * p + 8, k.H + 20)); clip.Freeze(); double glow = Math.Min(1, p * 1.6); if (big) foreach (double q in new[] { 15.0, 10.5, 7.0, 4.0 }) d.DrawGeometry(null, P(Br((0.07 + 0.05 * hot) * glow, c), q), k.G); else if (hot > 0) d.DrawGeometry(null, P(Br(0.12 * Math.Sin(p * Math.PI), c), 3.5), k.G); d.PushClip(clip); var f = new LinearGradientBrush(Colors.White, Soft(c, 0.25), 90); f.Freeze(); d.DrawGeometry(f, null, k.G); d.Pop(); }
            if (turn != 0) d.Pop(); d.Pop(); d.Pop(); d.Pop();
        }
    }

    // The date pill grows: from its lower edge a neck flows down and opens into a second part with the words. Together they are one shape in one colour; the clock stays where it is.
    class LyricDrop : GlassWindow
    {
        protected override bool PerPixel { get { return true; } } internal static readonly Color Ground = Color.FromRgb(10, 11, 17); const double W = 700, H = 118, Tall = 42;
        class Skin : FrameworkElement { public Geometry G; public Color Tint; public bool Up; public double Under; protected override void OnRender(DrawingContext d) { if (G == null) return; Color t = Color.FromRgb((byte)(Ground.R + Tint.R * 0.16), (byte)(Ground.G + Tint.G * 0.16), (byte)(Ground.B + Tint.B * 0.16)); Rect q = G.Bounds; double from = Up ? q.Bottom - Under : q.Top + Under, to = Up ? q.Top : q.Bottom; var f = new LinearGradientBrush(Ground, t, 0) { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(0, from), EndPoint = new Point(0, Math.Abs(to - from) < 1 ? from + (Up ? -1 : 1) : to) }; f.Freeze(); d.DrawGeometry(f, null, G); } }
        readonly Skin skin = new Skin(); readonly LyricInk ink = new LyricInk(16.5, 1, false) { Room = 560 }; readonly TranslateTransform at = new TranslateTransform(); public readonly Glide Open = new Glide(), Wide = new Glide(); public readonly Mon Mine;
        public LyricDrop(Mon m) : base(m) { Mine = m; ClickThrough = true; Blur = false; Radius = 0; Title = "Halo lyrics"; var g = new Grid { Width = W, Height = H }; g.Children.Add(skin); ink.Width = W; ink.Height = Tall; ink.HorizontalAlignment = HorizontalAlignment.Left; ink.VerticalAlignment = VerticalAlignment.Top; ink.RenderTransform = at; g.Children.Add(ink); Content = g; Wide.X = Wide.Goal = 120; }
        // l, r, b: the pill; n: where the neck ends and the second part begins; all in the window, the pill's top at 0. o: how far it is open.
        // lo, hi: how far it may go. A pill in the corner has no room for a shoulder on that side: there the second part ends level with the pill and grows to the other side.
        internal static void Sides(double l, double r, double wide, double o, double lo, double hi, out double pl, out double pr)
        {
            double near = 28 * Math.Min(1, o), mid = (l + r) / 2, half = Math.Max((r - l) / 2 + near, ((r - l) + (wide - (r - l)) * Math.Min(1.06, o)) / 2); if (r + 28 > hi) { pr = r; pl = r - 2 * half; } else if (l - 28 < lo) { pl = l; pr = l + 2 * half; } else { pl = mid - half; pr = mid + half; if (pr > hi) { pl -= pr - hi; pr = hi; } else if (pl < lo) { pr += lo - pl; pl = lo; } }
        }
        internal static Geometry Shape(double l, double r, double b, double n, double wide, double tall, double o, double lo = -1e6, double hi = 1e6)
        {
            o = Math.Max(0, o); double k = 11 * Math.Min(1, o), c = 17 * Math.Min(1, o), pl, pr, top = b + (n - b) * Math.Min(1, o * 1.6), e = top + tall * o; c = Math.Min(c, Math.Max(0, (e - top) / 2)); Sides(l, r, wide, o, lo, hi, out pl, out pr); bool flatL = pl > l - 0.01, flatR = pr < r + 0.01; var g = new StreamGeometry(); using (StreamGeometryContext x = g.Open())
            {
                Action<double, double> line = (u, v) => x.LineTo(new Point(u, v), true, false); Action<double, double, double, double> bend = (p, q, u, v) => x.QuadraticBezierTo(new Point(p, q), new Point(u, v), true, false); double s = b / 2; x.BeginFigure(new Point(l, s), true, true); if (!flatL) { line(l, Math.Max(s, top - k)); bend(l, top, l - k, top); line(pl + c, top); bend(pl, top, pl, top + c); } line(pl, e - c); bend(pl, e, pl + c, e); line(pr - c, e); bend(pr, e, pr, e - c); if (!flatR) { line(pr, top + c); bend(pr, top, pr - c, top); line(r + k, top); bend(r, top, r, Math.Max(s, top - k)); } line(r, s);
            }
            g.Freeze(); var hole = new RectangleGeometry(new Rect(l + 0.4, 0, Math.Max(1, r - l - 0.8), b - 0.4), 11.6, 11.6); hole.Freeze(); var all = Geometry.Combine(g, hole, GeometryCombineMode.Exclude, null); all.Freeze(); return all;   // the pill itself stays free: the clock is there
        }
        public void Say(string s, Color a, Color b, double[] marks = null) { ink.Say(s, "", a, b, marks); skin.Tint = a; Wide.Goal = Math.Min(W - 40, ink.Wide + 46); }
        public bool Alive { get { return ink.Alive; } } public bool Quick { get { return ink.Quick || !Open.Rest(0.002) || !Wide.Rest(0.3); } }
        public void Frame(double dt, double part, RECT pill, RECT bar, bool up)
        {
            double p = Glide.Pace; Open.Step(dt, (Open.Goal > 0 ? 210 : 260) * p, Open.Goal > 0 ? 0.62 : 0.95); Wide.Step(dt, 190 * p, 0.72); if (Open.Rest(0.002)) Open.Snap(); if (Wide.Rest(0.2)) Wide.Snap(); ink.Step(dt, part); if (Open.X < 0.004 && Open.Goal == 0) { if (IsVisible) Hide(); return; }
            double k = M.Scale; int w = Px(W), h = Px(H), mid = (pill.L + pill.R) / 2, x = Math.Max(M.Full.L, Math.Min(M.Full.R - w, mid - w / 2)), y = up ? pill.B - h : pill.T; double l = (pill.L - x) / k, r = (pill.R - x) / k, b = pill.H / k, n = Math.Max(b + 4, (up ? pill.B - bar.T : bar.B - pill.T) / k + 3), wide = Math.Min(Wide.X, W - 16), pl, pr; Sides(l, r, wide, 1, 6, W - 6, out pl, out pr);
            // At the edge of the screen the second part moves aside, but the neck stays under the pill.
            Geometry g = Shape(l, r, b, n, wide, Tall, Open.X, 6, W - 6); if (up) { g = g.Clone(); g.Transform = new ScaleTransform(1, -1, 0, H / 2); g.Freeze(); }
            skin.G = g; skin.Up = up; skin.Under = b / 2 + 5; skin.InvalidateVisual(); double o = Ui.Clamp((Open.X - 0.45) / 0.4, 0, 1), top = n + (Tall * Open.X - Tall) / 2; ink.Opacity = o; ink.Clip = Inside(Open.X); at.X = (pl + pr) / 2 - W / 2; at.Y = up ? H - top - Tall : top; Place(new RECT(x, y, x + w, y + h)); if (!IsVisible) { Width = W; Height = H; Show(); Place(new RECT(x, y, x + w, y + h)); }
        }
        // While the shape is still growing, nothing of the words or their bar comes out of it.
        internal static Geometry Inside(double o) { if (o >= 0.995) return null; double h = Math.Max(0, Tall * o - 3); var r = new RectangleGeometry(new Rect(0, (Tall - h) / 2, W, h)); r.Freeze(); return r; }
        internal FrameworkElement Take() { var c = (FrameworkElement)Content; Content = null; return c; } public override void Keep() { }
    }

    // Large on the desktop, above the dock.
    class LyricDesk : GlassWindow
    {
        protected override bool PerPixel { get { return true; } } readonly LyricInk ink = new LyricInk(46, 2, true); public readonly Mon Mine; double loud;
        public LyricDesk(Mon m) : base(m) { Mine = m; ClickThrough = true; Blur = false; Radius = 0; Title = "Halo lyrics"; double w = Math.Min(1120, m.Full.W / m.Scale - 60); ink.Room = w - 80; ink.Width = w; ink.Height = 250; Content = ink; }
        public void Say(string s, string next, Color a, Color b, double[] marks = null) { ink.Say(s, next, a, b, marks); } public bool Alive { get { return ink.Alive; } } public bool Quick { get { return ink.Quick; } }
        public void Frame(double dt, double part, bool show)
        {
            loud += (Meter.Loud - loud) * Math.Min(1, dt * 9); ink.Loud = loud; if (!show && ink.Text == "" && !ink.Quick) { if (IsVisible) Hide(); return; } ink.Step(dt, part); if (!show && !IsVisible) return; int w = Px(ink.Width), h = Px(ink.Height), x = (M.Full.L + M.Full.R - w) / 2, y = M.Work.B - (int)(Math.Max(Dock.Covers(M), 12) * M.Scale) - h; var r = new RECT(x, y, x + w, y + h); Place(r); if (!IsVisible) { Width = ink.Width; Height = ink.Height; Show(); Place(r); }
        }
        internal FrameworkElement Take() { Content = null; return ink; } public override void Keep() { }
    }

    // Keeps both going, and only as long as something moves.
    static class LyricStage
    {
        static LyricDrop drop; static LyricDesk desk; static bool going; static long last; static Bar merged; static LyricSet S { get { return Config.Now.Lyric; } }
        static bool Sung { get { Track n = Media.Now; return S.On && Lyrics.Has && n != null && n.Playing; } }
        static bool Clear(Mon m) { return App.Tiler != null && !App.Tiler.Playing() && !App.Tiler.FullscreenOn(m); }
        public static void Wake()   // UI thread: a new line, another song, a switch
        {
            if (App.Preview || App.Tiler == null || App.Tiler.Mons.Count == 0) return; Mon m = App.Tiler.Mons.Find(x => x.Primary) ?? App.Tiler.Mons[0]; Func<Mon, bool> other = o => o.Handle != m.Handle || o.Scale != m.Scale || !o.Full.Same(m.Full); if (drop != null && other(drop.Mine)) { drop.Close(); drop = null; Part(); } if (desk != null && (other(desk.Mine) || !S.Desk || !S.On)) { desk.Close(); desk = null; }
            Track n = Media.Now; Color a = n == null ? Tints.A : n.C1, b = n == null ? Tints.B : n.C2; string s = Sung ? Lyrics.Line : ""; if (S.On && S.Pill && Sung && drop == null) drop = new LyricDrop(m); if (S.On && S.Desk && Sung && desk == null) desk = new LyricDesk(m); if (drop != null && Sung) drop.Say(s, a, b, Lyrics.Marks); if (desk != null) desk.Say(s, Sung ? Lyrics.Next : "", a, b, Lyrics.Marks); if (!going && (drop != null || desk != null)) { going = true; last = System.Diagnostics.Stopwatch.GetTimestamp(); Pulse.Tick += Beat; }
        }
        static void Part() { if (merged != null) { merged.Pill.Merge(0); merged = null; } }
        static void Beat(object o, EventArgs e)
        {
            long k = System.Diagnostics.Stopwatch.GetTimestamp(); double dt = (k - last) / (double)System.Diagnostics.Stopwatch.Frequency; bool quick = drop != null && drop.Quick || desk != null && desk.Quick; if (dt < (Easy.On ? 0.045 : quick ? 0.0075 : 0.024)) return; last = k; dt = Math.Min(0.05, dt); double p = Lyrics.Part; bool more = Sung && Lyrics.Line != "";
            if (drop != null)
            {
                Bar bar = App.BarOf(drop.Mine); RECT? pill = bar == null || !bar.IsVisible ? null : bar.Pill.Place(); bool show = Sung && S.Pill && pill != null && Clear(drop.Mine) && Flyout.Open == null && !SongPopup.Up && !StartMenu.IsOpen && (Lyrics.Line != "" || Lyrics.Wait < 3.2); drop.Open.Goal = show ? 1 : 0; if (pill != null) { if (merged != null && merged != bar) Part(); merged = bar; bar.Pill.Merge(Ui.Clamp(drop.Open.X * 4, 0, 1)); drop.Frame(dt, p, pill.Value, N.Rect(bar.H), Bar.Low); } else if (drop.IsVisible) { drop.Hide(); drop.Open.X = 0; }
                more |= !drop.Open.Rest(0.002) || drop.Open.Goal > 0 && Sung || drop.Alive && drop.Open.X > 0 || Sung && S.Pill; if (!S.Pill && drop.Open.X <= 0.004 || !S.On && drop.Open.X <= 0.004) { Part(); drop.Close(); drop = null; }
            }
            if (desk != null) { desk.Frame(dt, p, Sung && Clear(desk.Mine) && (Lyrics.Line != "" || Lyrics.Wait < 3.2)); if (!Clear(desk.Mine) && desk.IsVisible) desk.Hide(); more |= desk.Quick; }
            if (!more) { going = false; Pulse.Tick -= Beat; Part(); if (drop != null && drop.IsVisible) drop.Hide(); if (desk != null && desk.IsVisible) desk.Hide(); }
        }
        public static void Pictures()   // what it looks like at a few moments
        {
            Color a = Color.FromRgb(120, 170, 255), b = Color.FromRgb(255, 158, 120); Mon m = App.Tiler.Mons[0]; foreach (int ms in new[] { 180, 700, 1900 }) { var d = new LyricInk(46, 2, true) { Room = 1000, Width = 1080, Height = 250 }; d.Say("An example line that lights up while it is sung", "And this one comes after it", a, b); for (int i = 0; i < ms; i += 16) d.Step(0.016, i / 2600.0); App.Shoot(new Border { Child = d, Background = Ui.B(255, 38, 44, 62), Width = 1080, Height = 250 }, 1080, 250, "lyric-desk-" + ms); }
            foreach (double o in new[] { 0.25, 0.6, 1.0 }) { var d = new LyricDrop(m); d.Say("One shape with the clock", a, b); d.Open.X = d.Open.Goal = o; d.Wide.Snap(); var g = d.Take(); foreach (FrameworkElement x in ((Grid)g).Children) x.Opacity = 1; var skin = (FrameworkElement)((Grid)g).Children[0]; skin.GetType().GetField("G").SetValue(skin, LyricDrop.Shape(270, 430, 24, 31, d.Wide.X, 42, o)); skin.GetType().GetField("Under").SetValue(skin, 17.0); var ink = (LyricInk)((Grid)g).Children[1]; ink.Step(2, 0.5); ink.Opacity = Ui.Clamp((o - 0.45) / 0.4, 0, 1); ink.Clip = LyricDrop.Inside(o); ((TranslateTransform)ink.RenderTransform).Y = 31 + (42 * o - 42) / 2; var clock = Ui.T("Mon 28 Dec   10:43", 13, null, true); clock.HorizontalAlignment = HorizontalAlignment.Center; clock.VerticalAlignment = VerticalAlignment.Center; var pill = new Border { Width = 160, Height = 24, CornerRadius = new CornerRadius(12), Background = new SolidColorBrush(LyricDrop.Ground), Child = clock, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top }; ((Grid)g).Children.Add(pill); App.Shoot(new Border { Child = g, Background = Ui.B(255, 70, 84, 120), Width = 700, Height = 118 }, 700, 118, "lyric-pill-" + (int)(o * 100)); }
        }
    }

    // The small Lyrics button beside DJ. A click switches the lyrics; the arrow (or the right button) folds the other choices out under the song.
    static class LyricButton
    {
        public static Border Make(LyricFold fold)
        {
            var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) }; g.GradientStops.Add(new GradientStop(Colors.White, 0)); g.GradientStops.Add(new GradientStop(Tints.A, 0.45)); g.GradientStops.Add(new GradientStop(Tints.B, 1)); g.Freeze();
            var i = Ui.I("\uE720", 10); i.Foreground = g; var t = Ui.T("Lyrics", 10, null, true).At(3, 0, 0, 1); t.Foreground = g; var arrow = Ui.I("\uE70D", 7); arrow.Foreground = g; var turn = new RotateTransform(fold.Out ? 180 : 0); arrow.RenderTransformOrigin = new Point(0.5, 0.5); arrow.RenderTransform = turn;
            var more = new Border { Child = arrow, Background = Ui.Clear, Padding = new Thickness(4, 4, 6, 4), ToolTip = SetPaint.Tip("Where the words are shown") }; Border b = null; b = Ui.Button(Ui.Row(i, t, more), delegate { LyricSet s = Config.Now.Lyric; Flip(() => { s.On = !s.On; if (!s.Pill && !s.Desk) s.Pill = true; }); if (s.On != fold.Out) fold.Go(s.On); }, null); b.BorderBrush = g; b.BorderThickness = new Thickness(1); b.CornerRadius = new CornerRadius(9); b.Height = 18; b.Padding = new Thickness(6, 0, 0, 0); b.Cursor = Cursors.Hand;
            more.MouseLeftButtonUp += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; fold.Go(!fold.Out); }; b.MouseRightButtonUp += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; fold.Go(!fold.Out); };
            fold.Moved = delegate { if (Media.Animate) turn.BeginAnimation(RotateTransform.AngleProperty, Ui.From(turn.Angle, fold.Out ? 180 : 0, 0, 240)); else turn.Angle = fold.Out ? 180 : 0; };
            Action show = delegate { bool on = Config.Now.Lyric.On; i.Opacity = t.Opacity = on ? 1 : 0.6; b.ToolTip = SetPaint.Tip(on ? (Lyrics.Has || Lyrics.Busy ? "Lyrics off" : "No lyrics found for this song. Click to switch them off") : "Lyrics in time with the music. Halo then sends the title, artist and length of the song to lrclib.net"); }; show(); bool live = false; b.Loaded += delegate { if (!live) { live = true; Lyrics.Changed += show; } show(); }; b.Unloaded += delegate { live = false; Lyrics.Changed -= show; }; return b;
        }
        internal static void Flip(Action a) { a(); if (!App.Preview) { Config.Save(); Lyrics.Song(); } Lyrics.Say(); }
    }
    class LyricFold : Border
    {
        internal static bool Open0; public bool Out { get; private set; } public Action Moved; readonly StackPanel list = new StackPanel(); readonly List<SetToggle> keys = new List<SetToggle>(); bool live;
        public LyricFold()
        {
            ClipToBounds = true; LyricSet s = Config.Now.Lyric; Line("Under the date", "They flow out of the clock", () => s.On && s.Pill, v => { s.Pill = v; if (v) s.On = true; }); Line("On the desktop", "Large, above the dock", () => s.On && s.Desk, v => { s.Desk = v; if (v && !s.On) { s.On = true; s.Pill = false; } });
            Child = new Border { Child = list, Background = Ui.B(16, 255, 255, 255), CornerRadius = new CornerRadius(9), Padding = new Thickness(10, 5, 6, 5), Margin = new Thickness(0, 10, 0, 0), VerticalAlignment = VerticalAlignment.Top }; Out = Open0; Height = Out ? double.NaN : 0; Action show = delegate { foreach (SetToggle k in keys) k.Show(); }; Loaded += delegate { if (!live) { live = true; Lyrics.Changed += show; } }; Unloaded += delegate { live = false; Lyrics.Changed -= show; };
        }
        void Line(string name, string what, Func<bool> get, Action<bool> set)
        {
            var k = new SetToggle(get, v => LyricButton.Flip(() => { set(v); LyricSet z = Config.Now.Lyric; if (!z.Pill && !z.Desk) { z.On = false; z.Pill = true; } })) { LayoutTransform = new ScaleTransform(0.8, 0.8), IsHitTestVisible = false }; keys.Add(k); DockPanel.SetDock(k, System.Windows.Controls.Dock.Right); var w = Ui.Col(Ui.T(name, 12.5, null, false), Ui.T(what, 11, Ui.Dim, false)); w.VerticalAlignment = VerticalAlignment.Center; var d = new DockPanel { Background = Ui.Clear, Height = 38, Cursor = Cursors.Hand }; d.Children.Add(k); d.Children.Add(w); d.MouseLeftButtonUp += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; k.Flip(); }; list.Children.Add(d);
        }
        public void Go(bool to)
        {
            if (to == Out) return; Out = to; double from = ActualHeight; Measure2(); double full = Child.DesiredSize.Height, goal = to ? full : 0; if (!App.Preview) KeySound.Ui(to ? "on" : "off"); if (Moved != null) Moved(); if (!Media.Animate) { BeginAnimation(HeightProperty, null); Height = goal; return; }
            Height = goal; BeginAnimation(HeightProperty, Ui.From(from, goal, 0, to ? 260 : 190)); Ui.Fade(Child, to ? 0 : 1, to ? 1 : 0, 0, to ? 260 : 150);
        }
        void Measure2() { ((FrameworkElement)Child).Measure(new Size(Math.Max(200, ActualWidth), 1000)); }
    }
    // Under the song, only when the lyrics are on and there are none.
    class LyricNote : TextBlock
    {
        bool live; public LyricNote() { FontFamily = Ui.Font; FontSize = 11.5; Foreground = Ui.Dim; TextAlignment = TextAlignment.Center; HorizontalAlignment = HorizontalAlignment.Stretch; Margin = new Thickness(0, 8, 0, 0); TextWrapping = TextWrapping.Wrap; Loaded += delegate { if (!live) { live = true; Lyrics.Changed += Draw; } Draw(); }; Unloaded += delegate { live = false; Lyrics.Changed -= Draw; }; Draw(); }
        void Draw() { string s = App.Preview ? Fake : Lyrics.Why; Visibility = s == "" ? Visibility.Collapsed : Visibility.Visible; if (Text != s) Text = s; } internal static string Fake = "";
    }
}

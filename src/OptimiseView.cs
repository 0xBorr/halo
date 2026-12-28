using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Edge = System.Windows.Controls.Dock;

namespace Halo
{
    static class OptPaint
    {
        public static readonly Color Green = Color.FromRgb(143, 227, 169), Amber = Color.FromRgb(255, 214, 130), Orange = Color.FromRgb(255, 164, 110), Red = Color.FromRgb(255, 122, 122), Quiet = Color.FromRgb(150, 156, 172);
        public static readonly string[] Names = { "Safe", "Mild risk", "Risky", "Dangerous" };
        public static Color Of(OptTag t) { return t == OptTag.Safe ? Green : t == OptTag.Mild ? Amber : t == OptTag.Risky ? Orange : Red; }
        public static Brush B(Color c, byte a) { return Ui.B(a, c.R, c.G, c.B); }
        public static Border Pill(string s, Color c) { var t = Ui.T(s, 10.5, B(c, 255), true); return new Border { Child = t, Background = B(c, 30), BorderBrush = B(c, 60), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(7, 0, 7, 1), VerticalAlignment = VerticalAlignment.Center }; }
    }

    // The ring: one small arc for every point that counts. They light up one after the other, and a spark runs ahead of them.
    class OptRing : FrameworkElement
    {
        public class Part { public string Id, Name; public int Mark; }
        List<Part> parts = new List<Part>(); double at = 1, from; long began; bool running, once; int over = -1, score; public Action<string> Pick; public Action<string> Over; readonly EventHandler beat;
        static readonly Typeface face = new Typeface(new FontFamily("Segoe UI Variable Display, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), small = new Typeface(Ui.Font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal); static readonly Brush halo = Halo();
        static Brush Halo() { var o = new RadialGradientBrush(); o.GradientStops.Add(new GradientStop(Color.FromArgb(0, 168, 196, 255), 0.5)); o.GradientStops.Add(new GradientStop(Color.FromArgb(58, 168, 196, 255), 0.79)); o.GradientStops.Add(new GradientStop(Color.FromArgb(16, 255, 178, 140), 0.89)); o.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 178, 140), 1)); o.Freeze(); return o; }
        public OptRing() { Width = Height = 156; beat = Beat; Cursor = Cursors.Hand; Unloaded += delegate { Halt(); at = 1; }; }
        public int Score { get { return score; } }
        public void Show(List<Part> l) { bool same = parts.Count == l.Count && parts.Zip(l, (a, b) => a.Id == b.Id && a.Mark == b.Mark).All(x => x); parts = l; from = once ? score : 0; score = l.Count == 0 ? 0 : (int)Math.Round(100.0 * l.Count(p => p.Mark == 1) / l.Count); if (once && same) { InvalidateVisual(); return; } once = true; Sweep(); }
        void Sweep() { if (SetMo.Off) { at = 1; InvalidateVisual(); return; } at = 0; began = Stopwatch.GetTimestamp(); if (!running) { running = true; Pulse.Tick += beat; } }
        void Halt() { if (running) { running = false; Pulse.Tick -= beat; } }
        void Beat(object s, EventArgs e) { at = Math.Min(1, (Stopwatch.GetTimestamp() - began) / (double)Stopwatch.Frequency / (1.15 * SetMo.Pace)); InvalidateVisual(); if (at >= 1) Halt(); }
        public void Freeze(double t) { at = t; from = 0; InvalidateVisual(); }   // pictures
        static Point On(Point c, double r, double deg) { double a = (deg - 90) * Math.PI / 180; return new Point(c.X + r * Math.Cos(a), c.Y + r * Math.Sin(a)); }
        static Pen Line(Color c, byte a, double w) { var p = new Pen(OptPaint.B(c, a), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; p.Freeze(); return p; }
        static void Arc(DrawingContext d, Pen p, Point c, double r, double a, double b) { var g = new StreamGeometry(); using (var x = g.Open()) { x.BeginFigure(On(c, r, a), false, false); x.ArcTo(On(c, r, b), new Size(r, r), 0, b - a > 180, SweepDirection.Clockwise, true, false); } g.Freeze(); d.DrawGeometry(null, p, g); }
        protected override void OnRender(DrawingContext d)
        {
            var c = new Point(ActualWidth / 2, ActualHeight / 2); double r = 60; int n = parts.Count; d.DrawRectangle(Ui.Clear, null, new Rect(0, 0, ActualWidth, ActualHeight)); d.DrawEllipse(halo, null, c, 78, 78); double q = 1 - Math.Pow(1 - at, 3), head = 360 * q;
            if (n > 0) { double step = 360.0 / n, gap = Math.Min(7.5, step * 0.4); for (int i = 0; i < n; i++)
                {
                    double a = i * step + gap / 2, b = (i + 1) * step - gap / 2, lit = Ui.Clamp((head - i * step) / step, 0, 1), flash = at < 1 ? Ui.Clamp(1 - (head - (i + 1) * step) / 70, 0, 1) * (lit >= 1 ? 1 : 0) : 0; bool fine = parts[i].Mark == 1; Color k = fine ? OptPaint.Green : OptPaint.Amber; double wide = (i == over ? 9 : 6) + 2.5 * flash;
                    Arc(d, Line(Colors.White, 24, 5), c, r, a, b); if (lit <= 0) continue; if (fine || i == over) Arc(d, Line(k, (byte)(26 + 50 * flash), wide + 7), c, r, a, a + (b - a) * lit); Arc(d, Line(k, (byte)(fine ? 245 : 170), wide), c, r, a, Math.Max(a + 0.1, a + (b - a) * lit)); if (flash > 0) Arc(d, Line(Colors.White, (byte)(150 * flash), wide * 0.5), c, r, a, b);
                } }
            if (at > 0 && at < 1) { Point s = On(c, r, head); d.DrawEllipse(Ui.B(50, 200, 216, 255), null, s, 12, 12); d.DrawEllipse(Ui.B(110, 220, 230, 255), null, s, 7, 7); d.DrawEllipse(Brushes.White, null, s, 3.6, 3.6); }
            var t = new FormattedText(((int)Math.Round(from + (score - from) * q)).ToString(), CultureInfo.CurrentCulture, FlowDirection.LeftToRight, face, 38, Ui.White, 1.0); d.DrawText(t, new Point(c.X - t.Width / 2, c.Y - t.Height / 2 - 6)); var u = new FormattedText("of 100", CultureInfo.CurrentCulture, FlowDirection.LeftToRight, small, 11, Ui.Dim, 1.0); d.DrawText(u, new Point(c.X - u.Width / 2, c.Y + 17));
        }
        int Hit(Point p) { double x = p.X - ActualWidth / 2, y = p.Y - ActualHeight / 2, r = Math.Sqrt(x * x + y * y); if (parts.Count == 0 || r < 46 || r > 76) return -1; double a = (Math.Atan2(y, x) * 180 / Math.PI + 450) % 360; return Math.Min(parts.Count - 1, (int)(a / 360 * parts.Count)); }
        void Point2(int i) { if (i == over) return; over = i; InvalidateVisual(); if (Over != null) Over(i < 0 ? null : parts[i].Name); }
        protected override void OnMouseMove(MouseEventArgs e) { Point2(Hit(e.GetPosition(this))); } protected override void OnMouseLeave(MouseEventArgs e) { Point2(-1); }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { int i = Hit(e.GetPosition(this)); if (i >= 0 && Pick != null) { e.Handled = true; Pick(parts[i].Id); } }
    }

    // Quiet orbits behind the ring, drawn once.
    class OptOrbit : FrameworkElement
    {
        public OptOrbit() { IsHitTestVisible = false; ClipToBounds = true; Margin = new Thickness(-14, -12, -14, -12); }
        protected override void OnRender(DrawingContext d)
        {
            var c = new Point(92, ActualHeight / 2); for (int i = 0; i < 7; i++) { double r = 118 + i * 62 + i * i * 5; var g = new LinearGradientBrush(Color.FromArgb((byte)(40 - i * 4), 168, 196, 255), Color.FromArgb((byte)(26 - i * 3), 255, 178, 140), 60); g.Freeze(); d.DrawEllipse(null, new Pen(g, 1), c, r, r); if (ActualWidth < 560) continue; double a = (new[] { -34, 21, -14, 9, -7, 5, -3 })[i] * Math.PI / 180; var p = new Point(c.X + r * Math.Cos(a), c.Y + r * Math.Sin(a)); Color k = i % 2 == 0 ? Color.FromRgb(200, 216, 255) : Color.FromRgb(255, 196, 166); d.DrawEllipse(OptPaint.B(k, 30), null, p, 6, 6); d.DrawEllipse(OptPaint.B(k, 150), null, p, 1.8, 1.8); }
        }
    }

    // One point: a line you can open. Everything in the lower half is only built when it is opened.
    class OptRow : StackPanel
    {
        public readonly OptItem X; public OptNow Now = new OptNow(); readonly OptPage page; readonly TextBlock now, arrow; readonly Border dot, body, back; readonly RotateTransform turn = new RotateTransform(); readonly SetToggle toggle; readonly SetTap flip; public bool Open; bool busy, changed; SetTap undo;
        public OptRow(OptItem x, OptPage p)
        {
            X = x; page = p; var line = new DockPanel { Margin = new Thickness(0, 9, 0, 10), MinHeight = 34 }; dot = new Border { Width = 7, Height = 7, CornerRadius = new CornerRadius(3.5), Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center }; now = Ui.T("", 11.5, Ui.Dim, false);
            var icon = new Border { Width = 36, Child = SetPaint.Icon(x.Glyph, 15, Ui.B(205, 255, 255, 255)), VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(icon, Edge.Left); line.Children.Add(icon); arrow = SetPaint.Icon("\uE70D", 9, SetPaint.Soft); arrow.RenderTransform = turn; arrow.RenderTransformOrigin = new Point(0.5, 0.5); arrow.Margin = new Thickness(12, 0, 2, 0); DockPanel.SetDock(arrow, Edge.Right); line.Children.Add(arrow);
            if (x.Cells != null) { toggle = new SetToggle(() => Now.On == true, delegate { p.Flip(this, Now.On != true); }) { Focusable = false }; flip = new SetTap(toggle, () => { if (!busy && Now.On != null) toggle.Flip(); }, 1, 20) { Padding = new Thickness(5, 3, 5, 3), CornerRadius = new CornerRadius(15), VerticalAlignment = VerticalAlignment.Center, Pushes = false }; DockPanel.SetDock(flip, Edge.Right); line.Children.Add(flip); }
            else if (x.LinkText != null) { var go = SetTap.Button(x.LinkText, () => p.Follow(x), 0); DockPanel.SetDock(go, Edge.Right); go.Margin = new Thickness(8, 0, 0, 0); line.Children.Add(go); }
            var pill = OptPaint.Pill(OptPaint.Names[(int)x.Tag], OptPaint.Of(x.Tag)); pill.Margin = new Thickness(8, 1, 0, 0); var top = new DockPanel { LastChildFill = false }; var title = Ui.T(x.Title, 13, null, false); var fit = new Fit(title, pill); top.Children.Add(fit); var second = new DockPanel { Margin = new Thickness(0, 2, 0, 0) }; DockPanel.SetDock(dot, Edge.Left); second.Children.Add(dot); second.Children.Add(now); var text = Ui.Col(fit = Again(top, fit), second); text.VerticalAlignment = VerticalAlignment.Center; line.Children.Add(text);
            var tap = new SetTap(line, () => Unfold(!Open, true), 1, 12) { Padding = new Thickness(14, 0, 12, 0), Pushes = false, CornerRadius = new CornerRadius(9) }; body = new Border { Visibility = Visibility.Collapsed, ClipToBounds = true }; back = new Border { Child = Ui.Col(tap, body), Background = Ui.Clear, CornerRadius = new CornerRadius(9) }; Children.Add(back);
        }
        static Fit Again(DockPanel p, Fit f) { p.Children.Remove(f); return f; }
        // A name with its tag behind it; the name gives way first.
        class Fit : Panel
        {
            public Fit(UIElement a, UIElement b) { Children.Add(a); Children.Add(b); }
            protected override Size MeasureOverride(Size s) { InternalChildren[1].Measure(s); double w = InternalChildren[1].DesiredSize.Width; InternalChildren[0].Measure(new Size(Math.Max(0, s.Width - w), s.Height)); return new Size(InternalChildren[0].DesiredSize.Width + w, Math.Max(InternalChildren[0].DesiredSize.Height, InternalChildren[1].DesiredSize.Height)); }
            protected override Size ArrangeOverride(Size s) { double a = Math.Min(InternalChildren[0].DesiredSize.Width, Math.Max(0, s.Width - InternalChildren[1].DesiredSize.Width)); InternalChildren[0].Arrange(new Rect(0, 0, a, s.Height)); InternalChildren[1].Arrange(new Rect(a, 0, InternalChildren[1].DesiredSize.Width, s.Height)); return s; }
        }
        public void Say(OptNow n, bool byHalo)
        {
            Now = n; changed = byHalo; busy = false; now.Text = n.Text + (byHalo ? "  \u00B7  changed by Halo" : ""); now.ToolTip = SetPaint.Tip(now.Text); Color c = byHalo ? Ui.Accent : n.Mark == 1 ? OptPaint.Green : n.Mark == 2 && X.Counts ? OptPaint.Amber : OptPaint.Quiet; dot.Background = OptPaint.B(c, 255);
            if (toggle != null) { flip.Opacity = n.On == null ? 0.35 : 1; flip.IsHitTestVisible = n.On != null; toggle.Show(); } if (undo != null) undo.Visibility = byHalo ? Visibility.Visible : Visibility.Collapsed;
        }
        public void Busy(bool on) { busy = on; if (flip != null) flip.Opacity = on ? 0.5 : 1; if (on) now.Text = X.Admin ? "Waiting for Windows' question\u2026" : "Changing\u2026"; }
        static UIElement Fact(string name, string text, Color? c) { var g = new Grid { Margin = new Thickness(0, 0, 0, 9) }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(112) }); g.ColumnDefinitions.Add(new ColumnDefinition()); var a = Ui.T(name, 12, c == null ? Ui.Dim : OptPaint.B(c.Value, 255), false); a.VerticalAlignment = VerticalAlignment.Top; var b = SetPaint.Wrap(text, 12, Ui.B(215, 255, 255, 255), false); Grid.SetColumn(b, 1); g.Children.Add(a); g.Children.Add(b); return g; }
        void Build()
        {
            var s = new StackPanel { Margin = new Thickness(50, 4, 24, 14) }; s.Children.Add(Fact("What it does", X.What, null)); s.Children.Add(Fact("What to expect", X.Expect, null)); if (X.Risk != "") s.Children.Add(Fact(X.Tag == OptTag.Safe ? "Good to know" : "What can go wrong", X.Risk, X.Tag == OptTag.Safe ? (Color?)null : OptPaint.Of(X.Tag)));
            string needs = string.Join(", ", new[] { X.Admin ? "administrator rights" : "", X.Restart ? "a restart" : "" }.Where(t => t != "")); if (needs != "") s.Children.Add(Fact("Needs", char.ToUpperInvariant(needs[0]) + needs.Substring(1) + ".", null)); if (X.Tag == OptTag.Dangerous) s.Children.Add(Fact("Halo", "Only shows this. There is no switch for it here, on purpose.", null));
            var foot = new WrapPanel { Margin = new Thickness(108, 1, 0, 0) }; string url = X.Source; var src = new SetTap(Ui.Row(SetPaint.Icon("\uE71B", 11, Ui.Dim), Ui.T(X.SourceName, 12, Ui.Dim, false).At(7, 0, 0, 1)), () => page.Web(url), 1, 26) { Padding = new Thickness(4, 4, 8, 5), ToolTip = SetPaint.Tip(new Uri(url).Host) }; foot.Children.Add(src);
            if (X.Cells != null) { undo = SetTap.Button("Undo", () => page.Undo(this), 0); undo.Margin = new Thickness(8, 0, 0, 0); undo.Visibility = changed ? Visibility.Visible : Visibility.Collapsed; undo.ToolTip = SetPaint.Tip("Puts back the exact value from before Halo changed it"); foot.Children.Add(undo); } s.Children.Add(foot); body.Child = s;
        }
        public void Unfold(bool on, bool glide)
        {
            if (on == Open) return; Open = on; if (on && body.Child == null) Build(); SetMo.To(turn, RotateTransform.AngleProperty, on ? 180 : 0, glide ? 260 : 0, true); back.Background = on ? Ui.B(10, 255, 255, 255) : Ui.Clear; if (!glide || SetMo.Off) { body.BeginAnimation(HeightProperty, null); body.Height = double.NaN; body.Visibility = on ? Visibility.Visible : Visibility.Collapsed; return; }
            double start = body.Visibility == Visibility.Visible ? body.ActualHeight : 0; body.Visibility = Visibility.Visible; body.Child.Measure(new Size(Math.Max(100, ActualWidth), double.PositiveInfinity)); var a = new DoubleAnimation(start, on ? body.Child.DesiredSize.Height : 0, Ui.Ms((int)(230 * SetMo.Pace))) { EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut } };
            a.Completed += delegate { if (Open != on) return; body.BeginAnimation(HeightProperty, null); body.Height = double.NaN; if (!on) body.Visibility = Visibility.Collapsed; }; body.BeginAnimation(HeightProperty, a); if (on) SetMo.Enter((FrameworkElement)body.Child, -8, 0);
        }
        public bool Fits(string q) { return q == "" || q.Split(' ').All(w => (X.Title + " " + X.What + " " + X.Expect + " " + X.Group + " " + OptPaint.Names[(int)X.Tag] + " " + X.Id).IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0); }
        public void Flash() { var b = new SolidColorBrush(Color.FromArgb(70, 168, 196, 255)); back.Background = b; SetMo.Tint(b, Color.FromArgb(10, 255, 255, 255), 900); }
    }

    // The page in the task manager.
    class OptPage : Grid
    {
        public readonly List<OptRow> Rows = new List<OptRow>(); readonly List<UIElement[]> groups = new List<UIElement[]>(); readonly OptRing ring = new OptRing(); readonly TextBlock head, sub, none; readonly SetTap all, back; readonly SetScroll scroll; readonly StackPanel stack = new StackPanel { Margin = new Thickness(28, 18, 28, 28), MaxWidth = 780 }; readonly List<SetTap> chips = new List<SetTap>(); readonly FrameworkElement myths; Grid cover; OptDeck deck; string part = "";
        public void Group(string g) { part = g; Paint(); }
        public Action<string> Go; int tag = -1; string find = "", told = ""; List<OptItem> changed = new List<OptItem>(); bool reading, again, working; public string Asked { get { return cover == null ? "" : (string)cover.Tag; } } public Action Yes; public Func<string, bool> Opens;   // tests

        public OptPage()
        {
            head = Ui.T("Looking at your PC\u2026", 19, null, true); head.FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI"); head.TextWrapping = TextWrapping.Wrap; sub = SetPaint.Wrap("Nothing here changes by itself.", 12.5, Ui.Dim, false).At(0, 5, 0, 14); sub.MinHeight = 34; all = SetTap.Button("Apply all safe ones", AskAll, 1); back = SetTap.Button("Undo everything", AskBack, 0); back.Margin = new Thickness(0, 0, 0, 6); all.Margin = new Thickness(0, 0, 8, 6);
            var right = Ui.Col(head, sub, new WrapPanel { Children = { all, back } }); right.VerticalAlignment = VerticalAlignment.Center; right.Margin = new Thickness(20, 0, 8, 0); var hero = new DockPanel(); DockPanel.SetDock(ring, Edge.Left); hero.Children.Add(ring); hero.Children.Add(right); var glow = new RadialGradientBrush { Center = new Point(0.12, 0.5), GradientOrigin = new Point(0.12, 0.5), RadiusX = 0.75, RadiusY = 1.5 }; glow.GradientStops.Add(new GradientStop(Color.FromArgb(40, 138, 170, 255), 0)); glow.GradientStops.Add(new GradientStop(Color.FromArgb(18, 255, 178, 140), 0.55)); glow.GradientStops.Add(new GradientStop(Color.FromArgb(10, 255, 255, 255), 1)); glow.Freeze();
            var both = new Grid(); both.Children.Add(new OptOrbit()); both.Children.Add(hero); stack.Children.Add(new Border { Child = both, Background = glow, BorderBrush = Ui.B(28, 255, 255, 255), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(14, 12, 14, 12) });
            deck = new OptDeck(this); stack.Children.Add(deck); var bar = new WrapPanel { Margin = new Thickness(0, 14, 0, 2) }; for (int i = -1; i < 4; i++) { int t = i; var l = Ui.T(i < 0 ? "All" : OptPaint.Names[i], 12.5, null, false); var count = Ui.T(OptList.All.Count(x => t < 0 || (int)x.Tag == t).ToString(), 11.5, Ui.Dim, false).At(7, 0, 0, 0); var row = i < 0 ? Ui.Row(l, count) : Ui.Row(new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Background = OptPaint.B(OptPaint.Of((OptTag)i), 255), Margin = new Thickness(0, 1, 7, 0) }, l, count); var b = new SetTap(row, () => Filter(t), 14, 34) { CornerRadius = new CornerRadius(14), Padding = new Thickness(12, 4, 12, 5), Margin = new Thickness(0, 0, 7, 6), BorderBrush = Brushes.Transparent }; chips.Add(b); bar.Children.Add(b); } stack.Children.Add(bar);
            foreach (string g in OptList.Groups) { var title = Ui.T(g, 13, null, true).At(4, 14, 0, 8); var card = new StackPanel(); foreach (OptItem x in OptList.All.Where(y => y.Group == g)) { var r = new OptRow(x, this); Rows.Add(r); card.Children.Add(r); } var box = new Border { Child = card, Background = SetPaint.Card, BorderBrush = SetPaint.Rim, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(3) }; stack.Children.Add(title); stack.Children.Add(box); groups.Add(new UIElement[] { title, box, card }); }
            myths = Myths(); stack.Children.Add(myths); none = Ui.T("Nothing found", 13, Ui.Dim, false).At(4, 30, 0, 0); none.HorizontalAlignment = HorizontalAlignment.Center; none.Visibility = Visibility.Collapsed; stack.Children.Add(none); scroll = new SetScroll(stack); Children.Add(scroll); Paint();
            ring.Pick = id => { part = ""; Filter(-1); OptRow r = Rows.Find(x => x.X.Id == id); if (r == null) return; r.Unfold(true, true); r.Flash(); Dispatcher.BeginInvoke(new Action(() => scroll.Reveal(r, true)), System.Windows.Threading.DispatcherPriority.Background); }; ring.Over = s => sub.Text = s ?? told; PreviewKeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape && cover != null) { e.Handled = true; Shut(); } }; Loaded += delegate { Look(); }; if (App.Preview) Look();
        }
        FrameworkElement Myths()
        {
            var s = new StackPanel(); s.Children.Add(Ui.Row(SetPaint.Icon("\uE946", 14, OptPaint.B(OptPaint.Quiet, 255)), Ui.T("Myths", 13, null, true).At(9, 0, 0, 0))); s.Children.Add(SetPaint.Wrap("Popular tweaks that do nothing, or the opposite of what they promise. Halo does not offer them.", 12, Ui.Dim, false).At(0, 4, 0, 10));
            foreach (string[] m in OptList.Myths) { string url = m[2]; var n = Ui.T(m[0], 12.5, Ui.B(190, 255, 255, 255), false); n.TextDecorations = TextDecorations.Strikethrough; n.HorizontalAlignment = HorizontalAlignment.Left; s.Children.Add(new SetTap(Ui.Col(n, SetPaint.Wrap(m[1], 12, Ui.Dim, false).At(0, 2, 0, 0)), () => Web(url), 1, 16) { Padding = new Thickness(9, 6, 9, 7), Margin = new Thickness(-10, 0, -10, 0), Pushes = false, ToolTip = SetPaint.Tip("Source: " + new Uri(url).Host) }); }
            return new Border { Child = s, Background = Ui.B(8, 255, 255, 255), BorderBrush = SetPaint.Rim, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(18, 14, 18, 10), Margin = new Thickness(0, 18, 0, 0) };
        }

        // ---- reading
        class Seen { public Dictionary<string, OptNow> Now = new Dictionary<string, OptNow>(); public List<OptItem> Changed = new List<OptItem>(); }
        static Seen Read()
        {
            var s = new Seen(); OptFacts f = OptFacts.Read(); foreach (OptItem x in OptList.All) try { s.Now[x.Id] = x.See(f); } catch (Exception e) { Log.Write("optimise, " + x.Id + ": " + e.Message); s.Now[x.Id] = new OptNow(0, "Cannot be read"); } try { s.Changed = Opt.Changed(); } catch (Exception e) { Log.Write("optimise-undo.json: " + e.Message); } return s;
        }
        public void Look()
        {
            if (App.Preview) { Take(Read()); return; } if (reading) { again = true; return; } reading = true;
            Task.Run(() => { Seen s = null; try { s = Read(); } catch (Exception e) { Log.Write("optimise: " + e); } Dispatcher.BeginInvoke(new Action(delegate { reading = false; if (s != null) Take(s); if (again) { again = false; Look(); } })); });
        }
        public static List<OptRing.Part> Parts(IEnumerable<KeyValuePair<OptItem, OptNow>> l) { return l.Where(p => p.Key.Counts && p.Value.Mark != 0).Select(p => new OptRing.Part { Id = p.Key.Id, Name = p.Key.Title + ": " + p.Value.Text, Mark = p.Value.Mark }).ToList(); }
        void Take(Seen s)
        {
            changed = s.Changed; foreach (OptRow r in Rows) r.Say(s.Now[r.X.Id], changed.Contains(r.X)); var parts = Parts(Rows.Select(r => new KeyValuePair<OptItem, OptNow>(r.X, r.Now))); ring.Show(parts); int bad = parts.Count(p => p.Mark == 2);
            head.Text = bad == 0 ? "Everything safe is in place" : bad == 1 ? "One thing could be better" : bad + " things could be better"; told = parts.Count(p => p.Mark == 1) + " of " + parts.Count + " points are fine." + (changed.Count > 0 ? " Halo changed " + changed.Count + "." : " Halo has changed nothing."); sub.Text = told; Dim(all, Todo().Count > 0); Dim(back, changed.Count > 0); deck.Fresh();
        }
        static void Dim(SetTap b, bool on) { b.Opacity = on ? 1 : 0.4; b.IsHitTestVisible = on; b.Focusable = on; }
        public List<OptItem> Todo() { return Rows.Where(r => r.X.Counts && r.X.Cells != null && r.Now.On == false).Select(r => r.X).ToList(); }

        // ---- filter and search
        public void Filter(int t) { tag = t; Paint(); } public void Find(string s) { find = (s ?? "").Trim(); Paint(); }
        void Paint()
        {
            for (int i = 0; i < chips.Count; i++) { bool on = i - 1 == tag; chips[i].BorderBrush = on ? (i == 0 ? (Brush)Ui.B(150, 255, 255, 255) : OptPaint.B(OptPaint.Of((OptTag)(i - 1)), 190)) : Brushes.Transparent; }
            int seen = 0; foreach (UIElement[] g in groups) { int n = 0; foreach (OptRow r in ((StackPanel)g[2]).Children) { bool on = (tag < 0 || (int)r.X.Tag == tag) && (part == "" || r.X.Group == part || find != "") && r.Fits(find); r.Visibility = on ? Visibility.Visible : Visibility.Collapsed; if (on) n++; } g[0].Visibility = g[1].Visibility = n > 0 ? Visibility.Visible : Visibility.Collapsed; seen += n; } deck.Visibility = find == "" ? Visibility.Visible : Visibility.Collapsed; myths.Visibility = tag < 0 && part == "" && find == "" ? Visibility.Visible : Visibility.Collapsed; none.Visibility = seen == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        public int Visible { get { return Rows.Count(r => r.Visibility == Visibility.Visible); } }

        // ---- changing
        public void Flip(OptRow r, bool on)
        {
            if (working) return; if (on && r.X.Tag >= OptTag.Risky) { Ask(r.X.Title, OptPaint.Names[(int)r.X.Tag], OptPaint.Of(r.X.Tag), new[] { r.X.Risk, "What you may gain: " + r.X.Expect, r.X.Restart ? "It counts after a restart. Undo puts the old value back." : "Undo puts the old value back." }, null, "Switch it on anyway", true, () => Run(new[] { new KeyValuePair<OptItem, bool>(r.X, true) }, false)); return; }
            Run(new[] { new KeyValuePair<OptItem, bool>(r.X, on) }, false);
        }
        public void Undo(OptRow r) { if (!working) Run(new[] { new KeyValuePair<OptItem, bool>(r.X, false) }, true); }
        void AskAll() { var l = Todo(); if (l.Count == 0 || working) return; int n = l.Count(x => x.Admin); Ask("Apply " + l.Count + (l.Count == 1 ? " safe change?" : " safe changes?"), "Safe", OptPaint.Green, new[] { "Halo saves the present values first, so you can undo each one." + Prompts(n) }, l, "Apply", false, () => Run(l.Select(x => new KeyValuePair<OptItem, bool>(x, true)).ToArray(), false)); }
        void AskBack() { var l = changed.ToList(); if (l.Count == 0 || working) return; int n = l.Count(x => x.Admin); Ask("Undo " + l.Count + (l.Count == 1 ? " change?" : " changes?"), null, OptPaint.Quiet, new[] { "Everything Halo changed here goes back to exactly what it was." + Prompts(n) + (l.Any(x => x.Restart) ? " Some of it counts after a restart." : "") }, l, "Undo everything", false, () => Run(l.Select(x => new KeyValuePair<OptItem, bool>(x, false)).ToArray(), true)); }
        static string Prompts(int n) { return n == 0 ? "" : " Windows will ask for administrator rights once."; }
        internal void Run(KeyValuePair<OptItem, bool>[] l, bool undo)
        {
            working = true; Dim(all, false); Dim(back, false); foreach (var p in l) { OptRow r = Rows.Find(x => x.X == p.Key); if (r != null) r.Busy(true); }
            Func<string> work = delegate { var bad = new List<string>(); var many = l.Where(p => p.Key.Admin).ToArray(); if (many.Length > 1) { string all1 = Opt.Many(many, undo); if (all1 != "") bad.Add(all1 == Opt.Cancelled ? "Stopped. What needs administrator rights was not changed." : all1); } foreach (var p in many.Length > 1 ? l.Where(q => !q.Key.Admin) : l) { string s = undo ? Opt.Undo(p.Key.Id) : Opt.Set(p.Key.Id, p.Value); if (s == Opt.Cancelled) { bad.Add("Stopped. Nothing more was changed."); break; } if (s != "") bad.Add(p.Key.Title + ": " + s); } return string.Join("\n", bad); };
            Action<string> end = delegate(string bad) { working = false; Look(); bool boot = l.Any(p => p.Key.Restart); if (bad != "") Ask("Not everything worked", null, OptPaint.Amber, new[] { bad }, null, null, false, null); else if (boot) Ask("Restart when it suits you", null, OptPaint.Green, new[] { "The change is saved and counts after the next restart of the PC." }, null, null, false, null); };
            if (App.Preview) { end(work()); return; } Task.Run(() => { string bad; try { bad = work(); } catch (Exception e) { Log.Write("optimise: " + e); bad = e.Message; } Dispatcher.BeginInvoke(new Action(delegate { end(bad); })); });
        }

        // ---- links
        public void Follow(OptItem x)
        {
            Action open = delegate { string t = x.Target; if (Opens != null && Opens(t)) return; if (t.StartsWith("halo:")) { if (Go != null) Go(t.Substring(5)); } else if (t.StartsWith("set:")) SettingsHub.Open(t.Substring(4)); else if (App.Preview) return; else if (t == "nvidia:") Apps.Open("shell:AppsFolder\\NVIDIACorp.NVIDIAControlPanel_56jybvy8sckqj!NVIDIACorp.NVIDIAControlPanel", null); else Apps.Open(t, null); };
            if (x.Tag == OptTag.Dangerous) Ask(x.Title, "Dangerous", OptPaint.Red, new[] { "If you switch this off: " + char.ToLowerInvariant(x.Risk[0]) + x.Risk.Substring(1), "What you may gain: " + x.Expect, "Halo changes nothing. It only opens the page." }, null, "Open the page", true, open); else open();
        }
        public void Web(string url) { if (Opens != null && Opens(url)) return; if (!App.Preview && url.StartsWith("https://")) Apps.Open(url, null); }

        // ---- the question over the page
        void Shut() { if (cover == null) return; var c = cover; cover = null; Yes = null; scroll.IsHitTestVisible = true; if (SetMo.Off) { Children.Remove(c); return; } c.IsHitTestVisible = false; var a = Ui.Ease(0, 150); a.Completed += delegate { Children.Remove(c); }; c.BeginAnimation(OpacityProperty, a); }
        internal void Ask(string title, string tagName, Color c, string[] text, List<OptItem> list, string yes, bool careful, Action then)
        {
            Shut(); var s = new StackPanel(); var t = SetPaint.Wrap(title, 17, null, true); if (tagName != null) { var p = OptPaint.Pill(tagName, c); p.HorizontalAlignment = HorizontalAlignment.Left; p.Margin = new Thickness(0, 0, 0, 9); s.Children.Add(p); } s.Children.Add(t.At(0, 0, 0, 8)); foreach (string x in text) s.Children.Add(SetPaint.Wrap(x, 12.5, Ui.B(200, 255, 255, 255), false).At(0, 0, 0, 8));
            if (list != null) { var l = new StackPanel(); foreach (OptItem x in list) { var row = new DockPanel { Margin = new Thickness(12, 7, 12, 7) }; if (x.Admin) { var a = SetPaint.Icon("\uEA18", 12, Ui.Dim); a.ToolTip = SetPaint.Tip("Needs administrator rights"); DockPanel.SetDock(a, Edge.Right); row.Children.Add(a); } var g = SetPaint.Icon(x.Glyph, 13, Ui.B(205, 255, 255, 255)).At(0, 0, 11, 0); DockPanel.SetDock(g, Edge.Left); row.Children.Add(g); row.Children.Add(Ui.T(x.Title, 12.5, null, false)); l.Children.Add(row); } s.Children.Add(new Border { Child = new SetScroll(l) { MaxHeight = 230 }, Background = SetPaint.Well, CornerRadius = new CornerRadius(9), Margin = new Thickness(0, 4, 0, 6), Padding = new Thickness(0, 4, 0, 4) }); }
            Action ok = delegate { Shut(); if (then != null) then(); }; var no = SetTap.Button(yes == null ? "Close" : "Cancel", Shut, 0); var row2 = yes == null ? Ui.Row(no) : Ui.Row(no, SetTap.Button(yes, ok, careful ? 2 : 1).At(8, 0, 0, 0)); row2.HorizontalAlignment = HorizontalAlignment.Right; row2.Margin = new Thickness(0, 10, 0, 0); s.Children.Add(row2);
            var card = new Border { Child = s, Width = Math.Min(430, Math.Max(280, ActualWidth - 40)), Background = SetPaint.Panel, BorderBrush = OptPaint.B(c, 110), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(22, 20, 20, 18), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; card.MouseLeftButtonUp += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; };
            cover = new Grid { Background = Ui.B(150, 12, 13, 19), Tag = title + "\n" + string.Join("\n", text) }; cover.Children.Add(card); cover.MouseLeftButtonUp += delegate { Shut(); }; Yes = yes == null ? (Action)null : ok; Children.Add(cover); scroll.IsHitTestVisible = false; if (!SetMo.Off) { Ui.Fade(cover, 0, 1, 0, 160); SetMo.Enter(card, 16, 0); } if (!App.Preview) no.Focus();
        }
        public void ScrollTo(double y) { scroll.Go(y, false); } public void Still(double t) { ring.Freeze(t); }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Halo
{
    class ToolCol { public string Name; public double Wide, Least; public bool Right; public ToolCol(string name, double wide) { Name = name; Wide = wide; } }   // Wide: pixels, or below 10 a share of what is left. Least: the list must be this wide to show it
    class ToolRow
    {
        public object Tag; public string Key = "", Glyph, Sub; public string[] Cells; public object[] Order; public Brush Ink, Mark; public bool Head, Faint; public int Depth, Fold;   // Fold: 0 nothing below it, 1 closed, 2 open. Order: what a column sorts by, when that is not its text
        internal FormattedText[] Text; internal FormattedText Below, Pic; internal double At = -1;
        public ToolRow(string key, object tag, params string[] cells) { Key = key; Tag = tag; Cells = cells; }
    }

    // A list or a tree of any length. Only the rows you see are drawn, so ten thousand registry keys are as quick as ten.
    class ToolList : FrameworkElement
    {
        static readonly Typeface face = new Typeface(Ui.Font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), bold = new Typeface(Ui.Font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), glyphs = new Typeface(Ui.Icons, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        static readonly Brush soft = Ui.B(165, 255, 255, 255), low = Ui.B(105, 255, 255, 255), hot = Ui.B(14, 255, 255, 255), pick = Ui.B(32, 255, 255, 255), rail = Ui.B(70, 255, 255, 255);
        readonly ToolCol[] cols; List<ToolRow> rows = new List<ToolRow>(); double[] top = { 0 }; readonly DrawingVisual ink = new DrawingVisual(); public double High = 36; public bool Tree, CanSort; public string Empty = ""; string picked = "", over = ""; int sort = -1; bool up; double scroll, target, grabY, grabAt; bool run, drag; TimeSpan last; string typed = ""; DateTime typedAt; readonly bool named; double[] wide = new double[0];
        public Action<ToolRow> Chosen, Opened, Folded; public Action<ToolRow> Menu; public Func<Key, ToolRow, bool> Keys;
        public ToolList(params ToolCol[] c) { cols = c; named = c.Any(x => !string.IsNullOrEmpty(x.Name)); Focusable = true; FocusVisualStyle = null; ClipToBounds = true; AddVisualChild(ink); SizeChanged += delegate { Widths(); Clamp(); Draw(); }; Unloaded += delegate { Halt(); }; }
        protected override int VisualChildrenCount { get { return 1; } } protected override Visual GetVisualChild(int i) { return ink; }
        protected override void OnRender(DrawingContext d) { d.DrawRectangle(Ui.Clear, null, new Rect(0, 0, ActualWidth, ActualHeight)); }
        double Top { get { return named ? 34 : 4; } } double Room { get { return Math.Max(0, ActualHeight - Top); } } double Most { get { return Math.Max(0, top[top.Length - 1] + 8 - Room); } }
        public List<ToolRow> Rows { get { return rows; } } public ToolRow Row { get { return picked == "" ? null : rows.Find(r => r.Key == picked); } } public string Picked { get { return picked; } }

        double Tall(ToolRow r) { return r.Head ? 36 : r.Sub != null ? 50 : High; }
        // keep: stay where you are, for the same list with fresh numbers.
        public void Show(List<ToolRow> l, bool keep)
        {
            rows = l; if (sort >= 0) Order(); Measure2(); if (!keep) scroll = target = 0; if (picked != "" && !rows.Exists(r => r.Key == picked)) { picked = ""; if (Chosen != null) Chosen(null); } Clamp(); Draw();
        }
        void Measure2() { top = new double[rows.Count + 1]; for (int i = 0; i < rows.Count; i++) top[i + 1] = top[i] + Tall(rows[i]); }
        void Clamp() { target = Ui.Clamp(target, 0, Most); scroll = Ui.Clamp(scroll, 0, Most); }
        void Widths()
        {
            var w = new double[cols.Length]; double room = ActualWidth - 28, parts = 0; for (int i = 0; i < cols.Length; i++) { if (cols[i].Least > ActualWidth) continue; if (cols[i].Wide >= 10) { w[i] = cols[i].Wide; room -= w[i]; } else parts += cols[i].Wide; }
            for (int i = 0; i < cols.Length; i++) if (cols[i].Least <= ActualWidth && cols[i].Wide < 10) w[i] = Math.Max(40, room * cols[i].Wide / parts); wide = w; foreach (ToolRow r in rows) r.Text = null;
        }
        public void Refresh(ToolRow r) { r.Text = null; r.Below = null; r.Pic = null; Draw(); }

        // ---- drawing
        static FormattedText Say(string s, double size, Brush b, Typeface f, double max) { if (s != null && s.Length > 400) s = s.Substring(0, 400); if (s != null && s.IndexOfAny(new[] { '\r', '\n', '\t' }) >= 0) s = s.Replace("\r\n", " \u00B7 ").Replace('\n', ' ').Replace('\r', ' ').Replace('\t', ' '); var t = new FormattedText(s ?? "", CultureInfo.CurrentCulture, FlowDirection.LeftToRight, f, size, b, null, TextFormattingMode.Display) { MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis }; if (max > 0) t.MaxTextWidth = max; return t; }
        int First(double y) { int a = 0, b = rows.Count; while (a < b) { int m = (a + b) / 2; if (top[m + 1] <= y) a = m + 1; else b = m; } return a; }
        public void Draw()
        {
            double w = ActualWidth, h = ActualHeight; if (w < 20 || h < 10) return; if (wide.Length != cols.Length) Widths();
            using (var d = ink.RenderOpen())
            {
                if (rows.Count == 0) { if (Empty != "") { var t = Say(Empty, 13, soft, face, w - 40); d.DrawText(t, new Point((w - t.Width) / 2, Top + Math.Min(60, Room / 3))); } }
                d.PushClip(new RectangleGeometry(new Rect(0, Top, w, Room))); for (int i = First(scroll); i < rows.Count && top[i] - scroll < Room; i++) Paint(d, rows[i], Math.Round(Top + top[i] - scroll), w); d.Pop();
                if (named)
                {
                    double x = 14; for (int i = 0; i < cols.Length; i++) { if (wide[i] <= 0) continue; var t = Say(cols[i].Name, 11.5, i == sort ? Ui.White : soft, i == sort ? bold : face, wide[i] - 10); double tx = cols[i].Right ? x + wide[i] - 10 - t.Width : x + (i == 0 && !Tree && rows.Exists(r => r.Glyph != null) ? 30 : 0); d.DrawText(t, new Point(tx, 11)); if (i == sort) d.DrawText(Say(up ? "\uE70D" : "\uE70E", 7.5, soft, glyphs, 0), new Point(tx + t.Width + 5, 15)); x += wide[i]; }
                    d.DrawRectangle(SetPaint.Hair, null, new Rect(12, Top - 3, w - 24, 1));
                }
                if (Most > 0) { double th = Math.Max(30, Room * Room / (top[top.Length - 1] + 8)); d.DrawRoundedRectangle(rail, null, new Rect(w - 6, Top + (Room - th) * scroll / Most, 4, th), 2, 2); }
            }
        }
        void Paint(DrawingContext d, ToolRow r, double y, double w)
        {
            double h = Tall(r); if (r.Head) { if (r.Text == null) r.Text = new[] { Say(r.Cells[0], 12.5, soft, bold, w - 90), r.Cells.Length > 1 ? Say(r.Cells[1], 12.5, low, face, 0) : null }; d.DrawText(r.Text[0], new Point(14, y + h - 25)); if (r.Text[1] != null) d.DrawText(r.Text[1], new Point(22 + r.Text[0].Width, y + h - 25)); return; }
            bool sel = r.Key == picked, on = r.Key == over; if (sel) { d.DrawRoundedRectangle(pick, null, new Rect(6, y + 1, w - 18, h - 2), 7, 7); d.DrawRoundedRectangle(SetPaint.Accent, null, new Rect(6, y + h / 2 - 8, 3, 16), 1.5, 1.5); } else if (on) d.DrawRoundedRectangle(hot, null, new Rect(6, y + 1, w - 18, h - 2), 7, 7);
            double x = 14, lead = 0; if (Tree) { lead = r.Depth * 16 + 16; if (r.Fold != 0) { var a = Say(r.Fold == 2 ? "\uE70D" : "\uE76C", 8.5, low, glyphs, 0); d.DrawText(a, new Point(x + lead - 11 - a.Width / 2, y + h / 2 - a.Height / 2)); } }
            if (r.Glyph != null) { if (r.Pic == null) r.Pic = Say(r.Glyph, Tree ? 13 : 15, r.Mark ?? soft, glyphs, 0); d.DrawText(r.Pic, new Point(x + lead + 10 - r.Pic.Width / 2, y + h / 2 - r.Pic.Height / 2)); lead += Tree ? 24 : 30; }
            if (r.Text == null || r.At != w) { r.At = w; r.Text = new FormattedText[cols.Length]; for (int i = 0; i < cols.Length && i < r.Cells.Length; i++) if (wide[i] > 0) { double room = wide[i] - 10 - (i == 0 ? lead : 0); r.Text[i] = Say(r.Cells[i], i == 0 ? 13 : 12.5, r.Faint ? low : i == 0 ? r.Ink ?? Ui.White : soft, face, Math.Max(12, room)); } r.Below = r.Sub == null ? null : Say(r.Sub, 11.5, low, face, Math.Max(12, wide[0] - 10 - lead)); }
            for (int i = 0; i < cols.Length; i++) { FormattedText t = r.Text[i]; if (wide[i] <= 0) continue; if (t != null) { double ty = i == 0 && r.Below != null ? y + 7 : y + h / 2 - t.Height / 2; d.DrawText(t, new Point(cols[i].Right ? x + wide[i] - 10 - t.Width : x + (i == 0 ? lead : 0), ty)); if (i == 0 && r.Below != null) d.DrawText(r.Below, new Point(x + lead, y + 27)); } x += wide[i]; }
        }

        // ---- moving
        void Go() { if (SetMo.Off) { scroll = target; Draw(); return; } if (run) return; run = true; last = TimeSpan.MinValue; CompositionTarget.Rendering += Frame; }
        void Halt() { if (!run) return; run = false; CompositionTarget.Rendering -= Frame; }
        void Frame(object o, EventArgs e) { TimeSpan t = ((RenderingEventArgs)e).RenderingTime; if (t == last) return; double dt = last == TimeSpan.MinValue ? 0.008 : Ui.Clamp((t - last).TotalSeconds, 0.001, 0.05); last = t; if (Math.Abs(target - scroll) < 0.5) { scroll = target; Halt(); } else scroll += (target - scroll) * (1 - Math.Exp(-dt * 20)); Draw(); }
        public void Bring(string key, bool middle) { int i = rows.FindIndex(r => r.Key == key); if (i < 0) return; double y = top[i], h = top[i + 1] - y; if (middle && (y < target || y + h > target + Room)) target = y - (Room - h) / 2; else if (y < target) target = y; else if (y + h > target + Room) target = y + h - Room; target = Ui.Clamp(target, 0, Most); Go(); }
        public void Pick(string key, bool tell) { picked = key ?? ""; Draw(); if (tell && Chosen != null) Chosen(Row); }

        // ---- sorting: inside each heading, so groups stay together
        void Order()
        {
            int c = sort; Comparison<ToolRow> by = (a, b) => { object x = a.Order != null && c < a.Order.Length ? a.Order[c] : null, y = b.Order != null && c < b.Order.Length ? b.Order[c] : null; if (x != null || y != null) return x == null ? 1 : y == null ? -1 : Comparer<object>.Default.Compare(x, y); return string.Compare(c < a.Cells.Length ? a.Cells[c] : "", c < b.Cells.Length ? b.Cells[c] : "", StringComparison.CurrentCultureIgnoreCase); };
            var o = new List<ToolRow>(); var part = new List<ToolRow>(); Action flush = delegate { var s = part.Select((r, i) => new { R = r, I = i }).ToList(); s.Sort((a, b) => { int v = by(a.R, b.R); if (up) v = -v; return v != 0 ? v : a.I - b.I; }); o.AddRange(s.Select(z => z.R)); part.Clear(); }; foreach (ToolRow r in rows) if (r.Head) { flush(); o.Add(r); } else part.Add(r); flush(); rows = o;
        }

        // ---- pointer and keys
        int Hit(Point p) { if (p.Y < Top || p.X > ActualWidth - 10 && Most > 0) return -1; double y = p.Y - Top + scroll; int i = First(y); return i < rows.Count ? i : -1; }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            Point p = e.GetPosition(this); if (drag) { double th = Math.Max(30, Room * Room / Math.Max(1, top[top.Length - 1])); scroll = target = Ui.Clamp(grabAt + (p.Y - grabY) * Most / Math.Max(1, Room - th), 0, Most); Draw(); return; } int i = Hit(p); string k = i < 0 || rows[i].Head ? "" : rows[i].Key; if (k != over) { over = k; Draw(); }
        }
        protected override void OnMouseLeave(MouseEventArgs e) { if (over != "") { over = ""; Draw(); } }
        protected override void OnMouseWheel(MouseWheelEventArgs e) { if (Most <= 0) return; e.Handled = true; target = Ui.Clamp(target - e.Delta * 0.95, 0, Most); Go(); }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            e.Handled = true; Focus(); Point p = e.GetPosition(this); if (Most > 0 && p.X > ActualWidth - 10 && p.Y > Top) { drag = true; grabY = p.Y; grabAt = scroll; CaptureMouse(); return; }
            if (named && p.Y < Top - 2) { if (!CanSort) return; double x = 14; for (int c = 0; c < cols.Length; c++) { if (wide[c] <= 0) continue; if (p.X < x + wide[c]) { if (sort == c) up = !up; else { sort = c; up = false; } Order(); Measure2(); Draw(); return; } x += wide[c]; } return; }
            int i = Hit(p); if (i < 0) { Pick("", true); return; } ToolRow r = rows[i]; if (r.Head) return; bool arrow = Tree && r.Fold != 0 && p.X >= 14 + r.Depth * 16 - 6 && p.X < 14 + r.Depth * 16 + 16; if (arrow) { if (Folded != null) Folded(r); return; }
            if (r.Key != picked) Pick(r.Key, true); if (e.ClickCount == 2) { if (Opened != null) Opened(r); else if (r.Fold != 0 && Folded != null) Folded(r); }
        }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (drag) { drag = false; ReleaseMouseCapture(); } }
        protected override void OnMouseRightButtonUp(MouseButtonEventArgs e) { e.Handled = true; Focus(); int i = Hit(e.GetPosition(this)); ToolRow r = i < 0 || rows[i].Head ? null : rows[i]; if (r != null && r.Key != picked) Pick(r.Key, true); if (Menu != null) Menu(r); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            ToolRow now = Row; if (Keys != null && Keys(e.Key, now)) { e.Handled = true; return; } int at = rows.IndexOf(now), page = Math.Max(1, (int)(Room / High) - 1), to = -1, step = 1;
            if (e.Key == Key.Down) to = at + 1; else if (e.Key == Key.Up) { to = at < 0 ? 0 : at - 1; step = -1; } else if (e.Key == Key.PageDown) to = Math.Min(rows.Count - 1, at + page); else if (e.Key == Key.PageUp) { to = Math.Max(0, at - page); step = -1; } else if (e.Key == Key.Home) to = 0; else if (e.Key == Key.End) { to = rows.Count - 1; step = -1; }
            else if (Tree && now != null && e.Key == Key.Right) { e.Handled = true; if (now.Fold == 1 && Folded != null) Folded(now); else if (now.Fold == 2 && at + 1 < rows.Count) Choose(at + 1); return; }
            else if (Tree && now != null && e.Key == Key.Left) { e.Handled = true; if (now.Fold == 2 && Folded != null) Folded(now); else for (int i = at - 1; i >= 0; i--) if (rows[i].Depth < now.Depth) { Choose(i); break; } return; }
            else if (e.Key == Key.Enter && now != null) { e.Handled = true; if (Opened != null) Opened(now); else if (now.Fold != 0 && Folded != null) Folded(now); return; } else return;
            e.Handled = true; while (to >= 0 && to < rows.Count && rows[to].Head) to += step; if (to >= 0 && to < rows.Count) Choose(to);
        }
        void Choose(int i) { Pick(rows[i].Key, true); Bring(picked, false); }
        // Typing jumps to the next row that begins with it.
        protected override void OnTextInput(TextCompositionEventArgs e)
        {
            if (string.IsNullOrEmpty(e.Text) || char.IsControl(e.Text[0]) || rows.Count == 0) return; if ((DateTime.UtcNow - typedAt).TotalSeconds > 1) typed = ""; typedAt = DateTime.UtcNow; bool again = typed == e.Text; if (!again) typed += e.Text; int from = Math.Max(0, rows.IndexOf(Row)) + (typed.Length == 1 ? 1 : 0);
            for (int k = 0; k < rows.Count; k++) { int i = (from + k) % rows.Count; if (!rows[i].Head && rows[i].Cells[0] != null && rows[i].Cells[0].StartsWith(typed, StringComparison.CurrentCultureIgnoreCase)) { e.Handled = true; Choose(i); return; } }
        }
    }

    // Names with values beside them, to read and to select. For details.
    class ToolFacts : System.Windows.Controls.StackPanel
    {
        readonly double name; public ToolFacts(double w) { name = w; }
        public static System.Windows.Controls.TextBox Text(string s, Brush b) { return new System.Windows.Controls.TextBox { Text = s ?? "", IsReadOnly = true, TextWrapping = TextWrapping.Wrap, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(0), Margin = new Thickness(-2, 0, 0, 0), Foreground = b ?? Ui.White, CaretBrush = Ui.White, SelectionBrush = Ui.B(255, 120, 150, 210), FontFamily = Ui.Font, FontSize = 12.5, FocusVisualStyle = null, IsTabStop = false, ContextMenu = null }; }
        public void Add(string n, string v) { Add(n, v, null); }
        public void Add(string n, string v, Brush b)
        {
            if (string.IsNullOrWhiteSpace(v)) return; var g = new System.Windows.Controls.Grid { Margin = new Thickness(0, 0, 0, 7) }; g.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition { Width = new GridLength(name) }); g.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition()); var t = SetPaint.Wrap(n, 12.5, Ui.Dim, false); t.VerticalAlignment = VerticalAlignment.Top; t.Margin = new Thickness(0, 0, 10, 0); g.Children.Add(t); var x = Text(v, b); System.Windows.Controls.Grid.SetColumn(x, 1); g.Children.Add(x); Children.Add(g);
        }
    }
}

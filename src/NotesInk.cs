using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Halo
{
    // Lies over the text of a note and draws the red lines and what was searched for. Only what is in view is looked at, and only after you stop typing.
    class NoteInk : FrameworkElement
    {
        readonly TextBox box; readonly DrawingVisual ink = new DrawingVisual(); readonly DispatcherTimer rest = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) }; readonly Dictionary<string, List<int[]>> known = new Dictionary<string, List<int[]>>(); readonly HashSet<string> wrong = new HashSet<string>(StringComparer.Ordinal); int turn; bool posted, typing;
        public bool Quiet;   // no spelling here: a log or settings file
        public List<int> Hits = new List<int>(); public int HitLength, Hit = -1;
        static readonly Pen red = Make(Ui.B(255, 255, 86, 86)); static readonly Brush found = Ui.B(70, 255, 214, 92), now = Ui.B(130, 255, 170, 60); static readonly Regex word = new Regex(@"[\p{L}\p{M}][\p{L}\p{M}'\u2019-]*", RegexOptions.Compiled);
        static Pen Make(Brush b) { var p = new Pen(b, 1.25) { LineJoin = PenLineJoin.Round }; p.Freeze(); return p; }
        public NoteInk(TextBox t)
        {
            box = t; IsHitTestVisible = false; ClipToBounds = true; AddVisualChild(ink); rest.Tick += delegate { rest.Stop(); typing = false; Look(); };
            box.TextChanged += delegate { typing = true; Soon(); Again(); }; box.SizeChanged += delegate { Soon(); Again(); }; box.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(delegate { Draw(); Again(); })); box.SelectionChanged += delegate { if (!typing) Soon(); }; IsVisibleChanged += delegate { if (IsVisible) { Soon(); Again(); } };
        }
        protected override int VisualChildrenCount { get { return 1; } } protected override Visual GetVisualChild(int i) { return ink; } protected override Size MeasureOverride(Size s) { return new Size(0, 0); }
        bool Spells { get { return Config.Now.Notes.Spell && !Quiet; } }
        void Again() { rest.Stop(); if (Spells) rest.Start(); else typing = false; }
        public void Soon() { if (posted) return; posted = true; Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate { posted = false; Draw(); })); }
        // Another language, or a word was learned: everything is looked at again.
        public void Fresh() { turn++; known.Clear(); wrong.Clear(); Soon(); Again(); }
        public void Stop() { turn++; rest.Stop(); }

        // The lines of text that are in view: place in the note and text. Very long ones are left alone.
        List<KeyValuePair<int, string>> View()
        {
            var l = new List<KeyValuePair<int, string>>(); if (!box.IsVisible && !App.Preview || box.ActualHeight < 5) return l; int a = box.GetFirstVisibleLineIndex(), b = box.GetLastVisibleLineIndex(); if (a < 0 || b < a) return l; string t = box.Text; int from = box.GetCharacterIndexFromLineIndex(a), to = Math.Min(t.Length, box.GetCharacterIndexFromLineIndex(b) + box.GetLineLength(b)); if (from < 0) return l;
            from = from == 0 ? 0 : t.LastIndexOf('\n', from - 1) + 1; while (from <= to && from < t.Length) { int e = t.IndexOf('\n', from); if (e < 0) e = t.Length; int n = e - from; if (n > 1 && n < 20000) l.Add(new KeyValuePair<int, string>(from, t.Substring(from, n))); from = e + 1; } return l;
        }
        void Look()
        {
            if (!Spells) return; var todo = View().Select(x => x.Value).Where(x => !known.ContainsKey(x)).Distinct().ToList(); if (todo.Count == 0) { Draw(); return; } if (App.Preview) return; int my = turn; var want = Spelling.Wanted;
            Spelling.Do(e => { var got = todo.Select(x => new KeyValuePair<string, List<int[]>>(x, e.Check(x, want))).ToList(); Dispatcher.BeginInvoke(new Action(delegate { if (my != turn) return; if (known.Count > 1500) known.Clear(); if (wrong.Count > 5000) wrong.Clear(); foreach (var k in got) { known[k.Key] = k.Value; foreach (int[] x in k.Value) wrong.Add(k.Key.Substring(x[0], x[1])); } Draw(); })); });
        }
        // The mistakes in one line. While it has not been looked at yet, words that were wrong elsewhere keep their red line, so nothing flickers while you type.
        List<int[]> Wrong(string line) { List<int[]> l; if (known.TryGetValue(line, out l)) return l; if (wrong.Count == 0) return new List<int[]>(); return word.Matches(line).Cast<Match>().Where(m => wrong.Contains(m.Value)).Select(m => new[] { m.Index, m.Length }).ToList(); }
        // The word with a red line at this place; null = none.
        public int[] At(int i) { if (!Spells) return null; foreach (var v in View()) if (i >= v.Key && i <= v.Key + v.Value.Length) foreach (int[] x in Wrong(v.Value)) if (i >= v.Key + x[0] && i <= v.Key + x[0] + x[1]) return new[] { v.Key + x[0], x[1] }; return null; }

        // Where a piece of text stands, one box for every line it runs over.
        IEnumerable<Rect> Boxes(int a, int b)
        {
            for (int i = 0; i < 200 && a < b; i++)
            {
                int line = box.GetLineIndexFromCharacterIndex(a); if (line < 0) yield break; int end = Math.Min(b, box.GetCharacterIndexFromLineIndex(line) + box.GetLineLength(line)); if (end <= a) yield break; Rect r = box.GetRectFromCharacterIndex(a), s = box.GetRectFromCharacterIndex(end - 1, true); if (r.IsEmpty || s.IsEmpty) yield break; if (r.Bottom > 0 && r.Top < ActualHeight) yield return new Rect(r.X, r.Y, Math.Max(2, s.X - r.X), r.Height); a = end;
            }
        }
        void Draw()
        {
            using (DrawingContext d = ink.RenderOpen())
                try
                {
                    if (!box.IsVisible && !App.Preview || box.Text.Length == 0) return; int a = box.GetFirstVisibleLineIndex(), z = box.GetLastVisibleLineIndex(); if (a < 0 || z < a) return; int from = box.GetCharacterIndexFromLineIndex(a), to = box.GetCharacterIndexFromLineIndex(z) + box.GetLineLength(z);
                    if (HitLength > 0) { int i = Hits.BinarySearch(from - HitLength); if (i < 0) i = ~i; for (; i < Hits.Count && Hits[i] < to; i++) if (Hits[i] + HitLength <= box.Text.Length) foreach (Rect r in Boxes(Hits[i], Hits[i] + HitLength)) d.DrawRoundedRectangle(i == Hit ? now : found, null, r, 3, 3); }
                    if (!Spells) return; int caret = box.CaretIndex; bool busy = typing && box.IsKeyboardFocused;
                    foreach (var v in View()) foreach (int[] x in Wrong(v.Value)) { int s = v.Key + x[0], e = s + x[1]; if (e <= from || s >= to || e > box.Text.Length || busy && caret >= s && caret <= e) continue; foreach (Rect r in Boxes(s, e)) Wave(d, r.X, r.Right, Math.Round(r.Bottom) - 1.5); }   // the word you are typing is left alone
                }
                catch (InvalidOperationException) { } catch (ArgumentException) { }   // the text is being laid out: the next picture has it
        }
        static void Wave(DrawingContext d, double a, double b, double y)
        {
            var g = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) { c.BeginFigure(new Point(a, y), false, false); bool up = true; for (double x = a + 2; x < b; x += 2, up = !up) c.LineTo(new Point(x, up ? y - 2 : y), true, true); } g.Freeze(); d.DrawGeometry(null, red, g);
        }
    }

    // Ctrl+F in a note.
    class NoteFind : Border
    {
        readonly TextBox box; readonly NoteInk ink; readonly SetField field; readonly TextBlock count = Ui.T("", 12, Ui.Dim, false); readonly DispatcherTimer soon = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) }; readonly Action back; public string Said { get { return count.Text; } }
        public NoteFind(TextBox t, NoteInk i, Action close)
        {
            box = t; ink = i; back = close; field = new SetField("", "Find in this note", "\uE721", null, false) { Width = 230 }; count.MinWidth = 70; count.TextAlignment = TextAlignment.Center; count.Margin = new Thickness(10, 0, 6, 0); var prev = SetTap.Glyph("\uE70E", "Previous (Shift+Enter)", () => Move(-1), 11); var next = SetTap.Glyph("\uE70D", "Next (Enter)", () => Move(1), 11); var shut = SetTap.Glyph("\uE711", "Close (Esc)", Close, 11); foreach (var b in new[] { prev, next, shut }) { b.Focusable = false; b.VerticalAlignment = VerticalAlignment.Center; }
            var row = Ui.Row(field, count, prev, next, shut); row.HorizontalAlignment = HorizontalAlignment.Right; Child = row; Margin = new Thickness(0, 0, 0, 8); Visibility = Visibility.Collapsed; soon.Tick += delegate { soon.Stop(); Search(false); }; field.Box.TextChanged += delegate { Search(true); }; box.TextChanged += delegate { if (On) { soon.Stop(); soon.Start(); } };
            field.Box.PreviewKeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter) { e.Handled = true; Move((Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? -1 : 1); } };
        }
        public bool On { get { return Visibility == Visibility.Visible; } }
        public string Word { get { return field.Box.Text; } set { field.Box.Text = value; } }
        public void Open() { string s = box.SelectedText; Visibility = Visibility.Visible; if (s != "" && s.Length < 80 && s.IndexOf('\n') < 0) field.Box.Text = s; field.Box.Focus(); field.Box.SelectAll(); Search(true); }
        public void Close() { if (!On) return; Visibility = Visibility.Collapsed; soon.Stop(); ink.Hits = new List<int>(); ink.HitLength = 0; ink.Hit = -1; ink.Soon(); back(); }
        void Search(bool go)
        {
            if (!On) return; string q = field.Box.Text; ink.Hits = NoteText.Matches(box.Text, q, 20000); ink.HitLength = q.Length; ink.Hit = NoteText.Nearest(ink.Hits, box.SelectionStart); Say(); if (go) Show(); ink.Soon();
        }
        void Say() { count.Text = field.Box.Text == "" ? "" : ink.Hits.Count == 0 ? "Not found" : (ink.Hit + 1) + " of " + ink.Hits.Count; }
        void Show() { if (ink.Hit < 0) return; int at = ink.Hits[ink.Hit]; box.Select(at, ink.HitLength); int l = box.GetLineIndexFromCharacterIndex(at); if (l >= 0) box.ScrollToLine(l); }
        public void Move(int d) { int n = ink.Hits.Count; if (n == 0) return; ink.Hit = (ink.Hit + d + n) % n; Say(); Show(); ink.Soon(); }
    }
}

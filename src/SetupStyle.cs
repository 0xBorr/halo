using System; using System.Collections.Generic; using System.Linq; using System.Windows; using System.Windows.Controls; using System.Windows.Media; using System.Windows.Threading; using Edge = System.Windows.Controls.Dock;
namespace Halo
{
    partial class SetupView
    {
        // ================================================================ the list of steps at the left
        const double Rail = 236; readonly Border rail = new Border { Width = Rail, HorizontalAlignment = HorizontalAlignment.Left, Background = Ui.B(12, 255, 255, 255), BorderBrush = Ui.B(22, 255, 255, 255), BorderThickness = new Thickness(0, 0, 1, 0), Padding = new Thickness(18, 30, 18, 20) };
        static readonly string[] book = { "hello", "Welcome", "\uE80F", "style", "Style", "\uE771", "theme", "Colours", "\uE790", "motion", "Movement", "\uE945", "parts", "Parts of Halo", "\uE73A", "clean", "Keep or reset", "\uE777", "bloat", "Debloat", "\uE74D", "apps", "Apps", "\uE896", "pace", "Speed", "\uEC4A", "drivers", "Drivers", "\uE950", "guide", "Keys", "\uE765", "last", "Finish", "\uE73E" };
        void Steer(int now)
        {
            var list = new StackPanel(); int total = 0, done = 0; for (int i = 0; i < Steps.Count; i++)
            {
                if (i != now && Steps[i].Skip()) continue; total++; if (i <= now) done++; int at = Array.IndexOf(book, Steps[i].Id); if (at < 0) continue; string id = Steps[i].Id, head = id == "hello" ? "Make it yours" : id == "clean" ? "This PC" : id == "guide" ? "Ready" : null; if (head != null) list.Children.Add(Ui.T(head, 11.5, Ui.B(120, 255, 255, 255), true).At(12, list.Children.Count == 0 ? 0 : 14, 0, 5));
                bool past = i < now || Finished, on = i == now; var mark = new Grid { Width = 26, Height = 26 }; mark.Children.Add(new System.Windows.Shapes.Ellipse { Fill = past ? Ui.B(40, SetPaint.Accent.Color.R, SetPaint.Accent.Color.G, SetPaint.Accent.Color.B) : Brushes.Transparent, Stroke = on || past ? (Brush)SetPaint.Accent : Ui.B(50, 255, 255, 255), StrokeThickness = on ? 1.8 : 1 }); var g = SetPaint.Icon(past ? "\uE73E" : book[at + 2], past ? 10 : 12, on || past ? (Brush)SetPaint.Accent : Ui.B(150, 255, 255, 255)); g.HorizontalAlignment = HorizontalAlignment.Center; g.VerticalAlignment = VerticalAlignment.Center; mark.Children.Add(g);
                int k = i; var row = Ui.Row(mark, Ui.T(book[at + 1], 13.5, on ? Ui.White : Ui.B(185, 255, 255, 255), on).At(12, 0, 0, 1)); var tap = new SetTap(row, delegate { if (!Finished && k != At) Show(k); }, (byte)(on ? 26 : 1), 20) { Padding = new Thickness(8, 6, 8, 6), CornerRadius = new CornerRadius(19), Margin = new Thickness(0, 0, 0, 2), Pushes = false }; System.Windows.Automation.AutomationProperties.SetName(tap, Steps[i].Title); list.Children.Add(tap);
            }
            var foot = Ui.Col(new Bar2 { Part = total < 2 ? 1 : (done - 1) / (double)(total - 1), Height = 4 }, Ui.T(Finished ? "All done" : done + " of " + total, 12, Ui.Dim, false).At(2, 8, 0, 0)); DockPanel.SetDock(foot, Edge.Bottom); var brand = Ui.Row(new Logo(30), Ui.T("Halo", 17, null, true).At(10, 0, 0, 1)).At(6, 0, 0, 22); DockPanel.SetDock(brand, Edge.Top); var d = new DockPanel(); d.Children.Add(brand); d.Children.Add(foot.At(4, 12, 4, 0)); d.Children.Add(new SetScroll(list)); rail.Child = d;
        }
        class Bar2 : FrameworkElement { public double Part; protected override void OnRender(DrawingContext d) { d.DrawRoundedRectangle(Ui.B(34, 255, 255, 255), null, new Rect(0, 0, ActualWidth, ActualHeight), 2, 2); d.DrawRoundedRectangle(SetPaint.Accent, null, new Rect(0, 0, Math.Max(4, ActualWidth * Part), ActualHeight), 2, 2); } }

        // ================================================================ the first page shows what Halo can be
        FrameworkElement Show8()
        {
            var a = new StylePicture { S = Styles.All[0] }; var b = new StylePicture { Opacity = 0 }; var name = Ui.T(Styles.All[0].Name, 13, null, true); var g = new Grid { Height = 214 }; g.Children.Add(a); g.Children.Add(b); g.Children.Add(new Border { Child = name, Background = Ui.B(170, 14, 16, 22), CornerRadius = new CornerRadius(13), Padding = new Thickness(12, 4, 12, 5), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(12) });
            int n = 0; bool front = false; var beat = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2.8) }; beat.Tick += delegate { if (!g.IsVisible) { beat.Stop(); return; } n = (n + 1) % Styles.All.Length; StylePicture up = front ? a : b, low = front ? b : a; up.S = Styles.All[n]; Ui.Fade(up, 0, 1, 0, 420); Ui.Fade(low, 1, 0, 160, 420); front = !front; name.Text = Styles.All[n].Name; }; g.IsVisibleChanged += delegate { if (g.IsVisible && !App.Preview && !SetMo.Off) beat.Start(); else beat.Stop(); };
            return new Border { Child = g, CornerRadius = new CornerRadius(16), BorderBrush = SetHalo.Rim, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 0, 18), MaxWidth = 940 };
        }

        // ================================================================ which way of working
        SetupStep StyleStep()
        {
            var big = new StylePicture(); var name = Ui.T("", 17, null, true); var what = SetPaint.Wrap("", 13, Ui.B(185, 255, 255, 255), false); var cards = new List<Choice>(); DeskStyle now = Styles.Now(); string mine = Config.Now.Style ?? (First ? null : "halo");
            Action<DeskStyle> see = s => { big.S = s; name.Text = s == now ? "Your desktop now" : s.Name; what.Text = s == now ? "Leave it like this, or pick another one below" : s.What; }; Action mark = delegate { for (int i = 0; i < cards.Count; i++) cards[i].On = Plan.Style == Styles.All[i]; see(Plan.Style ?? now); };
            foreach (DeskStyle x in Styles.All) { DeskStyle s = x; Choice c = null; c = new Choice(Ui.Col(Styles.Tagged(new StylePicture { S = s, Height = 92 }, s.Id == "halo"), Ui.T(s.Name, 13, null, true).At(3, 8, 0, 1)), delegate { Plan.Take(s); mark(); SetMo.Tint(SetPaint.Accent, SetupTheme.Of(s.Accent), 260); SetMo.Tint(SetPaint.Ink, SetPaint.On(SetupTheme.Of(s.Accent)), 260); }, 7); c.Over = () => see(s); c.MouseLeave += delegate { see(Plan.Style ?? now); }; cards.Add(c); }
Action<int> leaf = d => { int n = Array.IndexOf(Styles.All, Plan.Style); n = n < 0 ? d > 0 ? 0 : Styles.All.Length - 1 : (n + d + Styles.All.Length) % Styles.All.Length; cards[n].Go(); };
            var shelf = new Shelf(cards, 176); Action was = mark; mark = delegate { was(); int n = Array.IndexOf(Styles.All, Plan.Style); if (n >= 0) shelf.See(n); }; var frame = Leaf(big, leaf); Action size = () => frame.Height = Math.Max(130, Math.Min(400, ActualHeight - 440)); relay.Add(size); SizeChanged += delegate { size(); };
            return new SetupStep { Id = "style", Title = "How do you like to work?", Sub = "A style sets the bar, the dock, the windows and the colours at once. You can change every part of it later, and go back.", Top = Ui.Col(frame, Ui.Col(name, what.At(0, 2, 0, 0)).At(4, 11, 0, 12)).At(0, 0, 14, 0), Body = shelf, Enter = delegate { if (Plan.Style == null && First) Plan.Take(Styles.Find("halo")); mark(); } };
        }

        // A large picture with an arrow at both sides. The wheel leafs too.
        static Border Leaf(FrameworkElement pic, Action<int> go)
        {
            var g = new Grid(); g.Children.Add(pic); foreach (int d in new[] { -1, 1 }) { int way2 = d; var b = new SetTap(SetPaint.Icon(d < 0 ? "\uE76B" : "\uE76C", 15, Ui.White), () => go(way2), 1, 60) { Width = 44, Height = 44, CornerRadius = new CornerRadius(22), HorizontalAlignment = d < 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center }; ((FrameworkElement)b.Child).HorizontalAlignment = HorizontalAlignment.Center; System.Windows.Automation.AutomationProperties.SetName(b, d < 0 ? "The one before" : "The next one"); g.Children.Add(new Border { Child = b, Width = 44, Height = 44, CornerRadius = new CornerRadius(22), Background = Ui.B(150, 14, 16, 22), HorizontalAlignment = b.HorizontalAlignment, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 12, 0) }); }
            int turned = 0; g.Background = Ui.Clear; g.MouseWheel += delegate(object s, System.Windows.Input.MouseWheelEventArgs e) { e.Handled = true; if (unchecked(Environment.TickCount - turned) < 140) return; turned = Environment.TickCount; go(e.Delta < 0 ? 1 : -1); };
            return new Border { Child = g, CornerRadius = new CornerRadius(16), BorderBrush = SetHalo.Rim, BorderThickness = new Thickness(1) };
        }
        // One row that glides left and right: with the wheel, the arrows at its ends, or by itself to what you chose.
        class Shelf : Grid
        {
            readonly Border window = new Border { ClipToBounds = true }; readonly Canvas floor = new Canvas(); readonly StackPanel row = new StackPanel { Orientation = Orientation.Horizontal }; readonly TranslateTransform at = new TranslateTransform(); readonly SetTap back, on; readonly double wide; double goal; int want = -1;
            public Shelf(IEnumerable<Choice> l, double each)
            {
                wide = each + 10; VerticalAlignment = VerticalAlignment.Top; Margin = new Thickness(0, 0, 0, 8); foreach (Choice c in l) { c.Width = each; c.Margin = new Thickness(0, 0, 10, 0); row.Children.Add(c); } row.RenderTransform = at; floor.Children.Add(row); window.Child = floor; Background = Ui.Clear;
                ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38) }); ColumnDefinitions.Add(new ColumnDefinition()); ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38) }); Children.Add(window); SetColumn(window, 1);
                back = SetTap.Glyph("\uE76B", "Back", () => Slide(goal - Page()), 13); on = SetTap.Glyph("\uE76C", "Further", () => Slide(goal + Page()), 13); foreach (SetTap t in new[] { back, on }) { t.VerticalAlignment = VerticalAlignment.Center; t.CornerRadius = new CornerRadius(15); Children.Add(t); } SetColumn(on, 2); on.HorizontalAlignment = HorizontalAlignment.Right; back.HorizontalAlignment = HorizontalAlignment.Left;
                MouseWheel += delegate(object s, System.Windows.Input.MouseWheelEventArgs e) { e.Handled = true; Slide(goal - Math.Sign(e.Delta) * wide); }; SizeChanged += delegate { row.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); floor.Height = row.DesiredSize.Height; if (want >= 0) See(want); else Slide(goal); };
            }
            protected override Size MeasureOverride(Size a) { row.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); floor.Height = row.DesiredSize.Height; return base.MeasureOverride(a); }
            double Room { get { return window.ActualWidth; } } double Page() { return Math.Max(wide, Math.Floor(Room / wide) * wide); } double All { get { return row.Children.Count * wide - 10; } }
            void Slide(double x) { double end = Math.Max(0, All - Room); goal = Math.Max(0, Math.Min(end, x)); SetMo.To(at, TranslateTransform.XProperty, -goal, 320, false); back.Opacity = goal > 1 ? 1 : 0.25; on.Opacity = goal < end - 1 ? 1 : 0.25; }
            public void See(int n) { want = n; if (Room < 1) return; double l = n * wide, r = l + wide - 10; if (l < goal + 1 || r > goal + Room - 1) Slide(l - (Room - wide) / 2); else Slide(goal); }
        }
    }
}

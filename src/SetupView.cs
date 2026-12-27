using System; using System.Collections.Generic; using System.Linq; using System.Threading.Tasks; using System.Windows; using System.Windows.Controls; using System.Windows.Controls.Primitives; using System.Windows.Input; using System.Windows.Media; using Edge = System.Windows.Controls.Dock;
namespace Halo
{
    // One step of the setup screen. Top stays in place, Body scrolls.
    class SetupStep { public string Id, Title, Sub; public UIElement Top, Body; public Action Enter = delegate { }; public Func<string> Next = () => "Next"; public Func<bool> Leave = () => true, Skip = () => false; public bool Fill; }   // Leave: false = something has to be answered first. Fill: Body scrolls by itself. Skip: not needed after what was chosen

    // The whole setup screen without its window, so it can be drawn and tested. Nothing is changed before Finish, except apps that you told it to install or remove.
    partial class SetupView : Grid
    {
        public readonly SetupPlan Plan = new SetupPlan(); public readonly SetupQueue Queue; public readonly bool First; public Action OnClose = delegate { }; public bool Finished; public int At; public readonly List<SetupStep> Steps = new List<SetupStep>();
        readonly Grid mid = new Grid(), stage = new Grid(), ask = new Grid(); readonly StackPanel dots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; readonly TextBlock title, sub; readonly Border back = new Border { Width = 190 }, next = new Border { Width = 190 }; readonly StackPanel head; SetTap go; bool narrow; Action askNo;
        public bool Narrow { get { return narrow; } }
        static readonly FontFamily Display = new FontFamily("Segoe UI Variable Display, Segoe UI");

        public SetupView(SetupQueue q, bool first)
        {
            Queue = q; First = first; SetPaint.Glide(); FontSet(); Background = Night(); ClipToBounds = true; Children.Add(new SetupRing()); Children.Add(rail);
            title = Ui.T("", 28, null, true); title.FontFamily = Display; sub = SetPaint.Wrap("", 13.5, Ui.B(175, 255, 255, 255), false).At(0, 5, 0, 0); head = Ui.Col(title, sub).At(2, 0, 2, 18);
            mid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); mid.RowDefinitions.Add(new RowDefinition()); mid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); mid.Children.Add(head); SetRow(stage, 1); stage.Margin = new Thickness(0, 0, -14, 0); mid.Children.Add(stage);
            var foot = new Grid { Height = 44, Margin = new Thickness(0, 18, 0, 0) }; back.HorizontalAlignment = HorizontalAlignment.Left; next.HorizontalAlignment = HorizontalAlignment.Right; foot.Children.Add(dots); foot.Children.Add(back); foot.Children.Add(next); SetRow(foot, 2); mid.Children.Add(foot);
            mid.MaxWidth = 940; Children.Add(mid); var shut = SetTap.Glyph("\uE8BB", "Close", Close, 11); shut.HorizontalAlignment = HorizontalAlignment.Right; shut.VerticalAlignment = VerticalAlignment.Top; shut.Margin = new Thickness(0, 14, 16, 0); Children.Add(shut); ask.Visibility = Visibility.Collapsed; Children.Add(ask);
            Plan.First = first; if (first) foreach (SetupPart p in SetupParts.Shown) Plan.Parts[p.Id] = p.Best;   // everything on, except the sounds of keyboard and mouse
            if (Plan.Parts.ContainsKey("files")) Plan.Parts["files"] = true;   // Halo Files is on, also when you run the setup again; you can switch it off in the step with the parts
            Steps.Add(Hello()); Steps.Add(StyleStep()); Steps.Add(Theme()); Steps.Add(Motion()); Steps.Add(Parts()); int slim = Steps.Count; Steps.Add(SlimStep()); Steps.Insert(slim, Clean()); Steps.Add(AppsStep()); Steps.Add(PaceStep()); Steps.Add(DriverStep()); Steps.Add(GuideStep()); Steps.Add(Last());
            SizeChanged += delegate { Fit(); }; Queue.Changed += Moved; Show(0); Study();
        }
        void FontSet() { System.Windows.Documents.TextElement.SetForeground(this, Ui.White); System.Windows.Documents.TextElement.SetFontFamily(this, Ui.Font); }
        static Brush Night() { var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0.4, 1) }; g.GradientStops.Add(new GradientStop(Color.FromArgb(248, 23, 27, 38), 0)); g.GradientStops.Add(new GradientStop(Color.FromArgb(250, 15, 17, 24), 1)); g.Freeze(); return g; }
        void Fit()
        {
            double w = ActualWidth, h = ActualHeight; bool low = h < 700, small = w < 860; mid.Margin = new Thickness(small ? 24 : 56, low ? 28 : 48, small ? 24 : 56, low ? 18 : 40); bool wide = w >= 1080; rail.Visibility = wide ? Visibility.Visible : Visibility.Collapsed; dots.Visibility = wide ? Visibility.Collapsed : Visibility.Visible; if (wide) mid.Margin = new Thickness(Rail + 48, low ? 28 : 48, 56, low ? 18 : 36); mid.MaxHeight = h > 1200 ? 940 : double.PositiveInfinity; title.FontSize = low ? 23 : 28; head.Margin = new Thickness(2, 0, 44, low ? 11 : 18);
            if (small != narrow) { narrow = small; Relay(); }
        }
        public void Gone() { Queue.Changed -= Moved; SetPaint.Glide(); }

        // ---------------------------------------------------------------- moving through the steps
        public void To(string id) { int n = Steps.FindIndex(s => s.Id == id); if (n >= 0 && !Finished) Show(n); }
        public void Show(int n)
        {
            n = Math.Max(0, Math.Min(Steps.Count - 1, n)); int from = At; At = n; SetupStep s = Steps[n]; title.Text = s.Title; sub.Text = s.Sub ?? ""; sub.Visibility = string.IsNullOrEmpty(s.Sub) ? Visibility.Collapsed : Visibility.Visible;
            foreach (UIElement e in stage.Children) { var old = e as Panel; if (old != null) old.Children.Clear(); } stage.Children.Clear(); var page = new DockPanel(); if (s.Top != null) { DockPanel.SetDock(s.Top, Edge.Top); page.Children.Add(s.Top); } page.Children.Add(s.Fill ? s.Body : Roll(s)); stage.Children.Add(page);
            dots.Children.Clear(); int shown = 0, all0 = 0; for (int i = 0; i < Steps.Count; i++) { if (i != n && Steps[i].Skip()) continue; all0++; if (i <= n) shown++; } string[] brief = { "hello", "Start", "style", "Style", "clean", "Keep or reset", "bloat", "Debloat", "theme", "Colours", "motion", "Movement", "parts", "Parts", "apps", "Apps", "pace", "Speed", "drivers", "Drivers", "guide", "Keys", "last", "Finish" }; int bi = Array.IndexOf(brief, s.Id); for (int i = 0; i < Steps.Count; i++) { if (i != n && Steps[i].Skip()) continue; int k = i; var dot = i == n ? new Border { Height = 24, CornerRadius = new CornerRadius(12), Background = SetHalo.Lit(), BorderBrush = SetPaint.Accent, BorderThickness = new Thickness(1), Padding = new Thickness(11, 2, 11, 3), Child = Ui.T((bi < 0 ? "" : brief[bi + 1] + "  \u00B7  ") + shown + " of " + all0, 12, null, true) } : new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), VerticalAlignment = VerticalAlignment.Center, Background = i < n ? Ui.B(120, 255, 255, 255) : Ui.B(46, 255, 255, 255) }; var tap = new Border { Child = dot, Background = Ui.Clear, Padding = new Thickness(4, 10, 4, 10), ToolTip = SetPaint.Tip(Steps[i].Title) }; tap.MouseLeftButtonUp += delegate { if (!Finished) Show(k); }; dots.Children.Add(tap); }
            Steer(n); back.Child = n == 0 || Finished ? null : Quiet("Back", Back2); if (back.Child != null) ((FrameworkElement)back.Child).HorizontalAlignment = HorizontalAlignment.Left; Label(); s.Enter();
            if (!SetMo.Off) { var t = new TranslateTransform(); page.RenderTransform = t; double dx = n == from ? 0 : n > from ? 34 : -34; Ui.Fade(page, 0, 1, 0, 260); t.BeginAnimation(TranslateTransform.XProperty, Ui.From(dx, 0, 0, 420)); Ui.Fade(head, 0.2, 1, 0, 260); }
            Dispatcher.BeginInvoke(new Action(delegate { if (go != null && !App.Preview && go.IsVisible && !IsKeyboardFocusWithin) go.Focus(); }), System.Windows.Threading.DispatcherPriority.Input);
        }
        SetScroll Roll(SetupStep s) { var old = ((FrameworkElement)s.Body).Parent as Border; if (old != null) old.Child = null; return new SetScroll(new Border { Child = s.Body, Padding = new Thickness(0, 0, 14, 0) }); }
        // The text of the main button follows what is chosen.
        public void Label() { string t = Steps[At].Next(); go = t == null ? null : Big(t, Next); next.Child = go; if (go != null) go.HorizontalAlignment = HorizontalAlignment.Right; }
        public void Next() { if (ask.Visibility == Visibility.Visible || !Steps[At].Leave()) return; Next2(); }
        void Next2() { int n = At + 1; while (n < Steps.Count - 1 && Steps[n].Skip()) n++; if (At < Steps.Count - 1) Show(n); }
        void Back2() { int n = At - 1; while (n > 0 && Steps[n].Skip()) n--; Show(n); }
        static SetTap Big(string text, Action a) { var t = Ui.T(text, 13.5, SetPaint.Ink, true); t.HorizontalAlignment = HorizontalAlignment.Center; return new SetTap(new Border { Background = SetPaint.Accent, CornerRadius = new CornerRadius(8), Child = t, Padding = new Thickness(22, 9, 22, 10) }, a, 1, 24) { CornerRadius = new CornerRadius(10), VerticalAlignment = VerticalAlignment.Center }; }
        static SetTap Quiet(string text, Action a) { return new SetTap(Ui.T(text, 13.5, null, false), a, 20, 40) { Padding = new Thickness(18, 8, 18, 9), CornerRadius = new CornerRadius(9), VerticalAlignment = VerticalAlignment.Center }; }
        void Relay() { foreach (Action a in relay) a(); } readonly List<Action> relay = new List<Action>();   // what is laid out differently on a narrow screen

        // ---------------------------------------------------------------- one question on top of everything
        public bool Asking { get { return ask.Visibility == Visibility.Visible; } }
        public void Ask(string head, UIElement body, string yes, string no, bool careful, Action done)
        {
            ask.Children.Clear(); var shade = new Border { Background = Ui.B(150, 8, 9, 13) }; shade.MouseLeftButtonUp += delegate { Answer(null); }; ask.Children.Add(shade);
            SetTap y = SetTap.Button(yes, () => Answer(done), careful ? 2 : 1), n = SetTap.Button(no, () => Answer(null), 0); var row = Ui.Row(n, y.At(10, 0, 0, 0)); row.HorizontalAlignment = HorizontalAlignment.Right; row.Margin = new Thickness(0, 18, 0, 0);
            var t = SetPaint.Wrap(head, 17, null, true); var card = new Border { Child = Ui.Col(t, new SetScroll(body) { MaxHeight = Math.Max(120, ActualHeight - 260), Margin = new Thickness(0, 9, 0, 0) }, row), MaxWidth = 460, Margin = new Thickness(20), Padding = new Thickness(22, 19, 22, 18), Background = SetPaint.Panel, BorderBrush = Ui.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            KeyboardNavigation.SetTabNavigation(card, KeyboardNavigationMode.Cycle); ask.Children.Add(card); ask.Visibility = Visibility.Visible; if (!SetMo.Off) { Ui.Fade(ask, 0, 1, 0, 180); SetMo.Enter(card, 14, 0); } if (!App.Preview) Dispatcher.BeginInvoke(new Action(delegate { n.Focus(); }), System.Windows.Threading.DispatcherPriority.Input);
        }
        void Answer(Action a) { ask.Visibility = Visibility.Collapsed; ask.Children.Clear(); if (go != null && !App.Preview) go.Focus(); if (a != null) a(); }
        static TextBlock Say(string s) { return SetPaint.Wrap(s, 13, Ui.B(190, 255, 255, 255), false); }

        // Esc and the cross. Asks once, and only when something would be lost.
        public void Close()
        {
            if (Asking) { Answer(null); return; } bool busy = Queue.Busy; if (Finished || !busy && At == 0) { OnClose(); return; }
            if (busy) { Ask("Close the setup?", Ui.Col(Say("Apps are still being installed or removed. That can go on without this screen."), Say("Choices you have not finished with \u201CFinish\u201D are not used.").At(0, 8, 0, 0), Ui.Row(SetTap.Button("Stop the apps and close", () => Answer(delegate { Queue.CancelAll(); OnClose(); }), 2)).At(0, 14, 0, 0)), "Close, let them go on", "Stay here", false, OnClose); return; }
            Ask("Close the setup?", Say("Your choices are not used, everything stays as it is now. You can start it again in Halo\u2019s settings."), "Close", "Stay here", false, OnClose);
        }
        public bool Key(Key k, ModifierKeys m)
        {
            if (k == System.Windows.Input.Key.Escape) { Close(); return true; } if (Asking) return false;
            if (m == ModifierKeys.Alt && k == System.Windows.Input.Key.Left && At > 0 && !Finished) { Back2(); return true; } if (m == ModifierKeys.Alt && k == System.Windows.Input.Key.Right && Steps[At].Id != "last") { Next(); return true; } return false;
        }
        bool told; void Moved() { if (told) return; told = true; Dispatcher.BeginInvoke(new Action(delegate { told = false; Jobs(); Label2(); }), System.Windows.Threading.DispatcherPriority.Background); }   // many small steps, one new picture
        void Label2() { if (Steps[At].Id == "last") Label(); }

        // ---------------------------------------------------------------- small building blocks
        static Border Card(UIElement e, double pad = 18) { return new Border { Child = e, Background = SetPaint.Card, BorderBrush = SetPaint.Rim, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(pad) }; }
        static StackPanel Lines(params UIElement[] l) { var s = new StackPanel(); foreach (UIElement e in l) { if (s.Children.Count > 0) s.Children.Add(new Border { Height = 1, Background = SetPaint.Hair, Margin = new Thickness(16, 0, 16, 0) }); s.Children.Add(e); } return s; }
        // Something to choose: a ring in the accent colour when it is chosen.
        class Choice : SetTap
        {
            readonly SolidColorBrush ring = new SolidColorBrush(Color.FromArgb(17, 255, 255, 255)); bool on; public Action Over;
            public Choice(UIElement e, Action a, double pad = 18) : base(null, a, 14, 26) { CornerRadius = new CornerRadius(12); Pushes = false; Child = new Border { Child = e, BorderBrush = ring, BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(11), Padding = new Thickness(pad) }; }
            public bool On { get { return on; } set { on = value; ((Border)Child).BorderBrush = on ? (Brush)SetPaint.Accent : ring; } }
            protected override void OnMouseEnter(MouseEventArgs e) { base.OnMouseEnter(e); if (Over != null) Over(); }
        }
        // As many columns as fit, all rows as high as their highest.
        class Tiles : Panel
        {
            public double Least = 200, Gap = 10; int cols; double wide; readonly List<double> rows = new List<double>();
            protected override Size MeasureOverride(Size a) { double w = double.IsInfinity(a.Width) ? 900 : a.Width; cols = Math.Max(1, Math.Min(Math.Max(1, InternalChildren.Count), (int)((w + Gap) / (Least + Gap)))); wide = (w - Gap * (cols - 1)) / cols; rows.Clear(); for (int i = 0; i < InternalChildren.Count; i++) { InternalChildren[i].Measure(new Size(wide, double.PositiveInfinity)); if (i % cols == 0) rows.Add(0); rows[rows.Count - 1] = Math.Max(rows[rows.Count - 1], InternalChildren[i].DesiredSize.Height); } return new Size(w, rows.Sum() + Gap * Math.Max(0, rows.Count - 1)); }
            protected override Size ArrangeOverride(Size s) { double y = 0; for (int i = 0; i < InternalChildren.Count; i++) { int c = i % cols; if (c == 0 && i > 0) y += rows[i / cols - 1] + Gap; InternalChildren[i].Arrange(new Rect(c * (wide + Gap), y, wide, rows[i / cols])); } return s; }
        }
        static Tiles Board(double least, IEnumerable<UIElement> l) { var t = new Tiles { Least = least }; foreach (UIElement e in l) t.Children.Add(e); return t; }
        static FrameworkElement Tick(bool on, bool off) { var g = new Grid { Width = 20, Height = 20 }; g.Children.Add(new Border { CornerRadius = new CornerRadius(6), Background = on ? (Brush)SetPaint.Accent : Ui.B(18, 255, 255, 255), BorderBrush = on ? Brushes.Transparent : Ui.B((byte)(off ? 30 : 80), 255, 255, 255), BorderThickness = new Thickness(1) }); if (on) g.Children.Add(SetPaint.Icon("\uE73E", 11, SetPaint.Ink)); return g; }
        // A line with a box to tick. Everything in it can be clicked, Space and Enter work too.
        static SetTap TickRow(string name, string what, string note, bool warn, Func<bool> on, bool can, Action flip, FrameworkElement pic = null)
        {
            var box = new Border { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) }; var n = Ui.T(name, 13.5, null, true); var top = new DockPanel(); if (!string.IsNullOrEmpty(note) && !warn) { var t = Ui.T(note, 11.5, SetPaint.Good, false).At(10, 0, 0, 0); DockPanel.SetDock(t, Edge.Right); top.Children.Add(t); } top.Children.Add(n);
            var text = Ui.Col(top); text.VerticalAlignment = VerticalAlignment.Center; if (!string.IsNullOrEmpty(what)) text.Children.Add(SetPaint.Wrap(what, 12, Ui.Dim, false).At(0, 2, 0, 0)); if (warn) text.Children.Add(SetPaint.Wrap(note, 12, Ui.B(255, 255, 200, 130), false).At(0, 3, 0, 0)); var row = new DockPanel(); DockPanel.SetDock(box, Edge.Left); row.Children.Add(box); if (pic != null) { pic.Margin = new Thickness(0, 0, 12, 0); pic.RenderTransformOrigin = new Point(0.5, 0.5); DockPanel.SetDock(pic, Edge.Left); row.Children.Add(pic); } row.Children.Add(text);
            Action draw = () => box.Child = Tick(on(), !can); draw(); SetTap tap = null; tap = new SetTap(row, () => { if (!can) return; flip(); draw(); if (pic != null && on()) Bounce(pic, 0.7); }, 10, (byte)(can ? 26 : 10)) { Padding = new Thickness(13, 10, 13, 11), CornerRadius = new CornerRadius(10), Pushes = false, Focusable = can, Opacity = can ? 1 : 0.62 }; return tap;
        }
        static void Bounce(FrameworkElement e, double from) { if (SetMo.Off) return; var z = new ScaleTransform(1, 1); e.RenderTransformOrigin = new Point(0.5, 0.5); e.RenderTransform = z; z.BeginAnimation(ScaleTransform.ScaleXProperty, Ui.Spring(from, 1, 0, 620)); z.BeginAnimation(ScaleTransform.ScaleYProperty, Ui.Spring(from, 1, 0, 620)); }
        static SetTap Chip(string glyph, string text, Func<bool> on, Action a, string tip)
        {
            var row = Ui.Row(); if (glyph != null) row.Children.Add(SetPaint.Icon(glyph, 13, on() ? SetPaint.Ink : Ui.White).At(0, 0, 8, 0)); row.Children.Add(Ui.T(text, 12.5, on() ? SetPaint.Ink : null, on())); var inner = new Border { Child = row, Background = on() ? (Brush)SetPaint.Accent : Ui.B(20, 255, 255, 255), CornerRadius = new CornerRadius(15), Padding = new Thickness(13, 6, 14, 7) };
            var t = new SetTap(inner, a, 1, 26) { CornerRadius = new CornerRadius(16), Margin = new Thickness(0, 0, 7, 7) }; if (tip != null) t.ToolTip = SetPaint.Tip(tip); return t;
        }
    }

    // Halo's thin ring, very large and very quiet, behind everything.
    class SetupRing : FrameworkElement
    {
        protected override void OnRender(DrawingContext d)
        {
            double r = ActualWidth * 0.15; var c = new Point(ActualWidth * 0.985, ActualHeight * 0.02); var g = new LinearGradientBrush { StartPoint = new Point(0, 0.2), EndPoint = new Point(1, 1) }; g.GradientStops.Add(new GradientStop(Color.FromArgb(8, 255, 255, 255), 0)); g.GradientStops.Add(new GradientStop(Color.FromArgb(46, 190, 208, 255), 0.5)); g.GradientStops.Add(new GradientStop(Color.FromArgb(30, 255, 190, 160), 1));
            d.PushClip(new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight))); d.DrawEllipse(null, new Pen(g, 1.6), c, r, r); d.Pop();
        }
    }
}

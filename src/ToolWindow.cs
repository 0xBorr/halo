using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Edge = System.Windows.Controls.Dock;

namespace Halo
{
    // What one tool puts in the window. Everything slow goes through View.Load, so the window is there at once.
    abstract class ToolApp
    {
        public ToolView View; public FrameworkElement Body; public string Hint = ""; public Size Size = new Size(1000, 680), Least = new Size(460, 340);
        public virtual void Start() { }                       // the window is there: begin to load
        public virtual void Go(string part) { }               // "services", or a registry key
        public virtual void Find(string s) { }                // typed in the field at the top
        public virtual bool Key(Key k, ModifierKeys m) { return false; }
        public virtual void Stop() { }                        // the window closes
        public virtual void Changed() { }                     // Windows says that a device came or went
        public virtual string Place { get { return ""; } }    // where you are, to come back there as administrator
        protected static StackPanel Buttons(params UIElement[] l) { var p = new StackPanel { Orientation = Orientation.Horizontal }; foreach (UIElement e in l) { var f = e as FrameworkElement; if (f != null) f.Margin = new Thickness(0, 0, 8, 0); p.Children.Add(e); } return p; }
        protected static WrapPanel Wraps(params UIElement[] l) { var p = new WrapPanel(); foreach (UIElement e in l) { var f = e as FrameworkElement; if (f != null) f.Margin = new Thickness(0, 0, 8, 8); p.Children.Add(e); } return p; }
        protected static DockPanel Dock3(FrameworkElement top, FrameworkElement bottom, FrameworkElement fill) { var d = new DockPanel(); if (top != null) { DockPanel.SetDock(top, Edge.Top); d.Children.Add(top); } if (bottom != null) { DockPanel.SetDock(bottom, Edge.Bottom); d.Children.Add(bottom); } d.Children.Add(fill); return d; }
        protected static Border Card(UIElement e) { return new Border { Child = e, Background = SetPaint.Card, BorderBrush = SetPaint.Rim, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10) }; }
    }

    // The contents of a tool window: title bar, search, the tool itself, questions over it and a line of news below.
    class ToolView : Grid
    {
        public const double Bar = 46; public static bool Sync;   // Sync: load on this thread (pictures and tests)
        public readonly ToolApp App; public readonly SetField Field; public Action OnMin, OnMax, OnClose; public bool Dead; readonly TextBlock name, max, news, busy; readonly Border tag, strip; readonly SetTap act; readonly DispatcherTimer hide, typed; Grid ask; Action askNo; Func<string> askYes; TextBlock askBad; Action actGo; int loads;
        public ToolView(ToolDef d, ToolApp app)
        {
            App = app; app.View = this; SetPaint.Fresh(); Background = Ui.Clear; ClipToBounds = true; RowDefinitions.Add(new RowDefinition { Height = new GridLength(Bar) }); RowDefinitions.Add(new RowDefinition());
            var icon = new Border { Width = 22, Height = 22, Child = SetPaint.Icon(d.Glyph, 16, SetPaint.Accent) }; name = Ui.T(d.Name, 13, null, true).At(9, 0, 0, 1); tag = new Border { Child = Ui.T("Administrator", 11, SetPaint.Ink, true), Background = SetPaint.Accent, CornerRadius = new CornerRadius(6), Padding = new Thickness(7, 2, 7, 3), Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Visibility = Tools.Admin && !Halo.App.Preview ? Visibility.Visible : Visibility.Collapsed };
            busy = Ui.T("", 11.5, Ui.Dim, false).At(12, 0, 0, 0); var left = Ui.Row(icon, name, tag, busy).At(16, 0, 12, 0); left.IsHitTestVisible = false;
            var mini = SetTap.Glyph("\uE921", "Minimise", () => { if (OnMin != null) OnMin(); }, 9); var big = SetTap.Glyph("\uE922", "Maximise", () => { if (OnMax != null) OnMax(); }, 9); var shut = SetTap.Glyph("\uE8BB", "Close", () => { if (OnClose != null) OnClose(); }, 9); max = (TextBlock)big.Child; foreach (var x in new[] { mini, big, shut }) { x.Focusable = false; x.Width = 36; }
            var more = SetTap.Glyph("\uE712", "More", () => More(d), 13); more.Focusable = false; var right = Ui.Row(more, mini, big, shut).At(8, 0, 8, 0);
            Field = new SetField("", app.Hint, "\uE721", null, false); typed = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(140) }; typed.Tick += delegate { typed.Stop(); if (!Dead) App.Find(Field.Box.Text.Trim()); }; Field.Box.TextChanged += delegate { typed.Stop(); if (Sync) App.Find(Field.Box.Text.Trim()); else typed.Start(); };
            var top = new DockPanel(); DockPanel.SetDock(left, Edge.Left); top.Children.Add(left); DockPanel.SetDock(right, Edge.Right); top.Children.Add(right); top.Children.Add(new Border { Child = Field, MaxWidth = 340, VerticalAlignment = VerticalAlignment.Center, Visibility = app.Hint == "" ? Visibility.Collapsed : Visibility.Visible }); Children.Add(top);
            SetRow(app.Body, 1); Children.Add(app.Body);
            news = SetPaint.Wrap("", 12.5, null, false); act = new SetTap(Ui.T("", 12.5, null, true), delegate { Action g = actGo; strip.Visibility = Visibility.Collapsed; if (g != null) g(); }, 24, 42) { Padding = new Thickness(12, 4, 12, 5), Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            var close = SetTap.Glyph("\uE8BB", "Close", () => strip.Visibility = Visibility.Collapsed, 8); close.Margin = new Thickness(6, 0, -8, 0); var line = new DockPanel(); DockPanel.SetDock(close, Edge.Right); line.Children.Add(close); DockPanel.SetDock(act, Edge.Right); line.Children.Add(act); line.Children.Add(news);
            strip = new Border { Child = line, Background = SetPaint.Panel, BorderBrush = Ui.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(16, 8, 14, 9), Margin = new Thickness(20, 0, 20, 18), MaxWidth = 640, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Visibility = Visibility.Collapsed }; SetRow(strip, 1); SetZIndex(strip, 5); Children.Add(strip);
            hide = new DispatcherTimer { Interval = TimeSpan.FromSeconds(9) }; hide.Tick += delegate { hide.Stop(); if (strip.IsMouseOver) { hide.Start(); return; } strip.Visibility = Visibility.Collapsed; };
            SizeChanged += delegate { bool small = ActualWidth < 640; name.Visibility = small ? Visibility.Collapsed : Visibility.Visible; };
        }
        void More(ToolDef d)
        {
            POINT p; N.GetCursorPos(out p); var l = new List<MenuEntry>(); if (!Tools.Admin) l.Add(new MenuEntry("\uE7EF", "Open as administrator", null, () => AsAdmin(d.Id))); l.Add(new MenuEntry("\uE8A7", "Windows' own version", null, () => Tools.Windows(d.Id))); l.Add(MenuEntry.Rule); foreach (ToolDef x in Tools.All) if (x != d) { string id = x.Id; l.Add(new MenuEntry(x.Glyph, x.Name, null, () => Tools.Open(id))); } HaloMenu.Show(p.X, p.Y, l);
        }
        // Opens this tool again with the rights of an administrator, at the same place, and closes this window when that worked.
        public void AsAdmin(string id) { string part = App.Place; Load("Waiting for Windows\u2026", () => Tools.AsAdmin(id, part), s => { if (s != "") Say(s, true); else if (OnClose != null) OnClose(); }); }

        public void Zoomed(bool on) { max.Text = on ? "\uE923" : "\uE922"; }
        public bool Caption(Point p)
        {
            if (p.Y < 0 || p.Y > Bar || ask != null) return false; var on = InputHitTest(p) as DependencyObject; for (; on != null && on != this; on = VisualTreeHelper.GetParent(on)) if (on is SetTap || on is SetField) return false; return true;
        }
        public bool Press(Key k, ModifierKeys m)
        {
            if (ask != null) { if (k == Key.Escape) { Answer(false); return true; } if (k == Key.Enter && !(Keyboard.FocusedElement is TextBox && ((TextBox)Keyboard.FocusedElement).AcceptsReturn) && !(Keyboard.FocusedElement is SetTap)) { Answer(true); return true; } return false; }
            if (k == Key.F && m == ModifierKeys.Control && App.Hint != "") { Field.Box.Focus(); Field.Box.SelectAll(); return true; } if (k == Key.Escape && Field.Box.IsKeyboardFocused && Field.Box.Text != "") { Field.Box.Text = ""; return true; } return App.Key(k, m);
        }

        // ---- slow work: away from this thread, and the answer only when the window is still there
        public void Load<T>(string say, Func<T> read, Action<T> show) { Load(say, read, show, null); }
        public void Load<T>(string say, Func<T> read, Action<T> show, Action<Exception> bad)
        {
            if (Sync) { show(read()); return; } loads++; if (say != null) busy.Text = say; Dispatcher ui = Dispatcher;
            Task.Run(() =>
            {
                T v = default(T); Exception x = null; try { v = read(); } catch (Exception e) { x = e; Log.Write("tool " + App.GetType().Name + ": " + e.GetType().Name + ": " + e.Message); }
                ui.BeginInvoke(new Action(delegate
                {
                    if (--loads == 0) busy.Text = ""; if (Dead) return; if (x == null) show(v); else if (bad != null) bad(x); else Say("Windows did not answer: " + x.Message, true);
                }));
            });
        }
        // One of the fixed jobs, with Windows' question when it needs an administrator. after: also called when it did not work, with the outcome.
        public void Work(string say, string verb, string[] words, Action<int> after)
        {
            Load(say, () => ToolWork.Do(verb, words), r => { string s = ToolWork.Say(r); if (s != null) Say(s, !ToolWork.Good(r)); if (after != null) after(r); });
        }

        // ---- news
        public void Say(string text, bool bad) { Say(text, bad, null, null); }
        public void Say(string text, bool bad, string button, Action go)
        {
            news.Text = text; news.Foreground = bad ? SetPaint.Danger : Ui.White; act.Visibility = button == null ? Visibility.Collapsed : Visibility.Visible; ((TextBlock)act.Child).Text = button ?? ""; actGo = go; strip.Visibility = Visibility.Visible; SetMo.Enter(strip, 10, 0); hide.Stop(); if (!Halo.App.Preview) hide.Start();
        }

        // ---- a question over the page. go answers null when it is done, or says what is wrong; then the question stays.
        public void Ask(string title, FrameworkElement more, string yes, bool careful, Func<string> go) { Ask(title, more, yes, careful, 420, go, null); }
        public void Ask(string title, FrameworkElement more, string yes, bool careful, double wide, Func<string> go, Action no)
        {
            if (ask != null) { Children.Remove(ask); ask = null; } askNo = no; askYes = go; var t = SetPaint.Wrap(title, 15, null, true); if (more == null) more = new Border(); more.Margin = new Thickness(0, 8, 0, 14); askBad = SetPaint.Wrap("", 12.5, SetPaint.Danger, false).At(0, 0, 0, 12); askBad.Visibility = Visibility.Collapsed;
            var a = SetTap.Button("Cancel", () => Answer(false), 0); var b = SetTap.Button(yes, () => Answer(true), careful ? 2 : 1); b.Margin = new Thickness(8, 0, 0, 0); var row = Ui.Row(a, b); row.HorizontalAlignment = HorizontalAlignment.Right; if (go == null) a.Visibility = Visibility.Collapsed;
            var card = new Border { Child = Ui.Col(t, more, askBad, row), MaxWidth = wide, MinWidth = 300, Margin = new Thickness(16), Background = SetPaint.Panel, BorderBrush = Ui.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(20, 18, 20, 16), HorizontalAlignment = wide > 440 ? HorizontalAlignment.Stretch : HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            card.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; }; ask = new Grid { Background = Ui.B(130, 12, 13, 18) }; ask.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { if (e.OriginalSource == ask) Answer(false); }; ask.Children.Add(card); SetRowSpan(ask, 2); SetZIndex(ask, 9); Children.Add(ask);
            KeyboardNavigation.SetTabNavigation(ask, KeyboardNavigationMode.Cycle); if (!SetMo.Off) Ui.Fade(ask, 0, 1, 0, 140); TextBox box = First(more); if (box == null) a.Focus(); else { box.Focus(); box.SelectAll(); }
        }
        public void Tell(string title, string text) { Ask(title, SetPaint.Wrap(text, 12.5, SetPaint.Quiet, false), "OK", false, null); }
        static TextBox First(DependencyObject o) { var b = o as TextBox; if (b != null) return b.IsReadOnly ? null : b; foreach (object x in LogicalTreeHelper.GetChildren(o)) { var d = x as DependencyObject; if (d == null) continue; b = First(d); if (b != null) return b; } return null; }
        public bool Asking { get { return ask != null; } }
        public void Answer(bool yes)
        {
            if (ask == null) return; Grid mine = ask; if (yes && askYes != null) { string bad; try { bad = askYes(); } catch (Exception e) { Log.Write("tool: " + e); bad = "That did not work: " + e.Message; } if (bad != null) { askBad.Text = bad; askBad.Visibility = Visibility.Visible; return; } }
            Children.Remove(mine); if (ask == mine) ask = null; Action no = askNo; if (ask == null) askNo = null; if (!yes && no != null) no(); Focus();
        }
        // A heavy step asks for one more thing: a switch that says "I know what this does".
        public void Warn(string title, string text, string yes, bool heavy, Func<string> go)
        {
            bool sure = !heavy; var body = Ui.Col(SetPaint.Wrap(text, 12.5, SetPaint.Quiet, false)); if (heavy) { var l = new SetLine("\uE7BA", "I know what this does", null, new SetToggle(() => sure, v => sure = v)); body.Children.Add(new Border { Child = l, Background = SetPaint.Card, CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 12, 0, 0) }); }
            Ask(title, body, yes, true, 440, () => sure ? go() : "Switch on \u201CI know what this does\u201D first.", null);
        }
        public void Leave() { if (Dead) return; Dead = true; hide.Stop(); typed.Stop(); App.Stop(); }
    }

    // An ordinary app window without the Windows title bar: the glass runs to the edges. Also works in a Halo that only shows this window.
    class ToolWindow : Window
    {
        [DllImport("user32.dll")] static extern IntPtr DefWindowProc(IntPtr h, int m, IntPtr w, IntPtr l); public IntPtr H; public readonly ToolView View; public readonly ToolApp App; readonly DispatcherTimer devices;
        public ToolWindow(ToolDef d, ToolApp app)
        {
            App = app; View = new ToolView(d, app); Title = d.Name; WindowStyle = WindowStyle.SingleBorderWindow; ResizeMode = ResizeMode.CanResize; Background = Brushes.Transparent; WindowStartupLocation = WindowStartupLocation.Manual; FontFamily = Ui.Font; Foreground = Ui.White; UseLayoutRounding = true; MinWidth = app.Least.Width; MinHeight = app.Least.Height; Content = View; TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display); ToolTipService.SetInitialShowDelay(this, 600); try { Icon = Tools.Icon(d.Id); } catch (Exception e) { Log.Write("tool icon: " + e.Message); }
            View.OnMin = () => WindowState = WindowState.Minimized; View.OnMax = () => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; View.OnClose = Close; StateChanged += delegate { View.Zoomed(WindowState == WindowState.Maximized); }; Closed += delegate { devices.Stop(); View.Leave(); Tiler.Own.Remove(H); };
            PreviewKeyDown += delegate(object s, KeyEventArgs e) { if (View.Press(e.Key == Key.System ? e.SystemKey : e.Key, Keyboard.Modifiers)) e.Handled = true; }; devices = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1200) }; devices.Tick += delegate { devices.Stop(); if (!View.Dead) App.Changed(); };
        }
        public void Begin(string part)
        {
            Mon m = null; POINT p; N.GetCursorPos(out p); IntPtr on = N.MonitorFromPoint(p, 2); foreach (Mon x in N.Monitors()) if (m == null || x.Handle == on) m = x; RECT a = m.Work; int w = Math.Min((int)(App.Size.Width * m.Scale), a.W - 40), h = Math.Min((int)(App.Size.Height * m.Scale), a.H - 40), l = a.L + (a.W - w) / 2, t = a.T + (a.H - h) / 2; WinKeep.Place("tool-" + App.GetType().Name, this, ref l, ref t, ref w, ref h); Left = l / m.Scale; Top = t / m.Scale; Width = w / m.Scale; Height = h / m.Scale;
            new WindowInteropHelper(this).EnsureHandle(); N.SetWindowPos(H, IntPtr.Zero, l, t, w, h, N.NOZORDER | N.NOACTIVATE | N.FRAMECHANGED); Show(); N.Focus(H); Activate(); App.Start(); if (part != "") App.Go(part);
        }
        public void Front() { if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; N.Focus(H); Activate(); }
        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e); H = new WindowInteropHelper(this).Handle; var src = HwndSource.FromHwnd(H); src.CompositionTarget.BackgroundColor = Colors.Transparent; src.AddHook(Proc); Tiler.Own.Add(H); N.SetLong(H, -20, new IntPtr(N.GetLong(H, -20).ToInt64() | 0x40000)); N.Attr(H, 20, 1); N.Attr(H, 33, Themes.Corner); N.Glass(H, 0xD81C1614); N.SetWindowPos(H, IntPtr.Zero, 0, 0, 0, 0, N.NOSIZE | N.NOMOVE | N.NOZORDER | N.NOACTIVATE | N.FRAMECHANGED);
        }
        IntPtr Proc(IntPtr w, int m, IntPtr wp, IntPtr lp, ref bool done)
        {
            if (m == 0x219) { devices.Stop(); devices.Start(); return IntPtr.Zero; }   // a device came or went
            if (m == 0x83 && wp != IntPtr.Zero)
            {
                if (N.IsZoomed(w)) { var r = (RECT)Marshal.PtrToStructure(lp, typeof(RECT)); var i = new N.MONITORINFOEX { cb = Marshal.SizeOf(typeof(N.MONITORINFOEX)) }; if (N.GetMonitorInfo(N.MonitorFromPoint(new POINT { X = (r.L + r.R) / 2, Y = (r.T + r.B) / 2 }, 2), ref i)) Marshal.StructureToPtr(i.Work, lp, false); } done = true; return IntPtr.Zero;
            }
            if (m == 0x86) { done = true; return DefWindowProc(w, m, wp, new IntPtr(-1)); } if (m != 0x84) return IntPtr.Zero;
            long l = lp.ToInt64(); int x = (short)(l & 0xFFFF), y = (short)(l >> 16 & 0xFFFF); RECT q = N.Rect(w); if (!N.IsZoomed(w)) { int b = 6; bool le = x < q.L + b, ri = x >= q.R - b, up = y < q.T + b, lo = y >= q.B - b; int hit = up ? (le ? 13 : ri ? 14 : 12) : lo ? (le ? 16 : ri ? 17 : 15) : le ? 10 : ri ? 11 : 0; if (hit != 0) { done = true; return new IntPtr(hit); } }
            if (View.Caption(View.PointFromScreen(new Point(x, y)))) { done = true; return new IntPtr(2); } return IntPtr.Zero;
        }
    }

    // Sections at the left, one page at the right. A page is made when it is first asked for and then kept.
    class ToolNav : Grid
    {
        readonly string[] ids; readonly Func<string, FrameworkElement> make; readonly Dictionary<string, FrameworkElement> made = new Dictionary<string, FrameworkElement>(); readonly List<TextBlock> labels = new List<TextBlock>(); readonly List<SetTap> items = new List<SetTap>(); readonly Border nav, mark; readonly TranslateTransform at = new TranslateTransform(); readonly Grid hold = new Grid(); public string Now = ""; public Action<string> Moved; bool slim;
        public ToolNav(string[] all, Func<string, FrameworkElement> build)   // all: id, name, glyph, id, name, glyph
        {
            make = build; ids = all.Where((x, i) => i % 3 == 0).ToArray(); ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); ColumnDefinitions.Add(new ColumnDefinition()); mark = new Border { Height = 36, CornerRadius = new CornerRadius(8), Background = Ui.B(28, 255, 255, 255), VerticalAlignment = VerticalAlignment.Top, RenderTransform = at, Child = new Border { Width = 3, Height = 16, CornerRadius = new CornerRadius(1.5), Background = SetPaint.Accent, HorizontalAlignment = HorizontalAlignment.Left } };
            var list = new StackPanel(); for (int i = 0; i < all.Length; i += 3) { string id = all[i]; var t = Ui.T(all[i + 1], 13, null, false).At(12, 0, 0, 0); labels.Add(t); var b = new SetTap(Ui.Row(new Border { Width = 20, Child = SetPaint.Icon(all[i + 2], 15, null) }, t), () => Go(id), 1, 18) { Height = 36, Padding = new Thickness(11, 0, 8, 0), Margin = new Thickness(0, 0, 0, 2), Pushes = false, ToolTip = SetPaint.Tip(all[i + 1]) }; items.Add(b); list.Children.Add(b); }
            var stack = new Grid { VerticalAlignment = VerticalAlignment.Top }; stack.Children.Add(mark); stack.Children.Add(list); nav = new Border { Child = new SetScroll(stack), Width = 200, Padding = new Thickness(8, 4, 8, 8) }; Children.Add(nav);
            var body = new Border { Background = Ui.B(10, 255, 255, 255), CornerRadius = new CornerRadius(12, 0, 0, 0), BorderBrush = SetPaint.Rim, BorderThickness = new Thickness(1, 1, 0, 0), Child = hold }; SetColumn(body, 1); Children.Add(body);
            SizeChanged += delegate { bool s = ActualWidth < 760; if (s == slim) return; slim = s; nav.Width = s ? 58 : 200; foreach (TextBlock t in labels) t.Visibility = s ? Visibility.Collapsed : Visibility.Visible; };
        }
        public void Put(FrameworkElement one) { hold.Children.Add(one); fixed1 = one; } FrameworkElement fixed1;   // the same contents for every section
        public bool Has(string id) { return ids.Contains(id); }
        public void Go(string id)
        {
            int n = Array.IndexOf(ids, id); if (n < 0) return; bool same = id == Now; Now = id; SetMo.To(at, TranslateTransform.YProperty, n * 38, 240, true); for (int i = 0; i < labels.Count; i++) labels[i].FontWeight = i == n ? FontWeights.SemiBold : FontWeights.Normal; FrameworkElement p; if (!made.TryGetValue(id, out p)) { p = make(id); made[id] = p; hold.Children.Add(p); }
            foreach (UIElement e in hold.Children) e.Visibility = e == p || e == fixed1 ? Visibility.Visible : Visibility.Collapsed; if (!same) { SetMo.Enter(p, 8, 0); if (Moved != null) Moved(id); }
        }
        public void Forget(string id) { FrameworkElement p; if (!made.TryGetValue(id, out p)) return; made.Remove(id); hold.Children.Remove(p); if (Now == id) { Now = ""; Go(id); } }
    }
}

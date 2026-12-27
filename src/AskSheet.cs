using System;
using System.Runtime.InteropServices;
using System.Security;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Halo
{
    // Three wrong passwords and then a pause. Counted for the whole program, so closing the sheet or the page does not start again.
    // Windows locks an account after about ten wrong ones in ten minutes; the second pause is longer than that, so this never gets there by itself.
    class AskLimit
    {
        public const int Most = 3, First = 5 * 60, Later = 15 * 60; readonly Func<long> clock; int wrong, stage; long until, last;
        public AskLimit(Func<long> now) { clock = now; }
        void Fresh() { long t = clock(); if (until != 0 && t >= until) { until = 0; wrong = 0; last = t; } if (until == 0 && (wrong > 0 || stage > 0) && t - last >= Later * 1000L) wrong = stage = 0; }
        public int Wait { get { Fresh(); return until == 0 ? 0 : (int)((until - clock() + 999) / 1000); } }
        public int Left { get { Fresh(); return until != 0 ? 0 : Most - wrong; } }
        // A try counts before Windows has answered, so that nothing can be tried twice in the meantime.
        public bool Take() { if (Left <= 0) return false; wrong++; last = clock(); if (wrong >= Most) { until = last + (stage++ == 0 ? First : Later) * 1000L; } return true; }
        public void Right() { wrong = stage = 0; until = 0; }
        public void Refund() { if (until != 0) { until = 0; stage--; } if (wrong > 0) wrong--; }   // Windows could not check it at all
    }

    // Halo's own question. The password goes from the box into Windows' LogonUser and nowhere else: never a .NET string, never a file, never the log.
    class HaloCheck : IPrivacyCheck
    {
        internal static readonly AskLimit Limit = new AskLimit(() => Privacy.Clock());
        public void Ask(IntPtr hwnd, Action<bool> done)
        {
            if (App.Preview || hwnd == IntPtr.Zero || AskSheet.Now != null) { done(false); return; } var src = HwndSource.FromHwnd(hwnd); var w = src == null ? null : src.RootVisual as Window; var host = w == null ? null : w.Content as Grid;
            if (host == null) { new WindowsCheck().Ask(hwnd, done); return; }
            new AskSheet(host, Limit, Logon, () => WindowsCheck.Hello(hwnd), done).Open();
        }
        // 0 = right, else Windows' error number. The copy outside .NET lives only during the call.
        static int Logon(SecureString s)
        {
            IntPtr p = IntPtr.Zero; try { p = Marshal.SecureStringToGlobalAllocUnicode(s); return WindowsCheck.Password.Logon(p); } finally { if (p != IntPtr.Zero) Marshal.ZeroFreeGlobalAllocUnicode(p); }
        }
    }

    // The ring around the lock: rests, runs while Windows checks, closes on a yes.
    class AskRing : FrameworkElement
    {
        double turn, part = 0.18, goal = 0.18; bool on, busy; long last; readonly TextBlock mark = Ui.I("\uE72E", 22); static readonly Pen dim = Make(Ui.B(34, 255, 255, 255));
        static Pen Make(Brush b) { var p = new Pen(b, 3) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; p.Freeze(); return p; }
        public AskRing() { Width = Height = 72; AddVisualChild(mark); }
        protected override int VisualChildrenCount { get { return 1; } } protected override Visual GetVisualChild(int i) { return mark; }
        protected override Size MeasureOverride(Size a) { mark.Measure(new Size(72, 72)); return new Size(72, 72); }
        protected override Size ArrangeOverride(Size s) { var d = mark.DesiredSize; mark.Arrange(new Rect((72 - d.Width) / 2, (72 - d.Height) / 2, d.Width, d.Height)); return s; }
        public void Busy(bool b) { busy = b; goal = b ? 0.32 : 0.18; Run(); }
        public void Full() { busy = false; goal = 1; mark.Text = "\uE785"; Run(); }
        void Run() { if (SetMo.Off) { part = goal; InvalidateVisual(); return; } if (on) return; on = true; last = 0; Pulse.Tick += Step; }
        public void Stop() { if (on) { on = false; Pulse.Tick -= Step; } }
        void Step(object s, EventArgs e)
        {
            double now = Pulse.Seconds, t = last == 0 ? 0.008 : Math.Min(0.05, now - last / 1e6); last = (long)(now * 1e6); if (busy) turn += 420 * t; part += (goal - part) * (1 - Math.Exp(-11 * t));
            if (!busy && Math.Abs(goal - part) < 0.002) { part = goal; Stop(); } InvalidateVisual();
        }
        protected override void OnRender(DrawingContext d)
        {
            var c = new Point(36, 36); const double r = 31; d.DrawEllipse(null, dim, c, r, r); var pen = Make(Ui.AccentB); if (part > 0.995) { d.DrawEllipse(null, pen, c, r, r); return; }
            double a = (turn - 142) * Math.PI / 180, b = a + part * 2 * Math.PI; Point p = new Point(36 + r * Math.Cos(a), 36 + r * Math.Sin(a)), q = new Point(36 + r * Math.Cos(b), 36 + r * Math.Sin(b)); var g = new StreamGeometry(); using (var x = g.Open()) { x.BeginFigure(p, false, false); x.ArcTo(q, new Size(r, r), 0, part > 0.5, SweepDirection.Clockwise, true, false); } g.Freeze(); d.DrawGeometry(null, pen, g);
            d.DrawEllipse(Ui.B(70, 255, 255, 255), null, q, 5.5, 5.5); d.DrawEllipse(Brushes.White, null, q, 2.8, 2.8);
        }
    }

    class AskSheet
    {
        public static AskSheet Now { get; private set; }
        readonly Grid host, shade; readonly Border card, well; readonly TranslateTransform shift = new TranslateTransform(); readonly ScaleTransform size = new ScaleTransform(1, 1); readonly AskRing ring = new AskRing(); readonly TextBlock say; internal readonly PasswordBox Box; readonly TextBlock ghost; readonly SetTap enter, pin;
        readonly AskLimit limit; readonly Func<SecureString, int> check; readonly Func<Task<bool?>> hello; readonly Action<bool> done; readonly DispatcherTimer clock = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) }; bool busy, closed, told; IInputElement before;
        internal string Said { get { return say.Text; } } internal bool Closed { get { return closed; } }

        public AskSheet(Grid over, AskLimit l, Func<SecureString, int> test, Func<Task<bool?>> windows, Action<bool> answer)
        {
            host = over; limit = l; check = test; hello = windows; done = answer; string name = App.Preview ? "Sam" : Welcome.Name();
            Box = new PasswordBox { MaxLength = 256, FontSize = 15, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Ui.White, CaretBrush = Ui.White, SelectionBrush = Ui.B(255, 120, 150, 210), ContextMenu = null, AllowDrop = false, FocusVisualStyle = null, Padding = new Thickness(0, 8, 0, 8), VerticalContentAlignment = VerticalAlignment.Center }; InputMethod.SetIsInputMethodEnabled(Box, false);
            CommandManager.AddPreviewExecutedHandler(Box, delegate(object s, ExecutedRoutedEventArgs e) { if (e.Command == ApplicationCommands.Copy || e.Command == ApplicationCommands.Cut || e.Command == ApplicationCommands.Paste) e.Handled = true; });   // a pasted password would pass through the clipboard and a plain string
            ghost = Ui.T("Password", 13.5, SetPaint.Soft, false).At(3, 0, 0, 0); ghost.IsHitTestVisible = false; Box.PasswordChanged += delegate { ghost.Visibility = Box.SecurePasswordLength() == 0 ? Visibility.Visible : Visibility.Collapsed; if (!busy && limit.Wait == 0) Tell(null, false); };
            enter = new SetTap(new Border { Background = SetPaint.Accent, CornerRadius = new CornerRadius(8), Width = 32, Height = 30, Child = SetPaint.Icon("\uE72A", 13, SetPaint.Ink) }, Try, 1, 1) { Margin = new Thickness(6, 0, 0, 0), CornerRadius = new CornerRadius(9), VerticalAlignment = VerticalAlignment.Center, ToolTip = SetPaint.Tip("Check") }; System.Windows.Automation.AutomationProperties.SetName(enter, "Check"); System.Windows.Automation.AutomationProperties.SetName(Box, "Password");
            var row = new DockPanel(); DockPanel.SetDock(enter, System.Windows.Controls.Dock.Right); row.Children.Add(enter); var both = new Grid(); both.Children.Add(ghost); both.Children.Add(Box); row.Children.Add(both);
            well = new Border { Child = row, Background = SetPaint.Well, BorderBrush = Ui.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(11), Padding = new Thickness(12, 0, 5, 0), Height = 44, Margin = new Thickness(0, 18, 0, 0) };
            say = SetPaint.Wrap("", 12, Ui.Dim, false); say.TextAlignment = TextAlignment.Center; say.HorizontalAlignment = HorizontalAlignment.Center; say.MinHeight = 32; say.Margin = new Thickness(0, 9, 0, 6);
            pin = SetTap.Button("Use Windows PIN", Pin, 0); var no = SetTap.Button("Cancel", () => Close(false), 0); var foot = new DockPanel(); DockPanel.SetDock(no, System.Windows.Controls.Dock.Right); foot.Children.Add(no); pin.HorizontalAlignment = HorizontalAlignment.Left; foot.Children.Add(pin);
            var t = Ui.T("Is it you, " + name + "?", 18, null, true).At(0, 14, 0, 0); t.HorizontalAlignment = HorizontalAlignment.Center; t.MaxWidth = 300; var u = SetPaint.Wrap("Type the password of your Windows account to see your private details.", 12.5, Ui.Dim, false).At(0, 5, 0, 0); u.TextAlignment = TextAlignment.Center;
            var move = new TransformGroup(); move.Children.Add(size); move.Children.Add(shift); card = new Border { Child = Ui.Col(ring, t, u, well, say, foot), Width = 344, Margin = new Thickness(16), Background = SetPaint.Panel, BorderBrush = Ui.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(18), Padding = new Thickness(22, 24, 22, 18), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, RenderTransform = move, RenderTransformOrigin = new Point(0.5, 0.5) };
            card.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; }; shade = new Grid { Background = Ui.B(165, 10, 11, 16) }; shade.Children.Add(card); shade.MouseLeftButtonUp += delegate { Close(false); }; Grid.SetRowSpan(shade, 20); Grid.SetColumnSpan(shade, 20); Panel.SetZIndex(shade, 99);
            KeyboardNavigation.SetTabNavigation(shade, KeyboardNavigationMode.Cycle); KeyboardNavigation.SetControlTabNavigation(shade, KeyboardNavigationMode.Cycle); KeyboardNavigation.SetDirectionalNavigation(shade, KeyboardNavigationMode.Contained);
            shade.PreviewKeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape) { e.Handled = true; Close(false); } else if (e.Key == Key.Enter && Box.IsKeyboardFocusWithin) { e.Handled = true; Try(); } };
            shade.IsKeyboardFocusWithinChanged += delegate { if (!closed && !shade.IsKeyboardFocusWithin) shade.Dispatcher.BeginInvoke(new Action(delegate { var f = Keyboard.FocusedElement as DependencyObject; if (!closed && f != null && !shade.IsKeyboardFocusWithin && Window.GetWindow(f) == Window.GetWindow(host)) Box.Focus(); }), DispatcherPriority.Input); };   // typing may never land in the page behind it
            clock.Tick += delegate { Pause(); }; shade.Unloaded += delegate { Close(false); };
        }
        public void Open()
        {
            Now = this; before = Keyboard.FocusedElement; host.Children.Add(shade); Privacy.Dropped += Gone; if (!SetMo.Off) { Ui.Fade(shade, 0, 1, 0, 170); size.ScaleX = size.ScaleY = 0.92; SetMo.To(size, ScaleTransform.ScaleXProperty, 1, 340, true); SetMo.To(size, ScaleTransform.ScaleYProperty, 1, 340, true); shift.BeginAnimation(TranslateTransform.YProperty, Ui.Spring(22, 0, 0, 420)); }
            Pause(); Box.Focus();
        }
        void Gone() { Close(false); }
        void Tell(string s, bool bad) { say.Text = s ?? (Keyboard.IsKeyToggled(Key.CapsLock) ? "Caps Lock is on" : "Halo passes it to Windows and keeps nothing."); say.Foreground = bad ? SetPaint.Danger : Ui.Dim; well.BorderBrush = bad ? SetPaint.Danger : Ui.Line; }
        // While the pause lasts the box is shut; the clock runs only then.
        bool Pause()
        {
            int s = limit.Wait; bool on = s > 0; if (Box.IsEnabled == on) { Box.IsEnabled = !on; enter.Opacity = on ? 0.35 : 1; enter.IsHitTestVisible = !on; if (!on) { Tell(null, false); Box.Focus(); } } if (on) Tell("Three times wrong. Try again in " + (s >= 60 ? s / 60 + " min " : "") + s % 60 + " s, or use your PIN.", true); else if (say.Text == "") Tell(null, false);
            if (on && !closed && !App.Preview) clock.Start(); else clock.Stop(); return on;
        }
        internal async void Try()
        {
            if (busy || closed || Pause()) return; SecureString s = Box.SecurePassword; if (s.Length == 0) { s.Dispose(); Shake(); Box.Focus(); return; }
            Box.Clear(); s.MakeReadOnly(); if (!limit.Take()) { s.Dispose(); Pause(); return; } Work(true); Tell("Checking\u2026", false); int r = -1;
            try { r = SetView.Sync ? check(s) : await Task.Run(() => check(s)); } catch (Exception e) { Log.Write("password sheet: " + e.GetType().Name); } finally { s.Dispose(); }
            if (r == 0) limit.Right(); else if (r != 1326) { limit.Refund(); Log.Write("password sheet: Windows could not check it (" + r + ")"); }
            if (closed) return; Work(false); if (r == 0) { Yes(); return; } Shake(); if (Pause()) return; int n = limit.Left;
            Tell(r == 1326 ? "That is not it. " + (n == 1 ? "One try left." : n + " tries left.") : r == 1909 ? "Windows has locked this account for a while. Try later, or use your PIN." : r == 1330 || r == 1907 ? "This password has expired. Use your PIN, or change it at the Windows sign-in." : r == 1327 ? "Windows does not allow this account to be checked this way. Use your PIN." : "Windows could not check it. Use your PIN instead.", true); Box.Focus();
        }
        internal async void Pin()
        {
            if (busy || closed) return; Box.Clear(); Work(true); Tell("Windows asks for your PIN\u2026", false); bool? r = false; try { r = await hello(); } catch (Exception e) { Log.Write("password sheet, PIN: " + e.GetType().Name); }
            if (closed) return; Work(false); if (r == true) { Yes(); return; } Shake(); if (Pause()) return; Tell(r == null ? "There is no Windows PIN on this account. Use your password." : "Windows did not confirm it. Try again, or use your password.", true); Box.Focus();
        }
        void Work(bool on) { busy = on; ring.Busy(on); Box.IsEnabled = !on; enter.IsHitTestVisible = pin.IsHitTestVisible = !on; pin.Opacity = on ? 0.4 : 1; }
        void Yes()
        {
            ring.Full(); Tell("Welcome back", false); Box.IsEnabled = false; busy = true; Answer(true); if (SetMo.Off) { Close(true); return; }   // the answer goes out at once; only the picture lingers
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) }; t.Tick += delegate { t.Stop(); Close(true); }; t.Start();
        }
        void Shake() { if (SetMo.Off) return; var a = new System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames { Duration = Ui.Ms(380), FillBehavior = System.Windows.Media.Animation.FillBehavior.Stop }; double[] x = { 0, -11, 9, -6, 4, -2, 0 }; for (int i = 0; i < x.Length; i++) a.KeyFrames.Add(new System.Windows.Media.Animation.SplineDoubleKeyFrame(x[i], System.Windows.Media.Animation.KeyTime.FromPercent(i / 6.0))); shift.BeginAnimation(TranslateTransform.XProperty, a); }
        void Answer(bool ok) { if (told) return; told = true; done(ok); }
        public void Close(bool ok)
        {
            if (closed) return; closed = true; if (Now == this) Now = null; Privacy.Dropped -= Gone; clock.Stop(); Box.Clear(); shade.IsHitTestVisible = false; Box.IsEnabled = false; try { Answer(ok); } catch (Exception e) { Log.Write("password sheet: " + e.GetType().Name); }
            Action off = delegate { ring.Stop(); host.Children.Remove(shade); }; var f = before as UIElement; if (f != null && f.IsVisible) f.Focus(); if (SetMo.Off || !shade.IsLoaded) { off(); return; }
            var a = Ui.Ease(0, 150); a.Completed += delegate { off(); }; shade.BeginAnimation(UIElement.OpacityProperty, a); SetMo.To(size, ScaleTransform.ScaleXProperty, ok ? 1.05 : 0.95, 170, false); SetMo.To(size, ScaleTransform.ScaleYProperty, ok ? 1.05 : 0.95, 170, false);
        }
    }
    static class AskMore { public static int SecurePasswordLength(this PasswordBox b) { using (SecureString s = b.SecurePassword) return s.Length; } }
}

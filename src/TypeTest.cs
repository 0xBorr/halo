using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Runtime.InteropServices; using System.Windows; using System.Windows.Automation; using System.Windows.Controls; using System.Windows.Input; using System.Windows.Interop; using System.Windows.Media; using System.Windows.Threading;
namespace Halo
{
    // TEST ONLY: a real settings window, far off the screen, gets real window messages for clicks and keys. It never becomes the active program.
    static class TypeTest
    {
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        static void Run(int ms) { var f = new DispatcherFrame(); var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += delegate { t.Stop(); f.Continue = false; }; t.Start(); Dispatcher.PushFrame(f); }
        static IEnumerable<DependencyObject> All(DependencyObject d) { yield return d; for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++) foreach (DependencyObject x in All(VisualTreeHelper.GetChild(d, i))) yield return x; }
        public static void Go()
        {
            var o = new List<string>(); int bad = 0; Action<string, bool> ok = (n, v) => { if (!v) bad++; o.Add((v ? "ok    " : "FAIL  ") + n); }; IntPtr before = N.GetForegroundWindow(); var w = new SettingsWindow { ShowActivated = false, ShowInTaskbar = false };
            try
            {
                w.Left = -30000; w.Top = -30000; w.Width = 1060; w.Height = 860; w.Show(); w.View.Go("home", null); Run(700); IntPtr h = new WindowInteropHelper(w).Handle; var src = HwndSource.FromHwnd(h);
                Func<TextBox> field = () => All(w.View.Shown).OfType<TextBox>().FirstOrDefault(b => AutomationProperties.GetName(b) == "Search settings");
                // Windows only believes a click while the real pointer is over the window. So: what lies on top at that place gets the click, the rest goes its normal way.
                Action<FrameworkElement, double> click = (e, x) => { var root = (UIElement)src.RootVisual; Point p = e.TransformToAncestor((Visual)root).Transform(new Point(x, e.ActualHeight / 2)); var hit = root.InputHitTest(p) as UIElement; if (hit == null) return; foreach (RoutedEvent r in new[] { Mouse.PreviewMouseDownEvent, Mouse.MouseDownEvent, Mouse.PreviewMouseUpEvent, Mouse.MouseUpEvent }) hit.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = r }); Run(200); };
                Action<string> type = s => { foreach (char c in s) { PostMessage(h, 0x100, new IntPtr(char.ToUpperInvariant(c)), new IntPtr(1)); PostMessage(h, 0x101, new IntPtr(char.ToUpperInvariant(c)), new IntPtr(0xC0000001L)); Run(40); } Run(250); };
                TextBox t = field(); ok("the start page has its field", t != null); if (t == null) return;
                foreach (double at in new[] { 6.0, 0.5 }) { click(t, at < 1 ? t.ActualWidth * at : at); ok("a click at " + at + " puts the cursor in it", t.IsKeyboardFocused); type("border"); ok("the letters arrive: \"" + t.Text + "\"", t.Text == "border"); ok("and there are answers", All(w.View.Shown).OfType<TextBlock>().Any(b => b.IsVisible && b.Text.StartsWith("Border around"))); ok("the cursor stays", t.IsKeyboardFocused); t.Text = ""; Run(100); }
                w.View.Go("sound", null); Run(300); click(w.View, w.View.ActualWidth * 0.97); string on = Keyboard.FocusedElement == null ? "nothing" : Keyboard.FocusedElement.GetType().Name; type("dock"); ok("typing after a click on another page searches (cursor was in " + on + ")", w.View.Shown.Results);
                w.View.Go("home", null); Run(300); t = field(); click(t, 20); type("dock"); click(All(w.View.Shown).OfType<SetTap>().First(x => x.IsVisible && x.ActualHeight > 30), 40); Run(300); on = Keyboard.FocusedElement == null ? "nothing" : Keyboard.FocusedElement.GetType().Name; ok("an answer opens its page: " + w.View.Current, w.View.Current != "home"); type("wifi"); ok("and typing there searches again (cursor was in " + on + ")", w.View.Shown.Results);
                w.View.Go("home", null); Run(300); on = Keyboard.FocusedElement == null ? "nothing" : Keyboard.FocusedElement.GetType().Name; type("wifi"); ok("just typing on the start page gives answers (cursor was in " + on + ")", w.View.Shown.Results || field() != null && field().Text == "wifi");
                if (N.Pid(N.GetForegroundWindow()) == (uint)System.Diagnostics.Process.GetCurrentProcess().Id) { o.Add("info  it did come in front; the program of before is put back"); N.Focus(before); }
            }
            catch (Exception e) { ok(e.ToString().Replace("\r\n", " "), false); }
            finally { w.Close(); o.Add(bad == 0 ? "ALL PASSED" : bad + " FAILED"); File.WriteAllLines(Path.Combine(Config.Dir == null ? "." : App.outDir, "type-check.txt"), o); }
        }
    }
}

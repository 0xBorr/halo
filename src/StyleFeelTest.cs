using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Windows; using System.Windows.Controls; using System.Windows.Media;
namespace Halo
{
    // Checks for StyleFeel.cs. Only used by --preview.
    static class FeelTest
    {
        static Config mine;
        static IEnumerable<T> Under<T>(DependencyObject o) where T : DependencyObject { for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) { var c = VisualTreeHelper.GetChild(o, i); if (c is T) yield return (T)c; foreach (T x in Under<T>(c)) yield return x; } }
        static void Pump(int ms) { var f = new System.Windows.Threading.DispatcherFrame(); var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += delegate { t.Stop(); f.Continue = false; }; t.Start(); System.Windows.Threading.Dispatcher.PushFrame(f); }
        // Halo's own windows in every style and three widths, off the screen: the buttons are there, on the right side, nothing lies over them, and pressing one never drags the window.
        internal static void Drag()
        {
            mine = Config.Now; var o = new List<string>(); int bad = 0; Action<string, bool, string> ok = (n, r, m) => { if (!r) bad++; o.Add((r ? "ok    " : "FAIL  ") + n + (r ? "" : "  " + m)); };
            var sys = SetSystem.Now; bool sync = SetView.Sync; SetSystem.Now = SettingsTest.Pretend(); SetView.Sync = true;
            var set = new SetView(); set.Go("look", "Style"); var task = new TaskView { Windows = () => new HashSet<int>() }; task.Go("lighting"); var guide = new GuideView();
            foreach (var pair in new[] { Tuple.Create("settings", (FrameworkElement)set, (Func<Point, bool>)set.Caption), Tuple.Create("tasks", (FrameworkElement)task, (Func<Point, bool>)task.Caption), Tuple.Create("guide", (FrameworkElement)guide, (Func<Point, bool>)guide.Caption) })
            {
                var w = new Window { WindowStyle = WindowStyle.None, ShowActivated = false, ShowInTaskbar = false, Left = -9000, Top = -9000, Width = 1000, Height = 600, Content = pair.Item2 }; w.Show(); Pump(200);
                foreach (DeskStyle s in Styles.All) foreach (int wide in new[] { 1000, 740, 540 })
                {
                    w.Width = wide; Config.Now = mine; Styles.Put(s); Feel.Show(); Pump(60); w.UpdateLayout(); FrameworkElement v = pair.Item2; string id = pair.Item1 + " " + s.Id + " " + wide; Func<FrameworkElement, Rect> at = e => e.TransformToAncestor(v).TransformBounds(new Rect(e.RenderSize));
                    var taps = Under<SetTap>(v).Where(t => t.IsVisible && t.ActualWidth > 0).Select(t => new { T = t, R = at(t), N = System.Windows.Automation.AutomationProperties.GetName(t) }).Where(t => t.R.Top + t.R.Height / 2 < 44 && t.R.Left < wide).ToList();
                    var keys = taps.Where(t => t.N == "Close" || t.N == "Minimise" || t.N == "Maximise").ToList(); ok(id + ": three buttons, on the right side", keys.Count == 3 && keys.All(k => (k.R.Left < v.ActualWidth / 3) == (s.Keys == "mac")), keys.Count + ""); ok(id + ": a button never drags", keys.All(k => !pair.Item3(new Point(k.R.Left + k.R.Width / 2, k.R.Top + k.R.Height / 2))), "");
                    int free = Enumerable.Range(1, (int)v.ActualWidth / 10 - 2).Count(i => pair.Item3(new Point(i * 10, 10))); ok(id + ": room to drag", free > 5, free + "");
                    foreach (var x in taps) foreach (var y in taps) if (x.T != y.T && !x.T.IsAncestorOf(y.T) && !y.T.IsAncestorOf(x.T)) { Rect r = Rect.Intersect(x.R, y.R); if (!r.IsEmpty && r.Width > 1.5 && r.Height > 1.5) ok(id + ": nothing overlaps", false, "'" + x.N + "' " + x.R + " and '" + y.N + "' " + y.R); }
                    foreach (var t in Under<TextBlock>(v).Where(t => t.IsVisible && t.ActualWidth > 0 && t.Text != "" && t.Opacity > 0.05)) { Rect b = at(t); if (b.Top < 40 && b.Bottom > 4) foreach (var k in keys) if (!k.T.IsAncestorOf(t)) { Rect r = Rect.Intersect(k.R, b); if (!r.IsEmpty && r.Width > 1.5 && r.Height > 1.5) ok(id + ": no text over a button", false, "'" + t.Text + "' " + b + " and " + k.N + " " + k.R); } }
                }
                w.Close();
            }
            SetSystem.Now = sys; SetView.Sync = sync; o.Add(bad == 0 ? "ALL PASSED" : bad + " FAILED"); File.WriteAllLines(Path.Combine(App.outDir, "feel-drag.txt"), o);
        }
        internal static void Edges(Action<string, bool> ok)
        {
            double a, b; LyricDrop.Sides(560, 690, 280, 1, 6, 694, out a, out b); ok("lyrics in the right corner: level with the clock, all on the screen", b == 690 && Math.Abs(a - 410) < 0.01); LyricDrop.Sides(10, 140, 280, 1, 6, 694, out a, out b); ok("and in the left corner", a == 10 && Math.Abs(b - 290) < 0.01); LyricDrop.Sides(300, 400, 280, 1, 6, 694, out a, out b); ok("in the middle: the same on both sides", Math.Abs(a - 210) < 0.01 && Math.Abs(b - 490) < 0.01); LyricDrop.Sides(520, 640, 660, 1, 6, 694, out a, out b); ok("a long line moves aside", b == 694 && Math.Abs(a - 34) < 0.01); LyricDrop.Sides(560, 690, 280, 0, 6, 694, out a, out b); ok("closed it is as wide as the clock", a == 560 && b == 690);
            var f = new FilesShell(null); ok("Files: the buttons are at the right end, away from the tabs", f.Buttons3.Right.HorizontalAlignment == HorizontalAlignment.Right);
        }
    }
}

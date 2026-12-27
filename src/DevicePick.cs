using System; using System.Collections.Generic; using System.Linq; using System.Windows; using System.Windows.Controls; using System.Windows.Documents; using System.Windows.Input; using System.Windows.Media; using System.Windows.Media.Animation;
namespace Halo
{
    // The speakers or microphones as a drop-down: closed it shows the one in use, open it shows them all, inside the panel itself.
    class DevicePick
    {
        const double RowH = 40; readonly bool input; readonly double limit; readonly Action fit; readonly TextBlock icon, name, arrow; readonly RotateTransform turn = new RotateTransform(); readonly Border head; readonly StackPanel rows = new StackPanel(); readonly AudioPanel.SoftScroll scroll; readonly Border fold; string shown; bool open; public Action Opened;
        public readonly FrameworkElement View;
        public DevicePick(bool inp, double most, Action refit)
        {
            input = inp; limit = most; fit = refit; icon = Ui.I("", 15); name = Ui.T("", 13, null, false); arrow = Ui.I("\uE70D", 10); arrow.Foreground = Ui.Dim; arrow.RenderTransformOrigin = new Point(0.5, 0.5); arrow.RenderTransform = turn;
            var p = new DockPanel(); var pic = new Border { Width = 36, Child = icon }; var end = new Border { Width = 30, Child = arrow }; DockPanel.SetDock(pic, System.Windows.Controls.Dock.Left); DockPanel.SetDock(end, System.Windows.Controls.Dock.Right); p.Children.Add(pic); p.Children.Add(end); p.Children.Add(name);
            head = new Border { Child = p, Height = RowH, CornerRadius = new CornerRadius(8), BorderBrush = Ui.Faint, BorderThickness = new Thickness(1), Cursor = Cursors.Hand, Focusable = true, FocusVisualStyle = null }; AudioPanel.Hovering(head, 16, 36); System.Windows.Automation.AutomationProperties.SetName(head, input ? "Microphone" : "Output");
            head.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Open(!open); }; head.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key != Key.Enter && e.Key != Key.Space) return; e.Handled = true; Open(!open); };
            scroll = new AudioPanel.SoftScroll(rows); fold = new Border { Child = scroll, Margin = new Thickness(0, 4, 0, 0), Visibility = Visibility.Collapsed }; View = Ui.Col(head, fold); Draw(false);
        }
        List<AudioDevice> All { get { return input ? Audio.Inputs : Audio.Outputs; } }
        public void Open(bool on)
        {
            if (on == open || on && All.Count == 0) return; open = on; fold.Visibility = on ? Visibility.Visible : Visibility.Collapsed; if (Config.Now.AnimationMs == 0 || App.Preview) turn.Angle = on ? 180 : 0; else { turn.BeginAnimation(RotateTransform.AngleProperty, Ui.Ease(on ? 180 : 0, 200)); if (on) Ui.Fade(rows, 0, 1, 0, 160); }
            if (on) { int i = All.FindIndex(d => d.Current); if (i >= 0) scroll.Reveal(i * RowH, false); if (Opened != null) Opened(); } if (fit != null) fit();
        }
        // Returns true when the height may have changed.
        public bool Draw(bool smooth)
        {
            List<AudioDevice> l = All; string sig = Audio.Loaded + "|" + string.Join("|", l.Select(d => d.Id + d.Name + d.Detail + d.Glyph + d.Current + d.Calls)); if (sig == shown) return false; shown = sig; AudioDevice now = l.Find(d => d.Current);
            name.Inlines.Clear(); if (now == null) { name.Text = !Audio.Loaded ? "Looking for devices\u2026" : l.Count > 0 ? "Choose one" : input ? "No microphone connected" : "No sound device connected"; name.Foreground = Ui.Dim; } else { name.Foreground = Ui.White; Words(name, now); } icon.Text = now != null ? now.Glyph : input ? "\uE720" : "\uE767"; icon.Opacity = now == null ? 0.5 : 1; arrow.Opacity = l.Count > 0 ? 1 : 0; head.ToolTip = now == null || now.Full == "" ? null : now.Full;
            rows.Children.Clear(); foreach (AudioDevice d in l) rows.Children.Add(Row(d)); scroll.Fit(l.Count * RowH, limit); if (l.Count == 0 && open) { open = false; fold.Visibility = Visibility.Collapsed; turn.BeginAnimation(RotateTransform.AngleProperty, null); turn.Angle = 0; } return open;
        }
        static void Words(TextBlock t, AudioDevice d) { t.Inlines.Add(new Run(d.Name)); if (d.Detail != "") t.Inlines.Add(new Run("  " + d.Detail) { Foreground = Ui.Dim, FontSize = 12 }); }
        Border Row(AudioDevice d)
        {
            string id = d.Id; bool on = d.Current; var t = Ui.T("", 13, null, false); Words(t, d); var i = Ui.I(d.Glyph, 15); i.Opacity = on ? 1 : 0.65; var tick = Ui.I(on ? "\uE73E" : "", 12); tick.Foreground = Ui.AccentB; var p = new DockPanel(); var pic = new Border { Width = 36, Child = i }; var end = new Border { Width = 30, Child = tick }; DockPanel.SetDock(pic, System.Windows.Controls.Dock.Left); DockPanel.SetDock(end, System.Windows.Controls.Dock.Right); p.Children.Add(pic); p.Children.Add(end);
            if (d.Calls && !on) { var c = Ui.T("Calls", 11.5, Ui.Dim, false).At(8, 0, 4, 0); c.ToolTip = "Used for calls"; DockPanel.SetDock(c, System.Windows.Controls.Dock.Right); p.Children.Add(c); } p.Children.Add(t);
            var b = new Border { Child = p, Height = RowH, CornerRadius = new CornerRadius(8), ToolTip = d.Full == "" ? null : d.Full }; AudioPanel.Hovering(b, 1, 24); b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Open(false); if (!on) Audio.SetDefault(id); }; return b;
        }
    }
}

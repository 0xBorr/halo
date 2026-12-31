using System; using System.Collections.Generic; using System.Linq; using System.Threading.Tasks; using System.Windows; using System.Windows.Controls;
using Microsoft.Win32; using Edge = System.Windows.Controls.Dock;
using Brush = System.Windows.Media.Brush; using Brushes = System.Windows.Media.Brushes; using Keys2 = System.Windows.Input.Key; using KeyArgs = System.Windows.Input.KeyEventArgs; using MouseArgs = System.Windows.Input.MouseButtonEventArgs; using Cursors2 = System.Windows.Input.Cursors; using AutoName = System.Windows.Automation.AutomationProperties;
namespace Halo
{
    static partial class SetPages
    {
        static readonly string[] quick = { "look", "Style", "look", "Wallpaper and desktop", "look", "Top bar", "look", "Dock", "network", null, "bluetooth", null, "sound", null, "display", null, "notify", null, "apps", null, "tiling", null, "power", null, "update", null, "setup", "Get apps", "guide", null };
        // The start page: the search, and the places people go to most.
        public static void Front(SetPage p)
        {
            p.Children.Clear(); p.Children.Add(SetHalo.Hero()); p.Children.Add(NewTag.Bar(() => p.View.Go("update", null))); var rest = new StackPanel(); var answers = new StackPanel { Visibility = Visibility.Collapsed }; p.Children.Add(Field(p, rest, answers)); p.Children.Add(answers);
            var t = new SetTiles { Least = 210, Gap = 10 };
            for (int i = 0; i < quick.Length; i += 2)
            {
                SetDef d = SetView.Find(quick[i]); string id = d.Id, part = quick[i + 1]; SetSub x = SetTable.Part(id, part); if (part != null && x == null) continue; var r = new DockPanel(); var ic = new Border { Width = 36, Child = SetPaint.Icon(x != null ? x.Glyph : d.Glyph, 19, SetPaint.Accent) }; DockPanel.SetDock(ic, Edge.Left); r.Children.Add(ic);
                var words = Ui.Col(Ui.T(x != null ? x.Name : d.Name, 14, null, true), Ui.T(x != null ? x.Sub : d.Sub, 12, SetPaint.Quiet, false).At(0, 2, 0, 0)); words.VerticalAlignment = VerticalAlignment.Center; r.Children.Add(words.At(8, 0, 0, 0)); t.Children.Add(new SetTap(r, () => p.View.Go(id, part), 20, 40) { Height = 68, Padding = new Thickness(12, 0, 10, 0), CornerRadius = new CornerRadius(12) });
            }
            rest.Children.Add(t.At(0, 0, 0, 6)); p.Children.Add(rest);
        }
        // A field you type in right here. The answers take the place of the tiles below it, so the keyboard never has to go anywhere else.
        static FrameworkElement Field(SetPage p, StackPanel rest, StackPanel answers)
        {
            var f = new SetField("", "", null, null, false) { Bare = true, Background = Brushes.Transparent, VerticalAlignment = VerticalAlignment.Center }; f.Box.FontSize = 15; AutoName.SetName(f.Box, "Search settings"); var hint = SetHints.Line(p, 15).At(12, 0, 0, 1); hint.IsHitTestVisible = false;
            var g = new Grid(); g.Children.Add(hint); g.Children.Add(f); var d = new DockPanel(); var glass = new Border { Width = 34, Child = SetPaint.Icon("\uE721", 17, SetPaint.Accent) }; DockPanel.SetDock(glass, Edge.Left); d.Children.Add(glass); d.Children.Add(g);
            var box = new Border { Child = d, Height = 54, Padding = new Thickness(14, 0, 14, 0), CornerRadius = new CornerRadius(27), Background = SetHalo.Glass, BorderBrush = SetHalo.Rim, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 0, 16), Cursor = Cursors2.IBeam }; box.MouseLeftButtonDown += delegate(object s, MouseArgs e) { e.Handled = true; f.Box.Focus(); };
            f.Box.GotKeyboardFocus += delegate { box.BorderBrush = SetPaint.Accent; }; f.Box.LostKeyboardFocus += delegate { box.BorderBrush = SetHalo.Rim; };
            var gos = new List<Action>(); var taps = new List<SetTap>(); int at = 0; Action<int> point = n => { if (taps.Count == 0) return; at = (n + taps.Count) % taps.Count; for (int i = 0; i < taps.Count; i++) taps[i].BorderBrush = i == at ? (Brush)SetPaint.Accent : Brushes.Transparent; };
            f.Box.TextChanged += delegate
            {
                string s = f.Box.Text.Trim(); hint.Visibility = f.Box.Text == "" ? Visibility.Visible : Visibility.Hidden; answers.Children.Clear(); gos.Clear(); taps.Clear(); bool on = s != ""; rest.Visibility = on ? Visibility.Collapsed : Visibility.Visible; answers.Visibility = on ? Visibility.Visible : Visibility.Collapsed; if (!on) return;
                foreach (SetFind x in SetView.Hits(s)) { Action go; SetTap t = p.View.Answer(x, out go); gos.Add(go); taps.Add(t); answers.Children.Add(t); } if (taps.Count == 0) answers.Children.Add(Ui.T("Nothing called \u201C" + s + "\u201D. Try another word, in English or Dutch.", 13, Ui.Dim, false).At(4, 4, 0, 0)); point(0);
            };
            f.Box.PreviewKeyDown += delegate(object s, KeyArgs e) { if (f.Box.Text == "") return; if (e.Key == Keys2.Down) { e.Handled = true; point(at + 1); } else if (e.Key == Keys2.Up) { e.Handled = true; point(at - 1); } else if (e.Key == Keys2.Enter && at < gos.Count) { e.Handled = true; gos[at](); } else if (e.Key == Keys2.Escape) { e.Handled = true; f.Box.Text = ""; } };
            return box;
        }
        static SetLine DeskIcons(SetPage p) { bool now = App.Preview || DesktopClicks.IconsShown; return p.Switch("\uE8FC", "Icons on the desktop", "Off hides them. Your files stay where they are", () => now, v => { if (App.Preview || v == DesktopClicks.IconsShown) { now = v; return; } now = v; DesktopClicks.ToggleIcons(); }); }

        // ---------------------------------------------------------------- Proxy, in place of the page of Windows
        const string inet = @"Software\Microsoft\Windows\CurrentVersion\Internet Settings";
        [System.Runtime.InteropServices.DllImport("wininet.dll")] static extern bool InternetSetOption(IntPtr h, int option, IntPtr data, int size);
        internal static bool GoodProxy(string s) { Uri u; int c = (s ?? "").LastIndexOf(':'), port; return c > 0 && int.TryParse(s.Substring(c + 1), out port) && port > 0 && port < 65536 && Uri.TryCreate("http://" + s, UriKind.Absolute, out u) && u.PathAndQuery == "/" && u.UserInfo == ""; }
        static void Proxy(SetPage p)
        {
            string server = ""; bool on = false; if (!App.Preview) using (RegistryKey k = Registry.CurrentUser.OpenSubKey(inet)) if (k != null) { server = k.GetValue("ProxyServer") as string ?? ""; on = Convert.ToInt32(k.GetValue("ProxyEnable") ?? 0) != 0; }
            var box = new SetField(server, "address:port", null, null, false) { Width = 220, Height = 34 }; SetLine l = null; SetToggle t = null;
            Action put = delegate { using (RegistryKey k = Registry.CurrentUser.CreateSubKey(inet)) { if (on) k.SetValue("ProxyServer", server); k.SetValue("ProxyEnable", on ? 1 : 0, RegistryValueKind.DWord); } InternetSetOption(IntPtr.Zero, 39, IntPtr.Zero, 0); InternetSetOption(IntPtr.Zero, 37, IntPtr.Zero, 0); };
            box.Box.TextChanged += delegate { string s = box.Box.Text.Trim(); if (!on || App.Preview || !GoodProxy(s)) return; server = s; put(); };
            t = new SetToggle(() => on, v => { string s = box.Box.Text.Trim(); if (v && !GoodProxy(s)) { l.Say("First type an address and a port, like 192.168.1.10:8080"); p.Dispatcher.BeginInvoke(new Action(t.Show)); return; } on = v; server = s; l.Say("For networks that ask for it, at work or at school"); if (!App.Preview) put(); });
            l = new SetLine("\uE774", "Proxy", "For networks that ask for it, at work or at school", Ui.Row(box.At(0, 0, 12, 0), t)); p.Card(l);
        }
    }
}

using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Threading.Tasks; using System.Windows; using System.Windows.Controls; using System.Windows.Input; using System.Windows.Media;
namespace Halo
{
    public partial class Config { List<string> shelfFiles; public List<string> ShelfFiles { get { return shelfFiles ?? (shelfFiles = new List<string>()); } set { shelfFiles = value; } } }

    // A place to put files down for a moment: drop them on the tray in the bar, and take them out again somewhere else. The files stay where they are; the shelf only remembers them.
    static class FileShelf
    {
        static List<string> L { get { return Config.Now.ShelfFiles; } } public static event Action Changed; static void Say() { if (!App.Preview) Config.Save(); Action a = Changed; if (a != null) a(); }
        internal static List<string> Join(List<string> old, IEnumerable<string> add) { return add.Where(x => !string.IsNullOrEmpty(x)).Concat(old).Distinct(StringComparer.OrdinalIgnoreCase).Take(30).ToList(); }   // the newest first
        public static bool Add(IDataObject d) { string[] f = d == null || !d.GetDataPresent(DataFormats.FileDrop) ? null : d.GetData(DataFormats.FileDrop) as string[]; if (f == null || f.Length == 0) return false; Config.Now.ShelfFiles = Join(L, f); Say(); return true; }
        static void Take(string p) { L.RemoveAll(x => string.Equals(x, p, StringComparison.OrdinalIgnoreCase)); Say(); }
        public static int Count { get { return L.Count; } }
        // Makes an element of the bar a place to drop on.
        public static void Catch(FrameworkElement e, Action<bool> glow)
        {
            e.AllowDrop = true; DragEventHandler over = delegate(object s, DragEventArgs a) { bool ok = a.Data.GetDataPresent(DataFormats.FileDrop); a.Effects = ok ? DragDropEffects.Link & a.AllowedEffects : DragDropEffects.None; if (ok && a.Effects == DragDropEffects.None) a.Effects = DragDropEffects.Copy & a.AllowedEffects; a.Handled = true; glow(ok); };
            e.DragEnter += over; e.DragOver += over; e.DragLeave += delegate { glow(false); }; e.Drop += delegate(object s, DragEventArgs a) { a.Handled = true; glow(false); try { if (Add(a.Data)) KeySound.Ui("on"); } catch (Exception x) { Log.Write("shelf: " + x.Message); } };
        }
        public static void Toggle(Bar b, int x)
        {
            if (!Flyout.Toggle("shelf")) return; Flyout f = null; var list = new StackPanel(); bool pulling = false; var host = new Border { Background = Ui.Clear, CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), BorderBrush = Brushes.Transparent, MinHeight = 60 }; Action draw = null; draw = delegate
            {
                list.Children.Clear(); foreach (string p in L.Take(10)) list.Children.Add(Row(p, () => f.Shut(), v => pulling = v)); if (L.Count > 10) list.Children.Add(Ui.T("and " + (L.Count - 10) + " more", 12, Ui.Dim, false).At(8, 4, 0, 2));
                if (L.Count == 0) { var t = Ui.T("Drop files here, or on the tray in the bar. They wait until you drag them out again.", 12.5, Ui.Dim, false); t.TextWrapping = TextWrapping.Wrap; t.TextAlignment = TextAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; list.Children.Add(new Border { Child = t, Padding = new Thickness(18, 20, 18, 20) }); } if (f != null) f.Refit();
            };
            var all = Ui.Button(Ui.T("Drag all", 12, null, false), delegate { }, "Hold and drag to take everything at once"); all.Padding = new Thickness(9, 3, 9, 4); Pull(all, () => L.ToArray(), v => pulling = v); var none = Ui.Button(Ui.T("Clear", 12, Ui.Dim, false), delegate { L.Clear(); Say(); }, "Only the shelf is emptied. The files stay where they are"); none.Padding = new Thickness(9, 3, 9, 4);
            var keys = Ui.Row(all, none); DockPanel.SetDock(keys, System.Windows.Controls.Dock.Right); var top = new DockPanel { Margin = new Thickness(6, 0, 0, 8) }; top.Children.Add(keys); top.Children.Add(Ui.T("Shelf", 15, null, true)); host.Child = list; Catch(host, on => host.BorderBrush = on ? (Brush)Ui.AccentB : Brushes.Transparent); draw(); f = new Flyout(b.M, "shelf", Ui.Col(top, host), 330) { Stay = () => pulling }; Action again = draw; if (!App.Preview) { Changed += again; f.Closed += delegate { Changed -= again; }; } f.Drop(x, b.Under, true);
        }
        static void Pull(FrameworkElement e, Func<string[]> files, Action<bool> busy)
        {
            Point from = new Point(); bool down = false; e.PreviewMouseLeftButtonDown += delegate(object s, MouseButtonEventArgs a) { from = a.GetPosition(e); down = true; }; e.PreviewMouseLeftButtonUp += delegate { down = false; };
            e.PreviewMouseMove += delegate(object s, MouseEventArgs a)
            {
                if (!down || a.LeftButton != MouseButtonState.Pressed || (a.GetPosition(e) - from).Length < 6) return; down = false; string[] l = files().Where(x => File.Exists(x) || Directory.Exists(x)).ToArray(); if (l.Length == 0) return; busy(true);
                try { var d = new DataObject(); d.SetData(DataFormats.FileDrop, l); DragDrop.DoDragDrop(e, d, DragDropEffects.Copy | DragDropEffects.Link | DragDropEffects.Move); } catch (Exception x) { Log.Write("shelf, out: " + x.Message); } finally { busy(false); }
                foreach (string x in l) if (!File.Exists(x) && !Directory.Exists(x)) Take(x);   // it was moved: its old place is empty
            };
        }
        static FrameworkElement Row(string p, Action shut, Action<bool> busy)
        {
            bool folder = !App.Preview && Directory.Exists(p), there = App.Preview || folder || File.Exists(p); var pic = new Image { Width = 28, Height = 28, Margin = new Thickness(8, 0, 11, 0), Source = folder ? FileArt.Folder : null }; RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality); if (!App.Preview && there && !folder) Task.Run(() => { var s = N.Icon(p, 48); if (s != null) pic.Dispatcher.BeginInvoke(new Action(() => pic.Source = s)); });
            DockPanel.SetDock(pic, System.Windows.Controls.Dock.Left); var x = Ui.Button(Ui.I("\uE711", 9), delegate { Take(p); }, "Take it off the shelf"); x.Width = 28; x.Height = 28; ((Border)x).Padding = new Thickness(0); DockPanel.SetDock(x, System.Windows.Controls.Dock.Right); var name = Ui.T(Fp.Name(p), 13, there ? null : Ui.Dim, false); name.TextTrimming = TextTrimming.CharacterEllipsis; var where = Ui.T(there ? Fp.Parent(p) ?? "" : "Not there any more", 11, Ui.Dim, false); where.TextTrimming = TextTrimming.CharacterEllipsis; var words = Ui.Col(name, where); words.VerticalAlignment = VerticalAlignment.Center; words.Background = Ui.Clear;
            var bg = new SolidColorBrush(Color.FromArgb(1, 255, 255, 255)); var d = new DockPanel(); d.Children.Add(pic); d.Children.Add(x); d.Children.Add(words); var b = new Border { Child = d, Height = 44, CornerRadius = new CornerRadius(8), Background = bg, Cursor = Cursors.Hand, ToolTip = SetPaint.Tip("Drag it to where you need it. Double-click opens it") }; b.MouseEnter += delegate { bg.Color = Color.FromArgb(26, 255, 255, 255); }; b.MouseLeave += delegate { bg.Color = Color.FromArgb(1, 255, 255, 255); };
            Pull(words, () => new[] { p }, busy); words.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { if (e.ClickCount != 2) return; e.Handled = true; shut(); if (folder) Files.Open(p); else FileRun.Reveal(p, true, m => { }); }; return b;
        }
    }

    // A light in the bar as long as an app listens or watches. Click: the microphone off, and on again.
    class LiveLight : Border
    {
        readonly TextBlock mic = Ui.I("\uE720", 13), cam = Ui.I("\uE722", 13); readonly FrameworkElement cell; bool asking; int n; List<string> who = new List<string>(); static readonly Brush amber = Ui.B(255, 255, 184, 92), green = Ui.B(255, 120, 226, 160);
        public LiveLight(Func<UIElement, Action, string, Border> make) { mic.Foreground = amber; cam.Foreground = green; cam.Margin = new Thickness(5, 0, 0, 0); cell = make(Ui.Row(mic, cam), delegate { AudioLevel l = Audio.Level(true); if (l.Has) Audio.SetMute(true, !l.Muted); Draw(); }, "Microphone or camera in use"); Child = cell; if (!App.Preview) cell.Visibility = Visibility.Collapsed; }
        List<string> a = new List<string>(), b = new List<string>();
        public void Look()   // every other second
        {
            if (App.Preview || asking) { if (App.Preview) return; if (++n < 8) return; n = 0; } asking = true; Task.Run(() => { try { return new[] { QuickTools.Using("microphone"), QuickTools.Using("webcam") }; } catch (Exception) { return null; } }).ContinueWith(t => Dispatcher.BeginInvoke(new Action(delegate { asking = false; if (t.Result == null) return; a = t.Result[0]; b = t.Result[1]; Draw(); })));
        }
        void Draw() { bool on = a.Count + b.Count > 0; cell.Visibility = on ? Visibility.Visible : Visibility.Collapsed; if (!on) return; bool off = a.Count > 0 && Audio.Level(true).Muted; mic.Visibility = a.Count > 0 ? Visibility.Visible : Visibility.Collapsed; cam.Visibility = b.Count > 0 ? Visibility.Visible : Visibility.Collapsed; mic.Text = off ? "\uF781" : "\uE720"; mic.Foreground = off ? Ui.Dim : amber; string tip = (a.Count > 0 ? "Microphone: " + string.Join(", ", a) + (off ? " (muted)" : "") : "") + (a.Count > 0 && b.Count > 0 ? "\n" : "") + (b.Count > 0 ? "Camera: " + string.Join(", ", b) : "") + (a.Count > 0 ? "\nClick to " + (off ? "unmute" : "mute") : ""); if (!tip.Equals(cell.ToolTip)) cell.ToolTip = tip; }
    }
    static class BarNew
    {
        internal static readonly string[] Ids = { "live", "shelf" };
        public static void Give(Config k) { if (k.BitsGiven) return; k.BitsGiven = true; k.Shell.Extra = k.Shell.Extra.Concat(Ids).Distinct().ToList(); }   // once; whoever takes them out keeps them out
        internal static List<string> Keep(List<string> style, List<string> now) { return style.Concat(now.Where(x => Ids.Contains(x))).Distinct().ToList(); }   // a style does not decide about these
    }
}

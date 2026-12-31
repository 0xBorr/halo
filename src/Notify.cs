using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace Halo
{
    // One notification. The text lives in memory only: it is never saved and never logged.
    public class Note { public uint Id; public string App = "", Aumid = "", Title = "", Text = ""; public DateTime At; public bool Fresh; public Action Go; }   // Go: a message from Halo itself, and what a click on it does

    // Reads the notifications Windows keeps. Windows' own change event does not work for a program without a package, so the write time of
    // its database is looked at every two seconds; only when that moves are the notifications asked for, on a background thread.
    public static class Notify
    {
        const int Max = 60;
        public enum State { Unknown, Allowed, Ask, Denied }
        public static List<Note> Items = new List<Note>(); public static State Access = State.Unknown;
        public static int Unread { get { return Items.Count(n => n.Fresh); } }
        public static event Action Changed;   // both on the UI thread
        public static event Action Arrived;
        static readonly List<Bell> bells = new List<Bell>(); static readonly HashSet<uint> gone = new HashSet<uint>(); static readonly Dictionary<string, string> names = new Dictionary<string, string>();
        static readonly string Wal = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Notifications\wpndatabase.db-wal");
        static DispatcherTimer timer; static DateTime stamp; static int asked; static bool first = true, busy, again, logged;

        internal static void Join(Bell b) { bells.Add(b); Gate(); }
        internal static void Part(Bell b) { bells.Remove(b); Gate(); }
        internal static void Gate()   // no bar in view (games, films): the timer stops
        {
            if (App.Preview) return; Mine(); bool on = Parts.On("bell") && (bells.Exists(b => b.IsVisible) || !Parts.On("bar"));
            if (timer == null) { if (!on) return; timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2) }; timer.Tick += delegate { Look(); }; }
            timer.Interval = TimeSpan.FromSeconds(Config.Now.HaloToasts ? 1 : 2); if (on != timer.IsEnabled) { if (on) timer.Start(); else timer.Stop(); }
        }
        static void Mine() { try { WindowsPopup.Keep(Config.Now.HaloToasts && Parts.On("bell") && Access == State.Allowed && !App.Leaving); } catch (Exception e) { Fault(e); } }   // Halo shows them, so Windows' own stay out of sight
        internal static void Look()
        {
            try
            {
                Mine(); if (busy || App.Leaving || !Config.Now.KeySet.GameToasts && App.Tiler.Playing()) return; int now = Environment.TickCount;
                if (Access == State.Denied || Access == State.Ask) { if (now - asked > 60000) Query(); return; }
                DateTime t = File.GetLastWriteTimeUtc(Wal); bool moved = t != stamp; if (!moved && !again && !first && now - asked < 300000) return;
                stamp = t; again = moved && !again; Query();
            }
            catch (Exception e) { Fault(e); }
        }
        public static void Now() { if (!busy && !App.Preview) Query(); }
        const int Lost = unchecked((int)0x80070490);   // "element not found": Windows had already removed it, which is what we wanted
        static void Fault(Exception e) { if (e.HResult == Lost) return; if (logged) return; logged = true; Log.Write("notifications: " + e.GetType().Name + " 0x" + e.HResult.ToString("X8")); }   // never the message text

        static Task<T> Wait<T>(Windows.Foundation.IAsyncOperation<T> op)
        {
            var t = new TaskCompletionSource<T>();
            op.Completed = delegate(Windows.Foundation.IAsyncOperation<T> o, Windows.Foundation.AsyncStatus st)
            { try { if (st == Windows.Foundation.AsyncStatus.Completed) t.TrySetResult(o.GetResults()); else t.TrySetException(o.ErrorCode ?? new OperationCanceledException()); } catch (Exception e) { t.TrySetException(e); } };
            return t.Task;
        }
        static State Of(UserNotificationListenerAccessStatus s) { return s == UserNotificationListenerAccessStatus.Allowed ? State.Allowed : s == UserNotificationListenerAccessStatus.Denied ? State.Denied : State.Ask; }

        static async void Query()
        {
            busy = true; asked = Environment.TickCount; var known = new Dictionary<uint, Note>(); foreach (Note n in Items) known[n.Id] = n; var skip = new HashSet<uint>(gone);
            try
            {
                State s = State.Unknown; HashSet<uint> all = null;
                List<Note> got = await Task.Run(async delegate
                {
                    var l = UserNotificationListener.Current; s = Of(l.GetAccessStatus()); if (s != State.Allowed) return new List<Note>();
                    var raw = await Wait(l.GetNotificationsAsync(NotificationKinds.Toast)); all = new HashSet<uint>(raw.Select(x => x.Id));
                    return raw.Where(x => !skip.Contains(x.Id)).OrderByDescending(x => x.CreationTime).Take(Max).Select(x => { Note n; return known.TryGetValue(x.Id, out n) ? n : Read(x); }).ToList();
                });
                Apply(s, got, all);
            }
            catch (Exception e) { again |= e.HResult == Lost; Fault(e); }   // one vanished while the list was read: ask once more
            finally { busy = false; }
        }
        static Note Read(UserNotification u)   // background thread
        {
            var n = new Note { Id = u.Id, At = u.CreationTime.LocalDateTime };
            try { n.Aumid = u.AppInfo.AppUserModelId ?? ""; string s; if (!names.TryGetValue(n.Aumid, out s)) { s = u.AppInfo.DisplayInfo.DisplayName ?? ""; if (names.Count > 100) names.Clear(); names[n.Aumid] = s; } n.App = s; } catch { }   // removed apps have no details
            if (n.App.Trim() == "") n.App = "Windows";
            try
            {
                var b = u.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric); if (b == null) return n;
                var t = b.GetTextElements().Select(x => (x.Text ?? "").Trim()).Where(x => x != "").ToList(); if (t.Count > 0) n.Title = Cut(t[0].Replace("\r", "").Replace('\n', ' '), 160); if (t.Count > 1) n.Text = Cut(string.Join("\n", t.Skip(1)), 500);
            }
            catch { }
            return n;
        }
        static string Cut(string s, int n) { return s.Length > n ? s.Substring(0, n) + "\u2026" : s; }

        static void Apply(State s, List<Note> got, HashSet<uint> all)
        {
            bool diff = s != Access; Access = s; if (diff) Mine(); if (all != null) gone.IntersectWith(all);
            got.RemoveAll(n => gone.Contains(n.Id));   // dismissed while the question was under way
            var had = new HashSet<uint>(Items.Select(n => n.Id)); var fresh = got.Where(n => !had.Contains(n.Id)).ToList(); diff |= fresh.Count > 0 || got.Count != Items.Count; Items = got;
            if (s == State.Allowed && first) { first = false; fresh.Clear(); }   // what was there before Halo started is not news
            foreach (Note n in fresh) n.Fresh = true; if (fresh.Count > 0) again = false;
            if (diff) Tell(); if (fresh.Count > 0 && Arrived != null && !Config.Now.Quiet) Arrived(); if (fresh.Count > 0) Toast.Offer(fresh);
        }
        public static void Say() { Tell(); NoteSound.Apply(false); }
        static void Tell() { if (Changed != null) Changed(); }
        public static void Read() { bool any = false; foreach (Note n in Items) if (n.Fresh) { n.Fresh = false; any = true; } if (any) Tell(); }
        public static void Dismiss(IEnumerable<Note> notes)
        {
            var l = notes.ToList(); if (l.Count == 0) return; var ids = new HashSet<uint>(l.Select(n => n.Id)); Items = Items.Where(n => !ids.Contains(n.Id)).ToList(); foreach (uint i in ids) gone.Add(i); Tell();
            if (App.Preview) return; Dispatcher ui = Dispatcher.CurrentDispatcher;
            Task.Run(delegate { foreach (uint i in ids) try { UserNotificationListener.Current.RemoveNotification(i); } catch (Exception e) { if (e.HResult == Lost) continue; uint x = i; ui.BeginInvoke(new Action(delegate { gone.Remove(x); again = true; Fault(e); })); } });
        }
        public static void ClearAll()
        {
            var ids = Items.Select(n => n.Id).ToList(); foreach (uint i in ids) gone.Add(i); Items = new List<Note>(); Tell(); if (App.Preview) return; Dispatcher ui = Dispatcher.CurrentDispatcher;
            Task.Run(delegate { try { UserNotificationListener.Current.ClearNotifications(); } catch (Exception e) { if (e.HResult != Lost) ui.BeginInvoke(new Action(delegate { foreach (uint i in ids) gone.Remove(i); again = true; Fault(e); })); } });
        }
        // Only ever after a click on "Allow". Windows may show its own question; must be asked from the UI thread.
        public static async void Ask()
        {
            try { State s = Of(await Wait(UserNotificationListener.Current.RequestAccessAsync())); if (s == State.Allowed) { Access = State.Unknown; Query(); } else { Access = s; Tell(); Settings(); } }
            catch (Exception e) { Fault(e); Settings(); }
        }
        public static void Settings() { Apps.Windows("ms-settings:privacy-notifications"); }   // only Windows can give this permission

        // The app behind a notification, or null when there is nothing to open (some of Windows' own messages).
        static bool Same(string a, string b) { return a != "" && string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
        public static string Target(Note n)
        {
            var i = Apps.All.Find(x => Same(x.Id, n.Aumid)) ?? Apps.All.Find(x => Same(x.Name, n.App)); if (i != null) return "shell:AppsFolder\\" + i.Id;
            return n.Aumid.IndexOf("SecurityAndMaintenance", StringComparison.OrdinalIgnoreCase) >= 0 || n.Aumid.IndexOf("Windows.Defender", StringComparison.OrdinalIgnoreCase) >= 0 ? "windowsdefender:" : null;
        }
        static Win Window(Note n) { return App.Tiler.Wins.Find(w => Same(w.Aumid, n.Aumid)) ?? App.Tiler.Wins.Find(w => Same(Bar.Name(w), n.App) || Same(w.Exe, n.App)); }
        public static ImageSource Icon(Note n, Action<ImageSource> later)
        {
            string id = Target(n) ?? ""; id = id.StartsWith("shell:") ? id.Substring(id.IndexOf('\\') + 1) : n.Aumid; return App.Preview ? Icons.For(id, "", "", n.App, 20) : Icons.Later(id, "", "", n.App, 40, later);
        }
        // One colour per app, taken from its icon.
        static readonly Dictionary<string, Color> hues = new Dictionary<string, Color>();
        public static Color Hue(Note n, ImageSource icon)
        {
            string k = n.Aumid + n.App; Color a, b; if (hues.TryGetValue(k, out a)) return a; var s = icon as System.Windows.Media.Imaging.BitmapSource; if (s == null) return Tints.A; try { Tints.Read(s, out a, out b); } catch { a = Tints.A; } if (hues.Count > 100) hues.Clear(); return hues[k] = a;
        }
        public static bool CanOpen(Note n) { return Target(n) != null || Window(n) != null || NoteClick.Read(n.Id).Launch != ""; }
        public static void Go(Note n)
        {
            Dispatcher ui0 = Dispatcher.CurrentDispatcher; IntPtr was = App.Tiler.Active; Task.Run(delegate { bool there = RealToast.Click(n); if (there) System.Threading.Thread.Sleep(600); ui0.BeginInvoke(new Action(delegate { if (!there) Else(n); else { Win w = Window(n); if (w != null && w.H != N.GetForegroundWindow()) Dock.Go(w); else if (w == null && WindowsPopup.Find().Contains(N.GetForegroundWindow())) N.Focus(was); } Dismiss(new[] { n }); })); });
        }
        // The notification of Windows was gone already: by the address that it carried, or else just the app.
        static void Else(Note n)
        {
            NoteClick.Way way = NoteClick.Read(n.Id); if (way.Kind == "protocol" && NoteClick.Safe(way.Launch)) { Apps.Open(way.Launch, null); return; }
            if (n.Aumid == "" || way.Launch == "") { Front(n); return; } Dispatcher ui = Dispatcher.CurrentDispatcher;
            Task.Run(delegate { bool took = false; try { took = NoteClick.Tell(n.Aumid, way.Launch); } catch (Exception e) { Log.Write("notification click: " + e.GetType().Name); } if (took) System.Threading.Thread.Sleep(500); ui.BeginInvoke(new Action(delegate { Win w = Window(n); if (!took || w != null && w.H != App.Tiler.Active) Front(n); })); });
        }
        static void Front(Note n) { Win w = Window(n); if (w != null) { Dock.Go(w); return; } string t = Target(n); if (t != null) Apps.Open(t, null); }
    }

    // The bell at the far right of the bar.
    public class Bell : Border
    {
        readonly RotateTransform body = new RotateTransform(0, 7, 1), tongue = new RotateTransform(0, 7, 1); readonly ScaleTransform pop = new ScaleTransform(0, 0, 3, 3); readonly Grid art; readonly Border hit; bool lit;
        static readonly Geometry Dome = Fixed(Geometry.Parse("M7,1.5 C4.7,1.5 3.1,3.3 3.1,5.6 L3.1,7.9 L1.9,10.5 L12.1,10.5 L10.9,7.9 L10.9,5.6 C10.9,3.3 9.3,1.5 7,1.5 Z")), Clapper = Fixed(Geometry.Parse("M5.4,12 A1.65,1.65 0 0 0 8.6,12")),
            Notch = Fixed(new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(-6, -6, 26, 26)), new EllipseGeometry(new Point(11, 3), 4.6, 4.6)));
        static Geometry Fixed(Geometry g) { g.Freeze(); return g; }
        static System.Windows.Shapes.Path Line(Geometry g, Transform t) { return new System.Windows.Shapes.Path { Data = g, Stroke = Ui.White, StrokeThickness = 1.1, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, RenderTransform = t }; }

        public Bell(Bar b)
        {
            art = new Grid { Width = 14, Height = 14 }; art.Children.Add(Line(Dome, body)); art.Children.Add(Line(Clapper, tongue));
            var dot = new Ellipse { Width = 6, Height = 6, Fill = Ui.AccentB, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(8, 0, 0, 0), RenderTransform = pop };
            var all = new Grid { Width = 14, Height = 14, VerticalAlignment = VerticalAlignment.Center }; all.Children.Add(art); all.Children.Add(dot);
            hit = Ui.Button(all, delegate { Still(); NotifyCenter.Toggle(b); }, "Notifications"); Child = hit;
            hit.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Menu(); };
            Notify.Changed += Show; Notify.Arrived += Ring; IsVisibleChanged += delegate { Notify.Gate(); if (!IsVisible) Still(); }; Show(); Notify.Join(this);
        }
        public void Stop() { Notify.Changed -= Show; Notify.Arrived -= Ring; Still(); Notify.Part(this); }
        static void Menu()
        {
            POINT p; N.GetCursorPos(out p); var l = new List<MenuEntry>(); bool any = Notify.Items.Count > 0;
            l.Add(new MenuEntry("\uE73E", "Mark all as read", null, Notify.Read) { Off = Notify.Unread == 0 }); l.Add(new MenuEntry("\uE74D", "Clear all", null, Notify.ClearAll) { Off = !any }); l.Add(MenuEntry.Rule);
            l.Add(new MenuEntry("\uE708", "Quiet", null, Hush) { Checked = Config.Now.Quiet }); l.Add(new MenuEntry("\uE7F4", "Notification settings", null, delegate { SettingsHub.Open("notify"); })); l.Add(new MenuEntry("\uE713", "Notification access\u2026", null, Notify.Settings)); HaloMenu.Show(p.X, p.Y, l);
        }
        internal static void Hush() { Config.Now.Quiet = !Config.Now.Quiet; Config.Save(); if (Config.Now.Quiet) Toast.Clear(); Notify.Say(); }
        void Show()
        {
            int n = Notify.Unread; art.Opacity = Config.Now.Quiet ? 0.5 : 1; string tip = Config.Now.Quiet ? "Notifications (quiet)" : n == 0 ? "Notifications" : n == 1 ? "1 new notification" : n + " new notifications"; if (!Equals(hit.ToolTip, tip)) hit.ToolTip = tip;
            bool on = n > 0; if (on == lit) return; lit = on; art.Clip = on ? Notch : null;
            if (App.Preview || Config.Now.AnimationMs == 0 || !IsVisible) { pop.BeginAnimation(ScaleTransform.ScaleXProperty, null); pop.BeginAnimation(ScaleTransform.ScaleYProperty, null); pop.ScaleX = pop.ScaleY = on ? 1 : 0; return; }
            DoubleAnimation a = on ? new DoubleAnimation(1, Ui.Ms(300)) { EasingFunction = new BackEase { Amplitude = 0.6, EasingMode = EasingMode.EaseOut } } : Ui.Ease(0, 160);
            pop.BeginAnimation(ScaleTransform.ScaleXProperty, a); pop.BeginAnimation(ScaleTransform.ScaleYProperty, a);
        }
        void Ring()   // one gentle swing, the clapper a little behind
        {
            if (!IsVisible || Config.Now.AnimationMs == 0 || Flyout.Open is NotifyFlyout) return;
            body.BeginAnimation(RotateTransform.AngleProperty, Swing(0, 13)); tongue.BeginAnimation(RotateTransform.AngleProperty, Swing(70, 19));
        }
        static AnimationTimeline Swing(int late, double a)
        {
            var k = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop }; var e = new SineEase { EasingMode = EasingMode.EaseInOut }; double[] v = { a, -a * 0.75, a * 0.48, -a * 0.24, 0 }; int t = late;
            if (late > 0) k.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(late))));
            for (int i = 0; i < v.Length; i++) { t += i == 0 ? 110 : 185; k.KeyFrames.Add(new EasingDoubleKeyFrame(v[i], KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(t)), e)); }
            return k;
        }
        void Still() { foreach (RotateTransform r in new[] { body, tongue }) if (r.HasAnimatedProperties) r.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, Ui.Ms(120)) { FillBehavior = FillBehavior.Stop }); }
        internal void Pose(double angle, double late) { body.Angle = angle; tongue.Angle = late; }   // previews
    }

    class NotifyFlyout : Flyout { public NotifyFlyout(Mon m, string kind, FrameworkElement body, double w) : base(m, kind, body, w) { } }

    // The panel under the bell.
    public static class NotifyCenter
    {
        const double W = 380;
        public static void Toggle(Bar b) { if (Flyout.Toggle("notify")) Open(b, "notify", null); }
        // Asked once: who shows the pop-ups?
        static FrameworkElement Offer(Action fit, Action shut)
        {
            if (Config.Now.ToastAsked || Config.Now.HaloToasts || Notify.Access != Notify.State.Allowed) return null; Border box = null; Action<bool> say = yes => { if (App.Preview) return; Config.Now.ToastAsked = true; Config.Now.HaloToasts = yes; Config.Save(); Notify.Gate(); box.Visibility = Visibility.Collapsed; fit(); };
            var a = Ui.T("Let Halo show the pop-ups?", 12.5, null, true); var t = Ui.T("They come in the bottom right, and Windows' own stay away.", 11.5, Ui.Dim, false); t.TextWrapping = TextWrapping.Wrap; t.Width = 250; t.HorizontalAlignment = HorizontalAlignment.Left;
            var ok = Ui.Button(Ui.T("Yes", 12, null, true), () => say(true), null); ok.Background = Ui.Hover; var no = Ui.Button(Ui.T("No thanks", 12, Ui.Dim, false), () => say(false), null);
            var side = Ui.Col(ok, no.At(0, 3, 0, 0)); side.VerticalAlignment = VerticalAlignment.Center; foreach (Border x in new[] { ok, no }) ((TextBlock)x.Child).HorizontalAlignment = HorizontalAlignment.Center;
            var d = new DockPanel(); DockPanel.SetDock(side, System.Windows.Controls.Dock.Right); d.Children.Add(side); d.Children.Add(Ui.Col(a, t.At(0, 2, 0, 0))); box = new Border { Child = d, Padding = new Thickness(12, 9, 8, 9), CornerRadius = new CornerRadius(11), BorderBrush = Ui.Line, BorderThickness = new Thickness(1), Background = Tints.Line(Tints.Alpha(Tints.A, 40), Tints.Alpha(Tints.B, 26), 20), Margin = new Thickness(0, 0, 0, 12) }; return box;
        }
        internal static void Open(Bar b, string kind, Action<NotifyList> pose)
        {
            Toast.Clear(); Notify.Now(); double room = b.Room / b.M.Scale - 8 - 13 - 42; Flyout f = null;
            var count = Ui.T("", 12, Ui.Dim, false).At(8, 2, 0, 0); var clear = Ui.Button(Ui.T("Clear all", 12, Ui.Dim, false), Notify.ClearAll, null); clear.HorizontalAlignment = HorizontalAlignment.Right; clear.VerticalAlignment = VerticalAlignment.Center;
            var head = new Grid { Height = 32, Margin = new Thickness(4, 0, 0, 10) }; head.Children.Add(Ui.Row(Ui.T("Notifications", 16, null, true), count)); var moon = Ui.I("\uE708", 13); Border hush = null; hush = Ui.Button(moon, delegate { if (!App.Preview) Bell.Hush(); }, null); hush.Width = hush.Height = 28; hush.Padding = new Thickness(0); hush.CornerRadius = new CornerRadius(14); hush.BorderThickness = new Thickness(1);
            var tools = Ui.Row(clear, hush.At(4, 0, 0, 0)); tools.HorizontalAlignment = HorizontalAlignment.Right; head.Children.Add(tools); var offer = Offer(delegate { if (f != null) f.Refit(); }, delegate { if (f != null) f.Shut(); }); if (offer != null) room -= 92;
            var list = new NotifyList(W, room, delegate { if (f != null && !App.Preview) f.Refit(); }, delegate { if (f != null) f.Shut(); });
            Action show = delegate { int n = Notify.Items.Count; bool q = Config.Now.Quiet; moon.Foreground = q ? Tints.Flat(Tints.B) : Ui.Dim; hush.BorderBrush = q ? Tints.Flat(Tints.Alpha(Tints.B, 130)) : Ui.Line; hush.ToolTip = q ? "Quiet is on: no pop-ups from Halo" : "Quiet: no pop-ups from Halo"; count.Text = q ? (n == 0 ? "quiet" : n + "  \u00B7  quiet") : n == 0 ? "" : n.ToString(); clear.Visibility = n == 0 ? Visibility.Collapsed : Visibility.Visible; list.Sync(true); };
            list.Sync(false); show(); if (pose != null) pose(list);
            f = new NotifyFlyout(b.M, kind, offer == null ? Ui.Col(head, list) : Ui.Col(head, offer, list), W);
            if (!App.Preview)
            {
                var min = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(30) }; min.Tick += delegate { list.Times(); }; min.Start();
                bool gone = false; Action change = delegate { if (gone) return; show(); if (Notify.Unread > 0) Notify.Read(); };   // seen as it comes in
                f.Closed += delegate { gone = true; min.Stop(); Notify.Changed -= change; list.Close(); };
                f.Drop(b.M.Full.R, b.Under, false); list.Enter(); Notify.Read(); Notify.Changed += change;
            }
            else f.Drop(b.M.Full.R, b.Under, false);
        }
    }

    // Cards grouped by app. Everything is placed by hand and moved with transforms only, so gliding never causes a new layout.
    class NotifyList : Grid
    {
        const double Pad = 13, HeadH = 32, Gap = 6, GroupGap = 14, Peek = 6; const int Glide = 280;
        class Piece { public FrameworkElement E; public readonly TranslateTransform T = new TranslateTransform(); public double Y, H; public bool New = true, Out; }
        class Card : Piece { public Note N; public TextBlock Time; public SolidColorBrush Back; }
        class Group { public string Key; public Note Top; public List<Note> Notes; public bool Open; public Piece Head, One, Two; public TextBlock Count; public Border Arrow; public LinearGradientBrush Glow = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0.35) }; public LinearGradientBrush Rim = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) }; public readonly List<Card> Cards = new List<Card>(); }

        readonly double wide, room; readonly Action refit, close; readonly Canvas can = new Canvas { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top }; readonly StartScroll scroll = new StartScroll();
        readonly List<Group> groups = new List<Group>(); readonly DispatcherTimer settle = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(Glide + 260) }; FrameworkElement note; string noteKind = ""; double goal; bool shut; readonly Dust dust = new Dust();
        internal static bool Film; static bool Still { get { return App.Preview && !Film || Config.Now.AnimationMs == 0; } }

        public NotifyList(double w, double max, Action fit, Action leave)
        {
            wide = w - 2 * Pad; room = max; refit = fit; close = leave; Margin = new Thickness(-Pad, 0, -Pad, -Pad); can.Width = w;
            System.Windows.Documents.TextElement.SetFontFamily(can, Ui.Font); System.Windows.Documents.TextElement.SetForeground(can, Ui.White); TextOptions.SetTextFormattingMode(can, TextFormattingMode.Display);   // the cards are measured before the window exists
            can.UseLayoutRounding = true; scroll.Content = can; Children.Add(scroll); Children.Add(dust); settle.Tick += delegate { settle.Stop(); if (shut) return; can.Height = goal; Fit(); };
        }
        public void Close() { shut = true; settle.Stop(); dust.Stop(); can.Children.Clear(); groups.Clear(); }

        // ---- what should be there, compared with what is
        public void Sync(bool move)
        {
            if (shut) return; move &= !Still; int left = 0; var made = new List<Group>();
            foreach (var x in Notify.Items.GroupBy(n => n.Aumid == "" ? n.App : n.Aumid).OrderByDescending(x => x.Max(n => n.At)))
            {
                Group g = groups.Find(k => k.Key == x.Key); if (g == null) g = new Group { Key = x.Key }; g.Notes = x.OrderByDescending(n => n.At).ToList(); g.Top = g.Notes[0]; if (g.Notes.Count < 2) g.Open = false; made.Add(g);
            }
            foreach (Group g in groups.Where(k => !made.Contains(k)).ToList()) { foreach (Card c in g.Cards) Away(c, true, 0, ref left, move); Vanish(g.Head, move); Vanish(g.One, move); Vanish(g.Two, move); }
            groups.Clear(); groups.AddRange(made);
            foreach (Group g in groups)
            {
                if (g.Head == null) { g.Head = Header(g); g.One = Edge(10, 17); g.Two = Edge(20, 10); }
                var want = g.Open ? g.Notes : g.Notes.Take(1).ToList();
                foreach (Card c in g.Cards.Where(c => !want.Contains(c.N)).ToList()) { g.Cards.Remove(c); bool dead = !g.Notes.Contains(c.N); Away(c, dead, g.Cards.Count > 0 ? g.Cards[0].Y : c.Y, ref left, move); }
                for (int i = 0; i < want.Count; i++) { Note n = want[i]; int at = g.Cards.FindIndex(c => c.N == n); if (at < 0) g.Cards.Insert(i, Make(n, g)); else if (at != i) { Card c = g.Cards[at]; g.Cards.RemoveAt(at); g.Cards.Insert(i, c); } }
            }
            Place(move, left > 0 ? Math.Min(460, 215 + left * Wave) : 0); Message(move);
        }
        void Place(bool move, int wait)
        {
            double y = 0;
            foreach (Group g in groups)
            {
                bool stack = !g.Open && g.Notes.Count > 1; g.Count.Text = g.Notes.Count > 1 ? g.Notes.Count.ToString() : ""; g.Arrow.Visibility = g.Notes.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
                var turn = (RotateTransform)((FrameworkElement)g.Arrow.Child).RenderTransform; double angle = g.Open ? 180 : 0; if (move) turn.BeginAnimation(RotateTransform.AngleProperty, Ui.Ease(angle, 240)); else { turn.BeginAnimation(RotateTransform.AngleProperty, null); turn.Angle = angle; }
                Put(g.Head, y, y - 10, move, wait, 0); y += HeadH; double top = y; int i = 0;
                foreach (Card c in g.Cards) { Panel.SetZIndex(c.E, i == 0 ? 3 : 2); Put(c, y, g.Cards.Count > 1 && i > 0 ? top : y - 10, move, wait, Math.Min(i, 8) * 24); y += c.H + Gap; i++; }
                if (stack) { y -= Gap; Put(g.One, y, y - Peek, move, wait, 0); y += Peek; if (g.Notes.Count > 2) { Put(g.Two, y, y - Peek, move, wait, 0); y += Peek; } }
                Dim(g.One, stack, move); Dim(g.Two, stack && g.Notes.Count > 2, move); y += (stack ? 0 : -Gap) + GroupGap;
            }
            goal = groups.Count == 0 ? 0 : y - GroupGap + Pad; if (!move || goal >= can.Height || double.IsNaN(can.Height)) { settle.Stop(); can.Height = goal; Fit(); } else { settle.Stop(); settle.Start(); }
        }
        void Fit() { double h = groups.Count == 0 ? (note == null ? 200 : note.Height) : Math.Min(room + Pad, goal); if (Math.Abs(h - (double.IsNaN(Height) ? 0 : Height)) < 0.5) return; Height = h; refit(); }

        void Put(Piece p, double y, double from, bool move, int wait, int late)
        {
            bool born = p.New; p.New = false; if (!born && Math.Abs(p.Y - y) < 0.1) return; p.Y = y;
            if (!move) { p.T.BeginAnimation(TranslateTransform.YProperty, null); p.T.Y = y; return; }
            if (born) { p.T.Y = from; if (!(p.E.Tag is string)) p.E.BeginAnimation(OpacityProperty, Ui.From(0, 1, wait + late, 200)); }
            double had = p.T.Y; p.T.BeginAnimation(TranslateTransform.YProperty, null); p.T.Y = y; p.T.BeginAnimation(TranslateTransform.YProperty, Ui.Spring(had, y, wait + late, Glide + 170));
        }
        void Dim(Piece p, bool on, bool move) { double to = on ? 1 : 0; p.E.IsHitTestVisible = on; if (move) p.E.BeginAnimation(OpacityProperty, Ui.Ease(to, 200)); else { p.E.BeginAnimation(OpacityProperty, null); p.E.Opacity = to; } }
        void Vanish(Piece p, bool move) { if (p != null) Exit(p, 0, move, 160); }
        void Exit(Piece p, int wait, bool move, int ms)
        {
            p.Out = true; p.E.IsHitTestVisible = false; if (!move) { can.Children.Remove(p.E); return; }
            var o = Ui.Ease(0, ms); o.BeginTime = TimeSpan.FromMilliseconds(wait); o.Completed += delegate { can.Children.Remove(p.E); }; p.E.BeginAnimation(OpacityProperty, o);
        }
        const int Wave = 45;
        // A dismissed card crumbles into dust, several of them as a wave from the top; a card of a closing group slides back under the first one.
        void Away(Card c, bool dead, double under, ref int n, bool move)
        {
            if (c.Out) return; int wait = dead ? Math.Min(n++, 9) * Wave : 0;
            if (dead && move)
            {
                Point at = c.E.TranslatePoint(new Point(), this); at.X += 0; if (at.Y < ActualHeight && at.Y + c.H > 0) { dust.Burst(c.E, at, wait); Exit(c, wait + Dust.Time, true, 30); return; }
            } if (!dead) Panel.SetZIndex(c.E, 0); if (move) { var a = Ui.Ease(dead ? wide + 40 : under, dead ? 300 : Glide); a.BeginTime = TimeSpan.FromMilliseconds(wait); c.T.BeginAnimation(dead ? TranslateTransform.XProperty : TranslateTransform.YProperty, a); }
            Exit(c, wait, move, dead ? 260 : 170);
        }
        public void Enter()   // the first cards drift in from the side
        {
            if (Still) return; int i = 0;
            foreach (Group g in groups) foreach (Piece p in new[] { g.Head }.Concat(g.Cards)) { if (i > 13) return; p.T.BeginAnimation(TranslateTransform.XProperty, Ui.From(26, 0, 30 + 16 * i++, 320)); }
        }
        public void Times() { foreach (Group g in groups) foreach (Card c in g.Cards) { string s = Ago(c.N.At); if (c.Time.Text != s) c.Time.Text = s; } }
        public static string Ago(DateTime t)
        {
            var d = DateTime.Now - t; if (d.TotalSeconds < 60) return "now"; if (d.TotalMinutes < 60) return (int)d.TotalMinutes + " min"; if (t.Date == DateTime.Today) return (int)d.TotalHours + " h";
            if (t.Date == DateTime.Today.AddDays(-1)) return "Yesterday"; return t > DateTime.Today.AddDays(-6) ? t.ToString("dddd") : t.ToString("d MMM");
        }

        // ---- the pieces
        Piece Add(Piece p, FrameworkElement e, double x, double w, int z) { p.E = e; e.Width = w; e.RenderTransform = p.T; Canvas.SetLeft(e, x); Panel.SetZIndex(e, z); can.Children.Add(e); return p; }
        Piece Edge(double inset, byte a) { var e = new Border { Height = Peek, Background = Ui.B(a, 255, 255, 255), CornerRadius = new CornerRadius(0, 0, 10, 10), BorderBrush = Ui.B((byte)(a * 2), 255, 255, 255), BorderThickness = new Thickness(1, 0, 1, 1), Tag = "edge" }; e.MouseLeftButtonUp += delegate { Group g = groups.Find(k => k.One.E == e || k.Two.E == e); if (g != null) Flip(g); }; return Add(new Piece(), e, Pad + inset, wide - 2 * inset, 1); }
        Piece Header(Group g)
        {
            var img = new Image { Width = 14, Height = 14, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality); var ring = new Ellipse { Width = 23, Height = 23, StrokeThickness = 1.3 }; var spark = new Ellipse { Width = 3.6, Height = 3.6, Fill = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(17.2, 1.4, 0, 0) };
            var halo = new Grid { Width = 24, Height = 24, Margin = new Thickness(0, 0, 8, 0) }; halo.Children.Add(ring); halo.Children.Add(img); halo.Children.Add(spark);
            Action<ImageSource> dress = s => { img.Source = s; Color h = Notify.Hue(g.Top, s); ring.Stroke = Tints.Line(h, Tints.Alpha(h, 50), 60); g.Glow.GradientStops = new GradientStopCollection { new GradientStop(Tints.Alpha(h, 46), 0), new GradientStop(Tints.Alpha(h, 12), 0.55), new GradientStop(Tints.Alpha(h, 0), 1) }; g.Rim.GradientStops = new GradientStopCollection { new GradientStop(Tints.Alpha(h, 120), 0), new GradientStop(Color.FromArgb(38, 255, 255, 255), 0.4), new GradientStop(Color.FromArgb(22, 255, 255, 255), 1) }; }; dress(Notify.Icon(g.Top, dress));
            var name = Ui.T(g.Top.App, 12.5, null, true); name.MaxWidth = 210; g.Count = Ui.T("", 12, Ui.Dim, false).At(7, 0, 0, 0);
            g.Arrow = new Border { Width = 22, Height = 22, Child = Ui.I("\uE70D", 9) }; var ar = (TextBlock)g.Arrow.Child; ar.Foreground = Ui.Dim; ar.RenderTransformOrigin = new Point(0.5, 0.5); ar.RenderTransform = new RotateTransform();
            var x = Cross("Clear these", delegate { Notify.Dismiss(g.Notes); }); x.Opacity = 0;
            var right = Ui.Row(x, g.Arrow); right.HorizontalAlignment = HorizontalAlignment.Right; var row = new Grid { Background = Ui.Clear, Height = HeadH - 4, Margin = new Thickness(0, 0, 0, 4) }; row.Children.Add(Ui.Row(halo, name, g.Count).At(4, 0, 0, 0)); row.Children.Add(right);
            row.MouseEnter += delegate { x.BeginAnimation(OpacityProperty, Ui.Ease(1, 140)); }; row.MouseLeave += delegate { x.BeginAnimation(OpacityProperty, Ui.Ease(0, 180)); };
            row.MouseLeftButtonUp += delegate { Flip(g); }; return Add(new Piece { H = HeadH }, row, Pad, wide, 4);
        }
        void Flip(Group g) { if (g.Notes.Count < 2) return; g.Open = !g.Open; Sync(true); }
        static Border Cross(string tip, Action a)
        {
            var i = Ui.I("\uE711", 9); var b = Ui.Button(i, a, tip); b.Width = b.Height = 22; b.Padding = new Thickness(0); b.CornerRadius = new CornerRadius(11); b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; }; return b;
        }
        Card Make(Note n, Group g0)
        {
            var c = new Card { N = n }; string title = n.Title != "" ? n.Title : n.App; bool can1 = Notify.CanOpen(n);
            c.Time = Ui.T(Ago(n.At), 11.5, Ui.Dim, false); c.Time.HorizontalAlignment = HorizontalAlignment.Right; var x = Cross("Dismiss", delegate { Notify.Dismiss(new[] { n }); }); x.HorizontalAlignment = HorizontalAlignment.Right; x.Margin = new Thickness(0, -3, -5, -3); x.Opacity = 0;
            var end = new Grid { MinWidth = 24, Margin = new Thickness(10, 0, 0, 0) }; end.Children.Add(c.Time); end.Children.Add(x); Grid.SetColumn(end, 2);
            var top = new Grid(); foreach (var g in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto }) top.ColumnDefinitions.Add(new ColumnDefinition { Width = g });
            if (n.Fresh) top.Children.Add(new Ellipse { Width = 6, Height = 6, Fill = Ui.AccentB, Margin = new Thickness(0, 1, 7, 0), VerticalAlignment = VerticalAlignment.Center });
            var t = Ui.T(title, 13, null, true); if (n.Text == "") { t.TextWrapping = TextWrapping.Wrap; t.LineHeight = 18; t.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; t.MaxHeight = 36; c.Time.VerticalAlignment = VerticalAlignment.Top; } Grid.SetColumn(t, 1); top.Children.Add(t); top.Children.Add(end); var col = Ui.Col(top);
            if (n.Text != "") { var p = Ui.T(n.Text, 12.5, Ui.B(190, 255, 255, 255), false); p.TextWrapping = TextWrapping.Wrap; p.LineHeight = 17; p.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; p.MaxHeight = 68; col.Children.Add(p.At(0, 3, 0, 0)); }
            var back = new SolidColorBrush(Color.FromArgb(26, 255, 255, 255)); c.Back = back; var skin = new Grid(); skin.Children.Add(new Border { Background = g0.Glow, CornerRadius = new CornerRadius(11) }); skin.Children.Add(new Border { BorderBrush = g0.Rim, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(11) }); skin.Children.Add(col.At(12, 9, 12, 10)); var e = new Border { Child = skin, Background = back, CornerRadius = new CornerRadius(11) }; if (can1) e.Cursor = Cursors.Hand; x.Cursor = Cursors.Arrow;
            Action<bool> over = on =>
            {
                back.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(Color.FromArgb((byte)(on ? 46 : 26), 255, 255, 255), Ui.Ms(on ? 110 : 190)));
                c.Time.BeginAnimation(OpacityProperty, Ui.Ease(on ? 0 : 1, 140)); x.BeginAnimation(OpacityProperty, Ui.Ease(on ? 1 : 0, 140));
            };
            e.MouseEnter += delegate { over(true); }; e.MouseLeave += delegate { over(false); };
            Point from = new Point(); bool held = false, drag = false; double lastX = 0, pace = 0; int lastT = 0;
            e.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs a) { held = true; drag = false; from = a.GetPosition(this); lastX = from.X; lastT = a.Timestamp; pace = 0; e.CaptureMouse(); a.Handled = true; };
            e.MouseMove += delegate(object s, MouseEventArgs a)
            {
                if (!held) return; double px = a.GetPosition(this).X, dx = px - from.X; if (!drag) { if (Math.Abs(dx) < 6) return; drag = true; c.T.BeginAnimation(TranslateTransform.XProperty, null); }
                int dt = a.Timestamp - lastT; if (dt > 0) { pace = 0.6 * pace + 0.4 * (px - lastX) / dt; lastX = px; lastT = a.Timestamp; }
                c.T.X = dx > 0 ? dx : dx * 0.15; e.BeginAnimation(OpacityProperty, null); e.Opacity = 1 - 0.6 * Ui.Clamp(dx / wide, 0, 1);
            };
            Action back0 = delegate { if (c.Out) return; if (Still) { c.T.X = 0; e.Opacity = 1; } else { c.T.BeginAnimation(TranslateTransform.XProperty, Ui.Ease(0, 260)); e.BeginAnimation(OpacityProperty, Ui.Ease(1, 200)); } };
            e.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs a)
            {
                if (!held) return; held = false; double dx = c.T.X; int rest = a.Timestamp - lastT; e.ReleaseMouseCapture(); a.Handled = true;
                if (drag) { if (dx > wide * 0.32 || dx > 24 && pace > 0.7 && rest < 60) Notify.Dismiss(new[] { n }); else back0(); }
                else if (can1 && e.IsMouseOver) { close(); Notify.Go(n); }
            };
            e.LostMouseCapture += delegate { if (held) { held = false; if (drag) back0(); } };
            Add(c, e, Pad, wide, 2); e.Measure(new Size(wide, double.PositiveInfinity)); c.H = Math.Ceiling(e.DesiredSize.Height); return c;
        }

        // ---- nothing to show
        void Message(bool move)
        {
            string k = groups.Count > 0 ? "" : Notify.Access == Notify.State.Allowed ? "empty" : Notify.Access == Notify.State.Unknown ? "wait" : Notify.Access == Notify.State.Ask ? "ask" : "no"; if (k == noteKind) return; noteKind = k;
            if (note != null) { Children.Remove(note); note = null; }
            if (k != "") { note = k == "empty" || k == "wait" ? Empty(k == "wait") : Locked(k == "ask"); Children.Add(note); if (move) Ui.Fade(note, 0, 1, dust.Busy ? 1500 : 180, 420); }
            if (!move) Fit(); else if (!settle.IsEnabled) Fit();
        }
        static TextBlock Centre(TextBlock t) { t.HorizontalAlignment = HorizontalAlignment.Center; t.TextAlignment = TextAlignment.Center; t.TextWrapping = TextWrapping.Wrap; return t; }
        static FrameworkElement Empty(bool wait)
        {
            var c = Ui.Col(new EmptyRing(), Centre(Ui.T(wait ? "One moment" : "All caught up", 15, null, true)).At(0, 12, 0, 0), Centre(Ui.T(wait ? "Looking for your notifications" : "New notifications will show up here", 12, Ui.Dim, false)).At(0, 3, 0, 0));
            c.VerticalAlignment = VerticalAlignment.Center; return new Border { Height = 200, VerticalAlignment = VerticalAlignment.Top, Child = c, Padding = new Thickness(0, 0, 0, 18) };
        }
        FrameworkElement Locked(bool ask)
        {
            var ok = Ui.Button(Centre(Ui.T(ask ? "Allow access" : "Open Windows settings", 13, Ui.B(255, 16, 20, 30), true)), delegate { close(); if (ask) Notify.Ask(); else Notify.Settings(); }, null); ok.Background = Ui.AccentB; ok.Padding = new Thickness(16, 7, 16, 8); ok.HorizontalAlignment = HorizontalAlignment.Center; ok.Cursor = Cursors.Hand;
            var c = Ui.Col(new Logo(64) { HorizontalAlignment = HorizontalAlignment.Center }, Centre(Ui.T("Notifications are private", 15, null, true)).At(0, 12, 0, 0),
                Centre(Ui.T(ask ? "Windows wants your permission before Halo can show them here. They stay on this PC and are never saved." : "Turn on notification access in Windows settings and they will show up here. Halo never saves them.", 12, Ui.Dim, false)).At(34, 4, 34, 14), ok);
            c.VerticalAlignment = VerticalAlignment.Center; return new Border { Height = 268, VerticalAlignment = VerticalAlignment.Top, Child = c, Padding = new Thickness(0, 0, 0, 18) };
        }

        // ---- previews
        internal string Check() { return "pieces " + can.Children.Count + " height " + can.Height + "/" + Height + " cards " + string.Join(" ", groups.SelectMany(g => g.Cards).Select(c => Math.Round(c.T.Y) + (Math.Abs(c.T.Y - c.Y) < 0.5 && Math.Abs(c.T.X) < 0.5 && c.E.Opacity > 0.99 ? "" : "!"))); }
        internal bool Dusty { get { return dust.Busy; } }
        internal void Press(int i) { Flip(groups[i]); }
        internal void Expand(int i) { groups[i].Open = true; Sync(false); }
        internal void Drag(int i, double x) { Card c = groups[i].Cards[0]; c.T.X = x; c.E.Opacity = 1 - 0.6 * x / wide; }
        internal void Hover(int i) { Card c = groups[i].Cards[0]; c.Time.Opacity = 0; c.Back.Color = Color.FromArgb(46, 255, 255, 255); ((UIElement)((Grid)c.Time.Parent).Children[1]).Opacity = 1; }
    }

    // Nothing to do: Halo's ring turns once, slowly, and settles.
    class EmptyRing : Grid
    {
        public EmptyRing()
        {
            Width = Height = 72; HorizontalAlignment = HorizontalAlignment.Center; var l = new Logo(72); var t = new RotateTransform(); l.RenderTransformOrigin = new Point(0.5, 0.5); l.RenderTransform = t; Children.Add(l); var ok = Ui.I("\uE73E", 15); ok.Foreground = Ui.B(200, 255, 255, 255); Children.Add(ok);
            Loaded += delegate { if (!Media.Animate) return; t.BeginAnimation(RotateTransform.AngleProperty, Fx.Keys(new double[] { -300, 0 }, new[] { 0, 1100 }, null, Fx.Out)); Ui.Fade(ok, 0, 1, 1000, 420); };
        }
    }

    // Pictures with made-up notifications; never the real ones.
    public static class NotifyPreview
    {
        static Note F(uint id, string app, string aumid, double min, string title, string text, bool fresh) { return new Note { Id = id, App = app, Aumid = aumid, At = DateTime.Now.AddMinutes(-min), Title = title, Text = text, Fresh = fresh }; }
        static string Id(string name) { var i = Apps.All.Find(x => x.Name == name); return i == null ? name : i.Id; }
        internal static List<Note> Many()
        {
            string di = Id("Discord"), cl = Id("Claude"), sp = Id("Spotify"), se = "Windows.SystemToast.SecurityAndMaintenance", st = Id("Steam");
            return new List<Note> {
                F(1, "Discord", di, 0.4, "Mila", "Are we still on for tonight? I can be there around eight.", true), F(2, "Discord", di, 6, "Study group", "Sam: I uploaded the notes", true), F(3, "Discord", di, 31, "Mila", "Look at this", false), F(4, "Discord", di, 48, "Jonas", "Thanks!", false),
                F(5, "Claude", cl, 12, "Task finished", "The report is ready. Three files were changed and all checks passed. Open the conversation to see the summary, the list of changes and the two questions that still need an answer from you before the next step can start. There is more below.", true), F(6, "Claude", cl, 95, "Needs your input", "Which colour should the header have?", false),
                F(7, "Steam", st, 170, "Your download is complete and ready to play right now", "", false), F(8, "Windows Security", se, 1500, "No threats found", "Your device was scanned. No action is needed.", false) };
        }
        static Action With(Bar b, string kind, Func<List<Note>> l, Notify.State s, Action<NotifyList> pose) { return delegate { Notify.Items = l(); Notify.Access = s; NotifyCenter.Open(b, kind, pose); }; }
        static void Bells(Bar b)
        {
            var row = Ui.Row(); row.HorizontalAlignment = HorizontalAlignment.Center;
            for (int i = 0; i < 6; i++)
            {
                Notify.Items = new List<Note> { F(1, "A", "a", 1, "", "", i % 3 > 0) }; var x = new Bell(b); if (i % 3 == 2) x.Pose(13, 18);
                var g = new Grid { Width = i < 3 ? 40 : 150 }; if (i > 2) x.LayoutTransform = new ScaleTransform(5, 5); x.HorizontalAlignment = HorizontalAlignment.Center; g.Children.Add(x); row.Children.Add(g);
            }
            App.Shoot(row, 600, 120, "bells");
        }
        public static Dictionary<string, Action> All(Bar b)
        {
            Config.Now.ToastAsked = true; Func<List<Note>> none = () => new List<Note>(); var ok = Notify.State.Allowed;
            return new Dictionary<string, Action> {
                { "bells", () => Bells(b) }, { "notifymany", With(b, "notifymany", Many, ok, null) }, { "notifyopen", With(b, "notifyopen", Many, ok, l => l.Expand(0)) }, { "notifyswipe", With(b, "notifyswipe", Many, ok, l => { l.Hover(0); l.Drag(1, 110); }) },
                { "notify-asktoast", delegate { Config.Now.ToastAsked = false; With(b, "notify-asktoast", () => Many().Take(3).ToList(), ok, null)(); Config.Now.ToastAsked = true; } }, { "notifyquiet", delegate { Config.Now.Quiet = true; With(b, "notifyquiet", Many, ok, null)(); Config.Now.Quiet = false; } }, { "toasts", () => Toast.Pictures(b) }, { "notifyfilm", () => MusicTest.NotifyFilm() }, { "notify-check", () => MusicTest.NotifyCheck() }, { "notifyone", With(b, "notifyone", () => Many().Take(1).ToList(), ok, null) }, { "notifyempty", With(b, "notifyempty", none, ok, null) }, { "notifyask", With(b, "notifyask", none, Notify.State.Ask, null) }, { "notifyno", With(b, "notifyno", none, Notify.State.Denied, null) } };
        }
    }
}
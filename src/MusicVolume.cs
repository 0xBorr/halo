using System; using System.Collections.Generic; using System.Diagnostics; using System.Linq; using System.Threading.Tasks; using System.Windows; using System.Windows.Controls; using System.Windows.Input; using System.Windows.Media; using System.Windows.Threading;
using Edge = System.Windows.Controls.Dock;
namespace Halo
{
    // The volume of the music app itself, as in the Windows mixer. Some apps (Spotify) have several sound sessions; they move together.
    static class MusicVoice
    {
        internal static Func<string, SetVoice> Fake; internal static Action<string, double, int> FakeSet;   // tests
        static readonly object gate = new object(); static string app; static double percent = -1; static int mute = -1; static bool busy;
        public static SetVoice Read(string id)   // slow: never on the UI thread. null = this app makes no sound now
        {
            if (Fake != null) return Fake(id); if (App.Preview || string.IsNullOrEmpty(id)) return null; var l = new List<KeyValuePair<int, SetVoice>>();
            SetMixer.Song(id, (state, v) => { float p; bool m; if (v.GetVolume(out p) < 0) return; v.GetMute(out m); l.Add(new KeyValuePair<int, SetVoice>(state, new SetVoice { Key = id, Percent = p * 100, Muted = m })); }); return Best(l);
        }
        internal static SetVoice Best(List<KeyValuePair<int, SetVoice>> l)   // the one that plays (state 1) says how loud it is
        {
            if (l.Count == 0) return null; SetVoice b = l.OrderBy(x => x.Key == 1 ? 0 : 1).ThenByDescending(x => x.Value.Percent).First().Value; return new SetVoice { Key = b.Key, Percent = b.Percent, Muted = b.Muted };
        }
        public static void Set(string id, double to, int silent)   // to -1 and silent -1: leave as it is. While dragging only the newest value counts.
        {
            if (FakeSet != null) { FakeSet(id, to, silent); return; } if (App.Preview || string.IsNullOrEmpty(id)) return;
            lock (gate) { if (app != id) { app = id; percent = -1; mute = -1; } if (to >= 0) percent = to; if (silent >= 0) mute = silent; if (busy) return; busy = true; }
            Task.Run(() =>
            {
                while (true)
                {
                    string a; double p; int m; lock (gate) { a = app; p = percent; m = mute; percent = -1; mute = -1; if (p < 0 && m < 0) { busy = false; return; } }
                    try { SetMixer.Song(a, (state, v) => { Guid g = Guid.Empty; if (p >= 0) v.SetVolume((float)(p / 100), ref g); if (m >= 0) v.SetMute(m == 1, ref g); }); } catch (Exception e) { Log.Write("music volume: " + e.Message); }
                }
            });
        }
    }

    // The slim slider below a song: mute, volume, percent. It follows changes made elsewhere and is not there when the app has no sound. Looks only while it is on screen.
    class MusicBar : Border
    {
        readonly SetTap key; readonly TextBlock mark = Ui.I("\uE995", 14); readonly SetRail rail; readonly Action fit; readonly DispatcherTimer beat = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) }; string id = ""; double percent = 100; bool muted, live, busy, has; int touched = Environment.TickCount - 9999, turn;
        public MusicBar(Action refit)
        {
            fit = refit; SetPaint.Fresh(); key = new SetTap(mark, () => Mute(), 1, 32) { Width = 32, Height = 28, Margin = new Thickness(0, 0, 8, 0) }; DockPanel.SetDock(key, Edge.Left); var row = SetPage.Rail(0, 100, 1, 100, n => Math.Round(n) + "%", n => Put(n), null, out rail); row.Tag = null; row.Children.Insert(0, key); row.Background = Ui.Clear; Child = row; Visibility = Visibility.Collapsed; Margin = new Thickness(0, 8, 0, 0);
            row.MouseWheel += delegate(object s, MouseWheelEventArgs e) { e.Handled = true; double to = Ui.Clamp(Math.Round(percent) + (e.Delta > 0 ? 2 : -2), 0, 100); rail.Show(to, true); Put(to); };
            beat.Tick += delegate { if (PresentationSource.FromVisual(this) == null) End(); else Ask(); }; Loaded += delegate { Begin(); }; Unloaded += delegate { End(); };
        }
        public void For(Track t) { string to = t == null ? "" : t.AppId; bool other = to != id; id = to; ToolTip = null; Name(t); if (other) { turn++; touched = Environment.TickCount - 9999; } if (App.Preview) Show(MusicVoice.Read(id)); else if (other && live) Ask(); }
        void Name(Track t) { app = t == null || t.App == "" ? "the music app" : t.App; }
        string app = "the music app"; public bool Has { get { return has; } } public double Percent { get { return percent; } } public bool Muted { get { return muted; } } public bool Live { get { return live; } }
        internal void Begin() { if (live || App.Preview) return; live = true; Ask(); beat.Start(); }
        internal void End() { live = false; beat.Stop(); }
        void Ask()
        {
            if (busy || !live) return; busy = true; string a = id; int t = turn; Task.Run(() => { SetVoice v = null; bool ok = false; try { v = MusicVoice.Read(a); ok = true; } catch (Exception e) { Log.Write("music volume: " + e.Message); } Dispatcher.BeginInvoke(new Action(delegate { busy = false; if (!live) return; if (t != turn) { Ask(); return; } if (ok) Show(v); })); });
        }
        internal void Show(SetVoice v)
        {
            if (unchecked(Environment.TickCount - touched) < 1200) return; bool was = has; has = v != null; if (has) { bool move = was && IsVisible; if (Math.Abs(percent - v.Percent) > 0.4 || !was) { percent = v.Percent; rail.Show(Math.Round(percent), move); } muted = v.Muted; Paint(); }
            if (was == has) return; Visibility = has ? Visibility.Visible : Visibility.Collapsed; if (has && IsVisible) Ui.Fade(this, 0, 1, 0, 180); if (fit != null) fit();
        }
        void Paint() { string g = muted ? "\uE74F" : percent < 34 ? "\uE993" : percent < 67 ? "\uE994" : "\uE995"; if (mark.Text != g) mark.Text = g; rail.Opacity = muted ? 0.4 : 1; key.ToolTip = SetPaint.Tip(muted ? "Sound of " + app + " on" : "Mute only " + app); }
        internal void Put(double n) { touched = Environment.TickCount; percent = n; MusicVoice.Set(id, n, muted ? 0 : -1); muted = false; Paint(); }
        internal void Mute() { touched = Environment.TickCount; muted = !muted; MusicVoice.Set(id, -1, muted ? 1 : 0); Paint(); }
    }

    // A settings row with something of its own in it.
    class SongLine : SetLine
    {
        readonly FrameworkElement body; public SongLine(FrameworkElement e) : base(null, "", null, null) { body = e; Children.Clear(); Children.Add(e); }
        protected override Size MeasureOverride(Size a) { double w = double.IsInfinity(a.Width) ? 600 : a.Width; body.Measure(new Size(Math.Max(10, w - 32), double.PositiveInfinity)); return new Size(w, body.DesiredSize.Height + 28); }
        protected override Size ArrangeOverride(Size s) { body.Arrange(new Rect(16, 14, Math.Max(10, s.Width - 32), Math.Max(0, s.Height - 28))); return s; }
    }

    // The volumes of the other apps, folded in until you ask for them. Folded in it does nothing.
    class MixerFold : Border
    {
        static bool open; readonly MixerCard card; readonly TextBlock arrow = Ui.I("\uE70D", 10); readonly Action fit; bool on; readonly RotateTransform turn = new RotateTransform();
        public MixerFold(double most, Action refit)
        {
            fit = refit; card = new MixerCard(most, refit) { Skip = v => Media.Now != null && Media.Now.AppId.IndexOf(v.Key, StringComparison.OrdinalIgnoreCase) >= 0 }; arrow.Foreground = Ui.Dim; arrow.RenderTransform = turn; arrow.RenderTransformOrigin = new Point(0.5, 0.5); arrow.VerticalAlignment = VerticalAlignment.Center;
            var row = new DockPanel(); DockPanel.SetDock(arrow, Edge.Right); row.Children.Add(arrow); row.Children.Add(Ui.T("Volume of other apps", 13, Ui.Dim, false)); var head = new SetTap(row, () => { Open(!open); }, 1, 24) { Padding = new Thickness(16, 7, 14, 8) }; Child = Ui.Col(head, card.View); card.View.Margin = new Thickness(0, 4, 0, 10); Paint(false);
        }
        public void Begin() { on = true; if (open) card.Begin(); } public void End() { on = false; card.End(); }
        internal void Open(bool to) { open = to; Paint(true); if (on) if (open) card.Begin(); else card.End(); if (fit != null) fit(); }
        void Paint(bool move) { card.View.Visibility = open ? Visibility.Visible : Visibility.Collapsed; if (move && IsVisible) { turn.BeginAnimation(RotateTransform.AngleProperty, Ui.Ease(open ? 180 : 0, 200)); if (open) Ui.Fade(card.View, 0, 1, 0, 180); } else turn.Angle = open ? 180 : 0; }
    }

    static partial class SetPages
    {
        // Sound settings: the song with its own volume under it, as one card.
        static void Song(SetPage p)
        {
            p.Section("Your music"); var card = p.Card(); MusicBar bar = null; string seen = null;
            Action show = delegate
            {
                Track t = Media.Now; string sig = t == null ? "" : t.Key + "|" + t.Title + "|" + t.Playing + "|" + (t.Art == null); if (sig == seen) return; seen = sig; var rows = new List<UIElement>();
                if (t == null) { bar = null; rows.Add(new SetLine("\uE8D6", "No music is playing", "Start a song and the volume of only that app is here", null) { Key = "Volume of your music" }); Put(p, card, rows); return; }
                var pic = new CoverBox(52, 7); pic.Set(t.Art, false); DockPanel.SetDock(pic, Edge.Left); var play = SetTap.Glyph(t.Playing ? "\uE769" : "\uE768", t.Playing ? "Pause" : "Play", () => Media.Do("play"), 15); DockPanel.SetDock(play, Edge.Right); var words = Ui.Col(Ui.T(t.Title, 13.5, null, true), Ui.T((t.Artist == "" ? "" : t.Artist + "  \u00B7  ") + t.App, 12, Ui.Dim, false).At(0, 2, 0, 0)).At(14, 0, 10, 0); words.VerticalAlignment = VerticalAlignment.Center; var head = new DockPanel(); head.Children.Add(pic); head.Children.Add(play); head.Children.Add(words);
                if (bar == null) bar = new MusicBar(null); else if (bar.Parent != null) ((Panel)bar.Parent).Children.Remove(bar); bar.For(t); rows.Add(new SongLine(Ui.Col(head, bar)) { Key = "Volume of your music" }); Put(p, card, rows);
            }; show(); if (App.Preview) return; Media.Changed += show; p.OnLeave(delegate { Media.Changed -= show; if (bar != null) bar.End(); }); Media.Refresh();
        }
    }
}

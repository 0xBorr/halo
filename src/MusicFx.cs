using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace Halo
{
    // Opens the song, artist or album in the player. Windows tells a song's name but not its number in Spotify, so these open Spotify's own
    // search, narrowed to exactly this artist, album or title. Nothing is sent anywhere but to the user's own Spotify program.
    static class SongLink
    {
        const string DjList = "spotify:playlist:37i9dQZF1EYkqdzj48dyYq";   // the DJ's own page; Spotify does not document this address
        public static bool Spotify(Track t) { return t != null && t.AppId.IndexOf("spotify", StringComparison.OrdinalIgnoreCase) >= 0 && !Media.IsBrowser(t.AppId); }
        static string Q(string s) { return "\"" + s.Replace("\"", " ").Trim() + "\""; }
        public static string For(Track t, string what)   // null: just open the player
        {
            if (!Spotify(t)) return null; if (what == "dj") return DjList; if (what == "finddj") return "spotify:search:DJ"; string q = null;
            if (what == "song" && t.Title != "") q = "track:" + Q(t.Title) + (t.Artist == "" ? "" : " artist:" + Q(t.Artist));
            if (what == "artist" && t.Artist != "") q = "artist:" + Q(t.Artist);
            if (what == "album") { if (t.Album == "") return For(t, "song"); q = "album:" + Q(t.Album) + (t.Artist == "" ? "" : " artist:" + Q(t.Artist)); }
            return q == null ? null : "spotify:search:" + Uri.EscapeDataString(q);
        }
        public static void Go(Track t, string what)
        {
            if (App.Preview || t == null) return; string u = For(t, what); if (Flyout.Open != null) Flyout.Open.Shut(); if (u == null) Player(t); else Run(u);
        }
        public static void Player(Track t)   // its window when there is one, otherwise the program itself
        {
            if (App.Preview || t == null) return; Win w = App.Tiler.Wins.Find(x => x.Aumid != "" && string.Equals(x.Aumid, t.AppId, StringComparison.OrdinalIgnoreCase)) ?? App.Tiler.Wins.Find(x => x.Exe.Length > 2 && t.AppId.IndexOf(x.Exe, StringComparison.OrdinalIgnoreCase) >= 0);
            if (w != null) { Dock.Go(w); return; } var i = Apps.All.Find(x => string.Equals(x.Id, t.AppId, StringComparison.OrdinalIgnoreCase)) ?? Apps.All.Find(x => string.Equals(x.Name, t.App, StringComparison.OrdinalIgnoreCase));
            if (i != null) Apps.Open("shell:AppsFolder\\" + i.Id, null); else if (Spotify(t)) Run("spotify:");
        }
        // Not through Apps.Open: that would remember and log the address, and with it what you listen to.
        static void Run(string u) { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(u) { UseShellExecute = true }); } catch (Exception e) { Log.Write("song link: " + e.GetType().Name); } }
    }

    // What the user just asked for (shuffle, repeat) counts at once, until the player agrees or some seconds have gone by without it.
    class Wish
    {
        bool? shuffle; int? repeat; int until; string app = "";
        public void Shuffle(string id, bool v, int now) { Fresh(id); shuffle = v; until = now + 2500; }
        public void Repeat(string id, int v, int now) { Fresh(id); repeat = v; until = now + 2500; }
        void Fresh(string id) { if (app != id) Drop(); app = id; }
        public void Drop() { shuffle = null; repeat = null; }
        public void Fix(Track t, int now)
        {
            if (t.AppId != app || now - until > 0) { Drop(); return; }
            if (shuffle != null) if (t.Shuffle == shuffle) shuffle = null; else t.Shuffle = shuffle.Value; if (repeat != null) if (t.Repeat == repeat) repeat = null; else t.Repeat = repeat.Value;
        }
        public static int Next(int r) { return r == 0 ? 2 : r == 2 ? 1 : 0; }   // off, the list, this song
    }

    static class Fx
    {
        public static AnimationTimeline Keys(double[] v, int[] ms, params IEasingFunction[] e)
        {
            var k = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop }; for (int i = 0; i < v.Length; i++) { var at = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms[i])); IEasingFunction f = i < e.Length ? e[i] : null; k.KeyFrames.Add(i == 0 ? (DoubleKeyFrame)new DiscreteDoubleKeyFrame(v[i], at) : new EasingDoubleKeyFrame(v[i], at, f)); } return k;
        }
        public static readonly IEasingFunction In = Ice(new QuadraticEase { EasingMode = EasingMode.EaseIn }), Out = Ice(new CubicEase { EasingMode = EasingMode.EaseOut });
        static IEasingFunction Ice(EasingFunctionBase e) { e.Freeze(); return e; }
    }

    // The letters of a new title come in one after the other, each on its own spring. When they have landed the normal text takes over.
    class Letters : FrameworkElement
    {
        static readonly DependencyProperty Time = DependencyProperty.Register("Time", typeof(double), typeof(Letters), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender)); const double Each = 400;
        readonly List<FormattedText> glyph = new List<FormattedText>(); readonly List<double> x = new List<double>(); double gap, size; int way, turn; public bool Busy;
        public Letters() { IsHitTestVisible = false; }
        static bool Joined(string s) { foreach (char c in s) if (c >= 0x0590 && c <= 0x109F || c >= 0x1780 && c <= 0x18AF || c >= 0xFB1D && c <= 0xFEFC) return true; return false; }   // scripts whose letters shape each other stay whole
        public bool Play(string s, int plain, double size, Brush c, FontWeight weight, double max, int way, int wait, Action done)
        {
            Stop(); if (s == "" || Joined(s)) return false; var f = new Typeface(Ui.Font, FontStyles.Normal, weight, FontStretches.Normal); this.way = way; this.size = size;
            Func<string, Brush, FormattedText> make = (t, b) => new FormattedText(t, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, f, size, b, null, TextFormattingMode.Display);
            bool cut = make(s, c).WidthIncludingTrailingWhitespace > max; int[] at = StringInfo.ParseCombiningCharacters(s); double end = cut ? max - make("\u2026", c).WidthIncludingTrailingWhitespace : max;
            for (int i = 0; i < at.Length && i < 90; i++)
            {
                double left = i == 0 ? 0 : make(s.Substring(0, at[i]), c).WidthIncludingTrailingWhitespace; int n = (i + 1 < at.Length ? at[i + 1] : s.Length) - at[i]; var g = make(s.Substring(at[i], n), at[i] >= plain ? Ui.Dim : c); if (at[i] >= plain) g.SetFontWeight(FontWeights.Normal);
                if (left + g.WidthIncludingTrailingWhitespace > end + 0.5) { glyph.Add(make("\u2026", c)); x.Add(left); break; } glyph.Add(g); x.Add(left);
            }
            gap = Math.Min(16, 260.0 / glyph.Count); double all = wait + Each + gap * glyph.Count; int me = ++turn; Busy = true; var a = new DoubleAnimation(-wait, all - wait, Ui.Ms((int)all)); a.Completed += delegate { if (me == turn) { Stop(); done(); } }; BeginAnimation(Time, a); return true;
        }
        public void Stop() { turn++; if (!Busy) return; Busy = false; glyph.Clear(); x.Clear(); BeginAnimation(Time, null); InvalidateVisual(); }
        protected override void OnRender(DrawingContext d)
        {
            if (!Busy) return; double t = (double)GetValue(Time);
            for (int i = 0; i < glyph.Count; i++)
            {
                double p = (t - gap * (way > 0 ? i : glyph.Count - 1 - i)) / Each; if (p <= 0) continue; double k = SpringEase.At(p), o = Ui.Clamp(p * 3.2, 0, 1), far = 1 - k; if (o < 1) d.PushOpacity(o); d.PushTransform(new TranslateTransform(x[i] + 20 * way * far, size * 0.75 * far * (i % 2 == 0 ? 1 : -1))); d.DrawText(glyph[i], new Point()); d.Pop(); if (o < 1) d.Pop();
            }
        }
    }

    // The colours of a new cover pour out of it and spread through the glass, like ink in water.
    class Flow : Canvas
    {
        readonly Ellipse[] drop = new Ellipse[2]; readonly ScaleTransform[] grow = { new ScaleTransform(), new ScaleTransform() };
        public Flow(double radius)
        {
            IsHitTestVisible = false; for (int i = 0; i < 2; i++) { drop[i] = new Ellipse { Opacity = 0, RenderTransform = grow[i], RenderTransformOrigin = new Point(0.5, 0.5) }; Children.Add(drop[i]); }
            SizeChanged += delegate { var g = new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight), radius, radius); g.Freeze(); Clip = g; };
        }
        public void Play(Color a, Color b, Point from)
        {
            double w = ActualWidth * 2.3; if (w <= 0) return;
            for (int i = 0; i < 2; i++)
            {
                Color c = i == 0 ? a : b; var g = new RadialGradientBrush(); g.GradientStops.Add(new GradientStop(Tints.Alpha(c, 0), 0)); g.GradientStops.Add(new GradientStop(Tints.Alpha(c, 30), 0.35)); g.GradientStops.Add(new GradientStop(Tints.Alpha(c, 135), 0.68)); g.GradientStops.Add(new GradientStop(Tints.Alpha(c, 45), 0.86)); g.GradientStops.Add(new GradientStop(Tints.Alpha(c, 0), 1)); g.Freeze();
                drop[i].Fill = g; drop[i].Width = drop[i].Height = w; SetLeft(drop[i], from.X - w / 2); SetTop(drop[i], from.Y - w / 2); int late = 110 + i * 130, all = late + 760;
                foreach (var p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) grow[i].BeginAnimation(p, Fx.Keys(new[] { 0.06, 0.06, 1 }, new[] { 0, late, all }, null, null, Fx.Out)); drop[i].BeginAnimation(OpacityProperty, Fx.Keys(new[] { 0, 0, 0.8, 0 }, new[] { 0, late, late + 90, all }, null, null, null, null));
            }
        }
    }

    // "DJ" in Halo's ring colours: opens Spotify's own AI DJ.
    static class DjButton
    {
        public static Border Make(Func<Track> t)
        {
            var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) }; g.GradientStops.Add(new GradientStop(Colors.White, 0)); g.GradientStops.Add(new GradientStop(Tints.A, 0.45)); g.GradientStops.Add(new GradientStop(Tints.B, 1)); g.Freeze();
            var i = Ui.I("\uE7F6", 10); i.Foreground = g; var s = Ui.T("DJ", 10, null, true).At(4, 0, 0, 1); s.Foreground = g; var turn = new RotateTransform(); i.RenderTransformOrigin = new Point(0.5, 0.5); i.RenderTransform = turn;
            Border b = null; b = Ui.Button(Ui.Row(i, s), delegate { QuietDj.Press(b); }, "Start Spotify's DJ in the background (Premium only, not in every country)\nRight-click: search for it in Spotify"); b.BorderBrush = g; b.BorderThickness = new Thickness(1); b.CornerRadius = new CornerRadius(9); b.Height = 18; b.Padding = new Thickness(6, 0, 7, 0); b.Cursor = System.Windows.Input.Cursors.Hand; b.MouseRightButtonUp += delegate(object o, System.Windows.Input.MouseButtonEventArgs e) { e.Handled = true; SongLink.Go(t(), "finddj"); };
            b.MouseEnter += delegate { if (Media.Animate) turn.BeginAnimation(RotateTransform.AngleProperty, Fx.Keys(new double[] { 0, -16, 13, -7, 0 }, new[] { 0, 90, 220, 340, 460 }, null, Fx.Out, Fx.Out, Fx.Out, Fx.Out)); }; return b;
        }
    }
}

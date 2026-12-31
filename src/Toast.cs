using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Halo
{
    // The time a pop-up has left, as Halo's ring around the app's icon: it empties and the spark rides along.
    class LifeRing : FrameworkElement
    {
        double left = 1; readonly double r; Color c = Tints.A;
        public LifeRing(double size) { Width = Height = size; r = size / 2 - 2; IsHitTestVisible = false; }
        Pen back, line; Brush soft; void Inks() { back = new Pen(Tints.Flat(Tints.Alpha(c, 46)), 1.5); back.Freeze(); line = new Pen(Tints.Flat(c), 1.8) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; line.Freeze(); soft = Tints.Flat(Tints.Alpha(c, 80)); }
        public Color Hue { set { c = value; back = null; InvalidateVisual(); } }
        public double Left { get { return left; } set { if (Math.Abs(left - value) < 0.004) return; left = value; InvalidateVisual(); } }
        protected override void OnRender(DrawingContext d)
        {
            var m = new Point(Width / 2, Height / 2); if (back == null) Inks(); d.DrawEllipse(null, back, m, r, r); if (left <= 0.004) return; double a = Math.Min(0.999, left) * 2 * Math.PI; var to = new Point(m.X + r * Math.Sin(a), m.Y - r * Math.Cos(a));
            var g = new StreamGeometry(); using (var x = g.Open()) { x.BeginFigure(new Point(m.X, m.Y - r), false, false); x.ArcTo(to, new Size(r, r), 0, left > 0.5, SweepDirection.Clockwise, true, false); } g.Freeze();
            d.DrawGeometry(null, line, g); d.DrawEllipse(soft, null, to, 3.6, 3.6); d.DrawEllipse(Brushes.White, null, to, 1.9, 1.9);
        }
    }

    // Halo's own pop-up for a new notification. It never takes the focus. At most three at a time, the newest on top.
    public class Toast : GlassWindow
    {
        const double W = 372; const int Stay = 6500; static readonly List<Toast> up = new List<Toast>(); static readonly Action<double> beat = Beat; static double since; static double gap = 1 / 60.0;
        readonly Note n; internal readonly Grid Body = new Grid(); readonly LifeRing ring = new LifeRing(44); readonly Dust dust = new Dust(); readonly Border card; readonly Glide x = new Glide(), y = new Glide(); readonly double tall; double lived; bool moving, leaving, held, drag, ready = true; POINT grab; long last; Action late; double worst;

        // Not while a game or a film is in front, not in quiet mode, and nothing that is already old.
        internal static List<Note> Choose(List<Note> fresh, bool on, bool quiet, bool full, DateTime now) { return !on || quiet || full ? new List<Note>() : fresh.Where(a => (now - a.At).TotalSeconds < 90).OrderByDescending(a => a.At).Take(3).Reverse().ToList(); }
        // A game that owns the screen by itself cannot show anything on top, and a presentation is nobody else's business.
        static bool Shy(Mon m) { return SongPopup.Owned() || !Config.Now.KeySet.GameToasts && (App.Tiler.Playing() || App.Tiler.FullscreenOn(m)); }
        internal static void Offer(List<Note> fresh)
        {
            try
            {
                if (App.Preview || App.Leaving || App.Tiler.Mons.Count == 0 || Flyout.Open is NotifyFlyout) return; Mon m = App.Tiler.Mons.Find(a => a.Primary) ?? App.Tiler.Mons[0];
                KeepTyping.Guard(); foreach (Note a in Choose(fresh, Config.Now.HaloToasts, Config.Now.Quiet, Shy(m), DateTime.Now)) { while (up.Count(t => !t.leaving) >= 3) up.First(t => !t.leaving).Leave(false); var one = new Toast(m, a); up.Add(one); one.Enter(); } Stack();
            }
            catch (Exception e) { Log.Write("pop-up: " + e.GetType().Name); }
        }
        // A message from Halo itself. False: not now (a game, a film, the bell is open).
        internal static bool Own(Note a)
        {
            if (App.Preview || App.Leaving || App.Tiler.Mons.Count == 0 || Flyout.Open is NotifyFlyout) return false; Mon m = App.Tiler.Mons.Find(b => b.Primary) ?? App.Tiler.Mons[0]; if (Shy(m)) return false;
            while (up.Count(t => !t.leaving) >= 3) up.First(t => !t.leaving).Leave(false); var one = new Toast(m, a); up.Add(one); one.Enter(); Stack(); return true;
        }
        public static void Clear() { foreach (Toast t in up.ToList()) t.Leave(false); }
        internal static void Again() { if (up.Count > 0) Stack(); }
        static void Stack()   // the newest in the bottom right corner, the others move up
        {
            double at = 0; for (int i = up.Count - 1; i >= 0; i--) { Toast t = up[i]; if (t.leaving) continue; t.y.Goal = t.Floor - at - t.Px(t.tall); at += t.Px(t.tall + 10); t.Go(); }
            if (up.Count == 0) { SkinBeat.Remove(beat); return; } SkinBeat.Add(beat);
        }
        static void Beat(double dt) { since += dt; if (since < (Easy.On || App.Tiler.Playing() ? 0.1 : 0.024)) return; double ms = since * 1000; since = 0; bool hold = up.Exists(t => t.held); foreach (Toast t in up.ToList()) { if (t.leaving || hold) continue; t.lived += ms; if (!t.moving) t.ring.Left = 1 - t.lived / Stay; if (t.lived >= Stay) t.Leave(false); } }

        internal Toast(Mon m, Note a) : base(m)
        {
            n = a; Shade = 0xCC1C1614; Title = "Halo notification"; var icon = new Image { Width = 24, Height = 24, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.HighQuality); var glow = new Border { CornerRadius = new CornerRadius(8), IsHitTestVisible = false };
            Action<ImageSource> dress = s => { icon.Source = s; Color h = Notify.Hue(n, s); ring.Hue = h; var g = new RadialGradientBrush { Center = new Point(0.1, 0.45), GradientOrigin = new Point(0.1, 0.45), RadiusX = 0.8, RadiusY = 1.6 }; g.GradientStops.Add(new GradientStop(Tints.Alpha(h, 74), 0)); g.GradientStops.Add(new GradientStop(Tints.Alpha(h, 18), 0.5)); g.GradientStops.Add(new GradientStop(Tints.Alpha(h, 0), 1)); g.Freeze(); glow.Background = g; }; dress(Notify.Icon(n, s => { if (moving || !ready) late = delegate { dress(s); }; else dress(s); }));
            var face = new Grid { Width = 44, Height = 44, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 1, 13, 0) }; face.Children.Add(ring); face.Children.Add(icon); DockPanel.SetDock(face, System.Windows.Controls.Dock.Left);
            var app = Ui.T(n.App, 11.5, Ui.Dim, false); app.MaxWidth = 200; var time = Ui.T(NotifyList.Ago(n.At), 11.5, Ui.Dim, false); time.HorizontalAlignment = HorizontalAlignment.Right; var x0 = Ui.Button(Ui.I("\uE711", 9), delegate { Leave(true); }, "Dismiss"); x0.Width = x0.Height = 22; x0.Padding = new Thickness(0); x0.CornerRadius = new CornerRadius(11); x0.HorizontalAlignment = HorizontalAlignment.Right; x0.Margin = new Thickness(0, -4, -6, -4); x0.Opacity = 0; x0.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
            var head = new Grid(); app.HorizontalAlignment = HorizontalAlignment.Left; head.Children.Add(app); head.Children.Add(time); head.Children.Add(x0); var title = Ui.T(n.Title != "" ? n.Title : n.App, 14, null, true); if (n.Text == "") { title.TextWrapping = TextWrapping.Wrap; title.MaxHeight = 38; } var col = Ui.Col(head, title.At(0, 2, 0, 0));
            if (n.Text != "") { var t = Ui.T(n.Text, 12.5, Ui.B(200, 255, 255, 255), false); t.TextWrapping = TextWrapping.Wrap; t.LineHeight = 17; t.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; t.MaxHeight = n.App == "Halo" ? 119 : 51; col.Children.Add(t.At(0, 2, 0, 0)); } col.VerticalAlignment = VerticalAlignment.Center;
            var row = new DockPanel { Margin = new Thickness(13, 12, 14, 12) }; row.Children.Add(face); row.Children.Add(col); var skin = new Grid(); skin.Children.Add(glow); skin.Children.Add(new Border { BorderBrush = Ui.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8) }); skin.Children.Add(row);
            card = new Border { Child = skin, Background = Ui.Clear, Width = W, HorizontalAlignment = HorizontalAlignment.Left }; System.Windows.Documents.TextElement.SetFontFamily(card, Ui.Font); System.Windows.Documents.TextElement.SetForeground(card, Ui.White); card.Measure(new Size(W, 400)); tall = Math.Ceiling(card.DesiredSize.Height); card.Height = tall; Body.Width = W; Body.Height = tall; Body.Children.Add(card); Body.Children.Add(dust); Content = Body;
            MouseEnter += delegate { held = true; Clocks.To(x0, 1, 130); Clocks.To(time, 0, 130); }; MouseLeave += delegate { if (!drag) held = false; Clocks.To(x0, 0, 160); Clocks.To(time, 1, 160); }; Cursor = Cursors.Hand; x0.Cursor = Cursors.Arrow;
            bool down = false; MouseLeftButtonDown += delegate { down = true; N.GetCursorPos(out grab); CaptureMouse(); };
            MouseMove += delegate { if (!down || leaving) return; POINT p; N.GetCursorPos(out p); if (!drag && Math.Abs(p.X - grab.X) < Px(6)) return; drag = true; int d = p.X - grab.X; x.X = x.Goal + (d > 0 ? d : d * 0.15); x.V = 0; Put(); };
            MouseLeftButtonUp += delegate { if (!down) return; bool was = drag; down = drag = false; ReleaseMouseCapture(); if (leaving) return; if (was) { if (x.X - x.Goal > Px(90)) Leave(true); else { held = IsMouseOver; Go(); } return; } if (n.Go != null) n.Go(); else if (Notify.CanOpen(n)) Notify.Go(n); Leave(false); };
            LostMouseCapture += delegate { if (!down) return; down = drag = false; held = IsMouseOver; Go(); };
        }
        double Floor { get { return M.Full.B - Px(14) - (Bar.Low && Parts.On("bar") ? Px(Config.Now.BarHeight + (Config.Now.Gap == 0 ? 0 : 6)) : 0) - SongPopup.Takes(M) - (Config.Now.Shell.DockForm == "float" && !Config.Now.DockAutoHide && Config.Now.Places.Dock > 0 && Parts.On("dock") ? Px(Dock.Covers(M)) : 0); } }   // the lower edge of the lowest one
        protected override bool AtOnce { get { return true; } }
        void Enter()
        {
            x.Goal = M.Full.R - Px(W) - Px(10); y.Goal = y.X = Floor - Px(tall); bool still = !Media.Animate; x.X = still ? x.Goal : x.Goal + Px(70); Alpha = (byte)(still ? 255 : Faint); Put(); Show(); Put(); if (still) return;
            // First let it be drawn, out of sight. Moving and drawing for the first time together is what made it freeze for a moment.
            ready = false; int frames = 0; EventHandler first = null, beat2 = null; beat2 = delegate { if (++frames < 2) return; Pulse.Tick -= beat2; if (leaving) return; ready = true; Fade(Faint / 255.0, 1, 150, null); Go(); }; first = delegate { CompositionTarget.Rendering -= first; Pulse.Tick += beat2; }; CompositionTarget.Rendering += first;
        }
        // Dismissed: it falls to dust and is gone for good. Otherwise it only leaves; the bell keeps it.
        void Leave(bool dead)
        {
            if (leaving) return; leaving = true; IsHitTestVisible = false; if (dead) Notify.Dismiss(new[] { n }); if (!Media.Animate) { Close(); return; }
            if (dead) { dust.Burst(card, new Point(), 0); Fade(1, 0, 760, Close); } else { x.Goal += Px(40); Go(); Fade(Alpha / 255.0, 0, 200, Close); } Stack();
        }
        protected override void OnClosed(EventArgs e) { leaving = true; Halt(); dust.Stop(); up.Remove(this); base.OnClosed(e); Stack(); }
        void Put() { int l = (int)Math.Round(x.X), t = (int)Math.Round(y.X); Place(new RECT(l, t, l + Px(W), t + Px(tall))); }
        void Go() { if (moving || !ready && !leaving || H == IntPtr.Zero) return; if (!Media.Animate) { x.Snap(); y.Snap(); Put(); return; } moving = true; worst = 0; Skins.Hold(H, true); last = Stopwatch.GetTimestamp(); Pulse.Tick += Frame; }
        void Halt() { if (!moving) return; moving = false; Pulse.Tick -= Frame; Skins.Hold(H, false); if (worst > 0.045) Log.Write("pop-up: longest wait while moving " + (worst * 1000).ToString("0") + " ms"); if (late != null && !leaving) { Action a = late; late = null; a(); } }
        void Frame(object s, EventArgs e) { long k = Stopwatch.GetTimestamp(); double t = Math.Min(0.05, (k - last) / (double)Stopwatch.Frequency); if (t < 0.002) return; last = k; worst = Math.Max(worst, t); t = Even(t); double p = Glide.Pace; if (!drag) x.Step(t, 330 * p, 0.72); y.Step(t, 380 * p, 0.78); if (!drag && x.Rest(0.4) && y.Rest(0.4)) { x.Snap(); y.Snap(); Halt(); } Slide((int)Math.Round(x.X), (int)Math.Round(y.X)); }
        // The beat comes a little early or late, but the pictures on the screen are always just as far apart. So count in whole pictures.
        internal static double Even(double t) { if (t < 0.0205) gap += (t - gap) * 0.08; double n = Math.Max(1, Math.Round(t / gap)); return Math.Abs(t - n * gap) < gap * 0.45 ? n * gap : t; }
        // Once, far away and unseen, soon after the start: the first real one then has nothing left to prepare.
        public static void Warm()
        {
            if (App.Preview) return; try { var w = new Toast(App.Tiler.Mons[0], new Note { App = "Halo", Title = "Ready", Text = "Ready", At = DateTime.Now }); w.Alpha = 0; w.IsHitTestVisible = false; var far = new RECT(-30000, -30000, -30000 + w.Px(W), -30000 + w.Px(w.tall)); w.Place(far); w.Show(); w.Place(far); var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) }; t.Tick += delegate { t.Stop(); w.Close(); }; t.Start(); } catch (Exception e) { Log.Write("pop-up, ready: " + e.Message); }
        }

        internal static Toast Pose(Mon m, Note a, double left) { var t = new Toast(m, a); t.ring.Left = left; t.Content = null; return t; }
        internal void Crumble(int ms) { dust.Burst(card, new Point(), 0); for (int i = 0; i < ms; i += 16) dust.Step(0.016); }
        internal static void Pictures(Bar b)
        {
            var c = Ui.Col(); int i = 0; foreach (Note a in NotifyPreview.Many().Where(k => k.Id == 1 || k.Id == 5 || k.Id == 7 || k.Id == 8)) { var t = Pose(b.M, a, new[] { 0.92, 0.6, 0.34, 0.08 }[i++]); c.Children.Add(new Border { Child = t.Body, Background = Ui.B(204, 20, 22, 28), CornerRadius = new CornerRadius(8), Margin = new Thickness(12, 10, 12, 0), Width = W }); } App.Shoot(c, 396, 450, "toasts");
        }
    }
}

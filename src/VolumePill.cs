using System; using System.Collections.Generic; using System.Windows; using System.Windows.Controls; using System.Windows.Media; using System.Windows.Threading;
namespace Halo
{
    // The volume bar. Halo takes the volume keys itself, so Windows never sees them and does not draw its own; when Halo is off, Windows' one is simply back.
    public static class VolumeView
    {
        internal const double W = 296, H = 52;
        // One drawing: the light runs along the line like it does under the lyrics. A spring moves it, so a new key press in the middle of a move never jolts.
        internal class Face : FrameworkElement
        {
            Spring at, dim, pop; double goal, off; string say = "", glyph = "\uE995"; bool run; TimeSpan last; FormattedText text, icon; Color a, b; Brush line, glow;
            public Face() { Width = W; Height = H; Paint(); }
            void Paint() { a = Tints.A; b = Tints.B; var g = new LinearGradientBrush(a, b, 0) { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(52, 0), EndPoint = new Point(W - 70, 0) }; g.Freeze(); line = g; var r = new RadialGradientBrush(Color.FromArgb(150, 255, 255, 255), Color.FromArgb(0, b.R, b.G, b.B)); r.Freeze(); glow = r; }
            FormattedText Ft(string s, FontFamily f, double size, bool bold) { return new FormattedText(s, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(f, FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal), size, Brushes.White); }
            internal static string Sign(double p, bool muted) { return muted ? "\uE74F" : p < 1 ? "\uE992" : p < 34 ? "\uE993" : p < 67 ? "\uE994" : "\uE995"; }
            public double Shown { get { return at.X; } }
            public void Show(double percent, bool muted, bool fresh)
            {
                goal = Ui.Clamp(percent / 100, 0, 1); off = muted ? 1 : 0; string s = muted ? "Off" : Math.Round(percent) + "%", i = Sign(percent, muted); if (s != say || text == null) { say = s; text = Ft(s, Ui.Font, 13.5, true); } if (i != glyph || icon == null) { if (icon != null && !fresh) pop.V += 5; glyph = i; icon = Ft(i, Ui.Icons, 17, false); }
                if (fresh) Paint(); if (fresh || Config.Now.AnimationMs == 0 || App.Preview) { at = new Spring(goal); dim = new Spring(off); pop = new Spring(0); InvalidateVisual(); return; }
                if (!run) { run = true; last = TimeSpan.MinValue; Pulse.Tick += Frame; }
            }
            public void Stop() { if (!run) return; run = false; Pulse.Tick -= Frame; at = new Spring(goal); dim = new Spring(off); pop = new Spring(0); }
            void Frame(object s, EventArgs e)
            {
                TimeSpan t = TimeSpan.FromSeconds(Pulse.Seconds); if (t == last) return; double dt = last == TimeSpan.MinValue ? 0.008 : Ui.Clamp((t - last).TotalSeconds, 0.0005, 0.05); last = t; if (!Step(dt)) Stop(); InvalidateVisual();
            }
            internal static Action Seen;   // tests only
            internal bool Step(double dt) { bool on = at.Go(goal, 34, 1, dt, 0.0008); on |= dim.Go(off, 26, 1, dt, 0.005); on |= pop.Go(0, 26, 0.5, dt, 0.004); return on; }
            protected override void OnRender(DrawingContext d)
            {
                double x = 52, w = W - 70 - x, y = H / 2, f = Ui.Clamp(at.X, 0, 1) * w, k = 1 - 0.62 * Ui.Clamp(dim.X, 0, 1), z = 1 + Ui.Clamp(pop.X, -0.3, 0.5); if (icon != null) { d.PushTransform(new ScaleTransform(z, z, 27, y)); d.DrawText(icon, new Point(27 - icon.Width / 2, y - icon.Height / 2)); d.Pop(); }
                d.DrawRoundedRectangle(Ui.B(46, 255, 255, 255), null, new Rect(x, y - 2.5, w, 5), 2.5, 2.5); d.PushOpacity(k); if (f > 0.5) d.DrawRoundedRectangle(line, null, new Rect(x, y - 2.5, Math.Max(5, f), 5), 2.5, 2.5); d.DrawEllipse(glow, null, new Point(x + f, y), 13, 13); d.DrawEllipse(Brushes.White, null, new Point(x + f, y), 5.5, 5.5); d.Pop();
                if (text != null) d.DrawText(text, new Point(W - 18 - text.Width, y - text.Height / 2)); if (Seen != null) Seen();
            }
        }
        class Pill : GlassWindow
        {
            public readonly Face See = new Face(); public Pill(Mon m) : base(m) { Shade = 0xCC1C1614; ClickThrough = true; Content = See; Width = VolumeView.W; Height = VolumeView.H; }
            // A game puts itself in front again and again. As long as the bar is there, it goes back on top of it; it never takes the keyboard.
            public void Top() { if (H != IntPtr.Zero) N.SetWindowPos(H, new IntPtr(-1), 0, 0, 0, 0, N.NOSIZE | N.NOMOVE | N.NOACTIVATE); }
            // Looks at what lies over it, and moves only when something visible does.
            public void Stay() { if (H == IntPtr.Zero) return; RECT a = N.Rect(H); IntPtr h = H; for (int i = 0; i < 3000; i++) { h = N.GetWindow(h, 3); if (h == IntPtr.Zero) return; if (!N.IsWindowVisible(h)) continue; RECT b = N.Rect(h); if (b.L < a.R && b.R > a.L && b.T < a.B && b.B > a.T) { Top(); return; } } }
        }
        static Pill w; static DispatcherTimer hide, top; static bool on; static int born = Environment.TickCount;

        // The screen you look at: the one of the game or the app in front, else the one with the pointer.
        static Mon Where()
        {
            IntPtr f = N.GetForegroundWindow(); string c = N.Class(f); if (f != IntPtr.Zero && c != "Progman" && c != "WorkerW") { IntPtr h = N.MonitorFromWindow(f, 2); Mon m = App.Tiler.Mons.Find(q => q.Handle == h); if (m != null) return m; } return App.Tiler.MouseMon() ?? App.Tiler.Mons[0];
        }
        static void Make(Mon m)
        {
            if (w != null && w.M.Scale == m.Scale) w.M = m; if (w != null && w.M.Scale != m.Scale) { w.See.Stop(); w.Close(); w = null; on = false; } if (w != null) return; w = new Pill(m);
            if (hide == null) { hide = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1300) }; hide.Tick += delegate { hide.Stop(); on = false; Pill was = w; if (was == null) { top.Stop(); return; } was.Fade(was.Alpha / 255.0, 0, 180, delegate { if (!on && w == was) { top.Stop(); was.See.Stop(); was.Hide(); } }); }; top = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(15) }; top.Tick += delegate { if (w != null && w.IsVisible) w.Stay(); }; }
        }
        // Made ahead, so that the first key press shows it at once.
        public static void Warm() { if (App.Preview || !Parts.On("volume")) return; try { Make(App.Tiler.Mons[0]); Pill p = w; p.See.Show(50, false, true); p.Alpha = 0; p.Place(new RECT(-20000, -20000, -20000 + p.Px(W), -20000 + p.Px(H))); p.Show(); var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) }; t.Tick += delegate { t.Stop(); if (!on && w == p) p.Hide(); }; t.Start(); } catch (Exception e) { Log.Write("volume, ready: " + e.Message); } Audio.Outside -= Other; Audio.Outside += Other; }
        // Something else changed it: a game, a knob, a headset. Not while the sound panel is open; there you see it already.
        static void Other() { if (!Parts.On("volume") || unchecked(Environment.TickCount - born) < 15000 || App.Leaving || Flyout.Open != null && Flyout.Open.Kind == "audio") return; Show(); }
        internal static double Next(double now, int d) { return Ui.Clamp(Math.Round(now / 2) * 2 + 2 * d, 0, 100); }
        public static void Key(int d)
        {
            try { AudioLevel l = Audio.Level(false); if (!l.Has) return; if (d == 0) Audio.SetMute(false, !l.Muted); else Audio.SetVolume(false, Next(l.Percent, d)); } catch (Exception e) { Log.Write("volume: " + e.Message); } Show();
        }
        static void Show() { Put(Audio.Level(false)); }
        internal static IntPtr Handle { get { return w == null ? IntPtr.Zero : w.H; } }
        internal static bool Up { get { return on; } }
        internal static void Put(AudioLevel l)
        {
            try
            {
                if (!l.Has || App.Preview) return; Mon m = Where(); Make(m); bool fresh = !on; w.See.Show(l.Percent, l.Muted, fresh && !w.IsVisible); int ww = w.Px(W), hh = w.Px(H), x = (m.Full.L + m.Full.R - ww) / 2, y = m.Full.B - w.Px(154); var r = new RECT(x, y, x + ww, y + hh);
                if (fresh) { on = true; byte a = w.IsVisible ? w.Alpha : (byte)0; w.Alpha = a; w.Place(r); if (!w.IsVisible) w.Show(); w.Place(r); w.Top(); w.Fade(a / 255.0, 1, 90, null); top.Start(); } else w.Top();
                hide.Stop(); hide.Start();
            }
            catch (Exception e) { Log.Write("volume: " + e.Message); }
        }

        public static void Checks(Dictionary<string, Action> all)
        {
            all["volume-check"] = delegate
            {
                var o = new System.Text.StringBuilder(); int bad = 0; Action<string, bool> ok = (n, r) => { if (!r) bad++; o.AppendLine((r ? "ok    " : "FAIL  ") + n); }; ok("steps of two", Next(50, 1) == 52 && Next(51, 1) == 54 && Next(51, -1) == 50 && Next(100, 1) == 100 && Next(1, -1) == 0); ok("signs", Face.Sign(80, true) == "\uE74F" && Face.Sign(0, false) == "\uE992" && Face.Sign(100, false) == "\uE995");
                var f = new Face(); f.Show(20, false, true); ok("there at once", Math.Abs(f.Shown - 0.2) < 1e-9); foreach (string mode in new[] { "halo", "none", "windows" }) ok("in games, keys at " + mode, Keys.Hears(false, mode, 0xAF) == Parts.On("volume") || mode != "windows"); ok("other keys keep to your choice", !Keys.Hears(false, "windows", 0x41) && Keys.Hears(true, "windows", 0x41));
                var g = new StackPanel { Background = Ui.B(255, 40, 46, 66) }; foreach (var v in new[] { new { P = 0.0, M = false }, new { P = 24.0, M = false }, new { P = 68.0, M = false }, new { P = 100.0, M = false }, new { P = 46.0, M = true } }) { var q = new Face(); q.Show(v.P, v.M, true); g.Children.Add(new Border { Child = q, Background = Ui.B(204, 20, 22, 28), CornerRadius = new CornerRadius(8), Width = W, Margin = new Thickness(10) }); } App.Shoot(g, W + 20, 5 * (H + 20), "volume");
                o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); System.IO.File.WriteAllText(System.IO.Path.Combine(App.outDir, "volume-check.txt"), o.ToString());
            };
        }
    }
}

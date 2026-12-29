using System; using System.Collections.Generic; using System.Windows; using System.Windows.Controls; using System.Windows.Media; using System.Windows.Threading;
namespace Halo
{
    // The volume bar. Halo takes the volume keys itself, so Windows never sees them and does not draw its own; when Halo is off, Windows' one is simply back.
    public static class VolumeView
    {
        internal const double W = VolumeArt.W, H = VolumeArt.H;   // with room around it for its own soft shadow
        // Springs move it, so a new key press in the middle of a move never jolts. It pops up out of the dock and sinks back.
        internal class Face : FrameworkElement
        {
            Spring at, dim, pop, come; double goal, off, want; string say = "", glyph = ""; bool run; TimeSpan last; FormattedText text, icon; uint a, b, ground; Skin look; double born; Action gone;
            public Face() { Width = W; Height = H; Paint(); }
            static uint Rgb(Color c) { return (uint)(c.R << 16 | c.G << 8 | c.B); }
            void Paint() { a = Rgb(Tints.A); b = Rgb(Tints.B); Color t; if (!Themes.Read(Config.Now.Theme.Tint, out t)) t = Color.FromRgb(20, 22, 28); ground = Rgb(Themes.FitTint(t)); look = Skins.Now; if (look != null) { Color k = Ui.Accent; a = Rgb(k); b = Rgb(Themes.Over(k, 0.45, Colors.White)); } born = Pulse.Seconds; }
            FormattedText Ft(string s, FontFamily f, double size, bool bold) { return new FormattedText(s, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(f, FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal), size, Brushes.White); }
            internal static string Sign(double p, bool muted) { return muted ? "\uE74F" : p < 1 ? "\uE992" : p < 34 ? "\uE993" : p < 67 ? "\uE994" : "\uE995"; }
            public double Shown { get { return at.X; } }
            public void Show(double percent, bool muted, bool fresh)
            {
                goal = Ui.Clamp(percent / 100, 0, 1); off = muted ? 1 : 0; want = 1; gone = null; string s = muted ? "Off" : Math.Round(percent) + "%", i = Sign(percent, muted); if (s != say || text == null) { say = s; text = Ft(s, Ui.Font, 14, true); } if (i != glyph || icon == null) { if (icon != null && !fresh) pop.V += 5; glyph = i; icon = Ft(i, Ui.Icons, 14, false); }
                if (fresh) { Paint(); at = new Spring(goal); dim = new Spring(off); pop = new Spring(0); come = new Spring(0.35); } if (Config.Now.AnimationMs == 0 || App.Preview) { at = new Spring(goal); dim = new Spring(off); pop = new Spring(0); come = new Spring(1); InvalidateVisual(); return; } InvalidateVisual(); Start();
            }
            public void Leave(Action then) { want = 0; gone = then; if (Config.Now.AnimationMs == 0) { come = new Spring(0); InvalidateVisual(); gone = null; then(); } else Start(); }
            void Start() { if (run) return; run = true; last = TimeSpan.MinValue; Pulse.Tick += Frame; }
            public void Stop() { if (!run) return; run = false; Pulse.Tick -= Frame; at = new Spring(goal); dim = new Spring(off); pop = new Spring(0); come = new Spring(want); }
            void Frame(object s, EventArgs e)
            {
                TimeSpan t = TimeSpan.FromSeconds(Pulse.Seconds); if (t == last) return; double dt = last == TimeSpan.MinValue ? 0.008 : Ui.Clamp((t - last).TotalSeconds, 0.0005, 0.05); last = t; bool more = Step(dt); if (!more) { Action g = gone; bool alive = want > 0 && IsVisible && look != null && look.Moves && !App.Tiler.Playing(); if (!alive) { Stop(); gone = null; } InvalidateVisual(); if (want == 0 && g != null) g(); return; } InvalidateVisual();
            }
            internal static Action Seen;   // tests only
            internal bool Step(double dt) { bool on = at.Go(goal, 34, 1, dt, 0.0008); on |= dim.Go(off, 26, 1, dt, 0.005); on |= pop.Go(0, 26, 0.5, dt, 0.004); on |= come.Go(want, want > 0 ? 34 : 26, want > 0 ? 0.62 : 1, dt, 0.004); return on; }
            protected override void OnRender(DrawingContext d)
            {
                double c = Ui.Clamp(come.X, 0, 1.2), z = 0.80 + 0.20 * c, k = 1 + Ui.Clamp(pop.X, -0.3, 0.5); if (c < 0.004) return; d.PushOpacity(Math.Min(1, c * 1.25)); d.PushTransform(new TranslateTransform(0, (1 - c) * 12)); d.PushTransform(new ScaleTransform(z, z, W / 2, H / 2)); var ink = new SkinInk(d); VolumeArt.Ground(ink, ground);
                if (look != null) { double x = VolumeArt.X, y = VolumeArt.Y, w = VolumeArt.Pw, h = VolumeArt.Ph; d.PushTransform(new TranslateTransform(x, y)); d.PushClip(new RectangleGeometry(new Rect(0, 0, w, h), h / 2, h / 2)); look.Paint(new SkinPen { I = ink, W = w, H = h, R = h / 2, T = Pulse.Seconds % 100000, Seed = 5 }); d.Pop(); d.Pop(); } else VolumeArt.Rim(ink, a, b);
                VolumeArt.Level(ink, Ui.Clamp(at.X, 0, 1), dim.X, a, b); if (icon != null) { d.PushTransform(new ScaleTransform(k, k, VolumeArt.Cx, VolumeArt.Cy)); d.DrawText(icon, new Point(VolumeArt.Cx - icon.Width / 2, VolumeArt.Cy - icon.Height / 2)); d.Pop(); }
                if (text != null) d.DrawText(text, new Point(W - VolumeArt.X - 19 - text.Width, VolumeArt.Cy - text.Height / 2)); d.Pop(); d.Pop(); d.Pop(); if (Seen != null) Seen();
            }
        }
        class Pill : GlassWindow
        {
            protected override bool PerPixel { get { return true; } } public readonly Face See = new Face(); public Pill(Mon m) : base(m) { Blur = false; Radius = 0; ClickThrough = true; Content = See; Width = VolumeView.W; Height = VolumeView.H; }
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
            if (hide == null) { hide = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1300) }; hide.Tick += delegate { hide.Stop(); on = false; Pill was = w; if (was == null) { top.Stop(); return; } was.See.Leave(delegate { if (!on && w == was) { top.Stop(); was.See.Stop(); was.Hide(); } }); }; top = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(15) }; top.Tick += delegate { if (w != null && w.IsVisible) w.Stay(); }; }
        }
        // Made ahead, so that the first key press shows it at once.
        public static void Warm() { if (App.Preview || !Parts.On("volume")) return; try { Make(App.Tiler.Mons[0]); Pill p = w; p.See.Show(50, false, true); p.Place(new RECT(-20000, -20000, -20000 + p.Px(W), -20000 + p.Px(H))); p.Show(); var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) }; t.Tick += delegate { t.Stop(); if (!on && w == p) { p.See.Stop(); p.Hide(); } }; t.Start(); } catch (Exception e) { Log.Write("volume, ready: " + e.Message); } Audio.Outside -= Other; Audio.Outside += Other; }
        // Something else changed it: a game, a knob, a headset. Not while the sound panel is open; there you see it already.
        static void Other() { if (!Parts.On("volume") || unchecked(Environment.TickCount - born) < 15000 || App.Leaving || Flyout.Open != null && Flyout.Open.Kind == "audio") return; Show(); }
        internal static double Next(double now, int d) { return Ui.Clamp(Math.Round(now / 2) * 2 + 2 * d, 0, 100); }
        public static void Key(int d)
        {
            try { AudioLevel l = Audio.Level(false); if (!l.Has) return; if (d == 0) Audio.SetMute(false, !l.Muted); else Audio.SetVolume(false, Next(l.Percent, d)); } catch (Exception e) { Log.Write("volume: " + e.Message); } Show();
        }
        // A game in exclusive full screen owns the whole screen: nothing can be drawn over it. Said once for each game, after you left it.
        [System.Runtime.InteropServices.DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int s); static readonly HashSet<string> told = new HashSet<string>();
        static void Tell()
        {
            string at, id; int s; IntPtr f = N.GetForegroundWindow(); N.Process(N.Pid(f), out at, out id); string exe = System.IO.Path.GetFileNameWithoutExtension(at ?? ""); bool alone = SHQueryUserNotificationState(out s) == 0 && s == 3; if (exe == "" || !told.Add(exe)) return; Log.Write("volume: over " + exe + (alone ? ", which has the screen for itself" : "")); if (!alone) return;
            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) }; t.Tick += delegate { if (App.Tiler.Playing()) return; t.Stop(); Toast.Own(new Note { App = "Halo", Title = "No volume bar over " + exe, Text = "It runs in exclusive full screen. Choose borderless in the video settings of the game, and the bar shows.", At = DateTime.Now }); }; t.Start();
        }
        static void Show() { Put(Audio.Level(false)); }
        internal static IntPtr Handle { get { return w == null ? IntPtr.Zero : w.H; } }
        internal static bool Up { get { return on; } }
        internal static void Put(AudioLevel l)
        {
            try
            {
                if (!l.Has || App.Preview) return; bool game = App.Tiler.Playing(); if (game && !Config.Now.KeySet.VolumeGames) return; if (game && !on) Tell(); Mon m = Where(); Make(m); bool fresh = !on; w.See.Show(l.Percent, l.Muted, fresh && !w.IsVisible); int ww = w.Px(W), hh = w.Px(H), x = (m.Full.L + m.Full.R - ww) / 2, y = m.Full.B - w.Px(168); var r = new RECT(x, y, x + ww, y + hh);
                if (fresh) { on = true; w.Place(r); if (!w.IsVisible) w.Show(); w.Place(r); w.Top(); top.Start(); } else w.Top();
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
                var g = new StackPanel { Background = Ui.B(255, 40, 46, 66) }; foreach (var v in new[] { new { P = 0.0, M = false }, new { P = 24.0, M = false }, new { P = 68.0, M = false }, new { P = 100.0, M = false }, new { P = 46.0, M = true } }) { var q = new Face(); q.Show(v.P, v.M, true); g.Children.Add(new Border { Child = q, Width = W, Margin = new Thickness(10) }); } App.Shoot(g, W + 20, 5 * (H + 20), "volume");
                o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); System.IO.File.WriteAllText(System.IO.Path.Combine(App.outDir, "volume-check.txt"), o.ToString());
            };
        }
    }
}

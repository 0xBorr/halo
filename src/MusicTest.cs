using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Halo
{
    // Checks and pictures with made-up songs and notifications. Never touches a player and never shows anything on screen.
    static class MusicTest
    {
        static readonly List<string> log = new List<string>(); static int bad;
        static void Ok(string what, bool yes) { if (!yes) bad++; log.Add((yes ? "ok    " : "WRONG ") + what); }
        static void Save(string name) { log.Insert(0, bad == 0 ? "ALL GOOD (" + log.Count + ")" : bad + " WRONG"); File.WriteAllLines(System.IO.Path.Combine(App.outDir, name + ".txt"), log); log.Clear(); bad = 0; }
        internal static void Pump(int ms) { var k = Stopwatch.StartNew(); while (k.ElapsedMilliseconds < ms) { Application.Current.Dispatcher.Invoke(new Action(delegate { }), DispatcherPriority.ApplicationIdle); Thread.Sleep(2); } }
        static double Music(double t) { double b = t * 2 % 1, o = t * 4 % 1; return 0.09 + 0.33 * Math.Exp(-b * 7) + 0.12 * Math.Exp(-o * 9) + 0.05 * Math.Sin(t * 1.7); }   // 120 beats a minute

        internal static void Check(Bar b)
        {
            var d = new Dance(); double lo = 9, hi = 0, apart = 0; var mv = new double[Dance.N]; var was = new double[Dance.N]; int n = 0;
            for (double t = 0; t < 60; t += 0.04) { d.Feed(Music(t), 0.04); if (t > 2) { n++; apart += Math.Abs(d[0] - d[3]); for (int i = 0; i < Dance.N; i++) { lo = Math.Min(lo, d[i]); hi = Math.Max(hi, d[i]); mv[i] += Math.Abs(d[i] - was[i]); } } for (int i = 0; i < Dance.N; i++) was[i] = d[i]; }
            Ok("bars use their whole height (" + lo.ToString("0.00") + " to " + hi.ToString("0.00") + ")", lo < 0.3 && hi > 0.85); Ok("every bar still moves a minute into the song", mv.All(z => z / n > 0.02)); Ok("bars differ from each other (" + (apart / n).ToString("0.00") + ")", apart / n > 0.08);
            var q = new Dance(); double loud = 0; for (double t = 0; t < 20; t += 0.04) { q.Feed(Music(t) * 0.1, 0.04); if (t > 10) loud = Math.Max(loud, q[0]); } Ok("quiet music dances too (" + loud.ToString("0.00") + ")", loud > 0.7);
            for (int i = 0; i < 80; i++) d.Feed(0, 0.04); Ok("silence: all bars rest", Enumerable.Range(0, Dance.N).All(i => d[i] < 0.2));

            Track s = new Track { Title = "Night & \"Drive\" 100%", Artist = "Tyler, The Creator", Album = "C\u00F4te", AppId = "SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify", App = "Spotify" };
            string u = SongLink.For(s, "song"); Ok("song link: exact title and artist, safely encoded", u.StartsWith("spotify:search:track%3A%22Night%20%26%20") && Uri.UnescapeDataString(u).EndsWith("artist:\"Tyler, The Creator\"") && u.IndexOfAny("\" &".ToCharArray()) < 0);
            Ok("artist link", Uri.UnescapeDataString(SongLink.For(s, "artist")) == "spotify:search:artist:\"Tyler, The Creator\""); Ok("album link", Uri.UnescapeDataString(SongLink.For(s, "album")) == "spotify:search:album:\"C\u00F4te\" artist:\"Tyler, The Creator\"");
            s.Album = ""; Ok("no album: falls back to the song", SongLink.For(s, "album") == SongLink.For(s, "song")); s.Artist = ""; Ok("no artist: opens the player", SongLink.For(s, "artist") == null); Ok("DJ link", SongLink.For(s, "dj").StartsWith("spotify:playlist:")); s.AppId = "foobar2000.exe"; Ok("other players: only the program itself", SongLink.For(s, "song") == null && SongLink.For(s, "dj") == null && !SongLink.Spotify(s)); s.AppId = "open.spotify.com-1A2B3C4D_pd8mbgmqs65xy!App"; Ok("Spotify in a browser is not the Spotify program", !SongLink.Spotify(s));

            var w = new Wish(); var a = new Track { AppId = "p" }; w.Shuffle("p", true, 1000); w.Fix(a, 1100); Ok("shuffle shows at once", a.Shuffle); a = new Track { AppId = "p", Shuffle = true }; w.Fix(a, 1300); a = new Track { AppId = "p" }; w.Fix(a, 1400); Ok("after the player agreed, the player decides again", !a.Shuffle);
            w.Repeat("p", 2, 5000); a = new Track { AppId = "p" }; w.Fix(a, 7400); bool held = a.Repeat == 2; a = new Track { AppId = "p" }; w.Fix(a, 7600); Ok("a player that never agrees: the true state comes back", held && a.Repeat == 0);
            w.Repeat("p", 1, 9000); a = new Track { AppId = "other" }; w.Fix(a, 9100); Ok("a wish does not jump to another player", a.Repeat == 0); w.Shuffle("p", true, 9000); w.Drop(); a = new Track { AppId = "p" }; w.Fix(a, 9001); Ok("refused: back at once", !a.Shuffle);
            Ok("repeat goes off, list, song, off", Wish.Next(0) == 2 && Wish.Next(2) == 1 && Wish.Next(1) == 0);

            Ok("card: normal and maximised windows", SongPopup.Judge(5, false, false, true) == 0); Ok("card: a game in a window, clicks go through", SongPopup.Judge(5, false, true, true) == 1); Ok("card: full screen without borders", SongPopup.Judge(2, true, true, true) == 2); Ok("card: never over exclusive full screen", SongPopup.Judge(3, true, true, true) == 3); Ok("card: never during a presentation", SongPopup.Judge(4, false, false, true) == 3); Ok("card: switch off means not in games, still in normal windows", SongPopup.Judge(2, true, false, false) == 3 && SongPopup.Judge(5, false, true, false) == 3 && SongPopup.Judge(5, false, false, false) == 0);

            var p = new Island(b); p.Tick(); p.Manual = true; var x = MusicPreview.Sample(); p.Show(x, false, false); p.Sim(3000); int song = 0, date = 0; for (int i = 0; i < p.Width; i++) if (Math.Abs(i - p.Width / 2) > p.Pill / 2) continue; else if (p.OnSong(i)) song++; else date++; Ok("pill: both places exist while music plays (" + song + " / " + date + ")", song > 40 && song < 90 && date > 60); p.Show(x, true, false); p.Sim(2000); Ok("pill: with the title out, all of it is the song", p.OnSong(p.Width / 2)); p = new Island(b); p.Tick(); p.Manual = true; p.Show(null, false, false); Ok("pill: without music all of it opens the card", !p.OnSong(p.Width / 2) && !p.OnSong(p.Width / 2 - 40));
            Save("music-check");
        }

        // What five dancing bars cost, in a window far outside the screen.
        internal static void Cost()
        {
            var l = new List<string>(); var x = new Beats(); x.Tint(Tints.A, Tints.B); var w = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false, Focusable = false, Left = -20000, Top = -20000, Width = 1900, Height = 32, Background = Brushes.Black, Content = new Grid { Children = { x } } }; w.Show(); Action<int> idle = ms => { var f = new DispatcherFrame(); var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += delegate { t.Stop(); f.Continue = false; }; t.Start(); Dispatcher.PushFrame(f); };
            ulong c0, c1; QueryThreadCycleTime(GetCurrentThread(), out c0); var k = Stopwatch.StartNew(); while (k.ElapsedMilliseconds < 400) { } QueryThreadCycleTime(GetCurrentThread(), out c1); double second = (c1 - c0) / 0.4; IntPtr me = N.GetCurrentProcess();
            Func<int, double> run = ms => { ulong a, b; QueryProcessCycleTime(me, out a); var q = Stopwatch.StartNew(); idle(ms); QueryProcessCycleTime(me, out b); return (b - a) / second / q.Elapsed.TotalSeconds * 100; };
            bool hid = true; Meter.Fake = Music; idle(5000); var rest = new List<double>(); var dance = new List<double>(); var ink = new List<double>(); for (int i = 0; i < 3; i++) { x.Settle(false); rest.Add(run(3000)); x.Set(true, false); idle(300); dance.Add(run(2500)); x.Settle(true); idle(300); ink.Add(run(2500)); hid &= x.Opacity == 0; x.Set(false, false); idle(300); } Meter.Fake = null; string real = "no music was playing"; Track now = Media.Now; if (now != null && now.Playing) { Meter.Test = true; Meter.Song(now.AppId); var r = new List<double>(); x.Set(true, false); x.Settle(true); idle(1500); for (int i = 0; i < 3; i++) r.Add(run(2500)); x.Set(false, false); idle(300); Meter.Test = false; r.Sort(); real = r[1].ToString("0.000"); } bool back = x.Opacity == 1 && x.Place == null; w.Close(); rest.Sort(); ink.Sort(); dance.Sort();
            l.Add("percent of one core, middle of three: resting " + rest[1].ToString("0.000") + ", dancing " + dance[1].ToString("0.000") + ", dancing in its own small window " + ink[1].ToString("0.000") + (hid ? "" : " WINDOW DID NOT TAKE OVER") + (back ? "" : " NOT GIVEN BACK") + ", with the real level of the player " + real); File.WriteAllLines(System.IO.Path.Combine(App.outDir, "music-cost.txt"), l);
        }
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool QueryProcessCycleTime(IntPtr p, out ulong c);
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool QueryThreadCycleTime(IntPtr t, out ulong c);
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern IntPtr GetCurrentThread();
        internal static void Bars()
        {
            var g = new WrapPanel(); var d = new Dance(); for (double t = 0; t < 3; t += 0.04) d.Feed(Music(t), 0.04);
            for (int i = 0; i < 24; i++) { d.Feed(Music(3 + i * 0.04), 0.04); var x = new Beats { LayoutTransform = new ScaleTransform(3, 3) }; x.Tint(Tints.A, Tints.B); x.Put(Enumerable.Range(0, Dance.N).Select(k => (int)Math.Round(d[k] * Beats.Steps)).ToArray()); g.Children.Add(new Border { Child = x, Padding = new Thickness(12, 10, 12, 10) }); } foreach (double z in new[] { 1, 1.25, 1.5, 6 })
            {
                var steps = new[] { 24, 9, 17, 4, 13 }; int w = MeterInk.Wide(z), t = MeterInk.Tall(z); var px = new int[w * t]; MeterInk.Paint(px, w, t, new Spot { Scale = z, A = Tints.A, B = Tints.B }, steps); var bs = BitmapSource.Create(w, t, 96, 96, PixelFormats.Pbgra32, null, px, w * 4); g.Children.Add(new Border { Child = new Image { Source = bs, Width = w, Height = t }, Padding = new Thickness(8) }); var same = new Beats { LayoutTransform = new ScaleTransform(z, z) }; same.Tint(Tints.A, Tints.B); same.Put(steps); g.Children.Add(new Border { Child = same, Padding = new Thickness(8) });
            }
            App.Shoot(g, 600, 260, "beats");
        }

        static NotifyList List() { Notify.Items = NotifyPreview.Many(); Notify.Access = Notify.State.Allowed; var l = new NotifyList(380, 700, delegate { }, delegate { }); l.Sync(false); return l; }
        static Border Stage(NotifyList l) { var g = new Border { Width = 380, Height = 640, Background = Ui.B(255, 34, 36, 46), Child = l, Padding = new Thickness(13, 13, 13, 0) }; l.VerticalAlignment = VerticalAlignment.Top; System.Windows.Documents.TextElement.SetFontFamily(g, Ui.Font); System.Windows.Documents.TextElement.SetForeground(g, Ui.White); g.Measure(new Size(380, 640)); g.Arrange(new Rect(0, 0, 380, 640)); g.UpdateLayout(); return g; }
        static Image Snap(FrameworkElement g) { g.UpdateLayout(); var r = new RenderTargetBitmap(380, 640, 96, 96, PixelFormats.Pbgra32); r.Render(g); r.Freeze(); return new Image { Source = r, Width = 380, Height = 640 }; }
        internal static void NotifyFilm()
        {
            NotifyList.Film = true; try
            {
                var row = Ui.Row(); var l = List(); var g = Stage(l); Notify.Items = Notify.Items.Where(n => n.Id != 5).ToList(); l.Sync(true); Pump(230); row.Children.Add(Snap(g)); Pump(200); row.Children.Add(Snap(g));
                l = List(); g = Stage(l); Notify.Items = new List<Note>(); l.Sync(true); Pump(250); row.Children.Add(Snap(g)); Pump(200); row.Children.Add(Snap(g)); App.Shoot(row, 1520, 640, "notifyfilm");
                row = Ui.Row(); l = List(); g = Stage(l); l.Press(0); foreach (int ms in new[] { 60, 70, 120, 500 }) { Pump(ms); row.Children.Add(Snap(g)); } App.Shoot(row, 1520, 640, "notifyopening");
            }
            finally { NotifyList.Film = false; }
        }
        internal static void NotifyCheck()
        {
            DateTime now = DateTime.Now; Func<uint, double, Note> f = (i, s) => new Note { Id = i, App = "A", At = now.AddSeconds(-s) }; var five = new List<Note> { f(1, 1), f(2, 2), f(3, 3), f(4, 4), f(5, 400) };
            Ok("brightness: percent and back", Bright.Raw(0, 0, 100) == 0 && Bright.Raw(100, 10, 60) == 60 && Bright.Raw(50, 10, 60) == 35 && Bright.Raw(140, 0, 80) == 80 && Bright.Percent(35, 10, 60) == 50 && Bright.Percent(5, 5, 5) == 0); var c = Toast.Choose(five, true, false, false, now); Ok("pop-ups: at most three, newest last, nothing old", c.Count == 3 && c[2].Id == 1 && c[0].Id == 3); Ok("pop-ups: none when off, quiet or in full screen", Toast.Choose(five, false, false, false, now).Count + Toast.Choose(five, true, true, false, now).Count + Toast.Choose(five, true, false, true, now).Count == 0);
            NotifyList.Film = true; try
            {
                var l = List(); var g = Stage(l); string rest = l.Check(); Ok("groups rest in place", !rest.Contains("!")); l.Press(0); Pump(900); g.UpdateLayout(); Ok("a group springs open and comes to rest: " + l.Check(), !l.Check().Contains("!")); l.Press(0); Pump(900); Ok("and folds back to the same picture", l.Check() == rest);
                Notify.Dismiss(new[] { Notify.Items[0] }); l.Sync(true); Pump(60); Ok("a dismissed card turns to dust", l.Dusty); Pump(1700); Ok("the dust is gone and nothing runs", !l.Dusty && Pulse.Count == 0 && !l.Check().Contains("!")); Notify.ClearAll(); l.Sync(true); Pump(120); Ok("clear all: dust again", l.Dusty); Pump(2200); Ok("clear all: empty, nothing runs", !l.Dusty && Pulse.Count == 0 && l.Check().StartsWith("pieces 0")); l.Close();
            }
            finally { NotifyList.Film = false; } Save("notify-check");
        }
    }
}

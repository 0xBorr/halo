using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using HaloGlow;

namespace Halo
{
    // TEST ONLY: moments of the greeting as pictures, and the real thing far outside the screens.
    static class WelcomeTest
    {
        public static void Frames(string dir)
        {
            using (var g = new Gpu.Device()) foreach (bool tall in new[] { false, true }) using (var s = new Stage(g, tall ? 1080 : 1920, tall ? 1920 : 1080))
                    {
                        s.Light(21.8); s.Greet("Welcome back", Welcome.Name()); s.Quiet(); foreach (int t in new[] { 200, 900, 1400, 2700, 4700, 9400 }) using (Bitmap b = s.Shot(Stage.Loading(50 + t / 1000.0, t, t == 9400 ? 375 : -1, Math.Min(1, t / 6000.0)))) b.Save(Path.Combine(dir, "w-" + (tall ? "tall-" : "") + t.ToString("0000") + ".png"));
                        foreach (int l in new[] { 150, 450, 700, 950, 1150 }) using (Bitmap b = s.Shot(Stage.Loading(60, 9000, l, 1))) b.Save(Path.Combine(dir, "open-" + (tall ? "tall-" : "") + l.ToString("0000") + ".png"));
                        foreach (int t in new[] { 0, 300, 550, 800, 1000, 2400 }) using (Bitmap b = s.Shot(Stage.Farewell(60, t, -1, -1, false, 2700))) b.Save(Path.Combine(dir, "shut-" + (tall ? "tall-" : "") + t.ToString("0000") + ".png"));
                        foreach (int t in new[] { 1300, 1900, 2600 }) using (Bitmap b = s.Shot(Stage.Farewell(60, t, -1, -1, true, 2700))) b.Save(Path.Combine(dir, "again-" + (tall ? "tall-" : "") + t.ToString("0000") + ".png"));
                        foreach (int d in new[] { 300, 550, 750, 850, 1000 }) using (Bitmap b = s.Shot(Stage.Farewell(62, 3000, d, -1, false, 2700))) b.Save(Path.Combine(dir, "dim-" + (tall ? "tall-" : "") + d.ToString("0000") + ".png"));
                    }
        }
        public static void Strip(string dir)
        {
            using (var b = LoadStrip.Draw(1240, 184, 2, "Getting your apps  \u00B7  64%", "", "Opens by itself in about 6 seconds", -1)) b.Save(Path.Combine(dir, "strip.png")); using (var b = LoadStrip.Draw(1240, 184, 2, "Your PC is turning off", "", "Changed your mind? Press Esc", -1)) b.Save(Path.Combine(dir, "strip-off.png"));
            var p = new LoadPlan(new double[] { 1500, 2500, 800, 9000, 1200, 700 }); double was = 0; bool up = true; var o = new StringWriter(); for (int i = 0; i < 1700; i++) { int st = i < 100 ? 0 : i < 300 ? 1 : i < 350 ? 2 : i < 1500 ? 3 : i < 1600 ? 4 : LoadPlan.N; p.Go(st, 10); if (p.Shown < was) up = false; was = p.Shown; if (i == 90 || i == 900 || i == 1590) o.WriteLine(i * 10 + " ms: " + (int)p.Shown + "% " + p.Text + ", " + p.Left); }
            o.WriteLine((up && p.Full && p.Left == "" ? "ok" : "FAIL") + " bar only rises and ends at 100 (" + p.Shown + ")"); o.WriteLine((Farewell.Kind("/s /t 0") == "shutdown" && Farewell.Kind("/r /t 0") == "restart" && Farewell.Kind("/l") == "signout" && Farewell.Kind("/a") == null && Farewell.Kind("/s /t 60") == null ? "ok" : "FAIL") + " kinds"); o.WriteLine((LoadWatch.Exe("\"C:\\A b\\x.exe\" -s") == "x" ? "ok" : "FAIL") + " program names"); File.WriteAllText(Path.Combine(dir, "strip.txt"), o.ToString());
        }
        public static void Live(string dir)
        {
            var log = new StringWriter(); double sec; bool locked; log.WriteLine("session ok=" + Welcome.Session(out sec, out locked) + ", locked=" + locked + "; first name length " + Welcome.FirstName().Length);
            DateTime b = DateTime.UtcNow; string was = b.ToString("o") + "|AB"; log.WriteLine("first sign-in: " + (Welcome.Same(was, b.AddSeconds(40), "AB") && !Welcome.Same(was, b.AddHours(1), "AB") && !Welcome.Same(was, b, "CD") && !Welcome.Same("", b, "") && !Welcome.Same("x|AB", b, "AB") ? "good" : "WRONG"));
            for (int run = 0; run < 2; run++) using (var show = new Welcome.Show(new List<Pane.Screen> { new Pane.Screen { At = new Rectangle(-32000, 0, 1920, 1080), Primary = true }, new Pane.Screen { At = new Rectangle(-29000, 0, 1080, 1920) } }, 0)) { var w = System.Diagnostics.Stopwatch.StartNew(); show.Play("Welcome back", Welcome.Name(), () => (int)Math.Min(LoadPlan.N, w.ElapsedMilliseconds / 700), () => "startup apps 3 of 7", false); log.WriteLine("wallpaper starts=" + Welcome.WallpaperStarts() + " shown=" + Welcome.WallpaperShown()); log.WriteLine("run " + run + ": ready after " + show.Ready.ToString("0") + " ms, frames " + show.Frames + ", over 25 ms: " + show.Slow + ", worst " + show.Worst.ToString("0.0") + " ms"); }
            using (var show = new Welcome.Show(new List<Pane.Screen> { new Pane.Screen { At = new Rectangle(-32000, 0, 1920, 1080), Primary = true } }, 0)) { int done = 0; var w2 = System.Diagnostics.Stopwatch.StartNew(); long at2 = 0; show.Part("Good night", Welcome.Name(), "Going to sleep", () => { done++; at2 = w2.ElapsedMilliseconds; }, true); log.WriteLine((done == 1 && at2 > 2300 && w2.ElapsedMilliseconds < 7200 ? "ok" : "FAIL") + " farewell: did it " + done + " time after " + at2 + " ms, gone after " + w2.ElapsedMilliseconds + ", ready after " + show.Ready.ToString("0") + " ms, frames " + show.Frames + ", over 25 ms: " + show.Slow + ", worst " + show.Worst.ToString("0")); }
            File.WriteAllText(Path.Combine(dir, "live.txt"), log.ToString());
        }
    }
}

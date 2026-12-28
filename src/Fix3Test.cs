using System; using System.Collections.Generic; using System.IO; using System.Text;
namespace Halo
{
    static class Fix3Test
    {
        public static void Checks(Dictionary<string, Action> all)
        {
            all["fix3-check"] = delegate
            {
                var o = new StringBuilder(); int bad = 0; Action<string, bool> ok = (n, r) => { if (!r) bad++; o.AppendLine((r ? "ok    " : "FAIL  ") + n); };
                ok("dock: full size on a wide screen", Dock.Fitting(1920, 44, 14, 1) == 1); double f = Dock.Fitting(1080, 44, 24, 1); ok("dock: smaller on an upright screen, and all of it fits", f < 1 && 24 * 44 * f + 24 * 5 + 9 + 22 <= 1080); ok("dock: never too small", Math.Abs(Dock.Fitting(400, 44, 40, 1) * 44 - 20) < 0.01);
                ok("closing: Windows' own parts are never stopped", !Closer.Mine("explorer") && !Closer.Mine("HaloOS") && Closer.Mine("discord")); ok("news: number and list agree", Changes.All[0].Number == Release.Number && Changes.All[0].What.Length > 0);
                var p = new LoadPlan(null); for (int i = 0; i < 400; i++) p.Go(LoadPlan.N, 16); ok("loading: ends when everything is ready", p.Full); p = new LoadPlan(null); for (int i = 0; i < 4000; i++) p.Go(LoadPlan.N - 1, 16); ok("loading: not before", !p.Full && p.Shown < 100);
                DragGlass.Check(ok); o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); File.WriteAllText(Path.Combine(App.outDir, "fix3-check.txt"), o.ToString());
            };
        }
    }
}

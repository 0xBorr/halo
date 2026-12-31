using System; using System.Collections.Generic; using System.IO; using System.Text;
namespace Halo
{
    // The edge of the dock. "In the bar" needs small icons, a bar at the bottom and a dock that stays; leaving it gives back what you had before.
    public class FormSet { public int Icon { get; set; } public bool Hide { get; set; } public bool Low { get; set; } public int Height { get; set; } }
    public partial class Config { public FormSet FormWas { get; set; } public bool FormMended { get; set; } public bool SkyMended { get; set; } }
    static class DockForms
    {
        internal static readonly string[] Names = { "float", "left", "bar" };
        public static int Now(Config k) { return Math.Max(0, Array.IndexOf(Names, k.Shell.DockForm)); }
        public static void Use(Config k, int n)
        {
            string was = k.Shell.DockForm, to = Names[n]; if (was == to) return;
            if (to == "bar") { k.FormWas = new FormSet { Icon = k.DockIcon, Hide = k.DockAutoHide, Low = k.Shell.BarLow, Height = k.BarHeight }; k.Shell.BarLow = true; k.DockAutoHide = false; k.DockIcon = Math.Min(k.DockIcon, 30); k.BarHeight = Math.Max(k.BarHeight, k.DockIcon + 22); }
            else if (was == "bar") Back(k);
            k.Shell.DockForm = to;
        }
        static void Back(Config k)
        {
            FormSet w = k.FormWas; if (w == null) { DeskStyle s = k.StyleBefore != null && k.StyleBefore.DockForm != "bar" && k.StyleBefore.DockIcon > 30 ? k.StyleBefore : Styles.All[0]; w = new FormSet { Icon = s.DockIcon, Hide = s.DockHide, Low = s.BarLow, Height = s.BarHeight }; }
            k.DockIcon = w.Icon; k.DockAutoHide = w.Hide; k.Shell.BarLow = w.Low; k.BarHeight = w.Height; k.FormWas = null;
        }
        // Versions before 12 left the small icons, the low bar and the dock that never hides behind. Once, and only where all three are seen together.
        public static bool Mend(Config k)
        {
            if (k.FormMended) return false; k.FormMended = true; if (k.Shell.DockForm == "bar" || !k.Shell.BarLow || k.DockAutoHide || k.DockIcon > 30) return false; k.FormWas = null; Back(k); return true;
        }

        // Until version 13 one switch did both the bar and everything else. A style that only wanted it out of the bar took it away everywhere; somebody who switched it off without a style keeps it off.
        public static void Sky(Config k) { if (k.SkyMended) return; k.SkyMended = true; if (Parts.On("weather")) return; DeskStyle s = Styles.Find(k.Style ?? ""); if (s == null || !s.Off.Contains("weather")) k.Parts.Set("sky", false); }

        public static void Checks(Dictionary<string, Action> all)
        {
            all["twelve-check"] = delegate
            {
                var o = new StringBuilder(); int bad = 0; Action<string, bool> ok = (n, r) => { if (!r) bad++; o.AppendLine((r ? "ok    " : "FAIL  ") + n); };
                var k = new Config(); k.Shell.DockForm = "float"; k.Shell.BarLow = false; k.DockIcon = 44; k.DockAutoHide = true; k.BarHeight = 32;
                Use(k, 2); ok("in the bar: small icons, bar at the bottom", k.DockIcon == 30 && k.Shell.BarLow && !k.DockAutoHide && k.BarHeight == 52); Use(k, 0); ok("and back as it was", k.DockIcon == 44 && !k.Shell.BarLow && k.DockAutoHide && k.BarHeight == 32 && k.Shell.DockForm == "float");
                Use(k, 1); ok("the left edge changes nothing else", k.DockIcon == 44 && k.DockAutoHide && !k.Shell.BarLow && k.Shell.DockForm == "left"); Use(k, 2); Use(k, 1); ok("from the bar to the left", k.DockIcon == 44 && k.DockAutoHide && !k.Shell.BarLow);
                k = new Config(); k.Shell.DockForm = "float"; k.Shell.BarLow = true; k.DockIcon = 24; k.DockAutoHide = false; k.BarHeight = 46; ok("a stuck dock is mended", Mend(k) && k.DockIcon == 44 && k.DockAutoHide && !k.Shell.BarLow); k.Shell.BarLow = true; k.DockAutoHide = false; k.DockIcon = 24; ok("only once", !Mend(k) && k.DockIcon == 24);
                ok("brightness of the modes", PaceMode.Level(0, 1, 80, 25, -1) == 25 && PaceMode.Level(0, 1, 20, 25, -1) == -1 && PaceMode.Level(1, 0, 25, 25, 80) == 80 && PaceMode.Level(2, 1, 60, 25, -1) == -1 && PaceMode.Level(1, 0, 25, 25, -1) == 100 && PaceMode.Level(1, 0, -1, 25, 80) == -1);
                ok("away: after the time", IdleSaver.Due(5, 300000, false, 1) && !IdleSaver.Due(5, 299999, false, 1)); ok("away: not with a game or a film", !IdleSaver.Due(5, 900000, true, 2)); ok("away: not when it already saves", !IdleSaver.Due(5, 900000, false, 0));
                string j = Presence.Json(3, "On top of Windows 11", "Night shift", "mac", 1700000000, true, 42, "x"); var d = (Dictionary<string, object>)new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(j); var a = (Dictionary<string, object>)d["args"]; var act = (Dictionary<string, object>)a["activity"];
                ok("Discord: what is sent", (string)d["cmd"] == "SET_ACTIVITY" && (int)a["pid"] == 42 && (string)act["details"] == "On top of Windows 11" && (string)act["state"] == "Night shift" && ((string)act["details_url"]).StartsWith("https://") && ((object[])act["buttons"]).Length == 1); ok("Discord: taking it away", Presence.Json(0, null, null, null, 0, false, 42, "x").Contains("\"activity\":null")); ok("Discord: numbers only", Presence.Good("123456789012345678") && !Presence.Good("12345") && !Presence.Good("12345678901234567a"));
                byte[] f = Presence.Frame(1, "{}"); ok("Discord: the frame", f.Length == 10 && f[0] == 1 && f[4] == 2 && f[8] == (byte)'{');
                o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); File.WriteAllText(Path.Combine(App.outDir, "twelve-check.txt"), o.ToString());
            };
        }
    }
}

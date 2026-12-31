using System; using System.Collections.Generic; using Microsoft.Win32;
namespace Halo
{
    // While you share or record your screen every moving thing of Halo has to be filmed and sent as well. Then Halo stands still: no moving themes, no blur that follows, fewer pictures per second. Windows notes itself which program captures the screen; that note is all that is read.
    public class CalmSet { public bool Layer { get; set; } public int Level { get; set; } public int Was { get; set; } public int Cook { get; set; } public bool Share { get; set; } public CalmSet() { Level = 25; Was = -1; Share = true; } }   // Layer: dim with a dark layer. Level: brightness in power saving. Was: the brightness from before it. Cook: the version of the plans' recipe
    public partial class Config { CalmSet calm; public CalmSet Calm { get { return calm ?? (calm = new CalmSet()); } set { calm = value; } } }
    static class ShareWatch
    {
        static readonly string[] what = { "graphicsCaptureProgrammatic", "graphicsCaptureWithoutBorder" }; static int n; static volatile bool live, asking; public static bool Live { get { return live && Config.Now.Calm.Share; } }
        public static void Tick() { if (App.Preview || ++n % 4 != 0 || asking) return; if (!Config.Now.Calm.Share) { if (live) { live = false; Laptop.Weigh(); } return; } asking = true; var ui = System.Windows.Threading.Dispatcher.CurrentDispatcher; System.Threading.Tasks.Task.Run(delegate { bool now = false; try { now = Now(Registry.CurrentUser, Process()); } catch (Exception e) { Log.Write("screen sharing: " + e.GetType().Name); } asking = false; if (now == live) return; live = now; Log.Write(now ? "your screen is shared: Halo stands still" : "your screen is no longer shared"); ui.BeginInvoke(new Action(Laptop.Weigh)); }); }
        static string Process() { return System.IO.Path.GetFileName(Install.Me); }
        // In use: it started, and has no end yet. Halo's own screenshots do not count.
        internal static bool Now(RegistryKey root, string me)
        {
            foreach (string w in what) using (var k = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\" + w))
                {
                    if (k == null) continue; foreach (string a in k.GetSubKeyNames()) using (var s = k.OpenSubKey(a)) { if (s == null) continue; if (a != "NonPackaged") { if (On(s)) return true; continue; } foreach (string b in s.GetSubKeyNames()) if (!b.EndsWith("#" + me, StringComparison.OrdinalIgnoreCase)) using (var x = s.OpenSubKey(b)) if (x != null && On(x) && Runs(b)) return true; }
                } return false;
        }
        public static void Checks(Dictionary<string, Action> all)
        {
            all["share-check"] = delegate
            {
                const string at = "Software\\Halo share test"; bool ok; try { using (var root = Registry.CurrentUser.CreateSubKey(at)) { string me = System.Diagnostics.Process.GetCurrentProcess().ProcessName + ".exe", b = "Software\\Microsoft\\Windows\\CurrentVersion\\CapabilityAccessManager\\ConsentStore\\graphicsCaptureProgrammatic\\NonPackaged\\C:#x#"; ok = !Now(root, "z.exe"); using (var k = root.CreateSubKey(b + me)) { k.SetValue("LastUsedTimeStart", 5L, RegistryValueKind.QWord); k.SetValue("LastUsedTimeStop", 0L, RegistryValueKind.QWord); ok &= Now(root, "z.exe") && !Now(root, me); k.SetValue("LastUsedTimeStop", 9L, RegistryValueKind.QWord); ok &= !Now(root, "z.exe"); } } } finally { Registry.CurrentUser.DeleteSubKeyTree(at, false); }
                System.IO.File.WriteAllText(System.IO.Path.Combine(App.outDir, "share-check.txt"), ok ? "ALL PASSED" : "FAILED");
            };
        }
        static bool On(RegistryKey k) { object a = k.GetValue("LastUsedTimeStart"), b = k.GetValue("LastUsedTimeStop"); return a is long && (long)a > 0 && b is long && (long)b == 0; }
        // A program that crashed leaves its note open for ever.
        static bool Runs(string key) { int i = key.LastIndexOf('#'); string f = System.IO.Path.GetFileNameWithoutExtension(i < 0 ? key : key.Substring(i + 1)); var l = System.Diagnostics.Process.GetProcessesByName(f); foreach (var p in l) p.Dispose(); return l.Length > 0; }
    }
}

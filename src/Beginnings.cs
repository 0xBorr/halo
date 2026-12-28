using System; using System.Windows.Threading;
namespace Halo
{
    // Small things of the shell that start a few seconds after the desktop is there, one after the other, so that signing in stays quick.
    static class Beginnings
    {
        static bool gone;
        public static void Go()   // UI thread
        {
            if (gone || App.Preview) return; gone = true; var l = new Action[] { DeskIcons.Begin, Round.Begin }; int n = 0; var t = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(900) };
            t.Tick += delegate { if (App.Leaving || n >= l.Length) { t.Stop(); return; } try { l[n++](); } catch (Exception e) { Log.Write("start: " + e); } }; t.Start();
        }
    }
}

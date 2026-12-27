using System; using System.Linq;
namespace Halo
{
    // How many workspaces there are. Switched off there is one, and the dots, the keys and the overview go with them.
    static class Rooms
    {
        public static bool On { get { return Parts.On("spaces"); } }
        public static int Count { get { return On ? Config.Now.Workspaces : 1; } }
        // Windows keeps these keys when there are no workspaces: Win + number starts what is pinned there, Win + Tab shows its own overview.
        internal static bool Mine(uint vk, bool shift, bool ctrl) { return vk >= 0x30 && vk <= 0x39 || vk == 0x57 || vk == 0x09 || ctrl && !shift && (vk == 0x25 || vk == 0x27 || vk == 0x44 || vk == 0x73); }
        // Windows that stand on a workspace that is no longer there come to the last one that is, or they would wait off the screen for ever.
        public static void Fit()
        {
            Tiler t = App.Tiler; if (App.Preview || t == null) return; int n = Count; foreach (Mon m in t.Mons.ToList()) if (t.Current(m) > n) t.Go(m, n, false); foreach (Win w in t.Wins.ToList()) if (w.Space > n) t.Send(w, n); foreach (string m in t.Space.Keys.ToList()) if (t.Space[m] > n) t.Space[m] = n; App.Rebuild();   // the dots are made for a number of workspaces
        }
    }
}

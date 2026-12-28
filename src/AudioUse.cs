using System; using System.Collections.Generic; using System.Linq;
namespace Halo
{
    // Which speakers and microphones you really use: counted in minutes, on this PC only. The three most used stand open in the settings, the others fold away.
    public partial class Config { Dictionary<string, int> heard; public Dictionary<string, int> Heard { get { return heard ?? (heard = new Dictionary<string, int>()); } set { heard = value; } } }
    static class AudioUse
    {
        public const int Open = 3; internal static bool Dirty;
        static void Add(string id, int n) { if (string.IsNullOrEmpty(id)) return; var d = Config.Now.Heard; int was; d.TryGetValue(id, out was); d[id] = Math.Min(1000000, was + n); Dirty = true; if (d.Count > 60) foreach (string old in d.OrderBy(x => x.Value).Take(d.Count - 40).Select(x => x.Key).ToList()) d.Remove(old); }
        public static void Minute() { if (App.Preview) return; foreach (List<AudioDevice> l in new[] { Audio.Outputs, Audio.Inputs }) { AudioDevice c = l.Find(x => x.Current); if (c != null) Add(c.Id, 1); } }   // UI thread
        public static void Chosen(string id) { if (!App.Preview) Add(id, 15); }   // somebody picked it: that says more than a minute
        // The one in use first, then what was used longest. Devices that were never used keep the order of Windows.
        internal static List<AudioDevice> Order(List<AudioDevice> l, Dictionary<string, int> used) { return l.Select((d, i) => new { d, i, n = used.ContainsKey(d.Id) ? used[d.Id] : 0 }).OrderByDescending(x => x.d.Current).ThenByDescending(x => x.n).ThenBy(x => x.i).Select(x => x.d).ToList(); }
        public static void Checks(Dictionary<string, Action> all)
        {
            all["use-check"] = delegate
            {
                var o = new System.Text.StringBuilder(); int bad = 0; Action<string, bool> ok = (n, r) => { if (!r) bad++; o.AppendLine((r ? "ok    " : "FAIL  ") + n); }; Func<string, bool, AudioDevice> dev = (id, now) => new AudioDevice { Id = id, Name = id, Current = now }; var l = new List<AudioDevice> { dev("a", false), dev("b", false), dev("c", true), dev("d", false), dev("e", false) };
                Func<Dictionary<string, int>, string> says = u => string.Join("", Order(l, u).Select(x => x.Id)); ok("nothing known: the one in use, then as Windows has them", says(new Dictionary<string, int>()) == "cabde"); ok("most used after the one in use", says(new Dictionary<string, int> { { "e", 90 }, { "b", 30 }, { "x", 999 } }) == "cebad");
                o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); System.IO.File.WriteAllText(System.IO.Path.Combine(App.outDir, "use-check.txt"), o.ToString());
            };
        }
    }
}

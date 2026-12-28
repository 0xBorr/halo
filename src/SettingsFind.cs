using System; using System.Collections.Generic; using System.Linq;
namespace Halo
{
    // One thing you can find: a page, a page behind a row, a single setting, or a page of Windows (Uri).
    class SetEntry
    {
        public string Page = "", Row, Label, Hint = "", About = "", Glyph = "", Uri; public double Weight = 1; internal readonly List<string> More = new List<string>();
        string name; string[] words, more, rest;
        internal void Ready() { if (words != null) return; name = StartFind.Fold(Label ?? Row); words = Cut(name); more = More.Select(StartFind.Fold).Where(x => x != "" && x != name).Distinct().ToArray(); rest = Cut(StartFind.Fold(About + " " + (Hint == "Page" ? "" : Hint))); }
        static string[] Cut(string s) { return s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); }
        internal string Name { get { return name; } } internal string[] Words { get { return words; } } internal string[] Others { get { return more; } } internal string[] Rest { get { return rest; } }
    }

    // The search of the settings. The closest match stands first, and what is much further off than that is left out. No windows here, so it can be tested anywhere.
    static class SetSearch
    {
        public static List<SetEntry> Find(string text, IEnumerable<SetEntry> all, int most)
        {
            string q = StartFind.Fold(text); var l = new List<KeyValuePair<double, SetEntry>>(); if (q == "") return new List<SetEntry>(); string[] ask = Synonyms.Core(q); string core = string.Join(" ", ask); if (core.Length < 2) return new List<SetEntry>();
            var also = Synonyms.Like(core); var twins = ask.Select(w => Synonyms.Twins(w)).ToArray();
            foreach (SetEntry e in all) { e.Ready(); double s = Math.Max(Straight(q, core, ask, twins, e), Same(also, e)) * e.Weight; if (s > 0) l.Add(new KeyValuePair<double, SetEntry>(s, e)); }
            if (l.Count == 0) return new List<SetEntry>(); var o = l.OrderByDescending(x => x.Key).ThenBy(x => x.Value.Name.Length).ThenBy(x => x.Value.Name, StringComparer.Ordinal).ToList(); double top = o[0].Key, least = top * (top >= 600 ? 0.42 : 0.55);
            return o.Where(x => x.Key >= least).Select(x => x.Value).Take(most).ToList();
        }
        // Every word that was typed has to be somewhere: best in the name, then in the other names, then in the explanation.
        static double Straight(string q, string core, string[] ask, HashSet<string>[] twins, SetEntry e)
        {
            double all = 0; bool named = false; for (int i = 0; i < ask.Length; i++)
            {
                double b = 0; foreach (string x in e.Words) b = Math.Max(b, One(ask[i], x)); if (b > 0) named = true;
                foreach (string m in e.Others) { double at = 0; foreach (string x in m.Split(' ')) at = Math.Max(at, One(ask[i], x)); if (at > 0) named = true; b = Math.Max(b, at * 0.8); }
                if (b < 0.4) foreach (string x in e.Rest) b = Math.Max(b, One(ask[i], x) * 0.4);
                if (b == 0) foreach (string x in e.Words) if (twins[i].Contains(x)) { b = 0.5; break; }
                if (b == 0) return 0; all += b;
            }
            double s = 600 * all / ask.Length; if (!named) return s; s += 60.0 * Math.Min(ask.Length, e.Words.Length) / Math.Max(1, e.Words.Length);
            if (e.Name == q || e.Name == core) return s + 500; double more = 0; if (Begins(e.Name, core)) more = 250; else if (Inside(e.Name, core)) more = 180;
            foreach (string m in e.Others) if (m == q || m == core) more = Math.Max(more, 330); else if (Begins(m, core)) more = Math.Max(more, 110); return s + more;
        }
        // Another word for the same thing: only when it really is the name, or a whole word in it.
        static double Same(List<KeyValuePair<string, double>> also, SetEntry e)
        {
            double b = 0; foreach (var a in also) { double s = e.Name == a.Key ? 560 : Inside(e.Name, a.Key) ? 400 + 80.0 * a.Key.Split(' ').Length / Math.Max(1, e.Words.Length) : e.Others.Contains(a.Key) ? 380 : 0; b = Math.Max(b, s * a.Value); } return b;
        }
        static bool Begins(string s, string with) { return s.StartsWith(with, StringComparison.Ordinal); }
        internal static bool Inside(string s, string word) { return (" " + s + " ").IndexOf(" " + word + " ", StringComparison.Ordinal) >= 0; }
        // How well one typed word fits one word: the same, its beginning, a part of a long (Dutch) word, or one typing mistake away.
        internal static double One(string w, string x)
        {
            if (w == x) return 1; if (w.Length >= 2 && Begins(x, w)) return 0.72 + 0.22 * w.Length / x.Length; if (w.Length >= 5 && x.IndexOf(w, StringComparison.Ordinal) > 0) return 0.5; if (w.Length < 4 || x.Length < 4) return 0;
            if (w.Length > x.Length && w.Length - x.Length <= 2 && Begins(w, x)) return 0.7;   // "borders" for "border"
            int slack = w.Length >= 8 ? 2 : 1; if (Off(w, x) <= slack) return w[0] == x[0] ? 0.6 : 0.45; return w[0] == x[0] && w.Length >= 5 && x.Length > w.Length + 1 && Off(w, x.Substring(0, w.Length)) <= 1 ? 0.45 : 0;
        }
        internal static int Off(string a, string b)   // how many letters differ, also counts two that changed places
        {
            if (Math.Abs(a.Length - b.Length) > 2) return 99; var d = new int[a.Length + 1, b.Length + 1]; for (int i = 0; i <= a.Length; i++) d[i, 0] = i; for (int j = 0; j <= b.Length; j++) d[0, j] = j;
            for (int i = 1; i <= a.Length; i++) for (int j = 1; j <= b.Length; j++) { int c = a[i - 1] == b[j - 1] ? 0 : 1; d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + c); if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1]) d[i, j] = Math.Min(d[i, j], d[i - 2, j - 2] + 1); } return d[a.Length, b.Length];
        }
    }

    // A place in the settings: a page, perhaps the page behind one of its rows, and perhaps one row to light up.
    class SetStop { public string Page, Part, Row; public double Y; public bool Known = true; public bool Same(SetStop o) { return o != null && Page == o.Page && Part == o.Part; } }

    // Where you have been, for the back and forward buttons.
    class SetTrail
    {
        readonly List<SetStop> l = new List<SetStop>(); int at = -1; const int Most = 60;
        public SetStop Now { get { return at < 0 ? null : l[at]; } } public bool CanBack { get { return at > 0; } } public bool CanForward { get { return at >= 0 && at < l.Count - 1; } } internal int Count { get { return l.Count; } }
        public void Visit(SetStop s) { if (s.Same(Now)) return; l.RemoveRange(at + 1, l.Count - at - 1); l.Add(s); if (l.Count > Most) l.RemoveAt(0); at = l.Count - 1; }
        public SetStop Move(int d) { if (at + d < 0 || at + d >= l.Count) return null; at += d; return l[at]; }
    }
}

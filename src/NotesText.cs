using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Halo
{
    // Everything about the text of a note that needs no window.
    static class NoteText
    {
        const string Ends = ".!?\u2026", Shuts = ")]}\"'\u201D\u2019\u00BB";
        // Short forms with a dot that do not end a sentence, English and Dutch.
        static readonly HashSet<string> brief = new HashSet<string>("dr mr mrs ms prof st jr sr vs no nr ca approx dept est fig vol ed inc ltd co dhr mevr mw drs ir ing bijv bv evt incl excl max min blz art afd tel jan feb mrt apr jun jul aug sep sept okt oct nov dec mon tue wed thu fri".Split(' '));

        // The sentence around a place in the text: from a up to, not including, b. Never across a line end.
        public static void Sentence(string t, int at, out int a, out int b)
        {
            t = t ?? ""; at = Math.Max(0, Math.Min(t.Length, at)); int from = at == 0 ? 0 : t.LastIndexOf('\n', at - 1) + 1, to = at < t.Length ? t.IndexOf('\n', at) : t.Length; if (to < 0) to = t.Length; if (to > from && t[to - 1] == '\r') to--; if (to < from) to = from;
            while (from < to && char.IsWhiteSpace(t[from])) from++; a = b = from;
            while (a < to) { b = End(t, a, to); int next = b; while (next < to && char.IsWhiteSpace(t[next])) next++; if (at < next || next >= to) break; a = next; }
            while (b > a && char.IsWhiteSpace(t[b - 1])) b--;
        }
        static int End(string t, int i, int to)
        {
            int start = i; for (; i < to; i++)
            {
                if (Ends.IndexOf(t[i]) < 0) continue; int k = i + 1; while (k < to && Ends.IndexOf(t[k]) >= 0) k++; bool one = k == i + 1 && t[i] == '.'; while (k < to && Shuts.IndexOf(t[k]) >= 0) k++; if (k >= to) return to; if (!char.IsWhiteSpace(t[k])) { i = k - 1; continue; }
                int n = k; while (n < to && char.IsWhiteSpace(t[n])) n++; if (n >= to) return to; if (char.IsLower(t[n]) || one && Brief(t, i, start)) { i = k - 1; continue; } return k;
            }
            return to;
        }
        static bool Brief(string t, int dot, int start)
        {
            int s = dot; while (s > start && !char.IsWhiteSpace(t[s - 1]) && t[s - 1] != '(') s--; string w = t.Substring(s, dot - s).ToLowerInvariant(); if (w == "") return false; if (w.Length == 1 && char.IsLetter(w[0])) return true; if (w.IndexOf('.') > 0 && w.Split('.').All(x => x.Length == 1)) return true; return brief.Contains(w) || s == start && w.Length <= 2 && w.All(char.IsDigit);   // "1. Buy milk"
        }

        // Every place where q stands, capitals or not. Places do not overlap.
        public static List<int> Matches(string t, string q, int most) { var l = new List<int>(); if (string.IsNullOrEmpty(q) || string.IsNullOrEmpty(t)) return l; for (int i = t.IndexOf(q, StringComparison.OrdinalIgnoreCase); i >= 0 && l.Count < most; i = t.IndexOf(q, i + q.Length, StringComparison.OrdinalIgnoreCase)) l.Add(i); return l; }
        public static int Nearest(List<int> l, int caret) { int i = l.BinarySearch(caret); if (i < 0) i = ~i; return l.Count == 0 ? -1 : i >= l.Count ? 0 : i; }   // the first one from the cursor on, else from the top

        // A file name made of the first line of a note.
        public static string FileName(string title) { var bad = new HashSet<char>("\\/:*?\"<>|"); string s = new string((title ?? "").Select(c => bad.Contains(c) || c < ' ' ? ' ' : c).ToArray()); s = string.Join(" ", s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)).Trim('.', ' '); if (s.Length > 60) s = s.Substring(0, 60).Trim('.', ' '); return s == "" ? "Note" : FileOps.BadName(s) == null ? s : "Note " + s; }

        // ---- spelling
        // Web addresses, file names, codes and short forms in capitals are no spelling mistakes.
        public static bool NoWord(string t, int start, int n)
        {
            if (n < 2 || start < 0 || start + n > t.Length) return true; string w = t.Substring(start, n); if (w.Any(char.IsDigit) || w.All(c => !char.IsLetter(c) || char.IsUpper(c)) && w.Length <= 6) return true;
            int a = start, b = start + n; while (a > 0 && !char.IsWhiteSpace(t[a - 1])) a--; while (b < t.Length && !char.IsWhiteSpace(t[b])) b++; string k = t.Substring(a, b - a); if (k.IndexOf('@') >= 0 || k.IndexOf('\\') >= 0 || k.IndexOf("://", StringComparison.Ordinal) >= 0 || k.IndexOf('_') >= 0 || k.StartsWith("www.", StringComparison.OrdinalIgnoreCase)) return true;
            for (int i = 1; i < k.Length - 1; i++) if (k[i] == '.' && char.IsLetterOrDigit(k[i - 1]) && char.IsLetterOrDigit(k[i + 1])) return true; return false;
        }
        // With several languages a word is only wrong when none of them knows it. Every item: start, length.
        public static List<int[]> Common(List<List<int[]>> all) { if (all.Count == 0) return new List<int[]>(); return all[0].Where(x => all.Skip(1).All(l => l.Any(y => y[0] < x[0] + x[1] && x[0] < y[0] + y[1]))).ToList(); }
        // From what somebody wants ("nl-BE") to what Windows has ("nl-NL").
        public static List<string> Fit(IEnumerable<string> want, IEnumerable<string> have, int most)
        {
            var h = have.ToList(); var l = new List<string>(); foreach (string w in want) { string p = (w ?? "").Split('-')[0], x = h.FirstOrDefault(y => y.Equals(w, StringComparison.OrdinalIgnoreCase)) ?? h.FirstOrDefault(y => p != "" && y.Split('-')[0].Equals(p, StringComparison.OrdinalIgnoreCase)); if (x != null && !l.Contains(x) && l.Count < most) l.Add(x); } return l;
        }
        public static string Language(string tag) { try { return CultureInfo.GetCultureInfo(tag).EnglishName; } catch (ArgumentException) { return tag; } }
    }
}

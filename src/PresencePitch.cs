using System; using System.Collections.Generic; using System.Linq;
namespace Halo
{
    // The last line on Discord: why somebody should try Halo. Fixed sentences that are true for everybody, so nothing about this PC or what happens on it.
    static class PresencePitch
    {
        internal static readonly string[] All = {
            "\U0001F525 Your desktop deserves it", "\U0001F381 Free, ready in minutes", "\U0001F440 Still on the old one?", "\U0001F446 Click, thank me later", "\U0001F4AB Give your PC a glow-up", "\U0001F6E1\uFE0F Easy to undo",
            "\U0001F3AE Mac looks, PC games", "\U0001F60D Friends will ask", "\U0001F512 No account, no ads", "\U0001F39B\uFE0F Change every corner", "\U0001F48E The Windows you wanted", "\U0001F60E Not your average desktop", "\U0001F303 Made to be stared at" };
        static readonly Random dice = new Random(); static readonly List<string> left = new List<string>(); static string last = "";
        // Each one once in a random order, then again in another order.
        internal static string Next() { if (left.Count == 0) { left.AddRange(All.OrderBy(x => dice.Next())); if (left[0] == last) { left.RemoveAt(0); left.Add(last); } } last = left[0]; left.RemoveAt(0); return last; }
        internal static void Check(Action<string, bool> ok)
        {
            left.Clear(); var seen = Enumerable.Range(0, All.Length).Select(i => Next()).ToList(); bool good = seen.Distinct().Count() == All.Length; string was = last; for (int i = 0; i < 300; i++) { string s = Next(); if (s == was) good = false; was = s; } ok("Discord, last line: each one once, never twice in a row", good); ok("Discord, last line: short enough", All.Concat(Presence.Usual).All(x => x.Length <= 28)); left.Clear();
        }
    }
}

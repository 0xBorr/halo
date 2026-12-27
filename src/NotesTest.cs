using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Halo
{
    static class NotesTest
    {
        class Paper : IInstallWindows   // an invented registry
        {
            public readonly Dictionary<string, Dictionary<string, object>> Keys = new Dictionary<string, Dictionary<string, object>>(StringComparer.OrdinalIgnoreCase);
            public object Get(string k, string n) { Dictionary<string, object> d; object o; return Keys.TryGetValue(k, out d) && d.TryGetValue(n, out o) ? o : null; }
            public void Set(string k, string n, object v) { for (string p = k; p != ""; p = p.IndexOf('\\') < 0 ? "" : p.Substring(0, p.LastIndexOf('\\'))) if (!Keys.ContainsKey(p)) Keys[p] = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase); Keys[k][n] = v; }
            public void Drop(string k, string n) { if (Keys.ContainsKey(k)) Keys[k].Remove(n); } public void DropTree(string k) { foreach (string x in Keys.Keys.Where(x => x.Equals(k, StringComparison.OrdinalIgnoreCase) || x.StartsWith(k + "\\", StringComparison.OrdinalIgnoreCase)).ToList()) Keys.Remove(x); }
            public bool Has(string k) { return Keys.ContainsKey(k); } public bool Empty(string k) { return Keys.ContainsKey(k) && Keys[k].Count == 0 && !Keys.Keys.Any(x => x.StartsWith(k + "\\", StringComparison.OrdinalIgnoreCase)); } public string Local { get { return ""; } } public string Menu { get { return ""; } }
            public void Link(string f, string t, string a, string s) { } public bool Stop(string e) { return true; } public void Start(string e, string a) { } public void Settled() { }
        }
        static void Checks(Dictionary<string, Action> all) { all["notes-check"] = Check; all["notes-look"] = Look; }
        static string Sentence(string t, string at) { int a, b; NoteText.Sentence(t, t.IndexOf(at, StringComparison.Ordinal), out a, out b); return t.Substring(a, b - a); }
        static void Check()
        {
            var o = new StringBuilder(); int bad = 0; Action<string, bool> ok = (n, r) => { if (!r) bad++; o.AppendLine((r ? "ok    " : "FAIL  ") + n); };
            const string t = "Hello there. How are you?  Fine!\r\nSecond line, with 3.5 litres and e.g. milk. Dr. Jansen said \u201CYes!\u201D and left... Then nothing"; ok("the sentence in the middle", Sentence(t, "are") == "How are you?" && Sentence(t, "Hello") == "Hello there." && Sentence(t, "Fine") == "Fine!"); ok("numbers and short forms do not end it", Sentence(t, "litres") == "Second line, with 3.5 litres and e.g. milk." && Sentence(t, "Jansen") == "Dr. Jansen said \u201CYes!\u201D and left..." && Sentence(t, "nothing") == "Then nothing"); ok("a list with numbers", Sentence("1. Buy milk\n2. Sleep", "milk") == "1. Buy milk" && Sentence("1. Buy milk\n2. Sleep", "Sleep") == "2. Sleep");
            bool safe = true; foreach (string s in new[] { "", "\n", "\r\n\r\n", " ", ".", "...", "a", t }) for (int i = -1; i <= s.Length + 1; i++) { int a, b; NoteText.Sentence(s, i, out a, out b); if (a < 0 || b < a || b > s.Length || s.Substring(a, b - a).Contains("\n")) safe = false; } ok("every place in every text", safe);
            ok("finding in a note", NoteText.Matches("Aa aA b", "aa", 9).SequenceEqual(new[] { 0, 3 }) && NoteText.Matches("aaaa", "aa", 9).Count == 2 && NoteText.Matches("a", "", 9).Count == 0 && NoteText.Nearest(new List<int> { 2, 8 }, 5) == 1 && NoteText.Nearest(new List<int> { 2, 8 }, 9) == 0 && NoteText.Nearest(new List<int>(), 0) == -1); ok("file names", NoteText.FileName("Plan: a/b?") == "Plan a b" && NoteText.FileName("...") == "Note" && NoteText.FileName("con") == "Note con" && NoteText.FileName(new string('x', 99)).Length == 60);
            Func<string, string, bool> skip = (x, w) => NoteText.NoWord(x, x.IndexOf(w, StringComparison.Ordinal), w.Length); ok("addresses, files and codes are no mistakes", skip("see www.exampel.com now", "exampel") && skip("mail a@exampel.nl", "exampel") && skip("open notez.txt", "notez") && skip("the NVMRE", "NVMRE") && skip("abc12x", "abc12x") && !skip("this is wrnog.", "wrnog") && !skip("wrnog, really", "wrnog"));
            var en = new List<int[]> { new[] { 0, 3 }, new[] { 4, 5 }, new[] { 10, 4 } }; var nl = new List<int[]> { new[] { 4, 5 }, new[] { 12, 6 } }; ok("two languages: wrong only when both say so", NoteText.Common(new List<List<int[]>> { en, nl }).Count == 2 && NoteText.Common(new List<List<int[]>> { en, new List<int[]>() }).Count == 0 && NoteText.Common(new List<List<int[]>>()).Count == 0); ok("languages: what Windows has", string.Join(",", NoteText.Fit(new[] { "nl-BE", "en-US", "xx-XX", "nl-NL" }, new[] { "en-GB", "en-US", "nl-NL" }, 4)) == "nl-NL,en-US" && NoteText.Fit(new[] { "" }, new[] { "en-GB" }, 4).Count == 0);
            string d = Path.Combine(App.outDir, "notes-find"); if (Directory.Exists(d)) Directory.Delete(d, true); bool folded = Config.Now.Notes.Folded; var app = new NotesApp(d); app.New(); app.Text = "One tree, two trees.\r\nNo Tree here."; string got = app.Seeks("tree", 1); ok("Ctrl+F: count and next: " + got, got == "2 of 3|14|tree" && app.Seeks("nothing", 0).StartsWith("Not found")); string txt = Path.Combine(App.outDir, "export.txt"); NotesApp.Export(txt, "caf\u00E9\r\n"); ok("saved as text", File.ReadAllText(txt, Encoding.UTF8) == "caf\u00E9\r\n"); Config.Now.Notes.Folded = folded;
            var reg = new Paper(); reg.Set(@"Software\Classes\.jpg\OpenWithProgids", "Other", ""); Func<string> all = () => string.Join("\n", reg.Keys.OrderBy(k => k.Key).Select(k => k.Key + ":" + string.Join(",", k.Value.Select(v => v.Key + "=" + v.Value)))); reg.Set(@"Software\RegisteredApplications", "Else", "x"); string was = all(); const string exe = "C:\\p\\Halo.exe"; ok("pictures are offered once", HaloKinds.Register(reg, HaloKinds.Pictures, exe) && !HaloKinds.Register(reg, HaloKinds.Pictures, exe)); ok("in the documented place", (string)reg.Get(@"Software\RegisteredApplications", "Halo Photos") == @"Software\Halo\PhotosCapabilities" && (string)reg.Get(@"Software\Halo\PhotosCapabilities\FileAssociations", ".jpg") == "HaloPhotos" && !reg.Keys.Keys.Any(k => k.Contains("UserChoice"))); HaloKinds.Forget(reg, exe); if (reg.Empty(@"Software\Halo")) reg.DropTree(@"Software\Halo"); ok("and nothing of it stays behind", all() == was);
            var done = new ManualResetEvent(false); string say = "no answer"; Spelling.Do(e => { try { say = e.Languages.Count + " languages"; var l = NoteText.Fit(new[] { "en-US" }, e.Languages, 1); if (l.Count == 1) { var x = e.Check("This is wrnog and this is right.", l); var y = e.Suggest("wrnog", l, 5); say += x.Count == 1 && x[0][0] == 8 && x[0][1] == 5 && y.Contains("wrong") ? ", English works" : ", FAILED"; } } finally { done.Set(); } }); done.WaitOne(15000); ok("the checker of Windows: " + say, !say.Contains("FAILED") && say != "no answer");
            o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); File.WriteAllText(Path.Combine(App.outDir, "notes-check.txt"), o.ToString());
        }
        static void Look()
        {
            string d = Path.Combine(App.outDir, "notes-look"); Directory.CreateDirectory(d); File.WriteAllText(Path.Combine(d, "a.txt"), "Shopping for the weekend\r\nMilk, bread and a few aples. Do not forget the milk for Sunday.\r\n\r\nAlso milk for the cat."); bool folded = Config.Now.Notes.Folded;
            foreach (bool f in new[] { false, true }) { Config.Now.Notes.Folded = f; var a = new NotesApp(d); var root = new Border { Width = f ? 520 : 820, Height = 560, Background = Ui.B(235, 20, 22, 29), Child = DeskWindow.Frame(a, null, null, null) }; System.Windows.Documents.TextElement.SetForeground(root, Ui.White); System.Windows.Documents.TextElement.SetFontFamily(root, Ui.Font); root.Measure(new Size(root.Width, 560)); root.Arrange(new Rect(0, 0, root.Width, 560)); root.UpdateLayout(); a.Seeks("milk", 1); App.Shoot(root, root.Width, 560, f ? "notes-folded" : "notes-find"); }
            Config.Now.Notes.Folded = folded; var s = Ui.Col(HaloKinds.Strip(HaloKinds.Text, () => { }), HaloKinds.Strip(HaloKinds.Pictures, () => { })); s.Margin = new Thickness(14); App.Shoot(new Border { Width = 620, Height = 160, Background = Ui.B(235, 20, 22, 29), Child = s }, 620, 160, "notes-offer");
        }
    }
}

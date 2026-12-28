using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Halo
{
    // A language of this user with its keyboards. A keyboard is written the way Windows does: "0413:00020409", language and layout.
    class KeyLang
    {
        public string Tag = ""; public List<string> Boards = new List<string>();
        public string Name { get { try { return CultureInfo.GetCultureInfo(Tag).EnglishName; } catch (CultureNotFoundException) { return Tag; } } }
        public KeyLang Copy() { return new KeyLang { Tag = Tag, Boards = Boards.ToList() }; }
    }
    class KeyBoardKind { public string Id = "", Name = ""; }   // Id: 00020409

    static class Keyboards
    {
        const string Profile = "HKCU\\Control Panel\\International\\User Profile", Root = "HKLM\\SYSTEM\\CurrentControlSet\\Control\\Keyboard Layouts";
        public static Func<List<KeyLang>> Read = Real; public static Func<List<KeyBoardKind>> Kinds = RealKinds; public static Func<List<KeyLang>, string> Write = RealWrite;
        internal static bool GoodTag(string s) { return s != null && Regex.IsMatch(s, "^[A-Za-z]{2,8}(-[A-Za-z0-9]{1,8}){0,4}\\z"); }
        internal static bool GoodBoard(string s) { return s != null && Regex.IsMatch(s, "^[0-9A-Fa-f]{4}:([0-9A-Fa-f]{8}|\\{[0-9A-Fa-f-]{36}\\}\\{[0-9A-Fa-f-]{36}\\})\\z"); }

        static List<KeyLang> Real()
        {
            var l = new List<KeyLang>(); var tags = SetSystem.Now.Get(Profile, "Languages") as string[]; if (tags == null) return l; foreach (string t in tags.Where(GoodTag))
            {
                var x = new KeyLang { Tag = t }; using (var k = SetSystem.Open(Profile + "\\" + t)) if (k != null) x.Boards = k.GetValueNames().Where(GoodBoard).Select(n => new { N = n, V = k.GetValue(n) }).Where(v => v.V is int && (int)v.V > 0).OrderBy(v => (int)v.V).Select(v => v.N).ToList(); l.Add(x);
            }
            return l;
        }
        static List<KeyBoardKind> RealKinds()
        {
            var l = new List<KeyBoardKind>(); using (var k = SetSystem.Open(Root)) if (k != null) foreach (string n in k.GetSubKeyNames()) if (Regex.IsMatch(n, "^[0-9A-Fa-f]{8}\\z") && n[0] != 'E' && n[0] != 'e') { string s = Name("0000:" + n); if (s != "") l.Add(new KeyBoardKind { Id = n, Name = s }); } return l.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        // In the language of this Windows. Halo has no names of its own for more than two hundred keyboards.
        public static string Name(string board)
        {
            string s = board.Substring(board.IndexOf(':') + 1); if (s[0] == '{')
            {
                string at = "\\SOFTWARE\\Microsoft\\CTF\\TIP\\" + s.Substring(0, 38) + "\\LanguageProfile\\0x0000" + board.Substring(0, 4).ToLowerInvariant() + "\\" + s.Substring(38); string own = SetSystem.Now.Get("HKLM" + at, "Description") as string; return Com.Words(SetSystem.Now.Get("HKLM" + at, "Display Description") as string, string.IsNullOrEmpty(own) || own[0] == '@' ? "Its own way of typing" : own);
            }
            string plain = SetSystem.Now.Get(Root + "\\" + s, "Layout Text") as string ?? ""; return Com.Words(SetSystem.Now.Get(Root + "\\" + s, "Layout Display Name") as string, plain == "" ? "Keyboard " + s : plain);
        }
        // The keyboard for a language: "0413:00020409". null when the language has no number of its own; Windows then picks the keyboard.
        internal static string Board(string tag, string kind) { try { int n = CultureInfo.GetCultureInfo(tag).LCID; return n == 0x1000 || n == 0x7F || n > 0xFFFF ? null : n.ToString("X4") + ":" + kind.ToUpperInvariant(); } catch (CultureNotFoundException) { return null; } }
        internal static List<string> Tags() { return CultureInfo.GetCultures(CultureTypes.SpecificCultures).Where(c => c.LCID != 0x1000 && c.LCID != 0x7F && GoodTag(c.Name)).OrderBy(c => c.EnglishName, StringComparer.OrdinalIgnoreCase).Select(c => c.Name).Distinct().ToList(); }

        // ---- changing. Windows' own command for this (Set-WinUserLanguageList); the list arrives as data, checked first.
        internal static string Pack(List<KeyLang> l) { if (l.Count == 0 || l.Any(x => !GoodTag(x.Tag) || !x.Boards.All(GoodBoard))) return null; return string.Join(";", l.Select(x => x.Tag + "|" + string.Join(",", x.Boards))); }
        internal const string Script = "$ErrorActionPreference='Stop'; try { $old=Get-WinUserLanguageList; $new=New-Object 'System.Collections.Generic.List[Microsoft.InternationalSettings.Commands.WinUserLanguage]'; foreach ($line in $env:HALO_LIST.Split(';')) { $part=$line.Split('|'); $x=$null; foreach ($o in $old) { if ($o.LanguageTag -eq $part[0]) { $x=$o } }; if (-not $x) { $x=(New-WinUserLanguageList $part[0])[0] }; if ($part[1]) { $x.InputMethodTips.Clear(); foreach ($t in $part[1].Split(',')) { $x.InputMethodTips.Add($t) } }; $new.Add($x) }; Set-WinUserLanguageList -LanguageList $new -Force; exit 0 } catch { [Console]::Error.WriteLine($_.Exception.Message); exit 1 }";
        static string RealWrite(List<KeyLang> l)   // null = done
        {
            if (App.Preview) return "Not in a preview"; string s = Pack(l), said; if (s == null) return "Halo does not know one of these"; int r = PageAdmin.Script(Script, new Dictionary<string, string> { { "HALO_LIST", s } }, 60000, out said); if (r == 0) return null; Log.Write("languages: " + r + " " + said.Trim()); return "Windows did not take this over";
        }
        internal static bool Move(List<KeyLang> l, int at, int by) { int to = at + by; if (at < 0 || at >= l.Count || to < 0 || to >= l.Count) return false; KeyLang x = l[at]; l.RemoveAt(at); l.Insert(to, x); return true; }
    }

    static partial class SetPages
    {
        public static void KeyboardPage(SetPage p)
        {
            p.Section("Yours"); var top = p.Card(new SetLine("\uE765", "Switch while you type", "Win + Space. The first one below is used when you sign in", null) { Key = "Keyboards" }); var cards = new StackPanel(); p.Children.Add(cards); var add = p.Card(); p.Wait(add, 2); List<KeyLang> now = null; bool busy = false; Action draw = null; string pick = null; List<KeyBoardKind> kinds = null; var note = Ui.T("", 12.5, Ui.Dim, false).At(4, 0, 0, 10); note.Visibility = Visibility.Collapsed; p.Children.Add(note);
            Action<List<KeyLang>> put = want =>
            {
                if (busy) return; busy = true; note.Text = "Windows is changing the list\u2026"; note.Visibility = Visibility.Visible; cards.Opacity = 0.5; string no = null; List<KeyLang> after = null; Work(p, () => { no = "Windows did not take this over"; no = Keyboards.Write(want); after = Keyboards.Read(); }, () => { busy = false; note.Visibility = Visibility.Collapsed; cards.Opacity = 1; if (after != null && after.Count > 0) now = after; if (no != null) Says(p, "Nothing was changed", no + ". The page of Windows can do the same: Time and language, Language and region."); draw(); });
            };
            Func<List<KeyLang>> copy = () => now.Select(x => x.Copy()).ToList(); Func<string, string, Action, bool, SetTap> key = (g, tip, go, on) => { var t = SetTap.Glyph(g, tip, go, 12); t.Opacity = on ? 1 : 0.25; t.IsHitTestVisible = on; return t; };
            draw = delegate
            {
                p.Lines.RemoveAll(x => x.Parent != null && ((FrameworkElement)x.Parent).Parent is Border && cards.Children.Contains((Border)((FrameworkElement)x.Parent).Parent)); cards.Children.Clear(); if (now == null) return; if (now.Count == 0) { cards.Children.Add(Holder(p, new UIElement[] { new SetLine("\uE774", "Windows did not say which languages there are", null, null) })); }
                for (int i = 0; i < now.Count; i++)
                {
                    int at = i; KeyLang x = now[i]; var rows = new List<UIElement> { new SetLine("\uE774", x.Name, i == 0 ? "First. Websites and apps look at this one" : null, Ui.Row(key("\uE70E", "Up", () => { var w = copy(); if (Keyboards.Move(w, at, -1)) { if (at == 1) p.View.Ask("Make " + x.Name + " the first language?", SetPaint.Wrap("Websites and apps then show themselves in it when they can. Some parts of Windows may follow after you sign in again.", 12.5, Ui.Dim, false), "Make it first", "Cancel", false, () => put(w), null); else put(w); } }, i > 0), key("\uE70D", "Down", () => { var w = copy(); if (Keyboards.Move(w, at, 1)) put(w); }, i < now.Count - 1), key("\uE74D", "Remove this language", () => p.View.Ask("Remove " + x.Name + "?", SetPaint.Wrap("Its keyboards go too. You can add it again later.", 12.5, Ui.Dim, false), "Remove", "Cancel", true, () => { var w = copy(); w.RemoveAt(at); put(w); }, null), now.Count > 1))) };
                    for (int n = 0; n < x.Boards.Count; n++) { int b = n; string id = x.Boards[n]; var line = new SetLine(null, Keyboards.Name(id), n == 0 && x.Boards.Count > 1 ? "Used first" : null, Ui.Row(key("\uE70E", "Up", () => { var w = copy(); w[at].Boards.RemoveAt(b); w[at].Boards.Insert(b - 1, id); put(w); }, n > 0), key("\uE74D", "Remove this keyboard", () => { var w = copy(); w[at].Boards.RemoveAt(b); put(w); }, x.Boards.Count > 1))) { MinHeight = 44 }; rows.Add(new Border { Child = line, Padding = new Thickness(36, 0, 0, 0) }); }
                    rows.Add(new SetLine("\uE710", "Add a keyboard to " + x.Name, null, SetPaint.Icon(pick == x.Tag ? "\uE70E" : "\uE70D", 10, SetPaint.Soft)) { MinHeight = 42, Tap = () => { pick = pick == x.Tag ? null : x.Tag; draw(); } }); var card = Holder(p, rows); cards.Children.Add(card);
                    if (pick == x.Tag) { var choose = Holder(p, new UIElement[0]); cards.Children.Add(choose); p.Wait(choose, 3); Action fill = () => { string low; try { low = CultureInfo.GetCultureInfo(x.Tag).LCID.ToString("X4"); } catch (CultureNotFoundException) { low = "?"; } var good = kinds.Where(k => !x.Boards.Any(b => b.EndsWith(":" + k.Id, StringComparison.OrdinalIgnoreCase))).OrderBy(k => k.Id.EndsWith(low, StringComparison.OrdinalIgnoreCase) ? 0 : k.Id == "00020409" ? 1 : k.Id == "00000409" ? 2 : 3).ToList(); Many(p, choose, new SetLine("\uE765", "Which keyboard?", "The usual ones first", null) { Tag = "\uE765" }, "Find a keyboard", good.Select(k => Item(k.Name, () => { string id = Keyboards.Board(x.Tag, k.Id); return new SetLine(null, k.Name, null, id == null ? null : SetTap.Button("Add", () => { var w = copy(); w.Find(y => y.Tag == x.Tag).Boards.Add(id); pick = null; put(w); }, 0)) { MinHeight = 42 }; })).ToList(), 6, "No keyboards"); }; if (kinds != null) fill(); else p.Load(Keyboards.Kinds, l => { kinds = l; if (choose.Parent != null) fill(); }); }
                }
            };
            p.Load(() => { try { return Keyboards.Read(); } catch (Exception e) { Log.Write("languages: " + e.Message); return new List<KeyLang>(); } }, l => { now = l; draw(); });
            Get(p, add, "Add a language", Keyboards.Tags, tags => Many(p, add, new SetLine("\uE710", "Add a language", "To type in, with the keyboard that goes with it. Windows\u2019 own texts stay as they are", null) { Tag = "\uE710" }, "Find a language", tags.Select(t => { string tag = t, name = new KeyLang { Tag = t }.Name; return Item(name, () => new SetLine(null, name, null, now != null && now.Exists(x => x.Tag.Equals(tag, StringComparison.OrdinalIgnoreCase)) ? (FrameworkElement)Ui.T("You have this", 12.5, Ui.Dim, false) : SetTap.Button("Add", () => { if (now == null || now.Count == 0 || now.Exists(x => x.Tag.Equals(tag, StringComparison.OrdinalIgnoreCase))) return; var w = copy(); w.Add(new KeyLang { Tag = tag }); put(w); }, 0)) { MinHeight = 42 }); }).ToList(), 4, "No languages"));
            p.Card(Outside("\uE774", "Windows itself in another language", "Windows downloads that, on its own page", "ms-settings:regionlanguage"));
        }
        // A card that stands inside something else than the page itself.
        static Border Holder(SetPage p, IEnumerable<UIElement> rows) { var c = p.Card(rows.ToArray()); p.Children.Remove(c); return c; }
    }
}

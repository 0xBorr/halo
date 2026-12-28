using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Edge = System.Windows.Controls.Dock;
using K = System.Windows.Input.Key;

namespace Halo
{
    class RegNode { public string Path, Name; public int Depth; public bool Open, More, Asked; public List<RegNode> Kids; }

    // The registry editor: a tree, the values of one key, an address line, search, and Undo for every change.
    class RegApp : ToolApp
    {
        readonly List<RegNode> roots; readonly ToolList tree = new ToolList(new ToolCol("", 1)) { Tree = true, High = 28 }, values = new ToolList(new ToolCol("Name", 2), new ToolCol("Kind", 128) { Least = 420 }, new ToolCol("Value", 3)) { CanSort = true, High = 32 }, hits = new ToolList(new ToolCol("Found", 3), new ToolCol("Value", 2) { Least = 460 }) { High = 32 };
        readonly SetField address; readonly SetTap undo; readonly Border strip, found; readonly Grid main = new Grid(); readonly TextBlock stripText, count, looking; readonly SetTap stop, stripGo; string at = "HKEY_CURRENT_USER"; List<RegVal> now = new List<RegVal>(); int turn; RegSearch search; bool below;
        public RegApp()
        {
            Hint = "Search, then Enter"; roots = RegText.Roots.Select(r => new RegNode { Path = r, Name = r, More = true }).ToList(); address = new SetField("", "Address of a key", "\uE74C", null, false); address.Box.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == K.Enter) { e.Handled = true; Go(address.Box.Text); } else if (e.Key == K.Escape) { e.Handled = true; address.Box.Text = at; tree.Focus(); } };
            undo = SetTap.Glyph("\uE7A7", "Undo the last change (Ctrl+Z)", Undo, 14); undo.Opacity = 0.4; var add = SetTap.Glyph("\uE710", "New key or value", () => New(), 13); var more = SetTap.Button("File", File1, 0); more.ToolTip = SetPaint.Tip("Import, export and earlier versions"); var right = Ui.Row(add, undo, more).At(8, 0, 0, 0); more.Margin = new Thickness(6, 0, 0, 0); var bar = new DockPanel { Margin = new Thickness(14, 2, 14, 10) }; DockPanel.SetDock(right, Edge.Right); bar.Children.Add(right); bar.Children.Add(address);
            stripText = SetPaint.Wrap("", 12.5, null, false); stripGo = SetTap.Button("Open as administrator", () => View.AsAdmin("registry"), 1); stripGo.Margin = new Thickness(14, 0, 0, 0); var sd = new DockPanel(); DockPanel.SetDock(stripGo, Edge.Right); sd.Children.Add(stripGo); sd.Children.Add(stripText); strip = Card(sd); strip.Padding = new Thickness(14, 8, 10, 8); strip.Margin = new Thickness(14, 0, 14, 10); strip.Visibility = Visibility.Collapsed;
            var side = new ColumnDefinition { Width = new GridLength(300), MinWidth = 120 }; main.ColumnDefinitions.Add(side); main.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(9) }); main.ColumnDefinitions.Add(new ColumnDefinition()); var grip = new Border { Background = Ui.Clear, Cursor = Cursors.SizeWE, Child = new Border { Width = 1, Background = SetPaint.Hair, HorizontalAlignment = HorizontalAlignment.Center } }; double x0 = 0, w0 = 0;
            grip.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; grip.CaptureMouse(); x0 = e.GetPosition(main).X; w0 = side.ActualWidth; }; grip.MouseMove += delegate(object s, MouseEventArgs e) { if (grip.IsMouseCaptured) side.Width = new GridLength(Ui.Clamp(w0 + e.GetPosition(main).X - x0, 120, Math.Max(130, main.ActualWidth - 220))); }; grip.MouseLeftButtonUp += delegate { grip.ReleaseMouseCapture(); };
            Grid.SetColumn(grip, 1); Grid.SetColumn(values, 2); main.Children.Add(tree); main.Children.Add(grip); main.Children.Add(values); main.SizeChanged += delegate { double most = Math.Max(120, main.ActualWidth - 220); if (side.Width.Value > most) side.Width = new GridLength(most); };
            looking = Ui.T("", 12.5, SetPaint.Quiet, false); stop = SetTap.Button("Stop", StopSearch, 0); var backTo = SetTap.Button("Back to the keys", () => { View.Field.Box.Text = ""; Browse(); }, 0); backTo.Margin = new Thickness(8, 0, 0, 0); var where = new SetPick(new[] { "Everywhere", "In this key" }, 0, i => { below = i == 1; if (View.Field.Box.Text.Trim() != "") Begin(); }) { Margin = new Thickness(0, 0, 8, 0) };
            var fr = Ui.Row(where, stop, backTo); var fd = new DockPanel { Margin = new Thickness(16, 4, 14, 8) }; DockPanel.SetDock(fr, Edge.Right); fd.Children.Add(fr); fd.Children.Add(looking); found = new Border { Child = Dock3(fd, null, hits), Visibility = Visibility.Collapsed };
            count = Ui.T("", 12, Ui.Dim, false).At(16, 6, 16, 8); var hold = new Grid(); hold.Children.Add(main); hold.Children.Add(found); Body = Dock3(Ui.Col(bar, strip), count, hold);
            tree.Folded = r => Fold((RegNode)r.Tag); tree.Chosen = r => { if (r != null) Look(((RegNode)r.Tag).Path); }; tree.Menu = r => { if (r != null) KeyMenu((RegNode)r.Tag); }; tree.Keys = (k, r) => { if (r == null) return false; if (k == K.Delete) { DropKey(at); return true; } if (k == K.F2) { RenameKey(at); return true; } return false; };
            values.Opened = r => Edit((RegVal)r.Tag); values.Menu = r => ValueMenu(r == null ? null : (RegVal)r.Tag); values.Keys = (k, r) => { if (r == null) return false; if (k == K.Delete) { DropValue((RegVal)r.Tag); return true; } if (k == K.F2) { RenameValue((RegVal)r.Tag); return true; } return false; };
            hits.Opened = r => { var f = (RegFound)r.Tag; Browse(); Reach(f.Key, f.IsKey ? null : f.Name); }; hits.Menu = r => { if (r == null) return; var f = (RegFound)r.Tag; Pop(new MenuEntry("\uE8A7", "Go to this key", "Enter", () => hits.Opened(r)), new MenuEntry("\uE8C8", "Copy the address", null, () => Copy(f.Key))); };
        }
        public override string Place { get { return at; } }
        public override void Start() { Flat(); Reach(at, null); tree.Focus(); }
        public override void Stop() { StopSearch(); }
        public override void Go(string part) { string p = RegText.Path(part); if (p == "") { View.Say("That is not an address of the registry. It begins with HKEY_, for example HKEY_CURRENT_USER\\Software.", true); return; } Browse(); Reach(p, null); }
        public override bool Key(Key k, ModifierKeys m)
        {
            if (k == K.Enter && View.Field.Box.IsKeyboardFocused) { Begin(); return true; } if (k == K.F5) { Again(at); return true; } bool box = Keyboard.FocusedElement is TextBox; if (m == ModifierKeys.Control && k == K.Z && !box) { Undo(); return true; } if (m == ModifierKeys.Control && k == K.L || m == ModifierKeys.Alt && k == K.D) { address.Box.Focus(); address.Box.SelectAll(); return true; }
            if (m == ModifierKeys.Control && k == K.C && !box) { if (values.IsKeyboardFocused && values.Row != null) { var v = (RegVal)values.Row.Tag; Copy(RegText.Show(v.Type, v.Data)); } else Copy(at); return true; } if (k == K.Escape && found.Visibility == Visibility.Visible) { View.Field.Box.Text = ""; Browse(); return true; } return false;
        }
        static void Pop(params MenuEntry[] l) { POINT p; N.GetCursorPos(out p); HaloMenu.Show(p.X, p.Y, l.ToList()); }
        void Copy(string s) { try { Clipboard.SetText(s); View.Say("Copied.", false); } catch (COMException) { View.Say("Another program is using the clipboard. Try again.", true); } }

        // ---- the tree
        void Flat()
        {
            var l = new List<ToolRow>(); Action<RegNode> add = null; add = n => { l.Add(new ToolRow(n.Path, n, n.Name) { Depth = n.Depth, Fold = !n.More ? 0 : n.Open ? 2 : 1, Glyph = n.Open ? "\uE838" : "\uE8B7", Mark = n.Depth == 0 ? SetPaint.Accent : null }); if (n.Open && n.Kids != null) foreach (RegNode k in n.Kids) add(k); }; foreach (RegNode r in roots) add(r); tree.Show(l, true);
        }
        static List<RegNode> Below(string p, int depth) { return Hive.Keys(p).OrderBy(k => k, StringComparer.CurrentCultureIgnoreCase).Select(k => new RegNode { Path = p + "\\" + k, Name = k, Depth = depth + 1, More = Hive.HasKeys(p + "\\" + k) }).ToList(); }
        void Fold(RegNode n)
        {
            if (n.Open) { n.Open = false; Flat(); if (RegText.Under(at, n.Path) && at != n.Path) { tree.Pick(n.Path, true); } return; } if (n.Kids != null) { n.Open = true; Flat(); return; } if (n.Asked) return; n.Asked = true;
            View.Load("Reading\u2026", () => Below(n.Path, n.Depth), k => { n.Asked = false; n.Kids = k; n.More = k.Count > 0; n.Open = true; Flat(); }, e => { n.Asked = false; View.Say(e is RegDenied ? "Windows does not let you look in here." : "This key cannot be read: " + e.Message, true); });
        }
        RegNode Node(string p) { RegNode n = null; List<RegNode> l = roots; foreach (string part in p.Split('\\')) { n = l == null ? null : l.Find(x => x.Name.Equals(part, StringComparison.OrdinalIgnoreCase)); if (n == null) return null; l = n.Kids; } return n; }
        class Trail { public string End; public Dictionary<string, List<RegNode>> Kids = new Dictionary<string, List<RegNode>>(StringComparer.OrdinalIgnoreCase); }
        // Opens the way to a key. When it is not there, as far as it goes. value: also chooses that value.
        void Reach(string want, string value)
        {
            View.Load("Reading\u2026", () =>
            {
                string end = want; while (RegText.Parent(end) != "" && !Hive.Exists(end)) end = RegText.Parent(end); var t = new Trail(); string[] parts = end.Split('\\'); string p = parts[0]; for (int i = 0; i < parts.Length; i++)
                {
                    if (i > 0) { List<RegNode> k = t.Kids.ContainsKey(p) ? t.Kids[p] : null; RegNode n = k == null ? null : k.Find(x => x.Name.Equals(parts[i], StringComparison.OrdinalIgnoreCase)); if (n == null) break; p = n.Path; } if (i < parts.Length - 1) try { t.Kids[p] = Below(p, i); } catch (RegDenied) { break; }
                }
                t.End = p; return t;
            }, t =>
            {
                string p = ""; foreach (string part in t.End.Split('\\')) { p = p == "" ? part : p + "\\" + part; RegNode n = Node(p); if (n == null) break; List<RegNode> k; if (p != t.End && t.Kids.TryGetValue(p, out k)) { if (n.Kids != null) foreach (RegNode x in k) { RegNode was = n.Kids.Find(y => y.Name == x.Name); if (was != null) { x.Kids = was.Kids; x.Open = was.Open; } } n.Kids = k; n.More = k.Count > 0; n.Open = true; } }
                Flat(); tree.Pick(t.End, false); tree.Bring(t.End, true); Look(t.End, value); if (!t.End.Equals(want, StringComparison.OrdinalIgnoreCase)) View.Say("That key is not there. This is as far as it goes.", true);
            });
        }
        // Reads one key again after a change, and what stands below it when it is open.
        void Again(string p)
        {
            RegNode n = Node(p); if (n == null) { Reach(p, null); return; } View.Load(null, () => Below(p, n.Depth), k => { if (n.Kids != null) foreach (RegNode x in k) { RegNode was = n.Kids.Find(y => y.Name == x.Name); if (was != null) { x.Kids = was.Kids; x.Open = was.Open; } } n.Kids = k; n.More = k.Count > 0; if (!n.More) n.Open = false; Flat(); if (!Hive.Exists(at)) Reach(at, null); }, e => Reach(RegText.Parent(p) == "" ? p : RegText.Parent(p), null)); Look(at);
        }

        // ---- the values
        void Look(string p) { Look(p, null); }
        class Seen { public List<RegVal> L; public bool Write; public string Who = ""; }
        void Look(string p, string value)
        {
            at = p; address.Box.Text = p; int me = ++turn; View.Load(null, () => new Seen { L = Hive.Values(p), Write = Hive.CanWrite(p), Who = Tools.Admin ? RegWho.Other() : "" }, s =>
            {
                if (me != turn) return; now = s.L; if (!now.Exists(v => v.Name == "")) now.Insert(0, null); var rows = now.Select(v => v == null ? new ToolRow("=", new RegVal { Type = RegText.SZ, Data = null }, "(Default)", "REG_SZ", "(not set)") { Faint = true, Glyph = "\uE8D2" } : new ToolRow("=" + v.Name, v, v.Name == "" ? "(Default)" : v.Name, RegText.Kind(v.Type), RegText.Show(v.Type, v.Data)) { Glyph = v.Type == RegText.SZ || v.Type == RegText.EXPAND || v.Type == RegText.MULTI ? "\uE8D2" : "\uE8EF" }).OrderBy(r => r.Key, StringComparer.CurrentCultureIgnoreCase).ToList();
                now.RemoveAll(v => v == null); values.Empty = ""; values.Show(rows, false); if (value != null) { values.Pick("=" + value, false); values.Bring("=" + value, true); } count.Text = now.Count + (now.Count == 1 ? " value" : " values");
                strip.Visibility = s.Write && s.Who == "" ? Visibility.Collapsed : Visibility.Visible; stripGo.Visibility = s.Write || Tools.Admin ? Visibility.Collapsed : Visibility.Visible; stripText.Text = !s.Write ? (Tools.Admin ? "You can look here. Windows keeps this key for itself, also from administrators." : "You can look here. Changing this part needs an administrator.") : "HKEY_CURRENT_USER here belongs to " + s.Who + ", the account that gave permission, not to yours.";
            }, e => { if (me != turn) return; now = new List<RegVal>(); values.Empty = e is RegDenied ? "Windows does not let you look in this key" : "This key cannot be read"; values.Show(new List<ToolRow>(), false); count.Text = ""; strip.Visibility = Tools.Admin || !(e is RegDenied) ? Visibility.Collapsed : Visibility.Visible; stripGo.Visibility = Visibility.Visible; stripText.Text = "Looking here needs an administrator."; });
        }

        // ---- menus
        void New() { Pop(Adds().ToArray()); }
        List<MenuEntry> Adds()
        {
            return new List<MenuEntry> { new MenuEntry("\uE8B7", "Key", null, NewKey), MenuEntry.Rule, new MenuEntry("\uE8D2", "Text", "REG_SZ", () => Make(RegText.SZ)), new MenuEntry("\uE8D2", "Text with %names%", "REG_EXPAND_SZ", () => Make(RegText.EXPAND)), new MenuEntry("\uE8D2", "Several lines", "REG_MULTI_SZ", () => Make(RegText.MULTI)), new MenuEntry("\uE8EF", "Number, 32 bits", "REG_DWORD", () => Make(RegText.DWORD)), new MenuEntry("\uE8EF", "Number, 64 bits", "REG_QWORD", () => Make(RegText.QWORD)), new MenuEntry("\uE8EF", "Bytes", "REG_BINARY", () => Make(RegText.BINARY)) };
        }
        void KeyMenu(RegNode n)
        {
            string p = n.Path; bool top = n.Depth == 0; Pop(new MenuEntry("\uE710", "New", null, null) { Sub = Adds() }, MenuEntry.Rule, new MenuEntry("\uE8AC", "Rename", "F2", () => RenameKey(p)) { Off = top }, new MenuEntry("\uE74D", "Delete", "Del", () => DropKey(p)) { Off = top, Danger = true }, MenuEntry.Rule, new MenuEntry("\uE8C8", "Copy the address", "Ctrl+C", () => Copy(p)), new MenuEntry("\uE74E", "Export", null, () => Export(p)), new MenuEntry("\uE721", "Search in this key", "Ctrl+F", () => { below = true; View.Field.Box.Focus(); }), new MenuEntry("\uE72C", "Read again", "F5", () => Again(p)));
        }
        void ValueMenu(RegVal v)
        {
            if (v == null) { New(); return; } bool none = v.Data == null; Pop(new MenuEntry("\uE70F", "Change", "Enter", () => Edit(v)), new MenuEntry("\uE8AC", "Rename", "F2", () => RenameValue(v)) { Off = v.Name == "" }, new MenuEntry("\uE74D", v.Name == "" ? "Clear" : "Delete", "Del", () => DropValue(v)) { Danger = true, Off = none }, MenuEntry.Rule, new MenuEntry("\uE8C8", "Copy the name", null, () => Copy(v.Name)) { Off = v.Name == "" }, new MenuEntry("\uE8C8", "Copy the value", "Ctrl+C", () => Copy(RegText.Show(v.Type, v.Data))) { Off = none }, MenuEntry.Rule, new MenuEntry("\uE710", "New", null, null) { Sub = Adds() });
        }
        void File1() { Pop(new MenuEntry("\uE8B5", "Import a .reg file", null, Import), new MenuEntry("\uE74E", "Export this key", null, () => Export(at)), MenuEntry.Rule, new MenuEntry("\uE81C", "Earlier versions", null, Earlier)); }

        // ---- changing. Everything comes past here.
        void Do(string what, List<RegOp> ops, List<RegOp> reverse, string again, string then)
        {
            View.Load("Changing\u2026", () => RegSafe.Do(what, ops, reverse, true), r =>
            {
                Buttons(); if (then != null && r.Bad == null) { RegNode up = Node(RegText.Parent(then)); if (up != null) up.Kids = null; Reach(then, null); } else Again(again ?? at);
                if (r.Bad == null) View.Say(what + ". How it was is kept.", false, "Undo", Undo); else if (r.Admin && !Tools.Admin) View.Say(r.Bad + " An administrator may.", true, "Open as administrator", () => View.AsAdmin("registry")); else View.Say(r.Bad, true, r.Back == null ? null : "Undo", Undo);
            });
        }
        void Buttons() { undo.Opacity = RegSafe.Past.Count > 0 ? 1 : 0.4; }
        void Undo()
        {
            if (RegSafe.Past.Count == 0) { View.Say("Nothing to undo here. Older changes are under File, Earlier versions.", false); return; } RegBack b = RegSafe.Past.Peek(); View.Load("Putting it back\u2026", () => RegSafe.Back(b), r => { if (r.Bad == null) { if (RegSafe.Past.Count > 0 && RegSafe.Past.Peek() == b) RegSafe.Past.Pop(); View.Say("Put back: " + b.What, false); } else View.Say(r.Bad, true); Buttons(); foreach (RegNode n in roots) if (RegText.Under(at, n.Path)) Shake(n); Reach(at, null); });
        }
        void Shake(RegNode n) { if (n.Kids == null) return; if (!n.Open) { n.Kids = null; return; } foreach (RegNode k in n.Kids) Shake(k); }   // closed keys are read again when they open
        static StackPanel Fields(params UIElement[] l) { var p = new StackPanel(); foreach (UIElement e in l) { var f = e as FrameworkElement; if (f != null && p.Children.Count > 0) f.Margin = new Thickness(0, 8, 0, 0); p.Children.Add(e); } return p; }
        void Name1(string title, string old, string yes, Func<string, string> go) { var f = new SetField(old, "Name", null, null, false); View.Ask(title, Fields(f), yes, false, () => go(f.Box.Text)); }

        void NewKey()
        {
            string p = at; Name1("New key in " + RegText.Last(p), "", "Make", n => { n = n.Trim(); string bad = RegText.BadKey(n); if (bad != null) return bad; if (Hive.Exists(p + "\\" + n)) return "There is already a key with that name."; Do("Made the key " + n, new List<RegOp> { RegOp.Of(RegDo.MakeKey, p + "\\" + n, null) }, null, null, p + "\\" + n); return null; });
        }
        void RenameKey(string p)
        {
            if (p.IndexOf('\\') < 0) return; string old = RegText.Last(p), up = RegText.Parent(p); bool heavy; string risk = RegText.Risk(p, null, true, out heavy); Action ask = () => Name1("Rename " + old, old, "Rename", n => { n = n.Trim(); string bad = RegText.BadKey(n); if (bad != null) return bad; if (n == old) return null; if (!n.Equals(old, StringComparison.OrdinalIgnoreCase) && Hive.Exists(up + "\\" + n)) return "There is already a key with that name."; Do("Renamed the key " + old, new List<RegOp> { new RegOp { Do = RegDo.Rename, Key = p, Name = n } }, new List<RegOp> { new RegOp { Do = RegDo.Rename, Key = up + "\\" + n, Name = old } }, null, up + "\\" + n); return null; });
            if (heavy) View.Warn("Rename " + old + "?", risk, "Go on", true, () => { View.Dispatcher.BeginInvoke(ask); return null; }); else ask();
        }
        void DropKey(string p)
        {
            if (p.IndexOf('\\') < 0) return; string name = RegText.Last(p); View.Load("Counting\u2026", () => Hive.Count(p, 20000), n => { bool heavy; string risk = RegText.Risk(p, null, true, out heavy); View.Warn("Delete the key " + name + "?", (n == 0 ? "Everything in it goes." : (n >= 20000 ? "More than 20,000" : n.ToString("N0")) + (n == 1 ? " key" : " keys") + " below it go too.") + (risk == "" ? "" : " " + risk) + "\n\nHalo first keeps a copy, so Undo brings it back. Only special permissions on it do not come back.", "Delete", heavy, () => { Do("Deleted the key " + name, new List<RegOp> { RegOp.Of(RegDo.DropKey, p, null) }, null, RegText.Parent(p), null); at = RegText.Parent(p); tree.Pick(at, false); return null; }); });
        }
        void DropValue(RegVal v)
        {
            if (v.Data == null) return; string p = at, n = v.Name == "" ? "(Default)" : v.Name; bool heavy; string risk = RegText.Risk(p, v.Name, true, out heavy); View.Warn("Delete " + n + "?", (risk == "" ? "" : risk + " ") + "Halo first keeps a copy, so Undo brings it back.", "Delete", heavy, () => { Do("Deleted " + n, new List<RegOp> { RegOp.Of(RegDo.Drop, p, v.Name) }, null, null, null); return null; });
        }
        void RenameValue(RegVal v)
        {
            if (v.Name == "" || v.Data == null) return; string p = at, old = v.Name; Name1("Rename " + old, old, "Rename", n => { if (n == old) return null; string bad = n == "" ? "Give it a name." : RegText.BadName(n); if (bad != null) return bad; if (n.Equals(old, StringComparison.OrdinalIgnoreCase)) return "Only big and small letters differ. Windows sees that as the same name."; if (now.Exists(x => x.Name.Equals(n, StringComparison.OrdinalIgnoreCase))) return "There is already a value with that name."; Do("Renamed " + old, new List<RegOp> { new RegOp { Do = RegDo.Set, Key = p, Name = n, Type = v.Type, Data = v.Data }, RegOp.Of(RegDo.Drop, p, old) }, null, null, null); return null; });
        }

        // ---- the editor for one value
        void Make(uint type) { Editor(type, null); } void Edit(RegVal v) { Editor(v.Type, v); }
        static TextBox Big(string s, double high, bool code) { return new TextBox { Text = s, AcceptsReturn = true, TextWrapping = code ? TextWrapping.Wrap : TextWrapping.NoWrap, Height = high, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = code ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto, Background = SetPaint.Well, BorderThickness = new Thickness(0), Padding = new Thickness(8, 6, 8, 6), Foreground = Ui.White, CaretBrush = Ui.White, SelectionBrush = Ui.B(255, 120, 150, 210), FontFamily = code ? new FontFamily("Cascadia Mono, Consolas") : Ui.Font, FontSize = 13, FocusVisualStyle = null, ContextMenu = null }; }
        void Editor(uint type, RegVal old)
        {
            string p = at; bool fresh = old == null; byte[] was = fresh || old.Data == null ? null : old.Data; SetField name = fresh ? new SetField("", "Name", null, null, false) : null; FrameworkElement body; Func<byte[], string> none = null; Func<string> read; byte[] made = null;
            if (type == RegText.DWORD && (was == null || was.Length == 4) || type == RegText.QWORD && (was == null || was.Length == 8))
            {
                bool wide = type == RegText.QWORD, hex = true; ulong v = was == null ? 0 : wide ? BitConverter.ToUInt64(was, 0) : BitConverter.ToUInt32(was, 0); var f = new SetField(v.ToString("x"), "Number", null, null, false); var pick = new SetPick(new[] { "Hexadecimal", "Decimal" }, 0, i => { ulong n; if (RegText.Number(f.Box.Text, hex, wide, out n)) f.Box.Text = i == 0 ? n.ToString("x") : n.ToString(CultureInfo.InvariantCulture); hex = i == 0; }); body = Fields(f, pick);
                read = () => { ulong n; if (!RegText.Number(f.Box.Text, hex, wide, out n)) return hex ? "Use the figures 0 to 9 and the letters a to f" + (wide ? "." : ", at most 8.") : wide ? "That is not a number that fits." : "That is not a number from 0 to 4,294,967,295."; made = wide ? BitConverter.GetBytes(n) : BitConverter.GetBytes((uint)n); return null; };
            }
            else if (type == RegText.SZ || type == RegText.EXPAND)
            {
                string s = was == null ? "" : RegText.Str(was); if (s.IndexOf('\n') >= 0) { TextBox b = Big(s, 140, false); body = b; read = () => { made = RegText.Bytes(b.Text); return null; }; } else { var f = new SetField(s, "Text", null, null, false); body = f; read = () => { made = RegText.Bytes(f.Box.Text); return null; }; }
            }
            else if (type == RegText.MULTI) { TextBox b = Big(was == null ? "" : string.Join("\r\n", RegText.Multi(was)), 170, false); body = b; read = () => { made = RegText.Bytes(b.Text.Replace("\r", "").Split('\n')); return null; }; }
            else
            {
                if (was != null && was.Length > 65536) { View.Tell(old.Name, "This value is " + was.Length.ToString("N0") + " bytes long. That is too much to change by hand here; exporting the key saves all of it."); return; }
                TextBox b = Big(was == null ? "" : RegText.Hex(was, int.MaxValue), 190, true); body = b; read = () => RegText.Binary(b.Text, out made) ? null : "Write bytes as pairs of the figures 0 to 9 and the letters a to f, such as 0a ff 10.";
            }
            string title = fresh ? "New value in " + RegText.Last(p) : old.Name == "" ? "(Default)" : old.Name; bool heavy; string risk = RegText.Risk(p, fresh ? "" : old.Name, false, out heavy); var all = Fields(); if (name != null) all.Children.Add(name); if (all.Children.Count > 0) body.Margin = new Thickness(0, 8, 0, 0); all.Children.Add(body); all.Children.Add(Ui.T(RegText.Kind(type), 11.5, Ui.Dim, false).At(2, 8, 0, 0)); if (risk != "" ) all.Children.Add(SetPaint.Wrap(risk, 12, heavy ? SetPaint.Danger : Ui.Dim, false).At(2, 4, 0, 0));
            View.Ask(title, all, fresh ? "Make" : "Save", heavy, type == RegText.MULTI || type > 4 || type == RegText.BINARY ? 560 : 460, () =>
            {
                string n = fresh ? name.Box.Text : old.Name; if (fresh) { if (n == "") return "Give it a name."; string bad = RegText.BadName(n); if (bad != null) return bad; if (now.Exists(x => x.Name.Equals(n, StringComparison.OrdinalIgnoreCase))) return "There is already a value with that name."; }
                string wrong = read(); if (wrong != null) return wrong; if (was != null && was.SequenceEqual(made)) return null; Do((fresh ? "Made " : "Changed ") + (n == "" ? "(Default)" : n), new List<RegOp> { new RegOp { Do = RegDo.Set, Key = p, Name = n, Type = type, Data = made } }, null, null, null); return null;
            }, null);
        }

        // ---- files
        void Export(string p)
        {
            if (App.Preview) return; var d = new Microsoft.Win32.SaveFileDialog { Title = "Export " + RegText.Last(p), Filter = "Registry file|*.reg", FileName = System.Text.RegularExpressions.Regex.Replace(RegText.Last(p), "[\\\\/:*?\"<>|]", "_") + ".reg" }; if (d.ShowDialog(Window.GetWindow(View)) != true) return; string f = d.FileName;
            View.Load("Exporting\u2026", () => Hive.Export(f, p), n => View.Say(n.ToString("N0") + (n == 1 ? " key" : " keys") + " saved.", false, "Show it", () => Tools.Folder(System.IO.Path.GetDirectoryName(f))), e => View.Say(e is RegDenied ? "Not saved: Windows does not let you read " + e.Message + (Tools.Admin ? "." : ". An administrator may.") : "Not saved: " + e.Message, true));
        }
        class Read1 { public List<RegOp> Ops; public List<int> Bad = new List<int>(); public string Name; }
        void Import() { if (App.Preview) return; var d = new Microsoft.Win32.OpenFileDialog { Title = "Import a .reg file", Filter = "Registry files|*.reg" }; if (d.ShowDialog(Window.GetWindow(View)) == true) Import(d.FileName, false); }
        public static string Sum(List<RegOp> ops)
        {
            int keys = ops.Where(o => o.Do == RegDo.MakeKey).Select(o => o.Key.ToLowerInvariant()).Distinct().Count(), set = ops.Count(o => o.Do == RegDo.Set), gone = ops.Count(o => o.Do == RegDo.Drop), whole = ops.Count(o => o.Do == RegDo.DropKey); var l = new List<string>(); if (set > 0) l.Add("sets " + set.ToString("N0") + (set == 1 ? " value" : " values") + " in " + keys.ToString("N0") + (keys == 1 ? " key" : " keys")); else if (keys > 0) l.Add("makes " + keys.ToString("N0") + (keys == 1 ? " key" : " keys")); if (gone > 0) l.Add("deletes " + gone.ToString("N0") + (gone == 1 ? " value" : " values")); if (whole > 0) l.Add("deletes " + whole.ToString("N0") + (whole == 1 ? " whole key" : " whole keys")); return "This file " + (l.Count == 0 ? "changes nothing" : string.Join(", ", l)) + ".";
        }
        void Import(string file, bool ours)
        {
            View.Load("Reading\u2026", () => { var i = new FileInfo(file); if (i.Length > 100 << 20) throw new IOException("the file is too large"); var r = new Read1 { Name = i.Name }; r.Ops = RegText.Parse(RegText.Read(File.ReadAllBytes(file)), r.Bad); return r; }, r =>
            {
                if (r.Ops == null) { View.Say("That is not a registry file.", true); return; } if (r.Ops.Count == 0 && r.Bad.Count == 0) { View.Say("There is nothing in that file.", false); return; }
                bool heavy = false; string where = string.Join("\n", r.Ops.Select(o => o.Key).Distinct(StringComparer.OrdinalIgnoreCase).Take(6)); int more = r.Ops.Select(o => o.Key).Distinct(StringComparer.OrdinalIgnoreCase).Count() - 6; foreach (RegOp o in r.Ops.Where(o => o.Do == RegDo.DropKey)) { bool h; RegText.Risk(o.Key, null, true, out h); heavy |= h; } bool whole = r.Ops.Exists(o => !o.Key.StartsWith("HKEY_CURRENT_USER", StringComparison.OrdinalIgnoreCase)); if (r.Bad.Count > 0 && ours) { View.Say("That backup is damaged, so Halo leaves it alone.", true); return; }
                View.Warn(ours ? "Go back to this version?" : "Import " + r.Name + "?", Sum(r.Ops) + (r.Bad.Count > 0 ? " Halo does not understand " + r.Bad.Count + (r.Bad.Count == 1 ? " line" : " lines") + " (the first is line " + r.Bad[0] + ") and leaves them out." : "") + "\n\n" + where + (more > 0 ? "\nand " + more + " more" : "") + "\n\n" + (whole && !Tools.Admin ? "It counts for the whole PC, so it needs an administrator. " : "") + (ours ? "" : "Only import files you trust. ") + "Halo keeps how it is now, so Undo puts it back.", ours ? "Go back" : "Import", heavy, () => { Do((ours ? "Went back to " : "Imported ") + System.IO.Path.GetFileNameWithoutExtension(r.Name), r.Ops, null, null, r.Ops.Exists(o => o.Do == RegDo.MakeKey) && r.Ops.Count < 2000 ? r.Ops.First(o => o.Do == RegDo.MakeKey).Key : null); return null; });
            }, e => View.Say("That file cannot be read: " + e.Message, true));
        }
        void Earlier()
        {
            View.Load("Reading\u2026", RegSafe.Kept2, l =>
            {
                if (l.Count == 0) { View.Say("There are none yet. Halo keeps one for every change you make here.", false); return; } var p = new StackPanel(); foreach (RegBack b in l.Take(100)) { RegBack me = b; p.Children.Add(new SetLine("\uE81C", b.What, b.When.ToString("g"), SetTap.Button("Go back", () => { View.Answer(false); Import(me.File, true); }, 0)) { MinHeight = 44 }); }
                View.Ask("Earlier versions", Ui.Col(SetPaint.Wrap("Before each change Halo kept how it was. Only the parts of that change go back.", 12.5, SetPaint.Quiet, false).At(0, 0, 0, 10), new SetScroll(p) { MaxHeight = 340 }), "Show the files", false, 560, () => { Tools.Folder(RegSafe.Dir); return null; }, null);
            });
        }

        // ---- search
        void Browse() { StopSearch(); found.Visibility = Visibility.Collapsed; main.Visibility = Visibility.Visible; count.Text = now.Count + (now.Count == 1 ? " value" : " values"); }
        public override void Find(string s) { if (s == "" && found.Visibility == Visibility.Visible) Browse(); }
        void StopSearch() { if (search != null) search.Stopped = true; }
        void Begin()
        {
            string word = View.Field.Box.Text.Trim(); if (word.Length < 2) { if (word != "") View.Say("Type at least two characters.", false); return; } StopSearch(); var me = search = new RegSearch(); string from = below ? at : ""; var rows = new List<ToolRow>(); found.Visibility = Visibility.Visible; main.Visibility = Visibility.Collapsed; hits.Empty = "Looking\u2026"; hits.Show(new List<ToolRow>(), false); count.Text = below ? "In " + at : "In the whole registry"; stop.Visibility = Visibility.Visible; looking.Text = "Looking\u2026"; Dispatcher ui = View.Dispatcher;
            Action<List<RegFound>> show = l => { if (search != me || View.Dead) return; foreach (RegFound f in l) rows.Add(new ToolRow(rows.Count.ToString(), f, f.IsKey ? f.Key : f.Key + "  \u00B7  " + (f.Name == "" ? "(Default)" : f.Name), f.Text) { Glyph = f.IsKey ? "\uE8B7" : "\uE8D2" }); if (l.Count > 0) hits.Show(rows, true); if (!me.Stopped) looking.Text = me.Looked.ToString("N0") + " keys looked at, " + rows.Count.ToString("N0") + " found"; };
            Action end = () => { if (search != me || View.Dead) return; stop.Visibility = Visibility.Collapsed; looking.Text = (me.Full ? "The first " : "") + rows.Count.ToString("N0") + " found" + (me.Full ? ". Type more to find less." : me.Stopped ? ", stopped halfway" : "") ; hits.Empty = "Nothing found"; hits.Show(rows, true); };
            new Thread(delegate() { try { me.Run(word, from, l => ui.BeginInvoke(show, DispatcherPriority.Background, l)); } catch (Exception e) { Log.Write("registry search: " + e.Message); } ui.BeginInvoke(end, DispatcherPriority.Background); }) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "registry search" }.Start();
        }
        // For a picture, with a made-up key.
        internal void Example(string p) { at = p; Reach(p, null); }
    }

    static class RegWho
    {
        [DllImport("wtsapi32.dll", CharSet = CharSet.Unicode)] static extern bool WTSQuerySessionInformationW(IntPtr server, int session, int what, out IntPtr text, out int size); [DllImport("wtsapi32.dll")] static extern void WTSFreeMemory(IntPtr p);
        // The account this window runs as, when that is not the one that is signed in. "" the same.
        public static string Other() { IntPtr p; int n; if (!WTSQuerySessionInformationW(IntPtr.Zero, -1, 5, out p, out n)) return ""; try { string s = Marshal.PtrToStringUni(p) ?? ""; return s == "" || s.Equals(Environment.UserName, StringComparison.OrdinalIgnoreCase) ? "" : Environment.UserName; } finally { WTSFreeMemory(p); } }
    }
}

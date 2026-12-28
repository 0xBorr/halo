using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq; using System.Runtime.InteropServices; using System.Security.Cryptography; using System.Text; using System.Windows; using System.Windows.Controls; using System.Windows.Input; using System.Windows.Media; using System.Windows.Threading; using Microsoft.Win32;
namespace Halo
{
    // A locked note: AES-256 with a key made from your password, and a seal that shows whether anyone changed it. Without the password nobody can read it, Halo neither.
    static class NoteLock
    {
        static readonly byte[] head = Encoding.ASCII.GetBytes("HALONOTE1"); const int Salt = 16;
        public static byte[] NewSalt() { var b = new byte[Salt]; using (var r = RandomNumberGenerator.Create()) r.GetBytes(b); return b; }
        public static byte[] Key(string word, byte[] salt) { using (var d = new Rfc2898DeriveBytes(word, salt, 210000, HashAlgorithmName.SHA256)) return d.GetBytes(64); }
        public static byte[] SaltOf(byte[] f) { return f.Length > head.Length + Salt + 48 && f.Take(head.Length).SequenceEqual(head) ? f.Skip(head.Length).Take(Salt).ToArray() : null; }
        public static byte[] Shut(string text, byte[] key, byte[] salt)
        {
            using (var a = Aes.Create()) { a.Key = key.Take(32).ToArray(); a.GenerateIV(); byte[] t = Encoding.UTF8.GetBytes(text), c; using (var e = a.CreateEncryptor()) c = e.TransformFinalBlock(t, 0, t.Length); byte[] all = head.Concat(salt).Concat(a.IV).Concat(c).ToArray(); using (var h = new HMACSHA256(key.Skip(32).ToArray())) return all.Concat(h.ComputeHash(all)).ToArray(); }
        }
        public static string Open(byte[] f, byte[] key)   // null: another password, or damaged
        {
            if (SaltOf(f) == null) return null; byte[] all = f.Take(f.Length - 32).ToArray(), seal; using (var h = new HMACSHA256(key.Skip(32).ToArray())) seal = h.ComputeHash(all); int d = 0; for (int i = 0; i < 32; i++) d |= seal[i] ^ f[all.Length + i]; if (d != 0) return null;
            using (var a = Aes.Create()) { a.Key = key.Take(32).ToArray(); int at = head.Length + Salt; a.IV = all.Skip(at).Take(16).ToArray(); using (var e = a.CreateDecryptor()) return Encoding.UTF8.GetString(e.TransformFinalBlock(all, at + 16, all.Length - at - 16)); }
        }
    }
    // A text file from elsewhere: opened and saved in its own alphabet and with its own line ends.
    class PlainFile
    {
        public string Path, Text; Encoding code; bool mark, unix;
        public static PlainFile Read(string p)
        {
            var i = new FileInfo(p); if (!i.Exists || i.Length > 8000000) return null; byte[] b = File.ReadAllBytes(p); var f = new PlainFile { Path = p }; int skip = 0;
            if (b.Length > 2 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF) { f.code = new UTF8Encoding(false); f.mark = true; skip = 3; } else if (b.Length > 1 && b[0] == 0xFF && b[1] == 0xFE) { f.code = Encoding.Unicode; f.mark = true; skip = 2; } else if (b.Length > 1 && b[0] == 0xFE && b[1] == 0xFF) { f.code = Encoding.BigEndianUnicode; f.mark = true; skip = 2; } else if (Array.IndexOf(b, (byte)0) >= 0) return null;   // not a text
            if (f.code != null) f.Text = f.code.GetString(b, skip, b.Length - skip); else try { f.code = new UTF8Encoding(false, true); f.Text = f.code.GetString(b); } catch (ArgumentException) { f.code = Encoding.Default; f.Text = f.code.GetString(b); } f.unix = f.Text.Contains("\n") && !f.Text.Contains("\r"); return f;
        }
        public void Write(string t)
        {
            string s = unix ? t.Replace("\r\n", "\n") : t; if (code.GetString(code.GetBytes(s)) != s) { code = new UTF8Encoding(false); mark = false; } byte[] m = !mark ? new byte[0] : code is UTF8Encoding ? new byte[] { 0xEF, 0xBB, 0xBF } : code.GetPreamble(); File.WriteAllBytes(Path, m.Concat(code.GetBytes(s)).ToArray()); Text = t;
        }
    }
    static class NoteFiles
    {
        public static bool Is(string f) { return f != null && HaloKinds.Text.Ends.Contains(System.IO.Path.GetExtension(f).ToLowerInvariant()); }
        public static void Register() { HaloKinds.Begin(); }   // from App, a few seconds after the start
    }

    // Notes: every note is a file in Halo\notes, saved by itself; locked ones are encrypted. Deleted ones move to notes\deleted.
    class NotesApp : DeskApp
    {
        readonly string dir; readonly TextBox text = Box(15), find = Box(13); readonly StackPanel list = new StackPanel(); string file; bool dirty, loading, locked; readonly DispatcherTimer soon = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) }, idle = new DispatcherTimer { Interval = TimeSpan.FromMinutes(5) }; string words = ""; PlainFile outside;
        byte[] key, salt; readonly Grid right = new Grid(); readonly Border gate, page; readonly PasswordBox one = Secret(), two = Secret(); readonly TextBlock ask = Ui.T("", 17, null, true), why = Ui.T("", 12.5, Ui.Dim, false), wrong = Ui.T("", 12.5, SetPaint.Danger, false); readonly Border well2; string goal = ""; SetTap lockTap; TextBlock lockIcon; readonly TextBlock says = Ui.T("", 12, Ui.Dim, false); bool working; readonly NoteInk ink; readonly NoteFind seek; readonly DockPanel left, rest; SetTap fold;
        public int Shown { get { return list.Children.Count; } } public string Text { get { return text.Text; } set { text.Text = value; } } internal bool Gate { get { return gate.Visibility == Visibility.Visible; } } internal bool Locked { get { return locked; } }
        static PasswordBox Secret() { return new PasswordBox { Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Ui.White, CaretBrush = Ui.White, FontSize = 14, FocusVisualStyle = null, Padding = new Thickness(10, 9, 10, 9), Width = 250 }; }
        public NotesApp(string d)
        {
            if (SetPaint.Accent.Color.A == 0) SetPaint.Fresh(); Name = "Notes"; Least = new Size(490, 320); dir = d; Directory.CreateDirectory(d); text.AcceptsReturn = true; text.AcceptsTab = true; text.TextWrapping = TextWrapping.Wrap; text.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; text.Padding = new Thickness(16, 14, 12, 14); text.IsUndoEnabled = true; find.Padding = new Thickness(10, 7, 10, 7); find.ToolTip = SetPaint.Tip("Search in all your notes (Ctrl+Shift+F)");
            text.TextChanged += delegate { if (loading) return; dirty = true; Rest(); if (outside != null) { Say(outside.Path, true); return; } soon.Stop(); soon.Start(); }; soon.Tick += delegate { soon.Stop(); Store(); Fill(); }; find.TextChanged += delegate { Find(find.Text); }; idle.Tick += delegate { Forget(); };
            var scroll = new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Margin = new Thickness(0, 8, 0, 0) }; left = new DockPanel { Width = 210, Margin = new Thickness(14, 0, 12, 14) }; var look = new DockPanel(); var lens = Ui.I("\uE721", 12).At(12, 0, 0, 0); look.Children.Add(lens); var ghost = Ui.T("Search your notes", 13, SetPaint.Soft, false).At(12, 0, 0, 1); ghost.IsHitTestVisible = false; find.TextChanged += delegate { ghost.Visibility = find.Text == "" ? Visibility.Visible : Visibility.Collapsed; }; var asks = new Grid(); asks.Children.Add(ghost); asks.Children.Add(find); look.Children.Add(asks); var fc = Card(look); DockPanel.SetDock(fc, System.Windows.Controls.Dock.Top); left.Children.Add(fc); left.Children.Add(scroll);
            ink = new NoteInk(text); seek = new NoteFind(text, ink, () => text.Focus()); text.ContextMenu = null; text.PreviewMouseLeftButtonDown += Triple; text.PreviewMouseRightButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; }; text.PreviewMouseRightButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; if (!App.Preview) Right(text.GetCharacterIndexFromPoint(e.GetPosition(text), true)); };
            var sheet = new Grid(); sheet.Children.Add(text); sheet.Children.Add(ink); page = Card(sheet); var big = Ui.I("\uE72E", 26); big.HorizontalAlignment = HorizontalAlignment.Center; foreach (var t in new[] { ask, why, wrong }) { t.HorizontalAlignment = HorizontalAlignment.Center; t.TextAlignment = TextAlignment.Center; t.TextWrapping = TextWrapping.Wrap; t.MaxWidth = 330; } wrong.MinHeight = 20; var well1 = new Border { Background = SetPaint.Well, CornerRadius = new CornerRadius(10), Child = one, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 16, 0, 0) }; well2 = new Border { Background = SetPaint.Well, CornerRadius = new CornerRadius(10), Child = two, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 0) }; System.Windows.Automation.AutomationProperties.SetName(one, "Password"); System.Windows.Automation.AutomationProperties.SetName(two, "Password again");
            var yes = SetTap.Button("Continue", () => Answer(one.Password, two.Password), 1); var no = SetTap.Button("Cancel", delegate { if (goal != "open") { Close(); text.Focus(); } else New(); }, 0); yes.Margin = new Thickness(8, 0, 0, 0); var foot = Ui.Row(no, yes); foot.HorizontalAlignment = HorizontalAlignment.Center; gate = new Border { CornerRadius = new CornerRadius(12), Background = Ui.B(16, 255, 255, 255), Visibility = Visibility.Collapsed, Child = new Border { VerticalAlignment = VerticalAlignment.Center, Child = Ui.Col(big, ask.At(0, 12, 0, 0), why.At(0, 6, 0, 0), well1, well2, wrong.At(0, 10, 0, 6), foot) } }; gate.PreviewKeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter && (one.IsKeyboardFocused || two.IsKeyboardFocused)) { e.Handled = true; if (goal == "new" && one.IsKeyboardFocused && two.Password == "") two.Focus(); else Answer(one.Password, two.Password); } };
            right.Children.Add(page); right.Children.Add(gate); says.TextTrimming = TextTrimming.CharacterEllipsis; says.Margin = new Thickness(4, 6, 0, 0); says.Visibility = Visibility.Collapsed; rest = new DockPanel { Margin = new Thickness(0, 0, 14, 14) }; DockPanel.SetDock(says, System.Windows.Controls.Dock.Bottom); rest.Children.Add(says); Border offer = HaloKinds.Offer(HaloKinds.Text); if (offer != null) { DockPanel.SetDock(offer, System.Windows.Controls.Dock.Top); rest.Children.Add(offer); } DockPanel.SetDock(seek, System.Windows.Controls.Dock.Top); rest.Children.Add(seek); rest.Children.Add(right); Folded(Config.Now.Notes.Folded); var all = new DockPanel(); DockPanel.SetDock(left, System.Windows.Controls.Dock.Left); all.Children.Add(left); all.Children.Add(rest); Body = all;
            string f = Files().FirstOrDefault(x => !Shut(x)); if (f != null) Load(f); else Fill();
        }
        void Say(string s, bool star) { says.Text = star ? s + "  \u00B7  not saved yet, Ctrl+S saves it" : s; says.Visibility = s == "" ? Visibility.Collapsed : Visibility.Visible; }
        static bool Shut(string f) { return f != null && f.EndsWith(".locked", StringComparison.OrdinalIgnoreCase); }
        IEnumerable<string> Files() { return Directory.GetFiles(dir).Where(f => Shut(f) || f.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)).OrderByDescending(f => File.GetLastWriteTimeUtc(f)).ThenByDescending(f => f); }
        static string Title(string t) { string l = (t ?? "").Split('\n').Select(x => x.Trim()).FirstOrDefault(x => x != "") ?? "New note"; return l.Length > 60 ? l.Substring(0, 60) : l; }
        string Peek(string f) { if (!Shut(f)) return File.ReadAllText(f); return key == null ? null : NoteLock.Open(File.ReadAllBytes(f), key); }   // null: still locked
        void Fill()
        {
            list.Children.Clear(); if (outside != null) Row(System.IO.Path.GetFileName(outside.Path), "Text file", true, false, null);
            foreach (string f in Files()) { string t; try { t = Peek(f); } catch (Exception) { continue; } if (words != "" && (t == null || t.IndexOf(words, StringComparison.CurrentCultureIgnoreCase) < 0)) continue; string g = f; Row(t == null ? "Locked note" : Title(t), File.GetLastWriteTime(f).ToString("d MMM, HH:mm", CultureInfo.InvariantCulture), outside == null && f == file, Shut(f), delegate { Leave(); Load(g); Focus(); }); }
            if (lockIcon != null) lockIcon.Text = locked ? "\uE785" : "\uE72E"; if (lockTap != null) lockTap.Opacity = outside != null ? 0.35 : 1;
        }
        void Row(string a0, string b0, bool on, bool shut, Action go)
        {
            var a = Ui.T(a0, 13, null, on); a.TextTrimming = TextTrimming.CharacterEllipsis; var b = Ui.T(b0, 11, Ui.Dim, false).At(0, 2, 0, 0); var d = new DockPanel(); if (shut) { var i = Ui.I("\uE72E", 11); i.Opacity = 0.7; i.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(i, System.Windows.Controls.Dock.Right); d.Children.Add(i); } d.Children.Add(Ui.Col(a, b));
            var row = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 8, 12, 9), Margin = new Thickness(0, 0, 0, 3), Background = on ? Ui.B(34, 255, 255, 255) : Ui.Clear, Child = d }; row.MouseEnter += delegate { if (!on) row.Background = Ui.Hover; }; row.MouseLeave += delegate { if (!on) row.Background = Ui.Clear; }; if (go != null) row.MouseLeftButtonUp += delegate { go(); }; list.Children.Add(row);
        }
        void Load(string f)
        {
            loading = true; Close(); seek.Close(); outside = null; ink.Quiet = false; Say("", false); file = f; locked = Shut(f); string t = f == null ? "" : Peek(f); text.Text = t ?? ""; text.IsUndoEnabled = false; text.IsUndoEnabled = true; loading = false; dirty = false; text.CaretIndex = text.Text.Length; if (t == null) Ask("open"); Fill(); Rest();
        }
        public bool OpenFile(string p) { PlainFile x; try { x = PlainFile.Read(p); } catch (Exception e) { Log.Write("notes: " + e.GetType().Name); return false; } if (x == null) return false; Leave(); Load(null); outside = x; string end = System.IO.Path.GetExtension(x.Path).ToLowerInvariant(); ink.Quiet = end != ".txt" && end != ".md" && end != ""; loading = true; text.Text = x.Text; loading = false; dirty = false; text.CaretIndex = 0; Say(x.Path, false); Fill(); return true; }
        public void Find(string w) { words = w.Trim(); Fill(); }
        public void New() { Leave(); Load(null); Focus(); }
        public void Delete()
        {
            soon.Stop(); if (outside != null) { Say("Halo does not delete files of other programs", false); return; } if (file != null) { Store(); string to = System.IO.Path.Combine(dir, "deleted"); Directory.CreateDirectory(to); string n = System.IO.Path.Combine(to, System.IO.Path.GetFileName(file)); if (File.Exists(n)) n = System.IO.Path.Combine(to, Guid.NewGuid().ToString("N") + System.IO.Path.GetExtension(file)); File.Move(file, n); } dirty = false; Load(Files().FirstOrDefault(x => !Shut(x) || key != null));
        }
        void Store()   // writes the note that is open
        {
            soon.Stop(); if (!dirty || outside != null || Gate && goal == "open") return; if (file == null) { if (text.Text.Trim() == "") return; string b = System.IO.Path.Combine(dir, DateTime.Now.ToString("yyyy-MM-dd HHmmss fff", CultureInfo.InvariantCulture)); file = b + ".txt"; for (int i = 2; File.Exists(file); i++) file = b + " " + i + ".txt"; }
            try { if (locked) Safe(file, NoteLock.Shut(text.Text, key, salt)); else File.WriteAllText(file, text.Text, new UTF8Encoding(false)); dirty = false; } catch (Exception e) { Log.Write("notes: " + e.Message); }
        }
        static void Safe(string f, byte[] b) { string t = f + ".new"; File.WriteAllBytes(t, b); if (File.Exists(f)) File.Replace(t, f, null); else File.Move(t, f); }
        // Leaving a text file with changes: the file stays as it was, and your version is kept as a note.
        public override void Leave() { Store(); if (outside == null || !dirty) return; string n = System.IO.Path.GetFileName(outside.Path), t = "Not saved: " + n + "\r\n\r\n" + text.Text; dirty = false; outside = null; File.WriteAllText(System.IO.Path.Combine(dir, DateTime.Now.ToString("yyyy-MM-dd HHmmss fff", CultureInfo.InvariantCulture) + ".txt"), t, new UTF8Encoding(false)); }
        public void Save() { if (outside == null) { Store(); Fill(); return; } try { outside.Write(text.Text); dirty = false; Say(outside.Path + "  \u00B7  saved", false); } catch (Exception e) { Say(e is UnauthorizedAccessException ? "Windows does not allow changes to this file" : "Could not save: " + e.Message, false); } }

        // ---- locking
        bool Any { get { return Files().Any(Shut); } }
        void Rest() { idle.Stop(); if (key != null && !App.Preview) idle.Start(); }   // five quiet minutes and the locked notes shut again
        void Forget() { idle.Stop(); Store(); key = null; if (locked) Load(file); else Fill(); }
        void Ask(string g) { goal = g; one.Password = two.Password = wrong_(""); ask.Text = g == "open" ? "This note is locked" : g == "new" ? "Choose a password for your notes" : "Lock this note"; why.Text = g == "new" ? "One password opens all your locked notes. If you forget it, nobody can open them again, Halo neither." : "Type the password of your notes."; well2.Visibility = g == "new" ? Visibility.Visible : Visibility.Collapsed; page.Visibility = Visibility.Collapsed; gate.Visibility = Visibility.Visible; one.Dispatcher.BeginInvoke(new Action(delegate { one.Focus(); }), DispatcherPriority.Input); }
        string wrong_(string s) { wrong.Text = s; return ""; }
        void Close() { gate.Visibility = Visibility.Collapsed; page.Visibility = Visibility.Visible; one.Password = two.Password = ""; goal = ""; }
        public void Toggle()
        {
            if (outside != null || Gate) return; if (locked) { string old = file, to = System.IO.Path.ChangeExtension(old, ".txt"); File.WriteAllText(to, text.Text, new UTF8Encoding(false)); File.Delete(old); file = to; locked = false; dirty = false; Fill(); return; }
            dirty = true; Store(); if (file == null) { dirty = false; Say("Write something first", false); return; } if (key != null) Turn(); else Ask(Any ? "use" : "new");
        }
        void Turn() { string old = file, to = System.IO.Path.ChangeExtension(old, ".locked"); Safe(to, NoteLock.Shut(text.Text, key, salt)); if (NoteLock.Open(File.ReadAllBytes(to), key) != text.Text) throw new IOException("the locked note could not be read back"); try { File.WriteAllBytes(old, new byte[new FileInfo(old).Length]); } catch (IOException) { } File.Delete(old); file = to; locked = true; dirty = false; Fill(); Rest(); }
        internal async void Answer(string a, string b)
        {
            if (working) return; if (goal == "new" && a.Length < 4) { wrong.Text = "Use at least 4 characters"; return; } if (goal == "new" && a != b) { wrong.Text = "The two are not the same"; return; } if (a == "") return; string g = goal; working = true; byte[] s = null, k = null; bool good = true; wrong.Text = "";
            try { string sample = g == "open" ? file : Files().FirstOrDefault(Shut); byte[] raw = g == "new" ? null : File.ReadAllBytes(sample); s = g == "new" ? NoteLock.NewSalt() : NoteLock.SaltOf(raw); if (s == null) { wrong.Text = "This note is damaged"; return; } Func<bool> work = delegate { k = NoteLock.Key(a, s); return raw == null || NoteLock.Open(raw, k) != null; }; good = App.Preview ? work() : await System.Threading.Tasks.Task.Run(work); }
            catch (Exception e) { Log.Write("notes lock: " + e.GetType().Name); good = false; } finally { working = false; }
            if (goal != g) return; if (!good) { wrong.Text = "That is not the password"; one.Password = ""; one.Focus(); return; } key = k; salt = s; if (g == "open") { Load(file); Focus(); return; } try { Turn(); Close(); Focus(); } catch (Exception e) { Log.Write("notes lock: " + e.Message); wrong.Text = "Could not lock it. The note is unchanged"; }
        }
        public override void Tools(DockPanel top)
        {
            fold = Tool(top, "\uE89F", "Hide or show your notes (Ctrl+B)", Fold); Folded(Config.Now.Notes.Folded);
            Tool(top, "\uE710", "New note (Ctrl+N)", New); lockIcon = Ui.I("\uE72E", 14); lockTap = new SetTap(lockIcon, Toggle, 1, 32) { Width = 32, Height = 30, ToolTip = SetPaint.Tip("Lock this note, or take the lock off (Ctrl+L)"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) }; System.Windows.Automation.AutomationProperties.SetName(lockTap, "Lock"); top.Children.Add(lockTap);
            Tool(top, "\uE74E", "Save (Ctrl+S)", Save); Tool(top, "\uE792", "Save as a text file (Ctrl+Shift+S)", SaveAs); Tool(top, "\uE721", "Find in this note (Ctrl+F)", Seek); Tool(top, "\uE82D", "Spelling and languages", Languages); Tool(top, "\uE712", "More", delegate { POINT p; N.GetCursorPos(out p); HaloMenu.Show(p.X, p.Y, new List<MenuEntry> { new MenuEntry("\uE8C8", "Copy everything", null, delegate { if (text.Text != "") try { Clipboard.SetText(text.Text); } catch (Exception) { } }), new MenuEntry("\uE792", "Save as a text file", "Ctrl+Shift+S", SaveAs), MenuEntry.Rule, new MenuEntry("\uE74D", "Delete this note", null, Delete) { Danger = true, Off = outside != null } }); }); Fill();
        }
        public override bool Key(Key k, ModifierKeys m)
        {
            Rest(); if (k == System.Windows.Input.Key.Escape && seek.On) { seek.Close(); return true; } if (k == System.Windows.Input.Key.F3 && !Gate) { if (seek.On) seek.Move(m == ModifierKeys.Shift ? -1 : 1); else Seek(); return true; } if ((k == System.Windows.Input.Key.Apps || k == System.Windows.Input.Key.F10 && m == ModifierKeys.Shift) && text.IsKeyboardFocused) { Right(-1); return true; }
            if (m == (ModifierKeys.Control | ModifierKeys.Shift)) { if (k == System.Windows.Input.Key.S) SaveAs(); else if (k == System.Windows.Input.Key.F) { if (Config.Now.Notes.Folded) Fold(); find.Focus(); find.SelectAll(); } else return false; return true; }
            if (m != ModifierKeys.Control) return false; if (k == System.Windows.Input.Key.N) New(); else if (k == System.Windows.Input.Key.F) Seek(); else if (k == System.Windows.Input.Key.S) Save(); else if (k == System.Windows.Input.Key.L) Toggle(); else if (k == System.Windows.Input.Key.B) Fold(); else return false; return true;
        }

        // ---- the list folded away: just a notepad
        void Fold() { Config.Now.Notes.Folded = !Config.Now.Notes.Folded; if (!App.Preview) Config.Save(); Folded(Config.Now.Notes.Folded); Focus(); }
        void Folded(bool on) { left.Visibility = on ? Visibility.Collapsed : Visibility.Visible; rest.Margin = new Thickness(on ? 14 : 0, 0, 14, 14); if (fold != null) ((TextBlock)fold.Child).Text = on ? "\uE8A0" : "\uE89F"; }
        void Seek() { if (!Gate) seek.Open(); }
        internal string Seeks(string q, int step) { seek.Visibility = Visibility.Visible; seek.Word = q; for (int i = 0; i < step; i++) seek.Move(1); return seek.Said + "|" + text.SelectionStart + "|" + text.SelectedText; }   // tests

        // ---- a note as an ordinary text file, wherever you want it
        internal static void Export(string to, string t) { File.WriteAllText(to, t, new UTF8Encoding(false)); }
        void SaveAs()
        {
            if (App.Preview || Gate) return; var d = new Microsoft.Win32.SaveFileDialog { Title = "Save as a text file", Filter = "Text file (*.txt)|*.txt|All files (*.*)|*.*", DefaultExt = ".txt", AddExtension = true, OverwritePrompt = true, FileName = outside != null ? System.IO.Path.GetFileName(outside.Path) : NoteText.FileName(Title(text.Text)) + ".txt", InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) };
            try { Window w = Window.GetWindow(Body); if (d.ShowDialog(w) != true) return; Export(d.FileName, text.Text); Say("Saved as " + d.FileName, false); } catch (Exception e) { Say(e is UnauthorizedAccessException ? "Windows does not allow writing there" : "Could not save: " + e.Message, false); }
        }

        // ---- three clicks: the whole sentence
        void Triple(object s, MouseButtonEventArgs e)
        {
            if (e.ClickCount != 3) return; int i = text.GetCharacterIndexFromPoint(e.GetPosition(text), true); if (i < 0) return; e.Handled = true; int a, b; NoteText.Sentence(text.Text, i, out a, out b); text.Select(a, b - a);
        }

        // ---- right click: better words first, then the usual
        void Right(int at)   // -1: from the keyboard, at the cursor
        {
            if (at < 0) at = text.CaretIndex; else if (at < text.SelectionStart || at > text.SelectionStart + text.SelectionLength) text.CaretIndex = at; text.Focus(); int[] x = ink.At(at); POINT p; N.GetCursorPos(out p); if (x == null) { HaloMenu.Show(p.X, p.Y, Usual()); return; }
            string word = text.Text.Substring(x[0], x[1]); var want = Spelling.Wanted; var ui = text.Dispatcher; Spelling.Do(e =>
            {
                var better = e.Suggest(word, want, 5); ui.BeginInvoke(new Action(delegate
                {
                    if (x[0] + x[1] > text.Text.Length || text.Text.Substring(x[0], x[1]) != word) return; var m = new List<MenuEntry>(); foreach (string b in better) { string w = b; m.Add(new MenuEntry("", w, null, delegate { if (x[0] + word.Length <= text.Text.Length && text.Text.Substring(x[0], word.Length) == word) { text.Select(x[0], word.Length); text.SelectedText = w; text.CaretIndex = x[0] + w.Length; } text.Focus(); })); }
                    if (better.Count == 0) m.Add(new MenuEntry("", "No suggestions", null, null) { Off = true }); m.Add(MenuEntry.Rule); m.Add(new MenuEntry("\uE710", "Add to dictionary", null, delegate { Learn(word, true); })); m.Add(new MenuEntry("\uE711", "Ignore for now", null, delegate { Learn(word, false); })); m.Add(MenuEntry.Rule); m.AddRange(Usual()); HaloMenu.Show(p.X, p.Y, m);
                }));
            });
        }
        void Learn(string word, bool forGood) { var want = Spelling.Wanted; Spelling.Do(e => { e.Learn(word, want, forGood); text.Dispatcher.BeginInvoke(new Action(ink.Fresh)); }); }
        List<MenuEntry> Usual()
        {
            bool some = text.SelectionLength > 0, paste = false; try { paste = Clipboard.ContainsText(); } catch (Exception) { } return new List<MenuEntry> { new MenuEntry("\uE7A7", "Undo", "Ctrl+Z", delegate { text.Undo(); }) { Off = !text.CanUndo }, new MenuEntry("\uE8C6", "Cut", "Ctrl+X", text.Cut) { Off = !some }, new MenuEntry("\uE8C8", "Copy", "Ctrl+C", text.Copy) { Off = !some }, new MenuEntry("\uE77F", "Paste", "Ctrl+V", text.Paste) { Off = !paste }, new MenuEntry("\uE8B3", "Select all", "Ctrl+A", text.SelectAll), MenuEntry.Rule, new MenuEntry("\uE721", "Find", "Ctrl+F", Seek), new MenuEntry("\uE82D", "Spelling and languages", null, Languages) };
        }

        // ---- spelling: on or off, and in which languages
        void Languages()
        {
            if (App.Preview) return; POINT p; N.GetCursorPos(out p); var ui = text.Dispatcher; Spelling.Do(e => { var have = e.Languages.ToList(); ui.BeginInvoke(new Action(delegate { HaloMenu.Show(p.X, p.Y, Choices(have)); })); });
        }
        internal List<MenuEntry> Choices(List<string> have)
        {
            var n = Config.Now.Notes; Action done = delegate { if (!App.Preview) Config.Save(); ink.Fresh(); }; var now = NoteText.Fit(Spelling.Wanted, have, 4); var m = new List<MenuEntry> { new MenuEntry("", "Check spelling", null, delegate { n.Spell = !n.Spell; done(); }) { Checked = n.Spell }, MenuEntry.Rule }; bool own = n.Languages.Count > 0;
            m.Add(new MenuEntry("", "Languages of this PC", null, delegate { n.Languages.Clear(); done(); }) { Checked = !own, Off = have.Count == 0 }); Func<string, MenuEntry> one = t => new MenuEntry("", NoteText.Language(t), null, delegate { var l = n.Languages.Count > 0 ? n.Languages : now; l = l.Contains(t) ? l.Where(x => x != t).ToList() : l.Concat(new[] { t }).Take(4).ToList(); n.Languages = l; n.Spell = true; done(); }) { Checked = now.Contains(t) };
            var rest1 = have.Where(t => !now.Contains(t)).OrderBy(NoteText.Language).ToList(); foreach (string t in now) m.Add(one(t)); if (rest1.Count > 0) { m.Add(new MenuEntry("", "More languages", null, null) { Sub = rest1.Take(24).Select(one).ToList() }); } if (have.Count == 0) m.Add(new MenuEntry("", "Windows has no spelling checker here", null, null) { Off = true });
            m.Add(MenuEntry.Rule); m.Add(new MenuEntry("\uE774", "Add a language to Windows", null, delegate { Apps.Windows("ms-settings:regionlanguage"); })); return m;
        }
        public override void Focus() { if (Gate) one.Focus(); else text.Focus(); }
    }
}

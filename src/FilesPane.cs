using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Halo
{
    // One tab: where you are, the path bar, the files, the details and the status line.
    public class FilesPane : Grid
    {
        public string Path; public string Title { get { return Path == null ? "Home" : FilesApp.NameOf(Path); } }
        public readonly FileSurface View = new FileSurface(); public readonly FileHead Head = new FileHead(); public bool Loading; public double ReadMs; public event Action Moved;
        readonly FilesShell shell; readonly List<string> back = new List<string>(), ahead = new List<string>(); List<FileItem> all = new List<FileItem>(); int ticket, place, hiddenCount; bool closed, stale, steady; string selectNext, renameNext; HashSet<string> pickNext;
        FileSystemWatcher watch; readonly DispatcherTimer settle = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) }, toastTime = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) }, slow = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) }, tell = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(90) }, dig = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(220) }; DateTime read = DateTime.MinValue;
        readonly Border goBack, goAhead, goUp, viewBtn, sideBtn, newBtn, pathBox, findBox, findBtn, strip, toast, side; readonly StackPanel crumbs = new StackPanel { Orientation = Orientation.Horizontal }; readonly TextBox edit = FilesApp.Box(), find = FilesApp.Box(); TextBox naming; FileItem named; readonly Canvas over = new Canvas();
        readonly TextBlock status = Ui.T("", 11.5, Ui.Dim, false), space = Ui.T("", 11.5, Ui.Dim, false), stripText = Ui.T("", 12, Ui.Dim, false), toastText = Ui.T("", 12.5, null, false), findHint = Ui.T("Search", 12.5, Ui.B(110, 255, 255, 255), false); readonly Border stripGo, stripRun, toastUndo, findClear; readonly Grid body = new Grid(), stage = new Grid(), message = new Grid(); readonly SmoothScroll home; FileHome homeView; FileInfoPane info; bool findOpen, narrow; double lastFree = -1; int deep; bool found;

        public FilesPane(FilesShell s)
        {
            shell = s; RowDefinitions.Add(new RowDefinition { Height = new GridLength(46) }); RowDefinitions.Add(new RowDefinition()); RowDefinitions.Add(new RowDefinition { Height = new GridLength(30) });
            // ---- the bar with the path
            var bar = new DockPanel { Margin = new Thickness(8, 2, 10, 6), LastChildFill = true }; Children.Add(bar);
            goBack = Btn("\uE72B", "Back (Alt+Left)", Back); goAhead = Btn("\uE72A", "Forward (Alt+Right)", Ahead); goUp = Btn("\uE74A", "Up (Alt+Up)", Up);
            foreach (Border b in new[] { goBack, goAhead, goUp }) { DockPanel.SetDock(b, Dock1.Left); bar.Children.Add(b); }
            var more = Btn("\uE712", "More", null); more.MouseLeftButtonUp += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; Menu(more, ViewMenu()); }; sideBtn = Btn("\uE946", "Details (Alt+P)", ToggleDetails); viewBtn = Btn("\uF0E2", "List or grid (Ctrl+1, Ctrl+2)", delegate { SetView(FilesApp.State.View == "grid" ? "list" : "grid"); });
            newBtn = Btn("\uE710", "New folder or file", null); newBtn.MouseLeftButtonUp += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; Menu(newBtn, NewMenu()); }; findBtn = Btn("\uE721", "Search (Ctrl+F)", delegate { FocusFind(); });
            foreach (Border b in new[] { more, sideBtn, viewBtn, newBtn, findBtn }) { DockPanel.SetDock(b, Dock1.Right); bar.Children.Add(b); }
            findClear = Ui.Button(Ui.I("\uE711", 9.5), delegate { find.Text = ""; findOpen = false; Fit(); View.Focus(); }, "Clear"); findClear.Padding = new Thickness(6, 4, 6, 4); findClear.Visibility = Visibility.Collapsed; var fi = new DockPanel(); var mag = Ui.I("\uE721", 12).At(10, 0, 8, 0); mag.Foreground = Ui.Dim; DockPanel.SetDock(findClear, Dock1.Right); DockPanel.SetDock(mag, Dock1.Left); fi.Children.Add(findClear); fi.Children.Add(mag); var fg = new Grid(); fg.Children.Add(findHint); fg.Children.Add(find); findHint.IsHitTestVisible = false; findHint.Margin = new Thickness(2, 0, 0, 1); fi.Children.Add(fg);
            findBox = Field(fi); findBox.Width = 196; findBox.Margin = new Thickness(8, 0, 6, 0); DockPanel.SetDock(findBox, Dock1.Right); bar.Children.Add(findBox); findBox.MouseLeftButtonDown += delegate { find.Focus(); };
            var pg = new Grid(); pg.Children.Add(crumbs); pg.Children.Add(edit); edit.Visibility = Visibility.Collapsed; edit.Margin = new Thickness(10, 0, 8, 0); crumbs.Margin = new Thickness(4, 0, 4, 0); pathBox = Field(pg); pathBox.Margin = new Thickness(6, 0, 0, 0); pathBox.ClipToBounds = true; bar.Children.Add(pathBox);
            pathBox.MouseLeftButtonUp += delegate(object o, MouseButtonEventArgs e) { if (!e.Handled) EditPath(); }; pathBox.SizeChanged += delegate { Crumbs(); };
            edit.LostKeyboardFocus += delegate { edit.Visibility = Visibility.Collapsed; crumbs.Visibility = Visibility.Visible; }; edit.PreviewKeyDown += PathKey; find.TextChanged += delegate { Filter(true); }; find.PreviewKeyDown += FindKey; findBox.Background = Ui.B(16, 255, 255, 255);

            // ---- files and details
            SetRow(body, 1); Children.Add(body); body.ColumnDefinitions.Add(new ColumnDefinition()); body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var col = new DockPanel(); body.Children.Add(col); stripGo = Pill("Stop", StopDeep); stripGo.VerticalAlignment = VerticalAlignment.Center; stripRun = Pill("Open here", delegate { Command(find.Text, true); }); stripRun.VerticalAlignment = VerticalAlignment.Center; stripRun.Margin = new Thickness(0, 0, 6, 0); var sp = new DockPanel { LastChildFill = true }; DockPanel.SetDock(stripGo, Dock1.Right); DockPanel.SetDock(stripRun, Dock1.Right); sp.Children.Add(stripGo); sp.Children.Add(stripRun); sp.Children.Add(stripText);
            strip = new Border { Child = sp, Height = 38, Padding = new Thickness(12, 0, 5, 0), Margin = new Thickness(8, 0, 10, 4), CornerRadius = new CornerRadius(8), Background = Ui.B(20, 168, 196, 255), Visibility = Visibility.Collapsed }; DockPanel.SetDock(strip, Dock1.Top); DockPanel.SetDock(Head, Dock1.Top); col.Children.Add(strip); col.Children.Add(Head); col.Children.Add(stage);
            home = new SmoothScroll(); stage.ClipToBounds = true; over.IsHitTestVisible = true; stage.Children.Add(View); stage.Children.Add(message); stage.Children.Add(home); stage.Children.Add(over); message.Visibility = home.Visibility = Visibility.Collapsed; message.IsHitTestVisible = true;
            side = new Border { Width = 262, Margin = new Thickness(0, 0, 10, 0), CornerRadius = new CornerRadius(11), Background = Ui.B(14, 255, 255, 255), Visibility = Visibility.Collapsed }; SetColumn(side, 1); body.Children.Add(side);
            toastUndo = Pill("Undo", delegate { HideToast(); Undo(); }); toastUndo.Margin = new Thickness(12, 0, 0, 0); toastText.MaxWidth = 420; toastText.TextWrapping = TextWrapping.Wrap; toast = new Border { Child = Ui.Row(toastText, toastUndo), Background = Ui.B(245, 38, 42, 54), BorderBrush = Ui.B(46, 255, 255, 255), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 7, 8, 7), MinHeight = 42, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(12, 0, 12, 12), Visibility = Visibility.Collapsed, RenderTransform = new TranslateTransform() }; SetColumnSpan(toast, 2); body.Children.Add(toast);

            // ---- status
            var st = new DockPanel { Margin = new Thickness(16, 0, 16, 2) }; SetRow(st, 2); Children.Add(st); DockPanel.SetDock(space, Dock1.Right); st.Children.Add(space); st.Children.Add(status);

            View.Opened += Open; View.Menu += delegate(bool on) { Menu(on ? ItemMenu() : BackMenu()); }; View.SelectionChanged += delegate { tell.Stop(); tell.Start(); }; View.DragOut += DragOut; View.Scrolled += PlaceName; Head.Pick += SortBy;
            View.DragEnter += Hovering; View.DragOver += Hovering; View.DragLeave += delegate { View.DropOn(new Point(), false); dragFiles = null; }; View.Drop += Dropped; SizeChanged += delegate { Fit(); };
            settle.Tick += delegate { settle.Stop(); if (closed) return; if (naming != null || Loading) { settle.Start(); return; } if (found || !shell.Awake(this)) { stale = true; return; } Read(Path, true); };
            toastTime.Tick += delegate { HideToast(); }; slow.Tick += delegate { slow.Stop(); if (Loading && !closed) { View.Set(new List<FileItem>(), FilesApp.State.View == "grid", false, false); Say(null, "Opening " + Title + "\u2026", "The drive is taking a moment.", null, null); } }; tell.Tick += delegate { tell.Stop(); Tell(); }; dig.Tick += delegate { dig.Stop(); if (!closed && find.Text.Trim() != "") Deep(); };
        }

        // ---- little builders
        static Border Btn(string g, string tip, Action a) { var b = Ui.Button(Ui.I(g, 13.5), a, tip); b.Width = 32; b.Height = 32; b.Padding = new Thickness(0); b.Margin = new Thickness(1, 0, 1, 0); return b; }
        static Border Field(UIElement c) { return new Border { Child = c, Height = 34, CornerRadius = new CornerRadius(8), Background = Ui.B(16, 255, 255, 255), BorderBrush = Ui.B(22, 255, 255, 255), BorderThickness = new Thickness(1), Cursor = null }; }
        internal static Border Pill(string s, Action a) { var b = Ui.Button(Ui.T(s, 12, null, true), a, null); b.Padding = new Thickness(11, 4, 11, 5); b.BorderBrush = Ui.B(48, 255, 255, 255); b.BorderThickness = new Thickness(1); return b; }
        static void Enable(Border b, bool on) { b.Opacity = on ? 1 : 0.32; b.IsHitTestVisible = on; }
        RECT Near { get { var w = Window.GetWindow(this); return w == null || App.Preview ? new RECT() : N.Rect(new System.Windows.Interop.WindowInteropHelper(w).Handle); } }

        // ---- going somewhere
        public void Go(string path) { Go(path, null); }
        public void Go(string path, string select)
        {
            if (closed) return; if (path != null) FilesApp.Seen(path); if (place > 0 && !Fp.Same(path, Path) && !(path == null && Path == null)) { back.Add(Path); if (back.Count > 100) back.RemoveAt(0); ahead.Clear(); } selectNext = select; Enter(path, 1);
        }
        public void Back() { if (back.Count == 0) return; string p = back[back.Count - 1], was = Path; back.RemoveAt(back.Count - 1); ahead.Add(Path); selectNext = was; Enter(p, -1); }
        public void Ahead() { if (ahead.Count == 0) return; string p = ahead[ahead.Count - 1]; ahead.RemoveAt(ahead.Count - 1); back.Add(Path); Enter(p, 1); }
        public void Up() { if (Path == null) return; string p = Fp.Parent(Path), was = Path; back.Add(Path); ahead.Clear(); selectNext = was; Enter(p, -1); }
        int way;
        void Enter(string p, int dir)
        {
            EndName(false); place++; StopLooking(); way = dir; Path = p; Unwatch(); HideToast(); found = false; if (find.Text != "") { muted = true; find.Text = ""; muted = false; } findOpen = false; strip.Visibility = Visibility.Collapsed; Head.Found = false; hiddenCount = 0; lastFree = -1; slow.Stop();
            Enable(goBack, back.Count > 0); Enable(goAhead, ahead.Count > 0); Enable(goUp, p != null); Enable(newBtn, p != null); Crumbs(); Fit(); if (Moved != null) Moved();
            if (p == null) { ticket++; Loading = false; all = new List<FileItem>(); View.Set(all, false, false, false); Say(null, null, null, null, null); View.Visibility = Head.Visibility = Visibility.Collapsed; home.Visibility = Visibility.Visible; if (homeView == null) { homeView = new FileHome(this); home.Content = homeView; } homeView.Load(); Slide(home); Tell(); space.Text = ""; return; }
            Read(p, false); slow.Start();
        }
        void Slide(FrameworkElement e)
        {
            if (App.Preview || Config.Now.AnimationMs == 0) return; var t = new TranslateTransform(); e.RenderTransform = t; Ui.Fade(e, 0, 1, 0, 190); t.BeginAnimation(TranslateTransform.XProperty, Ui.From(16 * way, 0, 0, 260));
        }
        public void Refresh() { if (found) { Deep(); return; } if (Path == null) { homeView.Load(); return; } Read(Path, true); }
        // The window is in front again: catch up on what could not be watched.
        public void Wake() { if (Path == null) { if ((DateTime.Now - read).TotalSeconds > 20) { read = DateTime.Now; homeView.Load(); } return; } if (Loading || naming != null || found) return; if (stale || !steady && (DateTime.Now - read).TotalSeconds > 3) Read(Path, true); }

        void Read(string path, bool again)
        {
            int my = ++ticket, where = place; stale = false; if (!again) Loading = true; var old = again ? all : null; string key = FilesApp.State.Sort; bool desc = FilesApp.State.Desc, hidden = FilesApp.State.Hidden; var clock = Stopwatch.StartNew(); bool firstDone = false;
            var t = new Thread(delegate()
            {
                FileSystemWatcher w = null; string real = path, select = null; int err = 0, skipped = 0; bool local = false, calm = false; double free = -1; var l = new List<FileItem>();
                try
                {
                    Fp.Quiet(); local = Fp.Kind(path) != 4; calm = FilesApp.Steady(path);
                    if (!again) { uint a = Fp.Attr(path); if (a != Fp.None && (a & 0x10) == 0) { select = Fp.Full(path); real = Fp.Parent(select) ?? path; } else if (a != Fp.None) real = Fp.Full(path); if (calm) w = Watch(real, where); }
                    double next = 45;
                    err = FileList.Read(real, delegate(FileItem i)
                    {
                        if (my != ticket) return false; if (i.Hidden && !hidden) { skipped++; return true; } l.Add(i); if (again || clock.Elapsed.TotalMilliseconds < next) return true;
                        var part = new List<FileItem>(l); FileSort.Sort(part, key, desc); Post(my, delegate { bool k = firstDone; firstDone = true; Show(real, part, 0, skipped, local, true, k); }); next = clock.Elapsed.TotalMilliseconds * 2.5 + 120; return true;
                    });
                    if (my != ticket) { if (w != null) w.Dispose(); return; }
                    if (old != null) { var was = new Dictionary<string, FileItem>(StringComparer.Ordinal); foreach (FileItem i in old) was[i.Name] = i; for (int i = 0; i < l.Count; i++) { FileItem o; if (was.TryGetValue(l[i].Name, out o)) { if (o.Same(l[i])) l[i] = o; else l[i].Prev = o; } } }
                    FileSort.Sort(l, key, desc); if (err == 0 && local) free = FilesApp.Free(real);
                }
                catch (Exception e) { Log.Write("reading a folder: " + e.Message); err = 31; }
                bool same = again && err == 0 && old.Count == l.Count; for (int i = 0; same && i < l.Count; i++) same = ReferenceEquals(old[i], l[i]);
                Post(my, delegate
                {
                    if (!again) { Unwatch(); watch = w; steady = w != null; if (!Fp.Same(real, Path) || real != Path) { Path = real; Crumbs(); if (Moved != null) Moved(); } if (select != null) selectNext = select; } else if (w != null) w.Dispose();
                    slow.Stop(); read = DateTime.Now; ReadMs = clock.Elapsed.TotalMilliseconds; settle.Interval = TimeSpan.FromMilliseconds(Math.Max(250, Math.Min(8000, ReadMs * 4))); lastFree = free; if (same && message.Visibility != Visibility.Visible) { hiddenCount = skipped; Loading = false; After(); Tell(); return; }
                    Loading = false; Show(real, l, err, skipped, local, false, again || firstDone); After(); Tell();
                }, delegate { if (w != null) w.Dispose(); });
            }) { IsBackground = true, Name = "read folder" };
            t.Start();
        }
        void Post(int my, Action a) { Post(my, a, null); }
        void Post(int my, Action a, Action not) { Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(delegate { if (closed || my != ticket) { if (not != null) not(); return; } try { a(); } catch (Exception e) { Log.Write("files: " + e); } })); }

        void Show(string path, List<FileItem> l, int err, int skipped, bool local, bool part, bool keep)
        {
            bool first = home.Visibility == Visibility.Visible || !keep; home.Visibility = Visibility.Collapsed; View.Visibility = Visibility.Visible; slow.Stop(); if (keep) foreach (FileItem i in l) if (i.Prev != null) { i.Sel = i.Prev.Sel; i.Prev = null; }
            all = l; hiddenCount = skipped; View.Local = local; View.Cut = FilesApp.CutNow(); Head.Key = FilesApp.State.Sort; Head.Desc = FilesApp.State.Desc;
            if (err != 0) { View.Set(l, false, false, false); Head.Visibility = Visibility.Collapsed; Say("\uE783", err == 5 ? "No access" : "Can't open this folder", FileList.Why(err), "Try again", delegate { Enter(Path, 1); }); if (first) Slide(message); return; }
            Filter(false, keep); if (first) Slide(View);
        }
        // After a folder was read: select, scroll to or rename what was just made or left.
        void After()
        {
            if (selectNext != null) { string s = selectNext; selectNext = null; View.Pick(new[] { s }, true); } if (pickNext != null) { var p = pickNext; pickNext = null; View.Pick(p, true); }
            if (renameNext != null) { string s = renameNext; renameNext = null; View.Pick(new[] { s }, true); Rename(); }
        }

        // ---- searching. What is in this folder shows at once; the folders below follow while you type (FilesFind.cs).
        bool muted; FileSearch search;
        void Filter(bool typed) { Filter(typed, false); }
        void Filter(bool typed, bool keep)
        {
            string q = find.Text.Trim(); findHint.Visibility = find.Text == "" ? Visibility.Visible : Visibility.Collapsed; findClear.Visibility = find.Text != "" || findOpen && narrow ? Visibility.Visible : Visibility.Collapsed; if (muted) return; bool more = typed && q != "" && !App.Preview;
            if (typed) { StopLooking(); bool was = found; found = false; Head.Found = false; if (was && q == "" && Path != null) Read(Path, true); }
            if (Path == null) { bool h = q == ""; home.Visibility = h ? Visibility.Visible : Visibility.Collapsed; View.Visibility = h ? Visibility.Collapsed : Visibility.Visible; if (h) { strip.Visibility = Head.Visibility = Visibility.Collapsed; Say(null, null, null, null, null); View.Set(all, false, false, false); Tell(); return; } found = true; }
            bool grid = FilesApp.State.View == "grid"; List<FileItem> l = all;
            if (q != "") { l = new List<FileItem>(); foreach (FileItem i in all) if (FileFind.Hit(i.Name, q)) l.Add(i); else i.Sel = false; stripText.Text = more ? "Searching\u2026" : Fp.Count(l.Count, "match").Replace("matchs", "matches") + " in this folder"; stripGo.Visibility = more ? Visibility.Visible : Visibility.Collapsed; bool run = FileCommand.Looks(q); stripRun.Visibility = run ? Visibility.Visible : Visibility.Collapsed; if (run) ((TextBlock)stripRun.Child).Text = "Run " + (q.Length > 24 ? q.Substring(0, 24) + "\u2026" : q) + (Path == null ? "" : " here"); }
            strip.Visibility = q != "" ? Visibility.Visible : Visibility.Collapsed; Say(null, null, null, null, null); Head.Visibility = grid || l.Count == 0 ? Visibility.Collapsed : Visibility.Visible; Head.InvalidateVisual(); View.Set(l, grid, false, keep || typed && q == "");
            if (more) dig.Start(); if (l.Count == 0 && !Loading && !more) { if (q != "") Say("\uE721", "Nothing called \u201C" + q + "\u201D here", "Folders inside this one have not been searched.", null, null); else Say("\uE838", "This folder is empty", hiddenCount > 0 ? Fp.Count(hiddenCount, "hidden item") + " not shown" : "Drop files here, or make something new.", "New folder", delegate { Make(FileOp.Folder); }); } Tell();
        }
        void StopLooking() { dig.Stop(); deep++; if (search != null) { search.Stop(); search = null; } }
        void StopDeep() { bool busy = search != null || dig.IsEnabled; StopLooking(); stripGo.Visibility = Visibility.Collapsed; if (busy) stripText.Text = "Stopped.  " + Fp.Count(View.Items.Count, "result"); }
        void Deep()
        {
            string q = find.Text.Trim(); if (q == "") return; StopLooking(); int my = deep; ticket++; Loading = false; found = true; Head.Found = true; bool hidden = FilesApp.State.Hidden; stripGo.Visibility = Visibility.Visible; stripText.Text = "Searching\u2026"; Say(null, null, null, null, null); var roots = Path == null ? FileFind.Homes() : new List<string> { Path };
            Action<List<FileItem>, int, bool, bool> told = delegate(List<FileItem> l, int folders, bool end, bool cut)
            {
                string key = FilesApp.State.Sort; bool desc = FilesApp.State.Desc; if (key == "name" && !desc) FileFind.Sort(l, q); else FileSort.Sort(l, key, desc);   // the closest name on top, unless you chose another order
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (closed || my != deep) return; bool grid = FilesApp.State.View == "grid"; Head.Visibility = grid || l.Count == 0 ? Visibility.Collapsed : Visibility.Visible; Head.InvalidateVisual(); View.Set(l, grid, true, true); if (end) { search = null; stripGo.Visibility = Visibility.Collapsed; }
                    stripText.Text = end ? (cut ? "The first " : "") + Fp.Count(l.Count, "result") + " in " + Fp.Count(folders, "folder") : "Searching\u2026  " + Fp.Count(l.Count, "result"); if (end && l.Count == 0) Say("\uE721", "Nothing found", "No file or folder below here is called \u201C" + q + "\u201D.", null, null); Tell();
                }));
            };
            search = new FileSearch(roots, q, hidden, all.Where(i => FileFind.Hit(i.Name, q)), told) { UseIndex = !App.Preview }; search.Start();
        }
        // cmd, powershell, wt, notepad...: opens in this folder. A path or a place goes there.
        void Command(string line, bool fromFind) { if (fromFind) { find.Text = ""; findOpen = false; Fit(); } if (edit.Visibility == Visibility.Visible) { edit.Visibility = Visibility.Collapsed; crumbs.Visibility = Visibility.Visible; } View.Focus(); int at = place; FileCommand.Run(line, Path, p => { if (!closed && at == place) Go(p); }, m => Toast(m, false)); }
        public void FocusFind() { findOpen = true; Fit(); find.Focus(); find.SelectAll(); }
        void FindKey(object s, KeyEventArgs e) { if (e.Key == Key.Escape) { e.Handled = true; find.Text = ""; findOpen = false; Fit(); View.Focus(); } else if (e.Key == Key.Enter) { e.Handled = true; if (FileCommand.Looks(find.Text)) Command(find.Text, true); else if (dig.IsEnabled) { dig.Stop(); Deep(); } else if (View.Items.Count > 0) { View.Focus(); View.Only(0); } } else if (e.Key == Key.Down) { e.Handled = true; View.Focus(); if (View.Items.Count > 0) View.Only(0); } }
        public void Try(string q, bool below) { find.Text = q; if (below) Deep(); }   // tests and previews
        public bool Searching { get { return stripText.Text.StartsWith("Searching"); } }

        // ---- message in the middle (empty, no access, slow drive)
        void Say(string icon, string head, string text, string button, Action go)
        {
            message.Children.Clear(); message.Visibility = head == null ? Visibility.Collapsed : Visibility.Visible; if (head == null) return; message.Background = null; var p = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(24, 0, 24, 36) };
            if (icon != null) { var i = Ui.I(icon, 30); i.Foreground = Ui.B(120, 200, 216, 255); p.Children.Add(i.At(0, 0, 0, 14)); } var h = Ui.T(head, 15.5, null, true); h.HorizontalAlignment = HorizontalAlignment.Center; p.Children.Add(h); var t = Ui.T(text, 12.5, Ui.Dim, false); t.TextWrapping = TextWrapping.Wrap; t.TextAlignment = TextAlignment.Center; t.MaxWidth = 380; p.Children.Add(t.At(0, 5, 0, 0));
            if (button != null) { var b = Pill(button, go); b.HorizontalAlignment = HorizontalAlignment.Center; p.Children.Add(b.At(0, 16, 0, 0)); } message.Children.Add(p); if (!App.Preview && Config.Now.AnimationMs > 0) Ui.Fade(message, 0, 1, 0, 200);
        }

        // ---- path bar
        void Crumbs()
        {
            crumbs.Children.Clear(); double room = pathBox.ActualWidth - 16; if (room < 20) return; var l = new List<KeyValuePair<string, string>>(); string icon = "\uE80F"; Place start = null; if (Path != null) foreach (Place p in FilesApp.Places) if (Fp.Under(Path, p.Path) && (start == null || p.Path.Length > start.Path.Length)) start = p;
            for (string p = Path; p != null; p = Fp.Parent(p)) { if (start != null && Fp.Same(p, start.Path)) { l.Insert(0, new KeyValuePair<string, string>(start.Name, p)); break; } l.Insert(0, new KeyValuePair<string, string>(Fp.Name(p), p)); } if (Path == null) l.Add(new KeyValuePair<string, string>("Home", null)); else icon = start != null ? start.Icon : Path.StartsWith("\\\\") ? "\uE968" : "\uEDA2";
            var mark = Ui.I(icon, 12.5).At(7, 0, 3, 0); mark.Foreground = Ui.Dim; crumbs.Children.Add(mark); room -= 24; var parts = new List<Border>(); var widths = new List<double>(); double used = 0;
            foreach (var c in l) { string to = c.Value; bool lastOne = ReferenceEquals(l[l.Count - 1].Value, c.Value); var tx = Ui.T(c.Key, 13, lastOne ? Ui.White : Ui.B(170, 255, 255, 255), lastOne); tx.MaxWidth = Math.Max(60, Math.Min(260, room - 50)); var b = Ui.Button(tx, delegate { if (!Fp.Same(to, Path)) Go(to); else EditPath(); }, null); b.Padding = new Thickness(6, 3, 6, 4); b.Measure(new Size(400, 40)); parts.Add(b); widths.Add(b.DesiredSize.Width + (lastOne ? 1 : 13)); }
            int from = l.Count; while (from > 0 && (from == l.Count || used + widths[from - 1] < room - (from > 1 ? 36 : 0))) { from--; used += widths[from]; }
            if (from > 0) { int n = from; var dots = Ui.Button(Ui.T("\u2026", 13, Ui.Dim, true), null, "Folders above"); dots.Padding = new Thickness(6, 1, 6, 6); dots.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Menu(dots, l.Take(n).Reverse().Select(x => new MenuEntry("\uE8B7", x.Key, null, delegate { Go(x.Value); })).ToList()); }; crumbs.Children.Add(dots); crumbs.Children.Add(Chev()); }
            for (int i = from; i < parts.Count; i++) { crumbs.Children.Add(parts[i]); if (i < parts.Count - 1) crumbs.Children.Add(Chev()); }
        }
        static TextBlock Chev() { var c = Ui.I("\uE76C", 8); c.Foreground = Ui.B(90, 255, 255, 255); c.Width = 12; c.TextAlignment = TextAlignment.Center; return c; }
        public void EditPath() { if (narrow && findOpen) { findOpen = false; Fit(); } edit.Text = Path ?? ""; crumbs.Visibility = Visibility.Collapsed; edit.Visibility = Visibility.Visible; edit.Focus(); edit.SelectAll(); }
        void PathKey(object s, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) { e.Handled = true; View.Focus(); } if (e.Key != Key.Enter) return; e.Handled = true; string t = edit.Text.Trim(); if (t == "" || t.Equals("home", StringComparison.OrdinalIgnoreCase)) { View.Focus(); Go(null); return; }
            Command(t, false);
        }

        // ---- size of the window
        void Fit()
        {
            narrow = ActualWidth > 0 && ActualWidth < 620; bool finding = findOpen || find.Text != ""; bool showFind = !narrow || finding; findHint.Text = Path == null ? "Search your files" : "Search"; findBox.Visibility = showFind ? Visibility.Visible : Visibility.Collapsed; pathBox.Visibility = narrow && showFind ? Visibility.Collapsed : Visibility.Visible; findBtn.Visibility = narrow && !showFind ? Visibility.Visible : Visibility.Collapsed; findBox.Width = narrow ? double.NaN : 196;
            DockPanel.SetDock(findBox, narrow ? Dock1.Left : Dock1.Right); if (narrow) findBox.Width = Math.Max(120, ActualWidth - 3 * 34 - 4 * 34 - 34); findClear.Visibility = find.Text != "" || findOpen && narrow ? Visibility.Visible : Visibility.Collapsed;
            Glyph(viewBtn, FilesApp.State.View == "grid" ? "\uE8FD" : "\uF0E2"); Enable(viewBtn, Path != null); bool room = ActualWidth >= 640; Enable(sideBtn, room && Path != null); bool d = FilesApp.State.Details && room && Path != null; if (d != (side.Visibility == Visibility.Visible)) { side.Visibility = d ? Visibility.Visible : Visibility.Collapsed; if (d) { if (info == null) side.Child = info = new FileInfoPane(); Tell(); if (!App.Preview && Config.Now.AnimationMs > 0) { var t = new TranslateTransform(); side.RenderTransform = t; Ui.Fade(side, 0, 1, 0, 200); t.BeginAnimation(TranslateTransform.XProperty, Ui.From(18, 0, 0, 260)); } } }
        }
        static void Glyph(Border b, string g) { ((TextBlock)b.Child).Text = g; }
        public void SetView(string v) { FilesApp.State.View = v; foreach (FilesPane p in FilesApp.Panes()) p.Restyle(); }
        public void ToggleDetails() { FilesApp.State.Details = !FilesApp.State.Details; Fit(); }
        void Restyle() { Fit(); if (Path != null && message.Visibility != Visibility.Visible) { bool g = FilesApp.State.View == "grid"; Head.Visibility = g ? Visibility.Collapsed : Visibility.Visible; View.Set(View.Items, g, found, true); way = 0; Slide(View); } }
        public void SortBy(string k) { if (FilesApp.State.Sort == k) FilesApp.State.Desc = !FilesApp.State.Desc; else { FilesApp.State.Sort = k; FilesApp.State.Desc = k == "date" || k == "size"; } Head.Key = k; Head.Desc = FilesApp.State.Desc; Head.InvalidateVisual(); if (found) { var l = new List<FileItem>(View.Items); FileSort.Sort(l, k, Head.Desc); View.Set(l, View.Grid, true, true); } else if (Path != null) Read(Path, true); }

        // ---- status and details
        void Tell()
        {
            if (closed) return; if (Path == null && !found) { status.Text = ""; return; } int n = 0, folders = 0; long size = 0; FileItem one = null; foreach (FileItem i in View.Items) if (i.Sel) { n++; one = i; if (i.Folder) folders++; else size += i.Size; }
            string s = Fp.Count(View.Items.Count, "item"); if (n > 0) s += "   \u00B7   " + n.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture) + " selected" + (folders < n ? "   \u00B7   " + Fp.Size(size) : ""); else if (hiddenCount > 0 && !found) s += "   \u00B7   " + hiddenCount + " hidden"; if (Loading) s = "Reading\u2026   " + s; status.Text = message.Visibility == Visibility.Visible && View.Items.Count == 0 ? "" : s; space.Text = lastFree >= 0 && !narrow ? Fp.Size((long)lastFree) + " free" : "";
            if (side.Visibility == Visibility.Visible && info != null) info.Show(one, n, folders, size, Path, View.Items.Count, View.Local);
        }

        // ---- opening
        public void Open(FileItem i) { if (i.Folder) { Go(i.Path); return; } FileRun.Open(i, false, t => Go(t), m => Toast(m, false)); }
        void OpenAll() { var l = View.Selected; if (l.Count == 0) return; if (l.Count == 1) { Open(l[0]); return; } if (l.Count > 15) { Toast("That is a lot at once. Select 15 items or fewer to open them together.", false); return; } foreach (FileItem i in l) if (i.Folder) shell.Tab(i.Path, false); else Open(i); }

        // ---- changing things; every one of these ends in FileOps, which hands it to Windows
        void Do(FileJob j, Action<FileResult> then)
        {
            j.Near = Near; j.Done = r => { if (r.Error != null) FilesApp.Tell(this, r.Error, false); then(r); foreach (FilesPane p in FilesApp.Panes()) if (p.Path != null && !p.found && (p == this || !p.steady)) p.Read(p.Path, true); }; FileOps.Run(j);
        }
        static string Names(List<string> l) { return l.Count == 1 ? "\u201C" + Fp.Name(l[0]) + "\u201D" : Fp.Count(l.Count, "item"); }
        public void Make(FileOp what) { if (Path == null) return; if (found) { find.Text = ""; } Do(new FileJob { Op = what, To = Path, Name = what == FileOp.Folder ? "New folder" : "New text file.txt" }, r => { if (r.Made.Count > 0) renameNext = r.Made[0]; }); }
        public void Trash(bool forGood)
        {
            var l = View.Selected.Select(i => i.Path).ToList(); if (l.Count == 0) return;
            Do(new FileJob { Op = forGood ? FileOp.Delete : FileOp.Recycle, From = l }, r => { if (found) foreach (FileItem i in View.Items.ToList()) if (l.Contains(i.Path)) { Deep(); break; } if (r.Error == null && r.Undo != null) Toast((r.Undo.Pairs.Count == 1 ? Names(l) : Fp.Count(r.Undo.Pairs.Count, "item")) + " moved to the Recycle Bin", true); });
        }
        void Transfer(FileOp op, List<string> l, string to)
        {
            bool here = l.All(p => Fp.Same(Fp.Parent(p), to)); if (op == FileOp.Move && here) return; FilesPane me = this;
            Do(new FileJob { Op = op, From = l, To = to, KeepBoth = here }, r => { if (r.Made.Count > 0 && Fp.Same(to, Path)) pickNext = new HashSet<string>(r.Made, StringComparer.OrdinalIgnoreCase); if (r.Error == null && r.Ok) Toast((op == FileOp.Copy ? "Copied " : "Moved ") + Names(l) + (Fp.Same(to, Path) ? "" : " to \u201C" + Fp.Name(to) + "\u201D"), r.Undo != null); });
        }
        public void Undo() { if (!FileOps.Undo(Near, delegate(FileResult r, FileUndo u) { Toast(r.Error ?? (r.Ok ? "Undone" : "Undo was stopped"), false); foreach (FilesPane p in FilesApp.Panes()) if (p.Path != null && !p.found) { if (p == this && r.Made.Count > 0) p.pickNext = new HashSet<string>(r.Made, StringComparer.OrdinalIgnoreCase); p.Read(p.Path, true); } })) Toast("There is nothing to undo.", false); }

        public void Copy(bool cut)
        {
            var l = View.Selected.Select(i => i.Path).ToArray(); if (l.Length == 0) return;
            try { var d = Data(l); d.SetData("Preferred DropEffect", new MemoryStream(BitConverter.GetBytes(cut ? 2 : 5))); d.SetText(string.Join("\r\n", l)); Clipboard.SetDataObject(d, true); FilesApp.SetCut(cut ? l : null); }
            catch (Exception e) { Log.Write("copy files: " + e.Message); Toast("Another program is using the clipboard. Try again.", false); }
        }
        static DataObject Data(string[] l) { var d = new DataObject(); d.SetData(DataFormats.FileDrop, l); return d; }
        public static bool CanPaste { get { return Sh.IsClipboardFormatAvailable(15); } }
        public void Paste(string to)
        {
            if (to == null || !CanPaste) return;
            try
            {
                IDataObject d = Clipboard.GetDataObject(); var l = d == null ? null : d.GetData(DataFormats.FileDrop) as string[]; if (l == null || l.Length == 0) return; var m = d.GetData("Preferred DropEffect") as MemoryStream; bool move = m != null && m.Length >= 4 && (BitConverter.ToInt32(m.ToArray(), 0) & 3) == 2;
                uint stamp = Sh.GetClipboardSequenceNumber(); if (move) { var gone = l; Do2(l.ToList(), to, delegate { if (Sh.GetClipboardSequenceNumber() == stamp) { try { Clipboard.Clear(); } catch { } } FilesApp.SetCut(null); }); } else Transfer(FileOp.Copy, l.ToList(), to);
            }
            catch (Exception e) { Log.Write("paste files: " + e.Message); Toast("The clipboard could not be read. Try again.", false); }
        }
        void Do2(List<string> l, string to, Action after) { if (l.All(p => Fp.Same(Fp.Parent(p), to))) { FilesApp.SetCut(null); return; } Do(new FileJob { Op = FileOp.Move, From = l, To = to }, r => { if (r.Made.Count > 0 && Fp.Same(to, Path)) pickNext = new HashSet<string>(r.Made, StringComparer.OrdinalIgnoreCase); if (r.Ok) { after(); Toast("Moved " + Names(l), r.Undo != null); } }); }
        void Text(string s) { try { Clipboard.SetDataObject(s, true); } catch { Toast("Another program is using the clipboard. Try again.", false); } }

        // ---- renaming in place
        public void Rename()
        {
            EndName(false); var l = View.Selected; if (l.Count != 1) return; int i = View.Items.IndexOf(l[0]); View.Show(i, false); named = l[0]; View.Hide = named; View.Redraw();
            naming = FilesApp.Box(); naming.Text = named.Label; naming.FontSize = View.Grid ? 12 : 13; naming.Background = Ui.B(255, 32, 36, 48); naming.BorderBrush = Ui.B(200, 168, 196, 255); naming.BorderThickness = new Thickness(1); naming.Padding = new Thickness(View.Grid ? 2 : 1, 3, 4, 3); naming.VerticalContentAlignment = VerticalAlignment.Center; if (View.Grid) naming.TextAlignment = TextAlignment.Center; naming.MaxLength = 250;
            TextBox box = naming; naming.PreviewKeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter) { e.Handled = true; EndName(true); View.Focus(); } else if (e.Key == Key.Escape) { e.Handled = true; EndName(false); View.Focus(); } }; naming.LostKeyboardFocus += delegate { if (naming == box) EndName(true); };
            over.Children.Add(naming); PlaceName(); int dot = named.Folder ? -1 : named.Label.LastIndexOf('.'); naming.Focus(); if (dot > 0) naming.Select(0, dot); else naming.SelectAll();
        }
        void PlaceName() { if (naming == null) return; int i = View.Items.IndexOf(named); if (i < 0) return; Rect r = View.NameRect(i); Canvas.SetLeft(naming, r.X); Canvas.SetTop(naming, r.Y); naming.Width = r.Width; naming.Height = r.Height; }
        void EndName(bool save)
        {
            if (naming == null) return; string text = naming.Text.Trim(), was = named.Label; FileItem f = named; var box = naming; naming = null; named = null; over.Children.Remove(box); View.Hide = null; View.Redraw(); if (!save || text == was || text == "") return;
            string full = text + (f.Name.Length > f.Label.Length ? f.Name.Substring(f.Label.Length) : ""), bad = FileOps.BadName(full); if (bad != null) { Toast(bad, false); return; }
            Do(new FileJob { Op = FileOp.Rename, From = new List<string> { f.Path }, Name = full }, r => { if (r.Made.Count > 0) pickNext = new HashSet<string>(r.Made, StringComparer.OrdinalIgnoreCase); if (r.Ok && !Fp.Ext(full).Equals(Fp.Ext(f.Name), StringComparison.OrdinalIgnoreCase) && !f.Folder) Toast("The ending of the name changed, so it may open differently.", r.Undo != null); if (found) Deep(); });
        }

        // ---- dragging
        string[] dragFiles; static string dragFrom;
        void DragOut()
        {
            var l = View.Selected.Select(i => i.Path).ToArray(); if (l.Length == 0) return; dragFrom = Path; try { DragDrop.DoDragDrop(View, Data(l), DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link); } catch (Exception e) { Log.Write("drag: " + e.Message); } dragFrom = null; if (!steady && Path != null) { settle.Stop(); settle.Start(); }   // Halo never removes the originals itself: whoever takes a moved file does that
        }
        string DropPlace(DragEventArgs e, out DragDropEffects fx)
        {
            fx = DragDropEffects.None; if (Path == null || found && View.DropOn(e.GetPosition(View), true) == null) return null; if (dragFiles == null) { try { dragFiles = e.Data.GetData(DataFormats.FileDrop) as string[]; } catch { } if (dragFiles == null) dragFiles = new string[0]; } if (dragFiles.Length == 0) return null;
            FileItem on = View.DropOn(e.GetPosition(View), true); string to = on == null ? Path : on.Path; if (on != null && dragFiles.Any(p => Fp.Same(p, to))) { View.DropOn(new Point(), false); return null; } if (dragFiles.Any(p => Fp.Under(to, p))) return null;
            bool ctrl = e.KeyStates.HasFlag(DragDropKeyStates.ControlKey), shift = e.KeyStates.HasFlag(DragDropKeyStates.ShiftKey), move = shift || !ctrl && string.Equals(Fp.Root(dragFiles[0]), Fp.Root(to), StringComparison.OrdinalIgnoreCase); if (move && !e.AllowedEffects.HasFlag(DragDropEffects.Move)) move = false; if (move && dragFiles.All(p => Fp.Same(Fp.Parent(p), to))) return null; fx = move ? DragDropEffects.Move : DragDropEffects.Copy; return to;
        }
        void Hovering(object s, DragEventArgs e) { DragDropEffects fx; try { DropPlace(e, out fx); } catch { fx = DragDropEffects.None; } e.Effects = fx & e.AllowedEffects; e.Handled = true; }
        void Dropped(object s, DragEventArgs e)
        {
            e.Handled = true; try
            {
                dragFiles = null; DragDropEffects fx; string to = DropPlace(e, out fx); var l = dragFiles == null ? null : dragFiles.ToList(); dragFiles = null; View.DropOn(new Point(), false); e.Effects = DragDropEffects.None; if (to == null || l == null || l.Count == 0) return; Transfer(fx == DragDropEffects.Move ? FileOp.Move : FileOp.Copy, l, to);
                if (fx == DragDropEffects.Copy) e.Effects = DragDropEffects.Copy;   // after a move the answer stays "nothing", so the other program never deletes the originals: Windows' move already took care of them
                string temp = Environment.GetEnvironmentVariable("TEMP"); if (dragFrom == null && fx == DragDropEffects.Copy && temp != null && l.Any(p => Fp.Under(p, temp))) { var frame = new DispatcherFrame(); var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) }; t.Tick += delegate { if (!FileOps.Busy) frame.Continue = false; }; t.Start(); Dispatcher.PushFrame(frame); t.Stop(); }   // archive programs delete their temporary files as soon as the drop returns
            }
            catch (Exception x) { Log.Write("drop: " + x.Message); }
        }

        // ---- menus
        void Menu(List<MenuEntry> l) { POINT p; N.GetCursorPos(out p); Point m = View.IsKeyboardFocused && !View.IsMouseOver ? View.PointToScreen(View.MenuPoint()) : new Point(p.X, p.Y); HaloMenu.Show((int)m.X, (int)m.Y, l); }
        void Menu(FrameworkElement under, List<MenuEntry> l) { if (App.Preview) return; Point p = under.PointToScreen(new Point(0, under.ActualHeight + 6)); HaloMenu.Show((int)p.X, (int)p.Y, l); }
        public void KeyMenu() { if (App.Preview || Path == null && !found) return; Point m = View.PointToScreen(View.MenuPoint()); HaloMenu.Show((int)m.X, (int)m.Y, View.Selected.Count > 0 ? ItemMenu() : BackMenu()); }
        List<MenuEntry> NewMenu() { return new List<MenuEntry> { new MenuEntry("\uE8F4", "Folder", "Ctrl+Shift+N", delegate { Make(FileOp.Folder); }), new MenuEntry("\uE8A5", "Text file", null, delegate { Make(FileOp.File); }) }; }
        List<MenuEntry> SortMenu() { return new[] { "name", "date", "type", "size" }.Select(k => new MenuEntry("", k == "name" ? "Name" : k == "date" ? "Date modified" : k == "type" ? "Type" : "Size", null, delegate { SortBy(k); }) { Checked = FilesApp.State.Sort == k }).ToList(); }
        public List<MenuEntry> ViewMenu()
        {
            var u = FileOps.LastUndo; return new List<MenuEntry> { new MenuEntry("\uE8CB", "Sort by", null, null) { Sub = SortMenu(), Off = Path == null }, new MenuEntry("\uE7B3", "Show hidden files", "Ctrl+H", Hidden) { Checked = FilesApp.State.Hidden }, MenuEntry.Rule, new MenuEntry("\uE8B3", "Select all", "Ctrl+A", View.All) { Off = Path == null }, new MenuEntry("\uE7A7", "Undo", "Ctrl+Z", Undo) { Off = u == null }, new MenuEntry("\uE72C", "Refresh", "F5", Refresh), MenuEntry.Rule, new MenuEntry("\uE710", "New tab", "Ctrl+T", delegate { shell.Tab(null, true); }), new MenuEntry("\uE78B", "New window", "Ctrl+N", delegate { Files.Open(Path); }) };
        }
        public void Hidden() { FilesApp.State.Hidden = !FilesApp.State.Hidden; foreach (FilesPane p in FilesApp.Panes()) if (p.Path != null && !p.found) p.Read(p.Path, true); }
        public List<MenuEntry> ItemMenu()
        {
            var l = View.Selected; var m = new List<MenuEntry>(); if (l.Count == 0) return BackMenu(); FileItem f = l[0]; bool one = l.Count == 1, program = one && (f.Ext == ".exe" || f.Ext == ".bat" || f.Ext == ".cmd" || f.Ext == ".msi" || f.Ext == ".lnk"); string dir = f.Dir; var names = l.Where(i => i.Dir == dir).Select(i => i.Name).ToList(); bool together = names.Count == l.Count;
            m.Add(new MenuEntry(f.Folder ? "\uE838" : "\uE8E5", one ? "Open" : "Open " + l.Count + " items", "Enter", OpenAll));
            if (one && f.Folder) { m.Add(new MenuEntry("\uE8B4", "Open in new tab", null, delegate { shell.Tab(f.Path, true); })); m.Add(new MenuEntry("\uE78B", "Open in new window", null, delegate { Files.Open(f.Path); })); }
            if (one && !f.Folder) { if (found) m.Add(new MenuEntry("\uE8DA", "Open its folder", null, delegate { Go(f.Dir, f.Path); })); if (f.Ext != ".exe" && f.Ext != ".lnk") m.Add(new MenuEntry("\uE7AC", "Open with\u2026", null, delegate { FileRun.OpenWith(f.Path, s => Toast(s, false)); })); if (program) m.Add(new MenuEntry("\uE7EF", "Run as administrator", null, delegate { FileRun.Open(f, true, null, s => Toast(s, false)); })); }
            m.Add(MenuEntry.Rule); m.Add(new MenuEntry("\uE8C6", "Cut", "Ctrl+X", delegate { Copy(true); })); m.Add(new MenuEntry("\uE8C8", "Copy", "Ctrl+C", delegate { Copy(false); })); if (one && f.Folder && CanPaste) m.Add(new MenuEntry("\uE77F", "Paste into this folder", null, delegate { Paste(f.Path); })); m.Add(new MenuEntry("\uE71B", "Copy path", "Ctrl+Shift+C", CopyPath)); m.Add(MenuEntry.Rule);
            if (one) m.Add(new MenuEntry("\uE8AC", "Rename", "F2", Rename)); m.Add(new MenuEntry("\uE74D", "Move to Recycle Bin", "Del", delegate { Trash(false); }) { Danger = true }); m.Add(MenuEntry.Rule);
            if (one) { bool pin = FilesApp.Pinned(f.Path); m.Add(new MenuEntry(pin ? "\uE8D9" : "\uE734", pin ? "Remove from favourites" : "Add to favourites", null, delegate { FilesApp.Pin(f.Path, !pin, !f.Folder); })); } if (one && f.Folder) { m.Add(new MenuEntry("\uE756", "Open terminal here", null, delegate { FileRun.Terminal(f.Path, s => Toast(s, false)); })); }
            m.Add(new MenuEntry("\uEC50", "Show in Windows File Explorer", null, delegate { FileRun.Reveal(f.Path, true, s => Toast(s, false)); })); m.Add(new MenuEntry("\uE712", "More options", "Shift+F10", delegate { WindowsMenu(dir, names); }) { Off = !together }); m.Add(new MenuEntry("\uE946", "Properties", "Alt+Enter", Properties) { Off = !together }); return m;
        }
        public List<MenuEntry> BackMenu()
        {
            if (Path == null) return ViewMenu(); string p = Path; bool pin = FilesApp.Pinned(p); var u = FileOps.LastUndo; bool grid = FilesApp.State.View == "grid"; return new List<MenuEntry> { new MenuEntry("\uE710", "New", null, null) { Sub = NewMenu() }, new MenuEntry("\uE77F", "Paste", "Ctrl+V", delegate { Paste(p); }) { Off = !CanPaste }, new MenuEntry("\uE7A7", "Undo", "Ctrl+Z", Undo) { Off = u == null }, MenuEntry.Rule,
                new MenuEntry("\uE8FD", "View", null, null) { Sub = new List<MenuEntry> { new MenuEntry("\uE8FD", "List", "Ctrl+1", delegate { SetView("list"); }) { Checked = !grid }, new MenuEntry("\uF0E2", "Grid", "Ctrl+2", delegate { SetView("grid"); }) { Checked = grid }, MenuEntry.Rule, new MenuEntry("\uE7B3", "Hidden files", "Ctrl+H", Hidden) { Checked = FilesApp.State.Hidden }, new MenuEntry("\uE946", "Details", "Alt+P", ToggleDetails) { Checked = FilesApp.State.Details } } }, new MenuEntry("\uE8CB", "Sort by", null, null) { Sub = SortMenu() }, new MenuEntry("\uE72C", "Refresh", "F5", Refresh), MenuEntry.Rule,
                new MenuEntry(pin ? "\uE8D9" : "\uE734", pin ? "Remove from favourites" : "Add to favourites", null, delegate { FilesApp.Pin(p, !pin, false); }), new MenuEntry("\uE756", "Open terminal here", null, delegate { FileRun.Terminal(p, s => Toast(s, false)); }), new MenuEntry("\uEC50", "Show in Windows File Explorer", null, delegate { FileRun.Reveal(p, false, s => Toast(s, false)); }), new MenuEntry("\uE712", "More options", null, delegate { WindowsMenu(p, new List<string>()); }), new MenuEntry("\uE946", "Properties", null, delegate { ShellHost.Properties(p, new List<string>(), c => { }); }) };
        }
        public void CopyPath() { var l = View.Selected; string s = l.Count == 0 ? Path : string.Join("\r\n", l.Select(i => i.Path)); if (s != null) { Text(s); Toast("Path copied", false); } }
        public void Properties() { var l = View.Selected; if (Path == null && l.Count == 0) return; string dir = l.Count == 0 ? Path : l[0].Dir; ShellHost.Properties(dir, l.Where(i => i.Dir == dir).Select(i => i.Name).ToList(), c => { if (c != 0) Toast("Windows could not show the properties.", false); }); }
        void WindowsMenu(string dir, List<string> names) { POINT p; N.GetCursorPos(out p); ShellHost.Menu(dir, names, p.X, p.Y, Keyboard.Modifiers.HasFlag(ModifierKeys.Shift), delegate(int c) { if (closed) return; if (c == ShellHost.OpenFolder && names.Count == 1) Go(Fp.Join(dir, names[0])); else { if (c != 0) Toast("Windows' own menu stopped working. Nothing in Halo was affected.", false); if (Path != null && !found) Read(Path, true); } }); }

        // ---- a line at the bottom that says what happened
        public void Toast(string s, bool undo)
        {
            if (closed) return; toastText.Text = s; toastText.MaxWidth = Math.Max(160, Math.Min(460, ActualWidth - 150)); toastUndo.Visibility = undo ? Visibility.Visible : Visibility.Collapsed; toast.Padding = new Thickness(14, 7, undo ? 8 : 14, 7); toast.BeginAnimation(OpacityProperty, null); toast.Opacity = 1; bool was = toast.Visibility == Visibility.Visible; toast.Visibility = Visibility.Visible; toastTime.Stop(); toastTime.Start();
            if (!was && !App.Preview && Config.Now.AnimationMs > 0) { Ui.Fade(toast, 0, 1, 0, 160); toast.RenderTransform.BeginAnimation(TranslateTransform.YProperty, Ui.From(16, 0, 0, 300)); }
        }
        void HideToast() { toastTime.Stop(); if (toast.Visibility != Visibility.Visible) return; if (App.Preview || Config.Now.AnimationMs == 0) { toast.Visibility = Visibility.Collapsed; return; } var a = Ui.Ease(0, 180); a.Completed += delegate { if (toast.Opacity < 0.05 && !toastTime.IsEnabled) toast.Visibility = Visibility.Collapsed; }; toast.BeginAnimation(OpacityProperty, a); }

        // ---- keys (from the window); true = used
        public bool Press(Key k, bool ctrl, bool shift, bool alt, bool repeat)
        {
            if (alt) { if (k == Key.Left) Back(); else if (k == Key.Right) Ahead(); else if (k == Key.Up) Up(); else if (k == Key.P) ToggleDetails(); else if (k == Key.Enter) Properties(); else return false; return true; }
            if (ctrl && (k == Key.L)) { EditPath(); return true; } if (ctrl && k == Key.F) { FocusFind(); return true; } if (k == Key.F5) { Refresh(); return true; }
            if (Keyboard.FocusedElement is TextBox) return false; if (k == Key.Back) { Back(); return true; } if (Path == null && !found) return false;
            if (ctrl && shift) { if (k == Key.N) { if (!repeat) Make(FileOp.Folder); } else if (k == Key.C) CopyPath(); else return false; return true; }
            if (ctrl) { if (k == Key.C) Copy(false); else if (k == Key.X) Copy(true); else if (k == Key.V) { if (!repeat && !found) Paste(Path); } else if (k == Key.Z) { if (!repeat) Undo(); } else if (k == Key.A) View.All(); else if (k == Key.H) Hidden(); else if (k == Key.D1) SetView("list"); else if (k == Key.D2) SetView("grid"); else return false; return true; }
            if (k == Key.Enter) { if (!repeat) OpenAll(); return true; } if (k == Key.F2) { Rename(); return true; } if (k == Key.Delete) { if (!repeat) Trash(shift); return true; }
            if (k == Key.Apps || k == Key.F10 && shift) { KeyMenu(); return true; } if (k == Key.Escape) { if (find.Text != "") find.Text = ""; else View.Clear(); return true; } return false;
        }

        // ---- live changes
        FileSystemWatcher Watch(string dir, int where)
        {
            if (dir.Length > 240) return null; FileSystemWatcher w = null; int asked = 0;
            try
            {
                w = new FileSystemWatcher(dir) { NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size, InternalBufferSize = 16384 };
                Action hit = delegate { if (Interlocked.Exchange(ref asked, 1) == 1) return; Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate { Interlocked.Exchange(ref asked, 0); if (closed || where != place || settle.IsEnabled) return; settle.Start(); })); };
                w.Changed += delegate { hit(); }; w.Created += delegate { hit(); }; w.Deleted += delegate { hit(); }; w.Renamed += delegate { hit(); }; w.Error += delegate { hit(); }; w.EnableRaisingEvents = true; return w;
            }
            catch { if (w != null) w.Dispose(); return null; }
        }
        void Unwatch() { settle.Stop(); var w = watch; watch = null; steady = false; if (w != null) ThreadPool.QueueUserWorkItem(delegate { try { w.Dispose(); } catch { } }); }
        public void Sleep() { stale = true; Unwatch(); }   // nobody can see this tab
        public void Resume() { if (Path != null && !Loading && stale) { place++; int where = place; string p = Path; Unwatch(); ThreadPool.QueueUserWorkItem(delegate { var w = FilesApp.Steady(p) ? Watch(p, where) : null; Dispatcher.BeginInvoke(new Action(delegate { if (closed || where != place || w == null) { if (w != null) w.Dispose(); return; } watch = w; steady = true; })); }); Read(p, true); } }
        public void Recut() { var c = FilesApp.CutNow(); if (!ReferenceEquals(c, View.Cut)) { View.Cut = c; View.Redraw(); } }
        public void Close() { closed = true; ticket++; StopLooking(); place++; Unwatch(); slow.Stop(); tell.Stop(); toastTime.Stop(); naming = null; all = new List<FileItem>(); View.Close(); if (info != null) info.Close(); if (homeView != null) homeView.Close(); }
    }
    static class Dock1 { public const System.Windows.Controls.Dock Left = System.Windows.Controls.Dock.Left, Right = System.Windows.Controls.Dock.Right, Top = System.Windows.Controls.Dock.Top; }   // Halo has a Dock of its own
}

using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Threading; using System.Threading.Tasks; using System.Windows; using System.Windows.Controls; using System.Windows.Input; using System.Windows.Interop; using System.Windows.Media; using System.Windows.Threading;
namespace Halo
{
    // The setup screen on the real screen. Halo itself runs behind it, so what is chosen can be used at once.
    public static class Setup
    {
        static SetupWindow open; static bool asked; public static bool IsOpen { get { return open != null; } }
        public static bool Asked(string arg) { if (arg != "--setup") return false; asked = true; return true; }   // "Halo.exe --setup" while Halo does not run yet
        // From App.Begin. A fresh start opens it only when the installer asked for it.
        public static void Begin()
        {
            if (App.Preview) return; Lite.Begin(); SetupPins.Begin(); Burner.Watch(); Task.Run(new Action(PowerKeep.Once));
            if (asked && !App.Preview) { asked = false; Open(); }
        }
        public static void Open() { Open(null); }
        public static void Open(string step)   // at one of its steps
        {
            if (App.Preview) return; if (open != null) { open.To(step); open.Front(); return; } if (Flyout.Open != null) Flyout.Open.Shut();
            try { open = new SetupWindow(Takeover.Here()); open.Closed += delegate { open = null; Watch(); }; open.To(step); open.Begin(); } catch (Exception e) { Log.Write("setup: " + e); if (open != null) { var w = open; open = null; w.Close(); } }
        }
        // Everything that must notice the new choices. The bar and dock are built again behind the screen.
        internal static void Live(List<string> bad)
        {
            Action<string, Action> one = (n, a) => { try { a(); } catch (Exception e) { Log.Write("setup, " + n + ": " + e.Message); } };
            one("taskbar", () => { if (Config.Now.HideWindowsTaskbar) Taskbar.Apply(); else Taskbar.Restore(); }); one("notifications", Notify.Gate); one("key sounds", KeySound.Apply); one("lock screen", () => { LockShow.Apply(); LockArt.Prepare(); }); one("weather", Weather.Refresh); one("sign-in", SignInFeed.Write); one("bar", App.Rebuild);
        }
        // When the screen is closed while apps are still being installed: one quiet message at the end.
        static bool watching; static void Watch()
        {
            SetupQueue q = SetupQueue.Main; if (!q.Busy || watching) return; watching = true; Dispatcher ui = Dispatcher.CurrentDispatcher; Action look = null;
            look = delegate { if (q.Busy) return; q.Changed -= look; ui.BeginInvoke(new Action(delegate { if (!watching) return; watching = false; if (IsOpen) return; string t = Summary(q.Jobs); Toast.Offer(new List<Note> { new Note { App = "Halo", Title = "Your apps are done", Text = t, At = DateTime.Now, Fresh = true } }); })); }; q.Changed += look; look();
        }
        internal static string Summary(List<SetupJob> l)
        {
            int done = l.Count(j => j.State == SetupState.Done); var bad = l.Where(j => j.State == SetupState.Failed).ToList(); if (bad.Count == 0) return done == 1 ? l.First(j => j.State == SetupState.Done).Name + " is ready" : done + " apps are ready";
            return done + " ready. Not done: " + string.Join(", ", bad.Take(3).Select(j => j.Name)) + (bad.Count > 3 ? " and " + (bad.Count - 3) + " more" : "") + ". Run the setup again to see why";
        }
        // Settings > Halo
        internal static void Card(SetPage p) { p.Section("Setup"); p.Card(new SetLine("\uE9E9", "Run setup again", "Colours, animations, parts of Halo, apps to install and Windows apps to remove", SetTap.Button("Open", Open, 0))); }
    }

    // Covers one screen. On top while you use it; it steps back as soon as another window, such as an installer or Windows itself, needs you.
    class SetupWindow : GlassWindow
    {
        readonly SetupView view; bool closing; public void To(string step) { if (step != null) view.To(step); }
        public SetupWindow(Mon m) : base(m)
        {
            NoActivate = false; ShowActivated = true; Radius = 8; Shade = 0xE81C1614; Title = "Halo setup"; bool first = !File.Exists(Path.Combine(Config.Dir, "setup-done.txt")) && File.Exists(Path.Combine(Config.Dir, "setup-first.txt"));
            view = new SetupView(SetupQueue.Main, first) { OnClose = Shut, Applied = bad => { Setup.Live(bad); Mark(); if (first) SetupSwap.Run(); } }; Content = view; KeyboardNavigation.SetTabNavigation(view, KeyboardNavigationMode.Cycle);
            PreviewKeyDown += delegate(object s, KeyEventArgs e) { Key k = e.Key == Key.System ? e.SystemKey : e.Key; if (view.Key(k, Keyboard.Modifiers)) e.Handled = true; };
            view.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { if (e.GetPosition(view).Y < 70 && e.ButtonState == MouseButtonState.Pressed) try { DragMove(); } catch (InvalidOperationException) { } };
            Deactivated += delegate { if (!closing) Dispatcher.BeginInvoke(new Action(Back), DispatcherPriority.Background); }; Activated += delegate { if (H != IntPtr.Zero && !closing) N.SetWindowPos(H, new IntPtr(-1), 0, 0, 0, 0, N.NOSIZE | N.NOMOVE | N.NOACTIVATE); };
        }
        static void Mark() { try { File.WriteAllText(Path.Combine(Config.Dir, "setup-done.txt"), DateTime.Now.ToString("s")); File.Delete(Path.Combine(Config.Dir, "setup-first.txt")); } catch (Exception e) { Log.Write("setup: " + e.Message); } }
        // Behind the window that is in front now, but in front of the rest.
        void Back()
        {
            IntPtr f = N.GetForegroundWindow(); if (closing || f == IntPtr.Zero || f == H || N.Pid(f) == N.Pid(H)) return; N.SetWindowPos(H, new IntPtr(-2), 0, 0, 0, 0, N.NOSIZE | N.NOMOVE | N.NOACTIVATE);
            if ((N.GetLong(f, -20).ToInt64() & 8) == 0) N.SetWindowPos(H, f, 0, 0, 0, 0, N.NOSIZE | N.NOMOVE | N.NOACTIVATE);
        }
        public void Begin() { Alpha = 0; int w = Math.Min(Px(1080), M.Work.W - 40), h = Math.Min(Px(760), M.Work.H - 40), x = (M.Work.L + M.Work.R - w) / 2, y = (M.Work.T + M.Work.B - h) / 2; var r = new RECT(x, y, x + w, y + h); Left = x / M.Scale; Top = y / M.Scale; Width = w / M.Scale; Height = h / M.Scale; Place(r); Show(); Place(r); N.Focus(H); Activate(); Fade(0, 1, 260, null); }
        public void Front() { N.Focus(H); Activate(); }
        void Shut() { if (closing) return; closing = true; IsHitTestVisible = false; bool tour = view.Finished; Fade(1, 0, 200, delegate { Close(); if (tour) Tour.Open(); }); }
        protected override void OnClosed(EventArgs e) { closing = true; view.Gone(); base.OnClosed(e); }
    }

    // The small window of HaloSetup.exe and of "Uninstall": the only thing this program does when it is not installed.
    class SetupCard : Window
    {
        readonly StackPanel body = new StackPanel(); public Border Root; bool busy;
        public SetupCard()
        {
            Title = "Halo"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; AllowsTransparency = true; Background = Brushes.Transparent; SizeToContent = SizeToContent.WidthAndHeight; WindowStartupLocation = WindowStartupLocation.CenterScreen; FontFamily = Ui.Font; Foreground = Ui.White; UseLayoutRounding = true; ShowInTaskbar = true; SetPaint.Fresh();
            Content = Root = Frame(body); Root.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { if (e.ButtonState == MouseButtonState.Pressed && !(e.OriginalSource is TextBlock && busy)) try { DragMove(); } catch (InvalidOperationException) { } }; PreviewKeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape && !busy) { e.Handled = true; Close(); } }; Closing += delegate(object s, System.ComponentModel.CancelEventArgs e) { if (busy) e.Cancel = true; };
        }
        static Border Frame(UIElement e) { var b = new Border { Child = e, Width = 480, Padding = new Thickness(28, 26, 28, 24), CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(1), BorderBrush = Ui.Line, Background = Ui.B(255, 24, 27, 37) }; System.Windows.Documents.TextElement.SetForeground(b, Ui.White); System.Windows.Documents.TextElement.SetFontFamily(b, Ui.Font); return b; }
        public void Say(string head, string text, UIElement more, params SetTap[] buttons)
        {
            body.Children.Clear(); var t = SetPaint.Wrap(head, 21, null, true); t.FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI"); body.Children.Add(Ui.Row(new Logo(44)).At(-5, 0, 0, 10)); body.Children.Add(t); body.Children.Add(SetPaint.Wrap(text, 13, Ui.B(190, 255, 255, 255), false).At(0, 8, 0, 0)); if (more != null) body.Children.Add(more); if (buttons.Length == 0) return;
            var row = Ui.Row(buttons); foreach (SetTap b in buttons.Skip(1)) b.Margin = new Thickness(10, 0, 0, 0); row.HorizontalAlignment = HorizontalAlignment.Right; row.Margin = new Thickness(0, 22, 0, 0); body.Children.Add(row); if (!App.Preview) Dispatcher.BeginInvoke(new Action(delegate { buttons[buttons.Length - 1].Focus(); }), DispatcherPriority.Input);
        }
        // Long work with a line that tells what it is doing.
        void Work(string head, Func<Action<string>, string> job, Action<string> done)
        {
            busy = true; var line = Ui.T("", 13, Ui.Dim, false); Say(head, tell == null ? "This takes a few seconds." : "Halo closes, the new version is put in its place, and Halo comes back. Your settings, notes and dock stay.", tell == null ? (UIElement)line.At(0, 14, 0, 0) : Ui.Col(line.At(0, 14, 0, 4), tell)); new Thread(delegate() { string why; try { why = job(s => Dispatcher.BeginInvoke(new Action(delegate { line.Text = s + "\u2026"; }))); } catch (Exception e) { Log.Write("install: " + e); why = e.Message; } Dispatcher.BeginInvoke(new Action(delegate { busy = false; done(why); })); }) { IsBackground = true, ApartmentState = ApartmentState.STA }.Start();
        }
        UIElement tell;   // what an update brings, in a few short lines
        static UIElement Coming(int most)
        {
            var c = Ui.Col(Ui.T("New in this version", 12.5, SetPaint.Accent, true).At(0, 14, 0, 4)); string[] l = Changes.All[0].What; foreach (string s in l.Take(most)) { var r = new DockPanel(); var i = SetPaint.Icon("\uE73E", 10, SetPaint.Accent).At(0, 4, 9, 0); i.VerticalAlignment = VerticalAlignment.Top; DockPanel.SetDock(i, System.Windows.Controls.Dock.Left); r.Children.Add(i); r.Children.Add(SetPaint.Wrap(s, 12.5, Ui.B(205, 255, 255, 255), false)); c.Children.Add(r.At(0, 3, 0, 0)); }
            if (l.Length > most) c.Children.Add(Ui.T("and " + (l.Length - most) + " more, in Settings > Updates", 12, Ui.Dim, false).At(19, 5, 0, 0)); return c;
        }
        static UIElement Note(string s) { return s == null ? null : SetPaint.Wrap(s, 12.5, Ui.B(255, 255, 200, 130), false).At(0, 12, 0, 0); }

        // ---------------------------------------------------------------- installing
        internal void Hello(string old, string refuse, string note, Action go)
        {
            if (refuse != null) { Say("Halo cannot run here", refuse, null, SetTap.Button("Close", Close, 1)); return; }
            if (old == null) Say("Install Halo?", "Halo gives Windows a calm top bar, a dock, its own search, notifications and more. It is only for your account, needs no administrator, and you can remove it in Settings > Apps.", Ui.Col(Ui.T("Goes to " + Install.Usual, 12, Ui.Dim, false).At(0, 12, 0, 0), Note(note) ?? new Border()), SetTap.Button("Not now", Close, 0), SetTap.Button("Install", go, 1));
            else Say("Update Halo?", "Halo is already on this PC. This puts version " + Release.Number + " in its place: Halo closes for a few seconds and comes back. Your settings, notes and dock stay.", Ui.Col(Coming(5), Note(note) ?? new Border()), SetTap.Button("Not now", Close, 0), SetTap.Button("Update", go, 1));
        }
        internal static bool Direct(string old, string refuse, string note) { return old == null && refuse == null && note == null; }
        internal static int RunInstall(bool now = false, string folder = null)   // now: Halo itself asked for this update, so nothing is asked twice
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose }; app.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e) { Log.Write("install: " + e.Exception); }; Config.Now = new Config(); Install.Target = folder ?? Install.Running(); string note, refuse = Install.Refuse(Install.Build, Environment.Is64BitOperatingSystem, Install.Admin, out note), old = Install.Found(), dir = null; var w = new SetupCard();
            Action go = delegate
            {
                w.tell = old == null ? null : Coming(5); w.Work(old == null ? "Installing Halo" : "Updating Halo to version " + Release.Number, say => { dir = Install.Put(Install.Me, say); if (old == null && !File.Exists(Path.Combine(dir, "halo.json"))) File.WriteAllText(Path.Combine(dir, "setup-first.txt"), ""); return null; }, why =>
                {
                    if (why != null) { w.Say("That did not work", why + (old == null ? " Nothing else on this PC was changed." : " The Halo you had is still there."), null, SetTap.Button("Close", w.Close, 1)); return; }
                    try { Install.Win.Start(Install.ExeIn(dir), old == null ? "--setup" : ""); w.Close(); } catch (Exception e) { Log.Write("install, start: " + e.Message); w.Say("Halo is installed", "It could not be started from here. You find it in the Start menu.", null, SetTap.Button("Close", w.Close, 1)); }
                });
            };
            // Opening the file is the question. A new PC goes straight on, and then the install screen opens. Only an update, or something you should know first, still asks.
            w.Hello(old, refuse, note, go); if (Direct(old, refuse, note) || now && old != null && refuse == null) w.Loaded += delegate { go(); };
            app.Run(w); return 0;
        }

        // ---------------------------------------------------------------- uninstalling
        internal class Wish { public bool Keep = true, Back = true, Apps = true; }
        internal void Bye(string dir, bool shop, Wish wish, int settings, List<string> apps, Action go)
        {
            Func<string, string, Func<bool>, Action<bool>, UIElement> pick = (head, text, get, set) => { var g = new DockPanel(); var t = new Border { Child = new SetToggle(get, set), Margin = new Thickness(12, 0, 0, 0) }; DockPanel.SetDock(t, System.Windows.Controls.Dock.Right); g.Children.Add(t); g.Children.Add(Ui.Col(Ui.T(head, 13, null, true), SetPaint.Wrap(text, 12, Ui.Dim, false))); return g.At(0, 16, 0, 0); };
            var box = Ui.Col(pick("Put Windows\u2019 settings back", settings == 0 ? "The power plan, and what else was changed" : "The power plan and " + settings + (settings == 1 ? " setting that Halo changed" : " settings that Halo changed"), () => wish.Back, v => wish.Back = v)); if (!shop) box.Children.Insert(0, pick("Keep my settings and notes", "For when you install Halo again", () => wish.Keep, v => wish.Keep = v)); if (apps.Count > 0) box.Children.Add(pick("Get removed apps back", string.Join(", ", apps.Take(6)) + (apps.Count > 6 ? " and " + (apps.Count - 6) + " more" : "") + ". What you had saved in them does not come back", () => wish.Apps, v => wish.Apps = v));
            string tweaks = null;
            Say("Remove Halo?", shop ? "Windows gets its taskbar, folders and start-up back. This is the folder where Halo is made, so nothing in it is deleted." : "Windows gets its taskbar, folders and start-up back, and Halo is deleted from this PC. Your own files stay.", Ui.Col(Ui.T(dir, 12, Ui.Dim, false).At(0, 12, 0, 0), box, Note(tweaks) ?? new Border()), SetTap.Button("Keep Halo", Close, 0), SetTap.Button("Remove", go, 2));
        }
        internal static int RunUninstall(string how)   // how: "keep" or "all" when Halo's settings have asked already; with -nowindows and -noapps behind it for what has to stay changed
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose }; app.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e) { Log.Write("uninstall: " + e.Exception); }; Config.Load(); string dir = Config.Dir.TrimEnd('\\'); how = how ?? ""; bool asked = how.StartsWith("keep") || how.StartsWith("all"); var wish = new Wish { Keep = !how.StartsWith("all"), Back = !how.Contains("-nowindows"), Apps = !how.Contains("-noapps") }; bool shop = Install.Workshop(dir); var w = new SetupCard(); List<string> failed = null, stays = new List<string>(), lost = new List<string>();
            Action go = delegate
            {
                w.Work("Removing Halo", say => { say("Giving everything back to Windows"); var u = Install.Restore(dir, Install.Live); failed = u.Failed; if (u.Failed.Contains("Halo is closed")) return "Halo could not be closed. Sign out and in again, then try once more."; if (wish.Back) { say("Putting Windows back as it was"); stays = SlimBack.Windows(say); } if (wish.Apps) lost = SlimBack.Return(say); say("Cleaning up"); Install.Forget(dir); return null; }, why =>
                {
                    if (why != null) { w.Say("Not finished", why, null, SetTap.Button("Close", w.Close, 1)); return; } string more = failed.Count == 0 ? "" : " Not everything went well (" + string.Join(", ", failed).ToLowerInvariant() + "). Restarting the PC usually solves that."; if (stays.Count > 0) more += " Not put back: " + string.Join(", ", stays) + "."; if (lost.Count > 0) more += " These apps did not come back by themselves; the Microsoft Store has them: " + string.Join(", ", lost) + "."; bool keep = wish.Keep || stays.Count > 0;   // the record of what is still changed is kept for a next time
                    w.Say("Halo is gone", (shop ? "Windows is as it was. The folder is still there." : keep ? "Windows is as it was. Your settings and notes are still in " + dir + "." : "Windows is as it was.") + more, null, SetTap.Button("Close", w.Close, 1)); w.Closed += delegate { if (!shop) try { Install.Leave(dir, keep); } catch (Exception e) { Log.Write("uninstall: " + e.Message); } };
                });
            };
            w.Bye(dir, shop, wish, SlimBack.Settings, SlimBack.Apps.Select(a => a.Name).ToList(), go); if (asked) w.Loaded += delegate { go(); };
            app.Run(w); return 0;
        }
    }
}

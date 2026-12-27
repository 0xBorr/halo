using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Halo
{
    // A box to tick. The row it stands in does the clicking; with the keyboard it works by itself.
    class SetTick : FrameworkElement
    {
        static readonly Pen edge = Make(Ui.B(90, 255, 255, 255), 1.2), ring = Make(Ui.B(190, 255, 255, 255), 1.5); static readonly Brush well = Ui.B(22, 255, 255, 255); bool lit; public bool On; public Action Go;
        static Pen Make(Brush b, double w) { var p = new Pen(b, w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; p.Freeze(); return p; }
        public SetTick(bool on, Action go) { On = on; Go = go; Width = Height = 22; Focusable = true; FocusVisualStyle = null; VerticalAlignment = VerticalAlignment.Center; }
        public void Show(bool on) { On = on; InvalidateVisual(); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.Key == Key.Space || e.Key == Key.Enter) { e.Handled = true; if (Go != null) Go(); } }
        protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e) { lit = InputManager.Current.MostRecentInputDevice is KeyboardDevice; InvalidateVisual(); }
        protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e) { lit = false; InvalidateVisual(); }
        protected override void OnRender(DrawingContext d)
        {
            var r = new Rect(2, 2, 18, 18); d.DrawRoundedRectangle(On ? (Brush)SetPaint.Accent : well, On ? null : edge, r, 5, 5); if (lit) d.DrawRoundedRectangle(null, ring, new Rect(0, 0, 22, 22), 7, 7); if (!On) return;
            var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(new Point(6.8, 11.4), false, false); c.LineTo(new Point(9.8, 14.4), true, true); c.LineTo(new Point(15.4, 8), true, true); } d.DrawGeometry(null, new Pen(SetPaint.Ink, 1.9) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }, g);
        }
    }

    // The programs that are being removed, one after the other. Goes on when the page is closed, so nothing stops halfway.
    class RemoveJob { public string Name = "", State = "Waiting", Why; public bool Done, Now; public Func<Func<bool>, string> Do; public Prog App; }   // Do: null when it is gone
    static class Remover
    {
        public static List<RemoveJob> Jobs = new List<RemoveJob>(); public static List<Rest> Rests; public static bool Running, Tidied; public static string Note; public static string Tab = ""; static volatile bool skip, stop; public static event Action Changed;
        static void Tell(Dispatcher ui, Action a) { ui.BeginInvoke(new Action(delegate { a(); if (Changed != null) Changed(); })); }
        public static void Skip() { skip = true; } public static void Stop() { stop = true; foreach (RemoveJob j in Jobs) if (!j.Done && !j.Now) j.State = "Will be left"; if (Changed != null) Changed(); }
        public static void Clear() { if (Running) return; Jobs = new List<RemoveJob>(); Rests = null; Note = null; Tidied = false; if (Changed != null) Changed(); }
        public static void Start(string tab, List<RemoveJob> l)
        {
            if (Running || l.Count == 0 || App.Preview) return; Running = true; Tab = tab; Jobs = l; Rests = null; Note = null; Tidied = false; stop = false; var ui = Dispatcher.CurrentDispatcher; if (Changed != null) Changed();
            new Thread(delegate()
            {
                try
                {
                    var links = l.Any(j => j.App != null && !j.App.Store) ? Leftover.Shortcuts() : null;
                    foreach (RemoveJob j in l)
                    {
                        RemoveJob x = j; if (stop) { Tell(ui, delegate { x.Done = true; x.State = "Left as it was"; x.Why = ""; }); continue; } skip = false; Tell(ui, delegate { x.Now = true; x.State = "Removing\u2026"; }); string why; try { why = x.Do(() => skip); } catch (Exception e) { Log.Write("remove " + x.Name + ": " + e); why = "It did not work: " + e.Message; }
                        Log.Write("remove " + x.Name + ": " + (why ?? "gone")); Tell(ui, delegate { x.Now = false; x.Done = true; x.Why = why; x.State = why ?? "Gone"; });
                    }
                    var left = new List<Rest>(); var gone = l.Where(j => j.App != null && !j.App.Store).ToList(); if (gone.Count > 0) { var now = Uninst.All(); foreach (RemoveJob j in gone) if (!now.Exists(p => p.Id == j.App.Id)) foreach (Rest r in Leftover.Find(j.App, now, PathGuard.Real, links)) if (!left.Exists(o => Fp.Under(r.Path, o.Path))) left.Add(r); }
                    Tell(ui, delegate { Rests = left; Running = false; });
                }
                catch (Exception e) { Log.Write("removing: " + e); Tell(ui, delegate { Rests = new List<Rest>(); Running = false; }); }
                Halo.Apps.Load();
            }) { IsBackground = true, Name = "removing programs" }.Start();
        }
        public static void Sweep()
        {
            var l = Rests == null ? new List<Rest>() : Rests.Where(r => r.Ticked).ToList(); if (l.Count == 0 || App.Preview) return; var ui = Dispatcher.CurrentDispatcher; Note = "Moving to the recycle bin\u2026"; Tidied = true; if (Changed != null) Changed();
            Task.Run(() => { string why; try { why = Leftover.Remove(l, Uninst.All(), PathGuard.Real); } catch (Exception e) { why = e.Message; } var still = l.Where(r => Fp.Exists(r.Path)).ToList(); Tell(ui, delegate { Tidied = false; long n = l.Except(still).Sum(r => r.Bytes); Rests.RemoveAll(r => l.Contains(r) && !still.Contains(r)); Note = (l.Count > still.Count ? "Moved " + (l.Count - still.Count) + " to the recycle bin" + (n > 0 ? ", " + Fp.Size(n) : "") + ". Empty the bin to get the space." : "") + (why != null ? " " + why : ""); }); });
        }
    }

    // The pages about apps in the settings window. Each stands behind a row of its own (SettingsTable.cs).
    static class AppPages
    {
        public const string Top = "Installed apps", Free = "Free up space", Came = "Apps that came with Windows", Films = "Films and series"; static Action again;
        public static void Ask() { if (again != null && Uninst.Want != null) again(); }
        // 0 installed, 1 what came with Windows, 2 free space.
        internal static void Part(SetPage p, int n)
        {
            Func<bool> live = () => !p.Dead; if (n == 1) { Came_(p, live, p.OnLeave); return; } if (n == 2) { CleanPage.Build(p, live, p.OnLeave); return; }
            bool young = true; Action ask = delegate { if (!p.Dead && !young) p.View.Again(); }; again = ask; p.OnLeave(delegate { if (again == ask) again = null; }); Installed(p, live, p.OnLeave); p.Dispatcher.BeginInvoke(new Action(delegate { young = false; }), DispatcherPriority.Background);   // a page that was only just built already knows what was asked
        }

        internal static Border Hair() { return new Border { Height = 1, Background = SetPaint.Hair, Margin = new Thickness(16, 0, 16, 0) }; }
        internal static void Add(StackPanel s, UIElement e) { if (s.Children.Count > 0) s.Children.Add(Hair()); s.Children.Add(e); }
        internal static TextBlock Small(string s) { return SetPaint.Wrap(s, 12.5, Ui.Dim, false); }
        internal static string Names(IEnumerable<string> all, int most) { var l = all.ToList(); return string.Join(", ", l.Take(most)) + (l.Count > most ? " and " + (l.Count - most) + " more" : ""); }
        // Reads on another thread; the answer only counts while this page is still open.
        internal static void Load<T>(SetPage p, Func<bool> live, Func<T> read, Action<T> show) where T : class
        {
            if (SetView.Sync) { show(read()); return; } Task.Run(() => { T v = null; try { v = read(); } catch (Exception e) { Log.Write("apps page: " + e); } p.Dispatcher.BeginInvoke(new Action(delegate { if (live()) try { show(v); } catch (Exception e) { Log.Write("apps page: " + e); } })); });
        }

        // ---------------------------------------------------------------- progress and what was left behind
        static void Progress(SetPage p, Border box, Action fresh)
        {
            var s = new StackPanel(); box.Child = s; int n = Remover.Jobs.Count, done = Remover.Jobs.Count(j => j.Done), ok = Remover.Jobs.Count(j => j.Done && j.Why == null);
            var stop = SetTap.Button(Remover.Running ? "Stop after this one" : "Done", delegate { if (Remover.Running) { Remover.Stop(); return; } Remover.Clear(); fresh(); }, Remover.Running ? 0 : 1);
            Add(s, new SetLine(Remover.Running ? "\uE895" : ok == n ? "\uE73E" : "\uE946", Remover.Running ? "Removing " + Math.Min(n, done + 1) + " of " + n : ok == n ? (n == 1 ? Remover.Jobs[0].Name + " is gone" : "All " + n + " are gone") : ok + " of " + n + (ok == 1 ? " is gone" : " are gone"), Remover.Running ? "You can go on with what you were doing. Windows may ask for your permission." : Remover.Rests != null && Remover.Rests.Count > 0 ? "Some things were left behind, see below" : ok < n ? "What did not go is still in the list" : Remover.Jobs.Any(j => j.App != null && !j.App.Store) ? "Nothing of it was left in the usual places" : "Halo checked that it is really gone", stop));
            foreach (RemoveJob j in Remover.Jobs) { FrameworkElement end = j.Now ? (FrameworkElement)SetTap.Button("Do not wait", Remover.Skip, 0) : SetPaint.Icon(!j.Done ? "\uE916" : j.Why == null ? "\uE73E" : j.Why == "" ? "\uE711" : "\uE7BA", 13, j.Done && j.Why == null ? SetPaint.Good : j.Done && j.Why != "" ? SetPaint.Danger : Ui.Dim); Add(s, new SetLine(null, j.Name, j.State, end) { MinHeight = 46 }); }
            if (Remover.Note != null) s.Children.Add(Small(Remover.Note).At(16, 10, 16, 12)); if (Remover.Rests == null || Remover.Rests.Count == 0) return;
            SetTap go = SetTap.Button("Move to recycle bin", Remover.Sweep, 1); Action say = delegate { go.Opacity = Remover.Rests.Any(r => r.Ticked) ? 1 : 0.45; go.IsHitTestVisible = Remover.Rests.Any(r => r.Ticked) && !Remover.Tidied; };
            Add(s, new SetLine("\uE8B7", "Left behind", "Ticked is certain. Look at the others first: they may hold things you want to keep.", go)); foreach (Rest r in Remover.Rests) { Rest x = r; SetTick t = null; Action flip = delegate { x.Ticked = !x.Ticked; t.Show(x.Ticked); say(); }; t = new SetTick(x.Ticked, flip); Add(s, new SetLine(null, x.Path, x.What + (x.Bytes > 0 ? "  \u00B7  " + Fp.Size(x.Bytes) : "") + (Remover.Jobs.Count > 1 ? "  \u00B7  " + x.App : ""), t) { MinHeight = 50, Tap = flip, ToolTip = SetPaint.Tip(x.Path) }); } say();
        }
        // The card with progress stands above the list as long as there is something to tell.
        static Border Status(SetPage p, string tabName, Func<bool> live, Action<Action> bye, Action fresh)
        {
            var card = p.Card(); card.Visibility = Visibility.Collapsed; Action draw = delegate { bool on = Remover.Jobs.Count > 0 && Remover.Tab == tabName; card.Visibility = on ? Visibility.Visible : Visibility.Collapsed; if (on) Progress(p, card, fresh); }; Action hear = delegate { if (live()) draw(); }; Remover.Changed += hear; bye(delegate { Remover.Changed -= hear; }); draw(); return card;
        }

        // ---------------------------------------------------------------- installed apps
        static void Installed(SetPage p, Func<bool> live, Action<Action> bye)
        {
            var card = new Border(); Action load = null; Status(p, "installed", live, bye, () => load()); card = p.Card(); bool stop = false; bye(delegate { stop = true; });
            load = delegate { p.Lines.RemoveAll(l => l.Key == Top); p.Wait(card, 6); AppItem want = Uninst.Want; Prog found = null; Load(p, live, () => { var l = Uninst.All(); if (want != null) found = Uninst.Match(want.Id, want.Name, want.Id.IndexOf('!') > 0 ? null : Uninst.Target(want.Id), l); return l; }, l => { if (Uninst.Want == want) Uninst.Want = null; if (l == null) { p.Fill(card, new[] { new SetLine("\uE946", Top, "Windows did not answer. Open this page again to try once more.", null) }); return; } Table(p, card, l, live, () => stop, want, found); }); }; load();
        }
        static string About(Prog x) { return string.Join("  \u00B7  ", new[] { x.Maker, SetApp.Size(x.Kb), Usage.Say(x.Used) }.Where(s => s != "")); }
        static void Table(SetPage p, Border card, List<Prog> all, Func<bool> live, Func<bool> stop, AppItem want, Prog found)
        {
            int sort = 0, show = 0, run = 0; string find = ""; var chosen = new List<Prog>(); var kept = new Dictionary<Prog, SetLine>(); var ticks = new Dictionary<Prog, SetTick>(); var rows = new StackPanel(); Action draw = null, count = null; SetLine head = null; SetTap go = null, none = null;
            var box = new SetField("", "Find an app", "\uE721", null, false) { Width = 190 }; box.Box.TextChanged += delegate { find = StartFind.Fold(box.Box.Text); draw(); };
            string[] kinds = { "All", "From the Store", "Not from the Store", "Not used for months", "Kept, because it is needed" }; Func<Prog, bool>[] test = { x => x.Kept == null, x => x.Kept == null && x.Store, x => x.Kept == null && !x.Store, x => x.Kept == null && x.Used != null && x.Used < DateTime.Now.AddDays(-90), x => x.Kept != null };
            var order = new SetPick(new[] { "Name", "Size", "Last used" }, 0, n => { sort = n; draw(); }); var what = new SetDrop(kinds, 0, n => { show = n; draw(); }); var tools = new WrapPanel { Margin = new Thickness(14, 10, 14, 10) }; foreach (FrameworkElement e in new FrameworkElement[] { box, order, what }) { e.Margin = new Thickness(2, 3, 8, 3); tools.Children.Add(e); }
            go = SetTap.Button("Uninstall", () => Sure(p, chosen.ToList()), 1); none = SetTap.Button("None", delegate { chosen.Clear(); foreach (SetTick t in ticks.Values) t.Show(false); count(); }, 0); none.Margin = new Thickness(0, 0, 8, 0); var end = Ui.Row(none, go);
            Action<Prog> flip = x => { if (!chosen.Remove(x)) chosen.Add(x); SetTick t; if (ticks.TryGetValue(x, out t)) t.Show(chosen.Contains(x)); count(); }; int most = all.Count(x => x.Kept == null); head = new SetLine("\uE71D", Top, " ", end);
            count = delegate { long kb = chosen.Sum(x => x.Kb), sum = all.Where(x => x.Kept == null).Sum(x => x.Kb); head.Say(chosen.Count == 0 ? most + " apps" + (sum > 0 ? ", about " + SetApp.Size(sum) : "") + ". Tick what may go." : chosen.Count + " chosen" + (kb > 0 ? ", about " + SetApp.Size(kb) : "")); end.Visibility = chosen.Count > 0 ? Visibility.Visible : Visibility.Hidden; foreach (var l in kept) Beside(l.Value, chosen.Count > 0 && l.Key == chosen[chosen.Count - 1] ? chosen.Count : 0); };
            Func<Prog, SetLine> make = x =>
            {
                if (x.Kept != null) return new SetLine(SetPages.Picture(p, x.Icon), x.Name, x.Kept, SetPaint.Icon("\uE72E", 12, Ui.Dim)) { MinHeight = 50 };
                var t = new SetTick(chosen.Contains(x), () => flip(x)); ticks[x] = t; var b = SetTap.Button("Uninstall", () => Sure(p, chosen.ToList()), 2); b.Visibility = Visibility.Collapsed; b.Margin = new Thickness(0, 0, 12, 0); return new SetLine(SetPages.Picture(p, x.Icon), x.Name, About(x), Ui.Row(b, t)) { MinHeight = 52, Tap = () => flip(x) };
            };
            draw = delegate
            {
                int me = ++run; rows.Children.Clear(); var l = all.Where(test[show]).Where(x => find == "" || StartFind.Fold(x.Name + " " + x.Maker).Contains(find)); l = sort == 1 ? l.OrderByDescending(x => x.Kb) : sort == 2 ? l.OrderBy(x => x.Used ?? DateTime.MaxValue).ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase) : l.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase); var q = new Queue<Prog>(l);
                if (sort == 2 && q.Count > 0) rows.Children.Add(Small("Longest ago first. Windows does not know it for every app; those come last.").At(52, 10, 16, 10)); if (q.Count == 0) { rows.Children.Add(Small(find != "" ? "No app with that name" : "Nothing here").At(52, 14, 16, 16)); return; }
                Action some = null; some = delegate { if (me != run || !live()) return; for (int i = 0; i < 14 && q.Count > 0; i++) { Prog x = q.Dequeue(); SetLine line; if (!kept.TryGetValue(x, out line)) kept[x] = line = make(x); Add(rows, line); } if (q.Count > 0) { if (SetView.Sync) some(); else p.Dispatcher.BeginInvoke(some, DispatcherPriority.Background); } }; some();
            };
            p.Fill(card, new UIElement[] { head, tools, rows }); draw(); count();
            if (all.Any(x => x.Store && x.Kb == 0) && !SetView.Sync) Task.Run(() => { try { Uninst.Measure(all, stop); } catch (Exception e) { Log.Write("app sizes: " + e.Message); } p.Dispatcher.BeginInvoke(new Action(delegate { if (!live()) return; foreach (var l in kept) if (l.Key.Store && l.Key.Kept == null) l.Value.Say(About(l.Key)); if (sort == 1) draw(); count(); })); });
            if (want == null) return; if (found != null && found.Kept == null) { flip(found); box.Box.Text = found.Name; Sure(p, new List<Prog> { found }); return; }
            p.View.Ask(found != null ? found.Name + " stays" : "Halo cannot remove " + want.Name, Small(found != null ? found.Kept + ". Halo leaves it alone." : want.Id.StartsWith("com.epicgames") ? "This game belongs to the Epic Games Launcher. Remove it there, in the library." : "Windows has no uninstaller for it. It may be a loose program or a part of another one. You can look for it in this list."), "OK", "Close", false, null, null);
        }
        static void Beside(SetLine l, int n) { var r = l.Children.OfType<StackPanel>().LastOrDefault(); var b = r == null ? null : r.Children.OfType<SetTap>().FirstOrDefault(); if (b == null) return; b.Visibility = n > 0 ? Visibility.Visible : Visibility.Collapsed; ((TextBlock)b.Child).Text = n > 1 ? "Uninstall " + n : "Uninstall"; l.InvalidateMeasure(); }
        internal static void Sure(SetPage p, List<Prog> l)
        {
            if (l.Count == 0) return; if (Remover.Running) { p.View.Ask("Halo is still removing something", Small("Wait until that is done."), "OK", "Close", false, null, null); return; }
            var text = new StackPanel(); if (l.Count > 1) text.Children.Add(new SetScroll(SetPaint.Wrap(string.Join("\n", l.Select(x => x.Name)), 13, null, false)) { MaxHeight = 220, Margin = new Thickness(0, 0, 0, 12) }); bool shop = l.Any(x => x.Store), desk = l.Any(x => !x.Store);
            text.Children.Add(Small((l.Count > 1 ? "They go one after the other. " : "") + (desk ? "Some uninstallers ask questions of their own, and Windows may ask for your permission. " : "") + (shop ? "An app from the Store takes everything with it that it kept on this PC. " : "") + "Save your work in " + (l.Count > 1 ? "these apps" : "this app") + " first."));
            p.View.Ask(l.Count == 1 ? "Uninstall " + l[0].Name + "?" : "Uninstall these " + l.Count + " apps?", text, "Uninstall", "Cancel", true, delegate { Remover.Start("installed", l.Select(x => { Prog me = x; return new RemoveJob { Name = me.Name, App = me, Do = skip => Uninst.Remove(me, skip) }; }).ToList()); if (p.Scroll != null) p.Scroll.Go(0, true); }, null);
        }

        // ---------------------------------------------------------------- what came with Windows
        static void Came_(SetPage p, Func<bool> live, Action<Action> bye)
        {
            Action load = null; Status(p, "came", live, bye, () => load()); var card = p.Card();
            load = delegate
            {
                p.Lines.RemoveAll(l => l.Key == Came); p.Wait(card, 6); Load(p, live, () => Bloat.Find(), all =>
                {
                    if (all == null) { p.Fill(card, new[] { new SetLine("\uE946", Came, "Windows did not answer. Open this page again to try once more.", null) }); return; }
                    var chosen = new List<BloatItem>(); var ticks = new Dictionary<BloatItem, SetTick>(); SetLine head = null; Action count = null; SetTap go = SetTap.Button("Remove", () => Go(p, chosen.ToList()), 1), pick = SetTap.Button("Tick suggestions", delegate { foreach (BloatItem b in all.Where(x => x.Suggested && !chosen.Contains(x))) { chosen.Add(b); ticks[b].Show(true); } count(); }, 0); pick.Margin = new Thickness(0, 0, 8, 0);
                    head = new SetLine("\uE74D", Came, " ", Ui.Row(pick, go)); count = delegate { head.Say(all.Count == 0 ? "Nothing left to remove. Nice and clean." : chosen.Count == 0 ? all.Count + " that most people can miss. Nothing goes until you say so." : chosen.Count + " chosen"); go.Visibility = chosen.Count > 0 ? Visibility.Visible : Visibility.Collapsed; pick.Visibility = all.Any(x => x.Suggested && !chosen.Contains(x)) ? Visibility.Visible : Visibility.Collapsed; head.InvalidateMeasure(); };
                    var l = new List<UIElement> { head }; foreach (BloatItem b in all) { BloatItem x = b; SetTick t = null; Action flip = delegate { if (!chosen.Remove(x)) chosen.Add(x); t.Show(chosen.Contains(x)); count(); }; t = new SetTick(false, flip); ticks[x] = t; l.Add(new SetLine(x.Glyph, x.Name, x.What + (string.IsNullOrEmpty(x.Warning) ? "" : "\n" + x.Warning), t) { MinHeight = 52, Tap = flip }); } p.Fill(card, l); count();
                });
            }; load(); p.Children.Add(Small("Most of these can be put back later from the Microsoft Store. Halo never removes the Store itself, WebView2, or anything that protects this PC.").At(4, 4, 4, 8));
        }
        static void Go(SetPage p, List<BloatItem> l)
        {
            if (l.Count == 0 || Remover.Running) return; var text = new StackPanel(); text.Children.Add(new SetScroll(SetPaint.Wrap(string.Join("\n", l.Select(x => x.Name + (string.IsNullOrEmpty(x.Warning) ? "" : ": " + x.Warning))), 12.5, null, false)) { MaxHeight = 260, Margin = new Thickness(0, 0, 0, 12) }); text.Children.Add(Small("What these apps kept on this PC goes with them." + (l.Any(x => x.Admin) ? " Windows may ask for your permission." : "")));
            p.View.Ask(l.Count == 1 ? "Remove " + l[0].Name + "?" : "Remove these " + l.Count + "?", text, "Remove", "Cancel", true, delegate { Remover.Start("came", l.Select(x => { BloatItem me = x; return new RemoveJob { Name = me.Name, Do = skip => Bloat.Remove(me) }; }).ToList()); if (p.Scroll != null) p.Scroll.Go(0, true); }, null);
        }
    }

    static partial class SetPages { internal static FrameworkElement Picture(SetPage p, string file) { return Pic(p, file); } }
}

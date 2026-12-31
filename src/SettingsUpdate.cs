using System; using System.Collections.Generic; using System.Linq; using System.Windows; using System.Windows.Controls;
namespace Halo
{
    // Updates of Halo and of Windows on one page: one button looks for both, and below it stands what changed.
    static partial class SetPages
    {
        internal static Func<IList<Release.News>> Story = delegate { return Release.History; };

        // The words for the row of Halo. No windows here, so it can be tested.
        internal static string HaloSays(bool can, int now, int ready) { return !can ? "Version " + now + ". New versions cannot be found from here yet" : ready > now ? "Version " + ready + " is ready. You have version " + now : "Version " + now + ". Halo also looks by itself, a few times a day"; }
        internal static string WindowsSays(bool restart, bool asked, int waiting) { return restart ? "Restart to finish updating. Save your work first" : !asked ? "Windows is asked what it knows" : waiting < 0 ? "Windows did not say. Press Check now" : waiting == 0 ? "Nothing is waiting, as far as Windows knew at its last check" : waiting == 1 ? "1 update is waiting" : waiting + " updates are waiting"; }

        public static void Updates(SetPage p)
        {
            bool can = Release.Feed != "", restart = false, asked = false, looking = false, fetching = false; Release.News ready = Release.Known; List<string> wait = null; int left = 0; string note = null, winNote = null; Action news = null;
            var go = SetTap.Button("Check now", null, 1); var get = SetTap.Button("Update Halo", null, 1); var put = SetTap.Button("Install", null, 1);
            var top = new SetLine("\uE895", "Updates", " ", go); var halo = new SetLine(new Border { Width = 22, Child = new Logo(20), VerticalAlignment = VerticalAlignment.Center }, "Halo", " ", get); var win = new SetLine("\uE770", "Windows", " ", put) { Key = "Status" }; p.Card(top); p.Card(halo, win); var queue = p.Card(); queue.Visibility = Visibility.Collapsed; p.Card(new SetLine("\uEA8F", "Update notifications", "The pop-up, the light on the gear and the line in the control panel. Off: you only see it here", new SetToggle(() => Config.Now.Updates.Tell, v => { Config.Now.Updates.Tell = v; p.View.Save(); NewTag.Say(); })));
            Action draw = delegate
            {
                bool h = ready != null, w = wait != null && wait.Count > 0; if (!App.Preview) { if (asked && !installing) NewTag.Tell(wait); NewTag.Read(); } top.Title.Text = looking ? "Checking\u2026" : restart ? "Your PC wants to restart" : h || w ? "There is something new" : asked ? "Everything is up to date" : "Updates"; top.Say(looking ? "Windows can take a minute" : "Halo and Windows, both with one button"); go.Opacity = looking ? 0.45 : 1; go.IsHitTestVisible = !looking;
                halo.Say(note ?? HaloSays(can, Release.Number, h ? ready.Number : 0)); get.Visibility = h && !fetching ? Visibility.Visible : Visibility.Collapsed; if (!installing) win.Say(winNote ?? WindowsSays(restart, asked, wait == null ? -1 : wait.Count)); put.Visibility = w && !restart && !installing ? Visibility.Visible : Visibility.Collapsed;
                queue.Visibility = w ? Visibility.Visible : Visibility.Collapsed; if (w) { p.Forget(queue); p.Fill(queue, wait.Take(8).Select(t => (UIElement)new SetLine("\uE896", t, null, null) { MinHeight = 42 })); }
            };
            Action again = delegate { List<string> l = null; bool r = false; Work(p, delegate { r = SetMore.Update().Restart; l = SetMore.Waiting(); }, delegate { win.Title.Text = "Windows"; restart = r; wait = l; asked = true; draw(); }); };
            Action part = delegate { if (--left > 0) return; looking = false; draw(); };
            go.Go = delegate
            {
                if (App.Preview || looking || installing || fetching) return; looking = true; left = can ? 2 : 1; note = winNote = null; draw();
                if (can) { Release.News n = null; string why = null; Work(p, delegate { try { n = Release.Look(); Release.Known = n; } catch (Exception e) { Log.Write("halo update: " + e.Message); why = "No answer about Halo. Try again in a moment"; } }, delegate { if (why == null) ready = n; note = why; news(); part(); }); }
                List<string> l = null; Work(p, delegate { dynamic r = Own.Search(true); var o = new List<string>(); for (int i = 0; i < r.Count; i++) o.Add(r.Item(i).Title as string ?? "Update"); l = o; }, delegate { asked = true; if (l != null) wait = l; else winNote = "Windows did not answer. Try again in a moment"; part(); });
            };
            get.Go = delegate
            {
                if (App.Preview || fetching || ready == null) return; Release.News want = ready; fetching = true; note = "Downloading\u2026 Halo closes for a moment and comes back"; draw(); string why = null;
                Work(p, delegate { why = null; try { Release.Fetch(want); } catch (Exception e) { Log.Write("halo update: " + e.Message); why = "That did not work: " + e.Message.TrimEnd('.') + ". You still have the Halo you had"; } }, delegate { fetching = false; note = why ?? "Starting the new version\u2026"; draw(); if (why != null) return;
                    var late = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(45) }; late.Tick += delegate { late.Stop(); if (p.Dead) return; note = "The new version did not take over. Download HaloSetup.exe from github.com/0xBorr/halo and open it"; draw(); }; late.Start(); });
            };
            put.Go = delegate { if (!App.Preview && !looking) UpdateStart(p, win, again); };

            var told = p.Card(); bool wide = false; news = delegate { p.Forget(told); var all = new SetFold("\uE946", "What is new in Halo", "Every version, the newest first", NewsRows(Story(), ready, Release.Number).ToArray()); all.Head.Key = "What is new"; all.Open(wide); all.Head.Tap += delegate { wide = all.Opened; }; p.Fill(told, new UIElement[] { all }); }; news();
             var facts = p.Card(); p.Wait(facts, 2); var past = p.Card(); p.Wait(past, 1); draw();
            Get(p, facts, "Last check", SetMore.Update, u =>
            {
                restart = u.Restart; draw(); Put(p, facts, new UIElement[] { Fact("\uE823", "Last check", null, Day(u.Checked), null), Fact("\uE73E", "Last installed", null, Day(u.Installed), null), u.Paused == null ? null : Fact("\uE769", "Paused until", null, Day(u.Paused), null) });
                Put(p, past, new UIElement[] { new SetFold("\uE81C", "History", u.Past.Count == 0 ? "Windows keeps no list of updates here" : "What Windows installed, the latest first", u.Past.Take(40).Select(x => (UIElement)new SetLine(null, x.Title, x.Ok ? null : "This one did not work", Ui.T(Day(x.When), 12, x.Ok ? Ui.Dim : SetPaint.Danger, false)) { MinHeight = 42 }).ToArray()) });
            });
            if (installing) UpdateRun(p, win, again);
            p.Load(() => { try { return SetMore.Waiting(); } catch (Exception e) { Log.Write("updates waiting: " + e.Message); return null; } }, l => { if (looking) return; asked = true; wait = l; draw(); });
        }
        // The newest version stands open; the older ones unfold.
        internal static List<UIElement> NewsRows(IList<Release.News> all, Release.News ready, int now)
        {
            var l = new List<Release.News>(all ?? new List<Release.News>()); l.RemoveAll(x => x == null); if (ready != null && !l.Exists(x => x.Number == ready.Number)) l.Insert(0, ready); var o = new List<UIElement>(); if (l.Count == 0) { o.Add(new SetLine("\uE946", "What is new", "After an update you can read here what changed", null)); return o; }
            foreach (Release.News n in l.OrderByDescending(x => x.Number).Take(20)) { var f = new SetFold(n.Number > now ? "\uE896" : "\uE73E", "Version " + n.Number, n.Number > now ? "Ready to install" : n.Number == now ? "The one you have now" : null, (n.What ?? new string[0]).Select(w => (UIElement)new SetLine(null, w, null, null) { MinHeight = 38 }).ToArray()); if (o.Count == 0) f.Open(true); o.Add(f); } return o;
        }
    }
}

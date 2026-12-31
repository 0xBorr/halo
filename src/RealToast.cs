using System; using System.Threading; using System.Windows.Automation;
namespace Halo
{
    // Some apps, such as Discord, only know where to go when their own notification is clicked. Windows still has that notification, unseen behind Halo's. So a click on Halo's is passed on to it, and the app opens the right channel.
    static class RealToast
    {
        internal static bool Same(string whole, string title, string text) { whole = whole ?? ""; if (string.IsNullOrEmpty(title) || whole.IndexOf(title, StringComparison.CurrentCultureIgnoreCase) < 0) return false; string t = (text ?? "").Trim(); int cut = t.IndexOf('\n'); if (cut > 0) t = t.Substring(0, cut).Trim(); if (t.Length > 24) t = t.Substring(0, 24); return t == "" || whole.IndexOf(t, StringComparison.CurrentCultureIgnoreCase) >= 0; }
        // How sure it is that this is the one: 3 app, title and text; 2 title and text; 0 not. Two messages of the same person may lead to two places, so the title alone is never enough.
        internal static int Sure(string whole, Note n) { if (!Same(whole, n.Title, "")) return 0; return !Same(whole, n.Title, n.Text) ? 0 : string.IsNullOrEmpty(n.App) || whole.IndexOf(n.App, StringComparison.CurrentCultureIgnoreCase) < 0 ? 2 : 3; }
        internal static AutomationElement Seek(Note n)
        {
            AutomationElement best = null; int sure = 0; foreach (IntPtr h in WindowsPopup.Find())
            {
                AutomationElement root = AutomationElement.FromHandle(h); if (root == null) continue; foreach (AutomationElement e in root.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ClassNameProperty, "FlexibleToastView"))) { int k = Sure(e.Current.Name, n); if (k > sure) { sure = k; best = e; } }
            }
            return best;
        }
        // True when it was still there and took the click. Not on the UI thread. While it slides in, Windows ignores a press; when it was taken, it goes. So: press until it is gone.
        public static bool Click(Note n)
        {
            bool did = false; try
            {
                var w = System.Diagnostics.Stopwatch.StartNew(); while (w.ElapsedMilliseconds < 4800)
                {
                    AutomationElement e = Seek(n); object p; if (e == null) return did; try { if (!e.TryGetCurrentPattern(InvokePattern.Pattern, out p)) return false; N.AllowFront(); ((InvokePattern)p).Invoke(); did = true; } catch (ElementNotAvailableException) { return did; } Thread.Sleep(280);
                }
                return false;
            }
            catch (Exception e) { Log.Write("notification click, passed on: " + e.GetType().Name); return did; }
        }
        // TEST ONLY, live: a notification of our own. How long can Halo still pass a click on, and does the sender hear it?
        static void Live()
        {
            var o = new System.Text.StringBuilder(); var ns = global::Windows.UI.Notifications.ToastNotificationManager.CreateToastNotifier(@"{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\WindowsPowerShell\v1.0\powershell.exe"); int heard = 0; Func<string, string, global::Windows.UI.Notifications.ToastNotification> send = (t, x) => { var d = new global::Windows.Data.Xml.Dom.XmlDocument(); d.LoadXml("<toast><visual><binding template='ToastGeneric'><text>" + t + "</text><text>" + x + "</text></binding></visual><audio silent='true'/></toast>"); var m = new global::Windows.UI.Notifications.ToastNotification(d); global::Windows.Foundation.TypedEventHandler<global::Windows.UI.Notifications.ToastNotification, object> f = (a, b) => { heard = x.EndsWith("two") ? 2 : 1; }; Media.On(m, "Activated", f); global::Windows.Foundation.TypedEventHandler<global::Windows.UI.Notifications.ToastNotification, global::Windows.UI.Notifications.ToastDismissedEventArgs> g = (a, b) => { lock (o) o.AppendLine("  gone: " + x + ", " + b.Reason); }; Media.On(m, "Dismissed", g); global::Windows.Foundation.TypedEventHandler<global::Windows.UI.Notifications.ToastNotification, global::Windows.UI.Notifications.ToastFailedEventArgs> bad = (a, b) => { lock (o) o.AppendLine("  failed: " + b.ErrorCode); }; Media.On(m, "Failed", bad); ns.Show(m); return m; };
            int bad2 = 0, count = 0; Action<string, bool> ok = (t, r) => { if (!r) bad2++; lock (o) o.AppendLine((r ? "ok    " : "FAIL  ") + t); }; Func<string, Note> note = x => new Note { App = "Windows PowerShell", Title = "Halo test", Text = x }; Func<Note, bool> there = n => { try { return Seek(n) != null; } catch (Exception) { return false; } }; Action<Note> wait = n => { for (int i = 0; i < 80 && !there(n); i++) Thread.Sleep(50); };
            foreach (int late in new[] { 0, 700, 2500 }) { heard = 0; string x = "message " + late + " two"; var m = send("Halo test", x); wait(note(x)); Thread.Sleep(late); var w = System.Diagnostics.Stopwatch.StartNew(); bool did = Click(note(x)); double t = w.Elapsed.TotalSeconds; Thread.Sleep(500); ok("clicked " + late + " ms after it came: taken after " + t.ToString("0.0") + " s, heard " + heard, did && heard == 2); count++; Thread.Sleep(400); }
            heard = 0; var one = send("Halo test", "message one"); var two = send("Halo test", "message two"); wait(note("message two")); wait(note("message one")); Thread.Sleep(900); bool right = Click(note("message two")); Thread.Sleep(500); ok("two of the same person: the right one, heard " + heard, right && heard == 2); try { ns.Hide(one); } catch (Exception) { }
            Thread.Sleep(1500); ok("already gone: says so", !Click(note("message two"))); o.AppendLine(bad2 == 0 ? "ALL PASSED" : bad2 + " FAILED");
            System.IO.File.WriteAllText(System.IO.Path.Combine(App.outDir, "toast-live.txt"), o.ToString());
        }
        public static void Checks(System.Collections.Generic.Dictionary<string, Action> all) { all["toast-live"] = delegate { if (App.Asked("toast-live")) { var t = new Thread(delegate() { try { Live(); } catch (Exception e) { System.IO.File.WriteAllText(System.IO.Path.Combine(App.outDir, "toast-live.txt"), "FAIL  " + e); } }); t.SetApartmentState(ApartmentState.MTA); t.Start(); t.Join(); } }; all["toast-click-check"] = delegate { bool ok = Same("New notification from Discord, Sam (#general), hello there", "Sam (#general)", "hello there") && !Same("New notification from Discord, Kim, hello", "Sam", "") && !Same("x", "", "") && Sure("New notification from Discord, Sam (#general), hello there", new Note { App = "Discord", Title = "Sam (#general)", Text = "hello there" }) == 3 && Sure("New notification from Discord, Sam, bye", new Note { App = "Discord", Title = "Sam", Text = "hello" }) == 0 && Sure("New notification from Mail, Sam, hello", new Note { App = "Discord", Title = "Sam", Text = "hello" }) == 2; System.IO.File.WriteAllText(System.IO.Path.Combine(App.outDir, "toast-click-check.txt"), ok ? "ALL PASSED" : "FAILED"); }; }
    }
}

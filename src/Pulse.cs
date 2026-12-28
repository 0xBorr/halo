using System; using System.Collections.Generic; using System.Diagnostics; using System.Threading; using System.Windows.Threading;
namespace Halo
{
    // One beat for every picture the screen shows. WPF's own Rendering event only keeps up while WPF itself has something to draw; when just a window moves
    // or fades it drops to 30-70 a second, and that is what made panels look choppy. This follows Windows' compositor and sleeps when nobody listens.
    public static class Pulse
    {
        static readonly List<EventHandler> on = new List<EventHandler>(); static readonly AutoResetEvent wake = new AutoResetEvent(false); static Thread thread; static Dispatcher ui; static int busy; static volatile bool live; static EventHandler[] now = new EventHandler[0]; static readonly Action beat = Beat;
        public static event EventHandler Tick { add { Add(value); } remove { Remove(value); } }
        public static double Seconds { get { return Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency; } }
        static void Add(EventHandler a)   // UI thread; the same action only once
        {
            if (on.Contains(a)) return; on.Add(a); now = on.ToArray(); live = true;
            if (thread == null) { ui = Dispatcher.CurrentDispatcher; thread = new Thread(Loop) { IsBackground = true, Name = "pulse", Priority = ThreadPriority.AboveNormal }; thread.Start(); } wake.Set();
        }
        static void Remove(EventHandler a) { if (!on.Remove(a)) return; now = on.ToArray(); live = on.Count > 0; }
        public static int Count { get { return on.Count; } }
        // Something that keeps moving costs time all day. Who that is stands in the log, once for each.
        static readonly HashSet<string> told = new HashSet<string>(); static string before = "";
        public static void Look() { string s = string.Join(", ", on.ConvertAll(a => (a.Target == null ? a.Method.DeclaringType.Name : a.Target.GetType().Name) + "." + a.Method.Name).ToArray()); if (s != "" && s == before && told.Add(s)) Log.Write("still moving after a minute: " + s); before = s; }
        static void Beat() { try { foreach (EventHandler a in now) if (on.Contains(a)) try { a(null, EventArgs.Empty); } catch (Exception e) { Remove(a); Log.Write("pulse: " + e); } } finally { Interlocked.Exchange(ref busy, 0); } }
        static void Loop()
        {
            long sent = 0; while (true)
            {
                if (!live) { wake.WaitOne(); continue; }
                long t = Stopwatch.GetTimestamp(); if (N.DwmFlush() != 0 || (Stopwatch.GetTimestamp() - t) * 1000.0 / Stopwatch.Frequency < 0.3) Thread.Sleep(3);   // screen off: do not spin
                long k = Stopwatch.GetTimestamp(); if ((k - sent) * 1000.0 / Stopwatch.Frequency < (Easy.On ? 14 : 3.2)) continue;   // changing glass makes Windows answer early: never more than one beat per picture
                if (live && Interlocked.CompareExchange(ref busy, 1, 0) == 0) try { sent = k; ui.BeginInvoke(DispatcherPriority.Send, beat); } catch { Interlocked.Exchange(ref busy, 0); }
            }
        }
    }
}

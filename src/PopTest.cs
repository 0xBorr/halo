using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Linq; using System.Reflection; using System.Text; using System.Threading; using System.Windows.Threading;
namespace Halo
{
    // How evenly a notification glides in and out, seen from outside: when its window really changes place. Below the edge of the screen; works on every version.
    static class PopTest
    {
        class Base : GlassWindow { public Base(Mon m) : base(m) { ClickThrough = true; } }
        delegate bool Each(IntPtr h, IntPtr l); [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool EnumThreadWindows(uint t, Each e, IntPtr l); [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern uint GetCurrentThreadId(); [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        static void Pump(int ms) { var f = new DispatcherFrame(); var t = new DispatcherTimer(DispatcherPriority.Send) { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += delegate { t.Stop(); f.Continue = false; }; t.Start(); Dispatcher.PushFrame(f); }
        static uint ui; static List<IntPtr> Pops() { var l = new List<IntPtr>(); EnumThreadWindows(ui, (h, x) => { var s = new StringBuilder(40); GetWindowText(h, s, 40); if (s.ToString() == "Halo notification" && N.IsWindowVisible(h)) l.Add(h); return true; }, IntPtr.Zero); return l; }
        static string Watch(string name, int ms, Action go)
        {
            var gaps = new List<double>(); bool stop = false; long first = 0, began = 0; var th = new Thread(delegate()
            {
                var last = new Dictionary<IntPtr, long>(); var was = new Dictionary<IntPtr, RECT>(); while (!stop) { foreach (IntPtr h in Pops()) { RECT r = N.Rect(h), q; long now = Stopwatch.GetTimestamp(); if (!was.TryGetValue(h, out q)) { was[h] = r; continue; } int d = Math.Abs(r.L - q.L) + Math.Abs(r.T - q.T); if (d == 0) continue; if (first == 0) first = now; long l; if (d >= 2 && last.TryGetValue(h, out l)) gaps.Add((now - l) * 1000.0 / Stopwatch.Frequency); last[h] = now; was[h] = r; } Thread.SpinWait(4000); }
            }) { IsBackground = true, Priority = ThreadPriority.AboveNormal }; th.Start(); Pump(60); began = Stopwatch.GetTimestamp(); go(); double call = (Stopwatch.GetTimestamp() - began) * 1000.0 / Stopwatch.Frequency; Pump(ms); stop = true; th.Join(500); gaps.Sort(); Func<double, double> q1 = p => gaps.Count == 0 ? 0 : gaps[(int)Math.Min(gaps.Count - 1, gaps.Count * p)];
            return name.PadRight(30) + gaps.Count.ToString().PadLeft(4) + " steps, middle " + q1(0.5).ToString("0.0").PadLeft(5) + ", 99% " + q1(0.99).ToString("0.0").PadLeft(5) + ", longest " + q1(1).ToString("0.0").PadLeft(5) + " ms; making it took " + call.ToString("0") + " ms, moves after " + (first == 0 ? "-" : ((first - began) * 1000.0 / Stopwatch.Frequency).ToString("0")) + " ms";
        }
        static void Run()
        {
            var o = new StringBuilder(); App.Preview = false; ui = GetCurrentThreadId(); var old = App.Tiler.Mons; Mon m = old.Find(a => a.Primary) ?? old[0]; Func<RECT, RECT> low = r => new RECT(r.L, r.T + 20000, r.R, r.B + 20000); App.Tiler.Mons = new List<Mon> { new Mon { Handle = m.Handle, Name = m.Name, Primary = true, Scale = m.Scale, Full = low(m.Full), Work = low(m.Work) } }; int k = 0; Action one = delegate { k++; Toast.Own(new Note { App = "Halo", Title = "A message number " + k, Text = "A few words to see how it glides in, and a second line of it.", At = DateTime.Now }); };
            // The real Halo always has its bar on the screen. Without any window WPF starts its drawing anew for each one, which takes 100 ms.
            var bar = new Base(m); var br = new RECT(m.Full.L, m.Full.T + 20000, m.Full.R, m.Full.T + 20032); bar.Place(br); bar.Show(); bar.Place(br); Pump(300);
            try
            {
                MethodInfo warm = typeof(Toast).GetMethod("Warm", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic); if (warm != null) { warm.Invoke(null, null); Pump(900); o.AppendLine("left behind by Warm: " + Pops().Count); }
                foreach (string id in new[] { "sakura", "" })
                {
                    Skin s = SkinArt.Find(id); if (s != null) Skins.Set(Config.Now, s); else Config.Now.Theme.Skin = ""; string n = id == "" ? "plain, " : id + ", "; Pump(300);
                    o.AppendLine(Watch(n + (k == 0 ? "the very first" : "one"), 1300, one)); if (id != "" && s != null) { int drawn = 0; Action<SkinPen> real = s.Draw; s.Draw = p => { drawn++; real(p); }; Pump(600); s.Draw = real; o.AppendLine("   theme on it afterwards: " + drawn + " pictures in 0.6 s"); } o.AppendLine(Watch(n + "out", 700, () => Toast.Clear()));
                    o.AppendLine(Watch(n + "second", 1200, one)); Toast.Clear(); Pump(500); o.AppendLine(Watch(n + "three quickly", 1900, delegate { one(); Pump(140); one(); Pump(140); one(); })); o.AppendLine(Watch(n + "three out", 800, () => Toast.Clear())); o.AppendLine("   left: " + Pops().Count);
                }
            }
            finally { bar.Close(); App.Tiler.Mons = old; App.Preview = true; File.WriteAllText(Path.Combine(App.outDir, "pop-flow.txt"), o.ToString()); }
        }
        public static void Checks(Dictionary<string, Action> all) { all["pop-flow"] = () => { if (App.Asked("pop-flow")) Run(); }; }
    }
}

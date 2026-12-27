using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using HaloGlow;

namespace Halo
{
    // Writes the small file from which the sign-in screen knows the name, the weather and which parts to show. The folder is made by its installer; without it nothing happens.
    static class SignInFeed
    {
        static readonly object gate = new object(); static string last; static bool was; static Dictionary<string, bool> parts;
        public static bool Installed { get { return File.Exists(Feed.FileName); } }
        static bool Part(string p) { Read(); return parts[p]; }
        static void Read() { lock (gate) { if (parts != null && was == Installed) return; was = Installed; Feed f = (App.Preview ? null : Feed.Read(Feed.FileName)) ?? new Feed(); parts = new Dictionary<string, bool> { { "clock", f.Clock }, { "weather", f.Weather }, { "hours", f.Hours_ }, { "days", f.Days_ }, { "sky", f.Sky }, { "song", f.Song_ }, { "battery", f.Battery }, { "hello", f.Hello } }; } }

        // After every weather report, at the start, and when something is switched in Settings. Any thread.
        public static void Write() { if (!App.Preview) ThreadPool.QueueUserWorkItem(delegate { Save(); }); }
        static void Save()
        {
            try
            {
                if (!Installed) return; Read(); lock (gate) { string s = Make(Config.Now.City == "" ? null : Forecast.SkyHere).Text(); if (s == last) return; byte[] b = new UTF8Encoding(false).GetBytes(s); if (b.Length > Feed.MostBytes) return; using (var f = new FileStream(Feed.FileName, FileMode.Open, FileAccess.Write, FileShare.Read)) { f.SetLength(0); f.Write(b, 0, b.Length); } last = s; }
            }
            catch (Exception e) { Forecast.Note("sign-in screen", e); }
        }
        // A song is only shown for as long as it can still be playing.
        internal static DateTime Ends(Track m, DateTime utc) { return utc.AddSeconds(m.Duration > 0 && m.Duration < 7200 ? m.Duration - m.Position + 3 : 600); }
        // Halo's own lock screen was just left with a key: the sign-in screen does not have to ask for one again. Never throws.
        internal static void Seen()
        {
            try
            {
                if (App.Preview || !Installed) return; var l = new List<string>(); foreach (string x in File.ReadAllLines(Feed.FileName)) if (x != "" && !x.StartsWith("seen=")) l.Add(x); if (l.Count == 0 || l[0] != Feed.First) return; l.Insert(1, "seen=" + Feed.Stamp(DateTime.UtcNow)); byte[] b = new UTF8Encoding(false).GetBytes(string.Join("\n", l) + "\n"); if (b.Length > Feed.MostBytes) return;
                for (int i = 0; i < 4; i++) try { using (var f = new FileStream(Feed.FileName, FileMode.Open, FileAccess.Write, FileShare.Read)) { f.SetLength(0); f.Write(b, 0, b.Length); } return; } catch (IOException) { Thread.Sleep(30); }
            }
            catch (Exception e) { Log.Write("sign-in screen: " + e.Message); }
        }
        static int Whole(double v, int lo, int hi) { return double.IsNaN(v) ? 0 : (int)Math.Max(lo, Math.Min(hi, Math.Round(v))); }
        internal static Feed Make(SkyData d)
        {
            Read(); var f = new Feed { Name = Welcome.Name(), Place = Config.Now.City ?? "", Clock = parts["clock"], Weather = parts["weather"], Hours_ = parts["hours"], Days_ = parts["days"], Sky = parts["sky"], Song_ = parts["song"], Battery = parts["battery"], Hello = parts["hello"], Twelve = CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern.Contains("h") }; Track m = parts["song"] ? Media.Now : null; if (m != null && m.Playing) { f.Title = m.Title; f.Artist = m.Artist; f.Until = Ends(m, DateTime.UtcNow); }
            if (d == null || double.IsNaN(d.Temp)) return f;
            f.HasNow = true; f.Taken = d.Taken; f.Temp = Whole(d.Temp, -90, 70); f.Code = Whole(d.Code, 0, 99); f.Day = d.Day; f.Humid = Whole(d.Humid, 0, 100); f.Wind = Whole(d.Wind, 0, 450);
            foreach (SkyHour h in Forecast.Next(d).Take(12)) f.Hours.Add(new Feed.Hour { At = h.T.Hour, Temp = Whole(h.Temp, -90, 70), Code = Whole(h.Code, 0, 99), Day = h.Day });
            foreach (SkyDay y in Forecast.Week(d).Take(7)) f.Days.Add(new Feed.DayItem { Week = (int)y.D.DayOfWeek, Low = Whole(y.Min, -90, 70), High = Whole(y.Max, -90, 70), Code = Whole(y.Code, 0, 99) }); return f;
        }

        static SetLine Named(string n, SetLine l) { l.Key = n + " before the sign-in"; return l; }
        // Settings > Lock screen
        public static void Card(SetPage p)
        {
            p.Section("Sign-in screen"); bool here = Installed && SignIn.Installed; SetLine top = null; bool busy = false;
            Action<bool> ask = on => { if (busy || App.Preview) return; busy = true; top.Say("Windows asks if it may\u2026"); ThreadPool.QueueUserWorkItem(delegate { string bad = SignIn.Ask(on); p.Dispatcher.BeginInvoke(new Action(delegate { busy = false; if (p.Dead) return; if (bad == null) { lock (gate) parts = null; p.View.Again(); } else top.Say(bad); })); }); };
            top = new SetLine("\uE72E", "Halo over the sign-in of Windows", here ? "On, for everybody who uses this PC. A key or a click brings the PIN box of Windows; Halo never sees what you type" : "After locking and at startup you see Halo first. A key or a click brings the PIN box of Windows; Halo never sees what you type. Asks for an administrator once", here ? (FrameworkElement)Ui.Row(SignIn.Old ? SetTap.Button("Update", () => ask(true), 1).At(0, 0, 8, 0) : (UIElement)new System.Windows.Controls.Border(), SetTap.Button("Remove", () => ask(false), 0)) : SetTap.Button("Turn on", () => ask(true), 1));
            if (!here && !App.Preview) { p.Card(top); return; } var l = new List<UIElement> { top };
            string[] ids = { "hello", "clock", "weather", "hours", "days", "song", "battery", "sky" }, names = { "Greeting", "Time and date", "Weather now", "Next hours", "Coming days", "Music that is playing", "Battery", "Weather in the picture" }, subs = { null, null, null, null, null, "Only the title. Buttons are on Halo\u2019s own lock screen", "Only on a laptop", "Rain, snow or fog outside is also there on the screen" }, icons = { "\uE77B", "\uE917", "\uE753", "\uE916", "\uE787", "\uE8D6", "\uE83F", "\uE790" };
            for (int i = 0; i < ids.Length; i++) { string id = ids[i]; l.Add(Named(names[i], p.Switch(icons[i], names[i], subs[i], () => Part(id), v => { Read(); lock (gate) parts[id] = v; Write(); }))); } p.Card(l.ToArray());
        }
        // For set-test and friends: what Halo writes is what the sign-in screen reads.
        internal static string Check()
        {
            var d = new SkyData { Taken = Forecast.Utc, Temp = -3.6, Code = 73, Humid = double.NaN, Wind = 999, Offset = 0 }; DateTime n = d.Local; for (int i = 0; i < 30; i++) d.Hours.Add(new SkyHour { T = n.Date.AddHours(n.Hour + i), Temp = i, Code = 3 }); for (int i = 0; i < 7; i++) d.Days.Add(new SkyDay { D = n.Date.AddDays(i), Min = -2, Max = 4, Code = 61 });
            byte[] b = Encoding.UTF8.GetBytes(Make(d).Text()); Feed f = Feed.Parse(b, b.Length); return f != null && f.HasNow && f.Temp == -4 && f.Humid == 0 && f.Wind == 450 && f.Hours.Count == 12 && f.Days.Count == 7 && f.Name.Length > 0 && b.Length < 1500 ? "good, " + b.Length + " bytes" : "WRONG";
        }
    }
}

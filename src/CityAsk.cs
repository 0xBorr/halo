using System; using System.Collections.Generic; using System.Globalization; using System.Linq; using System.Windows; using System.Windows.Controls; using System.Windows.Input; using System.Windows.Threading;
namespace Halo
{
    public class CityPlace { public string Name = "", Region = "", Land = ""; public double Lat, Lon; public string Where { get { return string.Join(", ", new[] { Region, Land }.Where(x => x != "" && x != Name).Distinct()); } } }

    // No city yet: the weather in the bar asks for it right there. Nothing is sent before Enter or Search.
    static class CityAsk
    {
        const double W = 340;
        internal static List<CityPlace> Read(Dictionary<string, object> j)
        {
            var l = new List<CityPlace>(); object o; if (j == null || !j.TryGetValue("results", out o) || !(o is object[])) return l; Func<Dictionary<string, object>, string, string> text = (d, k) => { object v; return d.TryGetValue(k, out v) ? v as string ?? "" : ""; };
            foreach (object x in (object[])o) { var d = x as Dictionary<string, object>; object a, b; if (d == null || !d.TryGetValue("latitude", out a) || !d.TryGetValue("longitude", out b) || text(d, "name") == "") continue; l.Add(new CityPlace { Name = text(d, "name"), Region = text(d, "admin1"), Land = text(d, "country"), Lat = Convert.ToDouble(a, CultureInfo.InvariantCulture), Lon = Convert.ToDouble(b, CultureInfo.InvariantCulture) }); }
            return l;
        }
        public static void Open(Bar b, int anchorX)
        {
            if (!Flyout.Toggle("city")) return; SetPaint.Fresh(); Flyout f = null; bool gone = false, busy = false; var say = SetPaint.Wrap("The weather in the bar needs to know where you are.", 12.5, Ui.Dim, false).At(4, 2, 4, 12); var list = new StackPanel(); SetField box = null;
            Action<CityPlace> use = c => { Weather.Use(c); f.Shut(); Dispatcher ui = f.Dispatcher; Action wait = null; int n = 0; wait = delegate { if (Forecast.Sky != null || ++n > 20) { if (Flyout.Open == null) Forecast.Toggle(b, anchorX); return; } var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) }; t.Tick += delegate { t.Stop(); wait(); }; t.Start(); }; ui.BeginInvoke(wait, DispatcherPriority.Background); };
            Action find = async delegate
            {
                string s = box.Box.Text.Trim(); if (s == "" || busy) return; busy = true; list.Children.Clear(); say.Text = "Looking for " + s + "\u2026"; List<CityPlace> l = null; if (!App.Preview) try { l = await System.Threading.Tasks.Task.Run(() => Weather.Find(s)); } catch (Exception e) { Log.Write("weather city: " + e.Message); }
                busy = false; if (gone) return; if (l == null) say.Text = "No answer. Is this PC connected to the internet?"; else if (l.Count == 0) say.Text = "No city with that name. Try the nearest bigger one."; else if (l.Count == 1) { use(l[0]); return; } else { say.Text = "Which one?"; Fill(list, l, use); } f.Refit();
            };
            box = new SetField("", "Your city", "\uE753", null, false) { Height = 34 }; box.Box.MaxLength = 60; box.Box.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter) { e.Handled = true; find(); } }; var go = SetTap.Button("Search", find, 1); go.Margin = new Thickness(8, 0, 0, 0);
            var row = new DockPanel(); DockPanel.SetDock(go, System.Windows.Controls.Dock.Right); row.Children.Add(go); row.Children.Add(box); f = new Flyout(b.M, "city", Ui.Col(Ui.T("Where are you?", 15, null, true).At(4, 0, 0, 0), say, row, list.At(0, 8, 0, 0)), W); f.Closed += delegate { gone = true; };
            f.Drop(anchorX, b.Under, true); if (!App.Preview) f.Dispatcher.BeginInvoke(new Action(delegate { box.Box.Focus(); Keyboard.Focus(box.Box); }), DispatcherPriority.Input);
        }
        internal static void Fill(StackPanel list, List<CityPlace> l, Action<CityPlace> use)
        {
            foreach (CityPlace p in l.Take(6)) { CityPlace x = p; var t = Ui.Col(Ui.T(x.Name, 13, null, false), Ui.T(x.Where, 11.5, Ui.Dim, false)); list.Children.Add(new SetTap(t, () => use(x), 1, 30) { Padding = new Thickness(10, 5, 10, 6) }); }
        }
        internal static void Check(Action<string, bool> ok)
        {
            var js = new System.Web.Script.Serialization.JavaScriptSerializer(); Func<string, List<CityPlace>> read = s => Read((Dictionary<string, object>)js.DeserializeObject(s)); var a = read("{\"results\":[{\"name\":\"Exampleton\",\"latitude\":52.09,\"longitude\":5.12,\"admin1\":\"North\",\"country\":\"Exampleland\"},{\"name\":\"Exampleton\",\"latitude\":1,\"longitude\":2,\"country\":\"Elsewhere\"},{\"latitude\":3}]}");
            ok("city: several with one name, each with its country", a.Count == 2 && a[0].Where == "North, Exampleland" && a[1].Where == "Elsewhere" && Math.Abs(a[0].Lat - 52.09) < 1e-9); ok("city: nothing found", read("{\"x\":1}").Count == 0 && Read(null).Count == 0);
        }
    }
}

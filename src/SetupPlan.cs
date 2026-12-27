using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Linq; using System.Threading.Tasks;
namespace Halo
{
    // "Wipe this PC": two locks, and then only Windows' own page opens. Halo has no code that erases anything.
    public class WipeGate
    {
        public const string Word = "RESET", Page = "ms-settings:recovery"; public bool Understood; public string Typed = "";
        public bool Ready { get { return Understood && string.Equals((Typed ?? "").Trim(), Word, StringComparison.OrdinalIgnoreCase); } }
        // Where Windows itself asks again. Both are Microsoft's own ways in; the page is the documented one.
        internal static Action<string> Launch = delegate(string s) { if (!App.Preview) Process.Start(new ProcessStartInfo(s) { UseShellExecute = true }); };
        public bool Go() { if (!Ready) return false; Understood = false; Typed = ""; Launch(Page); return true; }   // both locks close again
    }

    // Everything that was chosen. Nothing of it happens before Apply, so closing the setup screen leaves all as it was.
    public class SetupPlan
    {
        public DeskStyle Style; public string Name = "", City = "", Look, Opens, Closes; public int Ms, Pace = -1; public bool? Light; public bool First;   // Light: null = as it is
        public readonly HashSet<string> PaceOn = new HashSet<string>(), Drivers = new HashSet<string>(); public readonly Dictionary<string, bool> Parts = new Dictionary<string, bool>(); public readonly HashSet<string> Apps = new HashSet<string>(), Bloat = new HashSet<string>(); public readonly WipeGate Wipe = new WipeGate();
        readonly string look0, name0, city0;
        public SetupPlan()
        {
            Config k = Config.Now; Name = name0 = k.UserName ?? ""; City = city0 = k.City ?? ""; Look = look0 = SetupTheme.Current(); Opens = k.Moves.Open; Closes = k.Moves.Close; Ms = k.AnimationMs;
            foreach (SetupPart p in SetupParts.Shown) try { Parts[p.Id] = p.Get(); } catch (Exception e) { Log.Write("setup, " + p.Id + ": " + e.Message); }
        }
        // The quick way: what suits most people. Somebody who has Halo already keeps every setting.
        public void Recommend(bool first) { if (!first) return; Take(Styles.Find("halo")); foreach (SetupPart p in SetupParts.Shown) Parts[p.Id] = p.Best; Ms = 190; Opens = "genie"; Closes = "dock"; if (Look == null) Look = "halo"; }
        // A style fills in the colours, the motion and its own parts. After that you can still change each of them.
        public void Take(DeskStyle s)
        {
            Style = s; Look = s.Id == "halo" ? "halo" : ""; Ms = s.Ms; Opens = s.Open; Closes = s.Close; foreach (string id in Parts.Keys.ToList()) { bool? v = Styles.Says(s, id); if (v != null) Parts[id] = v.Value; }
        }
        public static int Step(int ms) { return ms == 0 ? 0 : ms > 235 ? 1 : ms >= 155 ? 2 : 3; } public static readonly int[] Paces = { 0, 280, 190, 120 };
        // On the UI thread. Every setting on its own, so one that fails does not take the others with it.
        public List<string> Apply()
        {
            var bad = new List<string>(); Config k = Config.Now; Action<string, Action> one = (what, a) => { try { a(); } catch (Exception e) { bad.Add(what); Log.Write("setup, " + what + ": " + e.Message); } };
            if (Name.Trim() != name0) one("name", () => { string n = new string(Name.Where(c => !char.IsControl(c)).ToArray()).Trim(); k.UserName = n.Length > 24 ? n.Substring(0, 24).Trim() : n; });
            if (Style != null) one("style", () => { DeskStyle was = Styles.Now(); Styles.Put(Style); k.StyleBefore = was; });
            SetupLook l = SetupTheme.Looks().Find(x => x.Id == Look); if (l != null && (Look != look0 || Style != null)) one("colours", () => SetupTheme.Apply(l));
            one("animations", () => { k.AnimationMs = Ms; if (MovePage.Opens.Contains(Opens)) k.Moves.Open = Opens; if (MovePage.Closes.Contains(Closes)) k.Moves.Close = Closes; });
            foreach (SetupPart p in SetupParts.Shown) { bool v; if (Parts.TryGetValue(p.Id, out v)) { SetupPart x = p; one(p.Name, () => { if (x.Get() != v) x.Set(v); }); } }
            if (First || Light != null) one("effects", () => Lite.Choose(Light == null ? k.SetupKeep.Effects : Light.Value == Lite.On ? k.SetupKeep.Effects : Light.Value ? "light" : "full"));
            string c2 = City.Trim(); if (c2 != city0.Trim() && c2 == "") { k.City = ""; k.Lat = k.Lon = 0; } Config.Save(); if (Style != null) one("style on the screen", Styles.Show); return bad;
        }
        public bool NewCity { get { return City.Trim() != "" && !string.Equals(City.Trim(), city0.Trim(), StringComparison.OrdinalIgnoreCase); } }
    }
}

using System; using System.Collections.Generic; using System.Linq; using System.Windows.Media;
namespace Halo
{
    // One look to choose from. Glass: the tint of the panels, only for the small preview.
    public class SetupLook { public string Id, Name, What, Accent, Glass = "#161C22"; }

    // Halo's ready made themes, for the setup screen.
    public static class SetupTheme
    {
        static readonly Dictionary<string, string> say = new Dictionary<string, string> { { "halo", "Soft blue, how Halo began" }, { "midnight", "Deep blue night" }, { "graphite", "Quiet grey" }, { "aurora", "Green northern light" }, { "ocean", "Clear water" }, { "forest", "Fresh green" }, { "rose", "Warm pink" }, { "sunset", "Evening light" }, { "lavender", "Calm purple" }, { "mocha", "Coffee and sand" }, { "mono", "Black and white" }, { "contrast", "Easiest to read" },
            { "ember", "Glowing coals" }, { "cherry", "Deep red" }, { "wine", "Dark and warm" }, { "blossom", "Spring in pink" }, { "peach", "Soft and warm" }, { "honey", "Golden" }, { "desert", "Sand and dusk" }, { "copper", "Metal and leather" }, { "olive", "Dry grass" }, { "moss", "Forest floor" }, { "mint", "Fresh and light" }, { "jade", "Green stone" }, { "lagoon", "Warm sea" }, { "glacier", "Clear ice" }, { "fjord", "Cool northern blue" }, { "denim", "Old jeans" }, { "cobalt", "Bright deep blue" }, { "indigo", "Between blue and purple" }, { "nebula", "Far away in space" }, { "grape", "Ripe purple" }, { "orchid", "Bright flower" }, { "plum", "Quiet purple" }, { "neon", "A city at night" }, { "candy", "Pink on blue" }, { "citrus", "Lime on dark green" }, { "slate", "Calm blue grey" }, { "steel", "Straight and solid" }, { "carbon", "Black with a warm spark" }, { "night", "Easy on an OLED screen" }, { "paper", "Warm grey, like an old book" } };
        // The living themes stand first: they show best what Halo can do.
        static readonly string[] living = { "liquid", "dragon", "halo", "stars", "silk", "aurora", "orbit", "peaks", "bubble", "rain", "galaxy" };
        static IEnumerable<SetupLook> Living() { return living.Select(SkinArt.Find).Where(s => s != null).Select(s => new SetupLook { Id = "skin-" + s.Id, Name = s.Name, What = s.What, Accent = s.Accent, Glass = s.Tint }); }
        public static Func<List<SetupLook>> Looks = () => Living().Concat(Themes.All().Where(t => say.ContainsKey(t.Id)).Select(t => new SetupLook { Id = t.Id, Name = t.Name, What = say[t.Id], Accent = t.Accent, Glass = t.Tint })).ToList();
        // On the UI thread, after the last step only. Config.Save follows by itself.
        public static Action<SetupLook> Apply = l => { Skin s = l.Id.StartsWith("skin-") ? SkinArt.Find(l.Id.Substring(5)) : null; if (s != null) Skins.Set(Config.Now, s); else Themes.Apply(l.Id); };
        public static Func<string> Current = () => { string skin = Config.Now.Theme.Skin; if (!string.IsNullOrEmpty(skin)) return living.Contains(skin) ? "skin-" + skin : null; string id = Themes.Current; return say.ContainsKey(id) ? id : null; };   // null: a look of your own, which stays unless you choose another
        internal static Color Of(string hex) { try { return (Color)ColorConverter.ConvertFromString(hex); } catch (Exception) { return Color.FromRgb(0x8A, 0xB4, 0xFF); } }
    }
}

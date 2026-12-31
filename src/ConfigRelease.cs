namespace Halo
{
    public class ReleaseSet { public int Told { get; set; } public int Ran { get; set; } public int SeenHalo { get; set; } public string ToldWindows { get; set; } System.Collections.Generic.List<string> seen; public System.Collections.Generic.List<string> Seen { get { return seen ?? (seen = new System.Collections.Generic.List<string>()); } set { seen = value; } } public bool Tell { get; set; } public ReleaseSet() { Tell = true; } }   // Told: the last new version somebody got a notification about
    public partial class Config { ReleaseSet updates; public ReleaseSet Updates { get { return updates ?? (updates = new ReleaseSet()); } set { updates = value; } } }
}

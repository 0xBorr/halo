using System; using System.Collections.Generic; using System.Linq;
namespace Halo
{
    public partial class Config { ShellSet shell; public ShellSet Shell { get { return shell ?? (shell = new ShellSet()); } set { shell = value; } } }
    // Dragging, corners, the pointer circle and the extra buttons of the top bar.
    public class ShellSet
    {
        int clear = 85; public int DragClear { get { return clear; } set { clear = Math.Max(0, Math.Min(90, value)); } }   // how see-through a window is while you drag it, in percent; 0 = no change
        public bool DockAll { get; set; }        // a dock on every screen
        public bool BarLow { get; set; }         // the bar stands at the bottom of the screen
        string form = "float"; public string DockForm { get { return form; } set { form = value == "left" || value == "bar" ? value : "float"; } }   // float: at the bottom; left: at the left edge; bar: its icons stand in the bar at the bottom
        public bool DragLine { get; set; }       // the thin border around it meanwhile
        string round = "auto"; public string Round { get { return round; } set { round = value == "windows" || value == "halo" ? value : "auto"; } }   // who draws the round corners
        public string RoundSeen { get; set; }    // what this PC was seen to do: "<pc>|round" or "<pc>|square"
        List<string> extra = new List<string>(); public List<string> Extra { get { return extra; } set { extra = (value ?? new List<string>()).Where(x => x != null).Distinct().ToList(); } }   // additions to the top bar that are off until you choose them
        public ShellSet() { DragLine = DockAll = true; RoundSeen = ""; }
    }
}

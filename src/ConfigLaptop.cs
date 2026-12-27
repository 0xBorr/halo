namespace Halo
{
    public partial class Config { LaptopSet laptop; public LaptopSet Laptop { get { return laptop ?? (laptop = new LaptopSet()); } set { laptop = value; } } }
    // When Halo itself should be economical: fewer effects, a lower frame rate, less looking around.
    public class LaptopSet
    {
        public string When { get; set; }       // battery, always, never
        public bool Mode { get; set; }         // also choose the power mode Power saving while on a battery, and the one from before afterwards
        public int Before { get; set; }        // the mode to go back to when the cable is in again; -1: nothing to go back to
        public LaptopSet() { When = "battery"; Before = -1; }
        public static readonly string[] Whens = { "battery", "always", "never" };
    }
}

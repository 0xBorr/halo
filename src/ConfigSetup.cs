namespace Halo
{
    public partial class Config { SetupKeep setupKeep; public SetupKeep SetupKeep { get { return setupKeep ?? (setupKeep = new SetupKeep()); } set { setupKeep = value; } } }
    // What the setup remembers.
    public class SetupKeep
    {
        public bool PinsDone { get; set; }       // the taskbar's pinned apps were taken over; never again after that
        public string Effects { get; set; }      // auto, light, full
        public int Weak { get; set; }            // -1 not measured yet, 0 no, 1 yes
        public string Rests { get; set; }        // what the light profile switched off, so that it comes back
        public SetupKeep() { Effects = "auto"; Weak = -1; Rests = ""; }
    }
}

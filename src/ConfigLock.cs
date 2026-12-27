using System.Collections.Generic;
namespace Halo
{
    // What came later to the lock screen. A new part is on until it is switched off, so people who already had Halo see it too. The older parts stay in Config.LockParts.
    public class LockSet
    {
        public List<string> Off { get; set; }
        public bool Picture { get; set; }   // Halo's picture on Windows' own lock screen and behind its PIN box; the one that was there is kept
        public LockSet() { Off = new List<string>(); Picture = true; }
        internal void Fix() { if (Off == null) Off = new List<string>(); }
    }
    public partial class Config { LockSet lockMore; public LockSet LockMore { get { if (lockMore == null) lockMore = new LockSet(); return lockMore; } set { lockMore = value; if (lockMore != null) lockMore.Fix(); } } }
}

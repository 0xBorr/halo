namespace Halo
{
    public partial class Config { KeySet keySet; public KeySet KeySet { get { return keySet ?? (keySet = new KeySet()); } set { keySet = value; } } }
    // Windows key, clipboard, lines around apps, previews of closed apps.
    public class KeySet
    {
        public string InGames { get; set; }      // the Windows key in a full screen game: halo, none, windows
        public bool Clips { get; set; }          // Win+V: what you copied, in memory only
        public string Lines { get; set; }        // thin border around apps: all, active, off
        public bool GameEdge { get; set; }      // also around games and maximised windows. Off until somebody wants it; the old name (GameLines) started on
        public int LinePx { get; set; }        // thickness of that one, 1 to 4
        public bool PeekUnopened { get; set; }     // a preview for apps that are not open. Off; the old name (PeekClosed) started on
        public bool GameToasts { get; set; }     // notifications over full screen games and films
        public bool VolumeGames { get; set; }    // the volume bar over games
        public KeySet() { GameToasts = VolumeGames = true; InGames = "halo"; Clips = true; Lines = "all"; LinePx = 1; }
        public static readonly string[] Games = { "halo", "none", "windows" }, Where = { "all", "active", "off" };
    }
}

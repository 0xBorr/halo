using System; using System.Collections.Generic; using System.Linq; using System.Windows;
namespace Halo
{
    // What somebody switched off. Only the names that are off are saved, so something new is always on.
    public class PartSet
    {
        volatile HashSet<string> off = new HashSet<string>();   // replaced as a whole: the keyboard hook reads it from another thread
        public List<string> Off { get { return off.OrderBy(x => x).ToList(); } set { off = new HashSet<string>((value ?? new List<string>()).Where(x => x != null)); if (off.Contains("bar") && off.Contains("dock") && off.Contains("search")) Set("bar", true); } }
        public string Open { get; set; } public string Close { get; set; }   // the window animations from before they were switched off
        public int Spaces { get; set; }   // how many workspaces there were before they were switched off
        internal bool Has(string id) { return !off.Contains(id); }
        internal void Set(string id, bool on) { var n = new HashSet<string>(off); if (on) n.Remove(id); else n.Add(id); off = n; }
    }
    public partial class Config { PartSet parts; public PartSet Parts { get { if (parts == null) parts = new PartSet(); return parts; } set { parts = value; } } }

    class PartDef { public string Id, Group, Name, Sub, Glyph; public Func<bool> Get; public Action<bool> Set; public string See; }   // See: "page/row" where there is more to choose

    // Everything that can be switched off. On(id) is quick and safe on every thread.
    static class Parts
    {
        public static bool On(string id) { return Config.Now.Parts.Has(id); }
        // May this key combination be Halo's? No: Windows gets it untouched.
        public static bool Key(uint vk, bool shift, bool ctrl)
        {
            if (Config.Now.Parts.Off.Count == 0) return true; if (!On("spaces") && Rooms.Mine(vk, shift, ctrl)) return false; if (vk == 0x53 && shift) return On("snip"); if (!ctrl && !shift && (vk == 0x20 || vk == 0x53 || vk == 0x43)) return On("search"); if (vk == 0x56 && ctrl) return On("sound"); if (vk == 0x56 && shift) return On("bell"); if (vk == 0x86) return On("search"); if (ctrl || shift || vk == 0x09 || vk >= 0x25 && vk <= 0x39) return On("winkeys");
            switch (vk) { case 0x45: return On("files"); case 0x52: return On("run"); case 0x4E: return On("bell"); case 0x0D: case 0x51: case 0x46: case 0x54: case 0x4A: case 0x5A: case 0x57: return On("winkeys"); case 0x56: return On("clips"); case 0xBE: case 0xBA: return On("emoji"); case 0x42: return On("tray"); case 0x50: case 0x4B: case 0x55: case 0x13: return On("panels"); default: return true; }
        }
        // Windows' own small apps that Halo has a version of.
        public static bool App(string id) { string n = id.StartsWith("Microsoft.WindowsNotepad_", StringComparison.OrdinalIgnoreCase) ? "notes" : id.StartsWith("Microsoft.Paint_", StringComparison.OrdinalIgnoreCase) ? "paint" : id.StartsWith("Microsoft.WindowsCalculator_", StringComparison.OrdinalIgnoreCase) ? "calc" : id.StartsWith("Microsoft.Windows.Photos_", StringComparison.OrdinalIgnoreCase) ? "photos" : ""; return n == "" || On(n); }

        static Config K { get { return Config.Now; } }
        // Off: one desktop; its windows come along. On: as many as there were before.
        static readonly string[] apps = { "notes", "paint", "calc", "photos" };
        static PartDef Own(string id, string name, string sub, string glyph) { return new PartDef { Id = id, Group = "Apps", Name = name, Sub = sub, Glyph = glyph, Get = () => K.OwnApps && On(id), Set = v => { if (v && K.PlainApps) { K.PlainApps = false; foreach (string a in apps) K.Parts.Set(a, false); } K.Parts.Set(id, v); } }; }
        static PartDef P(string group, string id, string name, string sub, string glyph) { return new PartDef { Id = id, Group = group, Name = name, Sub = sub, Glyph = glyph, Get = () => On(id), Set = v => K.Parts.Set(id, v) }; }
        static PartDef Was(string group, string id, string name, string sub, string glyph, string see, Func<bool> get, Action<bool> set) { return new PartDef { Id = id, Group = group, Name = name, Sub = sub, Glyph = glyph, Get = get, Set = set, See = see }; }   // had a switch already
        public static readonly PartDef[] All = {
            P("Bar and dock", "bar", "Top bar", "Without it, windows use the whole height", "\uE90E"), P("Bar and dock", "dock", "Dock", "The apps at the bottom of the screen", "\uE75B"),
            Was("In the top bar", "spaces", "Workspaces", "The dots at the left, Win + 1 to 9 and the overview. Off keeps every window on one desktop", "\uE8A9", "tiling/Workspaces", () => On("spaces"), v => { K.Parts.Set("spaces", v); Rooms.Fit(); }), P("In the top bar", "title", "Name of the window", "The app you work in", "\uE737"), P("In the top bar", "song", "Song", "Cover and title beside the clock", "\uE8D6"), P("In the top bar", "beats", "Dancing bars", "They move with the music", "\uE9D9"), P("In the top bar", "date", "Date", "Off leaves only the time", "\uE787"),
            P("In the top bar", "layout", "Window layout", null, "\uF0E2"), P("In the top bar", "tray", "Background apps", null, "\uE70E"), P("In the top bar", "sound", "Sound", null, "\uE767"), P("In the top bar", "network", "Network", null, "\uE774"), P("In the top bar", "battery", "Battery", "Only on a laptop or tablet", "\uE83F"), P("In the top bar", "gear", "Quick settings", "Win + A and Win + I keep working", "\uE713"),
            P("Weather and news", "sky", "Weather", "Under the clock and on the lock screen. Off asks nothing from the internet", "\uE753"), P("Weather and news", "weather", "Weather in the top bar", "It stays under the clock when this is off", "\uE90E"), P("Weather and news", "news", "News near you", "Below the weather", "\uE8A1"),
            P("Music", "card", "Music in the date panel", "The player above the calendar", "\uE8D6"), Was("Music", "songs", "Card for a new song", "When the next song starts", "\uE93C", "halo/Announce new songs", () => K.SongPopup, v => K.SongPopup = v), P("Music", "dj", "DJ button", "Starts Spotify\u2019s DJ", "\uE7F6"),
            Was("Motion", "lines", "Border around apps", "Thin, in your accent colour", "\uE922", "halo/Border around apps", () => K.KeySet.Lines != "off", v => { K.KeySet.Lines = v ? "all" : "off"; if (Halo.App.Preview) return; Halo.App.Tiler.Lines(false); if (!v) GameLine.Clear(); }),
            Was("Motion", "peek", "Previews above the dock", "Rest on an app to see its windows", "\uE7C4", "halo/Window previews", () => K.Moves.Peek, v => { K.Moves.Peek = v; if (!v && !Halo.App.Preview) DockPeek.Stow(); }), Was("Motion", "bubble", "Dock wave", "When you press the Windows key", "\uE945", "halo/Dock bubble", () => K.Moves.Bubble, v => K.Moves.Bubble = v),
            Was("Motion", "fold", "Windows glide open and closed", "Out of their icon in the dock and back", "\uE8A7", "halo/Opening and minimising", () => K.Moves.Open != "none" || K.Moves.Close != "none", v => { if (v) { K.Moves.Open = K.Parts.Open ?? "genie"; K.Moves.Close = K.Parts.Close ?? "dock"; if (K.Moves.Open == "none" && K.Moves.Close == "none") K.Moves.Open = "genie"; } else { K.Parts.Open = K.Moves.Open; K.Parts.Close = K.Moves.Close; K.Moves.Open = K.Moves.Close = "none"; } }),
            Was("Motion", "trail", "Light while dragging", "A glow follows the window you move", "\uE7C2", "tiling/Light while dragging", () => K.DragTrail, v => K.DragTrail = v), Was("Motion", "snap", "Places for windows", "The board that shows up while you drag a window. Off leaves it to Windows", "\uE7C4", "tiling/Places for windows", () => K.Snap, v => K.Snap = v), P("Motion", "box", "Selection box on the desktop", "Drag over the empty desktop. It chooses the icons it touches", "\uE8B3"),
            Was("Starting and stopping", "loading", "Loading screen and greeting", "After you sign in", "\uE76E", "setup/Greeting after sign-in", () => K.Welcome, v => K.Welcome = v), P("Starting and stopping", "farewell", "Goodbye screen", "For sleep, restart and shutting down", "\uE7E8"), Was("Starting and stopping", "lock", "Living lock screen", "Off locks the way Windows does", "\uE72E", "halo/Living lock screen", () => K.LockShow, v => { K.LockShow = v; if (!Halo.App.Preview) LockShow.Apply(); }),
            P("In place of Windows", "search", "Halo search", "The Windows key. Off opens the Start menu of Windows", "\uE721"), P("In place of Windows", "switcher", "Alt + Tab", null, "\uE8A9"), P("In place of Windows", "winkeys", "Window shortcuts", "Win with arrows, numbers, Enter, Q, F, T, J and W", "\uE765"), P("In place of Windows", "volume", "Volume keys", "Off shows the volume the way Windows does", "\uE995"), P("In place of Windows", "run", "Run box", "Win + R", "\uE7AC"), Was("In place of Windows", "clips", "Clipboard history", "Win + V", "\uE77F", "halo/Clipboard history", () => K.KeySet.Clips, v => { K.KeySet.Clips = v; K.Parts.Set("clips", v); if (!Halo.App.Preview) Clips.Apply(); }), P("In place of Windows", "emoji", "Emoji and signs", "Win + .", "\uE76E"), P("In place of Windows", "panels", "Panels for screens, devices and access", "Win + P, K, U and Pause", "\uE7F4"), P("In place of Windows", "menu", "Menu on the desktop", "Right-click, while the desktop icons are hidden", "\uE8FD"),
            P("In place of Windows", "snip", "Screenshots", "Print Screen and Win + Shift + S", "\uE7F9"), P("In place of Windows", "tasks", "Task Manager", "Ctrl + Shift + Esc", "\uE9D9"), P("In place of Windows", "bell", "Notifications", "The bell, its list and Halo\u2019s pop-ups. Win + N is for Windows then", "\uEA8F"),
            P("Apps", "files", "Halo Files", "Off opens File Explorer", "\uE8B7"), Own("notes", "Notes", "Off opens Notepad", "\uE70B"), Own("paint", "Paint", "Off opens Paint of Windows", "\uE790"), Own("calc", "Calculator", "Off opens Calculator of Windows", "\uE8EF"), Own("photos", "Photos", "Off opens Photos of Windows", "\uE8B9"),
            Was("Sound and power", "keys", "Keyboard and mouse sound effects", "A sound when you type and click", "\uE765", "sound/Sound when you type", () => K.Sounds.On, v => { K.Sounds.On = v; K.Sounds.Mouse = v; KeySound.Apply(); }), P("Sound and power", "light", "Brightness follows the power mode", "Power saving dims the screens to 25%, the others give 100%", "\uE706") };
        public static PartDef Find(string id) { return All.First(p => p.Id == id); }

        // There must always be something to start apps and open these settings with.
        public const string Last = "The top bar, the dock and Halo search are all three a way to start apps and to get back here. Keep at least one of them.";
        public static bool May(string id) { return id != "bar" && id != "dock" && id != "search" || new[] { "bar", "dock", "search" }.Any(x => x != id && On(x)); }
        public static bool Set(string id, bool on)   // false: refused
        {
            if (!on && !May(id)) return false; PartDef d = Find(id); if (d.Get() == on) return true; d.Set(on); if (Halo.App.Preview) return true; Config.Save(); Halo.App.PartsChanged(id); return true;
        }
        public static bool AllOn { get { return All.Where(p => p.Id != "keys").All(p => p.Get()); } }   // keyboard sounds are off until you choose them
        public static void Restore() { foreach (PartDef p in All) if (p.Id != "keys" && !p.Get()) p.Set(true); if (Halo.App.Preview) return; Config.Save(); Halo.App.PartsChanged(""); }

    }
}

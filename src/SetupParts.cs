using System; using System.Collections.Generic; using System.IO; using System.Linq;
namespace Halo
{
    // One part of Halo that can be on or off. Get reads what is now; Set runs at the end of the setup, on the UI thread. Set == null: there is no real switch yet, and then it is not shown.
    public class SetupPart { public string Id, Name, What, Glyph; public Func<bool> Get; public Action<bool> Set; public bool Best = true; public bool Real { get { return Get != null && Set != null; } } }

    public static class SetupParts
    {
        static Config K { get { return Config.Now; } }
        static SetupPart Part(string id, string name, string what, string glyph) { return Of(id, name, what, glyph, () => Parts.Find(id).Get(), v => { if (!Parts.Set(id, v)) Log.Write("setup: " + id + " stays on, something has to"); }); }
        static SetupPart Of(string id, string name, string what, string glyph, Func<bool> get, Action<bool> set, bool best = true) { return new SetupPart { Id = id, Name = name, What = what, Glyph = glyph, Get = get, Set = set, Best = best }; }
        public static readonly List<SetupPart> All = new List<SetupPart> {
            Part("dock", "Dock", "Your apps at the bottom of the screen", "\uE75B"), Part("bar", "Top bar", "Time, sound, network and workspaces at the top", "\uE90E"), Part("search", "Halo search", "Press the Windows key and type", "\uE721"), Part("switcher", "Halo Alt+Tab", "Large pictures of your open windows", "\uE7C4"),
            // with a switch of their own today
            Of("taskbar", "Halo in place of the taskbar", "Hides the Windows taskbar while Halo runs", "\uE75B", () => K.HideWindowsTaskbar, v => K.HideWindowsTaskbar = v),
            Of("hide", "Dock hides by itself", "It comes back when you touch the bottom edge", "\uE7B3", () => K.DockAutoHide, v => K.DockAutoHide = v),
            Of("peek", "Window previews", "Rest on an app in the dock to see its windows", "\uE8A9", () => K.Moves.Peek, v => K.Moves.Peek = v),
            Of("snap", "Snapping", "Drag a window to an edge to give it a place", "\uE7C4", () => K.Snap, v => K.Snap = v),
            Of("song", "Music card", "A small card when the next song starts", "\uE8D6", () => K.SongPopup, v => K.SongPopup = v),
            Of("toasts", "Halo notifications", "Messages in Halo\u2019s own style, bottom right", "\uEA8F", () => K.HaloToasts, v => { K.HaloToasts = v; K.ToastAsked = true; }),
            Of("files", "Halo Files", "Folders open in Halo while it runs", "\uE8B7", () => Install.FoldersOn(Config.Dir), v => { if (App.Preview) return; string why = Install.Folders(Config.Dir.TrimEnd('\\'), v); if (why != null) Log.Write("setup, folders: " + why); if (v) Takeover.Apply(); else Takeover.Release(); }),
            Of("own", "Halo Notes, Paint and Calculator", "Off: the ones from Windows open", "\uE70B", () => !K.PlainApps, v => K.PlainApps = !v),
            Of("lock", "Living lock screen", "Time, weather and music when you lock from Halo", "\uE72E", () => K.LockShow, v => K.LockShow = v),
            Part("menu", "Halo\u2019s desktop menu", "When you right-click the desktop or an icon", "\uE8B0"), Part("box", "Selection box", "In Halo\u2019s colours, also between your icons", "\uE7C9"), Part("snip", "Screenshots", "Print Screen: choose, draw, copy or save", "\uE7F9"), Part("tasks", "Halo Task Manager", "With Ctrl + Shift + Esc", "\uE9D9"),
            Of("dockall", "Dock on every screen", "Off: only on your main screen", "\uE7F4", () => K.Shell.DockAll, v => K.Shell.DockAll = v),
            Of("drag", "See-through while dragging", "With a border around the window you hold", "\uE7C4", () => K.Shell.DragClear > 0, v => K.Shell.DragClear = v ? 85 : 0),
            Of("pointer", "Halo\u2019s round pointer", "Every arrow and hand of your mouse in one soft shape. Other shapes and colours are in Settings > Personalise", "\uE962", () => K.Pointer.On, v => { if (v == K.Pointer.On) return; K.Pointer.Given = true; K.Pointer.On = v; if (v) K.Pointer.Shape = Array.IndexOf(PointerArt.Shapes, "Round"); Pointers.Apply(null); }),
            Of("term", "Halo terminal", "Halo\u2019s colours and commands. Your own settings stay", "\uE756", () => K.Term.Own, v => K.Term.Own = v),
            Of("places", "Apps open where you left them", "The same place, size and screen as last time", "\uE8A7", () => K.AppSet.Places, v => K.AppSet.Places = v),
            Of("again", "Go on where you left off", "After starting the PC, Halo asks whether to open your last apps", "\uE777", () => K.AppSet.Again > 0, v => K.AppSet.Again = v ? 1 : 0),
            Of("share", "Lighter while you share your screen", "Moving themes stand still, so your stream stays smooth", "\uE7F4", () => K.Calm.Share, v => K.Calm.Share = v),
            Of("ring", "Find the pointer with Ctrl", "Tap Ctrl alone and a ring closes in on it", "\uE962", () => K.Once.Find, v => PointerRing.On = v, false),
            Of("away", "Power saving when you are away", "After 10 minutes without mouse or keys. Your own mode comes back softly", "\uEC0A", () => K.Away.On, v => { if (v && !K.Away.On) K.Away.After = 10; K.Away.On = v; }, false),
            Of("updates", "Tell me about new versions", "A notification when Halo has an update", "\uE895", () => K.Updates.Tell, v => K.Updates.Tell = v),
            Of("signin", "Halo before the sign-in", "Clock, weather and music before you type your PIN. Windows asks for permission once", "\uE72E", () => SignIn.Installed, v => { if (App.Preview || v == SignIn.Installed) return; System.Threading.Tasks.Task.Run(delegate { string bad = SignIn.Ask(v); if (bad != null) Log.Write("setup, sign-in: " + bad); }); }, false),
            Of("greet", "Greeting", "A short welcome while your desktop gets ready", "\uE76E", () => K.Welcome, v => K.Welcome = v),
            Of("keys", "Keyboard and mouse sound effects", "Starts with red linear switches at 20%. Choose from nine other keyboards in Settings > Sound", "\uE765", () => K.Sounds.On, v => { K.Sounds.On = v; K.Sounds.Mouse = v; }, false),
            Of("start", "Start with the PC", "Halo is there when you sign in", "\uE7E8", Startup.Get, v => { if (!App.Preview) Startup.Set(v); }) };
        public static void Plug(string id, Func<bool> get, Action<bool> set) { SetupPart p = All.Find(x => x.Id == id); if (p != null) { p.Get = get; p.Set = set; } }
        public static List<SetupPart> Shown { get { return All.Where(p => p.Real).ToList(); } }
    }
}

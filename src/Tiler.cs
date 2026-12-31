using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;
using Rect = System.Windows.Rect;

namespace Halo
{
    public class Win
    { public int Corner, Edge = -1; public bool Cut; public RECT Free;   // Free: where it stood before tiling was switched on
      public System.Windows.Rect? Zone; public RECT Seat;   // the place it was given, while it still has that size
        public IntPtr H; public string Path = "", Aumid = "", Exe = ""; public uint Pid;
        public bool Floating, Tileable, Parked, Fixed; public int Space; public IntPtr Mon;
        public RECT Original, Target, ParkedFrom; public int MinW, MinH;   // smallest size the app accepted so far
        public RECT Rest, FloatAt;            // where it really settled for the current Target; its last free place
        public int Fights; public DateTime FoughtAt, Born = DateTime.Now; public bool Unsure;
        public int PadL, PadT, PadR, PadB;    // the invisible border around what you see
        public string Key { get { return Aumid != "" ? Aumid : Path.ToLowerInvariant(); } }
        public string Title { get { return N.Text(H); } }
        public bool Min { get { return N.IsIconic(H); } }
    }

    // Moves windows in step with the screen's refresh, on its own thread that sleeps when nothing moves.
    // Every request is asynchronous and the next one waits until the app has carried out the last, so a slow or hung app never holds up anything
    // and never gets a backlog. (DeferWindowPos is not used on purpose: asked to be asynchronous it still hands every window to its own app separately, so it gains nothing,
    // and one window that refuses spoils the whole batch; without that it waits for every app, also a hung one.)
    static class Mover
    {
        enum Mode { Spring, Live, Carry, Stretch }
        class Job
        {
            public Mode Mode; public Motion M; public RECT Want, Sent, From; public POINT Grab; public bool Size, Any, Ending, Again, Right, Bottom; public long Stepped, Posted, End;
        }
        static readonly object gate = new object(); static readonly Dictionary<IntPtr, Job> jobs = new Dictionary<IntPtr, Job>(); static readonly AutoResetEvent wake = new AutoResetEvent(false);
        static long Now { get { return Stopwatch.GetTimestamp(); } }
        static double Ms(long from, long to) { return (to - from) * 1000.0 / Stopwatch.Frequency; }
        static Mover() { new Thread(Loop) { IsBackground = true, Name = "mover", Priority = ThreadPriority.AboveNormal }.Start(); }

        public static void Cancel(IntPtr h) { lock (gate) jobs.Remove(h); }   // after this returns nothing more is sent to the window
        public static bool Busy(IntPtr h) { lock (gate) return jobs.ContainsKey(h); }
        public static void To(IntPtr h, RECT to, bool animate)
        {
            lock (gate)
            {
                Job j; jobs.TryGetValue(h, out j); if (j != null && j.Mode == Mode.Spring && j.M.To.Same(to)) return;
                RECT now = N.Rect(h); if (j == null && now.Same(to)) return;
                if (!animate || Config.Now.AnimationMs == 0) { jobs.Remove(h); Put(h, to, true); return; }
                long t = Now; if (j == null || j.Mode != Mode.Spring) j = new Job { M = new Motion(now), Stepped = t };   // a window already on its way keeps its place and speed
                j.Ending = j.Again = false; j.M.Aim(to, TileSpring.Speed(Config.Now.AnimationMs)); jobs[h] = j;
            }
            wake.Set();
        }
        // Straight to this place, as fast as the app can follow (neighbours while you drag a divider).
        public static void Live(IntPtr h, RECT to) { lock (gate) { Job j; if (!jobs.TryGetValue(h, out j) || j.Mode != Mode.Live) { if (N.Rect(h).Same(to)) { jobs.Remove(h); return; } jobs[h] = j = new Job { Mode = Mode.Live }; } j.Want = to; j.Size = true; } wake.Set(); }
        // The window hangs on the mouse until the next To, Live or Cancel.
        public static void Carry(IntPtr h, RECT from, POINT grab, bool size) { lock (gate) jobs[h] = new Job { Mode = Mode.Carry, From = from, Grab = grab, Size = size }; wake.Set(); }
        public static void Stretch(IntPtr h, RECT from, POINT grab, bool right, bool bottom) { lock (gate) jobs[h] = new Job { Mode = Mode.Stretch, From = from, Grab = grab, Right = right, Bottom = bottom, Size = true }; wake.Set(); }
        internal static volatile bool Shows; public static void Preview(RECT c) { Shows = true; lock (gate) DropPreview.Aim(c); wake.Set(); }
        public static void Trail(IntPtr h) { lock (gate) DragTrail.Start(h); wake.Set(); }
        public static void NoTrail() { lock (gate) DragTrail.End(); wake.Set(); }
        public static void NoPreview() { Shows = false; lock (gate) DropPreview.Hide(); wake.Set(); }

        static void Put(IntPtr h, RECT r, bool size) { N.SetWindowPos(h, IntPtr.Zero, r.L, r.T, r.W, r.H, N.NOZORDER | N.NOACTIVATE | N.ASYNC | (size ? 0 : N.NOSIZE)); }
        static void Loop()
        {
            long last = Now;
            while (true)
                try
                {
                    bool busy = false; long t = Now; double dt = Math.Min(0.04, Ms(last, t) / 1000); last = t;
                    lock (gate)
                    {
                        foreach (IntPtr h in jobs.Keys.ToArray()) { if (Step(h, jobs[h], t)) busy = true; else jobs.Remove(h); }
                        if (DropPreview.Step(dt)) busy = true; if (DragTrail.Step(dt)) busy = true;
                    }
                    if (!busy) { wake.WaitOne(); last = Now; continue; }
                    t = Now; if (N.DwmFlush() != 0 || Ms(t, Now) < 0.3) Thread.Sleep(3);   // no composition (screen off): do not spin
                }
                catch (Exception e) { Log.Write("mover: " + e.Message); lock (gate) jobs.Clear(); Thread.Sleep(50); }
        }
        // false = finished
        static bool Step(IntPtr h, Job j, long t)
        {
            RECT r; bool done = false;
            if (j.Mode == Mode.Spring)
            {
                double dt = Math.Min(0.04, Ms(j.Stepped, t) / 1000); j.Stepped = t;   // after a hiccup the motion continues instead of skipping ahead
                if (j.Ending)
                {   // arrived: make sure the app took it over (moving to a screen with another scale can undo the size once)
                    if (N.Rect(h).Same(j.M.To) || Ms(j.End, t) > 140) return false;
                    if (!j.Again && Ms(j.End, t) > 60) { j.Again = true; Put(h, j.M.To, true); } return true;
                }
                done = j.M.Step(dt, TileSpring.Speed(Math.Max(1, Config.Now.AnimationMs))); r = j.M.Now; if (j.M.Resized) { j.M.Resized = false; j.Size = true; }
                if (done) { j.Ending = true; j.End = t; Put(h, j.M.To, true); return true; }
            }
            else if (j.Mode == Mode.Live) r = j.Want;
            else
            {
                POINT p; if (!N.GetCursorPos(out p)) return true; if (N.IsZoomed(h)) return true;   // still on its way back from maximised
                int dx = p.X - j.Grab.X, dy = p.Y - j.Grab.Y; r = j.From;
                if (j.Mode == Mode.Carry) r = new RECT(r.L + dx, r.T + dy, r.R + dx, r.B + dy);
                else { if (j.Right) r.R = Math.Max(r.L + 200, r.R + dx); else r.L = Math.Min(r.R - 200, r.L + dx); if (j.Bottom) r.B = Math.Max(r.T + 150, r.B + dy); else r.T = Math.Min(r.B - 150, r.T + dy); }
            }
            if (j.Any && r.Same(j.Sent) && !(j.Mode == Mode.Spring && j.Size)) return j.Mode != Mode.Live || Ms(j.Posted, t) < 60;
            if (j.Any)
            {
                RECT now = N.Rect(h); bool took = now.L == j.Sent.L && now.T == j.Sent.T;
                if (!took && Ms(j.Posted, t) < 50) return true;             // still working on the last one
                if (!took && N.IsHungAppWindow(h)) return false;            // the tiler tries again once it answers
            }
            bool size = j.Size || j.Any && (r.W != j.Sent.W || r.H != j.Sent.H); Put(h, r, size); j.Sent = r; j.Any = true; j.Posted = t; if (j.Mode == Mode.Spring || j.Mode == Mode.Carry) j.Size = false; return true;
        }
    }

    public class Tiler
    {
        static class Api
        {
            [StructLayout(LayoutKind.Sequential)] public struct GUI { public int cb, Flags; public IntPtr Active, Focus, Capture, Menu, MoveSize, Caret; public RECT R; }
            [DllImport("user32.dll")] public static extern bool GetGUIThreadInfo(uint tid, ref GUI g);
            [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr h);
            public static bool Moving(IntPtr h) { uint p; var g = new GUI { cb = Marshal.SizeOf(typeof(GUI)) }; return GetGUIThreadInfo(N.GetWindowThreadProcessId(h, out p), ref g) && (g.Flags & 2) != 0; }
        }
        class Plan { public Mon M; public IntPtr Over; public Side S; public RECT Cell; }
        class Session   // a window being dragged or resized by hand
        {
            public Win W; public bool Keys, Move, Size, Tiled, Zoomed, Loose; public POINT Grab; public RECT Raw, Frame; public Plan Plan; public DateTime Since = DateTime.Now; public int Quiet;
            public SnapDrag Snap; public bool Moved; public List<Win> Row; public List<RECT> Cells;   // neighbours in their places, and where they were
            public Desk D; public Desk Undo; public Tree.Grip GX, GY; public int EX, EY;
        }
        enum How { Glide, Jump, Live }

        public readonly List<Win> Wins = new List<Win>();
        public List<Mon> Mons = new List<Mon>();
        public readonly Dictionary<string, int> Space = new Dictionary<string, int>();        // monitor -> workspace in view
        readonly Dictionary<string, Desk> desks = new Dictionary<string, Desk>(); readonly List<IntPtr> recent = new List<IntPtr>();   // last focused first
        public event Action Changed; public event Action FocusChanged;
        public IntPtr Active; public bool Paused; public volatile IntPtr[] Handles = new IntPtr[0];
        readonly Dispatcher ui; readonly DispatcherTimer soon, check, follow; readonly List<IntPtr> hooks = new List<IntPtr>(), dialogs = new List<IntPtr>(); N.WinEventProc keep, keepLoc; IntPtr locHook; uint locThread; bool activeZoomed;
        IntPtr bordered, lifted; Session drag; DateTime quiet = DateTime.MinValue, asked = DateTime.MaxValue; bool started;
        static readonly int me = Process.GetCurrentProcess().Id;
        static string StateFile { get { return System.IO.Path.Combine(Config.Dir, "windows.state"); } }

        public Tiler(Dispatcher d)
        {
            ui = d; Mons = N.Monitors();
            soon = new DispatcherTimer(TimeSpan.FromMilliseconds(70), DispatcherPriority.Normal, delegate { soon.Stop(); asked = DateTime.MaxValue; Scan(); }, d); soon.Stop();
            check = new DispatcherTimer(TimeSpan.FromMilliseconds(450), DispatcherPriority.Background, delegate { check.Stop(); Measure(); }, d); check.Stop();
            follow = new DispatcherTimer(TimeSpan.FromMilliseconds(12), DispatcherPriority.Normal, delegate { Follow(); }, d); follow.Stop();   // only while you drag
        }
        public void Start()
        {
            keep = OnEvent; keepLoc = OnActiveMoved;
            foreach (uint[] r in new[] { new uint[] { 3, 3 }, new uint[] { 0x000A, 0x000B }, new uint[] { 0x0016, 0x0017 }, new uint[] { 0x8001, 0x8003 }, new uint[] { 0x8017, 0x8018 } })
                hooks.Add(N.SetWinEventHook(r[0], r[1], IntPtr.Zero, keep, 0, 0, 0));
            WindowsSnap.Off(); Scan(); started = true; SetActive(N.GetForegroundWindow());
        }
        public List<Win> ByUse() { var l = recent.Select(Find).Where(w => w != null).ToList(); foreach (Win w in Wins) if (!l.Contains(w)) l.Add(w); return l; }
        public Win Find(IntPtr h) { return Wins.Find(w => w.H == h); }
        public Mon MonOf(Win w) { return Mons.Find(m => m.Handle == w.Mon) ?? Mons[0]; }
        public int Current(Mon m) { int s; return Space.TryGetValue(m.Name, out s) ? s : 1; }
        Desk DeskOf(Mon m, int space) { string id = m.Name + "#" + space; Desk d; if (!desks.TryGetValue(id, out d)) desks[id] = d = new Desk(Config.Now.Layout); return d; }
        Desk DeskOf(Mon m) { return DeskOf(m, Current(m)); }
        public string LayoutOf(Mon m) { return DeskOf(m).Kind; }
        public void SetLayout(Mon m, string kind)   // dwindle, master, columns, monocle. The same one again evens out the sizes.
        {
            Mon x = Mons.Find(o => o.Name == m.Name); if (x == null) return; DeskOf(x).Set(kind);
            if (kind == "monocle") foreach (Win w in Tiled(x)) if (w.H == Active) N.SetWindowPos(w.H, IntPtr.Zero, 0, 0, 0, 0, N.NOSIZE | N.NOMOVE | N.NOACTIVATE | N.ASYNC);   // the one you were using stays in front
            Arrange(true); if (Changed != null) Changed();
        }
        public Mon MouseMon() { POINT p; N.GetCursorPos(out p); return At(p); }
        Mon At(POINT p) { IntPtr h = N.MonitorFromPoint(p, 2); return Mons.Find(m => m.Handle == h) ?? Mons[0]; }
        public Mon ActiveMon() { Win w = Find(Active); return w != null ? MonOf(w) : MouseMon(); }

        void OnEvent(IntPtr k, uint ev, IntPtr h, int obj, int child, uint th, uint time)
        {
            try
            {
                if (obj != 0 || child != 0 || h == IntPtr.Zero) return; Stale();
                if (ev == 3) { StartGuard.Seen(h); SetActive(h); Soon(); return; } if (ev == 0x8001 || ev == 0x8002 || ev == 0x8003 || ev == 0x8018) Fold.Event(ev, h, Find(h));
                if (ev == 0x0A) { Win w = Find(h); if (w != null && drag == null) Begin(new Session { W = w, Raw = N.Rect(h), Frame = N.Frame(h), Zoomed = N.IsZoomed(h) }); return; }
                if (ev == 0x0B) { if (drag != null && drag.W.H == h && !drag.Keys) Finish(false); return; }
                if (ev == 0x8001 || ev == 0x8003 || ev == 0x8017) { if (Find(h) != null) Soon(); return; }
                if (N.GetAncestor(h, 2) != h) return; if (ev == 0x8002 && !dialogs.Contains(h)) { IntPtr o = N.GetWindow(h, 4); if (o != IntPtr.Zero && Find(o) != null) dialogs.Add(h); }
                Soon();
            }
            catch (Exception e) { Log.Write("tiler event: " + e.Message); }
        }
        // Maximise and restore by title-bar button send no other signal; this listens to the active app's thread only.
        void OnActiveMoved(IntPtr k, uint ev, IntPtr h, int obj, int child, uint th, uint time)
        {
            try { if (obj != 0 || child != 0 || h != Active) return; Stale(); if (drag == null) Fold.Moved(h); bool z = N.IsZoomed(h); if (z != activeZoomed) { activeZoomed = z; Soon(); } } catch (Exception e) { Log.Write("tiler event: " + e.Message); }
        }
        public void Soon()   // waits for a quiet moment, but never longer than a third of a second
        {
            if (asked == DateTime.MaxValue) asked = DateTime.Now; else if (soon.IsEnabled && (DateTime.Now - asked).TotalMilliseconds > 260) return;
            soon.Stop(); soon.Start();
        }

        // ---- which windows count as app windows
        public static Predicate<IntPtr> Only;   // tests set this so the tiler can never touch anything but their own windows
        public static readonly HashSet<IntPtr> Bare = new HashSet<IntPtr>();   // Halo windows without a line around them
        public static readonly HashSet<IntPtr> Own = new HashSet<IntPtr>();   // Halo's own app windows (files, settings): tiled like any other program
        internal static bool IsApp(IntPtr h)
        {
            if (Only != null && !Only(h)) return false;
            if (!N.IsWindowVisible(h) || N.Cloaked(h)) return false;
            if (Only != null) return true;
            long ex = N.GetLong(h, -20).ToInt64();
            if ((ex & 0x80) != 0 && (ex & 0x40000) == 0) return false;
            if ((ex & 0x08000000) != 0 && (ex & 0x40000) == 0) return false;
            if (N.GetWindow(h, 4) != IntPtr.Zero && (ex & 0x40000) == 0) return false;
            string c = N.Class(h);
            if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd" || c == "Windows.UI.Core.CoreWindow" || c == "Shell_SystemDialogProxy") return false;
            if (N.Text(h) == "" || Burner.Resting(h)) return false;
            return N.Pid(h) != me || Own.Contains(h);
        }
        internal static Win Make(IntPtr h)
        {
            var w = new Win { H = h, Pid = N.Pid(h), Original = N.Rect(h) };
            if (N.Class(h) == "ApplicationFrameWindow")
                N.EnumChildWindows(h, delegate(IntPtr c, IntPtr l) { uint p = N.Pid(c); if (p != w.Pid) { w.Pid = p; return false; } return true; }, IntPtr.Zero);
            N.Process(w.Pid, out w.Path, out w.Aumid);
            w.Exe = w.Path == "" ? "" : System.IO.Path.GetFileNameWithoutExtension(w.Path).ToLowerInvariant();
            if (Files.Owns(h)) { w.Exe = "explorer"; w.Path = Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\explorer.exe"; }   // sits under the dock's Files tile
            else if (DeskWindow.IdOf(h) != null) { w.Aumid = DeskWindow.IdOf(h); w.Path = ""; w.Exe = DeskWindow.IdOf(h).Split('_')[0].ToLowerInvariant(); }
            else if (TaskHub.Owns(h)) { w.Exe = "taskmgr"; w.Path = TaskHub.Exe; w.Aumid = ""; }
            else if (Own.Contains(h)) w.Aumid = "windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel";   // Halo's settings window: its own name and icon in the dock
            else { string film = FilmWeb.Owner(h, w.Exe); if (film != null) { w.Aumid = film; w.Path = ""; w.Exe = film.Split('!')[0].ToLowerInvariant(); } }   // a film service in its own browser window
            return w;
        }
        static bool Never(Win w) { return w.Exe == "" || Config.Now.NeverTile.Exists(x => string.Equals(x, w.Exe, StringComparison.OrdinalIgnoreCase)); }
        static bool CanTile(Win w)
        {
            long s = N.GetLong(w.H, -16).ToInt64();
            if ((s & 0x00040000) == 0 || (s & 0x00C00000) != 0x00C00000 && (s & 0x00020000) == 0) return false;   // must be resizable and a normal window
            if (Never(w)) return false;
            RECT r = N.Rect(w.H); return N.IsIconic(w.H) || (r.W >= 380 && r.H >= 280);
        }

        public void Scan()
        {
            if (drag != null) return;
            var seen = new HashSet<IntPtr>(); bool changed = false; var fresh = new List<Win>();
            N.EnumWindows(delegate(IntPtr h, IntPtr l) { if (IsApp(h)) seen.Add(h); return true; }, IntPtr.Zero);
            for (int i = Wins.Count - 1; i >= 0; i--) if (!seen.Contains(Wins[i].H)) { Mover.Cancel(Wins[i].H); recent.Remove(Wins[i].H); Fold.Gone(Wins[i].H); Wins.RemoveAt(i); changed = true; }
            foreach (IntPtr h in seen)
            {
                Win w = Find(h);
                if (w == null)
                {
                    w = Make(h); w.Tileable = CanTile(w); w.Unsure = N.IsIconic(h);
                    IntPtr mh = N.MonitorFromWindow(h, 2); Mon m = Mons.Find(x => x.Handle == mh) ?? Mons[0];
                    w.Mon = m.Handle; w.Space = Current(m); Wins.Add(w); fresh.Add(w); changed = true; WinFit.One(w.H);
                }
                else if (w.Unsure && !w.Min) { w.Unsure = false; if (w.Tileable != CanTile(w)) { w.Tileable = !w.Tileable; changed = true; } }   // first seen minimised: judge it now
                else if (!w.Tileable && !w.Fixed && (DateTime.Now - w.Born).TotalSeconds < 6 && CanTile(w)) { w.Tileable = true; changed = true; }   // some apps start small and then grow
                else if (!w.Parked && !w.Min && (!Config.Now.Tiling || !w.Tileable || w.Floating))
                {   // a free window follows the monitor it is on
                    IntPtr mh = N.MonitorFromWindow(h, 2);
                    if (mh != w.Mon) { Mon m = Mons.Find(x => x.Handle == mh); if (m != null) { w.Mon = mh; w.Space = Current(m); changed = true; } }
                }
            }
            foreach (Win w in Wins) if (!w.Parked && !w.Min && w.Space != Current(MonOf(w))) w.Space = Current(MonOf(w));   // restored from the dock
            foreach (Win w in Wins) Fold.Note(w);
            Handles = Wins.Select(w => w.H).ToArray(); Arrange(true); Corners(false); Lines(false); if (started) foreach (Win w in fresh) { AppKeep.Came(w); Centre(w); } Dialogs(); if (changed) SaveState();
            if (Changed != null) Changed();
        }
        // Small and fixed-size windows are not tiled; they open in the middle of the screen.
        void Centre(Win w)
        {
            if (Paused || !Config.Now.Tiling || w.Tileable || w.Min || Never(w) || (N.GetLong(w.H, -16).ToInt64() & 0x00C00000) != 0x00C00000 || N.IsZoomed(w.H)) return;
            Mon m = MonOf(w); if (FullscreenOn(m)) return; Middle(w.H, Area(m), Area(m));
        }
        void Dialogs()   // a dialog that opened away from its window (apps remember old places) comes to it
        {
            if (dialogs.Count == 0) return; var all = dialogs.ToArray(); dialogs.Clear(); if (Paused || !Config.Now.Tiling) return;
            foreach (IntPtr h in all)
            {
                Win o = Find(N.GetWindow(h, 4)); if (o == null || o.Parked || o.Min || !o.Tileable || !N.IsWindowVisible(h) || N.Cloaked(h) || N.IsZoomed(h)) continue;
                if ((N.GetLong(h, -16).ToInt64() & 0x00C00000) != 0x00C00000 || (N.GetLong(h, -20).ToInt64() & 0x80) != 0) continue;
                RECT r = N.Rect(h), p = o.Floating || o.Target.W == 0 ? N.Rect(o.H) : o.Target; if (!p.Has((r.L + r.R) / 2, (r.T + r.B) / 2)) Middle(h, p, Area(MonOf(o)));
            }
        }
        static void Middle(IntPtr h, RECT over, RECT area)
        {
            RECT r = N.Rect(h); if (r.W > area.W || r.H > area.H || r.W < 1) return;
            int x = Math.Max(area.L, Math.Min(area.R - r.W, (over.L + over.R - r.W) / 2)), y = Math.Max(area.T, Math.Min(area.B - r.H, (over.T + over.B - r.H) / 2)); Mover.To(h, new RECT(x, y, x + r.W, y + r.H), true);
        }

        void SetActive(IntPtr h)
        {
            IntPtr root = N.GetAncestor(h, 3); if (root != IntPtr.Zero && Find(root) != null) h = root;
            Win w = Find(h); if (w == null && N.Pid(h) == me && !Own.Contains(h)) return;
            Active = h; recent.Remove(h); recent.Insert(0, h); if (recent.Count > 40) recent.RemoveAt(40);
            if (w != null && w.Parked && DateTime.Now > quiet) { Mon m = MonOf(w); Go(m, w.Space, false); }   // opened from a notification or Alt+Tab
            Border(w != null ? h : IntPtr.Zero); Listen(h);
            Fold.Focused(h); if (FocusChanged != null) FocusChanged();
        }
        void Listen(IntPtr h)
        {
            uint pid = 0, tid = h == IntPtr.Zero || keepLoc == null ? 0 : N.GetWindowThreadProcessId(h, out pid); activeZoomed = N.IsZoomed(h); if (tid == locThread) return;
            if (locHook != IntPtr.Zero) Api.UnhookWinEvent(locHook); locThread = tid; locHook = tid == 0 ? IntPtr.Zero : N.SetWinEventHook(0x800B, 0x800B, IntPtr.Zero, keepLoc, pid, tid, 0);
        }
        void Corners(bool leave)
        {
            foreach (Win w in Wins) { int want = leave ? 0 : 2; if (want != w.Corner) { w.Corner = want; w.Cut = !leave && DragGlass.Cut(w.H); N.Attr(w.H, 33, want); } }   // every window is round, also those that ask for square corners and those in a place; so the line around them is round too
        }
        void Border(IntPtr h)
        {
            bordered = h; Lines(false);
        }
        // The thin line around every app, in the accent colour; the one you work in is the brightest. Where the corners cannot be round there is no line: a square one looks broken.
        public void Lines(bool leave)
        {
            var c = Ui.Accent; string mode = leave ? "off" : Config.Now.KeySet.Lines; foreach (Win w in Wins) { int want = Bare.Contains(w.H) || !leave && mode == "off" && w.H != lifted || !leave && !Config.Now.KeySet.GameEdge && GameLine.IsGame(w.Path) ? -2 : w.H == lifted && !leave ? (int)GameLine.Colour(c) : GameLine.Tone(mode, w.H == bordered, c); if (!leave && (want >= 0 && w.Cut || !Round.Works && Round.Lines)) want = -2; if (want != w.Edge) { w.Edge = want; N.Attr(w.H, 34, want); } }
        }


        // ---- layout
        public RECT Area(Mon m)
        {
            var mi = new N.MONITORINFOEX { cb = Marshal.SizeOf(typeof(N.MONITORINFOEX)) };
            if (N.GetMonitorInfo(m.Handle, ref mi)) m.Work = mi.Work; int g = GapOf(m); RECT r = m.Work;
            return new RECT(r.L + g, r.T + g, r.R - g, r.B - g);   // a dock that is always there has its own strip (Dock.Strip)
        }
        static int GapOf(Mon m) { return (int)(Config.Now.Gap * m.Scale); }
        // Every tiled window has a seat, also while it is maximised, so restoring it never shuffles the others.
        public List<Win> Tiled(Mon m) { int s = Current(m); return Wins.FindAll(w => w.Mon == m.Handle && w.Space == s && w.Tileable && !w.Floating && !w.Min); }

        void Sync(Mon m, Desk d, List<Win> l)
        {
            Tree t = d.Tree; var have = t.Leaves(); foreach (Node n in have) if (!l.Exists(w => w.H == n.H)) { t.Remove(n.H, true); d.Shown = t; }
            t.Forget(h => Find(h) == null); var add = l.FindAll(w => t.Find(w.H) == null); if (add.Count == 0) { Mins(t, l); return; }
            if (t.Root == null && add.Count > 1) add = add.OrderBy(w => { RECT r = N.Rect(w.H); return r.L + r.R; }).ToList();   // first time: left to right as they stand
            IntPtr last = IntPtr.Zero;
            foreach (Win w in add)
            {
                t.Layout(Area(m), GapOf(m)); IntPtr by = last; if (by == IntPtr.Zero || started) by = recent.Find(h => h != w.H && t.Find(h) != null);
                t.Insert(w.H, by); last = w.H;
            }
            d.Shown = t; Mins(t, l);
        }
        static void Mins(Tree t, List<Win> l) { foreach (Node n in t.Leaves()) { Win w = l.Find(x => x.H == n.H); if (w != null) { n.MinW = w.MinW; n.MinH = w.MinH; } } }

        public void Arrange(bool animate) { Arrange(animate ? How.Glide : How.Jump, IntPtr.Zero); Corners(false); }
        void Arrange(How how, IntPtr skip)
        {
            if (Paused || !Config.Now.Tiling) return;
            foreach (Mon m in Mons)
            {
                Desk d = DeskOf(m); if (how == How.Live && drag != null && drag.D != d) continue;
                List<Win> l = Tiled(m); Sync(m, d, l); if (l.Count == 0 || how != How.Live && FullscreenOn(m)) continue;
                var cells = d.Cells(Area(m), GapOf(m)); foreach (Win w in l) { RECT c; if (w.H != skip && cells.TryGetValue(w.H, out c)) Place(m, w, c, how); }
            }
        }
        void Measure()   // a little after arranging: did every window accept its place?
        {
            bool again = false; if (Paused || !Config.Now.Tiling || drag != null) return;
            foreach (Win w in Wins.ToList())
            {
                if (w.Parked || w.Min || !w.Tileable || w.Floating || w.Target.W == 0 || w.Rest.W != 0 || N.IsZoomed(w.H) || N.IsHungAppWindow(w.H) || Covers(w.H, MonOf(w))) continue;
                if (Mover.Busy(w.H)) { check.Start(); continue; }
                RECT r = N.Rect(w.H), t = w.Target; int fw = r.W - w.PadL - w.PadR, fh = r.H - w.PadT - w.PadB; bool big = r.W > t.W + 8 || r.H > t.H + 8, off = Math.Abs(r.L - t.L) > 8 || Math.Abs(r.T - t.T) > 8;
                if (r.W > t.W + 8 && fw > w.MinW) { w.MinW = fw; again = true; } else if (r.W <= t.W + 8 && fw < w.MinW - 8) w.MinW = 0;   // it can get smaller after all
                if (r.H > t.H + 8 && fh > w.MinH) { w.MinH = fh; again = true; } else if (r.H <= t.H + 8 && fh < w.MinH - 8) w.MinH = 0;
                if (big || off) { if (Fight(w)) again = true; else if (off) again = true; else w.Rest = r; } else w.Rest = r;   // slightly smaller is fine: terminals round to whole letters
            }
            if (again) Arrange(true);
        }
        // Counts how often a window refuses or undoes its place. true = we gave up and let it float.
        bool Fight(Win w)
        {
            if ((DateTime.Now - w.FoughtAt).TotalSeconds > 20) w.Fights = 0; w.FoughtAt = DateTime.Now; if (++w.Fights < 5) return false;
            w.Floating = true; w.Fights = 0; Mover.Cancel(w.H); Log.Write("left floating, keeps changing its own size: " + w.Exe); return true;
        }
        void Pads(Win w)
        {
            RECT o = N.Rect(w.H), f = N.Frame(w.H), p = N.Rect(w.H); if (!o.Same(p) || f.W <= 0) return; int a = f.L - o.L, b = f.T - o.T, c = o.R - f.R, d = o.B - f.B;
            if (Math.Min(Math.Min(a, b), Math.Min(c, d)) < -4 || Math.Max(Math.Max(a, b), Math.Max(c, d)) > 40) a = b = c = d = 0; w.PadL = a; w.PadT = b; w.PadR = c; w.PadB = d;
        }
        void Place(Mon m, Win w, RECT cell, How how)
        {
            if (N.IsHungAppWindow(w.H)) return; if (N.IsZoomed(w.H) || Covers(w.H, m)) { w.Rest = new RECT(); return; }
            bool moving = Mover.Busy(w.H); if (!moving) Pads(w);
            var t = new RECT(cell.L - w.PadL, cell.T - w.PadT, cell.R + w.PadR, cell.B + w.PadB); bool same = t.Same(w.Target);
            if (how == How.Live) { if (same && !moving) return; w.Target = t; w.Rest = new RECT(); Mover.Live(w.H, t); return; }
            if (same && !moving && w.Rest.W > 0) { if (N.Rect(w.H).Same(w.Rest)) return; if (Fight(w)) { Soon(); return; } }
            w.Target = t; w.Rest = new RECT(); w.Parked = false; check.Stop(); check.Start(); Mover.To(w.H, t, how == How.Glide);
        }

        // ---- workspaces: windows of other workspaces wait far below the screens, never hidden or minimised
        const int Far = 20000;
        void Park(Win w) { if (w.Parked || w.Min) return; Mover.Cancel(w.H); w.Rest = new RECT(); w.ParkedFrom = N.Rect(w.H); w.Parked = true; N.SetWindowPos(w.H, IntPtr.Zero, w.ParkedFrom.L, w.ParkedFrom.T + Far, 0, 0, N.NOSIZE | N.NOZORDER | N.NOACTIVATE | N.ASYNC); }
        void Unpark(Win w) { if (!w.Parked) return; Mover.Cancel(w.H); w.Rest = new RECT(); w.Parked = false; N.SetWindowPos(w.H, IntPtr.Zero, w.ParkedFrom.L, w.ParkedFrom.T, 0, 0, N.NOSIZE | N.NOZORDER | N.NOACTIVATE | N.ASYNC); }
        public void Go(Mon m, int s, bool focus)
        {
            if (s < 1 || s > Rooms.Count || s == Current(m)) return; if (drag != null) { if (!drag.Keys) return; Finish(true); }
            quiet = DateTime.Now.AddMilliseconds(400); Space[m.Name] = s; KeySound.Ui("space");
            foreach (Win w in Wins) if (w.Mon == m.Handle) { if (w.Space == s) Unpark(w); else Park(w); }
            SaveState(); Arrange(false);
            if (focus)
            {
                Win w = recent.Select(Find).FirstOrDefault(x => x != null && x.Mon == m.Handle && x.Space == s && !x.Min) ?? Wins.FindLast(x => x.Mon == m.Handle && x.Space == s && !x.Min);
                if (w != null) N.Focus(w.H); else { Active = IntPtr.Zero; Border(IntPtr.Zero); N.SetForegroundWindow(N.FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Progman", null)); }
            }
            if (Changed != null) Changed();
            if (FocusChanged != null) FocusChanged();
        }
        public void Send(Win w, int s)
        {
            if (w == null || s < 1 || s > Rooms.Count || w.Space == s || drag != null) return;
            Mon m = MonOf(w); w.Space = s; if (s == Current(m)) Unpark(w); else Park(w);
            SaveState(); Arrange(true); if (Changed != null) Changed();
        }

        // ---- actions
        public void Act(string a, int n)
        {
            Win w = Find(Active); Mon m = ActiveMon(); if (drag != null) return; if (!Config.Now.Tiling && (a == "focus" || a == "swap")) { Arrow(w, n, a == "swap"); return; }
            switch (a)
            {
                case "space": Go(m, n, true); break;
                case "send": Send(w, n); break;
                case "next": Go(m, Current(m) % Rooms.Count + 1, true); break;
                case "prev": Go(m, (Current(m) + Rooms.Count - 2) % Rooms.Count + 1, true); break;
                case "close": if (w != null) N.PostMessage(w.H, 0x10, IntPtr.Zero, IntPtr.Zero); break;
                case "float": if (w != null) Float(w, !w.Floating); break;
                case "max": if (w != null) { N.ShowWindowAsync(w.H, N.IsZoomed(w.H) ? 9 : 3); Soon(); } break;
                case "layout": SetLayout(m, Tree.Kinds[(Array.IndexOf(Tree.Kinds, LayoutOf(m)) + 1) % Tree.Kinds.Length]); break;
                case "grow": case "shrink": if (w != null && Config.Now.Tiling && LayoutOf(m) != "monocle") { Desk d = DeskOf(m); d.Adopt(); if (d.Tree.Grow(w.H, a == "grow" ? 0.05 : -0.05)) Arrange(true); } break;
                case "focus": { Win t = Neighbour(w, n); if (t != null) N.Focus(t.H); break; }
                case "swap": { Win t = Neighbour(w, n); if (t != null) Swap(w, t); break; }
            }
        }
        public void Float(Win w, bool on)
        {
            if (w == null || !Config.Now.Tiling || !w.Tileable || w.Floating == on || Find(w.H) != w) return; w.Floating = on; w.Fights = 0;
            if (on && !w.Parked && !w.Min && !N.IsZoomed(w.H))
            {
                RECT r = Area(MonOf(w)), f = w.FloatAt; int ww = r.W * 6 / 10, hh = r.H * 7 / 10, x = r.L + (r.W - ww) / 2, y = r.T + (r.H - hh) / 2;
                if (f.W < 200 || f.H < 100 || !r.Has((f.L + f.R) / 2, f.T + 10)) f = new RECT(x, y, x + ww, y + hh); Mover.To(w.H, f, true);
                N.SetWindowPos(w.H, IntPtr.Zero, 0, 0, 0, 0, N.NOSIZE | N.NOMOVE | N.NOACTIVATE | N.ASYNC);
            }
            else if (!on && !w.Parked && !w.Min && !N.IsZoomed(w.H)) w.FloatAt = N.Rect(w.H);
            w.Target = w.Rest = new RECT(); Arrange(true); if (Changed != null) Changed();
        }
        bool Seated(Win w) { return Config.Now.Tiling && w != null && w.Tileable && !w.Floating && !w.Min && !w.Parked; }
        void Swap(Win a, Win b)
        {
            if (!Seated(a) || !Seated(b)) return; Desk x = DeskOf(MonOf(a)), y = DeskOf(MonOf(b)); if (x.Tree.Find(a.H) == null && x.Shown.Find(a.H) == null || y.Tree.Find(b.H) == null) return;
            Desk.Drop(x, y, a.H, b.H, Side.Swap, a.MinW, a.MinH); Trade(a, b); Arrange(true); if (Changed != null) Changed();
        }
        static void Trade(Win a, Win b) { IntPtr m = a.Mon; int s = a.Space; a.Mon = b.Mon; a.Space = b.Space; b.Mon = m; b.Space = s; }
        static RECT Where(Win w) { return w.Target.W > 0 && !w.Floating && w.Tileable && !N.IsZoomed(w.H) ? w.Target : N.Rect(w.H); }
        Win Neighbour(Win w, int dir)   // 0 left, 1 up, 2 right, 3 down
        {
            if (w != null && Seated(w) && LayoutOf(MonOf(w)) == "monocle")
            {   // one at a time: arrows leaf through the stack
                var l = DeskOf(MonOf(w)).Tree.Leaves(); int i = l.FindIndex(n => n.H == w.H); if (i >= 0 && l.Count > 1) return Find(l[(i + (dir < 2 ? l.Count - 1 : 1)) % l.Count].H);
            }
            RECT r = w != null ? Where(w) : new RECT(); double best = 1e9; Win hit = null;
            foreach (Win o in Wins)
            {
                if (o == w || o.Parked || o.Min) continue; if (w == null) return o;
                RECT q = Where(o); double dx = (q.L + q.R - r.L - r.R) / 2.0, dy = (q.T + q.B - r.T - r.B) / 2.0;
                double along = dir == 0 ? -dx : dir == 2 ? dx : dir == 1 ? -dy : dy, across = Math.Abs(dir % 2 == 0 ? dy : dx);
                if (along < 20) continue; double d = along + across * 2; if (d < best) { best = d; hit = o; }
            }
            return hit;
        }

        // ---- dragging
        // Title-bar drags are done by the app itself; we watch, show where the window will land and put it there on release.
        // Windows key drags come from Keys: BeginDrag, then EndDrag. All of this runs on the UI thread.
        void Begin(Session s)
        {
            Mover.Cancel(s.W.H); s.Tiled = Seated(s.W); s.D = DeskOf(MonOf(s.W)); s.Undo = s.D.Copy(); drag = s; if (s.Zoomed) s.Move = true;
            if (!Config.Now.Tiling) { s.W.Seat = Seat(s.W); if (s.W.Seat.W == 0) s.W.Zone = null; }
            if (s.Tiled || !Config.Now.Tiling) try { DropPreview.Create(); DragTrail.Create(); } catch (Exception e) { Log.Write("drop preview: " + e.Message); }
            follow.Start();
        }
        public void BeginDrag(IntPtr h, POINT p, bool size)
        {
            Win w = Find(h); if (w == null || N.IsHungAppWindow(h)) return; if (drag != null) Finish(true); if (drag != null) return;
            var s = new Session { W = w, Keys = true, Size = size, Move = !size, Grab = p, Raw = N.Rect(h), Frame = N.Frame(h), Zoomed = N.IsZoomed(h) }; if (size && s.Zoomed) return; Begin(s); s.Move = !size; if (Only == null) N.Focus(h);
            if (!size)
            {
                if (!s.Zoomed) Mover.Carry(h, s.Raw, p, false); return;
            }
            bool right = p.X > (s.Frame.L + s.Frame.R) / 2, low = p.Y > (s.Frame.T + s.Frame.B) / 2;
            if (!s.Tiled) { Mover.Stretch(h, s.Raw, p, right, low); return; }
            if (s.D.Kind == "monocle") return; s.D.Adopt(); Tree tr = s.D.Tree;
            s.GX = tr.GripAt(h, right ? Side.Right : Side.Left) ?? tr.GripAt(h, right ? Side.Left : Side.Right); s.GY = tr.GripAt(h, low ? Side.Bottom : Side.Top) ?? tr.GripAt(h, low ? Side.Top : Side.Bottom);
            if (s.GX != null) s.EX = Tree.Edge(s.GX); if (s.GY != null) s.EY = Tree.Edge(s.GY);
        }
        internal RECT Aimed { get { return drag == null || drag.Plan == null ? new RECT() : drag.Plan.Cell; } }   // for tests
        public void EndDrag(bool cancel) { if (drag != null && drag.Keys) Finish(cancel); }

        void Follow()   // while dragging, about 60 times a second
        {
            Session s = drag; if (s == null) { follow.Stop(); return; }
            try
            {
                POINT p; if (!N.GetCursorPos(out p) || !N.IsWindow(s.W.H)) { Finish(true); return; }   // the screen was locked or the window closed
                RECT r = N.Rect(s.W.H);
                if (!s.Keys)
                {
                    if (Api.Moving(s.W.H)) s.Quiet = 0; else if (++s.Quiet > 25) { Finish(false); return; }   // the end signal got lost
                    if (!s.Move && !s.Size) { if (r.Same(s.Raw)) return; if (Math.Abs(r.W - s.Raw.W) > 1 || Math.Abs(r.H - s.Raw.H) > 1) s.Size = true; else s.Move = true; }
                }
                if (s.Keys && s.Zoomed && !s.Loose) { if (Math.Abs(p.X - s.Grab.X) + Math.Abs(p.Y - s.Grab.Y) < 14) return; Loosen(s); }
                if (!Config.Now.Tiling) { Free(s, p, r); return; }
                if (!s.Tiled) return;
                if (s.Size) { Divide(s, p); return; }
                if (s.Keys ? Math.Abs(p.X - s.Grab.X) + Math.Abs(p.Y - s.Grab.Y) < 14 && s.Plan == null : Math.Abs(r.L - s.Raw.L) + Math.Abs(r.T - s.Raw.T) < 14 && s.Plan == null) return;
                if (!s.Moved) { s.Moved = true; Lift(s.W); if (Config.Now.DragTrail && !Config.Now.Shell.DragLine && !Easy.On && Config.Now.AnimationMs > 0) Mover.Trail(s.W.H); }
                Plan was = s.Plan; s.Plan = Think(p, s.W, was); if (s.Plan == null) Mover.NoPreview(); else if (was == null || !was.Cell.Same(s.Plan.Cell)) Mover.Preview(s.Plan.Cell);
            }
            catch (Exception e) { Log.Write("drag: " + e); Finish(true); }
        }
        // The window in your hand: a little see-through, with a thin round border.
        void Lift(Win w) { DragGlass.On(w.H, GameLine.IsGame(w.Path)); LiftBox.On(w.H); if (!Config.Now.Shell.DragLine) return; lifted = w.H; Lines(false); }
        void Lower(Win w) { DragGlass.Off(w.H); LiftBox.Off(); if (lifted == IntPtr.Zero) return; lifted = IntPtr.Zero; Lines(false); }
        // ---- free windows
        // On: remembers where every window stood. Off: they glide back there.
        public void SetTiling(bool on)
        {
            if (Config.Now.Tiling == on) return; if (drag != null) Finish(true); Config.Now.Tiling = on;
            foreach (Win w in Wins)
            {
                if (on) { bool seated = Seat(w).W > 0; RECT r = w.Parked ? w.ParkedFrom : N.Rect(w.H); w.Free = w.Min || N.IsZoomed(w.H) ? new RECT() : seated && w.FloatAt.W > 100 ? w.FloatAt : r; w.Zone = null; w.Seat = w.Target = w.Rest = new RECT(); w.Floating = false; w.Fights = 0; continue; }
                RECT b = w.Free; w.Free = w.Target = w.Rest = new RECT(); w.Floating = false; if (b.W < 100 || w.Min || !w.Tileable) continue; Mon m = MonOf(w); RECT a = Area(m); if (!a.Has((b.L + b.R) / 2, Math.Max(a.T, b.T + 10))) { int W = Math.Min(b.W, a.W), H = Math.Min(b.H, a.H), x = a.L + (a.W - W) / 2, y = a.T + (a.H - H) / 2; b = new RECT(x, y, x + W, y + H); }
                w.FloatAt = b; if (w.Parked) { N.SetWindowPos(w.H, IntPtr.Zero, b.L, b.T + Far, b.W, b.H, N.NOZORDER | N.NOACTIVATE | N.ASYNC); w.ParkedFrom = b; } else if (!N.IsZoomed(w.H)) Mover.To(w.H, b, true);
            }
            if (on) desks.Clear(); SaveState(); Arrange(true); Corners(false); if (Changed != null) Changed();
        }
        static bool Sizable(IntPtr h) { return (N.GetLong(h, -16).ToInt64() & 0x40000) != 0; }
        static RECT Seat(Win w) { RECT r = N.Rect(w.H); return w.Zone.HasValue && !N.IsZoomed(w.H) && Math.Abs(r.W - w.Seat.W) < 12 && Math.Abs(r.H - w.Seat.H) < 12 ? w.Seat : new RECT(); }
        void Free(Session s, POINT p, RECT r)
        {
            if (s.Size) { Neighbours(s); return; } if (!s.Moved) { if (s.Keys ? Math.Abs(p.X - s.Grab.X) + Math.Abs(p.Y - s.Grab.Y) < 10 : Math.Abs(r.L - s.Raw.L) + Math.Abs(r.T - s.Raw.T) < 10) return; s.Moved = true; Lift(s.W); if (Config.Now.DragTrail && !Config.Now.Shell.DragLine && !Easy.On && Config.Now.AnimationMs > 0) Mover.Trail(s.W.H); if (s.Keys && s.W.Seat.W > 0) { s.Grab = p; s.Raw = r; Loosen(s); } }
            if (!Config.Now.Snap || !Sizable(s.W.H)) return; if (s.Snap == null) s.Snap = new SnapDrag(); Mon m = At(p); s.Snap.Move(p, m, Area(m), FullscreenOn, f => SnapMath.Cell(Area(m), f, GapOf(m)));
        }
        // A window in a place is resized: whoever shares that edge gives way or fills up, live.
        void Neighbours(Session s)
        {
            Win w = s.W; if (w.Seat.W == 0) return;
            if (s.Row == null) { s.Row = new List<Win>(); s.Cells = new List<RECT>(); foreach (Win o in Wins) if (o != w && o.Mon == w.Mon && !o.Parked && !o.Min && o.Zone.HasValue && Seat(o).W > 0 && !N.IsHungAppWindow(o.H)) { Pads(o); s.Row.Add(o); s.Cells.Add(N.Frame(o.H)); } }
            if (s.Row.Count == 0) return; List<RECT> to = SnapMath.Follow(s.Frame, N.Frame(w.H), s.Cells, GapOf(MonOf(w)) + 4, (int)(220 * MonOf(w).Scale), (int)(140 * MonOf(w).Scale));
            for (int i = 0; i < to.Count; i++) { Win o = s.Row[i]; RECT c = to[i], t = new RECT(c.L - o.PadL, c.T - o.PadT, c.R + o.PadR, c.B + o.PadB); if (o.Seat.Same(t)) continue; o.Seat = t; Mover.Live(o.H, t); }
        }
        // After resizing, the places are what you made of them.
        void Resettle(Session s)
        {
            Win w = s.W; if (w.Seat.W == 0) return; Mon m = MonOf(w); RECT a = Area(m); Action<Win, RECT, RECT> set = (o, seat, f) => { o.Seat = seat; o.Zone = new Rect(Ui.Clamp((f.L - a.L) / (double)Math.Max(1, a.W), 0, 1), Ui.Clamp((f.T - a.T) / (double)Math.Max(1, a.H), 0, 1), Math.Max(0.02, Math.Min(1, f.W / (double)Math.Max(1, a.W))), Math.Max(0.02, Math.Min(1, f.H / (double)Math.Max(1, a.H)))); };
            set(w, N.Rect(w.H), N.Frame(w.H)); if (s.Row != null) for (int i = 0; i < s.Row.Count; i++) { Win o = s.Row[i]; RECT q = o.Seat, f = new RECT(q.L + o.PadL, q.T + o.PadT, q.R - o.PadR, q.B - o.PadB); if (N.IsWindow(o.H) && !f.Same(s.Cells[i])) set(o, q, f); }
        }
        // A free window dropped close to an edge of the screen or of another window closes up to it.
        void Stick(Win w)
        {
            if (!Config.Now.Snap || w.Zone.HasValue || N.IsZoomed(w.H) || w.Min || w.Parked) return; RECT f = N.Frame(w.H), r = N.Rect(w.H); Mon m = At(new POINT { X = (f.L + f.R) / 2, Y = (f.T + f.B) / 2 }); if (FullscreenOn(m)) return;
            var l = new List<RECT>(); foreach (Win o in Wins) if (o != w && !o.Parked && !o.Min && o.Mon == m.Handle && !N.IsZoomed(o.H)) l.Add(N.Frame(o.H)); int dx, dy; SnapMath.Stick(f, l, Area(m), (int)(14 * m.Scale), out dx, out dy); if (dx != 0 || dy != 0) Mover.To(w.H, new RECT(r.L + dx, r.T + dy, r.R + dx, r.B + dy), true);
        }
        void Drop(Session s, POINT p, bool cancel)
        {
            Win w = s.W; Mover.NoTrail(); if (s.Snap != null) s.Snap.End(); if (s.Size) { if (!cancel) Resettle(s); else if (s.Row != null) for (int i = 0; i < s.Row.Count; i++) { Win o = s.Row[i]; RECT c = s.Cells[i]; o.Seat = new RECT(c.L - o.PadL, c.T - o.PadT, c.R + o.PadR, c.B + o.PadB); Mover.To(o.H, o.Seat, true); } return; } if (cancel || !s.Moved) return; Rect? z = s.Snap == null ? null : s.Snap.Zone; if (z.HasValue) { if (w.Seat.W == 0 && !s.Zoomed) w.FloatAt = s.Raw; Snap(w, s.Snap.M, z.Value, true); return; }
            RECT r = N.Rect(w.H); if (w.Seat.W > 0 && !s.Keys && w.FloatAt.W > 100 && !N.IsZoomed(w.H)) { double f = Ui.Clamp((p.X - r.L) / (double)Math.Max(1, r.W), 0, 1); int x = p.X - (int)(f * w.FloatAt.W); Mover.To(w.H, new RECT(x, r.T, x + w.FloatAt.W, r.T + w.FloatAt.H), true); w.Zone = null; } else { w.Zone = null; Stick(w); } w.Zone = null; w.Seat = new RECT();   // back to the size it had before
        }
        public void Snap(Win w, Mon m, Rect z, bool animate)
        {
            if (animate) KeySound.Ui("place");
            if (w == null || w.Parked || !N.IsWindow(w.H) || N.IsHungAppWindow(w.H)) return; bool zoomed = N.IsZoomed(w.H); if (z == SnapMath.Whole) { w.Zone = null; w.Seat = new RECT(); if (w.Mon != m.Handle) { RECT a = Area(m), r = N.Rect(w.H); Mover.Cancel(w.H); N.SetWindowPos(w.H, IntPtr.Zero, a.L + 40, a.T + 40, Math.Min(r.W, a.W), Math.Min(r.H, a.H), N.NOZORDER | N.NOACTIVATE | N.ASYNC); } w.Mon = m.Handle; w.Space = Current(m); N.ShowWindowAsync(w.H, 3); Soon(); return; }
            if (!Sizable(w.H)) return; if (Seat(w).W == 0 && !zoomed && drag == null && w.Zone == null) w.FloatAt = N.Rect(w.H); if (zoomed) { N.ShowWindowAsync(w.H, 9); Wait(110, delegate { if (w.Seat.W == 0) w.FloatAt = N.Rect(w.H); Sit(w, m, z, animate); }); } else Sit(w, m, z, animate);
        }
        void Wait(int ms, Action a) { var t = new DispatcherTimer(DispatcherPriority.Normal, ui) { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += delegate { t.Stop(); if (!Paused) a(); }; t.Start(); }
        void Sit(Win w, Mon m, Rect z, bool animate)
        {
            Pads(w); RECT a = Area(m), c = SnapMath.Cell(a, z, GapOf(m)), t = new RECT(c.L - w.PadL, c.T - w.PadT, c.R + w.PadR, c.B + w.PadB); w.Zone = z; w.Seat = t; w.Mon = m.Handle; w.Space = Current(m); Mover.To(w.H, t, animate); Corners(false);
            Wait(520, delegate { if (!w.Zone.HasValue || w.Zone != z || w.Mon != m.Handle || drag != null || Mover.Busy(w.H) || N.IsZoomed(w.H) || !N.IsWindow(w.H)) return; RECT r = N.Rect(w.H); if (r.W <= t.W + 8 && r.H <= t.H + 8) return; int x = Math.Max(a.L - w.PadL, Math.Min(r.L, a.R + w.PadR - r.W)), y = Math.Max(a.T - w.PadT, Math.Min(r.T, a.B + w.PadB - r.H)); w.Seat = new RECT(x, y, x + r.W, y + r.H); Mover.To(w.H, w.Seat, true); });   // an app that refuses to get this small stays whole on the screen
        }
        void Arrow(Win w, int d, bool other)
        {
            if (w == null || w.Parked) return; Mon m = MonOf(w); if (w.Min) { if (d == 1) N.ShowWindowAsync(w.H, 9); return; } if (FullscreenOn(m)) return;
            if (other)
            {
                Mon n = Mons.Where(x => x != m && (d == 0 ? x.Full.L < m.Full.L : d == 2 ? x.Full.L > m.Full.L : d == 1 ? x.Full.T < m.Full.T : x.Full.T > m.Full.T)).OrderBy(x => Math.Abs(x.Full.L - m.Full.L) + Math.Abs(x.Full.T - m.Full.T)).FirstOrDefault(); if (n == null) return; if (N.IsZoomed(w.H)) { Snap(w, n, SnapMath.Whole, true); return; } if (Seat(w).W > 0) { Sit(w, n, w.Zone.Value, true); return; }
                RECT a = Area(m), b = Area(n), r = N.Rect(w.H); int W = Math.Min(r.W, b.W), H = Math.Min(r.H, b.H), x0 = b.L + (int)((b.W - W) * Ui.Clamp((r.L - a.L) / (double)Math.Max(1, a.W - r.W), 0, 1)), y0 = b.T + (int)((b.H - H) * Ui.Clamp((r.T - a.T) / (double)Math.Max(1, a.H - r.H), 0, 1)); w.Mon = n.Handle; w.Space = Current(n); Mover.To(w.H, new RECT(x0, y0, x0 + W, y0 + H), true); return;
            }
            if (Seat(w).W == 0) w.Zone = null; Rect to; string go = SnapMath.Next(w.Zone, N.IsZoomed(w.H), d, out to); if (go == "zone") Snap(w, m, to, true); else if (go == "max") Snap(w, m, SnapMath.Whole, true); else if (go == "min") { if (!Fold.Minimise(w)) N.ShowWindowAsync(w.H, 6); }
            else if (go == "free") { if (N.IsZoomed(w.H)) { N.ShowWindowAsync(w.H, 9); Soon(); } else if (w.FloatAt.W > 100) { w.Zone = null; w.Seat = new RECT(); Mover.To(w.H, w.FloatAt, true); } }
        }

        void Loosen(Session s)   // a maximised window comes loose once you really move it, keeping the mouse at the same spot of its title
        {
            s.Loose = true; POINT p = s.Grab; Win w = s.W; RECT a = Area(MonOf(w)), t = !Config.Now.Tiling && w.FloatAt.W > 100 ? w.FloatAt : Config.Now.Tiling && w.Target.W > 0 ? w.Target : new RECT(0, 0, a.W * 6 / 10, a.H * 7 / 10);
            int x = p.X - (int)((double)(p.X - s.Raw.L) / Math.Max(1, s.Raw.W) * t.W), y = p.Y - Math.Min(p.Y - s.Raw.T, t.H / 2);
            s.Raw = new RECT(x, y, x + t.W, y + t.H); w.Zone = null; w.Seat = new RECT(); N.ShowWindowAsync(w.H, 9); Mover.Carry(w.H, s.Raw, p, true);
        }
        void Divide(Session s, POINT p)
        {
            Tree t = s.D.Tree; bool any = false; if (s.D.Kind == "monocle") return;
            if (s.Keys) { if (s.GX != null) any |= t.Drag(s.GX, s.EX + p.X - s.Grab.X); if (s.GY != null) any |= t.Drag(s.GY, s.EY + p.Y - s.Grab.Y); }
            else
            {
                RECT f = N.Frame(s.W.H); int g = t.Gap; if (s.GX == null && s.GY == null) { s.D.Adopt(); t = s.D.Tree; }
                if (s.GX == null && (Math.Abs(f.L - s.Frame.L) > 2 || Math.Abs(f.R - s.Frame.R) > 2)) { bool l = Math.Abs(f.L - s.Frame.L) > Math.Abs(f.R - s.Frame.R); s.GX = t.GripAt(s.W.H, l ? Side.Left : Side.Right); s.EX = l ? 0 : 1; }
                if (s.GY == null && (Math.Abs(f.T - s.Frame.T) > 2 || Math.Abs(f.B - s.Frame.B) > 2)) { bool u = Math.Abs(f.T - s.Frame.T) > Math.Abs(f.B - s.Frame.B); s.GY = t.GripAt(s.W.H, u ? Side.Top : Side.Bottom); s.EY = u ? 0 : 1; }
                if (s.GX != null) any |= t.Drag(s.GX, s.EX == 0 ? f.L - g : f.R); if (s.GY != null) any |= t.Drag(s.GY, s.EY == 0 ? f.T - g : f.B);
            }
            if (any) Arrange(How.Live, s.Keys ? IntPtr.Zero : s.W.H);
        }
        Plan Think(POINT p, Win w, Plan was)
        {
            Mon m = At(p); bool home = w.Mon == m.Handle && w.Space == Current(m); if ((was == null || was.M != m) && FullscreenOn(m)) return null;
            Desk to = DeskOf(m), from = drag.D; RECT a = Area(m); int g = GapOf(m); if (to.Shown == null) to.Shown = to.Tree; if (!home && to.Tree.Root == null) Sync(m, to, Tiled(m)); to.Cells(a, g);
            if (to.Kind == "monocle" || !to.Shown.Leaves().Exists(n => n.H != w.H)) return new Plan { M = m, S = Side.Fill, Cell = a };
            Node over = to.Shown.At(p.X, p.Y); if (over.H == w.H) return new Plan { M = m, Over = w.H, S = Side.Stay, Cell = over.Cell };
            Side s = Tree.Zone(over.Cell, p.X, p.Y, was != null && was.Over == over.H ? was.S : Side.Stay); if (was != null && was.M == m && was.Over == over.H && was.S == s) return was;
            Desk to2 = Shadow(to), from2 = home ? to2 : Shadow(from); Desk.Drop(from2, to2, w.H, over.H, s, w.MinW, w.MinH); RECT c; return to2.Cells(a, g).TryGetValue(w.H, out c) ? new Plan { M = m, Over = over.H, S = s, Cell = c } : null;
        }
        static Desk Shadow(Desk d) { var c = d.Copy(); c.Tree = (d.Shown ?? d.Tree).Copy(); c.Shown = c.Tree; return c; }
        void Finish(bool cancel)
        {
            Session s = drag; drag = null; follow.Stop(); Mover.NoPreview(); Mover.NoTrail(); if (s == null) return; if (s.Moved) Lower(s.W);
            try
            {
                Win w = s.W; Mover.Cancel(w.H); POINT p; N.GetCursorPos(out p); RECT r = N.Rect(w.H); w.Rest = new RECT(); if (s.Keys && s.Size && !s.Tiled) Soon();
                if (!s.Keys && !cancel && r.Same(s.Raw)) cancel = true;   // Escape puts the window back where it was
                if (!N.IsWindow(w.H)) { Mover.NoTrail(); if (s.Snap != null) s.Snap.End(); Soon(); return; }
                if (!Config.Now.Tiling) Drop(s, p, cancel);
                if (!s.Tiled || !Config.Now.Tiling || !w.Tileable || w.Floating)
                {
                    if (cancel && s.Keys) Mover.To(w.H, s.Raw, true); else if (!cancel && w.Zone == null) { IntPtr mh = N.MonitorFromWindow(w.H, 2); Mon m = Mons.Find(x => x.Handle == mh) ?? Mons[0]; w.Mon = m.Handle; w.Space = Current(m); }
                    Soon(); return;
                }
                if (cancel) { if (s.Size) { s.D.Tree = s.Undo.Tree; s.D.Shown = s.D.Tree; } }
                else if (s.Move)
                {
                    bool moved = s.Keys ? Math.Abs(p.X - s.Grab.X) + Math.Abs(p.Y - s.Grab.Y) >= 14 : true; Plan q = s.Plan ?? (moved ? ThinkLate(s, p) : null);
                    if (N.IsZoomed(w.H) && !(s.Keys && !moved)) N.ShowWindowAsync(w.H, 9);   // Windows maximised it at the screen edge; the preview promised something else
                    if (q != null) Land(s, q);
                }
                Scan(); Soon();
            }
            catch (Exception e) { Log.Write("drop: " + e); Soon(); }
        }
        Plan ThinkLate(Session s, POINT p) { drag = s; try { return Think(p, s.W, null); } finally { drag = null; } }
        void Land(Session s, Plan q)
        {
            Win w = s.W; Desk to = DeskOf(q.M); Win over = Find(q.Over); if (q.S != Side.Fill && q.S != Side.Stay && (over == null || to.Shown.Find(q.Over) == null)) return;
            Desk.Drop(s.D, to, w.H, q.Over, q.S, w.MinW, w.MinH); if (s.D == to) return;
            if (q.S == Side.Swap) Trade(w, over); else { w.Mon = q.M.Handle; w.Space = Current(q.M); }
        }

        // ---- full screen games and videos
        // Looks at the window on top of this screen, so a game still counts while you click something on another monitor.
        public bool FullscreenOn(Mon m)   // asked many times a second: the answer holds until a window comes, goes or moves, and never longer than half a second
        {
            int now = Environment.TickCount; KeyValuePair<int, bool> k; lock (full) if (full.TryGetValue(m.Handle, out k) && unchecked(now - k.Key) < 500) return k.Value; bool yes = Full(m); lock (full) full[m.Handle] = new KeyValuePair<int, bool>(now, yes); return yes;
        }
        readonly Dictionary<IntPtr, KeyValuePair<int, bool>> full = new Dictionary<IntPtr, KeyValuePair<int, bool>>(); void Stale() { lock (full) if (full.Count > 0) full.Clear(); }
        bool Full(Mon m)
        {
            int guard = 0;
            for (IntPtr h = N.FindWindowEx(IntPtr.Zero, IntPtr.Zero, null, null); h != IntPtr.Zero && guard++ < 2000; h = N.GetWindow(h, 2))   // from the topmost window down
            {
                if (!N.IsWindowVisible(h) || N.IsIconic(h) || N.MonitorFromWindow(h, 2) != m.Handle) continue;
                long ex = N.GetLong(h, -20).ToInt64(); if ((ex & 0x20) != 0 || (ex & 0x80) != 0 && (ex & 0x40000) == 0 || (ex & 0x08000000) != 0) continue;   // overlays and tool windows
                RECT r = N.Rect(h); if (r.W < 200 || r.H < 150 || !Meets(r, m.Full) || N.Pid(h) == me || N.Cloaked(h)) continue;
                string c = N.Class(h); if (c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd" || c == "XamlExplorerHostIslandWindow" || c == "Windows.UI.Core.CoreWindow" || c == "ForegroundStaging") continue;
                return c != "Progman" && c != "WorkerW" && Covers(h, m);
            }
            return false;
        }
        static bool Meets(RECT a, RECT b) { return a.L < b.R && a.R > b.L && a.T < b.B && a.B > b.T; }
        static bool Covers(IntPtr h, Mon m)
        {
            if ((N.GetLong(h, -16).ToInt64() & 0x00C00000) == 0x00C00000) return false;
            RECT r = N.Rect(h); return r.L <= m.Full.L && r.T <= m.Full.T && r.R >= m.Full.R && r.B >= m.Full.B;
        }
        public bool Playing() { IntPtr h = N.GetForegroundWindow(); IntPtr mh = N.MonitorFromWindow(h, 2); Mon m = Mons.Find(x => x.Handle == mh); string c = N.Class(h); return m != null && c != "Progman" && c != "WorkerW" && N.Pid(h) != me && Covers(h, m); }

        public void ScreensChanged()
        {
            if (drag != null) Finish(true); Stale(); SnapDrag.Forget();
            var old = Mons; Mons = N.Monitors();
            foreach (Win w in Wins)
            {
                Mon o = old.Find(m => m.Handle == w.Mon); Mon n = o == null ? null : Mons.Find(m => m.Name == o.Name);
                if (n == null) { n = Mons[0]; Unpark(w); w.Space = Current(n); }
                w.Mon = n.Handle; w.Rest = new RECT();
            }
            Soon();
        }

        // ---- safety: anything moved off screen can always be brought back, also by the guard process
        void SaveState()
        {
            if (App.Preview) return; try { File.WriteAllLines(StateFile, Wins.Where(w => w.Parked).Select(w => w.H.ToInt64() + " " + w.ParkedFrom.L + " " + w.ParkedFrom.T)); } catch { }
        }
        public static void Rescue()
        {
            try
            {
                if (File.Exists(StateFile))
                {
                    foreach (string s in File.ReadAllLines(StateFile))
                    {
                        string[] p = s.Split(' '); if (p.Length != 3) continue; var h = new IntPtr(long.Parse(p[0]));
                        if (N.IsWindow(h) && N.Rect(h).T > Far / 2) N.SetWindowPos(h, IntPtr.Zero, int.Parse(p[1]), int.Parse(p[2]), 0, 0, N.NOSIZE | N.NOZORDER | N.NOACTIVATE | N.ASYNC);
                    }
                    File.Delete(StateFile);
                }
            }
            catch { }
            N.EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                Veil.Off(h); DragGlass.Clear(h); if (IsApp(h)) { N.Attr(h, 33, 0); N.Attr(h, 34, -1); }   // corners and outline back to normal
                if (IsApp(h) && !N.IsIconic(h) && N.Rect(h).T > Far / 2) { RECT r = N.Rect(h); N.SetWindowPos(h, IntPtr.Zero, r.L, Math.Max(40, r.T - Far), 0, 0, N.NOSIZE | N.NOZORDER | N.NOACTIVATE | N.ASYNC); }
                return true;
            }, IntPtr.Zero);
        }
        public void Stop()
        {
            if (drag != null) Finish(true); DragGlass.Finish(600); Paused = true; WindowsSnap.Back(); soon.Stop(); check.Stop(); foreach (IntPtr h in hooks) Api.UnhookWinEvent(h); hooks.Clear(); if (locHook != IntPtr.Zero) { Api.UnhookWinEvent(locHook); locHook = IntPtr.Zero; }
            Lines(true); Corners(true); foreach (Win w in Wins) { Mover.Cancel(w.H); Unpark(w); } SaveState(); Rescue();
        }
    }

    // Keyboard and mouse shortcuts. While a full screen game is in front only the keyboard is listened to, never the mouse.
    // The hooks live on their own thread and only decide; the work is posted to the UI thread.
    public class Keys
    {
        readonly Tiler tiler; readonly Dispatcher ui; Dispatcher own; IntPtr kh, mh; readonly N.HookProc kp, mp; readonly KeyBrain brain;
        IntPtr drag; int up; bool cancelled, warm, below, hear; volatile bool on; public Action AtEdge; public volatile int Low = int.MaxValue;   // told at once when the mouse reaches the bottom, where the dock waits
        public Keys(Tiler t, Dispatcher d, Action<string, int> a)
        {
            tiler = t; ui = d; kp = Key; mp = Mouse;
            brain = new KeyBrain { Held = Down, Do = delegate(string s, int n) { if (!on && !GameDoes(Config.Now.KeySet.InGames, s)) return; if (s == "start" && !StartMenu.IsOpen) Typed.Begin(); Post(delegate { a(s, n); }); }, Mask = delegate { N.Tap(0xE8); }, Spaces = () => on ? Rooms.Count : 9, Desk = delegate { string c = N.Class(N.GetForegroundWindow()); return c == "Progman" || c == "WorkerW"; } };
            var ready = new ManualResetEvent(false);
            var th = new Thread(delegate() { own = Dispatcher.CurrentDispatcher; ready.Set(); Dispatcher.Run(); }) { IsBackground = true, Name = "keys", Priority = ThreadPriority.Highest };
            th.SetApartmentState(ApartmentState.STA); th.Start(); ready.WaitOne();
        }
        // In a full screen game Halo's shortcuts work too. Only what could close, move or resize the game does nothing there, and never reaches Windows either.
        static readonly string[] Unsafe = { "close", "max", "float", "grow", "shrink", "swap", "focus", "send", "tiling", "layout" }, Always = { "volup", "voldown", "volmute", "snip", "tasks" };
        internal static bool GameDoes(string mode, string s) { return Array.IndexOf(Always, s) >= 0 || mode == "halo" && Array.IndexOf(Unsafe, s) < 0; }
        // The volume keys are always Halo's, or Windows would draw its own bar over your game.
        internal static bool Hears(bool on, string mode, uint vk) { return Listens(on, mode) || vk >= 0xAD && vk <= 0xAF && Parts.On("volume"); }
        internal static bool Listens(bool on, string mode) { return on || mode != "windows"; }
        public void Enable(bool want)
        {
            bool ears = want || (KeySound.InGames || Config.Now.KeySet.InGames != "windows" || Parts.On("volume")) && !App.Leaving; if (want == on && ears == hear) { Alive(); return; } on = want; hear = ears; KeySound.Game = !want;   // ears: what still listens while a game is in front
            own.BeginInvoke(new Action(delegate
            {
                try
                {
                    if (want && !warm) { warm = true; DesktopClicks.Warm(); IntPtr p = Marshal.AllocHGlobal(32); for (int i = 0; i < 32; i++) Marshal.WriteByte(p, i, 0); Marshal.WriteInt32(p, 0xFF); Key(0, new IntPtr(0x100), p); Key(0, new IntPtr(0x101), p); Marshal.FreeHGlobal(p); }   // compile the path now, not at the first key press
                    if (kh == IntPtr.Zero || !want && !ears || !Listens(want, Config.Now.KeySet.InGames)) { brain.Reset(); Switcher.Reset(); TermKeys.Forget(); }   // the same keyboard hook stays when a game comes or goes, so a key or Alt+Tab that is under way is not lost
                    if (kh != IntPtr.Zero && ears) { IntPtr was = kh, now = N.SetWindowsHookEx(13, kp, IntPtr.Zero, 0); if (now != IntPtr.Zero) { kh = now; N.UnhookWindowsHookEx(was); } }   // back in front of whatever the game listens with
                    if (want)
                    {
                        if (kh == IntPtr.Zero) kh = N.SetWindowsHookEx(13, kp, IntPtr.Zero, 0); if (mh == IntPtr.Zero) mh = N.SetWindowsHookEx(14, mp, IntPtr.Zero, 0);
                        if (kh == IntPtr.Zero || mh == IntPtr.Zero) Log.Write("keyboard shortcuts could not start");
                    }
                    else { if (ears) { if (kh == IntPtr.Zero) kh = N.SetWindowsHookEx(13, kp, IntPtr.Zero, 0); } else if (kh != IntPtr.Zero) { N.UnhookWindowsHookEx(kh); kh = IntPtr.Zero; } if (mh != IntPtr.Zero) N.UnhookWindowsHookEx(mh); mh = IntPtr.Zero; DesktopClicks.Reset(); Drop(true); }
                }
                catch (Exception e) { Log.Write("keys: " + e.Message); }
            }));
        }
        // Windows quietly drops a hook when the PC was too busy once, and then its own menu and Start would come up again. The pointer moved and this heard nothing of it, twice in a row: listen anew.
        volatile int felt; int told, looked, deaf; POINT spot;
        void Alive()
        {
            if (!on) return; int t = Environment.TickCount; if (unchecked((uint)(t - looked)) < 2000) return; looked = t; POINT p; N.GetCursorPos(out p); bool moved = Math.Abs(p.X - spot.X) + Math.Abs(p.Y - spot.Y) > 4; spot = p; int n = felt; bool still = n == told; told = n; if (!moved || !still) { deaf = 0; return; } if (++deaf < 2) return; deaf = 0;
            own.BeginInvoke(new Action(delegate { if (!on) return; IntPtr a = N.SetWindowsHookEx(14, mp, IntPtr.Zero, 0), b = N.SetWindowsHookEx(13, kp, IntPtr.Zero, 0); if (a != IntPtr.Zero) { if (mh != IntPtr.Zero) N.UnhookWindowsHookEx(mh); mh = a; } if (b != IntPtr.Zero) { if (kh != IntPtr.Zero) N.UnhookWindowsHookEx(kh); kh = b; } }));
        }
        static bool Down(int k) { return (N.GetAsyncKeyState(k) & 0x8000) != 0; }
        void Post(Action a) { ui.BeginInvoke(DispatcherPriority.Normal, a); }
        void Drop(bool cancel) { if (drag == IntPtr.Zero) return; drag = IntPtr.Zero; if (!cancelled) Post(delegate { tiler.EndDrag(cancel); }); cancelled = false; }
        IntPtr Key(int code, IntPtr w, IntPtr l)
        {
            try
            {
                if (code == 0 && Marshal.ReadIntPtr(l, 16) != unchecked((IntPtr)(long)N.Mine.ToUInt64()))   // vk, scan, flags, time, extra
                {
                    uint vk = (uint)Marshal.ReadInt32(l), time = (uint)Marshal.ReadInt32(l, 12); int msg = w.ToInt32(); bool down = msg == 0x100 || msg == 0x104; KeySound.Key(vk, down); if (on) PointerRing.Key(vk, down, time); if (Curtain.Down || App.Leaving && !on || !Hears(on, Config.Now.KeySet.InGames, vk)) return N.CallNextHookEx(IntPtr.Zero, code, w, l);
                    if (vk == 0x1B && down && drag != IntPtr.Zero && !cancelled) { cancelled = true; Post(delegate { tiler.EndDrag(true); }); brain.Eat(vk, time); return new IntPtr(1); }
                    if (Switcher.Hook(vk, (uint)Marshal.ReadInt32(l, 4), down, time)) return new IntPtr(1);
                    if (TermKeys.Take(vk, down, Down)) return new IntPtr(1); if (brain.Key(vk, down, time)) return new IntPtr(1); if (Typed.Eat(vk, down)) return new IntPtr(1);
                }
            }
            catch { }
            return N.CallNextHookEx(IntPtr.Zero, code, w, l);
        }
        IntPtr Mouse(int code, IntPtr w, IntPtr l)
        {
            int m = w.ToInt32(); if (code == 0) felt++; if (m == 0x200 && code == 0) { bool low = Marshal.ReadInt32(l, 4) >= Low; if (low != below) { below = low; if (low && AtEdge != null) Post(AtEdge); } }
            if (code == 0 && m != 0x200) try
                {
                    bool letBy; if ((m == 0x201 || m == 0x202) && DeskBox.Mine(m, out letBy)) return letBy ? N.CallNextHookEx(IntPtr.Zero, code, w, l) : new IntPtr(1);
                    KeySound.Click(m); if (m != 0x202 && m != 0x205 && m != 0x208 && m != 0x20C) PointerRing.Press();
                    if (m != 0x202 && m != 0x205 && m != 0x208 && m != 0x20C) brain.Mouse();
                    if (m == 0x201 || m == 0x204 || m == 0x207) Switcher.Press(Marshal.ReadInt32(l), Marshal.ReadInt32(l, 4));
                    if (m == 0x202) { bool mine = DeskBox.Eaten; DeskBox.Release(); if (mine) return new IntPtr(1); if (DesktopClicks.OnIcons) { DesktopClicks.OnIcons = false; DeskIcons.Dropped(); } } else if (m == 0x201 && drag == IntPtr.Zero && !brain.WinHeld) { var q = new POINT { X = Marshal.ReadInt32(l), Y = Marshal.ReadInt32(l, 4) }; int ground = Parts.On("box") ? DesktopClicks.Ground(q) : 0; if (ground == 3) { DeskBox.Unsure(q); return new IntPtr(1); } if (ground > 0) { DeskBox.Press(q, ground == 2); if (ground == 2) return new IntPtr(1); } }
                    if ((m == 0x205 || m == 0x204 && drag == IntPtr.Zero) && DesktopClicks.Take(m, new POINT { X = Marshal.ReadInt32(l), Y = Marshal.ReadInt32(l, 4) })) return new IntPtr(1);
                    if (m == 0x201 || m == 0x204)
                    {
                        if (drag != IntPtr.Zero && m == up - 1) Drop(true);   // its release got lost (screen locked)
                        if (drag == IntPtr.Zero && brain.WinHeld)
                        {
                            var p = new POINT { X = Marshal.ReadInt32(l), Y = Marshal.ReadInt32(l, 4) }; IntPtr h = N.GetAncestor(N.WindowFromPoint(p), 2);
                            if (Array.IndexOf(tiler.Handles, h) >= 0) { drag = h; up = m + 1; cancelled = false; bool size = m == 0x204; Post(delegate { tiler.BeginDrag(h, p, size); }); return new IntPtr(1); }
                        }
                    }
                    else if (drag != IntPtr.Zero && m == up) { Drop(false); return new IntPtr(1); }
                }
                catch { }
            return N.CallNextHookEx(IntPtr.Zero, code, w, l);
        }
    }
}

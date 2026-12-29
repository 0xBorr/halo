using System; using System.Collections.Generic; using System.Linq; using System.Runtime.InteropServices; using System.Windows.Media;
namespace Halo
{
    // The thin line in your own colour around apps. Ordinary windows get it from Windows itself, which costs nothing.
    // Full screen games and maximised windows have no edge of their own: four narrow strips along the edge of the screen stand in.
    static class GameLine
    {
        class Ring { public readonly IntPtr[] S = new IntPtr[8]; public RECT At; public int Wide, Round; public uint Col; public bool On; }   // four strips, then four corners
        static readonly Dictionary<IntPtr, Ring> rings = new Dictionary<IntPtr, Ring>();
        internal static uint Colour(Color c) { return (uint)(c.R | c.G << 8 | c.B << 16); }
        // The colour for an ordinary window; -1 = as Windows draws it.
        internal static int Tone(string mode, bool active, Color c) { if (active && mode != "off") return (int)Colour(c); if (mode != "all") return -1; return (int)Colour(Color.FromRgb((byte)(c.R * 0.55), (byte)(c.G * 0.55), (byte)(c.B * 0.55))); }
        internal static RECT[] Strips(RECT r, int w, int k) { if (k <= w) return new[] { new RECT(r.L, r.T, r.R, r.T + w), new RECT(r.L, r.B - w, r.R, r.B), new RECT(r.L, r.T + w, r.L + w, r.B - w), new RECT(r.R - w, r.T + w, r.R, r.B - w), r, r, r, r }; return new[] { new RECT(r.L + k, r.T, r.R - k, r.T + w), new RECT(r.L + k, r.B - w, r.R - k, r.B), new RECT(r.L, r.T + k, r.L + w, r.B - k), new RECT(r.R - w, r.T + k, r.R, r.B - k), new RECT(r.L, r.T, r.L + k, r.T + k), new RECT(r.R - k, r.T, r.R, r.T + k), new RECT(r.L, r.B - k, r.L + k, r.B), new RECT(r.R - k, r.B - k, r.R, r.B) }; }
        // One rounded corner, k by k: the line follows the curve, what lies outside it is black, like the corner of a rounded screen. Colours already multiplied by their strength.
        internal static int[] Curve(int k, int w, uint col, int which)
        {
            var px = new int[k * k]; for (int y = 0; y < k; y++) for (int x = 0; x < k; x++)
                {
                    double a = (which & 1) == 0 ? k - x - 0.5 : x + 0.5, b = which < 2 ? k - y - 0.5 : y + 0.5, d = Math.Sqrt(a * a + b * b), outer = Math.Max(0, Math.Min(1, d - k + 0.5)), all = Math.Max(0, Math.Min(1, d - k + w + 0.5)), line = all - outer;
                    px[y * k + x] = (int)Math.Round(all * 255) << 24 | (int)Math.Round((col & 255) * line) << 16 | (int)Math.Round((col >> 8 & 255) * line) << 8 | (int)Math.Round((col >> 16 & 255) * line);
                }
            return px;
        }
        [StructLayout(LayoutKind.Sequential)] struct PT { public int X, Y; } [StructLayout(LayoutKind.Sequential)] struct BLEND { public byte Op, Flags, Alpha, Format; }
        [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dc, ref PT at, ref PT size, IntPtr src, ref PT from, uint key, ref BLEND b, uint f); [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr d); [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr d); [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr d, IntPtr o);
        static void Bend(IntPtr h, RECT r, int k, int w, uint col, int which)
        {
            var pin = GCHandle.Alloc(Curve(k, w, col, which), GCHandleType.Pinned); IntPtr dc = CreateCompatibleDC(IntPtr.Zero), bm = IntPtr.Zero, old = IntPtr.Zero;
            try
            {
                using (var b = new System.Drawing.Bitmap(k, k, k * 4, System.Drawing.Imaging.PixelFormat.Format32bppPArgb, pin.AddrOfPinnedObject())) bm = b.GetHbitmap(System.Drawing.Color.FromArgb(0)); old = SelectObject(dc, bm);
                var at = new PT { X = r.L, Y = r.T }; var size = new PT { X = k, Y = k }; var from = new PT(); var bl = new BLEND { Alpha = 255, Format = 1 }; if (!UpdateLayeredWindow(h, IntPtr.Zero, ref at, ref size, dc, ref from, 0, ref bl, 2)) Log.Write("line: a corner could not be drawn " + Marshal.GetLastWin32Error());
            }
            finally { if (old != IntPtr.Zero) SelectObject(dc, old); if (bm != IntPtr.Zero) N.DeleteObject(bm); DeleteDC(dc); pin.Free(); }
        }
        // Games keep straight corners, also when they are only maximised.
        internal static bool IsGame(string path) { path = (path ?? "").ToLowerInvariant(); return new[] { "\\steamapps\\common\\", "\\epic games\\", "\\riot games\\", "\\xboxgames\\", "\\gog games\\", "\\gog galaxy\\games\\", "\\ea games\\", "\\rockstar games\\", "\\ubisoft game launcher\\games\\", "\\world of warcraft\\", "\\overwatch\\", "\\roblox\\", "\\call of duty\\", "\\diablo" }.Any(path.Contains) && !path.Contains("\\launcher\\") && !path.Contains("wallpaper_engine"); }
        // Called from the same slow look that also finds full screen games.
        public static void Watch(Mon m, bool full)
        {
            KeySet k = Config.Now.KeySet; RECT r = new RECT(); bool game = false; if (k.GameEdge && k.Lines != "off" && !App.Leaving)
            {
                if (full) { r = m.Full; game = true; } else { IntPtr h = App.Tiler.Active; Win w = h == IntPtr.Zero ? null : App.Tiler.Find(h); if (w != null && !Tiler.Bare.Contains(h) && N.IsZoomed(h) && !N.IsIconic(h) && !w.Parked && N.GetForegroundWindow() == h && N.MonitorFromWindow(h, 2) == m.Handle) { game = IsGame(w.Path); r = N.Frame(h); r = new RECT(Math.Max(r.L, m.Full.L), Math.Max(r.T, m.Full.T), Math.Min(r.R, m.Full.R), Math.Min(r.B, m.Full.B)); } }
            }
            Set(m.Handle, r, Math.Max(1, (int)Math.Round(Math.Max(1, Math.Min(4, k.LinePx)) * m.Scale)), Colour(Ui.Accent), game ? 0 : (int)Math.Round((Config.Now.Theme.Corners == 0 ? 0 : Config.Now.Theme.Corners == 1 ? 4 : 10) * m.Scale));
        }
        internal static void Set(IntPtr key, RECT r, int wide, uint col, int round)
        {
            Ring g; bool want = r.W > 50 && r.H > 50; if (!rings.TryGetValue(key, out g)) { if (!want) return; rings[key] = g = new Ring(); }
            if (!want) { if (g.On) { g.On = false; foreach (IntPtr s in g.S) N.SetWindowPos(s, IntPtr.Zero, 0, 0, 0, 0, N.NOSIZE | N.NOMOVE | N.NOZORDER | N.NOACTIVATE | 0x80); } return; }
            if (g.S[0] == IntPtr.Zero) for (int i = 0; i < 8; i++) { g.S[i] = DropPreview.Make(true); if (g.S[i] == IntPtr.Zero) { g.S[0] = IntPtr.Zero; return; } N.Attr(g.S[i], 33, 1); N.Attr(g.S[i], 2, 1); if (i > 3) { long x = N.GetLong(g.S[i], -20).ToInt64(); N.SetLong(g.S[i], -20, new IntPtr(x & ~0x80000L)); N.SetLong(g.S[i], -20, new IntPtr(x | 0x80000L)); } }   // the corners bring their own picture
            if (g.On && g.At.Same(r) && g.Wide == wide && g.Col == col && g.Round == round) return; RECT[] l = Strips(r, wide, round); for (int i = 0; i < 8; i++) { if (i > 3) { if (round <= wide) { N.SetWindowPos(g.S[i], IntPtr.Zero, 0, 0, 0, 0, N.NOSIZE | N.NOMOVE | N.NOZORDER | N.NOACTIVATE | 0x80); continue; } Bend(g.S[i], l[i], round, wide, col, i - 4); } else if (g.Col != col || !g.On) { DropPreview.Paint(g.S[i], 255, 1); N.Attr(g.S[i], 34, unchecked((int)0xFFFFFFFE)); DropPreview.Layer(g.S[i], 255); } N.SetWindowPos(g.S[i], new IntPtr(-1), l[i].L, l[i].T, l[i].W, l[i].H, N.NOACTIVATE | 0x40); }
            g.On = true; g.At = r; g.Wide = wide; g.Col = col; g.Round = round;
        }
        public static void Clear() { foreach (IntPtr k in rings.Keys.ToList()) Set(k, new RECT(), 1, 0, 0); }
        internal static IntPtr[] Panes(IntPtr key) { Ring g; return rings.TryGetValue(key, out g) ? g.S : null; }
    }

    // Windows' own Start and search. Some programs keep keys to themselves (those that run as administrator), and then Windows opens its old screen: Halo's own takes its place at once.
    static class StartGuard
    {
        static int last; internal static bool Old(string cls, string path) { if (cls != "Windows.UI.Core.CoreWindow") return false; string f = System.IO.Path.GetFileName(path ?? "").ToLowerInvariant(); return f == "startmenuexperiencehost.exe" || f == "searchhost.exe" || f == "searchapp.exe"; }
        public static void Seen(IntPtr h)
        {
            if (App.Preview || App.Leaving || Taskbar.Wanted || !Parts.On("search") || Config.Now.KeySet.InGames == "windows" && App.Tiler.Mons.Any(m => App.Tiler.FullscreenOn(m)) || N.Class(h) != "Windows.UI.Core.CoreWindow") return; string p, id; N.Process(N.Pid(h), out p, out id); if (!Old("Windows.UI.Core.CoreWindow", p)) return;
            int t = Environment.TickCount; if (last != 0 && unchecked(t - last) < 900) return; last = t == 0 ? 1 : t; N.Tap(0x1B); if (StartMenu.IsOpen) return;
            System.Windows.Application.Current.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, new Action(delegate { if (!StartMenu.IsOpen && !(Config.Now.KeySet.InGames == "none" && App.Tiler.Mons.Any(m => App.Tiler.FullscreenOn(m)))) StartMenu.Toggle(App.Tiler.Mons[0]); }));
        }
    }

    // Settings: the rows for all of this.
    static class KeyPage
    {
        public static SetLine Games(SetPage p) { return p.Switch("\uE7FC", "Border around games", "Also around maximised windows. It can cost a little speed in a game", () => Config.Now.KeySet.GameEdge, v => { Config.Now.KeySet.GameEdge = v; p.View.Save(); if (App.Preview) return; if (!v) GameLine.Clear(); App.Tiler.Lines(false); }); }
        public static void Borders(SetPage p)
        {
            KeySet k = Config.Now.KeySet; Action save = p.View.Save; p.Section("Borders"); p.Card(
                new SetLine("\uE922", "Border around apps", "Thin, in your accent colour", new SetPick(new[] { "Every app", "Active app", "Off" }, Math.Max(0, Array.IndexOf(KeySet.Where, k.Lines)), n => { k.Lines = KeySet.Where[n]; save(); if (App.Preview) return; App.Tiler.Lines(false); if (n == 2) GameLine.Clear(); })),
                Games(p), Round.Row(p),
                p.Slide("\uE740", "Thickness in games", null, 1, 4, 1, k.LinePx, v => (int)v + " px", v => { k.LinePx = (int)v; save(); }, null));
        }
        public static void Add(SetPage p)
        {
            KeySet k = Config.Now.KeySet; Action save = p.View.Save; p.Section("Windows key"); p.Card(new SetLine("\uE765", "Halo keys in games", "The Windows key, Alt + Tab and Halo\u2019s shortcuts. Nothing: only Alt + Tab, volume and pictures. Windows: as without Halo, except the volume bar", new SetPick(new[] { "Halo", "Nothing", "Windows" }, Math.Max(0, Array.IndexOf(KeySet.Games, k.InGames)), n => { k.InGames = KeySet.Games[n]; save(); })), p.Switch("\uE995", "Volume bar in games", "Over the game, on its own screen. Off: the keys work, but nothing is drawn. A game in exclusive full screen lets nothing over it; choose borderless there", () => k.VolumeGames, v => { k.VolumeGames = v; save(); }),
                p.Switch("\uEA8F", "Notifications in games", "Also over full screen games and films. Quiet still keeps them away", () => k.GameToasts, v => { k.GameToasts = v; save(); }),
                p.Switch("\uE77F", "Clipboard history", "Win + V. In memory only, and passwords from password managers are left out", () => k.Clips, v => { k.Clips = v; Config.Now.Parts.Set("clips", v); save(); Clips.Apply(); }),
                p.Switch("\uE7C4", "Previews of closed apps", "Rest on an app in the dock that is not open yet", () => k.PeekUnopened, v => { k.PeekUnopened = v; save(); }));
        }
    }
}

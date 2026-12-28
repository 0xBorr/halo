using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Runtime.InteropServices; using System.Threading; using System.Threading.Tasks; using System.Windows; using System.Windows.Threading;
namespace Halo
{
    // The icons on the desktop belong to Explorer. This asks Explorer about them the documented ways: where they are and which are chosen (accessibility), and their files, order and size (the shell's own view).
    // Nothing is written into Explorer, and nothing here ever runs on the thread of the mouse hook or the UI: that only reads the last known places.
    static class DeskIcons
    {
        #region what Windows offers
        [ComImport, Guid("618736e0-3c3d-11cf-810c-00aa00389b71"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
        interface IAcc
        {
            [PreserveSig] int Parent([MarshalAs(UnmanagedType.IDispatch)] out object o);
            [PreserveSig] int Count(out int n);
            [PreserveSig] int Child([MarshalAs(UnmanagedType.Struct)] object c, [MarshalAs(UnmanagedType.IDispatch)] out object o);
            [PreserveSig] int Name([MarshalAs(UnmanagedType.Struct)] object c, [MarshalAs(UnmanagedType.BStr)] out string s);
            [PreserveSig] int Value([MarshalAs(UnmanagedType.Struct)] object c, [MarshalAs(UnmanagedType.BStr)] out string s);
            [PreserveSig] int Description([MarshalAs(UnmanagedType.Struct)] object c, [MarshalAs(UnmanagedType.BStr)] out string s);
            [PreserveSig] int Role([MarshalAs(UnmanagedType.Struct)] object c, [MarshalAs(UnmanagedType.Struct)] out object o);
            [PreserveSig] int State([MarshalAs(UnmanagedType.Struct)] object c, [MarshalAs(UnmanagedType.Struct)] out object o);
            [PreserveSig] int Help([MarshalAs(UnmanagedType.Struct)] object c, [MarshalAs(UnmanagedType.BStr)] out string s);
            [PreserveSig] int HelpTopic([MarshalAs(UnmanagedType.BStr)] out string f, [MarshalAs(UnmanagedType.Struct)] object c, out int topic);
            [PreserveSig] int Shortcut([MarshalAs(UnmanagedType.Struct)] object c, [MarshalAs(UnmanagedType.BStr)] out string s);
            [PreserveSig] int Focus([MarshalAs(UnmanagedType.Struct)] out object o);
            [PreserveSig] int Selection([MarshalAs(UnmanagedType.Struct)] out object o);
            [PreserveSig] int DefaultAction([MarshalAs(UnmanagedType.Struct)] object c, [MarshalAs(UnmanagedType.BStr)] out string s);
            [PreserveSig] int Select(int flags, [MarshalAs(UnmanagedType.Struct)] object c);
            [PreserveSig] int Location(out int l, out int t, out int w, out int h, [MarshalAs(UnmanagedType.Struct)] object c);
            [PreserveSig] int Navigate(int dir, [MarshalAs(UnmanagedType.Struct)] object c, [MarshalAs(UnmanagedType.Struct)] out object o);
            [PreserveSig] int HitTest(int x, int y, [MarshalAs(UnmanagedType.Struct)] out object o);
        }
        [ComImport, Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
        interface IShellWindows
        {
            void a(); void b(); void c(); void d(); void e(); void f(); void g(); void h();
            [PreserveSig] int Find([In, MarshalAs(UnmanagedType.Struct)] ref object at, [In, MarshalAs(UnmanagedType.Struct)] ref object root, int kind, out int hwnd, int options, [MarshalAs(UnmanagedType.IDispatch)] out object o);
        }
        [ComImport, Guid("6d5140c1-7436-11ce-8034-00aa006009fa"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IServices { [PreserveSig] int Query(ref Guid service, ref Guid want, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [ComImport, Guid("000214E2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellBrowser { void a(); void b(); void c(); void d(); void e(); void f(); void g(); void h(); void i(); void j(); void k(); void l(); [PreserveSig] int View([MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [ComImport, Guid("000214E3-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellView { void a(); void b(); void c(); void d(); [PreserveSig] int UIActivate(uint state); [PreserveSig] int Refresh(); void f(); void g(); void h(); void i(); void j(); [PreserveSig] int SelectItem(IntPtr id, uint flags); }
        [StructLayout(LayoutKind.Sequential)] struct SORT { public Guid Set; public int Id, Way; }
        [ComImport, Guid("1af3a467-214f-4298-908e-06b03e0b39f9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFolderView2
        {
            void GetCurrentViewMode(); void SetCurrentViewMode(); void GetFolder(); void Item();
            [PreserveSig] int ItemCount(uint flags, out int n);
            void Items(); void GetSelectionMarkedItem(); void GetFocusedItem(); void GetItemPosition(); void GetSpacing(); void GetDefaultSpacing(); void GetAutoArrange();
            [PreserveSig] int SelectItem(int i, uint flags);
            void SelectAndPositionItems();
            void SetGroupBy(); void GetGroupBy(); void SetViewProperty(); void GetViewProperty(); void SetTileViewProperties(); void SetExtendedTileViewProperties(); void SetText(); void SetCurrentFolderFlags(); void GetCurrentFolderFlags(); void GetSortColumnCount();
            [PreserveSig] int SetSortColumns([MarshalAs(UnmanagedType.LPArray)] SORT[] s, int n);
            void GetSortColumns();
            [PreserveSig] int GetItem(int i, ref Guid want, [MarshalAs(UnmanagedType.IUnknown)] out object o);
            void GetVisibleItem(); void GetSelectedItem();
            [PreserveSig] int GetSelection([MarshalAs(UnmanagedType.Bool)] bool folder, [MarshalAs(UnmanagedType.IUnknown)] out object o);
            void GetSelectionState(); void InvokeVerbOnSelection();
            [PreserveSig] int SetViewModeAndIconSize(int mode, int size);
        }
        [ComImport, Guid("b63ea76d-1f85-456f-a19c-48159efa858b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IItems { void a(); void b(); void c(); void d(); [PreserveSig] int Count(out uint n); [PreserveSig] int At(uint i, out Sh.IShellItem o); }
        [DllImport("oleacc.dll")] static extern int AccessibleObjectFromWindow(IntPtr h, uint what, ref Guid id, [MarshalAs(UnmanagedType.IUnknown)] out object o);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr h);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHEmptyRecycleBin(IntPtr h, string root, uint f);
        #endregion

        // ---- where the icons are, looked up aside and only when something about them changed
        class Map { public IntPtr List; public IAcc Acc; public RECT[] At; }
        static volatile Map map; static volatile bool stale = true; static bool begun, reading; static DispatcherTimer soon; static readonly List<IntPtr> hooks = new List<IntPtr>(); static readonly N.WinEventProc heard = Heard; static IntPtr hooked; const int Most = 500;
        static IAcc Ask(IntPtr list) { var id = typeof(IAcc).GUID; object o; return AccessibleObjectFromWindow(list, 0xFFFFFFFC, ref id, out o) == 0 ? o as IAcc : null; }
        public static void Begin()   // UI thread
        {
            if (App.Preview || begun) return; begun = true; soon = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(350) }; soon.Tick += delegate { soon.Stop(); Read(); }; Read();
        }
        static void Heard(IntPtr k, uint ev, IntPtr h, int obj, int child, uint th, uint time) { if (h != hooked || App.Leaving) return; stale = true; if (soon != null && !soon.IsEnabled) soon.Start(); }
        static void Read()
        {
            if (reading || App.Leaving) return; IntPtr list = DesktopClicks.List; if (list == IntPtr.Zero) { map = null; return; }
            if (list != hooked)   // also after Explorer has started again
            {
                foreach (IntPtr x in hooks) UnhookWinEvent(x); hooks.Clear(); hooked = list; uint pid, tid = N.GetWindowThreadProcessId(list, out pid); foreach (uint[] r in new[] { new uint[] { 0x8000, 0x8004 }, new uint[] { 0x800B, 0x800C } }) { IntPtr x = N.SetWinEventHook(r[0], r[1], IntPtr.Zero, heard, pid, tid, 0); if (x != IntPtr.Zero) hooks.Add(x); }
            }
            reading = true; stale = false; bool was = moved; var ui = Dispatcher.CurrentDispatcher; Task.Run(delegate
            {
                Map m = null; try { m = Look(list); } catch (Exception e) { Log.Write("desktop icons: " + e.Message); }
                map = m; if (was) moved = false; ui.BeginInvoke(new Action(delegate { reading = false; if (stale) soon.Start(); }));
            });
        }
        static Map Look(IntPtr list)
        {
            if (!N.IsWindowVisible(list)) return null; IAcc a = Ask(list); int n; if (a == null || a.Count(out n) != 0 || n < 0 || n > Most) return null; var at = new RECT[n]; for (int i = 0; i < n; i++) { int l, t, w, h; if (a.Location(out l, out t, out w, out h, i + 1) == 0) at[i] = new RECT(l, t, l + w, t + h); } return new Map { List = list, Acc = a, At = at };
        }
        internal static int Over(RECT[] at, POINT p) { for (int i = 0; i < at.Length; i++) if (p.X >= at[i].L - 2 && p.X < at[i].R + 2 && p.Y >= at[i].T - 2 && p.Y < at[i].B + 2) return i; return -1; }
        // Is there an icon here? Null: not known at this moment, so it has to be asked. Never waits.
        public static bool? At(POINT p) { return At(p, false); }
        // fine: a map that is being read again right now is good enough (icons rarely move)
        public static bool? At(POINT p, bool fine) { Map m = map; if (moved || m == null || m.List != DesktopClicks.List || !fine && stale) return null; return Over(m.At, p) >= 0; }
        // What a press here lands on, from the last known places: 0 surely an icon, 2 surely nothing, 3 unsure (they are being read again, or it is the edge of an icon). Never waits.
        internal static int Sort(POINT p) { Map m = map; bool? at = At(p); return at == null ? 3 : at == false ? 2 : Core(m.At[Math.Max(0, Over(m.At, p))], p) ? 0 : 3; }
        internal static bool Core(RECT r, POINT p) { return Math.Abs(p.X - (r.L + r.R) / 2) < r.W * 0.26 && p.Y > r.T + r.H * 0.06 && p.Y < r.B - r.H * 0.12; }   // the picture and the middle of its name
        // Asks the desktop itself. Not on the UI thread or in the mouse hook. Null: no answer.
        internal static bool? Real(POINT p) { try { IAcc a = Ask(DesktopClicks.List); object o; if (a == null || a.HitTest(p.X, p.Y, out o) != 0) return null; return o != null && !(o is int && (int)o == 0); } catch (Exception e) { Log.Write("desktop icons, asking: " + e.Message); return null; } }
        // The button was let go over the icons: one may have been dragged. Until its new place is known, every press there is for Windows itself.
        static volatile bool moved; static DispatcherTimer again;
        public static void Dropped() { moved = true; if (soon == null) { moved = false; return; } soon.Dispatcher.BeginInvoke(new Action(delegate { if (App.Leaving) return; if (again == null) { again = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(130) }; int n = 0; again.Tick += delegate { if (n++ == 0) again.Interval = TimeSpan.FromMilliseconds(900); else { n = 0; again.Stop(); again.Interval = TimeSpan.FromMilliseconds(130); } stale = true; Read(); }; } again.Stop(); again.Start(); })); }
        public static void Stale() { stale = true; if (soon != null) soon.Dispatcher.BeginInvoke(new Action(delegate { if (!App.Leaving) { soon.Stop(); soon.Start(); } })); }

        // ---- choosing them with Halo's own box
        static readonly object gate = new object(); static readonly AutoResetEvent ask = new AutoResetEvent(false); static RECT box; static POINT press; static bool busy, clean, news, add;
        // An icon counts once the box really covers a part of it, not only its empty edge.
        internal static HashSet<int> Hit(RECT[] at, RECT box) { var o = new HashSet<int>(); if (box.W < 1 || box.H < 1) return o; for (int i = 0; i < at.Length; i++) { RECT r = at[i]; int dx = r.W / 12, dy = r.H / 16; if (box.L < r.R - dx && box.R > r.L + dx && box.T < r.B - dy && box.B > r.T + dy) o.Add(i); } return o; }
        // A press on the empty desktop: the desktop comes to the front and lets go of everything that was chosen, as Windows would do. With Ctrl or Shift the box adds to it.
        public static void Bare(POINT p)
        {
            Map m = map; if (m == null) return; IntPtr top = N.GetAncestor(m.List, 2); if (N.GetForegroundWindow() != top) N.Focus(top); bool more = ((N.GetAsyncKeyState(0x11) | N.GetAsyncKeyState(0x10)) & 0x8000) != 0; lock (gate) { clean = true; add = more; box = new RECT(); press = p; news = true; } Kick();
        }
        public static void Choose(RECT r) { if (map == null) return; lock (gate) { if (box.Same(r)) return; box = r; news = true; } Kick(); }
        static void Kick() { ask.Set(); lock (gate) { if (busy) return; busy = true; } Work(Pick); }
        // One thread that stays for a while, so that the next box starts at once. It asks the desktop's own view, looks whether that worked, and else goes the accessible way.
        static void Pick()
        {
            try
            {
                IntPtr list = DesktopClicks.List; IAcc a = Ask(list); IFolderView2 v = null; try { v = (IFolderView2)View(); } catch (Exception e) { Log.Write("choosing icons, view: " + e.Message); } Map m = map; var have = new HashSet<int>(); var kept = new HashSet<int>(); bool sure = false; var clock = System.Diagnostics.Stopwatch.StartNew(); double most = 0;
                Func<int, bool> on = i => { object st; return a != null && a.State(i + 1, out st) == 0 && st is int && ((int)st & 2) != 0; };
                Action<int, bool> set = (i, to) =>
                {
                    int r = -1; if (v != null) { if (!sure) { string name; if (a != null && a.Name(i + 1, out name) == 0 && !Same(v, i, name)) { Log.Write("choosing icons: the view counts differently"); v = null; } } if (v != null) r = v.SelectItem(i, to ? 1u : 0u); }
                    if (r == 0 && (sure || a == null)) return; bool good = r == 0 && on(i) == to; if (!good && a != null) { int q = a.Select(to ? 8 : 16, i + 1); good = on(i) == to; if (!good) Log.Write("choosing icons: refused, " + r.ToString("X") + " " + q.ToString("X")); else v = null; } if (good && !sure) { sure = true; Log.Write("choosing icons: works by the " + (v != null ? "view" : "accessible way")); }
                };
                while (true)
                {
                    RECT r; bool all, some, plus; POINT at; lock (gate) { r = box; some = news; all = clean; plus = add; at = press; news = clean = false; }
                    if (all)
                    {   // where the icons are at this moment, not where they were
                        if (DesktopClicks.List != list) { lock (gate) { clean = news = true; busy = false; } Kick(); return; }
                        try { Map now = Look(list); if (now != null) map = m = now; } catch (Exception e) { Log.Write("choosing icons, places: " + e.Message); } int n = m == null ? 0 : m.At.Length; have.Clear(); kept.Clear();
                        if (plus) { for (int i = 0; i < n; i++) if (on(i)) { have.Add(i); kept.Add(i); } } else if (v == null || ((IShellView)v).SelectItem(IntPtr.Zero, 4) != 0) for (int i = 0; i < n; i++) if (on(i)) set(i, false);
                        try { if (v != null) ((IShellView)v).UIActivate(2); } catch (Exception) { }   // the keys go to the icons: Delete, Enter, F2
                        int under = m == null ? -1 : Over(m.At, at); if (under >= 0) { set(under, true); kept.Add(under); have.Add(under); }   // it was not empty after all
                    }
                    if (some && m != null)
                    {
                        clock.Restart(); var w = Hit(m.At, r); w.UnionWith(kept); int k = 0; foreach (int i in have.Where(x => !w.Contains(x)).ToList()) { set(i, false); k++; } foreach (int i in w.Where(x => !have.Contains(x)).ToList()) { set(i, true); k++; } have = w; if (k > 0 && clock.Elapsed.TotalMilliseconds > most) { most = clock.Elapsed.TotalMilliseconds; if (most > 25) Log.Write("choosing icons: " + k + " took " + most.ToString("0") + " ms"); } continue;
                    }
                    if (ask.WaitOne(20000)) continue; lock (gate) if (!news && !clean) { busy = false; return; }
                }
            }
            catch (Exception e) { Log.Write("choosing icons: " + e.Message); lock (gate) { news = clean = busy = false; } }
        }

        // ---- the shell's own view of the desktop
        static void Work(Action a) { if (App.Preview) return; var t = new Thread(delegate() { try { a(); } catch (Exception e) { Log.Write("desktop: " + e.GetType().Name + " " + e.Message); } }) { IsBackground = true, Name = "desktop" }; t.SetApartmentState(ApartmentState.STA); t.Start(); }
        // TEST ONLY, on the real desktop: chooses the first icon and lets go of it again, by both ways. Writes no names.
        internal static void Try(string file)
        {
            var o = new List<string>(); var t = new Thread(delegate() { try
                {
                    IntPtr list = DesktopClicks.List; IAcc a = Ask(list); o.Add("icons shown: " + DesktopClicks.IconsShown + ", list " + (list != IntPtr.Zero) + ", accessible " + (a != null)); IFolderView2 v = null; try { v = (IFolderView2)View(); } catch (Exception e) { o.Add("view: " + e.GetType().Name + " " + e.Message); }
                    o.Add("view " + (v != null)); if (a == null) return; string name; int q = a.Name(1, out name); o.Add("name code " + q + ", same in the view: " + (v != null && Same(v, 0, name))); Func<string> st = () => { object s; int r = a.State(1, out s); return r + ":" + (s is int ? ((int)s & 2) != 0 ? "chosen" : "not chosen" : "?"); }; string was = st(); o.Add("before " + was);
                    if (v != null) { int r = v.SelectItem(0, 1); o.Add("view, choose: " + r.ToString("X") + " " + st()); r = v.SelectItem(0, 0); o.Add("view, let go: " + r.ToString("X") + " " + st()); }
                    int k = a.Select(8, 1); o.Add("accessible, choose: " + k.ToString("X") + " " + st()); k = a.Select(16, 1); o.Add("accessible, let go: " + k.ToString("X") + " " + st());
                }
                catch (Exception e) { o.Add(e.GetType().Name + " " + e.Message); } }) { IsBackground = true }; t.SetApartmentState(ApartmentState.STA); t.Start(); if (!t.Join(8000)) o.Add("no answer in 8 seconds"); System.IO.File.WriteAllLines(file, o.ToArray());
        }
        static object View()
        {
            object at = 0, root = null, o, b, v; int h; var w = (IShellWindows)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39"))); if (w.Find(ref at, ref root, 8, out h, 1, out o) != 0 || o == null) throw new InvalidOperationException("no desktop view");
            Guid top = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837"), id = typeof(IShellBrowser).GUID; if (((IServices)o).Query(ref top, ref id, out b) != 0 || b == null || ((IShellBrowser)b).View(out v) != 0 || v == null) throw new InvalidOperationException("no desktop view"); return v;
        }
        public static void Size(int px) { Work(delegate { ((IFolderView2)View()).SetViewModeAndIconSize(1, px); Stale(); }); }
        static readonly Guid basic = new Guid("B725F130-47EF-101A-A5F1-02608C9EEBAC");
        public static void Sort(int column, bool newest) { Work(delegate { ((IFolderView2)View()).SetSortColumns(new[] { new SORT { Set = basic, Id = column, Way = newest ? -1 : 1 } }, 1); Stale(); }); }   // 10 name, 4 kind, 12 size, 14 date
        public static void Refresh() { Work(delegate { ((IShellView)View()).Refresh(); Stale(); }); }

        // ---- a right-click on an icon
        class Chosen { public List<string> Paths = new List<string>(); public bool Bin, Odd; public int Index; }
        // Shows Halo's menu for the icon under the pointer. none: there was no icon after all. windows: something Halo has no menu for.
        public static void Menu(POINT p, Action none, Action windows)
        {
            Dispatcher ui = Application.Current.Dispatcher; Work(delegate
            {
                Chosen c = null; bool empty = false; try { c = Read(p, out empty); } catch (Exception e) { Log.Write("desktop icon: " + e.Message); }
                ui.BeginInvoke(DispatcherPriority.Send, new Action(delegate { if (empty) { none(); return; } List<MenuEntry> l = c == null ? null : Entries(c, p); if (l == null) { windows(); return; } if (Flyout.Open != null) Flyout.Open.Shut(); HaloMenu.Show(p.X, p.Y, l); }));
            });
        }
        static Chosen Read(POINT p, out bool empty)
        {
            empty = false; Map m = map; IntPtr list = DesktopClicks.List; IAcc a = m != null && m.List == list ? m.Acc : Ask(list); object hit; if (a == null || a.HitTest(p.X, p.Y, out hit) != 0) return null; if (!(hit is int) || (int)hit == 0) { empty = hit == null || hit is int; return null; }
            int child = (int)hit; string name; a.Name(child, out name); var v = (IFolderView2)View(); int i = Same(v, child - 1, name) ? child - 1 : -1, n; if (i < 0 && v.ItemCount(2, out n) == 0) for (int k = 0; k < n && k < Most && i < 0; k++) if (Same(v, k, name)) i = k; if (i < 0) return null;
            object st; bool on = a.State(child, out st) == 0 && st is int && ((int)st & 2) != 0; if (!on) v.SelectItem(i, 1 | 4 | 0x10); object sel; if (v.GetSelection(false, out sel) != 0 || sel == null) return null;
            var c = new Chosen { Index = i }; var all = (IItems)sel; uint count; if (all.Count(out count) != 0 || count == 0 || count > 400) return null;
            for (uint k = 0; k < count; k++) { Sh.IShellItem x; if (all.At(k, out x) != 0) return null; string f = Sh.PathOf(x); if (f != null) c.Paths.Add(f); else { string odd = Sh.PathOf(x, 0x80028000) ?? ""; if (odd.IndexOf("645FF040-5081-101B-9F08-00AA002F954E", StringComparison.OrdinalIgnoreCase) >= 0) c.Bin = true; else c.Odd = true; } }
            return c;
        }
        static bool Same(IFolderView2 v, int i, string name) { Guid id = typeof(Sh.IShellItem).GUID; object o; return v.GetItem(i, ref id, out o) == 0 && o != null && string.Equals(Sh.PathOf((Sh.IShellItem)o, 0), name, StringComparison.CurrentCultureIgnoreCase); }

        static readonly string[] programs = { ".exe", ".lnk", ".bat", ".cmd", ".msi", ".url", ".appref-ms" };
        static FileItem File(string p) { return new FileItem { Dir = Fp.Parent(p), Name = Fp.Name(p), Attr = Directory.Exists(p) ? 0x10u : 0x80u }; }
        static void Say(string s) { Toast.Offer(new List<Note> { new Note { App = "Halo", Title = "Desktop", Text = s, At = DateTime.Now, Fresh = true } }); }
        static List<MenuEntry> Entries(Chosen c, POINT p)
        {
            if (c.Odd || c.Bin && c.Paths.Count > 0) return null; if (c.Bin) return new List<MenuEntry> { new MenuEntry("\uE74D", "Open", null, () => Apps.Open("shell:RecycleBinFolder", null)), new MenuEntry("\uE75C", "Empty recycle bin\u2026", null, () => Work(delegate { SHEmptyRecycleBin(IntPtr.Zero, null, 0); })) { Danger = true } };
            return Files_(c.Paths, c.Index, p);
        }
        internal static List<MenuEntry> Files_(List<string> l, int index, POINT p)
        {
            if (l.Count == 0) return null; bool one = l.Count == 1; string f = l[0], dir = Fp.Parent(f), ext = Fp.Ext(f).ToLowerInvariant(); bool folder = one && Directory.Exists(f), together = l.All(x => Fp.Same(Fp.Parent(x), dir)); var names = l.Select(Fp.Name).ToList();
            var m = new List<MenuEntry> { new MenuEntry(folder ? "\uE838" : "\uE8E5", one ? "Open" : "Open " + l.Count + " items", null, delegate { foreach (string x in l.Take(12)) if (Directory.Exists(x)) Files.Open(x); else FileRun.Open(File(x), false, d => Files.Open(d), Say); }) };
            if (one && !folder && !programs.Contains(ext)) m.Add(new MenuEntry("\uE7AC", "Open with\u2026", null, () => FileRun.OpenWith(f, Say))); if (one && (ext == ".exe" || ext == ".lnk" || ext == ".bat" || ext == ".cmd")) m.Add(new MenuEntry("\uE7EF", "Run as administrator", null, () => FileRun.Open(File(f), true, d => { }, Say)));
            if (one && ext == ".lnk") m.Add(new MenuEntry("\uE8DA", "Open file location", null, () => Work(delegate { string t = Sh.Target(f); if (t != null) FileRun.Reveal(t, true, Say); })));
            if (folder) m.Add(new MenuEntry("\uE756", "Terminal here", null, () => FileRun.Terminal(f, Say)));
            m.Add(MenuEntry.Rule); m.Add(new MenuEntry("\uE8C6", "Cut", "Ctrl+X", () => Clip(l, true))); m.Add(new MenuEntry("\uE8C8", "Copy", "Ctrl+C", () => Clip(l, false))); m.Add(MenuEntry.Rule);
            if (one) m.Add(new MenuEntry("\uE8AC", "Rename", "F2", () => Rename(index))); m.Add(new MenuEntry("\uE74D", "Move to recycle bin", "Del", delegate { FileOps.Run(new FileJob { Op = FileOp.Recycle, From = l, Near = new RECT(p.X, p.Y, p.X + 1, p.Y + 1), Done = r => { if (r.Error != null) Say(r.Error); } }); }) { Danger = true }); m.Add(MenuEntry.Rule);
            m.Add(new MenuEntry("\uE712", "More options", null, delegate { ShellHost.Menu(dir, names, p.X, p.Y, false, r => { if (r == ShellHost.OpenFolder && one) Files.Open(f); }); }) { Off = !together }); m.Add(new MenuEntry("\uE946", "Properties", null, delegate { ShellHost.Properties(dir, names, r => { }); }) { Off = !together }); return m;
        }
        static void Clip(List<string> l, bool cut) { try { var d = new DataObject(); d.SetData(DataFormats.FileDrop, l.ToArray()); d.SetData("Preferred DropEffect", new MemoryStream(BitConverter.GetBytes(cut ? 2 : 5))); d.SetText(string.Join("\r\n", l)); Clipboard.SetDataObject(d, true); } catch (Exception e) { Log.Write("copy files: " + e.Message); Say("Another program is using the clipboard. Try again."); } }
        static void Rename(int i) { IntPtr list = DesktopClicks.List; if (list == IntPtr.Zero) return; N.Focus(N.GetAncestor(list, 2)); Work(delegate { Thread.Sleep(60); ((IFolderView2)View()).SelectItem(i, 3 | 4 | 8 | 0x10); }); }   // the name turns into a field on the desktop itself

        internal static void Check(Action<string, bool> ok)
        {
            var at = new[] { new RECT(0, 0, 90, 100), new RECT(0, 100, 90, 200), new RECT(400, 300, 490, 400) }; Func<int, int, int> over = (x, y) => Over(at, new POINT { X = x, Y = y });
            ok("icons: the one under the pointer, and none beside it", over(10, 10) == 0 && over(45, 150) == 1 && over(450, 399) == 2 && over(200, 50) == -1 && over(399 - 5, 350) == -1);
            ok("icons: the middle is sure, the edge has to be asked", Core(at[0], new POINT { X = 45, Y = 40 }) && Core(at[0], new POINT { X = 45, Y = 80 }) && !Core(at[0], new POINT { X = 6, Y = 40 }) && !Core(at[0], new POINT { X = 45, Y = 98 })); ok("icons: the box takes what it covers, not what it only grazes", Hit(at, new RECT(0, 0, 60, 150)).SetEquals(new[] { 0, 1 }) && Hit(at, new RECT(0, 0, 5, 300)).Count == 0 && Hit(at, new RECT(380, 280, 500, 420)).SetEquals(new[] { 2 }) && Hit(at, new RECT(10, 10, 10, 10)).Count == 0);
            string d = Path.Combine(Path.GetTempPath(), "halo-icons-" + Guid.NewGuid().ToString("N").Substring(0, 6)); Directory.CreateDirectory(d); try
            {
                string a = Path.Combine(d, "a.txt"), b = Path.Combine(d, "b.exe"); System.IO.File.WriteAllText(a, ""); System.IO.File.WriteAllText(b, ""); Func<List<string>, string> say = l => string.Join(",", HaloMenu.Clean(Files_(l, 0, new POINT())).Where(e => !e.Line).Select(e => e.Text));
                ok("icons: menu of a file", say(new List<string> { a }).Contains("Open with") && !say(new List<string> { a }).Contains("administrator")); ok("icons: menu of a program", say(new List<string> { b }).Contains("administrator") && !say(new List<string> { b }).Contains("Open with")); ok("icons: menu of a folder", say(new List<string> { d }).Contains("Terminal here")); ok("icons: menu of several", say(new List<string> { a, b }).StartsWith("Open 2 items") && !say(new List<string> { a, b }).Contains("Rename"));
            }
            finally { Directory.Delete(d, true); }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Halo
{
    // Halo in the place of Windows' own entry points.
    // 1. While Halo runs, folders opened by other programs come here (per-user class keys). They are given back the moment Halo stops.
    //    halo.ps1 ("halo on") writes takeover.json, the record of what was there before, and takeover.state, the switch. Without both nothing happens.
    // 2. "Halo.exe --files <folder>" and "--settings <page>" hand over to the running Halo; if that fails, Windows' own File Explorer opens.
    public static class Takeover
    {
        internal static string Root = "", Dir = Config.Dir, Title = "HaloMessages";   // changed by the tests only
        internal static Action<string, string> Act = Perform; internal static Action<string> ToWindows = StartExplorer;
        static readonly object gate = new object();
        static readonly string[] Pages = { "halo", "setup", "guide", "tiling", "display", "sound", "sounds", "network", "bluetooth", "look", "apps", "notify", "power", "privacy", "time", "access", "tuning", "gaming", "system", "update", "account", "home", "setup", "uninstall" };

        #region folder handling
        [DllImport("shell32.dll")] static extern void SHChangeNotify(int ev, uint flags, IntPtr a, IntPtr b);
        class Entry { public string Key, Name, Set, Old; public bool Had; public RegistryValueKind Kind; }
        static bool Read(out List<Entry> values, out List<string> made, out bool on)
        {
            values = new List<Entry>(); made = new List<string>(); on = false; string f = Path.Combine(Dir, "takeover.json"); if (!File.Exists(f)) return false;
            var js = new JavaScriptSerializer(); var d = js.Deserialize<Dictionary<string, object>>(File.ReadAllText(f));
            foreach (Dictionary<string, object> v in (System.Collections.IEnumerable)d["values"])
            {
                string key = (string)v["key"]; if (!key.StartsWith(@"Software\Classes\", StringComparison.OrdinalIgnoreCase)) continue;
                var e = new Entry { Key = key, Name = (string)v["name"], Set = (string)v["set"], Old = v["old"] as string, Had = (bool)v["had"], Kind = RegistryValueKind.String }; RegistryValueKind k; if (v["kind"] is string && Enum.TryParse((string)v["kind"], out k)) e.Kind = k; values.Add(e);
            }
            foreach (object s in (System.Collections.IEnumerable)d["made"]) made.Add((string)s);
            string t = Path.Combine(Dir, "takeover.state"); on = File.Exists(t) && File.ReadAllText(t).Trim() == "on"; return values.Count > 0;
        }
        static object Now(Entry e) { using (var k = Registry.CurrentUser.OpenSubKey(Root + e.Key)) return k == null ? null : k.GetValue(e.Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames); }
        // Called when Halo is up, and never before: a folder must not come here while nobody is home.
        public static void Apply()
        {
            if (!Parts.On("files")) { Release(); return; }
            lock (gate) try
                {
                    List<Entry> v; List<string> made; bool on; if (!Read(out v, out made, out on) || !on) return; bool changed = false;
                    foreach (Entry e in v) if (!e.Set.Equals(Now(e) as string)) { using (var k = Registry.CurrentUser.CreateSubKey(Root + e.Key)) k.SetValue(e.Name, e.Set); changed = true; }
                    if (changed && Root == "") SHChangeNotify(0x08000000, 0x2000, IntPtr.Zero, IntPtr.Zero);   // "associations changed", without waiting
                }
                catch (Exception e) { Log.Write("folder handling could not be taken: " + e.Message); Release(); }
        }
        // Gives folders back to Windows. Only touches what is still ours. Called when Halo quits and when it stays off after crashes.
        public static void Release()
        {
            if (Root == "") NoteSound.Back();
            lock (gate) try
                {
                    List<Entry> v; List<string> made; bool on; if (!Read(out v, out made, out on)) return; bool changed = false; v.Reverse();   // the default action goes first, the command it needs last
                    foreach (Entry e in v)
                    {
                        if (!e.Set.Equals(Now(e) as string)) continue; changed = true;
                        using (var k = Registry.CurrentUser.OpenSubKey(Root + e.Key, true)) if (e.Had) k.SetValue(e.Name, e.Old ?? "", e.Kind); else k.DeleteValue(e.Name, false);
                    }
                    foreach (string s in made.Where(x => x.StartsWith(@"Software\Classes\", StringComparison.OrdinalIgnoreCase)).OrderByDescending(x => x.Length)) DropEmpty(Root + s);
                    if (changed && Root == "") SHChangeNotify(0x08000000, 0x2000, IntPtr.Zero, IntPtr.Zero);
                }
                catch (Exception e) { Log.Write("folder handling could not be given back: " + e.Message); }
        }
        static void DropEmpty(string key)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(key)) if (k == null || k.SubKeyCount > 0 || k.ValueCount > 0) return;
            Registry.CurrentUser.DeleteSubKey(key, false);
        }
        #endregion

        #region the other end: a second Halo.exe that only passes something on
        const int Magic = 0x48414C4F, Patience = 2000; const uint COPYDATA = 0x4A;
        [StructLayout(LayoutKind.Sequential)] struct COPY { public IntPtr Kind; public int Size; public IntPtr Data; }
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, ref COPY l, uint f, uint ms, out IntPtr r);
        [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(uint pid);

        // First line of App.Main. Returns -1 when the arguments are not for us.
        public static int Client(string[] a)
        {
            if (a.Length == 0) return -1; if (a[0] == "--can-files") return 42;   // lets halo.ps1 see that this Halo.exe understands --files
            if (a[0] == "--note") { string n = string.Join(" ", a.Skip(1)).Trim().Trim('"'); try { n = Path.GetFullPath(n); if (File.Exists(n) && Hand("note", n)) return 0; } catch (Exception) { } HaloKinds.Elsewhere(n); return 1; }
            if (a[0] == "--setup") return Running() && Hand("settings", "setup") ? 0 : -1; bool files = a[0] == "--files"; if (!files && a[0] != "--settings") return -1;
            string raw = string.Join(" ", a.Skip(1)).Trim().Trim('"');   // "%1" for a drive arrives as C:" because of the backslash before the quote
            try
            {
                string arg = files ? Folder(raw) : Page(raw); if (files && raw != "" && arg == null) { Outside(raw); return 1; }
                if (Hand(files ? "files" : "settings", arg ?? "")) return 0;
                if (files) Fallback(arg); else Process.Start("ms-settings:"); return 1;
            }
            catch (Exception e) { Log.Write("hand over: " + e.Message); if (files) try { Fallback(raw); } catch { } return 1; }
        }
        // A full path to an existing folder, or null. Anything unusual (devices, streams, shell names) is refused, and so left to Windows.
        internal static string Folder(string s)
        {
            if (string.IsNullOrWhiteSpace(s) || s.Length > 4000) return null; if (Regex.IsMatch(s, "^[A-Za-z]:$")) s += "\\";
            if (!Regex.IsMatch(s, @"^([A-Za-z]:[\\/]|\\\\[^\\/?.][^\\/]*[\\/][^\\/]+)") || s.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || s.IndexOf(':', 2) >= 0) return null;
            try { s = Path.GetFullPath(s); return Directory.Exists(s) ? s : null; } catch { return null; }
        }
        internal static string Page(string s) { s = (s ?? "").Trim().ToLowerInvariant(); string page, row; if (s.StartsWith("ms-settings:") && SetRoute.To(s, null, out page, out row)) s = page; return Pages.Contains(s) ? s : ""; }
        static void Outside(string raw)   // not a folder we can open
        {
            if (File.Exists(raw)) { string up = Folder(Path.GetDirectoryName(Path.GetFullPath(raw))); if (up != null && !Hand("files", up)) Fallback(up); return; }   // a file: show where it is, never start it
            ToWindows(raw);
        }
        static bool Running() { Mutex m; if (!Mutex.TryOpenExisting("Local\\HaloApp", out m)) return false; m.Dispose(); return true; }
        static bool Elevated() { using (var i = WindowsIdentity.GetCurrent()) return new WindowsPrincipal(i).IsInRole(WindowsBuiltInRole.Administrator); }
        static bool GaveUp() { try { return File.ReadAllLines(Path.Combine(Dir, "restarts.txt")).Count(x => { DateTime t; return DateTime.TryParse(x, out t) && t > DateTime.Now.AddMinutes(-10); }) >= 3; } catch { return false; } }

        // True once Halo has said yes. Never waits long: about 2 s for a running Halo, 6 s for one that still has to start.
        static bool Hand(string verb, string arg)
        {
            IntPtr h = Find(); var clock = Stopwatch.StartNew(); if (h != IntPtr.Zero) return Send(h, verb, arg, Patience);
            if (!Running()) { if (Title != "HaloMessages" || GaveUp() || Elevated()) return false; Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location) { UseShellExecute = false, WorkingDirectory = Dir }); }
            while (clock.ElapsedMilliseconds < 6000) { Thread.Sleep(80); h = Find(); if (h != IntPtr.Zero) return Send(h, verb, arg, Patience); }
            return false;
        }
        static IntPtr Find()   // Halo's message window, and only in the same program file as this one
        {
            string me = Assembly.GetExecutingAssembly().Location;
            for (IntPtr h = N.FindWindowEx(IntPtr.Zero, IntPtr.Zero, null, Title); h != IntPtr.Zero; h = N.FindWindowEx(IntPtr.Zero, h, null, Title)) { string p, id; N.Process(N.Pid(h), out p, out id); if (p.Equals(me, StringComparison.OrdinalIgnoreCase)) return h; }
            return IntPtr.Zero;
        }
        internal static bool Send(IntPtr h, string verb, string arg, int ms) { return SendRaw(h, Environment.TickCount + "\n" + verb + "\n" + arg, ms, Magic); }
        internal static bool SendRaw(IntPtr h, string text, int ms, int magic)
        {
            AllowSetForegroundWindow(N.Pid(h)); IntPtr p = Marshal.StringToHGlobalUni(text), r;
            try { var c = new COPY { Kind = new IntPtr(magic), Size = text.Length * 2, Data = p }; return SendMessageTimeout(h, COPYDATA, IntPtr.Zero, ref c, 2, (uint)ms, out r) != IntPtr.Zero && r == new IntPtr(1); }
            finally { Marshal.FreeHGlobal(p); }
        }
        #endregion

        #region this end
        // In the hook of the HaloMessages window. What arrives is untrusted: any program of this user can send it. It can only open an existing folder or a known page.
        public static bool Receive(int msg, IntPtr lp)
        {
            if (msg != (int)COPYDATA || lp == IntPtr.Zero) return false;
            try
            {
                var c = (COPY)Marshal.PtrToStructure(lp, typeof(COPY)); if (c.Kind != new IntPtr(Magic) || c.Size < 6 || c.Size > 9000 || c.Size % 2 != 0 || c.Data == IntPtr.Zero || App.Leaving) return false;
                string verb, arg; if (!Parse(Marshal.PtrToStringUni(c.Data, c.Size / 2), Environment.TickCount, out verb, out arg)) return false;
                Dispatcher ui = Dispatcher.CurrentDispatcher; ThreadPool.QueueUserWorkItem(delegate   // a sleeping network folder must not hold up Halo
                {
                    try { string x = arg; if (verb == "note" && !File.Exists(arg)) return; if (verb == "files" && arg != "") { x = Folder(arg); if (x == null) { Log.Write("refused to open a folder that is not there"); return; } } ui.BeginInvoke(new Action(delegate { Act(verb, x); })); }
                    catch (Exception e) { Log.Write("hand over: " + e.Message); }
                });
                return true;
            }
            catch (Exception e) { Log.Write("hand over: " + e.Message); return false; }
        }
        internal static bool Parse(string s, int now, out string verb, out string arg)
        {
            verb = arg = null; string[] p = s.Split('\n'); int t; if (p.Length != 3 || !int.TryParse(p[0], out t)) return false;
            int age = unchecked(now - t); if (age < -50 || age > Patience - 200) return false;   // the sender has given up by now and opened it elsewhere: do not open it twice
            if (p[1] == "settings") { if (p[2] != "" && !Pages.Contains(p[2])) return false; }
            else if (p[1] != "files" && p[1] != "note" || p[2].Length > 4000 || p[2] != "" && !Regex.IsMatch(p[2], @"^([A-Za-z]:\\|\\\\[^\\?.])") || p[2].Any(char.IsControl)) return false;
            verb = p[1]; arg = p[2]; return true;
        }
        public static void Notepad(string f) { try { Process.Start(new ProcessStartInfo("notepad.exe", "\"" + f + "\"") { UseShellExecute = true }); } catch (Exception e) { Log.Write("notepad: " + e.Message); } }
        static void Perform(string verb, string arg) { if (verb == "note") DeskWindow.TextFile(arg, true); else if (verb == "files") OpenFiles(arg == "" ? null : arg); else if (arg == "setup") Setup.Open(); else SettingsHub.Open(arg); }
        // Halo's file manager, or Windows' own if that fails.
        public static void OpenFiles(string path) { try { Files.Open(path); } catch (Exception e) { Log.Write("files: " + e); StartExplorer(path); } }
        #endregion

        #region Windows' File Explorer as the way out
        // explorer.exe with a path opens its own window and does not go through the folder class keys, so this does not come back to Halo.
        // If it ever would, the second arrival within 4 s is recognised and the class keys are removed first.
        internal static bool Looping(string path, long now)
        {
            string f = Path.Combine(Dir, "fallback.txt"), old = ""; try { if (File.Exists(f)) old = File.ReadAllText(f); } catch { }
            try { File.WriteAllText(f, now + "|" + path); } catch { return true; }   // cannot remember: play safe
            int i = old.IndexOf('|'); long t; return i > 0 && long.TryParse(old.Substring(0, i), out t) && now >= t && now - t < TimeSpan.TicksPerSecond * 4 && old.Substring(i + 1).Equals(path, StringComparison.OrdinalIgnoreCase);
        }
        static void Fallback(string path)
        {
            path = path ?? ""; bool loop = Looping(path, DateTime.UtcNow.Ticks); Log.Write("Halo did not answer; folder opened by Windows" + (loop ? " and folder handling given back" : "")); if (loop) Release(); ToWindows(path);
        }
        internal static string ExplorerArgs(string path) { path = (path ?? "").Trim('"'); return path == "" ? "" : path.EndsWith("\\") && path.IndexOf(' ') < 0 && path.IndexOf(',') < 0 ? path : "\"" + path.TrimEnd('\\') + "\""; }
        static void StartExplorer(string path) { Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), ExplorerArgs(path)) { UseShellExecute = false }); }
        #endregion

        #region shortcuts
        // From App.Do. True when it was one of ours.
        public static bool Do(string a)
        {
            switch (a)
            {
                case "files": OpenFiles(null); return true;
                case "settings": SettingsHub.Open(""); return true;
                case "snip": Snip.Open(); return true;
                case "clips": if (Config.Now.KeySet.Clips) ClipPanel.Toggle(); return true;
                case "emoji": EmojiPanel.Toggle(); return true;
                case "tray": case "sounds": { Bar b = App.BarHere(); if (b == null) return true; if (a == "tray") TrayPanel.Toggle(b, b.M.Full.R - b.Px(260)); else AudioPanel.Toggle(b, b.M.Full.R - b.Px(200)); return true; }
                case "project": { RECT r = Here().Full; Screens.Menu((r.L + r.R) / 2 - 110, r.T + r.H / 3); return true; }
                case "devices": SettingsHub.Open("bluetooth"); return true;
                case "access": SettingsHub.Open("access"); return true;
                case "about": AboutPc.Open(); return true;
                case "guide": Guide.Open(); return true;
                case "tasks": TaskHub.Open(""); return true;
                case "run": RunBox.Open(); return true;
                case "power": PowerMenu(); return true;
                case "quick": QuickTools.Toggle(); return true;
                case "volup": VolumeView.Key(1); return true;
                case "voldown": VolumeView.Key(-1); return true;
                case "volmute": VolumeView.Key(0); return true;
            }
            return false;
        }
        public static Mon Here() { POINT p; N.GetCursorPos(out p); IntPtr h = N.MonitorFromPoint(p, 2); return App.Tiler.Mons.Find(m => m.Handle == h) ?? App.Tiler.Mons[0]; }
        static MenuEntry Go(string icon, string text, string target) { return new MenuEntry(icon, text, null, delegate { Apps.Open(target, null); }); }
        public static void AsAdmin(string target)
        {
            try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true, Verb = "runas", WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) }); }
            catch (System.ComponentModel.Win32Exception e) { if (e.NativeErrorCode != 1223) Log.Write("as administrator: " + e.Message); }   // 1223: the user said no
        }
        internal static List<MenuEntry> PowerItems()
        {
            string term = string.IsNullOrEmpty(Config.Now.Terminal) ? "wt.exe" : Config.Now.Terminal;
            var off = new List<MenuEntry> {
                new MenuEntry("\uE72E", "Lock", "Win+L", delegate { LockShow.Lock(); }), new MenuEntry("\uE708", "Sleep", null, delegate { Farewell.Sleep(); }), MenuEntry.Rule,
                new MenuEntry("\uF3B1", "Sign out", null, delegate { Apps.Open("shutdown.exe", "/l"); }), new MenuEntry("\uE777", "Restart", null, delegate { Apps.Open("shutdown.exe", "/r /t 0"); }), new MenuEntry("\uE7E8", "Shut down", null, delegate { Apps.Open("shutdown.exe", "/s /t 0"); }) };
            return new List<MenuEntry> {
                new MenuEntry("\uE9D9", "Task Manager", "Ctrl+Shift+Esc", delegate { TaskHub.Open(""); }), new MenuEntry("\uE756", "Terminal", "Win+Enter", delegate { Apps.Open(term, null); }), new MenuEntry("\uE756", "Terminal as administrator", null, delegate { HaloTerm.Open(null, true, null); }), new MenuEntry("\uE768", "Run", "Win+R", RunBox.Open), MenuEntry.Rule,
                Go("\uE772", "Device Manager", "devmgmt.msc"), Go("\uEDA2", "Disk Management", "diskmgmt.msc"), Go("\uE81C", "Event Viewer", "eventvwr.msc"), MenuEntry.Rule,
                new MenuEntry("\uE71D", "Installed apps", null, delegate { SettingsHub.Open("apps"); }), new MenuEntry("\uE945", "Power options", null, delegate { SettingsHub.Open("power"); }), new MenuEntry("\uE770", "System", null, delegate { SettingsHub.Open("system"); }), MenuEntry.Rule,
                new MenuEntry { Icon = "\uE7E8", Text = "Shut down or sign out", Sub = off } };
        }
        public static void PowerMenu() { Mon m = Here(); if (Flyout.Open != null) Flyout.Open.Shut(); HaloMenu.Show(m.Full.L + (int)(8 * m.Scale), m.Full.T + (int)((Config.Now.BarHeight + 12) * m.Scale), PowerItems()); }
        #endregion
    }

    // Win+A: the small things Windows keeps in its own quick settings. Everything is read when the panel opens; nothing runs while it is closed.
    public static class QuickTools
    {
        [StructLayout(LayoutKind.Sequential)] struct POWER { public byte Ac, Flag, Percent, Saver; public int Life, Full; }
        [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out POWER p);
        [DllImport("user32.dll")] static extern int GetKeyboardLayoutList(int n, IntPtr[] l);
        public static string Battery() { POWER p; if (!GetSystemPowerStatus(out p) || (p.Flag & 128) != 0 || p.Percent > 100) return null; return p.Percent + "%" + (p.Ac == 1 ? ", plugged in" : ""); }
        public static bool RestartPending()
        {
            foreach (string k in new[] { @"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired", @"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending" }) try { using (var r = Registry.LocalMachine.OpenSubKey(k)) if (r != null) return true; } catch { }
            return false;
        }
        // Windows' own privacy list: a program that is listening right now has a start time and no stop time.
        static readonly string[] Mixers = { "steelseriessonar", "nvidia broadcast", "voicemeeter", "voicemeeterpro", "audiodg" };   // these hold the microphone all day by design
        public static List<string> Using(string what)   // "microphone" or "webcam"
        {
            var l = new List<string>();
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\" + what))
                {
                    if (k == null) return l; foreach (string n in k.GetSubKeyNames()) if (n != "NonPackaged" && Live(k, n)) l.Add(n.Split('_')[0].Split('.').Last());
                    using (var o = k.OpenSubKey("NonPackaged")) if (o != null) foreach (string n in o.GetSubKeyNames()) if (Live(o, n))
                                { string e = Path.GetFileNameWithoutExtension(n.Replace('#', '\\')); if (Mixers.Contains(e.ToLowerInvariant())) continue; var ps = Process.GetProcessesByName(e); if (ps.Length > 0) l.Add(e); foreach (var p in ps) p.Dispose(); }   // a crashed program leaves its mark behind
                }
            }
            catch (Exception e) { Log.Write("in use: " + e.Message); }
            return l;
        }
        static bool Live(RegistryKey k, string n) { using (var s = k.OpenSubKey(n)) { object a = s.GetValue("LastUsedTimeStart"), b = s.GetValue("LastUsedTimeStop"); return a is long && (long)a > 0 && b is long && (long)b == 0; } }

        static Border Item(string icon, string text, string hint, Action a)
        {
            var g = new DockPanel(); var h = Ui.T(hint ?? "", 11.5, Ui.Dim, false).At(12, 0, 0, 0); h.MaxWidth = 150; DockPanel.SetDock(h, System.Windows.Controls.Dock.Right); g.Children.Add(h); g.Children.Add(Ui.Row(new Border { Width = 24, Child = Ui.I(icon, 14) }, Ui.T(text, 13, null, false).At(8, 0, 0, 0)));
            var b = Ui.Button(g, a, null); b.Padding = new Thickness(6, 7, 8, 7); return b;
        }
        static Border Tile(string icon, string text, Action a)
        {
            var t = Ui.T(text, 12, null, false).At(0, 7, 0, 0); t.HorizontalAlignment = HorizontalAlignment.Center; var b = Ui.Button(Ui.Col(Ui.I(icon, 18), t), delegate { Shut(); a(); }, null); b.Padding = new Thickness(4, 13, 4, 10); return new Border { Child = b, Background = Ui.Faint, CornerRadius = new CornerRadius(10), Margin = new Thickness(3) };
        }
        static void Shut() { if (Flyout.Open != null) Flyout.Open.Shut(); }
        public static void Toggle()
        {
            if (!Flyout.Toggle("quick")) return; Mon m = Takeover.Here(); var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Margin = new Thickness(-3, 0, -3, 5) };
            grid.Children.Add(Tile("\uF7ED", "Screenshot", () => Snip.Open())); grid.Children.Add(Tile("\uE7F4", "Project", () => Screens.Menu(m.Full.R - (int)(300 * m.Scale), m.Full.T + (int)((Config.Now.BarHeight + 12) * m.Scale)))); grid.Children.Add(Tile("\uE793", "Night light", () => Night.Set(!Night.On)));
            var c = Ui.Col(Ui.T("Quick tools", 15, null, true).At(4, 0, 0, 9), grid);
            var used = Using("microphone"); AudioLevel mic = Audio.Level(true);
            if (mic.Has)
            {
                Border row = null; Func<string> say = () => mic.Muted ? "Muted" : used.Count > 0 ? "In use: " + string.Join(", ", used) : "On"; TextBlock hint = null;
                row = Item(mic.Muted ? "\uF781" : "\uE720", "Microphone", say(), delegate { Audio.SetMute(true, !Audio.Level(true).Muted); mic = Audio.Level(true); hint.Text = say(); }); hint = (TextBlock)((DockPanel)row.Child).Children[0]; row.ToolTip = "Click to mute or unmute"; c.Children.Add(row);
            }
            var cam = Using("webcam"); if (cam.Count > 0) c.Children.Add(Item("\uE722", "Camera in use", string.Join(", ", cam), delegate { Shut(); Apps.Open("ms-settings:privacy-webcam", null); }));
            foreach (DriveInfo d in DriveInfo.GetDrives()) if (d.DriveType == DriveType.Removable && d.IsReady)
                {
                    string root = d.Name, name = d.VolumeLabel == "" ? "USB drive" : d.VolumeLabel; Border row = null; TextBlock hint = null; bool busy = false;
                    row = Item("\uE88E", name + " (" + root.TrimEnd('\\') + ")", "Remove safely", delegate { if (busy) return; busy = true; hint.Text = "Removing\u2026"; Eject(root, s => { hint.Text = s; busy = false; }); }); hint = (TextBlock)((DockPanel)row.Child).Children[0]; c.Children.Add(row);
                }
            string bat = Battery(); if (bat != null) c.Children.Add(Item("\uE83F", "Battery", bat, delegate { Shut(); SettingsHub.Open("power"); }));
            if (GetKeyboardLayoutList(0, null) > 1) c.Children.Add(Item("\uE765", "Keyboard layout", "Alt+Shift switches", delegate { Shut(); Apps.Open("ms-settings:keyboard", null); }));
            if (RestartPending()) c.Children.Add(Item("\uE777", "Windows wants to restart", "Update", delegate { Shut(); Apps.Open("ms-settings:windowsupdate", null); }));
            var foot = Ui.T("Win+V  clipboard history     Win+.  emoji", 11.5, Ui.Dim, false).At(6, 8, 0, 0); c.Children.Add(foot);
            new Flyout(m, "quick", c, 320).Drop(m.Full.R - (int)(328 * m.Scale), m.Full.T + (int)((Config.Now.BarHeight + 12) * m.Scale), false);
        }
        // The same "Eject" that Windows' own menu runs; Windows refuses it while files are open.
        static void Eject(string root, Action<string> done)
        {
            Dispatcher ui = Dispatcher.CurrentDispatcher; var t = new Thread(delegate()
            {
                bool gone = false; try { dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); sh.NameSpace(17).ParseName(root).InvokeVerb("Eject"); for (int i = 0; i < 30 && !gone; i++) { Thread.Sleep(200); gone = !new DriveInfo(root).IsReady; } } catch (Exception e) { Log.Write("eject: " + e.Message); }
                ui.BeginInvoke(new Action(delegate { done(gone ? "Safe to unplug" : "Still in use"); }));
            }) { IsBackground = true }; t.SetApartmentState(ApartmentState.STA); t.Start();
        }
    }

    // The volume pill. Halo takes the volume keys itself, so Windows never sees them and does not draw its own; when Halo is off, Windows' one is simply back.
    public static class VolumeView
    {
        class Pill : GlassWindow { public Pill(Mon m) : base(m) { Shade = 0xCC1C1614; ClickThrough = true; } }
        static Pill w; static DispatcherTimer hide; static ScaleTransform fill; static TextBlock icon, text; static bool on;
        internal static FrameworkElement Face()
        {
            icon = Ui.I("\uE995", 16); text = Ui.T("", 13, null, true); text.Width = 38; text.TextAlignment = TextAlignment.Right; fill = new ScaleTransform(0, 1);
            var bar = new Border { Width = 150, Height = 5, CornerRadius = new CornerRadius(2.5), Background = Ui.Hover, ClipToBounds = true, Child = new Border { CornerRadius = new CornerRadius(2.5), Background = Ui.AccentB, RenderTransform = fill } };
            return new Border { Height = 44, Width = 252, Child = new Border { HorizontalAlignment = HorizontalAlignment.Center, Child = Ui.Row(new Border { Width = 22, Child = icon }, bar.At(10, 0, 0, 0), text) } };
        }
        internal static void Draw(AudioLevel l, bool glide)
        {
            double p = l.Muted ? 0 : l.Percent / 100; icon.Text = l.Muted ? "\uE74F" : l.Percent < 1 ? "\uE992" : l.Percent < 34 ? "\uE993" : l.Percent < 67 ? "\uE994" : "\uE995"; text.Text = l.Muted ? "Off" : Math.Round(l.Percent) + "%";
            if (glide && Config.Now.AnimationMs > 0) fill.BeginAnimation(ScaleTransform.ScaleXProperty, Ui.Ease(p, 160)); else { fill.BeginAnimation(ScaleTransform.ScaleXProperty, null); fill.ScaleX = p; }
        }
        public static void Key(int d)
        {
            try
            {
                AudioLevel l = Audio.Level(false); if (!l.Has) return; if (d == 0) Audio.SetMute(false, !l.Muted); else Audio.SetVolume(false, Math.Round(l.Percent / 2) * 2 + 2 * d); l = Audio.Level(false);
                Mon m = App.Tiler.Mons[0]; if (w != null && (w.M.Handle != m.Handle || w.M.Scale != m.Scale)) { w.Close(); w = null; on = false; }
                bool fresh = !on; if (w == null) { FrameworkElement f = Face(); w = new Pill(m) { Content = f, Width = 252, Height = 44 }; hide = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1400) }; hide.Tick += delegate { hide.Stop(); on = false; Pill was = w; was.Fade(was.Alpha / 255.0, 0, 180, delegate { if (!on && w == was) was.Hide(); }); }; }
                Draw(l, !fresh); int ww = w.Px(252), hh = w.Px(44), x = (m.Full.L + m.Full.R - ww) / 2, y = m.Full.B - w.Px(150); var r = new RECT(x, y, x + ww, y + hh);
                if (fresh) { on = true; byte a = w.IsVisible ? w.Alpha : (byte)0; w.Alpha = a; w.Place(r); w.Show(); w.Place(r); w.Fade(a / 255.0, 1, 130, null); }
                hide.Stop(); hide.Start();
            }
            catch (Exception e) { Log.Write("volume: " + e.Message); }
        }
    }
}

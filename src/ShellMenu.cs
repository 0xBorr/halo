using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Linq; using System.Runtime.InteropServices; using System.Text; using System.Threading.Tasks; using System.Web.Script.Serialization; using System.Windows; using System.Windows.Interop; using System.Windows.Media; using System.Windows.Media.Imaging; using System.Windows.Threading;
namespace Halo
{
    // "More options" in Halo's own menu. The commands of Windows and of other programs are asked in a separate, short-lived process (ShellHost), which hands them over as a list,
    // waits for the choice and carries it out. So code of other companies never runs inside Halo itself.
    public class ShellRow { public int Id { get; set; } public string Text { get; set; } public string Hint { get; set; } public string Verb { get; set; } public bool Off { get; set; } public bool On { get; set; } public bool Line { get; set; } public string Pic { get; set; } public List<ShellRow> Sub { get; set; } }
    static class ShellMenu
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct ITEM { public int cb; public uint Mask, Type, State; public int Id; public IntPtr Sub, On, Off, Data, Text; public int Len; public IntPtr Bmp; }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMenuItemInfoW(IntPtr m, uint i, bool pos, ref ITEM t); [DllImport("user32.dll")] static extern int GetMenuItemCount(IntPtr m);
        [StructLayout(LayoutKind.Sequential)] struct BITMAP { public int Type, W, H, Stride; public ushort Planes, Bits; public IntPtr Data; } [StructLayout(LayoutKind.Sequential)] struct HEAD { public int Size, W, H; public ushort Planes, Bits; public uint Zip, Bytes; public int X, Y; public uint Used, Main; }
        [DllImport("gdi32.dll")] static extern int GetObject(IntPtr h, int n, out BITMAP b); [DllImport("gdi32.dll")] static extern int GetDIBits(IntPtr dc, IntPtr b, uint first, uint lines, byte[] d, ref HEAD i, uint use); [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h); [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        static JavaScriptSerializer Json() { return new JavaScriptSerializer { MaxJsonLength = 20000000 }; }

        // ---- in the separate process
        internal static List<ShellRow> Read(IntPtr m, Action<IntPtr, int> open, Func<int, string> verb, int deep)
        {
            var l = new List<ShellRow>(); int n = Math.Min(GetMenuItemCount(m), 120); IntPtr text = Marshal.AllocHGlobal(2048); try
            {
                for (int i = 0; i < n; i++)
                {
                    Marshal.WriteInt16(text, 0); var t = new ITEM { cb = Marshal.SizeOf(typeof(ITEM)), Mask = 0x1 | 0x2 | 0x4 | 0x40 | 0x80 | 0x100, Text = text, Len = 1000 }; if (!GetMenuItemInfoW(m, (uint)i, true, ref t)) continue; if ((t.Type & 0x800) != 0) { l.Add(new ShellRow { Line = true }); continue; }
                    string[] s = (Marshal.PtrToStringUni(text) ?? "").Split('\t'); var r = new ShellRow { Id = t.Id, Text = Plain(s[0]), Hint = s.Length > 1 ? s[1] : null, Off = (t.State & 3) != 0, On = (t.State & 8) != 0 };
                    if (t.Sub != IntPtr.Zero) { if (deep <= 0) continue; try { open(t.Sub, i); r.Sub = Read(t.Sub, open, verb, deep - 1); } catch (Exception) { } if (r.Sub == null || r.Sub.All(x => x.Line)) continue; } else if (t.Id > 0) r.Verb = verb(t.Id);
                    if (r.Text == "") continue; long b = t.Bmp.ToInt64(); if (b < 0 || b > 11) try { r.Pic = Picture(t.Bmp); } catch (Exception) { } l.Add(r);
                }
            }
            finally { Marshal.FreeHGlobal(text); } return l;
        }
        internal static string Plain(string s) { return System.Text.RegularExpressions.Regex.Replace((s ?? "").Replace("(&", "(\u0001").Replace("&&", "\u0002").Replace("&", ""), "\\s*\\(\u0001.\\)", "").Replace("\u0001", "").Replace('\u0002', '&').Trim(); }
        static string Picture(IntPtr h)
        {
            BITMAP b; if (GetObject(h, Marshal.SizeOf(typeof(BITMAP)), out b) == 0 || b.W < 8 || b.W > 64 || b.H < 8 || b.H > 64) return null; var i = new HEAD { Size = 40, W = b.W, H = -b.H, Planes = 1, Bits = 32 }; var d = new byte[b.W * b.H * 4]; IntPtr dc = GetDC(IntPtr.Zero); try { if (GetDIBits(dc, h, 0, (uint)b.H, d, ref i, 0) == 0) return null; } finally { ReleaseDC(IntPtr.Zero, dc); }
            bool alpha = false; for (int k = 3; k < d.Length; k += 4) if (d[k] != 0) { alpha = true; break; } if (!alpha) return null;   // without its own edge it would be a black square
            var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(BitmapSource.Create(b.W, b.H, 96, 96, PixelFormats.Pbgra32, null, d, b.W * 4))); using (var o = new MemoryStream()) { e.Save(o); return Convert.ToBase64String(o.ToArray()); }
        }
        internal static string Pack(List<ShellRow> l) { return Convert.ToBase64String(Encoding.UTF8.GetBytes(Json().Serialize(l))); }
        internal static List<ShellRow> Unpack(string s) { return Json().Deserialize<List<ShellRow>>(Encoding.UTF8.GetString(Convert.FromBase64String(s))); }

        // ---- in Halo
        static readonly Dictionary<string, string> signs = new Dictionary<string, string> { { "open", "\uE8E5" }, { "opennewwindow", "\uE8A7" }, { "opennewtab", "\uE8B4" }, { "opencontaining", "\uE838" }, { "runas", "\uE7EF" }, { "runasuser", "\uE77B" }, { "edit", "\uE70F" }, { "print", "\uE749" }, { "copy", "\uE8C8" }, { "copyaspath", "\uE8C8" }, { "cut", "\uE8C6" }, { "paste", "\uE77F" }, { "link", "\uE71B" }, { "delete", "\uE74D" }, { "properties", "\uE946" }, { "pintohome", "\uE718" }, { "pintostartscreen", "\uE718" }, { "taskbarpin", "\uE718" }, { "windows.modernshare", "\uE72D" }, { "windows.share", "\uE72D" }, { "previousversions", "\uE81C" }, { "refresh", "\uE72C" } };
        static readonly HashSet<string> not = new HashSet<string> { "rename", "pintostartscreen", "taskbarpin", "taskbarunpin" };   // these only work inside Explorer itself, or belong to the taskbar that Halo replaces
        internal static List<MenuEntry> Entries(List<ShellRow> l, Action<ShellRow> go)
        {
            var o = new List<MenuEntry>(); foreach (ShellRow x in l)
            {
                ShellRow r = x; if (r.Line) { o.Add(MenuEntry.Rule); continue; } string v = (r.Verb ?? "").ToLowerInvariant(), g; if (not.Contains(v)) continue; signs.TryGetValue(v, out g); var e = new MenuEntry(g, r.Text, r.Hint, null) { Off = r.Off, Checked = r.On, Danger = v == "delete" };
                if (g == null && r.Pic != null) try { using (var s = new MemoryStream(Convert.FromBase64String(r.Pic))) { var b = BitmapFrame.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad); b.Freeze(); e.Pic = b; } } catch (Exception) { } if (r.Sub != null) e.Sub = HaloMenu.Clean(Entries(r.Sub, go)); else e.Go = () => go(r); o.Add(e);
            }
            return o;
        }
        public static void Show(string dir, List<string> names, int x, int y, bool all, Action<int> done)
        {
            if (App.Preview) return; Dispatcher ui = Application.Current.Dispatcher; string exe = System.Reflection.Assembly.GetExecutingAssembly().Location;
            FileRun.Worker(delegate
            {
                Process p = Process.Start(new ProcessStartInfo(exe, "--shell list " + x + " " + y + (all ? " all" : "")) { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true }); List<ShellRow> l = null; string got = null;
                try { Sh.AllowSetForegroundWindow(p.Id); p.StandardInput.WriteLine(Convert.ToBase64String(Encoding.UTF8.GetBytes(dir + "\n" + string.Join("\n", names)))); p.StandardInput.Flush(); var t = Task.Run(() => p.StandardOutput.ReadLine()); if (t.Wait(7000)) got = t.Result; if (!string.IsNullOrEmpty(got)) l = Unpack(got); } catch (Exception e) { Log.Write("more options: " + e.Message); }
                if (l == null || l.Count == 0) { Log.Write("more options: no answer, so the menu of Windows"); End(p); ui.BeginInvoke(new Action(() => ShellHost.Plain(dir, names, x, y, all, done))); return; }
                ui.BeginInvoke(new Action(delegate
                {
                    bool chosen = false; Action<int> say = n => Task.Run(delegate { try { Sh.AllowSetForegroundWindow(p.Id); p.StandardInput.WriteLine(n); p.StandardInput.Flush(); p.StandardInput.Close(); if (n == 0) { if (!p.WaitForExit(3000)) p.Kill(); } else p.WaitForExit(); int code = p.ExitCode; ui.BeginInvoke(new Action(() => done(n == 0 ? 0 : code))); } catch (Exception e) { Log.Write("more options: " + e.Message); } finally { p.Dispose(); } });
                    HaloMenu.Show(x, y, Entries(l, r => { chosen = true; if ((r.Verb ?? "").ToLowerInvariant() == "properties") { say(0); ShellHost.Properties(dir, names, done); } else say(r.Id); }));
                    var w = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) }; int off = 0; w.Tick += delegate { if (HaloMenu.IsOpen && !chosen) { off = 0; return; } if (++off < 2) return; w.Stop(); if (!chosen) say(0); }; w.Start();
                }));
            }, m => { Log.Write("more options: " + m); ui.BeginInvoke(new Action(() => done(ShellHost.Failed))); });
        }
        static void End(Process p) { try { if (!p.HasExited) p.Kill(); } catch (Exception) { } p.Dispose(); }
        internal static void Check(Action<string, bool> ok)
        {
            ok("more options: names", Plain("&Open") == "Open" && Plain("Rock && roll") == "Rock & roll" && Plain("Openen(&O)") == "Openen" && Plain("Copy (2)") == "Copy (2)");
            var l = new List<ShellRow> { new ShellRow { Id = 1, Text = "Open", Verb = "open" }, new ShellRow { Line = true }, new ShellRow { Text = "Send to", Sub = new List<ShellRow> { new ShellRow { Id = 7, Text = "Desktop" } } }, new ShellRow { Id = 9, Text = "Rename", Verb = "rename" } }; int got = 0; var e = Entries(Unpack(Pack(l)), r => got = r.Id);
            ok("more options: the list survives the trip", e.Count == 3 && e[0].Icon != null && e[2].Sub.Count == 1); e[2].Sub[0].Go(); ok("more options: a choice in a submenu", got == 7);
        }
    }
}

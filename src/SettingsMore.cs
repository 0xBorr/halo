using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using Microsoft.Win32;
using Windows.ApplicationModel;
using Windows.Management.Deployment;
using Windows.Security.Authorization.AppCapabilityAccess;

namespace Halo
{
    // ================================================================ the rest of what the settings window can change in Windows
    partial class SetScreen { public int Scale = 100, Advised = 100, Turn; public List<int> Scales = new List<int>(); public bool HdrCan, Hdr; }
    partial interface ISetSystem
    {
        void Tell(string area);                                   // lets open programs know that something changed
        int Tuned(string what); void Tune(string what, int v);    // mouse and keyboard, by name
        int Dpi(string dev, int percent);                         // size of text and apps on one monitor; 0 = done
        int Hdr(string dev, bool on);
        void Voice(string app, double percent, int mute);         // one app's volume; -1 = leave that part alone
        void Calls(string id);                                    // the device for calls
        void Printer(string name);
        void Wallpaper(string file, int fit);                     // null = only how it fits; -1 = only the picture
        void Locale(int what, string v);
        void Layout(IntPtr hkl);
        Guid Pace(); void SetPace(Guid g);                        // power mode
        void EmptyBin();
        SetSum CleanTemp(string dir, DateTime before);
        string Unstore(string package);                           // removes a Store app; null = done, else why not. Slow.
        string Access(string what);                               // what Windows itself answers a desktop program about the microphone and so on: "yes", "no" or ""
    }

    partial class SetSystem
    {
        // Changes that may wait for other programs go one after the other on their own thread.
        static readonly object line = new object(); static Task tail = Task.FromResult(0);
        static void Later(Action a) { lock (line) tail = tail.ContinueWith(t => { try { a(); } catch (Exception e) { Log.Write("setting: " + e.Message); } }, TaskScheduler.Default); }
        static void Need(bool ok) { if (!ok) throw new Win32Exception(Marshal.GetLastWin32Error()); }
        public void Tell(string area) { Guard(); Later(() => { IntPtr r; SendMessageTimeout(new IntPtr(0xFFFF), 0x1A, IntPtr.Zero, area, 2, 400, out r); }); }

        [DllImport("user32.dll", SetLastError = true)] static extern bool SystemParametersInfo(uint what, uint a, IntPtr p, uint save);
        [DllImport("user32.dll", SetLastError = true)] static extern bool SystemParametersInfo(uint what, uint a, ref int p, uint save);
        [DllImport("user32.dll", SetLastError = true)] static extern bool SystemParametersInfo(uint what, uint a, ref IntPtr p, uint save);
        [DllImport("user32.dll", SetLastError = true)] static extern bool SystemParametersInfo(uint what, uint a, [In, Out] int[] p, uint save);
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
        [DllImport("user32.dll")] static extern uint GetDoubleClickTime();
        static int Spi(uint what) { int v = 0; Need(SystemParametersInfo(what, 0, ref v, 0)); return v; }
        public int Tuned(string what)
        {
            switch (what)
            {
                case "speed": return Spi(0x70); case "left": return GetSystemMetrics(23) != 0 ? 1 : 0; case "wheel": return Spi(0x68); case "double": return (int)GetDoubleClickTime(); case "delay": return Spi(0x16); case "rate": return Spi(0x0A);
                case "exact": var m = new int[3]; Need(SystemParametersInfo(3, 0, m, 0)); return m[2] != 0 ? 1 : 0;
            }
            return SetEase.Get(what);
        }
        public void Tune(string what, int v)
        {
            Guard(); const uint keep = 3;   // save it and tell everyone
            switch (what)
            {
                case "speed": Later(() => Need(SystemParametersInfo(0x71, 0, new IntPtr(Math.Max(1, Math.Min(20, v))), keep))); break;
                case "left": Later(() => SystemParametersInfo(0x21, v != 0 ? 1u : 0, IntPtr.Zero, keep)); break;
                case "wheel": Later(() => Need(SystemParametersInfo(0x69, unchecked((uint)v), IntPtr.Zero, keep))); break;
                case "double": Later(() => Need(SystemParametersInfo(0x20, (uint)Math.Max(200, Math.Min(900, v)), IntPtr.Zero, keep))); break;
                case "delay": Later(() => Need(SystemParametersInfo(0x17, (uint)Math.Max(0, Math.Min(3, v)), IntPtr.Zero, keep))); break;
                case "rate": Later(() => Need(SystemParametersInfo(0x0B, (uint)Math.Max(0, Math.Min(31, v)), IntPtr.Zero, keep))); break;
                case "exact": Later(() => Need(SystemParametersInfo(4, 0, v != 0 ? new[] { 6, 10, 1 } : new[] { 0, 0, 0 }, keep))); break;
                default: Later(() => SetEase.Set(what, v)); break;
            }
        }

        // ---- monitors
        [DllImport("user32.dll")] static extern int DisplayConfigSetDeviceInfo([In] byte[] packet);
        internal static readonly int[] Steps = { 100, 125, 150, 175, 200, 225, 250, 300, 350, 400, 450, 500 };
        static byte[] PathOf(string dev)   // the 72 bytes Windows keeps about the way from the graphics card to this monitor
        {
            int np, nm; if (GetDisplayConfigBufferSizes(2, out np, out nm) != 0) return null; var p = new byte[np * 72]; var m = new byte[nm * 64]; if (QueryDisplayConfig(2, ref np, p, ref nm, m, IntPtr.Zero) != 0) return null;
            for (int i = 0; i < np; i++) { byte[] src = Ask(1, 84, p, i * 72); if (src != null && Str(src, 20, 64) == dev) return p.Skip(i * 72).Take(72).ToArray(); } return null;
        }
        static byte[] Packet(int type, byte[] path, int at, int v) { var b = new byte[24]; BitConverter.GetBytes(type).CopyTo(b, 0); BitConverter.GetBytes(24).CopyTo(b, 4); Buffer.BlockCopy(path, at, b, 8, 12); BitConverter.GetBytes(v).CopyTo(b, 20); return b; }
        static void More(SetScreen s)
        {
            try
            {
                var d = Blank(); if (EnumDisplaySettingsEx(s.Dev, -1, ref d, 0)) s.Turn = (int)d.Orientation; byte[] p = PathOf(s.Dev); if (p == null) return;
                byte[] a = Ask(-3, 32, p, 0); if (a != null) { int min = BitConverter.ToInt32(a, 20), now = BitConverter.ToInt32(a, 24), max = BitConverter.ToInt32(a, 28), zero = -min; if (zero >= 0 && zero + now >= 0 && zero + max < Steps.Length && now <= max) { s.Advised = Steps[zero]; s.Scale = Steps[zero + now]; s.Scales = Steps.Take(zero + max + 1).ToList(); } }
                a = Ask(15, 36, p, 20); if (a != null) { int f = a[20]; s.HdrCan = (f & 16) != 0 && (f & 8) == 0; s.Hdr = (f & 32) != 0; } else { a = Ask(9, 32, p, 20); if (a != null) { int f = a[20]; s.HdrCan = (f & 1) != 0 && (f & 8) == 0; s.Hdr = (f & 2) != 0; } }   // 15 came with Windows 11 24H2
            }
            catch (Exception e) { Log.Write("display details: " + e.Message); }
        }
        public int Dpi(string dev, int percent)
        {
            Guard(); byte[] p = PathOf(dev), a = p == null ? null : Ask(-3, 32, p, 0); int i = Array.IndexOf(Steps, percent); if (a == null || i < 0) return -1;
            int min = BitConverter.ToInt32(a, 20), max = BitConverter.ToInt32(a, 28), step = i + min; return step < min || step > max ? -1 : DisplayConfigSetDeviceInfo(Packet(-4, p, 0, step));
        }
        public int Hdr(string dev, bool on) { Guard(); byte[] p = PathOf(dev); if (p == null) return -1; int r = DisplayConfigSetDeviceInfo(Packet(16, p, 20, on ? 1 : 0)); return r == 0 ? 0 : DisplayConfigSetDeviceInfo(Packet(10, p, 20, on ? 1 : 0)); }

        // ---- sound, printers, wallpaper
        static readonly Dictionary<string, KeyValuePair<double, int>> voices = new Dictionary<string, KeyValuePair<double, int>>();
        public void Voice(string app, double percent, int mute)
        {
            Guard(); lock (voices)
            {
                KeyValuePair<double, int> was; bool had = voices.TryGetValue(app, out was); voices[app] = new KeyValuePair<double, int>(percent >= 0 ? percent : had ? was.Key : -1, mute >= 0 ? mute : had ? was.Value : -1); if (had) return;   // only the newest value counts while dragging
            }
            Later(() => { KeyValuePair<double, int> v; lock (voices) { v = voices[app]; voices.Remove(app); } SetMixer.Each((id, vol) => { if (id != app) return; Guid g = Guid.Empty; if (v.Key >= 0) vol.SetVolume((float)(v.Key / 100), ref g); if (v.Value >= 0) vol.SetMute(v.Value == 1, ref g); }); });
        }
        public void Calls(string id) { Guard(); Later(() => { Audio.SetRole(id, 2); }); }
        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetDefaultPrinter(string n);
        public void Printer(string name) { Guard(); Later(() => Need(SetDefaultPrinter(name))); }
        public void Wallpaper(string file, int fit) { Guard(); Later(() => SetWall.With(w => { if (file != null) Marshal.ThrowExceptionForHR(w.SetWallpaper(null, file)); if (fit >= 0) Marshal.ThrowExceptionForHR(w.SetPosition(fit)); return 0; })); }

        // ---- language and clock
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetLocaleInfo(uint l, uint what, string v);
        public void Locale(int what, string v) { Guard(); Need(SetLocaleInfo(0x400, (uint)what, v)); }
        public void Layout(IntPtr hkl) { Guard(); Later(() => { IntPtr h = hkl; Need(SystemParametersInfo(0x5A, 0, ref h, 2)); N.PostMessage(new IntPtr(0xFFFF), 0x50, IntPtr.Zero, hkl); }); }   // new windows start with it, open ones are asked to follow

        // ---- power
        [DllImport("powrprof.dll")] static extern uint PowerGetUserConfiguredACPowerMode(out Guid g);
        [DllImport("powrprof.dll")] static extern uint PowerSetUserConfiguredACPowerMode(ref Guid g);
        [DllImport("powrprof.dll")] static extern uint PowerSetUserConfiguredDCPowerMode(ref Guid g);
        public Guid Pace() { Guid g; Check(PowerGetUserConfiguredACPowerMode(out g)); return g; }
        public void SetPace(Guid g) { Guard(); Check(PowerSetUserConfiguredACPowerMode(ref g)); if (QuickTools.Battery() != null) Check(PowerSetUserConfiguredDCPowerMode(ref g)); }

        // ---- cleaning up
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHEmptyRecycleBin(IntPtr h, string root, uint flags);
        public void EmptyBin() { Guard(); int r = SHEmptyRecycleBin(IntPtr.Zero, null, 7); if (r != 0 && r != unchecked((int)0x8000FFFF)) Marshal.ThrowExceptionForHR(r); }   // the odd code means it was empty already
        public SetSum CleanTemp(string dir, DateTime before) { Guard(); return SetClean.Delete(dir, before); }

        public string Unstore(string package)
        {
            Guard(); var op = new PackageManager().RemovePackageAsync(package); while (op.Status == Windows.Foundation.AsyncStatus.Started) Thread.Sleep(80);
            if (op.Status == Windows.Foundation.AsyncStatus.Completed) return null; string why = ""; try { why = op.GetResults().ErrorText; } catch { } Log.Write("store app not removed: " + (op.ErrorCode == null ? "" : op.ErrorCode.Message)); return string.IsNullOrEmpty(why) ? "Windows did not remove it" : why;
        }
        public string Access(string what) { switch (AppCapability.Create(what).CheckAccess()) { case AppCapabilityAccessStatus.Allowed: return "yes"; case AppCapabilityAccessStatus.DeniedByUser: case AppCapabilityAccessStatus.DeniedBySystem: return "no"; } return ""; }
    }

    // ================================================================ reading
    class SetVoice { public string Key = "", Name = "", File = ""; public double Percent = 100; public bool Muted; }

    // The volume of every program that has made a sound lately, on all speakers together.
    static class SetMixer
    {
        [DllImport("ole32.dll")] static extern int CoCreateInstance(ref Guid cls, IntPtr outer, int ctx, ref Guid iid, out IntPtr p);
        [StructLayout(LayoutKind.Sequential)] struct KEY { public Guid Fmt; public int Pid; }
        [StructLayout(LayoutKind.Sequential)] struct PROP { public ushort Vt, a, b, c; public int Size; public int Pad; public IntPtr Data; }
        [DllImport("ole32.dll")] static extern int PropVariantClear(ref PROP v);
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IEnum { [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out ICol c); [PreserveSig] int GetDefault(int flow, int role, out IDev d); }
        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ICol { [PreserveSig] int GetCount(out int n); [PreserveSig] int Item(int i, out IDev d); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDev { [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, out IntPtr o); [PreserveSig] int OpenPropertyStore(int access, out IStore s); }
        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IStore { [PreserveSig] int GetCount(out int n); [PreserveSig] int GetAt(int i, out KEY k); [PreserveSig] int GetValue(ref KEY k, out PROP v); }
        [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IManager { [PreserveSig] int a(); [PreserveSig] int b(); [PreserveSig] int GetSessionEnumerator(out ISessions s); }
        [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ISessions { [PreserveSig] int GetCount(out int n); [PreserveSig] int GetSession(int i, out ISession s); }
        [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISession2 { [PreserveSig] int GetState(out int s); [PreserveSig] int b(); [PreserveSig] int c(); [PreserveSig] int d(); [PreserveSig] int e(); [PreserveSig] int f(); [PreserveSig] int g(); [PreserveSig] int h(); [PreserveSig] int i(); [PreserveSig] int j(); [PreserveSig] int k(); [PreserveSig] int GetProcessId(out uint p); [PreserveSig] int IsSystemSounds(); }
        [ComImport, Guid("F4B1A599-7266-4319-A8CA-E70ACB11E8CD"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ISession { }
        [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        internal interface IVoice { [PreserveSig] int SetVolume(float v, ref Guid ctx); [PreserveSig] int GetVolume(out float v); [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool m, ref Guid ctx); [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m); }
        static void Free(object o) { if (o != null && Marshal.IsComObject(o)) Marshal.ReleaseComObject(o); }
        static object Own(IntPtr p) { try { return Marshal.GetUniqueObjectForIUnknown(p); } finally { Marshal.Release(p); } }   // Windows shares one enumerator; a private wrapper keeps out of the way of Audio
        static IEnum Start() { Guid cls = new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"), iid = typeof(IEnum).GUID; IntPtr p; Marshal.ThrowExceptionForHR(CoCreateInstance(ref cls, IntPtr.Zero, 1, ref iid, out p)); return (IEnum)Own(p); }

        static void Walk(Action<uint, bool, int, IVoice> see)
        {
            IEnum en = Start(); ICol all = null;
            try
            {
                int n; if (en.EnumAudioEndpoints(0, 1, out all) < 0 || all.GetCount(out n) < 0) return;
                for (int i = 0; i < n; i++)
                {
                    IDev d = null; object m = null; ISessions l = null;
                    try
                    {
                        Guid g = typeof(IManager).GUID; IntPtr o; if (all.Item(i, out d) < 0 || d.Activate(ref g, 23, IntPtr.Zero, out o) < 0) continue; m = Own(o); int k; if (((IManager)m).GetSessionEnumerator(out l) < 0 || l.GetCount(out k) < 0) continue;
                        for (int j = 0; j < k; j++) { ISession s = null; try { if (l.GetSession(j, out s) < 0) continue; var c = (ISession2)s; int state; uint pid; c.GetProcessId(out pid); if (c.GetState(out state) < 0 || state == 2) continue; see(pid, c.IsSystemSounds() == 0, state, (IVoice)s); } finally { Free(s); } }
                    }
                    finally { Free(l); Free(m); Free(d); }
                }
            }
            finally { Free(all); Free(en); }
        }
        static string Name(uint pid, bool sys, out string file) { file = ""; if (sys) return "*"; string id; N.Process(pid, out file, out id); return Path.GetFileNameWithoutExtension(file).ToLowerInvariant(); }
        internal static void Each(Action<string, IVoice> a) { Walk((pid, sys, state, v) => { string f, n = Name(pid, sys, out f); if (n != "") a(n, v); }); }
        internal static void Song(string app, Action<int, IVoice> a) { Walk((pid, sys, state, v) => { if (!sys && Meter.Match(pid, app)) a(state, v); }); }   // every session of the app that plays the music
        public static List<SetVoice> Read()
        {
            var l = new List<SetVoice>(); Walk((pid, sys, state, v) =>
            {
                string f, n = Name(pid, sys, out f); if (n == "" || l.Exists(x => x.Key == n)) return; float p; bool m; if (v.GetVolume(out p) < 0) return; v.GetMute(out m);
                l.Add(new SetVoice { Key = n, File = f, Name = sys ? "System sounds" : Nice(f), Percent = p * 100, Muted = m });
            });
            return l.OrderBy(x => x.Key == "*" ? 2 : Music(x.Key) ? 0 : 1).ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        internal static bool Music(string key) { return Config.Now.MusicApps != null && Config.Now.MusicApps.Exists(m => !string.IsNullOrEmpty(m) && key.IndexOf(m, StringComparison.OrdinalIgnoreCase) >= 0); }
        internal static string Nice(string f) { try { string d = (System.Diagnostics.FileVersionInfo.GetVersionInfo(f).FileDescription ?? "").Trim(); if (d.Length > 1 && d.Length < 40) return d; } catch { } string n = Path.GetFileNameWithoutExtension(f); return n.Length > 0 ? n.Substring(0, 1).ToUpperInvariant() + n.Substring(1) : n; }
        // How the default speakers get their sound: "48 kHz, 24 bit, stereo".
        public static string Format()
        {
            IEnum en = Start(); IDev d = null; IStore s = null;
            try
            {
                if (en.GetDefault(0, 1, out d) < 0 || d == null || d.OpenPropertyStore(0, out s) < 0) return ""; var k = new KEY { Fmt = new Guid("f19f064d-082c-4e27-bc73-6882a1bb8e4c"), Pid = 0 }; PROP v; if (s.GetValue(ref k, out v) < 0) return "";
                try { return v.Vt != 65 || v.Size < 16 || v.Data == IntPtr.Zero ? "" : Say(Marshal.ReadInt32(v.Data, 4), Marshal.ReadInt16(v.Data, 14), Marshal.ReadInt16(v.Data, 2)); } finally { PropVariantClear(ref v); }
            }
            finally { Free(s); Free(d); Free(en); }
        }
        internal static string Say(int hz, int bits, int ch) { return (hz / 1000.0).ToString("0.#", CultureInfo.InvariantCulture) + " kHz, " + bits + " bit, " + (ch == 1 ? "mono" : ch == 2 ? "stereo" : ch == 6 ? "5.1 surround" : ch == 8 ? "7.1 surround" : ch + " channels"); }
    }

    class SetWall
    {
        public string File = ""; public int Fit = 4; public List<string> Ready = new List<string>();   // Ready: the pictures that come with Windows
        [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        internal interface IWall
        {
            [PreserveSig] int SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string mon, [MarshalAs(UnmanagedType.LPWStr)] string file); [PreserveSig] int GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string mon, [MarshalAs(UnmanagedType.LPWStr)] out string file); [PreserveSig] int GetMonitorPath(uint i, [MarshalAs(UnmanagedType.LPWStr)] out string id); [PreserveSig] int GetMonitorCount(out uint n);
            [PreserveSig] int GetRect([MarshalAs(UnmanagedType.LPWStr)] string id, out RECT r); [PreserveSig] int SetColor(uint c); [PreserveSig] int GetColor(out uint c); [PreserveSig] int SetPosition(int p); [PreserveSig] int GetPosition(out int p);
        }
        internal static T With<T>(Func<IWall, T> f) { object o = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD"))); try { return f((IWall)o); } finally { Marshal.ReleaseComObject(o); } }
        public static SetWall Read()
        {
            var s = With(w => { var x = new SetWall(); string f, m; if (w.GetWallpaper(null, out f) != 0) { uint n; if (w.GetMonitorCount(out n) >= 0 && n > 0 && w.GetMonitorPath(0, out m) >= 0) w.GetWallpaper(m, out f); } x.File = f ?? ""; int p; if (w.GetPosition(out p) >= 0) x.Fit = p; return x; });
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Web\\Wallpaper"); try { if (Directory.Exists(dir)) s.Ready = Directory.GetDirectories(dir).SelectMany(d => Directory.GetFiles(d, "*.jpg").OrderBy(f => f).Take(2)).OrderBy(f => f.Contains("\\Windows\\") ? 0 : 1).Take(7).ToList(); } catch (Exception e) { Log.Write("wallpapers: " + e.Message); }
            return s;
        }
    }

    // The accent colour of Windows: its own seven shades, from light to dark, and an eighth that nobody uses.
    static class SetTint
    {
        const string Dwm = "HKCU\\Software\\Microsoft\\Windows\\DWM", Exp = "HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Accent";
        static int Abgr(Color c) { return unchecked((int)(0xFF000000 | (uint)c.B << 16 | (uint)c.G << 8 | c.R)); }
        public static Color? Read() { object v = SetSystem.Now.Get(Dwm, "AccentColor"); if (!(v is int)) return null; int i = (int)v; return Color.FromRgb((byte)i, (byte)(i >> 8), (byte)(i >> 16)); }
        static byte Mix(byte a, int to, double k) { return (byte)Math.Round(a + (to - a) * k); }
        static Color Mix(Color c, int to, double k) { return Color.FromRgb(Mix(c.R, to, k), Mix(c.G, to, k), Mix(c.B, to, k)); }
        internal static byte[] Shades(Color c) { var l = new[] { Mix(c, 255, 0.72), Mix(c, 255, 0.52), Mix(c, 255, 0.28), c, Mix(c, 0, 0.2), Mix(c, 0, 0.4), Mix(c, 0, 0.62), c }; return l.SelectMany(x => new byte[] { x.R, x.G, x.B, 0 }).ToArray(); }
        public static void Write(Color c)
        {
            ISetSystem s = SetSystem.Now; byte[] p = Shades(c); var dark = Color.FromRgb(p[16], p[17], p[18]); int glass = unchecked((int)(0xC4000000 | (uint)c.R << 16 | (uint)c.G << 8 | c.B));
            s.Put("HKCU\\Control Panel\\Desktop", "AutoColorization", 0, RegistryValueKind.DWord); s.Put(Exp, "AccentPalette", p, RegistryValueKind.Binary); s.Put(Exp, "AccentColorMenu", Abgr(c), RegistryValueKind.DWord); s.Put(Exp, "StartColorMenu", Abgr(dark), RegistryValueKind.DWord);
            s.Put(Dwm, "AccentColor", Abgr(c), RegistryValueKind.DWord); s.Put(Dwm, "ColorizationColor", glass, RegistryValueKind.DWord); s.Put(Dwm, "ColorizationAfterglow", glass, RegistryValueKind.DWord); s.ThemeChanged();
        }
    }

    // Windows' own beeps. Silence keeps a copy of what was set, so that it comes back exactly as it was.
    static class SetBeeps
    {
        const string Root = "HKCU\\AppEvents\\Schemes", Mine = "HKCU\\Software\\Halo\\Sounds";
        public static bool On { get { return !".None".Equals(SetSystem.Now.Get(Root, "") as string, StringComparison.OrdinalIgnoreCase); } }
        public static List<string> Events()   // "app\event"
        {
            var l = new List<string>(); using (var a = SetSystem.Open(Root + "\\Apps")) if (a != null) foreach (string n in a.GetSubKeyNames()) using (var k = a.OpenSubKey(n)) if (k != null) foreach (string e in k.GetSubKeyNames()) l.Add(n + "\\" + e); return l;
        }
        public static void Set(bool on, List<string> events)
        {
            ISetSystem s = SetSystem.Now; if (on == On) return;
            foreach (string e in events)
            {
                string at = Root + "\\Apps\\" + e, now = at + "\\.Current"; object v = s.Get(now, "");
                if (!on) { if (v == null) continue; s.Put(Mine, e, v as string ?? "", RegistryValueKind.String); if (v as string != "") s.Put(now, "", "", RegistryValueKind.String); }
                else { string old = s.Get(Mine, e) as string ?? s.Get(at + "\\.Default", "") as string; if (!string.IsNullOrEmpty(old) && !old.Equals(v as string)) s.Put(now, "", old, RegistryValueKind.ExpandString); }
            }
            if (on) s.Put(Root, "", s.Get(Mine, "scheme") as string ?? ".Default", RegistryValueKind.String); else { s.Put(Mine, "scheme", s.Get(Root, "") as string ?? ".Default", RegistryValueKind.String); s.Put(Root, "", ".None", RegistryValueKind.String); }
        }
    }

    class SetPrinter
    {
        public string Name = ""; public bool Main;
        [StructLayout(LayoutKind.Sequential)] struct INFO4 { public IntPtr Name, Server; public uint Flags; }
        [DllImport("winspool.drv", CharSet = CharSet.Unicode)] static extern bool EnumPrinters(uint flags, string n, uint level, IntPtr b, int size, out int need, out int count);
        [DllImport("winspool.drv", CharSet = CharSet.Unicode)] static extern bool GetDefaultPrinter(StringBuilder b, ref int n);
        public static List<SetPrinter> Read()
        {
            var l = new List<SetPrinter>(); int need, n; EnumPrinters(6, null, 4, IntPtr.Zero, 0, out need, out n); if (need <= 0) return l; IntPtr b = Marshal.AllocHGlobal(need); var d = new StringBuilder(512); int dn = 512; string main = GetDefaultPrinter(d, ref dn) ? d.ToString() : "";
            try { if (EnumPrinters(6, null, 4, b, need, out need, out n)) for (int i = 0; i < n; i++) { var x = (INFO4)Marshal.PtrToStructure(b + i * Marshal.SizeOf(typeof(INFO4)), typeof(INFO4)); string s = Marshal.PtrToStringUni(x.Name) ?? ""; if (s != "") l.Add(new SetPrinter { Name = s, Main = s == main }); } } finally { Marshal.FreeHGlobal(b); }
            return l.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
    }

    // Apps from the Store, for this user only.
    class SetStore
    {
        public string Name = "", Maker = "", Full = "", Icon = "", Family = "";
        const string Data = "HKCU\\Software\\Classes\\Local Settings\\Software\\Microsoft\\Windows\\CurrentVersion\\AppModel\\SystemAppData";
        internal static AppItem Entry(string family) { return Halo.Apps.All.Find(a => a.Id != null && a.Id.StartsWith(family + "!", StringComparison.OrdinalIgnoreCase)); }
        internal static string Plain(string family) { string n = family.Split('_')[0]; n = n.Substring(n.LastIndexOf('.') + 1); return System.Text.RegularExpressions.Regex.Replace(n, "(?<=[a-z])(?=[A-Z])", " "); }
        public static List<SetStore> Read()
        {
            var l = new List<SetStore>();
            foreach (Package p in new PackageManager().FindPackagesForUserWithPackageTypes("", PackageTypes.Main))
                try
                {
                    if (p.IsFramework || p.IsResourcePackage || p.SignatureKind == PackageSignatureKind.System) continue; var s = new SetStore { Full = p.Id.FullName, Family = p.Id.FamilyName }; AppItem a = Entry(s.Family);
                    s.Name = a != null ? a.Name : p.DisplayName ?? ""; if (s.Name == "" || s.Name.StartsWith("ms-resource")) continue; try { s.Maker = p.PublisherDisplayName ?? ""; if (s.Maker.StartsWith("ms-resource")) s.Maker = ""; } catch { }
                    if (a != null) s.Icon = "shell:AppsFolder\\" + a.Id; if (s.Family.StartsWith("Microsoft.WindowsStore_") || s.Family.StartsWith("Microsoft.DesktopAppInstaller_")) continue; l.Add(s);   // without the Store itself nothing could be put back
                }
                catch (Exception e) { Log.Write("store app: " + e.GetType().Name); }
            return l.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        // Store apps that may start with Windows. State: 0 and 1 off, 2 on; other numbers are decided by the administrator.
        public static List<SetBoot> Boots()
        {
            var l = new List<SetBoot>(); using (var all = SetSystem.Open(Data)) if (all != null) foreach (string fam in all.GetSubKeyNames()) using (var k = all.OpenSubKey(fam)) if (k != null) foreach (string t in k.GetSubKeyNames()) using (var s = k.OpenSubKey(t))
                                {
                                    object v = s == null ? null : s.GetValue("State"); if (!(v is int)) continue; int n = (int)v; AppItem a = Entry(fam); if (a == null) continue; l.Add(new SetBoot { Store = true, Mine = n >= 0 && n <= 2, On = n == 2 || n == 4, Value = t, Name = a.Name, File = "shell:AppsFolder\\" + a.Id, State = Data + "\\" + fam + "\\" + t });
                                }
            return l;
        }
    }

    class SetUsual
    {
        public string What = "", App = "", File = "", Glyph = "";
        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)] static extern int AssocQueryString(uint flags, int what, string assoc, string extra, StringBuilder s, ref int n);
        static string Ask(int what, string kind) { int n = 1024; var s = new StringBuilder(n); return AssocQueryString(0x40, what, kind, "open", s, ref n) == 0 ? s.ToString() : ""; }   // 0x40: never answer with "pick an app"
        static readonly string[] kinds = { "Web links", "https", "\uE774", "E-mail", "mailto", "\uE715", "PDF files", ".pdf", "\uEA90", "Pictures", ".jpg", "\uE91B", "Films", ".mp4", "\uE8B2", "Music", ".mp3", "\uE8D6", "Text files", ".txt", "\uE8A5", "Zip files", ".zip", "\uE8B7" };
        public static List<SetUsual> Read() { var l = new List<SetUsual>(); for (int i = 0; i < kinds.Length; i += 3) l.Add(new SetUsual { What = kinds[i], App = Ask(4, kinds[i + 1]), File = Ask(2, kinds[i + 1]), Glyph = kinds[i + 2] }); return l; }
    }

    // Apps that have sent a notification at some time, and whether they may.
    class SetSender
    {
        public string Name = "", Icon = "", Key = ""; public bool On;
        internal const string Root = "HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Notifications\\Settings";
        static void Walk(RegistryKey k, string at, int deep, List<string> l) { foreach (string n in k.GetSubKeyNames()) using (var s = k.OpenSubKey(n)) { if (s == null) continue; string p = at == "" ? n : at + "\\" + n; if (s.ValueCount > 0 || s.SubKeyCount == 0) l.Add(p); if (deep < 8) Walk(s, p, deep + 1, l); } }   // some names are paths, and so become folders in the registry
        public static List<SetSender> Read()
        {
            var ids = new List<string>(); using (var k = SetSystem.Open(Root)) if (k != null) Walk(k, "", 0, ids); var l = new List<SetSender>(); var apps = Halo.Apps.All;
            foreach (string id in ids)
            {
                AppItem a = apps.Find(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase)); string name = a != null ? a.Name : SetSystem.Now.Get("HKCU\\Software\\Classes\\AppUserModelId\\" + id, "DisplayName") as string ?? SetSystem.Now.Get("HKLM\\Software\\Classes\\AppUserModelId\\" + id, "DisplayName") as string ?? "";
                if (name == "" || name.StartsWith("@") || name.StartsWith("ms-resource")) continue; object on = SetSystem.Now.Get(Root + "\\" + id, "Enabled"); if (l.Exists(x => x.Name == name)) name += " (" + SetStore.Plain(id) + ")";
                l.Add(new SetSender { Name = name, Icon = a == null ? "" : "shell:AppsFolder\\" + a.Id, Key = Root + "\\" + id, On = !(on is int) || (int)on != 0 });
            }
            return l.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        public void Set(bool on) { SetSystem.Now.Put(Key, "Enabled", on ? 1 : 0, RegistryValueKind.DWord); On = on; }
    }

    // Who may use the microphone, the camera or the location.
    class SetGrant { public string Name = "", Icon = "", Key = ""; public string State = ""; public bool On { get { return State == "Allow"; } } public void Set(bool on) { string v = on ? "Allow" : "Deny"; SetSystem.Now.Put(Key, "Value", v, RegistryValueKind.String); State = v; } }
    class SetGrants
    {
        public string What = ""; public SetGrant All, Desktop; public bool Locked; public List<SetGrant> Apps = new List<SetGrant>(); public List<string> Lately = new List<string>();   // Locked: switched off for the whole PC
        const string Root = "Software\\Microsoft\\Windows\\CurrentVersion\\CapabilityAccessManager\\ConsentStore\\";
        public static SetGrants Read(string what)
        {
            string at = "HKCU\\" + Root + what; Func<string, string> val = k => SetSystem.Now.Get(k, "Value") as string ?? ""; var g = new SetGrants { What = what, All = new SetGrant { Key = at, State = val(at) }, Desktop = new SetGrant { Key = at + "\\NonPackaged", State = val(at + "\\NonPackaged") }, Locked = val("HKLM\\" + Root + what) == "Deny" };
            using (var k = SetSystem.Open(at)) if (k != null) foreach (string n in k.GetSubKeyNames())
                    {
                        if (n == "NonPackaged") { using (var o = k.OpenSubKey(n)) g.Lately = o.GetSubKeyNames().Select(x => { using (var s = o.OpenSubKey(x)) { object t = s.GetValue("LastUsedTimeStart"); return new KeyValuePair<long, string>(t is long ? (long)t : 0, x); } }).Where(x => x.Key > 0).OrderByDescending(x => x.Key).Select(x => SetMixer.Nice(x.Value.Replace('#', '\\'))).Distinct().Take(3).ToList(); continue; }
                        string v = val(at + "\\" + n); if (v == "") continue; AppItem a = SetStore.Entry(n); if (a == null) continue; g.Apps.Add(new SetGrant { Key = at + "\\" + n, State = v, Name = a.Name, Icon = "shell:AppsFolder\\" + a.Id });
                    }
            g.Apps = g.Apps.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList(); return g;
        }
    }

    public class SetSum { public long Bytes; public int Files; public bool More; public string Dir = ""; }
    class SetSpace { public SetSum Temp = new SetSum(), Downloads = new SetSum(), Bin = new SetSum(); }
    // Counting and clearing out folders. Never follows a link to another folder, and only ever deletes inside this user's own Temp folder.
    static class SetClean
    {
        [StructLayout(LayoutKind.Sequential)] struct BIN { public int Size; public long Bytes, Items; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHQueryRecycleBin(string root, ref BIN b);
        [DllImport("shell32.dll")] static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint f, IntPtr t, out IntPtr p);
        internal static string Downloads() { IntPtr p; if (SHGetKnownFolderPath(new Guid("374DE290-123F-4565-9164-39C4925E467B"), 0, IntPtr.Zero, out p) != 0) return ""; try { return Marshal.PtrToStringUni(p); } finally { Marshal.FreeCoTaskMem(p); } }
        internal static string Temp() { try { return Path.GetFullPath(Path.GetTempPath()).TrimEnd('\\'); } catch { return ""; } }
        internal static string Home = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        internal static bool Safe(string dir) { try { return dir != "" && Home != "" && Path.GetFullPath(dir).TrimEnd('\\').Equals(Path.Combine(Home, "Temp"), StringComparison.OrdinalIgnoreCase) && Directory.Exists(dir) && !Link(new DirectoryInfo(dir)); } catch { return false; } }
        static bool Link(FileSystemInfo f) { return (f.Attributes & FileAttributes.ReparsePoint) != 0; }
        static bool Old(FileSystemInfo f, DateTime before) { return f.LastWriteTimeUtc < before && f.CreationTimeUtc < before; }
        static FileSystemInfo[] Inside(string dir) { try { return new DirectoryInfo(dir).GetFileSystemInfos(); } catch (Exception) { return new FileSystemInfo[0]; } }   // no access, gone, or a name that is too long
        public static SetSum Count(string dir, DateTime? before, int ms)
        {
            var s = new SetSum { Dir = dir }; if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return s; var clock = System.Diagnostics.Stopwatch.StartNew(); var todo = new Stack<string>(); todo.Push(dir);
            while (todo.Count > 0) { if (clock.ElapsedMilliseconds > ms) { s.More = true; break; } foreach (FileSystemInfo f in Inside(todo.Pop())) try { if (Link(f)) continue; var x = f as FileInfo; if (x == null) todo.Push(f.FullName); else if (before == null || Old(f, before.Value)) { s.Bytes += x.Length; s.Files++; } } catch (Exception) { } } return s;
        }
        public static SetSum Delete(string dir, DateTime before) { if (!Safe(dir)) throw new UnauthorizedAccessException("not the Temp folder"); var s = new SetSum { Dir = dir }; Clear(dir, before, s, 0); return s; }
        static void Clear(string dir, DateTime before, SetSum s, int deep)
        {
            foreach (FileSystemInfo f in Inside(dir)) try
                {
                    if (Link(f)) continue; var x = f as FileInfo; if (x != null) { if (!Old(f, before)) continue; long n = x.Length; x.Delete(); s.Bytes += n; s.Files++; continue; }   // a file in use refuses, and stays
                    bool old = Old(f, before); if (deep < 60) Clear(f.FullName, before, s, deep + 1); if (old && Inside(f.FullName).Length == 0) Directory.Delete(f.FullName, false);
                }
                catch (Exception) { }
        }
        internal static DateTime Limit { get { return DateTime.UtcNow.AddDays(-2); } }
        public static SetSpace Read()
        {
            var o = new SetSpace { Temp = Count(Temp(), Limit, 6000), Downloads = Count(Downloads(), null, 6000) }; var b = new BIN { Size = Marshal.SizeOf(typeof(BIN)) }; if (SHQueryRecycleBin(null, ref b) == 0) o.Bin = new SetSum { Bytes = b.Bytes, Files = (int)Math.Min(int.MaxValue, b.Items) }; return o;
        }
        public static string Say(SetSum s) { string n = s.Files == 0 ? "Empty" : (s.More ? "More than " : "") + SetApp.Size(Math.Max(1, s.Bytes / 1024.0)); return n; }
    }

    class SetPast { public string Title = ""; public DateTime When; public bool Ok; }
    class SetUpdate
    {
        public DateTime? Checked, Installed, Paused; public bool Restart; public List<SetPast> Past = new List<SetPast>();
        static DateTime? Local(object v) { return v is DateTime && ((DateTime)v).Year > 2001 ? DateTime.SpecifyKind((DateTime)v, DateTimeKind.Utc).ToLocalTime() : (DateTime?)null; }
        internal static string Short(string t) { t = System.Text.RegularExpressions.Regex.Replace(t ?? "", "\\s*[-\u2013]?\\s*\\((Version|Versie|Current|Huidig)[^)]*\\)", ""); return t.Trim(); }
        public static SetUpdate Read()
        {
            var o = new SetUpdate { Restart = QuickTools.RestartPending() }; object x = null;
            try { x = Activator.CreateInstance(Type.GetTypeFromProgID("Microsoft.Update.AutoUpdate")); dynamic a = x; o.Checked = Local((object)a.Results.LastSearchSuccessDate); o.Installed = Local((object)a.Results.LastInstallationSuccessDate); } catch (Exception e) { Log.Write("update dates: " + e.Message); } finally { if (x != null) Marshal.ReleaseComObject(x); }
            DateTime until; if (DateTime.TryParse(SetSystem.Now.Get("HKLM\\SOFTWARE\\Microsoft\\WindowsUpdate\\UX\\Settings", "PauseUpdatesExpiryTime") as string, CultureInfo.InvariantCulture, DateTimeStyles.None, out until) && until > DateTime.Now) o.Paused = until;
            dynamic s = Finder(); int n = s.GetTotalHistoryCount();
            if (n > 0) foreach (dynamic h in s.QueryHistory(0, Math.Min(n, 80))) { string t = Short(h.Title as string); int r = (int)h.ResultCode; if (t == "" || r < 2 || o.Past.Exists(q => q.Title == t)) continue; o.Past.Add(new SetPast { Title = t, When = Local((object)h.Date) ?? DateTime.MinValue, Ok = r <= 3 }); if (o.Past.Count >= 24) break; }   // the daily virus lists show once
            return o;
        }
        static dynamic Finder() { dynamic s = Activator.CreateInstance(Type.GetTypeFromProgID("Microsoft.Update.Session")); return s.CreateUpdateSearcher(); }
        public static List<string> Waiting() { dynamic s = Finder(); s.Online = false; var l = new List<string>(); dynamic r = s.Search(Own.Wanted); for (int i = 0; i < r.Updates.Count; i++) l.Add(Short(r.Updates.Item(i).Title as string)); return l; }   // what Windows already knows; nothing goes over the internet
    }

    static class SetShield   // 0 good, 1 not watched, 2 poor, 3 off for a moment, -1 unknown
    {
        [DllImport("wscapi.dll")] static extern int WscGetSecurityProviderHealth(uint what, out int health);
        static int Ask(uint w) { try { int h; return WscGetSecurityProviderHealth(w, out h) == 0 ? h : -1; } catch (Exception) { return -1; } }
        public static int[] Read() { return new[] { Ask(4), Ask(1), Ask(32) }; }   // virus protection, firewall, account control
    }

    class SetMe
    {
        public string Name = "", Login = "", Picture = ""; public bool Admin, Online;
        [DllImport("secur32.dll", CharSet = CharSet.Unicode)] static extern bool GetUserNameEx(int kind, StringBuilder s, ref int n);
        public static SetMe Read()
        {
            var o = new SetMe { Login = Environment.UserName }; int n = 256; var b = new StringBuilder(n); if (GetUserNameEx(3, b, ref n)) o.Name = b.ToString().Trim(); if (o.Name == "") o.Name = Welcome.FirstName();
            using (var id = WindowsIdentity.GetCurrent())
            {
                o.Admin = id.Claims.Any(c => c.Value == "S-1-5-32-544"); o.Online = id.Claims.Any(c => c.Value.StartsWith("S-1-11-96-"));   // also when the rights sleep until Windows asks
                using (var k = SetSystem.Open("HKLM\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\AccountPicture\\Users\\" + id.User.Value)) if (k != null) { string f = (k.GetValue("Image192") ?? k.GetValue("Image96") ?? k.GetValue("Image448")) as string; if (f != null && File.Exists(f)) o.Picture = f; }
            }
            return o;
        }
    }

    class SetLang { public string Name = ""; public IntPtr Id; public bool Now; }
    class SetClock
    {
        public string Zone = "", Display = "", Region = "", Time = "HH:mm", Date = "dd-MM-yyyy"; public int First; public List<SetLang> Boards = new List<SetLang>();
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetLocaleInfoEx(string l, uint what, StringBuilder b, int n);
        [DllImport("user32.dll")] static extern int GetKeyboardLayoutList(int n, IntPtr[] l);
        [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint what, uint a, ref IntPtr p, uint save);
        static string Ask(uint what) { var b = new StringBuilder(200); return GetLocaleInfoEx(null, what, b, 200) > 0 ? b.ToString() : ""; }
        static string Board(IntPtr h)
        {
            long v = h.ToInt64(); int lang = (int)(v & 0xFFFF), dev = (int)(v >> 16 & 0xFFFF); string l = "", text = null; const string root = "HKLM\\SYSTEM\\CurrentControlSet\\Control\\Keyboard Layouts\\"; try { l = CultureInfo.GetCultureInfo(lang).EnglishName; } catch (CultureNotFoundException) { }
            if ((dev & 0xF000) != 0xF000) text = SetSystem.Now.Get(root + dev.ToString("X8"), "Layout Text") as string;
            else using (var k = SetSystem.Open(root.TrimEnd('\\'))) if (k != null) foreach (string n in k.GetSubKeyNames()) using (var s = k.OpenSubKey(n)) if (string.Equals(s.GetValue("Layout Id") as string, (dev & 0xFFF).ToString("X4"), StringComparison.OrdinalIgnoreCase)) { text = s.GetValue("Layout Text") as string; break; }
            return l == "" ? text ?? "Keyboard" : text == null || text == l ? l : l + ", " + text;
        }
        public static SetClock Read()
        {
            var o = new SetClock(); TimeZoneInfo.ClearCachedData(); o.Zone = TimeZoneInfo.Local.DisplayName; o.Display = CultureInfo.CurrentUICulture.EnglishName; try { o.Region = new RegionInfo(Ask(0x5C)).EnglishName; } catch (ArgumentException) { }
            string s = Ask(0x79); if (s != "") o.Time = s; s = Ask(0x1F); if (s != "") o.Date = s; int f; if (int.TryParse(Ask(0x100C), out f)) o.First = f;
            int n = GetKeyboardLayoutList(0, null); var l = new IntPtr[Math.Max(0, n)]; if (n > 0) GetKeyboardLayoutList(n, l); IntPtr now = IntPtr.Zero; SystemParametersInfo(0x59, 0, ref now, 0); foreach (IntPtr h in l) o.Boards.Add(new SetLang { Id = h, Name = Board(h), Now = h == now }); return o;
        }
    }

    // Where the pages get what they show; pictures and tests use made-up answers.
    static class SetMore
    {
        public static Func<List<SetVoice>> Voices = SetMixer.Read; public static Func<string> Format = SetMixer.Format; public static Func<List<SetPrinter>> Printers = SetPrinter.Read; public static Func<SetWall> Wall = SetWall.Read; public static Func<List<string>> Beeps = SetBeeps.Events;
        public static Func<List<string>> Fonts = () => System.Windows.Media.Fonts.SystemFontFamilies.Select(f => f.Source).Where(s => s != "").Distinct().OrderBy(s => s, StringComparer.CurrentCultureIgnoreCase).ToList();
        public static Func<List<SetStore>> Store = SetStore.Read; public static Func<List<SetUsual>> Usual = SetUsual.Read; public static Func<List<SetSender>> Senders = SetSender.Read; public static Func<string, SetGrants> Grants = SetGrants.Read; public static Func<SetSpace> Space = SetClean.Read;
        public static Func<SetUpdate> Update = SetUpdate.Read; public static Func<List<string>> Waiting = SetUpdate.Waiting; public static Func<int[]> Shield = SetShield.Read; public static Func<SetMe> Me = SetMe.Read; public static Func<SetClock> Clock = SetClock.Read;
    }
}

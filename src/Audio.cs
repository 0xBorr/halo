using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Halo
{
    public class AudioDevice
    {
        public string Id = "", Name = "", Detail = "", Full = "", Glyph = "\uE7F5";   // Detail is only filled when two devices would read the same
        public bool Input, Current, Calls;   // Calls: default for communication apps
        internal string Desc = "", Maker = "";
        internal AudioDevice Copy() { return (AudioDevice)MemberwiseClone(); }
    }
    public class AudioLevel { public bool Has, Muted; public double Percent; }

    // Sound devices through Windows Core Audio. All COM work happens on one background thread; public members belong to the UI thread.
    public static class Audio
    {
        #region COM
        [StructLayout(LayoutKind.Sequential)] internal struct PKEY { public Guid Fmt; public int Pid; public PKEY(string g, int p) { Fmt = new Guid(g); Pid = p; } }
        [StructLayout(LayoutKind.Sequential)] struct PROPVAR { public ushort Vt, R1, R2, R3; public IntPtr P, Q; }
        [DllImport("ole32.dll")] static extern int PropVariantClear(ref PROPVAR v);

        [DllImport("ole32.dll")] static extern int CoCreateInstance(ref Guid cls, IntPtr outer, int ctx, ref Guid iid, out IntPtr p);
        [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")] class PolicyClass { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IEnumerator
        {
            [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out ICollection c);
            [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IDevice d);
            [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IDevice d);
            [PreserveSig] int Register(INotify n);
            [PreserveSig] int Unregister(INotify n);
        }
        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ICollection { [PreserveSig] int GetCount(out int n); [PreserveSig] int Item(int i, out IDevice d); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDevice
        {
            [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, out IntPtr o);
            [PreserveSig] int OpenPropertyStore(int access, out IStore s);
            [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
            [PreserveSig] int GetState(out int s);
        }
        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IStore { [PreserveSig] int GetCount(out int n); [PreserveSig] int GetAt(int i, out PKEY k); [PreserveSig] int GetValue(ref PKEY k, out PROPVAR v); }
        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IVolume
        {
            [PreserveSig] int Register(IVolumeNotify n); [PreserveSig] int Unregister(IVolumeNotify n); [PreserveSig] int GetChannelCount(out int n);
            [PreserveSig] int SetDb(float v, ref Guid ctx); [PreserveSig] int SetScalar(float v, ref Guid ctx); [PreserveSig] int GetDb(out float v); [PreserveSig] int GetScalar(out float v);
            [PreserveSig] int SetChannelDb(int c, float v, ref Guid ctx); [PreserveSig] int SetChannel(int c, float v, ref Guid ctx); [PreserveSig] int GetChannelDb(int c, out float v); [PreserveSig] int GetChannel(int c, out float v);
            [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool m, ref Guid ctx); [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m);
        }
        // Undocumented, unchanged since Windows 7: only the 11th method is used.
        [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPolicyConfig
        {
            [PreserveSig] int GetMixFormat(); [PreserveSig] int GetDeviceFormat(); [PreserveSig] int ResetDeviceFormat(); [PreserveSig] int SetDeviceFormat(); [PreserveSig] int GetProcessingPeriod();
            [PreserveSig] int SetProcessingPeriod(); [PreserveSig] int GetShareMode(); [PreserveSig] int SetShareMode(); [PreserveSig] int GetPropertyValue(); [PreserveSig] int SetPropertyValue();
            [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
        }
        [ComImport, Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        internal interface INotify
        {
            [PreserveSig] int OnDeviceStateChanged([MarshalAs(UnmanagedType.LPWStr)] string id, int state);
            [PreserveSig] int OnDeviceAdded([MarshalAs(UnmanagedType.LPWStr)] string id);
            [PreserveSig] int OnDeviceRemoved([MarshalAs(UnmanagedType.LPWStr)] string id);
            [PreserveSig] int OnDefaultDeviceChanged(int flow, int role, [MarshalAs(UnmanagedType.LPWStr)] string id);
            [PreserveSig] int OnPropertyValueChanged([MarshalAs(UnmanagedType.LPWStr)] string id, PKEY key);
        }
        [ComImport, Guid("657804FA-D6AD-4496-8A60-352752AF4F89"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        internal interface IVolumeNotify { [PreserveSig] int OnNotify(IntPtr data); }

        // Windows calls these on its own threads: they only leave a message and return.
        internal class DeviceEvents : INotify
        {
            public int OnDeviceStateChanged(string id, int state) { Ask(true); return 0; }
            public int OnDeviceAdded(string id) { Ask(true); return 0; }
            public int OnDeviceRemoved(string id) { Ask(true); return 0; }
            public int OnDefaultDeviceChanged(int flow, int role, string id) { Ask(true); return 0; }
            public int OnPropertyValueChanged(string id, PKEY key) { if (key.Fmt == NameKey.Fmt && (key.Pid == 2 || key.Pid == 14)) Ask(true); return 0; }
        }
        // Tests only: what Windows would say after a change by Halo itself (mine) or by something else.
        internal static void Pretend(bool mine, double v) { IntPtr d = Marshal.AllocHGlobal(64); try { Marshal.StructureToPtr(mine ? me : Guid.NewGuid(), d, false); Marshal.WriteInt32(d, 16, 0); Marshal.WriteInt32(d, 20, BitConverter.ToInt32(BitConverter.GetBytes((float)(v / 100)), 0)); new VolumeEvents(0).OnNotify(d); } finally { Marshal.FreeHGlobal(d); } }
        internal class VolumeEvents : IVolumeNotify
        {
            readonly int flow; public volatile bool Dead;
            public VolumeEvents(int f) { flow = f; }
            public int OnNotify(IntPtr d)
            {
                try
                {
                    if (Dead || d == IntPtr.Zero) return 0;
                    if ((Guid)Marshal.PtrToStructure(d, typeof(Guid)) == me) return 0;   // our own change is on screen already
                    bool m = Marshal.ReadInt32(d, 16) != 0; double v = BitConverter.ToSingle(BitConverter.GetBytes(Marshal.ReadInt32(d, 20)), 0) * 100; int s = Volatile.Read(ref touched[flow]);
                    ui.BeginInvoke(new Action(delegate
                    {
                        if (Dead) return; if (s != touched[flow]) { Ask(true); return; }
                        AudioLevel old = levels[flow]; levels[flow] = new AudioLevel { Has = true, Percent = v, Muted = m }; Raise(LevelChanged); if (flow == 0 && old.Has && (old.Muted != m || Math.Abs(old.Percent - v) >= 0.5)) Raise(Outside);
                    }));
                }
                catch (Exception e) { Log.Write("audio volume event: " + e.Message); }
                return 0;
            }
        }
        #endregion

        static readonly PKEY NameKey = new PKEY("a45c254e-df1c-4efd-8020-67d146a850e0", 14), DescKey = new PKEY("a45c254e-df1c-4efd-8020-67d146a850e0", 2), MakerKey = new PKEY("026e516e-b814-414b-83cd-856d6fef4822", 2), FormKey = new PKEY("1da5d803-d492-4edd-8c23-e0c0ffee7f0e", 0);
        static Guid me = Guid.NewGuid();
        static Dispatcher ui; static volatile BlockingCollection<Action> work; static volatile bool stopped; static int asked, askedSoon;

        // UI thread
        static List<AudioDevice> outputs = new List<AudioDevice>(), inputs = new List<AudioDevice>(); static readonly AudioLevel[] levels = { new AudioLevel(), new AudioLevel() };
        static readonly int[] touched = new int[2]; static int switched;   // counts user actions, so an older reading never overwrites a newer choice
        // UI + worker, under gate
        static readonly object gate = new object(); static readonly double[] wantVolume = { -1, -1 }; static readonly int[] wantMute = { -1, -1 };
        // worker
        static IEnumerator en; static DeviceEvents events; static readonly IVolume[] ends = new IVolume[2]; static readonly VolumeEvents[] endEvents = new VolumeEvents[2]; static readonly string[] endIds = { "", "" };

        public static event Action Changed;        // devices or defaults changed (UI thread)
        public static event Action LevelChanged;   // volume or mute of a default device changed (UI thread)
        public static event Action Outside;        // the volume of the speakers was changed by something that is not Halo (UI thread)
        public static bool Loaded { get; private set; }
        public static List<AudioDevice> Outputs { get { return outputs; } }
        public static List<AudioDevice> Inputs { get { return inputs; } }
        public static AudioLevel Level(bool input) { return levels[input ? 1 : 0]; }

        // Call once on the UI thread. Safe to call again.
        public static void Start()
        {
            if (work != null || stopped) return; ui = Dispatcher.CurrentDispatcher; work = new BlockingCollection<Action>();
            var t = new Thread(Loop) { IsBackground = true, Name = "Halo audio" }; t.SetApartmentState(ApartmentState.MTA); t.Start(); Ask(false);
        }
        public static void Stop()
        {
            if (work == null || stopped) return; stopped = true;
            var done = new ManualResetEvent(false); try { work.Add(delegate { try { Release(); } finally { done.Set(); } }); work.CompleteAdding(); done.WaitOne(400); } catch (Exception e) { Log.Write("audio stop: " + e.Message); }
        }
        public static void Refresh() { Start(); Ask(false); }

        // Makes a device the master for sound and media, and for calls too unless calls already have a device of their own (as with SteelSeries Sonar).
        public static void SetDefault(string id)
        {
            Start(); if (string.IsNullOrEmpty(id)) return; switched++;
            foreach (List<AudioDevice> l in new[] { outputs, inputs }) if (l.Exists(d => d.Id == id)) { AudioDevice c = l.Find(d => d.Calls); bool apart = c != null && !c.Current; foreach (AudioDevice d in l) { d.Current = d.Id == id; if (!apart) d.Calls = d.Current; } }
            Raise(Changed); Post(delegate { try { Switch(id); } finally { Load(); } });
        }
        public static void SetVolume(bool input, double percent)
        {
            Start(); int f = input ? 1 : 0; AudioLevel l = levels[f]; if (!l.Has) return; l.Percent = Ui.Clamp(percent, 0, 100);
            lock (gate) { wantVolume[f] = l.Percent; if (!input && l.Muted) { l.Muted = false; wantMute[f] = 0; } }   // like Windows: turning the volume unmutes; a muted microphone stays muted until asked
            Interlocked.Increment(ref touched[f]); Post(delegate { Flush(f); }); Raise(LevelChanged);   // counted after the wish is written: Load depends on that order
        }
        public static void SetMute(bool input, bool mute)
        {
            Start(); int f = input ? 1 : 0; AudioLevel l = levels[f]; if (!l.Has) return; l.Muted = mute;
            lock (gate) wantMute[f] = mute ? 1 : 0; Interlocked.Increment(ref touched[f]); Post(delegate { Flush(f); }); Raise(LevelChanged);
        }

        static void Raise(Action a) { if (a != null) try { a(); } catch (Exception e) { Log.Write("audio panel: " + e); } }
        static void Post(Action a) { if (stopped) return; try { work.Add(a); } catch (InvalidOperationException) { } }
        // soon: wait a moment first, because Windows reports one change as a burst of events
        static void Ask(bool soon)
        {
            if (soon) { if (Interlocked.Exchange(ref askedSoon, 1) == 0) Post(delegate { Thread.Sleep(40); Interlocked.Exchange(ref askedSoon, 0); Load(); }); }
            else if (Interlocked.Exchange(ref asked, 1) == 0) Post(delegate { Interlocked.Exchange(ref asked, 0); Load(); });
        }

        #region worker thread
        static void Loop()
        {
            foreach (Action a in work.GetConsumingEnumerable())
                try { a(); } catch (Exception e) { Log.Write("audio: " + e.Message); try { Release(); } catch (Exception x) { Log.Write("audio release: " + x.Message); } }
        }
        static void Free(object o) { if (o != null && Marshal.IsComObject(o)) Marshal.ReleaseComObject(o); }
        static void Need(int hr, string what) { if (hr < 0) throw new Exception(what + " failed (0x" + hr.ToString("X8") + ")"); }
        static void Release()
        {
            Bind(0, null); Bind(1, null);
            if (en != null) { IEnumerator x = en; en = null; try { if (events != null) x.Unregister(events); } finally { Free(x); } }
        }
        internal static string DefaultId(int flow, int role)
        {
            IDevice d = null; try { string id; return en.GetDefaultAudioEndpoint(flow, role, out d) < 0 || d == null || d.GetId(out id) < 0 ? "" : id ?? ""; } finally { Free(d); }
        }
        // Windows hands out one shared enumerator. A private wrapper is essential: with a normal one, "new Enumerator()" in Volume would get ours back, fail to cast it and report volume 0.
        static object Own(IntPtr p) { try { return Marshal.GetUniqueObjectForIUnknown(p); } finally { Marshal.Release(p); } }
        internal static void Open()
        {
            if (en != null) return; Guid cls = new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"), iid = typeof(IEnumerator).GUID; IntPtr p; Need(CoCreateInstance(ref cls, IntPtr.Zero, 1, ref iid, out p), "device enumerator");
            var x = (IEnumerator)Own(p); en = x; if (events == null) events = new DeviceEvents(); Need(x.Register(events), "device events");
        }

        static object Read(IStore s, PKEY k)
        {
            PROPVAR v; if (s.GetValue(ref k, out v) < 0) return null;
            try { return v.Vt == 31 ? Marshal.PtrToStringUni(v.P) : v.Vt == 19 ? (object)(int)(v.P.ToInt64() & 0xFFFFFFFF) : null; } finally { PropVariantClear(ref v); }
        }
        static List<AudioDevice> List(int flow)
        {
            var l = new List<AudioDevice>(); ICollection c = null; string now = DefaultId(flow, 1), calls = DefaultId(flow, 2);
            try
            {
                Need(en.EnumAudioEndpoints(flow, 1, out c), "device list"); int n; Need(c.GetCount(out n), "device count");
                for (int i = 0; i < n; i++)
                {
                    IDevice d = null; IStore s = null;
                    try
                    {
                        string id; if (c.Item(i, out d) < 0 || d.GetId(out id) < 0 || id == null) continue;   // it was unplugged just now
                        var a = new AudioDevice { Id = id, Input = flow == 1, Current = id == now, Calls = id == calls }; object form = null;
                        if (d.OpenPropertyStore(0, out s) >= 0) { a.Full = Read(s, NameKey) as string ?? ""; a.Desc = Read(s, DescKey) as string ?? ""; a.Maker = Read(s, MakerKey) as string ?? ""; form = Read(s, FormKey); }
                        a.Glyph = Glyph(form is int ? (int)form : 10, flow == 1, a.Full); l.Add(a);
                    }
                    finally { Free(s); Free(d); }
                }
            }
            finally { Free(c); }
            Tidy(l); return l;
        }
        // Keeps the volume control of the current default device at hand, and hears about changes made elsewhere.
        static void Bind(int f, string id)
        {
            if (id != null && ends[f] != null && endIds[f] == id) { float t; if (ends[f].GetScalar(out t) >= 0) return; }   // still fine
            if (ends[f] != null) { IVolume old = ends[f]; ends[f] = null; endIds[f] = ""; endEvents[f].Dead = true; try { old.Unregister(endEvents[f]); } finally { Free(old); } }
            if (string.IsNullOrEmpty(id)) return;
            IDevice d = null;
            try
            {
                IntPtr o; Guid g = typeof(IVolume).GUID; if (en.GetDevice(id, out d) < 0 || d == null) return;
                int hr = d.Activate(ref g, 23, IntPtr.Zero, out o); if (hr < 0 || o == IntPtr.Zero) { Log.Write("audio: no volume control for this device (0x" + hr.ToString("X8") + ")"); return; }
                ends[f] = (IVolume)Own(o); endIds[f] = id; endEvents[f] = new VolumeEvents(f); ends[f].Register(endEvents[f]);
            }
            finally { Free(d); }
        }
        static AudioLevel ReadLevel(int f)
        {
            float v; bool m; if (ends[f] == null || ends[f].GetScalar(out v) < 0) return new AudioLevel(); if (ends[f].GetMute(out m) < 0) m = false;
            return new AudioLevel { Has = true, Percent = v * 100, Muted = m };
        }
        static void Load()
        {
            int sw = Volatile.Read(ref switched), t0 = Volatile.Read(ref touched[0]), t1 = Volatile.Read(ref touched[1]);
            Open(); List<AudioDevice> o = List(0), i = List(1); Bind(0, DefaultId(0, 1)); Bind(1, DefaultId(1, 1)); Send(0); Send(1);   // waiting slider changes go first, or an old value would be read back
            AudioLevel a = ReadLevel(0), b = ReadLevel(1);
            ui.BeginInvoke(new Action(delegate
            {
                if (sw != switched) return;   // the user picked another device meanwhile; that switch brings its own reading
                bool again = false; if (t0 != touched[0]) { a = levels[0]; again = true; } if (t1 != touched[1]) { b = levels[1]; again = true; }
                Apply(o, i, a, b); if (again) Ask(true);
            }));
        }
        static void Flush(int f) { if (!Send(f)) Load(); }
        static bool Send(int f)
        {
            double v; int m; lock (gate) { v = wantVolume[f]; m = wantMute[f]; wantVolume[f] = -1; wantMute[f] = -1; }   // only the newest value counts while dragging
            if (v < 0 && m < 0) return true; if (ends[f] == null) return false;
            int a = v >= 0 ? ends[f].SetScalar((float)(v / 100), ref me) : 0, b = m >= 0 ? ends[f].SetMute(m == 1, ref me) : 0;
            if (a >= 0 && b >= 0) return true; Log.Write("audio: volume not accepted (0x" + (a < 0 ? a : b).ToString("X8") + ")"); return false;
        }
        internal static int SetRole(string id, int role)
        {
            object p = new PolicyClass(); try { int hr = ((IPolicyConfig)p).SetDefaultEndpoint(id, role); if (hr < 0) Log.Write("audio: could not make device the default for role " + role + " (0x" + hr.ToString("X8") + ")"); return hr; } finally { Free(p); }
        }
        // Returns true when Windows confirms the device for its roles: console, multimedia and, unless it is separate, communications.
        internal static bool Switch(string id)
        {
            Open(); int flow = id.StartsWith("{0.0.1.") ? 1 : 0; bool apart = DefaultId(flow, 0) != DefaultId(flow, 2);
            bool ok = true; for (int role = 0; role < (apart ? 2 : 3); role++) if (SetRole(id, role) < 0) ok = false; if (!ok) return false;
            for (int n = 0; n < 12; n++) { if (DefaultId(flow, 0) == id && DefaultId(flow, 1) == id && (apart || DefaultId(flow, 2) == id)) return true; Thread.Sleep(25); }
            Log.Write("audio: Windows did not confirm the new default device"); return false;
        }
        #endregion

        internal static void Apply(List<AudioDevice> o, List<AudioDevice> i, AudioLevel a, AudioLevel b) { outputs = o; inputs = i; levels[0] = a; levels[1] = b; Loaded = true; Raise(Changed); Raise(LevelChanged); }

        #region names
        static string Glyph(int form, bool input, string name)
        {
            switch (form)
            {
                case 0: return "\uE968"; case 3: return "\uE7F6"; case 5: return "\uE95B"; case 6: return "\uE717"; case 9: return "\uE7F4";
            }
            string n = name.ToLowerInvariant(); if (n.Contains("headset")) return "\uE95B"; if (n.Contains("headphone") || n.Contains("earbud") || n.Contains("airpods") || n.Contains("buds")) return "\uE7F6"; if (n.Contains("webcam") || n.Contains("camera")) return "\uE960";
            return input ? "\uE720" : "\uE7F5";
        }
        static readonly Regex plainDesc = new Regex(@"^(\d+- ?)?(speakers?|headphones?|headset|headset earphone|earphones?|headset microphone|microphone|mic|microphone array|line|line in|line out|digital audio( \(.*\))?|digital output|luidsprekers?|hoofdtelefoon|koptelefoon|oortelefoon|hoofdtelefoon met microfoon|microfoon|microfoonmatrix|lijningang|digitale audio( \(.*\))?)$", RegexOptions.IgnoreCase);
        static readonly Regex plainMaker = new Regex(@"^(realtek|nvidia|amd|intel|high definition audio|usb audio|usb-audio|generic|conexant|via |hd audio|idt )", RegexOptions.IgnoreCase);
        static string Wash(string s) { return Regex.Replace(Regex.Replace(Regex.Replace(s ?? "", @"\((R|TM|C)\)|\u00AE|\u2122", "", RegexOptions.IgnoreCase), @"^\d+- ?", ""), @"\s+", " ").Trim(); }
        static string Numbered(AudioDevice d) { var m = Regex.Match(d.Maker, @"^(\d+)- ?"); string w = Wash(d.Maker), n = m.Success ? m.Groups[1].Value : ""; return n == "" ? w : w == d.Name ? n : w + " " + n; }   // Windows numbers equal devices: "2- Yeti Nano"
        // "Speakers (2- Arctis Nova 7)" -> "Arctis Nova 7"; "Speakers (Realtek(R) Audio)" -> "Speakers"; a name the user chose stays. Equal names get the part that differs.
        internal static void Tidy(List<AudioDevice> l)
        {
            foreach (AudioDevice d in l)
            {
                string a = Wash(d.Desc), m = Wash(d.Maker); if (a == "") a = Wash(d.Full); if (a == "") a = d.Input ? "Microphone" : "Speakers";
                bool product = plainDesc.IsMatch(a) && m != "" && !plainMaker.IsMatch(m); d.Name = product ? Regex.Replace(m, @"( hands-free( ag)?( audio)?| stereo)$", "", RegexOptions.IgnoreCase) : a; d.Detail = "";
            }
            foreach (var g in l.GroupBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase).Where(g => g.Count() > 1).ToList())
            {
                var same = g.ToList(); Func<AudioDevice, string>[] ways = { d => Wash(d.Desc), d => Wash(d.Maker), Numbered, d => d.Full }; bool done = false;
                foreach (var way in ways)
                {
                    var t = same.Select(way).ToList(); if (t.Any(string.IsNullOrEmpty) || t.Distinct().Count() < same.Count) continue;
                    for (int i = 0; i < same.Count; i++) if (!string.Equals(t[i], same[i].Name, StringComparison.CurrentCultureIgnoreCase)) same[i].Detail = t[i]; done = true; break;
                }
                if (!done) for (int i = 0; i < same.Count; i++) same[i].Detail = (i + 1).ToString();
            }
        }
        #endregion
    }

    public static class AudioPanel
    {
        const double W = 350, Inner = W - 26 - 24, RowH = 40;   // Inner: panel minus its own and the card's padding

        static void Fade(SolidColorBrush b, byte alpha, int ms) { b.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(Color.FromArgb(alpha, 255, 255, 255), Ui.Ms(ms))); }
        internal static SolidColorBrush Hovering(Border b, byte idle, byte over)
        {
            var bg = new SolidColorBrush(Color.FromArgb(idle, 255, 255, 255)); b.Background = bg; b.MouseEnter += delegate { Fade(bg, over, 110); }; b.MouseLeave += delegate { Fade(bg, idle, 190); }; return bg;
        }

        // Slider with a mute button in front and the value behind it.
        class Fader
        {
            const double Thick = 6;
            const double H = 14, Side = 32, Label = 48; readonly double w = Inner - Side - 8 - Label; readonly bool input; readonly TextBlock mic, text; readonly Glyph sound; readonly Border mute; readonly Grid fill; readonly Grid track; double wheel; bool drag;
            public readonly FrameworkElement View;
            public Fader(bool inp)
            {
                input = inp; if (inp) mic = Ui.I("", 16); else sound = new Glyph("vol2", 17); mute = new Border { Width = Side, Height = Side, CornerRadius = new CornerRadius(8), Child = inp ? (UIElement)mic : sound }; Hovering(mute, 1, 38);
                mute.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Audio.SetMute(input, !Audio.Level(input).Muted); };
                fill = new Grid { Height = H, Width = H, HorizontalAlignment = HorizontalAlignment.Left }; fill.Children.Add(new Border { Height = Thick, CornerRadius = new CornerRadius(Thick / 2), Background = Ui.AccentB });   // the filled part, with the knob at its end
                fill.Children.Add(new System.Windows.Shapes.Ellipse { Width = H, Height = H, Fill = Brushes.White, HorizontalAlignment = HorizontalAlignment.Right });
                track = new Grid { Width = w, Height = Side, Background = Ui.Clear, Margin = new Thickness(8, 0, 0, 0) }; var groove = new Border { Height = Thick, CornerRadius = new CornerRadius(Thick / 2) }; var gb = new SolidColorBrush(Color.FromArgb(38, 255, 255, 255)); groove.Background = gb; track.Children.Add(groove); track.Children.Add(fill);
                track.MouseEnter += delegate { Fade(gb, 58, 110); }; track.MouseLeave += delegate { Fade(gb, 38, 190); };
                text = Ui.T("", 13, null, true); text.Width = Label; text.TextAlignment = TextAlignment.Right;
                track.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; if (!Audio.Level(input).Has) return; drag = track.CaptureMouse(); To(e, true); };
                track.MouseMove += delegate(object s, MouseEventArgs e) { if (drag) To(e, false); };
                track.MouseLeftButtonUp += delegate { track.ReleaseMouseCapture(); }; track.LostMouseCapture += delegate { drag = false; Draw(true); };
                var row = Ui.Row(mute, track, text); row.Background = Ui.Clear; View = row;
                row.MouseWheel += delegate(object s, MouseWheelEventArgs e)
                {
                    e.Handled = true; AudioLevel l = Audio.Level(input); if (!l.Has || drag) return; wheel += e.Delta; int n = (int)(wheel / 120); if (n == 0) return; wheel -= n * 120;   // touchpads send small steps
                    Audio.SetVolume(input, Math.Round(l.Percent) + 2 * n); Draw(true);
                };
                Draw(false);
            }
            void To(MouseEventArgs e, bool smooth) { Audio.SetVolume(input, Math.Round(100 * Ui.Clamp((e.GetPosition(track).X - H / 2) / (w - H), 0, 1))); Paint(smooth); }
            public void Draw(bool smooth) { if (!drag) Paint(smooth); }   // while dragging the hand leads
            void Paint(bool smooth)
            {
                AudioLevel l = Audio.Level(input); double p = Ui.Clamp(l.Percent, 0, 100), to = H + (w - H) * p / 100, dim = !l.Has ? 0 : l.Muted ? 0.35 : 1;
                if (smooth) { fill.BeginAnimation(FrameworkElement.WidthProperty, Ui.Ease(to, 180)); fill.BeginAnimation(UIElement.OpacityProperty, Ui.Ease(dim, 180)); }
                else { fill.BeginAnimation(FrameworkElement.WidthProperty, null); fill.Width = to; fill.BeginAnimation(UIElement.OpacityProperty, null); fill.Opacity = dim; }
                int r = (int)Math.Round(p); if (input) { string g = l.Muted ? "\uF781" : "\uE720"; if (mic.Text != g) mic.Text = g; } else sound.Kind = Glyph.Sound(p, l.Muted); string t = !l.Has ? "\u2013" : l.Muted ? "Muted" : r + "%"; if (text.Text != t) text.Text = t; text.Foreground = l.Muted || !l.Has ? Ui.Dim : Ui.White;
                mute.Opacity = l.Has ? 1 : 0.5; mute.ToolTip = l.Muted ? "Unmute" : "Mute";
            }
        }

        // Scrolls softly and shows a thin bar only when there is more than fits.
        internal class SoftScroll : Grid
        {
            static readonly DependencyProperty Pos = DependencyProperty.Register("Pos", typeof(double), typeof(SoftScroll), new PropertyMetadata(0.0, delegate(DependencyObject o, DependencyPropertyChangedEventArgs e) { ((SoftScroll)o).view.ScrollToVerticalOffset((double)e.NewValue); }));
            readonly ScrollViewer view; readonly Border thumb; double target, full;
            public SoftScroll(UIElement c)
            {
                view = new ScrollViewer { Content = c, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
                thumb = new Border { Width = 3, CornerRadius = new CornerRadius(1.5), Background = Ui.B(90, 255, 255, 255), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, -8, 0), IsHitTestVisible = false, Visibility = Visibility.Collapsed, RenderTransform = new TranslateTransform() };
                Children.Add(view); Children.Add(thumb);
                view.ScrollChanged += delegate
                {
                    bool more = view.ScrollableHeight > 0.5; thumb.Visibility = more ? Visibility.Visible : Visibility.Collapsed; if (!more) { view.OpacityMask = null; return; }
                    double h = view.ViewportHeight; thumb.Height = Math.Max(24, h * h / view.ExtentHeight); ((TranslateTransform)thumb.RenderTransform).Y = (h - thumb.Height) * view.VerticalOffset / view.ScrollableHeight;
                    double soft = 14 / h; byte top = (byte)(255 * (1 - Ui.Clamp(view.VerticalOffset / 14, 0, 1))), low = (byte)(255 * (1 - Ui.Clamp((view.ScrollableHeight - view.VerticalOffset) / 14, 0, 1)));   // rows melt away at an edge that hides more
                    var mask = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) }; foreach (var g in new[] { new GradientStop(Color.FromArgb(top, 0, 0, 0), 0), new GradientStop(Colors.Black, soft), new GradientStop(Colors.Black, 1 - soft), new GradientStop(Color.FromArgb(low, 0, 0, 0), 1) }) mask.GradientStops.Add(g); mask.Freeze(); view.OpacityMask = mask;
                };
                view.PreviewMouseWheel += delegate(object s, MouseWheelEventArgs e) { e.Handled = true; if (view.ScrollableHeight > 0.5) Go(target - e.Delta / 120.0 * RowH, true); };
            }
            public void Fit(double content, double most) { full = content; view.MaxHeight = Math.Min(content, most); Go(target, false); }
            public void Go(double y, bool smooth)
            {
                target = Ui.Clamp(y, 0, Math.Max(0, full - view.MaxHeight));
                if (smooth) BeginAnimation(Pos, Ui.Ease(target, 220)); else { BeginAnimation(Pos, null); SetValue(Pos, target); view.ScrollToVerticalOffset(target); }
            }
            public void Reveal(double y, bool smooth) { double end = y + RowH - view.MaxHeight; if (y < target || end > target) Go(!smooth ? y + RowH / 2 - view.MaxHeight / 2 : y < target ? y : end, smooth); }
        }

        class Playing
        {
            readonly TextBlock title = Ui.T("", 13.5, null, true), artist = Ui.T("", 12, Ui.Dim, false), play = Ui.I("", 17), note = Ui.I("\uE8D6", 22); readonly Border pic; ImageSource art;
            public readonly Border View;
            public Playing()
            {
                pic = new Border { Width = 64, Height = 64, CornerRadius = new CornerRadius(8), Background = Ui.Hover, Child = note }; var text = Ui.Col(title, artist, Ui.Row(Key(Ui.I("\uE892", 13), "prev", "Previous"), Key(play, "play", "Play or pause"), Key(Ui.I("\uE893", 13), "next", "Next")).At(-9, 3, 0, 0)).At(12, 0, 0, 0);
                text.VerticalAlignment = VerticalAlignment.Center; var d = new DockPanel(); DockPanel.SetDock(pic, System.Windows.Controls.Dock.Left); d.Children.Add(pic); d.Children.Add(text); View = Ui.Card(d); Draw();
            }
            static Border Key(TextBlock g, string act, string tip) { var b = Ui.Button(g, delegate { Media.Do(act); }, tip); b.Width = 36; b.Height = 28; b.Margin = new Thickness(0, 0, 4, 0); return b; }
            public bool Draw()   // true when the card appeared or went away
            {
                Track n = Media.Now; var v = n == null ? Visibility.Collapsed : Visibility.Visible; bool moved = v != View.Visibility; View.Visibility = v; if (n == null) return moved;
                title.Text = n.Title; artist.Text = n.Artist; artist.Visibility = n.Artist == "" ? Visibility.Collapsed : Visibility.Visible; play.Text = n.Playing ? "\uE769" : "\uE768";
                if (n.Art != art) { art = n.Art; pic.Child = art == null ? note : null; pic.Background = art == null ? Ui.Hover : new ImageBrush(art) { Stretch = Stretch.UniformToFill }; } return moved;
            }
        }

        internal static FrameworkElement Head(string s) { return Ui.T(s, 12, Ui.Dim, true).At(6, 0, 0, 4); }

        public static void Toggle(Bar b, int anchorX)
        {
            if (!Flyout.Toggle("audio")) return; Audio.Start();
            if (App.Preview) for (int i = 0; i < 60 && !Audio.Loaded; i++) { Dispatcher.CurrentDispatcher.Invoke(new Action(delegate { }), DispatcherPriority.ApplicationIdle); Thread.Sleep(25); } else Audio.Refresh();
            double free = b.Room / b.M.Scale - 16 - 26 - 96 - 2 * 98 - 40 - 64 - 36 - 2.5 * MixerCard.RowH, each = Ui.Clamp(Math.Floor(free / RowH - 0.5) + 0.5, 2.5, 6.5) * RowH;   // the longest an open list gets; half a row peeks out, so it is clear that it scrolls
            MixerFold apps = null; Action fit = null; var song = new Playing(); var outBar = new Fader(false); var inBar = new Fader(true); Flyout f = null; fit = delegate { if (f != null) f.Refit(); }; var outList = new DevicePick(false, each, fit); var inList = new DevicePick(true, each, fit); outList.Opened = () => inList.Open(false); inList.Opened = () => outList.Open(false);   // one open at a time
            apps = new MixerFold(Math.Max(4.5, Math.Floor((b.Room / b.M.Scale - 470) / MixerCard.RowH)) * MixerCard.RowH, fit);   // only a very low screen, or a great many apps, still has to scroll
            var go = new DockPanel(); var arrow = Ui.I("\uE76C", 10); arrow.Foreground = Ui.Dim; DockPanel.SetDock(arrow, System.Windows.Controls.Dock.Right); go.Children.Add(arrow); go.Children.Add(Ui.T("Sound settings", 13, Ui.Dim, false));
            var foot = Ui.Button(go, delegate { f.Shut(); SettingsHub.Open("sound"); }, null); foot.Padding = new Thickness(16, 7, 14, 8);
            var outCard = Ui.Card(Ui.Col(outBar.View, outList.View.At(0, 4, 0, 0))); var inCard = Ui.Card(Ui.Col(inBar.View, inList.View.At(0, 4, 0, 0))); foreach (FrameworkElement e in new FrameworkElement[] { song.View, outCard, inCard, apps }) e.Margin = new Thickness(0);
            var host = new PanelHost(PanelParts.Audio, () => Config.Now.Panels.Audio, t => Config.Now.Panels.Audio = t, (bit, size) => { FrameworkElement e = bit.Id == "song" ? song.View : bit.Id == "out" ? outCard : bit.Id == "mic" ? inCard : (FrameworkElement)apps; var old = e.Parent as Panel; if (old != null) old.Children.Remove(e); return e; }, fit); var foots = new DockPanel { Margin = new Thickness(0, 6, 0, 0) }; var pen = host.Pencil(null); DockPanel.SetDock(pen, System.Windows.Controls.Dock.Right); foots.Children.Add(pen); foots.Children.Add(foot); var body = Ui.Col(host, foots);
            Action devices = delegate { bool x = outList.Draw(true), y = inList.Draw(true); if (x || y) f.Refit(); }, level = delegate { outBar.Draw(true); inBar.Draw(true); }, media = delegate { if (song.Draw()) f.Refit(); };
            f = new Flyout(b.M, "audio", body, W); bool off = false; Action end = delegate { if (off) return; off = true; apps.End(); Audio.Changed -= devices; Audio.LevelChanged -= level; Media.Changed -= media; };
            if (!App.Preview) { Audio.Changed += devices; Audio.LevelChanged += level; Media.Changed += media; apps.Begin(); body.Unloaded += delegate { end(); }; f.Closed += delegate { end(); }; }
            if (PanelParts.EditNext) host.Edit(true); f.Drop(anchorX, b.Under, true);
        }
    }
}

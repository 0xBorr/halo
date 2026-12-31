using System; using System.Collections.Generic; using System.Linq; using System.Runtime.InteropServices; using System.Text.RegularExpressions; using System.Threading; using System.Threading.Tasks; using System.Windows; using System.Windows.Controls; using System.Windows.Threading;
using global::Windows.Devices.Bluetooth;
namespace Halo
{
    // Connecting and disconnecting a paired Bluetooth device. Headphones and speakers: the same request that Windows' own Connect button sends to the sound driver. Small devices: asking for their services wakes the link.
    static class BlueLink
    {
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator { }
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IEnum { [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out ICol c); [PreserveSig] int Default(int flow, int role, out IDev d); [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IDev d); }
        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ICol { [PreserveSig] int GetCount(out int n); [PreserveSig] int Item(int i, out IDev d); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDev { [PreserveSig] int Activate(ref Guid g, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); [PreserveSig] int OpenPropertyStore(int how, out IStore s); [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id); [PreserveSig] int GetState(out int s); }
        [StructLayout(LayoutKind.Sequential, Pack = 4)] struct KEY { public Guid F; public int Id; }
        [StructLayout(LayoutKind.Explicit, Size = 24)] struct VAR { [FieldOffset(0)] public short T; [FieldOffset(8)] public IntPtr P; }
        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IStore { [PreserveSig] int GetCount(out int n); [PreserveSig] int GetAt(int i, out KEY k); [PreserveSig] int GetValue(ref KEY k, out VAR v); }
        [ComImport, Guid("2A07407E-6497-4A18-9787-32F79BD0D98F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ITopology { [PreserveSig] int GetConnectorCount(out int n); [PreserveSig] int GetConnector(int i, out IConnector c); }
        [ComImport, Guid("9C2C4058-23F5-41DE-877A-DF3AF236A09E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IConnector { [PreserveSig] int GetKind(out int t); [PreserveSig] int GetDataFlow(out int f); [PreserveSig] int ConnectTo(IConnector c); [PreserveSig] int Disconnect(); [PreserveSig] int IsConnected(out int b); [PreserveSig] int GetConnectedTo(out IConnector c); [PreserveSig] int GetConnectorIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string s); [PreserveSig] int GetDeviceIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string s); }
        [StructLayout(LayoutKind.Sequential)] struct PROP { public Guid Set; public int Id, Flags; }
        [ComImport, Guid("28F54685-06FD-11D2-B27A-00A0C9223196"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IKs { [PreserveSig] int KsProperty(ref PROP p, int size, IntPtr data, int len, out int got); }
        [DllImport("ole32.dll")] static extern int PropVariantClear(ref VAR v);
        static void Free(params object[] l) { foreach (object o in l) if (o != null && Marshal.IsComObject(o)) Marshal.ReleaseComObject(o); }

        // The twelve digits by which a device is known, out of any of the names Windows gives it.
        internal static string Address(string id) { Match m = Regex.Match(id ?? "", "([0-9a-fA-F]{2}(:[0-9a-fA-F]{2}){5})\\s*$"); return m.Success ? m.Groups[1].Value.Replace(":", "").ToUpperInvariant() : ""; }
        internal static bool Belongs(string driver, string shown, string address, string name) { if (string.IsNullOrEmpty(driver) || driver.IndexOf("bth", StringComparison.OrdinalIgnoreCase) < 0) return false; if (address != "" && driver.IndexOf(address, StringComparison.OrdinalIgnoreCase) >= 0) return true; return !string.IsNullOrEmpty(name) && (shown ?? "").IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0; }
        static string Shown(IDev d) { IStore s = null; try { if (d.OpenPropertyStore(0, out s) != 0 || s == null) return ""; var k = new KEY { F = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), Id = 14 }; VAR v; if (s.GetValue(ref k, out v) != 0) return ""; string t = v.T == 31 && v.P != IntPtr.Zero ? Marshal.PtrToStringUni(v.P) : ""; PropVariantClear(ref v); return t; } finally { Free(s); } }
        // How many sound parts of the device took the request.
        internal static int Count(BlueSeen b) { return Sound(Address(b.Id), b.Name, true, true); }   // only looks, asks for nothing
        static int Sound(string address, string name, bool on, bool look = false)
        {
            int took = 0; var done = new HashSet<string>(); object e = null; ICol all = null; try
            {
                e = new Enumerator(); if (((IEnum)e).EnumAudioEndpoints(2, 15, out all) != 0) return 0; int n; all.GetCount(out n);
                for (int i = 0; i < n; i++)
                {
                    IDev d = null, x = null; object t = null, k = null; IConnector c = null; try
                    {
                        if (all.Item(i, out d) != 0) continue; Guid g = typeof(ITopology).GUID; if (d.Activate(ref g, 23, IntPtr.Zero, out t) != 0) continue; if (((ITopology)t).GetConnector(0, out c) != 0) continue; string id; if (c.GetDeviceIdConnectedTo(out id) != 0 || !Belongs(id, Shown(d), address, name) || !done.Add(id)) continue;
                        if (((IEnum)e).GetDevice(id, out x) != 0) continue; g = typeof(IKs).GUID; if (x.Activate(ref g, 23, IntPtr.Zero, out k) != 0) continue; var p = new PROP { Set = new Guid("7FA06C40-B8F6-4C7E-8556-E8C33A12E54D"), Id = on ? 0 : 1, Flags = 1 }; int got; if (look) { took++; continue; } if (((IKs)k).KsProperty(ref p, Marshal.SizeOf(typeof(PROP)), IntPtr.Zero, 0, out got) >= 0) took++;
                    }
                    finally { Free(k, x, c, t, d); }
                }
            }
            finally { Free(all, e); } return took;
        }
        static bool Small(BlueSeen b) { return (b.Id ?? "").StartsWith("BluetoothLE#", StringComparison.OrdinalIgnoreCase); }
        static bool Linked(BlueSeen b)
        {
            if (Small(b)) { var l = Blue.Get(BluetoothLEDevice.FromIdAsync(b.Id), 5000); if (l == null) return false; try { return l.ConnectionStatus == BluetoothConnectionStatus.Connected; } finally { l.Dispose(); } }
            var d = Blue.Get(BluetoothDevice.FromIdAsync(b.Id), 5000); if (d == null) return false; try { return d.ConnectionStatus == BluetoothConnectionStatus.Connected; } finally { d.Dispose(); }
        }
        // null: done. Else what to do. Slow, never on the UI thread.
        public static string Set(BlueSeen b, bool on)
        {
            if (App.Preview || b == null) return "It did not work."; int took = 0; try { took = Sound(Address(b.Id), b.Name, on); } catch (Exception e) { Log.Write("bluetooth, sound: " + e.Message); }
            if (took == 0 && Small(b) && on) { BluetoothLEDevice l = null; try { l = Blue.Get(BluetoothLEDevice.FromIdAsync(b.Id), 6000); if (l != null) { Blue.Get(l.GetGattServicesAsync(BluetoothCacheMode.Uncached), 12000); took = 1; } } catch (Exception e) { Log.Write("bluetooth, waking: " + e.GetBaseException().Message); } finally { if (l != null) l.Dispose(); } }
            if (took == 0) return on ? "Switch it on, or press a button on it. A mouse, keyboard or controller connects from its own side." : "Switch it off on the device itself. Halo can only disconnect devices with sound.";
            for (int i = 0; i < 20; i++) { try { if (Linked(b) == on) return null; } catch (Exception) { } Thread.Sleep(400); } return on ? "It did not answer. Is it on, close by, and not connected to your phone?" : "It stayed connected.";
        }

        public static void Checks(Dictionary<string, Action> all)
        {
            all["blue-check"] = delegate
            {
                bool ok = Address("Bluetooth#Bluetooth00:1a:7d:da:71:13-ac:80:0a:12:34:56") == "AC800A123456" && Address("BluetoothLE#BluetoothLE00:1a:7d:da:71:13-ff:80:0a:12:34:5b") == "FF800A12345B" && Address("x") == "" && Belongs("{2}.\\\\?\\bthenum#{0000110b}_vid#7&1&0&AC800A123456_C00000000#{x}", "", "AC800A123456", "Buds") && Belongs("{2}.\\\\?\\bthhfenum#bthhfpaudio#8&1", "Headset (Buds)", "AC800A123456", "Buds") && !Belongs("{2}.\\\\?\\hdaudio#func_01", "Headset (Buds)", "AC800A123456", "Buds") && !Belongs("{2}.\\\\?\\bthenum#x&0&111111111111_C0", "Speaker (Other)", "AC800A123456", "Buds");
                System.IO.File.WriteAllText(System.IO.Path.Combine(App.outDir, "blue-check.txt"), ok && BlueAsk.Sizes() ? "ALL PASSED" : "FAILED");
            };
        }
    }

    // A device in the room that asks to be paired, or to be paired again after it forgot this PC. Windows hands the question to whoever signs up for it.
    static class BlueAsk
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct INFO { public int Size; public ulong Address; public uint Class; public int Connected, Remembered, Authenticated; public long S1, S2, U1, U2; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 248)] public string Name; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct ASK { public INFO Device; public int Method, Io, Needs; public uint Number; }
        [StructLayout(LayoutKind.Explicit, Size = 48)] struct ANSWER { [FieldOffset(0)] public ulong Address; [FieldOffset(8)] public int Method; [FieldOffset(12)] public uint Number; [FieldOffset(44)] public byte No; }
        delegate bool Heard(IntPtr p, IntPtr a);
        [DllImport("bthprops.cpl", CharSet = CharSet.Unicode)] static extern int BluetoothRegisterForAuthenticationEx(IntPtr device, out IntPtr reg, Heard f, IntPtr p); [DllImport("bthprops.cpl")] static extern bool BluetoothUnregisterAuthentication(IntPtr reg); [DllImport("bthprops.cpl")] static extern int BluetoothSendAuthenticationResponseEx(IntPtr radio, ref ANSWER a);
        static readonly Heard heard = Ask; static IntPtr reg; static Dispatcher ui; static Card open; internal static volatile bool Mine;   // Mine: Halo's own page is pairing, and answers there
        internal static bool Sizes() { return Marshal.SizeOf(typeof(INFO)) == 560 && Marshal.SizeOf(typeof(ASK)) == 576 && Marshal.SizeOf(typeof(ANSWER)) == 48; }
        public static void Begin() { if (App.Preview || reg != IntPtr.Zero) return; ui = Dispatcher.CurrentDispatcher; Task.Run(delegate { try { int r = BluetoothRegisterForAuthenticationEx(IntPtr.Zero, out reg, heard, IntPtr.Zero); if (r != 0) Log.Write("bluetooth questions: " + r); } catch (Exception e) { Log.Write("bluetooth questions: " + e.Message); } }); }
        public static void End() { IntPtr r = reg; reg = IntPtr.Zero; if (r != IntPtr.Zero) try { BluetoothUnregisterAuthentication(r); } catch (Exception) { } }
        static bool Ask(IntPtr p, IntPtr param)
        {
            try
            {
                if (Mine || App.Leaving) return false; var a = (ASK)Marshal.PtrToStructure(p, typeof(ASK)); if (a.Method != 3 && a.Method != 4) return false;   // 3: the same number on both, 4: a number to type there. An old PIN has to be typed, and that is Windows' own question
                string name = string.IsNullOrEmpty(a.Device.Name) ? "A Bluetooth device" : a.Device.Name; ulong at = a.Device.Address; int how = a.Method; uint number = a.Number; ui.BeginInvoke(new Action(delegate { if (open != null) open.Finish(); open = new Card(App.Tiler.Mons.Find(m => m.Primary) ?? App.Tiler.Mons[0], name, how == 3 && a.Needs == 0 ? "" : number.ToString("000000"), how == 4, a.Device.Remembered != 0, yes => { open = null; Task.Run(delegate { var x = new ANSWER { Address = at, Method = how, Number = number, No = (byte)(yes ? 0 : 1) }; int r = BluetoothSendAuthenticationResponseEx(IntPtr.Zero, ref x); Log.Write("bluetooth question: " + (yes ? "yes" : "no") + (r == 0 ? "" : ", error " + r)); }); }); open.Come(); })); return true;
            }
            catch (Exception e) { Log.Write("bluetooth question: " + e.Message); return false; }
        }
        // The question, in Halo's own glass, at the bottom right. It never takes the keyboard from you.
        class Card : GlassWindow
        {
            const double W = 340; readonly Action<bool> done; readonly DispatcherTimer end = new DispatcherTimer { Interval = TimeSpan.FromSeconds(40) }; bool over; readonly FrameworkElement body;
            public Card(Mon m, string name, string code, bool type, bool again, Action<bool> go) : base(m)
            {
                done = go; Shade = 0xCC1C1614; Title = "Halo Bluetooth"; var c = Ui.Col(Ui.Row(SetHalo.Sign("\uE702"), Ui.T(name, 15, null, true).At(10, 0, 0, 1)), SetPaint.Wrap(type ? "Type this code on it:" : again ? "It wants to connect to this PC again." + (code == "" ? "" : " Does it show this code?") : "It wants to connect to this PC." + (code == "" ? "" : " Does it show this code?"), 13, Ui.Dim, false).At(0, 10, 0, 0));
                if (code != "") { var t = Ui.T(code, 26, null, true).At(0, 8, 0, 0); t.HorizontalAlignment = HorizontalAlignment.Center; c.Children.Add(t); } var two = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new Thickness(0, 14, 0, 0) }; two.Children.Add(SetTap.Button("No", () => Say(false), 0).At(0, 0, 4, 0)); two.Children.Add(SetTap.Button("Connect", () => Say(true), 1).At(4, 0, 0, 0)); c.Children.Add(two);
                var g = new Grid { Width = W }; g.Children.Add(new Border { BorderBrush = Ui.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8) }); g.Children.Add(c.At(16, 14, 16, 16)); Content = body = g; end.Tick += delegate { Say(false); };
            }
            public void Come() { body.Measure(new Size(W, 600)); int w = Px(W), h = Px(body.DesiredSize.Height); int x = M.Work.R - w - Px(14), y = M.Work.B - h - Px(14); Place(new RECT(x, y, x + w, y + h)); Show(); Place(new RECT(x, y, x + w, y + h)); KeySound.Ui("open"); end.Start(); }
            void Say(bool yes) { if (over) return; Finish(); done(yes); }
            public void Finish() { if (over) return; over = true; end.Stop(); Close(); }
        }
    }
}

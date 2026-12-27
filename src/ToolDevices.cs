using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace Halo
{
    class DevInfo
    {
        public string Id = "", Name = "", Class = "", ClassName = "", Maker = "", Provider = "", Version = "", Inf = "", Driver = "", Place = "", Service = "", Reported = ""; public Guid Guid; public string[] Hardware = new string[0]; public DateTime? Date; public int Problem; public bool There, CanDisable, Missing; public uint Status;
        public bool Off { get { return Problem == 22; } } public bool Bad { get { return There && Problem != 0 && Problem != 22 && Problem != 45 || Missing; } }
    }

    // Reading and changing devices, through the same two libraries that Windows' own Device Manager uses.
    static class DevWork
    {
        [StructLayout(LayoutKind.Sequential)] struct DATA { public int Size; public Guid Class; public uint Inst; public IntPtr No; }
        [StructLayout(LayoutKind.Sequential)] struct KEY { public Guid Set; public uint Id; public KEY(string g, uint id) { Set = new Guid(g); Id = id; } }
        [StructLayout(LayoutKind.Sequential)] struct CHANGE { public int Size; public uint What; public uint State, Scope, Profile; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct PARAMS { public int Size; public uint Flags, FlagsEx; public IntPtr Parent, Msg, MsgContext, Queue; public UIntPtr Class; public uint No; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Path; }
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr SetupDiGetClassDevsW(IntPtr cls, string what, IntPtr parent, uint flags);
        [DllImport("setupapi.dll", SetLastError = true)] static extern bool SetupDiDestroyDeviceInfoList(IntPtr l);
        [DllImport("setupapi.dll", SetLastError = true)] static extern IntPtr SetupDiCreateDeviceInfoList(IntPtr cls, IntPtr parent);
        [DllImport("setupapi.dll", SetLastError = true)] static extern bool SetupDiEnumDeviceInfo(IntPtr l, uint i, ref DATA d);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetupDiOpenDeviceInfoW(IntPtr l, string id, IntPtr parent, uint flags, ref DATA d);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetupDiGetDeviceInstanceIdW(IntPtr l, ref DATA d, StringBuilder id, int size, out int need);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetupDiGetDevicePropertyW(IntPtr l, ref DATA d, ref KEY k, out uint type, [Out] byte[] b, int size, out int need, uint flags);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetupDiGetClassDescriptionW(ref Guid g, StringBuilder s, int size, out int need);
        [DllImport("setupapi.dll", SetLastError = true)] static extern bool SetupDiSetClassInstallParamsW(IntPtr l, ref DATA d, ref CHANGE c, int size);
        [DllImport("setupapi.dll", SetLastError = true)] static extern bool SetupDiCallClassInstaller(uint what, IntPtr l, ref DATA d);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetupDiGetDeviceInstallParamsW(IntPtr l, ref DATA d, ref PARAMS p);
        [DllImport("newdev.dll", SetLastError = true)] static extern bool DiUninstallDevice(IntPtr h, IntPtr l, ref DATA d, uint flags, out bool restart);
        [DllImport("cfgmgr32.dll")] static extern int CM_Get_DevNode_Status(out uint status, out uint problem, uint inst, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Locate_DevNodeW(out uint inst, string id, uint flags);
        [DllImport("cfgmgr32.dll")] static extern int CM_Reenumerate_DevNode(uint inst, uint flags);
        static readonly IntPtr none = new IntPtr(-1); const string Dev = "a45c254e-df1c-4efd-8020-67d146a850e0", Drv = "a8b865dd-2e3d-4094-ad97-e593a70c75d6";
        static KEY Desc = new KEY(Dev, 2), Hard = new KEY(Dev, 3), Serv = new KEY(Dev, 6), Cls = new KEY(Dev, 9), Mfg = new KEY(Dev, 13), Friendly = new KEY(Dev, 14), Loc = new KEY(Dev, 15), DDate = new KEY(Drv, 2), DVer = new KEY(Drv, 3), DDesc = new KEY(Drv, 4), DInf = new KEY(Drv, 5), DProv = new KEY(Drv, 9), Bus = new KEY("540b947e-8b40-45bc-a8a2-6a0b894cbda2", 4);

        static byte[] Prop(IntPtr l, ref DATA d, KEY k, out uint type)
        {
            int need; var b = new byte[512]; if (SetupDiGetDevicePropertyW(l, ref d, ref k, out type, b, b.Length, out need, 0)) { Array.Resize(ref b, need); return b; } if (Marshal.GetLastWin32Error() != 122 || need > 1 << 20) return null; b = new byte[need]; return SetupDiGetDevicePropertyW(l, ref d, ref k, out type, b, b.Length, out need, 0) ? b : null;
        }
        static string Text(IntPtr l, ref DATA d, KEY k) { uint t; byte[] b = Prop(l, ref d, k, out t); return b == null || t != 0x12 ? "" : Encoding.Unicode.GetString(b).TrimEnd('\0').Trim(); }
        static string[] Texts(IntPtr l, ref DATA d, KEY k) { uint t; byte[] b = Prop(l, ref d, k, out t); return b == null || t != 0x2012 ? new string[0] : Encoding.Unicode.GetString(b).Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries); }
        static DateTime? When(IntPtr l, ref DATA d, KEY k) { uint t; byte[] b = Prop(l, ref d, k, out t); if (b == null || t != 0x10 || b.Length < 8) return null; long v = BitConverter.ToInt64(b, 0); return v <= 0 || v > DateTime.MaxValue.ToFileTimeUtc() ? (DateTime?)null : DateTime.FromFileTimeUtc(v); }

        // Everything there is. hidden: also what is not plugged in now.
        public static List<DevInfo> Read(bool hidden)
        {
            var o = new List<DevInfo>(); IntPtr l = SetupDiGetClassDevsW(IntPtr.Zero, null, IntPtr.Zero, 4u | (hidden ? 0u : 2u)); if (l == none) throw new Win32Exception();
            try
            {
                var names = new Dictionary<Guid, string>(); var d = new DATA { Size = Marshal.SizeOf(typeof(DATA)) }; for (uint i = 0; SetupDiEnumDeviceInfo(l, i, ref d); i++)
                {
                    int need; var id = new StringBuilder(1024); if (!SetupDiGetDeviceInstanceIdW(l, ref d, id, id.Capacity, out need)) continue; uint st = 0, pr = 0; bool there = CM_Get_DevNode_Status(out st, out pr, d.Inst, 0) == 0; string cn; if (!names.TryGetValue(d.Class, out cn)) { var s = new StringBuilder(256); Guid g = d.Class; names[d.Class] = cn = SetupDiGetClassDescriptionW(ref g, s, s.Capacity, out need) ? s.ToString() : ""; }
                    var x = new DevInfo { Id = id.ToString(), Guid = d.Class, ClassName = cn, Class = Text(l, ref d, Cls), Maker = Text(l, ref d, Mfg), Provider = Text(l, ref d, DProv), Version = Text(l, ref d, DVer), Inf = Text(l, ref d, DInf), Driver = Text(l, ref d, DDesc), Place = Text(l, ref d, Loc), Service = Text(l, ref d, Serv), Hardware = Texts(l, ref d, Hard), Date = When(l, ref d, DDate), There = there, Status = st, Problem = there && (st & 0x400) != 0 ? (int)pr : 0, CanDisable = (st & 0x2000) != 0, Reported = Text(l, ref d, Bus) };
                    x.Name = Text(l, ref d, Friendly); if (x.Name == "") x.Name = Text(l, ref d, Desc); if (x.Name == "" || x.Problem == 28 && x.Reported != "") x.Name = x.Reported != "" ? x.Reported : x.Hardware.Length > 0 ? "Unknown device (" + x.Hardware[0].Split('\\')[0] + ")" : "Unknown device"; o.Add(x);
                }
            }
            finally { SetupDiDestroyDeviceInfoList(l); } return o;
        }

        // ---- changing; only with administrator rights. A number of Windows comes back, 0 is good, 3010 after a restart.
        internal static bool GoodId(string id) { return !string.IsNullOrEmpty(id) && id.Length < 400 && System.Text.RegularExpressions.Regex.IsMatch(id, @"\A[^\\\s]+\\[^\\]+\\[^\\]+\z"); }
        static int With(string id, Func<IntPtr, DATA, int> f)
        {
            if (!GoodId(id)) return ToolWork.Refused; IntPtr l = SetupDiCreateDeviceInfoList(IntPtr.Zero, IntPtr.Zero); if (l == none) return Marshal.GetLastWin32Error(); try { var d = new DATA { Size = Marshal.SizeOf(typeof(DATA)) }; if (!SetupDiOpenDeviceInfoW(l, id, IntPtr.Zero, 0, ref d)) return ToolWork.NotFound; return f(l, d); } finally { SetupDiDestroyDeviceInfoList(l); }
        }
        public static int Switch(string id, bool on)
        {
            if (!on) { DevInfo x = Read(false).Find(y => y.Id.Equals(id, StringComparison.OrdinalIgnoreCase)); if (x == null) return ToolWork.NotFound; if (!x.CanDisable || DevText.Never(x)) return ToolWork.Refused; }
            return With(id, (l, d) =>
            {
                var c = new CHANGE { Size = 8, What = 0x12, State = on ? 1u : 2u, Scope = 1, Profile = 0 }; if (!SetupDiSetClassInstallParamsW(l, ref d, ref c, Marshal.SizeOf(typeof(CHANGE))) || !SetupDiCallClassInstaller(0x12, l, ref d)) return Error(); if (Restart(l, ref d)) return ToolWork.Restart;
                uint st, pr; if (CM_Get_DevNode_Status(out st, out pr, d.Inst, 0) != 0) return 0; bool off = (st & 0x400) != 0 && pr == 22; return off == !on ? 0 : (st & 0x400) != 0 && pr == 14 || off != !on && !on ? ToolWork.Restart : 1;
            });
        }
        static int Error() { int e = Marshal.GetLastWin32Error(); return e == 0 ? 1 : e == unchecked((int)0xE0000235) ? 1 : e; }
        static bool Restart(IntPtr l, ref DATA d) { var p = new PARAMS { Size = Marshal.SizeOf(typeof(PARAMS)) }; return SetupDiGetDeviceInstallParamsW(l, ref d, ref p) && (p.Flags & 0x180) != 0; }
        public static int Remove(string id)
        {
            DevInfo x = Read(true).Find(y => y.Id.Equals(id, StringComparison.OrdinalIgnoreCase)); if (x == null) return ToolWork.NotFound; if (x.There && DevText.Never(x)) return ToolWork.Refused; return With(id, (l, d) => { bool again; if (!DiUninstallDevice(IntPtr.Zero, l, ref d, 0, out again)) return Error(); return again ? ToolWork.Restart : 0; });
        }
        public static int Scan() { uint root; int r = CM_Locate_DevNodeW(out root, null, 0); if (r == 0) r = CM_Reenumerate_DevNode(root, 0); return r == 0 ? 0 : r == 0x33 ? 5 : 1; }
    }

    // In plain words: kinds of devices, what is wrong, and what must not be switched off.
    static class DevText
    {
        // class name of Windows (the same in every language), what Halo calls it, its sign
        static readonly string[] kinds = {
            "Display", "Graphics cards", "\uE7F4", "Monitor", "Monitors", "\uE7F4", "Processor", "Processors", "\uE950", "DiskDrive", "Drives", "\uEDA2", "CDROM", "CD and DVD drives", "\uE958", "HDC", "Drive controllers", "\uEDA2", "SCSIAdapter", "Storage controllers", "\uEDA2", "Volume", "Volumes", "\uEDA2", "VolumeSnapshot", "Shadow copies", "\uEDA2",
            "Net", "Network", "\uE839", "Bluetooth", "Bluetooth", "\uE702", "MEDIA", "Sound", "\uE767", "AudioEndpoint", "Speakers and microphones", "\uE720", "Camera", "Cameras", "\uE722", "Image", "Cameras and scanners", "\uE722", "Keyboard", "Keyboards", "\uE765", "Mouse", "Mice and touchpads", "\uE962", "HIDClass", "Input devices", "\uE961", "XnaComposite", "Game controllers", "\uE7FC",
            "USB", "USB controllers and hubs", "\uE88E", "USBDevice", "USB devices", "\uE88E", "WPD", "Phones and media players", "\uE8EA", "Printer", "Printers", "\uE749", "PrintQueue", "Print queues", "\uE749", "Battery", "Batteries", "\uE83F", "Biometric", "Fingerprint and face", "\uE928", "SecurityDevices", "Security chip", "\uE72E", "SmartCardReader", "Card readers", "\uE8C7", "MTD", "Memory cards", "\uE7F1", "Sensor", "Sensors", "\uE957", "Ports", "Ports", "\uE88E", "Firmware", "Firmware", "\uE950", "Computer", "This computer", "\uE977", "System", "Inside the PC", "\uE964", "SoftwareDevice", "Made by software", "\uE943", "SoftwareComponent", "Parts of drivers", "\uE943", "Extension", "Extras for drivers", "\uE943", "Modem", "Modems", "\uE839", "Infrared", "Infrared", "\uE702" };
        static int At(string c) { for (int i = 0; i < kinds.Length; i += 3) if (kinds[i].Equals(c, StringComparison.OrdinalIgnoreCase)) return i; return -1; }
        public static string Kind(DevInfo d) { int i = At(d.Class); return i >= 0 ? kinds[i + 1] : d.Class == "" ? "Other devices" : d.ClassName != "" ? d.ClassName : d.Class; }
        public static string Glyph(DevInfo d) { int i = At(d.Class); return i >= 0 ? kinds[i + 2] : "\uE9CE"; }
        public static int Order(DevInfo d) { int i = At(d.Class); return i < 0 ? 500 : i; }

        public static string Why(int p)
        {
            switch (p)
            {
                case 0: return ""; case 22: return "Switched off."; case 28: return "It has no driver. Look for one at Windows Update or on the site of its maker."; case 10: return "It cannot start. Unplug it and plug it in again, or remove it here and scan again."; case 43: return "It reported a fault and was stopped. Unplug it, or restart this PC. If it comes back, the device or its driver is broken.";
                case 1: return "It is not set up yet. A driver is missing or not finished."; case 3: case 39: return "Its driver is damaged or missing."; case 9: return "The device does not say correctly what it is. That is usually the device itself."; case 12: return "It needs something another device is already using."; case 14: case 54: return "It works again after a restart."; case 16: return "Windows cannot find everything this device needs."; case 18: return "Its driver has to be installed again."; case 19: return "Its settings in Windows are damaged. Remove it here and scan again.";
                case 21: return "Windows is removing it. Scan again in a moment."; case 24: return "It is not there, or not all of its drivers are."; case 29: case 35: case 36: return "The firmware (BIOS) of this PC keeps it off or gives it no room. Look in the BIOS."; case 31: return "It does not work well, because Windows cannot load its driver."; case 32: return "The service of its driver is switched off."; case 33: case 34: return "Windows cannot tell what this device needs."; case 37: case 40: case 41: return "Its driver was loaded but does not work with it."; case 38: return "An older copy of its driver is still in memory. Restart this PC."; case 42: return "The same device is there twice. Restart this PC.";
                case 44: return "An app or a service has stopped it."; case 45: return "Not plugged in now."; case 46: return "Not available while Windows closes."; case 47: return "Ready to be unplugged. Unplug it and plug it in again to use it."; case 48: return "Windows blocks this driver, because it is known to give trouble. Look for a newer one."; case 49: return "Windows has too many settings of old devices."; case 50: return "Windows cannot use its settings. Restart this PC."; case 51: case 55: return "It is waiting for another device to start."; case 52: return "Its driver is not signed, so Windows does not trust it. Look for one from the maker."; case 53: return "It is reserved for finding faults in Windows."; case 56: return "Windows is still setting up its network."; case 57: return "Windows waits before it starts this device.";
            }
            return "Windows says code " + p + ".";
        }
        // Without these the PC does not go on, whatever anybody answers.
        public static bool Never(DevInfo d) { string c = d.Class.ToLowerInvariant(); return c == "computer" || c == "processor" || c == "volume" || c == "firmware" || c == "securitydevices" || c == "system" && (d.Id.StartsWith("ACPI_HAL\\", StringComparison.OrdinalIgnoreCase) || d.Id.StartsWith("ACPI\\PNP0C08", StringComparison.OrdinalIgnoreCase) || d.Id.StartsWith("ROOT\\", StringComparison.OrdinalIgnoreCase)); }
        // What you lose. heavy: this PC may stop working or you may not be able to switch it on again.
        public static string Risk(DevInfo d, List<DevInfo> all, bool remove, out bool heavy)
        {
            string c = d.Class.ToLowerInvariant(); Func<string, int> on = k => all.Count(x => x.There && !x.Off && x.Class.Equals(k, StringComparison.OrdinalIgnoreCase) && !Ghost(x)); heavy = false;
            if (c == "diskdrive" || c == "hdc" || c == "scsiadapter") { heavy = true; return "Drives hang on this. If Windows is on one of them, this PC stops and does not start again."; }
            if (c == "system") { heavy = true; return "This is a part of the PC itself. Other devices may stop with it, and Windows may not start again."; }
            if (c == "display") { bool only = on("Display") <= 1; heavy = only; return only ? "This is your only graphics card. The screen may turn black, or go on with a very low resolution." : "Screens that are plugged into this card turn black."; }
            if (c == "keyboard") { bool only = on("Keyboard") <= 1; heavy = only; return only ? "This is your only keyboard. You could not type any more, also not your password." : "Make sure that this is not the keyboard you use."; }
            if (c == "mouse") { bool only = on("Mouse") <= 1; heavy = only; return only ? "This is your only mouse or touchpad. You would have to go on with the keyboard." : "Make sure that this is not the mouse you use."; }
            if (c == "usb" || c == "hidclass") { heavy = true; return "Your keyboard and mouse may hang on this. When they stop, you cannot switch it on again."; }
            if (c == "net") return "The connections that go through this stop."; if (c == "bluetooth") { heavy = true; return "Everything that is connected with Bluetooth stops, perhaps also your keyboard and mouse."; } if (c == "battery") { heavy = true; return "Windows no longer sees how full the battery is, and cannot save your work when it runs empty."; } if (c == "media" || c == "audioendpoint") return "You hear nothing through this any more."; if (c == "monitor") return "This screen loses its own settings."; return remove ? "The device stops working until Windows finds it again." : "It stops working until you switch it on again.";
        }
        static bool Ghost(DevInfo d) { return d.Class.Equals("Display", StringComparison.OrdinalIgnoreCase) && (d.Id.StartsWith("ROOT\\", StringComparison.OrdinalIgnoreCase) || d.Id.StartsWith("SWD\\", StringComparison.OrdinalIgnoreCase)) || d.Id.StartsWith("TERMINPUT_BUS\\", StringComparison.OrdinalIgnoreCase) || d.Id.StartsWith("ROOT\\RDP", StringComparison.OrdinalIgnoreCase); }
    }
}

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace Halo
{
    // Windows' power plans, through its documented library. Tests put an invented one in its place. Numbers are Windows' own error codes; 0 is done.
    interface IPlanSystem
    {
        Guid Active(); int Activate(Guid plan); List<Guid> All(); int Copy(Guid from, Guid to); int Delete(Guid plan); int Name(Guid plan, string name, string about);
        uint? Get(Guid plan, Guid sub, Guid what, bool mains); int Put(Guid plan, Guid sub, Guid what, bool mains, uint v); Guid? Mode(bool mains); void Mode(bool mains, Guid g);
    }
    class PlanWindows : IPlanSystem
    {
        [DllImport("powrprof.dll")] static extern uint PowerGetActiveScheme(IntPtr r, out IntPtr g); [DllImport("powrprof.dll")] static extern uint PowerSetActiveScheme(IntPtr r, ref Guid g); [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);
        [DllImport("powrprof.dll")] static extern uint PowerReadACValueIndex(IntPtr r, ref Guid s, ref Guid a, ref Guid b, out uint v); [DllImport("powrprof.dll")] static extern uint PowerReadDCValueIndex(IntPtr r, ref Guid s, ref Guid a, ref Guid b, out uint v);
        [DllImport("powrprof.dll")] static extern uint PowerWriteACValueIndex(IntPtr r, ref Guid s, ref Guid a, ref Guid b, uint v); [DllImport("powrprof.dll")] static extern uint PowerWriteDCValueIndex(IntPtr r, ref Guid s, ref Guid a, ref Guid b, uint v);
        [DllImport("powrprof.dll")] static extern uint PowerDuplicateScheme(IntPtr r, ref Guid from, ref IntPtr to); [DllImport("powrprof.dll")] static extern uint PowerDeleteScheme(IntPtr r, ref Guid g);
        [DllImport("powrprof.dll", CharSet = CharSet.Unicode)] static extern uint PowerWriteFriendlyName(IntPtr r, ref Guid s, IntPtr a, IntPtr b, string t, uint bytes); [DllImport("powrprof.dll", CharSet = CharSet.Unicode)] static extern uint PowerWriteDescription(IntPtr r, ref Guid s, IntPtr a, IntPtr b, string t, uint bytes);
        [DllImport("powrprof.dll")] static extern uint PowerGetUserConfiguredACPowerMode(out Guid g); [DllImport("powrprof.dll")] static extern uint PowerGetUserConfiguredDCPowerMode(out Guid g); [DllImport("powrprof.dll")] static extern uint PowerSetUserConfiguredACPowerMode(ref Guid g); [DllImport("powrprof.dll")] static extern uint PowerSetUserConfiguredDCPowerMode(ref Guid g);
        static void Guard() { if (App.Preview) throw new InvalidOperationException("a preview never changes a setting"); }
        public Guid Active() { IntPtr p; if (PowerGetActiveScheme(IntPtr.Zero, out p) != 0) return Guid.Empty; try { return (Guid)Marshal.PtrToStructure(p, typeof(Guid)); } finally { LocalFree(p); } }
        public int Activate(Guid g) { Guard(); return (int)PowerSetActiveScheme(IntPtr.Zero, ref g); }
        public List<Guid> All() { return SetSystem.Plans().Select(x => x.Key).ToList(); }
        public int Copy(Guid from, Guid to)   // to a number of our own, so there can never be two of the same
        {
            Guard(); IntPtr p = Marshal.AllocHGlobal(16), q = p; try { Marshal.StructureToPtr(to, p, false); return (int)PowerDuplicateScheme(IntPtr.Zero, ref from, ref q); } finally { if (q != p && q != IntPtr.Zero) LocalFree(q); Marshal.FreeHGlobal(p); }
        }
        public int Delete(Guid g) { Guard(); return (int)PowerDeleteScheme(IntPtr.Zero, ref g); }
        public int Name(Guid g, string name, string about) { Guard(); uint r = PowerWriteFriendlyName(IntPtr.Zero, ref g, IntPtr.Zero, IntPtr.Zero, name, (uint)(name.Length + 1) * 2); PowerWriteDescription(IntPtr.Zero, ref g, IntPtr.Zero, IntPtr.Zero, about, (uint)(about.Length + 1) * 2); return (int)r; }
        public uint? Get(Guid s, Guid a, Guid b, bool mains) { uint v; return (mains ? PowerReadACValueIndex(IntPtr.Zero, ref s, ref a, ref b, out v) : PowerReadDCValueIndex(IntPtr.Zero, ref s, ref a, ref b, out v)) == 0 ? v : (uint?)null; }
        public int Put(Guid s, Guid a, Guid b, bool mains, uint v) { Guard(); return (int)(mains ? PowerWriteACValueIndex(IntPtr.Zero, ref s, ref a, ref b, v) : PowerWriteDCValueIndex(IntPtr.Zero, ref s, ref a, ref b, v)); }
        public Guid? Mode(bool mains) { try { Guid g; return (mains ? PowerGetUserConfiguredACPowerMode(out g) : PowerGetUserConfiguredDCPowerMode(out g)) == 0 ? g : (Guid?)null; } catch (EntryPointNotFoundException) { return null; } }   // older Windows 10 has no power modes
        public void Mode(bool mains, Guid g) { Guard(); try { if (mains) PowerSetUserConfiguredACPowerMode(ref g); else PowerSetUserConfiguredDCPowerMode(ref g); } catch (EntryPointNotFoundException) { } }
    }

    // Three plans of Halo's own: Power saving, Balanced and Performance. Copies of Windows' Balanced plan, because that is the only one every PC has, also laptops with Modern Standby,
    // and because Windows' own power mode only works inside it. The plan the user had is remembered, and comes back when Halo goes.
    static class HaloPlans
    {
        public static IPlanSystem Sys = new PlanWindows(); static readonly object gate = new object();
        public static readonly Guid[] Ids = { new Guid("a1f0e5c0-4841-4c4f-8a01-0d5e7c3b9a10"), new Guid("a1f0e5c0-4841-4c4f-8a02-0d5e7c3b9a20"), new Guid("a1f0e5c0-4841-4c4f-8a03-0d5e7c3b9a30") };
        public static readonly string[] Names = { "Halo Power saving", "Halo Balanced", "Halo Performance" };
        static readonly string[] abouts = { "Made by Halo: cooler, quieter and longer on a battery. Heavy work takes longer.", "Made by Halo: fast when you work, at rest when you do not.", "Made by Halo: the processor stays at full speed. Uses more power and makes more heat." };
        static Guid G(string s) { return new Guid(s); }
        static readonly Guid Cpu = G("54533251-82be-4824-96c1-47b60b740d00"), Pci = G("501a4d13-42af-4429-9fd1-a8218c268e20"), Usb = G("2a737441-1930-4402-8d77-b2bebba308a3"), Wifi = G("19cbb8fa-5279-450e-9fac-8a3d5fedd0c1"), Thrift = G("de830923-a562-41af-a086-e3a2c6bad2da"), Screen = G("7516b95f-f776-4464-8c53-06167f40cc99"), Rest = G("238c9fa8-0aad-41ed-83f4-97be242c8f20"), Disk = G("0012ee47-9041-4b5d-9b77-535fba8b1442"), Keys = G("4f971e89-eebd-4455-a8de-9e59040e7347");

        // What a plan does differently from Windows' Balanced: setting, on a battery, on mains. What this PC does not have is skipped.
        public class Bit { public string Say; public Guid Sub, What; public uint Dc, Ac; public Bit(string say, Guid sub, string what, uint dc, uint ac) { Say = say; Sub = sub; What = new Guid(what); Dc = dc; Ac = ac; } }
        const string Max = "bc5038f7-23e0-4960-96da-33abaf5935ec", Min = "893dee8e-2bef-41e0-89c6-b55d0929964c", Cool = "94d3a615-a899-4ac5-ae2b-e4d8f634367f", Boost = "be337238-0d82-4146-a960-4f3749d470c7", Lean = "36687f9e-e3a5-4dbf-b1dc-15eb381c6863", Lean2 = "36687f9e-e3a5-4dbf-b1dc-15eb381c6864", Awake = "0cc5b647-c1df-4637-891a-dec35c318583",
            Max2 = "bc5038f7-23e0-4960-96da-33abaf5935ed", Min2 = "893dee8e-2bef-41e0-89c6-b55d0929964d", Awake2 = "0cc5b647-c1df-4637-891a-dec35c318584";   // the same for the fast cores of a processor with two kinds of cores
        public static readonly Bit[][] Recipes = {
            new[] { new Bit("Highest speed", Cpu, Max, 40, 45), new Bit("Lowest speed", Cpu, Min, 5, 5), new Bit("Cooling: slow down first", Cpu, Cool, 0, 0), new Bit("No extra bursts", Cpu, Boost, 0, 0), new Bit("Saving before speed", Cpu, Lean, 100, 100), new Bit("Saving before speed, fast cores", Cpu, Lean2, 100, 100), new Bit("Highest speed, fast cores", Cpu, Max2, 40, 45), new Bit("Lowest speed, fast cores", Cpu, Min2, 5, 5), new Bit("Cores that stay awake", Cpu, Awake, 5, 10),
                new Bit("Graphics link saves power", Pci, "ee12f906-d277-404b-b6da-e5fa1a576df5", 2, 2), new Bit("Resting USB devices", Usb, "48e6b7a6-50f5-4782-a5d4-53bb8f07e226", 1, 1), new Bit("Wi-Fi saves power", Wifi, "12bbebe6-58d6-4636-95bb-3217ef867c1a", 3, 2), new Bit("Energy saver of Windows from", Thrift, "e69653ca-cf7f-4f05-aa73-cb833fa90ad4", 50, 50) },
            new[] { new Bit("Highest speed", Cpu, Max, 100, 100), new Bit("Highest speed, fast cores", Cpu, Max2, 100, 100), new Bit("Cooling: fans first", Cpu, Cool, 0, 1) },
            new[] { new Bit("Highest speed", Cpu, Max, 100, 100), new Bit("Lowest speed", Cpu, Min, 5, 100), new Bit("Cooling: fans first", Cpu, Cool, 1, 1), new Bit("Strong bursts", Cpu, Boost, 2, 2), new Bit("Speed before saving", Cpu, Lean, 20, 0), new Bit("Speed before saving, fast cores", Cpu, Lean2, 20, 0), new Bit("Highest speed, fast cores", Cpu, Max2, 100, 100), new Bit("Lowest speed, fast cores", Cpu, Min2, 5, 100), new Bit("Fast cores that stay awake", Cpu, Awake2, 50, 100), new Bit("Cores that stay awake", Cpu, Awake, 50, 100),
                new Bit("Graphics link always full", Pci, "ee12f906-d277-404b-b6da-e5fa1a576df5", 1, 0), new Bit("USB always awake", Usb, "48e6b7a6-50f5-4782-a5d4-53bb8f07e226", 1, 0), new Bit("Wi-Fi at full power", Wifi, "12bbebe6-58d6-4636-95bb-3217ef867c1a", 1, 0) } };
        // What the user chose, and what therefore goes along to another plan: screen, sleep, hibernate, disk, power button, sleep button and lid.
        static readonly Guid[][] habits = { new[] { Screen, G("3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e") }, new[] { Rest, G("29f6c1db-86da-48c5-9fdb-f2b67b1f44da") }, new[] { Rest, G("9d7815a6-7ee4-497e-8888-515a05f02364") }, new[] { Disk, G("6738e2c4-e8a5-4a42-b16a-e040e769756e") }, new[] { Keys, G("7648efa3-dd9c-4e3e-b566-50f929386280") }, new[] { Keys, G("96996bc0-ad50-47ec-923b-6f41874dd9eb") }, new[] { Keys, G("5ca83367-6e45-459f-a27b-476b1d01c936") } };

        static string Kept { get { return Path.Combine(Config.Dir, "power-plan-before.txt"); } } static string Older { get { return Path.Combine(Config.Dir, "balanced-before.txt"); } }
        public static int Of(Guid plan) { return Array.IndexOf(Ids, plan); }
        // 0 power saving, 1 balanced, 2 performance, -1 a plan that is not one of these. Also right for a PC where Windows' own Balanced plan is in use.
        public static int Current { get { try { ISetSystem s = SetSystem.Now; Guid g = s.Plan(); int n = Of(g); return n >= 0 ? n : g == SetPages.Even ? PaceMode.Of(s.Pace()) : -1; } catch (Exception) { return -1; } } }

        static void Sure(int e) { if (e != 0) throw new Win32Exception(e); }
        // The plan in use before Halo's, and Windows' power mode for mains and battery.
        static void Remember(Guid now) { if (now == Guid.Empty || Of(now) >= 0) return; Func<Guid?, string> say = g => g == null ? "" : g.Value.ToString(); File.WriteAllLines(Kept, new[] { now.ToString(), say(Sys.Mode(true)), say(Sys.Mode(false)) }); }
        // Earlier versions of Halo changed Windows' Balanced plan itself. That is put right first, so the copies start clean.
        static void Mend()
        {
            Guid[][] was = { new[] { Cpu, G(Min) }, new[] { Cpu, G(Awake) }, new[] { Pci, G("ee12f906-d277-404b-b6da-e5fa1a576df5") }, new[] { Cpu, G(Lean) } }; uint v; if (File.Exists(Older)) { string[] l = File.ReadAllLines(Older); for (int i = 0; i < was.Length && i < l.Length; i++) if (uint.TryParse(l[i], out v)) Sys.Put(SetPages.Even, was[i][0], was[i][1], true, v); File.Delete(Older); }
            if (Sys.Get(SetPages.Even, Cpu, G(Max), true) == 60) { Sys.Put(SetPages.Even, Cpu, G(Max), true, 100); Sys.Put(SetPages.Even, Cpu, G(Cool), true, 1); }
        }
        static void Cook(int mode) { foreach (Bit b in Recipes[mode]) foreach (bool mains in new[] { false, true }) { uint want = mains ? b.Ac : b.Dc; uint? now = Sys.Get(Ids[mode], b.Sub, b.What, mains); if (now != null && now != want) { int e = Sys.Put(Ids[mode], b.Sub, b.What, mains, want); if (e != 0) Log.Write("plan, " + b.Say + ": " + e); } } }
        // Version 19 made power saving cooler and quieter. A plan from before gets that once; numbers that you changed by hand stay.
        static void Quieter()
        {
            if (Config.Now.Calm.Cook >= 19) return; Config.Now.Calm.Cook = 19; foreach (string s in new[] { Max, Max2 }) foreach (bool mains in new[] { true, false }) if (Sys.Get(Ids[0], Cpu, G(s), mains) == (mains ? 60u : 50u)) Sys.Put(Ids[0], Cpu, G(s), mains, mains ? 45u : 40u);
            foreach (string s in new[] { Lean, Lean2 }) foreach (bool mains in new[] { true, false }) if (Sys.Get(Ids[0], Cpu, G(s), mains) == (mains ? 75u : 90u)) Sys.Put(Ids[0], Cpu, G(s), mains, 100);
        }
        static void Make(int mode)
        {
            if (Sys.All().Contains(Ids[mode])) { if (mode == 0) Quieter(); return; } Mend(); int e = Sys.Copy(SetPages.Even, Ids[mode]); if (e == 2) { Guid now = Sys.Active(); e = Sys.Copy(now, Ids[mode]); }   // somebody deleted the Balanced plan
            if (e == 183) return; Sure(e); Sure(Sys.Name(Ids[mode], Names[mode], abouts[mode])); Cook(mode);
        }
        static void Along(Guid from, Guid to) { if (from == to || from == Guid.Empty) return; foreach (Guid[] h in habits) foreach (bool mains in new[] { false, true }) { uint? v = Sys.Get(from, h[0], h[1], mains); if (v != null && Sys.Get(to, h[0], h[1], mains) != v) Sys.Put(to, h[0], h[1], mains, v.Value); } }
        static Guid Wish(int mode) { return mode == 0 ? SetPages.Saver : mode == 2 ? SetPages.Quick : Guid.Empty; }
        internal static Func<bool> Permission = () => PageAdmin.Ask("plans", null, 60000).Ok;

        // Makes the plan when it is not there yet and switches to it. null = done, else why not. Not on the UI thread.
        public static string Use(int mode)
        {
            lock (gate) try
                {
                    Guid now = Sys.Active(); Remember(now); try { Make(mode); } catch (Win32Exception e) { Log.Write("plan: " + e.Message); if (e.NativeErrorCode != 5 && e.NativeErrorCode != 1314 || !Permission() || !Sys.All().Contains(Ids[mode])) return "Windows did not let Halo make its own power plan"; }
                    Along(now, Ids[mode]); int r = Sys.Activate(Ids[mode]); if (r != 0 || Sys.Active() != Ids[mode]) return "Windows keeps its own power plan. A company or school can lock this"; foreach (bool mains in new[] { true, false }) Sys.Mode(mains, Wish(mode)); return null;
                }
                catch (Exception e) { Log.Write("plan: " + e); return "The power plan did not change"; }
        }
        // Back to how the plan was made, after changing its details by hand. The user's own times stay.
        public static void Fresh(int mode) { lock (gate) { if (!Sys.All().Contains(Ids[mode])) return; Cook(mode); if (Sys.Active() == Ids[mode]) Sys.Activate(Ids[mode]); } }
        internal static Dictionary<string, object> AdminMake() { for (int i = 0; i < 3; i++) Make(i); return null; }

        // Takes the three plans away and gives back the one from before. For uninstalling, and for "halo windows". Nothing to do is fine too.
        public static string Undo()
        {
            lock (gate) try
                {
                    List<Guid> all = Sys.All(); bool had = File.Exists(Kept); if (!had && !all.Any(g => Of(g) >= 0)) return null; string[] l = had ? File.ReadAllLines(Kept) : new string[0]; Guid was, g2; if (l.Length == 0 || !Guid.TryParse(l[0], out was) || !all.Contains(was)) was = all.Contains(SetPages.Even) ? SetPages.Even : all.FirstOrDefault(g => Of(g) < 0);
                    if (Of(Sys.Active()) >= 0) { if (was == Guid.Empty) return "There is no other power plan to go back to"; Sure(Sys.Activate(was)); for (int i = 0; i < 2; i++) if (l.Length > i + 1 && Guid.TryParse(l[i + 1], out g2)) Sys.Mode(i == 0, g2); }   // somebody who chose another plan since keeps that
                    int bad = 0; foreach (Guid g in Ids) if (all.Contains(g)) { int e = Sys.Delete(g); if (e != 0 && e != 2) { bad = e; Log.Write("plan, remove: " + e); } } if (bad != 0) return "Windows kept a power plan of Halo"; if (had) File.Delete(Kept); return null;
                }
                catch (Exception e) { Log.Write("plan, back: " + e); return "The power plan did not go back"; }
        }
    }
}

using System; using System.IO; using System.Linq; using System.Runtime.InteropServices; using System.Text; using System.Threading; using System.Windows.Media;
namespace Halo
{
    // The lights on a Zotac RTX 3090 Trinity, through NVIDIA's own driver library. Nothing is ever written unless the card AND its lighting chip are the ones this
    // was checked for. The way it talks follows the notes of the OpenRGB project. What the card showed before is kept in a file.
    static class CardLight
    {
        const uint Device = 0x220410DE, Board = 0x161319DA; const string Chip = "N612E-1011"; const byte Address = 0x49; const int All = 2;   // this chip has two zones; number 2 means both together
        [DllImport("nvapi64.dll", EntryPoint = "nvapi_QueryInterface", CallingConvention = CallingConvention.Cdecl)] static extern IntPtr Query(uint id);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Init(); [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Enum([Out] IntPtr[] h, out int n); [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Pci(IntPtr h, out uint dev, out uint sub, out uint rev, out uint ext); [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int I2c(IntPtr h, ref INFO i, ref uint x);
        [StructLayout(LayoutKind.Explicit, Size = 64)] struct INFO { [FieldOffset(0)] public uint Version; [FieldOffset(4)] public uint Mask; [FieldOffset(8)] public byte Ddc; [FieldOffset(9)] public byte Dev; [FieldOffset(16)] public IntPtr Reg; [FieldOffset(24)] public uint RegSize; [FieldOffset(32)] public IntPtr Data; [FieldOffset(40)] public uint Size; [FieldOffset(44)] public uint Speed; [FieldOffset(48)] public uint Khz; [FieldOffset(52)] public byte Port; [FieldOffset(56)] public uint HasPort; }
        static T Get<T>(uint id) where T : class { IntPtr p = Query(id); return p == IntPtr.Zero ? null : Marshal.GetDelegateForFunctionPointer(p, typeof(T)) as T; }
        static IntPtr card; static I2c read, write; static bool looked; static string chip = ""; static readonly object gate = new object(); public static bool Changed;
        static string Keep { get { return Path.Combine(Config.Dir, "card-lights-before.txt"); } }
        public static string Why = "";
        static bool Look()
        {
            if (looked) return card != IntPtr.Zero; looked = true; try
            {
                var init = Get<Init>(0x0150E828); var list = Get<Enum>(0xE5AC921F); var pci = Get<Pci>(0x2DDFB66E); read = Get<I2c>(0x4D7B0709); write = Get<I2c>(0x283AC65A); if (init == null || list == null || pci == null || read == null || write == null || init() != 0) { looked = false; Why = "NVIDIA's driver gives no access"; return false; }
                var h = new IntPtr[64]; int n; if (list(h, out n) != 0) { Why = "No NVIDIA card"; return false; }
                for (int i = 0; i < n; i++) { uint d, s, r, x; if (pci(h[i], out d, out s, out r, out x) == 0 && d == Device && s == Board) { card = h[i]; break; } } if (card == IntPtr.Zero) { Why = "Not a card Halo knows how to light"; return false; }
                Send(new byte[] { 0xA0, 0xF1, 0, 0, 0, 0, 0, 0 }); byte[] v = Take(); chip = v == null ? "" : Encoding.ASCII.GetString(v, 0, 10); if (chip == Chip) return true; Why = "Its lighting chip is another version, so nothing was sent"; card = IntPtr.Zero;
            }
            catch (Exception e) { card = IntPtr.Zero; looked = false; Why = "Could not be reached"; Log.Write("card lights: " + e.Message); } return card != IntPtr.Zero;
        }
        public static bool Here { get { lock (gate) return Look(); } }
        static int Talk(I2c how, byte[] b)
        {
            GCHandle g = GCHandle.Alloc(b, GCHandleType.Pinned); try { var i = new INFO { Version = 64 | 3 << 16, Dev = Address << 1, Data = g.AddrOfPinnedObject(), Size = (uint)b.Length, Speed = 0xFFFF, Port = 1, HasPort = 1 }; uint x = 0; return how(card, ref i, ref x); } finally { g.Free(); }
        }
        static bool Send(byte[] b) { bool ok = Talk(write, b) == 0; Thread.Sleep(12); return ok; }
        static byte[] Take() { var b = new byte[32]; return Talk(read, b) == 0 ? b : null; }
        static byte[] State(int busy, int zone) { if (!Send(new byte[] { 0xA0, 0xF0, 0, 0, 0, (byte)busy, (byte)zone, 0 })) return null; byte[] b = Take(); return b != null && b[4] == busy && b[5] == zone && b[0] <= 1 && b[6] <= 0x18 ? b.Take(20).ToArray() : null; }
        // The same order of bytes goes back as was read; only effect, colour, speed and brightness change.
        public static byte[] Mix(byte[] was, int mode, Color c, int bright, int speed)
        {
            byte[] m = { 0, 1, 3, 1, 7, 9, 8, 2, 0 }; var b = (byte[])was.Clone(); mode = Math.Max(0, Math.Min(8, mode)); b[0] = 1; b[1] = 0; b[6] = m[mode]; b[7] = c.R; b[8] = c.G; b[9] = c.B; b[10] = (byte)(speed <= 0 ? 20 : speed == 1 ? 50 : 85); b[11] = (byte)(mode == 8 ? 0 : Math.Max(0, Math.Min(100, bright))); b[14] = 1; b[15] = (byte)(b[6] == 8 || b[6] == 9 ? 1 : 0); return b;
        }
        static bool Put(byte[] state) { var b = new byte[21]; b[0] = 0xA0; Array.Copy(state, 0, b, 1, 20); return Send(b); }
        public static string Set(int mode, Color c, int bright, int speed)
        {
            lock (gate)
            {
                if (!Look()) return Why; byte[] idle = State(0, All), busy = State(1, All); if (idle == null || busy == null) return "Gave an answer Halo does not know, so nothing was sent";
                if (!File.Exists(Keep)) File.WriteAllText(Keep, BitConverter.ToString(idle) + "\r\n" + BitConverter.ToString(busy)); if (idle[0] == 0) { var on = new byte[21]; on[0] = 0xA0; on[1] = 1; Send(on); }
                byte[] x = Mix(idle, mode, c, bright, speed), y = Mix(busy, mode, c, bright, speed); if (x.SequenceEqual(idle) && y.SequenceEqual(busy)) { Changed = true; return ""; } if (!Put(x) || !Put(y)) return "Did not accept the change"; Changed = true;
                byte[] now = State(0, All); return now != null && now[6] == x[6] && now[7] == c.R && now[8] == c.G && now[9] == c.B ? "" : "Did not take the change over";
            }
        }
        public static bool Restore()
        {
            lock (gate) { if (!File.Exists(Keep)) return true; if (!Look()) return false; string[] l = File.ReadAllLines(Keep); if (l.Length < 2) return false; bool ok = true; foreach (string s in l.Take(2)) { byte[] b = s.Trim().Split('-').Select(x => Convert.ToByte(x, 16)).ToArray(); if (b.Length != 20 || b[6] > 0x18) return false; ok &= Put(b); } if (ok) Changed = false; return ok; }
        }
        // Only looks. For checking.
        public static string Report() { lock (gate) { if (!Look()) return "no: " + Why + " chip=" + chip; var o = new StringBuilder("chip " + chip + "\r\n"); for (int busy = 0; busy < 2; busy++) for (int z = 0; z <= All; z++) { byte[] b = State(busy, z); o.AppendLine((busy == 0 ? "idle " : "busy ") + z + ": " + (b == null ? "-" : BitConverter.ToString(b))); } return o.ToString(); } }
    }
}

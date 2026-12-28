using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Xml;

namespace Halo
{
    // A click on a notification goes where the app wants it to go: Windows keeps that address with the notification, and the app has registered who answers. Read at the click only; never saved or logged.
    static class NoteClick
    {
        const string Sql = "winsqlite3.dll";
        [DllImport(Sql)] static extern int sqlite3_open_v2(byte[] f, out IntPtr db, int flags, IntPtr v);
        [DllImport(Sql)] static extern int sqlite3_prepare_v2(IntPtr db, byte[] s, int n, out IntPtr st, IntPtr t);
        [DllImport(Sql)] static extern int sqlite3_bind_int64(IntPtr st, int i, long v);
        [DllImport(Sql)] static extern int sqlite3_busy_timeout(IntPtr db, int ms);
        [DllImport(Sql)] static extern int sqlite3_step(IntPtr st);
        [DllImport(Sql)] static extern IntPtr sqlite3_column_blob(IntPtr st, int i);
        [DllImport(Sql)] static extern int sqlite3_column_bytes(IntPtr st, int i);
        [DllImport(Sql)] static extern int sqlite3_finalize(IntPtr st);
        [DllImport(Sql)] static extern int sqlite3_close(IntPtr db);
        static byte[] Z(string s) { return Encoding.UTF8.GetBytes(s + "\0"); }

        public sealed class Way { public string Launch = "", Kind = ""; public bool Found; }
        public static Way Read(uint id)
        {
            IntPtr db = IntPtr.Zero, st = IntPtr.Zero; string f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Notifications\wpndatabase.db");
            try
            {
                if (sqlite3_open_v2(Z(f), out db, 1, IntPtr.Zero) != 0) return new Way(); sqlite3_busy_timeout(db, 60);   // 1 = only reading
                if (sqlite3_prepare_v2(db, Z("select Payload from Notification where Id=? and Type='toast'"), -1, out st, IntPtr.Zero) != 0) return new Way(); sqlite3_bind_int64(st, 1, id); if (sqlite3_step(st) != 100) return new Way();
                int n = sqlite3_column_bytes(st, 0); if (n <= 0 || n > 200000) return new Way(); var b = new byte[n]; Marshal.Copy(sqlite3_column_blob(st, 0), b, 0, n); return Parse(Encoding.UTF8.GetString(b));
            }
            catch (Exception e) { Log.Write("notification click: " + e.GetType().Name); return new Way(); }
            finally { if (st != IntPtr.Zero) sqlite3_finalize(st); if (db != IntPtr.Zero) sqlite3_close(db); }
        }
        internal static Way Parse(string xml)
        {
            try { var d = new XmlDocument { XmlResolver = null }; d.LoadXml(xml.TrimEnd('\0').TrimStart('\uFEFF')); XmlElement r = d.DocumentElement; if (r == null || r.Name != "toast") return new Way(); return new Way { Found = true, Launch = r.GetAttribute("launch"), Kind = r.GetAttribute("activationType").ToLowerInvariant() }; } catch (XmlException) { return new Way(); }
        }
        // Addresses an app may send you to. Files and programs on this PC are not among them.
        internal static bool Safe(string s) { Uri u; return Uri.TryCreate(s, UriKind.Absolute, out u) && !u.IsFile && !u.IsUnc && u.Scheme.Length > 1 && Array.IndexOf(new[] { "file", "javascript", "data", "vbscript", "shell", "search-ms", "ms-msdt", "ms-appinstaller" }, u.Scheme.ToLowerInvariant()) < 0; }

        [ComImport, Guid("53E31837-6600-4A81-9395-75CFFE746F94"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ICallback { [PreserveSig] int Activate([MarshalAs(UnmanagedType.LPWStr)] string app, [MarshalAs(UnmanagedType.LPWStr)] string args, IntPtr data, uint count); }
        [DllImport("ole32.dll")] static extern int CoCreateInstance(ref Guid c, IntPtr o, int ctx, ref Guid i, out IntPtr p);
        [DllImport("ole32.dll")] static extern int CoAllowSetForegroundWindow(IntPtr p, IntPtr r);
        [StructLayout(LayoutKind.Sequential, Pack = 4)] struct KEY { public Guid F; public int Id; }
        [StructLayout(LayoutKind.Explicit, Size = 24)] struct VAR { [FieldOffset(0)] public short T; [FieldOffset(8)] public IntPtr P; }
        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IStore { [PreserveSig] int GetCount(out int n); [PreserveSig] int GetAt(int i, out KEY k); [PreserveSig] int GetValue(ref KEY k, out VAR v); }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHGetPropertyStoreFromParsingName(string f, IntPtr b, int flags, ref Guid i, [MarshalAs(UnmanagedType.Interface)] out IStore s);
        [DllImport("ole32.dll")] static extern int PropVariantClear(ref VAR v);
        static readonly Guid model = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"); static Dictionary<string, Guid> known; static readonly object gate = new object();

        // Who answers for an app: written in its shortcut in the Start menu, or in the registry.
        internal static Guid Answers(string app)
        {
            foreach (var root in new[] { Microsoft.Win32.Registry.CurrentUser, Microsoft.Win32.Registry.LocalMachine }) try { using (var k = root.OpenSubKey(@"Software\Classes\AppUserModelId\" + app)) { Guid g; if (k != null && Guid.TryParse(k.GetValue("CustomActivator") as string, out g)) return g; } } catch (Exception) { }
            lock (gate)
            {
                Guid r; if (known != null && known.TryGetValue(app, out r)) return r; var l = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
                foreach (var d in new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms }) try { foreach (string f in Directory.GetFiles(Environment.GetFolderPath(d), "*.lnk", SearchOption.AllDirectories)) { string id; Guid g; if (Link(f, out id, out g)) l[id] = g; } } catch (Exception e) { Log.Write("notification click: " + e.GetType().Name); }
                known = l; return known.TryGetValue(app, out r) ? r : Guid.Empty;
            }
        }
        static bool Link(string f, out string id, out Guid g)
        {
            id = null; g = Guid.Empty; IStore s; Guid i = typeof(IStore).GUID; if (SHGetPropertyStoreFromParsingName(f, IntPtr.Zero, 0, ref i, out s) != 0 || s == null) return false;
            try { VAR v; var k = new KEY { F = model, Id = 26 }; if (s.GetValue(ref k, out v) != 0) return false; if (v.T == 72 && v.P != IntPtr.Zero) g = (Guid)Marshal.PtrToStructure(v.P, typeof(Guid)); PropVariantClear(ref v); if (g == Guid.Empty) return false; k.Id = 5; if (s.GetValue(ref k, out v) != 0) return false; if (v.T == 31 && v.P != IntPtr.Zero) id = Marshal.PtrToStringUni(v.P); PropVariantClear(ref v); return !string.IsNullOrEmpty(id); }
            finally { Marshal.ReleaseComObject(s); }
        }
        // True when the app took it. Not on the UI thread: an app that is not running is started for this.
        public static bool Tell(string app, string args)
        {
            Guid c = Answers(app), i = typeof(ICallback).GUID; if (c == Guid.Empty) return false; IntPtr p; int r = CoCreateInstance(ref c, IntPtr.Zero, 4, ref i, out p); if (r != 0 || p == IntPtr.Zero) { Log.Write("notification click: the app does not answer 0x" + r.ToString("X8")); return false; }
            try { CoAllowSetForegroundWindow(p, IntPtr.Zero); var o = (ICallback)Marshal.GetObjectForIUnknown(p); r = o.Activate(app, args, IntPtr.Zero, 0); Marshal.ReleaseComObject(o); return r >= 0; } finally { Marshal.Release(p); }
        }
    }
}

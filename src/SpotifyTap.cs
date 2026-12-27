using System; using System.Linq; using System.Runtime.InteropServices;
namespace Halo
{
    // Presses the play button on the page of Spotify's DJ by way of Windows' accessibility, as a screen reader does: opening the address alone only shows the page. Nothing else is ever pressed.
    static class SpotifyTap
    {
        [ComImport, Guid("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IUia { void a(); void b(); void c(); [PreserveSig] int FromHandle(IntPtr h, out IPart e); void d(); void e(); void f(); void g(); void h(); void i(); void j(); void k(); void l(); void m(); void n(); void o(); void p(); void q(); void r(); void s(); [PreserveSig] int Where(int id, [MarshalAs(UnmanagedType.Struct)] object v, [MarshalAs(UnmanagedType.IUnknown)] out object c); }
        [ComImport, Guid("d22108aa-8ac5-49a5-837b-37bbb3d7591e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPart { void a(); void b(); void c(); [PreserveSig] int All(int scope, [MarshalAs(UnmanagedType.IUnknown)] object what, out IParts l); void d(); void e(); void f(); [PreserveSig] int Now(int id, [MarshalAs(UnmanagedType.Struct)] out object v); void g(); void h(); void i(); void j(); void k(); [PreserveSig] int Pattern(int id, [MarshalAs(UnmanagedType.IUnknown)] out object p); }
        [ComImport, Guid("14314595-b4bc-4055-95f2-58f2e42c9855"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IParts { [PreserveSig] int Count(out int n); [PreserveSig] int At(int i, out IPart e); }
        [ComImport, Guid("fb377fbe-8ea6-46d5-9c73-6499642d3059"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IInvoke { [PreserveSig] int Invoke(); }
        static readonly string[] play = { "play", "afspelen", "abspielen", "lire", "lecture", "reproducir", "riproduci", "reproduzir", "spela", "spill", "afspil" }, pause = { "pause", "pauze", "pauzeren", "pausieren", "pausar", "pausa" };
        public static bool Owner(IntPtr h) { string p, id; N.Process(N.Pid(h), out p, out id); return p.EndsWith("\\spotify.exe", StringComparison.OrdinalIgnoreCase); }
        internal static int Word(string s) { var w = (s ?? "").ToLowerInvariant().Split(' '); return w.Length > 4 || !w.Contains("dj") ? 0 : w.Any(pause.Contains) ? 2 : w.Any(play.Contains) ? 1 : 0; }   // 1 its play button, 2 it plays already
        // True: the DJ plays. Not on the UI thread.
        public static bool Dj(IntPtr h)
        {
            var u = (IUia)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("ff48dba4-60ef-4201-aa87-54103eef594e"))); IPart root; object button; IParts l; int n; if (u.FromHandle(h, out root) != 0 || root == null || u.Where(30003, 50000, out button) != 0 || root.All(4, button, out l) != 0 || l == null || l.Count(out n) != 0) return false;
            for (int i = 0; i < n && i < 1500; i++) { IPart p; object name, t; if (l.At(i, out p) != 0 || p.Now(30005, out name) != 0) continue; int w = Word(name as string); if (w == 2) return true; if (w == 1 && p.Pattern(10000, out t) == 0 && t is IInvoke && ((IInvoke)t).Invoke() == 0) return true; } return false;
        }
    }
}

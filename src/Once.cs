using System; using System.IO; using System.Runtime.InteropServices; using Microsoft.Win32;
namespace Halo
{
    // Small things of Windows that Halo sets once and gives back when it goes.
    public class OnceSet { public bool Sonar { get; set; } public bool SonarWas { get; set; } public bool Find { get; set; } public bool Own { get; set; } }
    public partial class Config { OnceSet once; public OnceSet Once { get { return once ?? (once = new OnceSet()); } set { once = value; } } }
    static class Once
    {
        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)] static extern bool Get(uint a, uint n, out int v, uint f); [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)] static extern bool Set(uint a, uint n, IntPtr v, uint f);
        public static void Begin()
        {
            if (App.Preview) return; OnceSet o = Config.Now.Once;
            // the circles around the pointer when Ctrl is pressed: off, until somebody switches them on in the settings
            if (!o.Sonar) { int on; if (Get(0x101C, 0, out on, 0)) { o.SonarWas = on != 0; o.Sonar = true; if (on != 0) Set(0x101D, 0, IntPtr.Zero, 3); Config.Save(); } } PointerRing.Begin();
            System.Threading.Tasks.Task.Run(new Action(NoGame));
        }
        // Windows keeps a list of programs that it takes for games. Halo is none. Only entries with the path of this very program go.
        static void NoGame()
        {
            try
            {
                string me = Install.Me; using (var k = Registry.CurrentUser.OpenSubKey(@"System\GameConfigStore\Children", true)) if (k != null) foreach (string n in k.GetSubKeyNames()) { bool mine; using (var c = k.OpenSubKey(n)) mine = c != null && string.Equals(c.GetValue("MatchedExeFullPath") as string, me, StringComparison.OrdinalIgnoreCase); if (mine) { k.DeleteSubKeyTree(n, false); Log.Write("Windows no longer takes Halo for a game"); } }
            }
            catch (Exception e) { Log.Write("game list: " + e.Message); }
        }
        // Uninstall and "halo windows" (found by SlimBack).
        static void GiveBack()
        {
            if (App.Preview) return; OnceSet o = Config.Now.Once; if (o.Sonar && o.SonarWas) Set(0x101D, 0, new IntPtr(1), 3); o.Sonar = false;
            foreach (Action a in new Action[] { LockShow.Back, GameBoost.Back, () => LockPicture.Give(), Pointers.Back, Lights.Back, () => ToolPast.BackAll(), () => { if (SignIn.Installed) SignIn.Ask(false); } }) try { a(); } catch (Exception e) { Log.Write("back: " + e.Message); }
        }
    }
}

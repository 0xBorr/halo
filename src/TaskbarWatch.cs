using System; using System.Diagnostics; using System.Threading; using System.Windows.Threading;
namespace Halo
{
    // Explorer brings its taskbar back by itself at some moments: when a bar of another program goes or comes (Halo builds its own again after a new theme or new corners), at a new screen, at sign-in.
    // Halo hears it the moment it happens and hides it again, instead of a second later.
    static class TaskbarWatch
    {
        static uint pid; static IntPtr hook; static readonly N.WinEventProc heard = Heard; static Dispatcher own;
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr h);
        public static void Look()   // UI thread, every second: cheap when nothing changed
        {
            if (App.Preview) return; IntPtr t = Taskbar.Main; uint p = t == IntPtr.Zero ? 0 : N.Pid(t); if (p == pid) return; pid = p;
            if (own == null) { var ready = new ManualResetEvent(false); var th = new Thread(delegate() { own = Dispatcher.CurrentDispatcher; ready.Set(); Dispatcher.Run(); }) { IsBackground = true, Name = "taskbar", Priority = ThreadPriority.AboveNormal }; th.Start(); ready.WaitOne(); }
            own.BeginInvoke(new Action(delegate { if (hook != IntPtr.Zero) UnhookWinEvent(hook); hook = p == 0 ? IntPtr.Zero : N.SetWinEventHook(0x8002, 0x8002, IntPtr.Zero, heard, p, 0, 0); }));
        }
        static void Heard(IntPtr k, uint ev, IntPtr h, int obj, int child, uint th, uint time)
        {
            if (obj != 0 || h == IntPtr.Zero || Taskbar.Wanted || App.Leaving || !Config.Now.HideWindowsTaskbar) return; string c = N.Class(h); if (c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd") N.ShowWindowAsync(h, 0);
        }
    }
}

using System; using System.IO; using System.Threading; using Microsoft.Win32; using WinLock = Windows.System.UserProfile.LockScreen;
namespace Halo
{
    // Halo's picture on Windows' own lock screen, which is also what stands behind the PIN box. Before, this was only done by hand on one PC. The picture that was there is kept and comes back.
    static class LockPicture
    {
        const string Spot = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", Show = @"Software\Microsoft\Windows\CurrentVersion\Lock Screen"; static readonly object gate = new object(); static string Folder { get { return Path.Combine(Config.Dir, "lockscreen"); } } static string Note { get { return Path.Combine(Folder, "picture-before.txt"); } }
        static int Dword(string key, string name) { using (var k = Registry.CurrentUser.OpenSubKey(key)) { object v = k == null ? null : k.GetValue(name); return v is int ? (int)v : -1; } }
        static void Dword(string key, string name, string v) { int n; if (!int.TryParse(v, out n)) return; using (var k = Registry.CurrentUser.CreateSubKey(key)) if (n < 0) k.DeleteValue(name, false); else k.SetValue(name, n, RegistryValueKind.DWord); }
        static void Wait(Windows.Foundation.IAsyncInfo a) { for (int i = 0; a.Status == Windows.Foundation.AsyncStatus.Started; i++) { if (i > 500) { a.Cancel(); throw new TimeoutException("Windows did not answer"); } Thread.Sleep(20); } }
        static bool Ours(string f) { return f != null && f.StartsWith(Folder + "\\halo-", StringComparison.OrdinalIgnoreCase); }
        static string Now() { Uri u = WinLock.OriginalImageFile; return u != null && u.IsFile ? u.LocalPath : ""; }
        static void Use(string file) { var get = Windows.Storage.StorageFile.GetFileFromPathAsync(file); Wait(get); var set = WinLock.SetImageFileAsync(get.GetResults()); Wait(set); set.GetResults(); }

        // Waits quietly until Halo has made its picture, then puts it there once. Whoever chooses another picture afterwards keeps that one.
        public static void Begin()
        {
            if (App.Preview || !Config.Now.LockMore.Picture || File.Exists(Note)) return; var t = new Thread(delegate() { for (int i = 0; i < 240 && !File.Exists(LockArt.Picture(LockArt.PartNow())); i++) Thread.Sleep(5000); Take(); }) { IsBackground = true, Name = "lock picture", Priority = ThreadPriority.BelowNormal }; t.Start();
        }
        public static string Take()
        {
            if (App.Preview) return ""; lock (gate) try
                {
                    string part = LockArt.PartNow(), pic = LockArt.Picture(part), now = Now(); if (!File.Exists(pic)) return "Halo is still painting its picture. Try again in a few minutes"; Directory.CreateDirectory(Folder);
                    if (!File.Exists(Note))
                    {
                        string old = ""; string by = Path.Combine(Folder, "previous.txt"); if (Ours(now)) { if (File.Exists(by)) old = File.ReadAllText(by).Trim(); } else old = Copy();
                        File.WriteAllLines(Note, new[] { old, Dword(Spot, "RotatingLockScreenEnabled").ToString(), Dword(Show, "SlideshowEnabled").ToString() });
                    }
                    if (Dword(Spot, "RotatingLockScreenEnabled") > 0) Dword(Spot, "RotatingLockScreenEnabled", "0"); if (Dword(Show, "SlideshowEnabled") > 0) Dword(Show, "SlideshowEnabled", "0"); Use(pic); Log.Write("lock screen picture: Halo's"); return "";
                }
                catch (Exception e) { Log.Write("lock screen picture: " + e.Message); return "Windows does not allow it on this PC"; }
        }
        // Windows gives the picture itself, also when its file is gone or out of reach.
        static string Copy()
        {
            try { using (var s = WinLock.GetImageStream()) { if (s == null || s.Size == 0 || s.Size > 60000000) return ""; var r = new Windows.Storage.Streams.DataReader(s); var l = r.LoadAsync((uint)s.Size); Wait(l); var b = new byte[r.UnconsumedBufferLength]; r.ReadBytes(b); string f = Path.Combine(Folder, "previous-lockscreen." + (b.Length > 4 && b[0] == 0x89 ? "png" : "jpg")); File.WriteAllBytes(f, b); return f; } }
            catch (Exception e) { Log.Write("lock screen picture, the old one: " + e.Message); return ""; }
        }
        // For the switch and for the uninstaller.
        public static string Give()
        {
            if (App.Preview) return ""; lock (gate) try
                {
                    if (!File.Exists(Note)) return ""; string[] l = File.ReadAllLines(Note); bool mine = Ours(Now()); if (mine && l.Length > 0 && File.Exists(l[0])) Use(l[0]); if (mine && l.Length > 1) Dword(Spot, "RotatingLockScreenEnabled", l[1]); if (mine && l.Length > 2) Dword(Show, "SlideshowEnabled", l[2]); File.Delete(Note); return mine && (l.Length == 0 || !File.Exists(l[0])) ? "The old picture is gone. Choose one in the settings of Windows" : "";
                }
                catch (Exception e) { Log.Write("lock screen picture, back: " + e.Message); return "Windows did not take the old picture"; }
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Halo
{
    // Pictures and checks for --preview only: made-up tray entries, nothing here hosts a tray window or sends a message.
    public static class TrayPreview
    {
        static readonly string[] Paths =
        {
            @"C:\Windows\System32\SecurityHealthSystray.exe", @"C:\Program Files\SteelSeries\GG\SteelSeriesGG.exe", @"C:\Program Files\LGHUB\system_tray\lghub_system_tray.exe", Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + @"\AppData\Local\Medal\current\Medal.exe",
            @"C:\Program Files\NVIDIA Corporation\NvContainer\nvcontainer.exe", Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + @"\AppData\Local\Programs\Opera GX\assistant\browser_assistant.exe", Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + @"\AppData\Local\Microsoft\WindowsApps\iCloudHome-AppX.exe", @"C:\Program Files\Microsoft OneDrive\OneDrive.exe",
            @"C:\Riot Games\Riot Client\RiotClientServices.exe", @"C:\Program Files (x86)\Battle.net\Battle.net.exe", @"F:\SteamLibrary\steamapps\common\wallpaper_engine\wallpaper64.exe", @"C:\Program Files\Portmaster\portmaster.exe",
            @"C:\Program Files\Proton\VPN\v4.4.0\ProtonVPN.Client.exe", @"C:\Program Files\Softdeluxe\Free Download Manager\fdm.exe", @"C:\Program Files (x86)\Steam\steam.exe", Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + @"\AppData\Local\Discord\app-1.0.9275\Discord.exe",
            @"C:\Program Files\Epic Games\Launcher\Portal\Binaries\Win64\EpicGamesLauncher.exe", @"C:\Nowhere\Fabrikam.exe", @"C:\Program Files\Riot Vanguard\vgtray.exe", @"C:\Nowhere\Contoso Sync.exe"
        };
        static FrameworkElement Cell(ImageSource s, double size) { var i = new Image { Source = s, Width = size, Height = size, Margin = new Thickness(5) }; RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality); return i; }
        public static void Sheet()
        {
            var all = new WrapPanel(); Action<string, Func<double, ImageSource>> add = (n, pic) => { var row = Ui.Row(); foreach (double d in new[] { 24.0, 44, 88 }) row.Children.Add(Cell(pic(d), d)); all.Children.Add(new Border { Child = Ui.Col(row, Ui.T(n, 11, Ui.Dim, false)), Width = 210, Margin = new Thickness(4) }); };
            foreach (string p in Paths) { string q = p; add(Path.GetFileName(p), d => Icons.For("", q, "", "", d)); } foreach (string k in new[] { "halo", "terminal", "apps" }) { string q = k; add(k, d => Icons.Tile(q, d)); }
            App.Shoot(all, 5 * 218 + 6, 5 * 130, "icons");
        }
        static BitmapSource Small(Color c, bool dot)   // a 16 pixel tray picture
        {
            var v = new DrawingVisual(); using (var d = v.RenderOpen()) { d.DrawRoundedRectangle(new SolidColorBrush(c), null, new Rect(1, 1, 14, 14), 4, 4); d.DrawEllipse(Brushes.White, null, new Point(7, 7), 3, 3); if (dot) d.DrawEllipse(Brushes.Red, null, new Point(12, 12), 4, 4); }
            var b = new RenderTargetBitmap(16, 16, 96, 96, PixelFormats.Pbgra32); b.Render(v); b.Freeze(); return b;
        }
        static void Panel(Bar b, string kind, int n, bool badges, int lit)
        {
            string[] tips = { "Windows Security\nNo actions needed", "", "", "Medal\nRecording ready", "NVIDIA" };
            var l = Paths.Reverse().Take(n).Select((p, i) => new TrayIcon { Serial = i + 1, Path = p, Tip = i < tips.Length ? tips[i] : "", Callback = 1, Added = true, Stamp = 1, Normal = badges ? 5u : 0u }).ToList();
            TrayPanel.Show(b, 1700, kind, () => l.ToList(), s => { string e = l[s - 1].Exe; bool odd = badges && (e == "Discord" || e == "steam"); return new TrayLook { Pic = Small(e == "Discord" ? Color.FromRgb(88, 101, 242) : e.StartsWith("Contoso") ? Colors.Teal : Color.FromRgb(40, 170, 90), odd), Odd = odd }; }, lit);
        }
        public static void Many(Bar b) { Panel(b, "tray-many", 20, true, 2); }
        public static void Few(Bar b) { Panel(b, "tray-few", 3, false, -1); }
        public static void None(Bar b) { Panel(b, "tray-empty", 0, false, -1); }
        public static void Tip() { App.Shoot(new Border { Child = TrayPanel.Words(new TrayIcon { Tip = "Contoso Sync\nUp to date\n3 folders, last checked 14:02", Callback = 1, Path = @"C:\x.exe" }), Background = Ui.B(245, 26, 28, 36), BorderBrush = Ui.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(11, 7, 11, 8), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }, 260, 90, "tray-tip"); }

        // ---- the app's own icon
        static byte[] Ring(int px)   // small sizes: no glow, a thicker ring on whole pixels
        {
            BitmapSource b;
            if (px >= 48) b = (BitmapSource)Icons.Tile("halo", px / 2.0);
            else
            {
                double c = px / 2.0, t = px < 20 ? 2 : px < 32 ? 2.5 : 3.2, r = px * 0.29; var v = new DrawingVisual();
                using (var d = v.RenderOpen())
                {
                    double q = px * 0.23; d.DrawRoundedRectangle(new LinearGradientBrush(Color.FromRgb(44, 48, 64), Color.FromRgb(14, 16, 22), 90), null, new Rect(0, 0, px, px), q, q); d.DrawRoundedRectangle(null, new Pen(new SolidColorBrush(Color.FromArgb(46, 255, 255, 255)), 1), new Rect(0.5, 0.5, px - 1, px - 1), q - 0.5, q - 0.5);
                    var g = new LinearGradientBrush { StartPoint = new Point(0.1, 0), EndPoint = new Point(0.9, 1) }; g.GradientStops.Add(new GradientStop(Colors.White, 0)); g.GradientStops.Add(new GradientStop(Color.FromRgb(168, 196, 255), 0.45)); g.GradientStops.Add(new GradientStop(Color.FromRgb(255, 178, 140), 1));
                    d.DrawEllipse(null, new Pen(g, t), new Point(c, c), r, r); if (px >= 20) d.DrawEllipse(Brushes.White, null, new Point(c + r * 0.616, c - r * 0.788), t * 0.9, t * 0.9);
                }
                var o = new RenderTargetBitmap(px, px, 96, 96, PixelFormats.Pbgra32); o.Render(v); b = o;
            }
            var s = new FormatConvertedBitmap(b, PixelFormats.Bgra32, null, 0); var a = new byte[px * px * 4]; s.CopyPixels(a, px * 4, 0); return a;
        }
        public static void Ico(string file)
        {
            int[] z = { 16, 20, 24, 32, 48, 64, 128, 256 }; var pics = new List<byte[]>(); var row = Ui.Row();
            foreach (int n in z)
            {
                byte[] a = Ring(n); var src = BitmapSource.Create(n, n, 96, 96, PixelFormats.Bgra32, null, a, n * 4); var m = new MemoryStream(); row.Children.Add(new Image { Source = src, Width = n, Height = n, Margin = new Thickness(6), Stretch = Stretch.None });
                if (n < 48) { var big = new Image { Source = src, Width = n * 6, Height = n * 6, Margin = new Thickness(6) }; RenderOptions.SetBitmapScalingMode(big, BitmapScalingMode.NearestNeighbor); row.Children.Add(big); }
                if (n == 256) { var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(src)); p.Save(m); }
                else { var w = new BinaryWriter(m); w.Write(40); w.Write(n); w.Write(n * 2); w.Write((short)1); w.Write((short)32); w.Write(0); w.Write(n * n * 4); w.Write(new byte[16]); for (int y = n - 1; y >= 0; y--) w.Write(a, y * n * 4, n * 4); w.Write(new byte[(n + 31) / 32 * 4 * n]); }
                pics.Add(m.ToArray());
            }
            using (var w = new BinaryWriter(File.Create(file))) { w.Write((short)0); w.Write((short)1); w.Write((short)z.Length); int at = 6 + 16 * z.Length; for (int i = 0; i < z.Length; i++) { w.Write((byte)z[i]); w.Write((byte)z[i]); w.Write((short)0); w.Write((short)1); w.Write((short)32); w.Write(pics[i].Length); w.Write(at); at += pics[i].Length; } foreach (byte[] p in pics) w.Write(p); }
            App.Shoot(row, 1240, 276, "ico");
        }

        // ---- the list engine with made-up data, in this process only
        [DllImport("user32.dll")] static extern int GetGuiResources(IntPtr p, int kind);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr CreateIcon(IntPtr i, int w, int h, byte planes, byte bpp, byte[] and, byte[] xor);
        public static void Check(string file)
        {
            var o = new StringBuilder(); var owner = new HwndSource(new HwndSourceParameters("HaloTest") { ParentWindow = new IntPtr(-3), WindowStyle = 0 }); IntPtr me = N.GetCurrentProcess(); Tray.Young = 0;   // -3: a message-only window
            Func<int, byte[]> data = msg => { var d = new byte[956]; BitConverter.GetBytes(msg).CopyTo(d, 4); BitConverter.GetBytes(owner.Handle.ToInt32()).CopyTo(d, 12); BitConverter.GetBytes(7).CopyTo(d, 16); BitConverter.GetBytes(3).CopyTo(d, 20); BitConverter.GetBytes(0xC001).CopyTo(d, 24); return d; };   // a callback of 0xC000 and up is never written to tray.txt
            Func<byte, IntPtr> pic = c => { var x = new byte[1024]; for (int i = 0; i < x.Length; i++) x[i] = i % 4 == 3 ? (byte)255 : c; return CreateIcon(IntPtr.Zero, 16, 16, 1, 32, new byte[32], x); };
            Action<int, byte> say = (m, c) => { bool kept = false; IntPtr p = pic(c); Tray.Apply(data(m), true, p, ref kept); if (!kept) DestroyIcon(p); };
            say(0, 10); int id = Tray.Icons()[0].Serial; o.AppendLine("one picture, odd: " + Tray.Look(id).Odd); System.Threading.Thread.Sleep(20); say(1, 90); o.AppendLine("changed, odd: " + Tray.Look(id).Odd); say(1, 10); o.AppendLine("back, odd: " + Tray.Look(id).Odd + ", stamp " + Tray.Icons()[0].Stamp);
            say(1, 20); GC.Collect(); int g = GetGuiResources(me, 0), u = GetGuiResources(me, 1); long mem = GC.GetTotalMemory(true); var t = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 5000; i++) say(1, (byte)i); t.Stop();
            o.AppendLine("5000 updates: GDI " + g + " -> " + GetGuiResources(me, 0) + ", USER " + u + " -> " + GetGuiResources(me, 1) + ", " + (t.Elapsed.TotalMilliseconds / 5).ToString("0") + " us each including making the test icon, managed " + (GC.GetTotalMemory(true) - mem) + " bytes kept");
            t.Restart(); for (int i = 0; i < 2000; i++) Tray.Look(id); o.AppendLine("2000 looks: GDI " + GetGuiResources(me, 0) + ", USER " + GetGuiResources(me, 1) + ", " + (t.Elapsed.TotalMilliseconds / 2).ToString("0") + " us each");
            for (int i = 0; i < 300; i++) { bool k = false; Tray.Apply(data(2), true, IntPtr.Zero, ref k); say(0, 10); } o.AppendLine("300 remove and add: GDI " + GetGuiResources(me, 0) + ", USER " + GetGuiResources(me, 1) + ", icons " + Tray.Icons().Count); say(1, 90); o.AppendLine("remembered everyday picture after re-adding, odd: " + Tray.Look(Tray.Icons()[0].Serial).Odd);
            foreach (string s in new[] { "Contoso Sync\u00AE Tray - connected", "Microsoft Teams", "Free Download Manager 6", "Logitech G HUB: 3 devices", "foo.exe" }) o.AppendLine(s + " -> " + TrayPanel.Tidy(s));
            bool z = false; Tray.Apply(data(2), true, IntPtr.Zero, ref z); owner.Dispose(); File.WriteAllText(file, o.ToString());
        }
    }
}

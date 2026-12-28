using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Linq; using System.Runtime.InteropServices; using System.Security.Cryptography; using System.Threading.Tasks; using System.Windows; using System.Windows.Controls; using System.Windows.Media; using System.Windows.Media.Imaging;
namespace Halo
{
    // Properties of files, folders and drives, in Halo's own window. Everything slow is read aside.
    class PropsApp : DeskApp
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool DeleteFileW(string p); [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern uint GetFileAttributesW(string p); [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern uint GetCompressedFileSizeW(string p, out uint high);
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct INFO { public IntPtr Icon; public int Index; public uint Attr; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string Type; } [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SHGetFileInfoW(string p, uint attr, ref INFO i, int cb, uint f);
        readonly List<string> all; readonly string dir; readonly List<string> names; volatile bool dead; readonly StackPanel page = new StackPanel { Margin = new Thickness(16, 0, 16, 18) };
        public PropsApp(string d, List<string> n)
        {
            dir = d; names = n; all = n.Count == 0 ? new List<string> { d } : n.Select(x => Fp.Join(d, x)).ToList(); Name = "Properties"; Size = new Size(470, 640); Least = new Size(400, 420); SetPaint.Fresh(); Body = new SetScroll(page); try { Make(); } catch (Exception e) { Log.Write("properties: " + e.Message); page.Children.Add(Card(new SetLine("\uE7BA", "This could not be read", e.Message, null))); }
        }
        public override void Leave() { dead = true; }
        static new Border Card(params UIElement[] rows) { var s = new StackPanel(); foreach (UIElement r in rows.Where(x => x != null)) { if (s.Children.Count > 0) s.Children.Add(new Border { Height = 1, Background = SetPaint.Hair, Margin = new Thickness(16, 0, 16, 0) }); s.Children.Add(r); } return new Border { Child = s, Background = SetHalo.Glass, BorderBrush = SetHalo.Rim, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(16), Margin = new Thickness(0, 0, 0, 12) }; }
        void Later<T>(Func<T> read, Action<T> show) { if (App.Preview) { try { show(read()); } catch (Exception) { } return; } Task.Run(read).ContinueWith(t => Application.Current.Dispatcher.BeginInvoke(new Action(delegate { if (t.IsFaulted) { Log.Write("properties: " + t.Exception.InnerException.GetType().Name); return; } if (!dead) show(t.Result); }))); }
        static string When(DateTime d) { return d.Year < 1980 ? "Unknown" : d.ToString("d MMMM yyyy, HH:mm"); }
        internal static string Both(long n) { return Fp.Size(n) + (n >= 1024 ? "  (" + n.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture) + " bytes)" : ""); }
        class Sum { public long Bytes, Disk; public int Files, Folders; public bool Shut; }
        // Links to other places are not followed, so nothing is counted twice and it always ends.
        Sum Count(IEnumerable<string> from)
        {
            var s = new Sum(); var todo = new Stack<string>(); Action<string, uint> one = (p, a) => { if ((a & 0x400) != 0 && (a & 0x10) != 0) return; if ((a & 0x10) != 0) { todo.Push(p); return; } try { s.Bytes += new FileInfo(p).Length; uint hi, lo = GetCompressedFileSizeW(p, out hi); if (lo != 0xFFFFFFFF) s.Disk += (long)hi << 32 | lo; s.Files++; } catch (Exception) { s.Shut = true; } };
            foreach (string p in from) { uint a = GetFileAttributesW(p); if (a != 0xFFFFFFFF) one(p, a); } int top = todo.Count; while (todo.Count > 0 && !dead) { string d = todo.Pop(); s.Folders++; try { foreach (FileSystemInfo i in new DirectoryInfo(d).EnumerateFileSystemInfos()) one(i.FullName, (uint)i.Attributes); } catch (Exception) { s.Shut = true; } } s.Folders = Math.Max(0, s.Folders - (from.Count() == 1 ? top : 0)); return s;
        }
        static void Copy(string s) { try { Clipboard.SetDataObject(s, true); } catch (Exception) { } }
        void Make()
        {
            string p = all[0], drive = Path.GetPathRoot(p); bool one = all.Count == 1, folder = one && Directory.Exists(p), root = one && string.Equals(p.TrimEnd('\\'), (drive ?? "").TrimEnd('\\'), StringComparison.OrdinalIgnoreCase); string ext = folder ? "" : Fp.Ext(p).ToLowerInvariant();
            var pic = new Image { Width = 52, Height = 52 }; RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality); if (folder || !one) pic.Source = FileArt.Folder; var name = Ui.T(one ? root ? p : Fp.Name(p) : all.Count + " items", 19, null, true); name.TextWrapping = TextWrapping.Wrap; name.MaxHeight = 76; name.MaxWidth = 340; var kind = Ui.T(one ? root ? "Drive" : folder ? "Folder" : "File" : "In " + Fp.Name(dir), 12.5, SetPaint.Quiet, false).At(0, 3, 0, 0); var words = Ui.Col(name, kind); words.VerticalAlignment = VerticalAlignment.Center; words.Margin = new Thickness(16, 0, 0, 0); page.Children.Add(Ui.Row(pic, words).At(6, 4, 0, 18));
            if (one && !folder) Later(() => { BitmapSource s = null; if (!App.Preview) s = N.Icon(p, 64) as BitmapSource; return s; }, s => { if (s != null) pic.Source = s; }); if (one && !root) Later(() => { var i = new INFO(); return SHGetFileInfoW(p, 0, ref i, Marshal.SizeOf(typeof(INFO)), 0x400) == IntPtr.Zero ? null : i.Type; }, s => { if (!string.IsNullOrEmpty(s)) kind.Text = s; });
            if (root) { Drive(p); return; }
            // ---- where and how big
            var size = new SetLine("\uE7B8", "Size", "Counting\u2026", null); string home = one ? Fp.Parent(p) : dir; var place = new SetLine("\uE8B7", "Where", home, SetTap.Button("Open", () => Files.Open(home), 0)); var holds = folder || !one ? new SetLine("\uE8A9", "Holds", "Counting\u2026", null) : null; page.Children.Add(Card(place, size, holds));
            Later(() => Count(all), s => { size.Say(Both(s.Bytes) + (s.Disk > 0 && s.Disk != s.Bytes && s.Disk < s.Bytes * 0.9 ? "\nTakes " + Fp.Size(s.Disk) + " on this disk" : "")); if (holds != null) holds.Say(Fp.Count(s.Files, "file") + ", " + Fp.Count(s.Folders, "folder") + (s.Shut ? ". Some of it may not be read" : "")); });
            if (one) { FileSystemInfo i = folder ? (FileSystemInfo)new DirectoryInfo(p) : new FileInfo(p); page.Children.Add(Card(new SetLine("\uE787", "Made", When(i.CreationTime), null), new SetLine("\uE70F", "Changed", When(i.LastWriteTime), null), folder ? null : new SetLine("\uE81C", "Last opened", When(i.LastAccessTime), null))); }
            // ---- what kind of thing it is
            var more = new StackPanel(); page.Children.Add(more); Action<UIElement[]> add = r => { if (r.Any(x => x != null)) more.Children.Add(Card(r)); };
            if (one && ext == ".lnk") Later(() => Sh.Target(p), t => { if (!string.IsNullOrEmpty(t)) add(new UIElement[] { new SetLine("\uE71B", "Leads to", t, SetTap.Button("Show", () => FileRun.Reveal(t, true, m => { }), 0)) }); });
            if (one && (ext == ".exe" || ext == ".dll" || ext == ".msi" || ext == ".sys")) Later(() => FileVersionInfo.GetVersionInfo(p), v => add(new UIElement[] { string.IsNullOrEmpty(v.FileDescription) ? null : new SetLine("\uE946", "What it is", v.FileDescription, null), string.IsNullOrEmpty(v.FileVersion) ? null : new SetLine("\uE8EC", "Version", v.FileVersion, null), string.IsNullOrEmpty(v.CompanyName) ? null : new SetLine("\uE77B", "Maker, as the file says itself", v.CompanyName, null) }));
            if (one && new[] { ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".tif", ".tiff", ".webp", ".heic" }.Contains(ext)) Later(() => { using (var s = File.OpenRead(p)) { var f = BitmapDecoder.Create(s, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0]; return f.PixelWidth + " \u00D7 " + f.PixelHeight + " pixels"; } }, s => add(new UIElement[] { new SetLine("\uE91B", "Picture", s, null) }));
            // ---- what can be changed
            var set = new List<UIElement>(); set.Add(Mark("\uE72E", "Read only", "It can be opened, but not changed by accident", FileAttributes.ReadOnly, folder)); set.Add(Mark("\uE7B3", "Hidden", "Only seen when you show hidden files", FileAttributes.Hidden, false)); if (one && !folder && ext != ".exe" && ext != ".lnk") set.Add(new SetLine("\uE7AC", "Opens with", "Choose another app for it", SetTap.Button("Change", () => FileRun.OpenWith(p, m => { }), 0))); page.Children.Add(Card(set.ToArray()));
            if (one && !folder)
            {
                string zone = p + ":Zone.Identifier"; var sum = new SetLine("\uE928", "Fingerprint", "SHA-256, to compare a download with the one its maker names", null); SetTap b = null; b = SetTap.Button("Work out", delegate { b.IsHitTestVisible = false; b.Opacity = 0.5; sum.Say("Reading the file\u2026"); Later(() => { using (var h = SHA256.Create()) using (var s = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 20)) return BitConverter.ToString(h.ComputeHash(s)).Replace("-", ""); }, t => { sum.Say(t + "\nCopied"); Copy(t); }); }, 0); sum.Beside2(b);
                SetLine net = null; if (!App.Preview && GetFileAttributesW(zone) != 0xFFFFFFFF) { SetTap go = null; go = SetTap.Button("Trust it", delegate { if (DeleteFileW(zone)) { net.Say("You trust this file now"); go.Visibility = Visibility.Collapsed; } else net.Say("That did not work"); }, 2); net = new SetLine("\uE774", "From the internet", "Windows asks before it opens this. Only trust it when you know where it came from", go); } page.Children.Add(Card(net, sum));
            }
            page.Children.Add(Card(new SetLine("\uE8C8", "Path", string.Join("\n", all.Take(4)) + (all.Count > 4 ? "\nand " + (all.Count - 4) + " more" : ""), SetTap.Button("Copy", () => Copy(string.Join("\r\n", all)), 0)), new SetLine("\uE77B", "Who may use it", "Permissions, older versions and signatures are only in the window of Windows", SetTap.Button("Open", () => ShellHost.PlainProperties(dir, names, c => { }), 0))));
        }
        SetLine Mark(string glyph, string title, string sub, FileAttributes a, bool skip)
        {
            if (skip) return null; Func<bool> on = () => all.All(p => (GetFileAttributesW(p) & (uint)a) != 0 && GetFileAttributesW(p) != 0xFFFFFFFF); SetLine l = null; l = new SetLine(glyph, title, sub, new SetToggle(on, v => { try { foreach (string p in all) { FileAttributes n = File.GetAttributes(p); File.SetAttributes(p, v ? n | a : n & ~a); } l.Say(sub); } catch (Exception) { l.Say("Windows does not let you change this here"); } })); return l;
        }
        void Drive(string p)
        {
            DriveInfo d = new DriveInfo(p); if (!d.IsReady) { page.Children.Add(Card(new SetLine("\uEDA2", "Not ready", "There is nothing in this drive, or it does not answer", null))); return; } double part = d.TotalSize > 0 ? 1 - d.TotalFreeSpace / (double)d.TotalSize : 0;
            var bar = new Grid { Height = 8, Margin = new Thickness(16, 16, 16, 4) }; bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.001, part), GridUnitType.Star) }); bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.001, 1 - part), GridUnitType.Star) }); var back = new Border { Background = SetPaint.Well, CornerRadius = new CornerRadius(4) }; Grid.SetColumnSpan(back, 2); bar.Children.Add(back); bar.Children.Add(new Border { Background = part > 0.9 ? SetPaint.Danger : SetPaint.Accent, CornerRadius = new CornerRadius(4) });
            var c = Card(new SetLine("\uEDA2", "Free", Both(d.TotalFreeSpace), null), new SetLine("\uE7B8", "In use", Both(d.TotalSize - d.TotalFreeSpace), null), new SetLine("\uE950", "Whole drive", Both(d.TotalSize), null)); ((StackPanel)c.Child).Children.Insert(0, bar); page.Children.Add(c);
            page.Children.Add(Card(new SetLine("\uE8EC", "Name", d.VolumeLabel == "" ? "No name" : d.VolumeLabel, null), new SetLine("\uE946", "File system", d.DriveFormat, null), new SetLine("\uE74D", "Free up space", "Old files that nobody needs", SetTap.Button("Open", () => SettingsHub.Open("apps", "Free up space"), 0)), new SetLine("\uE77B", "Sharing and permissions", "Only in the window of Windows", SetTap.Button("Open", () => ShellHost.PlainProperties(dir, names, x => { }), 0))));
        }
        // False: not something Halo can show, such as a place that is not a folder.
        public static bool Open(string dir, List<string> names)
        {
            if (App.Preview || string.IsNullOrEmpty(dir)) return false; foreach (string n in names.DefaultIfEmpty("").Take(200)) { string p = n == "" ? dir : Fp.Join(dir, n); if (Fp.Odd(p) || GetFileAttributesW(p) == 0xFFFFFFFF && Path.GetPathRoot(p) != p) return false; } DeskWindow.Extra(new PropsApp(dir, names)); return true;
        }
        public static void Checks(Dictionary<string, Action> tests)
        {
            tests["props"] = delegate
            {
                string d = Path.Combine(App.outDir, "props-example"); Directory.CreateDirectory(Path.Combine(d, "in")); File.WriteAllText(Path.Combine(d, "letter.txt"), new string('a', 5000)); File.WriteAllText(Path.Combine(d, "in", "b.txt"), "bb");
                foreach (var x in new[] { new { Id = "file", A = new PropsApp(d, new List<string> { "letter.txt" }) }, new { Id = "folder", A = new PropsApp(d, new List<string>()) }, new { Id = "drive", A = new PropsApp(Path.GetPathRoot(d), new List<string>()) } }) { var root = new Border { Width = 470, Height = 860, Background = Ui.B(235, 20, 22, 29), Child = DeskWindow.Frame(x.A, null, null, null) }; System.Windows.Documents.TextElement.SetForeground(root, Ui.White); App.Shoot(root, 470, 860, "props-" + x.Id); }
            };
            tests["thirteen-check"] = delegate
            {
                var o = new System.Text.StringBuilder(); int bad = 0; Action<string, bool> ok = (n, r) => { if (!r) bad++; o.AppendLine((r ? "ok    " : "FAIL  ") + n); }; WinFit.Check(ok); ShellMenu.Check(ok); Presence.Check(ok);
                ok("properties: size in words", Both(500) == "500 B" && Both(5000).Contains("5,000 bytes")); string d = Path.Combine(App.outDir, "props-count"); Directory.CreateDirectory(Path.Combine(d, "in")); File.WriteAllText(Path.Combine(d, "a.txt"), "aaaa"); File.WriteAllText(Path.Combine(d, "in", "b.txt"), "bb"); var a = new PropsApp(d, new List<string>()); Sum s = a.Count(new List<string> { d }); ok("properties: counts a folder", s.Bytes == 6 && s.Files == 2 && s.Folders == 1);
                o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); File.WriteAllText(Path.Combine(App.outDir, "thirteen-check.txt"), o.ToString());
            };
        }
    }
}

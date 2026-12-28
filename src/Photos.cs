using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Windows; using System.Windows.Controls; using System.Windows.Input; using System.Windows.Media; using System.Windows.Media.Imaging;
namespace Halo
{
    // Looks at a picture and the others in its folder. Only reads: the file itself never changes.
    class PhotosApp : DeskApp
    {
        internal static readonly string[] Kinds = { ".jpg", ".jpeg", ".jfif", ".png", ".bmp", ".tif", ".tiff" }; internal static PhotosApp Current;
        readonly Image pic = new Image { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly }; readonly TextBlock name = Ui.T("", 12.5, Ui.Dim, false), none = Ui.T("No pictures here yet", 14, Ui.Dim, false); readonly MatrixTransform at = new MatrixTransform(); readonly Grid room = new Grid { ClipToBounds = true, Background = Ui.Clear }; List<string> all = new List<string>(); int i = -1; int turn; Point grab; bool held;
        public int Count { get { return all.Count; } } public string File1 { get { return i < 0 ? "" : all[i]; } } public bool Shown { get { return pic.Source != null; } }
        public PhotosApp(string file)
        {
            Name = "Photos"; Size = new Size(1040, 720); Least = new Size(520, 360); none.HorizontalAlignment = HorizontalAlignment.Center; none.VerticalAlignment = VerticalAlignment.Center; RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality); pic.RenderTransform = at; room.Children.Add(none); room.Children.Add(pic); var all1 = new DockPanel { Margin = new Thickness(14, 0, 14, 14) }; Border offer = HaloKinds.Offer(HaloKinds.Pictures); if (offer != null) { DockPanel.SetDock(offer, System.Windows.Controls.Dock.Top); all1.Children.Add(offer); } all1.Children.Add(room); Body = all1;
            room.MouseWheel += delegate(object s, MouseWheelEventArgs e) { Zoom(e.Delta > 0 ? 1.2 : 1 / 1.2, e.GetPosition(pic)); e.Handled = true; }; room.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { if (e.ClickCount == 2) { at.Matrix = Matrix.Identity; return; } held = true; grab = e.GetPosition(room); room.CaptureMouse(); }; room.MouseLeftButtonUp += delegate { held = false; room.ReleaseMouseCapture(); };
            room.MouseMove += delegate(object s, MouseEventArgs e) { if (!held || at.Matrix.M11 <= 1.001) return; Point p = e.GetPosition(room); Matrix m = at.Matrix; m.Translate(p.X - grab.X, p.Y - grab.Y); at.Matrix = m; grab = p; }; Load(file);
        }
        internal static bool Is(string f) { return f != null && Kinds.Contains(Path.GetExtension(f).ToLowerInvariant()); }
        void Zoom(double k, Point p) { Matrix m = at.Matrix; if (m.M11 * k > 20) return; if (m.M11 * k <= 1.001) { at.Matrix = Matrix.Identity; return; } m.ScaleAtPrepend(k, k, p.X, p.Y); at.Matrix = m; }
        static string Newest() { try { string d = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures); return new[] { d }.Concat(Directory.GetDirectories(d)).SelectMany(x => { try { return Directory.GetFiles(x); } catch (Exception) { return new string[0]; } }).Where(Is).OrderByDescending(x => File.GetLastWriteTimeUtc(x)).FirstOrDefault(); } catch (Exception) { return null; } }
        public void Load(string f)
        {
            if (f == null) f = Newest(); if (f != null) f = Path.GetFullPath(f); all = new List<string>(); i = -1; if (f != null) try { all = Directory.GetFiles(Path.GetDirectoryName(f)).Where(Is).OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase).ToList(); i = all.FindIndex(x => x.Equals(f, StringComparison.OrdinalIgnoreCase)); } catch (Exception e) { Log.Write("photos: " + e.Message); } Draw();
        }
        internal static BitmapSource Read(string f)
        {
            int way = 1; using (var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                var d = BitmapDecoder.Create(s, BitmapCreateOptions.PreservePixelFormat | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad); BitmapSource b = d.Frames[0]; try { var m = b.Metadata as BitmapMetadata; object o = m == null ? null : m.GetQuery("System.Photo.Orientation"); if (o != null) way = Convert.ToInt32(o); } catch (Exception) { }
                int deg = way == 3 ? 180 : way == 6 ? 90 : way == 8 ? 270 : 0; if (deg != 0) b = new TransformedBitmap(b, new RotateTransform(deg)); b.Freeze(); return b;
            }
        }
        void Draw() { at.Matrix = Matrix.Identity; turn = 0; pic.LayoutTransform = null; pic.Source = null; if (i >= 0) try { pic.Source = Read(all[i]); } catch (Exception) { } none.Text = i < 0 ? "No pictures here yet" : "This picture cannot be shown"; none.Visibility = Shown ? Visibility.Collapsed : Visibility.Visible; name.Text = i < 0 ? "" : Path.GetFileName(all[i]) + "     " + (i + 1) + " of " + all.Count; }
        public void Step(int d) { if (all.Count < 2) return; i = (i + d + all.Count) % all.Count; Draw(); }
        void Turn() { turn = (turn + 90) % 360; at.Matrix = Matrix.Identity; pic.LayoutTransform = new RotateTransform(turn); }
        public override void Tools(DockPanel top)
        {
            Tool(top, "\uE76B", "Previous", () => Step(-1)); Tool(top, "\uE76C", "Next", () => Step(1)); Tool(top, "\uE7AD", "Turn (only on screen)", Turn); Tool(top, "\uE8C8", "Copy the picture (Ctrl+C)", Copy); name.VerticalAlignment = VerticalAlignment.Center; name.Margin = new Thickness(10, 0, 0, 0); name.MaxWidth = 460; name.TextTrimming = TextTrimming.CharacterEllipsis; top.Children.Add(name);
        }
        void Copy() { try { if (Shown) Clipboard.SetImage((BitmapSource)pic.Source); } catch (Exception) { } }
        public override bool Key(Key k, ModifierKeys m) { if (k == System.Windows.Input.Key.Left) Step(-1); else if (k == System.Windows.Input.Key.Right) Step(1); else if (k == System.Windows.Input.Key.C && m == ModifierKeys.Control) Copy(); else return false; return true; }
    }
}

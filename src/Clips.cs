using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

// Clipboard history (Win+V). It lives in memory only: nothing here ever writes to disk or to the log, and it is gone when Halo stops.
namespace Halo
{
    public class ClipItem
    {
        public string Text, From = ""; public byte[] Png; public BitmapSource Small; public int W, H; public bool Pinned; public DateTime At = DateTime.Now;
        public long Size { get { return Png != null ? Png.Length + (Small == null ? 0 : Small.PixelWidth * Small.PixelHeight * 4L) : (Text ?? "").Length * 2L; } }
        public bool Same(ClipItem o) { return Png == null ? o.Png == null && Text == o.Text : o.Png != null && Png.Length == o.Png.Length && Png.SequenceEqual(o.Png); }
    }

    // What the reader needs from a clipboard; the tests use an invented one.
    public interface IClipSource { bool Has(string format); int? Number(string format); string Text(); byte[] Picture(out bool png); string From(); }

    public static class ClipRules
    {
        public const int MaxText = 400000, MaxPicture = 5 << 20; public const string Exclude = "ExcludeClipboardContentFromMonitorProcessing", Can = "CanIncludeInClipboardHistory", Ignore = "Clipboard Viewer Ignore";
        // Programs mark passwords with one of these. When in doubt it is left out.
        public static bool Allowed(IClipSource s) { if (s.Has(Exclude) || s.Has(Ignore)) return false; if (!s.Has(Can)) return true; int? n = s.Number(Can); return n.HasValue && n.Value != 0; }
        public static ClipItem Read(IClipSource s)
        {
            if (!Allowed(s)) return null; string t = s.Text(); if (!string.IsNullOrWhiteSpace(t)) return t.Length > MaxText ? null : new ClipItem { Text = t, From = s.From() };
            bool png; byte[] b = s.Picture(out png); if (b == null) return null; return Picture(b, png, s.From());
        }
        internal static ClipItem Picture(byte[] b, bool png, string from)
        {
            BitmapSource p; using (var m = new MemoryStream(png ? b : Bmp(b))) p = BitmapDecoder.Create(m, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
            if (!png) { p = new FormatConvertedBitmap(p, PixelFormats.Bgr24, null, 0); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(p)); using (var o = new MemoryStream()) { e.Save(o); b = o.ToArray(); } }
            if (b.Length > MaxPicture || p.PixelWidth < 1) return null; double k = Math.Min(1, Math.Min(560.0 / p.PixelWidth, 180.0 / p.PixelHeight)); k = Math.Max(k, Math.Max(1.0 / p.PixelWidth, 1.0 / p.PixelHeight)); var small = new WriteableBitmap(new FormatConvertedBitmap(new TransformedBitmap(p, new ScaleTransform(k, k)), PixelFormats.Pbgra32, null, 0)); small.Freeze();
            return new ClipItem { Png = b, Small = small, W = p.PixelWidth, H = p.PixelHeight, From = from };
        }
        // A device independent bitmap is a .bmp file without its first fourteen bytes.
        internal static byte[] Bmp(byte[] dib)
        {
            if (dib.Length < 40) throw new InvalidDataException(); int head = BitConverter.ToInt32(dib, 0), bits = BitConverter.ToInt16(dib, 14), kind = BitConverter.ToInt32(dib, 16), used = BitConverter.ToInt32(dib, 32); if (head < 40 || head > 200 || used < 0 || used > 256) throw new InvalidDataException();
            int at = 14 + head + (head == 40 && kind == 3 ? 12 : 0) + (used > 0 ? used : bits <= 8 ? 1 << bits : 0) * 4; var o = new byte[dib.Length + 14]; o[0] = 0x42; o[1] = 0x4D; BitConverter.GetBytes(o.Length).CopyTo(o, 2); BitConverter.GetBytes(at).CopyTo(o, 10); dib.CopyTo(o, 14); return o;
        }
    }

    // The list and its limits. Newest first; pinned ones are only dropped when the pinned alone are too much.
    public class ClipStore
    {
        public const int Most = 30; public const long Room = 20L << 20; public readonly List<ClipItem> Items = new List<ClipItem>();
        public long Size { get { return Items.Sum(i => i.Size); } }
        public void Add(ClipItem n)
        {
            if (n == null || n.Size > Room) return; ClipItem was = Items.Find(i => i.Same(n)); if (was != null) { Items.Remove(was); n.Pinned = was.Pinned; if (n.From == "Halo") n.From = was.From; } Items.Insert(0, n);
            while (Items.Count > Most || Size > Room) { ClipItem last = Items.FindLast(i => !i.Pinned && i != n) ?? Items[Items.Count - 1]; Items.Remove(last); }
        }
        public void Clear() { if (Items.RemoveAll(i => !i.Pinned) == 0) Items.Clear(); }
        public List<ClipItem> Find(string q)
        {
            q = (q ?? "").Trim(); var l = Items.OrderByDescending(i => i.Pinned).ToList(); if (q == "") return l;
            return l.FindAll(i => i.Text != null ? i.Text.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0 : "picture image afbeelding foto".IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0);
        }
    }

    // The real clipboard, held open only while it is read. Runs on a worker thread.
    class ClipReal : IClipSource, IDisposable
    {
        [DllImport("user32.dll")] static extern bool OpenClipboard(IntPtr h); [DllImport("user32.dll")] static extern bool CloseClipboard(); [DllImport("user32.dll")] static extern IntPtr GetClipboardData(uint f); [DllImport("user32.dll")] static extern bool IsClipboardFormatAvailable(uint f);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterClipboardFormat(string s); [DllImport("user32.dll")] static extern IntPtr GetClipboardOwner(); [DllImport("kernel32.dll")] static extern IntPtr GlobalLock(IntPtr h); [DllImport("kernel32.dll")] static extern bool GlobalUnlock(IntPtr h); [DllImport("kernel32.dll")] static extern UIntPtr GlobalSize(IntPtr h);
        const long MostRaw = 40L << 20; readonly string from;
        ClipReal() { string p, id; IntPtr o = GetClipboardOwner(); from = ""; if (o != IntPtr.Zero) { N.Process(N.Pid(o), out p, out id); from = p; } }
        public static ClipReal Open() { for (int i = 0; i < 6; i++) { if (OpenClipboard(IntPtr.Zero)) return new ClipReal(); Thread.Sleep(30); } return null; }
        public void Dispose() { CloseClipboard(); }
        static byte[] Data(uint f, long most)
        {
            if (!IsClipboardFormatAvailable(f)) return null; IntPtr h = GetClipboardData(f); if (h == IntPtr.Zero) return null; long n = (long)GlobalSize(h).ToUInt64(); if (n < 1 || n > most) return null; IntPtr p = GlobalLock(h); if (p == IntPtr.Zero) return null; try { var b = new byte[n]; Marshal.Copy(p, b, 0, (int)n); return b; } finally { GlobalUnlock(h); }
        }
        public bool Has(string s) { uint f = RegisterClipboardFormat(s); return f != 0 && IsClipboardFormatAvailable(f); }
        public int? Number(string s) { byte[] b = Data(RegisterClipboardFormat(s), 64); return b == null || b.Length < 4 ? (int?)null : BitConverter.ToInt32(b, 0); }
        public string Text() { byte[] b = Data(13, ClipRules.MaxText * 2L + 4096); if (b == null) return null; string s = Encoding.Unicode.GetString(b, 0, b.Length & ~1); int z = s.IndexOf('\0'); return z < 0 ? s : s.Substring(0, z); }
        public byte[] Picture(out bool png) { png = true; byte[] b = Data(RegisterClipboardFormat("PNG"), ClipRules.MaxPicture); if (b != null) return b; png = false; return Data(8, MostRaw); }
        public string From() { return from; }
    }

    public static class Clips
    {
        [DllImport("user32.dll")] static extern bool AddClipboardFormatListener(IntPtr h); [DllImport("user32.dll")] static extern bool RemoveClipboardFormatListener(IntPtr h);
        public static readonly ClipStore Store = new ClipStore(); public static event Action Changed; static HwndSource src; static Dispatcher ui; static DispatcherTimer soon; static bool listening, locked, watching; static int turn;
        public static void Apply()
        {
            if (App.Preview) return; if (!Config.Now.KeySet.Clips) { Stop(); return; } ui = Dispatcher.CurrentDispatcher;
            if (src == null) { src = new HwndSource(new HwndSourceParameters("HaloClips") { Width = 0, Height = 0, WindowStyle = 0, ParentWindow = new IntPtr(-3) }); src.AddHook(Hook); soon = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(90) }; soon.Tick += delegate { soon.Stop(); Read(); }; }
            if (!watching) { watching = true; SystemEvents.SessionSwitch += Session; } Listen(true);
        }
        public static void Stop() { turn++; if (watching) { watching = false; SystemEvents.SessionSwitch -= Session; } Listen(false); if (soon != null) soon.Stop(); if (src != null) { src.Dispose(); src = null; } Store.Items.Clear(); Tell(); }
        static void Listen(bool on) { if (src == null || on == listening) return; if (on && !AddClipboardFormatListener(src.Handle)) { Log.Write("clipboard history could not start"); return; } if (!on) RemoveClipboardFormatListener(src.Handle); listening = on; }
        static void Session(object s, SessionSwitchEventArgs e)   // nothing is taken in while the PC is locked
        {
            bool shut = e.Reason == SessionSwitchReason.SessionLock || e.Reason == SessionSwitchReason.ConsoleDisconnect || e.Reason == SessionSwitchReason.RemoteDisconnect, open = e.Reason == SessionSwitchReason.SessionUnlock || e.Reason == SessionSwitchReason.ConsoleConnect; if (!shut && !open) return; if (shut) locked = true;
            ui.BeginInvoke(DispatcherPriority.Send, new Action(delegate { if (!watching) return; locked = shut || Privacy.IsLocked(); if (locked) { turn++; soon.Stop(); } Listen(!locked); }));
        }
        static IntPtr Hook(IntPtr h, int m, IntPtr w, IntPtr l, ref bool done) { if (m == 0x31D) { done = true; if (!locked) { soon.Stop(); soon.Start(); } } return IntPtr.Zero; }   // programs often write in several goes
        static void Read()
        {
            if (locked || Privacy.IsLocked()) return; int me = ++turn; ThreadPool.QueueUserWorkItem(delegate
            {
                ClipItem i = null; try { using (ClipReal r = ClipReal.Open()) if (r != null) i = ClipRules.Read(r); if (i != null) i.From = Name(i.From); } catch (Exception e) { Log.Write("clipboard: " + e.GetType().Name); }   // never what was on it
                if (i != null) ui.BeginInvoke(new Action(delegate { if (me != turn || locked || !listening) return; Store.Add(i); Tell(); }));
            });
        }
        static string Name(string path) { if (path == "") return ""; try { string n = System.Diagnostics.FileVersionInfo.GetVersionInfo(path).FileDescription; return string.IsNullOrWhiteSpace(n) ? Path.GetFileNameWithoutExtension(path) : n.Trim(); } catch { return ""; } }
        public static void Tell() { if (Changed != null) Changed(); }

        // Puts it on the clipboard, gives the focus back and presses Ctrl+V, exactly as you would.
        public static void Paste(ClipItem i, IntPtr to)
        {
            if (App.Preview || !Put(i)) return; if (to == IntPtr.Zero || !N.IsWindow(to)) return; N.Focus(to); int n = 0; var t = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(30) };
            t.Tick += delegate { bool held = new[] { 0x10, 0x11, 0x12, 0x5B, 0x5C, 0x0D }.Any(k => N.GetAsyncKeyState(k) < 0); if (n++ > 0 && !held && N.GetForegroundWindow() == to) { t.Stop(); N.Tap(0x11, 0x56); } else if (n > 30) t.Stop(); }; t.Start();
        }
        static bool Put(ClipItem i)
        {
            var o = new DataObject(); if (i.Text != null) o.SetText(i.Text); else { BitmapSource p; using (var m = new MemoryStream(i.Png)) p = BitmapDecoder.Create(m, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0]; o.SetImage(p); o.SetData("PNG", new MemoryStream(i.Png), false); }
            for (int k = 0; k < 6; k++) try { Clipboard.SetDataObject(o, true); return true; } catch (COMException) { Thread.Sleep(30); } Log.Write("clipboard is held by another program"); return false;
        }
    }

    public static class ClipPanel
    {
        const double W = 396, Tall = 432;
        public static void Toggle()
        {
            IntPtr to = N.GetForegroundWindow(); if (N.Pid(to) == me && !Tiler.Own.Contains(to)) to = App.Tiler.Active; if (!Flyout.Toggle("clips")) return;
            Mon m = App.Tiler.Mons.Find(x => x.Handle == N.MonitorFromWindow(to, 2)) ?? Takeover.Here(); Open(m, Clips.Store, i => Clips.Paste(i, to), "clips", "");
        }
        static readonly uint me = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        static string Ago(DateTime t) { int s = (int)(DateTime.Now - t).TotalSeconds; return s < 60 ? "just now" : s < 3600 ? s / 60 + " min ago" : s < 86400 ? s / 3600 + " h ago" : t.ToString("d MMM"); }
        static string Shape(string s) { var l = s.Replace("\r", "").Replace("\t", "  ").Split('\n').Select(x => x.TrimEnd()).Where(x => x != "").Take(4).Select(x => x.Length > 220 ? x.Substring(0, 220) : x).ToList(); int cut = l.Count == 0 ? 0 : l.Min(x => x.Length - x.TrimStart().Length); return string.Join("\n", l.Select(x => x.Substring(cut))); }

        internal static void Open(Mon m, ClipStore store, Action<ClipItem> use, string kind, string typed)
        {
            SetPaint.Fresh(); Flyout f = null; int pick = 0; var rows = new List<SetTap>(); var shown = new List<ClipItem>(); var list = new StackPanel { Margin = new Thickness(0, 0, 11, 0) }; var scroll = new SetScroll(list) { Height = Tall };
            var none = Ui.Col(Ui.I("\uE77F", 28), Ui.T("", 13.5, null, true).At(0, 12, 0, 0), Ui.T("", 12.5, Ui.Dim, false).At(0, 4, 0, 0)); none.VerticalAlignment = VerticalAlignment.Center; none.HorizontalAlignment = HorizontalAlignment.Center; foreach (TextBlock t in none.Children) t.HorizontalAlignment = HorizontalAlignment.Center;
            var count = Ui.T("", 12, Ui.Dim, false).At(8, 2, 0, 0); var field = new SetField(typed, "Search", "\uE721", null, false); Action draw = null;
            Action<int, bool> point = (n, move) => { if (rows.Count == 0) return; pick = (n + rows.Count) % rows.Count; for (int i = 0; i < rows.Count; i++) rows[i].BorderBrush = i == pick ? Ui.B(96, 255, 255, 255) : Brushes.Transparent; if (move) scroll.Reveal(rows[pick], true); };
            Action<ClipItem> go = i => { if (f != null) f.Shut(); use(i); }; var clear = SetTap.Button("Clear all", () => { store.Clear(); draw(); }, 0); clear.HorizontalAlignment = HorizontalAlignment.Right; clear.Focusable = false;
            draw = delegate
            {
                list.Children.Clear(); rows.Clear(); shown = store.Find(field.Box.Text); int pins = shown.Count(i => i.Pinned); count.Text = store.Items.Count == 0 ? "" : store.Items.Count.ToString(); clear.Visibility = store.Items.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
                for (int n = 0; n < shown.Count; n++)
                {
                    if (pins > 0 && (n == 0 || n == pins)) list.Children.Add(Ui.T(n == 0 ? "Pinned" : "Recent", 12, Ui.Dim, true).At(4, n == 0 ? 0 : 8, 0, 6)); SetTap r = Row(shown[n], go, store, draw); rows.Add(r); list.Children.Add(r);
                }
                none.Visibility = shown.Count == 0 ? Visibility.Visible : Visibility.Collapsed; bool empty = store.Items.Count == 0; ((TextBlock)none.Children[1]).Text = empty ? "Nothing copied yet" : "Nothing found"; ((TextBlock)none.Children[2]).Text = empty ? "Copy some text or a picture and it waits here" : "Try another word"; pick = Math.Min(pick, Math.Max(0, rows.Count - 1)); point(pick, false);
            };
            field.Box.TextChanged += delegate { pick = 0; draw(); scroll.Go(0, false); }; draw();
            var head = new Grid { Height = 30, Margin = new Thickness(4, 0, 0, 10) }; head.Children.Add(Ui.Row(Ui.T("Clipboard", 16, null, true), count)); head.Children.Add(clear); var hold = new Grid { Height = Tall }; hold.Children.Add(scroll); hold.Children.Add(none);
            var foot = Ui.T("Enter pastes   \u00B7   Ctrl+P pins   \u00B7   Delete removes   \u00B7   memory only", 11.5, Ui.Dim, false).At(4, 10, 0, 0); foot.HorizontalAlignment = HorizontalAlignment.Center; var body = Ui.Col(head, field.At(0, 0, 0, 10), hold, foot);
            body.PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                e.Handled = true; if (e.Key == Key.Down) point(pick + 1, true); else if (e.Key == Key.Up) point(pick - 1, true); else if (e.Key == Key.Enter && pick < shown.Count) go(shown[pick]);
                else if (e.Key == Key.Delete && pick < shown.Count && field.Box.CaretIndex == field.Box.Text.Length) { store.Items.Remove(shown[pick]); draw(); }
                else if (e.Key == Key.P && Keyboard.Modifiers == ModifierKeys.Control && pick < shown.Count) { shown[pick].Pinned = !shown[pick].Pinned; draw(); } else e.Handled = false;
            };
            f = new Flyout(m, kind, body, W); if (!App.Preview) { Action fresh = delegate { draw(); }; Clips.Changed += fresh; f.Closed += delegate { Clips.Changed -= fresh; }; }
            f.Drop((m.Full.L + m.Full.R) / 2, m.Full.T + (int)(m.Full.H * 0.17), true); if (!App.Preview) field.Box.Focus();
        }
        static SetTap Row(ClipItem i, Action<ClipItem> go, ClipStore store, Action draw)
        {
            FrameworkElement what; if (i.Small != null) { double k = Math.Min(1, Math.Min(300.0 / i.Small.PixelWidth, 90.0 / i.Small.PixelHeight)); what = new Border { Width = Math.Max(20, i.Small.PixelWidth * k), Height = Math.Max(20, i.Small.PixelHeight * k), CornerRadius = new CornerRadius(6), Background = new ImageBrush(i.Small) { Stretch = Stretch.UniformToFill }, BorderBrush = Ui.Line, BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Left }; }
            else { TextBlock t = SetPaint.Wrap(Shape(i.Text), 13, null, false); t.TextTrimming = TextTrimming.CharacterEllipsis; t.MaxHeight = 54; t.LineHeight = 18; t.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; what = t; }
            var parts = new List<string>(); if (i.From != "") parts.Add(i.From); if (i.Small != null) parts.Add(i.W + " \u00D7 " + i.H); else if (i.Text.Length > 220) parts.Add(i.Text.Length.ToString("N0") + " characters"); parts.Add(Ago(i.At));
            var pin = SetTap.Glyph(i.Pinned ? "\uE841" : "\uE718", i.Pinned ? "Unpin" : "Pin", () => { i.Pinned = !i.Pinned; draw(); }, 12); var del = SetTap.Glyph("\uE74D", "Delete", () => { store.Items.Remove(i); draw(); }, 12); var tools = Ui.Row(pin, del); foreach (SetTap x in new[] { pin, del }) { x.Focusable = false; x.Width = x.Height = 26; } tools.VerticalAlignment = VerticalAlignment.Top; tools.Margin = new Thickness(8, -2, -6, 0); if (i.Pinned) ((TextBlock)pin.Child).Foreground = SetPaint.Accent;
            del.Opacity = 0; if (!i.Pinned) pin.Opacity = 0; DockPanel.SetDock(tools, System.Windows.Controls.Dock.Right); var d = new DockPanel(); d.Children.Add(tools); d.Children.Add(Ui.Col(what, Ui.T(string.Join("  \u00B7  ", parts), 11.5, Ui.Dim, false).At(0, 6, 0, 0)));
            var r = new SetTap(d, () => go(i), 15, 34) { CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 9, 12, 9), Margin = new Thickness(0, 0, 0, 6), Pushes = false, Focusable = false };
            r.MouseEnter += delegate { SetMo.To(del, UIElement.OpacityProperty, 1, 110, false); SetMo.To(pin, UIElement.OpacityProperty, 1, 110, false); }; r.MouseLeave += delegate { SetMo.To(del, UIElement.OpacityProperty, 0, 160, false); SetMo.To(pin, UIElement.OpacityProperty, i.Pinned ? 1 : 0, 160, false); }; return r;
        }
    }
}

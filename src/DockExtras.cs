using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Text; using System.Threading.Tasks; using System.Windows; using System.Windows.Media; using System.Windows.Media.Imaging;
namespace Halo
{
    public class DockMore { public string Icons { get; set; } public bool Wheel { get; set; } public DockMore() { Icons = "own"; Wheel = true; } }   // Icons: own, dark, clear, tint
    public partial class Config { DockMore dockMore; public DockMore DockMore { get { return dockMore ?? (dockMore = new DockMore()); } set { dockMore = value; } } public bool BitsGiven { get; set; } }

    // The look of the icons in the dock. Only the picture that Halo shows changes, never the app.
    static class IconLook
    {
        public static readonly string[] Ids = { "own", "dark", "clear", "tint" }, Names = { "Original", "Dark", "Clear", "Tinted" };
        public static ImageSource Of(ImageSource s) { string how = Config.Now.DockMore.Icons; BitmapSource b = s as BitmapSource; if (b == null || how == "own" || Array.IndexOf(Ids, how) < 0) return s; try { return Make(b, how, Ui.Accent); } catch (Exception e) { Log.Write("icon look: " + e.Message); return s; } }
        internal static BitmapSource Make(BitmapSource b, string how, Color k)
        {
            var c = new FormatConvertedBitmap(b, PixelFormats.Bgra32, null, 0); int w = c.PixelWidth, h = c.PixelHeight; var p = new byte[w * h * 4]; c.CopyPixels(p, w * 4, 0); double lo = 1, hi = 0; for (int i = 0; i < p.Length; i += 4) if (p[i + 3] > 200) { double l = Light(p, i); if (l < lo) lo = l; if (l > hi) hi = l; } double span = Math.Max(0.25, hi - lo);
            bool pale = Pale(p, w, h); for (int i = 0; i < p.Length; i += 4)
            {
                if (p[i + 3] == 0) continue; double l = Light(p, i), n = Math.Max(0, Math.Min(1, (l - lo) / span)), m = pale ? 1 - n : n;   // m: how much it is the sign, not its ground
                if (how == "clear") { Put(p, i, 255, 255, 255); p[i + 3] = (byte)(p[i + 3] * (0.16 + 0.84 * m)); }
                else if (how == "tint") { double d = 0.13 + 0.87 * m, top = Math.Max(0, (m - 0.6) / 0.4) * 0.55; Put(p, i, k.R * d + (255 - k.R * d) * top, k.G * d + (255 - k.G * d) * top, k.B * d + (255 - k.B * d) * top); }
                else { double max = Math.Max(p[i], Math.Max(p[i + 1], p[i + 2])), min = Math.Min(p[i], Math.Min(p[i + 1], p[i + 2])), sat = max == 0 ? 0 : (max - min) / max, grey = Math.Max(0, 1 - sat * 3.2); double to = pale ? 0.11 + 0.85 * (1 - l) : l, f = l <= 0.001 ? 0 : to / l; double r = p[i + 2], g = p[i + 1], a = p[i], up = Math.Max(0, Math.Min(1, (l - 0.55) / 0.35)), keep = pale ? 0.88 : 0.6, sign = 0.6 + 0.36 * up; Put(p, i, Mix(r * keep, pale ? to * 255 : r * sign, grey), Mix(g * keep, pale ? to * 255 : g * sign, grey), Mix(a * keep, pale ? to * 262 : a * sign, grey)); }   // a coloured ground gets deep, and a white sign on it stays bright
            }
            var o = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, p, w * 4); o.Freeze(); return o;
        }
        static double Mix(double a, double b, double t) { return a + (b - a) * t; } static double Light(byte[] p, int i) { return (0.114 * p[i] + 0.587 * p[i + 1] + 0.299 * p[i + 2]) / 255; } static void Put(byte[] p, int i, double r, double g, double b) { p[i] = B(b); p[i + 1] = B(g); p[i + 2] = B(r); } static byte B(double v) { return (byte)Math.Max(0, Math.Min(255, v)); }
        // A light ground with a dark or coloured sign on it: seen along the edge of the picture.
        static bool Pale(byte[] p, int w, int h) { double sum = 0; int n = 0; for (int k = 0; k < 40; k++) { double t = k / 40.0 * Math.PI * 2; int x = (int)(w / 2.0 + Math.Cos(t) * w * 0.40), y = (int)(h / 2.0 + Math.Sin(t) * h * 0.40), i = (Math.Min(h - 1, y) * w + Math.Min(w - 1, x)) * 4; if (p[i + 3] < 200) continue; sum += Light(p, i); n++; } return n > 0 && sum / n > 0.72; }
    }

    // Turn the wheel over an app in the dock: only that app gets louder or softer.
    static class DockWheel
    {
        static string key = "", say = ""; static int until; static SetVoice voice; static bool asking; static int due;
        public static string Say(DockItem d) { return d != null && d.Key == key && unchecked(until - Environment.TickCount) > 0 ? say : null; }
        internal static SetVoice Match(List<SetVoice> l, string path, string exe) { return l.FirstOrDefault(v => v.Key != "*" && !string.IsNullOrEmpty(path) && string.Equals(v.File, path, StringComparison.OrdinalIgnoreCase)) ?? l.FirstOrDefault(v => v.Key != "*" && !string.IsNullOrEmpty(exe) && string.Equals(Path.GetFileNameWithoutExtension(v.File ?? ""), exe, StringComparison.OrdinalIgnoreCase)); }
        public static bool Turn(DockItem d, int delta, Action draw)
        {
            if (App.Preview || !Config.Now.DockMore.Wheel || d == null || d.Sep || d.Launcher) return false; if (d.Key != key || unchecked(Environment.TickCount - until) > 4000) { voice = null; key = d.Key; due = 0; } due += delta; until = Environment.TickCount + 1500; if (voice != null) { Go(draw); return true; } if (asking) return true; asking = true;
            string path = d.Wins.Count > 0 ? d.Wins[0].Path : d.Path, exe = d.Wins.Count > 0 ? d.Wins[0].Exe : "", mine = key; var ui = Application.Current.Dispatcher; Task.Run(() => Match(SetMore.Voices(), path, exe)).ContinueWith(t => ui.BeginInvoke(new Action(delegate { asking = false; if (key != mine) return; if (t.IsFaulted || t.Result == null) { say = "No sound now"; due = 0; draw(); return; } voice = t.Result; Go(draw); }))); return true;
        }
        static void Go(Action draw) { int n = due / 40; due -= n * 40; voice.Percent = Math.Max(0, Math.Min(100, Math.Round(voice.Percent) + n)); SetSystem.Now.Voice(voice.Key, voice.Percent, voice.Muted && n > 0 ? 0 : -1); if (n > 0) voice.Muted = false; say = "Volume " + voice.Percent + "%"; draw(); }
    }

    static partial class SetPages
    {
        internal static UIElement[] DockMoreRows(SetPage p)
        {
            Action save = p.View.Save; DockMore m = K.DockMore; return new UIElement[] { new SetLine("\uE71D", "Icon style", "Only the pictures in the dock change", new SetPick(IconLook.Names, Math.Max(0, Array.IndexOf(IconLook.Ids, m.Icons)), n => { m.Icons = IconLook.Ids[n]; save(); if (!App.Preview) global::Halo.Dock.Relook(); }, 10)), p.Switch("\uE767", "Volume with the wheel", "Turn the wheel over an app in the dock, and only that app gets louder or softer", () => m.Wheel, v => { m.Wheel = v; save(); }) };
        }
    }
}

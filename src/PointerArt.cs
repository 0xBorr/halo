using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Windows; using System.Windows.Media; using System.Windows.Media.Imaging;
namespace Halo
{
    // Draws Halo's own mouse pointers and writes them as .cur and .ani files. Everything is drawn here with lines and curves; no pointer of anybody else is copied.
    // The drawing field is 32 by 32, like Windows' own; each file holds it in several sizes, so it stays sharp on every screen.
    static class PointerArt
    {
        public static readonly string[] Shapes = { "Classic", "Round" }, Sizes = { "Small", "Normal", "Large", "Extra large" }; static readonly double[] grow = { 0.7, 0.85, 1.1, 1.36 }; static readonly int[] still = { 32, 48, 64, 96, 128 }, moving = { 32, 48, 64 }; const int Frames = 20;
        // As Windows calls them in the registry, and the point that clicks (in the field of 32).
        public static readonly string[] Roles = { "Arrow", "Help", "AppStarting", "Wait", "Crosshair", "IBeam", "NWPen", "No", "SizeNS", "SizeWE", "SizeNWSE", "SizeNESW", "SizeAll", "UpArrow", "Hand", "Pin", "Person" };
        internal static bool Moves(string role) { return role == "Wait" || role == "AppStarting"; }

        static Geometry G(string s) { Geometry g = Geometry.Parse(s); g.Freeze(); return g; }
        // Arrows point at 3,2. The hand's finger tip is at 12,2.
        static readonly Geometry classic = G("M3,2 L3,19.4 C3,20.2 3.9,20.6 4.5,20.1 L8.1,16.8 L10.7,22.6 C10.95,23.2 11.6,23.4 12.2,23.15 L13.6,22.5 C14.2,22.2 14.4,21.6 14.15,21 L11.6,15.4 L16.3,15.1 C17.1,15.05 17.45,14.1 16.9,13.5 L4.7,1.3 C4.05,0.65 3,1.1 3,2 Z"),
            round = G("M3,3.1 L6.7,19 C7,20.4 8.8,20.6 9.4,19.4 L11.7,14.9 C11.95,14.4 12.35,14 12.9,13.75 L17.5,11.6 C18.8,11 18.6,9.2 17.2,8.9 L5,2 C3.9,1.4 2.7,2 3,3.1 Z"),
            hand = G("M10.2,3.6 C10.2,2.4 11.1,1.5 12.2,1.5 C13.3,1.5 14.2,2.4 14.2,3.6 L14.2,10.2 C14.5,9.6 15.1,9.3 15.8,9.3 C16.8,9.3 17.5,9.9 17.7,10.8 C18.1,10.4 18.6,10.2 19.2,10.2 C20.2,10.2 20.9,10.8 21.1,11.7 C21.4,11.5 21.8,11.4 22.2,11.4 C23.3,11.4 24.1,12.3 24.1,13.4 L24.1,18.4 C24.1,23 21.2,26.2 16.9,26.2 C13.6,26.2 11.6,24.9 10,22.3 L5.9,15.8 C5.3,14.8 5.5,13.6 6.4,13 C7.3,12.4 8.5,12.6 9.2,13.5 L10.2,14.8 Z"),
            beam = G("M11.2,4 C13.2,4 14.6,4.5 16,5.8 C17.4,4.5 18.8,4 20.8,4 M16,5.8 V26.2 M11.2,28 C13.2,28 14.6,27.5 16,26.2 C17.4,27.5 18.8,28 20.8,28 M13.4,16 H18.6"), pen = G("M3,3 L5.2,10.6 L20.6,26 C21.6,27 23.2,27 24.2,26 L26,24.2 C27,23.2 27,21.6 26,20.6 L10.6,5.2 Z M8,13.4 L13.4,8"),
            up = G("M16,3 L23,11.4 H18.4 V28 H13.6 V11.4 H9 Z"), two = G("M16,3.2 L22,10 H18 V22 H22 L16,28.8 L10,22 H14 V10 H10 Z"), four = G("M16,2.8 L20.8,8.4 H17.9 V14.1 H23.6 V11.2 L29.2,16 L23.6,20.8 V17.9 H17.9 V23.6 H20.8 L16,29.2 L11.2,23.6 H14.1 V17.9 H8.4 V20.8 L2.8,16 L8.4,11.2 V14.1 H14.1 V8.4 H11.2 Z"),
            cross = G("M16,3 V13 M16,19 V29 M3,16 H13 M19,16 H29"), no = G("M16,5.5 A10.5,10.5 0 1 1 15.99,5.5 Z M8.6,8.6 L23.4,23.4"), pin = G("M22.5,15 C25.8,15 28.3,17.5 28.3,20.6 C28.3,24.4 24.4,27.6 22.5,30 C20.6,27.6 16.7,24.4 16.7,20.6 C16.7,17.5 19.2,15 22.5,15 Z M22.5,18.8 A1.9,1.9 0 1 0 22.51,18.8 Z"), person = G("M22.5,14.6 A3.4,3.4 0 1 1 22.49,14.6 Z M16.2,29.4 C16.2,25.4 19,23 22.5,23 C26,23 28.8,25.4 28.8,29.4 Z");

        internal static Point Spot(string role) { return role == "Hand" ? new Point(12.2, 2) : role == "Arrow" || role == "Help" || role == "AppStarting" || role == "Pin" || role == "Person" || role == "NWPen" ? new Point(3, 2.4) : role == "UpArrow" ? new Point(16, 3.4) : new Point(16, 16); }
        static Transform About(string role, int size, int shape)   // larger from the point that clicks, but never out of the field
        {
            double k = grow[size]; Point s = Spot(role); if (role == "Help" || role == "AppStarting" || role == "Pin" || role == "Person" || s.X == 16) k = Math.Min(k, 1); if (role == "Hand" || role == "NWPen") k = Math.Min(k, 1.14); return new ScaleTransform(k, k, s.X, s.Y);
        }
        // One pointer at one size. turn: 0 to 1, how far the ring of a moving one is.
        internal static BitmapSource Draw(string role, PointerSet p, int px, double turn)
        {
            Color f, e; Themes.Read(p.Fill, out f); Themes.Read(p.Edge, out e); Brush fill = Of(f), edge = Of(e); var v = new DrawingVisual(); using (DrawingContext d = v.RenderOpen())
            {
                d.PushTransform(new ScaleTransform(px / 32.0, px / 32.0)); d.PushTransform(About(role, p.Size, p.Shape)); if (p.Shadow) foreach (var s in new[] { new { D = 1.5, A = 26, W = 3.4 }, new { D = 1.0, A = 40, W = 1.8 } }) { d.PushTransform(new TranslateTransform(0.35, s.D)); Shape(d, role, p, Of(Color.FromArgb((byte)s.A, 0, 0, 0)), Of(Color.FromArgb((byte)s.A, 0, 0, 0)), s.W, turn, true); d.Pop(); }
                Shape(d, role, p, fill, edge, 1.5, turn, false); d.Pop(); d.Pop();
            }
            var b = new RenderTargetBitmap(px, px, 96, 96, PixelFormats.Pbgra32); b.Render(v); Hush.Here(); var o = new FormatConvertedBitmap(b, PixelFormats.Bgra32, null, 0); o.Freeze(); return o;
        }
        static Brush Of(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
        static Pen Line(Brush b, double w) { var p = new Pen(b, w) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; p.Freeze(); return p; }
        static void Solid(DrawingContext d, Geometry g, Brush fill, Brush edge, double w) { d.DrawGeometry(null, Line(edge, w * 1.6), g); d.DrawGeometry(fill, null, g); }   // the edge lies outside the shape
        static void Stroke(DrawingContext d, Geometry g, Brush fill, Brush edge, double thick, double w) { d.DrawGeometry(null, Line(edge, thick + w * 1.5), g); d.DrawGeometry(null, Line(fill, thick), g); }
        static void Shape(DrawingContext d, string role, PointerSet p, Brush fill, Brush edge, double w, double turn, bool shade)
        {
            Geometry arrow = p.Shape == 1 ? round : classic; if (role == "Arrow" || role == "Help" || role == "AppStarting" || role == "Pin" || role == "Person") Solid(d, arrow, fill, edge, w);
            if (role == "Help") { d.DrawEllipse(edge, null, new Point(23.5, 22.5), 7.6 + w / 2 - 0.7, 7.6 + w / 2 - 0.7); d.DrawEllipse(fill, null, new Point(23.5, 22.5), 6.7, 6.7); if (!shade) { d.DrawGeometry(null, Line(edge, 1.7), G("M21.4,20.9 A2.2,2.2 0 1 1 23.9,22.9 Q23.5,23.1 23.5,24")); d.DrawEllipse(edge, null, new Point(23.5, 26.2), 1.05, 1.05); } return; }
            if (role == "Pin") Solid(d, pin, fill, edge, w); else if (role == "Person") Solid(d, person, fill, edge, w); else if (role == "Hand") Solid(d, hand, fill, edge, w); else if (role == "NWPen") Solid(d, pen, fill, edge, w); else if (role == "UpArrow") Solid(d, up, fill, edge, w);
            else if (role == "SizeAll") Solid(d, four, fill, edge, w); else if (role == "IBeam") Stroke(d, beam, fill, edge, 1.5, w); else if (role == "Crosshair") Stroke(d, cross, fill, edge, 1.6, w); else if (role == "No") Stroke(d, no, fill, edge, 3, w);
            else if (role.StartsWith("Size")) { d.PushTransform(new RotateTransform(role == "SizeWE" ? 90 : role == "SizeNWSE" ? -45 : role == "SizeNESW" ? 45 : 0, 16, 16)); Solid(d, two, fill, edge, w); d.Pop(); }
            else if (role == "Wait") Ring(d, new Point(16, 16), 10, 3.6, fill, edge, w, turn, shade); else if (role == "AppStarting") Ring(d, new Point(23.5, 22.5), 5.6, 2.4, fill, edge, w * 0.8, turn, shade);
        }
        // Halo's own waiting sign: a ring with a light that runs around.
        static void Ring(DrawingContext d, Point c, double r, double t, Brush fill, Brush edge, double w, double turn, bool shade)
        {
            d.DrawEllipse(null, Line(edge, t + w * 1.5), c, r, r); d.DrawEllipse(null, Line(fill, t), c, r, r); if (shade) return; const int bits = 12;
            for (int i = 0; i < bits; i++) { double a = (turn * 360 - i * 13 - 90) * Math.PI / 180, b = a - 14 * Math.PI / 180, s = 1 - i / (double)bits; var g = new StreamGeometry(); using (var x = g.Open()) { x.BeginFigure(new Point(c.X + r * Math.Cos(a), c.Y + r * Math.Sin(a)), false, false); x.ArcTo(new Point(c.X + r * Math.Cos(b), c.Y + r * Math.Sin(b)), new Size(r, r), 0, false, SweepDirection.Counterclockwise, true, false); } g.Freeze(); d.PushOpacity(s * s); d.DrawGeometry(null, Line(edge, t * 0.62), g); d.Pop(); }
        }

        // The pixel that clicks: the very tip that you see, edge included, looked up in the picture itself at every size. The shadow does not count. What has no tip clicks in its middle.
        internal static int[] Tip(string role, BitmapSource b)
        {
            int n = b.PixelWidth, best = int.MaxValue, sx = 0, sy = 0, c = 0; Point mid = Spot(role); if (mid.X == 16 && role != "UpArrow") return new[] { n / 2, n / 2 }; bool top = role == "Hand" || role == "UpArrow"; var px = new byte[n * n * 4]; b.CopyPixels(px, n * 4, 0);
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { if (px[(y * n + x) * 4 + 3] < 170) continue; int far = top ? y : x + y; if (far < best) { best = far; sx = sy = c = 0; } if (far == best) { sx += x; sy += y; c++; } }
            return c == 0 ? new[] { (int)(mid.X * n / 32), (int)(mid.Y * n / 32) } : new[] { sx / c, sy / c };
        }

        // ---- the files
        internal static byte[] Cur(string role, PointerSet p, int[] sizes, double turn)
        {
            var images = new List<byte[]>(); var tips = new List<int[]>(); foreach (int s in sizes) { BitmapSource b = Draw(role, p, s, turn); images.Add(Image(b)); tips.Add(Tip(role, b)); } var m = new MemoryStream(); var w = new BinaryWriter(m); w.Write((short)0); w.Write((short)2); w.Write((short)sizes.Length); int from = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++) { int s = sizes[i]; w.Write((byte)s); w.Write((byte)s); w.Write((short)0); w.Write((short)tips[i][0]); w.Write((short)tips[i][1]); w.Write(images[i].Length); w.Write(from); from += images[i].Length; } foreach (byte[] b in images) w.Write(b); return m.ToArray();
        }
        // Colours with their own see-through part, from the bottom up, and the old one-bit mask behind them.
        static byte[] Image(BitmapSource b)
        {
            int n = b.PixelWidth, row = n * 4, mask = (n + 31) / 32 * 4; var px = new byte[row * n]; b.CopyPixels(px, row, 0); var m = new MemoryStream(); var w = new BinaryWriter(m); w.Write(40); w.Write(n); w.Write(n * 2); w.Write((short)1); w.Write((short)32); w.Write(0); w.Write(row * n + mask * n); w.Write(0); w.Write(0); w.Write(0); w.Write(0); for (int y = n - 1; y >= 0; y--) w.Write(px, y * row, row);
            for (int y = n - 1; y >= 0; y--) { var bits = new byte[mask]; for (int x = 0; x < n; x++) if (px[y * row + x * 4 + 3] == 0) bits[x / 8] |= (byte)(0x80 >> x % 8); w.Write(bits); } return m.ToArray();
        }
        internal static byte[] Ani(string role, PointerSet p)
        {
            var parts = new List<byte[]>(); for (int i = 0; i < Frames; i++) parts.Add(Cur(role, p, moving, i / (double)Frames)); int list = 4 + parts.Sum(x => 8 + x.Length + (x.Length & 1)); var m = new MemoryStream(); var w = new BinaryWriter(m); Action<string> tag = t => w.Write(System.Text.Encoding.ASCII.GetBytes(t));
            tag("RIFF"); w.Write(4 + 8 + 36 + 8 + list); tag("ACON"); tag("anih"); w.Write(36); foreach (int v in new[] { 36, Frames, Frames, 0, 0, 0, 0, 3, 1 }) w.Write(v); tag("LIST"); w.Write(list); tag("fram"); foreach (byte[] x in parts) { tag("icon"); w.Write(x.Length); w.Write(x); if ((x.Length & 1) == 1) w.Write((byte)0); } return m.ToArray();
        }
        internal static byte[] Make(string role, PointerSet p) { return Moves(role) ? Ani(role, p) : Cur(role, p, still, 0); }
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;

namespace HaloGlow
{
    // The moment that is drawn. Everything between 0 and 1.
    struct Moment { public float Time, Intro, Portal, Stars, Words, Sweep, Name, NameStrength, Fade, Dark, Shrink, Night, Arc, Turn, Wave, Line; }   // Fade: strength of the whole picture. Arc: 1 and the part of the ring that is lit; 0: the ring as it always was

    // The scene for one monitor: where the ring stands, the words and glass panels, and the numbers for the shader.
    sealed class Stage : IDisposable
    {
        public readonly int W, H; readonly float s, cx, cy, r, horizon, far; readonly bool tall; readonly Gpu.Device gpu; Gpu.Tex words, name; RectangleF nameAt; readonly float[] v = new float[Gpu.Device.Values];
        readonly List<RectangleF> glass = new List<RectangleF>(); List<Gpu.Device.Sign> signs = new List<Gpu.Device.Sign>(); float mood; readonly float[] sky = new float[16];

        public Stage(Gpu.Device g, int w, int h)
        {
            gpu = g; W = w; H = h; tall = h > w; s = tall ? w / 1080f : Math.Min(h / 1080f, w / 1700f); cx = w / 2f; r = (tall ? 440 : 430) * s; cy = tall ? h * .335f : h * .467f; horizon = h + r * .34f;   // below the screen: only sky and the ring
            double dx = Math.Max(cx, w - cx), dy = Math.Max(cy, h - cy); far = (float)(Math.Sqrt(dx * dx + dy * dy) / r); Light(DateTime.Now.Hour + DateTime.Now.Minute / 60.0);
        }
        public void Dispose() { if (words != null) words.Dispose(); if (name != null) name.Dispose(); words = name = null; }

        // Colours of the sky by the hour; they flow into each other.
        static readonly float[][] Skies =
        {   //  top r,g,b, aurora        middle r,g,b, stars      low r,g,b, -          glow at the horizon
            new[] { .010f,.014f,.038f,0f,   .030f,.040f,.110f,.30f,   .110f,.095f,.230f,0f, .34f,.22f,.42f,0f },   // night
            new[] { .030f,.050f,.130f,0f, .130f,.140f,.300f,.18f, .480f,.270f,.350f,0f, .95f,.48f,.30f,0f },   // dawn
            new[] { .030f,.090f,.210f,0f, .070f,.190f,.360f,0f, .220f,.390f,.520f,0f, .55f,.62f,.62f,0f },   // day
            new[] { .024f,.026f,.088f,0f, .110f,.070f,.210f,.22f, .420f,.170f,.260f,0f, 1.0f,.42f,.22f,0f } }; // dusk
        static readonly double[] Hours = { 0, 5, 7.5, 10, 16, 19, 21.5, 24 }; static readonly int[] Which = { 0, 0, 1, 2, 2, 3, 0, 0 };
        public void Light(double hour) { int i = 0; while (i < Hours.Length - 2 && hour >= Hours[i + 1]) i++; double k = (hour - Hours[i]) / (Hours[i + 1] - Hours[i]); k = k < 0 ? 0 : k > 1 ? 1 : k; for (int j = 0; j < 16; j++) sky[j] = (float)(Skies[Which[i]][j] * (1 - k) + Skies[Which[i + 1]][j] * k); }
        public void Weather(int code) { mood = Feed.Mood(code); }

        // ---- words
        static readonly string[] Thin = { "Segoe UI Light", "Segoe UI" }, Mid = { "Segoe UI Semilight", "Segoe UI" }, Firm = { "Segoe UI Semibold", "Segoe UI" };
        static FontFamily Family(string[] names) { foreach (string n in names) try { return new FontFamily(n); } catch (ArgumentException) { } return FontFamily.GenericSansSerif; }
        static float Write(Graphics g, string text, string[] font, float size, float x, float y, int align, int alpha)   // y: top of the capitals' line; align -1 left, 0 middle, 1 right
        {
            if (string.IsNullOrEmpty(text)) return 0;
            using (var f = Family(font)) using (var p = new GraphicsPath()) using (var b = new SolidBrush(Color.FromArgb(alpha, 246, 249, 255)))
            {
                FontStyle st = f.IsStyleAvailable(FontStyle.Regular) ? FontStyle.Regular : FontStyle.Bold; p.AddString(text, f, (int)st, size, new PointF(0, 0), StringFormat.GenericTypographic); RectangleF e = p.GetBounds(); if (e.Width <= 0) return 0;
                using (var m = new Matrix()) { m.Translate(align < 0 ? x : align == 0 ? x - e.X - e.Width / 2 : x - e.X - e.Width, y); p.Transform(m); } g.FillPath(b, p); return e.Right;
            }
        }
        // The one thing you have to know here, so it is the clearest thing on the picture: the PC is on, and what brings you further.
        void Invite(Graphics g, float down)
        {
            Write(g, "Your PC is ready", Mid, 28 * s, cx, cy + (178 + down) * s, 0, 250); const string t = "Press any key or click to sign in"; float size = 21 * s, h = 56 * s, w = 400 * s, y = cy + (233 + down) * s;
            for (int i = 6; i > 0; i--) using (var b = new SolidBrush(Color.FromArgb(9, 190, 212, 255))) using (GraphicsPath p = Round(cx - w / 2 - i * 4 * s, y - i * 4 * s, w + i * 8 * s, h + i * 8 * s, h / 2 + i * 4 * s)) g.FillPath(b, p);
            using (var b = new LinearGradientBrush(new PointF(cx - w / 2 - 1, y), new PointF(cx + w / 2 + 1, y), Color.FromArgb(250, 255, 255, 255), Color.FromArgb(250, 255, 224, 206))) using (GraphicsPath p = Round(cx - w / 2, y, w, h, h / 2)) g.FillPath(b, p);
            using (var f = Family(Firm)) using (var p = new GraphicsPath()) using (var ink = new SolidBrush(Color.FromArgb(255, 14, 18, 34))) { p.AddString(t, f, (int)(f.IsStyleAvailable(FontStyle.Regular) ? FontStyle.Regular : FontStyle.Bold), size, new PointF(0, 0), StringFormat.GenericTypographic); RectangleF e = p.GetBounds(); float k = Math.Min(1, (w - 48 * s) / Math.Max(1, e.Width)); using (var m = new Matrix()) { m.Translate(cx, y + h / 2); m.Scale(k, k); m.Translate(-e.X - e.Width / 2, -e.Y - e.Height / 2); p.Transform(m); } g.FillPath(ink, p); }
        }
        static int Bright(int k) { return Math.Max(0, Math.Min(255, k)); }

        public sealed class Sheet : IDisposable { public Bitmap Picture; public List<Gpu.Device.Sign> Signs = new List<Gpu.Device.Sign>(); public List<RectangleF> Glass = new List<RectangleF>(); public void Dispose() { if (Picture != null) Picture.Dispose(); } }

        // Draws time, date and weather. Touches nothing that is on screen, so it may run on another thread.
        public Sheet Compose(Feed f, DateTime now, bool full)
        {
            var o = new Sheet { Picture = new Bitmap(W, H, PixelFormat.Format32bppPArgb) }; DateTime utc = now.ToUniversalTime(); var c = CultureInfo.InvariantCulture;
            using (Graphics g = Graphics.FromImage(o.Picture))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                if (f.Clock)
                {
                    string t = f.Twelve ? now.ToString("h:mm", c) : now.ToString("HH:mm", c); float size = 232 * s; Write(g, t, Thin, size, cx, cy - 232 * s, 0, 255);
                    Write(g, now.ToString("dddd", c) + (f.Twelve ? "  " + now.ToString("tt", c) : ""), Mid, 38 * s, cx, cy + 50 * s, 0, 240); Write(g, now.ToString("d MMMM", c).ToUpperInvariant(), Firm, 17 * s, cx, cy + 108 * s, 0, 170);
                }
                if (full && f.Hello && f.Name != "") Write(g, Hello(now.Hour) + ", " + f.Name, Mid, 27 * s, cx, cy - 300 * s, 0, 225);
                float edge = 64 * s; if (full && f.Battery) Charge(g, W - edge, edge * .8f); if (full && !tall && f.Song_ && f.Title != "" && f.Until > utc) SongPanel(o, g, f, edge, Math.Min(392 * s, cx - r - 96 * s));
                double old = f.Taken == DateTime.MinValue ? 1e9 : (utc - f.Taken).TotalHours; bool can = full && f.HasNow && old < 72 && old > -1; if (full) Invite(g, can && f.Weather ? 58 : 0); if (!can) return o;   // the weather stands above it
                if (f.Weather) Line(o, g, f, old);
                // Skip hours that have passed, and days before today: the file may be from yesterday evening.
                var hours = new List<Feed.Hour>(); if (old < 11) { int skip = -1; for (int i = 0; i < f.Hours.Count && skip < 0; i++) if (f.Hours[i].At == now.Hour) skip = i; if (skip >= 0) for (int i = skip; i < f.Hours.Count && hours.Count < 8; i++) hours.Add(f.Hours[i]); }
                var days = new List<Feed.DayItem>(); { int skip = -1; for (int i = 0; i < f.Days.Count && skip < 0; i++) if (f.Days[i].Week == (int)now.DayOfWeek) skip = i; if (skip >= 0 && skip <= 3) for (int i = skip; i < f.Days.Count && days.Count < 5; i++) days.Add(f.Days[i]); }
                float m = 64 * s;
                if (tall)
                {
                    float x = 70 * s, w = W - 140 * s, y = cy + r + 90 * s;
                    if (f.Hours_ && hours.Count >= 3) { HourPanel(o, g, hours, f.Twelve, new RectangleF(x, y, w, 196 * s), 7); y += 226 * s; } if (f.Days_ && days.Count >= 2) { if (y + 60 * s + days.Count * 56 * s < H - 30 * s) DayPanel(o, g, days, new RectangleF(x, y, w, (44 + days.Count * 56) * s)); }
                }
                else
                {
                    float side = Math.Min(392 * s, cx - r - 96 * s); if (side > 250 * s)
                    {
                        if (f.Days_ && days.Count >= 2) { float h = (52 + days.Count * 64) * s; DayPanel(o, g, days, new RectangleF(W - m - side, cy - h / 2 - 4 * s, side, h)); }
                    }
                    if (f.Hours_ && hours.Count >= 3) HourPanel(o, g, hours, f.Twelve, new RectangleF(cx - 430 * s, H - 146 * s, 860 * s, 126 * s), 8);
                }
            }
            return o;
        }
        void Icon(Sheet o, int code, bool day, float x, float y, float size) { o.Signs.Add(new Gpu.Device.Sign { X = (float)Math.Round(x - size / 2), Y = (float)Math.Round(y - size / 2), Size = (float)Math.Round(size), Kind = Feed.Sign(code, day) }); }
        public static string Hello(int hour) { return hour >= 5 && hour < 12 ? "Good morning" : hour < 18 ? "Good afternoon" : "Good evening"; }
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] struct POWER { public byte Line, Flag, Percent, Saver; public int Left, Full; }
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out POWER p);
        // false: a PC without a battery, or one that does not know
        public static bool Power(out int percent, out bool plugged) { POWER p; percent = 0; plugged = false; if (!GetSystemPowerStatus(out p) || (p.Flag & 128) != 0 || p.Percent > 100) return false; percent = p.Percent; plugged = p.Line == 1; return true; }
        // At the top right: a small battery and its number.
        void Charge(Graphics g, float right, float y)
        {
            int n; bool on; if (!Power(out n, out on)) return; float w = 34 * s, h = 16 * s, x = right - w - 4 * s; Color c = n <= 15 && !on ? Color.FromArgb(235, 255, 138, 128) : on ? Color.FromArgb(235, 143, 227, 169) : Color.FromArgb(225, 246, 249, 255);
            using (var pen = new Pen(Color.FromArgb(150, 246, 249, 255), 1.5f * s)) using (GraphicsPath p = Round(x, y, w, h, 5 * s)) g.DrawPath(pen, p); using (var b = new SolidBrush(Color.FromArgb(150, 246, 249, 255))) using (GraphicsPath p = Round(x + w + 1.5f * s, y + h * .3f, 3 * s, h * .4f, 1.4f * s)) g.FillPath(b, p);
            using (var b = new SolidBrush(c)) using (GraphicsPath p = Round(x + 3 * s, y + 3 * s, Math.Max(4 * s, (w - 6 * s) * n / 100f), h - 6 * s, 2.5f * s)) g.FillPath(b, p); Write(g, n + "%" + (on ? "  charging" : ""), Mid, 16.5f * s, x - 12 * s, y - 3 * s, 1, 215);
        }
        static GraphicsPath Round(float x, float y, float w, float h, float r) { var p = new GraphicsPath(); r = Math.Min(r, Math.Min(w, h) / 2); float d = 2 * r; p.AddArc(x, y, d, d, 180, 90); p.AddArc(x + w - d, y, d, d, 270, 90); p.AddArc(x + w - d, y + h - d, d, d, 0, 90); p.AddArc(x, y + h - d, d, d, 90, 90); p.CloseFigure(); return p; }
        static string Cut(Graphics g, string t, float size, float most) { using (var f = Family(Mid)) using (var font = new Font(f, size, GraphicsUnit.Pixel)) { if (g.MeasureString(t, font, 9999, StringFormat.GenericTypographic).Width <= most) return t; while (t.Length > 1 && g.MeasureString(t + "\u2026", font, 9999, StringFormat.GenericTypographic).Width > most) t = t.Substring(0, t.Length - 1); return t.TrimEnd() + "\u2026"; } }
        void SongPanel(Sheet o, Graphics g, Feed f, float x, float w)
        {
            if (w < 250 * s) return; float h = 124 * s, y = cy - h / 2, m = 26 * s; o.Glass.Add(new RectangleF(x, y, w, h)); Write(g, "PLAYING", Firm, 12.5f * s, x + m, y + 18 * s, -1, 150); Write(g, Cut(g, f.Title, 23 * s, w - 2 * m), Mid, 23 * s, x + m, y + 42 * s, -1, 245); if (f.Artist != "") Write(g, Cut(g, f.Artist, 17 * s, w - 2 * m), Mid, 17 * s, x + m, y + 78 * s, -1, 180);
        }
        static string Deg(int t) { return (t < 0 ? "\u2212" + -t : t.ToString(CultureInfo.InvariantCulture)) + "\u00B0"; }

        // One quiet line under the date: sign, temperature, and the word for the weather. Older than a day and a half: no line, rather than a wrong one.
        void Line(Sheet o, Graphics g, Feed f, double old)
        {
            if (old > 36) return; string t = Deg(f.Temp) + "   " + Feed.Word(f.Code); float size = 25 * s, y = cy + 176 * s, w; using (var b = new Bitmap(1, 1)) using (Graphics m = Graphics.FromImage(b)) w = Write(m, t, Mid, size, 0, 0, -1, 0);
            float icon = 44 * s, gap = 12 * s, x = cx - (icon + gap + w) / 2; Icon(o, f.Code, f.Day, x + icon / 2, y + size * .66f, icon); Write(g, t, Mid, size, x + icon + gap, y, -1, old < 3 ? 215 : 160);
        }
        void HourPanel(Sheet o, Graphics g, List<Feed.Hour> l, bool twelve, RectangleF a, int most)
        {
            o.Glass.Add(a); int n = Math.Min(most, l.Count); float w = (a.Width - 40 * s) / n, k = a.Height / (168 * s);
            for (int i = 0; i < n; i++)
            {
                Feed.Hour h = l[i]; float x = a.X + 20 * s + w * (i + .5f); string t = i == 0 ? "Now" : twelve ? (h.At % 12 == 0 ? 12 : h.At % 12) + (h.At < 12 ? " am" : " pm") : h.At.ToString("00", CultureInfo.InvariantCulture) + ":00";
                Write(g, t, i == 0 ? Firm : Mid, 16.5f * s, x, a.Y + 20 * s * k, 0, i == 0 ? 245 : 170); Icon(o, h.Code, h.Day, x, a.Y + 80 * s * k, 58 * s * k); Write(g, Deg(h.Temp), Mid, 25 * s, x + 3 * s, a.Y + 117 * s * k, 0, 245);
            }
        }
        void DayPanel(Sheet o, Graphics g, List<Feed.DayItem> l, RectangleF a)
        {
            o.Glass.Add(a); int lo = 99, hi = -99; foreach (Feed.DayItem d in l) { lo = Math.Min(lo, d.Low); hi = Math.Max(hi, d.High); } float row = (a.Height - 36 * s) / l.Count; bool small = a.Width < 600 * s;
            for (int i = 0; i < l.Count; i++)
            {
                Feed.DayItem d = l[i]; float y = a.Y + 18 * s + row * (i + .5f), x = a.X + 30 * s; string n = i == 0 ? "Today" : CultureInfo.InvariantCulture.DateTimeFormat.GetDayName((DayOfWeek)d.Week); if (small && i > 0) n = n.Substring(0, 3);
                Write(g, n, i == 0 ? Firm : Mid, 20 * s, x, y - 15 * s, -1, i == 0 ? 245 : 205); float ix = a.X + (small ? 124 : 290) * s; Icon(o, d.Code, true, ix, y, 46 * s);
                float l0 = ix + (small ? 68 : 100) * s, r0 = a.Right - 78 * s, b0 = l0 + 14 * s, b1 = r0 - 6 * s; Write(g, Deg(d.Low), Mid, 19 * s, l0, y - 14 * s, 1, 160); Write(g, Deg(d.High), Mid, 19 * s, a.Right - 28 * s, y - 14 * s, 1, 245);
                float span = Math.Max(1, hi - lo), p = b0 + (b1 - b0) * (d.Low - lo) / span, q = b0 + (b1 - b0) * (d.High - lo) / span; if (b1 - b0 < 20 * s) continue; if (q - p < 6 * s) { q = p + 6 * s; }
                Bar(g, b0, b1, y, 5 * s, Color.FromArgb(38, 255, 255, 255), Color.FromArgb(38, 255, 255, 255)); Bar(g, p, q, y, 5 * s, Color.FromArgb(235, 138, 180, 255), Color.FromArgb(235, 255, 190, 140));
            }
        }
        static void Bar(Graphics g, float a, float b, float y, float t, Color c0, Color c1)
        {
            using (var p = new GraphicsPath()) using (var br = new LinearGradientBrush(new PointF(a - 1, 0), new PointF(b + 1, 0), c0, c1)) { p.AddArc(a, y - t / 2, t, t, 90, 180); p.AddArc(b - t, y - t / 2, t, t, 270, 180); p.CloseFigure(); g.FillPath(br, p); }
        }
        public void Use(Sheet o) { Gpu.Tex t = gpu.Upload(o.Picture); if (words != null) words.Dispose(); words = t; signs = o.Signs; glass.Clear(); glass.AddRange(o.Glass); o.Dispose(); }

        // ---- the name, written by light. Red: the letters; green: their outline; blue: the moment at which the light passes there.
        public void Greet(string first, string who)
        {
            float w = Math.Min(W * .94f, 1240 * s), h = 330 * s; int tw = (int)w, th = (int)h; nameAt = new RectangleF(cx - tw / 2f, cy - th / 2f - 6 * s, tw, th);
            using (var light = Family(Thin)) using (var mid = Family(Mid)) using (var fmt = (StringFormat)StringFormat.GenericTypographic.Clone())
            {
                var parts = new List<GraphicsPath>(); float x = 0; fmt.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
                Func<string, FontFamily, float, float, List<GraphicsPath>> line = delegate(string t, FontFamily f, float size, float y)
                {
                    var l = new List<GraphicsPath>(); x = 0; using (var font = new Font(f, size, FontStyle.Regular, GraphicsUnit.Pixel)) using (var bmp = new Bitmap(1, 1)) using (Graphics g = Graphics.FromImage(bmp))
                        foreach (char ch in t) { var p = new GraphicsPath(); p.AddString(ch.ToString(), f, 0, size, new PointF(x, y), fmt); if (p.PointCount > 0) l.Add(p); else p.Dispose(); x += g.MeasureString(ch.ToString(), font, 9999, fmt).Width; }
                    return l;
                };
                Action<List<GraphicsPath>, float> place = delegate(List<GraphicsPath> l, float most)
                {
                    float a = 1e9f, b = -1e9f; foreach (GraphicsPath p in l) { RectangleF e = p.GetBounds(); a = Math.Min(a, e.Left); b = Math.Max(b, e.Right); } if (b <= a) return; float k = Math.Min(1, most / (b - a));
                    foreach (GraphicsPath p in l) using (var m = new Matrix()) { m.Translate(tw / 2f, 0); m.Scale(k, 1); m.Translate(-(a + b) / 2, 0); p.Transform(m); }
                };
                var one = line(first, mid, 50 * s, 26 * s); place(one, tw * .9f); float big = 168 * s; var two = line(who, light, big, 82 * s); if (x > tw * .92f) { foreach (GraphicsPath p in two) p.Dispose(); big *= tw * .92f / x; two = line(who, light, big, 82 * s + (168 * s - big) * .6f); } place(two, tw * .94f); parts.AddRange(one); parts.AddRange(two);
                using (var fill = new Bitmap(tw, th, PixelFormat.Format32bppPArgb)) using (var edge = new Bitmap(tw, th, PixelFormat.Format32bppPArgb)) using (var time = new Bitmap(tw, th, PixelFormat.Format32bppRgb))
                {
                    using (Graphics gf = Graphics.FromImage(fill)) using (Graphics ge = Graphics.FromImage(edge)) using (Graphics gt = Graphics.FromImage(time)) using (var pe = new Pen(Color.White, Math.Max(1.4f, 1.7f * s)))
                    {
                        gf.SmoothingMode = ge.SmoothingMode = SmoothingMode.AntiAlias; gf.PixelOffsetMode = ge.PixelOffsetMode = PixelOffsetMode.HighQuality; gt.SmoothingMode = SmoothingMode.None;
                        for (int i = 0; i < parts.Count; i++)
                        {
                            GraphicsPath p = parts[i]; gf.FillPath(Brushes.White, p); ge.DrawPath(pe, p); bool top = i < one.Count; float start = top ? .02f + .20f * i / Math.Max(1, one.Count) : .20f + .34f * (i - one.Count) / Math.Max(1, two.Count), len = top ? .26f : .44f;
                            using (var q = (GraphicsPath)p.Clone())
                            {
                                q.Flatten(null, .15f); PointF[] pt = q.PathPoints; byte[] ty = q.PathTypes; int from = 0;
                                while (from < pt.Length)
                                {
                                    int to = from + 1; while (to < pt.Length && (ty[to] & 7) != 0) to++; double all = 0; for (int j = from; j < to; j++) all += Far(pt[j], pt[j + 1 < to ? j + 1 : from]); double run = 0;
                                    for (int j = from; j < to; j++)
                                    {
                                        PointF a = pt[j], b = pt[j + 1 < to ? j + 1 : from]; double d = Far(a, b); int cut = Math.Max(1, (int)(d / (5 * s))); for (int z = 0; z < cut; z++) { float u0 = z / (float)cut, u1 = (z + 1) / (float)cut; double at = all <= 0 ? 0 : (run + d * (u0 + u1) / 2) / all; int c = Bright((int)((start + len * at) * 255)); using (var pn = new Pen(Color.FromArgb(c, c, c), 6 * s) { StartCap = LineCap.Round, EndCap = LineCap.Round }) gt.DrawLine(pn, a.X + (b.X - a.X) * u0, a.Y + (b.Y - a.Y) * u0, a.X + (b.X - a.X) * u1, a.Y + (b.Y - a.Y) * u1); } run += d;
                                    }
                                    from = to;
                                }
                            }
                        }
                    }
                    using (Bitmap mix = Mix(fill, edge, time)) { Gpu.Tex t = gpu.Upload(mix); if (name != null) name.Dispose(); name = t; }
                }
                foreach (GraphicsPath p in parts) p.Dispose();
            }
        }
        static double Far(PointF a, PointF b) { double x = a.X - b.X, y = a.Y - b.Y; return Math.Sqrt(x * x + y * y); }
        static Bitmap Mix(Bitmap fill, Bitmap edge, Bitmap time)
        {
            var o = new Bitmap(fill.Width, fill.Height, PixelFormat.Format32bppPArgb); var a = new Rectangle(0, 0, o.Width, o.Height); BitmapData f = fill.LockBits(a, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb), e = edge.LockBits(a, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb), t = time.LockBits(a, ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb), d = o.LockBits(a, ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            int n = f.Stride * a.Height; byte[] bf = new byte[n], be = new byte[n], bt = new byte[n]; System.Runtime.InteropServices.Marshal.Copy(f.Scan0, bf, 0, n); System.Runtime.InteropServices.Marshal.Copy(e.Scan0, be, 0, n); System.Runtime.InteropServices.Marshal.Copy(t.Scan0, bt, 0, n);
            for (int i = 0; i < n; i += 4) { byte r = bf[i + 3], g = be[i + 3], b = bt[i]; bf[i] = b; bf[i + 1] = g; bf[i + 2] = r; bf[i + 3] = 255; }
            System.Runtime.InteropServices.Marshal.Copy(bf, 0, d.Scan0, n); fill.UnlockBits(f); edge.UnlockBits(e); time.UnlockBits(t); o.UnlockBits(d); return o;
        }

        // ---- drawing
        float[] Fill(Moment m)
        {
            Array.Clear(v, 0, v.Length); v[0] = W; v[1] = H; v[2] = m.Time; v[3] = far; v[4] = cx; v[5] = cy; v[6] = r; v[7] = horizon; v[8] = m.Intro; v[9] = m.Portal; v[10] = m.Stars; v[11] = words == null ? 0 : m.Words; v[12] = m.Name; v[13] = name == null ? 0 : m.NameStrength; v[14] = mood; v[15] = m.Fade;
            v[16] = (float)Math.Sin(m.Time * .05) * .05f; v[17] = (float)Math.Cos(m.Time * .037) * .02f; v[18] = Math.Min(3, glass.Count); v[19] = m.Sweep; v[20] = nameAt.X; v[21] = nameAt.Y; v[22] = Math.Max(1, nameAt.Width); v[23] = Math.Max(1, nameAt.Height); Array.Copy(sky, 0, v, 24, 16);
            for (int i = 0; i < 3 && i < glass.Count; i++) { RectangleF g = glass[i]; v[40 + i * 4] = g.X + g.Width / 2; v[41 + i * 4] = g.Y + g.Height / 2; v[42 + i * 4] = g.Width / 2; v[43 + i * 4] = g.Height / 2; } v[52] = m.Dark; v[53] = m.Shrink; v[54] = m.Night; v[56] = m.Arc - 1; v[57] = m.Turn; v[58] = m.Wave; v[59] = m.Line; return v;
        }
        static float Late(float x) { x = (x - .55f) / .45f; return x < 0 ? 0 : x > 1 ? 1 : x * x * (3 - 2 * x); }
        public void Draw(Gpu.Device.Surface to, Moment m) { gpu.Draw(to, Fill(m), words, name, signs, m.Words * Late(m.Sweep) * m.Fade, m.Time); }
        public Bitmap Shot(Moment m) { return gpu.Shot(W, H, Fill(m), words, name, signs, m.Words * Late(m.Sweep) * m.Fade, m.Time); }

        // ---- the movements, used by the sign-in screen, the greeting and the pictures for checking
        static float Part(double t, double a, double b) { double x = (t - a) / (b - a); return x < 0 ? 0 : x > 1 ? 1 : (float)x; }
        static float Soft(float x) { return x * x * (3 - 2 * x); }
        static float Out(float x) { x = 1 - x; return 1 - x * x * x; }
        public const int Leaving = 340, Greeting = 4300;
        // Every start and every end is the same point of light. It springs open into the ring when the PC comes, and the ring falls back into it when the PC goes.
        static float Born(double t) { return .985f * (1 - Out(Part(t, 90, 1000))); }
        static float Flash(double t, double top, double end) { float a = Part(t, 0, top), b = 1 - Part(t, top, end); return a * b * b; }
        // clock: seconds for everything that keeps moving. shown: ms since it appeared. left: ms since a key was pressed, below 0 = not yet.
        public static Moment SignIn(double clock, double shown, double left)
        {
            float gone = left < 0 ? 0 : Part(left, 0, Leaving); return new Moment { Fade = 1, Time = (float)clock, Intro = 1, Shrink = Born(shown), Night = 1 - Soft(Part(shown, 150, 1200)), Line = Flash(shown, 110, 620), Wave = Part(shown, 260, 1500), Portal = gone, Words = Soft(Part(shown, 700, 1400)) * (1 - Part(left, 0, 130)), Sweep = Part(shown, 700, 1900) };
        }
        public void Quiet() { sky[7] = 0; }   // a calm sky: no stars
        public PointF Under { get { return new PointF(cx, nameAt.Bottom - 16 * s); } } public float Unit { get { return s; } }   // where the line of words stands
        // t: ms since it appeared. left: ms since everything was ready, below 0 = still loading. done: how much is loaded, 0 to 1. The ring itself is the bar: it fills from the top, and when it is round it opens like a door, with the desktop behind it.
        public const int Going = 1250, Least = 2300, Closing = 900, Dimming = 1150;
        static float Door(float x) { return x * .35f + Soft(x) * .65f; }
        public static Moment Loading(double clock, double t, double left, double done)
        {
            float open = left < 0 ? 0 : Door(Part(left, 130, Going));
            return new Moment { Fade = 1, Dark = 1 - Soft(Part(t, 0, 120)), Portal = open, Time = (float)clock, Intro = 1, Shrink = Born(t), Night = 1 - Soft(Part(t, 200, 1300)), Line = Flash(t, 110, 620), Wave = left < 0 ? Part(t, 260, 1500) : Part(left, 0, 900),
                Arc = 1 + (float)Math.Max(0, Math.Min(1, left < 0 ? done * Soft(Part(t, 500, 1100)) : 1)), Name = Part(t, 520, 2000) * 1.15f, NameStrength = Soft(Part(t, 450, 600)) * (left < 0 ? 1 : 1 - Part(left, 0, 260)), Words = 0, Sweep = 1 };
        }
        // Switching off. t: ms since it appeared: the ring closes around the desktop, and its light runs out in the time that Esc still stops it. dim: ms since it is certain, below 0 = not yet: what is left falls to the middle, one line of light, dark.
        // A restart does not run out: it turns, faster and faster. left: ms since it was stopped or the PC woke up: the door opens again.
        public static Moment Farewell(double clock, double t, double dim, double left, bool again, double grace)
        {
            float shut = 1 - Door(Part(t, 0, Closing)), back = left < 0 ? 0 : Door(Part(left, 0, Going)), open = left < 0 ? 0 : Soft(Part(left, 0, 350)), spent = Part(t, Closing, grace), small = dim < 0 ? 0 : Part(dim, 60, 760), fall = small * small * small;
            float whirl = again ? 6.2832f * (1.25f * spent * spent + (dim < 0 ? 0 : 1.25f * 2 * (float)(dim / Math.Max(1, grace - Closing)) + .9f * fall)) : 0, arc = again ? 1 - .66f * Soft(spent) - .22f * fall : 1 - spent; arc += (1 - arc) * open;
            float words = (dim < 0 ? 1 : 1 - Part(dim, 0, 220)) * (left < 0 ? 1 : 1 - Part(left, 0, 260));
            return new Moment { Fade = 1, Time = (float)clock, Intro = 1, Portal = Math.Max(shut, back), Name = Part(t, 600, 1750) * 1.15f, NameStrength = Soft(Part(t, 550, 700)) * words, Words = 0, Sweep = 1, Arc = 1 + Math.Max(0, Math.Min(1, arc)), Turn = whirl,
                Night = dim < 0 ? 0 : Soft(Part(dim, 0, 520)) * (1 - open), Shrink = fall * .985f * (1 - open), Line = dim < 0 ? 0 : Flash(dim - 640, 90, 430) * (1 - open), Dark = dim < 0 ? 0 : Soft(Part(dim, 960, Dimming)) * (1 - open) };
        }
        // The older ending, kept for the pictures: the ring comes back and light writes the name.
        public static Moment Welcome(double clock, double t)
        {
            float back = 1 - Out(Part(t, 0, 950)); return new Moment { Fade = 1, Time = (float)clock, Intro = 1, Portal = t >= 950 ? 0 : Math.Max(.0001f, back), Name = Part(t, 520, 2300) * 1.15f, NameStrength = Soft(Part(t, 450, 560)), Stars = (float)Math.Pow(Part(t, 2950, Greeting), 1.25) };
        }
    }
}

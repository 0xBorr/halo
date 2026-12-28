using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace HaloGlow
{
    // The small text file from which the sign-in screen knows the name, the weather and which parts to show.
    // An ordinary account writes it, the sign-in screen reads it: so it is only words and whole numbers, everything is checked, and anything odd is left out.
    public sealed class Feed
    {
        public struct Hour { public int At, Temp, Code; public bool Day; }
        public struct DayItem { public int Week, Low, High, Code; }   // Week: 0 = Sunday

        public const int MostBytes = 4096, MostLines = 60; public const string First = "HALO-SIGNIN 1";
        public static readonly string[] Parts = { "clock", "weather", "hours", "days", "sky", "song", "battery", "hello" };   // sky: the weather is also visible in the picture
        public static string Folder { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Halo Sign-in"); } }
        public static string FileName { get { return Path.Combine(Folder, "signin.txt"); } }

        public string Name = "", Place = ""; public bool Clock = true, Weather = true, Hours_, Days_, Sky, Twelve, Song_, Battery, Hello;
        public string Title = "", Artist = ""; public DateTime Until = DateTime.MinValue, Seen = DateTime.MinValue;   // a song, and when it ends at the latest; Seen: when Halo's own lock screen was left
        public DateTime Taken = DateTime.MinValue; public bool HasNow, Day; public int Temp, Code, Humid, Wind;
        public readonly List<Hour> Hours = new List<Hour>(); public readonly List<DayItem> Days = new List<DayItem>();

        // Never throws. null = not a file of ours.
        public static Feed Parse(byte[] b, int count)
        {
            if (b == null || count <= 0 || count > MostBytes || count > b.Length) return null; string s; try { s = new UTF8Encoding(false, true).GetString(b, 0, count); } catch (ArgumentException) { return null; }
            string[] lines = s.Split('\n'); if (lines.Length > MostLines || lines[0].TrimEnd('\r') != First) return null; var f = new Feed();
            for (int i = 1; i < lines.Length; i++)
            {
                string l = lines[i].TrimEnd('\r'); int e = l.IndexOf('='); if (e < 1 || l.Length > 100) continue; string k = l.Substring(0, e), v = l.Substring(e + 1); int[] n;
                if (k == "name") f.Name = Words(v, 24); else if (k == "place") f.Place = Words(v, 28);
                else if (k == "parts") { var on = new HashSet<string>(v.Split(',')); f.Clock = on.Contains("clock"); f.Weather = on.Contains("weather"); f.Hours_ = on.Contains("hours"); f.Days_ = on.Contains("days"); f.Sky = on.Contains("sky"); f.Song_ = on.Contains("song"); f.Battery = on.Contains("battery"); f.Hello = on.Contains("hello"); }
                else if (k == "clock") f.Twelve = v == "12";
                else if (k == "taken") f.Taken = Moment(v); else if (k == "until") f.Until = Moment(v); else if (k == "seen") f.Seen = Moment(v);
                else if (k == "song") f.Title = Words(v, 34); else if (k == "artist") f.Artist = Words(v, 34);
                else if (k == "now") { if (Numbers(v, out n, -90, 70, 0, 99, 0, 1, 0, 100, 0, 450)) { f.HasNow = true; f.Temp = n[0]; f.Code = n[1]; f.Day = n[2] == 1; f.Humid = n[3]; f.Wind = n[4]; } }
                else if (k == "hour") { if (f.Hours.Count < 12 && Numbers(v, out n, 0, 23, -90, 70, 0, 99, 0, 1)) f.Hours.Add(new Hour { At = n[0], Temp = n[1], Code = n[2], Day = n[3] == 1 }); }
                else if (k == "day") { if (f.Days.Count < 7 && Numbers(v, out n, 0, 6, -90, 70, -90, 70, 0, 99) && n[1] <= n[2]) f.Days.Add(new DayItem { Week = n[0], Low = n[1], High = n[2], Code = n[3] }); }
            }
            return f;
        }
        static DateTime Moment(string v) { long t; return v.Length <= 11 && Digits(v) && long.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out t) && t > 1600000000L && t < 7000000000L ? new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(t) : DateTime.MinValue; }
        public static string Stamp(DateTime utc) { return ((long)(utc - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds).ToString(CultureInfo.InvariantCulture); }
        static bool Digits(string s) { if (s.Length == 0) return false; foreach (char c in s) if (c < '0' || c > '9') return false; return true; }
        // Exactly as many whole numbers as there are ranges, each inside its range.
        static bool Numbers(string s, out int[] n, params int[] range)
        {
            string[] p = s.Split(','); n = new int[range.Length / 2]; if (p.Length != n.Length) return false;
            for (int i = 0; i < n.Length; i++) { string x = p[i]; bool minus = x.StartsWith("-", StringComparison.Ordinal); if (minus) x = x.Substring(1); if (x.Length > 3 || !Digits(x)) return false; int v = int.Parse(x, NumberStyles.None, CultureInfo.InvariantCulture); if (minus) v = -v; if (v < range[2 * i] || v > range[2 * i + 1]) return false; n[i] = v; }
            return true;
        }
        // Letters of European alphabets, digits, space and a few marks. No signs that turn, stack or hide text.
        public static string Words(string s, int most)
        {
            var b = new StringBuilder(); bool gap = false;
            foreach (char c in s ?? "")
            {
                if (c == ' ') { gap = b.Length > 0; continue; } bool ok = c < 0x0530 && char.IsLetter(c) || c >= '0' && c <= '9' || c == '-' || c == '\'' || c == '.' || c == '\u2019'; if (!ok) continue;
                if (b.Length + (gap ? 2 : 1) > most) break; if (gap) { b.Append(' '); gap = false; } b.Append(c);
            }
            return b.ToString();
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeFileHandle CreateFile(string n, uint access, uint share, IntPtr sec, uint how, uint flags, IntPtr t);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern uint GetFinalPathNameByHandle(SafeFileHandle h, StringBuilder s, uint n, uint f);
        [DllImport("kernel32.dll")] static extern bool GetFileInformationByHandle(SafeFileHandle h, out INFO i);
        [DllImport("kernel32.dll")] static extern int GetFileType(SafeFileHandle h);
        [StructLayout(LayoutKind.Sequential, Pack = 4)] struct INFO { public uint Attr; public long A, B, C; public uint Vol, SizeHigh, SizeLow, Links, High, Low; }
        // Links, other places and large files are refused. Opening can be held up by whoever owns the file: call this away from the thread that draws.
        public static Feed Read(string file)
        {
            try
            {
                using (SafeFileHandle h = CreateFile(file, 0x80000000, 7, IntPtr.Zero, 3, 0x00200000 | 0x00100000, IntPtr.Zero))   // open the link itself, not where it points; nobody may borrow our rights
                {
                    INFO i; if (h.IsInvalid || GetFileType(h) != 1 || !GetFileInformationByHandle(h, out i) || (i.Attr & 0x410) != 0 || i.Links != 1 || i.SizeHigh != 0 || i.SizeLow == 0 || i.SizeLow > MostBytes) return null;
                    var real = new StringBuilder(600); uint n = GetFinalPathNameByHandle(h, real, 600, 0); if (n == 0 || n >= 600 || !string.Equals(real.ToString(), @"\\?\" + Path.GetFullPath(file), StringComparison.OrdinalIgnoreCase)) return null;
                    using (var s = new FileStream(h, FileAccess.Read, 1)) { var b = new byte[MostBytes + 1]; int all = 0, got; while (all < b.Length && (got = s.Read(b, all, b.Length - all)) > 0) all += got; return Parse(b, all); }
                }
            }
            catch { return null; }
        }

        // For Halo, which writes it.
        public string Text()
        {
            var b = new StringBuilder(First + "\n"); var c = CultureInfo.InvariantCulture; var on = new List<string>(); if (Clock) on.Add("clock"); if (Weather) on.Add("weather"); if (Hours_) on.Add("hours"); if (Days_) on.Add("days"); if (Sky) on.Add("sky"); if (Song_) on.Add("song"); if (Battery) on.Add("battery"); if (Hello) on.Add("hello");
            b.Append("name=" + Words(Name, 24) + "\nplace=" + Words(Place, 28) + "\nparts=" + string.Join(",", on) + "\nclock=" + (Twelve ? "12" : "24") + "\n"); if (Taken > new DateTime(2021, 1, 1)) b.Append("taken=" + ((long)(Taken - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds).ToString(c) + "\n");
            if (Title != "" && Until > new DateTime(2021, 1, 1)) b.Append("song=" + Words(Title, 34) + "\nartist=" + Words(Artist, 34) + "\nuntil=" + Stamp(Until) + "\n"); if (Seen > new DateTime(2021, 1, 1)) b.Append("seen=" + Stamp(Seen) + "\n");
            if (HasNow) b.Append(string.Format(c, "now={0},{1},{2},{3},{4}\n", Temp, Code, Day ? 1 : 0, Humid, Wind));
            foreach (Hour h in Hours) b.Append(string.Format(c, "hour={0},{1},{2},{3}\n", h.At, h.Temp, h.Code, h.Day ? 1 : 0)); foreach (DayItem d in Days) b.Append(string.Format(c, "day={0},{1},{2},{3}\n", d.Week, d.Low, d.High, d.Code)); return b.ToString();
        }

        // ---- meaning of the weather numbers (the same as in Halo)
        public static int Sign(int k, bool day) { return k == 0 ? (day ? 0 : 1) : k <= 2 ? (day ? 2 : 3) : k == 3 ? 4 : k <= 48 ? 5 : k <= 67 ? 6 : k <= 77 ? 7 : k <= 82 ? 6 : k <= 86 ? 7 : 8; }
        public static string Word(int k) { return k == 0 ? "Clear" : k <= 2 ? "Partly cloudy" : k == 3 ? "Cloudy" : k <= 48 ? "Fog" : k <= 57 ? "Drizzle" : k <= 67 ? "Rain" : k <= 77 ? "Snow" : k <= 82 ? "Showers" : k <= 86 ? "Snow showers" : "Thunderstorm"; }
        public static int Mood(int k) { int s = Sign(k, true); return s == 4 ? 1 : s == 6 ? 2 : s == 7 ? 3 : s == 8 ? 4 : s == 5 ? 5 : 0; }   // for the scene: 0 clear, 1 cloud, 2 rain, 3 snow, 4 storm, 5 fog
    }
}

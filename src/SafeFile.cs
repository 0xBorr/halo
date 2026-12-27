using System; using System.IO; using System.Text; using System.Threading;
namespace Halo
{
    // Small files that must survive anything: a power cut while writing, a full disk, another program that holds the file for a moment.
    // Beside the file stand .last (the one before the latest) and .day (the last good one of an earlier day). Reading takes the newest one that makes sense.
    public static class SafeFile
    {
        static readonly object gate = new object();
        public static bool Whole(string t) { t = (t ?? "").Trim(); return t.Length > 1 && t[0] == '{' && t[t.Length - 1] == '}'; }   // not cut off in the middle
        static string Get(string f)   // null: not there, or it stays locked
        {
            for (int i = 0; ; i++) try { if (!File.Exists(f)) return null; using (var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var r = new StreamReader(s, Encoding.UTF8)) return r.ReadToEnd(); }
                catch (Exception e) { if (i >= 12 || !(e is IOException || e is UnauthorizedAccessException)) { Log.Write(Path.GetFileName(f) + " cannot be read: " + e.Message); return null; } Thread.Sleep(50); }
        }
        // good: does this text make sense? from: which file it came from. Null when there is nothing usable at all.
        public static string Read(string file, Func<string, bool> good, out string from)
        {
            foreach (string end in new[] { "", ".last", ".day" })
            {
                string s = Get(file + end); if (s == null || s.Trim('\0', ' ', '\r', '\n', '\t') == "") continue; bool ok; try { ok = good(s); } catch (Exception) { ok = false; }
                if (ok) { from = file + end; return s; }
            }
            from = null; return null;
        }
        // Really on the disk before the old one goes. Throws when it cannot be written; the old file is then still whole.
        public static void Write(string file, string text)
        {
            lock (gate)
            {
                string tmp = file + "." + System.Diagnostics.Process.GetCurrentProcess().Id + ".tmp", last = file + ".last", day = file + ".day"; byte[] b = new UTF8Encoding(false).GetBytes(text);
                try
                {
                    using (var s = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough)) { s.Write(b, 0, b.Length); s.Flush(true); }
                    for (int i = 0; ; i++) try
                        {
                            if (!File.Exists(file)) { File.Move(tmp, file); if (!File.Exists(last)) File.Copy(file, last); return; }
                            if (new FileInfo(file).Length > 2 && (!File.Exists(day) || File.GetLastWriteTime(day).Date < File.GetLastWriteTime(file).Date)) File.Copy(file, day, true);
                            File.Replace(tmp, file, last, true); return;
                        }
                        catch (Exception e) { if (i >= 12 || !(e is IOException || e is UnauthorizedAccessException)) throw; Thread.Sleep(50); }
                }
                finally { try { if (File.Exists(tmp)) File.Delete(tmp); } catch (Exception) { } }
            }
        }
        // Easy to edit by hand: one value per line.
        public static string Indent(string s)
        {
            var o = new StringBuilder(s.Length * 2); int depth = 0; bool str = false, esc = false;
            foreach (char c in s)
            {
                if (str) { o.Append(c); if (esc) esc = false; else if (c == '\\') esc = true; else if (c == '"') str = false; continue; }
                if (c == '"') { str = true; o.Append(c); continue; }
                if (c == '}' || c == ']') { depth--; o.Append("\r\n").Append(' ', Math.Max(0, depth) * 2); }
                o.Append(c); if (c == '{' || c == '[') { depth++; o.Append("\r\n").Append(' ', depth * 2); } if (c == ',') o.Append("\r\n").Append(' ', depth * 2);
            }
            return o.ToString();
        }
    }
}

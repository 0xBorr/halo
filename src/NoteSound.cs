using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Runtime.InteropServices; using Microsoft.Win32;
namespace Halo
{
    // The sound of a notification. Windows plays it, at the right moment and for every app that has no sound of its own; Halo only tells it which file. What was there before is kept and comes back.
    static class NoteSound
    {
        public static readonly string[] Names = { "Wood", "Glass", "Pearl", "Calm", "Windows", "None" }; static readonly string[] events = { "Notification.Default", "Notification.IM", "Notification.Mail", "Notification.Reminder", "Notification.SMS" }; static readonly object gate = new object();
        internal static string Root = @"AppEvents\Schemes\Apps\.Default\", Folder = null; static string Dir { get { return Folder ?? Path.Combine(Config.Dir, "sounds"); } } static string Note { get { return Path.Combine(Dir, "before.txt"); } }
        [DllImport("winmm.dll", CharSet = CharSet.Unicode, EntryPoint = "PlaySoundW")] static extern bool PlaySound(string file, IntPtr m, uint f);
        internal static byte[] Make(string name, int volume)
        {
            SoundClip c = SoundMaker.Note(name); double v = volume / 100.0, k = (0.03 + 0.55 * v * v) / SoundMaker.Peak(c); if (volume <= 0) k = 0; int n = c.Data.Length; var o = new MemoryStream(); var w = new BinaryWriter(o); Action<string> tag = t => w.Write(System.Text.Encoding.ASCII.GetBytes(t));
            tag("RIFF"); w.Write(36 + n * 2); tag("WAVEfmt "); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(48000); w.Write(96000); w.Write((short)2); w.Write((short)16); tag("data"); w.Write(n * 2); foreach (float x in c.Data) w.Write((short)(Math.Max(-1, Math.Min(1, x * k)) * 32767)); return o.ToArray();
        }
        static string Put(string name, int volume) { Directory.CreateDirectory(Dir); string f = Path.Combine(Dir, "note-" + name.ToLowerInvariant() + "-" + volume + ".wav"); if (!File.Exists(f)) { File.WriteAllBytes(f + ".new", Make(name, volume)); File.Move(f + ".new", f); } return f; }
        // Call at the start and after every change. Quiet mode is silent too.
        public static void Apply(bool hear)
        {
            if (App.Preview) return; string name = Config.Now.NoteSound; int volume = Config.Now.NoteLoud; bool quiet = Config.Now.Quiet;
            System.Threading.Tasks.Task.Run(delegate { try { Set(name, volume, quiet); if (hear && Array.IndexOf(Names, name) < 4) PlaySound(Put(name, volume), IntPtr.Zero, 0x20003); } catch (Exception e) { Log.Write("notification sound: " + e.Message); } });
        }
        internal static void Set(string name, int volume, bool quiet)
        {
            lock (gate)
            {
                int i = Array.IndexOf(Names, name); if (i < 0) i = 0; if (i == 4 && !quiet) { Restore(); return; } string file = quiet || i == 5 || volume <= 0 ? "" : Put(Names[i], volume);
                if (!File.Exists(Note)) { Directory.CreateDirectory(Dir); File.WriteAllLines(Note, events.Select(e => { using (var k = Registry.CurrentUser.OpenSubKey(Root + e + @"\.Current")) { object v = k == null ? null : k.GetValue("", null, RegistryValueOptions.DoNotExpandEnvironmentNames); return e + "|" + (v == null ? "-" : "=" + v); } }).ToArray()); }
                foreach (string e in events) using (var k = Registry.CurrentUser.CreateSubKey(Root + e + @"\.Current")) k.SetValue("", file);
            }
        }
        static bool Mine(string v) { return v == "" || v.StartsWith(Dir + "\\", StringComparison.OrdinalIgnoreCase); }
        static void Restore()   // only what Halo put there; a sound that was chosen since stays
        {
            if (!File.Exists(Note)) return; foreach (string l in File.ReadAllLines(Note)) { int at = l.IndexOf('|'); if (at < 0 || !events.Contains(l.Substring(0, at))) continue; using (var k = Registry.CurrentUser.CreateSubKey(Root + l.Substring(0, at) + @"\.Current")) { if (!Mine(k.GetValue("") as string ?? "")) continue; string old = l.Substring(at + 1); if (old == "-") k.DeleteValue("", false); else k.SetValue("", old.Substring(1)); } } File.Delete(Note);
        }
        public static void Back() { if (App.Preview) return; lock (gate) try { Restore(); } catch (Exception e) { Log.Write("notification sound: " + e.Message); } }
        internal static string Check()   // in a corner of the registry of its own
        {
            string root = Root, folder = Folder; const string corner = @"Software\HaloSoundCheck\"; try
            {
                Root = corner; Folder = Path.Combine(Path.GetTempPath(), "halo-sound-check-" + System.Diagnostics.Process.GetCurrentProcess().Id); Func<int, string> now = i => { using (var k = Registry.CurrentUser.OpenSubKey(corner + events[i] + @"\.Current")) return k == null ? null : k.GetValue("") as string; }; using (var k = Registry.CurrentUser.CreateSubKey(corner + events[0] + @"\.Current")) k.SetValue("", "old.wav");
                Set("Glass", 60, false); if (!File.Exists(now(0)) || now(1) != now(0)) return "not set"; Set("Wood", 40, false); if (!now(0).Contains("wood-40")) return "not changed"; Set("Wood", 40, true); if (now(0) != "") return "not quiet"; Set("Windows", 40, false); if (now(0) != "old.wav" || now(1) != null) return "not put back"; Set("None", 40, false); if (now(0) != "") return "none is not silent";
                using (var k = Registry.CurrentUser.CreateSubKey(corner + events[0] + @"\.Current")) k.SetValue("", "chosen.wav"); Restore(); if (now(0) != "chosen.wav") return "own choice lost"; return "";
            }
            finally { try { Registry.CurrentUser.DeleteSubKeyTree(corner.TrimEnd('\\'), false); if (Directory.Exists(Folder)) Directory.Delete(Folder, true); } catch (Exception) { } Root = root; Folder = folder; }
        }
    }
}

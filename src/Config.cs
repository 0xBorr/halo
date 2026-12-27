using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

namespace Halo
{
    public class Pin { public string Name { get; set; } public string Target { get; set; } public string Match { get; set; } }

    // Saved as halo.json next to Halo.exe. Missing entries fall back to these defaults.
    public partial class Config
    {
        public static string Dir = AppDomain.CurrentDomain.BaseDirectory;
        static readonly string[] Music = { "spotify", "applemusic", "itunes", "tidal", "deezer", "amazonmusic", "amazon music", "qobuz", "foobar2000", "musicbee", "winamp", "aimp", "zunemusic", "plexamp", "cider", "youtube music", "youtube-music", "ytmdesktop", "th-ch" };
        public static Config Now = new Config();
        static string FileName { get { return Path.Combine(Dir, "halo.json"); } }

        public string Accent { get; set; }
        public int BarHeight { get; set; }
        public int Gap { get; set; }
        public int DockIcon { get; set; }
        public double DockZoom { get; set; }
        public bool DockAutoHide { get; set; }
        public bool Tiling { get; set; }
        public bool FreeWindows { get; set; }             // set once: older settings still asked for tiling
        public bool Snap { get; set; }                    // places at the edges and on the board at the top
        public bool DragTrail { get; set; }
        public string Layout { get; set; }
        public int Workspaces { get; set; }
        public int AnimationMs { get; set; }
        public bool HideWindowsTaskbar { get; set; }
        public string City { get; set; }
        public string UserName { get; set; }   // empty = the Windows name
        public double Lat { get; set; }
        public double Lon { get; set; }
        public string Terminal { get; set; }
        public bool AutoStart { get; set; }
        public List<Pin> Pins { get; set; }
        public List<string> NeverTile { get; set; }
        public List<string> MusicApps { get; set; }       // only these programs count as music
        public bool SongPopup { get; set; }               // the card that announces a new song
        public bool SongInGames { get; set; }             // also over games and full screen windows
        public bool HaloToasts { get; set; }              // Halo shows new notifications itself
        public bool ToastAsked { get; set; }
        public string NoteSound { get; set; } public int NoteLoud { get; set; }   // the sound of a notification, and how loud (0 to 100)
        public bool Quiet { get; set; }                   // do not disturb: no pop-ups from Halo, no ringing bell
        public LightSet Lights { get; set; }              // RGB; off until you choose something
        public bool Welcome { get; set; }                 // greeting after sign-in

        public int StartTab { get; set; }                 // 0 games, 1 utilities
        public Dictionary<string, string> Shelf { get; set; }   // apps moved to the other tab by hand
        public Dictionary<string, int> Dimmed { get; set; }   // monitors that ignore brightness: how bright Halo keeps them
        public bool PlainApps { get; set; }               // true: Windows' own Notepad, Paint and Calculator
        internal bool OwnApps { get { return !PlainApps; } }
        public bool NightOn { get; set; }                 // warm colours
        public bool NightAuto { get; set; }               // by the clock
        public int NightFrom { get; set; }
        public int NightTo { get; set; }
        public double NightWarm { get; set; }
        public MoveSet Moves { get; set; }                // dock previews and window animations
        public SoundSet Sounds { get; set; }              // keyboard sounds; off until you choose them
        public bool LockShow { get; set; }                // the living lock screen
        public int LockIdle { get; set; }                 // minutes until it starts by itself; 0 = only when asked
        public List<string> LockParts { get; set; }

        public Config()
        {
            NightFrom = 21; NightTo = 7; NightWarm = 0.55; Accent = "#8AB4FF"; BarHeight = 32; Gap = 0; UserName = ""; DockIcon = 44; DockZoom = 1.45; DockAutoHide = true;
            Tiling = false; Snap = DragTrail = true; Layout = "dwindle"; Workspaces = 5; AnimationMs = 190; HideWindowsTaskbar = true;
            NoteSound = "Windows"; NoteLoud = 65; City = ""; Terminal = "wt.exe"; AutoStart = true; Pins = new List<Pin>();
            NeverTile = new List<string>(); MusicApps = new List<string>(Music); SongPopup = SongInGames = true; Welcome = true; Lights = new LightSet(); Moves = new MoveSet(); Sounds = new SoundSet(); LockShow = true; LockParts = new List<string> { "weather", "music", "status", "stars", "light" };
        }

        // Before the loading screen, so without the slow reading of everything. Unsure means yes.
        internal static bool WantsStart() { try { return !System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(FileName), "\"AutoStart\"\\s*:\\s*false"); } catch (Exception) { return true; } }
        static bool sure;   // the file was read, or there is none yet
        static JavaScriptSerializer Json() { return new JavaScriptSerializer { MaxJsonLength = 20000000 }; }
        // One value that no longer fits (another version of Halo wrote it) only costs that value, not all the others.
        internal static Config Parse(string t)
        {
            if (!SafeFile.Whole(t)) return null; try { return Json().Deserialize<Config>(t); } catch (Exception) { }
            var all = Json().DeserializeObject(t) as Dictionary<string, object>; if (all == null) return null; var c = new Config(); int bad = 0;
            foreach (var x in all) try
                {
                    var p = typeof(Config).GetProperty(x.Key); if (p == null || !p.CanWrite || p.GetIndexParameters().Length > 0) continue;
                    p.SetValue(c, p.GetValue(Json().Deserialize<Config>(Json().Serialize(new Dictionary<string, object> { { x.Key, x.Value } })), null), null);
                }
                catch (Exception e) { bad++; Log.Write("halo.json: " + x.Key + " does not fit and is standard again: " + e.Message); }
            return bad < all.Count ? c : null;
        }
        public static void Load()
        {
            // A file that cannot be read must never be taken for "no settings yet": the next save would write the defaults over everything somebody chose.
            Config read = null; string from; bool there = File.Exists(FileName) || File.Exists(FileName + ".last");
            SafeFile.Read(FileName, t => { read = Parse(t); return read != null; }, out from); Now = read ?? new Config(); sure = read != null || !there;
            if (read != null && from != FileName) Log.Write("halo.json was damaged; " + Path.GetFileName(from) + " is used instead");
            if (!sure) { Log.Write("halo.json could not be read, using defaults for now"); try { File.Copy(FileName, FileName + ".damaged", true); sure = true; } catch (Exception e) { Log.Write("halo.json stays untouched: " + e.Message); } }
            Now.Workspaces = Math.Max(1, Math.Min(9, Now.Workspaces));
            Now.Gap = Math.Max(0, Math.Min(60, Now.Gap));
            Now.DockIcon = Math.Max(24, Math.Min(96, Now.DockIcon));
            Now.DockZoom = Math.Max(1, Math.Min(2, Now.DockZoom));
            Now.BarHeight = Math.Max(24, Math.Min(60, Now.BarHeight));
            Now.AnimationMs = Math.Max(0, Math.Min(600, Now.AnimationMs));
            Now.NightFrom = Math.Max(0, Math.Min(23, Now.NightFrom)); Now.NightTo = Math.Max(0, Math.Min(23, Now.NightTo)); Now.NightWarm = Math.Max(0.1, Math.Min(1, Now.NightWarm));
            if (!Now.FreeWindows) { Now.FreeWindows = true; Now.Tiling = false; }
            if (Now.Moves == null) Now.Moves = new MoveSet(); Now.Moves.Fix(); if (Now.Lights == null) Now.Lights = new LightSet(); if (Now.Lights.Trims == null) Now.Lights.Trims = new List<LightTrim>(); Now.Lights.Trims.RemoveAll(t => t == null || t.Id == null); foreach (LightTrim t in Now.Lights.Trims) if (t.Own == null) t.Own = ""; if (Now.Sounds == null) Now.Sounds = new SoundSet(); Now.Sounds.Fix(); if (Now.LockParts == null) Now.LockParts = new Config().LockParts; Now.LockIdle = Math.Max(0, Math.Min(240, Now.LockIdle));
            if (Now.Pins == null) Now.Pins = new List<Pin>();
            if (Now.NeverTile == null) Now.NeverTile = new List<string>();
            if (Now.MusicApps == null || Now.MusicApps.Count == 0) Now.MusicApps = new List<string>(Music);
        }

        public static void Save()
        {
            if (!sure) { Log.Write("not saved: the settings on the disk were never read"); return; }
            try
            {
                string s = SafeFile.Indent(Json().Serialize(Now).Replace("\\u0026", "&").Replace("\\u0027", "'"));
                if (Json().Deserialize<Config>(s) == null) throw new InvalidDataException("the text does not read back"); SafeFile.Write(FileName, s);
            }
            catch (Exception e) { Log.Write("save failed: " + e.Message); }
        }
    }
}

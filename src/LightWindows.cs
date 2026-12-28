using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Windows.Media; using Microsoft.Win32; using Windows.Devices.Enumeration;
namespace Halo
{
    public class LightMore { public bool Windows { get; set; } public LightMore() { Windows = true; } }
    public partial class Config { LightMore lightMore; public LightMore LightMore { get { if (lightMore == null) lightMore = new LightMore(); return lightMore; } set { lightMore = value; } } }

    // Lights that Windows 11 itself can steer ("Dynamic Lighting"), of any brand. Halo only fills in the choice that stands in the settings of Windows; what was there is kept and comes back.
    static class WinLight
    {
        const string Root = @"Software\Microsoft\Lighting"; static string Note { get { return Path.Combine(Config.Dir, "windows-lights-before.txt"); } }
        static readonly string[] names = { "AmbientLightingEnabled", "UseSystemAccentColor", "Color", "EffectType", "Speed", "Brightness", "ControlledByForegroundApp" }; public static List<string> Found = new List<string>(); static bool looked, there; public static string Why = "No gear that Windows can light"; public static bool Changed;
        // Never on the UI thread.
        public static bool Look()
        {
            looked = true; there = false; Found = new List<string>(); try { Found = Lamps(); } catch (Exception e) { Why = "Needs Windows 11"; if (!(e is TypeLoadException)) Log.Write("lights of Windows: " + e.Message); return false; }
            if (Found.Count == 0) { Why = "No gear that Windows can light"; return false; } using (var k = Registry.CurrentUser.OpenSubKey(Root)) if (k == null) { Why = "Needs a newer Windows 11"; return false; } return there = true;
        }
        public static bool Here { get { return looked ? there : Look(); } }
        static List<string> Lamps() { return Blue.Get(DeviceInformation.FindAllAsync(global::Windows.Devices.Lights.LampArray.GetDeviceSelector()), 5000).Select(d => string.IsNullOrEmpty(d.Name) ? "Light" : d.Name).ToList(); }
        static int Effect(int mode) { return mode == 1 || mode == 3 ? 1 : mode == 4 ? 4 : mode == 6 ? 2 : 0; }   // of Windows: 0 one colour, 1 breathing, 2 rainbow, 4 wave
        public static string Set(int mode, Color c, int bright, int speed)
        {
            if (!Here) return Why; if (mode == 8) { c = Colors.Black; bright = 0; } int[] v = { 1, 0, unchecked((int)(0xFF000000u | (uint)c.B << 16 | (uint)c.G << 8 | c.R)), Effect(mode), speed <= 0 ? 2 : speed == 1 ? 5 : 8, Math.Max(0, Math.Min(100, bright)), 0 };
            using (var k = Registry.CurrentUser.CreateSubKey(Root)) { if (!File.Exists(Note)) File.WriteAllLines(Note, names.Select(n => n + "|" + (k.GetValue(n) is int ? "" + (int)k.GetValue(n) : "-")).ToArray()); for (int i = names.Length - 1; i >= 0; i--) if (!(k.GetValue(names[i]) is int) || (int)k.GetValue(names[i]) != v[i]) k.SetValue(names[i], v[i], RegistryValueKind.DWord); }
            Changed = true; return "";
        }
        public static bool Kept { get { return File.Exists(Note); } }
        public static bool Restore()
        {
            if (!Kept) return true; using (var k = Registry.CurrentUser.CreateSubKey(Root)) foreach (string l in File.ReadAllLines(Note)) { string[] p = l.Split('|'); int v; if (p.Length != 2 || !names.Contains(p[0])) continue; if (int.TryParse(p[1], out v)) k.SetValue(p[0], v, RegistryValueKind.DWord); else k.DeleteValue(p[0], false); } File.Delete(Note); Changed = false; return true;
        }
    }

    // Which lights Halo can really change on this PC.
    class LightScan
    {
        public bool Board, Card, Mouse, Windows; public string CardWhy = ""; public bool Any { get { return Board || Card || Mouse || Windows; } }
        public static LightScan Look()
        {
            var s = new LightScan(); if (App.Preview) return s; Action<string, Action> part = (n, a) => { try { a(); } catch (Exception e) { Log.Write("lights, " + n + ": " + e.Message); } };
            part("board", () => s.Board = Lights.Board.Here); part("card", () => { s.Card = CardLight.Here; s.CardWhy = CardLight.Why; }); part("logitech", () => s.Mouse = Lights.Mouse.Here); part("windows", () => s.Windows = WinLight.Look()); return s;
        }
    }
}

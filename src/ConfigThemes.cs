using System.Collections.Generic;
namespace Halo
{
    public class OwnTheme { public string Name { get; set; } public string Accent { get; set; } public string Tint { get; set; } public int Glass { get; set; } public int Corners { get; set; } }
    // How Halo's panels look. The accent itself stays where it was: Config.Accent.
    public class ThemeSet
    {
        public string Tint { get; set; }        // colour of the glass
        public int Glass { get; set; }          // 0 = as clear as text allows, 50 = normal, 100 = solid
        public int Corners { get; set; }        // 0 square, 1 small, 2 round
        public string Skin { get; set; } public int SkinMove { get; set; } public bool Keep { get; set; }   // a living look on the glass (SkinArt), "" for none; 0 it never moves, 1 when you use it, 2 always
        public List<OwnTheme> Own { get; set; }
        public ThemeSet() { Tint = Themes.Plain; Glass = 50; Corners = 2; Skin = ""; SkinMove = 1; Own = new List<OwnTheme>(); }
        internal void Fix() { if (SkinArt.Find(Skin) == null) Skin = ""; if (SkinMove < 0 || SkinMove > 2) SkinMove = 1; if (!Themes.Is(Tint)) Tint = Themes.Plain; if (Glass < 0 || Glass > 100) Glass = 50; if (Corners < 0 || Corners > 2) Corners = 2; if (Own == null) Own = new List<OwnTheme>(); Own.RemoveAll(o => o == null || string.IsNullOrEmpty(o.Name) || !Themes.Is(o.Accent) || !Themes.Is(o.Tint)); }
    }
    public partial class Config { ThemeSet theme; public ThemeSet Theme { get { if (theme == null) theme = new ThemeSet(); return theme; } set { theme = value; if (theme != null) theme.Fix(); } } }
}

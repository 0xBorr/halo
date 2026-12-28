namespace Halo
{
    // The letters of Halo itself. "" = the font of Windows.
    public class FaceSet { public string Name { get; set; } public FaceSet() { Name = ""; } }
    // The small explanation under the pointer, in every window of Halo.
    public class TipSet
    {
        public bool On { get; set; } public int Size { get; set; } public int Wait { get; set; } public int Colour { get; set; }   // letters in points; milliseconds; one of Tips.Colours
        public TipSet() { On = true; Size = 12; Wait = 600; }
        internal void Fix() { if (Size < 10 || Size > 20) Size = 12; if (Wait < 0 || Wait > 3000) Wait = 600; if (Colour < 0 || Colour >= Tips.Colours.Length) Colour = 0; }
    }
    // The mouse pointer. Off = the one of Windows; Halo changes nothing until it is chosen.
    public class PointerSet
    {
        public bool On { get; set; } public int Shape { get; set; } public int Size { get; set; } public string Fill { get; set; } public string Edge { get; set; } public bool Shadow { get; set; } public bool Given { get; set; }
        public PointerSet() { Size = 1; Fill = "#101114"; Edge = "#FFFFFF"; Shadow = true; }
        internal void Fix() { if (Shape < 0 || Shape >= PointerArt.Shapes.Length) Shape = 0; if (Size < 0 || Size >= PointerArt.Sizes.Length) Size = 1; if (!Themes.Is(Fill)) Fill = "#101114"; if (!Themes.Is(Edge)) Edge = "#FFFFFF"; }
    }
    public partial class Config
    {
        FaceSet face; TipSet tips; PointerSet mouse;
        public FaceSet Face { get { if (face == null) face = new FaceSet(); return face; } set { face = value; if (face != null && face.Name == null) face.Name = ""; } }
        public TipSet Tip { get { if (tips == null) tips = new TipSet(); return tips; } set { tips = value; if (tips != null) tips.Fix(); } }
        public PointerSet Pointer { get { if (mouse == null) mouse = new PointerSet(); return mouse; } set { mouse = value; if (mouse != null) mouse.Fix(); } }
    }
}

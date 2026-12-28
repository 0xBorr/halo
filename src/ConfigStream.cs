using System.Collections.Generic;
using System.Globalization;
namespace Halo
{
    // Films and series in the user's own browser. On: which ones are shown in search.
    public class StreamSet
    {
        public string Browser { get; set; }          // program of the chosen browser; empty = Halo chooses, never Edge
        public List<string> On { get; set; }
        public StreamSet() { Browser = ""; On = new List<string> { "netflix", "disney", "prime", "youtube" }; try { if (RegionInfo.CurrentRegion.TwoLetterISORegionName == "NL") On.AddRange(new[] { "videoland", "npo" }); } catch (System.ArgumentException) { } }
    }
    public partial class Config { StreamSet streaming; public StreamSet Streaming { get { if (streaming == null) streaming = new StreamSet(); if (streaming.On == null) streaming.On = new List<string>(); if (streaming.Browser == null) streaming.Browser = ""; return streaming; } set { streaming = value; } } }
}

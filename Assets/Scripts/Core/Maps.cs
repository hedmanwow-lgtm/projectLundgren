using System.Collections.Generic;

namespace CSManager.Core
{
    /// <summary>Fictional map pool. CtBias is the base chance for the CT side to win a round on equal teams.</summary>
    public class MapInfo
    {
        public string Name;
        public double CtBias;
        public string Description;

        public MapInfo(string name, double ctBias, string description)
        {
            Name = name; CtBias = ctBias; Description = description;
        }
    }

    public static class Maps
    {
        public static readonly IReadOnlyList<MapInfo> Pool = new List<MapInfo>
        {
            new MapInfo("Ashgrove", 0.52, "Bränd skogsby med två smala bombplatser."),
            new MapInfo("Kessel Yard", 0.55, "Containerhamn med långa siktlinjer, AWP-vänlig."),
            new MapInfo("Saltmarsh", 0.49, "Öppen träskmark som gynnar aggressiva T-lag."),
            new MapInfo("Vantage", 0.53, "Glasfasader och vertikala vinklar i en kontorsskrapa."),
            new MapInfo("Ironworks", 0.51, "Stålverk med mycket utility-beroende mitt."),
            new MapInfo("Lumen", 0.50, "Neonupplyst nattmarknad, balanserad."),
            new MapInfo("Driftwood", 0.54, "Fiskeläge med trånga gränder och korta rotationer."),
        };

        public static MapInfo Get(string name)
        {
            foreach (var m in Pool) if (m.Name == name) return m;
            return Pool[0];
        }
    }
}

namespace Survival;

public enum Placement { Named, Cave, Pass }

/// A named place or a stage of the crossing. Hazard, wind, cover, visibility, temperature and
/// traversal replace the terrain's own on that tile; the features become its pools.
// Edges, Escape and Vantage are carried for systems not built yet: climbing cost (Map.EdgeBetween), combat escape, scouting.
public sealed record LocationDef(
    string Id, string Name, Placement Placement,
    double Hazard, double Wind, double Cover, double Visibility,
    double Weight = 0, IReadOnlyList<Terrain>? Terrain = null, bool Elite = false,
    string? Traits = null, string? DiscoveryText = null, string? FirstVisitEvent = null,
    double TemperatureDeltaF = 0, double Traversal = 1, bool Dark = false, bool Escape = false, bool Vantage = false,
    EdgeType? Edges = null, bool IsCrossingExit = false, IReadOnlyList<SiteFeature>? Features = null,
    int AtLeast = 0)
{
    public IReadOnlyList<SiteFeature> All => Features ?? NoFeatures;
    static readonly IReadOnlyList<SiteFeature> NoFeatures = Array.AsReadOnly(Array.Empty<SiteFeature>());
    public SiteWater? Water => All.OfType<SiteWater>().FirstOrDefault();
}

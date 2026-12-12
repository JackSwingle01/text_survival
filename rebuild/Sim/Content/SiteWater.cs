namespace Survival;

/// Open water is a source to draw from; ice adds to the ground's hazard.
/// Frozen: ice in its season (Map.IsFrozen); water that is not never freezes. Ice and Fish wait for ice holes and fishing.
public sealed record SiteWater(string Name, bool Frozen, double Fish, double Ice = 0, string? Description = null) : SiteFeature
{
    public double HazardDelta => !Frozen ? 0 : 0.15 + (Ice < 0.4 ? 0.20 : 0);
}

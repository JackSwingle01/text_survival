namespace Survival;

/// The ground at a place as it is (Ground.Underfoot), and its effects, from it alone: the column stays Ground's.
/// TroddenLevel is the place's trodden level (Trodden): a trodden edge's at its half of a tile, or the tile's own within it. GroundFrozenLevel: the share of the ground's water frozen.
public readonly record struct Surface(
    double SnowDepthM,
    double SnowPackingLevel,
    double SlushLevel,
    double CrustLevel,
    double MudLevel,
    double DampnessLevel,
    double StandingLiquidM,
    double IceM,
    bool Iced,
    double CoverHeightM,
    double TroddenLevel = 0,
    double GroundFrozenLevel = 0,
    double? AirWaterM = null)
{
    /// Snow deeper than this is what a foot stands on, hiding the footing of whatever is under it.
    const double SnowFootingDepthM = 0.05;
    /// Pond ice this thick is as slick as ice gets; a thinner film is slick in proportion.
    const double FullSlickIceM = 0.004;
    const double SlickIceHazardDelta = 0.35;
    const double TroddenSlickHazardDelta = 0.05;

    bool SnowIsFooting => SnowDepthM > SnowFootingDepthM;

    public bool Crusted => SnowIsFooting && CrustLevel > 0.25;

    public double WaterDepthM => StandingLiquidM + IceM;

    public double DrinkableWaterM => Iced ? 0 : StandingLiquidM;

    public Surface Trodden(double level) => level <= 0 ? this
        : this with { SnowPackingLevel = SnowPackingLevel + (1 - SnowPackingLevel) * level, TroddenLevel = level };

    public double TraversalFactor => GroundTraversalFactor(SnowDepthM, SnowPackingLevel, StandingLiquidM, MudLevel);

    /// On a trodden edge, which takes its tier's share of the mud's and water's slowdown off; its snow it packs instead.
    public double EasedTraversalFactor(double easeLevel) => GroundTraversalFactor(SnowDepthM, SnowPackingLevel, StandingLiquidM, MudLevel, easeLevel);

    public double HazardDelta => GroundHazardDelta(SnowDepthM, Crusted, TroddenLevel, IceM, MudLevel);

    public static double GroundTraversalFactor(double snowDepthM, double snowPackingLevel, double standingLiquidM, double mudLevel,
        double easeLevel = 0)
    {
        double factor = 1;
        if (snowDepthM > 0.02)
        {
            double looseness = 1 - 0.55 * snowPackingLevel;
            factor *= 1 + Math.Pow(snowDepthM / 0.10, 1.3) * 0.25 * looseness;
        }
        if (standingLiquidM > 0.01) factor *= 1 + standingLiquidM / Ground.MaxStandingWaterDepthM * 0.8 * (1 - easeLevel);
        factor *= 1 + mudLevel * 0.25 * (1 - easeLevel);
        return Math.Clamp(factor, 1, 6);
    }

    public static double GroundHazardDelta(double snowDepthM, bool crusted, double troddenLevel, double iceM, double mudLevel)
    {
        double hazard = 0;
        if (snowDepthM > SnowFootingDepthM)
        {
            hazard += 0.05;
            if (crusted) hazard += 0.10;
            hazard += TroddenSlickHazardDelta * troddenLevel;
        }
        else hazard += SlickIceHazardDelta * Math.Min(1, iceM / FullSlickIceM);
        hazard += mudLevel * 0.05;
        return Math.Clamp(hazard, 0, 0.5);
    }

    /// In proportion to how much of it is under the cover, floored: a discovery that can never be made should not have been placed.
    public double SearchFactor(double baseElevationM, double verticalExtentM)
    {
        const double Floor = 0.1;
        double extent = Math.Max(verticalExtentM, 0.05);
        double cover = CoverHeightM - baseElevationM;
        if (cover <= 0) return 1;
        return 1 - Math.Clamp(cover / extent, 0, 1) * (1 - Floor);
    }

    /// A body's, per minute, however it is held: hip-deep (0.9 m) in water or slush wets you all over, wet ground only your boots; dry snow or ice, nothing.
    public double ContactWettingRate(double currentWetnessPct)
    {
        double source = Math.Clamp(PondAndSlush + DampnessLevel * 0.05, 0, 1);
        if (source <= 0) return 0;
        return currentWetnessPct >= ContactCeiling ? 0 : source * BodyRate;
    }

    double PondAndSlush => Math.Clamp(StandingLiquidM / 0.15, 0, 1) + SlushLevel * 0.3;

    /// A thing lying here, with no ceiling; damp soil does not soak it.
    public double LyingWettingRate => Math.Clamp(PondAndSlush, 0, 1) * LyingRate;

    const double BodyRate = 0.12, LyingRate = 0.10;

    double ContactCeiling => Math.Clamp(Math.Max(StandingLiquidM, SnowDepthM * SlushLevel) / 0.9, 0.1, 1);
}

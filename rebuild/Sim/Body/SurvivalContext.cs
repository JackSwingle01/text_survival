namespace Survival;

public sealed record SurvivalContext
{
    public double AirTempF { get; init; } = 70;
    public double WindLevel { get; init; }
    public double? FireDryingWindLevel { get; init; }
    public double AirDryingFactor { get; init; } = 1;
    public double FireAirHeatF { get; init; }
    /// Radiant heat, °F added to the air. Faded out from the setpoint to a sweat (anyone that hot eases back); a hard cut would bounce the core.
    public double FireBonusF { get; init; }
    /// A carried torch's heat, °F. Not withheld when sweating: you cannot step back from a torch in your hand.
    public double TorchHeatF { get; init; }
    public double ClothingClo { get; init; }
    public double HandsClo { get; init; }
    public double FeetClo { get; init; }
    public double ClothingWeightKg { get; init; }
    /// Resin-sealed gear: keeps rain and wind out, and sweat vapour in.
    public double WaterproofingLevel { get; init; }
    public double OverheadCoverLevel { get; init; }
    public Precipitation Precipitation { get; init; }
    public double PrecipitationPct { get; init; }
    public double GroundWettingPctPerMinute { get; init; }
    /// The bedding's ground protection: 0 awake and on bare ground.
    public double GroundProtectionLevel { get; init; }
    public double BeddingQualityPct { get; init; } = NoBeddingQualityPct;
    public const double NoBeddingQualityPct = 0.3;
    public double ActivityFactor { get; init; } = 1.0;
    public bool IsSleeping { get; init; }
    public bool IsRestingByFire { get; init; }
}

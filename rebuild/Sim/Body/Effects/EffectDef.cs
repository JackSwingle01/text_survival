namespace Survival;

/// AirBands: the last band, with no BelowF, covers any warmer air. HeldBy: the rate times (1 − that effect's severity).
public sealed record GrowthDef(IReadOnlyList<GrowthStep> Curve, IReadOnlyList<AirBand> AirBands, EffectKind? HeldBy = null);

/// Frozen only: effects.json's comment says what each number does.
public sealed record FreezingDef(double HoursThrough, double AtKg, double AtDeltaF, double EatMinutesPerKg, double EatKcalPerKg,
    double ButcherFactor, double CookFactor, double FrozenInAt, double FreezeOnHours, double BreakFreeMinutes, double BreakFreeAtKg,
    double AtWaterPct, double FromWaterPct, double StiffFromLevel, double MeltHeatPct);

public readonly record struct GrowthStep(double FromSeverity, double PerHour);

public readonly record struct AirBand(double? BelowF, double Factor);

public sealed record EffectDef(double SeverityPerHour, double? TreatmentAboveSeverity, double CoreTempFPerHour,
    IReadOnlyList<(BodyFunction Function, double Delta)> BodyFunctions, double MetabolicHeatDelta = 0, double HealingDelta = 0,
    double? HungerFreeHours = null, NauseaDef? Nausea = null, double WaterMlPerHour = 0, double RestingFadeFactor = 1,
    IReadOnlyDictionary<EffectKind, double>? BodyFunctionsMaskLevels = null, IReadOnlyDictionary<EffectKind, double>? CoreTempMaskLevels = null,
    IReadOnlyDictionary<EffectKind, double>? FadeFactors = null, GrowthDef? Growth = null, WetDef? Wet = null, FreezingDef? Freezing = null, double ScentPerSpoiling = 0)
{
    public required IReadOnlyList<EffectHolder> Holders { get; init; }
}

/// Nauseous only: effects.json's comment says what each number does.
public sealed record NauseaDef(double FromSpoilingLevel, double ChanceAtSpoiled, double OnsetSeverity, double StomachLostLevel, double WaterLostMl,
    double RefusesEatingAbove, double StagnantChancePerLiter, Priority StagnantDrunkFrom);

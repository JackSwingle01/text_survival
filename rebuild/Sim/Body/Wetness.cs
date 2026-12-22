namespace Survival;

/// Wet on a body or a thing (item effects spec, "Wet"): what falls on it, and the one drying rule both dry by.
public static class Wetness
{
    public static readonly WetDef Def = Content.Tables.Effects[EffectKind.Wet].Wet!;

    /// Latent heat: a soak (2000 ml) takes ~1160 kcal to dry, half a day of resting metabolism; a fire supplies it in an hour.
    public const double MlPerFullSoak = 2000;
    public const double EvaporativeKcalPerMl = 0.58;
    /// The floor (winter air takes water off as vapour) at freezing, halving each FloorHalvingF colder. Starting values.
    const double FloorKcalPerHourAtFreezing = 20;
    const double FloorHalvingF = 20;

    public static double FallingPerMinute(Precipitation falling, double precipitationPct) => precipitationPct * falling switch
    {
        Precipitation.Rain => 0.01,
        Precipitation.Blizzard => 0.005,
        Precipitation.Snow => 0.003,
        _ => 0,
    };

    /// Fire heat or the air's, whichever is faster; a fire makes its own room in damp air, through the air it warms too. Wind speeds it if dry.
    public static double DryingPerHour(double fireF, double airF, double windLevel, bool falling, double airDryingFactor = 1, double fireAirF = 0)
    {
        double kcalPerHour = Math.Max(fireF > 0 ? 300 + fireF * 25 : 0, AirKcalPerHour(airF) * airDryingFactor + AirKcalPerHour(airF + fireAirF) - AirKcalPerHour(airF));
        if (!falling) kcalPerHour *= 1 + windLevel * 1.5;
        return kcalPerHour / (MlPerFullSoak * EvaporativeKcalPerMl);
    }

    static double AirKcalPerHour(double airF) => Math.Max((airF - 32) * 10, FloorKcalPerHour(airF));

    static double FloorKcalPerHour(double airF) => FloorKcalPerHourAtFreezing * Math.Pow(2, Math.Min(0, airF - 32) / FloorHalvingF);

    public static double ItemWettingPerMinute(StandingExposure e) =>
        (e.Falling == Precipitation.Rain || e.AirF > 32 ? FallingPerMinute(e.Falling, e.FallingPct) : 0) + e.SoakPerMinute;

    public static double ItemNext(double wet, StandingExposure e, int minutes, double paceFactor)
    {
        double dryingPerHour = DryingPerHour(e.FireHeatF - e.AirHeatF, e.AirF + e.SunF, e.WindLevel, e.Falling != Precipitation.None, e.AirDryingFactor, e.AirHeatF);
        return Math.Clamp(wet + (ItemWettingPerMinute(e) - dryingPerHour / 60) * paceFactor * minutes, 0, 1);
    }

    const double StickKg = 0.3;

    /// Through its thickness, as cold does: by weight to the two thirds.
    public static double PaceFactor(Resource r, double kg) =>
        Items.Resources[r].IsWood ? Math.Pow(kg / StickKg, -2.0 / 3) : 1;

    public static HeldEffect[]? Effects(double level) => level > 0 ? [new(EffectKind.Wet, level, false)] : null;

    public static double Of(Inventory inv, Resource r) => Survival.Effects.Severity(Items.MixedEffects(inv, r), EffectKind.Wet);

    public static double Of(Inventory inv, Resource r, ChosenPieces? chosen)
    {
        if (chosen == null) return Of(inv, r);
        var named = new Inventory();
        Items.Move(Items.CopyResources(inv), named, r, 0, chosen: chosen);
        return Of(named, r);
    }

    public static bool TooWetToLight(double wet) => wet >= Def.TinderLightsBelowLevel;

    public static bool TooWetToWork(double wet) => wet >= Def.WorkedBelowLevel;

    public static double HeatFactor(double wet) => 1 - Def.FuelHeatLostSoakedPct * wet;

    public static double CatchFactor(double wet) => 1 - Def.FuelCatchLostSoakedPct * wet;
}

public sealed record WetDef(double TinderLightsBelowLevel, double WorkedBelowLevel, double FuelHeatLostSoakedPct, double FuelCatchLostSoakedPct);

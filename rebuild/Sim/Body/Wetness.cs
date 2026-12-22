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

    /// What is ice gives off only vapour, as at freezing: the heat past that goes to thawing it.
    public static double ItemNext(double wet, StandingExposure e, int minutes, double paceFactor, double frozen = 0)
    {
        bool falling = e.Falling != Precipitation.None;
        double dryingPerHour = DryingPerHour(e.FireHeatF - e.AirHeatF, e.AirF + e.SunF, e.WindLevel, falling, e.AirDryingFactor, e.AirHeatF);
        if (frozen > 0) dryingPerHour += frozen * (Math.Min(dryingPerHour, DryingPerHour(0, Math.Min(Ground.FreezingPointF, e.AirF + e.SunF), e.WindLevel, falling, e.AirDryingFactor)) - dryingPerHour);
        return Math.Clamp(wet + (ItemWettingPerMinute(e) - dryingPerHour / 60) * paceFactor * minutes, 0, 1);
    }

    internal const double StickKg = 0.3;

    /// Through its thickness, as cold does: by weight to the two thirds.
    public static double PaceFactor(Resource r, double kg) =>
        Items.Resources[r].IsWood ? Math.Pow(kg / StickKg, -2.0 / 3) : 1;

    public static ItemWater ItemNext(ItemWater water, StandingExposure e, int minutes, Resource r, double kg)
    {
        double wet = ItemNext(water.WetLevel, e, minutes, PaceFactor(r, kg), water.FrozenLevel);
        double perMinute = Survival.Effects.FreezingPerMinute(ItemEffects.Freezing, e.HeatedAirF, ItemEffects.FreezingRate(kg, e.InsulationLevel) / Math.Max(water.WetLevel, ItemEffects.Freezing.FromWetLevel));
        return ItemWater.Of(wet, water.FrozenLevel + perMinute * minutes);
    }

    public static HeldEffect[]? Effects(ItemWater water) => ItemEffects.EffectsOrNull(
        new HeldEffect[] { new(EffectKind.Wet, water.WetLevel, false), new(EffectKind.Frozen, water.FrozenLevel, false) }.Where(e => e.Severity > 0));

    public static double Of(Inventory inv, Resource r) => WaterOf(inv, r).WetLevel;

    public static ItemWater WaterOf(Inventory inv, Resource r, ChosenPieces? chosen = null)
    {
        if (chosen != null)
        {
            var named = new Inventory();
            Items.Move(Items.CopyResources(inv), named, r, 0, chosen: chosen);
            return WaterOf(named, r);
        }
        var effects = Items.MixedEffects(inv, r);
        return new(Survival.Effects.Severity(effects, EffectKind.Wet), Survival.Effects.Severity(effects, EffectKind.Frozen));
    }

    public static ItemWater WaterOf(Piece p) => new(p.Severity(EffectKind.Wet), p.Severity(EffectKind.Frozen));

    public static IEnumerable<Piece> DriestFirst(IEnumerable<Piece> pieces) =>
        pieces.OrderBy(p => WaterOf(p).Stiff).ThenBy(p => WaterOf(p).WetLevel).ThenBy(p => WaterOf(p).FrozenLevel).ThenBy(p => p.Kg);

    public static bool TooWetToLight(double wet) => wet >= Def.TinderLightsBelowLevel;

    public static bool TakesASpark(ItemWater water) => !water.Stiff && !TooWetToLight(water.WetLevel);

    public static bool TooWetToWork(double wet) => wet >= Def.WorkedBelowLevel;

    /// How wet it goes on a fire, its ice counted as the more water its melting is worth.
    public static double FuelLevel(ItemWater water) => Math.Min(1, water.WetLevel * (1 + ItemEffects.Freezing.MeltHeatPct * water.FrozenLevel));

    public static double HeatFactor(double wet) => 1 - Def.FuelHeatLostSoakedPct * wet;

    public static double CatchFactor(double wet) => 1 - Def.FuelCatchLostSoakedPct * wet;
}

public sealed record WetDef(double TinderLightsBelowLevel, double WorkedBelowLevel, double FuelHeatLostSoakedPct, double FuelCatchLostSoakedPct);

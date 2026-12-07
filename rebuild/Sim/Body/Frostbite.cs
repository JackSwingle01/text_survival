namespace Survival;

/// GLOSSARY, Frostbite. The felt air (Exposure.FeltAirF) already carries the wind's chill on bare skin,
/// so a hand's boundary layer is still air's; the wind reaches it through what it wears. Skin first, then muscle, never bone.
public static partial class Body
{
    const double ExtremityBloodHeatWPerM2 = 120;
    const double StillAirM2KPerW = 1.0 / 5.0;
    const double WetSkinChillLevel = 0.5;
    public const double SkinFreezesC = -2;
    const double FrostbiteLevelPerHourPerC = 0.03;
    const double FrostbiteSkinMaxLevel = 0.75, FrostbiteMuscleMaxLevel = 0.75, FrostbiteMuscleRatePct = 0.5;

    /// The skin temperature a hand or a foot settles to, °C; slotClo is SurvivalContext.HandsClo or FeetClo.
    public static double ExtremitySkinC(BodyState body, SurvivalContext ctx, double slotClo)
    {
        double wetness = Effects.Severity(body, EffectKind.Wet);
        double resistance = WornClo(body, ctx, slotClo) * M2KPerWattPerClo + StillAirM2KPerW * (1 - WetSkinChillLevel * wetness);
        double airC = (ctx.AirTempF + FireF(body, ctx) - 32) * 5.0 / 9.0;
        return airC + ExtremityBloodHeatWPerM2 * resistance;
    }

    static double FrostbiteLevelPerHour(BodyState body, SurvivalContext ctx, double slotClo) =>
        Math.Max(0, SkinFreezesC - ExtremitySkinC(body, ctx, slotClo)) * FrostbiteLevelPerHourPerC;

    internal static void Frostbite(BodyState body, double handsLevel, double feetLevel)
    {
        foreach (var r in body.Regions)
        {
            if (r.IsArm && handsLevel > 0) Frostbite(r, InjurySite.Hand, handsLevel);
            else if (r.IsLeg && feetLevel > 0) Frostbite(r, InjurySite.Foot, feetLevel);
        }
    }

    static void Frostbite(Region region, InjurySite site, double level)
    {
        var injury = region.FrostbiteInjury ?? new Injury { Kind = InjuryKind.Frostbite, Site = site, By = TheCold };
        double skin = Deepen(region, injury, region.Skin, level, FrostbiteSkinMaxLevel);
        Deepen(region, injury, region.Muscle, (level - skin) * FrostbiteMuscleRatePct, FrostbiteMuscleMaxLevel);
    }

    static double Deepen(Region region, Injury injury, Tissue tissue, double level, double maxLevel)
    {
        double lost = Math.Min(level, Math.Min(maxLevel - injury.Damage.GetValueOrDefault(tissue.Name), tissue.Condition));
        if (lost <= 0) return 0;
        region.Record(injury, tissue, lost);
        return lost;
    }
}

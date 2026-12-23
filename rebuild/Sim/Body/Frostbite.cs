namespace Survival;

/// GLOSSARY, Numb and Frostbite: both are read from the skin of a hand or a foot, which cools and warms over minutes.
/// Skin freezes first, then muscle, never bone. Provisional: a bare one cools as in still air, the wind reaching it only through what it wears.
public static partial class Body
{
    public const double WarmSkinC = 33;
    /// Dexterity falls markedly below 15 °C at the finger (PMC12059468); where nothing is felt is a starting value.
    const double NumbFromC = 15, NumbThroughC = 5;
    public const double SkinFreezesC = -2;

    const double ExtremityBloodHeatWPerM2 = 120;
    /// Two millimetres of finger under each square metre of skin.
    const double ExtremityHeatJPerM2K = 8000;
    const double WetSkinChillLevel = 0.5;
    const double FrostbiteLevelPerHourPerC = 0.03;
    const double FrostbiteSkinMaxLevel = 0.75, FrostbiteMuscleMaxLevel = 0.75, FrostbiteMuscleRatePct = 0.5;

    static (double SkinDeltaC, double FrostbiteLevel) ProcessSkin(BodyState body, SurvivalContext ctx, double skinC, double slotClo, EffectKind numb,
        int minutes, SurvivalDelta d)
    {
        double nextC = SkinAfterC(body, ctx, skinC, slotClo, minutes);
        d.Effects.Add(EffectDrive.Level(numb, Math.Clamp((NumbFromC - nextC) / (NumbFromC - NumbThroughC), 0, 1)));
        return (nextC - skinC, Math.Max(0, SkinFreezesC - nextC) * FrostbiteLevelPerHourPerC / 60 * minutes);
    }

    /// Toward where the blood's heat balances the loss, the slower the better covered; slotClo is SurvivalContext.HandsClo or FeetClo.
    public static double SkinAfterC(BodyState body, SurvivalContext ctx, double skinC, double slotClo, int minutes)
    {
        double wetness = Effects.Severity(body, EffectKind.Wet);
        double resistance = WornClo(body, ctx, slotClo) * M2KPerWattPerClo + (1 - WetSkinChillLevel * wetness) / StillAirConvective;
        double airC = (ctx.AirTempF + FireF(body, ctx) - 32) * 5.0 / 9.0;
        double settlesC = airC + ExtremityBloodHeatWPerM2 * resistance;
        double leftPct = Math.Exp(-minutes * 60 / (ExtremityHeatJPerM2K * resistance));
        return Math.Min(WarmSkinC, settlesC + (skinC - settlesC) * leftPct);
    }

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

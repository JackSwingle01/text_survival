namespace Survival;

public sealed class SurvivalDelta
{
    public double CoreTempDeltaF, CaloriesDeltaKcal, HydrationDeltaMl, SleepDebtDeltaMinutes, ClothingHeatBufferDeltaPct;
    public double FatBurnedKg, MuscleBurnedKg, BloodHealedPct;
    public double HealDays;
    public double HandsSkinDeltaC, FeetSkinDeltaC;
    public double FrostbiteHandsLevel, FrostbiteFeetLevel;
    public List<EffectDrive> Effects { get; } = [];
    public List<DamageInfo> Damage { get; } = [];
}

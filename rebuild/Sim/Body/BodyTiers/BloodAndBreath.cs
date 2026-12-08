namespace Survival;

/// Blood and breath, and their scales (1 when whole): lost blood on consciousness and the limbs, short breath on consciousness.
internal readonly record struct BloodAndBreath(double Blood, double Breath, double LostBloodPct, double ShortBreathPct)
{
    internal const double CirculationFailsBloodPct = 0.5;
    const double BreathShortBelow = 0.3;

    /// Only real blood loss collapses circulation, not cold-slowed pumping; thirst's read scales as if it were the only loss.
    internal static BloodAndBreath Of(BodyState body, ReadOnlySpan<double> tissue, double thirstBloodReadPct)
    {
        double pumping = tissue[(int)BodyFunction.Blood], breath = tissue[(int)BodyFunction.Breath];
        return new(
            pumping * body.BloodPct * thirstBloodReadPct,
            breath,
            CirculationPct(body.BloodPct) * CirculationPct(thirstBloodReadPct),
            breath < BreathShortBelow ? breath / BreathShortBelow : 1);
    }

    internal double Conscious(double unscaledConsciousness) => unscaledConsciousness * LostBloodPct * ShortBreathPct;

    internal static double CirculationPct(double bloodPct) =>
        bloodPct < 1.0 ? Math.Max(0, (bloodPct - CirculationFailsBloodPct) / (1 - CirculationFailsBloodPct)) : 1;
}

namespace Survival.Tests;

/// The reference model for carcass rot, written down from the lazy clock #430 replaced: a carcass ages one effective
/// hour an hour at its air's factor, and its decay is this curve of those hours. A carcass's stepped Spoiling and the
/// meat cut from it are checked against it, never against the effects row they are stepped by.
static class CarcassRot
{
    public static double Factor(double airF) => airF switch
    {
        < 0 => 0.1,
        < 15 => 0.25,
        < 32 => 0.5,
        < 50 => 1.0,
        _ => 2.0,
    };

    /// 0 fresh, 1 spoiled.
    public static double Level(double effectiveHours) => effectiveHours switch
    {
        <= 4 => effectiveHours * 0.05,
        <= 12 => 0.2 + (effectiveHours - 4) * 0.0375,
        <= 24 => 0.5 + (effectiveHours - 12) * 0.025,
        _ => Math.Min(1.0, 0.8 + (effectiveHours - 24) * 0.02),
    };

    /// Test seam: a carcass as if it had rotted this many effective hours, its staging hours and its Spoiling together.
    public static Carcass Age(Carcass c, double effectiveHours)
    {
        c.EffectiveHours = effectiveHours;
        c.Effects = ItemEffects.SpoilingAt(Level(effectiveHours));
        return c;
    }

    public static double Spoiling(Carcass c) => Effects.Severity(c.Effects, EffectKind.Spoiling);
}

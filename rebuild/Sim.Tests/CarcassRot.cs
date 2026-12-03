namespace Survival.Tests;

/// The reference model for carcass rot, written down from the lazy clock #430 replaced: a carcass ages one effective
/// hour an hour at its air's factor, and its decay is this curve of those hours. A carcass's stepped Spoiling and the
/// meat cut from it are checked against it, never against the effects row they are stepped by.
static class CarcassRot
{
    public static double Factor(double airF) => airF switch
    {
        <= 0 => 0.1,
        <= 15 => 0.25,
        <= 32 => 0.5,
        <= 50 => 1.0,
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

    /// Frozen's reference (item effects spec, "Frozen"): a thing of the row's kilos freezes or thaws through in its hours
    /// at its distance from 32 F, in a straight line, faster the further the air is from 32 F, slower by the weight to the two thirds (conduction scales with
    /// size squared) and slower by the insulation it sits under. Up in cold air, down in warm.
    public static double FrozenPerHour(double airF, double kg, double insulationLevel = 0)
    {
        var f = ItemEffects.Freezing;
        return (32 - airF) / f.AtDeltaF / f.HoursThrough / Math.Pow(kg / f.AtKg, 2.0 / 3) * (1 - insulationLevel);
    }

    /// Hours rotted under steady air from fresh and unfrozen: rot stands still by how frozen it is, so in cold air it
    /// stops once frozen through, half way through the hours it took.
    public static double SteadyHours(double airF, double kg, double hours, double insulationLevel = 0)
    {
        double perHour = FrozenPerHour(airF, kg, insulationLevel);
        if (perHour <= 0) return Factor(airF) * hours;
        double through = 1 / perHour;
        return Factor(airF) * (hours >= through ? through / 2 : hours - perHour * hours * hours / 2);
    }

    /// Test seam: a carcass as if it had rotted this many effective hours, its staging hours and its Spoiling together.
    public static Carcass Age(Carcass c, double effectiveHours)
    {
        c.EffectiveHours = effectiveHours;
        c.Effects = ItemEffects.SpoilingAt(Level(effectiveHours));
        return c;
    }

    public static double Spoiling(Carcass c) => Effects.Severity(c.Effects, EffectKind.Spoiling);
}

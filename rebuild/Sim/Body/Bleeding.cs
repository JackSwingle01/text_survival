namespace Survival;

/// GLOSSARY, Bleeding: each injury bleeds and clots on its own (Injury.BleedingLevel), and the body bleeds their sum, at most a full bleed.
public static class Bleeding
{
    /// A full bleed at the reference weight: a severed limb empties a man in under two hours.
    internal const double FullBleedMlPerHour = 3000;
    const double ClotLevelPerHour = 0.1;
    public const double DressedClotFactor = 3;
    const double BloodFlowPerWeightExponent = 0.75;

    public static double Level(BodyState body) => LevelIn(body, 0);

    public static bool IsBleeding(BodyState body)
    {
        foreach (var r in body.Regions)
            foreach (var i in r.Injuries)
                if (i.BleedingLevel > 0) return true;
        return false;
    }

    public static double MlPerHour(BodyState body) => MlPerHourIn(body, 0);

    /// A forecast: the rate after the hours given of clotting, nothing else changing.
    public static double MlPerHourIn(BodyState body, double hours) => LevelIn(body, hours) is > 0 and var level
        ? level * FullBleedMlPerHour * Math.Pow(body.WeightKg / Body.BaselineWeightKg, BloodFlowPerWeightExponent) : 0;

    public static double HoursUntilStops(BodyState body)
    {
        double wetLevel = WetLevel(body), most = 0;
        foreach (var r in body.Regions)
            foreach (var i in r.Injuries)
                most = Math.Max(most, HoursUntilStops(i, Remedies.WearFactor(i.Dressed, wetLevel)));
        return most;
    }

    internal static void Clot(BodyState body, int minutes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(minutes);
        double wetLevel = WetLevel(body);
        foreach (var r in body.Regions) r.Clot(minutes, wetLevel);
    }

    /// The one clotting rule: an injury's bleeding after the hours given, faster for as long as its dressing stays on.
    internal static double LevelIn(Injury injury, double hours, double wearFactor)
    {
        double dressedHours = Math.Min(hours, Remedies.HoursLeft(injury.Dressed, wearFactor));
        return Math.Max(0, injury.BleedingLevel - ClotLevelPerHour * (hours + (DressedClotFactor - 1) * dressedHours));
    }

    static double HoursUntilStops(Injury injury, double wearFactor)
    {
        double dressedHours = Remedies.HoursLeft(injury.Dressed, wearFactor), dressedClotLevelPerHour = ClotLevelPerHour * DressedClotFactor;
        return injury.BleedingLevel <= dressedClotLevelPerHour * dressedHours
            ? injury.BleedingLevel / dressedClotLevelPerHour
            : dressedHours + (injury.BleedingLevel - dressedClotLevelPerHour * dressedHours) / ClotLevelPerHour;
    }

    /// For tests and the tuner: a bleed with no damage behind it, a new injury each call, as a blow adds one.
    internal static void Add(BodyState body, double level, Cause? by = null)
    {
        if (level <= 0) return;
        var injury = new Injury { Kind = InjuryKind.Cut, Site = InjurySite.Whole, By = by };
        injury.Bleed(level);
        body.Regions[0].Add(injury);
    }

    static double LevelIn(BodyState body, double hours)
    {
        double wetLevel = hours == 0 ? 0 : WetLevel(body), sum = 0;
        foreach (var r in body.Regions)
            foreach (var i in r.Injuries)
                sum += LevelIn(i, hours, Remedies.WearFactor(i.Dressed, wetLevel));
        return Math.Min(1, sum);
    }

    /// Read only where a dressing would wear by it: every animal on the map clots each minute, and none is dressed.
    static double WetLevel(BodyState body)
    {
        foreach (var r in body.Regions)
            foreach (var i in r.Injuries)
                if (i.Dressed != null) return Effects.Severity(body, EffectKind.Wet);
        return 0;
    }
}

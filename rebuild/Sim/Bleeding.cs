namespace Survival;

/// GLOSSARY, Bleeding: each injury bleeds and clots on its own (Injury.BleedingLevel), and the body bleeds their sum, at most a full bleed.
public static class Bleeding
{
    /// A full bleed at the reference weight: a severed limb empties a man in under two hours.
    internal const double FullBleedMlPerHour = 3000;
    const double ClotLevelPerHour = 0.1;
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
    public static double MlPerHourIn(BodyState body, double hours) =>
        LevelIn(body, hours) * FullBleedMlPerHour * Math.Pow(body.WeightKg / Body.BaselineWeightKg, BloodFlowPerWeightExponent);

    public static double HoursUntilStops(BodyState body)
    {
        double most = 0;
        foreach (var r in body.Regions)
            foreach (var i in r.Injuries)
                most = Math.Max(most, i.BleedingLevel);
        return most / ClotLevelPerHour;
    }

    internal static void Clot(BodyState body, int minutes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(minutes);
        foreach (var r in body.Regions) r.Clot(ClotLevelPerHour / 60 * minutes);
    }

    /// For tests and the tuner: a bleed with no damage behind it, a new injury each call, as a blow adds one.
    internal static void Add(BodyState body, double level)
    {
        if (level <= 0) return;
        var injury = new Injury { Kind = InjuryKind.Cut, Site = InjurySite.Whole };
        injury.Bleed(level);
        body.Regions[0].Add(injury);
    }

    static double LevelIn(BodyState body, double hours)
    {
        double sum = 0;
        foreach (var r in body.Regions)
            foreach (var i in r.Injuries)
                sum += Math.Max(0, i.BleedingLevel - ClotLevelPerHour * hours);
        return Math.Min(1, sum);
    }
}

namespace Survival;

/// GLOSSARY, Infection. People only: Body.Update steps it, the animals' TickWounds does not.
public static class Infection
{
    static InfectionRates Rates => Content.Tables.Infection;

    /// Past it an infection grows and its injury stops healing (Injury.Festers); past FeverAboveLevel a fever builds.
    public static double FesterAboveLevel => Rates.FesterAboveLevel;
    public static double FeverAboveLevel => Rates.FeverAboveLevel;

    public static double Worst(BodyState body)
    {
        double worst = 0;
        foreach (var r in body.Regions)
            foreach (var i in r.Injuries)
                worst = Math.Max(worst, i.InfectionLevel);
        return worst;
    }

    public static bool Festers(BodyState body) => Worst(body) > Rates.FesterAboveLevel;

    internal static void Step(BodyState body, int minutes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(minutes);
        if (!AnyToStep(body)) return;
        double hours = minutes / 60.0;
        double bodyFactor = 1 + Rates.DirtyBuildDelta * Effects.Severity(body, EffectKind.Dirty) + Rates.BloodyBuildDelta * Effects.Severity(body, EffectKind.Bloody);
        foreach (var r in body.Regions)
            foreach (var i in r.Injuries)
                i.InfectionLevel = LevelAfter(i, bodyFactor, hours * SlowClock.Factor);

        double worst = Worst(body);
        if (worst > Rates.FesterAboveLevel) Effects.Add(body, EffectKind.Pain, Rates.PainPerLevel * worst);
        double fever = Effects.Severity(body, EffectKind.Fever);
        if (worst > Rates.FeverAboveLevel || fever > 0)
            Effects.Set(body, EffectKind.Fever, fever + (worst > Rates.FeverAboveLevel ? 1 : -1) * Rates.FeverPerHour * hours);
    }

    static bool AnyToStep(BodyState body)
    {
        foreach (var r in body.Regions)
            foreach (var i in r.Injuries)
                if (i.IsOpen || i.InfectionLevel > 0) return true;
        return Effects.Has(body, EffectKind.Fever);
    }

    static double LevelAfter(Injury injury, double bodyFactor, double hours)
    {
        double level = injury.InfectionLevel;
        double build = injury.IsOpen ? Rates.BuildPerOpenHour * injury.Damage.GetValueOrDefault("Skin") * bodyFactor * DressedFactor(injury) : 0;
        if (level > Rates.FesterAboveLevel) return Math.Min(1, level + (Rates.FesterPerHour + build) * hours);
        bool fades = !injury.IsOpen || DressedFactor(injury) <= 0;
        return Math.Clamp(level + (build - (fades ? Rates.FadePerHour : 0)) * hours, 0, 1);
    }

    static double DressedFactor(Injury injury) => injury.Dressed is { } d ? Remedies.DressingOf(d.Remedy)!.InfectionFactor : 1;
}

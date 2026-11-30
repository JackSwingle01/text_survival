namespace Survival;

/// GLOSSARY, Infection. People only: Body.Update steps it, the animals' TickWounds does not.
public static class Infection
{
    /// Past it an infection grows and its injury stops healing (Injury.Festers); past FeverAboveLevel a fever builds.
    public const double FesterAboveLevel = 0.4, FeverAboveLevel = 0.5;

    /// Per hour, of skin wholly open on a clean body: a deep cut two or three days unwashed festers in about two days.
    const double BuildPerOpenHour = 0.01;
    const double DirtyBuildFactor = 2, BloodyBuildFactor = 2;
    /// Below the threshold a dressed or closed wound fades; past it, it festers, dressed or not.
    const double FadePerHour = 0.01, FesterPerHour = 0.01;
    const double PainPerLevel = 0.5;
    const double FeverPerHour = 0.1;

    public static double Worst(BodyState body)
    {
        double worst = 0;
        foreach (var r in body.Regions)
            foreach (var i in r.Injuries)
                worst = Math.Max(worst, i.InfectionLevel);
        return worst;
    }

    public static bool Festers(BodyState body) => Worst(body) > FesterAboveLevel;

    internal static void Step(BodyState body, int minutes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(minutes);
        if (!AnyToStep(body)) return;
        double hours = minutes / 60.0;
        double bodyFactor = 1 + DirtyBuildFactor * Effects.Severity(body, EffectKind.Dirty) + BloodyBuildFactor * Effects.Severity(body, EffectKind.Bloody);
        foreach (var r in body.Regions)
            foreach (var i in r.Injuries)
                i.InfectionLevel = LevelAfter(i, bodyFactor, hours);

        double worst = Worst(body);
        if (worst > FesterAboveLevel) Effects.Add(body, EffectKind.Pain, PainPerLevel * worst);
        double fever = Effects.Severity(body, EffectKind.Fever);
        if (worst > FeverAboveLevel || fever > 0)
            Effects.Set(body, EffectKind.Fever, fever + (worst > FeverAboveLevel ? 1 : -1) * FeverPerHour * hours);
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
        double build = injury.IsOpen ? BuildPerOpenHour * injury.Damage.GetValueOrDefault("Skin") * bodyFactor * DressedFactor(injury) : 0;
        if (level > FesterAboveLevel) return Math.Min(1, level + (FesterPerHour + build) * hours);
        bool fades = !injury.IsOpen || injury.Dressed is { } d && Remedies.DressingOf(d.Remedy)!.InfectionFactor <= 0;
        return Math.Clamp(level + (build - (fades ? FadePerHour : 0)) * hours, 0, 1);
    }

    static double DressedFactor(Injury injury) => injury.Dressed is { } d ? Remedies.DressingOf(d.Remedy)!.InfectionFactor : 1;
}

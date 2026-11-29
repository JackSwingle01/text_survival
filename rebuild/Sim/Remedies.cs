namespace Survival;

/// What one use of a remedy does to its injury, its dressed hours at the wetness now: what the use screen shows and the use applies.
public sealed record RemedyEffect(double BleedingLevelBefore, double BleedingLevelAfter, double DressedHours);

/// GLOSSARY, Remedy and Dressed: a dressing goes on one open injury that bleeds, cutting it at once and leaving it dressed.
public static class Remedies
{
    const double SoakedWearFactor = 2;

    public static DressingDef? DressingOf(Resource remedy) => Items.Resources[remedy].Dressing;

    public static double WearFactor(Dressed? dressed, double wetLevel) =>
        dressed == null || DressingOf(dressed.Remedy)!.StaysOnWhenWet ? 1 : 1 + (SoakedWearFactor - 1) * wetLevel;

    public static double HoursLeft(Dressed? dressed, double wearFactor) => dressed == null ? 0 : dressed.MinutesLeft / wearFactor / 60;

    /// At the body's wetness now: what the body screen shows.
    public static double HoursLeft(BodyState body, Injury injury) =>
        HoursLeft(injury.Dressed, WearFactor(injury.Dressed, Effects.Severity(body, EffectKind.Wet)));

    public static IEnumerable<(Region Region, int Index)> Targets(BodyState body) =>
        body.Regions.SelectMany(r => r.Injuries.Select((injury, i) => (Region: r, Index: i, Injury: injury)))
            .Where(t => Helps(t.Injury))
            .OrderByDescending(t => t.Injury.BleedingLevel)
            .Select(t => (t.Region, t.Index));

    static bool Helps(Injury injury) => injury.IsOpen && injury.BleedingLevel > 0;

    /// What one use would do to the injury now. A dressing with hours replaces the one on it; one without (amadou) leaves it on.
    public static RemedyEffect Would(BodyState body, Resource remedy, Injury injury)
    {
        var def = DressingOf(remedy) ?? throw new ArgumentException($"{remedy} is no dressing", nameof(remedy));
        var dressed = DressedBy(remedy, def, injury);
        return new(injury.BleedingLevel, injury.BleedingLevel * (1 - def.StanchLevel),
            HoursLeft(dressed, WearFactor(dressed, Effects.Severity(body, EffectKind.Wet))));
    }

    static Dressed? DressedBy(Resource remedy, DressingDef def, Injury injury) =>
        def.DressedHours > 0 ? new Dressed(remedy, def.DressedHours * 60) : injury.Dressed;

    public static RemedyEffect? Would(BodyState body, UseRemedy use) =>
        InjuryOf(body, use) is { } target ? Would(body, use.Remedy, target.Injury) : null;

    public static Refusal? Refusal(BodyState body, Inventory pack, UseRemedy use)
    {
        var def = DressingOf(use.Remedy);
        if (def == null) return new($"{Names.Cap(Names.Of(use.Remedy))} is no dressing");
        double doseKg = def.DoseKg ?? 0;
        if (Items.IsDiscrete(use.Remedy) ? Items.Count(pack, use.Remedy) == 0 : Items.Have(pack, use.Remedy) < doseKg - Items.SliverKg)
            return new($"no {Names.Of(use.Remedy)} to use", new MissingResource(use.Remedy, Items.IsDiscrete(use.Remedy) ? 0 : doseKg - Items.Have(pack, use.Remedy)));
        if (InjuryOf(body, use) is not { } target) return new("no such injury");
        if (!target.Injury.IsOpen) return new($"{Names.Wound(target.Region, target.Injury)} takes no dressing");
        return target.Injury.BleedingLevel > 0 ? null : new($"{Names.Wound(target.Region, target.Injury)} has stopped bleeding");
    }

    /// Takes one dose from the pack and puts Would's outcome on the injury. Refusal must have allowed it.
    internal static RemedyEffect Use(BodyState body, Inventory pack, UseRemedy use)
    {
        var (region, injury) = InjuryOf(body, use) ?? throw new InvalidOperationException("no such injury");
        var def = DressingOf(use.Remedy)!;
        var effect = Would(body, use.Remedy, injury);
        if (Items.IsDiscrete(use.Remedy)) Items.TakePieces(pack, use.Remedy, 1);
        else Items.Take(pack, use.Remedy, def.DoseKg!.Value);
        region.Dress(injury, effect.BleedingLevelAfter, DressedBy(use.Remedy, def, injury));
        return effect;
    }

    static (Region Region, Injury Injury)? InjuryOf(BodyState body, UseRemedy use) =>
        body.Regions.FirstOrDefault(r => r.Name == use.Region) is { } region && use.Injury >= 0 && use.Injury < region.Injuries.Count
            ? (region, region.Injuries[use.Injury])
            : null;
}

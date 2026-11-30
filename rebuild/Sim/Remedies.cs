namespace Survival;

/// What one use of a remedy does, as the use screen shows it and the use applies; an easing remedy's is Eased alone.
public sealed record RemedyEffect(double BleedingLevelBefore, double BleedingLevelAfter, double DressedHours,
    double InfectionLevelBefore = 0, double InfectionLevelAfter = 0, EasedEffect? Eased = null);

public sealed record EasedEffect(EffectKind Kind, double SeverityBefore, double SeverityAfter);

/// GLOSSARY, Remedy and Dressed: a dressing or cleanser goes on one open injury, cutting its bleeding or infection at once.
public static class Remedies
{
    const double SoakedWearFactor = 2;

    public static DressingDef? DressingOf(Resource remedy) => Items.Resources[remedy].Dressing;

    public static EasingDef? EasingOf(Resource remedy) => Items.Resources[remedy].Eases;

    public static double? DoseKg(Resource remedy) => DressingOf(remedy)?.DoseKg ?? EasingOf(remedy)?.DoseKg;

    public static bool Eases(BodyState body, Resource remedy) => EasingOf(remedy) is { } e && Effects.Has(body, e.Effect);

    public static RemedyEffect WouldEase(BodyState body, Resource remedy)
    {
        var e = EasingOf(remedy) ?? throw new ArgumentException($"{remedy} eases nothing", nameof(remedy));
        double before = Effects.Severity(body, e.Effect);
        return new(0, 0, 0, Eased: new EasedEffect(e.Effect, before, Math.Max(0, before + e.SeverityDelta)));
    }

    /// Not amadou: it stanches and leaves no dressing on.
    public static bool LeavesDressed(Resource remedy) => DressingOf(remedy) is { DressedHours: > 0 };

    public static double WearFactor(Dressed? dressed, double wetLevel) =>
        dressed == null || DressingOf(dressed.Remedy)!.StaysOnWhenWet ? 1 : 1 + (SoakedWearFactor - 1) * wetLevel;

    public static double HoursLeft(Dressed? dressed, double wearFactor) => dressed == null ? 0 : dressed.MinutesLeft / wearFactor / 60;

    /// At the body's wetness now: what the body screen shows.
    public static double HoursLeft(BodyState body, Injury injury) =>
        HoursLeft(injury.Dressed, WearFactor(injury.Dressed, Effects.Severity(body, EffectKind.Wet)));

    public static IEnumerable<(Region Region, int Index)> Targets(BodyState body, Resource remedy)
    {
        if (DressingOf(remedy) is not { } def) return [];
        return body.Regions.SelectMany(r => r.Injuries.Select((injury, i) => (Region: r, Index: i, Injury: injury)))
            .Where(t => Helps(def, t.Injury))
            .OrderByDescending(t => def.CleanseLevel > 0 ? t.Injury.InfectionLevel : 0)
            .ThenByDescending(t => t.Injury.BleedingLevel)
            .Select(t => (t.Region, t.Index));
    }

    /// An open injury that bleeds, for a stancher; that is infected, for a cleanser; that is undressed, for any remedy that leaves it dressed.
    static bool Helps(DressingDef def, Injury injury) => injury.IsOpen
        && (def.StanchLevel > 0 && injury.BleedingLevel > 0 || def.CleanseLevel > 0 && injury.InfectionLevel > 0 || def.DressedHours > 0 && injury.Dressed == null);

    /// What one use would do to the injury now. A dressing with hours replaces the one on it; one without (amadou) leaves it on.
    public static RemedyEffect Would(BodyState body, Resource remedy, Injury injury)
    {
        var def = DressingOf(remedy) ?? throw new ArgumentException($"{remedy} is no dressing", nameof(remedy));
        var dressed = DressedBy(remedy, def, injury);
        return new(injury.BleedingLevel, injury.BleedingLevel * (1 - def.StanchLevel),
            HoursLeft(dressed, WearFactor(dressed, Effects.Severity(body, EffectKind.Wet))),
            injury.InfectionLevel, Math.Max(0, injury.InfectionLevel - def.CleanseLevel));
    }

    static Dressed? DressedBy(Resource remedy, DressingDef def, Injury injury) =>
        def.DressedHours > 0 ? new Dressed(remedy, def.DressedHours * 60) : injury.Dressed;

    public static RemedyEffect? Would(BodyState body, UseRemedy use) =>
        use.Region == null ? EasingOf(use.Remedy) != null ? WouldEase(body, use.Remedy) : null
        : InjuryOf(body, use) is { } target ? Would(body, use.Remedy, target.Injury) : null;

    public static Refusal? Refusal(BodyState body, Inventory pack, UseRemedy use)
    {
        var def = DressingOf(use.Remedy);
        var ease = EasingOf(use.Remedy);
        if (def == null && ease == null) return new($"{Names.Cap(Names.Of(use.Remedy))} is no remedy");
        if (!HasADose(pack, use.Remedy))
            return new($"no {Names.Of(use.Remedy)} to use", new MissingResource(use.Remedy, Items.IsDiscrete(use.Remedy) ? 0 : DoseKg(use.Remedy)!.Value - Items.Have(pack, use.Remedy)));
        if (ease != null)
            return use.Region != null ? new($"{Names.Cap(Names.Of(use.Remedy))} goes on no wound")
                : Effects.Has(body, ease.Effect) ? null : new($"not {Names.Of(ease.Effect)}");
        if (InjuryOf(body, use) is not { } target) return new("no such injury");
        if (!target.Injury.IsOpen) return new($"{Names.Wound(target.Region, target.Injury)} takes no dressing");
        if (Helps(def!, target.Injury)) return null;
        return new($"{Names.Wound(target.Region, target.Injury)} {(def!.CleanseLevel > 0 ? "is not infected" : "has stopped bleeding")}");
    }

    public static bool HasADose(Inventory pack, Resource remedy) => (DressingOf(remedy) != null || EasingOf(remedy) != null) && (Items.IsDiscrete(remedy)
        ? Items.Count(pack, remedy) > 0
        : Items.Have(pack, remedy) >= DoseKg(remedy)!.Value - Items.SliverKg);

    /// Takes one dose from the pack and puts Would's outcome on the injury, or on the effect it eases. Refusal must have allowed it.
    internal static (RemedyEffect Effect, string? Wound) Use(BodyState body, Inventory pack, UseRemedy use)
    {
        if (EasingOf(use.Remedy) is { } ease)
        {
            var eased = WouldEase(body, use.Remedy);
            Items.Take(pack, use.Remedy, ease.DoseKg);
            Effects.Set(body, ease.Effect, eased.Eased!.SeverityAfter);
            return (eased, null);
        }
        var (region, injury) = InjuryOf(body, use) ?? throw new InvalidOperationException("no such injury");
        string wound = Names.Wound(region, injury);
        var def = DressingOf(use.Remedy)!;
        var effect = Would(body, use.Remedy, injury);
        if (Items.IsDiscrete(use.Remedy)) Items.TakePieces(pack, use.Remedy, 1);
        else Items.Take(pack, use.Remedy, def.DoseKg!.Value);
        region.Dress(injury, effect.BleedingLevelAfter, DressedBy(use.Remedy, def, injury), effect.InfectionLevelAfter);
        return (effect, wound);
    }

    static (Region Region, Injury Injury)? InjuryOf(BodyState body, UseRemedy use) =>
        use.Region != null && body.Regions.FirstOrDefault(r => r.Name == use.Region) is { } region && use.Injury >= 0 && use.Injury < region.Injuries.Count
            ? (region, region.Injuries[use.Injury])
            : null;
}

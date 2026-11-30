namespace Survival;

/// What one use of a remedy does, as the use screen shows it and the use applies; a draught's is its Changes and the water it gives.
public sealed record RemedyEffect(double BleedingLevelBefore, double BleedingLevelAfter, double DressedHours,
    double InfectionLevelBefore = 0, double InfectionLevelAfter = 0)
{
    public IReadOnlyList<EffectChange> Changes { get; init; } = [];
    public double HydrationMlBefore { get; init; }
    public double HydrationMlAfter { get; init; }

    public bool Equals(RemedyEffect? other) => other is not null && BleedingLevelBefore == other.BleedingLevelBefore
        && BleedingLevelAfter == other.BleedingLevelAfter && DressedHours == other.DressedHours && InfectionLevelBefore == other.InfectionLevelBefore
        && InfectionLevelAfter == other.InfectionLevelAfter && Changes.SequenceEqual(other.Changes)
        && HydrationMlBefore == other.HydrationMlBefore && HydrationMlAfter == other.HydrationMlAfter;

    public override int GetHashCode() => HashCode.Combine(BleedingLevelBefore, BleedingLevelAfter, DressedHours, InfectionLevelBefore, InfectionLevelAfter,
        Changes.Count, HydrationMlBefore, HydrationMlAfter);
}

/// HoursAfter: how long a given effect then lasts; 0 for one lowered.
public sealed record EffectChange(EffectKind Kind, double SeverityBefore, double SeverityAfter, double HoursAfter = 0);

/// GLOSSARY, Remedy and Dressed: a dressing or cleanser goes on one open injury, cutting its bleeding or infection at once;
/// a draught acts on the whole body.
public static class Remedies
{
    /// What it does for a wound or a body: stops bleeding, cleans, stays on; what a draught eases.
    public static IEnumerable<Fact> Facts(Resource r)
    {
        if (DressingOf(r) is { } d)
        {
            if (d.StanchLevel > 0) yield return new("Stops bleeding", Names.Pct(d.StanchLevel));
            if (d.CleanseLevel > 0) yield return new("Cleans a wound", Names.Pct(d.CleanseLevel));
            if (d.DressedHours > 0) yield return new("Stays on", Names.Hours(d.DressedHours));
        }
        if (DraughtOf(r) is { } draught)
            foreach (var (effect, delta) in draught.SeverityDeltas ?? new Dictionary<EffectKind, double>())
                yield return new("Eases", $"{Names.Of(effect)} by {Names.Pct(-delta)}");
    }

    const double SoakedWearFactor = 2;

    public static DressingDef? DressingOf(Resource remedy) => Items.Resources[remedy].Dressing;

    public static DraughtDef? DraughtOf(Resource remedy) => Items.Resources[remedy].Draught;

    public static double? DoseKg(Resource remedy) => DressingOf(remedy)?.DoseKg ?? DraughtOf(remedy)?.DoseKg;

    /// A draught helps while an effect it lowers is on the body, or an effect it gives acts on something here and is weaker,
    /// or has less than half its hours left.
    public static bool Helps(BodyState body, Resource remedy) => DraughtOf(remedy) is { } d
        && (d.SeverityDeltas?.Keys.Any(k => Effects.Has(body, k)) == true
            || d.Gives?.Any(g => Effects.ActsOn(body, g.Key)
                && (Effects.Severity(body, g.Key) < g.Value.Severity || Effects.HoursLeft(body, g.Key) < g.Value.Hours / 2)) == true);

    public static RemedyEffect WouldDrink(BodyState body, Resource remedy)
    {
        var d = DraughtOf(remedy) ?? throw new ArgumentException($"{remedy} is no draught", nameof(remedy));
        var changes = new List<EffectChange>();
        foreach (var (kind, delta) in d.SeverityDeltas ?? new Dictionary<EffectKind, double>())
            if (Effects.Severity(body, kind) is var before and > 0) changes.Add(new(kind, before, Math.Max(0, before + delta)));
        foreach (var (kind, given) in d.Gives ?? new Dictionary<EffectKind, GivenEffect>())
            changes.Add(new(kind, Effects.Severity(body, kind), Math.Max(Effects.Severity(body, kind), given.Severity),
                Math.Max(Effects.HoursLeft(body, kind), given.Hours)));
        return new(0, 0, 0) { Changes = changes, HydrationMlBefore = body.HydrationMl, HydrationMlAfter = Body.HydrationAfter(body, d.DrinkMl) };
    }

    /// Drunk rather than chewed: it counts as water.
    public static bool IsDrunk(Resource remedy) => DraughtOf(remedy) is { DrinkMl: > 0 };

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
        use.Region == null ? DraughtOf(use.Remedy) != null ? WouldDrink(body, use.Remedy) : null
        : InjuryOf(body, use) is { } target ? Would(body, use.Remedy, target.Injury) : null;

    public static Refusal? Refusal(BodyState body, Inventory pack, UseRemedy use)
    {
        var def = DressingOf(use.Remedy);
        var draught = DraughtOf(use.Remedy);
        if (def == null && draught == null) return new($"{Names.Cap(Names.Of(use.Remedy))} is no remedy");
        if (!HasADose(pack, use.Remedy))
            return new($"no {Names.Of(use.Remedy)} to use", new MissingResource(use.Remedy, Items.IsDiscrete(use.Remedy) ? 0 : DoseKg(use.Remedy)!.Value - Items.Have(pack, use.Remedy)));
        if (draught != null)
            return use.Region != null ? new($"{Names.Cap(Names.Of(use.Remedy))} goes on no wound")
                : Helps(body, use.Remedy) ? null : new($"nothing for {Names.Of(use.Remedy)} to help");
        if (InjuryOf(body, use) is not { } target) return new("no such injury");
        if (!target.Injury.IsOpen) return new($"{Names.Wound(target.Region, target.Injury)} takes no dressing");
        if (Helps(def!, target.Injury)) return null;
        return new($"{Names.Wound(target.Region, target.Injury)} {(def!.CleanseLevel > 0 ? "is not infected" : "has stopped bleeding")}");
    }

    public static bool HasADose(Inventory pack, Resource remedy) => (DressingOf(remedy) != null || DraughtOf(remedy) != null) && (Items.IsDiscrete(remedy)
        ? Items.Count(pack, remedy) > 0
        : Items.Have(pack, remedy) >= DoseKg(remedy)!.Value - Items.SliverKg);

    /// Takes one dose from the pack and puts Would's outcome on the injury, or on the body for a draught. Refusal must have allowed it.
    internal static (RemedyEffect Effect, string? Wound) Use(BodyState body, Inventory pack, UseRemedy use)
    {
        if (DraughtOf(use.Remedy) is { } draught)
        {
            var drunk = WouldDrink(body, use.Remedy);
            TakeADose(pack, use.Remedy);
            foreach (var c in drunk.Changes)
                if (c.HoursAfter > 0) Effects.Give(body, c.Kind, c.SeverityAfter, c.HoursAfter * 60);
                else Effects.Set(body, c.Kind, c.SeverityAfter);
            Body.Drink(body, draught.DrinkMl);
            return (drunk, null);
        }
        var (region, injury) = InjuryOf(body, use) ?? throw new InvalidOperationException("no such injury");
        string wound = Names.Wound(region, injury);
        var def = DressingOf(use.Remedy)!;
        var effect = Would(body, use.Remedy, injury);
        TakeADose(pack, use.Remedy);
        region.Dress(injury, effect.BleedingLevelAfter, DressedBy(use.Remedy, def, injury), effect.InfectionLevelAfter);
        return (effect, wound);
    }

    static void TakeADose(Inventory pack, Resource remedy)
    {
        if (Items.IsDiscrete(remedy)) Items.TakePieces(pack, remedy, 1);
        else Items.Take(pack, remedy, DoseKg(remedy)!.Value);
    }

    static (Region Region, Injury Injury)? InjuryOf(BodyState body, UseRemedy use) =>
        use.Region != null && body.Regions.FirstOrDefault(r => r.Name == use.Region) is { } region && use.Injury >= 0 && use.Injury < region.Injuries.Count
            ? (region, region.Injuries[use.Injury])
            : null;
}

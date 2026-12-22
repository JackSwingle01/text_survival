using System.Globalization;

namespace Survival;

/// The one owner of the words the player reads for the game's names (Content/names.json): "BirchBark"
/// is "birch bark", ToolType.HandDrill "hand drill". Odds factors, outcomes, verbs and event lines
/// (Narration) name things through here; the CLI and the web host read the same words.
public static class Names
{
    /// Every enum the player reads a value of, each with a complete table in names.json (Content checks).
    internal static readonly Type[] Tables =
    [
        typeof(Resource), typeof(ToolType), typeof(Capability), typeof(WeatherCondition), typeof(Precipitation), typeof(BodyTarget),
        typeof(EffectKind), typeof(Deprivation), typeof(BodyFunction), typeof(Species), typeof(ButcherMode), typeof(FirePhase),
        typeof(PitType), typeof(ShelterStat), typeof(Terrain), typeof(Skill),
        typeof(MakeCategory), typeof(Requirement), typeof(TrailTier), typeof(Season), typeof(WindDirection), typeof(FrontType),
        typeof(Direction), typeof(EquipSlot), typeof(ForageFocus), typeof(CacheKind), typeof(SignKind), typeof(InjuryKind), typeof(InjurySite), typeof(DeathLook),
        typeof(ResourceCategory), typeof(GearCategory), typeof(CombatAction),
        typeof(Landform), typeof(FootingGrade), typeof(SurfaceKind), typeof(Impairment), typeof(GoalKind), typeof(StepVerb),
        typeof(StationStage),
    ];

    /// Lower case: "birch bark".
    public static string Of(Enum value) =>
        Content.Tables.Names.TryGetValue(value, out var words) ? words
        : throw new KeyNotFoundException($"No words for {value.GetType().Name}.{value}: add its table to Names.Tables and names.json");

    public static string Title(Enum value) => Cap(Of(value));

    public static string TerrainOf(GeneratedMap m, TileId t, long minute) =>
        m.TerrainAt(t) == Terrain.Water ? Of(Map.LandformOf(m, t, minute)) : Of(m.TerrainAt(t));

    public static string Activity(string save) =>
        Content.Tables.ActivityNames.TryGetValue(save, out var words) ? words : throw new KeyNotFoundException($"No words for activity '{save}' in names.json Activity");

    /// As Memories.DoingOf read it: "Waiting for food", "Walking east for warmth", "Resting". Which way a walk heads, never where to.
    public static string? Doing(Sighting s)
    {
        string? what = s.Step is { } step ? Title(step) : s.Activity is { } save ? Cap(Activity(save)) : null;
        if (what == null) return null;
        if (s.Toward is { } to && to != s.Tile) what += " " + Of(Map.HeadingTo(s.Tile, to));
        return s.Goal is { } goal && !Says(s.Step, goal) ? $"{what} for {Of(goal)}" : what;
    }

    /// A stanch is for its wound, whatever plan it waits on.
    static bool Says(StepVerb? step, GoalKind goal) =>
        (step, goal) is (StepVerb.Eat, GoalKind.Food) or (StepVerb.Drink, GoalKind.Water) or (StepVerb.Rest, GoalKind.Rest) or (StepVerb.Stanch, _);

    /// As the body screen lists it (Wound, without the bleeding): "a deep cut on the left forearm, bleeding", "a fracture of the right shin, bleeding inside", "harm to the liver".
    public static string Injury(Region region, Injury injury) =>
        Wound(region, injury) + (injury.BleedingLevel <= 0 ? "" : injury.Kind is InjuryKind.Cut or InjuryKind.Puncture or InjuryKind.Burn ? ", bleeding" : ", bleeding inside");

    public static string Wound(Region region, Injury injury)
    {
        string where = Where(region.Name, injury.Site);
        bool deep = injury.Damage.Keys.Any(t => t != region.Skin.Name);
        string kind = Of(injury.Kind);
        return injury.Kind switch
        {
            InjuryKind.Cut or InjuryKind.Puncture or InjuryKind.Burn => $"a {(deep ? "deep" : "shallow")} {kind} on the {where}",
            InjuryKind.Bruise => $"a {(deep ? "deep " : "")}{kind} on the {where}",
            InjuryKind.Fracture => $"a {kind} of the {where}",
            InjuryKind.Frostbite => $"{(deep ? "deeply " : "")}frostbitten {Digits(injury.Site)} on the {where}",
            InjuryKind.Internal => $"{kind} to the {string.Join(" and ", injury.Damage.Keys).ToLowerInvariant()}",
        };
    }

    /// What a wound on found remains shows of its maker, as a label and a value: an animal's marks by how it attacks ("Tooth
    /// marks", "Wolf"), a person's by their weapon's kind ("Spear wound"), never who they were.
    public static (string Label, string? Value) Wound(WoundMaker maker)
    {
        if (maker.Species == Species.Human)
            return (maker.Weapon is ToolType.Spear or ToolType.Knife or ToolType.Axe or ToolType.Club ? $"{Title(maker.Weapon.Value)} wound" : "Blows", null);
        var animal = SpeciesTable.Of(maker.Species);
        string marks = animal.AttackType == DamageType.Sharp ? "Claw marks"
            : animal.Diet != Diet.Herbivore ? "Tooth marks"
            : animal.AttackType == DamageType.Pierce ? "Gore wounds" : "Hoof marks";
        return (marks, Title(maker.Species));
    }

    public static string Where(string region, InjurySite? site) => (site is InjurySite s and not InjurySite.Whole
        ? region.Replace(region.Contains("Arm") ? "Arm" : "Leg", Of(s))
        : region).ToLowerInvariant();

    public static string Digits(InjurySite? site) => site == InjurySite.Foot ? "toes" : "fingers";

    /// Every injury on the body, as the body screen lists them, each dressed one with the hours its dressing has left if asked.
    public static IEnumerable<string> Injuries(BodyState body, bool dressingHours = true) =>
        body.Regions.SelectMany(r => r.Injuries.Select(i => Injury(body, r, i, dressingHours)));

    public static string Injury(BodyState body, Region region, Injury i, bool dressingHours = true) => Injury(region, i)
        + (i.InfectionLevel >= 0.005 ? $", {(i.Festers ? "festering" : "infected")} {Pct(i.InfectionLevel)}" : "")
        + (i.Dressed is { } d ? $", dressed with {(Items.IsDiscrete(d.Remedy) ? A(PieceWord(d.Remedy)) : Of(d.Remedy))}"
            + (dressingHours ? $", {Hours(Remedies.HoursLeft(body, i))} left" : "") : "");

    public static string Dose(Resource remedy) =>
        Items.IsDiscrete(remedy) ? A(PieceWord(remedy)) : Amount(remedy, Remedies.DoseKg(remedy)!.Value, 0);

    /// What a remedy would do, as the use screen shows it: "bleeding 40% to 16%, dressed for 24 h", "infection 55% to 15%, dressed for 12 h",
    /// "feverish 70% to 40%, nourished for 6 h, 0.3 L of water".
    public static string Remedy(RemedyEffect e) => string.Join(", ", e.Changes.Select(c => c.SeverityAfter < c.SeverityBefore
            ? $"{Of(c.Kind)} {Pct(c.SeverityBefore)} to {Pct(c.SeverityAfter)}"
            : $"{Of(c.Kind)} for {Hours(c.HoursAfter)}{(c.SeverityAfter < 1 ? $" at {Pct(c.SeverityAfter)}" : "")}")
        .Concat(new[]
        {
            e.HydrationMlAfter > e.HydrationMlBefore ? $"{Liters((e.HydrationMlAfter - e.HydrationMlBefore) / 1000)} of water" : null,
            e.BleedingLevelAfter != e.BleedingLevelBefore ? $"bleeding {Pct(e.BleedingLevelBefore)} to {Pct(e.BleedingLevelAfter)}" : null,
            e.InfectionLevelAfter != e.InfectionLevelBefore ? $"infection {Pct(e.InfectionLevelBefore)} to {Pct(e.InfectionLevelAfter)}" : null,
            e.DressedHours > 0 ? $"dressed for {Hours(e.DressedHours)}" : null,
        }.OfType<string>()));

    public static string Hours(double hours) => hours >= 1
        ? hours.ToString("0", CultureInfo.InvariantCulture) + " h"
        : Math.Ceiling(hours * 60).ToString("0", CultureInfo.InvariantCulture) + " min";

    public static string Gear(string kind) =>
        Items.GearKinds.TryGetValue(kind, out var g) ? g.Name : throw new KeyNotFoundException($"No gear kind '{kind}'");

    public static string GearWords(string kind) => Gear(kind).ToLowerInvariant();

    public static GroupWords Group(Species s) =>
        Content.Tables.GroupWords.TryGetValue(s, out var g) ? g : throw new KeyNotFoundException($"No group words for {s} in names.json Groups");

    public static string A(string words) => ("aeiou".Contains(char.ToLowerInvariant(words[0])) ? "an " : "a ") + words;

    public static string Person(World world, AgentId who) =>
        Content.Tables.PersonNames[world.Birth("name", who).NextInt(Content.Tables.PersonNames.Count)];

    public static string And(IEnumerable<string> words)
    {
        var list = words.ToList();
        return list.Count < 2 ? string.Concat(list) : $"{string.Join(", ", list.SkipLast(1))} and {list[^1]}";
    }

    public static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    public static string Lower(string s) => s.ToLowerInvariant();

    public static string Kg(double kg) =>
        kg > 0 && kg < 0.005 ? "<0.01 kg" : kg.ToString(kg < 1 ? "0.##" : "0.#", CultureInfo.InvariantCulture) + " kg";

    public static string Kg(double kg, Resource r) => $"{Weighed(r, kg)} {Of(r)}";

    public static string Weighed(Resource r, double kg) => InLiters(r) ? Liters(kg) : Kg(kg);

    /// "3 stones"; "120 g plant fibre", "1.2 kg plant fibre".
    public static string Amount(Resource r, double kg, int pieces) =>
        Items.IsDiscrete(r) ? Pieces(r, pieces) : $"{Measure(r, kg)} {Of(r)}";

    /// "3 cuts of raw meat, 5–60% spoiled": each item effect as a percent, or its pieces' range; nothing all at 0. Pieces in
    /// different states are told apart: "10 handfuls of tinder: 4 dry; 6 at 40–60% wet".
    public static string Held(Inventory inv, Resource r)
    {
        string amount = Amount(r, Items.Have(inv, r), Items.Count(inv, r));
        var states = Items.PiecesOf(inv, r).GroupBy(p => string.Join(',', KindsOn(p))).OrderBy(g => KindsOn(g.First()).Count()).ThenBy(g => g.Key, StringComparer.Ordinal).ToList();
        if (states.Count < 2) return amount + EffectsWords(kind => Items.SeveritiesOf(inv, r, kind));
        var kinds = states.SelectMany(g => KindsOn(g.First())).ToHashSet();
        string clean = kinds.Contains(EffectKind.Wet) ? "dry" : kinds.Contains(EffectKind.Frozen) ? "not frozen" : "fresh";
        return $"{amount}: {string.Join("; ", states.Select(g => $"{g.Count()} {(g.Key == "" ? clean : "at " + EffectsWords(kind => g.Select(p => p.Severity(kind)))[2..])}"))}";
    }

    static IEnumerable<EffectKind> KindsOn(Piece p) => ItemEffectKinds.Where(kind => (int)Math.Round(p.Severity(kind) * 100) > 0);

    public static string OnePiece(Resource r, Piece p) => $"the {Kg(p.Kg)} {PieceWord(r)}" + EffectsWords(kind => [p.Severity(kind)]);

    static string EffectsWords(Func<EffectKind, IEnumerable<double>> severities)
    {
        string words = "";
        foreach (var kind in ItemEffectKinds)
        {
            var percents = severities(kind).Select(s => (int)Math.Round(s * 100)).ToList();
            if (percents.Count == 0 || percents.Max() == 0) continue;
            int low = percents.Min(), high = percents.Max();
            words += low == high ? $", {high}% {Of(kind)}" : $", {low}–{high}% {Of(kind)}";
        }
        return words;
    }

    /// "40% spoiled" for each item effect a single thing holds, in kind order; nothing at 0.
    public static IEnumerable<string> EffectsOf(IReadOnlyList<HeldEffect> effects)
    {
        foreach (var kind in ItemEffectKinds)
            if ((int)Math.Round(Effects.Severity(effects, kind) * 100) is var p and > 0) yield return $"{p}% {Of(kind)}";
    }

    // Lazy: Content loads its tables through Names, so Names cannot read them as it starts.
    static EffectKind[] ItemEffectKinds => itemEffectKinds ??= [.. Content.Tables.Effects.Where(e => e.Value.Holders.Contains(EffectHolder.Item)).Select(e => e.Key).Order()];
    static EffectKind[]? itemEffectKinds;

    public static string Measure(Resource r, double kg) => InLiters(r) ? Liters(kg) : Grams(kg);

    public static bool InLiters(Resource r) => r == Resource.Water;

    public static string YourWaterContainers(IReadOnlyList<Gear> containers) =>
        containers.Count == 1 ? $"your {GearWords(containers[0].Kind)}" : "your water containers";

    public static string WaterFull(IReadOnlyList<Gear> containers) => containers.Count switch
    {
        0 => "you need a water container",
        1 => $"{YourWaterContainers(containers)} is full",
        _ => $"{YourWaterContainers(containers)} are full",
    };

    public static string WaterHeld(double liters, double capacityL) => liters < 0.005
        ? $"empty, holds {Liters(capacityL)}"
        : $"{liters.ToString("0.##", CultureInfo.InvariantCulture)} of {Liters(capacityL)} water";

    public static string Liters(double kg) =>
        kg > 0 && kg < 0.01 ? "<0.01 L" : kg.ToString("0.##", CultureInfo.InvariantCulture) + " L";

    public static string PieceWord(Resource r) => Pieces(r, 1)[2..];

    public static string Pieces(Resource r, int count) =>
        $"{count} {(Content.Tables.PieceWords.TryGetValue(r, out var w) ? w[count == 1 ? 0 : 1] : throw new KeyNotFoundException($"No piece words for {r} in names.json Pieces"))}";

    public static string Grams(double kg) =>
        kg > 0 && kg < 0.0005 ? "<1 g"
        : kg < 0.4995 ? (kg * 1000).ToString("0", CultureInfo.InvariantCulture) + " g"
        : kg.ToString("0.0", CultureInfo.InvariantCulture) + " kg";

    public static string Outcome(Outcome o)
    {
        var parts = o.Effects.Select(e => e switch
        {
            WasteMaterial w => InputIs(w.Input, w.Amount, "wasted"),
            SaveMaterial s => InputIs(s.Input, s.Amount, "left over"),
            ExtraProduct x => Items.GearKinds.TryGetValue(x.What, out var g) ? $"an extra {Lower(g.Name)}" : Extra(Enum.Parse<Resource>(x.What), x.Amount),
            SelfInjury j => $"you cut your {Of(j.Target)}",
            BreakTool b => b.Uses is int n ? $"the {Of(b.Capability)} tool loses {n} {(n == 1 ? "use" : "uses")}" : $"the {Of(b.Capability)} tool breaks",
            _ => throw new NotSupportedException(e.GetType().Name),
        }).ToList();
        string head = o.Kind == OutcomeKind.Fail ? "Fails" : "Done";
        return parts.Count == 0 ? head : o.Kind == OutcomeKind.Fail ? $"{head}: {string.Join(", ", parts)}" : $"{head}, but {string.Join(", ", parts)}";
    }

    static string InputIs(Resource r, double amount, string what) =>
        !Items.IsDiscrete(r) ? $"{(amount >= 1 ? "the" : Pct(amount) + " of the")} {Of(r)} is {what}"
        : amount == 1 ? $"one {PieceWord(r)} is {what}" : $"{Pieces(r, (int)amount)} are {what}";

    static string Extra(Resource r, double amount) =>
        !Items.IsDiscrete(r) ? $"{Weighed(r, amount)} more {Of(r)}" : amount == 1 ? $"an extra {PieceWord(r)}" : $"{Pieces(r, (int)amount)} more";

    public static string Pct(double share) => (share * 100).ToString("0", CultureInfo.InvariantCulture) + "%";
}

/// Noun: what a group of its kind is called, "flock"; null where its kind has none. Plural: "ravens".
public sealed record GroupWords(string? Noun, string Plural);

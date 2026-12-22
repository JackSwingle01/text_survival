using System.Globalization;

namespace Survival;

public enum OutcomeKind { Succeed, Fail }

/// One effect an outcome has. A closed list: a new kind is a code and loader change. An Amount of an input is whole
/// pieces of a discrete one, or a share of a continuous one's kilos, above 0 and at most 1.
public abstract record Effect;
public sealed record WasteMaterial(Resource Input, double Amount) : Effect;
/// That much of the input named comes back to the pack instead of going into the result.
public sealed record SaveMaterial(Resource Input, double Amount) : Effect;
public sealed record ExtraProduct(string What, double Amount) : Effect;
/// A cut, through Body.Damage: Amount in DamageInfo's units of tissue condition.
public sealed record SelfInjury(BodyTarget Target, double Amount) : Effect;
/// The tool giving this capability loses whole uses of durability; no amount breaks it outright.
public sealed record BreakTool(Capability Capability, int? Uses) : Effect;

/// BasePct is before skill and hands. Text is the outcome as written, alternatives resolved.
public sealed record Outcome(OutcomeKind Kind, IReadOnlyList<Effect> Effects, double BasePct, string Text)
{
    /// Skill makes these rarer and clumsy hands likelier; the rest are success bonuses.
    public bool FailureLike => Kind == OutcomeKind.Fail || Effects.Any(e => e is SelfInjury or BreakTool);

    public string Words => Names.Outcome(this);
}

/// The outcome syntax: `succeed|fail[:effect:params...]=<base odds>`. Effects stack; `|` in any
/// parameter lists alternatives, with the odds split evenly between every pairing of them.
public static class Outcomes
{
    /// Throws FormatException naming what is wrong.
    public static IReadOnlyList<Outcome> Parse(string line)
    {
        int eq = line.LastIndexOf('=');
        if (eq < 0) throw Bad(line, "no '=<odds>'");
        double odds = Number(line, line[(eq + 1)..]);
        if (odds is <= 0 or > 1) throw Bad(line, $"odds {odds} are not in (0, 1]");
        var tokens = line[..eq].Split(':');
        var kind = tokens[0] switch
        {
            "succeed" => OutcomeKind.Succeed,
            "fail" => OutcomeKind.Fail,
            _ => throw Bad(line, $"'{tokens[0]}' is not succeed or fail"),
        };

        var effects = new List<List<Effect>>();
        for (int i = 1; i < tokens.Length;)
        {
            string name = tokens[i++];
            string Param(string what) => i < tokens.Length ? tokens[i++] : throw Bad(line, $"{name} needs its {what}");
            List<string> Alternatives(string what) => [.. Param(what).Split('|')];
            switch (name)
            {
                case "waste_material":
                case "save_material":
                    {
                        var inputs = Alternatives("resource").Select(r => Named<Resource>(line, r)).ToList();
                        double amount = Number(line, Param("amount"));
                        if (amount <= 0) throw Bad(line, $"{name} amount {amount}");
                        effects.Add([.. inputs.Select(r => name == "waste_material" ? (Effect)new WasteMaterial(r, amount) : new SaveMaterial(r, amount))]);
                        break;
                    }
                case "extra_product":
                    {
                        var what = Alternatives("item or resource");
                        double n = Number(line, Param("amount"));
                        if (n <= 0) throw Bad(line, $"extra_product amount {n}");
                        effects.Add([.. what.Select(w => (Effect)new ExtraProduct(w, n))]);
                        break;
                    }
                case "injury":
                    {
                        var parts = Alternatives("body part").Select(p => Named<BodyTarget>(line, p)).ToList();
                        double damage = Share(line, Param("damage"));
                        effects.Add([.. parts.Select(p => (Effect)new SelfInjury(p, damage))]);
                        break;
                    }
                case "break_tool":
                    {
                        var caps = Alternatives("capability").Select(c => Named<Capability>(line, c)).ToList();
                        if (caps.Contains(Capability.None)) throw Bad(line, "break_tool names no capability");
                        int? uses = null;
                        if (i < tokens.Length && int.TryParse(tokens[i], NumberStyles.None, CultureInfo.InvariantCulture, out int n))
                        {
                            if (n <= 0) throw Bad(line, $"break_tool loses {n} uses");
                            uses = n;
                            i++;
                        }
                        else if (i < tokens.Length && double.TryParse(tokens[i], NumberStyles.Float, CultureInfo.InvariantCulture, out _))
                            throw Bad(line, $"break_tool loses whole uses, not {tokens[i]}");
                        effects.Add([.. caps.Select(c => (Effect)new BreakTool(c, uses))]);
                        break;
                    }
                default: throw Bad(line, $"no effect '{name}'");
            }
        }

        IEnumerable<List<Effect>> pairings = [[]];
        foreach (var alternatives in effects)
            pairings = pairings.SelectMany(p => alternatives.Select(e => (List<Effect>)[.. p, e])).ToList();
        var all = pairings.ToList();
        return [.. all.Select(p => new Outcome(kind, p.AsReadOnly(), odds / all.Count, Text(kind, p, odds / all.Count)))];
    }

    static string Text(OutcomeKind kind, List<Effect> effects, double odds) =>
        string.Concat(kind == OutcomeKind.Succeed ? "succeed" : "fail", string.Concat(effects.Select(e => ":" + Spelling(e))),
            "=", odds.ToString("0.####", CultureInfo.InvariantCulture));

    static string Spelling(Effect e) => e switch
    {
        WasteMaterial w => $"waste_material:{w.Input}:{w.Amount.ToString(CultureInfo.InvariantCulture)}",
        SaveMaterial s => $"save_material:{s.Input}:{s.Amount.ToString(CultureInfo.InvariantCulture)}",
        ExtraProduct x => $"extra_product:{x.What}:{x.Amount.ToString(CultureInfo.InvariantCulture)}",
        SelfInjury j => $"injury:{j.Target}:{j.Amount.ToString(CultureInfo.InvariantCulture)}",
        BreakTool b => b.Uses is int n ? $"break_tool:{b.Capability}:{n}" : $"break_tool:{b.Capability}",
        _ => throw new NotSupportedException(e.GetType().Name),
    };

    static double Share(string line, string text)
    {
        double v = Number(line, text);
        return v is > 0 and <= 1 ? v : throw Bad(line, $"{text} is not in (0, 1]");
    }

    static double Number(string line, string text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && double.IsFinite(v) ? v
        : throw Bad(line, $"'{text}' is not a number");

    static T Named<T>(string line, string name) where T : struct, Enum =>
        Enum.GetNames<T>().Contains(name, StringComparer.Ordinal) ? Enum.Parse<T>(name) : throw Bad(line, $"no {typeof(T).Name} '{name}'");

    static FormatException Bad(string line, string why) => new($"outcome '{line}': {why}");
}

public enum MakeCategory { FireStarting, CuttingTool, HuntingWeapon, Lighting, Processing, Clothing, Camp, Carrying, Medicine }

/// What the place must have for the work to start, and to go on: a closed list. Wet or cold hands
/// and impairment never block; they slow the work and worsen the odds. Tent: one carried, to start. MoundPit: a
/// mound fire pit here, its fire out. Trees: a standing tree on the tile.
/// DryMaterials: what it takes is dry enough to work, checked before it is taken. DryHeart: it is not wet to its heart, frozen or not.
public enum Requirement { Light, Fire, Frost, Shelter, Dry, NoShelter, Tent, MoundPit, Trees, DryMaterials, DryHeart }

/// Count pieces of the discrete alternatives or Kg of the continuous ones, the first listed tried first.
public sealed record MaterialInput(IReadOnlyList<Resource> AnyOf, double Kg, int Count = 0)
{
    public IEnumerable<Resource> Discrete() => AnyOf.Where(Items.IsDiscrete);
    public IEnumerable<Resource> Continuous() => AnyOf.Where(r => !Items.IsDiscrete(r));
}

/// A gear kind; Kg of a continuous resource, or SharePct of the inputs' actual weight; Count pieces of a discrete one,
/// together SharePct of that weight; something placed on the tile; or a repair of one held piece. A placed shelter is the
/// one ShelterName names, else the tent, and takes down a built one of the Replaces kind. Camp makes the tile the maker's camp.
public sealed record RecipeResult(string? Gear, Resource? Resource, double Kg, ShelterKind? Shelter = null, string? ShelterName = null, BeddingKind? Bedding = null,
    int Count = 0, double SharePct = 0, double CapKg = 0, RepairResult? Repair = null, StationKind? Station = null, ShelterKind? Replaces = null, PitType? Pit = null, CacheKind? Cache = null, bool Camp = false)
{
    public bool Placed => Shelter != null || Bedding != null || Station != null || Pit != null || Cache != null;
}

/// Works on one held piece of any of Kinds, restoring RestoresPct of its missing condition.
public sealed record RepairResult(IReadOnlyList<string> Kinds, double RestoresPct);

/// GLOSSARY: Recipe. Items are gear kinds consumed into the result. Tools are capabilities: a
/// required one gates the recipe and wears once per piece; a faster one only speeds it, by FasterFactor. Placed work in
/// frozen ground goes FrozenGroundFactor times slower, in proportion to how frozen it is.
public sealed record Recipe(
    string Id, string Name, MakeCategory Category, IReadOnlyList<MaterialInput> Materials, IReadOnlyList<string> Items,
    IReadOnlyList<Capability> Tools, IReadOnlyList<Capability> Faster, IReadOnlyList<Requirement> Requires, int Minutes,
    RecipeResult Result, IReadOnlyList<Outcome> Outcomes, double FasterFactor = Making.FasterToolFactor,
    StationKind? Station = null, StationDriver? Driver = null, double FrozenGroundFactor = 1)
{
    /// Worked by a person through Make, not by a station.
    public bool ByHand => Station == null;
}

/// GLOSSARY: Project. A placed recipe's unfinished work, on its tile for anyone there to go on with.
public sealed class TileProject
{
    public required string Recipe { get; init; }
    public double MinutesDone { get; set; }
    public Inventory Materials { get; init; } = new();
}

/// In Content/recipes.json file order, which is the menu order.
public static class Recipes
{
    public static readonly IReadOnlyList<Recipe> All = Content.Tables.MakeRecipes;
    static readonly IReadOnlyDictionary<string, Recipe> ById = All.ToDictionary(r => r.Id);

    /// The recipes a person works through Make, in menu order.
    public static readonly IReadOnlyList<Recipe> ByHand = [.. All.Where(r => r.ByHand)];

    /// The one recipe that makes camp.
    public static readonly Recipe MakeCamp = All.Single(r => r.Result.Camp);

    public static Recipe Get(string id) => ById.TryGetValue(id, out var r) ? r : throw new KeyNotFoundException($"No recipe '{id}'");
    public static bool Exists(string id) => ById.ContainsKey(id);
}

public sealed record OutcomeOdds(Outcome Outcome, Odds Odds);

/// Shown before the work is committed to; whatever is left is the plain result.
public sealed record MakeOdds(IReadOnlyList<OutcomeOdds> Outcomes)
{
    public double PlainPct => Math.Max(0, 1 - Outcomes.Sum(o => o.Odds.TotalPct));
}

/// Outcome is null for the plain result. Spent: kilos gone from what anyone holds. Produced: kilos
/// made. ExtraGear: pieces made over the result, from the offcuts. Everything else moved: into the
/// result's recorded parts, or back to the pack.
/// Target: the gear kind a repair worked on.
public sealed record Made(long Minute, AgentId Who, TileId Tile, string Recipe, string? Outcome, bool Succeeded,
    SortedDictionary<Resource, double> Spent, SortedDictionary<Resource, double> Produced, IReadOnlyList<string> ExtraGear, string? Target = null) : WorldEvent(Minute, Tile);

/// Spent: the kilos built into it, gone from what anyone holds.
public sealed record Built(long Minute, AgentId Who, TileId Tile, string Recipe, SortedDictionary<Resource, double> Spent) : WorldEvent(Minute, Tile);

public sealed record ProjectAbandoned(long Minute, AgentId Who, TileId Tile, string Recipe, SortedDictionary<Resource, double> Lost, string? Target = null) : WorldEvent(Minute, Tile);

/// One Make activity for everything made, shared by the player and NPCs.
/// A placed result's project is on the tile, the rest in the pack.
public static class Making
{
    public const double SkillPctPerLevel = 0.04;
    public const double AbandonReclaimPct = 0.8;
    public const double FasterToolFactor = 1.5;

    public static readonly StopReason MadeIt = StopReason.Finished("made"), Failed = StopReason.Finished("failed");

    internal static readonly ActivityDef[] Activities =
    [
        new ActivityDef<Make>("make")
        {
            Refuse = Refusal,
            Begin = (world, a, events) => { Begin(world, a, events); return default; },
            Minute = (world, agent, d, events) => Minute(world, agent, d.Activity, events),
            Holds = Hold.Busy,
            Chunking = Chunking.InChunks,
            Page = m => Recipes.Get(m.Recipe).Result.Placed ? "build" : "make",
            Offer = (world, agent, m, v) => v with
            {
                Outcomes = Odds(world, agent, Recipes.Get(m.Recipe)),
                Variants = Items.PackOf(agent) is { } pack
                    ? Verbs.Ways(world, Choices(Alternatives(StoresOf(world, agent, pack), Recipes.Get(m.Recipe))).Select(c => ($"with {string.Join(" and ", c.Select(r => Names.Of(r)))}", (Activity)(m with { Prefer = c }))), v.Minutes)
                    : null,
            },
        },
        new ActivityDef<Abandon>("abandon")
        {
            Refuse = Refusal,
            Begin = (world, a, events) => { Begin(world, a, events); return default; },
            Minute = (world, agent, d, events) => Minute(world, agent, d.Activity, events),
            Holds = Hold.Busy,
            Page = _ => "abandon",
        },
    ];

    public static MakeProject? ProjectFor(Inventory pack, string recipe, string? target = null) =>
        pack.Projects?.FirstOrDefault(p => p.Recipe == recipe && p.Target == target);

    public static TileProject? TileProjectFor(World world, Agent agent, Recipe r) =>
        world.Projects.TryGetValue(agent.Tile, out var p) && p.Recipe == r.Id ? p : null;

    /// Going on with it takes nothing more: a placed one's materials went in at its start, whoever began it.
    static bool Begun(World world, Agent agent, Inventory pack, Recipe r, string? target) =>
        r.Result.Placed ? world.Projects.ContainsKey(agent.Tile) : ProjectFor(pack, r.Id, target) != null;

    public static double? MinutesDone(World world, Agent agent, Recipe r, string? target = null) => r.Result.Placed
        ? TileProjectFor(world, agent, r)?.MinutesDone
        : Items.PackOf(agent) is { } pack ? ProjectFor(pack, r.Id, target)?.MinutesDone : null;

    public static string Verb(Recipe r) => Names.Lower(r.Name);
    public static string Doing(Recipe r) => Verb(r) + "ing";
    public static string Label(Recipe r, string? target) => target == null ? r.Name : $"{r.Name} {Names.GearWords(target)}";

    public static string UnfinishedLabel(MakeProject p) => $"unfinished: {Names.Lower(Label(Recipes.Get(p.Recipe), p.Target))}";

    public static IReadOnlyList<string> UnfinishedOnPile(World world, TileId tile) =>
        [.. (world.Tiles.GetValueOrDefault(tile)?.Pile?.Projects ?? []).Select(UnfinishedLabel)];

    public static IEnumerable<Gear> Held(Agent agent, Inventory pack) => pack.Gear.Concat(agent.Body.Worn);

    /// The most worn held piece of the kind, in the pack or worn, with condition to restore.
    public static Gear? RepairTarget(Agent agent, Inventory pack, string kind) =>
        Held(agent, pack).Where(g => g.Kind == kind && g.MaxDurability > 0 && g.Durability < g.MaxDurability)
            .OrderBy(Items.ConditionPct).FirstOrDefault();

    /// Restores the share of the missing condition, rounded up to whole points.
    public static void Restore(Gear g, double sharePct)
    {
        int now = Math.Max(0, g.Durability), missing = g.MaxDurability - now;
        g.Durability = Math.Min(g.MaxDurability, now + (int)Math.Ceiling(missing * sharePct - 1e-9));
    }

    /// Building something placed takes the legs as well as the hands.
    static Refusal? BodyRefusal(World world, Agent agent, Recipe r) => r.Result.Placed
        ? Crippled.Refusal(world, agent, Faculty.Speed, Faculty.Dexterity)
        : Crippled.Refusal(world, agent, Faculty.Dexterity);

    public static Refusal? Refusal(World world, Activity activity)
    {
        var agent = world.Agent(activity.Who);
        if (Items.PackOf(agent) is not Inventory pack) return new("carries nothing to work with");
        switch (activity)
        {
            case Make m:
                {
                    var r = Recipes.Get(m.Recipe);
                    if (r.Station is StationKind station) return new($"{Names.Lower(r.Name)} is not done by hand: put it on at a {Stations.Word(station)}");
                    if (BodyRefusal(world, agent, r) is { } crippled) return crippled;
                    var from = StoresOf(world, agent, pack);
                    if (r.Result.Placed) return PlacedRefusal(world, agent, pack, from, r, m.Prefer);
                    bool begun = Begun(world, agent, pack, r, m.Target);
                    if (!begun && TargetRefusal(agent, pack, r, m.Target) is { } target) return target;
                    if (!begun && MissingMaterial(from, r) is { } material) return material;
                    if (!begun && WetMaterial(from, r, m.Prefer) is { } wet) return wet;
                    if (!begun && NoRoom(from, r, m.Prefer) is { } full) return full;
                    return MissingTool(pack, r, begun) ?? Unmet(world, agent, r);
                }
            case Abandon a:
                {
                    var r = Recipes.Get(a.Recipe);
                    return ProjectFor(pack, r.Id, a.Target) == null ? new($"you have no unfinished {Names.Lower(Label(r, a.Target))}") : null;
                }
            default: throw new NotSupportedException($"{activity.GetType().Name} is not making");
        }
    }

    /// A repair names a kind it takes, and a held piece of it with condition to restore; nothing else names one.
    static Refusal? TargetRefusal(Agent agent, Inventory pack, Recipe r, string? target)
    {
        if (r.Result.Repair is not { } repair) return target == null ? null : new($"a {Names.Lower(r.Name)} is not made on a piece of gear");
        if (target == null) return new($"{Verb(r)} what?");
        string words = Items.GearKinds.ContainsKey(target) ? Names.GearWords(target) : target;
        if (!repair.Kinds.Contains(target)) return new($"you cannot {Verb(r)} {words}");
        if (!Held(agent, pack).Any(g => g.Kind == target)) return new($"you have no {words}", new MissingGear(target));
        return RepairTarget(agent, pack, target) == null ? new($"your {words}: nothing to {Verb(r)}") : null;
    }

    static BeddingProps? AsGoodABed(World world, TileId tile, BeddingKind bed) =>
        Shelters.BeddingOn(world, tile) is { } there && there.QualityPct >= Shelters.Beddings[bed].QualityPct && there.WarmthBonusF >= Shelters.Beddings[bed].WarmthBonusF ? there : null;

    static Refusal? PlacedRefusal(World world, Agent agent, Inventory pack, Stores from, Recipe r, IReadOnlyList<Resource>? prefer)
    {
        var tile = agent.Tile;
        if (r.Requires.Contains(Requirement.Light) && Work.TooDarkToWork(world, agent)) return Work.Dark;
        if (world.Projects.TryGetValue(tile, out var other) && other.Recipe != r.Id) return new($"a {Names.Lower(Recipes.Get(other.Recipe).Name)} is half-built here");
        if (r.Requires.Contains(Requirement.NoShelter) && BlockingShelter(world, tile, r) is { } s) return new($"there is already a shelter here ({s.Name})");
        if (r.Result.Camp && agent.Mind.Camp == tile) return new("this is already your camp");
        if (!r.Result.Camp && r.Result.Bedding is BeddingKind bed && AsGoodABed(world, tile, bed) is { } there)
            return new($"the {there.Name.ToLowerInvariant()} here is as good as a {Shelters.Beddings[bed].Name.ToLowerInvariant()}");
        if (r.Result.Cache is CacheKind cache && Caches.At(world, tile).Any(c => world.Caches[c].Kind == cache))
            return new($"there is already a {Names.Of(cache)} here");
        bool begun = Begun(world, agent, pack, r, null);
        return MissingTool(pack, r, begun) ?? Unmet(world, agent, r) ?? (begun ? null : MissingMaterial(from, r) ?? WetMaterial(from, r, prefer));
    }

    /// Where a maker's inputs come from: the pack, then the pile on the tile when nothing there bars it.
    readonly record struct Stores(Inventory Pack, Inventory? Pile)
    {
        public IEnumerable<(Inventory Store, bool FromPile)> InOrder() => Pile is { } pile ? [(Pack, false), (pile, true)] : [(Pack, false)];
        public int Count(Resource r) => InOrder().Sum(s => Items.Count(s.Store, r));
        public double Have(Resource r) => InOrder().Sum(s => Items.Have(s.Store, r));
    }

    static Stores StoresOf(World world, Agent agent, Inventory pack) =>
        new(pack, LocationFeatures.PileAt(world, agent.Tile) is { } pile && Conditions.Refusal(world, agent.Id, pile) == null
            ? world.Tiles[agent.Tile].Pile : null);

    static bool Enough(Stores from, MaterialInput m, bool discrete) => discrete
        ? m.Discrete().Any() && m.Discrete().Sum(from.Count) >= m.Count
        : m.Continuous().Any() && m.Continuous().Sum(from.Have) >= m.Kg - 1e-9;

    /// "2 stones", "300 g of plant fibre or 1 sinew".
    public static string Words(MaterialInput m) => string.Join(" or ",
        m.AnyOf.Select(x => Items.IsDiscrete(x) ? Names.Pieces(x, m.Count) : $"{Names.Measure(x, m.Kg)} of {Names.Of(x)}"));

    static Refusal? MissingMaterial(Stores from, Recipe r)
    {
        foreach (var m in r.Materials)
            if (!Enough(from, m, discrete: true) && !Enough(from, m, discrete: false))
            {
                // For a planner: kilos that, gathered, would make up the shortfall of the input's first form.
                bool discrete = Items.IsDiscrete(m.AnyOf[0]);
                int shortPieces = Math.Max(0, m.Count - m.Discrete().Sum(from.Count));
                double kg = discrete ? shortPieces * m.Discrete().Average(x => (Items.Resources[x].MinPieceKg + Items.Resources[x].MaxPieceKg) / 2)
                    : m.Kg - m.Continuous().Sum(from.Have);
                return new($"you need {Words(m)}", new MissingResource(m.AnyOf, kg, discrete ? shortPieces : 0));
            }
        foreach (var (kind, n) in r.Items.GroupBy(k => k).Select(g => (g.Key, g.Count())))
            if (from.Pack.Gear.Count(g => g.Kind == kind) < n) return new($"you need a {Items.GearKinds[kind].Name.ToLowerInvariant()}", new MissingGear(kind));
        return null;
    }

    /// The very pieces and amounts it would take, each dry enough to work.
    static Refusal? WetMaterial(Stores from, Recipe r, IReadOnlyList<Resource>? prefer)
    {
        bool heart = r.Requires.Contains(Requirement.DryHeart);
        if (!heart && !r.Requires.Contains(Requirement.DryMaterials)) return null;
        double below = heart ? Wetness.Def.HeartDryBelowLevel : Wetness.Def.WorkedBelowLevel;
        var wet = Draws(from, r, prefer)
            .SelectMany(d => d.Pieces?.Select(Wetness.WaterOf) ?? [Wetness.WaterOf(d.Store, d.Resource)], (d, water) => (d.Resource, Wet: water.WetLevel, water.Stiff, water.FrozenLevel))
            .FirstOrDefault(x => x.Stiff && !heart || x.Wet >= below);
        if (wet.Stiff && !heart) return new($"the {Names.Of(wet.Resource)} is frozen stiff: thaw it", new MissingState(Lack.DryMaterial, ItemEffects.Freezing.StiffFromLevel, wet.FrozenLevel));
        return wet.Wet > 0
            ? new(heart ? $"the {Names.PieceWord(wet.Resource)} is wet to its heart: let it dry" : $"the {Names.Of(wet.Resource)} is too wet to work: let it dry", new MissingState(Lack.DryMaterial, below, wet.Wet))
            : null;
    }

    /// Something carried takes what it needs off the pile into the pack: it must fit there.
    static Refusal? NoRoom(Stores from, Recipe r, IReadOnlyList<Resource>? prefer)
    {
        var offPile = Draws(from, r, prefer).Where(d => d.FromPile).ToList();
        return offPile.Count > 0 && offPile.Sum(d => d.Kg) > Items.PackRoomKg(from.Pack) + 1e-9
            ? new($"no room in your pack for the {Names.Of(offPile[0].Resource)} from the pile")
            : null;
    }

    /// Before the work begins, the items it would consume do not count: the knife cannot cut its own handle.
    static Refusal? MissingTool(Inventory pack, Recipe r, bool begun)
    {
        var consumed = begun ? [] : ItemsToConsume(pack, r);
        foreach (var cap in r.Tools)
            if (!pack.Gear.Any(g => !consumed.Contains(g) && Gives(g, cap))) return new($"you need something for {Names.Of(cap)}", new MissingCapability(cap));
        return null;
    }

    /// Checked to start and every minute of the work.
    public static Refusal? Unmet(World world, Agent agent, Recipe r)
    {
        var tile = agent.Tile;
        if (r.Result.Pit is PitType dug && Fire.PitRefusal(world, agent, dug) is { } pitRefused) return pitRefused;
        foreach (var need in r.Requires)
            switch (need)
            {
                case Requirement.Light when Work.TooDarkToWork(world, agent): return Work.Dark;
                case Requirement.Fire when !(Fire.PitAt(world, tile) is FireId id && Fire.IsActive(world.Fires[id])):
                    return new("you need a fire burning here", new MissingState(Lack.BurningFire));
                case Requirement.Frost when Exposure.Surface(world, tile, world.Minute).AirTemperatureF is var airF && airF > 32:
                    return new("too warm to build in snow", new MissingState(Lack.FrostF, 32, airF));
                case Requirement.Shelter when Shelters.At(world, tile) == null: return new("you need shelter here", new MissingState(Lack.Shelter));
                case Requirement.Dry when Exposure.FallsOn(Exposure.Surface(world, tile, world.Minute), Shelters.At(world, tile)?.OverheadLevel ?? 0):
                    return new("it is too wet here: this needs a roof or a dry sky", new MissingState(Lack.Dry));
                case Requirement.NoShelter when BlockingShelter(world, tile, r) is { } s: return new($"there is already a shelter here ({s.Name})");
                case Requirement.NoShelter when Shelters.At(world, tile) is { } replaced && Shelters.ReplacedBy(replaced, r.Result.Replaces)
                    && Conditions.Refusal(world, agent.Id, LocationFeatures.ShelterAt(world, tile)!.Value) is { } barred:
                    return barred;
                case Requirement.Trees when !Pools.HasStandingTrees(world, tile): return new("there are no trees here", new MissingState(Lack.Trees));
                case Requirement.MoundPit when !(Fire.PitAt(world, tile) is FireId pit && world.Fires[pit].Pit == PitType.Mound):
                    return new("you need a mound fire pit here", new MissingState(Lack.MoundPit));
                case Requirement.Tent when TileProjectFor(world, agent, r) == null && !(Items.PackOf(agent) is { } pack && Shelters.CarriedTent(pack) != null):
                    return new("you have no tent", new MissingGear([.. Shelters.Tents.Keys]));
            }
        return null;
    }

    static ShelterState? BlockingShelter(World world, TileId tile, Recipe r) =>
        Shelters.At(world, tile) is { } s && !Shelters.ReplacedBy(s, r.Result.Replaces) ? s : null;

    static bool Gives(Gear g, Capability cap) => Items.Works(g) && Items.Def(g).Capabilities.Contains(cap);

    static Gear? ToolFor(Inventory pack, Capability cap) => pack.Gear.FirstOrDefault(g => Gives(g, cap));

    static List<Gear> ItemsToConsume(Inventory pack, Recipe r)
    {
        var taken = new List<Gear>();
        foreach (var kind in r.Items)
            if (pack.Gear.FirstOrDefault(g => g.Kind == kind && !taken.Contains(g)) is Gear g) taken.Add(g);
        return taken;
    }


    public static MakeOdds Odds(World world, Agent agent, Recipe r)
    {
        var context = Fire.AbilityContextFor(world, agent);
        return Odds(r, Skills.Level(agent, Skill.Crafting), Body.Dexterity(agent.Body, context),
            handsWhy: string.Join(", ", Body.DexterityCosts(agent.Body, context)));
    }

    /// Clumsy hands make failure-like outcomes up to twice as likely at no dexterity, and success
    /// bonuses rarer in proportion. Outcomes summing past certainty are scaled back to share it.
    public static MakeOdds Odds(Recipe r, int craftingLevel, double dexterityPct = 1.0, string handsWhy = "")
    {
        string hands = handsWhy.Length > 0 ? $"Hands ({handsWhy})" : "Hands";
        List<OddsTerm> Terms(Outcome o) => o.FailureLike
            ? Survival.Odds.Moving(OddsTerm.Scale("Crafting", 1 - SkillPctPerLevel * craftingLevel), OddsTerm.Scale(hands, 1 + (1 - dexterityPct)))
            : Survival.Odds.Moving(OddsTerm.Scale("Crafting", 1 + SkillPctPerLevel * craftingLevel), OddsTerm.Scale(hands, dexterityPct));
        var table = r.Outcomes.Select(o => new OutcomeOdds(o, new Survival.Odds("Base odds", o.BasePct, Terms(o)))).ToList();
        double sum = table.Sum(t => t.Odds.TotalPct);
        if (sum > 1)
            table = [.. table.Select(t => t with { Odds = t.Odds with { Terms = [.. t.Odds.Terms, OddsTerm.Scale("Capped", 1 / sum)] } })];
        return new MakeOdds(table.AsReadOnly());
    }


    public static void Begin(World world, Activity activity, List<WorldEvent> events)
    {
        if (Refusal(world, activity) is { } refused) throw new InvalidOperationException($"Making.Begin on a refused activity: {refused}");
        var agent = world.Agent(activity.Who);
        var pack = Items.Pack(world, agent.Id);
        switch (activity)
        {
            case Make m when Recipes.Get(m.Recipe) is { Result.Placed: true } r:
                {
                    if (world.Projects.ContainsKey(agent.Tile)) break; // going on with it
                    var p = new TileProject { Recipe = r.Id };
                    if (r.Requires.Contains(Requirement.Tent) && Shelters.CarriedTent(pack) is Gear tent)
                    {
                        pack.Gear.Remove(tent);
                        p.Materials.Gear.Add(tent);
                    }
                    TakeMaterials(world, agent, StoresOf(world, agent, pack), r, p.Materials, m.Prefer, events);
                    world.Projects[agent.Tile] = p;
                    break;
                }
            case Make m when ProjectFor(pack, m.Recipe, m.Target) == null:
                {
                    var r = Recipes.Get(m.Recipe);
                    var piece = m.Target is { } kind ? RepairTarget(agent, pack, kind) : null;
                    bool worn = piece != null && agent.Body.Worn.Remove(piece);
                    if (piece != null && !worn) pack.Gear.Remove(piece);
                    var p = new MakeProject { Recipe = r.Id, Target = m.Target, Worn = worn };
                    if (piece != null) p.Materials.Gear.Add(piece);
                    foreach (var g in ItemsToConsume(pack, r))
                    {
                        pack.Gear.Remove(g);
                        p.Materials.Gear.Add(g);
                    }
                    TakeMaterials(world, agent, StoresOf(world, agent, pack), r, p.Materials, m.Prefer, events);
                    (pack.Projects ??= []).Add(p);
                    break;
                }
            case Make: break; // going on with it
            case Abandon a:
                {
                    var p = ProjectFor(pack, a.Recipe, a.Target)!;
                    RemoveProject(pack, p);
                    var back = new Inventory { Gear = [.. p.Materials.Gear] };
                    PutBackOn(agent, p, back);
                    var lost = new SortedDictionary<Resource, double>();
                    foreach (var (res, kg) in p.Materials.Amounts)
                    {
                        Items.Add(back, res, kg * AbandonReclaimPct, Items.AmountEffectsOf(p.Materials, res));
                        lost[res] = kg - kg * AbandonReclaimPct;
                    }
                    // Whole pieces: the lightest of the share not reclaimed are lost.
                    foreach (var res in p.Materials.Pieces.Keys)
                    {
                        var pieces = Items.PiecesOf(p.Materials, res).ToList();
                        int keep = (int)Math.Round(pieces.Count * AbandonReclaimPct, MidpointRounding.AwayFromZero);
                        var gone = pieces.Take(pieces.Count - keep).ToList();
                        if (gone.Count > 0) lost[res] = gone.Sum(piece => piece.Kg);
                        Items.AddPieces(back, res, pieces.Skip(gone.Count));
                    }
                    events.Add(new ProjectAbandoned(world.Minute, agent.Id, agent.Tile, a.Recipe, lost, a.Target));
                    Items.Receive(world, agent, back, events);
                    break;
                }
        }
    }

    /// For each input that may be any of several, the ones held in enough to cover it alone, pack and pile together: what a
    /// maker can choose between, so the one chosen is the one taken. Inputs with no choice are left out.
    static IReadOnlyList<IReadOnlyList<Resource>> Alternatives(Stores from, Recipe r) =>
        [.. r.Materials.Select(i => (IReadOnlyList<Resource>)[.. i.AnyOf.Where(x => Covers(from, i, x))]).Where(alone => alone.Count > 1)];

    /// Every way to pick one from each input's alternatives, in order. None where nothing is chosen.
    static IEnumerable<IReadOnlyList<Resource>> Choices(IReadOnlyList<IReadOnlyList<Resource>> alternatives) =>
        alternatives.Aggregate<IReadOnlyList<Resource>, IEnumerable<IReadOnlyList<Resource>>>(alternatives.Count == 0 ? [] : [[]],
            (soFar, input) => soFar.SelectMany(picked => input.Select(r => (IReadOnlyList<Resource>)[.. picked, r])));

    static bool Covers(Stores from, MaterialInput m, Resource r) =>
        Items.IsDiscrete(r) ? from.Count(r) >= m.Count : from.Have(r) >= m.Kg - 1e-9;

    /// One take toward the recipe's input number Input: these pieces, or Kg of a continuous Resource.
    readonly record struct Draw(int Input, Resource Resource, Inventory Store, bool FromPile, IReadOnlyList<Piece>? Pieces, double Kg);

    /// What starting the work would take, and from where: per input, the chosen alternative first, then the pack's before
    /// the pile's, in the order listed. Short where there is not enough.
    static List<Draw> Draws(Stores from, Recipe r, IReadOnlyList<Resource>? prefer)
    {
        var draws = new List<Draw>();
        var usedPieces = new Dictionary<(Inventory, Resource), int>();
        var usedKg = new Dictionary<(Inventory, Resource), double>();
        for (int i = 0; i < r.Materials.Count; i++)
        {
            var input = r.Materials[i];
            Resource? chosen = input.AnyOf.Cast<Resource?>().FirstOrDefault(x => prefer?.Contains(x!.Value) == true && Covers(from, input, x!.Value));
            bool discrete = chosen is { } pick ? Items.IsDiscrete(pick)
                : Items.IsDiscrete(input.AnyOf[0]) ? Enough(from, input, true) : !Enough(from, input, false);
            var order = from.InOrder().SelectMany(s => (discrete ? input.Discrete() : input.Continuous()).Select(x => (s.Store, s.FromPile, Resource: x)))
                .OrderBy(x => prefer?.Contains(x.Resource) == true ? 0 : 1);
            int left = input.Count;
            double kgLeft = input.Kg;
            foreach (var (store, fromPile, res) in order)
            {
                if (discrete)
                {
                    int used = usedPieces.GetValueOrDefault((store, res));
                    var pieces = Wetness.DriestFirst(Items.PiecesOf(store, res)).Skip(used).Take(left).ToList();
                    if (pieces.Count == 0) continue;
                    usedPieces[(store, res)] = used + pieces.Count;
                    left -= pieces.Count;
                    draws.Add(new(i, res, store, fromPile, pieces, pieces.Sum(p => p.Kg)));
                }
                else
                {
                    double used = usedKg.GetValueOrDefault((store, res));
                    double took = Math.Min(kgLeft, Items.Have(store, res) - used);
                    if (took <= 0) continue;
                    usedKg[(store, res)] = used + took;
                    kgLeft -= took;
                    draws.Add(new(i, res, store, fromPile, null, took));
                }
            }
        }
        return draws;
    }

    static void TakeMaterials(World world, Agent agent, Stores from, Recipe r, Inventory into, IReadOnlyList<Resource>? prefer, List<WorldEvent> events)
    {
        foreach (var d in Draws(from, r, prefer))
            if (d.FromPile)
                Items.TakeFrom(world, agent.Id, null, d.Resource, d.Kg, events, into, chosen: d.Pieces is { } pieces ? new ChosenPieces(pieces) : null);
            else if (d.Pieces is { } pieces) Items.Move(d.Store, into, d.Resource, d.Kg, chosen: new ChosenPieces(pieces));
            else
            {
                double took = Items.Take(d.Store, d.Resource, d.Kg, out var effects);
                Items.Add(into, d.Resource, took, effects);
            }
    }

    /// For each of the recipe's inputs, whether starting the work now would take any of it off the tile's pile.
    public static IReadOnlyList<bool> FromPile(World world, Make m)
    {
        var agent = world.Agent(m.Who);
        var r = Recipes.Get(m.Recipe);
        if (Items.PackOf(agent) is not { } pack || Begun(world, agent, pack, r, m.Target)) return [.. r.Materials.Select(_ => false)];
        var pile = Draws(StoresOf(world, agent, pack), r, m.Prefer).Where(d => d.FromPile).Select(d => d.Input).ToHashSet();
        return [.. r.Materials.Select((_, i) => pile.Contains(i))];
    }

    static void RemoveProject(Inventory pack, MakeProject p)
    {
        pack.Projects!.Remove(p);
        if (pack.Projects.Count == 0) pack.Projects = null;
    }

    /// Returns why the work stops: finished, the body, place or tools no longer serving, or death by a slip.
    public static StopReason? Minute(World world, Agent agent, Activity activity, List<WorldEvent> events)
    {
        if (activity is not Make m) return null; // abandoning was done at the start
        var pack = Items.Pack(world, agent.Id);
        var r = Recipes.Get(m.Recipe);
        if (r.Result.Placed) return PlacedMinute(world, agent, pack, r, events);
        var p = ProjectFor(pack, r.Id, m.Target) ?? throw new InvalidOperationException($"{agent.Id} is making {r.Id} with no project for it");
        if ((BodyRefusal(world, agent, r) ?? MissingTool(pack, r, begun: true) ?? Unmet(world, agent, r)) is { } stop) return StopReason.Stopped(stop.Reason);
        p.MinutesDone += WorkPerMinute(world, agent, pack, r);
        Skills.Award(world, agent, Skill.Crafting, Skills.CraftXpPerHour / 60, events);
        return p.MinutesDone < r.Minutes - 1e-9 ? null : Finish(world, agent, r, m.Target, events);
    }

    static StopReason? PlacedMinute(World world, Agent agent, Inventory pack, Recipe r, List<WorldEvent> events)
    {
        var p = TileProjectFor(world, agent, r) ?? throw new InvalidOperationException($"{agent.Id} is building {r.Id} with nothing half-built for it");
        if (r.Requires.Contains(Requirement.Light) && Work.TooDarkToWork(world, agent)) return Work.TooDarkStop;
        if ((BodyRefusal(world, agent, r) ?? MissingTool(pack, r, begun: true) ?? Unmet(world, agent, r)) is { } stop) return StopReason.Stopped(stop.Reason);
        p.MinutesDone += WorkPerMinute(world, agent, pack, r);
        Skills.Award(world, agent, Skill.Crafting, Skills.CraftXpPerHour / 60, events);
        return p.MinutesDone < r.Minutes - 1e-9 ? null : Place(world, agent, pack, r, p, events);
    }

    static StopReason Place(World world, Agent agent, Inventory pack, Recipe r, TileProject p, List<WorldEvent> events)
    {
        var tile = agent.Tile;
        world.Projects.Remove(tile);
        foreach (var tool in r.Tools.Select(c => ToolFor(pack, c)).OfType<Gear>().Distinct().ToList()) Items.Use(tool);
        if (r.Result.Station is StationKind station)
        {
            if (station != StationKind.Rack) throw new InvalidOperationException($"{r.Id} places a {station}: only a rack is built");
            Stations.Build(world, tile);
        }
        else if (r.Result.Bedding is BeddingKind bed)
        {
            if (AsGoodABed(world, tile, bed) == null) Shelters.PlaceBedding(world, tile, bed, new Cause(agent.Id, $"made by {Cause.Describe(world, agent.Id)}"));
            if (r.Result.Camp) agent.Mind.Camp = tile;
        }
        else if (r.Result.Pit is PitType pit) Fire.Dig(world, agent, pit);
        else if (r.Result.Cache is CacheKind cache) Caches.Place(world, tile, cache, new Cause(agent.Id, $"built by {Cause.Describe(world, agent.Id)}"));
        else if (p.Materials.Gear.FirstOrDefault(g => Shelters.Tents.ContainsKey(g.Kind)) is Gear tent)
            Shelters.Place(world, tile, Shelters.Tents[tent.Kind], tent, new Cause(agent.Id, $"pitched by {Cause.Describe(world, agent.Id)}"));
        else
        {
            if (Shelters.At(world, tile) is { } standing && Shelters.ReplacedBy(standing, r.Result.Replaces)) Shelters.TakeDown(world, agent, tile, events);
            var kept = Items.HasResources(p.Materials) ? Items.CopyResources(p.Materials) : null;
            Shelters.Place(world, tile, new ShelterDef(r.Result.ShelterName!, r.Result.Shelter!.Value), null, new Cause(agent.Id, $"built by {Cause.Describe(world, agent.Id)}"), materials: kept);
        }
        events.Add(new Built(world.Minute, agent.Id, tile, r.Id, Items.KgByResource(p.Materials)));
        return Shelters.BuiltReason;
    }

    /// Something carried slows by dexterity, something placed by speed and dexterity, work that needs light by dim light,
    /// and work in frozen ground by how frozen it is. Read every minute, so how the work is split into steps cannot change when it finishes.
    public static double WorkPerMinute(World world, Agent agent, Inventory pack, Recipe r)
    {
        double work = 1.0;
        foreach (var cap in r.Faster) if (ToolFor(pack, cap) != null) work *= r.FasterFactor;
        if (r.FrozenGroundFactor > 1) work /= 1 + (r.FrozenGroundFactor - 1) * Ground.Within(world, agent.Tile).GroundFrozenLevel;
        if (r.Requires.Contains(Requirement.Light)) work /= Work.LightTimeFactor(world, agent.Tile);
        return work / (r.Result.Placed ? Work.BuildTimeFactor(agent) : Work.TimeFactor(agent, Faculty.Dexterity));
    }

    static readonly Cause Slip = new(null, "a slip at work");

    /// Rolled at this minute's odds, not the sheet shown at the start: hands that froze or a light
    /// that failed since change the roll.
    static StopReason Finish(World world, Agent agent, Recipe r, string? target, List<WorldEvent> events)
    {
        var odds = Odds(world, agent, r);
        double roll = world.Rng("make", agent.Id).NextDouble();
        Outcome? outcome = null;
        foreach (var o in odds.Outcomes)
            if ((roll -= o.Odds.TotalPct) < 0) { outcome = o.Outcome; break; }
        return Complete(world, agent, r, outcome, events, target);
    }

    /// An extra product of a discrete result itself: more, smaller pieces of the same weight.
    internal static int ExtraPieces(IEnumerable<Effect> effects, Resource result) =>
        effects.OfType<ExtraProduct>().Where(x => x.What == result.ToString()).Sum(x => (int)x.Amount);

    /// Outcome null is the plain result. Tests name the outcome here.
    internal static StopReason Complete(World world, Agent agent, Recipe r, Outcome? outcome, List<WorldEvent> events, string? target = null)
    {
        var pack = Items.Pack(world, agent.Id);
        var p = ProjectFor(pack, r.Id, target) ?? throw new InvalidOperationException($"{agent.Id} has no unfinished {r.Id}");
        var effects = outcome?.Effects ?? [];
        RemoveProject(pack, p);
        var materials = p.Materials;
        var piece = r.Result.Repair != null ? materials.Gear.Single() : null;
        if (piece != null) materials.Gear.Remove(piece);
        var spent = new SortedDictionary<Resource, double>();
        var produced = new SortedDictionary<Resource, double>();
        var extraGear = new List<string>();
        var gained = new Inventory();

        // Waste and saving act on the whole input they name, whichever alternative went in: whole pieces, lightest
        // first through the alternatives in order, or a share of each amount.
        double inputKg = Items.Totals(materials).Sum(x => x.Kg);
        double wastedKg = 0;
        foreach (var e in effects)
        {
            var (named, amount, waste) = e switch { WasteMaterial w => (w.Input, w.Amount, true), SaveMaterial s => (s.Input, s.Amount, false), _ => (default(Resource?), 0.0, false) };
            if (named is not Resource input) continue;
            int pieces = (int)amount;
            foreach (var res in r.Materials.First(m => m.AnyOf.Contains(input)).AnyOf)
            {
                var part = new Inventory();
                if (Items.IsDiscrete(res))
                {
                    pieces -= Items.MovePieces(materials, part, res, pieces).Count;
                }
                else Items.Add(part, res, Items.Take(materials, res, Items.Have(materials, res) * amount, out var partEffects), partEffects);
                double kg = Items.Have(part, res);
                if (kg <= 0) continue;
                if (waste) { spent[res] = spent.GetValueOrDefault(res) + kg; wastedKg += kg; }
                else Items.AddAll(gained, part);
            }
        }

        // The tools that did the work, found once: each is worn once per piece, however many of the
        // recipe's capabilities it gives, and a broken-tool outcome breaks the one that was used.
        var used = r.Tools.Concat(r.Faster).Distinct().Select(c => (c, Tool: ToolFor(pack, c))).Where(x => x.Tool != null)
            .ToDictionary(x => x.c, x => x.Tool!);
        foreach (var tool in r.Tools.Where(used.ContainsKey).Select(c => used[c]).Distinct()) Items.Use(tool);

        bool succeeded = outcome?.Kind != OutcomeKind.Fail;
        if (!succeeded) Items.AddAll(gained, materials); // time lost: what is left comes back
        else if (r.Result.Repair is { } repair)
        {
            Restore(piece!, repair.RestoresPct);
            Items.AddAll(piece!.MadeOf ??= new(), Composition(materials));
        }
        else if (r.Result.Gear is string kind)
        {
            var item = Items.Make(kind);
            item.MadeOf = Composition(materials);
            gained.Gear.Add(item);
        }
        else
        {
            // A resource result: its share of the weight that went in, or a fixed amount less
            // what was wasted. Saved material is a bonus over a full result.
            foreach (var (res, kg) in Items.Totals(materials)) spent[res] = spent.GetValueOrDefault(res) + kg;
            var made = r.Result.Resource!.Value;
            double kgMade = r.Result.SharePct > 0 ? r.Result.SharePct * Math.Max(0, inputKg - wastedKg) : r.Result.Kg * Math.Clamp((inputKg - wastedKg) / inputKg, 0, 1);
            if (Items.IsDiscrete(made) && r.Result.Count == 0) Items.AddKg(gained, made, kgMade);
            else if (Items.IsDiscrete(made))
            {
                int pieces = r.Result.Count + ExtraPieces(effects, made);
                for (int i = 0; i < pieces; i++) Items.AddPiece(gained, made, kgMade / pieces);
            }
            else Items.Add(gained, made, kgMade);
            produced[made] = produced.GetValueOrDefault(made) + kgMade;
        }

        StopReason? died = null;
        foreach (var e in effects)
            switch (e)
            {
                case ExtraProduct x when x.What == r.Result.Resource?.ToString():
                    break;
                case ExtraProduct x when Items.GearKinds.ContainsKey(x.What):
                    for (int i = 0; i < (int)x.Amount; i++) { gained.Gear.Add(Items.Make(x.What)); extraGear.Add(x.What); }
                    break;
                case ExtraProduct x:
                    {
                        var res = Enum.Parse<Resource>(x.What);
                        Items.Add(gained, res, x.Amount);
                        produced[res] = produced.GetValueOrDefault(res) + x.Amount;
                        break;
                    }
                case BreakTool b when used.TryGetValue(b.Capability, out var tool):
                    if (b.Uses is not int uses) tool.Durability = 0;
                    else for (int i = 0; i < uses; i++) Items.Use(tool);
                    break;
                case SelfInjury j:
                    died ??= Body.Injure(world, agent, agent.Tile, new DamageInfo(j.Amount, DamageType.Sharp, j.Target, By: Slip), events);
                    break;
            }

        if (piece != null)
        {
            gained.Gear.Add(piece);
            PutBackOn(agent, p, gained);
        }
        events.Add(new Made(world.Minute, agent.Id, agent.Tile, r.Id, outcome?.Text, succeeded, spent, produced, extraGear.AsReadOnly(), target));
        Items.Receive(world, agent, gained, events);
        return died ?? (succeeded ? MadeIt : Failed);
    }

    /// Back on, if it was worn and nothing has taken its slot.
    static void PutBackOn(Agent agent, MakeProject p, Inventory back)
    {
        if (!p.Worn || back.Gear.FirstOrDefault(g => g.Kind == p.Target) is not Gear piece) return;
        var slot = Items.Def(piece).Slot;
        if (agent.Body.Worn.Any(g => Items.Def(g).Slot == slot)) return;
        back.Gear.Remove(piece);
        agent.Body.Worn.Add(piece);
    }

    /// The parts record: the very pieces and amounts that went in, and the parts of any item consumed.
    static Inventory Composition(Inventory materials)
    {
        var parts = Items.CopyResources(materials);
        foreach (var g in materials.Gear)
            if (g.MadeOf is { } made) Items.AddAll(parts, Items.CopyResources(made));
        return parts;
    }
}

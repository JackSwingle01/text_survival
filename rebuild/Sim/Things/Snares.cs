using System.Text.Json.Serialization;

namespace Survival;

/// A snare set on a tile (Snares). Its catch is a carcass on the tile's list, so it freezes, rots and smells as any.
public sealed class SnareState
{
    public required TileId Tile { get; init; }
    /// The snare itself: its wear (Durability) goes a catch at a time, and it goes back in the pack as it is.
    public required Gear Gear { get; init; }
    public required AgentId SetBy { get; init; }
    /// The carcass it went off on, by id on its tile: it takes nothing more until checked, though the carcass may since
    /// have been eaten or rotted away.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? Held { get; set; }
}

/// What the setter found at their last visit (TileMemory.Snare): set it, found it empty, or took a catch from it.
/// A snare's hold (items.json snare.holdKg) is the heaviest kind it takes; its wear is its gear's MaxDurability, a catch each.
[JsonConverter(typeof(JsonStringEnumConverter<SnareFound>))]
public enum SnareFound { Set, Empty, Catch }

public readonly record struct SnareSeen(string Gear, SnareFound Found, long Minute);

/// Snares (GLOSSARY "Small game"): made as gear, set one of your own to a tile, they take the tile's small game while
/// you are away, each within its hold, until checked. Every catch wears one down; at the end of its wear it is used up.
public static class Snares
{
    public const int SetMinutes = 10, CheckMinutes = 5, TakeUpMinutes = 5;
    /// Tuned by eye: one fresh snare on good ground takes something more often than not in its first night or two, and
    /// about one night in four on middling ground. The share of the small game that meets a set snare that it takes.
    const double TakePct = 0.004;

    internal static readonly ActivityDef[] Activities =
    [
        new ActivityDef<SetSnare>("setsnare")
        {
            Refuse = Refusal,
            Begin = (world, s, events) => new Begun(Minutes: Set(world, s)),
            Holds = Hold.Busy,
            Page = _ => "setsnare",
            Offer = (_, _, s, v) => v with { Gear = s.Gear },
        },
        new ActivityDef<CheckSnare>("checksnare")
        {
            Refuse = Refusal,
            Begin = (world, c, events) => new Begun(Minutes: Check(world, c, events)),
            Holds = Hold.Busy,
            Page = _ => "checksnare",
        },
        new ActivityDef<TakeUpSnare>("takeupsnare")
        {
            Refuse = Refusal,
            Begin = (world, t, events) => new Begun(Minutes: TakeUp(world, t, events)),
            Holds = Hold.Busy,
            Page = _ => "pack",
        },
    ];

    public static IEnumerable<SnareId> At(World world, TileId tile) => world.Snares.Where(s => s.Value.Tile == tile).Select(s => s.Key);

    /// The snare holding this carcass, if one does: held, it is out of people's view and hands until checked.
    public static SnareState? Holding(World world, TileId tile, int carcass)
    {
        foreach (var s in world.Snares.Values)
            if (s.Held == carcass && s.Tile == tile) return s;
        return null;
    }

    /// Whether a snare of this kind holds an animal of this kind: no heavier than its hold.
    public static bool Holds(string kind, Species s) => SpeciesTable.Of(s).WeightKg <= Items.GearKinds[kind].Snare!.HoldKg;

    public static string NameOf(SnareState s) => Names.Lower(Items.Def(s.Gear).Name);

    static Refusal? Refusal(World world, Activity activity)
    {
        var agent = world.Agent(activity.Who);
        switch (activity)
        {
            case SetSnare set:
                {
                    if (Items.PackOf(agent)?.Gear.Any(g => g.Kind == set.Gear && Items.Def(g).Snare != null) != true) return new("you have no such snare");
                    if (Own(world, agent) is { } mine) return new($"your {NameOf(mine)} is already set here");
                    if (SmallGame.GroundAt(world, agent.Tile) == null) return new(SmallGame.NoneHere);
                    if (Crippled.Refusal(world, agent, Faculty.Dexterity) is { } crippled) return crippled;
                    return Work.TooDarkToWork(world, agent) ? Work.Dark : null;
                }
            case CheckSnare c: return Reach(world, agent, c.Snare);
            case TakeUpSnare t: return Reach(world, agent, t.Snare);
            default: throw new NotSupportedException(activity.GetType().Name);
        }
    }

    static Refusal? Reach(World world, Agent agent, SnareId id)
    {
        if (world.Snares.GetValueOrDefault(id) is not { } s || s.Tile != agent.Tile) return new("there's no such snare here");
        if (s.SetBy != agent.Id) return new("it isn't your snare");
        return Crippled.Refusal(world, agent, Faculty.Dexterity);
    }

    static SnareState? Own(World world, Agent agent)
    {
        foreach (var s in world.Snares.Values)
            if (s.Tile == agent.Tile && s.SetBy == agent.Id) return s;
        return null;
    }

    static int Set(World world, SetSnare set)
    {
        var agent = world.Agent(set.Who);
        var pack = Items.PackOf(agent)!;
        var gear = pack.Gear.First(g => g.Kind == set.Gear);
        pack.Gear.Remove(gear);
        world.Snares[new SnareId(world.NextSnareId++)] = new SnareState { Tile = agent.Tile, Gear = gear, SetBy = agent.Id };
        Memories.KnowSnare(world, agent, agent.Tile, new SnareSeen(gear.Kind, SnareFound.Set, world.Minute));
        return SetMinutes;
    }

    static int Check(World world, CheckSnare c, List<WorldEvent> events)
    {
        var agent = world.Agent(c.Who);
        var s = world.Snares[c.Snare];
        var caught = Caught(world, s);
        bool usedUp = Release(world, c.Snare);
        Memories.KnowSnare(world, agent, s.Tile, usedUp ? null : new SnareSeen(s.Gear.Kind, caught != null ? SnareFound.Catch : SnareFound.Empty, world.Minute));
        events.Add(new SnareChecked(world.Minute, agent.Id, s.Tile, caught, usedUp));
        return CheckMinutes;
    }

    static int TakeUp(World world, TakeUpSnare t, List<WorldEvent> events)
    {
        var agent = world.Agent(t.Who);
        var s = world.Snares[t.Snare];
        if (Caught(world, s) is { } caught) events.Add(new SnareChecked(world.Minute, agent.Id, s.Tile, caught, UsedUp: !Items.Works(s.Gear)));
        if (!Release(world, t.Snare)) Items.PackOf(agent)!.Gear.Add(s.Gear);
        world.Snares.Remove(t.Snare);
        Memories.KnowSnare(world, agent, s.Tile, null);
        return TakeUpMinutes;
    }

    static Species? Caught(World world, SnareState s) =>
        s.Held is int held && Carcasses.Find(world, s.Tile, held) is { } c ? Enum.Parse<Species>(c.Animal) : null;

    /// Frees the catch and resets the snare; true when it was worn out, and so is gone.
    static bool Release(World world, SnareId id)
    {
        var s = world.Snares[id];
        s.Held = null;
        if (Items.Works(s.Gear)) return false;
        world.Snares.Remove(id);
        return true;
    }

    /// Each set snare's minute, in id order on one stream: a roll against its tile's small game, within its hold.
    internal static void Minute(World world, List<WorldEvent> events)
    {
        if (world.Snares.Count == 0) return;
        foreach (var (id, s) in world.Snares)
        {
            if (s.Held != null || SmallGame.GroundAt(world, s.Tile) is not { } ground) continue;
            var rates = SmallGame.Rates(world, ground, SmallGame.StockPct(world, s.Tile), world.Minute, k => Holds(s.Gear.Kind, k) ? TakePct : 0);
            if (SmallGame.Roll(world, s.Tile, ground, rates, world.Rng((StreamName)"snares"), new Cause(s.SetBy, $"a snare set by {Cause.Describe(world, s.SetBy)}")) is not { } carcass)
                continue;
            s.Held = carcass.Id;
            Items.Use(s.Gear);
            events.Add(new SnareCaught(world.Minute, s.Tile, id, s.SetBy, Enum.Parse<Species>(carcass.Animal), carcass.Id));
        }
    }
}

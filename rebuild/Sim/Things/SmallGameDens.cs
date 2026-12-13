namespace Survival;

/// A den is a SmallGameDen pool. Its occupant is the tile's own small game: smoked out with a lit torch, or grabbed by
/// hand at the risk of a bite. A catch is a hunt's catch: a whole carcass, and one fewer in the tile's small game.
public static class SmallGameDens
{
    public const int SmokeMinutes = 15, ReachMinutes = 5;
    /// After a raid, whoever is home is caught or has fled, and the den stands empty this long.
    public const double RefillHours = 48;
    // D: the chance something is home at a full stock, and a hand's grab at it, else it bites and bolts: together the old
    // game's odds for smoking and reaching in. A bite's wound is a small one.
    const double OccupiedPct = 0.6, GrabPct = 0.6, BiteAmount = 0.08;

    public const string NeedsATorch = "you need a lit torch to smoke it out";
    public static readonly StopReason Empty = StopReason.Finished("nothing is home"), Bitten = StopReason.Finished("it bites, and bolts"),
        TorchOut = StopReason.Interrupted("your torch went out");

    internal static readonly ActivityDef[] Activities =
    [
        new ActivityDef<RaidDen>("raidden")
        {
            Refuse = Refusal,
            Begin = (_, r, _) => new Begun(Minutes: r.Way == DenWay.Smoke ? SmokeMinutes : ReachMinutes),
            Minute = (world, agent, d, events) => Minute(world, agent, (RaidDen)d.Activity, d.MinutesLeft, events),
            Holds = Hold.Busy,
            Page = _ => "raidden",
            Offer = (world, agent, r, v) => Forecast(world, new PoolId(agent.Tile, r.Pool), r.Way) is var (catchPct, bitePct)
                ? v with { Odds = new Odds("Catch", catchPct, []), Risk = r.Way == DenWay.Reach ? new Odds("Bite", bitePct, []) : null }
                : v,
        },
    ];

    public static IEnumerable<(string, Activity, int)> Verbs(AgentId who, int pool) =>
    [
        ("Smoke it out", new RaidDen(who, pool, DenWay.Smoke), SmokeMinutes),
        ("Reach in", new RaidDen(who, pool, DenWay.Reach), ReachMinutes),
    ];

    /// A forecast, by what anyone can know of it: the chance a raid now catches something, and that reaching in is bitten.
    public static (double CatchPct, double BitePct)? Forecast(World world, PoolId id, DenWay way)
    {
        if (Pools.Def(world, id) is not SmallGameDen den) return null;
        double home = Filling(world, id) || Denning(world, id.Tile, den) is not { Count: > 0 } ? 0 : OccupiedPct * SmallGame.StockPct(world, id.Tile);
        return way == DenWay.Smoke ? (home, 0) : (home * GrabPct, home * (1 - GrabPct));
    }

    static Refusal? Refusal(World world, RaidDen r)
    {
        var agent = world.Agent(r.Who);
        var pools = Pools.At(world, agent.Tile);
        var id = new PoolId(agent.Tile, r.Pool);
        if (r.Pool < 0 || r.Pool >= pools.Count || pools[r.Pool] is not SmallGameDen || !Pools.Knows(world, agent.Id, id)) return new("no den here");
        if (!Fauna.HasHands(agent)) return new("no hands to reach in with");
        if (SmallGame.GroundAt(world, agent.Tile) == null) return new(SmallGame.NoneHere);
        if (Crippled.Refusal(world, agent, Faculty.Dexterity) is { } crippled) return crippled;
        return r.Way == DenWay.Smoke && !Fire.HoldsLitTorch(world, agent.Id) ? new(NeedsATorch, new MissingState(Lack.Light)) : null;
    }

    /// Settled on the raid's last minute, so one cut short takes nothing and leaves the den as it was.
    static StopReason? Minute(World world, Agent agent, RaidDen r, int minutesLeft, List<WorldEvent> events)
    {
        if (r.Way == DenWay.Smoke && !Fire.HoldsLitTorch(world, agent.Id)) return TorchOut;
        if (minutesLeft > 1) return null;
        var id = new PoolId(agent.Tile, r.Pool);
        var home = Home(world, id);
        Pools.StateFor(world, id, () => new DenState()).RaidedMinute = world.Minute;
        if (home is not var (species, ground)) return Empty;
        var rng = world.Rng("den", agent.Id);
        if (r.Way == DenWay.Reach && rng.NextDouble() >= GrabPct)
        {
            var bite = new DamageInfo(BiteAmount, DamageType.Pierce, BodyTarget.AnyArm, By: new Cause(null, $"a {Names.Lower(Names.Of(species))} in a den"));
            return Body.Injure(world, agent, agent.Tile, bite, events) ?? Bitten;
        }
        SmallGame.Take(world, agent.Tile, ground);
        var carcass = Combat.LeaveCarcass(world, agent.Tile, species, SpeciesTable.NewBody(species, rng), new Cause(agent.Id, Cause.Describe(world, agent.Id)));
        events.Add(new SmallGameTaken(world.Minute, agent.Id, agent.Tile, species, carcass.Id));
        return SmallGame.Caught;
    }

    /// Who is home: one draw for each time the den fills, so raiding again cannot draw again, against the stock as it is now.
    static (Species, SmallGameMix)? Home(World world, PoolId id)
    {
        if (Filling(world, id) || SmallGame.GroundAt(world, id.Tile) is not { } ground) return null;
        var denning = Denning(world, id.Tile, (SmallGameDen)Pools.Def(world, id))!;
        if (denning.Count == 0) return null;
        long since = (Pools.StateOf(world, id) as DenState)?.RaidedMinute ?? 0;
        var rng = Rng.ForSystem(world.Seed, $"den {TileIdConverter.Format(id.Tile)} {id.Index} {since}");
        if (rng.NextDouble() >= OccupiedPct * SmallGame.StockPct(world, id.Tile)) return null;
        double pick = rng.NextDouble() * denning.Sum(a => a.Weight);
        foreach (var a in denning)
            if ((pick -= a.Weight) < 0) return (a.Animal, ground);
        return (denning[^1].Animal, ground);
    }

    static bool Filling(World world, PoolId id) =>
        Pools.StateOf(world, id) is DenState s && world.Minute - s.RaidedMinute < RefillHours * 60;

    /// The tile's small game of the kinds that den, with their weights in its mix.
    static List<SmallGameEntry>? Denning(World world, TileId tile, SmallGameDen den) =>
        SmallGame.GroundAt(world, tile) is { } ground ? [.. ground.Animals.Where(a => den.Animals.Contains(a.Animal))] : null;
}

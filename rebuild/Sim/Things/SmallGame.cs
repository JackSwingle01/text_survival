namespace Survival;

/// How far a tile's small game has been taken down (0 untouched, 1 none left) as of Minute; it regrows from there (SmallGame).
public readonly record struct SmallGameStock(double TakenLevel, long Minute);

/// Small game (GLOSSARY): ambient prey on the land, read from the ground's density and mix, the share of each kind about,
/// and how far every taker has drawn the tile's one stock down. It is a carcass only once taken.
public static class SmallGame
{
    public readonly record struct Forecast(double CatchPct, double Kcal);

    public const string NoneHere = "no small game here";

    // D: the animals a tile of density 1 holds (each taken lowers the stock by its share); a throw from close at what
    // breaks cover; the empty hand's snatch, the hit's floor; the spread of a tile's draw around its terrain's density.
    const double AnimalsAtDensityOne = 30, ThrowDistanceM = 3, EmptyHandedHitPct = 0.02, DensitySpreadPct = 0.3;
    /// April 1 to August 31: the stock regrows only in the breeding season, at forage's rate.
    const int BreedingStartDay = 91, BreedingEndDay = 243;
    /// Tuned by eye: encounters a minute at density 1, the stock full and every animal about.
    const double EncountersPerMinute = 0.17;

    public static readonly StopReason Caught = StopReason.Finished("caught"), NoneHereStop = StopReason.Interrupted(NoneHere);

    internal static readonly ActivityDef[] Activities =
    [
        new ActivityDef<HuntSmallGame>("huntsmallgame")
        {
            Refuse = Refusal,
            Minute = Minute,
            Holds = Hold.Walking,
            Chunking = Chunking.InChunks,
            Page = _ => "huntsmallgame",
            Offer = (world, agent, _, v) => v with
            {
                Durations = Verbs.ForageDurations,
                Odds = new Odds("Catch", HuntForecast(world, agent, v.Minutes).CatchPct, []),
            },
        },
    ];

    /// A named place's small game, or its terrain's drawn around for the tile; none on water, walls and underground.
    public static SmallGameMix? GroundAt(World world, TileId tile)
    {
        var m = Map.Of(world);
        if (!m.InBounds(tile)) return null;
        if (Map.SiteFeatures(world.Seed, m, tile).OfType<SiteSmallGame>().FirstOrDefault() is { } site) return new SmallGameMix(site.Density, site.Animals);
        if (m.CaveAt(tile) != Cave.None || m.TerrainAt(tile).Row().SmallGame is not { } mix) return null;
        var rng = Rng.ForSystem(world.Seed, $"small game {TileIdConverter.Format(tile)}");
        return new SmallGameMix(mix.Density * Math.Clamp(Pools.Normal(rng, 1, DensitySpreadPct), 1 - 2 * DensitySpreadPct, 1 + 2 * DensitySpreadPct), mix.Animals);
    }

    /// 0-1: what is left of the tile's small game, every taker's draw counted and the breeding season's regrowth.
    public static double StockPct(World world, TileId tile) => 1 - TakenLevel(world, tile, world.Minute);

    static double TakenLevel(World world, TileId tile, long minute) =>
        world.Tiles.GetValueOrDefault(tile)?.SmallGame is { } s ? Regrown(s, minute) : 0;

    static double Regrown(SmallGameStock s, long minute) =>
        Math.Max(0, s.TakenLevel - BreedingMinutes(s.Minute, minute) / 60.0 / Pools.ForageRespawnHours);

    static long BreedingMinutes(long from, long to)
    {
        long total = 0;
        for (long m = from; m < to;)
        {
            long end = Math.Min(to, m - Weather.MinuteOfDay(m) + 1440);
            if (Weather.DayOfYear(m) is >= BreedingStartDay and <= BreedingEndDay) total += end - m;
            m = end;
        }
        return total;
    }

    public static void Take(World world, TileId tile, SmallGameMix ground)
    {
        double level = Math.Min(1, TakenLevel(world, tile, world.Minute) + 1 / (AnimalsAtDensityOne * ground.Density));
        if (!world.Tiles.TryGetValue(tile, out var state)) world.Tiles[tile] = state = new TileState();
        state.SmallGame = new SmallGameStock(level, world.Minute);
    }

    /// Drops a stock grown back to full, so the save holds only what differs (Tracks.Sweep, hourly).
    internal static void DropRegrown(World world, TileState tile)
    {
        if (tile.SmallGame is { } s && Regrown(s, world.Minute) <= 0) tile.SmallGame = null;
    }

    static Refusal? Refusal(World world, HuntSmallGame h)
    {
        var hunter = world.Agent(h.Who);
        if (GroundAt(world, hunter.Tile) == null) return new(NoneHere);
        if (Crippled.Refusal(world, hunter, Faculty.Speed, Faculty.Perception) is { } crippled) return crippled;
        return Work.TooDarkToWork(world, hunter) ? Work.Dark : null;
    }

    static StopReason? Minute(World world, Agent hunter, Doing d, List<WorldEvent> events)
    {
        if (GroundAt(world, hunter.Tile) is not { } ground) return NoneHereStop;
        double hunterPct = HunterPct(world, hunter);
        var rates = Rates(world, ground, StockPct(world, hunter.Tile), world.Minute, s => hunterPct * HitPct(hunter, s));
        if (Roll(world, hunter.Tile, ground, rates, world.Rng("smallgame", hunter.Id), new Cause(hunter.Id, Cause.Describe(world, hunter.Id))) is { } carcass)
        {
            events.Add(new SmallGameTaken(world.Minute, hunter.Id, hunter.Tile, Enum.Parse<Species>(carcass.Animal), carcass.Id));
            return Caught;
        }
        if (Crippled.Refusal(world, hunter, Faculty.Speed, Faculty.Perception) is { } crippled) return StopReason.Interrupted(crippled.Reason);
        return Work.TooDarkToWork(world, hunter) ? Work.TooDarkStop : null;
    }

    /// Each kind's hazard a minute of being taken: encounters with it, times the taker's chance at it (a hunter's hit, a snare's take).
    internal static (Species Species, double PerMinute)[] Rates(World world, SmallGameMix ground, double stockPct, long minute, Func<Species, double> takePct)
    {
        double weights = ground.Animals.Sum(a => a.Weight);
        return [.. ground.Animals.Select(a => (a.Animal, EncountersPerMinute * ground.Density * stockPct * a.Weight / weights
            * Fauna.ActivityPct(world, a.Animal, minute) * takePct(a.Animal)))];
    }

    /// A minute's roll: a kind drawn by its rate (never one at 0) is taken, its whole carcass left and the stock lowered.
    internal static Carcass? Roll(World world, TileId tile, SmallGameMix ground, (Species Species, double PerMinute)[] rates, Rng rng, Cause cause)
    {
        double sum = rates.Sum(r => r.PerMinute);
        if (rng.NextDouble() >= 1 - Math.Exp(-sum)) return null;
        double pick = rng.NextDouble() * sum;
        var takeable = rates.Where(r => r.PerMinute > 0).ToArray();
        int drawn = 0;
        while (drawn < takeable.Length - 1 && (pick -= takeable[drawn].PerMinute) >= 0) drawn++;
        var species = takeable[drawn].Species;
        Take(world, tile, ground);
        return Combat.LeaveCarcass(world, tile, species, SpeciesTable.NewBody(species, rng), cause);
    }

    static double HunterPct(World world, Agent hunter) =>
        Math.Min(1, Body.Perception(hunter.Body, Fire.AbilityContextFor(world, hunter))) * Body.Share(hunter.Body, hunter.Species, Faculty.Speed);

    /// The best throw carried at the quarry (the thrown-weapon rule, its size term unclamped), floored at the empty hand.
    public static double HitPct(Agent hunter, Species quarry)
    {
        double kg = SpeciesTable.Of(quarry).WeightKg, best = EmptyHandedHitPct;
        if (Items.PackOf(hunter) is not { } pack) return best;
        foreach (var g in pack.Gear)
            if (Items.Def(g).Weapon?.Thrown is { } t && Items.Works(g)) best = Math.Max(best, Throw(t, kg));
        if (Items.Have(pack, Resource.Stone) > 0) best = Math.Max(best, Throw(Combat.Stone.Thrown!, kg));
        return best;
    }

    static double Throw(ThrownWeapon t, double kg) => Combat.ThrownOdds(ThrowDistanceM, t.RangeM, t.Accuracy, kg).RawPct;

    /// A forecast: a hunt of so many minutes here, stopping at dark.
    public static Forecast HuntForecast(World world, Agent hunter, int minutes) =>
        ForecastFrom(world, hunter, hunter.Tile, Math.Min(minutes, Work.MinutesUntilTooDark(world, hunter)), 0);

    static Forecast ForecastFrom(World world, Agent hunter, TileId tile, int minutes, int startInMinutes)
    {
        if (GroundAt(world, tile) is not { } ground) return default;
        long start = world.Minute + startInMinutes;
        double stockPct = 1 - TakenLevel(world, tile, start), hunterPct = HunterPct(world, hunter), going = 1, kcal = 0;
        for (int i = 0; i < minutes; i++)
        {
            var rates = Rates(world, ground, stockPct, start + i, s => hunterPct * HitPct(hunter, s));
            double sum = rates.Sum(r => r.PerMinute);
            if (sum <= 0) continue;
            double caught = going * (1 - Math.Exp(-sum));
            kcal += caught * rates.Sum(r => r.PerMinute / sum * Carcasses.MeatKcalOf(r.Species));
            going -= caught;
        }
        return new Forecast(1 - going, kcal);
    }
}

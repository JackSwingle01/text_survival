namespace Survival;

/// How far a tile's small game has been taken down (0 untouched, 1 none left) as of Minute; it regrows from there (SmallGame).
public readonly record struct SmallGameStock(double TakenLevel, long Minute);

/// A tile's small game as a person last hunted it: its density times the stock left, read on forage's tiers (Pools.QualityWord).
public readonly record struct SmallGameSeen(double Density, long Minute);

/// Small game (GLOSSARY): ambient prey read from the ground's density and mix, drawn down by every taker; a carcass once taken.
public static class SmallGame
{
    public readonly record struct Forecast(double CatchPct, double Kcal, double ButcherMinutes);

    public const string NoneHere = "no small game here";

    // D: the animals a tile of density 1 holds (each taken lowers the stock by its share); a throw from close at what
    // breaks cover; a hand's snatch; the spread of a tile's draw around its density; a pounce at quarry its match.
    const double AnimalsAtDensityOne = 30, ThrowDistanceM = 3, EmptyHandedHitPct = 0.02, DensitySpreadPct = 0.3, PounceHitPct = 0.2;
    /// April 1 to August 31: the stock regrows only in the breeding season, at forage's rate.
    const int BreedingStartDay = 91, BreedingEndDay = 243;
    /// Tuned by eye: encounters a minute at density 1, the stock full and every animal about.
    const double EncountersPerMinute = 0.17;

    public static Faculty[] HuntNeeds => [Faculty.Speed, Faculty.Perception];

    public static readonly StopReason Caught = StopReason.Finished("caught"), NoneHereStop = StopReason.Stopped(NoneHere);

    internal static readonly ActivityDef[] Activities =
    [
        new ActivityDef<HuntSmallGame>("huntsmallgame")
        {
            Refuse = Refusal,
            Minute = Minute,
            Holds = Hold.Hunting,
            Chunking = Chunking.InChunks,
            Page = _ => "huntsmallgame",
            Offer = (world, agent, _, v) => v with
            {
                Durations = Verbs.ForageDurations,
                Odds = new Odds("Catch", HuntForecast(world, agent, v.Minutes).CatchPct, []),
            },
        },
    ];

    /// The tile's small game: the ground's (BaseAt), richer by each small-game hotspot hidden there, found or not.
    public static SmallGameMix? GroundAt(World world, TileId tile)
    {
        if (!world.SmallGameCache.TryGetValue(tile, out var known)) world.SmallGameCache[tile] = known = BaseAt(world.Seed, Map.Of(world), tile);
        if (known is not { } ground) return null;
        double factor = Pools.At(world, tile).OfType<SmallGameFind>().Aggregate(1.0, (f, find) => f * find.DensityFactor);
        return factor == 1 ? ground : ground with { Density = ground.Density * factor };
    }

    /// A named place's small game, or its terrain's drawn around for the tile; none on water, walls and underground.
    public static SmallGameMix? BaseAt(int seed, GeneratedMap m, TileId tile)
    {
        if (!m.InBounds(tile)) return null;
        if (Map.SiteFeatures(seed, m, tile).OfType<SiteSmallGame>().FirstOrDefault() is { } site) return new SmallGameMix(site.Density, site.Animals);
        if (m.CaveAt(tile) != Cave.None || m.TerrainAt(tile).Row().SmallGame is not { } mix) return null;
        var rng = Rng.ForSystem(seed, $"small game {TileIdConverter.Format(tile)}");
        return new SmallGameMix(mix.Density * Math.Clamp(Pools.Normal(rng, 1, DensitySpreadPct), 1 - 2 * DensitySpreadPct, 1 + 2 * DensitySpreadPct), mix.Animals);
    }

    /// 0-1: what is left of the tile's small game, every taker's draw counted and the breeding season's regrowth.
    public static double StockPct(World world, TileId tile) => 1 - TakenLevel(world, tile, world.Minute);

    static double TakenLevel(World world, TileId tile, long minute) =>
        world.Tiles.GetValueOrDefault(tile)?.SmallGame is { } s ? Regrown(s, minute) : 0;

    static double Regrown(SmallGameStock s, long minute) =>
        Math.Max(0, s.TakenLevel - BreedingMinutes(s.Minute, minute) / 60.0 / Pools.ForageRespawnHours);

    static long BreedingMinutes(long from, long to) => Weather.MinutesOnDays(from, to, day => day is >= BreedingStartDay and <= BreedingEndDay);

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
        if (Crippled.Refusal(world, hunter, HuntNeeds) is { } crippled) return crippled;
        return Work.TooDarkToWork(world, hunter) ? Work.Dark : null;
    }

    static StopReason? Minute(World world, Agent hunter, Doing d, List<WorldEvent> events)
    {
        if (GroundAt(world, hunter.Tile) is not { } ground) return NoneHereStop;
        double hunterPct = HunterPct(hunter, Fire.AbilityContextFor(world, hunter));
        var rates = Rates(world, ground, StockPct(world, hunter.Tile), world.Minute, s => hunterPct * HitPct(hunter, s));
        if (Roll(world, hunter.Tile, ground, rates, world.Rng("smallgame", hunter.Id), new Cause(hunter.Id, Cause.Describe(world, hunter.Id))) is { } carcass)
        {
            events.Add(new SmallGameTaken(world.Minute, hunter.Id, hunter.Tile, Enum.Parse<Species>(carcass.Animal), carcass.Id));
            Learn(world, hunter, ground);
            return Caught;
        }
        Learn(world, hunter, ground);
        if (Crippled.Refusal(world, hunter, HuntNeeds) is { } crippled) return StopReason.Stopped(crippled.Reason);
        return Work.TooDarkToWork(world, hunter) ? Work.TooDarkStop : null;
    }

    static void Learn(World world, Agent hunter, SmallGameMix ground)
    {
        if (hunter.Mind.Memory is not Memory memory) return;
        if (!memory.Places.TryGetValue(hunter.Tile, out var place)) memory.Places[hunter.Tile] = place = new TileMemory { SeenMinute = world.Minute };
        place.SmallGame = new SmallGameSeen(ground.Density * StockPct(world, hunter.Tile), world.Minute);
    }

    /// Each kind's hazard a minute of being taken: encounters with it, times the taker's chance at it (a hunter's hit, a snare's take).
    internal static (Species Species, double PerMinute)[] Rates(World world, SmallGameMix ground, double stockPct, long minute, Func<Species, double> takePct)
    {
        double weights = 0;
        for (int i = 0; i < ground.Animals.Count; i++) weights += ground.Animals[i].Weight;
        var rates = new (Species, double)[ground.Animals.Count];
        for (int i = 0; i < rates.Length; i++)
        {
            var a = ground.Animals[i];
            rates[i] = (a.Animal, EncountersPerMinute * ground.Density * stockPct * a.Weight / weights * Fauna.ActivityPct(world, a.Animal, minute) * takePct(a.Animal));
        }
        return rates;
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
        return Catch(world, tile, ground, takeable[drawn].Species, rng, cause);
    }

    /// One of the tile's small game taken: its whole carcass left and the stock lowered by one animal.
    internal static Carcass Catch(World world, TileId tile, SmallGameMix ground, Species species, Rng rng, Cause cause)
    {
        Take(world, tile, ground);
        return Combat.LeaveCarcass(world, tile, species, SpeciesTable.NewBody(species, rng), cause);
    }

    static double HunterPct(Agent hunter, AbilityContext seeing) =>
        Math.Min(1, Body.Perception(hunter.Body, seeing)) * Body.Share(hunter.Body, hunter.Species, Faculty.Speed);

    /// The best of its pounce, a hand's snatch, and a throw carried (the thrown-weapon rule, its size term unclamped).
    public static double HitPct(Agent hunter, Species quarry)
    {
        double kg = SpeciesTable.Of(quarry).WeightKg;
        double best = Math.Max(PouncePct(hunter, quarry), SpeciesTable.Of(hunter.Species).Abilities.HasFlag(Ability.Hands) ? EmptyHandedHitPct : 0);
        if (Items.PackOf(hunter) is not { } pack) return best;
        foreach (var g in pack.Gear)
            if (Items.Def(g).Weapon?.Thrown is { } t && Items.Works(g)) best = Math.Max(best, Throw(t, kg));
        if (Items.Have(pack, Resource.Stone) > 0) best = Math.Max(best, Throw(Combat.Stone.Thrown!, kg));
        return best;
    }

    /// Its speed against the quarry's, times their sizes (Combat.TargetSizeFactor); quarry heavier than it is held down too (mass ratio squared, D).
    static double PouncePct(Agent hunter, Species quarry)
    {
        var q = SpeciesTable.Of(quarry);
        double speed = Math.Min(1, SpeciesTable.Of(hunter.Species).Motion.TopSpeedMps / q.Motion.TopSpeedMps), kg = hunter.Body.WeightKg;
        double size = q.WeightKg <= kg ? Combat.TargetSizeFactor(q.WeightKg) / Combat.TargetSizeFactor(kg) : Math.Pow(kg / q.WeightKg, 2);
        return PounceHitPct * speed * size;
    }

    static double Throw(ThrownWeapon t, double kg) => Combat.ThrownOdds(ThrowDistanceM, t.RangeM, t.Accuracy, kg).RawPct;

    /// A forecast: the catches a minute a hunt here takes now, and a catch's meat on average.
    public static (double CatchesPerMinute, double KcalPerCatch) HuntRate(World world, Agent hunter)
    {
        if (GroundAt(world, hunter.Tile) is not { } ground) return default;
        double hunterPct = HunterPct(hunter, Fire.AbilityContextFor(world, hunter));
        var rates = Rates(world, ground, StockPct(world, hunter.Tile), world.Minute, s => hunterPct * HitPct(hunter, s));
        double sum = rates.Sum(r => r.PerMinute);
        return sum <= 0 ? default : (sum, KcalPerCatch(rates, sum));
    }

    static double KcalPerCatch((Species Species, double PerMinute)[] rates, double sum) =>
        rates.Sum(r => r.PerMinute / sum * Carcasses.MeatKcalOf(r.Species));

    /// A forecast: a hunt of so many minutes here, stopping at dark.
    public static Forecast HuntForecast(World world, Agent hunter, int minutes) =>
        ForecastFrom(world, hunter, hunter.Tile, Math.Min(minutes, Work.MinutesUntilTooDark(world, hunter)), 0, StockPct(world, hunter.Tile),
            Fire.AbilityContextFor(world, hunter));

    /// Elsewhere, starting in startInMinutes, by the light carried and the sky there.
    public static Forecast HuntForecastAt(World world, Agent hunter, TileId tile, int minutes, int startInMinutes)
    {
        long start = world.Minute + startInMinutes;
        var seeing = new AbilityContext(Items.EncumbrancePct(hunter), 1 - Weather.SeeingPct(Weather.SkyLightLevel(world, tile, start)));
        return ForecastFrom(world, hunter, tile, Math.Min(minutes, Work.MinutesUntilTooDarkAt(world, hunter, tile, startInMinutes)), startInMinutes,
            1 - TakenLevel(world, tile, start), seeing);
    }

    static Forecast ForecastFrom(World world, Agent hunter, TileId tile, int minutes, int startInMinutes, double stockPct, AbilityContext seeing)
    {
        if (minutes <= 0 || GroundAt(world, tile) is not { } ground) return default;
        long start = world.Minute + startInMinutes;
        double hunterPct = HunterPct(hunter, seeing), going = 1, kcal = 0, butcher = 0;
        var hit = ground.Animals.ToDictionary(a => a.Animal, a => hunterPct * HitPct(hunter, a.Animal));
        var meatKcal = ground.Animals.Select(a => Carcasses.MeatKcalOf(a.Animal)).ToArray();
        var butcherMinutes = ground.Animals.Select(a => (double)Carcasses.ButcherMinutesOf(a.Animal, ButcherMode.QuickStrip)).ToArray();
        for (int i = 0; i < minutes; i++)
        {
            var rates = Rates(world, ground, stockPct, start + i, s => hit[s]);
            double sum = 0;
            foreach (var (_, perMinute) in rates) sum += perMinute;
            if (sum <= 0) continue;
            double caught = going * (1 - Math.Exp(-sum));
            for (int k = 0; k < rates.Length; k++)
            {
                kcal += caught * rates[k].PerMinute / sum * meatKcal[k];
                butcher += caught * rates[k].PerMinute / sum * butcherMinutes[k];
            }
            going -= caught;
        }
        return new Forecast(1 - going, kcal, butcher);
    }
}

namespace Survival;

/// Renewal rates are a model, so they live in code beside the behaviours, not in content.
/// Season days are Weather.DayOfYear, inclusive. Over capacity the birth rate runs backwards (Thin).
/// CapacityPerScore: how many the map carries per unit of its score (ValleyScore). Arrival: null for what never comes in.
public sealed record RenewalRow(int SeasonStartDay, int SeasonEndDay, double BirthsPerHeadPerDay, double CapacityPerScore, ArrivalRow? Arrival);

public sealed record ArrivalRow(double ValleyPerScore, int MinMembers, int MaxMembers);

// Dens are authored sites (Content) that predators are put at; a megafauna herd killed off stays dead for the run.
public static class Population
{
    public const int SafeZoneTiles = 5;

    /// Predators are put this far apart: the ground around one is off-limits to the next.
    public const int SpacingTiles = 6;

    public static void Populate(World world)
    {
        var m = Map.Of(world);
        var rng = world.Rng("populate");
        var interior = InteriorTiles(m);
        var available = interior.Where(p => MapGen.Manhattan(p, m.Camp) > SafeZoneTiles).ToList();
        var preyLand = available.ToList();
        var wolfGround = new HashSet<TileId>();

        // Every Wolf Den has a pack, first, so a den may sit inside camp's safe zone.
        var wolfDens = SitesNamed(m, "wolf_den");
        for (int i = 0, packs = Math.Max(1 + rng.NextInt(2), wolfDens.Count); i < packs; i++)
        {
            bool den = i < wolfDens.Count;
            if (!den && available.Count == 0) break;
            var start = den ? wolfDens[i] : available[rng.NextInt(available.Count)];
            var ground = Reach(m, start, den ? Around(m, start, SpacingTiles) : available, SpacingTiles);
            if (ground.Count < 3) continue;
            Agents.SpawnGroup(world, Species.Wolf, start, 3 + rng.NextInt(6));
            wolfGround.UnionWith(ground);
            available.RemoveAll(ground.ToHashSet().Contains);
        }
        // Only the start is taken: bears overlap. Every Bear Cave holds one.
        var bearCaves = SitesNamed(m, "bear_cave");
        // A start boxed in is struck off and another drawn, so the valley still gets its bears.
        for (int i = 0, bears = Math.Max(3 + rng.NextInt(3), bearCaves.Count); i < bears;)
        {
            bool den = i < bearCaves.Count;
            if (!den && available.Count == 0) break;
            var start = den ? bearCaves[i] : available[rng.NextInt(available.Count)];
            if (Reach(m, start, den ? Around(m, start, SpacingTiles) : available, SpacingTiles).Count < 3)
            {
                if (den) i++; else available.Remove(start);
                continue;
            }
            i++;
            Agents.SpawnGroup(world, rng.NextDouble() < 0.5 ? Species.CaveBear : Species.Bear, start, 1);
            available.Remove(start);
        }
        for (int i = 0, herds = 2 + rng.NextInt(2); i < herds && preyLand.Count >= 8; i++)
        {
            var start = preyLand[rng.NextInt(preyLand.Count)];
            if (Reach(m, start, preyLand, SpacingTiles).Count >= 6) SpawnStart(world, preyLand, Species.Caribou, start, rng);
        }
        int large = 8 + rng.NextInt(8);
        for (int i = 0; i < large / 2 && preyLand.Count > 0; i++)
        {
            var start = preyLand[rng.NextInt(preyLand.Count)];
            if (Reach(m, start, preyLand, SpacingTiles).Count >= 3) SpawnStart(world, preyLand, Species.Megaloceros, start, rng);
        }
        for (int i = 0; i < large - large / 2 && preyLand.Count > 0; i++)
        {
            var start = preyLand[rng.NextInt(preyLand.Count)];
            if (Reach(m, start, preyLand, SpacingTiles).Count >= 3) SpawnStart(world, preyLand, Species.Bison, start, rng);
        }
        // Saber-tooths stay off the packs' ground.
        for (int i = 0, cats = 1 + rng.NextInt(2); i < cats && available.Count > 0; i++)
        {
            var valid = available.Where(p => !wolfGround.Contains(p)).ToList();
            if (valid.Count == 0) valid = available;
            var start = valid[rng.NextInt(valid.Count)];
            var ground = Reach(m, start, available, SpacingTiles);
            if (ground.Count < 4) continue;
            Agents.SpawnGroup(world, Species.SaberTooth, start, 1);
            available.RemoveAll(ground.ToHashSet().Contains);
        }
        // Hyenas start just outside a wolf pack's ground.
        var hyenaZone = available.Where(p => !wolfGround.Contains(p) && MapGen.Neighbors(p).Any(wolfGround.Contains)).ToList();
        if (hyenaZone.Count < 3) hyenaZone = available.ToList();
        // A start boxed in by the packs' ground and ravines is struck off and another drawn, so the valley still gets its packs.
        for (int i = 0, packs = 1 + rng.NextInt(2); i < packs && hyenaZone.Count > 0;)
        {
            var start = hyenaZone[rng.NextInt(hyenaZone.Count)];
            var ground = Reach(m, start, available, SpacingTiles);
            if (ground.Count < 3) { hyenaZone.Remove(start); continue; }
            i++;
            Agents.SpawnGroup(world, Species.Hyena, start, 3 + rng.NextInt(4));
            hyenaZone.RemoveAll(ground.ToHashSet().Contains);
        }
        if (SitesNamed(m, "bone_hollow") is [var hollow, ..]) Agents.SpawnGroup(world, Species.Mammoth, hollow, 8 + rng.NextInt(5));
        PopulateCaves(world, m, rng);
        PopulateOpportunists(world, m, interior);
    }

    static void SpawnStart(World world, List<TileId> preyLand, Species species, TileId start, Rng rng)
    {
        Agents.SpawnGroup(world, species, start, Members(RenewalOf(species)!.Arrival!, rng));
        preyLand.Remove(start);
    }

    static int Members(ArrivalRow arrival, Rng rng) => arrival.MinMembers + rng.NextInt(arrival.MaxMembers - arrival.MinMembers + 1);

    /// Ravens, then foxes: a group per ~1,500 open tiles, sized as one arriving, on their own stream so they move nothing else.
    static void PopulateOpportunists(World world, GeneratedMap m, List<TileId> interior)
    {
        var rng = world.Rng("populate carrion");
        foreach (var species in Enum.GetValues<Species>().Where(s => Fauna.BehaviorOf(s) == SpeciesBehavior.Opportunist).OrderBy(s => !Fauna.Flies(s)))
        {
            if (RenewalOf(species)?.Arrival is not ArrivalRow arrival) continue;
            for (int i = 0, groups = Math.Max(2, interior.Count / 1500); i < groups && interior.Count > 0; i++)
            {
                var start = interior[rng.NextInt(interior.Count)];
                int members = Members(arrival, rng);
                if (Reach(m, start, interior, SpacingTiles).Count >= 3) Agents.SpawnGroup(world, species, start, members);
            }
        }
    }

    static List<TileId> InteriorTiles(GeneratedMap m)
    {
        var interior = new List<TileId>();
        for (int x = 2; x < m.Width - 2; x++)
            for (int y = 2; y < m.Height - 2; y++)
            {
                var t = new TileId(x, y);
                if (m.TerrainAt(t).IsPassable() && m.CaveAt(t) == Cave.None && !m.OnPass(t)) interior.Add(t);
            }
        return interior;
    }

    static List<TileId> SitesNamed(GeneratedMap m, string id) =>
        [.. m.Sites.Where(s => s.Value.Id == id).Select(s => s.Key).OrderBy(t => t)];

    static List<TileId> Around(GeneratedMap m, TileId center, int radius)
    {
        var tiles = new List<TileId>();
        for (int dx = -radius; dx <= radius; dx++)
            for (int dy = -radius; dy <= radius; dy++)
            {
                var t = new TileId(center.X + dx, center.Y + dy);
                if (m.InBounds(t) && m.TerrainAt(t).IsPassable() && m.CaveAt(t) == Cave.None && !m.OnPass(t)) tiles.Add(t);
            }
        return tiles;
    }

    static void PopulateCaves(World world, GeneratedMap m, Rng rng)
    {
        var caves = new SortedDictionary<int, List<TileId>>();
        for (int x = 0; x < m.Width; x++)
            for (int y = 0; y < m.Height; y++)
            {
                var t = new TileId(x, y);
                if (m.CaveIdAt(t) is int id && m.CaveAt(t) != Cave.None)
                    (caves.TryGetValue(id, out var list) ? list : caves[id] = []).Add(t);
            }
        foreach (var (_, tiles) in caves)
        {
            var floors = tiles.Where(t => m.CaveAt(t) == Cave.Floor).ToList();
            if (floors.Count == 0) continue;
            double roll = rng.NextDouble();
            if (roll < 0.5) continue;
            var species = roll < 0.8 ? Species.CaveBear : Species.Hyena;
            var den = floors[rng.NextInt(floors.Count)];
            Agents.SpawnGroup(world, species, den, species == Species.CaveBear ? 1 : 2 + rng.NextInt(3));
        }
    }

    /// The allowed tiles within radius a walker reaches from the start, breadth first so no roll is spent: a penned start reaches few.
    static List<TileId> Reach(GeneratedMap m, TileId start, List<TileId> allowed, int radius)
    {
        var open = allowed.ToHashSet();
        var reached = new List<TileId> { start };
        var seen = new HashSet<TileId> { start };
        for (int i = 0; i < reached.Count; i++)
            foreach (var n in MapGen.Neighbors(reached[i]))
                if (open.Contains(n) && MapGen.Manhattan(n, start) <= radius && Map.Blocked(m, reached[i], n) == null && seen.Add(n)) reached.Add(n);
        return reached;
    }

    /// Judgments read off the curves of a simulated year, against finds an hour; each carries its diet's finds a kg.
    static RenewalRow? RenewalOf(Species s) => s switch
    {
        Species.Caribou => new(135, 190, 0.030, 0.0035 * CaribouFindsPerPasture, new(0.0035 * CaribouFindsPerPasture, 5, 15)),
        Species.Bison => new(130, 190, 0.020, 0.011 * BisonFindsPerPasture, new(0.0066 * BisonFindsPerPasture, 3, 8)),
        Species.Megaloceros => new(140, 190, 0.020, 0.0026 * MegalocerosFindsPerPasture, new(0.0014 * MegalocerosFindsPerPasture, 1, 3)),
        Species.Mammoth => new(120, 200, 0.004, 0.0019 * MammothFindsPerPasture, null),
        Species.Wolf => new(110, 150, 0.020, 1.0 / 2500, new(1.0 / 3500, 3, 8)),
        Species.Hyena => new(110, 170, 0.015, 1.0 / 1150, new(1.0 / 3200, 3, 6)),
        Species.Raven => new(100, 180, 0.020, 0.0057 * ForagerFindsPerKg, new(0.0040 * ForagerFindsPerKg, 3, 6)),
        Species.Fox => new(100, 150, 0.010, 0.0005 * ForagerFindsPerKg, new(0.0008 * ForagerFindsPerKg, 1, 2)),
        Species.Bear => new(100, 140, 0.004, 0.0009 * ForagerFindsPerKg, new(0.0012 * ForagerFindsPerKg, 1, 1)),
        Species.CaveBear => new(100, 140, 0.004, 0.0012 * ForagerFindsPerKg, null), // its den is a cave
        // A dead megafauna hunter stays dead and none arrive. People and small game have no renewal.
        Species.SaberTooth or Species.Human => null,
        _ when SpeciesTable.Of(s).IsSmallGame => null,
        _ => throw new InvalidOperationException($"{s} has no renewal row"),
    };

    /// At the valley's full deficit, a real day's chance: on the slow clock a game day rolls SlowClock.Factor of them.
    const double ArrivalsPerDay = 0.05;

    /// A renewal row's chance a head, on the slow clock; null for a species with no renewal.
    public static double? BirthsPerHeadPerGameDay(Species s) => RenewalOf(s) is { } row ? BirthsPerHeadPerGameDay(row) : null;

    static double BirthsPerHeadPerGameDay(RenewalRow row) => row.BirthsPerHeadPerDay * SlowClock.Factor;

    /// At midnight each animal rolls on its own stream against its species' capacity and count at midnight; one in a fight does not.
    public static void Renew(World world, List<WorldEvent> events)
    {
        if (Weather.MinuteOfDay(world.Minute) != 0) return;
        int day = Weather.DayOfYear(world.Minute);
        var capacities = new Dictionary<Species, double>();
        var counts = new Dictionary<Species, int>();
        foreach (var a in world.Agents.Values)
            if (SpeciesTable.Of(a.Species).IsAnimal && Sim.IsAlive(a)) counts[a.Species] = counts.GetValueOrDefault(a.Species) + 1;
        foreach (var animal in world.Agents.Values.Where(a => SpeciesTable.Of(a.Species).IsAnimal).ToList())
        {
            if (!world.Agents.ContainsKey(animal.Id) || Combat.EncounterOf(world, animal.Id) != null || RenewalOf(animal.Species) is not RenewalRow row) continue;
            var rng = world.Rng("renewal", animal.Id);
            if (!capacities.TryGetValue(animal.Species, out double capacity)) capacities[animal.Species] = capacity = Capacity(world, animal.Species);
            double current = counts.GetValueOrDefault(animal.Species);
            if (current > capacity && Thins(animal.Species))
            {
                Thin(world, animal, BirthsPerHeadPerGameDay(row) * (current - capacity) / current, rng, events);
                continue;
            }
            if (day < row.SeasonStartDay || day > row.SeasonEndDay || capacity <= 0) continue;
            double p = BirthsPerHeadPerGameDay(row) * Deficit(capacity, current);
            if (capacity - current >= 1 && rng.NextDouble() < p) Born(world, animal);
        }
        Arrive(world);
    }

    static double Deficit(double capacity, double current) => capacity <= 0 ? 0 : Math.Max(0, (capacity - current) / capacity);

    /// What lives on kills follows them down; the rest only stop giving birth when full.
    static bool Thins(Species s) => Fauna.BehaviorOf(s) is SpeciesBehavior.Pack or SpeciesBehavior.Scavenger or SpeciesBehavior.Opportunist;

    /// The birth rate run backwards, so a species falls toward capacity as fast as it would grow toward it.
    static void Thin(World world, Agent animal, double p, Rng rng, List<WorldEvent> events)
    {
        if (rng.NextDouble() < p) Lose(world, animal, events);
    }

    static void Lose(World world, Agent animal, List<WorldEvent> events)
    {
        var body = animal.Body;
        Combat.LeaveCarcass(world, animal.Tile, animal.Species, body, Body.Starvation);
        events.Add(new Killed(world.Minute, animal.Id, animal.Species, body.WeightKg, animal.Tile, By: null));
        Agents.Remove(world, animal.Id);
    }

    static void Born(World world, Agent mother)
    {
        var young = world.Agent(Agents.Spawn(world, mother.Species, mother.Tile, mother.Mind.Camp));
        Opinion.Inherit(world, mother, young);
    }

    /// Beyond the farthest anyone can see, so nobody sees a herd appear from nothing.
    public const int ArrivalClearanceTiles = Sight.MaxTiles;

    /// Species in order, each with chance ArrivalsPerDay x the valley's deficit; no more members than the valley has room for.
    static void Arrive(World world)
    {
        if (world.ValleyClosed) return;
        var rng = world.Rng("arrivals");
        foreach (var species in Enum.GetValues<Species>())
        {
            if (RenewalOf(species)?.Arrival is not ArrivalRow a) continue;
            double capacity = ValleyCapacity(world, species);
            double current = world.Agents.Values.Count(x => x.Species == species && Sim.IsAlive(x));
            if (rng.NextDouble() >= ArrivalsPerDay * SlowClock.Factor * Deficit(capacity, current)) continue;
            var land = ArrivalLand(world, species);
            if (land.Count == 0) continue;
            var start = land[rng.NextInt(land.Count)];
            // No more than either number allows: what draws them in, nor what the valley carries of them.
            double room = Math.Min(capacity, Capacity(world, species)) - current;
            int members = Math.Min(a.MinMembers + rng.NextInt(a.MaxMembers - a.MinMembers + 1), (int)Math.Floor(room));
            if (members < a.MinMembers || Reach(Map.Of(world), start, land, SpacingTiles).Count < 3) continue;
            Agents.SpawnGroup(world, species, start, members);
        }
    }

    static List<TileId> ArrivalLand(World world, Species species)
    {
        var people = world.Agents.Values.Where(a => Fauna.HasHands(a) && Sim.IsAlive(a)).Select(a => a.Tile).ToList();
        var dens = Fauna.IsPredator(species)
            ? world.Agents.Values.Where(a => a.Mind.Camp != null && Fauna.BehaviorOf(a.Species) == SpeciesBehavior.Pack && Sim.IsAlive(a))
                .Select(a => a.Mind.Camp!.Value).Distinct().ToList()
            : [];
        return [.. OpenLand(world).Where(t => dens.All(d => MapGen.Manhattan(d, t) > SpacingTiles) && people.All(p => MapGen.Manhattan(p, t) > ArrivalClearanceTiles))];
    }

    public static double ValleyCapacity(World world, Species species) =>
        RenewalOf(species)?.Arrival is ArrivalRow a ? ValleyScore(world, species) * a.ValleyPerScore : 0;

    /// Generation's forage, so cached and never saved; for a meat-eater the living prey now.
    static double ValleyScore(World world, Species species)
    {
        if (Fauna.DietOf(species) == Diet.Carnivore)
            return world.Agents.Values.Where(a => Fauna.IsQuarry(a.Species) && Sim.IsAlive(a)).Sum(a => a.Body.WeightKg);
        var cache = world.ValleyForageCache ??= [];
        if (!cache.TryGetValue(species, out double score)) cache[species] = score = OpenLand(world).Sum(t => ForageScore(world, t, species));
        return score;
    }

    /// Fixed at generation, so worked out once and never saved.
    internal static List<TileId> OpenLand(World world)
    {
        if (world.OpenLandCache is { } land) return land;
        var m = Map.Of(world);
        return world.OpenLandCache = [.. InteriorTiles(m).Where(t => MapGen.Manhattan(t, m.Camp) > SafeZoneTiles)];
    }

    public static bool IsMegafauna(Species s) => s is Species.Mammoth or Species.SaberTooth;

    /// How many of the species the map carries (RenewalOf's CapacityPerScore x ValleyScore): derived, never saved.
    public static double Capacity(World world, Species species) =>
        RenewalOf(species) is RenewalRow row ? ValleyScore(world, species) * row.CapacityPerScore : 0;

    /// Generation's food of what it eats, not today's: density times a herbivore's pasture, or an omnivore's kg an hour.
    public static double ForageScore(World world, TileId tile, Species species)
    {
        if (Fauna.ForageHere(world, tile) is not (_, ForagePool pool)) return 0;
        var eats = Fauna.Grazes(species);
        return eats.Sum(f => f.Field is Pasture p ? pool.Density * pool.Pasture[p] : 0)
            + pool.Items.Where(i => eats.Contains(i.Resource)).Sum(i => pool.Density * i.Abundance * (i.MinKg + i.MaxKg) / 2);
    }

    /// An omnivore's finds an hour over its kg an hour, on the tables the judgments were read on: within 0.3% on every map.
    const double ForagerFindsPerKg = 2.567;

    /// Its finds an hour before it grazed pasture, over its pasture: within 4% on every map, so a valley carries the herds it did.
    const double CaribouFindsPerPasture = 1.3385, BisonFindsPerPasture = 1.6129, MegalocerosFindsPerPasture = 2.7126, MammothFindsPerPasture = 2.6427;
}

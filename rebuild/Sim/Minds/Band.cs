namespace Survival;

/// GLOSSARY: Band. The people the player leads, from outside: the player is no agent in a band's world. Each is asked a job at
/// dawn, held until met; the day plays out by their own minds; the dusk report tells how far each has come.
public static class Band
{
    public const int People = 4;
    const double BandOpinion = 0.8;
    /// The autumn's first day: a band starts with one season to make ready for winter.
    public const int StartDayOfYear = 266;
    const int DuskMinutes = 60;
    const int GroundsReach = 12;

    /// A new band at the camp at first light on autumn's first day, the camp bare of shelter so a lean-to can go up.
    public static World Start(int seed)
    {
        var world = World.New(seed);
        Agents.Remove(world, AgentId.Player);
        var camp = Map.Of(world).Camp;
        Shelters.Remove(world, camp);
        long day = Weather.MinuteOn(StartDayOfYear);
        world.Minute = day - Weather.MinuteOfDay(day);
        world.Minute += Weather.MinutesUntilDaylight(world, world.Minute);
        world.PlayerBeganMinute = world.Minute;
        var ids = new List<AgentId>();
        while (ids.Count < People)
        {
            var id = Npc.Spawn(world, camp, camp);
            if (ids.Any(o => Names.Person(world, o) == Names.Person(world, id))) Agents.Remove(world, id);
            else ids.Add(id);
        }
        foreach (var id in ids)
        {
            foreach (var other in ids.Where(o => o != id)) Opinion.Set(world.Agent(id), world.Agent(other), BandOpinion);
            Memories.Glance(world, world.Agent(id));
        }
        return world;
    }

    /// Everyone the band has had, the dead included: a band's world has no player.
    public static IReadOnlyList<AgentId> Members(World world) =>
        [.. world.Agents.Values.Where(a => a.Species == Species.Human).Select(a => a.Id).Order()];

    /// Its takings for the band's camp, which is theirs too; null lets them go free.
    public static void Ask(World world, AgentId who, Goal? goal)
    {
        var person = world.Agent(who);
        if (!Sim.IsAlive(person)) throw new InvalidOperationException($"{who} is dead and takes no job");
        var camp = Map.Of(world).Camp;
        person.Mind.Camp = camp;
        if (goal is { } asked) AskedGoals.Ask(world, person, asked, camp);
        else AskedGoals.Release(person);
    }

    /// The day lived whole: Dawn, the world on to the report, Dusk, then the night lived through to first light.
    public static BandDay Day(World world, IReadOnlyDictionary<AgentId, Goal?> asks)
    {
        var dawn = Dawn(world, asks);
        var day = Dusk(world, dawn, Sim.Advance(world, (int)(dawn.ReportMinute - world.Minute)));
        return Night(world, day, Sim.Advance(world, (int)(FirstLight(world) - world.Minute)));
    }

    /// Asks each member named their job, or lets one named with no job go free; one not named holds theirs. The report is an hour past
    /// dark, when those walking home are in.
    public static BandDawn Dawn(World world, IReadOnlyDictionary<AgentId, Goal?> asks)
    {
        var living = Members(world).Where(m => Sim.IsAlive(world.Agent(m))).ToList();
        foreach (var who in living.Where(asks.ContainsKey)) Ask(world, who, asks[who]);
        return new BandDawn(world.Minute, living, Stores(world, Map.Of(world).Camp), world.Minute + Weather.MinutesUntilDark(world, world.Minute) + DuskMinutes,
            living.ToDictionary(m => m, m => Seen(world, world.Agent(m).Mind.Memory)), Grounds(world).Select(g => g.Terrain).ToHashSet(),
            living.Where(m => world.Agent(m).Mind.AskedGoal != null).ToDictionary(m => m, m => world.Agent(m).Mind.AskedGoal!.Value));
    }

    /// At the report's minute, with the day's events: what each told came to.
    public static BandDay Dusk(World world, BandDawn dawn, IReadOnlyList<WorldEvent> events)
    {
        if (world.Minute < dawn.ReportMinute) throw new InvalidOperationException($"The report is at minute {dawn.ReportMinute}, not {world.Minute}");
        var camp = Map.Of(world).Camp;
        return new BandDay(dawn.Began, [.. dawn.Living.Select(m => Told(world, m, camp, events, dawn.Asked.TryGetValue(m, out var asked) ? asked : null) with { Found = Found(world, world.Agent(m).Mind.Memory, dawn.Seen[m], dawn.Grounds) })],
            dawn.Before, Stores(world, camp));
    }

    /// The minute the night after a report ends: first light, at least a minute on.
    public static long FirstLight(World world) => world.Minute + Math.Max(1, Weather.MinutesUntilDaylight(world, world.Minute));

    /// At first light, with the night's events: who of those alive at the report died in it, and who lived it sleeping badly.
    public static BandDay Night(World world, BandDay day, IReadOnlyList<WorldEvent> night)
    {
        var camp = Map.Of(world).Camp;
        var awake = day.People.Where(p => p.DiedOf == null).Select(p => p.Who).ToList();
        return day with
        {
            Night = [.. awake.Where(m => !Sim.IsAlive(world.Agent(m))).Select(m => Told(world, m, camp, night, null))],
            SleptLightly = [.. awake.Where(m => Sim.IsAlive(world.Agent(m)) && (night.Any(e => e is SleptLightly s && s.Who == m) || SleepsLightly(world.Agent(m))))],
        };
    }

    static bool SleepsLightly(Agent person) => person.Doing?.Activity is Sleep && Body.Lonely(person.Body) > 0;

    static PersonDay Told(World world, AgentId who, TileId camp, IReadOnlyList<WorldEvent> events, Goal? atDawn)
    {
        var person = world.Agent(who);
        var met = events.OfType<GoalMet>().LastOrDefault(m => m.Who == who)?.Goal;
        var job = person.Mind.AskedGoal ?? met ?? atDawn;
        var brought = events.OfType<PutOnPile>().Where(p => p.Who == who && p.Tile == camp).Select(p => (p.Resource, p.Kg));
        return new PersonDay(who, job, job is not { } held || held != person.Mind.AskedGoal ? null : AskedGoals.Progress(world, person, held), Met: job != null && job == met,
            Sim.IsAlive(person) ? null : Body.CauseOfDeath(person.Body).What, person.Tile == camp, StoresOf(brought));
    }

    static IReadOnlySet<TileId> Seen(World world, IMemory memory)
    {
        var map = Map.Of(world);
        var seen = new HashSet<TileId>();
        for (int x = 0; x < map.Width; x++)
            for (int y = 0; y < map.Height; y++)
                if (memory.KnowsGround(new TileId(x, y))) seen.Add(new TileId(x, y));
        return seen;
    }

    /// Read off the tiles seen now and not at dawn: the band's own list of grounds, water, herds and hunters' sign there.
    static Finds Found(World world, IMemory memory, IReadOnlySet<TileId> seenAtDawn, IReadOnlySet<Terrain> groundsAtDawn)
    {
        var map = Map.Of(world);
        var fresh = Seen(world, memory).Where(t => !seenAtDawn.Contains(t)).OrderBy(t => MapGen.Chebyshev(t, map.Camp)).ThenBy(t => t).ToList();
        var freshSet = fresh.ToHashSet();
        var sighted = memory.Sightings.Select(s => s.Value).Where(s => freshSet.Contains(s.Tile)).ToList();
        var places = fresh.Select(t => memory.Place(world, t)).OfType<TileMemory>().ToList();
        return new Finds(
            [.. fresh.Where(t => IsGround(map, t) && !groundsAtDawn.Contains(map.TerrainAt(t))).GroupBy(map.TerrainAt).Select(g => (g.First(), g.Key))],
            fresh.Where(t => memory.OpenWater(world, t)).Cast<TileId?>().FirstOrDefault(),
            [.. sighted.Where(s => Fauna.IsPrey(s.Species)).Select(s => s.Species).Distinct().Order()],
            [.. places.SelectMany(p => p.Signs ?? []).Select(s => s.Prints?.Maker).OfType<Species>().Where(Fauna.IsPredator)
                .Concat(sighted.Where(s => s.Threat).Select(s => s.Species)).Distinct().Order()],
            places.Exists(p => p.Danger.HasFlag(Danger.Den)));
    }

    public static CampStores Stores(World world, TileId camp) =>
        StoresOf(Items.KgByResource(Items.PileAt(world, camp)).Select(k => (k.Key, k.Value)));

    static CampStores StoresOf(IEnumerable<(Resource Resource, double Kg)> kg)
    {
        var list = kg.ToList();
        return new(list.Where(k => IsFood(k.Resource)).Sum(k => k.Kg * Items.Resources[k.Resource].KcalPerKg),
            list.Where(k => Fire.IsFuel(k.Resource)).Sum(k => k.Kg), list.Where(k => k.Resource == Resource.Water).Sum(k => k.Kg));
    }

    static bool IsFood(Resource r) => Items.Resources[r].Category == ResourceCategory.Food;

    /// Of each kind of ground any member has seen, the tile nearest the camp: where a leader can send someone.
    public static IReadOnlyList<(TileId Tile, Terrain Terrain)> Grounds(World world)
    {
        var map = Map.Of(world);
        var camp = map.Camp;
        var memories = Members(world).Select(m => world.Agent(m).Mind.Memory).ToList();
        return [.. Enumerable.Range(-GroundsReach, 2 * GroundsReach + 1).SelectMany(dx => Enumerable.Range(-GroundsReach, 2 * GroundsReach + 1)
                .Select(dy => new TileId(camp.X + dx, camp.Y + dy)))
            .Where(t => IsGround(map, t) && memories.Any(m => m.KnowsGround(t)))
            .OrderBy(t => MapGen.Chebyshev(t, camp)).ThenBy(t => t)
            .GroupBy(map.TerrainAt).Select(g => (g.First(), g.Key))];
    }

    static bool IsGround(GeneratedMap map, TileId t) =>
        t != map.Camp && map.InBounds(t) && map.TerrainAt(t).IsPassable() && MapGen.Chebyshev(t, map.Camp) <= GroundsReach;
}

namespace Survival;

/// GLOSSARY: Band. The people the player leads, from outside: the player is no agent in a band's world. Each is set a duty at
/// dawn; the day plays out by their own minds; the dusk report tells what came of it.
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
        world.WeatherCache = null;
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

    public static void Assign(World world, AgentId who, Duty duty)
    {
        var person = world.Agent(who);
        if (!Sim.IsAlive(person)) throw new InvalidOperationException($"{who} is dead and takes no duty");
        if (!Fauna.HasHands(person)) throw new InvalidOperationException($"{who} has no hands to take a duty");
        person.Mind.Duty = duty with { Closed = null };
        person.Mind.Camp = Map.Of(world).Camp;
        person.Mind.Serving = true;
    }

    /// The day lived whole: Dawn, the world on to the report, Dusk, then the night lived through to first light.
    public static BandDay Day(World world, IReadOnlyDictionary<AgentId, Duty> duties)
    {
        var dawn = Dawn(world, duties);
        var day = Dusk(world, dawn, Sim.Advance(world, (int)(dawn.ReportMinute - world.Minute)));
        return Night(world, day, Sim.Advance(world, (int)(FirstLight(world) - world.Minute)));
    }

    /// Sets each member alive their duty, or none: free for the day. The report is an hour past dark, when those walking home are in.
    public static BandDawn Dawn(World world, IReadOnlyDictionary<AgentId, Duty> duties)
    {
        var living = Members(world).Where(m => Sim.IsAlive(world.Agent(m))).ToList();
        foreach (var who in living)
            if (duties.TryGetValue(who, out var duty)) Assign(world, who, duty);
            else world.Agent(who).Mind.Duty = null;
        return new BandDawn(world.Minute, living, Stores(world, Map.Of(world).Camp), world.Minute + Weather.MinutesUntilDark(world, world.Minute) + DuskMinutes);
    }

    /// At the report's minute, with the day's events: what each told came to.
    public static BandDay Dusk(World world, BandDawn dawn, IReadOnlyList<WorldEvent> events)
    {
        if (world.Minute < dawn.ReportMinute) throw new InvalidOperationException($"The report is at minute {dawn.ReportMinute}, not {world.Minute}");
        var camp = Map.Of(world).Camp;
        return new BandDay(dawn.Began, [.. dawn.Living.Select(m => Told(world, m, camp, events))], dawn.Before, Stores(world, camp));
    }

    /// The minute the night after a report ends: first light, at least a minute on.
    public static long FirstLight(World world) => world.Minute + Math.Max(1, Weather.MinutesUntilDaylight(world, world.Minute));

    /// At first light, with the night's events: who of those alive at the report died in it.
    public static BandDay Night(World world, BandDay day, IReadOnlyList<WorldEvent> night)
    {
        var camp = Map.Of(world).Camp;
        var awake = day.People.Where(p => p.DiedOf == null).Select(p => p.Who);
        return day with { Night = [.. awake.Where(m => !Sim.IsAlive(world.Agent(m))).Select(m => Told(world, m, camp, night))] };
    }

    static PersonDay Told(World world, AgentId who, TileId camp, IReadOnlyList<WorldEvent> events)
    {
        var person = world.Agent(who);
        var held = events.OfType<DutyHeld>().LastOrDefault(h => h.Who == who);
        var brought = events.OfType<PutOnPile>().Where(p => p.Who == who && p.Tile == camp).Select(p => (p.Resource, p.Kg));
        return new PersonDay(who, person.Mind.Duty, held?.Stat, Sim.IsAlive(person) ? null : Body.CauseOfDeath(person.Body).What, person.Tile == camp, StoresOf(brought));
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
        var memories = Members(world).Select(m => Memories.Of(world.Agent(m))).ToList();
        return [.. Enumerable.Range(-GroundsReach, 2 * GroundsReach + 1).SelectMany(dx => Enumerable.Range(-GroundsReach, 2 * GroundsReach + 1)
                .Select(dy => new TileId(camp.X + dx, camp.Y + dy)))
            .Where(t => t != camp && map.InBounds(t) && map.TerrainAt(t).IsPassable() && memories.Any(m => m.Place(world, t) != null))
            .OrderBy(t => Math.Max(Math.Abs(t.X - camp.X), Math.Abs(t.Y - camp.Y))).ThenBy(t => t)
            .GroupBy(map.TerrainAt).Select(g => (g.First(), g.Key))];
    }
}

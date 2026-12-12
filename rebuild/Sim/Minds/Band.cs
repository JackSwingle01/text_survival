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

    /// Every member not set a duty is free for the day; the report, of those alive at dawn, is an hour past dark, when those walking home are in.
    public static BandDay Day(World world, IReadOnlyDictionary<AgentId, Duty> duties)
    {
        var camp = Map.Of(world).Camp;
        var living = Members(world).Where(m => Sim.IsAlive(world.Agent(m))).ToList();
        foreach (var who in living)
            if (duties.TryGetValue(who, out var duty)) Assign(world, who, duty);
            else world.Agent(who).Mind.Duty = null;
        var (foodBefore, fuelBefore) = Stores(world, camp);
        long began = world.Minute;
        var events = Sim.Advance(world, Weather.MinutesUntilDark(world, world.Minute) + DuskMinutes);
        var (food, fuel) = Stores(world, camp);
        var day = new BandDay(began, [.. living.Select(m => Told(world, m, camp, events))], foodBefore, food, fuelBefore, fuel);
        var awake = day.People.Where(p => p.DiedOf == null).Select(p => p.Who).ToList();
        var night = Sim.Advance(world, Math.Max(1, Weather.MinutesUntilDaylight(world, world.Minute)));
        return day with { Night = [.. awake.Where(m => !Sim.IsAlive(world.Agent(m))).Select(m => Told(world, m, camp, night))] };
    }

    static PersonDay Told(World world, AgentId who, TileId camp, IReadOnlyList<WorldEvent> events)
    {
        var person = world.Agent(who);
        var held = events.OfType<DutyHeld>().LastOrDefault(h => h.Who == who);
        var brought = events.OfType<PutOnPile>().Where(p => p.Who == who && p.Tile == camp).ToList();
        return new PersonDay(who, person.Mind.Duty, held?.Stat, Sim.IsAlive(person) ? null : Body.CauseOfDeath(person.Body).What, person.Tile == camp,
            brought.Where(p => IsFood(p.Resource)).Sum(p => p.Kg * Items.Resources[p.Resource].KcalPerKg), brought.Where(p => Fire.IsFuel(p.Resource)).Sum(p => p.Kg));
    }

    public static (double FoodKcal, double FuelKg) Stores(World world, TileId camp)
    {
        var kg = Items.KgByResource(Items.PileAt(world, camp));
        return (kg.Where(k => IsFood(k.Key)).Sum(k => k.Value * Items.Resources[k.Key].KcalPerKg),
            kg.Where(k => Fire.IsFuel(k.Key)).Sum(k => k.Value));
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

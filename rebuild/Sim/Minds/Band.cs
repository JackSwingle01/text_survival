namespace Survival;

/// GLOSSARY: Band. The people the player leads, from outside: the player is no agent in a band's world. Each is set a duty at
/// dawn; the day plays out by their own minds; the dusk report tells what came of it.
public static class Band
{
    public const int People = 4;
    const double BandOpinion = 0.8;
    /// The autumn's first day: a band starts with one season to make ready for winter.
    public const int StartDayOfYear = 266;
    /// Past dark, for those walking home to arrive before the report.
    const int DuskMinutes = 60;

    /// A new band at the camp at first light on autumn's first day, the camp bare of shelter so a lean-to can go up.
    public static World Start(int seed)
    {
        var world = World.New(seed);
        Agents.Remove(world, AgentId.Player);
        var camp = Map.Of(world).Camp;
        world.Shelters.Remove(camp);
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

    /// Everyone the band has had, the dead included: a world with no player holds no one else with hands.
    public static IReadOnlyList<AgentId> Members(World world) =>
        [.. world.Agents.Values.Where(a => a.Species == Species.Human && !a.Mind.FromInput).Select(a => a.Id).Order()];

    public static void Assign(World world, AgentId who, Duty duty)
    {
        var person = world.Agent(who);
        if (!Sim.IsAlive(person)) throw new InvalidOperationException($"{who} is dead and takes no duty");
        if (!Fauna.HasHands(person)) throw new InvalidOperationException($"{who} has no hands to take a duty");
        person.Mind.Duty = duty with { Closed = null };
    }

    /// The duties set, every other living member free for the day: lives the day to an hour past dark, tells it, then
    /// lives the night to first light.
    public static BandDay Day(World world, IReadOnlyDictionary<AgentId, Duty> duties)
    {
        var camp = Map.Of(world).Camp;
        foreach (var who in Members(world).Where(m => Sim.IsAlive(world.Agent(m))))
            if (duties.TryGetValue(who, out var duty)) Assign(world, who, duty);
            else world.Agent(who).Mind.Duty = null;
        var (foodBefore, fuelBefore) = Stores(world, camp);
        long began = world.Minute;
        var events = Sim.Advance(world, Weather.MinutesUntilDark(world, world.Minute) + DuskMinutes);
        var (food, fuel) = Stores(world, camp);
        var day = new BandDay(began, world.Minute, [.. Members(world).Select(m => Told(world, m, camp, events))], foodBefore, food, fuelBefore, fuel);
        Sim.Advance(world, Math.Max(1, Weather.MinutesUntilDaylight(world, world.Minute)));
        return day;
    }

    static PersonDay Told(World world, AgentId who, TileId camp, IReadOnlyList<WorldEvent> events)
    {
        var person = world.Agent(who);
        var held = events.OfType<DutyHeld>().LastOrDefault(h => h.Who == who);
        return new PersonDay(who, person.Mind.Duty, held?.Stat, Sim.IsAlive(person), person.Tile == camp);
    }

    /// Food in kcal and fuel in kg on the camp's pile.
    public static (double FoodKcal, double FuelKg) Stores(World world, TileId camp)
    {
        var kg = Items.KgByResource(Items.PileAt(world, camp));
        return (kg.Where(k => Items.Resources[k.Key].Category == ResourceCategory.Food).Sum(k => k.Value * Items.Resources[k.Key].KcalPerKg),
            kg.Where(k => Fire.IsFuel(k.Key)).Sum(k => k.Value));
    }

    /// Of each kind of ground any member has seen, the tile nearest the camp: where a leader can send someone.
    public static IReadOnlyList<(TileId Tile, Terrain Terrain)> Grounds(World world)
    {
        var map = Map.Of(world);
        var camp = map.Camp;
        return [.. Members(world).SelectMany(m => Memory.Of(world.Agent(m)).Places.Keys).Distinct()
            .Where(t => t != camp && map.TerrainAt(t).IsPassable())
            .OrderBy(t => Math.Max(Math.Abs(t.X - camp.X), Math.Abs(t.Y - camp.Y))).ThenBy(t => t)
            .GroupBy(map.TerrainAt).Select(g => (g.First(), g.Key))];
    }
}

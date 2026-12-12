namespace Survival;

/// Who an agent keeps with, where they are going, and its company stat: drained apart from them and filled beside them, read the same way by every mind.
public static class Company
{
    const int SenseTiles = 8;
    const double FillPctPerMinute = 1.0 / 60;
    /// Drained apart at this times its kind's cohesion to the fourth: a caribou alone at Need in about an
    /// hour and a half and a person in about a day is a ratio no rate linear in cohesion gives.
    const double DrainPctPerHourAtCohesionOne = 0.5;
    const double WakingsPerHourAlone = 1;

    public static readonly StopReason WokeAlone = StopReason.Stopped("woke, alone");

    public static bool KeepsWith(Agent me, Agent other) =>
        Travelling.Holds(me, other) || FormsHerds(me.Species) == FormsHerds(other.Species) && IsCompany(me, other);

    public static double DrainPctPerMinute(Species kind) => DrainPctPerHourAtCohesionOne / 60 * Math.Pow(SpeciesTable.Of(kind).Cohesion, 4);

    internal static StopReason? Live(World world, Agent agent, bool sleeping, List<WorldEvent> events)
    {
        if (agent.Members is not [var body] || !Body.IsAlive(body)) return null;
        double drain = DrainPctPerMinute(agent.Species);
        if (drain <= 0) return null;
        double fill = FillsAt(world, agent, agent.Tile);
        body.CompanyPct = fill > 0 ? Math.Min(1, body.CompanyPct + fill) : Math.Max(0, body.CompanyPct - drain);
        double lonely = Body.Lonely(body);
        if (!sleeping || lonely <= 0 || world.Rng("company", agent.Id).NextDouble() >= lonely * WakingsPerHourAlone / 60) return null;
        events.Add(new SleptBadly(world.Minute, agent.Id, agent.Tile));
        return WokeAlone;
    }

    public static List<Agent> CompanyNear(World world, Agent me) => Nearby.Within(world, me.Tile, SenseTiles).Where(k => KeepsWith(me, k)).ToList();

    public static TileId? Destination(Agent agent) => agent.Mind.Steps.Find(s => s.At != agent.Tile)?.At;

    public static TileId Headed(Agent agent) => Destination(agent) ?? (agent.Crossing is { } c ? Map.Step(agent.Tile, c.Dir) : agent.Tile);

    /// A minute's fill at the tile from any of its kind there, by how well it thinks of them: kin it knows fill it in about an hour.
    public static double FillsAt(World world, Agent me, TileId tile)
    {
        double? best = null;
        foreach (var k in Beside(world, me, tile, k => k.Species == me.Species && Sim.IsAlive(k) || KeepsWith(me, k)))
            best = Math.Max(best ?? double.NegativeInfinity, Opinion.Of(me, k));
        return best is double opinion ? FillPctPerMinute * Math.Clamp(opinion / Opinion.SeededOpinion, MinFillFactor, MaxFillFactor) : 0;
    }

    const double MinFillFactor = 0.25, MaxFillFactor = 1.5;

    /// Company on the tile, the 8 around it, or crossing onto one: a herd spread while it grazes is one; a crossing stands on its start.
    public static bool CompanyAt(World world, Agent me, TileId tile) => Beside(world, me, tile, k => KeepsWith(me, k)).Any();

    static IEnumerable<Agent> Beside(World world, Agent me, TileId tile, Func<Agent, bool> keeps)
    {
        for (int dx = -2; dx <= 2; dx++)
            for (int dy = -2; dy <= 2; dy++)
            {
                var standing = Nearby.At(world, new TileId(tile.X + dx, tile.Y + dy));
                for (int i = 0; i < standing.Count; i++)
                {
                    var k = standing[i];
                    if (k.Id == me.Id || !keeps(k)) continue;
                    var at = k.Crossing is { } c ? Map.Step(c.From, c.Dir) : k.Tile;
                    if (MapGen.Chebyshev(at, tile) <= 1) yield return k;
                }
            }
    }

    public static bool IsCompany(Agent me, Agent other) =>
        other.Id != me.Id && !Fauna.Flees(me, other) && Opinion.Of(me, other) >= SpeciesTable.Of(me.Species).CompanyLine && Sim.IsAlive(other);

    public static bool IsKin(Agent animal, Agent other) => FormsHerds(animal.Species) && FormsHerds(other.Species) && IsCompany(animal, other);

    /// People never form herds of their own (species.json): a person keeps company by agreement (Travelling).
    public static bool FormsHerds(Species s) => !Fauna.HasHands(s);

    /// Its herd: it, then its kin on its tile in id order, whether or not a fight holds them (Combat.Side leaves those out).
    public static List<Agent> HerdOf(World world, Agent animal)
    {
        var herd = new List<Agent> { animal };
        foreach (var other in Nearby.At(world, animal.Tile))
            if (other.Tile == animal.Tile && IsKin(animal, other)) herd.Add(other);
        return herd;
    }

    public static List<Agent> HerdOfKind(World world, Agent animal) => HerdOf(world, animal).FindAll(k => k.Species == animal.Species);

    /// The one rule for "one per herd": a group per herd and per person, each in id order (HerdOfKind).
    public static List<List<Agent>> GroupsAt(World world, TileId tile)
    {
        var groups = new List<List<Agent>>();
        var placed = new HashSet<AgentId>();
        foreach (var a in Nearby.At(world, tile))
        {
            if (placed.Contains(a.Id)) continue;
            var group = FormsHerds(a.Species) && Sim.IsAlive(a) ? HerdOfKind(world, a).Where(k => !placed.Contains(k.Id)).ToList() : [a];
            placed.UnionWith(group.Select(k => k.Id));
            groups.Add(group);
        }
        return groups;
    }
}

namespace Survival;

/// Who an agent keeps with, where they are going, and its company stat: drained apart from them and filled beside them, read the same way by every mind.
public static class Company
{
    const int SenseTiles = 8;
    /// Beside one it thinks of at the seeded opinion, about an hour from empty to full.
    static readonly double BaseFillPctPerMinute = 1.0 / 60 / Math.Sqrt(Opinion.SeededOpinion);
    /// Times cohesion to the fourth: a caribou alone at Need in 1.5 h and a person in a day is no linear ratio.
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

    public static TileId? Destination(Agent agent) => agent.Mind.Steps.Find(s => s.At != agent.Tile)?.At;

    public static TileId Headed(Agent agent) => Destination(agent) ?? (agent.Crossing is { } c ? Map.Step(agent.Tile, c.Dir) : agent.Tile);

    /// The root of what it thinks of each of its kind there, summed: many strangers or a few it thinks well of both add up.
    public static double FillsAt(World world, Agent me, TileId tile) => Fill(me, Beside(world, me, tile, FillsMe));

    public static double Fill(Agent me, List<Agent> beside)
    {
        double opinions = 0;
        foreach (var k in beside) opinions += Math.Max(0, Opinion.Of(me, k));
        return BaseFillPctPerMinute * Math.Sqrt(opinions);
    }

    public static bool FillsMe(Agent me, Agent k) => k.Species == me.Species && Sim.IsAlive(k) || KeepsWith(me, k);

    public static List<Agent> FillersNear(World world, Agent me) => Nearby.Within(world, me.Tile, SenseTiles).Where(k => k.Id != me.Id && FillsMe(me, k)).ToList();

    /// Company on the tile, the 8 around it, or crossing onto one: a herd spread while it grazes is one; a crossing stands on its start.
    public static bool CompanyAt(World world, Agent me, TileId tile) => Beside(world, me, tile, KeepsWith).Count > 0;

    static List<Agent> Beside(World world, Agent me, TileId tile, Func<Agent, Agent, bool> keeps)
    {
        var beside = new List<Agent>();
        for (int dx = -2; dx <= 2; dx++)
            for (int dy = -2; dy <= 2; dy++)
            {
                var standing = Nearby.At(world, new TileId(tile.X + dx, tile.Y + dy));
                for (int i = 0; i < standing.Count; i++)
                {
                    var k = standing[i];
                    if (k.Id == me.Id) continue;
                    var at = k.Crossing is { } c ? Map.Step(c.From, c.Dir) : k.Tile;
                    if (MapGen.Chebyshev(at, tile) <= 1 && keeps(me, k)) beside.Add(k);
                }
            }
        return beside;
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
            if (IsKinHere(animal, other)) herd.Add(other);
        return herd;
    }

    static bool IsKinHere(Agent animal, Agent other) => other.Tile == animal.Tile && IsKin(animal, other);

    public static List<Agent> HerdOfKind(World world, Agent animal) => HerdOf(world, animal).FindAll(k => k.Species == animal.Species);

    /// The one rule for "one per herd": a group per herd and per person, each in id order (HerdOfKind).
    /// Every look asks it of every tile with someone on it, so it builds each group in place: HerdOfKind, less those placed.
    public static List<List<Agent>> GroupsAt(World world, TileId tile)
    {
        var here = Nearby.At(world, tile);
        var groups = new List<List<Agent>>(here.Count);
        HashSet<AgentId>? placed = here.Count > 1 ? [] : null;
        foreach (var a in here)
        {
            if (placed?.Contains(a.Id) == true) continue;
            var group = new List<Agent> { a };
            if (FormsHerds(a.Species) && Sim.IsAlive(a))
                foreach (var k in here)
                    if (IsKinHere(a, k) && k.Species == a.Species && placed?.Contains(k.Id) != true) group.Add(k);
            if (placed != null)
                foreach (var k in group) placed.Add(k.Id);
            groups.Add(group);
        }
        return groups;
    }
}

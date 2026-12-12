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

    /// An agreed companion setting out drops it to Need at once, so it follows that minute rather than an hour later.
    internal static StopReason? Live(World world, Agent agent, bool sleeping, List<WorldEvent> events)
    {
        if (agent.Members is not [var body] || !Body.IsAlive(body)) return null;
        double drain = DrainPctPerMinute(agent.Species);
        if (drain <= 0 && agent.Mind.TravellingWith == null) return null;
        var companions = agent.Mind.TravellingWith != null ? Travelling.Companions(world, agent) : [];
        bool with = companions.Count > 0 ? companions.Exists(c => c.Tile == agent.Tile && !CrossingOutOf(c, agent.Tile)) : CompanyAt(world, agent, agent.Tile);
        body.CompanyPct = with ? Math.Min(1, body.CompanyPct + FillPctPerMinute) : Math.Max(0, body.CompanyPct - drain);
        if (companions.Count > 0 && Leaving(world, agent) is { } lead && companions.Contains(lead))
            body.CompanyPct = Math.Min(body.CompanyPct, Math.BitDecrement(Priorities.CompanyNeedPct));
        double lonely = Body.Lonely(body);
        if (!sleeping || lonely <= 0 || world.Rng("company", agent.Id).NextDouble() >= lonely * WakingsPerHourAlone / 60) return null;
        events.Add(new SleptBadly(world.Minute, agent.Id, agent.Tile));
        return WokeAlone;
    }

    public static List<Agent> CompanyNear(World world, Agent me) => Nearby.Within(world, me.Tile, SenseTiles).Where(k => KeepsWith(me, k)).ToList();

    public static bool ComingOnto(Agent other, TileId tile) => other.Crossing is { } c && Map.Step(c.From, c.Dir) == tile && other.Tile == c.From;

    public static TileId? Destination(Agent agent) => agent.Mind.Steps.Find(s => s.At != agent.Tile)?.At;

    public static TileId Headed(Agent agent) => Destination(agent) ?? (agent.Crossing is { } c ? Map.Step(agent.Tile, c.Dir) : agent.Tile);

    /// Company leaving: one it keeps with setting out from its tile this minute or the last.
    public static Agent? Leaving(World world, Agent me) =>
        Following(world, me) is (_, var lead) && (lead.Crossing is { ElapsedMinutes: <= 1 } || lead.LastLeft?.Minute >= world.Minute - 1) ? lead : null;

    /// Run each decision by every agent with company, so counted, not listed; the first way in id order wins a tie. Company of another kind may go where it cannot.
    public static (Direction Way, Agent Lead)? Following(World world, Agent me)
    {
        Span<int> going = stackalloc int[4];
        (Direction Way, Agent Lead)? best = null;
        static void Count(Span<int> going, ref (Direction Way, Agent Lead)? best, Direction dir, Agent other)
        {
            if (++going[(int)dir] > (best is var (b, _) ? going[(int)b] : 0)) best = (dir, best is var (d, l) && d == dir ? l : other);
        }
        var here = Nearby.At(world, me.Tile);
        for (int i = 0; i < here.Count; i++)
        {
            var other = here[i];
            if (CrossingOutOf(other, me.Tile) && KeepsWith(me, other) && !Sim.Held(world, other.Id) && CanFollow(world, me, other.Crossing!.Dir))
                Count(going, ref best, other.Crossing!.Dir, other);
        }
        // Kin that just left (a flight ends within its own turn); those before it in id order see it a minute late.
        foreach (var n in MapGen.Neighbors(me.Tile))
            foreach (var other in Nearby.At(world, n))
            {
                if (other.LastLeft is { } left && left.From == me.Tile && left.Minute >= world.Minute - 1 && other.Tile == n
                    && KeepsWith(me, other) && !Sim.Held(world, other.Id) && CanFollow(world, me, left.Dir)) Count(going, ref best, left.Dir, other);
            }
        return best;
    }

    static bool CanFollow(World world, Agent me, Direction dir) => Traversal.Blocked(world, me, me.Tile, Map.Step(me.Tile, dir)) == null;

    static bool CrossingOutOf(Agent me, TileId tile) => me.Crossing is { } c && c.From == tile && me.Tile == tile;

    /// Company on the tile, the 8 around it, or crossing onto one: a herd spread while it grazes is one; a crossing stands on its start.
    public static bool CompanyAt(World world, Agent me, TileId tile)
    {
        for (int dx = -2; dx <= 2; dx++)
            for (int dy = -2; dy <= 2; dy++)
            {
                var standing = Nearby.At(world, new TileId(tile.X + dx, tile.Y + dy));
                for (int i = 0; i < standing.Count; i++)
                {
                    var k = standing[i];
                    if (k.Id == me.Id || !KeepsWith(me, k)) continue;
                    var at = k.Crossing is { } c ? Map.Step(c.From, c.Dir) : k.Tile;
                    if (MapGen.Chebyshev(at, tile) <= 1) return true;
                }
            }
        return false;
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

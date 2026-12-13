namespace Survival;

/// Who an agent keeps with (those it agreed to travel with, and its kin by opinion) and where they are going, read the same way by every mind.
public static class Company
{
    const int SenseTiles = 8;

    public static bool KeepsWith(Agent me, Agent other) => Travelling.Holds(me, other) || Company.IsKin(me, other);

    public static List<Agent> CompanyNear(World world, Agent me) => Nearby.Within(world, me.Tile, SenseTiles).Where(k => KeepsWith(me, k)).ToList();

    public static bool ComingOnto(Agent other, TileId tile) => other.Crossing is { } c && Map.Step(c.From, c.Dir) == tile && other.Tile == c.From;

    public static TileId? Destination(Agent agent) => agent.Mind.Steps.Find(s => s.At != agent.Tile)?.At;

    public static TileId Headed(Agent agent) => Destination(agent) ?? (agent.Crossing is { } c ? Map.Step(agent.Tile, c.Dir) : agent.Tile);

    /// One it keeps with setting out from its tile this minute or the last: the interrupt (KinLeaving, Npc.StopsForCompany).
    public static Agent? SettingOut(World world, Agent me) =>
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
            if (Leaving(other, me.Tile) && KeepsWith(me, other) && !Sim.Held(world, other.Id) && CanFollow(world, me, other.Crossing!.Dir))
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

    static bool Leaving(Agent me, TileId tile) => me.Crossing is { } c && c.From == tile && me.Tile == tile;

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

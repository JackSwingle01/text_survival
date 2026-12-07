namespace Survival;

/// Who an agent keeps with, and where they are going: kin for an animal, those it travels with for a person (Travelling),
/// read the same way by every mind (PlanRunner.Follow) and by the planner's weighing of ground with company (KinAt).
public static class Company
{
    const int SenseTiles = 8;

    public static bool KeepsWith(Agent me, Agent other) => me.Mind is AnimalMind ? Fauna.IsKin(me, other) : Travelling.Holds(me, other);

    public static List<Agent> CompanyNear(World world, Agent me) => Nearby.Within(world, me.Tile, SenseTiles).Where(k => KeepsWith(me, k)).ToList();

    public static bool ComingOnto(Agent other, TileId tile) => other.Crossing is { } c && Map.Step(c.From, c.Dir) == tile && other.Tile == c.From;

    public static TileId? Destination(Agent agent) => agent.Mind switch
    {
        AnimalMind me => me.Pick?.At,
        NpcMind person => person.Steps.Find(s => s.At != agent.Tile)?.At,
        _ => null,
    };

    /// One it keeps with setting out from its tile this minute or the last: the interrupt (KinLeaving, Npc.StopsForCompany).
    public static Agent? SettingOut(World world, Agent me) =>
        Following(world, me) is (_, var lead) && (lead.Crossing is { ElapsedMinutes: <= 1 } || lead.LastLeft?.Minute >= world.Minute - 1) ? lead : null;

    /// Run every minute by every animal, so counted, not listed; the first way in id order wins a tie. Company of another kind may go where it cannot.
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
    public static bool KinAt(World world, Agent me, TileId tile)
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
                    if (Math.Abs(at.X - tile.X) <= 1 && Math.Abs(at.Y - tile.Y) <= 1) return true;
                }
            }
        return false;
    }
}

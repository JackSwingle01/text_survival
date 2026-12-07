namespace Survival;

/// What holds animals that each decide alone together as herds: decision record "Animals are individuals".
public static partial class Fauna
{
    const int KinSenseTiles = 8;
    const int KinLookEveryMinutes = 10;

    /// A stranger of its own kind is no company to it. The pack-only rules read this until they go (#293).
    public static bool ShunsStrangers(Species s) => SpeciesTable.Of(s).CompanyLine > Opinion.SameKindOpinion;

    public static bool Flees(Agent me, Agent other) =>
        me.Mind is HerdMind && IsPrey(me.Species) && (other.Mind is PersonMind || other.Mind is HerdMind && IsPredator(other.Species) && other.Species != me.Species);

    public static bool IsCompany(Agent me, Agent other) =>
        other.Id != me.Id && !Flees(me, other) && Opinion.Of(me, other) >= SpeciesTable.Of(me.Species).CompanyLine && Sim.IsAlive(other);

    public static bool IsKin(Agent animal, Agent other) => animal.Mind is HerdMind && other.Mind is HerdMind && IsCompany(animal, other);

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
            var group = a.Mind is HerdMind && Sim.IsAlive(a) ? HerdOfKind(world, a).Where(k => !placed.Contains(k.Id)).ToList() : [a];
            placed.UnionWith(group.Select(k => k.Id));
            groups.Add(group);
        }
        return groups;
    }

    static bool SideFoughtThisMinute(World world, Agent animal) =>
        Combat.Side(world, animal).Any(a => MindOf(a).LastEncounterMinute == world.Minute);

    /// Before its role's rules: kin leaving its tile take it with them (the interrupt); alone, it waits for kin
    /// coming to it or goes to the nearest it can make out. Feeding and hunting hold it.
    static (Activity, int)? Cohere(World world, Agent animal, HerdMind mind)
    {
        if (SpeciesTable.Of(animal.Species).Cohesion <= 0 || mind.Choice is Feed or Hunt or HuntSmallGame || !CanMove(animal)) return null;
        if (Following(world, animal) is { } follow) return (new Travel(animal.Id, Way(animal.Tile, follow.At)), UntilArrived);
        if (SideCount(world, animal) > 1 || world.Minute % KinLookEveryMinutes != 0) return null;
        var near = Nearby.Within(world, animal.Tile, KinSenseTiles).Where(k => IsKin(animal, k)).ToList();
        if (near.Count == 0) return null;
        if (near.Any(k => k.Crossing is { } c && Map.Step(c.From, c.Dir) == animal.Tile && k.Tile == c.From)) return Wait(animal);
        return TowardNearest(world, animal, near.Select(k => k.Tile).ToHashSet());
    }

    static bool WithKin(World world, Agent animal) => IsPrey(animal.Species) ? KinAt(world, animal, animal.Tile) : SideCount(world, animal) > 1;

    static int SideCount(World world, Agent animal)
    {
        int count = 1;
        var here = Nearby.At(world, animal.Tile);
        for (int i = 0; i < here.Count; i++)
            if (Combat.OnSide(world, animal, here[i])) count++;
        return count;
    }

    /// Kin leaving, as a one-tile Follow step made afresh each minute (never kept); counted, not listed, as every animal runs it each minute.
    static PlanStep? Following(World world, Agent animal)
    {
        Span<int> going = stackalloc int[4];
        (Direction Way, Agent Lead)? best = null;
        static void Count(Span<int> going, ref (Direction Way, Agent Lead)? best, Direction dir, Agent other)
        {
            if (++going[(int)dir] > (best is var (b, _) ? going[(int)b] : 0)) best = (dir, best is var (d, l) && d == dir ? l : other);
        }
        var here = Nearby.At(world, animal.Tile);
        for (int i = 0; i < here.Count; i++)
        {
            var other = here[i];
            if (Leaving(other, animal.Tile) && Combat.OnSide(world, animal, other) && CanFollow(world, animal, other.Crossing!.Dir))
                Count(going, ref best, other.Crossing!.Dir, other);
        }
        // Kin that just left (a flight ends within its own turn); those before it in id order see it a minute late.
        foreach (var n in MapGen.Neighbors(animal.Tile))
            foreach (var other in Nearby.At(world, n))
            {
                if (other.LastLeft is { } left && left.From == animal.Tile && left.Minute >= world.Minute - 1 && other.Tile == n
                    && IsKin(animal, other) && !Sim.Held(world, other.Id) && CanFollow(world, animal, left.Dir)) Count(going, ref best, left.Dir, other);
            }
        return best is var (way, lead) ? new PlanStep(StepVerb.Follow, Map.Step(animal.Tile, way), Follows: lead.Id) : null;
    }

    static bool CanFollow(World world, Agent animal, Direction dir) => Traversal.Blocked(world, animal, animal.Tile, Map.Step(animal.Tile, dir)) == null;

    static bool Leaving(Agent animal, TileId tile) => animal.Crossing is { } c && c.From == tile && animal.Tile == tile;
}

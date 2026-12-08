namespace Survival;

/// What holds animals that each decide alone together as herds: decision record "Animals are individuals".
public static partial class Fauna
{
    const int KinSenseTiles = 8;
    const int KinLookEveryMinutes = 10;

    /// A stranger of its own kind is no company to it. The pack-only rules read this until they go (#293).
    public static bool ShunsStrangers(Species s) => SpeciesTable.Of(s).CompanyLine > Opinion.SameKindOpinion;

    public static bool Flees(Agent me, Agent other) =>
        !HasHands(me) && IsPrey(me.Species) && (HasHands(other) || IsPredator(other.Species) && other.Species != me.Species);

    public static bool IsCompany(Agent me, Agent other) =>
        other.Id != me.Id && !Flees(me, other) && Opinion.Of(me, other) >= SpeciesTable.Of(me.Species).CompanyLine && Sim.IsAlive(other);

    public static bool IsKin(Agent animal, Agent other) => FormsHerds(animal.Species) && FormsHerds(other.Species) && IsCompany(animal, other);

    /// People never form herds of their own (species.json): a person keeps company by agreement (Travelling).
    public static bool FormsHerds(Species s) => !HasHands(s);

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

    static bool SideFoughtThisMinute(World world, Agent animal) =>
        Combat.Side(world, animal).Any(a => a.Mind.LastEncounterMinute == world.Minute);

    static bool WithKin(World world, Agent animal) => IsPrey(animal.Species) ? Company.CompanyAt(world, animal, animal.Tile) : SideCount(world, animal) > 1;

    static int SideCount(World world, Agent animal)
    {
        int count = 1;
        var here = Nearby.At(world, animal.Tile);
        for (int i = 0; i < here.Count; i++)
            if (Combat.OnSide(world, animal, here[i])) count++;
        return count;
    }

}

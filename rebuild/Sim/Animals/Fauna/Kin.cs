namespace Survival;

/// Who a body flees and who shuns strangers of its own kind; who keeps with whom is Company's.
public static partial class Fauna
{
    internal const int KinSenseTiles = 8;
    internal const int KinLookEveryMinutes = 10;

    /// A stranger of its own kind is no company to it. The pack-only rules read this until they go (#293).
    public static bool ShunsStrangers(Species s) => SpeciesTable.Of(s).CompanyLine > Opinion.SameKindOpinion;

    public static bool Flees(Agent me, Agent other) =>
        !HasHands(me) && IsPrey(me.Species) && (HasHands(other) || IsPredator(other.Species) && other.Species != me.Species);

    internal static bool SideFoughtThisMinute(World world, Agent animal) =>
        Combat.Side(world, animal).Any(a => a.Mind.LastEncounterMinute == world.Minute);

    internal static bool WithKin(World world, Agent animal) => IsPrey(animal.Species) ? Company.CompanyAt(world, animal, animal.Tile) : SideCount(world, animal) > 1;

    internal static int SideCount(World world, Agent animal)
    {
        int count = 1;
        var here = Nearby.At(world, animal.Tile);
        for (int i = 0; i < here.Count; i++)
            if (Combat.OnSide(world, animal, here[i])) count++;
        return count;
    }

    /// A threat in a watcher's memory: to an animal, what IsThreatTo says (people only to prey); to a person, a predator.
    public static bool Threatens(World world, Agent watcher, Agent other) => !HasHands(watcher)
        ? IsThreatTo(world, watcher, other) && (IsPrey(watcher.Species) || !HasHands(other))
        : IsPredator(other.Species);

    public static bool Hunts(Agent watcher, Agent other) => !IsPrey(watcher.Species) && Combat.Hunts(watcher.Species)
        && IsQuarry(other.Species) && Sim.IsAlive(other);

    /// To prey, one it flees (a person in the world, a predator of another species); to one that shuns strangers of its kind, those (rivals).
    internal static bool IsThreatTo(World world, Agent animal, Agent other) => other.Id != animal.Id && Sim.IsAlive(other)
        && (!HasHands(other)
            ? IsPrey(animal.Species) ? Flees(animal, other)
                : other.Species == animal.Species && ShunsStrangers(animal.Species) && !Company.IsKin(animal, other)
            : Flees(animal, other) && Sim.InTheWorld(world, other));
}

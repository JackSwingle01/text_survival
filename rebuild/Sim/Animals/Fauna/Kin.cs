namespace Survival;

/// Who a body flees and who shuns strangers of its own kind; who keeps with whom is Company's.
public static partial class Fauna
{
    const int KinSenseTiles = 8;
    const int KinLookEveryMinutes = 10;

    /// A stranger of its own kind is no company to it. The pack-only rules read this until they go (#293).
    public static bool ShunsStrangers(Species s) => SpeciesTable.Of(s).CompanyLine > Opinion.SameKindOpinion;

    public static bool Flees(Agent me, Agent other) =>
        !HasHands(me) && IsPrey(me.Species) && (HasHands(other) || IsPredator(other.Species) && other.Species != me.Species);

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

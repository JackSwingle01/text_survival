namespace Survival;

/// Carrion as ravens and foxes (Opportunist) and hyenas (Scavenger) find it: where it lies, who holds it, and what a hyena shadows.
public static partial class Fauna
{
    public const int CarrionRangeTiles = 10;

    public static bool Flies(Species s) => SpeciesTable.Of(s).FlightMinutesPerTile != null;

    public static bool IsRaven(Species s) => BehaviorOf(s) == SpeciesBehavior.Opportunist && Flies(s);

    /// A fox or a hyena goes to no flesh a predator of another kind holds, here or seen from afar: HeldKill would turn it off on arrival.
    internal static bool WalkerKeepsOff(World world, Agent animal, TileId tile) =>
        BehaviorOf(animal.Species) is SpeciesBehavior.Opportunist or SpeciesBehavior.Scavenger && !Flies(animal.Species) && PredatorAt(world, tile, animal.Species);


    internal const int ShadowTiles = 1;

    /// What a hyena shadows: the nearest predator of another kind holding a kill, else the nearest pack, within CarrionRangeTiles.
    public static TileId? Shadowed(World world, Agent animal)
    {
        var near = Nearby.Within(world, animal.Tile, CarrionRangeTiles)
            .Where(a => a.Species != animal.Species && !HasHands(a) && Sim.IsAlive(a)).ToList();
        return Nearest(animal.Tile, near.Where(a => HoldsAKill(world, a)).Select(a => a.Tile).ToHashSet())
            ?? Nearest(animal.Tile, near.Where(a => BehaviorOf(a.Species) == SpeciesBehavior.Pack).Select(a => a.Tile).ToHashSet());
    }

    /// The open tiles a tile off what it shadows, to go to; none when it is there already.
    public static HashSet<TileId>? BesideShadowed(World world, Agent animal, TileId shadowed)
    {
        if (MapGen.Manhattan(shadowed, animal.Tile) <= ShadowTiles) return null;
        var m = Map.Of(world);
        return MapGen.Neighbors(shadowed).Where(t => m.InBounds(t) && m.TerrainAt(t).IsPassable()).ToHashSet();
    }


    /// A scavenger (an opportunist, a hyena) gives the meat here up to a predator of another kind, occupied or not.
    public static bool HeldKill(World world, Agent animal) =>
        BehaviorOf(animal.Species) is SpeciesBehavior.Opportunist or SpeciesBehavior.Scavenger && (MeatHere(world, animal.Tile) > 0 || CanFeed(world, animal))
        && PredatorAt(world, animal.Tile, animal.Species);

    /// Flesh it would feed on by Combat.WouldFeedOn, a walker shunning held flesh; else a flyer's nearest predator, else a burning fire, or a hyena's Shadowed.
    public static TileId? Attractor(World world, Agent animal)
    {
        bool flies = Flies(animal.Species);
        var flesh = MeatKnown(animal, CarrionRangeTiles);
        if (world.Tiles.GetValueOrDefault(animal.Tile)?.Carcasses != null && MeatHere(world, animal.Tile) > 0) flesh.Add(animal.Tile);
        var near = Nearby.Within(world, animal.Tile, CarrionRangeTiles);
        foreach (var a in near)
            if (Pickable(world, a)) flesh.Add(a.Tile);
        flesh.RemoveWhere(t => WalkerKeepsOff(world, animal, t) || !Combat.WouldFeedOn(world, animal, t));
        if (Nearest(animal.Tile, flesh) is TileId food) return food;
        if (!flies) return BehaviorOf(animal.Species) == SpeciesBehavior.Scavenger ? Shadowed(world, animal) : null;
        var predators = near.Where(a => IsPredator(a.Species) && Sim.IsAlive(a)).Select(a => a.Tile).ToHashSet();
        if (Nearest(animal.Tile, predators) is TileId predator) return predator;
        var fires = world.Fires.Values.Where(f => f.CarriedBy == null && Fire.Burns(Fire.Phase(f)) && MapGen.Manhattan(f.Tile, animal.Tile) <= CarrionRangeTiles)
            .Select(f => f.Tile).ToHashSet();
        return Nearest(animal.Tile, fires);
    }

    public static TileId? Nearest(TileId from, HashSet<TileId> tiles) =>
        tiles.Count == 0 ? null : tiles.OrderBy(t => MapGen.Manhattan(t, from)).ThenBy(t => t).First();

    public static bool PredatorAt(World world, TileId tile, Species? other = null) => PredatorsAt(world, tile, other).Count > 0;

    public static List<Agent> PredatorsAt(World world, TileId tile, Species? other = null) =>
        [.. AnimalsAt(world, tile).Where(h => IsPredator(h.Species) && h.Species != other && Sim.IsAlive(h))];

    public static Agent? RavensAt(World world, TileId tile) =>
        AnimalsAt(world, tile).FirstOrDefault(h => IsRaven(h.Species) && Sim.IsAlive(h));

    internal static HashSet<TileId> MeatKnown(Agent animal, int radius)
    {
        var found = new HashSet<TileId>();
        foreach (var (t, _) in animal.Mind.Memory.Carcasses)
            if (MapGen.Manhattan(t, animal.Tile) is var d && d > 0 && d <= radius) found.Add(t);
        return found;
    }

}

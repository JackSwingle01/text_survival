namespace Survival;

/// Ravens and foxes (Opportunist) and hyenas (Scavenger) eat on the planner; these are their rules for carrion.
public static partial class Fauna
{
    public const int CarrionRangeTiles = 10;
    const int CarrionLookEveryMinutes = 10;

    public static bool Flies(Species s) => SpeciesTable.Of(s).FlightMinutesPerTile != null;

    public static bool IsRaven(Species s) => BehaviorOf(s) == HerdBehavior.Opportunist && Flies(s);

    /// A fox or a hyena goes to no flesh a predator of another kind holds, here or seen from afar: HeldKill would turn it off on arrival.
    static bool WalkerKeepsOff(World world, Agent herd, TileId tile) =>
        BehaviorOf(herd.Species) is HerdBehavior.Opportunist or HerdBehavior.Scavenger && !Flies(herd.Species) && PredatorAt(world, tile, herd.Species);

    /// A scavenger's rules: off a held kill; an opportunist's carrion; on the look clock to an attractor, a hyena waiting a tile off one it shadows.
    static (Activity, int)? Scavenge(World world, Agent herd, HerdMind mind)
    {
        if (HeldKill(world, herd)) return KeepOff(world, herd, mind);
        var behavior = BehaviorOf(herd.Species);
        if (behavior is not (HerdBehavior.Opportunist or HerdBehavior.Scavenger)) return null;
        bool opportunist = behavior == HerdBehavior.Opportunist;
        if (opportunist && CanFeed(world, herd)) return (new Feed(herd.Id), 1);
        if (world.Minute % CarrionLookEveryMinutes != 0 || Attractor(world, herd) is not TileId goal) return null;
        if (goal == herd.Tile) return opportunist ? Wait(herd) : null;
        if (!opportunist && PredatorAt(world, goal, herd.Species))
            return BesideShadowed(world, herd, goal) is { } beside ? TowardNearest(world, herd, beside) : Wait(herd);
        return TowardNearest(world, herd, [goal]);
    }

    const int ShadowTiles = 1;

    /// What a hyena shadows: the nearest predator of another kind holding a kill, else the nearest pack, within CarrionRangeTiles.
    static TileId? Shadowed(World world, Agent herd)
    {
        var near = Nearby.Within(world, herd.Tile, CarrionRangeTiles)
            .Where(a => a.Species != herd.Species && a.Mind is HerdMind && Sim.IsAlive(a)).ToList();
        return Nearest(herd.Tile, near.Where(a => HoldsAKill(world, a)).Select(a => a.Tile).ToHashSet())
            ?? Nearest(herd.Tile, near.Where(a => BehaviorOf(a.Species) == HerdBehavior.Pack).Select(a => a.Tile).ToHashSet());
    }

    /// The open tiles a tile off what it shadows, to go to; none when it is there already.
    static HashSet<TileId>? BesideShadowed(World world, Agent herd, TileId shadowed)
    {
        if (MapGen.Manhattan(shadowed, herd.Tile) <= ShadowTiles) return null;
        var m = Map.Of(world);
        return MapGen.Neighbors(shadowed).Where(t => m.InBounds(t) && m.TerrainAt(t).IsPassable()).ToHashSet();
    }

    static (Activity, int) KeepOff(World world, Agent herd, HerdMind mind)
    {
        if (Flies(herd.Species)) return Wait(herd);
        StartFleeing(world, mind, herd.Tile);
        return Flee(world, herd, mind);
    }

    /// A scavenger (an opportunist, a hyena) gives the meat here up to a predator of another kind, occupied or not.
    static bool HeldKill(World world, Agent herd) =>
        BehaviorOf(herd.Species) is HerdBehavior.Opportunist or HerdBehavior.Scavenger && (MeatHere(world, herd.Tile) > 0 || CanFeed(world, herd))
        && PredatorAt(world, herd.Tile, herd.Species);

    /// Flesh, else (a flyer's) a predator herd, else a burning fire, or a hyena's Shadowed; a walker shuns held flesh. Ties go to the lower tile.
    static TileId? Attractor(World world, Agent herd)
    {
        bool flies = Flies(herd.Species);
        var flesh = MeatSensed(world, herd.Tile, CarrionRangeTiles);
        if (world.Tiles.GetValueOrDefault(herd.Tile)?.Carcasses != null && MeatHere(world, herd.Tile) > 0) flesh.Add(herd.Tile);
        var near = Nearby.Within(world, herd.Tile, CarrionRangeTiles);
        foreach (var a in near)
            if (a.Mind is PersonMind && a.Id != AgentId.Player && !Sim.IsAlive(a) && Remains.StageOf(world, a) == RemainsStage.Flesh) flesh.Add(a.Tile);
        flesh.RemoveWhere(t => WalkerKeepsOff(world, herd, t));
        if (Nearest(herd.Tile, flesh) is TileId food) return food;
        if (!flies) return BehaviorOf(herd.Species) == HerdBehavior.Scavenger ? Shadowed(world, herd) : null;
        var predators = near.Where(a => a.Mind is HerdMind && IsPredator(a.Species) && Sim.IsAlive(a)).Select(a => a.Tile).ToHashSet();
        if (Nearest(herd.Tile, predators) is TileId predator) return predator;
        var fires = world.Fires.Values.Where(f => f.CarriedBy == null && Fire.Burns(Fire.Phase(f)) && MapGen.Manhattan(f.Tile, herd.Tile) <= CarrionRangeTiles)
            .Select(f => f.Tile).ToHashSet();
        return Nearest(herd.Tile, fires);
    }

    static TileId? Nearest(TileId from, HashSet<TileId> tiles) =>
        tiles.Count == 0 ? null : tiles.OrderBy(t => MapGen.Manhattan(t, from)).ThenBy(t => t).First();

    static bool PredatorAt(World world, TileId tile, Species? other = null) =>
        AnimalsAt(world, tile).Any(h => IsPredator(h.Species) && h.Species != other && Sim.IsAlive(h));

    public static Agent? RavensAt(World world, TileId tile) =>
        AnimalsAt(world, tile).FirstOrDefault(h => IsRaven(h.Species) && Sim.IsAlive(h));
}

namespace Survival;

/// Ravens and foxes (Opportunist) and hyenas (Scavenger) eat on the planner; these are their rules for carrion.
public static partial class Fauna
{
    public const int CarrionRangeTiles = 10;
    const int CarrionLookEveryMinutes = 10;

    public static bool Flies(Species s) => SpeciesTable.Of(s).FlightMinutesPerTile != null;

    public static bool IsRaven(Species s) => BehaviorOf(s) == SpeciesBehavior.Opportunist && Flies(s);

    /// A fox or a hyena goes to no flesh a predator of another kind holds, here or seen from afar: HeldKill would turn it off on arrival.
    static bool WalkerKeepsOff(World world, Agent animal, TileId tile) =>
        BehaviorOf(animal.Species) is SpeciesBehavior.Opportunist or SpeciesBehavior.Scavenger && !Flies(animal.Species) && PredatorAt(world, tile, animal.Species);

    /// A scavenger's rules: off a held kill; an opportunist's carrion; on the look clock to an attractor, a hyena waiting a tile off one it shadows.
    static (Activity, int)? Scavenge(World world, Agent animal, AnimalMind mind, PlanRunner runner)
    {
        if (HeldKill(world, animal)) return KeepOff(world, animal, mind, runner);
        var behavior = BehaviorOf(animal.Species);
        if (behavior is not (SpeciesBehavior.Opportunist or SpeciesBehavior.Scavenger)) return null;
        bool opportunist = behavior == SpeciesBehavior.Opportunist;
        if (opportunist && CanFeed(world, animal)) return (new Feed(animal.Id), 1);
        if (world.Minute % CarrionLookEveryMinutes != 0 || Attractor(world, animal) is not TileId goal) return null;
        if (goal == animal.Tile) return opportunist ? Wait(animal) : null;
        if (!opportunist && PredatorAt(world, goal, animal.Species))
            return BesideShadowed(world, animal, goal) is { } beside ? GoToNearest(animal, runner, beside) : Wait(animal);
        return GoToNearest(animal, runner, [goal]);
    }

    const int ShadowTiles = 1;

    /// What a hyena shadows: the nearest predator of another kind holding a kill, else the nearest pack, within CarrionRangeTiles.
    static TileId? Shadowed(World world, Agent animal)
    {
        var near = Nearby.Within(world, animal.Tile, CarrionRangeTiles)
            .Where(a => a.Species != animal.Species && a.Mind is AnimalMind && Sim.IsAlive(a)).ToList();
        return Nearest(animal.Tile, near.Where(a => HoldsAKill(world, a)).Select(a => a.Tile).ToHashSet())
            ?? Nearest(animal.Tile, near.Where(a => BehaviorOf(a.Species) == SpeciesBehavior.Pack).Select(a => a.Tile).ToHashSet());
    }

    /// The open tiles a tile off what it shadows, to go to; none when it is there already.
    static HashSet<TileId>? BesideShadowed(World world, Agent animal, TileId shadowed)
    {
        if (MapGen.Manhattan(shadowed, animal.Tile) <= ShadowTiles) return null;
        var m = Map.Of(world);
        return MapGen.Neighbors(shadowed).Where(t => m.InBounds(t) && m.TerrainAt(t).IsPassable()).ToHashSet();
    }

    static (Activity, int)? GoToNearest(Agent animal, PlanRunner runner, HashSet<TileId> goals) =>
        CanMove(animal) && runner.GoToNearest(goals) is { } go ? Act(go) : null;

    /// A walker runs from the kill (the flee detour); a flyer waits it out.
    static (Activity, int) KeepOff(World world, Agent animal, AnimalMind mind, PlanRunner runner)
    {
        if (Flies(animal.Species) || !CanMove(animal)) return Wait(animal);
        StartFleeing(world, mind, animal.Tile);
        return Flight(world, animal, mind, runner, Due(world, animal, mind)) is { } run ? Act(run) : Wait(animal);
    }

    /// A scavenger (an opportunist, a hyena) gives the meat here up to a predator of another kind, occupied or not.
    static bool HeldKill(World world, Agent animal) =>
        BehaviorOf(animal.Species) is SpeciesBehavior.Opportunist or SpeciesBehavior.Scavenger && (MeatHere(world, animal.Tile) > 0 || CanFeed(world, animal))
        && PredatorAt(world, animal.Tile, animal.Species);

    /// Flesh, else (a flyer's) a predator herd, else a burning fire, or a hyena's Shadowed; a walker shuns held flesh. Ties go to the lower tile.
    static TileId? Attractor(World world, Agent animal)
    {
        bool flies = Flies(animal.Species);
        var flesh = MeatSensed(world, animal.Tile, CarrionRangeTiles);
        if (world.Tiles.GetValueOrDefault(animal.Tile)?.Carcasses != null && MeatHere(world, animal.Tile) > 0) flesh.Add(animal.Tile);
        var near = Nearby.Within(world, animal.Tile, CarrionRangeTiles);
        foreach (var a in near)
            if (a.Mind is PersonMind && a.Id != AgentId.Player && !Sim.IsAlive(a) && Remains.StageOf(world, a) == RemainsStage.Flesh) flesh.Add(a.Tile);
        flesh.RemoveWhere(t => WalkerKeepsOff(world, animal, t));
        if (Nearest(animal.Tile, flesh) is TileId food) return food;
        if (!flies) return BehaviorOf(animal.Species) == SpeciesBehavior.Scavenger ? Shadowed(world, animal) : null;
        var predators = near.Where(a => a.Mind is AnimalMind && IsPredator(a.Species) && Sim.IsAlive(a)).Select(a => a.Tile).ToHashSet();
        if (Nearest(animal.Tile, predators) is TileId predator) return predator;
        var fires = world.Fires.Values.Where(f => f.CarriedBy == null && Fire.Burns(Fire.Phase(f)) && MapGen.Manhattan(f.Tile, animal.Tile) <= CarrionRangeTiles)
            .Select(f => f.Tile).ToHashSet();
        return Nearest(animal.Tile, fires);
    }

    static TileId? Nearest(TileId from, HashSet<TileId> tiles) =>
        tiles.Count == 0 ? null : tiles.OrderBy(t => MapGen.Manhattan(t, from)).ThenBy(t => t).First();

    static bool PredatorAt(World world, TileId tile, Species? other = null) =>
        AnimalsAt(world, tile).Any(h => IsPredator(h.Species) && h.Species != other && Sim.IsAlive(h));

    public static Agent? RavensAt(World world, TileId tile) =>
        AnimalsAt(world, tile).FirstOrDefault(h => IsRaven(h.Species) && Sim.IsAlive(h));
}
